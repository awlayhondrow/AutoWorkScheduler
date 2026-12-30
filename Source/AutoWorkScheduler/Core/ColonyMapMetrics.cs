using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>What one scan of a map found. Plain numbers, so needs and assignments can be tested without the game.</summary>
    public sealed class ColonyMapMetrics
    {
        // Scanning stops counting here, and the need formulas scale to the same limits.
        internal const int MaxRipeCropCap = 40;
        internal const int MaxSowableCellCap = 60;
        internal const int MaxUrgentHaulScan = 15;
        internal const int MaxBenchesPerWork = 6;
        internal const int MaxSharedBenches = 5;
        internal const int MaxCriticalRepairs = 5;
        internal const int MaxDrills = 6;
        internal const int MaxScanners = 3;
        internal const int MaxAreaCells = 40;
        internal const int MaxMerges = 10;

        /// <summary>One bit for every skill level from 0 to 20.</summary>
        internal const int AllLevels = (1 << 21) - 1;

        /// <summary>A count for the player. "40+" when counting stopped at a limit, so it is never a wrong exact number.</summary>
        public static string Shown(int count, int limit = int.MaxValue) => count >= limit ? limit + "+" : count.ToString();

        public WorkSplits Splits = new WorkSplits();

        /// <summary>Deep drills that miners must run: none when a mod gives drilling its own job.</summary>
        public int DrillsForMiners => Splits.Drilling ? 0 : ActiveDeepDrillCount;

        /// <summary>Animals that handlers must tame: none when a mod gives taming to another job.</summary>
        public int TameOrdersForHandlers => Splits.Training || Splits.Taming ? 0 : TameCount;

        /// <summary>Animals that trainers must tame: none when taming is a job of its own.</summary>
        public int TameOrdersForTrainers => Splits.Taming ? 0 : TameCount;

        /// <summary>Everything the Construction job must do, including demolition and smoothing unless a mod split them off.</summary>
        public int BuilderTaskCount => ConstructionTaskCount + (Splits.Deconstruct ? 0 : DeconstructCount) - (Splits.Smoothing ? SmoothCount : 0);

        public int FireCount;
        public int BlightCount;
        public int FlickCount;
        public int SarDesignationCount;
        public int UrgentHaulCount;
        public int DeconstructCount;
        public int MineCount;
        public int PlantCutCount;
        public int HuntCount;
        public int TameCount;
        public int SlaughterCount;
        public int SmoothAndRemoveFloorCount;
        /// <summary>The part of SmoothAndRemoveFloorCount that is smoothing.</summary>
        public int SmoothCount;
        public int BleedingDownedCount;
        /// <summary>Downed and not in a bed. Healthy babies are left out: they always count as downed.</summary>
        public int RescueCount;
        public int HungryPatientCount;
        public int UrgentMedicalCount;
        public int RoutineMedicalCount;
        public bool HasSurgeries;
        public int BabyCount;
        public int HungryBabyCount;
        public int ChildCount;
        public int ColonyAnimalCount;
        public int RoamingAnimalCount;
        public int PrisonerCount;
        public int HungryPrisonerCount;
        public int SlaveCount;
        public int CalmableMentalBreakCount;
        public int RefuelNeededCount;
        public int CriticalRefuelCount;
        public int RearmNeededCount;
        public int CriticalRearmCount;
        /// <summary>Almost empty, but there is no fuel to bring. Only for the alert: haulers cannot help.</summary>
        public int EmptyWithoutFuelCount;
        public int TotalRefuelableCount;
        public int TotalTurretRefuelableCount;
        public int ColonistBuildingCount;
        public int RepairableBuildingCount;
        public int CriticalRepairCount;
        public int ConstructionTaskCount;
        public int ActiveDeepDrillCount;
        public int ActiveScannerCount;
        public int HaulableCount;
        public int SpoilingHaulCount;
        public int DeterioratingHaulCount;
        public int FilthCount;
        public int WeatheringRestoreCount;
        public int StudiableCount;
        public int DarkStudiableCount;
        public int ActiveFishingZoneCount;
        public int CorpseCount;
        /// <summary>Hospitality guests you chose to entertain or make friends with.</summary>
        public int GuestsToTalkToCount;
        public float EdibleNutrition;
        /// <summary>Meals that spoil. Survival packs and the like are in PackedMealNutrition.</summary>
        public float FreshMealNutrition;
        public int FreshMealCount;
        public float PackedMealNutrition;
        /// <summary>A bill for meals that spoil is waiting.</summary>
        public bool HasActiveMealBill;
        public bool HasGrowingZone;
        public int RipeCropCount;
        public int ThreatenedRipeCropCount;
        /// <summary>Far enough to harvest but not fully grown, and about to die from cold or fallout. Growers do not pick these.</summary>
        public int UnfinishedCropsAtRiskCount;
        /// <summary>Unfinished crops with an order, while cold or fallout is a danger to them. PlantCutCount has them too.</summary>
        public int EarlyHarvestCount;
        public int SowableCellCount;
        public bool HasResearchProject;
        /// <summary>A bench on this map where somebody could work on the project now. Only looked up in a small colony.</summary>
        public bool HasResearchBench;
        /// <summary>Shooting ranges and martial arts targets of Misc. Training.</summary>
        public int PracticeTargetCount;
        public int UnspecifiedWorkBills;
        public readonly Dictionary<WorkTypeDef, int> ActiveBillsByWork = new Dictionary<WorkTypeDef, int>();
        public readonly Dictionary<WorkTypeDef, int> ActiveBenchesByWork = new Dictionary<WorkTypeDef, int>();
        // Tasks that the count for their job leaves out: mech repair, painting, fermenting barrels, prisoners to question.
        public readonly Dictionary<WorkTypeDef, int> ExtraTasksByWork = new Dictionary<WorkTypeDef, int>();
        /// <summary>Damaged mechs. They are in ExtraTasksByWork too, but only mechanitors can repair them.</summary>
        public int MechsToRepair;
        private WorkTypeDef _mechRepairWork;

        /// <summary>Skill levels at which a colonist may start the waiting work, as in AllLevels. No entry when that does not matter.</summary>
        public readonly Dictionary<WorkTypeDef, int> StartableLevels = new Dictionary<WorkTypeDef, int>();

        /// <summary>The levels of bills that are closed to the most skilled colonists.</summary>
        private readonly List<(WorkTypeDef Work, int Levels)> _billsWithLimit = new List<(WorkTypeDef, int)>();

        /// <summary>Vehicles that need something, each for the job it belongs to.</summary>
        public readonly Dictionary<WorkTypeDef, int> VehicleTasksByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Sprung traps that the player ordered to rearm, for Vanilla Furniture Expanded - Security.</summary>
        public readonly Dictionary<WorkTypeDef, int> TrapsByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Entities with more activity than the player allows, for the job that suppresses them.</summary>
        public readonly Dictionary<WorkTypeDef, int> EntitiesByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Jobs with a bill or repair that only a mechanitor can do.</summary>
        public readonly HashSet<WorkTypeDef> MechanitorWork = new HashSet<WorkTypeDef>();

        /// <summary>From the last time parking was looked at. Reset leaves these three alone.</summary>
        public int VehiclesToPark;
        public readonly HashSet<int> AbleToPark = new HashSet<int>();
        public int NextParkingCountTick;

        /// <summary>Only the colonists in AbleToPark can do this job.</summary>
        public WorkTypeDef LimitedWork;

        /// <summary>
        /// Jobs without work of their own for which a task from another mod is waiting, with one such task each.
        /// </summary>
        public readonly Dictionary<WorkTypeDef, WaitingModTask> ModTasksByWork = new Dictionary<WorkTypeDef, WaitingModTask>();

        /// <summary>The reason in OwnTasks for a bill that any slave may do.</summary>
        internal const string SlaveBill = "AWS_WhySlaveBill";

        /// <summary>Tasks that only this colonist, or only a few, can do, each with the reason to show.</summary>
        public readonly Dictionary<WorkCellKey, string> OwnTasks = new Dictionary<WorkCellKey, string>();

        /// <summary>Cells to clear, from the last time they were counted. Reset leaves these two alone.</summary>
        public readonly Dictionary<WorkTypeDef, int> CellsByWork = new Dictionary<WorkTypeDef, int>();
        public int NextCellCountTick;

        /// <summary>Mechs at work, each under the one job it is busy with. Emergency jobs are left out.</summary>
        public readonly Dictionary<WorkTypeDef, int> MechsByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Jobs that mechs kept up with at the last scan. Reset leaves this alone.</summary>
        public readonly HashSet<WorkTypeDef> KeptUpByMechs = new HashSet<WorkTypeDef>();

        /// <summary>Jobs where some of the mechs above are robots from another mod.</summary>
        public readonly HashSet<WorkTypeDef> RobotWork = new HashSet<WorkTypeDef>();

        public int MechsOn(WorkTypeDef work) => work != null && MechsByWork.TryGetValue(work, out int mechs) ? mechs : 0;

        /// <summary>Counts a turret with a magazine that somebody can fill now.</summary>
        /// <returns>False when it still has enough.</returns>
        public bool AddMagazine(int rounds, int size, bool needsGunner)
        {
            TotalTurretRefuelableCount++;
            if (rounds > size / 2) return false;
            RearmNeededCount++;
            if (IsMagazineUrgent(rounds, needsGunner)) CriticalRearmCount++;
            return true;
        }

        /// <summary>It cannot fire. A turret that needs a gunner, such as a mortar, is not on guard and can wait.</summary>
        public static bool IsMagazineUrgent(int rounds, bool needsGunner) => rounds <= 0 && !needsGunner;

        internal static int Levels(int min, int max)
        {
            int bits = 0;
            for (int level = Math.Max(0, min); level <= Math.Min(20, max); level++) bits |= 1 << level;
            return bits;
        }

        internal bool AddsStartableLevels(WorkTypeDef work, int levels) =>
            !StartableLevels.TryGetValue(work, out int known) || (levels & ~known) != 0
            || (IsClosedToTheBest(levels) && !_billsWithLimit.Contains((work, levels)));

        private static bool IsClosedToTheBest(int levels) => levels != 0 && (levels & (1 << 20)) == 0;

        /// <summary>Adds work that these skill levels may start, or none when it is only for certain colonists.</summary>
        internal void AddStartableLevels(WorkTypeDef work, int levels)
        {
            if (work == null) return;
            StartableLevels.TryGetValue(work, out int known);
            StartableLevels[work] = known | levels;
            if (IsClosedToTheBest(levels) && !_billsWithLimit.Contains((work, levels))) _billsWithLimit.Add((work, levels));
        }

        /// <summary>Whether something of what is waiting is open to this colonist.</summary>
        internal bool CanStart(int pawnId, WorkTypeDef work, int level) =>
            !StartableLevels.TryGetValue(work, out int levels)
            || (levels & (1 << Math.Clamp(level, 0, 20))) != 0
            || OwnTasks.ContainsKey(new WorkCellKey(pawnId, work))
            || HasTaskForAnyone(work);

        /// <summary>The highest skill that may start every bill that is open to this level.</summary>
        internal float WaitsUpTo(WorkTypeDef work, int level)
        {
            float limit = float.MaxValue;
            for (int i = 0; i < _billsWithLimit.Count; i++)
            {
                (WorkTypeDef limited, int levels) = _billsWithLimit[i];
                if (limited == work && (levels & (1 << Math.Clamp(level, 0, 20))) != 0) limit = Math.Min(limit, BitOperations.Log2((uint)levels));
            }
            return limit;
        }

        /// <summary>
        /// This colonist needs the job, because its main worker may be someone who cannot do their task.
        /// When only slaves can do what is waiting, one of them is the main worker anyway.
        /// </summary>
        internal bool NeedsJobForOwnTask(WorkCellKey key)
        {
            if (!OwnTasks.TryGetValue(key, out string reason)) return false;
            if (reason != SlaveBill || IsOpenToAnyone(key.Work)) return true;
            foreach (KeyValuePair<WorkCellKey, string> task in OwnTasks)
                if (task.Key.Work == key.Work && task.Value != SlaveBill) return true;
            return false;
        }

        private bool IsOpenToAnyone(WorkTypeDef work) =>
            (StartableLevels.TryGetValue(work, out int levels) && levels != 0) || HasTaskForAnyone(work);

        // Tasks without a skill limit. A shared bench only matters to jobs that work on benches.
        private bool HasTaskForAnyone(WorkTypeDef work) =>
            (UnspecifiedWorkBills > 0 && (ActiveBenchesByWork.ContainsKey(work) || MechanitorWork.Contains(work)))
            || (ExtraTasksByWork.TryGetValue(work, out int extra) && extra > (work == _mechRepairWork ? MechsToRepair : 0))
            || VehicleTasksByWork.ContainsKey(work) || TrapsByWork.ContainsKey(work) || EntitiesByWork.ContainsKey(work)
            || ModTasksByWork.ContainsKey(work);

        /// <summary>The lowest and the highest level that may start the waiting work.</summary>
        internal bool LevelRange(WorkTypeDef work, out int from, out int to)
        {
            StartableLevels.TryGetValue(work, out int levels);
            from = BitOperations.TrailingZeroCount(levels);
            to = BitOperations.Log2((uint)levels);
            return levels != 0;
        }

        public void AddExtraTask(WorkTypeDef work)
        {
            if (work == null) return;
            ExtraTasksByWork.TryGetValue(work, out int count);
            ExtraTasksByWork[work] = count + 1;
        }

        /// <summary>Nothing is waiting for this job that anyone but a mechanitor could do. Known for bench jobs only.</summary>
        public bool OnlyForMechanitors(WorkTypeDef work, NeedSensorKind sensor) =>
            sensor == NeedSensorKind.WorkTableBills && MechanitorWork.Contains(work)
            && !IsOpenToAnyone(work);

        public void AddEntity(WorkTypeDef work)
        {
            if (work == null) return;
            EntitiesByWork.TryGetValue(work, out int count);
            EntitiesByWork[work] = count + 1;
        }

        public void AddMechToRepair(WorkTypeDef work)
        {
            if (work == null) return;
            AddExtraTask(work);
            MechanitorWork.Add(work);
            _mechRepairWork = work;
            MechsToRepair++;
        }

        public void AddVehicleTask(WorkTypeDef work)
        {
            if (work == null) return;
            VehicleTasksByWork.TryGetValue(work, out int count);
            VehicleTasksByWork[work] = count + 1;
        }

        public void AddTrap(WorkTypeDef work)
        {
            if (work == null) return;
            TrapsByWork.TryGetValue(work, out int count);
            TrapsByWork[work] = count + 1;
        }

        public void AddModTask(WorkTypeDef work, string name, bool mechsCanDoIt)
        {
            // One that needs a colonist matters more, because mechs do not take it over.
            if (!ModTasksByWork.TryGetValue(work, out WaitingModTask known) || (known.MechsCanDoIt && !mechsCanDoIt))
                ModTasksByWork[work] = new WaitingModTask(name, mechsCanDoIt);
        }

        public void Reset()
        {
            FireCount = 0;
            BlightCount = 0;
            FlickCount = 0;
            SarDesignationCount = 0;
            UrgentHaulCount = 0;
            DeconstructCount = 0;
            MineCount = 0;
            PlantCutCount = 0;
            HuntCount = 0;
            TameCount = 0;
            SlaughterCount = 0;
            SmoothAndRemoveFloorCount = 0;
            SmoothCount = 0;
            BleedingDownedCount = 0;
            RescueCount = 0;
            HungryPatientCount = 0;
            UrgentMedicalCount = 0;
            RoutineMedicalCount = 0;
            HasSurgeries = false;
            BabyCount = 0;
            HungryBabyCount = 0;
            ChildCount = 0;
            ColonyAnimalCount = 0;
            RoamingAnimalCount = 0;
            PrisonerCount = 0;
            HungryPrisonerCount = 0;
            SlaveCount = 0;
            CalmableMentalBreakCount = 0;
            RefuelNeededCount = 0;
            CriticalRefuelCount = 0;
            RearmNeededCount = 0;
            CriticalRearmCount = 0;
            EmptyWithoutFuelCount = 0;
            TotalRefuelableCount = 0;
            TotalTurretRefuelableCount = 0;
            ColonistBuildingCount = 0;
            RepairableBuildingCount = 0;
            CriticalRepairCount = 0;
            ConstructionTaskCount = 0;
            ActiveDeepDrillCount = 0;
            ActiveScannerCount = 0;
            HaulableCount = 0;
            SpoilingHaulCount = 0;
            DeterioratingHaulCount = 0;
            FilthCount = 0;
            WeatheringRestoreCount = 0;
            StudiableCount = 0;
            DarkStudiableCount = 0;
            ActiveFishingZoneCount = 0;
            CorpseCount = 0;
            GuestsToTalkToCount = 0;
            EdibleNutrition = 0f;
            FreshMealNutrition = 0f;
            FreshMealCount = 0;
            PackedMealNutrition = 0f;
            HasActiveMealBill = false;
            HasGrowingZone = false;
            RipeCropCount = 0;
            ThreatenedRipeCropCount = 0;
            UnfinishedCropsAtRiskCount = 0;
            EarlyHarvestCount = 0;
            SowableCellCount = 0;
            HasResearchProject = false;
            HasResearchBench = false;
            PracticeTargetCount = 0;
            UnspecifiedWorkBills = 0;
            ActiveBillsByWork.Clear();
            ActiveBenchesByWork.Clear();
            ExtraTasksByWork.Clear();
            MechsToRepair = 0;
            StartableLevels.Clear();
            _billsWithLimit.Clear();
            VehicleTasksByWork.Clear();
            TrapsByWork.Clear();
            EntitiesByWork.Clear();
            MechanitorWork.Clear();
            ModTasksByWork.Clear();
            OwnTasks.Clear();
            MechsByWork.Clear();
            RobotWork.Clear();
        }
    }

    public readonly struct WaitingModTask
    {
        public readonly string Name;
        public readonly bool MechsCanDoIt;

        public WaitingModTask(string name, bool mechsCanDoIt)
        {
            Name = name;
            MechsCanDoIt = mechsCanDoIt;
        }
    }

    /// <summary>
    /// Which tasks another mod has split into their own job. The vanilla job stops counting those,
    /// so the same work is never assigned twice.
    /// </summary>
    public sealed class WorkSplits
    {
        public bool Repair;
        public bool Refueling;
        public bool Rearming;
        public bool Deconstruct;
        public bool Nursing;
        /// <summary>Both training and taming.</summary>
        public bool Training;
        public bool Taming;
        public bool Harvesting;
        public bool Drilling;
        public bool GeneralHauling;
        public bool Scanning;
        public bool Smoothing;

        /// <summary>
        /// Job Splitter keeps the jobs a player switches off, but hides them and gives their tasks back to the
        /// normal job. It also empties Complex Jobs' matching jobs, which stay visible. A visible job without tasks
        /// only counts as off when its work is known, because other mods may run theirs in their own way.
        /// </summary>
        public static bool IsSwitchedOff(WorkTypeDef work, WorkScheduleProfileDef profile = null) =>
            work.workGiversByPriority.Count == 0
            && (!work.visible || (profile != null && profile.sensor != NeedSensorKind.Generic));

        public static WorkSplits From(Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles) =>
            From(profiles.Where(p => !IsSwitchedOff(p.Key, p.Value)).Select(p => p.Value));

        public static WorkSplits From(IEnumerable<WorkScheduleProfileDef> profiles)
        {
            var splits = new WorkSplits();
            foreach (WorkScheduleProfileDef profile in profiles)
            {
                switch (profile?.sensor)
                {
                    case NeedSensorKind.Maintenance:
                        splits.Repair = splits.Refueling = splits.Rearming = true;
                        break;
                    case NeedSensorKind.Repair: splits.Repair = true; break;
                    case NeedSensorKind.RefuelAndRearm: splits.Refueling = splits.Rearming = true; break;
                    case NeedSensorKind.Refueling: splits.Refueling = true; break;
                    case NeedSensorKind.Rearming: splits.Rearming = true; break;
                    case NeedSensorKind.Deconstruct: splits.Deconstruct = true; break;
                    case NeedSensorKind.MedicalNursing: splits.Nursing = true; break;
                    case NeedSensorKind.AnimalTraining: splits.Training = true; break;
                    case NeedSensorKind.Taming: splits.Taming = true; break;
                    case NeedSensorKind.Harvesting: splits.Harvesting = true; break;
                    case NeedSensorKind.Drilling: splits.Drilling = true; break;
                    case NeedSensorKind.GeneralHauling: splits.GeneralHauling = true; break;
                    case NeedSensorKind.Scanning: splits.Scanning = true; break;
                    case NeedSensorKind.Smoothing: splits.Smoothing = true; break;
                }
            }
            return splits;
        }
    }
}
