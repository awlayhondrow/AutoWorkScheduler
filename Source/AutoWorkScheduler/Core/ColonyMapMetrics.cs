using System.Collections.Generic;
using System.Linq;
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

        /// <summary>A count for the player. "40+" when counting stopped at a limit, so it is never a wrong exact number.</summary>
        public static string Shown(int count, int limit = int.MaxValue) => count >= limit ? limit + "+" : count.ToString();

        public WorkSplits Splits = new WorkSplits();

        /// <summary>Deep drills that miners must run: none when a mod gives drilling its own job.</summary>
        public int DrillsForMiners => Splits.Drilling ? 0 : ActiveDeepDrillCount;

        /// <summary>Animals that handlers must tame: none when a mod gives taming to another job.</summary>
        public int TameOrdersForHandlers => Splits.Training || Splits.Taming ? 0 : TameCount;

        /// <summary>Everything the Construction job must do, including demolition unless a mod split it off.</summary>
        public int BuilderTaskCount => ConstructionTaskCount + (Splits.Deconstruct ? 0 : DeconstructCount);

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
        public int SowableCellCount;
        public bool HasResearchProject;
        public int UnspecifiedWorkBills;
        public readonly Dictionary<WorkTypeDef, int> ActiveBillsByWork = new Dictionary<WorkTypeDef, int>();
        public readonly Dictionary<WorkTypeDef, int> ActiveBenchesByWork = new Dictionary<WorkTypeDef, int>();
        // Tasks that belong to a bench job but have no bill: mech repair, painting, fermenting barrels.
        public readonly Dictionary<WorkTypeDef, int> ExtraTasksByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Mechs at work, each under the one job it is busy with. Emergency jobs are left out.</summary>
        public readonly Dictionary<WorkTypeDef, int> MechsByWork = new Dictionary<WorkTypeDef, int>();

        /// <summary>Jobs that mechs kept up with at the last scan. Reset leaves this alone.</summary>
        public readonly HashSet<WorkTypeDef> KeptUpByMechs = new HashSet<WorkTypeDef>();

        public int MechsOn(WorkTypeDef work) => work != null && MechsByWork.TryGetValue(work, out int mechs) ? mechs : 0;

        public void AddExtraTask(WorkTypeDef work)
        {
            if (work == null) return;
            ExtraTasksByWork.TryGetValue(work, out int count);
            ExtraTasksByWork[work] = count + 1;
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
            SowableCellCount = 0;
            HasResearchProject = false;
            UnspecifiedWorkBills = 0;
            ActiveBillsByWork.Clear();
            ActiveBenchesByWork.Clear();
            ExtraTasksByWork.Clear();
            MechsByWork.Clear();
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
                }
            }
            return splits;
        }
    }
}
