using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PortalGun.Audio;
using PortalGun.Gun;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;
using UScene = UnityEngine.SceneManagement.Scene;

namespace PortalGun.Portals
{
    internal sealed class PortalManager : MonoBehaviour
    {
        #region НАСТРОЙКИ
        private const int Probes = 5;
        private const float ProbeLift = 0.2f;
        private const float StepTolerance = 0.05f;
        private const float NudgeStep = 0.15f;
        private const int NudgeSteps = 6;

        private const float HazardDepth = 0.1f;
        private const float HazardHeight = 0.6f;

        private static readonly ContactFilter2D AnyCollider = new()
        {
            useLayerMask = false,
            useTriggers = true
        };
        private static readonly Collider2D[] hazardBuffer = new Collider2D[16];
        private static readonly RaycastHit2D[] rayBuffer = new RaycastHit2D[1];
        private static readonly Collider2D[] boxBuffer = new Collider2D[1];
        #endregion НАСТРОЙКИ

        private static PortalManager instance;
        private static readonly List<PortalRecord> records = new();

        private readonly Dictionary<(string owner, bool blue), Portal> spawned = new();
        private bool placingBlue = true;

        public static Portal BluePortal => Find(PortalRecord.LocalOwner, true);
        public static Portal OrangePortal => Find(PortalRecord.LocalOwner, false);

        public static bool IsBlue => instance == null || instance.placingBlue;
        public static IReadOnlyList<PortalRecord> Records => records;

        public static Portal Find(string owner, bool blue)
        {
            if (instance != null && instance.spawned.TryGetValue((owner, blue), out Portal portal) && portal != null)
                return portal;
            return null;
        }

        public static bool TryGetPair(string owner, out Portal blue, out Portal orange)
        {
            blue = Find(owner, true);
            orange = Find(owner, false);
            return blue != null && orange != null;
        }

        public static PortalRecord FindRecord(string owner, bool blue) =>
            records.FirstOrDefault(record => record.Owner == owner && record.Blue == blue);

        public static PortalRecord FindLocalRecord(bool blue) => FindRecord(PortalRecord.LocalOwner, blue);

        public static List<Portal> AllPortals()
        {
            if (instance == null)
                return new List<Portal>();
            return instance.spawned.Values.Where(portal => portal != null).ToList();
        }

        public static List<string> OwnersInRoom() => AllPortals().Select(portal => portal.Owner).Distinct().ToList();

        #region ЖИЗНЕННЫЙ ЦИКЛ
        private void Awake()
        {
            instance = this;
            GunHandler.CoreColor = PortalColors.Local(true);
            USceneManager.activeSceneChanged += OnSceneChanged;
            PortalColors.Changed += OnColorsChanged;

            StartCoroutine(SpawnSceneAfterPhysics(CurrentScene()));
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            USceneManager.activeSceneChanged -= OnSceneChanged;
            PortalColors.Changed -= OnColorsChanged;
            DespawnAll();
        }

        private void OnColorsChanged()
        {
            foreach (Portal portal in AllPortals())
                portal.RefreshColor();
            GunHandler.CoreColor = PortalColors.Local(placingBlue);
        }
        #endregion ЖИЗНЕННЫЙ ЦИКЛ

        #region ВНЕШНИЕ ВЫЗОВЫ
        public static bool SwapPortal()
        {
            if (instance == null)
                return true;

            instance.placingBlue = !instance.placingBlue;
            return instance.placingBlue;
        }

        public static void TryPlace(Vector2 point, Vector2 normal) => instance?.Place(point, normal);
        #endregion ВНЕШНИЕ ВЫЗОВЫ

        #region ЗАПИСИ
        private static void SetRecord(PortalRecord record)
        {
            records.RemoveAll(other => other.Owner == record.Owner && other.Blue == record.Blue);
            records.Add(record);
        }

        private static void RemoveRecord(PortalRecord record)
        {
            if (records.Remove(record) && record.IsLocal)
                PortalSync.RaiseRemoved(record.Blue);
        }

