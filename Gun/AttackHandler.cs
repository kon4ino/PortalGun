using PortalGun.Aim;
using PortalGun.Audio;
using PortalGun.Portals;
using PortalGun.Travel;
using UnityEngine;

namespace PortalGun.Gun
{
    internal sealed class AttackHandler : MonoBehaviour
    {
        private const float FireCooldown = 0.3f;
        private const float MuzzleDistance = 0.9f;

        internal enum ShotHit { Nothing, Wall, Enemy }

        private float nextFireTime;

        private static bool GunOut => PortalGunMod.GS.ShowGun;

        #region ХУКИ
        private void Awake()
        {
            On.HeroController.DoAttack += OnDoAttack;
            On.HeroController.CanNailCharge += OnCanNailCharge;
            On.HeroController.CanDreamNail += OnCanDreamNail;
        }

        private void OnDestroy()
        {
            On.HeroController.DoAttack -= OnDoAttack;
            On.HeroController.CanNailCharge -= OnCanNailCharge;
            On.HeroController.CanDreamNail -= OnCanDreamNail;
        }

        private void OnDoAttack(On.HeroController.orig_DoAttack orig, HeroController self)
        {
            if (!GunOut)
            {
                orig(self);
                return;
            }

            if (Time.time < nextFireTime)
                return;

            nextFireTime = Time.time + FireCooldown;
            Fire();
        }

        private bool OnCanNailCharge(On.HeroController.orig_CanNailCharge orig, HeroController self) => !GunOut && orig(self);

        private bool OnCanDreamNail(On.HeroController.orig_CanDreamNail orig, HeroController self) => !GunOut && orig(self);
        #endregion ХУКИ

        #region ВЫСТРЕЛ
        private void Fire()
        {
            if (!AimHandler.HasHero)
                return;

            Vector2 origin = AimHandler.Origin;
            Vector2 direction = AimHandler.Direction;
            float maxDistance = PortalGunMod.GS.MaxAimDistance;

            ShotHit shot = CastShot(origin, direction, maxDistance, out RaycastHit2D hit);
            bool hitSomething = shot != ShotHit.Nothing;
            Vector2 end = hitSomething ? hit.point : origin + direction * maxDistance;

            bool pointBlank = hitSomething && hit.distance < MuzzleDistance;
            Vector2 muzzle = pointBlank ? end : GunHandler.Muzzle;

            GunHandler.Kick();
            SoundManager.PlayRandom(PortalManager.IsBlue ? "gun_fire_blue" : "gun_fire_red", 0.2f);
            ShotBeam.Spawn(transform, muzzle, end, GunHandler.CoreColor, followMuzzle: !pointBlank);

            if (shot == ShotHit.Wall)
                PortalManager.TryPlace(hit.point, hit.normal);
            else if (shot == ShotHit.Enemy && PortalGunMod.GS.BeamTeleportsMobs)
                EnemyTeleporter.BeamSend(hit.collider.GetComponent<HealthManager>(), !PortalManager.IsBlue);
        }

        internal static ShotHit CastShot(Vector2 origin, Vector2 direction, float maxDistance, out RaycastHit2D result)
        {
            foreach (RaycastHit2D hit in Physics2D.RaycastAll(origin, direction, maxDistance))
            {
                Collider2D collider = hit.collider;
                bool isTerrain = (PortalMath.TerrainMask & 1 << collider.gameObject.layer) != 0;

                if (isTerrain && !collider.isTrigger)
                {
                    result = hit;
                    return ShotHit.Wall;
                }

                if (collider.GetComponent<HealthManager>() != null)
                {
                    result = hit;
                    return ShotHit.Enemy;
                }
            }

            result = default;
            return ShotHit.Nothing;
        }
        #endregion ВЫСТРЕЛ
    }
}
