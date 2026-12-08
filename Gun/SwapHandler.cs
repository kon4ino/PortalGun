using PortalGun.Aim;
using PortalGun.Audio;
using PortalGun.Portals;
using UnityEngine;

namespace PortalGun.Gun
{
    internal sealed class SwapHandler : MonoBehaviour
    {
        private void Update()
        {
            if (!AimHandler.HasHero || GameManager.instance.isPaused)
                return;

            var settings = PortalGunMod.GS;

            if (settings.keybinds.SwapNail.WasPressed)
            {
                settings.ShowGun = !settings.ShowGun;
                if (settings.ShowGun)
                    SoundManager.Play("gun_powerup", 0.4f);
            }

            if (settings.ShowGun && settings.keybinds.SwapPortal.WasPressed)
            {
                bool blue = PortalManager.SwapPortal();
                GunHandler.CoreColor = PortalColors.Local(blue);
            }
        }
    }
}
