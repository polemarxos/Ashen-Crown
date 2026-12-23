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

        public static void Apply(Biome b, Transform parent, int floor = 0)
        {
            current = b;
            Sfx.SetSpace(b);
            // rain and marsh damp: wet armour (Character.shader), rain rings on water (Water.shader)
            Shader.SetGlobalFloat("_GlobalWet", b.weather == Weather.Rain ? 0.75f : b.wet * 0.5f);
            Shader.SetGlobalFloat("_GlobalRain", b.weather == Weather.Rain ? 1f : 0f);
            var cam = Game.I.cam.cam;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = b.fog;
            RenderSettings.fogDensity = b.fogDensity;

            // the day wears on as the run goes deeper: later outdoor floors are lit by a lower, redder sun
            float dusk = Mathf.Clamp01(floor / 4f) * (b.skyExposure > 0.5f ? 0.8f : 0.3f);
            if (b.outdoor)
            {
                var sky = Resources.Load<Material>("Mats/Sky_" + b.sky);
                if (sky)
                {
                    sky = new Material(sky);
                    sky.SetFloat("_Exposure", b.skyExposure * Mathf.Lerp(1f, 0.6f, dusk));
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
                var se = b.sunEuler; se.x = Mathf.Lerp(se.x, Mathf.Min(se.x, 11f), dusk);
                sun.transform.rotation = Quaternion.Euler(se);
                sun.color = Color.Lerp(b.sun, new Color(1f, 0.52f, 0.28f), dusk * 0.8f); sun.intensity = b.sunIntensity * Mathf.Lerp(1f, 0.75f, dusk);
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
                RenderSettings.ambientSkyColor = b.ambient * 1.3f;
                RenderSettings.ambientEquatorColor = b.ambient * 1.05f;
                RenderSettings.ambientGroundColor = b.ambient * 0.55f;
                RenderSettings.ambientIntensity = 1f;
                // indoors: the warm generated reflection cube from Game.Awake
                if (RenderSettings.customReflection) RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.reflectionIntensity = 1f;
                QualitySettings.shadowDistance = 40f * Quality.ShadowMul;
            }

            WeatherDirector.Reset();
            if (b.outdoor)
            {
                var sm = new GameObject("SkyMotion");
                sm.transform.SetParent(parent, false);
                sm.AddComponent<SkyMotion>();
                if (Game.I.state == GameState.Play || Game.I.castle == null || Game.I.castle.biome == b) sm.AddComponent<WeatherDirector>().Init(b, Game.I.castle != null ? Game.I.castle.seed * 7 + floor : 1);
            }

            if (b.weather != Weather.None)
            {
                var wgo = new GameObject("Weather");
                wgo.transform.SetParent(parent, false);
                wgo.AddComponent<WeatherFx>().Init(b.weather);
            }
        }
    }

    /// <summary>
    /// Outdoors: clouds drift (the sky slowly turns), the sun creeps across the sky so shadows move, and in
    /// rain or over the marsh lightning flashes now and then, with thunder a moment later.
    /// </summary>
    public class SkyMotion : MonoBehaviour
    {
        float rot, nextBolt, flashT = -1, thunderAt = -1, baseAmb, baseExp;
        Light bolt; Material sky; Vector3 sunE;
        public bool storm;

        void Start()
        {
            var b = Sky.current;
            sky = RenderSettings.skybox;
            if (sky && sky.HasProperty("_Rotation")) { rot = sky.GetFloat("_Rotation"); baseExp = sky.GetFloat("_Exposure"); }
            if (Sky.sun) sunE = Sky.sun.transform.eulerAngles;
            baseAmb = RenderSettings.ambientIntensity;
            storm = b != null && (b.weather == Weather.Rain || b.look == Area.Marsh);
            nextBolt = Time.time + Random.Range(6f, 14f);
            MakeBolt();
        }

        void MakeBolt()
        {
            if (!bolt)
            {
                bolt = new GameObject("Lightning").AddComponent<Light>();
                bolt.transform.SetParent(transform, false);
                bolt.type = LightType.Directional;
                bolt.color = new Color(0.75f, 0.82f, 1f);
                bolt.shadows = LightShadows.None;
                bolt.intensity = 0f; bolt.enabled = false;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (sky && sky.HasProperty("_Rotation")) { rot = (rot + dt * 0.35f) % 360f; sky.SetFloat("_Rotation", rot); }
            if (Sky.sun) { sunE.y += dt * 0.05f; Sky.sun.transform.rotation = Quaternion.Euler(sunE); }
            float ambM = WeatherDirector.amb, expM = WeatherDirector.exp;
            if (flashT < 0) { RenderSettings.ambientIntensity = baseAmb * ambM; if (sky && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", baseExp * expM); }
            if (Game.I.InCamp || (!storm && !WeatherDirector.stormy)) return;
            if (Time.time > nextBolt && flashT < 0)
            {
                flashT = 0;
                nextBolt = Time.time + Random.Range(11f, 28f);
                bolt.transform.rotation = Quaternion.Euler(Random.Range(50f, 75f), Random.Range(0, 360f), 0);
                thunderAt = Time.time + Random.Range(0.5f, 2.2f);
            }
            if (flashT >= 0)
            {
                flashT += dt;
                // two quick flickers, then a fading glow
                float k = flashT < 0.08f ? 1f : flashT < 0.14f ? 0.2f : flashT < 0.24f ? 0.85f : Mathf.Clamp01(1f - (flashT - 0.24f) / 0.5f) * 0.5f;
                bolt.enabled = k > 0.01f;
                bolt.intensity = k * 1.6f;
                RenderSettings.ambientIntensity = baseAmb * ambM * (1f + k * 1.2f);
                if (sky && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", baseExp * expM * (1f + k * 3f));
                if (flashT > 0.8f) { flashT = -1; bolt.enabled = false; RenderSettings.ambientIntensity = baseAmb * ambM; if (sky && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", baseExp * expM); }
            }
            if (thunderAt > 0 && Time.time > thunderAt)
            {
                thunderAt = -1;
                var cam = Game.I.cam.transform.position;
                Sfx.Play("boom", cam + Random.onUnitSphere * 3f, 0.4f, 0f);
                Game.I.cam.Shake(0.08f);
            }
        }
    }

    /// <summary>
    /// Weather that changes during a floor (outdoors): a storm rolls in, fog thickens, a blizzard blows up or
    /// night falls — and later passes. The schedule comes from the floor's seed, so everyone in co-op sees the
    /// same sky at roughly the same moment.
    /// </summary>
    public class WeatherDirector : MonoBehaviour
    {
        public static float amb = 1f, exp = 1f; public static bool stormy;
        enum Kind { Storm, Fog, Blizzard, Night }
        Kind kind; float startAt, holdFor, t, k;
        float baseFog, baseSun; Color baseFogCol, baseSunCol;
        WeatherFx extra; bool announced, ended;
        Biome b;

        public static void Reset() { amb = 1f; exp = 1f; stormy = false; }

        public void Init(Biome biome, int seed)
        {
            b = biome;
            var rng = new System.Random(seed);
            var kinds = new System.Collections.Generic.List<Kind> { Kind.Night };
            if (b.look == Area.Frostpeak) kinds.Add(Kind.Blizzard);
            else { kinds.Add(Kind.Storm); kinds.Add(Kind.Fog); }
            kind = kinds[rng.Next(kinds.Count)];
            startAt = AutoTest.Running && AutoTest.ForceEvents ? 3f : 60f + (float)rng.NextDouble() * 120f;
            holdFor = 70f + (float)rng.NextDouble() * 80f;
            if (rng.NextDouble() < 0.25 && !(AutoTest.Running && AutoTest.ForceEvents)) startAt = float.MaxValue;   // some floors keep their weather
            baseFog = RenderSettings.fogDensity; baseFogCol = RenderSettings.fogColor;
            if (Sky.sun) { baseSun = Sky.sun.intensity; baseSunCol = Sky.sun.color; }
        }

        void Update()
        {
            if (Game.I.state != GameState.Play) return;
            t += Time.deltaTime;
            float want = t >= startAt && t < startAt + holdFor ? 1f : 0f;
            k = Mathf.MoveTowards(k, want, Time.deltaTime / 22f);   // a slow change, about 20 seconds
            if (want > 0 && !announced) { announced = true; Game.I.Notice(kind switch { Kind.Storm => "A storm rolls in", Kind.Fog => "Fog rolls in", Kind.Blizzard => "A blizzard blows up", _ => "Night falls" }, 3f); }
            if (want == 0 && announced && !ended && k < 0.5f) { ended = true; if (kind != Kind.Night) Game.I.Notice(kind == Kind.Fog ? "The fog lifts" : "The storm passes", 2.5f); }
            float s = Mathf.SmoothStep(0, 1, k);
            float fogM = 1f, sunM = 1f; Color sunTint = Color.white; amb = 1f; exp = 1f; stormy = false;
            switch (kind)
            {
                case Kind.Storm: fogM = 1f + 0.7f * s; sunM = 1f - 0.6f * s; amb = 1f - 0.35f * s; exp = 1f - 0.45f * s; stormy = s > 0.4f; break;
                case Kind.Fog: fogM = 1f + 1.6f * s; sunM = 1f - 0.3f * s; amb = 1f - 0.1f * s; exp = 1f - 0.25f * s; break;
                case Kind.Blizzard: fogM = 1f + 1.9f * s; sunM = 1f - 0.5f * s; amb = 1f - 0.2f * s; exp = 1f - 0.4f * s; break;
                case Kind.Night: fogM = 1f + 0.2f * s; sunM = 1f - 0.82f * s; sunTint = Color.Lerp(Color.white, new Color(0.55f, 0.65f, 1f), s); amb = 1f - 0.55f * s; exp = 1f - 0.75f * s; break;
            }
            RenderSettings.fogDensity = baseFog * fogM;
            RenderSettings.fogColor = kind == Kind.Night ? Color.Lerp(baseFogCol, baseFogCol * 0.35f, s) : kind == Kind.Storm ? Color.Lerp(baseFogCol, baseFogCol * 0.7f, s) : baseFogCol;
            if (Sky.sun) { Sky.sun.intensity = baseSun * sunM; Sky.sun.color = baseSunCol * sunTint; }
            if ((kind == Kind.Storm || kind == Kind.Blizzard) && s > 0.05f && !extra && b.weather != (kind == Kind.Storm ? Weather.Rain : Weather.Snow))
            {
                var go = new GameObject("WeatherChange"); go.transform.SetParent(transform, false);
                extra = go.AddComponent<WeatherFx>(); extra.Init(kind == Kind.Storm ? Weather.Rain : Weather.Snow);
            }
            if (extra) extra.Rate(s);
            if (kind == Kind.Storm) { Shader.SetGlobalFloat("_GlobalWet", Mathf.Max(b.weather == Weather.Rain ? 0.75f : b.wet * 0.5f, 0.75f * s)); Shader.SetGlobalFloat("_GlobalRain", Mathf.Max(b.weather == Weather.Rain ? 1f : 0f, s)); }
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
                    // thin, faint streaks, toned to the scene's light (they were long white rods)
                    {
                        var amb = RenderSettings.ambientLight;
                        float lum = Mathf.Clamp(amb.r * 0.3f + amb.g * 0.59f + amb.b * 0.11f, 0.15f, 0.6f);
                        col = new Color(0.55f + lum * 0.5f, 0.6f + lum * 0.5f, 0.66f + lum * 0.5f, 0.17f);
                    }
                    main.startLifetime = 1.1f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
                    main.gravityModifier = 2.2f; main.maxParticles = 4000; em.rateOverTime = 2600;
                    sh.scale = new Vector3(36, 1, 36); go.transform.localPosition = Vector3.up * 12;
                    r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.022f; r.lengthScale = 1f;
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

        float[] baseRates;
        /// <summary>Scale the particle rate (weather coming in or easing off).</summary>
        public void Rate(float k)
        {
            var all = GetComponentsInChildren<ParticleSystem>();
            if (baseRates == null) { baseRates = new float[all.Length]; for (int i = 0; i < all.Length; i++) baseRates[i] = all[i].emission.rateOverTime.constant; }
            for (int i = 0; i < all.Length && i < baseRates.Length; i++) { var em = all[i].emission; em.rateOverTime = baseRates[i] * k * (kind == Weather.Snow ? 2.5f : 1f); }
        }

        void LateUpdate()
        {
            var cam = Game.I.cam.transform;
            var p = cam.position; p.y = 0;
            transform.position = p;
        }
    }
}
