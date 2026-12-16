using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Real bodies for the human characters (Quaternius Universal Base Characters + Modular Character Outfits,
    /// CC0): a base body with face, eyes and brows; an outfit and hair skinned onto the same skeleton. The code
    /// armour (Armor.cs) still adds plate, helms, robes and capes on top where a class needs them.
    /// </summary>
    public class Look
    {
        public bool female;
        public string outfit;          // Ranger / Peasant (null = body only)
        public string[] hide;          // outfit parts to leave off (e.g. the hood under a helm)
        public string hair;            // Hair_* (null = bald / covered)
        public bool beard;
        public int skin = -1;          // 0 light, 1 dark, -1 by seed
        public int shade = -1;         // outfit colour variant 0..2, -1 by seed
        public Color skinTint = Color.white, hairTint = new Color(-1, 0, 0), dyeTint = Color.white;
        public bool custom;

        /// <summary>A player's own look (Custom) laid over the class's look.</summary>
        public Look With(Custom c, bool helmed)
        {
            var l = (Look)MemberwiseClone();
            l.custom = true;
            l.female = c.body == 1;
            l.skin = Custom.SkinTex[c.skin % Custom.SkinTex.Length];
            l.skinTint = Custom.SkinTint[c.skin % Custom.SkinTint.Length];
            l.hair = helmed ? null : Custom.HairAssets[c.hair % Custom.HairAssets.Length];
            l.hairTint = Custom.HairTint[c.hairCol % Custom.HairTint.Length];
            l.beard = c.beard == 1 && !l.female;
            l.shade = Custom.DyeShade[c.dye % Custom.DyeShade.Length];
            l.dyeTint = Custom.DyeTint[c.dye % Custom.DyeTint.Length];
            return l;
        }

        public static readonly Dictionary<string, Look> ByMat = new Dictionary<string, Look>
        {
            ["C_Knight"] = new Look { outfit = "Ranger", hide = new[] { "Hood", "Pauldron" }, skin = 0, shade = 0 },
            ["C_Warden"] = new Look { outfit = "Ranger", hide = new[] { "Hood" }, beard = true, skin = 1, shade = 1 },
            ["C_Pyro"] = new Look { outfit = "Peasant", hair = "Hair_SimpleParted", skin = 0, shade = 2 },
            ["C_Rogue"] = new Look { female = true, outfit = "Ranger", hair = "Hair_Buns", skin = 1, shade = 2 },
            ["K_Soldier"] = new Look { outfit = "Peasant", hair = "Hair_Buzzed" },
            ["K_Bandit"] = new Look { outfit = "Ranger", beard = true },
            ["C_Cultist"] = new Look { outfit = "Peasant" },
            ["K_Hunt"] = new Look { outfit = "Ranger", hide = new[] { "Hood" }, hair = "Hair_Long", beard = true, skin = 0, shade = 1 },
            ["K_Captain"] = new Look { outfit = "Peasant", hair = "Hair_Buzzed", beard = true, skin = 0, shade = 0 },
        };

        public static Look For(string mat) => mat != null && ByMat.TryGetValue(mat, out var l) && Art.HasCharacter("Superhero_Male_FullBody") ? l : null;
    }

    public static class Bodies
    {
        static readonly Dictionary<string, Mesh> inflated = new Dictionary<string, Mesh>();

        /// <summary>Base body (face, eyes, brows) with skin, eye and brow materials.</summary>
        public static GameObject Body(Look l, int seed)
        {
            var src = Art.CharacterAsset(l.female ? "Superhero_Female_FullBody" : "Superhero_Male_FullBody");
            var go = Object.Instantiate(src);
            go.name = "Body";
            var rng = new System.Random(seed);
            int skin = l.skin >= 0 ? l.skin : rng.Next(2);
            string skinMat = $"CH_{(l.female ? "Female" : "Male")}_{(skin == 0 ? "Light" : "Dark")}";
            var skinM = Tinted(skinMat, l.skinTint);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                string n = r.name.ToLowerInvariant();
                var m = n.Contains("eyebrow") || n.Contains("brow") ? Art.Mat("CH_Brows") : n.Contains("eye") ? Art.Mat("CH_Eyes") : skinM;
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.updateWhenOffscreen = true;
            }
            return go;
        }

        /// <summary>Skin another model's meshes (outfit, hair) onto this body's bones, by bone name.</summary>
        static readonly Dictionary<string, Material> tinted = new Dictionary<string, Material>();
        /// <summary>A shared copy of a material with its colour multiplied (skin tones, hair colours, dyes).</summary>
        public static Material Tinted(string mat, Color tint)
        {
            var src = Art.Mat(mat);
            if (!src || (Mathf.Approximately(tint.r, 1) && Mathf.Approximately(tint.g, 1) && Mathf.Approximately(tint.b, 1))) return src;
            string key = mat + tint.ToString();
            if (tinted.TryGetValue(key, out var m) && m) return m;
            m = new Material(src) { name = mat + "_tint" };
            m.color = src.color * tint;
            tinted[key] = m;
            return m;
        }

        public static void Attach(Transform body, string asset, string mat, string[] hide, float inflate, Color? tint = null)
        {
            var src = Art.CharacterAsset(asset);
            if (!src) return;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>()) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            var inst = Object.Instantiate(src);
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                bool skip = false;
                if (hide != null) foreach (var h in hide) if (r.name.Contains(h)) skip = true;
                if (skip) continue;
                var nb = new Transform[r.bones.Length];
                bool ok = true;
                for (int i = 0; i < nb.Length; i++)
                {
                    if (r.bones[i] && bones.TryGetValue(r.bones[i].name, out var b)) nb[i] = b;
                    else { ok = false; break; }
                }
                if (!ok) continue;
                r.bones = nb;
                if (r.rootBone && bones.TryGetValue(r.rootBone.name, out var rb)) r.rootBone = rb;
                if (inflate > 0 && r.sharedMesh) r.sharedMesh = Inflated(r.sharedMesh, inflate);
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                var mm = tint.HasValue ? Tinted(mat, tint.Value) : Art.Mat(mat);
                for (int i = 0; i < mats.Length; i++) mats[i] = mm;
                r.sharedMaterials = mats;
                r.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.transform.SetParent(body, false);
                r.name = "outfit " + r.name;
            }
            Object.Destroy(inst);
        }

        static readonly Dictionary<string, Mesh> masked = new Dictionary<string, Mesh>();

        /// <summary>
        /// Body masking: drop the body triangles that lie under the clothes (within a few cm of an outfit
        /// vertex, in the bind pose), so the bulkier base body never shows through. Cached per body + outfit.
        /// </summary>
        public static void MaskBody(Transform body, string key)
        {
            SkinnedMeshRenderer skin = null;
            var clothes = new List<SkinnedMeshRenderer>();
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.name.StartsWith("outfit ")) { if (!r.name.Contains("Hood")) clothes.Add(r); }
                else if (!r.name.ToLowerInvariant().Contains("eye") && !r.name.ToLowerInvariant().Contains("brow") && r.sharedMesh && (skin == null || r.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)) skin = r;
            }
            if (!skin || clothes.Count == 0 || !skin.sharedMesh.isReadable) return;
            if (masked.TryGetValue(key, out var cached) && cached) { skin.sharedMesh = cached; return; }
            // outfit vertices in world space (bind pose: nothing has animated yet), hashed into 4 cm cells
            const float cell = 0.04f, near = 0.035f;
            var grid = new HashSet<(int, int, int)>();
            var tmp = new Mesh();
            foreach (var c in clothes)
            {
                c.BakeMesh(tmp);
                var m = c.transform.localToWorldMatrix;
                foreach (var v in tmp.vertices)
                {
                    var w = m.MultiplyPoint3x4(v);
                    grid.Add((Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.y / cell), Mathf.FloorToInt(w.z / cell)));
                }
            }
            skin.BakeMesh(tmp);
            var sm = skin.transform.localToWorldMatrix;
            var bv = tmp.vertices;
            var covered = new bool[bv.Length];
            for (int i = 0; i < bv.Length; i++)
            {
                var w = sm.MultiplyPoint3x4(bv[i]);
                int cx = Mathf.FloorToInt(w.x / cell), cy = Mathf.FloorToInt(w.y / cell), cz = Mathf.FloorToInt(w.z / cell);
                bool hit = false;
                for (int x = -1; x <= 1 && !hit; x++) for (int y = -1; y <= 1 && !hit; y++) for (int z = -1; z <= 1 && !hit; z++)
                    if (grid.Contains((cx + x, cy + y, cz + z))) hit = true;
                covered[i] = hit && near > 0;
            }
            Object.Destroy(tmp);
            var mesh = Object.Instantiate(skin.sharedMesh);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                    if (!(covered[tris[t]] && covered[tris[t + 1]] && covered[tris[t + 2]])) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                mesh.SetTriangles(keep, s);
            }
            masked[key] = mesh;
            skin.sharedMesh = mesh;
        }

        /// <summary>Clothes pushed out along their normals a few millimetres, so a broader body underneath doesn't show through.</summary>
        static Mesh Inflated(Mesh m, float d)
        {
            string key = m.GetInstanceID() + "/" + d;
            if (inflated.TryGetValue(key, out var c) && c) return c;
            if (!m.isReadable) return m;
            c = Object.Instantiate(m);
            var v = c.vertices; var n = c.normals;
            if (n != null && n.Length == v.Length) for (int i = 0; i < v.Length; i++) v[i] += n[i] * d;
            c.vertices = v;
            c.RecalculateBounds();
            inflated[key] = c;
            return c;
        }
    }
}
