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
        class B { public GameObject go; public Vector3 pos; public float radius; public int hp; public bool broken; public Color dust; }
        static readonly List<B> all = new List<B>();

        public static int Count => all.Count;

        public static void Clear() => all.Clear();

        /// <summary>Closest unbroken prop (autotest).</summary>
        public static int Nearest(Vector3 p, out Vector3 at)
        {
            int best = -1; float bd = 1e9f; at = p;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].broken || !all[i].go) continue;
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
                if (b.broken || !b.go || b.pos.y > 1.5f) continue;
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
