using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Snow-laden firs for the mountain pass: a thin trunk and tiers of drooping, ragged needle cones, each tier
    /// with a cap of snow on its upper face. Three meshes (trunk, needles, snow) so each gets its own material.
    /// 1 unit tall; the instancer scales them to 6-13 m.
    /// </summary>
    public static class ProcFir
    {
        const int Ring = 14;

        public static (Mesh trunk, Mesh needles, Mesh snow) Build(int seed)
        {
            var rng = new System.Random(seed * 4481 + 7);
            float R() => (float)rng.NextDouble();
            var lean = new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.05f;

            // trunk: a tapering column up to the tip
            var tv = new List<Vector3>(); var tn = new List<Vector3>(); var tu = new List<Vector2>(); var tt = new List<int>();
            const int sides = 7;
            for (int i = 0; i <= 6; i++)
            {
                float h = i / 6f;
                float r = Mathf.Lerp(0.03f, 0.004f, h) + (h < 0.05f ? (0.05f - h) * 0.4f : 0f);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    tv.Add(new Vector3(0, h, 0) + lean * h + d * r); tn.Add(d); tu.Add(new Vector2(s / (float)sides, h * 6f));
                }
            }
            for (int i = 0; i < 6; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * (sides + 1) + s, b = a + sides + 1;
                    tt.Add(a); tt.Add(b); tt.Add(a + 1); tt.Add(a + 1); tt.Add(b); tt.Add(b + 1);
                }

            // needle tiers from low on the trunk to the tip, each a drooping, ragged cone; snow sits on the upper part
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<int>();
            var sv = new List<Vector3>(); var sn = new List<Vector3>(); var su = new List<Vector2>(); var st = new List<int>();
            int tiers = 6 + rng.Next(3);
            float bottom = 0.12f + R() * 0.08f;
            for (int k = 0; k < tiers; k++)
            {
                float f = k / (float)(tiers - 1);                    // 0 lowest .. 1 top
                float y = Mathf.Lerp(bottom, 0.86f, f);
                float rad = Mathf.Lerp(0.3f, 0.06f, Mathf.Pow(f, 0.85f)) * (0.9f + R() * 0.2f);
                float height = Mathf.Lerp(0.22f, 0.16f, f);
                float droop = rad * 0.35f;
                var apex = new Vector3(0, y + height, 0) + lean * (y + height);
                var centre = new Vector3(0, y, 0) + lean * y;
                // the ragged rim: every other point pulled in, each a little up or down
                var rim = new Vector3[Ring];
                float spin = R() * Mathf.PI * 2;
                for (int s = 0; s < Ring; s++)
                {
                    float a = spin + s / (float)Ring * Mathf.PI * 2;
                    float r = rad * (s % 2 == 0 ? 1f : 0.72f) * (0.88f + R() * 0.24f);
                    rim[s] = centre + new Vector3(Mathf.Cos(a) * r, -droop * (s % 2 == 0 ? 1f : 0.6f) + (R() - 0.5f) * 0.02f, Mathf.Sin(a) * r);
                }
                Cone(nv, nn, nu, nt, apex, rim, 0f);
                // snow: the same cone over its upper 60%, lifted a hair, a few gaps where it slid off
                var srim = new Vector3[Ring];
                for (int s = 0; s < Ring; s++) srim[s] = Vector3.Lerp(apex, rim[s], s % 5 == 2 ? 0.35f : 0.62f) + Vector3.up * 0.006f;
                Cone(sv, sn, su, st, apex + Vector3.up * 0.008f, srim, 0f);
                // the underside, so the cone reads from below and from the edge
                var under = new Vector3[Ring];
                for (int s = 0; s < Ring; s++) under[Ring - 1 - s] = rim[s];
                Cone(nv, nn, nu, nt, centre + Vector3.down * droop * 0.3f, under, 1f);
            }
            return (Make("firtrunk" + seed, tv, tn, tu, tt), Make("firneedles" + seed, nv, nn, nu, nt), Make("firsnow" + seed, sv, sn, su, st));
        }

        static void Cone(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 apex, Vector3[] rim, float _)   // _ > 0: an underside (normals down)
        {
            for (int s = 0; s < rim.Length; s++)
            {
                var a = rim[s]; var b = rim[(s + 1) % rim.Length];
                var nrm = Vector3.Cross(b - apex, a - apex).normalized;
                int i0 = v.Count;
                v.Add(apex); v.Add(a); v.Add(b);
                // softened normals: half the facet, half straight out from the axis
                float uy = _ > 0 ? -0.4f : 0.4f;
                var outA = new Vector3(a.x - apex.x, uy, a.z - apex.z).normalized;
                var outB = new Vector3(b.x - apex.x, uy, b.z - apex.z).normalized;
                n.Add(_ > 0 ? Vector3.down : Vector3.up); n.Add((nrm + outA).normalized); n.Add((nrm + outB).normalized);
                uv.Add(new Vector2(0.5f, 1)); uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0));
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 1);
            }
        }

        static Mesh Make(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
