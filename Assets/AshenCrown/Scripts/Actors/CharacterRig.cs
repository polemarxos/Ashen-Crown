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
    public partial class CharacterRig : MonoBehaviour
    {
        public Animator animator;
        public Transform model, handR, handL, lowerArmL, head;
        Transform indexR, pinkyR, middleR, indexL, pinkyL, middleL, lowerArmR;
        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        // two mixers: looping base (locomotion/idle) and one-shot actions on a layer above it
        class Mix
        {
            public AnimationMixerPlayable mixer;
            public readonly Dictionary<string, int> inputs = new Dictionary<string, int>();
            public readonly List<float> weights = new List<float>();
            public readonly List<float> targets = new List<float>();
            public readonly List<string> clipOf = new List<string>();
            public readonly List<bool> phased = new List<bool>();
            public readonly List<AnimationClipPlayable> players = new List<AnimationClipPlayable>();
            public Mix twin;   // the upper-body copy of the action mixer: same clips, same times
        }
        Mix baseMix, actMix, actUp;
        string baseClip, oneShot; int oneShotIdx = -1;
        float oneShotEnd, fade = 0.12f, actWeight, exitFade = 0.2f, legs = 1f, upperOnly;
        bool oneShotFull, held;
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
        /// <summary>A woman's body (scan or base body): her own voice for grunts, pain and death.</summary>
        public bool Female => mx != null ? mx.female : look != null && look.female;
        public string Voice(string kind) => Female ? "f_" + kind : kind;
        public bool RealBody => look != null;
        float weaponLen = 0.8f;

        public static CharacterRig Create(Transform parent, string mat, float scale, string weaponR, string weaponL, Custom look = default)
        {
            var go = new GameObject("Rig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<CharacterRig>();
            rig.custom = look;
            rig.Build(mat, scale, weaponR, weaponL);
            return rig;
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f) return f; }
            return null;
        }

        // UAL bone names -> Humanoid bones, for bodies with other skeletons (Mixamo)
        static readonly Dictionary<string, HumanBodyBones> HumanOf = new Dictionary<string, HumanBodyBones>
        {
            ["pelvis"] = HumanBodyBones.Hips, ["spine_01"] = HumanBodyBones.Spine, ["spine_02"] = HumanBodyBones.Chest,
            ["spine_03"] = HumanBodyBones.UpperChest, ["neck_01"] = HumanBodyBones.Neck, ["Head"] = HumanBodyBones.Head,
            ["clavicle_l"] = HumanBodyBones.LeftShoulder, ["upperarm_l"] = HumanBodyBones.LeftUpperArm, ["lowerarm_l"] = HumanBodyBones.LeftLowerArm,
            ["hand_l"] = HumanBodyBones.LeftHand, ["thigh_l"] = HumanBodyBones.LeftUpperLeg, ["calf_l"] = HumanBodyBones.LeftLowerLeg,
            ["foot_l"] = HumanBodyBones.LeftFoot, ["ball_l"] = HumanBodyBones.LeftToes, ["index_01_l"] = HumanBodyBones.LeftIndexProximal,
            ["middle_01_l"] = HumanBodyBones.LeftMiddleProximal, ["pinky_01_l"] = HumanBodyBones.LeftLittleProximal, ["thumb_01_l"] = HumanBodyBones.LeftThumbProximal,
            ["clavicle_r"] = HumanBodyBones.RightShoulder, ["upperarm_r"] = HumanBodyBones.RightUpperArm, ["lowerarm_r"] = HumanBodyBones.RightLowerArm,
            ["hand_r"] = HumanBodyBones.RightHand, ["thigh_r"] = HumanBodyBones.RightUpperLeg, ["calf_r"] = HumanBodyBones.RightLowerLeg,
            ["foot_r"] = HumanBodyBones.RightFoot, ["ball_r"] = HumanBodyBones.RightToes, ["index_01_r"] = HumanBodyBones.RightIndexProximal,
            ["middle_01_r"] = HumanBodyBones.RightMiddleProximal, ["pinky_01_r"] = HumanBodyBones.RightLittleProximal, ["thumb_01_r"] = HumanBodyBones.RightThumbProximal,
            ["eye_l"] = HumanBodyBones.LeftEye, ["eye_r"] = HumanBodyBones.RightEye,
        };
        // a missing humanoid bone stands in for the next one along (no upper chest -> chest -> spine...)
        static readonly Dictionary<HumanBodyBones, HumanBodyBones> NextBone = new Dictionary<HumanBodyBones, HumanBodyBones>
        {
            [HumanBodyBones.UpperChest] = HumanBodyBones.Chest, [HumanBodyBones.Chest] = HumanBodyBones.Spine, [HumanBodyBones.Neck] = HumanBodyBones.Head,
            [HumanBodyBones.LeftMiddleProximal] = HumanBodyBones.LeftIndexProximal, [HumanBodyBones.RightMiddleProximal] = HumanBodyBones.RightIndexProximal,
            [HumanBodyBones.LeftLittleProximal] = HumanBodyBones.LeftRingProximal, [HumanBodyBones.RightLittleProximal] = HumanBodyBones.RightRingProximal,
            [HumanBodyBones.LeftIndexProximal] = HumanBodyBones.LeftThumbProximal, [HumanBodyBones.RightIndexProximal] = HumanBodyBones.RightThumbProximal,
        };
        readonly Dictionary<string, Transform> boneCache = new Dictionary<string, Transform>();

        /// <summary>A bone by its UAL name: the bone itself on UAL/Quaternius bodies, its Humanoid match on others.</summary>
        public Transform Bone(string n)
        {
            if (!model) return null;
            if (boneCache.TryGetValue(n, out var t) && t) return t;
            t = Find(model, n);
            if (!t && animator && animator.isHuman && HumanOf.TryGetValue(n, out var hb))
            {
                for (int k = 0; k < 4 && !t; k++)
                {
                    t = animator.GetBoneTransform(hb);
                    if (!t && !NextBone.TryGetValue(hb, out hb)) break;
                }
            }
            boneCache[n] = t;
            return t;
        }

        Custom custom;
        public Mixamo.Body mx;          // the scanned body this character wears (null: UAL / Quaternius body)
        public int clothVerts;          // vertices of its robes/coats that move as cloth (ScanCloth)
        public string style;            // its motion-capture style (Mixamo.Resolve)
        static readonly Color[] NpcHair = { new Color(0.22f, 0.17f, 0.13f), new Color(0.62f, 0.4f, 0.22f), new Color(0.3f, 0.24f, 0.2f), new Color(1.3f, 1.05f, 0.7f), new Color(0.95f, 0.95f, 0.95f) };

        void Build(string mat, float scale, string wR, string wL)
        {
            mx = Mixamo.For(mat, custom);
            if (mx != null) footIK = false;   // captured feet are already planted; IK on top made knees wobble
            look = mx == null ? Look.For(mat) : null;
            if (look != null && custom.set) look = look.With(custom, mat == "C_Knight");
            style = mx?.style;
            GameObject m;
            if (mx != null) m = Mixamo.Spawn(mx);
            else if (look != null)
            {
                int seed = Random.Range(0, 1 << 20);
                m = Bodies.Body(look, seed);
                var rng = new System.Random(seed);
                int shade = look.shade >= 0 ? look.shade : rng.Next(3);
                if (look.outfit != null)
                {
                    Bodies.Attach(m.transform, (look.female ? "Female_" : "Male_") + look.outfit, "CH_" + look.outfit + (shade == 0 ? "" : "_" + (shade + 1)), look.hide, 0.006f, look.dyeTint);
                    Bodies.MaskBody(m.transform, (look.female ? "F" : "M") + look.outfit + string.Join(",", look.hide ?? new string[0]));
                }
                // the hair textures are grey: a natural colour for everyone else, the player's choice for heroes
                var hairCol = look.custom ? look.hairTint : NpcHair[rng.Next(NpcHair.Length)];
                if (look.hair != null) Bodies.Attach(m.transform, look.hair, rng.NextDouble() < 0.5 ? "CH_Hair_1" : "CH_Hair_2", null, 0f, hairCol);
                if (look.beard) Bodies.Attach(m.transform, "Hair_Beard", "CH_Hair_1", null, 0f, hairCol);
            }
            else m = Art.Character();
            model = m.transform;
            model.SetParent(transform, false);
            model.localRotation = Quaternion.identity;   // Humanoid: the clip sets the facing, and every clip faces +Z (ArtImport)
            animator = m.GetComponent<Animator>() ?? m.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            renderers = m.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                if (!r || look != null || mx != null) continue;   // real bodies keep their own skin, eye and outfit materials
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                var kitMat = Armor.BodyMat(Armor.For(mat)) ?? mat;
                for (int i = 0; i < src.Length; i++)
                    dst[i] = src[i] != null && src[i].name.Contains("Joint") ? Art.Mat("C_Joints") : Art.Mat(kitMat);
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer sk) { sk.updateWhenOffscreen = true; }
            }

            handR = Bone("hand_r"); handL = Bone("hand_l"); head = Bone("Head") ?? Bone("neck_01");
            lowerArmL = Bone("lowerarm_l"); lowerArmR = Bone("lowerarm_r");
            indexR = Bone("index_01_r"); pinkyR = Bone("pinky_01_r"); middleR = Bone("middle_01_r");
            indexL = Bone("index_01_l"); pinkyL = Bone("pinky_01_l"); middleL = Bone("middle_01_l");

            // normalise height using the skeleton (skinned bounds are unreliable)
            var headBone = Bone("neck_01") ?? head;
            // the head above the neck in proportion (some scans come with their skeleton at a tenth of the size)
            float neckY = headBone ? headBone.position.y - transform.position.y : 1.56f;
            float raw = neckY + 0.24f * Mathf.Abs(neckY) / 1.56f;
            float s = raw > 0.01f ? 1.8f / raw : 1f;
            model.localScale *= s * scale;
            sizeMul = scale; normS = s;
            height = 1.8f * scale;
            if (mx == null) Armor.Dress(transform, model, Armor.For(mat), scale, look != null);   // scanned bodies wear their own armour
            else ScanFixes.Apply(this, mx.slug);
            renderers = model.GetComponentsInChildren<Renderer>();

            graph = PlayableGraph.Create("rig");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            baseMix = new Mix { mixer = AnimationMixerPlayable.Create(graph, 0) };
            actMix = new Mix { mixer = AnimationMixerPlayable.Create(graph, 0) };
            actUp = new Mix { mixer = AnimationMixerPlayable.Create(graph, 0) };
            actMix.twin = actUp;
            // three layers: locomotion / idle, actions on the whole body, the same actions on the upper body.
            // While running, the legs fade from the action back to the run (the arms keep swinging), and
            // back again when you stop — a blend, never a switch.
            layers = AnimationLayerMixerPlayable.Create(graph, 3);
            graph.Connect(baseMix.mixer, 0, layers, 0);
            graph.Connect(actMix.mixer, 0, layers, 1);
            graph.Connect(actUp.mixer, 0, layers, 2);
            layers.SetInputWeight(0, 1f);
            layers.SetInputWeight(1, 0f);
            layers.SetInputWeight(2, 0f);
            BuildMasks();
            layers.SetLayerMaskFromAvatarMask(1, fullMask);
            layers.SetLayerMaskFromAvatarMask(2, upperMask);
            var output = AnimationPlayableOutput.Create(graph, "anim", animator);
            output.SetSourcePlayable(layers);
            graph.Play();
            rootBone = Bone("root");
            if (rootBone) rootBind = rootBone.localPosition;
            thighL = Bone("thigh_l"); calfL = Bone("calf_l"); footL = Bone("foot_l");
            thighR = Bone("thigh_r"); calfR = Bone("calf_r"); footR = Bone("foot_r");
            pelvis = Bone("pelvis");
            ankle = 0.1f * scale;
            lastYaw = transform.eulerAngles.y;
            Loop("Idle_Loop");
            graph.Evaluate(0f);   // the first frame already in a pose (no T-pose flash on spawn)
            // how high this body's ankles sit when standing (scanned feet differ): planted feet are found by it
            if (footL && footR)
            {
                float a = (footL.position.y + footR.position.y) * 0.5f - transform.position.y;
                if (a > 0.02f * scale && a < 0.25f * scale) ankle = a;
            }
            // a humanoid knows how far its ankle sits above its soles: better than a pose measured on spawn
            if (animator && animator.isHuman)
            {
                float fb = Mathf.Max(animator.leftFeetBottomHeight, animator.rightFeetBottomHeight) * transform.lossyScale.y;
                if (fb > 0.02f * scale && fb < 0.25f * scale) ankle = fb;
            }
            clothVerts = ScanCloth.Add(this);
            // eyes (scanned faces): where they look at rest, in each eye's own space
            if (mx != null && head)
                foreach (var en in new[] { "eye_l", "eye_r" })
                {
                    var e = Bone(en);
                    if (e && e != head) { eyes.Add(e); eyeRest.Add(Quaternion.Inverse(e.rotation) * transform.forward); }
                }

            weaponRName = wR; weaponLName = wL;
            float ws = scale;
            if (wR != null && handR)
            {
                weaponLen = (wR.Contains("dagger") ? 0.4f : wR.Contains("axe") ? 0.8f : 0.78f) * ws;
                weaponR = Art.Weapon(wR, weaponLen, transform, wR.Contains("dagger") ? Art.Grip.Blade : Art.Grip.Haft);
                // a scan holding its own weapon: ours stays in the hand unseen (trails, glints and reach still use it)
                if (mx != null && mx.ownWeapon) foreach (var r in weaponR.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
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
        /// <summary>
        /// A blow from `from` landing at `atHeight` (0 feet .. 1 top of the head): the part it hits gives way (head
        /// snaps back, chest folds, hips buckle) and the body twists away from the side it came from.
        /// </summary>
        public void Flinch(Vector3 from, float strength, float atHeight = 0.6f)
        {
            if (!spine) spine = Bone("spine_02");
            var dir = transform.position - from; dir.y = 0;
            if (dir.sqrMagnitude < 1e-4f) dir = -transform.forward;
            dir.Normalize();
            flinchAxis = Vector3.Cross(Vector3.up, dir);
            // the struck part springs back (HitPhysics); the head turns to the one who struck
            HitImpulse(dir, strength, atHeight);
            if (strength >= 8f) LookAtBlow(from);
            // a blow from one side turns the body away from it (springs back)
            float side = Vector3.Dot(transform.right, -dir);   // + : came from the right
            hitYawVel += -side * Mathf.Clamp(strength * 9f, 60f, 320f);
        }
        Transform flinchBone;
        float hitYaw, hitYawVel, freezeT;

        /// <summary>The struck body stops for a moment (hit-stop on one character, not the whole game).</summary>
        public void HitFreeze(float t)
        {
            if (dead || !graph.IsValid()) return;
            freezeT = Mathf.Max(freezeT, t);
            graph.GetRootPlayable(0).SetSpeed(0);
        }
        void HitSpring(float dt)
        {
            if (freezeT > 0) { freezeT -= Time.unscaledDeltaTime; if (freezeT <= 0 && graph.IsValid()) graph.GetRootPlayable(0).SetSpeed(1); }
            // a stiff spring: kicked by blows, back to facing within ~0.4 s
            hitYawVel += (-110f * hitYaw - 20f * hitYawVel) * dt;
            hitYaw = Mathf.Clamp(hitYaw + hitYawVel * dt, -22f, 22f);
        }

        // ------------------------------------------------------------ lean: into turns, forward when speeding up, back when braking

        public Vector3 accel;            // set by the mover (world, m/s²)
        public Vector3? lookTarget;      // head (and eyes) turn toward this
        public Vector3? aimTarget;       // casting: the upper body turns toward this
        public float fatigue, hurt;      // 0..1: out of breath, badly hurt
        float breathPhase, lookW;
        Transform neck, chest, upperArmR;

        /// <summary>Head and eyes toward the look target; upper body toward the aim target while casting.</summary>
        readonly List<Transform> eyes = new List<Transform>();
        readonly List<Vector3> eyeRest = new List<Vector3>();
        Vector3 eyeLook; float glanceT;

        /// <summary>Eyes find the target before the head does; with nothing to watch they glance about now and then.</summary>
        void Eyes()
        {
            if (eyes.Count == 0 || dead) return;
            Vector3 want;
            var goal = LookGoal();
            if (goal.HasValue) want = goal.Value;
            else
            {
                glanceT -= Time.deltaTime;
                if (glanceT <= 0)
                {
                    glanceT = Random.Range(0.6f, 2.4f);
                    eyeLook = transform.InverseTransformDirection(Quaternion.Euler(Random.Range(-6f, 8f), Random.Range(-22f, 22f), 0) * transform.forward);
                }
                want = head.position + transform.TransformDirection(eyeLook) * 5f;
            }
            for (int i = 0; i < eyes.Count; i++)
            {
                var e = eyes[i];
                var gaze = e.rotation * eyeRest[i];
                var to = (want - e.position).normalized;
                float ang = Vector3.Angle(gaze, to);
                if (ang < 0.5f) continue;
                var dir = Vector3.RotateTowards(gaze, to, Mathf.Min(ang, 28f) * Mathf.Deg2Rad, 0f);   // eyes turn up to 28°
                e.rotation = Quaternion.FromToRotation(gaze, dir) * e.rotation;
            }
        }

        void LookAndAim()
        {
            if (dead || !head) return;
            if (!neck) { neck = Bone("neck_01"); chest = Bone("spine_03") ?? spine; }
            var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            // aim: twist the chest toward the target (up to 50°)
            if (aimTarget.HasValue && chest)
            {
                var to = Vector3.ProjectOnPlane(aimTarget.Value - chest.position, Vector3.up);
                if (to.sqrMagnitude > 0.1f)
                {
                    float ang = Mathf.Clamp(Vector3.SignedAngle(f, to.normalized, Vector3.up), -50f, 50f);
                    chest.rotation = Quaternion.AngleAxis(ang * (mx != null ? 0.65f : 0.7f), Vector3.up) * chest.rotation;   // a thrown spell turns the shoulders into the throw
                }
            }
            // look: the head turns toward the target if it's in front (±75°), smoothly
            // the eyes get there first (Eyes); the head follows a beat later and the chest helps on wide turns
            bool want = false; float yawA = 0, pitchA = 0;
            var goal = LookGoal();
            if (goal.HasValue)
            {
                var to = goal.Value - head.position;
                var flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude > 0.25f)
                {
                    yawA = Vector3.SignedAngle(f, flat.normalized, Vector3.up);
                    if (Mathf.Abs(yawA) < 110f) { want = true; pitchA = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg; }
                }
            }
            if (!want) { yawA = 0f; pitchA = 0f; }
            lookW = Mathf.MoveTowards(lookW, want ? 1f : 0f, Time.deltaTime * 3f);
            lookYaw = Mathf.SmoothDampAngle(lookYaw, Mathf.Clamp(yawA, -90f, 90f), ref lookYawV, 0.22f);
            lookPitch = Mathf.SmoothDampAngle(lookPitch, Mathf.Clamp(pitchA, -28f, 28f), ref lookPitchV, 0.25f);
            if (lookW > 0.01f && (Mathf.Abs(lookYaw) > 0.1f || Mathf.Abs(lookPitch) > 0.1f))
            {
                float ya = lookYaw * lookW, pa = lookPitch * lookW;
                var r = Vector3.Cross(Vector3.up, f);
                // beyond 60° the chest turns too (not while it is aiming a cast)
                float chestY = !aimTarget.HasValue && chest && chest != neck ? Mathf.Sign(ya) * Mathf.Max(0f, Mathf.Abs(ya) - 50f) * 0.6f : 0f;
                if (Mathf.Abs(chestY) > 0.1f) chest.rotation = Quaternion.AngleAxis(chestY, Vector3.up) * chest.rotation;
                var q = Quaternion.AngleAxis(ya - chestY, Vector3.up) * Quaternion.AngleAxis(pa, r);
                if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.4f) * neck.rotation;
                head.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.6f) * head.rotation;
            }
        }

        /// <summary>Breathing (deeper and faster when tired), a hunch when badly hurt.</summary>
        void Breathe()
        {
            if (!spine) spine = Bone("spine_02");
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
                if (moving && pelvis && mx == null) pelvis.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * 7f) * 5f * k, Vector3.ProjectOnPlane(transform.forward, Vector3.up)) * pelvis.rotation;
            }
        }
        float leanFwd, leanSide;
        Transform spine01;

        void Lean()
        {
            if (dead || !pelvis) return;
            if (!spine01) spine01 = Bone("spine_01") ?? spine;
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
            if (mx != null)
            {
                // captured motion already leans: only a touch more from the chest, hips and legs untouched
                if (spine01) spine01.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.25f) * spine01.rotation;
                return;
            }
            pelvis.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.6f) * pelvis.rotation;
            if (spine01) spine01.rotation = Quaternion.Slerp(Quaternion.identity, q, 0.4f) * spine01.rotation;
        }

        public bool HasWeapon => weaponR != null;

        Color gearOverride = new Color(0, 0, 0, 0); float gearOverrideAmt;
        /// <summary>Enemy variants: a finish on the metal parts of the body (ironclad: bright steel), on any body.</summary>
        public void SetGearTint(Color tint, float amount)
        {
            gearOverride = new Color(tint.r, tint.g, tint.b, Mathf.Max(0.01f, tint.a)); gearOverrideAmt = amount;
            ScanMats();
            foreach (var m in scanMats) { m.SetColor("_GearTint", gearOverride); m.SetFloat("_GearAmount", amount); }
        }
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
            if (mx != null)
            {
                // scanned bodies: one of three captured falls (over backward, flat on the back, onto the face) and its
                // own way back up
                int v = Random.Range(0, 3);
                var fall = Resolve(KnockFalls[v]);
                if (fall == null) { Play("HitBig_Back", 1f, 0.05f, true); return; }
                PlayReal(fall, 1.15f, 0.06f, true);
                held = true; oneShotEnd = float.MaxValue;
                getUp = KnockUps[v];
                knockUpAt = Time.time + Mathf.Max(0.6f, down);
                return;
            }
            Play(Art.HasClip("LiftAir_Fall_Impact") ? "LiftAir_Fall_Impact" : "Hit_Knockback", 1f, 0.05f, true);
            knockUpAt = Time.time + Mathf.Max(0.4f, down);
        }
        float knockUpAt = -1;
        string getUp;
        static readonly string[] KnockFalls = { "Knock_Fall", "Knock_Back", "Knock_Front" }, KnockUps = { "GetUp_Fall", "GetUp_Back", "GetUp_Front" };
        // how fast each captured get-up plays: the climb takes about a second, on its feet as the stun wears off
        static readonly Dictionary<string, float> GetUpSpeed = new Dictionary<string, float> { ["MX_KD_GetUp"] = 1.3f, ["MX_KD_GetUpBack"] = 2.6f, ["MX_KD_GetUpFront"] = 2.9f };
        void GetUp()
        {
            if (knockUpAt < 0 || Time.time < knockUpAt || dead) return;
            knockUpAt = -1;
            if (getUp != null)
            {
                var up = Resolve(getUp); getUp = null;
                if (up != null) { PlayReal(up, GetUpSpeed.TryGetValue(up, out var gs) ? gs : 1.5f, 0.12f, true); return; }
                Clear(); return;
            }
            Play(Art.HasClip("LayToIdle") ? "LayToIdle" : "KipUp", 1.4f, 0.1f, true);
        }

        void Flinching()
        {
            if (flinchT <= 0 || !spine) return;
            flinchT -= Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(1f - flinchT / 0.28f) * Mathf.PI);   // snap in, ease back
            var fb = flinchBone ? flinchBone : spine;
            fb.rotation = Quaternion.AngleAxis(flinchAmt * k * (fb == spine ? 1f : 0.8f), flinchAxis) * fb.rotation;
            if (fb != spine) spine.rotation = Quaternion.AngleAxis(flinchAmt * k * 0.35f, flinchAxis) * spine.rotation;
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
                            (oneShot.StartsWith("Sword_") || oneShot.StartsWith("Melee_") || oneShot.StartsWith("Zombie_Scratch") || oneShot == "Punch_Jab" || oneShot.StartsWith("Shield_Dash") || MxSwing(oneShot))
                            && !oneShot.Contains("Idle") && !oneShot.Contains("Block");
            if (swinging && !trail.emitting) trail.Clear();   // start fresh: no streak from wherever the blade was last time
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
            get { var p = Bone("pelvis"); return p ? p.position : transform.position + Vector3.up * height * 0.5f; }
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
            // the bone each body part reaches toward (a bone's first child can be a leg, a twist or an end bone)
            var next = new Dictionary<string, string>
            {
                ["pelvis"] = "spine_02", ["spine_02"] = "neck_01", ["upperarm_l"] = "lowerarm_l", ["upperarm_r"] = "lowerarm_r",
                ["lowerarm_l"] = "hand_l", ["lowerarm_r"] = "hand_r", ["thigh_l"] = "calf_l", ["thigh_r"] = "calf_r",
                ["calf_l"] = "foot_l", ["calf_r"] = "foot_r",
            };
            Rigidbody Body(string bone, float mass, float radius, float lenFactor, Rigidbody parent, Vector3 swing)
            {
                var t = Bone(bone);
                if (!t) return null;
                // collider along the bone toward the next one (head: straight up)
                Transform toward = next.TryGetValue(bone, out var nb) ? Bone(nb) : null;
                Vector3 toChild = toward && toward != t ? t.InverseTransformPoint(toward.position)
                                : t.InverseTransformVector(Vector3.up * 0.22f * sc);
                var col = t.gameObject.AddComponent<CapsuleCollider>();
                float len = toChild.magnitude * lenFactor;
                var ax = toChild.normalized;
                col.direction = Mathf.Abs(ax.x) > Mathf.Abs(ax.y) && Mathf.Abs(ax.x) > Mathf.Abs(ax.z) ? 0 : Mathf.Abs(ax.y) > Mathf.Abs(ax.z) ? 1 : 2;
                col.center = toChild * 0.5f;
                col.radius = radius / Mathf.Max(0.0001f, t.lossyScale.x);   // world size, in the bone's own scale
                col.height = Mathf.Max(len, col.radius * 2.2f);
                t.gameObject.layer = Layers.Ragdoll;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass;
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = 0.15f; rb.angularDamping = 1.4f;
#else
                rb.drag = 0.15f; rb.angularDrag = 1.4f;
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
            // the blow lands on the trunk: chest and head are thrown, the hips follow, the limbs trail behind
            // (one even push on every part made bodies hop and flail like dolls)
            foreach (var rb in bodies)
            {
                string bn = rb.name.ToLowerInvariant();
                float share = rb == sp ? 1f : rb == pel ? 0.65f : bn.Contains("head") || bn.Contains("neck") ? 0.85f : bn.Contains("upperarm") || bn.Contains("thigh") ? 0.4f : 0.28f;
                rb.AddForce(impulse * share, ForceMode.VelocityChange);
            }
            if (sp) sp.AddTorque(Vector3.Cross(Vector3.up, impulse.normalized) * impulse.magnitude * 0.6f, ForceMode.VelocityChange);   // tips over backwards from the blow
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
            if (Mathf.Abs(yawRate) > 70f) { turning = yawRate > 0 ? 1 : -1; calmT = 0.3f; }
            else if (turning != 0) { calmT -= dt; if (calmT <= 0) turning = 0; }
        }

        // ------------------------------------------------------------ foot IK

        /// <summary>
        /// Swinging while running: the swing's upper-body pose also turns the hips (Humanoid masks can't split the
        /// spine), which would swing the running legs sideways. Turn the hips back toward the run and give the turn
        /// to the spine, so the legs keep running where the body goes and the torso still twists into the blow.
        /// </summary>
        void HipsWithRun()
        {
            if (upperOnly < 0.02f || dead || !pelvis || !thighL || !thighR) return;
            var spineBase = Bone("spine_01");
            if (!spineBase || spineBase == pelvis) return;
            var right = thighR.position - thighL.position; right.y = 0;
            if (right.sqrMagnitude < 1e-4f) return;
            var hipsFwd = Vector3.Cross(right, Vector3.up);
            var fwd = transform.forward; fwd.y = 0;
            float yaw = Vector3.SignedAngle(fwd, hipsFwd, Vector3.up);
            // the run's own hip swing stays; only the twist the swing adds is moved up the spine
            float excess = Mathf.Sign(yaw) * Mathf.Max(0f, Mathf.Abs(yaw) - 12f);
            excess = Mathf.Clamp(excess, -80f, 80f) * upperOnly;
            if (Mathf.Abs(excess) < 0.5f) return;
            pelvis.rotation = Quaternion.AngleAxis(-excess, Vector3.up) * pelvis.rotation;
            spineBase.rotation = Quaternion.AngleAxis(excess, Vector3.up) * spineBase.rotation;
        }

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

        Transform bowTop, bowBot; readonly Transform[] bowString = new Transform[2]; float bowThick;

        /// <summary>The bowstring: straight at rest, pulled to the right hand when it draws back behind the bow.</summary>
        void BowString()
        {
            if (!bowTop || !bowString[0]) return;
            Vector3 a = bowTop.position, b = bowBot.position, mid = (a + b) * 0.5f, nock = mid;
            if (handR && !dead)
            {
                var hand = handR.position;
                var along = (a - b).normalized;
                var off = Vector3.ProjectOnPlane(hand - mid, along);
                // drawing: the hand is near the string's middle height and pulled away from the bow toward the body
                float h = Mathf.Abs(Vector3.Dot(hand - mid, along));
                float pull = off.magnitude;
                if (h < 0.25f * transform.lossyScale.y && pull < 0.8f * transform.lossyScale.y && Vector3.Dot(off, transform.forward) < 0)
                    nock = mid + along * Vector3.Dot(hand - mid, along) + off;
            }
            Place(bowString[0], a, nock); Place(bowString[1], nock, b);
            void Place(Transform t, Vector3 p, Vector3 q)
            {
                var d = q - p;
                t.position = (p + q) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-8f ? d : Vector3.up);
                float ls = t.parent ? t.parent.lossyScale.x : 1f;
                t.localScale = new Vector3(bowThick, d.magnitude * 0.5f / Mathf.Max(0.0001f, ls), bowThick);
            }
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
            // the string in two halves meeting at the nock, so the drawing hand can pull it back
            bowTop = new GameObject("tip").transform; bowTop.SetParent(root, false); bowTop.localPosition = t1;
            bowBot = new GameObject("tip").transform; bowBot.SetParent(root, false); bowBot.localPosition = t0;
            var cord = Art.Color(new Color(0.8f, 0.78f, 0.7f), 0.1f);
            for (int k = 0; k < 2; k++)
            {
                var str = CastleView.Prim(PrimitiveType.Cylinder, root, (t0 + t1) / 2, new Vector3(0.004f * s, (t1 - t0).magnitude / 4, 0.004f * s), cord);
                str.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bowString[k] = str;
            }
            bowThick = 0.004f * s;
            return root;
        }

        void BuildMasks()
        {
            upperMask = new AvatarMask(); fullMask = new AvatarMask();
            if (animator && animator.isHuman)
            {
                // Humanoid: by body part. The upper body (spine, arms, head) plays the action; legs and root keep walking
                for (var bp = AvatarMaskBodyPart.Root; bp < AvatarMaskBodyPart.LastBodyPart; bp++)
                {
                    fullMask.SetHumanoidBodyPartActive(bp, true);
                    bool legs = bp == AvatarMaskBodyPart.Root || bp == AvatarMaskBodyPart.LeftLeg || bp == AvatarMaskBodyPart.RightLeg
                             || bp == AvatarMaskBodyPart.LeftFootIK || bp == AvatarMaskBodyPart.RightFootIK;
                    upperMask.SetHumanoidBodyPartActive(bp, !legs);
                }
            }
            upperMask.AddTransformPath(model, true);
            fullMask.AddTransformPath(model, true);
            for (int k = 0; k < upperMask.transformCount; k++)
            {
                string path = upperMask.GetTransformPath(k);
                upperMask.SetTransformActive(k, path.Contains("spine_02") || path.Contains("Spine1"));
                fullMask.SetTransformActive(k, true);
            }
        }

        int Input(Mix mx, string key)
        {
            if (mx.inputs.TryGetValue(key, out int i)) return i;
            string clip = key.EndsWith("~1") ? key.Substring(0, key.Length - 2) : key;
            var c = Art.Clip(clip);
            if (c == null) { if (clip != "Idle_Loop") return Input(mx, "Idle_Loop"); return -1; }
            i = mx.mixer.GetInputCount();
            Add(mx, c, i, clip);
            if (mx.twin != null) Add(mx.twin, c, i, clip);
            mx.inputs[key] = i;
            return i;
        }

        void Add(Mix mx, AnimationClip c, int i, string clip)
        {
            var p = AnimationClipPlayable.Create(graph, c);
            // Humanoid foot IK: a captured clip retargeted onto a body with other proportions only keeps its feet where
            // the actor's feet were (planted on the ground) with the clip's foot goals applied. Without it the
            // retargeted legs swing a different stride and the planted foot slid at half the body's speed at ANY step
            // rate (stepcal test): the "feet doing something weird" the player kept seeing.
            p.SetApplyFootIK(animator && animator.isHuman && mx != actUp);
            mx.mixer.SetInputCount(i + 1);
            graph.Connect(p, 0, mx.mixer, i);
            mx.mixer.SetInputWeight(i, 0);
            mx.weights.Add(0); mx.targets.Add(0); mx.clipOf.Add(clip); mx.phased.Add(false);
            mx.players.Add(p);
        }

        void ActTime(int i, double t) { actMix.players[i].SetTime(t); actMix.players[i].SetTime(t); actUp.players[i].SetTime(t); actUp.players[i].SetTime(t); }
        void ActSpeed(int i, float sp) { actMix.players[i].SetSpeed(sp); actUp.players[i].SetSpeed(sp); }

        // ------------------------------------------------------------ base layer: idles and locomotion

        float baseFade = 0.22f;      // locomotion and idle changes blend over this long
        float phase;                 // shared gait phase: every walk / run in the blend steps with the same foot
        float phaseRate;
        float speedScale = 1f;

        /// <summary>The clip this body plays for one of the game's clip names (its Mixamo style first), or null.</summary>
        /// <summary>Clips a scanned body fell back to the UAL set for (style/key -> clip): the tests report them.</summary>
        public static readonly HashSet<string> UalOnScan = new HashSet<string>();
        public string Resolve(string key)
        {
            var r = Mixamo.Resolve(style, key);
            // scanned bodies play motion capture only: a retargeted UAL clip on them is a missing style entry
            if (mx != null && r != null && !r.StartsWith("MX_") && UalOnScan.Add($"{style}/{key} -> {r}"))
                Debug.LogWarning($"[Rig] scanned body ({style}) plays UAL clip {r} for {key}");
            return r;
        }

        static bool Looping(string real) => real.Contains("Loop") || real == "Sword_Idle" || MixamoStyles.Loops.Contains(real);

        /// <summary>Set the looping base animation (idle, run...).</summary>
        public void Loop(string clip, float speed = 1f)
        {
            if (clip == null) return;
            // turning on the spot: small side steps instead of sliding around
            if (!moving && turning != 0 && (clip.Contains("Idle") || clip == "Sword_Idle") && !dead)
            {
                // a captured turn steps at the body's turning speed; otherwise small side steps
                clip = turning > 0 ? "Turn_R_Loop" : "Turn_L_Loop";
                var tc = Resolve(clip);
                if (tc != null && MixamoStyles.TurnDeg.TryGetValue(tc, out var deg))
                    speed = Mathf.Clamp(Mathf.Abs(yawRate) / (deg / Mathf.Max(0.2f, ClipInfo.Get(tc).length)), 0.6f, 2.2f);
                else speed = Mathf.Clamp(Mathf.Abs(yawRate) / 160f, 0.6f, 1.3f);
            }
            clip = Resolve(clip) ?? Resolve("Idle_Loop");
            if (clip == null) return;
            int i = Input(baseMix, clip);
            if (i < 0) return;
            locoActive = false;
            baseMix.players[i].SetSpeed(speed);
            if (baseMix.phased[i]) { baseMix.phased[i] = false; }
            for (int k = 0; k < baseMix.targets.Count; k++) baseMix.targets[k] = k == i ? 1f : 0f;
            if (baseClip == clip) return;
            if (!Looping(clip)) baseMix.players[i].SetTime(0);
            baseClip = clip;
        }
        bool locoActive;

        /// <summary>
        /// Clips for each of eight directions of travel (0 forward, then clockwise: forward-right, right,
        /// back-right, back, back-left, left, forward-left), each a list from slowest to fastest gait.
        /// </summary>
        public class LocoSet
        {
            public string[][] dirs = new string[8][];
            public LocoSet(string[] fwd, string[] fr, string[] r, string[] br, string[] b, string[] bl, string[] l, string[] fl)
            { dirs[0] = fwd; dirs[1] = fr; dirs[2] = r; dirs[3] = br; dirs[4] = b; dirs[5] = bl; dirs[6] = l; dirs[7] = fl; }

            static string[] A(params string[] s) => s;
            public static readonly LocoSet Human = new LocoSet(A("Walk_Fwd_Loop", "Jog_Fwd_Loop", "Run_Fast_Loop", "Sprint_Loop"), A("Walk_Fwd_R_Loop", "Run_Fwd_R_Loop"), A("Walk_R_Loop", "Run_R_Loop"), A("Walk_Bwd_R_Loop", "Run_Bwd_R_Loop"), A("Walk_Bwd_Loop", "Run_Bwd_Loop"), A("Walk_Bwd_L_Loop", "Run_Bwd_L_Loop"), A("Walk_L_Loop", "Run_L_Loop"), A("Walk_Fwd_L_Loop", "Run_Fwd_L_Loop"));
            public static readonly LocoSet Shield = new LocoSet(A("Walk_Fwd_Loop", "Sprint_Shield_Loop"), A("Walk_Fwd_R_Loop", "Run_Fwd_R_Loop"), A("Walk_R_Loop", "Run_R_Loop"), A("Walk_Bwd_R_Loop", "Run_Bwd_R_Loop"), A("Walk_Bwd_Loop", "Run_Bwd_Loop"), A("Walk_Bwd_L_Loop", "Run_Bwd_L_Loop"), A("Walk_L_Loop", "Run_L_Loop"), A("Walk_Fwd_L_Loop", "Run_Fwd_L_Loop"));
            public static readonly LocoSet Walker = new LocoSet(A("Walk_Fwd_Loop"), A("Walk_Fwd_R_Loop"), A("Walk_R_Loop"), A("Walk_Bwd_R_Loop"), A("Walk_Bwd_Loop"), A("Walk_Bwd_L_Loop"), A("Walk_L_Loop"), A("Walk_Fwd_L_Loop"));
            public static readonly LocoSet Formal = new LocoSet(A("Walk_Formal_Loop", "Sprint_Shield_Loop"), A("Walk_Fwd_R_Loop", "Run_Fwd_R_Loop"), A("Walk_R_Loop", "Run_R_Loop"), A("Walk_Bwd_R_Loop", "Run_Bwd_R_Loop"), A("Walk_Bwd_Loop", "Run_Bwd_Loop"), A("Walk_Bwd_L_Loop", "Run_Bwd_L_Loop"), A("Walk_L_Loop", "Run_L_Loop"), A("Walk_Fwd_L_Loop", "Run_Fwd_L_Loop"));
            public static readonly LocoSet Crouch = new LocoSet(A("Crouch_Fwd_Loop", "Jog_Fwd_Loop"), A("Walk_Fwd_R_Loop"), A("Walk_R_Loop"), A("Walk_Bwd_R_Loop"), A("Walk_Bwd_Loop"), A("Walk_Bwd_L_Loop"), A("Walk_L_Loop"), A("Walk_Fwd_L_Loop"));
            public static readonly LocoSet Zombie = new LocoSet(A("Zombie_Walk_Fwd_Loop", "Zombie_Run_Fwd_Loop"), A("Zombie_Walk_Fwd_R_Loop", "Zombie_Run_Fwd_R_Loop"), A("Zombie_Walk_R_Loop", "Zombie_Run_R_Loop"), A("Zombie_Walk_Bwd_R_Loop", "Zombie_Run_Bwd_R_Loop"), A("Zombie_Walk_Bwd_Loop", "Zombie_Run_Bwd_Loop"), A("Zombie_Walk_Bwd_L_Loop", "Zombie_Run_Bwd_L_Loop"), A("Zombie_Walk_L_Loop", "Zombie_Run_L_Loop"), A("Zombie_Walk_Fwd_L_Loop", "Zombie_Run_Fwd_L_Loop"));
            public static readonly LocoSet ZombieWalk = new LocoSet(A("Zombie_Walk_Fwd_Loop"), A("Zombie_Walk_Fwd_R_Loop"), A("Zombie_Walk_R_Loop"), A("Zombie_Walk_Bwd_R_Loop"), A("Zombie_Walk_Bwd_Loop"), A("Zombie_Walk_Bwd_L_Loop"), A("Zombie_Walk_L_Loop"), A("Zombie_Walk_Fwd_L_Loop"));
            public static readonly LocoSet Sprinter = new LocoSet(A("Walk_Fwd_Loop", "Run_Fast_Loop", "Sprint_Loop"), A("Walk_Fwd_R_Loop", "Run_Fwd_R_Loop"), A("Walk_R_Loop", "Run_R_Loop"), A("Walk_Bwd_R_Loop", "Run_Bwd_R_Loop"), A("Walk_Bwd_Loop", "Run_Bwd_Loop"), A("Walk_Bwd_L_Loop", "Run_Bwd_L_Loop"), A("Walk_L_Loop", "Run_L_Loop"), A("Walk_Fwd_L_Loop", "Run_Fwd_L_Loop"));
        }

        readonly Dictionary<int, float> locoW = new Dictionary<int, float>();

        // ---------------------------------------------------------------- stride speed, measured on this body
        static readonly Dictionary<string, float> stanceSpeed = new Dictionary<string, float>();
        /// <summary>
        /// How fast this body travels when it plays a walk or run at normal speed, so the feet stay planted: the clip is
        /// sampled on this very body (its own leg length and scale) and the foot on the ground is timed as it passes
        /// back under the hips. Cached per body and clip. Falls back to the clip's measured speed (ClipInfo).
        /// </summary>
        /// <summary>
        /// The clip's own speed on this body at a rig scale of 1: the avatar's travel times the size its type is
        /// built at (a boss twice as tall strides twice as far; the bosses' feet skated because that size was left out). Cached per body unscaled, so one body at two sizes
        /// (the Siege Captain and the smith) shares it.
        /// </summary>
        public float GaitSpeed(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return 0f;
            string key = (mx != null ? mx.slug : model ? model.name : "?") + "/" + clipName;
            if (!stanceSpeed.TryGetValue(key, out var v))
            {
                v = RootSpeed(clipName);
                if (v <= 0.1f) { v = MeasureStance(clipName); if (v > 0.1f) v /= Mathf.Max(0.01f, sizeMul); }
                stanceSpeed[key] = v;
                if (v > 0.1f && AutoTest.Running) Debug.Log($"[Rig] stride {key}: {v * sizeMul:0.00} m/s on this body at size x{sizeMul:0.00} (clip data {ClipInfo.Get(clipName).speed:0.00})");
            }
            return v > 0.1f ? v * sizeMul : ClipInfo.Get(clipName).speed * Mathf.Max(0.3f, height / 1.8f);
        }
        float sizeMul = 1f, normS = 1f;

        /// <summary>
        /// The clip's own travel on this body: a humanoid clip keeps its root motion (only rotation and height are baked),
        /// in normalised human units, so its average speed times this body's human scale is exactly how fast these legs
        /// carry this body. The player's log showed the stance measure (and the trim built on it) off by up to 1.8×.
        /// </summary>
        float RootSpeed(string clipName)
        {
            var clip = Art.Clip(clipName);
            if (!clip || !animator || !animator.isHuman || !clip.humanMotion) return -1f;
            var a = clip.averageSpeed; a.y = 0f;
            float hs = animator.humanScale;
            // a scan imported at another unit (the Siege Captain's avatar reads 10) only gets its real size from the normalising scale
            if (hs > 2.5f || hs < 0.4f) hs *= normS;
            float v = a.magnitude * hs;
            return v > 0.2f ? v : -1f;   // the avatar alone, in its own import units: the caller multiplies by the size it was built at
        }

        float MeasureStance(string clipName)
        {
            var clip = Art.Clip(clipName);
            if (!clip || !footL || !footR || !animator || !animator.isHuman || clip.length < 0.1f) return -1f;
            var g2 = PlayableGraph.Create("stride");
            g2.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var outp = AnimationPlayableOutput.Create(g2, "o", animator);
            var p = AnimationClipPlayable.Create(g2, clip);
            p.SetApplyFootIK(false);
            outp.SetSourcePlayable(p);
            g2.Play();
            const int n = 64;
            var L = new Vector3[n]; var R = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                p.SetTime(clip.length * i / n);
                g2.Evaluate(0f);
                L[i] = transform.InverseTransformPoint(footL.position);
                R[i] = transform.InverseTransformPoint(footR.position);
            }
            g2.Destroy();
            if (graph.IsValid()) graph.Evaluate(0f);   // back to this frame's own pose
            float dt = clip.length / n; var vs = new List<float>();
            const float sc = 1f;   // the feet were read in this body's own space, where its scale is already taken out
            foreach (var arr in new[] { L, R })
            {
                float minY = float.MaxValue; foreach (var q in arr) minY = Mathf.Min(minY, q.y);
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (arr[i].y > minY + 0.025f * sc || arr[j].y > minY + 0.025f * sc) continue;   // only while it is down
                    var d = arr[j] - arr[i]; d.y = 0;
                    if (d.magnitude > 0.5f * sc) continue;   // the loop seam
                    vs.Add(d.magnitude / dt);
                }
            }
            // the median: touch-down and toe-off frames (the foot still swinging or already lifting) skewed the mean high
            if (vs.Count < 6) return -1f;
            vs.Sort();
            return vs[vs.Count / 2];
        }
        float walkTurn, bodyTurn;

        /// <summary>
        /// Walk, jog, run and strafe from the real velocity: the clips for the direction of travel are blended
        /// by angle, the gaits by speed, each played at the speed its feet actually travel (no sliding), all on
        /// one shared step so the feet never cross mid-blend. Below a slow walk it settles into the idle.
        /// </summary>
        public void Locomote(LocoSet set, Vector3 worldVel, string idle, float idleSpeed = 1f)
        {
            var v = Vector3.ProjectOnPlane(worldVel, Vector3.up);
            float s = v.magnitude;
            float scale = Mathf.Max(0.3f, transform.lossyScale.y);
            if (s < 0.05f) { locoFwd = 0f; Loop(idle, idleSpeed); return; }
            var gaitsOf = Resolved(set);
            var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float ang = Vector3.SignedAngle(f, v / s, Vector3.up);       // 0 forward, + right
            // a body that only walks forward (zombies, creatures) turns to walk where it goes instead of sliding sideways
            if (mx != null && gaitsOf[2].Length == 0 && gaitsOf[6].Length == 0 && gaitsOf[4].Length == 0)
            {
                walkTurn = oneShot == null ? ang : 0f;
                ang = 0f;
            }
            // how much this is plain forward travel (legs aligned to it); strafes and back-steps keep their own feet
            locoFwd = Mathf.Clamp01(1f - (Mathf.Abs(ang) - 20f) / 25f);
            float sector = Mathf.Repeat(ang, 360f) / 45f;
            int d0 = Mathf.FloorToInt(sector) % 8, d1 = (d0 + 1) % 8;
            float t = sector - Mathf.Floor(sector);
            // fast travel faces where it goes, so diagonals and side steps only matter at walking pace
            locoW.Clear(); locoS.Clear();
            if (gaitsOf[0].Length == 0) { Loop(idle, idleSpeed); return; }
            float slowest = GaitSpeed(gaitsOf[0][0]) * scale;
            float move = Mathf.Clamp01((s - 0.05f) / Mathf.Max(0.2f, slowest * 0.45f));
            Dir(gaitsOf, d0, (1 - t) * move, s, scale);
            Dir(gaitsOf, d1, t * move, s, scale);
            idle = Resolve(idle) ?? Resolve("Idle_Loop");
            int idleI = idle != null ? Input(baseMix, idle) : -1;
            for (int k = 0; k < baseMix.targets.Count; k++) baseMix.targets[k] = 0f;
            if (idleI >= 0) { baseMix.targets[idleI] = 1f - move; baseMix.players[idleI].SetSpeed(idleSpeed); }
            if (mx != null && locoW.Count > 1)
            {
                // sharpen the blend: the strongest clip carries the step, the others only colour it
                float tot = 0, sq = 0;
                foreach (var lw in locoW.Values) { tot += lw; sq += lw * lw; }
                if (sq > 1e-6f)
                    foreach (var key in new List<int>(locoW.Keys)) locoW[key] = locoW[key] * locoW[key] / sq * tot;
            }
            float rate = 0, wsum = 0;
            foreach (var kv in locoW)
            {
                int i = kv.Key; float w = kv.Value;
                baseMix.targets[i] += w;
                var info = ClipInfo.Get(baseMix.clipOf[i]);
                float si = locoS.TryGetValue(i, out var sv) ? sv : s;   // a diagonal made of two straight clips: each covers its share
                float gs = GaitSpeed(baseMix.clipOf[i]);
                float r = gs > 0.1f ? Mathf.Clamp(si / (gs * scale) * StepFix(baseMix.clipOf[i]) * BodyStepFix(baseMix.clipOf[i]), 0.55f, style == "Crawler" ? 3.2f : 1.75f) : 1f;   // past this the legs look sped up: better a gait change (but feet that skate look worse than a quick step)
                baseMix.phased[i] = true;
                rate += w * r / info.length; wsum += w;
            }
            if (wsum > 0) phaseRate = rate / wsum;
            if (!locoActive && baseMix.weights.Count > 0)
            {
                // starting from a stand: begin with the step that leads
                bool anyLoco = false;
                for (int k = 0; k < baseMix.weights.Count; k++) if (baseMix.phased[k] && baseMix.weights[k] > 0.05f) anyLoco = true;
                if (!anyLoco) phase = 0.75f;
            }
            locoActive = true;
            baseClip = null;
        }

        readonly Dictionary<int, float> locoS = new Dictionary<int, float>();
        readonly Dictionary<LocoSet, string[][]> resolvedSets = new Dictionary<LocoSet, string[][]>();

        /// <summary>The set's clips as this body plays them: its style's clips, gaps dropped, repeats merged.</summary>
        string[][] Resolved(LocoSet set)
        {
            if (resolvedSets.TryGetValue(set, out var r)) return r;
            r = new string[8][];
            for (int d = 0; d < 8; d++)
            {
                var list = new List<string>();
                if (set.dirs[d] != null)
                    foreach (var g in set.dirs[d])
                    {
                        var c = Resolve(g);
                        if (c != null && !list.Contains(c)) list.Add(c);
                    }
                // fastest last: a style may reuse one run for jog and sprint
                list.Sort((a, b) => GaitSpeed(a).CompareTo(GaitSpeed(b)));
                r[d] = list.ToArray();
            }
            resolvedSets[set] = r;
            return r;
        }

        void Dir(string[][] set, int d, float w, float s, float scale, int depth = 0)
        {
            if (w <= 0.001f) return;
            var gaits = set[d];
            // a captured running diagonal with no walking one: below a jog it is still the two straight walks
            if ((d & 1) == 1 && depth == 0 && gaits.Length > 0)
            {
                float sp0 = GaitSpeed(gaits[0]) * scale;
                if (sp0 > 2.2f * scale)
                {
                    float k = Mathf.Clamp01((s - 0.6f * sp0) / (0.25f * sp0));
                    if (k < 1f)
                    {
                        Dir(set, d - 1, w * (1 - k) * 0.5f, s * 0.7071f, scale, 1);
                        Dir(set, (d + 1) % 8, w * (1 - k) * 0.5f, s * 0.7071f, scale, 1);
                    }
                    w *= k;
                    if (w <= 0.001f) return;
                }
            }
            if (gaits.Length == 0)
            {
                // no diagonal clip: half of each neighbouring straight one, each covering its share of the travel
                if ((d & 1) == 1 && depth == 0)
                {
                    Dir(set, d - 1, w * 0.5f, s * 0.7071f, scale, 1);
                    Dir(set, (d + 1) % 8, w * 0.5f, s * 0.7071f, scale, 1);
                    return;
                }
                // no clip for this direction at all: travel forward (the body turns)
                gaits = set[0];
                if (gaits.Length == 0) return;
            }
            if (gaits.Length == 1) { Put(gaits[0], w, s, depth); return; }
            for (int g = 0; g < gaits.Length; g++)
            {
                float sp = GaitSpeed(gaits[g]) * scale;
                if (g == 0 && s <= sp) { Put(gaits[0], w, s, depth); return; }
                if (g == gaits.Length - 1) { Put(gaits[g], w, s, depth); return; }
                float spNext = GaitSpeed(gaits[g + 1]) * scale;
                if (s <= spNext)
                {
                    // real gaits are discrete: a walk becomes a run at one speed (where both are equally far from
                    // their own pace), crossing over in a short band instead of a long half-walk-half-run mix
                    float sw = Mathf.Min(Mathf.Sqrt(sp * spNext), sp * 1.35f), band = 0.1f * sw;   // and before a walk would have to hurry past ×1.35
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - (sw - band)) / (2f * band)));
                    Put(gaits[g], w * (1 - k), s, depth); Put(gaits[g + 1], w * k, s, depth); return;
                }
            }
        }

        void Put(string clip, float w, float s, int depth)
        {
            if (w <= 0.001f || !Art.HasClip(clip)) return;
            int i = Input(baseMix, clip);
            if (i < 0) return;
            locoW.TryGetValue(i, out var old);
            locoW[i] = old + w;
            if (depth > 0) locoS[i] = s;
        }

        /// <summary>Step the shared gait phase and put every walk/run clip on it (left foot forward at phase 0).</summary>
        void Gait(float dt)
        {
            bool any = false;
            for (int i = 0; i < baseMix.players.Count; i++)
            {
                if (!baseMix.phased[i]) continue;
                if (baseMix.weights[i] < 0.001f && baseMix.targets[i] <= 0f) { baseMix.phased[i] = false; baseMix.players[i].SetSpeed(1); continue; }
                any = true;
            }
            if (!any) return;
            phase = Mathf.Repeat(phase + phaseRate * strideMul * TestRateMul * dt, 1f);
            for (int i = 0; i < baseMix.players.Count; i++)
            {
                if (!baseMix.phased[i]) continue;
                var info = ClipInfo.Get(baseMix.clipOf[i]);
                var p = baseMix.players[i];
                p.SetSpeed(0);
                double t = Mathf.Repeat(phase + info.footPhase, 1f) * info.length;
                p.SetTime(t); p.SetTime(t);
            }
        }

        // ------------------------------------------------------------ action layer

        // a timed action: the wind-up is stretched or held so the strike lands at a chosen moment
        bool timed; float tStart, tW, tContact, tStrike, tStrikeReal, tRec, tLen, tLead;
        bool strikeHold, released; float relFrom, relT, relDur, lastCt;
        public bool StrikeHeld => timed && strikeHold && !released && oneShot != null;

        /// <summary>
        /// Play an action once, then fade back. While the character moves, actions play on the upper body only
        /// (legs keep running) unless fullBody (rolls, hits, deaths, dashes).
        /// </summary>
        public void Play(string clip, float speed = 1f, float fadeTime = 0.08f, bool fullBody = false)
        {
            var real = Resolve(clip);
            if (real == null) return;
            // a motion-capture stand-in takes as long as the clip the game was tuned for (rolls, hits, flourishes)
            if (real != clip && !MixamoStyles.Start.ContainsKey(real) && Art.Clip(clip) is AnimationClip tuned && tuned.length > 0.05f)
                speed *= Mathf.Clamp(ClipInfo.Get(real).length / tuned.length, 0.75f, 2.2f);
            PlayReal(real, speed, fadeTime, fullBody);
        }

        void PlayReal(string clip, float speed, float fadeTime, bool fullBody)
        {
            int i = StartAction(clip, fadeTime, fullBody);
            if (i < 0) return;
            ActSpeed(i, speed);
            timed = false; strikeHold = false;
            var c = actMix.players[i].GetAnimationClip();
            // some captured moves start part-way in: the roll itself, the cast gesture (MixamoStyles.Start)
            float st = MixamoStyles.Start.TryGetValue(clip, out var s0) ? s0 : 0f;
            if (st > 0f) ActTime(i, st * c.length);
            oneShotEnd = Time.time + (c.length * (1f - st) / Mathf.Max(0.05f, speed)) * 0.9f;
            lastSpeed = speed;
        }
        float lastSpeed = 1f;

        /// <summary>
        /// A strike timed to land `contactIn` seconds from now: the wind-up is held or hurried to fit, the blow
        /// itself plays at its own pace, and the follow-through runs at `recovery` speed. Returns the seconds
        /// from now when the blade starts its fast part (for hit tracing).
        /// </summary>
        public float PlayStrike(string clip, float contactIn, bool fullBody = false, float recovery = 1f, float fadeTime = 0.1f, bool hold = false)
        {
            strikeHold = hold; released = false;
            clip = Resolve(clip);
            if (clip == null) return contactIn * 0.6f;
            var info = ClipInfo.Get(clip);
            if (info.contact <= 0f) { PlayReal(clip, Mathf.Clamp(info.length * 0.42f / Mathf.Max(0.1f, contactIn), 0.4f, 2.4f), fadeTime, fullBody); return contactIn * 0.6f; }
            int i = StartAction(clip, fadeTime, fullBody);
            if (i < 0) return 0f;
            ActSpeed(i, 0);
            timed = true; tStart = Time.time; tW = Mathf.Max(0.06f, contactIn);
            tContact = info.contact; tLen = info.length; tRec = Mathf.Clamp(recovery, 0.5f, 2.5f);
            tStrike = Mathf.Min(info.contact * 0.45f, 0.18f);              // the fast part of the swing, in clip time
            tStrikeReal = Mathf.Min(tStrike / 1.05f, tW * 0.6f);            // played near its own speed
            // captured swings often stand still for a second before they lift: start late enough that the lift is
            // played at no more than ~1.6x its own speed
            tLead = Mathf.Max(0f, tContact - tStrike - Mathf.Max(0.35f, (tW - tStrikeReal) * 1.6f));
            ActTime(i, tLead);
            oneShotEnd = hold ? float.MaxValue : tStart + tW + (tLen * 0.92f - tContact) / tRec;
            lastSpeed = tRec;
            return Mathf.Max(0f, tW - tStrikeReal - 0.03f);
        }

        /// <summary>Let a held wind-up (charged heavy) go: the blow runs on from where the weapon is now.</summary>
        public float ReleaseStrike(float recovery = 1f)
        {
            if (!StrikeHeld) return 0f;
            released = true; relT = Time.time - tStart; relFrom = lastCt;
            relDur = Mathf.Clamp((tContact - lastCt) / 1.1f, 0.06f, 0.22f);
            tRec = Mathf.Clamp(recovery, 0.5f, 2.5f);
            oneShotEnd = Time.time + relDur + (tLen * 0.92f - tContact) / tRec;
            return relDur;
        }

        static bool WholeBodyMove(string clip) => clip != null && (clip.Contains("Spin") || clip.Contains("Leap") || clip.Contains("Jump") || clip.Contains("Whirl"));

        int StartAction(string clip, float fadeTime, bool fullBody)
        {
            // replaying the clip that is still fading out: use its second copy so the old swing can blend away
            string key = clip;
            if (actMix.inputs.TryGetValue(clip, out int a) && actMix.weights[a] > 0.02f)
            {
                key = clip + "~1";
                if (actMix.inputs.TryGetValue(key, out int b) && actMix.weights[b] > actMix.weights[a]) key = clip;   // both busy: take over the fainter
            }
            int i = Input(actMix, key);
            if (i < 0) return -1;
            ActTime(i, 0);
            // crossfade: the old action keeps its pose and fades out while the new one fades in
            for (int k = 0; k < actMix.targets.Count; k++) actMix.targets[k] = k == i ? 1f : 0f;
            if (actWeight < 0.05f) for (int k = 0; k < actMix.weights.Count; k++) actMix.weights[k] = k == i ? 1f : 0f;   // from nothing: no old pose to blend from
            oneShot = clip; oneShotIdx = i;
            // spins, leaps and jump attacks move the whole body: their legs can't sit under a running upper body
            oneShotFull = fullBody || WholeBodyMove(clip);
            held = false;
            fade = Mathf.Max(0.04f, fadeTime);
            exitFade = Mathf.Clamp(fadeTime * 2.5f, 0.15f, 0.3f);
            return i;
        }

        /// <summary>Hold an action pose (down / dead) until Clear.</summary>
        public void Hold(string clip)
        {
            var real = Resolve(clip);
            if (real == null) return;
            PlayReal(real, 1f, 0.15f, true);
            held = true;
            oneShotEnd = float.MaxValue;
        }

        public void Clear() { oneShot = null; oneShotIdx = -1; held = false; timed = false; strikeHold = false; }

        public bool Busy => oneShot != null;

        public void Flash() { flashT = 0.12f; }

        /// <summary>Which side a point is on, as the rig faces: Front, Back, Left or Right.</summary>
        public string SideOf(Vector3 from)
        {
            var d = from - transform.position; d.y = 0;
            if (d.sqrMagnitude < 1e-4f) return "Front";
            float a = Vector3.SignedAngle(transform.forward, d, Vector3.up);
            return Mathf.Abs(a) <= 50f ? "Front" : Mathf.Abs(a) >= 130f ? "Back" : a > 0 ? "Right" : "Left";
        }

        /// <summary>A hit reaction away from where the blow came from (big ones knock the whole body).</summary>
        /// <summary>A hit reaction away from the blow. Big ones take the whole body, unless the legs are running:
        /// then the chest, head and arms take it and the run carries on under them (upperOnly).</summary>
        public void Struck(Vector3 from, bool big, float speed = 1.4f, float fadeTime = 0.05f, bool upperOnly = false)
        {
            Play((big ? "HitBig_" : "Hit_") + SideOf(from), speed, fadeTime, big && !upperOnly);
            if (upperOnly) Flinch(from, big ? 40f : 20f);   // the springs give the extra jolt the legs don't
        }

        /// <summary>Fall dead away from the killing blow (two falls each way where the style has them).</summary>
        public void Fall(Vector3 from)
        {
            string key = "Death_" + SideOf(from);
            if ((key == "Death_Front" || key == "Death_Back") && Random.value < 0.5f && Resolve(key + "2") != null) key += "2";
            if (Resolve(key) == null) key = "Death01";
            Hold(key);
        }

        readonly List<Material> scanMats = new List<Material>();

        /// <summary>
        /// Armour gear on a scanned hero: the armour's metal takes the finish (gold, blackened, warded steel, bone),
        /// leather kits take some of it everywhere; spikes ride the shoulders; rarer pieces shine more.
        /// </summary>
        void ScanMats()
        {
            if (scanMats.Count > 0 || !model) return;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] && ms[i].HasProperty("_GearAmount")) { ms[i] = new Material(ms[i]); scanMats.Add(ms[i]); }
                r.sharedMaterials = ms;
            }
        }

        void GearOnScan(Gear a)
        {
            ScanMats();
            Color tint = Color.white; float amount = 0f, glow = 0f;
            if (a.valid)
            {
                switch (a.A)
                {
                    case AMod.Gilded: tint = new Color(1.0f, 0.74f, 0.32f, 0.95f); amount = 0.85f; break;
                    case AMod.Shadow: tint = new Color(0.10f, 0.09f, 0.12f, 0.55f); amount = 0.8f; break;
                    case AMod.Warded: tint = new Color(0.55f, 0.72f, 1.0f, 0.85f); amount = 0.7f; glow = 0.35f; break;
                    case AMod.Bone: tint = new Color(0.86f, 0.80f, 0.66f, 0.05f); amount = 0.8f; break;
                    case AMod.Spiked: tint = new Color(0.42f, 0.30f, 0.22f, 0.7f); amount = 0.45f; break;
                    case AMod.Molten: tint = new Color(0.35f, 0.12f, 0.06f, 0.6f); amount = 0.75f; glow = 0.55f; break;
                    case AMod.Frostforged: tint = new Color(0.72f, 0.88f, 1f, 0.95f); amount = 0.8f; glow = 0.25f; break;
                    default: tint = new Color(0.75f, 0.76f, 0.78f, 0.9f); amount = 0.25f + 0.1f * (int)a.rarity; break;
                }
                glow += a.rarity == Rarity.Legendary ? 0.25f : a.rarity == Rarity.Epic ? 0.1f : 0f;
            }
            if (gearOverride.a > 0f) { tint = gearOverride; amount = gearOverrideAmt; }
            float all = mx.slug == "ErikaArcher" ? 0.22f : mx.slug == "KnightDPelegrini" ? 0.18f : 0f;   // leather kits: a hint of the finish, not paint
            foreach (var m in scanMats)
            {
                m.SetColor("_GearTint", tint); m.SetFloat("_GearAmount", amount);
                m.SetFloat("_GearAll", all); m.SetFloat("_GearGlow", glow);
            }
            if (a.valid && a.A == AMod.Spiked)
                foreach (var side in new[] { "upperarm_l", "upperarm_r" })
                {
                    var arm = Bone(side);
                    if (!arm) continue;
                    float sc = transform.lossyScale.y;
                    for (int i = 0; i < 3; i++)
                    {
                        var sp = CastleView.Prim(PrimitiveType.Capsule, arm, Vector3.zero, Vector3.one, Art.Mat("C_Rust"));
                        sp.position = arm.position + Vector3.up * 0.1f * sc + transform.forward * (i - 1) * 0.05f * sc;
                        sp.rotation = Quaternion.AngleAxis((side.EndsWith("l") ? 1 : -1) * 20f, transform.forward) * Quaternion.AngleAxis((i - 1) * 20f, transform.right);
                        sp.localScale = new Vector3(0.025f, 0.07f, 0.025f) * sc / Mathf.Max(0.0001f, arm.lossyScale.x);
                        gearFx.Add(sp.gameObject);
                    }
                }
        }

        static readonly string[] MxSwings = { "_Slash", "_Attack", "_Leap", "_Horizontal", "_Backhand", "_Downward", "_Spin", "_Combo", "_Swipe", "_Punch", "_JumpAttack" };
        static bool MxSwing(string c)
        {
            if (!c.StartsWith("MX_")) return false;
            foreach (var k in MxSwings) if (c.Contains(k)) return true;
            return false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (oneShot != null && !held && Time.time > oneShotEnd)
            {
                // chain the recovery clip of heavy swings when standing still
                string rec = oneShot + "_Rec";
                if (!moving && !oneShot.StartsWith("MX_") && Art.HasClip(rec) && !oneShot.EndsWith("_Rec")) { Play(rec, lastSpeed * 1.1f, 0.12f); exitFade = 0.25f; }
                else { oneShot = null; timed = false; }
            }
            if (oneShot != null && timed && oneShotIdx >= 0)
            {
                float e = Time.time - tStart, ct;
                float holdEnd = tW - tStrikeReal;
                if (released)
                {
                    float r = e - relT;
                    ct = r < relDur ? Mathf.Lerp(relFrom, tContact, r / relDur) : tContact + (r - relDur) * tRec;
                }
                else if (e < holdEnd)
                {
                    // lift quickly, then slow into the top of the wind-up: a held, readable threat
                    float u = Mathf.Clamp01(e / Mathf.Max(0.01f, holdEnd));
                    ct = tLead + (tContact - tStrike - tLead) * (1f - Mathf.Pow(1f - u, 2.2f));
                }
                else if (strikeHold) ct = tContact - tStrike;
                else if (e < tW) ct = tContact - tStrike + tStrike * (e - holdEnd) / Mathf.Max(0.01f, tStrikeReal);
                else ct = tContact + (e - tW) * tRec;
                lastCt = ct;
                ActTime(oneShotIdx, Mathf.Min(ct, tLen * 0.999f));
            }
            if (oneShot != null && held && oneShotIdx >= 0)
            {
                var c = actMix.players[oneShotIdx].GetAnimationClip();
                if (actMix.players[oneShotIdx].GetTime() >= c.length * 0.98f) ActSpeed(oneShotIdx, 0);
            }
            if (oneShot == null) for (int k = 0; k < actMix.targets.Count; k++) actMix.targets[k] = 0f;
            Blend(baseMix, dt / Mathf.Max(0.01f, baseFade));
            Gait(dt);
            // turn the body toward its travel (forward-only walkers), back to facing when it stops or acts
            HitSpring(dt);
            if (model && (mx != null || Mathf.Abs(hitYaw) > 0.01f))
            {
                bodyTurn = Mathf.MoveTowardsAngle(bodyTurn, mx != null && locoActive && oneShot == null ? walkTurn : 0f, 300f * dt);
                model.localRotation = Quaternion.Euler(0, bodyTurn + hitYaw, 0);
            }
            walkTurn = 0f;
            float rate = dt / Mathf.Max(0.01f, oneShot != null ? fade : exitFade);
            Blend(actMix, rate);
            for (int k = 0; k < actUp.weights.Count; k++) actUp.mixer.SetInputWeight(k, actMix.mixer.GetInputWeight(k));
            actWeight = Mathf.MoveTowards(actWeight, oneShot != null ? 1f : 0f, rate);
            // legs follow the action when standing (or for rolls, hits, dashes), the run when moving
            float legsWant = moving && !oneShotFull && !held ? 0f : 1f;
            legs = Mathf.MoveTowards(legs, legsWant, dt / 0.18f);
            float aw = actWeight * actWeight * (3f - 2f * actWeight);   // ease in and out
            layers.SetInputWeight(1, aw * legs);
            layers.SetInputWeight(2, aw);
            upperOnly = aw * (1f - legs);

            if (flashT > 0)
            {
                flashT -= dt;
                Tint(flashT > 0 ? new Color(1f, 0.45f, 0.38f) : (Color?)null, 0.3f);
            }
        }

        void Blend(Mix mx, float rate)
        {
            float total = 0;
            for (int k = 0; k < mx.weights.Count; k++)
            {
                mx.weights[k] = Mathf.MoveTowards(mx.weights[k], mx.targets[k], rate);
                total += mx.weights[k];
            }
            for (int k = 0; k < mx.weights.Count; k++) mx.mixer.SetInputWeight(k, total > 0 ? mx.weights[k] / total : 0);
        }

        float visYaw, visYawVel; bool visInit;
        /// <summary>
        /// The body turns toward where the character faces over a few frames instead of snapping: attacks
        /// that aim somewhere new, enemies turning to a target and network corrections all read as a turn.
        /// </summary>
        float turnAroundT;
        /// <summary>How quickly the body comes round to a new facing: heroes snap (input), enemies turn like bodies with
        /// weight (an attack used to swing a boss round in a frame).</summary>
        public float faceSmooth = 0.035f, faceMaxSpeed = 1500f;

        void SmoothFacing()
        {
            var parent = transform.parent;
            if (!parent || ragdolled) return;
            float py = parent.eulerAngles.y;
            float dt = Time.deltaTime;
            if (!visInit || dt <= 0) { visYaw = py; visInit = true; }
            else
            {
                float gap = Mathf.DeltaAngle(visYaw, py);
                // standing and made to face round: a captured half-turn on the spot, the body coming round with it
                if (mx != null && !moving && oneShot == null && !dead && Mathf.Abs(gap) > 135f && Resolve("Turn_180") != null)
                {
                    Play("Turn_180", 2.4f, 0.08f, true);
                    turnAroundT = 0.5f;
                }
                if (turnAroundT > 0f) turnAroundT -= dt;
                visYaw = Mathf.SmoothDampAngle(visYaw, py, ref visYawVel, turnAroundT > 0f ? 0.12f : faceSmooth, faceMaxSpeed, dt);
                float d = Mathf.DeltaAngle(visYaw, py);
                if (Mathf.Abs(d) > 110f && turnAroundT <= 0f) visYaw = py - Mathf.Sign(d) * 110f;
            }
            transform.rotation = Quaternion.Euler(0, visYaw, 0);
        }

        // ---------------------------------------------------------------- stride feedback
        float strideMul = 1f;
        public static float TestRateMul = 1f;
        public static bool TestNoAlign;
        float locoFwd, alignW;
        public float AlignW => alignW;

        /// <summary>
        /// Captured runs and walks retargeted onto these bodies don't keep the legs under the body: every run
        /// turned the LEFT foot 40-50 degrees out with the knee bowed out (legs test: the bare clip, not our code),
        /// and the axe and magic packs walk in a combat stance with the hips turned 40 degrees off the travel.
        /// Going forward: the hips turn back toward the travel (the turn goes to the spine), the legs are solved back
        /// onto the same footprints, each knee swings to point where the body goes, and the toes may turn out only a
        /// little. The feet land exactly where the clip put them, so nothing slides.
        /// </summary>
        void LegsAlign()
        {
            bool on = !TestNoAlign && !dead && moving && locoActive && oneShot == null && thighL && calfL && footL && thighR && calfR && footR && pelvis;
            alignW = Mathf.MoveTowards(alignW, on ? locoFwd : 0f, Time.deltaTime * 4f);
            if (alignW < 0.01f || !on) return;
            var up = Vector3.up;
            var fwd = Vector3.ProjectOnPlane(model ? model.forward : transform.forward, up).normalized;
            if (fwd.sqrMagnitude < 0.5f) return;
            // 1. hips square to the travel, footprints kept
            var spineBase = Bone("spine_01");
            var right = thighR.position - thighL.position; right.y = 0;
            if (right.sqrMagnitude > 1e-5f && spineBase && spineBase != pelvis)
            {
                float yaw = Vector3.SignedAngle(fwd, Vector3.Cross(right, up), up);
                float turn = Mathf.Sign(yaw) * Mathf.Max(0f, Mathf.Abs(yaw) - 8f) * alignW;
                if (Mathf.Abs(turn) > 0.3f)
                {
                    Vector3 aL = footL.position, aR = footR.position; var qL = footL.rotation; var qR = footR.rotation;
                    pelvis.rotation = Quaternion.AngleAxis(-turn, up) * pelvis.rotation;
                    spineBase.rotation = Quaternion.AngleAxis(turn, up) * spineBase.rotation;
                    LegTo(thighL, calfL, footL, aL, up, false); footL.rotation = qL;
                    LegTo(thighR, calfR, footR, aR, up, false); footR.rotation = qR;
                }
            }
            AlignLeg(thighL, calfL, footL, Bone("ball_l"), -1f, fwd);
            AlignLeg(thighR, calfR, footR, Bone("ball_r"), 1f, fwd);
        }

        void AlignLeg(Transform a, Transform b, Transform c, Transform toe, float sgn, Vector3 fwd)
        {
            var up = Vector3.up;
            // 2. knee toward the travel (a natural few degrees out), swung round the hip-ankle line: the ankle stays put
            var axis = c.position - a.position;
            float len = axis.magnitude;
            if (len < 1e-3f) return;
            axis /= len;
            var kd = Vector3.ProjectOnPlane(b.position - a.position, axis);
            var want = Vector3.ProjectOnPlane(Quaternion.AngleAxis(5f * sgn, up) * fwd, axis);
            float bent = Mathf.Clamp01((kd.magnitude / len - 0.02f) / 0.06f);   // a straight leg has no knee direction
            if (bent > 0f && want.sqrMagnitude > 1e-4f)
            {
                float ang = Vector3.SignedAngle(kd, want, axis);
                a.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -70f, 70f) * bent * alignW, axis) * a.rotation;
            }
            // 3. toes: out by at most 14 degrees, in by at most 4
            if (!toe) return;
            var td = Vector3.ProjectOnPlane(toe.position - c.position, up);
            if (td.sqrMagnitude < 1e-6f) return;
            float outDeg = Vector3.SignedAngle(fwd, td, up) * sgn;
            float corr = (Mathf.Clamp(outDeg, -4f, 14f) - outDeg) * sgn * alignW;
            if (Mathf.Abs(corr) > 0.2f) c.rotation = Quaternion.AngleAxis(corr, up) * c.rotation;
        }
        /// <summary>Test only: skip every pose change after the animation (ground, lean, IK, flinch...).</summary>
        public static bool TestRaw;
        /// <summary>Test only: turn Unity's humanoid foot IK on or off on the playing clips.</summary>
        public void SetFootIK(bool on)
        {
            foreach (var m in new[] { baseMix, actMix })
                if (m != null) foreach (var p in m.players) p.SetApplyFootIK(on && animator && animator.isHuman);
        }

        /// <summary>
        /// Step-rate scale per clip where the feet plant best, measured by the stepcal test (ball of the foot standing
        /// still 30-40% of the time, as in a real run) with humanoid foot IK on, on the hero bodies.
        /// </summary>
        static readonly Dictionary<string, float> stepFix = new Dictionary<string, float>
        {
            ["MX_RunFast"] = 0.85f, ["MX_RunStd"] = 0.9f, ["MX_SS_Run"] = 0.7f, ["MX_MG_Walk"] = 1.12f, ["MX_AX_Run"] = 0.95f,
            // the crawl's root reads half its real stride (hips low on all fours): the source clip covers 2.34 m/s
            ["MX_CRW_Run"] = 0.6f,
        };
        /// <summary>A clip that plants on one body but not another (legs test rate sweeps): Castle Guard 02's shield run
        /// planted 43% at x1.25 against 5% as tuned for the Paladin.</summary>
        static readonly Dictionary<string, float> bodyStepFix = new Dictionary<string, float> { ["CastleGuard02/MX_SS_Run"] = 1.25f };
        float BodyStepFix(string clip) => mx != null && clip != null && bodyStepFix.TryGetValue(mx.slug + "/" + clip, out var f) ? f : 1f;
        static float StepFix(string clip) => clip != null && stepFix.TryGetValue(clip, out var f) ? f : 1f;   // tests: scale every step rate to find where the feet plant
        Vector3 sfL, sfR, sfPos; bool sfInit;
        /// <summary>
        /// Keeps the planted foot planted: if it drifts forward along the way we travel the legs are cycling too slowly,
        /// backward too fast; the step rate is nudged until it stays put (catches blends and odd bodies).
        /// </summary>
        // what the trim settled on for each clip on each body: the next time that clip leads, it starts there
        static readonly Dictionary<string, float> learnedStride = new Dictionary<string, float>();
        string sfLead; float sfLeadT;

        void StrideFeedback()
        {
            if (!footL || !footR || dead) { sfInit = false; return; }
            float dt = Time.deltaTime;
            var pos = transform.position;
            // the clip carrying the legs now
            string lead = null; float lw = 0.6f;
            for (int i = 0; i < baseMix.weights.Count; i++)
                if (baseMix.phased[i] && baseMix.weights[i] > lw) { lw = baseMix.weights[i]; lead = baseMix.clipOf[i]; }
            string body = mx != null ? mx.slug : model ? model.name : "?";
            if (lead != sfLead)
            {
                if (sfLead != null && sfLeadT > 0.5f) learnedStride[body + "/" + sfLead] = strideMul;
                sfLead = lead; sfLeadT = 0f;
                if (lead != null && learnedStride.TryGetValue(body + "/" + lead, out var ls)) strideMul = ls;
            }
            if (lead != null) sfLeadT += dt;
            if (sfInit && dt > 1e-4f && dt < 0.1f && locoActive && moving && oneShot == null)
            {
                var vel = Vector3.ProjectOnPlane(pos - sfPos, Vector3.up) / dt;
                float spd = vel.magnitude, sc = Mathf.Max(0.3f, transform.lossyScale.y);
                if (spd > 0.4f * sc)
                {
                    var vL = Vector3.ProjectOnPlane(aFL - sfL, Vector3.up) / dt;
                    var vR = Vector3.ProjectOnPlane(aFR - sfR, Vector3.up) / dt;
                    var vp = vL.sqrMagnitude < vR.sqrMagnitude ? vL : vR;
                    var fpY = vL.sqrMagnitude < vR.sqrMagnitude ? aFL.y : aFR.y;
                    // a foot on the ground neither rises nor falls: a run's swinging foot passing low is not a planted one
                    float vy = Mathf.Abs(vL.sqrMagnitude < vR.sqrMagnitude ? aFL.y - sfL.y : aFR.y - sfR.y) / dt;
                    if (fpY - pos.y < ankle + 0.04f * sc && vy < 0.25f * sc)
                    {
                        float slip = Mathf.Clamp(Vector3.Dot(vp, vel / spd) / spd, -1f, 1f);   // + : foot drifts forward
                        // the stride measured on the body misjudges fast runs by up to half: the trim finds the real
                        // pace within a second and remembers it per clip (learnedStride)
                        // measured only (tests and the log): it read the swinging foot of a run as a slipping one and drove the
                        // legs up to 1.8× too fast. The step rate comes from each clip's own root travel (RootSpeed).
                        strideMul = 1f;
                        if (sfLeadT > 0.5f && lead != null) learnedStride[body + "/" + lead] = strideMul;
                        lastSlip = slip;
                    }
                }
            }
            else if (lead == null) strideMul = Mathf.MoveTowards(strideMul, 1f, dt * 0.8f);
            sfL = aFL; sfR = aFR; sfPos = pos; sfInit = true;
        }
        float lastSlip;

        // ---------------------------------------------------------------- foot-slide probe (tests only)
        /// <summary>Planted-foot slide per body and gait: x = summed m/s, y = samples, z = worst sample.</summary>
        public static readonly Dictionary<string, Vector3> SlideStats = new Dictionary<string, Vector3>();
        /// <summary>Per key: summed body speed, summed gait phase rate, samples (to tell a stride mismatch from a probe error).</summary>
        public static readonly Dictionary<string, Vector3> SlideSpeed = new Dictionary<string, Vector3>();
        public static readonly Dictionary<string, float> SlideSign = new Dictionary<string, float>();   // summed forward drift ratio
        Vector3 prevFL, prevFR, prevPos; bool slideInit, prevLeftDown;
        void ProbeSlide()
        {
            if (!AutoTest.Running || !footL || !footR || dead || oneShot != null) { slideInit = false; return; }
            float dt = Time.deltaTime;
            if (dt <= 1e-4f) return;
            var pos = transform.position;
            float sc = Mathf.Max(0.3f, transform.lossyScale.y);
            float spd = Vector3.ProjectOnPlane(pos - prevPos, Vector3.up).magnitude / dt;
            if (slideInit && moving && spd > 0.3f * sc && spd < 9f * sc)
            {
                // the foot that carries the body is the slower of the two (the other is swinging through); while it is
                // down it should stay where it was put
                var vL = Vector3.ProjectOnPlane(footL.position - prevFL, Vector3.up).magnitude / dt;
                var vR = Vector3.ProjectOnPlane(footR.position - prevFR, Vector3.up).magnitude / dt;
                bool left = vL < vR;
                var f = left ? footL : footR;
                if (dt < 0.06f && f.position.y - pos.y < ankle + 0.06f * sc)
                {
                    float slide = Mathf.Min(vL, vR) / sc;
                    if (slide < 6f)
                    {
                        string key = $"{(mx != null ? mx.slug : "UAL")} {(spd < 2.2f * sc ? "walk" : "run")}";
                        SlideStats.TryGetValue(key, out var st);
                        SlideStats[key] = new Vector3(st.x + slide, st.y + 1, Mathf.Max(st.z, slide));
                        SlideSpeed.TryGetValue(key, out var sp);
                        SlideSpeed[key] = new Vector3(sp.x + spd / sc, sp.y + strideMul, sp.z + 1);
                        SlideSign.TryGetValue(key, out var sg);
                        SlideSign[key] = sg + lastSlip;
                    }
                }
            }
            prevLeftDown = footL.position.y < footR.position.y;
            prevFL = footL.position; prevFR = footR.position; prevPos = pos; slideInit = true;
        }

        Transform upArmL, upArmR;
        /// <summary>Stocky scans: bring the upper arms in toward the body (sideways only, the swing forward and back stays).</summary>
        void ArmsIn()
        {
            float max = mx != null ? mx.armsIn : 0f;
            if (max <= 0f || dead) return;
            if (!upArmL) { upArmL = Bone("upperarm_l"); upArmR = Bone("upperarm_r"); }
            float k = 1f - actWeight * 0.6f;   // big swings keep most of their reach
            foreach (var (ua, lower, sign) in new[] { (upArmL, lowerArmL, 1f), (upArmR, lowerArmR, -1f) })
            {
                if (!ua || !lower) continue;
                var d = transform.InverseTransformDirection(lower.position - ua.position);
                // how far the arm is raised out to the side, seen from the front
                float side = Mathf.Atan2(Mathf.Abs(d.x), Mathf.Max(0.05f, -d.y)) * Mathf.Rad2Deg;
                if (d.x * sign > 0f) continue;   // already across the body
                float a = Mathf.Min(max, side * 0.45f) * k;
                ua.rotation = Quaternion.AngleAxis(a * sign, transform.forward) * ua.rotation;
            }
        }

        void LateUpdate()
        {
            SmoothFacing();
            // keep dashes and lunges in place: the game moves the character, not the clip
            if (rootBone) { var lp = rootBone.localPosition; rootBone.localPosition = new Vector3(rootBind.x, lp.y, rootBind.z); }
            if (ragdolled || TestRaw) return;
            StandOnGround();
            RootMotion();
            if (footL && footR) { aFL = footL.position; aFR = footR.position; }
            TrackTurn();
            HipsWithRun();
            if (mx != null) { FeetPlant(); LegsAlign(); }
            else if (footIK && !dead && Time.deltaTime > 0) FeetOnGround();
            Flinching();
            HitPhysics();
            Lean();
            ArmsIn();
            LookAndAim();
            Eyes();
            Breathe();
            Warning();
            GetUp();
            Trail();
            // a hand holding something closes round it (the captured clips were made with open, empty hands)
            bool relaxed = !moving && oneShot == null && actWeight < 0.2f && baseClip != null && baseClip.StartsWith("MX_UN_Fidget");
            relaxW = Mathf.MoveTowards(relaxW, relaxed ? 1f : 0f, Time.deltaTime * 2.5f);
            if (weaponR && handR) CloseHand(true);
            if (weaponL && handL) CloseHand(false);
            // Weapons: shaft runs across the fist from the pinky to the index knuckle, fingers point forward.
            if (weaponR && handR)
            {
                Knuckles(handR, indexR, pinkyR, middleR, lowerArmR, out var i, out var p, out var mid);
                Grip(weaponR, handR, i, p, mid, weaponRName);
            }
            if (weaponL && handL)
            {
                Knuckles(handL, indexL, pinkyL, middleL, lowerArmL, out var i, out var p, out var mid);
                if (weaponLName.Contains("shield"))
                {
                    Shield(i, p, mid);
                    // pushed off the chest: place it again on the moved hand
                    if (ShieldClear()) { Knuckles(handL, indexL, pinkyL, middleL, lowerArmL, out i, out p, out mid); Shield(i, p, mid); }
                }
                else if (weaponLName.Contains("Lantern")) { weaponL.position = handL.position - Vector3.up * 0.4f * transform.lossyScale.y; weaponL.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); }
                else Grip(weaponL, handL, i, p, mid, weaponLName);
            }
            OffHand();
            BowString();
            StrideFeedback();
            ProbeSlide();
        }

        /// <summary>
        /// Index and pinky knuckles and the middle finger of a hand: the finger bones where the body has them,
        /// made up from the forearm where it doesn't (some scanned monsters have mitten hands).
        /// </summary>
        void Knuckles(Transform hand, Transform index, Transform pinky, Transform middle, Transform forearm, out Vector3 idx, out Vector3 pk, out Vector3 mid)
        {
            float sc = transform.lossyScale.y;
            var dir = forearm ? (hand.position - forearm.position).normalized : -transform.up;
            mid = middle && middle != hand ? middle.position : index ? index.position : hand.position + dir * 0.09f * sc;
            var fingers = mid - hand.position;
            fingers = fingers.sqrMagnitude > 1e-6f ? fingers.normalized : dir;
            if (index && pinky && index != pinky) { idx = index.position; pk = pinky.position; return; }
            // mitten hands (a thumb and one finger): the knuckle line runs toward the thumb side of the hand, so the
            // weapon turns with the hand; only a hand with no thumb either falls back to the body's facing
            var thumb = Bone(hand == handR ? "thumb_01_r" : "thumb_01_l");
            var across = thumb && thumb != hand ? Vector3.ProjectOnPlane(thumb.position - hand.position, fingers) : Vector3.zero;
            if (across.sqrMagnitude < 1e-6f) across = Vector3.ProjectOnPlane(transform.forward, fingers);
            across = across.sqrMagnitude > 1e-6f ? across.normalized : transform.forward;
            idx = index ? index.position : mid + across * 0.04f * sc;
            pk = mid - across * 0.04f * sc;
        }

        public static int logged;

        Transform[][] fingerChains;   // [0..4] right index, middle, ring, little, thumb; [5..9] the same on the left

        void FindFingers()
        {
            fingerChains = new Transform[10][];
            if (!animator || !animator.isHuman) return;
            var b = new[]
            {
                (HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal),
                (HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal),
                (HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal),
                (HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal),
                (HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal),
                (HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal),
                (HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal),
                (HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal),
                (HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal),
                (HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal),
            };
            for (int i = 0; i < 10; i++)
            {
                var c = new[] { animator.GetBoneTransform(b[i].Item1), animator.GetBoneTransform(b[i].Item2), animator.GetBoneTransform(b[i].Item3) };
                fingerChains[i] = c[0] && c[1] ? c : null;
            }
        }

        static readonly float[] Curl = { 62f, 78f, 50f }, ThumbCurl = { 18f, 30f, 25f };

        /// <summary>Close the fingers of one hand round what it holds: each joint turns toward the palm.</summary>
        void CloseHand(bool right)
        {
            if (fingerChains == null) FindFingers();
            var hand = right ? handR : handL;
            var idxC = fingerChains[right ? 0 : 5]; var pkC = fingerChains[right ? 3 : 8]; var midC = fingerChains[right ? 1 : 6];
            if (!hand || idxC == null || pkC == null || midC == null) return;   // mitten hands: nothing to close
            var across = (idxC[0].position - pkC[0].position).normalized;
            var fingers = (midC[0].position - hand.position).normalized;
            var palm = Vector3.Cross(fingers, across).normalized * (right ? 1f : -1f);
            for (int f = 0; f < 5; f++)
            {
                var c = fingerChains[(right ? 0 : 5) + f];
                if (c == null) continue;
                var ang = f == 4 ? ThumbCurl : Curl;
                for (int j = 0; j < 3; j++)
                {
                    if (!c[j]) continue;
                    var next = j < 2 && c[j + 1] ? c[j + 1].position : c[j].position + (c[j].position - c[Mathf.Max(0, j - 1)].position);
                    var dir = next - c[j].position;
                    if (dir.sqrMagnitude < 1e-8f) continue;
                    var axis = Vector3.Cross(dir.normalized, palm);
                    if (axis.sqrMagnitude < 1e-6f) continue;
                    c[j].rotation = Quaternion.AngleAxis(ang[j], axis.normalized) * c[j].rotation;
                }
            }
        }

        float relaxW;   // 1 while standing about in a relaxed idle (weapons carried loosely, tipped down)

        /// <summary>Angle between the right-hand weapon's shaft and the forearm (a fist grip holds it near 90°), -1 if none.</summary>
        public float GripAngle() => weaponR && handR && lowerArmR && weaponRName != null && !weaponRName.Contains("shield")
            ? Vector3.Angle(weaponR.up, handR.position - lowerArmR.position) : -1f;

        void Grip(Transform w, Transform hand, Vector3 index, Vector3 pinky, Vector3 middle, string name)
        {
            // the shaft leaves the fist on the thumb/index side; the head faces where the knuckles point
            var across = (index - pinky).normalized;
            var fingers = (middle - hand.position).normalized;
            // held in the fist: the shaft runs along the knuckle line, tipped a little back toward the wrist (as a
            // real hammer grip carries the head above the fist), and turns with the hand: nothing world-relative
            bool right = hand == handR;
            var palm = Vector3.Cross(fingers, across).normalized * (right ? 1f : -1f);
            var shaft = (across - fingers * 0.3f).normalized;
            // standing relaxed, the weight of the head tips the weapon down: a loose carry, not a pointer
            // (the pose test saw the idles' wrists throw the mace and the axe out behind the body): carried at the
            // side, head forward and down, the way a tired soldier holds a hammer
            if (relaxW > 0.01f)
            {
                var carry = (Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * 0.8f + Vector3.down * 0.6f + transform.right * (right ? 0.12f : -0.12f)).normalized;
                shaft = Vector3.Slerp(shaft, carry, relaxW);
            }
            // a fist holds the shaft across it: never folded along the forearm (a cocked wrist reaches ~35°;
            // a loose carry stays at 45°+), whatever the captured wrist does
            var lower = right ? lowerArmR : lowerArmL;
            if (lower)
            {
                var fore = (hand.position - lower.position).normalized;
                float min = Mathf.Lerp(35f, 45f, relaxW), ang = Vector3.Angle(shaft, fore);
                if (ang < min) shaft = Vector3.RotateTowards(shaft, Vector3.ProjectOnPlane(shaft, fore).normalized, (min - ang) * Mathf.Deg2Rad, 0f);
            }
            var fwd = Vector3.ProjectOnPlane(fingers, shaft);
            if (fwd.sqrMagnitude < 1e-6f) fwd = transform.forward;
            w.rotation = Quaternion.LookRotation(fwd, shaft);
            w.position = Vector3.Lerp(hand.position, middle, 0.8f) + palm * 0.025f * transform.lossyScale.y;
            if (logged < 2 && Time.frameCount > 30)
            {
                logged++;
                var L = transform;
                Debug.Log($"[Rig] {name} hand frame (body local): across {L.InverseTransformDirection(across)}, fingers {L.InverseTransformDirection(fingers)}, hand {L.InverseTransformPoint(hand.position)}");
            }
        }

        void Shield(Vector3 index, Vector3 pinky, Vector3 middle)
        {
            var across = (index - pinky).normalized;
            var fingers = (middle - handL.position).normalized;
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

        readonly Dictionary<Renderer, Material[]> weaponBase = new Dictionary<Renderer, Material[]>();
        /// <summary>Cosmetic weapon finish: 1 gilded, 7 bone (the element finishes glow through ApplyGear).</summary>
        public void WeaponFinish(int finish)
        {
            if (!weaponR) return;
            string m = finish == 1 ? "C_Gold" : finish == 7 ? "C_Bone" : null;
            foreach (var r in weaponR.GetComponentsInChildren<Renderer>())
            {
                if (r is TrailRenderer || r is ParticleSystemRenderer || r.name.Contains("Capsule")) continue;
                if (!weaponBase.ContainsKey(r)) weaponBase[r] = r.sharedMaterials;
                if (m == null) { r.sharedMaterials = weaponBase[r]; continue; }
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = Art.Mat(m);
                r.sharedMaterials = mats;
            }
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
                    if (w.W == WMod.Venom)
                    {
                        // venom drips off the blade
                        var drip = Fx.Embers(holder, at, 0.04f * r, col);
                        var dm = drip.main; dm.gravityModifier = 0.9f; dm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.03f);
                        var de = drip.emission; de.rateOverTime = 10;
                        gearFx.Add(drip.gameObject);
                    }
                    var l = new GameObject("WeaponGlow").AddComponent<Light>();
                    l.transform.SetParent(holder, false);
                    l.transform.localPosition = at;
                    l.type = LightType.Point; l.color = col; l.range = 2.5f + r; l.intensity = 0.8f + 0.4f * (int)w.rarity; l.shadows = LightShadows.None;
                    gearFx.Add(l.gameObject);
                }
            }

            if (mx != null) GearOnScan(a);
            // armour: remember the kit's own materials once, then re-skin
            foreach (var rr in model.GetComponentsInChildren<Renderer>())
                if (rr.name.StartsWith("armor ") && !armourBase.ContainsKey(rr)) armourBase[rr] = rr.sharedMaterial;
            string skin = !a.valid ? null : a.A switch
            {
                AMod.Gilded => "C_Gold", AMod.Shadow => "C_Shadow", AMod.Warded => "C_Warded", AMod.Bone => "C_Bone", AMod.Molten => "C_Rust", AMod.Frostforged => "C_Warded", _ => null,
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
                var spine = Bone("spine_03");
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
            DestroyContact();
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
