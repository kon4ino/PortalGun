using Modding.Converters;
using Newtonsoft.Json;

namespace PortalGun.Settings
{
    public class GlobalSettings
    {
        public bool ShowGun = true;
        public bool ShowAimRay = false;
        public bool InteriorPortals = true;
        public bool InstantTeleport = true;
        public bool BossTeleport = true;
        public bool BeamTeleportsMobs = false;
        public bool RememberMovedEnemies = true;
        public bool RememberRemoveFromHome = false;
        public bool RememberResetOnBench = false;
        public bool PrivatePortals = false;
        public bool PlacePortalsOnDangerousSurfaces = false;
        public float MaxAimDistance = 50f;
        public float SoundVolume = 1f;

        [JsonConverter(typeof(PlayerActionSetConverter))]
        public KeyBinds keybinds = new();

        public void ResetToDefaults()
        {
            GlobalSettings defaults = new();

            ShowGun = defaults.ShowGun;
            ShowAimRay = defaults.ShowAimRay;
            InteriorPortals = defaults.InteriorPortals;
            InstantTeleport = defaults.InstantTeleport;
            BossTeleport = defaults.BossTeleport;
            BeamTeleportsMobs = defaults.BeamTeleportsMobs;
            RememberMovedEnemies = defaults.RememberMovedEnemies;
            RememberRemoveFromHome = defaults.RememberRemoveFromHome;
            RememberResetOnBench = defaults.RememberResetOnBench;
            PrivatePortals = defaults.PrivatePortals;
            PlacePortalsOnDangerousSurfaces = defaults.PlacePortalsOnDangerousSurfaces;
            MaxAimDistance = defaults.MaxAimDistance;
            SoundVolume = defaults.SoundVolume;

            defaults.keybinds.Destroy();
            keybinds.Reset();
        }
    }
}