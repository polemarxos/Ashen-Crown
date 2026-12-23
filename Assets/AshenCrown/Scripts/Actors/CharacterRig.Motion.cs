using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.Playables;

namespace AshenCrown
{
    /// <summary>
    /// Motion that sits on top of the captured clips on scanned (Mixamo) bodies:
    /// the clips' own root travel added back to one-shots (steps in a swing, the arc of a leap, a fall),
    /// planted and locked feet on uneven ground, the free hand on a two-handed weapon, the shield kept off
    /// the body, and blows that spring through the struck part of the body.
    /// </summary>
    public partial class CharacterRig
    {
        /// <summary>The one-shot playing now (tests).</summary>
        public string CurrentAction => oneShot;

        // ------------------------------------------------------------ root motion of one-shot clips

        string rmClip; int rmIdx = -1; float rmLastU, rmLimit, rmScale = 1f, rmPeak;
        Vector3 rmStart, rmF, rmR, rmOff, rmLastSim;
        Vector2 rmU0; Vector2[] rmCurve;
        byte rmKind;            // 0 a step that comes back · 1 a leap · 2 a fall · 3 travel the game may move itself
        bool rmSimMoves, rmLeapNext, rmLeap;

        /// <summary>The next one-shot is a leap the game will land (it puts the body down where the leap ends).</summary>
        public void ExpectLeap() => rmLeapNext = true;

        /// <summary>
        /// The clips play in place (the game moves the character). Here the hips get back the travel the clip had:
        /// a swing's step in and back, a stagger, a fall, a leap's arc. Whatever the game itself moved the
        /// character during the clip is taken off, so nothing travels twice.
        /// </summary>
        void RootMotion()
        {
            if (mx == null || !pelvis) return;
            float dt = Time.deltaTime;
            Vector3 want = Vector3.zero;
            bool active = false;
            if (oneShot != null && oneShotFull && oneShotIdx >= 0 && oneShotIdx < actMix.players.Count
                && !FootworkCurves.Curves.ContainsKey(oneShot)   // the hero itself travels these (Hero.StepFootwork)
                && MixamoRoot.Curves.TryGetValue(oneShot, out var curve))
            {
                var pl = actMix.players[oneShotIdx];
                var clip = pl.GetAnimationClip();
                float u = clip && clip.length > 0.01f ? Mathf.Clamp01((float)(pl.GetTime() / clip.length)) : 0f;
                if (oneShot != rmClip || oneShotIdx != rmIdx || curve != rmCurve || u < rmLastU - 0.25f) BeginRoot(curve, u);
                rmLastU = u;
                active = true;
                float h = Mathf.Max(0.3f, height / 1.8f);
                var c = MixamoRoot.At(curve, u) - rmU0;
                var clipD = (rmR * c.x + rmF * c.y) * h * rmScale;
                var sim = transform.position - rmStart; sim.y = 0;
                // a teleport of the game's own (blink, respawn) that isn't the leap's landing: start over from here
                if ((sim - rmLastSim).sqrMagnitude > 9f * h * h && rmKind != 1) { rmStart += sim - rmLastSim; sim = rmLastSim; }
                rmLastSim = sim;
                if (sim.magnitude > 0.35f * h) rmSimMoves = true;
                switch (rmKind)
                {
                    case 0: want = clipD; break;                       // swings: step in, step back
                    // leaps the game lands: the whole arc, then the landing it puts down; leaps used as a lunge in
                    // place: only the start of the spring (it must come back under the body after)
                    case 1: want = rmLeap || rmSimMoves ? clipD - sim : Vector3.ClampMagnitude(clipD, 0.6f * h); break;
                    case 2: want = clipD; break;                       // falls: where the body comes to rest
                    default: want = rmSimMoves ? Vector3.zero : clipD; break;   // staggers; rolls and dashes the game moves
                }
                want = Vector3.ClampMagnitude(want, rmLimit * h) * Mathf.Clamp01(actWeight);
            }
            else rmClip = null;
            // follow the clip closely while it plays; settle back under the body (hidden in the blend) after
            float rate = active ? 16f : 4.5f;
            rmOff = Vector3.Lerp(rmOff, want, 1f - Mathf.Exp(-rate * dt));
            if (rmOff.sqrMagnitude > 1e-6f) pelvis.position += rmOff;
            if (AutoTest.Running && active)
            {
                float m = rmOff.magnitude / Mathf.Max(0.3f, height / 1.8f);
                RootStats.TryGetValue(oneShot, out var st);
                RootStats[oneShot] = new Vector2(Mathf.Max(st.x, m), rmKind);
            }
        }
        /// <summary>Tests: the furthest each one-shot carried the hips (m at 1.8 m tall) and its kind.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, Vector2> RootStats = new System.Collections.Generic.Dictionary<string, Vector2>();
        public static int TwoHandFrames, TwoHandHeld, LandedLeaps;

