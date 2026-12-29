using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Counts the work that vehicles need, for Vehicle Framework, Vanilla Vehicles Expanded and Vehicles at Work.
    /// Each task counts for the job it belongs to in this game, because other mods move them.
    /// </summary>
    internal static class VehicleBridge
    {
        // Half an hour. Looking for a free parking space is slow.
        private const int ParkingIntervalTicks = 1250;
        // Without a free space the search has to go through whole lots.
        private const int NoSpaceIntervalTicks = 5000;
        // The same limits that Vehicles at Work uses before it sends a driver.
        private const int LeftAloneTicks = 5000;
        private const float NearEnough = 6f;
        private const int ParkingTrip = 3;

        private sealed class VehicleTask
        {
            public WorkGiverDef Def;
            public WorkGiver_Scanner Giver;
            /// <summary>Null when everything on the task's own list has work.</summary>
            public Func<Pawn, Map, bool> HasWork;
        }

        private static readonly List<VehicleTask> _tasks = new List<VehicleTask>();
        private static Type _vehicleType;
        private static Func<object, bool> _isMoving;
        private static DesignationDef _restoreOrder;
        private static WorkGiverDef _restoreGiver;
        private static WorkGiverDef _parkGiver;
        private static ParkingLots _lots;

        public static void Resolve()
        {
            _tasks.Clear();
            _restoreOrder = DefDatabase<DesignationDef>.GetNamedSilentFail("VVE_RestoreWreck");
            _restoreGiver = DefDatabase<WorkGiverDef>.GetNamedSilentFail("VVE_RestoreWreck");
            _parkGiver = DefDatabase<WorkGiverDef>.GetNamedSilentFail("WOR_ParkVehicle");
            _vehicleType = AccessTools.TypeByName("Vehicles.VehiclePawn");
            if (_vehicleType == null) return;

            try
            {
                _isMoving = Reader<bool>(_vehicleType, "vehiclePather.Moving");
                Func<object, bool> wantsFuel = Reader<bool>(_vehicleType, "CompFueledTravel.ShouldAutoRefuelNow");
                Func<object, bool> leaks = Reader<bool>(_vehicleType, "CompFueledTravel.FuelLeaking");
                Func<object, ThingDef> fuel = Reader<ThingDef>(_vehicleType, "CompFueledTravel.Props.fuelType");
                Func<object, bool> removesUpgrade = Reader<bool>(_vehicleType, "CompUpgradeTree.upgrade.Removal");
                Func<object, bool> hasMaterials = Reader<bool>(_vehicleType, "CompUpgradeTree.StoredCostSatisfied");
                Func<object, List<TransferableOneWay>> cargo = Reader<List<TransferableOneWay>>(_vehicleType, "cargoToLoad");
                var ammo = new TurretAmmo();

                AddTask("RepairVehicle");
                AddTask("PaintVehicle");
                // Both stay on the list when nothing is left to load.
                AddTask("PackVehicle", (v, map) => IsWaiting(cargo(v)) && !MassUtility.IsOverEncumbered(v));
                AddTask("PackVehicleTurret", (v, map) => ammo.IsWaiting(v, map) && !MassUtility.IsOverEncumbered(v));
                AddTask("LoadUpgradeMaterials");
                AddTask("WorkOnUpgrade", (v, map) => removesUpgrade(v) || hasMaterials(v));
                AddTask("RefuelVehicle", (v, map) => wantsFuel(v) && !leaks(v)
                    && fuel(v) is ThingDef type && map.listerThings.ThingsOfDef(type).Count > 0);
            }
            catch (Exception e)
            {
                _tasks.Clear();
                Log.Warning($"[AutoWorkScheduler] Vehicle Framework has changed, so work on vehicles is not counted: {e.Message}");
            }

            if (_parkGiver == null) return;
            try
            {
                _lots = new ParkingLots();
            }
            catch (Exception e)
            {
                _lots = null;
                Log.Warning($"[AutoWorkScheduler] Vehicles at Work has changed, so vehicles to park are not counted: {e.Message}");
            }
        }

        private static void AddTask(string workGiverDefName, Func<Pawn, Map, bool> hasWork = null)
        {
            WorkGiverDef def = DefDatabase<WorkGiverDef>.GetNamedSilentFail(workGiverDefName);
            if (def?.Worker is WorkGiver_Scanner giver) _tasks.Add(new VehicleTask { Def = def, Giver = giver, HasWork = hasWork });
        }

        public static void Scan(Map map, ColonyMapMetrics m)
        {
            if (_vehicleType == null) return;

            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            if (colonists.Count == 0) return;

            for (int i = _tasks.Count - 1; i >= 0; i--)
            {
                VehicleTask task = _tasks[i];
                try
                {
                    // The list is the same for everyone in the colony.
                    foreach (Thing thing in task.Giver.PotentialWorkThingsGlobal(colonists[0]))
                    {
                        if (thing is Pawn vehicle && vehicle.Spawned && vehicle.Faction == Faction.OfPlayer
                            && !vehicle.IsForbidden(Faction.OfPlayer) && !_isMoving(vehicle)
                            && (task.HasWork == null || task.HasWork(vehicle, map)))
                            m.AddVehicleTask(task.Def.workType);
                    }
                }
                catch (Exception e)
                {
                    _tasks.RemoveAt(i);
                    Log.Warning($"[AutoWorkScheduler] {task.Def.defName} cannot be counted and is left out: {e.Message}");
                }
            }

            if (_restoreOrder != null && _restoreGiver != null)
                foreach (Designation order in map.designationManager.SpawnedDesignationsOfDef(_restoreOrder))
                    m.AddVehicleTask(_restoreGiver.workType);

            if (_parkGiver != null) ScanParking(map, m, colonists);
        }

        private static void ScanParking(Map map, ColonyMapMetrics m, List<Pawn> colonists)
        {
            WorkTypeDef work = _parkGiver.workType;
            m.LimitedWork = null;
            if (_lots == null)
            {
                // Unknown, so someone keeps the job, as with any job that cannot be counted.
                m.AddVehicleTask(work);
                return;
            }

            int now = Find.TickManager.TicksGame;
            if (now >= m.NextParkingCountTick)
            {
                m.NextParkingCountTick = now + ParkingIntervalTicks;
                m.VehiclesToPark = 0;
                m.AbleToPark.Clear();
                try
                {
                    _lots.Count(map, m, colonists, now);
                }
                catch (Exception e)
                {
                    _lots = null;
                    Log.Warning($"[AutoWorkScheduler] Vehicles to park cannot be counted: {(e.InnerException ?? e).Message}");
                }
            }

            for (int i = 0; i < m.VehiclesToPark; i++) m.AddVehicleTask(work);
            // Only when the job is just that. Others may still be able to do its other tasks.
            if (work.workGiversByPriority.Count == 1) m.LimitedWork = work;
        }

        /// <summary>
        /// Reads a chain of fields and properties of another mod's class.
        /// Gives the default value when something on the way is missing on this object.
        /// </summary>
        internal static Func<object, T> Reader<T>(Type source, string path)
        {
            ParameterExpression input = Expression.Parameter(typeof(object));
            return Expression.Lambda<Func<object, T>>(Read<T>(Expression.Convert(input, source), path.Split('.'), 0), input).Compile();
        }

        private static Expression Read<T>(Expression from, string[] path, int index)
        {
            if (index == path.Length) return Expression.Convert(from, typeof(T));

            ParameterExpression value = Expression.Variable(from.Type);
            MemberInfo member = (MemberInfo)AccessTools.Property(from.Type, path[index]) ?? AccessTools.Field(from.Type, path[index])
                ?? throw new MissingMemberException(from.Type.Name, path[index]);
            Expression next = Read<T>(Expression.MakeMemberAccess(value, member), path, index + 1);
            Expression body = from.Type.IsValueType
                ? next
                : Expression.Condition(Expression.ReferenceEqual(value, Expression.Constant(null)), Expression.Default(typeof(T)), next);
            return Expression.Block(new[] { value }, Expression.Assign(value, from), body);
        }

        // An item that was used up or destroyed stays in the list, but nobody can load it any more.
        private static bool IsWaiting(List<TransferableOneWay> cargo) =>
            cargo != null && cargo.Any(order => order.CountToTransfer > 0
                && order.things.Any(t => t.Spawned || t.ParentHolder is Pawn_CarryTracker));

        /// <summary>Whether a vehicle wants ammo that is on the map.</summary>
        private sealed class TurretAmmo
        {
            private readonly Func<object, object> _comp = Reader<object>(_vehicleType, "CompVehicleTurrets");
            private readonly Func<object, IEnumerable> _turrets = Reader<IEnumerable>(_vehicleType, "CompVehicleTurrets.Turrets");
            private readonly Func<object, ThingDef> _loaded;
            private readonly Func<object, ThingFilter> _allowed;
            private readonly MethodInfo _wanted;

            public TurretAmmo()
            {
                Type turret = AccessTools.TypeByName("Vehicles.VehicleTurret") ?? throw new TypeLoadException("Vehicles.VehicleTurret");
                Type comp = AccessTools.TypeByName("Vehicles.CompVehicleTurrets") ?? throw new TypeLoadException("Vehicles.CompVehicleTurrets");
                _loaded = Reader<ThingDef>(turret, "loadedAmmo");
                _allowed = Reader<ThingFilter>(turret, "def.ammunition");
                _wanted = AccessTools.Method(comp, "GetQuotaLevel", new[] { turret }) ?? throw new MissingMethodException(comp.Name, "GetQuotaLevel");
            }

            public bool IsWaiting(Pawn vehicle, Map map)
            {
                IEnumerable turrets = _turrets(vehicle);
                if (turrets == null) return false;

                foreach (object turret in turrets)
                {
                    ThingFilter allowed = _allowed(turret);
                    ThingDef loaded = _loaded(turret);
                    // Vehicle Framework counts the cargo in the same way.
                    ThingDef counted = loaded ?? allowed?.AllowedThingDefs.FirstOrDefault();
                    if (allowed == null || counted == null) continue;
                    if ((int)_wanted.Invoke(_comp(vehicle), new[] { turret }) <= vehicle.inventory.Count(counted)) continue;
                    if (loaded != null ? IsOnMap(loaded, map) : allowed.AllowedThingDefs.Any(def => IsOnMap(def, map))) return true;
                }
                return false;
            }

            private static bool IsOnMap(ThingDef def, Map map) => map.listerThings.ThingsOfDef(def).Count > 0;
        }

        /// <summary>Vehicles left outside their parking lot, for Vehicles at Work.</summary>
        private sealed class ParkingLots
        {
            private readonly Type _wheels = Class("WOR.Wheels");
            private readonly Func<object, IList> _uses;
            private readonly Func<object, IList> _trips;
            private readonly Func<object, Pawn> _vehicle;
            private readonly Func<object, bool> _mayTrip;
            private readonly Func<object, bool> _mayHaul;
            private readonly Func<object, int> _lastUsed;
            private readonly Func<object, Pawn> _tripPawn;
            private readonly Func<object, int> _tripKind;
            private readonly MethodInfo _anyLot;
            private readonly MethodInfo _isParked;
            private readonly MethodInfo _freeSpot;
            private readonly MethodInfo _canDrive;
            private readonly MethodInfo _drivableArea;

            public ParkingLots()
            {
                Type use = Class("WOR.VehicleUse");
                Type trip = Class("WOR.Trip");
                Type lots = Class("WOR.Lots");
                _uses = Reader<IList>(_wheels, "uses");
                _trips = Reader<IList>(_wheels, "trips");
                _vehicle = Reader<Pawn>(use, "vehicle");
                _mayTrip = Reader<bool>(use, "trips");
                _mayHaul = Reader<bool>(use, "hauling");
                _lastUsed = Reader<int>(use, "lastUsed");
                _tripPawn = Reader<Pawn>(trip, "pawn");
                _tripKind = Reader<int>(trip, "kind");
                _anyLot = Method(lots, "Any");
                _isParked = Method(lots, "ParkedRight");
                _freeSpot = Method(lots, "Spot");
                _canDrive = Method(_wheels, "Free");
                _drivableArea = Method(Class("Vehicles.VehicleRegionAndRoomQuery"), "GetRegion");
            }

            private static Type Class(string name) => AccessTools.TypeByName(name) ?? throw new TypeLoadException(name);

            private static MethodInfo Method(Type type, string name) =>
                AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

            /// <summary>
            /// It stands where it cannot drive. The search would log a warning for every parking space,
            /// until the game stops logging.
            /// </summary>
            private bool IsStuck(Pawn vehicle) =>
                TryCall(_drivableArea, vehicle, vehicle.def, RegionType.Set_Passable) == null;

            /// <summary>
            /// Vehicle Framework fails on an area it has not finished working out.
            /// That gives null, so the vehicle is left out for now and tried again later.
            /// </summary>
            private static object TryCall(MethodInfo method, params object[] values)
            {
                try
                {
                    return method.Invoke(null, values);
                }
                catch (TargetInvocationException)
                {
                    return null;
                }
            }

            public void Count(Map map, ColonyMapMetrics m, List<Pawn> colonists, int now)
            {
                MapComponent wheels = map.GetComponent(_wheels);
                if (wheels == null || !(bool)_anyLot.Invoke(null, new object[] { map })) return;

                // Someone is on it already and keeps the job until the vehicle is parked.
                foreach (object trip in _trips(wheels))
                {
                    if (_tripKind(trip) != ParkingTrip) continue;
                    m.VehiclesToPark++;
                    if (_tripPawn(trip) is Pawn driver) m.AbleToPark.Add(driver.thingIDNumber);
                }

                foreach (object use in _uses(wheels))
                {
                    Pawn vehicle = _vehicle(use);
                    if (vehicle == null || !vehicle.Spawned || !(_mayTrip(use) || _mayHaul(use)) || now - _lastUsed(use) < LeftAloneTicks
                        || (bool)_isParked.Invoke(null, new object[] { vehicle }) || IsStuck(vehicle)) continue;

                    IntVec3 spot = TryCall(_freeSpot, wheels, vehicle, vehicle.Position, 9999f, true) as IntVec3? ?? IntVec3.Invalid;
                    if (!spot.IsValid) m.NextParkingCountTick = now + NoSpaceIntervalTicks;
                    if (!spot.IsValid || spot.DistanceTo(vehicle.Position) < NearEnough) continue;

                    bool anyDriver = false;
                    for (int i = 0; i < colonists.Count; i++)
                    {
                        if (!(bool)_canDrive.Invoke(wheels, new object[] { vehicle, colonists[i] })) continue;
                        m.AbleToPark.Add(colonists[i].thingIDNumber);
                        anyDriver = true;
                    }
                    if (anyDriver) m.VehiclesToPark++;
                }
            }
        }
    }
}
