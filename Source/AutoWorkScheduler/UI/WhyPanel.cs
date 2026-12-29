using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Under the Work tab: what the icons mean, and why the box under the mouse has its number.</summary>
    internal static class WhyPanel
    {
        private const float Gap = 4f;
        private const float LegendHeight = 24f;
        private const float LineHeight = 24f;
        private const float CardPadding = 4f;
        private const float CardHeight = (LineHeight * 3f) + (CardPadding * 2f);

        /// <summary>The same for both text sizes, because the game sizes the table only once.</summary>
        public const float Height = Gap + LegendHeight + CardHeight;

        private static readonly List<Reason> AboutColonist = new List<Reason>(8);
        private static readonly List<Reason> AboutJob = new List<Reason>(8);
        private static Pawn _pawn;
        private static WorkTypeDef _work;

        // What the cached text was made for.
        private static (Pawn pawn, WorkTypeDef work, int priority, bool pinned, bool auto, bool manual, int version, float width, bool modern) _shownFor;
        private static string _title;
        private static string _colonistText;
        private static string _jobText;

        public static void ClearHover()
        {
            _pawn = null;
            _work = null;
        }

        public static void Hover(Pawn pawn, WorkTypeDef work)
        {
            _pawn = pawn;
            _work = work;
        }

        public static void Draw(Rect rect, MapComponent_AutoWorkScheduler comp)
        {
            using ModernFont.Scope font = ModernFont.Use();
            GameFont prevFont = Text.Font;
            Text.Font = FlatUi.BodyFont;
            DrawLegend(new Rect(rect.x, rect.y + Gap, rect.width, LegendHeight));
            if (Event.current.type == EventType.Repaint)
                DrawCard(new Rect(rect.x, rect.yMax - CardHeight, rect.width, CardHeight), comp);
            Text.Font = prevFont;
        }

        private static void DrawLegend(Rect row)
        {
            float x = row.x + 4f;
            LegendItem(ref x, row, WorkTabIcons.MainWorker, FlatUi.MainWorkerMark, "AWS_MarkMain".Translate());
            LegendItem(ref x, row, WorkTabIcons.Helper, FlatUi.HelperMark, "AWS_MarkHelper".Translate());
            LegendItem(ref x, row, WorkTabIcons.Pinned, FlatUi.MainWorkerMark, "AWS_MarkPinned".Translate());
            LegendItem(ref x, row, WorkTabIcons.Auto, FlatUi.SoftText, "AWS_MarkAuto".Translate());
            LegendItem(ref x, row, WorkTabIcons.Manual, FlatUi.SoftText, "AWS_MarkManual".Translate());

            var items = new Rect(row.x, row.y, Mathf.Min(row.width, x - row.x), row.height);
            TooltipHandler.TipRegion(items, "AWS_LegendTip".Translate());
            if (FlatUi.Clicked(items)) WorkTabHeader.OpenOrClose(() => new LegendWindow());
        }

        private static void LegendItem(ref float x, Rect row, Texture2D icon, Color color, string label)
        {
            const float size = 14f;
            FlatUi.Icon(new Rect(x, row.y + ((row.height - size) * 0.5f), size, size), icon, color);
            float width = Text.CalcSize(label).x + 2f;
            DrawLine(new Rect(x + size + 5f, row.y, width, row.height), label, FlatUi.SoftText);
            x += size + 5f + width + 16f;
        }

        private static void DrawCard(Rect card, MapComponent_AutoWorkScheduler comp)
        {
            FlatUi.Card(card, FlatUi.PanelFill, FlatUi.WindowBorder);
            Rect inner = card.ContractedBy(12f, CardPadding);
            if (_pawn == null)
            {
                DrawLine(inner, "AWS_WhyHint".Translate(), FlatUi.SoftText);
                return;
            }

            UpdateText(comp, inner.width);
            DrawLine(new Rect(inner.x, inner.y, inner.width, LineHeight), _title, FlatUi.MainText);
            DrawLine(new Rect(inner.x, inner.y + LineHeight, inner.width, LineHeight), _colonistText, FlatUi.SoftText);
            DrawLine(new Rect(inner.x, inner.y + (LineHeight * 2f), inner.width, LineHeight), _jobText, FlatUi.SoftText);
        }

        // Larger text is a little taller than a line, so it may reach into the space around it.
        private static void DrawLine(Rect rect, string text, Color color) =>
            FlatUi.Label(new Rect(rect.x, rect.y - 3f, rect.width, rect.height + 6f), text, color, TextAnchor.MiddleLeft, shrinkToFit: true);

        private static void UpdateText(MapComponent_AutoWorkScheduler comp, float width)
        {
            int priority = _pawn.workSettings.GetPriority(_work);
            var key = (_pawn, _work, priority, comp.IsPinned(_pawn, _work), comp.schedulerEnabled, comp.IsPawnExcluded(_pawn), comp.DataVersion, width, ModernFont.Active);
            if (key.Equals(_shownFor)) return;
            _shownFor = key;

            string job = MapComponent_AutoWorkScheduler.JobName(_work);
            string name = _pawn.LabelShortCap;
            if (_pawn.WorkTypeIsDisabled(_work))
            {
                _title = "AWS_WhyTitleNone".Translate(name, job);
                _colonistText = "AWS_WhyIncapable".Translate();
                _jobText = string.Empty;
                return;
            }

            _title = priority > 0 ? "AWS_WhyTitle".Translate(name, job, priority) : "AWS_WhyTitleNone".Translate(name, job);
            comp.Explain(_pawn, _work, AboutColonist, AboutJob);
            _colonistText = Join(AboutColonist, width);
            _jobText = Join(AboutJob, width);
        }

        /// <summary>As many whole sentences as fit on one line. The most important ones come first.</summary>
        private static string Join(List<Reason> reasons, float width)
        {
            GameFont prevFont = Text.Font;
            Text.Font = GameFont.Small;
            string line = string.Empty;
            for (int i = 0; i < reasons.Count; i++)
            {
                string sentence = Translate(reasons[i]);
                string longer = i == 0 ? sentence : line + " " + sentence;
                if (i > 0 && Text.CalcSize(longer).x > width) continue;
                line = longer;
            }
            Text.Font = prevFont;
            return line;
        }

        internal static string Translate(Reason reason)
        {
            var values = new NamedArgument[reason.Values.Length];
            for (int i = 0; i < values.Length; i++) values[i] = reason.Values[i];
            return reason.Key.Translate(values);
        }
    }
}
