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
        AnimationMixerPlayable mixer;
        readonly Dictionary<string, int> inputs = new Dictionary<string, int>();
        readonly List<float> weights = new List<float>();
        readonly List<AnimationClipPlayable> players = new List<AnimationClipPlayable>();
        string baseClip, oneShot;
        float oneShotEnd, fade = 0.12f;
        Transform weaponR, weaponL;
        string weaponRName, weaponLName;
        Renderer[] renderers;
        float flashT;
        MaterialPropertyBlock mpb;
        public float height = 1.8f;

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
            var m = Art.Character();
            model = m.transform;
            model.SetParent(transform, false);
            model.localRotation = Quaternion.Euler(0, 180, 0); // UAL faces -Z
            animator = m.GetComponent<Animator>() ?? m.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            renderers = m.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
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
            Armor.Dress(transform, model, Armor.For(mat), scale);
            renderers = model.GetComponentsInChildren<Renderer>();

            graph = PlayableGraph.Create("rig");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, 0);
            var output = AnimationPlayableOutput.Create(graph, "anim", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
            Loop("Idle_Loop");

            weaponRName = wR; weaponLName = wL;
            float ws = scale;
            if (wR != null && handR) weaponR = Art.Weapon(wR, (wR.Contains("dagger") ? 0.4f : wR.Contains("axe") ? 0.8f : 0.78f) * ws, transform, wR.Contains("dagger") ? Art.Grip.Blade : Art.Grip.Haft);
            if (wL != null && handL)
            {
                if (wL.Contains("Lantern")) weaponL = Art.Prop(wL, 0.42f * ws, transform, Vector3.zero).transform;
                else weaponL = Art.Weapon(wL, (wL.Contains("shield") ? 1.0f : 0.4f) * ws, transform, wL.Contains("shield") ? Art.Grip.Shield : wL.Contains("dagger") ? Art.Grip.Blade : Art.Grip.Haft);
            }
            mpb = new MaterialPropertyBlock();
        }

        int Input(string clip)
        {
            if (inputs.TryGetValue(clip, out int i)) return i;
            var c = Art.Clip(clip);
            if (c == null) { if (clip != "Idle_Loop") return Input("Idle_Loop"); return -1; }
            var p = AnimationClipPlayable.Create(graph, c);
            p.SetApplyFootIK(false);
            i = mixer.GetInputCount();
            mixer.SetInputCount(i + 1);
            graph.Connect(p, 0, mixer, i);
            mixer.SetInputWeight(i, 0);
            inputs[clip] = i;
            weights.Add(0);
            players.Add(p);
            return i;
        }

        /// <summary>Set the looping base animation (idle, run...).</summary>
        public void Loop(string clip, float speed = 1f)
        {
            int i = Input(clip);
            if (i < 0) return;
            players[i].SetSpeed(speed);
            if (baseClip == clip) return;
            baseClip = clip;
        }

        /// <summary>Play an action once over the base, then fade back.</summary>
        public void Play(string clip, float speed = 1f, float fadeTime = 0.08f)
        {
            int i = Input(clip);
            if (i < 0) return;
            var p = players[i];
            p.SetTime(0); p.SetTime(0);
            p.SetSpeed(speed);
            oneShot = clip;
            fade = fadeTime;
            var c = p.GetAnimationClip();
            oneShotEnd = Time.time + (c.length / Mathf.Max(0.05f, speed)) * 0.92f;
        }

        /// <summary>Hold an action pose (down / dead) until Clear.</summary>
        public void Hold(string clip)
        {
            Play(clip, 1f, 0.15f);
            oneShotEnd = float.MaxValue;
        }

        public void Clear() { oneShot = null; }

        public void Flash() { flashT = 0.12f; }

        void Update()
        {
            if (oneShot != null && Time.time > oneShotEnd)
            {
                if (oneShotEnd != float.MaxValue) oneShot = null;
            }
            if (oneShot != null && oneShotEnd == float.MaxValue)
            {
                // freeze held pose at the end
                int hi = inputs[oneShot];
                var c = players[hi].GetAnimationClip();
                if (players[hi].GetTime() >= c.length * 0.98f) players[hi].SetSpeed(0);
            }
            string active = oneShot ?? baseClip;
            float rate = Time.deltaTime / Mathf.Max(0.01f, fade);
            float total = 0;
            foreach (var kv in inputs)
            {
                int i = kv.Value;
                float target = kv.Key == active ? 1 : 0;
                weights[i] = Mathf.MoveTowards(weights[i], target, rate);
                total += weights[i];
            }
            foreach (var kv in inputs)
            {
                int i = kv.Value;
                mixer.SetInputWeight(i, total > 0 ? weights[i] / total : 0);
            }

            if (flashT > 0)
            {
                flashT -= Time.deltaTime;
                Tint(flashT > 0 ? new Color(1f, 0.45f, 0.38f) : (Color?)null, 0.3f);
            }
        }

        void LateUpdate()
        {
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

        /// <summary>Blend every material's colour toward c (null = back to normal) with property blocks.</summary>
        void Tint(Color? c, float k)
        {
            if (c == null && ghost) { c = new Color(0.05f, 0.05f, 0.08f); k = 0.75f; }
            foreach (var r in renderers)
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (c == null) { r.SetPropertyBlock(null, i); continue; }
                    mpb.Clear();
                    var b = ms[i] ? ms[i].color : Color.white;
                    mpb.SetColor("_Color", Color.Lerp(b, c.Value, k));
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
