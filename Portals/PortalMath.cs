using UnityEngine;

namespace PortalGun.Portals
{
    internal static class PortalMath
    {
        public const int TerrainMask = 1 << 8;
        private const float EntrySlack = 0.3f;
        private const float BehindTolerance = 0.15f;

        public static readonly ContactFilter2D Solid = new()
        {
            useLayerMask = true,
            layerMask = TerrainMask,
            useTriggers = false
        };
        private static readonly RaycastHit2D[] lineBuffer = new RaycastHit2D[1];

        public static Vector2 Tangent(Vector2 normal) => new(-normal.y, normal.x);

        public static float AngleOf(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        public static bool IsNear(Portal portal, Bounds bounds, float distance)
        {
            Measure(portal.Normal, portal.Center, bounds, out float along, out float gap, out float halfAlong, out _);

            bool fitsInside = Mathf.Abs(along) < Portal.Length / 2f - halfAlong + EntrySlack;
            bool inFront = gap > -BehindTolerance && gap < distance;
            return fitsInside && inFront && ClearPath(portal, bounds.center, along);
        }

        public static bool Touches(Portal portal, Bounds bounds, float distance)
        {
            Measure(portal.Normal, portal.Center, bounds, out float along, out float gap, out _, out _);

            bool overlaps = Mathf.Abs(along) < Portal.Length / 2f + EntrySlack;
            bool inFront = gap > -BehindTolerance && gap < distance;
            return overlaps && inFront && ClearPath(portal, bounds.center, along);
        }

        public static bool ClearPath(Portal portal, Vector2 from, float along)
        {
            float half = Portal.Length / 2f;
            Vector2 target = portal.Center + Tangent(portal.Normal) * Mathf.Clamp(along, -half, half) + portal.Normal * 0.05f;
            return Physics2D.Linecast(from, target, Solid, lineBuffer) == 0;
        }

        public static void Measure(Vector2 normal, Vector2 center, Bounds bounds,
                                   out float along, out float gap, out float halfAlong, out float halfNormal)
        {
            Vector2 tangent = Tangent(normal);
            Vector2 offset = (Vector2)bounds.center - center;

            halfNormal = Mathf.Abs(normal.x) * bounds.extents.x + Mathf.Abs(normal.y) * bounds.extents.y;
            halfAlong = Mathf.Abs(tangent.x) * bounds.extents.x + Mathf.Abs(tangent.y) * bounds.extents.y;
            along = Vector2.Dot(offset, tangent);
            gap = Vector2.Dot(offset, normal) - halfNormal;
        }

        public static Vector2 IncomingVelocity(Vector2 current, Vector2 previous, Vector2 entryNormal)
        {
            bool previousWasFaster = Vector2.Dot(previous, entryNormal) < Vector2.Dot(current, entryNormal);
            return previousWasFaster ? previous : current;
        }

        public static Vector2 ExitVelocity(Vector2 entryNormal, Vector2 exitNormal, Vector2 velocity, float minExitSpeed)
        {
            float intoPortal = -Vector2.Dot(velocity, entryNormal);
            float sideways = Vector2.Dot(velocity, Tangent(entryNormal));

            float outSpeed = Mathf.Max(intoPortal, minExitSpeed);
            return exitNormal * outSpeed - Tangent(exitNormal) * sideways;
        }

        public static Vector2 ExitCenter(Portal from, Vector2 toCenter, Vector2 toNormal, Bounds bounds, float exitGap, bool keepOffset)
        {
            Measure(from.Normal, from.Center, bounds, out float along, out _, out _, out _);
            return ExitCenterAt(keepOffset ? along : 0f, toCenter, toNormal, bounds.size, exitGap);
        }

        public static Vector2 ExitCenterAt(float alongIn, Vector2 toCenter, Vector2 toNormal, Vector2 size, float exitGap)
        {
            Measure(toNormal, toCenter, new Bounds(Vector3.zero, size), out _, out _, out float halfAlong, out float halfNormal);

            float maxAlong = Mathf.Max(0f, Portal.Length / 2f - halfAlong);
            float alongOut = Mathf.Clamp(-alongIn, -maxAlong, maxAlong);
            return toCenter + toNormal * (halfNormal + exitGap) + Tangent(toNormal) * alongOut;
        }
    }
}
