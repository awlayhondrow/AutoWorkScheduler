using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Everything that looks up another mod's content. All of it is optional.</summary>
    internal static class ModBridges
    {
        private const string SearchAndRescuePackageId = "ch4acko3.searchandrescue";
        private const string WeatheringPackageId = "jongsh.weathering";
        private const string SnapOutWorkGiverDefName = "SnapOut_CalmPawnDownWorkgiver";
        private static bool _resolvedSnapOut;
        private static bool _snapOutActive;
        private static JobDef _snapGoToSafetyJob;
        private static JobDef _snapSnappingOutJob;
        private static JobDef _snapActuallyRecoverJob;

        public static DesignationDef HaulUrgently { get; private set; }
        public static readonly HashSet<DesignationDef> SearchAndRescueOrders = new HashSet<DesignationDef>();
        public static readonly HashSet<DesignationDef> WeatheringOrders = new HashSet<DesignationDef>();

        public static void ResolveOrders()
        {
            HaulUrgently = DefDatabase<DesignationDef>.GetNamedSilentFail("HaulUrgently");

            SearchAndRescueOrders.Clear();
            WeatheringOrders.Clear();
            List<DesignationDef> allDes = DefDatabase<DesignationDef>.AllDefsListForReading;
            for (int i = 0; i < allDes.Count; i++)
            {
                DesignationDef dd = allDes[i];
                string pkg = dd.modContentPack?.PackageId;
                if (string.IsNullOrEmpty(pkg)) continue;

                if (string.Equals(pkg, SearchAndRescuePackageId, StringComparison.OrdinalIgnoreCase))
                    SearchAndRescueOrders.Add(dd);
                else if (string.Equals(pkg, WeatheringPackageId, StringComparison.OrdinalIgnoreCase))
                    WeatheringOrders.Add(dd);
            }
        }

        public static void EnsureSnapOut()
        {
            if (_resolvedSnapOut) return;
            _resolvedSnapOut = true;

            WorkGiverDef wg = DefDatabase<WorkGiverDef>.GetNamedSilentFail(SnapOutWorkGiverDefName);
            _snapOutActive = wg != null;
            if (!_snapOutActive)
            {
                Log.Message("[AutoWorkScheduler] Snap Out! bridge: WorkGiverDef not found (inactive).");
                return;
            }

            if (wg.priorityInType < 85)
                wg.priorityInType = 85;

            _snapGoToSafetyJob      = DefDatabase<JobDef>.GetNamedSilentFail("SnapOut_GoToSafetyJob");
            _snapSnappingOutJob     = DefDatabase<JobDef>.GetNamedSilentFail("SnapOut_SnappingOutJob");
            _snapActuallyRecoverJob = DefDatabase<JobDef>.GetNamedSilentFail("SnapOut_ActuallyRecoverJob");

            Log.Message($"[AutoWorkScheduler] Snap Out! bridge active on {wg.workType?.defName} (priorityInType={wg.priorityInType}).");
        }

        public static bool IsCalmableMentalBreak(Pawn p)
        {
            if (!_resolvedSnapOut) EnsureSnapOut();
            if (!_snapOutActive || p == null || !p.InMentalState || p.Dead || p.Downed || !p.Spawned)
                return false;

            MentalStateDef msDef = p.MentalStateDef;
            if (msDef == null || msDef.IsAggro)
                return false;

            // Skip pawns already calmed and walking back to recover
            JobDef curJob = p.CurJobDef;
            if (curJob != null && (curJob == _snapGoToSafetyJob || curJob == _snapSnappingOutJob || curJob == _snapActuallyRecoverJob))
                return false;

            string defName = msDef.defName;
            return defName != "RunWild" && defName != "SocialFighting";
        }
    }
}
