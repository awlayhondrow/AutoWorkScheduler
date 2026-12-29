using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace AutoWorkScheduler
{
    internal static class ExternalWorkTabCheck
    {
        private static bool _checked;
        private static bool _hasWorkTab;

        public static bool HasExternalWorkTab()
        {
            if (!_checked)
            {
                _checked = true;
                _hasWorkTab = ModLister.GetActiveModWithIdentifier("fluffy.worktab", true) != null;
            }
            return _hasWorkTab;
        }
    }

    internal static class WorkCellClickContext
    {
        public static bool Active;
        public static int Button;
        public static bool IsDrag;
    }

    internal static class WorkTabFrameCache
    {
        private static int _compFrame = -1;
        private static Map _compMap;
        private static MapComponent_AutoWorkScheduler _comp;

        public static MapComponent_AutoWorkScheduler GetComponent(Map map)
        {
            if (map == null) return null;
            int fc = Time.frameCount;
            if (fc == _compFrame && ReferenceEquals(map, _compMap))
                return _comp;

            _compFrame = fc;
            _compMap = map;
            _comp = map.GetComponent<MapComponent_AutoWorkScheduler>();
            return _comp;
        }

        private static int _workTabFrame = -1;
        private static bool _workTabOpen;

        public static bool IsWorkTabOpen()
        {
            int fc = Time.frameCount;
            if (fc != _workTabFrame)
            {
                _workTabFrame = fc;
                _workTabOpen = Find.WindowStack?.WindowOfType<MainTabWindow_Work>() != null;
            }
            return _workTabOpen;
        }
    }

    internal static class ModernUiDraw
    {
        public static void DrawRoundedRect(Rect rect, Color fillColor, float radius)
        {
            GUI.DrawTexture(rect, BaseContent.WhiteTex, ScaleMode.StretchToFill, true, 0f, fillColor, 0f, radius);
        }

        public static void DrawCircleDot(Rect rect, Color color)
        {
            float r = Mathf.Min(rect.width, rect.height) * 0.5f;
            GUI.DrawTexture(rect, BaseContent.WhiteTex, ScaleMode.StretchToFill, true, 0f, color, 0f, r);
        }
    }

    internal static class ActiveJobLookup
    {
        private static bool _initialized;
        private static Dictionary<JobDef, WorkTypeDef> _fallbackByJobDef;
        private static int _cachedFrame = -1;
        private static readonly Dictionary<int, WorkTypeDef> _frameCache = new Dictionary<int, WorkTypeDef>(32);

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _fallbackByJobDef = new Dictionary<JobDef, WorkTypeDef>();

            Register("BeatFire", "Firefighter");
            Register("TendPatient", "Doctor");
            Register("HaulToCell", "Hauling");
            Register("HaulToContainer", "Hauling");
            Register("Clean", "Cleaning");
            Register("Research", "Research");
            Register("Mine", "Mining");
            Register("Hunt", "Hunting");
        }

        private static void Register(string jobDefName, string workTypeDefName)
        {
            JobDef j = DefDatabase<JobDef>.GetNamedSilentFail(jobDefName);
            WorkTypeDef w = DefDatabase<WorkTypeDef>.GetNamedSilentFail(workTypeDefName);
            if (j != null && w != null) _fallbackByJobDef[j] = w;
        }

        public static WorkTypeDef GetActiveWorkType(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead) return null;

            int fc = Time.frameCount;
            if (fc != _cachedFrame)
            {
                _cachedFrame = fc;
                _frameCache.Clear();
            }

            int id = pawn.thingIDNumber;
            if (_frameCache.TryGetValue(id, out WorkTypeDef cached))
                return cached;

            WorkTypeDef wt = null;
            Job curJob = pawn.CurJob;
            if (curJob != null)
            {
                wt = curJob.workGiverDef?.workType;
                if (wt == null && curJob.def != null)
                {
                    EnsureInitialized();
                    _fallbackByJobDef.TryGetValue(curJob.def, out wt);
                }
            }

            _frameCache[id] = wt;
            return wt;
        }
    }

    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.SetPriority))]
    public static class Patch_Pawn_WorkSettings_SetPriority
    {
        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, DefMap<WorkTypeDef, int>> PrioritiesRef;
        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, Pawn> PawnRef;
        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, bool> DirtyRef;
        private static readonly bool Ready;

        static Patch_Pawn_WorkSettings_SetPriority()
        {
            try
            {
                PrioritiesRef = AccessTools.FieldRefAccess<Pawn_WorkSettings, DefMap<WorkTypeDef, int>>("priorities");
                PawnRef = AccessTools.FieldRefAccess<Pawn_WorkSettings, Pawn>("pawn");
                if (AccessTools.Field(typeof(Pawn_WorkSettings), "workGiversDirty") != null)
                    DirtyRef = AccessTools.FieldRefAccess<Pawn_WorkSettings, bool>("workGiversDirty");
                Ready = true;
            }
            catch (Exception ex)
            {
                Log.Warning($"[AutoWorkScheduler] Extended priority SetPriority hook unavailable: {ex.Message}");
                Ready = false;
            }
        }

        public static bool Prefix(Pawn_WorkSettings __instance, WorkTypeDef __0, int __1)
        {
            if (!Ready || ExternalWorkTabCheck.HasExternalWorkTab()) return true;

            int maxPrio = AutoWorkSchedulerMod.Settings.maxPriority;
            if (maxPrio <= 4) return true;

            DefMap<WorkTypeDef, int> priorities = PrioritiesRef(__instance);
            if (priorities == null) return true;

            int target = __1;
            if (WorkCellClickContext.Active)
            {
                int cur = priorities[__0];
                if (WorkCellClickContext.Button == 0 && cur == 0 && __1 == 4)
                    target = maxPrio;
                else if (WorkCellClickContext.Button == 1 && !WorkCellClickContext.IsDrag && cur >= 4 && cur < maxPrio && __1 == 0)
                    target = cur + 1;
            }

            if (target <= 4) return true;

            Pawn pawn = PawnRef(__instance);
            if (pawn == null || pawn.WorkTypeIsDisabled(__0)) return false;

            int clamped = target > maxPrio ? maxPrio : target;
            if (priorities[__0] == clamped) return false;
            priorities[__0] = clamped;
            if (DirtyRef != null) DirtyRef(__instance) = true;
            else __instance.Notify_UseWorkPrioritiesChanged();
            return false;
        }
    }

    [HarmonyPatch(typeof(WidgetsWork), nameof(WidgetsWork.ColorOfPriority))]
    public static class Patch_WidgetsWork_ColorOfPriority
    {
        public static bool Prefix(int __0, ref Color __result)
        {
            if (ExternalWorkTabCheck.HasExternalWorkTab()) return true;

            int maxPrio = AutoWorkSchedulerMod.Settings.maxPriority;
            if (__0 <= 0) return true;

            if (AutoWorkSchedulerMod.Settings.colorSafeNumbers)
            {
                (float r, float g, float b) = PriorityColors.ColorSafe(__0, Math.Max(4, maxPrio));
                __result = new Color(r, g, b);
                return false;
            }
            if (maxPrio <= 4) return true;

            if (__0 == 1)
            {
                __result = new Color(0f, 1f, 0f);
                return false;
            }

            float t = Mathf.Clamp01((float)(__0 - 1) / (maxPrio - 1));
            __result = t <= 0.5f
                ? Color.Lerp(new Color(0.25f, 1f, 0.35f), new Color(1f, 0.95f, 0.45f), t * 2f)
                : Color.Lerp(new Color(1f, 0.95f, 0.45f), new Color(0.66f, 0.66f, 0.66f), (t - 0.5f) * 2f);
            return false;
        }
    }

    /// <summary>The space the mod adds to the Work tab.</summary>
    internal static class WorkTabLayout
    {
        // The game leaves this much empty under the table (MainTabWindow_PawnTable.ExtraBottomSpace).
        private const float VanillaBottomSpace = 53f;

        public const float ExtraHeight = WorkTabHeader.Height + WhyPanel.Height - VanillaBottomSpace;
    }

    [HarmonyPatch]
    public static class Patch_MainTabWindow_Work_InitialSize
    {
        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(MainTabWindow_PawnTable), "RequestedTabSize")
                ?? AccessTools.PropertyGetter(typeof(MainTabWindow), "InitialSize");
        }

        public static void Postfix(object __instance, ref Vector2 __result)
        {
            if (__instance is MainTabWindow_Work)
                __result.y = Mathf.Min(UI.screenHeight - 35f, __result.y + WorkTabLayout.ExtraHeight);
        }
    }

    // The table may fill the screen in a large colony. Without this, the added space would push its last rows out of view.
    [HarmonyPatch(typeof(MainTabWindow_PawnTable), "CreateTable")]
    public static class Patch_MainTabWindow_Work_CreateTable
    {
        private static readonly AccessTools.FieldRef<PawnTable, int> MaxHeight =
            AccessTools.FieldRefAccess<PawnTable, int>("maxTableHeight");

        public static void Postfix(object __instance, PawnTable __result)
        {
            if (__instance is MainTabWindow_Work && __result != null)
                MaxHeight(__result) = Mathf.Max(200, MaxHeight(__result) - Mathf.CeilToInt(WorkTabLayout.ExtraHeight));
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Work), nameof(MainTabWindow_Work.DoWindowContents))]
    public static class Patch_MainTabWindow_Work_DoWindowContents
    {
        // Read just before vanilla draws its checkbox, so only a click in this window counts as unticking it.
        private static bool _useWorkPrioritiesBefore;

        /// <param name="__state">Where vanilla draws, inside the group opened here. Null when there is none.</param>
        public static void Prefix(ref Rect __0, out Rect? __state)
        {
            __state = null;
            _useWorkPrioritiesBefore = Current.Game?.playSettings?.useWorkPriorities ?? false;
            var comp = WorkTabFrameCache.GetComponent(Find.CurrentMap);
            if (comp == null) return;

            WhyPanel.ClearHover();
            WorkTabHeader.Draw(new Rect(__0.x, __0.y, __0.width, WorkTabHeader.Height), comp);

            float height = Mathf.Max(0f, __0.height - WorkTabHeader.Height);
            GUI.BeginGroup(new Rect(__0.x, __0.y + WorkTabHeader.Height, __0.width, height));
            __0 = new Rect(0f, 0f, __0.width, height);
            __state = __0;
        }

        public static void Postfix(Rect? __state)
        {
            if (Current.Game?.playSettings == null) return;
            var comp = WorkTabFrameCache.GetComponent(Find.CurrentMap);
            if (comp == null) return;

            if (_useWorkPrioritiesBefore && !Current.Game.playSettings.useWorkPriorities)
                comp.schedulerEnabled = false;

            if (__state.HasValue)
            {
                Rect area = __state.Value;
                WhyPanel.Draw(new Rect(area.x, area.yMax - WhyPanel.Height, area.width, WhyPanel.Height), comp);
            }
        }

        public static void Finalizer(Rect? __state)
        {
            if (__state.HasValue)
                GUI.EndGroup();
        }
    }

    /// <summary>The marks the mod adds to the table. The legend draws the same ones.</summary>
    internal static class WorkCellMarks
    {
        /// <summary>A small icon in the top right corner, clear of the number and the passion flame.</summary>
        public static void DrawRole(Rect box, RoleAssignmentTag mark)
        {
            const float size = 11f;
            var spot = new Rect(box.xMax - size + 2f, box.y - 2f, size, size);
            switch (mark)
            {
                case RoleAssignmentTag.Pinned: DrawOutlined(spot, WorkTabIcons.Pinned, FlatUi.MainWorkerMark); break;
                case RoleAssignmentTag.CoverageOwner: DrawOutlined(spot, WorkTabIcons.MainWorker, FlatUi.MainWorkerMark); break;
                case RoleAssignmentTag.DemandFill: DrawOutlined(spot, WorkTabIcons.Helper, FlatUi.HelperMark); break;
            }
        }

        // A dark copy behind the icon keeps it readable on light boxes.
        private static void DrawOutlined(Rect rect, Texture2D icon, Color color)
        {
            FlatUi.Icon(rect.ExpandedBy(1.5f), icon, new Color(0f, 0f, 0f, 0.85f));
            FlatUi.Icon(rect, icon, color);
        }

        /// <summary>The box the panel under the table is about.</summary>
        public static void DrawHovered(Rect box)
        {
            Color prevColor = GUI.color;
            GUI.color = FlatUi.Accent;
            Widgets.DrawBox(box.ExpandedBy(1f), 2);
            GUI.color = prevColor;
        }

        /// <summary>A frame around the job a colonist is doing. It stands still with the Less motion setting.</summary>
        public static void DrawActive(Rect box)
        {
            bool still = AutoWorkSchedulerMod.Settings.reducedMotion;
            float t = Time.realtimeSinceStartup;
            float pulse = still ? 0.6f : 0.5f + (0.5f * Mathf.Sin(t * 4.5f));

            Widgets.DrawBoxSolid(box, new Color(0.22f, 0.88f, 1.0f, 0.12f + (pulse * 0.14f)));

            Color prevCol = GUI.color;
            GUI.color = new Color(0.32f, 0.94f, 1.0f, still ? 1f : 0.68f + (pulse * 0.32f));
            Widgets.DrawBox(box, 2);
            GUI.color = prevCol;
            if (still) return;

            float barW = Mathf.Max(6f, box.width * 0.38f);
            float travel = Mathf.Max(0f, box.width - barW - 4f);
            float bounceX = box.x + 2f + (Mathf.PingPong(t * 1.6f, 1f) * travel);
            Widgets.DrawBoxSolid(new Rect(bounceX, box.yMax - 4f, barW, 2.5f), new Color(0.75f, 0.98f, 1.0f, 0.95f));
        }

        /// <summary>A robot when Auto sets this colonist's priorities, a hand when the player does.</summary>
        public static void DrawColonistButton(Rect rect, bool excluded) =>
            FlatUi.IconBox(rect, excluded ? WorkTabIcons.Manual : WorkTabIcons.Auto, !excluded);
    }

    [HarmonyPatch(typeof(PawnColumnWorker_WorkPriority), nameof(PawnColumnWorker_WorkPriority.DoCell))]
    public static class Patch_PawnColumnWorker_WorkPriority_DoCell
    {
        public static bool Prefix(PawnColumnWorker_WorkPriority __instance, Rect __0, Pawn __1, out int __state)
        {
            __state = -2;
            WorkCellClickContext.Active = false;

            WorkTypeDef work = __instance.def?.workType;
            Pawn pawn = __1;
            if (work == null || pawn?.workSettings == null || !pawn.workSettings.EverWork) return true;

            if (Mouse.IsOver(__0)) WhyPanel.Hover(pawn, work);
            if (pawn.WorkTypeIsDisabled(work)) return true;

            var comp = WorkTabFrameCache.GetComponent(pawn.Map);
            if (comp == null) return true;

            Event ev = Event.current;
            if (ev != null && (ev.type == EventType.MouseDown || ev.type == EventType.MouseUp) &&
                Mouse.IsOver(__0) && ev.button == 2)
            {
                __state = -1;
                if (ev.type == EventType.MouseDown)
                    comp.TogglePinned(pawn, work);
                ev.Use();
                return false;
            }

            __state = pawn.workSettings.GetPriority(work);
            WorkCellClickContext.Active = true;
            WorkCellClickContext.Button = ev != null ? ev.button : -1;
            WorkCellClickContext.IsDrag = ev != null && (ev.type == EventType.MouseDrag || ev.type == EventType.Repaint);
            return true;
        }

        public static void Postfix(PawnColumnWorker_WorkPriority __instance, Rect __0, Pawn __1, int __state)
        {
            WorkCellClickContext.Active = false;
            if (__state == -2) return;

            WorkTypeDef work = __instance.def.workType;
            Pawn pawn = __1;
            Event ev = Event.current;
            bool isRepaint = ev != null && ev.type == EventType.Repaint;
            bool isOver = Mouse.IsOver(__0);

            var comp = WorkTabFrameCache.GetComponent(pawn.Map);
            if (comp == null) return;

            if (__state >= 0 && comp.schedulerEnabled && pawn.workSettings.GetPriority(work) != __state)
                comp.SetPinned(pawn, work, true);

            bool pinned = comp.IsPinned(pawn, work);
            bool isActiveJob = (isRepaint || isOver) && ActiveJobLookup.GetActiveWorkType(pawn) == work;

            if (isRepaint)
            {
                float size = Mathf.Min(25f, Mathf.Min(__0.width, __0.height));
                Rect box = new Rect(
                    Mathf.Floor(__0.x + (__0.width - size) * 0.5f),
                    Mathf.Floor(__0.y + (__0.height - size) * 0.5f),
                    size,
                    size);

                // 100% vanilla priority boxes; the marks are drawn on top
                if (isActiveJob) WorkCellMarks.DrawActive(box);
                if (isOver) WorkCellMarks.DrawHovered(box);
                WorkCellMarks.DrawRole(box, comp.GetMark(pawn, work));
            }

            if (isOver)
            {
                if (isActiveJob)
                {
                    string report = pawn.jobs?.curDriver?.GetReport();
                    string tip = string.IsNullOrEmpty(report)
                        ? "AWS_CellActive".Translate()
                        : "AWS_CellActiveJob".Translate(report.CapitalizeFirst());
                    TooltipHandler.TipRegion(__0, tip);
                }

                if (pinned)
                    TooltipHandler.TipRegion(__0, "AWS_CellPinned".Translate());
            }
        }

        public static void Finalizer()
        {
            WorkCellClickContext.Active = false;
        }
    }

    [HarmonyPatch(typeof(PawnColumnWorker_Label), nameof(PawnColumnWorker_Label.DoCell))]
    public static class Patch_PawnColumnWorker_Label_DoCell
    {
        public static void Prefix(ref Rect __0, Pawn __1)
        {
            if (__1 == null || __1.Map == null) return;
            if (!WorkTabFrameCache.IsWorkTabOpen()) return;

            var comp = WorkTabFrameCache.GetComponent(__1.Map);
            if (comp == null) return;

            const float btnSize = 18f;
            const float slotW = 20f;
            if (__0.width <= slotW + 24f) return;

            Rect btnRect = new Rect(__0.xMax - btnSize, __0.y + ((__0.height - btnSize) * 0.5f), btnSize, btnSize);
            __0.width -= slotW;

            bool excluded = comp.IsPawnExcluded(__1);

            WorkCellMarks.DrawColonistButton(btnRect, excluded);
            if (FlatUi.Clicked(btnRect))
            {
                comp.TogglePawnExcluded(__1);
                if (!comp.IsPawnExcluded(__1) && comp.schedulerEnabled)
                    comp.RunSchedulePass(ignoreHysteresis: true);
            }
            TooltipHandler.TipRegion(btnRect, (excluded ? "AWS_PawnExcludedTip" : "AWS_PawnIncludedTip").Translate());
        }
    }
}