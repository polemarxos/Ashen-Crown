using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AshenCrown
{
    /// <summary>Mesh builder with world-space UVs (uvScale metres per texture repeat) and tangents.</summary>
    public class MeshB
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector4> tan = new List<Vector4>();
        readonly List<int> t = new List<int>();
        public float uvScale = 2.5f;

        public int Count => v.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            // a b c d counter-clockwise seen from the front
            var normal = Vector3.Cross(b - a, d - a).normalized;
            if (normal.sqrMagnitude < 0.5f) return;
            int i = v.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                v.Add(p); n.Add(normal); uv.Add(UV(p, normal));
                tan.Add(Tangent(normal));
            }
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        Vector2 UV(Vector3 p, Vector3 nrm)
        {
            var an = new Vector3(Mathf.Abs(nrm.x), Mathf.Abs(nrm.y), Mathf.Abs(nrm.z));
            Vector2 r;
            if (an.y >= an.x && an.y >= an.z) r = new Vector2(p.x, p.z);
            else if (an.x >= an.z) r = new Vector2(nrm.x > 0 ? p.z : -p.z, p.y);
            else r = new Vector2(nrm.z > 0 ? -p.x : p.x, p.y);
            return r / uvScale;
        }

        static Vector4 Tangent(Vector3 nrm)
        {
            var an = new Vector3(Mathf.Abs(nrm.x), Mathf.Abs(nrm.y), Mathf.Abs(nrm.z));
            if (an.y >= an.x && an.y >= an.z) return new Vector4(1, 0, 0, nrm.y > 0 ? -1 : 1);
            if (an.x >= an.z) return new Vector4(0, 0, nrm.x > 0 ? 1 : -1, -1);
            return new Vector4(nrm.z > 0 ? -1 : 1, 0, 0, -1);
        }

        /// <summary>Axis-aligned box; skip = faces to leave out (bit 0 bottom, 1 top).</summary>
        public void Box(Vector3 min, Vector3 max, bool bottom = false, bool top = true)
        {
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++) p[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            // -z face
            Quad(p[0], p[2], p[3], p[1]);
            // +z
            Quad(p[5], p[7], p[6], p[4]);
            // -x
            Quad(p[4], p[6], p[2], p[0]);
            // +x
            Quad(p[1], p[3], p[7], p[5]);
            if (top) Quad(p[2], p[6], p[7], p[3]);
            if (bottom) Quad(p[0], p[1], p[5], p[4]);
        }

        /// <summary>Horizontal rectangle at height y facing up (or down).</summary>
        public void Plane(Rect r, float y, bool up)
        {
            var a = new Vector3(r.xMin, y, r.yMin); var b = new Vector3(r.xMax, y, r.yMin);
            var c = new Vector3(r.xMax, y, r.yMax); var d = new Vector3(r.xMin, y, r.yMax);
            if (up) Quad(a, d, c, b); else Quad(a, b, c, d);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTangents(tan); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public static GameObject Make(string name, Mesh mesh, Material mat, Transform parent, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Groups geometry per material then emits one renderer per material.</summary>
    public class MeshSet
    {
        readonly Dictionary<Material, MeshB> parts = new Dictionary<Material, MeshB>();
        public MeshB this[Material m] { get { if (!parts.TryGetValue(m, out var b)) parts[m] = b = new MeshB(); return b; } }
        public void Emit(Transform parent, string name)
        {
            foreach (var kv in parts) if (kv.Value.Count > 0) MeshB.Make(name + "_" + kv.Key.name, kv.Value.ToMesh(name), kv.Key, parent);
        }
    }
}
