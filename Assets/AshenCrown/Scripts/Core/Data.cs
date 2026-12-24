using UnityEngine;

namespace AshenCrown
{
    public enum HeroClass : byte { Knight, Pyromancer, Rogue, Warden }

    /// <summary>What an ability does when the host resolves it. Shared by heroes; numbers live in AbilityDef.</summary>
    public enum Eff : byte
    {
        Cone,         // melee arc in front
        Bolt,         // projectile, hits first enemy
        Fireball,     // projectile that explodes
        Dash,         // move forward, damage along the path
        Taunt,        // enemies near target the caster
        Guard,        // damage reduction buff
        BurnZone,     // ground fire at aim
        Blink,        // teleport + burst at start
        Meteor,       // delayed big blast at aim + burn zone
        OilZone,      // slow zone, explodes with fire
        Vanish,       // stealth, next hit doubled
        Spin,         // repeated hits around caster
        Heal,         // heal allies around caster
        Ward,         // ally damage reduction zone on caster
        Hook,         // pull targeted enemy
        Sanctuary,    // heal allies + hurt enemies zone on caster
        Slam,         // big ground slam around caster
        Smoke,        // thrown smoke cloud: enemies inside are blind, the thrower hides and hits twice as hard from it
    }

    public enum DmgType : byte { Slash, Blunt, Pierce, Fire }
    public enum ArmorType : byte { Flesh, Armored, Bone, Stone }

    /// <summary>Damage types against what an enemy is made of: maces crush armour and bone, blades cut flesh, daggers find gaps, fire burns the dead.</summary>
    public static class DamageTypes
    {
        public static DmgType Of(HeroClass c, bool fire) => fire ? DmgType.Fire : c switch
        {
            HeroClass.Knight => DmgType.Blunt, HeroClass.Rogue => DmgType.Pierce, HeroClass.Warden => DmgType.Slash, _ => DmgType.Fire,
        };

        public static ArmorType Of(EnemyType t) => t switch
        {
            EnemyType.Soldier or EnemyType.SiegeCaptain or EnemyType.AshenKing or EnemyType.Brute or EnemyType.RimeWarden
                or EnemyType.Legionnaire or EnemyType.CinderMarshal or EnemyType.EmberCrown => ArmorType.Armored,
            EnemyType.Hollow or EnemyType.SkeletonArcher or EnemyType.BoneAbbot or EnemyType.Wraith or EnemyType.Damned => ArmorType.Bone,
            EnemyType.Golem or EnemyType.Forgemaster or EnemyType.AshColossus => ArmorType.Stone,
            _ => ArmorType.Flesh,
        };

        static readonly float[,] Mul =
        {   //           Flesh  Armored Bone  Stone
            /* Slash  */ { 1.2f, 0.8f, 0.9f, 0.78f },
            /* Blunt  */ { 0.95f, 1.25f, 1.3f, 1.15f },
            /* Pierce */ { 1.15f, 0.9f, 0.8f, 0.78f },
            /* Fire   */ { 1.0f, 0.9f, 1.3f, 0.75f },   // softened after the Forge test: no class gets walled
        };
        public static float Factor(DmgType d, ArmorType a) => Mul[(int)d, (int)a];
    }

    public class AbilityDef
    {
        public string name, desc;
        public Eff fx;
        public float cooldown, damage, range, radius, duration, stun;
        public bool fire;          // counts as fire (ignites oil)
        public string anim = "Sword_Attack";
        public string[] anims;        // basic attacks cycle through these (different swings, not a combo)
        public bool fullBody;         // dashes etc. play on the whole body even while moving
        public AbilityDef Clone() => (AbilityDef)MemberwiseClone();
        public float lockTime = 0.45f;  // movement slowed while casting
    }

    public class ClassDef
    {
        public HeroClass id;
        public string name, role, mat, weaponR, weaponL;
        public string idle = "Sword_Idle";
        public float hp, speed;
        public Color color;
        public AbilityDef basic;
        public AbilityDef[] abilities; // 1, 2, 3, R

