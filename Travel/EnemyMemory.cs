using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UScene = UnityEngine.SceneManagement.Scene;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace PortalGun.Travel
{
    internal static class EnemyMemory
    {
        private const int MaxPerRoom = 999;

        internal sealed class Home
        {
            public string Scene;
            public string Path;
        }

        private sealed class Entry
        {
            public GameObject Template;
            public GameObject Live;
            public bool SeenAlive;
            public string Scene;
            public Vector2 Position;
            public int Hp;
            public bool Boss;
            public Home Home;
        }

        private static readonly List<Entry> entries = new();
        private static GameObject templateHolder;
        private static bool enteredNewRoom;

        private static bool Enabled => PortalGunMod.GS.RememberMovedEnemies;

        #region ЗАПОМИНАНИЕ
        public static Home HomeOf(GameObject enemy)
        {
            return new Home
            {
                Scene = enemy.scene.name,
                Path = PathOf(enemy.transform)
            };
        }

        public static void Remember(GameObject enemy, Home home, bool boss)
        {
            if (!Enabled || enemy == null)
                return;
            if (boss && !PortalGunMod.GS.BossTeleport)
                return;

            HealthManager health = enemy.GetComponent<HealthManager>();
            if (health == null)
                return;

            string scene = ActiveScene();
            if (entries.Count(candidate => candidate.Scene == scene) >= MaxPerRoom)
                return;

            if (boss)
                RemoveReward(health);

            entries.Add(new Entry
            {
                Template = MakeTemplate(enemy),
                Live = enemy,
                SeenAlive = true,
                Scene = scene,
                Position = enemy.transform.position,
                Hp = health.hp,
                Boss = boss,
                Home = home
            });
        }

        public static bool Forget(HealthManager enemy, out Home home)
        {
            home = null;
            Entry entry = entries.FirstOrDefault(candidate => candidate.Live == enemy.gameObject);
            if (entry == null)
                return false;

            home = entry.Home;
            if (entry.Template != null)
                Object.Destroy(entry.Template);
            entries.Remove(entry);
            return true;
        }

        private static GameObject MakeTemplate(GameObject enemy)
        {
            if (templateHolder == null)
            {
                templateHolder = new GameObject("PortalGun Enemy Memory");
                templateHolder.SetActive(false);
                Object.DontDestroyOnLoad(templateHolder);
            }

            GameObject template = Object.Instantiate(enemy, templateHolder.transform);
            template.name = enemy.name;
            return template;
        }

        private static void RemoveReward(HealthManager health)
        {
            health.SetGeoSmall(0);
            health.SetGeoMedium(0);
            health.SetGeoLarge(0);
        }
        #endregion ЗАПОМИНАНИЕ

        #region КОМНАТЫ
        public static void OnSceneChanged()
        {
            enteredNewRoom = true;
            foreach (Entry entry in entries)
                entry.SeenAlive = false;
        }

        public static void Tick()
        {
            string scene = ActiveScene();

            if (enteredNewRoom)
            {
                enteredNewRoom = false;
                if (Enabled)
                    EnterRoom(scene);
            }

            TrackLiving(scene);
        }

        private static void EnterRoom(string scene)
        {
            foreach (Entry entry in entries.Where(candidate => candidate.Scene == scene && candidate.Live == null).ToList())
                Spawn(entry);

            if (PortalGunMod.GS.RememberRemoveFromHome)
                HideOriginals(scene);
        }

        private static void Spawn(Entry entry)
        {
            if (entry.Template == null)
            {
                entries.Remove(entry);
                return;
            }

            HealthManager templateHealth = entry.Template.GetComponent<HealthManager>();
            if (templateHealth != null)
                templateHealth.hp = entry.Hp;

            Vector3 position = new(entry.Position.x, entry.Position.y, entry.Template.transform.position.z);
            GameObject enemy = Object.Instantiate(entry.Template, position, entry.Template.transform.rotation);
            enemy.name = entry.Template.name;
            USceneManager.MoveGameObjectToScene(enemy, USceneManager.GetActiveScene());
            enemy.SetActive(true);

            entry.Live = enemy;
            entry.SeenAlive = true;
        }

        private static void TrackLiving(string scene)
        {
            foreach (Entry entry in entries.Where(candidate => candidate.Scene == scene && candidate.SeenAlive).ToList())
            {
                HealthManager health = entry.Live != null ? entry.Live.GetComponent<HealthManager>() : null;
                if (health == null || health.GetIsDead())
                {
                    Remove(entry);
                    continue;
                }

                entry.Position = entry.Live.transform.position;
                entry.Hp = health.hp;
            }
        }

        private static void HideOriginals(string scene)
        {
            UScene active = USceneManager.GetActiveScene();

            foreach (Entry entry in entries)
            {
                if (entry.Home == null || entry.Home.Scene != scene || string.IsNullOrEmpty(entry.Home.Path))
                    continue;

                GameObject original = FindByPath(active, entry.Home.Path);
                if (original != null && original != entry.Live)
                    original.SetActive(false);
            }
        }
        #endregion КОМНАТЫ

        #region ОЧИСТКА
        private static void Remove(Entry entry)
        {
            if (entry.Template != null)
                Object.Destroy(entry.Template);
            entries.Remove(entry);
        }

        public static void Clear()
        {
            foreach (Entry entry in entries)
            {
                if (entry.Live != null)
                    Object.Destroy(entry.Live);
                if (entry.Template != null)
                    Object.Destroy(entry.Template);
            }
            entries.Clear();
        }
        #endregion ОЧИСТКА

        #region ПУТИ
        private static string ActiveScene() => USceneManager.GetActiveScene().name;

        private static string PathOf(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            return path;
        }

        private static GameObject FindByPath(UScene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            string rest = slash < 0 ? null : path.Substring(slash + 1);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != rootName)
                    continue;
                if (rest == null)
                    return root;

                Transform child = root.transform.Find(rest);
                if (child != null)
                    return child.gameObject;
            }
            return null;
        }
        #endregion ПУТИ
    }
}
