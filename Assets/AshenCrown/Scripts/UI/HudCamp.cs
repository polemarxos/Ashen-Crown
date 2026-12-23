using UnityEngine;

namespace AshenCrown
{
    /// <summary>The walkable camp: station prompts, the party, and the panels the stations open.</summary>
    public partial class Hud
    {
        public enum CampPanelKind { None, Difficulty }
        public CampPanelKind campPanel;
        public bool partyMenu;   // Esc in the camp: the classic party screen (class cards, buttons)

        public bool PanelOpen => campOpen || skillsOpen || featsOpen || journalOpen || customizeOpen || settingsOpen || campPanel != CampPanelKind.None || partyMenu || invOpen;

        public void CloseCampPanels()
        {
            campOpen = skillsOpen = featsOpen = journalOpen = settingsOpen = partyMenu = false;
            campPanel = CampPanelKind.None;
            if (customizeOpen) CloseCustomize(Game.I);
        }

        public void SkillView(HeroClass c) => skillView = c;

        void CampKeys(Game g)
        {
            if (!g.InCamp) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7))
            {
                if (PanelOpen && !partyMenu) CloseCampPanels();
                else partyMenu = !partyMenu;
                Sfx.Ui("click");
            }
        }

        void CampHud(Game g)
        {
            float w = Screen.width, h = Screen.height;
            if (partyMenu) { Lobby(g); return; }
            if (campOpen) { CampPanel(g); return; }
            if (skillsOpen) { SkillsPanel(g); return; }
            if (featsOpen) { FeatsPanel(); return; }
            if (journalOpen) { JournalPanel(); return; }
            if (customizeOpen) { CustomizePanel(g); return; }
            if (settingsOpen) { SettingsPanel(new Rect(w / 2 - 280 * k, Mathf.Max(20 * k, h / 2 - 360 * k), 560 * k, 720 * k)); return; }
            if (campPanel == CampPanelKind.Difficulty)
            {
                Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.45f));
                Box(new Rect(w / 2 - 240 * k, h * 0.38f - 70 * k, 480 * k, (Shop.Shrine && Difficulty.torment > 0 ? 300 : 260) * k), Panel);
                GUI.Label(new Rect(0, h * 0.38f - 60 * k, w, 44 * k), "The danger stone", big);
                float y = DifficultyRow(g, w / 2 - 210 * k, h * 0.38f);
                // the shrine's Dare (bought at the quartermaster): one more omen for more souls
                if (Shop.Shrine && g.IsHost && Difficulty.level == Diff.Hard && Difficulty.torment > 0)
                {
                    if (Button(new Rect(w / 2 - 210 * k, y, 420 * k, 30 * k), (Difficulty.dare ? "Dare ON: " : "Dare off: ") + "one more omen, +15% souls"))
                    { Difficulty.dare = !Difficulty.dare; Difficulty.Save(); g.LobbyChanged(); Sfx.Ui("click"); }
                    y += 36 * k;
                }
                if (Button(new Rect(w / 2 - 150 * k, y + 10 * k, 300 * k, 52 * k), "Done")) campPanel = CampPanelKind.None;
                return;
            }

            // the hero's skills: the same bar as in a fight (try them on the training dummy)
            if (g.me != null && g.me.hero) AbilityBar(g.me.hero, w, h);
            // the camp itself: title, party, the station in reach
            GUI.Label(new Rect(0, 18 * k, w, 50 * k), "The Camp", new GUIStyle(big) { fontSize = Mathf.RoundToInt(30 * k) });
            GUI.Label(new Rect(0, 58 * k, w, 26 * k), $"Souls {Camp.souls}  ·  {Difficulty.Name}  ·  best floor {Camp.bestFloor}  ·  wins {Camp.wins}", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            float py = 30 * k;
            foreach (var p in g.players)
            {
                var def = ClassDef.Get(p.cls);
                Box(new Rect(24 * k, py, 300 * k, 46 * k), Panel);
                Box(new Rect(24 * k, py, 6 * k, 46 * k), def.color);
                GUI.Label(new Rect(40 * k, py + 2 * k, 280 * k, 24 * k), $"<b>{p.name}</b>{(p.pid == 0 && g.net != null ? "  (host)" : "")}", small);
                GUI.Label(new Rect(40 * k, py + 22 * k, 280 * k, 22 * k), $"{def.name} · level {Skills.Level(p.cls)}", new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k) });
                py += 52 * k;
            }
            if (g.IsHost && g.net is SteamTransport && Button(new Rect(24 * k, py + 4 * k, 300 * k, 42 * k), "Invite Steam friends")) SteamService.Invite();
            GUI.Label(new Rect(w - 520 * k, h - 40 * k, 500 * k, 30 * k), Controls.UsingPad ? "Start: party menu" : "Esc: party menu (class, skills, looks, leave)", new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
            var hero = g.me?.hero;
            if (hero)
            {
                var st = g.camp.Near(hero.Pos);
                if (st != null)
                    GUI.Label(new Rect(w * 0.1f, h * 0.7f, w * 0.8f, 40 * k), $"<b>{Controls.UseKey}</b>  " + st.prompt(), new GUIStyle(center) { wordWrap = true });
                else if (Tutorial.Done == false && Camp.runs == 0)
                    GUI.Label(new Rect(w * 0.1f, h * 0.7f, w * 0.8f, 40 * k), "Walk to the glowing gate in the north to begin. The banners change your hero.", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            }
            // a few prompts float over the stations themselves
            foreach (var s in g.camp.stations)
            {
                if (!hero || Hero.Flat(s.pos - hero.Pos).magnitude > 16f) continue;
                if (s.name == "Training dummy" && TrainingDummy.I && Hero.Flat(s.pos - hero.Pos).magnitude < 11f) continue;   // its board says it
                var sp = g.cam.cam.WorldToScreenPoint(s.pos + Vector3.up * 2.6f);
                if (sp.z < 0) continue;
                var r = new Rect(sp.x - 90 * k, h - sp.y - 14 * k, 180 * k, 26 * k);
                GUI.Label(r, s.name, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(15 * k), normal = { textColor = new Color(1f, 0.9f, 0.7f, 0.85f) } });
            }
            // the training dummy's own board (over the station labels near it)
            if (TrainingDummy.I) TrainingDummy.I.DrawBoard();
            DamageNumbers(g.cam.cam, k, h);
        }
    }
}
