using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Physics cloth on the robes, tabards, skirts and coats of scanned bodies. The scans are one skinned mesh, so the
    /// cloth is found by shape: below the waist and hanging clear of the legs (trousers stay skinned). Those vertices
    /// may swing further from their skinned place the lower they hang; capsules on the legs keep them outside.
    /// </summary>
    public static class ScanCloth
    {
        // bodies with garments that hang below the waist
        static readonly HashSet<string> Robed = new HashSet<string>
        {
            "KnightDPelegrini", "NightshadeJFriedrich", "VampireALusth", "CastleGuard01", "PaladinJNordstrom", "MawJLaygo",
            "GanfaulMAure", "MedeaByMArrebola", "Arissa", "MariaJJOng", "UrielAPlotexia", "DreyarByMAure", "HerakliosByADizon",
            "KachujinGRosales", "DemonTWiezzorek", "CastleGuard02", "EveByJGonzales", "Morak", "GoblinDShareyko",
        };
        // bodies with long hair (ponytails, braids) hanging behind the neck
        static readonly HashSet<string> LongHair = new HashSet<string> { "Arissa", "ErikaArcher", "MariaJJOng" };

        static readonly List<Cloth> all = new List<Cloth>();

        public static int Add(CharacterRig rig)
        {
            if (rig.mx == null) return 0;
            bool robed = Robed.Contains(rig.mx.slug), hairy = LongHair.Contains(rig.mx.slug);
            if (!robed && !hairy) return 0;
            var pelvis = rig.Bone("pelvis");
            var neck = rig.Bone("neck_01"); var headB = rig.Bone("Head"); var chestB = rig.Bone("spine_03");
            if (hairy && (!neck || !headB || !chestB)) hairy = false;
            var legs = new[] { (rig.Bone("thigh_l"), rig.Bone("calf_l"), 0.10f), (rig.Bone("calf_l"), rig.Bone("foot_l"), 0.075f),
                               (rig.Bone("thigh_r"), rig.Bone("calf_r"), 0.10f), (rig.Bone("calf_r"), rig.Bone("foot_r"), 0.075f) };
            if (!pelvis) return 0;
            foreach (var l in legs) if (!l.Item1 || !l.Item2) return 0;
            float sc = rig.transform.lossyScale.y;
            float waist = pelvis.position.y + 0.04f * sc;
            var footLb = rig.Bone("foot_l"); var footRb = rig.Bone("foot_r");
            var ballL = rig.Bone("ball_l"); var ballR = rig.Bone("ball_r");
            Vector3 Toe(Transform f, Transform b) => b ? b.position + (b.position - f.position) * 0.6f : f.position + rig.transform.forward * 0.2f * sc;
            var toeL = Toe(footLb, ballL); var toeR = Toe(footRb, ballR);
            float shinY = Mathf.Lerp(Mathf.Max(footLb.position.y, footRb.position.y), rig.Bone("calf_l").position.y, 0.5f);

            // leg capsules the cloth can't pass through (triggers on the ragdoll layer: nothing else touches them)
            var caps = new List<CapsuleCollider>();
            foreach (var (a, b, r) in legs)
            {
                var go = new GameObject("cloth leg");
                go.layer = Layers.Ragdoll;
                go.transform.SetParent(a, false);
                var c = go.AddComponent<CapsuleCollider>();
                c.isTrigger = true;
                var to = a.InverseTransformPoint(b.position);
                c.direction = Mathf.Abs(to.x) > Mathf.Abs(to.y) && Mathf.Abs(to.x) > Mathf.Abs(to.z) ? 0 : Mathf.Abs(to.y) > Mathf.Abs(to.z) ? 1 : 2;
                c.center = to * 0.5f;
                c.radius = r * sc / Mathf.Max(0.0001f, a.lossyScale.x);
                c.height = to.magnitude + c.radius;
                caps.Add(c);
            }
            // hair rests on the back of the head and the upper back, never through them
            if (hairy)
            {
                var go = new GameObject("cloth back");
                go.layer = Layers.Ragdoll;
                go.transform.SetParent(chestB, false);
                var c = go.AddComponent<CapsuleCollider>();
                c.isTrigger = true;
                var to = chestB.InverseTransformPoint(headB.position);
                c.direction = Mathf.Abs(to.x) > Mathf.Abs(to.y) && Mathf.Abs(to.x) > Mathf.Abs(to.z) ? 0 : Mathf.Abs(to.y) > Mathf.Abs(to.z) ? 1 : 2;
                c.center = to * 0.5f;
                c.radius = 0.1f * sc / Mathf.Max(0.0001f, chestB.lossyScale.x);
                c.height = to.magnitude + c.radius * 2f;
                caps.Add(c);
            }
            var fwd = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
            int freed = 0;
            foreach (var smr in rig.model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var v = baked.vertices;
                var toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var maxD = new float[v.Length];
                int n = 0, footKept = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    var p = toWorld.MultiplyPoint3x4(v[i]);
                    if (hairy)
                    {
                        // below the back of the skull, clear behind the neck: the longer it hangs, the freer
                        float behind = Vector3.Dot(p - neck.position, -fwd);
                        float hang = headB.position.y + 0.05f * sc - p.y;
                        if (hang > 0f && p.y > chestB.position.y - 0.25f * sc && behind > 0.05f * sc)
                        {
                            float hfree = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f * sc, 0.1f * sc, behind));
                            float dh = Mathf.Min(hang * 0.35f, 0.08f * sc) * hfree;
                            if (dh > 0.01f * sc) { maxD[i] = dh; n++; continue; }
                        }
                    }
                    if (!robed) continue;
                    float drop = waist - p.y;
                    if (drop <= 0) continue;
                    // never the feet: the boots sit ahead of the ankle, outside the leg capsules, and were freed as cloth —
                    // the "feet blurring like jelly" the player saw. Nothing below mid-shin hangs free.
                    if (p.y < shinY || SegDist(p, footLb.position, toeL) < 0.14f * sc || SegDist(p, footRb.position, toeR) < 0.14f * sc) { footKept++; continue; }
                    float dLeg = float.MaxValue;
                    foreach (var (a, b, r) in legs) dLeg = Mathf.Min(dLeg, SegDist(p, a.position, b.position) - r * sc);
                    float free = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f * sc, 0.08f * sc, dLeg));
                    float d = Mathf.Min(drop * 0.4f, 0.3f * sc) * free;
                    if (d > 0.01f * sc) { maxD[i] = d; n++; }
                }
                Object.Destroy(baked);
                if (footKept > 0) Debug.Log($"[cloth] {rig.mx.slug}/{smr.name}: {n} vertices hang free, {footKept} feet and lower-leg vertices kept skinned");
                if (n < (robed ? 40 : 25)) continue;

                var cloth = smr.gameObject.AddComponent<Cloth>();
                var cv = cloth.vertices;
                // the cloth welds vertices that share a position (UV seams): map each one back to a mesh vertex
                var src = mesh.vertices;
                var map = new int[cv.Length];
                if (cv.Length == src.Length) for (int i = 0; i < map.Length; i++) map[i] = i;
                else
                {
                    var first = new Dictionary<Vector3, int>();
                    var order = new List<int>();
                    for (int i = 0; i < src.Length; i++) if (!first.ContainsKey(src[i])) { first[src[i]] = i; order.Add(i); }
                    if (order.Count != cv.Length) { Object.Destroy(cloth); Debug.Log($"[cloth] {rig.mx.slug}/{smr.name}: {cv.Length} cloth vs {order.Count} welded vertices, skipped"); continue; }
                    for (int i = 0; i < map.Length; i++) map[i] = order[i];
                }
                float toLocal = 1f / Mathf.Max(0.0001f, smr.transform.lossyScale.x);
                var co = new ClothSkinningCoefficient[cv.Length];
                for (int i = 0; i < co.Length; i++) co[i] = new ClothSkinningCoefficient { maxDistance = maxD[map[i]] * toLocal, collisionSphereDistance = 0f };
                cloth.coefficients = co;
                cloth.capsuleColliders = caps.ToArray();
                cloth.stretchingStiffness = 0.95f;
                cloth.bendingStiffness = 0.35f;
                cloth.damping = 0.25f;
                cloth.friction = 0.5f;
                cloth.useGravity = true;
                // robes and hair trail behind a run and swing out on a turn
                cloth.worldVelocityScale = 0.6f;
                cloth.worldAccelerationScale = 0.9f;
                cloth.sleepThreshold = 0.05f;
                all.Add(cloth);
                if (!wind) { wind = new GameObject("ClothWind").AddComponent<Wind>(); Object.DontDestroyOnLoad(wind.gameObject); }
                freed += n;
            }
            return freed;
        }

        static Wind wind;

        /// <summary>
        /// Wind on every cloth: gusting from one slowly turning direction, strong on the mountain pass, steady in
        /// the open, a faint draught indoors.
        /// </summary>
        class Wind : MonoBehaviour
        {
            float t;
            void Update()
            {
                t += Time.deltaTime;
                var bi = Sky.current;
                float str = bi == null ? 1f : bi.look == Area.Frostpeak ? 9f : bi.outdoor ? 3.5f : 1.1f;
                float yaw = 40f + Mathf.Sin(t * 0.05f) * 50f;
                var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                float gust = 0.5f + 0.5f * Mathf.PerlinNoise(t * 0.35f, 0.7f);
                var ext = dir * str * gust;
                var rnd = new Vector3(str, str * 0.3f, str) * 0.6f;
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    var c = all[i];
                    if (!c) { all.RemoveAt(i); continue; }
                    c.externalAcceleration = ext;
                    c.randomAcceleration = rnd;
                }
            }
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }
    }
}
