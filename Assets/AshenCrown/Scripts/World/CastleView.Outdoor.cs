using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AshenCrown
{
    /// <summary>
    /// Outdoor areas (courtyard, forest, marsh, mountain pass): a ground mesh that blends floor, path and hill
    /// textures and rises into hills around the play area, trees and rocks along the edges, instanced grass and
    /// plants, invisible walls (or real castle walls in the courtyard), and fires and lanterns for light.
    /// </summary>
    public partial class CastleView
    {
        const float Step = 1.5f, Margin = 46f;
        Instancer inst;

        void MakeOutdoor()
        {
            var b = biome;
            bool walled = b.look == Area.Courtyard;
            inst = gameObject.AddComponent<Instancer>();
            var rng = new System.Random(castle.seed + castle.floor * 31 + (int)b.look * 977);
            var set = new MeshSet();
            var discard = new MeshB();
            var wallM = Art.Mat(b.wall);
            if (walled) { wallM = new Material(wallM); wallM.color = new Color(0.7f, 0.66f, 0.64f); }   // weathered, smoke-stained brick

            Ground(b, rng);
            if (b.look == Area.Marsh) Water();

            foreach (var r in castle.rooms)
            {
                Collider(new Vector3(r.rect.center.x, -0.5f, r.rect.center.y), new Vector3(r.rect.width + 2, 1f, r.rect.height + 2));
                wallTop = walled ? 4.6f : 0f;
                barrierLayer = !walled;
                RoomWalls(walled ? set[wallM] : discard, r);
                barrierLayer = false;
                if (walled) Crenellate(set[wallM], r.rect, r);
                foreach (var p in r.pillars)
                {
                    Collider(p + Vector3.up * 3f, new Vector3(Castle.PillarHalf * 2, 6f, Castle.PillarHalf * 2));
                    if (b.look == Area.Forest || b.look == Area.Marsh) inst.Add("proc_tree", p, rng.Next(360), 7f + (float)rng.NextDouble() * 4f);
                    else if (b.look == Area.Frostpeak) inst.Add("proc_fir", p, rng.Next(360), 7f + (float)rng.NextDouble() * 4f);
                    else Art.Prop(rng.NextDouble() < 0.5 ? "boulder_01" : "namaqualand_boulder_02", 2.3f + (float)rng.NextDouble() * 0.6f, transform, p, rng.Next(360), false);
                }
                Dress(r, rng);
            }
            wallTop = 0;
            foreach (var c in castle.corridors)
            {
                Collider(new Vector3(c.rect.center.x, -0.5f, c.rect.center.y), new Vector3(c.rect.width, 1f, c.rect.height));
                var rr = c.alongX ? Rect.MinMaxRect(c.rect.xMin + Thick, c.rect.yMin, c.rect.xMax - Thick, c.rect.yMax)
                                  : Rect.MinMaxRect(c.rect.xMin, c.rect.yMin + Thick, c.rect.xMax, c.rect.yMax - Thick);
                var cb = walled ? set[wallM] : discard;
                float h = walled ? 4.6f : 6f;
                barrierLayer = !walled;
                if (c.alongX)
                {
                    WallBox(cb, new Vector3(rr.xMin, 0, rr.yMin - Thick), new Vector3(rr.xMax, h, rr.yMin));
                    WallBox(cb, new Vector3(rr.xMin, 0, rr.yMax), new Vector3(rr.xMax, h, rr.yMax + Thick));
                }
                else
                {
                    WallBox(cb, new Vector3(rr.xMin - Thick, 0, rr.yMin), new Vector3(rr.xMin, h, rr.yMax));
                    WallBox(cb, new Vector3(rr.xMax, 0, rr.yMin), new Vector3(rr.xMax + Thick, h, rr.yMax));
                }
            }
            barrierLayer = false;
            set.Emit(transform, "Walls");

            Vegetation(b, rng);
            inst.Seal();
            if (walled) SiegeFires(rng);
        }

        float wallTop;

        /// <summary>Courtyard: burning buildings beyond the walls, columns of smoke against the sky.</summary>
        void SiegeFires(System.Random rng)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var r in castle.rooms) { minX = Mathf.Min(minX, r.rect.xMin); minZ = Mathf.Min(minZ, r.rect.yMin); maxX = Mathf.Max(maxX, r.rect.xMax); maxZ = Mathf.Max(maxZ, r.rect.yMax); }
            for (int i = 0; i < 9; i++)
            {
                Vector3 p;
                int tries = 0;
                do
                {
                    p = new Vector3(Mathf.Lerp(minX - 30, maxX + 30, (float)rng.NextDouble()), 0, Mathf.Lerp(minZ - 30, maxZ + 30, (float)rng.NextDouble()));
                    Dist(p.x, p.z, out var dr, out var dc);
                    if (Mathf.Min(dr, dc) > 8f) break;
                } while (++tries < 30);
                var t = new GameObject("SiegeFire").transform; t.SetParent(transform, false); t.position = p;
                Fx.Flame(t, Vector3.up * 0.5f, 4f + (float)rng.NextDouble() * 3f);
                Fx.Smoke(t, Vector3.up * 3f, 3f);
                var l = PointLight(t, Vector3.up * 3f, new Color(1f, 0.5f, 0.2f), 22, 2.2f);
                l.gameObject.AddComponent<Flicker>();
            }
        }   // outdoor walls: lower than the room's ceiling height (0 = room height)

        /// <summary>Distance from a point to the nearest room and corridor (0 inside).</summary>
        void Dist(float x, float z, out float dRoom, out float dCor)
        {
            dRoom = dCor = 999f;
            foreach (var r in castle.rooms) dRoom = Mathf.Min(dRoom, RectDist(r.rect, x, z));
            foreach (var c in castle.corridors) dCor = Mathf.Min(dCor, RectDist(c.rect, x, z));
        }

        static float RectDist(Rect r, float x, float z)
        {
            float dx = Mathf.Max(r.xMin - x, 0, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0, z - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// The lowest ground under a footprint of radius `rad` (centre and eight points round it): a prop set at this
        /// height never hangs over a slope (logs and roots on the Blackwood hills floated at one end).
        /// </summary>
        float GroundMin(Biome b, float x, float z, float rad)
        {
            float m = float.MaxValue;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI / 4f, rr = i == 8 ? 0f : rad;
                float px = x + Mathf.Cos(a) * rr, pz = z + Mathf.Sin(a) * rr;
                Dist(px, pz, out var dr, out var dc);
                float d = Mathf.Min(dr, dc);
                m = Mathf.Min(m, d <= 0.05f ? 0f : Height(b, px, pz, d));
            }
            return m;
        }

        float Height(Biome b, float x, float z, float d)
        {
            if (d <= 0.05f) return 0f;
            float amp = b.id == Area.Wastes ? 1.9f : b.look switch { Area.Frostpeak => 2.2f, Area.Marsh => 0.35f, Area.Courtyard => 0.6f, _ => 1f };   // the Wastes roll in ash dunes
            float big = Mathf.PerlinNoise(x * 0.035f + 13.1f, z * 0.035f + 7.7f);
            float small = Mathf.PerlinNoise(x * 0.18f + 3.3f, z * 0.18f + 9.1f) - 0.5f;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.8f) / 12f));
            float h = rise * (2.5f + 9f * big) * amp + small * 0.7f * Mathf.Clamp01(d / 3f);
            if (b.look == Area.Marsh) h -= 0.55f * Mathf.Clamp01((d - 1.2f) / 2f) * (0.6f + big);   // pools of black water
            if (b.look == Area.Frostpeak && d > 18f) h += (d - 18f) * 0.8f * big;                    // mountain walls
            return h;
        }

        void Ground(Biome b, System.Random rng)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var r in castle.rooms) { minX = Mathf.Min(minX, r.rect.xMin); minZ = Mathf.Min(minZ, r.rect.yMin); maxX = Mathf.Max(maxX, r.rect.xMax); maxZ = Mathf.Max(maxZ, r.rect.yMax); }
            minX -= Margin; minZ -= Margin; maxX += Margin; maxZ += Margin;
            int nx = Mathf.CeilToInt((maxX - minX) / Step) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / Step) + 1;
            var v = new Vector3[nx * nz];
            var col = new Color[nx * nz];
            var uv = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = minX + i * Step, z = minZ + j * Step;
                    Dist(x, z, out var dr, out var dc);
                    float d = Mathf.Min(dr, dc);
                    float n = Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f;
                    float y = Height(b, x, z, d);
                    if (d <= 0.05f) y = -0.03f;          // just under the floor colliders' top
                    v[j * nx + i] = new Vector3(x, y, z);
                    float hill = Mathf.Clamp01((d + n * 1.6f - 0.4f) / 3f);
                    float path = dc < 0.6f && dr > 0.2f ? 1f : Mathf.Clamp01(1f - (dc - 0.3f) / 1.4f) * Mathf.Clamp01((dr + 0.5f) / 1.5f);
                    // worn paths through the rooms between their doors
                    foreach (var r in castle.rooms)
                        if (r.Contains(new Vector3(x, 0, z)))
                            foreach (var dd in r.doors)
                            {
                                var to = new Vector2(x - dd.pos.x, z - dd.pos.z);
                                var c = new Vector2(r.rect.center.x - dd.pos.x, r.rect.center.y - dd.pos.z);
                                float t = Mathf.Clamp01(Vector2.Dot(to, c) / c.sqrMagnitude);
                                float off = (to - c * t).magnitude;
                                path = Mathf.Max(path, Mathf.Clamp01(1.6f - off * 0.55f + n * 1.2f) * 0.85f);
                            }
                    col[j * nx + i] = new Color(hill, path, 0, 1);
                    uv[j * nx + i] = new Vector2(x, z);
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i;
                    tris[k++] = a; tris[k++] = a + nx; tris[k++] = a + 1;
                    tris[k++] = a + 1; tris[k++] = a + nx; tris[k++] = a + nx + 1;
                }
            var mesh = new Mesh { name = "ground", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = v; mesh.colors = col; mesh.uv = uv; mesh.triangles = tris;
            mesh.RecalculateNormals();
            var tan = new Vector4[v.Length];
            for (int i = 0; i < tan.Length; i++) tan[i] = new Vector4(1, 0, 0, -1);
            mesh.tangents = tan;
            mesh.RecalculateBounds();

            var src = Art.Mat("Base_Ground");
            Material gm;
            if (src && src.shader && src.shader.isSupported)
            {
                gm = new Material(src);
                void Layer(string pre, string matName)
                {
                    var m = Art.Mat(matName);
                    if (!m) return;
                    gm.SetTexture(pre + "Tex", m.mainTexture);
                    if (m.HasProperty("_BumpMap")) gm.SetTexture(pre + "Nor", m.GetTexture("_BumpMap"));
                    if (m.HasProperty("_MetallicGlossMap")) gm.SetTexture(pre + "Ms", m.GetTexture("_MetallicGlossMap"));
                }
                Layer("_A", b.floor); Layer("_B", b.hills); Layer("_C", b.path);
                gm.SetVector("_Scale", new Vector4(3.5f, 5f, 3f, 0));
                gm.SetFloat("_Wet", b.wet);
            }
            else gm = Art.Mat(b.floor);
            var go = MeshB.Make("Ground", mesh, gm, transform);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            go.layer = 0;
        }

        void Water()
        {
            var wm = WaterMat(new Color(0.012f, 0.025f, 0.024f, 0.93f), 0f);
            var w = Prim(PrimitiveType.Plane, transform, Vector3.zero, Vector3.one * 60f, wm ? wm : Art.Color(new Color(0.015f, 0.03f, 0.03f), 0.94f, 0f));
            var c = castle.rooms[0].Center;
            float cx = 0, cz = 0;
            foreach (var r in castle.rooms) { cx += r.rect.center.x; cz += r.rect.center.y; }
            w.position = new Vector3(cx / castle.rooms.Count, -0.16f, cz / castle.rooms.Count);
            w.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Battlements on top of the courtyard walls.</summary>
        void Crenellate(MeshB mb, Rect rect, Room r)
        {
            float top = 4.6f;
            void Run(Vector3 a, Vector3 b, Vector3 outward)
            {
                float len = (b - a).magnitude; var dir = (b - a).normalized;
                for (float s = 0.3f; s < len - 0.6f; s += 1.6f)
                {
                    var p = a + dir * s + outward * 0.5f;
                    bool door = false;
                    foreach (var d in r.doors) if ((Hero.Flat(d.pos - (a + dir * s))).magnitude < Castle.CorridorWidth * 0.5f + 0.4f) door = true;
                    if (door) continue;
                    var half = new Vector3(Mathf.Abs(dir.x) * 0.4f + Mathf.Abs(outward.x) * 0.5f, 0, Mathf.Abs(dir.z) * 0.4f + Mathf.Abs(outward.z) * 0.5f);
                    mb.Box(p - half + Vector3.up * top, p + half + Vector3.up * (top + 0.7f));
                }
            }
            Run(new Vector3(rect.xMin, 0, rect.yMin), new Vector3(rect.xMax, 0, rect.yMin), Vector3.back);
            Run(new Vector3(rect.xMin, 0, rect.yMax), new Vector3(rect.xMax, 0, rect.yMax), Vector3.forward);
            Run(new Vector3(rect.xMin, 0, rect.yMin), new Vector3(rect.xMin, 0, rect.yMax), Vector3.left);
            Run(new Vector3(rect.xMax, 0, rect.yMin), new Vector3(rect.xMax, 0, rect.yMax), Vector3.right);
        }

        /// <summary>Trees and rocks hem in the play area; grass and plants cover the ground.</summary>
        void Vegetation(Biome b, System.Random rng)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var r in castle.rooms) { minX = Mathf.Min(minX, r.rect.xMin); minZ = Mathf.Min(minZ, r.rect.yMin); maxX = Mathf.Max(maxX, r.rect.xMax); maxZ = Mathf.Max(maxZ, r.rect.yMax); }
            float R() => (float)rng.NextDouble();
            bool walled = b.look == Area.Courtyard;

            // big props: a ring just outside every room and corridor, thinning out over the hills
            int bigCount = 0;
            for (float x = minX - Margin * 0.8f; x < maxX + Margin * 0.8f; x += 3.2f)
                for (float z = minZ - Margin * 0.8f; z < maxZ + Margin * 0.8f; z += 3.2f)
                {
                    float px = x + (R() - 0.5f) * 2.6f, pz = z + (R() - 0.5f) * 2.6f;
                    Dist(px, pz, out var dr, out var dc);
                    float d = Mathf.Min(dr, dc);
                    if (d < (walled ? 2.6f : 1.4f)) continue;
                    if (d > 34f) continue;
                    float chance = d < 6f ? 0.42f : d < 16f ? 0.14f : 0.05f;
                    if (R() > chance) continue;
                    var name = b.bigProps[rng.Next(b.bigProps.Length)];
                    // farther out, on the hills: rock faces and cliffs breaking up the smooth slopes
                    if (d > 12f && !walled && R() < 0.22f) name = R() < 0.5f ? "rock_face_01" : "rock_face_02";
                    bool tree = name == "proc_tree" || name == "proc_fir";
                    // sizes: standing trees by height, everything else by its longest side
                    float size = tree ? 6f + R() * 7f
                        : name.Contains("trunk") ? 4f + R() * 3f
                        : name.Contains("root") ? 3f + R() * 2.5f
                        : name.Contains("stump") ? 1.3f + R() * 0.8f
                        : name.Contains("rock_face") ? 6f + R() * 6f
                        : 2f + R() * 2.5f + (d > 10 ? R() * 3f : 0);
                    // rocks sit in the ground, not on it (deeper in snow)
                    bool rock = name.Contains("rock") || name.Contains("boulder") || name.Contains("stone");
                    float sink = rock ? size * (b.look == Area.Frostpeak ? 0.22f : 0.14f) : 0.15f;
                    if (name.Contains("rock_face")) sink = size * 0.32f;   // faces stand on slopes: buried deeper so no edge floats
                    // standing trees by their trunk; lying things (logs, roots, faces) by their whole footprint
                    float foot = tree ? 0.4f : name.Contains("trunk") || name.Contains("root") ? size * 0.45f : size * 0.3f;
                    var pos = new Vector3(px, GroundMin(b, px, pz, foot) - sink, pz);
                    inst.Add(name, pos, R() * 360f, size, tree ? (R() - 0.5f) * 10f : (R() - 0.5f) * 12f);
                    bigCount++;
                }

            // the far wood: tall trees on the hills beyond the play area, fading into the fog (the sky photo alone
            // read as a flat painted backdrop)
            if (!walled && b.look != Area.Frostpeak || b.look == Area.Frostpeak)
                for (float x = minX - 70f; x < maxX + 70f; x += 5f)
                    for (float z = minZ - 70f; z < maxZ + 70f; z += 5f)
                    {
                        if (walled) break;
                        float px = x + (R() - 0.5f) * 4.5f, pz = z + (R() - 0.5f) * 4.5f;
                        Dist(px, pz, out var dr, out var dc);
                        float d = Mathf.Min(dr, dc);
                        if (d < 30f || d > 72f || R() > 0.42f) continue;
                        string tn = b.look == Area.Frostpeak ? "proc_fir" : "proc_tree";   // the firs are snow-laden: mountain only
                        if (!System.Array.Exists(b.bigProps, n => n == "proc_tree" || n == "proc_fir") && b.look != Area.Frostpeak) break;
                        float size = 11f + R() * 9f;
                        inst.Add(tn, new Vector3(px, GroundMin(b, px, pz, 0.6f) - 0.3f, pz), R() * 360f, size, (R() - 0.5f) * 6f, shadows: false);
                    }

            // ground cover: dense on the edges and slopes, sparse and short inside rooms
            if (b.ground != null && b.ground.Length > 0)
                for (float x = minX - 20; x < maxX + 20; x += 1.1f)
                    for (float z = minZ - 20; z < maxZ + 20; z += 1.1f)
                    {
                        float px = x + (R() - 0.5f) * 1f, pz = z + (R() - 0.5f) * 1f;
                        Dist(px, pz, out var dr, out var dc);
                        float d = Mathf.Min(dr, dc);
                        float chance;
                        if (d <= 0f)
                        {
                            if (dc <= 0.5f && dr > 0.1f) continue;           // keep corridors clear
                            float edge = InsideEdge(px, pz);
                            // paved courtyard: nothing grows on the road itself, only weeds at the foot of the walls
                            if (walled) { if (edge > 0.7f) continue; chance = 0.3f; }
                            else chance = edge < 2.5f ? 0.35f : 0.035f;
                        }
                        else if (d > 24f) continue;
                        else chance = d < 10f ? 0.42f : 0.1f;
                        if (b.look == Area.Frostpeak) chance *= 0.4f;
                        chance *= Quality.GrassMul;
                        if (walled && d > 0) chance *= 0.3f;
                        if (R() > chance) continue;
                        if (inst.Count > 6000) break;
                        var name = b.ground[rng.Next(b.ground.Length)];
                        bool inside = d <= 0f;
                        float size = name.Contains("shrub") ? (inside ? 0.6f : 0.9f + R() * 0.8f) : name.Contains("fern") ? 0.6f + R() * 0.5f : 0.3f + R() * (inside ? 0.15f : 0.4f);
                        if (inside && InsideEdge(px, pz) > 2.5f) size *= 0.7f;
                        var pos = new Vector3(px, inside ? 0f : Height(b, px, pz, d) - 0.05f, pz);
                        inst.Add(name, pos, R() * 360f, size, 0, shadows: !inside || size > 0.5f);
                        // plants grow in clumps of their own kind, not one lonely fern every metre
                        if (!inside || !walled)
                        {
                            int more = rng.Next(0, inside ? 2 : 4);
                            for (int m = 0; m < more; m++)
                            {
                                float qx = px + (R() - 0.5f) * 1.1f, qz = pz + (R() - 0.5f) * 1.1f;
                                Dist(qx, qz, out var qr, out var qc);
                                float qd = Mathf.Min(qr, qc);
                                if (qd <= 0f && qc <= 0.5f && qr > 0.1f) continue;
                                bool qin = qd <= 0f;
                                inst.Add(name, new Vector3(qx, qin ? 0f : Height(b, qx, qz, qd) - 0.05f, qz), R() * 360f, size * (0.6f + R() * 0.5f), 0, shadows: !qin);
                            }
                        }
                    }
        }

        /// <summary>Distance from a point inside a room to that room's nearest wall.</summary>
        float InsideEdge(float x, float z)
        {
            foreach (var r in castle.rooms)
                if (r.rect.Contains(new Vector2(x, z)))
                    return Mathf.Min(x - r.rect.xMin, r.rect.xMax - x, z - r.rect.yMin, r.rect.yMax - z);
            return 999f;
        }

        void OutdoorClutter(Transform root, Vector3 p, System.Random rng)
        {
            var sp = biome.smallProps;
            if (sp == null || sp.Length == 0) return;
            var name = sp[rng.Next(sp.Length)];
            float size = name switch
            {
                "wine_barrel_01" => 1.1f, "wooden_crate_01" => 0.62f, "stone_fire_pit" => 0.55f, "tree_stump_01" => 0.9f,
                "shrub_01" => 1.4f, "rock_07" => 0.9f, "rock_09" => 1.1f, "stone_01" => 1f, "moss_01" => 0.5f,
                "tree_stump_02" => 0.8f, "dry_branches_medium_01" => 1.3f, _ => 1f,
            };
            bool stoneProp = name.StartsWith("rock") || name.StartsWith("stone_0");
            if (stoneProp) p.y -= size * (biome.look == Area.Frostpeak ? 0.25f : 0.15f);
            var go = Art.Prop(name, size, root, p, rng.Next(360), !stoneProp);
            if (stoneProp) go.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 16f - 8f, rng.Next(360), (float)rng.NextDouble() * 16f - 8f);
            if (name == "wine_barrel_01" || name == "wooden_crate_01") Breakables.Mark(go, size * 0.45f, 1, new Color(0.45f, 0.36f, 0.26f, 0.7f));
            if (name == "stone_fire_pit") { Fx.Flame(go.transform, new Vector3(0, 0.4f, 0), 0.9f); PointLight(go.transform, new Vector3(0, 1.2f, 0), new Color(1f, 0.5f, 0.2f), 9, 1.6f).gameObject.AddComponent<Flicker>(); }
        }

        /// <summary>Rippling water material (Shaders/Water.shader), or null when the GPU can't run it.</summary>
        static Material WaterMat(Color c, float puddle)
        {
            var src = Art.Mat("Base_Water");
            if (!src || !src.shader || !src.shader.isSupported || src.shader.name != "AshenCrown/Water") return null;
            var m = new Material(src);
            m.SetColor("_Color", c);
            m.SetFloat("_Puddle", puddle);
            m.SetFloat("_Ripple", puddle > 0 ? 0.25f : 0.4f);
            return m;
        }

        /// <summary>Rain puddles: soft-edged discs of still water lying in the low parts of a clearing.</summary>
        void Puddles(Room r, Transform root, System.Random rng)
        {
            var m = WaterMat(new Color(0.03f, 0.035f, 0.035f, 0.82f), 1f);
            if (!m) return;
            int n = 2 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                var p = r.Center + new Vector3(((float)rng.NextDouble() - 0.5f) * (r.rect.width - 5), 0, ((float)rng.NextDouble() - 0.5f) * (r.rect.height - 5));
                float s = 1.6f + (float)rng.NextDouble() * 2.4f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Puddle";
                q.transform.SetParent(root, false);
                q.transform.position = new Vector3(p.x, 0.02f, p.z);
                q.transform.rotation = Quaternion.Euler(90, rng.Next(360), 0);
                q.transform.localScale = new Vector3(s, s * (0.6f + (float)rng.NextDouble() * 0.4f), 1);
                Decals.Puddles.Add((q.transform.position, s * 0.4f));
                var rr = q.GetComponent<Renderer>();
                rr.sharedMaterial = m;
                rr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Marsh: wide patches of shin-deep black water inside the clearings, to wade through.</summary>
        void Shallows(Room r, Transform root, System.Random rng)
        {
            var m = WaterMat(new Color(0.015f, 0.03f, 0.028f, 0.9f), 1f);
            if (!m) return;
            int n = 1 + rng.Next(2);
            for (int i = 0; i < n; i++)
            {
                var p = r.Center + new Vector3(((float)rng.NextDouble() - 0.5f) * (r.rect.width - 8), 0, ((float)rng.NextDouble() - 0.5f) * (r.rect.height - 8));
                float s = 5f + (float)rng.NextDouble() * 4f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Shallows";
                q.transform.SetParent(root, false);
                q.transform.position = new Vector3(p.x, 0.03f, p.z);
                q.transform.rotation = Quaternion.Euler(90, rng.Next(360), 0);
                q.transform.localScale = new Vector3(s, s * 0.75f, 1);
                var rr = q.GetComponent<Renderer>(); rr.sharedMaterial = m; rr.shadowCastingMode = ShadowCastingMode.Off;
                WorldLife.shallows.Add((q.transform.position, s * 0.33f));
                Decals.Puddles.Add((q.transform.position, s * 0.33f));
            }
        }

        void OutdoorRoom(Room r, Transform root, System.Random rng)
        {
            if (biome.weather == Weather.Rain && r.type != RoomType.Start) Puddles(r, root, rng);
            if (biome.look == Area.Marsh && r.type != RoomType.Start) Shallows(r, root, rng);
            if (biome.look == Area.Courtyard)
            {
                // the paving is old: cracks with moss and dirt in them
                int n = 3 + rng.Next(4);
                for (int i = 0; i < n; i++)
                {
                    var cp = new Vector3(r.rect.xMin + 2 + (float)rng.NextDouble() * (r.rect.width - 4), 0.012f, r.rect.yMin + 2 + (float)rng.NextDouble() * (r.rect.height - 4));
                    Dressing.GroundDecal(root, cp, 2.5f + (float)rng.NextDouble() * 3f, rng.Next(360), "road_cracks", new Color(1, 1, 1, 0.9f));
                }
            }
            if (!biome.torches) return;
            if (r.type != RoomType.Combat && r.type != RoomType.Elite && r.type != RoomType.Ambush && r.type != RoomType.Treasure && r.type != RoomType.Shrine) return;
            // two light posts on opposite corners
            var c = r.Center; float hw = r.rect.width / 2 - 2.2f, hd = r.rect.height / 2 - 2.2f;
            foreach (var k in new[] { new Vector3(-1, 0, 1), new Vector3(1, 0, -1) })
            {
                var p = c + new Vector3(k.x * hw, 0, k.z * hd);
                if (Near(r, p, 2.5f)) continue;
                if (biome.look == Area.Courtyard) Brazier(root, p, 0.5f);
                else LanternPost(root, p, biome.look == Area.Marsh ? new Color(0.55f, 0.9f, 0.75f) : new Color(1f, 0.7f, 0.4f));
            }
        }

        void LanternPost(Transform root, Vector3 p, Color col)
        {
            if (Art.HasModel("wooden_lantern_01")) { Dressing.LanternPost(root, p, Random.Range(0f, 360f), col); return; }
            var wood = Art.Mat("T_dark_wooden_planks");
            var t = new GameObject("LanternPost").transform; t.SetParent(root, false); t.position = p;
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.4f, 0), new Vector3(0.14f, 1.4f, 0.14f), wood);
            Prim(PrimitiveType.Cube, t, new Vector3(0.35f, 2.7f, 0), new Vector3(0.8f, 0.1f, 0.1f), wood);
            Art.Prop("Lantern_01", 0.45f, t, p + new Vector3(0.65f, 2.05f, 0));
            var glow = Prim(PrimitiveType.Sphere, t, new Vector3(0.65f, 2.27f, 0), Vector3.one * 0.12f, Art.Glow(col, 3f));
            glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var l = PointLight(t, new Vector3(0.65f, 2.2f, 0), col, 12, 2.1f);
            l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
        }

        /// <summary>
        /// A camp fire: a ring of fire stones, split logs leaning together in it, glowing embers, flames and sparks,
        /// with stumps and a fallen log to sit on round it.
        /// </summary>
        void Campfire(Transform root, Vector3 p)
        {
            var t = new GameObject("Campfire").transform; t.SetParent(root, false); t.position = p;
            Art.Prop("stone_fire_pit", 1.5f, t, p, 0, false);
            var bark = Art.Tex("bark_brown_02", new Color(0.5f, 0.44f, 0.38f), 0.5f);
            var charred = Art.Color(new Color(0.06f, 0.05f, 0.045f), 0.15f);
            for (int i = 0; i < 5; i++)
            {
                // logs leaning in toward the middle like a small tent
                float a = i * Mathf.PI * 2 / 5f + 0.3f;
                var foot = p + new Vector3(Mathf.Cos(a) * 0.42f, 0.06f, Mathf.Sin(a) * 0.42f);
                var tip = p + Vector3.up * 0.48f;
                var dir = tip - foot;
                var log = Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.09f, dir.magnitude / 2, 0.09f), i % 2 == 0 ? bark : charred);
                log.position = (foot + tip) / 2; log.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            }
            var embers = Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.05f, 0), new Vector3(0.6f, 0.02f, 0.6f), Art.Glow(new Color(1f, 0.32f, 0.08f), 1.6f));
            embers.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Fx.Flame(t, new Vector3(0, 0.32f, 0), 1.3f);
            Fx.Embers(t, new Vector3(0, 0.7f, 0), 0.5f);
            PointLight(t, new Vector3(0, 1.2f, 0), new Color(1f, 0.55f, 0.25f), 13, 2.2f).gameObject.AddComponent<Flicker>();
            Sfx.Loop("loop_fire", t, new Vector3(0, 0.4f, 0), 0.55f, 2f, 14f);
            if (Art.HasModel("dry_branches_medium_01")) Art.Prop("dry_branches_medium_01", 1.1f, t, p + new Vector3(1.3f, 0, -0.6f), 40, false);
            // seats: two stumps and a fallen log, at sitting distance from the heat
            string stump = Art.HasModel("tree_stump_02") ? "tree_stump_02" : "tree_stump_01";
            Art.Prop(stump, 0.5f, t, p + new Vector3(2.1f, 0, 0.6f), 30);
            Art.Prop(stump, 0.45f, t, p + new Vector3(-1.8f, 0, 1.3f), 160);
            var bench = Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.36f, 1.1f, 0.36f), bark);
            bench.position = p + new Vector3(-0.6f, 0.2f, -2.1f); bench.rotation = Quaternion.Euler(0, 75, 90);
            var col = t.gameObject.AddComponent<SphereCollider>(); col.center = new Vector3(0, 0.3f, 0); col.radius = 0.75f;
        }

    }

    /// <summary>
    /// Draws many copies of a prop with GPU instancing (no GameObject per tree or tuft of grass).
    /// </summary>
    public class Instancer : MonoBehaviour
    {
        class Part { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 local; public bool shadows; }
        class Batch { public Part part; public float cull; public readonly List<Matrix4x4[]> chunks = new List<Matrix4x4[]>(); public readonly List<Matrix4x4> all = new List<Matrix4x4>(); }
        class Cell { public Bounds bounds; public bool init; public readonly List<Batch> batches = new List<Batch>(); }
        const float CellSize = 24f;
        readonly Dictionary<(int, int), Cell> cells = new Dictionary<(int, int), Cell>();
        readonly Plane[] planes = new Plane[6];

        readonly Dictionary<string, List<Part>> templates = new Dictionary<string, List<Part>>();
        readonly Dictionary<string, int> variantCount = new Dictionary<string, int>();
        readonly Dictionary<(string, int, bool, int, int), Batch> batches = new Dictionary<(string, int, bool, int, int), Batch>();
        readonly System.Random rng = new System.Random(7);
        static readonly Dictionary<Material, Material> instMats = new Dictionary<Material, Material>();
        public int Count { get; private set; }

        static Material bark, needles, snowMat;

        List<Part> Template(string name, int variant, string key)
        {
            if (templates.TryGetValue(key, out var parts)) return parts;
            parts = new List<Part>();
            if (name == "proc_fir")
            {
                if (!bark) { bark = new Material(Art.Mat("dead_tree_trunk")) { enableInstancing = true }; bark.color = new Color(0.62f, 0.58f, 0.54f); }
                if (!needles) { needles = new Material(Art.Color(new Color(0.07f, 0.14f, 0.1f), 0.12f)) { enableInstancing = true }; snowMat = new Material(Art.Color(new Color(0.86f, 0.9f, 0.97f), 0.3f)) { enableInstancing = true }; }
                var (tr, nd, sn) = ProcFir.Build(variant);
                parts.Add(new Part { mesh = tr, sub = 0, mat = bark, local = Matrix4x4.identity });
                parts.Add(new Part { mesh = nd, sub = 0, mat = needles, local = Matrix4x4.identity });
                parts.Add(new Part { mesh = sn, sub = 0, mat = snowMat, local = Matrix4x4.identity });
                templates[key] = parts;
                return parts;
            }
            if (name == "proc_tree")
            {
                if (!bark) { bark = new Material(Art.Mat("dead_tree_trunk")) { enableInstancing = true }; bark.color = new Color(0.62f, 0.58f, 0.54f); }
                parts.Add(new Part { mesh = ProcTree.Build(variant), sub = 0, mat = bark, local = Matrix4x4.identity });
                templates[key] = parts;
                return parts;
            }
            // plants by height (1 m tall), rocks and logs by their longest side (1 m)
            bool byHeight = Art.IsVariantSet(name) && !name.StartsWith("rock_");
            var go = Art.Prop(name, 1f, null, Vector3.zero, 0, byHeight, variant);
            var root = go.transform;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (!mf.sharedMesh || !r) continue;
                var local = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var mats = r.sharedMaterials;
                for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!mats[s]) continue;
                    if (!instMats.TryGetValue(mats[s], out var im)) { im = new Material(mats[s]) { enableInstancing = true }; instMats[mats[s]] = im; }
                    parts.Add(new Part { mesh = mf.sharedMesh, sub = s, mat = im, local = local });
                }
            }
            Destroy(go);
            templates[key] = parts;
            return parts;
        }

        /// <summary>Every placed copy (tests: the prop audit checks big props sit on the ground).</summary>
        public readonly List<(string name, Vector3 pos, float size)> placed = new List<(string, Vector3, float)>();

        public void Add(string name, Vector3 pos, float yaw, float size, float tilt = 0f, bool shadows = true)
        {
            placed.Add((name, pos, size));
            if (!variantCount.TryGetValue(name, out int nv)) variantCount[name] = nv = name == "proc_tree" || name == "proc_fir" ? 5 : Art.IsVariantSet(name) ? Art.VariantCount(name) : 1;
            int v = nv > 1 ? rng.Next(nv) : 0;
            string tkey = name + "#" + v;
            var parts = Template(name, nv > 1 ? v : -1, tkey);
            var m = Matrix4x4.TRS(pos, Quaternion.Euler(tilt, yaw, tilt * 0.5f), Vector3.one * size);
            // spatial cells so whole patches off screen or far away are skipped
            int cx = Mathf.FloorToInt(pos.x / CellSize), cz = Mathf.FloorToInt(pos.z / CellSize);
            if (!cells.TryGetValue((cx, cz), out var cell)) { cell = new Cell(); cells[(cx, cz)] = cell; }
            var ext = new Bounds(pos + Vector3.up * size * 0.5f, Vector3.one * size * 1.4f);
            if (!cell.init) { cell.bounds = ext; cell.init = true; } else cell.bounds.Encapsulate(ext);
            // small ground cover vanishes sooner than trees and rocks
            float cull = size < 1.6f ? 60f : 170f;
            for (int i = 0; i < parts.Count; i++)
            {
                var key = (tkey, i, shadows, cx, cz);
                if (!batches.TryGetValue(key, out var b)) { b = new Batch { part = parts[i], cull = cull }; batches[key] = b; cell.batches.Add(b); }
                b.cull = Mathf.Max(b.cull, cull);
                b.all.Add(m * parts[i].local);
            }
            Count++;
        }

        /// <summary>Split into chunks of at most 1023 (the per-call instancing limit).</summary>
        public void Seal()
        {
            foreach (var b in batches.Values)
            {
                b.chunks.Clear();
                for (int i = 0; i < b.all.Count; i += 1023)
                    b.chunks.Add(b.all.GetRange(i, Mathf.Min(1023, b.all.Count - i)).ToArray());
            }
        }

        void Update()
        {
            var cam = Game.I && Game.I.cam ? Game.I.cam.cam : Camera.main;
            if (!cam) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var cp = cam.transform.position;
            foreach (var kv in batches)
            {
                var b = kv.Value; var p = b.part;
                var cell = cells[(kv.Key.Item4, kv.Key.Item5)];
                // shadow casters just behind the view still matter, so test a slightly grown box
                var bb = cell.bounds; bb.Expand(8f);
                if (bb.SqrDistance(cp) > b.cull * b.cull || !GeometryUtility.TestPlanesAABB(planes, bb)) continue;
                var sh = kv.Key.Item3 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                foreach (var ch in b.chunks)
                    Graphics.DrawMeshInstanced(p.mesh, p.sub, p.mat, ch, ch.Length, null, sh, true, 0);
            }
        }
    }
}
