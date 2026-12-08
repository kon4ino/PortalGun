using PortalGun.Portals;
using UnityEngine;

namespace PortalGun.Travel
{
    internal static class HeroMotion
    {
        private const float RunSpeed = 7f;
        private const float FlingDrag = 1.5f;
        private const float FlingGrace = 0.1f;
        private const float SidewaysAfterCancelTime = 0.5f;
        private const float HeroGravityScale = 0.79f;
        private const float MaxFallSpeed = 21f;

        private static float flingX;
        private static float flingUp;
        private static float flingDown;
        private static float flingStart;
        private static float superDashDirection;
        private static readonly RaycastHit2D[] ceilingBuffer = new RaycastHit2D[1];

        private static bool InGrace => Time.time - flingStart < FlingGrace;

        public static void Install()
        {
            On.HeroController.Move += OnMove;
            On.HeroController.FixedUpdate += OnHeroFixedUpdate;
        }

        public static void Uninstall()
        {
            On.HeroController.Move -= OnMove;
            On.HeroController.FixedUpdate -= OnHeroFixedUpdate;
            Stop();
        }

        public static void Launch(Vector2 velocity, bool fallAfterCancel)
        {
            flingX = Mathf.Abs(velocity.x) > RunSpeed ? velocity.x : 0f;
            flingUp = velocity.y > 0.5f ? velocity.y : 0f;
            flingDown = fallAfterCancel && velocity.y < -0.5f ? velocity.y : 0f;
            flingStart = Time.time;
        }

        public static void Stop()
        {
            CancelLaunch();
            superDashDirection = 0f;
        }

        public static void CancelLaunch()
        {
            flingX = 0f;
            flingUp = 0f;
            flingDown = 0f;
        }

        public static void SetSuperDashDirection(float direction) => superDashDirection = direction;

        public static void FaceAlong(HeroController hero, Vector2 velocity)
        {
            if (velocity.x > 0.5f)
                hero.FaceRight();
            else if (velocity.x < -0.5f)
                hero.FaceLeft();
        }

        private static void OnHeroFixedUpdate(On.HeroController.orig_FixedUpdate orig, HeroController self)
        {
            orig(self);

            KeepSuperDashDirection(self);
            KeepFallingAfterCancel(self);
            KeepSidewaysAfterCancel(self);
            KeepFlyingUp(self);
        }

        private static void KeepFlyingUp(HeroController hero)
        {
            if (flingUp <= 0f)
                return;

            HeroControllerStates state = hero.cState;
            bool interrupted = state.doubleJumping || state.dashing || state.wallSliding || state.hazardRespawning
                || (hero.controlReqlinquished && !InGrace);
            if (interrupted)
            {
                flingUp = 0f;
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (HitsCeiling(hero, flingUp * dt + 0.05f))
            {
                flingUp = 0f;
                return;
            }

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            body.velocity = new Vector2(body.velocity.x, flingUp);
            flingUp -= Gravity(body) * dt;
        }

        private static void KeepFallingAfterCancel(HeroController hero)
        {
            if (flingDown >= 0f)
                return;

            HeroControllerStates state = hero.cState;
            bool interrupted = (state.onGround && !InGrace) || state.doubleJumping || state.dashing
                || state.wallSliding || state.hazardRespawning;
            if (interrupted)
            {
                flingDown = 0f;
                return;
            }

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            body.velocity = new Vector2(body.velocity.x, flingDown);
            flingDown = Mathf.Max(flingDown - Gravity(body) * Time.fixedDeltaTime, -MaxFallSpeed);
        }

        private static void KeepSidewaysAfterCancel(HeroController hero)
        {
            if (flingX == 0f || !hero.controlReqlinquished)
                return;
            if (Time.time - flingStart > SidewaysAfterCancelTime)
                return;

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            body.velocity = new Vector2(flingX, body.velocity.y);
        }

        private static void KeepSuperDashDirection(HeroController hero)
        {
            if (superDashDirection == 0f)
                return;

            if (!hero.cState.superDashing)
            {
                superDashDirection = 0f;
                return;
            }

            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            float vx = body.velocity.x;
            if (Mathf.Abs(vx) > 0.1f && Mathf.Sign(vx) != superDashDirection)
                body.velocity = new Vector2(-vx, body.velocity.y);
        }

        private static void OnMove(On.HeroController.orig_Move orig, HeroController self, float moveDirection)
        {
            if (flingX == 0f)
            {
                orig(self, moveDirection);
                return;
            }

            bool landed = !InGrace && (self.cState.onGround || self.cState.touchingWall);
            if (landed || self.cState.dashing)
            {
                flingX = 0f;
                orig(self, moveDirection);
                return;
            }

            flingX *= Mathf.Exp(-FlingDrag * Time.fixedDeltaTime);
            if (Mathf.Abs(flingX) < RunSpeed)
            {
                flingX = 0f;
                orig(self, moveDirection);
                return;
            }

            Rigidbody2D body = self.GetComponent<Rigidbody2D>();
            body.velocity = new Vector2(flingX, body.velocity.y);
        }

        private static float Gravity(Rigidbody2D body)
        {
            float scale = body.gravityScale > 0.01f ? body.gravityScale : HeroGravityScale;
            return -Physics2D.gravity.y * scale;
        }

        private static bool HitsCeiling(HeroController hero, float distance)
        {
            Bounds bounds = hero.GetComponent<Collider2D>().bounds;
            Vector2 size = new(bounds.size.x * 0.9f, bounds.size.y * 0.5f);
            Vector2 origin = new(bounds.center.x, bounds.max.y - size.y / 2f);
            return Physics2D.BoxCast(origin, size, 0f, Vector2.up, PortalMath.Solid, ceilingBuffer, distance) > 0;
        }
    }
}
