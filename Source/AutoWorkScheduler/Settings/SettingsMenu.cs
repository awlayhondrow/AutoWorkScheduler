using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Draws the mod settings window: sections on the left, the chosen section on the right.</summary>
    internal sealed class SettingsMenu
    {
        private enum Section { General, Jobs, Learning, Accessibility, Advanced }

        private static float NavWidth => FlatUi.Scaled(150f);
        private const float Gap = 16f;
        private const float RowPadding = 9f;
        private static float ButtonHeight => FlatUi.Scaled(30f);
        private static float JobRowHeight => FlatUi.Scaled(34f);

        private Section _section = Section.General;
        private Vector2 _pageScroll;
        private Vector2 _jobScroll;
        private float _pageHeight;
        private string _search = string.Empty;

        // Set for the duration of one Draw call.
        private AutoWorkSchedulerSettings _settings;
        private MapComponent_AutoWorkScheduler _comp;
        private Dictionary<WorkTypeDef, float> _suggestions;

        public void Draw(Rect inRect, AutoWorkSchedulerSettings settings)
        {
            using ModernFont.Scope font = ModernFont.Use();
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            Text.Font = FlatUi.BodyFont;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            FlatUi.Rounded(inRect, FlatUi.Window);
            inRect = inRect.ContractedBy(12f);

            _settings = settings;
            _comp = Current.ProgramState == ProgramState.Playing
                ? Find.CurrentMap?.GetComponent<MapComponent_AutoWorkScheduler>()
                : null;
            _suggestions = AutoWorkSchedulerMod.FindWeightSuggestions(_comp);

            DrawNavigation(new Rect(inRect.x, inRect.y, NavWidth, inRect.height));

            var page = new Rect(inRect.x + NavWidth + Gap, inRect.y, inRect.width - NavWidth - Gap, inRect.height);
            if (_section == Section.Jobs)
                DrawJobs(page);
            else
                DrawScrollingPage(page);

            GUI.color = prevColor;
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
        }

        // --- Sections ---

        private void DrawNavigation(Rect rect)
        {
            float y = rect.y;
            NavButton(rect, ref y, Section.General, "AWS_SectionGeneral".Translate());
            NavButton(rect, ref y, Section.Jobs, _suggestions.Count > 0
                ? "AWS_SectionJobsCount".Translate(_suggestions.Count)
                : "AWS_SectionJobs".Translate());
            NavButton(rect, ref y, Section.Learning, "AWS_SectionLearning".Translate());
            NavButton(rect, ref y, Section.Accessibility, "AWS_SectionAccessibility".Translate());
            NavButton(rect, ref y, Section.Advanced, "AWS_SectionAdvanced".Translate());
        }

        private void NavButton(Rect column, ref float y, Section section, string label)
        {
            float height = Mathf.Max(36f, Text.CalcHeight(label, column.width - 28f) + 14f);
            var rect = new Rect(column.x, y, column.width, height);
            if (FlatUi.Option(rect, label, _section == section, leftAligned: true))
            {
                _section = section;
                _pageScroll = Vector2.zero;
            }
            y += height + 6f;
        }

        private void DrawScrollingPage(Rect outRect)
        {
            bool scrolls = _pageHeight > outRect.height;
            var view = new Rect(0f, 0f, outRect.width - (scrolls ? 18f : 0f), Mathf.Max(_pageHeight, outRect.height));
            Widgets.BeginScrollView(outRect, ref _pageScroll, view);
            float width = view.width;
            float y = 0f;
            switch (_section)
            {
                case Section.General: DrawGeneral(width, ref y); break;
                case Section.Learning: DrawLearning(width, ref y); break;
                case Section.Accessibility: DrawAccessibility(width, ref y); break;
                case Section.Advanced: DrawAdvanced(width, ref y); break;
            }
            _pageHeight = y;
            Widgets.EndScrollView();
        }

        private void DrawGeneral(float width, ref float y)
        {
            AutoWorkSchedulerSettings s = _settings;

            UpdateSpeed speed = UpdateSpeed.Find(s.recalcIntervalTicks, s.emergencyPollTicks, s.hysteresisMargin);
            Rect speedRect = Row(width, ref y, "AWS_Speed".Translate(), speed != null ? "AWS_SpeedDesc".Translate() : "AWS_SpeedCustom".Translate(), FlatUi.Scaled(360f));
            Choices(speedRect, UpdateSpeed.All.Length, i => UpdateSpeed.All[i].LabelKey.Translate(), i => UpdateSpeed.All[i] == speed, i =>
            {
                s.recalcIntervalTicks = UpdateSpeed.All[i].RecalcTicks;
                s.emergencyPollTicks = UpdateSpeed.All[i].EmergencyTicks;
                s.hysteresisMargin = UpdateSpeed.All[i].Margin;
            });

            Rect numbersRect = Row(width, ref y, "AWS_Numbers".Translate(), "AWS_NumbersDesc".Translate(), FlatUi.Scaled(360f));
            Choices(numbersRect, 6, i => "1-" + (i + 4), i => s.maxPriority == i + 4, i => s.maxPriority = i + 4);

            Rect expertsRect = Row(width, ref y, "AWS_Experts".Translate(), "AWS_ExpertsDesc".Translate(), FlatUi.Scaled(360f));
            Choices(expertsRect, 3, i => ExpertLabel((SpecialistProtectionMode)i), i => (int)s.specialistProtection == i,
                i => s.specialistProtection = (SpecialistProtectionMode)i);

            Toggle(width, ref y, "AWS_MainWorker".Translate(), "AWS_MainWorkerDesc".Translate(), ref s.guaranteeRoleCoverage);

            bool canRestore = _comp != null && _comp.HasOriginalPriorities;
            string restoreInfo = _comp == null ? "AWS_NeedsColony".Translate()
                : canRestore ? "AWS_RestoreDesc".Translate()
                : "AWS_RestoreNothing".Translate();
            MapComponent_AutoWorkScheduler comp = _comp;
            ActionRow(width, ref y, "AWS_Restore".Translate(), restoreInfo, "AWS_RestoreButton".Translate(), canRestore,
                "AWS_RestoreConfirm".Translate(), () => comp.RestoreOriginalPriorities());

            ActionRow(width, ref y, "AWS_ResetSettings".Translate(), "AWS_ResetSettingsDesc".Translate(), "AWS_ResetButton".Translate(), true,
                "AWS_ResetSettingsConfirm".Translate(), s.ResetAllDefaults);
        }

        private static string ExpertLabel(SpecialistProtectionMode mode)
        {
            switch (mode)
            {
                case SpecialistProtectionMode.Off: return "AWS_ExpertsOff".Translate();
                case SpecialistProtectionMode.Strict: return "AWS_ExpertsStrict".Translate();
                default: return "AWS_ExpertsNormal".Translate();
            }
        }

        private void DrawLearning(float width, ref float y)
        {
            AutoWorkSchedulerSettings s = _settings;
            Toggle(width, ref y, "AWS_Learn".Translate(), "AWS_LearnDesc".Translate(), ref s.pinLearningEnabled);

            if (s.pinLearningEnabled)
            {
                SliderRow(width, ref y, "AWS_LearnStrength".Translate(), "AWS_LearnStrengthDesc".Translate(),
                    s.pinLearningStrength.ToStringPercent(), s.pinLearningStrength, 0.25f, 2.50f,
                    v => s.pinLearningStrength = Mathf.Clamp((float)Math.Round(v * 20f) / 20f, 0.25f, 2.50f));

                bool before = s.showWeightSuggestions;
                Toggle(width, ref y, "AWS_Suggest".Translate(), "AWS_SuggestDesc".Translate(), ref s.showWeightSuggestions);
                if (!before && s.showWeightSuggestions)
                {
                    s.suggestionDismissCount = 0;
                    s.dismissedSuggestionSnapshots?.Clear();
                }
            }

            MapComponent_AutoWorkScheduler comp = _comp;
            int learned = comp?.LearnedCount ?? 0;
            string info = comp == null ? "AWS_NeedsColony".Translate()
                : learned > 0 ? "AWS_ForgetDesc".Translate(learned)
                : "AWS_ForgetNothing".Translate();
            ActionRow(width, ref y, "AWS_Forget".Translate(), info, "AWS_ForgetButton".Translate(), learned > 0,
                "AWS_ForgetConfirm".Translate(learned), () =>
                {
                    comp.ResetLearnedWeights();
                    RunPassIfOn(comp);
                    Messages.Message("AWS_ForgetDone".Translate(), MessageTypeDefOf.TaskCompletion, false);
                });
        }

        private void DrawAccessibility(float width, ref float y)
        {
            AutoWorkSchedulerSettings s = _settings;
            Toggle(width, ref y, "AWS_ColorSafe".Translate(), "AWS_ColorSafeDesc".Translate(), ref s.colorSafeNumbers);
            DrawNumberSample(width, ref y);
            Toggle(width, ref y, "AWS_LargerText".Translate(), "AWS_LargerTextDesc".Translate(), ref s.largerText);
            if (ModernFont.Available) Toggle(width, ref y, "AWS_ModernFont".Translate(), "AWS_ModernFontDesc".Translate(), ref s.modernFont);
            Toggle(width, ref y, "AWS_LessMotion".Translate(), "AWS_LessMotionDesc".Translate(), ref s.reducedMotion);
        }

        /// <summary>The priority numbers in the colors the Work tab uses now.</summary>
        private void DrawNumberSample(float width, ref float y)
        {
            float height = FlatUi.Scaled(30f);
            int lowest = Mathf.Max(4, _settings.maxPriority);
            for (int i = 1; i <= lowest; i++)
                FlatUi.Label(new Rect((i - 1) * height, y, height, height), i.ToString(), WidgetsWork.ColorOfPriority(i), TextAnchor.MiddleCenter);
            y += height;
            Widgets.DrawBoxSolid(new Rect(0f, y, width, 1f), FlatUi.Divider);
            y += 1f;
        }

        private void DrawAdvanced(float width, ref float y)
        {
            AutoWorkSchedulerSettings s = _settings;
            Paragraph(width, ref y, "AWS_AdvancedIntro".Translate());

            SliderRow(width, ref y, "AWS_Recalc".Translate(), "AWS_RecalcDesc".Translate(),
                "AWS_Seconds".Translate((s.recalcIntervalTicks / 60f).ToString("F1")), s.recalcIntervalTicks, 100f, 5000f,
                v => s.recalcIntervalTicks = Mathf.Clamp(Mathf.RoundToInt(v / 50f) * 50, 100, 5000));

            SliderRow(width, ref y, "AWS_Emergency".Translate(), "AWS_EmergencyDesc".Translate(),
                "AWS_Seconds".Translate((s.emergencyPollTicks / 60f).ToString("F1")), s.emergencyPollTicks, 30f, 600f,
                v => s.emergencyPollTicks = Mathf.Clamp(Mathf.RoundToInt(v / 10f) * 10, 30, 600));

            SliderRow(width, ref y, "AWS_Steady".Translate(), "AWS_SteadyDesc".Translate(),
                (s.hysteresisMargin - 1f).ToStringPercent(), s.hysteresisMargin, 1.00f, 1.60f,
                v => s.hysteresisMargin = Mathf.Clamp((float)Math.Round(v * 20f) / 20f, 1.00f, 1.60f));

            string time = _comp == null ? "AWS_NeedsColony".Translate()
                : !_comp.HasUpdateTime ? "AWS_UpdateTimeNone".Translate()
                : "AWS_UpdateTimeDesc".Translate(_comp.LastPassMs.ToString("F1"), _comp.AvgPassMs.ToString("F1"));
            Row(width, ref y, "AWS_UpdateTime".Translate(), time, 0f);
        }

        // --- Job importance ---

        private void DrawJobs(Rect rect)
        {
            AutoWorkSchedulerSettings s = _settings;
            float y = 0f;
            GUI.BeginGroup(rect);
            string intro = "AWS_JobsIntro".Translate();
            if (s.guaranteeRoleCoverage) intro += " " + "AWS_JobsZero".Translate();
            Paragraph(rect.width, ref y, intro);

            string searchLabel = "AWS_Search".Translate();
            string resetLabel = "AWS_JobsReset".Translate();
            float labelWidth = Text.CalcSize(searchLabel).x + 8f;
            float resetWidth = Text.CalcSize(resetLabel).x + 28f;
            FlatUi.Label(new Rect(0f, y, labelWidth, ButtonHeight), searchLabel, FlatUi.MainText, TextAnchor.MiddleLeft);
            var searchRect = new Rect(labelWidth, y, rect.width - labelWidth - resetWidth - 10f, ButtonHeight);
            FlatUi.Card(searchRect, FlatUi.RowShade, FlatUi.WindowBorder);
            _search = Widgets.TextField(searchRect.ContractedBy(2f), _search);

            int changed = s.weightOverrides?.Count ?? 0;
            if (FlatUi.Button(new Rect(rect.width - resetWidth, y, resetWidth, ButtonHeight), resetLabel, changed > 0))
                Confirm("AWS_JobsResetConfirm".Translate(changed), resetLabel, s.ResetWeightOverrides);
            y += ButtonHeight + 8f;

            if (_suggestions.Count > 0) DrawSuggestionBanner(rect.width, ref y);

            List<WorkTypeDef> jobs = FindJobs();
            var outRect = new Rect(0f, y, rect.width, Mathf.Max(80f, rect.height - y));
            if (jobs.Count == 0)
            {
                FlatUi.Label(new Rect(0f, y, rect.width, 60f), "AWS_JobsNoMatch".Translate(), FlatUi.SoftText, TextAnchor.MiddleCenter);
            }
            else
            {
                Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
                var view = new Rect(0f, 0f, outRect.width - 18f, jobs.Count * JobRowHeight);
                Widgets.BeginScrollView(outRect, ref _jobScroll, view);
                for (int i = 0; i < jobs.Count; i++)
                {
                    profiles.TryGetValue(jobs[i], out WorkScheduleProfileDef profile);
                    DrawJobRow(new Rect(0f, i * JobRowHeight, view.width, JobRowHeight), jobs[i], profile, i % 2 == 1);
                }
                Widgets.EndScrollView();
            }
            GUI.EndGroup();
        }

        private List<WorkTypeDef> FindJobs()
        {
            string needle = _search?.Trim() ?? string.Empty;
            var jobs = new List<WorkTypeDef>();
            foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (work.defName == "Patient" || work.defName == "PatientBedRest" || WorkSplits.IsSwitchedOff(work, WorkProfileRegistry.GetProfile(work))) continue;
                if (needle.Length == 0
                    || (work.labelShort != null && work.labelShort.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    || work.defName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    jobs.Add(work);
            }
            return jobs;
        }

        private void DrawJobRow(Rect row, WorkTypeDef work, WorkScheduleProfileDef profile, bool shaded)
        {
            AutoWorkSchedulerSettings s = _settings;
            float weight = s.GetEffectiveWeight(work, profile);
            float normal = profile != null ? profile.baseWeight : 1.0f;
            bool isChanged = s.weightOverrides != null && s.weightOverrides.ContainsKey(work.defName);
            bool hasSuggestion = _suggestions.TryGetValue(work, out float suggested);

            Color background = hasSuggestion ? FlatUi.AccentFill : (shaded ? FlatUi.RowShade : FlatUi.Window);
            FlatUi.Rounded(row, background);

            float labelWidth = FlatUi.Scaled(180f);
            float valueWidth = FlatUi.Scaled(46f);
            float undoWidth = FlatUi.Scaled(76f);
            float suggestionWidth = FlatUi.Scaled(104f);
            float buttonHeight = FlatUi.Scaled(26f);
            float buttonY = row.y + ((row.height - buttonHeight) * 0.5f);

            Color textColor = hasSuggestion ? FlatUi.AccentText : (isChanged ? FlatUi.ChangedText : FlatUi.MainText);
            string name = string.IsNullOrEmpty(work.labelShort) ? work.defName : work.labelShort.CapitalizeFirst();
            FlatUi.Label(new Rect(row.x + 8f, row.y, labelWidth - 12f, row.height), name, textColor, TextAnchor.MiddleLeft, shrinkToFit: true);
            FlatUi.Label(new Rect(row.x + labelWidth, row.y, valueWidth, row.height), weight.ToString("F2"), textColor, TextAnchor.MiddleLeft);
            TooltipHandler.TipRegion(new Rect(row.x, row.y, labelWidth + valueWidth, row.height), "AWS_JobNormal".Translate(normal.ToString("F2")));

            // The slider keeps its width while it is dragged, so space for Undo is always reserved.
            float sliderX = row.x + labelWidth + valueWidth + 4f;
            float buttonsWidth = undoWidth + 10f + (hasSuggestion ? suggestionWidth + 6f : 0f);
            float next = FlatUi.Slider(new Rect(sliderX, row.y + ((row.height - 20f) * 0.5f), Mathf.Max(60f, row.xMax - sliderX - buttonsWidth), 20f), weight, 0f, 4.0f, background);
            float snapped = (float)Math.Round(next * 20f) / 20f;
            if (Math.Abs(snapped - weight) >= 0.049f)
                s.SetWeightOverride(work, profile, snapped);

            if (hasSuggestion)
            {
                var useRect = new Rect(row.xMax - undoWidth - 10f - suggestionWidth, buttonY, suggestionWidth, buttonHeight);
                if (FlatUi.Button(useRect, "AWS_SuggestionUse".Translate(suggested.ToString("F2"))))
                {
                    s.SetWeightOverride(work, profile, suggested);
                    _comp.ClearLearnedJobWeight(work);
                    s.suggestionDismissCount = 0;
                    s.dismissedSuggestionSnapshots?.Remove(work.defName);
                    RunPassIfOn(_comp);
                }
                TooltipHandler.TipRegion(useRect, "AWS_SuggestionUseTip".Translate(weight.ToString("F2"), suggested.ToString("F2")));
            }

            if (isChanged)
            {
                var undoRect = new Rect(row.xMax - undoWidth - 4f, buttonY, undoWidth, buttonHeight);
                if (FlatUi.Button(undoRect, "AWS_JobUndo".Translate()))
                    s.weightOverrides.Remove(work.defName);
                TooltipHandler.TipRegion(undoRect, "AWS_JobUndoTip".Translate(normal.ToString("F2")));
            }
        }

        private void DrawSuggestionBanner(float width, ref float y)
        {
            AutoWorkSchedulerSettings s = _settings;
            string useAll = "AWS_SuggestionsUseAll".Translate();
            string notNow = "AWS_SuggestionsNotNow".Translate();
            string never = "AWS_SuggestionsNever".Translate();
            bool offerNever = s.suggestionDismissCount >= 2;
            float useW = Text.CalcSize(useAll).x + 24f;
            float notW = Text.CalcSize(notNow).x + 24f;
            float neverW = offerNever ? Text.CalcSize(never).x + 24f : 0f;

            string text = "AWS_SuggestionsReady".Translate(_suggestions.Count);
            float textWidth = Mathf.Max(80f, width - useW - notW - neverW - 34f);
            float buttonHeight = FlatUi.Scaled(26f);
            float height = Mathf.Max(buttonHeight + 12f, Text.CalcHeight(text, textWidth) + 10f);
            var banner = new Rect(0f, y, width, height);
            FlatUi.Card(banner, FlatUi.AccentFill, FlatUi.Accent);
            FlatUi.Label(new Rect(10f, y, textWidth, height), text, FlatUi.AccentText, TextAnchor.MiddleLeft);

            float buttonY = y + ((height - buttonHeight) * 0.5f);
            float x = width - 6f - useW - notW - (offerNever ? neverW + 6f : 0f) - 6f;
            if (FlatUi.Button(new Rect(x, buttonY, useW, buttonHeight), useAll)) UseAllSuggestions();
            x += useW + 6f;
            if (FlatUi.Button(new Rect(x, buttonY, notW, buttonHeight), notNow))
            {
                s.suggestionDismissCount++;
                if (s.dismissedSuggestionSnapshots == null) s.dismissedSuggestionSnapshots = new Dictionary<string, float>();
                foreach (WorkTypeDef work in _suggestions.Keys)
                    s.dismissedSuggestionSnapshots[work.defName] = _comp.GetLearnedJobMultiplier(work);
            }
            x += notW + 6f;
            if (offerNever && FlatUi.Button(new Rect(x, buttonY, neverW, buttonHeight), never))
            {
                s.showWeightSuggestions = false;
                Messages.Message("AWS_SuggestionsDisabled".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }
            y += height + 8f;
        }

        private void UseAllSuggestions()
        {
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = WorkProfileRegistry.GetAll();
            foreach (KeyValuePair<WorkTypeDef, float> suggestion in _suggestions)
            {
                profiles.TryGetValue(suggestion.Key, out WorkScheduleProfileDef profile);
                _settings.SetWeightOverride(suggestion.Key, profile, suggestion.Value);
                _comp.ClearLearnedJobWeight(suggestion.Key);
            }
            _settings.suggestionDismissCount = 0;
            _settings.dismissedSuggestionSnapshots?.Clear();
            RunPassIfOn(_comp);
            Messages.Message("AWS_SuggestionsApplied".Translate(_suggestions.Count), MessageTypeDefOf.TaskCompletion, false);
        }

        // --- Building blocks ---

        /// <summary>Title and description on the left. Returns the space for the control on the right.</summary>
        private static Rect Row(float width, ref float y, string title, string description, float controlWidth, float controlHeight = 0f)
        {
            if (controlHeight <= 0f) controlHeight = ButtonHeight;
            float textWidth = width - controlWidth - Gap;
            float titleHeight = Text.CalcHeight(title, textWidth);
            float descriptionHeight = Text.CalcHeight(description, textWidth);
            float height = Mathf.Max(titleHeight + descriptionHeight, controlHeight) + (RowPadding * 2f);

            FlatUi.Label(new Rect(0f, y + RowPadding, textWidth, titleHeight), title, FlatUi.MainText);
            FlatUi.Label(new Rect(0f, y + RowPadding + titleHeight, textWidth, descriptionHeight), description, FlatUi.SoftText);

            var control = new Rect(width - controlWidth, y + ((height - controlHeight) * 0.5f), controlWidth, controlHeight);
            y += height;
            Widgets.DrawBoxSolid(new Rect(0f, y, width, 1f), FlatUi.Divider);
            y += 1f;
            return control;
        }

        private static void Paragraph(float width, ref float y, string text)
        {
            float height = Text.CalcHeight(text, width);
            FlatUi.Label(new Rect(0f, y, width, height), text, FlatUi.SoftText);
            y += height + 8f;
        }

        private static void Toggle(float width, ref float y, string title, string description, ref bool value)
        {
            float top = y;
            Rect control = Row(width, ref y, title, description, FlatUi.Scaled(56f) + 44f, 24f);
            var row = new Rect(0f, top, width, y - top - 1f);
            string state = (value ? "AWS_On" : "AWS_Off").Translate();
            FlatUi.Label(new Rect(control.x, control.y - 6f, control.width - 52f, control.height + 12f), state, value ? FlatUi.MainText : FlatUi.SoftText, TextAnchor.MiddleRight, shrinkToFit: true);
            FlatUi.Switch(new Rect(control.xMax - 44f, control.y, 44f, control.height), value);
            // The whole row can be clicked, not only the switch.
            if (FlatUi.Clicked(row)) value = !value;
        }

        /// <summary>Choices side by side.</summary>
        private static void Choices(Rect rect, int count, Func<int, string> label, Func<int, bool> isChosen, Action<int> choose)
        {
            const float gap = 4f;
            float buttonWidth = (rect.width - (gap * (count - 1))) / count;
            for (int i = 0; i < count; i++)
            {
                var button = new Rect(rect.x + (i * (buttonWidth + gap)), rect.y, buttonWidth, rect.height);
                if (FlatUi.Option(button, label(i), isChosen(i))) choose(i);
            }
        }

        private static void SliderRow(float width, ref float y, string title, string description, string shownValue,
            float value, float min, float max, Action<float> changed)
        {
            float textHeight = Text.LineHeight;
            Rect control = Row(width, ref y, title, description, FlatUi.Scaled(300f), textHeight + 24f);
            // Larger text is a little taller than a line, so it may reach into the space around it.
            FlatUi.Label(new Rect(control.x, control.y - 4f, control.width, textHeight + 6f), shownValue, FlatUi.MainText, TextAnchor.UpperCenter);
            float next = FlatUi.Slider(new Rect(control.x, control.y + textHeight + 2f, control.width, 20f), value, min, max, FlatUi.Window);
            if (Math.Abs(next - value) > 0.0001f) changed(next);
        }

        /// <summary>A button that throws something away. It always asks first.</summary>
        private static void ActionRow(float width, ref float y, string title, string description, string button, bool enabled, string question, Action action)
        {
            float buttonWidth = Mathf.Max(120f, Text.CalcSize(button).x + 28f);
            Rect control = Row(width, ref y, title, description, buttonWidth);
            if (FlatUi.Button(control, button, enabled))
                Confirm(question, button, action);
        }

        internal static void Confirm(string question, string button, Action action) =>
            Find.WindowStack.Add(new ConfirmWindow(question, button, action));

        private static void RunPassIfOn(MapComponent_AutoWorkScheduler comp)
        {
            if (comp.schedulerEnabled) comp.RunSchedulePass(ignoreHysteresis: true);
        }
    }
}
