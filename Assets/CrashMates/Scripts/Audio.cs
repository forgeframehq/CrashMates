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

        // ---------------------------------------------------------------- beat (timing on the music)

        float beatPeriod = -1f, beatPhase;
        string beatOf;

        /// <summary>Seconds per beat of the music now playing (estimated once from the clip's own
        /// samples), or 0 when unknown. Used to put the timing sweet spots on the beat.</summary>
        public static float BeatPeriod { get { var a = I; a.Analyse(); return a.beatPeriod > 0f ? a.beatPeriod : 0f; } }

        /// <summary>Seconds from now until the next beat that is at least `minLead` away (0 = no beat known).</summary>
        public static float UntilBeat(float minLead)
        {
            var a = I;
            a.Analyse();
            if (a.beatPeriod <= 0f || !a.music.isPlaying || a.music.clip == null) return 0f;
            float t = a.music.time - a.beatPhase + minLead;
            float k = Mathf.Ceil(t / a.beatPeriod) * a.beatPeriod;
            return k - t + minLead;
        }

        void Analyse()
        {
            if (music == null || music.clip == null || beatOf == musicName) return;
            beatOf = musicName;
            beatPeriod = -1f;
            try
            {
                var clip = music.clip;
                if (clip.loadType == AudioClipLoadType.Streaming) return;
                int ch = clip.channels, rate = clip.frequency;
                int frames = Mathf.Min(clip.samples, rate * 40);
                var data = new float[frames * ch];
                if (!clip.GetData(data, 0)) return;
                // Energy envelope at 100 Hz, then its rises (onsets).
                int hop = rate / 100, n = frames / hop;
                var env = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float e = 0f;
                    for (int j = i * hop * ch; j < (i + 1) * hop * ch; j++) e += data[j] * data[j];
                    env[i] = Mathf.Sqrt(e / (hop * ch));
                }
                var on = new float[n];
                for (int i = 1; i < n; i++) on[i] = Mathf.Max(0f, env[i] - env[i - 1]);
                // Autocorrelation over 70-180 BPM (lags 33-86 frames), favouring ~120.
                int bestLag = 0; float best = 0f;
                for (int lag = 33; lag <= 86; lag++)
                {
                    float sum = 0f;
                    for (int i = lag; i < n; i++) sum += on[i] * on[i - lag];
                    float bpm = 6000f / lag;
                    sum *= 1f - 0.25f * Mathf.Abs(Mathf.Log(bpm / 120f, 2f));
                    if (sum > best) { best = sum; bestLag = lag; }
                }
                if (bestLag == 0) return;
                // Phase: where in the period the onsets pile up.
                float bestP = 0f; int bestOff = 0;
                for (int off = 0; off < bestLag; off++)
                {
                    float sum = 0f;
                    for (int i = off; i < n; i += bestLag) sum += on[i];
                    if (sum > bestP) { bestP = sum; bestOff = off; }
                }
                beatPeriod = bestLag / 100f;
                beatPhase = bestOff / 100f;
                Debug.Log($"[Audio] {musicName}: beat every {beatPeriod:0.00} s (~{60f / beatPeriod:0} BPM), phase {beatPhase:0.00} s");
            }
            catch (System.Exception e) { Debug.Log("[Audio] beat analysis skipped: " + e.Message); beatPeriod = -1f; }
        }

        // ---------------------------------------------------------------- little made-in-code sounds

        readonly Dictionary<string, AudioClip> tones = new Dictionary<string, AudioClip>();

        /// <summary>Short synthesized blip: "perfect" (bright ding), "good" (soft tick), "miss" (low bonk), "combo" (rising arpeggio).</summary>
        public static void Blip(string kind, float volume = 0.6f)
        {
            var a = I;
            if (!a.tones.TryGetValue(kind, out var c)) a.tones[kind] = c = MakeTone(kind);
            a.sfx.PlayOneShot(c, volume);
        }

        static AudioClip MakeTone(string kind)
        {
            const int rate = 44100;
            float dur = kind == "combo" ? 0.42f : kind == "miss" ? 0.28f : 0.16f;
            int n = (int)(rate * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate, v = 0f;
                switch (kind)
                {
                    case "perfect": v = (Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1976f * t)) * Mathf.Exp(-t * 18f); break;
                    case "good": v = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 30f); break;
                    case "miss": { float f = Mathf.Lerp(220f, 90f, t / dur); v = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.5f * Mathf.Exp(-t * 9f); break; }
                    default: { int step = Mathf.Min(3, (int)(t / 0.1f)); float f = 784f * Mathf.Pow(1.26f, step); v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-(t - step * 0.1f) * 14f); break; }
                }
                d[i] = v * 0.5f;
            }
            var clip = AudioClip.Create("blip_" + kind, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        void Update()
        {
            float target = voice.isPlaying ? MusicVolume * 0.4f : MusicVolume;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * 1.5f);
        }
    }
}
