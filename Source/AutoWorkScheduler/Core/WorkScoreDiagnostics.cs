using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    public static class WorkProfileRegistry
    {
        private static Dictionary<WorkTypeDef, WorkScheduleProfileDef> _cache;
        private static HashSet<WorkTypeDef> _menialChildWork;
        private static HashSet<WorkTypeDef> _childApprenticeWork;

        public static WorkScheduleProfileDef GetProfile(WorkTypeDef work)
        {
            if (work == null) return null;
            if (_cache == null) Rebuild();
            _cache.TryGetValue(work, out WorkScheduleProfileDef profile);
            return profile;
        }

        public static Dictionary<WorkTypeDef, WorkScheduleProfileDef> GetAll()
        {
            if (_cache == null) Rebuild();
            return _cache;
        }

        public static bool IsMenialChildWork(WorkTypeDef work)
        {
            if (work == null) return false;
            if (_cache == null) Rebuild();
            return _menialChildWork.Contains(work);
        }

        public static bool IsChildApprenticeWork(WorkTypeDef work)
        {
            if (work == null) return false;
            if (_cache == null) Rebuild();
            return _childApprenticeWork.Contains(work);
        }

        public static void Rebuild()
        {
            _cache = new Dictionary<WorkTypeDef, WorkScheduleProfileDef>();
            _menialChildWork = new HashSet<WorkTypeDef>();
            _childApprenticeWork = new HashSet<WorkTypeDef>();

            List<WorkScheduleProfileDef> profiles = DefDatabase<WorkScheduleProfileDef>.AllDefsListForReading;
            List<WorkTypeDef> allWork = DefDatabase<WorkTypeDef>.AllDefsListForReading;

            for (int w = 0; w < allWork.Count; w++)
            {
                WorkTypeDef wt = allWork[w];
                WorkScheduleProfileDef matched = null;

                for (int p = 0; p < profiles.Count; p++)
                {
                    if (profiles[p].Matches(wt))
                    {
                        matched = profiles[p];
                        _cache[wt] = matched;
                        break;
                    }
                }

                string n = wt.defName ?? string.Empty;
                if ((matched != null && matched.isMenialChildWork)
                    || n.IndexOf("Haul", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Clean", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Assist", StringComparison.OrdinalIgnoreCase) >= 0
                    // Combat training of other mods. Animal training has a profile and needs a skill.
                    || (matched == null && n.IndexOf("Training", StringComparison.OrdinalIgnoreCase) >= 0)
                    || string.Equals(n, "BasicWorker", StringComparison.OrdinalIgnoreCase))
                {
                    _menialChildWork.Add(wt);
                }

                string combined = $"{n} {wt.labelShort} {wt.gerundLabel}";
                if ((matched != null && matched.isChildApprenticeWork)
                    || string.Equals(n, "Growing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "PlantCutting", StringComparison.OrdinalIgnoreCase)
                    || combined.IndexOf("butcher", StringComparison.OrdinalIgnoreCase) >= 0
                    || combined.IndexOf("refin", StringComparison.OrdinalIgnoreCase) >= 0
                    || combined.IndexOf("smelt", StringComparison.OrdinalIgnoreCase) >= 0
                    || combined.IndexOf("stonecut", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _childApprenticeWork.Add(wt);
                }
            }
        }
    }

    public class WorkNeedEntry
    {
        public WorkTypeDef WorkType;
        public string ProfileName;
        public string SensorName;
        public float BaseWeight;
        public float LearnedJobMult;
        public float Need;
        public bool IsReactive;
        public int MinCoverage;
    }

    public class PawnWorkScoreEntry
    {
        public WorkTypeDef WorkType;
        public string ProfileName;
        public string SensorName;
        public float BaseWeight;
        public float LearnedMult;
        public float Need;
        public float Fitness;
        public float FinalScore;
        public int TargetPriority;
        public int ActualPriority;
        public bool IsPinned;
        public bool IsReactive;
        public bool IsForcedP1;
        public bool IsChildMenial;
        public bool IsChildApprentice;
        public bool IsTopSkill;
        public bool HysteresisHeld;
    }

    public class WorkScoreSnapshot
    {
        public int Tick;
        public List<Pawn> Colonists = new List<Pawn>();
        public List<WorkNeedEntry> ColonyNeeds = new List<WorkNeedEntry>();
        public Dictionary<Pawn, List<PawnWorkScoreEntry>> PawnEntries = new Dictionary<Pawn, List<PawnWorkScoreEntry>>();
    }
}