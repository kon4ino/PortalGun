using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using PortalGun.Aim;
using PortalGun.Portals;
using UnityEngine;
using FloatCompare = HutongGames.PlayMaker.Actions.FloatCompare;

namespace PortalGun.Travel
{
    internal sealed class ProjectileTeleporter : MonoBehaviour
    {
        #region НАСТРОЙКИ
        private const int EnemyAttackLayer = 22;
        private const string HeroSpellTag = "Hero Spell";
        private const string NailBeamTag = "Nail Beam";
        private const int TerrainDetectorLayer = 14;
        private const string SpellFsm = "Fireball Control";
        private const string SpellFlightState = "Idle";

        private const float ZoneDepth = 4f;
        private const float ZoneSlack = 0.6f;
        private const float EntrySlack = 0.3f;
        private const float BehindLimit = 0.6f;
        private const float LookAhead = 1.5f;
        private const float ExitGap = 0.1f;
        #endregion НАСТРОЙКИ

        private sealed class Redirect
        {
            public PlayMakerFSM Fsm;
            public FloatCompare Compare;
            public float Tolerance;
            public Quaternion Rotation;
        }

        private static readonly ContactFilter2D Everything = new() { useTriggers = true };
        private static readonly Collider2D[] zoneBuffer = new Collider2D[64];
        private static readonly Collider2D[] attachedBuffer = new Collider2D[16];

        private readonly HashSet<Rigidbody2D> candidates = new();
        private readonly Dictionary<GameObject, Redirect> redirects = new();

        private void FixedUpdate()
        {
            if (!AimHandler.HasHero || GameManager.instance == null || GameManager.instance.isPaused)
                return;

            TickRedirects();

            var pairs = new List<(Portal blue, Portal orange)>();
            foreach (string owner in PortalManager.OwnersInRoom())
            {
                if (PortalManager.TryGetPair(owner, out Portal blue, out Portal orange))
                    pairs.Add((blue, orange));
            }
            if (pairs.Count == 0)
                return;

            candidates.Clear();
            foreach (var (blue, orange) in pairs)
            {
                CollectProjectilesNear(blue);
                CollectProjectilesNear(orange);
            }

            foreach (Rigidbody2D body in candidates)
                TryTeleport(body, pairs);
        }

        private void TryTeleport(Rigidbody2D body, List<(Portal blue, Portal orange)> pairs)
        {
            foreach (var (blue, orange) in pairs)
            {
                if (IsEntering(body, blue, out float along))
                {
                    Teleport(body, blue, orange, along);
                    return;
                }
                if (IsEntering(body, orange, out along))
                {
                    Teleport(body, orange, blue, along);
                    return;
                }
            }
        }

        #region ПОИСК
        private void CollectProjectilesNear(Portal portal)
        {
            Vector2 center = portal.Center + portal.Normal * (ZoneDepth / 2f - BehindLimit);
            Vector2 size = new(Portal.Length + ZoneSlack, ZoneDepth);
            float angle = PortalMath.AngleOf(portal.Normal) - 90f;

            int count = Physics2D.OverlapBox(center, size, angle, Everything, zoneBuffer);
            for (int i = 0; i < count; i++)
            {
                Rigidbody2D body = zoneBuffer[i].attachedRigidbody;
                if (body != null && body.bodyType != RigidbodyType2D.Static && IsProjectile(body))
                    candidates.Add(body);
            }
        }

        private static bool IsProjectile(Rigidbody2D body)
        {
            GameObject go = body.gameObject;
            bool heroProjectile = go.CompareTag(HeroSpellTag) || go.CompareTag(NailBeamTag) || go.GetComponent<SpellFluke>() != null;
            if (heroProjectile)
                return true;

            return go.layer == EnemyAttackLayer
                && body.bodyType == RigidbodyType2D.Dynamic
                && body.GetComponentInParent<HealthManager>() == null;
        }

        private static bool IsEntering(Rigidbody2D body, Portal portal, out float along)
        {
            along = 0f;
            if (!InFlight(body.gameObject))
                return false;

            Vector2 normal = portal.Normal;
            Vector2 velocity = body.velocity;
            float intoSpeed = -Vector2.Dot(velocity, normal);
            if (intoSpeed <= 0.01f)
                return false;

            float toPlane = Vector2.Dot(body.position - portal.Center, normal);
            float gap = toPlane - Reach(body, -normal);
            bool tooFarBehind = gap < -BehindLimit;
            bool notThereYet = gap > intoSpeed * Time.fixedDeltaTime * LookAhead + 0.05f;
            if (tooFarBehind || notThereYet)
                return false;

            Vector2 crossing = body.position + velocity * (Mathf.Max(0f, toPlane) / intoSpeed);
            along = Vector2.Dot(crossing - portal.Center, PortalMath.Tangent(normal));
            if (Mathf.Abs(along) > Portal.Length / 2f + EntrySlack)
                return false;

            Vector2 origin = body.position + normal * (Mathf.Max(0f, -toPlane) + 0.05f);
            return PortalMath.ClearPath(portal, origin, along);
        }

