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
            "KachujinGRosales", "DemonTWiezzorek", "CastleGuard02", "EveByJGonzales",
        };

        public static int Add(CharacterRig rig)
        {
            if (rig.mx == null || !Robed.Contains(rig.mx.slug)) return 0;
            var pelvis = rig.Bone("pelvis");
            var legs = new[] { (rig.Bone("thigh_l"), rig.Bone("calf_l"), 0.10f), (rig.Bone("calf_l"), rig.Bone("foot_l"), 0.075f),
                               (rig.Bone("thigh_r"), rig.Bone("calf_r"), 0.10f), (rig.Bone("calf_r"), rig.Bone("foot_r"), 0.075f) };
            if (!pelvis) return 0;
            foreach (var l in legs) if (!l.Item1 || !l.Item2) return 0;
            float sc = rig.transform.lossyScale.y;
            float waist = pelvis.position.y + 0.04f * sc;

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
                int n = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    var p = toWorld.MultiplyPoint3x4(v[i]);
                    float drop = waist - p.y;
                    if (drop <= 0) continue;
                    float dLeg = float.MaxValue;
                    foreach (var (a, b, r) in legs) dLeg = Mathf.Min(dLeg, SegDist(p, a.position, b.position) - r * sc);
                    float free = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f * sc, 0.08f * sc, dLeg));
                    float d = Mathf.Min(drop * 0.4f, 0.3f * sc) * free;
                    if (d > 0.01f * sc) { maxD[i] = d; n++; }
                }
                Object.Destroy(baked);
                if (n < 40) continue;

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
                cloth.worldVelocityScale = 0.45f;
                cloth.worldAccelerationScale = 0.7f;
                cloth.sleepThreshold = 0.05f;
                freed += n;
            }
            return freed;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }
    }
}
