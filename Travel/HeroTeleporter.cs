using System.Collections.Generic;
using System.Linq;
using PortalGun.Aim;
using PortalGun.Audio;
using PortalGun.Portals;
using UnityEngine;

namespace PortalGun.Travel
{
    internal sealed class HeroTeleporter : MonoBehaviour
    {
        #region НАСТРОЙКИ
        private const float TouchDistance = 0.12f;
        private const float LeaveDistance = 0.4f;
        private const float IntoSpeed = 0.1f;
        private const float LookAhead = 1.5f;
        private const float CameraSnapDistance = 4f;
        private const float ExitCooldown = 0.1f;
        private const float FailedTravelCooldown = 1f;
        private const float RespawnGrace = 0.5f;
        internal const float ExitGap = 0.05f;
        internal const float MinExitSpeed = 3f;
        internal const bool KeepOffset = true;

        private const float SuperDashExitJump = 26f;
        private const float MaxSuperDashExit = 22f;
        private const float DiveExitJump = 28f;
        #endregion НАСТРОЙКИ

        private static readonly Collider2D[] overlapBuffer = new Collider2D[1];

        public static bool Immune { get; private set; }

        private Portal lastExit;
        private Vector2 previousVelocity;
        private float nextTeleportTime;

        private bool respawnLock;
        private bool wasRespawning;
        private float respawnEndTime;

        internal static string CurrentScene() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        #region ХУКИ
        private void Awake() => HeroMotion.Install();

        private void OnDestroy() => HeroMotion.Uninstall();
        #endregion ХУКИ

        #region АВАРИЙНАЯ КНОПКА
        private void Update()
        {
            if (!AimHandler.HasHero || GameManager.instance.isPaused)
                return;
            if (!PortalGunMod.GS.keybinds.PortalImmunity.WasPressed)
                return;

            Immune = !Immune;
            lastExit = null;
            SoundManager.PlayRandom(Immune ? "portal_close" : "portal_open_blue", 0.22f);
        }
        #endregion АВАРИЙНАЯ КНОПКА

        #region ПРОВЕРКА ВХОДА
        private void FixedUpdate()
        {
            HeroController hero = HeroController.instance;

            if (CrossSceneTravel.InProgress)
            {
                if (CrossSceneTravel.Tick(hero, out Portal exit, out Vector2 exitVelocity))
                    JustExited(exit, exitVelocity);
                return;
            }

            TrackHazardRespawn(hero);
            if (!CanTeleport(hero))
            {
                previousVelocity = Vector2.zero;
                return;
            }

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            List<Portal> portals = PortalManager.AllPortals();

            if (portals.Count > 0)
            {
                Bounds bounds = hero.GetComponent<Collider2D>().bounds;

                if (lastExit != null && !PortalMath.IsNear(lastExit, bounds, LeaveDistance))
                    lastExit = null;

                bool awayFromPortals = !portals.Any(portal => PortalMath.IsNear(portal, bounds, LeaveDistance));
                if (respawnLock && Time.time >= respawnEndTime + RespawnGrace && awayFromPortals)
                    respawnLock = false;

                if (!respawnLock && Time.time >= nextTeleportTime)
                    TryEnterAny(hero, body, bounds, body.velocity);
            }

            previousVelocity = body.velocity;
        }

        private void JustExited(Portal exit, Vector2 velocity)
        {
            lastExit = exit;
            nextTeleportTime = Time.time + ExitCooldown;
            previousVelocity = velocity;
        }

        private void TryEnterAny(HeroController hero, Rigidbody2D body, Bounds bounds, Vector2 velocity)
        {
            foreach (string owner in PortalManager.OwnersInRoom())
            {
                if (!PortalRules.CanUse(owner))
                    continue;

                if (PortalManager.TryGetPair(owner, out Portal blue, out Portal orange))
                {
                    if (lastExit != blue && IsEntering(blue, bounds, velocity))
                    {
                        Teleport(hero, body, bounds, blue, orange);
                        return;
                    }
                    if (lastExit != orange && IsEntering(orange, bounds, velocity))
                    {
                        Teleport(hero, body, bounds, orange, blue);
                        return;
                    }
                    continue;
                }

                if (!PortalGunMod.GS.InteriorPortals)
                    continue;

                Portal here = blue != null ? blue : orange;
                PortalRecord there = PortalManager.FindRecord(owner, blue == null);
                bool pairInOtherRoom = there != null && there.Scene != CurrentScene();

                if (pairInOtherRoom && lastExit != here && IsEntering(here, bounds, velocity))
                {
                    if (CrossSceneTravel.Begin(hero, body, bounds, here, there, previousVelocity))
                        lastExit = null;
                    else
                        nextTeleportTime = Time.time + FailedTravelCooldown;
                    return;
                }
            }
        }

        private void TrackHazardRespawn(HeroController hero)
        {
            bool respawning = hero != null && hero.cState.hazardRespawning;

            if (respawning)
                respawnLock = true;
            if (wasRespawning && !respawning)
                respawnEndTime = Time.time;

            wasRespawning = respawning;
        }

