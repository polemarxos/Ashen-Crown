using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Armour, robes, hoods and capes built in code and parented to the UAL skeleton's bones, so they move with
    /// every animation. Each piece is built in metres in a "bone frame" (+y along the bone toward its child,
    /// +z toward the character's front) and placed from the bind pose when the rig is made.
    /// </summary>
    public static class Armor
    {
        public enum Kit { None, Knight, Pyromancer, Rogue, Warden, Hollow, Ghoul, Cultist, Brute, King,
            Soldier, Bandit, Wretch, Wraith, Skeleton, Golem, Captain, Hunt, BogMother, Rime, Abbot, Forgemaster }

        class Ctx
        {
            public Transform model, rig;
            public Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            public Vector3 fwd;
            public float scale = 1f;   // character scale (boss 2.1): pieces are authored for a 1.8 m person
            public Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
        }

        public static Kit For(string mat) => mat switch
        {
            "C_Knight" => Kit.Knight, "C_Pyro" => Kit.Pyromancer, "C_Rogue" => Kit.Rogue, "C_Warden" => Kit.Warden,
            "C_Hollow" => Kit.Hollow, "C_Ghoul" or "K_Mimic" => Kit.Ghoul, "C_Cultist" => Kit.Cultist, "C_Brute" => Kit.Brute, "C_Boss" => Kit.King,
            "K_Soldier" => Kit.Soldier, "K_Bandit" => Kit.Bandit, "K_Wretch" => Kit.Wretch, "K_Wraith" => Kit.Wraith, "K_Skeleton" => Kit.Skeleton,
            "K_Golem" => Kit.Golem, "K_Captain" => Kit.Captain, "K_Hunt" => Kit.Hunt, "K_BogMother" => Kit.BogMother, "K_Rime" => Kit.Rime,
            "K_Abbot" => Kit.Abbot, "K_Forgemaster" => Kit.Forgemaster,
            _ => Kit.None,
        };

        /// <summary>Material for the bare body under the armour (mail, cloth, bone...).</summary>
        public static string BodyMat(Kit k) => k switch
        {
            Kit.Knight => "C_Mail", Kit.Warden => "C_Mail", Kit.Pyromancer => "C_Cloth_Dark", Kit.Rogue => "C_Cloth_Dark",
            Kit.Hollow => "C_Bone", Kit.Ghoul => "C_Ghoul", Kit.Cultist => "C_Cloth_Dark", Kit.Brute => "C_Brute", Kit.King => "C_Mail",
            Kit.Soldier => "C_Mail", Kit.Bandit => "C_Cloth_Dark", Kit.Wretch => "C_Ghoul", Kit.Wraith => "C_Cloth_Dark", Kit.Skeleton => "C_Bone",
            Kit.Golem => "C_Forge", Kit.Captain => "C_Mail", Kit.Hunt => "C_Cloth_Dark", Kit.BogMother => "C_Ghoul", Kit.Rime => "C_Mail",
            Kit.Abbot => "C_Bone", Kit.Forgemaster => "C_Forge",
            _ => null,
        };

        public static void Dress(Transform rig, Transform model, Kit kit, float scale = 1f, bool real = false)
        {
            if (kit == Kit.None) return;
            var c = new Ctx { model = model, rig = rig, fwd = rig.forward, scale = scale };
            current = c;
            foreach (var t in model.GetComponentsInChildren<Transform>()) if (!c.bones.ContainsKey(t.name)) c.bones[t.name] = t;
            switch (kit)
            {
                case Kit.Knight:
                    Plate(c, "C_Knight", 1f);
                    GreatHelm(c, "C_Knight");
                    Plume(c, "C_Cloth_Red");
                    Cape(c, "C_Cloth_Red", 0.95f);
                    Tassets(c, "C_Knight", 0.32f, 1f);
                    break;
                case Kit.Warden when real:
                    Plate(c, "C_Warden", 0.9f);
                    OpenHelm(c, "C_Warden");
                    Skirt(c, "C_Cloth_White", 0.58f, 1.15f);
                    Cape(c, "C_Cloth_Blue", 0.8f);
                    break;
                case Kit.Pyromancer when real:
                    Skirt(c, "C_Cloth_Red", 0.92f, 2.5f);
                    Mantle(c, "C_Cloth_Red");
                    Bracers(c, "C_Leather");
                    break;
                case Kit.Rogue when real:
                    Cape(c, "C_Cloth_Dark", 0.55f);
                    break;
                case Kit.Soldier when real:
                    Plate(c, "C_Mail", 0.95f);
                    KettleHelm(c, "C_Rust");
                    Tassets(c, "C_Rust", 0.3f, 1f);
                    Cape(c, "C_Cloth_Red", 0.55f);
                    break;
                case Kit.Bandit when real:
                    Cape(c, "C_Fur", 0.4f);
                    break;
                case Kit.Hunt when real:
                    Mantle(c, "C_Fur");
                    Cape(c, "C_Fur", 0.9f, wide: 1.2f);
                    break;
                case Kit.Warden:
                    Plate(c, "C_Warden", 0.9f);
                    OpenHelm(c, "C_Warden");
                    Face(c, "C_Warden", null, lower: true);
                    Human(c, new Color(0.62f, 0.45f, 0.36f), new Color(0.25f, 0.35f, 0.5f), true);
                    Skirt(c, "C_Cloth_White", 0.58f, 1.15f);
                    Cape(c, "C_Cloth_Blue", 0.8f);
                    break;
                case Kit.Pyromancer:
                    Skirt(c, "C_Cloth_Red", 0.92f, 2.5f);
                    Torso(c, "C_Cloth_Red", 1.06f);
                    Mantle(c, "C_Cloth_Dark");
                    Hood(c, "C_Cloth_Red", false);
                    Human(c, new Color(0.7f, 0.52f, 0.42f), new Color(0.35f, 0.22f, 0.1f), false);
                    Bracers(c, "C_Leather");
                    Belt(c, "C_Leather");
                    break;
                case Kit.Rogue:
                    Torso(c, "C_Leather", 1.04f);
                    Hood(c, "C_Cloth_Dark", true);
                    Human(c, new Color(0.55f, 0.4f, 0.32f), new Color(0.2f, 0.4f, 0.25f), true);
                    Bracers(c, "C_Leather");
                    Belt(c, "C_Leather");
                    Skirt(c, "C_Cloth_Dark", 0.3f, 1.05f);
                    Boots(c, "C_Leather");
                    Cape(c, "C_Cloth_Dark", 0.55f);
                    break;
                case Kit.Hollow:
                    KettleHelm(c, "C_Rust");
                    Face(c, "C_Bone", new Color(1f, 0.45f, 0.15f));
                    Torso(c, "C_Rust", 1.05f, front: true);
                    Skirt(c, "C_Cloth_Rag", 0.45f, 1.2f);
                    Pauldron(c, "upperarm_l", "C_Rust", 0.11f);
                    break;
                case Kit.Ghoul:
                    Skirt(c, "C_Cloth_Rag", 0.25f, 1.1f);
                    Face(c, "C_Bone", new Color(0.5f, 1f, 0.4f));
                    Hood(c, "C_Cloth_Rag", false);
                    break;
                case Kit.Cultist:
                    Skirt(c, "C_Cloth_Purple", 0.92f, 2.4f);
                    Torso(c, "C_Cloth_Purple", 1.06f);
                    Hood(c, "C_Cloth_Purple", false, glowEyes: true);
                    Belt(c, "C_Leather");
                    break;
                case Kit.Brute:
                    Plate(c, "C_Rust", 1.2f, spikes: true);
                    HornedHelm(c, "C_Rust");
                    Tassets(c, "C_Rust", 0.36f, 1.15f);
                    break;
                case Kit.King:
                    Plate(c, "C_Boss", 1.25f, spikes: true);
                    GreatHelm(c, "C_Boss");
                    Crown(c);
                    Cape(c, "C_Cloth_Red", 1.15f, wide: 1.3f);
                    Skirt(c, "C_Boss", 0.55f, 1.25f);
                    break;

                // area enemies
                case Kit.Soldier:
                    Plate(c, "C_Mail", 0.95f);
                    KettleHelm(c, "C_Rust");
                    Face(c, "C_Mail", null, lower: true);
                    Human(c, new Color(0.6f, 0.45f, 0.36f), new Color(0.3f, 0.25f, 0.2f), true);
                    Tassets(c, "C_Rust", 0.3f, 1f);
                    Cape(c, "C_Cloth_Red", 0.55f);
                    break;
                case Kit.Bandit:
                    Torso(c, "C_Leather", 1.04f);
                    Hood(c, "C_Cloth_Brown", true);
                    Human(c, new Color(0.58f, 0.42f, 0.33f), new Color(0.25f, 0.2f, 0.15f), true);
                    Bracers(c, "C_Leather");
                    Belt(c, "C_Leather");
                    Skirt(c, "C_Cloth_Brown", 0.32f, 1.05f);
                    Boots(c, "C_Leather");
                    Cape(c, "C_Fur", 0.4f);
                    break;
                case Kit.Wretch:
                    Skirt(c, "C_Cloth_Green", 0.5f, 1.35f);
                    Hood(c, "C_Cloth_Green", false);
                    Face(c, "C_Bone", new Color(0.55f, 1f, 0.3f));
                    break;
                case Kit.Wraith:
                    Skirt(c, "C_Cloth_White", 1.0f, 2.6f);
                    Torso(c, "C_Cloth_White", 1.06f);
                    Mantle(c, "C_Frost");
                    Hood(c, "C_Frost", false, glowEyes: true);
                    break;
                case Kit.Skeleton:
                    Face(c, "C_Bone", new Color(0.6f, 0.9f, 1f));
                    KettleHelm(c, "C_Rust");
                    Pauldron(c, "upperarm_r", "C_Rust", 0.1f);
                    Skirt(c, "C_Cloth_Rag", 0.38f, 1.15f);
                    Belt(c, "C_Leather");
                    break;
                case Kit.Golem:
                    Plate(c, "C_Forge", 1.35f, spikes: true);
                    HornedHelm(c, "C_Forge");
                    Tassets(c, "C_Forge", 0.36f, 1.2f);
                    break;
                case Kit.Captain:
                    Plate(c, "C_Knight", 1.2f, spikes: true);
                    GreatHelm(c, "C_Knight");
                    Plume(c, "C_Cloth_Red");
                    Cape(c, "C_Cloth_Red", 1.1f, wide: 1.3f);
                    Tassets(c, "C_Knight", 0.38f, 1.15f);
                    break;
                case Kit.Hunt:
                    Torso(c, "C_Leather", 1.06f);
                    Mantle(c, "C_Fur");
                    Hood(c, "C_Cloth_Brown", true, glowEyes: true);
                    Cape(c, "C_Fur", 0.9f, wide: 1.2f);
                    Bracers(c, "C_Leather");
                    Belt(c, "C_Leather");
                    Boots(c, "C_Leather");
                    Skirt(c, "C_Cloth_Brown", 0.4f, 1.15f);
                    break;
                case Kit.BogMother:
                    Skirt(c, "C_Cloth_Green", 1.0f, 2.8f);
                    Mantle(c, "C_Cloth_Green");
                    Face(c, "C_Bone", new Color(0.55f, 1f, 0.3f));
                    Hood(c, "C_Cloth_Rag", false);
                    break;
                case Kit.Rime:
                    Plate(c, "C_Frost", 1.25f, spikes: true);
                    HornedHelm(c, "C_Frost");
                    Cape(c, "C_Cloth_Blue", 1.1f, wide: 1.3f);
                    Skirt(c, "C_Frost", 0.5f, 1.2f);
                    break;
                case Kit.Abbot:
                    Skirt(c, "C_Cloth_Dark", 1.0f, 2.6f);
                    Torso(c, "C_Cloth_Dark", 1.06f);
                    Mantle(c, "C_Bone");
                    Face(c, "C_Bone", new Color(0.5f, 1f, 0.5f));
                    Hood(c, "C_Cloth_Dark", false);
                    Crown(c);
                    break;
                case Kit.Forgemaster:
                    Plate(c, "C_Forge", 1.3f, spikes: true);
                    GreatHelm(c, "C_Forge");
                    Skirt(c, "C_Leather", 0.6f, 1.2f);
                    Cape(c, "C_Cloth_Dark", 0.9f, wide: 1.2f);
                    break;
            }
        }

        // ------------------------------------------------------------ pieces

        static void Plate(Ctx c, string mat, float bulk, bool spikes = false)
        {
            Torso(c, mat, 1.08f * bulk, front: false, plate: true);
            Pauldron(c, "upperarm_l", mat, 0.12f * bulk, spikes);
            Pauldron(c, "upperarm_r", mat, 0.12f * bulk, spikes);
            foreach (var s in new[] { "_l", "_r" })
            {
                Limb(c, "lowerarm" + s, "hand" + s, mat, 0.052f, 0.045f, 0.15f, 0.85f);
                Limb(c, "calf" + s, "foot" + s, mat, 0.068f, 0.055f, 0.05f, 0.92f);
                Limb(c, "thigh" + s, "calf" + s, mat, 0.085f, 0.075f, 0.45f, 0.95f);
                Gauntlet(c, "hand" + s, mat);
            }
            Boots(c, mat);
        }

        static void Torso(Ctx c, string mat, float scale, bool front = false, bool plate = false)
        {
            var a = c.B("spine_01"); var b = c.B("neck_01");
            if (!a || !b) return;
            float lenW = Vector3.Distance(a.position, b.position), len = lenW / c.scale;
            var m = new Mb();
            // an elliptical barrel: wider at the chest, narrower at the waist
            m.Tube(new[] { (0f, 0.135f), (0.35f, 0.15f), (0.7f, 0.165f), (0.92f, 0.14f), (1.0f, 0.09f) }, len, 1.3f * scale, 0.95f * scale, 18, front ? 0.5f : 1f);
            if (plate)
            {
                // a raised ridge down the breastplate
                m.Box(new Vector3(-0.012f, len * 0.3f, 0.155f * 0.95f * scale), new Vector3(0.012f, len * 0.85f, 0.175f * 0.95f * scale));
            }
            Attach(c, "spine_01", "neck_01", m, mat, 0f);
        }

        static void Pauldron(Ctx c, string bone, string mat, float r, bool spikes = false)
        {
            var m = new Mb();
            m.Dome(r * 1.15f, r * 0.75f, r, 14, 7, 0.55f);
            if (spikes) for (int i = 0; i < 3; i++) m.Cone(new Vector3(-r * 0.5f + i * r * 0.5f, r * 0.7f, 0), r * 0.18f, r * 0.9f, 8);
            // dome sits on the shoulder: up = world up from the bone's frame, so build with y up and attach above the joint
            var t = c.B(bone);
            if (!t) return;
            var go = Make(m, mat, t, "pauldron");
            go.transform.position = t.position + Vector3.up * r * 0.25f * c.scale;
            var side = bone.EndsWith("_l") ? -c.rig.right : c.rig.right;
            go.transform.rotation = Quaternion.LookRotation(c.fwd, (Vector3.up + side * 0.55f).normalized);
            Unscale(go.transform, t);
        }

        static void Limb(Ctx c, string from, string to, string mat, float r0, float r1, float start, float end)
        {
            var a = c.B(from); var b = c.B(to);
            if (!a || !b) return;
            float lenW = Vector3.Distance(a.position, b.position), len = lenW / c.scale;
            var m = new Mb();
            m.Tube(new[] { (0f, r0), (1f, r1) }, len * (end - start), 1f, 1f, 12, 1f);
            Attach(c, from, to, m, mat, lenW * start);
        }

        static void Gauntlet(Ctx c, string hand, string mat)
        {
            var t = c.B(hand);
            var mid = c.B(hand.Replace("hand", "middle_01"));
            if (!t || !mid) return;
            float lenW = Vector3.Distance(t.position, mid.position), len = lenW / c.scale;
            var m = new Mb();
            m.Tube(new[] { (0f, 0.048f), (1f, 0.042f) }, len * 1.05f, 1.2f, 0.75f, 10, 1f);
            Attach(c, hand, hand.Replace("hand", "middle_01"), m, mat, -lenW * 0.1f);
        }

        static void Boots(Ctx c, string mat)
        {
            foreach (var s in new[] { "_l", "_r" })
            {
                var f = c.B("foot" + s); var ball = c.B("ball" + s);
                if (!f || !ball) continue;
                float lenW = Vector3.Distance(f.position, ball.position), len = lenW / c.scale;
                var m = new Mb();
                m.Tube(new[] { (0f, 0.062f), (0.7f, 0.058f), (1f, 0.045f) }, len * 1.25f, 1.1f, 0.85f, 10, 1f);
                Attach(c, "foot" + s, "ball" + s, m, mat, -lenW * 0.15f);
            }
        }

        static void Tassets(Ctx c, string mat, float length, float flare)
        {
            var p = c.B("pelvis");
            if (!p) return;
            var m = new Mb();
            m.Tube(new[] { (0f, 0.17f), (1f, 0.2f * flare) }, length, 1.25f, 1.0f, 16, 1f, down: true, gapFront: 0.3f);
            AttachDown(c, "pelvis", m, mat, 0.06f);
        }

        /// <summary>
        /// Robe or skirt: a hanging tube with soft vertical folds and an uneven hem. RobeCloth moves it every
        /// frame: legs push it out where they step, it trails back when running and keeps hanging upright.
        /// </summary>
        static void Skirt(Ctx c, string mat, float length, float flare)
        {
            var p = c.B("pelvis");
            if (!p) return;
            var m = new Mb();
            int segs = 28, rows = Mathf.Clamp(Mathf.RoundToInt(length * 14f), 4, 14);
            int folds = 9;
            float seed = Random.value * 10f;
            for (int i = 0; i <= rows; i++)
            {
                float t = i / (float)rows;
                // profile: snug at the waist, widening toward the hem
                float r = Mathf.Lerp(0.165f, 0.18f * flare, Mathf.SmoothStep(0, 1, Mathf.Pow(t, 0.8f)));
                for (int sgi = 0; sgi <= segs; sgi++)
                {
                    float f = sgi / (float)segs;
                    float a = (f - 0.5f) * Mathf.PI * 2f;
                    float fold = 1f + Mathf.Sin(a * folds + seed) * 0.07f * t * flare * 0.6f + Mathf.Sin(a * 4f + seed * 2f) * 0.03f * t;
                    float hem = t >= 1f ? Mathf.Sin(a * 3f + seed) * 0.025f * length : 0f;   // uneven hem
                    m.V(new Vector3(Mathf.Sin(a) * r * fold * 1.22f, -t * length + hem, Mathf.Cos(a) * r * fold * 1.05f), new Vector2(f * 3f, t * length * 4f));
                }
            }
            for (int i = 0; i < rows; i++)
                for (int sgi = 0; sgi < segs; sgi++)
                {
                    int a = i * (segs + 1) + sgi, b = a + segs + 1;
                    m.Tri(a, a + 1, b + 1); m.Tri(a, b + 1, b);
                }
            m.doubleSided = true;
            var go = Make(m, mat, p, "pelvis skirt");
            go.transform.position = p.position + Vector3.up * 0.08f * c.scale;
            go.transform.rotation = Quaternion.LookRotation(c.fwd, Vector3.up);
            Unscale(go.transform, p);
            if (length > 0.35f)
            {
                var cloth = go.AddComponent<RobeCloth>();
                cloth.rig = c.rig;
                cloth.legs = new[] { c.B("thigh_l"), c.B("calf_l"), c.B("foot_l"), c.B("thigh_r"), c.B("calf_r"), c.B("foot_r") };
                cloth.length = length; cloth.scale = c.scale;
            }
        }

        /// <summary>Robe cloth: legs push it out, it trails when moving, it hangs upright.</summary>
        public class RobeCloth : MonoBehaviour
        {
            public Transform rig; public Transform[] legs; public float length, scale = 1f;
            Mesh mesh; Vector3[] baseV, v; Vector3 lastPos; float sway, phase;
            Quaternion baseLocal; bool started;
            readonly Vector3[] lp = new Vector3[6];

            void Start()
            {
                mesh = GetComponent<MeshFilter>().mesh;
                baseV = mesh.vertices; v = (Vector3[])baseV.Clone();
                phase = Random.value * 10f;
                lastPos = transform.position;
                baseLocal = transform.localRotation;
                started = true;
            }

            void LateUpdate()
            {
                if (!started || mesh == null || !rig) return;
                // hang upright, facing where the character faces (the pelvis rocks with every step)
                var f = Vector3.ProjectOnPlane(rig.forward, Vector3.up);
                if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
                var vel = (transform.position - lastPos) / Mathf.Max(1e-4f, Time.deltaTime);
                lastPos = transform.position;
                float speed = Vector3.ProjectOnPlane(vel, Vector3.up).magnitude;
                sway = Mathf.Lerp(sway, Mathf.Clamp01(speed / 6f), Time.deltaTime * 4f);
                for (int i = 0; i < 6; i++) lp[i] = legs[i] ? transform.InverseTransformPoint(legs[i].position) : new Vector3(0, -99, 0);
                float t0 = Time.time * (1.5f + sway * 5f) + phase;
                var s = transform.lossyScale.x > 0 ? transform.lossyScale.x : 1f;
                float margin = 0.07f * scale / s;
                for (int i = 0; i < baseV.Length; i++)
                {
                    var p = baseV[i];
                    float k = length > 0 ? Mathf.Clamp01(-p.y / length) : 0;
                    var flat = new Vector2(p.x, p.z);
                    float rad = flat.magnitude;
                    var dir = rad > 1e-4f ? flat / rad : Vector2.up;
                    float push = 0f;
                    for (int leg = 0; leg < 2; leg++)
                    {
                        // the leg's position at this vertex's height (thigh → calf → foot)
                        var a = lp[leg * 3]; var b = lp[leg * 3 + 1]; var c = lp[leg * 3 + 2];
                        Vector3 at;
                        if (p.y >= b.y) at = Vector3.Lerp(a, b, Mathf.InverseLerp(a.y, b.y, p.y));
                        else at = Vector3.Lerp(b, c, Mathf.InverseLerp(b.y, c.y, p.y));
                        float along = Vector2.Dot(new Vector2(at.x, at.z), dir);
                        push = Mathf.Max(push, along + margin - rad);
                    }
                    float back = sway * 0.35f * k * k * length;
                    float ripple = Mathf.Sin(t0 + Mathf.Atan2(p.x, p.z) * 4f + k * 4f) * (0.008f + 0.025f * sway) * k;
                    var q = flat + dir * (Mathf.Max(0, push) + ripple);
                    v[i] = new Vector3(q.x, p.y + sway * 0.12f * k * k * length, q.y - back);
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }

        static void Belt(Ctx c, string mat)
        {
            var m = new Mb();
            m.Tube(new[] { (0f, 0.165f), (1f, 0.165f) }, 0.06f, 1.24f, 1.02f, 18, 1f, down: true);
            m.Box(new Vector3(-0.035f, -0.065f, 0.165f), new Vector3(0.035f, 0.005f, 0.19f));
            AttachDown(c, "pelvis", m, mat, 0.09f);
        }

        static void Bracers(Ctx c, string mat)
        {
            foreach (var s in new[] { "_l", "_r" }) Limb(c, "lowerarm" + s, "hand" + s, mat, 0.05f, 0.043f, 0.35f, 0.9f);
        }

        static void Mantle(Ctx c, string mat)
        {
            var n = c.B("neck_01");
            if (!n) return;
            var m = new Mb();
            m.Tube(new[] { (0f, 0.1f), (0.5f, 0.2f), (1f, 0.26f) }, 0.2f, 1.25f, 0.9f, 18, 1f, down: true);
            AttachDown(c, "neck_01", m, mat, 0.02f);
        }

        static void Cape(Ctx c, string mat, float length, float wide = 1f)
        {
            var sp = c.B("spine_03");
            if (!sp) return;
            var m = new Mb();
            // a gently curved sheet hanging from the shoulders down the back
            int cols = 14, rows = 12;
            float w = 0.42f * wide;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= cols; x++)
                {
                    float u = x / (float)cols, v = y / (float)rows;
                    float px = (u - 0.5f) * w * (1f + v * 0.35f);
                    float pz = -0.17f - 0.05f * Mathf.Sin(u * Mathf.PI) - v * 0.12f + Mathf.Sin(u * Mathf.PI * 7f) * 0.018f * v;   // pleats
                    m.V(new Vector3(px, 0.06f - v * length, pz), new Vector2(u * 2, v * 2 * length));
                }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int i = y * (cols + 1) + x;
                    m.Tri(i, i + cols + 2, i + 1); m.Tri(i, i + cols + 1, i + cols + 2);
                }
            m.doubleSided = true;
            var go = Make(m, mat, sp, "cape");
            go.transform.position = sp.position;
            go.transform.rotation = Quaternion.LookRotation(c.fwd, Vector3.up);
            Unscale(go.transform, sp);
            var hang = go.AddComponent<Hang>();
            hang.rig = c.rig;
            hang.legs = new[] { c.B("calf_l"), c.B("calf_r"), c.B("thigh_l"), c.B("thigh_r") };
        }

        /// <summary>Keeps a cape hanging down from its shoulder point instead of swinging rigidly with the spine.</summary>
        public class Hang : MonoBehaviour
        {
            public Transform rig; public Transform[] legs;
            Vector3 lastPos; float sway, phase;
            Mesh mesh; Vector3[] baseV, v; float length;
            void Start()
            {
                mesh = GetComponent<MeshFilter>().mesh;
                baseV = mesh.vertices; v = (Vector3[])baseV.Clone();
                foreach (var p in baseV) length = Mathf.Max(length, -p.y);
                phase = Random.value * 10f;
            }
            void LateUpdate()
            {
                if (!rig || mesh == null) return;
                var f = Vector3.ProjectOnPlane(rig.forward, Vector3.up).normalized;
                var vel = (transform.position - lastPos) / Mathf.Max(1e-4f, Time.deltaTime);
                lastPos = transform.position;
                float speed = Mathf.Max(0, Vector3.Dot(vel, f));
                sway = Mathf.Lerp(sway, Mathf.Clamp01(speed / 6f), Time.deltaTime * 3f);
                transform.rotation = Quaternion.LookRotation(f, Vector3.up);       // hangs from the shoulders
                // cloth: the lower part trails back when running and ripples a little
                float t0 = Time.time * (2f + sway * 6f) + phase;
                for (int i = 0; i < baseV.Length; i++)
                {
                    var p = baseV[i];
                    float k = length > 0 ? Mathf.Clamp01(-p.y / length) : 0;
                    float back = (0.08f + 0.9f * sway) * k * k * length;
                    float ripple = Mathf.Sin(t0 + p.x * 9f + k * 5f) * (0.015f + 0.05f * sway) * k;
                    float lift = sway * 0.45f * k * k * length;
                    float z = p.z - back + ripple;
                    // never through the legs: stay behind the calves and thighs
                    if (legs != null)
                        foreach (var l in legs)
                        {
                            if (!l) continue;
                            var lpp = transform.InverseTransformPoint(l.position);
                            if (Mathf.Abs(lpp.y - (p.y + lift)) < 0.35f && Mathf.Abs(lpp.x - p.x) < 0.14f) z = Mathf.Min(z, lpp.z - 0.1f);
                        }
                    v[i] = new Vector3(p.x, p.y + lift, z);
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }

        // ------------------------------------------------------------ heads

        static Transform Head(Ctx c) => c.B("Head") ?? c.B("neck_01");

        static GameObject HeadPiece(Ctx c, Mb m, string mat, string name, float lift = 0.02f)
        {
            var h = Head(c);
            if (!h) return null;
            var go = Make(m, mat, h, name);
            go.transform.position = h.position + Vector3.up * lift * c.scale;
            go.transform.rotation = Quaternion.LookRotation(c.fwd, Vector3.up);
            Unscale(go.transform, h);
            return go;
        }

        /// <summary>Covers the mannequin's face: a skull with glowing sockets, or (lower) a mail bevor.</summary>
        static void Face(Ctx c, string mat, Color? eyes, bool lower = false)
        {
            var m = new Mb();
            if (lower) m.Tube(new[] { (0f, 0.1f), (1f, 0.112f) }, 0.09f, 0.98f, 1.12f, 14, 0.5f, startY: -0.07f);
            else
            {
                m.Dome(0.098f, 0.16f, 0.118f, 14, 7, 0.5f, y0: -0.06f);        // brow to jaw, front half
                m.Box(new Vector3(-0.03f, -0.1f, 0.075f), new Vector3(0.03f, -0.05f, 0.11f));   // jaw
            }
            var go = HeadPiece(c, m, mat, "face");
            if (!go || eyes == null) return;
            foreach (var x in new[] { -0.035f, 0.035f })
            {
                var sock = CastleView.Prim(PrimitiveType.Sphere, go.transform, new Vector3(x, 0.03f, 0.105f), new Vector3(0.032f, 0.026f, 0.02f), Art.Mat("C_Black"));

                var eye = CastleView.Prim(PrimitiveType.Sphere, go.transform, new Vector3(x, 0.03f, 0.113f), Vector3.one * 0.011f, Art.Glow(eyes.Value, 5f));
                eye.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A living face for the ones who show it: skin, a nose, brows and eyes that blink and look around
        /// (FaceLife). eyesOnly: just the eyes and brows, for masks, bevors and open helms.
        /// </summary>
        static void Human(Ctx c, Color skin, Color iris, bool eyesOnly)
        {
            var skinM = Art.Color(skin, 0.35f, 0f);
            var m = new Mb();
            if (!eyesOnly)
            {
                m.Dome(0.096f, 0.15f, 0.114f, 14, 7, 0.5f, y0: -0.06f);
                m.Box(new Vector3(-0.012f, -0.005f, 0.108f), new Vector3(0.012f, 0.03f, 0.128f));   // nose
            }
            var face = HeadPiece(c, m, "C_Black", "face human");
            if (!face) return;
            face.GetComponent<Renderer>().sharedMaterial = skinM;
            var life = face.AddComponent<FaceLife>();
            life.rig = c.rig;
            var white = Art.Color(new Color(0.85f, 0.83f, 0.8f), 0.6f, 0f);
            var irisM = Art.Color(iris, 0.7f, 0f);
            var brow = Art.Color(skin * 0.35f, 0.2f, 0f);
            var lids = new List<Transform>(); var irises = new List<Transform>();
            foreach (var x in new[] { -0.034f, 0.034f })
            {
                var eye = CastleView.Prim(PrimitiveType.Sphere, face.transform, new Vector3(x, 0.03f, 0.1f), new Vector3(0.026f, 0.02f, 0.018f), white);
                var ir = CastleView.Prim(PrimitiveType.Sphere, face.transform, new Vector3(x, 0.03f, 0.109f), new Vector3(0.011f, 0.011f, 0.006f), irisM);
                var lid = CastleView.Prim(PrimitiveType.Sphere, face.transform, new Vector3(x, 0.036f, 0.104f), new Vector3(0.029f, 0.006f, 0.02f), skinM);
                CastleView.Prim(PrimitiveType.Cube, face.transform, new Vector3(x, 0.05f, 0.106f), new Vector3(0.03f, 0.006f, 0.008f), brow).localRotation = Quaternion.Euler(0, 0, x < 0 ? -8 : 8);
                foreach (var t in new[] { eye, ir, lid }) t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lids.Add(lid); irises.Add(ir);
            }
            life.lids = lids.ToArray(); life.irises = irises.ToArray();
        }

        /// <summary>Blinks, glances toward what the character is looking at, squints when hurt.</summary>
        public class FaceLife : MonoBehaviour
        {
            public Transform rig; public Transform[] lids, irises;
            Vector3[] irisBase; float nextBlink, blinkT; CharacterRig cr;
            void Start()
            {
                irisBase = new Vector3[irises.Length];
                for (int i = 0; i < irises.Length; i++) irisBase[i] = irises[i].localPosition;
                nextBlink = Time.time + Random.Range(1f, 4f);
                cr = rig ? rig.GetComponentInChildren<CharacterRig>() ?? rig.GetComponentInParent<CharacterRig>() : null;
            }
            void LateUpdate()
            {
                if (Time.time > nextBlink) { blinkT = 0.13f; nextBlink = Time.time + Random.Range(2f, 6f); }
                blinkT -= Time.deltaTime;
                float hurt = cr ? cr.hurt : 0f;
                float close = blinkT > 0 ? Mathf.Sin(blinkT / 0.13f * Mathf.PI) : Mathf.Lerp(0.15f, 0.55f, hurt);
                foreach (var l in lids)
                {
                    var s = l.localScale; s.y = Mathf.Lerp(0.006f, 0.024f, close);
                    l.localScale = s;
                    var p = l.localPosition; p.y = Mathf.Lerp(0.036f, 0.03f, close);
                    l.localPosition = p;
                }
                // eyes slide toward the look target
                Vector3 off = Vector3.zero;
                if (cr && cr.lookTarget.HasValue)
                {
                    var local = transform.InverseTransformPoint(cr.lookTarget.Value);
                    off = new Vector3(Mathf.Clamp(local.x * 0.01f, -0.006f, 0.006f), Mathf.Clamp(local.y * 0.01f, -0.003f, 0.003f), 0);
                }
                for (int i = 0; i < irises.Length; i++) irises[i].localPosition = Vector3.Lerp(irises[i].localPosition, irisBase[i] + off, Time.deltaTime * 10f);
            }
        }

        static void Plume(Ctx c, string mat)
        {
            var m = new Mb();
            for (int i = 0; i < 7; i++)
            {
                float a = (i - 3) * 0.16f;
                m.Cone(new Vector3(0, 0.24f, -0.02f + i * 0.012f), 0.022f, 0.16f + 0.03f * (3 - Mathf.Abs(i - 3)), 6, new Vector3(0, 1f, -0.9f + i * 0.25f + a));
            }
            HeadPiece(c, m, mat, "plume");
        }

        static void GreatHelm(Ctx c, string mat)
        {
            var m = new Mb();
            m.Tube(new[] { (0f, 0.118f), (0.6f, 0.122f), (1f, 0.112f) }, 0.24f, 0.92f, 1.02f, 18, 1f, startY: -0.06f);
            m.Dome(0.112f * 0.92f, 0.07f, 0.112f * 1.02f, 18, 6, 1f, y0: 0.18f);
            m.Tube(new[] { (0f, 0.125f), (1f, 0.125f) }, 0.022f, 0.93f, 1.03f, 18, 1f, startY: 0.12f);     // riveted band
            m.Box(new Vector3(-0.012f, -0.05f, 0.112f), new Vector3(0.012f, 0.2f, 0.128f));                 // ridge down the face
            var go = HeadPiece(c, m, mat, "helm");
            if (!go) return;
            // eye slit and breaths
            var slit = new Mb();
            slit.Box(new Vector3(-0.08f, 0.085f, 0.11f), new Vector3(0.08f, 0.1f, 0.13f));
            var s = Make(slit, "C_Black", go.transform, "slit");
            s.transform.localPosition = Vector3.zero; s.transform.localRotation = Quaternion.identity; s.transform.localScale = Vector3.one;
        }

        static void OpenHelm(Ctx c, string mat)
        {
            var m = new Mb();
            m.Dome(0.112f, 0.13f, 0.12f, 18, 8, 1f, y0: 0.06f);
            m.Box(new Vector3(-0.012f, -0.02f, 0.11f), new Vector3(0.012f, 0.1f, 0.13f)); // nasal
            HeadPiece(c, m, mat, "helm");
        }

        static void KettleHelm(Ctx c, string mat)
        {
            var m = new Mb();
            m.Dome(0.115f, 0.12f, 0.12f, 16, 7, 1f, y0: 0.07f);
            m.Tube(new[] { (0f, 0.12f), (1f, 0.2f) }, 0.03f, 1f, 1f, 18, 1f, startY: 0.05f, down: true);
            HeadPiece(c, m, mat, "helm");
        }

        static void HornedHelm(Ctx c, string mat)
        {
            var m = new Mb();
            m.Dome(0.118f, 0.13f, 0.122f, 16, 8, 1f, y0: 0.05f);
            m.Tube(new[] { (0f, 0.118f), (1f, 0.12f) }, 0.12f, 1f, 1.03f, 16, 1f, startY: -0.06f);
            m.Cone(new Vector3(-0.11f, 0.13f, 0), 0.03f, 0.16f, 8, new Vector3(-0.7f, 1f, 0.2f));
            m.Cone(new Vector3(0.11f, 0.13f, 0), 0.03f, 0.16f, 8, new Vector3(0.7f, 1f, 0.2f));
            HeadPiece(c, m, mat, "helm");
        }

        static void Hood(Ctx c, string mat, bool mask, bool glowEyes = false)
        {
            var m = new Mb();
            m.Dome(0.135f, 0.17f, 0.145f, 18, 8, 0.78f, y0: 0.02f, openFront: 0.32f);
            m.Tube(new[] { (0f, 0.14f), (1f, 0.2f) }, 0.16f, 1.05f, 1f, 18, 0.78f, down: true, startY: 0.02f, gapFront: 0.32f);
            m.doubleSided = true;
            var go = HeadPiece(c, m, mat, "hood");
            if (!go) return;
            if (mask)
            {
                var band = new Mb();
                band.Tube(new[] { (0f, 0.1f), (1f, 0.104f) }, 0.07f, 0.95f, 1.08f, 14, 0.5f, startY: -0.04f);
                var b = Make(band, "C_Black", go.transform, "mask");
                b.transform.localPosition = Vector3.zero; b.transform.localRotation = Quaternion.identity; b.transform.localScale = Vector3.one;
            }
            var shade = new Mb();
            shade.Box(new Vector3(-0.085f, -0.02f, 0.06f), new Vector3(0.085f, 0.13f, 0.1f));
            var sh = Make(shade, "C_Black", go.transform, "shade");
            sh.transform.localPosition = Vector3.zero; sh.transform.localRotation = Quaternion.identity; sh.transform.localScale = Vector3.one;
            if (glowEyes)
            {
                foreach (var x in new[] { -0.035f, 0.035f })
                {
                    var eye = CastleView.Prim(PrimitiveType.Sphere, go.transform, new Vector3(x, 0.06f, 0.105f), Vector3.one * 0.022f, Art.Glow(new Color(0.8f, 0.35f, 1f), 6f));
                    eye.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        static void Crown(Ctx c)
        {
            var m = new Mb();
            m.Tube(new[] { (0f, 0.125f), (1f, 0.13f) }, 0.04f, 0.95f, 1.05f, 20, 1f, startY: 0.2f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2;
                m.Cone(new Vector3(Mathf.Sin(a) * 0.125f * 0.95f, 0.24f, Mathf.Cos(a) * 0.13f * 1.05f), 0.018f, 0.075f, 6);
            }
            var go = HeadPiece(c, m, "C_Gold", "crown");
            if (!go) return;
            go.GetComponent<Renderer>().sharedMaterial = Art.Glow(new Color(1f, 0.6f, 0.2f), 1.6f);
        }

        // ------------------------------------------------------------ placement

        /// <summary>Piece built along +y; placed on bone `from` pointing at `to`, offset along the bone.</summary>
        static void Attach(Ctx c, string from, string to, Mb m, string mat, float offset)
        {
            var a = c.B(from); var b = c.B(to);
            if (!a || !b) return;
            var axis = (b.position - a.position).normalized;
            var f = Vector3.ProjectOnPlane(c.fwd, axis);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(Vector3.up, axis);
            var go = Make(m, mat, a, from);
            go.transform.position = a.position + axis * offset;   // offset is already a measured bone length
            go.transform.rotation = Quaternion.LookRotation(f.normalized, axis);
            Unscale(go.transform, a);
        }

        /// <summary>Piece built hanging down (-y) from a bone, in the character's upright frame.</summary>
        static void AttachDown(Ctx c, string bone, Mb m, string mat, float lift)
        {
            var a = c.B(bone);
            if (!a) return;
            var go = Make(m, mat, a, bone + " skirt");
            go.transform.position = a.position + Vector3.up * lift * c.scale;
            go.transform.rotation = Quaternion.LookRotation(c.fwd, Vector3.up);
            Unscale(go.transform, a);
        }

        static Ctx current;

        static void Unscale(Transform t, Transform bone)
        {
            var s = bone.lossyScale;
            float k = current != null ? current.scale : 1f;
            t.localScale = new Vector3(k / Mathf.Max(1e-5f, s.x), k / Mathf.Max(1e-5f, s.y), k / Mathf.Max(1e-5f, s.z));
        }

        static GameObject Make(Mb m, string mat, Transform parent, string name)
        {
            var go = new GameObject("armor " + name);
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = m.Build();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Art.Mat(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        // ------------------------------------------------------------ mesh builder

        class Mb
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            public bool doubleSided;

            public int V(Vector3 p, Vector2 u) { v.Add(p); uv.Add(u); return v.Count - 1; }
            public void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }

            /// <summary>
            /// Elliptical tube along +y (or hanging down), profile = (t along length 0..1, radius).
            /// sx/sz squash the ellipse; arc &lt; 1 leaves the back open (0.5 = front half only); gapFront opens the front.
            /// </summary>
            public void Tube((float t, float r)[] profile, float length, float sx, float sz, int segs, float arc,
                             bool down = false, float startY = 0f, float gapFront = 0f)
            {
                int rows = profile.Length;
                int start = v.Count;
                for (int i = 0; i < rows; i++)
                {
                    float y = startY + (down ? -1 : 1) * profile[i].t * length;
                    float r = profile[i].r;
                    for (int s = 0; s <= segs; s++)
                    {
                        float f = s / (float)segs;
                        // angle 0 = front (+z); arc covers around the front
                        float a = (f - 0.5f) * arc * Mathf.PI * 2f;
                        if (gapFront > 0) a = Mathf.PI + (f - 0.5f) * (1f - gapFront) * Mathf.PI * 2f; // centred on the back
                        V(new Vector3(Mathf.Sin(a) * r * sx, y, Mathf.Cos(a) * r * sz), new Vector2(f * 3f, profile[i].t * length * 4f));
                    }
                }
                for (int i = 0; i < rows - 1; i++)
                    for (int s = 0; s < segs; s++)
                    {
                        int a = start + i * (segs + 1) + s, b = a + segs + 1;
                        if (down) { Tri(a, a + 1, b + 1); Tri(a, b + 1, b); }
                        else { Tri(a, b, b + 1); Tri(a, b + 1, a + 1); }
                    }
                doubleSided |= arc < 1f || gapFront > 0;
            }

            /// <summary>Upper part of an ellipsoid (a cap) from the equator (or below, cut) to the top.</summary>
            public void Dome(float rx, float ry, float rz, int segs, int rings, float arc, float y0 = 0f, float openFront = 0f)
            {
                int start = v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float phi = i / (float)rings * Mathf.PI * 0.5f;
                    for (int s = 0; s <= segs; s++)
                    {
                        float f = s / (float)segs;
                        float a = (f - 0.5f) * arc * Mathf.PI * 2f;
                        if (openFront > 0) a = Mathf.PI + (f - 0.5f) * (1f - openFront) * Mathf.PI * 2f;
                        float cr = Mathf.Cos(phi);
                        V(new Vector3(Mathf.Sin(a) * rx * cr, y0 + Mathf.Sin(phi) * ry, Mathf.Cos(a) * rz * cr), new Vector2(f * 3f, phi * 2f));
                    }
                }
                for (int i = 0; i < rings; i++)
                    for (int s = 0; s < segs; s++)
                    {
                        int a = start + i * (segs + 1) + s, b = a + segs + 1;
                        Tri(a, b, b + 1); Tri(a, b + 1, a + 1);
                    }
                doubleSided |= arc < 1f || openFront > 0;
            }

            public void Cone(Vector3 basePos, float r, float h, int segs, Vector3? dir = null)
            {
                var up = (dir ?? Vector3.up).normalized;
                var q = Quaternion.FromToRotation(Vector3.up, up);
                int tip = V(basePos + up * h, new Vector2(0.5f, 1));
                int start = v.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    V(basePos + q * new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), new Vector2(s / (float)segs, 0));
                }
                for (int s = 0; s < segs; s++) Tri(start + s, tip, start + s + 1);
            }

            public void Box(Vector3 min, Vector3 max)
            {
                var p = new Vector3[8];
                for (int i = 0; i < 8; i++) p[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                void Q(int a, int b, int c, int d)
                {
                    int i0 = V(p[a], new Vector2(0, 0)), i1 = V(p[b], new Vector2(0, 1)), i2 = V(p[c], new Vector2(1, 1)), i3 = V(p[d], new Vector2(1, 0));
                    Tri(i0, i1, i2); Tri(i0, i2, i3);
                }
                Q(0, 2, 3, 1); Q(5, 7, 6, 4); Q(4, 6, 2, 0); Q(1, 3, 7, 5); Q(2, 6, 7, 3); Q(0, 1, 5, 4);
            }

            public Mesh Build()
            {
                var verts = new List<Vector3>(v); var uvs = new List<Vector2>(uv); var tris = new List<int>(t);
                if (true) // armour pieces are thin shells: draw both sides so winding never hides one
                {
                    int n = v.Count;
                    verts.AddRange(v); uvs.AddRange(uv);
                    for (int i = 0; i < t.Count; i += 3) { tris.Add(t[i] + n); tris.Add(t[i + 2] + n); tris.Add(t[i + 1] + n); }
                }
                var m = new Mesh();
                if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
