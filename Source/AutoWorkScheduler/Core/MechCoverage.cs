using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>How much of a job mechs take off the colonists' hands.</summary>
    public static class MechCoverage
    {
        // Below the point where a job asks for extra helpers.
        private const float CoveredNeed = 0.60f;
        private const int UrgentItemsPerMech = 4;

        /// <summary>Emergency jobs always keep their colonists.</summary>
        public static bool CanStandIn(WorkScheduleProfileDef profile) => profile == null || !profile.alwaysAssignOnEmergency;

        /// <summary>How much a job needs one more mech: 2 when it has work left for another, 1 when idle mechs stand by there, 0 otherwise.</summary>
        public static int Rank(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor)
        {
            if (RoomFor(m, work, sensor) > m.MechsOn(work)) return 2;
            return IsSimple(sensor) ? 1 : 0;
        }

        /// <summary>The job a mech or robot is busy with: the first in its own order that has work left for one more. Null when it has none.</summary>
        public static WorkTypeDef BestJob<T>(ColonyMapMetrics m, T worker, List<WorkTypeDef> jobs, Func<T, WorkTypeDef, int> priorityOf, Func<WorkTypeDef, WorkScheduleProfileDef> profileOf)
        {
            WorkTypeDef chosen = null;
            int chosenRank = 0;
            int chosenPriority = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                WorkTypeDef job = jobs[i];
                int priority = priorityOf(worker, job);
                if (priority <= 0) continue;
                WorkScheduleProfileDef profile = profileOf(job);
                if (!CanStandIn(profile)) continue;

                int rank = Rank(m, job, profile?.sensor ?? NeedSensorKind.Generic);
                // Between equals, the order in which the game lets it do them.
                bool better = chosen == null || rank > chosenRank
                    || (rank == chosenRank && (priority < chosenPriority || (priority == chosenPriority && job.naturalPriority > chosen.naturalPriority)));
                if (!better) continue;
                chosen = job;
                chosenRank = rank;
                chosenPriority = priority;
            }
            return chosen;
        }

        /// <summary>
        /// Call while only robots are counted. One that builds or cooks was counted there so that the next one finds
        /// other work, but colonists keep those jobs.
        /// </summary>
        public static void KeepSimpleRobots(ColonyMapMetrics m, Func<WorkTypeDef, WorkScheduleProfileDef> profileOf)
        {
            foreach (WorkTypeDef work in m.MechsByWork.Keys)
                if (!IsSimple(profileOf(work)?.sensor ?? NeedSensorKind.Generic)) m.MechsByWork.Remove(work);
            m.RobotWork.UnionWith(m.MechsByWork.Keys);
        }

        /// <summary>Hauling and cleaning, which need no skill.</summary>
        public static bool IsSimple(NeedSensorKind sensor) =>
            sensor == NeedSensorKind.Hauling || sensor == NeedSensorKind.GeneralHauling || sensor == NeedSensorKind.Cleaning;

        // How many mechs the waiting tasks can keep busy. Leaves out what mechs cannot do, such as drilling.
        private static int RoomFor(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor)
        {
            m.ActiveBenchesByWork.TryGetValue(work, out int benches);
            switch (sensor)
            {
                case NeedSensorKind.Hauling:
                case NeedSensorKind.GeneralHauling:
                    int room = benches;
                    if (sensor == NeedSensorKind.GeneralHauling || !m.Splits.GeneralHauling)
                        room += Math.Max(PerWorker(m.HaulableCount, 12), PerWorker(m.SpoilingHaulCount + m.DeterioratingHaulCount, UrgentItemsPerMech));
                    if (sensor == NeedSensorKind.Hauling)
                    {
                        if (!m.Splits.Refueling) room += m.RefuelNeededCount;
                        if (!m.Splits.Rearming) room += m.RearmNeededCount;
                    }
                    return room;
                case NeedSensorKind.UrgentHaul: return PerWorker(m.UrgentHaulCount, UrgentItemsPerMech);
                case NeedSensorKind.Cleaning: return PerWorker(m.FilthCount + m.WeatheringRestoreCount * 3, 15);
                case NeedSensorKind.Refueling: return m.RefuelNeededCount;
                case NeedSensorKind.Rearming: return m.RearmNeededCount;
                case NeedSensorKind.RefuelAndRearm: return m.RefuelNeededCount + m.RearmNeededCount;
                case NeedSensorKind.Repair: return m.RepairableBuildingCount;
                case NeedSensorKind.Maintenance: return m.RepairableBuildingCount + m.RefuelNeededCount + m.RearmNeededCount;
                case NeedSensorKind.Construction: return PerWorker(m.BuilderTaskCount, 6) + (m.Splits.Repair ? 0 : m.RepairableBuildingCount);
                case NeedSensorKind.Deconstruct: return PerWorker(m.DeconstructCount, 6);
                case NeedSensorKind.ConstructionDelivery: return PerWorker(m.ConstructionTaskCount - m.SmoothAndRemoveFloorCount, 6);
                case NeedSensorKind.Mining: return PerWorker(m.MineCount, 8);
                case NeedSensorKind.PlantCutting: return PerWorker(m.PlantCutCount + m.BlightCount, 8);
                case NeedSensorKind.Harvesting: return PerWorker(m.RipeCropCount, 4);
                case NeedSensorKind.Growing: return PerWorker(m.SowableCellCount, 8) + (m.Splits.Harvesting ? 0 : PerWorker(m.RipeCropCount, 4));
                case NeedSensorKind.Cooking: return benches;
                case NeedSensorKind.WorkTableBills: return benches + m.UnspecifiedWorkBills;
                case NeedSensorKind.Mortuary: return benches > 0 ? benches : PerWorker(m.CorpseCount, 6);
                case NeedSensorKind.Smoothing: return PerWorker(m.SmoothCount, 6);
                case NeedSensorKind.CountedTasks:
                case NeedSensorKind.Merging: return m.ExtraTasksByWork.TryGetValue(work, out int counted) ? PerWorker(counted, 3) : 0;
                case NeedSensorKind.AreaClearing: return m.CellsByWork.TryGetValue(work, out int cells) ? PerWorker(cells, 20) : 0;
                case NeedSensorKind.Research: return m.HasResearchProject ? int.MaxValue : 0;
                default: return 0;
            }
        }

        private static int PerWorker(int tasks, int each) => tasks <= 0 ? 0 : (tasks + each - 1) / each;

        /// <summary>
        /// Mechs keep up with the whole job, so a colonist is only the backup. Hauling and cleaning only:
        /// other jobs keep a colonist in charge, because mechs work at a fixed skill and cannot do every task.
        /// </summary>
        public static bool Covers(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor)
        {
            if (!IsSimple(sensor)) return false;
            int mechs = m.MechsOn(work);
            // Mechs that kept up may fall a little behind, or the job would jump back and forth between them and a colonist.
            int enoughFor = m.KeptUpByMechs.Contains(work) ? mechs + 1 : mechs;
            return mechs > 0
                // Such as fermenting barrels, which mechs cannot empty.
                && !m.ExtraTasksByWork.ContainsKey(work)
                && !m.VehicleTasksByWork.ContainsKey(work)
                && !m.TrapsByWork.ContainsKey(work)
                && !m.EntitiesByWork.ContainsKey(work)
                && !(m.ModTasksByWork.TryGetValue(work, out WaitingModTask modTask) && !modTask.MechsCanDoIt)
                && WorkersLeft(m, sensor, enoughFor, 0) <= 0;
        }

        /// <summary>Call once per scan, when everything is counted.</summary>
        public static void Remember(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor)
        {
            if (Covers(m, work, sensor)) m.KeptUpByMechs.Add(work);
            else m.KeptUpByMechs.Remove(work);
        }

        /// <summary>A job that mechs keep up with is no crunch, however much is waiting.</summary>
        public static float LimitNeed(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor, float need) =>
            need > CoveredNeed && Covers(m, work, sensor) ? CoveredNeed : need;

        /// <summary>How many of the workers a job has tasks for are left to colonists.</summary>
        public static int WorkersLeft(ColonyMapMetrics m, NeedSensorKind sensor, int mechs, int taskCap)
        {
            switch (sensor)
            {
                case NeedSensorKind.Hauling:
                case NeedSensorKind.GeneralHauling:
                    int left = 0;
                    if (sensor == NeedSensorKind.GeneralHauling || !m.Splits.GeneralHauling)
                    {
                        int urgent = m.SpoilingHaulCount + m.DeterioratingHaulCount;
                        left = Math.Max(0, Math.Max((m.HaulableCount + 11) / 12 - mechs, urgent - mechs * UrgentItemsPerMech));
                    }
                    if (sensor == NeedSensorKind.Hauling)
                    {
                        // Empty generators and turrets are too important to wait for a mech.
                        if (!m.Splits.Refueling) left += m.CriticalRefuelCount;
                        if (!m.Splits.Rearming) left += m.CriticalRearmCount;
                    }
                    return left;
                case NeedSensorKind.Cleaning:
                    return Math.Max(0, (m.FilthCount + m.WeatheringRestoreCount * 3 + 14) / 15 - mechs);
                default:
                    return Math.Max(0, taskCap - mechs);
            }
        }
    }
}