        void BeginRoot(Vector2[] curve, float u)
        {
            rmCurve = curve; rmClip = oneShot; rmIdx = oneShotIdx; rmLastU = u;
            rmU0 = MixamoRoot.At(curve, u);
            rmStart = transform.position; rmLastSim = Vector3.zero; rmSimMoves = false;
            rmLeap = rmLeapNext; rmLeapNext = false;
            if (rmLeap) LandedLeaps++;
            if (rmLeap && AutoTest.Running) Debug.Log($"[Rig] landed leap {oneShot} on {(mx != null ? mx.slug : name)}");
            var f = model ? model.forward : transform.forward; f.y = 0;
            rmF = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            rmR = Vector3.Cross(Vector3.up, rmF);
            var end = curve[curve.Length - 1] - rmU0;
            rmPeak = 0f; foreach (var p in curve) rmPeak = Mathf.Max(rmPeak, (p - rmU0).magnitude);
            string n = oneShot;
            rmScale = 1f;
            if (n.Contains("Leap") || n.Contains("JumpAtk") || n.Contains("JumpAttack")) { rmKind = 1; rmLimit = rmPeak + 0.3f; }
            else if (n.Contains("Death") || n.Contains("Dying")) { rmKind = 2; rmLimit = 2.5f; }
            else if (end.magnitude < 0.3f) { rmKind = 0; rmLimit = 1.3f; }
            else
            {
                // a stagger the game doesn't move: a short, real step back (not the clip's full two metres, which
                // would have to slide home again)
                rmKind = 3; rmScale = Mathf.Min(1f, 0.4f / end.magnitude); rmLimit = 0.45f;
            }
        }

        /// <summary>More telemetry for the in-game recorder: moving, the one-shot playing, how far the body was lowered to the ground.</summary>
        public string TelemetryExtra() => FormattableString.Invariant($"{(moving ? 1 : 0)},{(oneShot ?? "-").Replace(',', ' ')},{groundGap:0.000}");

        /// <summary>Animation debug log, the whole picture: the three strongest base clips (name:weight:cycle),
        /// the action (clip, layer weight, cycle, legs, upper-only), facing (body yaw, model yaw, turn rate, turning),
        /// lean, hip drop, ground lowering, root-motion offset, head turn from the body, weapon grip angle.</summary>
        public string TelemetryFull()
        {
            var top = new List<(float w, string s)>();
            for (int i = 0; i < baseMix.weights.Count; i++)
                if (baseMix.weights[i] > 0.02f)
                {
                    var pl = baseMix.players[i]; var c = pl.IsValid() ? pl.GetAnimationClip() : null;
                    float cyc = c && c.length > 0 ? (float)(pl.GetTime() % c.length) / c.length : 0f;
                    top.Add((baseMix.weights[i], FormattableString.Invariant($"{baseMix.clipOf[i]}:{baseMix.weights[i]:0.00}:{cyc:0.00}")));
                }
            top.Sort((a, b) => b.w.CompareTo(a.w));
            string B(int k) => k < top.Count ? top[k].s : "-";
            float actCyc = 0f;
            if (oneShot != null && oneShotIdx >= 0 && oneShotIdx < actMix.players.Count && actMix.players[oneShotIdx].IsValid())
            {
                var c = actMix.players[oneShotIdx].GetAnimationClip();
                if (c && c.length > 0) actCyc = (float)actMix.players[oneShotIdx].GetTime() / c.length;
            }
            float headTurn = head ? Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.ProjectOnPlane(head.forward, Vector3.up), Vector3.up) : 0f;
            float modelYaw = model ? Mathf.DeltaAngle(transform.eulerAngles.y, model.eulerAngles.y) : 0f;
            return FormattableString.Invariant(
                $"{B(0)},{B(1)},{B(2)},{(oneShot ?? "-").Replace(',', ' ')},{actWeight:0.00},{actCyc:0.00},{legs:0.00},{upperOnly:0.00},") +
                FormattableString.Invariant($"{transform.eulerAngles.y:0.0},{modelYaw:0.0},{yawRate:0},{turning},{leanFwd:0.0},{leanSide:0.0},{hipOff:0.000},{groundGap:0.000},{rmOff.magnitude:0.000},{headTurn:0},{GripAngle():0},{(moving ? 1 : 0)},{(dead ? 1 : 0)},{style},{(mx != null ? mx.slug : "ual")}");
        }

