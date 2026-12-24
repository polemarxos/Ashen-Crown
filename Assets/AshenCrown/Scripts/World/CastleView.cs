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
            if (v.outdoor) { v.MakeOutdoor(); v.Kickables(new System.Random(c.seed + c.floor * 53)); } else v.Make();
            v.Secrets();
            v.PlaceLore();
            return v;
        }

        void AddPoint(int room, int opt, Transform t) => points.Add(new Point { room = room, opt = opt, t = t });

        void Make()
        {
            var set = new MeshSet();
            var b = biome;
            bool castleArea = b.look == Area.Castle;
            var wall = Art.Mat(b.wall);
            var corrWall = castleArea ? Art.Mat("T_medieval_wall_01") : wall;
            var floorM = Damp(Art.Mat(b.floor));
            var bossFloor = Damp(castleArea ? Art.Mat("T_mixed_stone_tiles") : Art.Mat(b.path));
            var ceil = Art.Mat(b.ceiling ?? "T_castle_wall_slates");
            var beam = Art.Mat("T_dark_wooden_planks");
            // dressed stone for plinths, capitals and string courses: a darker, plainer stone than the walls
            var trim = Art.Tex(b.look == Area.Forge ? "rock_wall_08" : "old_stone_wall", b.look == Area.Forge ? new Color(0.35f, 0.3f, 0.28f) : new Color(0.55f, 0.53f, 0.5f), 0.6f);
            var rng = new System.Random(castle.seed + castle.floor * 31);

            foreach (var r in castle.rooms)
            {
                var fm = r.type == RoomType.Boss ? bossFloor : floorM;
                if (!ShapedFloor(set, fm, r))
                {
                    set[fm].Plane(r.rect, 0, true);
                    Collider(new Vector3(r.rect.center.x, -0.5f, r.rect.center.y), new Vector3(r.rect.width + 2, 1f, r.rect.height + 2));
                }
                RoomShapes(set, wall, trim, r);
                set[ceil].Plane(r.rect, r.height, false);
                RoomWalls(set[wall], r);
                if (b.look == Area.Forge) LavaChannels(set, r);
                foreach (var p in r.pillars)
                {
                    var h = Castle.PillarHalf;
                    set[wall].Box(p + new Vector3(-h, 0, -h), p + new Vector3(h, r.height, h), false, false);
                    // a stepped stone base and a capital under the ceiling, so it reads as a built column
                    set[trim].Box(p + new Vector3(-h - 0.2f, 0, -h - 0.2f), p + new Vector3(h + 0.2f, 0.3f, h + 0.2f));
                    set[trim].Box(p + new Vector3(-h - 0.1f, 0.3f, -h - 0.1f), p + new Vector3(h + 0.1f, 0.55f, h + 0.1f));
                    set[trim].Box(p + new Vector3(-h - 0.18f, r.height - 0.7f, -h - 0.18f), p + new Vector3(h + 0.18f, r.height - 0.4f, h + 0.18f), true, true);
                    Collider(p + Vector3.up * r.height / 2, new Vector3(h * 2, r.height, h * 2));
                }
                // ceiling beams (castle), stone ribs (catacombs, forge)
                for (float x = r.rect.xMin + 4; x < r.rect.xMax - 2; x += 4.5f)
                    set[castleArea ? beam : wall].Box(new Vector3(x - 0.25f, r.height - 0.55f, r.rect.yMin), new Vector3(x + 0.25f, r.height, r.rect.yMax), true, false);
                Dress(r, rng);
                Wear(r, rng);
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
            foreach (var sp in castle.spikes) Dressing.SpikePlate(transform, sp);
            set.Emit(transform, "Castle");
            IndoorLighting();
            // the halls' own small sounds: water dripping in the crypts, chains stirring
            if (biome.look == Area.Catacombs) gameObject.AddComponent<AmbientBits>().Init("drip", 2.5f, 7f, 0.25f);
            if (biome.look == Area.Catacombs || biome.look == Area.Forge) gameObject.AddComponent<AmbientBits>().Init("chain_creak", 9f, 20f, 0.12f);
            Kickables(rng);
            if (biome.look == Area.Castle) foreach (var r in castle.rooms) if (r.type != RoomType.Start) WindowLight(r, rng);
        }

        /// <summary>Small loose things on the floor that get kicked around: skulls in the crypts, stones and cups elsewhere.</summary>
        void Kickables(System.Random rng)
        {
            var bone = Art.Mat("C_Bone");
            var cup = Art.Tex("rusty_metal_02", new Color(0.6f, 0.5f, 0.36f), 0.3f);
            foreach (var r in castle.rooms)
            {
                int n = 3 + rng.Next(4);
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector3(r.rect.xMin + 1.2f + (float)rng.NextDouble() * (r.rect.width - 2.4f), 0.15f, r.rect.yMin + 1.2f + (float)rng.NextDouble() * (r.rect.height - 2.4f));
                    if (Near(r, p, 1.2f)) continue;
                    Transform t;
                    if (outdoor)
                    {
                        // a loose stone
                        t = Art.Prop(rng.NextDouble() < 0.5 ? "stone_01" : "rock_09", 0.22f + (float)rng.NextDouble() * 0.2f, transform, p, rng.Next(360), false).transform;
                        t.gameObject.AddComponent<SphereCollider>().radius = 0.5f;
                        foreach (var col in t.GetComponentsInChildren<MeshCollider>()) Destroy(col);
                    }
                    else if (biome.look == Area.Catacombs || rng.NextDouble() < 0.25)
                    {
                        t = new GameObject("Skull").transform; t.SetParent(transform, false); t.position = p;
                        Prim(PrimitiveType.Sphere, t, Vector3.zero, new Vector3(0.17f, 0.17f, 0.2f), bone);
                        Prim(PrimitiveType.Cube, t, new Vector3(0, -0.07f, 0.04f), new Vector3(0.11f, 0.05f, 0.1f), bone);
                        Prim(PrimitiveType.Sphere, t, new Vector3(-0.035f, 0.01f, 0.085f), new Vector3(0.045f, 0.045f, 0.03f), Art.Mat("C_Black"));
                        Prim(PrimitiveType.Sphere, t, new Vector3(0.035f, 0.01f, 0.085f), new Vector3(0.045f, 0.045f, 0.03f), Art.Mat("C_Black"));
                        t.gameObject.AddComponent<SphereCollider>().radius = 0.09f;
                    }
                    else
                    {
                        t = Prim(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(0.09f, 0.06f, 0.09f), cup);
                        t.name = "Cup"; t.position = p;
                        var cc = t.GetComponent<Collider>(); if (cc) Destroy(cc);
                        t.gameObject.AddComponent<CapsuleCollider>();
                    }
                    t.rotation = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, 0);
                    foreach (var tr in t.GetComponentsInChildren<Transform>()) tr.gameObject.layer = Layers.Ragdoll;
                    var rb = t.gameObject.AddComponent<Rigidbody>();
                    rb.mass = 0.6f;
#if UNITY_6000_0_OR_NEWER
                    rb.linearDamping = 0.6f; rb.angularDamping = 0.8f;
#else
                    rb.drag = 0.6f; rb.angularDrag = 0.8f;
#endif
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    WorldLife.kickables.Add(rb);
                }
            }
        }

        /// <summary>Castle halls: a tall window high on a wall, daylight slanting through it onto the floor.</summary>
        void WindowLight(Room r, System.Random rng)
        {
            // pick the long wall without a door in its middle
            var c = r.Center;
            bool alongX = r.rect.width >= r.rect.height;
            float side = rng.NextDouble() < 0.5 ? -1 : 1;
            var wallPos = alongX ? new Vector3(c.x + ((float)rng.NextDouble() - 0.5f) * r.rect.width * 0.4f, r.height - 2.2f, side > 0 ? r.rect.yMax - 0.05f : r.rect.yMin + 0.05f)
                                 : new Vector3(side > 0 ? r.rect.xMax - 0.05f : r.rect.xMin + 0.05f, r.height - 2.2f, c.z + ((float)rng.NextDouble() - 0.5f) * r.rect.height * 0.4f);
            var inward = alongX ? new Vector3(0, 0, -side) : new Vector3(-side, 0, 0);
            if (r.Solid(new Vector3(wallPos.x, 0, wallPos.z) + inward * 0.6f, 0.5f)) return;   // that stretch of wall is walled in
            var sky = new Color(0.75f, 0.82f, 0.95f);
            // the glass: a bright pane in a dark frame
            var win = Prim(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(1.0f, 2.2f, 0.06f), Art.Glow(sky * 0.8f, 0.5f));   // dim enough not to bloom into a white slab
            win.position = wallPos; win.rotation = Quaternion.LookRotation(inward);
            var frame = Art.Color(new Color(0.05f, 0.045f, 0.04f), 0.3f, 0.6f);
            Prim(PrimitiveType.Cube, win, new Vector3(0, 0, -0.3f), new Vector3(0.06f, 1f, 1.5f), frame);
            Prim(PrimitiveType.Cube, win, new Vector3(0, 0.1f, -0.3f), new Vector3(1f, 0.04f, 1.5f), frame);
            // the shaft: a soft slanted beam down to the floor, and the patch of light it makes
            var floorSpot = wallPos + inward * (r.height * 0.75f);
            floorSpot.y = 0;
            var mid = (wallPos + floorSpot) / 2f;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "Light shaft"; beam.transform.SetParent(transform, false);
            beam.transform.position = mid;
            beam.transform.rotation = Quaternion.FromToRotation(Vector3.up, (wallPos - floorSpot).normalized);
            beam.transform.localScale = new Vector3(1.1f, (wallPos - floorSpot).magnitude / 2f, 0.6f);
            var bm = Art.Additive(new Color(1f, 0.95f, 0.85f, 0.035f)); bm.mainTexture = Fx.Soft;   // faint: up close it read as a solid white bar
            var br = beam.GetComponent<Renderer>(); br.sharedMaterial = bm; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var spot = new GameObject("Window light").AddComponent<Light>();
            spot.transform.SetParent(transform, false);
            spot.type = LightType.Spot; spot.color = new Color(1f, 0.95f, 0.85f); spot.intensity = 2.2f; spot.range = r.height * 2f; spot.spotAngle = 38f;
            spot.transform.position = wallPos; spot.transform.rotation = Quaternion.LookRotation(floorSpot - wallPos);
            spot.shadows = Quality.preset >= 2 && !AutoTest.Running ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>Damp areas: the stone floor is glossier, so torches and probes show in it.</summary>
        Material Damp(Material m)
        {
            float d = biome.look == Area.Catacombs ? 0.35f : biome.look == Area.Castle ? 0.15f : 0f;
            if (!m || d <= 0 || !m.HasProperty("_GlossMapScale")) return m;
            m = new Material(m);
            m.SetFloat("_GlossMapScale", Mathf.Min(1f, m.GetFloat("_GlossMapScale") + d));
            m.SetFloat("_Glossiness", Mathf.Min(1f, m.GetFloat("_Glossiness") + d));
            return m;
        }

        /// <summary>
        /// Indoor light pass: a soft fill in every room and corridor (vertex lights: cheap, no hard edges) so
        /// nothing is pitch black between torches, and a reflection probe per room so wet stone and metal
        /// mirror the torches and walls around them.
        /// </summary>
        void IndoorLighting()
        {
            var fillCol = biome.look switch
            {
                Area.Forge => new Color(0.85f, 0.62f, 0.48f),
                Area.Catacombs => new Color(0.75f, 0.68f, 0.55f),
                _ => new Color(1f, 0.72f, 0.48f),
            };
            void Fill(Vector3 p, float range, float intensity)
            {
                var l = new GameObject("Fill").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.position = p;
                l.type = LightType.Point; l.color = fillCol; l.range = range; l.intensity = intensity;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForceVertex;
            }
            foreach (var r in castle.rooms)
            {
                float span = Mathf.Max(r.rect.width, r.rect.height);
                // a soft fill so nothing is black, low enough that the torches make warm pools and the corners stay dim
                Fill(r.Center + Vector3.up * (r.height * 0.6f), span * 0.75f, r.type == RoomType.Boss ? 0.7f : 0.48f);
                if (Quality.preset >= 1) probes.Add(RoomProbe(r));
            }
            foreach (var c in castle.corridors)
                Fill(new Vector3(c.rect.center.x, 2.4f, c.rect.center.y), Mathf.Max(c.rect.width, c.rect.height) * 0.7f, 0.35f);
            if (probes.Count > 0) StartCoroutine(RenderProbes());
        }

        readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();

        ReflectionProbe RoomProbe(Room r)
        {
            var p = new GameObject("RoomProbe").AddComponent<ReflectionProbe>();
            p.transform.SetParent(transform, false);
            p.transform.position = r.Center + Vector3.up * 1.6f;
            p.size = new Vector3(r.rect.width, r.height, r.rect.height) + Vector3.one * 0.5f;
            p.center = new Vector3(0, r.height / 2f - 1.6f, 0);
            p.boxProjection = true;
            p.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            p.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.resolution = Quality.preset >= 2 ? 128 : 64;
            p.cullingMask = 1 << Layers.World;
            p.hdr = true;
            p.intensity = 1f;
            p.blendDistance = 1.5f;
            p.importance = 2;
            return p;
        }

        /// <summary>One probe per frame after the floor is built, so the lights and props are in place.</summary>
        System.Collections.IEnumerator RenderProbes()
        {
            yield return null;
            yield return null;
            foreach (var p in probes)
            {
                if (!p) yield break;
                p.RenderProbe();
                yield return null;
            }
        }

        void WallBox(MeshB b, Vector3 min, Vector3 max)
        {
            b.Box(min, max);
            Collider((min + max) / 2, max - min);
        }

        bool barrierLayer;   // set while building invisible outdoor walls

        void Collider(Vector3 center, Vector3 size)
        {
            var go = new GameObject("col");
            if (barrierLayer) go.layer = Layers.Barrier;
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
            if (outdoor && biome.look != Area.Courtyard) return;   // no walls to hang torches on outdoors
            float len = hi - lo - 2 * Thick;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 7.5f));
            if (!outdoor)
            {
                // indoor walls: a plinth along the foot, pilasters between the torches and frames round the doors,
                // so the walls have depth instead of one flat face
                void Inset(float s0, float s1, float y0, float y1, float depth, bool solid)
                {
                    if (s1 - s0 < 0.05f) return;
                    var p0 = Pt(s0, y0, 0); var p1 = Pt(s1, y1, -depth);
                    if (solid) WallBox(b, Vector3.Min(p0, p1), Vector3.Max(p0, p1)); else b.Box(Vector3.Min(p0, p1), Vector3.Max(p0, p1));
                }
                float plo = lo + Thick, phi = hi - Thick, pc = plo;
                foreach (var (c0, c1) in cuts) { Inset(pc, c0 - 0.25f, 0, 0.45f, 0.12f, false); pc = c1 + 0.25f; }
                Inset(pc, phi, 0, 0.45f, 0.12f, false);
                for (int i = 1; i < n; i++)
                {
                    float s = plo + i * len / n;
                    bool nearDoor = false;
                    foreach (var (c0, c1) in cuts) if (s > c0 - 1.6f && s < c1 + 1.6f) nearDoor = true;
                    if (nearDoor) continue;
                    Inset(s - 0.42f, s + 0.42f, 0, 0.7f, 0.5f, true);            // base
                    Inset(s - 0.32f, s + 0.32f, 0.7f, h - 0.6f, 0.36f, true);     // shaft
                    Inset(s - 0.45f, s + 0.45f, h - 0.6f, h - 0.35f, 0.5f, false); // capital
                }
                foreach (var (c0, c1) in cuts)
                {
                    Inset(c0 - 0.3f, c0, 0, DoorH + 0.6f, 0.22f, true);
                    Inset(c1, c1 + 0.3f, 0, DoorH + 0.6f, 0.22f, true);
                    if (h > DoorH + 0.9f) Inset(c0 - 0.3f, c1 + 0.3f, DoorH + 0.35f, DoorH + 0.7f, 0.24f, false);
                }
            }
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
            if (biome.look == Area.Catacombs)
            {
                // an iron candle sconce on the wall (the candles stand in its tray, not in the air)
                Dressing.Sconce(transform, pos - Vector3.up * 0.9f + facing * 0.02f, facing, 3);
                var cl = new GameObject("Light").AddComponent<Light>();
                cl.transform.SetParent(transform, false); cl.transform.position = pos - Vector3.up * 0.5f + facing * 0.6f;
                cl.type = LightType.Point; cl.color = new Color(1f, 0.68f, 0.38f); cl.range = 7f; cl.intensity = 1.3f; cl.shadows = LightShadows.None;
                cl.gameObject.AddComponent<Flicker>();
                return;
            }
            var t = new GameObject("Torch").transform;
            t.SetParent(transform, false);
            t.position = pos;
            t.rotation = Quaternion.LookRotation(facing);
            var iron = Art.Iron(0.4f);
            var wood = Art.Tex("dark_wooden_planks", new Color(0.55f, 0.42f, 0.32f), 0.3f);
            Prim(PrimitiveType.Cube, t, new Vector3(0, -0.05f, 0.015f), new Vector3(0.12f, 0.34f, 0.03f), iron);          // wall plate
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, -0.02f, 0.1f), new Vector3(0.022f, 0.08f, 0.022f), iron).localRotation = Quaternion.Euler(90, 0, 0);
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.06f, 0.18f), new Vector3(0.11f, 0.03f, 0.11f), iron).localRotation = Quaternion.Euler(25, 0, 0);   // ring holder
            var stick = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.08f, 0.2f), new Vector3(0.06f, 0.28f, 0.06f), wood);
            stick.localRotation = Quaternion.Euler(25, 0, 0);
            var head = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.33f, 0.31f), new Vector3(0.09f, 0.08f, 0.09f), Art.Tex("rough_linen", new Color(0.18f, 0.12f, 0.08f), 0.5f));
            head.localRotation = Quaternion.Euler(25, 0, 0);
            Dressing.Soot(transform, pos + Vector3.up * 0.35f, facing, 0.7f, 1.5f);
            var flame = Fx.Flame(t, new Vector3(0, 0.42f, 0.3f), 0.55f);
            Sfx.Loop("loop_torch", t, new Vector3(0, 0.42f, 0.3f), 0.16f, 1f, 7f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(t, false);
            light.transform.localPosition = new Vector3(0, 0.5f, 0.6f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.32f);
            light.range = 9f;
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
            Decor(r, root, rng);

            // gates on fight rooms
            if (r.Gated)
            {
                var list = new List<Gate>();
                foreach (var d in r.doors)
                {
                    if (outdoor && biome.look != Area.Courtyard) { list.Add(Barrier(root, d)); continue; }
                    var gt = Art.Prop("large_iron_gate", DoorH + 0.4f, root, d.pos - d.outward * 0.5f, Quaternion.LookRotation(d.outward).eulerAngles.y);
                    var b = Art.Bounds(gt);
                    float wide = Mathf.Max(b.size.x, b.size.z);
                    if (wide > 0.1f) gt.transform.localScale = new Vector3(Castle.CorridorWidth / wide, 1, 1) * 1f;
                    var g = gt.AddComponent<Gate>();
                    var col = gt.AddComponent<BoxCollider>();
                    col.center = new Vector3(0, DoorH / 2, 0);
                    col.size = new Vector3(Castle.CorridorWidth * (wide > 0.1f ? wide / Castle.CorridorWidth : 1), DoorH, 0.5f);
                    g.Init(col, outdoor ? -4.9f : 4.4f);   // courtyard walls are low: the gate sinks into the ground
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
                if (biome.look == Area.Catacombs)
                {
                    if (roll < 0.4) Sarcophagus(root, p, k.x > 0 ? 90 : -90);
                    else if (roll < 0.7) { Candles(root, p, 5); Urn(root, p + new Vector3(-k.x * 1.1f, 0, 0.3f), rng); }
                    else { Urn(root, p, rng); Urn(root, p + new Vector3(-k.x * 0.8f, 0, 0.1f), rng); Urn(root, p + new Vector3(-k.x * 0.3f, 0, -k.z * 0.7f), rng); }
                    continue;
                }
                if (biome.look == Area.Forge) { if (roll < 0.45) Anvil(root, p, rng); else { Barrel(root, p, rng); Crate(root, p + new Vector3(-k.x * 1.1f, 0, 0), 0.62f, rng); } continue; }
                if (roll < 0.35) { Barrel(root, p, rng); Barrel(root, p + new Vector3(-k.x * 1.0f, 0, 0.2f), rng); }
                else if (roll < 0.6) { Crate(root, p, 0.62f, rng); Crate(root, p + Vector3.up * 0.62f, 0.45f, rng); }
                else if (roll < 0.8) Art.Prop("wooden_candlestick", 1.5f, root, p, 0);
                else { var yaw = k.x > 0 ? -90f : 90f; Art.Prop("wooden_bookshelf_worn", 2.4f, root, p + new Vector3(k.x * 0.5f, 0, 0), yaw); }
            }

            if (biome.Act2) Act2Room(r, root, rng);
            Critters.Room(r, root, biome, outdoor, castle.seed + castle.floor * 31);
            CeilingCrack(r, root);
            if (outdoor) OutdoorRoom(r, root, rng);
            else if (r.type != RoomType.Boss && r.type != RoomType.Combat && r.type != RoomType.Elite && r.type != RoomType.Arena)
                CeilingLight(r, root, rng, 1.5f, 16, 1.7f);
            switch (r.type)
            {
                case RoomType.Start:
                    if (outdoor) Campfire(root, c + new Vector3(0, 0, hd * 0.45f));
                    else Breakables.Mark(Art.Prop("gothic_statue", 3.2f, root, c + new Vector3(0, 0, hd - 2f), 180), 0.6f, 4, StoneDust);
                    break;
                case RoomType.Merchant: Merchant(r, root); break;
                case RoomType.Smithy: Smithy(r, root); break;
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
                case RoomType.Boss when outdoor || biome.look != Area.Castle:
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
            ClearSolid(root, r);
        }

        /// <summary>Hanging light: chandelier in the castle, a fire basket in the forge, candles in the catacombs.</summary>
        Light CeilingLight(Room r, Transform root, System.Random rng, float size, float range, float intensity)
        {
            var c = r.Center;
            Color col = new Color(1f, 0.62f, 0.34f);
            GameObject chandelier = null;
            if (biome.look == Area.Castle) chandelier = Art.Prop("Chandelier_01", size, root, c + Vector3.up * (r.height - 2.0f), rng.Next(90));
            else if (biome.look == Area.Forge)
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
            Breakables.MarkChandelier(chandelier, l);   // a blast beneath brings it down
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

        // ---- breakable props (Breakables) ----
        static readonly Color WoodDust = new Color(0.45f, 0.36f, 0.26f, 0.7f), ClayDust = new Color(0.55f, 0.45f, 0.36f, 0.7f), StoneDust = new Color(0.55f, 0.55f, 0.53f, 0.7f);
        void Barrel(Transform root, Vector3 p, System.Random rng)
        {
            var go = Art.Prop("wine_barrel_01", 1.1f, root, p, rng.Next(360));
            // about one barrel in five is a powder keg (red staves, a fuse): strike it and get clear
            if (rng.NextDouble() < 0.2) Breakables.MarkKeg(go);
            else Breakables.Mark(go, 0.45f, 1, WoodDust);
        }
        void Crate(Transform root, Vector3 p, float size, System.Random rng) => Breakables.Mark(Art.Prop("wooden_crate_01", size, root, p, rng.Next(360)), size * 0.6f, 1, WoodDust);

        /// <summary>Clay burial urn: a squat body and a neck.</summary>
        void Urn(Transform root, Vector3 p, System.Random rng)
        {
            float s = 0.75f + (float)rng.NextDouble() * 0.4f;
            // real clay vases when they're in the build, else a simple turned shape
            string[] vases = { "ceramic_vase_02", "ceramic_vase_03", "antique_ceramic_vase_01", "planter_pot_clay" };
            string vn = vases[rng.Next(vases.Length)];
            if (Art.HasModel(vn))
            {
                Breakables.Mark(Art.Prop(vn, 0.7f * s, root, p, rng.Next(360)), 0.3f * s, 1, ClayDust);
                return;
            }
            var clay = Art.Color(new Color(0.42f, 0.3f, 0.22f) * (0.8f + (float)rng.NextDouble() * 0.3f), 0.18f, 0f);
            var u = new GameObject("Urn").transform;
            u.SetParent(root, false); u.position = p;
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(u, false);
            body.transform.localPosition = new Vector3(0, 0.33f * s, 0);
            body.transform.localScale = new Vector3(0.5f, 0.62f, 0.5f) * s;
            body.GetComponent<Renderer>().sharedMaterial = clay;
            var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(neck.GetComponent<Collider>());
            neck.transform.SetParent(u, false);
            neck.transform.localPosition = new Vector3(0, 0.68f * s, 0);
            neck.transform.localScale = new Vector3(0.24f, 0.07f, 0.24f) * s;
            neck.GetComponent<Renderer>().sharedMaterial = clay;
            Breakables.Mark(u.gameObject, 0.3f * s, 1, ClayDust);
        }

        void Candles(Transform root, Vector3 p, int n, float ring = 0.35f)
        {
            int seed = Mathf.RoundToInt(p.x * 13 + p.z * 7);
            if (Art.HasModel("brass_candleholders") && n >= 4 && seed % 3 == 0)
            {
                // a standing candelabrum among them
                Art.PropPart("brass_candleholders", "_03", 0.9f, root, p, seed % 360);
                n -= 3;
            }
            Dressing.CandleCluster(root, p, n, ring, seed);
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
                    var ll = PointLight(transform, lp, new Color(1f, 0.4f, 0.12f), 6f, 1.4f);
                    ll.gameObject.AddComponent<Flicker>();
                    Sfx.Loop("loop_lava", ll.transform, Vector3.down * 0.5f, 0.25f, 1.5f, 9f);
                }
            }
            int nLo = 0, nHi = 0;
            foreach (var d in r.doors) { if (d.outward.z < -0.9f) nLo++; if (d.outward.z > 0.9f) nHi++; }
            if (nLo == 0) Strip(Rect.MinMaxRect(rect.xMin + 1.2f, rect.yMin + 0.25f, rect.xMax - 1.2f, rect.yMin + 0.85f));
            if (nHi == 0) Strip(Rect.MinMaxRect(rect.xMin + 1.2f, rect.yMax - 0.85f, rect.xMax - 1.2f, rect.yMax - 0.25f));
        }

        // ------------------------------------------------------------ special encounters

        /// <summary>The blacksmith: an anvil, a glowing forge, the smith at work, three services.</summary>
        void Smithy(Room r, Transform root)
        {
            var c = r.Center;
            var rng = new System.Random(r.index * 31 + 7);
            var at = c + new Vector3(0, 0, 1.4f);
            Anvil(root, at, rng);
            var smith = new GameObject("Smith").transform;
            smith.SetParent(root, false); smith.position = at + new Vector3(0, 0, 1.1f); smith.rotation = Quaternion.Euler(0, 180, 0);
            var npc = CharacterRig.Create(smith, "K_Captain", 1.05f, "ornate_medieval_mace", null);
            npc.Loop("Mining_Loop", 0.8f);
            smith.gameObject.AddComponent<SmithSparks>().Init(at + Vector3.up * 0.85f);
            Art.Prop("wooden_crate_01", 0.7f, root, at + new Vector3(-2.4f, 0, 1.2f), 30);
            Art.Prop("wine_barrel_01", 1.0f, root, at + new Vector3(2.6f, 0, 1.0f), 10);
            // racks with a blade, a shield and a hammer as the three services
            string[] goods = { "ornate_medieval_mace", "kite_shield", "wooden_axe" };
            for (int i = 0; i < 3; i++)
            {
                var wp = c + new Vector3(-2.4f + i * 2.4f, 0, -1.6f);
                Prim(PrimitiveType.Cube, root, wp + new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 0.6f), Art.Mat("T_dark_wooden_planks"));
                var item = Art.Prop(goods[i], i == 1 ? 0.8f : 0.7f, root, wp + new Vector3(0, 0.95f, 0), 80, false).transform;
                // laid out on the block: the shield face up, the weapons flat along it
                if (i == 1) item.rotation = Quaternion.FromToRotation(CampView.ThinAxis(item), Vector3.up) * item.rotation;
                else item.rotation = Quaternion.FromToRotation(CampView.LongAxis(item), Vector3.right) * item.rotation;
                CampView.SitOn(item, wp.y + 0.9f);
                var spot = new GameObject("Service " + i).transform; spot.SetParent(root, false); spot.position = wp + Vector3.back * 0.9f;
                AddPoint(r.index, i, spot);
            }
            PointLight(root, c + new Vector3(0, 3.2f, 0), new Color(1f, 0.7f, 0.45f), 12, 1.4f);
        }

        // ------------------------------------------------------------ lore pages: one somewhere on each floor (read on your own)

        public class LorePage { public Transform t; public int page; public bool taken; }
        public readonly List<LorePage> lorePages = new List<LorePage>();

        void PlaceLore()
        {
            var rng = new System.Random(castle.seed * 13 + castle.floor * 977 + 5);
            if (rng.NextDouble() > 0.85) return;
            var rooms = castle.rooms.FindAll(x => x.type != RoomType.Boss && x.type != RoomType.Start);
            if (rooms.Count == 0) return;
            var r = rooms[rng.Next(rooms.Count)];
            for (int tries = 0; tries < 30; tries++)
            {
                var p = new Vector3(Mathf.Lerp(r.rect.xMin + 2f, r.rect.xMax - 2f, (float)rng.NextDouble()), 0, Mathf.Lerp(r.rect.yMin + 2f, r.rect.yMax - 2f, (float)rng.NextDouble()));
                if (!castle.Walkable(p)) continue;
                var t = new GameObject("LorePage").transform; t.SetParent(transform, false); t.position = p;
                // a small lectern with a pale page and a faint glow
                var wood = Art.Mat("T_dark_wooden_planks");
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.45f, 0), new Vector3(0.12f, 0.45f, 0.12f), wood);
                var top = Prim(PrimitiveType.Cube, t, new Vector3(0, 0.95f, 0), new Vector3(0.6f, 0.05f, 0.45f), wood);
                top.localRotation = Quaternion.Euler(-25, 0, 0);
                var page = Prim(PrimitiveType.Cube, t, new Vector3(0, 0.99f, 0.01f), new Vector3(0.36f, 0.01f, 0.28f), Art.Glow(new Color(1f, 0.92f, 0.75f), 1.3f));
                page.localRotation = Quaternion.Euler(-25, 0, 0);
                PointLight(t, new Vector3(0, 1.5f, 0), new Color(1f, 0.85f, 0.6f), 4f, 0.9f);
                Fx.Embers(t, Vector3.up * 1f, 0.3f, new Color(1f, 0.85f, 0.5f));
                lorePages.Add(new LorePage { t = t, page = Lore.Next(rng) });
                break;
            }
        }

        void Merchant(Room r, Transform root)
        {
            var c = r.Center;
            var wood = Art.Mat("T_dark_wooden_planks");
            var stall = new GameObject("Merchant").transform;
            stall.SetParent(root, false); stall.position = c + new Vector3(0, 0, 1.6f);
            // a covered stall: counter, four posts, a cloth canopy
            Prim(PrimitiveType.Cube, stall, new Vector3(0, 0.45f, -0.6f), new Vector3(4.6f, 0.9f, 1.0f), wood);
            Prim(PrimitiveType.Cube, stall, new Vector3(0, 0.93f, -0.6f), new Vector3(4.8f, 0.06f, 1.15f), wood);
            foreach (var x in new[] { -2.3f, 2.3f })
                foreach (var z in new[] { -1.15f, 1.1f })
                    Prim(PrimitiveType.Cylinder, stall, new Vector3(x, 1.4f, z), new Vector3(0.1f, 1.4f, 0.1f), wood);
            var cloth = Art.Mat("C_Cloth_Red");
            var canopy = Prim(PrimitiveType.Cube, stall, new Vector3(0, 2.85f, 0), new Vector3(5.0f, 0.05f, 2.7f), cloth);
            canopy.localRotation = Quaternion.Euler(-8, 0, 0);
            for (int i = 0; i < 9; i++)   // scalloped edge
                Prim(PrimitiveType.Cube, stall, new Vector3(-2.2f + i * 0.55f, 2.62f, -1.38f), new Vector3(0.5f, 0.35f, 0.03f), cloth);
            var col = stall.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.5f, -0.6f); col.size = new Vector3(4.6f, 1f, 1f);
            // the merchant: hooded, behind the counter, lantern in hand
            var keeper = new GameObject("Keeper").transform;
            keeper.SetParent(stall, false); keeper.localPosition = new Vector3(0, 0, 0.35f); keeper.localRotation = Quaternion.Euler(0, 180, 0);
            var npc = CharacterRig.Create(keeper, "K_Bandit", 1f, null, "Lantern_01");
            npc.Loop("Idle_Lantern_Loop");
            Art.Prop("wine_barrel_01", 1.0f, stall, stall.position + new Vector3(-1.7f, 0, 0.7f), 20);
            Art.Prop("wooden_crate_01", 0.6f, stall, stall.position + new Vector3(1.8f, 0, 0.8f), 70);
            PointLight(stall, new Vector3(0, 2.3f, -0.6f), new Color(1f, 0.75f, 0.45f), 9, 1.9f).gameObject.AddComponent<Flicker>();
            // three wares on the counter: healing draught, relic, weapon
            var cols = new[] { new Color(1f, 0.2f, 0.2f), new Color(1f, 0.8f, 0.3f), new Color(0.6f, 0.85f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                var wp = stall.position + new Vector3(-1.5f + i * 1.5f, 0.96f, -0.6f);
                var spot = new GameObject("Ware " + i).transform; spot.SetParent(root, false); spot.position = wp - Vector3.up * 0.96f + Vector3.back * 0.9f;
                if (i == 2) Art.Prop("ornate_medieval_mace", 0.75f, root, wp + Vector3.up * 0.05f, 80, false).transform.rotation = Quaternion.Euler(0, 80, 90);
                else
                {
                    // a little bottle or a glowing relic on a cushion
                    if (i == 0)
                    {
                        Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.16f, 0.12f, 0.16f), Art.Glow(cols[i], 1.6f)).position = wp + Vector3.up * 0.12f;
                        Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.05f, 0.08f, 0.05f), wood).position = wp + Vector3.up * 0.3f;
                    }
                    else
                    {
                        Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.34f, 0.06f, 0.34f), Art.Mat("C_Cloth_Purple")).position = wp + Vector3.up * 0.03f;
                        var gem = Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * 0.18f, Art.Glow(cols[i], 2f));
                        gem.position = wp + Vector3.up * 0.15f;
                        Fx.Embers(gem, Vector3.zero, 0.15f, cols[i]);
                    }
                }
                AddPoint(r.index, i, spot);
            }
        }

        // ------------------------------------------------------------ indoor decoration

        Material boneM;
        Material Bone => boneM ? boneM : (boneM = Art.Mat("C_Bone"));

        void Skull(Transform root, Vector3 p, float s, float yaw)
        {
            var t = new GameObject("Skull").transform; t.SetParent(root, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.1f, 0) * s, new Vector3(0.2f, 0.19f, 0.23f) * s, Bone);
            Prim(PrimitiveType.Cube, t, new Vector3(0, 0.02f, 0.06f) * s, new Vector3(0.12f, 0.06f, 0.1f) * s, Bone);
            var hole = Art.Mat("C_Black");
            foreach (var x in new[] { -0.045f, 0.045f }) Prim(PrimitiveType.Sphere, t, new Vector3(x, 0.11f, 0.095f) * s, new Vector3(0.05f, 0.045f, 0.03f) * s, hole);
        }

        void BonePile(Transform root, Vector3 p, System.Random rng, float size)
        {
            int n = 8 + rng.Next(8);
            for (int i = 0; i < n; i++)
            {
                var off = new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * size;
                var b = Prim(PrimitiveType.Capsule, root, Vector3.zero, new Vector3(0.06f, 0.22f + (float)rng.NextDouble() * 0.12f, 0.06f), Bone);
                b.position = p + off + Vector3.up * (0.03f + (float)rng.NextDouble() * 0.05f * size);
                b.rotation = Quaternion.Euler(85 + rng.Next(10), rng.Next(360), rng.Next(10));
            }
            for (int i = 0; i < 2 + rng.Next(2); i++)
                Skull(root, p + new Vector3((float)rng.NextDouble() - 0.5f, 0.05f, (float)rng.NextDouble() - 0.5f) * size * 0.8f, 1.1f, rng.Next(360));
        }

        /// <summary>Points along the inside of a room's walls (skipping doors), facing into the room.</summary>
        IEnumerable<(Vector3 pos, Vector3 inward)> WallSpots(Room r, float step, float inset)
        {
            var rc = r.rect;
            foreach (var side in new[] { (new Vector3(rc.xMin, 0, rc.yMin), Vector3.right, Vector3.forward, rc.width), (new Vector3(rc.xMin, 0, rc.yMax), Vector3.right, Vector3.back, rc.width),
                                         (new Vector3(rc.xMin, 0, rc.yMin), Vector3.forward, Vector3.right, rc.height), (new Vector3(rc.xMax, 0, rc.yMin), Vector3.forward, Vector3.left, rc.height) })
            {
                var (a, along, inward, len) = side;
                for (float s = step * 0.6f; s < len - step * 0.4f; s += step)
                {
                    var p = a + along * s + inward * inset;
                    if (Near(r, p, 2.6f)) continue;
                    yield return (p, inward);
                }
            }
        }

        void Decor(Room r, Transform root, System.Random rng)
        {
            if (outdoor) return;
            var c = r.Center;
            bool big = r.type == RoomType.Combat || r.type == RoomType.Elite || r.type == RoomType.Boss || r.type == RoomType.Arena || r.type == RoomType.Ambush;
            switch (biome.look)
            {
                case Area.Catacombs:
                    {
                        // burial niches with skulls along the walls, bone piles and rubble on the floor
                        var dark = Art.Color(new Color(0.03f, 0.025f, 0.02f), 0f);
                        int k = 0;
                        foreach (var (p, inward) in WallSpots(r, 3.2f, 0.18f))
                        {
                            if (k++ % 2 == 1) continue;
                            for (int row = 0; row < 2; row++)
                            {
                                var np = p + Vector3.up * (0.9f + row * 1.15f);
                                var niche = Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(1.2f, 0.75f, 0.06f), dark);
                                niche.position = np - inward * 0.12f; niche.rotation = Quaternion.LookRotation(inward);
                                // a carved stone frame, so it reads as a hollow in the wall
                                var stone = Art.Mat(biome.wall);
                                foreach (var (o, sz) in new[] { (new Vector3(0, 0.43f, 0), new Vector3(1.5f, 0.14f, 0.3f)), (new Vector3(0, -0.43f, 0), new Vector3(1.5f, 0.12f, 0.36f)),
                                                               (new Vector3(-0.68f, 0, 0), new Vector3(0.14f, 0.75f, 0.3f)), (new Vector3(0.68f, 0, 0), new Vector3(0.14f, 0.75f, 0.3f)) })
                                {
                                    var f = Prim(PrimitiveType.Cube, root, Vector3.zero, sz, stone);
                                    f.rotation = niche.rotation; f.position = np + niche.rotation * o;
                                }
                                Skull(root, np - Vector3.up * 0.3f + inward * 0.05f, 1.3f, Quaternion.LookRotation(inward).eulerAngles.y + rng.Next(-30, 30));
                                if (rng.NextDouble() < 0.6) BonePile(root, np - Vector3.up * 0.36f + inward * 0.02f, rng, 0.5f);
                            }
                        }
                        int piles = big ? 4 : 2;
                        for (int i = 0; i < piles; i++)
                        {
                            var p = new Vector3(r.rect.xMin + 2 + (float)rng.NextDouble() * (r.rect.width - 4), 0, r.rect.yMin + 2 + (float)rng.NextDouble() * (r.rect.height - 4));
                            if (Near(r, p, 3f) || (p - c).magnitude < 3f) continue;
                            if (rng.NextDouble() < 0.5) BonePile(root, p, rng, 1.2f);
                            else for (int j = 0; j < 3; j++) Art.Prop("rock_07", 0.25f + (float)rng.NextDouble() * 0.35f, root, p + new Vector3(j * 0.5f - 0.5f, 0, (float)rng.NextDouble() * 0.6f), rng.Next(360), false);
                        }
                        Chains(root, r, rng, 3);
                        Cobwebs(r, root, rng, 0.85f);
                        break;
                    }
                case Area.Forge:
                    Chains(root, r, rng, 5);
                    for (int i = 0; i < 3; i++)
                    {
                        var p = new Vector3(r.rect.xMin + 2 + (float)rng.NextDouble() * (r.rect.width - 4), 0, r.rect.yMin + 2 + (float)rng.NextDouble() * (r.rect.height - 4));
                        if (Near(r, p, 3f) || (p - c).magnitude < 3f) continue;
                        for (int j = 0; j < 3; j++) Art.Prop("rock_07", 0.3f + (float)rng.NextDouble() * 0.4f, root, p + new Vector3(j * 0.6f - 0.6f, 0, (float)rng.NextDouble() * 0.6f), rng.Next(360), false);
                    }
                    break;
                case Area.Castle:
                    {
                        // banners on the walls, a carpet to the centre, statues in big rooms
                        int k = 0;
                        foreach (var (p, inward) in WallSpots(r, 5.5f, 0.32f))
                            if (k++ % 2 == 0) Banner(root, p, inward, Mathf.Min(r.height - 1.2f, 5.6f), rng);
                        Cobwebs(r, root, rng, 0.3f);
                        if (big && r.doors.Count > 0)
                        {
                            var d = r.doors[rng.Next(r.doors.Count)];
                            var from = d.pos - d.outward * 1f; var to = c - d.outward * 0f;
                            var run = Hero.Flat(to - from);
                            var rug = Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(2.2f, 0.02f, run.magnitude), Art.Mat("C_Cloth_Red"));
                            rug.position = (from + to) / 2 + Vector3.up * 0.011f; rug.rotation = Quaternion.LookRotation(run);
                            foreach (var sgn in new[] { -1f, 1f })
                            {
                                var trim = Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.12f, 0.025f, run.magnitude), Art.Mat("C_Gold"));
                                trim.position = rug.position + rug.right * sgn * 1.05f; trim.rotation = rug.rotation;
                            }
                        }
                        if (big && r.rect.width >= 20 && r.type != RoomType.Boss)
                            foreach (var kk in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, 1) })
                            {
                                var p = c + new Vector3(kk.x * (r.rect.width / 2 - 2.4f), 0, kk.z * (r.rect.height / 2 - 2.4f));
                                if (Near(r, p, 3f)) continue;
                                Art.Prop("gothic_statue", 2.8f, root, p, Quaternion.LookRotation(Hero.Flat(c - p)).eulerAngles.y);
                                Collider(p + Vector3.up * 1.4f, new Vector3(1.2f, 2.8f, 1.2f));
                            }
                        break;
                    }
            }
        }

        /// <summary>
        /// Age on the stone: cracked and stained floor, damp creeping up the foot of the walls (crypts), soot along
        /// the walls by the lava (forge).
        /// </summary>
        void Wear(Room r, System.Random rng)
        {
            var root = transform;
            int cracks = 2 + rng.Next(3);
            for (int i = 0; i < cracks; i++)
            {
                var p = new Vector3(r.rect.xMin + 1.5f + (float)rng.NextDouble() * (r.rect.width - 3f), 0.012f, r.rect.yMin + 1.5f + (float)rng.NextDouble() * (r.rect.height - 3f));
                Dressing.GroundDecal(root, p, 2f + (float)rng.NextDouble() * 2.5f, rng.Next(360), "road_cracks", new Color(0.5f, 0.45f, 0.4f, 0.7f));
            }
            if (biome.look != Area.Catacombs && biome.look != Area.Forge) return;
            var tint = biome.look == Area.Catacombs ? new Color(0.12f, 0.14f, 0.08f, 0.55f) : new Color(0f, 0f, 0f, 0.6f);
            foreach (var (p, inward) in WallSpots(r, 2.6f, 0.03f))
            {
                if (rng.NextDouble() < 0.45) continue;
                // the soot texture rises from its foot: on a wall it is a stain climbing from the floor
                float w = 1.2f + (float)rng.NextDouble() * 1.6f, h = 0.9f + (float)rng.NextDouble() * 1.3f;
                Dressing.Stain(root, p + inward * 0.02f, inward, w, h, tint);
            }
        }

        /// <summary>Webs across the upper corners of a room (and low ones in a few lower corners).</summary>
        void Cobwebs(Room r, Transform root, System.Random rng, float chance)
        {
            var rr = r.rect;
            var corners = new[] { (new Vector3(rr.xMin, 0, rr.yMin), Vector3.right, Vector3.forward), (new Vector3(rr.xMax, 0, rr.yMin), Vector3.left, Vector3.forward),
                                  (new Vector3(rr.xMin, 0, rr.yMax), Vector3.right, Vector3.back), (new Vector3(rr.xMax, 0, rr.yMax), Vector3.left, Vector3.back) };
            foreach (var (pt, a, b) in corners)
            {
                if (rng.NextDouble() < chance)
                    Dressing.Cobweb(root, pt + Vector3.up * (r.height - 0.02f) + (a + b) * 0.03f, a, b, 1.2f + (float)rng.NextDouble() * 1.3f);
                if (rng.NextDouble() < chance * 0.35f)
                    Dressing.Cobweb(root, pt + Vector3.up * (0.9f + (float)rng.NextDouble() * 0.6f) + (a + b) * 0.03f, a, b, 0.5f + (float)rng.NextDouble() * 0.4f);
            }
        }

        void Chains(Transform root, Room r, System.Random rng, int n)
        {
            var iron = Art.Color(new Color(0.07f, 0.065f, 0.06f), 0.5f, 0.85f);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(r.rect.xMin + 1.5f + (float)rng.NextDouble() * (r.rect.width - 3), 0, r.rect.yMin + 1.5f + (float)rng.NextDouble() * (r.rect.height - 3));
                float len = 1.2f + (float)rng.NextDouble() * 2.2f;
                // a hanging chain ending in a hook, swinging from the ceiling
                var pivot = new GameObject("Chain").transform; pivot.SetParent(root, false); pivot.position = p + Vector3.up * r.height;
                Dressing.Chain(pivot, pivot.position, len, true, 1.4f);
                var plate = Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(0.16f, 0.02f, 0.16f), Art.Iron());   // ceiling ring
                plate.localPosition = Vector3.down * 0.01f;
                var sw = pivot.gameObject.AddComponent<Sway>(); sw.axisHint = (float)rng.NextDouble() < 0.5f ? Vector3.right : Vector3.forward; sw.breeze = 1.2f; sw.stiffness = 4f;
            }
        }

        void Banner(Transform root, Vector3 p, Vector3 inward, float top, System.Random rng)
        {
            // a cloth banner hung from an iron rod on the wall, gently moving in the draught
            var t = new GameObject("Banner").transform; t.SetParent(root, false);
            t.position = p + Vector3.up * top; t.rotation = Quaternion.LookRotation(inward);
            var rod = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0, 0.06f), new Vector3(0.04f, 0.72f, 0.04f), Art.Iron());
            rod.localRotation = Quaternion.Euler(0, 0, 90);
            foreach (var x in new[] { -0.72f, 0.72f }) Prim(PrimitiveType.Sphere, t, new Vector3(x, 0, 0.06f), Vector3.one * 0.07f, Art.Iron());
            string crest = biome.look == Area.Catacombs || biome.look == Area.Forge ? "skull" : rng.NextDouble() < 0.75 ? "crown" : "skull";
            Dressing.Banner(t, t.TransformPoint(new Vector3(0, -0.03f, 0.1f)), inward, 1.25f, 3.1f, crest, 0.25f);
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
            // the edge of an old fighting ring, scorched into the floor
            Fx.Ring(c + Vector3.up * 0.01f, half * 0.7f, new Color(0.25f, 0.06f, 0.03f, 0.55f), 1e6f, false, root);
        }

        /// <summary>An iron brazier on three legs: a deep bowl of glowing coals with a fire in it.</summary>
        void Brazier(Transform root, Vector3 p, float size)
        {
            var t = new GameObject("Brazier").transform; t.SetParent(root, false); t.position = p;
            float s = Mathf.Clamp(size / 0.55f, 0.8f, 1.4f);
            var iron = Art.Iron(0.5f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3f;
                var foot = new Vector3(Mathf.Cos(a) * 0.42f, 0, Mathf.Sin(a) * 0.42f) * s; var top = new Vector3(Mathf.Cos(a) * 0.3f, 0.78f, Mathf.Sin(a) * 0.3f) * s;
                var leg = Prim(PrimitiveType.Cylinder, t, (foot + top) / 2, new Vector3(0.035f * s, (top - foot).magnitude / 2, 0.035f * s), iron);
                leg.localRotation = Quaternion.FromToRotation(Vector3.up, top - foot);
            }
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.55f * s, 0), new Vector3(0.6f * s, 0.012f, 0.6f * s), iron);                  // lower ring
            var bowl = Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.85f * s, 0), new Vector3(0.85f * s, 0.34f * s, 0.85f * s), iron);   // the bowl
            var rim = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.95f * s, 0), new Vector3(0.88f * s, 0.03f * s, 0.88f * s), iron);
            var coals = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.985f * s, 0), new Vector3(0.78f * s, 0.012f, 0.78f * s), Art.Glow(new Color(1f, 0.3f, 0.06f), 1.8f));
            coals.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Fx.Flame(t, new Vector3(0, 1.05f * s, 0), 1.0f * s);
            Fx.Embers(t, new Vector3(0, 1.4f * s, 0), 0.35f * s);
            PointLight(t, new Vector3(0, 1.9f * s, 0), new Color(1f, 0.5f, 0.2f), 11, 1.8f).gameObject.AddComponent<Flicker>();
            Sfx.Loop("loop_fire", t, new Vector3(0, 1f * s, 0), 0.35f, 1.5f, 11f);
            var col = t.gameObject.AddComponent<CapsuleCollider>(); col.center = new Vector3(0, 0.5f * s, 0); col.radius = 0.4f * s; col.height = 1.1f * s;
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
                // a living vortex filling the arch (Dressing.Portal: swirling, bending the view behind it, sparks drawn in)
                Dressing.Portal(t, new Vector3(0, 2f, 0), 2.7f, 3.95f, col);
                Fx.Burst(p + Vector3.up * 2, col, 2f, 60, 1f, 0.4f);
                AddPoint(room, i, t);
            }
            Sfx.Ui("chime");
        }

        static Texture2D ashWall;
        /// <summary>Glowing ash curtain: tongues rising from a bright foot, ragged, fading at the top and sides.</summary>
        static Texture2D AshWallTex()
        {
            if (ashWall) return ashWall;
            const int W = 64, H = 128;
            ashWall = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1), v = y / (float)(H - 1);   // v 0 at the foot
                    float tongues = Mathf.PerlinNoise(u * 6f, v * 2.2f) * 0.7f + Mathf.PerlinNoise(u * 14f + 3f, v * 5f) * 0.3f;
                    float height = Mathf.Clamp01(1f - v * (1.25f - tongues * 0.6f));
                    float sides = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 5f);
                    float a = Mathf.Pow(height, 1.8f) * sides * (0.55f + 0.45f * tongues);
                    ashWall.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            ashWall.Apply();
            return ashWall;
        }

        static Texture2D swirl;
        /// <summary>Spiral arms fading to the rim (portals).</summary>
        static Texture2D SwirlTex()
        {
            if (swirl) return swirl;
            const int S = 128;
            swirl = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - S / 2f) / (S / 2f), dy = (y - S / 2f) / (S / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float arms = 0.5f + 0.5f * Mathf.Sin(a * 4f + r * 9f);
                    float v = Mathf.Clamp01(1f - r) * (0.25f + 0.75f * arms * arms) * Mathf.Clamp01(r * 3f + 0.2f);
                    swirl.SetPixel(x, y, new Color(1, 1, 1, v));
                }
            swirl.Apply();
            return swirl;
        }

        /// <summary>Turns its object about its own forward axis.</summary>
        public class Spin : MonoBehaviour
        {
            public float speed = 40f;
            void Update() => transform.localRotation *= Quaternion.Euler(0, 0, speed * Time.deltaTime);
        }

        public static Color PortalColor(Area a) => a switch
        {
            Area.Forest => new Color(0.45f, 0.9f, 0.45f), Area.Marsh => new Color(0.35f, 0.8f, 0.7f), Area.Frostpeak => new Color(0.6f, 0.85f, 1f),
            Area.Catacombs => new Color(0.85f, 0.85f, 0.7f), Area.Forge => new Color(1f, 0.45f, 0.15f),
            Area.Count => new Color(1f, 0.85f, 0.4f),                      // leave victorious
            Area.Wastes => new Color(0.75f, 0.72f, 0.68f), Area.Undercroft => new Color(0.3f, 0.7f, 0.75f),
            _ => new Color(1f, 0.3f, 0.15f),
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
                if (outdoor && biome.look != Area.Courtyard)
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
            // a curtain of glowing ash: bright and ragged at the foot, thinning upward (not one soft ball of light)
            var vm = Art.Additive(new Color(col.r, col.g, col.b, 0.32f));
            vm.mainTexture = AshWallTex();
            Prim(PrimitiveType.Quad, t, new Vector3(0, 1.6f, 0), new Vector3(Castle.CorridorWidth + 0.6f, 3.2f, 1f), vm);
            Prim(PrimitiveType.Quad, t, new Vector3(0, 1.6f, 0), new Vector3(Castle.CorridorWidth + 0.6f, 3.2f, 1f), vm).localRotation = Quaternion.Euler(0, 180, 0);
            Fx.Embers(t, Vector3.up * 0.2f, Castle.CorridorWidth * 0.5f, col);
            for (int i = -1; i <= 1; i++) Fx.Flame(t, new Vector3(i * Castle.CorridorWidth * 0.33f, 0.05f, 0), 0.9f, col);
            var bc = t.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, DoorH / 2, 0);
            bc.size = new Vector3(Castle.CorridorWidth, DoorH, 0.5f);
            var g = t.gameObject.AddComponent<Gate>();
            g.InitBarrier(bc);
            return g;
        }


        bool Near(Room r, Vector3 p, float dist)
        {
            if (r.Solid(p, dist)) return true;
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
            if (Quality.Volumetrics && intensity > 0.3f) LightHalo.Attach(l);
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

        float openY = 4.4f;

        public void Init(BoxCollider c, float open = 4.4f)
        {
            col = c;
            openY = open;
            basePos = transform.position;
            y = openY; closed = false; col.enabled = false;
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
            float target = closed ? 0f : openY;
            y = Mathf.MoveTowards(y, target, Time.deltaTime * (closed ? 14f : 3f));
            transform.position = basePos + Vector3.up * y;
        }
    }

    /// <summary>
    /// A soft glow of lit haze around a torch, brazier or lantern, facing the camera. It fades when the camera
    /// is very close (so it never fills the screen) and follows its light's flicker and on/off state.
    /// </summary>
    public class LightHalo : MonoBehaviour
    {
        static Material shared;
        static readonly int TintId = Shader.PropertyToID("_TintColor");
        Light l; Renderer r; MaterialPropertyBlock mpb; float baseI; Color col; float size;

        public static void Attach(Light light)
        {
            if (!shared) { shared = Art.Additive(Color.white); shared.mainTexture = Fx.Soft; }
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "Halo";
            q.transform.SetParent(light.transform, false);
            var h = q.AddComponent<LightHalo>();
            h.l = light; h.r = q.GetComponent<Renderer>(); h.baseI = Mathf.Max(0.01f, light.intensity);
            h.col = light.color; h.size = Mathf.Clamp(light.range * 0.42f, 1.2f, 4.5f);
            h.r.sharedMaterial = shared;
            h.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.r.receiveShadows = false;
            h.mpb = new MaterialPropertyBlock();
            q.transform.localScale = Vector3.one * h.size;
        }

        void LateUpdate()
        {
            if (!l) { Destroy(gameObject); return; }
            var cam = Game.I && Game.I.cam ? Game.I.cam.cam : null;
            bool on = l.isActiveAndEnabled && cam;
            if (r.enabled != on) r.enabled = on;
            if (!on) return;
            var ct = cam.transform;
            transform.rotation = ct.rotation;
            float d = Vector3.Distance(ct.position, transform.position);
            float a = Mathf.Clamp01((d - 1.5f) / 4f) * Mathf.Clamp01((45f - d) / 15f);
            mpb.SetColor(TintId, col * (0.11f * a * Mathf.Clamp(l.intensity / baseI, 0.4f, 1.5f)));
            r.SetPropertyBlock(mpb);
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

    /// <summary>Now and then a small sound somewhere near the listener (drips, chains): the room is alive.</summary>
    public class AmbientBits : MonoBehaviour
    {
        string snd; float lo, hi, vol, next;
        public void Init(string name, float minGap, float maxGap, float volume) { snd = name; lo = minGap; hi = maxGap; vol = volume; next = Time.time + Random.Range(lo, hi); }
        void Update()
        {
            if (Time.time < next || snd == null) return;
            next = Time.time + Random.Range(lo, hi);
            var cam = Camera.main; if (!cam) return;
            var d = Random.insideUnitCircle.normalized * Random.Range(4f, 11f);
            Sfx.Play(snd, cam.transform.position + new Vector3(d.x, Random.Range(0.5f, 3f), d.y), vol);
        }
    }
}
