using PortalGun.Portals;
using UnityEngine;

namespace PortalGun.Aim
{
    internal sealed class AimRay : MonoBehaviour
    {
        private const float LineZ = -0.1f;
        private const float NormalLength = 0.7f;

        public static bool HasHit { get; private set; }
        public static Vector2 HitPoint { get; private set; }
        public static Vector2 HitNormal { get; private set; }

        private static readonly RaycastHit2D[] rayBuffer = new RaycastHit2D[1];

        private LineRenderer rayLine;
        private LineRenderer normalLine;

        private void Awake()
        {
            rayLine = CreateLine("AimRay", 0.05f);
            normalLine = CreateLine("HitNormal", 0.08f);
            normalLine.startColor = normalLine.endColor = Color.yellow;
        }

        private void LateUpdate()
        {
            HasHit = false;

            if (!AimHandler.HasHero)
            {
                rayLine.enabled = false;
                normalLine.enabled = false;
                return;
            }

            Vector2 origin = AimHandler.Origin;
            Vector2 direction = AimHandler.Direction;
            float maxDistance = PortalGunMod.GS.MaxAimDistance;

            HasHit = Physics2D.Raycast(origin, direction, PortalMath.Solid, rayBuffer, maxDistance) > 0;
            if (HasHit)
            {
                HitPoint = rayBuffer[0].point;
                HitNormal = rayBuffer[0].normal;
            }

            Vector2 end = HasHit ? HitPoint : origin + direction * maxDistance;
            DrawRay(origin, end);
        }

        private void DrawRay(Vector2 from, Vector2 to)
        {
            bool show = PortalGunMod.GS.ShowAimRay;

            rayLine.enabled = show;
            SetLine(rayLine, from, to);
            rayLine.startColor = rayLine.endColor = HasHit ? Color.green : Color.red;

            normalLine.enabled = show && HasHit;
            if (HasHit)
                SetLine(normalLine, HitPoint, HitPoint + HitNormal * NormalLength);
        }

        private static void SetLine(LineRenderer line, Vector2 from, Vector2 to)
        {
            line.SetPosition(0, new Vector3(from.x, from.y, LineZ));
            line.SetPosition(1, new Vector3(to.x, to.y, LineZ));
        }

        private LineRenderer CreateLine(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = line.endWidth = width;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.sortingOrder = 100;
            line.enabled = false;
            return line;
        }
    }
}
