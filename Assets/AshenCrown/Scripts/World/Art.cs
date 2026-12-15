using System.Collections.Generic;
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
        public static GameObject Prop(string name, float size, Transform parent, Vector3 pos, float yaw = 0, bool byHeight = true)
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
            ApplyMats(go, name);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            // normalise size: measure bounds at identity
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            var b = Bounds(go);
            float dim = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            float s = dim > 1e-4f ? size / dim : 1f;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            go.transform.SetParent(holder.transform, false);
            go.transform.localScale = Vector3.one * s;
            go.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return holder;
        }

        /// <summary>Like Prop but keeps the model's pivot (weapons in hands), scaled by largest dimension.</summary>
        public static GameObject Held(string name, float length, Transform parent)
        {
            var h = Prop(name, length, parent, Vector3.zero, 0, false);
            h.transform.localPosition = Vector3.zero;
            h.transform.localRotation = Quaternion.identity;
            return h;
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
                    dst[i] = m;
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        // ---------------- Character ----------------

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
                foreach (var c in Resources.LoadAll<AnimationClip>("Art/UAL/UAL1_Standard"))
                {
                    string n = c.name;
                    int bar = n.LastIndexOf('|');
                    if (bar >= 0) n = n.Substring(bar + 1);
                    if (!n.StartsWith("__preview")) clips[n] = c;
                }
                Debug.Log("[Art] clips: " + string.Join(",", clips.Keys));
            }
            clips.TryGetValue(name, out var clip);
            return clip;
        }
    }
}
