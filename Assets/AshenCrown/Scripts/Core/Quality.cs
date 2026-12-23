using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Graphics presets (Low, Medium, High, Ultra) plus resolution scale, frame cap and vsync. Saved in PlayerPrefs.
    /// Presets set shadows, anti-aliasing, lights, ambient occlusion, sun shafts and how much grass is planted.
    /// </summary>
    public static class Quality
    {
        public static readonly string[] Names = { "Low", "Med", "High", "Ultra" };
        public static readonly int[] FpsCaps = { 30, 60, 120, 0 };   // 0 = no cap
        public static int preset = 2, fpsCap = 1;
        public static float scale = 1f;       // resolution scale 0.5 .. 1
        public static bool vsync = true;

        public static float ShadowMul => preset switch { 0 => 0.45f, 1 => 0.75f, 3 => 1.4f, _ => 1f };
        public static float GrassMul => preset switch { 0 => 0.25f, 1 => 0.7f, 3 => 1.6f, _ => 1.25f };
        public static bool Shafts => preset >= 2;
        public static bool Volumetrics => preset >= 1;

        public static void Load()
        {
            preset = Mathf.Clamp(PlayerPrefs.GetInt("q_preset", 2), 0, 3);
            fpsCap = Mathf.Clamp(PlayerPrefs.GetInt("q_fps", 1), 0, 3);
            scale = Mathf.Clamp(PlayerPrefs.GetFloat("q_scale", 1f), 0.5f, 1f);
            vsync = PlayerPrefs.GetInt("q_vsync", 1) == 1;
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("q_preset", preset);
            PlayerPrefs.SetInt("q_fps", fpsCap);
            PlayerPrefs.SetFloat("q_scale", scale);
            PlayerPrefs.SetInt("q_vsync", vsync ? 1 : 0);
        }

        static int lastW, lastH; static float lastScale = 1f;

        public static void Apply()
        {
            QualitySettings.shadows = preset == 0 ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = preset switch { 0 => ShadowResolution.Low, 1 => ShadowResolution.Medium, 2 => ShadowResolution.High, _ => ShadowResolution.VeryHigh };
            QualitySettings.shadowCascades = preset switch { 0 => 1, 1 => 2, _ => 4 };
            QualitySettings.pixelLightCount = preset switch { 0 => 2, 1 => 4, 2 => 6, _ => 10 };
            QualitySettings.antiAliasing = preset switch { 0 => 0, 1 => 2, 2 => 4, _ => 8 };
            QualitySettings.anisotropicFiltering = preset == 0 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
            QualitySettings.lodBias = preset switch { 0 => 0.6f, 1 => 0.8f, 2 => 1f, _ => 1.5f };
            QualitySettings.softParticles = preset >= 2;
            if (!AutoTest.Running)
            {
                // VSync locks to the screen's refresh rate and Unity then ignores the frame cap (a 180 Hz screen ran
                // at ~177 fps with "60"). A cap below the refresh rate wins: vsync off, the cap paces the frames.
                int cap = FpsCaps[fpsCap];
                double hz = 60;
#if UNITY_2022_1_OR_NEWER
                hz = Screen.currentResolution.refreshRateRatio.value;
#else
                hz = Screen.currentResolution.refreshRate;
#endif
                bool capWins = cap > 0 && cap < hz - 1;
                QualitySettings.vSyncCount = vsync && !capWins ? 1 : 0;
                Application.targetFrameRate = cap == 0 ? -1 : cap;
            }
            if (AutoTest.Running)
            {
                // the test machine renders on the CPU: same effects, but no MSAA and lighter shadows
                QualitySettings.antiAliasing = 0;
                QualitySettings.pixelLightCount = 3;
                QualitySettings.shadowCascades = 2;
                QualitySettings.shadowResolution = ShadowResolution.Medium;
            }
            if (preset == 0) PostFx.aoByUser = false;
            ApplyScale();
        }

        /// <summary>Resolution scale: render at a lower size and let the screen stretch it.</summary>
        public static void ApplyScale()
        {
            if (AutoTest.Running) return;
            if (lastW == 0) { lastW = Display.main.systemWidth; lastH = Display.main.systemHeight; }
            if (Mathf.Approximately(scale, lastScale) && Screen.width > 0) return;
            lastScale = scale;
            Screen.SetResolution(Mathf.RoundToInt(lastW * scale), Mathf.RoundToInt(lastH * scale), Screen.fullScreenMode);
        }
    }
}
