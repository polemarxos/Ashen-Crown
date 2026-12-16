using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace AshenCrown
{
    /// <summary>
    /// The UAL mannequin with a class/enemy material, playables-driven animation (a looping base clip and
    /// one-shot actions with crossfades) and weapons that follow the hands every frame.
    /// </summary>
    public class CharacterRig : MonoBehaviour
    {
        public Animator animator;
        public Transform model, handR, handL, lowerArmL, head;
        Transform indexR, pinkyR, middleR, indexL, pinkyL, middleL;
        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        // two mixers: looping base (locomotion/idle) and one-shot actions on a layer above it
        class Mix
        {
            public AnimationMixerPlayable mixer;
            public readonly Dictionary<string, int> inputs = new Dictionary<string, int>();
            public readonly List<float> weights = new List<float>();
            public readonly List<AnimationClipPlayable> players = new List<AnimationClipPlayable>();
        }
        Mix baseMix, actMix;
        string baseClip, oneShot;
        float oneShotEnd, fade = 0.12f, actWeight;
        bool oneShotFull, held, upperMaskOn;
        AvatarMask upperMask, fullMask;
        Transform rootBone; Vector3 rootBind;
        public bool moving;          // set every frame by Hero / Enemy: attacks then play on the upper body only
        public bool dead;            // no foot IK or turn steps on corpses
        public bool footIK = true;
        float lastYaw, yawRate, calmT; int turning;   // turn-in-place
        Transform thighL, calfL, footL, thighR, calfR, footR, pelvis;
        float ankle;
        Transform weaponR, weaponL;
        string weaponRName, weaponLName;
        Renderer[] renderers;
        float flashT;
        MaterialPropertyBlock mpb;
        public float height = 1.8f;
        Look look;
        public bool RealBody => look != null;
        float weaponLen = 0.8f;

        public static CharacterRig Create(Transform parent, string mat, float scale, string weaponR, string weaponL)
        {
            var go = new GameObject("Rig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<CharacterRig>();
            rig.Build(mat, scale, weaponR, weaponL);
            return rig;
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f) return f; }
            return null;
        }

        void Build(string mat, float scale, string wR, string wL)
        {
            look = Look.For(mat);
            GameObject m;
            if (look != null)
            {
                int seed = Random.Range(0, 1 << 20);
                m = Bodies.Body(look, seed);
                var rng = new System.Random(seed);
                int shade = look.shade >= 0 ? look.shade : rng.Next(3);
                if (look.outfit != null)
                {
                    Bodies.Attach(m.transform, (look.female ? "Female_" : "Male_") + look.outfit, "CH_" + look.outfit + (shade == 0 ? "" : "_" + (shade + 1)), look.hide, 0.006f);
                    Bodies.MaskBody(m.transform, (look.female ? "F" : "M") + look.outfit + string.Join(",", look.hide ?? new string[0]));
                }
                if (look.hair != null) Bodies.Attach(m.transform, look.hair, rng.NextDouble() < 0.5 ? "CH_Hair_1" : "CH_Hair_2", null, 0f);
                if (look.beard) Bodies.Attach(m.transform, "Hair_Beard", "CH_Hair_1", null, 0f);
            }
            else m = Art.Character();
            model = m.transform;
            model.SetParent(transform, false);
            model.localRotation = Quaternion.Euler(0, 180, 0); // UAL faces -Z
            animator = m.GetComponent<Animator>() ?? m.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            renderers = m.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                if (!r || look != null) continue;   // real bodies keep their own skin, eye and outfit materials
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                var kitMat = Armor.BodyMat(Armor.For(mat)) ?? mat;
                for (int i = 0; i < src.Length; i++)
                    dst[i] = src[i] != null && src[i].name.Contains("Joint") ? Art.Mat("C_Joints") : Art.Mat(kitMat);
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer sk) { sk.updateWhenOffscreen = true; }
            }

            handR = Find(model, "hand_r"); handL = Find(model, "hand_l"); head = Find(model, "Head") ?? Find(model, "neck_01");
            lowerArmL = Find(model, "lowerarm_l");
            indexR = Find(model, "index_01_r"); pinkyR = Find(model, "pinky_01_r"); middleR = Find(model, "middle_01_r");
            indexL = Find(model, "index_01_l"); pinkyL = Find(model, "pinky_01_l"); middleL = Find(model, "middle_01_l");

            // normalise height using the skeleton (skinned bounds are unreliable)
            var headBone = Find(model, "neck_01") ?? head;
            float raw = headBone ? (headBone.position.y - transform.position.y) + 0.24f : 1.8f;
            float s = raw > 0.01f ? 1.8f / raw : 1f;
            model.localScale *= s * scale;
            height = 1.8f * scale;
            Armor.Dress(transform, model, Armor.For(mat), scale, look != null);
            renderers = model.GetComponentsInChildren<Renderer>();

            graph = PlayableGraph.Create("rig");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            baseMix = new Mix { mixer = AnimationMixerPlayable.Create(graph, 0) };
            actMix = new Mix { mixer = AnimationMixerPlayable.Create(graph, 0) };
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(baseMix.mixer, 0, layers, 0);
            graph.Connect(actMix.mixer, 0, layers, 1);
            layers.SetInputWeight(0, 1f);
            layers.SetInputWeight(1, 0f);
            BuildMasks();
            layers.SetLayerMaskFromAvatarMask(1, fullMask);
            var output = AnimationPlayableOutput.Create(graph, "anim", animator);
            output.SetSourcePlayable(layers);
            graph.Play();
            rootBone = Find(model, "root");
            if (rootBone) rootBind = rootBone.localPosition;
            thighL = Find(model, "thigh_l"); calfL = Find(model, "calf_l"); footL = Find(model, "foot_l");
            thighR = Find(model, "thigh_r"); calfR = Find(model, "calf_r"); footR = Find(model, "foot_r");
            pelvis = Find(model, "pelvis");
            ankle = 0.1f * scale;
            lastYaw = transform.eulerAngles.y;
            Loop("Idle_Loop");

            weaponRName = wR; weaponLName = wL;
            float ws = scale;
            if (wR != null && handR)
            {
                weaponLen = (wR.Contains("dagger") ? 0.4f : wR.Contains("axe") ? 0.8f : 0.78f) * ws;
                weaponR = Art.Weapon(wR, weaponLen, transform, wR.Contains("dagger") ? Art.Grip.Blade : Art.Grip.Haft);
            }
            if (wL != null && handL)
            {
                if (wL.Contains("Lantern")) weaponL = Art.Prop(wL, 0.42f * ws, transform, Vector3.zero).transform;
                else if (wL == "bow") weaponL = Bow(ws);
                else weaponL = Art.Weapon(wL, (wL.Contains("shield") ? 1.0f : 0.4f) * ws, transform, wL.Contains("shield") ? Art.Grip.Shield : wL.Contains("dagger") ? Art.Grip.Blade : Art.Grip.Haft);
            }
            mpb = new MaterialPropertyBlock();
        }

        // ------------------------------------------------------------ directional flinch (procedural, on top of any clip)

        Transform spine; Vector3 flinchAxis; float flinchT, flinchAmt;

        /// <summary>Bend the upper body away from a blow coming from `from` (world).</summary>
        public void Flinch(Vector3 from, float strength)
        {
            if (!spine) spine = Find(model, "spine_02");
            var dir = transform.position - from; dir.y = 0;
            if (dir.sqrMagnitude < 1e-4f) dir = -transform.forward;
            flinchAxis = Vector3.Cross(Vector3.up, dir.normalized);
            flinchAmt = Mathf.Clamp(strength, 6f, 28f);
            flinchT = 0.28f;
        }

        // ------------------------------------------------------------ lean: into turns, forward when speeding up, back when braking

        public Vector3 accel;            // set by the mover (world, m/s²)
        public Vector3? lookTarget;      // head (and eyes) turn toward this
        public Vector3? aimTarget;       // casting: the upper body turns toward this
        public float fatigue, hurt;      // 0..1: out of breath, badly hurt
        float breathPhase, lookW;
        Transform neck, chest, upperArmR;

        /// <summary>Head and eyes toward the look target; upper body toward the aim target while casting.</summary>
        void LookAndAim()
        {
            if (dead || !head) return;
            if (!neck) { neck = Find(model, "neck_01"); chest = Find(model, "spine_03") ?? spine; }
            var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            // aim: twist the chest toward the target (up to 50°)
            if (aimTarget.HasValue && chest)
            {
                var to = Vector3.ProjectOnPlane(aimTarget.Value - chest.position, Vector3.up);
                if (to.sqrMagnitude > 0.1f)
                {
                    float ang = Mathf.Clamp(Vector3.SignedAngle(f, to.normalized, Vector3.up), -50f, 50f);
                    chest.rotation = Quaternion.AngleAxis(ang * 0.7f, Vector3.up) * chest.rotation;
                }
            }
            // look: the head turns toward the target if it's in front (±75°), smoothly
            bool want = false; float yawA = 0, pitchA = 0;
            if (lookTarget.HasValue)
            {
                var to = lookTarget.Value - head.position;
                var flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude > 0.25f)
                {
                    yawA = Vector3.SignedAngle(Vector3.ProjectOnPlane(head.forward.sqrMagnitude > 0 ? transform.forward : f, Vector3.up), flat.normalized, Vector3.up);
                    if (Mathf.Abs(yawA) < 75f) { want = true; pitchA = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg; }
                }
            }
            lookW = Mathf.MoveTowards(lookW, want ? 1f : 0f, Time.deltaTime * 3f);
            if (lookW > 0.01f)
            {
                yawA = Mathf.Clamp(yawA, -60f, 60f) * lookW; pitchA = Mathf.Clamp(pitchA, -25f, 25f) * lookW;
                var r = Vector3.Cross(Vector3.up, f);
                var q = Quaternion.AngleAxis(yawA, Vector3.up) * Quaternion.AngleAxis(pitchA, r);
                if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.4f) * neck.rotation;
                head.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.6f) * head.rotation;
            }
        }

        /// <summary>Breathing (deeper and faster when tired), a hunch when badly hurt.</summary>
        void Breathe()
        {
            if (!spine) spine = Find(model, "spine_02");
            if (dead || !chest) return;
            float rate = Mathf.Lerp(1.6f, 4.2f, fatigue);
            breathPhase += Time.deltaTime * rate;
            float amp = Mathf.Lerp(1.2f, 4.5f, fatigue);
            var r = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized);
            chest.rotation = Quaternion.AngleAxis(-Mathf.Sin(breathPhase) * amp * 0.5f, r) * chest.rotation;
            if (hurt > 0.6f)
            {
                float k = (hurt - 0.6f) / 0.4f;
                if (spine) spine.rotation = Quaternion.AngleAxis(9f * k, r) * spine.rotation;   // hunched over
                if (head) head.rotation = Quaternion.AngleAxis(6f * k, r) * head.rotation;
                // limp: the pelvis drops on one side with each step
                if (moving && pelvis) pelvis.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * 7f) * 5f * k, Vector3.ProjectOnPlane(transform.forward, Vector3.up)) * pelvis.rotation;
            }
        }
        float leanFwd, leanSide;
        Transform spine01;

        void Lean()
        {
            if (dead || !pelvis) return;
            if (!spine01) spine01 = Find(model, "spine_01") ?? spine;
            var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var r = Vector3.Cross(Vector3.up, f);
            float wantF = Mathf.Clamp(Vector3.Dot(accel, f) * 0.45f, -9f, 7f);
            float speed = moving ? 1f : 0.3f;
            float wantS = Mathf.Clamp(-yawRate * 0.035f * speed, -10f, 10f);
            leanFwd = Mathf.Lerp(leanFwd, wantF, Time.deltaTime * 8f);
            leanSide = Mathf.Lerp(leanSide, wantS, Time.deltaTime * 6f);
            if (Mathf.Abs(leanFwd) < 0.05f && Mathf.Abs(leanSide) < 0.05f) return;
            // the whole body tilts from the hips; the upper body adds a little more
            var q = Quaternion.AngleAxis(leanFwd, r) * Quaternion.AngleAxis(leanSide, f);
            pelvis.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.6f) * pelvis.rotation;
            if (spine01) spine01.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.4f) * spine01.rotation;
        }

        public bool HasWeapon => weaponR != null;
        public bool ShortWeapon => weaponLen < 0.55f;
        public Vector3 HandPos => handR ? handR.position : transform.position + Vector3.up * height * 0.55f;

        /// <summary>Tip of the right-hand weapon (or the hand).</summary>
        public Vector3 WeaponTip => weaponR ? weaponR.position + weaponR.up * weaponLen * 0.9f : handR ? handR.position : transform.position + Vector3.up * height * 0.6f;

        /// <summary>A short red-orange glow on the body just before a big blow lands.</summary>
        public void Warn(float time) { warnT = warnDur = Mathf.Max(0.05f, time); }
        float warnT, warnDur;
        void Warning()
        {
            if (warnT <= 0) return;
            warnT -= Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(1f - warnT / warnDur) * Mathf.PI) * 0.45f;
            if (warnT <= 0) Tint(null, 0); else Tint(new Color(1f, 0.25f, 0.08f), k);
        }

        /// <summary>Knocked off the feet by a big hit, then back up.</summary>
        public void Knockdown(float down)
        {
            if (dead) return;
            Play(Art.HasClip("LiftAir_Fall_Impact") ? "LiftAir_Fall_Impact" : "Hit_Knockback", 1f, 0.05f, true);
            knockUpAt = Time.time + Mathf.Max(0.4f, down);
        }
        float knockUpAt = -1;
        void GetUp()
        {
            if (knockUpAt < 0 || Time.time < knockUpAt || dead) return;
            knockUpAt = -1;
            Play(Art.HasClip("LayToIdle") ? "LayToIdle" : "KipUp", 1.4f, 0.1f, true);
        }

        void Flinching()
        {
            if (flinchT <= 0 || !spine) return;
            flinchT -= Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(1f - flinchT / 0.28f) * Mathf.PI);   // snap in, ease back
            spine.rotation = Quaternion.AngleAxis(flinchAmt * k, flinchAxis) * spine.rotation;
        }

        // ------------------------------------------------------------ weapon trail

        TrailRenderer trail;
        public Color trailColor = new Color(1f, 0.95f, 0.85f, 0.5f);

        void Trail()
        {
            if (!weaponR || weaponRName == null) return;
            if (!trail)
            {
                var tip = new GameObject("tip").transform;
                tip.SetParent(weaponR, false);
                tip.localPosition = Vector3.up * weaponLen * 0.9f;
                trail = tip.gameObject.AddComponent<TrailRenderer>();
                trail.time = 0.13f; trail.minVertexDistance = 0.04f;
                trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.16f * weaponLen), new Keyframe(1, 0));
                trail.material = Art.Additive(Color.white);
                trail.material.mainTexture = Fx.Soft;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
            }
            bool swinging = oneShot != null && !held && actWeight > 0.4f &&
                            (oneShot.StartsWith("Sword_") || oneShot.StartsWith("Melee_") || oneShot.StartsWith("Zombie_Scratch") || oneShot == "Punch_Jab" || oneShot.StartsWith("Shield_Dash"))
                            && !oneShot.Contains("Idle") && !oneShot.Contains("Block");
            trail.emitting = swinging;
            if (swinging)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(trailColor, 0), new GradientColorKey(trailColor, 1) }, new[] { new GradientAlphaKey(trailColor.a, 0), new GradientAlphaKey(0, 1) });
                trail.colorGradient = g;
            }
        }

        // ------------------------------------------------------------ ragdoll

        bool ragdolled;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();

        /// <summary>Switch from animation to physics: bones become linked bodies and fall, pushed by `impulse`.</summary>
        /// <summary>Middle of the body (follows the ragdoll).</summary>
        public Vector3 Center
        {
            get { var p = Find(model, "pelvis"); return p ? p.position : transform.position + Vector3.up * height * 0.5f; }
        }

        static readonly Dictionary<string, Material> variantMats = new Dictionary<string, Material>();

        /// <summary>
        /// Make one enemy differ from the next of its kind: a little taller or shorter, armour and cloth in a
        /// slightly different shade, and some optional pieces (plume, cape, one pauldron, belt) left off.
        /// Seeded by the enemy id, so every peer sees the same soldier.
        /// </summary>
        public void Vary(int seed)
        {
            var rng = new System.Random(seed);
            float s = 0.93f + (float)rng.NextDouble() * 0.14f;
            transform.localScale *= s;
            int shade = rng.Next(4);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                string n = r.name;
                if (n.StartsWith("armor "))
                {
                    bool optional = n.Contains("plume") || n.Contains("cape") || n.Contains("belt") || n.Contains("mantle") || (n.Contains("pauldron") && n.Contains("_r"));
                    if (optional && rng.NextDouble() < 0.35) { r.enabled = false; continue; }
                }
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (!m || !m.HasProperty("_Color") || m.shader.name.Contains("Particle") || m.shader.name.Contains("Additive")) continue;
                    if (m.name.StartsWith("CH_")) continue;   // real skin, eyes, hair and outfits keep their colours
                    string key = m.name + "#" + shade;
                    if (!variantMats.TryGetValue(key, out var vm) || !vm)
                    {
                        vm = new Material(m) { name = key };
                        var tint = shade switch { 0 => new Color(0.82f, 0.8f, 0.78f), 1 => new Color(1.12f, 1.06f, 0.98f), 2 => new Color(0.92f, 0.95f, 1.05f), _ => new Color(1.04f, 0.94f, 0.88f) };
                        vm.color = m.color * tint;
                        variantMats[key] = vm;
                    }
                    ms[i] = vm; changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
            renderers = model.GetComponentsInChildren<Renderer>();
        }

        public void Ragdoll(Vector3 impulse)
        {
            if (ragdolled) return;
            ragdolled = true; dead = true;
            foreach (var cl in model.GetComponentsInChildren<Armor.RobeCloth>()) cl.enabled = false;
            foreach (var cl in model.GetComponentsInChildren<Armor.Hang>()) cl.enabled = false;
            if (graph.IsValid()) graph.Stop();
            animator.enabled = false;
            if (trail) trail.emitting = false;
            float sc = model.lossyScale.y;   // the bones carry the model's scale
            Rigidbody Body(string bone, float mass, float radius, float lenFactor, Rigidbody parent, Vector3 swing)
            {
                var t = Find(model, bone);
                if (!t) return null;
                // collider along the bone toward its first child
                Vector3 toChild = Vector3.up * 0.2f;
                if (t.childCount > 0) toChild = t.InverseTransformPoint(t.GetChild(0).position);
                var col = t.gameObject.AddComponent<CapsuleCollider>();
                float len = toChild.magnitude * lenFactor;
                var ax = toChild.normalized;
                col.direction = Mathf.Abs(ax.x) > Mathf.Abs(ax.y) && Mathf.Abs(ax.x) > Mathf.Abs(ax.z) ? 0 : Mathf.Abs(ax.y) > Mathf.Abs(ax.z) ? 1 : 2;
                col.center = toChild * 0.5f;
                col.radius = radius / Mathf.Max(0.001f, sc);
                col.height = Mathf.Max(len, col.radius * 2.2f);
                t.gameObject.layer = Layers.Ragdoll;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass;
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = 0.15f; rb.angularDamping = 0.6f;
#else
                rb.drag = 0.15f; rb.angularDrag = 0.6f;
#endif
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                if (parent)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parent;
                    j.enableProjection = true;
                    j.lowTwistLimit = new SoftJointLimit { limit = -swing.x };
                    j.highTwistLimit = new SoftJointLimit { limit = swing.x };
                    j.swing1Limit = new SoftJointLimit { limit = swing.y };
                    j.swing2Limit = new SoftJointLimit { limit = swing.z };
                }
                bodies.Add(rb);
                return rb;
            }
            float m = Mathf.Max(1f, sc * sc);
            var pel = Body("pelvis", 12 * m, 0.14f * sc, 0.8f, null, Vector3.zero);
            var sp = Body("spine_02", 10 * m, 0.15f * sc, 1.2f, pel, new Vector3(15, 25, 20));
            var hd = Body("Head", 4 * m, 0.11f * sc, 1f, sp, new Vector3(30, 30, 30)) ?? Body("neck_01", 4 * m, 0.11f * sc, 1f, sp, new Vector3(30, 30, 30));
            foreach (var side in new[] { "l", "r" })
            {
                var ua = Body("upperarm_" + side, 3 * m, 0.06f * sc, 1f, sp, new Vector3(40, 80, 40));
                Body("lowerarm_" + side, 2 * m, 0.05f * sc, 1f, ua, new Vector3(5, 80, 5));
                var th = Body("thigh_" + side, 6 * m, 0.08f * sc, 1f, pel, new Vector3(20, 60, 25));
                Body("calf_" + side, 4 * m, 0.06f * sc, 1f, th, new Vector3(5, 80, 5));
            }
            foreach (var rb in bodies) rb.AddForce(impulse * (rb == pel || rb == sp ? 1f : 0.6f), ForceMode.VelocityChange);
            // the hands let go: weapons and shields fall on their own and lie on the floor
            DropWeapon(weaponR, impulse);
            DropWeapon(weaponL, impulse);
        }

        void DropWeapon(Transform w, Vector3 impulse)
        {
            if (!w) return;
            var rends = w.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            // collider from the mesh bounds, in the weapon's own space
            var b = new Bounds(w.InverseTransformPoint(rends[0].bounds.center), Vector3.zero);
            foreach (var r in rends)
            {
                var rb0 = r.bounds;
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(w.InverseTransformPoint(rb0.center + Vector3.Scale(rb0.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2f - 1))));
            }
            if (b.size.sqrMagnitude < 1e-6f) return;
            foreach (var t in w.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Ragdoll;
            var box = w.gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * 0.02f / Mathf.Max(0.001f, w.lossyScale.x));
            var rb = w.gameObject.AddComponent<Rigidbody>();
            rb.mass = 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.AddForce(impulse * 0.7f + Random.insideUnitSphere, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
            bodies.Add(rb);
        }

        /// <summary>After the body settles: freeze it so it can sink away.</summary>
        public void FreezeRagdoll()
        {
            foreach (var rb in bodies) if (rb) { rb.isKinematic = true; var c = rb.GetComponent<Collider>(); if (c) c.enabled = false; }
        }

        // ------------------------------------------------------------ turn in place

        void TrackTurn()
        {
            float y = transform.eulerAngles.y;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float rate = Mathf.DeltaAngle(lastYaw, y) / dt;
            lastYaw = y;
            yawRate = Mathf.Lerp(yawRate, rate, 0.3f);
            if (moving) { turning = 0; return; }
            if (Mathf.Abs(yawRate) > 70f) { turning = yawRate > 0 ? 1 : -1; calmT = 0.18f; }
            else if (turning != 0) { calmT -= dt; if (calmT <= 0) turning = 0; }
        }

        // ------------------------------------------------------------ foot IK

        /// <summary>
        /// Puts each foot on the ground under it (props, slopes, raised floors) with a two-bone leg solve,
        /// lowers the hips when one foot needs to reach down, and tilts the feet to the surface.
        /// </summary>
        void FeetOnGround()
        {
            if (!thighL || !calfL || !footL || !thighR || !calfR || !footR || !pelvis) return;
            float rootY = transform.position.y;
            float dl = Ground(footL, rootY, out var nl), dr = Ground(footR, rootY, out var nr);
            // only feet near the floor in the animation are planted (not mid-stride or mid-jump)
            float hipDrop = Mathf.Min(0f, Mathf.Min(dl, dr));
            if (hipDrop < -0.002f) pelvis.position += Vector3.up * Mathf.Max(hipDrop, -0.3f);
            Leg(thighL, calfL, footL, dl - hipDrop, nl);
            Leg(thighR, calfR, footR, dr - hipDrop, nr);
        }

        /// <summary>How far the ground under a foot is above (+) or below (-) the character's floor.</summary>
        float Ground(Transform foot, float rootY, out Vector3 normal)
        {
            normal = Vector3.up;
            var fp = foot.position;
            float lift = fp.y - rootY - ankle;          // how high the clip raises this foot
            if (lift > 0.12f) return 0f;                // a step in the air: leave it
            if (!Physics.Raycast(new Vector3(fp.x, rootY + 0.6f, fp.z), Vector3.down, out var hit, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return 0f;
            normal = hit.normal;
            return Mathf.Clamp(hit.point.y - rootY, -0.35f, 0.35f);
        }

        void Leg(Transform a, Transform b, Transform c, float raise, Vector3 normal)
        {
            if (Mathf.Abs(raise) < 0.005f && normal.y > 0.995f) return;
            var footRot = c.rotation;
            var t = c.position + Vector3.up * raise;
            float lab = (b.position - a.position).magnitude, lcb = (c.position - b.position).magnitude;
            float lat = Mathf.Clamp((t - a.position).magnitude, 0.01f, lab + lcb - 0.001f);
            var ac = (c.position - a.position).normalized; var ab = (b.position - a.position).normalized;
            var ba = (a.position - b.position).normalized; var bc = (c.position - b.position).normalized;
            float acab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, ab), -1, 1));
            float babc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ba, bc), -1, 1));
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2 * lab * lat), -1, 1));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2 * lab * lcb), -1, 1));
            var axis0 = Vector3.Cross(ac, ab);
            if (axis0.sqrMagnitude < 1e-6f) axis0 = Vector3.Cross(ac, transform.forward);
            axis0.Normalize();
            var at = (t - a.position).normalized;
            var axis1 = Vector3.Cross(ac, at);
            float acat0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, at), -1, 1));
            a.rotation = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, axis0) * a.rotation;
            b.rotation = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, axis0) * b.rotation;
            if (axis1.sqrMagnitude > 1e-8f) a.rotation = Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, axis1.normalized) * a.rotation;
            // the foot keeps its animated pose, tilted to the surface
            c.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.8f)) * footRot;
        }

        /// <summary>A longbow built from short segments: grip at the origin, limbs along +Y, belly toward -Z.</summary>
        Transform Bow(float s)
        {
            var root = new GameObject("bow").transform;
            root.SetParent(transform, false);
            var wood = Art.Mat("T_dark_wooden_planks");
            float R = 0.62f * s;
            Vector3 P(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector3(0, R * Mathf.Sin(a), R * Mathf.Cos(a) - R); }
            const int n = 10; const float span = 64f;
            for (int i = 0; i < n; i++)
            {
                float a0 = -span + 2 * span * i / n, a1 = -span + 2 * span * (i + 1) / n;
                var p0 = P(a0); var p1 = P(a1);
                float thick = Mathf.Lerp(0.035f, 0.018f, Mathf.Abs((a0 + a1) * 0.5f) / span) * s;
                var seg = CastleView.Prim(PrimitiveType.Cylinder, root, (p0 + p1) / 2, new Vector3(thick, (p1 - p0).magnitude / 2, thick), wood);
                seg.localRotation = Quaternion.FromToRotation(Vector3.up, p1 - p0);
            }
            var t0 = P(-span); var t1 = P(span);
            var str = CastleView.Prim(PrimitiveType.Cylinder, root, (t0 + t1) / 2, new Vector3(0.004f * s, (t1 - t0).magnitude / 2, 0.004f * s), Art.Color(new Color(0.8f, 0.78f, 0.7f), 0.1f));
            str.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        void BuildMasks()
        {
            upperMask = new AvatarMask(); fullMask = new AvatarMask();
            upperMask.AddTransformPath(model, true);
            fullMask.AddTransformPath(model, true);
            for (int k = 0; k < upperMask.transformCount; k++)
            {
                string path = upperMask.GetTransformPath(k);
                upperMask.SetTransformActive(k, path.Contains("spine_02"));
                fullMask.SetTransformActive(k, true);
            }
        }

        int Input(Mix mx, string clip)
        {
            if (mx.inputs.TryGetValue(clip, out int i)) return i;
            var c = Art.Clip(clip);
            if (c == null) { if (clip != "Idle_Loop") return Input(mx, "Idle_Loop"); return -1; }
            var p = AnimationClipPlayable.Create(graph, c);
            p.SetApplyFootIK(false);
            i = mx.mixer.GetInputCount();
            mx.mixer.SetInputCount(i + 1);
            graph.Connect(p, 0, mx.mixer, i);
            mx.mixer.SetInputWeight(i, 0);
            mx.inputs[clip] = i;
            mx.weights.Add(0);
            mx.players.Add(p);
            return i;
        }

        /// <summary>Set the looping base animation (idle, run...).</summary>
        public void Loop(string clip, float speed = 1f)
        {
            // turning on the spot: small side steps instead of sliding around
            if (!moving && turning != 0 && (clip.Contains("Idle") || clip == "Sword_Idle") && !dead)
            {
                clip = turning > 0 ? "Walk_R_Loop" : "Walk_L_Loop";
                speed = Mathf.Clamp(Mathf.Abs(yawRate) / 160f, 0.6f, 1.4f);
            }
            int i = Input(baseMix, clip);
            if (i < 0) return;
            baseMix.players[i].SetSpeed(speed);
            if (baseClip == clip) return;
            if (!clip.Contains("Loop") && clip != "Sword_Idle") baseMix.players[i].SetTime(0);
            baseClip = clip;
        }

        /// <summary>
        /// Play an action once, then fade back. While the character moves, actions play on the upper body only
        /// (legs keep running) unless fullBody (rolls, hits, deaths, dashes).
        /// </summary>
        public void Play(string clip, float speed = 1f, float fadeTime = 0.08f, bool fullBody = false)
        {
            int i = Input(actMix, clip);
            if (i < 0) return;
            var p = actMix.players[i];
            p.SetTime(0); p.SetTime(0);
            p.SetSpeed(speed);
            // snap: a new action replaces the old one at once
            for (int k = 0; k < actMix.weights.Count; k++) actMix.weights[k] = k == i ? Mathf.Max(actMix.weights[k], 0.6f) : 0f;
            oneShot = clip;
            oneShotFull = fullBody;
            held = false;
            fade = fadeTime;
            var c = p.GetAnimationClip();
            oneShotEnd = Time.time + (c.length / Mathf.Max(0.05f, speed)) * 0.92f;
            lastSpeed = speed;
        }
        float lastSpeed = 1f;

        /// <summary>Hold an action pose (down / dead) until Clear.</summary>
        public void Hold(string clip)
        {
            Play(clip, 1f, 0.15f, true);
            held = true;
            oneShotEnd = float.MaxValue;
        }

        public void Clear() { oneShot = null; held = false; }

        public bool Busy => oneShot != null;

        public void Flash() { flashT = 0.12f; }

        void Update()
        {
            if (oneShot != null && !held && Time.time > oneShotEnd)
            {
                // chain the recovery clip of heavy swings when standing still
                string rec = oneShot + "_Rec";
                if (!moving && Art.HasClip(rec) && !oneShot.EndsWith("_Rec")) Play(rec, lastSpeed * 1.2f, 0.06f);
                else oneShot = null;
            }
            if (oneShot != null && held)
            {
                int hi = actMix.inputs[oneShot];
                var c = actMix.players[hi].GetAnimationClip();
                if (actMix.players[hi].GetTime() >= c.length * 0.98f) actMix.players[hi].SetSpeed(0);
            }
            float rate = Time.deltaTime / Mathf.Max(0.01f, fade);
            Blend(baseMix, baseClip, rate);
            Blend(actMix, oneShot, rate * 1.5f);
            actWeight = Mathf.MoveTowards(actWeight, oneShot != null ? 1f : 0f, rate);
            layers.SetInputWeight(1, actWeight);
            bool wantUpper = moving && !oneShotFull && !held;
            if (wantUpper != upperMaskOn) { upperMaskOn = wantUpper; layers.SetLayerMaskFromAvatarMask(1, wantUpper ? upperMask : fullMask); }

            if (flashT > 0)
            {
                flashT -= Time.deltaTime;
                Tint(flashT > 0 ? new Color(1f, 0.45f, 0.38f) : (Color?)null, 0.3f);
            }
        }

        void Blend(Mix mx, string active, float rate)
        {
            float total = 0;
            foreach (var kv in mx.inputs)
            {
                float target = kv.Key == active ? 1 : 0;
                mx.weights[kv.Value] = Mathf.MoveTowards(mx.weights[kv.Value], target, rate);
                total += mx.weights[kv.Value];
            }
            foreach (var kv in mx.inputs) mx.mixer.SetInputWeight(kv.Value, total > 0 ? mx.weights[kv.Value] / total : 0);
        }

        void LateUpdate()
        {
            // keep dashes and lunges in place: the game moves the character, not the clip
            if (rootBone) { var lp = rootBone.localPosition; rootBone.localPosition = new Vector3(rootBind.x, lp.y, rootBind.z); }
            if (ragdolled) return;
            TrackTurn();
            if (footIK && !dead && Time.deltaTime > 0) FeetOnGround();
            Flinching();
            Lean();
            LookAndAim();
            Breathe();
            Warning();
            GetUp();
            Trail();
            // Weapons: shaft runs across the fist from the pinky to the index knuckle, fingers point forward.
            if (weaponR && handR && indexR && pinkyR && middleR) Grip(weaponR, handR, indexR, pinkyR, middleR, weaponRName);
            if (weaponL && handL && indexL && pinkyL && middleL)
            {
                if (weaponLName.Contains("shield")) Shield();
                else if (weaponLName.Contains("Lantern")) { weaponL.position = handL.position - Vector3.up * 0.4f * transform.lossyScale.y; weaponL.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); }
                else Grip(weaponL, handL, indexL, pinkyL, middleL, weaponLName);
            }
        }

        public static int logged;

        void Grip(Transform w, Transform hand, Transform index, Transform pinky, Transform middle, string name)
        {
            // the shaft leaves the fist on the thumb/index side; the head faces where the knuckles point
            var across = (index.position - pinky.position).normalized;
            var fingers = (middle.position - hand.position).normalized;
            // bias the shaft upward and forward so idle poses carry the weapon raised, not sticking out sideways
            var shaft = (across + Vector3.up * 0.8f + transform.forward * 0.35f).normalized;
            var fwd = Vector3.ProjectOnPlane(fingers, shaft);
            if (fwd.sqrMagnitude < 1e-6f) fwd = transform.forward;
            w.rotation = Quaternion.LookRotation(fwd, shaft);
            w.position = Vector3.Lerp(hand.position, middle.position, 0.75f);
            if (logged < 2 && Time.frameCount > 30)
            {
                logged++;
                var L = transform;
                Debug.Log($"[Rig] {name} hand frame (body local): across {L.InverseTransformDirection(across)}, fingers {L.InverseTransformDirection(fingers)}, hand {L.InverseTransformPoint(hand.position)}");
            }
        }

        void Shield()
        {
            var across = (indexL.position - pinkyL.position).normalized;
            var fingers = (middleL.position - handL.position).normalized;
            var outward = Vector3.Cross(fingers, across).normalized; // back of the left hand
            if (Vector3.Dot(outward, -transform.right) < 0) outward = -outward;
            var forearm = lowerArmL ? Vector3.Lerp(lowerArmL.position, handL.position, 0.6f) : handL.position;
            // keep the shield upright, covering the front-left of the body
            var face = (outward * 0.55f + transform.forward).normalized;
            var up = Vector3.ProjectOnPlane(Vector3.up + across * 0.3f, face).normalized;
            weaponL.rotation = Quaternion.LookRotation(face, up);
            weaponL.position = forearm + face * 0.1f * transform.lossyScale.y;
        }

        readonly List<GameObject> gearFx = new List<GameObject>();
        readonly Dictionary<Renderer, Material> armourBase = new Dictionary<Renderer, Material>();

        /// <summary>Show equipped gear: a glowing, smoking weapon and a re-coloured (or spiked) armour set.</summary>
        static Material BladeGlow(Color c, Rarity r)
        {
            var m = Art.Additive(new Color(c.r, c.g, c.b, 0.08f + 0.03f * (int)r));
            m.mainTexture = Fx.Soft;
            return m;
        }

        public void ApplyGear(Gear w, Gear a, HeroClass cls)
        {
            foreach (var g in gearFx) if (g) Destroy(g);
            gearFx.Clear();
            var tc = w.valid && w.W != WMod.Plain ? Gear.WeaponGlow(w.W) : new Color(1f, 0.95f, 0.85f);
            trailColor = new Color(tc.r, tc.g, tc.b, 0.55f);

            if (w.valid && w.W != WMod.Plain)
            {
                var col = Gear.WeaponGlow(w.W);
                var holder = weaponR ? weaponR : handR;
                if (holder)
                {
                    float r = 1f + 0.25f * (int)w.rarity;
                    var at = weaponR ? Vector3.up * 0.55f * height / 1.8f : Vector3.zero;
                    // a soft glow along the blade, a few tiny motes, flames only for fire and blood
                    if (weaponR)
                    {
                        var sleeve = CastleView.Prim(PrimitiveType.Capsule, weaponR, Vector3.up * weaponLen * 0.55f, new Vector3(0.09f, weaponLen * 0.5f, 0.09f) * Mathf.Lerp(1f, 1.3f, (int)w.rarity / 4f), BladeGlow(col, w.rarity));
                        sleeve.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        gearFx.Add(sleeve.gameObject);
                    }
                    var emb = Fx.Embers(holder, at, 0.05f * r, col);
                    var em = emb.emission; em.rateOverTime = 4 + 2 * (int)w.rarity;
                    var main = emb.main; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f); main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                    gearFx.Add(emb.gameObject);
                    if (w.W == WMod.Flame || w.W == WMod.Blood)
                        gearFx.Add(Fx.Flame(holder, at, 0.22f * r, col).gameObject);
                    var l = new GameObject("WeaponGlow").AddComponent<Light>();
                    l.transform.SetParent(holder, false);
                    l.transform.localPosition = at;
                    l.type = LightType.Point; l.color = col; l.range = 2.5f + r; l.intensity = 0.8f + 0.4f * (int)w.rarity; l.shadows = LightShadows.None;
                    gearFx.Add(l.gameObject);
                }
            }

            // armour: remember the kit's own materials once, then re-skin
            foreach (var rr in model.GetComponentsInChildren<Renderer>())
                if (rr.name.StartsWith("armor ") && !armourBase.ContainsKey(rr)) armourBase[rr] = rr.sharedMaterial;
            string skin = !a.valid ? null : a.A switch
            {
                AMod.Gilded => "C_Gold", AMod.Shadow => "C_Shadow", AMod.Warded => "C_Warded", AMod.Bone => "C_Bone", _ => null,
            };
            foreach (var kv in armourBase)
            {
                if (!kv.Key) continue;
                string n = kv.Key.name;
                bool detail = n.Contains("face") || n.Contains("slit") || n.Contains("shade") || n.Contains("mask") || n.Contains("cape") || n.Contains("plume") || n.Contains("crown");
                kv.Key.sharedMaterial = skin != null && !detail ? Art.Mat(skin) : kv.Value;
            }
            if (a.valid && a.A == AMod.Spiked)
            {
                foreach (var kv in armourBase)
                {
                    if (!kv.Key || !kv.Key.name.Contains("pauldron")) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        var sp = CastleView.Prim(PrimitiveType.Capsule, kv.Key.transform, new Vector3(-0.06f + i * 0.06f, 0.09f, 0), new Vector3(0.025f, 0.07f, 0.025f), Art.Mat("C_Rust"));
                        sp.localRotation = Quaternion.Euler(0, 0, (i - 1) * 25f);
                        gearFx.Add(sp.gameObject);
                    }
                }
            }
            if (a.valid && a.rarity == Rarity.Legendary)
            {
                var spine = Find(model, "spine_03");
                if (spine)
                {
                    var aura = Fx.Embers(spine, Vector3.zero, 0.25f, Gear.RarityColor(a.rarity));
                    var am = aura.main; am.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f);
                    var ae = aura.emission; ae.rateOverTime = 5;
                    gearFx.Add(aura.gameObject);
                }
            }
            renderers = model.GetComponentsInChildren<Renderer>();
        }

        public void SetVisible(bool v)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = v;
        }

        bool ghost;
        public void SetGhost(bool g)
        {
            if (g == ghost) return;
            ghost = g;
            Tint(g ? new Color(0.05f, 0.05f, 0.08f) : (Color?)null, 0.75f);
        }

        float legWet; bool legWetShown;
        /// <summary>Wading: legs dark and glossy up to the water line, drying off over a few seconds.</summary>
        public void SetLegWet(float w)
        {
            legWet = Mathf.Clamp01(w);
            if (legWet > 0.01f || legWetShown) { legWetShown = legWet > 0.01f; if (flashT <= 0 && warnT <= 0 && !ghost) Tint(null, 0); }
        }

        float wound;
        /// <summary>How hurt the body looks (blood on cloth and skin, scratches on armour). Only ever grows until healed.</summary>
        public void SetWound(float w)
        {
            w = Mathf.Clamp01(w);
            if (Mathf.Abs(w - wound) < 0.06f && !(w == 0 && wound > 0)) return;
            wound = w;
            if (flashT <= 0 && warnT <= 0 && !ghost) Tint(null, 0);
        }

        /// <summary>Blend every material's colour toward c (null = back to normal) with property blocks.</summary>
        void Tint(Color? c, float k)
        {
            if (c == null && ghost) { c = new Color(0.05f, 0.05f, 0.08f); k = 0.75f; }
            foreach (var r in renderers)
            {
                if (!r) continue;
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] && !ms[i].HasProperty("_Color")) continue;   // particles, additive glows
                    if (c == null && legWet <= 0.01f && wound <= 0.01f) { r.SetPropertyBlock(null, i); continue; }
                    mpb.Clear();
                    var b = ms[i] ? ms[i].color : Color.white;
                    if (c != null) mpb.SetColor("_Color", Color.Lerp(b, c.Value, k));
                    if (legWet > 0.01f) mpb.SetFloat("_LegWet", legWet);
                    if (wound > 0.01f) mpb.SetFloat("_Wound", wound);
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
