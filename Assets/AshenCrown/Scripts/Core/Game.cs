using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum GameState { Menu, Lobby, Play, End }

    public class PlayerInfo
    {
        public int pid, conn;
        public string name;
        public HeroClass cls;
        public Hero hero;
        public bool local;
        public readonly List<R> relics = new List<R>();
        public byte[] ups = new byte[(int)Up.Count];   // camp upgrade levels (sent with Hello / Loadout)
        public int thunderCount;
        public bool secondLifeUsed;
        public readonly Gear[] gear = new Gear[2];     // equipped weapon / armour (Gear.valid false = starting gear)
        public readonly Gear[] offer = new Gear[2];    // found but not yet taken
        public float GearDamage => gear[0].valid ? gear[0].DamageBonus : 0f;
        public bool Has(R r) => relics.Contains(r);
        public int Lv(Up u) => ups[(int)u];
        public int Count(R r) { int n = 0; foreach (var x in relics) if (x == r) n++; return n; }
    }

    /// <summary>
    /// The whole game loop. The host runs the simulation (Sim) and owns enemies, rooms and damage; every
    /// player owns their own hero's movement, dodges and health. Solo play is a host with nobody connected.
    /// </summary>
    public partial class Game : MonoBehaviour
    {
        public static Game I;
        public GameState state = GameState.Menu;
        public ITransport net;
        public bool IsHost = true;
        public bool Online => net != null;
        public readonly List<PlayerInfo> players = new List<PlayerInfo>();
        public PlayerInfo me;
        public Castle castle;
        public CastleView view;
        public Sim sim;
        public CamRig cam;
        public Hud hud;
        public readonly Dictionary<ushort, Enemy> enemies = new Dictionary<ushort, Enemy>();
        public readonly Dictionary<ushort, Zone> zones = new Dictionary<ushort, Zone>();
        public byte[] roomState = new byte[0];
        public int seed, floor;
        public float dmgMul = 1f, cdMul = 1f;
        public int hpBonus, staminaBonus;
        public bool won;
        public string notice; public float noticeT;
        public bool godMode;     // autotest
        public bool bossAlive => FindBoss() != null;

        readonly Writer w = new Writer();
        readonly List<NetEvent> events = new List<NetEvent>();
        float sendT, enemySendT;
        int nextPid = 1;
        Transform menuScene;

        public static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("Game");
            DontDestroyOnLoad(go);
            go.AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 144;
            Settings.Load();
            Camp.Load();
            SteamService.Init();
            SteamService.OnJoinHost = id => JoinSteam(id);
            SteamService.CheckLaunchInvite();
            Updater.Begin(this);
            Physics.IgnoreLayerCollision(Layers.Hero, Layers.Hero);
            SetupAtmosphere();
            var camGo = new GameObject("Camera");
            cam = camGo.AddComponent<CamRig>();
            hud = gameObject.AddComponent<Hud>();
            gameObject.AddComponent<Music>();
            gameObject.AddComponent<AudioListener>().enabled = false;
            ShowMenuScene();
            if (AutoTest.Requested) gameObject.AddComponent<AutoTest>();
        }

        void SetupAtmosphere()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.19f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.13f, 0.11f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.065f, 0.055f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.028f, 0.025f);
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.skybox = null;
            // metals need something to reflect: a dim warm "torch-lit hall" cubemap
            var cube = new Cubemap(16, TextureFormat.RGBA32, false);
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                var px = new Color[16 * 16];
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                    {
                        float v = face == CubemapFace.PositiveY ? 0.08f : face == CubemapFace.NegativeY ? 0.12f : 0.18f + 0.22f * Mathf.Exp(-Mathf.Pow((y - 9) / 3.5f, 2));
                        px[y * 16 + x] = new Color(v * 1.25f, v * 0.85f, v * 0.55f);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply();
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
#if UNITY_2022_1_OR_NEWER
            RenderSettings.customReflectionTexture = cube;
#else
            RenderSettings.customReflection = cube;
#endif
            RenderSettings.reflectionIntensity = 1f;
        }

        void ShowMenuScene()
        {
            ClearWorld();
            castle = Castle.Generate(12345, 0);
            view = CastleView.Build(castle);
            menuScene = view.transform;
            int combat = castle.rooms.FindIndex(r => r.type == RoomType.Combat && r.pillars.Count > 0);
            if (combat < 0) combat = castle.rooms.FindIndex(r => r.type == RoomType.Combat);
            if (combat < 0) combat = 0;
            var room = castle.rooms[combat];
            // a few idle figures for the title screen
            var rng = new System.Random(3);
            for (int i = 0; i < 4; i++)
            {
                var def = ClassDef.All[i];
                var holder = new GameObject("MenuHero").transform;
                holder.SetParent(view.transform);
                holder.position = room.Center + new Vector3((i - 1.5f) * 1.6f, 0, -1f);
                holder.rotation = Quaternion.Euler(0, 180 + (i - 1.5f) * 12, 0);
                var rig = CharacterRig.Create(holder, def.mat, 1f, def.weaponR, def.weaponL);
                rig.Loop(def.id == HeroClass.Pyromancer ? "Spell_Simple_Idle_Loop" : "Sword_Idle");
                if (def.id == HeroClass.Pyromancer && rig.handR) Fx.Flame(rig.handR, Vector3.zero, 0.35f);
            }
            cam.Orbit(room.Center + Vector3.up * 1.2f, 7.5f);
        }

        // ------------------------------------------------------------ lobby

        public void HostGame(bool steam, bool lan)
        {
            Leave(false);
            IsHost = true;
            if (steam && SteamService.Ready) { net = SteamTransport.Host(); SteamService.CreateLobby(4); }
            else if (lan) net = UdpTransport.Host(Settings.port);
            else net = null;
            players.Clear();
            nextPid = 1;
            me = new PlayerInfo { pid = 0, conn = -1, name = Settings.PlayerName, cls = Settings.cls, local = true };
            for (int u = 0; u < (int)Up.Count; u++) me.ups[u] = (byte)Camp.level[u];
            players.Add(me);
            state = GameState.Lobby;
            if (net == null) StartRun(); // solo
        }

        public void JoinIp(string address)
        {
            Leave(false);
            IsHost = false;
            try { net = UdpTransport.Connect(address, Settings.port); }
            catch (System.Exception e) { Notice("Could not connect: " + e.Message); net = null; return; }
            players.Clear(); me = null;
            state = GameState.Lobby;
        }

        void JoinSteam(Steamworks.SteamId host)
        {
            Leave(false);
            IsHost = false;
            net = SteamTransport.Connect(host);
            players.Clear(); me = null;
            state = GameState.Lobby;
        }

        public void Leave(bool toMenu = true)
        {
            if (net != null)
            {
                if (!IsHost) Send(w.Reset(Msg.Leave), true);
                net.Close();
                net = null;
            }
            SteamService.LeaveLobby();
            players.Clear();
            me = null;
            IsHost = true;
            if (toMenu) { state = GameState.Menu; ShowMenuScene(); }
        }

        public void SetClass(HeroClass c)
        {
            Settings.cls = c; Settings.Save();
            if (me == null) return;
            me.cls = c;
            if (IsHost) BroadcastLobby();
            else Send(w.Reset(Msg.SetClass).U8((byte)c), true);
        }

        void BroadcastLobby()
        {
            w.Reset(Msg.Lobby).U8(players.Count);
            foreach (var p in players) w.U8(p.pid).Str(p.name).U8((byte)p.cls);
            BroadcastW(true);
        }

        public void StartRun()
        {
            if (!IsHost) return;
            seed = Random.Range(1, int.MaxValue);
            dmgMul = 1; cdMul = 1; hpBonus = 0; staminaBonus = 0;
            BeginFloor(seed, 0);
        }

        void BeginFloor(int s, int f)
        {
            w.Reset(Msg.StartFloor).I32(s).U8(f).U8((byte)players.Count);
            foreach (var p in players) w.U8(p.pid).Str(p.name).U8((byte)p.cls);
            BroadcastW(true);
            LoadFloor(s, f);
        }

        // ------------------------------------------------------------ world

        void ClearWorld()
        {
            foreach (var e in enemies.Values) if (e) Destroy(e.gameObject);
            enemies.Clear();
            foreach (var z in zones.Values) z.Destroy();
            zones.Clear();
            foreach (var p in players) if (p.hero) { Destroy(p.hero.gameObject); p.hero = null; }
            if (view) Destroy(view.gameObject);
            view = null;
            Projectile.ClearAll();
            Fx.numbers.Clear();
            later.Clear();
        }

        void LoadFloor(int s, int f)
        {
            // keep hero health between floors
            var hp = new Dictionary<int, float>();
            foreach (var p in players) if (p.hero && !p.hero.down) hp[p.pid] = p.hero.hp;
            ClearWorld();
            seed = s; floor = f;
            if (f == 0)
            {
                foreach (var p in players) { p.relics.Clear(); p.secondLifeUsed = false; p.thunderCount = 0; p.gear[0] = p.gear[1] = p.offer[0] = p.offer[1] = default; }
                Camp.runSouls = 0; Camp.runs++;
            }
            else Camp.Gain(10, me);
            Camp.Save();
            castle = Castle.Generate(s, f);
            view = CastleView.Build(castle);
            roomState = new byte[castle.rooms.Count];
            sim = IsHost ? new Sim(this) : null;
            int i = 0;
            foreach (var p in players)
            {
                var pos = castle.HeroSpawn(0, i++);
                p.hero = Hero.Spawn(p, pos);
                if (hp.TryGetValue(p.pid, out var h) && f > 0) p.hero.hp = Mathf.Min(p.hero.maxHp, h + p.hero.maxHp * 0.25f);
            }
            state = GameState.Play;
            won = false;
            if (IsHost && f == 0)
                foreach (var p in players)
                    if (p.Lv(Up.StartingRelic) > 0)
                    {
                        var pool = new List<R>();
                        for (int k = 0; k < (int)R.Count; k++) if ((R)k != R.SplitShot || p.cls == HeroClass.Pyromancer) pool.Add((R)k);
                        sim.GrantRelic(p, pool[Random.Range(0, pool.Count)]);
                    }
            if (me?.hero) cam.Follow(me.hero);
            Notice(f >= Castle.FloorsPerAct - 1 ? "The Throne Floor" : $"Floor {f + 1}");
            Sfx.Ui("chime");
        }

        public void Notice(string text, float time = 3f)
        {
            notice = text; noticeT = time;
        }

        public Enemy FindBoss()
        {
            foreach (var e in enemies.Values) if (e && e.def.boss && e.hp > 0) return e;
            return null;
        }

        public PlayerInfo Player(int pid) => players.Find(p => p.pid == pid);

        public bool enemiesNear(Vector3 p, float r)
        {
            foreach (var e in enemies.Values) if (e && e.Alive && Hero.Flat(e.transform.position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        readonly List<(float t, System.Action a)> later = new List<(float, System.Action)>();
        /// <summary>Run a visual action after a delay (cleared with the world).</summary>
        public void After(float delay, System.Action a) => later.Add((Time.time + delay, a));

        void RunLater()
        {
            for (int i = later.Count - 1; i >= 0; i--)
                if (Time.time >= later[i].t) { var a = later[i].a; later.RemoveAt(i); a(); }
        }

        float stopUntil;
        /// <summary>A few frames of near-freeze on a solid hit (local feel only).</summary>
        public void HitStop(float seconds)
        {
            if (AutoTest.Running || state != GameState.Play) return;
            stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + seconds);
            Time.timeScale = 0.06f;
        }

        void LateUpdate()
        {
            if (Time.timeScale < 1f && Time.unscaledTime >= stopUntil) Time.timeScale = 1f;
        }

        public void BackToLobby()
        {
            if (IsHost)
            {
                state = GameState.Lobby;
                ShowMenuScene();
                BroadcastLobby();
                if (net == null) { state = GameState.Menu; players.Clear(); me = null; }
            }
        }

        // ------------------------------------------------------------ loop

        void Update()
        {
            SteamService.Tick();
            Poll();
            RunLater();
            if (noticeT > 0) noticeT -= Time.deltaTime;

            if (state == GameState.Play)
            {
                if (IsHost) sim?.Tick(Time.deltaTime);
                foreach (var z in zones.Values) z.Tick(Time.deltaTime);
                var dead = new List<ushort>();
                foreach (var kv in zones) if (kv.Value.Expired) dead.Add(kv.Key);
                foreach (var id in dead) { zones[id].Destroy(); zones.Remove(id); }

                sendT -= Time.deltaTime;
                if (sendT <= 0 && net != null)
                {
                    sendT = 0.05f;
                    if (IsHost) SendPlayerStates(); else if (me?.hero) SendMyState();
                }
                enemySendT -= Time.deltaTime;
                if (IsHost && net != null && enemySendT <= 0) { enemySendT = 1f / 15f; SendEnemyStates(); }
            }
        }

        void OnApplicationQuit()
        {
            Leave(false);
            SteamService.Shutdown();
        }
    }

    public static class Layers
    {
        public const int World = 0, Hero = 8, Enemy = 9;
        public const int WorldMask = 1 << World;
    }
}
