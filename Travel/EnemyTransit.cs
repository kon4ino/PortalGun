using System.Collections.Generic;
using System.Linq;
using Modding;
using PortalGun.Audio;
using PortalGun.Portals;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace PortalGun.Travel
{
    internal static class EnemyTransit
    {
        #region НАСТРОЙКИ
        private const int MaxPerPortal = 999;
        private const float ArrivalDelay = 0.4f;
        private const float ReleaseInterval = 0.1f;
        private const float ExitGap = 0.05f;
        private const float MinExitSpeed = 3f;
        private const float BossDefeatDelay = 1f;
        private const float BossReviveTime = 0.2f;
        private const float BossHitInterval = 0.5f;
        private const int BossMaxHits = 99;
        private const int KillDamage = 9999;
        private const float BossHideTime = 10f;
        private const float DeathEffectRadius = 10f;
        #endregion НАСТРОЙКИ

        private sealed class Traveler
        {
            public GameObject Enemy;
            public bool ExitBlue;
            public Vector2 EntryNormal;
            public Vector2 Velocity;
            public float Along;
            public Vector2 Size;
            public Vector2 Offset;
            public EnemyMemory.Home Home;
            public bool Boss;
        }

        private sealed class BossDefeat
        {
            public HealthManager Boss;
            public Vector2 Position;
            public float NextStepTime;
            public bool Revived;
            public int Hits;
            public bool Dead;
            public float HideUntil;
            public int Geo;
        }

        private sealed class ExitQueue
        {
            public Portal Exit;
            public float ExitAppeared;
            public float NextRelease;
        }

        private static readonly List<Traveler> travelers = new();
        private static readonly List<BossDefeat> defeats = new();
        private static readonly ExitQueue blueQueue = new();
        private static readonly ExitQueue orangeQueue = new();
        private static readonly Collider2D[] solidBuffer = new Collider2D[1];

        public static bool IsDefeating(HealthManager enemy) => defeats.Any(defeat => defeat.Boss == enemy);

        #region ОТПРАВКА
        public static bool Send(HealthManager enemy, Bounds bounds, Portal from, PortalRecord to, Vector2 velocity)
        {
            PortalMath.Measure(from.Normal, from.Center, bounds, out float along, out _, out _, out _);
            if (!Enqueue(enemy, bounds, from.Normal, along, to, velocity))
                return false;

            from.Burst();
            return true;
        }

        public static bool SendDirect(HealthManager enemy, Bounds bounds, PortalRecord to) =>
            Enqueue(enemy, bounds, -to.Normal, 0f, to, Vector2.zero);

        private static bool Enqueue(HealthManager enemy, Bounds bounds, Vector2 entryNormal, float along, PortalRecord to, Vector2 velocity)
        {
            if (travelers.Count(traveler => traveler.ExitBlue == to.Blue) >= MaxPerPortal)
                return false;

            GameObject original = enemy.gameObject;
            bool remembered = EnemyMemory.Forget(enemy, out EnemyMemory.Home home);
            if (!remembered)
                home = EnemyMemory.HomeOf(original);

            var newTraveler = new Traveler
            {
                ExitBlue = to.Blue,
                EntryNormal = entryNormal,
                Velocity = velocity,
                Along = along,
                Size = bounds.size,
                Offset = (Vector2)bounds.center - (Vector2)original.transform.position
            };

            bool boss = EnemyTeleporter.IsBoss(enemy);
            newTraveler.Home = home;
            newTraveler.Boss = boss;
            original.SetActive(false);

            if (boss && !remembered)
            {
                newTraveler.Enemy = Object.Instantiate(original);
                newTraveler.Enemy.name = original.name;
                defeats.Add(new BossDefeat
                {
                    Boss = enemy,
                    Position = original.transform.position,
                    NextStepTime = Time.time + BossDefeatDelay
                });
            }
            else
            {
                NotifyArena(enemy);
                original.transform.SetParent(null);
                newTraveler.Enemy = original;
            }

            Object.DontDestroyOnLoad(newTraveler.Enemy);
            travelers.Add(newTraveler);

            SoundManager.PlayRandom("portal_enter", 0.1f);
            return true;
        }

        private static void NotifyArena(HealthManager enemy)
        {
            GameObject battle = ReflectionHelper.GetField<HealthManager, GameObject>(enemy, "battleScene");
            bool alreadyNotified = ReflectionHelper.GetField<HealthManager, bool>(enemy, "notifiedBattleScene");
            if (battle != null && !alreadyNotified)
            {
                PlayMakerFSM control = battle.GetComponents<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == "Battle Control");
                var enemiesLeft = control != null ? control.FsmVariables.GetFsmInt("Battle Enemies") : null;
                if (enemiesLeft != null)
                {
                    enemiesLeft.Value--;
                    ReflectionHelper.SetField(enemy, "notifiedBattleScene", true);
                }
            }

            GameObject killedTo = ReflectionHelper.GetField<HealthManager, GameObject>(enemy, "sendKilledTo");
            if (killedTo != null)
            {
                foreach (PlayMakerFSM fsm in killedTo.GetComponents<PlayMakerFSM>())
                    fsm.SendEvent("KILLED");
            }
        }
        #endregion ОТПРАВКА

        #region ПРИБЫТИЕ
        public static void Tick()
        {
            travelers.RemoveAll(traveler => traveler.Enemy == null);
            TickDefeats();

            Release(true, blueQueue);
            Release(false, orangeQueue);
        }

        private static void Release(bool blue, ExitQueue queue)
        {
            if (!travelers.Any(traveler => traveler.ExitBlue == blue))
                return;

            if (PortalManager.FindLocalRecord(blue) == null)
            {
                DestroyWhere(traveler => traveler.ExitBlue == blue);
                return;
            }

            Portal exit = blue ? PortalManager.BluePortal : PortalManager.OrangePortal;
            if (exit == null)
                return;

            if (queue.Exit != exit)
            {
                queue.Exit = exit;
                queue.ExitAppeared = Time.time;
            }

            bool exitJustAppeared = Time.time - queue.ExitAppeared < ArrivalDelay;
            if (exitJustAppeared || Time.time < queue.NextRelease)
                return;

            queue.NextRelease = Time.time + ReleaseInterval;

            Traveler next = travelers.First(traveler => traveler.ExitBlue == blue);
            if (TryRelease(next, exit))
                travelers.Remove(next);
        }

        private static bool TryRelease(Traveler traveler, Portal exit)
        {
            Vector2 center = PortalMath.ExitCenterAt(traveler.Along, exit.Center, exit.Normal, traveler.Size, ExitGap);
            if (Physics2D.OverlapBox(center, traveler.Size * 0.9f, 0f, PortalMath.Solid, solidBuffer) > 0)
                return false;

            Vector2 velocity = PortalMath.ExitVelocity(traveler.EntryNormal, exit.Normal, traveler.Velocity, MinExitSpeed);
            Vector2 position = center - traveler.Offset;

            GameObject go = traveler.Enemy;
            USceneManager.MoveGameObjectToScene(go, USceneManager.GetActiveScene());
            go.transform.position = new Vector3(position.x, position.y, go.transform.position.z);
            go.SetActive(true);

            Rigidbody2D body = go.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.position = position;
                if (body.bodyType == RigidbodyType2D.Dynamic)
                    body.velocity = velocity;
            }

            EnemyTeleporter.FlipIfReversed(go.transform, traveler.Velocity, velocity);
            EnemyTeleporter.MarkArrived(go.GetComponent<HealthManager>(), exit);
            EnemyMemory.Remember(go, traveler.Home, traveler.Boss);

            exit.Burst();
            SoundManager.PlayRandom("portal_exit", 0.1f);
            return true;
        }
        #endregion ПРИБЫТИЕ

        #region ПОБЕДА НАД БОССОМ
        private static void TickDefeats()
        {
            defeats.RemoveAll(defeat => defeat.Boss == null);

            foreach (BossDefeat defeat in defeats.ToList())
            {
                if (defeat.Revived)
                    HideBoss(defeat.Boss);

                if (defeat.Dead)
                {
                    if (Time.time >= defeat.HideUntil)
                        defeats.Remove(defeat);
                    continue;
                }

                if (Time.time < defeat.NextStepTime)
                    continue;

                if (!defeat.Revived)
                {
                    Revive(defeat);
                    continue;
                }

                HealthManager boss = defeat.Boss;
                if (boss.GetIsDead() || boss.hp <= 0 || defeat.Hits >= BossMaxHits)
                {
                    FinishDefeat(defeat);
                    continue;
                }

                HitSilently(defeat);
                defeat.Hits++;
                defeat.NextStepTime = Time.time + BossHitInterval;
            }
        }

        private static void FinishDefeat(BossDefeat defeat)
        {
            defeat.Dead = true;
            defeat.HideUntil = Time.time + BossHideTime;
            if (defeat.Geo > 0 && HeroController.instance != null)
                HeroController.instance.AddGeo(defeat.Geo);
        }

        public static void LateTick()
        {
            foreach (BossDefeat defeat in defeats)
            {
                if (defeat.Revived && defeat.Boss != null)
                    HideBoss(defeat.Boss);
            }
        }

        private static void Revive(BossDefeat defeat)
        {
            HealthManager boss = defeat.Boss;
            GameObject go = boss.gameObject;

            HideBoss(boss);
            foreach (DamageHero damage in go.GetComponentsInChildren<DamageHero>(true))
                damage.damageDealt = 0;

            defeat.Geo = ReflectionHelper.GetField<HealthManager, int>(boss, "smallGeoDrops")
                  + ReflectionHelper.GetField<HealthManager, int>(boss, "mediumGeoDrops") * 5
                  + ReflectionHelper.GetField<HealthManager, int>(boss, "largeGeoDrops") * 25;
            boss.SetGeoSmall(0);
            boss.SetGeoMedium(0);
            boss.SetGeoLarge(0);

            EnemyDeathEffects effects = go.GetComponent<EnemyDeathEffects>();
            if (effects != null)
            {
                try { ReflectionHelper.SetField(effects, "doKillFreeze", false); }
                catch { }
            }

            go.transform.position = new Vector3(defeat.Position.x, defeat.Position.y, go.transform.position.z);
            go.SetActive(true);
            HideBoss(boss);

            defeat.Revived = true;
            defeat.NextStepTime = Time.time + BossReviveTime;
        }

        private static void HitSilently(BossDefeat defeat)
        {
            var particlesBefore = new HashSet<ParticleSystem>(Object.FindObjectsOfType<ParticleSystem>());

            defeat.Boss.Hit(new HitInstance
            {
                Source = HeroController.instance != null ? HeroController.instance.gameObject : null,
                AttackType = AttackTypes.Generic,
                DamageDealt = KillDamage,
                Multiplier = 1f,
                MagnitudeMultiplier = 1f,
                IgnoreInvulnerable = true
            });

            Vector2 center = defeat.Boss.transform.position;
            foreach (ParticleSystem effect in Object.FindObjectsOfType<ParticleSystem>())
            {
                bool isNew = !particlesBefore.Contains(effect);
                bool isClose = Vector2.Distance(effect.transform.position, center) <= DeathEffectRadius;
                if (!isNew || !isClose)
                    continue;

                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                effect.Clear(true);
            }

            HideBoss(defeat.Boss);
        }

        private static void HideBoss(HealthManager boss)
        {
            Hide(boss.gameObject);

            EnemyDeathEffects effects = boss.GetComponent<EnemyDeathEffects>();
            if (effects == null)
                return;

            GameObject corpse = null;
            try { corpse = ReflectionHelper.GetField<EnemyDeathEffects, GameObject>(effects, "corpse"); }
            catch { }
            if (corpse != null)
                Hide(corpse);
        }

        private static void Hide(GameObject root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            foreach (AudioSource audio in root.GetComponentsInChildren<AudioSource>(true))
                audio.mute = true;
        }
        #endregion ПОБЕДА НАД БОССОМ

        public static void Clear()
        {
            DestroyWhere(_ => true);
            defeats.Clear();
            blueQueue.Exit = null;
            orangeQueue.Exit = null;
        }

        private static void DestroyWhere(System.Predicate<Traveler> match)
        {
            foreach (Traveler traveler in travelers.Where(candidate => match(candidate)))
            {
                if (traveler.Enemy != null)
                    Object.Destroy(traveler.Enemy);
            }
            travelers.RemoveAll(match);
        }
    }
}
