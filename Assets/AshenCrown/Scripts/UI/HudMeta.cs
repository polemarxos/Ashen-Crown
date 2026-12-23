using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Difficulty, hero looks, feats, the journal (bestiary + lore), toasts, the tutorial and the run summary.</summary>
    public partial class Hud
    {
        public bool customizeOpen, featsOpen, journalOpen;
        int journalTab;
        Vector2 journalScroll, featsScroll;

        // ------------------------------------------------------------ toasts (feats earned, new bestiary entries)

        readonly List<(string text, float t)> toasts = new List<(string, float)>();
        public void Toast(string text) { toasts.Add((text, 4.5f)); if (toasts.Count > 4) toasts.RemoveAt(0); }

        void Toasts()
        {
            while (Feats.toasts.Count > 0)
            {
                var f = FeatDef.Get(Feats.toasts.Dequeue());
                toasts.Add(($"<b>Feat: {f.name}</b>\n<size={Mathf.RoundToInt(15 * k)}>{f.desc}  ·  <color=#eec777>{f.reward}</color></size>", 6f));
            }
            float y = 120 * k, w = Screen.width;
            for (int i = 0; i < toasts.Count; i++)
            {
                var (text, t) = toasts[i];
                if (Event.current.type == EventType.Repaint) t -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                toasts[i] = (text, t);
                float a = Mathf.Clamp01(t * 1.5f), slide = Mathf.Clamp01((6.5f - t) * 4f);
                var r = new Rect(w - (440 * k) * slide - 10 * k, y, 420 * k, 64 * k);
                var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
                Box(r, Panel);
                Box(new Rect(r.x, r.y, 5 * k, r.height), Gold);
                var ic = Art.Icon(text.StartsWith("<b>Feat") ? "_trophy" : "_book");
                if (ic) GUI.DrawTexture(new Rect(r.x + 12 * k, r.y + 8 * k, 48 * k, 48 * k), ic);
                GUI.Label(new Rect(r.x + 70 * k, r.y + 6 * k, r.width - 80 * k, r.height - 8 * k), text, new GUIStyle(small) { wordWrap = true, normal = { textColor = Color.white } });
                GUI.color = c;
                y += 72 * k;
            }
            toasts.RemoveAll(x => x.t <= 0);
        }

        // ------------------------------------------------------------ a lore page you just found

        int loreShown = -1; float loreT;
        public void ShowLore(int i) { loreShown = i; loreT = 12f; Toast($"<b>Lore: {Lore.Pages[i].title}</b>\nRead it any time in the Journal"); }

        void LorePanel()
        {
            if (loreShown < 0) return;
            if (Event.current.type == EventType.Repaint) loreT -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (loreT <= 0 || (loreT < 11.5f && (Input.GetKeyDown(KeyCode.Escape) || Controls.Interact))) { loreShown = -1; return; }
            var (title, text) = Lore.Pages[loreShown];
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 330 * k, h * 0.31f, 660 * k, 230 * k);   // below the area/notice titles
            var c = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(loreT * 2f));
            Box(r, new Color(0.11f, 0.09f, 0.07f, 0.92f));
            Box(new Rect(r.x, r.y, r.width, 3 * k), Gold * 0.8f);
            GUI.Label(new Rect(r.x, r.y + 14 * k, r.width, 36 * k), title, new GUIStyle(big) { fontSize = Mathf.RoundToInt(28 * k) });
            GUI.Label(new Rect(r.x + 36 * k, r.y + 60 * k, r.width - 72 * k, r.height - 90 * k), "<i>" + text + "</i>", new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperCenter });
            GUI.Label(new Rect(r.x, r.yMax - 30 * k, r.width, 24 * k), $"{Lore.Count} / {Lore.Pages.Length} pages found  ·  {Controls.UseKey} to close", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14 * k) });
            GUI.color = c;
        }

        // ------------------------------------------------------------ tutorial prompts

        void TutorialPanel()
        {
            if (!Tutorial.Active) return;
            float w = Screen.width;
            var r = new Rect(w / 2 - 360 * k, 150 * k, 720 * k, 86 * k);
            Box(r, Panel);
            Box(new Rect(r.x, r.yMax - 4 * k, r.width * Mathf.Clamp01(Tutorial.step / 8f), 4 * k), Gold);
            GUI.Label(new Rect(r.x, r.y + 6 * k, r.width, 22 * k), $"TUTORIAL  {Mathf.Min(Tutorial.step + 1, 8)} / 8", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14 * k), normal = { textColor = Gold } });
            GUI.Label(new Rect(r.x + 20 * k, r.y + 28 * k, r.width - 40 * k, 34 * k), Tutorial.Text, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            GUI.Label(new Rect(r.x, r.y + 60 * k, r.width, 20 * k), Controls.UsingPad ? "Back + Start: skip the tutorial" : "F1: skip the tutorial", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13 * k) });
        }

        // ------------------------------------------------------------ difficulty (host picks, everyone sees)

        float DifficultyRow(Game g, float px, float py)
        {
            var r = new Rect(px, py, 420 * k, 92 * k);
            Box(r, Panel);
            GUI.Label(new Rect(r.x + 12 * k, r.y + 2 * k, 200 * k, 26 * k), "<b>Difficulty</b>", new GUIStyle(label) { fontSize = Mathf.RoundToInt(19 * k) });
            if (g.IsHost)
            {
                float bw = (r.width - 24 * k) / 3;
                for (int i = 0; i < 3; i++)
                    if (Toggle(new Rect(r.x + 12 * k + i * bw, r.y + 34 * k, bw - 6 * k, 30 * k), (int)Difficulty.level == i, ((Diff)i).ToString()))
                    { Difficulty.level = (Diff)i; if (Difficulty.level != Diff.Hard) Difficulty.torment = 0; Difficulty.Save(); g.LobbyChanged(); }
                if (Difficulty.level == Diff.Hard && Difficulty.tormentUnlocked > 0)
                {
                    if (Button(new Rect(r.xMax - 150 * k, r.y + 2 * k, 30 * k, 26 * k), "-") && Difficulty.torment > 0) { Difficulty.torment--; Difficulty.Save(); g.LobbyChanged(); }
                    GUI.Label(new Rect(r.xMax - 118 * k, r.y + 2 * k, 86 * k, 26 * k), Difficulty.torment > 0 ? "Torment " + Difficulty.Roman(Difficulty.torment) : "Torment off", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14 * k) });
                    if (Button(new Rect(r.xMax - 32 * k, r.y + 2 * k, 30 * k, 26 * k), "+") && Difficulty.torment < Difficulty.tormentUnlocked) { Difficulty.torment++; Difficulty.Save(); g.LobbyChanged(); }
                }
            }
            else GUI.Label(new Rect(r.x + 12 * k, r.y + 32 * k, r.width - 24 * k, 30 * k), $"<b>{Difficulty.Name}</b>  (the host chooses)", label);
            GUI.Label(new Rect(r.x + 12 * k, r.y + 64 * k, r.width - 24 * k, 26 * k), Difficulty.Describe, new GUIStyle(small) { fontSize = Mathf.RoundToInt(13 * k) });
            return py + 100 * k;
        }

        // ------------------------------------------------------------ hero looks

        public void OpenCustomize(Game g)
        {
            customizeOpen = true;
            if (g.InCamp && g.me?.hero)
            {
                // turn to face the middle of the clearing, so the camera in front of you has open space
                var h = g.me.hero; var to = Hero.Flat(g.camp.center - h.Pos);
                if (to.sqrMagnitude > 0.5f) { h.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; h.transform.rotation = Quaternion.Euler(0, h.yaw, 0); }
            }
            if (!g.InCamp) for (int i = 0; i < 4; i++) { var t = g.MenuHeroOf((HeroClass)i); if (t) t.gameObject.SetActive(i == (int)g.me.cls); }
        }

        void CloseCustomize(Game g)
        {
            customizeOpen = false;
            g.cam.useShot = false;
            // an armour only being tried on (not earned yet) comes off again
            var me = g.me;
            if (me != null && !Custom.AllOpen(me.look, me.cls)) { me.look = Custom.Load(me.cls); g.RefreshMenuHero(); }
            for (int i = 0; i < 4; i++) { var t = g.MenuHeroOf((HeroClass)i); if (t) t.gameObject.SetActive(true); }
        }

        void CustomizePanel(Game g)
        {
            var me = g.me;
            var hero = g.PreviewOf(me.cls);
            if (hero)
            {
                if (!hero.gameObject.activeSelf) OpenCustomize(g);
                // the camera on your hero, who stands to the right of the panel
                var hp = hero.position;
                var f = hero.forward;
                var camPos = hp + f * 2.7f + Vector3.up * 1.35f;
                var right = Vector3.Cross(Vector3.up, hp - camPos).normalized;
                g.cam.useShot = true;
                g.cam.shotOverride = camPos;
                g.cam.shotRot = Quaternion.LookRotation(hp + Vector3.up * 1.0f - right * 0.8f - camPos);
            }
            float h = Screen.height;
            var r = new Rect(40 * k, 90 * k, 560 * k, h - 180 * k);
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 10 * k, r.width, 44 * k), ClassDef.Get(me.cls).name + " — looks", big);
            float y = r.y + 70 * k, rowH = Mathf.Min(66 * k, (r.height - 170 * k) / 7f);
            bool changed = false;
            // scanned heroes come as they are: only the weapon's finish is yours to choose
            bool scanned = Mixamo.For(ClassDef.Get(me.cls).mat) != null;
            if (scanned)
            {
                GUI.Label(new Rect(r.x + 24 * k, y, r.width - 48 * k, 60 * k), "Full-body scans in real armour. Choose which one you wear and the weapon's finish.", new GUIStyle(small) { wordWrap = true });
                y += 70 * k;
                // the armour: one of the class's scans (more are earned through Feats)
                string cmat = ClassDef.Get(me.cls).mat;
                var names = Mixamo.SkinNames.TryGetValue(cmat, out var sn) ? sn : new[] { "Default" };
                int cur = Mixamo.SkinIndex(cmat, me.look), nxt = cur;
                GUI.Label(new Rect(r.x + 24 * k, y + 6 * k, 170 * k, 30 * k), "Armour", label);
                if (Button(new Rect(r.x + 200 * k, y, 44 * k, 40 * k), "<")) nxt = StepSkin(cur, -1, names.Length);
                bool open = Custom.SkinOpen(cur);
                GUI.Label(new Rect(r.x + 250 * k, y + 6 * k, 240 * k, 30 * k), names[Mathf.Min(cur, names.Length - 1)], new GUIStyle(label) { alignment = TextAnchor.UpperCenter, normal = { textColor = open ? Gold : new Color(0.55f, 0.55f, 0.55f) } });
                if (Button(new Rect(r.x + 494 * k, y, 44 * k, 40 * k), ">")) nxt = StepSkin(cur, 1, names.Length);
                if (nxt != cur)
                {
                    me.look.Put(0, Mixamo.SkinBody(cmat, nxt));
                    // a locked armour is only tried on: shown on your hero, not saved or sent to the party
                    if (Custom.SkinOpen(nxt)) changed = true; else { g.RefreshMenuHero(); Sfx.Ui("click"); }
                }
                if (!open && Button(new Rect(r.x + 550 * k, y, 200 * k, 40 * k), $"Buy · {Shop.SkinCost(cur)}") && Shop.Buy("skin" + cur, Shop.SkinCost(cur)))
                    changed = true;
                if (!open)
                {
                    y += rowH * 0.55f;
                    string how = cur == 1 ? "Locked: earn the Slayer feat (kill 250 enemies)" : "Locked: earn the Crown Breaker feat (win a run)";
                    GUI.Label(new Rect(r.x + 24 * k, y, r.width - 48 * k, 30 * k), how, new GUIStyle(small) { wordWrap = true, normal = { textColor = new Color(0.75f, 0.6f, 0.45f) } });
                }
                y += rowH;
            }
            for (int fi = scanned ? 6 : 0; fi < 7; fi++)
            {
                var opts = Custom.Options(fi);
                int v = Mathf.Min(me.look.Get(fi), opts.Length - 1);
                bool helm = fi == 2 && me.cls == HeroClass.Knight;
                GUI.Label(new Rect(r.x + 24 * k, y + 6 * k, 170 * k, 30 * k), Custom.Fields[fi], label);
                int v0 = v;
                if (Button(new Rect(r.x + 200 * k, y, 44 * k, 40 * k), "<")) v = Step(fi, v, -1, opts.Length);
                bool fOpen = Custom.Open(fi, v);
                string name = opts[v] + (helm ? " (under the helm)" : "") + (fi == 4 && me.look.body == 1 ? " (female)" : "");
                GUI.Label(new Rect(r.x + 250 * k, y + 6 * k, 240 * k, 30 * k), name, new GUIStyle(label) { alignment = TextAnchor.UpperCenter, normal = { textColor = fOpen ? Gold : new Color(0.55f, 0.55f, 0.55f) } });
                if (Button(new Rect(r.x + 494 * k, y, 44 * k, 40 * k), ">")) v = Step(fi, v, 1, opts.Length);
                if (v != v0)
                {
                    me.look.Put(fi, (byte)v);
                    // a locked style is only tried on until it's bought (or earned)
                    if (Custom.Open(fi, v)) changed = true; else { g.RefreshMenuHero(); Sfx.Ui("click"); }
                }
                if (!Custom.Open(fi, v) && Button(new Rect(r.x + 550 * k, y, 200 * k, 40 * k), $"Buy · {Shop.CosmeticCost(fi)}") && Shop.Buy($"c{fi}_{v}", Shop.CosmeticCost(fi)))
                    changed = true;
                y += rowH;
            }
            // what's still locked
            int locked = 0;
            for (int fi = scanned ? 6 : 2; fi < 7; fi++) for (int v = 0; v < Custom.Options(fi).Length; v++) if (!Custom.Open(fi, v)) locked++;
            if (scanned && Mixamo.SkinNames.TryGetValue(ClassDef.Get(me.cls).mat, out var all)) for (int v = 0; v < all.Length; v++) if (!Custom.SkinOpen(v)) locked++;
            GUI.Label(new Rect(r.x + 24 * k, y + 6 * k, r.width - 48 * k, 44 * k), locked > 0 ? $"{locked} more armours, styles and finishes are earned through Feats, or bought with souls." : "Every style is yours.", new GUIStyle(small) { wordWrap = true });
            if (changed)
            {
                me.look.Save(me.cls);
                g.RefreshMenuHero();
                g.LobbyChanged();
                Sfx.Ui("click");
            }
            if (Button(new Rect(r.x + 24 * k, r.yMax - 70 * k, 240 * k, 52 * k), "Reset")) { me.look = Custom.Default(me.cls); me.look.Save(me.cls); g.RefreshMenuHero(); g.LobbyChanged(); }
            if (Button(new Rect(r.xMax - 264 * k, r.yMax - 70 * k, 240 * k, 52 * k), "Done")) CloseCustomize(g);
        }

        static int StepSkin(int v, int dir, int n) => (v + dir + n) % n;   // locked ones can be tried on

        static int Step(int field, int v, int dir, int n)
        {
            for (int i = 0; i < n; i++)
            {
                v = (v + dir + n) % n;
                return v;   // locked ones can be tried on (and bought)
            }
            return v;
        }

        // ------------------------------------------------------------ feats

        void FeatsPanel()
        {
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 560 * k, 70 * k, 1120 * k, h - 140 * k);
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.55f));
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 12 * k, r.width, 50 * k), $"Feats  ·  {Feats.Count} / {(int)Feat.Count}", big);
            var view = new Rect(r.x + 20 * k, r.y + 70 * k, r.width - 40 * k, r.height - 150 * k);
            float rowH = 74 * k, cols = 2, cw = (view.width - 30 * k) / cols;
            int rows = Mathf.CeilToInt(FeatDef.All.Length / cols);
            featsScroll = GUI.BeginScrollView(view, featsScroll, new Rect(0, 0, view.width - 20 * k, rows * rowH));
            for (int i = 0; i < FeatDef.All.Length; i++)
            {
                var d = FeatDef.All[i];
                bool got = Feats.Has(d.id);
                var cr = new Rect((i % 2) * (cw + 10 * k), (i / 2) * rowH, cw, rowH - 8 * k);
                Box(cr, got ? new Color(0.22f, 0.16f, 0.07f, 0.95f) : new Color(0, 0, 0, 0.45f));
                var ic = Art.Icon(got ? "_trophy" : "_locked");
                var oc = GUI.color; if (!got) GUI.color = new Color(0.6f, 0.6f, 0.6f, 1f);
                if (ic) GUI.DrawTexture(new Rect(cr.x + 8 * k, cr.y + 7 * k, cr.height - 14 * k, cr.height - 14 * k), ic);
                GUI.color = oc;
                float tx = cr.x + cr.height + 4 * k;
                GUI.Label(new Rect(tx, cr.y + 4 * k, cw - cr.height - 10 * k, 28 * k), $"<b>{d.name}</b>  <size={Mathf.RoundToInt(14 * k)}>{d.desc}</size>", got ? label : new GUIStyle(label) { normal = { textColor = new Color(0.65f, 0.65f, 0.65f) } });
                string prog = d.counter != null && !got ? $"   ({Mathf.Min(Feats.Counter(d.counter), d.goal)} / {d.goal})" : "";
                GUI.Label(new Rect(tx, cr.y + 36 * k, cw - cr.height - 10 * k, 26 * k), $"<color=#eec777>{d.reward}</color>{prog}", small);
            }
            GUI.EndScrollView();
            if (Button(new Rect(r.x + r.width / 2 - 150 * k, r.yMax - 68 * k, 300 * k, 52 * k), "Back")) featsOpen = false;
        }

        // ------------------------------------------------------------ journal: bestiary and lore

        void JournalPanel()
        {
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 560 * k, 70 * k, 1120 * k, h - 140 * k);
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.55f));
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 12 * k, r.width, 50 * k), "Journal", big);
            string[] tabs = { $"Bestiary ({Bestiary.SeenCount} / {(int)EnemyType.Count})", $"Lore ({Lore.Count} / {Lore.Pages.Length})", "This run" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var tr = new Rect(r.x + 24 * k + i * 250 * k, r.y + 66 * k, 240 * k, 40 * k);
                if (journalTab == i) Box(new Rect(tr.x, tr.yMax - 4 * k, tr.width, 4 * k), Gold);
                if (GUI.Button(tr, tabs[i], Fit(new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(17 * k), normal = journalTab == i ? GUI.skin.button.onNormal : GUI.skin.button.normal }, tabs[i], tr.width))) { journalTab = i; journalScroll = Vector2.zero; Sfx.Ui("click"); }
            }
            var view = new Rect(r.x + 20 * k, r.y + 120 * k, r.width - 40 * k, r.height - 200 * k);
            if (journalTab == 0)
            {
                float rowH = 92 * k;
                int n = (int)EnemyType.Count;
                journalScroll = GUI.BeginScrollView(view, journalScroll, new Rect(0, 0, view.width - 20 * k, n * rowH));
                for (int i = 0; i < n; i++)
                {
                    var t = (EnemyType)i; var d = EnemyDef.Get(t);
                    var cr = new Rect(0, i * rowH, view.width - 24 * k, rowH - 8 * k);
                    bool seen = Bestiary.Seen(t);
                    Box(cr, seen ? new Color(0.12f, 0.1f, 0.08f, 0.9f) : new Color(0, 0, 0, 0.45f));
                    if (d.boss) Box(new Rect(cr.x, cr.y, 4 * k, cr.height), new Color(0.85f, 0.35f, 0.1f));
                    if (!seen) { GUI.Label(new Rect(cr.x + 16 * k, cr.y + 26 * k, cr.width, 30 * k), "<i>Not yet met</i>", new GUIStyle(label) { normal = { textColor = new Color(0.5f, 0.5f, 0.5f) } }); continue; }
                    GUI.Label(new Rect(cr.x + 16 * k, cr.y + 4 * k, cr.width * 0.6f, 30 * k), $"<b>{d.name}</b>{(d.boss ? "  <color=#dd7744>boss</color>" : "")}", label);
                    GUI.Label(new Rect(cr.xMax - 260 * k, cr.y + 6 * k, 244 * k, 26 * k), $"slain {Bestiary.Kills(t)}", new GUIStyle(small) { alignment = TextAnchor.UpperRight, normal = { textColor = Gold } });
                    GUI.Label(new Rect(cr.x + 16 * k, cr.y + 32 * k, cr.width - 32 * k, 26 * k), Bestiary.Lore(t), new GUIStyle(small) { wordWrap = true });
                    GUI.Label(new Rect(cr.x + 16 * k, cr.y + 58 * k, cr.width - 32 * k, 24 * k), $"<color=#bbbbbb>{Bestiary.Weakness(t)}  ·  {d.hp:0} base health</color>", new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k) });
                }
                GUI.EndScrollView();
            }
            else if (journalTab == 1)
            {
                float rowH = 120 * k;
                journalScroll = GUI.BeginScrollView(view, journalScroll, new Rect(0, 0, view.width - 20 * k, Lore.Pages.Length * rowH));
                for (int i = 0; i < Lore.Pages.Length; i++)
                {
                    var cr = new Rect(0, i * rowH, view.width - 24 * k, rowH - 8 * k);
                    bool got = Lore.Read(i);
                    Box(cr, got ? new Color(0.13f, 0.11f, 0.08f, 0.9f) : new Color(0, 0, 0, 0.45f));
                    if (!got) { GUI.Label(new Rect(cr.x + 16 * k, cr.y + 40 * k, cr.width, 30 * k), "<i>A missing page — look for lecterns in the castle</i>", new GUIStyle(label) { normal = { textColor = new Color(0.5f, 0.5f, 0.5f) } }); continue; }
                    GUI.Label(new Rect(cr.x + 16 * k, cr.y + 6 * k, cr.width, 30 * k), "<b>" + Lore.Pages[i].title + "</b>", new GUIStyle(label) { normal = { textColor = Gold } });
                    GUI.Label(new Rect(cr.x + 16 * k, cr.y + 38 * k, cr.width - 32 * k, cr.height - 44 * k), "<i>" + Lore.Pages[i].text + "</i>", new GUIStyle(small) { wordWrap = true });
                }
                GUI.EndScrollView();
            }
            else RunSummary(new Rect(view.x, view.y, view.width, 180 * k));
            if (Button(new Rect(r.x + r.width / 2 - 150 * k, r.yMax - 68 * k, 300 * k, 52 * k), "Back")) journalOpen = false;
        }

        // ------------------------------------------------------------ run summary

        void RunSummary(Rect r)
        {
            Box(r, Panel);
            var cells = new (string k, string v)[]
            {
                ("Time", RunStats.Clock(RunStats.time)), ("Kills", RunStats.kills.ToString()), ("Bosses", RunStats.bossKills.ToString()), ("Champions", RunStats.eliteKills.ToString()),
                ("Damage dealt", Mathf.RoundToInt(RunStats.damageDealt).ToString()), ("Damage taken", Mathf.RoundToInt(RunStats.damageTaken).ToString()),
                ("Best hit", RunStats.bestHit > 0 ? $"{RunStats.bestHit:0} on {RunStats.bestHitOn}" : "—"), ("Relics", RunStats.relics.ToString()),
                ("Parries", RunStats.parries.ToString()), ("Perfect dodges", RunStats.perfectDodges.ToString()), ("World kills", RunStats.envKills.ToString()), ("Falls", RunStats.falls.ToString()),
            };
            int cols = 4; float cw = (r.width - 20 * k) / cols, ch = (r.height - 16 * k) / 3;
            for (int i = 0; i < cells.Length; i++)
            {
                var cr = new Rect(r.x + 10 * k + (i % cols) * cw, r.y + 8 * k + (i / cols) * ch, cw, ch);
                GUI.Label(new Rect(cr.x + 10 * k, cr.y + 2 * k, cr.width - 20 * k, ch * 0.45f), cells[i].k, new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k), normal = { textColor = new Color(0.7f, 0.66f, 0.6f) } });
                GUI.Label(new Rect(cr.x + 10 * k, cr.y + ch * 0.4f, cr.width - 20 * k, ch * 0.6f), $"<b>{cells[i].v}</b>", new GUIStyle(label) { normal = { textColor = Color.white } });
            }
        }
    }
}
