using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AshenCrown
{
    /// <summary>
    /// Hand-made dressing built in code where no model fits: cloth banners that move in the wind, a living portal,
    /// iron chains of real links, sharp spikes, wax candles with drips standing in holders and sconces, cobwebs
    /// and soot. Textures from Resources/Art/Decor (Tools/Assets/make_decor.py) and the tiling surface textures.
    /// </summary>
    public static class Dressing
    {
        static readonly Dictionary<string, Texture2D> texs = new Dictionary<string, Texture2D>();
        public static Texture2D Tex(string n)
        {
            if (!texs.TryGetValue(n, out var t)) texs[n] = t = Resources.Load<Texture2D>("Art/Decor/" + n);
            return t;
        }

        // ------------------------------------------------------------------ banners

        static readonly Dictionary<string, Material> bannerMats = new Dictionary<string, Material>();
        /// <summary>Cloth with a crest (banner_knight, _pyromancer, _rogue, _warden, _crown, _skull): two-sided, cut out.</summary>
        public static Material BannerMat(string name)
        {
            if (bannerMats.TryGetValue(name, out var m)) return m;
            var sh = Shader.Find("AshenCrown/Foliage");
            var tex = Tex("banner_" + name); var alpha = Tex("banner_" + name + "_alpha");
            if (sh == null || tex == null) { m = Art.Color(new Color(0.4f, 0.1f, 0.08f), 0.1f); bannerMats[name] = m; return m; }
            m = new Material(sh) { name = "Banner_" + name };
            m.mainTexture = tex;
            if (alpha) m.SetTexture("_AlphaTex", alpha);
            var linen = Art.Mat("T_rough_linen");
            if (linen && linen.HasProperty("_BumpMap") && linen.GetTexture("_BumpMap")) m.SetTexture("_BumpMap", linen.GetTexture("_BumpMap"));
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Wind", 0f);
            m.color = Color.white;
            m.enableInstancing = false;
            bannerMats[name] = m;
            return m;
        }

        /// <summary>
        /// A banner hanging from a pole's crossbar at `top` (its top edge centre), facing `facing`, rippling in the wind.
        /// </summary>
        public static Transform Banner(Transform parent, Vector3 top, Vector3 facing, float width, float height, string name, float wind = 1f)
        {
            var go = new GameObject("Banner " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = top;
            go.transform.rotation = Quaternion.LookRotation(Hero.Flat(facing).sqrMagnitude > 1e-4f ? Hero.Flat(facing).normalized : Vector3.forward);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BannerMat(name);
            mr.shadowCastingMode = ShadowCastingMode.On;
            var f = go.AddComponent<WindFlag>();
            f.Init(width, height, wind);
            if (wind >= 0.6f) Sfx.Loop("loop_flag", go.transform, new Vector3(0, -height * 0.5f, 0), 0.12f, 1f, 7f);
            return go.transform;
        }

        /// <summary>A pole with a crossbar and a banner on it, standing on the ground at `foot`.</summary>
        public static Transform BannerPole(Transform parent, Vector3 foot, Vector3 facing, string name, float height = 3.4f, float wind = 1f)
        {
            var t = new GameObject("BannerPole").transform;
            t.SetParent(parent, false); t.position = foot;
            t.rotation = Quaternion.LookRotation(Hero.Flat(facing).normalized);
            var wood = Art.Tex("dark_wooden_planks", new Color(0.62f, 0.5f, 0.4f), 0.35f);
            var iron = Art.Iron();
            CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, height / 2, -0.06f), new Vector3(0.09f, height / 2, 0.09f), wood);
            var bar = CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, height - 0.2f, 0.02f), new Vector3(0.05f, 0.62f, 0.05f), wood);
            bar.localRotation = Quaternion.Euler(0, 0, 90);
            foreach (var x in new[] { -0.62f, 0.62f })
                CastleView.Prim(PrimitiveType.Sphere, t, new Vector3(x, height - 0.2f, 0.02f), Vector3.one * 0.08f, iron);
            CastleView.Prim(PrimitiveType.Sphere, t, new Vector3(0, height + 0.04f, -0.06f), Vector3.one * 0.12f, iron);   // finial
            // a stone footing so the pole stands in something
            var foot2 = CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.08f, -0.06f), new Vector3(0.34f, 0.08f, 0.34f), Art.Tex("old_stone_wall", new Color(0.7f, 0.68f, 0.65f), 0.4f));
            Object.Destroy(foot2.GetComponent<Collider>());
            Banner(t, t.position + t.rotation * new Vector3(0, height - 0.22f, 0.05f), t.forward, 1.05f, 2.1f, name, wind);
            var col = t.gameObject.AddComponent<CapsuleCollider>(); col.center = new Vector3(0, height / 2, -0.06f); col.radius = 0.12f; col.height = height;
            return t;
        }

        // ------------------------------------------------------------------ portal

        /// <summary>
        /// A living portal filling an opening of w x h (centre `lp` in parent space, facing the parent's forward):
        /// a swirling vortex shader that bends what is behind it (Shaders/Portal.shader), sparks drawn into it,
        /// and a pulsing light. Falls back to turning glow cards where the shader can't run.
        /// </summary>
        public static Transform Portal(Transform parent, Vector3 lp, float w, float h, Color col)
        {
            var t = new GameObject("Portal").transform;
            t.SetParent(parent, false); t.localPosition = lp; t.localRotation = Quaternion.identity;
            var src = Art.Mat("Base_Portal");
            if (src && src.shader && src.shader.isSupported && src.shader.name == "AshenCrown/Portal")
            {
                var m = new Material(src);
                m.SetColor("_Color", col);
                m.SetColor("_Deep", new Color(col.r * 0.12f, col.g * 0.08f, col.b * 0.1f));
                var q = CastleView.Prim(PrimitiveType.Quad, t, Vector3.zero, new Vector3(w, h, 1f), m);
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                var vm = Art.Additive(new Color(col.r, col.g, col.b, 0.3f)); vm.mainTexture = Fx.Soft;
                CastleView.Prim(PrimitiveType.Quad, t, Vector3.zero, new Vector3(w, h, 1f), vm);
                CastleView.Prim(PrimitiveType.Quad, t, Vector3.zero, new Vector3(w, h, 1f), vm).localRotation = Quaternion.Euler(0, 180, 0);
            }
            // sparks spiralling into the opening
            var ps = Fx.Embers(t, Vector3.zero, Mathf.Min(w, h) * 0.45f, col);
            if (ps)
            {
                var vel = ps.velocityOverLifetime; vel.enabled = true;
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(1.6f);
                vel.radial = new ParticleSystem.MinMaxCurve(-0.6f);
                vel.space = ParticleSystemSimulationSpace.Local;
            }
            var l = new GameObject("PortalLight").AddComponent<Light>();
            l.transform.SetParent(t, false); l.transform.localPosition = new Vector3(0, 0, -0.8f);
            l.type = LightType.Point; l.color = col; l.range = 10f; l.intensity = 1.8f; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
            Sfx.Loop("loop_portal", t, Vector3.zero, 0.35f, 2f, 14f);
            return t;
        }

        // ------------------------------------------------------------------ chains

        static Mesh linkMesh;
        static Mesh LinkMesh()
        {
            if (linkMesh) return linkMesh;
            // an oval ring: tube of 6 sides round a stretched loop of 12 steps
            const int U = 12, V = 6;
            float R = 0.03f, r = 0.0085f, stretch = 1.55f;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= U; i++)
            {
                float a = i / (float)U * Mathf.PI * 2;
                var c = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R * stretch, 0);
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * stretch, 0).normalized;
                for (int j = 0; j <= V; j++)
                {
                    float b = j / (float)V * Mathf.PI * 2;
                    var n = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(c + n * r); norms.Add(n); uvs.Add(new Vector2(i / (float)U, j / (float)V));
                }
            }
            for (int i = 0; i < U; i++)
                for (int j = 0; j < V; j++)
                {
                    int k = i * (V + 1) + j, k2 = k + V + 1;
                    tris.AddRange(new[] { k, k2, k + 1, k + 1, k2, k2 + 1 });
                }
            linkMesh = new Mesh { name = "ChainLink" };
            linkMesh.SetVertices(verts); linkMesh.SetNormals(norms); linkMesh.SetUVs(0, uvs); linkMesh.SetTriangles(tris, 0);
            return linkMesh;
        }

        /// <summary>A chain of real links hanging `len` metres down from `top` (parent space), optionally ending in a hook.</summary>
        public static Transform Chain(Transform parent, Vector3 top, float len, bool hook = true, float scale = 1f)
        {
            var t = new GameObject("Chain").transform;
            t.SetParent(parent, false); t.position = top;
            float step = 0.068f * scale;
            int n = Mathf.Max(2, Mathf.RoundToInt(len / step));
            var ci = new List<CombineInstance>();
            var link = LinkMesh();
            for (int i = 0; i < n; i++)
                ci.Add(new CombineInstance { mesh = link, transform = Matrix4x4.TRS(new Vector3(0, -i * step - step * 0.5f, 0), Quaternion.Euler(0, i % 2 == 0 ? 0 : 90, 0), Vector3.one * scale) });
            if (hook)
            {
                // a heavier, open hook: three bent links
                for (int k = 0; k < 3; k++)
                    ci.Add(new CombineInstance { mesh = link, transform = Matrix4x4.TRS(new Vector3(0.025f * k * scale, -n * step - (0.03f + k * 0.04f) * scale, 0), Quaternion.Euler(0, 0, -35f * k), Vector3.one * scale * 1.5f) });
            }
            var mesh = new Mesh { name = "Chain" };
            mesh.CombineMeshes(ci.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject("Links");
            go.transform.SetParent(t, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Art.Iron(0.3f);
            return t;
        }

        // ------------------------------------------------------------------ spikes

        static Mesh spikeMesh;
        /// <summary>One iron spike: a square-sectioned shaft forged to a needle point, with a collar at the foot.</summary>
        static Mesh SpikeMesh()
        {
            if (spikeMesh) return spikeMesh;
            const int S = 6;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            // rings: (height, radius)
            var rings = new[] { (0f, 0.07f), (0.06f, 0.07f), (0.08f, 0.05f), (0.3f, 0.042f), (0.52f, 0.02f), (0.62f, 0.004f) };
            for (int k = 0; k < rings.Length; k++)
                for (int i = 0; i <= S; i++)
                {
                    float a = i / (float)S * Mathf.PI * 2 + 0.3f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rings[k].Item2, rings[k].Item1, Mathf.Sin(a) * rings[k].Item2));
                    uvs.Add(new Vector2(i / (float)S, rings[k].Item1 * 2));
                }
            for (int k = 0; k < rings.Length - 1; k++)
                for (int i = 0; i < S; i++)
                {
                    int a = k * (S + 1) + i, b = a + S + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            int tip = verts.Count; verts.Add(new Vector3(0, 0.64f, 0)); uvs.Add(new Vector2(0.5f, 1.3f));
            int last = (rings.Length - 1) * (S + 1);
            for (int i = 0; i < S; i++) tris.AddRange(new[] { last + i, tip, last + i + 1 });
            spikeMesh = new Mesh { name = "Spike" };
            spikeMesh.SetVertices(verts); spikeMesh.SetUVs(0, uvs); spikeMesh.SetTriangles(tris, 0);
            spikeMesh.RecalculateNormals(); spikeMesh.RecalculateBounds();
            return spikeMesh;
        }

        /// <summary>A bed of sharp iron spikes (3x3, uneven, slightly leaning, rust and blood at the points).</summary>
        public static Transform SpikeBed(Transform parent, Vector3 pos, float spacing = 0.55f, int seed = 0)
        {
            var t = new GameObject("SpikeBed").transform;
            t.SetParent(parent, false); t.position = pos;
            var rng = new System.Random(seed);
            var ci = new List<CombineInstance>();
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3((i % 3 - 1) * spacing, 0, (i / 3 - 1) * spacing) + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.08f;
                var rot = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 10f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 10f);
                float s = 1.05f + (float)rng.NextDouble() * 0.35f;
                ci.Add(new CombineInstance { mesh = SpikeMesh(), transform = Matrix4x4.TRS(p, rot, new Vector3(1f, s, 1f)) });
            }
            var mesh = new Mesh { name = "Spikes" };
            mesh.CombineMeshes(ci.ToArray(), true, true);
            mesh.RecalculateBounds();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Art.Tex("rusty_metal_02", new Color(0.5f, 0.42f, 0.38f), 0.5f, -1f, -1f);
            return t;
        }

        /// <summary>The iron plate the spikes come out of: riveted rusty iron with nine dark slots.</summary>
        public static void SpikePlate(Transform parent, Vector3 pos, float size = 2.1f)
        {
            var plate = CastleView.Prim(PrimitiveType.Cube, parent, Vector3.zero, new Vector3(size, 0.05f, size), Art.Tex("rusty_metal_grid", new Color(0.55f, 0.5f, 0.46f), 1f));
            plate.position = pos + Vector3.up * 0.025f;
            var c = plate.GetComponent<Collider>(); if (c) Object.Destroy(c);
            var hole = Art.Color(new Color(0.01f, 0.008f, 0.006f), 0f);
            for (int i = 0; i < 9; i++)
            {
                var h = CastleView.Prim(PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(0.17f, 0.004f, 0.17f), hole);
                h.position = pos + new Vector3((i % 3 - 1) * 0.55f, 0.052f, (i / 3 - 1) * 0.55f);
                var hc = h.GetComponent<Collider>(); if (hc) Object.Destroy(hc);
            }
            var rivet = Art.Iron();
            for (int i = 0; i < 4; i++)
            {
                var r = CastleView.Prim(PrimitiveType.Sphere, parent, Vector3.zero, new Vector3(0.07f, 0.03f, 0.07f), rivet);
                r.position = pos + new Vector3((i % 2 == 0 ? -1 : 1) * (size / 2 - 0.12f), 0.055f, (i < 2 ? -1 : 1) * (size / 2 - 0.12f));
                var rc = r.GetComponent<Collider>(); if (rc) Object.Destroy(rc);
            }
        }

        // ------------------------------------------------------------------ candles

        static Mesh candleMesh;
        /// <summary>A pillar candle 1 m tall (scaled per candle): melted, uneven rim, a wick, wax runs down its side.</summary>
        static Mesh CandleMesh()
        {
            if (candleMesh) return candleMesh;
            const int S = 10;
            var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
            float R = 0.5f;   // radius relative to the 1 m height (scaled to a thin candle by the caller)
            var rng = new System.Random(5);
            float[] rim = new float[S + 1];
            for (int i = 0; i <= S; i++) rim[i] = i == S ? rim[0] : 1f - (float)rng.NextDouble() * 0.06f;
            // side: bottom ring, a ring a little lower than the rim, the rim (uneven)
            for (int k = 0; k < 3; k++)
                for (int i = 0; i <= S; i++)
                {
                    float a = i / (float)S * Mathf.PI * 2;
                    float y = k == 0 ? 0f : k == 1 ? 0.9f : rim[i];
                    float rr = R * (k == 2 ? 0.97f : 1f) * (1f + (k == 1 && i % 3 == 0 ? 0.08f : 0f));   // drips bulge out
                    verts.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr)); uvs.Add(new Vector2(i / (float)S, y));
                }
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < S; i++)
                {
                    int a = k * (S + 1) + i, b = a + S + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            // the melted top: a shallow cup
            int centre = verts.Count; verts.Add(new Vector3(0, 0.93f, 0)); uvs.Add(new Vector2(0.5f, 1));
            int rimStart = 2 * (S + 1);
            for (int i = 0; i < S; i++) tris.AddRange(new[] { rimStart + i, centre, rimStart + i + 1 });
            candleMesh = new Mesh { name = "Candle" };
            candleMesh.SetVertices(verts); candleMesh.SetUVs(0, uvs); candleMesh.SetTriangles(tris, 0);
            candleMesh.RecalculateNormals(); candleMesh.RecalculateBounds();
            return candleMesh;
        }

        static Material waxMat, wickMat, poolMat;
        public static Material Wax()
        {
            if (waxMat) return waxMat;
            waxMat = new Material(Art.Mat("Base_StdEmit"));
            waxMat.SetColor("_Color", new Color(0.86f, 0.8f, 0.66f));
            waxMat.SetColor("_EmissionColor", new Color(0.05f, 0.03f, 0.012f));   // a hint of light through the wax
            waxMat.SetFloat("_Glossiness", 0.45f);
            return waxMat;
        }

        /// <summary>One lit candle standing at `foot` (world), `h` tall, with its pool of melted wax.</summary>
        public static Transform Candle(Transform parent, Vector3 foot, float h, bool lit = true, bool pool = true, float radius = 0.035f)
        {
            var t = new GameObject("Candle").transform;
            t.SetParent(parent, false); t.position = foot;
            var body = new GameObject("Wax");
            body.transform.SetParent(t, false);
            body.transform.localScale = new Vector3(radius * 2f, h, radius * 2f);
            body.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            body.AddComponent<MeshFilter>().sharedMesh = CandleMesh();
            var mr = body.AddComponent<MeshRenderer>(); mr.sharedMaterial = Wax();
            if (pool)
            {
                poolMat ??= Art.Color(new Color(0.8f, 0.74f, 0.6f), 0.5f);
                var puddle = CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.004f, 0), new Vector3(radius * 4.5f, 0.004f, radius * 4.2f), poolMat);
                Object.Destroy(puddle.GetComponent<Collider>());
            }
            wickMat ??= Art.Color(new Color(0.05f, 0.04f, 0.03f), 0.1f);
            var wick = CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, h * 0.93f + 0.012f, 0), new Vector3(0.004f, 0.012f, 0.004f), wickMat);
            Object.Destroy(wick.GetComponent<Collider>());
            if (lit) Fx.Flame(t, new Vector3(0, h * 0.93f + 0.035f, 0), 0.12f);
            return t;
        }

        /// <summary>A few candles of different heights grouped on the floor, each standing in its own wax.</summary>
        public static void CandleCluster(Transform parent, Vector3 p, int n, float ring, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + (float)rng.NextDouble(), rr = ring * Mathf.Sqrt((i + 0.5f) / n);
                float h = 0.12f + (float)rng.NextDouble() * 0.3f;
                Candle(parent, p + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr), h, true, true, 0.028f + (float)rng.NextDouble() * 0.02f);
            }

        }

        /// <summary>
        /// An iron wall sconce at `pos` on a wall facing `outward`: a back plate, an arm, a drip tray with `n` candles,
        /// and soot on the wall above it.
        /// </summary>
        public static Transform Sconce(Transform parent, Vector3 pos, Vector3 outward, int n = 1, bool soot = true)
        {
            var t = new GameObject("Sconce").transform;
            t.SetParent(parent, false); t.position = pos;
            t.rotation = Quaternion.LookRotation(Hero.Flat(outward).normalized);
            var iron = Art.Iron(0.5f);
            void P(PrimitiveType ty, Vector3 lp, Vector3 sc, Quaternion r)
            {
                var x = CastleView.Prim(ty, t, lp, sc, iron); x.localRotation = r;
                var c = x.GetComponent<Collider>(); if (c) Object.Destroy(c);
            }
            P(PrimitiveType.Cube, new Vector3(0, 0.05f, 0.012f), new Vector3(0.12f, 0.26f, 0.025f), Quaternion.identity);       // back plate
            P(PrimitiveType.Cylinder, new Vector3(0, -0.02f, 0.12f), new Vector3(0.022f, 0.11f, 0.022f), Quaternion.Euler(70, 0, 0));   // arm
            float span = n > 1 ? 0.22f : 0f;
            P(PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0.22f), new Vector3(0.12f + span, 0.012f, 0.12f), Quaternion.identity);   // drip tray
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0 : Mathf.Lerp(-span * 0.45f, span * 0.45f, i / (float)(n - 1));
                Candle(t, t.TransformPoint(new Vector3(x, 0.042f, 0.22f)), 0.16f + 0.08f * ((i * 7) % 3) / 2f, true, false, 0.026f);
            }
            if (soot) Soot(parent, pos + Vector3.up * 0.45f, outward, 0.5f, 1.1f);
            return t;
        }

        /// <summary>A smoke stain on a wall: `bottom` is where the flame is, facing `outward`.</summary>
        public static void Soot(Transform parent, Vector3 bottom, Vector3 outward, float w, float h)
        {
            var tex = Tex("soot"); if (!tex) return;
            var m = sootMat ??= MakeAlpha(tex, new Color(0f, 0f, 0f, 0.75f));
            var q = CastleView.Prim(PrimitiveType.Quad, parent, Vector3.zero, new Vector3(w, h, 1f), m);
            q.name = "Soot";
            var f = Hero.Flat(outward).normalized;
            q.position = bottom + Vector3.up * (h * 0.5f) + f * 0.02f;
            q.rotation = Quaternion.LookRotation(-f);
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        static Material sootMat, webMat;
        static readonly Dictionary<Color, Material> stainMats = new Dictionary<Color, Material>();

        /// <summary>A stain rising from the foot of a wall (damp, soot): `foot` on the wall at floor level, facing `outward`.</summary>
        public static void Stain(Transform parent, Vector3 foot, Vector3 outward, float w, float h, Color tint)
        {
            var tex = Tex("soot"); if (!tex) return;
            if (!stainMats.TryGetValue(tint, out var m)) stainMats[tint] = m = MakeAlpha(tex, tint);
            var q = CastleView.Prim(PrimitiveType.Quad, parent, Vector3.zero, new Vector3(w, h, 1f), m);
            q.name = "Stain";
            var f = Hero.Flat(outward).normalized;
            q.position = foot + Vector3.up * (h * 0.5f) + f * 0.015f;
            q.rotation = Quaternion.LookRotation(-f);   // the texture is dense at its foot: at the floor
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Material MakeAlpha(Texture2D tex, Color tint)
        {
            var m = Art.Alpha(tint);
            m.mainTexture = tex;
            return m;
        }

        /// <summary>A cobweb across a room's upper corner. `corner` is the corner point, `a` and `b` the two walls' directions out of it.</summary>
        public static void Cobweb(Transform parent, Vector3 corner, Vector3 a, Vector3 b, float size)
        {
            var tex = Tex("cobweb"); if (!tex) return;
            var m = webMat ??= MakeAlpha(tex, new Color(0.55f, 0.55f, 0.52f, 0.55f));
            a = a.normalized; b = b.normalized;
            // the web spans from wall a to wall b, hanging slightly down from the ceiling
            var go = new GameObject("Cobweb");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mesh = new Mesh();
            var p0 = corner; var p1 = corner + a * size; var p2 = corner + b * size + Vector3.down * size * 0.15f; var p3 = corner + Vector3.down * size;
            mesh.SetVertices(new List<Vector3> { p0, p1, p3, p2 });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 2, 1, 3, 2, 1, 0, 3, 1, 2 }, 0);
            mesh.RecalculateNormals();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static readonly Dictionary<string, Material> decalMats = new Dictionary<string, Material>();
        /// <summary>A texture laid flat on the ground (cracks, stains), lit like the floor (Shaders/Decal.shader).</summary>
        public static void GroundDecal(Transform parent, Vector3 pos, float size, float yaw, string tex, Color tint)
        {
            var tx = Tex(tex); if (!tx) return;
            if (!decalMats.TryGetValue(tex, out var m))
            {
                var src = Art.Mat("Base_Decal");
                if (!src || !src.shader || !src.shader.isSupported) return;
                m = new Material(src); m.mainTexture = tx; m.SetFloat("_Smooth", 0.25f);
                decalMats[tex] = m;
            }
            var mat = m;
            if (tint != Color.white) { mat = new Material(m); mat.color = tint; }
            var q = CastleView.Prim(PrimitiveType.Quad, parent, Vector3.zero, new Vector3(size, size, 1f), mat);
            q.position = pos; q.rotation = Quaternion.Euler(90, yaw, 0);
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ lantern on a post

        /// <summary>A post with an arm and a hanging wooden lantern that glows, at `p` on the ground.</summary>
        public static Transform LanternPost(Transform parent, Vector3 p, float yaw, Color col, float height = 2.4f)
        {
            var t = new GameObject("LanternPost").transform; t.SetParent(parent, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            var wood = Art.Tex("dark_wooden_planks", new Color(0.6f, 0.48f, 0.38f), 0.35f);
            CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, height / 2, 0), new Vector3(0.11f, height / 2, 0.11f), wood);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0.3f, height - 0.1f, 0), new Vector3(0.7f, 0.08f, 0.08f), wood);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0.14f, height - 0.28f, 0), new Vector3(0.05f, 0.4f, 0.05f), wood).localRotation = Quaternion.Euler(0, 0, -45);
            Chain(t, t.TransformPoint(new Vector3(0.58f, height - 0.14f, 0)), 0.16f, false, 0.6f);
            bool has = Art.HasModel("wooden_lantern_01");
            var lan = Art.Prop(has ? "wooden_lantern_01" : "Lantern_01", 0.42f, t, t.TransformPoint(new Vector3(0.58f, height - 0.76f, 0)), yaw);
            var l = new GameObject("LanternLight").AddComponent<Light>();
            l.transform.SetParent(t, false); l.transform.position = t.TransformPoint(new Vector3(0.58f, height - 0.55f, 0));
            l.type = LightType.Point; l.color = col; l.range = 9f; l.intensity = 1.4f; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
            var cc = t.gameObject.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0, height / 2, 0); cc.radius = 0.14f; cc.height = height;
            return t;
        }
    }

    /// <summary>
    /// Cloth hanging from its top edge, rippling in the wind: a grid mesh pinned at the top, waves travelling down
    /// and across it that grow toward the free foot, with gusts. Only animated while seen and near.
    /// </summary>
    public class WindFlag : MonoBehaviour
    {
        const int NX = 9, NY = 17;
        Mesh mesh; Vector3[] rest, cur; float w, h, wind, seed; Renderer rend;

        public void Init(float width, float height, float strength)
        {
            w = width; h = height; wind = strength; seed = Random.value * 20f;
            rest = new Vector3[NX * NY]; cur = new Vector3[rest.Length];
            var uv = new Vector2[rest.Length]; var tris = new List<int>();
            // one sheet: the cloth shader draws both faces (Cull Off, normal flipped on the back)
            for (int y = 0; y < NY; y++)
                for (int x = 0; x < NX; x++)
                {
                    int i = y * NX + x;
                    float u = x / (float)(NX - 1), v = y / (float)(NY - 1);
                    rest[i] = new Vector3((u - 0.5f) * w, -v * h, 0f);
                    uv[i] = new Vector2(u, 1f - v);
                }
            for (int y = 0; y < NY - 1; y++)
                for (int x = 0; x < NX - 1; x++)
                {
                    int a = y * NX + x, b = a + 1, c = a + NX, d = c + 1;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            mesh = new Mesh { name = "Flag" };
            mesh.MarkDynamic();
            mesh.vertices = rest; mesh.uv = uv; mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents();
            mesh.bounds = new Bounds(new Vector3(0, -h / 2, 0), new Vector3(w + 1f, h + 0.5f, 2f));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            rend = GetComponent<Renderer>();
            Shape(0f);
        }

        void Update()
        {
            if (mesh == null) return;
            var cam = Camera.main;
            if (rend && !rend.isVisible) return;
            if (cam && (cam.transform.position - transform.position).sqrMagnitude > 45f * 45f) return;
            Shape(Time.time);
        }

        void Shape(float t)
        {
            float gust = 0.65f + 0.35f * Mathf.PerlinNoise(seed, t * 0.25f) * 1.6f;
            float amp = 0.11f * wind * gust;
            for (int i = 0; i < rest.Length; i++)
            {
                var p = rest[i];
                float down = -p.y / h;                                  // 0 at the pinned top, 1 at the foot
                float k = down * down * 0.85f + down * 0.15f;
                float wave = Mathf.Sin(p.x * 3.1f - t * 3.4f + p.y * 2.3f + seed) + 0.5f * Mathf.Sin(-p.y * 4.7f - t * 5.3f + seed * 1.7f);
                float z = wave * amp * k + 0.18f * wind * gust * k;     // ripples, and blown out a little
                float x = Mathf.Sin(t * 1.3f + seed + down * 1.5f) * 0.05f * wind * k;   // the foot swings
                cur[i] = new Vector3(p.x + x, p.y + Mathf.Abs(z) * 0.15f, p.z + z);
            }
            mesh.vertices = cur;
            mesh.RecalculateNormals();
        }
    }
}
