using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The bag (I / D-pad down): what the hero wears and the gear carried. Pick a piece to see it next to what is worn,
    /// then wear it (the worn piece goes into the bag in its place) or drop it. Everything is sold for souls when the
    /// run ends. The run goes on while it is open (co-op), the hero just stands.
    /// </summary>
    public partial class Hud
    {
        public bool invOpen;
        int invSel = -1;

        void Inventory(Game g)
        {
            var me = g.me;
            if (me == null) { invOpen = false; return; }
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 560 * k, h / 2 - 350 * k, 1120 * k, 700 * k);
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 18 * k, r.width, 50 * k), "Inventory", big);
            GUI.Label(new Rect(r.x, r.y + 64 * k, r.width, 26 * k), $"{me.bag.Count} / {PlayerInfo.BagMax} carried  ·  everything is sold for souls when the run ends", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });

            // worn: weapon and armour
            float lx = r.x + 36 * k, ly = r.y + 112 * k, lw = 400 * k;
            GUI.Label(new Rect(lx, ly, lw, 30 * k), "Worn", new GUIStyle(label) { normal = { textColor = Gold } });
            for (int s = 0; s < 2; s++)
            {
                var cr = new Rect(lx, ly + 38 * k + s * 150 * k, lw, 136 * k);
                GearCard(cr, me.gear[s], (GearSlot)s, me.cls, false, invSel >= 0 && invSel < me.bag.Count && (int)me.bag[invSel].slot == s);
            }

            // carried: a grid of cards
            float gx = r.x + 470 * k, gy = ly, cw = 146 * k, ch = 118 * k, gap = 10 * k;
            GUI.Label(new Rect(gx, gy, 400 * k, 30 * k), "Carried", new GUIStyle(label) { normal = { textColor = Gold } });
            for (int i = 0; i < PlayerInfo.BagMax; i++)
            {
                var cell = new Rect(gx + (i % 4) * (cw + gap), gy + 38 * k + (i / 4) * (ch + gap), cw, ch);
                if (i >= me.bag.Count) { Slot(cell, false); continue; }
                var it = me.bag[i];
                bool sel = i == invSel;
                Slot(cell, sel, Gear.RarityColor(it.rarity));
                var ic = Art.Icon(it.slot == GearSlot.Weapon ? "_weapon" : "_armour");
                if (ic) GUI.DrawTexture(new Rect(cell.x + (cw - 58 * k) / 2, cell.y + 8 * k, 58 * k, 58 * k), ic);
                string hex = ColorUtility.ToHtmlStringRGB(Gear.RarityColor(it.rarity));
                GUI.Label(new Rect(cell.x + 4 * k, cell.y + 68 * k, cw - 8 * k, 46 * k), $"<color=#{hex}>{ShortName(it, me.cls)}</color>",
                    new GUIStyle(small) { alignment = TextAnchor.UpperCenter, fontSize = Mathf.RoundToInt(14 * k), wordWrap = true });
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none) || (PadMenus && cell.Contains(padCursor) && padClick && Event.current.type == EventType.Repaint))
                { invSel = sel ? -1 : i; Sfx.Ui("click"); if (PadMenus) padClick = false; }
            }

            // the chosen piece: compared with what is worn, and what to do with it
            var dr = new Rect(lx, ly + 352 * k, lw, 190 * k);
            if (invSel >= 0 && invSel < me.bag.Count)
            {
                var it = me.bag[invSel];
                GearCard(new Rect(dr.x, dr.y, dr.width, 136 * k), it, it.slot, me.cls, true, false);
                float bw2 = (lw - 12 * k) / 2;
                if (Button(new Rect(dr.x, dr.y + 146 * k, bw2, 48 * k), "Wear")) { g.EquipFromBag(invSel); invSel = -1; }
                if (Button(new Rect(dr.x + bw2 + 12 * k, dr.y + 146 * k, bw2, 48 * k), "Drop")) { g.DropFromBag(invSel); invSel = -1; }
            }
            else GUI.Label(dr, "Pick a carried piece to compare it with what you wear.", new GUIStyle(small) { wordWrap = true });

            int value = 0; foreach (var b in me.bag) value += b.Value;
            for (int s = 0; s < 2; s++) value += me.gear[s].Value;
            var ci = Art.Icon("_coin");
            if (ci) GUI.DrawTexture(new Rect(r.x + 36 * k, r.yMax - 62 * k, 34 * k, 34 * k), ci);
            GUI.Label(new Rect(r.x + 80 * k, r.yMax - 60 * k, 600 * k, 30 * k), $"Worth {Mathf.RoundToInt(value * Difficulty.Reward)} souls at the end of the run", new GUIStyle(label) { normal = { textColor = Gold } });
            if (Button(new Rect(r.xMax - 236 * k, r.yMax - 70 * k, 200 * k, 48 * k), "Close")) { invOpen = false; invSel = -1; }
            GUI.Label(new Rect(r.x, r.yMax + 6 * k, r.width, 24 * k), $"{Controls.BagKey} or Esc to close", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14 * k) });
        }

        static string ShortName(Gear it, HeroClass c)
        {
            var n = it.Name(c);
            int sp = n.IndexOf(' ');
            return sp > 0 ? n.Substring(sp + 1) : n;   // the rarity is the colour
        }

        /// <summary>A gear card: icon, name in its rarity colour, what it does; `compare` adds the change against what is worn.</summary>
        void GearCard(Rect r, Gear it, GearSlot slot, HeroClass cls, bool compare, bool highlight)
        {
            Slot(r, highlight, it.valid ? Gear.RarityColor(it.rarity) : new Color(0.4f, 0.38f, 0.34f));
            var ic = Art.Icon(slot == GearSlot.Weapon ? "_weapon" : "_armour");
            if (ic) GUI.DrawTexture(new Rect(r.x + 14 * k, r.y + 14 * k, 72 * k, 72 * k), ic);
            float tx = r.x + 100 * k, tw = r.width - 112 * k;
            if (!it.valid)
            {
                GUI.Label(new Rect(tx, r.y + 14 * k, tw, 30 * k), slot == GearSlot.Weapon ? "Starting weapon" : "Starting armour", label);
                GUI.Label(new Rect(tx, r.y + 46 * k, tw, 60 * k), "Nothing special. Anything you find is better.", new GUIStyle(small) { wordWrap = true });
                return;
            }
            string hex = ColorUtility.ToHtmlStringRGB(Gear.RarityColor(it.rarity));
            GUI.Label(new Rect(tx, r.y + 10 * k, tw, 30 * k), $"<b><color=#{hex}>{it.Name(cls)}</color></b>", new GUIStyle(label) { fontSize = Mathf.RoundToInt(19 * k) });
            GUI.Label(new Rect(tx, r.y + 40 * k, tw, 56 * k), it.Describe(), new GUIStyle(small) { wordWrap = true, fontSize = Mathf.RoundToInt(15 * k) });
            string line = $"Sells for {Mathf.RoundToInt(it.Value * Difficulty.Reward)} souls";
            if (compare)
            {
                var worn = Game.I.me.gear[(int)slot & 1];
                if (slot == GearSlot.Weapon)
                {
                    int d = Mathf.RoundToInt((it.DamageBonus - (worn.valid ? worn.DamageBonus : 0f)) * 100);
                    line += $"  ·  damage {(d >= 0 ? "<color=#8fd18f>+" : "<color=#e07a6a>")}{d}%</color> vs worn";
                }
                else
                {
                    int d = it.HealthBonus - (worn.valid ? worn.HealthBonus : 0);
                    line += $"  ·  health {(d >= 0 ? "<color=#8fd18f>+" : "<color=#e07a6a>")}{d}</color> vs worn";
                }
            }
            GUI.Label(new Rect(tx, r.yMax - 34 * k, tw, 26 * k), line, new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k), normal = { textColor = new Color(0.85f, 0.78f, 0.6f) } });
        }
    }
}
