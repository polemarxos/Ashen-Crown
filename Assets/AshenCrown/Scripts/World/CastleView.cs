using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Builds the 3D castle for a layout: walls, floors, ceilings, pillars, gates, torches and props.</summary>
    public class CastleView : MonoBehaviour
    {
        public Castle castle;
        public readonly Dictionary<int, List<Gate>> gates = new Dictionary<int, List<Gate>>();
        public readonly Dictionary<int, Transform> interactables = new Dictionary<int, Transform>();
        public readonly List<Light> roomLights = new List<Light>();

        const float Thick = 1f, DoorH = 4.2f, CorrH = 4.8f;

        public static CastleView Build(Castle c)
        {
            var go = new GameObject("Castle " + c.floor);
            var v = go.AddComponent<CastleView>();
            v.castle = c;
            v.Make();
            return v;
        }

        string WallTex => castle.floor switch { 0 => "T_castle_brick_07", 1 => "T_medieval_wall_01", _ => "T_castle_wall_slates" };

        void Make()
        {
            var set = new MeshSet();
            var wall = Art.Mat(WallTex);
            var corrWall = Art.Mat("T_medieval_wall_01");
            var floorM = Art.Mat("T_stone_tiles_02");
            var bossFloor = Art.Mat("T_mixed_stone_tiles");
            var ceil = Art.Mat("T_castle_wall_slates");
            var beam = Art.Mat("T_dark_wooden_planks");
            var rng = new System.Random(castle.seed + castle.floor * 31);

            foreach (var r in castle.rooms)
            {
                var fm = r.type == RoomType.Boss ? bossFloor : floorM;
                set[fm].Plane(r.rect, 0, true);
                Collider(new Vector3(r.rect.center.x, -0.5f, r.rect.center.y), new Vector3(r.rect.width + 2, 1f, r.rect.height + 2));
                set[ceil].Plane(r.rect, r.height, false);
                RoomWalls(set[wall], r);
                foreach (var p in r.pillars)
                {
                    var h = Castle.PillarHalf;
                    set[wall].Box(p + new Vector3(-h, 0, -h), p + new Vector3(h, r.height, h), false, false);
                    set[beam].Box(p + new Vector3(-h - 0.15f, 0, -h - 0.15f), p + new Vector3(h + 0.15f, 0.35f, h + 0.15f));
                    Collider(p + Vector3.up * r.height / 2, new Vector3(h * 2, r.height, h * 2));
                }
                // ceiling beams
                for (float x = r.rect.xMin + 4; x < r.rect.xMax - 2; x += 4.5f)
                    set[beam].Box(new Vector3(x - 0.25f, r.height - 0.55f, r.rect.yMin), new Vector3(x + 0.25f, r.height, r.rect.yMax), true, false);
                Dress(r, rng);
            }

            foreach (var c in castle.corridors)
            {
                set[floorM].Plane(c.rect, 0, true);
                Collider(new Vector3(c.rect.center.x, -0.5f, c.rect.center.y), new Vector3(c.rect.width, 1f, c.rect.height));
                // corridor parts stop at the room walls' outer faces (no coplanar faces = no z-fighting)
                var rr = c.alongX ? Rect.MinMaxRect(c.rect.xMin + Thick, c.rect.yMin, c.rect.xMax - Thick, c.rect.yMax)
                                  : Rect.MinMaxRect(c.rect.xMin, c.rect.yMin + Thick, c.rect.xMax, c.rect.yMax - Thick);
                set[ceil].Plane(rr, CorrH, false);
                if (c.alongX)
                {
                    WallBox(set[corrWall], new Vector3(rr.xMin, 0, rr.yMin - Thick), new Vector3(rr.xMax, CorrH, rr.yMin));
                    WallBox(set[corrWall], new Vector3(rr.xMin, 0, rr.yMax), new Vector3(rr.xMax, CorrH, rr.yMax + Thick));
                    for (float x = rr.xMin + 3; x < rr.xMax - 1; x += 7)
                        Torch(new Vector3(x, 2.6f, rr.yMin + 0.12f), Vector3.forward);
                }
                else
                {
                    WallBox(set[corrWall], new Vector3(rr.xMin - Thick, 0, rr.yMin), new Vector3(rr.xMin, CorrH, rr.yMax));
                    WallBox(set[corrWall], new Vector3(rr.xMax, 0, rr.yMin), new Vector3(rr.xMax + Thick, CorrH, rr.yMax));
                    for (float z = rr.yMin + 3; z < rr.yMax - 1; z += 7)
                        Torch(new Vector3(rr.xMin + 0.12f, 2.6f, z), Vector3.right);
                }
            }

            set.Emit(transform, "Castle");
        }

        void WallBox(MeshB b, Vector3 min, Vector3 max)
        {
            b.Box(min, max);
            Collider((min + max) / 2, max - min);
        }

        void Collider(Vector3 center, Vector3 size)
        {
            var go = new GameObject("col");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        void RoomWalls(MeshB b, Room r)
        {
            var rect = r.rect;
            float h = r.height;
            // four sides: list door openings along each
            Side(b, r, new Vector3(rect.xMin, 0, rect.yMin), new Vector3(rect.xMax, 0, rect.yMin), Vector3.back, h);
            Side(b, r, new Vector3(rect.xMin, 0, rect.yMax), new Vector3(rect.xMax, 0, rect.yMax), Vector3.forward, h);
            Side(b, r, new Vector3(rect.xMin, 0, rect.yMin), new Vector3(rect.xMin, 0, rect.yMax), Vector3.left, h);
            Side(b, r, new Vector3(rect.xMax, 0, rect.yMin), new Vector3(rect.xMax, 0, rect.yMax), Vector3.right, h);
        }

        void Side(MeshB b, Room r, Vector3 a, Vector3 c, Vector3 outward, float h)
        {
            bool alongX = Mathf.Abs(c.x - a.x) > 0.1f;
            float lo = alongX ? a.x : a.z, hi = alongX ? c.x : c.z;
            // walls along x run past the corners; walls along z fit between them
            if (alongX) { lo -= Thick; hi += Thick; }
            var cuts = new List<(float, float)>();
            foreach (var d in r.doors)
                if (Vector3.Dot(d.outward, outward) > 0.9f)
                {
                    float m = alongX ? d.pos.x : d.pos.z;
                    cuts.Add((m - Castle.CorridorWidth / 2, m + Castle.CorridorWidth / 2));
                }
            cuts.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            float cur = lo;
            Vector3 Pt(float s, float y, float off) => alongX
                ? new Vector3(s, y, a.z + outward.z * off)
                : new Vector3(a.x + outward.x * off, y, s);
            void Seg(float s0, float s1, float y0, float y1)
            {
                if (s1 - s0 < 0.01f) return;
                var p0 = Pt(s0, y0, 0); var p1 = Pt(s1, y1, Thick);
                WallBox(b, Vector3.Min(p0, p1), Vector3.Max(p0, p1));
            }
            foreach (var (c0, c1) in cuts)
            {
                Seg(cur, c0, 0, h);
                Seg(c0, c1, DoorH + 0.6f, h);         // lintel above the door
                cur = c1;
            }
            Seg(cur, hi, 0, h);

            // torches along this wall (inside face), skipping doors
            float len = hi - lo - 2 * Thick;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 7.5f));
            for (int i = 0; i < n; i++)
            {
                float s = lo + Thick + (i + 0.5f) * len / n;
                bool nearDoor = false;
                foreach (var (c0, c1) in cuts) if (s > c0 - 1.2f && s < c1 + 1.2f) nearDoor = true;
                if (nearDoor) continue;
                var pos = Pt(s, 2.8f, -0.12f);
                Torch(pos, -outward);
            }
        }

        void Torch(Vector3 pos, Vector3 facing)
        {
            var t = new GameObject("Torch").transform;
            t.SetParent(transform, false);
            t.position = pos;
            t.rotation = Quaternion.LookRotation(facing);
            var iron = Art.Color(new Color(0.08f, 0.07f, 0.06f), 0.4f, 0.8f);
            var wood = Art.Mat("T_dark_wooden_planks");
            Prim(PrimitiveType.Cube, t, new Vector3(0, -0.05f, 0.06f), new Vector3(0.08f, 0.32f, 0.12f), iron);
            var stick = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.08f, 0.2f), new Vector3(0.07f, 0.28f, 0.07f), wood);
            stick.localRotation = Quaternion.Euler(25, 0, 0);
            var flame = Fx.Flame(t, new Vector3(0, 0.42f, 0.3f), 0.55f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(t, false);
            light.transform.localPosition = new Vector3(0, 0.5f, 0.6f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.28f);
            light.range = 12f;
            light.intensity = 2.3f;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<Flicker>();
        }

        public static Transform Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        void Dress(Room r, System.Random rng)
        {
            var root = new GameObject("Room " + r.index + " " + r.type).transform;
            root.SetParent(transform, false);
            var c = r.Center;
            float hw = r.rect.width / 2, hd = r.rect.height / 2;

            // gates on fight rooms
            if (r.Fight)
            {
                var list = new List<Gate>();
                foreach (var d in r.doors)
                {
                    var gt = Art.Prop("large_iron_gate", DoorH + 0.4f, root, d.pos - d.outward * 0.5f, Quaternion.LookRotation(d.outward).eulerAngles.y);
                    var b = Art.Bounds(gt);
                    float wide = Mathf.Max(b.size.x, b.size.z);
                    if (wide > 0.1f) gt.transform.localScale = new Vector3(Castle.CorridorWidth / wide, 1, 1) * 1f;
                    var g = gt.AddComponent<Gate>();
                    var col = gt.AddComponent<BoxCollider>();
                    col.center = new Vector3(0, DoorH / 2, 0);
                    col.size = new Vector3(Castle.CorridorWidth * (wide > 0.1f ? wide / Castle.CorridorWidth : 1), DoorH, 0.5f);
                    g.Init(col);
                    list.Add(g);
                }
                gates[r.index] = list;
            }

            // corner clutter
            var corners = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
            foreach (var k in corners)
            {
                if (rng.NextDouble() < 0.25) continue;
                var p = c + new Vector3(k.x * (hw - 1.3f), 0, k.z * (hd - 1.3f));
                if (Near(r, p, 3f)) continue;
                double roll = rng.NextDouble();
                if (roll < 0.35) { Art.Prop("wine_barrel_01", 1.1f, root, p, rng.Next(360)); Art.Prop("wine_barrel_01", 1.1f, root, p + new Vector3(-k.x * 1.0f, 0, 0.2f), rng.Next(360)); }
                else if (roll < 0.6) { Art.Prop("wooden_crate_01", 0.62f, root, p, rng.Next(360)); Art.Prop("wooden_crate_01", 0.45f, root, p + Vector3.up * 0.62f, rng.Next(360)); }
                else if (roll < 0.8) Art.Prop("wooden_candlestick", 1.5f, root, p, 0);
                else { var yaw = k.x > 0 ? -90f : 90f; Art.Prop("wooden_bookshelf_worn", 2.4f, root, p + new Vector3(k.x * 0.5f, 0, 0), yaw); }
            }

            if (r.type != RoomType.Boss && r.type != RoomType.Combat && r.type != RoomType.Elite)
            {
                Art.Prop("Chandelier_01", 1.5f, root, c + Vector3.up * (r.height - 2.0f), rng.Next(90));
                var cl = PointLight(root, c + Vector3.up * (r.height - 2.4f), new Color(1f, 0.64f, 0.36f), 16, 1.7f);
                cl.gameObject.AddComponent<Flicker>();
            }
            switch (r.type)
            {
                case RoomType.Start:
                    Art.Prop("gothic_statue", 3.2f, root, c + new Vector3(0, 0, hd - 2f), 180);
                    break;
                case RoomType.Shrine:
                    {
                        var pit = Art.Prop("stone_fire_pit", 0.6f, root, c, 0);
                        Fx.Flame(pit.transform, new Vector3(0, 0.45f, 0), 1.6f, new Color(0.45f, 0.75f, 1f));
                        var l = PointLight(pit.transform, new Vector3(0, 1.4f, 0), new Color(0.5f, 0.75f, 1f), 14, 2.4f);
                        l.gameObject.AddComponent<Flicker>();
                        interactables[r.index] = pit.transform;
                        break;
                    }
                case RoomType.Treasure:
                    {
                        var chest = Art.Prop("treasure_chest", 0.9f, root, c, 180);
                        PointLight(chest.transform, new Vector3(0, 1.6f, 0), new Color(1f, 0.8f, 0.45f), 7, 1.6f);
                        interactables[r.index] = chest.transform;
                        break;
                    }
                case RoomType.Stairs:
                    {
                        var pit = Stairwell(root, c);
                        interactables[r.index] = pit;
                        Art.Prop("gothic_statue", 3.0f, root, c + new Vector3(-hw + 2f, 0, hd - 2f), 135);
                        Art.Prop("gothic_statue", 3.0f, root, c + new Vector3(hw - 2f, 0, hd - 2f), 225);
                        break;
                    }
                case RoomType.Boss:
                    {
                        var throne = new GameObject("Throne").transform;
                        throne.SetParent(root, false);
                        throne.position = c + new Vector3(0, 0, hd - 3.5f);
                        var tp = throne.position;
                        var mb = new MeshB();
                        mb.Box(tp + new Vector3(-3.5f, 0, -2f), tp + new Vector3(3.5f, 0.6f, 2f));
                        mb.Box(tp + new Vector3(-2.25f, 0.6f, -0.75f), tp + new Vector3(2.25f, 1.05f, 1.75f));
                        MeshB.Make("Dais", mb.ToMesh("dais"), Art.Mat("T_castle_brick_07"), transform);
                        Prim(PrimitiveType.Cube, throne, new Vector3(0, 3.0f, 1.4f), new Vector3(2.4f, 4f, 0.5f), Art.Color(new Color(0.06f, 0.05f, 0.05f), 0.5f, 0.6f));
                        Art.Prop("Chandelier_01", 2.4f, root, c + Vector3.up * (r.height - 2.6f), 0);
                        var chan = PointLight(root, c + Vector3.up * (r.height - 3f), new Color(1f, 0.6f, 0.3f), 26, 2.2f);
                        chan.shadows = LightShadows.Soft;
                        chan.gameObject.AddComponent<Flicker>();
                        foreach (var k in corners)
                        {
                            var p = c + new Vector3(k.x * (hw - 4.5f), 0, k.z * (hd - 4.5f));
                            var brazier = Art.Prop("stone_fire_pit", 0.6f, root, p, 0);
                            Fx.Flame(brazier.transform, new Vector3(0, 0.45f, 0), 1.3f);
                            PointLight(brazier.transform, new Vector3(0, 1.4f, 0), new Color(1f, 0.5f, 0.2f), 12, 1.8f).gameObject.AddComponent<Flicker>();
                        }
                        break;
                    }
                case RoomType.Elite:
                case RoomType.Combat:
                    {
                        Art.Prop("Chandelier_01", 1.8f, root, c + Vector3.up * (r.height - 2.2f), rng.Next(90));
                        var chan = PointLight(root, c + Vector3.up * (r.height - 2.6f), new Color(1f, 0.62f, 0.32f), 20, 2.0f);
                        chan.shadows = LightShadows.Soft;
                        chan.shadowStrength = 0.85f;
                        chan.gameObject.AddComponent<Flicker>();
                    }
                    break;
            }
        }

        bool Near(Room r, Vector3 p, float dist)
        {
            foreach (var d in r.doors) if ((d.pos - p).magnitude < dist + 2f) return true;
            return false;
        }

        Light PointLight(Transform parent, Vector3 pos, Color col, float range, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            if (parent == transform || parent.parent == transform) l.transform.position = pos;
            l.type = LightType.Point; l.color = col; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            roomLights.Add(l);
            return l;
        }

        Transform Stairwell(Transform root, Vector3 c)
        {
            var t = new GameObject("Stairwell").transform;
            t.SetParent(root, false);
            t.position = c;
            // low wall around a dark shaft with a glowing rune
            var mb = new MeshB();
            mb.Box(c + new Vector3(-2.85f, 0, -2.85f), c + new Vector3(2.85f, 0.9f, -2.35f));
            mb.Box(c + new Vector3(-2.85f, 0, 2.35f), c + new Vector3(2.85f, 0.9f, 2.85f));
            mb.Box(c + new Vector3(-2.85f, 0, -2.35f), c + new Vector3(-2.35f, 0.9f, 2.35f));
            mb.Box(c + new Vector3(2.35f, 0, -2.35f), c + new Vector3(2.85f, 0.9f, 2.35f));
            MeshB.Make("StairWall", mb.ToMesh("stairwall"), Art.Mat("T_castle_brick_07"), transform);
            // low wall: blocks walking, but cameras and bolts pass over it (Ignore Raycast layer)
            var low = new GameObject("StairCol");
            low.layer = 2;
            low.transform.SetParent(transform, false);
            low.transform.position = c + new Vector3(0, 0.45f, 0);
            low.AddComponent<BoxCollider>().size = new Vector3(5.7f, 0.9f, 5.7f);
            var hole = Prim(PrimitiveType.Cube, t, new Vector3(0, 0.02f, 0), new Vector3(4.7f, 0.04f, 4.7f), Art.Color(new Color(0.005f, 0.005f, 0.008f), 0f));
            var rune = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.06f, 0), new Vector3(3.2f, 0.005f, 3.2f), Art.Glow(new Color(0.9f, 0.35f, 0.1f), 2.5f));
            var l = PointLight(t, new Vector3(0, 1.2f, 0), new Color(1f, 0.45f, 0.15f), 9, 2f);
            l.gameObject.AddComponent<Flicker>();
            Fx.Embers(t, Vector3.up * 0.2f, 2.2f);
            return t;
        }

        public void SetRoomGates(int room, bool closed)
        {
            if (!gates.TryGetValue(room, out var list)) return;
            foreach (var g in list) g.Set(closed);
        }
    }

    public class Gate : MonoBehaviour
    {
        BoxCollider col;
        bool closed;
        float y;
        Vector3 basePos;

        public void Init(BoxCollider c)
        {
            col = c;
            basePos = transform.position;
            y = 4.4f; closed = false; col.enabled = false;
            transform.position = basePos + Vector3.up * y;
        }

        public void Set(bool close)
        {
            if (close == closed) return;
            closed = close;
            col.enabled = close;
            Sfx.Play(close ? "gate_close" : "gate_open", transform.position, 0.9f);
        }

        void Update()
        {
            float target = closed ? 0f : 4.4f;
            y = Mathf.MoveTowards(y, target, Time.deltaTime * (closed ? 14f : 3f));
            transform.position = basePos + Vector3.up * y;
        }
    }

    public class Flicker : MonoBehaviour
    {
        Light l; float baseI, seed;
        void Start() { l = GetComponent<Light>(); baseI = l.intensity; seed = Random.value * 100f; }
        void Update()
        {
            float t = Time.time * 7f + seed;
            l.intensity = baseI * (0.85f + 0.15f * Mathf.PerlinNoise(t, seed) + 0.05f * Mathf.Sin(t * 3.1f));
        }
    }
}
