using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Finds turrets that need ammo with Combat Extended, which replaces the game's turrets with its own.</summary>
    internal static class CombatExtendedBridge
    {
        private static Type _turretType;
        private static Func<object, bool> _isReloading;
        private static Func<object, bool> _hasMagazine;
        private static Func<object, bool> _usesAmmo;
        private static Func<object, ThingDef> _wantedAmmo;
        private static Func<object, int> _rounds;
        private static Func<object, int> _size;
        private static Func<object, CompMannable> _gunner;

        public static void Resolve()
        {
            _turretType = null;
            Type turret = AccessTools.TypeByName("CombatExtended.Building_TurretGunCE");
            if (turret == null) return;

            try
            {
                _isReloading = VehicleBridge.Reader<bool>(turret, "isReloading");
                _hasMagazine = VehicleBridge.Reader<bool>(turret, "CompAmmo.HasMagazine");
                _usesAmmo = VehicleBridge.Reader<bool>(turret, "CompAmmo.UseAmmo");
                _wantedAmmo = VehicleBridge.Reader<ThingDef>(turret, "CompAmmo.SelectedAmmo");
                _rounds = VehicleBridge.Reader<int>(turret, "CompAmmo.CurMagCount");
                _size = VehicleBridge.Reader<int>(turret, "CompAmmo.MagSize");
                _gunner = VehicleBridge.Reader<CompMannable>(turret, "MannableComp");
                _turretType = turret;
            }
            catch (Exception e)
            {
                GiveUp(e);
            }
        }

        public static bool IsTurret(Building b) => _turretType != null && _turretType.IsInstanceOfType(b);

        /// <returns>True when the turret was counted as low on ammo.</returns>
        public static bool CountAmmo(Building b, Map map, ColonyMapMetrics m)
        {
            if (!IsTurret(b)) return false;
            try
            {
                return CanBeFilled(b, map) && m.AddMagazine(_rounds(b), _size(b), _gunner(b) != null);
            }
            catch (Exception e)
            {
                GiveUp(e);
                return false;
            }
        }

        /// <summary>The same turrets that CountAmmo counts as critical.</summary>
        public static bool IsOutOfAmmo(Building b, Map map) =>
            IsTurret(b) && CanBeFilled(b, map) && ColonyMapMetrics.IsMagazineUrgent(_rounds(b), _gunner(b) != null);

        // As in the mod: only with the chosen kind of ammo, unless the player switched ammo off. Power does not matter.
        private static bool CanBeFilled(Building b, Map map) =>
            _hasMagazine(b) && !_isReloading(b) && !b.IsForbidden(Faction.OfPlayer)
            && (!_usesAmmo(b) || (_wantedAmmo(b) is ThingDef ammo && ColonyMapScanner.IsOnMap(ammo, map))) && ColonyMapScanner.IsInReach(b);

        private static void GiveUp(Exception e)
        {
            _turretType = null;
            Log.Warning($"[AutoWorkScheduler] Combat Extended has changed, so its turrets are not counted: {e.Message}");
        }
    }
}