        private static void ClearLocalRecords()
        {
            if (records.RemoveAll(record => record.IsLocal) > 0)
                PortalSync.RaiseCleared();
        }

        public static void SetRemoteRecord(PortalRecord record)
        {
            if (record == null || record.IsLocal)
                return;
            SetRecord(record);

            if (instance == null)
                return;
            if (record.Scene == CurrentScene())
                instance.Spawn(record);
            else
                instance.Despawn(record.Owner, record.Blue);
        }

        public static void RemoveRemoteRecord(string owner, bool blue)
        {
            records.RemoveAll(record => record.Owner == owner && record.Blue == blue);
            instance?.Despawn(owner, blue);
        }

        public static void ClearRemoteRecords(string owner)
        {
            records.RemoveAll(record => record.Owner == owner);
            instance?.Despawn(owner, true);
            instance?.Despawn(owner, false);
        }

        public static List<PortalRecord> GetLocalRecordsForSave()
        {
            if (!PortalGunMod.GS.InteriorPortals)
                return new List<PortalRecord>();
            return records.Where(record => record.IsLocal).ToList();
        }

        public static void LoadLocalRecords(List<PortalRecord> saved)
        {
            ClearLocalRecords();
            if (saved != null)
            {
                List<PortalRecord> loaded = saved.Where(entry => entry != null && !string.IsNullOrEmpty(entry.Scene)).ToList();
                records.AddRange(loaded);
                foreach (PortalRecord record in loaded)
                    PortalSync.RaisePlaced(record);
            }

            if (instance != null)
            {
                instance.DespawnAll();
                instance.StartCoroutine(instance.SpawnSceneAfterPhysics(CurrentScene()));
            }
        }
        #endregion ЗАПИСИ

        #region СМЕНА КОМНАТЫ
        private static string CurrentScene() => USceneManager.GetActiveScene().name;

        private void OnSceneChanged(UScene from, UScene to)
        {
            spawned.Clear();
            if (!PortalGunMod.GS.InteriorPortals)
            {
                ClearLocalRecords();
                return;
            }

            StartCoroutine(SpawnSceneAfterPhysics(to.name));
        }

        private IEnumerator SpawnSceneAfterPhysics(string scene)
        {
            yield return new WaitForFixedUpdate();

            if (CurrentScene() != scene || HeroController.instance == null)
                yield break;

            foreach (PortalRecord record in records.Where(saved => saved.Scene == scene).ToList())
            {
                if (!SurfaceStillThere(record.Center, record.Normal))
                {
                    if (record.IsLocal)
                        RemoveRecord(record);
                    continue;
                }

                Spawn(record);
            }
        }

        private void Spawn(PortalRecord record)
        {
            Despawn(record.Owner, record.Blue);
            spawned[(record.Owner, record.Blue)] = Portal.Create(record.Center, record.Normal, record.Owner, record.Blue);
        }

        private void Despawn(string owner, bool blue)
        {
            if (spawned.TryGetValue((owner, blue), out Portal portal) && portal != null)
                Destroy(portal.gameObject);
            spawned.Remove((owner, blue));
        }

        private void DespawnAll()
        {
            foreach (Portal portal in spawned.Values)
            {
                if (portal != null)
                    Destroy(portal.gameObject);
            }
            spawned.Clear();
        }

        private static string FindEntryGate()
        {
            UScene active = USceneManager.GetActiveScene();
            TransitionPoint gate = FindObjectsOfType<TransitionPoint>()
                .FirstOrDefault(point => point != null && point.gameObject.scene == active);
            return gate != null ? gate.name : null;
        }
        #endregion СМЕНА КОМНАТЫ

