using PortalGun.Audio;
using PortalGun.Portals;
using UnityEngine;

namespace PortalGun.Travel
{
    internal static class CrossSceneTravel
    {
        private const float MaxCrossSceneExit = 24f;
        private const float ArrivalTimeout = 15f;
        private const float WaitForExitPortal = 0.5f;

        private sealed class PendingArrival
        {
            public string Scene;
            public string ExitOwner;
            public bool ExitBlue;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Started;
            public float Arrived = -1f;
            public bool CameraSnapped;
        }

        private static PendingArrival pending;

        public static bool InProgress => pending != null;

        public static bool Begin(HeroController hero, Rigidbody2D body, Bounds bounds, Portal from, PortalRecord to, Vector2 previousVelocity)
        {
            if (string.IsNullOrEmpty(to.EntryGate))
            {
                PortalGunMod.LogInfo($"[CrossScene] no door found in room {to.Scene}, cannot travel there");
                return false;
            }

            Vector2 incoming = PortalMath.IncomingVelocity(body.velocity, previousVelocity, from.Normal);
            Vector2 velocityOut = PortalMath.ExitVelocity(from.Normal, to.Normal, incoming, HeroTeleporter.MinExitSpeed);

            if (hero.cState.superDashing)
            {
                HeroAbilities.StopSuperDash(hero);
                velocityOut = Vector2.ClampMagnitude(velocityOut, MaxCrossSceneExit);
            }
            else if (hero.cState.spellQuake)
            {
                HeroAbilities.StopQuake(hero);
                velocityOut = Vector2.ClampMagnitude(velocityOut, MaxCrossSceneExit);
            }

            Vector2 exitCenter = PortalMath.ExitCenter(from, to.Center, to.Normal, bounds, HeroTeleporter.ExitGap, HeroTeleporter.KeepOffset);
            Vector2 centerOffset = (Vector2)bounds.center - body.position;

            pending = new PendingArrival
            {
                Scene = to.Scene,
                ExitOwner = to.Owner,
                ExitBlue = to.Blue,
                Position = exitCenter - centerOffset,
                Velocity = velocityOut,
                Started = Time.time
            };

            HeroMotion.Stop();
            from.Burst();
            SoundManager.PlayRandom("portal_enter", 0.16f);

            bool instant = PortalGunMod.GS.InstantTeleport;
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = to.Scene,
                EntryGateName = to.EntryGate,
                HeroLeaveDirection = GlobalEnums.GatePosition.unknown,
                EntryDelay = 0f,
                PreventCameraFadeOut = instant,
                WaitForSceneTransitionCameraFade = !instant,
                Visualization = GameManager.SceneLoadVisualizations.Default,
                AlwaysUnloadUnusedAssets = false
            });

            return true;
        }

        public static bool Tick(HeroController hero, out Portal exit, out Vector2 velocity)
        {
            exit = null;
            velocity = Vector2.zero;

            if (Time.time - pending.Started > ArrivalTimeout)
            {
                PortalGunMod.LogInfo($"[CrossScene] travel to {pending.Scene} did not finish, cancelled");
                pending = null;
                return false;
            }

            if (hero == null || HeroTeleporter.CurrentScene() != pending.Scene)
                return false;

            if (pending.Arrived < 0f)
                pending.Arrived = Time.time;

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            HoldHeroAtExit(hero, body);

            if (hero.cState.transitioning)
                return false;

            exit = PortalManager.Find(pending.ExitOwner, pending.ExitBlue);
            bool stillLoading = exit == null && Time.time - pending.Arrived < WaitForExitPortal;
            if (stillLoading)
                return false;

            velocity = pending.Velocity;
            body.velocity = velocity;
            HeroMotion.FaceAlong(hero, velocity);
            HeroMotion.Launch(velocity, false);

            if (exit != null)
                exit.Burst();
            SoundManager.PlayRandom("portal_exit", 0.16f);

            pending = null;
            return true;
        }

        private static void HoldHeroAtExit(HeroController hero, Rigidbody2D body)
        {
            body.position = pending.Position;
            hero.transform.position = new Vector3(pending.Position.x, pending.Position.y, hero.transform.position.z);
            body.velocity = Vector2.zero;

            if (!pending.CameraSnapped)
            {
                HeroTeleporter.SnapCamera();
                pending.CameraSnapped = true;
            }
        }
    }
}
