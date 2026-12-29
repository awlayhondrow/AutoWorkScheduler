using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Verse;

namespace AutoWorkScheduler
{
    [StaticConstructorOnStartup]
    internal static class BuildStamp
    {
        public static readonly string ModVersion = typeof(BuildStamp).Assembly.GetName().Version.ToString(3);
        public const string PhaseSummary = "P1(RoleCoverage+Handoff) P2(SpecProtect+Mood) P3(FullJobAudit+SnapOutWarden) +Weathering +AdaptiveThrottle";

        static BuildStamp()
        {
            string dllPath = string.Empty;
            string checksum = "UNKNOWN";
            string builtAt = "UNKNOWN";

            try
            {
                dllPath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(dllPath) && File.Exists(dllPath))
                {
                    builtAt = File.GetLastWriteTime(dllPath).ToString("yyyy-MM-dd HH:mm");
                    using (var sha = SHA256.Create())
                    using (var stream = File.OpenRead(dllPath))
                    {
                        byte[] hash = sha.ComputeHash(stream);
                        checksum = BitConverter.ToString(hash).Replace("-", string.Empty).Substring(0, 8);
                    }
                }
            }
            catch (Exception ex)
            {
                checksum = "ERR:" + ex.GetType().Name;
            }

            Log.Message($"[AutoWorkScheduler] v{ModVersion} | Phases: {PhaseSummary} | SHA256: {checksum} | Built: {builtAt} | DLL: {dllPath}");
            ModBridges.EnsureSnapOut();
        }
    }
}