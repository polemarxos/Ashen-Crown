using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Mixamo characters (scanned, motion-captured): which body each class and enemy wears, which set of
    /// motion-capture clips it moves with (its style), and how the game's clip names resolve to those clips.
    /// Every body and clip is Humanoid, so a style's gaps are filled by the UAL clip, retargeted.
    /// </summary>
    public static class Mixamo
    {
        public class Body
        {
            public string slug, style;
            public bool female;
            public Body(string slug, string style, bool female = false) { this.slug = slug; this.style = style; this.female = female; }
        }

        /// <summary>Character material (Data) -> Mixamo body and motion style.</summary>
        public static readonly Dictionary<string, Body> ByMat = new Dictionary<string, Body>
        {
            ["C_Knight"] = new Body("PaladinJNordstrom", "Shield"),
            ["C_Pyro"] = new Body("KnightDPelegrini", "Magic"),
            ["C_Rogue"] = new Body("ErikaArcher", "Rogue", true),
            ["C_Warden"] = new Body("CastleGuard01", "Axe"),
            ["C_Hollow"] = new Body("SkeletonzombieTAvelange", "Zombie"),
            ["C_Ghoul"] = new Body("ZombiegirlWKurniawan", "Zombie", true),
            ["K_Mimic"] = new Body("ParasiteLStarkie", "Zombie"),
            ["K_Wretch"] = new Body("ParasiteLStarkie", "Zombie"),
            ["C_Cultist"] = new Body("NightshadeJFriedrich", "Magic", true),
            ["C_Brute"] = new Body("WarrokWKurniawan", "Creature"),
            ["C_Boss"] = new Body("MawJLaygo", "Creature"),
            ["K_Skeleton"] = new Body("SkeletonzombieTAvelange", "Bow"),
            ["K_Abbot"] = new Body("VampireALusth", "Magic"),
        };

        /// <summary>Clip names the game uses that exist only as Mixamo moves: what UAL bodies play instead.</summary>
        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        {
            ["Guard_Loop"] = "Idle_Shield_Loop",
            ["Flourish_Knight"] = "Shield_OneShot",
            ["Flourish_Pyro"] = "Spell_Simple_Shoot",
            ["Hit_Front"] = "Hit_Chest", ["Hit_Back"] = "Hit_Knockback", ["Hit_Left"] = "Hit_Head", ["Hit_Right"] = "Hit_Head",
            ["HitBig_Front"] = "Hit_Knockback", ["HitBig_Back"] = "Hit_Knockback", ["HitBig_Left"] = "Hit_Knockback", ["HitBig_Right"] = "Hit_Knockback",
            ["Death_Front"] = "Death01", ["Death_Front2"] = "Death01", ["Death_Back"] = "Death01", ["Death_Back2"] = "Death01",
            ["Death_Left"] = "Death01", ["Death_Right"] = "Death01",
            ["Turn_L_Loop"] = "Walk_L_Loop", ["Turn_R_Loop"] = "Walk_R_Loop", ["Dodge_Back"] = "Walk_Bwd_Loop",
        };

        public static bool Off;   // autotest / fallback switch: everyone on the old bodies

        public static Body For(string mat)
        {
            if (Off || mat == null || !ByMat.TryGetValue(mat, out var b)) return null;
            return Has(b.slug) ? b : null;
        }

        static readonly Dictionary<string, GameObject> assets = new Dictionary<string, GameObject>();
        public static bool Has(string slug)
        {
            if (!assets.TryGetValue(slug, out var g))
            {
                var all = Resources.LoadAll<GameObject>("Art/Mixamo/Characters/" + slug);
                g = all.Length > 0 ? all[0] : null;
                assets[slug] = g;
                if (!g) Debug.LogWarning("[Mixamo] missing body " + slug);
            }
            return g;
        }

        /// <summary>A body with its materials (Resources/Mats/MX_*, built from the scans' textures).</summary>
        public static GameObject Spawn(Body b)
        {
            var go = Object.Instantiate(assets[b.slug]);
            go.name = "Body";
            MixamoBodies.Slots.TryGetValue(b.slug, out var slots);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                string[] names = null;
                if (slots != null) slots.TryGetValue(r.name, out names);
                int n = Mathf.Max(1, r.sharedMesh ? r.sharedMesh.subMeshCount : 1);
                var mats = new Material[n];
                for (int i = 0; i < n; i++)
                {
                    string mn = names != null && names.Length > 0 ? names[Mathf.Min(i, names.Length - 1)] : null;
                    mats[i] = (mn != null ? Art.Mat(mn) : null) ?? Art.Mat("C_Joints");
                }
                r.sharedMaterials = mats;
                r.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
        }

        /// <summary>
        /// The clip a style plays for one of the game's clip names, or null if it has none. Falls back to the
        /// UAL clip of that name (retargeted), or to the UAL stand-in for Mixamo-only names.
        /// </summary>
        public static string Resolve(string style, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (style != null && MixamoStyles.Map.TryGetValue(style, out var map) && map.TryGetValue(key, out var mx))
            {
                if (mx.Length == 0) return null;
                if (Art.HasClip(mx)) return mx;
            }
            if (Art.HasClip(key)) return key;
            if (Alias.TryGetValue(key, out var al) && Art.HasClip(al)) return al;
            return null;
        }
    }
}
