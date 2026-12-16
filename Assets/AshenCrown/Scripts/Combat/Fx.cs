using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Visual effects built in code: particles, ground rings, telegraphs, slashes, damage numbers.</summary>
    public static class Fx
    {
        static Texture2D soft, ring;
        static Mesh disc, ringMesh;

        public static Texture2D Soft
        {
            get
            {
                if (soft != null) return soft;
                soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                    {
                        float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f;
                        float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                        soft.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                soft.Apply();
                return soft;
            }
        }

        static Texture2D flameTex;

        /// <summary>
        /// 2×2 flipbook of flame tongues: narrow, ragged, bright at the root, made with value noise so each
        /// particle reads as a lick of fire instead of a round glow.
        /// </summary>
        public static Texture2D FlameTex
        {
            get
            {
                if (flameTex != null) return flameTex;
                const int N = 128;
                flameTex = new Texture2D(N * 2, N * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int f = 0; f < 4; f++)
                {
                    int ox = (f % 2) * N, oy = (f / 2) * N;
                    float seed = f * 17.3f;
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N;      // v: 0 root, 1 tip
                            float n1 = Mathf.PerlinNoise(u * 2.2f + seed, v * 3.5f - seed);
                            float n2 = Mathf.PerlinNoise(u * 6f + seed * 2, v * 8f + seed);
                            float sway = (n1 - 0.5f) * 0.5f * v;
                            float width = Mathf.Lerp(0.55f, 0.04f, Mathf.Pow(v, 0.8f)) * (0.8f + n2 * 0.4f);
                            float d = Mathf.Abs(u - sway) / Mathf.Max(0.02f, width);
                            float a = Mathf.Clamp01(1f - d);
                            a = a * a * (3f - 2f * a);
                            a *= Mathf.Clamp01(v * 6f) * Mathf.Clamp01((1f - v) * 1.4f + n2 * 0.3f);
                            float hot = Mathf.Clamp01(1f - v * 1.3f) * Mathf.Clamp01(1f - d * 1.2f);
                            flameTex.SetPixel(ox + x, oy + y, new Color(1f, 0.85f + hot * 0.15f, 0.6f + hot * 0.4f, a));
                        }
                }
                flameTex.Apply(true);
                return flameTex;
            }
        }

        internal static Material FlameMat(Color c)
        {
            var m = Art.Additive(c);
            m.mainTexture = FlameTex;
            return m;
        }

        internal static Texture2D RingTex
        {
            get
            {
                if (ring != null) return ring;
                ring = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                    {
                        float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 64f;
                        float edge = Mathf.Exp(-Mathf.Pow((d - 0.93f) / 0.045f, 2));
                        float fill = d < 0.95f ? 0.05f + 0.08f * d * d : 0;
                        ring.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(edge + fill)));
                    }
                ring.Apply();
                return ring;
            }
        }

        internal static Mesh Disc
        {
            get
            {
                if (disc != null) return disc;
                disc = new Mesh();
                disc.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
                disc.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                disc.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                disc.RecalculateNormals(); disc.RecalculateBounds();
                return disc;
            }
        }

        internal static Material ParticleMat(Color c, bool additive = true)
        {
            var m = additive ? Art.Additive(c) : Art.Alpha(c);
            m.mainTexture = Soft;
            return m;
        }

        public static ParticleSystem Flame(Transform parent, Vector3 lp, float size, Color? tint = null)
        {
            var col = tint ?? new Color(1f, 0.5f, 0.18f);
            var go = new GameObject("Flame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * size, 0.8f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f * size, 0.42f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.startColor = new ParticleSystem.MinMaxGradient(col, Color.Lerp(col, new Color(1f, 0.85f, 0.4f), 0.5f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 38 * Mathf.Sqrt(size);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = 0.1f * size;
            var tsa = ps.textureSheetAnimation; tsa.enabled = true; tsa.numTilesX = 2; tsa.numTilesY = 2;
            tsa.animation = ParticleSystemAnimationType.WholeSheet; tsa.startFrame = new ParticleSystem.MinMaxCurve(0, 3.99f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f); tsa.cycleCount = 1;
            sh.rotation = new Vector3(-90, 0, 0);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1, 0.4f, 0.1f), 0.6f), new GradientColorKey(new Color(0.3f, 0.05f, 0), 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            c.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = FlameMat(new Color(1, 1, 1, 0.5f));
            ps.Play();
            return ps;
        }

        /// <summary>A tall column of dark smoke (burning buildings).</summary>
        public static ParticleSystem Smoke(Transform parent, Vector3 lp, float size)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f * size, 4f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new Color(0.12f, 0.105f, 0.095f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            main.loop = true; main.prewarm = true;   // a full column from the first frame, not a lone dark ball
            var em = ps.emission; em.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12; sh.radius = 0.6f * size; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(1.2f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0.4f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            c.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat(Color.white, false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        /// <summary>Status glow around a hero (burning, poisoned, chilled).</summary>
        public static ParticleSystem Aura(Transform parent, Color c, bool fire) => Embers(parent, Vector3.up * (fire ? 0.6f : 1f), 0.5f, c);

        public static ParticleSystem Embers(Transform parent, Vector3 lp, float radius, Color? tint = null)
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
            main.startColor = tint ?? new Color(1f, 0.55f, 0.2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;
            var em = ps.emission; em.rateOverTime = 10 * radius;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0);
            var n = ps.noise; n.enabled = true; n.strength = 0.4f; n.frequency = 0.6f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMat(Color.white);
            ps.Play();
            return ps;
        }

        /// <summary>One-shot particle burst at a world position.</summary>
        public static void Burst(Vector3 pos, Color col, float radius, int count, float life = 0.6f, float up = 0f)
        {
            var go = new GameObject("Burst");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.duration = 0.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.2f, radius * 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f + radius * 0.05f, 0.25f + radius * 0.1f);
            main.startColor = col;
            main.gravityModifier = -up;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.2f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 3f;
            bool fiery = col.r > 0.8f && col.g > 0.25f && col.g < 0.75f && col.b < 0.35f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = fiery ? FlameMat(new Color(1, 1, 1, 0.42f)) : ParticleMat(Color.white);
            if (fiery) { var rot = main; rot.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); }
            ps.Play();
            Object.Destroy(go, life + 0.5f);
            if (fiery && radius > 1f) SmokePuff(pos, radius);
            if (fiery && radius > 0.9f && pos.y < 2f) Decals.Add(DecalKind.Scorch, pos, radius * 1.6f);
        }

        /// <summary>Dark smoke rising after an explosion.</summary>
        internal static void SmokePuff(Vector3 pos, float radius)
        {
            var go = new GameObject("SmokePuff");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.duration = 0.3f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.3f, radius * 0.55f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new Color(0.22f, 0.2f, 0.19f, 0.28f);
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Clamp(radius * 2, 3, 10)) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius * 0.4f;
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            c.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.7f, 1, 1.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat(Color.white, false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Object.Destroy(go, 3f);
        }

        public static void Light(Vector3 pos, Color col, float range, float intensity, float life)
        {
            var go = new GameObject("FlashLight");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            go.AddComponent<Fade>().Init(life, l);
        }

        /// <summary>Flat ground ring (telegraph, heal, zone edge).</summary>
        public static GameObject Ring(Vector3 pos, float radius, Color col, float life, bool grow = false, Transform parent = null)
        {
            var go = new GameObject("Ring");
            if (parent) go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 0.04f;
            go.transform.localScale = Vector3.one * radius;
            go.AddComponent<MeshFilter>().sharedMesh = Disc;
            var r = go.AddComponent<MeshRenderer>();
            var m = Art.Additive(col);
            m.mainTexture = RingTex;
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (life > 0) go.AddComponent<Fade>().Init(life, m, grow ? radius : 0);
            return go;
        }

        /// <summary>Enemy attack warning: a ring that fills up over the windup.</summary>
        public static void Telegraph(Vector3 pos, float radius, float windup, Color col)
        {
            Ring(pos, radius, col * 0.6f, windup + 0.1f);
            var inner = Ring(pos, 0.05f, col, windup + 0.1f);
            inner.AddComponent<Grow>().Init(radius, windup);
        }

        public static void Slash(Vector3 pos, Vector3 dir, float range, float arcDeg, Color col)
        {
            int n = 14;
            var go = new GameObject("Slash");
            go.transform.position = pos + Vector3.up * 1.1f;
            var mesh = new Mesh();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int i = 0; i <= n; i++)
            {
                float a = (yaw - arcDeg / 2 + arcDeg * i / n) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * range * 0.72f); v.Add(d * range);
                float edge = Mathf.Sin(Mathf.PI * i / n);
                uv.Add(new Vector2(0.5f, 0.98f - 0.3f * edge)); uv.Add(new Vector2(0.5f, 0.98f));
                if (i > 0) { int k = i * 2; t.AddRange(new[] { k - 2, k - 1, k + 1, k - 2, k + 1, k }); }
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var m = Art.Additive(col); m.mainTexture = Soft;
            r.sharedMaterial = m;
            go.AddComponent<Fade>().Init(0.22f, m);
        }

        /// <summary>Jagged lightning (kind 0) between two points.</summary>
        public static void Line(int kind, Vector3 a, Vector3 b)
        {
            var go = new GameObject("Bolt Line");
            var lr = go.AddComponent<LineRenderer>();
            int n = 9;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (n - 1f));
                if (i > 0 && i < n - 1) p += Random.insideUnitSphere * 0.35f;
                lr.SetPosition(i, p);
            }
            lr.widthMultiplier = 0.12f;
            var m = Art.Additive(new Color(0.55f, 0.75f, 1f, 0.9f)); m.mainTexture = Soft;
            lr.sharedMaterial = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<Fade>().Init(0.25f, m);
            Light(Vector3.Lerp(a, b, 0.5f), new Color(0.6f, 0.75f, 1f), 7, 3, 0.2f);
            Sfx.Play("zap", b, 0.6f);
        }

        // ---------------- floating damage numbers ----------------
        public struct Number { public Vector3 pos; public string text; public Color col; public float t; public float size; public int key, value; public Transform follow; }
        public static readonly List<Number> numbers = new List<Number>();

        /// <summary>
        /// Damage that adds up: hits on the same target within half a second merge into one growing number,
        /// so fast attacks and damage over time stay readable.
        /// </summary>
        public static void NumStack(Transform target, float height, int amount, Color col, float size, int key)
        {
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var n = numbers[i];
                if (n.key != key || n.t > 0.5f) continue;
                n.value += amount; n.text = n.value.ToString(); n.t = Mathf.Min(n.t, 0.15f);
                n.size = Mathf.Min(1.6f, Mathf.Max(n.size, size) + 0.04f); n.col = col;
                numbers[i] = n;
                return;
            }
            numbers.Add(new Number { pos = target.position + Vector3.up * height + new Vector3(Random.Range(-0.25f, 0.25f), 0, Random.Range(-0.25f, 0.25f)), text = amount.ToString(), col = col, size = size, key = key, value = amount, follow = target });
            if (numbers.Count > 80) numbers.RemoveAt(0);
        }
        public static void Num(Vector3 pos, string text, Color col, float size = 1f)
        {
            numbers.Add(new Number { pos = pos + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f)), text = text, col = col, t = 0, size = size });
            if (numbers.Count > 80) numbers.RemoveAt(0);
        }
    }

    public class Fade : MonoBehaviour
    {
        float life, t, startScale; Material mat; Light l; float baseI; Color baseC;
        public void Init(float life, Material m, float grow = 0) { this.life = life; mat = m; baseC = m.GetColor("_TintColor"); startScale = grow; }
        public void Init(float life, Light light) { this.life = life; l = light; baseI = light.intensity; }
        void Update()
        {
            t += Time.deltaTime;
            float k = 1 - Mathf.Clamp01(t / life);
            if (mat) mat.SetColor("_TintColor", new Color(baseC.r, baseC.g, baseC.b, baseC.a * k));
            if (l) l.intensity = baseI * k;
            if (startScale > 0) transform.localScale = Vector3.one * startScale * (1 + (1 - k) * 0.25f);
            if (t >= life) Destroy(gameObject);
        }
    }

    public class Grow : MonoBehaviour
    {
        float target, time, t;
        public void Init(float r, float dur) { target = r; time = Mathf.Max(0.05f, dur); }
        void Update() { t += Time.deltaTime; transform.localScale = Vector3.one * Mathf.Lerp(0.05f, target, Mathf.Clamp01(t / time)); }
    }
}
