using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The camp between runs, walked on foot: the descent gate, the four heroes' banners (change class), the
    /// quartermaster (camp upgrades), the trainer (skills), a wardrobe (looks), the trophy board (feats), the
    /// scribe (journal) and the danger stone (difficulty). Built around the clearing of the camp floor.
    /// </summary>
    public class CampView : MonoBehaviour
    {
        public class Station { public Vector3 pos, labelAt; public string name; public System.Func<string> prompt; public System.Action use; public HeroClass cls = (HeroClass)255; }
        public readonly List<Station> stations = new List<Station>();
        public Vector3 center, spawn, dummyAt;
        public float dummyYaw = -150f;
        readonly Dictionary<HeroClass, Transform> bannerHeroes = new Dictionary<HeroClass, Transform>();

        public static CampView Build(Transform parent, Room r)
        {
            var go = new GameObject("Camp");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CampView>();
            v.Make(r);
            return v;
        }

        Material wood, stone, cloth, dark;

        void Make(Room r)
        {
            var c = r.Center; center = c;
            float hw = r.rect.width / 2 - 3f, hd = r.rect.height / 2 - 3f;
            wood = Art.Tex("dark_wooden_planks", new Color(0.66f, 0.54f, 0.44f), 0.5f);
            stone = Art.Tex("castle_brick_07", new Color(0.62f, 0.6f, 0.58f), 0.5f);
            cloth = Art.Mat("C_Cloth_Red"); dark = Art.Mat("C_Black");
            spawn = c + new Vector3(0, 0, -hd * 0.35f);
            var g = Game.I;

            // the descent gate, north: a stone arch holding a living portal
            var gate = c + new Vector3(0, 0, hd - 0.5f);
            Gate(gate);
            Add("The descent", gate + Vector3.back * 1.8f, () => g.IsHost ? "<b>Begin the descent</b>  (start the run)" : "Waiting for the host to begin", () => { if (g.IsHost) { g.hud.CloseCampPanels(); g.StartRun(); } }).labelAt = gate + Vector3.up * 5.6f;
            // the danger shrine beside it
            var ds = gate + new Vector3(4.6f, 0, -1.2f);
            DangerStone(ds);
            Add("Danger", ds + Vector3.back * 1.5f, () => $"Choose the danger  <color=#bbbbbb>(now: {Difficulty.Name})</color>", () => g.hud.campPanel = Hud.CampPanelKind.Difficulty).labelAt = ds + Vector3.up * 2.9f;

            // four banners with the heroes, west side: each hero stands in front of the house banner, clear of the pole
            for (int i = 0; i < 4; i++)
            {
                var def = ClassDef.All[i];
                var at = c + new Vector3(-hw + 0.5f, 0, -6f + i * 4f);
                Dressing.BannerPole(transform, at + new Vector3(-1.5f, 0, 0), Vector3.right, def.name.ToLowerInvariant(), 3.4f, 0.8f);
                var cls = def.id;
                var st = Add(def.name, at + Vector3.right * 1.4f, () => g.me != null && g.me.cls == cls ? $"You are the {ClassDef.Get(cls).name}" : $"<b>Become the {ClassDef.Get(cls).name}</b>  <color=#bbbbbb>({ClassDef.Get(cls).role} · level {Skills.Level(cls)})</color>", () => { if (g.me != null && g.me.cls != cls) g.SetClass(cls); });
                st.cls = cls;
                st.labelAt = at + Vector3.up * 2.35f;
                HeroStatue(cls, at);
            }

            // the quartermaster's tent, east: the tent behind him, his trestle of wares in front
            var qm = c + new Vector3(hw - 2.5f, 0, 3f);
            Tent(qm + new Vector3(2.2f, 0, 0), -90f);
            Npc(qm + new Vector3(0.15f, 0, 0), -90, "K_Bandit", null, "Lantern_01", "Idle_Lantern_Loop");
            Counter(qm + new Vector3(-1.0f, 0, 0));
            Add("Quartermaster", qm + Vector3.left * 2.1f, () => $"<b>Quartermaster</b>: lasting upgrades for souls  <color=#bbbbbb>(you have {Camp.souls})</color>", () => g.hud.campOpen = true).labelAt = qm + Vector3.up * 2.4f;

            // the trainer and a straw dummy, south-east, with a weapon rack
            var tr = c + new Vector3(hw - 3.5f, 0, -hd + 3f);
            // the training dummy stands clear of the trainer so there is room to swing (TrainingDummy, built by the game)
            dummyAt = tr + new Vector3(-4.6f, 0, 1.6f);
            Add("Training dummy", dummyAt + new Vector3(-0.2f, 0, -1.6f), () => "<b>Training dummy</b>: hit it to test your damage  <color=#bbbbbb>(use: reset the count)</color>", () => TrainingDummy.ResetCount()).labelAt = dummyAt + Vector3.up * 2.6f;
            Npc(tr + new Vector3(0.6f, 0, 0), -60, "K_Captain", "ornate_medieval_mace", null, "Idle_FoldArms_Loop");
            WeaponRack(tr + new Vector3(2.0f, 0, 1.2f), -100f);
            Add("Trainer", tr + new Vector3(-0.6f, 0, -1.2f), () =>
            {
                int pts = g.me != null ? Skills.Points(g.me.cls) : 0;
                return $"<b>Trainer</b>: skill tree{(pts > 0 ? $"  <color=#eec777>({pts} point{(pts == 1 ? "" : "s")} to spend)</color>" : "")}";
            }, () => { g.hud.skillsOpen = true; g.hud.SkillView(g.me != null ? g.me.cls : HeroClass.Knight); }).labelAt = tr + new Vector3(0.6f, 2.4f, 0);

            // the wardrobe with a tall mirror, south
            var wr = c + new Vector3(-3.5f, 0, -hd + 0.6f);
            Wardrobe(wr);
            Add("Wardrobe", wr + Vector3.forward * 1.5f, () => "<b>Wardrobe</b>: change how your hero looks", () => g.hud.OpenCustomize(g)).labelAt = wr + Vector3.up * 2.7f;

            // trophy board, south
            var tb = c + new Vector3(3.5f, 0, -hd + 0.6f);
            TrophyBoard(tb);
            Add("Trophies", tb + Vector3.forward * 1.4f, () => $"<b>Trophy board</b>: feats  <color=#bbbbbb>({Feats.Count} / {(int)Feat.Count})</color>", () => g.hud.featsOpen = true).labelAt = tb + Vector3.up * 2.6f;

            // the scribe's desk, north-east: a writing table, his stool, a bookcase behind him
            var sc = c + new Vector3(hw - 3f, 0, hd - 4f);
            Desk(sc);
            Npc(sc + new Vector3(0.8f, 0, 0), -90, "C_Cultist", null, null, "Idle_Talking_Loop");
            Add("Scribe", sc + Vector3.left * 1.5f, () => $"<b>Scribe</b>: the journal — bestiary and lore  <color=#bbbbbb>({Bestiary.SeenCount} creatures, {Lore.Count} pages)</color>", () => g.hud.journalOpen = true).labelAt = sc + new Vector3(0.8f, 2.35f, 0);

            // lantern posts round the clearing, kept clear of every station
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2 + 0.3f;
                var lp = c + new Vector3(Mathf.Cos(a) * hw * 0.86f, 0, Mathf.Sin(a) * hd * 0.86f);
                bool clear = Hero.Flat(lp - dummyAt).magnitude > 3.5f;
                foreach (var st in stations) if (Hero.Flat(lp - st.pos).magnitude < 3.6f) clear = false;
                for (int k = 0; k < 4; k++) if (Hero.Flat(lp - (c + new Vector3(-hw - 1f, 0, -6f + k * 4f))).magnitude < 3.2f) clear = false;
                if (!clear) continue;
                Dressing.LanternPost(transform, lp, Mathf.Atan2(c.x - lp.x, c.z - lp.z) * Mathf.Rad2Deg - 90f, new Color(1f, 0.72f, 0.42f));
            }
        }

        Station Add(string name, Vector3 pos, System.Func<string> prompt, System.Action use)
        {
            var s = new Station { name = name, pos = pos, labelAt = pos + Vector3.up * 2.6f, prompt = prompt, use = use };
            stations.Add(s);
            return s;
        }

        /// <summary>The station within reach (closest).</summary>
        public Station Near(Vector3 p)
        {
            Station best = null; float bd = 2.4f;
            foreach (var s in stations) { float d = Hero.Flat(s.pos - p).magnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }

        void Light(Vector3 p, Color c, float range, float intensity)
        {
            var l = new GameObject("CampLight").AddComponent<Light>();
            l.transform.SetParent(transform, false); l.transform.position = p;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
        }

        void Gate(Vector3 p)
        {
            var t = new GameObject("Gate").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, 180, 0);
            var dark2 = Art.Tex("castle_brick_07", new Color(0.45f, 0.43f, 0.42f), 0.6f);
            foreach (var x in new[] { -2.3f, 2.3f })
            {
                CastleView.Prim(PrimitiveType.Cube, t, new Vector3(x, 0.25f, 0), new Vector3(1.25f, 0.5f, 1.25f), dark2);       // plinth
                CastleView.Prim(PrimitiveType.Cube, t, new Vector3(x, 2.4f, 0), new Vector3(0.95f, 4.0f, 0.95f), stone);
                CastleView.Prim(PrimitiveType.Cube, t, new Vector3(x, 4.5f, 0), new Vector3(1.15f, 0.3f, 1.15f), dark2);        // capital
            }
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 5.0f, 0), new Vector3(6.2f, 0.7f, 1.2f), stone);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 5.45f, 0), new Vector3(2.2f, 0.5f, 1.0f), dark2);             // keystone block
            // iron braziers either side
            foreach (var x in new[] { -3.6f, 3.6f })
            {
                var bz = Art.Prop("stone_fire_pit", 0.9f, t, t.TransformPoint(new Vector3(x, 0, 1.0f)), 0, false);
                Fx.Flame(bz.transform, new Vector3(0, 0.25f, 0), 0.8f);
                Sfx.Loop("loop_fire", bz.transform, new Vector3(0, 0.3f, 0), 0.3f, 1.5f, 10f);
            }
            Dressing.Portal(t, new Vector3(0, 2.3f, 0), 3.5f, 4.3f, new Color(1f, 0.42f, 0.14f));
            var col = new GameObject("GateBlock").AddComponent<BoxCollider>();
            col.transform.SetParent(transform, false); col.transform.position = p + Vector3.up * 2f; col.size = new Vector3(6f, 4f, 1f);
        }

        /// <summary>The danger shrine: a weathered standing stone with glowing runes and a red fire burning on top.</summary>
        void DangerStone(Vector3 p)
        {
            var t = new GameObject("DangerShrine").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, 12, 0);
            var rock = Art.Tex("rock_wall_08", new Color(0.6f, 0.58f, 0.56f), 0.6f);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.18f, 0), new Vector3(1.3f, 0.36f, 1.0f), rock);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.05f, 0), new Vector3(0.75f, 1.4f, 0.55f), rock).localRotation = Quaternion.Euler(0, 0, 2.5f);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.82f, 0), new Vector3(0.95f, 0.16f, 0.75f), rock);
            // runes cut into the face, glowing
            var rune = Art.Glow(new Color(1f, 0.16f, 0.06f), 2.4f);
            var rng = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                var q = CastleView.Prim(PrimitiveType.Cube, t, new Vector3(((float)rng.NextDouble() - 0.5f) * 0.4f, 0.6f + i * 0.22f, -0.28f), new Vector3(0.04f + (float)rng.NextDouble() * 0.12f, 0.025f, 0.01f), rune);
                q.localRotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 70f - 35f);
                Destroy(q.GetComponent<Collider>());
            }
            var bowl = Art.Prop("stone_fire_pit", 0.62f, t, t.TransformPoint(new Vector3(0, 1.9f, 0)), 0, false);
            Fx.Flame(bowl.transform, new Vector3(0, 0.12f, 0), 0.7f, new Color(1f, 0.18f, 0.08f));
            Fx.Embers(bowl.transform, new Vector3(0, 0.4f, 0), 0.3f, new Color(1f, 0.2f, 0.1f));
            Light(p + Vector3.up * 2.4f, new Color(1f, 0.2f, 0.1f), 6f, 1.4f);
            var cc = t.gameObject.AddComponent<BoxCollider>(); cc.center = new Vector3(0, 1f, 0); cc.size = new Vector3(1.2f, 2f, 0.9f);
        }

        void HeroStatue(HeroClass c, Vector3 at)
        {
            if (bannerHeroes.TryGetValue(c, out var old) && old) Destroy(old.gameObject);
            var def = ClassDef.Get(c);
            var holder = new GameObject("BannerHero " + c).transform;
            holder.SetParent(transform, false); holder.position = at; holder.rotation = Quaternion.Euler(0, 90, 0);
            var rig = CharacterRig.Create(holder, def.mat, 1f, def.weaponR, def.weaponL, Custom.Load(c));
            rig.Loop(Hero.CalmIdle(c));
            rig.gameObject.AddComponent<MenuPoser>().Init(rig, c, (int)c * 2.3f);
            bannerHeroes[c] = holder;
            ShowStatues();
        }

        /// <summary>Your own class stands as you, so its banner hero steps aside.</summary>
        public void ShowStatues()
        {
            var me = Game.I.me;
            foreach (var kv in bannerHeroes) if (kv.Value) kv.Value.gameObject.SetActive(me == null || me.cls != kv.Key);
        }

        public void RefreshStatue(HeroClass c) => HeroStatue(c, center + new Vector3(-(34f / 2 - 3f) + 0.5f, 0, -6f + (int)c * 4f));

        /// <summary>
        /// A canvas tent (A-frame, ridge pole, sagging cloth, a closed back, the front flaps tied open), guy ropes to
        /// pegs, and stores inside. `yaw` turns its opening.
        /// </summary>
        void Tent(Vector3 p, float yaw)
        {
            var t = new GameObject("Tent").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            const float L = 3.4f, W = 1.6f, H = 2.4f;   // depth along the ridge (local z), half width (x), height
            var canvas = Art.Tex("rough_linen", new Color(0.66f, 0.58f, 0.44f), 2.2f);
            var mesh = new Mesh { name = "TentCanvas" };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Quad2(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                // both faces (own vertices, so each side is lit right)
                int i = v.Count; v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                i = v.Count; v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            const int NU = 10, NV = 6;
            Vector3 Roof(float side, float u, float vv)
            {
                // u along the ridge 0..1, vv from the ridge 0 to the eave 1; the cloth sags between the poles
                float z = (u - 0.5f) * L;
                var ridge = new Vector3(0, H, z); var eave = new Vector3(side * W, 0.05f, z * 1.04f);
                var q = Vector3.Lerp(ridge, eave, vv);
                float sag = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(vv * Mathf.PI) * 0.09f + Mathf.Sin(u * 23f + side * 3f + vv * 5f) * 0.012f;
                var inward = new Vector3(-side * 0.6f, -0.8f, 0).normalized;
                return q + inward * sag;
            }
            foreach (var side in new[] { -1f, 1f })
                for (int iu = 0; iu < NU; iu++)
                    for (int iv = 0; iv < NV; iv++)
                    {
                        float u0 = iu / (float)NU, u1 = (iu + 1) / (float)NU, v0 = iv / (float)NV, v1 = (iv + 1) / (float)NV;
                        Quad2(Roof(side, u0, v0), Roof(side, u1, v0), Roof(side, u1, v1), Roof(side, u0, v1),
                              new Vector2(u0 * 2, v0), new Vector2(u1 * 2, v0), new Vector2(u1 * 2, v1), new Vector2(u0 * 2, v1));
                    }
            // the back wall (closed) and the two front flaps folded back against the sides
            var b0 = Roof(-1, 1, 1); var b1 = Roof(1, 1, 1); var b2 = Roof(1, 1, 0);
            Quad2(b0, b1, b2, b2, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            foreach (var side in new[] { -1f, 1f })
            {
                var top = Roof(side, 0, 0.15f); var bot = Roof(side, 0, 1);
                var fold = bot + new Vector3(side * 0.25f, 0.4f, -0.35f);
                Quad2(top, bot, fold, fold, new Vector2(0, 1), new Vector2(0, 0), new Vector2(0.4f, 0.3f), new Vector2(0.4f, 0.3f));
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var cgo = new GameObject("Canvas"); cgo.transform.SetParent(t, false);
            cgo.AddComponent<MeshFilter>().sharedMesh = mesh;
            cgo.AddComponent<MeshRenderer>().sharedMaterial = canvas;
            // poles and ridge
            var pole = Art.Tex("dark_wooden_planks", new Color(0.55f, 0.42f, 0.32f), 0.3f);
            foreach (var z in new[] { -L / 2, L / 2 }) CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, H / 2, z), new Vector3(0.07f, H / 2 + 0.05f, 0.07f), pole);
            CastleView.Prim(PrimitiveType.Cylinder, t, new Vector3(0, H + 0.02f, 0), new Vector3(0.05f, L / 2 + 0.15f, 0.05f), pole).localRotation = Quaternion.Euler(90, 0, 0);
            // guy ropes from the eave corners to pegs
            var rope = Art.Color(new Color(0.42f, 0.36f, 0.26f), 0.1f);
            foreach (var side in new[] { -1f, 1f })
                foreach (var z in new[] { -L / 2 - 0.1f, L / 2 + 0.1f })
                {
                    var from = new Vector3(side * W * 0.55f, H * 0.62f, z); var peg = new Vector3(side * (W + 0.9f), 0.04f, z * 1.15f);
                    var mid = (from + peg) / 2; var dir = peg - from;
                    var r = CastleView.Prim(PrimitiveType.Cylinder, t, mid, new Vector3(0.012f, dir.magnitude / 2, 0.012f), rope);
                    r.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                    Destroy(r.GetComponent<Collider>());
                    CastleView.Prim(PrimitiveType.Cylinder, t, peg + Vector3.up * 0.06f, new Vector3(0.04f, 0.1f, 0.04f), pole);
                }
            // stores inside
            Art.Prop(Art.HasModel("wooden_crate_02") ? "wooden_crate_02" : "wooden_crate_01", 0.5f, t, t.TransformPoint(new Vector3(-0.7f, 0, 0.9f)), yaw + 90);
            Art.Prop("wooden_crate_01", 0.55f, t, t.TransformPoint(new Vector3(0.75f, 0, 1.0f)), yaw + 12);
            Art.Prop("wine_barrel_01", 0.95f, t, t.TransformPoint(new Vector3(0.8f, 0, 0.2f)), yaw);
            if (Art.HasModel("wicker_basket_01")) Art.Prop("wicker_basket_01", 0.22f, t, t.TransformPoint(new Vector3(0.75f, 0.55f, 1.0f)), yaw + 30);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, H / 2, 0.2f); col.size = new Vector3(W * 2f, H, L - 0.4f);
        }

        /// <summary>The quartermaster's trestle with his wares on it, in front of the tent.</summary>
        void Counter(Vector3 p)
        {
            var t = new GameObject("Counter").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, 90, 0);
            bool has = Art.HasModel("wooden_table_02");
            if (has) Art.Prop("wooden_table_02", 0.82f, t, p, 90);
            else CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.41f, 0), new Vector3(1.4f, 0.82f, 0.7f), wood);
            float top = 0.84f;
            if (Art.HasModel("wooden_bucket_01")) Art.Prop("wooden_bucket_01", 0.3f, t, t.TransformPoint(new Vector3(-0.45f, top, 0.05f)), 20);
            if (Art.HasModel("wicker_basket_01")) Art.Prop("wicker_basket_01", 0.14f, t, t.TransformPoint(new Vector3(0.05f, top, 0.05f)), 70);
            if (Art.HasModel("wooden_lantern_01")) Art.Prop("wooden_lantern_01", 0.3f, t, t.TransformPoint(new Vector3(0.48f, top, -0.1f)), 0);
            if (Art.HasModel("wooden_axe_02"))
            {
                var axe = Art.Prop("wooden_axe_02", 0.6f, t, t.TransformPoint(new Vector3(0.1f, top, -0.22f)), 90, false).transform;
                axe.rotation = Quaternion.FromToRotation(LongAxis(axe), t.right) * axe.rotation;   // laid flat along the table
                SitOn(axe, p.y + top);
            }
            Light(p + Vector3.up * 1.4f, new Color(1f, 0.72f, 0.42f), 5f, 0.9f);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.45f, 0); col.size = new Vector3(1.2f, 0.9f, 0.6f);
        }

        /// <summary>A rack of practice weapons by the trainer.</summary>
        void WeaponRack(Vector3 p, float yaw)
        {
            var t = new GameObject("WeaponRack").transform; t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var x in new[] { -0.8f, 0.8f }) CastleView.Prim(PrimitiveType.Cube, t, new Vector3(x, 0.75f, 0), new Vector3(0.1f, 1.5f, 0.1f), wood);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.25f, 0), new Vector3(1.75f, 0.08f, 0.1f), wood);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.2f, 0.15f), new Vector3(1.75f, 0.08f, 0.3f), wood);
            string[] arms = { "ornate_war_hammer", "wooden_axe_02", "ornate_medieval_mace", "wooden_axe" };
            for (int i = 0; i < arms.Length; i++)
            {
                if (!Art.HasModel(arms[i])) continue;
                var a = Art.Prop(arms[i], 1.05f, t, t.TransformPoint(new Vector3(-0.55f + i * 0.37f, 0.24f, 0.12f)), yaw, false).transform;
                // stood on the foot rail, leaning back on the top bar
                var up = t.rotation * Quaternion.Euler(-12f, 0, 0) * Vector3.up;
                a.rotation = Quaternion.FromToRotation(LongAxis(a), up) * a.rotation;
                SitOn(a, p.y + 0.24f);
            }
            var sh = Art.Prop("kite_shield", 0.9f, t, t.TransformPoint(new Vector3(0.95f, 0, -0.2f)), yaw + 180);
            sh.transform.rotation *= Quaternion.Euler(-10, 0, 0);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.75f, 0); col.size = new Vector3(1.8f, 1.5f, 0.5f);
        }

        /// <summary>The longest axis of a prop's mesh, in world space.</summary>
        public static Vector3 LongAxis(Transform holder)
        {
            var mf = holder.GetComponentInChildren<MeshFilter>();
            if (!mf || !mf.sharedMesh) return Vector3.up;
            var s = mf.sharedMesh.bounds.size;
            var ax = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
            return (mf.transform.rotation * ax).normalized;
        }

        /// <summary>The thinnest axis of a prop's mesh, in world space (a shield's face normal).</summary>
        public static Vector3 ThinAxis(Transform holder)
        {
            var mf = holder.GetComponentInChildren<MeshFilter>();
            if (!mf || !mf.sharedMesh) return Vector3.up;
            var s = mf.sharedMesh.bounds.size;
            var ax = s.x <= s.y && s.x <= s.z ? Vector3.right : s.y <= s.z ? Vector3.up : Vector3.forward;
            return (mf.transform.rotation * ax).normalized;
        }

        /// <summary>Moves a prop up or down so its lowest point rests at height y.</summary>
        public static void SitOn(Transform holder, float y)
        {
            var rs = holder.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            holder.position += Vector3.up * (y - b.min.y);
        }

        void Npc(Vector3 p, float yaw, string mat, string wr, string wl, string idle)
        {
            var t = new GameObject("CampNpc").transform;
            t.SetParent(transform, false); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            var rig = CharacterRig.Create(t, mat, 1f, wr, wl);
            rig.Loop(idle);
        }

        void Dummy(Vector3 p)
        {
            var straw = Art.Color(new Color(0.62f, 0.5f, 0.28f), 0.05f);
            CastleView.Prim(PrimitiveType.Cylinder, transform, p + Vector3.up * 0.9f, new Vector3(0.12f, 0.9f, 0.12f), wood);
            CastleView.Prim(PrimitiveType.Capsule, transform, p + Vector3.up * 1.35f, new Vector3(0.45f, 0.45f, 0.35f), straw);
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 1.5f, new Vector3(1.3f, 0.1f, 0.1f), wood);
            CastleView.Prim(PrimitiveType.Sphere, transform, p + Vector3.up * 1.95f, Vector3.one * 0.32f, straw);
        }

        void Wardrobe(Vector3 p)
        {
            var t = new GameObject("Wardrobe").transform; t.SetParent(transform, false); t.position = p;
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.1f, 0), new Vector3(1.3f, 2.2f, 0.5f), wood);
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.25f, 0), new Vector3(1.45f, 0.12f, 0.6f), wood);
            var frame = Art.Mat("C_Gold");
            CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.15f, 0.255f), new Vector3(1.0f, 1.8f, 0.02f), frame);
            var mirror = CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.15f, 0.27f), new Vector3(0.9f, 1.7f, 0.02f), Art.Color(new Color(0.72f, 0.78f, 0.84f), 0.95f, 1f));
            Destroy(mirror.GetComponent<Collider>());
            Art.Prop("wooden_crate_01", 0.5f, transform, p + new Vector3(1.2f, 0, 0.3f), 15);
            if (Art.HasModel("wooden_stool_01")) Art.Prop("wooden_stool_01", 0.5f, transform, p + new Vector3(-1.1f, 0, 0.6f), 40);
        }

        void TrophyBoard(Vector3 p)
        {
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 1.3f, new Vector3(2.2f, 1.6f, 0.12f), wood);
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 2.15f, new Vector3(2.4f, 0.12f, 0.22f), wood);
            foreach (var x in new[] { -1f, 1f }) CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(x, 0.8f, 0), new Vector3(0.08f, 0.8f, 0.08f), wood);
            int n = Feats.Count;
            var gold = Art.Mat("C_Gold");
            for (int i = 0; i < Mathf.Min(n, 21); i++)
                CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(-0.85f + (i % 7) * 0.28f, 1.75f - (i / 7) * 0.42f, 0.07f), new Vector3(0.18f, 0.01f, 0.18f), gold).rotation = Quaternion.Euler(90, 0, 0);
            Dressing.Sconce(transform, p + new Vector3(-1.25f, 1.6f, 0.07f), Vector3.forward, 1, false);
            Dressing.Sconce(transform, p + new Vector3(1.25f, 1.6f, 0.07f), Vector3.forward, 1, false);
            Light(p + new Vector3(0, 2.4f, 0.8f), new Color(1f, 0.8f, 0.5f), 4f, 0.9f);
        }

        /// <summary>The scribe's corner: a writing table with books, a candlestick and a page, his stool, a bookcase behind.</summary>
        void Desk(Vector3 p)
        {
            var t = new GameObject("ScribeDesk").transform; t.SetParent(transform, false); t.position = p;
            bool has = Art.HasModel("wooden_table_02");
            if (has) Art.Prop("wooden_table_02", 0.8f, t, p, 90);
            else CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.4f, 0), new Vector3(0.8f, 0.8f, 1.4f), wood);
            float top = 0.82f;
            var page = CastleView.Prim(PrimitiveType.Cube, t, new Vector3(0.05f, top + 0.004f, 0.1f), new Vector3(0.3f, 0.006f, 0.42f), Art.Color(new Color(0.85f, 0.78f, 0.6f), 0.1f));
            page.localRotation = Quaternion.Euler(0, 8, 0); Destroy(page.GetComponent<Collider>());
            if (Art.HasModel("book_encyclopedia_set_01")) Art.Prop("book_encyclopedia_set_01", 0.42f, t, p + new Vector3(0.05f, top, -0.45f), 90, false);
            var cs = Art.PropPart("brass_candleholders", "_02", 0.36f, t, p + new Vector3(-0.15f, top, 0.5f), 0);
            Light(p + new Vector3(-0.1f, 1.45f, 0.45f), new Color(1f, 0.75f, 0.45f), 4.5f, 1f);
            if (Art.HasModel("wooden_stool_01")) Art.Prop("wooden_stool_01", 0.55f, t, p + new Vector3(0.75f, 0, 0.55f), 20);
            // the bookcase stands upright behind the scribe, its shelves toward the desk
            Art.Prop("wooden_bookshelf_worn", 2.0f, t, p + new Vector3(1.7f, 0, 0), -90);
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.42f, 0); col.size = new Vector3(0.75f, 0.85f, 1.25f);
        }
    }
}
