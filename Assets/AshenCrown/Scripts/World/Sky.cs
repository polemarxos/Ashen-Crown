using UnityEngine;
using UnityEngine.Rendering;

namespace AshenCrown
{
    /// <summary>
    /// Per-area atmosphere: photographed HDRI sky (lights the scene and its reflections) and a sun for outdoor
    /// areas, ambient and fog for indoor ones, and weather particles that follow the camera.
    /// </summary>
    public static class Sky
    {
        public static Light sun;
        public static Biome current;

        public static void Apply(Biome b, Transform parent)
        {
            current = b;
            // rain and marsh damp: wet armour (Character.shader), rain rings on water (Water.shader)
            Shader.SetGlobalFloat("_GlobalWet", b.weather == Weather.Rain ? 0.75f : b.wet * 0.5f);
            Shader.SetGlobalFloat("_GlobalRain", b.weather == Weather.Rain ? 1f : 0f);
            var cam = Game.I.cam.cam;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = b.fog;
            RenderSettings.fogDensity = b.fogDensity;

            if (b.outdoor)
            {
                var sky = Resources.Load<Material>("Mats/Sky_" + b.sky);
                if (sky)
                {
                    sky = new Material(sky);
                    sky.SetFloat("_Exposure", b.skyExposure);
                    sky.SetFloat("_Rotation", b.skyRotation);
                    RenderSettings.skybox = sky;
                    cam.clearFlags = CameraClearFlags.Skybox;
                }
                else { RenderSettings.skybox = null; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = b.fog; }
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.1f * b.ambientBoost;
                DynamicGI.UpdateEnvironment();

                sun = new GameObject("Sun").AddComponent<Light>();
                sun.transform.SetParent(parent, false);
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(b.sunEuler);
                sun.color = b.sun; sun.intensity = b.sunIntensity;
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f; sun.shadowBias = 0.04f; sun.shadowNormalBias = 0.3f;
                RenderSettings.sun = sun;

                // reflections of this sky on metal and wet ground
                var probe = new GameObject("SkyProbe").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(parent, false);
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.size = new Vector3(2000, 2000, 2000);
                probe.cullingMask = 0;
                probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                probe.resolution = 128;
                probe.intensity = 1f;
                probe.RenderProbe();
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 0.8f;
                QualitySettings.shadowDistance = 55f * Quality.ShadowMul;
            }
            else
            {
                sun = null;
                RenderSettings.skybox = null;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = b.fog * 0.6f;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = b.ambient;
                RenderSettings.ambientEquatorColor = b.ambient * 0.75f;
                RenderSettings.ambientGroundColor = b.ambient * 0.4f;
                RenderSettings.ambientIntensity = 1f;
                // indoors: the warm generated reflection cube from Game.Awake
                if (RenderSettings.customReflection) RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.reflectionIntensity = 1f;
                QualitySettings.shadowDistance = 40f * Quality.ShadowMul;
            }

            if (b.weather != Weather.None)
            {
                var wgo = new GameObject("Weather");
                wgo.transform.SetParent(parent, false);
                wgo.AddComponent<WeatherFx>().Init(b.weather);
            }
        }
    }

    /// <summary>Rain, snow, ash, mist, embers or dust in a box around the camera.</summary>
    public class WeatherFx : MonoBehaviour
    {
        ParticleSystem ps, extra;
        Weather kind;

        public void Init(Weather w)
        {
            kind = w;
            ps = Make(w, false);
            if (w == Weather.Rain || w == Weather.Ash) extra = Make(w, true);   // ground mist / embers
        }

        ParticleSystem Make(Weather w, bool second)
        {
            var go = new GameObject(w + (second ? " 2" : ""));
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main; var em = p.emission; var sh = p.shape;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            sh.shapeType = ParticleSystemShapeType.Box;
            var r = go.GetComponent<ParticleSystemRenderer>();
            Material mat; Color col;
            switch (w)
            {
                case Weather.Rain when !second:
                    col = new Color(0.75f, 0.8f, 0.9f, 0.35f);
                    main.startLifetime = 1.1f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.025f);
                    main.gravityModifier = 2.2f; main.maxParticles = 4000; em.rateOverTime = 2600;
                    sh.scale = new Vector3(36, 1, 36); go.transform.localPosition = Vector3.up * 12;
                    r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 2f;
                    break;
                case Weather.Snow:
                    col = new Color(1f, 1f, 1f, 0.8f);
                    main.startLifetime = 9f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                    main.gravityModifier = 0.06f; main.maxParticles = 4000; em.rateOverTime = 450;
                    sh.scale = new Vector3(40, 1, 40); go.transform.localPosition = Vector3.up * 12;
                    { var n = p.noise; n.enabled = true; n.strength = 0.8f; n.frequency = 0.25f; }
                    { var v = p.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(2.5f); v.y = 0f; v.z = 0f; }
                    break;
                case Weather.Ash:
                case Weather.Dust:
                case Weather.Embers:
                    bool ember = w == Weather.Embers || (w == Weather.Ash && second);
                    col = ember ? new Color(1f, 0.5f, 0.15f, 0.9f) : w == Weather.Dust ? new Color(0.7f, 0.65f, 0.55f, 0.25f) : new Color(0.55f, 0.5f, 0.48f, 0.5f);
                    main.startLifetime = 7f; main.startSpeed = 0.2f; main.startSize = new ParticleSystem.MinMaxCurve(0.02f, ember ? 0.05f : 0.06f);
                    main.gravityModifier = ember ? -0.03f : 0.02f; main.maxParticles = 1500; em.rateOverTime = ember ? 70 : 160;
                    sh.scale = new Vector3(30, ember ? 1 : 10, 30); go.transform.localPosition = Vector3.up * (ember ? 0.5f : 5f);
                    { var n = p.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.3f; }
                    break;
                default: // mist, and the ground mist under rain
                    col = w == Weather.Mist ? new Color(0.55f, 0.65f, 0.65f, 0.09f) : new Color(0.6f, 0.65f, 0.7f, 0.06f);
                    main.startLifetime = 14f; main.startSpeed = 0.15f; main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
                    main.maxParticles = 160; em.rateOverTime = 10;
                    main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                    sh.scale = new Vector3(40, 1.5f, 40); go.transform.localPosition = Vector3.up * 1f;
                    { var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }
                    break;
            }
            main.startColor = col;
            bool additive = w == Weather.Embers || (w == Weather.Ash && second);
            mat = additive ? Art.Additive(col) : Art.Alpha(col);
            mat.mainTexture = Fx.Soft;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            p.Play();
            return p;
        }

        void LateUpdate()
        {
            var cam = Game.I.cam.transform;
            var p = cam.position; p.y = 0;
            transform.position = p;
        }
    }
}
