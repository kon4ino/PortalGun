using System;
using System.Collections.Generic;
using PortalGun.Aim;
using PortalGun.Audio;
using PortalGun.Portals;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace PortalGun.Travel
{
    internal sealed class EnemyTeleporter : MonoBehaviour
    {
        #region НАСТРОЙКИ
        private const int EnemyLayer = 11;
        private const float TouchDistance = 0.12f;
        private const float LeaveDistance = 0.4f;
        private const float LookAhead = 1.5f;
        private const float ZoneDepth = 1.2f;
        private const float ZoneSlack = 0.6f;
        private const float ExitGap = 0.05f;
        private const float MinExitSpeed = 3f;
        private const float ExitCooldown = 0.1f;
        private const float ArrivalGrace = 0.5f;
        private const float RetryDelay = 0.5f;
        private const int GodhomeBossHp = 150;
        #endregion НАСТРОЙКИ

        private static readonly string[] BossNames =
        {
            "Giant Fly", "Giant Buzzer Col", "False Knight New", "Mawlek Body", "Hornet Boss 1",
            "Mega Moss Charger", "Mantis Lord", "Mage Knight", "Mage Lord", "Mage Lord Phase2",
            "Dung Defender", "Fluke Mother", "Mega Zombie Beam Miner", "Zombie Beam Miner Rematch",
            "Infected Knight", "Mimic Spider", "Jar Collector", "Black Knight", "Mega Jellyfish",
            "Hornet Boss 2", "Mantis Traitor Lord", "Mega Fat Bee", "Lancer", "Lobster", "Hive Knight",
            "Grimm Boss", "Nightmare Grimm Boss", "Hollow Knight Boss", "Radiance",
            "Ghost Warrior Xero", "Ghost Warrior Slug", "Ghost Warrior Hu", "Ghost Warrior Marmu",
            "Ghost Warrior No Eyes", "Ghost Warrior Galien", "Ghost Warrior Markoth",
            "False Knight Dream", "Dream Mage Lord", "Dream Mage Lord Phase2", "Lost Kin",
            "White Defender", "Grey Prince", "Oro", "Mato", "Sheo Boss", "Sly Boss", "Hornet Nosk",
            "HK Prime", "Absolute Radiance", "Pale Lurker"
        };

        private sealed class EnemyState
        {
            public Portal LastExit;
            public float NextTime;
            public Vector2 PreviousVelocity;
        }

        private static readonly ContactFilter2D EnemyFilter = new()
        {
            useLayerMask = true,
            layerMask = 1 << EnemyLayer,
            useTriggers = true
        };
        private static readonly Collider2D[] zoneBuffer = new Collider2D[32];
        private static readonly Collider2D[] solidBuffer = new Collider2D[1];

        private static EnemyTeleporter instance;

        private readonly Dictionary<HealthManager, EnemyState> states = new();
        private readonly HashSet<HealthManager> nearPortals = new();
        private readonly List<HealthManager> forgotten = new();
        private string scene;

        private void Awake()
        {
            instance = this;
            USceneManager.activeSceneChanged += OnSceneChanged;
            Modding.ModHooks.SetPlayerBoolHook += OnSetPlayerBool;
        }

        private void OnDestroy()
        {
            USceneManager.activeSceneChanged -= OnSceneChanged;
            Modding.ModHooks.SetPlayerBoolHook -= OnSetPlayerBool;
            EnemyTransit.Clear();
            EnemyMemory.Clear();
            if (instance == this)
                instance = null;
        }

        private static void OnSceneChanged(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to)
        {
            EnemyMemory.OnSceneChanged();

            if (to.name == "Menu_Title")
            {
                EnemyTransit.Clear();
                EnemyMemory.Clear();
            }
        }

        private static bool OnSetPlayerBool(string name, bool value)
        {
            bool sitsOnBench = name == "atBench" && value;
            if (sitsOnBench && PortalGunMod.GS.RememberMovedEnemies && PortalGunMod.GS.RememberResetOnBench)
                EnemyMemory.Clear();
            return value;
        }

        private void LateUpdate() => EnemyTransit.LateTick();

        internal static void MarkArrived(HealthManager enemy, Portal exit)
        {
            if (instance == null || enemy == null)
                return;
            instance.states[enemy] = new EnemyState { LastExit = exit, NextTime = Time.time + ArrivalGrace };
        }

        #region ПРОВЕРКА ВХОДА
        private void FixedUpdate()
        {
            if (!AimHandler.HasHero || GameManager.instance == null || GameManager.instance.isPaused || CrossSceneTravel.InProgress)
                return;

            string current = HeroTeleporter.CurrentScene();
            if (current != scene)
            {
                states.Clear();
                scene = current;
            }

            EnemyMemory.Tick();
            EnemyTransit.Tick();

            List<string> owners = PortalManager.OwnersInRoom();

            nearPortals.Clear();
            foreach (Portal portal in PortalManager.AllPortals())
                CollectEnemiesNear(portal);

            foreach (HealthManager enemy in nearPortals)
            {
                if (!states.TryGetValue(enemy, out EnemyState state))
                    states[enemy] = state = new EnemyState();

                Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
                Bounds bounds = EnemyBounds(enemy);

                if (state.LastExit != null && !PortalMath.Touches(state.LastExit, bounds, LeaveDistance))
                    state.LastExit = null;

                if (Time.time >= state.NextTime && CanTeleport(enemy))
                    TryEnterAny(enemy, body, bounds, VelocityOf(body), state, owners);

                state.PreviousVelocity = VelocityOf(body);
            }

            ForgetFarEnemies();
        }

        private void TryEnterAny(HealthManager enemy, Rigidbody2D body, Bounds bounds, Vector2 velocity, EnemyState state, List<string> owners)
        {
            foreach (string owner in owners)
            {
                if (PortalManager.TryGetPair(owner, out Portal blue, out Portal orange))
                {
                    if (state.LastExit != blue && IsEntering(blue, bounds, velocity))
                    {
                        Teleport(enemy, body, bounds, state, blue, orange);
                        return;
                    }
                    if (state.LastExit != orange && IsEntering(orange, bounds, velocity))
                    {
                        Teleport(enemy, body, bounds, state, orange, blue);
                        return;
                    }
                    continue;
                }

                if (owner != PortalRecord.LocalOwner || !PortalGunMod.GS.InteriorPortals)
                    continue;

                Portal here = blue != null ? blue : orange;
                PortalRecord there = PortalManager.FindLocalRecord(blue == null);
                bool pairInOtherRoom = there != null && there.Scene != scene;

                if (pairInOtherRoom && state.LastExit != here && IsEntering(here, bounds, velocity))
                {
                    Vector2 incoming = PortalMath.IncomingVelocity(velocity, state.PreviousVelocity, here.Normal);
                    if (!EnemyTransit.Send(enemy, bounds, here, there, incoming))
                        state.NextTime = Time.time + RetryDelay;
                    return;
                }
            }
        }

        private void CollectEnemiesNear(Portal portal)
        {
            Vector2 center = portal.Center + portal.Normal * (ZoneDepth / 2f - 0.15f);
            Vector2 size = new(Portal.Length + ZoneSlack, ZoneDepth);
            float angle = PortalMath.AngleOf(portal.Normal) - 90f;

            int count = Physics2D.OverlapBox(center, size, angle, EnemyFilter, zoneBuffer);
            for (int i = 0; i < count; i++)
            {
                HealthManager enemy = zoneBuffer[i].GetComponentInParent<HealthManager>();
                if (enemy != null)
                    nearPortals.Add(enemy);
            }
        }

        private void ForgetFarEnemies()
        {
            forgotten.Clear();
            foreach (var pair in states)
            {
                HealthManager enemy = pair.Key;
                bool cooledDown = Time.time >= pair.Value.NextTime;
                if (enemy == null || (!nearPortals.Contains(enemy) && cooledDown))
                    forgotten.Add(enemy);
            }

            foreach (HealthManager enemy in forgotten)
                states.Remove(enemy);
        }

        private static Vector2 VelocityOf(Rigidbody2D body) => body != null ? body.velocity : Vector2.zero;

        private static bool CanTeleport(HealthManager enemy)
        {
            return !enemy.GetIsDead()
                && !EnemyTransit.IsDefeating(enemy)
                && (PortalGunMod.GS.BossTeleport || !IsBoss(enemy));
        }

        internal static bool IsBoss(HealthManager enemy)
        {
            string name = enemy.gameObject.name;
            foreach (string boss in BossNames)
            {
                if (name.StartsWith(boss, StringComparison.Ordinal))
                    return true;
            }
            return BossSceneController.IsBossScene && enemy.hp >= GodhomeBossHp;
        }

        private static bool IsEntering(Portal portal, Bounds bounds, Vector2 velocity)
        {
            float intoSpeed = Mathf.Max(0f, -Vector2.Dot(velocity, portal.Normal));
            float reach = TouchDistance + intoSpeed * Time.fixedDeltaTime * LookAhead;
            return PortalMath.Touches(portal, bounds, reach);
        }

        private static Bounds EnemyBounds(HealthManager enemy)
        {
            Collider2D collider = enemy.GetComponent<Collider2D>();
            if (collider == null || !collider.enabled)
                collider = enemy.GetComponentInChildren<Collider2D>();
            return collider != null ? collider.bounds : new Bounds(enemy.transform.position, Vector3.one * 0.5f);
        }
        #endregion ПРОВЕРКА ВХОДА

        #region ТЕЛЕПОРТ
        private static void Teleport(HealthManager enemy, Rigidbody2D body, Bounds bounds, EnemyState state, Portal from, Portal to)
        {
            Vector2 incoming = PortalMath.IncomingVelocity(VelocityOf(body), state.PreviousVelocity, from.Normal);
            Vector2 velocityOut = PortalMath.ExitVelocity(from.Normal, to.Normal, incoming, MinExitSpeed);

            Vector2 exitCenter = PortalMath.ExitCenter(from, to.Center, to.Normal, bounds, ExitGap, true);
            if (IsBlocked(exitCenter, bounds.size))
            {
                state.NextTime = Time.time + RetryDelay;
                return;
            }

            MoveEnemy(enemy, body, exitCenter - (Vector2)bounds.center, velocityOut);
            FlipIfReversed(enemy.transform, incoming, velocityOut);

            state.LastExit = to;
            state.NextTime = Time.time + ExitCooldown;
            state.PreviousVelocity = velocityOut;

            from.Burst();
            to.Burst();
            SoundManager.PlayRandom("portal_enter", 0.1f);
            SoundManager.PlayRandom("portal_exit", 0.1f);
        }

        internal static bool BeamSend(HealthManager enemy, bool toBlue)
        {
            if (enemy == null || !CanTeleport(enemy))
                return false;

            Bounds bounds = EnemyBounds(enemy);
            Portal exit = toBlue ? PortalManager.BluePortal : PortalManager.OrangePortal;
            if (exit != null)
                return BeamArrive(enemy, bounds, exit);

            PortalRecord there = PortalManager.FindLocalRecord(toBlue);
            bool canSendAway = there != null && PortalGunMod.GS.InteriorPortals && there.Scene != HeroTeleporter.CurrentScene();
            return canSendAway && EnemyTransit.SendDirect(enemy, bounds, there);
        }

        private static bool BeamArrive(HealthManager enemy, Bounds bounds, Portal exit)
        {
            Vector2 center = PortalMath.ExitCenterAt(0f, exit.Center, exit.Normal, bounds.size, ExitGap);
            if (IsBlocked(center, bounds.size))
                return false;

            Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
            MoveEnemy(enemy, body, center - (Vector2)bounds.center, exit.Normal * MinExitSpeed);
            MarkArrived(enemy, exit);

            exit.Burst();
            SoundManager.PlayRandom("portal_exit", 0.1f);
            return true;
        }

        private static void MoveEnemy(HealthManager enemy, Rigidbody2D body, Vector2 shift, Vector2 velocity)
        {
            if (body == null)
            {
                enemy.transform.position += (Vector3)shift;
                return;
            }

            Vector2 bodyTarget = body.position + shift;
            enemy.transform.position += (Vector3)shift;
            body.position = bodyTarget;
            if (body.bodyType == RigidbodyType2D.Dynamic)
                body.velocity = velocity;
        }

        private static bool IsBlocked(Vector2 center, Vector2 size) =>
            Physics2D.OverlapBox(center, size * 0.9f, 0f, PortalMath.Solid, solidBuffer) > 0;

        internal static void FlipIfReversed(Transform transform, Vector2 velocityIn, Vector2 velocityOut)
        {
            if (Mathf.Abs(velocityIn.x) < 0.5f || Mathf.Abs(velocityOut.x) < 0.5f)
                return;
            if (Mathf.Sign(velocityIn.x) == Mathf.Sign(velocityOut.x))
                return;

            Vector3 scale = transform.localScale;
            scale.x = -scale.x;
            transform.localScale = scale;
        }
        #endregion ТЕЛЕПОРТ
    }
}