using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// What souls buy once the camp upgrades are full: endless small ranks on each upgrade, relics and supplies
    /// at the quartermaster's armory, camp buildings, and wardrobe pieces that otherwise come only from feats.
    /// Everything is kept on this PC (PlayerPrefs). Supplies and the forge reach the host with the loadout.
    /// </summary>
    public static class Shop
    {
        // ------------------------------------------------------------ endless upgrade ranks

        public const int ExtraMax = 50;
        public static bool Endless(Up u) => u != Up.StartingRelic && u != Up.SecondLife;
        public static int Cap(Up u) => UpgradeDef.Get(u).cost.Length + (Endless(u) ? ExtraMax : 0);

        /// <summary>One extra rank is worth this much of a normal level (about +1% of the stat).</summary>
        public static float PerExtra(Up u) => u switch
        {
            Up.Vitality => 0.15f, Up.Swiftness => 0.125f, Up.Endurance => 0.1f,
            Up.Might => 1f / 6f, Up.Focus => 0.125f, Up.Fortune => 0.1f, _ => 0f,
        };

        /// <summary>Ranks → the level the stat formulas use (levels past the last full one count a little each).</summary>
        public static float Power(Up u, int ranks)
        {
            int max = UpgradeDef.Get(u).cost.Length;
            return Mathf.Min(ranks, max) + Mathf.Max(0, ranks - max) * PerExtra(u);
        }

        public static int ExtraCost(Up u, int extra)
        {
            var c = UpgradeDef.Get(u).cost;
            return Mathf.RoundToInt(c[c.Length - 1] * Mathf.Pow(1.12f, extra + 1) / 5f) * 5;
        }

        public static string ExtraDesc(Up u) => u switch
        {
            Up.Vitality => "+1.5 max health", Up.Swiftness => "+0.5% move speed", Up.Endurance => "+1.5 stamina",
            Up.Might => "+1% damage", Up.Focus => "-0.5% cooldowns", Up.Fortune => "+2% souls", _ => "",
        };

        // ------------------------------------------------------------ one-time purchases

        public static bool Owned(string key) => PlayerPrefs.GetInt("buy_" + key, 0) == 1;
        public static bool Buy(string key, int cost)
        {
            if (Owned(key) || Camp.souls < cost) return false;
            Camp.souls -= cost;
            PlayerPrefs.SetInt("buy_" + key, 1);
            Camp.Save();
            Sfx.Ui("heal");
            return true;
        }

        // relics that otherwise wait for their feat
        public static readonly R[] FeatRelics = { R.GlassCrown, R.EchoStone, R.Conductor, R.PhoenixFeather };
        public const int RelicCost = 350;
        public static bool RelicBought(R r) => Owned("relic" + (int)r);

        // wardrobe pieces (field as in Custom.Open: 2 hair, 3 hair colour, 5 dye, 6 finish) and armours
        public static int CosmeticCost(int field) => field switch { 2 => 120, 3 => 80, 5 => 100, _ => 150 };
        public static bool CosmeticBought(int field, int v) => Owned($"c{field}_{v}");
        public static int SkinCost(int skin) => skin == 1 ? 800 : 1500;
        public static bool SkinBought(int skin) => Owned("skin" + skin);

        // ------------------------------------------------------------ buildings

        public static readonly int[] ForgeCost = { 400, 900, 1800 };
        public static int Forge => PlayerPrefs.GetInt("forge", 0);
        public static string ForgeDesc(int lv) => lv switch
        {
            1 => "Start each run with a rare weapon",
            2 => "Start each run with a rare weapon and rare armour",
            _ => "Start each run with an epic weapon and epic armour",
        };
        public static bool BuyForge()
        {
            int lv = Forge; if (lv >= ForgeCost.Length || Camp.souls < ForgeCost[lv]) return false;
            Camp.souls -= ForgeCost[lv]; PlayerPrefs.SetInt("forge", lv + 1); Camp.Save(); Sfx.Ui("heal");
            return true;
        }
        public const int WatchtowerCost = 600, ShrineCost = 500;
        public static bool Watchtower => Owned("watchtower");   // every room on the map from the start of a floor
        public static bool Shrine => Owned("shrine");           // the Dare at the danger stone: one more omen, more souls

        // ------------------------------------------------------------ supplies for the next run (used up when it starts)

        public const int SupplyRelicCost = 180, SupplyRare = 90, SupplyEpic = 220;
        public static int SupplyRelic { get => PlayerPrefs.GetInt("supRelic", -1); set => PlayerPrefs.SetInt("supRelic", value); }
        public static int SupplyWeapon { get => PlayerPrefs.GetInt("supW", 0); set => PlayerPrefs.SetInt("supW", value); }   // 0 none, 1 rare, 2 epic
        public static int SupplyArmour { get => PlayerPrefs.GetInt("supA", 0); set => PlayerPrefs.SetInt("supA", value); }

        public static bool BuySupplyRelic(R r)
        {
            if (Camp.souls < SupplyRelicCost || SupplyRelic == (int)r) return false;
            Camp.souls -= SupplyRelicCost; SupplyRelic = (int)r; Camp.Save(); Sfx.Ui("heal");
            return true;
        }
        /// <summary>slot 0 weapon / 1 armour; value 1 rare, 2 epic.</summary>
        public static bool BuySupplyGear(int slot, int value)
        {
            int cur = slot == 0 ? SupplyWeapon : SupplyArmour;
            int cost = value == 2 ? SupplyEpic : SupplyRare;
            if (cur >= value || Camp.souls < cost) return false;
            Camp.souls -= cost;
            if (slot == 0) SupplyWeapon = value; else SupplyArmour = value;
            Camp.Save(); Sfx.Ui("heal");
            return true;
        }

        /// <summary>The run has started on this PC: the supplies are gone (the host already read them from the loadout).</summary>
        public static void UseSupplies()
        {
            if (AutoTest.Running && !AutoTest.AllowFeats) return;
            SupplyRelic = -1; SupplyWeapon = 0; SupplyArmour = 0; PlayerPrefs.Save();
        }

        /// <summary>The kit a player brings: sent with the loadout (relic 255 = none).</summary>
        public static void WriteKit(Writer w)
        {
            w.U8((byte)(SupplyRelic < 0 ? 255 : SupplyRelic)).U8((byte)SupplyWeapon).U8((byte)SupplyArmour).U8((byte)Forge);
        }
        public static void ReadKit(Reader r, PlayerInfo p)
        {
            p.kitRelic = (byte)r.U8(); p.kitWeapon = (byte)r.U8(); p.kitArmour = (byte)r.U8(); p.forge = (byte)r.U8();
        }
        public static void FillKit(PlayerInfo p)
        {
            p.kitRelic = (byte)(SupplyRelic < 0 ? 255 : SupplyRelic); p.kitWeapon = (byte)SupplyWeapon; p.kitArmour = (byte)SupplyArmour; p.forge = (byte)Forge;
        }

        /// <summary>Host, run start: what the player's forge and supplies give them (rarity, or -1 for nothing).</summary>
        public static int StartRarity(PlayerInfo p, int slot)
        {
            int forge = p.forge >= 3 ? 2 : p.forge >= (slot == 0 ? 1 : 2) ? 1 : 0;   // 1 rare, 2 epic
            int sup = slot == 0 ? p.kitWeapon : p.kitArmour;
            int best = Mathf.Max(forge, sup);
            return best == 0 ? -1 : best == 1 ? (int)Rarity.Rare : (int)Rarity.Epic;
        }
    }
}
