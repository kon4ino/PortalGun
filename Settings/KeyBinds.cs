using InControl;

namespace PortalGun.Settings
{
    public class KeyBinds : PlayerActionSet
    {
        public PlayerAction SwapNail;
        public PlayerAction SwapPortal;
        public PlayerAction PortalImmunity;

        public KeyBinds()
        {
            SwapNail = CreatePlayerAction("Swap between nail and portal gun");
            SwapNail.AddDefaultBinding(Key.R);
            SwapPortal = CreatePlayerAction("Swap between portals");
            SwapPortal.AddDefaultBinding(Key.D);
            PortalImmunity = CreatePlayerAction("Toggle portal immunity");
            PortalImmunity.AddDefaultBinding(Key.H);
        }
    }
}