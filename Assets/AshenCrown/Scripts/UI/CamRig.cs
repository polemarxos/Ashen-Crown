using UnityEngine;

namespace AshenCrown
{
    /// <summary>Over-the-shoulder third-person camera with wall collision, lock-on and shake; orbit mode for menus.</summary>
    public class CamRig : MonoBehaviour
    {
        public Camera cam;
        Hero follow;
        Vector3 orbitCenter; float orbitDist; bool orbit;
        float yaw, pitch = 12f, shake, dist = 4.8f;
        public Enemy Locked;
        public float Yaw => yaw;
        public Vector3 shotOverride; public Quaternion shotRot; public bool useShot; // autotest

        void Awake()
        {
            cam = gameObject.AddComponent<Camera>();
            cam.fieldOfView = 62; cam.nearClipPlane = 0.08f; cam.farClipPlane = 220;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.01f, 0.01f);
            cam.allowHDR = true; cam.allowMSAA = true;
            gameObject.AddComponent<AudioListener>();
            gameObject.AddComponent<PostFx>();
            gameObject.AddComponent<HdrpBridge>();
            gameObject.tag = "MainCamera";
        }

        // ------------------------------------------------------------ boss intro: a short fly-in on the boss

        public Enemy introBoss; public float introT, introDur;
        Vector3 introFrom; Quaternion introFromRot;
        public bool Cinematic => introT > 0 || killT > 0;

        // ------------------------------------------------------------ boss kill: a slow orbit around the falling boss

        Enemy killBoss; float killT, killDur; Vector3 killAt; float killYaw0;
        public void KillCam(Enemy boss, float dur)
        {
            killBoss = boss; killDur = killT = dur; killAt = boss.transform.position;
            killYaw0 = yaw + 70f; Locked = null;
        }

        void KillShot()
        {
            killT -= Time.unscaledDeltaTime;
            float u = 1f - killT / killDur;
            float s = killBoss ? killBoss.def.scale : 1.5f;
            var c = killAt + Vector3.up * 1.2f * s;
            float ang = killYaw0 + u * 70f;
            var off = Quaternion.Euler(12f, ang, 0) * Vector3.back * (3.5f + 2.4f * s);
            var pos = c + off;
            var to = pos - c;
            if (Physics.SphereCast(c, 0.3f, to.normalized, out var hit, to.magnitude, Layers.WorldMask)) pos = c + to.normalized * Mathf.Max(1.2f, hit.distance - 0.2f);
            var rot = Quaternion.LookRotation(c - pos);
            // ease out of the shot back to the hero over the last part
            float back = Mathf.SmoothStep(0, 1, Mathf.Clamp01((u - 0.8f) / 0.2f));
            if (back > 0 && follow)
            {
                var hp = follow.transform.position + Vector3.up * 1.65f + Quaternion.Euler(pitch, yaw, 0) * new Vector3(0.6f, 0.15f, -dist);
                pos = Vector3.Lerp(pos, hp, back); rot = Quaternion.Slerp(rot, Quaternion.Euler(pitch, yaw, 0), back);
            }
            transform.SetPositionAndRotation(pos, rot);
            if (killT <= 0) pivotInit = false;
        }

        public void BossIntro(Enemy boss, float dur)
        {
            if (AutoTest.Running && AutoTest.SkipIntros) return;
            introBoss = boss; introDur = introT = dur;
            introFrom = transform.position; introFromRot = transform.rotation;
            Locked = null;
        }

