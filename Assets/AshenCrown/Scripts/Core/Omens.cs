using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum Omen : byte { BloodMoon, Glass, Swarm, Famine, Haste, Count }

    /// <summary>
    /// The endgame twist: every Torment run draws omens from the run seed (one on Torment I–III, two on IV–VII,
    /// three on VIII–X), so the host and every client get the same ones with nothing sent. Each makes the run
    /// harder in its own way and adds 10% souls and XP; a Torment boss also gives each hero a legendary piece.
    /// </summary>
    public static class Omens
    {
        static readonly List<Omen> active = new List<Omen>();
        static int key = int.MinValue;

        public static IReadOnlyList<Omen> Active { get { Refresh(); return active; } }
        public static bool On => Active.Count > 0;
        public static bool Has(Omen o) { Refresh(); return active.Contains(o); }
        public static int CountFor(int tier) => tier <= 0 ? 0 : tier >= 8 ? 3 : tier >= 4 ? 2 : 1;

        static void Refresh()
        {
            int tier = Difficulty.level == Diff.Hard ? Difficulty.torment : 0;
            int seed = Game.I != null ? Game.I.seed : 0;
            bool dare = tier > 0 && Difficulty.dare;
            int k = seed * 31 + tier + (dare ? 1000 : 0);
            if (k == key) return;
            key = k; active.Clear();
            int n = CountFor(tier) + (dare ? 1 : 0);
            if (n == 0) return;
            var pool = new List<Omen>();
            for (int i = 0; i < (int)Omen.Count; i++) pool.Add((Omen)i);
            var rng = new System.Random(seed ^ 0x4f4d454e);
            for (int i = 0; i < n && pool.Count > 0; i++) { int j = rng.Next(pool.Count); active.Add(pool[j]); pool.RemoveAt(j); }
        }

        public static string Name(Omen o) => o switch
        {
            Omen.BloodMoon => "Blood Moon",
            Omen.Glass => "Glass Bones",
            Omen.Swarm => "The Swarm",
            Omen.Famine => "Famine",
            Omen.Haste => "Restless Dead",
            _ => o.ToString(),
        };

        public static string Describe(Omen o) => o switch
        {
            Omen.BloodMoon => "Many more enemies are fire, frost, iron, swift or venom variants.",
            Omen.Glass => "Everyone hits 25% harder: you and the enemies.",
            Omen.Swarm => "30% more enemies in every fight.",
            Omen.Famine => "All healing is 35% weaker.",
            Omen.Haste => "Enemies move 10% faster.",
            _ => "",
        };

        public static string Summary
        {
            get
            {
                var a = Active; if (a.Count == 0) return "";
                var names = new List<string>(); foreach (var o in a) names.Add(Name(o));
                return "Omens: " + string.Join(", ", names);
            }
        }

        // ---- what they change (the host applies them; reward is read by everyone)
        public static float RewardMul => 1f + 0.1f * Active.Count + (Active.Count > 0 && Difficulty.dare ? 0.15f : 0f);
        public static float AffixBonus => Has(Omen.BloodMoon) ? 0.3f : 0f;
        public static float HeroDmg => Has(Omen.Glass) ? 1.25f : 1f;
        public static float EnemyDmg => Has(Omen.Glass) ? 1.25f : 1f;
        public static float EnemySpeed => Has(Omen.Haste) ? 1.1f : 1f;
        public static int More(int n) => Has(Omen.Swarm) ? Mathf.CeilToInt(n * 1.3f) : n;
        public static int Heal(int amount) => Has(Omen.Famine) && amount < 9999 ? Mathf.Max(1, Mathf.RoundToInt(amount * 0.65f)) : amount;
    }
}
