using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The world reacting to the people in it (local and cosmetic, every peer runs its own):
    /// grass bends under feet, small props get kicked around, banners and chains swing as you pass,
    /// the nearest torches cast real shadows, and shallow water slows you and soaks your legs.
    /// </summary>
    public class WorldLife : MonoBehaviour
    {
        public static WorldLife I;
        public static readonly List<Rigidbody> kickables = new List<Rigidbody>();
        public static readonly List<Sway> swayers = new List<Sway>();
        public static readonly List<(Vector3 p, float r)> shallows = new List<(Vector3, float)>();
        readonly Vector4[] benders = new Vector4[8];
        float shadowT;
        readonly List<Light> shadowed = new List<Light>();

        public static void Clear() { kickables.Clear(); swayers.Clear(); shallows.Clear(); }

        public static bool InShallows(Vector3 p)
        {
            foreach (var (c, r) in shallows) if (new Vector2(p.x - c.x, p.z - c.z).sqrMagnitude < r * r) return true;
            return false;
        }

        void Awake() { I = this; }

        IEnumerable<(Vector3 pos, float r, Vector3 vel)> Movers()
        {
            var g = Game.I;
            foreach (var p in g.players) if (p.hero && !p.hero.down) yield return (p.hero.Pos, 0.45f, Vector3.zero);
            foreach (var e in g.enemies.Values) if (e && e.Alive && e.state != 0) yield return (e.transform.position, 0.35f + e.def.radius * 0.6f, Vector3.zero);
        }

        void Update()
        {
            var g = Game.I;
            if (g == null || g.state != GameState.Play) { Shader.SetGlobalVectorArray("_Benders", new Vector4[8]); return; }
            var cam = g.cam.transform.position;
            // grass benders: the 8 movers nearest the camera
            int n = 0;
            var list = new List<(float d, Vector4 b)>();
            foreach (var (pos, r, _) in Movers()) list.Add(((pos - cam).sqrMagnitude, new Vector4(pos.x, pos.y, pos.z, r * 2.2f)));
            list.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < 8; i++) benders[i] = i < list.Count ? list[i].b : new Vector4(0, -999, 0, 0.001f);
            Shader.SetGlobalVectorArray("_Benders", benders);
            n = list.Count;

            // kick small props that someone walks into
            if (kickables.Count > 0)
                foreach (var (pos, r, _) in Movers())
                    foreach (var rb in kickables)
                    {
                        if (!rb) continue;
                        var d = rb.position - pos; d.y = 0;
                        if (d.sqrMagnitude < r * r && d.sqrMagnitude > 1e-4f)
                        {
                            rb.WakeUp();
                            rb.AddForce(d.normalized * 2.2f + Vector3.up * 0.8f, ForceMode.VelocityChange);
                        }
                    }

            // banners and chains swing when someone brushes past
            foreach (var s in swayers)
            {
                if (!s) continue;
                foreach (var (pos, r, _) in Movers())
                {
                    var d = s.transform.position - pos; d.y = 0;
                    if (d.sqrMagnitude < (r + 0.9f) * (r + 0.9f)) s.Push(d.normalized);
                }
            }

            // real torch shadows on the few lights nearest the hero
            shadowT -= Time.deltaTime;
            if (shadowT <= 0) { shadowT = 0.5f; PickShadowLights(); }
        }

        void PickShadowLights()
        {
            var g = Game.I;
            int want = Quality.preset switch { 0 => 0, 1 => 1, 2 => 2, _ => 3 };
            if (AutoTest.Running) want = 0;   // the CPU renderer mis-draws shadowed point lights (blown-out glow)
            var hero = g.me?.hero;
            foreach (var l in shadowed) if (l) { l.shadows = LightShadows.None; l.renderMode = LightRenderMode.Auto; }
            shadowed.Clear();
            if (want == 0 || !hero || !g.view) return;
            var cands = new List<(float d, Light l)>();
            foreach (var l in g.view.roomLights)
            {
                if (!l || !l.isActiveAndEnabled || l.renderMode == LightRenderMode.ForceVertex) continue;
                float d = (l.transform.position - hero.Pos).sqrMagnitude;
                if (d < 18f * 18f) cands.Add((d, l));
            }
            cands.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < Mathf.Min(want, cands.Count); i++)
            {
                var l = cands[i].l;
                l.shadows = LightShadows.Soft; l.shadowStrength = 0.75f; l.shadowBias = 0.05f; l.shadowNormalBias = 0.4f;
                l.renderMode = LightRenderMode.ForcePixel;
                shadowed.Add(l);
            }
        }
    }

    /// <summary>Hangs from its top and swings: a slow breeze, plus a push when someone brushes past.</summary>
    public class Sway : MonoBehaviour
    {
        public Vector3 axisHint = Vector3.right;   // the axis it can swing around (local)
        public float stiffness = 7f, breeze = 2f;
        float angle, vel, seed;
        Quaternion baseRot;
        void Start() { baseRot = transform.localRotation; seed = Random.value * 10f; WorldLife.swayers.Add(this); }
        public void Push(Vector3 worldDir)
        {
            var axisW = transform.parent ? transform.parent.TransformDirection(axisHint) : axisHint;
            float side = Vector3.Dot(Vector3.Cross(axisW, Vector3.down), worldDir);
            vel += side * 90f * Time.deltaTime;
        }
        void Update()
        {
            float target = Mathf.Sin(Time.time * 0.7f + seed) * breeze + Mathf.Sin(Time.time * 1.9f + seed * 2f) * breeze * 0.3f;
            vel += (-(angle - target) * stiffness - vel * 1.6f) * Time.deltaTime;
            angle += vel * Time.deltaTime;
            angle = Mathf.Clamp(angle, -40f, 40f);
            transform.localRotation = baseRot * Quaternion.AngleAxis(angle, axisHint);
        }
    }
}
