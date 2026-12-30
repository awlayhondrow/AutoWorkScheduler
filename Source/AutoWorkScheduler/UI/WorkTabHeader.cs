using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>The mod's bar above the Work tab: buttons and what needs attention.</summary>
    internal static class WorkTabHeader
    {
        private const float BarHeight = 40f;
        private const float AlertsHeight = 32f;
        private const float Gap = 4f;

        /// <summary>The same for both text sizes, because the game sizes the table only once.</summary>
        public const float Height = BarHeight + Gap + AlertsHeight + Gap;

        private const float AlertRefreshSeconds = 2f;

        private struct AlertChip
        {
            public string Key;
            public string Text;
            public float Width;
            public bool Urgent;
        }

        private static readonly List<AlertChip> Chips = new List<AlertChip>(16);
        private static string _alertsTip;
        private static MapComponent_AutoWorkScheduler _chipsComp;
        private static int _chipsVersion = -1;
        private static GameFont _chipsFont;
        private static bool _chipsModern;
        private static float _nextRefresh;

        private static int _suggestions;
        private static int _suggestionFrame = -100;

        public static void Draw(Rect rect, MapComponent_AutoWorkScheduler comp)
        {
            using ModernFont.Scope font = ModernFont.Use();
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            Text.Font = FlatUi.BodyFont;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            DrawBar(new Rect(rect.x, rect.y, rect.width, BarHeight), comp);
            DrawAlerts(new Rect(rect.x, rect.y + BarHeight + Gap, rect.width, AlertsHeight), comp);

            GUI.color = prevColor;
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
        }

        private static void DrawBar(Rect bar, MapComponent_AutoWorkScheduler comp)
        {
            FlatUi.Card(bar, FlatUi.Window, FlatUi.WindowBorder);

            if (Time.frameCount - _suggestionFrame >= 60)
            {
                _suggestionFrame = Time.frameCount;
                _suggestions = AutoWorkSchedulerMod.FindWeightSuggestions(comp).Count;
            }

            float left = bar.x + 6f;
            string autoLabel = (comp.schedulerEnabled ? "AWS_AutoOn" : "AWS_AutoOff").Translate();
            Rect auto = PlaceLeft(ref left, bar, autoLabel);
            if (FlatUi.IconButton(auto, comp.schedulerEnabled ? WorkTabIcons.Check : WorkTabIcons.Manual, autoLabel, on: comp.schedulerEnabled))
            {
                comp.schedulerEnabled = !comp.schedulerEnabled;
                if (comp.schedulerEnabled) comp.RunSchedulePass(ignoreHysteresis: false);
            }
            TooltipHandler.TipRegion(auto, "AWS_AutoTip".Translate());

            string updateLabel = "AWS_UpdateNow".Translate();
            Rect update = PlaceLeft(ref left, bar, updateLabel);
            if (FlatUi.IconButton(update, WorkTabIcons.Update, updateLabel)) comp.RunSchedulePass(ignoreHysteresis: true);
            TooltipHandler.TipRegion(update, "AWS_UpdateNowTip".Translate());

            string settingsLabel = _suggestions > 0 ? "AWS_SettingsCount".Translate(_suggestions) : "AWS_Settings".Translate();
            string pinsLabel = "AWS_Pins".Translate(comp.PinnedCount);
            string weakLabel = "AWS_Weak".Translate();
            string changesLabel = "AWS_Changes".Translate();

            // In a narrow tab, or with long words, these four show only their icon.
            float right = bar.xMax - 6f;
            float needed = FlatUi.IconButtonWidth(settingsLabel) + FlatUi.IconButtonWidth(pinsLabel) + FlatUi.IconButtonWidth(weakLabel) + FlatUi.IconButtonWidth(changesLabel) + 24f;
            if (Prefs.DevMode) needed += FlatUi.IconButtonWidth(ScoresLabel) + 6f;
            bool small = needed > right - left;

            if (BarButton(ref right, bar, WorkTabIcons.Settings, settingsLabel, _suggestions > 0 ? "AWS_SettingsCountTip".Translate(_suggestions) : "AWS_SettingsTip".Translate(), small, highlighted: _suggestions > 0))
                Find.WindowStack.Add(new SettingsWindow());
            if (BarButton(ref right, bar, WorkTabIcons.Pinned, pinsLabel, "AWS_PinsTip".Translate(), small)) OpenOrClose(() => new PinsWindow());
            if (BarButton(ref right, bar, WorkTabIcons.Warning, weakLabel, "AWS_WeakTip".Translate(), small)) OpenOrClose(() => new WeakSpotsWindow());
            if (BarButton(ref right, bar, WorkTabIcons.Changes, changesLabel, "AWS_ChangesTip".Translate(), small)) OpenOrClose(() => new ChangesWindow());

            if (Prefs.DevMode)
            {
                Rect scores = PlaceRight(ref right, bar, FlatUi.IconButtonWidth(ScoresLabel));
                if (FlatUi.Button(scores, ScoresLabel))
                {
                    comp.PreviewSchedule();
                    Find.WindowStack.Add(new Dialog_WorkScoreInspector(comp));
                }
                TooltipHandler.TipRegion(scores, $"Dev Mode: Open Live Score Inspector (last pass {comp.LastPassMs:F2} ms).");
            }
        }

        private static Rect PlaceLeft(ref float left, Rect bar, string label)
        {
            var rect = new Rect(left, bar.y + 5f, FlatUi.IconButtonWidth(label), bar.height - 10f);
            left = rect.xMax + 6f;
            return rect;
        }

        private const string ScoresLabel = "Scores";

        private static bool BarButton(ref float right, Rect bar, Texture2D icon, string label, string tip, bool small, bool highlighted = false)
        {
            Rect rect = PlaceRight(ref right, bar, small ? bar.height - 6f : FlatUi.IconButtonWidth(label));
            TooltipHandler.TipRegion(rect, small ? label + "\n\n" + tip : tip);
            return small ? FlatUi.SmallIconButton(rect, icon, highlighted) : FlatUi.IconButton(rect, icon, label, highlighted);
        }

        private static Rect PlaceRight(ref float right, Rect bar, float width)
        {
            var rect = new Rect(right - width, bar.y + 5f, width, bar.height - 10f);
            right = rect.x - 6f;
            return rect;
        }

        internal static void OpenOrClose<T>(Func<T> create) where T : Window
        {
            T open = Find.WindowStack.WindowOfType<T>();
            if (open != null) open.Close();
            else Find.WindowStack.Add(create());
        }

        // --- What needs attention ---

        private static void DrawAlerts(Rect row, MapComponent_AutoWorkScheduler comp)
        {
            if (Event.current.type == EventType.Repaint)
            {
                if (comp != _chipsComp) _nextRefresh = 0f;
                if (comp.AlertsNeedRefresh && Time.realtimeSinceStartup >= _nextRefresh)
                {
                    _nextRefresh = Time.realtimeSinceStartup + AlertRefreshSeconds;
                    comp.RefreshAlerts();
                }
                if (comp != _chipsComp || comp.DataVersion != _chipsVersion || Text.Font != _chipsFont || ModernFont.Active != _chipsModern) BuildChips(comp);
            }
            else if (comp != _chipsComp) return;

            FlatUi.Card(row, FlatUi.Window, FlatUi.WindowBorder);
            float x = row.x + 12f;
            float end = row.xMax - 6f;
            if (Chips.Count == 0)
            {
                FlatUi.Label(new Rect(x, row.y, end - x, row.height), "AWS_AlertsNone".Translate(), FlatUi.SoftText, TextAnchor.MiddleLeft, shrinkToFit: true);
                return;
            }

            string title = "AWS_AlertsTitle".Translate();
            float titleWidth = Text.CalcSize(title).x + 2f;
            FlatUi.Label(new Rect(x, row.y, titleWidth, row.height), title, FlatUi.SoftText, TextAnchor.MiddleLeft);
            x += titleWidth + 10f;
            TooltipHandler.TipRegion(new Rect(row.x, row.y, x - row.x, row.height), _alertsTip);

            for (int i = 0; i < Chips.Count; i++)
            {
                AlertChip chip = Chips[i];
                int left = Chips.Count - i;
                string more = "AWS_AlertsMore".Translate(left);
                float moreWidth = Text.CalcSize(more).x + 4f;
                // Room must stay for "and 3 more", unless this is the last one.
                if (x + chip.Width + (left > 1 ? 6f + moreWidth : 0f) > end)
                {
                    var rest = new Rect(x, row.y, Mathf.Max(0f, end - x), row.height);
                    FlatUi.Label(rest, more, FlatUi.MainText, TextAnchor.MiddleLeft);
                    TooltipHandler.TipRegion(rest, _alertsTip);
                    break;
                }
                var spot = new Rect(x, row.y + 2f, chip.Width, row.height - 4f);
                string tip = "AWS_AlertsClick".Translate();
                if (chip.Key == "AWS_AlertUnfinishedCrops") tip = "AWS_EarlyHarvestTip".Translate() + "\n\n" + tip;
                TooltipHandler.TipRegion(spot, tip);
                if (FlatUi.Chip(spot, chip.Text, chip.Urgent))
                {
                    GoTo(comp.map, chip.Key);
                    return;
                }
                x += chip.Width + 6f;
            }
        }

        // The Work tab covers most of the map, so it closes.
        private static void GoTo(Map map, string alertKey)
        {
            if (ColonyAlertFinder.JumpToNext(map, alertKey))
            {
                if (Find.MainTabsRoot.OpenTab?.TabWindow is MainTabWindow_Work) Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            }
            else Messages.Message("AWS_AlertsGone".Translate(), MessageTypeDefOf.RejectInput, false);
        }

        private static void BuildChips(MapComponent_AutoWorkScheduler comp)
        {
            _chipsComp = comp;
            _chipsVersion = comp.DataVersion;
            _chipsFont = Text.Font;
            _chipsModern = ModernFont.Active;
            Chips.Clear();
            _alertsTip = "AWS_AlertsTip".Translate();
            IReadOnlyList<ColonyAlert> alerts = comp.Alerts;
            for (int i = 0; i < alerts.Count; i++)
            {
                string text = alerts[i].Key.Translate(alerts[i].Shown);
                if (alerts[i].Urgent) text = "! " + text;
                Chips.Add(new AlertChip { Key = alerts[i].Key, Text = text, Width = Text.CalcSize(text).x + 24f, Urgent = alerts[i].Urgent });
                _alertsTip += "\n" + text;
            }
        }
    }
}
