using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The shaped rooms CastleGen.Shapes plans: masonry that walls in a corner or two (L-shaped halls), and chasms
    /// across the floor with one stone bridge over them. Heroes are kept out of the pit by invisible barriers;
    /// enemies by the walk grid. Things that fall (bodies, shards) drop into the dark.
    /// </summary>
    public partial class CastleView
    {
        /// <summary>The floor of a room with a chasm: everything but the pit, plus the bridge. False = plain floor.</summary>
        bool ShapedFloor(MeshSet set, Material fm, Room r)
        {
            if (r.chasm.width <= 0) return false;
            var R = r.rect; var C = r.chasm;
            float[] xs = { R.xMin, C.xMin, C.xMax, R.xMax }, zs = { R.yMin, C.yMin, C.yMax, R.yMax };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (i == 1 && j == 1) continue;   // the pit
                    var cell = Rect.MinMaxRect(xs[i], zs[j], xs[i + 1], zs[j + 1]);
                    if (cell.width < 0.01f || cell.height < 0.01f) continue;
                    set[fm].Plane(cell, 0, true);
                    // the outer cells reach a metre under the walls, as the plain floor's collider does
                    var col = Rect.MinMaxRect(i == 0 ? xs[0] - 1 : xs[i], j == 0 ? zs[0] - 1 : zs[j], i == 2 ? xs[3] + 1 : xs[i + 1], j == 2 ? zs[3] + 1 : zs[j + 1]);
                    Collider(new Vector3(col.center.x, -0.5f, col.center.y), new Vector3(col.width, 1f, col.height));
                }
            return true;
        }

        void RoomShapes(MeshSet set, Material wall, Material trim, Room r)
        {
            // ---- walled-in corners
            foreach (var b in r.blocks)
            {
                var min = new Vector3(b.xMin, 0, b.yMin); var max = new Vector3(b.xMax, r.height, b.yMax);
                set[wall].Box(min, max, false, false);
                Collider((min + max) / 2, max - min);
                // a plinth along the faces that look into the room, and a torch on each
                bool openX = b.xMin > r.rect.xMin + 0.1f, openXr = b.xMax < r.rect.xMax - 0.1f;   // which vertical faces are exposed
                bool openZ = b.yMin > r.rect.yMin + 0.1f, openZr = b.yMax < r.rect.yMax - 0.1f;
                float px0 = openX ? b.xMin - 0.18f : b.xMin, px1 = openXr ? b.xMax + 0.18f : b.xMax;
                float pz0 = openZ ? b.yMin - 0.18f : b.yMin, pz1 = openZr ? b.yMax + 0.18f : b.yMax;
                set[trim].Box(new Vector3(px0, 0, pz0), new Vector3(px1, 0.35f, pz1));
                set[trim].Box(new Vector3(px0, r.height - 0.6f, pz0), new Vector3(px1, r.height - 0.35f, pz1), true, false);   // a string course under the ceiling
                if (openX) Torch(new Vector3(b.xMin - 0.12f, 2.6f, b.center.y), Vector3.left);
                if (openXr) Torch(new Vector3(b.xMax + 0.12f, 2.6f, b.center.y), Vector3.right);
                if (openZ) Torch(new Vector3(b.center.x, 2.6f, b.yMin - 0.12f), Vector3.back);
                if (openZr) Torch(new Vector3(b.center.x, 2.6f, b.yMax + 0.12f), Vector3.forward);
            }

            if (r.chasm.width <= 0) return;
            var C = r.chasm; var B = r.bridge;
            bool fiery = biome.look == Area.Forge || biome.id == Area.EmberThrone;
            float depth = fiery ? 4.5f : 9f;
            var rock = Art.Tex("rock_wall_08", new Color(0.32f, 0.3f, 0.29f), 0.5f);
            // the pit's sides: slabs just outside the pit, their inner faces look into it
            set[rock].Box(new Vector3(C.xMin - 0.4f, -depth, C.yMin - 0.4f), new Vector3(C.xMax + 0.4f, -0.02f, C.yMin), false, false);
            set[rock].Box(new Vector3(C.xMin - 0.4f, -depth, C.yMax), new Vector3(C.xMax + 0.4f, -0.02f, C.yMax + 0.4f), false, false);
            set[rock].Box(new Vector3(C.xMin - 0.4f, -depth, C.yMin), new Vector3(C.xMin, -0.02f, C.yMax), false, false);
            set[rock].Box(new Vector3(C.xMax, -depth, C.yMin), new Vector3(C.xMax + 0.4f, -0.02f, C.yMax), false, false);
            // the bottom: lava in the forges, darkness everywhere else
            if (fiery)
            {
                set[Art.Lava(1.5f)].Plane(C, -depth, true);
                for (float u = 0.25f; u < 1f; u += 0.5f)
                {
                    var lp = new Vector3(Mathf.Lerp(C.xMin, C.xMax, u), -depth + 1.2f, C.center.y);
                    var ll = PointLight(transform, lp, new Color(1f, 0.38f, 0.1f), depth + 6f, 2.4f);
                    ll.gameObject.AddComponent<Flicker>();
                    Sfx.Loop("loop_lava", ll.transform, Vector3.zero, 0.3f, 2f, 12f);
                }
            }
            else
            {
                set[Art.Color(new Color(0.01f, 0.01f, 0.012f), 0f)].Plane(C, -depth, true);
                var mist = Fx.Smoke(transform, new Vector3(C.center.x, -depth * 0.6f, C.center.y), Mathf.Min(C.width, C.height) * 0.5f);
                if (mist) { var m = mist.main; m.startColor = new Color(0.05f, 0.05f, 0.06f, 0.6f); }
            }
            // a worn kerb around the edge (not across the bridge ends)
            bool alongZ = B.height > B.width;
            void Kerb(Vector3 a, Vector3 b) { if ((b - a).x > 0.05f || (b - a).z > 0.05f) set[trim].Box(a, b); }
            if (alongZ)
            {
                Kerb(new Vector3(C.xMin - 0.3f, 0, C.yMin - 0.3f), new Vector3(B.xMin, 0.14f, C.yMin));
                Kerb(new Vector3(B.xMax, 0, C.yMin - 0.3f), new Vector3(C.xMax + 0.3f, 0.14f, C.yMin));
                Kerb(new Vector3(C.xMin - 0.3f, 0, C.yMax), new Vector3(B.xMin, 0.14f, C.yMax + 0.3f));
                Kerb(new Vector3(B.xMax, 0, C.yMax), new Vector3(C.xMax + 0.3f, 0.14f, C.yMax + 0.3f));
                Kerb(new Vector3(C.xMin - 0.3f, 0, C.yMin), new Vector3(C.xMin, 0.14f, C.yMax));
                Kerb(new Vector3(C.xMax, 0, C.yMin), new Vector3(C.xMax + 0.3f, 0.14f, C.yMax));
            }
            else
            {
                Kerb(new Vector3(C.xMin - 0.3f, 0, C.yMin - 0.3f), new Vector3(C.xMin, 0.14f, B.yMin));
                Kerb(new Vector3(C.xMin - 0.3f, 0, B.yMax), new Vector3(C.xMin, 0.14f, C.yMax + 0.3f));
                Kerb(new Vector3(C.xMax, 0, C.yMin - 0.3f), new Vector3(C.xMax + 0.3f, 0.14f, B.yMin));
                Kerb(new Vector3(C.xMax, 0, B.yMax), new Vector3(C.xMax + 0.3f, 0.14f, C.yMax + 0.3f));
                Kerb(new Vector3(C.xMin, 0, C.yMin - 0.3f), new Vector3(C.xMax, 0.14f, C.yMin));
                Kerb(new Vector3(C.xMin, 0, C.yMax), new Vector3(C.xMax, 0.14f, C.yMax + 0.3f));
            }
            // the bridge: a thick stone span with low parapets
            var bridgeTop = Art.Mat(biome.look == Area.Castle ? "T_mixed_stone_tiles" : biome.path ?? biome.floor);
            set[bridgeTop].Plane(B, 0, true);
            set[trim].Box(new Vector3(B.xMin, -1.1f, B.yMin), new Vector3(B.xMax, -0.01f, B.yMax), true, false);
            Collider(new Vector3(B.center.x, -0.5f, B.center.y), new Vector3(B.width, 1f, B.height));
            if (alongZ)
            {
                foreach (var x in new[] { B.xMin, B.xMax - 0.22f })
                {
                    set[trim].Box(new Vector3(x, 0, B.yMin), new Vector3(x + 0.22f, 0.55f, B.yMax));
                    Collider(new Vector3(x + 0.11f, 0.3f, B.center.y), new Vector3(0.22f, 0.6f, B.height));
                }
            }
            else
            {
                foreach (var z in new[] { B.yMin, B.yMax - 0.22f })
                {
                    set[trim].Box(new Vector3(B.xMin, 0, z), new Vector3(B.xMax, 0.55f, z + 0.22f));
                    Collider(new Vector3(B.center.x, 0.3f, z + 0.11f), new Vector3(B.width, 0.6f, 0.22f));
                }
            }
            // invisible barriers over the open pit (heroes only)
            barrierLayer = true;
            Rect a1, a2;
            if (alongZ) { a1 = Rect.MinMaxRect(C.xMin, C.yMin, B.xMin, C.yMax); a2 = Rect.MinMaxRect(B.xMax, C.yMin, C.xMax, C.yMax); }
            else { a1 = Rect.MinMaxRect(C.xMin, C.yMin, C.xMax, B.yMin); a2 = Rect.MinMaxRect(C.xMin, B.yMax, C.xMax, C.yMax); }
            foreach (var a in new[] { a1, a2 })
                if (a.width > 0.05f && a.height > 0.05f) Collider(new Vector3(a.center.x, 1.5f, a.center.y), new Vector3(a.width, 3f, a.height));
            barrierLayer = false;
        }

        /// <summary>After a shaped room is dressed: nothing left standing inside the masonry or hanging over the pit.</summary>
        void ClearSolid(Transform root, Room r)
        {
            if (r.blocks.Count == 0 && r.chasm.width <= 0) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var t = root.GetChild(i);
                var p = t.position;
                if (p.y > 2.5f) continue;   // lights and chandeliers up high stay
                if (r.Solid(p, 0.35f)) Destroy(t.gameObject);
            }
        }
    }
}
