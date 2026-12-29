using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    public enum WeakSpotKind
    {
        None,
        /// <summary>No colonist can do the job.</summary>
        Nobody,
        /// <summary>One colonist can do the job.</summary>
        OnlyOne,
        /// <summary>One colonist is much better than everyone else.</summary>
        FarAhead,
        /// <summary>Several can do the job, but none of them well.</summary>
        LowSkill
    }

    /// <summary>Who can do one job, as plain values.</summary>
    public struct JobStaffing
    {
        public WorkTypeDef Work;
        /// <summary>Colonists who can do the job.</summary>
        public int Capable;
        /// <summary>Mechs that can do the job.</summary>
        public int Mechs;
        /// <summary>Null for jobs that need no skill.</summary>
        public string SkillName;
        public string BestName;
        public float BestSkill;
        public string SecondName;
        public float SecondSkill;
        /// <summary>The colonist, other than the best one, who learns this fastest. Null when nobody has a passion for it.</summary>
        public string Learner;
        public float LearnerSkill;
        public bool WorkIsWaiting;
    }

    /// <summary>Finds jobs that would stop, or go badly, if one colonist were gone.</summary>
    public static class WeakSpots
    {
        /// <summary>Below this, a colony has nobody who is good at a job.</summary>
        public const float GoodSkill = 6f;

        public static WeakSpotKind Judge(in JobStaffing job)
        {
            if (job.Capable <= 1 && job.Mechs > 0) return WeakSpotKind.None;
            if (job.Capable <= 0) return WeakSpotKind.Nobody;
            if (job.Capable == 1) return WeakSpotKind.OnlyOne;
            if (job.SkillName == null) return WeakSpotKind.None;
            if (job.BestSkill < GoodSkill) return WeakSpotKind.LowSkill;
            return job.SecondSkill < GoodSkill && job.SecondSkill <= job.BestSkill * 0.5f ? WeakSpotKind.FarAhead : WeakSpotKind.None;
        }

        /// <summary>What is wrong, and who could learn the job.</summary>
        public static void Describe(in JobStaffing job, List<Reason> reasons)
        {
            reasons.Clear();
            string best = PriorityExplainer.Number(job.BestSkill);
            switch (Judge(job))
            {
                case WeakSpotKind.None: return;
                case WeakSpotKind.Nobody: reasons.Add(new Reason("AWS_WeakNobody")); return;
                case WeakSpotKind.OnlyOne:
                    reasons.Add(job.SkillName == null
                        ? new Reason("AWS_WeakOnlyOne", job.BestName)
                        : new Reason("AWS_WeakOnlyOneSkill", job.BestName, job.SkillName, best));
                    return;
                case WeakSpotKind.FarAhead:
                    reasons.Add(new Reason("AWS_WeakFarAhead", job.BestName, job.SkillName, best, job.SecondName, PriorityExplainer.Number(job.SecondSkill)));
                    break;
                case WeakSpotKind.LowSkill:
                    reasons.Add(new Reason("AWS_WeakLowSkill", job.BestName, job.SkillName, best));
                    break;
            }
            if (job.Learner != null) reasons.Add(new Reason("AWS_WeakLearner", job.Learner, PriorityExplainer.Number(job.LearnerSkill)));
        }

        /// <summary>Keeps only the weak spots: jobs with work waiting first, then the most serious.</summary>
        public static void KeepAndSort(List<JobStaffing> jobs)
        {
            jobs.RemoveAll(job => Judge(job) == WeakSpotKind.None);
            jobs.Sort((a, b) =>
            {
                if (a.WorkIsWaiting != b.WorkIsWaiting) return a.WorkIsWaiting ? -1 : 1;
                int byKind = Judge(a).CompareTo(Judge(b));
                return byKind != 0 ? byKind : b.Work.naturalPriority.CompareTo(a.Work.naturalPriority);
            });
        }
    }
}
