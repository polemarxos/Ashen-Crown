using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace AshenCrown.EditorTools
{
    /// <summary>
    /// HDRP branch: makes the pipeline asset and turns every material ArtSetup built (for the built-in pipeline's
    /// shaders) into HDRP/Lit or the vertex-coloured particle shader, keeping colours, textures, cut-outs and glow.
    /// Metal/smooth maps become HDRP mask maps (metal R, occlusion G = 1, smooth A), foliage gets its alpha packed
    /// into the colour map, and the sky panoramas are imported as cubemaps for HDRI Sky.
    /// </summary>
    public static class HdrpSetup
    {
        const string Dir = "Assets/AshenCrown/Settings";
        const string Gen = "Assets/AshenCrown/Generated/Hdrp";
        const string Mats = "Assets/AshenCrown/Resources/Mats";

        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(Gen);
            var asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Dir + "/HDRP.asset");
            if (!asset)
            {
                asset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(asset, Dir + "/HDRP.asset");
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            int q = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            QualitySettings.SetQualityLevel(q, false);

            var hlit = Shader.Find("HDRP/Lit");
            var part = Shader.Find("AshenCrown/HdrpParticle");
            if (!hlit) { Debug.LogError("[AshenCrown/HDRP] HDRP/Lit not found"); return; }
            if (!part) Debug.LogError("[AshenCrown/HDRP] particle shader not found");
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Mats }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m || !m.shader) continue;
                string sh = m.shader.name;
                if (sh.StartsWith("HDRP/") || sh == "AshenCrown/HdrpParticle" || sh.StartsWith("Skybox/") || sh.StartsWith("Hidden/")) continue;
                if (sh.Contains("Particles") || sh == "Unlit/Color") { Particle(m, part, sh.Contains("Additive")); n++; continue; }
                Lit(m, hlit, sh);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AshenCrown/HDRP] pipeline set, {n} materials converted");
        }

        static Color Col(Material m, string p, Color d) => m.HasProperty(p) ? m.GetColor(p) : d;
        static float F(Material m, string p, float d) => m.HasProperty(p) ? m.GetFloat(p) : d;
        static Texture T(Material m, string p) => m.HasProperty(p) ? m.GetTexture(p) : null;

        static void Particle(Material m, Shader part, bool additive)
        {
            var c = Col(m, "_TintColor", Col(m, "_Color", Color.white));
            var tex = T(m, "_MainTex");
            m.shader = part;
            m.SetColor("_TintColor", c);
            if (tex) m.SetTexture("_MainTex", tex);
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            EditorUtility.SetDirty(m);
        }

        static void Lit(Material m, Shader hlit, string sh)
        {
            // read everything the built-in material had before the shader changes
            var col = Col(m, "_Color", Color.white);
            if (sh == "AshenCrown/Ground") col = Col(m, "_Tint", Color.white);
            var tex = T(m, "_MainTex") ?? T(m, "_ATex");
            var nor = T(m, "_BumpMap") ?? T(m, "_ANor");
            var ms = T(m, "_MetallicGlossMap") ?? T(m, "_AMs");
            var alpha = T(m, "_AlphaTex");
            float metal = F(m, "_Metallic", 0), smooth = F(m, "_Glossiness", F(m, "_Smooth", 0.3f)), gscale = F(m, "_GlossMapScale", 1);
            float cut = sh == "AshenCrown/Foliage" ? F(m, "_Cutoff", 0.45f) : F(m, "_Cutoff", 0);
            var emap = T(m, "_EmissionMap");
            var ecol = Col(m, "_EmissionColor", Color.black);
            bool emit = m.IsKeywordEnabled("_EMISSION") || ecol.maxColorComponent > 0.01f && (emap || sh == "Standard");
            bool water = sh == "AshenCrown/Water", decal = sh == "AshenCrown/Decal", foliage = sh == "AshenCrown/Foliage";
            if (foliage && tex && alpha) tex = Packed(tex as Texture2D, alpha as Texture2D, m.name);

            m.shader = hlit;
            m.SetColor("_BaseColor", col);
            m.SetColor("_Color", col);
            if (tex) m.SetTexture("_BaseColorMap", tex);
            if (nor) { m.SetTexture("_NormalMap", nor); m.SetFloat("_NormalScale", F(m, "_BumpScale", 1)); }
            if (ms is Texture2D mst)
            {
                m.SetTexture("_MaskMap", Mask(mst));
                m.SetFloat("_MetallicRemapMin", 0); m.SetFloat("_MetallicRemapMax", 1);
                m.SetFloat("_SmoothnessRemapMin", 0); m.SetFloat("_SmoothnessRemapMax", gscale);
            }
            else { m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); }
            if (cut > 0.01f || foliage)
            {
                m.SetFloat("_AlphaCutoffEnable", 1); m.SetFloat("_AlphaCutoff", Mathf.Max(0.05f, cut));
                m.SetFloat("_DoubleSidedEnable", foliage ? 1 : 0);
            }
            if (water || decal)
            {
                m.SetFloat("_SurfaceType", 1);            // transparent
                m.SetFloat("_BlendMode", 0);              // alpha
                m.SetFloat("_Smoothness", water ? 0.94f : smooth);
                if (water) m.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 0.82f));
            }
            if (sh == "AshenCrown/Ground")
            {
                // one surface laid on from above (the built-in ground blends three by vertex colour)
                m.SetFloat("_UVBase", 2); m.SetFloat("_TexWorldScale", 1f / 3.5f);
            }
            if (emit)
            {
                m.SetFloat("_UseEmissiveIntensity", 0);
                m.SetColor("_EmissiveColor", ecol);
                m.SetColor("_EmissiveColorLDR", ecol);
                if (emap) m.SetTexture("_EmissiveColorMap", emap);
            }
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
        }

        static readonly Dictionary<string, Texture2D> masks = new Dictionary<string, Texture2D>();

        /// <summary>Metal (R) + smooth (A) map → HDRP mask: metal R, occlusion G = 1, detail B = 0, smooth A.</summary>
        static Texture2D Mask(Texture2D ms)
        {
            var src = AssetDatabase.GetAssetPath(ms);
            if (masks.TryGetValue(src, out var done)) return done;
            var dst = $"{Gen}/{Path.GetFileNameWithoutExtension(src)}_mask.png";
            if (!File.Exists(dst))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                t.LoadImage(File.ReadAllBytes(src));
                var px = t.GetPixels32();
                for (int i = 0; i < px.Length; i++) { px[i].g = 255; px[i].b = 0; }
                t.SetPixels32(px); t.Apply();
                File.WriteAllBytes(dst, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(dst);
                var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
                ti.sRGBTexture = false; ti.SaveAndReimport();
            }
            var r = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            masks[src] = r;
            return r;
        }

        /// <summary>Foliage: colour with the separate alpha texture packed into its alpha channel.</summary>
        static Texture Packed(Texture2D col, Texture2D a, string name)
        {
            var dst = $"{Gen}/{name}_rgba.png";
            if (!File.Exists(dst))
            {
                var c = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                c.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(col)));
                var at = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                at.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(a)));
                var px = c.GetPixels32();
                for (int y = 0; y < c.height; y++)
                    for (int x = 0; x < c.width; x++)
                        px[y * c.width + x].a = at.GetPixel(x * at.width / c.width, y * at.height / c.height).r > 0.5f ? (byte)255 : (byte)0;
                c.SetPixels32(px); c.Apply();
                File.WriteAllBytes(dst, c.EncodeToPNG());
                Object.DestroyImmediate(c); Object.DestroyImmediate(at);
                AssetDatabase.ImportAsset(dst);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        /// <summary>The sky panoramas as cubemaps: HDRI Sky takes cubemaps only (HdrpBridge loads them by name).</summary>
        public static void SkyCubes()
        {
            foreach (var p in Directory.GetFiles("Assets/AshenCrown/Resources/Art/Sky", "*.hdr"))
            {
                if (AssetImporter.GetAtPath(p.Replace('\\', '/')) is TextureImporter ti && ti.textureShape != TextureImporterShape.TextureCube)
                {
                    ti.textureShape = TextureImporterShape.TextureCube;
                    ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                    ti.SaveAndReimport();
                }
            }
        }
    }
}
