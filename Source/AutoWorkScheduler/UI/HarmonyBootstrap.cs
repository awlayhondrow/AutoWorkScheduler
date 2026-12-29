using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace AutoWorkScheduler
{
    [StaticConstructorOnStartup]
    public static class HarmonyBootstrap
    {
        static HarmonyBootstrap()
        {
            var harmony = new Harmony("alex.AutoWorkScheduler");
            int total = 0;
            int applied = 0;

            foreach (Type type in Assembly.GetExecutingAssembly().GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0)
                    continue;

                total++;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                    applied++;
                }
                catch (Exception ex)
                {
                    Log.Error($"[AutoWorkScheduler] Failed to apply patch {type.Name}: {ex}");
                }
            }

            Log.Message($"[AutoWorkScheduler] Loaded: {applied}/{total} Harmony patches applied.");
        }
    }
}
