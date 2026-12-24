using UnityEngine;
using UnityEngine.Rendering;

namespace AshenCrown
{
    /// <summary>
    /// What makes each Act II area its own place on top of the Act I look it is built from: the Citadel burns
    /// (rubble fires, fallen walls, charred beams, soot), the Wastes hold the bones of giants and broken columns in
    /// grey drifts, the Undercroft stands in black water, the Throne of Embers glows through its cracked floor.
    /// Everything stays near the walls so the fighting ground is clear (the walk grid knows nothing of these).
    /// </summary>
    public partial class CastleView
    {
        void Act2Room(Room r, Transform root, System.Random rng)
        {
            switch (biome.id)
            {
                case Area.Citadel: BurningRuins(r, root, rng); break;
                case Area.Wastes: GiantBones(r, root, rng); break;
                case Area.Undercroft: Flood(r, root, rng); break;
                case Area.EmberThrone: EmberCracks(r, root, rng); break;
            }
        }

        /// <summary>A spot along the room's edge (inset from the wall), away from doors.</summary>
        bool EdgeSpot(Room r, System.Random rng, float inset, out Vector3 p)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                int side = rng.Next(4);
                float t = 0.15f + (float)rng.NextDouble() * 0.7f;
                float x = side < 2 ? Mathf.Lerp(r.rect.xMin, r.rect.xMax, t) : side == 2 ? r.rect.xMin + inset : r.rect.xMax - inset;
                float z = side >= 2 ? Mathf.Lerp(r.rect.yMin, r.rect.yMax, t) : side == 0 ? r.rect.yMin + inset : r.rect.yMax - inset;
                p = new Vector3(x, 0, z);
                if (!Near(r, p, 3f)) return true;
            }
            p = default; return false;
        }

        // ------------------------------------------------------------ the Burning Citadel

        void BurningRuins(Room r, Transform root, System.Random rng)
        {
            if (r.type == RoomType.Start) return;
            var brick = Art.Mat(biome.wall);
            var charred = Art.Color(new Color(0.09f, 0.075f, 0.065f), 0.15f);
            int fires = 2 + rng.Next(2);
            for (int i = 0; i < fires; i++)
            {
                if (!EdgeSpot(r, rng, 2.2f, out var p)) continue;
                // a heap of broken masonry with a fire in it
                var heap = new GameObject("RubbleFire").transform; heap.SetParent(root, false); heap.position = p;
                int n = 6 + rng.Next(6);
                for (int k = 0; k < n; k++)
                {
                    float s = 0.25f + (float)rng.NextDouble() * 0.45f;
                    var b = Prim(PrimitiveType.Cube, heap, new Vector3(((float)rng.NextDouble() - 0.5f) * 1.6f, s * 0.3f, ((float)rng.NextDouble() - 0.5f) * 1.6f), new Vector3(s * 1.4f, s, s), k % 3 == 0 ? charred : brick);
                    b.localRotation = Quaternion.Euler(rng.Next(-25, 25), rng.Next(360), rng.Next(-25, 25));
                }
                Fx.Flame(heap, Vector3.up * 0.35f, 0.85f + (float)rng.NextDouble() * 0.4f);
                Fx.Embers(heap, Vector3.up * 0.8f, 0.6f, new Color(1f, 0.5f, 0.15f));
                var l = new GameObject("FireLight").AddComponent<Light>();
                l.transform.SetParent(heap, false); l.transform.localPosition = Vector3.up * 1.0f;
                l.type = LightType.Point; l.color = new Color(1f, 0.52f, 0.22f); l.range = 7f; l.intensity = 1.8f; l.shadows = LightShadows.None;
                l.gameObject.AddComponent<Flicker>();
                Sfx.Loop("loop_fire", heap, Vector3.up * 0.5f, 0.35f, 1.5f, 10f);
                Dressing.GroundDecal(root, p + Vector3.up * 0.012f, 3.2f, rng.Next(360), "soot", new Color(1, 1, 1, 0.85f));
            }
            // a fallen slab of wall, half sunk, and a charred roof beam leaning on it
            if (EdgeSpot(r, rng, 2.5f, out var w))
            {
                var slab = Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(3.2f + (float)rng.NextDouble(), 1.5f, 0.75f), brick);
                slab.position = w + Vector3.up * 0.35f;
                slab.rotation = Quaternion.Euler(rng.Next(-12, 12), rng.Next(360), 8 + rng.Next(12));
                var beam = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.22f, 1.6f, 0.22f), charred);
                beam.position = w + new Vector3(0.9f, 0.9f, 0.4f);
                beam.rotation = Quaternion.Euler(55 + rng.Next(15), rng.Next(360), 0);
            }
            for (int i = 0; i < 3; i++)
            {
                var cp = new Vector3(r.rect.xMin + 3 + (float)rng.NextDouble() * (r.rect.width - 6), 0.013f, r.rect.yMin + 3 + (float)rng.NextDouble() * (r.rect.height - 6));
                Dressing.GroundDecal(root, cp, 2f + (float)rng.NextDouble() * 2.5f, rng.Next(360), "soot", new Color(1, 1, 1, 0.6f));
            }
        }

        // ------------------------------------------------------------ the Ashfall Wastes

        static Material boneMat;
        static Material GiantBone => boneMat ? boneMat : boneMat = Art.Tex("rock_wall_08", new Color(0.86f, 0.82f, 0.72f), 0.6f);

        void GiantBones(Room r, Transform root, System.Random rng)
        {
            if (r.type == RoomType.Start) return;
            // a giant's ribcage, half buried in the ash along one side of the room
            if (rng.NextDouble() < 0.7 && EdgeSpot(r, rng, 3.2f, out var p))
            {
                var t = new GameObject("GiantRibs").transform; t.SetParent(root, false); t.position = p;
                t.rotation = Quaternion.Euler(0, rng.Next(360), 0);
                float scale = 0.8f + (float)rng.NextDouble() * 0.5f;
                int pairs = 5 + rng.Next(2);
                for (int i = 0; i < pairs; i++)
                {
                    float z = (i - pairs / 2f) * 1.1f * scale;
                    // vertebra
                    var v = Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.15f * scale, z), new Vector3(0.7f, 0.5f, 0.6f) * scale, GiantBone);
                    v.localRotation = Quaternion.Euler(rng.Next(-10, 10), rng.Next(-10, 10), 0);
                    float h = (2.6f + 0.5f * Mathf.Sin(i / (float)(pairs - 1) * Mathf.PI)) * scale;   // tallest in the middle
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (rng.NextDouble() < 0.15) continue;   // some ribs broke off long ago
                        const int segs = 6;
                        Vector3 prev = new Vector3(0, 0.15f * scale, z);
                        for (int s = 1; s <= segs; s++)
                        {
                            float a = s / (float)segs * Mathf.PI * 0.78f;
                            var next = new Vector3(side * Mathf.Sin(a) * 1.6f * scale, Mathf.Sin(a * 0.9f) * h - (s == segs ? 0.4f : 0f), z + s * 0.05f);
                            var mid = (prev + next) * 0.5f; var d = next - prev;
                            var seg = Prim(PrimitiveType.Cylinder, t, mid, new Vector3(0.16f * scale * (1f - s * 0.08f), d.magnitude * 0.5f, 0.16f * scale * (1f - s * 0.08f)), GiantBone);
                            seg.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
                            prev = next;
                        }
                    }
                }
                t.position = p - Vector3.up * 0.25f * scale;   // sunk into the drift
                Dressing.GroundDecal(root, p + Vector3.up * 0.012f, 6f * scale, rng.Next(360), "soot", new Color(0.7f, 0.68f, 0.64f, 0.7f));
            }
            // broken columns of something that stood here before the ash
            int cols = rng.Next(3);
            var stone = Art.Mat("T_old_stone_wall");
            for (int i = 0; i < cols; i++)
            {
                if (!EdgeSpot(r, rng, 2f, out var c)) continue;
                float h = 1.2f + (float)rng.NextDouble() * 2.2f;
                var col = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.7f, h * 0.5f, 0.7f), stone);
                col.position = c + Vector3.up * (h * 0.5f - 0.3f);
                col.rotation = Quaternion.Euler(rng.Next(-8, 8), 0, rng.Next(-8, 8));
                if (rng.NextDouble() < 0.5)
                {
                    var top = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.7f, 0.9f, 0.7f), stone);
                    top.position = c + new Vector3(1.4f, 0.3f, 0.3f);
                    top.rotation = Quaternion.Euler(90, rng.Next(360), 0);
                }
            }
            if (rng.NextDouble() < 0.6 && EdgeSpot(r, rng, 1.8f, out var bp)) BonePile(root, bp, rng, 1.4f);
        }

        // ------------------------------------------------------------ the Sunken Undercroft

        void Flood(Room r, Transform root, System.Random rng)
        {
            if (r.type == RoomType.Start) return;
            var m = WaterMat(new Color(0.01f, 0.018f, 0.02f, 0.93f), 1f);
            if (!m) return;
            // black water lying across much of the floor, deeper toward the walls
            int n = 2 + rng.Next(2);
            for (int i = 0; i < n; i++)
            {
                var p = r.Center + new Vector3(((float)rng.NextDouble() - 0.5f) * (r.rect.width - 6), 0, ((float)rng.NextDouble() - 0.5f) * (r.rect.height - 6));
                float s = 7f + (float)rng.NextDouble() * 5f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Floodwater";
                q.transform.SetParent(root, false);
                q.transform.position = new Vector3(p.x, 0.035f + i * 0.002f, p.z);
                q.transform.rotation = Quaternion.Euler(90, rng.Next(360), 0);
                q.transform.localScale = new Vector3(s, s * 0.8f, 1);
                var rr = q.GetComponent<Renderer>(); rr.sharedMaterial = m; rr.shadowCastingMode = ShadowCastingMode.Off;
                WorldLife.shallows.Add((q.transform.position, s * 0.36f));
                Decals.Puddles.Add((q.transform.position, s * 0.36f));
            }
            // slime and damp up the walls
            for (int i = 0; i < 3; i++)
                if (EdgeSpot(r, rng, 0.4f, out var sp)) Dressing.GroundDecal(root, sp + Vector3.up * 0.04f, 2.5f, rng.Next(360), "soot", new Color(0.35f, 0.5f, 0.4f, 0.6f));
        }

        // ------------------------------------------------------------ the Throne of Embers

        void EmberCracks(Room r, Transform root, System.Random rng)
        {
            if (r.type == RoomType.Start) return;
            // the floor is cracking open: the fire under it shows through
            int n = 3 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                var cp = new Vector3(r.rect.xMin + 3 + (float)rng.NextDouble() * (r.rect.width - 6), 0.014f, r.rect.yMin + 3 + (float)rng.NextDouble() * (r.rect.height - 6));
                Dressing.GroundDecal(root, cp, 2.5f + (float)rng.NextDouble() * 2.5f, rng.Next(360), "road_cracks", new Color(1f, 0.45f, 0.15f, 0.95f));
                if (i % 2 == 0)
                {
                    var l = new GameObject("CrackGlow").AddComponent<Light>();
                    l.transform.SetParent(root, false); l.transform.position = cp + Vector3.up * 0.4f;
                    l.type = LightType.Point; l.color = new Color(1f, 0.4f, 0.1f); l.range = 3.5f; l.intensity = 1.1f; l.shadows = LightShadows.None;
                }
            }
        }
    }
}
