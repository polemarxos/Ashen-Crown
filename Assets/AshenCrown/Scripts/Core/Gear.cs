using UnityEngine;

namespace AshenCrown
{
    public enum GearSlot : byte { Weapon, Armor }
    public enum WMod : byte { Plain, Flame, Frost, Storm, Blood, Ashen, Venom, Radiant, Count }
    public enum AMod : byte { Plain, Spiked, Gilded, Shadow, Warded, Bone, Molten, Frostforged, Count }
    public enum Rarity : byte { Common, Rare, Epic, Legendary }

    /// <summary>One piece of equipment. Weapons and armour change both stats and how the character looks.</summary>
    public struct Gear
    {
        public GearSlot slot;
        public byte mod;
        public Rarity rarity;
        public bool valid;

        public static Gear Weapon(WMod m, Rarity r) => new Gear { slot = GearSlot.Weapon, mod = (byte)m, rarity = r, valid = true };
        public static Gear Armour(AMod m, Rarity r) => new Gear { slot = GearSlot.Armor, mod = (byte)m, rarity = r, valid = true };

        public WMod W => (WMod)mod;
        public AMod A => (AMod)mod;

        // ---- numbers
        public float DamageBonus => slot == GearSlot.Weapon ? new[] { 0.05f, 0.12f, 0.2f, 0.3f }[(int)rarity] : 0f;
        public int HealthBonus => slot == GearSlot.Armor ? new[] { 10, 20, 35, 50 }[(int)rarity] : 0;
        public float DamageTaken => slot == GearSlot.Armor ? (1f - new[] { 0f, 0.03f, 0.06f, 0.1f }[(int)rarity]) * (A == AMod.Warded ? 0.92f : 1f) : 1f;
        public float Power => 1f + 0.5f * (int)rarity;      // scales the special effect

        public static Color RarityColor(Rarity r) => r switch
        {
            Rarity.Rare => new Color(0.4f, 0.65f, 1f),
            Rarity.Epic => new Color(0.75f, 0.45f, 1f),
            Rarity.Legendary => new Color(1f, 0.7f, 0.25f),
            _ => new Color(0.85f, 0.85f, 0.85f),
        };

        public string Name(HeroClass c)
        {
            string r = rarity.ToString();
            if (slot == GearSlot.Weapon)
            {
                string b = c switch { HeroClass.Knight => "Mace", HeroClass.Pyromancer => "Flame Focus", HeroClass.Rogue => "Daggers", _ => "Axe" };
                string m = W switch { WMod.Flame => "Flaming", WMod.Frost => "Frostbitten", WMod.Storm => "Stormcaller's", WMod.Blood => "Bloodthirsty", WMod.Ashen => "Ashen", WMod.Venom => "Venomous", WMod.Radiant => "Radiant", _ => "Fine" };
                return $"{r} {m} {b}";
            }
            else
            {
                string b = c switch { HeroClass.Pyromancer => "Robes", HeroClass.Rogue => "Leathers", _ => "Plate" };
                string m = A switch { AMod.Spiked => "Spiked", AMod.Gilded => "Gilded", AMod.Shadow => "Shadow", AMod.Warded => "Warded", AMod.Bone => "Bone", AMod.Molten => "Molten", AMod.Frostforged => "Frostforged", _ => "Sturdy" };
                return $"{r} {m} {b}";
            }
        }

        public string Describe()
        {
            if (slot == GearSlot.Weapon)
            {
                string fx = W switch
                {
                    WMod.Flame => "hits set enemies on fire",
                    WMod.Frost => "hits slow enemies",
                    WMod.Storm => $"{Mathf.RoundToInt(12 * Power)}% chance to chain lightning",
                    WMod.Blood => $"basic hits heal {Mathf.RoundToInt(1 + Power)}",
                    WMod.Ashen => $"+{Mathf.RoundToInt(6 * Power)}% critical chance",
                    WMod.Venom => $"+{Mathf.RoundToInt(20 * Power)}% damage to burning, slowed or stunned enemies",
                    WMod.Radiant => $"kills heal you and allies near you {Mathf.RoundToInt(3 + 2 * Power)}",
                    _ => "a well-made weapon",
                };
                return $"+{Mathf.RoundToInt(DamageBonus * 100)}% damage, {fx}";
            }
            string a = A switch
            {
                AMod.Spiked => "melee attackers take 15% back",
                AMod.Gilded => "+25% souls",
                AMod.Shadow => "+8% move speed",
                AMod.Warded => "8% less damage",
                AMod.Bone => "kills heal you 4",
                AMod.Molten => "melee attackers catch fire",
                AMod.Frostforged => "melee attackers are slowed",
                _ => "solid protection",
            };
            float dr = (1f - DamageTaken) * 100f;
            return $"+{HealthBonus} health" + (dr >= 1 ? $", {Mathf.RoundToInt(dr)}% less damage" : "") + $", {a}";
        }

        public static Gear Random(GearSlot slot, int floor)
        {
            float roll = UnityEngine.Random.value + floor * 0.12f;
            var r = roll > 1.05f ? Rarity.Legendary : roll > 0.8f ? Rarity.Epic : roll > 0.45f ? Rarity.Rare : Rarity.Common;
            if (slot == GearSlot.Weapon) return Weapon((WMod)UnityEngine.Random.Range(0, (int)WMod.Count), r);
            return Armour((AMod)UnityEngine.Random.Range(0, (int)AMod.Count), r);
        }

        /// <summary>Souls a piece fetches when the run ends.</summary>
        public int Value => valid ? new[] { 6, 14, 28, 50 }[(int)rarity] : 0;

        public void Write(Writer w) => w.U8((byte)slot).U8(mod).U8((byte)rarity);
        public static Gear Read(Reader r) => new Gear { slot = (GearSlot)r.U8(), mod = (byte)r.U8(), rarity = (Rarity)r.U8(), valid = true };

        public static Color WeaponGlow(WMod m) => m switch
        {
            WMod.Flame => new Color(1f, 0.45f, 0.12f),
            WMod.Frost => new Color(0.55f, 0.8f, 1f),
            WMod.Storm => new Color(0.75f, 0.7f, 1f),
            WMod.Blood => new Color(0.9f, 0.08f, 0.08f),
            WMod.Ashen => new Color(0.8f, 0.75f, 0.7f),
            WMod.Venom => new Color(0.4f, 0.95f, 0.3f),
            WMod.Radiant => new Color(1f, 0.92f, 0.6f),
            _ => Color.clear,
        };
    }
}
