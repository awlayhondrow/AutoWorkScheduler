using UnityEngine;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>White icons from Mod/Common/Textures, colored when drawn.</summary>
    [StaticConstructorOnStartup]
    internal static class WorkTabIcons
    {
        public static readonly Texture2D MainWorker = Load("MainWorker");
        public static readonly Texture2D Helper = Load("Helper");
        public static readonly Texture2D Pinned = Load("Pinned");
        public static readonly Texture2D Auto = Load("Auto");
        public static readonly Texture2D Manual = Load("Manual");
        public static readonly Texture2D Check = Load("Check");
        public static readonly Texture2D Update = Load("Update");
        public static readonly Texture2D Settings = Load("Settings");
        public static readonly Texture2D Changes = Load("Changes");
        public static readonly Texture2D Warning = Load("Warning");
        public static readonly Texture2D Lower = Load("Lower");
        public static readonly Texture2D Stopped = Load("Stopped");

        private static Texture2D Load(string name) => ContentFinder<Texture2D>.Get("AutoWorkScheduler/" + name);
    }
}
