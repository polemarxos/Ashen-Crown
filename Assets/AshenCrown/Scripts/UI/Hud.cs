using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Menus, lobby, in-game HUD and end screen (IMGUI).</summary>
    public partial class Hud : MonoBehaviour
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

        // ------------------------------------------------------------ photo mode

        public bool photo;
        string shotMsg; float shotMsgT;

        public void SetPhoto(bool on)
        {
            var g = Game.I;
            photo = on;
            g.cam.SetPhoto(on);
            // solo games freeze while you take pictures; co-op keeps running for everyone else
            Time.timeScale = on && g.net == null ? 0f : 1f;
        }

        /// <summary>Letterbox bars and the boss's name during its intro.</summary>
        void IntroHud(Game g)
        {
            float w = Screen.width, h = Screen.height;
            var cr = g.cam;
            float u = 1f - cr.introT / cr.introDur;
            float bar = h * 0.11f * Mathf.Clamp01(Mathf.Min(u / 0.15f, (1f - u) / 0.12f));
            Box(new Rect(0, 0, w, bar), Color.black);
            Box(new Rect(0, h - bar, w, bar), Color.black);
            if (!cr.introBoss) return;
            float a = Mathf.Clamp01((u - 0.3f) / 0.15f) * Mathf.Clamp01((1f - u) / 0.15f);
            // a soft dark band so the name reads on snow and bright fire too
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f, bh = 150 * k * (1f - t * 0.55f);
                Box(new Rect(0, h * 0.68f + 62 * k - bh / 2, w, bh), new Color(0, 0, 0, 0.11f * a));
            }
            var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
            GUI.Label(new Rect(0, h * 0.68f, w, 90 * k), cr.introBoss.def.name.ToUpperInvariant(), new GUIStyle(title) { fontSize = Mathf.RoundToInt(64 * k) });
            GUI.Label(new Rect(0, h * 0.68f + 82 * k, w, 40 * k), "Lord of " + (g.castle.biome.name.StartsWith("The ") ? "the " + g.castle.biome.name.Substring(4) : g.castle.biome.name), new GUIStyle(big) { fontSize = Mathf.RoundToInt(24 * k), normal = { textColor = new Color(0.85f, 0.8f, 0.72f) } });
            GUI.color = c;
        }

        void PhotoHud()
        {
            if (Controls.Shot && Event.current.type == EventType.Repaint) TakeShot();
            float w = Screen.width, h = Screen.height;
            if (shotMsgT > 0) { shotMsgT -= Time.unscaledDeltaTime; GUI.Label(new Rect(0, h - 80 * k, w, 30 * k), shotMsg, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter }); }
            if (hideHint) return;
            GUI.Label(new Rect(20 * k, 16 * k, w, 30 * k), Controls.UsingPad
                ? "Photo mode  ·  L stick move · R stick look · LB/RB down/up · A take picture · Y hide this · Back exit"
                : "Photo mode  ·  WASD move · mouse look · Q/E down/up · Shift fast · F12/Enter take picture · H hide this · P exit", new GUIStyle(small) { normal = { textColor = new Color(1, 1, 1, 0.8f) } });
        }
        bool hideHint;

        void TakeShot()
        {
            var dir = System.IO.Path.Combine(Application.persistentDataPath, "Screenshots");
            System.IO.Directory.CreateDirectory(dir);
            var file = System.IO.Path.Combine(dir, "AshenCrown_" + System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
            bool had = hideHint; hideHint = true;
            StartCoroutine(Capture(file, had));
        }

        System.Collections.IEnumerator Capture(string file, bool had)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(file);
            hideHint = had;
            shotMsg = "Saved " + file; shotMsgT = 4f;
            Sfx.Ui("chime");
        }

        void Styles()
        {
            k = Screen.height / 1080f;
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            // text in Alegreya Sans (its bold cut for bold styles), titles in Cinzel (UiSkin)
            GUIStyle S(int size, FontStyle fs, TextAnchor a, Color c) =>
                new GUIStyle(GUI.skin.label) { font = fs == FontStyle.Bold && UiSkin.BodyBold ? UiSkin.BodyBold : UiSkin.Body, fontSize = Mathf.RoundToInt(size * 1.08f * k), fontStyle = UiSkin.Body ? FontStyle.Normal : fs, alignment = a, normal = { textColor = c }, wordWrap = true, richText = true };
            GUIStyle T(int size, Color c) =>
                new GUIStyle(GUI.skin.label) { font = UiSkin.Title, fontSize = Mathf.RoundToInt(size * (UiSkin.Title ? 0.9f : 1f) * k), fontStyle = UiSkin.Title ? FontStyle.Normal : FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = c }, wordWrap = true, richText = true };
            title = T(96, Gold);
            big = T(34, Gold);
            label = S(22, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.9f, 0.86f, 0.8f));
            small = S(17, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.8f, 0.76f, 0.7f));
            center = S(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            num = S(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(21 * k) };
            panel = new GUIStyle();
        }

        /// <summary>A filled rectangle; the menu panel colour draws the framed panel (UiSkin) instead.</summary>
        void Box(Rect r, Color c)
        {
            if (c == Panel && UiSkin.PanelStyle != null) { if (Event.current.type == EventType.Repaint) UiSkin.PanelStyle.Draw(r, false, false, false, false); return; }
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        /// <summary>An inset slot with a bronze line (hot: lit gold); `edge` paints a coloured inner border (rarity).</summary>
        void Slot(Rect r, bool hot, Color? edge = null)
        {
            if (Event.current.type == EventType.Repaint) (hot ? UiSkin.SlotHot : UiSkin.SlotStyle)?.Draw(r, false, false, false, false);
            if (edge.HasValue)
            {
                var e = edge.Value; e.a = hot ? 0.95f : 0.6f;
                float t = 2 * k;
                Box(new Rect(r.x + 3 * k, r.y + 3 * k, r.width - 6 * k, t), e); Box(new Rect(r.x + 3 * k, r.yMax - 3 * k - t, r.width - 6 * k, t), e);
                Box(new Rect(r.x + 3 * k, r.y + 3 * k, t, r.height - 6 * k), e); Box(new Rect(r.xMax - 3 * k - t, r.y + 3 * k, t, r.height - 6 * k), e);
            }
        }

        /// <summary>A bar in a framed inset: gradient fill, a gloss on the upper half, a bright tip.</summary>
        void Bar(Rect r, float frac, Color c, string text = null)
        {
            if (Event.current.type == EventType.Repaint && UiSkin.BarBack != null) UiSkin.BarBack.Draw(r, false, false, false, false);
            else Box(r, new Color(0, 0, 0, 0.7f));
            float p = Mathf.Max(2f, 3f * k);
            var fr = new Rect(r.x + p, r.y + p, (r.width - 2 * p) * Mathf.Clamp01(frac), r.height - 2 * p);
            if (fr.width > 0.5f)
            {
                var old = GUI.color;
                GUI.color = c; GUI.DrawTexture(fr, UiSkin.BarFill ? UiSkin.BarFill : white);
                GUI.color = Color.white;
                if (UiSkin.Gloss) GUI.DrawTexture(new Rect(fr.x, fr.y, fr.width, fr.height * 0.5f), UiSkin.Gloss);
                GUI.color = new Color(1f, 0.95f, 0.8f, 0.55f); GUI.DrawTexture(new Rect(fr.xMax - 2 * k, fr.y, 2 * k, fr.height), white);
                GUI.color = old;
            }
            if (text != null)
            {
                var st = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0, 0, 0, 0.8f) } };
                GUI.Label(new Rect(r.x + 1.5f * k, r.y + 1.5f * k, r.width, r.height), text, st);
                st.normal.textColor = Color.white;
                GUI.Label(r, text, st);
            }
        }

        // gamepad cursor for menus: the left stick moves it, A clicks the button under it
        Vector2 padCursor = new Vector2(-1, -1);
        bool padClick;
        bool PadMenus => Controls.UsingPad && ((Game.I.state != GameState.Play && !Game.I.InCamp) || MenuOpen || PanelOpen);

        bool Button(Rect r, string text)
        {
            bool hot = PadMenus && r.Contains(padCursor);
            var st = Fit(hot ? new GUIStyle(button) { normal = button.hover } : button, text, r.width);
            bool b = GUI.Button(r, text, st);
            if (hot && padClick && Event.current.type == EventType.Repaint) { padClick = false; b = true; }
            if (b) Sfx.Ui("click");
            return b;
        }

        /// <summary>The style with its font shrunk until the text fits the width (Cinzel runs wide).</summary>
        GUIStyle Fit(GUIStyle st, string text, float width)
        {
            var c = new GUIContent(text);
            if (st.CalcSize(c).x <= width - 4) return st;
            var s = new GUIStyle(st);
            while (s.fontSize > 9 && s.CalcSize(c).x > width - 4) s.fontSize--;
            return s;
        }

        /// <summary>A pressed-looking button for option rows (graphics preset, frame cap).</summary>
        bool Toggle(Rect r, bool on, string text)
        {
            if (on) { GUI.Button(r, text, Fit(new GUIStyle(button) { normal = button.onNormal, hover = button.onHover }, text, r.width)); return false; }
            return Button(r, text) && !on;
        }

        void Update()
        {
            var g = Game.I;
            CampKeys(g);
            if (Controls.Pause && invOpen) invOpen = false;
            else if (Controls.Pause && g.state == GameState.Play && !photo) MenuOpen = !MenuOpen;
            // pad cursor
            if (PadMenus)
            {
                if (padCursor.x < 0) padCursor = new Vector2(Screen.width / 2f, Screen.height / 2f);
                var mv = Controls.Move(0f);
                padCursor += new Vector2(mv.x, -mv.z) * 900f * k * Time.unscaledDeltaTime;
                padCursor.x = Mathf.Clamp(padCursor.x, 0, Screen.width); padCursor.y = Mathf.Clamp(padCursor.y, 0, Screen.height);
                if (Controls.PadConfirm) padClick = true;
            }
            // photo mode (P / Back): free camera, no HUD
            if (Controls.Photo && (g.state == GameState.Play || photo) && !MenuOpen) SetPhoto(!photo);
            if (photo && (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.JoystickButton3))) hideHint = !hideHint;
            if (photo && g.state != GameState.Play) SetPhoto(false);
            if (photo && Input.GetKeyDown(KeyCode.Escape)) SetPhoto(false);
            if (g.offerT > 0) g.offerT -= Time.deltaTime;
            // G / D-pad down takes what was just found; I (or D-pad down with nothing on offer) opens the bag
            bool offering = g.offerT > 0 && g.offerSlot >= 0 && g.me != null && g.me.offer[g.offerSlot].valid;
            if (g.state == GameState.Play && !MenuOpen && !photo)
            {
                if (Controls.Inventory || (Controls.UsingPad && Controls.TakeGear && !offering && !invOpen) || (invOpen && Controls.UsingPad && Controls.TakeGear)) { invOpen = !invOpen; invSel = -1; Sfx.Ui("click"); }
                else if (Controls.TakeGear) g.TakeOffer();
            }
            if (g.state != GameState.Play) { MenuOpen = false; invOpen = false; }
        }

        // ------------------------------------------------------------ loading screen

        Biome loading; float loadHold, loadFade; bool loadReady; string loadTip;
        static readonly string[] Tips =
        {
            "Fire ignites oil: throw a flask, then burn it for a blast.",
            "Stunned enemies take extra damage from fire (Melt).",
            "Dodging gives a moment of invulnerability — roll through big attacks.",
            "Fallen allies get back up when the room is cleared.",
            "Cursed altars give two relics, but enemies hit harder for the rest of the floor.",
            "Cracked walls hide secret rooms.",
            "Break barrels, crates and urns for a few souls.",
            "Lock on (middle mouse / LB) to keep the camera on one enemy.",
            "Bosses get angry at half health — and learn a new move.",
            "Spend souls at the Camp and skill points in Skills between runs.",
            "Shield bearers block attacks from the front: hit them from the side.",
            "Photo mode: P (or Back on a gamepad).",
        };

        /// <summary>Show the loading screen for this area (before the floor is built when we can).</summary>
        public void BeginLoading(Biome b)
        {
            loading = b; loadReady = false; loadFade = 1f;
            loadHold = AutoTest.Running ? 0.05f : 0.7f;
            loadTip = Tips[Random.Range(0, Tips.Length)];
        }
        public void FloorReady() => loadReady = true;
        public bool Loading => loading != null && !loadReady;

        void LoadingOverlay()
        {
            if (loading == null) return;
            if (Event.current.type == EventType.Repaint && loadReady)
            {
                if (loadHold > 0) loadHold -= Time.unscaledDeltaTime;
                else loadFade -= Time.unscaledDeltaTime * (AutoTest.Running ? 4f : 1.6f);
                if (loadFade <= 0) { loading = null; return; }
            }
            float w = Screen.width, h = Screen.height, a = Mathf.Clamp01(loadFade);
            var tint = Color.Lerp(loading.fog, loading.sun, 0.35f);
            Box(new Rect(0, 0, w, h), new Color(0.015f, 0.013f, 0.012f, a));
            // a soft glow of the area's light along the bottom
            const int bands = 48;
            for (int i = 0; i < bands; i++)
            {
                float t = i / (float)bands;
                Box(new Rect(0, h * (0.55f + t * 0.45f), w, h * 0.45f / bands + 1), new Color(tint.r, tint.g, tint.b, a * 0.16f * t * t));
            }
            var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
            GUI.Label(new Rect(0, h * 0.36f, w, 90 * k), loading.name.ToUpperInvariant(), new GUIStyle(title) { fontSize = Mathf.RoundToInt(60 * k) });
            GUI.Label(new Rect(0, h * 0.36f + 84 * k, w, 34 * k), loading.subtitle, new GUIStyle(big) { fontSize = Mathf.RoundToInt(24 * k), normal = { textColor = new Color(0.85f, 0.8f, 0.72f) } });
            // progress line
            float lw = 320 * k, lx = (w - lw) / 2, ly = h * 0.36f + 140 * k;
            Box(new Rect(lx, ly, lw, 3 * k), new Color(1, 1, 1, 0.12f * a));
            float p = loadReady ? 1f : Mathf.Repeat(Time.realtimeSinceStartup * 0.7f, 1f);
            Box(new Rect(lx, ly, lw * (loadReady ? 1f : 0.35f), 3 * k), new Color(Gold.r, Gold.g, Gold.b, 0.8f * a));
            if (!loadReady) Box(new Rect(lx + lw * 0.65f * p, ly, lw * 0.35f, 3 * k), new Color(Gold.r, Gold.g, Gold.b, 0.5f * a));
            GUI.Label(new Rect(w * 0.15f, h * 0.84f, w * 0.7f, 30 * k), "Tip: " + loadTip, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = Mathf.RoundToInt(18 * k), normal = { textColor = new Color(0.8f, 0.76f, 0.7f) } });
            GUI.color = c;
        }

        void OnGUI()
        {
            HudGUI();
            GUI.depth = -10;
            LoadingOverlay();
        }

        /// <summary>Damage numbers rising over what was hit (fights and the camp's training dummy).</summary>
        public void DamageNumbers(Camera cam, float k, float h)
        {
            for (int i = Fx.numbers.Count - 1; i >= 0; i--)
            {
                var n = Fx.numbers[i];
                n.t += Time.deltaTime;
                Fx.numbers[i] = n;
                if (n.t > 1.1f) { Fx.numbers.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint((n.follow ? n.follow.position + Vector3.up * (n.pos.y - n.follow.position.y) : n.pos) + Vector3.up * n.t * 0.9f);
                if (sp.z < 0) continue;
                var st = new GUIStyle(num) { fontSize = Mathf.RoundToInt(26 * k * n.size), normal = { textColor = new Color(n.col.r, n.col.g, n.col.b, 1 - Mathf.Clamp01((n.t - 0.6f) / 0.5f)) } };
                var sh = new GUIStyle(st) { normal = { textColor = new Color(0, 0, 0, st.normal.textColor.a * 0.8f) } };
                GUI.Label(new Rect(sp.x - 59 * k, h - sp.y - 19 * k, 120 * k, 40 * k), n.text, sh);
                GUI.Label(new Rect(sp.x - 60 * k, h - sp.y - 20 * k, 120 * k, 40 * k), n.text, st);
            }
        }

        void HudGUI()
        {
            GUI.skin = UiSkin.Get();
            Styles();
            if (Loading) return;
            var g = Game.I;
            GUI.depth = 0;
            if (photo) { PhotoHud(); return; }
            if (g.cam.Cinematic) { if (g.cam.introT > 0) IntroHud(g); return; }
            switch (g.state)
            {
                case GameState.Menu: MainMenu(g); break;
                case GameState.Lobby: if (g.InCamp) CampHud(g); else Lobby(g); break;
                case GameState.Play: Play(g); if (invOpen && !MenuOpen) Inventory(g); if (MenuOpen) Pause(g); break;
                case GameState.End: Play(g); End(g); break;
            }
            Toasts();
            if (g.state == GameState.Play && !MenuOpen) { TutorialPanel(); LorePanel(); }
            if (g.noticeT > 0 && !string.IsNullOrEmpty(g.notice) && !MenuOpen && !campOpen && !skillsOpen && !settingsOpen && !invOpen)
            {
                var c = GUI.color;
                float alpha = Mathf.Clamp01(g.noticeT);
                bool two = g.notice.Contains("\n");
                float nh = (two ? 112 : 62) * k, ny = Screen.height * 0.2f;
                // a soft dark band behind, and a drop shadow, so titles read on bright skies and dark caves alike
                GUI.color = new Color(1, 1, 1, alpha);
                Box(new Rect(Screen.width * 0.3f, ny - 4 * k, Screen.width * 0.4f, nh + 8 * k), new Color(0, 0, 0, 0.3f));
                var shadow = new GUIStyle(big) { normal = { textColor = new Color(0, 0, 0, 0.85f) } };
                string plain = System.Text.RegularExpressions.Regex.Replace(g.notice, "<color=[^>]*>|</color>", "");
                GUI.Label(new Rect(2 * k, ny + 2 * k, Screen.width, nh), plain, shadow);
                GUI.Label(new Rect(0, ny, Screen.width, nh), g.notice, big);
                GUI.color = c;
            }
            if (PadMenus)
            {
                var pc = padCursor;
                Box(new Rect(pc.x - 9 * k, pc.y - 2 * k, 18 * k, 4 * k), Gold);
                Box(new Rect(pc.x - 2 * k, pc.y - 9 * k, 4 * k, 18 * k), Gold);
                if (Event.current.type == EventType.Repaint) padClick = false;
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
            if (settingsOpen) { SettingsPanel(new Rect(x - 70 * k, Mathf.Min(y, h - 740 * k), bw + 140 * k, 720 * k)); return; }
            if (campOpen) { CampPanel(g); return; }
            if (featsOpen) { FeatsPanel(); return; }
            if (journalOpen) { JournalPanel(); return; }
            var save = RunSave.Peek();
            if (save != null)
            {
                var sb = Biome.Get((Area)save.area);
                if (Button(new Rect(x, y - bh - 12 * k, bw, bh), $"Continue ({ClassDef.Get((HeroClass)save.cls).name}, floor {save.floor + 1})")) g.ContinueRun();
                GUI.Label(new Rect(x - 100 * k, y - bh - 40 * k, bw + 200 * k, 26 * k), $"Saved run: {sb.name}, floor {save.floor + 1} of {Castle.FloorsPerAct}, {save.stamp} (you start that floor again)", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            }
            if (Button(new Rect(x, y, bw, bh), save != null ? "New solo run" : "Play Solo")) g.HostGame(false, false); y += bh + 12 * k;
            GUI.enabled = SteamService.Ready;
            if (Button(new Rect(x, y, bw, bh), SteamService.Ready ? "Host Co-op (Steam invite)" : "Steam co-op (Steam is off)")) g.HostGame(true, false); y += bh + 12 * k;
            GUI.enabled = true;
            if (Button(new Rect(x, y, bw, bh), "Host Co-op (LAN / IP)")) g.HostGame(false, true); y += bh + 12 * k;
            ipField = GUI.TextField(new Rect(x, y, bw * 0.58f, bh), ipField, new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * k), alignment = TextAnchor.MiddleCenter });
            if (Button(new Rect(x + bw * 0.6f, y, bw * 0.4f, bh), "Join IP")) { Settings.lastIp = ipField; Settings.Save(); g.JoinIp(ipField.Trim()); }
            y += bh + 12 * k;
            if (Button(new Rect(x, y, bw * 0.32f, bh), "Camp")) campOpen = true;
            if (Button(new Rect(x + bw * 0.34f, y, bw * 0.32f, bh), "Feats")) featsOpen = true;
            if (Button(new Rect(x + bw * 0.68f, y, bw * 0.32f, bh), "Journal")) journalOpen = true;
            y += bh + 12 * k;
            if (Button(new Rect(x, y, bw * 0.49f, bh), "Settings")) settingsOpen = true;
            if (Button(new Rect(x + bw * 0.51f, y, bw * 0.49f, bh), "Quit")) Application.Quit();
            GUI.Label(new Rect(x, y + bh + 10 * k, bw, 30 * k), $"Souls: {Camp.souls}   ·   Best floor: {Camp.bestFloor}   ·   Wins: {Camp.wins}", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            if (Updater.Status != null) GUI.Label(new Rect(0, h - 70 * k, w, 30 * k), Updater.Status, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            GUI.Label(new Rect(12 * k, h - 34 * k, w, 30 * k), "v" + Application.version + (SteamService.Ready ? "   ·   Steam: " + SteamService.Name : "   ·   " + SteamService.Error), small);
        }

        string hint;
        /// <summary>Settings: what the control under the mouse does, shown at the foot of the panel.</summary>
        void Hint(Rect r, string text) { if (r.Contains(Event.current.mousePosition)) hint = text; }

        void SettingsPanel(Rect r)
        {
            if (Event.current.type == EventType.Layout) hint = null;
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
            Hint(new Rect(x, y, w, 34 * k), "How fast the camera turns with the mouse.");
            Settings.sensitivity = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Settings.sensitivity, 0.2f, 3f); y += 42 * k;
            GUI.Label(new Rect(x, y, 200 * k, 30 * k), "Volume " + Mathf.RoundToInt(Settings.volume * 100), label);
            Hint(new Rect(x, y, w, 34 * k), "Sound effects: weapons, steps, voices, fires, the world around you.");
            Settings.volume = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Settings.volume, 0f, 1f); y += 42 * k;
            GUI.Label(new Rect(x, y, 200 * k, 30 * k), "Music " + Mathf.RoundToInt(Music.volume * 100), label);
            Hint(new Rect(x, y, w, 34 * k), "Music only (camp, exploring, boss fights).");
            Music.volume = GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Music.volume, 0f, 1f); y += 42 * k;
            PostFx.enabledByUser = GUI.Toggle(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), PostFx.enabledByUser, " Bloom", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            bool fs = GUI.Toggle(new Rect(x, y, w * 0.5f, 30 * k), Screen.fullScreen, " Fullscreen", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            if (fs != Screen.fullScreen) Screen.fullScreen = fs;
            Hint(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), "Bloom: bright lights and fire glow softly. Off: a cleaner, flatter picture, a little faster.");
            Hint(new Rect(x, y, w * 0.5f, 30 * k), "Play in full screen or in a window.");
            y += 40 * k;
            PostFx.aoByUser = GUI.Toggle(new Rect(x, y, w * 0.5f, 30 * k), PostFx.aoByUser, " Ambient occlusion", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            bool vs = GUI.Toggle(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), Quality.vsync, " VSync", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            if (vs != Quality.vsync) { Quality.vsync = vs; Quality.Apply(); }
            Hint(new Rect(x, y, w * 0.5f, 30 * k), "Ambient occlusion: soft shadow where things meet (corners, feet on the ground). Costs some speed.");
            Hint(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), "VSync: frames match your screen's refresh rate, no tearing. A frame cap below your refresh rate takes over.");
            y += 40 * k;
            PostFx.fxaa = GUI.Toggle(new Rect(x, y, w * 0.5f, 30 * k), PostFx.fxaa, " Smooth edges (FXAA)", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            PostFx.motionBlur = GUI.Toggle(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), PostFx.motionBlur, " Motion blur", new GUIStyle(GUI.skin.toggle) { fontSize = Mathf.RoundToInt(20 * k) });
            Hint(new Rect(x, y, w * 0.5f, 30 * k), "Smooth edges: removes jagged edges on thin things (branches, railings). Very cheap.");
            Hint(new Rect(x + w * 0.5f, y, w * 0.5f, 30 * k), "Motion blur: a slight smear when the camera turns fast.");
            y += 44 * k;
            // graphics preset
            GUI.Label(new Rect(x, y + 6 * k, 140 * k, 30 * k), "Graphics", label);
            float qw = (w - 150 * k) / 4;
            for (int i = 0; i < 4; i++)
            {
                if (Toggle(new Rect(x + 150 * k + i * qw, y, qw - 6 * k, 40 * k), Quality.preset == i, Quality.Names[i])) { Quality.preset = i; Quality.Apply(); }
                Hint(new Rect(x + 150 * k + i * qw, y, qw - 6 * k, 40 * k), i switch
                {
                    0 => "Low: for weak PCs. Few shadows, little grass, no contact shadows.",
                    1 => "Medium: shadows, reflections in rooms, moderate grass.",
                    2 => "High: sharp shadows, more grass and lights.",
                    _ => "Ultra: everything at its best. Needs a strong graphics card.",
                });
            }
            y += 50 * k;
            GUI.Label(new Rect(x, y + 6 * k, 140 * k, 30 * k), "Frame cap", label);
            for (int i = 0; i < 4; i++)
            {
                if (Toggle(new Rect(x + 150 * k + i * qw, y, qw - 6 * k, 40 * k), Quality.fpsCap == i, Quality.FpsCaps[i] == 0 ? "None" : Quality.FpsCaps[i].ToString())) { Quality.fpsCap = i; Quality.Apply(); }
                Hint(new Rect(x + 150 * k + i * qw, y, qw - 6 * k, 40 * k), "Frame cap: the most frames per second the game draws. Lower keeps your PC cooler and quieter.");
            }
            y += 50 * k;
            GUI.Label(new Rect(x, y, 210 * k, 30 * k), $"Resolution {Mathf.RoundToInt(Quality.scale * 100)}%", label);
            float sc = Mathf.Round(GUI.HorizontalSlider(new Rect(x + 210 * k, y + 10 * k, w - 210 * k, 20 * k), Quality.scale, 0.5f, 1f) * 20f) / 20f;
            if (!Mathf.Approximately(sc, Quality.scale)) Quality.scale = sc;
            Hint(new Rect(x, y, w, 30 * k), "Resolution: draw the 3D world at fewer pixels for speed (the menus stay sharp).");
            y += 34 * k;
            GUI.Label(new Rect(x, y, w * 0.6f, 26 * k), "Changes to grass take effect on the next floor.", small);
            if (hint != null)
            {
                // the explanation of the control under the mouse, over the foot note
                Box(new Rect(x - 6 * k, y - 4 * k, w * 0.6f + 6 * k, 34 * k), new Color(0.06f, 0.05f, 0.04f, 0.95f));
                GUI.Label(new Rect(x, y - 2 * k, w * 0.6f, 30 * k), hint, new GUIStyle(small) { wordWrap = true, fontSize = Mathf.RoundToInt(14 * k), normal = { textColor = new Color(0.95f, 0.88f, 0.7f) } });
            }
            if (Tutorial.Done && Button(new Rect(x + w * 0.62f, y - 6 * k, w * 0.38f, 34 * k), "Replay tutorial")) { Tutorial.Done = false; Sfx.Ui("chime"); }
            y += 36 * k;
            if (Button(new Rect(x, y, w, 50 * k), "Back")) { Quality.ApplyScale(); Settings.Save(); settingsOpen = false; }
        }

        void Lobby(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.45f));
            bool solo = g.net == null;
            GUI.Label(new Rect(0, 30 * k, w, 70 * k), solo ? "Choose your hero" : "The Party", big);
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
            for (int i = g.players.Count; i < (solo ? 0 : 4); i++)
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
            py = DifficultyRow(g, px, py);
            if (g.IsHost) { if (Button(new Rect(px, py, 420 * k, 60 * k), "Begin the descent")) { customizeOpen = false; g.StartRun(); } py += 70 * k; }
            else { GUI.Label(new Rect(px, py, 420 * k, 40 * k), "Waiting for the host to start...", label); py += 50 * k; }
            if (Button(new Rect(px, py, 135 * k, 48 * k), "Camp")) campOpen = true;
            int pts = Skills.Points(g.me.cls);
            if (Button(new Rect(px + 142 * k, py, 135 * k, 48 * k), pts > 0 ? $"Skills ({pts})" : "Skills")) { skillsOpen = true; skillView = g.me.cls; }
            if (Button(new Rect(px + 284 * k, py, 136 * k, 48 * k), "Main Menu")) g.Leave();
            float qy = py + 112 * k;
            if (g.InCamp && Button(new Rect(px, qy, 420 * k, 44 * k), "Back to the camp")) { partyMenu = false; CloseCampPanels(); }
            if (g.InCamp) qy += 52 * k;
            if (Button(new Rect(px, qy, 420 * k, 44 * k), "Quit Game")) Application.Quit();
            qy += 52 * k;
            if (solo && !g.InCamp) GUI.Label(new Rect(px, qy + 2 * k, 420 * k, 80 * k), "Pick a hero on the right, change their looks, spend skill points, then begin. Each hero levels up on its own.", new GUIStyle(small) { wordWrap = true });
            if (Button(new Rect(px, py + 56 * k, 135 * k, 48 * k), "Looks")) OpenCustomize(g);
            if (Button(new Rect(px + 142 * k, py + 56 * k, 135 * k, 48 * k), "Feats")) featsOpen = true;
            if (Button(new Rect(px + 284 * k, py + 56 * k, 136 * k, 48 * k), "Journal")) journalOpen = true;
            if (campOpen) { CampPanel(g); return; }
            if (skillsOpen) { SkillsPanel(g); return; }
            if (featsOpen) { FeatsPanel(); return; }
            if (journalOpen) { JournalPanel(); return; }
            if (customizeOpen) { CustomizePanel(g); return; }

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
                float isz = 40 * k;
                var bi = Art.Icon(def.basic.name);
                if (bi) GUI.DrawTexture(new Rect(r.x + 16 * k, ay, isz, isz), bi);
                GUI.Label(new Rect(r.x + 24 * k + isz, ay + 8 * k, r.width - 40 * k - isz, 26 * k), $"<b>{Controls.SlotKeys[0]}</b>  {def.basic.name}", small); ay += isz + 6 * k;
                float rowH2 = Mathf.Min(50 * k, (r.yMax - 64 * k - ay) / 4f);
                for (int a = 0; a < 4; a++)
                {
                    var ab = def.abilities[a];
                    var ai = Art.Icon(ab.name);
                    float sz = Mathf.Min(isz, rowH2 - 4 * k);
                    if (ai) GUI.DrawTexture(new Rect(r.x + 16 * k, ay, sz, sz), ai);
                    GUI.Label(new Rect(r.x + 24 * k + isz, ay, r.width - 40 * k - isz, rowH2), $"<b>{Controls.SlotKeys[a + 1]}</b>  <color=#eec777>{ab.name}</color>  {ab.desc}  <i>({ab.cooldown:0}\u00a0s)</i>", small);
                    ay += rowH2;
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
                if (GUI.Button(tr, $"{cd.name} · {Skills.Level(cd.id)}", Fit(new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(17 * k), normal = cd.id == c ? GUI.skin.button.onNormal : GUI.skin.button.normal }, $"{cd.name} · {Skills.Level(cd.id)}", tr.width))) { skillView = cd.id; Sfx.Ui("click"); }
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
                    var nic = Art.Icon(n.kind switch { SkillKind.Stat => "_stat", SkillKind.Upgrade => "_upgrade", SkillKind.Passive => "_passive", _ => n.name }) ?? Art.Icon("_upgrade");
                    float nsz = Mathf.Min(44 * k, nr.height - 50 * k);
                    if (nic)
                    {
                        var oc = GUI.color; if (!open) GUI.color = new Color(0.45f, 0.45f, 0.45f, 1f);
                        GUI.DrawTexture(new Rect(nr.xMax - 14 * k - nsz, nr.y + 38 * k, nsz, nsz), nic);
                        GUI.color = oc;
                    }
                    GUI.Label(new Rect(nr.x + 14 * k, nr.y + 6 * k, nr.width - 120 * k, 36 * k), $"<b>{n.name}</b>  <color=#999999>{kind}</color>", open ? label : new GUIStyle(label) { normal = { textColor = new Color(0.55f, 0.55f, 0.55f) } });
                    GUI.Label(new Rect(nr.xMax - 110 * k, nr.y + 8 * k, 96 * k, 26 * k), new string('■', rk) + new string('□', n.max - rk), new GUIStyle(label) { alignment = TextAnchor.UpperRight, normal = { textColor = Gold } });
                    GUI.Label(new Rect(nr.x + 14 * k, nr.y + 40 * k, nr.width - 40 * k - nsz, nr.height - 84 * k), Skills.Describe(c, n), new GUIStyle(small) { wordWrap = true });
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

        int campTab;            // quartermaster: 0 upgrades, 1 armory, 2 buildings
        Vector2 campScroll;

        void CampPanel(Game g)
        {
            float w = Screen.width, h = Screen.height;
            var r = new Rect(w / 2 - 520 * k, 70 * k, 1040 * k, h - 140 * k);
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.5f));
            Box(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 10 * k, r.width, 50 * k), "The Quartermaster", big);
            GUI.Label(new Rect(r.x, r.y + 56 * k, r.width, 30 * k), $"Souls: {Camp.souls}", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } });
            string[] tabs = { "Upgrades", "Armory", "Buildings" };
            float tw = 220 * k;
            for (int i = 0; i < tabs.Length; i++)
                if (Toggle(new Rect(r.x + r.width / 2 - tw * 1.5f + i * tw, r.y + 92 * k, tw - 8 * k, 38 * k), campTab == i, tabs[i])) { campTab = i; campScroll = Vector2.zero; Sfx.Ui("click"); }
            var body = new Rect(r.x + 20 * k, r.y + 140 * k, r.width - 40 * k, r.height - 220 * k);
            bool canBuy = g.state != GameState.Play;
            if (campTab == 0) UpgradesTab(g, body, canBuy);
            else if (campTab == 1) ArmoryTab(g, body, canBuy);
            else BuildingsTab(g, body, canBuy);
            if (Button(new Rect(r.x + r.width / 2 - 150 * k, r.yMax - 70 * k, 300 * k, 52 * k), "Back")) campOpen = false;
        }

        /// <summary>A row: title, description, state on the right and a buy button (null cost = nothing to buy).</summary>
        bool ShopRow(Rect row, string title, string desc, string state, int? cost, bool canBuy, string verb = "Buy")
        {
            Box(row, new Color(0, 0, 0, 0.35f));
            GUI.Label(new Rect(row.x + 16 * k, row.y + 2 * k, row.width - 300 * k, 30 * k), $"<b>{title}</b>", label);
            GUI.Label(new Rect(row.x + 16 * k, row.y + 30 * k, row.width - 300 * k, row.height - 32 * k), desc, new GUIStyle(small) { wordWrap = true });
            if (!string.IsNullOrEmpty(state)) GUI.Label(new Rect(row.xMax - 470 * k, row.y + 6 * k, 220 * k, 30 * k), state, new GUIStyle(label) { alignment = TextAnchor.UpperRight, normal = { textColor = Gold } });
            if (cost == null) return false;
            GUI.enabled = canBuy && Camp.souls >= cost.Value;
            bool hit = Button(new Rect(row.xMax - 230 * k, row.y + 6 * k, 214 * k, Mathf.Min(row.height - 12 * k, 46 * k)), $"{verb} · {cost.Value}");
            GUI.enabled = true;
            return hit;
        }

        void UpgradesTab(Game g, Rect body, bool canBuy)
        {
            float rowH = Mathf.Min(78 * k, body.height / UpgradeDef.All.Length);
            float y = body.y;
            foreach (var u in UpgradeDef.All)
            {
                int lv = Camp.Level(u.id), max = u.cost.Length;
                string pips = new string('■', Mathf.Min(lv, max)) + new string('□', Mathf.Max(0, max - lv));
                if (lv > max) pips += $"  +{lv - max}";
                bool full = Camp.Full(u.id);
                string desc = full && Shop.Endless(u.id) ? $"{u.desc}.  Mastery ranks: {Shop.ExtraDesc(u.id)} each ({lv - max} / {Shop.ExtraMax})" : u.desc;
                int? cost = Camp.Maxed(u.id) ? (int?)null : Camp.NextCost(u.id);
                if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), u.name, desc, Camp.Maxed(u.id) ? pips + "  maxed" : pips, cost, canBuy, full ? "Mastery" : "Buy"))
                    if (Camp.Buy(u.id)) { Sfx.Ui("heal"); g.SendLoadout(); }
                y += rowH;
            }
        }

        void ArmoryTab(Game g, Rect body, bool canBuy)
        {
            float rowH = 70 * k, y = body.y;
            GUI.Label(new Rect(body.x, y, body.width, 26 * k), "<b>Supplies for your next run</b>  <color=#999999>(used up when it starts)</color>", label); y += 30 * k;
            string[] rn = { "none", "rare", "epic" };
            for (int sl = 0; sl < 2; sl++)
            {
                int cur = sl == 0 ? Shop.SupplyWeapon : Shop.SupplyArmour;
                string what = sl == 0 ? "weapon" : "armour";
                int next = cur + 1;
                if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), $"A {(next > 2 ? "epic" : rn[next])} {what}", $"Start the next run wearing a random {(next > 2 ? "epic" : rn[next])} {what}.", $"packed: {rn[cur]}", next > 2 ? (int?)null : (next == 2 ? Shop.SupplyEpic : Shop.SupplyRare), canBuy))
                    if (Shop.BuySupplyGear(sl, next)) g.SendLoadout();
                y += rowH;
            }
            // a chosen relic: cycle through the open ones
            var open = new List<R>();
            for (int i = 0; i < (int)R.Count; i++) { var rr = (R)i; if (Feats.RelicOpen(rr) && (rr != R.SplitShot || g.me == null || g.me.cls == HeroClass.Pyromancer)) open.Add(rr); }
            if (open.Count > 0)
            {
                armoryRelic = Mathf.Clamp(armoryRelic, 0, open.Count - 1);
                var rd = RelicDef.Get(open[armoryRelic]);
                var row = new Rect(body.x, y, body.width, rowH - 6 * k);
                int packed = Shop.SupplyRelic;
                if (ShopRow(row, $"Relic: {rd.name}", rd.desc, packed >= 0 ? "packed: " + RelicDef.Get((R)packed).name : "", packed == (int)open[armoryRelic] ? (int?)null : Shop.SupplyRelicCost, canBuy, "Pack"))
                    if (Shop.BuySupplyRelic(open[armoryRelic])) g.SendLoadout();
                if (Button(new Rect(row.xMax - 470 * k, row.y + 36 * k, 40 * k, 28 * k), "<")) armoryRelic = (armoryRelic + open.Count - 1) % open.Count;
                if (Button(new Rect(row.xMax - 290 * k, row.y + 36 * k, 40 * k, 28 * k), ">")) armoryRelic = (armoryRelic + 1) % open.Count;
                y += rowH;
            }
            y += 10 * k;
            GUI.Label(new Rect(body.x, y, body.width, 26 * k), "<b>Relics for the drop pool</b>  <color=#999999>(otherwise opened by a feat)</color>", label); y += 30 * k;
            foreach (var rr in Shop.FeatRelics)
            {
                var rd = RelicDef.Get(rr);
                bool have = Feats.RelicOpen(rr);
                if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), rd.name, rd.desc, have ? "in the pool" : "", have ? (int?)null : Shop.RelicCost, canBuy))
                    Shop.Buy("relic" + (int)rr, Shop.RelicCost);
                y += rowH;
            }
        }
        int armoryRelic;

        void BuildingsTab(Game g, Rect body, bool canBuy)
        {
            float rowH = 84 * k, y = body.y;
            int fl = Shop.Forge;
            if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), $"Camp forge {(fl > 0 ? Difficulty.Roman(fl) : "")}",
                    fl < Shop.ForgeCost.Length ? (fl > 0 ? Shop.ForgeDesc(fl) + ".  Next: " : "") + Shop.ForgeDesc(fl + 1) : Shop.ForgeDesc(fl),
                    fl >= Shop.ForgeCost.Length ? "complete" : fl > 0 ? $"level {fl} of {Shop.ForgeCost.Length}" : "", fl < Shop.ForgeCost.Length ? Shop.ForgeCost[fl] : (int?)null, canBuy, fl == 0 ? "Build" : "Expand"))
                if (Shop.BuyForge()) g.SendLoadout();
            y += rowH;
            if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), "Watchtower", "Every room of each floor shows on your map from the start (secret rooms stay hidden).", Shop.Watchtower ? "built" : "", Shop.Watchtower ? (int?)null : Shop.WatchtowerCost, canBuy, "Build"))
                Shop.Buy("watchtower", Shop.WatchtowerCost);
            y += rowH;
            if (ShopRow(new Rect(body.x, y, body.width, rowH - 6 * k), "Shrine of Daring", "At the danger stone on Torment, Dare: one more omen for the run and +15% souls and XP.", Shop.Shrine ? "built" : "", Shop.Shrine ? (int?)null : Shop.ShrineCost, canBuy, "Build"))
                Shop.Buy("shrine", Shop.ShrineCost);
            y += rowH;
            GUI.Label(new Rect(body.x, y + 6 * k, body.width, 50 * k), "Hair, dyes, weapon finishes and armours that come from feats can also be bought at the wardrobe.", new GUIStyle(small) { wordWrap = true });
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
            if (settingsOpen) { SettingsPanel(new Rect(x - 70 * k, Mathf.Min(y, h - 740 * k), bw + 140 * k, 720 * k)); return; }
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
            if (journalOpen) { JournalPanel(); return; }
            if (Button(new Rect(x, y, bw, bh), "Resume")) MenuOpen = false; y += bh + 12 * k;
            if (Button(new Rect(x, y, bw, bh), "Journal")) journalOpen = true; y += bh + 12 * k;
            if (Button(new Rect(x, y, bw, bh), "Settings")) settingsOpen = true; y += bh + 12 * k;
            if (g.IsHost && Button(new Rect(x, y, bw, bh), "Abandon run")) { MenuOpen = false; g.HostGameEnd(false); }
            if (g.IsHost) y += bh + 12 * k;
            if (Button(new Rect(x, y, bw, bh), g.net == null ? "Save and quit to menu" : "Leave to menu")) { MenuOpen = false; g.Leave(); }
            if (g.net == null) GUI.Label(new Rect(x - 60 * k, y + bh + 2 * k, bw + 120 * k, 24 * k), "Solo runs are saved at the start of each floor", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(15 * k) });
            y += bh + 30 * k;
            GUI.Label(new Rect(x - 160 * k, y, bw + 320 * k, 200 * k),
                "<b>Keyboard</b>  WASD move · Shift sprint · Mouse look · Space dodge · LMB attack (hold to charge) · Q/RMB, E, C abilities · R ultimate · F use · G take gear · I bag · Tab lock on · P photo mode\n\n" +
                "<b>Gamepad</b>  L stick move (click: sprint) · R stick look · A dodge · RT attack (hold to charge) · X, Y, B abilities · LT ultimate · D-pad \u2191 use · D-pad \u2193 take gear / bag · D-pad \u2190\u2192 map · LB lock on · Back photo mode",
                new GUIStyle(small) { alignment = TextAnchor.UpperCenter, wordWrap = true });
        }

        void End(Game g)
        {
            float w = Screen.width, h = Screen.height;
            Box(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.65f));
            GUI.Label(new Rect(0, h * 0.3f, w, 120 * k), g.act2Done ? "THE EMBERS DIE" : g.won ? "THE CROWN IS BROKEN" : "YOUR PARTY HAS FALLEN", title);
            GUI.Label(new Rect(0, h * 0.3f + 120 * k, w, 90 * k), (g.act2Done ? "The Ember Crown is ash. Nothing is left to rule." : g.won && g.floor >= Castle.FloorsPerAct ? $"The crown was broken, and you fell beyond it in {g.castle.biome.name}. A victory all the same." : g.won ? "The Ashen King is dead. Ashes settle over the throne." : $"You fell in {g.castle.biome.name} (floor {g.floor + 1} of {(g.floor >= Castle.FloorsPerAct ? Castle.FloorsTotal : Castle.FloorsPerAct)}).") + $"\nSouls gathered: {Camp.runSouls}" + (g.lastSaleCount > 0 ? $"  ·  gear sold: {g.lastSaleCount} pieces for {g.lastSaleSouls}" : "") + $"  (total {Camp.souls}) · spend them at the Camp", new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
            if (g.me != null)
            {
                var cd = ClassDef.Get(g.me.cls);
                string lvl = Skills.lastLevelsUp > 0 ? $"  ·  <color=#eec777><b>Level up! {cd.name} is now level {Skills.Level(g.me.cls)}</b></color> (spend points in Skills)" : $"  ·  {cd.name} level {Skills.Level(g.me.cls)}";
                GUI.Label(new Rect(0, h * 0.3f + 196 * k, w, 34 * k), $"+{Skills.lastGain} XP{lvl}", new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
            }
            RunSummary(new Rect(w / 2 - 430 * k, h * 0.3f + 240 * k, 860 * k, 150 * k));
            float bw = 420 * k, x = (w - bw) / 2, y = h * 0.3f + 410 * k;
            if (g.IsHost)
            {
                if (Button(new Rect(x, y, bw, 58 * k), g.net != null ? "Back to the party" : "Back to hero select")) g.BackToLobby();
            }
            else GUI.Label(new Rect(0, y, w, 40 * k), "Waiting for the host...", center);
            if (Button(new Rect(x, y + 70 * k, bw, 50 * k), "Leave")) g.Leave();
        }

        // ------------------------------------------------------------ play HUD

        readonly float[] readyFlash = new float[5];

        struct WorldLabel { public Rect rect; public float depth; public int priority; public System.Action<Rect> draw; }
        readonly List<WorldLabel> labels = new List<WorldLabel>();

        /// <summary>Keep the most important / nearest labels in place and lift the others above them.</summary>
        void LayoutLabels()
        {
            labels.Sort((a, b) => a.priority != b.priority ? b.priority.CompareTo(a.priority) : a.depth.CompareTo(b.depth));
            for (int i = 1; i < labels.Count; i++)
            {
                var r = labels[i].rect;
                for (int pass = 0; pass < 8; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var o = labels[j].rect;
                        if (r.Overlaps(o)) { r.y = o.y - r.height - 2 * k; moved = true; }
                    }
                    if (!moved) break;
                }
                var l = labels[i]; l.rect = r; labels[i] = l;
            }
        }

        void Play(Game g)
        {
            var hero = g.me?.hero;
            float w = Screen.width, h = Screen.height;
            var cam = g.cam.cam;

            // world labels: enemy bars and ally names are laid out together so none overlap
            labels.Clear();
            bool fight = false;
            foreach (var st in g.roomState) if (st == 1) fight = true;
            foreach (var e in g.enemies.Values)
            {
                if (!e || !e.Alive || e.def.boss || e.state == 0) continue;
                bool heavy = e.def.scale >= 1.4f;
                float dist = hero ? (e.transform.position - hero.Pos).magnitude : 99f;
                // bars on everything you're fighting nearby, on what you hit, and on the locked target
                if (e.hpShowT <= 0 && e != g.cam.Locked && !(fight && dist < 16f)) continue;
                var sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up * (e.rig.height + 0.35f));
                if (sp.z < 0 || sp.z > 30) continue;
                float bw = (heavy ? 110 : 72) * k, bh = (heavy ? 11 : 8) * k;
                bool named = heavy || e == g.cam.Locked || e.affix != Affix.None;
                bool tags = e.Burning || e.Stunned || e.Slowed;
                float top = named ? 22 * k : 0, bottom = tags ? 20 * k : 0;
                var en = e;
                labels.Add(new WorldLabel
                {
                    rect = new Rect(sp.x - Mathf.Max(bw, named ? 120 * k : 0) / 2, h - sp.y - top, Mathf.Max(bw, named ? 120 * k : 0), top + bh + bottom),
                    depth = sp.z, priority = e == g.cam.Locked ? 2 : 0,
                    draw = r =>
                    {
                        var br = new Rect(r.center.x - bw / 2, r.y + top, bw, bh);
                        Box(br, new Color(0, 0, 0, 0.7f));
                        Box(new Rect(br.x + 2, br.y + 2, (br.width - 4) * Mathf.Clamp01(en.hpLag), br.height - 4), new Color(1f, 0.92f, 0.75f, 0.85f));
                        Box(new Rect(br.x + 2, br.y + 2, (br.width - 4) * Mathf.Clamp01(en.hp / en.maxHp), br.height - 4), new Color(0.75f, 0.12f, 0.1f));
                        if (named) GUI.Label(new Rect(r.center.x - 120 * k, r.y, 240 * k, 22 * k), en.DisplayName, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(15 * k) });
                        float tx = br.x;
                        void Tag(string t, Color c)
                        {
                            var tr = new Rect(tx, br.yMax + 2 * k, 54 * k, 16 * k);
                            Box(tr, new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, 0.85f));
                            GUI.Label(tr, t, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(12 * k), normal = { textColor = c } });
                            tx += 57 * k;
                        }
                        if (en.Burning) Tag("BURN", new Color(1f, 0.55f, 0.2f));
                        if (en.Stunned) Tag("STUN", new Color(1f, 0.9f, 0.4f));
                        if (en.Slowed) Tag("SLOW", new Color(0.6f, 0.85f, 1f));
                    },
                });
            }
            foreach (var p in g.players)
            {
                if (p.local || !p.hero) continue;
                var sp = cam.WorldToScreenPoint(p.hero.Pos + Vector3.up * 2.2f);
                if (sp.z < 0 || sp.z > 50) continue;
                var pl = p;
                labels.Add(new WorldLabel
                {
                    rect = new Rect(sp.x - 70 * k, h - sp.y - 24 * k, 140 * k, 31 * k), depth = sp.z, priority = 1,
                    draw = r =>
                    {
                        GUI.Label(new Rect(r.center.x - 100 * k, r.y, 200 * k, 24 * k), pl.name + (pl.hero.down ? " (fallen)" : ""), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = pl.hero.def.color } });
                        Bar(new Rect(r.center.x - 40 * k, r.y + 24 * k, 80 * k, 7 * k), pl.hero.hp / pl.hero.maxHp, new Color(0.3f, 0.75f, 0.3f));
                    },
                });
            }
            LayoutLabels();
            foreach (var l in labels) l.draw(l.rect);
            // lock marker
            if (g.cam.Locked)
            {
                var sp = cam.WorldToScreenPoint(g.cam.Locked.transform.position + Vector3.up * g.cam.Locked.rig.height * 0.55f);
                if (sp.z > 0) { GUI.Label(new Rect(sp.x - 30 * k, h - sp.y - 30 * k, 60 * k, 60 * k), "◇", new GUIStyle(big) { fontSize = Mathf.RoundToInt(44 * k), normal = { textColor = new Color(1f, 0.85f, 0.4f) } }); }
            }
            DamageNumbers(cam, k, h);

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
            GUI.Label(new Rect(w - 520 * k, 20 * k, 500 * k, 30 * k), (g.floor >= Castle.FloorsPerAct ? $"<b>{g.castle.biome.name}</b>  ·  Act II  ·  Floor {g.floor + 1 - Castle.FloorsPerAct} / {Castle.FloorsTotal - Castle.FloorsPerAct}" : $"<b>{g.castle.biome.name}</b>  ·  Floor {g.floor + 1} / {Castle.FloorsPerAct}"), new GUIStyle(label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(w - 520 * k, 50 * k, 500 * k, 60 * k), obj, new GUIStyle(small) { alignment = TextAnchor.UpperRight });
            if (g.dmgMul > 1 || g.cdMul < 1 || g.hpBonus > 0 || g.staminaBonus > 0)
                GUI.Label(new Rect(w - 520 * k, 80 * k, 500 * k, 30 * k), $"Blessings: dmg ×{g.dmgMul:0.00} · cd ×{g.cdMul:0.00} · +{g.hpBonus} hp · +{g.staminaBonus} stamina", new GUIStyle(small) { alignment = TextAnchor.UpperRight });
            if (Omens.On)
            {
                var om = new Rect(w - 520 * k, 104 * k, 500 * k, 26 * k);
                GUI.Label(om, $"<color=#e0605a>{Omens.Summary}</color>", new GUIStyle(small) { alignment = TextAnchor.UpperRight, richText = true });
                if (om.Contains(Event.current.mousePosition))
                {
                    var tip = new List<string>(); foreach (var o in Omens.Active) tip.Add($"<b>{Omens.Name(o)}</b>: {Omens.Describe(o)}");
                    GUI.Label(new Rect(w - 520 * k, 128 * k, 500 * k, 80 * k), string.Join("\n", tip), new GUIStyle(small) { alignment = TextAnchor.UpperRight, richText = true, wordWrap = true });
                }
            }
            Minimap(g, hero, w, h);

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

            AbilityBar(hero, w, h);

            // interact prompt
            if (g.FindLore(hero.Pos) is CastleView.LorePage)
                GUI.Label(new Rect(w * 0.1f, h * 0.62f, w * 0.8f, 40 * k), $"<b>{Controls.UseKey}</b>  read the page", new GUIStyle(center) { wordWrap = true });
            else if (g.FindInteract(hero.Pos, out var what) != null)
                GUI.Label(new Rect(w * 0.1f, h * 0.62f, w * 0.8f, 40 * k), $"<b>{Controls.UseKey}</b>  " + what, new GUIStyle(center) { wordWrap = true });
            if (hero.down) GUI.Label(new Rect(0, h * 0.4f, w, 50 * k), "You have fallen. Your allies must clear the room.", center);
            if (g.offerT > 0 && g.offerSlot >= 0 && g.me.offer[g.offerSlot].valid && !MenuOpen && !settingsOpen)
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
                    (cur.valid ? $"<b><color=#eec777>[{Controls.GearKey}] Take</color></b> (into your bag, swap it with {Controls.BagKey})   ·   now: {cur.Name(g.me.cls)}"
                               : $"<b><color=#eec777>[{Controls.GearKey}] Equip</color></b>   ·   now: starting gear") + $"   ·   {Mathf.CeilToInt(g.offerT)} s", small);
            }
        }

        /// <summary>
        /// The five ability slots (in fights and in the camp). Holding Alt (gamepad: hold Back) opens a card above each
        /// slot: what the skill does, its cooldown and its key; with the cursor free, hovering a slot shows its card.
        /// </summary>
        void AbilityBar(Hero hero, float w, float h)
        {
            float sw = 96 * k, gap = 10 * k, sx = w / 2 - (5 * sw + 4 * gap) / 2, sy = h - sw - 30 * k;
            for (int s = 0; s < 5; s++)
            {
                var ab = hero.Ability(s);
                var r = new Rect(sx + s * (sw + gap), sy, sw, sw);
                Slot(new Rect(r.x - 5 * k, r.y - 5 * k, r.width + 10 * k, r.height + 10 * k), s == 4, s == 4 ? hero.def.color : (Color?)null);
                var ic = Art.Icon(ab.name);
                if (ic) GUI.DrawTexture(r, ic);
                else { Box(r, Panel); GUI.Label(new Rect(r.x + 4 * k, r.y + 8 * k, r.width - 8 * k, 50 * k), ab.name, new GUIStyle(small) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(14 * k) }); }
                // name above the slot, key in a chip at the corner
                GUI.Label(new Rect(r.x - 10 * k, r.y - 22 * k, r.width + 20 * k, 20 * k), ab.name, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13 * k), normal = { textColor = new Color(0.9f, 0.86f, 0.78f, 0.85f) } });
                var kr = new Rect(r.xMax - 34 * k, r.yMax - 26 * k, 34 * k, 26 * k);
                Slot(kr, false);
                GUI.Label(kr, Controls.SlotKeys[s], new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14 * k), fontStyle = FontStyle.Bold, normal = { textColor = Gold } });
                if (hero.cd[s] > 0)
                {
                    float f = hero.cd[s] / Mathf.Max(0.01f, hero.cdMax[s]);
                    Box(new Rect(r.x, r.y, r.width, r.height * f), new Color(0, 0, 0, 0.62f));
                    Box(new Rect(r.x, r.y + r.height * f - 1.5f * k, r.width, 3 * k), new Color(1f, 0.85f, 0.5f, 0.5f));
                    if (s > 0) GUI.Label(r, Mathf.CeilToInt(hero.cd[s]).ToString(), new GUIStyle(center) { fontSize = Mathf.RoundToInt(30 * k) });
                    readyFlash[s] = 1f;
                }
                else if (readyFlash[s] > 0)
                {
                    // just came off cooldown: a short bright flash
                    if (s > 0) Box(r, new Color(1f, 0.9f, 0.6f, 0.35f * readyFlash[s]));
                    readyFlash[s] = Mathf.Max(0, readyFlash[s] - Time.deltaTime * 3f);
                }
            }

            // what each skill does
            bool all = Controls.SkillInfo && !MenuOpen && !PanelOpen;
            int hover = -1;
            if (!all && Cursor.lockState != CursorLockMode.Locked)
                for (int s = 0; s < 5; s++) if (new Rect(sx + s * (sw + gap), sy, sw, sw).Contains(Event.current.mousePosition)) hover = s;
            for (int s = 0; s < 5; s++)
            {
                if (!all && s != hover) continue;
                var ab = hero.Ability(s);
                float cw = all ? sw + gap - 4 * k : 330 * k, chh = all ? 250 * k : 170 * k;
                float cx = all ? sx + s * (sw + gap) - 2 * k : Mathf.Clamp(sx + s * (sw + gap) + sw / 2 - cw / 2, 10 * k, w - cw - 10 * k);
                if (all) { cw = 300 * k; cx = w / 2 - (5 * cw + 4 * 8 * k) / 2 + s * (cw + 8 * k); }
                var cr = new Rect(cx, sy - chh - 34 * k, cw, chh);
                Box(cr, Panel);
                GUI.Label(new Rect(cr.x + 12 * k, cr.y + 10 * k, cr.width - 24 * k, 30 * k), ab.name, new GUIStyle(big) { fontSize = Mathf.RoundToInt(20 * k), alignment = TextAnchor.UpperLeft });
                string kind = s == 0 ? "Basic attack · tap for swings, hold to charge a heavy blow" : s == 4 ? "Ultimate" : "Ability";
                GUI.Label(new Rect(cr.x + 12 * k, cr.y + 40 * k, cr.width - 24 * k, 40 * k), kind, new GUIStyle(small) { fontSize = Mathf.RoundToInt(13 * k), normal = { textColor = new Color(0.75f, 0.68f, 0.55f) } });
                GUI.Label(new Rect(cr.x + 12 * k, cr.y + (s == 0 ? 78 : 62) * k, cr.width - 24 * k, chh - 110 * k), ab.desc, new GUIStyle(small) { wordWrap = true, fontSize = Mathf.RoundToInt(18 * k) });
                string cd = ab.cooldown > 0.05f ? $"Cooldown {ab.cooldown * Game.I.cdMul:0.#} s" : "No cooldown";
                GUI.Label(new Rect(cr.x + 12 * k, cr.yMax - 32 * k, cr.width - 24 * k, 24 * k), $"<color=#eec777>{Controls.SlotKeys[s]}</color>   ·   {cd}", new GUIStyle(small) { fontSize = Mathf.RoundToInt(14 * k) });
            }
            if (!all) GUI.Label(new Rect(sx + 5 * (sw + gap), sy + sw - 24 * k, 260 * k, 24 * k), $"hold {Controls.SkillInfoKey}: what your skills do", new GUIStyle(small) { fontSize = Mathf.RoundToInt(13 * k), normal = { textColor = new Color(0.8f, 0.76f, 0.7f, 0.6f) } });
        }

        // ------------------------------------------------------------ minimap

        Castle mapFor;
        bool[] visited;
        public bool bigMap;

        void Minimap(Game g, Hero hero, float w, float h)
        {
            var c = g.castle;
            if (!hero || c == null) return;
            if (mapFor != c) { mapFor = c; visited = new bool[c.rooms.Count]; }
            int here = c.RoomAt(hero.Pos);
            if (here >= 0) visited[here] = true;
            if (Controls.BigMap) bigMap = !bigMap;

            // which rooms to draw: visited ones, and the ones a door away (as outlines)
            var known = new bool[c.rooms.Count];
            foreach (var cor in c.corridors)
            {
                if (cor.secret && g.roomState[c.rooms[cor.a].type == RoomType.Secret ? cor.a : cor.b] == 0) continue;
                if (visited[cor.a]) known[cor.b] = true;
                if (visited[cor.b]) known[cor.a] = true;
            }
            if (Shop.Watchtower)   // the camp watchtower: every room (not the secret ones) is on the map from the start
                for (int i = 0; i < c.rooms.Count; i++) if (c.rooms[i].type != RoomType.Secret) known[i] = true;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var r in c.rooms) { minX = Mathf.Min(minX, r.rect.xMin); minZ = Mathf.Min(minZ, r.rect.yMin); maxX = Mathf.Max(maxX, r.rect.xMax); maxZ = Mathf.Max(maxZ, r.rect.yMax); }
            float size = (bigMap ? 640 : 230) * k;
            var area = bigMap ? new Rect((w - size) / 2, (h - size) / 2, size, size) : new Rect(w - size - 20 * k, 112 * k, size, size);
            Box(new Rect(area.x - 8 * k, area.y - 8 * k, area.width + 16 * k, area.height + 16 * k), new Color(0, 0, 0, bigMap ? 0.75f : 0.45f));
            float sc = Mathf.Min(area.width / (maxX - minX), area.height / (maxZ - minZ));
            float ox = area.x + (area.width - (maxX - minX) * sc) / 2, oy = area.y + (area.height - (maxZ - minZ) * sc) / 2;
            Rect R(Rect wr) => new Rect(ox + (wr.xMin - minX) * sc, oy + (maxZ - wr.yMax) * sc, wr.width * sc, wr.height * sc);
            Vector2 P(Vector3 wp) => new Vector2(ox + (wp.x - minX) * sc, oy + (maxZ - wp.z) * sc);

            foreach (var cor in c.corridors)
                if (visited[cor.a] || visited[cor.b])
                {
                    if (cor.secret && g.roomState[c.rooms[cor.a].type == RoomType.Secret ? cor.a : cor.b] == 0) continue;
                    Box(R(cor.rect), new Color(0.55f, 0.5f, 0.42f, 0.7f));
                }
            for (int i = 0; i < c.rooms.Count; i++)
            {
                if (!visited[i] && !known[i]) continue;
                var r = c.rooms[i];
                var rr = R(r.rect);
                byte st = g.roomState[i];
                Color col = r.type switch
                {
                    RoomType.Boss => new Color(0.6f, 0.12f, 0.08f),
                    RoomType.Merchant => new Color(0.65f, 0.52f, 0.2f),
                    RoomType.Smithy => new Color(0.7f, 0.38f, 0.18f),
                    RoomType.Shrine => new Color(0.25f, 0.42f, 0.6f),
                    RoomType.Treasure or RoomType.Secret => new Color(0.6f, 0.5f, 0.15f),
                    RoomType.Altar => new Color(0.5f, 0.08f, 0.12f),
                    RoomType.Start => new Color(0.4f, 0.38f, 0.34f),
                    _ => new Color(0.38f, 0.3f, 0.26f),
                };
                if (st >= 2 && r.Gated) col *= 0.7f;
                if (visited[i]) Box(rr, new Color(col.r, col.g, col.b, 0.85f));
                else
                {
                    // known but not entered: an outline
                    var oc = new Color(col.r, col.g, col.b, 0.8f);
                    Box(new Rect(rr.x, rr.y, rr.width, 2), oc); Box(new Rect(rr.x, rr.yMax - 2, rr.width, 2), oc);
                    Box(new Rect(rr.x, rr.y, 2, rr.height), oc); Box(new Rect(rr.xMax - 2, rr.y, 2, rr.height), oc);
                }
                if (st == 1) Box(new Rect(rr.x, rr.y, rr.width, rr.height), new Color(1f, 0.2f, 0.1f, 0.18f + 0.12f * Mathf.Sin(Time.time * 6)));
                string icon = r.type switch
                {
                    RoomType.Boss => "B", RoomType.Merchant => "$", RoomType.Smithy => "T", RoomType.Shrine => "+", RoomType.Treasure => st == 3 ? "" : "*",
                    RoomType.Secret => st == 3 ? "" : "*", RoomType.Altar => st == 3 ? "" : "A", RoomType.Arena => st >= 2 ? "" : "!", RoomType.Ambush => "",
                    _ => "",
                };
                if (icon != "") GUI.Label(rr, $"<b>{icon}</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt((bigMap ? 26 : 16) * k), normal = { textColor = Color.white } });
            }
            // portals after the area boss
            foreach (var pt in g.view.points)
                if (c.rooms[pt.room].type == RoomType.Boss && pt.t && pt.opt < g.nextAreas.Length && visited[pt.room])
                {
                    var pp = P(pt.t.position);
                    Box(new Rect(pp.x - 4 * k, pp.y - 4 * k, 8 * k, 8 * k), CastleView.PortalColor(g.nextAreas[pt.opt]));
                }
            // allies and you
            foreach (var p in g.players)
            {
                if (!p.hero) continue;
                var pp = P(p.hero.Pos);
                if (p.local)
                {
                    var m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(g.cam.Yaw, pp);
                    GUI.Label(new Rect(pp.x - 12 * k, pp.y - 13 * k, 24 * k, 24 * k), "\u25B2", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(18 * k), normal = { textColor = Gold } });
                    GUI.matrix = m;
                }
                else Box(new Rect(pp.x - 4 * k, pp.y - 4 * k, 8 * k, 8 * k), p.hero.def.color);
            }
            GUI.Label(new Rect(area.x, area.yMax + 6 * k, area.width, 20 * k), Controls.UsingPad ? "D-pad \u2190/\u2192: bigger map" : "M: bigger map", new GUIStyle(small) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(13 * k) });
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
