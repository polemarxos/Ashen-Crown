using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The camp's straw training dummy. It is a real target (an enemy that never fights back, never dies and
    /// heals at once), so every blow, skill and relic is resolved exactly as in a run and its number shows over
    /// it. A small board over it keeps the count: the last blow, damage per second for the current burst
    /// (a burst ends after 4 s without a hit), the total, the hits and the biggest blow.
    /// </summary>
    public class TrainingDummy : MonoBehaviour
    {
        public const ushort Id = 65000;
        public static TrainingDummy I;

        Enemy e;
        Transform pivot;
        float tilt, tiltV; Vector3 tiltAxis = Vector3.right;

        float burstStart = -1f, lastHitT = -99f;
        int burstDmg, total, hits, best, last; bool lastCrit;

        public static void Spawn(Vector3 pos, float yaw)
        {
            var g = Game.I;
            var e = Enemy.Spawn(Id, EnemyType.Bandit, pos, yaw, 100000f, -1);
            var def = EnemyDef.Get(EnemyType.Bandit).Copy();
            def.name = "Training Dummy"; def.weaponL = null; def.boss = false; def.undead = false; def.radius = 0.45f;
            var d = e.gameObject.AddComponent<TrainingDummy>();
            d.e = e;
            e.MakeDummy(d, def);
            d.Build();
            g.enemies[Id] = e;
            I = d;
        }

        public static void ResetCount()
        {
            if (!I) return;
            I.burstStart = -1f; I.lastHitT = -99f; I.burstDmg = I.total = I.hits = I.best = I.last = 0;
            Sfx.Ui("click");
        }

        void Build()
        {
            var wood = Art.Mat("T_dark_wooden_planks");
            var straw = Art.Color(new Color(0.5f, 0.42f, 0.27f), 0.02f);   // sackcloth stuffed with straw
            var rope = Art.Color(new Color(0.35f, 0.27f, 0.17f), 0.05f);
            // a cross-shaped stand on the ground, and the man on a post that rocks on it
            CastleView.Prim(PrimitiveType.Cube, transform, new Vector3(0, 0.06f, 0), new Vector3(1.1f, 0.12f, 0.16f), wood);
            CastleView.Prim(PrimitiveType.Cube, transform, new Vector3(0, 0.06f, 0), new Vector3(0.16f, 0.12f, 1.1f), wood);
            pivot = new GameObject("Rock").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0, 0.12f, 0);
            CastleView.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, 0.85f, 0), new Vector3(0.12f, 0.85f, 0.12f), wood);
            CastleView.Prim(PrimitiveType.Capsule, pivot, new Vector3(0, 1.3f, 0), new Vector3(0.5f, 0.5f, 0.38f), straw);
            CastleView.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, 1.05f, 0), new Vector3(0.52f, 0.02f, 0.4f), rope);   // a belt of twine
            CastleView.Prim(PrimitiveType.Cube, pivot, new Vector3(0, 1.5f, 0), new Vector3(1.3f, 0.1f, 0.1f), wood);
            CastleView.Prim(PrimitiveType.Capsule, pivot, new Vector3(-0.55f, 1.5f, 0), new Vector3(0.16f, 0.22f, 0.16f), straw);
            CastleView.Prim(PrimitiveType.Capsule, pivot, new Vector3(0.55f, 1.5f, 0), new Vector3(0.16f, 0.22f, 0.16f), straw);
            CastleView.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, 1.93f, 0), Vector3.one * 0.34f, straw);
            CastleView.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, 1.78f, 0), new Vector3(0.2f, 0.02f, 0.2f), rope);    // tied at the neck
            // heroes walk round it, not through it
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1f, 0); col.height = 2f; col.radius = 0.3f;
        }

        public void Record(int amount, int flags, Vector3 from)
        {
            float t = Time.time;
            if (t - lastHitT > 4f) { burstStart = t; burstDmg = 0; }
            burstDmg += amount; total += amount; hits++; last = amount; lastCrit = (flags & 1) != 0;
            best = Mathf.Max(best, amount);
            lastHitT = t;
            // it rocks away from the blow, harder for bigger ones
            var away = Hero.Flat(transform.position - from);
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            tiltAxis = Vector3.Cross(Vector3.up, away.normalized);
            tiltV += Mathf.Clamp(60f + amount * 2.5f, 60f, 320f);
        }

        public int Hits => hits; public int Total => total; public int Best => best; public float Dps => BurstDps;

        float BurstDps
        {
            get
            {
                if (burstStart < 0 || burstDmg <= 0) return 0f;
                return burstDmg / Mathf.Max(1f, lastHitT - burstStart);
            }
        }

        void Update()
        {
            if (!e) return;
            // it never fights, falls or dies
            if (Game.I.IsHost) e.hp = e.maxHp;
            e.state = 6; e.stunT = 0; e.slowT = 0; e.burnT = 0; e.hpShowT = 0;
            // a damped spring on the post
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            tiltV += (-90f * tilt - 7f * tiltV) * dt;
            tilt += tiltV * dt;
            tilt = Mathf.Clamp(tilt, -25f, 25f);
            pivot.localRotation = Quaternion.Inverse(transform.rotation) * Quaternion.AngleAxis(tilt, tiltAxis) * transform.rotation;
        }

        public void DrawBoard()
        {
            var g = Game.I;
            if (!e || !g.InCamp || g.hud == null || g.hud.photo || g.hud.PanelOpen || g.me?.hero == null || g.cam == null) return;
            if (Hero.Flat(g.me.hero.Pos - transform.position).magnitude > 11f) return;
            var cam = g.cam.cam;
            if (!cam) return;
            var sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.75f);
            if (sp.z < 0) return;
            float k = Screen.height / 1080f;
            float w = 300 * k, h = 150 * k;
            var r = new Rect(sp.x - w / 2, Screen.height - sp.y - h, w, h);
            GUI.Box(r, GUIContent.none, UiSkin.PanelStyle);
            var head = new GUIStyle(GUI.skin.label) { font = UiSkin.Title, fontSize = Mathf.RoundToInt(19 * k), alignment = TextAnchor.UpperCenter, richText = true };
            var body = new GUIStyle(GUI.skin.label) { font = UiSkin.Body, fontSize = Mathf.RoundToInt(17 * k), alignment = TextAnchor.UpperLeft, richText = true };
            var val = new GUIStyle(body) { font = UiSkin.BodyBold, alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(r.x, r.y + 12 * k, r.width, 26 * k), "Training dummy", head);
            bool live = Time.time - lastHitT <= 4f;
            string[] names = { "Last hit", live ? "Damage per second" : "Damage per second (last burst)", "Total", "Hits · biggest" };
            string[] vals =
            {
                hits == 0 ? "—" : (lastCrit ? $"<color=#ffe36b>{last} crit</color>" : last.ToString()),
                hits == 0 ? "—" : $"<color={(live ? "#ffffff" : "#bbbbbb")}>{BurstDps:0}</color>",
                total.ToString("N0"),
                hits == 0 ? "—" : $"{hits} · {best}",
            };
            for (int i = 0; i < 4; i++)
            {
                float y = r.y + 42 * k + i * 23 * k;
                GUI.Label(new Rect(r.x + 18 * k, y, r.width - 36 * k, 24 * k), names[i], body);
                GUI.Label(new Rect(r.x + 18 * k, y, r.width - 36 * k, 24 * k), vals[i], val);
            }
        }

        void OnDestroy() { if (I == this) I = null; }
    }
}