        private static float Reach(Rigidbody2D body, Vector2 direction)
        {
            float reach = 0f;
            int count = body.GetAttachedColliders(attachedBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = attachedBuffer[i];
                bool countsAsBody = !collider.isTrigger || collider.gameObject.layer == TerrainDetectorLayer;
                if (!collider.enabled || !countsAsBody)
                    continue;

                Bounds bounds = collider.bounds;
                float extent = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.y) * bounds.extents.y;
                float colliderReach = Vector2.Dot((Vector2)bounds.center - body.position, direction) + extent;
                reach = Mathf.Max(reach, colliderReach);
            }
            return reach;
        }

        private static PlayMakerFSM SpellControl(GameObject go) =>
            go.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == SpellFsm);

        private static bool InFlight(GameObject go)
        {
            PlayMakerFSM fsm = SpellControl(go);
            return fsm == null || fsm.ActiveStateName == SpellFlightState;
        }
        #endregion ПОИСК

        #region ПЕРЕНОС
        private void Teleport(Rigidbody2D body, Portal from, Portal to, float along)
        {
            GameObject go = body.gameObject;
            bool spell = go.CompareTag(HeroSpellTag);

            Vector2 exitNormal = to.Normal;
            Vector2 velocityIn = body.velocity;
            Vector2 velocityOut = PortalMath.ExitVelocity(from.Normal, exitNormal, velocityIn, 0f);

            float half = Portal.Length / 2f;
            Vector2 onExitPlane = to.Center + PortalMath.Tangent(exitNormal) * Mathf.Clamp(-along, -half, half);
            MoveTo(go, body, onExitPlane);

            Quaternion rotationBefore = go.transform.rotation;
            if (spell)
                OrientSpell(go.transform, velocityOut);
            else
                Rotate(go.transform, velocityIn, velocityOut);

            Physics2D.SyncTransforms();
            MoveTo(go, body, onExitPlane + exitNormal * (Reach(body, -exitNormal) + ExitGap));
            body.velocity = velocityOut;

            if (spell || go.CompareTag(NailBeamTag))
                RememberRedirect(go, rotationBefore);

            from.Burst();
            to.Burst();
        }

        private static void MoveTo(GameObject go, Rigidbody2D body, Vector2 position)
        {
            go.transform.position = new Vector3(position.x, position.y, go.transform.position.z);
            body.position = position;
        }

        private static void OrientSpell(Transform transform, Vector2 velocity)
        {
            float side;
            if (velocity.x > 0.01f)
                side = 1f;
            else if (velocity.x < -0.01f)
                side = -1f;
            else
                side = Mathf.Sign(transform.localScale.x);

            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * side;
            transform.localScale = scale;

            Vector2 forward = side > 0f ? velocity : -velocity;
            transform.rotation = Quaternion.Euler(0f, 0f, PortalMath.AngleOf(forward));
        }

        private static void Rotate(Transform transform, Vector2 velocityIn, Vector2 velocityOut)
        {
            float turn = Vector2.SignedAngle(velocityIn, velocityOut);
            transform.rotation = Quaternion.Euler(0f, 0f, transform.eulerAngles.z + turn);
        }

        private void RememberRedirect(GameObject go, Quaternion rotationBefore)
        {
            if (redirects.ContainsKey(go))
                return;

            var redirect = new Redirect { Fsm = SpellControl(go), Rotation = rotationBefore };

            FsmState flight = redirect.Fsm != null ? redirect.Fsm.FsmStates.FirstOrDefault(state => state.Name == SpellFlightState) : null;
            redirect.Compare = flight?.Actions.OfType<FloatCompare>().FirstOrDefault();
            if (redirect.Compare != null)
            {
                redirect.Tolerance = redirect.Compare.tolerance.Value;
                redirect.Compare.tolerance.Value = -1f;
            }

            redirects[go] = redirect;
        }

        private void TickRedirects()
        {
            foreach (var pair in redirects.ToList())
            {
                GameObject go = pair.Key;
                Redirect redirect = pair.Value;

                if (go == null)
                {
                    redirects.Remove(go);
                    continue;
                }

                if (go.activeInHierarchy)
                    continue;

                if (redirect.Compare != null)
                    redirect.Compare.tolerance.Value = redirect.Tolerance;
                go.transform.rotation = redirect.Rotation;
                redirects.Remove(go);
            }
        }
        #endregion ПЕРЕНОС
    }
}