        private static bool CanTeleport(HeroController hero)
        {
            if (hero == null || Immune || !AimHandler.HasHero || GameManager.instance.isPaused)
                return false;

            bool usingAbility = hero.cState.superDashing || hero.cState.spellQuake;
            bool hasControl = !hero.controlReqlinquished || usingAbility;
            return hasControl && !hero.cState.hazardRespawning;
        }

        private static bool IsEntering(Portal portal, Bounds bounds, Vector2 velocity)
        {
            Vector2 normal = portal.Normal;

            float intoSpeed = Mathf.Max(0f, -Vector2.Dot(velocity, normal));
            float reach = TouchDistance + intoSpeed * Time.fixedDeltaTime * LookAhead;

            if (!PortalMath.IsNear(portal, bounds, reach))
                return false;

            if (intoSpeed > IntoSpeed)
                return true;

            if (!PortalMath.IsNear(portal, bounds, TouchDistance))
                return false;

            bool pushingInto = Vector2.Dot(InputDirection(), normal) < -0.5f;
            bool standingOnFloorPortal = normal.y > 0.7f;
            return pushingInto || standingOnFloorPortal;
        }

        private static Vector2 InputDirection()
        {
            var input = InputHandler.Instance.inputActions;
            float x = (input.right.IsPressed ? 1f : 0f) - (input.left.IsPressed ? 1f : 0f);
            float y = (input.up.IsPressed ? 1f : 0f) - (input.down.IsPressed ? 1f : 0f);
            return new Vector2(x, y).normalized;
        }
        #endregion ПРОВЕРКА ВХОДА

        #region ТЕЛЕПОРТ
        private void Teleport(HeroController hero, Rigidbody2D body, Bounds bounds, Portal from, Portal to)
        {
            Vector2 exitNormal = to.Normal;
            Vector2 incoming = PortalMath.IncomingVelocity(body.velocity, previousVelocity, from.Normal);
            Vector2 velocityOut = PortalMath.ExitVelocity(from.Normal, exitNormal, incoming, MinExitSpeed);

            bool superDash = hero.cState.superDashing;
            bool wallExit = Mathf.Abs(exitNormal.x) >= Mathf.Abs(exitNormal.y);
            float wallExitDirection = Mathf.Sign(exitNormal.x);

            if (superDash)
            {
                if (wallExit)
                    velocityOut = new Vector2(wallExitDirection * Mathf.Abs(incoming.x), 0f);
                else if (exitNormal.y > 0f)
                    velocityOut = Vector2.up * SuperDashExitJump;
                else
                    velocityOut = Vector2.ClampMagnitude(velocityOut, MaxSuperDashExit);
            }

            bool diving = hero.cState.spellQuake && !superDash;
            bool floorExit = exitNormal.y > Mathf.Abs(exitNormal.x);
            bool keepDiving = diving && !floorExit;

            if (diving)
                velocityOut = keepDiving ? new Vector2(0f, incoming.y) : Vector2.up * DiveExitJump;

            Vector2 exitCenter = PortalMath.ExitCenter(from, to.Center, exitNormal, bounds, ExitGap, KeepOffset);
            bool exitBlocked = Physics2D.OverlapBox(exitCenter, (Vector2)bounds.size * 0.95f, 0f, PortalMath.Solid, overlapBuffer) > 0;
            if (exitBlocked)
                return;

            Vector2 centerOffset = (Vector2)bounds.center - body.position;
            Vector2 newPosition = exitCenter - centerOffset;
            float jumpDistance = Vector2.Distance(body.position, newPosition);

            bool keepDashing = superDash && wallExit;
            if (keepDashing)
                HeroAbilities.ContinueSuperDash(hero, wallExitDirection);
            else if (superDash)
                HeroAbilities.StopSuperDash(hero);

            if (diving && !keepDiving)
                HeroAbilities.StopQuake(hero);

            body.position = newPosition;
            hero.transform.position = new Vector3(newPosition.x, newPosition.y, hero.transform.position.z);
            body.velocity = velocityOut;

            if (jumpDistance > CameraSnapDistance)
                SnapCamera();

            HeroMotion.FaceAlong(hero, velocityOut);
            HeroMotion.Launch(velocityOut, superDash && !wallExit);
            if (keepDashing || keepDiving)
                HeroMotion.CancelLaunch();

            JustExited(to, velocityOut);

            from.Burst();
            to.Burst();
            SoundManager.PlayRandom("portal_enter", 0.16f);
            SoundManager.PlayRandom("portal_exit", 0.16f);
        }

        internal static void SnapCamera()
        {
            CameraController camera = GameCameras.instance != null ? GameCameras.instance.cameraController : null;
            if (camera != null)
                camera.PositionToHero(false);
        }
        #endregion ТЕЛЕПОРТ
    }
}
