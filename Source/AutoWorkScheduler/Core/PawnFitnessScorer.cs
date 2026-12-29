using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    public static class PawnFitnessScorer
    {
        public static bool IsGrowingChild(Pawn pawn) =>
            pawn != null && pawn.DevelopmentalStage == DevelopmentalStage.Child;

        public static bool IsMenialChildWork(WorkTypeDef work, WorkScheduleProfileDef profile) =>
            WorkProfileRegistry.IsMenialChildWork(work);

        public static bool IsChildApprenticeWork(WorkTypeDef work, WorkScheduleProfileDef profile) =>
            WorkProfileRegistry.IsChildApprenticeWork(work);

        public static void FillColonyBestSkills(
            List<Pawn> colonists,
            List<WorkTypeDef> workTypes,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles,
            Dictionary<WorkTypeDef, float> best)
        {
            best.Clear();
            for (int w = 0; w < workTypes.Count; w++)
            {
                WorkTypeDef work = workTypes[w];
                profiles.TryGetValue(work, out WorkScheduleProfileDef profile);
                float maxSkill = 1f;
                bool useMed = profile != null && profile.preferMedicalSkill;

                if (useMed || !work.relevantSkills.NullOrEmpty())
                {
                    for (int p = 0; p < colonists.Count; p++)
                    {
                        Pawn pawn = colonists[p];
                        if (pawn.Downed || pawn.InMentalState || pawn.WorkTypeIsDisabled(work) || pawn.skills == null) continue;
                        float avg = useMed
                            ? (pawn.skills.GetSkill(SkillDefOf.Medicine)?.Level ?? 0)
                            : pawn.skills.AverageOfRelevantSkillsFor(work);
                        if (avg > maxSkill) maxSkill = avg;
                    }
                }
                best[work] = maxSkill;
            }
        }

        public static void FillPawnPersonalBestSkills(
            List<Pawn> colonists,
            List<WorkTypeDef> workTypes,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles,
            Dictionary<Pawn, float> result)
        {
            result.Clear();
            for (int p = 0; p < colonists.Count; p++)
            {
                Pawn pawn = colonists[p];
                float personalMax = 1f;
                if (pawn.skills != null)
                {
                    for (int w = 0; w < workTypes.Count; w++)
                    {
                        WorkTypeDef work = workTypes[w];
                        if (work.relevantSkills.NullOrEmpty() || pawn.WorkTypeIsDisabled(work)) continue;
                        profiles.TryGetValue(work, out WorkScheduleProfileDef prof);
                        if (prof != null && prof.isUnskilledCarrierRole) continue;

                        float avg = pawn.skills.AverageOfRelevantSkillsFor(work);
                        if (avg > personalMax) personalMax = avg;
                    }
                }
                result[pawn] = personalMax;
            }
        }

        public static float ComputeSpecialistValue(
            Pawn pawn,
            List<WorkTypeDef> workTypes,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles,
            Dictionary<WorkTypeDef, float> colonyBest,
            Dictionary<WorkTypeDef, float> activeNeeds)
        {
            if (pawn.skills == null || IsGrowingChild(pawn)) return 0f;

            float peak = 0f;
            for (int i = 0; i < workTypes.Count; i++)
            {
                WorkTypeDef w = workTypes[i];
                profiles.TryGetValue(w, out WorkScheduleProfileDef profile);
                if (profile != null && (profile.isReactiveJob || profile.isUnskilledCarrierRole)) continue;
                if (w.relevantSkills.NullOrEmpty() || pawn.WorkTypeIsDisabled(w)) continue;
                if (!activeNeeds.TryGetValue(w, out float need) || need < 0.20f) continue;

                float avg = pawn.skills.AverageOfRelevantSkillsFor(w);
                Passion passion = pawn.skills.MaxPassionOfRelevantSkillsFor(w);

                // Require real specialist competency (8+ skill, or 6+ with passion)
                if (avg < 8f && !(avg >= 6f && passion != Passion.None)) continue;

                float ratio = avg / Math.Max(1f, colonyBest[w]);
                if (ratio < 0.80f) continue;

                float passionBoost = passion == Passion.Major ? 1.15f : (passion == Passion.Minor ? 1.07f : 1.0f);
                float weighted = Math.Min(1f, ratio * passionBoost) * Math.Min(1f, need * 1.25f);
                if (weighted > peak) peak = weighted;
            }
            return peak;
        }

        public static float ScorePawnForWork(
            Pawn pawn,
            WorkTypeDef work,
            WorkScheduleProfileDef profile,
            float colonyBestSkill,
            float pawnPersonalBestSkill,
            float specialistOpportunityCost,
            float moving,
            float manip,
            SpecialistProtectionMode protectionMode,
            out bool isChildMenial,
            out bool isChildApprentice,
            out bool isTopPersonalSkill,
            out bool isSpecialistDampened)
        {
            isChildMenial = false;
            isChildApprentice = false;
            isTopPersonalSkill = false;
            isSpecialistDampened = false;

            if (pawn.WorkTypeIsDisabled(work)) return 0f;

            bool isChild = IsGrowingChild(pawn);
            if (isChild && WorkProfileRegistry.IsMenialChildWork(work))
            {
                isChildMenial = true;
                return ScoreChildMenial(moving);
            }

            if (isChild && WorkProfileRegistry.IsChildApprenticeWork(work))
            {
                isChildApprentice = true;
                return ScoreChildApprentice(pawn, work, moving, manip);
            }

            if (profile != null && profile.preferMedicalSkill)
            {
                return ScoreMedical(pawn, isChild, colonyBestSkill, pawnPersonalBestSkill, moving, manip, out isTopPersonalSkill);
            }

            if (work.relevantSkills.NullOrEmpty() || (profile != null && profile.isUnskilledCarrierRole))
            {
                return ScoreUnskilledCarrier(profile, specialistOpportunityCost, moving, protectionMode, out isSpecialistDampened);
            }

            return ScoreSkilledAdult(
                pawn, work, isChild, colonyBestSkill, pawnPersonalBestSkill,
                specialistOpportunityCost, moving, manip, protectionMode,
                out isTopPersonalSkill, out isSpecialistDampened);
        }

        private static float ScoreChildMenial(float moving)
        {
            float speed = Clamp(moving, 0.45f, 1.5f);
            return speed * 2.15f;
        }

        private static float ScoreChildApprentice(Pawn pawn, WorkTypeDef work, float moving, float manip)
        {
            bool hasSkills = pawn.skills != null && !work.relevantSkills.NullOrEmpty();
            float avgApp = hasSkills ? pawn.skills.AverageOfRelevantSkillsFor(work) : 0f;
            Passion appPassion = hasSkills ? pawn.skills.MaxPassionOfRelevantSkillsFor(work) : Passion.None;
            float appPMult = appPassion == Passion.Major ? 1.25f : (appPassion == Passion.Minor ? 1.12f : 1.0f);
            float appCMult = Clamp((manip * 0.7f) + (moving * 0.3f), 0.45f, 1.25f);
            return Math.Max(0.45f, (0.95f + (avgApp / 20f) * 0.25f) * appPMult * appCMult);
        }

        private static float ScoreMedical(
            Pawn pawn,
            bool isChild,
            float colonyBestSkill,
            float pawnPersonalBestSkill,
            float moving,
            float manip,
            out bool isTopPersonalSkill)
        {
            isTopPersonalSkill = false;
            if (pawn.skills == null) return 0.02f;

            SkillRecord med = pawn.skills.GetSkill(SkillDefOf.Medicine);
            float medLevel = med?.Level ?? 0f;
            if (medLevel < 3f && colonyBestSkill >= 6f) return 0.02f;

            float relColony = medLevel / Math.Max(1f, colonyBestSkill);
            float relSelf = medLevel / Math.Max(1f, pawnPersonalBestSkill);
            float baseCurve = ((float)Math.Pow(relColony, 1.3f) * 0.6f) + ((float)Math.Pow(Math.Min(1f, medLevel / 20f), 1.2f) * 0.4f);

            float specMult = 1.0f;
            if (!isChild && medLevel >= 6f && relSelf >= 0.85f)
            {
                isTopPersonalSkill = true;
                specMult = 1.35f + (Math.Min(20f, medLevel) / 20f) * 0.30f;
            }

            float pMult = GetPassionMultiplier(med?.passion ?? Passion.None);
            float cMult = GetCapacityMultiplier(moving, manip);
            float childDamp = isChild ? 0.50f : 1.0f;
            return Math.Max(0.05f, baseCurve * specMult * pMult * cMult * childDamp);
        }

        private static float ScoreUnskilledCarrier(
            WorkScheduleProfileDef profile,
            float specialistOpportunityCost,
            float moving,
            SpecialistProtectionMode protectionMode,
            out bool isSpecialistDampened)
        {
            isSpecialistDampened = false;
            float speed = Clamp(moving, 0.35f, 1.6f);

            if (profile != null && profile.isReactiveJob)
                return speed * Math.Max(0.70f, 1.0f - (specialistOpportunityCost * 0.15f));

            bool isHighWeightCarrier = profile != null && profile.baseWeight >= 2.5f;
            if (protectionMode == SpecialistProtectionMode.Off)
            {
                float legacyScale = isHighWeightCarrier ? 0.25f : 0.60f;
                return speed * Math.Max(0.30f, 1.0f - (specialistOpportunityCost * legacyScale));
            }

            float scale;
            float floor;
            if (protectionMode == SpecialistProtectionMode.Strict)
            {
                scale = isHighWeightCarrier ? 0.70f : 0.95f;
                floor = isHighWeightCarrier ? 0.18f : 0.05f;
            }
            else // Balanced
            {
                scale = isHighWeightCarrier ? 0.45f : 0.85f;
                floor = isHighWeightCarrier ? 0.32f : 0.15f;
            }

            if (specialistOpportunityCost >= 0.50f)
                isSpecialistDampened = true;

            return speed * Math.Max(floor, 1.0f - (specialistOpportunityCost * scale));
        }

        private static float ScoreSkilledAdult(
            Pawn pawn,
            WorkTypeDef work,
            bool isChild,
            float colonyBestSkill,
            float pawnPersonalBestSkill,
            float specialistOpportunityCost,
            float moving,
            float manip,
            SpecialistProtectionMode protectionMode,
            out bool isTopPersonalSkill,
            out bool isSpecialistDampened)
        {
            isTopPersonalSkill = false;
            isSpecialistDampened = false;
            if (pawn.skills == null) return 0.5f;

            float avgSkill = pawn.skills.AverageOfRelevantSkillsFor(work);
            float relativeColony = avgSkill / Math.Max(1f, colonyBestSkill);
            float relativeSelf = avgSkill / Math.Max(1f, pawnPersonalBestSkill);

            float colonyCurve = (float)Math.Pow(Math.Max(0f, relativeColony), 1.35);
            float absCurve = (float)Math.Pow(Math.Min(1f, avgSkill / 20f), 1.25);
            float skillScore = (colonyCurve * 0.55f) + (absCurve * 0.45f);

            float specialtyMult = 1.0f;
            if (!isChild)
            {
                if (avgSkill >= 6f && relativeSelf >= 0.85f)
                {
                    isTopPersonalSkill = true;
                    specialtyMult = 1.35f + (Math.Min(20f, avgSkill) / 20f) * 0.35f;
                }
                else if (avgSkill >= 5f && relativeSelf >= 0.65f)
                {
                    specialtyMult = 1.10f;
                }
                else if (pawnPersonalBestSkill >= 8f && relativeSelf < 0.45f)
                {
                    specialtyMult = protectionMode == SpecialistProtectionMode.Strict ? 0.40f : 0.55f;
                    if (protectionMode != SpecialistProtectionMode.Off && specialistOpportunityCost >= 0.50f)
                        isSpecialistDampened = true;
                }
            }

            Passion passion = pawn.skills.MaxPassionOfRelevantSkillsFor(work);
            float passionMult = GetPassionMultiplier(passion);
            float capMult = GetCapacityMultiplier(moving, manip);
            float childFactor = isChild ? (passion == Passion.Major ? 0.65f : 0.45f) : 1.0f;

            return Math.Max(0.05f, skillScore * specialtyMult * passionMult * capMult * childFactor);
        }

        private static float GetPassionMultiplier(Passion passion) =>
            passion == Passion.Major ? 1.30f : (passion == Passion.Minor ? 1.15f : 1.0f);

        private static float GetCapacityMultiplier(float moving, float manip) =>
            Clamp((manip * 0.7f) + (moving * 0.3f), 0.35f, 1.35f);

        private static float Clamp(float v, float min, float max) =>
            v < min ? min : (v > max ? max : v);
    }
}