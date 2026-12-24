using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// A player's character. The owning machine moves it, dodges, spends stamina and keeps its health;
    /// everyone else sees interpolated snapshots. Abilities: the owner plays the visuals and sends a Cast;
    /// the host resolves the damage (Sim.ResolveCast).
    /// </summary>
    public class Hero : MonoBehaviour
    {
        public PlayerInfo info;
        public ClassDef def;
        public bool local;
        public CharacterController cc;
        public CharacterRig rig;
        public float hp, maxHp, stamina, maxStamina;
        public bool down;
        public float yaw;
        public byte anim;                 // 0 idle, 1 run, 2 roll, 3 down
        public float rollT, iframeT, castLock, guardT, tauntT, vanishT;
        public float[] cd = new float[5];
        public float[] cdMax = new float[5];
        float staminaWait, dashT, spinT, spinTick;
        float allyGlanceT = 3f; Hero allyGlance;
        float walkStartEnd; Vector3 walkStartDir;
        int swing;
        public Vector3? autoMove;     // autotest pilot
        public bool autoSprint, autoCharge;
        public Custom builtLook;
        public Vector3? testAim;
        public bool testDodge;   // autotest: dodge now (toward autoMove, or a backstep when it is zero)
        public int swingsTotal, heavyTotal, abilityUses;   // tutorial
        public void TestSwing(int variant) => TryCast(0, variant);
        public void TestInteract() => TryInteract();
        public void TestRelease() { autoCharge = false; TryCast(0, 3); chargeFx = 0; holdT = 0; }
        public void AutoCast(int slot) { if (!down && rollT <= 0) { if (slot == 0 && Random.value < 0.12f) TryCast(0, 3); else TryCast(slot); } }

        /// <summary>Autotest: a dodge timed into a blow, which must count as a perfect dodge.</summary>
        public bool TestPerfectDodge()
        {
            rollT = 0.4f; iframeT = 0.35f; IFrameFx();
            TakeHit(20, Pos + Flat(transform.forward) * 2f);
            bool ok = riposteT > 0;
            rollT = 0; iframeT = 0;
            return ok;
        }
        Vector3 dashDir, rollDir;
        float dashSpeed;
        ParticleSystem handFlame;
        bool wasMoving;
        float stepT;

        // remote interpolation
        struct Snap { public float t; public Vector3 pos; public float yaw; public byte anim; }
        readonly List<Snap> snaps = new List<Snap>();
        byte remoteFlags;

        public byte Flags => (byte)((tauntT > 0 ? 1 : 0) | (vanishT > 0 ? 2 : 0) | (guardT > 0 ? 4 : 0) | (down ? 8 : 0) | (rollT > 0 ? 16 : 0));
        public bool Taunting => local ? tauntT > 0 : (remoteFlags & 1) != 0;
        public bool Vanished => local ? vanishT > 0 : (remoteFlags & 2) != 0;
        public bool Alive => !down;
        public bool Dodging => local ? (iframeT > 0 || rollT > 0.1f) : (remoteFlags & 16) != 0;
        bool phoenixUsed;

        int Lv(Up u) => local ? Camp.Level(u) : info.Lv(u);

        /// <summary>Max health / stamina / speed from class, blessings, camp upgrades and relics.</summary>
        public void RecalcStats()
        {
            RelicLooks();
            float oldMax = maxHp;
            float m = def.hp + Game.I.hpBonus + 10 * Shop.Power(Up.Vitality, Lv(Up.Vitality)) + 25 * info.Count(R.IronHeart) + (info.gear[1].valid ? info.gear[1].HealthBonus : 0) + Skills.Sum(info, n => n.hp);
            if (info.Has(R.GlassCrown)) m *= 0.8f;
            maxHp = Mathf.Round(m);
            if (oldMax > 0 && local) hp = Mathf.Clamp(hp + (maxHp - oldMax), 1, maxHp);
            maxStamina = 100 + Game.I.staminaBonus + 15 * Shop.Power(Up.Endurance, Lv(Up.Endurance)) + Skills.Sum(info, n => n.stamina);
            speedMul = (1f + 0.04f * Shop.Power(Up.Swiftness, Lv(Up.Swiftness)) + Skills.Sum(info, n => n.speed)) * (info.Has(R.FeatherBoots) ? 1.12f : 1f) * (info.gear[1].valid && info.gear[1].A == AMod.Shadow ? 1.08f : 1f);
        }
        float speedMul = 1f;
        float DodgeCost => info.Has(R.SecondWind) ? 14f : 22f;

        GameObject haloFx, mantleFx;
        /// <summary>Relics you can see on the hero: embers circling (Ember Halo), a cold mist at the feet (Frost Mantle).</summary>
        void RelicLooks()
        {
            bool halo = info.Has(R.EmberHalo), mantle = info.Has(R.FrostMantle);
            if (halo && !haloFx)
            {
                var ps = Fx.Embers(transform, Vector3.up * 1.0f, 1.2f, new Color(1f, 0.5f, 0.15f));
                if (ps)
                {
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.3f; sh.rotation = new Vector3(90, 0, 0);
                    var v = ps.velocityOverLifetime; v.enabled = true; v.orbitalY = new ParticleSystem.MinMaxCurve(2.2f); v.space = ParticleSystemSimulationSpace.Local;
                    var em = ps.emission; em.rateOverTime = 30;
                    var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.gravityModifier = 0f;
                    haloFx = ps.gameObject;
                }
            }
            else if (!halo && haloFx) { Destroy(haloFx); haloFx = null; }
            if (mantle && !mantleFx)
            {
                var ps = Fx.Embers(transform, Vector3.up * 0.15f, 1.4f, new Color(0.7f, 0.88f, 1f, 0.6f));
                if (ps)
                {
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.4f; sh.rotation = new Vector3(90, 0, 0);
                    var main = ps.main; main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f); main.gravityModifier = -0.02f;
                    var em = ps.emission; em.rateOverTime = 25;
                    mantleFx = ps.gameObject;
                }
            }
            else if (!mantle && mantleFx) { Destroy(mantleFx); mantleFx = null; }
        }
        public Vector3 Pos => transform.position;
        bool EnemyNear(float r)
        {
            var g = Game.I;
            if (!g) return false;
            foreach (var e in g.enemies.Values) if (e && e.Alive && (e.transform.position - Pos).sqrMagnitude < r * r) return true;
            return false;
        }

        public static Hero Spawn(PlayerInfo p, Vector3 pos)
        {
            var go = new GameObject("Hero " + p.name);
            go.layer = Layers.Hero;
            go.transform.position = pos;
            var h = go.AddComponent<Hero>();
            h.info = p;
            h.local = p.local;
            h.def = ClassDef.Get(p.cls);
            h.RecalcStats();
            h.hp = h.maxHp;
            h.stamina = h.maxStamina;
            h.cc = go.AddComponent<CharacterController>();
            h.cc.height = 1.8f; h.cc.radius = 0.38f; h.cc.center = new Vector3(0, 0.9f, 0);
            h.cc.slopeLimit = 50; h.cc.stepOffset = 0.3f;
            h.cc.enabled = h.local;
            h.rig = CharacterRig.Create(go.transform, h.def.mat, 1f, h.def.weaponR, h.def.weaponL, p.look);
            h.builtLook = p.look;
            if (h.def.id == HeroClass.Pyromancer && h.rig.handR) h.handFlame = Fx.Flame(h.rig.handR, Vector3.zero, 0.3f);
            h.Dress();
            h.yaw = 0;
            for (int i = 0; i < 5; i++) h.cdMax[i] = h.Ability(i).cooldown;
            // a lantern light for everyone so dark corners stay readable
            var lg = new GameObject("HeroLight").AddComponent<Light>();
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = new Vector3(0, 2.4f, 0.6f);
            lg.type = LightType.Point; lg.range = 9; lg.intensity = 0.9f; lg.color = new Color(1f, 0.85f, 0.7f); lg.shadows = LightShadows.None;
            return h;
        }

        /// <summary>Gear looks; with no weapon found yet, the starting weapon wears the player's chosen finish.</summary>
        public void Dress()
        {
            var w = info.gear[0];
            if (!w.valid && info.look.FinishMod is WMod fm) w = Gear.Weapon(fm, Rarity.Rare);
            if (w.valid || info.gear[1].valid) rig.ApplyGear(w, info.gear[1], info.cls);
            rig.WeaponFinish(!info.gear[0].valid ? info.look.finish : 0);
        }

        AbilityDef[] abil;   // after skill tree swaps and upgrades (the tree can't change during a run)
        public AbilityDef Ability(int slot)
        {
            if (abil == null) { abil = new AbilityDef[5]; for (int i = 0; i < 5; i++) abil[i] = Skills.Ability(info, i == 0 ? def.basic : def.abilities[i - 1], i); }
            return abil[slot];
        }

        float lookScanT;
        Vector3? lastAim;
        bool wading; float legWet, legWetShown, rippleT;

        /// <summary>Shallow water: slower, rings spreading from the legs, legs soaked (drying over ~8 s).</summary>
        void Water(float dt, bool moving)
        {
            wading = WorldLife.InShallows(Pos);
            legWet = wading ? 1f : Mathf.Max(0f, legWet - dt / 8f);
            if (Mathf.Abs(legWet - legWetShown) > 0.05f || (legWet == 0 && legWetShown > 0)) { legWetShown = legWet; rig.SetLegWet(legWet); }
            if (!wading) return;
            rippleT -= dt;
            if (rippleT <= 0)
            {
                rippleT = moving ? 0.35f : 1.4f;
                Fx.Ring(new Vector3(Pos.x, 0.05f, Pos.z), 0.2f, new Color(0.6f, 0.7f, 0.75f, 0.35f), 1.1f).AddComponent<Grow>().Init(moving ? 1.3f : 0.8f, 1f);
                if (moving) Vfx.Sparks(Pos + Vector3.up * 0.15f, new Color(0.6f, 0.68f, 0.72f), 1.8f, 6, 1.6f, Vector3.up, 80);
            }
        }

        /// <summary>Where the head looks (target or nearest enemy), the upper body aims while casting, breath and pain.</summary>
        void Senses(float dt)
        {
            lookScanT -= dt;
            if (lookScanT <= 0)
            {
                lookScanT = 0.25f;
                Enemy best = local ? Game.I.cam.Locked : null;
                if (!best)
                {
                    float bd = 10f;
                    foreach (var e in Game.I.enemies.Values)
                    {
                        if (!e || !e.Alive) continue;
                        float d = Flat(e.transform.position - Pos).magnitude;
                        if (d < bd) { bd = d; best = e; }
                    }
                }
                rig.lookTarget = best ? best.transform.position + Vector3.up * best.rig.height * 0.85f : (Vector3?)null;
                // nothing to fight: now and then a glance at a companion close by
                if (!best)
                {
                    allyGlanceT -= 0.25f;
                    if (allyGlanceT <= 0f) { allyGlanceT = Random.Range(4f, 8f); allyGlance = null; }
                    if (allyGlance == null && allyGlanceT < 1.8f && allyGlanceT > 1.5f)
                    {
                        float ad = 7f;
                        foreach (var p in Game.I.players)
                        {
                            if (!p.hero || p.hero == this || p.hero.down) continue;
                            float d = Flat(p.hero.Pos - Pos).magnitude;
                            if (d < ad) { ad = d; allyGlance = p.hero; }
                        }
                    }
                    if (allyGlance && allyGlanceT < 1.8f) rig.lookTarget = allyGlance.Pos + Vector3.up * allyGlance.rig.height * 0.9f;
                }
            }
            rig.aimTarget = castLock > 0 && lastAim.HasValue ? lastAim : null;
            rig.fatigue = Mathf.Lerp(rig.fatigue, local ? Mathf.Clamp01(1f - stamina / Mathf.Max(1f, maxStamina)) * (sprinting || rollT > 0 ? 1f : 0.8f) : 0f, dt * 1.5f);
            rig.hurt = Mathf.Clamp01(1f - hp / Mathf.Max(1f, maxHp));
            rig.SetWound(Mathf.Clamp01((rig.hurt - 0.15f) * 1.3f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (rig) { Senses(dt); Water(dt, (transform.position - lastWaterPos).sqrMagnitude > 1e-5f); lastWaterPos = transform.position; }
            for (int i = 0; i < 5; i++) if (cd[i] > 0) cd[i] -= dt;
            if (local) LocalUpdate(dt); else RemoteUpdate();
        }

        // ------------------------------------------------------------ local control

        void LocalUpdate(float dt)
        {
            var g = Game.I;
            exhaustedT -= dt;
            rollT -= dt; iframeT -= dt; castLock -= dt; guardT -= dt; tauntT -= dt; vanishT -= dt; dashT -= dt;
            Statuses(dt);
            if (spinT > 0) SpinTick(dt);
            if (g.state == GameState.End && poseLoop != null) { cc.Move(Vector3.down * 4f * dt); BaseAnim(false, 0); return; }   // victory pose
            if (g.hud.photo || g.cam.Cinematic) { cc.Move(Vector3.down * 4f * dt); BaseAnim(false, 0); return; }   // photo mode / boss intro: the hero waits

            if (stamina < maxStamina) { staminaWait -= dt; if (staminaWait <= 0) stamina = Mathf.Min(maxStamina, stamina + 26 * dt); }

            Vector3 move = Vector3.zero;
            bool input = (g.state == GameState.Play || g.InCamp) && !g.hud.MenuOpen && !g.hud.PanelOpen && !down;
            if (autoMove.HasValue) { move = down ? Vector3.zero : autoMove.Value; input = false; }
            if (input)
            {
                move = Controls.Move(g.cam.Yaw);
            }
            if (autoMove.HasValue && testDodge) move = autoMove.Value;
            if (input || testDodge)
            {
                if ((Controls.Dodge && input || testDodge) && rollT <= 0 && stamina >= DodgeCost && dashT <= 0)
                {
                    // roll toward the stick / keys (relative to the camera); standing still = a quick backstep
                    backstep = move.sqrMagnitude < 0.01f;
                    rollDir = backstep ? -Flat(transform.forward) : move.normalized;
                    rollT = backstep ? 0.32f : 0.55f; iframeT = backstep ? 0.25f : 0.4f;
                    stamina -= backstep ? DodgeCost * 0.6f : DodgeCost; staminaWait = 0.6f;
                    if (info.Has(R.ShadowCloak)) vanishT = Mathf.Max(vanishT, 1f);
                    if (!backstep) yaw = Mathf.Atan2(rollDir.x, rollDir.z) * Mathf.Rad2Deg;
                    rig.Play(backstep ? "Dodge_Back" : "Roll", backstep ? 2.2f : 1.25f, 0.05f, true);
                    Sfx.Play("roll", Pos, 0.6f);
                    castLock = 0;
                    IFrameFx();
                    testDodge = false;
                }
            }
            if (input)
            {
                if (rollT <= 0)
                {
                    // tap: combo swings · hold: charge a heavy blow, released on let-go
                    if (Controls.AttackDown) { holdingAttack = true; holdT = 0; }
                    if (holdingAttack)
                    {
                        if (Controls.Attack)
                        {
                            holdT += dt;
                            if (holdT >= ChargeStart) Charging(dt);
                        }
                        else
                        {
                            holdingAttack = false;
                            if (holdT >= ChargeStart) { TryCast(0, 3); chargeFx = 0; }
                            else TryCast(0);
                        }
                    }
                    for (int s = 1; s <= 4; s++) if (Controls.Ability(s)) TryCast(s);
                }
                if (Controls.Interact) TryInteract();
            }

            Vector3 vel;
            var locked = g.cam.Locked;
            // sprint: out of casts and guard, while moving, costs stamina (not with a target locked)
            if (autoCharge) { holdT += dt; if (holdT >= ChargeStart) Charging(dt); }
            sprinting = (input && Controls.Sprint || autoSprint && autoMove.HasValue) && move.sqrMagnitude > 0.2f && castLock <= 0 && guardT <= 0 && rollT <= 0 && locked == null && stamina > 1f;
            if (sprinting) { stamina = Mathf.Max(0, stamina - 14f * dt); staminaWait = 0.5f; }
            if (lungeT > 0) lungeT -= dt;
            if (dashT > 0) vel = curVel = dashDir * dashSpeed;
            else if (rollT > 0) vel = curVel = rollDir * (backstep ? 6.5f : 8.2f);
            else
            {
                bool strafe = locked != null && castLock <= 0;
                float speed = def.speed * speedMul * (castLock > 0 ? 0.12f : 1f) * (guardT > 0 ? 0.6f : 1f) * (slowT > 0 ? 0.6f : 1f)
                              * (sprinting ? 1.45f : 1f) * (strafe ? 0.82f : 1f) * (ChargingNow ? 0.45f : 1f) * (wading ? 0.72f : 1f);
                var target = move * speed;
                // moving on after a swing or cast: the action lets go at once (fades out) so the legs run, not the swing
                if (actionAt > 0f && castLock <= 0 && move.sqrMagnitude > 0.04f && rig.Busy && rollT <= 0) { rig.Clear(); actionAt = 0f; }
                // weight: speed builds up and bleeds off (heavier classes take longer)
                float accel = def.id switch { HeroClass.Knight => 20f, HeroClass.Warden => 23f, HeroClass.Pyromancer => 27f, _ => 32f };
                if (target.sqrMagnitude < curVel.sqrMagnitude) accel *= 1.4f;
                if (Vector3.Dot(target, curVel) < 0) accel *= 1.8f;   // reversing: plant and push off
                var prevVel = curVel;
                // weight in the feet: captured starts and stops. While one plays the hero travels exactly as far and as fast
                // as the capture does (FootworkCurves), so the planted feet stay put; it is played at the rate that meets
                // the hero's own speed (a stop starts at run speed, a start ends at it). Any new input cancels it.
                if (local && fwKey == null && castLock <= 0 && !strafe && !rig.Busy && rollT <= 0 && dashT <= 0 && Time.time > footworkAt && rig.mx != null)
                {
                    float pv = prevVel.magnitude;
                    if (pv > 3.6f && target.sqrMagnitude < 0.01f) BeginFootwork("Run_Stop", false, pv, prevVel / pv);
                    else if (pv > 1.0f && pv <= 3.6f && target.sqrMagnitude < 0.01f) BeginFootwork("Walk_Stop", false, pv, prevVel / pv);
                    else if (pv < 0.4f && standT > 0.35f && target.magnitude > 4f) BeginFootwork("Run_Start", true, target.magnitude, target.normalized);
                    else if (pv < 0.4f && standT > 0.5f && target.magnitude > 0.6f && target.magnitude <= 4f) BeginFootwork("Walk_Start", true, target.magnitude, target.normalized);
                }
                bool footworkMoves = fwKey != null && StepFootwork(dt, target);
                standT = curVel.magnitude < 0.4f ? standT + dt : 0f;
                // standing about with nothing to fight: now and then look round or check the weapon
                if (fidgetEnd > Time.time && (target.sqrMagnitude > 0.01f || castLock > 0)) { rig.Clear(); fidgetEnd = 0; }
                // (scanned bodies: the calm idle is itself a long captured stand with its own glances and shifts;
                // the weapon packs' fidgets are fighting stances, so they don't play out of a fight)
                if (local && rig.mx == null && standT > fidgetWait && !rig.Busy && castLock <= 0 && Time.time > fidgetEnd + 2f && !EnemyNear(14f))
                {
                    string fk = Random.value < 0.5f ? "Idle_Fidget_A" : "Idle_Fidget_B";
                    var real = rig.Resolve(fk);
                    if (real != null)
                    {
                        rig.Play(fk, 1f, 0.35f, true);
                        var cl = Art.Clip(real);
                        fidgetEnd = Time.time + (cl ? cl.length : 6f);
                    }
                    standT = 0; fidgetWait = Random.Range(9f, 16f);
                }
                // landing from a drop (ledges, hill edges): the knees take it
                float dy = transform.position.y - lastY;
                // a sudden step in the ground (stairs, ledges) while moving, not a smooth slope: step up or down onto it
                if (local && !rig.Busy && curVel.magnitude > 1f && Mathf.Abs(dy) > 0.15f && Mathf.Abs(dy) < 0.7f)
                {
                    bool run = curVel.magnitude > 3.6f;
                    if (dy > 0) rig.Play("Step_Up", run ? 1.4f : 1.0f, 0.06f, true);
                    else rig.Play(run ? "Step_Down_Run" : "Step_Down", run ? 1.3f : 1.2f, 0.06f, true);
                }
                if (dy < -1.5f || dy > 1.5f) fallDist = 0;   // teleported, not fallen
                else if (dy < -0.015f) fallDist -= dy;
                else
                {
                    if (local && fallDist > 0.7f && !rig.Busy)
                        rig.Play(curVel.magnitude > 2f ? "Land_Run" : "Land_Idle", 1.3f, 0.06f, true);
                    fallDist = 0;
                }
                lastY = transform.position.y;
                if (!footworkMoves) curVel = Vector3.MoveTowards(curVel, target, accel * dt);
                vel = curVel;
                rig.accel = (curVel - prevVel) / Mathf.Max(dt, 1e-4f);
                if (strafe)
                {
                    // locked on: keep facing the target and walk around it
                    var to = Flat(locked.transform.position - Pos);
                    if (to.sqrMagnitude > 0.1f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 540 * dt);
                }
                else if (move.sqrMagnitude > 0.01f && castLock <= 0)
                {
                    float targetYaw = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                    yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, (sprinting ? 480 : 720) * dt);
                }
                // skidding to a stop from a run: a puff of dust
                if (prevVel.magnitude > 6f && curVel.magnitude < prevVel.magnitude - 0.25f && target.sqrMagnitude < 0.01f && Time.time > skidFxAt)
                {
                    skidFxAt = Time.time + 0.6f;
                    Vfx.Impact(Pos + Vector3.up * 0.35f + Flat(prevVel).normalized * 0.4f, Vector3.up, ImpactKind.Dust, 6);
                }
            }
            // the step into a swing (not into an enemy already in your face)
            if (lungeT > 0 && rollT <= 0 && dashT <= 0 && !EnemyRightAhead(lungeDir)) vel += lungeDir * 2.4f * Mathf.Clamp01(lungeT / 0.14f);
            if (cc.enabled)
            {
                cc.Move((vel + Vector3.down * 4f) * dt);
                if (transform.position.y < -2f || transform.position.y > 1f) { var p = transform.position; p.y = 0; Teleport(p); }
            }
            PushOutOfEnemies();
            if (turnToT > 0) { turnToT -= dt; yaw = Mathf.MoveTowardsAngle(yaw, turnTo, 1500f * dt); }
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            bool moving = vel.sqrMagnitude > 0.3f;
            anim = down ? (byte)3 : rollT > 0 ? (byte)2 : moving ? (byte)1 : (byte)0;
            BaseAnim(moving, vel.magnitude);

            // tired: heavy breathing now and then
            if (rig.fatigue > 0.7f && Time.time > breathAt) { breathAt = Time.time + 3.5f; Sfx.Play("breath", Pos, 0.22f); }
        }

        bool EnemyRightAhead(Vector3 dir)
        {
            foreach (var e in Game.I.enemies.Values)
            {
                if (!e || !e.Alive) continue;
                var to = Flat(e.transform.position - Pos);
                if (to.magnitude < 0.9f + e.def.radius && Vector3.Dot(to.normalized, dir) > 0.5f) return true;
            }
            return false;
        }

        void PushOutOfEnemies()
        {
            if (rollT > 0 || dashT > 0) return;
            foreach (var e in Game.I.enemies.Values)
            {
                if (!e || e.state == 5) continue;
                var d = Flat(Pos - e.transform.position);
                float min = 0.38f + e.def.radius;
                if (d.sqrMagnitude < min * min && d.sqrMagnitude > 1e-4f)
                {
                    var push = d.normalized * (min - d.magnitude);
                    if (cc.enabled) cc.Move(push);
                }
            }
        }

        public string poseLoop;   // victory pose held at the end of a won run

        /// <summary>Per-class calm idle (menu) and victory flourish + held pose.</summary>
        // standing about out of a fight: relaxed, arms down (Knight: shield resting); fight stances are def.idle
        public static string CalmIdle(HeroClass c) => "Calm_Idle_Loop";
        public static string Flourish(HeroClass c) => c switch { HeroClass.Knight => "Flourish_Knight", HeroClass.Pyromancer => "Flourish_Pyro", HeroClass.Rogue => "Sword_Light_D", _ => "Idle_Rail_Call" };

        public void Celebrate()
        {
            if (down || !rig) return;
            rig.Play(Flourish(def.id), 0.9f, 0.1f, true);
            poseLoop = CalmIdle(def.id);
            Vfx.ElementBurst(Pos + Vector3.up * 1.2f, def.id == HeroClass.Pyromancer ? Elem.Fire : Elem.Holy, 1.2f);
        }

        public bool sprinting, backstep;
        float standT, footworkAt, stopEnd, fidgetEnd, fidgetWait = 10f, lastY, fallDist;
        public float exhaustedT;   // ran out of stamina: slower swings, hits land harder
        Vector3 lastWaterPos;
        Vector3 curVel; float skidFxAt, actionAt;
        Vector3 lastAnimPos;

        /// <summary>Faint afterimage while the dodge's invulnerability lasts.</summary>
        /// <summary>Parry (guard raised just in time) or perfect dodge: time slows, the attacker reels, a counter is ready.</summary>
        void Counter(Vector3 from, bool parry)
        {
            riposteT = 1.6f;
            Fx.Num(Pos + Vector3.up * 2.3f, parry ? "PARRY" : "PERFECT DODGE", new Color(1f, 0.9f, 0.5f), 1.3f);
            if (local) { if (parry) { RunStats.parries++; Feats.Add("parries"); } else { RunStats.perfectDodges++; Feats.Add("pdodges"); } }
            if (parry)
            {
                var sp = Pos + Vector3.up * 1.2f + Flat(from - Pos).normalized * 0.5f;
                Vfx.Sparks(sp, new Color(1f, 0.9f, 0.6f), 9f, 40, 1f, Flat(sp - from) + Vector3.up * 0.4f, 140);
                Fx.Light(sp, new Color(1f, 0.85f, 0.5f), 6, 6, 0.2f);
                Sfx.Play("metal", Pos, 1f);
            }
            else
            {
                stamina = Mathf.Min(maxStamina, stamina + DodgeCost * 0.5f);
                Vfx.Sparks(rig.Center, new Color(0.7f, 0.85f, 1f), 4f, 24, -0.2f);
                Sfx.Play("chime", Pos, 0.5f);
            }
            Game.I.SlowMo(0.3f, 0.45f);
            Game.I.cam.Kick(Flat(Pos - from), 0.12f);
            // the attacker reels (host decides)
            Enemy best = null; float bd = 4.5f;
            foreach (var e in Game.I.enemies.Values)
            {
                if (!e || !e.Alive) continue;
                float d = Flat(e.transform.position - from).magnitude;
                if (d < bd) { bd = d; best = e; }
            }
            if (best) Game.I.SendParry(best.id, parry);
        }

        /// <summary>Finisher / heavy / counter: a brighter, wider arc; the heavy one cracks the floor.</summary>
        void BigSwingFx(Vector3 pos, Vector3 dir, AbilityDef ab, int variant)
        {
            if (ab.fx == Eff.Cone)
            {
                if (variant == 3)
                {
                    var at = pos + dir * Mathf.Min(1.6f, ab.range * 0.7f);
                    Game.I.After(0.12f, () => { Vfx.Explosion(at, ab.range * 0.7f, Elem.Earth, 0.6f); if (local) Game.I.cam.Shake(0.25f); });
                }
            }
            Sfx.Play(variant == 3 ? "boom" : "swing", pos, variant == 3 ? 0.5f : 0.9f);
        }

        // ------------------------------------------------------------ footsteps: prints, dust, splashes

        float printDist; bool printLeft;
        float breathAt;
        void Footsteps(float moved)
        {
            if (moved > 1f) return;   // teleport
            printDist += moved;
            float stride = sprinting ? 0.95f : 0.75f;
            if (printDist < stride) return;
            printDist = 0; printLeft = !printLeft;
            var b = Sky.current;
            if (b == null) return;
            // the step you hear depends on the ground; armour clinks on the heavy classes
            bool wet = wading || Decals.InPuddle(Pos);
            string stepSnd = wet ? "step_water" : Sfx.Surface(Pos);
            Sfx.Play(stepSnd, Pos, (sprinting ? 0.2f : 0.13f) * (local ? 1f : 0.8f));
            if ((def.id == HeroClass.Knight || def.id == HeroClass.Warden) && Random.value < 0.5f) Sfx.Play("clank", Pos, 0.08f);
            var f = Flat(transform.forward); var r = Vector3.Cross(Vector3.up, f);
            var at = Pos + r * (printLeft ? -0.12f : 0.12f);
            float fyaw = transform.eulerAngles.y;
            if (Decals.InPuddle(at) || (b.weather == Weather.Rain && Random.value < 0.15f))
            {
                // splash
                Vfx.Sparks(at + Vector3.up * 0.05f, new Color(0.7f, 0.75f, 0.8f), 2f, 8, 1.6f, Vector3.up, 70);
                return;
            }
            switch (b.look)
            {
                case Area.Frostpeak:
                    Decals.Footprint(at, fyaw, new Color(0.42f, 0.47f, 0.55f, 0.75f), 30f);
                    if (Random.value < 0.5f) Vfx.Impact(at + Vector3.up * 0.15f, Vector3.up, ImpactKind.Dust, 4);
                    break;
                case Area.Marsh: case Area.Forest:
                    Decals.Footprint(at, fyaw, new Color(0.09f, 0.07f, 0.05f, 0.7f), 25f);
                    break;
                default:
                    if (sprinting || Random.value < 0.3f) Vfx.Impact(at + Vector3.up * 0.15f, Vector3.up, ImpactKind.Dust, 4);
                    break;
            }
        }

        // ------------------------------------------------------------ swept melee: the blade's real path decides the hits

        float sweepT, sweepEnd, sweepFrom; AbilityDef sweepAb; Vector3 sweepDir;
        Vector3 prevHand, prevTip; bool sweepHas;
        readonly HashSet<int> sweptIds = new HashSet<int>();

        void BeginSweep(AbilityDef ab, Vector3 dir)
        {
            sweepAb = ab; sweepDir = dir; sweepT = 0; sweepHas = false;
            sweepEnd = Mathf.Clamp(ab.lockTime + 0.1f, 0.3f, 0.65f);
            sweepFrom = 0.05f;
            sweptIds.Clear();
        }

        void LateUpdate_Sweep()
        {
            if (sweepAb == null || !local) return;
            sweepT += Time.deltaTime;
            Vector3 hand = rig.HandPos, tip = rig.WeaponTip;
            if (sweepT >= sweepFrom)
            {
                if (!sweepHas) { prevHand = hand; prevTip = tip; sweepHas = true; }
                // the blade between the hand and the tip, swept from last frame to this one
                foreach (var e in new List<Enemy>(Game.I.enemies.Values))   // a hit can kill (and remove) an enemy
                {
                    if (!e || !e.Alive || sweptIds.Contains(e.id)) continue;
                    float r = e.def.radius + (rig.ShortWeapon ? 0.45f : 0.28f), top = e.rig.height + 0.2f;   // daggers: a little more reach for the trace
                    var c = e.transform.position;
                    bool hit = false;
                    for (int a = 0; a <= 3 && !hit; a++)
                    {
                        float ta = a / 3f;
                        var h = Vector3.Lerp(prevHand, hand, ta); var t = Vector3.Lerp(prevTip, tip, ta);
                        for (int b = 0; b <= 4 && !hit; b++)
                        {
                            var p = Vector3.Lerp(h, t, b / 4f);
                            if (p.y > c.y - 0.1f && p.y < c.y + top && Flat(p - c).sqrMagnitude < r * r) hit = true;
                        }
                    }
                    if (hit) SweepHit(e);
                }
                prevHand = hand; prevTip = tip;
            }
            if (sweepT >= sweepEnd)
            {
                // point-blank backup: an enemy pressed right in front still gets hit even if the clip's arc misses it
                foreach (var e in new List<Enemy>(Game.I.enemies.Values))   // a hit can kill (and remove) an enemy
                {
                    if (!e || !e.Alive || sweptIds.Contains(e.id)) continue;
                    var to = Flat(e.transform.position - Pos);
                    if (to.magnitude < sweepAb.range * 0.75f + e.def.radius && Vector3.Angle(sweepDir, to) < 45f) SweepHit(e);
                }
                sweepAb = null;
            }
        }

        void SweepHit(Enemy e)
        {
            bool first = sweptIds.Count == 0;
            sweptIds.Add(e.id);
            Game.I.SendSwingHit(e.id);
            if (first)
            {
                float big = sweepAb != null && sweepAb.damage > Ability(0).damage * 1.5f ? 2f : 1f;
                Game.I.HitStop(0.045f * big);
                Game.I.cam.Shake(0.06f * big);
                Game.I.cam.Kick(sweepDir, 0.08f * big);
            }
        }

        void IFrameFx()
        {
            dodgeStartT = Time.time;
            var at = rig.Center;
            Vfx.Sparks(at, new Color(0.7f, 0.85f, 1f), 1.5f, 10, -0.2f);
        }

        Vector3 animVel;

        void BaseAnim(bool moving, float speed)
        {
            if (down) return;
            if (!moving && poseLoop != null) { rig.moving = false; rig.Loop(poseLoop); return; }
            bool caster = def.id == HeroClass.Pyromancer;
            // the real ground speed (smoothed), so the legs match what the body does, for local and remote heroes
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var mv = Flat(transform.position - lastAnimPos); lastAnimPos = transform.position;
            if (mv.magnitude > 3f) mv = Vector3.zero;   // a teleport
            animVel = Vector3.Lerp(animVel, mv / dt, 1f - Mathf.Exp(-dt * 14f));
            if (moving) Footsteps(mv.magnitude);
            rig.moving = animVel.magnitude > 0.35f;
            string idle = guardT > 0 && def.id == HeroClass.Knight ? "Guard_Loop" : Game.I.enemiesNear(Pos, 14f, true) ? def.idle : CalmIdle(def.id);
            var set = def.id == HeroClass.Knight && guardT > 0 ? CharacterRig.LocoSet.Shield : CharacterRig.LocoSet.Human;
            // free running (no lock-on, no guard, not casting) always faces where it goes: while the body swings round
            // into a new direction the legs already run forward, instead of side-stepping and crossing for a few frames
            var legVel = animVel;
            bool freeRun = Game.I.cam.Locked == null && guardT <= 0 && castLock <= 0 && !ChargingNow;
            if (freeRun && legVel.sqrMagnitude > 0.04f) legVel = Flat(transform.forward).normalized * legVel.magnitude;
            rig.Locomote(set, legVel, idle);
            rig.SetGhost(vanishT > 0);
        }

        // ------------------------------------------------------------ combos, heavy, counters

        const float ChargeStart = 0.3f;
        bool holdingAttack; float holdT, chargeFx, lastSwingT; int comboStep;
        public float riposteT;               // after a parry or perfect dodge: the next basic attack is a counter
        float dodgeStartT = -9, guardStartT = -9;
        public bool ChargingNow => holdingAttack && holdT >= ChargeStart;
        public float LastSwingAge => Time.time - lastSwingT;

        /// <summary>Basic attack variants: 0 first swing, 1 second, 2 combo finisher, 3 charged heavy, 4 counter.</summary>
        public static AbilityDef Vary(AbilityDef ab, int v)
        {
            if (v <= 0) return ab;
            var a = ab.Clone();
            switch (v)
            {
                case 1: a.damage *= 1.1f; break;
                case 2: a.damage *= 1.7f; a.stun = Mathf.Max(a.stun, 0.25f);
                    if (a.fx == Eff.Cone) { a.range += 0.4f; a.radius += 30f; } else a.radius *= 1.6f; break;
                case 3: a.damage *= 2.4f; a.stun = Mathf.Max(a.stun, 0.5f);
                    if (a.fx == Eff.Cone) { a.range += 0.7f; a.radius += 50f; }
                    else if (a.fx == Eff.Bolt) { a.fx = Eff.Fireball; a.radius = 2.2f; a.fire = true; }
                    break;
                case 4: a.damage *= 2.6f; if (a.fx == Eff.Cone) a.radius += 20f; break;
            }
            return a;
        }

        /// <summary>Swing used for the finisher / heavy / counter of each class.</summary>
        string VariantClip(int v) => (def.id, v) switch
        {
            (HeroClass.Knight, 2) => "Sword_Heavy_C", (HeroClass.Knight, 3) => "Sword_GroundPound", (HeroClass.Knight, 4) => "Sword_Heavy_A",
            (HeroClass.Rogue, 2) => "Sword_Light_D", (HeroClass.Rogue, 3) => "Sword_UpperCut", (HeroClass.Rogue, 4) => "Sword_Light_Combo",
            (HeroClass.Warden, 2) => "Sword_Regular_C", (HeroClass.Warden, 3) => "Sword_Heavy_D", (HeroClass.Warden, 4) => "Sword_Heavy_B",
            (HeroClass.Pyromancer, _) => "Spell_Simple_Shoot",
            _ => null,
        };

        float lungeT; Vector3 lungeDir; float sweepStartAt; float turnTo, turnToT;
        static float comboFade(int variant) => variant == 0 ? 0.12f : 0.09f;

        void Charging(float dt)
        {
            // first frame of the charge: wind the swing back slowly
            if (chargeFx <= 0)
            {
                // wind the heavy blow back and hold it at the top until the button is let go
                var hc = VariantClip(3) ?? "Sword_Attack";
                if (ClipInfo.Get(rig.Resolve(hc) ?? hc).contact > 0) rig.PlayStrike(hc, 0.55f, false, 1f, 0.14f, true);
                else rig.Play(hc, 0.12f, 0.1f);
                Sfx.Play("swing", Pos, 0.25f);
            }
            chargeFx += dt;
            float k = Mathf.Clamp01((holdT - ChargeStart) / 0.6f);
            if (Mathf.Repeat(chargeFx, 0.12f) < dt) Vfx.Sparks(rig.WeaponTip, Color.Lerp(new Color(1f, 0.85f, 0.6f), def.color, 0.3f), 1f + k * 2f, 3 + Mathf.RoundToInt(k * 5), -0.2f);
            if (k >= 1f && chargeFx - dt < 0.6f + ChargeStart && chargeFx >= 0.6f) Fx.Light(rig.WeaponTip, new Color(1f, 0.8f, 0.5f), 3f, 3f, 0.25f);   // fully charged
        }

        void TryCast(int slot, int variant = -1)
        {
            var ab = Ability(slot);
            if (cd[slot] > 0) return;
            if (slot == 0 && castLock > 0.1f) return;
            if (slot == 0)
            {
                if (variant < 0)
                {
                    comboStep = Time.time - lastSwingT < 1.1f ? comboStep + 1 : 0;
                    if (comboStep > 2) comboStep = 0;
                    variant = comboStep;
                }
                if (riposteT > 0 && variant != 3) { variant = 4; riposteT = 0; }
                if (variant >= 2) comboStep = -1;   // the chain starts over after a finisher, heavy or counter
                lastSwingT = Time.time;
                ab = Vary(ab, variant);
            }
            else variant = 0;
            if (slot == 0) { swingsTotal++; if (variant == 3) heavyTotal++; } else abilityUses++;
            var g = Game.I;
            Vector3 pos = Pos;
            Vector3 aim = testAim ?? g.cam.AimPoint(Mathf.Max(ab.range, 3f), this);
            Vector3 dir = Flat(aim - pos);
            if (dir.sqrMagnitude < 0.01f) dir = Flat(transform.forward);
            dir.Normalize();
            int target = g.cam.Locked ? g.cam.Locked.id : 0xFFFF;
            float mul = slot == 0 ? 1f : g.cdMul * (1f - 0.04f * Shop.Power(Up.Focus, Lv(Up.Focus))) * (1f - Skills.Sum(info, n => n.cdr)) * (info.Has(R.Hourglass) ? 0.85f : 1f) * (slot == 4 && info.Has(R.EchoStone) ? 0.7f : 1f);
            // swings and spells cost stamina; with too little you still swing, but slow and open
            float cost = slot == 0 ? variant switch { 2 => 10f, 3 => 18f, 4 => 0f, _ => 6f } : slot == 4 ? 0f : 8f;
            if (slot == 0 && variant < 3) cost *= Mathf.Clamp(ab.cooldown / 0.6f, 0.45f, 1f);   // quick weapons: cheaper swings
            bool tired = stamina < cost;
            stamina = Mathf.Max(0f, stamina - cost);
            if (cost > 0) staminaWait = Mathf.Max(staminaWait, 0.6f);
            if (tired) { exhaustedT = 1.5f; Fx.Num(Pos + Vector3.up * 2.2f, "exhausted", new Color(0.8f, 0.75f, 0.55f), 0.7f); }
            cd[slot] = ab.cooldown * mul * (variant == 2 ? 1.35f : variant == 3 ? 1.5f : 1f) * (tired ? 1.3f : 1f);
            cdMax[slot] = cd[slot];
            castLock = ab.lockTime * (variant == 2 || variant == 3 ? 1.4f : 1f) * (tired ? 1.4f : 1f);
            // turn into the attack fast, but as a turn (the body visibly swings round), not a snap
            turnTo = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; turnToT = 0.25f;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, turnTo)) < 25f || ab.fx == Eff.Dash || ab.fx == Eff.Blink) { yaw = turnTo; turnToT = 0; }
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            // owner-side movement and buffs
            switch (ab.fx)
            {
                case Eff.Dash:
                    dashDir = dir; dashT = 0.24f; dashSpeed = ab.range / 0.24f; iframeT = 0.3f; break;
                case Eff.Blink:
                    {
                        var move = Controls.Move(g.cam.Yaw);
                        var bd = move.sqrMagnitude > 0.01f ? move.normalized : dir;
                        float dist = ab.range;
                        if (Physics.SphereCast(pos + Vector3.up, 0.4f, bd, out var hit, dist, Layers.SolidMask)) dist = Mathf.Max(0, hit.distance - 0.5f);
                        Teleport(pos + bd * dist);
                        iframeT = 0.25f;
                        break;
                    }
                case Eff.Guard: guardT = ab.duration; guardStartT = Time.time; break;
                case Eff.Taunt: tauntT = ab.duration; break;
                case Eff.Vanish: vanishT = ab.duration; break;
                case Eff.Spin: spinT = ab.duration; spinTick = 0; break;
            }
            lastAim = aim + Vector3.up * 1.2f;
            bool swept = slot == 0 && ab.fx == Eff.Cone && rig.HasWeapon;
            if (swept) BeginSweep(ab, dir);
            // a thrown spell, flask or hook leaves the hand when the hand throws it (the capture's fastest moment), for
            // the host's damage as well as what you see; until then the chest and arm wind up toward the target
            float rel = ReleaseDelay(ab, slot, variant);
            int packedCast = slot | (variant << 4) | (swept ? 128 : 0);
            if (rel > 0f) { var p0 = pos; Game.I.After(rel, () => { if (this && !down) g.SendCast(packedCast, Pos, dir, aim, target); }); }
            else g.SendCast(packedCast, pos, dir, aim, target);
            CastVisual(slot | (variant << 4), pos, dir, aim, target);
            if (swept) { sweepFrom = Mathf.Max(0.02f, sweepStartAt); sweepEnd = sweepFrom + 0.3f; }
            if (ab.fx != Eff.Vanish && (ab.damage > 0) && vanishT > 0) vanishT = 0.05f; // the hit consumes stealth (host saw it)
        }

        void SpinTick(float dt)
        {
            spinT -= dt;
            spinTick -= dt;
            if (spinTick <= 0) { spinTick = 0.5f; rig.Play(swing++ % 2 == 0 ? "Sword_Regular_A" : "Sword_Regular_B", 2.2f, 0.05f); Fx.Slash(Pos, Flat(transform.forward), 4f, 360, new Color(0.6f, 0.9f, 0.6f, 0.5f)); Sfx.Play("swing", Pos, 0.6f); }
            yaw += 900 * dt;
        }

        void TryInteract()
        {
            var g = Game.I;
            if (g.InCamp) { var st = g.camp.Near(Pos); if (st != null) { Sfx.Ui(Sfx.Has("ui_open") && st.cls == (HeroClass)255 && st.name != "The descent" ? "ui_open" : "click"); st.use(); } return; }
            var pt = g.FindInteract(Pos, out _);
            var lore = g.FindLore(Pos);
            if (lore != null && (pt == null || Flat(lore.t.position - Pos).magnitude < Flat(pt.t.position - Pos).magnitude))
            {
                // pages are personal: everyone reads their own
                lore.taken = true;
                foreach (var rr in lore.t.GetComponentsInChildren<Renderer>()) if (rr.name.Contains("Cube") && rr.transform.localScale.y < 0.02f) rr.enabled = false;
                Lore.Find(lore.page);
                Sfx.Ui("click");
                return;
            }
            if (pt == null) return;
            var r = g.castle.rooms[pt.room];
            if (r.type == RoomType.Smithy)
            {
                int cost = Sim.SmithCost(info, pt.opt);
                if (cost < 0) { Sfx.Ui("click"); return; }
                if (!Camp.Spend(cost)) { g.Notice("Not enough souls", 2f); Sfx.Ui("click"); return; }
                Sfx.Play("metal", Pos, 0.8f);
                Feats.Add("smith");
            }
            if (r.type == RoomType.Merchant)
            {
                // souls are each player's own: pay here, the host hands out the goods
                if (!Camp.Spend(Sim.MerchantCost[pt.opt])) { g.Notice("Not enough souls", 2f); Sfx.Ui("click"); return; }
                Sfx.Ui("chime");
            }
            g.SendInteract(pt.room, pt.opt);
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        bool ConeHits(Vector3 pos, Vector3 dir, AbilityDef ab)
        {
            foreach (var e in Game.I.enemies.Values)
            {
                if (!e || !e.Alive) continue;
                var to = Flat(e.transform.position - pos);
                if (to.magnitude < ab.range + e.def.radius && (to.magnitude < 0.6f || Vector3.Angle(dir, to) < ab.radius * 0.5f + 10f)) return true;
            }
            return false;
        }

        IEnumerable<Vector3> SplitDirs(Vector3 d)
        {
            yield return d;
            if (!info.Has(R.SplitShot)) yield break;
            yield return Quaternion.Euler(0, 12, 0) * d;
            yield return Quaternion.Euler(0, -12, 0) * d;
        }

        /// <summary>Animation debug log: this hero's movement state (velocity, sprint, roll, guard, cast lock, lock-on, stamina, local or remote).</summary>
        public string Telemetry() => System.FormattableString.Invariant(
            $"{(local ? 1 : 0)},{curVel.x:0.00},{curVel.z:0.00},{(sprinting ? 1 : 0)},{rollT:0.00},{guardT:0.00},{castLock:0.00},{(Game.I.cam.Locked ? 1 : 0)},{stamina:0},{yaw:0.0}");

        public void Teleport(Vector3 p)
        {
            p.y = 0;
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = p;
            cc.enabled = was && local;
        }

        // ------------------------------------------------------------ visuals for any hero's cast

        /// <summary>Seconds from starting a thrown cast to its release: the clip's fastest hand moment at the cast's speed.</summary>
        float ReleaseDelay(AbilityDef ab, int slot, int variant)
        {
            if (ab.fx != Eff.Bolt && ab.fx != Eff.Fireball && ab.fx != Eff.BurnZone && ab.fx != Eff.OilZone && ab.fx != Eff.Smoke && ab.fx != Eff.Hook) return 0f;
            string clip = ab.anim;
            if (slot == 0 && variant >= 2 && VariantClip(variant) is string vc && Art.HasClip(vc)) clip = vc;
            string real = rig.Resolve(clip) ?? clip;
            var cl = Art.Clip(real); if (!cl) return 0f;
            float spd = slot == 0 ? Mathf.Clamp(1.1f / Mathf.Max(0.2f, ab.cooldown), 1f, 2.4f) : 1.2f;
            var ci = ClipInfo.Get(real);
            float at = (ci.contact > 0 ? ci.contact : cl.length * 0.45f) / spd;
            return Mathf.Clamp(at, 0.08f, slot == 0 ? 0.28f : 0.45f);   // the basic bolt stays quick
        }

        /// <summary>Where a thrown cast leaves from: the throwing hand (the chest if the body has none).</summary>
        Vector3 ThrowFrom(Vector3 pos, Vector3 d) => rig.handR ? rig.handR.position + d * 0.15f : pos + Vector3.up * 1.35f + d * 0.5f;

        public void CastVisual(int packed, Vector3 pos, Vector3 dir, Vector3 aim, int target)
        {
            int slot = packed & 15, variant = (packed >> 4) & 7;
            bool sweptCast = (packed & 128) != 0;
            var ab = slot == 0 ? Vary(Ability(0), variant) : Ability(slot);
            float spd = slot == 0 ? Mathf.Clamp(1.1f / Mathf.Max(0.2f, ab.cooldown), 1f, 2.4f) : 1.2f;
            if (!local) { yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; transform.rotation = Quaternion.Euler(0, yaw, 0); }
            string clip = ab.anim;
            if (ab.anims != null && ab.anims.Length > 0) clip = ab.anims[swing++ % ab.anims.Length];
            if (slot == 0 && variant >= 2 && VariantClip(variant) is string vc && Art.HasClip(vc)) clip = vc;
            if (slot == 0 && variant >= 2) BigSwingFx(pos, dir, ab, variant);
            if (clip == "Crouch_Idle_Loop") clip = "Interact";
            string real = rig.Resolve(clip) ?? clip;   // the clip this body actually plays (Mixamo style or UAL)
            var cl = Art.Clip(real);
            float strikeIn = 0f;
            bool melee = slot == 0 && ab.fx == Eff.Cone && cl;
            if (melee)
            {
                // the blow lands when the blade is moving fastest in the clip; quick weapons get there sooner,
                // heavy finishers take their time, and the follow-through runs on until the next swing blends in
                var ci = ClipInfo.Get(real);
                float nat = ci.contact > 0 ? ci.contact : cl.length * 0.4f;
                float hurry = variant >= 2 ? 1.0f : 1.25f;
                float w = Mathf.Clamp(nat / hurry, 0.1f, Mathf.Max(0.16f, ab.cooldown * (variant >= 2 ? 0.75f : 0.55f)));
                float rec = Mathf.Clamp((cl.length * 0.92f - nat) / Mathf.Max(0.2f, ab.cooldown * (variant == 2 ? 1.35f : 1f) - w + 0.25f), 0.85f, 2.2f);
                float startAt;
                if (local && variant == 3 && rig.StrikeHeld) { rig.ReleaseStrike(rec); startAt = 0.02f; }
                // the whole body swings (feet planted, a step in from the clip's root): the player's logs showed every
                // upper-body swing over running legs as the thing that looked wrong
                else startAt = rig.PlayStrike(clip, w, true, rec, comboFade(variant));
                strikeIn = startAt;
                if (local) sweepStartAt = startAt;
                // a small step into the blow
                if (local && variant != 3) { lungeT = 0.14f; lungeDir = dir; }
            }
            else
            {
                if (slot == 0 && cl) spd = Mathf.Clamp(cl.length * 0.55f / Mathf.Max(0.2f, ab.cooldown), 0.9f, 2.4f);
                rig.Play(clip, spd, 0.1f, true);
            }
            actionAt = Time.time;
            var col = def.color;
            switch (ab.fx)
            {
                case Eff.Cone:
                    if (local && !sweptCast && ConeHits(pos, dir, ab))
                    {
                        float big = variant >= 2 ? 2f : 1f;
                        Game.I.HitStop(0.045f * big);
                        Game.I.cam.Shake(0.06f * big);
                        Game.I.cam.Kick(dir, 0.08f * big);
                    }
                    {
                        // no painted arc: the blade's own trail shows the swing. The whoosh comes with the blow, not the wind-up.
                        if (!rig.HasWeapon) Fx.Slash(pos, dir, ab.range + (info.Has(R.WideArc) ? 0.6f : 0f), ab.radius + (info.Has(R.WideArc) ? 40f : 0f), new Color(col.r, col.g, col.b, 0.35f));
                        string wh = def.id == HeroClass.Rogue && variant < 2 ? "whoosh_light" : def.id == HeroClass.Knight || def.id == HeroClass.Warden || variant >= 2 ? "whoosh_heavy" : "swing";
                        var hp = pos; bool grunt = variant >= 2;
                        Game.I.After(Mathf.Max(0f, strikeIn), () => { Sfx.Play(wh, hp, 0.7f); if (grunt) Sfx.Voice(rig.Voice("grunt"), hp, 0.45f, 0.7f, 0.8f, 2.5f); });
                    }
                    break;
                case Eff.Bolt:
                    Game.I.After(ReleaseDelay(ab, slot, variant), () =>
                    {
                        if (!this) return;
                        foreach (var d in SplitDirs(dir))
                            Projectile.Visual(ThrowFrom(pos, d), d, 26f, ab.range, new Color(1f, 0.5f, 0.15f), 0.25f, null);
                        Sfx.Play("fire", Pos, 0.45f);
                    });
                    break;
                case Eff.Fireball:
                    if (rig.handR) Vfx.ElementBurst(rig.handR.position, Elem.Fire, 0.6f);   // the flame gathers in the hand
                    Game.I.After(ReleaseDelay(ab, slot, variant), () =>
                    {
                        if (!this) return;
                        foreach (var d in SplitDirs(Flat(aim - Pos).normalized))
                            Projectile.Visual(ThrowFrom(pos, d), d, 20f, Vector3.Distance(Flat(Pos), Flat(aim)), new Color(1f, 0.45f, 0.1f), 0.8f,
                                p => { Vfx.Explosion(p, ab.radius, Elem.Fire, 1.35f); Vfx.Shockwave(p, ab.radius * 0.7f, new Color(1f, 0.55f, 0.2f)); Sfx.Play("boom", p, 0.8f); });
                        Sfx.Play("fire", Pos, 0.7f);
                    });
                    break;
                case Eff.Dash:
                    Fx.Burst(pos + Vector3.up, col * 0.8f, 1f, 20, 0.4f);
                    {
                        var end = pos + Flat(dir).normalized * ab.range * 0.85f;
                        if (def.id == HeroClass.Rogue)
                        {
                            // shadow step: gone in smoke, back out of smoke, a dark streak between
                            Vfx.ElementBurst(pos + Vector3.up, Elem.Shadow, 1.4f);
                            for (int k = 1; k <= 4; k++) { var at = Vector3.Lerp(pos, end, k / 5f); Game.I.After(0.05f * k, () => Vfx.ElementBurst(at + Vector3.up, Elem.Shadow, 0.7f)); }
                            Game.I.After(0.28f, () => Vfx.ElementBurst(end + Vector3.up, Elem.Shadow, 1.4f));
                        }
                        else
                        {
                            // shield bash: dust kicked up along the charge, a ringing impact at the end
                            Vfx.Impact(pos + Vector3.up * 0.2f, -Flat(dir), ImpactKind.Dust, 10);
                            Game.I.After(0.3f, () => { Vfx.Shockwave(end, 2.2f, new Color(0.9f, 0.85f, 0.7f)); Vfx.Sparks(end + Vector3.up * 1.1f, new Color(1f, 0.85f, 0.5f), 7f, 24); });
                        }
                    }
                    Sfx.Play(def.id == HeroClass.Knight ? "metal" : "roll", pos, 0.7f);
                    break;
                case Eff.Blink:
                    Vfx.ElementBurst(pos + Vector3.up, Elem.Fire, ab.radius * 0.5f);
                    Fx.Ring(pos, ab.radius, new Color(1f, 0.5f, 0.2f, 0.5f), 0.4f, true);
                    Decals.Add(DecalKind.Scorch, pos, ab.radius);
                    Sfx.Play("fire", pos, 0.8f);
                    break;
                case Eff.Taunt:
                    Fx.Ring(pos, ab.range, new Color(1f, 0.3f, 0.2f, 0.5f), 0.6f, true);
                    Sfx.Play("roar", pos, 0.35f);
                    break;
                case Eff.Guard:
                    Vfx.ElementBurst(pos + Vector3.up * 1.2f, Elem.Holy, 0.8f);
                    Sfx.Play("metal", pos, 0.7f);
                    break;
                case Eff.Slam:
                    Vfx.Explosion(pos, ab.radius, ab.fire ? Elem.Fire : Elem.Earth, 1.2f);
                    if (ab.radius > 4f) { Vfx.Shockwave(pos, ab.radius, def.id == HeroClass.Knight ? new Color(1f, 0.9f, 0.6f) : new Color(1f, 0.55f, 0.2f)); if (def.id == HeroClass.Knight) Vfx.Pillar(pos, new Color(1f, 0.9f, 0.6f), 2.2f, 0.8f); }
                    Sfx.Play("boom", pos, 1f);
                    if (local) { Game.I.cam.Shake(0.35f); Game.I.HitStop(0.09f); }
                    break;
                case Eff.Smoke:
                    Game.I.After(ReleaseDelay(ab, slot, variant), () =>
                    {
                        if (!this) return;
                        var d = Flat(aim - Pos).normalized;
                        Projectile.Visual(ThrowFrom(pos, d), d, 18f, Vector3.Distance(Flat(Pos), Flat(aim)), new Color(0.35f, 0.35f, 0.38f), 0.2f, null);
                    });
                    Sfx.Play("swing", pos, 0.6f);
                    break;
                case Eff.BurnZone: case Eff.OilZone: case Eff.Meteor:
                    if (ab.fx != Eff.Meteor)
                        Game.I.After(ReleaseDelay(ab, slot, variant), () =>
                        {
                            if (!this) return;
                            var d = Flat(aim - Pos).normalized;
                            Projectile.Visual(ThrowFrom(pos, d), d, 18f, Vector3.Distance(Flat(Pos), Flat(aim)),
                                ab.fx == Eff.OilZone ? new Color(0.25f, 0.2f, 0.1f) : new Color(1f, 0.5f, 0.15f), 0.3f, null);
                        });
                    if (ab.fx == Eff.Meteor)
                    {
                        // the meteor is called down from the sky: hands raised, a glow above, then it falls
                        Vfx.ElementBurst(pos + Vector3.up * 2.2f, Elem.Fire, 1.2f);
                        Fx.Telegraph(aim, ab.radius, 1f, new Color(1f, 0.4f, 0.1f, 0.8f));
                        Vfx.Meteor(aim, ab.radius, 1f, aim - pos);
                        Game.I.After(1f, () =>
                        {
                            Sfx.Play("boom", aim, 1f);
                            Sfx.Play("boom", aim, 0.8f);
                            var mh = Game.I.me?.hero;
                            if (mh && (mh.Pos - aim).magnitude < 30) { Game.I.cam.Shake(0.8f); if (local) Game.I.HitStop(0.06f); }
                        });
                    }
                    Sfx.Play(ab.fx == Eff.OilZone ? "swing" : "fire", pos, 0.6f);
                    break;
                case Eff.Vanish:
                    Vfx.ElementBurst(pos + Vector3.up, Elem.Shadow, 1.2f);
                    Sfx.Play("roll", pos, 0.5f);
                    break;
                case Eff.Spin:
                    Sfx.Play("swing", pos, 0.8f);
                    if (!local) { spinT = ab.duration; spinTick = 0; }
                    break;
                case Eff.Heal:
                    Fx.Ring(pos, ab.radius, new Color(1f, 0.9f, 0.5f, 0.35f), 0.8f, true);
                    Vfx.ElementBurst(pos + Vector3.up, Elem.Holy, 1.2f);
                    Vfx.Sparks(pos + Vector3.up * 0.2f, new Color(1f, 0.95f, 0.7f), 2.5f, Quality.preset == 0 ? 14 : 30, -0.9f);   // motes rising
                    Sfx.Play("heal", pos, 0.8f);
                    break;
                case Eff.Ward: case Eff.Sanctuary:
                    Sfx.Play("heal", pos, 0.8f);
                    Vfx.Pillar(pos, new Color(1f, 0.9f, 0.55f), ab.radius * (ab.fx == Eff.Sanctuary ? 0.5f : 0.3f), ab.fx == Eff.Sanctuary ? 1.6f : 0.8f);
                    Fx.Ring(new Vector3(pos.x, 0.04f, pos.z), ab.radius * 0.2f, new Color(1f, 0.9f, 0.55f, 0.5f), 0.7f).AddComponent<Grow>().Init(ab.radius, 0.4f);
                    break;
                case Eff.Hook:
                    Game.I.After(ReleaseDelay(ab, slot, variant), () =>
                    {
                        if (!this) return;
                        Projectile.Visual(ThrowFrom(pos, dir), dir, 40f, ab.range, new Color(0.7f, 0.7f, 0.75f), 0.12f, null);
                        Sfx.Play("metal", Pos, 0.6f);
                    });
                    break;
            }
        }

        void LateUpdate()
        {
            LateUpdate_Sweep();
            if (!local && spinT > 0) { spinT -= Time.deltaTime; spinTick -= Time.deltaTime; if (spinTick <= 0) { spinTick = 0.5f; rig.Play(swing++ % 2 == 0 ? "Sword_Regular_A" : "Sword_Regular_B", 2.2f, 0.05f); } }
        }

        // ------------------------------------------------------------ health (owner)

        // ------------------------------------------------------------ status effects (slow, poison, burn)

        public float slowT, poisonT, burnT;
        float dotT, dotAcc;
        ParticleSystem statusFx; HitFx statusShown;

        void Statuses(float dt)
        {
            slowT -= dt; poisonT -= dt; burnT -= dt;
            if (down) { slowT = poisonT = burnT = 0; }
            float dps = (poisonT > 0 ? 4f : 0f) + (burnT > 0 ? 5f : 0f);
            if (dps > 0 && !Game.I.godMode)
            {
                dotAcc += dps * dt; dotT -= dt;
                if (dotT <= 0)
                {
                    dotT = 1f;
                    int d = Mathf.FloorToInt(dotAcc); dotAcc -= d;
                    if (d > 0)
                    {
                        hp -= d;
                        Fx.Num(Pos + Vector3.up * 2.1f, d.ToString(), poisonT > 0 ? new Color(0.55f, 0.95f, 0.3f) : new Color(1f, 0.6f, 0.2f), 0.75f);
                        if (hp <= 0) GoDown();
                    }
                }
            }
            else { dotAcc = 0; dotT = 0.5f; }
            var want = burnT > 0 ? HitFx.Burn : poisonT > 0 ? HitFx.Poison : slowT > 0 ? HitFx.Slow : HitFx.None;
            if (want != statusShown)
            {
                statusShown = want;
                if (statusFx) { statusFx.Stop(); Destroy(statusFx.gameObject, 2f); statusFx = null; }
                if (want != HitFx.None)
                {
                    var col = want == HitFx.Burn ? new Color(1f, 0.5f, 0.15f) : want == HitFx.Poison ? new Color(0.45f, 0.9f, 0.25f) : new Color(0.6f, 0.85f, 1f);
                    statusFx = Fx.Aura(transform, col, want == HitFx.Burn);
                }
            }
        }

        public void ApplyStatus(HitFx fx)
        {
            switch (fx)
            {
                case HitFx.Slow: if (slowT <= 0) Fx.Num(Pos + Vector3.up * 2.4f, "slowed", new Color(0.6f, 0.85f, 1f), 0.7f); slowT = 2.5f; break;
                case HitFx.Poison: if (poisonT <= 0) Fx.Num(Pos + Vector3.up * 2.4f, "poisoned", new Color(0.55f, 0.95f, 0.3f), 0.7f); poisonT = 4f; break;
                case HitFx.Burn: if (burnT <= 0) Fx.Num(Pos + Vector3.up * 2.4f, "burning", new Color(1f, 0.6f, 0.2f), 0.7f); burnT = 3f; break;
            }
        }

        Vector3 lastFrom;   // where the last blow came from: hits and the fall go away from it

        public void TakeHit(int amount, Vector3 from, HitFx fx = HitFx.None)
        {
            lastFrom = from;
            if (down) return;
            if (Game.I.godMode) { if (iframeT <= 0 && rollT <= 0.1f) Game.I.godDamage += amount; return; }
            if (local && iframeT <= 0 && rollT <= 0.1f && amount > 0) { RunStats.damageTaken += amount; RunStats.hurtThisRoom = true; }
            if (iframeT > 0 || rollT > 0.1f)
            {
                if (Time.time - dodgeStartT < 0.25f && amount >= 5) Counter(from, false);
                else if (amount >= 10) Fx.Num(Pos + Vector3.up * 2.1f, "dodged", new Color(0.7f, 0.85f, 1f), 0.8f);
                return;
            }
            if (guardT > 0 && Time.time - guardStartT < 0.3f && amount > 0) { Counter(from, true); return; }
            if (fx != HitFx.None) ApplyStatus(fx);
            if (amount <= 0) return;
            float mul = 1f;
            if (guardT > 0)
            {
                // holding a guard costs stamina per blow; with none left the guard breaks
                if (stamina >= 10f) { mul *= 0.3f; stamina -= 10f; staminaWait = 0.6f; }
                else { guardT = 0; mul *= 0.8f; rig.Play("Hit_Knockback", 1.6f, 0.04f, true); castLock = Mathf.Max(castLock, 0.5f); Fx.Num(Pos + Vector3.up * 2.2f, "guard broken", new Color(1f, 0.6f, 0.4f), 0.8f); }
            }
            if (exhaustedT > 0) mul *= 1.15f;
            if (info.Has(R.StoneSkin)) mul *= 0.88f;
            if (info.gear[1].valid) mul *= info.gear[1].DamageTaken;
            foreach (var o in Game.I.players)
                if (o != info && o.Has(R.GuardianAngel) && o.hero && !o.hero.down && Flat(o.hero.Pos - Pos).magnitude < 7f) { mul *= 0.88f; break; }
            if (tauntT > 0) mul *= 0.6f;
            mul *= 1f - Skills.Sum(info, n => n.armor);
            foreach (var z in Game.I.zones.Values) if (z.kind == ZoneKind.Ward && Flat(z.pos - Pos).magnitude < z.radius) { mul *= 0.6f; break; }
            int dmg = Mathf.Max(1, Mathf.RoundToInt(amount * mul));
            hp -= dmg;
            rig.Flash();
            Fx.Num(Pos + Vector3.up * 2.1f, dmg.ToString(), new Color(1f, 0.3f, 0.25f), 1f);
            if (guardT <= 0) Vfx.Impact(Pos + Vector3.up * 1.2f, Flat(Pos - from), ImpactKind.Blood, dmg);
            if (guardT > 0) Sfx.Play("hit_metal", Pos, 0.8f); else if (dmg >= 12) Sfx.Voice(rig.Voice("pain"), Pos, 0.55f, 0.5f, 0.8f, 2.5f);
            if (guardT <= 0) Sfx.Play(def.id == HeroClass.Knight || def.id == HeroClass.Warden ? "hit_metal" : "hit_flesh", Pos, 0.45f);
            if (guardT > 0)
            {
                // the blow lands on the raised shield
                var sp = Pos + Vector3.up * 1.2f + transform.forward * 0.5f;
                Vfx.Sparks(sp, new Color(1f, 0.82f, 0.45f), 7f, 24, 1.3f, Flat(sp - from) + Vector3.up * 0.3f, 120);
                Fx.Light(sp, new Color(1f, 0.8f, 0.4f), 4, 3, 0.12f);
            }
            else
            {
                rig.Flinch(from, dmg * 0.8f);
                // a heavy blow staggers: a short stumble away from it, the swing in progress is lost
                if (dmg >= maxHp * 0.2f && rollT <= 0 && dashT <= 0)
                {
                    rig.Play("Hit_Knockback", 1.6f, 0.04f, true);
                    castLock = Mathf.Max(castLock, 0.35f);
                    curVel = Flat(Pos - from).normalized * 4f;
                }
            }
            if (dmg >= 15 && Random.value < 0.4f) Decals.Add(DecalKind.Blood, Pos + Random.insideUnitSphere * 0.4f, 0.45f + dmg * 0.01f);
            Game.I.cam.Shake(Mathf.Clamp01(dmg / 40f) * 0.4f + 0.08f);
            if (dmg >= 20) Game.I.HitStop(0.06f);
            if (hp <= 0 && info.Has(R.PhoenixFeather) && !phoenixUsed)
            {
                phoenixUsed = true;
                hp = maxHp * 0.3f;
                Fx.Burst(Pos + Vector3.up, new Color(1f, 0.55f, 0.15f), 2.5f, 70, 1f, 0.4f);
                Game.I.Notice("The Phoenix Feather burns away. You live!", 3);
                Sfx.Play("fire", Pos, 1f);
                return;
            }
            if (hp <= 0) GoDown();
            else if (castLock <= 0 && rollT <= 0 && dmg >= 25) rig.Struck(from, true, 1.3f, 0.06f, curVel.magnitude > 2.2f);
            else if (castLock <= 0 && rollT <= 0 && dmg >= 8) rig.Struck(from, false, 1.4f, 0.06f, curVel.magnitude > 2.2f);
        }

        // ---------------------------------------------------------------- captured starts and stops

        string fwKey; Vector2[] fwCurve; float fwT, fwDur, fwRate, fwLen; Vector3 fwDir; bool fwStart;

        bool BeginFootwork(string key, bool start, float speed, Vector3 dir)
        {
            var real = rig.Resolve(key);
            if (real == null || !FootworkCurves.Curves.TryGetValue(real, out var c)) return false;
            var clip = Art.Clip(real); if (!clip) return false;
            float h = Mathf.Max(0.3f, rig.height / 1.8f);
            // match speeds where the capture meets the game: a stop begins at the hero's speed, a start ends at it
            float clipSpeed = FootworkCurves.Speed(c, start ? 0.94f : 0.04f, clip.length) * h;
            if (clipSpeed < 0.3f) return false;
            fwRate = Mathf.Clamp(speed / clipSpeed, 0.9f, 2.2f);
            fwKey = key; fwCurve = c; fwLen = clip.length; fwDur = fwLen / fwRate; fwT = 0f; fwDir = dir; fwStart = start;
            // a walk start is a long capture (three seconds of shuffling): only its first steps
            if (key == "Walk_Start") fwDur = Mathf.Min(fwDur, 0.75f);
            rig.Play(key, fwRate, start ? 0.1f : 0.08f, true);
            footworkAt = Time.time + fwDur + 0.25f;
            return true;
        }

        /// <summary>The hero moves as the capture does; false when it ends or input takes over.</summary>
        bool StepFootwork(float dt, Vector3 target)
        {
            fwT += dt;
            bool input = target.sqrMagnitude > 0.01f;
            bool cancel = rollT > 0 || dashT > 0 || castLock > 0 || !rig.Busy
                          || (!fwStart && input)                                                   // set off again: the stop lets go
                          || (fwStart && (!input || Vector3.Dot(target.normalized, fwDir) < 0.7f)); // let go or turned away
            if (cancel || fwT >= fwDur)
            {
                if (cancel && rig.Busy && !(rollT > 0 || dashT > 0 || castLock > 0)) rig.Clear();
                fwKey = null;
                return false;
            }
            if (fwStart && input) fwDir = Vector3.Slerp(fwDir, target.normalized, Mathf.Clamp01(dt * 6f));   // steer a little
            float h = Mathf.Max(0.3f, rig.height / 1.8f);
            float spd = Mathf.Max(0f, FootworkCurves.Speed(fwCurve, fwT / (fwLen / fwRate), fwLen) * h * fwRate);
            curVel = fwDir * spd;
            if (fwStart) yaw = Mathf.Atan2(fwDir.x, fwDir.z) * Mathf.Rad2Deg;
            return true;
        }

        public void Heal(int amount)
        {
            if (down) return;
            amount = Omens.Heal(amount);
            float before = hp;
            hp = Mathf.Min(maxHp, hp + amount);
            int got = Mathf.RoundToInt(hp - before);
            if (got > 0) Fx.Num(Pos + Vector3.up * 2.1f, "+" + got, new Color(0.5f, 1f, 0.5f), 0.9f);
        }

        void GoDown()
        {
            hp = 0; down = true;
            if (local) RunStats.falls++;
            rig.Fall(lastFrom);
            Sfx.Play(rig.Voice("death"), Pos, 0.9f);
            if (Lv(Up.SecondLife) > 0 && !info.secondLifeUsed)
            {
                info.secondLifeUsed = true;
                Game.I.Notice("Second Life: you will rise again...", 3);
                Game.I.After(1.5f, () => { if (this && down) Respawn(); });
                return;
            }
            Game.I.Notice("You have fallen. You rise when the room is cleared.", 5);
        }

        public void Respawn()
        {
            if (!down) return;
            down = false;
            hp = maxHp * 0.5f;
            rig.Clear();
            // next to a standing friend
            foreach (var p in Game.I.players)
                if (p.hero && p.hero != this && !p.hero.down) { Teleport(p.hero.Pos + Flat(Random.insideUnitSphere).normalized * 1.5f); break; }
            Fx.Burst(Pos + Vector3.up, new Color(1f, 0.9f, 0.6f), 1.5f, 40, 1f, 0.4f);
            Sfx.Play("heal", Pos, 0.9f);
        }

        // ------------------------------------------------------------ net state

        public void WriteState(Writer w)
        {
            w.V3(transform.position).Yaw(yaw).U8(anim).U16(Mathf.Clamp(Mathf.CeilToInt(hp), 0, 65535)).U16(Mathf.RoundToInt(maxHp)).U8(Flags);
        }

        public static void WriteEmpty(Writer w) => w.V3(Vector3.zero).Yaw(0).U8(0).U16(0).U16(1).U8(8);
        public static void SkipState(Reader r) { r.V3(); r.Yaw(); r.U8(); r.U16(); r.U16(); r.U8(); }

        public void ReadState(Reader r, float t)
        {
            var pos = r.V3(); float y = r.Yaw(); byte a = (byte)r.U8(); int h = r.U16(); int mh = r.U16(); byte f = (byte)r.U8();
            if (local) return;
            hp = h; maxHp = Mathf.Max(1, mh); remoteFlags = f;
            bool wasDown = down;
            down = (f & 8) != 0;
            if (down && !wasDown) { rig.Fall(pos + rig.transform.forward); Sfx.Play(rig.Voice("death"), pos, 0.8f); }
            if (!down && wasDown) { rig.Clear(); Fx.Burst(pos + Vector3.up, new Color(1f, 0.9f, 0.6f), 1.5f, 40, 1f, 0.4f); }
            snaps.Add(new Snap { t = t, pos = pos, yaw = y, anim = a });
            if (snaps.Count > 30) snaps.RemoveAt(0);
        }

        void RemoteUpdate()
        {
            if (snaps.Count == 0) return;
            float rt = Time.time - 0.1f;
            Snap a = snaps[0], b = snaps[snaps.Count - 1];
            for (int i = 0; i < snaps.Count - 1; i++)
                if (snaps[i].t <= rt && snaps[i + 1].t >= rt) { a = snaps[i]; b = snaps[i + 1]; break; }
            float k = b.t > a.t ? Mathf.Clamp01((rt - a.t) / (b.t - a.t)) : 1f;
            if (rt > b.t) k = 1;
            var prev = transform.position;
            transform.position = Vector3.Lerp(a.pos, b.pos, k);
            yaw = Mathf.LerpAngle(a.yaw, b.yaw, k);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            float speed = (transform.position - prev).magnitude / Mathf.Max(1e-4f, Time.deltaTime);
            byte an = k < 0.5f ? a.anim : b.anim;
            if (an == 2 && anim != 2) rig.Play("Roll", 1.25f, 0.05f, true);
            anim = an;
            if (!down) BaseAnim(an == 1 && speed > 0.3f, speed);
            rig.SetGhost(Vanished);
        }
    }
}

namespace AshenCrown
{
    /// <summary>Title-screen heroes: their calm idle, with a class flourish now and then.</summary>
    public class MenuPoser : UnityEngine.MonoBehaviour
    {
        CharacterRig rig; HeroClass cls; float next;
        public void Init(CharacterRig r, HeroClass c, float delay) { rig = r; cls = c; next = UnityEngine.Time.time + 4f + delay; }
        void Update()
        {
            if (!rig || UnityEngine.Time.time < next) return;
            next = UnityEngine.Time.time + UnityEngine.Random.Range(16f, 28f);
            rig.Play(Hero.Flourish(cls), 0.9f, 0.15f, true);
        }
    }
}
