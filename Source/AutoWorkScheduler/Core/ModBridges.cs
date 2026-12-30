using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace AutoWorkScheduler
{
    /// <summary>Everything that looks up another mod's content. All of it is optional.</summary>
    internal static class ModBridges
    {
        private const string SearchAndRescuePackageId = "ch4acko3.searchandrescue";
        private const string WeatheringPackageId = "jongsh.weathering";
        private const string SnapOutWorkGiverDefName = "SnapOut_CalmPawnDownWorkgiver";
        /// <summary>Lets butchers slaughter animals. Players can switch it off.</summary>
        internal const string JobSplitterSlaughterGiver = "JS_ButcherSlaughter";
        internal const string ComplexJobsMergeGiver = "FSFHaulMerge";
        private static bool _resolvedSnapOut;
        private static bool _snapOutActive;
        private static JobDef _snapGoToSafetyJob;
        private static JobDef _snapSnappingOutJob;
        private static JobDef _snapActuallyRecoverJob;
        private static Type _guestGroupType;
        private static Type _guestCompType;
        private static AccessTools.FieldRef<object, bool> _entertainGuest;
        private static AccessTools.FieldRef<object, bool> _befriendGuest;
        private static AccessTools.FieldRef<object, bool> _guestArrived;
        private static Type _fishingZoneType;
        private static Func<object, bool> _fishingAllowed;
        private static Type _shootingRangeType;
        private static Type _martialArtsType;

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
                {
                    // The others are about a colonist. A rescue point is only a place.
                    if (dd.targetType == TargetType.Thing) SearchAndRescueOrders.Add(dd);
                }
                else if (string.Equals(pkg, WeatheringPackageId, StringComparison.OrdinalIgnoreCase))
                    WeatheringOrders.Add(dd);
            }
        }

        public static void ResolveHospitality()
        {
            // The full name matters: the game has its own LordJob_VisitColony.
            Type group = AccessTools.TypeByName("Hospitality.LordJob_VisitColony");
            if (group == null) return;

            Type comp = AccessTools.TypeByName("Hospitality.CompGuest");
            if (comp == null || AccessTools.Field(comp, "entertain")?.FieldType != typeof(bool)
                || AccessTools.Field(comp, "makeFriends")?.FieldType != typeof(bool)
                || AccessTools.Field(comp, "arrived")?.FieldType != typeof(bool))
            {
                Log.Warning("[AutoWorkScheduler] Hospitality has changed, so guests are not counted.");
                return;
            }
            _entertainGuest = AccessTools.FieldRefAccess<bool>(comp, "entertain");
            _befriendGuest = AccessTools.FieldRefAccess<bool>(comp, "makeFriends");
            _guestArrived = AccessTools.FieldRefAccess<bool>(comp, "arrived");
            _guestCompType = comp;
            _guestGroupType = group;
        }

        /// <summary>Guests the player chose to entertain or make friends with. Colonists leave the others alone.</summary>
        public static int CountGuestsToTalkTo(Map map)
        {
            if (_guestGroupType == null) return 0;

            int count = 0;
            List<Lord> groups = map.lordManager.lords;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i].LordJob?.GetType() != _guestGroupType) continue;
                List<Pawn> guests = groups[i].ownedPawns;
                for (int j = 0; j < guests.Count; j++)
                    if (WantsCompany(guests[j])) count++;
            }
            return count;
        }

        /// <summary>For Vanilla Fishing Expanded without Odyssey. With Odyssey it uses the game's own zones.</summary>
        public static void ResolveFishing()
        {
            _fishingZoneType = AccessTools.TypeByName("VCE_Fishing.Zone_Fishing");
            if (_fishingZoneType == null) return;

            try
            {
                _fishingAllowed = VehicleBridge.Reader<bool>(_fishingZoneType, "AllowFishing");
            }
            catch (Exception e)
            {
                Log.Warning($"[AutoWorkScheduler] Vanilla Fishing Expanded has changed, so every fishing zone counts, even one that is off: {e.Message}");
            }
        }

        public static bool IsOpenFishingZone(Zone zone) =>
            _fishingZoneType != null && zone.GetType() == _fishingZoneType && zone.cells.Count > 0
            && (_fishingAllowed == null || _fishingAllowed(zone));

        /// <summary>For Misc. Training.</summary>
        public static void ResolvePracticeTargets()
        {
            _shootingRangeType = AccessTools.TypeByName("TrainingFacility.Building_ShootingRange");
            _martialArtsType = AccessTools.TypeByName("TrainingFacility.Building_MartialArtsTarget");
            if (_shootingRangeType == null || _martialArtsType == null)
                Log.Warning("[AutoWorkScheduler] Misc. Training has changed, so some of its targets are not counted.");
        }

        public static bool IsPracticeTarget(Building building) =>
            _shootingRangeType?.IsInstanceOfType(building) == true || _martialArtsType?.IsInstanceOfType(building) == true;

        private static bool WantsCompany(Pawn guest)
        {
            if (!guest.Spawned || guest.Downed || guest.InMentalState) return false;
            List<ThingComp> comps = guest.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (comp.GetType() == _guestCompType)
                    return _guestArrived(comp) && (_entertainGuest(comp) || _befriendGuest(comp));
            }
            return false;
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
