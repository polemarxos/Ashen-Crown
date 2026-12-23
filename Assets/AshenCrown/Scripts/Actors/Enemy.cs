using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// An enemy. On the host Sim moves it and decides attacks (fields under "host"); on clients it follows
    /// snapshots. Both sides draw attacks from EnemyAttack messages.
    /// state: 0 rising, 1 moving, 2 winding up, 3 recovering, 4 stunned, 5 dead, 6 idle
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public ushort id;
        public EnemyDef def;
        public float hp, maxHp;
        public int room;
        public byte state;
        public CharacterRig rig;
        public float hpShowT, burnShowT;
        Vector3 lastHitFrom; float lastHitAmount; bool frozen;
        public float hpLag = 1f;   // the white "chip" behind the health bar

        // host
        public float stateT, attackCd, stunT, slowT, burnT, burnDps, hookT;
        public int targetPid = -1;
        public bool engage = true; public float ringAngle;
        public float stuckT; public Vector3 stuckFrom;   // surround AI (host): attacker or waiting on the ring
        public int attackKind;
        public Vector3 attackAim, attackDir;
        public float attackRadius;
        public int phase, summons;
        public float sigCd = 6f;   // host: next time the boss may use its own move
        public float phaseCd;      // host: next time the enraged boss may use its second-phase move
        public int fleeSide; public float fleeSideT;   // the thief keeps to one side round a wall instead of flipping every frame
        public float damageMul = 1f;
        public Vector3 knockVel;

        // client interpolation
        struct Snap { public float t; public Vector3 pos; public float yaw; }
        readonly List<Snap> snaps = new List<Snap>();
        float riseT, deadT;
        Transform modelRoot;
        ParticleSystem handGlow;

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = FindDeep(c, n); if (f) return f; }
            return null;
        }

        public static float SpawnTime(EnemyType t)
        {
            var def = EnemyDef.Get(t);
            if (def.undead && !def.boss) { var c = Art.Clip("Zombie_Spawn"); return c ? c.length / 1.2f * 0.85f : 0.9f; }
            return def.boss ? 3.2f : 0.9f;   // bosses wait out their intro
        }

        public bool elite;      // a wandering champion: bigger, golden, worth more
        public Affix affix;     // a variant of its kind (burning, frostbound, ironclad, swift, venomous)

        /// <summary>What its blows do to a hero: its variant's element, else its kind's own.</summary>
        public HitFx Effect => affix switch { Affix.Burning => HitFx.Burn, Affix.Frostbound => HitFx.Slow, Affix.Venomous => HitFx.Poison, _ => def.effect };
        public float TakenMul => affix == Affix.Ironclad ? 0.7f : 1f;
        public float SpeedMul => affix == Affix.Swift ? 1.35f : 1f;
        public string DisplayName => affix == Affix.None ? def.name : Affixes.Name(affix) + " " + def.name;
        public Vector3 moveVel; // host: current walking velocity (eases in and out)
        bool met;

        /// <summary>The camp's training dummy (a straw man standing in for this body).</summary>
        public TrainingDummy dummy;
        public void MakeDummy(TrainingDummy d, EnemyDef asDef)
        {
            dummy = d; def = asDef; met = true; typeShown = true;
            riseT = 1f; state = 6;
            modelRoot.localPosition = Vector3.zero;
            rig.SetVisible(false);
        }

        public static Enemy Spawn(ushort id, EnemyType type, Vector3 pos, float yaw, float hp, int room, bool elite = false, Affix affix = Affix.None)
        {
            var def = EnemyDef.Get(type);
            var go = new GameObject(def.name + " " + id);
            go.layer = Layers.Enemy;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var e = go.AddComponent<Enemy>();
            e.id = id; e.def = def; e.hp = e.maxHp = hp; e.room = room; e.state = 0;
            e.rig = CharacterRig.Create(go.transform, def.mat, def.scale, def.weaponR, def.weaponL);
            // bodies with weight turn over a few frames (big ones slower) instead of snapping round
            e.rig.faceSmooth = def.boss ? 0.16f : def.scale > 1.3f ? 0.12f : 0.08f;
            e.rig.faceMaxSpeed = def.boss ? 380f : def.scale > 1.3f ? 520f : 900f;
            e.modelRoot = e.rig.transform;
            if (!def.boss) e.rig.Vary(id * 7919 + (int)type * 31);
            e.elite = elite;
            e.affix = affix;
            if (affix != Affix.None) Affixes.Dress(e);
            if (def.id >= EnemyType.Legionnaire) Affixes.DressAct2(e);
            if (elite)
            {
                e.rig.transform.localScale *= 1.22f;
                e.rig.height *= 1.22f;
                go.name = "Champion " + go.name;
                var aura = Fx.Embers(e.rig.transform, Vector3.up * 1.1f, 0.8f, new Color(1f, 0.78f, 0.3f));
                var em = aura.emission; em.rateOverTime = 40;
                var l = new GameObject("ChampionLight").AddComponent<Light>();
                l.transform.SetParent(go.transform, false); l.transform.localPosition = Vector3.up * 2.2f;
                l.type = LightType.Point; l.color = new Color(1f, 0.75f, 0.35f); l.range = 6; l.intensity = 2.4f; l.shadows = LightShadows.None;
                if (e.rig.head) Fx.Embers(e.rig.head, Vector3.up * 0.15f, 0.2f, new Color(1f, 0.8f, 0.35f));   // a crown of sparks
            }
            if (type == EnemyType.Mimic && e.rig.model)
            {
                // a chest grown onto its back, lid open like a jaw
                var chest = Art.Prop("treasure_chest", 0.8f, e.rig.transform, pos + Vector3.up * 1.2f, 0, false);
                var spine = e.rig.Bone("spine_03");
                if (spine)
                {
                    // placed in the world (bone axes differ between skeletons), then carried by the spine
                    var back = -e.rig.transform.forward;
                    chest.transform.position = spine.position + back * 0.3f * def.scale - Vector3.up * 0.15f * def.scale;
                    chest.transform.rotation = Quaternion.LookRotation(back, Vector3.up) * Quaternion.Euler(-12, 0, 0);
                    chest.transform.SetParent(spine, true);
                }
                e.rig.Flash();
            }
            if (type == EnemyType.Thief && e.rig.model)
            {
                // a bulging sack of souls on his back, glowing faintly
                var spine = e.rig.Bone("spine_03");
                if (spine)
                {
                    var sack = CastleView.Prim(PrimitiveType.Sphere, spine, new Vector3(0, 0.1f, -0.25f), new Vector3(0.45f, 0.5f, 0.4f), Art.Mat("C_Cloth_Purple"));
                    Fx.Embers(sack, Vector3.zero, 0.3f, new Color(0.6f, 0.8f, 1f));
                }
            }
            e.modelRoot.localPosition = Vector3.down * 2f * def.scale;
            e.riseT = 0;
            if (def.ranged && def.weaponL != "bow" && e.rig.handR)
            {
                var hc = type == EnemyType.Cultist ? new Color(0.7f, 0.3f, 1f) : def.bolt;
                e.handGlow = Fx.Flame(e.rig.handR, Vector3.zero, 0.25f * Mathf.Max(1f, def.scale * 0.6f), hc);
            }
            if (def.boss)
            {
                // crown of embers and ember eyes
                if (e.rig.head)
                {
                    var bc = type == EnemyType.AshenKing || type == EnemyType.Forgemaster || type == EnemyType.SiegeCaptain ? new Color(1f, 0.45f, 0.1f) : def.rainColor;
                    var crown = Fx.Embers(e.rig.head, new Vector3(0, 0.15f, 0), 0.18f, bc);
                    var em = crown.emission; em.rateOverTime = 30;
                    var l = new GameObject("BossLight").AddComponent<Light>();
                    l.transform.SetParent(e.rig.head, false);
                    l.transform.localPosition = new Vector3(0, 0.2f, 0.3f);
                    l.type = LightType.Point; l.color = bc; l.range = 6; l.intensity = 2.2f;
                }
            }
            // they come up through the floor: cracked stone, dust, a few chips (bosses: their element)
            if (def.boss) Vfx.Explosion(pos, 2.2f * def.scale, Vfx.FromColor(def.rainColor), 1.3f);
            else
            {
                // dust and chips only: the earth burst's flash bloomed into an orange sun over every spawn point
                Vfx.Impact(pos + Vector3.up * 0.3f, Vector3.up, ImpactKind.Dust, 16);
                Vfx.Impact(pos + Vector3.up * 0.2f, Vector3.up, ImpactKind.Bone, 6);
                Decals.Add(DecalKind.Crack, pos, 1.6f * def.scale);
            }
            Fx.Ring(pos, 1.2f * def.scale, new Color(1f, 0.35f, 0.1f, 0.45f), 1f);
            // the undead claw their way out of the floor
            if (def.undead && !def.boss)
            {
                e.rig.Play("Zombie_Spawn", 1.2f, 0.02f, true);
                e.riseT = 1f; e.modelRoot.localPosition = Vector3.zero;   // the clip climbs out of the floor itself
            }
            else if (def.boss)
            {
                e.rig.Play("Boss_Roar", 1f, 0.05f, true);
                Game.I.cam.BossIntro(e, 3f);
            }
            Sfx.Play("boom", pos, 0.25f);
            return e;
        }

        public bool Alive => state != 5 && hp > 0;
        ImpactKind Impact => dummy ? ImpactKind.Dust : def.undead ? ImpactKind.Bone : def.id == EnemyType.Golem || def.id == EnemyType.Forgemaster ? ImpactKind.Spark : def.id == EnemyType.Wretch || def.id == EnemyType.BogMother ? ImpactKind.Ichor : ImpactKind.Blood;
        Color BloodColor => def.undead ? new Color(0.09f, 0.08f, 0.04f, 0.9f) : def.id == EnemyType.Golem || def.id == EnemyType.Forgemaster ? new Color(0.05f, 0.04f, 0.035f, 0.85f) : new Color(0.32f, 0.02f, 0.02f, 0.92f);
        public bool Burning => Game.I.IsHost ? burnT > 0 : burnShowT > 0;
        public bool Slowed => Game.I.IsHost && slowT > 0;
        public bool Stunned => state == 4;
        float hpFrac() => maxHp > 0 ? hp / maxHp : 1f;

        void Update()
        {
            float dt = Time.deltaTime;
            hpShowT -= dt; burnShowT -= dt;
            float frac = maxHp > 0 ? hp / maxHp : 0;
            hpLag = hpLag > frac ? Mathf.MoveTowards(hpLag, frac, dt * (hpLag - frac > 0.25f ? 0.9f : 0.45f)) : frac;
            if (riseT < 1f)
            {
                riseT += dt / 0.9f;
                modelRoot.localPosition = Vector3.down * 2f * def.scale * (1 - Mathf.SmoothStep(0, 1, riseT));
            }
            if (state == 5)
            {
                deadT += dt;
                if (deadT > 2.8f && !frozen)
                {
                    frozen = true; rig.FreezeRagdoll();
                    var at = rig.Center;
                    if (def.boss)
                    {
                        // the boss bursts apart in light
                        Vfx.Explosion(at, 3f * def.scale, Elem.Holy, 2.5f);
                        Vfx.ElementBurst(at + Vector3.up, Vfx.FromColor(def.rainColor), 2f);
                        Sfx.Play("boom", at, 1f, 0.3f);
                        rig.SetVisible(false);
                    }
                    else if (def.undead)
                    {
                        // the undead crumble to ash and bone
                        Vfx.Ash(at, def.scale);
                        rig.SetVisible(false);
                    }
                }
                if (deadT > 2.8f) modelRoot.localPosition = Vector3.down * (deadT - 2.8f) * 0.8f;
                if (deadT > 5f) Destroy(gameObject);
                return;
            }
            if (!Game.I.IsHost) Interpolate();
            Animate();
        }

        Vector3 lastPos;
        Vector3 lastStrafePos;

        float lookScanT; bool legsWet, typeShown;

        void Animate()
        {
            // eyes on the nearest hero; badly hurt ones hunch and limp
            lookScanT -= Time.deltaTime;
            if (lookScanT <= 0)
            {
                lookScanT = 0.3f;
                Hero best = null; float bd = 14f;
                foreach (var p in Game.I.players)
                {
                    if (!p.hero || p.hero.down) continue;
                    float d = Hero.Flat(p.hero.Pos - transform.position).magnitude;
                    if (d < bd) { bd = d; best = p.hero; }
                }
                rig.lookTarget = best ? best.Pos + Vector3.up * 1.5f : (Vector3?)null;
                if (!met && state != 0 && state != 5 && Game.I.me?.hero && Hero.Flat(Game.I.me.hero.Pos - transform.position).magnitude < 22f) { met = true; Bestiary.Meet(def.id); }
                rig.hurt = Mathf.Clamp01(1f - hp / Mathf.Max(1f, maxHp));
                rig.SetWound(Mathf.Clamp01((rig.hurt - 0.1f) * 1.3f));
                if (def.undead && state == 1) Sfx.Voice("growl", transform.position, 0.3f, 0.02f, 1.5f, 6f);
                bool wet = WorldLife.shallows.Count > 0 && WorldLife.InShallows(transform.position);
                if (wet != legsWet) { legsWet = wet; rig.SetLegWet(wet ? 1f : 0.5f); }
            }
            // ground speed, smoothed: the host moves enemies in steps and clients see snapshots, so the raw
            // per-frame speed flickers — that used to flip the legs between idle and walk every few frames
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var step = Hero.Flat(transform.position - lastPos);
            lastPos = transform.position;
            if (step.magnitude > 3f) step = Vector3.zero;
            animVel = Vector3.Lerp(animVel, step / dt, 1f - Mathf.Exp(-dt * 10f));
            float speed = animVel.magnitude;
            bool walking = state == 1 || state == 7;
            if (rig.moving) rig.moving = walking && speed > 0.15f; else rig.moving = walking && speed > 0.35f;
            if (rig.moving) EnemySteps(speed * dt);
            if (state == 4) { rig.Loop(def.undead ? "Zombie_Idle_Loop" : "Crouch_Idle_Loop"); return; }
            string idle = def.idle ?? (def.undead ? "Zombie_Idle_Loop" : def.id == EnemyType.Cultist ? "Spell_Simple_Idle_Loop" : def.boss ? "Idle_Shield_Loop" : "Sword_Idle");
            rig.Locomote(walking ? Gaits() : CharacterRig.LocoSet.Walker, walking ? animVel : Vector3.zero, idle);
        }

        Vector3 animVel;
        CharacterRig.LocoSet gaits;
        float stepDist;

        /// <summary>Footsteps of enemies near the camera: by the ground under them, heavy and low for big bodies.</summary>
        void EnemySteps(float moved)
        {
            float sc = Mathf.Max(0.5f, transform.lossyScale.y);
            stepDist += moved;
            if (stepDist < 0.85f * sc) return;
            stepDist = 0f;
            var cam = Camera.main;
            if (!cam || (cam.transform.position - transform.position).sqrMagnitude > 16f * 16f) return;
            bool heavy = def.boss || sc > 1.25f;
            Sfx.Play(Sfx.Surface(transform.position), transform.position, heavy ? 0.22f : 0.08f, 1f, heavy ? 0.72f : 1f);
        }

        /// <summary>The walks and runs that suit this kind (zombies shamble, the king strides, scouts sprint).</summary>
        CharacterRig.LocoSet Gaits()
        {
            if (gaits != null) return gaits;
            string m = def.move ?? "";
            if (rig.mx != null)
            {
                // scanned bodies: always a set that has a run in it (walk-only sets skated at chase speed: the legs
                // test measured 0-4% planted feet on the archer and the bosses)
                gaits = m.StartsWith("Zombie") ? CharacterRig.LocoSet.Zombie
                      : m.StartsWith("Crouch") ? CharacterRig.LocoSet.Crouch
                      : m.StartsWith("Sprint") ? CharacterRig.LocoSet.Sprinter : CharacterRig.LocoSet.Human;
                return gaits;
            }
            gaits = def.id switch
            {
                EnemyType.Ghoul => CharacterRig.LocoSet.Zombie,
                EnemyType.Hollow => rig.mx != null ? CharacterRig.LocoSet.Zombie : CharacterRig.LocoSet.ZombieWalk,   // the scanned zombie walks slowly: it breaks into a run
                EnemyType.AshenKing => CharacterRig.LocoSet.Formal,
                EnemyType.Brute => CharacterRig.LocoSet.Walker,
                _ => m.StartsWith("Zombie_Run") ? CharacterRig.LocoSet.Zombie : m.StartsWith("Zombie") ? CharacterRig.LocoSet.ZombieWalk
                   : m.StartsWith("Crouch") ? CharacterRig.LocoSet.Crouch : m.StartsWith("Sprint") ? CharacterRig.LocoSet.Sprinter
                   : m.StartsWith("Walk_Formal") ? CharacterRig.LocoSet.Formal : def.boss ? CharacterRig.LocoSet.Formal : CharacterRig.LocoSet.Human,
            };
            return gaits;
        }

        // ------------------------------------------------------------ client snapshots

        public void Snapshot(Vector3 pos, float yaw, byte st, float hpFrac)
        {
            if (Game.I.IsHost) return;
            if (state == 5) return;
            if (st == 4 && state != 4) rig.Play("Hit_Head", 1f, 0.05f, true);
            state = st;
            hp = hpFrac * maxHp;
            snaps.Add(new Snap { t = Time.time, pos = pos, yaw = yaw });
            if (snaps.Count > 20) snaps.RemoveAt(0);
        }

        void Interpolate()
        {
            if (snaps.Count == 0) return;
            float rt = Time.time - 0.12f;
            Snap a = snaps[0], b = snaps[snaps.Count - 1];
            for (int i = 0; i < snaps.Count - 1; i++)
                if (snaps[i].t <= rt && snaps[i + 1].t >= rt) { a = snaps[i]; b = snaps[i + 1]; break; }
            float k = b.t > a.t ? Mathf.Clamp01((rt - a.t) / (b.t - a.t)) : 1f;
            if (rt > b.t) k = 1;
            transform.position = Vector3.Lerp(a.pos, b.pos, k);
            transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(a.yaw, b.yaw, k), 0);
        }

        public void Teleport(Vector3 pos)
        {
            transform.position = pos;
            snaps.Clear();
        }

        // ------------------------------------------------------------ shared visuals

        /// <summary>Readable wind-up: a glint on the weapon as the swing starts, a red flash just before it lands.</summary>
        void WindupCues(float windup)
        {
            if (def.id == EnemyType.Golem) { if (Random.value < 0.3f) Sfx.Play("hit_wood", transform.position, 0.35f); }
            else Sfx.Voice(def.undead ? "growl" : "enemy_shout", transform.position, 0.4f, def.boss ? 0.6f : 0.14f, 1.2f, def.undead ? 4f : 5f);
            var tip = rig.WeaponTip;
            Vfx.Sparks(tip, new Color(1f, 0.9f, 0.7f), 1.2f, 6, 0f);
            Fx.Light(tip, new Color(1f, 0.85f, 0.6f), 2.5f, 2.5f, 0.15f);
            float warnAt = Mathf.Max(0f, windup - 0.32f);
            Pending(warnAt, () => { rig.Warn(0.3f); Sfx.Play("swing", transform.position, 0.25f); });
        }

        public void AttackVisual(int kind, Vector3 pos, Vector3 dir, Vector3 aim, float windup, float radius)
        {
            if (!Alive) return;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
            var red = new Color(1f, 0.22f, 0.12f, 0.75f);
            switch (kind)
            {
                case 0: // melee
                    {
                        string clip = rig.mx != null && StyleMove("Attack_") is string sm ? sm
                            : def.attacks != null && def.attacks.Length > 0 ? def.attacks[Random.Range(0, def.attacks.Length)] : def.id switch
                        {
                            EnemyType.Ghoul => Random.value < 0.5f ? "Zombie_Scratch" : "Zombie_Bite",
                            EnemyType.Hollow => Random.value < 0.5f ? "Sword_Regular_A" : "Sword_Regular_B",
                            _ => "Sword_Attack",
                        };
                        if (rig.Resolve(clip) == null) clip = "Sword_Attack";
                        // the wind-up is held as long as the attack needs; the blow itself lands at its own speed, on time
                        rig.PlayStrike(clip, windup, false, def.boss ? 0.9f : 1f, def.boss || def.scale > 1.3f ? 0.24f : 0.18f);   // a longer blend out of the run
                        Fx.Telegraph(aim, radius, windup, red);
                        WindupCues(windup);
                        Pending(Mathf.Max(0f, windup - 0.12f), () => Sfx.Play(def.scale > 1.3f ? "whoosh_heavy" : "whoosh_light", transform.position, 0.6f));
                        break;
                    }
                case 1: // bolt
                    {
                        string clip = def.attacks != null && def.attacks.Length > 0 ? def.attacks[0] : "Spell_Simple_Shoot";
                        if (rig.mx != null && clip == "Spell_Simple_Shoot" && StyleMove("Cast_") is string sc) clip = sc;   // casters vary their spells
                        var cl = Art.Clip(rig.Resolve(clip) ?? clip);
                        float at = (cl ? cl.length : 0.8f) * (clip == "Bow_Shoot" ? 0.35f : clip == "OverhandThrow" ? 0.45f : 0.6f);
                        if (ClipInfo.Get(rig.Resolve(clip) ?? clip).contact > 0) rig.PlayStrike(clip, windup, false, 1f, 0.12f);
                        else rig.Play(clip, Mathf.Clamp(at / Mathf.Max(0.1f, windup), 0.4f, 2f), 0.12f);
                        bool arrow = def.weaponL == "bow";
                        if (!arrow) Fx.Burst(transform.position + Vector3.up * 1.5f * def.scale, def.bolt, 0.4f, 12, windup);
                        var from = pos + Vector3.up * 1.4f * def.scale;
                        var bc = def.bolt;
                        Pending(windup, () =>
                        {
                            var d = (aim - from); d.y = 0;
                            Projectile.Visual(from + d.normalized * 0.5f, d.normalized, 13f, def.range + 4, bc, arrow ? 0.12f : 0.32f, null);
                            Sfx.Play(arrow ? "swing" : "fire", transform.position, 0.5f);
                        });
                        break;
                    }
                case 2: // slam around a point
                    {
                        rig.PlayStrike("Boss_Slam", windup, true, 0.9f, 0.15f);
                        Fx.Telegraph(aim, radius, windup, red);
                        WindupCues(windup);
                        Pending(windup, () =>
                        {
                            Vfx.Explosion(aim, radius, Elem.Earth, 0.9f);
                            Sfx.Play("boom", aim, 0.9f);
                            var me = Game.I.me?.hero;
                            if (me && (me.Pos - aim).magnitude < radius + 6) Game.I.cam.Shake(0.3f);
                        });
                        break;
                    }
                case 3: // ember rain mark
                    {
                        if (state != 2) rig.Play("Boss_Cast", 0.6f, 0.1f, def.boss);
                        var rc = def.rainColor;
                        Fx.Telegraph(aim, radius, windup, new Color(rc.r, rc.g, rc.b, 0.8f));
                        Pending(windup, () =>
                        {
                            Vfx.Explosion(aim, radius, Vfx.FromColor(rc), 0.8f);
                            Sfx.Play("boom", aim, 0.55f);
                        });
                        break;
                    }
                case 4: // charge
                    rig.Play("Sword_Dash", 0.7f, 0.1f, true);
                    Fx.Telegraph(aim, radius, windup, red);
                    WindupCues(windup);
                    break;
                case 6: // volley: a fan of bolts
                    {
                        rig.Play(def.ranged ? "Spell_Simple_Shoot" : "OverhandThrow", 0.8f, 0.08f);
                        Vfx.ElementBurst(transform.position + Vector3.up * 1.6f * def.scale, Vfx.FromColor(def.bolt), 0.8f);
                        int n = hpFrac() < 0.5f ? 7 : 5;
                        var from = pos + Vector3.up * 1.4f * def.scale;
                        var bc = def.bolt;
                        for (int k = 0; k < n; k++)
                        {
                            var dk = Quaternion.Euler(0, (k - (n - 1) / 2f) * 12f, 0) * Hero.Flat(aim - from).normalized;
                            Fx.Telegraph(from + dk * 6f - Vector3.up * from.y, 0.5f, windup, new Color(1f, 0.25f, 0.15f, 0.5f));
                        }
                        Pending(windup, () =>
                        {
                            var d0 = Hero.Flat(aim - from).normalized;
                            for (int k = 0; k < n; k++)
                            {
                                var d = Quaternion.Euler(0, (k - (n - 1) / 2f) * 12f, 0) * d0;
                                Projectile.Visual(from + d * 0.8f, d, 14f, 22f, bc, 0.35f, null);
                            }
                            Sfx.Play("fire", transform.position, 0.7f);
                        });
                        break;
                    }
                case 7: // enrage
                    {
                        rig.Play("Boss_Roar", 1.3f, 0.06f, true);
                        Sfx.Play("roar", transform.position, 1f, 0.4f);
                        Fx.Ring(transform.position, radius, new Color(1f, 0.25f, 0.1f, 0.7f), 0.8f, true);
                        Vfx.Explosion(transform.position, radius * 0.6f, Elem.Fire, 1.2f);
                        if (rig.head) { var f = Fx.Flame(rig.head, Vector3.up * 0.1f, 1.2f, new Color(1f, 0.25f, 0.08f)); }
                        var me = Game.I.me?.hero;
                        if (me && (me.Pos - transform.position).magnitude < 25) Game.I.cam.Shake(0.5f);
                        break;
                    }
                case 8: // the boss's own move
                    {
                        string clip = def.id switch
                        {
                            EnemyType.SiegeCaptain => "Shield_OneShot", EnemyType.Huntmaster => "Idle_Rail_Call", EnemyType.BogMother => "Zombie_Scratch",
                            EnemyType.RimeWarden => "Sword_GroundPound", EnemyType.BoneAbbot => "Spell_Simple_Shoot", EnemyType.Forgemaster => "Sword_Heavy_Combo",
                            _ => "Sword_GroundPound",
                        };
                        if (!Art.HasClip(clip)) clip = "MonsterTransformation";
                        if (rig.mx != null && rig.Resolve("Boss_Move") != null) clip = "Boss_Move";   // scanned bosses: their captured signature move
                        rig.Play(clip, 0.9f, 0.06f, true);
                        Sfx.Play("roar", transform.position, 0.7f, 0.6f);
                        Fx.Burst(transform.position + Vector3.up * rig.height * 0.7f, def.rainColor, 1.2f * def.scale, 30, windup, 0.3f);
                        break;
                    }
                case 9: // the enraged boss's second-phase move: its own captured motion and warning
                    {
                        string clip = def.id switch
                        {
                            EnemyType.SiegeCaptain => "MX_SS_Leap", EnemyType.RimeWarden => "MX_GS_JumpAtk", EnemyType.Huntmaster => "MX_GS_Spin",
                            EnemyType.BogMother => "MX_ZB_Scream", EnemyType.BoneAbbot => "MX_MG_Area", EnemyType.Forgemaster => "MX_AX_Combo",
                            _ => "MX_CR_JumpAttack",
                        };
                        if (!Art.HasClip(clip)) clip = "Boss_Slam";
                        bool leap = def.id == EnemyType.SiegeCaptain || def.id == EnemyType.RimeWarden || def.id == EnemyType.AshenKing;
                        // leaps play so the landing meets the strike; the others at their own pace
                        if (leap) { rig.ExpectLeap(); rig.PlayStrike(clip, windup, true, 0.9f, 0.08f); } else rig.Play(clip, 1f, 0.08f, true);
                        var col = def.rainColor.a > 0 ? def.rainColor : new Color(1f, 0.4f, 0.15f);
                        col.a = 0.8f;
                        if (radius > 0) Fx.Telegraph(aim, radius, windup, red);
                        Fx.Burst(transform.position + Vector3.up * rig.height * 0.8f, col, 1.1f * def.scale, 24, Mathf.Min(windup, 0.8f), 0.3f);
                        WindupCues(windup);
                        Sfx.Voice("roar", transform.position, 0.9f, 0.4f, 1f, 1f);
                        Pending(windup, () =>
                        {
                            if (radius > 0) Vfx.Shockwave(aim, radius, col);
                            if (leap) Vfx.Impact(aim + Vector3.up * 0.2f, Vector3.up, ImpactKind.Dust, 40);
                            Sfx.Play(def.scale > 1.3f ? "boom" : "hit_blunt", aim, 0.9f);
                            var me2 = Game.I.me?.hero;
                            if (me2 && (me2.Pos - aim).magnitude < 14f) Game.I.cam.Shake(leap ? 0.6f : 0.35f);
                        });
                        break;
                    }
                case 5: // summon
                    rig.Play("Boss_Roar", 1.2f, 0.1f, true);
                    Sfx.Play("roar", transform.position, 0.8f, 0.5f);
                    break;
            }
            state = 2;
        }

        readonly List<(float t, System.Action a)> pending = new List<(float, System.Action)>();
        public void pendingClear() { pending.Clear(); rig.Warn(0.01f); }
        void Pending(float delay, System.Action a) => pending.Add((Time.time + delay, a));
        void LateUpdate()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
                if (Time.time >= pending[i].t) { var a = pending[i].a; pending.RemoveAt(i); if (state != 5) a(); }
        }

        string lastMove;
        /// <summary>One of the body's captured moves of a kind (Attack_A.., Cast_A..), not the same one twice running.</summary>
        string StyleMove(string kind)
        {
            var opts = new System.Collections.Generic.List<string>();
            foreach (var x in new[] { "A", "B", "C", "D" }) if (rig.Resolve(kind + x) != null && kind + x != lastMove) opts.Add(kind + x);
            if (opts.Count == 0) return null;
            // the long grab (D) is rarer
            string pick = opts[Random.Range(0, opts.Count)];
            if (pick.EndsWith("D") && Random.value < 0.6f && opts.Count > 1) pick = opts[0];
            return lastMove = pick;
        }

        public void ShowDamage(int amount, int flags, Vector3 from)
        {
            lastHitFrom = from; lastHitAmount = amount;
            if (dummy) dummy.Record(amount, flags, from);
            if ((flags & 4) != 0)
            {
                // blocked by a shield: sparks, a clang, a small number
                var sp = transform.position + Vector3.up * rig.height * 0.55f + transform.forward * 0.5f * def.scale;
                Vfx.Sparks(sp, new Color(1f, 0.82f, 0.45f), 7f, 22, 1.3f, Hero.Flat(sp - from).normalized * -1f + Vector3.up * 0.3f, 120);
                Fx.Light(sp, new Color(1f, 0.8f, 0.4f), 4, 3, 0.12f);
                Sfx.Play("metal", transform.position, 0.8f);
                Fx.NumStack(transform, rig.height + 0.3f, amount, new Color(0.7f, 0.7f, 0.7f), 0.8f, id + 200000);
                rig.Play("Shield_OneShot", 1.8f, 0.04f);
                hpShowT = 4f;
                if (!Game.I.IsHost) hp = Mathf.Max(0, hp - amount);
                return;
            }
            bool crit = (flags & 1) != 0;
            bool weak = (flags & 16) != 0, resist = (flags & 32) != 0;
            // run summary: blows that came from our own hero (the nearest hero to where the blow came from)
            var g0 = Game.I;
            if (g0.me?.hero && !dummy)
            {
                Hero nearest = null; float nd = float.MaxValue;
                foreach (var p in g0.players) if (p.hero) { float d = Hero.Flat(p.hero.Pos - from).sqrMagnitude; if (d < nd) { nd = d; nearest = p.hero; } }
                if (nearest == g0.me.hero) { RunStats.damageDealt += amount; if (amount > RunStats.bestHit) { RunStats.bestHit = amount; RunStats.bestHitOn = def.name; } }
            }
            var col = (flags & 2) != 0 ? new Color(1f, 0.6f, 0.2f) : crit ? new Color(1f, 0.9f, 0.3f) : weak ? new Color(1f, 0.8f, 0.45f) : resist ? new Color(0.62f, 0.62f, 0.62f) : Color.white;
            // the first time a weapon type works well (or badly) on this enemy, say so
            if ((weak || resist) && !typeShown) { typeShown = true; Fx.Num(transform.position + Vector3.up * (rig.height + 0.9f), weak ? "WEAK SPOT" : "RESISTS", weak ? new Color(1f, 0.8f, 0.45f) : new Color(0.7f, 0.7f, 0.7f), 0.75f); }
            Fx.NumStack(transform, rig.height + 0.3f, amount, col, crit ? 1.3f : 1f, id + ((flags & 2) != 0 ? 100000 : 0));
            if ((flags & 2) != 0) burnShowT = 3f;
            rig.Flash();
            hpShowT = 4f;
            // what the blow sounds like: the weapon that struck it on what it is made of
            if ((flags & 2) != 0) Sfx.Play("fire", transform.position, 0.55f);
            else
            {
                Hero by = null; float bd = 6f;
                foreach (var p in Game.I.players) { if (!p.hero) continue; float d2 = Hero.Flat(p.hero.Pos - from).magnitude; if (d2 < bd) { bd = d2; by = p.hero; } }
                string body = Impact switch { ImpactKind.Bone => "hit_bone", ImpactKind.Spark => "hit_metal", ImpactKind.Dust => "hit_wood", _ => "hit_flesh" };
                if (by && by.def.id == HeroClass.Knight && Impact != ImpactKind.Spark) body = "hit_blunt";
                // the weapon is heard in it: daggers bite high and quick, the axe chops low, the mace thuds lowest
                float pitch = !by ? 1f : by.def.id switch { HeroClass.Rogue => 1.18f, HeroClass.Warden => 0.88f, HeroClass.Knight => 0.82f, _ => 1f };
                float vol = Mathf.Clamp(0.45f + amount * 0.006f, 0.45f, 0.85f);
                Sfx.Play(body, transform.position, vol, 1f, pitch);
                if (amount >= 30) Sfx.Play("hit_blunt", transform.position, 0.35f, 1f, 0.7f);   // a deep thump under the big ones
                if (def.boss || def.weaponL == "kite_shield" || def.id == EnemyType.Soldier) Sfx.Play("hit_metal", transform.position, 0.3f);
                if (amount >= 8 && !dummy) Sfx.Voice(def.undead ? "growl" : rig.Voice("pain"), transform.position, 0.35f, 0.18f, 1f, 3f);
            }
            // sparks where the blow lands: on the side it came from, at the height of the blade that struck
            Hero striker = null; float sd = 6f;
            foreach (var p in Game.I.players) { if (!p.hero) continue; float d2 = Hero.Flat(p.hero.Pos - from).magnitude; if (d2 < sd) { sd = d2; striker = p.hero; } }
            float h = Mathf.Max(0.5f, rig.height);
            float atH = striker && striker.rig ? Mathf.Clamp01((striker.rig.WeaponTip.y - transform.position.y) / h) : 0.6f;
            atH = Mathf.Clamp(atH, 0.3f, 0.92f);
            var toward = Hero.Flat(from - transform.position); toward = toward.sqrMagnitude > 0.01f ? toward.normalized : transform.forward;
            var at = transform.position + Vector3.up * h * atH + toward * def.radius * 0.75f;
            var hitDir = Hero.Flat(at - from); hitDir = hitDir.sqrMagnitude > 0.01f ? hitDir.normalized : transform.forward;
            if ((flags & 2) != 0) Vfx.Sparks(at, new Color(1f, 0.6f, 0.25f), 4f, 10, -0.3f);
            else
            {
                Vfx.Impact(at, hitDir, Impact, amount);
                if (Impact != ImpactKind.Spark && (def.boss || def.weaponL != null && def.weaponL.Contains("shield"))) Vfx.Impact(at, hitDir, ImpactKind.Spark, amount * 0.5f);
            }
            rig.Flinch(from, amount * (def.boss ? 0.25f : 0.9f) / def.scale, atH);
            // a hard blow drives the feet back across the ground: a scuff of dust behind them
            if (amount >= 25 && !dummy && state != 5) Vfx.Impact(transform.position + hitDir * 0.3f + Vector3.up * 0.08f, hitDir, ImpactKind.Dust, Mathf.Min(10f, amount * 0.2f));
            // a heavy blow stops the one it hits for a heartbeat
            if ((flags & 2) == 0 && amount >= 18) rig.HitFreeze(Mathf.Clamp(0.03f + amount * 0.0012f, 0.04f, 0.11f) * (def.boss ? 0.6f : 1f));
            if (amount >= 10 && !dummy && Random.value < 0.35f) Decals.Add(DecalKind.Blood, transform.position + Random.insideUnitSphere * 0.5f, Mathf.Min(1.8f, 0.5f + amount * 0.012f), BloodColor);   // capped: a 9999 blow once painted the whole floor red
            if ((flags & 8) != 0) { rig.Knockdown(1.1f); Vfx.Impact(transform.position + Vector3.up * 0.3f, Vector3.up, ImpactKind.Dust, 14); }
            else if (state != 2 && state != 7 && !def.boss && amount >= 10 && !rig.Busy)
            {
                // react to where the blow came from: from the front they reel back, from behind they stumble forward
                var toFrom = Hero.Flat(from - transform.position).normalized;
                bool front = Vector3.Dot(transform.forward, toFrom) > 0.2f;
                rig.Struck(from, amount >= 35, front ? 1.5f : 1.9f, 0.04f);
            }
            if (Game.I.IsHost == false) hp = Mathf.Max(0, hp - amount);
        }

        /// <summary>Gone without dying (the thief slipping away): a puff of smoke.</summary>
        public void Escape()
        {
            state = 5;
            Vfx.Impact(transform.position + Vector3.up * 0.8f, Vector3.up, ImpactKind.Dust, 30);
            Fx.Burst(transform.position + Vector3.up, new Color(0.3f, 0.3f, 0.35f), 1.5f, 30, 0.4f);
            Sfx.Play("roll", transform.position, 0.6f);
            Destroy(gameObject);
        }

        public void Die()
        {
            if (state == 5) return;
            state = 5;
            hp = 0;
            // bestiary, run summary, feats (every peer counts the party's kills)
            Bestiary.Kill(def.id);
            RunStats.kills++;
            Feats.Add("kills");
            if (def.boss) { RunStats.bossKills++; Feats.Add("bosses"); }
            if (elite) RunStats.eliteKills++;
            if (def.id == EnemyType.Thief) Feats.Award(Feat.ThiefCatcher);
            if (def.id == EnemyType.Mimic) Feats.Award(Feat.MimicHunter);
            if (def.boss) Game.I.BossFell(this);
            pending.Clear();
            // ordinary enemies fall as ragdolls, pushed away from the last blow; bosses keep their death animation
            if (def.boss) rig.Fall(lastHitFrom);
            else
            {
                var push = transform.position - lastHitFrom; push.y = 0;
                if (push.sqrMagnitude < 0.01f) push = -transform.forward;
                rig.Ragdoll(push.normalized * Mathf.Min(3.2f + lastHitAmount * 0.05f, 7f) + Vector3.up * 1.2f);   // capped: a huge blow once threw a golem over the walls
            }
            if (def.boss) Sfx.Play(def.undead || def.id == EnemyType.Golem || def.id == EnemyType.Wraith ? "death" : "enemy_death", transform.position, 0.7f);
            else Sfx.Voice(def.undead || def.id == EnemyType.Golem || def.id == EnemyType.Wraith ? "death" : rig.Female ? "f_death" : "enemy_death", transform.position, 0.6f, 0.55f, 0.6f, 1.2f);
            // your blow killed it: a beat of weight
            var mh = Game.I.me?.hero;
            if (mh && !mh.down && mh.LastSwingAge < 0.6f && Hero.Flat(mh.Pos - transform.position).magnitude < 5f)
            {
                Game.I.HitStop(def.boss ? 0.2f : 0.07f);
                Game.I.cam.Kick(Hero.Flat(transform.position - mh.Pos), def.boss ? 0.25f : 0.1f);
                Sfx.Play("boom", transform.position, 0.25f);
            }
            Decals.Add(DecalKind.Blood, transform.position, 1.3f * def.scale, BloodColor);
            if (def.undead && !def.boss) Vfx.Impact(transform.position + Vector3.up * 0.8f, Vector3.up, ImpactKind.Bone, 30);
            else if (!def.boss) Vfx.Impact(transform.position + Vector3.up * 0.4f, Vector3.up, ImpactKind.Dust, 10);
            Fx.Embers(transform, Vector3.up * 0.2f, 0.4f * def.scale);
            if (handGlow) handGlow.Stop();
            if (def.boss) Sfx.Play("roar", transform.position, 1f, 0.3f);
        }
    }
}
