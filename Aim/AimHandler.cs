using UnityEngine;

namespace PortalGun.Aim
{
    internal sealed class AimHandler : MonoBehaviour
    {
        public static bool HasHero { get; private set; }
        public static Vector2 Origin { get; private set; }
        public static float Degrees { get; private set; }

        public static Vector2 Direction
        {
            get
            {
                float radians = Degrees * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            }
        }

        private void Update()
        {
            HeroController hero = HeroController.instance;
            HasHero = hero != null
                && InputHandler.Instance != null
                && GameManager.instance != null
                && GameManager.instance.IsGameplayScene()
                && !hero.cState.transitioning
                && !hero.cState.dead;

            if (!HasHero)
                return;

            var body = hero.GetComponent<Rigidbody2D>();
            Vector2 centerOffset = (Vector2)hero.GetComponent<Collider2D>().bounds.center - body.position;
            Origin = (Vector2)hero.transform.position + centerOffset;
            Degrees = ReadAimDegrees(hero);
        }

        public static bool LooksRight(HeroController hero)
        {
            return hero.cState.wallSliding ? !hero.cState.facingRight : hero.cState.facingRight;
        }

        private static float ReadAimDegrees(HeroController hero)
        {
            var input = InputHandler.Instance.inputActions;
            bool up = input.up.IsPressed;
            bool down = input.down.IsPressed;
            bool left = input.left.IsPressed;
            bool right = input.right.IsPressed;

            if (up == down)
                return LooksRight(hero) ? 0f : 180f;

            if (left == right)
                return up ? 90f : 270f;

            if (up)
                return right ? 45f : 135f;
            return right ? 315f : 225f;
        }
    }
}
