using System;
using System.Collections.Generic;
using System.Globalization;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>One sentence: a language file key and the values that go into it.</summary>
    public readonly struct Reason
    {
        public readonly string Key;
        public readonly string[] Values;

        public Reason(string key, params string[] values)
        {
            Key = key;
            Values = values;
        }
    }

    /// <summary>Why the most skilled colonist is not the one who does a job.</summary>
    public enum BestColonistState
    {
        /// <summary>Nothing special to say.</summary>
        Normal,
        SetByPlayer,
        /// <summary>Cannot work right now, such as asleep, drafted, sick in bed or packing a caravan.</summary>
        Away,
        PoorSight,
        MainElsewhere
    }

    /// <summary>What is known about one cell of the Work tab, as plain values. Texts are null when there is nothing to say.</summary>
    public struct PriorityFacts
    {
        public bool AutoOn;
        public bool ColonistIsManual;
        public bool Pinned;
        /// <summary>False for jobs the scheduler does not hand out. Patient and Bed rest are only put first, see RestJob.</summary>
        public bool JobIsManaged;
        /// <summary>Patient or Bed rest. Auto keeps them at 1 and leaves 0 alone.</summary>
        public bool RestJob;
        /// <summary>The last pass scored this colonist for this job.</summary>
        public bool Scored;
        public int Priority;
        public RoleAssignmentTag Role;
        public float Need;

        /// <summary>Someone who does this job, such as "cook".</summary>
        public string Worker;
        public string OtherMainWorkers;
        /// <summary>The name of the inspiration that makes this colonist the main worker.</summary>
        public string Inspiration;
        /// <summary>The text for a task that only this colonist can do.</summary>
        public string OwnTask;

        public string SkillName;
        public float Skill;
        /// <summary>1 is the best. Colonists with the same skill share a rank.</summary>
        public int SkillRank;
        public int SkilledCount;
        /// <summary>The most skilled of the others. Null when nobody better may do the task in OwnTask.</summary>
        public string BestName;
        public float BestSkill;
        public BestColonistState BestState;
        public string BestJob;
        /// <summary>What is left of the sight in percent, for this colonist and the best one. Null when it does not make them clearly worse.</summary>
        public int? LostSight;
        public int? BestLostSight;

        /// <summary>Jobs this colonist does before this one, and how many more there are.</summary>
        public string EarlierJobs;
        public int EarlierMore;
        /// <summary>How many jobs the colonist has, when that is why this one was left out.</summary>
        public int FullListOf;
        /// <summary>Left out because a much better colonist is expected back soon.</summary>
        public bool WaitsForSkill;
        /// <summary>An inspired colonist is up and does this job.</summary>
        public bool LeftToInspired;
        /// <summary>The waiting work asks for another skill level: from NeededFrom to NeededTo.</summary>
        public bool CannotStart;
        public int NeededFrom;
        public int NeededTo;

        public string UrgentJob;
        /// <summary>Still lowered for an urgent job that has just ended.</summary>
        public bool UrgentJobIsOver;
        public string ProtectedJob;
        public bool ChildJob;
        /// <summary>What pins changed: 1 is nothing, 1.35 is 35% more.</summary>
        public float Learned;
        /// <summary>The importance set in the settings, and what it is when nobody changes it.</summary>
        public float Importance;
        public float NormalImportance;

        /// <summary>Auto chose this number, so the scheduler's own reasons apply.</summary>
        public bool ChosenByAuto => AutoOn && !ColonistIsManual && !Pinned && JobIsManaged && Scored;
    }

    /// <summary>Says why a colonist has a priority, with the numbers behind it.</summary>
    public static class PriorityExplainer
    {
        /// <summary>The first line: this colonist's part in the job, their skill, and what they do first.</summary>
        public static void ExplainColonist(in PriorityFacts f, List<Reason> reasons)
        {
            reasons.Clear();
            if (!f.JobIsManaged && !f.RestJob)
            {
                reasons.Add(new Reason("AWS_WhyNotManaged"));
                return;
            }

            if (f.Pinned) reasons.Add(f.Priority > 0 ? new Reason("AWS_WhyPinned", Number(f.Priority)) : new Reason("AWS_WhyPinnedOff"));
            else if (!f.AutoOn) reasons.Add(new Reason("AWS_WhyAutoOff"));
            else if (f.ColonistIsManual)
            {
                reasons.Add(new Reason("AWS_WhyManual"));
                // They count as a main worker, so Auto does not pick another one.
                if (f.Role == RoleAssignmentTag.Pinned && f.Priority == 1) reasons.Add(new Reason("AWS_WhyMain", f.Worker));
            }
            else if (f.RestJob) reasons.Add(new Reason(f.Priority > 0 ? "AWS_WhyRest" : "AWS_WhyRestOff"));
            else if (!f.Scored) reasons.Add(new Reason("AWS_WhyNotYet"));
            else AddRole(f, reasons);

            AddSkill(f, reasons);

            if (f.ChosenByAuto && f.Priority > 1 && f.EarlierJobs != null)
                reasons.Add(f.EarlierMore > 0
                    ? new Reason("AWS_WhyAfterMore", f.EarlierJobs, Number(f.EarlierMore))
                    : new Reason("AWS_WhyAfter", f.EarlierJobs));
        }

        /// <summary>The second line: how much work is waiting, and what moved the number up or down.</summary>
        public static void ExplainJob(in PriorityFacts f, ColonyMapMetrics metrics, WorkTypeDef work, NeedSensorKind sensor, int colonistCount, List<Reason> reasons)
        {
            reasons.Clear();
            if (!f.JobIsManaged) return;
            WorkAmounts.Describe(metrics, work, sensor, colonistCount, f.Need, reasons);
            int mechs = metrics.MechsOn(work);
            if (mechs > 0)
            {
                bool cover = MechCoverage.Covers(metrics, work, sensor);
                string key = metrics.RobotWork.Contains(work)
                    ? cover ? "AWS_WhyRobotsCover" : "AWS_WhyRobots"
                    : cover ? "AWS_WhyMechsCover" : "AWS_WhyMechs";
                reasons.Add(new Reason(key, Number(mechs)));
            }
            // Someone who waits for a better colonist is left out for that reason alone.
            if (!f.ChosenByAuto || (f.Priority <= 0 && f.WaitsForSkill)) return;

            if (f.UrgentJob != null && f.Priority != 1) reasons.Add(new Reason("AWS_WhyUrgentElsewhere", f.UrgentJob));
            else if (f.UrgentJobIsOver && f.Priority == 2) reasons.Add(new Reason("AWS_WhyUrgentIsOver"));
            else if (f.ProtectedJob != null && f.Priority != 1) reasons.Add(new Reason("AWS_WhyProtected", f.ProtectedJob));
            if (f.ChildJob) reasons.Add(new Reason("AWS_WhyChild"));

            int learned = (int)Math.Round((f.Learned - 1f) * 100f);
            if (learned >= 5) reasons.Add(new Reason("AWS_WhyLearnedUp", Number(learned)));
            else if (learned <= -5) reasons.Add(new Reason("AWS_WhyLearnedDown", Number(-learned)));

            // A saved importance can match the normal one, so compare what the player would read.
            string importance = Number(f.Importance, "0.##");
            string normal = Number(f.NormalImportance, "0.##");
            if (importance != normal) reasons.Add(new Reason("AWS_WhyImportance", importance, normal));
        }

        private static void AddRole(in PriorityFacts f, List<Reason> reasons)
        {
            if (f.Priority > 0 && f.Role == RoleAssignmentTag.CoverageOwner)
                reasons.Add(new Reason("AWS_WhyMain", f.Worker));
            else if (f.Priority > 0 && f.Role == RoleAssignmentTag.DemandFill)
                reasons.Add(new Reason("AWS_WhyHelper", f.Worker));
            if (f.Priority == 1 && f.Inspiration != null)
                reasons.Add(new Reason("AWS_WhyInspired", f.Inspiration));
            if (f.Priority > 0 && f.OwnTask != null)
                reasons.Add(new Reason(f.OwnTask));
            // Between a bill for beginners and one for experts, a range would not explain it.
            if (f.CannotStart && f.SkillName != null && (f.Skill < f.NeededFrom || f.Skill > f.NeededTo))
                reasons.Add(new Reason("AWS_WhyCannotStart", f.SkillName, Number(f.NeededFrom), Number(f.NeededTo)));

            if (f.Priority <= 0 && f.WaitsForSkill)
                reasons.Add(new Reason("AWS_WhyWaitsForSkill"));
            else if (f.Priority <= 0 && f.LeftToInspired)
                reasons.Add(new Reason("AWS_WhyLeftToInspired"));
            else if (f.Priority <= 0 && f.FullListOf > 0)
                reasons.Add(new Reason("AWS_WhyListFull", Number(f.FullListOf)));
            if (f.OtherMainWorkers != null)
                reasons.Add(new Reason(f.Role == RoleAssignmentTag.CoverageOwner ? "AWS_WhyAlsoMain" : "AWS_WhyMainIs", f.Worker, f.OtherMainWorkers));
        }

        private static void AddSkill(in PriorityFacts f, List<Reason> reasons)
        {
            if (f.SkillName == null) return;
            string skill = Number(f.Skill);
            if (f.SkilledCount <= 1)
                reasons.Add(new Reason("AWS_WhySkillOnly", f.SkillName, skill));
            else if (f.SkillRank <= 1)
                reasons.Add(new Reason("AWS_WhySkillBest", f.SkillName, skill, Number(f.SkilledCount)));
            else
                reasons.Add(new Reason("AWS_WhySkillRank", f.SkillName, skill, Number(f.SkillRank), Number(f.SkilledCount)));
            if (f.LostSight.HasValue) reasons.Add(new Reason("AWS_WhySight", Number(f.LostSight.Value)));

            if (f.BestName == null || f.SkillRank <= 1) return;
            string best = Number(f.BestSkill);
            switch (f.BestState)
            {
                case BestColonistState.SetByPlayer: reasons.Add(new Reason("AWS_WhyBestManual", f.BestName, best)); break;
                case BestColonistState.Away: reasons.Add(new Reason("AWS_WhyBestAway", f.BestName, best)); break;
                case BestColonistState.PoorSight: reasons.Add(new Reason("AWS_WhyBestSight", f.BestName, best, Number(f.BestLostSight ?? 0))); break;
                case BestColonistState.MainElsewhere: reasons.Add(new Reason("AWS_WhyBestElsewhere", f.BestName, best, f.BestJob)); break;
                default: reasons.Add(new Reason("AWS_WhyBest", f.BestName, best)); break;
            }
        }

        internal static string Number(float value, string format = "0.#") => value.ToString(format, CultureInfo.InvariantCulture);
    }
}