using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AshenCrown.EditorTools
{
    /// <summary>
    /// Builds material assets in Resources/Mats before every build, so the shader variants they use are
    /// included in the player. Runtime code only loads or copies these (Art.cs).
    /// </summary>
    public static class ArtSetup
    {
        const string Art = "Assets/AshenCrown/Resources/Art";
        const string Out = "Assets/AshenCrown/Resources/Mats";
        static readonly string[] Kinds = { "diff", "nor_gl", "rough", "metal" };

        public static void Run()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(Out);

            // Base materials copied at runtime (keep these keyword sets in sync with Art.cs).
            Plain("Base_Std", Color.gray, 0.25f, 0f, false);
            Plain("Base_StdEmit", Color.gray, 0.25f, 0f, true);
            Plain("Base_Metal", Color.gray, 0.55f, 0.85f, false);
            Particle("Base_Add", "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive");
            Particle("Base_Alpha", "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Mobile/Particles/Alpha Blended");
            var post = Shader.Find("Hidden/AshenCrown/Post");
            if (post) Save(Load("Post", post), "Post"); else Debug.LogError("[AshenCrown] post shader not found");
            var ground = Shader.Find("AshenCrown/Ground");
            if (ground) Save(Load("Base_Ground", ground), "Base_Ground"); else Debug.LogError("[AshenCrown] ground shader not found");
            foreach (var (mat, sh) in new[] { ("Base_Water", "AshenCrown/Water"), ("Base_Decal", "AshenCrown/Decal"), ("Base_Portal", "AshenCrown/Portal") })
            {
                var shader = Shader.Find(sh);
                if (shader) Save(Load(mat, shader), mat); else Debug.LogError("[AshenCrown] shader not found: " + sh);
            }
            var unlit = Load("Base_Unlit", Shader.Find("Unlit/Color"));
            Save(unlit, "Base_Unlit");

            // Prop models: one material per texture prefix (prefix == FBX material name).
            foreach (var dir in Directory.GetDirectories(Art + "/Models"))
            {
                var tex = Path.Combine(dir, "textures");
                if (!Directory.Exists(tex)) continue;
                var groups = Directory.GetFiles(tex, "*.png").Concat(Directory.GetFiles(tex, "*.jpg"))
                    .Select(f => f.Replace('\\', '/'))
                    .GroupBy(f => Prefix(Path.GetFileNameWithoutExtension(f)));
                var alphaFiles = Directory.GetFiles(tex, "*_alpha_*").Select(f => f.Replace('\\', '/')).ToArray();
                foreach (var g in groups)
                {
                    if (g.Key == null) continue;
                    var alpha = alphaFiles.FirstOrDefault(f => Path.GetFileName(f).StartsWith(g.Key + "_alpha"));
                    if (alpha != null) Foliage(g.Key, Find(g, "diff"), Find(g, "nor_gl"), alpha);
                    else Pbr(g.Key, Find(g, "diff"), Find(g, "nor_gl"), Find(g, "rough"), Find(g, "metal"), Color.white, 1f, 0f);
                }
            }

            // Tiling surface textures: T_<name>.
            foreach (var dir in Directory.GetDirectories(Art + "/Textures"))
            {
                string n = Path.GetFileName(dir);
                Pbr("T_" + n, T(dir, n, "diff"), T(dir, n, "nor"), T(dir, n, "rough"), null, Color.white, 1f, 0f);
            }

            // Characters (UAL mannequin): class armour and enemies.
            string tx(string n, string k) => T(Art + "/Textures/" + n, n, k);
            void Char(string name, string texName, Color tint, float metal, float roughMul)
            {
                Pbr(name, tx(texName, "diff"), tx(texName, "nor"), tx(texName, "rough"), null, tint, roughMul, metal);
                // characters and armour: rim light + rain wetness (Shaders/Character.shader)
                var cs = Shader.Find("AshenCrown/Character");
                if (!cs) { Debug.LogError("[AshenCrown] character shader not found"); return; }
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Out}/{name}.mat");
                m.shader = cs;
                m.SetFloat("_HasMS", m.GetTexture("_MetallicGlossMap") ? 1f : 0f);
                m.SetFloat("_Rim", 0.35f);
                Save(m, name);
            }
            // Quaternius bodies, outfits, eyes and hair (Resources/Art/Characters)
            string ct(string f) { var p = Art + "/Characters/Textures/" + f; return File.Exists(p) ? p : null; }
            void CharTex(string name, string diff, string nor, string ms, Color tint, float rim)
            {
                var cs = Shader.Find("AshenCrown/Character");
                var m = Load(name, cs ? cs : Shader.Find("Standard"));
                m.SetColor("_Color", tint);
                if (diff != null) m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
                if (nor != null) m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
                var msT = ms != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(ms) : null;
                m.SetTexture("_MetallicGlossMap", msT);
                m.SetFloat("_HasMS", msT ? 1f : 0f);
                m.SetFloat("_Glossiness", 0.35f);
                m.SetFloat("_Rim", rim);
                m.enableInstancing = true;
                Save(m, name);
            }
            foreach (var o in new[] { "Ranger", "Peasant" })
                foreach (var v in new[] { "", "_2", "_3" })
                    CharTex("CH_" + o + v, ct($"T_{o}{v}_BaseColor.jpg"), ct($"T_{o}_Normal.png"), ct($"T_{o}_MS.png"), Color.white, 0.3f);
            foreach (var g in new[] { "Male", "Female" })
                foreach (var tone in new[] { "Light", "Dark" })
                    CharTex($"CH_{g}_{tone}", ct($"T_{g}_{tone}_BaseColor.jpg"), ct($"T_{g}_Normal.png"), ct($"T_{g}_MS.png"), Color.white, 0.25f);
            CharTex("CH_Eyes", ct("T_Eye_Brown.png"), null, null, Color.white, 0f);
            CharTex("CH_Hair_1", ct("T_Hair_1_BaseColor.png"), null, null, Color.white, 0.2f);
            CharTex("CH_Hair_2", ct("T_Hair_2_BaseColor.png"), null, null, Color.white, 0.2f);
            CharTex("CH_Brows", null, null, null, new Color(0.12f, 0.08f, 0.05f), 0f);

            // Mixamo bodies (Resources/Art/Mixamo/Textures, made by Tools/Assets/mx_tex.py): one material per
            // FBX material, MX_<character>_<material>, with cut-outs for hair and lashes and glowing parts
            var mxDir = Art + "/Mixamo/Textures";
            if (Directory.Exists(mxDir))
            {
                var files = Directory.GetFiles(mxDir).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToArray();
                foreach (var diff in files.Where(f => Path.GetFileNameWithoutExtension(f).EndsWith("_diff")))
                {
                    string stem = Path.GetFileNameWithoutExtension(diff);
                    string name = stem.Substring(0, stem.Length - 5);
                    string F(string k) => files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f) == name + "_" + k);
                    bool cut = diff.EndsWith(".png");
                    CharTex(name, diff, F("nor"), F("ms"), Color.white, 0.25f);
                    var m = AssetDatabase.LoadAssetAtPath<Material>($"{Out}/{name}.mat");
                    m.SetFloat("_Cutoff", cut ? 0.4f : 0f);
                    m.renderQueue = cut ? 2450 : -1;
                    var emit = F("emit");
                    m.SetTexture("_EmissionMap", emit != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(emit) : null);
                    m.SetColor("_EmissionColor", emit != null ? new Color(2.2f, 2.2f, 2.2f) : Color.black);
                    if (cut) m.SetFloat("_Glossiness", 0.2f);
                    Save(m, name);
                }
            }

            Char("C_Knight", "metal_plate", new Color(0.85f, 0.86f, 0.9f), 0.7f, 0.85f);
            Char("C_Pyro", "brown_leather", new Color(0.55f, 0.16f, 0.10f), 0f, 1f);
            Char("C_Rogue", "brown_leather", new Color(0.22f, 0.20f, 0.22f), 0f, 1f);
            Char("C_Warden", "metal_plate", new Color(0.8f, 0.6f, 0.34f), 0.6f, 0.9f);
            Char("C_Hollow", "rusty_metal_02", new Color(0.5f, 0.47f, 0.44f), 0.35f, 1f);
            Char("C_Ghoul", "castle_wall_slates", new Color(0.62f, 0.66f, 0.58f), 0f, 1f);
            Char("C_Cultist", "brown_leather", new Color(0.18f, 0.10f, 0.20f), 0f, 1f);
            Char("C_Brute", "rusty_metal_02", new Color(0.36f, 0.3f, 0.26f), 0.4f, 1f);
            Char("C_Boss", "metal_plate", new Color(0.3f, 0.26f, 0.24f), 0.85f, 0.7f);
            Char("C_Joints", "brown_leather", new Color(0.12f, 0.10f, 0.09f), 0f, 1f);
            // armour kit (Armor.cs)
            Char("C_Mail", "rusty_metal_02", new Color(0.32f, 0.31f, 0.3f), 0.75f, 0.8f);
            Char("C_Rust", "rusty_metal_02", new Color(0.55f, 0.45f, 0.38f), 0.5f, 1f);
            Char("C_Leather", "fabric_leather_02", new Color(0.55f, 0.4f, 0.28f), 0f, 1f);
            Char("C_Cloth_Red", "velour_velvet", new Color(0.55f, 0.08f, 0.06f), 0f, 1f);
            Char("C_Cloth_Dark", "rough_linen", new Color(0.16f, 0.15f, 0.16f), 0f, 1f);
            Char("C_Cloth_Blue", "velour_velvet", new Color(0.12f, 0.2f, 0.42f), 0f, 1f);
            Char("C_Cloth_White", "rough_linen", new Color(0.78f, 0.74f, 0.66f), 0f, 1f);
            Char("C_Cloth_Purple", "velour_velvet", new Color(0.24f, 0.08f, 0.3f), 0f, 1f);
            Char("C_Cloth_Rag", "rough_linen", new Color(0.33f, 0.29f, 0.23f), 0f, 1f);
            Char("C_Bone", "castle_wall_slates", new Color(0.78f, 0.74f, 0.64f), 0f, 1f);
            Char("C_Gold", "metal_plate", new Color(1f, 0.75f, 0.35f), 1f, 0.6f);
            Char("C_Shadow", "metal_plate", new Color(0.16f, 0.15f, 0.18f), 0.8f, 0.7f);
            Char("C_Warded", "metal_plate", new Color(0.55f, 0.7f, 0.95f), 0.8f, 0.75f);
            Plain("C_Black", new Color(0.01f, 0.01f, 0.012f), 0.1f, 0f, false);
            Char("C_Frost", "metal_plate", new Color(0.7f, 0.85f, 1f), 0.75f, 0.55f);
            Char("C_Forge", "rusty_metal_02", new Color(0.2f, 0.16f, 0.14f), 0.6f, 0.9f);
            Char("C_Cloth_Green", "rough_linen", new Color(0.2f, 0.26f, 0.14f), 0f, 1f);
            Char("C_Cloth_Brown", "rough_linen", new Color(0.3f, 0.21f, 0.13f), 0f, 1f);
            Char("C_Fur", "rough_linen", new Color(0.36f, 0.3f, 0.24f), 0f, 1f);
            // area enemies: base body material (armour covers most of it)
            foreach (var k in new[] { "K_Soldier", "K_Bandit", "K_Wretch", "K_Wraith", "K_Skeleton", "K_Golem", "K_Captain", "K_Hunt", "K_BogMother", "K_Rime", "K_Abbot", "K_Forgemaster" })
                Char(k, "rough_linen", new Color(0.3f, 0.28f, 0.26f), 0f, 1f);

            // area skies: panoramic HDRI skyboxes
            foreach (var hdr in Directory.GetFiles(Art + "/Sky", "*.hdr"))
            {
                string n = Path.GetFileNameWithoutExtension(hdr);
                var tex = AssetDatabase.LoadAssetAtPath<Texture>(hdr.Replace('\\', '/'));
                if (!tex) continue;
                var m = Load("Sky_" + n, Shader.Find("Skybox/Panoramic"));
                m.SetTexture("_MainTex", tex);
                m.SetFloat("_Mapping", 1f);       // latitude-longitude
                m.SetFloat("_ImageType", 0f);     // 360 degrees
                m.SetFloat("_Exposure", 1f);
                Save(m, "Sky_" + n);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AshenCrown] ArtSetup done");
        }

        static readonly System.Text.RegularExpressions.Regex Kind =
            new System.Text.RegularExpressions.Regex("_(diff|nor_gl|roughness|rough|metallic|metal)(_|$)");

        static string Prefix(string file)
        {
            var m = Kind.Match(file);
            return m.Success && m.Index > 0 ? file.Substring(0, m.Index) : null;
        }

        static string Find(IEnumerable<string> files, string kind)
            => files.FirstOrDefault(f => Kind.Match(Path.GetFileNameWithoutExtension(f)) is var m && m.Success && m.Groups[1].Value.StartsWith(kind));

        static string T(string dir, string n, string kind)
        {
            var p = $"{dir}/{n}_{kind}.jpg";
            return File.Exists(p) ? p : null;
        }

        static Shader Find(params string[] names)
        {
            foreach (var n in names) { var sh = Shader.Find(n); if (sh) return sh; Debug.LogWarning("[AshenCrown] shader not found: " + n); }
            return Shader.Find("Standard");
        }

        static Material Load(string name, Shader shader)
        {
            if (shader == null) { Debug.LogError("[AshenCrown] null shader for " + name); shader = Shader.Find("Standard"); }
            string path = $"{Out}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            return m;
        }

        static void Save(Material m, string name) => EditorUtility.SetDirty(m);

        /// <summary>Leaves and grass: alpha-cut, two-sided, wind sway, instanced (Shaders/Foliage.shader).</summary>
        static void Foliage(string name, string diff, string nor, string alpha)
        {
            var sh = Shader.Find("AshenCrown/Foliage");
            if (!sh) { Debug.LogError("[AshenCrown] foliage shader not found"); return; }
            var m = Load(name, sh);
            m.SetTexture("_MainTex", diff != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(diff) : null);
            if (nor != null) m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
            m.SetTexture("_AlphaTex", AssetDatabase.LoadAssetAtPath<Texture2D>(alpha));
            m.SetFloat("_Cutoff", 0.45f);
            m.enableInstancing = true;
            Save(m, name);
        }

        static void Plain(string name, Color c, float smooth, float metal, bool emit)
        {
            var m = Load(name, Shader.Find("Standard"));
            m.SetColor("_Color", c);
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emit) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            else m.DisableKeyword("_EMISSION");
            Save(m, name);
        }

        static void Particle(string name, params string[] shaders)
        {
            var m = Load(name, Find(shaders));
            m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            Save(m, name);
        }

        const string Gen = "Assets/AshenCrown/Generated";

        static void Pbr(string name, string diff, string nor, string rough, string metal, Color tint, float roughMul, float metallic)
        {
            var m = Load(name, Shader.Find("Standard"));
            m.enableInstancing = true;   // props are drawn instanced outdoors (keeps the instancing variants in the build)
            m.SetColor("_Color", tint);
            if (diff != null) m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
            if (nor != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            if (rough != null || metal != null)
            {
                var ms = MetalSmooth(name, rough, metal, metallic, roughMul);
                m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_GlossMapScale", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            else
            {
                m.DisableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Glossiness", 0.3f);
            }
            // world surfaces: Standard lighting + see-through near the camera-to-hero line (Shaders/Lit.shader)
            var lit = Shader.Find("AshenCrown/Lit");
            if (lit)
            {
                bool hasMs = m.GetTexture("_MetallicGlossMap") != null;
                m.shader = lit;
                m.SetFloat("_HasMS", hasMs ? 1f : 0f);
                m.SetFloat("_AntiTile", name.StartsWith("T_") ? 1f : 0f);   // tiling world surfaces: break up the repeats
                m.enableInstancing = true;
            }
            else Debug.LogError("[AshenCrown] lit shader not found");
            Save(m, name);
        }

        /// <summary>Standard shader wants metallic in R and smoothness (1 - roughness) in A.</summary>
        static Texture2D MetalSmooth(string name, string rough, string metal, float metallic, float roughMul)
        {
            Directory.CreateDirectory(Gen);
            string path = $"{Gen}/{name}_ms.png";
            if (!File.Exists(path))
            {
                Texture2D Read(string p)
                {
                    if (p == null) return null;
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                    t.LoadImage(File.ReadAllBytes(p));
                    return t;
                }
                var r = Read(rough); var mt = Read(metal);
                int w = r ? r.width : mt.width, h = r ? r.height : mt.height;
                if (w > 1024) { w = 1024; h = 1024; }
                var outT = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                        float ro = r ? r.GetPixelBilinear(u, v).r : 0.6f;
                        float me = mt ? mt.GetPixelBilinear(u, v).r : metallic;
                        float sm = Mathf.Clamp01(1f - ro * roughMul);
                        px[y * w + x] = new Color32((byte)(me * 255), 0, 0, (byte)(sm * 255));
                    }
                outT.SetPixels32(px);
                File.WriteAllBytes(path, outT.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.sRGBTexture = false; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
