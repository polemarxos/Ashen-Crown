using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum SkillKind : byte { Stat, Upgrade, Passive, Swap }

    /// <summary>
    /// One node of a class skill tree. Three branches of four tiers: a stat boost (3 ranks), an ability upgrade
    /// (2 ranks), a passive (grants a relic at the start of every run) and a capstone that swaps an ability for a
    /// different one. A node needs one rank in the node above it.
    /// </summary>
    public class SkillNode
    {
        public string name, desc;
        public int branch, tier, max = 1;
        public SkillKind kind;
        // stat boosts, per rank
        public float hp, dmg, cdr, stamina, speed, armor;
        // ability upgrade: which slot (0 basic, 1-4) and per-rank multipliers
        public int slot = -1;
        public float abDmg, abRadius, abDur, abCd, abRange, abStun;
        // passive
        public R relic = R.Count;
        // swap: replaces the ability in `slot`
        public AbilityDef swap;
    }

    /// <summary>Per-class XP, levels and skill trees. XP comes at the end of a run (floors cleared, win bonus).</summary>
    public static class Skills
    {
        public const int Nodes = 12;
        public static readonly string[] Branches = { "Might", "Bulwark", "Mastery" };
        static readonly int[] xp = new int[4];
        static readonly byte[][] ranks = { new byte[Nodes], new byte[Nodes], new byte[Nodes], new byte[Nodes] };

        // ------------------------------------------------------------ the trees

        static SkillNode Stat(int b, string n, string d) => new SkillNode { branch = b, tier = 0, max = 3, kind = SkillKind.Stat, name = n, desc = d };
        static SkillNode Up(int b, string n, string d, int slot) => new SkillNode { branch = b, tier = 1, max = 2, kind = SkillKind.Upgrade, name = n, desc = d, slot = slot };
        static SkillNode Pas(int b, string n, R r) => new SkillNode { branch = b, tier = 2, kind = SkillKind.Passive, name = n, relic = r, desc = "Start every run with " + RelicDef.Get(r).name + ": " + RelicDef.Get(r).desc };
        static SkillNode Swap(int b, string n, int slot, AbilityDef ab) => new SkillNode { branch = b, tier = 3, kind = SkillKind.Swap, name = n, slot = slot, swap = ab, desc = $"Replaces {{0}} with {ab.name}: {ab.desc}" };

        public static readonly SkillNode[][] Trees =
        {
            // Knight
            new[]
            {
                new SkillNode { branch = 0, tier = 0, max = 3, name = "Heavy Blows", desc = "+5% damage per rank", dmg = 0.05f },
                Up(0, "Crushing Judgement", "Judgement: +20% damage and +15% radius per rank", 4).With(n => { n.abDmg = 0.2f; n.abRadius = 0.15f; }),
                Pas(0, "Executioner", R.Executioner),
                Swap(0, "Ground Breaker", 1, new AbilityDef { name = "Ground Breaker", desc = "Smash the ground in front of you: damage and stun around you.", fx = Eff.Slam, cooldown = 7, damage = 30, radius = 3.6f, stun = 1.2f, anim = "Sword_GroundPound", fullBody = true, lockTime = 0.5f }),
                new SkillNode { branch = 1, tier = 0, max = 3, name = "Bulwark", desc = "+15 max health per rank", hp = 15 },
                Up(1, "Unbreakable Guard", "Guard and Taunt last 25% longer per rank", 3).With(n => { n.abDur = 0.25f; }),
                Pas(1, "Thorns", R.ThornedMail),
                Swap(1, "Rallying Cry", 2, new AbilityDef { name = "Rallying Cry", desc = "Heal yourself and allies around you.", fx = Eff.Heal, cooldown = 16, damage = 40, radius = 8, anim = "Shield_OneShot" }),
                new SkillNode { branch = 2, tier = 0, max = 3, name = "Discipline", desc = "-5% ability cooldowns per rank", cdr = 0.05f },
                Up(2, "Shield Charge", "Shield Bash: +25% distance and +20% stun per rank", 1).With(n => { n.abRange = 0.25f; n.abStun = 0.2f; }),
                Pas(2, "Heavy Hand", R.HeavyHand),
                Swap(2, "Holy Hammer", 0, new AbilityDef { name = "Holy Hammer", desc = "Slower, wider swings that set enemies alight.", fx = Eff.Cone, cooldown = 0.95f, damage = 24, range = 3.1f, radius = 130, fire = true, anims = new[] { "Sword_Heavy_A", "Sword_Heavy_B", "Sword_Heavy_C" } }),
            },
            // Pyromancer
            new[]
            {
                new SkillNode { branch = 0, tier = 0, max = 3, name = "Searing Heat", desc = "+6% damage per rank", dmg = 0.06f },
                Up(0, "Greater Fireball", "Fireball: +20% damage and +15% blast per rank", 1).With(n => { n.abDmg = 0.2f; n.abRadius = 0.15f; }),
                Pas(0, "Kindling", R.Kindling),
                Swap(0, "Fire Nova", 3, new AbilityDef { name = "Fire Nova", desc = "A ring of fire bursts out around you and stuns.", fx = Eff.Slam, cooldown = 8, damage = 30, radius = 4.5f, stun = 0.6f, fire = true, anim = "Spell_Simple_Shoot", lockTime = 0.25f }),
                new SkillNode { branch = 1, tier = 0, max = 3, name = "Ember Skin", desc = "+12 max health per rank", hp = 12 },
                Up(1, "Lasting Flames", "Burning Ground: +30% duration and +15% size per rank", 2).With(n => { n.abDur = 0.3f; n.abRadius = 0.15f; }),
                Pas(1, "Phoenix", R.PhoenixFeather),
                Swap(1, "Flame Wall", 2, new AbilityDef { name = "Flame Wall", desc = "A huge sheet of fire at the target for 7 s.", fx = Eff.BurnZone, cooldown = 16, damage = 14, range = 16, radius = 5f, duration = 7, fire = true, anim = "OverhandThrow" }),
                new SkillNode { branch = 2, tier = 0, max = 3, name = "Arcane Focus", desc = "-5% ability cooldowns per rank", cdr = 0.05f },
                Up(2, "Starfall", "Meteor: +25% damage and +10% radius per rank", 4).With(n => { n.abDmg = 0.25f; n.abRadius = 0.1f; }),
                Pas(2, "Split Shot", R.SplitShot),
                Swap(2, "Flame Lance", 0, new AbilityDef { name = "Flame Lance", desc = "Slower bolts that hit much harder.", fx = Eff.Bolt, cooldown = 0.85f, damage = 24, range = 30, radius = 0.6f, fire = true, anim = "Spell_Simple_Shoot", lockTime = 0.3f }),
            },
            // Rogue
            new[]
            {
                new SkillNode { branch = 0, tier = 0, max = 3, name = "Sharpened Edges", desc = "+6% damage per rank", dmg = 0.06f },
                Up(0, "Bloom of Blades", "Death Blossom: +20% damage and +15% radius per rank", 4).With(n => { n.abDmg = 0.2f; n.abRadius = 0.15f; }),
                Pas(0, "Vampire Fang", R.VampireFang),
                Swap(0, "Throwing Knife", 1, new AbilityDef { name = "Throwing Knife", desc = "Throw a heavy knife at range.", fx = Eff.Bolt, cooldown = 5, damage = 26, range = 18, radius = 0.45f, anim = "OverhandThrow" }),
                new SkillNode { branch = 1, tier = 0, max = 3, name = "Nimble", desc = "+4% move speed and +10 stamina per rank", speed = 0.04f, stamina = 10 },
                Up(1, "Long Shadows", "Vanish lasts 30% longer per rank", 3).With(n => { n.abDur = 0.3f; }),
                Pas(1, "Shadow Cloak", R.ShadowCloak),
                Swap(1, "Tar Trap", 2, new AbilityDef { name = "Tar Trap", desc = "Spill tar at your feet: enemies are slowed, fire makes it explode.", fx = Eff.OilZone, cooldown = 9, damage = 50, range = 0, radius = 4.5f, duration = 6, anim = "OverhandThrow" }),
                new SkillNode { branch = 2, tier = 0, max = 3, name = "Quick Hands", desc = "-5% ability cooldowns per rank", cdr = 0.05f },
                Up(2, "Volatile Oil", "Oil Flask: +25% explosion damage and +15% size per rank", 2).With(n => { n.abDmg = 0.25f; n.abRadius = 0.15f; }),
                Pas(2, "Oil Pouch", R.OilPouch),
                Swap(2, "Twin Fangs", 0, new AbilityDef { name = "Twin Fangs", desc = "Faster, narrower stabs.", fx = Eff.Cone, cooldown = 0.32f, damage = 9, range = 2.2f, radius = 70, anim = "Punch_Jab", anims = new[] { "Sword_Light_A", "Sword_Light_B", "Sword_Light_C", "Sword_Light_D" }, lockTime = 0.2f }),
            },
            // Warden
            new[]
            {
                new SkillNode { branch = 0, tier = 0, max = 3, name = "Zeal", desc = "+5% damage per rank", dmg = 0.05f },
                Up(0, "Iron Chain", "Chain Hook: +25% damage and +20% stun per rank", 3).With(n => { n.abDmg = 0.25f; n.abStun = 0.2f; }),
                Pas(0, "Conductor", R.Conductor),
                Swap(0, "Holy Bolt", 3, new AbilityDef { name = "Holy Bolt", desc = "A bolt of holy light at range.", fx = Eff.Bolt, cooldown = 6, damage = 34, range = 22, radius = 0.6f, anim = "Spell_Simple_Shoot" }),
                new SkillNode { branch = 1, tier = 0, max = 3, name = "Steadfast", desc = "+14 max health and 3% less damage taken per rank", hp = 14, armor = 0.03f },
                Up(1, "Bastion", "Ward: +25% duration and +15% size per rank", 2).With(n => { n.abDur = 0.25f; n.abRadius = 0.15f; }),
                Pas(1, "Guardian Angel", R.GuardianAngel),
                Swap(1, "Hallowed Ground", 4, new AbilityDef { name = "Hallowed Ground", desc = "A wider, longer Sanctuary.", fx = Eff.Sanctuary, cooldown = 60, damage = 14, radius = 12, duration = 9, anim = "Spell_Simple_Shoot", lockTime = 0.6f }),
                new SkillNode { branch = 2, tier = 0, max = 3, name = "Devotion", desc = "-5% ability cooldowns per rank", cdr = 0.05f },
                Up(2, "Radiance", "Mending Light: +25% healing and +15% radius per rank", 1).With(n => { n.abDmg = 0.25f; n.abRadius = 0.15f; }),
                Pas(2, "War Banner", R.WarBanner),
                Swap(2, "Great Axe", 0, new AbilityDef { name = "Great Axe", desc = "Heavier, wider axe swings.", fx = Eff.Cone, cooldown = 0.95f, damage = 23, range = 3.0f, radius = 130, anims = new[] { "Sword_Heavy_A", "Sword_Heavy_B" } }),
            },
        };

        static SkillNode With(this SkillNode n, System.Action<SkillNode> a) { a(n); return n; }

        public static SkillNode[] Tree(HeroClass c) => Trees[(int)c];

        // ------------------------------------------------------------ levels and XP

        /// <summary>XP needed to go from level L to L+1.</summary>
        public static int ToNext(int level) => 200 + 100 * level;

        public static int Level(HeroClass c, out int into, out int need)
        {
            int left = xp[(int)c], lv = 0;
            while (left >= ToNext(lv)) { left -= ToNext(lv); lv++; }
            into = left; need = ToNext(lv);
            return lv;
        }
        public static int Level(HeroClass c) => Level(c, out _, out _);
        public static int Spent(HeroClass c) { int n = 0; foreach (var r in ranks[(int)c]) n += r; return n; }
        public static int Points(HeroClass c) => Level(c) - Spent(c);
        public static byte[] Ranks(HeroClass c) => ranks[(int)c];
        public static int Rank(HeroClass c, int node) => ranks[(int)c][node];

        public static bool CanBuy(HeroClass c, int node)
        {
            var n = Tree(c)[node];
            if (ranks[(int)c][node] >= n.max || Points(c) <= 0) return false;
            if (n.tier == 0) return true;
            return ranks[(int)c][node - 1] > 0;   // nodes are listed branch by branch, tier by tier
        }

        public static bool Buy(HeroClass c, int node)
        {
            if (!CanBuy(c, node)) return false;
            ranks[(int)c][node]++;
            Save();
            return true;
        }

        public static void Reset(HeroClass c)
        {
            for (int i = 0; i < Nodes; i++) ranks[(int)c][i] = 0;
            Save();
        }

        /// <summary>XP for a finished run: each floor cleared, plus a bonus for breaking the crown.</summary>
        public static int RunXp(int floorsCleared, bool won)
        {
            int x = 0;
            for (int f = 0; f < floorsCleared; f++) x += 120 + 40 * f;
            if (won) x += 600;
            return x;
        }

        public static int lastGain, lastLevelsUp;

        public static void Gain(HeroClass c, int amount)
        {
            int before = Level(c);
            xp[(int)c] += amount;
            lastGain = amount;
            lastLevelsUp = Level(c) - before;
            Save();
        }

        public static void Load()
        {
            for (int c = 0; c < 4; c++)
            {
                xp[c] = PlayerPrefs.GetInt("xp" + c, 0);
                for (int i = 0; i < Nodes; i++) ranks[c][i] = (byte)Mathf.Clamp(PlayerPrefs.GetInt($"sk{c}_{i}", 0), 0, Trees[c][i].max);
            }
        }

        public static void Save()
        {
            for (int c = 0; c < 4; c++)
            {
                PlayerPrefs.SetInt("xp" + c, xp[c]);
                for (int i = 0; i < Nodes; i++) PlayerPrefs.SetInt($"sk{c}_{i}", ranks[c][i]);
            }
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------ effects (from a player's ranks)

        public static float Sum(PlayerInfo p, System.Func<SkillNode, float> f)
        {
            var tree = Tree(p.cls); var rk = p.SkillRanks;
            float s = 0;
            for (int i = 0; i < Nodes; i++) if (rk[i] > 0) s += f(tree[i]) * rk[i];
            return s;
        }

        /// <summary>The ability in a slot after swaps and upgrades from this player's tree.</summary>
        public static AbilityDef Ability(PlayerInfo p, AbilityDef baseAb, int slot)
        {
            var tree = Tree(p.cls); var rk = p.SkillRanks;
            AbilityDef ab = baseAb;
            for (int i = 0; i < Nodes; i++)
                if (rk[i] > 0 && tree[i].kind == SkillKind.Swap && tree[i].slot == slot) ab = tree[i].swap;
            float dmg = 0, rad = 0, dur = 0, cd = 0, rng = 0, stun = 0;
            for (int i = 0; i < Nodes; i++)
            {
                var n = tree[i];
                if (rk[i] == 0 || n.kind != SkillKind.Upgrade) continue;
                // "Guard and Taunt" style upgrades touch slots 2 and 3 for the knight
                bool hit = n.slot == slot || (p.cls == HeroClass.Knight && n.name == "Unbreakable Guard" && slot == 2);
                if (!hit) continue;
                dmg += n.abDmg * rk[i]; rad += n.abRadius * rk[i]; dur += n.abDur * rk[i]; cd += n.abCd * rk[i]; rng += n.abRange * rk[i]; stun += n.abStun * rk[i];
            }
            if (dmg == 0 && rad == 0 && dur == 0 && cd == 0 && rng == 0 && stun == 0) return ab;
            var m = ab.Clone();
            m.damage *= 1 + dmg; m.radius *= ab.fx == Eff.Cone ? 1 : 1 + rad; m.duration *= 1 + dur;
            m.cooldown *= 1 - cd; m.range *= 1 + rng; m.stun *= 1 + stun;
            return m;
        }

        /// <summary>Relics a player's passives give at the start of a run.</summary>
        public static IEnumerable<R> Passives(PlayerInfo p)
        {
            var tree = Tree(p.cls);
            for (int i = 0; i < Nodes; i++) if (p.SkillRanks[i] > 0 && tree[i].kind == SkillKind.Passive) yield return tree[i].relic;
        }

        /// <summary>Text for a node: its description with the replaced ability's name filled in.</summary>
        public static string Describe(HeroClass c, SkillNode n)
        {
            if (n.kind != SkillKind.Swap) return n.desc;
            var def = ClassDef.Get(c);
            var old = n.slot == 0 ? def.basic : def.abilities[n.slot - 1];
            return string.Format(n.desc, old.name);
        }
    }
}
