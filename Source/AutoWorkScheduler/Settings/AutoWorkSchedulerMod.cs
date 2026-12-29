using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    public class AutoWorkSchedulerMod : Mod
    {
        public static AutoWorkSchedulerMod Instance { get; private set; }
        private static AutoWorkSchedulerSettings _settings;

        public static AutoWorkSchedulerSettings Settings =>
            _settings ?? (_settings = Instance?.GetSettings<AutoWorkSchedulerSettings>() ?? new AutoWorkSchedulerSettings());

        internal SettingsMenu Menu { get; } = new SettingsMenu();

        private const float SuggestionDriftThreshold = 0.20f;
        private const float SuggestionMinDelta = 0.15f;

        public AutoWorkSchedulerMod(ModContentPack content) : base(content)
        {
            Instance = this;
            _settings = GetSettings<AutoWorkSchedulerSettings>();
        }

        /// <summary>Jobs whose learned weight has drifted from their slider, with the weight to suggest.</summary>
        public static Dictionary<WorkTypeDef, float> FindWeightSuggestions(MapComponent_AutoWorkScheduler comp)
        {
            var suggestions = new Dictionary<WorkTypeDef, float>();
            AutoWorkSchedulerSettings s = Settings;
            if (comp == null || !s.pinLearningEnabled || !s.showWeightSuggestions) return suggestions;

            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (work.defName == "Patient" || work.defName == "PatientBedRest") continue;

                float learned = comp.GetLearnedJobMultiplier(work);
                if (Math.Abs(learned - 1.0f) < SuggestionDriftThreshold) continue;

                if (s.dismissedSuggestionSnapshots != null
                    && s.dismissedSuggestionSnapshots.TryGetValue(work.defName, out float dismissedAt)
                    && Math.Abs(learned - dismissedAt) < SuggestionDriftThreshold)
                    continue;

                profiles.TryGetValue(work, out WorkScheduleProfileDef profile);
                float current = s.GetEffectiveWeight(work, profile);
                float suggested = Mathf.Clamp((float)Math.Round(current * learned * 20f) / 20f, 0f, 4.0f);
                if (Math.Abs(suggested - current) >= SuggestionMinDelta)
                    suggestions[work] = suggested;
            }
            return suggestions;
        }

        public override string SettingsCategory() => "Automated Work Scheduler";

        public override void WriteSettings()
        {
            base.WriteSettings();
            if (Current.ProgramState == ProgramState.Playing)
            {
                var comp = Find.CurrentMap?.GetComponent<MapComponent_AutoWorkScheduler>();
                if (comp != null && comp.schedulerEnabled)
                    comp.RunSchedulePass(ignoreHysteresis: true);
            }
        }

        public override void DoSettingsWindowContents(Rect inRect) => Menu.Draw(inRect, Settings);
    }
}