        #region РАЗМЕЩЕНИЕ
        private void Place(Vector2 point, Vector2 normal)
        {
            if (!FindCenter(point, normal, out Vector2 center))
            {
                SoundManager.PlayAt("portal_invalid_surface", point, 0.15f);
                return;
            }

            PortalRecord record = PortalRecord.Create(placingBlue, CurrentScene(), center, normal, FindEntryGate());
            SetRecord(record);
            PortalSync.RaisePlaced(record);
            Spawn(record);

            SoundManager.PlayAt(placingBlue ? "portal_open_blue" : "portal_open_red", center, 0.14f);
        }

        private bool FindCenter(Vector2 point, Vector2 normal, out Vector2 center)
        {
            Vector2 tangent = PortalMath.Tangent(normal);

            for (int step = 0; step <= NudgeSteps; step++)
            {
                Vector2 nudge = tangent * (step * NudgeStep);

                center = point + nudge;
                if (Fits(center, normal))
                    return true;

                if (step == 0)
                    continue;

                center = point - nudge;
                if (Fits(center, normal))
                    return true;
            }

            center = default;
            return false;
        }

        private bool Fits(Vector2 center, Vector2 normal) => SurfaceFits(center, normal) && !OverlapsOther(center, normal);

        private static bool SurfaceFits(Vector2 center, Vector2 normal)
        {
            if (!SurfaceStillThere(center, normal))
                return false;

            float clearance = Mathf.Abs(normal.y) > 0.5f ? 1.4f : 0.6f;
            Vector2 boxCenter = center + normal * (clearance / 2f + 0.05f);
            Vector2 boxSize = new(Portal.Length * 0.9f, clearance);
            float boxAngle = PortalMath.AngleOf(PortalMath.Tangent(normal));

            if (Physics2D.OverlapBox(boxCenter, boxSize, boxAngle, PortalMath.Solid, boxBuffer) != 0)
                return false;

            return PortalGunMod.GS.PlacePortalsOnDangerousSurfaces || !TouchesHazard(center, normal);
        }

        private static bool SurfaceStillThere(Vector2 center, Vector2 normal)
        {
            Vector2 tangent = PortalMath.Tangent(normal);
            float half = Portal.Length / 2f;

            for (int i = 0; i < Probes; i++)
            {
                float along = Mathf.Lerp(-half, half, i / (float)(Probes - 1));
                Vector2 from = center + tangent * along + normal * ProbeLift;

                if (Physics2D.Raycast(from, -normal, PortalMath.Solid, rayBuffer, ProbeLift * 2f) == 0)
                    return false;

                RaycastHit2D hit = rayBuffer[0];
                bool sameAngle = Vector2.Dot(hit.normal, normal) >= 0.98f;
                bool sameHeight = Mathf.Abs(hit.distance - ProbeLift) <= StepTolerance;
                if (!sameAngle || !sameHeight)
                    return false;
            }
            return true;
        }

        private bool OverlapsOther(Vector2 center, Vector2 normal)
        {
            foreach (Portal other in AllPortals())
            {
                bool beingReplaced = other.Owner == PortalRecord.LocalOwner && other.Blue == placingBlue;
                if (beingReplaced)
                    continue;
                if (Vector2.Dot(other.Normal, normal) > 0.98f && Vector2.Distance(other.Center, center) < Portal.Length)
                    return true;
            }
            return false;
        }

        private static bool TouchesHazard(Vector2 center, Vector2 normal)
        {
            Vector2 boxCenter = center + normal * ((HazardHeight - HazardDepth) / 2f);
            Vector2 boxSize = new(Portal.Length, HazardHeight + HazardDepth);
            float boxAngle = PortalMath.AngleOf(PortalMath.Tangent(normal));

            int count = Physics2D.OverlapBox(boxCenter, boxSize, boxAngle, AnyCollider, hazardBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = hazardBuffer[i];
                bool damages = collider.GetComponentInParent<DamageHero>() != null;
                bool isEnemy = collider.GetComponentInParent<HealthManager>() != null;
                if (damages && !isEnemy)
                    return true;
            }
            return false;
        }
        #endregion РАЗМЕЩЕНИЕ
    }
}