        void IntroShot()
        {
            introT -= Time.deltaTime;
            if (!introBoss) { introT = 0; return; }
            float u = 1f - introT / introDur;                     // 0 → 1
            var b = introBoss.transform; float s = introBoss.def.scale;
            var face = b.position + Vector3.up * introBoss.rig.height * 0.8f;
            // a slow arc in front of the boss, low and looking up at it
            float ang = Mathf.Lerp(-35f, 20f, u);
            var front = Quaternion.Euler(0, ang, 0) * b.forward;
            var shot = b.position + front * (3.2f + 2.2f * s) + Vector3.up * (1.3f + 0.4f * s);
            // never through a wall or pillar: stop in front of whatever is between the boss and the shot
            var to = shot - face;
            if (Physics.SphereCast(face, 0.3f, to.normalized, out var ih, to.magnitude, Layers.WorldMask)) shot = face + to.normalized * Mathf.Max(1.2f, ih.distance - 0.2f);
            float inT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(u / 0.25f)), outT = Mathf.SmoothStep(0, 1, Mathf.Clamp01((u - 0.82f) / 0.18f));
            var pos = Vector3.Lerp(introFrom, shot, inT);
            var rot = Quaternion.Slerp(introFromRot, Quaternion.LookRotation(face - shot), inT);
            if (outT > 0 && follow)
            {
                // ease back to the usual view behind the hero
                var back = follow.transform.position + Vector3.up * 1.65f + Quaternion.Euler(pitch, yaw, 0) * new Vector3(0.6f, 0.15f, -dist);
                pos = Vector3.Lerp(pos, back, outT);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(pitch, yaw, 0), outT);
            }
            if (u > 0.55f && u < 0.6f) Shake(0.45f);   // the roar
            if (shake > 0) { pos += Random.insideUnitSphere * shake * 0.25f; shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.8f); }
            transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------ photo mode: a free camera near the hero
        bool photo; float pYaw, pPitch;
        public void SetPhoto(bool on)
        {
            photo = on;
            if (on) { pYaw = transform.eulerAngles.y; pPitch = transform.eulerAngles.x; if (pPitch > 180) pPitch -= 360; }
        }

        void PhotoFly()
        {
            float dt = Time.unscaledDeltaTime;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            float s = 2.2f * Settings.sensitivity;
            pYaw += Input.GetAxisRaw("Mouse X") * s; pPitch -= Input.GetAxisRaw("Mouse Y") * s;
            var look = Controls.Look * Settings.sensitivity; pYaw += look.x; pPitch -= look.y;
            pPitch = Mathf.Clamp(pPitch, -85f, 85f);
            var rot = Quaternion.Euler(pPitch, pYaw, 0);
            var mv = Controls.Move(0f);   // x/z in local terms
            var v = rot * new Vector3(mv.x, 0, mv.z) + Vector3.up * Controls.Rise;
            float speed = Input.GetKey(KeyCode.LeftShift) ? 14f : 5f;
            var pos = transform.position + v * speed * dt;
            // stay within 30 m of the hero and above the floor
            if (follow) { var off = pos - follow.transform.position; if (off.magnitude > 30f) pos = follow.transform.position + off.normalized * 30f; }
            pos.y = Mathf.Max(pos.y, 0.3f);
            transform.SetPositionAndRotation(pos, rot);
        }

        public void Follow(Hero h)
        {
            follow = h; orbit = false; Locked = null;
            yaw = h.yaw; pitch = 14f; pivotInit = false; camDist = dist;
        }

        public void Orbit(Vector3 center, float distance)
        {
            orbit = true; follow = null; orbitCenter = center; orbitDist = distance;
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        /// <summary>A short push of the camera along a direction (hits land with weight), springing back.</summary>
        public void Kick(Vector3 dir, float amount)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            kick += dir.normalized * amount;
            if (kick.magnitude > 0.35f) kick = kick.normalized * 0.35f;
        }
        Vector3 kick;

        void LateUpdate()
        {
            var g = Game.I;
            bool playing = (g.state == GameState.Play || g.InCamp) && !g.hud.MenuOpen && !g.hud.PanelOpen && follow != null && !AutoTest.Running;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;

            if (useShot) { transform.SetPositionAndRotation(shotOverride, shotRot); return; }
            if (photo) { PhotoFly(); return; }
            if (introT > 0) { IntroShot(); return; }
            if (killT > 0) { KillShot(); return; }

            if (orbit || follow == null)
            {
                float t = Time.time * 0.06f;
                var p = orbitCenter + new Vector3(Mathf.Sin(t), 0.28f, Mathf.Cos(t)) * orbitDist;
                transform.position = p;
                transform.rotation = Quaternion.LookRotation(orbitCenter - p);
                return;
            }

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (playing)
            {
                float s = 2.2f * Settings.sensitivity;
                yaw += Input.GetAxisRaw("Mouse X") * s;
                pitch -= Input.GetAxisRaw("Mouse Y") * s;
                // the stick eases in and out instead of snapping to full speed
                padLook = Vector2.Lerp(padLook, Controls.Look * Settings.sensitivity, 1f - Mathf.Exp(-udt * 18f));
                yaw += padLook.x; pitch -= padLook.y;
                if (Controls.Lock) ToggleLock();
            }
            if (Locked && (!Locked.Alive || Hero.Flat(Locked.transform.position - follow.Pos).magnitude > 28f)) Locked = null;
            if (Locked)
            {
                var to = Hero.Flat(Locked.transform.position - follow.Pos);
                if (to.sqrMagnitude > 0.2f) yaw = Mathf.SmoothDampAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref lockYawVel, 0.16f, 720f, udt);
                pitch = Mathf.SmoothDamp(pitch, 16f, ref lockPitchVel, 0.35f, 90f, udt);
            }
            pitch = Mathf.Clamp(pitch, -25f, 65f);

            // The pivot follows the hero through a light spring: steps over props, slopes, the push-out from
            // enemies and tiny collision corrections no longer jolt the whole view. Sideways it is quick (a
            // dodge still reads at once), up and down slower, and it can never trail by more than half a metre.
            var target = follow.transform.position + Vector3.up * 1.65f;
            if (!pivotInit || (target - pivotS).sqrMagnitude > 9f) { pivotS = target; pivotVel = Vector3.zero; pivotInit = true; }
            var flatS = new Vector3(pivotS.x, 0, pivotS.z);
            var flatT = new Vector3(target.x, 0, target.z);
            var flatV = new Vector3(pivotVel.x, 0, pivotVel.z);
            flatS = Vector3.SmoothDamp(flatS, flatT, ref flatV, 0.07f, 60f, udt);
            float vy = pivotVel.y;
            float py = Mathf.SmoothDamp(pivotS.y, target.y, ref vy, 0.16f, 20f, udt);
            pivotS = new Vector3(flatS.x, py, flatS.z); pivotVel = new Vector3(flatV.x, vy, flatV.z);
            var lag = pivotS - target;
            if (lag.magnitude > 0.5f) pivotS = target + lag.normalized * 0.5f;
            var pivot = pivotS;

            var rot = Quaternion.Euler(pitch, yaw, 0);
            var shoulder = rot * new Vector3(0.6f, 0.15f, 0);
            float want = dist;
            var dir = rot * Vector3.back;
            var start = pivot + shoulder;
            if (Physics.SphereCast(pivot, 0.25f, (start - pivot).normalized, out var sh, shoulder.magnitude, Layers.WorldMask)) start = pivot + (start - pivot).normalized * Mathf.Max(0, sh.distance - 0.05f);
            if (Physics.SphereCast(start, 0.3f, dir, out var hit, want, Layers.WorldMask)) want = Mathf.Max(0.6f, hit.distance - 0.1f);
            // walls pull the camera in at once (never look through them) but let it go slowly, so passing a
            // pillar or a door frame is a smooth glide instead of a pop in and out
            if (want < camDist) camDist = Mathf.Max(want, Mathf.SmoothDamp(camDist, want, ref camDistVel, 0.04f, 80f, udt));
            else camDist = Mathf.SmoothDamp(camDist, want, ref camDistVel, 0.38f, 12f, udt);
            var pos = start + dir * camDist;
            // squeezed against a wall: rise over the hero's shoulder and look down instead of staring at the wall
            float squeezeT = camDist < dist * 0.6f ? 1f - camDist / (dist * 0.6f) : 0f;
            squeeze = Mathf.SmoothDamp(squeeze, squeezeT, ref squeezeVel, 0.2f, 10f, udt);
            if (squeeze > 0.01f)
            {
                var up = Vector3.up * squeeze * 1.6f;
                if (Physics.SphereCast(pos, 0.25f, Vector3.up, out var uh, up.magnitude, Layers.WorldMask)) up = Vector3.up * Mathf.Max(0, uh.distance - 0.05f);
                pos += up;
                rot = Quaternion.Slerp(rot, Quaternion.LookRotation(pivot + rot * Vector3.forward * 2f - pos), squeeze);
            }
            // kicks spring back; shake is smooth noise on the view direction (not a random jump every frame)
            if (kick.sqrMagnitude > 1e-6f) { pos += kick; kick = Vector3.Lerp(kick, Vector3.zero, 1f - Mathf.Exp(-udt * 12f)); }
            if (shake > 0)
            {
                float tr = shake * shake * 4f, nt = Time.unscaledTime * 22f;
                float n1 = Mathf.PerlinNoise(nt, 0.3f) - 0.5f, n2 = Mathf.PerlinNoise(1.7f, nt) - 0.5f, n3 = Mathf.PerlinNoise(nt, 4.1f) - 0.5f;
                rot = rot * Quaternion.Euler(n1 * 7f * tr, n2 * 7f * tr, n3 * 4f * tr);
                pos += rot * new Vector3(n2, n1, 0) * 0.12f * tr;
                shake = Mathf.MoveTowards(shake, 0, udt * 1.6f);
            }
            transform.SetPositionAndRotation(pos, rot);
        }
        Vector2 padLook;
        float lockYawVel, lockPitchVel, camDist = 4.8f, camDistVel, squeeze, squeezeVel;
        Vector3 pivotS, pivotVel; bool pivotInit;

        /// <summary>See-through cylinder from the camera to the hero (Shaders/Occlude.cginc).</summary>
        void OnPreCull() => SetOcclusion();

        /// <summary>Focus distance for depth of field (0 = off): the boss in an intro, the hero in photo mode, the heroes in the menus.</summary>
        public float DofFocus
        {
            get
            {
                if (useShot) return 0f;   // fixed test / showcase shots: everything sharp
                if (introT > 0 && introBoss) return Vector3.Distance(transform.position, introBoss.transform.position + Vector3.up * introBoss.rig.height * 0.6f);
                if (photo && follow) return Vector3.Distance(transform.position, follow.transform.position + Vector3.up);
                if (Game.I.InCamp) return 0f;   // walking the camp: everything sharp
                if ((orbit && follow == null) || Game.I.state == GameState.Menu || Game.I.state == GameState.Lobby) return Mathf.Max(2f, orbitDist);
                return 0f;
            }
        }

        void SetOcclusion()
        {
            bool on = follow && !photo && introT <= 0 && !orbit && Game.I.state == GameState.Play;
            var h = follow ? follow.transform.position + Vector3.up * 1.1f : Vector3.zero;
            Shader.SetGlobalVector("_OccHero", new Vector4(h.x, h.y, h.z, on ? 1f : 0f));
            Shader.SetGlobalVector("_OccCam", transform.position);
        }

        void ToggleLock()
        {
            if (Locked) { Locked = null; return; }
            Enemy best = null; float bs = float.MaxValue;
            foreach (var e in Game.I.enemies.Values)
            {
                if (!e || !e.Alive) continue;
                var vp = cam.WorldToViewportPoint(e.transform.position + Vector3.up);
                if (vp.z < 0 || vp.z > 26f) continue;
                float score = Mathf.Abs(vp.x - 0.5f) + Mathf.Abs(vp.y - 0.5f) * 0.5f + vp.z * 0.01f;
                if (score < bs) { bs = score; best = e; }
            }
            Locked = best;
        }

        /// <summary>Ground point under the crosshair (or the locked enemy), limited to range from the hero.</summary>
        public Vector3 AimPoint(float range, Hero h)
        {
            Vector3 p;
            if (Locked && Locked.Alive) p = Locked.transform.position;
            else
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
                float far = 80f;
                if (Physics.Raycast(ray, out var hit, far, Layers.WorldMask)) far = hit.distance;
                // nearest enemy close to the ray counts as the target
                Enemy best = null; float bd = Controls.UsingPad ? 2.4f : 1.4f;   // a little aim assist on the pad
                foreach (var e in Game.I.enemies.Values)
                {
                    if (!e || !e.Alive) continue;
                    var c = e.transform.position + Vector3.up * e.rig.height * 0.5f;
                    float t = Vector3.Dot(c - ray.origin, ray.direction);
                    if (t < 0 || t > far) continue;
                    float d = (ray.origin + ray.direction * t - c).magnitude;
                    if (d < bd + e.def.radius) { bd = d; best = e; }
                }
                if (best) p = best.transform.position;
                else
                {
                    float tGround = ray.direction.y < -0.01f ? -ray.origin.y / ray.direction.y : far;
                    p = ray.origin + ray.direction * Mathf.Min(far, tGround);
                }
            }
            p.y = 0;
            var from = h.Pos; from.y = 0;
            var d2 = p - from;
            if (d2.magnitude > range) p = from + d2.normalized * range;
            if (d2.magnitude < 0.5f) p = from + Hero.Flat(transform.forward).normalized * Mathf.Min(range, 3f);
            return p;
        }
    }
}