        public static readonly ClassDef[] All =
        {
            new ClassDef
            {
                id = HeroClass.Knight, name = "Knight", role = "Tank", mat = "C_Knight",
                weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 160, speed = 5.2f, idle = "Idle_Shield_Loop",
                color = new Color(0.75f, 0.8f, 0.9f),
                basic = new AbilityDef { name = "Mace", fx = Eff.Cone, cooldown = 0.75f, damage = 18, range = 2.7f, radius = 100, anims = new[] { "Sword_Heavy_A", "Sword_Heavy_B", "Sword_Heavy_C" } },
                abilities = new[]
                {
                    new AbilityDef { name = "Shield Bash", desc = "Charge forward, stun what you hit.", fx = Eff.Dash, cooldown = 6, damage = 22, range = 5, radius = 1.6f, stun = 1.4f, anim = "Shield_Dash", fullBody = true },
                    new AbilityDef { name = "Taunt", desc = "Enemies nearby attack you. Take 40% less damage for 5 s.", fx = Eff.Taunt, cooldown = 14, range = 11, duration = 5, anim = "Taunt_Roar" },
                    new AbilityDef { name = "Guard", desc = "Raise your shield: 70% less damage for 3 s.", fx = Eff.Guard, cooldown = 10, duration = 3, anim = "Sword_Block", lockTime = 0.2f },
                    new AbilityDef { name = "Judgement", desc = "Slam the ground: huge damage and stun around you.", fx = Eff.Slam, cooldown = 45, damage = 90, radius = 6.5f, stun = 2f, anim = "Sword_GroundPound", fullBody = true, lockTime = 0.8f },
                },
            },
            new ClassDef
            {
                id = HeroClass.Pyromancer, name = "Pyromancer", role = "Ranged damage", mat = "C_Pyro",
                weaponR = null, weaponL = null, hp = 100, speed = 5.4f, idle = "Spell_Simple_Idle_Loop",
                color = new Color(1f, 0.45f, 0.15f),
                basic = new AbilityDef { name = "Firebolt", fx = Eff.Bolt, cooldown = 0.55f, damage = 13, range = 28, radius = 0.5f, fire = true, anim = "Spell_Simple_Shoot", lockTime = 0.25f },
                abilities = new[]
                {
                    new AbilityDef { name = "Fireball", desc = "Exploding fireball.", fx = Eff.Fireball, cooldown = 5, damage = 38, range = 30, radius = 3.2f, fire = true, anim = "Cast_Fireball" },
                    new AbilityDef { name = "Burning Ground", desc = "Set the floor on fire for 5 s.", fx = Eff.BurnZone, cooldown = 12, damage = 14, range = 16, radius = 3.2f, duration = 5, fire = true, anim = "Cast_Ground" },
                    new AbilityDef { name = "Blink", desc = "Teleport where you move, leaving a fire burst.", fx = Eff.Blink, cooldown = 9, damage = 18, range = 7.5f, radius = 3f, fire = true, anim = "Spell_Simple_Shoot", lockTime = 0.1f },
                    new AbilityDef { name = "Meteor", desc = "Call down a meteor after 1 s.", fx = Eff.Meteor, cooldown = 50, damage = 160, range = 24, radius = 6, duration = 4, fire = true, anim = "Cast_Meteor", lockTime = 0.7f },
                },
            },
            new ClassDef
            {
                id = HeroClass.Rogue, name = "Rogue", role = "Melee damage", mat = "C_Rogue",
                weaponR = "ornate_medieval_dagger", weaponL = "ornate_medieval_dagger", hp = 110, speed = 6.0f,
                color = new Color(0.55f, 0.85f, 0.45f),
                basic = new AbilityDef { name = "Daggers", fx = Eff.Cone, cooldown = 0.42f, damage = 11, range = 2.3f, radius = 90, anim = "Punch_Jab", anims = new[] { "Sword_Light_A", "Sword_Light_B", "Sword_Light_C", "Sword_Light_D" }, lockTime = 0.25f },
                abilities = new[]
                {
                    new AbilityDef { name = "Shadow Step", desc = "Dash through enemies, cutting them.", fx = Eff.Dash, cooldown = 6, damage = 28, range = 7.5f, radius = 1.6f, anim = "Sword_Dash", fullBody = true, lockTime = 0.3f },
                    new AbilityDef { name = "Smoke Bomb", desc = "A cloud of smoke for 6 s: enemies inside can't see (they lose you and miss half their blows), and your hits from inside it deal double.", fx = Eff.Smoke, cooldown = 12, range = 12, radius = 4f, duration = 6, anim = "OverhandThrow" },
                    new AbilityDef { name = "Vanish", desc = "Enemies lose you for 3 s. Next hit deals double.", fx = Eff.Vanish, cooldown = 16, duration = 3, anim = "Crouch_Idle_Loop", lockTime = 0.2f },
                    new AbilityDef { name = "Death Blossom", desc = "Spin for 2.5 s cutting everything around you.", fx = Eff.Spin, cooldown = 40, damage = 11, radius = 4, duration = 2.5f, anim = "Sword_Light_Combo", lockTime = 0.2f },
                },
            },
            new ClassDef
            {
                id = HeroClass.Warden, name = "Warden", role = "Support", mat = "C_Warden",
                weaponR = "wooden_axe", weaponL = "Lantern_01", hp = 130, speed = 5.3f, idle = "Sword_Idle",
                color = new Color(1f, 0.85f, 0.45f),
                basic = new AbilityDef { name = "Axe", fx = Eff.Cone, cooldown = 0.7f, damage = 15, range = 2.7f, radius = 100, anims = new[] { "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C" } },
                abilities = new[]
                {
                    new AbilityDef { name = "Mending Light", desc = "Heal allies around you.", fx = Eff.Heal, cooldown = 10, damage = 35, radius = 9, anim = "Cast_Heal" },
                    new AbilityDef { name = "Ward", desc = "Allies in the circle take 40% less damage for 6 s.", fx = Eff.Ward, cooldown = 16, radius = 4.5f, duration = 6, anim = "Cast_Ward" },
                    new AbilityDef { name = "Chain Hook", desc = "Pull an enemy to you and stun it.", fx = Eff.Hook, cooldown = 8, damage = 16, range = 14, radius = 1.2f, stun = 1f, anim = "OverhandThrow" },
                    new AbilityDef { name = "Sanctuary", desc = "Holy ground for 6 s: heals allies, burns enemies.", fx = Eff.Sanctuary, cooldown = 50, damage = 12, radius = 9, duration = 6, anim = "Cast_Summon", lockTime = 0.6f },
                },
            },
        };