        /// <summary>Animation debug log: which body this is.</summary>
        public string Describe() => FormattableString.Invariant(
            $"scan {(mx != null ? mx.slug : "none (UAL/Quaternius)")}, style {style ?? "-"}, ankle {ankle:0.000}, scale {transform.lossyScale.y:0.00}, height {height:0.00}, female {Female}, armsIn {(mx != null ? mx.armsIn : 0f):0}");

        Mesh telBake; SkinnedMeshRenderer[] telSmr;
        /// <summary>Test telemetry: the lowest point of the skinned mesh near each foot (world y), from the posed mesh itself.</summary>
        public string MeshSoles()
        {
            if (telSmr == null) telSmr = GetComponentsInChildren<SkinnedMeshRenderer>();
            if (!telBake) telBake = new Mesh();
            float l = float.PositiveInfinity, r = float.PositiveInfinity;
            var fl = footL ? footL.position : transform.position; var fr = footR ? footR.position : transform.position;
            var verts = new List<Vector3>();
            foreach (var smr in telSmr)
            {
                if (!smr || !smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                smr.BakeMesh(telBake, false);
                telBake.GetVertices(verts);
                var m = smr.transform.localToWorldMatrix;
                foreach (var v in verts)
                {
                    var w = m.MultiplyPoint3x4(v);
                    if (w.y > fl.y + 0.03f && w.y > fr.y + 0.03f) continue;
                    if (w.y < Mathf.Min(fl.y, fr.y) - 0.3f) continue;   // stray vertices (unweighted, masked) far under the body
                    float dl = new Vector2(w.x - fl.x, w.z - fl.z).sqrMagnitude, dr = new Vector2(w.x - fr.x, w.z - fr.z).sqrMagnitude;
                    if (dl < 0.04f && dl <= dr) l = Mathf.Min(l, w.y);
                    else if (dr < 0.04f) r = Mathf.Min(r, w.y);
                }
            }
            return FormattableString.Invariant($"{(float.IsInfinity(l) ? float.NaN : l):0.000},{(float.IsInfinity(r) ? float.NaN : r):0.000}");
        }

        /// <summary>Test: the leading clip's step numbers (its own speed on this body, the body scale, the step rate it plays at).</summary>
        public string GaitDebug()
        {
            string lead = null; float lw = 0f;
            for (int i = 0; i < baseMix.weights.Count; i++)
                if (baseMix.weights[i] > lw) { lw = baseMix.weights[i]; lead = baseMix.clipOf[i]; }
            if (lead == null) return "-";
            var info = ClipInfo.Get(lead);
            return FormattableString.Invariant($"gs {GaitSpeed(lead):0.00} data {info.speed:0.00} scale {transform.lossyScale.y * sizeMul:0.00} hs {(animator ? animator.humanScale : 0):0.00} rate x{phaseRate * info.length:0.00} len {info.length:0.00}");
        }

        /// <summary>Test telemetry, one CSV row: the leading base clip and its weight, the step rate, stride trim, hip drop,
        /// each foot (world x,y,z, ground y under it, knee angle) and the pre-IK feet.</summary>
        public string Telemetry()
        {
            string lead = "-"; float lw = 0f;
            for (int i = 0; i < baseMix.weights.Count; i++)
                if (baseMix.weights[i] > lw) { lw = baseMix.weights[i]; lead = baseMix.clipOf[i] ?? "?"; }
            string Foot(Transform th, Transform ca, Transform fo, Vector3 pre)
            {
                if (!fo) return "0,0,0,0,0,0,0,0";
                var p = fo.position; float gy = float.NaN;
                if (Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out var h, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) gy = h.point.y;
                float knee = Vector3.Angle(ca.position - th.position, fo.position - ca.position);
                return FormattableString.Invariant($"{p.x:0.000},{p.y:0.000},{p.z:0.000},{gy:0.000},{knee:0.0},{pre.x:0.000},{pre.y:0.000},{pre.z:0.000}");
            }
            return FormattableString.Invariant($"{lead},{lw:0.00},{phaseRate:0.000},{strideMul:0.000},{hipOff:0.000},{ankle:0.000},{transform.position.y:0.000},")
                + Foot(thighL, calfL, footL, aFL) + "," + Foot(thighR, calfR, footR, aFR);
        }

        // ------------------------------------------------------------ the body on the ground

        float groundGap; int hasCC = -1;
        /// <summary>
        /// A character controller keeps its capsule a skin's width (8 cm) off the ground, and on a slope the
        /// capsule's lowest point is beside its centre, so a body drawn at the controller's position hovers. The
        /// rig lowers itself onto the ground actually under it (never more than 15 cm; bodies without a controller are also lifted up to 25 cm out of a hill).
        /// </summary>
        // a soft dark patch on the ground under the body: the overcast areas give characters almost no sun shadow,
        // and without one a body looks as if it floats however its feet are placed
        Transform contact; Material contactMat; static Texture2D contactTex;
        void ContactShadow(bool onGround, RaycastHit hit)
        {
            if (dead || ragdolled || !onGround || Quality.preset == 0) { if (contact) contact.gameObject.SetActive(false); return; }
            if (!contact)
            {
                var baseMat = Art.Mat("Base_Decal");
                if (!baseMat || !baseMat.shader || !baseMat.shader.isSupported) return;
                if (!contactTex)
                {
                    const int N = 64;
                    contactTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    var px = new Color32[N * N];
                    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float d = new Vector2(x - N / 2 + 0.5f, y - N / 2 + 0.5f).magnitude / (N / 2f);
                        float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                    contactTex.SetPixels32(px); contactTex.Apply(false, true);
                }
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(go.GetComponent<Collider>());
                go.name = "ContactShadow";
                contactMat = new Material(baseMat) { mainTexture = contactTex };
                contactMat.SetColor("_Color", new Color(0f, 0f, 0f, 0.5f));
                contactMat.SetFloat("_Smooth", 0f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = contactMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                contact = go.transform;
            }
            contact.gameObject.SetActive(true);
            float sc = Mathf.Max(0.3f, transform.lossyScale.y);
            contact.position = hit.point + hit.normal * 0.015f;
            contact.rotation = Quaternion.LookRotation(-hit.normal, transform.forward);
            float size = 1.15f * sc * height / 1.8f;
            contact.localScale = new Vector3(size * 0.8f, size, 1f);
        }

        void DestroyContact() { if (contact) Destroy(contact.gameObject); if (contactMat) Destroy(contactMat); }

        void StandOnGround()
        {
            var par = transform.parent;
            if (!par || dead) { if (contact) contact.gameObject.SetActive(false); return; }
            float want = 0f;
            var o = par.position;
            bool onGround = Physics.Raycast(o + Vector3.up * 0.5f, Vector3.down, out var hit, 0.8f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            ContactShadow(onGround, hit);
            if (onGround)
                // bodies without a controller (enemies placed by the host) may also stand a little low on a hill: lift them
                want = Mathf.Clamp(o.y - hit.point.y, (hasCC < 0 ? (hasCC = par.GetComponent<CharacterController>() ? 1 : 0) : hasCC) == 1 ? 0f : -0.25f, 0.15f);
            float dt = Time.deltaTime;
            groundGap = dt > 0f ? Mathf.Lerp(groundGap, want, 1f - Mathf.Exp(-20f * dt)) : want;
            var lp = transform.localPosition;
            transform.localPosition = new Vector3(lp.x, -groundGap, lp.z);
        }

        // ------------------------------------------------------------ planted feet

        struct FootLock { public bool down; public Vector3 at; public float w, raise; }
        FootLock flL, flR;
        float hipOff;
        Vector3 aFL, aFR;   // the feet where the clip put them (before any IK): what stride feedback measures

        /// <summary>
        /// Scanned bodies: each foot stands on the ground under it (steps, rubble, slopes), the hips drop when a
        /// foot must reach down, and a planted foot stays where it was put for the few centimetres a blended gait
        /// would otherwise skate. All of it eased, so knees never twitch from frame to frame.
        /// </summary>
        void FeetPlant()
        {
            if (!thighL || !calfL || !footL || !thighR || !calfR || !footR || !pelvis || dead) { hipOff = 0f; return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            // On the move the captured feet are left exactly as captured. The player's log showed this IK shifting the
            // moving feet 4-10 cm sideways/back in half of all frames (the lock holding a foot, then letting go): that was
            // the "feet doing something weird". The body stands on the ground under it (StandOnGround), so the mocap
            // feet land where they should; the IK only settles the feet of a body standing still (steps, slopes).
            if (moving || oneShot != null)
            {
                flL.w = flR.w = 0f; flL.down = flR.down = false; flL.raise = flR.raise = 0f;
                hipOff = Mathf.MoveTowards(hipOff, 0f, dt * 0.5f);
                if (hipOff < -0.002f) pelvis.position += Vector3.up * hipOff;
                return;
            }
            float sc = Mathf.Max(0.3f, transform.lossyScale.y), rootY = transform.position.y;
            bool lockOK = moving && locoActive && oneShot == null;
            var tL = Plant(ref flL, footL, rootY, sc, dt, lockOK, out var nL);
            var tR = Plant(ref flR, footR, rootY, sc, dt, lockOK, out var nR);
            float drop = Mathf.Min(0f, Mathf.Min(tL.y - footL.position.y, tR.y - footR.position.y));
            hipOff = Mathf.Lerp(hipOff, drop < -0.025f * sc ? Mathf.Max(drop, -0.06f * sc) : 0f, 1f - Mathf.Exp(-8f * dt));
            if (hipOff < -0.002f * sc) pelvis.position += Vector3.up * hipOff;
            LegTo(thighL, calfL, footL, tL, nL, true);
            LegTo(thighR, calfR, footR, tR, nR, true);
        }

        Vector3 Plant(ref FootLock f, Transform foot, float rootY, float sc, float dt, bool lockOK, out Vector3 n)
        {
            var p = foot.position;
            n = Vector3.up;
            float lift = p.y - rootY - ankle;
            float g = 0f;
            if (lift < 0.25f * sc && Physics.Raycast(new Vector3(p.x, rootY + 0.6f * sc, p.z), Vector3.down, out var hit, 1.2f * sc, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                g = hit.point.y - rootY;
                // a foot only reaches down a few centimetres (the body already stands on the ground); reaching
                // further straightened the legs into stilts on bumpy ground
                g = Mathf.Clamp(g, -0.06f * sc, 0.3f * sc);
                if (Mathf.Abs(g) < 0.02f * sc) g = 0f;
                n = hit.normal;
            }
            // the swing foot follows the clip; the lower it is, the more it meets the ground
            float k = 1f - Mathf.InverseLerp(0.06f * sc, 0.2f * sc, lift);
            f.raise = Mathf.Lerp(f.raise, g * k, 1f - Mathf.Exp(-14f * dt));
            bool down = lift < 0.04f * sc;
            if (down && !f.down) f.at = p;
            f.down = down;
            float wantW = down && lockOK ? 1f : 0f;
            f.w = Mathf.MoveTowards(f.w, wantW, dt * (wantW > f.w ? 12f : 6f));
            var t = p;
            if (f.w > 0.001f)
            {
                var off = f.at - p; off.y = 0f;
                // more than a few centimetres is a stride the gait must fix (StrideFeedback), not the IK
                if (off.magnitude > 0.08f * sc) f.at = p - Vector3.ClampMagnitude(-off, 0.08f * sc);
                t += Vector3.ClampMagnitude(off, 0.06f * sc) * f.w;
            }
            t.y += f.raise;
            n = Vector3.Slerp(Vector3.up, n, k);
            return t;
        }

        /// <summary>Two-bone limb solve: c (foot / hand) to `target`, bending in the plane the clip already bends in.</summary>
        void LegTo(Transform a, Transform b, Transform c, Vector3 target, Vector3 normal, bool tiltEnd)
        {
            if ((target - c.position).sqrMagnitude < 9e-6f && normal.y > 0.995f) return;
            var endRot = c.rotation;
            float lab = (b.position - a.position).magnitude, lcb = (c.position - b.position).magnitude;
            float lat = Mathf.Clamp((target - a.position).magnitude, 0.01f, lab + lcb - 0.001f);
            var ac = (c.position - a.position).normalized; var ab = (b.position - a.position).normalized;
            var ba = (a.position - b.position).normalized; var bc = (c.position - b.position).normalized;
            float acab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, ab), -1, 1));
            float babc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ba, bc), -1, 1));
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2 * lab * lat), -1, 1));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2 * lab * lcb), -1, 1));
            var axis0 = Vector3.Cross(ac, ab);
            if (axis0.sqrMagnitude < 1e-6f) axis0 = Vector3.Cross(ac, transform.forward);
            axis0.Normalize();
            var at = (target - a.position).normalized;
            var axis1 = Vector3.Cross(ac, at);
            float acat0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(ac, at), -1, 1));
            a.rotation = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, axis0) * a.rotation;
            b.rotation = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, axis0) * b.rotation;
            if (axis1.sqrMagnitude > 1e-8f) a.rotation = Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, axis1.normalized) * a.rotation;
            c.rotation = tiltEnd ? Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.8f)) * endRot : endRot;
        }

        // ------------------------------------------------------------ the free hand on a two-handed weapon

        float twoW;
        public float TwoHandW => twoW;   // tests: how firmly the left hand holds the shaft

        /// <summary>
        /// Two-handed clips bring the left hand to the shaft but never exactly onto it (the captured actor held
        /// a different stick). When the clip's left hand is already near the shaft, it is put on it and closed.
        /// </summary>
        void OffHand()
        {
            if (!weaponR || !handL || weaponL || !lowerArmL || dead) { twoW = 0f; return; }
            if (!upArmL) { upArmL = Bone("upperarm_l"); upArmR = Bone("upperarm_r"); }
            if (!upArmL) return;
            float sc = Mathf.Max(0.3f, transform.lossyScale.y);
            if (weaponLen < 0.75f * sc || weaponRName == null || weaponRName.Contains("bow") || weaponRName.Contains("Bow")) { twoW = 0f; return; }
            var shaft = weaponR.up;
            // the free hand goes on the shaft on whichever side of the fist it is already reaching for
            var a = weaponR.position - shaft * 0.2f * sc;
            var b = weaponR.position + shaft * 0.2f * sc;
            var hp = handL.position;
            var grip = (hp - a).sqrMagnitude < (hp - b).sqrMagnitude ? a : b;
            float d = (hp - grip).magnitude;
            float want = 1f - Mathf.InverseLerp(0.14f * sc, 0.38f * sc, d);
            if (relaxW > 0.5f) want = 0f;   // standing about: the weapon hangs from one hand
            twoW = Mathf.MoveTowards(twoW, want, Time.deltaTime * 6f);
            if (twoW < 0.01f) return;
            LegTo(upArmL, lowerArmL, handL, Vector3.Lerp(hp, grip, twoW), Vector3.up, false);
            if (twoW > 0.5f) CloseHand(false);
            if (AutoTest.Running) { TwoHandFrames++; if (twoW > 0.9f) TwoHandHeld++; }
        }

        /// <summary>The shield never sinks into the chest: the arm holds it out at least a forearm's depth.</summary>
        bool ShieldClear()
        {
            if (!weaponL || !handL || !lowerArmL || weaponLName == null || !weaponLName.Contains("shield") || dead) return false;
            if (!upArmL) { upArmL = Bone("upperarm_l"); upArmR = Bone("upperarm_r"); }
            if (!upArmL || !pelvis || !chest) return false;
            float sc = Mathf.Max(0.3f, transform.lossyScale.y);
            var c = weaponL.position;
            // distance from the body's upright core (hips to chest)
            var axA = pelvis.position; var axB = chest.position;
            var ab = axB - axA;
            float t = Mathf.Clamp01(Vector3.Dot(c - axA, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            var off = c - (axA + ab * t); off.y = 0f;
            float need = 0.3f * sc, dist = off.magnitude;
            if (dist >= need) return false;
            var dir = dist > 1e-3f ? off / dist : (transform.forward - transform.right).normalized;
            LegTo(upArmL, lowerArmL, handL, handL.position + dir * (need - dist), Vector3.up, false);
            return true;
        }

        // ------------------------------------------------------------ blows that spring through the body

        // spine_01, chest, neck, head, upper arm on each side: an angular spring each (rotation vector, world)
        readonly Vector3[] hpAng = new Vector3[6], hpVel = new Vector3[6];
        readonly Transform[] hpBone = new Transform[6];
        static readonly float[] HpStiff = { 140f, 120f, 150f, 170f, 90f, 90f };

        /// <summary>
        /// A blow kicks the bones around where it lands (the head, the chest or the hips get the most, the rest
        /// of the spine follows) and the arm on the struck side swings out. Each bone is a damped spring that
        /// overshoots a little and settles back into the clip: a partial ragdoll that never falls over.
        /// </summary>
        void HitImpulse(Vector3 dir, float strength, float atHeight)
        {
            if (!hpBone[0])
            {
                hpBone[0] = Bone("spine_01") ?? spine; hpBone[1] = Bone("spine_03") ?? spine; hpBone[2] = Bone("neck_01");
                hpBone[3] = head; hpBone[4] = Bone("upperarm_l"); hpBone[5] = Bone("upperarm_r");
            }
            var axis = Vector3.Cross(Vector3.up, dir).normalized;   // tips the body away from the blow
            float s = Mathf.Clamp(strength, 6f, 30f) * (mx != null ? 0.75f : 1f) * 9f;   // deg/s of kick per point of damage
            // where it lands: high blows snap the head, low ones fold the hips
            float hi = Mathf.InverseLerp(0.5f, 0.95f, atHeight), lo = Mathf.InverseLerp(0.55f, 0.3f, atHeight);
            float[] w = { 0.35f + 0.5f * lo, 0.6f, 0.35f + 0.4f * hi, 0.25f + 0.75f * hi, 0f, 0f };
            for (int i = 0; i < 4; i++) hpVel[i] += axis * s * w[i];
            // the arm on the struck side is flung away from the blow
            float side = Vector3.Dot(transform.right, -dir);   // + : the blow came from the right
            int arm = side > 0 ? 5 : 4;
            hpVel[arm] += Vector3.Cross(dir, transform.forward).normalized * s * 0.5f * Mathf.Abs(side) * (side > 0 ? -1f : 1f) + axis * s * 0.3f;
        }

        void HitPhysics()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f || !hpBone[0]) return;
            for (int i = 0; i < 6; i++)
            {
                var b = hpBone[i];
                if (!b) continue;
                float k = HpStiff[i], c = 2f * Mathf.Sqrt(k) * 0.55f;   // a little under critical: one soft overshoot
                hpVel[i] += (-k * hpAng[i] - c * hpVel[i]) * dt;
                hpAng[i] += hpVel[i] * dt;
                hpAng[i] = Vector3.ClampMagnitude(hpAng[i], i >= 4 ? 35f : 24f);
                float a = hpAng[i].magnitude;
                if (a > 0.05f) b.rotation = Quaternion.AngleAxis(a, hpAng[i] / a) * b.rotation;
            }
        }

        // ------------------------------------------------------------ where the head looks

        float lookYaw, lookPitch, lookYawV, lookPitchV;
        Vector3? lookOver; float lookOverT;

        /// <summary>The head turns toward whoever just struck the body, for a moment.</summary>
        void LookAtBlow(Vector3 from)
        {
            lookOver = from + Vector3.up * height * 0.85f;
            lookOverT = 0.9f;
        }

        Vector3? LookGoal()
        {
            if (lookOverT > 0f) { lookOverT -= Time.deltaTime; if (lookOverT > 0f) return lookOver; }
            return lookTarget;
        }
    }
}
