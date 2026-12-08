using Modding.Converters;
using Newtonsoft.Json;

namespace PortalGun.Settings
{
    public class GlobalSettings
    {
        public bool ShowGun = true;
        public bool ShowAimRay = false;
        public bool InteriorPortals = false;
        public bool InstantTeleport = true;
        public bool BossTeleport = true;
        public bool BeamTeleportsMobs = false;
        public bool RememberMovedEnemies = true;
        public bool RememberRemoveFromHome = false;
        public bool RememberResetOnBench = false;
        public bool PrivatePortals = false;
        public bool PlacePortalsOnDangerousSurfaces = false;
        public float MaxAimDistance = 30f;
        public float SoundVolume = 1f;

        [JsonConverter(typeof(PlayerActionSetConverter))]
        public KeyBinds keybinds = new();
    }
}