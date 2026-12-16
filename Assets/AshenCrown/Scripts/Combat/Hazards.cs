using UnityEngine;

namespace AshenCrown
{
    public enum HazardKind : byte { SiegeStrike, Icicle, Spikes }

    /// <summary>
    /// Area hazards during fights: siege boulders over the courtyard, icicles on the mountain pass, spike plates in
    /// the catacombs. The host picks the spots and does the damage; every peer draws them from Msg.Hazard.
    /// </summary>
    public static class Hazards
    {
        public static float Radius(HazardKind k) => k switch { HazardKind.SiegeStrike => 2.4f, HazardKind.Icicle => 1.3f, _ => 1.15f };
        public static float Windup(HazardKind k) => k switch { HazardKind.SiegeStrike => 1.7f, HazardKind.Icicle => 1.15f, _ => 0.9f };
        public static int Damage(HazardKind k) => k switch { HazardKind.SiegeStrike => 20, HazardKind.Icicle => 13, _ => 15 };
        public static HitFx Effect(HazardKind k) => k == HazardKind.Icicle ? HitFx.Slow : HitFx.None;
        public static float Interval(Area a) => a switch { Area.Courtyard => 5.5f, Area.Frostpeak => 3.2f, Area.Catacombs => 2.8f, _ => 0f };

        public static void Show(HazardKind k, Vector3 pos)
        {
            float rad = Radius(k), wind = Windup(k);
            switch (k)
            {
                case HazardKind.SiegeStrike:
                    {
                        Fx.Telegraph(pos, rad, wind, new Color(1f, 0.45f, 0.15f, 0.8f));
                        var rock = Art.Prop("rock_07", 1.2f, null, Vector3.zero, Random.Range(0, 360), false).transform;
                        var f = rock.gameObject.AddComponent<Faller>();
                        f.Init(pos + new Vector3(-6f, 28f, -10f), pos + Vector3.up * 0.5f, wind, () =>
                        {
                            Fx.Burst(pos + Vector3.up * 0.3f, new Color(0.5f, 0.42f, 0.35f), rad * 0.7f, 70, 0.9f);
                            Fx.Ring(pos, rad, new Color(1f, 0.6f, 0.3f, 0.6f), 0.5f, true);
                            Decals.Add(DecalKind.Crack, pos, rad * 1.3f); Decals.Add(DecalKind.Scorch, pos, rad * 1.1f);
                            Fx.Light(pos + Vector3.up, new Color(1f, 0.6f, 0.3f), 10, 3, 0.3f);
                            Sfx.Play("boom", pos, 1f);
                            var me = Game.I.me?.hero;
                            if (me && (me.Pos - pos).magnitude < rad + 8) Game.I.cam.Shake(0.35f);
                        });
                        Fx.Flame(rock, Vector3.zero, 0.8f);
                        break;
                    }
                case HazardKind.Icicle:
                    {
                        Fx.Telegraph(pos, rad, wind, new Color(0.6f, 0.85f, 1f, 0.8f));
                        var ice = CastleView.Prim(PrimitiveType.Capsule, null, Vector3.zero, new Vector3(0.35f, 1.1f, 0.35f), Art.Glow(new Color(0.65f, 0.85f, 1f), 0.6f));
                        var f = ice.gameObject.AddComponent<Faller>();
                        f.Init(pos + Vector3.up * 16f, pos + Vector3.up * 0.9f, wind, () =>
                        {
                            Fx.Burst(pos + Vector3.up * 0.4f, new Color(0.8f, 0.92f, 1f), rad, 40, 0.6f);
                            Sfx.Play("ice", pos, 0.9f);
                        });
                        break;
                    }
                case HazardKind.Spikes:
                    {
                        Fx.Telegraph(pos, rad, wind, new Color(1f, 0.2f, 0.15f, 0.8f));
                        var root = new GameObject("Spikes").transform;
                        root.position = pos + Vector3.down * 0.7f;
                        var iron = Art.Color(new Color(0.12f, 0.11f, 0.1f), 0.5f, 0.9f);
                        for (int i = 0; i < 9; i++)
                        {
                            var sp = CastleView.Prim(PrimitiveType.Cylinder, root, new Vector3((i % 3 - 1) * 0.55f, 0.3f, (i / 3 - 1) * 0.55f), new Vector3(0.09f, 0.45f, 0.09f), iron);
                        }
                        var f = root.gameObject.AddComponent<Faller>();
                        f.Init(pos + Vector3.down * 0.95f, pos + Vector3.up * 0.05f, wind, () => Sfx.Play("spikes", pos, 0.9f), 0.12f);
                        break;
                    }
            }
        }
    }

    /// <summary>Moves from a to b by the windup time (falling rock, icicle, rising spikes), then stays a moment.</summary>
    public class Faller : MonoBehaviour
    {
        Vector3 a, b; float t, dur, stay = 0.6f; System.Action land; bool done; float move;
        public void Init(Vector3 from, Vector3 to, float time, System.Action onLand, float moveTime = -1f)
        {
            a = from; b = to; dur = time; land = onLand; move = moveTime;
            transform.position = from;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        void Update()
        {
            t += Time.deltaTime;
            float u;
            if (move > 0) u = Mathf.Clamp01((t - (dur - move)) / move);        // wait, then pop
            else { u = Mathf.Clamp01(t / dur); u = u * u; }                    // accelerate down
            transform.position = Vector3.LerpUnclamped(a, b, u);
            if (!done && t >= dur) { done = true; land?.Invoke(); }
            if (t > dur + stay) Destroy(gameObject);
        }
    }
}
