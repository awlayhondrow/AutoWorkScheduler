using System;
using System.Collections.Generic;

namespace AutoWorkScheduler
{
    /// <summary>One thing in the colony that needs attention, shown above the Work tab.</summary>
    public readonly struct ColonyAlert
    {
        /// <summary>Language file key. The text takes the count.</summary>
        public readonly string Key;
        public readonly int Count;
        public readonly bool Urgent;
        /// <summary>Counting stops here.</summary>
        public readonly int Limit;

        /// <summary>The count for the player, such as "40+" when there may be more.</summary>
        public string Shown => ColonyMapMetrics.Shown(Count, Limit);

        public ColonyAlert(string key, int count, bool urgent, int limit = int.MaxValue)
        {
            Limit = limit;
            Key = key;
            Count = count;
            Urgent = urgent;
        }
    }

    public static class ColonyAlerts
    {
        /// <summary>Lists what the last scan found, urgent alerts first.</summary>
        public static void Fill(ColonyMapMetrics m, int colonistCount, List<ColonyAlert> alerts)
        {
            alerts.Clear();
            int pop = Math.Max(1, colonistCount);

            void Urgent(string key, int count, int limit = int.MaxValue) { if (count > 0) alerts.Add(new ColonyAlert(key, count, true, limit)); }
            void Normal(string key, int count, int limit = int.MaxValue) { if (count > 0) alerts.Add(new ColonyAlert(key, count, false, limit)); }

            bool mealsLow = MealsLow(m, pop);
            bool mealsCritical = mealsLow && m.FreshMealNutrition < pop * 0.45f;

            Urgent("AWS_AlertFires", m.FireCount);
            Urgent("AWS_AlertRescue", m.RescueCount);
            Urgent("AWS_AlertMedical", m.UrgentMedicalCount);
            Urgent("AWS_AlertBlight", m.BlightCount);
            Urgent("AWS_AlertMentalBreaks", m.CalmableMentalBreakCount);
            Urgent("AWS_AlertHungryBabies", m.HungryBabyCount);
            Urgent("AWS_AlertHungryPatients", m.HungryPatientCount);
            Urgent("AWS_AlertHungryPrisoners", m.HungryPrisonerCount);
            if (mealsCritical) alerts.Add(new ColonyAlert("AWS_AlertMealsLow", m.FreshMealCount, true));
            if (m.EdibleNutrition <= pop * 1.5f) Urgent("AWS_AlertHuntingFoodLow", m.HuntCount);
            Urgent("AWS_AlertSpoiling", m.SpoilingHaulCount, ColonyMapMetrics.MaxUrgentHaulScan);
            Urgent("AWS_AlertRipeCropsAtRisk", m.ThreatenedRipeCropCount, ColonyMapMetrics.MaxRipeCropCap);
            Urgent("AWS_AlertUnfinishedCrops", m.UnfinishedCropsAtRiskCount, ColonyMapMetrics.MaxRipeCropCap);
            Urgent("AWS_AlertLooseAnimals", m.RoamingAnimalCount);
            Urgent("AWS_AlertLowFuel", m.CriticalRefuelCount + m.CriticalRearmCount + m.EmptyWithoutFuelCount);
            Urgent("AWS_AlertRepairs", m.CriticalRepairCount, ColonyMapMetrics.MaxCriticalRepairs);

            if (mealsLow && !mealsCritical) alerts.Add(new ColonyAlert("AWS_AlertMealsLow", m.FreshMealCount, false));
            if (m.ThreatenedRipeCropCount == 0) Normal("AWS_AlertRipeCrops", m.RipeCropCount, ColonyMapMetrics.MaxRipeCropCap);
            Normal("AWS_AlertExposedItems", m.DeterioratingHaulCount, ColonyMapMetrics.MaxUrgentHaulScan);
            Normal("AWS_AlertSwitches", m.FlickCount);
            if (m.HaulableCount >= Math.Max(35, pop * 7)) Normal("AWS_AlertHauling", m.HaulableCount);
            if (m.BuilderTaskCount >= Math.Max(20, pop * 3)) Normal("AWS_AlertConstruction", m.BuilderTaskCount);
            if (m.MineCount + (m.DrillsForMiners * 8) >= Math.Max(24, pop * 4))
            {
                Normal("AWS_AlertMining", m.MineCount);
                Normal("AWS_AlertDrills", m.DrillsForMiners, ColonyMapMetrics.MaxDrills);
            }
            if (m.FilthCount + (m.WeatheringRestoreCount * 3) >= Math.Max(25, pop * 5)) Normal("AWS_AlertFilth", m.FilthCount);
            Normal("AWS_AlertWeathering", m.WeatheringRestoreCount);
        }

        /// <summary>Less than a day of fresh meals while a meal bill is waiting.</summary>
        public static bool MealsLow(ColonyMapMetrics m, int colonistCount) =>
            m.HasActiveMealBill && m.FreshMealNutrition < Math.Max(1, colonistCount) * 1.2f;

        /// <summary>Food is too short to wait for a good cook. Pass the last answer in before, so it does not change back and forth.</summary>
        public static bool AnyCookWillDo(ColonyMapMetrics m, int colonistCount, bool before)
        {
            int pop = Math.Max(1, colonistCount);
            return m.EdibleNutrition <= pop * (before ? 2f : 1.2f)
                || (m.HasActiveMealBill && m.FreshMealNutrition < pop * (before ? 1.2f : 0.45f));
        }
    }
}