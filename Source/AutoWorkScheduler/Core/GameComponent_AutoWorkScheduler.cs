using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Player choices that belong to the save rather than to one map: the Auto toggle, excluded
    /// colonists, pins and learned weights. Up to v1.4.6 each map stored its own copy, so new maps
    /// started with Auto on and no pins. RimWorld creates this component for every game.
    /// </summary>
    public class GameComponent_AutoWorkScheduler : GameComponent
    {
        // 0 = never saved by this component: a v1.4.6 or older save, or the mod was just added.
        private const int CurrentStateVersion = 1;

        public bool schedulerEnabled = true;

        private HashSet<int> _excludedPawnIds = new HashSet<int>();
        private readonly PinLearningState _pins = new PinLearningState();
        private int _stateVersion;

        // Each colonist's priorities from before the scheduler first changed them, as "Doctor=1,Mining=3".
        private Dictionary<int, string> _originalPriorities = new Dictionary<int, string>();
        private bool _manualPrioritiesWereOff;

        public GameComponent_AutoWorkScheduler(Game game) { }

        internal HashSet<int> ExcludedPawnIds => _excludedPawnIds;
        internal PinLearningState Pins => _pins;

        /// <summary>Changes whenever maps must drop the scores they cached for hysteresis.</summary>
        internal int Revision { get; private set; }

        internal void InvalidateScores() => Revision++;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref _stateVersion, "stateVersion", 0);
            Scribe_Values.Look(ref schedulerEnabled, "schedulerEnabled", true);
            Scribe_Collections.Look(ref _excludedPawnIds, "excludedPawns", LookMode.Value);
            if (_excludedPawnIds == null) _excludedPawnIds = new HashSet<int>();
            _pins.ExposeData();
            Scribe_Collections.Look(ref _originalPriorities, "originalPriorities", LookMode.Value, LookMode.Value);
            if (_originalPriorities == null) _originalPriorities = new Dictionary<int, string>();
            Scribe_Values.Look(ref _manualPrioritiesWereOff, "manualPrioritiesWereOff", false);
        }

        internal bool HasOriginalPriorities => _originalPriorities.Count > 0;

        /// <summary>The scheduler needs numbered priorities, and new games start with them off.</summary>
        internal void EnableManualPriorities()
        {
            if (Current.Game.playSettings.useWorkPriorities) return;
            if (!HasOriginalPriorities) _manualPrioritiesWereOff = true;
            SetManualPriorities(true);
        }

        private static void SetManualPriorities(bool on)
        {
            Current.Game.playSettings.useWorkPriorities = on;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                if (pawn.Faction == Faction.OfPlayer) pawn.workSettings?.Notify_UseWorkPrioritiesChanged();
        }

        /// <summary>Call before changing a colonist's priorities. Only the first call per colonist records anything.</summary>
        internal void RememberOriginalPriorities(Pawn pawn)
        {
            if (_originalPriorities.ContainsKey(pawn.thingIDNumber)) return;

            var saved = new StringBuilder(512);
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (pawn.WorkTypeIsDisabled(work)) continue;
                if (saved.Length > 0) saved.Append(',');
                saved.Append(work.defName).Append('=').Append(pawn.workSettings.GetPriority(work));
            }
            _originalPriorities[pawn.thingIDNumber] = saved.ToString();
        }

        /// <summary>Turns Auto off and puts back what RememberOriginalPriorities recorded.</summary>
        internal void RestoreOriginalPriorities()
        {
            schedulerEnabled = false;
            int highest = Math.Max(4, AutoWorkSchedulerMod.Settings.maxPriority);

            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (pawn.workSettings == null || !pawn.workSettings.EverWork) continue;
                if (!_originalPriorities.TryGetValue(pawn.thingIDNumber, out string saved)) continue;

                foreach (string entry in saved.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int split = entry.LastIndexOf('=');
                    WorkTypeDef work = DefDatabase<WorkTypeDef>.GetNamedSilentFail(entry.Substring(0, split));
                    if (work == null || pawn.WorkTypeIsDisabled(work)) continue;
                    pawn.workSettings.SetPriority(work, Math.Min(int.Parse(entry.Substring(split + 1)), highest));
                }
            }

            if (_manualPrioritiesWereOff) SetManualPriorities(false);

            // Start over, so turning Auto on again records whatever the player has set by then.
            _originalPriorities.Clear();
            _manualPrioritiesWereOff = false;
            InvalidateScores();
        }

        // Runs once per new or loaded game, after every map has finished loading.
        public override void FinalizeInit()
        {
            base.FinalizeInit();

            var homeStates = new List<LegacyMapState>();
            var otherStates = new List<LegacyMapState>();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                LegacyMapState legacy = maps[i].GetComponent<MapComponent_AutoWorkScheduler>()?.TakeLegacyState();
                if (legacy != null) (maps[i].IsPlayerHome ? homeStates : otherStates).Add(legacy);
            }

            if (_stateVersion < 1) MigrateLegacyMaps(homeStates, otherStates);
            _stateVersion = CurrentStateVersion;
            _pins.RestorePinnedNumbers();
        }

        internal void MigrateLegacyMaps(List<LegacyMapState> homeStates, List<LegacyMapState> otherStates)
        {
            if (homeStates.Count + otherStates.Count == 0) return;

            // Old temporary maps always started with Auto on, so only home maps show what the player chose.
            // If homes disagree, Off wins: never overwrite priorities the player may be setting by hand.
            List<LegacyMapState> deciding = homeStates.Count > 0 ? homeStates : otherStates;
            schedulerEnabled = !deciding.Exists(state => !state.SchedulerEnabled);

            // Home maps first, because the first value found for a learned weight is the one kept.
            foreach (LegacyMapState state in homeStates) Absorb(state);
            foreach (LegacyMapState state in otherStates) Absorb(state);

            InvalidateScores();
            Log.Message($"[AutoWorkScheduler] Moved settings from {homeStates.Count + otherStates.Count} map(s) to this save: Auto {(schedulerEnabled ? "ON" : "OFF")}, {_pins.PinnedCount} pin(s), {_excludedPawnIds.Count} excluded, {_pins.LearnedCount} learned weight(s).");
        }

        private void Absorb(LegacyMapState state)
        {
            _excludedPawnIds.UnionWith(state.ExcludedPawnIds);
            _pins.MergeMissingFrom(state.Pins);
        }
    }

    /// <summary>Settings read from a map saved by v1.4.6 or older.</summary>
    internal sealed class LegacyMapState
    {
        public bool SchedulerEnabled = true;
        public HashSet<int> ExcludedPawnIds = new HashSet<int>();
        public readonly PinLearningState Pins = new PinLearningState();

        public void ExposeData()
        {
            Scribe_Values.Look(ref SchedulerEnabled, "schedulerEnabled", true);
            Scribe_Collections.Look(ref ExcludedPawnIds, "excludedPawns", LookMode.Value);
            if (ExcludedPawnIds == null) ExcludedPawnIds = new HashSet<int>();
            Pins.ExposeData();
        }
    }
}
