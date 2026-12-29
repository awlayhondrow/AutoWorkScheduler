using System;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AutoWorkScheduler
{
    /// <summary>The mod's own flat, dark look. Used by its windows and its parts of the Work tab.</summary>
    internal static class FlatUi
    {
        public static readonly Color Window = Rgb(0x15, 0x19, 0x1E);
        public static readonly Color WindowBorder = Rgb(0x3A, 0x42, 0x4D);
        public static readonly Color RowShade = Rgb(0x1C, 0x21, 0x28);
        public static readonly Color Divider = Rgb(0x30, 0x38, 0x42);
        public static readonly Color MainText = Rgb(0xE8, 0xEC, 0xF1);
        public static readonly Color SoftText = Rgb(0xA9, 0xB4, 0xC1);
        public static readonly Color ChangedText = Rgb(0xFF, 0xE0, 0x8A);
        public static readonly Color Accent = Rgb(0x6C, 0xC4, 0xEE);
        public static readonly Color AccentFill = Rgb(0x1E, 0x42, 0x58);
        public static readonly Color AccentText = Rgb(0xDD, 0xF3, 0xFF);
        public static readonly Color MainWorkerMark = Rgb(0xFF, 0xE0, 0x8A);
        public static readonly Color HelperMark = Rgb(0x9A, 0xDB, 0xF8);
        public static readonly Color PanelFill = Rgb(0x1E, 0x24, 0x2B);
        public static readonly Color DangerMark = Rgb(0xF0, 0x8A, 0x8F);

        public static readonly Color ButtonFill = Rgb(0x26, 0x2D, 0x36);
        private static readonly Color ButtonHover = Rgb(0x32, 0x3B, 0x47);
        private static readonly Color ButtonBorder = Rgb(0x4A, 0x55, 0x63);
        private static readonly Color DisabledFill = Rgb(0x1C, 0x21, 0x28);
        private static readonly Color DisabledText = Rgb(0x7F, 0x8A, 0x97);
        private static readonly Color OnFill = Rgb(0x1F, 0x6B, 0x46);
        private static readonly Color OnBorder = Rgb(0x4F, 0xB7, 0x83);
        private static readonly Color DangerFill = Rgb(0x6B, 0x24, 0x28);
        private static readonly Color DangerHover = Rgb(0x84, 0x2E, 0x33);
        private static readonly Color DangerBorder = Rgb(0xD9, 0x6A, 0x70);
        private static readonly Color Track = Rgb(0x46, 0x50, 0x5D);

        private const float Radius = 6f;

        /// <summary>The font for normal text. The Larger text setting raises it.</summary>
        public static GameFont BodyFont => AutoWorkSchedulerMod.Settings.largerText ? GameFont.Medium : GameFont.Small;

        /// <summary>Makes room for larger text.</summary>
        public static float Scaled(float size) => AutoWorkSchedulerMod.Settings.largerText ? size * 1.25f : size;

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        public static void Rounded(Rect rect, Color fill, float radius = Radius) => ModernUiDraw.DrawRoundedRect(rect, fill, radius);

        // Two fills, because a texture drawn with a border width can come out solid and hide what is under it.
        public static void Card(Rect rect, Color fill, Color border, float radius = Radius)
        {
            Rounded(rect, border, radius);
            Rounded(rect.ContractedBy(1f), fill, Mathf.Max(1f, radius - 1f));
        }

        public static void Label(Rect rect, string text, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool shrinkToFit = false)
        {
            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            GUI.color = color;
            Text.Anchor = anchor;
            // LabelFit never uses a font above Small, so try the current one first.
            bool fitsAlready = Text.Font == GameFont.Medium && Text.CalcSize(text).x <= rect.width;
            if (shrinkToFit && !fitsAlready) Widgets.LabelFit(rect, text);
            else Widgets.Label(rect, text);
            Text.Anchor = prevAnchor;
            GUI.color = prevColor;
        }

        public static bool Button(Rect rect, string label, bool enabled = true, bool danger = false, bool highlighted = false)
        {
            bool hover = enabled && Mouse.IsOver(rect);
            Color fill = !enabled ? DisabledFill
                : danger ? (hover ? DangerHover : DangerFill)
                : highlighted ? AccentFill
                : (hover ? ButtonHover : ButtonFill);
            Color border = !enabled ? Divider : danger ? DangerBorder : highlighted ? Accent : ButtonBorder;
            Card(rect, fill, border);
            Label(rect.ContractedBy(6f, 0f), label, enabled ? MainText : DisabledText, TextAnchor.MiddleCenter, shrinkToFit: true);
            return enabled && Clicked(rect);
        }

        public static void Icon(Rect rect, Texture2D icon, Color color)
        {
            Color prevColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
            GUI.color = prevColor;
        }

        public const float ButtonIconSize = 16f;

        /// <summary>A button with an icon in front of its text.</summary>
        /// <param name="on">For a button that turns something on or off. The text must say it too.</param>
        public static bool IconButton(Rect rect, Texture2D icon, string label, bool highlighted = false, bool on = false)
        {
            bool hover = Mouse.IsOver(rect);
            Color fill = on ? OnFill : highlighted ? AccentFill : hover ? ButtonHover : ButtonFill;
            Color border = on ? (hover ? MainText : OnBorder) : highlighted ? Accent : ButtonBorder;
            Card(rect, fill, border);
            Icon(new Rect(rect.x + 10f, rect.y + ((rect.height - ButtonIconSize) * 0.5f), ButtonIconSize, ButtonIconSize), icon, MainText);
            float textX = rect.x + 10f + ButtonIconSize + 6f;
            Label(new Rect(textX, rect.y, rect.xMax - textX - 4f, rect.height), label, MainText, TextAnchor.MiddleLeft, shrinkToFit: true);
            return Clicked(rect);
        }

        public static float IconButtonWidth(string label) => 10f + ButtonIconSize + 6f + Text.CalcSize(label).x + 14f;

        /// <summary>A small box with only an icon, for something that is on or off.</summary>
        public static void IconBox(Rect rect, Texture2D icon, bool on)
        {
            Card(rect, on ? OnFill : ButtonFill, Mouse.IsOver(rect) ? MainText : (on ? OnBorder : ButtonBorder), Mathf.Min(Radius, rect.height * 0.25f));
            Icon(rect.ContractedBy(rect.height * 0.14f), icon, MainText);
        }

        /// <summary>A small rounded note. Urgent ones are red and their text starts with "!".</summary>
        public static bool Chip(Rect rect, string label, bool urgent)
        {
            bool hover = Mouse.IsOver(rect);
            Color fill = urgent ? (hover ? DangerHover : DangerFill) : (hover ? ButtonHover : RowShade);
            Card(rect, fill, urgent ? DangerBorder : ButtonBorder, rect.height * 0.5f);
            Label(rect, label, MainText, TextAnchor.MiddleCenter);
            return Clicked(rect);
        }

        /// <summary>For when there is no room for the text. The tooltip must say it.</summary>
        public static bool SmallIconButton(Rect rect, Texture2D icon, bool highlighted = false)
        {
            Card(rect, highlighted ? AccentFill : Mouse.IsOver(rect) ? ButtonHover : ButtonFill, highlighted ? Accent : ButtonBorder);
            Icon(new Rect(rect.center.x - (ButtonIconSize * 0.5f), rect.center.y - (ButtonIconSize * 0.5f), ButtonIconSize, ButtonIconSize), icon, MainText);
            return Clicked(rect);
        }

        /// <summary>One of several choices. The chosen one has a dot, so it does not depend on color.</summary>
        public static bool Option(Rect rect, string label, bool chosen, bool leftAligned = false)
        {
            Card(rect, chosen ? AccentFill : (Mouse.IsOver(rect) ? ButtonHover : ButtonFill), chosen ? Accent : ButtonBorder);
            Rect labelRect = rect.ContractedBy(6f, 0f);
            if (chosen) ModernUiDraw.DrawCircleDot(new Rect(rect.x + 9f, rect.y + ((rect.height - 8f) * 0.5f), 8f, 8f), Accent);
            if (chosen || leftAligned) labelRect.xMin += 16f;
            Label(labelRect, label, chosen ? AccentText : MainText, leftAligned ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, shrinkToFit: !leftAligned);
            return Clicked(rect) && !chosen;
        }

        /// <summary>Drawing only. The row around it handles the click.</summary>
        public static void Switch(Rect rect, bool on)
        {
            float radius = rect.height * 0.5f;
            Card(rect, on ? OnFill : ButtonFill, on ? OnBorder : ButtonBorder, radius);
            float knob = rect.height - 8f;
            ModernUiDraw.DrawCircleDot(new Rect(on ? rect.xMax - knob - 4f : rect.x + 4f, rect.y + 4f, knob, knob), on ? MainText : SoftText);
        }

        /// <param name="background">The color behind the slider, used to cover the game's own drawing.</param>
        public static float Slider(Rect rect, float value, float min, float max, Color background)
        {
            // The game's slider handles the mouse and the sound. Only its look is replaced.
            float next = Widgets.HorizontalSlider(rect, value, min, max, middleAlignment: false, roundTo: -1f);
            if (Event.current.type != EventType.Repaint) return next;

            Widgets.DrawBoxSolid(rect.ExpandedBy(2f), background);
            float t = Mathf.InverseLerp(min, max, value);
            float centerX = Mathf.Lerp(rect.x + 7f, rect.xMax - 7f, t);
            float centerY = rect.y + (rect.height * 0.5f);
            Rounded(new Rect(rect.x, centerY - 2f, rect.width, 4f), Track, 2f);
            Rounded(new Rect(rect.x, centerY - 2f, Mathf.Max(4f, centerX - rect.x), 4f), Accent, 2f);
            float size = Mouse.IsOver(rect) ? 16f : 14f;
            ModernUiDraw.DrawCircleDot(new Rect(centerX - (size * 0.5f), centerY - (size * 0.5f), size, size), Mouse.IsOver(rect) ? AccentText : Accent);
            return next;
        }

        public static bool Clicked(Rect rect)
        {
            MouseoverSounds.DoRegion(rect);
            if (!Widgets.ButtonInvisible(rect, doMouseoverSound: false)) return false;
            SoundDefOf.Click.PlayOneShotOnCamera();
            return true;
        }
    }

    /// <summary>A window with the mod's own frame, title and Close button.</summary>
    internal abstract class FlatWindow : Window
    {
        private const float TitleHeight = 52f;
        private Vector2 _size;

        protected FlatWindow()
        {
            doWindowBackground = false;
            closeOnAccept = false;
        }

        protected abstract string Title { get; }
        protected virtual string Subtitle => null;
        protected abstract Vector2 NormalSize { get; }
        protected abstract void DrawBody(Rect rect);

        public sealed override Vector2 InitialSize =>
            _size = new Vector2(Mathf.Min(FlatUi.Scaled(NormalSize.x), UI.screenWidth), Mathf.Min(FlatUi.Scaled(NormalSize.y), UI.screenHeight - 40f));

        protected sealed override float Margin => 0f;

        // The Larger text setting can change while the window is open.
        public override void WindowUpdate()
        {
            base.WindowUpdate();
            Vector2 before = _size;
            if (InitialSize != before) SetInitialSizeAndPosition();
        }

        public sealed override void DoWindowContents(Rect inRect)
        {
            using ModernFont.Scope font = ModernFont.Use();
            FlatUi.Card(inRect, FlatUi.Window, FlatUi.WindowBorder, 10f);

            Text.Font = GameFont.Medium;
            float titleWidth = Text.CalcSize(Title).x;
            FlatUi.Label(new Rect(20f, 0f, titleWidth + 4f, TitleHeight), Title, FlatUi.MainText, TextAnchor.MiddleLeft);
            Text.Font = GameFont.Small;
            if (Subtitle != null)
                FlatUi.Label(new Rect(20f + titleWidth + 14f, 2f, 100f, TitleHeight), Subtitle, FlatUi.SoftText, TextAnchor.MiddleLeft);

            if (FlatUi.Button(new Rect(inRect.xMax - 110f, 11f, 90f, 30f), "AWS_Close".Translate())) Close();
            Widgets.DrawBoxSolid(new Rect(1f, TitleHeight, inRect.width - 2f, 1f), FlatUi.Divider);

            Text.Font = FlatUi.BodyFont;
            DrawBody(new Rect(8f, TitleHeight + 8f, inRect.width - 16f, inRect.height - TitleHeight - 16f));
            Text.Font = GameFont.Small;
        }
    }

    /// <summary>The settings in the mod's own window. Options > Mod settings shows the same menu in the game's window.</summary>
    internal sealed class SettingsWindow : FlatWindow
    {
        public SettingsWindow()
        {
            forcePause = true;
            absorbInputAroundWindow = true;
        }

        protected override string Title => AutoWorkSchedulerMod.Instance.SettingsCategory();
        protected override string Subtitle => "v" + BuildStamp.ModVersion;
        protected override Vector2 NormalSize => new Vector2(900f, 700f);
        protected override void DrawBody(Rect rect) => AutoWorkSchedulerMod.Instance.Menu.Draw(rect, AutoWorkSchedulerMod.Settings);

        // Saves the settings and lets the scheduler use them, as the game's own settings window does.
        public override void PreClose()
        {
            base.PreClose();
            AutoWorkSchedulerMod.Instance.WriteSettings();
        }
    }

    /// <summary>Asks before something is thrown away. Enter does nothing and Escape cancels.</summary>
    internal sealed class ConfirmWindow : Window
    {
        private const float Pad = 20f;
        private const float WindowWidth = 460f;

        private readonly string _question;
        private readonly string _button;
        private readonly Action _action;

        public ConfirmWindow(string question, string button, Action action)
        {
            _question = question;
            _button = button;
            _action = action;
            doWindowBackground = false;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
        }

        public override Vector2 InitialSize
        {
            get
            {
                using ModernFont.Scope font = ModernFont.Use();
                GameFont prevFont = Text.Font;
                Text.Font = FlatUi.BodyFont;
                float textHeight = Text.CalcHeight(_question, WindowWidth - (Pad * 2f));
                Text.Font = prevFont;
                return new Vector2(WindowWidth, Mathf.Min(UI.screenHeight, textHeight + (Pad * 3f) + 34f));
            }
        }

        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            using ModernFont.Scope font = ModernFont.Use();
            Text.Font = FlatUi.BodyFont;
            FlatUi.Card(inRect, FlatUi.Window, FlatUi.WindowBorder, 10f);
            FlatUi.Label(new Rect(Pad, Pad, inRect.width - (Pad * 2f), inRect.height - (Pad * 3f) - 34f), _question, FlatUi.MainText);

            float buttonWidth = (inRect.width - (Pad * 2f) - 10f) * 0.5f;
            float y = inRect.height - Pad - 34f;
            if (FlatUi.Button(new Rect(Pad, y, buttonWidth, 34f), "AWS_Cancel".Translate())) Close();
            if (FlatUi.Button(new Rect(Pad + buttonWidth + 10f, y, buttonWidth, 34f), _button, danger: true))
            {
                Close();
                _action();
            }
            Text.Font = GameFont.Small;
        }
    }
}
