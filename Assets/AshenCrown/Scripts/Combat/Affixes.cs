using UnityEngine;

namespace AshenCrown
{
    public enum Affix : byte { None, Burning, Frostbound, Ironclad, Swift, Venomous }

    /// <summary>
    /// Variants of the ordinary enemies, so a floor isn't the same few bodies over and over: each area breeds its
    /// own (fire in the forge and the burning courtyard, frost on the pass, venom in the marsh, iron in the halls,
    /// swift hunters in the woods). Host picks; clients get it with the spawn.
    /// </summary>
    public static class Affixes
    {
        public static string Name(Affix a) => a switch { Affix.Burning => "Burning", Affix.Frostbound => "Frostbound", Affix.Ironclad => "Ironclad", Affix.Swift => "Swift", Affix.Venomous => "Venomous", _ => "" };

        static Affix[] For(Area a) => a switch
        {
            Area.Courtyard => new[] { Affix.Burning, Affix.Ironclad },
            Area.Forest => new[] { Affix.Swift, Affix.Venomous },
            Area.Marsh => new[] { Affix.Venomous, Affix.Swift },
            Area.Frostpeak => new[] { Affix.Frostbound, Affix.Ironclad },
            Area.Catacombs => new[] { Affix.Ironclad, Affix.Venomous },
            Area.Forge => new[] { Affix.Burning, Affix.Ironclad },
            _ => new[] { Affix.Burning, Affix.Frostbound, Affix.Ironclad, Affix.Swift, Affix.Venomous },
        };

        /// <summary>Host: a variant for a new ordinary enemy (none on most; more of them deeper in the run).</summary>
        public static Affix Roll(EnemyDef def, Area area, int floor)
        {
            if (def.boss || def.id == EnemyType.Thief || def.id == EnemyType.Mimic) return Affix.None;
            float chance = 0.1f + 0.05f * Mathf.Clamp(floor, 0, 4) + Omens.AffixBonus;
            if (Random.value > chance) return Affix.None;
            var pool = For(area);
            return pool[Random.Range(0, pool.Length)];
        }

        public static float HpMul(Affix a) => a switch { Affix.Ironclad => 1.2f, Affix.Swift => 0.8f, Affix.None => 1f, _ => 1.1f };

        /// <summary>How the variant looks: an element aura, a light, a tint on the body.</summary>
        public static void Dress(Enemy e)
        {
            var t = e.rig.transform; float h = e.rig.height;
            Color c; string light = null;
            switch (e.affix)
            {
                case Affix.Burning:
                    c = new Color(1f, 0.45f, 0.12f);
                    Fx.Flame(t, Vector3.up * h * 0.55f, 0.55f * h / 1.8f, c);
                    Fx.Embers(t, Vector3.up * h * 0.7f, 0.5f, c);
                    light = "Burning"; break;
                case Affix.Frostbound:
                    c = new Color(0.55f, 0.85f, 1f);
                    { var ps = Fx.Embers(t, Vector3.up * h * 0.6f, 0.55f, c); if (ps) { var m = ps.main; m.gravityModifier = 0.15f; } }
                    light = "Frost"; break;
                case Affix.Venomous:
                    c = new Color(0.45f, 0.95f, 0.3f);
                    { var ps = Fx.Embers(t, Vector3.up * h * 0.5f, 0.45f, c); if (ps) { var m = ps.main; m.gravityModifier = 0.4f; } }
                    light = "Venom"; break;
                case Affix.Ironclad:
                    c = new Color(0.75f, 0.78f, 0.85f);
                    e.rig.SetGearTint(new Color(0.55f, 0.57f, 0.62f), 0.65f);
                    break;
                case Affix.Swift:
                    c = new Color(0.85f, 0.85f, 1f);
                    t.localScale *= 0.93f; e.rig.height *= 0.93f;
                    { var ps = Fx.Embers(t, Vector3.up * 0.15f, 0.35f, new Color(0.7f, 0.65f, 0.55f, 0.6f)); if (ps) { var m = ps.main; m.gravityModifier = 0.3f; } }
                    break;
                default: return;
            }
            if (light != null)
            {
                var l = new GameObject("AffixLight").AddComponent<Light>();
                l.transform.SetParent(t, false); l.transform.localPosition = Vector3.up * h * 0.8f;
                l.type = LightType.Point; l.color = c; l.range = 4.5f; l.intensity = 1.6f; l.shadows = LightShadows.None;
            }
        }
    }
}
