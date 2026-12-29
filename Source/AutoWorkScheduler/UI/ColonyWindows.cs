using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>A window with an introduction and a list of rows: a title, a line under it and a short note on the right.</summary>
    internal abstract class ListWindow : FlatWindow
    {
        protected struct ListRow
        {
            public Texture2D Icon;
            public Color IconColor;
            public string Title;
            public string Line;
            public string Note;
        }

        private const float RefreshSeconds = 1f;
        private const float IconSize = 16f;

        private readonly List<ListRow> _rows = new List<ListRow>();
        private readonly List<float> _heights = new List<float>();
        private string _intro = string.Empty;
        private float _nextRefresh;
        private float _builtWidth = -1f;
        private bool _builtModern;
        private float _height;
        private Vector2 _scroll;

        protected ListWindow()
        {
            draggable = true;
            preventCameraMotion = false;
        }

        protected override Vector2 NormalSize => new Vector2(620f, 540f);

        /// <summary>Fills the rows and returns the text above them.</summary>
        protected abstract string Fill(MapComponent_AutoWorkScheduler comp, List<ListRow> rows);

        protected sealed override void DrawBody(Rect rect)
        {
            MapComponent_AutoWorkScheduler comp = WorkTabFrameCache.GetComponent(Find.CurrentMap);
            if (comp == null)
            {
                Close();
                return;
            }

            rect = rect.ContractedBy(12f, 6f);
            float width = rect.width - 18f;
            if (Time.realtimeSinceStartup >= _nextRefresh || width != _builtWidth || ModernFont.Active != _builtModern)
            {
                _nextRefresh = Time.realtimeSinceStartup + RefreshSeconds;
                _builtWidth = width;
                _builtModern = ModernFont.Active;
                _rows.Clear();
                _intro = Fill(comp, _rows);
                Measure(width);
            }

            float introHeight = Text.CalcHeight(_intro, rect.width);
            FlatUi.Label(new Rect(rect.x, rect.y, rect.width, introHeight), _intro, FlatUi.SoftText);
            if (_rows.Count == 0) return;

            var list = new Rect(rect.x, rect.y + introHeight + 10f, rect.width, rect.height - introHeight - 10f);
            Widgets.BeginScrollView(list, ref _scroll, new Rect(0f, 0f, width, _height));
            float y = 0f;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (y + _heights[i] >= _scroll.y && y <= _scroll.y + list.height)
                    DrawRow(new Rect(0f, y, width, _heights[i]), _rows[i], i % 2 == 1);
                y += _heights[i];
            }
            Widgets.EndScrollView();
        }

        private static float TextWidth(float width, string note) =>
            width - 8f - IconSize - 10f - 8f - (string.IsNullOrEmpty(note) ? 0f : Text.CalcSize(note).x + 14f);

        private void Measure(float width)
        {
            _heights.Clear();
            _height = 0f;
            for (int i = 0; i < _rows.Count; i++)
            {
                float height = 14f + Text.CalcHeight(_rows[i].Title, TextWidth(width, _rows[i].Note));
                if (!string.IsNullOrEmpty(_rows[i].Line)) height += Text.CalcHeight(_rows[i].Line, TextWidth(width, null));
                _heights.Add(height);
                _height += height;
            }
        }

        private static void DrawRow(Rect row, ListRow item, bool shaded)
        {
            if (shaded) FlatUi.Rounded(row, FlatUi.RowShade);
            float textWidth = TextWidth(row.width, item.Note);
            float x = row.x + 8f + IconSize + 10f;
            float titleHeight = Text.CalcHeight(item.Title, textWidth);
            float firstLine = Text.LineHeight;
            FlatUi.Icon(new Rect(row.x + 8f, row.y + 7f + ((firstLine - IconSize) * 0.5f), IconSize, IconSize), item.Icon, item.IconColor);
            FlatUi.Label(new Rect(x, row.y + 7f, textWidth, titleHeight), item.Title, FlatUi.MainText);
            if (!string.IsNullOrEmpty(item.Note))
                FlatUi.Label(new Rect(row.x, row.y + 7f, row.width - 8f, titleHeight), item.Note, FlatUi.SoftText, TextAnchor.UpperRight);
            if (!string.IsNullOrEmpty(item.Line))
                FlatUi.Label(new Rect(x, row.y + 7f + titleHeight, TextWidth(row.width, null), row.height - 14f - titleHeight), item.Line, FlatUi.SoftText);
        }

        protected static string JobTitle(WorkTypeDef work) =>
            (string.IsNullOrEmpty(work.labelShort) ? work.defName : work.labelShort).CapitalizeFirst();
    }

    /// <summary>What Auto changed since the game was loaded, and how much work was waiting then.</summary>
    internal sealed class ChangesWindow : ListWindow
    {
        protected override string Title => "AWS_Changes".Translate();

        protected override string Fill(MapComponent_AutoWorkScheduler comp, List<ListRow> rows)
        {
            int now = Find.TickManager.TicksGame;
            IReadOnlyList<PriorityChange> changes = comp.Changes;
            for (int i = 0; i < changes.Count; i++)
            {
                PriorityChange change = changes[i];
                string names = change.More > 0 ? "AWS_ChangesMore".Translate(change.Names, change.More) : (TaggedString)change.Names;
                string job = JobTitle(change.Work);
                int age = now - change.Tick;
                var row = new ListRow
                {
                    Line = change.Amount.HasValue ? WhyPanel.Translate(change.Amount.Value) : null,
                    Note = age < GenDate.TicksPerHour ? "AWS_ChangesJustNow".Translate() : "TimeAgo".Translate(age.ToStringTicksToPeriod(allowSeconds: false))
                };
                switch (change.Kind)
                {
                    case PriorityChangeKind.First:
                        row.Title = "AWS_ChangeFirst".Translate(job, names);
                        row.Icon = WorkTabIcons.MainWorker;
                        row.IconColor = FlatUi.MainWorkerMark;
                        break;
                    case PriorityChangeKind.Started:
                        row.Title = "AWS_ChangeStarted".Translate(job, names);
                        row.Icon = WorkTabIcons.Helper;
                        row.IconColor = FlatUi.HelperMark;
                        break;
                    case PriorityChangeKind.NotFirst:
                        row.Title = "AWS_ChangeNotFirst".Translate(job, names);
                        row.Icon = WorkTabIcons.Lower;
                        row.IconColor = FlatUi.SoftText;
                        break;
                    default:
                        row.Title = "AWS_ChangeStopped".Translate(job, names);
                        row.Icon = WorkTabIcons.Stopped;
                        row.IconColor = FlatUi.SoftText;
                        break;
                }
                rows.Add(row);
            }
            return (rows.Count > 0 ? "AWS_ChangesIntro" : "AWS_ChangesEmpty").Translate();
        }
    }

    /// <summary>Jobs that depend on one colonist, or that nobody does well.</summary>
    internal sealed class WeakSpotsWindow : ListWindow
    {
        private readonly List<JobStaffing> _jobs = new List<JobStaffing>();
        private readonly List<Reason> _reasons = new List<Reason>();

        protected override string Title => "AWS_Weak".Translate();

        protected override string Fill(MapComponent_AutoWorkScheduler comp, List<ListRow> rows)
        {
            comp.FindWeakSpots(_jobs);
            for (int i = 0; i < _jobs.Count; i++)
            {
                WeakSpots.Describe(_jobs[i], _reasons);
                string line = WhyPanel.Translate(_reasons[0]);
                for (int j = 1; j < _reasons.Count; j++) line += " " + WhyPanel.Translate(_reasons[j]);
                string title = JobTitle(_jobs[i].Work);
                string note = _jobs[i].WorkIsWaiting ? (string)"AWS_WeakWaiting".Translate() : null;

                // Some mods split a job into several that use the same skill. Those share a row.
                int same = rows.FindIndex(r => r.Line == line && r.Note == note);
                if (same >= 0)
                {
                    ListRow row = rows[same];
                    row.Title += ", " + title;
                    rows[same] = row;
                    continue;
                }

                bool nobody = WeakSpots.Judge(_jobs[i]) == WeakSpotKind.Nobody;
                rows.Add(new ListRow
                {
                    Title = title,
                    Line = line,
                    Note = note,
                    Icon = nobody ? WorkTabIcons.Stopped : WorkTabIcons.Warning,
                    IconColor = nobody ? FlatUi.DangerMark : FlatUi.ChangedText
                });
            }
            return (rows.Count > 0 ? "AWS_WeakIntro" : "AWS_WeakEmpty").Translate();
        }
    }
}
