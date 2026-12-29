using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Draws the mod's own panels with a modern font that is already on the player's computer.
    /// When there is none, or it cannot be loaded, the game's font stays.
    /// </summary>
    internal static class ModernFont
    {
        // Looked for in this order: Windows, macOS, then what most Linux systems have.
        private static readonly string[] FontFiles =
        {
            "segoeui.ttf", "SFNS.ttf", "Inter-Regular.ttf", "NotoSans-Regular.ttf", "Ubuntu-R.ttf",
            "Roboto-Regular.ttf", "OpenSans-Regular.ttf", "Cantarell-Regular.otf"
        };

        // Unity's FontRenderingMode.HintedSmooth.
        private const int SmoothText = 1;
        // The engine numbers its own three fonts 0 to 2. A font it could not load keeps one of those.
        private const int FirstLoadedIndex = 3;

        private static Font[] _fonts;
        private static bool _tried;
        private static int _depth;

        /// <summary>The setting is on and a font was found.</summary>
        public static bool Active => AutoWorkSchedulerMod.Settings.modernFont && Available;

        public static bool Available
        {
            get
            {
                if (!_tried)
                {
                    _tried = true;
                    _fonts = Load();
                }
                return _fonts != null;
            }
        }

        /// <summary>Uses the font until the result is disposed. Always use it with "using", so an error cannot leave it on.</summary>
        public static Scope Use() => new Scope(Active);

        public readonly struct Scope : IDisposable
        {
            private readonly bool _on;
            private readonly Font _tiny;
            private readonly Font _small;
            private readonly Font _medium;

            public Scope(bool on)
            {
                // Inside another scope the font is already on.
                _on = on && _depth == 0;
                _tiny = _small = _medium = null;
                if (!_on) return;

                _depth++;
                GUIStyle[] styles = Text.fontStyles;
                _tiny = styles[0].font;
                _small = styles[1].font;
                _medium = styles[2].font;
                for (int i = 0; i < _fonts.Length; i++) styles[i].font = _fonts[i];
            }

            public void Dispose()
            {
                if (!_on) return;
                GUIStyle[] styles = Text.fontStyles;
                styles[0].font = _tiny;
                styles[1].font = _small;
                styles[2].font = _medium;
                _depth--;
            }
        }

        private static Font[] Load()
        {
            try
            {
                // Font.CreateDynamicFontFromOSFont reads every font on the computer first, which can take a second.
                // This reads only the one file.
                MethodInfo setData = typeof(Font).GetMethod("SetFontData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(byte[]), typeof(float), typeof(int) }, null);
                string file = setData == null ? null : FindFile();
                if (file == null)
                {
                    Log.Message("[AutoWorkScheduler] No modern font found. Using the game's font.");
                    return null;
                }

                byte[] data = File.ReadAllBytes(file);
                var fonts = new Font[Text.fontStyles.Length];
                for (int i = 0; i < fonts.Length; i++)
                {
                    fonts[i] = new Font("AutoWorkScheduler " + Path.GetFileNameWithoutExtension(file));
                    setData.Invoke(fonts[i], new object[] { data, (float)Text.fontStyles[i].font.fontSize, SmoothText });
                    if (fonts[i].GameFontIndex < FirstLoadedIndex)
                    {
                        Log.Message("[AutoWorkScheduler] The game could not use the font " + Path.GetFileName(file) + ". Using the game's font.");
                        return null;
                    }
                }
                return fonts;
            }
            catch (Exception ex)
            {
                Log.Message("[AutoWorkScheduler] Using the game's font, because loading a modern one failed: " + (ex.InnerException ?? ex).Message);
                return null;
            }
        }

        private static string FindFile()
        {
            var installed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in Font.GetPathsToOSFonts())
                installed[Path.GetFileName(path)] = path;
            foreach (string wanted in FontFiles)
                if (installed.TryGetValue(wanted, out string path)) return path;
            return null;
        }
    }
}
