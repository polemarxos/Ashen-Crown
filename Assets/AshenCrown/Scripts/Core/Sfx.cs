using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Synthesized one-shot sounds (no audio files yet) played from a small pool of 3D sources.</summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static Transform root;
        public static float volume = 0.8f;
        static int last;

        static AudioClip Make(string name, float len, System.Func<float, System.Random, float> f, int seed)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, rng), -1, 1);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
        static float Env(float t, float a, float len) => t < a ? t / a : Mathf.Exp(-(t - a) / len);

        static AudioClip[] Variants(string name)
        {
            if (clips.TryGetValue(name, out var v)) return v;
            // real recordings first (Resources/Audio/<name>_<n>.ogg, see Tools/Assets/fetch_sounds.py)
            var rec = new List<AudioClip>();
            for (int i = 1; i <= 12; i++) { var c = Resources.Load<AudioClip>("Audio/" + name + "_" + i); if (c) rec.Add(c); else if (i > 1) break; }
            if (rec.Count > 0) { clips[name] = v = rec.ToArray(); return v; }
            v = new AudioClip[3];
            for (int k = 0; k < v.Length; k++)
            {
                float lp = 0, lp2 = 0, ph = 0;
                int s = name.GetHashCode() + k * 977;
                float pitch = 1f + (k - 1) * 0.07f;
                switch (name)
                {
                    case "swing":
                        v[k] = Make(name, 0.28f, (t, r) => { float w = Mathf.Sin(t / 0.28f * Mathf.PI); lp += (Noise(r) - lp) * (0.08f + 0.3f * w); return lp * w * 0.9f; }, s); break;
                    case "hit":
                        v[k] = Make(name, 0.3f, (t, r) => { ph += 2 * Mathf.PI * (90 * pitch) / Rate * (1 - t); lp += (Noise(r) - lp) * 0.35f; return (Mathf.Sin(ph) * 0.8f + lp * 0.7f) * Env(t, 0.003f, 0.06f); }, s); break;
                    case "metal":
                        v[k] = Make(name, 0.5f, (t, r) => { float e = Env(t, 0.002f, 0.09f); return (Mathf.Sin(t * 2 * Mathf.PI * 1830 * pitch) * 0.3f + Mathf.Sin(t * 2 * Mathf.PI * 2710 * pitch) * 0.25f + Noise(r) * 0.3f * Env(t, 0.001f, 0.01f)) * e; }, s); break;
                    case "fire":
                        v[k] = Make(name, 0.6f, (t, r) => { lp += (Noise(r) - lp) * 0.12f; lp2 += (lp - lp2) * 0.2f; return (lp - lp2) * 3f * Env(t, 0.03f, 0.18f) + lp2 * Env(t, 0.02f, 0.25f); }, s); break;
                    case "boom":
                        v[k] = Make(name, 1.4f, (t, r) => { lp += (Noise(r) - lp) * (0.25f * Mathf.Exp(-t * 3) + 0.02f); ph += 2 * Mathf.PI * (55 * pitch * (1 - t * 0.4f)) / Rate; return (lp * 1.6f + Mathf.Sin(ph) * 0.7f) * Env(t, 0.004f, 0.35f); }, s); break;
                    case "heal":
                        v[k] = Make(name, 1.0f, (t, r) => { float e = Env(t, 0.08f, 0.35f); return (Mathf.Sin(t * 2 * Mathf.PI * 523 * pitch) + Mathf.Sin(t * 2 * Mathf.PI * 784 * pitch) * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 1046 * pitch) * 0.3f) * 0.25f * e; }, s); break;
                    case "roll":
                        v[k] = Make(name, 0.35f, (t, r) => { lp += (Noise(r) - lp) * 0.05f; return lp * 2.5f * Mathf.Sin(t / 0.35f * Mathf.PI); }, s); break;
                    case "hurt":
                        v[k] = Make(name, 0.35f, (t, r) => { ph += 2 * Mathf.PI * (180 * pitch - t * 200) / Rate; lp += (Noise(r) - lp) * 0.3f; return (Mathf.Sin(ph) * 0.5f + lp * 0.5f) * Env(t, 0.005f, 0.09f); }, s); break;
                    case "death":
                        v[k] = Make(name, 0.9f, (t, r) => { ph += 2 * Mathf.PI * (120 * pitch - t * 70) / Rate; lp += (Noise(r) - lp) * 0.1f; return (Mathf.Sin(ph) + Mathf.Sin(ph * 1.5f) * 0.4f + lp) * 0.35f * Env(t, 0.03f, 0.3f); }, s); break;
                    case "gate_close":
                        v[k] = Make(name, 0.9f, (t, r) => { lp += (Noise(r) - lp) * 0.3f; float clank = Env(t, 0.001f, 0.12f); return (lp * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 140) * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 1210) * 0.2f) * clank; }, s); break;
                    case "gate_open":
                        v[k] = Make(name, 1.5f, (t, r) => { lp += (Noise(r) - lp) * 0.08f; float ratchet = (Mathf.Repeat(t * 14, 1) < 0.15f) ? 1 : 0.15f; return lp * 1.4f * ratchet * Env(t, 0.05f, 0.9f); }, s); break;
                    case "roar":
                        v[k] = Make(name, 2.2f, (t, r) => { ph += 2 * Mathf.PI * (65 + 15 * Mathf.Sin(t * 6)) / Rate; lp += (Noise(r) - lp) * 0.15f; return (Mathf.Sin(ph) * Mathf.Sin(ph * 2.01f) + lp * 0.9f) * 0.6f * Env(t, 0.25f, 0.8f); }, s); break;
                    case "click":
                        v[k] = Make(name, 0.08f, (t, r) => Mathf.Sin(t * 2 * Mathf.PI * 900) * Env(t, 0.001f, 0.015f) * 0.5f, s); break;
                    case "chime":
                        v[k] = Make(name, 1.6f, (t, r) => (Mathf.Sin(t * 2 * Mathf.PI * 660) + Mathf.Sin(t * 2 * Mathf.PI * 990) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 1320) * 0.3f) * 0.3f * Env(t, 0.01f, 0.5f), s); break;
                    default:
                        v[k] = Make(name, 0.2f, (t, r) => Noise(r) * Env(t, 0.002f, 0.04f), s); break;
                }
            }
            clips[name] = v;
            return v;
        }

        public static void Play(string name, Vector3 pos, float vol = 1f, float spatial = 1f, float pitch = 1f)
        {
            if (root == null)
            {
                root = new GameObject("Sfx").transform;
                Object.DontDestroyOnLoad(root.gameObject);
                for (int i = 0; i < 24; i++)
                {
                    var s = new GameObject("src").AddComponent<AudioSource>();
                    s.transform.SetParent(root);
                    s.playOnAwake = false; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2; s.maxDistance = 40;
                    var lp = s.gameObject.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 22000; lp.enabled = false;
                    pool.Add(s);
                }
            }
            var v = Variants(name);
            var src = pool[last = (last + 1) % pool.Count];
            src.transform.position = pos;
            src.spatialBlend = spatial;
            src.clip = v[Random.Range(0, v.Length)];
            src.pitch = Random.Range(0.94f, 1.06f) * pitch;
            float v2 = vol * volume * Random.Range(0.86f, 1f);
            // behind a wall: muffled and quieter
            var lpf = src.GetComponent<AudioLowPassFilter>();
            bool behind = false;
            var cam = Camera.main;
            if (spatial > 0.5f && cam)
            {
                var from = cam.transform.position; var to = pos + Vector3.up * 0.8f;
                var d = to - from;
                if (d.magnitude > 1.5f && Physics.Raycast(from, d.normalized, out var hit, d.magnitude - 0.6f, Layers.WorldMask)) behind = true;
            }
            if (lpf) { lpf.enabled = behind; lpf.cutoffFrequency = behind ? 900f : 22000f; }
            src.volume = behind ? v2 * 0.55f : v2;
            src.Play();
        }

        static float voiceAt;
        static readonly Dictionary<string, float> voiceNext = new Dictionary<string, float>();
        /// <summary>
        /// Shouts, growls, grunts, pain and death cries. A fight with eight enemies would otherwise be a wall of
        /// screaming: one voice at a time across the whole fight, each kind rests a while, and they sit quieter
        /// in the mix than weapons and footsteps.
        /// </summary>
        public static bool Voice(string name, Vector3 pos, float vol, float chance = 1f, float gap = 1.1f, float rest = 3f)
        {
            float now = Time.unscaledTime;
            if (Random.value > chance || now < voiceAt) return false;
            if (voiceNext.TryGetValue(name, out var t) && now < t) return false;
            voiceAt = now + gap;
            voiceNext[name] = now + rest;
            Play(name, pos, vol * 0.7f);
            return true;
        }

        public static void Ui(string name) => Play(name, Vector3.zero, 0.6f, 0f);

        /// <summary>
        /// A looping 3D sound on an object (a fire crackling, a torch, the portal's hum, a banner flapping, lava):
        /// heard only near it, started at a random point so many of them never sound in step.
        /// </summary>
        public static AudioSource Loop(string name, Transform parent, Vector3 lp, float vol, float near = 1.5f, float far = 12f)
        {
            if (!parent) return null;
            var v = Variants(name);
            if (v == null || v.Length == 0 || Resources.Load<AudioClip>("Audio/" + name + "_1") == null) return null;
            var go = new GameObject("Loop " + name);
            go.transform.SetParent(parent, false); go.transform.localPosition = lp;
            var s = go.AddComponent<AudioSource>();
            s.clip = v[Random.Range(0, v.Length)];
            s.loop = true; s.playOnAwake = false; s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = near; s.maxDistance = far;
            s.dopplerLevel = 0f; s.priority = 200;
            s.volume = vol * volume;
            s.pitch = Random.Range(0.95f, 1.05f);
            s.time = Random.Range(0f, Mathf.Max(0f, s.clip.length - 0.1f));
            s.Play();
            go.AddComponent<LoopVolume>().baseVol = vol;
            return s;
        }

        /// <summary>The step sound for the ground at a point: paving, dirt paths, grass and leaves off the path, snow, mud, stone halls.</summary>
        public static string Surface(Vector3 p)
        {
            var b = Sky.current;
            if (b == null) return "step";
            if (!b.outdoor) return Has("step_stone") ? "step_stone" : "step";
            bool inRoom = false;
            var c = Game.I ? Game.I.castle : null;
            if (c != null) foreach (var r in c.rooms) if (r.Contains(p)) { inRoom = true; break; }
            if (c != null && !inRoom) foreach (var cr in c.corridors) if (cr.rect.Contains(new Vector2(p.x, p.z))) { inRoom = true; break; }
            return b.look switch
            {
                Area.Frostpeak => "step_snow",
                Area.Marsh => "step_mud",
                Area.Courtyard => "step",
                _ => inRoom && Has("step_dirt") ? "step_dirt" : "step_grass",
            };
        }

        public static bool Has(string name) => Variants(name).Length > 0 && Resources.Load<AudioClip>("Audio/" + name + "_1") != null;

        static AudioReverbZone zone;
        /// <summary>The space you're in: crypts echo, halls ring, outdoors is open. Follows the camera.</summary>
        public static void SetSpace(Biome b)
        {
            var cam = Camera.main;
            if (!cam) return;
            if (!zone) { zone = cam.gameObject.AddComponent<AudioReverbZone>(); zone.minDistance = 500; zone.maxDistance = 1000; }
            zone.reverbPreset = b == null ? AudioReverbPreset.Room : b.look switch
            {
                Area.Catacombs => AudioReverbPreset.Cave,
                Area.Castle => AudioReverbPreset.StoneCorridor,
                Area.Forge => AudioReverbPreset.Hangar,
                Area.Frostpeak => AudioReverbPreset.Mountains,
                Area.Courtyard => AudioReverbPreset.Alley,
                _ => AudioReverbPreset.Forest,
            };
        }
    }

    /// <summary>Keeps a looping sound at the game's sound volume.</summary>
    public class LoopVolume : MonoBehaviour
    {
        public float baseVol = 1f;
        AudioSource src;
        void Start() => src = GetComponent<AudioSource>();
        void Update() { if (src) src.volume = baseVol * Sfx.volume; }
    }
}
