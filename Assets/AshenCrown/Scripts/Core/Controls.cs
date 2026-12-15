using UnityEngine;

namespace AshenCrown
{
    /// <summary>Keyboard and mouse (legacy input manager).</summary>
    public static class Controls
    {
        public static Vector3 Move(float camYaw)
        {
            float x = 0, z = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1;
            var v = Quaternion.Euler(0, camYaw, 0) * new Vector3(x, 0, z);
            return v.sqrMagnitude > 1 ? v.normalized : v;
        }

        public static bool Dodge => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift);
        public static bool Attack => Input.GetMouseButton(0);
        public static bool Interact => Input.GetKeyDown(KeyCode.F);
        public static bool Lock => Input.GetKeyDown(KeyCode.Tab) || Input.GetMouseButtonDown(2);
        public static bool Pause => Input.GetKeyDown(KeyCode.Escape);

        public static bool Ability(int slot) => slot switch
        {
            1 => Input.GetKeyDown(KeyCode.Alpha1) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Q),
            2 => Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.E),
            3 => Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.C),
            4 => Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Alpha4),
            _ => false,
        };

        public static readonly string[] SlotKeys = { "LMB", "Q / RMB", "E", "C", "R" };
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
            lastIp = PlayerPrefs.GetString("ip", "127.0.0.1");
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
            PlayerPrefs.SetString("ip", lastIp);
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
