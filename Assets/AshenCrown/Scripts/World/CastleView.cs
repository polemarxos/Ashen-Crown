using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Builds the 3D world for a layout. Indoor areas (castle, catacombs, forge): walls, floors, ceilings, pillars,
    /// gates, torches and props. Outdoor areas: see CastleView.Outdoor.cs.
    /// </summary>
    public partial class CastleView : MonoBehaviour
    {
        public Castle castle;
        public Biome biome;
        public readonly Dictionary<int, List<Gate>> gates = new Dictionary<int, List<Gate>>();
        public readonly Dictionary<int, Transform> interactables = new Dictionary<int, Transform>();
        public readonly List<Light> roomLights = new List<Light>();

        /// <summary>Something a hero can use with F: shrine, chest, merchant ware, altar, cracked wall, portal.</summary>
        public class Point { public int room, opt; public Transform t; }
        public readonly List<Point> points = new List<Point>();
        readonly Dictionary<int, GameObject> secretWalls = new Dictionary<int, GameObject>();
        bool outdoor;

        const float Thick = 1f, DoorH = 4.2f, CorrH = 4.8f;

        public static CastleView Build(Castle c)
        {
            var go = new GameObject("Castle " + c.floor);
            var v = go.AddComponent<CastleView>();
            v.castle = c;
            v.biome = c.biome;
            v.outdoor = c.biome.outdoor;
            if (v.outdoor) v.MakeOutdoor(); else v.Make();
            v.Secrets();
            return v;
        }

        void AddPoint(int room, int opt, Transform t) => points.Add(new Point { room = room, opt = opt, t = t });

        void Make()
        {
            var set = new MeshSet();
            var b = biome;
            bool castleArea = b.id == Area.Castle;
            var wall = Art.Mat(b.wall);
            var corrWall = castleArea ? Art.Mat("T_medieval_wall_01") : wall;
            var floorM = Art.Mat(b.floor);
            var bossFloor = castleArea ? Art.Mat("T_mixed_stone_tiles") : Art.Mat(b.path);
            var ceil = Art.Mat(b.ceiling ?? "T_castle_wall_slates");
            var beam = Art.Mat("T_dark_wooden_planks");
            var rng = new System.Random(castle.seed + castle.floor * 31);

            foreach (var r in castle.rooms)
            {
                var fm = r.type == RoomType.Boss ? bossFloor : floorM;
                set[fm].Plane(r.rect, 0, true);
                Collider(new Vector3(r.rect.center.x, -0.5f, r.rect.center.y), new Vector3(r.rect.width + 2, 1f, r.rect.height + 2));
                set[ceil].Plane(r.rect, r.height, false);
                RoomWalls(set[wall], r);
                if (b.id == Area.Forge) LavaChannels(set, r);
                foreach (var p in r.pillars)
                {
                    var h = Castle.PillarHalf;
                    set[wall].Box(p + new Vector3(-h, 0, -h), p + new Vector3(h, r.height, h), false, false);
                    set[beam].Box(p + new Vector3(-h - 0.15f, 0, -h - 0.15f), p + new Vector3(h + 0.15f, 0.35f, h + 0.15f));
                    Collider(p + Vector3.up * r.height / 2, new Vector3(h * 2, r.height, h * 2));
                }
                // ceiling beams (castle), stone ribs (catacombs, forge)
                for (float x = r.rect.xMin + 4; x < r.rect.xMax - 2; x += 4.5f)
                    set[castleArea ? beam : wall].Box(new Vector3(x - 0.25f, r.height - 0.55f, r.rect.yMin), new Vector3(x + 0.25f, r.height, r.rect.yMax), true, false);
                Dress(r, rng);
            }

            foreach (var c in castle.corridors)
            {
                set[castleArea ? floorM : bossFloor].Plane(c.rect, 0, true);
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

            // spike plates (catacombs): iron grates with holes, fired by the host during fights
            var grate = Art.Color(new Color(0.07f, 0.065f, 0.06f), 0.45f, 0.85f);
            var hole = Art.Color(new Color(0.005f, 0.005f, 0.005f), 0f);
            foreach (var sp in castle.spikes)
            {
                Prim(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(2.1f, 0.04f, 2.1f), grate).position = sp + Vector3.up * 0.02f;
                for (int i = 0; i < 9; i++)
                    Prim(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(0.16f, 0.005f, 0.16f), hole).position = sp + new Vector3((i % 3 - 1) * 0.55f, 0.045f, (i / 3 - 1) * 0.55f);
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
            float h = wallTop > 0 ? wallTop : r.height;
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
                if (h > DoorH + 0.9f) Seg(c0, c1, DoorH + 0.6f, h);         // lintel above the door
                cur = c1;
            }
            Seg(cur, hi, 0, h);

            // torches along this wall (inside face), skipping doors
            if (outdoor && biome.id != Area.Courtyard) return;   // no walls to hang torches on outdoors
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
            if (biome.id == Area.Catacombs) { Candles(transform, pos - Vector3.up * 1.4f + facing * 0.25f, 3); return; }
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
            light.color = new Color(1f, 0.64f, 0.38f);
            light.range = 11f;
            light.intensity = 1.8f;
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
            if (r.Gated)
            {
                var list = new List<Gate>();
                foreach (var d in r.doors)
                {
                    if (outdoor && biome.id != Area.Courtyard) { list.Add(Barrier(root, d)); continue; }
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
                if (outdoor) { OutdoorClutter(root, p, rng); continue; }
                if (biome.id == Area.Catacombs) { if (roll < 0.5) Sarcophagus(root, p, k.x > 0 ? 90 : -90); else Candles(root, p, 5); continue; }
                if (biome.id == Area.Forge) { if (roll < 0.45) Anvil(root, p, rng); else { Art.Prop("wine_barrel_01", 1.1f, root, p, rng.Next(360)); Art.Prop("wooden_crate_01", 0.62f, root, p + new Vector3(-k.x * 1.1f, 0, 0), rng.Next(360)); } continue; }
                if (roll < 0.35) { Art.Prop("wine_barrel_01", 1.1f, root, p, rng.Next(360)); Art.Prop("wine_barrel_01", 1.1f, root, p + new Vector3(-k.x * 1.0f, 0, 0.2f), rng.Next(360)); }
                else if (roll < 0.6) { Art.Prop("wooden_crate_01", 0.62f, root, p, rng.Next(360)); Art.Prop("wooden_crate_01", 0.45f, root, p + Vector3.up * 0.62f, rng.Next(360)); }
                else if (roll < 0.8) Art.Prop("wooden_candlestick", 1.5f, root, p, 0);
                else { var yaw = k.x > 0 ? -90f : 90f; Art.Prop("wooden_bookshelf_worn", 2.4f, root, p + new Vector3(k.x * 0.5f, 0, 0), yaw); }
            }

            if (outdoor) OutdoorRoom(r, root, rng);
            else if (r.type != RoomType.Boss && r.type != RoomType.Combat && r.type != RoomType.Elite && r.type != RoomType.Arena)
                CeilingLight(r, root, rng, 1.5f, 16, 1.7f);
            switch (r.type)
            {
                case RoomType.Start:
                    if (outdoor) Campfire(root, c + new Vector3(0, 0, hd * 0.45f));
                    else Art.Prop("gothic_statue", 3.2f, root, c + new Vector3(0, 0, hd - 2f), 180);
                    break;
                case RoomType.Merchant: Merchant(r, root); break;
                case RoomType.Altar: Altar(r, root); break;
                case RoomType.Ambush:
                    {
                        var chest = Art.Prop("treasure_chest", 0.9f, root, c, 180);
                        PointLight(chest.transform, new Vector3(0, 1.6f, 0), new Color(1f, 0.8f, 0.45f), 7, 1.6f);
                        interactables[r.index] = chest.transform;   // the bait: opens when the ambush is beaten
                        break;
                    }
                case RoomType.Arena: Arena(r, root); break;
                case RoomType.Secret:
                    {
                        var chest = Art.Prop("treasure_chest", 0.9f, root, c, 180);
                        PointLight(chest.transform, new Vector3(0, 1.6f, 0), new Color(0.7f, 0.85f, 1f), 8, 2f);
                        Fx.Embers(chest.transform, Vector3.up * 0.4f, 0.8f, new Color(0.7f, 0.85f, 1f));
                        interactables[r.index] = chest.transform;
                        AddPoint(r.index, 1, chest.transform);
                        break;
                    }
                case RoomType.Shrine:
                    {
                        var pit = Art.Prop("stone_fire_pit", 0.6f, root, c, 0);
                        Fx.Flame(pit.transform, new Vector3(0, 0.45f, 0), 1.6f, new Color(0.45f, 0.75f, 1f));
                        var l = PointLight(pit.transform, new Vector3(0, 1.4f, 0), new Color(0.5f, 0.75f, 1f), 14, 2.4f);
                        l.gameObject.AddComponent<Flicker>();
                        interactables[r.index] = pit.transform;
                        AddPoint(r.index, 0, pit.transform);
                        break;
                    }
                case RoomType.Treasure:
                    {
                        var chest = Art.Prop("treasure_chest", 0.9f, root, c, 180);
                        PointLight(chest.transform, new Vector3(0, 1.6f, 0), new Color(1f, 0.8f, 0.45f), 7, 1.6f);
                        interactables[r.index] = chest.transform;
                        AddPoint(r.index, 0, chest.transform);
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
                case RoomType.Boss when outdoor || biome.id != Area.Castle:
                    BossArena(r, root, rng);
                    break;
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
                    if (!outdoor)
                    {
                        var chan = CeilingLight(r, root, rng, 1.8f, 20, 2.0f);
                        chan.shadows = LightShadows.Soft;
                        chan.shadowStrength = 0.85f;
                    }
                    break;
            }
        }

        /// <summary>Hanging light: chandelier in the castle, a fire basket in the forge, candles in the catacombs.</summary>
        Light CeilingLight(Room r, Transform root, System.Random rng, float size, float range, float intensity)
        {
            var c = r.Center;
            Color col = new Color(1f, 0.62f, 0.34f);
            if (biome.id == Area.Castle) Art.Prop("Chandelier_01", size, root, c + Vector3.up * (r.height - 2.0f), rng.Next(90));
            else if (biome.id == Area.Forge)
            {
                var basket = Art.Prop("stone_fire_pit", 0.5f, root, c + Vector3.up * (r.height - 3.2f), 0);
                Fx.Flame(basket.transform, new Vector3(0, 0.4f, 0), 1.3f);
                var iron = Art.Color(new Color(0.06f, 0.05f, 0.05f), 0.4f, 0.8f);
                foreach (var o in new[] { new Vector3(-0.6f, 0, 0), new Vector3(0.6f, 0, 0), new Vector3(0, 0, 0.6f) })
                    Prim(PrimitiveType.Cylinder, root, c + o + Vector3.up * (r.height - 1.6f), new Vector3(0.04f, 1.6f, 0.04f), iron);
                col = new Color(1f, 0.5f, 0.2f);
            }
            else { Candles(root, c + new Vector3(0, 0, 0), 9, 1.6f); col = new Color(1f, 0.7f, 0.42f); range *= 0.8f; }
            var l = PointLight(root, c + Vector3.up * (r.height - 2.4f), col, range, intensity);
            l.gameObject.AddComponent<Flicker>();
            return l;
        }

        // ------------------------------------------------------------ area dressing (indoor)

        void Sarcophagus(Transform root, Vector3 p, float yaw)
        {
            var t = new GameObject("Sarcophagus").transform;
            t.SetParent(root, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            var m = Art.Mat("T_old_stone_wall");
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.4f, 0), new Vector3(1.0f, 0.8f, 2.2f), m);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.88f, 0), new Vector3(1.15f, 0.16f, 2.35f), m);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 1.0f, 0.2f), new Vector3(0.5f, 0.1f, 1.2f), m);   // carved effigy
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.05f, -0.65f), new Vector3(0.32f, 0.2f, 0.3f), m);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.5f, 0); col.size = new Vector3(1.1f, 1f, 2.3f);
            Candles(root, p + t.right * 0.9f, 2);
        }

        void Candles(Transform root, Vector3 p, int n, float ring = 0.35f)
        {
            var wax = Art.Color(new Color(0.85f, 0.8f, 0.68f), 0.3f);
            var rng = new System.Random(Mathf.RoundToInt(p.x * 13 + p.z * 7));
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f, rr = ring * Mathf.Sqrt((i + 0.5f) / n);
                float h = 0.15f + (float)rng.NextDouble() * 0.35f;
                var cp = p + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
                var cnd = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.06f, h / 2, 0.06f), wax);
                cnd.position = cp + Vector3.up * h / 2;
                Fx.Flame(cnd, new Vector3(0, 1.15f, 0), 0.18f);
            }
            var l = PointLight(transform, p + Vector3.up * 0.9f, new Color(1f, 0.68f, 0.38f), 5.5f, 1.2f);
            l.gameObject.AddComponent<Flicker>();
        }

        void Anvil(Transform root, Vector3 p, System.Random rng)
        {
            var iron = Art.Color(new Color(0.09f, 0.085f, 0.08f), 0.55f, 0.9f);
            var t = new GameObject("Anvil").transform; t.SetParent(root, false); t.position = p; t.rotation = Quaternion.Euler(0, rng.Next(360), 0);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.6f, 0.5f), Art.Mat("T_dark_wooden_planks"));
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.72f, 0), new Vector3(0.38f, 0.24f, 0.9f), iron);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.66f, 0.55f), new Vector3(0.2f, 0.12f, 0.3f), iron);
            var forge = Art.Prop("stone_fire_pit", 0.55f, root, p + t.right * 1.6f, 0);
            Fx.Flame(forge.transform, new Vector3(0, 0.4f, 0), 0.9f);
            PointLight(forge.transform, new Vector3(0, 1.2f, 0), new Color(1f, 0.45f, 0.15f), 8, 1.8f).gameObject.AddComponent<Flicker>();
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.45f, 0); col.size = new Vector3(0.6f, 0.9f, 1f);
        }

        /// <summary>Glowing lava gutters along the walls of forge rooms.</summary>
        void LavaChannels(MeshSet set, Room r)
        {
            var lava = Art.Lava(1f);
            var rect = r.rect;
            void Strip(Rect s)
            {
                set[lava].Plane(s, 0.02f, true);
                for (float u = 3; u < Mathf.Max(s.width, s.height); u += 7f)
                {
                    var lp = s.width > s.height ? new Vector3(s.xMin + u, 0.6f, s.center.y) : new Vector3(s.center.x, 0.6f, s.yMin + u);
                    PointLight(transform, lp, new Color(1f, 0.4f, 0.12f), 6f, 1.4f).gameObject.AddComponent<Flicker>();
                }
            }
            int nLo = 0, nHi = 0;
            foreach (var d in r.doors) { if (d.outward.z < -0.9f) nLo++; if (d.outward.z > 0.9f) nHi++; }
            if (nLo == 0) Strip(Rect.MinMaxRect(rect.xMin + 1.2f, rect.yMin + 0.25f, rect.xMax - 1.2f, rect.yMin + 0.85f));
            if (nHi == 0) Strip(Rect.MinMaxRect(rect.xMin + 1.2f, rect.yMax - 0.85f, rect.xMax - 1.2f, rect.yMax - 0.25f));
        }

        // ------------------------------------------------------------ special encounters

        void Merchant(Room r, Transform root)
        {
            var c = r.Center;
            var stall = new GameObject("Merchant").transform;
            stall.SetParent(root, false); stall.position = c + new Vector3(0, 0, 2.2f); stall.rotation = Quaternion.Euler(0, 180, 0);
            var npc = CharacterRig.Create(stall, "C_Rogue", 1f, null, "Lantern_01");
            npc.Loop("Idle_Lantern_Loop");
            PointLight(stall, new Vector3(0, 2.2f, 1f), new Color(1f, 0.75f, 0.45f), 9, 1.8f).gameObject.AddComponent<Flicker>();
            // three wares on crates: healing draught, relic, weapon
            var offs = new[] { new Vector3(-2.2f, 0, -0.6f), new Vector3(0f, 0, -1.2f), new Vector3(2.2f, 0, -0.6f) };
            var cols = new[] { new Color(1f, 0.2f, 0.2f), new Color(1f, 0.8f, 0.3f), new Color(0.6f, 0.85f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                var wp = c + offs[i];
                var crate = Art.Prop("wooden_crate_01", 0.8f, root, wp, 15 * i);
                if (i == 2) Art.Prop("ornate_medieval_mace", 0.75f, root, wp + Vector3.up * 0.8f, 30, false);
                else
                {
                    var item = Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * 0.26f, Art.Glow(cols[i], 2.2f));
                    item.position = wp + Vector3.up * 1.0f;
                    Fx.Embers(item, Vector3.zero, 0.25f, cols[i]);
                }
                AddPoint(r.index, i, crate.transform);
            }
        }

        void Altar(Room r, Transform root)
        {
            var c = r.Center;
            var t = new GameObject("Altar").transform; t.SetParent(root, false); t.position = c;
            var m = Art.Mat("T_castle_brick_07");
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.15f, 0), new Vector3(3.2f, 0.3f, 2.2f), m);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.7f, 0), new Vector3(2.2f, 0.8f, 1.1f), m);
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.11f, 0), new Vector3(0.9f, 0.01f, 0.6f), Art.Glow(new Color(0.6f, 0.02f, 0.02f), 1.6f));
            Fx.Flame(t, new Vector3(0, 1.2f, 0), 0.8f, new Color(0.9f, 0.1f, 0.1f));
            PointLight(t, new Vector3(0, 2f, 0), new Color(1f, 0.15f, 0.1f), 12, 2.4f).gameObject.AddComponent<Flicker>();
            foreach (var x in new[] { -1.8f, 1.8f }) Candles(root, c + new Vector3(x, 0, 0.6f), 4);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.55f, 0); col.size = new Vector3(2.4f, 1.1f, 1.3f);
            interactables[r.index] = t;
            AddPoint(r.index, 0, t);
        }

        void Arena(Room r, Transform root)
        {
            var c = r.Center;
            float half = Mathf.Min(r.rect.width, r.rect.height) * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + 0.3f;
                var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (half - 2.2f);
                if (Near(r, p, 2f)) continue;
                Brazier(root, p, 0.55f);
            }
            // an old blood-stained fighting ring on the ground
            var ring = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(half * 1.3f, 0.005f, half * 1.3f), Art.Color(new Color(0.18f, 0.05f, 0.03f, 1f), 0.1f));
            ring.position = c + Vector3.up * 0.012f;
        }

        void Brazier(Transform root, Vector3 p, float size)
        {
            var b = Art.Prop("stone_fire_pit", size, root, p, 0);
            Fx.Flame(b.transform, new Vector3(0, 0.45f, 0), 1.2f);
            PointLight(b.transform, new Vector3(0, 1.4f, 0), new Color(1f, 0.5f, 0.2f), 11, 1.8f).gameObject.AddComponent<Flicker>();
        }

        /// <summary>Boss room for every area but the throne: standing stones and braziers around a ring.</summary>
        void BossArena(Room r, Transform root, System.Random rng)
        {
            var c = r.Center;
            float rad = Mathf.Min(r.rect.width, r.rect.height) * 0.5f - 2.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.2f;
                var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rad;
                if (Near(r, p, 2.5f)) continue;
                if (i % 2 == 0) Brazier(root, p, 0.6f);
                else if (outdoor) Art.Prop("namaqualand_boulder_02", 2.6f + (float)rng.NextDouble(), root, p, rng.Next(360));
                else Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(1.1f, 4f, 1.1f), Art.Mat(biome.wall)).position = p + Vector3.up * 2f;
            }
            if (!outdoor) CeilingLight(r, root, rng, 2.4f, 26, 2.2f).shadows = LightShadows.Soft;
        }

        /// <summary>After the area boss falls: a portal for each route (the castle gate after the last area).</summary>
        public void SpawnPortals(int room, Area[] next)
        {
            var r = castle.rooms[room];
            var c = r.Center;
            for (int i = 0; i < next.Length; i++)
            {
                float x = next.Length == 1 ? 0 : (i == 0 ? -4.5f : 4.5f);
                var p = c + new Vector3(x, 0, r.rect.height * 0.3f);
                var col = PortalColor(next[i]);
                var t = new GameObject("Portal " + next[i]).transform;
                t.SetParent(transform, false); t.position = p;
                var stone = Art.Mat("T_castle_brick_07");
                Prim(PrimitiveType.Cube, t, new Vector3(-1.6f, 2f, 0), new Vector3(0.6f, 4f, 0.7f), stone);
                Prim(PrimitiveType.Cube, t, new Vector3(1.6f, 2f, 0), new Vector3(0.6f, 4f, 0.7f), stone);
                Prim(PrimitiveType.Cube, t, new Vector3(0, 4.2f, 0), new Vector3(3.9f, 0.6f, 0.8f), stone);
                var vm = Art.Additive(new Color(col.r, col.g, col.b, 0.55f));
                vm.mainTexture = Fx.Soft;
                Prim(PrimitiveType.Quad, t, new Vector3(0, 2f, 0), new Vector3(2.6f, 3.9f, 1f), vm);
                Prim(PrimitiveType.Quad, t, new Vector3(0, 2f, 0), new Vector3(2.6f, 3.9f, 1f), vm).localRotation = Quaternion.Euler(0, 180, 0);
                Fx.Embers(t, Vector3.up * 0.3f, 1.4f, col);
                PointLight(t, new Vector3(0, 2f, -0.6f), col, 10, 2.6f).gameObject.AddComponent<Flicker>();
                Fx.Burst(p + Vector3.up * 2, col, 2f, 60, 1f, 0.4f);
                AddPoint(room, i, t);
            }
            Sfx.Ui("chime");
        }

        public static Color PortalColor(Area a) => a switch
        {
            Area.Forest => new Color(0.45f, 0.9f, 0.45f), Area.Marsh => new Color(0.35f, 0.8f, 0.7f), Area.Frostpeak => new Color(0.6f, 0.85f, 1f),
            Area.Catacombs => new Color(0.85f, 0.85f, 0.7f), Area.Forge => new Color(1f, 0.45f, 0.15f), _ => new Color(1f, 0.3f, 0.15f),
        };

        /// <summary>Cracked walls (indoor) or rock falls (outdoor) that hide secret rooms.</summary>
        void Secrets()
        {
            foreach (var cor in castle.corridors)
            {
                if (!cor.secret) continue;
                var ra = castle.rooms[cor.a]; var rb = castle.rooms[cor.b];
                var secret = ra.type == RoomType.Secret ? ra : rb;
                var other = secret == ra ? rb : ra;
                // block the corridor near the room the players come from
                var mid = new Vector3(cor.rect.center.x, 0, cor.rect.center.y);
                var toward = Hero.Flat(other.Center - mid);
                toward = cor.alongX ? new Vector3(Mathf.Sign(toward.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toward.z));
                float halfLen = (cor.alongX ? cor.rect.width : cor.rect.height) * 0.5f;
                var at = mid + toward * Mathf.Max(0, halfLen - 2.5f);
                var wall = new GameObject("SecretWall");
                wall.transform.SetParent(transform, false); wall.transform.position = at;
                var size = cor.alongX ? new Vector3(0.9f, CorrH, Castle.CorridorWidth + 0.2f) : new Vector3(Castle.CorridorWidth + 0.2f, CorrH, 0.9f);
                if (outdoor && biome.id != Area.Courtyard)
                {
                    // a rock fall across the path
                    var across = cor.alongX ? Vector3.forward : Vector3.right;
                    for (int i = -1; i <= 1; i++)
                        Art.Prop(i == 0 ? "boulder_01" : "namaqualand_boulder_02", 2.6f, wall.transform, at + across * i * 1.7f, 40 * i + 20, false);
                }
                else
                {
                    Prim(PrimitiveType.Cube, wall.transform, Vector3.up * CorrH / 2, size, Art.Mat(biome.wall));
                    var crack = Art.Color(new Color(0.02f, 0.015f, 0.01f), 0f);
                    for (int i = 0; i < 4; i++)
                    {
                        var cr = Prim(PrimitiveType.Cube, wall.transform, new Vector3(0, 1.1f + i * 0.75f, 0), cor.alongX ? new Vector3(0.95f, 0.06f, 1.5f) : new Vector3(1.5f, 0.06f, 0.95f), crack);
                        float tilt = 25 * (i % 2 == 0 ? 1 : -1);
                        cr.localRotation = cor.alongX ? Quaternion.Euler(tilt, 0, 0) : Quaternion.Euler(0, 0, tilt);
                    }
                }
                var bc = wall.AddComponent<BoxCollider>();
                bc.center = Vector3.up * CorrH / 2; bc.size = size;
                secretWalls[secret.index] = wall;
                var handle = new GameObject("CrackHandle").transform;
                handle.SetParent(transform, false); handle.position = at + toward * 1.3f;
                AddPoint(secret.index, 0, handle);
            }
        }

        public void BreakSecret(int room)
        {
            if (!secretWalls.TryGetValue(room, out var w) || !w) return;
            var p = w.transform.position;
            Fx.Burst(p + Vector3.up * 1.5f, new Color(0.45f, 0.4f, 0.35f), 2.5f, 80, 1.2f, 0.4f);
            Sfx.Play("boom", p, 1f);
            Destroy(w);
        }

        /// <summary>Outdoor gate: a wall of ash and embers that rises while the fight lasts.</summary>
        Gate Barrier(Transform root, Door d)
        {
            var t = new GameObject("AshBarrier").transform;
            t.SetParent(root, false);
            t.position = d.pos - d.outward * 0.5f;
            t.rotation = Quaternion.LookRotation(d.outward);
            var col = new Color(1f, 0.4f, 0.12f);
            var vm = Art.Additive(new Color(col.r, col.g, col.b, 0.45f));
            vm.mainTexture = Fx.Soft;
            Prim(PrimitiveType.Quad, t, new Vector3(0, 1.8f, 0), new Vector3(Castle.CorridorWidth, 3.6f, 1f), vm);
            Prim(PrimitiveType.Quad, t, new Vector3(0, 1.8f, 0), new Vector3(Castle.CorridorWidth, 3.6f, 1f), vm).localRotation = Quaternion.Euler(0, 180, 0);
            Fx.Embers(t, Vector3.up * 0.2f, Castle.CorridorWidth * 0.5f, col);
            var bc = t.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, DoorH / 2, 0);
            bc.size = new Vector3(Castle.CorridorWidth, DoorH, 0.5f);
            var g = t.gameObject.AddComponent<Gate>();
            g.InitBarrier(bc);
            return g;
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

        bool barrier;

        public void InitBarrier(BoxCollider c)
        {
            col = c; barrier = true;
            closed = false; col.enabled = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop();
        }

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
            if (barrier)
            {
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = close;
                foreach (var ps in GetComponentsInChildren<ParticleSystem>()) { if (close) ps.Play(); else ps.Stop(); }
                Fx.Burst(transform.position + Vector3.up * 1.5f, new Color(1f, 0.45f, 0.15f), 1.6f, 40, 0.6f, 0.3f);
                Sfx.Play("fire", transform.position, 0.8f);
                return;
            }
            Sfx.Play(close ? "gate_close" : "gate_open", transform.position, 0.9f);
        }

        void Update()
        {
            if (barrier) return;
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
