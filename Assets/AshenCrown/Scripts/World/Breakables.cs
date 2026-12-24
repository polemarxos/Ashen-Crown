using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Barrels, crates, urns and small statues that break apart when struck. Every peer builds the same floor
    /// in the same order, so a prop's index in this list is the same everywhere: the host checks hits and
    /// sends Msg.Break with the index; each peer shatters it and gains a few souls (like kill souls).
    /// </summary>
    public static class Breakables
    {
        public enum Kind : byte { Plain, Keg, Chandelier }
        class B { public GameObject go; public Vector3 pos; public float radius; public int hp; public bool broken; public Color dust; public Kind kind; public Light light; }
        static readonly List<B> all = new List<B>();

        public static int Count => all.Count;
        public const float FuseTime = 0.45f, DropTime = 0.62f;

        public static void Clear() => all.Clear();

        /// <summary>Closest unbroken prop (autotest).</summary>
        public static int Nearest(Vector3 p, out Vector3 at)
        {
            int best = -1; float bd = 1e9f; at = p;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].broken || !all[i].go || all[i].kind == Kind.Chandelier) continue;
                float d = (all[i].pos - p).sqrMagnitude;
                if (d < bd) { bd = d; best = i; at = all[i].pos; }
            }
            return best;
        }

        public static void Mark(GameObject go, float radius, int hits, Color dust)
        {
            if (!go) return;
            all.Add(new B { go = go, pos = go.transform.position, radius = radius, hp = hits, dust = dust });
        }

        /// <summary>A powder keg: breaks like a barrel, then the host blows it up (chain reactions included).</summary>
        public static void MarkKeg(GameObject go)
        {
            if (!go) return;
            // dark red staves and a black iron band so players learn to read it at a glance
            var mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_Color", new Color(0.75f, 0.22f, 0.16f));
                r.SetPropertyBlock(mpb);
            }
            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(top.GetComponent<Collider>());
            top.name = "Fuse";
            top.transform.SetParent(go.transform, false);
            top.transform.position = go.transform.position + Vector3.up * 1.12f;
            top.transform.localScale = new Vector3(0.03f, 0.08f, 0.03f) / Mathf.Max(0.01f, go.transform.lossyScale.x);
            top.GetComponent<Renderer>().sharedMaterial = Art.Color(new Color(0.1f, 0.08f, 0.06f), 0.2f, 0f);
            all.Add(new B { go = go, pos = go.transform.position, radius = 0.5f, hp = 1, dust = new Color(0.25f, 0.2f, 0.18f, 0.8f), kind = Kind.Keg });
        }

        /// <summary>A hanging chandelier: a blast beneath it brings it down on whoever stands there.</summary>
        public static void MarkChandelier(GameObject go, Light light)
        {
            if (!go) return;
            all.Add(new B { go = go, pos = go.transform.position, radius = 1.2f, hp = 1, dust = new Color(0.7f, 0.62f, 0.45f, 0.8f), kind = Kind.Chandelier, light = light });
        }

        public static List<int> AllOf(Kind k) { var l = new List<int>(); for (int i = 0; i < all.Count; i++) if (all[i].kind == k && !all[i].broken && all[i].go) l.Add(i); return l; }
        public static Kind KindOf(int i) => i >= 0 && i < all.Count ? all[i].kind : Kind.Plain;
        public static Vector3 PosOf(int i) => i >= 0 && i < all.Count ? all[i].pos : Vector3.zero;

        /// <summary>Host: unbroken chandeliers hanging over this circle.</summary>
        public static List<int> ChandeliersOver(Vector3 c, float r)
        {
            res.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b.broken || !b.go || b.kind != Kind.Chandelier) continue;
                if (Hero.Flat(b.pos - c).magnitude < r) res.Add(i);
            }
            return res;
        }

        // ---- host: which props did this attack reach (returns indices that just broke) ----
        public static List<int> HitCircle(Vector3 c, float r) => Hit(b => Hero.Flat(b.pos - c).magnitude < r + b.radius);
        public static List<int> HitCone(Vector3 pos, Vector3 dir, float range, float arc) => Hit(b =>
        {
            var to = Hero.Flat(b.pos - pos);
            return to.magnitude < range + b.radius && (to.magnitude < 0.6f || Vector3.Angle(dir, to) < arc * 0.5f + 10f);
        });
        public static List<int> HitSegment(Vector3 a, Vector3 e, float r) => Hit(b => Sim.DistToSegment(b.pos, a, e) < r + b.radius);

        static readonly List<int> res = new List<int>();
        static List<int> Hit(System.Func<B, bool> inside)
        {
            res.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b.broken || !b.go || b.pos.y > 1.5f || b.kind == Kind.Chandelier) continue;
                if (!inside(b)) continue;
                if (--b.hp <= 0) res.Add(i);
                else Sfx.Play("hit", b.pos, 0.4f);
            }
            return res;
        }

        // ---- every peer ----
        public static void Break(int index, Vector3 from)
        {
            if (index < 0 || index >= all.Count) return;
            var b = all[index];
            if (b.broken) return;
            b.broken = true;
            if (b.kind == Kind.Chandelier)
            {
                if (b.go) b.go.AddComponent<ChandelierFall>().Init(b.light, b.dust);
                return;
            }
            if (b.kind == Kind.Keg)
            {
                // the fuse catches: a hiss and sparks, then the host's blast (Sim) a beat later
                Fx.Burst(b.pos + Vector3.up * 1.1f, new Color(1f, 0.7f, 0.3f), 0.3f, 14, 0.4f, 0.3f);
                Sfx.Play("fire", b.pos, 0.7f);
                new GameObject("KegFuse").AddComponent<KegFuse>().at = b.pos;
            }
            if (b.go)
            {
                Shatter(b, from);
                Object.Destroy(b.go);
            }
            // a few souls; which props give more is the same on every peer
            int souls = index % 4 == 0 ? 3 : index % 3 == 0 ? 2 : 1;
            Camp.Gain(souls, Game.I.me);
            Fx.Num(b.pos + Vector3.up * 1.2f, "+" + souls, new Color(0.6f, 0.85f, 1f), 0.8f);
            // anything stacked on top falls too
            for (int i = 0; i < all.Count; i++)
            {
                var o = all[i];
                if (o.broken || i == index) continue;
                if (o.pos.y > b.pos.y + 0.2f && Hero.Flat(o.pos - b.pos).magnitude < 0.5f) Break(i, from);
            }
        }

        static void Shatter(B b, Vector3 from)
        {
            var rends = b.go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            var bounds = rends[0].bounds;
            foreach (var r in rends) bounds.Encapsulate(r.bounds);
            var mat = rends[0].sharedMaterial;
            var size = bounds.size;
            float vol = size.x * size.y * size.z;
            int n = Mathf.Clamp(Mathf.RoundToInt(vol * 14f), 6, 14);
            var away = Hero.Flat(bounds.center - from); away = away.sqrMagnitude > 0.01f ? away.normalized : Random.insideUnitSphere;
            for (int i = 0; i < n; i++)
            {
                var piece = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Cube : PrimitiveType.Capsule);
                piece.name = "Shard";
                piece.layer = Layers.Ragdoll;
                var p = bounds.center + Vector3.Scale(Random.insideUnitSphere * 0.4f, size);
                piece.transform.position = p;
                piece.transform.rotation = Random.rotation;
                float s = Mathf.Pow(vol / n, 1f / 3f) * Random.Range(0.6f, 1.1f);
                piece.transform.localScale = new Vector3(s * Random.Range(0.4f, 1.3f), s * Random.Range(0.2f, 0.7f), s * Random.Range(0.5f, 1.5f));
                piece.GetComponent<Renderer>().sharedMaterial = mat;
                var rb = piece.AddComponent<Rigidbody>();
                rb.mass = 0.3f;
                rb.AddForce((away * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(1.5f, 3.5f) + Random.insideUnitSphere), ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);
                piece.AddComponent<ShardLife>();
            }
            Fx.Burst(bounds.center, b.dust, Mathf.Max(0.6f, size.magnitude * 0.4f), 24, 0.7f, 0.4f);
            Sfx.Play(b.dust.r > 0.5f && b.dust.b > 0.5f ? "metal" : "hit", bounds.center, 0.8f);
        }
    }

    /// <summary>A chandelier dropping from the ceiling: falls, smashes, and its light goes out.</summary>
    public class ChandelierFall : MonoBehaviour
    {
        Light light; Color dust; float v, floorY; bool landed; float t;
        public void Init(Light l, Color d)
        {
            light = l; dust = d; floorY = 0.15f;
            Sfx.Play("chain_creak", transform.position, 1f);
            if (light) light.transform.SetParent(transform, true);
        }
        void Update()
        {
            t += Time.deltaTime;
            if (!landed)
            {
                if (t < 0.25f) { transform.position += Random.insideUnitSphere * 0.02f; return; }   // a lurch before it gives
                v += 22f * Time.deltaTime;
                var p = transform.position; p.y -= v * Time.deltaTime;
                if (p.y <= floorY)
                {
                    p.y = floorY; landed = true;
                    transform.rotation = Quaternion.Euler(Random.Range(-14f, 14f), transform.eulerAngles.y, Random.Range(-14f, 14f));
                    Fx.Burst(p, dust, 2.2f, 40, 0.9f, 0.5f);
                    Fx.Burst(p + Vector3.up * 0.4f, new Color(1f, 0.75f, 0.4f), 1.2f, 20, 0.5f, 0.3f);
                    Sfx.Play("metal", p, 1f);
                    Sfx.Play("boom", p, 0.6f);
                    Decals.Add(DecalKind.Crack, p, 2.4f);
                    var me = Game.I ? Game.I.me?.hero : null; if (me && (me.Pos - p).magnitude < 14f) Game.I.cam.Shake(0.35f);
                }
                transform.position = p;
            }
            else if (light) { light.intensity = Mathf.MoveTowards(light.intensity, 0f, Time.deltaTime * 2f); if (light.intensity <= 0f) Destroy(light.gameObject); }
        }
    }

    /// <summary>Every peer: the keg's explosion, timed with the host's damage.</summary>
    public class KegFuse : MonoBehaviour
    {
        public Vector3 at; float t;
        void Update()
        {
            t += Time.deltaTime;
            if (t < Breakables.FuseTime) return;
            Vfx.Explosion(at + Vector3.up * 0.5f, 3.4f, Elem.Fire, 1.15f);
            Sfx.Play("boom", at, 1f);
            Decals.Add(DecalKind.Scorch, at, 3.2f);
            var me = Game.I ? Game.I.me?.hero : null;
            if (me && (me.Pos - at).magnitude < 15f) Game.I.cam.Shake(0.45f);
            Destroy(gameObject);
        }
    }

    public class ShardLife : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.deltaTime;
            if (t > 3.5f) transform.position += Vector3.down * Time.deltaTime * 0.25f;
            if (t > 6f) Destroy(gameObject);
        }
    }
}
