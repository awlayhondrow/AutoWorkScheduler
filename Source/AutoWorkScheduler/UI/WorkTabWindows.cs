using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Every pin in the save, with a button to remove each one.</summary>
    internal sealed class PinsWindow : FlatWindow
    {
        private struct PinRow
        {
            public WorkCellKey Cell;
            public string Name;
            public string Job;
            public string Priority;
        }

        private readonly List<PinRow> _rows = new List<PinRow>();
        private int _builtForCount = -1;
        private int _builtFrame;
        private Vector2 _scroll;

        public PinsWindow()
        {
            draggable = true;
            preventCameraMotion = false;
        }

        protected override string Title => "AWS_PinsTitle".Translate();
        protected override Vector2 NormalSize => new Vector2(560f, 520f);

        protected override void DrawBody(Rect rect)
        {
            MapComponent_AutoWorkScheduler comp = WorkTabFrameCache.GetComponent(Find.CurrentMap);
            if (comp == null)
            {
                Close();
                return;
            }
            if (comp.PinnedCount != _builtForCount || Time.frameCount - _builtFrame >= 30) Build(comp);

            rect = rect.ContractedBy(12f, 6f);
            string intro = (_rows.Count > 0 ? "AWS_PinsIntro" : "AWS_PinsEmpty").Translate();
            float introHeight = Text.CalcHeight(intro, rect.width);
            FlatUi.Label(new Rect(rect.x, rect.y, rect.width, introHeight), intro, FlatUi.SoftText);
            if (_rows.Count == 0) return;

            float buttonHeight = FlatUi.Scaled(30f);
            var list = new Rect(rect.x, rect.y + introHeight + 8f, rect.width, rect.height - introHeight - buttonHeight - 18f);
            float rowHeight = FlatUi.Scaled(34f);
            var view = new Rect(0f, 0f, list.width - 18f, _rows.Count * rowHeight);
            WorkCellKey? removed = null;
            Widgets.BeginScrollView(list, ref _scroll, view);
            for (int i = 0; i < _rows.Count; i++)
                if (DrawRow(new Rect(0f, i * rowHeight, view.width, rowHeight), i)) removed = _rows[i].Cell;
            Widgets.EndScrollView();

            if (removed.HasValue)
            {
                comp.Unpin(removed.Value);
                if (comp.schedulerEnabled) comp.RunSchedulePass(ignoreHysteresis: false);
            }

            string unpinAll = "AWS_UnpinAll".Translate();
            float width = Text.CalcSize(unpinAll).x + 32f;
            if (FlatUi.Button(new Rect(rect.xMax - width, rect.yMax - buttonHeight, width, buttonHeight), unpinAll))
            {
                SettingsMenu.Confirm("AWS_UnpinConfirm".Translate(comp.PinnedCount), unpinAll, () =>
                {
                    comp.ClearAllPins();
                    if (comp.schedulerEnabled) comp.RunSchedulePass(ignoreHysteresis: true);
                });
            }
        }

        private bool DrawRow(Rect row, int index)
        {
            PinRow pin = _rows[index];
            if (index % 2 == 1) FlatUi.Rounded(row, FlatUi.RowShade);

            string unpin = "AWS_UnpinOne".Translate();
            float buttonWidth = Text.CalcSize(unpin).x + 28f;
            float textWidth = row.width - buttonWidth - 16f;
            float nameWidth = textWidth * 0.34f;
            float jobWidth = textWidth * 0.36f;

            bool sameAsAbove = index > 0 && _rows[index - 1].Cell.PawnId == pin.Cell.PawnId;
            if (!sameAsAbove)
                FlatUi.Label(new Rect(row.x + 8f, row.y, nameWidth - 12f, row.height), pin.Name, FlatUi.MainText, TextAnchor.MiddleLeft, shrinkToFit: true);
            FlatUi.Label(new Rect(row.x + nameWidth, row.y, jobWidth - 8f, row.height), pin.Job, FlatUi.MainText, TextAnchor.MiddleLeft, shrinkToFit: true);
            FlatUi.Label(new Rect(row.x + nameWidth + jobWidth, row.y, textWidth - nameWidth - jobWidth, row.height), pin.Priority, FlatUi.SoftText, TextAnchor.MiddleLeft, shrinkToFit: true);
            return FlatUi.Button(new Rect(row.xMax - buttonWidth - 4f, row.y + 3f, buttonWidth, row.height - 6f), unpin);
        }

        private void Build(MapComponent_AutoWorkScheduler comp)
        {
            _builtForCount = comp.PinnedCount;
            _builtFrame = Time.frameCount;

            var colonists = new Dictionary<int, Pawn>();
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                if (pawn.workSettings != null) colonists[pawn.thingIDNumber] = pawn;

            _rows.Clear();
            foreach (WorkCellKey cell in comp.PinnedCells)
            {
                if (cell.Work == null) continue;
                bool found = colonists.TryGetValue(cell.PawnId, out Pawn pawn);
                int priority = found && pawn.workSettings.EverWork ? pawn.workSettings.GetPriority(cell.Work) : 0;
                _rows.Add(new PinRow
                {
                    Cell = cell,
                    Name = found ? pawn.LabelShortCap : (string)"AWS_PinsGone".Translate(),
                    Job = string.IsNullOrEmpty(cell.Work.labelShort) ? cell.Work.defName : cell.Work.labelShort.CapitalizeFirst(),
                    Priority = priority > 0 ? "AWS_PinsPriority".Translate(priority) : "AWS_PinsOff".Translate()
                });
            }
            _rows.Sort((a, b) =>
            {
                int byName = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                if (byName != 0) return byName;
                int byPawn = a.Cell.PawnId.CompareTo(b.Cell.PawnId);
                return byPawn != 0 ? byPawn : b.Cell.Work.naturalPriority.CompareTo(a.Cell.Work.naturalPriority);
            });
        }
    }

    /// <summary>What the marks and letters in the Work tab mean.</summary>
    internal sealed class LegendWindow : FlatWindow
    {
        private const float SampleWidth = 64f;
        private Vector2 _scroll;
        private float _height;

        public LegendWindow()
        {
            draggable = true;
            preventCameraMotion = false;
        }

        protected override string Title => "AWS_Legend".Translate();
        protected override Vector2 NormalSize => new Vector2(580f, 540f);

        protected override void DrawBody(Rect rect)
        {
            rect = rect.ContractedBy(12f, 6f);
            bool scrolls = _height > rect.height;
            var view = new Rect(0f, 0f, rect.width - (scrolls ? 18f : 0f), Mathf.Max(_height, rect.height));
            Widgets.BeginScrollView(rect, ref _scroll, view);
            float y = 0f;
            Row(view.width, ref y, "AWS_LegendNumbers".Translate(), DrawNumbers);
            Row(view.width, ref y, "AWS_LegendMain".Translate(), sample => DrawMark(sample, RoleAssignmentTag.CoverageOwner));
            Row(view.width, ref y, "AWS_LegendHelper".Translate(), sample => DrawMark(sample, RoleAssignmentTag.DemandFill));
            Row(view.width, ref y, "AWS_LegendPin".Translate(), sample => DrawMark(sample, RoleAssignmentTag.Pinned));
            Row(view.width, ref y, "AWS_LegendActive".Translate(), sample =>
            {
                Widgets.DrawBoxSolid(sample, FlatUi.RowShade);
                WorkCellMarks.DrawActive(sample);
            });
            Row(view.width, ref y, "AWS_LegendIncluded".Translate(), sample => WorkCellMarks.DrawColonistButton(sample, excluded: false));
            Row(view.width, ref y, "AWS_LegendExcluded".Translate(), sample => WorkCellMarks.DrawColonistButton(sample, excluded: true));
            Row(view.width, ref y, "AWS_LegendWhy".Translate(), sample => FlatUi.Label(sample, "?", FlatUi.Accent, TextAnchor.MiddleCenter));
            _height = y;
            Widgets.EndScrollView();
        }

        private static void Row(float width, ref float y, string text, Action<Rect> drawSample)
        {
            float textWidth = width - SampleWidth - 12f;
            float height = Mathf.Max(25f, Text.CalcHeight(text, textWidth)) + 16f;
            drawSample(new Rect(Mathf.Floor((SampleWidth - 25f) * 0.5f), y + Mathf.Floor((height - 25f) * 0.5f), 25f, 25f));
            FlatUi.Label(new Rect(SampleWidth + 12f, y, textWidth, height), text, FlatUi.MainText, TextAnchor.MiddleLeft);
            y += height;
            Widgets.DrawBoxSolid(new Rect(0f, y, width, 1f), FlatUi.Divider);
            y += 1f;
        }

        private static void DrawMark(Rect sample, RoleAssignmentTag mark)
        {
            Widgets.DrawBoxSolid(sample, FlatUi.ButtonFill);
            WorkCellMarks.DrawRole(sample, mark);
        }

        private static void DrawNumbers(Rect sample)
        {
            int lowest = Mathf.Max(4, AutoWorkSchedulerMod.Settings.maxPriority);
            int[] shown = { 1, (lowest + 1) / 2, lowest };
            for (int i = 0; i < shown.Length; i++)
            {
                var spot = new Rect(sample.center.x + ((i - 1) * 20f) - 10f, sample.y, 20f, sample.height);
                FlatUi.Label(spot, shown[i].ToString(), WidgetsWork.ColorOfPriority(shown[i]), TextAnchor.MiddleCenter);
            }
        }
    }
}