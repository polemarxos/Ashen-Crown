using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public enum RoomType : byte { Start, Combat, Elite, Shrine, Treasure, Stairs, Boss }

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
        public Vector3 Center => new Vector3(rect.center.x, 0, rect.center.y);
        public bool Fight => type == RoomType.Combat || type == RoomType.Elite || type == RoomType.Boss;
        public bool Contains(Vector3 p, float inset = 0) =>
            p.x > rect.xMin + inset && p.x < rect.xMax - inset && p.z > rect.yMin + inset && p.z < rect.yMax - inset;
    }

    public class Corridor
    {
        public Rect rect;
        public bool alongX;
        public int a, b;
    }

    /// <summary>Deterministic floor layout from (seed, floor). Same on every machine.</summary>
    public class Castle
    {
        public const float Slot = 44f, DoorWidth = 4f, CorridorWidth = 4.4f, CellSize = 1f;
        public const int Grid = 4, FloorsPerAct = 3;

        public int seed, floor;
        public readonly List<Room> rooms = new List<Room>();
        public readonly List<Corridor> corridors = new List<Corridor>();
        public bool[,] walk;            // 1 m cells
        public Vector2 origin;          // world xz of cell (0,0)
        public int W, H;

        public bool BossFloor => floor >= FloorsPerAct - 1;
        public Room Start => rooms[0];

        public static Castle Generate(int seed, int floor)
        {
            var c = new Castle { seed = seed, floor = floor };
            c.Build(new System.Random(seed * 7919 + floor * 104729 + 17));
            return c;
        }

        void Build(System.Random rng)
        {
            int mainLen = BossFloor ? 6 : 6 + floor;
            List<Vector2Int> path = null;
            for (int attempt = 0; attempt < 200 && path == null; attempt++) path = Walk(rng, mainLen);
            if (path == null) path = new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0) };

            var used = new HashSet<Vector2Int>(path);
            var links = new List<(int, int)>();
            for (int i = 0; i < path.Count; i++)
            {
                RoomType t = RoomType.Combat;
                if (i == 0) t = RoomType.Start;
                else if (i == path.Count - 1) t = BossFloor ? RoomType.Boss : RoomType.Stairs;
                else if (i == path.Count - 2 && !BossFloor) t = RoomType.Elite;
                else if (i == path.Count - 2 && BossFloor) t = RoomType.Shrine;
                AddRoom(rng, path[i], t);
                if (i > 0) links.Add((i - 1, i));
            }

            // Side rooms: a treasure room, and a shrine before the boss is on the path already.
            var sides = new List<RoomType> { RoomType.Treasure };
            if (!BossFloor) sides.Add(RoomType.Shrine);
            if (floor > 0) sides.Add(RoomType.Combat);
            foreach (var st in sides)
            {
                for (int tries = 0; tries < 40; tries++)
                {
                    int from = 1 + rng.Next(System.Math.Max(1, path.Count - 2));
                    var s = rooms[from].slot + Dir(rng.Next(4));
                    if (s.x < 0 || s.y < 0 || s.x >= Grid || s.y >= Grid || used.Contains(s)) continue;
                    used.Add(s);
                    AddRoom(rng, s, st);
                    links.Add((from, rooms.Count - 1));
                    break;
                }
            }

            foreach (var (a, b) in links) Connect(rooms[a], rooms[b]);
            Pillars(rng);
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
                case RoomType.Shrine: case RoomType.Treasure: w = d = 15; break;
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
                    foreach (var r in rooms) if (r.Contains(p, 0.5f)) { ok = true; foreach (var pl in r.pillars) if (Mathf.Abs(p.x - pl.x) < PillarHalf + 0.5f && Mathf.Abs(p.z - pl.z) < PillarHalf + 0.5f) ok = false; break; }
                    if (!ok) foreach (var c in corridors)
                        {
                            var rr = c.alongX ? Rect.MinMaxRect(c.rect.xMin - 1, c.rect.yMin + 0.5f, c.rect.xMax + 1, c.rect.yMax - 0.5f)
                                              : Rect.MinMaxRect(c.rect.xMin + 0.5f, c.rect.yMin - 1, c.rect.xMax - 0.5f, c.rect.yMax + 1);
                            if (rr.Contains(new Vector2(p.x, p.z))) { ok = true; break; }
                        }
                    walk[x, z] = ok;
                }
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
