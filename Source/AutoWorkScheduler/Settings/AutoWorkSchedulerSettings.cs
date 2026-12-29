using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    public enum SpecialistProtectionMode
    {
        Off = 0,
        Balanced = 1,
        Strict = 2
    }

    public class AutoWorkSchedulerSettings : ModSettings
    {
        public int settingsVersion = 3;
        public int recalcIntervalTicks = 450;
        public int emergencyPollTicks = 60;
        public float hysteresisMargin = 1.05f;
        public int maxPriority = 9;
        public bool pinLearningEnabled = true;
        public float pinLearningStrength = 1.0f;
        public bool showWeightSuggestions = true;
        public int suggestionDismissCount = 0;
        public bool guaranteeRoleCoverage = true;
        public SpecialistProtectionMode specialistProtection = SpecialistProtectionMode.Balanced;
        public bool colorSafeNumbers = false;
        public bool largerText = false;
        public bool reducedMotion = false;
        public bool modernFont = true;

        public Dictionary<string, float> weightOverrides = new Dictionary<string, float>();
        private List<string> _tmpWeightKeys;
        private List<float> _tmpWeightVals;

        public Dictionary<string, float> dismissedSuggestionSnapshots = new Dictionary<string, float>();
        private List<string> _tmpDismissKeys;
        private List<float> _tmpDismissVals;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref recalcIntervalTicks, "recalcIntervalTicks", 450);
            Scribe_Values.Look(ref emergencyPollTicks, "emergencyPollTicks", 60);
            Scribe_Values.Look(ref hysteresisMargin, "hysteresisMargin", 1.05f);
            int loadedVersion = Scribe.mode == LoadSaveMode.LoadingVars ? 1 : settingsVersion;
            Scribe_Values.Look(ref loadedVersion, "settingsVersion", 1);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (loadedVersion < 2)
                {
                    if (recalcIntervalTicks == 1250) recalcIntervalTicks = 450;
                    if (emergencyPollTicks == 120) emergencyPollTicks = 60;
                    if (Mathf.Approximately(hysteresisMargin, 1.15f)) hysteresisMargin = 1.05f;
                }
                settingsVersion = 3;
            }
            Scribe_Values.Look(ref maxPriority, "maxPriority", 9);
            Scribe_Values.Look(ref pinLearningEnabled, "pinLearningEnabled", true);
            Scribe_Values.Look(ref pinLearningStrength, "pinLearningStrength", 1.0f);
            Scribe_Values.Look(ref showWeightSuggestions, "showWeightSuggestions", true);
            Scribe_Values.Look(ref suggestionDismissCount, "suggestionDismissCount", 0);
            Scribe_Values.Look(ref guaranteeRoleCoverage, "guaranteeRoleCoverage", true);
            Scribe_Values.Look(ref specialistProtection, "specialistProtection", SpecialistProtectionMode.Balanced);
            Scribe_Values.Look(ref colorSafeNumbers, "colorSafeNumbers", false);
            Scribe_Values.Look(ref largerText, "largerText", false);
            Scribe_Values.Look(ref reducedMotion, "reducedMotion", false);
            Scribe_Values.Look(ref modernFont, "modernFont", true);
            Scribe_Collections.Look(ref weightOverrides, "weightOverrides", LookMode.Value, LookMode.Value, ref _tmpWeightKeys, ref _tmpWeightVals);
            Scribe_Collections.Look(ref dismissedSuggestionSnapshots, "dismissedSuggestionSnapshots", LookMode.Value, LookMode.Value, ref _tmpDismissKeys, ref _tmpDismissVals);

            if (weightOverrides == null)
                weightOverrides = new Dictionary<string, float>();
            if (dismissedSuggestionSnapshots == null)
                dismissedSuggestionSnapshots = new Dictionary<string, float>();

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                recalcIntervalTicks = Mathf.Clamp(recalcIntervalTicks, 60, 10000);
                emergencyPollTicks = Mathf.Clamp(emergencyPollTicks, 30, 2500);
                hysteresisMargin = Mathf.Clamp(hysteresisMargin, 1.0f, 2.0f);
                maxPriority = Mathf.Clamp(maxPriority, 4, 9);
                pinLearningStrength = Mathf.Clamp(pinLearningStrength, 0.25f, 2.50f);
                suggestionDismissCount = Math.Max(0, suggestionDismissCount);
            }
        }

        public float GetEffectiveWeight(WorkTypeDef work, WorkScheduleProfileDef profile)
        {
            if (work != null && weightOverrides != null && weightOverrides.TryGetValue(work.defName, out float ov))
                return ov;
            return profile != null ? profile.baseWeight : 1.0f;
        }

        public void SetWeightOverride(WorkTypeDef work, WorkScheduleProfileDef profile, float value)
        {
            if (work == null) return;
            if (weightOverrides == null) weightOverrides = new Dictionary<string, float>();

            float defVal = profile != null ? profile.baseWeight : 1.0f;
            if (Math.Abs(value - defVal) < 0.01f)
                weightOverrides.Remove(work.defName);
            else
                weightOverrides[work.defName] = Mathf.Clamp(value, 0f, 4.0f);
        }

        public void ResetWeightOverrides()
        {
            weightOverrides?.Clear();
        }

        public void ResetAllDefaults()
        {
            recalcIntervalTicks = 450;
            emergencyPollTicks = 60;
            hysteresisMargin = 1.05f;
            maxPriority = 9;
            pinLearningEnabled = true;
            pinLearningStrength = 1.0f;
            showWeightSuggestions = true;
            suggestionDismissCount = 0;
            guaranteeRoleCoverage = true;
            specialistProtection = SpecialistProtectionMode.Balanced;
            colorSafeNumbers = false;
            largerText = false;
            reducedMotion = false;
            modernFont = true;
            dismissedSuggestionSnapshots?.Clear();
            ResetWeightOverrides();
        }
    }
}