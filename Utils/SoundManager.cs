using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PortalGun.Utils;
using UnityEngine;
using UnityEngine.Audio;

namespace PortalGun.Audio
{
    internal sealed class SoundManager : MonoBehaviour
    {
        private const float HearDistance = 15f;

        private static readonly Dictionary<string, AudioClip> clips = new();
        private static readonly Dictionary<string, List<AudioClip>> groups = new();
        private static readonly Dictionary<string, AudioClip> lastPlayed = new();

        private static readonly List<Loop> loops = new();
        private static SoundManager instance;
        private AudioSource source;

        private sealed class Loop
        {
            public AudioSource Source;
            public float BaseVolume;
            public bool Spatial;
            public float HearDistance;
        }

        private void Update()
        {
            loops.RemoveAll(loop => loop.Source == null);

            foreach (Loop loop in loops)
                loop.Source.volume = LoopVolume(loop);
        }

        private static float LoopVolume(Loop loop)
        {
            float volume = loop.BaseVolume * PortalGunMod.GS.SoundVolume;
            if (loop.Spatial)
                volume *= Attenuation(loop.Source.transform.position, loop.HearDistance);
            return volume;
        }

        private static float Attenuation(Vector2 position, float hearDistance)
        {
            HeroController hero = HeroController.instance;
            if (hero == null)
                return 1f;

            float closeness = Mathf.Clamp01(1f - Vector2.Distance(hero.transform.position, position) / hearDistance);
            return closeness * closeness;
        }

        #region СОЗДАНИЕ
        private void Awake()
        {
            instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;

            if (clips.Count == 0)
                LoadAll();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private static void LoadAll()
        {
            foreach (string file in ResourceLoader.FindAll(".wav"))
            {
                AudioClip clip = ResourceLoader.LoadAudio(file);
                if (clip == null)
                    continue;

                string name = Path.GetFileNameWithoutExtension(file);
                clips[name] = clip;

                string group = Regex.Replace(name, @"_?\d+$", "");
                if (!groups.TryGetValue(group, out List<AudioClip> list))
                    groups[group] = list = new List<AudioClip>();
                list.Add(clip);
            }
            PortalGunMod.LogInfo($"[Sound] loaded {clips.Count} sounds in {groups.Count} groups");
        }
        #endregion СОЗДАНИЕ

        #region ПРОИГРЫВАНИЕ
        public static void Play(string name, float volume = 1f)
        {
            if (clips.TryGetValue(name, out AudioClip clip))
                PlayClip(clip, volume);
            else
                PortalGunMod.LogInfo($"[Sound] no sound '{name}'");
        }

        public static void PlayRandom(string group, float volume = 1f)
        {
            AudioClip clip = PickFromGroup(group);
            if (clip != null)
                PlayClip(clip, volume);
        }

        public static void PlayAt(string nameOrGroup, Vector2 position, float volume = 1f)
        {
            volume *= Attenuation(position, HearDistance);
            if (volume <= 0.01f)
                return;

            AudioClip clip = clips.TryGetValue(nameOrGroup, out AudioClip exact) ? exact : PickFromGroup(nameOrGroup);
            if (clip != null)
                PlayClip(clip, volume);
        }

        public static AudioSource CreateLoop(GameObject host, string name, float volume = 1f, bool spatial = false, float hearDistance = HearDistance)
        {
            if (!clips.TryGetValue(name, out AudioClip clip))
                return null;

            AudioSource source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = FindSfxGroup();
            source.playOnAwake = true;
            source.time = Random.Range(0f, clip.length * 0.95f);

            var loop = new Loop { Source = source, BaseVolume = volume, Spatial = spatial, HearDistance = hearDistance };
            loops.Add(loop);
            source.volume = LoopVolume(loop);

            if (host.activeInHierarchy)
                source.Play();
            return source;
        }
        #endregion ПРОИГРЫВАНИЕ

        #region ВНУТРЕННЕЕ
        private static void PlayClip(AudioClip clip, float volume)
        {
            if (instance == null)
                return;

            if (instance.source.outputAudioMixerGroup == null)
                instance.source.outputAudioMixerGroup = FindSfxGroup();

            instance.source.PlayOneShot(clip, volume * PortalGunMod.GS.SoundVolume);
        }

        private static AudioClip PickFromGroup(string group)
        {
            if (!groups.TryGetValue(group, out List<AudioClip> list) || list.Count == 0)
            {
                PortalGunMod.LogInfo($"[Sound] no group '{group}'");
                return null;
            }

            AudioClip clip = list[Random.Range(0, list.Count)];
            if (list.Count > 1 && lastPlayed.TryGetValue(group, out AudioClip last) && clip == last)
                clip = list[(list.IndexOf(clip) + 1) % list.Count];

            lastPlayed[group] = clip;
            return clip;
        }

        private static AudioMixerGroup FindSfxGroup()
        {
            HeroController hero = HeroController.instance;
            if (hero == null)
                return null;

            AudioSource heroSource = hero.GetComponent<AudioSource>();
            return heroSource != null ? heroSource.outputAudioMixerGroup : null;
        }
        #endregion ВНУТРЕННЕЕ
    }
}