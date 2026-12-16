using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// First run only (solo): a few short prompts in the courtyard — move, sprint, dodge, combo, heavy blow,
    /// abilities — then two weak training foes to lock on to and beat. Skippable, and can be replayed from Settings.
    /// </summary>
    public static class Tutorial
    {
        public static bool Active;
        public static int step;
        public static float stepT, doneT;
        static Vector3 startPos;
        static int swings0, heavy0, abil0;
        static readonly System.Collections.Generic.List<ushort> foes = new System.Collections.Generic.List<ushort>();

        public static bool Done
        {
            get => PlayerPrefs.GetInt("tutorialDone", 0) == 1;
            set { PlayerPrefs.SetInt("tutorialDone", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Begin()
        {
            Active = true; step = 0; stepT = 0; doneT = 0; foes.Clear();
            var h = Game.I.me?.hero;
            if (h) { startPos = h.Pos; swings0 = h.swingsTotal; heavy0 = h.heavyTotal; abil0 = h.abilityUses; }
        }

        public static void Skip() { Active = false; Done = true; }

        static bool Pad => Controls.UsingPad;
        public static string Text => step switch
        {
            0 => Pad ? "Move with the left stick" : "Move with W A S D",
            1 => Pad ? "Click the left stick to sprint (it costs stamina)" : "Hold Shift to sprint (it costs stamina)",
            2 => Pad ? "Press A to dodge roll — nothing can hurt you mid-roll" : "Press Space to dodge roll — nothing can hurt you mid-roll",
            3 => Pad ? "Tap RT three times for a combo — the third blow hits hardest" : "Tap the left mouse button three times for a combo — the third blow hits hardest",
            4 => Pad ? "Hold RT to wind up a heavy blow, let go to strike" : "Hold the left mouse button to wind up a heavy blow, let go to strike",
            5 => $"Use an ability: {string.Join(", ", Controls.SlotKeys, 1, 3)}  — and {Controls.SlotKeys[4]} for your ultimate",
            6 => (Pad ? "Training foes! Lock on with LB" : "Training foes! Lock on with Tab or the middle mouse button") + ", then beat them",
            _ => "Dodge or raise your guard just as a blow lands for a counter. The castle awaits — find the way forward.",
        };

        public static void Tick(float dt)
        {
            if (!Active) return;
            var g = Game.I;
            var h = g.me?.hero;
            if (g.state != GameState.Play || !h) { Active = false; return; }
            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.JoystickButton6) && Input.GetKey(KeyCode.JoystickButton7)) { Skip(); return; }
            stepT += dt;
            bool next = step switch
            {
                0 => Hero.Flat(h.Pos - startPos).magnitude > 3f,
                1 => h.sprinting && stepT > 0.6f,
                2 => h.rollT > 0,
                3 => h.swingsTotal - swings0 >= 3,
                4 => h.heavyTotal > heavy0,
                5 => h.abilityUses > abil0,
                6 => foes.Count > 0 && foes.TrueForAll(id => !g.enemies.ContainsKey(id)),
                _ => stepT > 7f,
            };
            if (step == 6 && foes.Count == 0 && stepT > 1f) SpawnFoes(g, h);
            if (!next) return;
            step++; stepT = 0;
            Sfx.Ui("chime");
            if (step > 7) { Active = false; Done = true; }
        }

        static void SpawnFoes(Game g, Hero h)
        {
            if (g.sim == null) { foes.Add(0); return; }
            for (int i = 0; i < 2; i++)
            {
                var at = h.Pos + Quaternion.Euler(0, h.yaw + (i == 0 ? -25 : 25), 0) * Vector3.forward * 6.5f;
                if (!g.castle.Walkable(at)) at = h.Pos + Vector3.forward * (4f + i);
                var e = g.sim.SpawnEnemy(EnemyType.Hollow, at, -1);
                e.hp = e.maxHp = 28; e.damageMul = 0.3f;
                foes.Add(e.id);
            }
        }
    }
}
