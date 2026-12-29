using System.Collections.Generic;
using System.Text;
using LudeonTK;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    public static class DebugActions_AutoWorkScheduler
    {
        [DebugAction("AutoWorkScheduler", "Open Live Score Inspector", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OpenInspector()
        {
            Map map = Find.CurrentMap;
            var comp = map?.GetComponent<MapComponent_AutoWorkScheduler>();
            if (comp != null) Find.WindowStack.Add(new Dialog_WorkScoreInspector(comp));
        }
    }

    public class Dialog_WorkScoreInspector : Window
    {
        private readonly MapComponent_AutoWorkScheduler _comp;
        private Pawn _selectedPawn;
        private bool _colonyView;
        private Vector2 _scrollPos;

        public override Vector2 InitialSize => new Vector2(980f, 640f);

        public Dialog_WorkScoreInspector(MapComponent_AutoWorkScheduler comp)
        {
            _comp = comp;
            doCloseX = true;
            draggable = true;
            resizeable = true;
            preventCameraMotion = false;

            if (_comp.LastSnapshot == null)
                _comp.PreviewSchedule();

            Pawn clicked = Find.Selector.SingleSelectedThing as Pawn;
            if (clicked != null && _comp.LastSnapshot?.PawnEntries.ContainsKey(clicked) == true)
                _selectedPawn = clicked;
            else if (_comp.LastSnapshot?.Colonists.Count > 0)
                _selectedPawn = _comp.LastSnapshot.Colonists[0];
        }

        public override void DoWindowContents(Rect inRect)
        {
            GameFont prevFont = Text.Font;
            Text.Font = GameFont.Small;

            WorkScoreSnapshot snap = _comp.LastSnapshot;
            AutoWorkSchedulerSettings s = AutoWorkSchedulerMod.Settings;

            // Toolbar
            float x = inRect.x;
            float y = inRect.y;
            float h = 28f;

            if (Widgets.ButtonText(new Rect(x, y, 145f, h), _colonyView ? "View: Colony Needs" : "View: Pawn Scores"))
            {
                _colonyView = !_colonyView;
                _scrollPos = Vector2.zero;
            }
            x += 152f;

            if (!_colonyView)
            {
                string pawnLabel = _selectedPawn != null ? $"Pawn: {_selectedPawn.LabelShortCap}" : "Select Pawn";
                if (Widgets.ButtonText(new Rect(x, y, 180f, h), pawnLabel) && snap != null)
                {
                    var opts = new List<FloatMenuOption>();
                    for (int i = 0; i < snap.Colonists.Count; i++)
                    {
                        Pawn p = snap.Colonists[i];
                        opts.Add(new FloatMenuOption(p.LabelShortCap, () => _selectedPawn = p));
                    }
                    if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
                }
                x += 188f;
            }

            if (Widgets.ButtonText(new Rect(x, y, 130f, h), "Run Pass (Now)"))
            {
                _comp.RunSchedulePass(ignoreHysteresis: true, captureSnapshot: true);
                snap = _comp.LastSnapshot;
            }
            x += 138f;

            if (Widgets.ButtonText(new Rect(x, y, 125f, h), $"Reset Learned ({_comp.LearnedCount})"))
            {
                _comp.ResetLearnedWeights();
                if (_comp.schedulerEnabled) _comp.RunSchedulePass(ignoreHysteresis: true, captureSnapshot: true);
                else _comp.PreviewSchedule();
                snap = _comp.LastSnapshot;
            }
            x += 132f;

            if (Widgets.ButtonText(new Rect(x, y, 115f, h), "Dump to Log") && snap != null)
            {
                DumpToLog(snap);
            }

            // Status summary line
            float infoY = y + 34f;
            string status = snap == null
                ? "No schedule pass recorded yet."
                : $"Tick: {snap.Tick} | Auto: {(_comp.schedulerEnabled ? "ON" : "OFF")} | Cov: {(s.guaranteeRoleCoverage ? "ON" : "OFF")} | Spec: {s.specialistProtection} | Pins: {_comp.PinnedCount} | Scale: 1-{s.maxPriority} | Pass: {_comp.LastPassMs:F2} ms (avg {_comp.AvgPassMs:F2} ms)";
            Widgets.Label(new Rect(inRect.x, infoY, inRect.width, 22f), status);

            float tableY = infoY + 26f;
            Rect tableRect = new Rect(inRect.x, tableY, inRect.width, inRect.yMax - tableY);

            if (snap != null)
            {
                if (_colonyView) DrawColonyTable(tableRect, snap);
                else DrawPawnTable(tableRect, snap);
            }

            Text.Font = prevFont;
        }

        private void DrawColonyTable(Rect rect, WorkScoreSnapshot snap)
        {
            DrawHeader(rect, new[] { ("Job", 200f), ("Profile / Sensor", 260f), ("Weight", 75f), ("Need", 75f), ("W x N", 85f), ("MinCov", 70f), ("Type", 120f) });
            Rect outRect = new Rect(rect.x, rect.y + 26f, rect.width, rect.height - 26f);
            float rowH = 24f;
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, snap.ColonyNeeds.Count * rowH);

            Widgets.BeginScrollView(outRect, ref _scrollPos, viewRect);
            for (int i = 0; i < snap.ColonyNeeds.Count; i++)
            {
                WorkNeedEntry e = snap.ColonyNeeds[i];
                Rect r = new Rect(0f, i * rowH, viewRect.width, rowH);
                if (i % 2 == 1) Widgets.DrawLightHighlight(r);

                Color prev = GUI.color;
                if (e.IsReactive) GUI.color = new Color(0.55f, 0.90f, 1f);
                else if (e.Need <= 0.01f) GUI.color = Color.gray;

                DrawCells(r, new[]
                {
                    ($"{e.WorkType.labelShort} ({e.WorkType.defName})", 200f),
                    ($"{e.ProfileName} [{e.SensorName}]", 260f),
                    (e.BaseWeight.ToString("F2"), 75f),
                    (e.Need.ToString("F2"), 75f),
                    ((e.BaseWeight * e.Need).ToString("F2"), 85f),
                    (e.MinCoverage > 0 ? e.MinCoverage.ToString() : "-", 70f),
                    (e.IsReactive ? "Reactive" : "Standard", 120f)
                });
                GUI.color = prev;
            }
            Widgets.EndScrollView();
        }

        private void DrawPawnTable(Rect rect, WorkScoreSnapshot snap)
        {
            if (_selectedPawn == null || !snap.PawnEntries.TryGetValue(_selectedPawn, out List<PawnWorkScoreEntry> rows))
            {
                Widgets.Label(rect, "Select a colonist above to inspect their work scores.");
                return;
            }

            DrawHeader(rect, new[] { ("Job", 165f), ("Profile / Sensor", 210f), ("Weight", 58f), ("Need", 56f), ("Fitness", 64f), ("Score", 64f), ("Prio", 75f), ("Flags", 220f) });
            Rect outRect = new Rect(rect.x, rect.y + 26f, rect.width, rect.height - 26f);
            float rowH = 24f;
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, rows.Count * rowH);

            Widgets.BeginScrollView(outRect, ref _scrollPos, viewRect);
            for (int i = 0; i < rows.Count; i++)
            {
                PawnWorkScoreEntry e = rows[i];
                Rect r = new Rect(0f, i * rowH, viewRect.width, rowH);
                if (i % 2 == 1) Widgets.DrawLightHighlight(r);

                RoleAssignmentTag roleTag = _comp.GetRoleAssignmentTag(_selectedPawn, e.WorkType);

                Color prev = GUI.color;
                if (e.IsPinned) GUI.color = new Color(1f, 0.85f, 0.35f);
                else if (e.ActualPriority == 1) GUI.color = new Color(0.55f, 1f, 0.65f);
                else if (roleTag == RoleAssignmentTag.DemandFill) GUI.color = new Color(0.65f, 0.92f, 1f);
                else if (e.ActualPriority == 0) GUI.color = Color.gray;

                var flags = new List<string>();
                if (e.IsPinned) flags.Add("PIN");
                if (roleTag == RoleAssignmentTag.CoverageOwner) flags.Add("COVERAGE");
                else if (roleTag == RoleAssignmentTag.DemandFill) flags.Add("FILL");
                else if (e.IsForcedP1) flags.Add("SPEC-P1");
                if (e.IsReactive) flags.Add("REACTIVE");
                if (e.IsChildMenial) flags.Add("CHILD");
                if (e.IsChildApprentice) flags.Add("CHILD-LEARN");
                if (e.IsTopSkill) flags.Add("TOP-SKILL");
                if (System.Math.Abs(e.LearnedMult - 1f) > 0.03f) flags.Add($"LRN {e.LearnedMult:F2}x");
                if (e.HysteresisHeld) flags.Add("HYST");

                string prioStr = e.ActualPriority == e.TargetPriority
                    ? e.ActualPriority.ToString()
                    : $"{e.ActualPriority} (tgt {e.TargetPriority})";

                DrawCells(r, new[]
                {
                    (e.WorkType.labelShort, 165f),
                    ($"{e.ProfileName} [{e.SensorName}]", 210f),
                    (e.BaseWeight.ToString("F2"), 58f),
                    (e.Need.ToString("F2"), 56f),
                    (e.Fitness.ToString("F2"), 64f),
                    (e.FinalScore.ToString("F2"), 64f),
                    (prioStr, 75f),
                    (string.Join(", ", flags), 220f)
                });
                GUI.color = prev;
            }
            Widgets.EndScrollView();
        }

        private static void DrawHeader(Rect rect, (string text, float width)[] cols)
        {
            Rect hdr = new Rect(rect.x, rect.y, rect.width, 24f);
            Widgets.DrawBoxSolid(hdr, new Color(0.18f, 0.18f, 0.18f, 0.9f));
            DrawCells(hdr, cols);
            Widgets.DrawLineHorizontal(rect.x, rect.y + 24f, rect.width);
        }

        private static void DrawCells(Rect row, (string text, float width)[] cols)
        {
            float cx = row.x + 4f;
            for (int i = 0; i < cols.Length; i++)
            {
                Widgets.Label(new Rect(cx, row.y + 2f, cols[i].width - 4f, row.height), cols[i].text);
                cx += cols[i].width;
            }
        }

        private void DumpToLog(WorkScoreSnapshot snap)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[AutoWorkScheduler] Live Score Dump @ Tick {snap.Tick}");
            if (_colonyView || _selectedPawn == null)
            {
                foreach (WorkNeedEntry e in snap.ColonyNeeds)
                    sb.AppendLine($"  {e.WorkType.defName,-26} | {e.ProfileName,-20} [{e.SensorName,-16}] | W={e.BaseWeight:F2} N={e.Need:F2} W*N={e.BaseWeight * e.Need:F2}");
            }
            else if (snap.PawnEntries.TryGetValue(_selectedPawn, out List<PawnWorkScoreEntry> rows))
            {
                sb.AppendLine($"  Pawn: {_selectedPawn.LabelShortCap}");
                foreach (PawnWorkScoreEntry e in rows)
                {
                    RoleAssignmentTag tag = _comp.GetRoleAssignmentTag(_selectedPawn, e.WorkType);
                    sb.AppendLine($"  {e.WorkType.defName,-24} | W={e.BaseWeight:F2} N={e.Need:F2} F={e.Fitness:F2} => S={e.FinalScore:F2} | Cur={e.ActualPriority} Tgt={e.TargetPriority} | Tag={tag}");
                }
            }
            Log.Message(sb.ToString());
        }
    }
}