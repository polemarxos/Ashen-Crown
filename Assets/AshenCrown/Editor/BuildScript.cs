using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AshenCrown.EditorTools
{
    /// <summary>Called by GameCI (buildMethod). Sets player settings, makes materials and the boot scene, builds.</summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/AshenCrown/Scenes/Main.unity";

        static string Arg(string name, string fallback = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return fallback;
        }

        public static void Prepare(string version)
        {
            PlayerSettings.companyName = "polemarxos";
            PlayerSettings.productName = "Ashen Crown";
            // the game's icon (window, taskbar, exe)
            AssetDatabase.ImportAsset("Assets/AshenCrown/Icon/AppIcon.png", ImportAssetOptions.ForceUpdate);
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AshenCrown/Icon/AppIcon.png");
            if (appIcon) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Any);
            else Debug.LogWarning("[Build] app icon missing");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SetApiCompatibilityLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Vulkan });

            for (int q = 0; q < QualitySettings.names.Length; q++)
            {
                QualitySettings.SetQualityLevel(q, false);
                QualitySettings.pixelLightCount = 8;
                QualitySettings.shadowDistance = 40f;
                QualitySettings.vSyncCount = 1;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);

            ArtSetup.Run();
            EnsureScene();
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        public static void BuildCI()
        {
            string path = Arg("-customBuildPath", "build/AshenCrown.exe");
            string targetName = Arg("-buildTarget", Arg("-customBuildTarget", "StandaloneWindows64"));
            string version = Arg("-buildVersion", "0.1.0");
            var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), targetName);
            if (target == BuildTarget.StandaloneLinux64 && path.EndsWith(".exe")) path = path.Substring(0, path.Length - 4) + ".x86_64";

            Prepare(version);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[AshenCrown] build {report.summary.result} {report.summary.totalSize} bytes, {report.summary.totalErrors} errors -> {path}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);

            try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), "steam_appid.txt"), "480"); } catch { }
        }

        [MenuItem("Ashen Crown/Prepare project")]
        public static void PrepareMenu() => Prepare(null);
    }
}
