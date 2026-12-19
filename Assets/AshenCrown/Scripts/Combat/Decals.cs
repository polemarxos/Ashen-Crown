using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum DecalKind { Blood, Scorch, Crack }

    /// <summary>
    /// Marks that stay on the floor after a fight: blood (or dark ichor from the undead), scorch marks from fire
    /// and explosions, cracks from slams and boulders. Flat quads with procedural shapes (Shaders/Decal.shader);
    /// the oldest fade out when there are too many.
    /// </summary>
    public static class Decals
    {
        const int Max = 140;
        static readonly List<GameObject> live = new List<GameObject>();
        static Texture2D[] tex;
        static Material baseMat;

        public static void Add(DecalKind kind, Vector3 pos, float size, Color? tint = null)
        {
            if (Quality.preset == 0 && kind == DecalKind.Blood && Random.value < 0.5f) return;
            if (tex == null) Make();
            if (!baseMat) { baseMat = Art.Mat("Base_Decal"); if (!baseMat || !baseMat.shader || !baseMat.shader.isSupported) return; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Decal " + kind;
            go.transform.position = new Vector3(pos.x, 0.012f + live.Count % 7 * 0.0008f, pos.z);
            go.transform.rotation = Quaternion.Euler(90, Random.Range(0, 360f), 0);
            go.transform.localScale = Vector3.one * size;
            var m = new Material(baseMat) { mainTexture = tex[(int)kind * 2 + Random.Range(0, 2)] };
            var c = tint ?? kind switch { DecalKind.Blood => new Color(0.32f, 0.02f, 0.02f, 0.92f), DecalKind.Scorch => new Color(0.03f, 0.025f, 0.02f, 0.85f), _ => new Color(0.05f, 0.045f, 0.04f, 0.9f) };
            m.SetColor("_Color", c); m.SetColor("_BaseColor", c);
            m.SetFloat("_Smooth", kind == DecalKind.Blood ? 0.45f : 0.05f); m.SetFloat("_Smoothness", kind == DecalKind.Blood ? 0.45f : 0.05f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            go.AddComponent<DecalLife>().Init(m, kind == DecalKind.Blood ? 50f : 70f);
            live.Add(go);
            while (live.Count > Max) { if (live[0]) Object.Destroy(live[0]); live.RemoveAt(0); }
        }

        public static void Clear()
        {
            foreach (var g in live) if (g) Object.Destroy(g);
            live.Clear();
            foreach (var g in prints) if (g) Object.Destroy(g);
            prints.Clear();
            Puddles.Clear();
        }

        /// <summary>Puddles on this floor (centre, radius) for splashes.</summary>
        public static readonly List<(Vector3 p, float r)> Puddles = new List<(Vector3, float)>();
        public static bool InPuddle(Vector3 p)
        {
            foreach (var (c, r) in Puddles) if ((new Vector2(p.x - c.x, p.z - c.z)).sqrMagnitude < r * r) return true;
            return false;
        }

        // ------------------------------------------------------------ footprints
        static readonly List<GameObject> prints = new List<GameObject>();
        static Texture2D printTex;
        static Material printBase;

        /// <summary>A boot print pressed into snow or mud, facing the way the foot pointed.</summary>
        public static void Footprint(Vector3 pos, float yaw, Color c, float life)
        {
            if (Quality.preset == 0) return;
            if (!printBase) { printBase = Art.Mat("Base_Decal"); if (!printBase || !printBase.shader || !printBase.shader.isSupported) return; }
            if (!printTex)
            {
                const int W = 32, H = 64;
                printTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = (x + 0.5f) / W * 2 - 1, v = (y + 0.5f) / H;
                        // sole: a rounded front and a separate heel
                        float front = new Vector2(u / 0.9f, (v - 0.68f) / 0.3f).magnitude;
                        float heel = new Vector2(u / 0.75f, (v - 0.18f) / 0.16f).magnitude;
                        float a = Mathf.Max(Mathf.Clamp01((1f - front) * 6f), Mathf.Clamp01((1f - heel) * 6f));
                        printTex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                printTex.Apply(true);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Print";
            go.transform.position = new Vector3(pos.x, 0.011f, pos.z);
            go.transform.rotation = Quaternion.Euler(90, yaw, 0);
            go.transform.localScale = new Vector3(0.13f, 0.28f, 1);
            var m = new Material(printBase) { mainTexture = printTex };
            m.SetColor("_Color", c); m.SetColor("_BaseColor", c); m.SetFloat("_Smooth", 0.3f); m.SetFloat("_Smoothness", 0.3f);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<DecalLife>().Init(m, life);
            prints.Add(go);
            while (prints.Count > 90) { if (prints[0]) Object.Destroy(prints[0]); prints.RemoveAt(0); }
        }

        static float Noise(float x, float y, float s) => Mathf.PerlinNoise(x * s + 31.7f, y * s + 11.3f);

        static void Make()
        {
            const int N = 128;
            tex = new Texture2D[6];
            for (int v = 0; v < 6; v++)
            {
                var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                int kind = v / 2; float seed = v * 13.37f;
                var rng = new System.Random(v * 977);
                // droplets for blood
                var drops = new List<(Vector2 p, float r)>();
                if (kind == 0) for (int i = 0; i < 10; i++) drops.Add((new Vector2((float)rng.NextDouble() * 0.9f + 0.05f, (float)rng.NextDouble() * 0.9f + 0.05f), 0.02f + (float)rng.NextDouble() * 0.05f));
                // cracks: a few jagged lines from the centre
                var rays = new List<float>();
                if (kind == 2) for (int i = 0; i < 7; i++) rays.Add((float)rng.NextDouble() * Mathf.PI * 2);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N, w = (y + 0.5f) / N;
                        float dx = u - 0.5f, dy = w - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                        float n = Noise(u + seed, w, 6f), n2 = Noise(u, w + seed, 18f);
                        float a = 0;
                        if (kind == 0)
                        {
                            a = Mathf.Clamp01((0.55f + (n - 0.5f) * 0.6f - d) * 7f);
                            foreach (var (p, r) in drops) { float dd = (new Vector2(u, w) - p).magnitude; a = Mathf.Max(a, Mathf.Clamp01((r - dd) * 60f)); }
                            a *= 0.75f + n2 * 0.25f;
                        }
                        else if (kind == 1)
                        {
                            a = Mathf.Clamp01(1f - d * (0.85f + (n - 0.5f) * 0.6f));
                            a = Mathf.Pow(a, 0.7f) * (0.6f + n2 * 0.4f);
                        }
                        else
                        {
                            float ang = Mathf.Atan2(dy, dx);
                            foreach (var ra in rays)
                            {
                                float jag = (Noise(d * 3 + ra, ra, 4f) - 0.5f) * 0.5f;
                                float da = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, (ra + jag) * Mathf.Rad2Deg)) * Mathf.Deg2Rad * d;
                                a = Mathf.Max(a, Mathf.Clamp01((0.018f - da) * 70f) * Mathf.Clamp01((1f - d) * 3f));
                            }
                            a = Mathf.Max(a, Mathf.Clamp01((0.18f - d) * 6f) * 0.7f);
                        }
                        t.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                t.Apply(true);
                tex[v] = t;
            }
        }
    }

    public class DecalLife : MonoBehaviour
    {
        Material m; float life, t;
        public void Init(Material mat, float l) { m = mat; life = l; }
        void Update()
        {
            t += Time.deltaTime;
            if (t > life - 5f) m.SetFloat("_Fade", Mathf.Clamp01((life - t) / 5f));
            if (t > life) Destroy(gameObject);
        }
    }
}
