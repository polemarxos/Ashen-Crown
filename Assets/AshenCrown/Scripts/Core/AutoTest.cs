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
            yield return Shot("menu");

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

            Log($"done, {errors} errors");
            File.WriteAllText(Path.Combine(dir, "autotest.log"), log.ToString());
            Application.Quit();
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
                rig.Loop(def.id == HeroClass.Pyromancer ? "Spell_Simple_Idle_Loop" : "Sword_Idle");
            }
            var hp = g.me.hero.Pos; g.me.hero.Teleport(start.Center + new Vector3(5, 0, -5));
            g.cam.useShot = true;
            g.cam.shotOverride = center + new Vector3(0, 1.4f, -4.6f);
            g.cam.shotRot = Quaternion.LookRotation(center + Vector3.up * 1.0f - g.cam.shotOverride);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("classes");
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
                if (g.roomState[room.index] == 2 || g.state == GameState.End) break;
                yield return null;
            }
            hero.autoMove = null;
            Log($"fight {tag} ended after {t:0.0}s, room state {g.roomState[room.index]}, enemies left {g.enemies.Count}");
            yield return Shot($"{tag}_after");
            // clear leftovers so the next test starts clean
            foreach (var e in g.enemies.Values.ToList()) if (e && e.Alive && g.sim != null) g.sim.HitEnemy(e, 99999, null, false, 0, false);
            yield return new WaitForSeconds(1.5f);
        }
    }
}
