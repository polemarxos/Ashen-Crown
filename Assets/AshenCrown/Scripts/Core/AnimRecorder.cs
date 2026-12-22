using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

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

        // the last seconds of the screen (small JPEG frames) and of the data, for the F11 zip
        const float ClipSeconds = 6f, ClipFps = 20f;
        const int ClipW = 960;
        readonly List<(float t, byte[] jpg)> clip = new List<(float, byte[])>();
        readonly object clipLock = new object();
        readonly Queue<(float t, string line)> recent = new Queue<(float, string)>();
        RenderTexture fullRT, smallRT;
        int clipH;
        float nextFrameT;
        Coroutine capture;
        string saving;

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
            if (Input.GetKeyDown(KeyCode.F11))
            {
                if (Recording) Mark();
                else { StartRec(); Game.I?.hud?.Toast("Debug log started. Press F11 again when it goes wrong."); }
            }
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
            lock (clipLock) clip.Clear();
            recent.Clear();
            nextFrameT = 0f;
            capture = StartCoroutine(Capture());
            g?.hud?.Toast("Debug log recording. F11 = save zip (last 6 s). F9 = stop.");
        }

        public void Stop()
        {
            if (capture != null) { StopCoroutine(capture); capture = null; }
            Application.logMessageReceived -= OnLog;
            log?.WriteLine($"stopped after {Time.unscaledTime - startT:0.0} s, {frame} frames, {marks} marks");
            csv?.Close(); log?.Close(); csv = null; log = null;
            Game.I?.hud?.Toast(marks > 0 ? $"Animation log stopped. {marks} zip(s) saved: F10 opens the folder, upload the anim_..._markN.zip files."
                                         : $"Animation log stopped (no F11 marks). Saved anim_{dirStamp}.csv/.log: F10 opens the folder.");
        }

        public void Mark()
        {
            marks++;
            float t = Time.unscaledTime - startT;
            int m = marks;
            log.WriteLine(FormattableString.Invariant($"{t:0.000} MARK {m} (frame {frame + 1}) - the player saw something wrong here"));
            csv.WriteLine(FormattableString.Invariant($"{t:0.0000},{frame + 1},0,MARK{m}"));
            log.Flush(); csv.Flush();
            markFlash = 1.5f;
            StartCoroutine(SaveZip(m, t));
        }

        /// <summary>One zip per F11: the last 6 s as video, the last 10 s of data, the whole log so far, a full screenshot, a readme.</summary>
        IEnumerator<object> SaveZip(int m, float t)
        {
            byte[] png = null;
            // the video capture also reads the screen at the end of a frame; a clash leaves the screenshot empty, so retry
            for (int tries = 0; tries < 4 && png == null; tries++)
            {
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                if (shot) { png = shot.EncodeToPNG(); Destroy(shot); }
                else yield return null;
            }
            List<(float t, byte[] jpg)> frames;
            lock (clipLock) frames = new List<(float, byte[])>(clip);
            var data = new StringBuilder(Head).Append('\n');
            foreach (var r in recent) data.Append(r.line).Append('\n');
            string logText = "";
            try
            {
                using (var fs = new FileStream(Path.Combine(Folder, $"anim_{dirStamp}.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs)) logText = sr.ReadToEnd();
            }
            catch (Exception e) { logText = "log not readable: " + e.Message; }
            var g = Game.I;
            string readme = string.Format(CultureInfo.InvariantCulture, "{0}", 
                $"Ashen Crown animation debug zip\nmark {m} at {t:0.00} s into the recording ({DateTime.Now:yyyy-MM-dd HH:mm:ss})\nhero {g?.me?.hero?.def.id}, camp {g?.InCamp}, area {g?.area}\n" +
                $"clip_last6s.avi: the {frames.Count} frames before F11 ({ClipFps:0} fps, {ClipW}x{clipH})\ndata_last10s.csv: every frame of the last 10 s (heroes, enemies near, camera)\nlog.txt: PC, settings, bodies, warnings, marks\nscreenshot.png: the screen when F11 was pressed\n");
            int w = ClipW, h = clipH;
            string zipPath = Path.Combine(Folder, $"anim_{dirStamp}_mark{m}.zip");
            saving = Path.GetFileName(zipPath);
            var task = Task.Run(() =>
            {
                float span = frames.Count > 1 ? frames[frames.Count - 1].t - frames[0].t : 1f;
                float fps = frames.Count > 1 && span > 0.1f ? (frames.Count - 1) / span : ClipFps;
                var list = new List<byte[]>(frames.Count);
                foreach (var f in frames) list.Add(f.jpg);
                using (var zs = new FileStream(zipPath, FileMode.Create))
                using (var zip = new ZipArchive(zs, ZipArchiveMode.Create))
                {
                    void Add(string name, byte[] bytes, System.IO.Compression.CompressionLevel lv)
                    {
                        var en = zip.CreateEntry(name, lv);
                        using (var es = en.Open()) es.Write(bytes, 0, bytes.Length);
                    }
                    if (list.Count > 0) Add("clip_last6s.avi", MjpegAvi.Build(list, w, h, fps), System.IO.Compression.CompressionLevel.NoCompression);
                    Add("data_last10s.csv", Encoding.UTF8.GetBytes(data.ToString()), System.IO.Compression.CompressionLevel.Optimal);
                    Add("log.txt", Encoding.UTF8.GetBytes(logText), System.IO.Compression.CompressionLevel.Optimal);
                    if (png != null) Add("screenshot.png", png, System.IO.Compression.CompressionLevel.NoCompression);
                    Add("readme.txt", Encoding.UTF8.GetBytes(readme), System.IO.Compression.CompressionLevel.Optimal);
                }
            });
            while (!task.IsCompleted) yield return null;
            saving = null;
            if (task.IsFaulted) { Debug.LogError("Animation log zip failed: " + task.Exception); g?.hud?.Toast("Could not save the zip: " + task.Exception?.InnerException?.Message); }
            else g?.hud?.Toast($"Saved {Path.GetFileName(zipPath)}. F10 opens the folder.");
        }

        /// <summary>The screen, 20 times a second, scaled to 960 wide, read back without stalling and JPEG-encoded on a worker thread.</summary>
        IEnumerator<object> Capture()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                float now = Time.unscaledTime - startT;
                if (now < nextFrameT) continue;
                nextFrameT = now + 1f / ClipFps;
                int sw = Screen.width, sh = Screen.height;
                if (sw <= 0 || sh <= 0) continue;
                clipH = Mathf.Max(2, Mathf.RoundToInt(ClipW * (float)sh / sw / 2f) * 2);
                if (!fullRT || fullRT.width != sw || fullRT.height != sh) { if (fullRT) fullRT.Release(); fullRT = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32); }
                if (!smallRT || smallRT.height != clipH) { if (smallRT) smallRT.Release(); smallRT = new RenderTexture(ClipW, clipH, 0, RenderTextureFormat.ARGB32); }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(fullRT);
                // the capture comes out upside down where texture rows start at the top (Direct3D, Vulkan, Metal)
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(fullRT, smallRT, new Vector2(1, -1), new Vector2(0, 1));
                else Graphics.Blit(fullRT, smallRT);
                float ft = now; int w = ClipW, h = clipH;
                if (SystemInfo.supportsAsyncGPUReadback)
                    AsyncGPUReadback.Request(smallRT, 0, TextureFormat.RGBA32, req =>
                    {
                        if (req.hasError || csv == null) return;
                        var raw = req.GetData<byte>().ToArray();
                        Encode(raw, w, h, ft);
                    });
                else
                {
                    var prev = RenderTexture.active; RenderTexture.active = smallRT;
                    var tx = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tx.ReadPixels(new Rect(0, 0, w, h), 0, 0); tx.Apply(false);
                    RenderTexture.active = prev;
                    var raw = tx.GetRawTextureData(); Destroy(tx);
                    Encode(raw, w, h, ft);
                }
            }
        }

        void Encode(byte[] raw, int w, int h, float t)
        {
            Task.Run(() =>
            {
                byte[] jpg;
                try { jpg = ImageConversion.EncodeArrayToJPG(raw, GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, 72); }
                catch { return; }
                lock (clipLock)
                {
                    clip.Add((t, jpg));
                    clip.Sort((a, b) => a.t.CompareTo(b.t));
                    while (clip.Count > 0 && clip[0].t < t - ClipSeconds) clip.RemoveAt(0);
                }
            });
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
                Line(t, FormattableString.Invariant($"{t:0.0000},{frame},{dt:0.0000},camera,{c.position.x:0.000},{c.position.y:0.000},{c.position.z:0.000},{d:0.000},yaw {e.y:0.0} pitch {e.x:0.0} fov {g.cam.cam.fieldOfView:0.0}"));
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
            Line(t, FormattableString.Invariant($"{t:0.0000},{frame},{dt:0.0000},{who},{p.x:0.000},{p.y:0.000},{p.z:0.000},{sp:0.000},")
                + rig.Telemetry() + "," + rig.TelemetryExtra() + "," + rig.TelemetryFull() + "," + extra);
        }

        void Line(float t, string line)
        {
            csv.WriteLine(line);
            recent.Enqueue((t, line));
            while (recent.Count > 0 && recent.Peek().t < t - 10f) recent.Dequeue();
        }

        void OnGUI()
        {
            if (!Recording) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * Screen.height / 1080f), fontStyle = FontStyle.Bold, richText = true };
            string m = saving != null ? $"  <color=#ffd040>saving {saving}…</color>" : markFlash > 0 ? $"  <color=#ffd040>MARK {marks}</color>" : "";
            GUI.Label(new Rect(Screen.width * 0.5f - 260, 8, 700, 30), $"<color=#ff4040>● REC</color> animation log  {Time.unscaledTime - startT:0} / {MaxSeconds:0} s   F11 = save zip (last 6 s)   F9 stop{m}", st);
        }

        void OnDestroy() { if (Recording) Stop(); }
        void OnApplicationQuit() { if (Recording) Stop(); }
    }
}
