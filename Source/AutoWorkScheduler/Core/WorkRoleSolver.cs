using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Decides who does what. Works on plain values only, so it can be tested without the game.</summary>
    internal sealed class WorkRoleSolver
    {
        internal const float CoverageNeedThreshold = 0.15f;
        private const float CoverageLoadPenalty = 0.35f;
        private const float CoverageIncumbencyBonus = 1.08f;
        // For jobs without a skill, where a swap gains next to nothing. Outweighs having one more job than someone else.
        private const float SimpleIncumbencyBonus = 1.5f;
        // At importance 0 every score is 0. This is enough to still find the best one.
        private const float FitnessTieBreak = 0.0001f;
        private const float DemandFillNeedThreshold = 0.65f;
        private const float DemandFillMinFitness = 0.35f;
        private const float DemandFillMinScore = 0.25f;
        private const float DemandFillLoadPenalty = 0.25f;
        private const float CrunchNeedThreshold = 1.05f;
        // Cooking has at least this while fresh meals are short.
        private const float MealsShortNeed = 0.90f;
        // An hour of game time.
        private const int StaysLoweredTicks = 2500;
        private const float CrunchMinFitness = 0.01f;
        private const float CrunchMinScore = 0.01f;
        private const float SkillCrunchMinFitness = 0.25f;
        private const float SkillCrunchMinScore = 0.10f;
        private const float PlantCutCrunchMinFitness = 0.20f;
        private const float PlantCutCrunchMinScore = 0.08f;
        private const float ThreatenedGrowMinFitness = 0.10f;
        private const float ThreatenedGrowMinScore = 0.05f;
        private const float ConcurrentCrunchStackPenalty = 0.20f;
        // Behind everyone who is up.
        private const float SleepingDoctorPenalty = 0.001f;
        // From this skill on, most work is of normal quality and food poisoning is rare.
        private const float SkilledEnough = 6f;
        private const float SkillWorthWaitingFor = 4f;
        // Many players set everything to 1. Nobody else would do those jobs if all of them counted.
        private const int MaxHandSetJobs = 2;

        private static readonly Comparison<WorkCandidate> CompareCandidateDesc = (a, b) => b.Score.CompareTo(a.Score);

        private readonly HashSet<WorkCellKey> _forcedP1 = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkCellKey> _forcedP2 = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkCellKey> _leftToSkilled = new HashSet<WorkCellKey>();
        private readonly Dictionary<WorkTypeDef, int> _workCrunchTier = new Dictionary<WorkTypeDef, int>(64);
        private readonly Dictionary<int, int> _pawnMaxCrunchTier = new Dictionary<int, int>(32);
        private readonly Dictionary<int, WorkTypeDef> _deferredSpecialtyP1 = new Dictionary<int, WorkTypeDef>(32);
        private readonly List<WorkCellKey> _demoteScratch = new List<WorkCellKey>(64);
        private readonly Dictionary<WorkCellKey, RoleAssignmentTag> _roleAssignments = new Dictionary<WorkCellKey, RoleAssignmentTag>(128);
        private readonly HashSet<WorkCellKey> _prevCoverageOwners = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkCellKey> _nextCoverageOwners = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkTypeDef> _prevCoveredWork = new HashSet<WorkTypeDef>();
        private readonly Dictionary<WorkTypeDef, int> _assignedCountByWork = new Dictionary<WorkTypeDef, int>(64);
        private readonly Dictionary<int, int> _primaryLoadByPawn = new Dictionary<int, int>(32);
        private readonly Dictionary<int, int> _unknownLoadByPawn = new Dictionary<int, int>(16);
        private readonly List<WorkTypeDef> _coverageWorkOrder = new List<WorkTypeDef>(64);
        private readonly List<HandSetJob> _handSetOwners = new List<HandSetJob>(16);
        private readonly HashSet<WorkCellKey> _prevHandSetOwners = new HashSet<WorkCellKey>();
        private readonly Dictionary<int, (int Known, int Unknown)> _handSetJobsByPawn = new Dictionary<int, (int, int)>(16);
        private readonly HashSet<WorkTypeDef> _standInsMayStop = new HashSet<WorkTypeDef>();
        // Main workers Auto chose, unless a second one should stay.
        private readonly HashSet<WorkCellKey> _ownersUp = new HashSet<WorkCellKey>();
        private readonly Dictionary<WorkTypeDef, WorkCandidate> _inspired = new Dictionary<WorkTypeDef, WorkCandidate>(4);

        // Cached sort delegates (zero per-pass delegate allocations)
        private Dictionary<WorkTypeDef, List<WorkCandidate>> _sortCandidatesRef;
        private Dictionary<WorkTypeDef, float> _sortNeedsRef;
        private readonly Comparison<WorkTypeDef> _compareScarcity;
        private readonly Comparison<WorkTypeDef> _compareNeedDesc;

        public WorkRoleSolver()
        {
            _compareScarcity = CompareByScarcity;
            _compareNeedDesc = CompareByNeedDesc;
        }

        private int CompareByScarcity(WorkTypeDef a, WorkTypeDef b)
        {
            int countA = _sortCandidatesRef[a].Count;
            int countB = _sortCandidatesRef[b].Count;
            int cmp = countA.CompareTo(countB);
            if (cmp != 0) return cmp;
            _sortNeedsRef.TryGetValue(a, out float needA);
            _sortNeedsRef.TryGetValue(b, out float needB);
            return needB.CompareTo(needA);
        }

        private int CompareByNeedDesc(WorkTypeDef a, WorkTypeDef b)
        {
            _workCrunchTier.TryGetValue(a, out int tierA);
            _workCrunchTier.TryGetValue(b, out int tierB);
            int tierCmp = tierB.CompareTo(tierA);
            if (tierCmp != 0) return tierCmp;
            _sortNeedsRef.TryGetValue(a, out float needA);
            _sortNeedsRef.TryGetValue(b, out float needB);
            return needB.CompareTo(needA);
        }

        private static bool IsEmergencyProtected(WorkTypeDef work, WorkScheduleProfileDef profile)
        {
            if (work == null) return false;
            if (profile != null && profile.alwaysAssignOnEmergency && profile.sensor != NeedSensorKind.UrgentHaul)
                return true;
            string name = work.defName;
            return name == "Firefighter"
                || name == "Doctor"
                || name == "Patient"
                || name == "PatientBedRest"
                || name == "Flicker";
        }

        private static int ComputeCrunchTier(WorkTypeDef work, WorkScheduleProfileDef profile, float need, ColonyMapMetrics metrics)
        {
            if (work == null) return 0;

            if (metrics != null && metrics.BlightCount > 0
                && (work.defName == "PlantCutting" || (profile != null && profile.sensor == NeedSensorKind.PlantCutting)))
            {
                return 2;
            }

            if (metrics != null && metrics.FlickCount > 0 && work.defName == "Flicker")
            {
                return 2;
            }

            if (IsEmergencyProtected(work, profile))
                return 0;

            return need >= CrunchNeedThreshold ? 1 : 0;
        }

        private static void GetPass2Thresholds(
            WorkTypeDef work,
            WorkScheduleProfileDef profile,
            bool isBlight,
            bool isCrunch,
            ColonyMapMetrics metrics,
            out float minFit,
            out float minScore)
        {
            if (isBlight)
            {
                minFit = 0f;
                minScore = 0f;
                return;
            }

            if (!isCrunch)
            {
                minFit = DemandFillMinFitness;
                minScore = DemandFillMinScore;
                return;
            }

            NeedSensorKind sensor = profile?.sensor ?? NeedSensorKind.Generic;
            if (sensor == NeedSensorKind.MedicalEmergency && metrics != null && InDanger(metrics) == 0)
            {
                minFit = SkillCrunchMinFitness;
                minScore = SkillCrunchMinScore;
                return;
            }

            if (sensor == NeedSensorKind.Growing || sensor == NeedSensorKind.Harvesting)
            {
                if (metrics != null && metrics.ThreatenedRipeCropCount > 0)
                {
                    minFit = ThreatenedGrowMinFitness;
                    minScore = ThreatenedGrowMinScore;
                }
                else
                {
                    minFit = SkillCrunchMinFitness;
                    minScore = SkillCrunchMinScore;
                }
                return;
            }

            if (sensor == NeedSensorKind.PlantCutting || work.defName == "PlantCutting")
            {
                minFit = PlantCutCrunchMinFitness;
                minScore = PlantCutCrunchMinScore;
                return;
            }

            if (sensor == NeedSensorKind.Construction
                || sensor == NeedSensorKind.Cooking
                || sensor == NeedSensorKind.Mining
                || sensor == NeedSensorKind.Drilling
                || work.defName == "Construction"
                || work.defName == "Hunting")
            {
                minFit = SkillCrunchMinFitness;
                minScore = SkillCrunchMinScore;
                return;
            }

            minFit = CrunchMinFitness;
            minScore = CrunchMinScore;
        }

        /// <summary>Patients who may die without help, and those who have to be carried to a bed first.</summary>
        private static int InDanger(ColonyMapMetrics m) => Math.Max(m.UrgentMedicalCount, m.BleedingDownedCount) + m.RescueCount;

        private static int NotInDanger(ColonyMapMetrics m) => m.RoutineMedicalCount + (m.Splits.Nursing ? 0 : m.HungryPatientCount);

        internal static bool HasPatients(ColonyMapMetrics m) => InDanger(m) + NotInDanger(m) > 0;

        /// <summary>How many doctors the patients need. Two more for everyone in danger, one more for every two others.</summary>
        internal static int DoctorsWanted(ColonyMapMetrics m)
        {
            int danger = InDanger(m);
            return Math.Max(2, 1 + (NotInDanger(m) + 1) / 2 + (danger > 0 ? 1 + 2 * danger : 0));
        }

        private void RecordPawnCrunchTier(int pawnId, int tier)
        {
            if (tier <= 0) return;
            if (!_pawnMaxCrunchTier.TryGetValue(pawnId, out int cur) || tier > cur)
                _pawnMaxCrunchTier[pawnId] = tier;
        }

        public void ResetPass()
        {
            _forcedP1.Clear();
            _forcedP2.Clear();
            _leftToSkilled.Clear();
            _standInsMayStop.Clear();
            _ownersUp.Clear();
            _inspired.Clear();
            JobOfInspiredDoctor = null;
            _workCrunchTier.Clear();
            _pawnMaxCrunchTier.Clear();
            _deferredSpecialtyP1.Clear();
            _roleAssignments.Clear();
        }

        public void DeferSpecialtyLock(int pawnId, WorkTypeDef work)
        {
            _deferredSpecialtyP1[pawnId] = work;
        }

        public bool IsCrunchDemoted(int pawnId, WorkTypeDef work, WorkScheduleProfileDef profile)
        {
            if (!_pawnMaxCrunchTier.TryGetValue(pawnId, out int maxTier) || maxTier <= 0)
                return false;
            if (IsEmergencyProtected(work, profile))
                return false;
            // One operation, recruit or animal, and the inspiration is over.
            if (IsInspiredFor(pawnId, work)) return false;

            _workCrunchTier.TryGetValue(work, out int wTier);
            return wTier < maxTier;
        }

        private bool IsInspiredFor(int pawnId, WorkTypeDef work) =>
            _inspired.Count > 0 && _inspired.TryGetValue(work, out WorkCandidate inspired) && inspired.PawnId == pawnId;

        /// <summary>
        /// Lowered for an urgent job that is over. Often the next one comes within the hour, a single item in the rain for example,
        /// so the number waits that long before it goes back to 1. A job that is urgent itself does not wait.
        /// </summary>
        public bool StaysLowered(WorkCellKey key, int ticksSinceLowered) =>
            ticksSinceLowered < StaysLoweredTicks && !_workCrunchTier.ContainsKey(key.Work) && !IsInspiredFor(key.PawnId, key.Work);

        /// <summary>A main job that is neither urgent itself nor kept at 1 for emergencies.</summary>
        public bool IsOrdinaryMainJob(WorkCellKey key, WorkScheduleProfileDef profile) =>
            IsForcedP1(key) && !_workCrunchTier.ContainsKey(key.Work) && !IsEmergencyProtected(key.Work, profile) && profile?.isReactiveJob != true;

        /// <summary>For doctors who are not called: a patient treated by others does not change their number.</summary>
        internal static float ScoreWhenNotCalled(float score, float need) =>
            need > ColonyNeedFormulas.QuietDoctorNeed ? score * (ColonyNeedFormulas.QuietDoctorNeed / need) : score;

        public void ApplyDeferredSpecialtyLocks(Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache)
        {
            foreach (var kvp in _deferredSpecialtyP1)
            {
                var specKey = new WorkCellKey(kvp.Key, kvp.Value);
                profileCache.TryGetValue(kvp.Value, out WorkScheduleProfileDef prof);
                if (IsCrunchDemoted(kvp.Key, kvp.Value, prof) || IsLeftToInspired(specKey))
                    _forcedP2.Add(specKey);
                else
                    _forcedP1.Add(specKey);
            }

            if (_pawnMaxCrunchTier.Count == 0) return;

            _demoteScratch.Clear();
            foreach (WorkCellKey key in _forcedP1)
            {
                profileCache.TryGetValue(key.Work, out WorkScheduleProfileDef prof);
                if (IsCrunchDemoted(key.PawnId, key.Work, prof))
                    _demoteScratch.Add(key);
            }

            for (int i = 0; i < _demoteScratch.Count; i++)
            {
                WorkCellKey key = _demoteScratch[i];
                _forcedP1.Remove(key);
                _forcedP2.Add(key);
            }
        }

        public bool IsForcedP1(WorkCellKey key) => _forcedP1.Contains(key);
        public bool IsForcedP2(WorkCellKey key) => _forcedP2.Contains(key);
        /// <summary>This colonist stays out of the job, because a much better one is expected back soon.</summary>
        public bool IsLeftToSkilled(WorkCellKey key) => _leftToSkilled.Count > 0 && _leftToSkilled.Contains(key);
        /// <summary>
        /// Somebody is up and does this job. While there is a lot to do, only whoever the player pinned at 1 or set by hand,
        /// or somebody inspired, counts: next to Auto's own main worker, a stand-in goes on.
        /// </summary>
        /// <param name="lowered">Boxes that stay at 2 because of an urgent job. Those colonists do not take the job over yet.</param>
        public bool StandInsMayStop(WorkTypeDef work, WorkScheduleProfileDef profile, HashSet<WorkCellKey> lowered)
        {
            if (_standInsMayStop.Contains(work)) return true;
            foreach (WorkCellKey owner in _ownersUp)
                if (owner.Work == work && !lowered.Contains(owner) && !IsCrunchDemoted(owner.PawnId, work, profile)) return true;
            return false;
        }
        /// <summary>The main workers whose inspiration helps with their job, as of the last pass.</summary>
        public IReadOnlyDictionary<WorkTypeDef, WorkCandidate> Inspired => _inspired;

        /// <summary>Somebody inspired is up and has this job at 1, so everyone else comes after them.</summary>
        public bool IsLeftToInspired(WorkCellKey key) =>
            _inspired.TryGetValue(key.Work, out WorkCandidate inspired) && inspired.Available && inspired.PawnId != key.PawnId;

        /// <summary>The job that treats patients, while its main worker is up and inspired for an operation.</summary>
        public WorkTypeDef JobOfInspiredDoctor { get; private set; }

        /// <summary>Nobody is in danger, and a second doctor would take the operation away from the inspired one.</summary>
        public bool OneDoctorWillDo(ColonyMapMetrics m) => JobOfInspiredDoctor != null && InDanger(m) == 0;

        public RoleAssignmentTag GetRoleAssignmentTag(int pawnId, WorkTypeDef work)
        {
            if (work == null) return RoleAssignmentTag.None;
            return _roleAssignments.TryGetValue(new WorkCellKey(pawnId, work), out RoleAssignmentTag tag)
                ? tag
                : RoleAssignmentTag.None;
        }

        /// <param name="eligibleCount">Colonists the scheduler may assign.</param>
        /// <param name="activePins">Pinned cells of those colonists that are switched on, with their priority.</param>
        /// <param name="handSetJobs">What the player gave to other colonists, from left to right as in the Work tab.</param>
        public void SolveTwoPass(
            int eligibleCount,
            Dictionary<WorkCellKey, int> activePins,
            Dictionary<WorkTypeDef, List<WorkCandidate>> workCandidates,
            Dictionary<WorkTypeDef, float> activeNeeds,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache,
            ColonyMapMetrics metrics,
            bool rememberOwners,
            List<HandSetJob> handSetJobs = null)
        {
            _assignedCountByWork.Clear();
            _primaryLoadByPawn.Clear();
            _unknownLoadByPawn.Clear();
            _nextCoverageOwners.Clear();
            _coverageWorkOrder.Clear();
            _workCrunchTier.Clear();
            _pawnMaxCrunchTier.Clear();

            // Precompute crunch tier for every active work type
            foreach (var kvp in activeNeeds)
            {
                profileCache.TryGetValue(kvp.Key, out WorkScheduleProfileDef prof);
                int tier = ComputeCrunchTier(kvp.Key, prof, kvp.Value, metrics);
                if (tier > 0) _workCrunchTier[kvp.Key] = tier;
            }

            // Pre-Pass: Honor active manual pins toward coverage and load
            foreach (var pin in activePins)
            {
                WorkCellKey key = pin.Key;
                _roleAssignments[key] = RoleAssignmentTag.Pinned;
                _assignedCountByWork.TryGetValue(key.Work, out int cur);
                _assignedCountByWork[key.Work] = cur + 1;

                if (pin.Value == 1 && _workCrunchTier.TryGetValue(key.Work, out int pinTier))
                    RecordPawnCrunchTier(key.PawnId, pinTier);

                profileCache.TryGetValue(key.Work, out WorkScheduleProfileDef prof);
                if (prof == null || !prof.isReactiveJob)
                {
                    _primaryLoadByPawn.TryGetValue(key.PawnId, out int load);
                    _primaryLoadByPawn[key.PawnId] = load + 1;
                }
            }

            CountHandSetJobs(handSetJobs, activeNeeds, profileCache);

            // Collect work types that have candidates and need coverage
            foreach (var kvp in workCandidates)
            {
                WorkTypeDef work = kvp.Key;
                if (kvp.Value.Count == 0) continue;
                activeNeeds.TryGetValue(work, out float need);
                profileCache.TryGetValue(work, out WorkScheduleProfileDef profile);
                if (NeedsMainWorker(work, profile, need)) _coverageWorkOrder.Add(work);
            }

            _sortCandidatesRef = workCandidates;
            _sortNeedsRef = activeNeeds;
            _coverageWorkOrder.Sort(_compareScarcity);

            // Before the loop below, so other jobs know that the inspired colonists have a main job.
            for (int i = 0; i < _coverageWorkOrder.Count; i++)
            {
                WorkTypeDef work = _coverageWorkOrder[i];
                profileCache.TryGetValue(work, out WorkScheduleProfileDef profile);
                PlaceInspired(work, profile, workCandidates[work]);
                if (profile?.sensor == NeedSensorKind.MedicalEmergency && _inspired.TryGetValue(work, out WorkCandidate doctor) && doctor.Available)
                    JobOfInspiredDoctor = work;
            }

            // Pass 1: Guaranteed Coverage (scarcity-first + awake/drafted/mental handoff)
            for (int i = 0; i < _coverageWorkOrder.Count; i++)
            {
                WorkTypeDef work = _coverageWorkOrder[i];
                profileCache.TryGetValue(work, out WorkScheduleProfileDef profile);
                bool isReactive = profile != null && profile.isReactiveJob;
                bool isSimple = profile != null && profile.isUnskilledCarrierRole && !isReactive;
                bool isKnown = CountsAsLoad(work, profile);
                // A second doctor at 1 could take the operation away from the inspired one.
                bool isInspiredUp = _inspired.TryGetValue(work, out WorkCandidate inspired) && inspired.Available;
                int minCoverage = isInspiredUp ? 1 : Math.Max(1, profile?.minCoverage ?? 1);
                int targetCoverage = minCoverage;
                _workCrunchTier.TryGetValue(work, out int workTier);
                bool mechsKeepUp = metrics != null && MechCoverage.Covers(metrics, work, profile?.sensor ?? NeedSensorKind.Generic);

                _assignedCountByWork.TryGetValue(work, out int assigned);
                List<WorkCandidate> candidates = workCandidates[work];
                // So far only those chosen by the player or for their inspiration have the job.
                bool standInsMayStop = isInspiredUp || IsHandSetUp(work) || (assigned > 0 && CountReady(work, candidates, activePins) > 0);
                bool mealsAreShort = profile?.sensor == NeedSensorKind.Cooking && activeNeeds.TryGetValue(work, out float need) && need >= MealsShortNeed;

                while (true)
                {
                    // When everyone chosen so far is asleep, hurt or away, the next one must be someone who is up.
                    bool standIn = assigned >= minCoverage && NeedsStandIn(work, candidates);
                    if (assigned >= targetCoverage && !standIn) break;

                    float skillExpectedBack = assigned >= minCoverage ? SkillExpectedBack(work, candidates) : -1f;
                    int best = -1;
                    float bestEffective = -1f;

                    for (int c = 0; c < candidates.Count; c++)
                    {
                        WorkCandidate cand = candidates[c];
                        var key = new WorkCellKey(cand.PawnId, work);
                        if (_roleAssignments.ContainsKey(key)) continue;
                        if (standIn && !cand.Available) continue;
                        if (ShouldWait(cand, skillExpectedBack)) continue;

                        _primaryLoadByPawn.TryGetValue(cand.PawnId, out int load);
                        // Among themselves they are spread out, in case they do have work.
                        if (!isKnown && _unknownLoadByPawn.TryGetValue(cand.PawnId, out int unknown)) load += unknown;
                        float loadPenalty = isReactive ? 1f : (1f + (load * CoverageLoadPenalty));
                        float incumbency = !_prevCoverageOwners.Contains(key) ? 1.0f
                            : isSimple && cand.Available ? SimpleIncumbencyBonus : CoverageIncumbencyBonus;
                        // While asleep, the main worker keeps work that waits for skill, even with other main jobs.
                        bool isWaitedFor = cand.BackSoon && cand.Skill >= 0f;
                        float availMult = cand.Available || isWaitedFor ? 1.0f : 0.65f;
                        float effective = ((cand.Score + cand.Fitness * FitnessTieBreak) * incumbency * availMult) / loadPenalty;

                        if (effective > bestEffective)
                        {
                            bestEffective = effective;
                            best = c;
                        }
                    }

                    if (best < 0) break;
                    WorkCandidate winner = candidates[best];

                    var winKey = new WorkCellKey(winner.PawnId, work);
                    // Next to mechs that keep up, a colonist is only the backup.
                    _roleAssignments[winKey] = mechsKeepUp ? RoleAssignmentTag.DemandFill : RoleAssignmentTag.CoverageOwner;
                    (mechsKeepUp ? _forcedP2 : _forcedP1).Add(winKey);
                    _nextCoverageOwners.Add(winKey);
                    if (winner.Available && !mealsAreShort) _ownersUp.Add(winKey);
                    if (workTier > 0) RecordPawnCrunchTier(winner.PawnId, workTier);

                    assigned++;
                    _assignedCountByWork[work] = assigned;

                    if (!winner.Available && targetCoverage < candidates.Count && targetCoverage < 2)
                        targetCoverage++;

                    if (!isReactive && !mechsKeepUp)
                    {
                        Dictionary<int, int> loads = isKnown ? _primaryLoadByPawn : _unknownLoadByPawn;
                        loads.TryGetValue(winner.PawnId, out int load);
                        loads[winner.PawnId] = load + 1;
                    }
                }

                if (standInsMayStop) _standInsMayStop.Add(work);

                float expected = SkillExpectedBack(work, candidates);
                for (int c = 0; expected >= 0f && c < candidates.Count; c++)
                {
                    var key = new WorkCellKey(candidates[c].PawnId, work);
                    if (ShouldWait(candidates[c], expected) && !_roleAssignments.ContainsKey(key)) _leftToSkilled.Add(key);
                }
            }

            // Persist coverage owners for next pass's incumbency check
            if (rememberOwners)
            {
                _prevCoverageOwners.Clear();
                _prevCoveredWork.Clear();
                foreach (WorkCellKey k in _nextCoverageOwners)
                {
                    _prevCoverageOwners.Add(k);
                    _prevCoveredWork.Add(k.Work);
                }
                _prevHandSetOwners.Clear();
                for (int i = 0; i < _handSetOwners.Count; i++)
                    _prevHandSetOwners.Add(new WorkCellKey(_handSetOwners[i].PawnId, _handSetOwners[i].Work));
            }

            // Pass 2: Demand-Scaled Fill (highest tier, then highest need first)
            _coverageWorkOrder.Sort(_compareNeedDesc);

            for (int i = 0; i < _coverageWorkOrder.Count; i++)
            {
                WorkTypeDef work = _coverageWorkOrder[i];
                activeNeeds.TryGetValue(work, out float need);
                if (need < DemandFillNeedThreshold) continue;

                profileCache.TryGetValue(work, out WorkScheduleProfileDef profile);
                _workCrunchTier.TryGetValue(work, out int workTier);
                bool isBlight = workTier >= 2 && (work.defName == "PlantCutting" || (profile != null && profile.sensor == NeedSensorKind.PlantCutting));
                bool isCrunch = (workTier > 0 || need >= CrunchNeedThreshold) && !(work == JobOfInspiredDoctor && OneDoctorWillDo(metrics));
                bool patientsWait = isCrunch && profile?.sensor == NeedSensorKind.MedicalEmergency;

                GetPass2Thresholds(work, profile, isBlight, isCrunch, metrics, out float minFit, out float minScore);

                int desired = ComputeDesiredWorkers(work, profile, need, eligibleCount, isBlight, metrics);
                _assignedCountByWork.TryGetValue(work, out int assigned);
                List<WorkCandidate> candidates = workCandidates[work];
                if (isCrunch) assigned -= CountHandSet(work);
                if (patientsWait) assigned = CountReady(work, candidates, activePins);

                while (assigned < desired)
                {
                    int best = -1;
                    float bestEffective = -1f;

                    for (int c = 0; c < candidates.Count; c++)
                    {
                        WorkCandidate cand = candidates[c];
                        // No helpers at importance 0, not even against blight.
                        if (cand.Score <= 0f || cand.Fitness < minFit || cand.Score < minScore) continue;

                        var key = new WorkCellKey(cand.PawnId, work);
                        if (_roleAssignments.ContainsKey(key) || IsLeftToSkilled(key)) continue;

                        _primaryLoadByPawn.TryGetValue(cand.PawnId, out int load);
                        float effective = cand.Score / (1f + (load * DemandFillLoadPenalty));

                        // Split concurrent crunches across separate pawns instead of double-booking
                        if (isCrunch && workTier > 0
                            && _pawnMaxCrunchTier.TryGetValue(cand.PawnId, out int existingTier)
                            && existingTier >= workTier)
                        {
                            effective *= ConcurrentCrunchStackPenalty;
                        }
                        if (patientsWait && !cand.Available) effective *= SleepingDoctorPenalty;

                        if (effective > bestEffective)
                        {
                            bestEffective = effective;
                            best = c;
                        }
                    }

                    if (best < 0) break;
                    int helperId = candidates[best].PawnId;

                    var fillKey = new WorkCellKey(helperId, work);
                    _roleAssignments[fillKey] = RoleAssignmentTag.DemandFill;
                    if (isCrunch)
                    {
                        _forcedP1.Add(fillKey);
                        if (workTier > 0) RecordPawnCrunchTier(helperId, workTier);
                        _primaryLoadByPawn.TryGetValue(helperId, out int curLoad);
                        _primaryLoadByPawn[helperId] = curLoad + 1;
                    }
                    else
                    {
                        _forcedP2.Add(fillKey);
                    }

                    assigned++;
                    _assignedCountByWork[work] = assigned;
                }
            }
        }

        /// <summary>
        /// The best of the colonists whose inspiration helps with the waiting work becomes a main worker,
        /// also next to somebody the player chose.
        /// </summary>
        private void PlaceInspired(WorkTypeDef work, WorkScheduleProfileDef profile, List<WorkCandidate> candidates)
        {
            WorkCandidate? best = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                WorkCandidate cand = candidates[i];
                if (!cand.Inspired || _roleAssignments.ContainsKey(new WorkCellKey(cand.PawnId, work))) continue;
                if (best == null || (cand.Available, cand.Score).CompareTo((best.Value.Available, best.Value.Score)) > 0) best = cand;
            }
            if (best == null) return;

            _inspired[work] = best.Value;
            int id = best.Value.PawnId;
            var key = new WorkCellKey(id, work);
            _roleAssignments[key] = RoleAssignmentTag.CoverageOwner;
            _forcedP1.Add(key);
            if (_workCrunchTier.TryGetValue(work, out int tier)) RecordPawnCrunchTier(id, tier);
            _assignedCountByWork.TryGetValue(work, out int assigned);
            _assignedCountByWork[work] = assigned + 1;
            if (profile == null || !profile.isReactiveJob)
            {
                _primaryLoadByPawn.TryGetValue(id, out int load);
                _primaryLoadByPawn[id] = load + 1;
            }

            // Whoever had the job gets it back afterwards.
            for (int i = 0; i < candidates.Count; i++)
            {
                var earlier = new WorkCellKey(candidates[i].PawnId, work);
                if (_prevCoverageOwners.Contains(earlier)) _nextCoverageOwners.Add(earlier);
            }
        }

        /// <summary>Without its own rule a job always reports work, so its main worker may well have time for others.</summary>
        private static bool CountsAsLoad(WorkTypeDef work, WorkScheduleProfileDef profile) => profile != null || work.defName == "Hunting";

        /// <summary>A job keeps its main worker until nothing is waiting. Otherwise hauling loses and regains one with every harvest.</summary>
        private bool NeedsMainWorker(WorkTypeDef work, WorkScheduleProfileDef profile, float need) =>
            need >= CoverageNeedThreshold || (profile != null && profile.minCoverage > 0 && need > 0.05f)
            || (need > 0f && _prevCoveredWork.Contains(work));

        /// <summary>Colonists the player looks after are main workers too. They get no load, because Auto gives them nothing.</summary>
        private void CountHandSetJobs(
            List<HandSetJob> jobs,
            Dictionary<WorkTypeDef, float> activeNeeds,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache)
        {
            _handSetOwners.Clear();
            _handSetJobsByPawn.Clear();
            if (jobs == null) return;
            for (int i = 0; i < jobs.Count; i++)
            {
                HandSetJob job = jobs[i];
                profileCache.TryGetValue(job.Work, out WorkScheduleProfileDef profile);
                if (profile != null && profile.isReactiveJob) continue;
                var key = new WorkCellKey(job.PawnId, job.Work);
                activeNeeds.TryGetValue(job.Work, out float need);
                // The first item to haul must not take the place of a job with real work.
                if (!NeedsMainWorker(job.Work, profile, need) && !(need > 0f && _prevHandSetOwners.Contains(key))) continue;

                // Without its own rule a job always reports work, so it must not take the place of one that has some.
                bool isKnown = job.Work.defName == "Hunting" || (profile != null && profile.sensor != NeedSensorKind.Generic);
                _handSetJobsByPawn.TryGetValue(job.PawnId, out (int Known, int Unknown) counted);
                // With two busy jobs further left, they hardly get to this one.
                if (counted.Known >= MaxHandSetJobs || (!isKnown && counted.Unknown >= MaxHandSetJobs)) continue;
                _handSetJobsByPawn[job.PawnId] = isKnown ? (counted.Known + 1, counted.Unknown) : (counted.Known, counted.Unknown + 1);

                _handSetOwners.Add(job);
                _roleAssignments[key] = RoleAssignmentTag.Pinned;
                _assignedCountByWork.TryGetValue(job.Work, out int assigned);
                _assignedCountByWork[job.Work] = assigned + 1;
            }
        }

        private int CountHandSet(WorkTypeDef work)
        {
            int count = 0;
            for (int i = 0; i < _handSetOwners.Count; i++)
                if (_handSetOwners[i].Work == work) count++;
            return count;
        }

        /// <summary>Those who are up and have the job. A pin below 1 means that other work comes first.</summary>
        private int CountReady(WorkTypeDef work, List<WorkCandidate> candidates, Dictionary<WorkCellKey, int> activePins)
        {
            int ready = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var key = new WorkCellKey(candidates[i].PawnId, work);
                if (candidates[i].Available && _roleAssignments.ContainsKey(key) && (!activePins.TryGetValue(key, out int pin) || pin == 1)) ready++;
            }
            return ready;
        }

        private bool IsHandSetUp(WorkTypeDef work)
        {
            for (int i = 0; i < _handSetOwners.Count; i++)
                if (_handSetOwners[i].Work == work && _handSetOwners[i].Available) return true;
            return false;
        }

        private bool NeedsStandIn(WorkTypeDef work, List<WorkCandidate> candidates)
        {
            if (IsHandSetUp(work)) return false;

            bool someoneIsUp = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!candidates[i].Available) continue;
                if (_roleAssignments.ContainsKey(new WorkCellKey(candidates[i].PawnId, work))) return false;
                someoneIsUp = true;
            }
            return someoneIsUp;
        }

        /// <summary>
        /// The skill worth waiting for: the best of those who have the job and are back soon. When Auto chose none of them,
        /// also that of whoever would get it if everyone who is back soon were up.
        /// Below 0 when there is no reason to wait, such as when somebody who has the job is up.
        /// </summary>
        private float SkillExpectedBack(WorkTypeDef work, List<WorkCandidate> candidates)
        {
            float skillOfWorkers = -1f;
            float skillOfNext = -1f;
            float bestEffective = -1f;
            bool hasStandIn = false;
            bool autoChoseOne = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                WorkCandidate cand = candidates[i];
                if (cand.Skill < 0f || !(cand.Available || cand.BackSoon)) continue;
                var key = new WorkCellKey(cand.PawnId, work);
                if (_roleAssignments.TryGetValue(key, out RoleAssignmentTag role))
                {
                    if (cand.Available) return -1f;
                    autoChoseOne |= role != RoleAssignmentTag.Pinned;
                    skillOfWorkers = Math.Max(skillOfWorkers, cand.Skill);
                    continue;
                }

                bool hadTheJob = _prevCoverageOwners.Contains(key);
                hasStandIn |= cand.Available && hadTheJob;
                _primaryLoadByPawn.TryGetValue(cand.PawnId, out int load);
                float effective = (cand.Score + cand.Fitness * FitnessTieBreak) * (hadTheJob ? CoverageIncumbencyBonus : 1f) / (1f + (load * CoverageLoadPenalty));
                if (effective <= bestEffective) continue;
                bestEffective = effective;
                skillOfNext = cand.Available ? -1f : cand.Skill;
            }
            for (int i = 0; i < _handSetOwners.Count; i++)
            {
                HandSetJob job = _handSetOwners[i];
                if (job.Work != work || job.Skill < 0f || (!job.Available && !job.BackSoon)) continue;
                if (job.Available) return -1f;
                skillOfWorkers = Math.Max(skillOfWorkers, job.Skill);
            }
            // Whoever stands in got the job while the others were up, so it is not taken away when those go to sleep.
            return autoChoseOne || hasStandIn ? skillOfWorkers : Math.Max(skillOfWorkers, skillOfNext);
        }

        private static bool ShouldWait(WorkCandidate cand, float skillExpectedBack) =>
            cand.Skill >= 0f && cand.Skill < SkilledEnough && skillExpectedBack - cand.Skill >= SkillWorthWaitingFor && skillExpectedBack <= cand.WaitsUpTo;

        public void SolveLegacyMinCoverage(
            Dictionary<WorkTypeDef, List<WorkCandidate>> workCandidates,
            Dictionary<WorkTypeDef, float> activeNeeds,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache)
        {
            foreach (var kvp in workCandidates)
            {
                WorkTypeDef work = kvp.Key;
                if (!profileCache.TryGetValue(work, out WorkScheduleProfileDef profile)) continue;
                if (profile.minCoverage <= 0 || activeNeeds[work] <= 0.05f) continue;

                List<WorkCandidate> candidates = kvp.Value;
                candidates.Sort(CompareCandidateDesc);

                int assigned = 0;
                for (int i = 0; i < candidates.Count && assigned < profile.minCoverage; i++)
                {
                    if (candidates[i].Score <= 0.06f) break;
                    _forcedP1.Add(new WorkCellKey(candidates[i].PawnId, work));
                    assigned++;
                }
            }
        }

        private static int ComputeDesiredWorkers(
            WorkTypeDef work,
            WorkScheduleProfileDef profile,
            float need,
            int eligiblePop,
            bool isBlight,
            ColonyMapMetrics metrics)
        {
            if (eligiblePop <= 1) return 1;
            if (isBlight) return eligiblePop;

            int minCov = Math.Max(1, profile?.minCoverage ?? 1);
            NeedSensorKind sensor = profile?.sensor ?? NeedSensorKind.Generic;
            if (sensor == NeedSensorKind.MedicalEmergency && need >= CrunchNeedThreshold && metrics != null)
                return Math.Min(eligiblePop, DoctorsWanted(metrics));

            int cap;
            if (work != null && work.defName == "Hunting")
            {
                cap = Math.Max(1, (eligiblePop + 1) / 2);
            }
            else
            {
                switch (sensor)
                {
                    case NeedSensorKind.Research:
                    case NeedSensorKind.MedicalSurgery:
                    case NeedSensorKind.AnimalTraining:
                    case NeedSensorKind.TrainingOnly:
                    case NeedSensorKind.Taming:
                    case NeedSensorKind.Recruiting:
                    case NeedSensorKind.Teaching:
                    case NeedSensorKind.Guests:
                    case NeedSensorKind.DarkStudy:
                    case NeedSensorKind.Fishing:
                    case NeedSensorKind.Scanning:
                    case NeedSensorKind.Mortuary:
                    case NeedSensorKind.VehiclesOnly:
                        cap = Math.Max(1, Math.Min(2, eligiblePop / 3));
                        break;
                    case NeedSensorKind.Warden:
                        cap = need >= CrunchNeedThreshold
                            ? Math.Max(2, (eligiblePop + 1) / 2)
                            : Math.Max(1, Math.Min(2, eligiblePop / 3));
                        break;
                    case NeedSensorKind.Handling:
                        cap = need >= CrunchNeedThreshold
                            ? Math.Max(2, (int)Math.Ceiling(eligiblePop * 0.75f))
                            : (need >= 0.85f ? Math.Max(2, (eligiblePop + 1) / 2) : Math.Max(1, Math.Min(2, eligiblePop / 3)));
                        break;
                    case NeedSensorKind.Cooking:
                        cap = Math.Max(1, Math.Min(3, (eligiblePop + 3) / 4));
                        break;
                    case NeedSensorKind.Construction:
                    case NeedSensorKind.Deconstruct:
                    case NeedSensorKind.Smoothing:
                    case NeedSensorKind.CountedTasks:
                    case NeedSensorKind.Mining:
                    case NeedSensorKind.PlantCutting:
                    case NeedSensorKind.WorkTableBills:
                    case NeedSensorKind.Drilling:
                    case NeedSensorKind.ConstructionDelivery:
                        cap = Math.Max(1, (eligiblePop + 1) / 2);
                        break;
                    default:
                        cap = need >= CrunchNeedThreshold
                            ? Math.Max(2, (int)Math.Ceiling(eligiblePop * 0.75f))
                            : Math.Max(2, (eligiblePop + 1) / 2);
                        break;
                }
            }

            int scaled = (int)Math.Ceiling(need * 2.0f);
            if (metrics != null)
            {
                if (work != null && work.defName == "Hunting" && metrics.HuntCount > 0)
                {
                    scaled = Math.Max(1, Math.Min(metrics.HuntCount, (metrics.HuntCount + 2) / 3));
                }
                else if (sensor == NeedSensorKind.Construction)
                {
                    int totalConst = metrics.BuilderTaskCount;
                    if (totalConst > 0) scaled = Math.Max(1, (totalConst + 5) / 6);
                }
                else if (sensor == NeedSensorKind.Deconstruct && metrics.DeconstructCount > 0)
                {
                    scaled = Math.Max(1, (metrics.DeconstructCount + 5) / 6);
                }
                else if (sensor == NeedSensorKind.Smoothing && metrics.SmoothCount > 0)
                {
                    scaled = (metrics.SmoothCount + 5) / 6;
                }
                else if (sensor == NeedSensorKind.CountedTasks && work != null && metrics.ExtraTasksByWork.TryGetValue(work, out int counted))
                {
                    scaled = (counted + 2) / 3;
                }
                else if (sensor == NeedSensorKind.Merging)
                {
                    scaled = 1;
                }
                else if (sensor == NeedSensorKind.AreaClearing && work != null && metrics.CellsByWork.TryGetValue(work, out int cells))
                {
                    scaled = (cells + 19) / 20;
                }
                else if (sensor == NeedSensorKind.Mining)
                {
                    int mineWorkers = (metrics.MineCount > 0 ? (metrics.MineCount + 7) / 8 : 0) + metrics.DrillsForMiners;
                    if (mineWorkers > 0) scaled = Math.Max(1, mineWorkers);
                }
                else if (sensor == NeedSensorKind.Drilling && metrics.ActiveDeepDrillCount > 0)
                {
                    scaled = metrics.ActiveDeepDrillCount;
                }
                else if (sensor == NeedSensorKind.WorkTableBills && work != null)
                {
                    metrics.ActiveBenchesByWork.TryGetValue(work, out int benches);
                    int targetBenches = benches > 0 ? benches : (metrics.UnspecifiedWorkBills > 0 ? 1 : 0);
                    if (metrics.ExtraTasksByWork.ContainsKey(work)) targetBenches++;
                    if (targetBenches > 0) scaled = targetBenches;
                }

                // One each, because only one colonist at a time works on a vehicle.
                if (work != null && metrics.VehicleTasksByWork.TryGetValue(work, out int vehicles)) scaled = Math.Max(scaled, vehicles);
                if (work != null && metrics.TrapsByWork.TryGetValue(work, out int traps)) scaled = Math.Max(scaled, (traps + 2) / 3);
                if (work != null && metrics.EntitiesByWork.TryGetValue(work, out int entities)) scaled = Math.Max(scaled, entities);
            }

            int mechs = metrics?.MechsOn(work) ?? 0;
            scaled -= mechs;
            if (need >= CrunchNeedThreshold)
            {
                float severity = Clamp01((need - CrunchNeedThreshold) / 0.35f);
                int crunchDesired = (int)Math.Ceiling(eligiblePop * (0.50f + (0.25f * severity)));
                int taskCap = GetCrunchTaskCap(work, sensor, eligiblePop, metrics);
                bool capped = taskCap > 0;
                if (mechs > 0)
                {
                    // With the tasks counted, mechs come off those, so a big backlog still calls everyone it can use.
                    if (capped) taskCap = MechCoverage.WorkersLeft(metrics, sensor, mechs, taskCap);
                    else crunchDesired -= mechs;
                }
                if (capped && crunchDesired > taskCap)
                    crunchDesired = taskCap;
                if (crunchDesired > scaled) scaled = crunchDesired;
                if (capped && scaled > taskCap) scaled = taskCap;
            }

            return Math.Max(minCov, Math.Min(cap, scaled));
        }

        private static int GetCrunchTaskCap(WorkTypeDef work, NeedSensorKind sensor, int eligiblePop, ColonyMapMetrics metrics)
        {
            if (metrics == null) return 0;

            if (work != null && work.defName == "Flicker" && metrics.FlickCount > 0)
                return Math.Max(1, metrics.FlickCount);

            if (work != null && work.defName == "Hunting" && metrics.HuntCount > 0)
                return Math.Max(1, metrics.HuntCount);

            switch (sensor)
            {
                case NeedSensorKind.Rescuing:
                    return metrics.RescueCount;

                case NeedSensorKind.Childcare:
                    return metrics.HungryBabyCount > 0 ? Math.Max(1, metrics.HungryBabyCount) : 0;

                case NeedSensorKind.MedicalNursing:
                    return metrics.HungryPatientCount > 0 ? Math.Max(1, metrics.HungryPatientCount) : 0;

                case NeedSensorKind.Warden:
                    int wardenTasks = metrics.HungryPrisonerCount + metrics.CalmableMentalBreakCount;
                    return wardenTasks > 0 ? Math.Max(1, wardenTasks) : 0;

                case NeedSensorKind.Handling:
                    return metrics.RoamingAnimalCount;

                case NeedSensorKind.Refueling:
                    return metrics.CriticalRefuelCount > 0 ? Math.Max(1, metrics.CriticalRefuelCount) : 0;

                case NeedSensorKind.Rearming:
                    return metrics.CriticalRearmCount > 0 ? Math.Max(1, metrics.CriticalRearmCount) : 0;

                case NeedSensorKind.RefuelAndRearm:
                    return metrics.CriticalRefuelCount + metrics.CriticalRearmCount;

                case NeedSensorKind.Repair:
                    return metrics.CriticalRepairCount > 0 ? Math.Max(1, metrics.CriticalRepairCount) : 0;

                case NeedSensorKind.Maintenance:
                    int critMaint = metrics.CriticalRefuelCount + metrics.CriticalRearmCount + metrics.CriticalRepairCount;
                    return critMaint > 0 ? Math.Max(1, critMaint) : 0;

                case NeedSensorKind.Construction:
                    int totalConst = metrics.BuilderTaskCount;
                    int buildCap = totalConst > 0 ? Math.Max(2, (totalConst + 5) / 6) : 0;
                    int repCap = metrics.CriticalRepairCount > 0 ? Math.Max(1, metrics.CriticalRepairCount) : 0;
                    return Math.Max(buildCap, repCap);

                case NeedSensorKind.Deconstruct:
                    return metrics.DeconstructCount > 0 ? Math.Max(2, (metrics.DeconstructCount + 5) / 6) : 0;

                case NeedSensorKind.Mining:
                    int mineCap = (metrics.MineCount > 0 ? (metrics.MineCount + 7) / 8 : 0) + metrics.DrillsForMiners;
                    return mineCap > 0 ? Math.Max(1, mineCap) : 0;

                case NeedSensorKind.PlantCutting:
                    int earlyCrops = Math.Min(ColonyMapMetrics.MaxRipeCropCap, metrics.EarlyHarvestCount);
                    return metrics.PlantCutCount > 0 ? Math.Max(2, Math.Max((metrics.PlantCutCount + 7) / 8, (earlyCrops + 3) / 4)) : 0;

                case NeedSensorKind.UrgentHaul:
                    return metrics.UrgentHaulCount > 0 ? Math.Max(1, metrics.UrgentHaulCount) : 0;

                case NeedSensorKind.GeneralHauling:
                case NeedSensorKind.Hauling:
                    int haulCrunchThresh = Math.Max(35, eligiblePop * 7);
                    int backlogCap = metrics.HaulableCount >= haulCrunchThresh
                        ? Math.Max(2, (metrics.HaulableCount + 11) / 12)
                        : 0;
                    int haulUrgent = metrics.SpoilingHaulCount + metrics.DeterioratingHaulCount;
                    if (sensor == NeedSensorKind.Hauling) haulUrgent += metrics.CriticalRefuelCount + metrics.CriticalRearmCount;
                    int urgentCap = haulUrgent > 0 ? Math.Max(1, haulUrgent) : 0;
                    return Math.Max(backlogCap, urgentCap);

                case NeedSensorKind.Cleaning:
                    int totalClean = metrics.FilthCount + (metrics.WeatheringRestoreCount * 3);
                    return totalClean > 0 ? Math.Max(2, (totalClean + 14) / 15) : 0;

                case NeedSensorKind.Harvesting:
                case NeedSensorKind.Growing:
                    bool harvests = sensor == NeedSensorKind.Harvesting || !metrics.Splits.Harvesting;
                    int crops = !harvests ? 0 : metrics.ThreatenedRipeCropCount > 0 ? metrics.ThreatenedRipeCropCount : metrics.RipeCropCount;
                    int harvestCap = crops > 0 ? Math.Max(2, (crops + 3) / 4) : 0;
                    int sowCap = sensor == NeedSensorKind.Growing && metrics.SowableCellCount > 0 ? Math.Max(2, (metrics.SowableCellCount + 7) / 8) : 0;
                    return Math.Max(harvestCap, sowCap);

                default:
                    return 0;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
