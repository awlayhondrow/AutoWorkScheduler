using System;
using Verse;

namespace AutoWorkScheduler
{
    public enum RoleAssignmentTag
    {
        None,
        Pinned,
        CoverageOwner,
        DemandFill
    }

    /// <summary>One cell of the Work tab: a colonist and a job.</summary>
    public readonly struct WorkCellKey : IEquatable<WorkCellKey>
    {
        public readonly int PawnId;
        public readonly WorkTypeDef Work;

        public WorkCellKey(int pawnId, WorkTypeDef work)
        {
            PawnId = pawnId;
            Work = work;
        }

        public bool Equals(WorkCellKey other) => PawnId == other.PawnId && Work == other.Work;
        public override bool Equals(object obj) => obj is WorkCellKey other && Equals(other);
        public override int GetHashCode() => (PawnId * 397) ^ (Work != null ? Work.shortHash : 0);
    }

    /// <summary>A colonist who could do a job, as plain values so the solver does not need the game.</summary>
    internal readonly struct WorkCandidate
    {
        public readonly int PawnId;
        /// <summary>Can work now: not asleep, drafted, downed, sick in bed or the like.</summary>
        public readonly bool Available;
        public readonly float Fitness;
        public readonly float Score;
        /// <summary>Away now but expected back soon, such as asleep.</summary>
        public readonly bool BackSoon;
        /// <summary>Below 0 when this job does not wait for a skilled colonist.</summary>
        public readonly float Skill;
        /// <summary>Has an inspiration that helps with the work that is waiting.</summary>
        public readonly bool Inspired;
        /// <summary>Someone more skilled than this may not do all the work that is open to this colonist, so there is no point in waiting for them.</summary>
        public readonly float WaitsUpTo;

        public WorkCandidate(int pawnId, bool available, float fitness, float score, bool backSoon = false, float skill = -1f, bool inspired = false, float waitsUpTo = float.MaxValue)
        {
            PawnId = pawnId;
            Available = available;
            Fitness = fitness;
            Score = score;
            BackSoon = backSoon;
            Skill = skill;
            Inspired = inspired;
            WaitsUpTo = waitsUpTo;
        }
    }

    /// <summary>A job at 1 of a colonist whose priorities the player sets.</summary>
    internal readonly struct HandSetJob
    {
        public readonly int PawnId;
        public readonly WorkTypeDef Work;
        /// <summary>These three mean the same as for a WorkCandidate.</summary>
        public readonly bool Available;
        public readonly bool BackSoon;
        public readonly float Skill;

        public HandSetJob(int pawnId, WorkTypeDef work, bool available, bool backSoon = false, float skill = -1f)
        {
            PawnId = pawnId;
            Work = work;
            Available = available;
            BackSoon = backSoon;
            Skill = skill;
        }
    }
}
