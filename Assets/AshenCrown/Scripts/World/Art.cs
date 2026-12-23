using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Loads materials (made by ArtSetup), prop models and the animated character from Resources.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> tinted = new Dictionary<string, Material>();
        static Dictionary<string, AnimationClip> clips;
        static GameObject character;

        public static Material Mat(string name)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = Resources.Load<Material>("Mats/" + name);
            if (m == null)
            {
                Debug.LogWarning("[Art] missing material " + name);
                m = new Material(Shader.Find("Standard")) { name = name };
            }
            mats[name] = m;
            return m;
        }

        /// <summary>Plain coloured Standard material (shared per colour).</summary>
        public static Material Color(Color c, float smooth = 0.25f, float metal = 0f)
        {
            string key = $"c{c}{smooth}{metal}";
            if (tinted.TryGetValue(key, out var m)) return m;
            m = new Material(Mat(metal > 0.3f ? "Base_Metal" : "Base_Std"));
            m.SetColor("_Color", c); m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", metal);
            tinted[key] = m;
            return m;
        }

        public static Material Glow(Color c, float intensity)
        {
            string key = $"g{c}{intensity}";
            if (tinted.TryGetValue(key, out var m)) return m;
            m = new Material(Mat("Base_StdEmit"));
            m.SetColor("_Color", UnityEngine.Color.black);
            m.SetColor("_EmissionColor", c * intensity);
            tinted[key] = m;
            return m;
        }

        /// <summary>Molten rock: the cracked ground texture glowing through its own cracks, slowly flowing.</summary>
        public static Material Lava(float tiles)
        {
            var m = new Material(Mat("Base_StdEmit"));
            var ground = Mat("T_cracked_red_ground");
            if (ground && ground.mainTexture)
            {
                m.mainTexture = ground.mainTexture;
                m.SetTexture("_EmissionMap", ground.mainTexture);
            }
            m.mainTextureScale = Vector2.one * tiles;
            m.color = new Color(0.12f, 0.05f, 0.03f);
            m.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.04f) * 3.2f);
            m.SetFloat("_Glossiness", 0.5f);
            return m;
        }

        static Material flameMat, glassMat;
        static Material FlameMat(Material src)
        {
            if (flameMat) return flameMat;
            flameMat = Additive(new Color(1f, 0.62f, 0.3f, 0.9f));
            if (src && src.mainTexture) flameMat.mainTexture = src.mainTexture;
            return flameMat;
        }
        static Material LanternGlass()
        {
            if (glassMat) return glassMat;
            glassMat = new Material(Mat("Base_StdEmit"));
            glassMat.SetColor("_Color", new Color(0.25f, 0.2f, 0.14f));
            glassMat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.3f) * 1.6f);
            glassMat.SetFloat("_Glossiness", 0.9f);
            return glassMat;
        }

        /// <summary>A tiling surface texture (T_name) tinted and tiled: textured metal, wax, cloth instead of flat colour.</summary>
        public static Material Tex(string tex, Color tint, float tiles = 1f, float smooth = -1f, float metal = -1f)
        {
            string key = $"t{tex}{tint}{tiles}{smooth}{metal}";
            if (tinted.TryGetValue(key, out var m)) return m;
            m = new Material(Mat("T_" + tex));
            m.color = tint;
            m.mainTextureScale = Vector2.one * tiles;
            if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", Vector2.one * tiles);
            if (smooth >= 0f) m.SetFloat("_Glossiness", smooth);
            if (metal >= 0f) m.SetFloat("_Metallic", metal);
            tinted[key] = m;
            return m;
        }

        /// <summary>Rusted iron (chains, spikes, sconces, grates).</summary>
        public static Material Iron(float tiles = 1f) => Tex("rusty_metal_02", new Color(0.42f, 0.36f, 0.32f), tiles);

        public static Material Additive(Color c)
        {
            var m = new Material(Mat("Base_Add"));
            m.SetColor("_TintColor", c);
            return m;
        }

        public static Material Alpha(Color c)
        {
            var m = new Material(Mat("Base_Alpha"));
            m.SetColor("_TintColor", c);
            return m;
        }

        /// <summary>Instantiates a Poly Haven prop scaled so its largest (or given) dimension matches.</summary>
        /// <summary>
        /// True size of each FBX prop (width, depth, height with Z up, measured in Blender by Tools/Assets: see notes).
        /// Some Poly Haven FBX come in lying on a side (the fire pit stood on edge like a wheel, the table on its side):
        /// the axis that matches the true height is turned up.
        /// </summary>
        static readonly Dictionary<string, Vector3> TrueDims = new Dictionary<string, Vector3>
        {
            ["Chandelier_01"] = new Vector3(0.746f, 0.816f, 0.798f),
            ["Lantern_01"] = new Vector3(0.122f, 0.097f, 0.294f),
            ["book_encyclopedia_set_01"] = new Vector3(0.551f, 0.163f, 0.237f),
            ["folding_wooden_stool"] = new Vector3(0.528f, 0.547f, 0.442f),
            ["gothic_statue"] = new Vector3(1.477f, 1.564f, 1.74f),
            ["kite_shield"] = new Vector3(0.543f, 0.135f, 1.394f),
            ["large_castle_door"] = new Vector3(2.012f, 0.339f, 2.965f),
            ["large_iron_gate"] = new Vector3(2.95f, 0.097f, 2.929f),
            ["ornate_medieval_dagger"] = new Vector3(0.12f, 0.025f, 0.349f),
            ["ornate_medieval_mace"] = new Vector3(0.095f, 0.102f, 0.63f),
            ["ornate_war_hammer"] = new Vector3(0.144f, 0.035f, 0.711f),
            ["stone_fire_pit"] = new Vector3(1.448f, 1.433f, 0.388f),
            ["treasure_chest"] = new Vector3(0.959f, 0.523f, 0.619f),
            ["wicker_basket_01"] = new Vector3(0.383f, 0.295f, 0.117f),
            ["wine_barrel_01"] = new Vector3(0.742f, 0.756f, 0.871f),
            ["wooden_axe"] = new Vector3(0.047f, 0.214f, 0.63f),
            ["wooden_axe_02"] = new Vector3(0.051f, 0.226f, 0.704f),
            ["wooden_bookshelf_worn"] = new Vector3(1.374f, 0.581f, 2.063f),
            ["wooden_bucket_01"] = new Vector3(0.367f, 0.342f, 0.55f),
            ["wooden_candlestick"] = new Vector3(0.097f, 0.099f, 0.22f),
            ["wooden_crate_01"] = new Vector3(0.825f, 0.409f, 0.35f),
            ["wooden_crate_02"] = new Vector3(1.166f, 0.529f, 0.464f),
            ["wooden_lantern_01"] = new Vector3(0.221f, 0.235f, 0.53f),
            ["wooden_stool_01"] = new Vector3(0.425f, 0.442f, 0.437f),
            ["wooden_table_02"] = new Vector3(1.134f, 0.706f, 0.8f),
            ["antique_ceramic_vase_01"] = new Vector3(0.255f, 0.255f, 0.44f),
            ["ceramic_vase_02"] = new Vector3(0.218f, 0.218f, 0.309f),
            ["ceramic_vase_03"] = new Vector3(0.112f, 0.112f, 0.414f),
            ["planter_pot_clay"] = new Vector3(0.266f, 0.263f, 0.222f)
        };

        /// <summary>Plant and rock sets: each object in the file is its own variant (see Tools/Assets/optimize_models.py).</summary>
        public static bool IsVariantSet(string name) =>
            name.StartsWith("grass_") || name.StartsWith("fern_") || name.StartsWith("shrub_") || name.StartsWith("nettle") ||
            name.StartsWith("weed_") || name.StartsWith("moss_") || name.StartsWith("rock_moss_set") || name == "brass_candleholders" ||
            name.StartsWith("dry_branches");

        static string keepPart;
        /// <summary>Models stood up because their file had them on a side (tests log it).</summary>
        public static readonly HashSet<string> Turned = new HashSet<string>();
        /// <summary>One named object out of a model file (e.g. one holder out of brass_candleholders).</summary>
        public static GameObject PropPart(string name, string part, float size, Transform parent, Vector3 pos, float yaw = 0, bool byHeight = true)
        {
            keepPart = part;
            try { return Prop(name, size, parent, pos, yaw, byHeight, -1, out _); }
            finally { keepPart = null; }
        }

        public static int VariantCount(string name)
        {
            Prop(name, 1f, null, Vector3.zero, 0, true, -2, out int n, destroy: true);
            return n;
        }

        public static GameObject Prop(string name, float size, Transform parent, Vector3 pos, float yaw = 0, bool byHeight = true, int variant = -1)
            => Prop(name, size, parent, pos, yaw, byHeight, variant, out _);

        /// <summary>Is this model in the build?</summary>
        public static bool HasModel(string name)
        {
            if (!models.TryGetValue(name, out var src)) { var all = Resources.LoadAll<GameObject>("Art/Models/" + name); src = all.Length > 0 ? all[0] : null; models[name] = src; }
            return src != null;
        }

        static GameObject Prop(string name, float size, Transform parent, Vector3 pos, float yaw, bool byHeight, int variant, out int variants, bool destroy = false)
        {
            if (!models.TryGetValue(name, out var src))
            {
                var all = Resources.LoadAll<GameObject>("Art/Models/" + name);
                src = all.Length > 0 ? all[0] : null;
                models[name] = src;
                if (src == null) Debug.LogWarning("[Art] missing model " + name);
            }
            GameObject go;
            if (src == null) { go = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(go.GetComponent<Collider>()); }
            else go = Object.Instantiate(src);
            go.name = name;
            variants = 1;
            if (keepPart != null)
            {
                foreach (var part in go.GetComponentsInChildren<MeshRenderer>())
                    if (!part.gameObject.name.Contains(keepPart)) Object.DestroyImmediate(part.gameObject);
            }
            else if (IsVariantSet(name))
            {
                // keep one variant (variant = -1 random, -2 count only)
                var parts = go.GetComponentsInChildren<MeshRenderer>();
                variants = Mathf.Max(1, parts.Length);
                if (variant == -2 || destroy) { Object.DestroyImmediate(go); return null; }
                if (parts.Length > 1)
                {
                    int keep = variant >= 0 ? variant % parts.Length : Random.Range(0, parts.Length);
                    for (int i = 0; i < parts.Length; i++) if (i != keep) Object.DestroyImmediate(parts[i].gameObject);
                }
            }
            ApplyMats(go, name);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            // normalise size: measure bounds at identity
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            var b = Bounds(go);
            if (TrueDims.TryGetValue(name, out var td))
            {
                float tmax = Mathf.Max(td.x, td.y, td.z), umax = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (tmax > 1e-4f && umax > 1e-4f)
                {
                    float hr = td.z / tmax, rx = b.size.x / umax, ry = b.size.y / umax, rz = b.size.z / umax;
                    float ex = Mathf.Abs(rx - hr), ey = Mathf.Abs(ry - hr), ez = Mathf.Abs(rz - hr);
                    if (ey > Mathf.Min(ex, ez) + 0.04f)
                    {
                        // turn the axis that has the true height up
                        if (ez <= ex) go.transform.rotation = Quaternion.Euler(-90, 0, 0);
                        else go.transform.rotation = Quaternion.Euler(0, 0, 90);
                        b = Bounds(go);
                        Turned.Add(name);
                    }
                }
            }
            float dim = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            float s = dim > 1e-4f ? size / dim : 1f;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            go.transform.SetParent(holder.transform, false);
            var rot0 = go.transform.rotation;
            go.transform.localScale = Vector3.one * s;
            go.transform.localRotation = rot0;
            go.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return holder;
        }

        public enum Grip { Haft, Blade, Shield }

        /// <summary>
        /// A held weapon whose pivot is the grip: local +y runs up the shaft toward the head/blade and +z points
        /// where the head sticks out (axe edge). Works out the axes from the mesh, so the FBX orientation does not matter.
        /// Shield: +y = long axis toward the wide top, +z = face normal, pivot at the centre.
        /// </summary>
        public static Transform Weapon(string name, float length, Transform parent, Grip grip)
        {
            var pivot = new GameObject(name + " grip").transform;
            pivot.SetParent(parent, false);
            var all = Resources.LoadAll<GameObject>("Art/Models/" + name);
            if (all.Length == 0) { Debug.LogWarning("[Art] missing weapon " + name); return pivot; }
            var go = Object.Instantiate(all[0]);
            go.name = name;
            ApplyMats(go, name);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // a held blade comes out of its sheath: the dagger file carries its scabbard as a second mesh (the
            // Rogue held both, the blade and its case, in each hand)
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                string n = mr.gameObject.name.ToLowerInvariant();
                if (n.Contains("scabbard") || n.Contains("sheath")) Object.DestroyImmediate(mr.gameObject);
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;

            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (m == null || !m.isReadable) continue;
                var vs = m.vertices;
                int step = Mathf.Max(1, vs.Length / 4000);
                for (int i = 0; i < vs.Length; i += step) pts.Add(go.transform.InverseTransformPoint(mf.transform.TransformPoint(vs[i])));
            }
            if (pts.Count < 8)
            {
                Debug.LogWarning("[Art] weapon mesh not readable: " + name);
                var b0 = Bounds(go);
                pts.Add(b0.min); pts.Add(b0.max);
            }
            var bmin = pts[0]; var bmax = pts[0];
            foreach (var p in pts) { bmin = Vector3.Min(bmin, p); bmax = Vector3.Max(bmax, p); }
            var size = bmax - bmin; var center = (bmin + bmax) * 0.5f;
            int longAx = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int thinAx = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
            var A = Axis(longAx);
            float lo = bmin[longAx], hi = bmax[longAx], len = Mathf.Max(1e-4f, hi - lo);

            // width profile along the long axis
            const int Bins = 20;
            var width = new float[Bins];
            var off = new Vector3[Bins]; var cnt = new int[Bins];
            foreach (var p in pts)
            {
                int b = Mathf.Clamp((int)((p[longAx] - lo) / len * Bins), 0, Bins - 1);
                var radial = p - center; radial -= Vector3.Project(radial, A);
                width[b] = Mathf.Max(width[b], radial.magnitude);
                off[b] += radial; cnt[b]++;
            }
            float End(int from, int to) { float s = 0; for (int i = from; i < to; i++) s += width[i]; return s; }
            float lowEnd = End(0, 5), highEnd = End(Bins - 5, Bins);
            Vector3 up; Vector3 gripPt; Vector3 fwd = Vector3.zero;
            switch (grip)
            {
                case Grip.Blade:
                    {
                        int g = 0; for (int i = 1; i < Bins; i++) if (width[i] > width[g]) g = i;   // the guard
                        bool bladeHigh = (Bins - 1 - g) > g;
                        up = bladeHigh ? A : -A;
                        float guardT = lo + (g + 0.5f) / Bins * len;
                        float pommelT = bladeHigh ? lo : hi;
                        float gt = (guardT + pommelT) * 0.5f;
                        gripPt = center; gripPt[longAx] = gt;
                        break;
                    }
                case Grip.Shield:
                    up = highEnd >= lowEnd ? A : -A;
                    gripPt = center;
                    fwd = Axis(thinAx);
                    break;
                default:
                    {
                        bool headHigh = highEnd >= lowEnd;
                        up = headHigh ? A : -A;
                        float gt = headHigh ? lo + len * 0.12f : hi - len * 0.12f;
                        gripPt = center; gripPt[longAx] = gt;
                        // the head sticks out toward the edge (axe)
                        Vector3 sum = Vector3.zero; int n = 0;
                        for (int i = 0; i < 6; i++) { int b = headHigh ? Bins - 1 - i : i; sum += off[b]; n += cnt[b]; }
                        if (n > 0) fwd = sum / n;
                        break;
                    }
            }
            if (fwd.sqrMagnitude < 1e-6f) fwd = Axis((longAx + 1) % 3);
            fwd = Vector3.ProjectOnPlane(fwd, up).normalized;
            var basis = Quaternion.LookRotation(fwd, up);           // model-space frame we want as pivot identity
            var inv = Quaternion.Inverse(basis);
            float scale = length / len;
            go.transform.SetParent(pivot, false);
            go.transform.localRotation = inv;
            go.transform.localScale = Vector3.one * scale;
            go.transform.localPosition = -(inv * gripPt) * scale;
            Debug.Log($"[Art] weapon {name}: size {size}, long {longAx}, up {up}, fwd {fwd}, ends {lowEnd:0.00}/{highEnd:0.00}");
            return pivot;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static void ApplyMats(GameObject go, string model)
        {
            Material single = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    string n = src[i] != null ? src[i].name.Replace(" (Instance)", "") : model;
                    var m = Resources.Load<Material>("Mats/" + n);
                    if (m == null) { single ??= Resources.Load<Material>("Mats/" + model); m = single; }
                    if (m == null) m = src[i];
                    if (n.Contains("_flame")) m = FlameMat(m);             // candle flames: a soft glow, not an opaque card
                    else if (n.EndsWith("_glass")) m = LanternGlass();     // lantern panes: lit from inside
                    dst[i] = m;
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        // ---------------- Character ----------------

        static readonly Dictionary<string, GameObject> charAssets = new Dictionary<string, GameObject>();
        /// <summary>A body, outfit or hair model from Resources/Art/Characters (null if not in the build).</summary>
        public static GameObject CharacterAsset(string name)
        {
            if (!charAssets.TryGetValue(name, out var g))
            {
                var all = Resources.LoadAll<GameObject>("Art/Characters/" + name);
                g = all.Length > 0 ? all[0] : null;
                charAssets[name] = g;
                if (!g) Debug.LogWarning("[Art] missing character model " + name);
            }
            return g;
        }
        public static bool HasCharacter(string name) => CharacterAsset(name) != null;

        public static GameObject Character()
        {
            if (character == null)
            {
                var all = Resources.LoadAll<GameObject>("Art/UAL/UAL1_Standard");
                character = all.Length > 0 ? all[0] : null;
            }
            if (character == null) { Debug.LogError("[Art] UAL character missing"); return GameObject.CreatePrimitive(PrimitiveType.Capsule); }
            return Object.Instantiate(character);
        }

        public static AnimationClip Clip(string name)
        {
            if (clips == null)
            {
                clips = new Dictionary<string, AnimationClip>();
                foreach (var file in new[] { "Art/UAL/UAL1_Standard", "Art/UAL/UAL2" })
                    foreach (var c in Resources.LoadAll<AnimationClip>(file))
                    {
                        string n = c.name;
                        int bar = n.LastIndexOf('|');
                        if (bar >= 0) n = n.Substring(bar + 1);
                        if (!n.StartsWith("__preview") && !clips.ContainsKey(n)) clips[n] = c;
                    }
                Debug.Log("[Art] clips: " + string.Join(",", clips.Keys));
            }
            if (!clips.TryGetValue(name, out var clip) && name != null && name.StartsWith("MX_"))
            {
                // Mixamo clips load on first use (one clip per file, named after the file)
                clip = Resources.Load<AnimationClip>("Art/Mixamo/Anims/" + name);
                clips[name] = clip;
                if (!clip) Debug.LogWarning("[Art] missing Mixamo clip " + name);
            }
            return clip;
        }

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        /// <summary>HUD icon for an ability (by its name) or a menu icon ("_trophy", "_book"...). Null if none.</summary>
        public static Texture2D Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (icons.TryGetValue(name, out var t)) return t;
            string slug = name.Trim('_').ToLowerInvariant().Replace(' ', '_').Replace("'", "");
            t = Resources.Load<Texture2D>("Art/Icons/icon_" + slug);
            icons[name] = t;
            return t;
        }

        /// <summary>Every UAL clip name (loads the UAL files).</summary>
        public static string[] UalClipNames() { Clip("__none"); return clips.Keys.Where(k => !k.StartsWith("MX_")).ToArray(); }

        public static bool HasClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Clip(name) != null;
        }
    }
}