        public static ClassDef Get(HeroClass c) => All[(int)c];
    }

    public enum EnemyType : byte
    {
        Hollow, Ghoul, Cultist, Brute, AshenKing,
        Soldier, Bandit, Wretch, Wraith, SkeletonArcher, Golem,
        SiegeCaptain, Huntmaster, BogMother, RimeWarden, BoneAbbot, Forgemaster,
        Mimic, Thief,
        Crawler, Skulker,
        // Act 2
        Legionnaire, Damned, CinderMarshal, AshColossus, DrownedAbbess, EmberCrown,
        Count
    }

    /// <summary>What a ranged attack or boss rain does to a hero it hits (applied on the hero's own PC).</summary>
    public enum HitFx : byte { None, Slow, Poison, Burn }

    public class EnemyDef
    {
        public EnemyDef Copy() => (EnemyDef)MemberwiseClone();
        public EnemyType id;
        public string name, mat, weaponR, weaponL;
        public float hp, speed, damage, range, windup, recover, scale, radius;
        public bool ranged, boss;
        // looks and moves (null = defaults in Enemy.Animate)
        public string move, idle;
        public string[] attacks;
        public Color bolt = new Color(0.75f, 0.3f, 1f);
        public HitFx effect;
        public bool undead;                 // climbs out of the ground
        // boss kit
        public bool slam, rain, charge, volley;
        public EnemyType[] summons;
        public HitFx rainFx = HitFx.Burn;
        public Color rainColor = new Color(1f, 0.45f, 0.1f);
        public ZoneKind? rainZone;          // rain leaves this ground behind (lava, poison)

