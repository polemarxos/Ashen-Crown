using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    // ================================================================ difficulty

    public enum Diff : byte { Easy, Normal, Hard }

    /// <summary>
    /// How hard the run is (the host's choice in co-op). Hard wins open Torment tiers, each a little harder
    /// and better paid. Enemy health and damage scale on the host; souls and XP scale for everyone.
    /// </summary>
    public static class Difficulty
    {
        public static Diff level = Diff.Normal;
        public static int torment;               // 0 = none; only on Hard
        public static int tormentUnlocked;       // highest tier you may pick (one more per Hard win at the top tier)
        public static bool dare;                 // the camp shrine's Dare: one more omen, +15% souls (Torment only)
        /// <summary>Torment tier with the Dare in the top bit, as sent and saved.</summary>
        public static byte TormentByte => (byte)(torment | (dare ? 0x80 : 0));
        public static void SetTormentByte(int b) { torment = b & 0x7f; dare = (b & 0x80) != 0; }
        public const int MaxTorment = 10;

        public static float EnemyHp => (level == Diff.Easy ? 0.72f : level == Diff.Hard ? 1.3f : 1f) * (1f + 0.15f * T);
        public static float EnemyDmg => (level == Diff.Easy ? 0.65f : level == Diff.Hard ? 1.25f : 1f) * (1f + 0.1f * T);
        public static float Reward => (level == Diff.Easy ? 0.75f : level == Diff.Hard ? 1.3f : 1f) * (1f + 0.15f * T) * Omens.RewardMul;
        public static float EnemySpeed => (level == Diff.Hard ? 1.05f + 0.01f * T : 1f) * Omens.EnemySpeed;
        static int T => level == Diff.Hard ? torment : 0;

        public static string Name => level == Diff.Hard && torment > 0 ? $"Torment {Roman(torment)}" : level.ToString();
        public static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", _ => "X" };
        public static string Describe => level switch
        {
            Diff.Easy => "Enemies have less health and hit softer. Fewer souls.",
            Diff.Hard when torment > 0 => $"Hard, plus {15 * torment}% enemy health, {10 * torment}% damage, and {Omens.CountFor(torment)} random omen{(Omens.CountFor(torment) > 1 ? "s" : "")} (+10% souls each). Bosses drop a legendary for everyone.",
            Diff.Hard => "Tougher, faster enemies that hit harder. +30% souls and XP. Winning opens Torment.",
            _ => "The intended challenge.",
        };

        public static void Load()
        {
            level = (Diff)Mathf.Clamp(PlayerPrefs.GetInt("diff", 1), 0, 2);
            tormentUnlocked = Mathf.Clamp(PlayerPrefs.GetInt("tormentMax", 0), 0, MaxTorment);
            torment = Mathf.Clamp(PlayerPrefs.GetInt("torment", 0), 0, tormentUnlocked);
            dare = PlayerPrefs.GetInt("dare", 0) == 1;
        }
        public static void Save()
        {
            PlayerPrefs.SetInt("diff", (int)level); PlayerPrefs.SetInt("torment", torment); PlayerPrefs.SetInt("tormentMax", tormentUnlocked); PlayerPrefs.SetInt("dare", dare ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>A win on Hard at the highest open tier opens the next.</summary>
        public static void OnWin()
        {
            if (level == Diff.Hard && torment >= tormentUnlocked && tormentUnlocked < MaxTorment) { tormentUnlocked++; Save(); }
        }
    }

    // ================================================================ run summary

    public static class RunStats
    {
        public static float time, damageDealt, damageTaken, bestHit;
        public static int kills, bossKills, eliteKills, parries, perfectDodges, envKills, falls, relics, roomsUntouched;
        public static string bestHitOn = "";
        public static bool hurtThisRoom;

        public static void Reset()
        {
            time = damageDealt = damageTaken = bestHit = 0;
            kills = bossKills = eliteKills = parries = perfectDodges = envKills = falls = relics = roomsUntouched = 0;
            bestHitOn = ""; hurtThisRoom = false;
        }

        public static string Clock(float t) { int s = Mathf.FloorToInt(t); return $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}".TrimStart('0', ':'); }
    }

    // ================================================================ feats (achievements) and what they unlock

    public enum Feat : byte
    {
        FirstBlood, Slayer, Butcher, CrownBreaker, Veteran, Tormented, Untouchable, SteelNerves, Ghost, Bossbane,
        Gravedigger, Hoarder, Collector, Scholar, Naturalist, SmithsFriend, MasterOfArms, ThiefCatcher, Swift, Companions, MimicHunter, Ascendant, Count
    }

    public class FeatDef
    {
        public Feat id; public string name, desc, reward; public int goal = 1;
        public string counter;   // shared lifetime counter this feat watches (null = awarded directly)
        public static readonly FeatDef[] All =
        {
            new FeatDef { id = Feat.FirstBlood, name = "First Blood", desc = "Kill an enemy.", reward = "Hair colour: Auburn", counter = "kills", goal = 1 },
            new FeatDef { id = Feat.Slayer, name = "Slayer", desc = "Kill 250 enemies.", reward = "Second hero armour + outfit dye: Crimson", counter = "kills", goal = 250 },
            new FeatDef { id = Feat.Butcher, name = "Butcher", desc = "Kill 1000 enemies.", reward = "Weapon finish: Bloodied", counter = "kills", goal = 1000 },
            new FeatDef { id = Feat.CrownBreaker, name = "Crown Breaker", desc = "Break the Ashen Crown (win a run).", reward = "Third hero armour + weapon finish: Gilded" },
            new FeatDef { id = Feat.Veteran, name = "Veteran", desc = "Win a run on Hard.", reward = "Outfit dye: Royal" },
            new FeatDef { id = Feat.Tormented, name = "Tormented", desc = "Win a run on Torment III or higher.", reward = "Weapon finish: Ashen" },
            new FeatDef { id = Feat.Untouchable, name = "Untouchable", desc = "Clear a fight without taking a hit.", reward = "Relic in the pool: Glass Crown" },
            new FeatDef { id = Feat.SteelNerves, name = "Steel Nerves", desc = "Parry 25 attacks.", reward = "Weapon finish: Frost", counter = "parries", goal = 25 },
            new FeatDef { id = Feat.Ghost, name = "Ghost", desc = "Dodge perfectly 25 times.", reward = "Outfit dye: Black", counter = "pdodges", goal = 25 },
            new FeatDef { id = Feat.Bossbane, name = "Bossbane", desc = "Defeat 10 bosses.", reward = "Relic in the pool: Echo Stone", counter = "bosses", goal = 10 },
            new FeatDef { id = Feat.Gravedigger, name = "Gravedigger", desc = "Knock 20 enemies into lava, spikes or bog.", reward = "Weapon finish: Ember", counter = "envkills", goal = 20 },
            new FeatDef { id = Feat.Hoarder, name = "Hoarder", desc = "Gather 300 souls in one run.", reward = "Relic in the pool: Conductor" },
            new FeatDef { id = Feat.Collector, name = "Collector", desc = "Hold 8 relics in one run.", reward = "Relic in the pool: Phoenix Feather" },
            new FeatDef { id = Feat.Scholar, name = "Scholar", desc = "Read 6 lore pages.", reward = "Hair colour: White", counter = "lore", goal = 6 },
            new FeatDef { id = Feat.Naturalist, name = "Naturalist", desc = "Meet 15 kinds of enemy.", reward = "Hair colour: Grey", counter = "species", goal = 15 },
            new FeatDef { id = Feat.SmithsFriend, name = "Smith's Friend", desc = "Improve gear at the blacksmith 5 times.", reward = "Weapon finish: Storm", counter = "smith", goal = 5 },
            new FeatDef { id = Feat.MasterOfArms, name = "Master of Arms", desc = "Bring a hero to level 5.", reward = "Hair: Long" },
            new FeatDef { id = Feat.ThiefCatcher, name = "Thief Catcher", desc = "Catch the treasure thief.", reward = "Hair: Buns" },
            new FeatDef { id = Feat.Swift, name = "Swift", desc = "Win a run in under 35 minutes.", reward = "Outfit dye: Gold" },
            new FeatDef { id = Feat.Companions, name = "Companions", desc = "Finish a floor in co-op.", reward = "Outfit dye: Forest" },
            new FeatDef { id = Feat.MimicHunter, name = "Mimic Hunter", desc = "Slay a mimic.", reward = "Weapon finish: Bone" },
            new FeatDef { id = Feat.Ascendant, name = "Ascendant", desc = "Destroy the Ember Crown (finish Act II).", reward = "1000 souls" },
        };
        public static FeatDef Get(Feat f) => All[(int)f];
    }

    public static class Feats
    {
        static readonly bool[] got = new bool[(int)Feat.Count];
        static readonly Dictionary<string, int> counters = new Dictionary<string, int>();
        public static readonly Queue<Feat> toasts = new Queue<Feat>();
        static bool loaded;

        public static bool Has(Feat f) { Load(); return got[(int)f]; }
        public static int Count { get { Load(); int n = 0; foreach (var b in got) if (b) n++; return n; } }
        public static int Counter(string c) { Load(); return counters.TryGetValue(c, out var v) ? v : 0; }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            for (int i = 0; i < got.Length; i++) got[i] = PlayerPrefs.GetInt("feat" + i, 0) == 1;
            foreach (var c in new[] { "kills", "parries", "pdodges", "bosses", "envkills", "lore", "species", "smith" }) counters[c] = PlayerPrefs.GetInt("cnt_" + c, 0);
        }

        public static void Award(Feat f)
        {
            Load();
            if (got[(int)f] || AutoTest.Running && !AutoTest.AllowFeats) return;
            got[(int)f] = true;
            PlayerPrefs.SetInt("feat" + (int)f, 1); PlayerPrefs.Save();
            toasts.Enqueue(f);
            Sfx.Ui("chime");
        }

        /// <summary>Add to a lifetime counter and award the feats watching it.</summary>
        public static void Add(string counter, int n = 1)
        {
            Load();
            counters.TryGetValue(counter, out var v);
            v += n; counters[counter] = v;
            PlayerPrefs.SetInt("cnt_" + counter, v);
            foreach (var d in FeatDef.All) if (d.counter == counter && v >= d.goal) Award(d.id);
        }
        public static void Set(string counter, int v)
        {
            Load();
            counters[counter] = v; PlayerPrefs.SetInt("cnt_" + counter, v);
            foreach (var d in FeatDef.All) if (d.counter == counter && v >= d.goal) Award(d.id);
        }

        /// <summary>Relics that only drop once their feat is earned.</summary>
        public static bool RelicOpen(R r) => r switch
        {
            R.GlassCrown => Has(Feat.Untouchable), R.EchoStone => Has(Feat.Bossbane),
            R.Conductor => Has(Feat.Hoarder), R.PhoenixFeather => Has(Feat.Collector),
            _ => true,
        } || Shop.RelicBought(r);
    }

    // ================================================================ bestiary and lore

    public static class Bestiary
    {
        static readonly int[] kills = new int[(int)EnemyType.Count];
        static readonly bool[] seen = new bool[(int)EnemyType.Count];
        static bool loaded;

        static void Load()
        {
            if (loaded) return; loaded = true;
            for (int i = 0; i < kills.Length; i++) { kills[i] = PlayerPrefs.GetInt("bk" + i, 0); seen[i] = PlayerPrefs.GetInt("bs" + i, 0) == 1; }
        }
        public static bool Seen(EnemyType t) { Load(); return seen[(int)t]; }
        public static int Kills(EnemyType t) { Load(); return kills[(int)t]; }
        public static int SeenCount { get { Load(); int n = 0; foreach (var s in seen) if (s) n++; return n; } }

        public static void Meet(EnemyType t)
        {
            Load();
            if (seen[(int)t]) return;
            seen[(int)t] = true; PlayerPrefs.SetInt("bs" + (int)t, 1);
            Feats.Set("species", SeenCount);
            if (Game.I && Game.I.state == GameState.Play && !AutoTest.Running) Game.I.hud.Toast("New in the bestiary: " + EnemyDef.Get(t).name);
        }
        public static void Kill(EnemyType t) { Load(); Meet(t); kills[(int)t]++; PlayerPrefs.SetInt("bk" + (int)t, kills[(int)t]); }

        public static string Lore(EnemyType t) => t switch
        {
            EnemyType.Hollow => "Castle guards who swore to hold the walls forever. The crown took them at their word.",
            EnemyType.Ghoul => "Fast, hungry and once human. They hunt by the smell of fresh blood and the sound of breath.",
            EnemyType.Cultist => "Ash priests who pray to the king's fire. Their bolts burn on long after they land.",
            EnemyType.Brute => "Executioners grown huge on the ash. Slow to swing, but one blow can end a careless hero.",
            EnemyType.AshenKing => "He wanted to reign forever and the crown agreed. Break it, and the ash finally settles.",
            EnemyType.Soldier => "The besiegers who never went home. They still keep their shields up and their ranks tight.",
            EnemyType.Bandit => "Blackwood cutthroats who strike in pairs of blades and run when the odds turn.",
            EnemyType.Wretch => "Drowned things from the marsh that spit bile. Poison clings to whatever it touches.",
            EnemyType.Wraith => "The cold that walks. Its touch slows the blood; its bolts freeze the step.",
            EnemyType.SkeletonArcher => "Old bones with older aim. Close the distance and they have nothing left.",
            EnemyType.Golem => "Furnace stone given a will. Blades skip off it; hammers crack it open.",
            EnemyType.SiegeCaptain => "He led the siege that broke the courtyard and swore he would see the king fall. He never left.",
            EnemyType.Huntmaster => "Master of the Blackwood hounds. He reads tracks the way priests read scripture.",
            EnemyType.BogMother => "The marsh's queen, swollen with everything the bog has swallowed.",
            EnemyType.RimeWarden => "Keeper of the frozen pass. His armour is the winter itself.",
            EnemyType.BoneAbbot => "He blessed the dead until they rose to listen. Now the catacombs answer only to him.",
            EnemyType.Forgemaster => "He forged the crown. The forge never let him rest.",
            EnemyType.Mimic => "Greed given teeth. It waits where treasure should be.",
            EnemyType.Thief => "A quick-fingered opportunist with a sack of stolen souls. Catch him before he slips away.",
            EnemyType.Crawler => "It forgot how to stand long ago. It did not forget how to bite.",
            EnemyType.Skulker => "A goblin with two knives and no patience. It always circles to your back.",
            EnemyType.Legionnaire => "The old legion marched into the king's fire to save him. They are still marching.",
            EnemyType.Damned => "Prisoners the crown fed on for a century. Starved, chained and very fast.",
            EnemyType.CinderMarshal => "The king's last marshal held the burning gate alone. The fire never let him fall.",
            EnemyType.AshColossus => "Raised from the ash of a hundred pyres. Every step it takes is a grave.",
            EnemyType.DrownedAbbess => "She sank the vaults to hide what the crown keeps below. The water still obeys her.",
            EnemyType.EmberCrown => "The crown was never the king's. This is what wore it.",
            _ => "",
        };

        /// <summary>"Weak to … · Resists …" from the damage-type table.</summary>
        public static string Weakness(EnemyType t)
        {
            var a = DamageTypes.Of(t);
            var weak = new List<string>(); var strong = new List<string>();
            foreach (DmgType d in System.Enum.GetValues(typeof(DmgType)))
            {
                float f = DamageTypes.Factor(d, a);
                if (f > 1.1f) weak.Add(d.ToString().ToLowerInvariant()); else if (f < 0.88f) strong.Add(d.ToString().ToLowerInvariant());
            }
            return $"{a} · weak to {(weak.Count > 0 ? string.Join(", ", weak) : "nothing")} · resists {(strong.Count > 0 ? string.Join(", ", strong) : "nothing")}";
        }
    }

    public static class Lore
    {
        public static readonly (string title, string text)[] Pages =
        {
            ("The Last Coronation", "They crowned King Aldric at dusk, and the crown was still warm from the forge. By morning the ash had begun to fall, and it has not stopped since."),
            ("A Guard's Oath", "\"I will hold this wall until my king releases me.\" Every guard in the castle swore it. The king never released anyone."),
            ("The Forgemaster's Letter", "Majesty — the crown is done, but the fire in it will not go out. I have quenched it nine times. It only grows hungrier. I beg you, do not wear it."),
            ("Siege Ledger", "Day 212 of the siege. The walls should have fallen months ago. Our dead get up again and take their places in the line. So do theirs."),
            ("Hunter's Note", "Don't follow the hounds into the Blackwood at night. The Huntmaster doesn't hunt deer any more."),
            ("Marsh Prayer", "Mother of the reeds, take the sick and the drowned, but leave the children. — scratched on a boat hull"),
            ("Frostpeak Waystone", "Beyond this stone the Rime Warden keeps the pass. He lets the living through. He has forgotten what the living look like."),
            ("Abbot's Sermon", "Death is a door, and I hold the key. Come, my brothers, the king has need of us yet."),
            ("A Child's Drawing", "A crown, coloured over and over with black charcoal until the page tore. Underneath: \"make it stop\"."),
            ("The Crown's Price", "The crown gives what it is asked for. The king asked to rule forever. It never said he would be alive to do it."),
            ("Burnt Map", "Five gates to the throne, and each one guarded by someone who loved the king once."),
            ("Last Entry", "If you are reading this you came from outside. Break the crown. Not the king — the crown. Nothing else will end it."),
        };

        static bool[] read;
        static void Load() { if (read != null) return; read = new bool[Pages.Length]; for (int i = 0; i < read.Length; i++) read[i] = PlayerPrefs.GetInt("lore" + i, 0) == 1; }
        public static bool Read(int i) { Load(); return read[i]; }
        public static int Count { get { Load(); int n = 0; foreach (var b in read) if (b) n++; return n; } }

        /// <summary>The next unread page (or a random one when all are read).</summary>
        public static int Next(System.Random rng)
        {
            Load();
            var open = new List<int>();
            for (int i = 0; i < read.Length; i++) if (!read[i]) open.Add(i);
            return open.Count > 0 ? open[0] : rng.Next(Pages.Length);
        }

        public static void Find(int i)
        {
            Load();
            i = Mathf.Clamp(i, 0, Pages.Length - 1);
            bool fresh = !read[i];
            read[i] = true; PlayerPrefs.SetInt("lore" + i, 1);
            if (fresh) Feats.Set("lore", Count);
            if (Game.I) Game.I.hud.ShowLore(i);
        }
    }

    // ================================================================ hero looks

    /// <summary>How a player's hero looks: body, skin, hair and its colour, beard, outfit dye, weapon finish.</summary>
    public struct Custom
    {
        public byte body, skin, hair, hairCol, beard, dye, finish;
        public bool set;

        public static readonly string[] Bodies = { "Male", "Female" };
        public static readonly string[] Skins = { "Fair", "Light", "Olive", "Brown", "Dark" };
        public static readonly string[] Hairs = { "None", "Buzzed", "Parted", "Long", "Buns" };
        public static readonly string[] HairAssets = { null, "Hair_Buzzed", "Hair_SimpleParted", "Hair_Long", "Hair_Buns" };
        public static readonly string[] HairCols = { "Dark", "Brown", "Blonde", "Auburn", "Grey", "White" };
        public static readonly string[] Beards = { "None", "Beard" };
        public static readonly string[] Dyes = { "Leather", "Moss", "Wine", "Crimson", "Royal", "Black", "Gold", "Forest" };
        public static readonly string[] Finishes = { "Plain", "Gilded", "Bloodied", "Ashen", "Frost", "Ember", "Storm", "Bone" };

        public static readonly Color[] SkinTint = { new Color(1.08f, 1.03f, 0.99f), Color.white, new Color(0.88f, 0.8f, 0.68f), new Color(0.68f, 0.55f, 0.45f), new Color(0.45f, 0.35f, 0.28f) };
        public static readonly int[] SkinTex = { 0, 0, 0, 1, 1 };
        // the hair textures are grey: the tint is the colour
        public static readonly Color[] HairTint = { new Color(0.22f, 0.17f, 0.13f), new Color(0.62f, 0.4f, 0.22f), new Color(1.5f, 1.22f, 0.78f), new Color(1.0f, 0.42f, 0.2f), new Color(1.05f, 1.05f, 1.05f), new Color(1.65f, 1.65f, 1.6f) };
        public static readonly Color[] DyeTint = { Color.white, Color.white, Color.white, new Color(0.85f, 0.3f, 0.26f), new Color(0.45f, 0.5f, 0.95f), new Color(0.32f, 0.32f, 0.34f), new Color(1.25f, 1.0f, 0.55f), new Color(0.55f, 0.8f, 0.45f) };
        public static readonly int[] DyeShade = { 0, 1, 2, 0, 0, 0, 0, 0 };

        /// <summary>Is this option open to you (some come from feats)?</summary>
        public static bool Open(int field, int v) => FeatOpen(field, v) || Shop.CosmeticBought(field, v);
        public static bool FeatOpen(int field, int v) => field switch
        {
            2 => v < 3 || (v == 3 && Feats.Has(Feat.MasterOfArms)) || (v == 4 && Feats.Has(Feat.ThiefCatcher)),
            3 => v < 3 || (v == 3 && Feats.Has(Feat.FirstBlood)) || (v == 4 && Feats.Has(Feat.Naturalist)) || (v == 5 && Feats.Has(Feat.Scholar)),
            5 => v < 3 || (v == 3 && Feats.Has(Feat.Slayer)) || (v == 4 && Feats.Has(Feat.Veteran)) || (v == 5 && Feats.Has(Feat.Ghost)) || (v == 6 && Feats.Has(Feat.Swift)) || (v == 7 && Feats.Has(Feat.Companions)),
            6 => v == 0 || (v == 1 && Feats.Has(Feat.CrownBreaker)) || (v == 2 && Feats.Has(Feat.Butcher)) || (v == 3 && Feats.Has(Feat.Tormented)) || (v == 4 && Feats.Has(Feat.SteelNerves)) || (v == 5 && Feats.Has(Feat.Gravedigger)) || (v == 6 && Feats.Has(Feat.SmithsFriend)) || (v == 7 && Feats.Has(Feat.MimicHunter)),
            _ => true,
        };

        /// <summary>Scanned heroes: the second and third armour are earned (Slayer, Crown Breaker).</summary>
        /// <summary>Everything this look shows is earned or bought.</summary>
        public static bool AllOpen(Custom c, HeroClass cls)
        {
            if (!SkinOpen(Mixamo.SkinIndex(ClassDef.Get(cls).mat, c))) return false;
            for (int i = 2; i < 7; i++) if (!Open(i, c.Get(i))) return false;
            return true;
        }
        public static bool SkinOpen(int skin) => skin == 0 || (skin == 1 && Feats.Has(Feat.Slayer)) || (skin == 2 && Feats.Has(Feat.CrownBreaker)) || Shop.SkinBought(skin);
        /// <summary>How many values a field can hold (the body field also picks among up to three scanned armours).</summary>
        public static int Count(int field) => field == 0 ? 3 : Options(field).Length;

        public static string[] Options(int field) => field switch { 0 => Bodies, 1 => Skins, 2 => Hairs, 3 => HairCols, 4 => Beards, 5 => Dyes, _ => Finishes };
        public static readonly string[] Fields = { "Body", "Skin", "Hair", "Hair colour", "Beard", "Outfit dye", "Weapon finish" };

        public byte Get(int f) => f switch { 0 => body, 1 => skin, 2 => hair, 3 => hairCol, 4 => beard, 5 => dye, _ => finish };
        public void Put(int f, byte v) { switch (f) { case 0: body = v; break; case 1: skin = v; break; case 2: hair = v; break; case 3: hairCol = v; break; case 4: beard = v; break; case 5: dye = v; break; default: finish = v; break; } set = true; }

        /// <summary>The class's own look as the default.</summary>
        public static Custom Default(HeroClass c) => c switch
        {
            HeroClass.Knight => new Custom { body = 0, skin = 1, hair = 1, hairCol = 1, beard = 0, dye = 0, set = true },
            HeroClass.Warden => new Custom { body = 0, skin = 4, hair = 0, hairCol = 0, beard = 1, dye = 1, set = true },
            HeroClass.Pyromancer => new Custom { body = 0, skin = 1, hair = 2, hairCol = 1, beard = 0, dye = 2, set = true },
            _ => new Custom { body = 1, skin = 3, hair = 4, hairCol = 0, beard = 0, dye = 2, set = true },
        };

        public static Custom Load(HeroClass c)
        {
            string s = PlayerPrefs.GetString("look" + (int)c, "");
            var d = Default(c);
            if (s.Length != 7) return d;
            var r = new Custom { set = true };
            for (int i = 0; i < 7; i++) r.Put(i, (byte)Mathf.Clamp(s[i] - '0', 0, Count(i) - 1));
            // an armour that isn't earned (yet) goes back to the class's own
            string mat = ClassDef.Get(c).mat;
            if (!SkinOpen(Mixamo.SkinIndex(mat, r))) r.body = d.body;
            for (int i = 2; i < 7; i++) if (!Open(i, r.Get(i))) r.Put(i, d.Get(i));
            return r;
        }
        public void Save(HeroClass c)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 7; i++) sb.Append((char)('0' + Get(i)));
            PlayerPrefs.SetString("look" + (int)c, sb.ToString()); PlayerPrefs.Save();
        }
        public void Write(Writer w) { w.U8(set ? (byte)1 : (byte)0); for (int i = 0; i < 7; i++) w.U8(Get(i)); }
        public static Custom Read(Reader r)
        {
            var c = new Custom(); bool s = r.U8() == 1;
            for (int i = 0; i < 7; i++) c.Put(i, (byte)Mathf.Clamp(r.U8(), 0, Count(i) - 1));
            c.set = s; return c;
        }

        /// <summary>The weapon element shown on the starting weapon (cosmetic).</summary>
        public WMod? FinishMod => finish switch { 3 => WMod.Ashen, 4 => WMod.Frost, 5 => WMod.Flame, 6 => WMod.Storm, 2 => WMod.Blood, _ => (WMod?)null };
    }

    // ================================================================ save and continue (solo)

    [System.Serializable]
    public class RunSaveData
    {
        public int seed, floor, area, cls, diff, torment, runSouls, hpBonus, staminaBonus;
        public float dmgMul, cdMul, hpFrac, time;
        public int[] visited, relics, gear;   // gear: slot0 valid,mod,rarity, slot1 valid,mod,rarity
        public int[] bag;                     // carried gear: slot,mod,rarity per piece
        public bool secondLifeUsed;
        public float damageDealt, damageTaken, bestHit; public int kills, bossKills, parries, perfectDodges, envKills;
        public string stamp;
    }

    /// <summary>A solo run is saved at the start of every floor; "Continue" rebuilds that floor as you entered it.</summary>
    public static class RunSave
    {
        const string Key = "runsave";
        public static bool Exists => PlayerPrefs.HasKey(Key);
        public static RunSaveData Peek()
        {
            if (!Exists) return null;
            try { return JsonUtility.FromJson<RunSaveData>(PlayerPrefs.GetString(Key)); } catch { return null; }
        }
        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
        public static void Write(RunSaveData d) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(d)); PlayerPrefs.Save(); }
    }
}
