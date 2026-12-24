using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum RoomType : byte { Start, Combat, Elite, Shrine, Treasure, Stairs, Boss, Ambush, Arena, Merchant, Altar, Secret, Smithy }

    public class Door
    {
        public int room, other;
        public Vector3 pos;      // centre of the opening on the room wall, y = 0
        public Vector3 outward;  // unit, points out of the room
        public float width = Castle.DoorWidth;
    }

    public class Room
    {
        public int index;
        public RoomType type;
        public Vector2Int slot;
        public Rect rect;          // x = world x, y = world z
        public float height;
        public readonly List<Door> doors = new List<Door>();
        public readonly List<Vector3> pillars = new List<Vector3>();
        public readonly List<Rect> blocks = new List<Rect>();   // solid masonry that cuts the room's shape (L-shapes, notches)
        public Rect chasm;                                      // a pit across the floor (width 0 = none)
        public Rect bridge;                                     // the walkable span over the chasm
        public bool Solid(Vector3 p, float m = 0)
        {
            foreach (var b in blocks) if (p.x > b.xMin - m && p.x < b.xMax + m && p.z > b.yMin - m && p.z < b.yMax + m) return true;
            if (chasm.width > 0 && p.x > chasm.xMin - m && p.x < chasm.xMax + m && p.z > chasm.yMin - m && p.z < chasm.yMax + m
                && !(p.x > bridge.xMin && p.x < bridge.xMax && p.z > bridge.yMin && p.z < bridge.yMax)) return true;
            return false;
        }
        public Vector3 Center => new Vector3(rect.center.x, 0, rect.center.y);
        public bool Fight => type == RoomType.Combat || type == RoomType.Elite || type == RoomType.Boss || type == RoomType.Arena;
        public bool Gated => Fight || type == RoomType.Ambush;
        public bool Contains(Vector3 p, float inset = 0) =>
            p.x > rect.xMin + inset && p.x < rect.xMax - inset && p.z > rect.yMin + inset && p.z < rect.yMax - inset;
    }

    public class Corridor
    {
        public Rect rect;
        public bool alongX;
        public int a, b;
        public bool secret;        // blocked by a cracked wall until someone breaks it
    }

    /// <summary>Deterministic floor layout from (seed, floor). Same on every machine.</summary>
    public class Castle
    {
        public const float Slot = 44f, DoorWidth = 4f, CorridorWidth = 4.4f, CellSize = 1f;
        public const int Grid = 4, FloorsPerAct = 5, FloorsTotal = 9;   // Act 1: 5 floors, Act 2: 4 more

        public int seed, floor;
        public Area area;
        public Biome biome => Biome.Get(area);
        public readonly List<Room> rooms = new List<Room>();
        public readonly List<Corridor> corridors = new List<Corridor>();
        public bool[,] walk;            // 1 m cells
        public Vector2 origin;          // world xz of cell (0,0)
        public int W, H;

        public bool BossFloor => area == Area.Castle || area == Area.EmberThrone;
        /// <summary>The last floor of the run: the Throne of Embers (Act 2). The Ashen King's throne ends Act 1, with a portal on.</summary>
        public bool FinalFloor => area == Area.EmberThrone;
        public bool KingFloor => area == Area.Castle;
        public Area Look => Biome.Get(area).look;
        public Room Start => rooms[0];

        /// <summary>The camp between runs: one open clearing in the woods, nothing to fight.</summary>
        public static Castle GenerateCamp()
        {
            var c = new Castle { seed = 4242, floor = 0, area = Area.Forest };
            c.rooms.Add(new Room { index = 0, type = RoomType.Start, slot = new Vector2Int(1, 1), rect = new Rect(Slot - 17f, Slot - 17f, 34f, 34f), height = 7.5f });
            c.Rasterize();
            return c;
        }

        public static Castle Generate(int seed, int floor, Area area = Area.Castle)
        {
            var c = new Castle { seed = seed, floor = floor, area = area };
            c.Build(new System.Random(seed * 7919 + floor * 104729 + 17));
            return c;
        }

        void Build(System.Random rng)
        {
            // main path: start, fights, an elite, a shrine to recover, and the area boss
            int mainLen = 6 + (floor >= 2 ? 1 : 0);
            List<Vector2Int> path = null;
            for (int attempt = 0; attempt < 200 && path == null; attempt++) path = Walk(rng, mainLen);
            if (path == null) path = new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0), new Vector2Int(3, 1), new Vector2Int(3, 2) };

            var used = new HashSet<Vector2Int>(path);
            var links = new List<(int, int)>();
            var secretLinks = new HashSet<(int, int)>();
            for (int i = 0; i < path.Count; i++)
            {
                RoomType t = RoomType.Combat;
                if (i == 0) t = RoomType.Start;
                else if (i == path.Count - 1) t = RoomType.Boss;
                else if (i == path.Count - 2) t = RoomType.Shrine;
                else if (i == path.Count - 3) t = RoomType.Elite;
                AddRoom(rng, path[i], t);
                if (i > 0) links.Add((i - 1, i));
            }

            // side rooms: treasure, one special encounter, sometimes an extra fight and a secret room
            var encounters = new[] { RoomType.Ambush, RoomType.Arena, RoomType.Merchant, RoomType.Altar };
            var sides = new List<RoomType> { RoomType.Treasure, encounters[rng.Next(encounters.Length)] };
            if (floor >= 1) sides.Add(rng.NextDouble() < 0.5 ? RoomType.Combat : encounters[rng.Next(encounters.Length)]);
            if (floor >= 1 && floor < FloorsPerAct - 1 && rng.NextDouble() < 0.8) sides.Insert(1, RoomType.Smithy);   // the travelling blacksmith
            if (rng.NextDouble() < 0.6) sides.Add(RoomType.Secret);
            foreach (var st in sides)
            {
                for (int tries = 0; tries < 60; tries++)
                {
                    int from = 1 + rng.Next(System.Math.Max(1, path.Count - 2));
                    var s2 = rooms[from].slot + Dir(rng.Next(4));
                    if (s2.x < 0 || s2.y < 0 || s2.x >= Grid || s2.y >= Grid || used.Contains(s2)) continue;
                    used.Add(s2);
                    AddRoom(rng, s2, st);
                    links.Add((from, rooms.Count - 1));
                    if (st == RoomType.Secret) secretLinks.Add((from, rooms.Count - 1));
                    break;
                }
            }

            foreach (var (a, b) in links) { Connect(rooms[a], rooms[b]); if (secretLinks.Contains((a, b))) corridors[corridors.Count - 1].secret = true; }
            Pillars(rng);
            Shapes(new System.Random(seed * 7 + floor * 131 + 3));
            Hazards(rng);
            Rasterize();
        }

        static Vector2Int Dir(int i) => i switch { 0 => Vector2Int.right, 1 => Vector2Int.left, 2 => Vector2Int.up, _ => Vector2Int.down };

        static List<Vector2Int> Walk(System.Random rng, int len)
        {
            var p = new Vector2Int(rng.Next(Grid), rng.Next(Grid));
            var path = new List<Vector2Int> { p };
            var seen = new HashSet<Vector2Int> { p };
            while (path.Count < len)
            {
                var opts = new List<Vector2Int>();
                for (int d = 0; d < 4; d++)
                {
                    var n = path[path.Count - 1] + Dir(d);
                    if (n.x >= 0 && n.y >= 0 && n.x < Grid && n.y < Grid && !seen.Contains(n)) opts.Add(n);
                }
                if (opts.Count == 0) return null;
                var next = opts[rng.Next(opts.Count)];
                path.Add(next); seen.Add(next);
            }
            return path;
        }

        void AddRoom(System.Random rng, Vector2Int slot, RoomType t)
        {
            float w, d;
            switch (t)
            {
                case RoomType.Start: w = d = 16; break;
                case RoomType.Shrine: case RoomType.Treasure: case RoomType.Merchant: case RoomType.Altar: case RoomType.Secret: case RoomType.Smithy: w = d = 15; break;
                case RoomType.Ambush: w = d = 18; break;
                case RoomType.Arena: w = d = 24; break;
                case RoomType.Stairs: w = d = 17; break;
                case RoomType.Boss: w = d = 36; break;
                case RoomType.Elite: w = 26; d = 24; break;
                default: w = 18 + rng.Next(4) * 2; d = 18 + rng.Next(4) * 2; break;
            }
            var center = new Vector2(slot.x * Slot, slot.y * Slot);
            rooms.Add(new Room
            {
                index = rooms.Count, type = t, slot = slot,
                rect = new Rect(center.x - w / 2, center.y - d / 2, w, d),
                height = t == RoomType.Boss ? 10f : (w >= 22 ? 7.5f : 6f),
            });
        }

        void Connect(Room a, Room b)
        {
            bool alongX = a.slot.y == b.slot.y;
            var (lo, hi) = alongX ? (a.slot.x < b.slot.x ? (a, b) : (b, a)) : (a.slot.y < b.slot.y ? (a, b) : (b, a));
            Rect r;
            if (alongX)
            {
                float z = lo.rect.center.y;
                r = Rect.MinMaxRect(lo.rect.xMax, z - CorridorWidth / 2, hi.rect.xMin, z + CorridorWidth / 2);
                lo.doors.Add(new Door { room = lo.index, other = hi.index, pos = new Vector3(lo.rect.xMax, 0, z), outward = Vector3.right });
                hi.doors.Add(new Door { room = hi.index, other = lo.index, pos = new Vector3(hi.rect.xMin, 0, z), outward = Vector3.left });
            }
            else
            {
                float x = lo.rect.center.x;
                r = Rect.MinMaxRect(x - CorridorWidth / 2, lo.rect.yMax, x + CorridorWidth / 2, hi.rect.yMin);
                lo.doors.Add(new Door { room = lo.index, other = hi.index, pos = new Vector3(x, 0, lo.rect.yMax), outward = Vector3.forward });
                hi.doors.Add(new Door { room = hi.index, other = lo.index, pos = new Vector3(x, 0, hi.rect.yMin), outward = Vector3.back });
            }
            corridors.Add(new Corridor { rect = r, alongX = alongX, a = lo.index, b = hi.index });
        }

        void Pillars(System.Random rng)
        {
            foreach (var r in rooms)
            {
                if (r.type == RoomType.Boss)
                {
                    float o = 11f;
                    foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                        r.pillars.Add(r.Center + new Vector3(sx * o, 0, sz * o));
                }
                else if ((r.type == RoomType.Combat || r.type == RoomType.Elite) && r.rect.width >= 20 && r.rect.height >= 20)
                {
                    float ox = r.rect.width * 0.25f, oz = r.rect.height * 0.25f;
                    bool four = rng.NextDouble() < 0.6;
                    if (four) { foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 }) r.pillars.Add(r.Center + new Vector3(sx * ox, 0, sz * oz)); }
                    else { r.pillars.Add(r.Center + new Vector3(-ox, 0, 0)); r.pillars.Add(r.Center + new Vector3(ox, 0, 0)); }
                }
            }
        }

        public const float PillarHalf = 0.8f;

        /// <summary>
        /// Indoor fight rooms aren't all boxes: some lose a corner or two to solid masonry (L-shapes), and some big
        /// ones have a chasm across the middle with one stone bridge over it. Doors and the middle stay clear.
        /// </summary>
        void Shapes(System.Random rng)
        {
            if (Biome.Get(area).outdoor) return;
            foreach (var r in rooms)
            {
                if (r.type != RoomType.Combat && r.type != RoomType.Elite) continue;
                float W = r.rect.width, H = r.rect.height;
                if (W < 16 || H < 16) continue;
                double roll = rng.NextDouble();
                if (roll < 0.25 && W >= 20 && H >= 20)
                {
                    // a chasm across the middle, the bridge on the axis the room's doors use
                    bool alongX = rng.NextDouble() < 0.5;
                    int doorsX = 0, doorsZ = 0;
                    foreach (var d in r.doors) { if (Mathf.Abs(d.outward.x) > 0.5f) doorsX++; else doorsZ++; }
                    // the bridge runs between the walls that have doors on them
                    bool bridgeAlongZ = doorsZ >= doorsX;
                    float cw = (bridgeAlongZ ? W : H) * (0.42f + (float)rng.NextDouble() * 0.12f);   // across the bridge
                    float cd = (bridgeAlongZ ? H : W) * (0.26f + (float)rng.NextDouble() * 0.08f);   // along the bridge
                    var c = r.rect.center;
                    r.chasm = bridgeAlongZ ? new Rect(c.x - cw / 2, c.y - cd / 2, cw, cd) : new Rect(c.x - cd / 2, c.y - cw / 2, cd, cw);
                    float bw = 2.6f;
                    r.bridge = bridgeAlongZ ? new Rect(c.x - bw / 2, r.chasm.yMin - 0.01f, bw, cd + 0.02f) : new Rect(r.chasm.xMin - 0.01f, c.y - bw / 2, cd + 0.02f, bw);
                    _ = alongX;
                    r.pillars.Clear();   // the chasm takes the middle of the hall instead of the columns
                }
                else if (roll < 0.6)
                {
                    // one or two corners walled in
                    int n = rng.NextDouble() < 0.5 ? 1 : 2;
                    int first = rng.Next(4);
                    for (int k = 0; k < n; k++)
                    {
                        int corner = (first + k * (rng.NextDouble() < 0.5 ? 1 : 2)) % 4;
                        float bw = W * (0.2f + (float)rng.NextDouble() * 0.1f), bh = H * (0.2f + (float)rng.NextDouble() * 0.1f);
                        // keep a clear lane in front of every door
                        bw = Mathf.Min(bw, W * 0.5f - 3.2f); bh = Mathf.Min(bh, H * 0.5f - 3.2f);
                        if (bw < 2.5f || bh < 2.5f) continue;
                        float x0 = (corner & 1) == 0 ? r.rect.xMin : r.rect.xMax - bw;
                        float z0 = (corner & 2) == 0 ? r.rect.yMin : r.rect.yMax - bh;
                        var b = new Rect(Mathf.Round(x0), Mathf.Round(z0), Mathf.Round(bw), Mathf.Round(bh));
                        // snap flush to the walls after rounding
                        if ((corner & 1) == 0) b.xMin = r.rect.xMin; else b.xMax = r.rect.xMax;
                        if ((corner & 2) == 0) b.yMin = r.rect.yMin; else b.yMax = r.rect.yMax;
                        bool bad = false;
                        foreach (var pl in r.pillars) if (pl.x > b.xMin - 2.5f && pl.x < b.xMax + 2.5f && pl.z > b.yMin - 2.5f && pl.z < b.yMax + 2.5f) bad = true;
                        foreach (var d in r.doors) if (d.pos.x > b.xMin - 3.2f && d.pos.x < b.xMax + 3.2f && d.pos.z > b.yMin - 3.2f && d.pos.z < b.yMax + 3.2f) bad = true;
                        foreach (var o in r.blocks) if (o.Overlaps(b)) bad = true;
                        if (!bad) r.blocks.Add(b);
                    }
                }
            }
        }

        /// <summary>Static ground hazards (lava in the forge, bog in the marsh); enemies walk around them.</summary>
        public readonly List<(ZoneKind kind, Vector3 pos, float radius)> hazards = new List<(ZoneKind, Vector3, float)>();
        /// <summary>Spike plates (catacombs) that the host fires in turns.</summary>
        public readonly List<Vector3> spikes = new List<Vector3>();

        void Hazards(System.Random rng)
        {
            foreach (var r in rooms)
            {
                if (r.type != RoomType.Combat && r.type != RoomType.Elite && r.type != RoomType.Arena && r.type != RoomType.Boss) continue;
                bool pools = Look == Area.Forge || Look == Area.Marsh || area == Area.Undercroft || area == Area.EmberThrone;
                int n = pools ? (r.type == RoomType.Boss ? 3 : 1 + rng.Next(2)) : 0;
                for (int k = 0; k < n; k++)
                {
                    for (int tries = 0; tries < 20; tries++)
                    {
                        float rad = 1.8f + (float)rng.NextDouble() * 1.2f;
                        var p = new Vector3(r.rect.xMin + rad + 2 + (float)rng.NextDouble() * (r.rect.width - 2 * rad - 4), 0,
                                            r.rect.yMin + rad + 2 + (float)rng.NextDouble() * (r.rect.height - 2 * rad - 4));
                        if ((p - r.Center).magnitude < 4f) continue;
                        bool bad = false;
                        foreach (var d in r.doors) if ((d.pos - p).magnitude < rad + 4f) bad = true;
                        foreach (var pl in r.pillars) if ((pl - p).magnitude < rad + 2f) bad = true;
                        if (r.Solid(p, rad + 1.5f)) bad = true;
                        foreach (var h in hazards) if ((h.pos - p).magnitude < rad + h.radius + 1f) bad = true;
                        if (bad) continue;
                        hazards.Add((area == Area.Forge || area == Area.EmberThrone ? ZoneKind.Lava : ZoneKind.Bog, p, rad));
                        break;
                    }
                }
                if (Look == Area.Catacombs && r.type != RoomType.Boss)
                {
                    int m = 3 + rng.Next(3);
                    for (int k = 0; k < m; k++)
                    {
                        var p = new Vector3(Mathf.Round(r.rect.xMin + 3 + (float)rng.NextDouble() * (r.rect.width - 6)), 0, Mathf.Round(r.rect.yMin + 3 + (float)rng.NextDouble() * (r.rect.height - 6)));
                        if ((p - r.Center).magnitude < 2.5f) continue;
                        if (r.Solid(p, 1.2f)) continue;
                        spikes.Add(p);
                    }
                }
            }
        }

        void Rasterize()
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var r in rooms) { minX = Mathf.Min(minX, r.rect.xMin); minZ = Mathf.Min(minZ, r.rect.yMin); maxX = Mathf.Max(maxX, r.rect.xMax); maxZ = Mathf.Max(maxZ, r.rect.yMax); }
            origin = new Vector2(Mathf.Floor(minX) - 2, Mathf.Floor(minZ) - 2);
            W = Mathf.CeilToInt(maxX - origin.x) + 4;
            H = Mathf.CeilToInt(maxZ - origin.y) + 4;
            walk = new bool[W, H];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < H; z++)
                {
                    var p = new Vector3(origin.x + x + 0.5f, 0, origin.y + z + 0.5f);
                    bool ok = false;
                    foreach (var r in rooms) if (r.Contains(p, 0.5f)) { ok = true; foreach (var pl in r.pillars) if (Mathf.Abs(p.x - pl.x) < PillarHalf + 0.5f && Mathf.Abs(p.z - pl.z) < PillarHalf + 0.5f) ok = false; if (ok && r.Solid(p, 0.5f)) ok = false; break; }
                    if (!ok) foreach (var c in corridors)
                        {
                            var rr = c.alongX ? Rect.MinMaxRect(c.rect.xMin - 1, c.rect.yMin + 0.5f, c.rect.xMax + 1, c.rect.yMax - 0.5f)
                                              : Rect.MinMaxRect(c.rect.xMin + 0.5f, c.rect.yMin - 1, c.rect.xMax - 0.5f, c.rect.yMax + 1);
                            if (rr.Contains(new Vector2(p.x, p.z))) { ok = true; break; }
                        }
                    walk[x, z] = ok;
                }
            BlockHazards();
        }

        void BlockHazards()
        {
            foreach (var h in hazards)
                for (int x = 0; x < W; x++)
                    for (int z = 0; z < H; z++)
                        if (walk[x, z] && (CellCenter(x, z) - h.pos).magnitude < h.radius + 0.4f) walk[x, z] = false;
        }

        public Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x - origin.x), Mathf.FloorToInt(p.z - origin.y));
        public Vector3 CellCenter(int x, int z) => new Vector3(origin.x + x + 0.5f, 0, origin.y + z + 0.5f);
        public bool InGrid(int x, int z) => x >= 0 && z >= 0 && x < W && z < H;

        public bool Walkable(Vector3 p)
        {
            var c = Cell(p);
            return InGrid(c.x, c.y) && walk[c.x, c.y];
        }

        public int RoomAt(Vector3 p, float inset = 0)
        {
            foreach (var r in rooms) if (r.Contains(p, inset)) return r.index;
            return -1;
        }

        /// <summary>Spawn spots for heroes in a room (around the centre, or near a door).</summary>
        public Vector3 HeroSpawn(int room, int i)
        {
            var r = rooms[room];
            float a = i * Mathf.PI * 0.5f + 0.4f;
            var p = r.Center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.2f;
            if (r.type == RoomType.Start) p += Vector3.back * 2f;
            return p;
        }
    }
}
