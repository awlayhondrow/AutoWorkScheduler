using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Turns scan results into a need per job: 0 is no work, 1.05 and up is a crunch.</summary>
    public static class ColonyNeedFormulas
    {
        // Enough for one main worker, not for helpers.
        private const float ModTaskNeed = 0.45f;
        // The same for bills to cremate or burn something, which count as hauling.
        internal const float HaulBillNeed = 0.55f;
        // Without patients.
        internal const float QuietDoctorNeed = 0.85f;
        // Below this many colonists, the researcher is kept free.
        internal const int SmallColony = 8;

        public static float EvaluateNeed(ColonyMapMetrics m, WorkTypeDef workType, NeedSensorKind sensor, int colonistCount)
        {
            float need = NeedFromScan(m, workType, sensor, colonistCount);
            return need < ModTaskNeed && m.ModTasksByWork.ContainsKey(workType) ? ModTaskNeed : need;
        }

        /// <summary>The need without tasks that only another mod knows about.</summary>
        internal static float NeedFromScan(ColonyMapMetrics m, WorkTypeDef workType, NeedSensorKind sensor, int colonistCount) =>
            Math.Max(Math.Max(NeedFromCounts(m, workType, sensor, colonistCount), WaitingNeed(m.EntitiesByWork, workType)),
                Math.Max(WaitingNeed(m.VehicleTasksByWork, workType), WaitingNeed(m.TrapsByWork, workType)));

        private static float NeedFromCounts(ColonyMapMetrics m, WorkTypeDef workType, NeedSensorKind sensor, int colonistCount)
        {
            WorkSplits splits = m.Splits;
            int safePop = Math.Max(1, colonistCount);

            if (m.BlightCount > 0 && workType.defName == "PlantCutting")
            {
                return Math.Min(1.40f, 1.15f + Clamp01(m.BlightCount / (safePop * 6f)) * 0.25f);
            }

            if (m.FlickCount > 0 && workType.defName == "Flicker")
            {
                return Math.Min(1.35f, 1.15f + (m.FlickCount * 0.05f));
            }

            if (workType.defName == "Hunting")
            {
                if (m.HuntCount == 0) return 0.0f;
                if (m.EdibleNutrition <= safePop * 1.5f)
                    return Math.Min(1.30f, 1.12f + Clamp01(m.HuntCount / 6f) * 0.18f);
                return Math.Min(1.10f, 0.55f + Clamp01(m.HuntCount / Math.Max(4f, safePop * 1.2f)) * 0.55f);
            }

            switch (sensor)
            {
                case NeedSensorKind.Firefighting:
                    return m.FireCount > 0 ? 1.5f : 0.95f;

                case NeedSensorKind.FieldRescue:
                    return (m.BleedingDownedCount > 0 || m.SarDesignationCount > 0) ? 1.45f : 0.85f;

                case NeedSensorKind.Casevac:
                    int casTotal = Math.Max(m.SarDesignationCount, m.RescueCount);
                    return casTotal > 0 ? Math.Min(1.4f, 1.0f + (casTotal * 0.15f)) : 0.65f;

                case NeedSensorKind.MedicalEmergency:
                    if (m.UrgentMedicalCount > 0 || m.BleedingDownedCount > 0) return 1.45f;
                    if (m.RescueCount > 0)
                        return Math.Min(1.40f, 1.20f + (m.RescueCount * 0.10f));
                    if (!splits.Nursing && m.HungryPatientCount > 0)
                        return Math.Min(1.30f, 1.12f + (m.HungryPatientCount * 0.08f));
                    return m.RoutineMedicalCount > 0 ? 1.05f : QuietDoctorNeed;

                case NeedSensorKind.MedicalNursing:
                    if (m.HungryPatientCount > 0)
                        return Math.Min(1.30f, 1.10f + (m.HungryPatientCount * 0.08f));
                    return (m.UrgentMedicalCount + m.RoutineMedicalCount) > 0 ? 0.9f : 0.35f;

                case NeedSensorKind.Childcare:
                    if (m.HungryBabyCount > 0)
                        return Math.Min(1.35f, 1.15f + (m.HungryBabyCount * 0.08f));
                    if (m.BabyCount > 0) return 0.90f;
                    // Also with a separate teaching job: the game lets only colonists with Childcare teach.
                    return m.ChildCount > 0 ? 0.85f : 0.0f;

                case NeedSensorKind.Teaching:
                    return m.ChildCount > 0 ? 0.85f : 0.0f;

                case NeedSensorKind.MedicalSurgery:
                    return m.HasSurgeries ? 0.95f : 0.0f;

                case NeedSensorKind.UrgentHaul:
                    return m.UrgentHaulCount > 0
                        ? Math.Min(1.45f, 1.15f + (m.UrgentHaulCount / (safePop * 6f)) * 0.3f)
                        : 0.95f;

                case NeedSensorKind.Cooking:
                    float target = safePop * 3.2f;
                    float current = m.EdibleNutrition;
                    float cookNeed;
                    if (current <= safePop * 1.2f) cookNeed = 1.35f;
                    else if (current >= target) cookNeed = 0.2f;
                    else cookNeed = Clamp01(1.0f - (current / target)) + 0.25f;

                    // A full larder of raw food does not feed anyone until it is cooked.
                    float rawFood = current - m.FreshMealNutrition - m.PackedMealNutrition;
                    if (m.HasActiveMealBill && rawFood >= 0.5f && m.FreshMealNutrition < target)
                    {
                        float mealFloor = m.FreshMealNutrition < safePop * 0.45f ? 1.12f
                            : m.FreshMealNutrition < safePop * 1.2f ? 0.90f
                            : 0.70f;
                        if (mealFloor > cookNeed) cookNeed = mealFloor;
                    }
                    if (m.ActiveBenchesByWork.TryGetValue(workType, out int cookBenches) && cookBenches > 0 && cookNeed < 0.50f)
                    {
                        cookNeed = 0.50f;
                    }
                    return cookNeed;

                case NeedSensorKind.Refueling:
                    if (m.CriticalRefuelCount > 0)
                        return Math.Min(1.35f, 1.10f + (m.CriticalRefuelCount * 0.08f));
                    if (m.RefuelNeededCount > 0)
                        return Math.Min(1.25f, 0.75f + Clamp01(m.RefuelNeededCount / 4f) * 0.50f);
                    return m.TotalRefuelableCount > 0 ? 0.32f : 0.0f;

                case NeedSensorKind.Rearming:
                    if (m.CriticalRearmCount > 0)
                        return Math.Min(1.35f, 1.10f + (m.CriticalRearmCount * 0.08f));
                    if (m.RearmNeededCount > 0)
                        return Math.Min(1.30f, 0.80f + Clamp01(m.RearmNeededCount / 3f) * 0.50f);
                    return m.TotalTurretRefuelableCount > 0 ? 0.32f : 0.0f;

                case NeedSensorKind.RefuelAndRearm:
                    int emptyCount = m.CriticalRefuelCount + m.CriticalRearmCount;
                    if (emptyCount > 0)
                        return Math.Min(1.35f, 1.10f + (emptyCount * 0.08f));
                    int lowCount = m.RefuelNeededCount + m.RearmNeededCount;
                    if (lowCount > 0)
                        return Math.Min(1.30f, 0.75f + Clamp01(lowCount / 4f) * 0.55f);
                    return m.TotalRefuelableCount + m.TotalTurretRefuelableCount > 0 ? 0.32f : 0.0f;

                case NeedSensorKind.Repair:
                    if (m.CriticalRepairCount > 0)
                        return Math.Min(1.30f, 1.08f + (m.CriticalRepairCount * 0.07f));
                    if (m.RepairableBuildingCount > 0)
                        return Math.Min(1.25f, 0.75f + Clamp01(m.RepairableBuildingCount / 8f) * 0.50f);
                    return m.ColonistBuildingCount > 0 ? 0.32f : 0.0f;

                case NeedSensorKind.Maintenance:
                    int critMaint = m.CriticalRepairCount + m.CriticalRefuelCount + m.CriticalRearmCount;
                    if (critMaint > 0)
                        return Math.Min(1.35f, 1.10f + (critMaint * 0.07f));
                    int maintTasks = m.RepairableBuildingCount + m.RefuelNeededCount + m.RearmNeededCount;
                    if (maintTasks > 0)
                        return Math.Min(1.25f, 0.75f + Clamp01(maintTasks / 6f) * 0.50f);
                    return m.ColonistBuildingCount > 0 ? 0.32f : 0.0f;

                case NeedSensorKind.Construction:
                    float buildNeed = 0f;
                    int totalConst = m.BuilderTaskCount;
                    if (totalConst > 0)
                    {
                        float constCrunchThresh = Math.Max(20f, safePop * 3f);
                        buildNeed = totalConst >= constCrunchThresh
                            ? Math.Min(1.30f, 1.05f + Clamp01((totalConst - constCrunchThresh) / constCrunchThresh) * 0.25f)
                            : 0.45f + Clamp01(totalConst / constCrunchThresh) * 0.55f;
                    }
                    if (!splits.Repair)
                    {
                        if (m.CriticalRepairCount > 0)
                        {
                            float repSpike = Math.Min(1.30f, 1.08f + (m.CriticalRepairCount * 0.07f));
                            if (repSpike > buildNeed) buildNeed = repSpike;
                        }
                        else if (m.RepairableBuildingCount > 0)
                        {
                            float repFloor = Math.Min(0.85f, 0.45f + Clamp01(m.RepairableBuildingCount / 8f) * 0.40f);
                            if (repFloor > buildNeed) buildNeed = repFloor;
                        }
                    }
                    return buildNeed;

                case NeedSensorKind.Deconstruct:
                    if (m.DeconstructCount == 0) return 0.0f;
                    float deconstThresh = Math.Max(20f, safePop * 3f);
                    return m.DeconstructCount >= deconstThresh
                        ? Math.Min(1.30f, 1.05f + Clamp01((m.DeconstructCount - deconstThresh) / deconstThresh) * 0.25f)
                        : 0.45f + Clamp01(m.DeconstructCount / deconstThresh) * 0.55f;

                case NeedSensorKind.Mining:
                    int totalMine = m.MineCount + (m.DrillsForMiners * 8);
                    if (totalMine == 0) return 0.0f;
                    float mineCrunchThresh = Math.Max(24f, safePop * 4f);
                    return totalMine >= mineCrunchThresh
                        ? Math.Min(1.25f, 1.05f + Clamp01((totalMine - mineCrunchThresh) / mineCrunchThresh) * 0.20f)
                        : 0.45f + Clamp01(totalMine / mineCrunchThresh) * 0.55f;

                case NeedSensorKind.PlantCutting:
                    if (m.BlightCount > 0)
                        return Math.Min(1.40f, 1.15f + Clamp01(m.BlightCount / (safePop * 6f)) * 0.25f);
                    float cutNeed = m.PlantCutCount > 0 ? Math.Min(1.20f, 0.55f + Clamp01(m.PlantCutCount / (safePop * 8f)) * 0.65f) : 0.0f;
                    return m.EarlyHarvestCount > 0 ? Math.Max(cutNeed, DyingCropsNeed(m.EarlyHarvestCount, safePop)) : cutNeed;

                case NeedSensorKind.Growing:
                    if (!m.HasGrowingZone) return 0.0f;
                    float growNeed = 0.30f;
                    if (!splits.Harvesting && m.RipeCropCount > 0) growNeed = HarvestNeed(m, safePop);
                    if (m.SowableCellCount > 0)
                    {
                        float denom = Math.Max(1f, Math.Min(ColonyMapMetrics.MaxSowableCellCap, safePop * 10f));
                        growNeed = Math.Max(growNeed, Math.Min(1.10f, 0.65f + Clamp01(m.SowableCellCount / denom) * 0.45f));
                    }
                    return growNeed;

                case NeedSensorKind.Warden:
                    if (m.CalmableMentalBreakCount > 0)
                        return Math.Min(1.35f, 1.15f + (m.CalmableMentalBreakCount * 0.08f));
                    if (m.HungryPrisonerCount > 0)
                        return Math.Min(1.30f, 1.10f + (m.HungryPrisonerCount * 0.08f));
                    if (m.PrisonerCount > 0) return 0.90f;
                    if (m.SlaveCount > 0) return 0.75f;
                    return 0.0f;

                case NeedSensorKind.Recruiting:
                    return m.PrisonerCount > 0 ? 0.85f : 0.0f;

                case NeedSensorKind.Guests:
                    return m.GuestsToTalkToCount > 0 ? 0.50f + Clamp01(m.GuestsToTalkToCount / 6f) * 0.15f : 0.0f;

                case NeedSensorKind.Handling:
                    // Hunger does not count: handlers do not feed healthy animals.
                    if (m.RoamingAnimalCount > 0)
                        return Math.Min(1.30f, 1.05f + Clamp01(m.RoamingAnimalCount / 4f) * 0.25f);
                    int handleOrders = m.SlaughterCount + m.TameOrdersForHandlers;
                    if (handleOrders > 0)
                        return Math.Min(0.95f, 0.60f + Clamp01(handleOrders / 5f) * 0.35f);
                    return m.ColonyAnimalCount > 0 ? 0.55f : 0.0f;

                case NeedSensorKind.WorkTableBills:
                    m.ActiveBenchesByWork.TryGetValue(workType, out int benches);
                    m.ExtraTasksByWork.TryGetValue(workType, out int extraTasks);
                    int billTotal = benches + m.UnspecifiedWorkBills + extraTasks;
                    if (billTotal == 0) return 0.0f;
                    return Math.Min(1.00f, 0.45f + Clamp01(billTotal / 4f) * 0.55f);

                case NeedSensorKind.GeneralHauling:
                    return Math.Max(GeneralHaulNeed(m, safePop), Math.Max(ExtraTaskNeed(m, workType), HaulBillsNeed(m, workType)));

                case NeedSensorKind.Hauling:
                    // With general hauling split off, this job keeps refueling, rearming and filling hoppers.
                    float baseHaul = Math.Max(splits.GeneralHauling ? 0.30f : GeneralHaulNeed(m, safePop), Math.Max(ExtraTaskNeed(m, workType), HaulBillsNeed(m, workType)));
                    if (!splits.Refueling)
                    {
                        if (m.CriticalRefuelCount > 0)
                        {
                            float refuelSpike = Math.Min(1.35f, 1.10f + (m.CriticalRefuelCount * 0.08f));
                            if (refuelSpike > baseHaul) baseHaul = refuelSpike;
                        }
                        else if (m.RefuelNeededCount > 0)
                        {
                            float refFloor = Math.Min(0.85f, 0.45f + Clamp01(m.RefuelNeededCount / 4f) * 0.40f);
                            if (refFloor > baseHaul) baseHaul = refFloor;
                        }
                    }
                    if (!splits.Rearming)
                    {
                        if (m.CriticalRearmCount > 0)
                        {
                            float rearmSpike = Math.Min(1.35f, 1.10f + (m.CriticalRearmCount * 0.08f));
                            if (rearmSpike > baseHaul) baseHaul = rearmSpike;
                        }
                        else if (m.RearmNeededCount > 0)
                        {
                            float rearmFloor = Math.Min(0.85f, 0.45f + Clamp01(m.RearmNeededCount / 3f) * 0.40f);
                            if (rearmFloor > baseHaul) baseHaul = rearmFloor;
                        }
                    }
                    return baseHaul;

                case NeedSensorKind.Cleaning:
                    int totalClean = m.FilthCount + (m.WeatheringRestoreCount * 3);
                    float cleanCrunchThresh = Math.Max(25f, safePop * 5f);
                    float cleanNeed = totalClean >= cleanCrunchThresh
                        ? Math.Min(1.30f, 1.05f + Clamp01((totalClean - cleanCrunchThresh) / cleanCrunchThresh) * 0.25f)
                        : Clamp01(totalClean / cleanCrunchThresh);
                    return m.WeatheringRestoreCount > 0 ? Math.Max(0.35f, cleanNeed) : cleanNeed;

                case NeedSensorKind.Research:
                    if (m.HasResearchProject) return 0.42f;
                    return HasOtherResearch(m) ? 0.50f : 0.0f;

                case NeedSensorKind.Scanning:
                    return m.ActiveScannerCount > 0 ? 0.50f : 0.0f;

                case NeedSensorKind.DarkStudy:
                    m.ExtraTasksByWork.TryGetValue(workType, out int entityTasks);
                    int darkTasks = m.DarkStudiableCount + entityTasks;
                    return darkTasks > 0 ? Math.Min(1.0f, 0.65f + (darkTasks * 0.1f)) : 0.0f;

                case NeedSensorKind.Fishing:
                    if (m.ActiveFishingZoneCount == 0) return 0.0f;
                    return m.EdibleNutrition <= safePop * 1.5f ? 1.0f : 0.50f;

                case NeedSensorKind.AnimalTraining:
                    if (m.TameOrdersForTrainers > 0) return TameNeed(m);
                    return m.ColonyAnimalCount > 0 ? 0.55f : 0.0f;

                case NeedSensorKind.TrainingOnly:
                    return m.ColonyAnimalCount > 0 ? 0.55f : 0.0f;

                case NeedSensorKind.Taming:
                    return m.TameCount > 0 ? TameNeed(m) : 0.0f;

                case NeedSensorKind.Harvesting:
                    return m.RipeCropCount > 0 ? HarvestNeed(m, safePop) : 0.0f;

                case NeedSensorKind.Drilling:
                    return m.ActiveDeepDrillCount > 0 ? Math.Min(1.0f, 0.45f + (m.ActiveDeepDrillCount * 0.15f)) : 0.0f;

                case NeedSensorKind.ConstructionDelivery:
                    int deliverSites = m.ConstructionTaskCount - m.SmoothAndRemoveFloorCount;
                    return deliverSites > 0 ? Math.Min(1.0f, 0.45f + Clamp01(deliverSites / Math.Max(20f, safePop * 3f)) * 0.55f) : 0.0f;

                case NeedSensorKind.Mortuary:
                    m.ActiveBenchesByWork.TryGetValue(workType, out int mortuaryBenches);
                    int bodies = m.CorpseCount + mortuaryBenches;
                    return bodies > 0 ? Math.Min(0.90f, 0.45f + (bodies * 0.08f)) : 0.0f;

                case NeedSensorKind.Rescuing:
                    return m.RescueCount > 0 ? Math.Min(1.40f, 1.15f + (m.RescueCount * 0.10f)) : 0.35f;

                case NeedSensorKind.Smoothing:
                    return m.SmoothCount > 0 ? Math.Min(1.0f, 0.45f + Clamp01(m.SmoothCount / Math.Max(20f, safePop * 3f)) * 0.55f) : 0.0f;

                case NeedSensorKind.CountedTasks:
                    return m.ExtraTasksByWork.TryGetValue(workType, out int counted) ? 0.45f + Clamp01(counted / 4f) * 0.55f : 0.0f;

                // Large stores always have some, so one worker is enough.
                case NeedSensorKind.Merging:
                    return m.ExtraTasksByWork.ContainsKey(workType) ? 0.45f : 0.0f;

                case NeedSensorKind.AreaClearing:
                    return m.CellsByWork.TryGetValue(workType, out int cells) && cells > 0
                        ? 0.45f + Clamp01(cells / (float)ColonyMapMetrics.MaxAreaCells) * 0.30f
                        : 0.0f;

                // Counted for every job, not only here.
                case NeedSensorKind.VehiclesOnly:
                    return 0.0f;

                // Nobody else could do them, so a main worker would be no help.
                case NeedSensorKind.OwnTasks:
                    return 0.0f;

                // Handed out at the lowest number instead.
                case NeedSensorKind.SpareTime:
                    return 0.0f;

                default:
                    return workType.naturalPriority >= 1000 ? 0.65f : 0.4f;
            }
        }

        private static float TameNeed(ColonyMapMetrics m) => Math.Min(0.95f, 0.60f + Clamp01(m.TameCount / 5f) * 0.35f);

        // Fermenting barrels, for example. They can wait a little, but not until there is something else to haul.
        private static float ExtraTaskNeed(ColonyMapMetrics m, WorkTypeDef workType) => WaitingNeed(m.ExtraTasksByWork, workType);

        private static float HaulBillsNeed(ColonyMapMetrics m, WorkTypeDef workType) => m.ActiveBenchesByWork.ContainsKey(workType) ? HaulBillNeed : 0.0f;

        private static float WaitingNeed(Dictionary<WorkTypeDef, int> waiting, WorkTypeDef workType) =>
            waiting.TryGetValue(workType, out int tasks) ? 0.45f + Clamp01(tasks / 4f) * 0.40f : 0.0f;

        private static float HarvestNeed(ColonyMapMetrics m, int safePop) =>
            m.ThreatenedRipeCropCount > 0
                ? DyingCropsNeed(m.ThreatenedRipeCropCount, safePop)
                : Math.Min(1.30f, 0.90f + CropShare(m.RipeCropCount, safePop) * 0.40f);

        private static float DyingCropsNeed(int crops, int safePop) => Math.Min(1.45f, 1.20f + CropShare(crops, safePop) * 0.25f);

        private static float CropShare(int crops, int safePop) => Clamp01(crops / Math.Min(ColonyMapMetrics.MaxRipeCropCap, safePop * 6f));

        private static float GeneralHaulNeed(ColonyMapMetrics m, int safePop)
        {
            float crunchThresh = Math.Max(35f, safePop * 7f);
            float need = m.HaulableCount >= crunchThresh
                ? Math.Min(1.30f, 1.05f + Clamp01((m.HaulableCount - crunchThresh) / crunchThresh) * 0.25f)
                : Clamp01(m.HaulableCount / crunchThresh);

            int urgentItems = m.SpoilingHaulCount + m.DeterioratingHaulCount;
            return urgentItems > 0
                ? Math.Max(need, Math.Min(1.35f, 1.05f + Clamp01(urgentItems / 8f) * 0.30f))
                : need;
        }

        /// <summary>
        /// How much a job counts when its specialist is kept free of simple work. Research never becomes urgent, so in a colony
        /// of a few the researcher would get all the hauling and cleaning and hardly reach the bench. With 8 others do that.
        /// Without a bench there is nothing to keep them free for.
        /// </summary>
        internal static float NeedOfSpecialist(ColonyMapMetrics m, NeedSensorKind sensor, float need, int colonists) =>
            sensor == NeedSensorKind.Research && colonists < SmallColony && (m.HasResearchBench || HasOtherResearch(m))
                ? Math.Max(need, 0.80f - 0.095f * Math.Max(0, colonists - 4))
                : need;

        private static bool HasOtherResearch(ColonyMapMetrics m) => m.StudiableCount > 0 || (!m.Splits.Scanning && m.ActiveScannerCount > 0);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