        public static readonly EnemyDef[] All =
        {
            new EnemyDef { id = EnemyType.Hollow, name = "Hollow", mat = "C_Hollow", weaponR = "ornate_medieval_mace", hp = 60, speed = 3.3f, damage = 12, range = 2.2f, windup = 0.6f, recover = 0.9f, scale = 1f, radius = 0.45f, undead = true },
            new EnemyDef { id = EnemyType.Ghoul, name = "Ghoul", mat = "C_Ghoul", hp = 36, speed = 5.4f, damage = 8, range = 1.8f, windup = 0.35f, recover = 0.6f, scale = 0.93f, radius = 0.4f, undead = true },
            new EnemyDef { id = EnemyType.Cultist, name = "Ash Cultist", mat = "C_Cultist", hp = 45, speed = 2.9f, damage = 12, range = 13f, windup = 1.0f, recover = 1.4f, scale = 1f, radius = 0.45f, ranged = true, effect = HitFx.Burn },
            new EnemyDef { id = EnemyType.Brute, name = "Brute", mat = "C_Brute", weaponR = "wooden_axe", hp = 230, speed = 2.5f, damage = 25, range = 3.6f, windup = 1.25f, recover = 1.3f, scale = 1.45f, radius = 0.7f },
            new EnemyDef { id = EnemyType.AshenKing, name = "The Ashen King", mat = "C_Boss", weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 1400, speed = 3.2f, damage = 23, range = 4.2f, windup = 1.0f, recover = 1.1f, scale = 2.1f, radius = 1.1f, boss = true,
                idle = "Idle_Shield_Loop", attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_B" }, volley = false, slam = true, rain = true, charge = true, summons = new[] { EnemyType.Hollow, EnemyType.Ghoul, EnemyType.Cultist } },

            // area regulars
            new EnemyDef { id = EnemyType.Soldier, name = "Siege Soldier", mat = "K_Soldier", weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 75, speed = 3.4f, damage = 13, range = 2.3f, windup = 0.65f, recover = 0.9f, scale = 1f, radius = 0.45f,
                move = "Jog_Fwd_Loop", idle = "Idle_Shield_Loop", attacks = new[] { "Sword_Regular_A", "Sword_Regular_B", "Shield_OneShot" } },
            new EnemyDef { id = EnemyType.Bandit, name = "Blackwood Bandit", mat = "K_Bandit", weaponR = "ornate_medieval_dagger", weaponL = "ornate_medieval_dagger", hp = 50, speed = 5.0f, damage = 11, range = 2f, windup = 0.4f, recover = 0.7f, scale = 1f, radius = 0.42f,
                move = "Sprint_Loop", idle = "Sword_Idle", attacks = new[] { "Sword_Light_A", "Sword_Light_B", "Sword_Light_C" } },
            new EnemyDef { id = EnemyType.Wretch, name = "Bog Wretch", mat = "K_Wretch", hp = 42, speed = 3.6f, damage = 9, range = 9f, windup = 0.7f, recover = 1.1f, scale = 0.95f, radius = 0.42f, ranged = true,
                move = "Crouch_Fwd_Loop", idle = "Zombie_Idle_Loop", attacks = new[] { "OverhandThrow" }, bolt = new Color(0.45f, 0.85f, 0.2f), effect = HitFx.Poison, undead = true },
            new EnemyDef { id = EnemyType.Wraith, name = "Frost Wraith", mat = "K_Wraith", hp = 48, speed = 3.2f, damage = 12, range = 14f, windup = 0.85f, recover = 1.3f, scale = 1.05f, radius = 0.45f, ranged = true,
                move = "Walk_Formal_Loop", idle = "Spell_Simple_Idle_Loop", attacks = new[] { "Spell_Simple_Shoot" }, bolt = new Color(0.55f, 0.85f, 1f), effect = HitFx.Slow },
            new EnemyDef { id = EnemyType.SkeletonArcher, name = "Skeleton Archer", mat = "K_Skeleton", weaponL = "bow", hp = 40, speed = 3.0f, damage = 13, range = 16f, windup = 0.95f, recover = 1.2f, scale = 1f, radius = 0.42f, ranged = true,
                move = "Zombie_Walk_Fwd_Loop", idle = "Bow_Aim_Neutral", attacks = new[] { "Bow_Shoot" }, bolt = new Color(0.9f, 0.85f, 0.7f), undead = true },
            new EnemyDef { id = EnemyType.Golem, name = "Forge Golem", mat = "K_Golem", hp = 210, speed = 2.3f, damage = 20, range = 3.4f, windup = 1.25f, recover = 1.3f, scale = 1.5f, radius = 0.75f,
                move = "Walk_Fwd_Loop", idle = "Idle_FoldArms_Loop", attacks = new[] { "Melee_Uppercut", "Melee_Hook" }, effect = HitFx.Burn },

            // area bosses
            new EnemyDef { id = EnemyType.SiegeCaptain, name = "The Siege Captain", mat = "K_Captain", weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 1050, speed = 3.4f, damage = 22, range = 4f, windup = 0.85f, recover = 1f, scale = 1.9f, radius = 1f, boss = true,
                idle = "Idle_Shield_Loop", attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_B" }, slam = true, rain = true, charge = true, rainColor = new Color(1f, 0.55f, 0.2f), summons = new[] { EnemyType.Soldier, EnemyType.Soldier, EnemyType.Cultist } },
            new EnemyDef { id = EnemyType.Huntmaster, name = "The Blackwood Huntmaster", mat = "K_Hunt", weaponR = "wooden_axe", weaponL = "ornate_medieval_dagger", hp = 1000, speed = 4.4f, damage = 20, range = 3.6f, windup = 0.6f, recover = 0.8f, scale = 1.8f, radius = 0.95f, boss = true,
                attacks = new[] { "Sword_Light_A", "Sword_Light_B", "Sword_Light_C" }, charge = true, volley = true, bolt = new Color(0.8f, 0.75f, 0.6f), summons = new[] { EnemyType.Bandit, EnemyType.Bandit } },
            new EnemyDef { id = EnemyType.BogMother, name = "The Bog Mother", mat = "K_BogMother", hp = 1150, speed = 2.6f, damage = 22, range = 4.2f, windup = 1f, recover = 1.1f, scale = 2.3f, radius = 1.2f, boss = true,
                move = "Zombie_Walk_Fwd_Loop", idle = "Zombie_Idle_Loop", attacks = new[] { "Zombie_Scratch", "Zombie_Bite" }, slam = true, rain = true, rainFx = HitFx.Poison, rainColor = new Color(0.45f, 0.85f, 0.2f), rainZone = ZoneKind.Poison,
                summons = new[] { EnemyType.Wretch, EnemyType.Ghoul, EnemyType.Wretch }, undead = true },
            new EnemyDef { id = EnemyType.RimeWarden, name = "The Rime Warden", mat = "K_Rime", weaponR = "ornate_medieval_mace", hp = 1150, speed = 3f, damage = 24, range = 4.2f, windup = 0.95f, recover = 1.1f, scale = 2.2f, radius = 1.1f, boss = true,
                attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_C" }, slam = true, rain = true, volley = true, rainFx = HitFx.Slow, rainColor = new Color(0.6f, 0.85f, 1f), bolt = new Color(0.55f, 0.85f, 1f), effect = HitFx.Slow,
                summons = new[] { EnemyType.Wraith, EnemyType.Wraith } },
            new EnemyDef { id = EnemyType.BoneAbbot, name = "The Bone Abbot", mat = "K_Abbot", hp = 1000, speed = 2.7f, damage = 20, range = 15f, windup = 0.9f, recover = 1.2f, scale = 2f, radius = 1f, boss = true, ranged = true,
                move = "Walk_Formal_Loop", idle = "Spell_Simple_Idle_Loop", attacks = new[] { "Spell_Simple_Shoot" }, rain = true, volley = true, bolt = new Color(0.6f, 1f, 0.6f), rainColor = new Color(0.5f, 1f, 0.5f), rainFx = HitFx.Poison,
                summons = new[] { EnemyType.SkeletonArcher, EnemyType.Hollow, EnemyType.Hollow }, undead = true },
            new EnemyDef { id = EnemyType.Forgemaster, name = "The Forgemaster", mat = "K_Forgemaster", weaponR = "wooden_axe", hp = 1250, speed = 2.8f, damage = 28, range = 4.4f, windup = 1.05f, recover = 1.2f, scale = 2.3f, radius = 1.2f, boss = true,
                idle = "Idle_FoldArms_Loop", attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_B" }, slam = true, rain = true, charge = true, rainZone = ZoneKind.Lava, effect = HitFx.Burn,
                summons = new[] { EnemyType.Golem } },

            // random events
            new EnemyDef { id = EnemyType.Mimic, name = "Mimic", mat = "K_Mimic", hp = 340, speed = 4.6f, damage = 20, range = 2.4f, windup = 0.55f, recover = 0.8f, scale = 1.2f, radius = 0.6f,
                move = "Zombie_Run_Fwd_Loop", idle = "Zombie_Idle_Loop", attacks = new[] { "Zombie_Bite", "Zombie_Scratch" } },
            new EnemyDef { id = EnemyType.Thief, name = "Treasure Thief", mat = "K_Bandit", weaponR = "ornate_medieval_dagger", hp = 70, speed = 5.6f, damage = 6, range = 1.6f, windup = 0.4f, recover = 0.6f, scale = 0.92f, radius = 0.4f,
                move = "Sprint_Loop", idle = "Sword_Idle", attacks = new[] { "Sword_Light_A" } },
            // a ghoul that runs on all fours, low and fast; snaps at the legs
            new EnemyDef { id = EnemyType.Crawler, name = "Crawler", mat = "K_Crawler", hp = 30, speed = 4.2f, damage = 9, range = 1.7f, windup = 0.3f, recover = 0.55f, scale = 0.95f, radius = 0.45f,
                move = "Sprint_Loop", idle = "Zombie_Idle_Loop", attacks = new[] { "Zombie_Bite" } },
            // a goblin with two knives: small, quick, goes for the back
            new EnemyDef { id = EnemyType.Skulker, name = "Goblin Skulker", mat = "K_Skulker", weaponR = "ornate_medieval_dagger", weaponL = "ornate_medieval_dagger", hp = 34, speed = 5.4f, damage = 9, range = 1.8f, windup = 0.32f, recover = 0.55f, scale = 0.78f, radius = 0.36f,
                move = "Sprint_Loop", idle = "Sword_Idle", attacks = new[] { "Sword_Light_A", "Sword_Light_B", "Sword_Light_C" } },

            // ---- Act 2: beyond the throne (much harder; Sim adds the act's own scaling on top)
            // a dead legionnaire of the old wars, still marching: tough, heavy blows, burns
            new EnemyDef { id = EnemyType.Legionnaire, name = "Ash Legionnaire", mat = "K_Legion", weaponR = "ornate_medieval_mace", hp = 150, speed = 3.1f, damage = 22, range = 2.5f, windup = 0.65f, recover = 0.85f, scale = 1.08f, radius = 0.5f,
                undead = true, effect = HitFx.Burn },
            // a starved prisoner in chains: fast, frenzied, bites and claws in flurries
            new EnemyDef { id = EnemyType.Damned, name = "The Damned", mat = "K_Damned", hp = 70, speed = 5.2f, damage = 12, range = 1.9f, windup = 0.3f, recover = 0.45f, scale = 1f, radius = 0.42f,
                move = "Zombie_Run_Fwd_Loop", idle = "Zombie_Idle_Loop", attacks = new[] { "Zombie_Scratch", "Zombie_Bite" }, undead = true, effect = HitFx.Poison },
            new EnemyDef { id = EnemyType.CinderMarshal, name = "The Cinder Marshal", mat = "K_Marshal", weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 1500, speed = 3.5f, damage = 30, range = 4.2f, windup = 0.8f, recover = 0.9f, scale = 2.1f, radius = 1.05f, boss = true,
                idle = "Idle_Shield_Loop", attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_B" }, slam = true, rain = true, charge = true, rainZone = ZoneKind.Lava, effect = HitFx.Burn,
                summons = new[] { EnemyType.Legionnaire, EnemyType.Legionnaire, EnemyType.Cultist } },
            new EnemyDef { id = EnemyType.AshColossus, name = "The Ash Colossus", mat = "K_Colossus", hp = 1900, speed = 2.6f, damage = 34, range = 4.8f, windup = 1.15f, recover = 1.2f, scale = 2.8f, radius = 1.4f, boss = true,
                idle = "Idle_FoldArms_Loop", attacks = new[] { "Melee_Uppercut", "Melee_Hook" }, slam = true, rain = true, volley = true, rainColor = new Color(0.7f, 0.65f, 0.6f), bolt = new Color(0.8f, 0.6f, 0.4f),
                summons = new[] { EnemyType.Damned, EnemyType.Damned, EnemyType.Crawler } },
            new EnemyDef { id = EnemyType.DrownedAbbess, name = "The Drowned Abbess", mat = "K_Abbess", hp = 1450, speed = 2.9f, damage = 24, range = 15f, windup = 0.8f, recover = 1.0f, scale = 2.1f, radius = 1f, boss = true, ranged = true,
                idle = "Spell_Simple_Idle_Loop", attacks = new[] { "Spell_Simple_Shoot" }, rain = true, volley = true, rainFx = HitFx.Slow, rainColor = new Color(0.35f, 0.75f, 0.8f), bolt = new Color(0.4f, 0.85f, 0.9f), rainZone = ZoneKind.Bog, effect = HitFx.Slow,
                summons = new[] { EnemyType.Wretch, EnemyType.Damned, EnemyType.Wretch } },
            new EnemyDef { id = EnemyType.EmberCrown, name = "The Ember Crown", mat = "K_EmberCrown", weaponR = "ornate_medieval_mace", weaponL = "kite_shield", hp = 2600, speed = 3.4f, damage = 34, range = 4.6f, windup = 0.9f, recover = 0.95f, scale = 2.6f, radius = 1.3f, boss = true,
                idle = "Idle_Shield_Loop", attacks = new[] { "Sword_Heavy_A", "Sword_Heavy_B" }, slam = true, rain = true, charge = true, volley = true, rainZone = ZoneKind.Lava, effect = HitFx.Burn, bolt = new Color(1f, 0.5f, 0.15f),
                summons = new[] { EnemyType.Legionnaire, EnemyType.Damned, EnemyType.Golem } },
        };

        public static EnemyDef Get(EnemyType t) => All[(int)t];
    }

    public enum Blessing : byte { Might, Vigor, Haste, Endurance }

    public static class Blessings
    {
        public static string Name(Blessing b) => b switch
        {
            Blessing.Might => "Blessing of Might: +15% damage",
            Blessing.Vigor => "Blessing of Vigor: +20 max health",
            Blessing.Haste => "Blessing of Haste: -12% cooldowns",
            _ => "Blessing of Endurance: +25 stamina",
        };
    }
}
