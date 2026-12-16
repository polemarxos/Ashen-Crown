using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace AshenCrown
{
    /// <summary>
    /// Measures each animation clip once, on a hidden mannequin, so the game can play it the way it was meant:
    /// how fast a walk or run actually travels (so feet don't slide), which moment of a loop has the left foot
    /// forward (so blended walks and runs stay in step), and when a swing's blade is moving fastest — the
    /// moment it lands (so the hit, the sound and the damage happen with the blow, and wind-ups can be held
    /// without slowing the whole swing).
    /// </summary>
    public static class ClipInfo
    {
        public class Info
        {
            public float length = 1f;
            public float speed;          // metres per second the feet travel at 1.8 m tall (loops)
            public Vector3 dir = Vector3.forward;   // direction of travel in character space
            public float footPhase;      // normalised time with the left foot furthest forward
            public float contact = -1f;  // seconds into the clip where the hands move fastest (strikes)
            public bool measured;
        }

        static readonly Dictionary<string, Info> cache = new Dictionary<string, Info>();
        static GameObject probe;
        static Animator probeAnim;
        static Transform pRoot, pModel, pFootL, pFootR, pHandR, pHandL, pPelvis;
        static float probeScale = 1f;
        static bool failed;

        // used when a clip can't be measured
        static float FallbackSpeed(string n) =>
            n.StartsWith("Sprint") ? 5.6f : n.StartsWith("Jog") ? 3.3f : n.StartsWith("Zombie_Run") ? 3.2f :
            n.StartsWith("Zombie_Walk") ? 1.0f : n.StartsWith("Crouch") ? 1.2f : n.Contains("Walk") ? 1.4f : 0f;

        public static Info Get(string clip)
        {
            if (string.IsNullOrEmpty(clip)) return new Info();
            if (cache.TryGetValue(clip, out var info)) return info;
            info = new Info();
            var c = Art.Clip(clip);
            if (c) info.length = Mathf.Max(0.05f, c.length);
            try { if (c) Measure(c, info); }
            catch (System.Exception e) { Debug.LogWarning("[ClipInfo] " + clip + ": " + e.Message); }
            if (!info.measured || info.speed < 0.25f || info.speed > 9f)
            {
                float f = FallbackSpeed(clip);
                if (f > 0 || !info.measured) info.speed = f;
            }
            cache[clip] = info;
            return info;
        }

        static void MakeProbe()
        {
            probe = Art.Character();
            probe.name = "ClipProbe";
            Object.DontDestroyOnLoad(probe);
            probe.transform.position = new Vector3(0, -500, 0);
            foreach (var r in probe.GetComponentsInChildren<Renderer>()) r.enabled = false;
            probeAnim = probe.GetComponent<Animator>() ?? probe.AddComponent<Animator>();
            probeAnim.applyRootMotion = false;
            probeAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            pModel = probe.transform;
            pRoot = Find(pModel, "root"); pPelvis = Find(pModel, "pelvis");
            pFootL = Find(pModel, "foot_l"); pFootR = Find(pModel, "foot_r");
            pHandR = Find(pModel, "hand_r"); pHandL = Find(pModel, "hand_l");
            var neck = Find(pModel, "neck_01");
            float raw = neck ? neck.position.y - pModel.position.y + 0.24f : 1.8f;
            probeScale = raw > 0.01f ? 1.8f / raw : 1f;
            if (!pRoot || !pFootL || !pFootR || !pHandR) failed = true;
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f) return f; }
            return null;
        }

        // character space: the mannequin faces -Z, the game turns it round
        static Vector3 Local(Transform b) { var p = pModel.InverseTransformPoint(b.position) * probeScale; return new Vector3(-p.x, p.y, -p.z); }

        static void Measure(AnimationClip c, Info info)
        {
            if (failed) return;
            if (!probe) MakeProbe();
            if (failed) return;
            var graph = PlayableGraph.Create("probe");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            try
            {
                var play = AnimationClipPlayable.Create(graph, c);
                play.SetApplyFootIK(false);
                var output = AnimationPlayableOutput.Create(graph, "probe", probeAnim);
                output.SetSourcePlayable(play);
                int n = Mathf.Clamp(Mathf.RoundToInt(c.length * 40f), 16, 120);
                var root = new Vector3[n + 1]; var fl = new Vector3[n + 1]; var fr = new Vector3[n + 1];
                var hr = new Vector3[n + 1]; var hl = new Vector3[n + 1]; var pv = new Vector3[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    double t = c.length * i / n;
                    play.SetTime(t); play.SetTime(t);
                    graph.Evaluate(0f);
                    root[i] = Local(pRoot); fl[i] = Local(pFootL); fr[i] = Local(pFootR);
                    hr[i] = Local(pHandR); hl[i] = pHandL ? Local(pHandL) : hr[i]; pv[i] = pPelvis ? Local(pPelvis) : root[i];
                }
                float dt = c.length / n;

                // travel speed: the planted (lower) foot slides back under the body at exactly the walking speed
                Vector3 sum = Vector3.zero; int cnt = 0;
                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i <= n; i++) { minY = Mathf.Min(minY, fl[i].y, fr[i].y); maxY = Mathf.Max(maxY, fl[i].y, fr[i].y); }
                float low = minY + (maxY - minY) * 0.3f + 0.005f;
                for (int i = 0; i < n; i++)
                {
                    bool l = fl[i].y <= fr[i].y;
                    var a = l ? fl[i] : fr[i]; var b = l ? fl[i + 1] : fr[i + 1];
                    if (Mathf.Max(a.y, b.y) > low) continue;
                    var ra = root[i]; var rb = root[i + 1];
                    var v = ((b - rb) - (a - ra)) / dt;   // foot relative to the body
                    v.y = 0;
                    sum += v; cnt++;
                }
                if (cnt > 2)
                {
                    var vel = -sum / cnt;
                    info.speed = vel.magnitude;
                    info.dir = vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward;
                }
                // which moment has the left foot furthest ahead along the way of travel
                float best = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    float f = Vector3.Dot(fl[i] - fr[i], info.dir);
                    if (f > best) { best = f; info.footPhase = i / (float)n; }
                }
                // strike: the fastest hand movement (relative to the hips) in the middle of the clip
                float top = 0;
                for (int i = Mathf.Max(1, n / 10); i < n * 0.85f; i++)
                {
                    float sr = ((hr[i] - pv[i]) - (hr[i - 1] - pv[i - 1])).magnitude / dt;
                    float sl = ((hl[i] - pv[i]) - (hl[i - 1] - pv[i - 1])).magnitude / dt;
                    float s = Mathf.Max(sr, sl * 0.85f);
                    if (s > top) { top = s; info.contact = (i - 0.5f) * dt; }
                }
                info.measured = true;
            }
            finally { graph.Destroy(); }
        }

        /// <summary>Log the measurements of the main clips (autotest).</summary>
        public static string Report(params string[] names)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var nm in names)
            {
                var i = Get(nm);
                sb.Append($"{nm}: len {i.length:0.00} speed {i.speed:0.00} dir ({i.dir.x:0.0},{i.dir.z:0.0}) foot {i.footPhase:0.00} contact {i.contact:0.00}{(i.measured ? "" : " (fallback)")}\n");
            }
            return sb.ToString();
        }
    }
}
