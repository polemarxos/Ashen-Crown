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
        public class Station { public Vector3 pos; public string name; public System.Func<string> prompt; public System.Action use; public HeroClass cls = (HeroClass)255; }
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
            wood = Art.Mat("T_dark_wooden_planks"); stone = Art.Mat("T_old_stone_wall"); cloth = Art.Mat("C_Cloth_Red"); dark = Art.Mat("C_Black");
            spawn = c + new Vector3(0, 0, -hd * 0.35f);
            var g = Game.I;

            // the descent gate, north
            var gate = c + new Vector3(0, 0, hd - 0.5f);
            Gate(gate);
            Add("The descent", gate + Vector3.back * 1.8f, () => g.IsHost ? "<b>Begin the descent</b>  (start the run)" : "Waiting for the host to begin", () => { if (g.IsHost) { g.hud.CloseCampPanels(); g.StartRun(); } });
            // the danger stone beside it
            var ds = gate + new Vector3(4.2f, 0, -1.2f);
            DangerStone(ds);
            Add("Danger", ds + Vector3.back * 1.4f, () => $"Choose the danger  <color=#bbbbbb>(now: {Difficulty.Name})</color>", () => g.hud.campPanel = Hud.CampPanelKind.Difficulty);

            // four banners with the heroes, west side
            for (int i = 0; i < 4; i++)
            {
                var def = ClassDef.All[i];
                var at = c + new Vector3(-hw + 0.5f, 0, -6f + i * 4f);
                Banner(at + Vector3.left * 0.9f, def.color);
                var cls = def.id;
                var st = Add(def.name, at + Vector3.right * 1.4f, () => g.me != null && g.me.cls == cls ? $"You are the {ClassDef.Get(cls).name}" : $"<b>Become the {ClassDef.Get(cls).name}</b>  <color=#bbbbbb>({ClassDef.Get(cls).role} · level {Skills.Level(cls)})</color>", () => { if (g.me != null && g.me.cls != cls) g.SetClass(cls); });
                st.cls = cls;
                HeroStatue(cls, at);
            }

            // the quartermaster's tent, east
            var qm = c + new Vector3(hw - 2.5f, 0, 3f);
            Tent(qm + Vector3.right * 1.2f, new Color(0.45f, 0.38f, 0.28f));
            Npc(qm + new Vector3(-0.4f, 0, 0), -90, "K_Bandit", null, "Lantern_01", "Idle_Lantern_Loop");
            Art.Prop("wooden_crate_01", 0.7f, transform, qm + new Vector3(0.2f, 0, 2.2f), 20);
            Art.Prop("wine_barrel_01", 1f, transform, qm + new Vector3(0.6f, 0, -2.2f), 70);
            Add("Quartermaster", qm + Vector3.left * 1.6f, () => $"<b>Quartermaster</b>: lasting upgrades for souls  <color=#bbbbbb>(you have {Camp.souls})</color>", () => g.hud.campOpen = true);

            // the trainer and a straw dummy, south-east
            var tr = c + new Vector3(hw - 3.5f, 0, -hd + 3f);
            // the training dummy stands clear of the trainer so there is room to swing (TrainingDummy, built by the game)
            dummyAt = tr + new Vector3(-4.6f, 0, 1.6f);
            Add("Training dummy", dummyAt + new Vector3(-0.2f, 0, -1.6f), () => "<b>Training dummy</b>: hit it to test your damage  <color=#bbbbbb>(use: reset the count)</color>", () => TrainingDummy.ResetCount());
            Npc(tr + new Vector3(0.6f, 0, 0), -60, "K_Captain", "ornate_medieval_mace", null, "Idle_FoldArms_Loop");
            Add("Trainer", tr + new Vector3(-0.6f, 0, -1.2f), () =>
            {
                int pts = g.me != null ? Skills.Points(g.me.cls) : 0;
                return $"<b>Trainer</b>: skill tree{(pts > 0 ? $"  <color=#eec777>({pts} point{(pts == 1 ? "" : "s")} to spend)</color>" : "")}";
            }, () => { g.hud.skillsOpen = true; g.hud.SkillView(g.me != null ? g.me.cls : HeroClass.Knight); });

            // the wardrobe with a tall mirror, south
            var wr = c + new Vector3(-3.5f, 0, -hd + 0.6f);
            Wardrobe(wr);
            Add("Wardrobe", wr + Vector3.forward * 1.5f, () => "<b>Wardrobe</b>: change how your hero looks", () => g.hud.OpenCustomize(g));

            // trophy board, south-west of the fire
            var tb = c + new Vector3(3.5f, 0, -hd + 0.6f);
            TrophyBoard(tb);
            Add("Trophies", tb + Vector3.forward * 1.4f, () => $"<b>Trophy board</b>: feats  <color=#bbbbbb>({Feats.Count} / {(int)Feat.Count})</color>", () => g.hud.featsOpen = true);

            // the scribe's desk, north-east
            var sc = c + new Vector3(hw - 3f, 0, hd - 4f);
            Desk(sc);
            Npc(sc + new Vector3(0.9f, 0, 0.2f), -90, "C_Cultist", null, null, "Idle_Talking_Loop");
            Add("Scribe", sc + Vector3.left * 1.4f, () => $"<b>Scribe</b>: the journal — bestiary and lore  <color=#bbbbbb>({Bestiary.SeenCount} creatures, {Lore.Count} pages)</color>", () => g.hud.journalOpen = true);

            // lanterns around the clearing
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2 + 0.3f;
                var lp = c + new Vector3(Mathf.Cos(a) * hw * 0.8f, 0, Mathf.Sin(a) * hd * 0.8f);
                CastleView.Prim(PrimitiveType.Cylinder, transform, lp + Vector3.up * 1.1f, new Vector3(0.08f, 1.1f, 0.08f), wood);
                Art.Prop("Lantern_01", 0.35f, transform, lp + Vector3.up * 2.05f, 0, false);
                Light(lp + Vector3.up * 2.1f, new Color(1f, 0.72f, 0.42f), 7f, 1.2f);
            }
        }

        Station Add(string name, Vector3 pos, System.Func<string> prompt, System.Action use)
        {
            var s = new Station { name = name, pos = pos, prompt = prompt, use = use };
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
            foreach (var x in new[] { -2.3f, 2.3f })
                CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(x, 2.2f, 0), new Vector3(0.9f, 4.4f, 0.9f), stone);
            CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0, 4.7f, 0), new Vector3(5.8f, 0.8f, 1.1f), stone);
            var portal = CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0, 2.1f, 0), new Vector3(3.6f, 4.2f, 0.05f), Art.Glow(new Color(0.55f, 0.16f, 0.05f), 0.55f));
            Fx.Flame(portal, new Vector3(0, -0.45f, 0), 1.2f, new Color(1f, 0.45f, 0.15f));
            Destroy(portal.GetComponent<Collider>());
            Fx.Embers(portal, Vector3.zero, 1.6f, new Color(1f, 0.5f, 0.2f));
            Light(p + new Vector3(0, 2.2f, -1.2f), new Color(1f, 0.45f, 0.15f), 9f, 1.4f);
            var col = new GameObject("GateBlock").AddComponent<BoxCollider>();
            col.transform.SetParent(transform, false); col.transform.position = p + Vector3.up * 2f; col.size = new Vector3(6f, 4f, 1f);
        }

        void DangerStone(Vector3 p)
        {
            CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0, 0.8f, 0), new Vector3(0.9f, 1.6f, 0.6f), stone).rotation = Quaternion.Euler(0, 15, 4);
            var eye = CastleView.Prim(PrimitiveType.Sphere, transform, p + new Vector3(0, 1.75f, 0), Vector3.one * 0.32f, Art.Glow(new Color(1f, 0.15f, 0.08f), 2.2f));
            Fx.Embers(eye, Vector3.zero, 0.3f, new Color(1f, 0.2f, 0.1f));
            Light(p + Vector3.up * 2f, new Color(1f, 0.2f, 0.1f), 5f, 1.2f);
        }

        void Banner(Vector3 p, Color col)
        {
            CastleView.Prim(PrimitiveType.Cylinder, transform, p + Vector3.up * 1.6f, new Vector3(0.09f, 1.6f, 0.09f), wood);
            CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0, 3.05f, 0), new Vector3(0.05f, 0.05f, 1.1f), wood);
            var m = Art.Color(col * 0.75f, 0.1f);
            var cl = CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0.04f, 2.25f, 0), new Vector3(0.02f, 1.5f, 0.95f), m);
            cl.gameObject.AddComponent<Sway>();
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

        void Tent(Vector3 p, Color col)
        {
            var m = Art.Color(col, 0.05f);
            var l = CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(-0.9f, 1.1f, 0), new Vector3(0.05f, 2.6f, 3.2f), m); l.rotation = Quaternion.Euler(0, 0, -40);
            var r = CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0.9f, 1.1f, 0), new Vector3(0.05f, 2.6f, 3.2f), m); r.rotation = Quaternion.Euler(0, 0, 40);
            CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(0, 1.1f, -1.6f), new Vector3(0.07f, 1.1f, 0.07f), wood);
            CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(0, 1.1f, 1.6f), new Vector3(0.07f, 1.1f, 0.07f), wood);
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
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 1.1f, new Vector3(1.3f, 2.2f, 0.5f), wood);
            var mirror = CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(0, 1.15f, 0.26f), new Vector3(0.9f, 1.7f, 0.02f), Art.Color(new Color(0.75f, 0.8f, 0.85f), 0.95f, 1f));
            Destroy(mirror.GetComponent<Collider>());
            Art.Prop("wooden_crate_01", 0.5f, transform, p + new Vector3(1.2f, 0, 0.3f), 15);
        }

        void TrophyBoard(Vector3 p)
        {
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 1.3f, new Vector3(2.2f, 1.6f, 0.12f), wood);
            foreach (var x in new[] { -1f, 1f }) CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(x, 0.8f, 0), new Vector3(0.08f, 0.8f, 0.08f), wood);
            int n = Feats.Count;
            var gold = Art.Mat("C_Gold");
            for (int i = 0; i < Mathf.Min(n, 21); i++)
                CastleView.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(-0.85f + (i % 7) * 0.28f, 1.75f - (i / 7) * 0.42f, 0.07f), new Vector3(0.18f, 0.01f, 0.18f), gold).rotation = Quaternion.Euler(90, 0, 0);
            Light(p + new Vector3(0, 2.4f, 0.8f), new Color(1f, 0.8f, 0.5f), 4f, 0.9f);
        }

        void Desk(Vector3 p)
        {
            CastleView.Prim(PrimitiveType.Cube, transform, p + Vector3.up * 0.45f, new Vector3(1.4f, 0.9f, 0.8f), wood);
            CastleView.Prim(PrimitiveType.Cube, transform, p + new Vector3(-0.2f, 0.93f, 0), new Vector3(0.5f, 0.05f, 0.35f), Art.Color(new Color(0.85f, 0.78f, 0.6f), 0.1f));
            Art.Prop("wooden_bookshelf_worn", 2.0f, transform, p + new Vector3(0.6f, 0, 1.4f), 180);
            Art.Prop("wooden_candlestick", 0.35f, transform, p + new Vector3(0.45f, 0.9f, -0.2f), 0);
            Light(p + new Vector3(0.3f, 1.4f, -0.3f), new Color(1f, 0.75f, 0.45f), 4f, 1f);
        }
    }
}
