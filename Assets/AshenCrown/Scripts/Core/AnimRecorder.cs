using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Animation debug log for the player to send.
    ///   F9  start / stop recording (2 minutes at most)
    ///   F11 mark "this looked wrong" (a MARK row, a log line and a screenshot)
    ///   F10 open the folder (persistentDataPath/AnimLogs)
    /// Every frame, for every hero (yours and other players') and up to 8 enemies within 20 m, one CSV row: frame time,
    /// position, speed, the three strongest base clips with weight and cycle, the action playing (clip, weight, cycle,
    /// legs, upper body only), facing and turning, lean, hip drop, how far the body was lowered to the ground,
    /// root-motion offset, head turn, weapon grip angle, both feet (position, ground under them, knee angle, where the
    /// clip put them before foot IK), the step rate and stride trim, and for heroes velocity / sprint / roll / guard /
    /// cast lock / lock-on / stamina, for enemies their AI state. A "camera" row per frame: position, angles, distance
    /// to the hero, field of view. The .log beside it has the PC, settings, every body (scan, style, ankle, scale),
    /// warnings, errors, [Rig] messages and the marks.
    /// </summary>
    public class AnimRecorder : MonoBehaviour
    {
        public static AnimRecorder I;
        const float MaxSeconds = 120f;
        StreamWriter csv, log;
        string path, dirStamp;
        public string LastPath => path;
        float startT;
        int frame, marks;
        readonly Dictionary<CharacterRig, Vector3> prevPos = new Dictionary<CharacterRig, Vector3>();
        readonly HashSet<CharacterRig> described = new HashSet<CharacterRig>();
        float markFlash;

        public static string Folder => Path.Combine(Application.persistentDataPath, "AnimLogs");
        public bool Recording => csv != null;

        const string Head = "time,frame,dt,who,x,y,z,speed," +
            "lead,leadW,rate,stride,hip,ankle,rootY,lx,ly,lz,lg,lknee,plx,ply,plz,rx,ry,rz,rg,rknee,prx,pry,prz," +
            "moving,action,groundGap," +
            "base1,base2,base3,act,actW,actCycle,legs,upperOnly,yaw,modelYaw,yawRate,turning,leanFwd,leanSide,hipOff,lowered,rootMotion,headTurn,grip,moving2,dead,style,body," +
            "local_or_state,velX_or_stun,velZ,sprint,roll,guard,castLock,lockOn,stamina,heroYaw";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("AnimRecorder");
            DontDestroyOnLoad(go);
            I = go.AddComponent<AnimRecorder>();
        }

        void Update()
        {
            if (AutoTest.Running) return;
            if (Input.GetKeyDown(KeyCode.F9)) { if (Recording) Stop(); else StartRec(); }
            if (Input.GetKeyDown(KeyCode.F10)) { Directory.CreateDirectory(Folder); Application.OpenURL("file:///" + Folder.Replace('\\', '/')); }
            if (Input.GetKeyDown(KeyCode.F11) && Recording) Mark();
            if (Recording && Time.unscaledTime - startT > MaxSeconds) Stop();
            if (markFlash > 0) markFlash -= Time.unscaledDeltaTime;
        }

        public void StartRec()
        {
            Directory.CreateDirectory(Folder);
            dirStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            path = Path.Combine(Folder, $"anim_{dirStamp}.csv");
            csv = new StreamWriter(path, false, new UTF8Encoding(false), 1 << 16);
            log = new StreamWriter(Path.Combine(Folder, $"anim_{dirStamp}.log"), false, new UTF8Encoding(false));
            var g = Game.I;
            log.WriteLine($"Ashen Crown {Application.version}  started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            log.WriteLine($"PC: {SystemInfo.operatingSystem} | {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsMemorySize} MB) | RAM {SystemInfo.systemMemorySize} MB");
            #if UNITY_2022_1_OR_NEWER
            log.WriteLine($"Screen {Screen.width}x{Screen.height} @ {Screen.currentResolution.refreshRateRatio.value:0} Hz, fullscreen {Screen.fullScreenMode}");
#else
            log.WriteLine($"Screen {Screen.width}x{Screen.height}, fullscreen {Screen.fullScreenMode}");
#endif
            log.WriteLine($"Settings: preset {Quality.Names[Mathf.Clamp(Quality.preset, 0, 3)]}, fps cap {Quality.FpsCaps[Mathf.Clamp(Quality.fpsCap, 0, 3)]}, vsync {Quality.vsync}, resolution scale {Quality.scale:0.00}, motion blur {PostFx.motionBlur}, targetFrameRate {Application.targetFrameRate}, timeScale {Time.timeScale}");
            log.WriteLine($"Game: state {g?.state}, camp {g?.InCamp}, area {g?.area}, players {g?.players.Count}, hero {g?.me?.hero?.def.id}");
            csv.WriteLine(Head);
            described.Clear(); prevPos.Clear();
            Application.logMessageReceived += OnLog;
            startT = Time.unscaledTime; frame = 0; marks = 0;
            g?.hud?.Toast("Animation log: recording. F11 marks a moment that looks wrong, F9 stops (2 min at most).");
        }

        public void Stop()
        {
            Application.logMessageReceived -= OnLog;
            log?.WriteLine($"stopped after {Time.unscaledTime - startT:0.0} s, {frame} frames, {marks} marks");
            csv?.Close(); log?.Close(); csv = null; log = null;
            Game.I?.hud?.Toast($"Animation log saved ({marks} marks): anim_{dirStamp}. F10 opens the folder.");
        }

        public void Mark()
        {
            marks++;
            float t = Time.unscaledTime - startT;
            log.WriteLine(FormattableString.Invariant($"{t:0.000} MARK {marks} (frame {frame + 1}) - the player saw something wrong here"));
            csv.WriteLine(FormattableString.Invariant($"{t:0.0000},{frame + 1},0,MARK{marks}"));
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"anim_{dirStamp}_mark{marks}.png"));
            markFlash = 1.2f;
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (log == null) return;
            if (type == LogType.Log && !msg.StartsWith("[Rig]")) return;
            log.WriteLine($"{Time.unscaledTime - startT:0.000} {type}: {msg}");
            if (type == LogType.Exception || type == LogType.Error) log.WriteLine(stack);
        }

        void LateUpdate()
        {
            if (!Recording) return;
            var g = Game.I;
            if (g == null) return;
            float t = Time.unscaledTime - startT, dt = Time.deltaTime;
            frame++;
            Hero me = g.me?.hero;
            foreach (var p in g.players)
            {
                var h = p.hero;
                if (!h || !h.rig) continue;
                Row(t, dt, (h == me ? "me:" : $"player{p.pid}:") + h.def.id, h.rig, h.Telemetry());
            }
            var near = me ? me.Pos : (g.cam && g.cam.cam ? g.cam.cam.transform.position : Vector3.zero);
            int n = 0;
            foreach (var e in g.enemies.Values)
            {
                if (!e || !e.rig || n >= 8) continue;
                if ((e.transform.position - near).sqrMagnitude > 20f * 20f) continue;
                Row(t, dt, $"enemy{e.id}:{e.def.name.Replace(',', ' ')}", e.rig,
                    FormattableString.Invariant($"{e.state},{e.stunT:0.00},0,0,0,0,0,0,{e.hp:0},{e.transform.eulerAngles.y:0.0}"));
                n++;
            }
            if (g.cam && g.cam.cam)
            {
                var c = g.cam.cam.transform; var e = c.eulerAngles;
                float d = me ? Vector3.Distance(c.position, me.Pos + Vector3.up * 1.4f) : 0f;
                csv.WriteLine(FormattableString.Invariant($"{t:0.0000},{frame},{dt:0.0000},camera,{c.position.x:0.000},{c.position.y:0.000},{c.position.z:0.000},{d:0.000},yaw {e.y:0.0} pitch {e.x:0.0} fov {g.cam.cam.fieldOfView:0.0}"));
            }
        }

        void Row(float t, float dt, string who, CharacterRig rig, string extra)
        {
            if (described.Add(rig))
                log.WriteLine(FormattableString.Invariant($"body {who}: {rig.Describe()}"));
            var p = rig.transform.position;
            float sp = 0f;
            if (prevPos.TryGetValue(rig, out var q) && dt > 0f) sp = new Vector2(p.x - q.x, p.z - q.z).magnitude / dt;
            prevPos[rig] = p;
            csv.Write(FormattableString.Invariant($"{t:0.0000},{frame},{dt:0.0000},{who},{p.x:0.000},{p.y:0.000},{p.z:0.000},{sp:0.000},"));
            csv.Write(rig.Telemetry()); csv.Write(',');
            csv.Write(rig.TelemetryExtra()); csv.Write(',');
            csv.Write(rig.TelemetryFull()); csv.Write(',');
            csv.WriteLine(extra);
        }

        void OnGUI()
        {
            if (!Recording) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * Screen.height / 1080f), fontStyle = FontStyle.Bold, richText = true };
            string m = markFlash > 0 ? $"  <color=#ffd040>MARK {marks} saved</color>" : "";
            GUI.Label(new Rect(Screen.width * 0.5f - 260, 8, 700, 30), $"<color=#ff4040>● REC</color> animation log  {Time.unscaledTime - startT:0} / {MaxSeconds:0} s   F11 mark   F9 stop{m}", st);
        }

        void OnDestroy() { if (Recording) Stop(); }
        void OnApplicationQuit() { if (Recording) Stop(); }
    }
}
