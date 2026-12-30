using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AutoWorkScheduler
{
    public class MapComponent_AutoWorkScheduler : MapComponent
    {
        private readonly struct ScoredWorkItem
        {
            public readonly WorkTypeDef Work;
            public readonly WorkScheduleProfileDef Profile;
            public readonly float BaseWeight;
            public readonly float LearnedMult;
            public readonly float Need;
            public readonly float Fitness;
            public readonly float Score;
            public readonly bool IsChildMenial;
            public readonly bool IsChildApprentice;
            public readonly bool IsTopSkill;
            public readonly bool IsSpecialistDampened;

            public ScoredWorkItem(
                WorkTypeDef work, WorkScheduleProfileDef profile,
                float baseWeight, float learnedMult, float need, float fitness, float score,
                bool isChildMenial, bool isChildApprentice, bool isTopSkill, bool isSpecialistDampened)
            {
                Work = work;
                Profile = profile;
                BaseWeight = baseWeight;
                LearnedMult = learnedMult;
                Need = need;
                Fitness = fitness;
                Score = score;
                IsChildMenial = isChildMenial;
                IsChildApprentice = isChildApprentice;
                IsTopSkill = isTopSkill;
                IsSpecialistDampened = isSpecialistDampened;
            }
        }

        /// <summary>What is the same for every colonist while they are scored.</summary>
        private struct JobFacts
        {
            public bool Active;
            public float Need;
            public WorkScheduleProfileDef Profile;
            public float BaseWeight;
            public float LearnedJob;
            public float PinBoost;
            public float ColonyBest;
            public bool Menial;
            public bool Apprentice;
            public List<WorkCandidate> Candidates;
        }

        private JobFacts[] _jobFacts = new JobFacts[0];

        private const int EmergencyCooldownTicks = 250;
        private const int UnassignCooldownTicks = 1000;
        private const int PruneIntervalPasses = 20;
        // Half a day. Nobody waits any longer for a skilled colonist.
        private const int LongAwayTicks = 30000;

        private static readonly Comparison<ScoredWorkItem> CompareScoredDesc = (a, b) => b.Score.CompareTo(a.Score);
        // From left to right as in the Work tab.
        private static readonly Comparison<HandSetJob> CompareColumns = (a, b) =>
            a.Work.naturalPriority != b.Work.naturalPriority ? b.Work.naturalPriority.CompareTo(a.Work.naturalPriority) : a.Work.index.CompareTo(b.Work.index);
        private static readonly Comparison<WorkNeedEntry> CompareWorkNeedDesc = (a, b) => (b.BaseWeight * b.LearnedJobMult * b.Need).CompareTo(a.BaseWeight * a.LearnedJobMult * a.Need);

        private GameComponent_AutoWorkScheduler _state;
        private LegacyMapState _legacyState;
        private int _seenRevision;
        private bool _hadMainWorkers;

        // Save-wide choices, shared by every map.
        private GameComponent_AutoWorkScheduler State =>
            _state ?? (_state = Current.Game.GetComponent<GameComponent_AutoWorkScheduler>());
        private PinLearningState Pins => State.Pins;

        public bool schedulerEnabled
        {
            get => State.schedulerEnabled;
            set => State.schedulerEnabled = value;
        }

        public WorkScoreSnapshot LastSnapshot { get; private set; }
        public double LastPassMs { get; private set; }
        public double AvgPassMs { get; private set; }

        private readonly WorkRoleSolver _solver = new WorkRoleSolver();

        private readonly Dictionary<WorkCellKey, float> _lastScores = new Dictionary<WorkCellKey, float>();
        private readonly Dictionary<WorkCellKey, int> _lastActiveTicks = new Dictionary<WorkCellKey, int>();
        private readonly Dictionary<WorkCellKey, int> _lastMainTicks = new Dictionary<WorkCellKey, int>();
        private readonly Dictionary<WorkCellKey, int> _lastLoweredTicks = new Dictionary<WorkCellKey, int>();
        private readonly HashSet<WorkCellKey> _prevCrunchDemoted = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkCellKey> _currCrunchDemoted = new HashSet<WorkCellKey>();
        // Boxes that are lower because somebody else is inspired.
        private readonly HashSet<WorkCellKey> _prevGaveWay = new HashSet<WorkCellKey>();
        private readonly HashSet<WorkCellKey> _currGaveWay = new HashSet<WorkCellKey>();
        private readonly List<WorkCellKey> _pruneScratch = new List<WorkCellKey>(32);

        private readonly HashSet<int> _keptInBed = new HashSet<int>();
        private readonly Dictionary<WorkTypeDef, int> _wasInspired = new Dictionary<WorkTypeDef, int>(4);
        private readonly Dictionary<int, int> _awaySince = new Dictionary<int, int>(32);
        private int _awayLookTick = -1;
        private bool _anyCookWillDo;

        private readonly ColonyMapMetrics _metrics = new ColonyMapMetrics();
        private readonly SkillSheet _skills = new SkillSheet();
        private readonly ModTaskWatch _modTasks = new ModTaskWatch();
        private readonly Stopwatch _timer = new Stopwatch();
        private readonly List<ColonyAlert> _alerts = new List<ColonyAlert>(16);

        private readonly List<Pawn> _colonists = new List<Pawn>(32);
        private readonly Dictionary<int, Pawn> _colonistById = new Dictionary<int, Pawn>(32);
        private readonly Dictionary<WorkCellKey, int> _activePins = new Dictionary<WorkCellKey, int>(64);
        private readonly List<HandSetJob> _handSetJobs = new List<HandSetJob>(32);
        private readonly Dictionary<WorkTypeDef, int> _activeHighPinsByWork = new Dictionary<WorkTypeDef, int>(16);
        private readonly Dictionary<WorkTypeDef, float> _activeNeeds = new Dictionary<WorkTypeDef, float>(64);
        private readonly Dictionary<WorkTypeDef, float> _colonyBest = new Dictionary<WorkTypeDef, float>(64);
        private readonly Dictionary<Pawn, float> _personalBest = new Dictionary<Pawn, float>(32);
        private readonly Dictionary<Pawn, float> _opportunityCosts = new Dictionary<Pawn, float>(32);
        private readonly List<List<ScoredWorkItem>> _pawnScoreLists = new List<List<ScoredWorkItem>>(32);
        private readonly Dictionary<WorkTypeDef, List<WorkCandidate>> _workCandidates = new Dictionary<WorkTypeDef, List<WorkCandidate>>(64);
        private readonly List<List<WorkCandidate>> _candidatePool = new List<List<WorkCandidate>>(64);

        private int _nextStandardRunTick = -1;
        private int _nextEmergencyPollTick = -1;
        private int _lastEmergencyRunTick = -EmergencyCooldownTicks;
        private int _prevDraftedCount;
        private int _undraftDeferUntilTick;
        private const int UndraftSettleTicks = 45;
        private const int MaxNonReactiveActiveCols = 8;
        private bool _wasInEmergency;
        private int _passSamples;

        private readonly PriorityChangeLog _changes = new PriorityChangeLog();
        private readonly List<Reason> _amountScratch = new List<Reason>(8);
        private readonly Func<int, string> _nameOf;
        private readonly Func<WorkTypeDef, Reason?> _amountOf;

        public MapComponent_AutoWorkScheduler(Map map) : base(map)
        {
            _nameOf = id => _colonistById[id].LabelShortCap;
            _amountOf = AmountWaiting;
        }

        /// <summary>What Auto changed on this map since the game was loaded, newest first.</summary>
        public IReadOnlyList<PriorityChange> Changes => _changes.Entries;

        /// <summary>There has been an update since the game was loaded, so its time can be shown.</summary>
        public bool HasUpdateTime => _passSamples > 0;

        /// <summary>What needs attention, as of the last pass.</summary>
        public IReadOnlyList<ColonyAlert> Alerts => _alerts;

        /// <summary>Changes after every pass or alert refresh, so the Work tab knows when its cached text is old.</summary>
        public int DataVersion { get; private set; }

        /// <summary>No pass is keeping the alerts current: Auto is off, or the game has been paused since loading.</summary>
        public bool AlertsNeedRefresh => !schedulerEnabled || _passSamples == 0;

        /// <summary>Looks at the map for the alerts only. Priorities are not touched.</summary>
        public void RefreshAlerts()
        {
            ColonyMapScanner.ScanMap(map, _metrics, _modTasks);
            ColonyAlerts.Fill(_metrics, map.mapPawns.FreeColonistsSpawned.Count, _alerts);
            DataVersion++;
        }

        public RoleAssignmentTag GetRoleAssignmentTag(Pawn pawn, WorkTypeDef work) =>
            pawn == null ? RoleAssignmentTag.None : _solver.GetRoleAssignmentTag(pawn.thingIDNumber, work);

        public override void ExposeData()
        {
            base.ExposeData();

            // Nothing is saved per map any more. This only reads what v1.4.6 and older stored here,
            // for GameComponent_AutoWorkScheduler to move into the save.
            if (Scribe.mode == LoadSaveMode.Saving) return;
            if (_legacyState == null) _legacyState = new LegacyMapState();
            _legacyState.ExposeData();
        }

        internal LegacyMapState TakeLegacyState()
        {
            LegacyMapState legacy = _legacyState;
            _legacyState = null;
            return legacy;
        }

        public bool HasOriginalPriorities => State.HasOriginalPriorities;
        public void RestoreOriginalPriorities() => State.RestoreOriginalPriorities();

        public int PinnedCount => Pins.PinnedCount;
        public int LearnedCount => Pins.LearnedCount;
        public bool IsPawnExcluded(Pawn pawn) => pawn != null && State.ExcludedPawnIds.Contains(pawn.thingIDNumber);

        public void TogglePawnExcluded(Pawn pawn)
        {
            if (pawn == null) return;
            if (!State.ExcludedPawnIds.Add(pawn.thingIDNumber))
                State.ExcludedPawnIds.Remove(pawn.thingIDNumber);
            State.InvalidateScores();
        }

        public bool IsPinned(Pawn pawn, WorkTypeDef work) => Pins.IsPinned(pawn, work);
        public void TogglePinned(Pawn pawn, WorkTypeDef work) => Pins.SetPinned(pawn, work, !Pins.IsPinned(pawn, work));
        public void SetPinned(Pawn pawn, WorkTypeDef work, bool pinned) => Pins.SetPinned(pawn, work, pinned);
        public float GetLearnedJobMultiplier(WorkTypeDef work) => Pins.GetLearnedJobMultiplier(work);
        public float GetLearnedPawnAffinity(Pawn pawn, WorkTypeDef work) => Pins.GetLearnedPawnAffinity(pawn, work);

        internal IEnumerable<WorkCellKey> PinnedCells => Pins.PinnedKeys;
        internal void Unpin(WorkCellKey cell) => Pins.Unpin(cell);

        public void ClearAllPins()
        {
            Pins.ClearAllPins();
            State.InvalidateScores();
        }

        public void ClearLearnedJobWeight(WorkTypeDef work)
        {
            Pins.ClearLearnedJobWeight(work);
            State.InvalidateScores();
        }

        public void ResetLearnedWeights()
        {
            Pins.ResetLearnedWeights();
            State.InvalidateScores();
        }

        public override void MapComponentTick()
        {
            if (schedulerEnabled && map != null && Find.TickManager != null)
            {
                int __now = Find.TickManager.TicksGame;
                if (_prevDraftedCount >= 2 || (__now & 15) == 0)
                {
                    int __drafted = 0;
                    var __free = map.mapPawns?.FreeColonistsSpawned;
                    if (__free != null)
                    {
                        for (int __d = 0; __d < __free.Count; __d++)
                        {
                            var __p = __free[__d];
                            if (__p != null && __p.Drafted) __drafted++;
                        }
                    }
                    if (_prevDraftedCount - __drafted >= 2)
                        _undraftDeferUntilTick = __now + UndraftSettleTicks;
                    _prevDraftedCount = __drafted;
                }
                if (__now < _undraftDeferUntilTick) return;
            }
            if (!schedulerEnabled) return;

            int ticks = Find.TickManager.TicksGame;
            if (ticks < _nextStandardRunTick && ticks < _nextEmergencyPollTick)
                return;

            AutoWorkSchedulerSettings s = AutoWorkSchedulerMod.Settings;
            int baseStd = Math.Max(60, s.recalcIntervalTicks);
            int stdInterval = AvgPassMs > 2.5 ? (int)(baseStd * Math.Min(2.0, AvgPassMs / 2.0)) : baseStd;
            int emgInterval = Math.Max(30, s.emergencyPollTicks);

            if (ticks >= _nextStandardRunTick)
            {
                _nextStandardRunTick = ticks + stdInterval;
                _nextEmergencyPollTick = ticks + emgInterval;
                RunSchedulePass(ignoreHysteresis: false);
                return;
            }

            _nextEmergencyPollTick = ticks + emgInterval;
            bool inEmergency = ColonyMapScanner.HasImmediateEmergency(map);
            bool newlyTriggered = inEmergency && (!_wasInEmergency || (ticks - _lastEmergencyRunTick) >= EmergencyCooldownTicks);
            _wasInEmergency = inEmergency;

            if (newlyTriggered)
            {
                _lastEmergencyRunTick = ticks;
                _nextStandardRunTick = ticks + stdInterval;
                RunSchedulePass(ignoreHysteresis: false);
            }
        }

        public void RunSchedulePass(bool ignoreHysteresis = false, bool captureSnapshot = false) =>
            RunPass(ignoreHysteresis, captureSnapshot, apply: true);

        /// <summary>Records what the scheduler would do, for the score inspector, without changing anything.</summary>
        public void PreviewSchedule() => RunPass(ignoreHysteresis: false, captureSnapshot: true, apply: false);

        private void RunPass(bool ignoreHysteresis, bool captureSnapshot, bool apply)
        {
            _timer.Restart();

            AutoWorkSchedulerSettings s = AutoWorkSchedulerMod.Settings;
            bool learningOn = s.pinLearningEnabled;
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache = WorkProfileRegistry.GetAll();
            int nowTicks = Find.TickManager.TicksGame;

            if (_seenRevision != State.Revision || _hadMainWorkers != s.guaranteeRoleCoverage)
            {
                _seenRevision = State.Revision;
                _hadMainWorkers = s.guaranteeRoleCoverage;
                _lastScores.Clear();
            }

            if (ignoreHysteresis)
            {
                _lastScores.Clear();
                _lastActiveTicks.Clear();
                _prevCrunchDemoted.Clear();
                _lastLoweredTicks.Clear();
            }

            CollectEligibleColonists();
            if (_colonists.Count == 0) { _timer.Stop(); return; }
            UpdateAway(nowTicks);

            if (apply)
            {
                State.EnableManualPriorities();
                for (int i = 0; i < _colonists.Count; i++)
                    if (!IsPawnExcluded(_colonists[i])) State.RememberOriginalPriorities(_colonists[i]);
            }

            if (learningOn)
                Pins.CollectActiveHighPins(_colonistById, _activeHighPinsByWork);
            else
                _activeHighPinsByWork.Clear();

            ColonyMapScanner.ScanMap(map, _metrics, _modTasks);
            ColonyAlerts.Fill(_metrics, _colonists.Count, _alerts);
            bool anyCookWillDo = ColonyAlerts.AnyCookWillDo(_metrics, _colonists.Count, _anyCookWillDo);
            if (apply) _anyCookWillDo = anyCookWillDo;

            bool inspectorOpen = Prefs.DevMode && Find.WindowStack != null && Find.WindowStack.IsOpen<Dialog_WorkScoreInspector>();
            WorkScoreSnapshot snapshot = (captureSnapshot || inspectorOpen)
                ? new WorkScoreSnapshot { Tick = nowTicks, Colonists = new List<Pawn>(_colonists) }
                : null;

            List<WorkTypeDef> workTypes = DefDatabase<WorkTypeDef>.AllDefsListForReading;
            EvaluateColonyNeeds(s, learningOn, profileCache, workTypes, snapshot);

            _skills.Fill(_colonists, workTypes);
            PawnFitnessScorer.FillColonyBestSkills(_colonists, workTypes, profileCache, _skills, _colonyBest);
            PawnFitnessScorer.FillPawnPersonalBestSkills(_colonists, workTypes, profileCache, _skills, _personalBest);
            _opportunityCosts.Clear();
            _metrics.HasResearchBench = _metrics.HasResearchProject && _colonists.Count < ColonyNeedFormulas.SmallColony && ColonyMapScanner.HasUsableResearchBench(map);
            for (int i = 0; i < _colonists.Count; i++)
            {
                Pawn c = _colonists[i];
                _opportunityCosts[c] = PawnFitnessScorer.ComputeSpecialistValue(c, i, _skills, workTypes, profileCache, _colonyBest, _activeNeeds, _metrics, _colonists.Count, s, Pins);
            }

            ScoreAllColonists(s, learningOn, profileCache, workTypes, nowTicks, anyCookWillDo);

            bool callEveryDoctor = true;
            if (s.guaranteeRoleCoverage)
            {
                int eligible = CollectActivePins();
                _handSetJobs.Sort(CompareColumns);
                _solver.SolveTwoPass(eligible, _activePins, _workCandidates, _activeNeeds, profileCache, _metrics, rememberOwners: apply, _handSetJobs);
                callEveryDoctor = WorkRoleSolver.DoctorsWanted(_metrics) >= eligible && !_solver.OneDoctorWillDo(_metrics);
            }
            else
                _solver.SolveLegacyMinCoverage(_workCandidates, _activeNeeds, profileCache);

            _solver.ApplyDeferredSpecialtyLocks(profileCache);
            if (apply) ForgetEndedInspirations();

            ApplyPriorities(s, ignoreHysteresis, nowTicks, callEveryDoctor, snapshot, apply);
            if (apply) _changes.EndPass(nowTicks, _nameOf, _amountOf);

            if (snapshot != null) LastSnapshot = snapshot;

            _timer.Stop();
            LastPassMs = _timer.Elapsed.TotalMilliseconds;
            _passSamples++;
            DataVersion++;
            // The first pass also loads code and takes several times as long, so the second one replaces it.
            AvgPassMs = _passSamples <= 2 ? LastPassMs : (AvgPassMs * 0.85) + (LastPassMs * 0.15);

            if (_passSamples % PruneIntervalPasses == 0)
                PruneStalePawnEntries();
        }

        private void CollectEligibleColonists()
        {
            _colonists.Clear();
            _colonistById.Clear();
            List<Pawn> freeSpawned = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < freeSpawned.Count; i++)
            {
                Pawn p = freeSpawned[i];
                if (CanWork(p) && !p.Dead)
                {
                    _colonists.Add(p);
                    _colonistById[p.thingIDNumber] = p;
                }
            }
        }

        /// <summary>Notes who cannot work and since when.</summary>
        private void UpdateAway(int nowTicks)
        {
            int longestGap = Math.Max(5000, 3 * AutoWorkSchedulerMod.Settings.recalcIntervalTicks);
            bool lostTrack = _awayLookTick < 0 || nowTicks - _awayLookTick > longestGap;
            _awayLookTick = nowTicks;
            if (lostTrack) _awaySince.Clear();

            for (int i = 0; i < _colonists.Count; i++)
            {
                Pawn pawn = _colonists[i];
                int id = pawn.thingIDNumber;
                NoteSickbed(pawn);
                if (IsAvailable(pawn)) _awaySince.Remove(id);
                // Nobody saw when these colonists fell ill, so do not count on them.
                else if (lostTrack && (pawn.Downed || _keptInBed.Contains(id))) _awaySince[id] = nowTicks - LongAwayTicks;
                else _awaySince.TryAdd(id, nowTicks);
            }
        }

        /// <summary>A patient who gets up to eat still counts as away, until they are well or work again.</summary>
        private void NoteSickbed(Pawn pawn)
        {
            if (!HealthAIUtility.ShouldSeekMedicalRest(pawn)) _keptInBed.Remove(pawn.thingIDNumber);
            else if (pawn.InBed()) _keptInBed.Add(pawn.thingIDNumber);
            // Treating themselves is not work.
            else if (!GoesBackToBed(pawn) || (pawn.CurJob?.workGiverDef != null && pawn.CurJob.targetA.Thing != pawn)) _keptInBed.Remove(pawn.thingIDNumber);
        }

        // As in the game: Bed rest is for healing, and Patient only for those who need a doctor now.
        private static bool GoesBackToBed(Pawn pawn) =>
            IsAssigned(pawn, BedRestWork) || (IsAssigned(pawn, PatientWork) && HealthAIUtility.ShouldSeekMedicalRestUrgent(pawn));

        private static bool IsAssigned(Pawn pawn, WorkTypeDef work) => work != null && pawn.workSettings.GetPriority(work) > 0;

        private bool IsAvailable(Pawn pawn) =>
            pawn.Awake() && !pawn.Drafted && !pawn.Downed && !pawn.InMentalState
            // The game still counts a rebelling slave as one of ours.
            && !(pawn.IsSlave && SlaveRebellionUtility.IsRebelling(pawn))
            // The game gives no work during labor and while exhausted after birth.
            && !_keptInBed.Contains(pawn.thingIDNumber) && !pawn.health.hediffSet.InLabor() && !IsPackingCaravan(pawn);

        // Everyone works as usual while the caravan is paused.
        private static bool IsPackingCaravan(Pawn pawn) =>
            pawn.IsFormingCaravan() && pawn.mindState.duty?.def != DutyDefOf.PrepareCaravan_Pause;

        private bool IsBackSoon(Pawn pawn, int nowTicks) =>
            _awaySince.TryGetValue(pawn.thingIDNumber, out int since) && nowTicks - since < LongAwayTicks && !IsPackingCaravan(pawn);

        /// <summary>Everyone gets the number they had before an inspiration, although their scores have not changed.</summary>
        private void ForgetEndedInspirations()
        {
            foreach (KeyValuePair<WorkTypeDef, int> was in _wasInspired)
            {
                if (_solver.Inspired.TryGetValue(was.Key, out WorkCandidate now) && now.PawnId == was.Value) continue;
                for (int i = 0; i < _colonists.Count; i++) _lastScores.Remove(new WorkCellKey(_colonists[i].thingIDNumber, was.Key));
            }
            _wasInspired.Clear();
            foreach (KeyValuePair<WorkTypeDef, WorkCandidate> now in _solver.Inspired) _wasInspired[now.Key] = now.Value.PawnId;
        }

        /// <summary>Fills _activePins and returns how many colonists the scheduler may assign.</summary>
        private int CollectActivePins()
        {
            _activePins.Clear();
            foreach (WorkCellKey key in Pins.PinnedKeys)
            {
                if (key.Work == null || !_colonistById.TryGetValue(key.PawnId, out Pawn pawn) || IsPawnExcluded(pawn)) continue;
                int priority = pawn.workSettings.GetPriority(key.Work);
                if (priority > 0) _activePins[key] = priority;
            }

            int eligible = 0;
            for (int i = 0; i < _colonists.Count; i++)
                if (!IsPawnExcluded(_colonists[i])) eligible++;
            return eligible;
        }

        private Reason? AmountWaiting(WorkTypeDef work)
        {
            WorkProfileRegistry.GetAll().TryGetValue(work, out WorkScheduleProfileDef profile);
            _activeNeeds.TryGetValue(work, out float need);
            _amountScratch.Clear();
            WorkAmounts.Describe(_metrics, work, profile?.sensor ?? NeedSensorKind.Generic, _colonists.Count, need, _amountScratch);
            return _amountScratch.Count > 0 ? _amountScratch[0] : (Reason?)null;
        }

        // --- Weak spots ---

        /// <summary>Jobs that depend on one colonist, or that nobody does well. Only looked up while the window is open.</summary>
        internal void FindWeakSpots(List<JobStaffing> jobs)
        {
            jobs.Clear();
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (!IsManaged(work) || !work.visible) continue;
                profiles.TryGetValue(work, out WorkScheduleProfileDef profile);
                // Nobody depends on practice.
                if (profile?.sensor == NeedSensorKind.SpareTime) continue;
                float need = ColonyNeedFormulas.EvaluateNeed(_metrics, work, profile?.sensor ?? NeedSensorKind.Generic, colonists.Count);
                JobStaffing job = GetStaffing(work, profile, colonists, need >= 0.15f);
                job.Mechs = ColonyMapScanner.CountMechsFor(map, work);
                jobs.Add(job);
            }
            WeakSpots.KeepAndSort(jobs);
        }

        private static JobStaffing GetStaffing(WorkTypeDef work, WorkScheduleProfileDef profile, List<Pawn> colonists, bool workIsWaiting)
        {
            var job = new JobStaffing { Work = work, WorkIsWaiting = workIsWaiting };
            Pawn best = null;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (!CanEverDo(pawn, work)) continue;
                job.Capable++;
                float? known = SkillFor(pawn, work, profile);
                if (known.HasValue && job.SkillName == null) job.SkillName = SkillNameFor(work, profile);

                float skill = known ?? 0f;
                if (best == null || skill > job.BestSkill)
                {
                    job.SecondName = job.BestName;
                    job.SecondSkill = job.BestSkill;
                    best = pawn;
                    job.BestName = pawn.LabelShortCap;
                    job.BestSkill = skill;
                }
                else if (job.SecondName == null || skill > job.SecondSkill)
                {
                    job.SecondName = pawn.LabelShortCap;
                    job.SecondSkill = skill;
                }
            }
            if (job.SkillName == null) return job;

            Passion strongest = Passion.None;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (pawn == best || pawn.skills == null || !CanEverDo(pawn, work)) continue;
                Passion passion = profile != null && profile.preferMedicalSkill
                    ? pawn.skills.GetSkill(SkillDefOf.Medicine)?.passion ?? Passion.None
                    : pawn.skills.MaxPassionOfRelevantSkillsFor(work);
                float skill = SkillFor(pawn, work, profile) ?? 0f;
                if (passion == Passion.None || passion < strongest || (passion == strongest && skill <= job.LearnerSkill)) continue;
                strongest = passion;
                job.Learner = pawn.LabelShortCap;
                job.LearnerSkill = skill;
            }
            return job;
        }

        // Babies have work settings too, and jobs from other mods are not closed to them.
        private static bool CanWork(Pawn pawn) =>
            pawn.workSettings != null && pawn.workSettings.EverWork && !pawn.DevelopmentalStage.Baby();

        internal static bool CanEverDo(Pawn pawn, WorkTypeDef work) =>
            CanWork(pawn) && !pawn.WorkTypeIsDisabled(work);

        // --- Explaining a priority ---

        /// <summary>The mark in the corner of a priority box.</summary>
        internal RoleAssignmentTag GetMark(Pawn pawn, WorkTypeDef work)
        {
            if (Pins.IsPinned(pawn, work)) return RoleAssignmentTag.Pinned;
            // The last pass says nothing about boxes the player looks after.
            if (!schedulerEnabled || IsPawnExcluded(pawn) || pawn.workSettings.GetPriority(work) <= 0) return RoleAssignmentTag.None;
            RoleAssignmentTag tag = GetRoleAssignmentTag(pawn, work);
            return tag == RoleAssignmentTag.Pinned ? RoleAssignmentTag.None : tag;
        }

        internal void Explain(Pawn pawn, WorkTypeDef work, List<Reason> aboutColonist, List<Reason> aboutJob)
        {
            WorkProfileRegistry.GetAll().TryGetValue(work, out WorkScheduleProfileDef profile);
            NeedSensorKind sensor = profile?.sensor ?? NeedSensorKind.Generic;
            int colonists = map.mapPawns.FreeColonistsSpawned.Count;

            PriorityFacts facts = GetFacts(pawn, work, profile);
            // A pass stores the need it used. With Auto off there is none, but the scan is current.
            if (!facts.ChosenByAuto) facts.Need = ColonyNeedFormulas.EvaluateNeed(_metrics, work, sensor, colonists);
            PriorityExplainer.ExplainColonist(facts, aboutColonist);
            PriorityExplainer.ExplainJob(facts, _metrics, work, sensor, colonists, aboutJob);
        }

        private PriorityFacts GetFacts(Pawn pawn, WorkTypeDef work, WorkScheduleProfileDef profile)
        {
            AutoWorkSchedulerSettings s = AutoWorkSchedulerMod.Settings;
            var facts = new PriorityFacts
            {
                AutoOn = schedulerEnabled,
                ColonistIsManual = IsPawnExcluded(pawn),
                Pinned = Pins.IsPinned(pawn, work),
                JobIsManaged = IsManaged(work),
                RestJob = IsRest(work),
                Priority = pawn.workSettings.GetPriority(work),
                Role = GetRoleAssignmentTag(pawn, work),
                Worker = WorkerName(work),
                Inspiration = _solver.Inspired.TryGetValue(work, out WorkCandidate inspired) && inspired.PawnId == pawn.thingIDNumber
                    ? pawn.InspirationDef?.LabelCap.ToString()
                    : null,
                WaitsForSkill = _solver.IsLeftToSkilled(new WorkCellKey(pawn.thingIDNumber, work)),
                LeftToInspired = _solver.IsLeftToInspired(new WorkCellKey(pawn.thingIDNumber, work)),
                Learned = 1f,
                Importance = s.GetEffectiveWeight(work, profile),
                NormalImportance = profile?.baseWeight ?? 1f
            };

            _metrics.OwnTasks.TryGetValue(new WorkCellKey(pawn.thingIDNumber, work), out facts.OwnTask);
            AddSkillFacts(pawn, work, profile, ref facts);
            facts.CannotStart = _metrics.LevelRange(work, out facts.NeededFrom, out facts.NeededTo) && !ColonyMapScanner.CanStart(pawn, work, _metrics);
            if (schedulerEnabled) facts.OtherMainWorkers = OtherMainWorkers(pawn, work);
            AddListFacts(pawn, work, ref facts);

            int index = _colonists.IndexOf(pawn);
            if (index < 0 || index >= _pawnScoreLists.Count) return facts;
            List<ScoredWorkItem> scored = _pawnScoreLists[index];
            int own = scored.FindIndex(item => item.Work == work);
            if (own < 0) return facts;

            facts.Scored = true;
            // The colony's need. A child's own list raises it to steer them to chores.
            facts.Need = _activeNeeds.TryGetValue(work, out float need) ? need : scored[own].Need;
            facts.ChildJob = scored[own].IsChildMenial || scored[own].IsChildApprentice;
            facts.Learned = scored[own].LearnedMult;

            bool demoted = _solver.IsCrunchDemoted(pawn.thingIDNumber, work, profile);
            facts.UrgentJobIsOver = !demoted && _prevCrunchDemoted.Contains(new WorkCellKey(pawn.thingIDNumber, work));
            bool dampened = scored[own].IsSpecialistDampened;
            float mostUrgent = 0f;
            float bestScore = 0f;
            for (int i = 0; i < scored.Count; i++)
            {
                ScoredWorkItem item = scored[i];
                if (i == own) continue;
                _activeNeeds.TryGetValue(item.Work, out float itemNeed);
                if (demoted && itemNeed >= 1.05f && itemNeed > mostUrgent
                    && pawn.workSettings.GetPriority(item.Work) == 1
                    && !_solver.IsCrunchDemoted(pawn.thingIDNumber, item.Work, item.Profile))
                {
                    mostUrgent = itemNeed;
                    facts.UrgentJob = JobName(item.Work);
                }
                if (dampened && item.IsTopSkill && item.Score > bestScore && ColonyMapScanner.CanTake(pawn, item.Work, _metrics) && !Pins.IsPinnedOff(pawn, item.Work))
                {
                    bestScore = item.Score;
                    facts.ProtectedJob = JobName(item.Work);
                }
            }
            return facts;
        }

        /// <summary>
        /// At 1 with ordinary work. Often it is the job that was urgent until now. It would come before the jobs still at 2 all the time.
        /// </summary>
        private bool HasOtherMainJob(Pawn pawn, List<ScoredWorkItem> scored)
        {
            for (int i = 0; i < scored.Count; i++)
            {
                ScoredWorkItem item = scored[i];
                if (_solver.IsOrdinaryMainJob(new WorkCellKey(pawn.thingIDNumber, item.Work), item.Profile) && pawn.workSettings.GetPriority(item.Work) == 1) return true;
            }
            return false;
        }

        private void AddSkillFacts(Pawn pawn, WorkTypeDef work, WorkScheduleProfileDef profile, ref PriorityFacts facts)
        {
            float? own = SkillFor(pawn, work, profile);
            if (!own.HasValue) return;

            facts.SkillName = SkillNameFor(work, profile);
            facts.Skill = own.Value;
            facts.SkillRank = 1;
            facts.SkilledCount = 1;

            Pawn best = null;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            // Nobody else can ever do these.
            bool isPersonal = facts.OwnTask is "AWS_WhyOwnTree" or "AWS_WhyOwnTend";
            float bestSight = BestSight(colonists);
            facts.LostSight = LostSight(pawn, work, profile, bestSight);
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn other = colonists[i];
                if (other == pawn || !CanWork(other) || other.WorkTypeIsDisabled(work)) continue;
                float? skill = SkillFor(other, work, profile);
                if (!skill.HasValue) continue;
                facts.SkilledCount++;
                if (skill.Value > own.Value + 0.01f) facts.SkillRank++;
                // With a bill for slaves only, for example, a better free colonist cannot take it over.
                if (facts.OwnTask != null && (isPersonal || !ColonyMapScanner.CanTake(other, work, _metrics))) continue;
                if (best == null || skill.Value > facts.BestSkill)
                {
                    best = other;
                    facts.BestSkill = skill.Value;
                }
            }
            if (best == null || facts.BestSkill <= own.Value + 0.01f) return;

            facts.BestName = best.LabelShortCap;
            if (!schedulerEnabled) return;
            if (IsPawnExcluded(best) && !IsHandSetMain(best, work)) facts.BestState = BestColonistState.SetByPlayer;
            else if (!IsAvailable(best)) facts.BestState = BestColonistState.Away;
            else if ((facts.BestLostSight = LostSight(best, work, profile, bestSight)).HasValue) facts.BestState = BestColonistState.PoorSight;
            else if (facts.Inspiration == null && GetRoleAssignmentTag(best, work) == RoleAssignmentTag.None)
            {
                WorkTypeDef mainJob = MainJobOf(best);
                if (mainJob == null) return;
                facts.BestState = BestColonistState.MainElsewhere;
                facts.BestJob = WorkerName(mainJob);
            }
        }

        /// <summary>The best sight among those the scheduler may assign.</summary>
        private float BestSight(List<Pawn> colonists)
        {
            float best = 0f;
            for (int i = 0; i < colonists.Count; i++)
                if (CanWork(colonists[i]) && !IsPawnExcluded(colonists[i])) best = Math.Max(best, PawnFitnessScorer.SightOf(colonists[i]));
            return best;
        }

        /// <summary>The sight in percent, as in the Health tab, when it makes a colonist clearly worse at a job.</summary>
        private static int? LostSight(Pawn pawn, WorkTypeDef work, WorkScheduleProfileDef profile, float bestSight) =>
            PawnFitnessScorer.SightWeight(work, profile) > 0f && PawnFitnessScorer.RelativeSight(pawn, bestSight) < 0.9f
                ? (int)Math.Round(PawnFitnessScorer.SightOf(pawn) * 100f)
                : null;

        /// <summary>The player set this colonist's priorities, and they count as a main worker of this job.</summary>
        private bool IsHandSetMain(Pawn pawn, WorkTypeDef work) =>
            IsPawnExcluded(pawn) && GetRoleAssignmentTag(pawn, work) == RoleAssignmentTag.Pinned && pawn.workSettings.GetPriority(work) == 1;

        /// <summary>The job with the highest need that this colonist is the main worker of.</summary>
        private WorkTypeDef MainJobOf(Pawn pawn)
        {
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
            WorkTypeDef main = null;
            float highest = 0f;
            foreach (KeyValuePair<WorkTypeDef, float> need in _activeNeeds)
            {
                if (need.Value <= highest || GetRoleAssignmentTag(pawn, need.Key) != RoleAssignmentTag.CoverageOwner) continue;
                if (profiles.TryGetValue(need.Key, out WorkScheduleProfileDef profile) && profile.isReactiveJob) continue;
                highest = need.Value;
                main = need.Key;
            }
            return main;
        }

        private string OtherMainWorkers(Pawn pawn, WorkTypeDef work)
        {
            const int shown = 2;
            string names = null;
            int count = 0;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn other = colonists[i];
                if (other == pawn || !CanWork(other)) continue;
                RoleAssignmentTag mark = GetMark(other, work);
                bool isMain = mark == RoleAssignmentTag.CoverageOwner
                    || (mark == RoleAssignmentTag.Pinned && other.workSettings.GetPriority(work) == 1)
                    || IsHandSetMain(other, work);
                if (!isMain) continue;
                if (count++ < shown) names = names == null ? other.LabelShortCap : names + ", " + other.LabelShortCap;
            }
            return count > shown ? names + " +" + (count - shown) : names;
        }

        /// <summary>The jobs this colonist does before this one, or that their list is full.</summary>
        private void AddListFacts(Pawn pawn, WorkTypeDef work, ref PriorityFacts facts)
        {
            const int shown = 2;
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
            bool IsReactive(WorkTypeDef w) => profiles.TryGetValue(w, out WorkScheduleProfileDef p) && p.isReactiveJob;
            bool IsNormal(WorkTypeDef w) => !IsReactive(w) && !(profiles.TryGetValue(w, out WorkScheduleProfileDef p) && p.sensor == NeedSensorKind.SpareTime);

            var earlier = new List<WorkTypeDef>();
            int normalJobs = 0;
            foreach (WorkTypeDef other in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (other == work || !IsManaged(other) || pawn.WorkTypeIsDisabled(other)) continue;
                int priority = pawn.workSettings.GetPriority(other);
                if (priority <= 0) continue;
                if (IsNormal(other)) normalJobs++;
                if (priority < facts.Priority) earlier.Add(other);
            }
            if (facts.Priority <= 0 && IsNormal(work) && normalJobs >= MaxNonReactiveActiveCols) facts.FullListOf = normalJobs;
            if (earlier.Count == 0) return;

            // Emergency jobs come last, because almost everyone has them at 1.
            earlier.Sort((a, b) =>
            {
                int byKind = IsReactive(a).CompareTo(IsReactive(b));
                if (byKind != 0) return byKind;
                int byPriority = pawn.workSettings.GetPriority(a).CompareTo(pawn.workSettings.GetPriority(b));
                return byPriority != 0 ? byPriority : b.naturalPriority.CompareTo(a.naturalPriority);
            });
            facts.EarlierJobs = JobName(earlier[0]);
            for (int i = 1; i < earlier.Count && i < shown; i++) facts.EarlierJobs += ", " + JobName(earlier[i]);
            facts.EarlierMore = Math.Max(0, earlier.Count - shown);
        }

        private static string SkillNameFor(WorkTypeDef work, WorkScheduleProfileDef profile) =>
            profile != null && profile.preferMedicalSkill
                ? SkillDefOf.Medicine.skillLabel.CapitalizeFirst()
                : string.Join("/", work.relevantSkills.ConvertAll(skill => skill.skillLabel.CapitalizeFirst()));

        // The same skill that PawnFitnessScorer uses. Null for jobs that need none.
        private static float? SkillFor(Pawn pawn, WorkTypeDef work, WorkScheduleProfileDef profile)
        {
            if (pawn.skills == null) return null;
            if (profile != null && profile.preferMedicalSkill) return pawn.skills.GetSkill(SkillDefOf.Medicine)?.Level;
            if (work.relevantSkills.NullOrEmpty() || (profile != null && profile.isUnskilledCarrierRole)) return null;
            return pawn.skills.AverageOfRelevantSkillsFor(work);
        }

        private static float SkillToWaitFor(Pawn pawn, WorkTypeDef work, WorkScheduleProfileDef profile, bool anyCookWillDo, float averageSkill)
        {
            if (profile == null || !profile.waitsForSkill || (anyCookWillDo && profile.sensor == NeedSensorKind.Cooking) || pawn.skills == null) return -1f;
            if (profile.preferMedicalSkill) return pawn.skills.GetSkill(SkillDefOf.Medicine)?.Level ?? -1f;
            return work.relevantSkills.NullOrEmpty() || profile.isUnskilledCarrierRole ? -1f : averageSkill;
        }

        private static bool IsRest(WorkTypeDef work) => work.defName == "Patient" || work.defName == "PatientBedRest";

        private static bool IsManaged(WorkTypeDef work) =>
            !IsRest(work) && !WorkSplits.IsSwitchedOff(work, WorkProfileRegistry.GetProfile(work));

        /// <summary>Such as "cooking".</summary>
        internal static string JobName(WorkTypeDef work) => FirstText(work.gerundLabel, work.labelShort, work.defName);

        /// <summary>Such as "cook".</summary>
        private static string WorkerName(WorkTypeDef work) => FirstText(work.pawnLabel, work.labelShort, work.defName);

        private static string FirstText(string first, string second, string last)
        {
            string text = !string.IsNullOrEmpty(first) ? first : !string.IsNullOrEmpty(second) ? second : last;
            // German writes every noun with a capital letter.
            return LanguageDatabase.activeLanguage?.LegacyFolderName == "German" ? text.CapitalizeFirst() : text.UncapitalizeFirst();
        }

        private void EvaluateColonyNeeds(
            AutoWorkSchedulerSettings s,
            bool learningOn,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache,
            List<WorkTypeDef> workTypes,
            WorkScoreSnapshot snapshot)
        {
            _activeNeeds.Clear();
            for (int i = 0; i < workTypes.Count; i++)
            {
                WorkTypeDef w = workTypes[i];
                if (!IsManaged(w)) continue;

                profileCache.TryGetValue(w, out WorkScheduleProfileDef profile);
                NeedSensorKind sensor = profile?.sensor ?? NeedSensorKind.Generic;
                float need = ColonyNeedFormulas.EvaluateNeed(_metrics, w, sensor, _colonists.Count);
                if (profile != null && need < profile.minNeed) need = profile.minNeed;

                float learnedJob = Pins.GetLearnedJobMultiplier(w);
                _activeHighPinsByWork.TryGetValue(w, out int highPins);
                if (learningOn)
                {
                    if (highPins > 0 && need < 0.55f && sensor != NeedSensorKind.SpareTime) need = 0.55f;
                    else if (learnedJob >= 1.40f && need > 0.01f && need < 0.45f) need = 0.45f;
                }

                need = MechCoverage.LimitNeed(_metrics, w, sensor, need);
                _activeNeeds[w] = need;

                if (snapshot != null)
                {
                    snapshot.ColonyNeeds.Add(new WorkNeedEntry
                    {
                        WorkType = w,
                        ProfileName = profile?.defName ?? "Generic",
                        SensorName = sensor.ToString(),
                        BaseWeight = s.GetEffectiveWeight(w, profile),
                        LearnedJobMult = learnedJob * (learningOn ? (1f + Math.Min(0.45f, highPins * 0.15f)) : 1f),
                        Need = need,
                        IsReactive = profile != null && profile.isReactiveJob,
                        MinCoverage = profile?.minCoverage ?? 0
                    });
                }
            }
            snapshot?.ColonyNeeds.Sort(CompareWorkNeedDesc);
        }

        private void ScoreAllColonists(
            AutoWorkSchedulerSettings s,
            bool learningOn,
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profileCache,
            List<WorkTypeDef> workTypes,
            int nowTicks,
            bool anyCookWillDo)
        {
            while (_pawnScoreLists.Count < _colonists.Count)
                _pawnScoreLists.Add(new List<ScoredWorkItem>(workTypes.Count));

            foreach (var kvp in _workCandidates)
            {
                kvp.Value.Clear();
                _candidatePool.Add(kvp.Value);
            }
            _workCandidates.Clear();
            _handSetJobs.Clear();
            _solver.ResetPass();
            float bestSight = BestSight(_colonists);
            bool anyAffinity = learningOn && Pins.HasAffinities;
            if (_jobFacts.Length < workTypes.Count) _jobFacts = new JobFacts[workTypes.Count];
            for (int w = 0; w < workTypes.Count; w++)
            {
                WorkTypeDef work = workTypes[w];
                var job = new JobFacts { Active = _activeNeeds.TryGetValue(work, out float need) };
                if (job.Active)
                {
                    profileCache.TryGetValue(work, out job.Profile);
                    job.Need = need;
                    job.BaseWeight = s.GetEffectiveWeight(work, job.Profile);
                    job.ColonyBest = _colonyBest[work];
                    job.Menial = WorkProfileRegistry.IsMenialChildWork(work);
                    job.Apprentice = WorkProfileRegistry.IsChildApprenticeWork(work);
                    _activeHighPinsByWork.TryGetValue(work, out int highPins);
                    job.LearnedJob = Pins.GetLearnedJobMultiplier(work);
                    job.PinBoost = 1f + Math.Min(0.45f, highPins * 0.15f);
                }
                _jobFacts[w] = job;
            }

            for (int p = 0; p < _colonists.Count; p++)
            {
                Pawn pawn = _colonists[p];
                bool excluded = IsPawnExcluded(pawn);
                bool isChild = PawnFitnessScorer.IsGrowingChild(pawn);
                // UpdateAway has just asked everyone.
                bool available = !_awaySince.ContainsKey(pawn.thingIDNumber);
                bool backSoon = !available && IsBackSoon(pawn, nowTicks);
                WorkTypeDef inspiredWork = s.guaranteeRoleCoverage && !excluded && (available || backSoon)
                    ? InspirationWork.WorkFor(pawn, map, _colonyBest)
                    : null;
                float moving = pawn.health?.capacities?.GetLevel(PawnCapacityDefOf.Moving) ?? 1f;
                float manip = pawn.health?.capacities?.GetLevel(PawnCapacityDefOf.Manipulation) ?? 1f;
                float sight = PawnFitnessScorer.RelativeSight(pawn, bestSight);
                float pawnPersonalBest = _personalBest[pawn];
                float pawnOppCost = _opportunityCosts[pawn];
                float moodPct = pawn.needs?.mood?.CurLevelPercentage ?? 1f;
                float breakThresh = pawn.mindState?.mentalBreaker?.BreakThresholdMinor ?? 0.35f;
                bool nearBreak = moodPct <= (breakThresh + 0.12f);

                List<ScoredWorkItem> list = _pawnScoreLists[p];
                list.Clear();

                WorkTypeDef bestSpecialtyWork = null;
                float bestSpecialtyScore = 0f;

                for (int w = 0; w < workTypes.Count; w++)
                {
                    ref JobFacts job = ref _jobFacts[w];
                    if (!job.Active) continue;
                    WorkTypeDef work = workTypes[w];
                    if (_skills.Disabled(p, w)) continue;
                    float averageSkill = _skills.Average(p, w);
                    Passion maxPassion = _skills.PassionFor(p, w);

                    WorkScheduleProfileDef profile = job.Profile;
                    float baseWeight = job.BaseWeight;
                    float need = job.Need;

                    if (isChild)
                    {
                        if (job.Menial)
                            need = Math.Max(need, 0.85f);
                        else if (job.Apprentice)
                            need = Math.Max(need, 0.55f);
                    }

                    float fitness = PawnFitnessScorer.ScorePawnForWork(
                        pawn, work, profile, job.ColonyBest, pawnPersonalBest, pawnOppCost, moving, manip, sight,
                        averageSkill, maxPassion, s.specialistProtection,
                        out bool isChildMenial, out bool isChildApprentice, out bool isTopSkill, out bool isDampened);

                    float learnedMult = 1.0f;
                    if (learningOn)
                        learnedMult = job.LearnedJob * (anyAffinity ? Pins.GetLearnedPawnAffinity(pawn, work) : 1f) * job.PinBoost;

                    float moodMult = 1.0f;
                    if (nearBreak && (profile == null || !profile.alwaysAssignOnEmergency) && pawn.skills != null)
                    {
                        if (maxPassion == Passion.Major) moodMult = 1.30f;
                        else if (maxPassion == Passion.Minor) moodMult = 1.15f;
                        else moodMult = 0.80f;
                    }

                    float finalScore = baseWeight * learnedMult * need * fitness * moodMult;
                    list.Add(new ScoredWorkItem(work, profile, baseWeight, learnedMult, need, fitness, finalScore, isChildMenial, isChildApprentice, isTopSkill, isDampened));

                    bool canTakeIt = ColonyMapScanner.CanTake(pawn, work, _metrics, averageSkill);
                    bool pinnedOff = Pins.IsPinnedOff(pawn, work);
                    if (!excluded && canTakeIt && !pinnedOff && !isChild && isTopSkill && need >= 0.15f && (profile == null || !profile.isReactiveJob))
                    {
                        if (averageSkill >= 8f && finalScore > bestSpecialtyScore)
                        {
                            bestSpecialtyScore = finalScore;
                            bestSpecialtyWork = work;
                        }
                    }

                    // Someone else has to be the main worker of a job they are pinned off.
                    if (!excluded && !pinnedOff && !(isChild && isChildApprentice) && canTakeIt)
                    {
                        List<WorkCandidate> cand = job.Candidates;
                        if (cand == null)
                        {
                            int poolLast = _candidatePool.Count - 1;
                            if (poolLast >= 0)
                            {
                                cand = _candidatePool[poolLast];
                                _candidatePool.RemoveAt(poolLast);
                            }
                            else
                            {
                                cand = new List<WorkCandidate>(_colonists.Count);
                            }
                            _workCandidates[work] = cand;
                            job.Candidates = cand;
                        }
                        float skill = SkillToWaitFor(pawn, work, profile, anyCookWillDo, averageSkill);
                        float waitsUpTo = skill < 0f ? float.MaxValue : _metrics.WaitsUpTo(work, (int)skill);
                        cand.Add(new WorkCandidate(pawn.thingIDNumber, available, fitness, finalScore, backSoon, skill, work == inspiredWork, waitsUpTo));
                    }
                    else if (excluded && work.visible && pawn.workSettings.GetPriority(work) == 1 && canTakeIt)
                        _handSetJobs.Add(new HandSetJob(pawn.thingIDNumber, work, available, backSoon, SkillToWaitFor(pawn, work, profile, anyCookWillDo, averageSkill)));
                }

                if (bestSpecialtyWork != null)
                    _solver.DeferSpecialtyLock(pawn.thingIDNumber, bestSpecialtyWork);
            }
        }

        private void ApplyPriorities(AutoWorkSchedulerSettings s, bool ignoreHysteresis, int nowTicks, bool callEveryDoctor, WorkScoreSnapshot snapshot, bool apply)
        {
            int maxPrio = Math.Max(4, Math.Min(9, s.maxPriority));
            float hyst = Math.Max(1.0f, s.hysteresisMargin);
            WorkTypeDef practice = _metrics.PracticeTargetCount > 0 ? ColonyMapScanner.PracticeWork : null;
            // Patients need these, so nobody drops the job. All their other last jobs come before it instead.
            WorkTypeDef care = !callEveryDoctor && WorkRoleSolver.HasPatients(_metrics) ? _solver.JobOfInspiredDoctor : null;
            _currCrunchDemoted.Clear();
            _currGaveWay.Clear();
            bool anyPins = Pins.PinnedCount > 0;
            bool anyInspired = _solver.Inspired.Count > 0;
            bool anyGaveWay = _prevGaveWay.Count > 0;
            bool anyWasDemoted = _prevCrunchDemoted.Count > 0;
            bool anyOwnTasks = _metrics.OwnTasks.Count > 0;

            for (int p = 0; p < _colonists.Count; p++)
            {
                Pawn pawn = _colonists[p];
                if (IsPawnExcluded(pawn)) continue;

                List<ScoredWorkItem> scored = _pawnScoreLists[p];
                scored.Sort(CompareScoredDesc);
                if (apply && !pawn.Drafted) PutRestFirst(pawn);

                List<PawnWorkScoreEntry> diagList = snapshot != null ? new List<PawnWorkScoreEntry>(scored.Count) : null;
                if (snapshot != null) snapshot.PawnEntries[pawn] = diagList;

                bool practises = practice != null && !pawn.WorkTypeIsDisabled(practice) && !Pins.IsPinned(pawn, practice);
                var careKey = new WorkCellKey(pawn.thingIDNumber, care);
                bool isSpareDoctor = care != null && !pawn.WorkTypeIsDisabled(care) && !Pins.IsPinned(careKey)
                    && _solver.IsLeftToInspired(careKey) && !_solver.IsForcedP1(careKey);
                int p1Count = 0;
                int nonReactiveActiveCols = 0;
                int p2Count = 0;

                for (int i = 0; i < scored.Count; i++)
                {
                    ScoredWorkItem item = scored[i];
                    var key = new WorkCellKey(pawn.thingIDNumber, item.Work);

                    bool isPinned = anyPins && Pins.IsPinned(key);
                    bool isReactive = item.Profile != null && item.Profile.isReactiveJob;
                    bool isForcedP1 = _solver.IsForcedP1(key);
                    bool isForcedP2 = !isForcedP1 && _solver.IsForcedP2(key);
                    bool isCrunchDemoted = !isForcedP1 && _solver.IsCrunchDemoted(pawn.thingIDNumber, item.Work, item.Profile);
                    bool exitingCrunchDemotion = !isCrunchDemoted && anyWasDemoted && _prevCrunchDemoted.Contains(key);
                    // The solver has called enough doctors for the patients. Fires and the like still call everyone.
                    bool enoughDoctors = !callEveryDoctor && item.Profile?.sensor == NeedSensorKind.MedicalEmergency;
                    bool emergencyForce = !enoughDoctors && item.Profile != null && item.Profile.alwaysAssignOnEmergency && item.Need >= 1.2f && item.Score > 0.15f;

                    float score = enoughDoctors && !isForcedP1 ? WorkRoleSolver.ScoreWhenNotCalled(item.Score, item.Need) : item.Score;

                    bool leftToInspired = anyInspired && !isForcedP1 && !emergencyForce && _solver.IsLeftToInspired(key);

                    int currentPrio = pawn.workSettings.GetPriority(item.Work);
                    bool gaveWay = anyGaveWay && _prevGaveWay.Contains(key);
                    bool assignApprenticeP2 = item.IsChildApprentice && !(isForcedP1 || emergencyForce) && item.LearnedMult > 0.50f && item.Score > 0.12f;
                    int targetPrio = assignApprenticeP2
                        ? 2
                        : ComputeTargetPriority(score, isForcedP1 || emergencyForce, isForcedP2, isReactive || item.IsChildMenial, item.IsSpecialistDampened, gaveWay ? maxPrio : currentPrio, maxPrio, ref p1Count, ref p2Count);

                    if (((isCrunchDemoted && !emergencyForce) || (enoughDoctors && !isForcedP1)) && targetPrio == 1)
                        targetPrio = 2;
                    bool staysLowered = !isPinned && currentPrio == 2 && targetPrio == 1 && !emergencyForce
                        && _lastLoweredTicks.TryGetValue(key, out int loweredTick) && _solver.StaysLowered(key, nowTicks - loweredTick)
                        && !HasOtherMainJob(pawn, scored);
                    if (staysLowered) targetPrio = 2;
                    if ((isCrunchDemoted && !emergencyForce) || staysLowered)
                        _currCrunchDemoted.Add(key);
                    if (apply && isCrunchDemoted && targetPrio == 2) _lastLoweredTicks[key] = nowTicks;
                    // Back at 1, so a later 2 has another reason.
                    else if (apply && currentPrio == 1 && !isCrunchDemoted) _lastLoweredTicks.Remove(key);

                    if (!isPinned && !isReactive && !isForcedP1 && !isForcedP2 && !emergencyForce && !assignApprenticeP2 && targetPrio >= 3)
                    {
                        if (item.Need <= 0.001f || nonReactiveActiveCols >= MaxNonReactiveActiveCols)
                            targetPrio = 0;
                    }
                    bool leftToSkilled = _solver.IsLeftToSkilled(key);
                    if (!isPinned && leftToSkilled) targetPrio = 0;
                    // Even at the last number they would often be faster than the inspired colonist. Whoever is at it may finish.
                    bool givesWay = !isPinned && leftToInspired && targetPrio > 0;
                    if (givesWay) targetPrio = item.Work == care || pawn.CurJob?.workGiverDef?.workType == item.Work ? maxPrio : 0;
                    if (anyOwnTasks && !isPinned && _metrics.NeedsJobForOwnTask(key))
                    {
                        // Treating a wound comes before other work.
                        int ownPrio = isReactive ? 1 : 3;
                        if (targetPrio == 0 || targetPrio > ownPrio) targetPrio = ownPrio;
                    }
                    if (!isPinned && !leftToSkilled && !givesWay && targetPrio == 0 && _modTasks.Found(pawn, item.Work, _metrics))
                        targetPrio = Math.Min(4, maxPrio);
                    bool isPractice = item.Profile?.sensor == NeedSensorKind.SpareTime;
                    if (!isPinned && isPractice) targetPrio = practises ? maxPrio : 0;
                    // The game goes from left to right within a number, and practice never ends.
                    bool isRightOfPractice = practises && !isPinned && item.Work.naturalPriority < practice.naturalPriority;
                    bool isRightOfCare = isSpareDoctor && !isPinned && !isPractice && item.Work.naturalPriority < care.naturalPriority;
                    if (isRightOfCare && !isRightOfPractice && targetPrio == maxPrio) givesWay = true;
                    if ((isRightOfPractice || isRightOfCare) && targetPrio == maxPrio) targetPrio--;
                    if (givesWay) _currGaveWay.Add(key);
                    // Also not as a side job.
                    if (!isPinned && !ColonyMapScanner.CanDoWaitingWork(pawn, item.Work, _metrics)) targetPrio = 0;
                    if (!isReactive && !isPractice && (isPinned ? currentPrio > 0 : targetPrio > 0 || givesWay))
                        nonReactiveActiveCols++;

                    if (apply && targetPrio > 0) _lastActiveTicks[key] = nowTicks;
                    if (apply && isForcedP1 && _solver.GetRoleAssignmentTag(key.PawnId, key.Work) == RoleAssignmentTag.CoverageOwner) _lastMainTicks[key] = nowTicks;
                    // Somebody else is the main worker now. The score does not tell.
                    bool standInIsDone = currentPrio == 1 && _lastMainTicks.TryGetValue(key, out int lastMainTick) && nowTicks - lastMainTick >= UnassignCooldownTicks
                        && _solver.StandInsMayStop(item.Work, item.Profile, _prevCrunchDemoted);
                    bool hystHeld = false;

                    if (apply && isPinned && currentPrio > maxPrio && !pawn.Drafted)
                    {
                        pawn.workSettings.SetPriority(item.Work, maxPrio);
                        currentPrio = maxPrio;
                    }
                    else if (!isPinned && !pawn.Drafted && currentPrio != targetPrio)
                    {
                        bool allowChange;
                        if (targetPrio == 0)
                        {
                            bool cooledDown = (!isReactive && item.Need <= 0.001f) || !_lastActiveTicks.TryGetValue(key, out int lastTick) || (nowTicks - lastTick) >= UnassignCooldownTicks;
                            // They would drop what they carry. The next automatic pass is soon enough.
                            bool isDelivering = schedulerEnabled && pawn.carryTracker?.CarriedThing != null && pawn.CurJob?.workGiverDef?.workType == item.Work;
                            allowChange = !isDelivering && (ignoreHysteresis || cooledDown || givesWay);
                        }
                        else
                        {
                            allowChange = ignoreHysteresis
                                          || currentPrio > maxPrio
                                          || emergencyForce
                                          || isForcedP1
                                          || isCrunchDemoted
                                          || exitingCrunchDemotion
                                          || currentPrio == 0
                                          // The need stays the same until the last patient is treated, so the score cannot tell.
                                          || (enoughDoctors && currentPrio == 1)
                                          || standInIsDone
                                          || (leftToInspired && currentPrio < targetPrio)
                                          || (gaveWay && !givesWay)
                                          || ((isRightOfPractice || isRightOfCare) && currentPrio == maxPrio)
                                          || !_lastScores.TryGetValue(key, out float prevScore)
                                          || score >= prevScore * hyst
                                          || score <= prevScore / hyst;
                        }

                        if (allowChange && apply)
                        {
                            pawn.workSettings.SetPriority(item.Work, targetPrio);
                            _changes.Add(pawn.thingIDNumber, item.Work, currentPrio, targetPrio);
                            // Once is enough. As a helper later on, their number should not follow every small change.
                            if (standInIsDone) _lastMainTicks.Remove(key);
                            if (!isCrunchDemoted)
                                _lastScores[key] = score;
                            currentPrio = targetPrio;
                        }
                        else if (!allowChange) hystHeld = true;
                    }

                    if (diagList != null)
                    {
                        diagList.Add(new PawnWorkScoreEntry
                        {
                            WorkType = item.Work,
                            ProfileName = item.Profile?.defName ?? "Generic",
                            SensorName = (item.Profile?.sensor ?? NeedSensorKind.Generic).ToString(),
                            BaseWeight = item.BaseWeight,
                            LearnedMult = item.LearnedMult,
                            Need = item.Need,
                            Fitness = item.Fitness,
                            FinalScore = item.Score,
                            TargetPriority = targetPrio,
                            ActualPriority = currentPrio,
                            IsPinned = isPinned,
                            IsReactive = isReactive,
                            IsForcedP1 = isForcedP1 || emergencyForce,
                            IsChildMenial = item.IsChildMenial,
                            IsChildApprentice = item.IsChildApprentice,
                            IsTopSkill = item.IsTopSkill,
                            HysteresisHeld = hystHeld
                        });
                    }
                }
            }

            if (!apply) return;
            _prevCrunchDemoted.Clear();
            foreach (WorkCellKey k in _currCrunchDemoted)
                _prevCrunchDemoted.Add(k);
            _prevGaveWay.Clear();
            foreach (WorkCellKey k in _currGaveWay)
                _prevGaveWay.Add(k);
        }

        /// <summary>A hurt or sick colonist goes to bed before working. Without this, jobs at 1 come before a Patient column left at 3.</summary>
        private void PutRestFirst(Pawn pawn)
        {
            RestFirst(pawn, PatientWork);
            RestFirst(pawn, BedRestWork);
        }

        private void RestFirst(Pawn pawn, WorkTypeDef rest)
        {
            if (rest == null || pawn.WorkTypeIsDisabled(rest) || Pins.IsPinned(pawn, rest)) return;
            // 0 is the player's choice and stays.
            if (pawn.workSettings.GetPriority(rest) > 1) pawn.workSettings.SetPriority(rest, 1);
        }

        private static WorkTypeDef PatientWork => _patientDef ??= DefDatabase<WorkTypeDef>.GetNamedSilentFail("Patient");
        private static WorkTypeDef BedRestWork => _bedRestDef ??= DefDatabase<WorkTypeDef>.GetNamedSilentFail("PatientBedRest");
        private static WorkTypeDef _patientDef;
        private static WorkTypeDef _bedRestDef;

        private void PruneStalePawnEntries()
        {
            _pruneScratch.Clear();
            foreach (WorkCellKey k in _lastScores.Keys)
                if (!_colonistById.ContainsKey(k.PawnId)) _pruneScratch.Add(k);
            for (int i = 0; i < _pruneScratch.Count; i++)
                _lastScores.Remove(_pruneScratch[i]);

            _pruneScratch.Clear();
            foreach (WorkCellKey k in _lastActiveTicks.Keys)
                if (!_colonistById.ContainsKey(k.PawnId)) _pruneScratch.Add(k);
            for (int i = 0; i < _pruneScratch.Count; i++)
                _lastActiveTicks.Remove(_pruneScratch[i]);

            foreach (WorkCellKey k in _lastMainTicks.Keys)
                if (!_colonistById.ContainsKey(k.PawnId)) _lastMainTicks.Remove(k);
            foreach (WorkCellKey k in _lastLoweredTicks.Keys)
                if (!_colonistById.ContainsKey(k.PawnId)) _lastLoweredTicks.Remove(k);
            foreach (int id in _awaySince.Keys)
                if (!_colonistById.ContainsKey(id)) _awaySince.Remove(id);
            foreach (int id in _keptInBed)
                if (!_colonistById.ContainsKey(id)) _keptInBed.Remove(id);
        }

        private static int ComputeTargetPriority(
            float score,
            bool forceP1,
            bool forceP2,
            bool bypassCap,
            bool isSpecialistDampened,
            int currentPrio,
            int maxPrio,
            ref int p1Count,
            ref int p2Count)
        {
            if (forceP1) return 1;
            if (forceP2) return 2;
            if (currentPrio == 0 ? score < 0.12f : score <= 0.06f) return 0;

            if (isSpecialistDampened && !bypassCap)
            {
                if (maxPrio == 4) return 4;
                return score >= 0.35f ? Math.Max(1, maxPrio - 1) : maxPrio;
            }

            if (maxPrio == 4)
            {
                if (bypassCap)
                {
                    if (score >= 1.35f) return 1;
                    if (score >= 0.75f) return 2;
                    if (score >= 0.35f) return 3;
                    return 4;
                }
                if (p1Count < 2 && score >= 1.35f) { p1Count++; return 1; }
                if (p2Count < 3 && score >= 0.75f) { p2Count++; return 2; }
                if (score >= 0.35f) return 3;
                return 4;
            }

            float norm = Clamp((score - 0.10f) / 1.45f, 0f, 1f);
            int scaled = maxPrio - (int)Math.Floor(norm * (maxPrio - 1));
            scaled = Math.Max(1, Math.Min(maxPrio, scaled));

            if (!bypassCap)
            {
                if (scaled == 1) { if (p1Count < 2) p1Count++; else scaled = 2; }
                if (scaled == 2) { if (p2Count < 3) p2Count++; else scaled = 3; }
            }
            return scaled;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
