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
        public Custom look;
        public Hero hero;
        public bool local;
        public readonly List<R> relics = new List<R>();
        public byte[] ups = new byte[(int)Up.Count];   // camp upgrade levels (sent with Hello / Loadout)
        public readonly byte[][] skills = { new byte[AshenCrown.Skills.Nodes], new byte[AshenCrown.Skills.Nodes], new byte[AshenCrown.Skills.Nodes], new byte[AshenCrown.Skills.Nodes] };
        public byte[] SkillRanks => skills[(int)cls];        // skill tree ranks of the class being played
        public byte kitRelic = 255, kitWeapon, kitArmour, forge;   // what the player brings to a run (Shop: supplies, forge)
        public int thunderCount;
        public bool secondLifeUsed;
        public readonly Gear[] gear = new Gear[2];     // equipped weapon / armour (Gear.valid false = starting gear)
        public readonly Gear[] offer = new Gear[2];    // found but not yet taken
        public readonly List<Gear> bag = new List<Gear>();   // gear carried (owner only): swapped in the inventory, sold when the run ends
        public const int BagMax = 16;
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
        public bool crownBroken;   // the Ashen King fell this run: a win even if Act 2 kills you
        public bool act2Done;      // the Ember Crown fell: the whole run is done
        public string notice; public float noticeT;
        public bool godMode;     // autotest
        public float godDamage;  // autotest: what god mode swallowed (balance log)
        public readonly System.Collections.Generic.Dictionary<string, float> godBy = new System.Collections.Generic.Dictionary<string, float>();   // ...by source (host)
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
            // falling bodies only land on the world: they never push heroes or enemies around
            Physics.IgnoreLayerCollision(Layers.Ragdoll, Layers.Hero);
            Physics.IgnoreLayerCollision(Layers.Ragdoll, Layers.Enemy);
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 144;
            Settings.Load();
            Camp.Load();
            Difficulty.Load();
            Skills.Load();
            SteamService.Init();
            SteamService.OnJoinHost = id => JoinSteam(id);
            SteamService.CheckLaunchInvite();
            Updater.Begin(this);
            Physics.IgnoreLayerCollision(Layers.Hero, Layers.Hero);
            SetupAtmosphere();
            var camGo = new GameObject("Camera");
            cam = camGo.AddComponent<CamRig>();
            hud = gameObject.AddComponent<Hud>();
            gameObject.AddComponent<WorldLife>();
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

        public Vector3 menuRoom;
        readonly Transform[] menuHeroes = new Transform[4];

        /// <summary>One of the four title-screen heroes, wearing your saved look for that class.</summary>
        void MenuHero(int i)
        {
            if (menuHeroes[i]) Destroy(menuHeroes[i].gameObject);
            var def = ClassDef.All[i];
            var holder = new GameObject("MenuHero").transform;
            holder.SetParent(view.transform);
            holder.position = menuRoom + new Vector3((i - 1.5f) * 1.6f, 0, -1f);
            holder.rotation = Quaternion.Euler(0, 180 + (i - 1.5f) * 12, 0);
            var look = me != null && me.cls == def.id ? me.look : Custom.Load(def.id);
            var rig = CharacterRig.Create(holder, def.mat, 1f, def.weaponR, def.weaponL, look);
            rig.Loop(Hero.CalmIdle(def.id));
            rig.gameObject.AddComponent<MenuPoser>().Init(rig, def.id, i * 2.3f);
            if (def.id == HeroClass.Pyromancer && rig.handR) Fx.Flame(rig.handR, Vector3.zero, 0.35f);
            if (look.FinishMod is WMod fm) rig.ApplyGear(Gear.Weapon(fm, Rarity.Rare), default, def.id);
            rig.WeaponFinish(look.finish);
            menuHeroes[i] = holder;
        }

        public Transform MenuHeroOf(HeroClass c) => menuHeroes[(int)c];

        /// <summary>Rebuild your class's title-screen hero after a change of class or look.</summary>
        public void RefreshMenuHero()
        {
            if (InCamp) { SyncCampHeroes(); camp.RefreshStatue(me.cls); return; }
            if (state != GameState.Lobby && state != GameState.Menu || !view || menuRoom == Vector3.zero) return;
            if (me != null) MenuHero((int)me.cls);
        }

        void ShowMenuScene()
        {
            ClearWorld();
            castle = Castle.Generate(12345, 0, Area.Castle);
            view = CastleView.Build(castle);
            Sky.Apply(castle.biome, view.transform, castle.floor);
            menuScene = view.transform;
            int combat = castle.rooms.FindIndex(r => r.type == RoomType.Combat && r.pillars.Count > 0);
            if (combat < 0) combat = castle.rooms.FindIndex(r => r.type == RoomType.Combat);
            if (combat < 0) combat = 0;
            var room = castle.rooms[combat];
            // a few idle figures for the title screen
            menuRoom = room.Center;
            for (int i = 0; i < 4; i++) MenuHero(i);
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
            me = new PlayerInfo { pid = 0, conn = -1, name = Settings.PlayerName, cls = Settings.cls, local = true, look = Custom.Load(Settings.cls) };
            for (int u = 0; u < (int)Up.Count; u++) me.ups[u] = (byte)Camp.level[u];
            SyncSkills(me); Shop.FillKit(me);
            players.Add(me);
            state = GameState.Lobby;   // solo too: the camp, then "Begin the descent"
            EnterCamp();
        }

        // ------------------------------------------------------------ the camp between runs (walked on foot)

        public CampView camp;
        public bool InCamp => state == GameState.Lobby && camp != null;

        public void EnterCamp()
        {
            ClearWorld();
            castle = Castle.GenerateCamp();
            view = CastleView.Build(castle);
            Sky.Apply(castle.biome, view.transform, 0);
            roomState = new byte[castle.rooms.Count];
            camp = CampView.Build(view.transform, castle.rooms[0]);
            // a real target to test blows on: the host resolves them as in a run, everyone sees the numbers
            sim = IsHost ? new Sim(this) : null;
            TrainingDummy.Spawn(camp.dummyAt, camp.dummyYaw);
            // the camp is a dry, quiet evening: no rain, no storm
            foreach (var wf in view.GetComponentsInChildren<WeatherFx>()) Destroy(wf.gameObject);
            foreach (var sm in view.GetComponentsInChildren<SkyMotion>()) sm.storm = false;
            Shader.SetGlobalFloat("_GlobalWet", 0.15f); Shader.SetGlobalFloat("_GlobalRain", 0f);
            hud.CloseCampPanels();
            SyncCampHeroes();
        }

        /// <summary>Everyone in the party walks the camp; heroes are rebuilt when a class or look changes.</summary>
        public void SyncCampHeroes()
        {
            if (!InCamp) return;
            int i = 0;
            foreach (var p in players)
            {
                bool rebuild = !p.hero || p.hero.def.id != p.cls || !p.hero.builtLook.Equals(p.look);
                if (rebuild)
                {
                    var pos = p.hero ? p.hero.Pos : camp.spawn + new Vector3((i - 1.5f) * 1.6f, 0, 0);
                    float yaw = p.hero ? p.hero.yaw : 0f;
                    if (p.hero) Destroy(p.hero.gameObject);
                    p.hero = Hero.Spawn(p, pos);
                    p.hero.yaw = yaw; p.hero.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    if (p.local) cam.Follow(p.hero);
                }
                i++;
            }
            camp.ShowStatues();
        }

        /// <summary>The hero to show while changing looks: you in the camp, the title-screen figure otherwise.</summary>
        public Transform PreviewOf(HeroClass c) => InCamp && me?.hero ? me.hero.transform : menuHeroes[(int)c];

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
            foreach (var p in players) if (p.hero) { Destroy(p.hero.gameObject); p.hero = null; }
            hud.CloseCampPanels();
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
            me.cls = c; me.look = Custom.Load(c);
            if (IsHost) BroadcastLobby();
            else { w.Reset(Msg.SetClass).U8((byte)c); me.look.Write(w); Send(w, true); }
            RefreshMenuHero();
        }

        /// <summary>Difficulty or looks changed in the lobby: tell the party.</summary>
        public void LobbyChanged()
        {
            if (me == null) return;
            if (IsHost) BroadcastLobby();
            else { w.Reset(Msg.SetClass).U8((byte)me.cls); me.look.Write(w); Send(w, true); }
        }

        void BroadcastLobby()
        {
            w.Reset(Msg.Lobby).U8(players.Count);
            foreach (var p in players) { w.U8(p.pid).Str(p.name).U8((byte)p.cls); foreach (var b in p.SkillRanks) w.U8(b); p.look.Write(w); }
            w.U8((byte)Difficulty.level).U8(Difficulty.TormentByte);
            BroadcastW(true);
            SyncCampHeroes();
        }

        public void StartRun()
        {
            if (!IsHost) return;
            seed = Random.Range(1, int.MaxValue);
            dmgMul = 1; cdMul = 1; hpBonus = 0; staminaBonus = 0;
            RunStats.Reset();
            if (net == null) RunSave.Clear();
            resuming = null;
            BeginFloor(seed, 0, Area.Courtyard);
        }

        RunSaveData resuming;

        /// <summary>Solo: pick up the saved run at the start of the floor it was on.</summary>
        public void ContinueRun()
        {
            var d = RunSave.Peek();
            if (d == null) return;
            HostGame(false, false);
            var c = (HeroClass)Mathf.Clamp(d.cls, 0, 3);
            Settings.cls = c; me.cls = c; me.look = Custom.Load(c);
            Difficulty.level = (Diff)Mathf.Clamp(d.diff, 0, 2); Difficulty.SetTormentByte(d.torment);
            dmgMul = d.dmgMul; cdMul = d.cdMul; hpBonus = d.hpBonus; staminaBonus = d.staminaBonus;
            me.relics.Clear(); if (d.relics != null) foreach (var r in d.relics) me.relics.Add((R)r);
            if (d.gear != null && d.gear.Length >= 6)
                for (int s = 0; s < 2; s++)
                    me.gear[s] = new Gear { slot = (GearSlot)s, valid = d.gear[s * 3] == 1, mod = (byte)d.gear[s * 3 + 1], rarity = (Rarity)d.gear[s * 3 + 2] };
            me.bag.Clear();
            if (d.bag != null) for (int i = 0; i + 2 < d.bag.Length; i += 3) me.bag.Add(new Gear { slot = (GearSlot)d.bag[i], mod = (byte)d.bag[i + 1], rarity = (Rarity)d.bag[i + 2], valid = true });
            me.secondLifeUsed = d.secondLifeUsed;
            Camp.runSouls = d.runSouls;
            RunStats.Reset();
            RunStats.time = d.time; RunStats.kills = d.kills; RunStats.bossKills = d.bossKills; RunStats.parries = d.parries; RunStats.perfectDodges = d.perfectDodges;
            RunStats.envKills = d.envKills; RunStats.damageDealt = d.damageDealt; RunStats.damageTaken = d.damageTaken; RunStats.bestHit = d.bestHit;
            visited.Clear(); if (d.visited != null) foreach (var a in d.visited) if (a != d.area) visited.Add((Area)a);
            resuming = d;
            seed = d.seed;
            BeginFloor(d.seed, d.floor, (Area)d.area);
        }

        void SaveRun()
        {
            if (net != null || !IsHost || me == null || (AutoTest.Running && !AutoTest.AllowFeats)) return;
            var d = new RunSaveData
            {
                seed = seed, floor = floor, area = (int)area, cls = (int)me.cls, diff = (int)Difficulty.level, torment = Difficulty.TormentByte,
                runSouls = Camp.runSouls, hpBonus = hpBonus, staminaBonus = staminaBonus, dmgMul = dmgMul, cdMul = cdMul,
                hpFrac = me.hero ? me.hero.hp / Mathf.Max(1, me.hero.maxHp) : 1f, time = RunStats.time,
                secondLifeUsed = me.secondLifeUsed, kills = RunStats.kills, bossKills = RunStats.bossKills, parries = RunStats.parries,
                perfectDodges = RunStats.perfectDodges, envKills = RunStats.envKills, damageDealt = RunStats.damageDealt, damageTaken = RunStats.damageTaken, bestHit = RunStats.bestHit,
                stamp = System.DateTime.Now.ToString("d MMM HH:mm"),
            };
            var vis = new List<int>(); foreach (var a in visited) vis.Add((int)a); d.visited = vis.ToArray();
            var rel = new List<int>(); foreach (var r in me.relics) rel.Add((int)r); d.relics = rel.ToArray();
            d.gear = new[] { me.gear[0].valid ? 1 : 0, me.gear[0].mod, (int)me.gear[0].rarity, me.gear[1].valid ? 1 : 0, me.gear[1].mod, (int)me.gear[1].rarity };
            var bag = new List<int>(); foreach (var b in me.bag) { bag.Add((int)b.slot); bag.Add(b.mod); bag.Add((int)b.rarity); } d.bag = bag.ToArray();
            RunSave.Write(d);
        }

        public Area area = Area.Courtyard;
        public float arenaEnd;

        /// <summary>The nearest thing the local hero can use right now, with its prompt (null when none).</summary>
        public CastleView.Point FindInteract(Vector3 pos, out string prompt)
        {
            prompt = null;
            if (!view) return null;
            CastleView.Point best = null; float bd = 3.6f;
            foreach (var pt in view.points)
            {
                if (!pt.t) continue;
                float d = Hero.Flat(pt.t.position - pos).magnitude;
                if (d >= bd) continue;
                var r = castle.rooms[pt.room];
                byte st = roomState[pt.room];
                string text = null;
                switch (r.type)
                {
                    case RoomType.Shrine: if (st != 3) text = "pray at the shrine (heals everyone)"; break;
                    case RoomType.Treasure: if (st != 3) text = "open the chest"; break;
                    case RoomType.Altar: if (st != 3) text = "take the altar's bargain: 2 relics each, enemies hit 25% harder this floor"; break;
                    case RoomType.Secret:
                        if (pt.opt == 0 && st == 0) text = "break the cracked wall";
                        else if (pt.opt == 1 && st == 2) text = "open the hidden chest";
                        break;
                    case RoomType.Smithy:
                        {
                            int cost = Sim.SmithCost(me, pt.opt);
                            string what = pt.opt switch
                            {
                                0 => me != null && me.gear[0].valid ? "temper your weapon (+1 rarity)" : "forge you a fine weapon",
                                1 => me != null && me.gear[1].valid ? "reinforce your armour (+1 rarity)" : "fit you with sturdy armour",
                                _ => "reforge your weapon with a new power",
                            };
                            text = cost < 0 ? (pt.opt == 2 ? "reforge: find a weapon first" : "already as good as it gets") : $"blacksmith: {what} for {cost} souls  <color=#bbbbbb>(you have {Camp.souls})</color>";
                            break;
                        }
                    case RoomType.Merchant:
                        {
                            int cost = Sim.MerchantCost[pt.opt];
                            string ware = pt.opt == 0 ? "healing draught (full health)" : pt.opt == 1 ? "a random relic" : "a weapon or armour piece";
                            text = $"buy {ware} for {cost} souls  <color=#bbbbbb>(you have {Camp.souls})</color>";
                            break;
                        }
                    case RoomType.Boss:
                        if (st == 2 && pt.opt < nextAreas.Length)
                        {
                            if (nextAreas[pt.opt] == Area.Count) text = "<b>leave victorious</b>  <color=#bbbbbb>(end the run here with the crown broken)</color>";
                            else
                            {
                                var nb = Biome.Get(nextAreas[pt.opt]);
                                text = $"enter <b>{nb.name}</b>  <color=#bbbbbb>({nb.subtitle}{(nb.Act2 && !Biome.Get(area).Act2 ? " · Act II: much harder, double souls" : "")})</color>";
                            }
                        }
                        break;
                }
                if (text == null) continue;
                best = pt; bd = d; prompt = text;
            }
            return best;
        }
        /// <summary>The nearest unread lore page within reach.</summary>
        public CastleView.LorePage FindLore(Vector3 pos)
        {
            if (!view) return null;
            foreach (var lp in view.lorePages) if (!lp.taken && lp.t && Hero.Flat(lp.t.position - pos).magnitude < 2.2f) return lp;
            return null;
        }

        public Area[] nextAreas = new Area[0];        // the two portals after this floor's boss
        readonly List<Area> visited = new List<Area>();

        void BeginFloor(int s, int f, Area a)
        {
            if (floorLoading) return;
            floorLoading = true;
            if (f == 0) visited.Clear();
            visited.Add(a);
            // route choice: two unvisited areas, then the castle
            Area[] opts;
            if (f == 0) { crownBroken = false; act2Done = false; }
            // Act 2 (after the king's throne): the Citadel, then the Wastes and the Undercroft in the order you choose,
            // then the Throne of Embers. Area.Count as a portal = leave the run victorious.
            if (f >= Castle.FloorsTotal - 1) opts = new Area[0];
            else if (a == Area.Castle) opts = new[] { Area.Citadel, Area.Count };
            else if (a == Area.Citadel) opts = new[] { Area.Wastes, Area.Undercroft };
            else if (a == Area.Wastes || a == Area.Undercroft) opts = visited.Contains(Area.Wastes) && visited.Contains(Area.Undercroft) ? new[] { Area.EmberThrone } : new[] { a == Area.Wastes ? Area.Undercroft : Area.Wastes };
            else if (f == Castle.FloorsPerAct - 2) opts = new[] { Area.Castle };
            else
            {
                var pool = new List<Area>();
                foreach (var m in Biome.Middle) if (!visited.Contains(m)) pool.Add(m);
                for (int i = 0; i < pool.Count; i++) { int j = Random.Range(i, pool.Count); (pool[i], pool[j]) = (pool[j], pool[i]); }
                opts = pool.Count >= 2 ? new[] { pool[0], pool[1] } : pool.Count == 1 ? new[] { pool[0] } : new[] { Area.Castle };
            }
            w.Reset(Msg.StartFloor).I32(s).U8(f).U8((byte)a).U8(opts.Length);
            foreach (var o in opts) w.U8((byte)o);
            w.U8((byte)players.Count);
            foreach (var p in players) { w.U8(p.pid).Str(p.name).U8((byte)p.cls); p.look.Write(w); }
            w.U8((byte)Difficulty.level).U8(Difficulty.TormentByte);
            BroadcastW(true);
            // host / solo: one frame of the loading screen first, then build
            hud.BeginLoading(Biome.Get(a));
            StartCoroutine(LoadNextFrame(s, f, a, opts));
        }

        System.Collections.IEnumerator LoadNextFrame(int s, int f, Area a, Area[] opts)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            LoadFloor(s, f, a, opts);
        }

        /// <summary>Host: test / debug jump straight to an area.</summary>
        public void HostGoTo(int f, Area a) => BeginFloor(seed, f, a);

        // ------------------------------------------------------------ world

        void ClearWorld()
        {
            camp = null;
            foreach (var e in enemies.Values) if (e) Destroy(e.gameObject);
            enemies.Clear();
            foreach (var z in zones.Values) z.Destroy();
            zones.Clear();
            Decals.Clear();
            Breakables.Clear();
            WorldLife.Clear(); Critters.Clear();
            foreach (var p in players) if (p.hero) { Destroy(p.hero.gameObject); p.hero = null; }
            if (view) Destroy(view.gameObject);
            view = null;
            Projectile.ClearAll();
            Fx.numbers.Clear();
            later.Clear();
        }

        void LoadFloor(int s, int f, Area a, Area[] opts)
        {
            area = a; nextAreas = opts;
            // keep hero health between floors
            var hp = new Dictionary<int, float>();
            foreach (var p in players) if (p.hero && !p.hero.down) hp[p.pid] = p.hero.hp;
            ClearWorld();
            seed = s; floor = f;
            var res = resuming; resuming = null;
            if (f == 0 && res == null)
            {
                foreach (var p in players) { p.relics.Clear(); p.secondLifeUsed = false; p.thunderCount = 0; p.gear[0] = p.gear[1] = p.offer[0] = p.offer[1] = default; p.bag.Clear(); }
                Camp.runSouls = 0; Camp.runs++;
            }
            else if (res == null) Camp.Gain(10, me);
            if (f > 0 && res == null && players.Count > 1) Feats.Award(Feat.Companions);
            Camp.Save();
            if (!hud.Loading) hud.BeginLoading(Biome.Get(a));   // clients: the screen covers the pop-in after the build
            castle = Castle.Generate(s, f, a);
            view = CastleView.Build(castle);
            Sky.Apply(castle.biome, view.transform, castle.floor);
            roomState = new byte[castle.rooms.Count];
            sim = IsHost ? new Sim(this) : null;
            int i = 0;
            foreach (var p in players)
            {
                var pos = castle.HeroSpawn(0, i++);
                p.hero = Hero.Spawn(p, pos);
                if (hp.TryGetValue(p.pid, out var h) && f > 0) p.hero.hp = Mathf.Min(p.hero.maxHp, h + p.hero.maxHp * 0.25f);
                if (res != null && p.local) p.hero.hp = Mathf.Max(1, p.hero.maxHp * res.hpFrac);
            }
            state = GameState.Play;
            won = false;
            if (f == 0 && Omens.On) Notice(Omens.Summary + "  (Torment " + Difficulty.Roman(Difficulty.torment) + ")", 6f);
            if (IsHost && f == 0 && res == null)
                foreach (var p in players)
                    foreach (var rel in AshenCrown.Skills.Passives(p)) sim.GrantRelic(p, rel);   // skill tree passives
            if (IsHost && f == 0 && res == null)
                foreach (var p in players)
                {
                    if (p.Lv(Up.StartingRelic) > 0)
                    {
                        var pool = new List<R>();
                        for (int k = 0; k < (int)R.Count; k++) if ((R)k != R.SplitShot || p.cls == HeroClass.Pyromancer) pool.Add((R)k);
                        sim.GrantRelic(p, pool[Random.Range(0, pool.Count)]);
                    }
                    // the quartermaster's supplies and the camp forge
                    if (p.kitRelic < (int)R.Count) sim.GrantRelic(p, (R)p.kitRelic);
                    for (int sl = 0; sl < 2; sl++)
                    {
                        int rar = Shop.StartRarity(p, sl);
                        if (rar >= 0) sim.GiveGear(p, sl, (Rarity)rar);
                    }
                    p.kitRelic = 255; p.kitWeapon = p.kitArmour = 0;   // used up (the owner's PC clears its own)
                }
            if (f == 0 && res == null) Shop.UseSupplies();
            if (me?.hero) cam.Follow(me.hero);
            var bio = castle.biome;
            Notice($"{bio.name}\n<size=60%>{bio.subtitle}</size>", 4.5f);
            // static hazards exist on every peer (same seed), the host does their damage
            for (int hi = 0; hi < castle.hazards.Count; hi++)
            {
                var hz = castle.hazards[hi];
                ushort zid = (ushort)(65000 + hi);
                zones[zid] = new Zone(zid, hz.kind, hz.pos, hz.radius, 1e6f, 255);
            }
            Sfx.Ui("chime");
            floorLoading = false;
            hud.FloorReady();
            SaveRun();
            if (f == 0 && res == null && !Tutorial.Done && net == null && !AutoTest.Running) Tutorial.Begin();
        }

        bool floorLoading;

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

        public bool enemiesNear(Vector3 p, float r, bool realOnly = false)
        {
            foreach (var e in enemies.Values) if (e && e.Alive && !(realOnly && e.dummy) && Hero.Flat(e.transform.position - p).sqrMagnitude < r * r) return true;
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
        /// <summary>Slow motion for a moment (solo only: in co-op everyone shares one clock).</summary>
        public void SlowMo(float scale, float seconds)
        {
            if (net != null || state != GameState.Play) return;
            stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + seconds);
            Time.timeScale = Mathf.Min(Time.timeScale, scale);
        }

        /// <summary>The boss's last moment: slow motion (solo) and a slow orbit around it.</summary>
        public void BossFell(Enemy boss)
        {
            if (state != GameState.Play || !boss) return;
            if (!AutoTest.Running) cam.KillCam(boss, 2.6f);
            if (net == null && !AutoTest.Running) { stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + 1.9f); Time.timeScale = 0.22f; }
        }

        public void HitStop(float seconds)
        {
            if (AutoTest.Running || state != GameState.Play) return;
            if (Time.timeScale < 0.5f && Time.unscaledTime < stopUntil) return;   // already in slow motion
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
                BroadcastLobby();
                EnterCamp();   // back to the camp (solo too)
            }
        }

        // ------------------------------------------------------------ loop

        void Update()
        {
            SteamService.Tick();
            Controls.Tick();
            Poll();
            if (floorLoading) return;   // one frame of loading screen before the floor is built
            RunLater();
            if (noticeT > 0) noticeT -= Time.deltaTime;

            if (state == GameState.Play)
            {
                if (!hud.MenuOpen || net != null) RunStats.time += Time.deltaTime;
                Tutorial.Tick(Time.deltaTime);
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
            else if (InCamp)
            {
                if (IsHost) sim?.CampTick(Time.deltaTime);
                foreach (var z in zones.Values) z.Tick(Time.deltaTime);
                var gone = new List<ushort>();
                foreach (var kv in zones) if (kv.Value.Expired) gone.Add(kv.Key);
                foreach (var id in gone) { zones[id].Destroy(); zones.Remove(id); }
                // walking the camp together
                sendT -= Time.deltaTime;
                if (sendT <= 0 && net != null)
                {
                    sendT = 0.05f;
                    if (IsHost) SendPlayerStates(); else if (me?.hero) SendMyState();
                }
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
        public const int World = 0, Hero = 8, Enemy = 9, Barrier = 10, Ragdoll = 11;   // Barrier: invisible outdoor walls (block bodies, not the camera)
        public const int WorldMask = 1 << World;
        public const int SolidMask = (1 << World) | (1 << Barrier);   // what bodies, dashes and projectiles stop at
    }
}
