using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Says how much work is waiting for a job, in numbers a player can check on the map.
    /// Follows the same order as ColonyNeedFormulas, so the number shown is the one that set the need.
    /// </summary>
    public static class WorkAmounts
    {
        // What an adult colonist eats in a day.
        private const float NutritionPerDay = 1.6f;

        public static void Describe(ColonyMapMetrics m, WorkTypeDef work, NeedSensorKind sensor, int colonistCount, float need, List<Reason> reasons)
        {
            int pop = Math.Max(1, colonistCount);
            int before = reasons.Count;

            // Adds the count if there is any, and says whether it did.
            bool Add(string key, int count, int limit = int.MaxValue)
            {
                if (count <= 0) return false;
                reasons.Add(new Reason(key, ColonyMapMetrics.Shown(count, limit)));
                return true;
            }
            void AddFood() => reasons.Add(new Reason("AWS_WorkFoodDays", PriorityExplainer.Number(m.EdibleNutrition / (pop * NutritionPerDay))));

            bool AddRefuel() => Add("AWS_WorkFuelCritical", m.CriticalRefuelCount) || Add("AWS_WorkFuel", m.RefuelNeededCount);
            bool AddRearm() => Add("AWS_WorkAmmoCritical", m.CriticalRearmCount) || Add("AWS_WorkAmmo", m.RearmNeededCount);
            bool AddRepair() => Add("AWS_WorkRepairCritical", m.CriticalRepairCount, ColonyMapMetrics.MaxCriticalRepairs) || Add("AWS_WorkRepair", m.RepairableBuildingCount);
            bool AddHarvest() => Add("AWS_WorkRipeAtRisk", m.ThreatenedRipeCropCount, ColonyMapMetrics.MaxRipeCropCap) || Add("AWS_WorkRipe", m.RipeCropCount, ColonyMapMetrics.MaxRipeCropCap);
            void AddOther()
            {
                m.ExtraTasksByWork.TryGetValue(work, out int otherTasks);
                Add("AWS_WorkOther", otherTasks);
            }
            void AddBenches()
            {
                m.ActiveBenchesByWork.TryGetValue(work, out int benches);
                Add("AWS_WorkBenches", benches, ColonyMapMetrics.MaxBenchesPerWork);
            }
            void AddHaul()
            {
                Add("AWS_WorkHaul", m.HaulableCount);
                Add("AWS_WorkSpoiling", m.SpoilingHaulCount, ColonyMapMetrics.MaxUrgentHaulScan);
                Add("AWS_WorkWearing", m.DeterioratingHaulCount, ColonyMapMetrics.MaxUrgentHaulScan);
            }

            m.VehicleTasksByWork.TryGetValue(work, out int vehicles);
            Add("AWS_WorkVehicles", vehicles);
            m.TrapsByWork.TryGetValue(work, out int traps);
            Add("AWS_WorkTraps", traps);
            m.EntitiesByWork.TryGetValue(work, out int entities);
            Add("AWS_WorkEntities", entities);

            // Only there when nothing else is waiting for the job, so it is what set the need.
            if (m.ModTasksByWork.TryGetValue(work, out WaitingModTask modTask))
                reasons.Add(new Reason("AWS_WorkModTask", modTask.Name));

            if (work.defName == "Flicker")
            {
                Add("AWS_WorkSwitches", m.FlickCount);
            }
            else if (work.defName == "Hunting")
            {
                if (Add("AWS_WorkHunt", m.HuntCount)) AddFood();
            }
            else if (work.defName == "PlantCutting" && Add("AWS_WorkBlight", m.BlightCount))
            {
            }
            else
            {
                switch (sensor)
                {
                    case NeedSensorKind.Firefighting:
                        Add("AWS_WorkFires", m.FireCount);
                        break;
                    case NeedSensorKind.FieldRescue:
                        Add("AWS_WorkRescue", Math.Max(m.BleedingDownedCount, m.SarDesignationCount));
                        break;
                    case NeedSensorKind.Casevac:
                        Add("AWS_WorkRescue", Math.Max(m.SarDesignationCount, m.RescueCount));
                        break;
                    case NeedSensorKind.MedicalEmergency:
                        bool emergency = Add("AWS_WorkPatientsUrgent", Math.Max(m.UrgentMedicalCount, m.BleedingDownedCount))
                            || Add("AWS_WorkRescue", m.RescueCount)
                            || (!m.Splits.Nursing && Add("AWS_WorkPatientsHungry", m.HungryPatientCount));
                        if (!emergency) Add("AWS_WorkPatients", m.RoutineMedicalCount);
                        break;
                    case NeedSensorKind.MedicalNursing:
                        Add("AWS_WorkPatientsHungry", m.HungryPatientCount);
                        Add("AWS_WorkPatients", m.UrgentMedicalCount + m.RoutineMedicalCount);
                        break;
                    case NeedSensorKind.MedicalSurgery:
                        if (m.HasSurgeries) reasons.Add(new Reason("AWS_WorkSurgery"));
                        break;
                    case NeedSensorKind.Childcare:
                        Add("AWS_WorkBabiesHungry", m.HungryBabyCount);
                        Add("AWS_WorkBabies", m.BabyCount);
                        Add("AWS_WorkChildren", m.ChildCount);
                        break;
                    case NeedSensorKind.Teaching: Add("AWS_WorkChildren", m.ChildCount); break;
                    case NeedSensorKind.UrgentHaul:
                        Add("AWS_WorkHaulUrgent", m.UrgentHaulCount);
                        break;

                    case NeedSensorKind.Cooking:
                        if (m.HasActiveMealBill)
                        {
                            string meals = PriorityExplainer.Number(m.FreshMealCount);
                            reasons.Add(new Reason(ColonyAlerts.MealsLow(m, pop) ? "AWS_WorkMealsLow" : "AWS_WorkMeals", meals, PriorityExplainer.Number(pop)));
                        }
                        AddFood();
                        AddBenches();
                        break;

                    case NeedSensorKind.Refueling: AddRefuel(); break;
                    case NeedSensorKind.Rearming: AddRearm(); break;
                    case NeedSensorKind.RefuelAndRearm:
                        AddRefuel();
                        AddRearm();
                        break;
                    case NeedSensorKind.Repair: AddRepair(); break;
                    case NeedSensorKind.Maintenance:
                        AddRepair();
                        AddRefuel();
                        AddRearm();
                        break;

                    case NeedSensorKind.Construction:
                        Add("AWS_WorkBuild", m.BuilderTaskCount);
                        if (!m.Splits.Repair) AddRepair();
                        break;
                    case NeedSensorKind.Deconstruct: Add("AWS_WorkDeconstruct", m.DeconstructCount); break;
                    case NeedSensorKind.ConstructionDelivery: Add("AWS_WorkDeliver", m.ConstructionTaskCount - m.SmoothAndRemoveFloorCount); break;
                    case NeedSensorKind.Mining:
                        Add("AWS_WorkMine", m.MineCount);
                        Add("AWS_WorkDrills", m.DrillsForMiners, ColonyMapMetrics.MaxDrills);
                        break;
                    case NeedSensorKind.Drilling: Add("AWS_WorkDrills", m.ActiveDeepDrillCount, ColonyMapMetrics.MaxDrills); break;

                    case NeedSensorKind.PlantCutting:
                        if (Add("AWS_WorkBlight", m.BlightCount)) break;
                        Add("AWS_WorkEarlyHarvest", m.EarlyHarvestCount);
                        Add("AWS_WorkCut", m.PlantCutCount - m.EarlyHarvestCount);
                        break;
                    case NeedSensorKind.Growing:
                        if (!m.HasGrowingZone) break;
                        if (!m.Splits.Harvesting) AddHarvest();
                        Add("AWS_WorkSow", m.SowableCellCount, ColonyMapMetrics.MaxSowableCellCap);
                        break;
                    case NeedSensorKind.Harvesting: AddHarvest(); break;

                    case NeedSensorKind.Warden:
                        Add("AWS_WorkBreaks", m.CalmableMentalBreakCount);
                        Add("AWS_WorkPrisonersHungry", m.HungryPrisonerCount);
                        Add("AWS_WorkPrisoners", m.PrisonerCount);
                        Add("AWS_WorkSlaves", m.SlaveCount);
                        break;
                    case NeedSensorKind.Recruiting: Add("AWS_WorkPrisoners", m.PrisonerCount); break;
                    case NeedSensorKind.Guests: Add("AWS_WorkGuests", m.GuestsToTalkToCount); break;
                    case NeedSensorKind.Handling:
                        Add("AWS_WorkLoose", m.RoamingAnimalCount);
                        Add("AWS_WorkAnimalOrders", m.SlaughterCount + m.TameOrdersForHandlers);
                        Add("AWS_WorkAnimals", m.ColonyAnimalCount);
                        break;
                    case NeedSensorKind.AnimalTraining:
                        Add("AWS_WorkAnimalOrders", m.TameOrdersForTrainers);
                        Add("AWS_WorkAnimals", m.ColonyAnimalCount);
                        break;

                    case NeedSensorKind.TrainingOnly: Add("AWS_WorkAnimals", m.ColonyAnimalCount); break;
                    case NeedSensorKind.Taming: Add("AWS_WorkTame", m.TameCount); break;

                    case NeedSensorKind.WorkTableBills:
                        AddBenches();
                        Add("AWS_WorkBenchesShared", m.UnspecifiedWorkBills, ColonyMapMetrics.MaxSharedBenches);
                        AddOther();
                        break;
                    case NeedSensorKind.Mortuary:
                        Add("AWS_WorkBodies", m.CorpseCount);
                        AddBenches();
                        break;

                    case NeedSensorKind.GeneralHauling:
                        AddHaul();
                        AddBenches();
                        AddOther();
                        break;
                    case NeedSensorKind.Hauling:
                        if (!m.Splits.GeneralHauling) AddHaul();
                        AddBenches();
                        AddOther();
                        if (!m.Splits.Refueling) AddRefuel();
                        if (!m.Splits.Rearming) AddRearm();
                        break;
                    case NeedSensorKind.Cleaning:
                        Add("AWS_WorkFilth", m.FilthCount);
                        Add("AWS_WorkRestore", m.WeatheringRestoreCount);
                        break;

                    case NeedSensorKind.Research:
                        if (m.HasResearchProject) reasons.Add(new Reason("AWS_WorkResearch"));
                        Add("AWS_WorkStudy", m.StudiableCount);
                        if (!m.Splits.Scanning) Add("AWS_WorkScanners", m.ActiveScannerCount, ColonyMapMetrics.MaxScanners);
                        break;
                    case NeedSensorKind.Scanning: Add("AWS_WorkScanners", m.ActiveScannerCount, ColonyMapMetrics.MaxScanners); break;
                    case NeedSensorKind.DarkStudy:
                        Add("AWS_WorkStudy", m.DarkStudiableCount);
                        AddOther();
                        break;
                    case NeedSensorKind.Fishing:
                        if (Add("AWS_WorkFishing", m.ActiveFishingZoneCount)) AddFood();
                        break;

                    case NeedSensorKind.Rescuing: Add("AWS_WorkRescue", m.RescueCount); break;
                    case NeedSensorKind.Smoothing: Add("AWS_WorkSmooth", m.SmoothCount); break;
                    case NeedSensorKind.CountedTasks:
                    case NeedSensorKind.Merging:
                        m.ExtraTasksByWork.TryGetValue(work, out int counted);
                        Add("AWS_WorkTasks", counted, sensor == NeedSensorKind.Merging ? ColonyMapMetrics.MaxMerges : int.MaxValue);
                        break;
                    case NeedSensorKind.AreaClearing:
                        m.CellsByWork.TryGetValue(work, out int cells);
                        Add("AWS_WorkCells", cells, ColonyMapMetrics.MaxAreaCells);
                        break;
                    case NeedSensorKind.OwnTasks: reasons.Add(new Reason("AWS_WorkOwn")); break;

                    case NeedSensorKind.SpareTime: Add("AWS_WorkSpareTime", m.PracticeTargetCount); break;

                    case NeedSensorKind.VehiclesOnly: break;

                    default:
                        if (vehicles == 0) reasons.Add(new Reason("AWS_WorkUnknown"));
                        break;
                }
            }

            if (reasons.Count == before) reasons.Add(new Reason(need >= 0.15f ? "AWS_WorkReady" : "AWS_WorkNone"));
        }
    }
}