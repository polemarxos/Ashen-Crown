using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace AshenCrown
{
    /// <summary>
    /// Windows player only: on start, asks GitHub for the latest release, and if it is newer than this build,
    /// downloads AshenCrown-Windows.zip, counts down on the menu, quits and runs a batch file that waits for
    /// the game to close, unzips over the game folder and starts it again. "-noupdate" turns it off.
    /// </summary>
    public class Updater : MonoBehaviour
    {
        const string Api = "https://api.github.com/repos/polemarxos/Ashen-Crown/releases/latest";
        const string AssetName = "AshenCrown-Windows.zip";
        public static string Status;
        public static bool Busy;

        public static void Begin(MonoBehaviour host)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            return;   // HDRP preview build: never replaces itself with the released (built-in pipeline) game
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "-noupdate" || a == "-autotest") return;
            host.gameObject.AddComponent<Updater>();
        }

        [Serializable] class Asset { public string name; public string browser_download_url; }
        [Serializable] class Release { public string tag_name; public Asset[] assets; }

        static int[] Ver(string v)
        {
            v = v.TrimStart('v', 'V');
            var parts = v.Split('.');
            var r = new int[3];
            for (int i = 0; i < 3 && i < parts.Length; i++) int.TryParse(parts[i], out r[i]);
            return r;
        }

        static bool Newer(string remote, string local)
        {
            var a = Ver(remote); var b = Ver(local);
            for (int i = 0; i < 3; i++) if (a[i] != b[i]) return a[i] > b[i];
            return false;
        }

        IEnumerator Start()
        {
            using (var req = UnityWebRequest.Get(Api))
            {
                req.SetRequestHeader("User-Agent", "AshenCrown-Updater");
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { UnityEngine.Debug.Log("[Updater] check failed: " + req.error); yield break; }
                Release rel = null;
                try { rel = JsonUtility.FromJson<Release>(req.downloadHandler.text); } catch { }
                if (rel == null || string.IsNullOrEmpty(rel.tag_name)) yield break;
                if (!Newer(rel.tag_name, Application.version)) { UnityEngine.Debug.Log($"[Updater] up to date ({Application.version})"); yield break; }
                string url = null;
                if (rel.assets != null) foreach (var a in rel.assets) if (a.name == AssetName) url = a.browser_download_url;
                if (url == null) yield break;

                // only update from the menu: never interrupt a run
                while (Game.I && Game.I.state != GameState.Menu) yield return new WaitForSeconds(2f);
                Busy = true;
                Status = $"Downloading update {rel.tag_name}...";
                string zip = Path.Combine(Path.GetTempPath(), "AshenCrown_update.zip");
                using (var dl = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    dl.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                    dl.SetRequestHeader("User-Agent", "AshenCrown-Updater");
                    var op = dl.SendWebRequest();
                    while (!op.isDone) { Status = $"Downloading update {rel.tag_name}... {Mathf.RoundToInt(dl.downloadProgress * 100)}%"; yield return null; }
                    if (dl.result != UnityWebRequest.Result.Success) { Status = "Update failed: " + dl.error; Busy = false; yield break; }
                }
                for (int s = 5; s > 0; s--)
                {
                    if (Game.I && Game.I.state != GameState.Menu) { Status = "Update ready: it installs next time you are in the menu"; Busy = false; yield break; }
                    Status = $"Update {rel.tag_name} downloaded: restarting in {s}...";
                    yield return new WaitForSeconds(1f);
                }
                Install(zip);
            }
        }

        static void Install(string zip)
        {
            try
            {
                string dir = Path.GetDirectoryName(Application.dataPath);
                string exe = Path.Combine(dir, "AshenCrown.exe");
                int pid = Process.GetCurrentProcess().Id;
                string bat = Path.Combine(Path.GetTempPath(), "AshenCrown_update.bat");
                File.WriteAllText(bat,
$@"@echo off
:wait
tasklist /FI ""PID eq {pid}"" | find ""{pid}"" >nul && (timeout /t 1 /nobreak >nul & goto wait)
tar -xf ""{zip}"" -C ""{dir}""
if errorlevel 1 powershell -NoProfile -Command ""Expand-Archive -Force '{zip}' '{dir}'""
del ""{zip}""
start """" ""{exe}""
");
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{bat}\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
                Application.Quit();
            }
            catch (Exception e) { Status = "Update failed: " + e.Message; Busy = false; }
        }
    }
}
