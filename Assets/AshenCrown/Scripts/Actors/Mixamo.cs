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
            public string[] hide;     // meshes of the scan left out (props the game gives its own weapon for)
            public bool ownWeapon;    // the scan's own weapon is shown in the right hand (the game's one stays, unseen, for trails and hits)
            // cartoon-proportioned bodies (big shoulder plates, short arms): the captured arm swing clears the chest
            // by more than on a real build, so the arms are drawn in toward the body by up to this many degrees
            public float armsIn => slug == "CastleGuard01" || slug == "PeasantMan" ? 14f : 0f;
            public Body(string slug, string style, bool female = false, params string[] hide) { this.slug = slug; this.style = style; this.female = female; this.hide = hide; }
        }

        /// <summary>Character material (Data) -> Mixamo body and motion style.</summary>
        public static readonly Dictionary<string, Body> ByMat = new Dictionary<string, Body>
        {
            ["C_Knight"] = new Body("PaladinJNordstrom", "Shield"),
            ["C_Pyro"] = new Body("KnightDPelegrini", "Magic"),
            ["C_Rogue"] = new Body("ErikaArcher", "Rogue", true),
            ["C_Warden"] = new Body("Morak", "Axe"),
            ["C_Hollow"] = new Body("SkeletonzombieTAvelange", "Zombie"),
            ["C_Ghoul"] = new Body("ZombiegirlWKurniawan", "Zombie", true),
            ["K_Mimic"] = new Body("ParasiteLStarkie", "Zombie"),
            ["K_Wretch"] = new Body("ParasiteLStarkie", "Zombie"),
            ["C_Cultist"] = new Body("NightshadeJFriedrich", "Magic", true),
            ["C_Brute"] = new Body("WarrokWKurniawan", "Creature"),
            ["C_Boss"] = new Body("MawJLaygo", "Creature"),
            ["K_Skeleton"] = new Body("SkeletonzombieTAvelange", "Bow"),
            ["K_Abbot"] = new Body("VampireALusth", "Magic"),
            // area regulars and bosses
            ["K_Soldier"] = new Body("CastleGuard02", "Shield"),
            ["K_Bandit"] = new Body("SurvivorALusth", "Rogue"),
            ["K_Wraith"] = new Body("GanfaulMAure", "Magic"),
            ["K_Golem"] = new Body("PumpkinhulkLShaw", "Creature"),
            ["K_Captain"] = new Body("DreyarByMAure", "Shield"),
            ["K_Hunt"] = new Body("HerakliosByADizon", "Axe"),
            ["K_BogMother"] = new Body("Ch30Nonpbr", "Creature"),   // a zombie walk is too slow for her pace at her size, the run too fast: her feet skated
            ["K_Rime"] = new Body("DemonTWiezzorek", "Axe"),
            ["K_Forgemaster"] = new Body("Brute", "Axe") { ownWeapon = true },
            ["K_Crawler"] = new Body("Drake", "Crawler"),
            ["K_Skulker"] = new Body("GoblinDShareyko", "Rogue"),
            // Act 2 (bosses reuse bodies, dressed in fire, ash or water by Affixes.DressAct2)
            ["K_Legion"] = new Body("CastleGuard02", "Shield"),
            ["K_Damned"] = new Body("SkeletonzombieTAvelange", "Zombie"),
            ["K_Marshal"] = new Body("CastleGuard02", "Shield"),
            ["K_Colossus"] = new Body("WarrokWKurniawan", "Creature"),
            ["K_Abbess"] = new Body("NightshadeJFriedrich", "Magic", true),
            ["K_EmberCrown"] = new Body("MawJLaygo", "Creature"),
        };

        /// <summary>
        /// Scanned armours a hero can wear instead (Custom.body picks one; the first is the class's own). The second
        /// and third are earned through feats (Custom.SkinOpen).
        /// </summary>
        public static readonly Dictionary<string, Body[]> Skins = new Dictionary<string, Body[]>
        {
            ["C_Knight"] = new[] { ByMat["C_Knight"], new Body("MariaJJOng", "Shield", true), new Body("UrielAPlotexia", "Shield", true) },
            ["C_Pyro"] = new[] { ByMat["C_Pyro"], new Body("EveByJGonzales", "Magic", true), new Body("MedeaByMArrebola", "Magic", true) },
            ["C_Rogue"] = new[] { ByMat["C_Rogue"], new Body("Arissa", "Rogue", true), new Body("KachujinGRosales", "Rogue", true) },
            ["C_Warden"] = new[] { ByMat["C_Warden"], new Body("CastleGuard01", "Axe"), new Body("PeasantMan", "Axe") },
        };
        public static readonly Dictionary<string, string[]> SkinNames = new Dictionary<string, string[]>
        {
            ["C_Knight"] = new[] { "Paladin's plate", "Valkyrie", "Gilded champion" },
            ["C_Pyro"] = new[] { "Battle-mage", "Corsair", "Witch of the Pyre" },
            ["C_Rogue"] = new[] { "Huntress", "Cloaked blade", "Shadow dancer" },
            ["C_Warden"] = new[] { "Wild warden", "Castle warden", "Hedge warden" },
        };
        /// <summary>Which of the class's armours a look picks (the class's default look is the first).</summary>
        public static int SkinIndex(string mat, Custom c)
        {
            if (!c.set || !Skins.TryGetValue(mat, out var arr)) return 0;
            int d = mat == "C_Rogue" ? 1 : 0;   // the Rogue's default look is the female body
            int i = (c.body - d + 3) % 3;
            return i < arr.Length ? i : 0;
        }
        public static byte SkinBody(string mat, int skin) => (byte)((skin + (mat == "C_Rogue" ? 1 : 0)) % 3);

        /// <summary>Clip names the game uses that exist only as Mixamo moves: what UAL bodies play instead.</summary>
        public static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        {
            ["Guard_Loop"] = "Idle_Shield_Loop", ["Calm_Idle_Loop"] = "Idle_Loop",
            ["Flourish_Knight"] = "Shield_OneShot",
            ["Flourish_Pyro"] = "Spell_Simple_Shoot",
            ["Hit_Front"] = "Hit_Chest", ["Hit_Back"] = "Hit_Knockback", ["Hit_Left"] = "Hit_Head", ["Hit_Right"] = "Hit_Head",
            ["HitBig_Front"] = "Hit_Knockback", ["HitBig_Back"] = "Hit_Knockback", ["HitBig_Left"] = "Hit_Knockback", ["HitBig_Right"] = "Hit_Knockback",
            ["Death_Front"] = "Death01", ["Death_Front2"] = "Death01", ["Death_Back"] = "Death01", ["Death_Back2"] = "Death01",
            ["Death_Left"] = "Death01", ["Death_Right"] = "Death01",
            ["Turn_L_Loop"] = "Walk_L_Loop", ["Turn_R_Loop"] = "Walk_R_Loop", ["Dodge_Back"] = "Walk_Bwd_Loop",
            ["Cast_Fireball"] = "Spell_Simple_Shoot", ["Cast_Heal"] = "Spell_Simple_Shoot", ["Cast_Ward"] = "Spell_Simple_Shoot", ["Cast_Summon"] = "Spell_Simple_Shoot",
            ["Cast_Ground"] = "OverhandThrow", ["Cast_Meteor"] = "Sword_UpperCut",
            ["Boss_Roar"] = "MonsterTransformation", ["Boss_Slam"] = "Sword_GroundPound", ["Boss_Cast"] = "Spell_Simple_Shoot",
        };

        public static bool Off;   // autotest / fallback switch: everyone on the old bodies

        public static Body For(string mat)
        {
            if (Off || mat == null || !ByMat.TryGetValue(mat, out var b)) return null;
            return Has(b.slug) ? b : null;
        }

        /// <summary>A hero's body: the armour its look picks, if that scan is there.</summary>
        public static Body For(string mat, Custom look)
        {
            var b = For(mat);
            if (b == null || !Skins.TryGetValue(mat, out var arr)) return b;
            var s = arr[SkinIndex(mat, look)];
            return Has(s.slug) ? s : b;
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
                if (b.hide != null && System.Array.IndexOf(b.hide, r.name) >= 0) { r.enabled = false; continue; }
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
