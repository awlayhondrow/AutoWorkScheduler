using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Counts the robots of Misc. Robots like the game's mechs. No mechanitor controls them, and they need no Biotech.
    /// Only for hauling and cleaning.
    /// </summary>
    internal static class RobotBridge
    {
        private static Type _robotType;
        private static Type _robotDefType;
        private static Func<object, Building> _station;
        private static Func<object, bool> _isCharging;
        private static Func<object, IList> _jobsOf;
        private static Func<object, WorkTypeDef> _work;
        private static Func<object, int> _priority;
        private static JobDef _goCharge;
        private static JobDef _goShutDown;

        // The jobs of one robot at a time.
        private static readonly List<WorkTypeDef> _jobs = new List<WorkTypeDef>();
        private static readonly Dictionary<WorkTypeDef, int> _priorities = new Dictionary<WorkTypeDef, int>();

        public static void Resolve()
        {
            _robotType = null;
            Type robot = AccessTools.TypeByName("AIRobot.X2_AIRobot");
            if (robot == null) return;

            try
            {
                _robotDefType = Class("AIRobot.X2_ThingDef_AIRobot");
                Type job = Class("AIRobot.X2_ThingDef_AIRobot+RobotWorkTypes");
                _station = VehicleBridge.Reader<Building>(robot, "rechargeStation");
                _isCharging = VehicleBridge.Reader<bool>(robot, "rechargeStation.isRechargeActive");
                _jobsOf = VehicleBridge.Reader<IList>(_robotDefType, "robotWorkTypes");
                _work = VehicleBridge.Reader<WorkTypeDef>(job, "workTypeDef");
                _priority = VehicleBridge.Reader<int>(job, "priority");
                _goCharge = DefDatabase<JobDef>.GetNamedSilentFail("AIRobot_GoRecharge");
                _goShutDown = DefDatabase<JobDef>.GetNamedSilentFail("AIRobot_GoDespawn");
                _robotType = robot;
            }
            catch (Exception e)
            {
                GiveUp(e);
            }
        }

        /// <summary>
        /// Counts each working robot once, for the first job in its own order that has work left for one more,
        /// if that is hauling or cleaning.
        /// </summary>
        public static void Assign(Map map, ColonyMapMetrics m)
        {
            if (_robotType == null) return;
            try
            {
                List<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn robot = pawns[i];
                    if (!IsReady(robot, map) || _isCharging(robot)) continue;
                    JobDef doing = robot.CurJobDef;
                    if (doing != null && (doing == _goCharge || doing == _goShutDown)) continue;
                    ReadJobs(robot);
                    WorkTypeDef chosen = MechCoverage.BestJob(m, _priorities, _jobs, (all, job) => all[job], WorkProfileRegistry.GetProfile);
                    if (chosen != null) m.MechsByWork[chosen] = m.MechsOn(chosen) + 1;
                }
            }
            catch (Exception e)
            {
                GiveUp(e);
            }
            MechCoverage.KeepSimpleRobots(m, WorkProfileRegistry.GetProfile);
        }

        /// <summary>Robots that can haul or clean, also while they charge. None for other jobs.</summary>
        public static int CountFor(Map map, WorkTypeDef work)
        {
            if (_robotType == null || !MechCoverage.IsSimple(WorkProfileRegistry.GetProfile(work)?.sensor ?? NeedSensorKind.Generic)) return 0;
            int count = 0;
            List<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < pawns.Count; i++)
            {
                if (!IsReady(pawns[i], map)) continue;
                ReadJobs(pawns[i]);
                if (_priorities.TryGetValue(work, out int priority) && priority > 0) count++;
            }
            return count;
        }

        // Without a station on this map, it soon runs out of power.
        private static bool IsReady(Pawn pawn, Map map) =>
            _robotType.IsInstanceOfType(pawn) && !pawn.Dead && !pawn.Downed && !pawn.Drafted && !pawn.InMentalState
            && _station(pawn) is Building station && station.Spawned && station.Map == map;

        // Not from the work settings, which are the same for all of a robot's jobs.
        private static void ReadJobs(Pawn robot)
        {
            _jobs.Clear();
            _priorities.Clear();
            if (!_robotDefType.IsInstanceOfType(robot.def) || !(_jobsOf(robot.def) is IList list)) return;
            // Not foreach, which would need memory for every robot.
            for (int i = 0; i < list.Count; i++)
            {
                object entry = list[i];
                WorkTypeDef work = _work(entry);
                // The mod itself goes by the first entry of a job.
                if (work != null && _priorities.TryAdd(work, _priority(entry))) _jobs.Add(work);
            }
        }

        private static Type Class(string name) => AccessTools.TypeByName(name) ?? throw new TypeLoadException(name);

        private static void GiveUp(Exception e)
        {
            _robotType = null;
            Log.Warning($"[AutoWorkScheduler] Misc. Robots has changed, so its robots are not counted: {e.Message}");
        }
    }
}
