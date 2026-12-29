using System;
using System.Collections.Generic;
using Verse;

namespace AutoWorkScheduler
{
    public enum PriorityChangeKind
    {
        /// <summary>The job became Priority 1.</summary>
        First,
        /// <summary>A job the colonist did not have before.</summary>
        Started,
        /// <summary>The job was Priority 1 and still has a lower one.</summary>
        NotFirst,
        Stopped
    }

    /// <summary>What Auto changed for one job in one pass.</summary>
    public sealed class PriorityChange
    {
        public int Tick;
        public WorkTypeDef Work;
        public PriorityChangeKind Kind;
        /// <summary>The first few colonists. More says how many others there are.</summary>
        public string Names;
        public int Colonists;
        public int More => Math.Max(0, Colonists - PriorityChangeLog.NamesShown);
        /// <summary>How much work was waiting at that moment. Null when there was nothing to count.</summary>
        public Reason? Amount;
    }

    /// <summary>
    /// The latest priority changes made by Auto, newest first. Not saved with the game.
    /// Noting a change stores three numbers. The texts are only put together after a pass that changed something.
    /// </summary>
    public sealed class PriorityChangeLog
    {
        public const int MaxEntries = 40;
        public const int NamesShown = 3;

        private readonly struct Note
        {
            public readonly int PawnId;
            public readonly WorkTypeDef Work;
            public readonly PriorityChangeKind Kind;

            public Note(int pawnId, WorkTypeDef work, PriorityChangeKind kind)
            {
                PawnId = pawnId;
                Work = work;
                Kind = kind;
            }
        }

        private readonly List<Note> _notes = new List<Note>(64);
        private readonly List<PriorityChange> _entries = new List<PriorityChange>(MaxEntries);
        private readonly List<PriorityChange> _newEntries = new List<PriorityChange>(16);

        public IReadOnlyList<PriorityChange> Entries => _entries;

        /// <summary>Null when the change is too small to tell the player about, such as 5 to 6.</summary>
        public static PriorityChangeKind? KindOf(int from, int to)
        {
            if (from == to) return null;
            if (to == 1) return PriorityChangeKind.First;
            if (to <= 0) return PriorityChangeKind.Stopped;
            if (from <= 0) return PriorityChangeKind.Started;
            if (from == 1) return PriorityChangeKind.NotFirst;
            return null;
        }

        public void Add(int pawnId, WorkTypeDef work, int from, int to)
        {
            // Some mods have hidden jobs. They are not in the Work tab and may not even have a name.
            if (!work.visible) return;
            PriorityChangeKind? kind = KindOf(from, to);
            if (kind.HasValue) _notes.Add(new Note(pawnId, work, kind.Value));
        }

        /// <summary>Turns what was noted during a pass into one entry per job and kind of change.</summary>
        /// <param name="nameOf">The colonist's name.</param>
        /// <param name="amountOf">How much of this work is waiting.</param>
        public void EndPass(int tick, Func<int, string> nameOf, Func<WorkTypeDef, Reason?> amountOf)
        {
            if (_notes.Count == 0) return;

            _newEntries.Clear();
            for (int i = 0; i < _notes.Count; i++)
            {
                Note note = _notes[i];
                PriorityChange entry = null;
                for (int j = 0; j < _newEntries.Count && entry == null; j++)
                    if (_newEntries[j].Work == note.Work && _newEntries[j].Kind == note.Kind) entry = _newEntries[j];

                if (entry == null)
                {
                    entry = new PriorityChange { Tick = tick, Work = note.Work, Kind = note.Kind, Names = nameOf(note.PawnId), Colonists = 1 };
                    _newEntries.Add(entry);
                    continue;
                }
                if (entry.Colonists++ < NamesShown) entry.Names += ", " + nameOf(note.PawnId);
            }
            _notes.Clear();

            // What someone now does first matters most, and a job they lost matters least.
            _newEntries.Sort((a, b) =>
            {
                int byKind = a.Kind.CompareTo(b.Kind);
                return byKind != 0 ? byKind : b.Work.naturalPriority.CompareTo(a.Work.naturalPriority);
            });
            if (_newEntries.Count > MaxEntries) _newEntries.RemoveRange(MaxEntries, _newEntries.Count - MaxEntries);
            for (int i = 0; i < _newEntries.Count; i++) _newEntries[i].Amount = amountOf(_newEntries[i].Work);
            // "Nothing is waiting" only explains why someone stopped.
            for (int i = 0; i < _newEntries.Count; i++)
                if (_newEntries[i].Kind != PriorityChangeKind.Stopped && _newEntries[i].Amount?.Key == "AWS_WorkNone") _newEntries[i].Amount = null;

            int tooMany = _entries.Count + _newEntries.Count - MaxEntries;
            if (tooMany > 0) _entries.RemoveRange(_entries.Count - tooMany, tooMany);
            _entries.InsertRange(0, _newEntries);
            _newEntries.Clear();
        }
    }
}
