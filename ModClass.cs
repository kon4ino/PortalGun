using Modding;
using PortalGun.Audio;
using PortalGun.Aim;
using PortalGun.Gun;
using PortalGun.Portals;
using PortalGun.Settings;
using PortalGun.Travel;
using Satchel.BetterMenus;
using UnityEngine;

//mod by ino_ (kon4ino), 1.0.0.0

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PortalGun.HKMP")]
namespace PortalGun
{
    public class PortalGunMod : Mod, ICustomMenuMod, ITogglableMod, IGlobalSettings<GlobalSettings>, ILocalSettings<LocalSettings>
    {
        internal static PortalGunMod Instance;
        public static GlobalSettings GS = new();

        private Menu menu;
        private GameObject root;

        public PortalGunMod() : base("PortalGun") { }
        public override string GetVersion() => "1.0.0.0";

        internal static void LogInfo(string message) => Instance?.Log(message);

        #region СОХРАНЕНИЕ
        public void OnLoadGlobal(GlobalSettings settings) => GS = settings;
        public GlobalSettings OnSaveGlobal() => GS;

        public void OnLoadLocal(LocalSettings settings) => PortalManager.LoadLocalRecords(settings?.Portals);
        public LocalSettings OnSaveLocal() => new() { Portals = PortalManager.GetLocalRecordsForSave() };
        #endregion СОХРАНЕНИЕ

        #region ЗАГРУЗКА / ВЫГРУЗКА
        public override void Initialize()
        {
            Instance = this;
            if (root != null)
                return;

            root = new GameObject("PortalGun");
            Object.DontDestroyOnLoad(root);

            root.AddComponent<SoundManager>();
            root.AddComponent<AimHandler>();
            root.AddComponent<AimRay>();
            root.AddComponent<GunHandler>();
            root.AddComponent<SwapHandler>();
            root.AddComponent<AttackHandler>();
            root.AddComponent<PortalManager>();
            root.AddComponent<HeroTeleporter>();
            root.AddComponent<EnemyTeleporter>();
            root.AddComponent<ProjectileTeleporter>();
        }

        public void Unload()
        {
            if (root != null)
                Object.Destroy(root);
            root = null;
        }
        #endregion ЗАГРУЗКА / ВЫГРУЗКА

        #region МЕНЮ
        public bool ToggleButtonInsideMenu => true;

        public MenuScreen GetMenuScreen(MenuScreen modListMenu, ModToggleDelegates? toggleDelegates)
        {
            menu ??= new Menu("PortalGun", new Element[]
            {
                Blueprints.CreateToggle(toggleDelegates.Value, "Enable Mod", "Toggle mod"),

                new CustomSlider
                (
                    name: "Sound Volume",
                    storeValue: value => GS.SoundVolume = value / 50f,
                    loadValue: () => GS.SoundVolume * 50f,
                    minValue: 0,
                    maxValue: 100,
                    wholeNumbers: true
                ),

                new CustomSlider
                (
                    name: "Beam Distance",
                    storeValue: value => GS.MaxAimDistance = value,
                    loadValue: () => GS.MaxAimDistance,
                    minValue: 0,
                    maxValue: 999,
                    wholeNumbers: true
                ),

                new KeyBind(name: "Swap Nail/PortalGun Key", playerAction: GS.keybinds.SwapNail),
                new KeyBind(name: "Swap Portals Key", playerAction: GS.keybinds.SwapPortal),
                new KeyBind(name: "Portal Immunity Key", playerAction: GS.keybinds.PortalImmunity),

                OnOff("Cross-Scene Portals", "Portals persist across rooms",
                    () => GS.InteriorPortals, on => GS.InteriorPortals = on),

                OnOff("Instant Teleport", "Skip screen fade on room teleport",
                    () => GS.InstantTeleport, on => GS.InstantTeleport = on),

                OnOff("Boss Teleport", "Portals can teleport bosses",
                    () => GS.BossTeleport, on => GS.BossTeleport = on),

                OnOff("Beam Teleports Mobs", "A mob hit by the beam exits the other portal",
                    () => GS.BeamTeleportsMobs, on => GS.BeamTeleportsMobs = on),

                OnOff("Private Portals", "HKMP host: players can only enter their own portals",
                    () => GS.PrivatePortals, on =>
                    {
                        GS.PrivatePortals = on;
                        PortalSync.RaiseHostSettingsChanged();
                    }),

                new TextPanel("Mobs Memory", 1200f, 60),

                OnOff("Remember Moved Mobs", "Mobs sent to another room stay there until they die",
                    () => GS.RememberMovedEnemies, on => GS.RememberMovedEnemies = on),

                new TextPanel("The settings provided below do not work unless «Remember Moved Mobs» is enabled", 1200f, 30),

                OnOff("Remove From Home Room", "A moved enemy no longer appears in its own room",
                    () => GS.RememberRemoveFromHome, on => GS.RememberRemoveFromHome = on),

                OnOff("Reset On Bench", "Resting on a bench sends moved enemies home",
                    () => GS.RememberResetOnBench, on => GS.RememberResetOnBench = on),

                new TextPanel("Place Portals", 1200f, 60),

                OnOff("On dangerous surfaces", "Allow portals to be placed on surfaces that deal damage",
                    () => GS.PlacePortalsOnDangerousSurfaces, on => GS.PlacePortalsOnDangerousSurfaces = on),

                new TextPanel("", 1200f, 60),

                new MenuButton("Reset To Defaults", "Return every setting and key to its default value", _ =>
                {
                    GS.ResetToDefaults();
                    PortalSync.RaiseHostSettingsChanged();
                    menu.Update();
                }),
            });

            return menu.GetMenuScreen(modListMenu);
        }

        private static HorizontalOption OnOff(string name, string description, System.Func<bool> get, System.Action<bool> set)
        {
            return new HorizontalOption
            (
                name: name,
                description: description,
                values: new[] { "Off", "On" },
                applySetting: index => set(index == 1),
                loadSetting: () => get() ? 1 : 0
            );
        }
        #endregion МЕНЮ
    }
}
