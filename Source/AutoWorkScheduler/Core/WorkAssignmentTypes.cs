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
        /// <summary>Awake, not drafted, not downed and not in a mental break.</summary>
        public readonly bool Available;
        public readonly float Fitness;
        public readonly float Score;

        public WorkCandidate(int pawnId, bool available, float fitness, float score)
        {
            PawnId = pawnId;
            Available = available;
            Fitness = fitness;
            Score = score;
        }
    }
}
