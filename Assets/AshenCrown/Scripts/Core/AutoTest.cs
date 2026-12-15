using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// -autotest [scenario] -shots DIR : plays itself (menu, lobby, every class fighting a room, the boss)
    /// and writes screenshots plus a log, then quits. Used by the Visual test workflow.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        public static bool Running;
        public static bool Requested => Environment.GetCommandLineArgs().Contains("-autotest");
        string dir, scenario;
        int shot;
        readonly StringBuilder log = new StringBuilder();
        int errors;

        static string Arg(string n, string d)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1];
            return d;
        }

        void Start()
        {
            Running = true;
            dir = Arg("-shots", Path.Combine(Application.persistentDataPath, "shots"));
            scenario = Arg("-autotest", "all");
            if (scenario.StartsWith("-")) scenario = "all";
            Directory.CreateDirectory(dir);
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    errors++;
                    if (errors < 60) log.AppendLine($"[{type}] {msg}\n{stack}");
                }
            };
            QualitySettings.vSyncCount = 0;
            Time.maximumDeltaTime = 0.1f;
            StartCoroutine(Run());
        }

        void Log(string s) { log.AppendLine($"{Time.realtimeSinceStartup:0.0}s  {s}"); Debug.Log("[autotest] " + s); }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, $"{++shot:00}_{name}.jpg"), tex.EncodeToJPG(88));
            Destroy(tex);
            Log("shot " + name);
        }

        IEnumerator Run()
        {
            var g = Game.I;
            yield return new WaitForSeconds(2.5f);
            if (scenario == "coophost" || scenario == "coopclient")
            {
                yield return Coop(g, scenario == "coophost");
                Finish();
                yield break;
            }
            yield return Shot("menu");
            if (scenario == "all" || scenario == "gui") yield return GuiScreens(g);

            g.HostGame(false, true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("lobby");
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2f);
            yield return Shot("start_room");

            yield return ClassLineup(g);

            if (scenario == "all" || scenario == "combat")
            {
                var fights = g.castle.rooms.Where(r => r.type == RoomType.Combat || r.type == RoomType.Elite).ToList();
                for (int i = 0; i < 4 && i < fights.Count; i++)
                {
                    SwapClass(g, (HeroClass)i);
                    // exercise relics and combos with each class
                    var give = i switch
                    {
                        0 => new[] { R.WideArc, R.ThunderRing, R.TinderBox },
                        1 => new[] { R.SplitShot, R.Kindling, R.BigBang },
                        2 => new[] { R.OilPouch, R.VampireFang, R.Conductor },
                        _ => new[] { R.WarBanner, R.FrostSigil, R.EmberCore },
                    };
                    foreach (var rel in give) g.sim.GrantRelic(g.me, rel);
                    // gear visuals per class: weapon element + armour style
                    var wm = new[] { WMod.Flame, WMod.Frost, WMod.Storm, WMod.Blood }[i];
                    var am = new[] { AMod.Gilded, AMod.Warded, AMod.Shadow, AMod.Spiked }[i];
                    g.me.gear[0] = Gear.Weapon(wm, (Rarity)(i % 4));
                    g.me.gear[1] = Gear.Armour(am, Rarity.Legendary);
                    g.OnGear(g.me, 0); g.OnGear(g.me, 1);
                    yield return Fight(g, fights[i], ((HeroClass)i).ToString());
                }
                var treasure = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Treasure);
                if (treasure != null)
                {
                    g.me.hero.Teleport(treasure.Center + new Vector3(0, 0, -2.5f));
                    yield return new WaitForSeconds(1f);
                    yield return Shot("treasure_room");
                    g.SendInteract(treasure.index);
                    yield return new WaitForSeconds(1f);
                    yield return Shot("treasure_opened");
                }
                var stairs = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Stairs);
                if (stairs != null)
                {
                    g.me.hero.Teleport(stairs.Center + new Vector3(0, 0, -4f));
                    yield return new WaitForSeconds(1f);
                    yield return Shot("stairs_room");
                }
                // pause menu with the relic list, then settings
                g.hud.MenuOpen = true;
                yield return new WaitForSeconds(0.3f);
                yield return Shot("pause_relics");
                g.hud.settingsOpen = true;
                yield return new WaitForSeconds(0.3f);
                yield return Shot("settings");
                g.hud.settingsOpen = false; g.hud.MenuOpen = false;
            }

            if (scenario == "all" || scenario == "boss")
            {
                g.HostNextFloor(); // floor 2
                yield return new WaitForSeconds(1f);
                yield return Shot("floor2_start");
                g.HostNextFloor(); // throne floor
                yield return new WaitForSeconds(1f);
                SwapClass(g, HeroClass.Knight);
                var boss = g.castle.rooms.First(r => r.type == RoomType.Boss);
                yield return Fight(g, boss, "Boss", 70f);
                yield return new WaitForSeconds(6f);
                yield return Shot("end_screen");
            }

            Finish();
        }

        void Finish()
        {
            Log($"messages received: " + string.Join(", ", Enumerable.Range(0, 64).Where(i => Game.msgCount[i] > 0).Select(i => $"{(Msg)i}={Game.msgCount[i]}")));
            Log($"done, {errors} errors");
            File.WriteAllText(Path.Combine(dir, "autotest.log"), log.ToString());
            Application.Quit();
        }

        /// <summary>Camp, settings and pause screens, plus relics and combos shown in the HUD.</summary>
        IEnumerator GuiScreens(Game g)
        {
            Camp.souls += 500;
            g.hud.campOpen = true;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("camp");
            Camp.Buy(Up.Vitality); Camp.Buy(Up.Might); Camp.Buy(Up.StartingRelic);
            yield return new WaitForSeconds(0.2f);
            yield return Shot("camp_bought");
            g.hud.campOpen = false;
        }

        /// <summary>Two processes on one machine: host (Knight) and client (Pyromancer) over UDP 127.0.0.1.</summary>
        IEnumerator Coop(Game g, bool host)
        {
            string tag = host ? "host" : "client";
            if (host)
            {
                Settings.cls = HeroClass.Knight;
                g.HostGame(false, true);
                float t = 0;
                while (g.players.Count < 2 && t < 180f) { t += Time.deltaTime; yield return null; }
                Log($"host: {g.players.Count} players after {t:0}s");
                yield return new WaitForSeconds(3f);
                yield return Shot("host_lobby");
                if (g.players.Count < 2) { Log("ERROR: client never joined"); errors++; yield break; }
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(3f);
                yield return Shot("host_start");
                var room = g.castle.rooms.First(r => r.type == RoomType.Combat);
                yield return Fight(g, room, "host", 60f);
                // check the remote hero is alive and moving
                var other = g.players.First(p => !p.local);
                Log($"host: remote hero {(other.hero ? "present" : "MISSING")} at {other.hero?.Pos}, room state {g.roomState[room.index]}");
                if (!other.hero) errors++;
                yield return new WaitForSeconds(8f);
                yield return Shot("host_end");
            }
            else
            {
                Settings.cls = HeroClass.Pyromancer;
                yield return new WaitForSeconds(4f);
                g.JoinIp("127.0.0.1");
                float t = 0;
                while (g.me == null && t < 120f) { t += Time.deltaTime; yield return null; }
                Log($"client: welcome {(g.me != null ? "ok pid " + g.me.pid : "FAILED")} after {t:0}s");
                if (g.me == null) { errors++; yield break; }
                g.SetClass(HeroClass.Pyromancer);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("client_lobby");
                t = 0;
                while (g.state != GameState.Play && t < 240f) { t += Time.deltaTime; yield return null; }
                Log($"client: run started {(g.state == GameState.Play ? "yes" : "NO")} after {t:0}s, players {g.players.Count}");
                if (g.state != GameState.Play) { errors++; yield break; }
                g.godMode = true;
                yield return new WaitForSeconds(2f);
                yield return Shot("client_start");
                // follow the host into the fight and help
                t = 0; int shots = 0; float next = 6f, castT = 0; int slot = 1;
                int seenEnemies = 0;
                var hero = g.me.hero;
                while (t < 150f && g.state == GameState.Play)
                {
                    t += Time.deltaTime;
                    seenEnemies = Mathf.Max(seenEnemies, g.enemies.Count);
                    Enemy target = null; float bd = float.MaxValue;
                    foreach (var e in g.enemies.Values) if (e && e.Alive && e.state != 0) { float d = (e.transform.position - hero.Pos).sqrMagnitude; if (d < bd) { bd = d; target = e; } }
                    var hostHero = g.players.FirstOrDefault(p => !p.local)?.hero;
                    g.cam.Locked = target;
                    if (target)
                    {
                        float d = Mathf.Sqrt(bd);
                        hero.autoMove = d > 9f ? Hero.Flat(target.transform.position - hero.Pos).normalized : Vector3.zero;
                        castT -= Time.deltaTime;
                        if (castT <= 0) { castT = 1f; if (hero.cd[slot] <= 0) hero.AutoCast(slot); slot = slot % 4 + 1; }
                        hero.AutoCast(0);
                    }
                    else if (hostHero && (hostHero.Pos - hero.Pos).magnitude > 4f) hero.autoMove = Hero.Flat(hostHero.Pos - hero.Pos).normalized;
                    else hero.autoMove = Vector3.zero;
                    if (t > next && shots < 4) { next = t + 6f; shots++; yield return Shot($"client_fight{shots}"); }
                    if (seenEnemies > 0 && g.enemies.Count == 0 && g.roomState.Any(st => st == 2)) break;
                    yield return null;
                }
                hero.autoMove = null;
                Log($"client: saw up to {seenEnemies} enemies, cleared rooms {g.roomState.Count(st => st == 2)}, my hp {hero.hp}/{hero.maxHp}");
                if (seenEnemies == 0) { Log("ERROR: client never saw enemies"); errors++; }
                yield return new WaitForSeconds(2f);
                yield return Shot("client_after");
            }
            Log($"{tag} done");
        }

        void SwapClass(Game g, HeroClass c)
        {
            var me = g.me;
            var pos = me.hero ? me.hero.Pos : g.castle.HeroSpawn(0, 0);
            if (me.hero) Destroy(me.hero.gameObject);
            me.cls = c;
            me.hero = Hero.Spawn(me, pos);
            g.cam.Follow(me.hero);
        }

        readonly CharacterRig[] lineup = new CharacterRig[4];

        IEnumerator ClassLineup(Game g)
        {
            var start = g.castle.rooms[0];
            var root = new GameObject("Lineup").transform;
            var center = start.Center + new Vector3(0, 0, 3f);
            for (int i = 0; i < 4; i++)
            {
                var def = ClassDef.All[i];
                var h = new GameObject(def.name).transform;
                h.SetParent(root);
                h.position = center + new Vector3((i - 1.5f) * 1.5f, 0, 0);
                h.rotation = Quaternion.Euler(0, 180, 0);
                var rig = CharacterRig.Create(h, def.mat, 1f, def.weaponR, def.weaponL);
                rig.Loop(def.idle);
                lineup[i] = rig;
            }
            var hp = g.me.hero.Pos; g.me.hero.Teleport(start.Center + new Vector3(5, 0, -5));
            g.cam.useShot = true;
            g.cam.shotOverride = center + new Vector3(0, 1.4f, -4.6f);
            g.cam.shotRot = Quaternion.LookRotation(center + Vector3.up * 1.0f - g.cam.shotOverride);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("classes");
            for (int i = 0; i < 4; i++)
                lineup[i].ApplyGear(Gear.Weapon(new[] { WMod.Flame, WMod.Frost, WMod.Storm, WMod.Blood }[i], Rarity.Legendary),
                                    Gear.Armour(new[] { AMod.Gilded, AMod.Warded, AMod.Shadow, AMod.Spiked }[i], Rarity.Epic), ClassDef.All[i].id);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("classes_gear");
            g.cam.shotOverride = center + new Vector3(-2.25f, 1.3f, -1.6f);
            g.cam.shotRot = Quaternion.LookRotation(center + new Vector3(-2.25f, 1.0f, 0) - g.cam.shotOverride);
            yield return Shot("knight_close");
            g.cam.shotOverride = center + new Vector3(0.75f, 1.3f, -1.6f);
            g.cam.shotRot = Quaternion.LookRotation(center + new Vector3(0.75f, 1.0f, 0) - g.cam.shotOverride);
            yield return Shot("rogue_close");
            g.cam.useShot = false;
            Destroy(root.gameObject);
            g.me.hero.Teleport(hp);
        }

        IEnumerator Fight(Game g, Room room, string tag, float timeout = 45f)
        {
            var hero = g.me.hero;
            var door = room.doors.OrderBy(d => (d.pos - hero.Pos).sqrMagnitude).First();
            hero.Teleport(door.pos - door.outward * 3f);
            hero.yaw = Quaternion.LookRotation(-door.outward).eulerAngles.y;
            g.cam.Follow(hero);
            Log($"fight {tag} in room {room.index} ({room.type})");
            float t = 0, nextShot = 2.5f;
            int shots = 0, slot = 1;
            float castT = 0;
            while (t < timeout)
            {
                t += Time.deltaTime;
                // pilot: walk to the nearest enemy, attack, use abilities in turn
                Enemy target = null; float bd = float.MaxValue;
                foreach (var e in g.enemies.Values) if (e && e.Alive && e.state != 0) { float d = (e.transform.position - hero.Pos).sqrMagnitude; if (d < bd) { bd = d; target = e; } }
                g.cam.Locked = target;
                if (target)
                {
                    float d = Mathf.Sqrt(bd);
                    float want = hero.def.id == HeroClass.Pyromancer ? 9f : 1.9f;
                    hero.autoMove = d > want ? Hero.Flat(target.transform.position - hero.Pos).normalized : Vector3.zero;
                    castT -= Time.deltaTime;
                    if (castT <= 0)
                    {
                        castT = 0.9f;
                        if (hero.cd[slot] <= 0) { hero.AutoCast(slot); }
                        slot = slot % 4 + 1;
                    }
                    if (d < want + 1.5f) hero.AutoCast(0);
                }
                else hero.autoMove = Vector3.zero;

                if (t >= nextShot && shots < 3 && target)
                {
                    nextShot = t + 3.5f; shots++;
                    yield return Shot($"{tag}_fight{shots}");
                }
                if (g.offerT > 0 && g.offerSlot >= 0 && shots >= 1) { yield return Shot($"{tag}_gear_offer"); g.TakeOffer(); }
                if (g.roomState[room.index] == 2 || g.state == GameState.End) break;
                yield return null;
            }
            hero.autoMove = null;
            Log($"fight {tag} ended after {t:0.0}s, room state {g.roomState[room.index]}, enemies left {g.enemies.Count}");
            yield return Shot($"{tag}_after");
            if (g.offerT > 0 && g.offerSlot >= 0) g.TakeOffer();
            // clear leftovers so the next test starts clean
            foreach (var e in g.enemies.Values.ToList()) if (e && e.Alive && g.sim != null) g.sim.HitEnemy(e, 99999, null, false, 0, false);
            yield return new WaitForSeconds(1.5f);
        }
    }
}
