using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Finds what an alert is about on the map. It searches only when the player clicks an alert,
    /// so a pass does not have to remember any places.
    /// </summary>
    internal static class ColonyAlertFinder
    {
        // Enough to click through. Searching stops here.
        private const int MaxTargets = 60;

        private static readonly List<GlobalTargetInfo> Targets = new List<GlobalTargetInfo>(MaxTargets);
        private static readonly List<Plant> UnfinishedCrops = new List<Plant>();
        private static string _lastKey;
        private static Map _lastMap;
        private static GlobalTargetInfo _lastTarget;

        /// <summary>Moves the camera to one of the things the alert counts, and to the next one on the next click.</summary>
        /// <returns>False when there is nothing left to show.</returns>
        public static bool JumpToNext(Map map, string alertKey)
        {
            Find(map, alertKey, Targets);
            if (Targets.Count == 0) return false;

            int last = alertKey == _lastKey && map == _lastMap ? Targets.IndexOf(_lastTarget) : -1;
            _lastKey = alertKey;
            _lastMap = map;
            _lastTarget = Targets[(last + 1) % Targets.Count];
            Targets.Clear();
            CameraJumper.TryJumpAndSelect(_lastTarget);
            return true;
        }

        internal static void Find(Map map, string alertKey, List<GlobalTargetInfo> found)
        {
            found.Clear();

            void Add(Thing t)
            {
                if (t != null && t.Spawned && found.Count < MaxTargets && !t.Position.Fogged(map)) found.Add(t);
            }
            void AddCell(IntVec3 cell)
            {
                if (found.Count < MaxTargets && !cell.Fogged(map)) found.Add(new GlobalTargetInfo(cell, map));
            }
            void AddThings(List<Thing> things, Predicate<Thing> counts)
            {
                for (int i = 0; i < things.Count && found.Count < MaxTargets; i++)
                    if (counts == null || counts(things[i])) Add(things[i]);
            }
            void AddPawns(Predicate<Pawn> counts)
            {
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                    if (!pawn.Dead && counts(pawn)) Add(pawn);
            }
            void AddBuildings(Predicate<Building> counts)
            {
                foreach (Building building in map.listerBuildings.allBuildingsColonist)
                    if (counts(building)) Add(building);
            }
            void AddOrders(Predicate<DesignationDef> counts)
            {
                foreach (Designation order in map.designationManager.AllDesignations)
                {
                    if (order.def == null || !counts(order.def)) continue;
                    if (order.target.HasThing) Add(order.target.Thing);
                    else AddCell(order.target.Cell);
                }
            }
            void AddHaulables(Predicate<Thing> counts)
            {
                foreach (Thing thing in map.listerHaulables.ThingsPotentiallyNeedingHauling())
                    if (ColonyMapScanner.CanBeHauled(thing) && (counts == null || counts(thing))) Add(thing);
            }
            bool IsOurs(Pawn pawn) => pawn.Faction == Faction.OfPlayer;

            switch (alertKey)
            {
                case "AWS_AlertFires": AddThings(map.listerThings.ThingsOfDef(ThingDefOf.Fire), null); break;
                case "AWS_AlertBlight":
                    ThingDef blight = DefDatabase<ThingDef>.GetNamedSilentFail("Blight");
                    if (blight != null) AddThings(map.listerThings.ThingsOfDef(blight), null);
                    break;

                case "AWS_AlertRescue": AddPawns(p => IsOurs(p) && ColonyMapScanner.NeedsRescue(p)); break;
                case "AWS_AlertMedical":
                    AddPawns(p => (IsOurs(p) || p.IsPrisonerOfColony) && HealthAIUtility.ShouldBeTendedNowByPlayer(p)
                        && ColonyMapScanner.IsUrgentPatient(p, p.health?.hediffSet?.BleedRateTotal ?? 0f));
                    break;
                case "AWS_AlertMentalBreaks": AddPawns(ColonyMapScanner.NeedsCalming); break;
                case "AWS_AlertHungryBabies":
                    AddPawns(p => IsOurs(p) && p.RaceProps.Humanlike && ColonyMapScanner.IsBaby(p) && ColonyMapScanner.IsHungry(p, 0.35f));
                    break;
                case "AWS_AlertHungryPatients":
                    AddPawns(p => IsOurs(p) && p.Downed && !ColonyMapScanner.NeedsRescue(p) && !ColonyMapScanner.IsBaby(p) && ColonyMapScanner.IsHungry(p, 0.35f));
                    break;
                case "AWS_AlertHungryPrisoners": AddPawns(p => !IsOurs(p) && p.IsPrisonerOfColony && ColonyMapScanner.IsHungry(p, 0.25f)); break;
                case "AWS_AlertLooseAnimals": AddPawns(p => IsOurs(p) && p.RaceProps.Animal && ColonyMapScanner.IsLoose(p)); break;

                case "AWS_AlertMealsLow":
                    AddBuildings(b => b is IBillGiver bench && bench.BillStack != null && !b.IsForbidden(Faction.OfPlayer)
                        && bench.BillStack.Bills.Exists(bill => !bill.suspended && ColonyMapScanner.IsFreshMealDef(bill.recipe?.ProducedThingDef)));
                    break;
                case "AWS_AlertLowFuel":
                    AddBuildings(b => (b.GetComp<CompRefuelable>() is CompRefuelable refuel && ColonyMapScanner.IsAlmostEmpty(refuel))
                        || CombatExtendedBridge.IsOutOfAmmo(b, map));
                    break;
                case "AWS_AlertDrills":
                    AddBuildings(b => !b.IsForbidden(Faction.OfPlayer) && b.GetComp<CompDeepDrill>() is CompDeepDrill drill && drill.CanDrillNow());
                    break;
                case "AWS_AlertRepairs":
                    AddThings(map.listerBuildingsRepairable.RepairableBuildings(Faction.OfPlayer), ColonyMapScanner.IsBadlyDamaged);
                    break;

                case "AWS_AlertHuntingFoodLow": AddOrders(def => def == DesignationDefOf.Hunt); break;
                case "AWS_AlertSwitches": AddOrders(def => def == DesignationDefOf.Flick); break;
                case "AWS_AlertMining": AddOrders(def => def == DesignationDefOf.Mine || def == DesignationDefOf.MineVein); break;
                case "AWS_AlertWeathering": AddOrders(ModBridges.WeatheringOrders.Contains); break;
                case "AWS_AlertConstruction":
                    AddThings(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame), null);
                    AddThings(map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint), null);
                    AddOrders(def => def == DesignationDefOf.Deconstruct || def == DesignationDefOf.Uninstall || ColonyMapScanner.IsFloorOrder(def));
                    break;

                case "AWS_AlertSpoiling": AddHaulables(ColonyMapScanner.IsSpoiling); break;
                case "AWS_AlertExposedItems": AddHaulables(t => ColonyMapScanner.IsWearingOut(t, map)); break;
                case "AWS_AlertHauling": AddHaulables(null); break;
                case "AWS_AlertFilth": AddThings(map.listerFilthInHomeArea.FilthInHomeArea, null); break;

                case "AWS_AlertRipeCrops": AddRipeCrops(onlyUnroofed: false); break;
                case "AWS_AlertRipeCropsAtRisk": AddRipeCrops(onlyUnroofed: true); break;
                case "AWS_AlertUnfinishedCrops":
                    ColonyMapScanner.FindUnfinishedCropsAtRisk(map, UnfinishedCrops);
                    Zone shown = null;
                    foreach (Plant plant in UnfinishedCrops)
                    {
                        Zone field = plant.Position.GetZone(map);
                        if (field != shown) Add(plant);
                        shown = field;
                    }
                    UnfinishedCrops.Clear();
                    break;
            }

            // One plant per field or basin: they are next to each other, so clicking through each plant would not help.
            void AddRipeCrops(bool onlyUnroofed)
            {
                foreach (Zone zone in map.zoneManager.AllZones)
                    if (zone is Zone_Growing field) AddFirstRipe(field.Cells, field.GetPlantDefToGrow());
                if (onlyUnroofed) return;
                foreach (Building building in map.listerBuildings.allBuildingsColonist)
                    if (building is Building_PlantGrower basin && ColonyMapScanner.DefIsCropGrower(basin.def) && !basin.IsForbidden(Faction.OfPlayer))
                        AddFirstRipe(basin.OccupiedRect().Cells, basin.GetPlantDefToGrow());

                void AddFirstRipe(IEnumerable<IntVec3> cells, ThingDef wanted)
                {
                    foreach (IntVec3 cell in cells)
                    {
                        Plant plant = cell.GetPlant(map);
                        if (plant == null || !ColonyMapScanner.IsRipe(plant) || (wanted != null && plant.def != wanted)) continue;
                        if (onlyUnroofed && cell.Roofed(map)) continue;
                        Add(plant);
                        return;
                    }
                }
            }
        }
    }
}
