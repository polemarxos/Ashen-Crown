using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace AshenCrown
{
    /// <summary>
    /// HDRP branch: the game still sets up its look the built-in way (RenderSettings fog, skybox and ambient, light
    /// intensities, PostFx options); this mirrors all of that into one HDRP volume every frame — HDRI sky outdoors,
    /// a gradient sky from the ambient colours indoors, fog, bloom, ambient occlusion, motion blur, tonemapping —
    /// and turns every light's built-in intensity into HDRP units. Exposure is fixed at EV 0 so the old values
    /// (and unlit effects) keep their brightness.
    /// </summary>
    public class HdrpBridge : MonoBehaviour
    {
        Volume vol;
        VolumeProfile prof;
        VisualEnvironment env; HDRISky hdri; GradientSky grad; Fog fog; Exposure exp; Bloom bloom; Tonemapping tone;
        ScreenSpaceAmbientOcclusion ao; MotionBlur blur; ColorAdjustments adj; Vignette vig;
        readonly Dictionary<Light, float> lastSet = new Dictionary<Light, float>();
        float scanAt;
        string skyName;

        void Awake()
        {
            prof = ScriptableObject.CreateInstance<VolumeProfile>();
            env = prof.Add<VisualEnvironment>(true);
            hdri = prof.Add<HDRISky>(true);
            grad = prof.Add<GradientSky>(true);
            fog = prof.Add<Fog>(true);
            exp = prof.Add<Exposure>(true);
            bloom = prof.Add<Bloom>(true);
            tone = prof.Add<Tonemapping>(true);
            ao = prof.Add<ScreenSpaceAmbientOcclusion>(true);
            blur = prof.Add<MotionBlur>(true);
            adj = prof.Add<ColorAdjustments>(true);
            vig = prof.Add<Vignette>(true);
            exp.mode.Override(ExposureMode.Fixed);
            exp.fixedExposure.Override(0f);
            tone.mode.Override(TonemappingMode.ACES);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            vig.intensity.Override(0.22f);
            var go = new GameObject("HDRP volume");
            DontDestroyOnLoad(go);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10;
            vol.sharedProfile = prof;
        }

        void LateUpdate()
        {
            // sky: the area's HDRI outdoors, the ambient colours as a gradient indoors
            var b = Sky.current;
            bool outdoor = b != null && b.outdoor && RenderSettings.skybox;
            if (outdoor)
            {
                if (skyName != b.sky)
                {
                    skyName = b.sky;
                    var cube = Resources.Load<Cubemap>("Art/Sky/" + b.sky);
                    if (cube) hdri.hdriSky.Override(cube);
                }
                env.skyType.Override((int)SkyType.HDRI);
                var sm = RenderSettings.skybox;
                float e = sm.HasProperty("_Exposure") ? sm.GetFloat("_Exposure") : 1f;
                hdri.exposure.Override(Mathf.Log(Mathf.Max(0.01f, e), 2f));
                hdri.multiplier.Override(Mathf.Max(0.05f, RenderSettings.ambientIntensity));
                if (sm.HasProperty("_Rotation")) hdri.rotation.Override(sm.GetFloat("_Rotation"));
            }
            else
            {
                env.skyType.Override((int)SkyType.Gradient);
                float k = Mathf.Max(0.05f, RenderSettings.ambientIntensity);
                grad.top.Override(RenderSettings.ambientSkyColor * k);
                grad.middle.Override(RenderSettings.ambientEquatorColor * k);
                grad.bottom.Override(RenderSettings.ambientGroundColor * k);
            }
            // fog: exponential-squared density → mean free path
            fog.enabled.Override(RenderSettings.fog);
            float d = Mathf.Max(0.0005f, RenderSettings.fogDensity);
            fog.meanFreePath.Override(Mathf.Clamp(1f / d, 8f, 2000f));
            fog.albedo.Override(RenderSettings.fogColor);
            fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(RenderSettings.fogColor);
            fog.maximumHeight.Override(60f);
            // the player's post settings
            bloom.intensity.Override(PostFx.enabledByUser ? 0.25f : 0f);
            ao.intensity.Override(PostFx.aoByUser ? 1f : 0f);
            blur.intensity.Override(PostFx.motionBlur ? 0.4f : 0f);
            if (b != null)
            {
                adj.saturation.Override((b.gradeSat - 1f) * 100f);
            }
            Lights();
        }

        /// <summary>Built-in light intensity → HDRP units. Lights the game changes every frame (flicker) are followed.</summary>
        void Lights()
        {
            if (Time.unscaledTime > scanAt)
            {
                scanAt = Time.unscaledTime + 0.5f;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (!lastSet.ContainsKey(l)) { Prepare(l); lastSet[l] = float.NaN; }
                var dead = new List<Light>();
                foreach (var kv in lastSet) if (!kv.Key) dead.Add(kv.Key);
                foreach (var l in dead) lastSet.Remove(l);
            }
            var keys = new List<Light>(lastSet.Keys);
            foreach (var l in keys)
            {
                if (!l) continue;
                float cur = l.intensity;
                if (!float.IsNaN(lastSet[l]) && Mathf.Approximately(cur, lastSet[l])) continue;   // still our converted value
                float v = cur * Factor(l);
                l.intensity = v;
                lastSet[l] = v;
            }
        }

        static void Prepare(Light l)
        {
            if (!l.GetComponent<HDAdditionalLightData>()) l.gameObject.AddComponent<HDAdditionalLightData>();
            l.lightUnit = l.type == LightType.Directional ? UnityEngine.Rendering.LightUnit.Lux : UnityEngine.Rendering.LightUnit.Candela;
        }

        /// <summary>Built-in: light = albedo × I. HDRP: albedo/π × lux (sun); point lights fall off as 1/d².</summary>
        static float Factor(Light l)
        {
            if (l.type == LightType.Directional) return Mathf.PI;
            float r = Mathf.Max(1f, l.range) * 0.3f;
            return Mathf.PI * r * r;
        }
    }
}
