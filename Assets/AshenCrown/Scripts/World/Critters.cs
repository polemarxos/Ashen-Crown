using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Small life in the rooms (cosmetic, every peer runs its own from the floor's seed): crows peck in the
    /// open and burst into the air when someone comes close, rats scurry along the walls and bolt, bats hang
    /// from cave ceilings and pour out when disturbed; fireflies drift over the forest and marsh, and leaves
    /// fall in the woods. Anything that flees is gone for the rest of the floor.
    /// </summary>
    public class Critters : MonoBehaviour
    {
        enum K { Crow, Rat, Bat }
        class C
        {
            public K kind; public Transform t, wingL, wingR; public Vector3 home, vel; public float yaw, timer, phase, scare;
            public bool fleeing; public float fleeT; public Room room;
        }

        static Critters I;
        readonly List<C> all = new List<C>();
        static Material crowMat, ratMat, batMat, eyeMat;

        public static void Clear() { if (I) { foreach (var c in I.all) if (c.t) Destroy(c.t.gameObject); I.all.Clear(); } }

        static Critters Get(Transform root)
        {
            if (I) return I;
            var go = new GameObject("Critters");
            I = go.AddComponent<Critters>();
            return I;
        }

        /// <summary>Called by CastleView for each room as it's dressed.</summary>
        public static void Room(Room r, Transform root, Biome b, bool outdoor, int seed)
        {
            if (r.type == RoomType.Boss) return;
            var rng = new System.Random(seed * 31 + r.index * 977 + 5);
            var m = Get(root);
            if (!crowMat)
            {
                crowMat = Art.Color(new Color(0.04f, 0.04f, 0.05f), 0.45f);
                ratMat = Art.Color(new Color(0.22f, 0.19f, 0.17f), 0.2f);
                batMat = Art.Color(new Color(0.07f, 0.06f, 0.06f), 0.15f);
                eyeMat = Art.Glow(new Color(1f, 0.25f, 0.1f), 1.5f);
            }
            var a = b.look;
            float hw = r.rect.width * 0.5f - 2.2f, hd = r.rect.height * 0.5f - 2.2f;
            if (hw < 1f || hd < 1f) return;
            var c = r.Center;
            Vector3 Inside() => c + new Vector3(((float)rng.NextDouble() * 2 - 1) * hw, 0, ((float)rng.NextDouble() * 2 - 1) * hd);
            Vector3 ByWall()
            {
                int side = rng.Next(4); float u = (float)rng.NextDouble() * 2 - 1;
                return c + side switch { 0 => new Vector3(-hw, 0, u * hd), 1 => new Vector3(hw, 0, u * hd), 2 => new Vector3(u * hw, 0, -hd), _ => new Vector3(u * hw, 0, hd) };
            }

            bool crows = outdoor && a != Area.Frostpeak && b.id != Area.EmberThrone;
            bool rats = !outdoor && (a == Area.Catacombs || a == Area.Castle || a == Area.Forge || b.id == Area.Undercroft);
            bool bats = !outdoor && (a == Area.Catacombs || b.id == Area.Undercroft);

            if (crows && rng.NextDouble() < 0.55)
            {
                var flock = Inside();
                int n = 3 + rng.Next(4);
                for (int i = 0; i < n; i++) m.all.Add(m.Crow(root, flock + new Vector3((float)rng.NextDouble() * 2.4f - 1.2f, 0, (float)rng.NextDouble() * 2.4f - 1.2f), rng, r));
            }
            if (rats && rng.NextDouble() < 0.6)
            {
                int n = 1 + rng.Next(3);
                for (int i = 0; i < n; i++) m.all.Add(m.Rat(root, ByWall(), rng, r));
            }
            if (bats && rng.NextDouble() < 0.55)
            {
                var spot = Inside();
                int n = 4 + rng.Next(5);
                for (int i = 0; i < n; i++)
                    m.all.Add(m.Bat(root, spot + new Vector3((float)rng.NextDouble() * 2f - 1f, r.height - 0.35f, (float)rng.NextDouble() * 2f - 1f), rng, r));
            }
            if (outdoor && (a == Area.Forest || a == Area.Marsh)) Fireflies(root, c, hw, hd, a == Area.Marsh ? new Color(0.7f, 1f, 0.45f) : new Color(1f, 0.9f, 0.45f));
            if (outdoor && (a == Area.Forest || a == Area.Courtyard) && rng.NextDouble() < 0.7) Leaves(root, c, hw, hd);
        }

        // ------------------------------------------------------------ bodies

        static Transform Part(Transform parent, PrimitiveType p, Vector3 lp, Vector3 s, Material m, Vector3? rot = null)
        {
            var go = GameObject.CreatePrimitive(p);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp; go.transform.localScale = s;
            if (rot.HasValue) go.transform.localEulerAngles = rot.Value;
            var rd = go.GetComponent<Renderer>(); rd.sharedMaterial = m; rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static Transform Wing(Transform body, float side, Vector3 at, Vector3 size, Material m)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(body, false); pivot.localPosition = at;
            Part(pivot, PrimitiveType.Cube, new Vector3(side * size.x * 0.5f, 0, 0), size, m);
            return pivot;
        }

        C Crow(Transform root, Vector3 p, System.Random rng, Room r)
        {
            var t = new GameObject("Crow").transform; t.SetParent(root, false); t.position = p;
            float s = 0.85f + (float)rng.NextDouble() * 0.3f;
            t.localScale = Vector3.one * s;
            var body = new GameObject("Body").transform; body.SetParent(t, false);
            Part(body, PrimitiveType.Sphere, new Vector3(0, 0.16f, 0), new Vector3(0.14f, 0.14f, 0.3f), crowMat);
            Part(body, PrimitiveType.Sphere, new Vector3(0, 0.27f, 0.14f), new Vector3(0.1f, 0.1f, 0.11f), crowMat);
            Part(body, PrimitiveType.Cube, new Vector3(0, 0.26f, 0.22f), new Vector3(0.025f, 0.025f, 0.08f), crowMat, new Vector3(10, 0, 0));   // beak
            Part(body, PrimitiveType.Cube, new Vector3(0, 0.17f, -0.2f), new Vector3(0.09f, 0.015f, 0.16f), crowMat, new Vector3(-12, 0, 0)); // tail
            Part(body, PrimitiveType.Cylinder, new Vector3(-0.035f, 0.05f, 0), new Vector3(0.012f, 0.05f, 0.012f), crowMat);
            Part(body, PrimitiveType.Cylinder, new Vector3(0.035f, 0.05f, 0), new Vector3(0.012f, 0.05f, 0.012f), crowMat);
            var c = new C { kind = K.Crow, t = t, home = p, yaw = rng.Next(360), phase = (float)rng.NextDouble() * 10f, room = r, scare = 6.5f };
            c.wingL = Wing(body, -1, new Vector3(-0.06f, 0.2f, 0.02f), new Vector3(0.3f, 0.012f, 0.16f), crowMat);
            c.wingR = Wing(body, 1, new Vector3(0.06f, 0.2f, 0.02f), new Vector3(0.3f, 0.012f, 0.16f), crowMat);
            c.wingL.localEulerAngles = new Vector3(0, 0, -70); c.wingR.localEulerAngles = new Vector3(0, 0, 70);   // folded
            c.wingL.localScale = c.wingR.localScale = new Vector3(0.5f, 1, 1);
            t.rotation = Quaternion.Euler(0, c.yaw, 0);
            return c;
        }

        C Rat(Transform root, Vector3 p, System.Random rng, Room r)
        {
            var t = new GameObject("Rat").transform; t.SetParent(root, false); t.position = p;
            var body = new GameObject("Body").transform; body.SetParent(t, false);
            Part(body, PrimitiveType.Sphere, new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.085f, 0.2f), ratMat);
            Part(body, PrimitiveType.Sphere, new Vector3(0, 0.07f, 0.12f), new Vector3(0.065f, 0.06f, 0.09f), ratMat);
            Part(body, PrimitiveType.Sphere, new Vector3(-0.025f, 0.11f, 0.11f), new Vector3(0.03f, 0.03f, 0.012f), ratMat);
            Part(body, PrimitiveType.Sphere, new Vector3(0.025f, 0.11f, 0.11f), new Vector3(0.03f, 0.03f, 0.012f), ratMat);
            Part(body, PrimitiveType.Cylinder, new Vector3(0, 0.03f, -0.2f), new Vector3(0.012f, 0.11f, 0.012f), ratMat, new Vector3(80, 0, 0));   // tail
            if (rng.NextDouble() < 0.5)
            {
                Part(body, PrimitiveType.Sphere, new Vector3(-0.02f, 0.085f, 0.16f), Vector3.one * 0.012f, eyeMat);
                Part(body, PrimitiveType.Sphere, new Vector3(0.02f, 0.085f, 0.16f), Vector3.one * 0.012f, eyeMat);
            }
            var c = new C { kind = K.Rat, t = t, home = p, yaw = rng.Next(360), phase = (float)rng.NextDouble() * 10f, room = r, scare = 4.5f };
            t.rotation = Quaternion.Euler(0, c.yaw, 0);
            return c;
        }

        C Bat(Transform root, Vector3 p, System.Random rng, Room r)
        {
            var t = new GameObject("Bat").transform; t.SetParent(root, false); t.position = p;
            var body = new GameObject("Body").transform; body.SetParent(t, false);
            Part(body, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.08f, 0.13f, 0.08f), batMat);
            Part(body, PrimitiveType.Sphere, new Vector3(0, -0.09f, 0), new Vector3(0.06f, 0.06f, 0.06f), batMat);
            Part(body, PrimitiveType.Cube, new Vector3(-0.02f, -0.13f, 0), new Vector3(0.015f, 0.04f, 0.01f), batMat, new Vector3(0, 0, 15));
            Part(body, PrimitiveType.Cube, new Vector3(0.02f, -0.13f, 0), new Vector3(0.015f, 0.04f, 0.01f), batMat, new Vector3(0, 0, -15));
            var c = new C { kind = K.Bat, t = t, home = p, yaw = rng.Next(360), phase = (float)rng.NextDouble() * 10f, room = r, scare = 7f };
            c.wingL = Wing(body, -1, new Vector3(-0.03f, 0.02f, 0), new Vector3(0.22f, 0.01f, 0.12f), batMat);
            c.wingR = Wing(body, 1, new Vector3(0.03f, 0.02f, 0), new Vector3(0.22f, 0.01f, 0.12f), batMat);
            c.wingL.localEulerAngles = new Vector3(0, 0, 85); c.wingR.localEulerAngles = new Vector3(0, 0, -85);   // wrapped around itself
            c.wingL.localScale = c.wingR.localScale = new Vector3(0.45f, 1, 1);
            t.rotation = Quaternion.Euler(0, c.yaw, 0);
            return c;
        }

        static void Fireflies(Transform root, Vector3 c, float hw, float hd, Color col)
        {
            var go = new GameObject("Fireflies"); go.transform.SetParent(root, false); go.transform.position = c + Vector3.up * 1.1f;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0.05f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = col;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = Mathf.Clamp(hw * hd * 0.06f, 2f, 8f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(hw * 2f, 1.6f, hd * 2f);
            var n = ps.noise; n.enabled = true; n.strength = 0.35f; n.frequency = 0.25f; n.scrollSpeed = 0.15f;
            var col2 = ps.colorOverLifetime; col2.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0.2f, 0.35f), new GradientAlphaKey(1, 0.55f), new GradientAlphaKey(0.3f, 0.75f), new GradientAlphaKey(0, 1) });
            col2.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white);
            ps.Play();
        }

        static void Leaves(Transform root, Vector3 c, float hw, float hd)
        {
            var go = new GameObject("FallingLeaves"); go.transform.SetParent(root, false); go.transform.position = c + Vector3.up * 7f;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
            main.startSizeZ = 1f;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.3f, 0.08f), new Color(0.75f, 0.55f, 0.15f));
            main.gravityModifier = 0.03f;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = Mathf.Clamp(hw * hd * 0.02f, 1f, 4f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(hw * 2f, 0.5f, hd * 2f);
            var n = ps.noise; n.enabled = true; n.strength = 0.6f; n.frequency = 0.3f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-2f, 2f); rot.y = new ParticleSystem.MinMaxCurve(-2f, 2f); rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Mesh;
            pr.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            pr.sharedMaterial = Art.Color(new Color(0.6f, 0.38f, 0.12f), 0.1f);
            pr.alignment = ParticleSystemRenderSpace.World;
            ps.Play();
        }

        // ------------------------------------------------------------ behaviour

        readonly List<Vector3> movers = new List<Vector3>();

        void Update()
        {
            if (all.Count == 0 || !Game.I) return;
            float dt = Time.deltaTime, now = Time.time;
            movers.Clear();
            foreach (var p in Game.I.players) if (p.hero && !p.hero.down) movers.Add(p.hero.Pos);
            foreach (var e in Game.I.enemies.Values) if (e && e.Alive && movers.Count < 24) movers.Add(e.transform.position);
            var cam = Game.I.cam ? Game.I.cam.transform.position : Vector3.zero;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var c = all[i];
                if (!c.t) { all.RemoveAt(i); continue; }
                // asleep while nobody is anywhere near (cheap)
                bool near = (c.t.position - cam).sqrMagnitude < 45f * 45f;
                c.t.gameObject.SetActive(near || c.fleeing);
                if (!near && !c.fleeing) continue;
                if (!c.fleeing)
                {
                    Vector3 threat = Vector3.zero; float best = c.scare;
                    foreach (var m in movers) { float d = Hero.Flat(m - c.t.position).magnitude; if (d < best) { best = d; threat = m; } }
                    if (best < c.scare) Scare(c, threat);
                }
                switch (c.kind)
                {
                    case K.Crow: CrowTick(c, dt, now); break;
                    case K.Rat: RatTick(c, dt, now); break;
                    case K.Bat: BatTick(c, dt, now); break;
                }
                if (c.fleeing && c.fleeT > (c.kind == K.Rat ? 2.2f : 5f)) { Destroy(c.t.gameObject); all.RemoveAt(i); }
            }
        }

        void Scare(C c, Vector3 threat)
        {
            c.fleeing = true; c.fleeT = 0;
            var away = Hero.Flat(c.t.position - threat); if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere; away.y = 0; away.Normalize();
            away = Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * away;
            switch (c.kind)
            {
                case K.Crow:
                    c.vel = away * Random.Range(4f, 6f) + Vector3.up * Random.Range(3.5f, 5f);
                    if (Random.value < 0.4f) Sfx.Play("swing", c.t.position, 0.35f, 0.4f);
                    // a whole flock goes when one does
                    foreach (var o in all) if (o != c && o.kind == K.Crow && !o.fleeing && (o.t.position - c.t.position).sqrMagnitude < 9f) { o.scare = 99f; }
                    break;
                case K.Rat:
                    // run along the wall, away from the threat; squeak
                    c.vel = away * Random.Range(3.5f, 5f);
                    if (Random.value < 0.5f) Sfx.Play("click", c.t.position, 0.3f, 0.6f);
                    break;
                case K.Bat:
                    c.vel = away * Random.Range(3f, 5f) + Vector3.down * 1.5f;
                    foreach (var o in all) if (o != c && o.kind == K.Bat && !o.fleeing && (o.t.position - c.t.position).sqrMagnitude < 16f) o.scare = 99f;
                    break;
            }
        }

        void CrowTick(C c, float dt, float now)
        {
            var body = c.t.GetChild(0);
            if (!c.fleeing)
            {
                // peck, hop, look around
                float pk = Mathf.Sin((now + c.phase) * 1.7f);
                body.localRotation = Quaternion.Euler(pk > 0.85f ? 35f * (pk - 0.85f) / 0.15f : 0f, 0, 0);
                c.timer -= dt;
                if (c.timer <= 0)
                {
                    c.timer = Random.Range(1.5f, 4f);
                    c.yaw += Random.Range(-90f, 90f);
                    if (Random.value < 0.4f) c.t.position = Vector3.MoveTowards(c.t.position, c.home + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f)), 0.35f);
                }
                c.t.rotation = Quaternion.RotateTowards(c.t.rotation, Quaternion.Euler(0, c.yaw, 0), 400f * dt);
                return;
            }
            c.fleeT += dt;
            c.vel += Vector3.up * (2.5f - c.vel.y * 0.3f) * dt;
            c.t.position += c.vel * dt;
            var flat = Hero.Flat(c.vel);
            if (flat.sqrMagnitude > 0.01f) c.t.rotation = Quaternion.Slerp(c.t.rotation, Quaternion.LookRotation(flat), 8f * dt);
            body.localRotation = Quaternion.Euler(-20f, 0, 0);
            float flap = Mathf.Sin(now * 26f + c.phase) * 55f;
            c.wingL.localScale = c.wingR.localScale = Vector3.one;
            c.wingL.localEulerAngles = new Vector3(0, 0, flap); c.wingR.localEulerAngles = new Vector3(0, 0, -flap);
        }

        void RatTick(C c, float dt, float now)
        {
            var body = c.t.GetChild(0);
            var r = c.room.rect;
            if (!c.fleeing)
            {
                c.timer -= dt;
                if (c.timer <= 0)
                {
                    c.timer = Random.Range(0.6f, 2.5f);
                    c.yaw += Random.Range(-120f, 120f);
                    c.vel = Random.value < 0.6f ? Quaternion.Euler(0, c.yaw, 0) * Vector3.forward * Random.Range(0.6f, 1.4f) : Vector3.zero;
                }
                // stay near home
                if ((c.t.position - c.home).magnitude > 1.6f) { c.vel = (c.home - c.t.position).normalized * 1f; c.yaw = Quaternion.LookRotation(c.vel).eulerAngles.y; }
                c.vel = Vector3.MoveTowards(c.vel, Vector3.zero, dt * 1.2f);
            }
            else c.fleeT += dt;
            var p = c.t.position + c.vel * dt;
            p.x = Mathf.Clamp(p.x, r.xMin + 0.6f, r.xMax - 0.6f); p.z = Mathf.Clamp(p.z, r.yMin + 0.6f, r.yMax - 0.6f);
            if (c.fleeing)
            {
                // slide along the wall it hit
                if (Mathf.Abs(p.x - (r.xMin + 0.6f)) < 0.01f || Mathf.Abs(p.x - (r.xMax - 0.6f)) < 0.01f) c.vel.x = 0;
                if (Mathf.Abs(p.z - (r.yMin + 0.6f)) < 0.01f || Mathf.Abs(p.z - (r.yMax - 0.6f)) < 0.01f) c.vel.z = 0;
                if (c.vel.sqrMagnitude < 1f) c.vel = (Random.value < 0.5f ? Vector3.right : Vector3.forward) * 4f * (Random.value < 0.5f ? 1 : -1);
                if (c.fleeT > 1.6f) c.t.localScale = Vector3.one * Mathf.Clamp01((2.2f - c.fleeT) / 0.6f);   // into a crack
            }
            c.t.position = p;
            if (c.vel.sqrMagnitude > 0.04f) c.t.rotation = Quaternion.RotateTowards(c.t.rotation, Quaternion.LookRotation(Hero.Flat(c.vel)), 900f * dt);
            float spd = c.vel.magnitude;
            body.localPosition = Vector3.up * (spd > 0.2f ? Mathf.Abs(Mathf.Sin(now * 28f + c.phase)) * 0.02f : 0f);
        }

        void BatTick(C c, float dt, float now)
        {
            var body = c.t.GetChild(0);
            if (!c.fleeing)
            {
                body.localRotation = Quaternion.Euler(Mathf.Sin(now * 0.8f + c.phase) * 6f, 0, 180f);   // hanging upside down
                return;
            }
            c.fleeT += dt;
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, 10f * dt);
            // erratic flight, held between the floor and the ceiling
            var wob = new Vector3(Mathf.Sin(now * 7f + c.phase), Mathf.Sin(now * 9f + c.phase * 2f) * 0.6f, Mathf.Cos(now * 6f + c.phase));
            c.vel += wob * 14f * dt;
            float y = c.t.position.y;
            c.vel.y += ((1.8f + c.room.height * 0.35f) - y) * 2f * dt;
            c.vel = Vector3.ClampMagnitude(c.vel, 7f);
            c.t.position += c.vel * dt;
            var flat = Hero.Flat(c.vel);
            if (flat.sqrMagnitude > 0.01f) c.t.rotation = Quaternion.LookRotation(flat);
            float flap = Mathf.Sin(now * 34f + c.phase) * 65f;
            c.wingL.localScale = c.wingR.localScale = Vector3.one;
            c.wingL.localEulerAngles = new Vector3(0, 0, flap); c.wingR.localEulerAngles = new Vector3(0, 0, -flap);
            if (c.fleeT > 4.2f) c.t.localScale = Vector3.one * Mathf.Clamp01((5f - c.fleeT) / 0.8f);
        }

        public static int Count => I ? I.all.Count : 0;
        /// <summary>Autotest: where a calm crow / rat / bat is (0, 1, 2), if any.</summary>
        public static bool Find(int kind, out Vector3 at)
        {
            at = Vector3.zero;
            if (!I) return false;
            foreach (var c in I.all) if ((int)c.kind == kind && !c.fleeing && c.t) { at = c.t.position; return true; }
            return false;
        }
        public static int CountOf(int kind) { int n = 0; if (I) foreach (var c in I.all) if ((int)c.kind == kind) n++; return n; }
    }
}
