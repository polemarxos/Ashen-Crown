using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>A flying bolt that is only drawn (damage is decided by Sim on the host).</summary>
    public class Projectile : MonoBehaviour
    {
        static readonly List<Projectile> all = new List<Projectile>();
        Vector3 dir; float speed, left, size; System.Action<Vector3> onEnd; bool vsEnemies;
        ParticleSystem trail;

        public static void Visual(Vector3 from, Vector3 dir, float speed, float range, Color col, float size, System.Action<Vector3> onEnd, bool vsEnemies = true)
        {
            var go = new GameObject("Bolt");
            go.transform.position = from;
            var p = go.AddComponent<Projectile>();
            p.dir = dir.normalized; p.speed = speed; p.left = range; p.onEnd = onEnd; p.size = size; p.vsEnemies = vsEnemies;
            var el = Vfx.FromColor(col);
            if (el == Elem.Fire)
            {
                p.trail = Fx.Flame(go.transform, Vector3.zero, size * 2.2f, col);
                var main = p.trail.main; main.startSpeed = 0.2f;
            }
            else p.trail = Vfx.Trail(go.transform, el, size, col);
            var core = el == Elem.Frost
                ? Vfx.ShardObject(go.transform, size, col, dir)
                : CastleView.Prim(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * size * (el == Elem.Fire ? 0.42f : 0.38f), Art.Glow(el == Elem.Shadow ? new Color(0.35f, 0.15f, 0.6f) : col, el == Elem.Fire ? 1.25f : 1.0f));   // a hot core, not a sun under bloom
            core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = el == Elem.Shadow ? new Color(0.5f, 0.3f, 0.9f) : col; l.range = 3 + size * 10; l.intensity = el == Elem.Earth ? 0f : 2f; l.shadows = LightShadows.None;
            all.Add(p);
        }

        public static void ClearAll()
        {
            foreach (var p in all) if (p) Destroy(p.gameObject);
            all.Clear();
        }

        void Update()
        {
            float step = speed * Time.deltaTime;
            bool end = false;
            var pos = transform.position;
            if (Physics.Raycast(pos, dir, out var hit, step + 0.1f, Layers.SolidMask)) { step = hit.distance; end = true; }
            pos += dir * step;
            left -= step;
            if (left <= 0) end = true;
            if (!end)
            {
                if (vsEnemies)
                {
                    foreach (var e in Game.I.enemies.Values)
                        if (e && e.Alive && Hero.Flat(e.transform.position - pos).magnitude < e.def.radius + size + 0.2f && pos.y < e.rig.height + 0.3f) { end = true; break; }
                }
                else
                {
                    foreach (var p in Game.I.players)
                        if (p.hero && p.hero.Alive && Hero.Flat(p.hero.Pos - pos).magnitude < 0.45f + size) { end = true; break; }
                }
            }
            transform.position = pos;
            if (end) Finish();
        }

        void Finish()
        {
            all.Remove(this);
            var pos = transform.position;
            if (onEnd != null) onEnd(pos);
            else if (trail) { var c = trail.main.startColor.colorMin; Vfx.ElementBurst(pos, Vfx.FromColor(c), 0.5f + size); }
            if (trail) { trail.transform.SetParent(null); trail.Stop(); Destroy(trail.gameObject, 1f); }
            Destroy(gameObject);
        }
    }

    public enum ZoneKind : byte { Burn, Oil, Ward, Sanctuary, Poison, Lava, Bog, Smoke }

    /// <summary>A ground area (burning floor, oil, ward, sanctuary) present on every machine; Sim applies its effects.</summary>
    public class Zone
    {
        public ushort id;
        public ZoneKind kind;
        public Vector3 pos;
        public float radius, life, age;
        public int owner;
        public float tick;
        public bool holy;
        GameObject go;

        public bool Expired => age >= life;

        public Zone(ushort id, ZoneKind kind, Vector3 pos, float radius, float life, int owner)
        {
            this.id = id; this.kind = kind; this.pos = pos; this.radius = radius; this.life = life; this.owner = owner;
            go = new GameObject("Zone " + kind);
            go.transform.position = pos;
            switch (kind)
            {
                case ZoneKind.Burn:
                    Fx.Ring(pos, radius, new Color(1f, 0.4f, 0.1f, 0.35f), 0, false, go.transform);
                    for (int i = 0; i < 6; i++)
                    {
                        var off = Quaternion.Euler(0, i * 51.4f, 0) * Vector3.forward * radius * (i == 0 ? 0 : 0.6f);
                        Fx.Flame(go.transform, off, 0.8f);
                    }
                    AddLight(new Color(1f, 0.5f, 0.2f), radius * 3f, 2.5f);
                    Sfx.Play("fire", pos, 0.8f);
                    break;
                case ZoneKind.Oil:
                    {
                        var r = Fx.Ring(pos, radius, new Color(0.08f, 0.06f, 0.03f, 0.9f), 0, false, go.transform);
                        var m = Art.Alpha(new Color(0.06f, 0.045f, 0.02f, 0.85f));
                        m.mainTexture = Fx.Soft;
                        r.GetComponent<Renderer>().sharedMaterial = m;
                        Fx.Burst(pos + Vector3.up * 0.3f, new Color(0.15f, 0.1f, 0.05f), radius * 0.5f, 30, 0.5f);
                        Sfx.Play("swing", pos, 0.7f);
                        break;
                    }
                case ZoneKind.Smoke:
                    {
                        // a thick grey cloud that rolls and keeps welling up from the ground until it thins out
                        var sgo = new GameObject("Smoke");
                        sgo.transform.SetParent(go.transform, false);
                        var ps = sgo.AddComponent<ParticleSystem>();
                        ps.Stop();
                        var m = ps.main; m.loop = true; m.duration = Mathf.Max(0.5f, life - 1.5f); m.simulationSpace = ParticleSystemSimulationSpace.World;
                        m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                        m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.9f, radius * 1.45f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.42f, 0.44f, 0.75f), new Color(0.3f, 0.3f, 0.32f, 0.9f));
                        m.maxParticles = 160;
                        var em = ps.emission; em.rateOverTime = 22f; em.SetBursts(new[] { new ParticleSystem.Burst(0, 34) });
                        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.65f; sh.rotation = new Vector3(-90, 0, 0);
                        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                        var col = ps.colorOverLifetime; col.enabled = true;
                        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                            new[] { new GradientAlphaKey(0.3f, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0, 1) });
                        col.color = gr;
                        var r = sgo.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Fx.ParticleMat(Color.white, false);
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        sgo.transform.localPosition = Vector3.up * 0.7f;
                        ps.Play();
                        Fx.Burst(pos + Vector3.up * 0.4f, new Color(0.5f, 0.5f, 0.52f), radius * 0.9f, 40, 0.8f);
                        Sfx.Play("roll", pos, 0.6f, 0.7f);
                        break;
                    }
                case ZoneKind.Ward:
                    Fx.Ring(pos, radius, new Color(0.5f, 0.75f, 1f, 0.16f), 0, false, go.transform);
                    Fx.Embers(go.transform, Vector3.up * 0.1f, radius * 0.9f, new Color(0.6f, 0.8f, 1f));
                    AddLight(new Color(0.55f, 0.75f, 1f), radius * 2.5f, 1.4f);
                    break;
                case ZoneKind.Poison:
                case ZoneKind.Bog:
                    {
                        var col = kind == ZoneKind.Poison ? new Color(0.3f, 0.7f, 0.15f, 0.8f) : new Color(0.1f, 0.13f, 0.06f, 0.6f);
                        if (kind == ZoneKind.Bog)
                        {
                            // still black water that mirrors the sky, with a muddy rim
                            var rim = CastleView.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.012f, 0), new Vector3(radius * 2.3f, 0.01f, radius * 2.3f), Art.Mat("T_brown_mud_02"));
                            rim.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            var water = CastleView.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.03f, 0), new Vector3(radius * 2f, 0.01f, radius * 2f), Art.Color(new Color(0.025f, 0.04f, 0.03f), 0.93f));
                            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        var r = Fx.Ring(pos, radius, col, 0, false, go.transform);
                        var m = Art.Alpha(col); m.mainTexture = Fx.Soft;
                        r.GetComponent<Renderer>().sharedMaterial = m;
                        var bub = Fx.Embers(go.transform, Vector3.up * 0.05f, radius * 0.7f, kind == ZoneKind.Poison ? new Color(0.5f, 1f, 0.3f) : new Color(0.4f, 0.5f, 0.3f));
                        var mn = bub.main; mn.startSpeed = 0.15f; mn.gravityModifier = -0.02f;
                        if (kind == ZoneKind.Poison) AddLight(new Color(0.4f, 0.9f, 0.2f), radius * 2f, 0.8f);
                        break;
                    }
                case ZoneKind.Lava:
                    {
                        // a glowing pool (the light comes from the emissive surface and a point light)
                        var crust = CastleView.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.012f, 0), new Vector3(radius * 2.35f, 0.01f, radius * 2.35f), Art.Mat("T_burned_ground_01"));
                        crust.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var lm = Art.Lava(radius * 0.7f);
                        var disc = CastleView.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.025f, 0), new Vector3(radius * 2f, 0.01f, radius * 2f), lm);
                        disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        disc.gameObject.AddComponent<UvScroll>().Init(lm, new Vector2(0.012f, 0.007f));
                        Fx.Ring(pos, radius * 1.05f, new Color(0.15f, 0.04f, 0.01f, 0.9f), 0, false, go.transform);
                        var fl = Fx.Embers(go.transform, Vector3.up * 0.1f, radius * 0.8f, new Color(1f, 0.5f, 0.15f));
                        var em = fl.emission; em.rateOverTime = 14 * radius;
                        AddLight(new Color(1f, 0.4f, 0.1f), radius * 3.5f, 2.2f);
                        break;
                    }
                case ZoneKind.Sanctuary:
                    Fx.Ring(pos, radius, new Color(1f, 0.85f, 0.4f, 0.16f), 0, false, go.transform);
                    Fx.Embers(go.transform, Vector3.up * 0.1f, radius * 0.9f, new Color(1f, 0.9f, 0.5f));
                    AddLight(new Color(1f, 0.85f, 0.5f), radius * 2.2f, 2f);
                    break;
            }
        }

        void AddLight(Color c, float range, float intensity)
        {
            var l = new GameObject("ZoneLight").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = Vector3.up * 1.5f;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
        }

        public void Tick(float dt) { age += dt; }

        public void ExplodeVisual()
        {
            Vfx.Explosion(pos, radius, Elem.Fire, 1.6f);
            Sfx.Play("boom", pos, 1f);
            var me = Game.I.me?.hero;
            if (me && (me.Pos - pos).magnitude < 15) Game.I.cam.Shake(0.4f);
        }

        public void Destroy()
        {
            if (go) Object.Destroy(go);
        }
    }

    /// <summary>Slowly moves a material's texture (flowing lava).</summary>
    public class UvScroll : MonoBehaviour
    {
        Material m; Vector2 speed;
        public void Init(Material mat, Vector2 v) { m = mat; speed = v; }
        void Update() { if (m) m.mainTextureOffset += speed * Time.deltaTime; }
    }
}
