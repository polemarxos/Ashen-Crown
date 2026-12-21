using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Keyboard + mouse and an Xbox-style gamepad (legacy input manager, axes in ProjectSettings/InputManager.asset).
    /// Pad: left stick move, right stick look, A dodge, RT/RB attack, X/Y/B abilities, LT ultimate, LB/RS lock on,
    /// D-pad up use, D-pad down take gear / bag, Start pause, Back tap photo mode / hold skill cards.
    /// </summary>
    public static class Controls
    {
        public static bool UsingPad;          // last input came from a gamepad (prompts follow it)
        static bool padOk = true;
        static float lt, rt, dy, ltPrev, rtPrev, dyPrev;

        static float Axis(string n)
        {
            if (!padOk) return 0f;
            try { return Input.GetAxisRaw(n); }
            catch { padOk = false; return 0f; }   // axes missing: keyboard and mouse only
        }
        static bool Btn(int b) => Input.GetKey(KeyCode.JoystickButton0 + b);
        static bool BtnDown(int b) => Input.GetKeyDown(KeyCode.JoystickButton0 + b);

        /// <summary>Called once per frame (Game.Update) for trigger and d-pad edges and the pad/mouse switch.</summary>
        public static void Tick()
        {
            ltPrev = lt; rtPrev = rt; dyPrev = dy; dxPrev = dx;
            bool back = Btn(6);
            backTap = !back && backWasDown && backHeld < 0.3f;
            backHeld = back ? backHeld + Time.unscaledDeltaTime : 0f;
            backWasDown = back;
            dx = Axis("Pad DX");
            if (BtnDown(8)) sprintToggle = !sprintToggle;
            if (Mathf.Abs(Axis("Pad LX")) + Mathf.Abs(Axis("Pad LY")) < 0.2f) sprintToggle = false;
            float tri = Axis("Pad Triggers");                         // Windows: one axis, LT +, RT -
            lt = Mathf.Max(Axis("Pad LT"), tri > 0 ? tri : 0);
            rt = Mathf.Max(Axis("Pad RT"), tri < 0 ? -tri : 0);
            dy = Axis("Pad DY");
            bool pad = Mathf.Abs(Axis("Pad LX")) + Mathf.Abs(Axis("Pad LY")) + Mathf.Abs(Axis("Pad RX")) + Mathf.Abs(Axis("Pad RY")) > 0.3f || lt > 0.3f || rt > 0.3f || Mathf.Abs(dy) > 0.5f;
            for (int b = 0; b < 10 && !pad; b++) if (Btn(b)) pad = true;
            if (pad) UsingPad = true;
            else if (Input.anyKeyDown || Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.5f) UsingPad = false;
        }

        public static Vector3 Move(float camYaw)
        {
            float x = 0, z = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1;
            x += Axis("Pad LX"); z += Axis("Pad LY");
            var v = Quaternion.Euler(0, camYaw, 0) * new Vector3(x, 0, z);
            return v.sqrMagnitude > 1 ? v.normalized : v;
        }

        /// <summary>Right stick, degrees per second scaled to feel like the mouse.</summary>
        public static Vector2 Look => new Vector2(Axis("Pad RX"), Axis("Pad RY")) * 170f * Time.deltaTime;

        public static bool Dodge => Input.GetKeyDown(KeyCode.Space) || BtnDown(0);
        /// <summary>Hold Shift (or click the left stick) to sprint.</summary>
        public static bool Sprint => Input.GetKey(KeyCode.LeftShift) || sprintToggle;
        static bool sprintToggle;
        static float dx, dxPrev;
        public static bool BigMap => Input.GetKeyDown(KeyCode.M) || (Mathf.Abs(dx) > 0.5f && Mathf.Abs(dxPrev) <= 0.5f);
        public static bool Attack => Input.GetMouseButton(0) || rt > 0.4f || Btn(5);
        public static bool AttackDown => Input.GetMouseButtonDown(0) || (rt > 0.4f && rtPrev <= 0.4f) || BtnDown(5);
        public static bool AttackUp => Input.GetMouseButtonUp(0) || (rt <= 0.4f && rtPrev > 0.4f) || Input.GetKeyUp(KeyCode.JoystickButton5);
        public static bool Interact => Input.GetKeyDown(KeyCode.F) || (dy > 0.5f && dyPrev <= 0.5f);
        public static bool Inventory => Input.GetKeyDown(KeyCode.I);
        public static bool TakeGear => Input.GetKeyDown(KeyCode.G) || (dy < -0.5f && dyPrev >= -0.5f);
        public static bool Lock => Input.GetKeyDown(KeyCode.Tab) || Input.GetMouseButtonDown(2) || BtnDown(4) || BtnDown(9);
        public static bool Pause => Input.GetKeyDown(KeyCode.Escape) || BtnDown(7);
        // gamepad Back: a tap is photo mode, holding it shows the skill cards
        static float backHeld; static bool backWasDown, backTap;
        public static bool Photo => Input.GetKeyDown(KeyCode.P) || backTap;
        public static bool TestSkillInfo;   // autotest
        public static bool SkillInfo => TestSkillInfo || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || backHeld > 0.3f;
        public static string SkillInfoKey => UsingPad ? "Back" : "Alt";
        public static bool PadConfirm => BtnDown(0);
        public static bool Shot => Input.GetKeyDown(KeyCode.F12) || Input.GetKeyDown(KeyCode.Return) || BtnDown(0);
        public static float Rise => (Input.GetKey(KeyCode.E) || Btn(5) ? 1 : 0) - (Input.GetKey(KeyCode.Q) || Btn(4) ? 1 : 0);

        public static bool Ability(int slot) => slot switch
        {
            1 => Input.GetKeyDown(KeyCode.Alpha1) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Q) || BtnDown(2),
            2 => Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.E) || BtnDown(3),
            3 => Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.C) || BtnDown(1),
            4 => Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Alpha4) || (lt > 0.5f && ltPrev <= 0.5f),
            _ => false,
        };

        static readonly string[] keys = { "LMB", "Q / RMB", "E", "C", "R" };
        static readonly string[] pad = { "RT", "X", "Y", "B", "LT" };
        public static string[] SlotKeys => UsingPad ? pad : keys;
        public static string UseKey => UsingPad ? "D-pad \u2191" : "F";
        public static string GearKey => UsingPad ? "D-pad \u2193" : "G";
        public static string BagKey => UsingPad ? "D-pad \u2193" : "I";
    }

    public static class Settings
    {
        public static string name = "";
        public static HeroClass cls;
        public static float sensitivity = 1f, volume = 0.8f;
        public static int port = UdpTransport.DefaultPort;
        public static string lastIp = "127.0.0.1";

        public static string PlayerName => SteamService.Ready ? SteamService.Name : (string.IsNullOrWhiteSpace(name) ? "Wanderer" : name);

        public static void Load()
        {
            name = PlayerPrefs.GetString("name", "");
            cls = (HeroClass)Mathf.Clamp(PlayerPrefs.GetInt("cls", 0), 0, 3);
            sensitivity = PlayerPrefs.GetFloat("sens", 1f);
            volume = PlayerPrefs.GetFloat("vol", 0.8f);
            Music.volume = PlayerPrefs.GetFloat("music", 0.5f);
            PostFx.enabledByUser = PlayerPrefs.GetInt("bloom", 1) == 1;
            PostFx.aoByUser = PlayerPrefs.GetInt("ao", 1) == 1;
            PostFx.fxaa = PlayerPrefs.GetInt("fxaa", 1) == 1;
            PostFx.motionBlur = PlayerPrefs.GetInt("mblur", 1) == 1;
            lastIp = PlayerPrefs.GetString("ip", "127.0.0.1");
            Quality.Load();
            Sfx.volume = volume;
            AudioListener.volume = 1f;
        }

        public static void Save()
        {
            PlayerPrefs.SetString("name", name);
            PlayerPrefs.SetInt("cls", (int)cls);
            PlayerPrefs.SetFloat("sens", sensitivity);
            PlayerPrefs.SetFloat("vol", volume);
            PlayerPrefs.SetFloat("music", Music.volume);
            PlayerPrefs.SetInt("bloom", PostFx.enabledByUser ? 1 : 0);
            PlayerPrefs.SetInt("ao", PostFx.aoByUser ? 1 : 0);
            PlayerPrefs.SetInt("fxaa", PostFx.fxaa ? 1 : 0);
            PlayerPrefs.SetInt("mblur", PostFx.motionBlur ? 1 : 0);
            PlayerPrefs.SetString("ip", lastIp);
            Quality.Save();
            PlayerPrefs.Save();
            Sfx.volume = volume;
        }
    }

    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start() => Game.Boot();
    }
}
