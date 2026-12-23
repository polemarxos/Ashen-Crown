using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AshenCrown.EditorTools
{
    /// <summary>Import settings for everything under Resources/Art. Bump GetVersion when changing.</summary>
    public class ArtImport : AssetPostprocessor
    {
        public override uint GetVersion() => 11;

        static bool IsArt(string p) => p.Contains("/AshenCrown/Resources/Art/");

        void OnPreprocessTexture()
        {
            if (!IsArt(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (assetPath.Contains("/Art/Sky/"))
            {
                // panoramic HDRI skies: big, clamped at the poles, kept in HDR
                ti.textureType = TextureImporterType.Default;
                ti.maxTextureSize = 4096;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.sRGBTexture = false;
                return;
            }
            if (assetPath.Contains("/Art/Icons/"))
            {
                // HUD icons: crisp, no mips, no repeat
                ti.textureType = TextureImporterType.Default;
                ti.maxTextureSize = 256; ti.mipmapEnabled = false; ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.Contains("/Art/Decor/"))
            {
                // painted decor (banners, webs, soot, cracks): alpha kept clean at the edges, clamped
                ti.textureType = TextureImporterType.Default;
                ti.maxTextureSize = 512; ti.mipmapEnabled = true;
                ti.sRGBTexture = !n.Contains("_alpha");
                ti.alphaIsTransparency = !n.Contains("_alpha");
                ti.wrapMode = n.Contains("cracks") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            ti.maxTextureSize = assetPath.Contains("/Art/Characters/") || assetPath.Contains("/Art/Mixamo/") ? 2048 : 1024;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.textureCompression = TextureImporterCompression.Compressed;
            if (n.Contains("_nor")) { ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = false; }
            else if (n.Contains("_rough") || n.Contains("_metal") || n.Contains("_alpha") || n.Contains("_mask") || n.EndsWith("_ms")) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; }
            else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
            ti.wrapMode = TextureWrapMode.Repeat;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/AshenCrown/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            var st = ai.defaultSampleSettings;
            bool music = assetPath.Contains("/music_") || assetPath.Contains("/amb_");
            st.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = music ? 0.6f : 0.75f;
            ai.defaultSampleSettings = st;
            ai.forceToMono = !music;
        }

        void OnPreprocessModel()
        {
            if (!IsArt(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            // weapons are measured at runtime (Art.Weapon) to find the shaft and the head
            mi.isReadable = assetPath.Contains("mace") || assetPath.Contains("dagger") || assetPath.Contains("axe") || assetPath.Contains("shield");
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            if (assetPath.Contains("/Art/Mixamo/"))
            {
                // Mixamo bodies and clips: Humanoid, so every clip (Mixamo or UAL) plays on every body
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                bool anim = assetPath.Contains("/Anims/");
                mi.importAnimation = anim;
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;   // materials come from Resources/Mats (ArtSetup)
                mi.isReadable = !anim;   // bodies: cloth reads the robes' vertices (ScanCloth)
                mi.addCollider = false;
            }
            else if (assetPath.Contains("/Art/Characters/"))
            {
                // Quaternius base bodies (Humanoid: they play UAL and Mixamo clips through the avatar); outfits and
                // hair are only mesh donors, skinned onto the body's bones by name (Generic)
                bool body = assetPath.Contains("FullBody");
                mi.animationType = body ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.isReadable = true;   // outfits are pushed out a little at runtime so the body doesn't poke through
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.addCollider = false;
            }
            else if (assetPath.Contains("/UAL/"))
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.addCollider = false;
            }
        }

        void OnPreprocessAnimation()
        {
            bool ual = assetPath.Contains("/UAL/"), mx = assetPath.Contains("/Art/Mixamo/Anims/");
            if (!IsArt(assetPath) || !(ual || mx)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            foreach (var c in clips)
            {
                string n = c.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0) n = n.Substring(bar + 1);
                if (mx) n = file;   // Mixamo names every clip "mixamo.com": use the file's name
                c.name = n;
                bool loop = mx ? AshenCrown.MixamoStyles.Loops.Contains(n) : n.Contains("Loop") || n == "Sword_Idle";
                c.loopTime = loop;
                c.loopPose = loop;
                // Humanoid root: turning and height stay in the pose (falls, crouches, spins), travel does not —
                // the game moves the character and the clip plays in place
                // turns, pivots and stops give only their footwork: the game turns the body itself
                bool unbaked = mx && AshenCrown.MixamoStyles.Unbaked.Contains(n);
                c.lockRootRotation = !unbaked;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                c.heightFromFeet = false;
                c.lockRootPositionXZ = false;
                c.keepOriginalPositionXZ = true;
                // the UAL mannequin faces -Z, Mixamo +Z: turn the UAL clips round so every clip faces +Z on every body
                c.rotationOffset = ual ? 180f : 0f;
            }
            mi.clipAnimations = clips.ToArray();
        }
    }
}
