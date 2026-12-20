using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// Music and announcer. Clips live in Resources/Audio (made with ElevenLabs on Sudhi's paid
    /// plan): music_menu, music_race, vo_3/2/1/go, vo_finish, vo_checkpoint, vo_perfect,
    /// vo_gate, sfx_splash. A missing clip is simply silent, so the game runs without them.
    /// Music ducks while the announcer speaks.
    /// </summary>
    public class Audio : MonoBehaviour
    {
        static Audio inst;
        AudioSource music, voice, sfx;
        string musicName;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        const float MusicVolume = 0.45f;

        static Audio I
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("Audio");
                    DontDestroyOnLoad(go);
                    inst = go.AddComponent<Audio>();
                    inst.music = go.AddComponent<AudioSource>();
                    inst.music.loop = true;
                    inst.music.volume = MusicVolume;
                    inst.voice = go.AddComponent<AudioSource>();
                    inst.sfx = go.AddComponent<AudioSource>();
                    foreach (var s in new[] { inst.music, inst.voice, inst.sfx }) { s.playOnAwake = false; s.spatialBlend = 0f; }
                }
                return inst;
            }
        }

        AudioClip Clip(string name)
        {
            if (!cache.TryGetValue(name, out var c)) cache[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            return c;
        }

        /// <summary>Switch the looping music (no restart if it's already playing).</summary>
        public static void Music(string name)
        {
            var a = I;
            if (a.musicName == name && a.music.isPlaying) return;
            var c = a.Clip(name);
            a.musicName = name;
            a.music.Stop();
            if (c == null) return;
            a.music.clip = c;
            a.music.Play();
        }

        /// <summary>Announcer line; cuts off the previous line so calls stay snappy.</summary>
        public static void Say(string name)
        {
            var a = I;
            var c = a.Clip(name);
            if (c == null) return;
            a.voice.Stop();
            a.voice.clip = c;
            a.voice.Play();
        }

        public static void Play(string name, float volume = 1f)
        {
            var a = I;
            var c = a.Clip(name);
            if (c != null) a.sfx.PlayOneShot(c, volume);
        }

        void Update()
        {
            float target = voice.isPlaying ? MusicVolume * 0.4f : MusicVolume;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * 1.5f);
        }
    }
}
