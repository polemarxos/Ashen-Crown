using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Relics found during a run. Effects are checked where they apply (Hero for the owner, Sim on the host).</summary>
    public enum R : byte
    {
        IronHeart, FeatherBoots, SecondWind, Hourglass, VampireFang, ThornedMail, Whetstone, GlassCrown,
        EmberCore, FrostSigil, ThunderRing, Executioner, Bloodlust, LuckyCoin, HeavyHand, WideArc,
        SplitShot, BigBang, ShadowCloak, PhoenixFeather, GuardianAngel, WarBanner, OilPouch, Kindling,
        StoneSkin, SoulHarvest, EchoStone, TinderBox, Conductor, EmberHalo, FrostMantle, Count
    }

    public class RelicDef
    {
        public R id; public string name, desc; public bool combo;
        public static readonly RelicDef[] All =
        {
            new RelicDef { id = R.IronHeart, name = "Iron Heart", desc = "+25 max health" },
            new RelicDef { id = R.FeatherBoots, name = "Feather Boots", desc = "+12% move speed" },
            new RelicDef { id = R.SecondWind, name = "Second Wind", desc = "Dodging costs 35% less stamina" },
            new RelicDef { id = R.Hourglass, name = "Hourglass Shard", desc = "-15% ability cooldowns" },
            new RelicDef { id = R.VampireFang, name = "Vampire Fang", desc = "Basic hits heal you 2" },
            new RelicDef { id = R.ThornedMail, name = "Thorned Mail", desc = "Melee attackers take 40% of the damage back" },
            new RelicDef { id = R.Whetstone, name = "Whetstone", desc = "+25% basic attack damage" },
            new RelicDef { id = R.GlassCrown, name = "Glass Crown", desc = "+35% damage, -20% max health" },
            new RelicDef { id = R.EmberCore, name = "Ember Core", desc = "Basic hits set enemies on fire" },
            new RelicDef { id = R.FrostSigil, name = "Frost Sigil", desc = "Your hits slow enemies for 2 s" },
            new RelicDef { id = R.ThunderRing, name = "Thunder Ring", desc = "Every 5th basic hit chains lightning to 3 enemies" },
            new RelicDef { id = R.Executioner, name = "Executioner's Mark", desc = "+50% damage to enemies under 30% health" },
            new RelicDef { id = R.Bloodlust, name = "Bloodlust", desc = "Kills heal you 6" },
            new RelicDef { id = R.LuckyCoin, name = "Lucky Coin", desc = "+15% critical chance" },
            new RelicDef { id = R.HeavyHand, name = "Heavy Hand", desc = "Your stuns last 50% longer" },
            new RelicDef { id = R.WideArc, name = "Wide Arc", desc = "Melee swings are wider and longer" },
            new RelicDef { id = R.SplitShot, name = "Split Shot", desc = "Bolts and fireballs fire 3 at once" },
            new RelicDef { id = R.BigBang, name = "Big Bang", desc = "Explosions and zones are 30% larger" },
            new RelicDef { id = R.ShadowCloak, name = "Shadow Cloak", desc = "Dodging hides you from enemies for 1 s" },
            new RelicDef { id = R.PhoenixFeather, name = "Phoenix Feather", desc = "Once per floor, a lethal hit leaves you at 30%" },
            new RelicDef { id = R.GuardianAngel, name = "Guardian Angel", desc = "Allies near you take 12% less damage", combo = true },
            new RelicDef { id = R.WarBanner, name = "War Banner", desc = "Allies near you deal 12% more damage", combo = true },
            new RelicDef { id = R.OilPouch, name = "Oil Pouch", desc = "Hits sometimes spill oil (fire makes it explode)", combo = true },
            new RelicDef { id = R.Kindling, name = "Kindling", desc = "+30% fire damage, oil explosions are bigger", combo = true },
            new RelicDef { id = R.StoneSkin, name = "Stone Skin", desc = "Take 12% less damage" },
            new RelicDef { id = R.SoulHarvest, name = "Soul Harvest", desc = "+50% souls this run" },
            new RelicDef { id = R.EchoStone, name = "Echo Stone", desc = "Ultimate cooldown -30%" },
            new RelicDef { id = R.TinderBox, name = "Tinder Box", desc = "Enemies you stun catch fire", combo = true },
            new RelicDef { id = R.Conductor, name = "Conductor", desc = "Stunned enemies take 30% more damage from everyone", combo = true },
            new RelicDef { id = R.EmberHalo, name = "Ember Halo", desc = "A ring of embers circles you: enemies within 3 m catch fire" },
            new RelicDef { id = R.FrostMantle, name = "Frost Mantle", desc = "A cold mist follows you: enemies within 3.5 m are slowed" },
        };
        public static RelicDef Get(R r) => All[(int)r];
    }

    /// <summary>Permanent upgrades bought with souls at the camp (saved on this PC).</summary>
    public enum Up : byte { Vitality, Swiftness, Endurance, Might, Focus, StartingRelic, SecondLife, Fortune, Count }

    public class UpgradeDef
    {
        public Up id; public string name, desc; public int[] cost;
        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef { id = Up.Vitality, name = "Vitality", desc = "+10 max health per level", cost = new[] { 20, 40, 80, 130, 200 } },
            new UpgradeDef { id = Up.Swiftness, name = "Swiftness", desc = "+4% move speed per level", cost = new[] { 30, 70, 140 } },
            new UpgradeDef { id = Up.Endurance, name = "Endurance", desc = "+15 stamina per level", cost = new[] { 25, 60, 120 } },
            new UpgradeDef { id = Up.Might, name = "Might", desc = "+6% damage per level", cost = new[] { 30, 60, 110, 170, 250 } },
            new UpgradeDef { id = Up.Focus, name = "Focus", desc = "-4% ability cooldowns per level", cost = new[] { 30, 60, 110, 170, 250 } },
            new UpgradeDef { id = Up.StartingRelic, name = "Relic Cache", desc = "Start each run with a random relic", cost = new[] { 300 } },
            new UpgradeDef { id = Up.SecondLife, name = "Second Life", desc = "Once per run, rise at 50% health when you fall", cost = new[] { 400 } },
            new UpgradeDef { id = Up.Fortune, name = "Fortune", desc = "+20% souls per level", cost = new[] { 50, 120, 250 } },
        };
        public static UpgradeDef Get(Up u) => All[(int)u];
    }

    public static class Camp
    {
        public static int souls;
        public static int[] level = new int[(int)Up.Count];
        public static int runSouls;
        public static int bestFloor, runs, wins;

        public static void Load()
        {
            souls = PlayerPrefs.GetInt("souls", 0);
            bestFloor = PlayerPrefs.GetInt("bestFloor", 0);
            runs = PlayerPrefs.GetInt("runs", 0);
            wins = PlayerPrefs.GetInt("wins", 0);
            for (int i = 0; i < level.Length; i++) level[i] = Mathf.Clamp(PlayerPrefs.GetInt("up" + i, 0), 0, Shop.Cap((Up)i));
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("souls", souls);
            PlayerPrefs.SetInt("bestFloor", bestFloor);
            PlayerPrefs.SetInt("runs", runs);
            PlayerPrefs.SetInt("wins", wins);
            for (int i = 0; i < level.Length; i++) PlayerPrefs.SetInt("up" + i, level[i]);
            PlayerPrefs.Save();
        }

        public static int Level(Up u) => level[(int)u];
        public static bool Maxed(Up u) => level[(int)u] >= Shop.Cap(u);
        /// <summary>The normal levels are all bought (what's left are the small endless ranks).</summary>
        public static bool Full(Up u) => level[(int)u] >= UpgradeDef.Get(u).cost.Length;
        public static int NextCost(Up u)
        {
            if (Maxed(u)) return 0;
            var c = UpgradeDef.Get(u).cost; int lv = level[(int)u];
            return lv < c.Length ? c[lv] : Shop.ExtraCost(u, lv - c.Length);
        }

        public static bool Buy(Up u)
        {
            if (Maxed(u) || souls < NextCost(u)) return false;
            souls -= NextCost(u);
            level[(int)u]++;
            Save();
            return true;
        }

        /// <summary>Souls for a kill (each player gains them on their own PC).</summary>
        public static void Gain(int amount, PlayerInfo me)
        {
            float mul = 1f + 0.2f * Shop.Power(Up.Fortune, Level(Up.Fortune));
            if (me != null && me.Has(R.SoulHarvest)) mul += 0.5f;
            if (me != null && me.gear[1].valid && me.gear[1].A == AMod.Gilded) mul += 0.25f;
            mul *= Difficulty.Reward;
            if (Game.I != null && Game.I.area >= Area.Citadel && Game.I.state == GameState.Play) mul *= 2f;   // Act 2 pays double
            int n = Mathf.Max(1, Mathf.RoundToInt(amount * mul));
            runSouls += n;
            souls += n;
            if (runSouls >= 300) Feats.Award(Feat.Hoarder);
        }

        public static int KillSouls(EnemyType t) => t switch
        {
            EnemyType.AshenKing => 60,
            EnemyType.Brute or EnemyType.Golem => 5,
            EnemyType.Cultist or EnemyType.Wraith or EnemyType.Wretch or EnemyType.SkeletonArcher or EnemyType.Soldier => 2,
            EnemyType.Thief => 45, EnemyType.Mimic => 25,
            EnemyType.EmberCrown => 150, EnemyType.Legionnaire => 4, EnemyType.Damned => 2,
            _ => EnemyDef.Get(t).boss ? 40 : 1,
        };

        /// <summary>Spend souls during a run (the wandering merchant).</summary>
        public static bool Spend(int amount)
        {
            if (souls < amount) return false;
            souls -= amount;
            Save();
            return true;
        }
    }
}
