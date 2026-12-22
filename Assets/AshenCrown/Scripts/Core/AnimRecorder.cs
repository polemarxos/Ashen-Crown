using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Animation debug log for the player to send. F9 starts/stops recording (60 s at most); F10 opens the folder.
    /// Every frame it writes the local hero and up to 6 nearby enemies to
    /// persistentDataPath/AnimLogs/anim_&lt;time&gt;.csv: frame time, position, speed, the clip carrying the legs,
    /// step rate, stride trim, hip drop, how far the body was lowered to the ground, each foot (position, ground
    /// under it, knee angle, where the clip put it before foot IK), the action playing. Warnings, errors and [Rig]
    /// messages during the recording go to a .log file beside it.
    /// </summary>
    public class AnimRecorder : MonoBehaviour
    {
        public static AnimRecorder I;
        const float MaxSeconds = 60f;
        StreamWriter csv, log;
        string path;
        float startT;
        int frame;
        readonly Dictionary<CharacterRig, Vector3> prevPos = new Dictionary<CharacterRig, Vector3>();
        string lastSaved; float savedShowT;

        public static string Folder => Path.Combine(Application.persistentDataPath, "AnimLogs");
        public bool Recording => csv != null;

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
            if (Recording && Time.unscaledTime - startT > MaxSeconds) Stop();
        }

        void StartRec()
        {
            Directory.CreateDirectory(Folder);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            path = Path.Combine(Folder, $"anim_{stamp}.csv");
            csv = new StreamWriter(path, false, new UTF8Encoding(false));
            log = new StreamWriter(Path.Combine(Folder, $"anim_{stamp}.log"), false, new UTF8Encoding(false));
            var g = Game.I;
            log.WriteLine($"Ashen Crown {Application.version}  {SystemInfo.graphicsDeviceName}  {Screen.width}x{Screen.height}  quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}  target fps {Application.targetFrameRate}  vsync {QualitySettings.vSyncCount}");
            log.WriteLine($"state {g?.state}  camp {g?.InCamp}  area {(g != null && g.castle != null ? g.castle.area.ToString() : "-")}  hero {g?.me?.hero?.def.id}");
            csv.WriteLine("time,frame,dt,who,x,y,z,speed,lead,leadW,rate,stride,hip,ankle,rootY,lx,ly,lz,lg,lknee,plx,ply,plz,rx,ry,rz,rg,rknee,prx,pry,prz,moving,action,groundGap");
            Application.logMessageReceived += OnLog;
            startT = Time.unscaledTime; frame = 0; prevPos.Clear();
            Game.I?.hud?.Toast("Animation log: recording (F9 to stop, 60 s at most)");
        }

        void Stop()
        {
            Application.logMessageReceived -= OnLog;
            csv?.Close(); log?.Close(); csv = null; log = null;
            lastSaved = path; savedShowT = 8f;
            Game.I?.hud?.Toast("Animation log saved: " + Path.GetFileName(path) + " (F10 opens the folder)");
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (log == null) return;
            if (type == LogType.Log && !msg.StartsWith("[Rig]")) return;
            log.WriteLine($"{Time.unscaledTime - startT:0.000} {type}: {msg}");
            if (type == LogType.Exception) log.WriteLine(stack);
        }

        void LateUpdate()
        {
            if (!Recording) return;
            var g = Game.I;
            if (g == null) return;
            float t = Time.unscaledTime - startT, dt = Time.deltaTime;
            frame++;
            var hero = g.me?.hero;
            if (hero && hero.rig) Row(t, dt, "hero:" + hero.def.id, hero.rig);
            if (hero)
            {
                int n = 0;
                foreach (var e in g.enemies.Values)
                {
                    if (!e || !e.rig || !e.Alive || n >= 6) continue;
                    if ((e.transform.position - hero.Pos).sqrMagnitude > 15f * 15f) continue;
                    Row(t, dt, $"enemy{e.id}:{e.def.name.Replace(',', ' ')}", e.rig);
                    n++;
                }
            }
        }

        void Row(float t, float dt, string who, CharacterRig rig)
        {
            var p = rig.transform.position;
            float sp = 0f;
            if (prevPos.TryGetValue(rig, out var q) && dt > 0f) sp = new Vector2(p.x - q.x, p.z - q.z).magnitude / dt;
            prevPos[rig] = p;
            csv.Write(FormattableString.Invariant($"{t:0.0000},{frame},{dt:0.0000},{who},{p.x:0.000},{p.y:0.000},{p.z:0.000},{sp:0.000},"));
            csv.Write(rig.Telemetry());
            csv.Write(',');
            csv.WriteLine(rig.TelemetryExtra());
        }

        void OnGUI()
        {
            if (Recording)
            {
                var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * Screen.height / 1080f), fontStyle = FontStyle.Bold, richText = true };
                GUI.Label(new Rect(Screen.width * 0.5f - 160, 8, 400, 30), $"<color=#ff4040>● REC</color> animation log  {Time.unscaledTime - startT:0} / {MaxSeconds:0} s  (F9 stop)", st);
            }
        }

        void OnDestroy() { if (Recording) Stop(); }
        void OnApplicationQuit() { if (Recording) Stop(); }
    }
}
