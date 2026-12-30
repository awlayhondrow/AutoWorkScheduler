using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    internal sealed class PinLearningState
    {
        private const long PinBurstWindowMs = 4000;

        private HashSet<string> _savedPinnedCells = new HashSet<string>();
        // The game saves numbers by the position of the job, so they move to other jobs when a mod adds or removes one.
        private Dictionary<string, int> _savedPinnedNumbers;
        private Dictionary<string, float> _savedLearnedJobs = new Dictionary<string, float>();
        private Dictionary<string, float> _savedLearnedAffinity = new Dictionary<string, float>();
        private List<string> _tmpJobKeys;
        private List<float> _tmpJobVals;
        private List<string> _tmpAffKeys;
        private List<float> _tmpAffVals;

        private readonly HashSet<WorkCellKey> _pinnedKeys = new HashSet<WorkCellKey>();
        private readonly Dictionary<WorkTypeDef, float> _learnedJobMult = new Dictionary<WorkTypeDef, float>();
        private readonly Dictionary<WorkCellKey, float> _learnedPawnAffinity = new Dictionary<WorkCellKey, float>();
        private readonly Dictionary<WorkCellKey, (long ms, float jobDelta, float pawnDelta)> _recentPinBursts = new Dictionary<WorkCellKey, (long, float, float)>();

        public HashSet<WorkCellKey> PinnedKeys => _pinnedKeys;
        public int PinnedCount => _pinnedKeys.Count;
        public bool HasAffinities => _learnedPawnAffinity.Count > 0;
        public int LearnedCount => _learnedJobMult.Count + _learnedPawnAffinity.Count;

        public bool IsPinned(Pawn pawn, WorkTypeDef work) =>
            _pinnedKeys.Contains(new WorkCellKey(pawn.thingIDNumber, work));

        public bool IsPinned(WorkCellKey key) => _pinnedKeys.Contains(key);

        /// <summary>Pinned as not assigned: they never get the job.</summary>
        public bool IsPinnedOff(Pawn pawn, WorkTypeDef work) =>
            _pinnedKeys.Count > 0 && IsPinned(pawn, work) && pawn.workSettings.GetPriority(work) == 0;

        public float GetLearnedJobMultiplier(WorkTypeDef work)
        {
            if (!AutoWorkSchedulerMod.Settings.pinLearningEnabled) return 1.0f;
            return (work != null && _learnedJobMult.TryGetValue(work, out float m)) ? m : 1.0f;
        }

        public float GetLearnedPawnAffinity(Pawn pawn, WorkTypeDef work)
        {
            if (!AutoWorkSchedulerMod.Settings.pinLearningEnabled) return 1.0f;
            return (pawn != null && work != null && _learnedPawnAffinity.TryGetValue(new WorkCellKey(pawn.thingIDNumber, work), out float m)) ? m : 1.0f;
        }

        public void SetPinned(Pawn pawn, WorkTypeDef work, bool pinned)
        {
            if (pawn == null || work == null) return;
            var key = new WorkCellKey(pawn.thingIDNumber, work);

            if (pinned)
            {
                _pinnedKeys.Add(key);
                int prio = pawn.workSettings?.GetPriority(work) ?? 0;
                RecordPinLearning(key, prio);
            }
            else
            {
                _pinnedKeys.Remove(key);
            }
        }

        private void RecordPinLearning(WorkCellKey key, int prio)
        {
            AutoWorkSchedulerSettings s = AutoWorkSchedulerMod.Settings;
            if (!s.pinLearningEnabled) return;

            float strength = Clamp(s.pinLearningStrength, 0.25f, 2.50f);
            int maxPrio = Math.Max(4, s.maxPriority);
            float jobDelta;
            float pawnDelta;

            if (prio == 0) { jobDelta = -0.14f; pawnDelta = -0.45f; }
            else if (prio == 1) { jobDelta = 0.35f; pawnDelta = 0.55f; }
            else if (prio == 2) { jobDelta = 0.14f; pawnDelta = 0.25f; }
            else if (prio <= Math.Max(3, maxPrio / 2)) { jobDelta = 0.05f; pawnDelta = 0.10f; }
            else { jobDelta = -0.03f; pawnDelta = -0.10f; }

            jobDelta *= strength;
            pawnDelta *= strength;

            long now = Environment.TickCount64;
            float curJob = _learnedJobMult.TryGetValue(key.Work, out float jVal) ? jVal : 1.0f;
            float curPawn = _learnedPawnAffinity.TryGetValue(key, out float pVal) ? pVal : 1.0f;

            if (_recentPinBursts.TryGetValue(key, out var prev) && (now - prev.ms) <= PinBurstWindowMs)
            {
                curJob -= prev.jobDelta;
                curPawn -= prev.pawnDelta;
            }

            _learnedJobMult[key.Work] = Clamp(curJob + jobDelta, 0.35f, 2.50f);
            _learnedPawnAffinity[key] = Clamp(curPawn + pawnDelta, 0.25f, 3.00f);
            _recentPinBursts[key] = (now, jobDelta, pawnDelta);
        }

        public void CollectActiveHighPins(Dictionary<int, Pawn> colonistById, Dictionary<WorkTypeDef, int> dest)
        {
            dest.Clear();
            if (_pinnedKeys.Count == 0) return;

            foreach (WorkCellKey key in _pinnedKeys)
            {
                if (key.Work != null && colonistById.TryGetValue(key.PawnId, out Pawn pawn))
                {
                    int pr = pawn.workSettings.GetPriority(key.Work);
                    if (pr == 1 || pr == 2)
                    {
                        dest.TryGetValue(key.Work, out int c);
                        dest[key.Work] = c + 1;
                    }
                }
            }
        }

        /// <summary>Call once after loading, when all colonists are there.</summary>
        public void RestorePinnedNumbers()
        {
            if (_savedPinnedNumbers == null) return;
            foreach ((Pawn pawn, WorkCellKey key) in PinnedBoxes())
                if (_savedPinnedNumbers.TryGetValue(Text(key), out int number) && pawn.workSettings.GetPriority(key.Work) != number)
                    pawn.workSettings.SetPriority(key.Work, number);
            _savedPinnedNumbers = null;
        }

        private IEnumerable<(Pawn, WorkCellKey)> PinnedBoxes()
        {
            ILookup<int, WorkCellKey> pins = _pinnedKeys.ToLookup(key => key.PawnId);
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (pawn.workSettings == null || !pawn.workSettings.EverWork) continue;
                foreach (WorkCellKey key in pins[pawn.thingIDNumber])
                    if (key.Work != null && !pawn.WorkTypeIsDisabled(key.Work)) yield return (pawn, key);
            }
        }

        private static string Text(WorkCellKey key) => $"{key.PawnId}|{key.Work.defName}";

        public void Unpin(WorkCellKey key) => _pinnedKeys.Remove(key);

        public void ClearAllPins() => _pinnedKeys.Clear();

        public void ClearLearnedJobWeight(WorkTypeDef work)
        {
            if (work != null) _learnedJobMult.Remove(work);
        }

        public void ResetLearnedWeights()
        {
            _learnedJobMult.Clear();
            _learnedPawnAffinity.Clear();
            _recentPinBursts.Clear();
        }

        /// <summary>Adds the other state's pins, and its learned values where this one has none.</summary>
        public void MergeMissingFrom(PinLearningState other)
        {
            _pinnedKeys.UnionWith(other._pinnedKeys);
            foreach (var kvp in other._learnedJobMult) _learnedJobMult.TryAdd(kvp.Key, kvp.Value);
            foreach (var kvp in other._learnedPawnAffinity) _learnedPawnAffinity.TryAdd(kvp.Key, kvp.Value);
        }

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                _savedPinnedCells = new HashSet<string>();
                foreach (WorkCellKey k in _pinnedKeys)
                    if (k.Work != null) _savedPinnedCells.Add(Text(k));

                _savedPinnedNumbers = new Dictionary<string, int>();
                foreach ((Pawn pawn, WorkCellKey key) in PinnedBoxes()) _savedPinnedNumbers[Text(key)] = pawn.workSettings.GetPriority(key.Work);

                _savedLearnedJobs = new Dictionary<string, float>(_learnedJobMult.Count);
                foreach (var kvp in _learnedJobMult)
                    if (kvp.Key != null && Math.Abs(kvp.Value - 1f) > 0.01f)
                        _savedLearnedJobs[kvp.Key.defName] = kvp.Value;

                _savedLearnedAffinity = new Dictionary<string, float>(_learnedPawnAffinity.Count);
                foreach (var kvp in _learnedPawnAffinity)
                    if (kvp.Key.Work != null && Math.Abs(kvp.Value - 1f) > 0.01f)
                        _savedLearnedAffinity[$"{kvp.Key.PawnId}|{kvp.Key.Work.defName}"] = kvp.Value;
            }

            Scribe_Collections.Look(ref _savedPinnedCells, "pinnedCells", LookMode.Value);
            Scribe_Collections.Look(ref _savedPinnedNumbers, "pinnedNumbers", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref _savedLearnedJobs, "learnedJobWeights", LookMode.Value, LookMode.Value, ref _tmpJobKeys, ref _tmpJobVals);
            Scribe_Collections.Look(ref _savedLearnedAffinity, "learnedPawnAffinity", LookMode.Value, LookMode.Value, ref _tmpAffKeys, ref _tmpAffVals);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                _pinnedKeys.Clear();
                if (_savedPinnedCells != null)
                {
                    foreach (string s in _savedPinnedCells)
                        if (TryParseKey(s, out WorkCellKey key)) _pinnedKeys.Add(key);
                }

                _learnedJobMult.Clear();
                if (_savedLearnedJobs != null)
                {
                    foreach (var kvp in _savedLearnedJobs)
                    {
                        WorkTypeDef wt = DefDatabase<WorkTypeDef>.GetNamedSilentFail(kvp.Key);
                        if (wt != null) _learnedJobMult[wt] = Clamp(kvp.Value, 0.35f, 2.50f);
                    }
                }

                _learnedPawnAffinity.Clear();
                if (_savedLearnedAffinity != null)
                {
                    foreach (var kvp in _savedLearnedAffinity)
                        if (TryParseKey(kvp.Key, out WorkCellKey key))
                            _learnedPawnAffinity[key] = Clamp(kvp.Value, 0.25f, 3.00f);
                }
            }
        }

        private static bool TryParseKey(string s, out WorkCellKey key)
        {
            key = default;
            if (string.IsNullOrEmpty(s)) return false;
            int sep = s.IndexOf('|');
            if (sep <= 0 || sep >= s.Length - 1) return false;
            if (!int.TryParse(s.Substring(0, sep), out int id)) return false;
            WorkTypeDef wt = DefDatabase<WorkTypeDef>.GetNamedSilentFail(s.Substring(sep + 1));
            if (wt == null) return false;
            key = new WorkCellKey(id, wt);
            return true;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}