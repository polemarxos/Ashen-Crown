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
            p.trail = Fx.Flame(go.transform, Vector3.zero, size * 2.2f, col);
            var main = p.trail.main; main.startSpeed = 0.2f;
            var core = CastleView.Prim(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * size * 0.7f, Art.Glow(col, 4f));
            core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.range = 3 + size * 10; l.intensity = 2f; l.shadows = LightShadows.None;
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
            if (Physics.Raycast(pos, dir, out var hit, step + 0.1f, Layers.WorldMask)) { step = hit.distance; end = true; }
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
            else Fx.Burst(pos, trail.main.startColor.colorMin, 0.6f + size, 16, 0.35f);
            if (trail) { trail.transform.SetParent(null); trail.Stop(); Destroy(trail.gameObject, 1f); }
            Destroy(gameObject);
        }
    }

    public enum ZoneKind : byte { Burn, Oil, Ward, Sanctuary }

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
                case ZoneKind.Ward:
                    Fx.Ring(pos, radius, new Color(0.5f, 0.75f, 1f, 0.16f), 0, false, go.transform);
                    Fx.Embers(go.transform, Vector3.up * 0.1f, radius * 0.9f, new Color(0.6f, 0.8f, 1f));
                    AddLight(new Color(0.55f, 0.75f, 1f), radius * 2.5f, 1.4f);
                    break;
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
            Fx.Burst(pos + Vector3.up * 0.5f, new Color(1f, 0.55f, 0.15f), radius, 120, 0.9f, 0.3f);
            Fx.Light(pos + Vector3.up, new Color(1, 0.5f, 0.2f), 18, 7, 0.6f);
            Sfx.Play("boom", pos, 1f);
            var me = Game.I.me?.hero;
            if (me && (me.Pos - pos).magnitude < 15) Game.I.cam.Shake(0.4f);
        }

        public void Destroy()
        {
            if (go) Object.Destroy(go);
        }
    }
}
