using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Standing dead trees built from tapered, bent tubes with the dead-trunk bark texture (the Poly Haven trunks
    /// are fallen logs). 1 unit tall; the instancer scales them to 6-13 m.
    /// </summary>
    public static class ProcTree
    {
        const int Sides = 8;

        public static Mesh Build(int seed)
        {
            var rng = new System.Random(seed * 7919 + 13);
            float R() => (float)rng.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();

            // trunk: a gently leaning, bending column with a root flare
            var lean = new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.12f;
            var bend = new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.1f;
            var pts = new List<Vector3>(); var rad = new List<float>();
            int segs = 12;
            for (int i = 0; i <= segs; i++)
            {
                float h = i / (float)segs;
                pts.Add(new Vector3(0, h, 0) + lean * h + bend * Mathf.Sin(h * Mathf.PI));
                float r = Mathf.Lerp(0.034f, 0.005f, Mathf.Pow(h, 0.8f));
                if (h < 0.06f) r += (0.06f - h) * 0.45f;           // root flare
                rad.Add(r * (0.9f + R() * 0.2f));
            }
            Tube(v, n, uv, t, pts, rad);

            // branches: a few bare, upward-reaching limbs with a smaller fork
            int nb = 3 + rng.Next(4);
            for (int b = 0; b < nb; b++)
            {
                float h = 0.42f + R() * 0.45f;
                int k = Mathf.Clamp(Mathf.RoundToInt(h * segs), 1, segs - 1);
                var start = pts[k];
                float a = R() * Mathf.PI * 2;
                var dir = (new Vector3(Mathf.Cos(a), 0.8f + R() * 0.8f, Mathf.Sin(a))).normalized;
                float len = (0.16f + R() * 0.22f) * (1.2f - h);
                float r0 = rad[k] * 0.55f;
                Limb(v, n, uv, t, start, dir, len, r0, R);
                if (R() < 0.6f)
                {
                    var mid = start + dir * len * 0.55f;
                    var d2 = (dir + new Vector3(R() - 0.5f, 0.3f, R() - 0.5f)).normalized;
                    Limb(v, n, uv, t, mid, d2, len * 0.5f, r0 * 0.5f, R);
                }
            }
            var m = new Mesh { name = "deadtree" + seed };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        static void Limb(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 start, Vector3 dir, float len, float r0, System.Func<float> R)
        {
            var pts = new List<Vector3>(); var rad = new List<float>();
            var droop = new Vector3(R() - 0.5f, -0.25f, R() - 0.5f) * len * 0.4f;
            for (int i = 0; i <= 5; i++)
            {
                float s = i / 5f;
                pts.Add(start + dir * len * s + droop * s * s);
                rad.Add(Mathf.Lerp(r0, r0 * 0.12f, s));
            }
            Tube(v, n, uv, t, pts, rad);
        }

        static void Tube(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, List<Vector3> pts, List<float> rad)
        {
            int baseIdx = v.Count;
            float along = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var fwd = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                var side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                var up = Vector3.Cross(side, fwd);
                if (i > 0) along += (pts[i] - pts[i - 1]).magnitude;
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2;
                    var dirv = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(pts[i] + dirv * rad[i]);
                    n.Add(dirv);
                    uv.Add(new Vector2(s / (float)Sides * 1.5f, along * 6f));
                }
            }
            int ring = Sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = baseIdx + i * ring + s, b = a + ring;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
        }
    }
}
