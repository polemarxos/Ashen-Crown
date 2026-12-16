using System.Linq;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Menus, lobby, in-game HUD and end screen (IMGUI).</summary>
    public class Hud : MonoBehaviour
    {
        public bool MenuOpen;
        string ipField;
        public bool settingsOpen;
        public bool campOpen, skillsOpen;
        HeroClass skillView;
        Texture2D white;
        GUIStyle title, big, label, small, button, center, num, panel;
        float k = 1;
        static readonly Color Gold = new Color(0.93f, 0.78f, 0.45f);
        static readonly Color Panel = new Color(0.05f, 0.04f, 0.04f, 0.82f);

        void Start() { ipField = Settings.lastIp; }

        void Styles()
        {
            k = Screen.height / 1080f;
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            GUIStyle S(int size, FontStyle fs, TextAnchor a, Color c) =>
                new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(size * k), fontStyle = fs, alignment = a, normal = { textColor = c }, wordWrap = true, richText = true };
            title = S(96, FontStyle.Bold, TextAnchor.MiddleCenter, Gold);
            big = S(34, FontStyle.Bold, TextAnchor.MiddleCenter, Gold);
            label = S(22, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.9f, 0.86f, 0.8f));
            small = S(17, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.8f, 0.76f, 0.7f));
            center = S(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            num = S(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(24 * k), fontStyle = FontStyle.Bold };
            button.normal.textColor = Gold; button.hover.textColor = Color.white;
            panel = new GUIStyle();
        }

        void Box(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old; }

        void Bar(Rect r, float frac, Color c, string text = null)
        {
            Box(r, new Color(0, 0, 0, 0.7f));
            Box(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(frac), r.height - 4), c);
            if (text != null) GUI.Label(r, text, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } });
        }

        bool Button(Rect r, string text)
        {
            bool b = GUI.Button(r, text, button);
            if (b) Sfx.Ui("click");
            return b;
        }

        void Update()
        {
            var g = Game.I;
            if (Controls.Pause && g.state == GameState.Play) MenuOpen = !MenuOpen;
            if (g.offerT > 0) g.offerT -= Time.deltaTime;
            if (g.state == GameState.Play && !MenuOpen && Input.GetKeyDown(KeyCode.G)) g.TakeOffer();
            if (g.state != GameState.Play) MenuOpen = false;
        }

        void OnGUI()
        {
            Styles();
            var g = Game.I;
            GUI.depth = 0;
            switch (g.state)
            {
                case GameState.Menu: MainMenu(g); break;
                case GameState.Lobby: Lobby(g); break;
                case GameState.Play: Play(g); if (MenuOpen) Pause(g); break;
                case GameState.End: Play(g); End(g); break;
            }
            if (g.noticeT > 0 && !string.IsNullOrEmpty(g.notice) && !MenuOpen && !campOpen && !skillsOpen && !settingsOpen)
            {
                var c = GUI.color;
                float alpha = Mathf.Clamp01(g.noticeT);
                bool two = g.notice.Contains("\n");
                float nh = (two ? 112 : 62) * k, ny = Screen.height * 0.2f;
                // a soft dark band behind, and a drop shadow, so titles read on bright skies and dark caves alike
                GUI.color = new Color(1, 1, 1, alpha);
                Box(new Rect(Screen.width * 0.2f, ny - 6 * k, Screen.width * 0.6f, nh + 12 * k), new Color(0, 0, 0, 0.42f));
                var shadow = new GUIStyle(big) { normal = { textColor = new Color(0, 0, 0, 0.85f) } };
                string plain = System.Text.RegularExpressions.Regex.Replace(g.notice, "<color=[^>]*>|</color>", "");
                GUI.Label(new Rect(2 * k, ny + 2 * k, Screen.width, nh), plain, shadow);
                GUI.Label(new Rect(0, ny, Screen.width, nh), g.notice, big);
                GUI.color = c;
            }
        }

        // ------------------------------------------------------------ menus

        void MainMenu(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.35f));
            GUI.Label(new Rect(0, h * 0.12f, w, 120 * k), "ASHEN CROWN", title);
            GUI.Label(new Rect(0, h * 0.12f + 110 * k, w, 40 * k), "A co-op descent into the cursed castle", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
            float bw = 420 * k, bh = 58 * k, x = (w - bw) / 2, y = h * 0.42f;
            if (settingsOpen) { SettingsPanel(new Rect(x - 40 * k, y, bw + 80 * k, 450 * k)); return; }
            if (campOpen) { CampPanel(g); return; }
            if (Button(new Rect(x, y, bw, bh), "Play Solo")) g.HostGame(false, false); y += bh + 12 * k;
            GUI.enabled = SteamService.Ready;
            if (Button(new Rect(x, y, bw, bh), SteamService.Ready ? "Host Co-op (Steam invite)" : "Host Co-op (Steam not running)")) g.HostGame(true, false); y += bh + 12 * k;
            GUI.enabled = true;
            if (Button(new Rect(x, y, bw, bh), "Host Co-op (LAN / IP)")) g.HostGame(false, true); y += bh + 12 * k;
            ipField = GUI.TextField(new Rect(x, y, bw * 0.58f, bh), ipField, new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * k), alignment = TextAnchor.MiddleCenter });
            if (Button(new Rect(x + bw * 0.6f, y, bw * 0.4f, bh), "Join IP")) { Settings.lastIp = ipField; Settings.Save(); g.JoinIp(ipField.Trim()); }
            y += bh + 12 * k;
            if (Button(new Rect(x, y, bw * 0.32f, bh), "Camp")) campOpen = true;
            if (Button(new Rect(x + bw * 0.34f, y, bw * 0.32f, bh), "Settings")) settingsOpen = true;
            if (Button(new Rect(x + bw * 0.68f, y, bw * 0.32f, bh), "Quit")) Application.Quit();
            GUI.Label(new Rect(x, y + bh + 10 * k, bw, 30 * k), $"Souls: {Camp.souls}   ·   Best floor: {Camp.bestFloor}   ·   Wins: {Camp.wins}", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            if (Updater.Status != null) GUI.Label(new Rect(0, h - 70 * k, w, 30 * k), Updater.Status, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            GUI.Label(new Rect(12 * k, h - 34 * k, w, 30 * k), "v" + Application.version + (SteamService.Ready ? "   ·   Steam: " + SteamService.Name : "   ·   " + SteamService.Error), small);
        }

        void SettingsPanel(Rect r)
        {
            Box(r, Panel);
            float x = r.x + 20 * k, y = r.y + 16 * k, w = r.width - 40 * k;
            GUI.Label(new Rect(x, y, w, 40 * k), "Settings", big); y += 50 * k;
            if (!SteamService.Ready)
            {
                GUI.Label(new Rect(x, y, 140 * k, 34 * k), "Name", label);
                Settings.name = GUI.TextField(new Rect(x + 150 * k, y, w - 150 * k, 34 * k), Settings.name, 20, new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(20 * k) });
                y += 46 * k;
            }
            GUI.Label(new Rect(x, y, 200 * k, 30 * k), "Mouse " + Settings.sensitivity.ToString("0.00"), label);
            Settings.sensitivity = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Settings.sensitivity, 0.2f, 3f); y += 42 * k;
            GUI.Label(new Rect(x, y, 200 * k, 30 * k), "Volume " + Mathf.RoundToInt(Settings.volume * 100), label);
            Settings.volume = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Settings.volume, 0f, 1f); y += 42 * k;
            GUI.Label(new Rect(x, y, 200 * k, 30 * k), "Music " + Mathf.RoundToInt(Music.volume * 100), label);
            Music.volume = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Music.volume, 0f, 1f); y += 42 * k;
            PostFx.enabledByUser = GUI.Toggle(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), PostFx.enabledByUser, " Bloom", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            bool fs = GUI.Toggle(new Rect(x, y, w * 0.5f, 30 * k), Screen.fullScreen, " Fullscreen", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            if (fs != Screen.fullScreen) Screen.fullScreen = fs;
            y += 40 * k;
            PostFx.aoByUser = GUI.Toggle(new Rect(x, y, w, 30 * k), PostFx.aoByUser, " Ambient occlusion", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            y += 50 * k;
            if (Button(new Rect(x, y, w, 50 * k), "Back")) { Settings.Save(); settingsOpen = false; }
        }

        void Lobby(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.45f));
            GUI.Label(new Rect(0, 30 * k, w, 70 * k), "The Party", big);
            if (g.me == null)
            {
                GUI.Label(new Rect(0, h * 0.45f, w, 50 * k), g.net != null ? g.net.Status : "Connecting...", center);
                if (Button(new Rect(w / 2 - 150 * k, h * 0.55f, 300 * k, 54 * k), "Cancel")) g.Leave();
                return;
            }
            // player list
            float px = 60 * k, py = 120 * k;
            foreach (var p in g.players)
            {
                var def = ClassDef.Get(p.cls);
                Box(new Rect(px, py, 420 * k, 64 * k), Panel);
                Box(new Rect(px, py, 8 * k, 64 * k), def.color);
                GUI.Label(new Rect(px + 20 * k, py + 4 * k, 400 * k, 30 * k), $"<b>{p.name}</b>{(p.pid == 0 ? "  (host)" : "")}", label);
                GUI.Label(new Rect(px + 20 * k, py + 36 * k, 400 * k, 26 * k), def.name + " · " + def.role, small);
                py += 72 * k;
            }
            for (int i = g.players.Count; i < 4; i++)
            {
                Box(new Rect(px, py, 420 * k, 64 * k), new Color(0, 0, 0, 0.4f));
                GUI.Label(new Rect(px + 20 * k, py + 18 * k, 400 * k, 30 * k), "<i>empty</i>", small);
                py += 72 * k;
            }
            py += 10 * k;
            if (g.IsHost && g.net is SteamTransport)
            { if (Button(new Rect(px, py, 420 * k, 52 * k), "Invite Steam friends")) SteamService.Invite(); py += 62 * k; }
            if (g.IsHost && g.net is UdpTransport)
            {
                GUI.Label(new Rect(px, py, 420 * k, 80 * k), "Friends join with your IP and UDP port " + Settings.port + ":\n" + LocalIps(), small);
                py += 84 * k;
            }
            if (g.IsHost) { if (Button(new Rect(px, py, 420 * k, 60 * k), "Begin the descent")) g.StartRun(); py += 70 * k; }
            else { GUI.Label(new Rect(px, py, 420 * k, 40 * k), "Waiting for the host to start...", label); py += 50 * k; }
            if (Button(new Rect(px, py, 135 * k, 48 * k), "Camp")) campOpen = true;
            int pts = Skills.Points(g.me.cls);
            if (Button(new Rect(px + 142 * k, py, 135 * k, 48 * k), pts > 0 ? $"Skills ({pts})" : "Skills")) { skillsOpen = true; skillView = g.me.cls; }
            if (Button(new Rect(px + 284 * k, py, 136 * k, 48 * k), "Leave")) g.Leave();
            if (campOpen) { CampPanel(g); return; }
            if (skillsOpen) { SkillsPanel(g); return; }

            // class cards
            float cx = 540 * k, cw = (w - cx - 60 * k) / 2 - 10 * k, ch = (h - 180 * k) / 2 - 10 * k;
            for (int i = 0; i < 4; i++)
            {
                var def = ClassDef.All[i];
                var r = new Rect(cx + (i % 2) * (cw + 20 * k), 120 * k + (i / 2) * (ch + 20 * k), cw, ch);
                bool sel = g.me.cls == def.id;
                Box(r, sel ? new Color(0.16f, 0.12f, 0.08f, 0.92f) : Panel);
                Box(new Rect(r.x, r.y, r.width, 6 * k), sel ? def.color : def.color * 0.5f);
                GUI.Label(new Rect(r.x + 16 * k, r.y + 14 * k, r.width, 40 * k), $"<size={Mathf.RoundToInt(30 * k)}><b>{def.name}</b></size>  {def.role} · {def.hp} health", label);
                GUI.Label(new Rect(r.xMax - 176 * k, r.y + 18 * k, 160 * k, 30 * k), $"Level {Skills.Level(def.id)}", new GUIStyle(label) { alignment = TextAnchor.UpperRight, normal = { textColor = Gold } });
                float ay = r.y + 60 * k;
                GUI.Label(new Rect(r.x + 16 * k, ay, r.width - 32 * k, 26 * k), $"<b>{Controls.SlotKeys[0]}</b>  {def.basic.name}", small); ay += 28 * k;
                for (int a = 0; a < 4; a++)
                {
                    var ab = def.abilities[a];
                    GUI.Label(new Rect(r.x + 16 * k, ay, r.width - 32 * k, 48 * k), $"<b>{Controls.SlotKeys[a + 1]}</b>  <color=#eec777>{ab.name}</color>  {ab.desc}  <i>({ab.cooldown:0}\u00a0s)</i>", small);
                    ay += 50 * k;
                }
                if (!sel && Button(new Rect(r.xMax - 170 * k, r.yMax - 56 * k, 150 * k, 44 * k), "Choose")) g.SetClass(def.id);
            }
        }

        void SkillsPanel(Game g)
        {
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 640 * k, 60 * k, 1280 * k, h - 120 * k);
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.55f));
            Box(r, Panel);
            var c = skillView;
            var def = ClassDef.Get(c);
            int lv = Skills.Level(c, out int into, out int need), pts = Skills.Points(c);
            GUI.Label(new Rect(r.x, r.y + 12 * k, r.width, 50 * k), def.name + " skill tree", big);
            // class tabs
            for (int i = 0; i < 4; i++)
            {
                var cd = ClassDef.All[i];
                var tr = new Rect(r.x + 24 * k + i * 172 * k, r.y + 70 * k, 164 * k, 40 * k);
                if (cd.id == c) Box(new Rect(tr.x, tr.yMax - 4 * k, tr.width, 4 * k), cd.color);
                if (GUI.Button(tr, $"{cd.name} · {Skills.Level(cd.id)}", new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(17 * k), fontStyle = cd.id == c ? FontStyle.Bold : FontStyle.Normal })) { skillView = cd.id; Sfx.Ui("click"); }
            }
            // level and xp bar
            var xb = new Rect(r.xMax - 520 * k, r.y + 74 * k, 360 * k, 18 * k);
            Box(xb, new Color(0, 0, 0, 0.5f));
            Box(new Rect(xb.x, xb.y, xb.width * into / Mathf.Max(1, need), xb.height), Gold * 0.8f);
            GUI.Label(new Rect(xb.x, xb.yMax + 2 * k, 372 * k, 24 * k), $"Level {lv}  ·  {into} / {need} XP  ·  <b>{pts}</b> point{(pts == 1 ? "" : "s")}", small);
            GUI.enabled = g.state != GameState.Play && Skills.Spent(c) > 0;
            if (Button(new Rect(r.xMax - 140 * k, r.y + 70 * k, 116 * k, 40 * k), "Reset")) { Skills.Reset(c); g.SendLoadout(); Sfx.Ui("click"); }
            GUI.enabled = true;

            // three branches, four tiers each
            var tree = Skills.Tree(c);
            float top = r.y + 130 * k, colW = (r.width - 80 * k) / 3, rowH = (r.height - 230 * k) / 4;
            for (int b = 0; b < 3; b++)
            {
                float x0 = r.x + 24 * k + b * (colW + 16 * k);
                GUI.Label(new Rect(x0, top, colW, 30 * k), $"<b>{Skills.Branches[b]}</b>", new GUIStyle(label) { alignment = TextAnchor.UpperCenter, normal = { textColor = Gold } });
                for (int t = 0; t < 4; t++)
                {
                    int idx = b * 4 + t;
                    var n = tree[idx];
                    int rk = Skills.Rank(c, idx);
                    var nr = new Rect(x0, top + 36 * k + t * rowH, colW, rowH - 14 * k);
                    bool open = t == 0 || Skills.Rank(c, idx - 1) > 0;
                    Box(nr, rk > 0 ? new Color(0.2f, 0.15f, 0.07f, 0.95f) : open ? new Color(0, 0, 0, 0.45f) : new Color(0, 0, 0, 0.7f));
                    if (rk > 0) Box(new Rect(nr.x, nr.y, 5 * k, nr.height), Gold);
                    if (t > 0) Box(new Rect(nr.center.x - 2 * k, nr.y - 14 * k, 4 * k, 14 * k), Skills.Rank(c, idx - 1) > 0 ? Gold * 0.8f : new Color(0.3f, 0.3f, 0.3f, 0.6f));
                    string kind = n.kind switch { SkillKind.Stat => "Stat", SkillKind.Upgrade => "Ability upgrade", SkillKind.Passive => "Passive", _ => "Ability swap" };
                    GUI.Label(new Rect(nr.x + 14 * k, nr.y + 6 * k, nr.width - 120 * k, 36 * k), $"<b>{n.name}</b>  <color=#999999>{kind}</color>", open ? label : new GUIStyle(label) { normal = { textColor = new Color(0.55f, 0.55f, 0.55f) } });
                    GUI.Label(new Rect(nr.xMax - 110 * k, nr.y + 8 * k, 96 * k, 26 * k), new string('■', rk) + new string('□', n.max - rk), new GUIStyle(label) { alignment = TextAnchor.UpperRight, normal = { textColor = Gold } });
                    GUI.Label(new Rect(nr.x + 14 * k, nr.y + 40 * k, nr.width - 28 * k, nr.height - 84 * k), Skills.Describe(c, n), new GUIStyle(small) { wordWrap = true });
                    if (rk < n.max)
                    {
                        GUI.enabled = Skills.CanBuy(c, idx) && g.state != GameState.Play;
                        if (Button(new Rect(nr.xMax - 164 * k, nr.yMax - 44 * k, 150 * k, 36 * k), rk == 0 ? "Learn" : "Improve")) { if (Skills.Buy(c, idx)) { Sfx.Ui("heal"); g.SendLoadout(); } }
                        GUI.enabled = true;
                    }
                }
            }
            GUI.Label(new Rect(r.x + 24 * k, r.yMax - 60 * k, r.width - 380 * k, 50 * k), "Each class levels up on its own. XP is earned at the end of a run: every floor cleared, plus a big bonus for breaking the crown. One point per level.", new GUIStyle(small) { wordWrap = true });
            if (Button(new Rect(r.xMax - 324 * k, r.yMax - 66 * k, 300 * k, 52 * k), "Back")) skillsOpen = false;
        }

        void CampPanel(Game g)
        {
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 520 * k, 90 * k, 1040 * k, h - 180 * k);
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.5f));
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 14 * k, r.width, 50 * k), "The Camp", big);
            GUI.Label(new Rect(r.x, r.y + 60 * k, r.width, 30 * k), $"Souls: {Camp.souls}   ·   Upgrades last forever and apply to every run", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            float y = r.y + 110 * k, rowH = (r.height - 190 * k) / UpgradeDef.All.Length;
            foreach (var u in UpgradeDef.All)
            {
                int lv = Camp.Level(u.id), max = u.cost.Length;
                Box(new Rect(r.x + 20 * k, y, r.width - 40 * k, rowH - 8 * k), new Color(0, 0, 0, 0.35f));
                GUI.Label(new Rect(r.x + 36 * k, y + 2 * k, 520 * k, 30 * k), $"<b>{u.name}</b>", label);
                GUI.Label(new Rect(r.x + 36 * k, y + 30 * k, 600 * k, 26 * k), u.desc, small);
                string pips = new string('■', lv) + new string('□', max - lv);
                GUI.Label(new Rect(r.x + 560 * k, y + 6 * k, 200 * k, 30 * k), pips, new GUIStyle(label) { normal = { textColor = Gold } });
                if (Camp.Maxed(u.id)) GUI.Label(new Rect(r.xMax - 240 * k, y + 6 * k, 200 * k, 30 * k), "maxed", new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
                else
                {
                    GUI.enabled = Camp.souls >= Camp.NextCost(u.id) && g.state != GameState.Play;
                    if (Button(new Rect(r.xMax - 240 * k, y + 2 * k, 200 * k, rowH - 16 * k), $"Buy · {Camp.NextCost(u.id)}"))
                    { if (Camp.Buy(u.id)) { Sfx.Ui("heal"); g.SendLoadout(); } }
                    GUI.enabled = true;
                }
                y += rowH;
            }
            if (Button(new Rect(r.x + r.width / 2 - 150 * k, r.yMax - 70 * k, 300 * k, 52 * k), "Back")) campOpen = false;
        }

        static string LocalIps()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                return string.Join("  ", host.AddressList.Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(a => a.ToString()));
            }
            catch { return "(see ipconfig)"; }
        }

        void Pause(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.6f));
            float bw = 420 * k, bh = 56 * k, x = (w - bw) / 2, y = h * 0.35f;
            if (settingsOpen) { SettingsPanel(new Rect(x - 40 * k, y, bw + 80 * k, 450 * k)); return; }
            GUI.Label(new Rect(0, y - 90 * k, w, 60 * k), "Paused", big);
            if (g.me != null)
            {
                float gy = 100 * k + (g.me.relics.Count > 0 ? 56 * k + g.me.relics.Count * 30 * k : 0);
                var gr = new Rect(30 * k, gy, 640 * k, 110 * k);
                Box(gr, Panel);
                GUI.Label(new Rect(gr.x + 14 * k, gr.y + 8 * k, gr.width, 30 * k), "<b>Your gear</b>", label);
                for (int sl = 0; sl < 2; sl++)
                {
                    var it = g.me.gear[sl];
                    string line = it.valid ? $"<color=#{ColorUtility.ToHtmlStringRGB(Gear.RarityColor(it.rarity))}>{it.Name(g.me.cls)}</color>  {it.Describe()}" : (sl == 0 ? "Starting weapon" : "Starting armour");
                    GUI.Label(new Rect(gr.x + 14 * k, gr.y + 40 * k + sl * 32 * k, gr.width - 20 * k, 30 * k), line, small);
                }
            }
            if (g.me != null && g.me.relics.Count > 0)
            {
                var rr = new Rect(30 * k, 100 * k, 640 * k, 46 * k + g.me.relics.Count * 30 * k);
                Box(rr, Panel);
                GUI.Label(new Rect(rr.x + 14 * k, rr.y + 8 * k, rr.width, 30 * k), "<b>Your relics</b>", label);
                float ry = rr.y + 40 * k;
                foreach (var rel in g.me.relics)
                {
                    var d = RelicDef.Get(rel);
                    GUI.Label(new Rect(rr.x + 14 * k, ry, rr.width - 20 * k, 30 * k), $"<color=#eec777>{d.name}</color>  {d.desc}", small);
                    ry += 30 * k;
                }
            }
            if (Button(new Rect(x, y, bw, bh), "Resume")) MenuOpen = false; y += bh + 12 * k;
            if (Button(new Rect(x, y, bw, bh), "Settings")) settingsOpen = true; y += bh + 12 * k;
            if (g.IsHost && Button(new Rect(x, y, bw, bh), "Abandon run")) { MenuOpen = false; g.HostGameEnd(false); }
            if (g.IsHost) y += bh + 12 * k;
            if (Button(new Rect(x, y, bw, bh), "Leave to menu")) { MenuOpen = false; g.Leave(); }
            y += bh + 30 * k;
            GUI.Label(new Rect(x - 100 * k, y, bw + 200 * k, 200 * k),
                "WASD move · Mouse look · Space/Shift dodge · LMB attack · Q/RMB, E, C abilities · R ultimate · F use · G take gear · Tab lock on", new GUIStyle(small) { alignment = TextAnchor.UpperCenter });
        }

        void End(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.65f));
            GUI.Label(new Rect(0, h * 0.3f, w, 120 * k), g.won ? "THE CROWN IS BROKEN" : "YOUR PARTY HAS FALLEN", title);
            GUI.Label(new Rect(0, h * 0.3f + 120 * k, w, 90 * k), (g.won ? "The Ashen King is dead. Ashes settle over the throne." : $"You fell in {g.castle.biome.name} (floor {g.floor + 1} of {Castle.FloorsPerAct}).") + $"\nSouls gathered: {Camp.runSouls}  (total {Camp.souls}) · spend them at the Camp", new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
            if (g.me != null)
            {
                var cd = ClassDef.Get(g.me.cls);
                string lvl = Skills.lastLevelsUp > 0 ? $"  ·  <color=#eec777><b>Level up! {cd.name} is now level {Skills.Level(g.me.cls)}</b></color> (spend points in Skills)" : $"  ·  {cd.name} level {Skills.Level(g.me.cls)}";
                GUI.Label(new Rect(0, h * 0.3f + 196 * k, w, 34 * k), $"+{Skills.lastGain} XP{lvl}", new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
            }
            float bw = 420 * k, x = (w - bw) / 2, y = h * 0.6f;
            if (g.IsHost)
            {
                if (Button(new Rect(x, y, bw, 58 * k), g.net != null ? "Back to the party" : "Back to the menu")) g.BackToLobby();
            }
            else GUI.Label(new Rect(0, y, w, 40 * k), "Waiting for the host...", center);
            if (Button(new Rect(x, y + 70 * k, bw, 50 * k), "Leave")) g.Leave();
        }

        // ------------------------------------------------------------ play HUD

        void Play(Game g)
        {
            var hero = g.me?.hero;
            float w = Screen.width, h = Screen.height;
            var cam = g.cam.cam;

            // enemy bars
            foreach (var e in g.enemies.Values)
            {
                if (!e || !e.Alive || e.def.boss) continue;
                if (e.hpShowT <= 0 && e != g.cam.Locked) continue;
                var sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up * (e.rig.height + 0.35f));
                if (sp.z < 0 || sp.z > 30) continue;
                float bw = 70 * k;
                Bar(new Rect(sp.x - bw / 2, h - sp.y, bw, 9 * k), e.hp / e.maxHp, new Color(0.75f, 0.12f, 0.1f));
            }
            // lock marker
            if (g.cam.Locked)
            {
                var sp = cam.WorldToScreenPoint(g.cam.Locked.transform.position + Vector3.up * g.cam.Locked.rig.height * 0.55f);
                if (sp.z > 0) { GUI.Label(new Rect(sp.x - 30 * k, h - sp.y - 30 * k, 60 * k, 60 * k), "◇", new GUIStyle(big) { fontSize = Mathf.RoundToInt(44 * k), normal = { textColor = new Color(1f, 0.85f, 0.4f) } }); }
            }
            // ally names
            foreach (var p in g.players)
            {
                if (p.local || !p.hero) continue;
                var sp = cam.WorldToScreenPoint(p.hero.Pos + Vector3.up * 2.2f);
                if (sp.z < 0 || sp.z > 50) continue;
                GUI.Label(new Rect(sp.x - 100 * k, h - sp.y - 24 * k, 200 * k, 24 * k), p.name + (p.hero.down ? " (fallen)" : ""), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = p.hero.def.color } });
                Bar(new Rect(sp.x - 40 * k, h - sp.y, 80 * k, 7 * k), p.hero.hp / p.hero.maxHp, new Color(0.3f, 0.75f, 0.3f));
            }
            // damage numbers
            for (int i = Fx.numbers.Count - 1; i >= 0; i--)
            {
                var n = Fx.numbers[i];
                n.t += Time.deltaTime;
                Fx.numbers[i] = n;
                if (n.t > 1.1f) { Fx.numbers.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(n.pos + Vector3.up * n.t * 0.9f);
                if (sp.z < 0) continue;
                var st = new GUIStyle(num) { fontSize = Mathf.RoundToInt(26 * k * n.size), normal = { textColor = new Color(n.col.r, n.col.g, n.col.b, 1 - Mathf.Clamp01((n.t - 0.6f) / 0.5f)) } };
                var sh = new GUIStyle(st) { normal = { textColor = new Color(0, 0, 0, st.normal.textColor.a * 0.8f) } };
                GUI.Label(new Rect(sp.x - 59 * k, h - sp.y - 19 * k, 120 * k, 40 * k), n.text, sh);
                GUI.Label(new Rect(sp.x - 60 * k, h - sp.y - 20 * k, 120 * k, 40 * k), n.text, st);
            }

            // crosshair
            if (!g.cam.Locked) Box(new Rect(w / 2 - 2 * k, h / 2 - 2 * k, 4 * k, 4 * k), new Color(1, 1, 1, 0.7f));

            // party frames
            float fy = 20 * k;
            foreach (var p in g.players)
            {
                if (!p.hero) continue;
                Box(new Rect(20 * k, fy, 260 * k, 46 * k), Panel);
                Box(new Rect(20 * k, fy, 5 * k, 46 * k), p.hero.def.color);
                GUI.Label(new Rect(32 * k, fy + 2 * k, 240 * k, 22 * k), p.name + (p.hero.down ? "  <color=#ff6655>fallen</color>" : ""), small);
                Bar(new Rect(32 * k, fy + 25 * k, 238 * k, 14 * k), p.hero.hp / p.hero.maxHp, new Color(0.65f, 0.12f, 0.1f));
                fy += 52 * k;
            }

            // floor / objective
            string obj = Objective(g, hero);
            GUI.Label(new Rect(w - 520 * k, 20 * k, 500 * k, 30 * k), $"<b>{g.castle.biome.name}</b>  ·  Floor {g.floor + 1} / {Castle.FloorsPerAct}", new GUIStyle(label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(w - 520 * k, 50 * k, 500 * k, 60 * k), obj, new GUIStyle(small) { alignment = TextAnchor.UpperRight });
            if (g.dmgMul > 1 || g.cdMul < 1 || g.hpBonus > 0 || g.staminaBonus > 0)
                GUI.Label(new Rect(w - 520 * k, 80 * k, 500 * k, 30 * k), $"Blessings: dmg ×{g.dmgMul:0.00} · cd ×{g.cdMul:0.00} · +{g.hpBonus} hp · +{g.staminaBonus} stamina", new GUIStyle(small) { alignment = TextAnchor.UpperRight });

            // boss bar
            var boss = g.FindBoss();
            if (boss)
            {
                float bw = w * 0.5f;
                GUI.Label(new Rect(0, 24 * k, w, 34 * k), boss.def.name, big);
                Bar(new Rect((w - bw) / 2, 62 * k, bw, 20 * k), boss.hp / boss.maxHp, new Color(0.8f, 0.3f, 0.08f));
            }

            if (!hero) return;
            // health & stamina
            Bar(new Rect(40 * k, h - 110 * k, 420 * k, 30 * k), hero.hp / hero.maxHp, new Color(0.7f, 0.1f, 0.08f), $"{Mathf.CeilToInt(hero.hp)} / {Mathf.RoundToInt(hero.maxHp)}");
            Bar(new Rect(40 * k, h - 72 * k, 420 * k, 16 * k), hero.stamina / hero.maxStamina, new Color(0.75f, 0.68f, 0.25f));
            if (g.me.relics.Count > 0)
            {
                float rx = 40 * k, ry = h - 186 * k;
                foreach (var rel in g.me.relics)
                {
                    var d = RelicDef.Get(rel);
                    var st = new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k), alignment = TextAnchor.MiddleCenter };
                    float tw = st.CalcSize(new GUIContent(d.name)).x + 14 * k;
                    if (rx + tw > 470 * k) { rx = 40 * k; ry -= 26 * k; }
                    Box(new Rect(rx, ry, tw, 22 * k), d.combo ? new Color(0.25f, 0.16f, 0.05f, 0.85f) : Panel);
                    GUI.Label(new Rect(rx, ry, tw, 22 * k), d.name, st);
                    rx += tw + 6 * k;
                }
            }
            GUI.Label(new Rect(w - 220 * k, h - 40 * k, 200 * k, 30 * k), $"Souls {Camp.runSouls}", new GUIStyle(small) { alignment = TextAnchor.MiddleRight, normal = { textColor = Gold } });
            string buffs = (hero.guardT > 0 ? "Guard  " : "") + (hero.tauntT > 0 ? "Taunt  " : "") + (hero.vanishT > 0 ? "Vanished  " : "");
            if (buffs.Length > 0) GUI.Label(new Rect(40 * k, h - 150 * k, 420 * k, 30 * k), buffs, label);

            // ability slots
            float sw = 96 * k, gap = 10 * k, sx = w / 2 - (5 * sw + 4 * gap) / 2, sy = h - sw - 30 * k;
            for (int s = 0; s < 5; s++)
            {
                var ab = hero.Ability(s);
                var r = new Rect(sx + s * (sw + gap), sy, sw, sw);
                Box(r, Panel);
                Box(new Rect(r.x, r.y, r.width, 4 * k), hero.def.color * (s == 4 ? 1f : 0.7f));
                GUI.Label(new Rect(r.x + 4 * k, r.y + 8 * k, r.width - 8 * k, 50 * k), ab.name, new GUIStyle(small) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(14 * k) });
                GUI.Label(new Rect(r.x, r.yMax - 28 * k, r.width, 24 * k), Controls.SlotKeys[s], new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
                if (hero.cd[s] > 0)
                {
                    float f = hero.cd[s] / Mathf.Max(0.01f, hero.cdMax[s]);
                    Box(new Rect(r.x, r.y + r.height * (1 - f), r.width, r.height * f), new Color(0, 0, 0, 0.65f));
                    if (s > 0) GUI.Label(r, Mathf.CeilToInt(hero.cd[s]).ToString(), center);
                }
            }

            // interact prompt
            if (g.FindInteract(hero.Pos, out var what) != null)
                GUI.Label(new Rect(w * 0.1f, h * 0.62f, w * 0.8f, 40 * k), "<b>F</b>  " + what, new GUIStyle(center) { wordWrap = true });
            if (hero.down) GUI.Label(new Rect(0, h * 0.4f, w, 50 * k), "You have fallen. Your allies must clear the room.", center);
            if (g.offerT > 0 && g.offerSlot >= 0 && g.me.offer[g.offerSlot].valid)
            {
                var off = g.me.offer[g.offerSlot];
                var cur = g.me.gear[g.offerSlot];
                var pr = new Rect(w / 2 - 330 * k, h - 250 * k, 660 * k, 92 * k);
                Box(pr, Panel);
                Box(new Rect(pr.x, pr.y, 6 * k, pr.height), Gear.RarityColor(off.rarity));
                string hex = ColorUtility.ToHtmlStringRGB(Gear.RarityColor(off.rarity));
                GUI.Label(new Rect(pr.x + 18 * k, pr.y + 6 * k, pr.width - 30 * k, 30 * k), $"Found: <b><color=#{hex}>{off.Name(g.me.cls)}</color></b>", label);
                GUI.Label(new Rect(pr.x + 18 * k, pr.y + 36 * k, pr.width - 30 * k, 26 * k), off.Describe(), small);
                GUI.Label(new Rect(pr.x + 18 * k, pr.y + 62 * k, pr.width - 30 * k, 26 * k),
                    $"<b><color=#eec777>[G] Equip</color></b>   ·   now: {(cur.valid ? cur.Name(g.me.cls) : "starting gear")}   ·   {Mathf.CeilToInt(g.offerT)} s", small);
            }
        }

        string Objective(Game g, Hero hero)
        {
            if (!hero) return "";
            int room = g.castle.RoomAt(hero.Pos);
            for (int i = 0; i < g.roomState.Length; i++)
                if (g.roomState[i] == 1)
                {
                    int alive = g.enemies.Values.Count(e => e && e.Alive && e.room == i);
                    if (g.castle.rooms[i].type == RoomType.Arena) return $"Survive the arena · {Mathf.Max(0, Mathf.CeilToInt(g.arenaEnd - Time.time))} s";
                    return $"Survive the fight · {alive} enemies";
                }
            int boss = g.castle.rooms.FindIndex(r => r.type == RoomType.Boss);
            if (boss >= 0 && g.roomState[boss] >= 2 && g.nextAreas.Length > 0) return "Step through a portal to go on";
            var bossName = EnemyDef.Get(g.castle.biome.boss).name;
            return g.castle.FinalFloor ? "Find the throne room" : $"Find and defeat {bossName}";
        }
    }
}
