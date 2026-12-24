using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Playables;

namespace AshenCrown
{
    /// <summary>
    /// -autotest [scenario] -shots DIR : plays itself (menu, lobby, every class fighting a room, the boss)
    /// and writes screenshots plus a log, then quits. Used by the Visual test workflow.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        public static bool Running;
        public static bool SkipIntros;   // world tours skip the boss fly-ins to save time
        public static bool ForceEvents, AllowFeats;   // events scenario: thief / champion / mimic right away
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
            Quality.Apply();
            Time.maximumDeltaTime = 0.1f;
            StartCoroutine(Run());
        }

        void Log(string s) { log.AppendLine($"{Time.realtimeSinceStartup:0.0}s  {s}"); Debug.Log("[autotest] " + s); }

        bool noShots;   // balance runs: no screenshots, no rendering
        bool botDodge;  // balance runs: the bot plays like a careful player (dodges wind-ups aimed at it, leaves bad ground)
        float botDodgeCd;
        IEnumerator Shot(string name)
        {
            if (noShots) { Log("shot " + name + " (skipped)"); yield break; }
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
            if (scenario == "anim") { yield return Anim(g); Finish(); yield break; }
            if (scenario == "campwalk") { yield return CampWalk(g); Finish(); yield break; }
            if (scenario == "skins") { yield return SkinCheck(g); Finish(); yield break; }
            if (scenario == "legsenemy") { yield return LegCheckEnemies(g); Finish(); yield break; }
            if (scenario == "shapes") { yield return ShapesTest(g); Finish(); yield break; }
            if (scenario == "life") { yield return LifeTest(g); Finish(); yield break; }
            if (scenario == "hazards") { yield return HazardTest(g); Finish(); yield break; }
            if (scenario == "props") { yield return PropAudit(g); Finish(); yield break; }
            if (scenario == "legs") { yield return LegCheck(g); Finish(); yield break; }
            if (scenario == "stepcal") { yield return StepCal(g); Finish(); yield break; }
            if (scenario == "recorder")
            {
                // the player's animation debug log (F9 / F11): record a short run in the camp, check the files
                g.HostGame(false, true);
                yield return new WaitForSeconds(1.5f);
                var h = g.me.hero;
                AnimRecorder.I.StartRec();
                bool marked = false;
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 20f)
                {
                    float t = Time.unscaledTime - t0;
                    h.autoMove = t < 1f || t > 18f ? Vector3.zero : Quaternion.Euler(0, t * 25f, 0) * Vector3.forward;
                    if (!marked && t > 12f) { AnimRecorder.I.Mark(); marked = true; }
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(3f);
                h.autoMove = null;
                AnimRecorder.I.Stop();
                yield return new WaitForSeconds(1f);
                var p0 = AnimRecorder.I.LastPath;
                var lines = File.Exists(p0) ? File.ReadAllLines(p0) : new string[0];
                int cols = lines.Length > 0 ? lines[0].Split(',').Length : 0;
                Log($"recorder: {p0} {lines.Length} lines, {cols} columns; first row: {(lines.Length > 1 ? lines[1] : "-")}");
                foreach (var l in lines) if (!l.Contains(",MARK") && l.Split(',').Length != cols && !l.Contains(",camera,")) { Log("ERROR: recorder row with a different column count: " + l); errors++; break; }
                if (lines.Length < 20) { Log("ERROR: recorder wrote too few rows"); errors++; }
                if (!Directory.GetFiles(AnimRecorder.Folder, "*_mark1.zip").Any()) { Log("ERROR: F11 zip missing"); errors++; }
                foreach (var f in Directory.GetFiles(AnimRecorder.Folder)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
                Finish(); yield break;
            }
            if (scenario == "moves")
            {
                // every hero and enemy move filmed from the side at 30 fps (screens/anim): starts, stops, turns,
                // rolls, backsteps, walking, running, strafing, attacking
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                var c0 = g.castle.rooms[0].Center;
                int fr0 = Time.captureFramerate;
                Time.captureFramerate = 30;
                Hero H() => g.me.hero;
                foreach (var cls in new[] { HeroClass.Knight, HeroClass.Rogue, HeroClass.Warden })
                {
                    string n = cls.ToString().ToLowerInvariant();
                    SwapClass(g, cls);
                    H().Teleport(c0 + new Vector3(-7f, 0, -1f)); H().yaw = 90f; H().transform.rotation = Quaternion.Euler(0, 90f, 0);
                    yield return Rec($"mv_{n}_walk_start_stop", 75, i => { H().autoMove = i < 8 || i >= 55 ? Vector3.zero : Vector3.right * 0.4f; }, () => H().Pos);
                    yield return Rec($"mv_{n}_run_start_stop", 75, i => { H().autoMove = i < 8 || i >= 50 ? Vector3.zero : Vector3.right; }, () => H().Pos);
                    yield return Rec($"mv_{n}_reverse", 60, i => { H().autoMove = i < 25 ? Vector3.left : Vector3.right; }, () => H().Pos);
                    yield return Rec($"mv_{n}_roll", 45, i => { H().autoMove = i < 30 ? Vector3.right : Vector3.zero; if (i == 10) H().testDodge = true; }, () => H().Pos);
                    yield return Rec($"mv_{n}_backstep", 30, i => { H().autoMove = Vector3.zero; if (i == 6) H().testDodge = true; }, () => H().Pos);
                    yield return Rec($"mv_{n}_turn_in_place", 45, i => { H().autoMove = i == 5 ? Vector3.back * 0.05f : Vector3.zero; }, () => H().Pos);
                    yield return Rec($"mv_{n}_attack", 60, i => { H().autoMove = Vector3.zero; H().testAim = H().Pos + Vector3.right * 4f; if (i == 4 || i == 24 || i == 44) H().TestSwing(i / 20); if (i % 6 == 3) GripCheck(H().rig, $"{n} attack frame {i}"); }, () => H().Pos, 2.6f);
                    H().testAim = null;
                }
                H().autoMove = null;
                // enemies: walk up and swing at a standing hero, seen from the side
                var fightRoom = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Combat || r.type == RoomType.Elite);
                if (fightRoom != null)
                {
                    SwapClass(g, HeroClass.Knight);
                    var door = fightRoom.doors.OrderBy(d => (d.pos - H().Pos).sqrMagnitude).First();
                    H().Teleport(door.pos - door.outward * 2.5f);
                    g.cam.Follow(H());
                    Time.captureFramerate = fr0;
                    float t = 0;
                    while (t < 8f && !g.enemies.Values.Any(e => e && e.Alive && e.state != 0 && (e.transform.position - H().Pos).magnitude < 6f))
                    { t += Time.deltaTime; H().autoMove = Hero.Flat(fightRoom.Center - H().Pos).normalized * 0.6f; yield return null; }
                    H().autoMove = Vector3.zero;
                    Time.captureFramerate = 30;
                    yield return Rec("mv_enemies", 150, i => { H().autoMove = Vector3.zero; }, () => H().Pos, 5.5f);
                }
                Time.captureFramerate = fr0;
                Finish(); yield break;
            }
            if (scenario == "skills")
            {
                // every hero's abilities and ultimate, cast in an empty room and photographed from the side
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                var c0 = g.castle.rooms[0].Center;
                foreach (var cls in new[] { HeroClass.Pyromancer, HeroClass.Knight, HeroClass.Rogue, HeroClass.Warden })
                {
                    SwapClass(g, cls);
                    var h = g.me.hero;
                    h.Teleport(c0 + new Vector3(-2.5f, 0, -2f)); h.yaw = 45f; h.transform.rotation = Quaternion.Euler(0, 45f, 0);
                    h.testAim = c0 + new Vector3(2.5f, 0, 3f);
                    g.cam.useShot = true;
                    g.cam.shotOverride = c0 + new Vector3(-6.5f, 3.4f, -4f);
                    g.cam.shotRot = Quaternion.LookRotation(c0 + new Vector3(0.5f, 1.6f, 1f) - g.cam.shotOverride);
                    for (int slot = 1; slot <= 4; slot++)
                    {
                        h.cd[slot] = 0;
                        h.AutoCast(slot);
                        Log($"skill {cls} {slot}");
                        float[] at = slot == 4 && cls == HeroClass.Pyromancer ? new[] { 0.35f, 0.75f, 1.05f, 1.6f, 3.5f } : new[] { 0.25f, 0.7f };
                        float prev = 0;
                        for (int k = 0; k < at.Length; k++)
                        {
                            yield return new WaitForSeconds(at[k] - prev); prev = at[k];
                            yield return Shot($"skill_{cls}_{slot}_{k}");
                            if (k == 0)
                            {
                                // the cast up close from the side: hands, aim, feet (one frame later, game paused)
                                var wideAt = g.cam.shotOverride; var wideRot = g.cam.shotRot; float ts = Time.timeScale;
                                Time.timeScale = 0f;
                                var side = Quaternion.Euler(0, h.yaw + 90f, 0) * Vector3.forward;
                                g.cam.shotOverride = h.Pos + side * 2.8f + Vector3.up * 1.35f;
                                g.cam.shotRot = Quaternion.LookRotation(h.Pos + Vector3.up * 1.1f - g.cam.shotOverride);
                                yield return null; yield return null;
                                yield return Shot($"skill_{cls}_{slot}_close");
                                Time.timeScale = ts; g.cam.shotOverride = wideAt; g.cam.shotRot = wideRot;
                            }
                        }
                        yield return new WaitForSeconds(1.5f);
                    }
                    h.testAim = null;
                }
                g.cam.useShot = false;
                Finish(); yield break;
            }
            if (scenario == "lineup")
            {
                // only the scanned bodies (quick check): every body, armour, move, cloth and face
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                yield return MixamoLineup(g, g.castle.rooms[0].Center);
                Finish(); yield break;
            }
            if (scenario == "pose")
            {
                // every clip on every body measured (arms, torso, neck, retarget error), then the camp up close
                yield return PoseAudit();
                g.HostGame(false, true);
                yield return new WaitForSeconds(2f);
                yield return CampCloseups(g);
                Finish(); yield break;
            }
            if (scenario == "balance") { yield return Balance(g); Finish(); yield break; }
            if (scenario == "bossgait") { yield return BossGait(g); Finish(); yield break; }
            if (scenario == "fights")
            {
                // every enemy and boss up close: coming in, attacking, getting hit, dying (front and side)
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                yield return FightCloseups(g);
                Finish(); yield break;
            }
            if (scenario == "closeups")
            {
                // long hair on the heroes that have it, and the bosses' second-phase leaps frame by frame
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                yield return HairCloseups(g);
                yield return LeapCloseups(g);
                Finish(); yield break;
            }
            if (scenario == "events") { yield return EventsTour(g); Finish(); yield break; }
            if (scenario.StartsWith("glow")) { yield return GlowHunt(g, int.Parse(scenario.Substring(4))); Finish(); yield break; }
            yield return Shot("menu");
            if (scenario == "all" || scenario == "gui") yield return GuiScreens(g);

            g.HostGame(false, true);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("lobby");
            if (scenario == "all" || scenario == "gui") yield return CampTour(g);
            if (scenario == "all" || scenario == "gui")
            {
                // skill tree: level the knight and the pyromancer, learn a few nodes (incl. ability swaps)
                Skills.Gain(HeroClass.Knight, 2600); Skills.Gain(HeroClass.Pyromancer, 1200);
                foreach (var n in new[] { 0, 0, 1, 2, 3, 4, 8 }) Skills.Buy(HeroClass.Knight, n);
                foreach (var n in new[] { 4, 5, 8 }) Skills.Buy(HeroClass.Pyromancer, n);
                g.SendLoadout();
                g.hud.skillsOpen = true;
                yield return new WaitForSeconds(0.3f);
                yield return Shot("skills_knight");
                g.hud.skillsOpen = false;
                Log($"skills: knight level {Skills.Level(HeroClass.Knight)} spent {Skills.Spent(HeroClass.Knight)}, slot1 = {Skills.Ability(g.me, ClassDef.Get(HeroClass.Knight).abilities[0], 1).name}");
            }
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2f);
            yield return Shot("start_room");
            if (scenario == "all" || scenario == "gui")
            {
                g.hud.bigMap = true; yield return new WaitForSeconds(0.3f); yield return Shot("map_big"); g.hud.bigMap = false;
                yield return InventoryCheck(g);
                Controls.TestSkillInfo = true; yield return new WaitForSeconds(0.2f); yield return Shot("skill_cards"); Controls.TestSkillInfo = false;
                g.hud.SetPhoto(true); yield return new WaitForSeconds(0.5f); yield return Shot("photo_mode"); g.hud.SetPhoto(false);
                Log($"photo mode timescale back to {Time.timeScale}");
                // floor marks and breakable props
                var hp0 = g.me.hero.Pos;
                var cf = Hero.Flat(g.cam.transform.forward).normalized; var cr = Vector3.Cross(Vector3.up, cf);
                Decals.Add(DecalKind.Blood, hp0 + cf * 2f + cr * 1.6f, 1.4f);
                Decals.Add(DecalKind.Scorch, hp0 + cf * 2.5f - cr * 1.6f, 2f);
                Decals.Add(DecalKind.Crack, hp0 + cf * 4f, 2f);
                Log($"decals placed in front of the camera, base material {(Art.Mat("Base_Decal") ? Art.Mat("Base_Decal").shader.name : "missing")}");
                yield return new WaitForSeconds(0.3f);
                yield return Shot("decals");
                // the new effects, side by side in front of the camera
                Vfx.Explosion(hp0 + cf * 5f - cr * 3f, 2.5f, Elem.Fire, 1.5f);
                Vfx.Explosion(hp0 + cf * 5f - cr * 1f, 2.2f, Elem.Frost, 1f);
                Vfx.Explosion(hp0 + cf * 5f + cr * 1f, 2.2f, Elem.Poison, 1f);
                Vfx.Explosion(hp0 + cf * 5f + cr * 3f, 2.2f, Elem.Holy, 1f);
                yield return new WaitForSeconds(0.12f);
                yield return Shot("vfx_blast");
                yield return new WaitForSeconds(0.5f);
                yield return Shot("vfx_after");
                Vfx.Impact(hp0 + cf * 2f + Vector3.up, -cf, ImpactKind.Blood, 30);
                Vfx.Impact(hp0 + cf * 2f + cr + Vector3.up, -cf, ImpactKind.Bone, 30);
                Vfx.Impact(hp0 + cf * 2f - cr + Vector3.up, -cf, ImpactKind.Spark, 30);
                yield return new WaitForSeconds(0.08f);
                yield return Shot("vfx_impacts");
                bool god = g.godMode; g.godMode = false;
                bool perfect = g.me.hero.TestPerfectDodge();
                g.godMode = god;
                yield return new WaitForSeconds(0.1f);
                yield return Shot("perfect_dodge");
                Log($"perfect dodge test: counter ready {perfect}, timescale {Time.timeScale:0.00}");
                int bi = Breakables.Nearest(hp0, out var bat);
                Log($"breakables on floor: {Breakables.Count}, nearest {bi} at {Hero.Flat(bat - hp0).magnitude:0.0} m");
                if (bi >= 0)
                {
                    g.cam.transform.position = bat + new Vector3(0, 2.5f, -4f); g.cam.transform.LookAt(bat);
                    Breakables.Break(bi, bat + Vector3.back);
                    yield return new WaitForSeconds(0.25f);
                    yield return Shot("prop_break");
                    Log($"souls after break {Camp.runSouls}");
                }
            }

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
                g.HostGoTo(2, Area.Catacombs);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("floor3_start");
                g.HostGoTo(Castle.FloorsPerAct - 1, Area.Castle); // throne floor
                yield return new WaitForSeconds(1.5f);
                SwapClass(g, HeroClass.Knight);
                var boss = g.castle.rooms.First(r => r.type == RoomType.Boss);
                yield return Fight(g, boss, "Boss", 70f);
                yield return new WaitForSeconds(6f);
                yield return Shot("end_screen");
                if (g.state == GameState.End)
                {
                    Log($"inventory: run ended, sold {g.lastSaleCount} pieces for {g.lastSaleSouls} souls, bag now {g.me.bag.Count}");
                    if (g.me.bag.Count != 0 || (g.lastSaleCount > 0 && g.lastSaleSouls <= 0)) { Log("ERROR: gear not sold at the end of the run"); errors++; }
                }
            }

            if (scenario.StartsWith("world") || scenario == "act2") yield return World(g);

            Finish();
        }

        /// <summary>Tours every area: overview, a fight, each special room, the boss, the route portals.</summary>
        IEnumerator World(Game g)
        {
            Camp.souls += 400;
            // world1: courtyard (with a real portal) and the outdoor areas; world2: the indoor areas and the throne
            var tour = (scenario == "act2" ? new[] { Area.Castle, Area.Citadel, Area.Wastes, Area.Undercroft, Area.EmberThrone }
                     : scenario == "world3" ? new[] { Area.Frostpeak, Area.Marsh }
                     : scenario == "world2" ? new[] { Area.Catacombs, Area.Forge, Area.Castle }
                     : scenario == "world1" ? new[] { Area.Courtyard, Area.Forest, Area.Marsh, Area.Frostpeak }
                     : new[] { Area.Courtyard, Area.Forest, Area.Marsh, Area.Frostpeak, Area.Catacombs, Area.Forge, Area.Castle }).ToList();
            for (int ai = 0; ai < tour.Count; ai++)
            {
                var area = tour[ai];
                if (g.area != area)
                {
                    int fl = area switch { Area.Castle => Castle.FloorsPerAct - 1, Area.Citadel => 5, Area.Wastes => 6, Area.Undercroft => 7, Area.EmberThrone => 8, _ => Mathf.Clamp(ai, 1, 3) };
                    g.HostGoTo(fl, area);
                    if (ai <= 1) { yield return null; yield return Shot(area.ToString().ToLowerInvariant() + "_loading"); }
                    yield return new WaitForSeconds(2f);
                }
                string tag = area.ToString().ToLowerInvariant();
                Log($"world: {area} floor {g.floor}, {g.castle.rooms.Count} rooms ({string.Join(",", g.castle.rooms.Select(r => r.type))}), {g.castle.hazards.Count} hazards, next [{string.Join(",", g.nextAreas)}]");
                yield return Shot(tag + "_start");
                yield return Overview(g, g.castle.rooms[0], tag + "_overview");

                var fight = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Combat || r.type == RoomType.Elite);
                if (fight != null) { SwapClass(g, (HeroClass)(ai % 4)); yield return Fight(g, fight, tag, 10f); }

                foreach (var r in g.castle.rooms.Where(r => r.type >= RoomType.Ambush).ToList())
                    yield return Encounter(g, r, tag);

                if (area == Area.Forge || area == Area.Marsh) yield return HazardCheck(g, tag);

                var boss = g.castle.rooms.First(r => r.type == RoomType.Boss);
                SwapClass(g, HeroClass.Knight);
                yield return Fight(g, boss, tag + "_boss", 12f);
                yield return new WaitForSeconds(2.5f);
                if (area == Area.EmberThrone || area == Area.Castle && scenario != "act2")
                {
                    yield return new WaitForSeconds(5f); yield return Shot("victory");
                    Log($"world: end state {g.state}, won {g.won}, act 2 done {g.act2Done}");
                    if (area == Area.EmberThrone && (!g.won || !g.act2Done)) { Log("ERROR: the Ember Crown fell but the run did not end in a full win"); errors++; }
                    break;
                }
                if (area == Area.Castle)
                {
                    Log($"world: crown broken {g.crownBroken}, next [{string.Join(",", g.nextAreas)}]");
                    if (!g.crownBroken || g.nextAreas.Length != 2) { Log("ERROR: the king's floor should offer Act II and a way out"); errors++; }
                }
                Log($"world: boss room state {g.roomState[boss.index]}, portals {g.view.points.Count(p => p.room == boss.index)}");
                var portal = g.view.points.FirstOrDefault(p => p.room == boss.index);
                if (portal == null) { Log("ERROR: no portals after the boss"); errors++; continue; }
                g.me.hero.Teleport(portal.t.position + new Vector3(0, 0, -3f));
                g.cam.Follow(g.me.hero);
                yield return new WaitForSeconds(1.2f);
                yield return Shot(tag + "_portals");
                if ((area == Area.Courtyard || area == Area.Castle && scenario == "act2") && tour.Count > 1)
                {
                    // take a portal for real once
                    var want = g.nextAreas[portal.opt];
                    g.SendInteract(boss.index, portal.opt);
                    yield return new WaitForSeconds(2f);
                    Log($"world: portal to {want} -> now in {g.area} floor {g.floor}");
                    if (g.area != want) { Log("ERROR: portal went to the wrong area"); errors++; }
                    // keep touring from where the portal led, then the rest of the list
                    tour.Remove(g.area);
                    tour.Insert(ai + 1, g.area);
                }
            }
        }

        // ------------------------------------------------------------ animation check: frame sequences at 30 fps

        IEnumerator Rec(string name, int frames, Action<int> step, Func<Vector3> sideOf = null, float side = 3.4f)
        {
            var ad = Path.Combine(dir, "anim"); Directory.CreateDirectory(ad);
            var g = Game.I;
            for (int i = 0; i < frames; i++)
            {
                step?.Invoke(i);
                if (sideOf != null)
                {
                    var c = sideOf();
                    g.cam.useShot = true;
                    g.cam.shotOverride = c + new Vector3(side, 1.35f, -side * 0.3f);
                    g.cam.shotRot = Quaternion.LookRotation(c + Vector3.up * 1.05f - g.cam.shotOverride);
                }
                else g.cam.useShot = false;
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(ad, $"{name}_{i:000}.jpg"), tex.EncodeToJPG(72));
                Destroy(tex);
                yield return null;
            }
            g.cam.useShot = false;
            Log($"anim: recorded {name} ({frames} frames)");
        }

        IEnumerator Anim(Game g)
        {
            Log("clips:\n" + ClipInfo.Report("Idle_Loop", "Walk_Fwd_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Walk_L_Loop", "Walk_R_Loop", "Walk_Bwd_Loop", "Walk_Fwd_L_Loop",
                "Zombie_Walk_Fwd_Loop", "Zombie_Run_Fwd_Loop", "Walk_Formal_Loop", "Sprint_Shield_Loop", "Crouch_Fwd_Loop",
                "Sword_Heavy_A", "Sword_Heavy_B", "Sword_Heavy_C", "Sword_GroundPound", "Sword_Light_A", "Sword_Light_B", "Sword_Light_D", "Sword_UpperCut",
                "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C", "Sword_Heavy_D", "Sword_Attack", "Zombie_Scratch", "Zombie_Bite", "Punch_Jab", "OverhandThrow", "Spell_Simple_Shoot", "Bow_Shoot"));
            g.HostGame(false, true);
            yield return new WaitForSeconds(0.5f);
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2f);
            var start = g.castle.rooms[0];
            int fr = Time.captureFramerate;
            Time.captureFramerate = 30;
            Hero H() => g.me.hero;
            void Place(HeroClass c, Vector3 at, float yaw)
            {
                SwapClass(g, c);
                H().Teleport(at); H().yaw = yaw; H().transform.rotation = Quaternion.Euler(0, yaw, 0);
                H().testAim = at + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 4f;   // swing the way it faces
                g.cam.Follow(H());
            }
            var c0 = start.Center;
            // 1. stand → walk → run → sprint → stop (side view)
            Place(HeroClass.Knight, c0 + new Vector3(-6f, 0, 0), 90f);
            yield return Rec("loco_knight", 130, i =>
            {
                var h = H();
                h.autoMove = i < 12 || i >= 92 ? Vector3.zero : Vector3.right * (i < 30 ? 0.45f : 1f);
                h.autoSprint = i >= 55 && i < 92;
            }, () => H().Pos);
            // 2. a sharp turn while running (follow camera: jitter check)
            Place(HeroClass.Rogue, c0 + new Vector3(-4f, 0, -3f), 90f);
            yield return Rec("turn_rogue_followcam", 90, i =>
            {
                var h = H();
                float a = i < 40 ? 0f : i < 60 ? (i - 40) / 20f * 180f : 180f;
                h.autoMove = Quaternion.Euler(0, a, 0) * Vector3.right;
            });
            // 3. camera while circling (follow camera)
            Place(HeroClass.Warden, c0 + new Vector3(0, 0, -3f), 90f);
            yield return Rec("circle_warden_followcam", 90, i => { H().autoMove = Quaternion.Euler(0, i * 4f, 0) * Vector3.right; });
            // 4. knight combo: three swings, then a charged heavy held and let go
            Place(HeroClass.Knight, c0, 0f);
            yield return Rec("combo_knight", 175, i =>
            {
                var h = H(); h.autoMove = Vector3.zero;
                if (i == 5) h.TestSwing(0);
                if (i == 32) h.TestSwing(1);
                if (i == 60) h.TestSwing(2);
                if (i == 100) h.autoCharge = true;
                if (i == 132) h.TestRelease();
            }, () => H().Pos);
            // 5. rogue: quick taps
            Place(HeroClass.Rogue, c0, 0f);
            yield return Rec("combo_rogue", 110, i =>
            {
                var h = H(); h.autoMove = Vector3.zero;
                if (i % 16 == 4 && i < 90) h.TestSwing(i / 16 % 3);
            }, () => H().Pos);
            // 6. warden: swinging while running
            Place(HeroClass.Warden, c0 + new Vector3(-6f, 0, 0), 90f);
            yield return Rec("runattack_warden", 100, i =>
            {
                var h = H(); h.autoMove = i < 85 ? Vector3.right : Vector3.zero; h.testAim = h.Pos + Vector3.right * 4f;
                if (i == 20 || i == 50) h.TestSwing(i == 20 ? 0 : 1);
            }, () => H().Pos);
            // 7. enemies attacking (side view on the hero, who just stands guard)
            var fightRoom = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Combat || r.type == RoomType.Elite);
            if (fightRoom != null)
            {
                SwapClass(g, HeroClass.Knight);
                var door = fightRoom.doors.OrderBy(d => (d.pos - H().Pos).sqrMagnitude).First();
                H().Teleport(door.pos - door.outward * 2.5f);
                g.cam.Follow(H());
                Time.captureFramerate = fr;
                float t = 0;
                while (t < 8f && !g.enemies.Values.Any(e => e && e.Alive && e.state != 0 && (e.transform.position - H().Pos).magnitude < 4f))
                { t += Time.deltaTime; H().autoMove = Hero.Flat(fightRoom.Center - H().Pos).normalized * 0.6f; yield return null; }
                H().autoMove = Vector3.zero;
                Time.captureFramerate = 30;
                yield return Rec("enemies_attack", 160, i => { H().autoMove = Vector3.zero; }, () => H().Pos, 5.5f);
                // 8. locked on, strafing round them
                yield return Rec("strafe_lockon", 90, i =>
                {
                    var tgt = g.enemies.Values.Where(e => e && e.Alive).OrderBy(e => (e.transform.position - H().Pos).sqrMagnitude).FirstOrDefault();
                    g.cam.Locked = tgt;
                    if (tgt) H().autoMove = Vector3.Cross(Vector3.up, Hero.Flat(tgt.transform.position - H().Pos).normalized) * (i < 45 ? 1f : -1f);
                });
            }
            Time.captureFramerate = fr;
            H().autoMove = null;
            yield return MixamoLineup(g, c0);
        }

        /// <summary>Every scanned body side by side: standing, walking, running, striking and falling.</summary>
        // ------------------------------------------------------------ pose audit

        struct Pose { public Vector3 uaL, uaR, faL, faR, spine, neck; }

        static Pose Measure(Animator a, Transform root)
        {
            Vector3 D(HumanBodyBones x, HumanBodyBones y)
            {
                var b1 = a.GetBoneTransform(x); var b2 = a.GetBoneTransform(y);
                return b1 && b2 ? root.InverseTransformDirection(b2.position - b1.position).normalized : Vector3.zero;
            }
            var neck = a.GetBoneTransform(HumanBodyBones.Neck) ? HumanBodyBones.Neck : HumanBodyBones.Head;
            var chest = a.GetBoneTransform(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            return new Pose
            {
                uaL = D(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), uaR = D(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
                faL = D(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand), faR = D(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
                spine = D(HumanBodyBones.Hips, neck), neck = D(chest, HumanBodyBones.Head),
            };
        }

        static Pose[] Sample(GameObject body, AnimationClip clip, int n)
        {
            var a = body.GetComponent<Animator>();
            var graph = UnityEngine.Playables.PlayableGraph.Create("audit");
            graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
            var outp = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "o", a);
            var p = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
            p.SetApplyFootIK(false);
            outp.SetSourcePlayable(p);
            graph.Play();
            var res = new Pose[n];
            for (int i = 0; i < n; i++)
            {
                p.SetTime(clip.length * (i + 0.5f) / n);
                graph.Evaluate(0f);
                res[i] = Measure(a, body.transform);
            }
            graph.Destroy();
            return res;
        }

        static float Ang(Vector3 a, Vector3 b) => a == Vector3.zero || b == Vector3.zero ? 0f : Vector3.Angle(a, b);

        IEnumerator PoseAudit()
        {
            var keys = new System.Collections.Generic.HashSet<string>(Art.UalClipNames());
            foreach (var m in MixamoStyles.Map.Values) foreach (var k in m.Keys) keys.Add(k);
            foreach (var k in Mixamo.Alias.Keys) keys.Add(k);
            var bodies = new System.Collections.Generic.List<Mixamo.Body>();
            foreach (var b in Mixamo.ByMat.Values) if (!bodies.Contains(b)) bodies.Add(b);
            foreach (var arr in Mixamo.Skins.Values) foreach (var b in arr) if (!bodies.Contains(b)) bodies.Add(b);
            var ual = Art.Character(); ual.transform.position = new Vector3(0, -500, 0);
            if (!ual.GetComponent<Animator>()) ual.AddComponent<Animator>();
            ual.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ual.GetComponent<Animator>().Rebind();
            yield return null;
            var refPose = new System.Collections.Generic.Dictionary<string, Pose[]>();
            const int N = 8;
            int bad = 0, moving = 0;
            foreach (var b in bodies)
            {
                if (!Mixamo.Has(b.slug)) continue;
                var go = Mixamo.Spawn(b); go.transform.position = new Vector3(0, -500, 0);
                var an = go.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                an.Rebind();
                yield return null;   // a new Animator is set up on its first frame: before that it can't be posed
                var done = new System.Collections.Generic.HashSet<string>();
                int nUal = 0;
                foreach (var key in keys.OrderBy(k => k))
                {
                    var real = Mixamo.Resolve(b.style, key);
                    if (real == null || !done.Add(real)) continue;
                    var clip = Art.Clip(real);
                    if (!clip) continue;
                    var ps = Sample(go, clip, N);
                    bool isUal = !real.StartsWith("MX_");
                    float armL = ps.Max(q => Ang(q.uaL, Vector3.down)), armR = ps.Max(q => Ang(q.uaR, Vector3.down));
                    float lean = ps.Max(q => Ang(q.spine, Vector3.up)), neck = ps.Max(q => Ang(q.neck, q.spine));
                    string rt = "";
                    if (isUal)
                    {
                        nUal++;
                        if (!refPose.TryGetValue(real, out var rp)) refPose[real] = rp = Sample(ual, clip, N);
                        float d = 0;
                        for (int i = 0; i < N; i++)
                            d = Mathf.Max(d, Ang(ps[i].uaL, rp[i].uaL), Ang(ps[i].uaR, rp[i].uaR), Ang(ps[i].faL, rp[i].faL), Ang(ps[i].faR, rp[i].faR), Ang(ps[i].spine, rp[i].spine), Ang(ps[i].neck, rp[i].neck));
                        rt = $" retarget {d:0}";
                        if (d > 25f) bad++;
                    }
                    Log($"pose {b.slug} {b.style} {key} -> {real} {(isUal ? "UAL" : "MX")} armL {armL:0} armR {armR:0} lean {lean:0} neck {neck:0}{rt}");
                    float moveL = ps.Max(q => Ang(q.uaL, ps[0].uaL)) + ps.Max(q => Ang(q.faR, ps[0].faR)) + ps.Max(q => Ang(q.spine, ps[0].spine));
                    if (moveL > 0.5f) moving++;
                    // standing about out of a fight: arms down, upright, head up
                    bool human = b.style != "Zombie" && b.style != "Creature" && b.style != "Crawler";
                    if (key == "Calm_Idle_Loop" && human && (armL > 55f || armR > 55f || lean > 18f || neck > 35f))
                    { Log($"ERROR: calm idle pose off on {b.slug}: {real} armL {armL:0} armR {armR:0} lean {lean:0} neck {neck:0}"); errors++; }
                }
                Log($"pose {b.slug}: {done.Count} clips, {nUal} UAL clips retargeted");
                Destroy(go);
                yield return null;
            }
            // the UAL clips on their own body, for reference
            foreach (var kv in refPose)
            {
                var ps = kv.Value;
                Log($"pose UAL-ref {kv.Key} armL {ps.Max(q => Ang(q.uaL, Vector3.down)):0} armR {ps.Max(q => Ang(q.uaR, Vector3.down)):0} lean {ps.Max(q => Ang(q.spine, Vector3.up)):0} neck {ps.Max(q => Ang(q.neck, q.spine)):0}");
            }
            Log($"pose audit: {bad} retargeted clips off by more than 25 degrees, {moving} clips moved the body");
            if (moving < 50) { Log("ERROR: pose audit: clips don't move the sampled bodies (audit broken)"); errors++; }
            Destroy(ual);
        }

        /// <summary>
        /// The bot plays every class through combat rooms and bosses on Normal and Hard at floors 1-5, unseen (no
        /// rendering), and logs how hard each fight was: damage the hero would have taken (god mode) and time.
        /// </summary>
        IEnumerator Balance(Game g)
        {
            noShots = true; botDodge = true;
            foreach (var cam in Camera.allCameras) cam.enabled = false;
            Time.timeScale = 2f;
            var table = new StringBuilder();
            foreach (var diff in new[] { Diff.Normal, Diff.Hard })
            {
                Difficulty.level = diff; Difficulty.torment = 0;
                g.HostGame(false, true);
                yield return new WaitForSeconds(0.5f);
                g.godMode = true;
                g.StartRun();
                yield return new WaitForSeconds(2f);
                foreach (var cam in Camera.allCameras) cam.enabled = false;
                var floors = new[] { (0, Area.Courtyard), (1, Area.Forest), (2, Area.Catacombs), (3, Area.Forge), (Castle.FloorsPerAct - 1, Area.Castle) };
                foreach (var (fl, area) in floors)
                {
                    if (g.floor != fl || g.area != area) { g.HostGoTo(fl, area); yield return new WaitForSeconds(2f); }
                    foreach (var cam in Camera.allCameras) cam.enabled = false;
                    var combat = g.castle.rooms.Where(r => r.type == RoomType.Combat || r.type == RoomType.Elite).ToList();
                    for (int ci = 0; ci < 4; ci++)
                    {
                        var cls = (HeroClass)ci;
                        if (combat.Count == 0) break;
                        var room = combat[ci % combat.Count];
                        if (g.roomState[room.index] == 2) continue;
                        SwapClass(g, cls);
                        float hp = g.me.hero.maxHp;
                        float t0 = Time.time;
                        yield return Fight(g, room, $"bal_{diff}_{fl}_{cls}", 60f);
                        table.AppendLine($"balance-row {diff} floor {fl} {area} {cls} room {room.type}: damage {g.godDamage / Mathf.Max(1, hp) * 100:0}% hp in {Time.time - t0:0}s, cleared {g.roomState[room.index] == 2}; " + string.Join(", ", g.godBy.OrderByDescending(k => k.Value).Take(3).Select(k => $"{k.Key} {k.Value / hp * 100:0}%")));
                    }
                    var boss = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Boss);
                    if (boss != null)
                    {
                        SwapClass(g, (HeroClass)(fl % 4));
                        float hp = g.me.hero.maxHp;
                        yield return Fight(g, boss, $"bal_{diff}_{fl}_boss", 150f);
                        table.AppendLine($"balance-row {diff} floor {fl} {area} {(HeroClass)(fl % 4)} BOSS: damage {g.godDamage / Mathf.Max(1, hp) * 100:0}% hp, cleared {g.roomState[boss.index] == 2}; " + string.Join(", ", g.godBy.OrderByDescending(k => k.Value).Take(3).Select(k => $"{k.Key} {k.Value / hp * 100:0}%")));
                    }
                }
                g.Leave();
                yield return new WaitForSeconds(1.5f);
            }
            Time.timeScale = 1f;
            Log("balance table:\n" + table);
            Difficulty.level = Diff.Normal;
        }

        IEnumerator FightCloseups(Game g)
        {
            var h = g.me.hero;
            var c0 = g.castle.rooms[0].Center;
            g.cam.useShot = true;
            foreach (var d in EnemyDef.All)
            {
                if (d == null) continue;
                foreach (var old in FindObjectsOfType<Enemy>()) if (old) Destroy(old.gameObject);
                h.Teleport(c0 + new Vector3(-3f, 0, 0)); h.yaw = 90f; h.transform.rotation = Quaternion.Euler(0, 90f, 0);
                var e = g.sim.SpawnEnemy(d.id, c0 + new Vector3(3.5f, 0, 0), -1);
                if (!e) { Log("ERROR: could not spawn " + d.id); errors++; continue; }
                string n = d.id.ToString();
                int shots = d.boss ? 30 : 14;
                for (int i = 0; i < shots && e; i++)
                {
                    // bosses: knocked under half health early, to see the enrage and the second-phase move
                    if (d.boss && i == 2) g.sim.HitEnemy(e, e.maxHp * 0.55f, null, false, 0, false);
                    if (d.boss && i == 8 && e) e.phaseCd = 0f;
                    if (i == shots - 4) g.sim.HitEnemy(e, e.maxHp * 0.1f, null, false, 0, false);   // a hit reaction
                    // knocked off the feet and back up (shots 4-9)
                    if (!d.boss && i == 4 && e.rig) { e.stunT = 2.2f; e.state = 4; e.rig.Knockdown(1.1f); }   // as the sim's knockdown
                    if (!d.boss && i == 5 && e.rig) Log($"knockdown {n}: {e.rig.CurrentAction ?? "nothing"}");
                    if (!d.boss && i == 9 && e.rig) Log($"knockdown {n} up: {e.rig.CurrentAction ?? "back in its own motion"}");
                    if (i == shots - 2) g.sim.HitEnemy(e, e.maxHp * 5f, null, false, 0, false);    // and the death
                    // side-on to the line between hero and enemy (nobody in the way), pulled back by the enemy's height,
                    // alternating sides and a three-quarter view from the enemy's front
                    var ep = e.transform.position;
                    float eh = e.rig ? Mathf.Max(1f, e.rig.height) : 1.8f;
                    var line = Hero.Flat(ep - h.Pos); line = line.sqrMagnitude > 0.01f ? line.normalized : Vector3.right;
                    var side = Vector3.Cross(Vector3.up, line) * (i % 2 == 0 ? 1f : -1f);
                    var dirc = (side + line * (i % 4 < 2 ? 0.35f : -0.15f)).normalized;
                    float dist = 2.0f + eh * 1.25f;
                    g.cam.shotOverride = ep + dirc * dist + Vector3.up * eh * 0.6f;
                    g.cam.shotRot = Quaternion.LookRotation(ep + Vector3.up * eh * 0.5f - g.cam.shotOverride);
                    yield return new WaitForSeconds(i >= shots - 2 ? 0.6f : 0.45f);
                    yield return Shot($"fight_{n}_{i:00}");
                }
                Log($"fight: filmed {n} (body {(e && e.rig && e.rig.mx != null ? e.rig.mx.slug : "-")})");
            }
            g.cam.useShot = false;
        }

        void GripCheck(CharacterRig r, string where)
        {
            float a = r ? r.GripAngle() : -1f;
            if (a < 0) return;
            Log($"grip {where}: shaft to forearm {a:0} deg");
            if (a < 30f || a > 150f) { Log($"ERROR: weapon not held in the fist ({where}): shaft {a:0} deg from the forearm"); errors++; }
        }

        IEnumerator CampCloseups(Game g)
        {
            if (!g.InCamp) { Log("ERROR: not in the camp"); errors++; yield break; }
            g.cam.useShot = true;
            // the banner heroes (the player's own class steps aside, so switch to each class in turn)
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                var other = cls == HeroClass.Knight ? HeroClass.Rogue : HeroClass.Knight;
                g.SetClass(other);
                yield return new WaitForSeconds(0.5f);
                var holder = GameObject.Find("BannerHero " + cls);
                if (!holder) { Log("ERROR: no banner hero " + cls); errors++; continue; }
                var t = holder.transform;
                for (int i = 0; i < 24; i++)
                {
                    float a = i < 12 ? 0f : (i < 18 ? 70f : -70f);
                    var dir = Quaternion.Euler(0, a, 0) * t.forward;
                    g.cam.shotOverride = t.position + dir * 2.6f + Vector3.up * 1.3f;
                    g.cam.shotRot = Quaternion.LookRotation(t.position + Vector3.up * 1.0f - g.cam.shotOverride);
                    yield return new WaitForSeconds(0.5f);
                    if (i % 2 == 0) yield return Shot($"pose_banner_{cls}_{i:00}");
                }
            }
            // each class as the player, standing in the camp out of a fight
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(0.6f);
                var h = g.me.hero;
                h.Teleport(g.camp.center + new Vector3(2f, 0, 3f)); h.yaw = 180f;
                for (int i = 0; i < 20; i++)
                {
                    float a = i < 10 ? 0f : 90f;
                    var dir = Quaternion.Euler(0, a, 0) * h.transform.forward;
                    g.cam.shotOverride = h.Pos + dir * 2.6f + Vector3.up * 1.3f;
                    g.cam.shotRot = Quaternion.LookRotation(h.Pos + Vector3.up * 1.0f - g.cam.shotOverride);
                    yield return new WaitForSeconds(0.7f);
                    if (i % 2 == 0) yield return Shot($"pose_player_{cls}_{i:00}");
                    GripCheck(h.rig, $"camp {cls}");
                }
            }
            g.cam.useShot = false;
        }

        IEnumerator MixamoLineup(Game g, Vector3 c0)
        {
            // every body the game dresses in a scan, then the heroes' other armours (Custom.body picks them)
            var entries = Mixamo.ByMat.Keys.Select(m => (m, new Custom())).ToList();
            foreach (var kv in Mixamo.Skins)
                for (int i = 1; i < kv.Value.Length; i++) entries.Add((kv.Key, new Custom { body = Mixamo.SkinBody(kv.Key, i), set = true }));
            var mats = entries.Select(e => e.Item1).ToArray();
            var rigs = new System.Collections.Generic.List<CharacterRig>();
            int perRow = 15;
            for (int k = 0; k < mats.Length; k++)
            {
                var holder = new GameObject("MX " + mats[k]);
                int row = k / perRow, col = k % perRow;
                holder.transform.position = c0 + new Vector3((col - (perRow - 1) / 2f + (row % 2) * 0.5f) * 1.0f, 0, 2.5f + row * 2.2f);
                holder.transform.rotation = Quaternion.Euler(0, 180, 0);
                // the weapons this body carries in the game
                string wr = null, wl = null;
                var cd = ClassDef.All.FirstOrDefault(c => c.mat == mats[k]);
                var ed = EnemyDef.All.FirstOrDefault(d => d != null && d.mat == mats[k]);
                if (cd != null) { wr = cd.weaponR; wl = cd.weaponL; } else if (ed != null) { wr = ed.weaponR; wl = ed.weaponL; }
                var rig = CharacterRig.Create(holder.transform, mats[k], 1f, wr, wl, entries[k].Item2);
                rigs.Add(rig);
                Log($"mixamo {mats[k]}: body {(rig.mx != null ? rig.mx.slug : "NONE")} style {rig.style} humanoid {(rig.animator && rig.animator.isHuman)} " +
                    $"hands {(rig.handR != null)}/{(rig.handL != null)} head {(rig.head != null)} feet {(rig.Bone("foot_l") != null)} chest {(rig.Bone("spine_03") != null)} " +
                    $"eyes {(rig.Bone("eye_l") != null)} cloth {rig.clothVerts} weapons {wr ?? "-"}/{wl ?? "-"}");
                if (rig.mx == null || !rig.animator || !rig.animator.isHuman) { Log("ERROR: scanned body missing or not humanoid: " + mats[k]); errors++; }
                if (entries[k].Item2.set && rig.mx != null && rig.mx == Mixamo.ByMat[mats[k]]) { Log("ERROR: hero armour not worn: " + mats[k] + " body " + entries[k].Item2.body); errors++; }
            }
            foreach (var st in MixamoStyles.Map.Keys)
                foreach (var kv in MixamoStyles.Map[st])
                    if (kv.Value.Length > 0 && !Art.HasClip(kv.Value)) { Log($"ERROR: style {st} clip {kv.Value} missing"); errors++; }
            Log("mixamo clips:\n" + ClipInfo.Report(MixamoStyles.Map.Values.SelectMany(m => m.Values).Where(v => v.Length > 0).Distinct().OrderBy(v => v).ToArray()));
            g.cam.useShot = true;
            var mid = c0 + new Vector3(0, 0, 4.7f);
            void Cam(Vector3 off) { g.cam.shotOverride = mid + off; g.cam.shotRot = Quaternion.LookRotation(mid + Vector3.up * 1.0f - g.cam.shotOverride); }
            Cam(new Vector3(0, 2.2f, -10.5f));
            yield return new WaitForSeconds(1.5f);
            yield return Shot("mx_lineup_front");
            // standing still a moment: a body whose arms are still level with its shoulders isn't being animated
            for (int pi = 0; pi < rigs.Count; pi++)
            {
                var r = rigs[pi];
                var sh = r.Bone("upperarm_l"); var hd = r.Bone("hand_l");
                if (!sh || !hd || r.style == "Creature") continue;   // the creature idles hold their arms out
                float drop = (sh.position.y - hd.position.y) / Mathf.Max(0.3f, r.transform.lossyScale.y);
                Log($"pose {mats[pi]} {(r.mx != null ? r.mx.slug : "-")}: hand {drop:0.00} m below the shoulder");
                if (drop < 0.12f) { Log($"ERROR: {(r.mx != null ? r.mx.slug : mats[pi])} stands in its bind pose (not animated)"); errors++; }
            }
            // each body on its own, on a stage in front of the rows
            var stage = c0 + new Vector3(0, 0, 0.2f);
            for (int pi = 0; pi < rigs.Count; pi++)
            {
                var ht = rigs[pi].transform.parent;
                var home = ht.position;
                ht.position = stage;
                foreach (var cl in ht.GetComponentsInChildren<Cloth>()) cl.ClearTransformMotion();
                g.cam.shotOverride = stage - Vector3.forward * 2.4f + Vector3.up * 1.25f;
                g.cam.shotRot = Quaternion.LookRotation(stage + Vector3.up * 0.95f - g.cam.shotOverride);
                yield return null; yield return null;
                yield return Shot($"mx_body_{pi:00}_{(rigs[pi].mx != null ? rigs[pi].mx.slug : "none")}");
                // heroes' faces up close (skin shading)
                if (Mixamo.Skins.ContainsKey(mats[pi]) && rigs[pi].head)
                {
                    var hp = rigs[pi].head.position;
                    g.cam.shotOverride = hp - Vector3.forward * 0.75f + Vector3.right * 0.25f + Vector3.up * 0.05f;
                    g.cam.shotRot = Quaternion.LookRotation(hp - g.cam.shotOverride);
                    yield return null;
                    yield return Shot($"mx_face_{rigs[pi].mx.slug}");
                }
                // the weapon hand up close, before any gear glows on it
                if (rigs[pi].handR && rigs[pi].HasWeapon)
                {
                    var hp = rigs[pi].handR.position;
                    var rt2 = rigs[pi].transform;
                    g.cam.shotOverride = hp + rt2.forward * 1.05f + rt2.right * 0.35f + Vector3.up * 0.15f;
                    g.cam.shotRot = Quaternion.LookRotation(hp - g.cam.shotOverride);
                    yield return null;
                    yield return Shot($"mx_hand_{(rigs[pi].mx != null ? rigs[pi].mx.slug : "none")}");
                }
                ht.position = home;
            }
            // cloth: each body with cloth runs on the stage (seen from the side)
            for (int pi = 0; pi < rigs.Count; pi++)
            {
                var r = rigs[pi];
                if (r.clothVerts == 0) continue;
                var ht = r.transform.parent;
                var home = ht.position;
                ht.position = stage;
                foreach (var cl in ht.GetComponentsInChildren<Cloth>()) cl.ClearTransformMotion();
                for (float t = 0; t < 0.9f; t += Time.deltaTime)
                {
                    r.moving = true;
                    r.Locomote(CharacterRig.LocoSet.Human, r.transform.forward * 4.2f, "Idle_Loop");
                    g.cam.shotOverride = stage + Vector3.right * 2.6f + Vector3.up * 1.0f;
                    g.cam.shotRot = Quaternion.LookRotation(stage + Vector3.up * 0.8f - g.cam.shotOverride);
                    yield return null;
                }
                yield return Shot($"mx_cloth_{r.mx.slug}");
                r.moving = false; r.Loop("Idle_Loop");
                ht.position = home;
                foreach (var cl in ht.GetComponentsInChildren<Cloth>()) cl.ClearTransformMotion();
            }
            // the heroes' other armours side by side on the stage
            var armours = Enumerable.Range(0, rigs.Count).Where(i => entries[i].Item2.set).ToList();
            var homes = armours.Select(i => rigs[i].transform.parent.position).ToList();
            for (int a = 0; a < armours.Count; a++)
            {
                var ht = rigs[armours[a]].transform.parent;
                ht.position = stage + new Vector3((a - (armours.Count - 1) / 2f) * 1.15f, 0, 0);
                foreach (var cl in ht.GetComponentsInChildren<Cloth>()) cl.ClearTransformMotion();
            }
            g.cam.shotOverride = stage - Vector3.forward * 5.2f + Vector3.up * 1.4f;
            g.cam.shotRot = Quaternion.LookRotation(stage + Vector3.up * 0.95f - g.cam.shotOverride);
            yield return null; yield return null;
            yield return Shot("mx_skins");
            for (int a = 0; a < armours.Count; a++) rigs[armours[a]].transform.parent.position = homes[a];
            Cam(new Vector3(-6f, 1.4f, -4.5f));
            yield return new WaitForSeconds(0.3f);
            yield return Shot("mx_lineup_angle");
            // walking, then running, on the spot (the clips play in place)
            foreach (var (speed, tag) in new[] { (1.4f, "walk"), (4.2f, "run"), (1.3f, "strafe"), (3.2f, "diagonal") })
            {
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    foreach (var r in rigs)
                    {
                        r.moving = true;
                        var v = tag == "strafe" ? r.transform.right * speed : tag == "diagonal" ? (r.transform.forward + r.transform.right).normalized * speed : r.transform.forward * speed;
                        r.Locomote(CharacterRig.LocoSet.Human, v, "Idle_Loop");
                    }
                    yield return null;
                }
                Cam(tag == "strafe" || tag == "diagonal" ? new Vector3(0, 2.2f, -10.5f) : new Vector3(-9f, 1.6f, 0.2f));
                yield return null;
                yield return Shot("mx_" + tag);
            }
            foreach (var r in rigs) { r.moving = false; r.Loop("Idle_Loop"); }
            yield return new WaitForSeconds(0.5f);
            // a start from a stand and a 180 out of a run, where the style has them
            Cam(new Vector3(-9f, 1.6f, 0.2f));
            foreach (var r in rigs) if (r.Resolve("Run_Start") != null) r.Play("Run_Start", 1.5f, 0.08f, true);
            yield return new WaitForSeconds(0.2f);
            yield return Shot("mx_runstart");
            yield return new WaitForSeconds(0.5f);
            foreach (var r in rigs) if (r.Resolve("Pivot_180") != null) r.Play("Pivot_180", 1.7f, 0.06f, true);
            yield return new WaitForSeconds(0.2f);
            yield return Shot("mx_pivot");
            yield return new WaitForSeconds(0.6f);
            // idle fidgets, then the boss moves (roar, slam, signature), each where the style has one
            foreach (var (key, tag, at) in new[] { ("Idle_Fidget_A", "fidget", 1.6f), ("Boss_Roar", "boss_roar", 0.9f), ("Boss_Slam", "boss_slam", 0.7f), ("Boss_Move", "boss_move", 0.7f), ("Land_Run", "land", 0.25f), ("Step_Up", "step_up", 0.3f), ("Step_Down", "step_down", 0.4f), ("Walk_Stop", "walk_stop", 0.6f) })
            {
                Cam(new Vector3(0, 2.2f, -10.5f));
                int n = 0;
                foreach (var r in rigs) if (r.Resolve(key) != null) { r.Play(key, 1f, 0.1f, true); n++; }
                Log($"{key}: {n} bodies have it");
                yield return new WaitForSeconds(at);
                yield return Shot("mx_" + tag);
                foreach (var r in rigs) { r.Clear(); r.Loop("Idle_Loop"); }
                yield return new WaitForSeconds(0.4f);
            }
            // a strike each, in its own style
            Cam(new Vector3(0, 2.2f, -10.5f));
            foreach (var r in rigs)
            {
                string atk = r.style switch { "Shield" => "Sword_Heavy_A", "Magic" => "Spell_Simple_Shoot", "Axe" => "Sword_Regular_A", "Bow" => "Bow_Shoot", "Zombie" => "Zombie_Scratch", "Creature" => "Sword_Attack", _ => "Sword_Light_A" };
                r.PlayStrike(atk, 0.45f);
            }
            yield return new WaitForSeconds(0.42f);
            yield return Shot("mx_strike");
            yield return new WaitForSeconds(1.2f);
            // swinging while running: legs keep running, hips stay with the run
            Cam(new Vector3(-9f, 1.6f, 0.2f));
            bool shotRun = false;
            for (float t = 0; t < 1.0f; t += Time.deltaTime)
            {
                foreach (var r in rigs) { r.moving = true; r.Locomote(CharacterRig.LocoSet.Human, r.transform.forward * 4f, "Idle_Loop"); }
                if (t < Time.deltaTime * 1.5f)
                    foreach (var r in rigs)
                    {
                        string atk = r.style switch { "Shield" => "Sword_Heavy_A", "Magic" => "Spell_Simple_Shoot", "Axe" => "Sword_Regular_A", "Bow" => "Bow_Shoot", "Zombie" => "Zombie_Scratch", "Creature" => "Sword_Attack", _ => "Sword_Light_A" };
                        r.PlayStrike(atk, 0.4f);
                    }
                if (!shotRun && t >= 0.38f) { shotRun = true; yield return Shot("mx_runstrike"); }
                yield return null;
            }
            foreach (var r in rigs) { r.moving = false; r.Loop("Idle_Loop"); }
            yield return new WaitForSeconds(0.6f);
            // hits from the left (they reel to the right), then big ones from behind
            Cam(new Vector3(0, 2.2f, -10.5f));
            foreach (var r in rigs) r.Struck(r.transform.position - r.transform.right * 3f, false);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("mx_hit_left");
            yield return new WaitForSeconds(1.0f);
            foreach (var r in rigs) r.Struck(r.transform.position - r.transform.forward * 3f, true);
            yield return new WaitForSeconds(0.35f);
            yield return Shot("mx_hit_back");
            yield return new WaitForSeconds(1.2f);
            // gear on the scanned heroes: gilded, blackened, warded, bone, spiked
            var finishes = new[] { AMod.Gilded, AMod.Shadow, AMod.Warded, AMod.Bone, AMod.Spiked };
            int fi = 0;
            foreach (var r in rigs)
                if (ClassDef.All.Any(c => c.mat == r.transform.parent.name.Substring(3)))
                    r.ApplyGear(Gear.Weapon(WMod.Flame, Rarity.Epic), Gear.Armour(finishes[fi++ % finishes.Length], Rarity.Legendary), HeroClass.Knight);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("mx_gear");
            // weapon grips up close: each armed body's hands
            for (int gi = 0; gi < rigs.Count; gi++)
            {
                var r = rigs[gi];
                if (!r.handR || entries[gi].Item2.set) continue;
                var hand = r.handR.position;
                g.cam.shotOverride = hand + r.transform.forward * 0.9f + r.transform.right * 0.5f + Vector3.up * 0.25f;
                g.cam.shotRot = Quaternion.LookRotation(hand + Vector3.up * 0.1f - g.cam.shotOverride);
                yield return null;
                yield return Shot("mx_grip_" + r.transform.parent.name.Substring(3));
            }
            // dying away from the blow: front row hit from the front, back row from behind
            Cam(new Vector3(-8f, 3.2f, -6.5f));
            for (int k = 0; k < rigs.Count; k++)
            {
                var r = rigs[k];
                r.dead = true;
                r.Fall(r.transform.position + (k < perRow ? r.transform.forward : k % 2 == 0 ? -r.transform.forward : r.transform.right) * 3f);
            }
            yield return new WaitForSeconds(2.8f);
            yield return Shot("mx_death");
            g.cam.useShot = false;
            foreach (var r in rigs) if (r) Destroy(r.transform.parent.gameObject);
        }

        IEnumerator Overview(Game g, Room r, string name)
        {
            g.cam.useShot = true;
            g.cam.shotOverride = r.Center + new Vector3(-14f, 15f, -16f);
            g.cam.shotRot = Quaternion.LookRotation(r.Center + new Vector3(0, 0, 4f) - g.cam.shotOverride);
            yield return new WaitForSeconds(0.5f);
            yield return Shot(name);
            g.cam.shotOverride = r.Center + new Vector3(0, 2.2f, -r.rect.height * 0.45f);
            g.cam.shotRot = Quaternion.LookRotation(r.Center + new Vector3(0, 3f, r.rect.height) - g.cam.shotOverride);
            yield return new WaitForSeconds(0.3f);
            yield return Shot(name + "_eye");
            g.cam.useShot = false;
        }

        IEnumerator Encounter(Game g, Room r, string tag)
        {
            var hero = g.me.hero;
            string t = tag + "_" + r.type.ToString().ToLowerInvariant();
            Log($"encounter {r.type} in room {r.index}");
            switch (r.type)
            {
                case RoomType.Secret:
                    {
                        var wall = g.view.points.FirstOrDefault(p => p.room == r.index && p.opt == 0);
                        if (wall == null) { Log("ERROR: secret room without a wall"); errors++; yield break; }
                        hero.Teleport(wall.t.position);
                        g.cam.Follow(hero);
                        yield return new WaitForSeconds(1f);
                        yield return Shot(t + "_wall");
                        var pt = g.FindInteract(hero.Pos, out var prompt);
                        Log($"secret prompt: {prompt}");
                        g.SendInteract(r.index, 0);
                        yield return new WaitForSeconds(1.2f);
                        hero.Teleport(r.Center + new Vector3(0, 0, -2.5f));
                        yield return new WaitForSeconds(0.8f);
                        g.SendInteract(r.index, 1);
                        yield return new WaitForSeconds(1f);
                        yield return Shot(t + "_opened");
                        Log($"secret state {g.roomState[r.index]}");
                        break;
                    }
                case RoomType.Merchant:
                    {
                        hero.Teleport(r.Center + new Vector3(0, 0, -3.2f));
                        hero.yaw = 0;
                        g.cam.Follow(hero);
                        yield return new WaitForSeconds(1.2f);
                        yield return Shot(t);
                        int before = g.me.relics.Count; int souls = Camp.souls;
                        var ware = g.view.points.First(p => p.room == r.index && p.opt == 1);
                        hero.Teleport(ware.t.position + new Vector3(0, 0, -1.2f));
                        yield return new WaitForSeconds(0.3f);
                        var pt = g.FindInteract(hero.Pos, out var prompt);
                        Log($"merchant prompt: {prompt}");
                        if (Camp.Spend(Sim.MerchantCost[1])) g.SendInteract(r.index, 1);
                        yield return new WaitForSeconds(1f);
                        yield return Shot(t + "_bought");
                        Log($"merchant: relics {before} -> {g.me.relics.Count}, souls {souls} -> {Camp.souls}");
                        if (g.me.relics.Count <= before) { Log("ERROR: merchant relic not granted"); errors++; }
                        break;
                    }
                case RoomType.Altar:
                    {
                        hero.Teleport(r.Center + new Vector3(0, 0, -3f));
                        g.cam.Follow(hero);
                        yield return new WaitForSeconds(1f);
                        yield return Shot(t);
                        int before = g.me.relics.Count;
                        g.SendInteract(r.index, 0);
                        yield return new WaitForSeconds(1f);
                        Log($"altar: relics {before} -> {g.me.relics.Count}, state {g.roomState[r.index]}");
                        break;
                    }
                case RoomType.Arena:
                case RoomType.Ambush:
                    {
                        yield return Fight(g, r, t, 9f);
                        Log($"{r.type}: state {g.roomState[r.index]}");
                        break;
                    }
            }
        }

        IEnumerator HazardCheck(Game g, string tag)
        {
            if (g.castle.hazards.Count == 0) { Log($"{tag}: no hazards placed"); yield break; }
            var hz = g.castle.hazards[0];
            var hero = g.me.hero;
            hero.Teleport(hz.pos + new Vector3(0, 0, -hz.radius - 2.5f));
            g.cam.Follow(hero);
            yield return new WaitForSeconds(1f);
            yield return Shot(tag + "_hazard");
            g.godMode = false;
            float hp0 = hero.hp;
            hero.Teleport(hz.pos);
            yield return new WaitForSeconds(2.2f);
            Log($"{tag}: {hz.kind} hazard, hp {hp0:0} -> {hero.hp:0}, slow {hero.slowT:0.0} poison {hero.poisonT:0.0} burn {hero.burnT:0.0}");
            yield return Shot(tag + "_in_hazard");
            hero.Teleport(hz.pos + new Vector3(0, 0, -hz.radius - 2.5f));
            g.godMode = true;
            hero.hp = hero.maxHp; hero.slowT = hero.poisonT = hero.burnT = 0;
            yield return new WaitForSeconds(0.5f);
        }

        void Finish()
        {
            Log($"messages received: " + string.Join(", ", Enumerable.Range(0, 64).Where(i => Game.msgCount[i] > 0).Select(i => $"{(Msg)i}={Game.msgCount[i]}")));
            foreach (var u in CharacterRig.UalOnScan) { Log("ERROR: scanned body played a UAL clip: " + u); errors++; }
            foreach (var kv in CharacterRig.SlideStats.OrderByDescending(k => k.Value.x / Mathf.Max(1, k.Value.y)))
            {
                float mean = kv.Value.x / Mathf.Max(1, kv.Value.y);
                CharacterRig.SlideSpeed.TryGetValue(kv.Key, out var sp);
                float n = Mathf.Max(1, sp.z);
                Log($"slide {kv.Key}: planted foot moves {mean:0.00} m/s (worst {kv.Value.z:0.00}, {kv.Value.y:0} samples) at body speed {sp.x / n:0.00} m/s, stride correction x{sp.y / n:0.00}, drift along travel {(CharacterRig.SlideSign.TryGetValue(kv.Key, out var sg) ? sg / n : 0):+0.00;-0.00}");
                // skating is the planted foot drifting along the way of travel (the ankle itself rolls heel to toe)
                float drift = CharacterRig.SlideSign.TryGetValue(kv.Key, out var sg2) ? sg2 / n : 0f;
                // a warning only: the probe reads the pre-IK feet and still mistakes some swinging feet of a run for planted ones; the step rate comes from each clip's own root travel
                if (kv.Value.y >= 30 && Mathf.Abs(drift) > 0.3f) Log($"warning: feet may skate: {kv.Key} planted foot drifts {drift:+0.00;-0.00} of body speed (probe)");

            }
            foreach (var kv in CharacterRig.RootStats.OrderBy(k => k.Key))
                Log($"root {kv.Key}: hips carried up to {kv.Value.x:0.00} m (kind {kv.Value.y:0})");
            Log($"two-handed: free hand on the shaft in {CharacterRig.TwoHandHeld} of {CharacterRig.TwoHandFrames} frames near it");
            Log($"done, {errors} errors");
            File.WriteAllText(Path.Combine(dir, "autotest.log"), log.ToString());
            Application.Quit();
        }

        /// <summary>Camp, settings and pause screens, plus relics and combos shown in the HUD.</summary>
        /// <summary>Find which camp step leaves the courtyard's fire-lit objects blown out (bit mask of steps).</summary>
        IEnumerator GlowHunt(Game g, int mask)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(1.5f);
            string[] names = { "Danger", "Rogue", "Quartermaster", "Trainer", "Wardrobe", "Trophies", "Scribe" };
            for (int b = 0; b < names.Length; b++)
            {
                if ((mask & (1 << b)) == 0) continue;
                var st = g.camp.stations.First(s => s.name == names[b]);
                g.me.hero.Teleport(st.pos); g.cam.Follow(g.me.hero);
                yield return new WaitForSeconds(0.5f);
                st.use();
                yield return new WaitForSeconds(0.8f);
                if (names[b] == "Wardrobe") { g.me.look.Put(3, 2); g.RefreshMenuHero(); yield return new WaitForSeconds(0.4f); }
                yield return Shot("step_" + names[b]);
                g.hud.CloseCampPanels();
            }
            if ((mask & 128) != 0) { g.hud.partyMenu = true; yield return new WaitForSeconds(0.4f); g.hud.partyMenu = false; }
            if ((mask & 256) != 0) { g.cam.useShot = true; g.cam.shotOverride = g.camp.center + new Vector3(-10, 14, -16); g.cam.shotRot = Quaternion.LookRotation(g.camp.center - g.cam.shotOverride); yield return new WaitForSeconds(0.5f); g.cam.useShot = false; }
            if ((mask & 512) != 0) yield return new WaitForSeconds(60f);   // just time in the camp
            if ((mask & 2) != 0) g.SetClass(HeroClass.Knight);
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2.5f);
            yield return Shot("glow_start_room");
            Log($"glow {mask}: ambient {RenderSettings.ambientIntensity:0.00}, pixel lights {QualitySettings.pixelLightCount}, lights {FindObjectsByType<Light>(FindObjectsSortMode.None).Length}, shadowed {FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.shadows != LightShadows.None)}");
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.shadows != LightShadows.None || l.intensity > 3f) Log($"  light {l.name} {l.type} int {l.intensity:0.0} range {l.range:0} shadows {l.shadows} at {l.transform.position}");
        }

        /// <summary>The walkable camp: every station, its panel, changing class at a banner, looks.</summary>
        /// <summary>
        /// Step-rate calibration: each hero runs straight across the camp at full stick (and sprinting, and at half stick)
        /// while every step rate is scaled by 0.6..1.6. For each scale, after all LateUpdates, how often the slower foot
        /// is standing still (under 12% of body speed) and its median speed: the scale where feet plant best is the truth.
        /// </summary>
        // ------------------------------------------------------------------ prop audit

        static readonly string[] HungOrMounted = { "Chain", "Banner", "Sconce", "Torch", "Light", "Cobweb", "Portal", "Lantern", "Chandelier", "Flag", "Soot",
            "Window", "Ceiling", "Flame", "Ember", "Spark", "Smoke", "Rain", "Snow", "Mist", "Halo", "Glow", "Beam", "Shaft", "Sky", "Weather", "Decal", "Label",
            "Board", "Mirror", "Gate", "gate", "Door", "door", "Wall", "Battlement", "Niche", "Skull", "Rope", "Peg", "Canvas", "Embers", "Puddle", "Water", "Shallow" };

        static bool Mounted(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
                foreach (var w in HungOrMounted) if (x.name.Contains(w)) return true;
            return false;
        }

        /// <summary>
        /// Props that hang in the air or stand inside each other. Every renderer near the floor (bottom under 2.4 m)
        /// that isn't hung or wall-mounted must touch the ground, a collider, or another thing's top; NPC bodies must
        /// not stand inside furniture. Logs a summary per place and the worst cases.
        /// </summary>
        void AuditPlace(string tag, Transform root, System.Collections.Generic.IEnumerable<Transform> npcs)
        {
            // a collider on the visual ground for the duration of the check
            MeshCollider tmp = null;
            var ground = root.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.name == "Ground");
            if (ground) tmp = ground.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            var rends = root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && !(r is SkinnedMeshRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)).ToList();
            var boxes = rends.Select(r => r.bounds).ToList();
            int checkedN = 0, floating = 0, overlaps = 0;
            var worst = new System.Collections.Generic.List<(float gap, string what)>();
            for (int i = 0; i < rends.Count; i++)
            {
                var r = rends[i]; var b = boxes[i];
                if (b.min.y > 2.4f || b.size.magnitude < 0.05f || r.name == "Ground" || Mounted(r.transform)) continue;
                if (r.GetComponentInParent<CharacterRig>()) continue;
                checkedN++;
                // ground straight under (centre and corners), or anything solid touching it
                float best = float.MaxValue;
                foreach (var o in new[] { Vector3.zero, new Vector3(-0.35f, 0, -0.35f), new Vector3(0.35f, 0, -0.35f), new Vector3(-0.35f, 0, 0.35f), new Vector3(0.35f, 0, 0.35f) })
                {
                    var from = new Vector3(b.center.x + o.x * b.size.x, b.max.y + 0.3f, b.center.z + o.z * b.size.z);
                    foreach (var hit in Physics.RaycastAll(from, Vector3.down, b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.transform.IsChildOf(r.transform) || r.transform.IsChildOf(hit.collider.transform)) continue;
                        if (hit.point.y > b.min.y + b.size.y * 0.6f) continue;      // something above its foot: not its support
                        best = Mathf.Min(best, Mathf.Abs(b.min.y - hit.point.y));
                    }
                }
                if (best < 0.07f) continue;
                var grown = new Bounds(b.center, b.size + Vector3.one * 0.08f);
                bool touches = false;
                for (int j = 0; j < boxes.Count && !touches; j++)
                {
                    if (j == i) continue;
                    var o = boxes[j];
                    if (o.size.magnitude < 0.04f || rends[j] is ParticleSystemRenderer) continue;
                    if (o.max.y <= b.min.y + 0.08f && o.max.y >= b.min.y - 0.12f && grown.Intersects(o)) touches = true;   // resting on it
                    else if (grown.Intersects(o) && o.size.y > 0.5f && Mounted(rends[j].transform) == false && rends[j].name.Contains("Wall")) touches = true;
                }
                if (!touches)
                    foreach (var c in Physics.OverlapBox(grown.center, grown.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(r.transform)) { touches = true; break; }
                if (touches) continue;
                // a part of a model (a latch, a bung) floats only if the whole model does
                var holder = r.transform;
                while (holder.parent && holder.parent != root && !holder.parent.name.StartsWith("Room") && holder.parent.name != "Camp") holder = holder.parent;
                if (holder != r.transform)
                {
                    var hb = r.bounds; foreach (var hr in holder.GetComponentsInChildren<Renderer>()) if (!(hr is ParticleSystemRenderer)) hb.Encapsulate(hr.bounds);
                    if (Physics.Raycast(new Vector3(hb.center.x, hb.max.y + 0.3f, hb.center.z), Vector3.down, out var hh, hb.size.y + 3f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hb.min.y - hh.point.y) < 0.08f) continue;
                    if (hb.min.y < 0.06f && hb.min.y > -0.3f) continue;
                }
                floating++;
                worst.Add((best == float.MaxValue ? 99f : best, TPath(r.transform) + FormattableString.Invariant($" at ({b.center.x:0.0},{b.min.y:0.00},{b.center.z:0.0})")));
            }
            // NPC bodies inside furniture
            foreach (var n in npcs)
            {
                if (!n) continue;
                var body = new Bounds(n.position + Vector3.up * 0.9f, new Vector3(0.5f, 1.7f, 0.5f));
                for (int j = 0; j < rends.Count; j++)
                {
                    var o = boxes[j];
                    if (rends[j].transform.IsChildOf(n) || rends[j] is ParticleSystemRenderer || o.size.y < 0.25f || o.min.y > 1.7f || rends[j].name == "Ground") continue;
                    if (rends[j].GetComponentInParent<CharacterRig>() || Mounted(rends[j].transform) && !rends[j].name.Contains("Canvas")) continue;
                    var inter = new Bounds(); inter.SetMinMax(Vector3.Max(body.min, o.min), Vector3.Min(body.max, o.max));
                    if (inter.size.x > 0.12f && inter.size.z > 0.12f && inter.size.y > 0.2f) { overlaps++; Log($"props {tag}: OVERLAP {n.name} inside {TPath(rends[j].transform)}"); }
                }
            }
            if (tmp) Destroy(tmp);
            Log($"props {tag}: {checkedN} checked near the floor, {floating} floating, {overlaps} NPC overlaps");
            foreach (var w in worst.OrderByDescending(x => x.gap).Take(25)) Log(FormattableString.Invariant($"props {tag}: FLOAT {w.gap:0.00} m  {w.what}"));
            propFloat += floating; propOverlap += overlaps;
        }
        int propFloat, propOverlap;

        static string TPath(Transform t)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var x = t; x != null && parts.Count < 4; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        /// <summary>Instanced outdoor props (trees, logs, roots, rocks): the lowest ground under their footprint.</summary>
        void AuditInstanced(string tag, CastleView v)
        {
            var inst = v ? v.GetComponentInChildren<Instancer>() : null;
            if (!inst) return;
            var ground = v.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.name == "Ground");
            if (!ground) return;
            var mc = ground.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            int n = 0, bad = 0; var worst = new System.Collections.Generic.List<(float, string)>();
            foreach (var (name, pos, size) in inst.placed)
            {
                if (size < 1.2f || name.Contains("grass") || name.Contains("fern") || name.Contains("shrub") || name.Contains("weed") || name.Contains("nettle") || name.Contains("moss_0")) continue;
                bool tree = name.StartsWith("proc_");
                float foot = tree ? 0.4f : name.Contains("trunk") || name.Contains("root") ? size * 0.45f : size * 0.3f;
                float min = float.MaxValue;
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI / 4f, rr = i == 8 ? 0 : foot;
                    var from = new Vector3(pos.x + Mathf.Cos(a) * rr, 200f, pos.z + Mathf.Sin(a) * rr);
                    if (mc.Raycast(new Ray(from, Vector3.down), out var hit, 400f)) min = Mathf.Min(min, hit.point.y);
                }
                if (min == float.MaxValue) continue;
                n++;
                float gap = pos.y - min;
                if (gap > 0.12f) { bad++; worst.Add((gap, $"{name} size {size:0.0} at ({pos.x:0},{pos.z:0})")); }
            }
            Destroy(mc);
            Log($"props {tag}: {n} big outdoor props checked, {bad} above the lowest ground under them");
            foreach (var w in worst.OrderByDescending(x => x.Item1).Take(10)) Log(FormattableString.Invariant($"props {tag}: FLOAT-INST {w.Item1:0.00} m  {w.Item2}"));
            propFloat += bad;
        }

        /// <summary>A shot of a moving hero: the camera rides along at the same offset (a fixed one lost a running hero).</summary>
        IEnumerator FollowShot(Game g, string name, Hero h, Vector3 offset)
        {
            g.cam.useShot = true;
            for (float t = 0; t < 0.4f; t += Time.deltaTime)
            {
                g.cam.shotOverride = h.Pos + offset; g.cam.shotRot = Quaternion.LookRotation(h.Pos + Vector3.up * 1.0f - g.cam.shotOverride);
                yield return null;
            }
            g.cam.shotOverride = h.Pos + offset; g.cam.shotRot = Quaternion.LookRotation(h.Pos + Vector3.up * 1.0f - g.cam.shotOverride);
            yield return Shot(name);
            g.cam.useShot = false;
        }

        IEnumerator CampShot(Game g, string name, Vector3 at, Vector3 look)
        {
            g.cam.useShot = true; g.cam.shotOverride = at; g.cam.shotRot = Quaternion.LookRotation(look - at);
            yield return new WaitForSeconds(0.4f);
            yield return Shot(name);
            g.cam.useShot = false;
        }

        /// <summary>Shaped rooms: walled-in corners and chasms with bridges, in every indoor area; walk a hero over a bridge.</summary>
        IEnumerator ShapesTest(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(2f);
            int chasms = 0, blocked = 0, shots = 0;
            foreach (var area in new[] { Area.Catacombs, Area.Forge, Area.Castle, Area.Undercroft, Area.EmberThrone })
                for (int f = 1; f <= 3 && shots < 12; f++)
                {
                    int floor = area switch { Area.Undercroft => 7, Area.EmberThrone => 8, Area.Castle => Mathf.Min(f, Castle.FloorsPerAct - 1), _ => f };
                    g.HostGoTo(floor, area);
                    yield return new WaitForSeconds(2.5f);
                    foreach (var r in g.castle.rooms)
                    {
                        if (r.chasm.width > 0) chasms++;
                        if (r.blocks.Count > 0) blocked++;
                        // no walkable cell inside masonry or over the pit
                        for (float x = r.rect.xMin + 0.5f; x < r.rect.xMax; x += 1f)
                            for (float z = r.rect.yMin + 0.5f; z < r.rect.yMax; z += 1f)
                                if (r.Solid(new Vector3(x, 0, z)) && g.castle.Walkable(new Vector3(x, 0, z))) { Log($"ERROR: walkable solid cell in room {r.index} at {x},{z}"); errors++; goto nextRoom; }
                        if (r.chasm.width > 0 && !g.castle.Walkable(new Vector3(r.bridge.center.x, 0, r.bridge.center.y))) { Log($"ERROR: bridge not walkable in room {r.index}"); errors++; }
                        if ((r.chasm.width > 0 || r.blocks.Count > 0) && shots < 12)
                        {
                            var rc = r.Center;
                            string tag = $"shapes_{area.ToString().ToLowerInvariant()}_{r.index}_{(r.chasm.width > 0 ? "chasm" : "corners")}";
                            yield return CampShot(g, tag, rc + new Vector3(-r.rect.width * 0.42f, r.height - 1.2f, -r.rect.height * 0.42f), rc);
                            shots++;
                            if (r.chasm.width > 0)
                            {
                                // walk over the bridge
                                var h = g.me.hero;
                                bool alongZ = r.bridge.height > r.bridge.width;
                                var a = alongZ ? new Vector3(r.bridge.center.x, 0, r.bridge.yMin - 2f) : new Vector3(r.bridge.xMin - 2f, 0, r.bridge.center.y);
                                var bEnd = alongZ ? new Vector3(r.bridge.center.x, 0, r.bridge.yMax + 2f) : new Vector3(r.bridge.xMax + 2f, 0, r.bridge.center.y);
                                h.Teleport(a);
                                yield return new WaitForSeconds(0.3f);
                                var dir = Hero.Flat(bEnd - a).normalized;
                                float t0 = Time.time;
                                while (Time.time - t0 < 4f && Hero.Flat(bEnd - h.Pos).magnitude > 0.8f) { h.autoMove = dir; yield return null; }
                                h.autoMove = Vector3.zero;
                                Log($"  bridge walk room {r.index}: ended {Hero.Flat(bEnd - h.Pos).magnitude:0.0} m from the far end, y {h.Pos.y:0.00}");
                                if (Hero.Flat(bEnd - h.Pos).magnitude > 1.5f) { Log("ERROR: could not cross the bridge"); errors++; }
                                // and try to step off the side into the pit
                                var side = alongZ ? Vector3.right : Vector3.forward;
                                h.Teleport(new Vector3(r.bridge.center.x, 0, r.bridge.center.y));
                                yield return new WaitForSeconds(0.2f);
                                t0 = Time.time;
                                while (Time.time - t0 < 1.5f) { h.autoMove = side; yield return null; }
                                h.autoMove = Vector3.zero;
                                Log($"  stepped toward the pit: y {h.Pos.y:0.00}, solid {r.Solid(h.Pos)}");
                                if (h.Pos.y < -0.5f) { Log("ERROR: hero fell into the chasm"); errors++; }
                            }
                        }
                        nextRoom:;
                    }
                }
            Log($"shaped rooms: {chasms} chasms, {blocked} with walled corners");
            if (chasms == 0 || blocked == 0) { Log("ERROR: no shaped rooms"); errors++; }
        }

        /// <summary>Crows, rats and bats: find them, walk up, film them scattering.</summary>
        IEnumerator LifeTest(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(2f);
            g.godMode = true;   // Act II packs would put the hero down mid-test (a downed hero scares nothing)
            string[] names = { "crow", "rat", "bat" };
            foreach (var (area, floor, kinds) in new[] { (Area.Forest, 1, new[] { 0 }), (Area.Courtyard, 1, new[] { 0 }), (Area.Catacombs, 2, new[] { 1, 2 }), (Area.Castle, 2, new[] { 1 }), (Area.Undercroft, 7, new[] { 1, 2 }) })
            {
                g.HostGoTo(floor, area);
                yield return new WaitForSeconds(2.5f);
                Log($"{area}: {Critters.CountOf(0)} crows, {Critters.CountOf(1)} rats, {Critters.CountOf(2)} bats");
                foreach (var k in kinds)
                {
                    if (!Critters.Find(k, out var at)) { Log($"  no {names[k]} found"); continue; }
                    var flat = new Vector3(at.x, 0, at.z);
                    var h = g.me.hero;
                    h.Teleport(flat + new Vector3(-14f, 0, -2f));
                    float up = k == 2 ? 1.6f : 0.4f;
                    var from = flat + new Vector3(-3.2f, 1.4f + up * 0.6f, -2.4f);
                    g.cam.useShot = true; g.cam.shotOverride = from; g.cam.shotRot = Quaternion.LookRotation(at + Vector3.up * 0.1f - from);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot($"life_{area.ToString().ToLowerInvariant()}_{names[k]}_calm");
                    int before = Critters.CountOf(k);
                    h.Teleport(k == 2 ? flat + new Vector3(0.5f, 0, 0) : flat + new Vector3(-2f, 0, 0));   // bats: stand right under them
                    yield return new WaitForSeconds(0.55f);
                    yield return Shot($"life_{area.ToString().ToLowerInvariant()}_{names[k]}_scatter");
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot($"life_{area.ToString().ToLowerInvariant()}_{names[k]}_scatter2");
                    yield return new WaitForSeconds(5f);
                    int after = Critters.CountOf(k);
                    Log($"  {names[k]}s {before} -> {after} after scaring");
                    if (after >= before) { Log($"ERROR: {names[k]}s did not flee"); errors++; }
                    g.cam.useShot = false;
                }
            }
        }

        /// <summary>Powder kegs and falling chandeliers: blow one of each with enemies around and film it.</summary>
        IEnumerator HazardTest(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(2f);
            int kegs = 0, chans = 0;
            for (int f = 1; f <= Castle.FloorsPerAct - 1 && (kegs == 0 || chans == 0); f++)
            {
                g.HostGoTo(f, Area.Castle);
                yield return new WaitForSeconds(2.5f);
                kegs = Breakables.AllOf(Breakables.Kind.Keg).Count; chans = Breakables.AllOf(Breakables.Kind.Chandelier).Count;
                Log($"floor {f}: {kegs} kegs, {chans} chandeliers, {Breakables.Count} props");
            }
            if (kegs == 0) { Log("ERROR: no powder kegs"); errors++; }
            if (chans == 0) { Log("ERROR: no chandeliers"); errors++; }
            var hero = g.me.hero;
            int n = 0;
            foreach (var i in Breakables.AllOf(Breakables.Kind.Keg).Take(2))
            {
                var at = Breakables.PosOf(i); at.y = 0;
                var es = new System.Collections.Generic.List<Enemy>();
                for (int k = 0; k < 3; k++) { var e = g.sim.SpawnEnemy(EnemyType.Hollow, at + Quaternion.Euler(0, k * 120, 0) * Vector3.forward * 1.8f, -1); if (e) es.Add(e); }
                yield return new WaitForSeconds(Enemy.SpawnTime(EnemyType.Hollow) + 0.2f);   // risen (spawning enemies can't be hurt)
                for (int k = 0; k < es.Count; k++) if (es[k]) es[k].transform.position = at + Quaternion.Euler(0, k * 120, 0) * Vector3.forward * 1.8f;
                float hp0 = es.Sum(e => e ? e.hp : 0);
                var from = at + new Vector3(-4.5f, 2.6f, -4.5f);
                g.cam.useShot = true; g.cam.shotOverride = from; g.cam.shotRot = Quaternion.LookRotation(at + Vector3.up * 0.7f - from);
                yield return new WaitForSeconds(0.4f);
                yield return Shot($"hazard_keg{n}_before");
                g.sim.DebugBreak(i, at + Vector3.back);
                yield return new WaitForSeconds(Breakables.FuseTime + 0.08f);
                yield return Shot($"hazard_keg{n}_boom");
                yield return new WaitForSeconds(1.2f);
                yield return Shot($"hazard_keg{n}_after");
                float hp1 = es.Sum(e => e && e.Alive ? e.hp : 0);
                Log($"keg {n}: enemies hp {hp0:0} -> {hp1:0}");
                if (hp1 >= hp0) { Log("ERROR: keg did no damage"); errors++; }
                g.cam.useShot = false;
                foreach (var e in es) if (e && e.Alive) g.sim.HitEnemy(e, 99999, null, false, 0, false);
                n++;
            }
            n = 0;
            foreach (var i in Breakables.AllOf(Breakables.Kind.Chandelier).Take(2))
            {
                var top = Breakables.PosOf(i); var at = top; at.y = 0;
                var e = g.sim.SpawnEnemy(EnemyType.Hollow, at + Vector3.right * 0.6f, -1);
                yield return new WaitForSeconds(Enemy.SpawnTime(EnemyType.Hollow) + 0.2f);
                float hp0 = e ? e.hp : 0;
                var from = at + new Vector3(-6f, 2.4f, -6f);
                g.cam.useShot = true; g.cam.shotOverride = from; g.cam.shotRot = Quaternion.LookRotation(at + Vector3.up * 2.5f - from);
                yield return new WaitForSeconds(0.4f);
                yield return Shot($"hazard_chandelier{n}_before");
                if (e) e.transform.position = at + Vector3.right * 0.6f;   // keep it under the chandelier
                g.sim.DebugBreak(i, at);
                yield return new WaitForSeconds(0.45f);
                yield return Shot($"hazard_chandelier{n}_falling");
                yield return new WaitForSeconds(0.5f);
                yield return Shot($"hazard_chandelier{n}_landed");
                Log($"chandelier {n}: top y {top.y:0.0}, enemy hp {hp0:0} -> {(e && e.Alive ? e.hp : 0):0}");
                if (e && e.Alive && e.hp >= hp0) { Log("ERROR: chandelier did no damage"); errors++; }
                g.cam.useShot = false;
                if (e && e.Alive) g.sim.HitEnemy(e, 99999, null, false, 0, false);
                n++;
            }
            Log($"hero hp after hazards {hero.hp}");
        }

        IEnumerator PropAudit(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(2f);
            if (!g.InCamp) { Log("ERROR: not in the camp"); errors++; yield break; }
            var c = g.camp.center;
            var npcs = g.camp.GetComponentsInChildren<CharacterRig>().Select(r => r.transform.parent ? r.transform.parent : r.transform).ToList();
            AuditPlace("camp", g.camp.transform, npcs);
            if (g.view) { AuditPlace("camp-ground", g.view.transform, npcs); AuditInstanced("camp", g.view); }
            // close-ups of every station
            foreach (var st in g.camp.stations)
            {
                var look = st.labelAt - Vector3.up * 1.3f;
                var away = Hero.Flat(st.pos - look);
                var from = st.pos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back) * 2.2f + Vector3.up * 1.7f;
                if (Hero.Flat(st.pos - look).sqrMagnitude < 0.01f) from = look + new Vector3(0, 1.5f, -3.5f);
                yield return CampShot(g, "props_camp_" + st.name.Replace(' ', '_').ToLowerInvariant(), from, look);
            }
            yield return CampShot(g, "props_camp_banners", c + new Vector3(-6f, 2.2f, -1f), c + new Vector3(-16f, 1.8f, 0f));
            yield return CampShot(g, "props_camp_gate_far", c + new Vector3(0, 2.5f, 3f), c + new Vector3(0, 2.4f, 14f));
            yield return CampShot(g, "props_camp_fire", c + new Vector3(3.5f, 2.2f, 3f), c + new Vector3(0, 0.4f, 7.5f));
            yield return CampShot(g, "props_camp_overview", c + new Vector3(-10, 14, -16), c);
            // every area: the floor's props near the start, the fight rooms, the boss room
            int ai = 1;
            foreach (var area in new[] { Area.Courtyard, Area.Forest, Area.Marsh, Area.Frostpeak, Area.Catacombs, Area.Forge, Area.Castle, Area.Citadel, Area.Wastes, Area.Undercroft, Area.EmberThrone })
            {
                g.HostGoTo(area switch { Area.Castle => Castle.FloorsPerAct - 1, Area.Citadel => 5, Area.Wastes => 6, Area.Undercroft => 7, Area.EmberThrone => 8, _ => Mathf.Clamp(ai++, 1, 3) }, area);
                yield return new WaitForSeconds(2.5f);
                string tag = area.ToString().ToLowerInvariant();
                AuditPlace(tag, g.view.transform, new Transform[0]);
                AuditInstanced(tag, g.view);
                foreach (var r in g.castle.rooms.Where(r => r.type == RoomType.Start || r.type == RoomType.Combat || r.type == RoomType.Boss).Take(3))
                {
                    var rc = r.Center;
                    yield return CampShot(g, $"props_{tag}_{r.type.ToString().ToLowerInvariant()}_{r.index}", rc + new Vector3(-r.rect.width * 0.35f, 3.2f, -r.rect.height * 0.35f), rc + Vector3.up * 0.8f);
                }
                // a close look at the walls: torches, sconces, banners, chains, webs
                var r0 = g.castle.rooms.First(r => r.type == RoomType.Combat || r.type == RoomType.Start);
                yield return CampShot(g, $"props_{tag}_wall", r0.Center + new Vector3(0, 2f, 0), new Vector3(r0.rect.xMax, 2.2f, r0.Center.z + 2f));
                if (area == Area.Catacombs && g.castle.spikes.Count > 0)
                {
                    var sp = g.castle.spikes[0];
                    var at = sp + new Vector3(-2.2f, 1.4f, -2.2f);
                    g.cam.useShot = true; g.cam.shotOverride = at; g.cam.shotRot = Quaternion.LookRotation(sp + Vector3.up * 0.3f - at);
                    yield return new WaitForSeconds(0.3f);
                    Hazards.Show(HazardKind.Spikes, sp);
                    yield return new WaitForSeconds(Hazards.Windup(HazardKind.Spikes) + 0.1f);
                    yield return Shot("props_catacombs_spikes");
                    g.cam.useShot = false;
                }
            }
            Log($"props: {propFloat} floating, {propOverlap} NPC overlaps in all; stood up from their files: {string.Join(", ", Art.Turned)}");
        }

        /// <summary>
        /// Leg alignment: each hero stands, walks and runs straight; per leg, how far the knee bows out of the
        /// hip-ankle line (+ = outward), where the toes point (+ = outward), how far the foot lands from the hip line
        /// sideways (+ = outward, - = crossing over), and the hips' yaw against the travel (+ = turned left). Three
        /// variants: as played, without Unity's foot IK, and the bare clip (no pose changes after the animation),
        /// so a twisted leg can be traced to the clip, the IK or our own code.
        /// </summary>
        IEnumerator LegCheck(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(1.5f);
            int fr0 = Time.captureFramerate;
            var eof = new WaitForEndOfFrame();
            if (g.cam && g.cam.cam) g.cam.cam.enabled = false;
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(1f);
                foreach (var variant in new[] { "game", "noAlign", "raw" })
                    foreach (var (mode, stick) in new[] { ("idle", 0f), ("walk", 0.4f), ("run", 1f) })
                    {
                        var h = g.me.hero; var rig = h.rig;
                        CharacterRig.TestNoAlign = variant == "noAlign"; CharacterRig.TestRaw = variant == "raw";
                        h.Teleport(g.camp.center + new Vector3(-9f, 0, -6f)); h.yaw = 50f; h.transform.rotation = Quaternion.Euler(0, 50f, 0);
                        var dir = Quaternion.Euler(0, 50f, 0) * Vector3.forward;
                        Time.captureFramerate = 60;
                        var acc = new float[2, 4]; var cnt = new int[2]; float hipYaw = 0, bodyYaw = 0; int hn = 0;
                        var thigh = new[] { rig.Bone("thigh_l"), rig.Bone("thigh_r") }; var calf = new[] { rig.Bone("calf_l"), rig.Bone("calf_r") };
                        var foot = new[] { rig.Bone("foot_l"), rig.Bone("foot_r") }; var toe = new[] { rig.Bone("ball_l") ?? foot[0], rig.Bone("ball_r") ?? foot[1] };
                        string lead = "";
                        for (int i = 0; i < 130; i++)
                        {
                            h.autoMove = dir * stick;
                            yield return eof;
                            if (i < 50 || thigh[0] == null || calf[0] == null || foot[0] == null) { yield return null; continue; }
                            var fwd = Hero.Flat(dir).normalized; var right = Vector3.Cross(Vector3.up, fwd);
                            var hr = thigh[1].position - thigh[0].position; hr.y = 0;
                            if (hr.sqrMagnitude > 1e-5f) { hipYaw += Vector3.SignedAngle(fwd, Vector3.Cross(hr, Vector3.up), Vector3.up); hn++; }
                            bodyYaw += Vector3.SignedAngle(fwd, Hero.Flat(rig.transform.forward), Vector3.up);
                            float groundY = h.Pos.y;
                            for (int s = 0; s < 2; s++)
                            {
                                float side = s == 0 ? -1f : 1f;   // outward along right for the right leg, along -right for the left
                                var a = thigh[s].position; var k = calf[s].position; var f = foot[s].position; var t = toe[s].position;
                                float leg = Vector3.Distance(a, k) + Vector3.Distance(k, f);
                                if (leg < 1e-3f) continue;
                                var mid = Vector3.Lerp(a, f, Vector3.Distance(a, k) / leg);
                                acc[s, 0] += Vector3.Dot(k - mid, right) * side / leg * 100f;                       // knee bow, % of leg
                                if (f.y - groundY < 0.2f * leg * 0.5f + 0.05f)
                                {
                                    var fd = Hero.Flat(t - f);
                                    if (fd.sqrMagnitude > 1e-6f) acc[s, 1] += Vector3.SignedAngle(fwd, fd, Vector3.up) * side;   // toes out (+)
                                    acc[s, 2] += Vector3.Dot(f - a, right) * side / leg * 100f;                   // foot out from hip
                                    cnt[s]++;
                                }
                                acc[s, 3] += 1f;
                            }
                            if (i == 100) lead = rig.Telemetry().Split(',')[0];
                            yield return null;
                        }
                        h.autoMove = Vector3.zero;
                        Time.captureFramerate = fr0; CharacterRig.TestRaw = false; CharacterRig.TestNoAlign = false;
                        string L(int s) => FormattableString.Invariant($"knee {acc[s, 0] / Mathf.Max(1, acc[s, 3]):+0.0;-0.0}% toes {acc[s, 1] / Mathf.Max(1, cnt[s]):+0;-0}deg foot {acc[s, 2] / Mathf.Max(1, cnt[s]):+0.0;-0.0}%");
                        Log(FormattableString.Invariant($"legs {cls} {mode} {variant}: L {L(0)} | R {L(1)} | hips {hipYaw / Mathf.Max(1, hn):+0;-0}deg body {bodyYaw / Mathf.Max(1, hn):+0;-0}deg lead {lead}"));
                        yield return new WaitForSeconds(0.3f);
                    }
            }
            if (g.cam && g.cam.cam) g.cam.cam.enabled = true;
        }

        /// <summary>
        /// The legs test for every enemy and boss: each walks/runs at the hero across the start room; per leg the knee
        /// bow and toe direction against its travel, hips against travel, and how often the slower foot stands still.
        /// </summary>
        /// <summary>
        /// Every wardrobe armour of every class, worn in the camp: front, side and back standing; side running; side
        /// swinging. Logs the grip angle, how far the shield sits from the left forearm, and the body's height.
        /// </summary>
        IEnumerator SkinCheck(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(2f);
            bool af0 = AllowFeats; AllowFeats = true;
            var c = g.camp.center;
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(0.8f);
                string cmat = ClassDef.Get(cls).mat;
                int n = Mixamo.SkinNames.TryGetValue(cmat, out var names) ? names.Length : 1;
                for (int v = 0; v < n; v++)
                {
                    g.me.look.Put(0, Mixamo.SkinBody(cmat, v));
                    g.RefreshMenuHero();
                    g.SyncCampHeroes();
                    yield return new WaitForSeconds(1.2f);
                    var h = g.me.hero;
                    if (!h) continue;
                    var spot = c + new Vector3(0, 0, -4f);
                    h.Teleport(spot); h.yaw = 0f; h.transform.rotation = Quaternion.identity;
                    yield return new WaitForSeconds(1.5f);
                    string tag = $"skin_{cls}_{v}";
                    var rig = h.rig;
                    var shield = rig.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.Contains("kite_shield"));
                    var fore = rig.Bone("lowerarm_l");
                    string sh = shield && fore ? FormattableString.Invariant($"{Vector3.Distance(shield.position, fore.position):0.00} m") : "-";
                    Log(FormattableString.Invariant($"skin {cls} {v} {(names != null ? names[v] : "")}: body {rig.mx?.slug}, height {rig.height:0.00}, grip {rig.GripAngle():0} deg, shield from forearm {sh}"));
                    foreach (var (dir, nm) in new[] { (Vector3.forward, "front"), (Vector3.right, "side"), (Vector3.back, "back") })
                        yield return CampShot(g, $"{tag}_{nm}", spot + dir * 2.6f + Vector3.up * 1.3f, spot + Vector3.up * 1.0f);
                    // running past the camera
                    h.autoMove = Vector3.left;
                    yield return new WaitForSeconds(0.9f);
                    yield return FollowShot(g, $"{tag}_run", h, Vector3.back * 3.2f + Vector3.left * 1.2f + Vector3.up * 1.3f);
                    h.autoMove = Vector3.zero;
                    yield return new WaitForSeconds(0.8f);
                    h.yaw = 0f; h.transform.rotation = Quaternion.identity;
                    h.AutoCast(0);
                    yield return new WaitForSeconds(0.3f);
                    yield return CampShot(g, $"{tag}_swing", h.Pos + Vector3.right * 2.8f + Vector3.up * 1.3f, h.Pos + Vector3.up * 1.0f);
                    yield return new WaitForSeconds(0.8f);
                }
                g.me.look.Put(0, Mixamo.SkinBody(cmat, 0));
                g.RefreshMenuHero();
            }
            AllowFeats = af0;
            if (g.me.hero) g.me.hero.autoMove = null;
        }

        IEnumerator LegCheckEnemies(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(0.5f);
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2f);
            int fr0 = Time.captureFramerate;
            var eof = new WaitForEndOfFrame();
            if (g.cam && g.cam.cam) g.cam.cam.enabled = false;
            var h = g.me.hero;
            var c0 = g.castle.rooms[0].Center;
            foreach (var d in EnemyDef.All)
            {
                if (d == null) continue;
                // the slow movers also walk at other step rates, to show which rate plants their feet
                bool sweep = d.boss || d.id == EnemyType.Soldier || d.id == EnemyType.Thief || d.id == EnemyType.Crawler;
                foreach (var variant in sweep ? new[] { "game", "noAlign", "x0.8", "x1.25" } : new[] { "game", "noAlign" })
                {
                    CharacterRig.TestRateMul = variant[0] == 'x' ? float.Parse(variant.Substring(1), System.Globalization.CultureInfo.InvariantCulture) : 1f;
                    foreach (var old in FindObjectsOfType<Enemy>()) if (old) Destroy(old.gameObject);
                    h.Teleport(c0 + new Vector3(-30f, 0, 0));
                    var e = g.sim.SpawnEnemy(d.id, c0 + new Vector3(6f, 0, 0), -1);
                    if (!e || !e.rig) continue;
                    CharacterRig.TestNoAlign = variant == "noAlign";
                    Time.captureFramerate = 60;
                    var rig = e.rig;
                    var thigh = new[] { rig.Bone("thigh_l"), rig.Bone("thigh_r") }; var calf = new[] { rig.Bone("calf_l"), rig.Bone("calf_r") };
                    var foot = new[] { rig.Bone("foot_l"), rig.Bone("foot_r") }; var toe = new[] { rig.Bone("ball_l") ?? foot[0], rig.Bone("ball_r") ?? foot[1] };
                    if (!thigh[0] || !calf[0] || !foot[0] || !thigh[1]) { CharacterRig.TestNoAlign = false; continue; }
                    var acc = new float[2, 2]; var cnt = new int[2]; float hip = 0; int n = 0, planted = 0, moving = 0, acting = 0; var actClips = new System.Collections.Generic.Dictionary<string, int>();
                    Vector3 prev = e.transform.position, pl = foot[0].position, pr = foot[1].position; float spSum = 0;
                    // walked across the room by the test at its own pace (an enemy outside a room has no AI)
                    var walkDir = Hero.Flat(h.Pos - e.transform.position).normalized;
                    yield return new WaitForSeconds(Enemy.SpawnTime(d.id) + 0.4f);   // out of the ground first (a one-shot)
                    if (!e) continue;
                    // if the AI already chases (it does in some places), let it walk at its own pace: pushing on top doubled the speed
                    bool aiWalks = false; var aiFrom = e.transform.position; Vector3? pushedTo = null;
                    for (int i = 0; i < 200 && e; i++)
                    {
                        // bosses have no AI outside their room: they are always walked by the test
                        if (i == 12 && !d.boss) aiWalks = Hero.Flat(e.transform.position - aiFrom).magnitude > 0.1f;
                        pushedTo = null;
                        // a boss's own AI walks it once woken (pushing on top doubled its pace); forcing the chase every frame
                        // also cut short its casts and roars, so it walked through them
                        if (i > 12 && d.boss && e.state == 6) { e.state = 1; e.stateT = 1f; }
                        if (i > 12 && !aiWalks && !d.boss)
                        {
                            e.state = 1; e.stateT = 1f;
                            e.transform.position += walkDir * d.speed * (1f / 60f);
                            e.transform.rotation = Quaternion.LookRotation(walkDir);
                            pushedTo = e.transform.position;
                        }
                        yield return eof;
                        if (!e) break;
                        var pos = e.transform.position; var v = Hero.Flat(pos - prev) * 60f; prev = pos;
                        var fl = toe[0].position; var frp = toe[1].position;
                        float vl = Hero.Flat(fl - pl).magnitude * 60f, vr = Hero.Flat(frp - pr).magnitude * 60f; pl = fl; pr = frp;
                        if (i < 30 || v.magnitude < 0.4f) { yield return null; continue; }
                        // a boss casting or roaring on the way plays a whole-body action over the legs: not a step to judge
                        var act = rig.TelemetryExtra().Split(',')[1];
                        if (act != "-") { acting++; actClips[act] = actClips.TryGetValue(act, out var ac) ? ac + 1 : 1; yield return null; continue; }
                        moving++; spSum += v.magnitude;
                        if (Mathf.Min(vl, vr) < v.magnitude * 0.15f) planted++;
                        var fwd = v.normalized; var right = Vector3.Cross(Vector3.up, fwd);
                        var hr = thigh[1].position - thigh[0].position; hr.y = 0;
                        if (hr.sqrMagnitude > 1e-5f) { hip += Vector3.SignedAngle(fwd, Vector3.Cross(hr, Vector3.up), Vector3.up); n++; }
                        for (int sd = 0; sd < 2; sd++)
                        {
                            float side = sd == 0 ? -1f : 1f;
                            var a = thigh[sd].position; var k = calf[sd].position; var f = foot[sd].position; var t = toe[sd].position;
                            float leg = Vector3.Distance(a, k) + Vector3.Distance(k, f); if (leg < 1e-3f) continue;
                            var mid = Vector3.Lerp(a, f, Vector3.Distance(a, k) / leg);
                            acc[sd, 0] += Vector3.Dot(k - mid, right) * side / leg * 100f;
                            var fd = Hero.Flat(t - f);
                            if (f.y - pos.y < 0.12f * e.transform.lossyScale.y && fd.sqrMagnitude > 1e-6f) { acc[sd, 1] += Vector3.SignedAngle(fwd, fd, Vector3.up) * side; cnt[sd]++; }
                        }
                        yield return null;
                    }
                    Time.captureFramerate = fr0; CharacterRig.TestNoAlign = false; CharacterRig.TestRateMul = 1f;
                    if (moving < 10) { Log($"legs-enemy {d.id} {variant}: barely moved ({moving} frames, {acting} acting: {string.Join(" ", actClips.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + "×" + kv.Value))})"); continue; }
                    string L(int sd) => FormattableString.Invariant($"knee {acc[sd, 0] / moving:+0.0;-0.0}% toes {acc[sd, 1] / Mathf.Max(1, cnt[sd]):+0;-0}deg");
                    Log(FormattableString.Invariant($"legs-enemy {d.id} {variant}: L {L(0)} | R {L(1)} | hips {hip / Mathf.Max(1, n):+0;-0}deg | planted {100f * planted / moving:0}% at {spSum / Mathf.Max(1, moving):0.0} m/s ({moving} frames, {acting} acting{(actClips.Count > 0 ? ": " + string.Join(" ", actClips.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + "×" + kv.Value)) : "")}) | lead {rig.Telemetry().Split(',')[0]} | {rig.GaitDebug()} | {(aiWalks || d.boss ? "AI pace" : "pushed")} (def {d.speed:0.0})"));
                }
            }
            foreach (var old in FindObjectsOfType<Enemy>()) if (old) Destroy(old.gameObject);
            if (g.cam && g.cam.cam) g.cam.cam.enabled = true;
        }

        IEnumerator StepCal(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(1.5f);
            int fr0 = Time.captureFramerate;
            var eof = new WaitForEndOfFrame();
            if (g.cam && g.cam.cam) g.cam.cam.enabled = false;   // nothing to look at: only the numbers, and the CPU renderer is slow
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(1f);
                foreach (var (mode, stick, spr) in new[] { ("run", 1f, false), ("sprint", 1f, true), ("walk", 0.4f, false) })
                    foreach (var m in new[] { 0.9f, 1.0f, 1.1f })
                    {
                        var h = g.me.hero;
                        h.Teleport(g.camp.center + new Vector3(-9f, 0, -6f)); h.yaw = 50f; h.transform.rotation = Quaternion.Euler(0, 50f, 0);
                        var dir = Quaternion.Euler(0, 50f, 0) * Vector3.forward;
                        CharacterRig.TestRateMul = m;
                        Time.captureFramerate = 60;
                        int planted = 0, n = 0; var mins = new System.Collections.Generic.List<float>();
                        Vector3 pb = h.Pos, pl = Vector3.zero, pr = Vector3.zero; bool init = false;
                        string lead = "";
                        for (int i = 0; i < 150; i++)
                        {
                            h.autoMove = dir * stick; h.autoSprint = spr;
                            yield return eof;
                            // the ball of the foot: in a run the ankle rolls forward over it while the foot is down
                            var fl = (h.rig.Bone("ball_l") ?? h.rig.Bone("foot_l")).position; var frp = (h.rig.Bone("ball_r") ?? h.rig.Bone("foot_r")).position; var b = h.Pos;
                            if (init && i > 50)
                            {
                                float sp = Hero.Flat(b - pb).magnitude * 60f;
                                float vl = Hero.Flat(fl - pl).magnitude * 60f, vr = Hero.Flat(frp - pr).magnitude * 60f;
                                if (sp > 0.5f) { float mn = Mathf.Min(vl, vr) / sp; mins.Add(mn); if (mn < 0.12f) planted++; n++; }
                                if (i == 100) lead = h.rig.Telemetry().Split(',')[0];
                            }
                            pb = b; pl = fl; pr = frp; init = true;
                            yield return null;
                        }
                        h.autoMove = Vector3.zero; h.autoSprint = false;
                        Time.captureFramerate = fr0;
                        mins.Sort();
                        Log(FormattableString.Invariant($"stepcal {cls} {mode} x{m:0.00}: planted {(n > 0 ? 100f * planted / n : 0):0}% median slower-foot {(mins.Count > 0 ? mins[mins.Count / 2] : 0):0.00} of body speed, lead {lead}"));
                        yield return new WaitForSeconds(0.3f);
                    }
            }
            CharacterRig.TestRateMul = 1f;
            if (g.cam && g.cam.cam) g.cam.cam.enabled = true;
        }

        /// <summary>
        /// Walking the camp the way a player does: the hero driven by full-stick input with the game's own
        /// momentum, the normal follow camera behind, 60 fps, on the camp's uneven ground. Runs, sprints, curves,
        /// stops, reversals, walking at half stick. Every frame is filmed (screens/anim/cw_*) and logged with
        /// foot telemetry (screens/cw_<class>.csv) so slides, sinking feet and straight legs show in numbers.
        /// </summary>
        IEnumerator CampWalk(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(1.5f);
            if (!g.InCamp) { Log("ERROR: not in the camp"); errors++; yield break; }
            int fr0 = Time.captureFramerate;
            var ad = Path.Combine(dir, "anim"); Directory.CreateDirectory(ad);
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(1f);
                var h = g.me.hero;
                h.Teleport(g.camp.center + new Vector3(-6f, 0, -4f));
                h.yaw = 45f; h.transform.rotation = Quaternion.Euler(0, 45f, 0);
                g.cam.useShot = false;
                g.cam.Follow(h);
                yield return new WaitForSeconds(0.6f);
                Time.captureFramerate = 60;
                string n = cls.ToString().ToLowerInvariant();
                var csv = new System.Text.StringBuilder("frame,t,phase,x,y,z,speed,lead,leadW,rate,stride,hip,ankle,rootY,lx,ly,lz,lg,lknee,plx,ply,plz,rx,ry,rz,rg,rknee,prx,pry,prz,meshL,meshR\n");
                Vector3 prev = h.Pos;
                const int N = 840;   // 14 s
                for (int i = 0; i < N; i++)
                {
                    float t = i / 60f;
                    // the script: stand, run straight, curve, stop, run back, sprint, stop, walk at half stick, stop
                    Vector3 fwd = Quaternion.Euler(0, 45f, 0) * Vector3.forward;
                    Vector3 mv; string ph; bool spr = false;
                    if (t < 0.4f) { mv = Vector3.zero; ph = "stand"; }
                    else if (t < 2.2f) { mv = fwd; ph = "run"; }
                    else if (t < 3.6f) { mv = Quaternion.Euler(0, (t - 2.2f) * 110f, 0) * fwd; ph = "curve"; }
                    else if (t < 4.3f) { mv = Vector3.zero; ph = "stop"; }
                    else if (t < 5.6f) { mv = -fwd; ph = "reverse"; }
                    else if (t < 7.0f) { mv = -fwd; spr = true; ph = "sprint"; }
                    else if (t < 7.6f) { mv = Vector3.zero; ph = "stop2"; }
                    else if (t < 9.4f) { mv = fwd * 0.45f; ph = "walk"; }
                    else if (t < 10.0f) { mv = Vector3.zero; ph = "stop3"; }
                    else if (t < 12.6f) { mv = fwd; ph = t < 10.6f ? "run3" : "runswing"; if (i == 636 || i == 672) h.TestSwing(0); }
                    else { mv = Vector3.zero; ph = "stop4"; }
                    h.autoMove = mv; h.autoSprint = spr;
                    yield return new WaitForEndOfFrame();
                    var p = h.Pos; float sp = Hero.Flat(p - prev).magnitude * 60f; prev = p;
                    csv.Append(FormattableString.Invariant($"{i},{t:0.000},{ph},{p.x:0.000},{p.y:0.000},{p.z:0.000},{sp:0.000},")).Append(h.rig.Telemetry()).Append(',').Append(i % 6 == 0 ? h.rig.MeshSoles() : "NaN,NaN").Append('\n');
                    if (i % 3 == 0)
                    {
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(ad, $"cw_{n}_{i / 3:000}.jpg"), tex.EncodeToJPG(75));
                        Destroy(tex);
                    }
                    yield return null;
                }
                h.autoMove = null; h.autoSprint = false;
                Time.captureFramerate = fr0;
                File.WriteAllText(Path.Combine(dir, $"cw_{n}.csv"), csv.ToString());
                Log($"campwalk: {cls} filmed and logged");
            }
        }

        IEnumerator CampTour(Game g)
        {
            if (!g.InCamp) { Log("ERROR: not in the camp after hosting"); errors++; yield break; }
            var hero = g.me.hero;
            Log($"camp: {g.camp.stations.Count} stations, hero {(hero ? "present" : "MISSING")}");
            g.cam.useShot = true;
            g.cam.shotOverride = g.camp.center + new Vector3(-10f, 14f, -16f);
            g.cam.shotRot = Quaternion.LookRotation(g.camp.center + Vector3.up - g.cam.shotOverride);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("camp_overview");
            g.cam.useShot = false;
            foreach (var st in g.camp.stations.ToList())
            {
                if (st.name == "The descent") continue;
                hero = g.me.hero;
                var to = Hero.Flat(st.pos - g.camp.center).normalized;
                hero.Teleport(st.pos - to * 0.4f);
                hero.yaw = Quaternion.LookRotation(to).eulerAngles.y;
                g.cam.Follow(hero);
                yield return new WaitForSeconds(0.6f);
                bool cls = (int)st.cls != 255;
                if (!cls || st.cls == HeroClass.Rogue) yield return Shot("camp_at_" + st.name.ToLowerInvariant().Replace(' ', '_').Replace("'", ""));
                if (cls && st.cls != HeroClass.Rogue) continue;
                st.use();
                yield return new WaitForSeconds(cls ? 1.2f : 0.4f);
                if (st.name == "Wardrobe") { g.me.look.Put(3, 2); g.me.look.Put(5, 1); g.RefreshMenuHero(); yield return new WaitForSeconds(0.4f); }
                yield return Shot("camp_use_" + st.name.ToLowerInvariant().Replace(' ', '_').Replace("'", ""));
                if (cls) Log($"camp: banner made me {g.me.cls}, hero {(g.me.hero ? g.me.hero.def.name : "MISSING")}");
                g.hud.CloseCampPanels();
                yield return new WaitForSeconds(0.2f);
            }
            yield return DummyCheck(g);
            g.hud.partyMenu = true;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("camp_party_menu");
            g.hud.partyMenu = false;
            g.SetClass(HeroClass.Knight);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>The training dummy: every class hits it with its attack and skills; it must take the damage, show it and stay up.</summary>
        IEnumerator DummyCheck(Game g)
        {
            var d = TrainingDummy.I;
            if (!d || !g.enemies.ContainsKey(TrainingDummy.Id)) { Log("ERROR: no training dummy in the camp"); errors++; yield break; }
            var e = g.enemies[TrainingDummy.Id];
            foreach (var cls in new[] { HeroClass.Knight, HeroClass.Pyromancer, HeroClass.Rogue, HeroClass.Warden })
            {
                g.SetClass(cls);
                yield return new WaitForSeconds(0.8f);
                var h = g.me.hero;
                TrainingDummy.ResetCount();
                var to = Hero.Flat(g.camp.dummyAt - g.camp.center).normalized;
                float stand = cls == HeroClass.Pyromancer ? 5f : 1.5f;
                var at = g.camp.dummyAt - to * stand;
                h.Teleport(at); h.yaw = Quaternion.LookRotation(Hero.Flat(g.camp.dummyAt - at)).eulerAngles.y;
                h.transform.rotation = Quaternion.Euler(0, h.yaw, 0);
                g.cam.Follow(h);
                h.testAim = g.camp.dummyAt + Vector3.up;
                yield return new WaitForSeconds(0.4f);
                for (int i = 0; i < 6; i++) { h.AutoCast(0); yield return new WaitForSeconds(0.45f); }
                for (int slot = 1; slot <= 4; slot++) { h.cd[slot] = 0; h.AutoCast(slot); yield return new WaitForSeconds(0.9f); }
                h.AutoCast(0);
                yield return new WaitForSeconds(0.35f);
                if (cls == HeroClass.Knight || cls == HeroClass.Pyromancer) yield return Shot("camp_dummy_" + cls.ToString().ToLowerInvariant());
                h.testAim = null;
                Log($"dummy: {cls} hits {d.Hits} total {d.Total} best {d.Best} dps {d.Dps:0}, dummy hp {e.hp}/{e.maxHp} alive {e.Alive}");
                if (d.Hits == 0) { Log($"ERROR: {cls} could not hurt the training dummy"); errors++; }
                if (!e || !e.Alive) { Log("ERROR: the training dummy died"); errors++; yield break; }
            }
            g.SetClass(HeroClass.Knight);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Random events, the smithy, lore, weather change, environment kills, difficulty, save and continue.</summary>
        IEnumerator EventsTour(Game g)
        {
            ForceEvents = true; AllowFeats = true;
            Camp.souls += 800;
            Settings.cls = HeroClass.Warden;
            g.HostGame(false, false);
            yield return new WaitForSeconds(1f);
            // omens: drawn from the run seed, one per three tiers, the same every time
            Difficulty.level = Diff.Hard;
            foreach (int tier in new[] { 0, 2, 5, 9 })
            {
                Difficulty.torment = tier;
                string a = Omens.Summary, b = Omens.Summary;
                int n = Omens.Active.Count;
                Log($"omens: torment {tier} seed {g.seed}: {(a == "" ? "none" : a)} (reward x{Omens.RewardMul:0.0})");
                if (n != Omens.CountFor(tier) || a != b) { Log($"ERROR: torment {tier} drew {n} omens (want {Omens.CountFor(tier)})"); errors++; }
            }
            Difficulty.level = Diff.Hard; Difficulty.torment = 0;
            // the quartermaster: a mastery rank past the full levels, the forge and a packed relic reach the run
            Camp.souls += 5000;
            while (!Camp.Full(Up.Might)) Camp.Buy(Up.Might);
            int mightBefore = Camp.Level(Up.Might); Camp.Buy(Up.Might);
            Shop.BuyForge(); Shop.BuySupplyRelic(R.IronHeart);
            g.SendLoadout();
            if (Camp.Level(Up.Might) != mightBefore + 1) { Log("ERROR: no mastery rank bought"); errors++; }
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(1.5f);
            Log($"shop: might ranks {Camp.Level(Up.Might)} (power {Shop.Power(Up.Might, Camp.Level(Up.Might)):0.00}), forge {Shop.Forge}, weapon {(g.me.gear[0].valid ? g.me.gear[0].rarity.ToString() : "none")}, iron heart {g.me.Has(R.IronHeart)}, supplies left {Shop.SupplyRelic}");
            if (!g.me.gear[0].valid || g.me.gear[0].rarity != Rarity.Rare) { Log("ERROR: the forge gave no rare weapon"); errors++; }
            if (!g.me.Has(R.IronHeart) || Shop.SupplyRelic != -1) { Log("ERROR: the packed relic was not given or not used up"); errors++; }
            g.HostGoTo(1, Area.Forest);
            yield return new WaitForSeconds(2f);
            var hero = g.me.hero;
            g.cam.Follow(hero);
            Log($"events: floor {g.floor} {g.area}, rooms {string.Join(",", g.castle.rooms.Select(r => r.type))}, lore pages {g.view.lorePages.Count}");
            // thief and champion
            float t = 0; Enemy thief = null, champ = null;
            while (t < 20f && (thief == null || champ == null))
            {
                t += Time.deltaTime;
                foreach (var e in g.enemies.Values) { if (e && e.def.id == EnemyType.Thief) thief = e; if (e && e.elite) champ = e; }
                yield return null;
            }
            Log($"events: thief {(thief ? "spawned" : "MISSING")}, champion {(champ ? champ.def.name : "MISSING")} after {t:0.0}s");
            if (thief)
            {
                g.cam.useShot = true; g.cam.shotOverride = thief.transform.position + new Vector3(3f, 2f, -3f); g.cam.shotRot = Quaternion.LookRotation(thief.transform.position + Vector3.up - g.cam.shotOverride);
                yield return new WaitForSeconds(0.8f);
                yield return Shot("event_thief");
                int before = Camp.souls;
                g.sim.HitEnemy(thief, 9999, g.me, false, 0, false);
                yield return new WaitForSeconds(0.5f);
                Log($"events: thief caught, souls {before} -> {Camp.souls}, feat {Feats.Has(Feat.ThiefCatcher)}");
            }
            if (champ)
            {
                g.cam.useShot = true; g.cam.shotOverride = champ.transform.position + new Vector3(4f, 2.5f, -4f); g.cam.shotRot = Quaternion.LookRotation(champ.transform.position + Vector3.up * 1.4f - g.cam.shotOverride);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("event_champion");
                Log($"events: champion hp {champ.maxHp:0} vs base {champ.def.hp:0}");
                int rel = g.me.relics.Count;
                g.sim.HitEnemy(champ, 99999, g.me, false, 0, false);
                yield return new WaitForSeconds(0.5f);
                Log($"events: champion slain, relics {rel} -> {g.me.relics.Count}");
            }
            g.cam.useShot = false;
            // the weather has been changing since the floor began
            yield return new WaitForSeconds(Mathf.Max(0f, 26f - t));
            Log($"events: weather fog {RenderSettings.fogDensity:0.0000}, ambient x{WeatherDirector.amb:0.00}, stormy {WeatherDirector.stormy}");
            hero.Teleport(g.castle.rooms[0].Center); g.cam.Follow(hero);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("weather_change");
            // a mimic in the treasure room
            var tr = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Treasure);
            if (tr != null)
            {
                hero.Teleport(tr.Center + new Vector3(0, 0, -2.6f)); hero.yaw = 0; g.cam.Follow(hero);
                yield return new WaitForSeconds(0.6f);
                g.SendInteract(tr.index, 0);
                yield return new WaitForSeconds(1.6f);
                var mimic = g.enemies.Values.FirstOrDefault(e => e && e.def.id == EnemyType.Mimic);
                yield return Shot("event_mimic");
                Log($"events: mimic {(mimic ? "sprang" : "MISSING")}");
                if (mimic) { int rel = g.me.relics.Count; g.sim.HitEnemy(mimic, 99999, g.me, false, 0, false); yield return new WaitForSeconds(0.5f); Log($"events: mimic slain, relics {rel} -> {g.me.relics.Count}"); }
            }
            // a lore page
            var lp = g.view.lorePages.FirstOrDefault();
            if (lp != null)
            {
                hero.Teleport(lp.t.position + new Vector3(0, 0, -1.2f)); hero.yaw = 0; g.cam.Follow(hero);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("lore_lectern");
                hero.TestInteract();
                yield return new WaitForSeconds(0.5f);
                yield return Shot("lore_read");
                Log($"events: lore pages read {Lore.Count}");
            }
            else Log("events: no lore page on this floor");
            // the blacksmith
            var sm = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Smithy);
            if (sm == null) { g.HostGoTo(2, Area.Marsh); yield return new WaitForSeconds(2f); hero = g.me.hero; sm = g.castle.rooms.FirstOrDefault(r => r.type == RoomType.Smithy); }
            if (sm != null)
            {
                var pt = g.view.points.First(p => p.room == sm.index && p.opt == 0);
                hero.Teleport(pt.t.position); hero.yaw = 0; g.cam.Follow(hero);
                yield return new WaitForSeconds(0.8f);
                yield return Shot("smithy");
                var before = g.me.gear[0];
                hero.TestInteract();
                yield return new WaitForSeconds(0.5f);
                hero.TestInteract();
                yield return new WaitForSeconds(0.5f);
                Log($"events: smithy weapon {(before.valid ? before.rarity.ToString() : "starting")} -> {(g.me.gear[0].valid ? g.me.gear[0].rarity + " " + g.me.gear[0].W : "none")}");
                yield return Shot("smithy_done");
            }
            else Log("events: no smithy on floors 1-2");
            // environment kill: knock an enemy into lava
            g.HostGoTo(2, Area.Forge);
            yield return new WaitForSeconds(2.2f);
            hero = g.me.hero;
            var lava = g.zones.Values.FirstOrDefault(z => z.kind == ZoneKind.Lava);
            if (lava != null)
            {
                var at = lava.pos + new Vector3(lava.radius + 0.9f, 0, 0);
                var e = g.sim.SpawnEnemy(EnemyType.Hollow, at, -1);
                e.stateT = 0; e.state = 1;
                yield return new WaitForSeconds(0.3f);
                e.knockVel = (lava.pos - at).normalized * 9f;
                int env0 = RunStats.envKills;
                yield return new WaitForSeconds(0.8f);
                Log($"events: knocked into lava, alive {e && e.Alive}, environment kills {env0} -> {RunStats.envKills}");
            }
            else Log("events: no lava on this forge floor");
            // difficulty scaling
            var probe = g.sim.SpawnEnemy(EnemyType.Soldier, hero.Pos + new Vector3(0, 0, 6f), -1);
            Log($"events: Hard soldier hp {probe.maxHp:0} (base {probe.def.hp:0} at floor {g.floor}), damage x{probe.damageMul:0.00}");
            g.sim.HitEnemy(probe, 99999, g.me, false, 0, false);
            // feats and the run summary
            Log($"events: feats {Feats.Count}, bestiary {Bestiary.SeenCount}, run kills {RunStats.kills}, time {RunStats.Clock(RunStats.time)}");
            g.hud.journalOpen = true;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("journal_bestiary");
            g.hud.journalOpen = false;
            // save and continue
            int floorWas = g.floor; var areaWas = g.area; int relWas = g.me.relics.Count;
            g.Leave();
            yield return new WaitForSeconds(1f);
            Log($"events: saved run {(RunSave.Exists ? "present" : "MISSING")}");
            yield return Shot("menu_continue");
            g.ContinueRun();
            yield return new WaitForSeconds(2.5f);
            Log($"events: continued at floor {g.floor} {g.area} (was {floorWas} {areaWas}), relics {g.me.relics.Count} (was {relWas}), class {g.me.cls}");
            if (g.floor != floorWas || g.area != areaWas) { Log("ERROR: continue went to the wrong floor"); errors++; }
            yield return Shot("continued");
            RunSave.Clear();
            Difficulty.level = Diff.Normal;
        }

        /// <summary>The bag: found gear goes in when something is worn, wearing a piece swaps it, the end of a run sells it all.</summary>
        IEnumerator InventoryCheck(Game g)
        {
            var me = g.me;
            // the first find is worn straight away, the second goes into the bag
            me.offer[0] = Gear.Weapon(WMod.Flame, Rarity.Rare); g.offerSlot = 0; g.offerT = 10f; g.TakeOffer();
            yield return new WaitForSeconds(0.2f);
            me.offer[0] = Gear.Weapon(WMod.Frost, Rarity.Epic); g.offerSlot = 0; g.offerT = 10f; g.TakeOffer();
            me.bag.Add(Gear.Armour(AMod.Gilded, Rarity.Legendary)); me.bag.Add(Gear.Armour(AMod.Spiked, Rarity.Common));
            me.bag.Add(Gear.Weapon(WMod.Storm, Rarity.Legendary));
            Log($"inventory: worn {me.gear[0].Name(me.cls)}, bag {me.bag.Count}: " + string.Join(", ", me.bag.Select(b => b.Name(me.cls))));
            if (!me.gear[0].valid || me.gear[0].W != WMod.Flame) { Log("ERROR: the first weapon found was not worn"); errors++; }
            if (me.bag.Count != 4 || me.bag[0].W != WMod.Frost) { Log("ERROR: the second weapon found did not go into the bag"); errors++; }
            g.hud.invOpen = true;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("inventory");
            g.EquipFromBag(0);   // the frost weapon in, the flame one back into the bag
            yield return new WaitForSeconds(0.3f);
            yield return Shot("inventory_swapped");
            Log($"inventory: after the swap worn {me.gear[0].Name(me.cls)}, bag[0] {me.bag[0].Name(me.cls)}");
            if (me.gear[0].W != WMod.Frost || me.bag[0].W != WMod.Flame) { Log("ERROR: wearing from the bag did not swap"); errors++; }
            int worth = 0; foreach (var b in me.bag) worth += b.Value; worth += me.gear[0].Value + me.gear[1].Value;
            Log($"inventory: worth {worth} souls before the difficulty bonus");
            g.hud.invOpen = false;
        }

        /// <summary>The heroes with long hair (cloth): standing, running away and turning, from behind and the side.</summary>
        IEnumerator HairCloseups(Game g)
        {
            bool af = AllowFeats; AllowFeats = true; Feats.Award(Feat.Slayer); Feats.Award(Feat.CrownBreaker); AllowFeats = af;
            var c0 = g.castle.rooms[0].Center;
            g.cam.useShot = true;
            foreach (var (cls, mat, skin) in new[] { (HeroClass.Rogue, "C_Rogue", 0), (HeroClass.Rogue, "C_Rogue", 1), (HeroClass.Knight, "C_Knight", 1) })
            {
                var look = Custom.Load(cls); look.Put(0, Mixamo.SkinBody(mat, skin)); look.Save(cls);
                g.me.look = Custom.Load(cls);
                SwapClass(g, cls);
                yield return new WaitForSeconds(1.2f);
                var h = g.me.hero;
                string slug = h && h.rig && h.rig.mx != null ? h.rig.mx.slug : "none";
                Log($"hair: {cls} armour {skin} = {slug}, cloth vertices {(h && h.rig ? h.rig.clothVerts : 0)}");
                h.Teleport(c0); h.yaw = 0; h.transform.rotation = Quaternion.identity;
                for (int i = 0; i < 16; i++)
                {
                    // 0-5 standing, 6-11 running away, 12-15 turning back
                    h.autoMove = i < 6 ? (Vector3?)null : i < 12 ? Vector3.forward : Vector3.back;
                    float eh = h.rig ? h.rig.height : 1.8f;
                    var behind = i % 2 == 0 ? -h.transform.forward : h.transform.right;
                    g.cam.shotOverride = h.Pos + behind * 1.6f + Vector3.up * eh * 0.95f;
                    g.cam.shotRot = Quaternion.LookRotation(h.Pos + Vector3.up * eh * 0.8f - g.cam.shotOverride);
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot($"hair_{slug}_{i:00}");
                }
                h.autoMove = null;
            }
            g.cam.useShot = false;
        }

        /// <summary>The bosses' second-phase leaps, a shot every 0.2 s from the take-off to the landing.</summary>
        IEnumerator LeapCloseups(Game g)
        {
            var h = g.me.hero;
            var c0 = g.castle.rooms[0].Center;
            g.cam.useShot = true;
            foreach (var id in new[] { EnemyType.SiegeCaptain, EnemyType.RimeWarden, EnemyType.AshenKing })
            {
                foreach (var old in FindObjectsOfType<Enemy>()) if (old) Destroy(old.gameObject);
                h.Teleport(c0 + new Vector3(-4f, 0, 0)); h.yaw = 90f; h.transform.rotation = Quaternion.Euler(0, 90f, 0);
                var e = g.sim.SpawnEnemy(id, c0 + new Vector3(6f, 0, 0), -1);
                if (!e) { Log("ERROR: could not spawn " + id); errors++; continue; }
                yield return new WaitForSeconds(2.5f);
                e.hp = e.maxHp * 0.45f;   // under half: it enrages at its next decision (a test blow may be blocked or capped)
                int leapsBefore = CharacterRig.LandedLeaps;
                float t = 0; int shot = 0;
                while (t < 14f && e && e.Alive && shot < 40)
                {
                    e.phaseCd = 0f;
                    var ep = e.transform.position;
                    float eh = e.rig ? Mathf.Max(1f, e.rig.height) : 1.8f;
                    var mid = (ep + h.Pos) * 0.5f;
                    var line = Hero.Flat(ep - h.Pos); line = line.sqrMagnitude > 0.01f ? line.normalized : Vector3.right;
                    var side = Vector3.Cross(Vector3.up, line);
                    g.cam.shotOverride = mid + side * (5f + eh) + Vector3.up * eh * 0.7f;
                    g.cam.shotRot = Quaternion.LookRotation(mid + Vector3.up * eh * 0.5f - g.cam.shotOverride);
                    bool leaping = e.rig && e.rig.CurrentAction != null && (e.rig.CurrentAction.Contains("Leap") || e.rig.CurrentAction.Contains("Jump"));
                    yield return new WaitForSeconds(leaping ? 0.2f : 0.5f);
                    t += leaping ? 0.2f : 0.5f;
                    if (leaping || shot % 4 == 0) { yield return Shot($"leap_{id}_{shot:00}"); }
                    shot++;
                    if (CharacterRig.LandedLeaps > leapsBefore + 1) break;
                }
                Log($"leap {id}: {CharacterRig.LandedLeaps - leapsBefore} landed leaps filmed (phase {(e ? e.phase : -1)}, hp {(e ? e.hp / e.maxHp : 0):0.00})");
                if (CharacterRig.LandedLeaps == leapsBefore) { Log($"ERROR: {id} never leapt in its second phase"); errors++; }
                if (e) g.sim.HitEnemy(e, e.maxHp * 5f, null, false, 0, false);
            }
            g.cam.useShot = false;
        }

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
                // the client chose the third Pyromancer armour: the host must dress its hero in it
                string worn = other.hero && other.hero.rig && other.hero.rig.mx != null ? other.hero.rig.mx.slug : "none";
                Log($"host: remote hero wears {worn}");
                if (worn != Mixamo.Skins["C_Pyro"][2].slug) { Log("ERROR: remote hero's armour not synced (" + worn + ")"); errors++; }
                Log($"host: remote hero's weapon {(other.gear[0].valid ? other.gear[0].Name(other.cls) : "starting")}");
                if (!other.gear[0].valid || other.gear[0].W != WMod.Storm) { Log("ERROR: gear worn from the client's bag not seen by the host"); errors++; }
                if (other.hero) { g.cam.Follow(other.hero); yield return new WaitForSeconds(0.5f); yield return Shot("host_sees_client"); g.cam.Follow(g.me.hero); }
                yield return new WaitForSeconds(8f);
                yield return Shot("host_end");
            }
            else
            {
                Settings.cls = HeroClass.Pyromancer;
                // wear the third Pyromancer armour (earned): the host must see it on this hero
                bool af = AllowFeats; AllowFeats = true; Feats.Award(Feat.CrownBreaker); AllowFeats = af;
                var look = Custom.Load(HeroClass.Pyromancer);
                look.Put(0, Mixamo.SkinBody("C_Pyro", 2)); look.Save(HeroClass.Pyromancer);
                Log($"client: wearing armour {Mixamo.SkinIndex("C_Pyro", Custom.Load(HeroClass.Pyromancer))}");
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
                // wear a piece from the bag: the host must see it (Msg.EquipGear)
                g.me.bag.Add(Gear.Weapon(WMod.Storm, Rarity.Legendary));
                g.EquipFromBag(0);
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

        static bool Kite;

        /// <summary>
        /// Each boss in its own room at fight pace: a pyromancer kites it round the room while the boss's own AI walks,
        /// attacks, roars and casts. Logs how often a foot is planted while it walks, how far it moves inside a
        /// whole-body action (sliding through a roar or cast) and how often it spins faster than a body could turn.
        /// </summary>
        IEnumerator BossGait(Game g)
        {
            g.HostGame(false, true);
            yield return new WaitForSeconds(0.5f);
            g.godMode = true;
            g.StartRun();
            yield return new WaitForSeconds(2f);
            var tour = new[] { (0, Area.Courtyard), (1, Area.Forest), (2, Area.Marsh), (2, Area.Frostpeak), (3, Area.Catacombs), (3, Area.Forge), (4, Area.Castle), (5, Area.Citadel), (6, Area.Wastes), (7, Area.Undercroft), (8, Area.EmberThrone) };
            Kite = true;
            foreach (var (fl, area) in tour)
            {
                g.HostGoTo(fl, area);
                yield return new WaitForSeconds(2.5f);
                SwapClass(g, HeroClass.Pyromancer);
                var room = g.castle.rooms.First(r => r.type == RoomType.Boss);
                var mon = new GaitMonitor();
                var co = StartCoroutine(mon.Run(g));
                yield return Fight(g, room, "bg_" + area.ToString().ToLowerInvariant(), 26f);
                mon.stop = true;
                yield return null;
                Log(mon.Report(area.ToString()));
                if (mon.walk > 60 && mon.slideInAction > 1.5f) { Log($"ERROR: {mon.name} moved {mon.slideInAction:0.0} m while playing whole-body actions ({mon.TopActs()})"); errors++; }
            }
            Kite = false;
        }

        class GaitMonitor
        {
            public bool stop; public string name = "?";
            public int walk, planted, acting, spins; public float slideInAction, hipOff;
            readonly System.Collections.Generic.Dictionary<string, float> actDist = new System.Collections.Generic.Dictionary<string, float>();
            public IEnumerator Run(Game g)
            {
                Vector3 prev = Vector3.zero, pl = Vector3.zero, pr = Vector3.zero; float prevYaw = 0; bool init = false; Enemy boss = null;
                while (!stop)
                {
                    yield return new WaitForEndOfFrame();
                    if (!boss || !boss.Alive) { boss = g.enemies.Values.FirstOrDefault(e => e && e.Alive && e.def.boss); init = false; if (!boss) continue; name = boss.def.name; }
                    var rig = boss.rig; if (!rig) continue;
                    var tl = rig.Bone("ball_l") ?? rig.Bone("foot_l"); var tr = rig.Bone("ball_r") ?? rig.Bone("foot_r");
                    if (!tl || !tr) continue;
                    float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                    var pos = boss.transform.position; float yaw = rig.transform.eulerAngles.y;
                    if (!init) { prev = pos; pl = tl.position; pr = tr.position; prevYaw = yaw; init = true; continue; }
                    var v = Hero.Flat(pos - prev) / dt; prev = pos;
                    float vl = Hero.Flat(tl.position - pl).magnitude / dt, vr = Hero.Flat(tr.position - pr).magnitude / dt; pl = tl.position; pr = tr.position;
                    float yawRate = Mathf.Abs(Mathf.DeltaAngle(prevYaw, yaw)) / dt; prevYaw = yaw;
                    if (yawRate > 400f) spins++;
                    if (boss.state == 0 || v.magnitude > 9f) continue;   // rising, charging, leaping
                    var act = rig.TelemetryExtra().Split(',')[1];
                    if (v.magnitude < 0.4f) continue;
                    if (act != "-") { acting++; slideInAction += v.magnitude * dt; actDist[act] = (actDist.TryGetValue(act, out var a) ? a : 0f) + v.magnitude * dt; continue; }
                    walk++;
                    if (Mathf.Min(vl, vr) < v.magnitude * 0.15f) planted++;
                    hipOff += Mathf.Abs(Vector3.SignedAngle(Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up), v, Vector3.up));
                }
            }
            public string TopActs() => string.Join(" ", actDist.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value:0.0}m"));
            public string Report(string area) => FormattableString.Invariant(
                $"bossgait {area} {name}: walking {walk} frames, planted {(walk > 0 ? 100f * planted / walk : 0):0}%, facing off travel {(walk > 0 ? hipOff / walk : 0):0}deg, moved {slideInAction:0.0} m inside actions ({TopActs()}), {spins} frames turning >400deg/s");
        }

        IEnumerator Fight(Game g, Room room, string tag, float timeout = 45f)
        {
            bool introShot = false;
            var hero = g.me.hero;
            var door = room.doors.OrderBy(d => (d.pos - hero.Pos).sqrMagnitude).First();
            hero.Teleport(door.pos - door.outward * 3f);
            hero.yaw = Quaternion.LookRotation(-door.outward).eulerAngles.y;
            g.cam.Follow(hero);
            Log($"fight {tag} in room {room.index} ({room.type})");
            g.godDamage = 0; g.godBy.Clear();
            int startEnemies = g.enemies.Count;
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
                    // kiting (boss gait test): keep backing off round the room so the boss has to walk after us
                    if (Kite && d < 8f)
                    {
                        var away = Hero.Flat(hero.Pos - target.transform.position).normalized;
                        var side = Vector3.Cross(Vector3.up, away);
                        var to = (away + side * 0.9f).normalized;
                        if (!g.castle.Walkable(hero.Pos + to * 1.5f)) to = (side - away * 0.3f).normalized;
                        hero.autoMove = to;
                    }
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
                if (botDodge && g.sim != null)
                {
                    botDodgeCd -= Time.deltaTime;
                    // out of fire, lava and poison
                    var hp0 = hero.Pos;
                    if (g.sim.InZone(hp0, ZoneKind.Lava) || g.sim.InZone(hp0, ZoneKind.Burn) || g.sim.InZone(hp0, ZoneKind.Poison))
                        hero.autoMove = target ? Hero.Flat(hp0 - target.transform.position).normalized : -hero.transform.forward;
                    // a blow about to land on us: roll out of it
                    foreach (var e in g.enemies.Values)
                    {
                        if (!e || !e.Alive || e.state != 2 || e.stateT > 0.35f || botDodgeCd > 0) continue;
                        float r = Mathf.Max(1.2f, e.attackRadius);
                        if (Hero.Flat(e.attackAim - hp0).magnitude < r + 0.4f)
                        {
                            var away = Hero.Flat(hp0 - e.attackAim);
                            hero.autoMove = away.sqrMagnitude > 0.01f ? away.normalized : -hero.transform.forward;
                            hero.testDodge = true; botDodgeCd = 1.1f;
                            break;
                        }
                    }
                }

                if (t >= nextShot && shots < 3 && target)
                {
                    nextShot = t + 3.5f; shots++;
                    yield return Shot($"{tag}_fight{shots}");
                }
                if (g.offerT > 0 && g.offerSlot >= 0 && shots >= 1) { yield return Shot($"{tag}_gear_offer"); g.TakeOffer(); }
                if (g.cam.Cinematic && !introShot && g.cam.introT < g.cam.introDur * 0.45f) { introShot = true; yield return Shot($"{tag}_intro"); }
                if (g.roomState[room.index] == 2 || g.state == GameState.End) break;
                yield return null;
            }
            hero.autoMove = null;
            Log($"fight {tag} ended after {t:0.0}s, room state {g.roomState[room.index]}, enemies left {g.enemies.Count}");
            Log($"balance {tag}: floor {g.floor} {g.area}, damage the hero would have taken {g.godDamage:0} ({g.godDamage / Mathf.Max(1, hero.maxHp) * 100:0}% of {hero.maxHp:0} hp) in {t:0.0}s, stuck enemies freed {g.sim?.unstuck ?? 0}");
            if (g.godBy.Count > 0) Log($"balance {tag} sources: " + string.Join(", ", g.godBy.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value:0}")));
            yield return Shot($"{tag}_after");
            if (g.offerT > 0 && g.offerSlot >= 0) g.TakeOffer();
            // clear leftovers so the next test starts clean
            foreach (var e in g.enemies.Values.ToList()) if (e && e.Alive && g.sim != null) g.sim.HitEnemy(e, 99999, null, false, 0, false);
            yield return new WaitForSeconds(1.5f);
        }
    }
}
