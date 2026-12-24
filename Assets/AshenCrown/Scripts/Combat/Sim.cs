using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AshenCrown
{
    /// <summary>Host-only simulation: rooms and waves, enemy AI, the boss, projectiles, zones and all damage.</summary>
    public class Sim
    {
        readonly Game g;
        readonly Castle c;
        readonly Writer w = new Writer();
        ushort nextEnemy = 1, nextZone = 1;
        float flowT, wipeT, endT = -1;
        int[,] dist;
        readonly List<(float t, Action a)> timers = new List<(float, Action)>();
        float now;

        class RoomRun { public List<List<EnemyType>> waves = new List<List<EnemyType>>(); public int wave; public float nextT, arenaEnd; }
        public const float ArenaTime = 40f;
        public static readonly int[] MerchantCost = { 20, 50, 35 };   // heal, relic, gear

        /// <summary>Blacksmith prices for this player's gear (-1 = can't: maxed, or nothing to reforge).</summary>
        public static int SmithCost(PlayerInfo p, int opt)
        {
            if (p == null) return -1;
            if (opt == 2) return p.gear[0].valid ? 30 : -1;
            var gr = p.gear[opt & 1];
            if (!gr.valid) return 25;
            return gr.rarity >= Rarity.Legendary ? -1 : new[] { 40, 70, 110 }[(int)gr.rarity];
        }

        void Smith(PlayerInfo p, int opt)
        {
            int slot = opt == 2 ? 0 : opt & 1;
            var gr = p.gear[slot];
            if (opt == 2)
            {
                if (!gr.valid) return;
                var mods = new List<WMod>(); for (int i = 1; i < (int)WMod.Count; i++) if ((WMod)i != gr.W) mods.Add((WMod)i);
                gr.mod = (byte)mods[Random.Range(0, mods.Count)];
            }
            else if (!gr.valid) gr = slot == 0 ? Gear.Weapon(WMod.Plain, Rarity.Common) : Gear.Armour(AMod.Plain, Rarity.Common);
            else if (gr.rarity < Rarity.Legendary) gr.rarity++;
            else return;
            p.gear[slot] = gr;
            var gw = new Writer(); gw.Reset(Msg.GearSet).U8(p.pid); gr.Write(gw);
            g.Broadcast(gw, true);
            g.OnGear(p, slot);
            g.HostNotice(p.name + " had the blacksmith work on their gear");
        }
        bool cursed;                                                    // altar: enemies hit harder this floor
        readonly Dictionary<int, RoomRun> runs = new Dictionary<int, RoomRun>();

        class HostProj
        {
            public Vector3 pos, dir; public float speed, left, radius, damage, blast; public PlayerInfo owner; public Enemy fromEnemy; public bool fire; public int slot = -1;
            public int volley;   // bolts of one fan share this: the fan hits each hero once
        }
        int volleyIds;
        readonly HashSet<long> volleyHits = new HashSet<long>();
        readonly List<HostProj> projs = new List<HostProj>();

        public Sim(Game game)
        {
            g = game; c = game.castle;
            dist = new int[c.W, c.H];
            // random events for this floor
            if (!c.FinalFloor && Random.value < 0.4f) thiefAt = Random.Range(35f, 110f);
            if (g.floor >= 1 && !c.FinalFloor && Random.value < 0.45f) championAt = Random.Range(45f, 120f);
            mimicChance = g.floor >= 1 ? 0.3f : 0f;
            if (AutoTest.Running && AutoTest.ForceEvents) { thiefAt = 4f; championAt = 6f; mimicChance = 1f; }
        }

        // ------------------------------------------------------------ random events: the thief, a wandering champion, mimics

        float thiefAt = -1, championAt = -1, mimicChance, floorTime;
        Enemy thief; float thiefT;

        bool FightOn { get { foreach (var s in g.roomState) if (s == 1) return true; return false; } }

        Vector3 EventSpot(float minD, float maxD)
        {
            Hero h = null; foreach (var p in g.players) if (p.hero && !p.hero.down) { h = p.hero; break; }
            if (!h) return Vector3.zero;
            for (int t = 0; t < 80; t++)
            {
                var p = h.Pos + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(minD, maxD);
                p.y = 0;
                if (!c.Walkable(p)) continue;
                int ri = c.RoomAt(p);
                if (ri >= 0 && (g.roomState[ri] == 1 || (c.rooms[ri].Gated && g.roomState[ri] == 0))) continue;   // not in a fight, not in a room that would start one
                return p;
            }
            return Vector3.zero;
        }

        void Events(float dt)
        {
            floorTime += dt;
            if (thiefAt > 0 && floorTime >= thiefAt && !FightOn)
            {
                var p = EventSpot(9f, 16f);
                if (p != Vector3.zero)
                {
                    thiefAt = -1;
                    thief = SpawnEnemy(EnemyType.Thief, p, -1);
                    thief.engage = true; thiefT = 0;
                    g.HostNotice("A thief is making off with a sack of souls! Catch him!");
                }
            }
            if (championAt > 0 && floorTime >= championAt && !FightOn)
            {
                var p = EventSpot(18f, 30f);
                if (p != Vector3.zero)
                {
                    championAt = -1;
                    var ae = c.biome.enemies;
                    SpawnEnemy(Random.value < 0.6f ? ae[3] : ae[0], p, -1, true);
                    g.HostNotice("A champion stalks this floor. It is hunting you.");
                }
            }
            if (thief && thief.Alive)
            {
                thiefT += dt;
                float near = float.MaxValue;
                foreach (var pl in g.players) if (pl.hero && !pl.hero.down) near = Mathf.Min(near, Hero.Flat(pl.hero.Pos - thief.transform.position).magnitude);
                if (thiefT > 24f || near > 40f)
                {
                    g.enemies.Remove(thief.id);
                    w.Reset(Msg.Escape).U16(thief.id); g.Broadcast(w, true);
                    thief.Escape();
                    g.HostNotice("The thief got away");
                    thief = null;
                }
            }
        }

        /// <summary>The thief runs from the nearest hero, cutting sideways when cornered.</summary>
        void Flee(Enemy e, float dt)
        {
            var pos = e.transform.position;
            Vector3 away = Vector3.zero;
            foreach (var p in g.players)
            {
                if (!p.hero || p.hero.down) continue;
                var d = Hero.Flat(pos - p.hero.Pos);
                away += d.normalized / Mathf.Max(1f, d.magnitude * 0.3f);
            }
            if (away.sqrMagnitude < 1e-4f) away = e.transform.forward;
            var dir = away.normalized;
            // look a little ahead: blocked → try left or right
            e.fleeSideT -= dt;
            if (!c.Walkable(pos + dir * 1.5f))
            {
                // keep the side picked last (for a second and a half): flipping each frame left the thief running sideways
                if (e.fleeSideT <= 0f || e.fleeSide == 0)
                {
                    var l0 = Quaternion.Euler(0, 75, 0) * dir;
                    e.fleeSide = c.Walkable(pos + l0 * 1.5f) ? 1 : -1;
                    e.fleeSideT = 1.5f;
                }
                var side = Quaternion.Euler(0, 75 * e.fleeSide, 0) * dir;
                var other = Quaternion.Euler(0, -75 * e.fleeSide, 0) * dir;
                dir = c.Walkable(pos + side * 1.5f) ? side : c.Walkable(pos + other * 1.5f) ? other : -dir;
            }
            Move(e, dir, e.def.speed, dt);
            // a runner faces where it actually goes (sliding along a wall it ran half sideways), the rig smooths the turn
            var went = Hero.Flat(e.transform.position - pos);
            Face(e, went.sqrMagnitude > 1e-6f ? went : dir, dt * 30f);
        }

        /// <summary>Knocked into lava, bog or poison: the world finishes the job.</summary>
        void EnvCheck(Enemy e, Vector3 ahead)
        {
            if (e.def.boss || !e.Alive) return;
            foreach (var z in g.zones.Values)
            {
                if (z.kind != ZoneKind.Lava && z.kind != ZoneKind.Bog && z.kind != ZoneKind.Poison) continue;
                if (Hero.Flat(z.pos - ahead).magnitude > z.radius) continue;
                var at = ahead;
                e.transform.position = new Vector3(ahead.x, 0, ahead.z);   // over the edge
                if (z.kind == ZoneKind.Lava) { Combo("Into the lava", at); HitEnemy(e, e.maxHp * 2f, null, true, 0, false); }
                else if (z.kind == ZoneKind.Bog) { Combo("Swallowed by the bog", at); HitEnemy(e, e.maxHp * 0.65f, null, false, 2f, false); }
                else { Combo("Poisoned pit", at); HitEnemy(e, e.maxHp * 0.45f, null, false, 1f, false); }
                e.knockVel = Vector3.zero;
                return;
            }
        }

        int N => Mathf.Max(1, g.players.Count);
        // ×1.12 / ×1.08: combos and charged blows raised hero damage
        float HpScale(bool boss) => (1f + 0.22f * g.floor) * (1f + (boss ? 0.75f : 0.55f) * (N - 1)) * (boss ? 1.08f : 1.12f) * (Act2 ? 1.35f : 1f);
        float DmgScale => (1f + 0.1f * g.floor) * (cursed ? 1.25f : 1f) * (Act2 ? 1.25f : 1f);   // gentler late floors (balance pass); Act 2 much harder
        bool Act2 => c.area >= Area.Citadel;

        void After(float delay, Action a) => timers.Add((now + delay, a));

        /// <summary>In the camp: only what a hero's own blows need (timers, missiles, ground effects) for the training dummy.</summary>
        public void CampTick(float dt)
        {
            now += dt;
            for (int i = timers.Count - 1; i >= 0; i--)
                if (now >= timers[i].t) { var a = timers[i].a; timers.RemoveAt(i); a(); }
            Projectiles(dt);
            Zones(dt);
            Auras(dt);
        }

        float auraT;
        /// <summary>Relics worn as auras: the Ember Halo sets close enemies alight, the Frost Mantle slows them.</summary>
        void Auras(float dt)
        {
            auraT -= dt;
            if (auraT > 0) return;
            auraT = 0.4f;
            foreach (var p in g.players)
            {
                if (!p.hero || p.hero.down) continue;
                bool halo = p.Has(R.EmberHalo), mantle = p.Has(R.FrostMantle);
                if (!halo && !mantle) continue;
                foreach (var e in g.enemies.Values)
                {
                    if (!e || !e.Alive || e.state == 0) continue;
                    float d = Hero.Flat(e.transform.position - p.hero.Pos).magnitude;
                    if (halo && d < 3f && !e.def.boss) { e.burnT = Mathf.Max(e.burnT, 2f); e.burnDps = Mathf.Max(e.burnDps, 4f); }
                    if (mantle && d < 3.5f) e.slowT = Mathf.Max(e.slowT, 0.8f);
                }
            }
        }

        public void Tick(float dt)
        {
            now += dt;
            for (int i = timers.Count - 1; i >= 0; i--)
                if (now >= timers[i].t) { var a = timers[i].a; timers.RemoveAt(i); a(); }
            if (g.state != GameState.Play) return;

            Rooms(dt);
            Events(dt);
            flowT -= dt;
            if (flowT <= 0) { flowT = 0.25f; Flow(); Surround(); }
            var list = new List<Enemy>(g.enemies.Values);
            foreach (var e in list) if (e && e.Alive) Ai(e, dt);
            Projectiles(dt);
            Zones(dt);

            bool anyone = false, allDown = true;
            foreach (var p in g.players) if (p.hero) { anyone = true; if (!p.hero.down) allDown = false; }
            if (anyone && allDown) { wipeT += dt; if (wipeT > 2.5f) g.HostGameEnd(false); }
            else wipeT = 0;
            if (endT > 0 && now >= endT) { endT = -1; g.HostGameEnd(true); }
        }

        // ------------------------------------------------------------ rooms and waves

        float hazardT = 3f;

        /// <summary>Area hazards while a fight is on.</summary>
        void AreaHazards(float dt)
        {
            float every = Hazards.Interval(c.Look);
            if (every <= 0) return;
            int active = -1;
            for (int i = 0; i < c.rooms.Count; i++) if (g.roomState[i] == 1) active = i;
            if (active < 0) return;
            hazardT -= dt;
            if (hazardT > 0) return;
            hazardT = every * Random.Range(0.8f, 1.2f);
            var r = c.rooms[active];
            if (c.Look == Area.Catacombs)
            {
                var plates = c.spikes.FindAll(p => r.Contains(p, 0.5f));
                for (int k = 0; k < 2 && plates.Count > 0; k++)
                {
                    int i = Random.Range(0, plates.Count);
                    Hazard(HazardKind.Spikes, plates[i]); plates.RemoveAt(i);
                }
                return;
            }
            var kind = c.Look == Area.Courtyard ? HazardKind.SiegeStrike : HazardKind.Icicle;
            int n = kind == HazardKind.Icicle ? 1 + N / 2 : 1;
            for (int k = 0; k < n; k++)
            {
                var heroes = g.players.FindAll(p => p.hero && !p.hero.down && r.Contains(p.hero.Pos, 0f));
                if (heroes.Count == 0) return;
                var at = heroes[Random.Range(0, heroes.Count)].hero.Pos + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
                if (!c.Walkable(at)) continue;
                Hazard(kind, at);
            }
        }

        void Hazard(HazardKind kind, Vector3 pos)
        {
            pos.y = 0;
            Hazards.Show(kind, pos);
            w.Reset(Msg.Hazard).U8((byte)kind).V2(pos);
            g.Broadcast(w, true);
            float rad = Hazards.Radius(kind);
            int dmg = Mathf.RoundToInt(Hazards.Damage(kind) * DmgScale);
            After(Hazards.Windup(kind), () =>
            {
                if (g.state != GameState.Play) return;
                HeroesInCircle(pos, rad, dmg, pos, null, Hazards.Effect(kind));
                foreach (var e in new List<Enemy>(g.enemies.Values))
                        if (e && e.Alive && !e.def.boss && Hero.Flat(e.transform.position - pos).magnitude < rad + e.def.radius) HitEnemy(e, dmg * 1.5f, null, false, 0, false);
            });
        }

        void Rooms(float dt)
        {
            AreaHazards(dt);
            for (int i = 0; i < c.rooms.Count; i++)
            {
                var r = c.rooms[i];
                if (!r.Gated) continue;
                byte st = g.roomState[i];
                if (st == 0)
                {
                    foreach (var p in g.players)
                        if (p.hero && !p.hero.down && r.Contains(p.hero.Pos, 1.6f)) { Activate(r); break; }
                }
                else if (st == 1) Progress(r);
            }
        }

        void Activate(Room r)
        {
            g.HostRoom(r.index, 1);
            var run = new RoomRun { nextT = now + 0.8f };
            int f = g.floor, extra = N - 1 + (Act2 ? 1 : 0);
            var bio = c.biome;
            var ae = bio.enemies;   // [0],[1] regulars, [2] ranged or third, [3] heavy
            EnemyType Pick(bool late)
            {
                float roll = Random.value;
                if (f == 0) return roll < 0.5f ? ae[0] : roll < 0.82f ? ae[1] : ae[2];
                return roll < 0.36f ? ae[0] : roll < 0.64f ? ae[1] : roll < (late ? 0.88f : 0.95f) ? ae[2] : ae[3];
            }
            switch (r.type)
            {
                case RoomType.Ambush:
                    {
                        g.HostNotice("Ambush!");
                        var a = new List<EnemyType>(); for (int k = 0; k < Omens.More(4 + f + extra); k++) a.Add(Pick(true));
                        var b = new List<EnemyType>(); for (int k = 0; k < Omens.More(3 + f + extra); k++) b.Add(Pick(true));
                        run.waves.Add(a); run.waves.Add(b);
                        run.nextT = now + 0.3f;
                        break;
                    }
                case RoomType.Arena:
                    run.arenaEnd = now + ArenaTime;
                    g.HostNotice($"Survive for {ArenaTime:0} seconds!");
                    break;
                case RoomType.Combat:
                    {
                        int waves = f == 0 ? 2 : 3;
                        for (int wv = 0; wv < waves; wv++)
                        {
                            var l = new List<EnemyType>();
                            int n = Omens.More(3 + f + extra + (wv > 0 ? 1 : 0));
                            for (int k = 0; k < n; k++) l.Add(Pick(wv > 0));
                            run.waves.Add(l);
                        }
                        break;
                    }
                case RoomType.Elite:
                    {
                        var a = new List<EnemyType> { ae[3], ae[0], ae[0] };
                        if (N > 2) a.Add(ae[3]);
                        for (int k = 0; k < extra; k++) a.Add(ae[1]);
                        var b = new List<EnemyType> { ae[2], ae[2], ae[1], ae[1] };
                        if (f >= 1) b.Add(ae[3]);
                        for (int k = 0; k < extra; k++) b.Add(ae[0]);
                        run.waves.Add(a); run.waves.Add(b);
                        break;
                    }
                case RoomType.Boss:
                    run.waves.Add(new List<EnemyType> { bio.boss });
                    run.nextT = now + 2.5f;
                    break;
            }
            runs[r.index] = run;
        }

        void Progress(Room r)
        {
            if (!runs.TryGetValue(r.index, out var run)) return;
            int alive = 0;
            foreach (var e in g.enemies.Values) if (e && e.Alive && e.room == r.index) alive++;
            if (r.type == RoomType.Arena)
            {
                if (now < run.arenaEnd)
                {
                    // a steady stream of enemies until the time runs out
                    if (now >= run.nextT && alive < 5 + 2 * N)
                    {
                        var ae = c.biome.enemies;
                        int n = 2 + N / 2;
                        for (int k = 0; k < n; k++) { float roll = Random.value; SpawnEnemy(roll < 0.4f ? ae[0] : roll < 0.75f ? ae[1] : roll < 0.93f ? ae[2] : ae[3], SpawnPoint(r, false), r.index); }
                        run.nextT = now + 4.5f;
                    }
                    return;
                }
                foreach (var e in new List<Enemy>(g.enemies.Values)) if (e && e.Alive && e.room == r.index) Kill(e);
                g.HostRoom(r.index, 2);
                g.HostNotice("You survived the arena!");
                RespawnDowned();
                GrantRandomRelics();
                foreach (var p in g.players) OfferGear(p);
                runs.Remove(r.index);
                return;
            }
            if (run.wave < run.waves.Count)
            {
                if (now >= run.nextT && (alive <= 1 || run.wave == 0))
                {
                    foreach (var t in run.waves[run.wave]) SpawnEnemy(t, SpawnPoint(r, EnemyDef.Get(t).boss), r.index);
                    run.wave++;
                    run.nextT = now + 2f;
                }
            }
            else if (alive == 0 && now >= run.nextT)
            {
                g.HostRoom(r.index, 2);
                RespawnDowned();
                if (r.type == RoomType.Elite || r.type == RoomType.Boss) { GrantRandomRelics(); foreach (var p in g.players) OfferGear(p); }
                else if (r.type == RoomType.Ambush)
                {
                    GrantRandomRelics();
                    foreach (var p in g.players) if (Random.value < 0.6f) OfferGear(p);
                    After(0.6f, () => g.HostRoom(r.index, 3));   // the bait chest opens
                }
                else if (r.type == RoomType.Combat) foreach (var p in g.players) if (Random.value < 0.4f) OfferGear(p);
                runs.Remove(r.index);
            }
        }

        void RespawnDowned()
        {
            var down = new List<PlayerInfo>();
            foreach (var p in g.players) if (p.hero && p.hero.down) down.Add(p);
            if (down.Count == 0) return;
            w.Reset(Msg.Respawn).U8(down.Count);
            foreach (var p in down) w.U8(p.pid);
            g.Broadcast(w, true);
            foreach (var p in down) if (p.local) p.hero.Respawn();
        }

        Vector3 SpawnPoint(Room r, bool boss)
        {
            if (boss) return r.Center + new Vector3(0, 0, r.rect.height * 0.25f);
            for (int tries = 0; tries < 60; tries++)
            {
                var p = new Vector3(Random.Range(r.rect.xMin + 2.5f, r.rect.xMax - 2.5f), 0, Random.Range(r.rect.yMin + 2.5f, r.rect.yMax - 2.5f));
                if (!c.Walkable(p)) continue;
                bool ok = true;
                foreach (var pl in g.players) if (pl.hero && Hero.Flat(pl.hero.Pos - p).magnitude < 5.5f) ok = false;
                if (ok) return p;
            }
            return r.Center;
        }

        public Enemy SpawnEnemy(EnemyType t, Vector3 pos, int room, bool elite = false)
        {
            var def = EnemyDef.Get(t);
            ushort id = nextEnemy++;
            var affix = elite || room < 0 ? Affix.None : Affixes.Roll(def, g.area, g.floor);
            float hp = Mathf.Round(def.hp * HpScale(def.boss) * Difficulty.EnemyHp * (elite ? 3.2f : 1f) * Affixes.HpMul(affix));
            Vector3 face = Vector3.zero;
            foreach (var p in g.players) if (p.hero) { face = p.hero.Pos - pos; break; }
            float yaw = face.sqrMagnitude > 0.01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : 180;
            var e = Enemy.Spawn(id, t, pos, yaw, hp, room, elite, affix);
            e.stateT = Enemy.SpawnTime(t);
            e.damageMul = DmgScale * Difficulty.EnemyDmg * Omens.EnemyDmg * (elite ? 1.35f : 1f);
            e.attackCd = Random.Range(0.3f, 1.2f);
            g.enemies[id] = e;
            w.Reset(Msg.EnemySpawn).U16(id).U8((byte)t).V2(pos).Yaw(yaw).F(hp).U8(room).U8((elite ? 1 : 0) | ((int)affix << 1));
            g.Broadcast(w, true);
            if (def.boss) Sfx.Play("roar", pos, 1f, 0.3f);
            return e;
        }

        // ------------------------------------------------------------ flow field toward heroes

        static readonly Vector2Int[] N8 = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1) };

        void Flow()
        {
            for (int x = 0; x < c.W; x++) for (int z = 0; z < c.H; z++) dist[x, z] = int.MaxValue;
            var q = new Queue<Vector2Int>();
            foreach (var p in g.players)
            {
                if (!p.hero || p.hero.down) continue;
                var cell = c.Cell(p.hero.Pos);
                if (!c.InGrid(cell.x, cell.y)) continue;
                dist[cell.x, cell.y] = 0; q.Enqueue(cell);
            }
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                int d = dist[cur.x, cur.y] + 1;
                for (int i = 0; i < 4; i++)
                {
                    var n = cur + N8[i];
                    if (!c.InGrid(n.x, n.y) || !c.walk[n.x, n.y] || dist[n.x, n.y] <= d) continue;
                    dist[n.x, n.y] = d; q.Enqueue(n);
                }
            }
        }

        Vector3 FlowDir(Vector3 from)
        {
            var cell = c.Cell(from);
            if (!c.InGrid(cell.x, cell.y)) return Vector3.zero;
            int best = dist[cell.x, cell.y];
            Vector2Int bc = cell;
            for (int i = 0; i < 8; i++)
            {
                var n = cell + N8[i];
                if (!c.InGrid(n.x, n.y) || !c.walk[n.x, n.y]) continue;
                if (i >= 4 && (!c.walk[cell.x + N8[i].x, cell.y] || !c.walk[cell.x, cell.y + N8[i].y])) continue;
                if (dist[n.x, n.y] < best) { best = dist[n.x, n.y]; bc = n; }
            }
            if (bc == cell) return Vector3.zero;
            return Hero.Flat(c.CellCenter(bc.x, bc.y) - from).normalized;
        }

        // ------------------------------------------------------------ enemy AI

        // ------------------------------------------------------------ surround: a few attack, the rest circle and wait

        /// <summary>
        /// For each hero: the nearest melee enemies (2, +1 when the hero has allies nearby... kept simple) get to
        /// attack; the others take spots on a ring around the hero and circle, waiting their turn. Roles move to
        /// whoever is closest every quarter second, so the pressure keeps shifting.
        /// </summary>
        public int unstuck;   // enemies pulled free (test log)

        /// <summary>
        /// An enemy that wants to reach its hero but hasn't moved for 3 s is caught on something: step it back
        /// to the middle of its room (or along the flow field), out of sight of the players when we can.
        /// </summary>
        void Unstick(Enemy e, float dt, bool wantsToMove)
        {
            if (!wantsToMove) { e.stuckT = 0; e.stuckFrom = e.transform.position; return; }
            if (Hero.Flat(e.transform.position - e.stuckFrom).sqrMagnitude > 0.25f) { e.stuckT = 0; e.stuckFrom = e.transform.position; return; }
            e.stuckT += dt;
            if (e.stuckT < 3f) return;
            e.stuckT = 0;
            Vector3 to = e.room >= 0 ? c.rooms[e.room].Center : e.transform.position + FlowDir(e.transform.position) * 2f;
            var p = Vector3.MoveTowards(e.transform.position, to, 2.5f);
            if (c.Walkable(p)) e.transform.position = p;
            e.stuckFrom = e.transform.position;
            unstuck++;
            Debug.Log($"[AI] {e.def.name} {e.id} was stuck, moved toward the room centre");
        }

        void Surround()
        {
            var byTarget = new Dictionary<int, List<Enemy>>();
            foreach (var e in g.enemies.Values)
            {
                if (!e || !e.Alive || e.def.boss || e.def.ranged || e.targetPid < 0) { if (e) e.engage = true; continue; }
                if (!byTarget.TryGetValue(e.targetPid, out var l)) byTarget[e.targetPid] = l = new List<Enemy>();
                l.Add(e);
            }
            foreach (var kv in byTarget)
            {
                var hero = g.Player(kv.Key)?.hero;
                if (!hero) continue;
                var list = kv.Value;
                list.Sort((a, b) => Hero.Flat(a.transform.position - hero.Pos).sqrMagnitude.CompareTo(Hero.Flat(b.transform.position - hero.Pos).sqrMagnitude));
                int attackers = list.Count <= 3 ? list.Count : 2 + (list.Count >= 7 ? 1 : 0);
                // heavy enemies always count as attackers (they don't dance around)
                int waiting = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    bool atk = i < attackers || e.def.scale >= 1.4f || e.state == 2;
                    e.engage = atk;
                    if (!atk)
                    {
                        // spread the waiters evenly on the ring, starting from where they already are
                        var from = Hero.Flat(e.transform.position - hero.Pos);
                        float baseAng = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
                        e.ringAngle = Mathf.LerpAngle(baseAng, baseAng + (waiting % 2 == 0 ? 1 : -1) * 18f * (waiting / 2 + 1), 0.5f);
                        waiting++;
                    }
                }
            }
        }

        Hero Target(Enemy e)
        {
            Hero best = null; float bd = float.MaxValue;
            foreach (var p in g.players)
            {
                var h = p.hero;
                if (!h || h.down || h.Vanished) continue;
                float d = Hero.Flat(h.Pos - e.transform.position).magnitude;
                if (d > 2.2f && (InZone(h.Pos, ZoneKind.Smoke) || InZone(e.transform.position, ZoneKind.Smoke))) continue;   // lost in the smoke
                if (h.Taunting && d < 13f) d -= 100f;
                if (p.pid == e.targetPid) d -= 1.5f; // stickiness
                if (d < bd) { bd = d; best = h; }
            }
            e.targetPid = best ? best.info.pid : -1;
            return best;
        }

        void Ai(Enemy e, float dt)
        {
            var def = e.def;
            e.attackCd -= dt;
            if (e.burnT > 0)
            {
                e.burnT -= dt;
                e.hookT -= dt;
                if (e.hookT <= 0) { e.hookT = 0.5f; HitEnemy(e, e.burnDps * 0.5f, null, true, 0, false); if (!e.Alive) return; }
            }
            if (e.state == 0) { e.stateT -= dt; if (e.stateT <= 0) e.state = 1; return; }
            if (e.knockVel.sqrMagnitude > 0.05f)
            {
                var np = e.transform.position + e.knockVel * dt;
                bool inRoom = e.room < 0 || g.roomState[e.room] != 1 || c.rooms[e.room].Contains(np, 0.5f);
                if (c.Walkable(np) && inRoom) e.transform.position = np;
                // knocked into a pool (pool cells can be off the walk grid: the blow carries them over the edge)
                // the reach is where the blow would carry it before it stops (v²/2a at the 40 m/s² slow-down): pool
                // edges are off the walk grid, so the body itself halts at the rim while the momentum goes on
                if (e.knockVel.sqrMagnitude > 4f) { EnvCheck(e, e.transform.position + e.knockVel.normalized * (e.def.radius + 0.2f + e.knockVel.sqrMagnitude / 80f)); if (!e.Alive) return; }
                e.knockVel = Vector3.MoveTowards(e.knockVel, Vector3.zero, 40f * dt);
            }
            if (e.stunT > 0) { e.stunT -= dt; e.state = 4; if (e.stunT <= 0) e.state = 1; return; }
            e.slowT -= dt;

            float slow = 1f;
            foreach (var z in g.zones.Values)
            {
                if ((z.kind == ZoneKind.Oil || z.kind == ZoneKind.Sanctuary) && Hero.Flat(z.pos - e.transform.position).magnitude < z.radius) slow = 0.5f;
            }
            if (e.slowT > 0) slow *= 0.65f;
            float speedMul = slow * (def.boss && e.phase > 1 ? 1.45f : def.boss && e.phase > 0 ? 1.25f : 1f) * Difficulty.EnemySpeed * e.SpeedMul;

            if (def.id == EnemyType.Thief && (e.state == 1 || e.state == 6)) { e.state = 1; Flee(e, dt); return; }
            var target = Target(e);
            var pos = e.transform.position;

            switch (e.state)
            {
                case 6:
                case 1:
                    {
                        if (!target) { e.state = 6; return; }
                        e.state = 1;
                        var to = Hero.Flat(target.Pos - pos);
                        float d = to.magnitude;
                        if (def.boss) { BossThink(e, target, d); if (e.state != 1) return; }
                        else if (e.engage && e.attackCd <= 0 && d <= def.range && (!def.ranged || Clear(pos, target.Pos)))
                        {
                            StartAttack(e, target);
                            return;
                        }
                        Vector3 dir;
                        if (!def.ranged && !def.boss && !e.engage && d < 9f)
                        {
                            // wait on the ring: keep a distance, slide around the hero, face it
                            float ringR = 3.4f + def.radius;
                            var slot = target.Pos + Quaternion.Euler(0, e.ringAngle + Mathf.Sin(Time.time * 0.6f + e.id) * 12f, 0) * Vector3.forward * ringR;
                            var toSlot = Hero.Flat(slot - pos);
                            dir = toSlot.magnitude > 0.4f ? toSlot.normalized : Vector3.zero;
                            if (d < ringR - 0.8f) dir = (dir - to.normalized).normalized;
                            Move(e, dir, def.speed * speedMul * 0.65f, dt);
                            Face(e, to, dt * 6f);
                            break;
                        }
                        if (def.ranged && d < 6.5f) dir = -to.normalized;          // keep distance
                        else if (def.ranged && d < def.range * 0.8f && Clear(pos, target.Pos)) dir = Vector3.Cross(Vector3.up, to.normalized) * (e.id % 2 == 0 ? 1 : -1) * 0.5f;
                        else if (d < 4f && Clear(pos, target.Pos)) dir = to.normalized;
                        else { dir = FlowDir(pos); if (dir == Vector3.zero) dir = to.normalized; }
                        Move(e, dir, def.speed * speedMul, dt);
                        // far off, walk where you go (head and chest still find the hero: Enemy.lookTarget); close in,
                        // square up to the target. Facing the hero the whole way slid bodies sideways round corners.
                        bool squareUp = d < Mathf.Max(5f, def.range + 1.5f) || dir.sqrMagnitude < 0.01f || def.ranged && d < def.range * 0.8f;
                        Face(e, squareUp ? to : dir, dt * (squareUp ? 6f : 4f));
                        Unstick(e, dt, d > def.range + 1f);
                        break;
                    }
                case 2:
                    Move(e, Vector3.zero, 0f, dt);   // the run carries into the wind-up and brakes over a step or two (it stopped dead)
                    e.stateT -= dt;
                    if (e.stateT <= 0) Strike(e);
                    break;
                case 3:
                    Move(e, Vector3.zero, 0f, dt);
                    e.stateT -= dt;
                    if (e.stateT <= 0) e.state = 1;
                    break;
                case 7: // charging (boss)
                    {
                        var to = Hero.Flat(e.attackAim - pos);
                        float step = 16f * dt;
                        if (to.magnitude <= step || !c.Walkable(pos + to.normalized * (step + e.def.radius)))
                        {
                            e.state = 3; e.stateT = 1.0f;
                            HeroesInCircle(pos, 2.6f, (int)(22 * e.damageMul), pos);
                            Fx.Burst(pos + Vector3.up * 0.3f, new Color(0.55f, 0.45f, 0.35f), 2f, 40, 0.6f);
                            return;
                        }
                        e.transform.position = pos + to.normalized * step;
                        foreach (var p in g.players)
                            if (p.hero && !p.hero.down && Hero.Flat(p.hero.Pos - e.transform.position).magnitude < 1.6f && e.hookT <= 0)
                            { HitPlayer(p, (int)(24 * e.damageMul), pos); e.hookT = 0.6f; }
                        e.hookT -= dt;
                        break;
                    }
            }
        }

        bool Clear(Vector3 a, Vector3 b)
        {
            var d = b - a; d.y = 0;
            return !Physics.Raycast(a + Vector3.up * 1.2f, d.normalized, d.magnitude, Layers.WorldMask);
        }

        void Move(Enemy e, Vector3 dir, float speed, float dt)
        {
            var pos = e.transform.position;
            if (WorldLife.shallows.Count > 0 && WorldLife.InShallows(pos)) speed *= 0.75f;   // wading
            // separation
            foreach (var o in g.enemies.Values)
            {
                if (!o || o == e || !o.Alive) continue;
                var d = Hero.Flat(pos - o.transform.position);
                float min = e.def.radius + o.def.radius + 0.15f;
                if (d.sqrMagnitude < min * min && d.sqrMagnitude > 1e-5f) dir += d.normalized * (min - d.magnitude) * 2f;
            }
            foreach (var p in g.players)
            {
                if (!p.hero || p.hero.down) continue;
                var d = Hero.Flat(pos - p.hero.Pos);
                float min = e.def.radius + 0.4f;
                if (d.sqrMagnitude < min * min && d.sqrMagnitude > 1e-5f) dir += d.normalized * 1.5f;
            }
            if (dir.sqrMagnitude > 1) dir.Normalize();
            // bodies have weight: they speed up and slow down over a few steps instead of snapping to full speed
            float accel = e.def.boss ? 10f : e.def.scale > 1.3f ? 9f : 16f;
            e.moveVel = Vector3.MoveTowards(e.moveVel, dir * speed, accel * dt);
            if (e.moveVel.sqrMagnitude > 1e-4f) dir = e.moveVel / Mathf.Max(speed, 0.01f);
            var next = pos + e.moveVel * dt;
            float rad = Mathf.Min(e.def.radius, 0.6f);
            if (c.Walkable(next + dir.normalized * rad)) e.transform.position = next;
            else
            {
                var nx = pos + new Vector3(dir.x, 0, 0) * speed * dt;
                var nz = pos + new Vector3(0, 0, dir.z) * speed * dt;
                if (c.Walkable(nx + Vector3.right * Mathf.Sign(dir.x) * rad)) e.transform.position = nx;
                else if (c.Walkable(nz + Vector3.forward * Mathf.Sign(dir.z) * rad)) e.transform.position = nz;
            }
            // enemies never leave a locked room
            if (e.room >= 0 && g.roomState[e.room] == 1 && !c.rooms[e.room].Contains(e.transform.position, 0.4f)) e.transform.position = pos;
            if (dt > 1e-4f) e.moveVel = Hero.Flat(e.transform.position - pos) / dt;   // what actually happened (walls, rooms)
        }

        void Face(Enemy e, Vector3 to, float k)
        {
            if (to.sqrMagnitude < 0.01f) return;
            e.transform.rotation = Quaternion.Slerp(e.transform.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(k));
        }

        void StartAttack(Enemy e, Hero target)
        {
            e.moveVel = Vector3.zero;   // planted for the blow
            var def = e.def;
            var pos = e.transform.position;
            var dir = Hero.Flat(target.Pos - pos).normalized;
            e.transform.rotation = Quaternion.LookRotation(dir);
            e.state = 2;
            e.stateT = def.ranged ? def.windup : def.windup * 1.12f;   // melee: a touch longer to read and dodge
            e.attackDir = dir;
            if (def.ranged) { e.attackKind = 1; e.attackAim = target.Pos; e.attackRadius = 0.3f; }
            else if (def.scale >= 1.4f) { e.attackKind = 2; e.attackAim = pos + dir * 1.9f * def.scale * 0.8f; e.attackRadius = 3.1f; }
            else { e.attackKind = 0; e.attackAim = pos + dir * def.range * 0.55f; e.attackRadius = def.range * 0.6f; }
            Announce(e, e.attackKind, e.attackAim, e.stateT, e.attackRadius);
        }

        void Announce(Enemy e, int kind, Vector3 aim, float windup, float radius)
        {
            var pos = e.transform.position;
            e.AttackVisual(kind, pos, e.attackDir, aim, windup, radius);
            w.Reset(Msg.EnemyAttack).U16(e.id).U8(kind).V2(pos).V2(e.attackDir).V3(aim).F(windup).F(radius);
            g.Broadcast(w, true);
        }

        void Strike(Enemy e)
        {
            var def = e.def;
            e.state = 3;
            e.stateT = def.recover * (def.boss && e.phase > 0 ? 0.75f : 1f);
            e.attackCd = def.ranged ? Random.Range(1.2f, 2.2f) : Random.Range(0.4f, 1.1f);
            int dmg = Mathf.RoundToInt(def.damage * e.damageMul);
            switch (e.attackKind)
            {
                case 0:
                case 2:
                    HeroesInCircle(e.attackAim, e.attackRadius, e.attackKind == 2 && def.boss ? Mathf.RoundToInt(34 * e.damageMul) : dmg, e.transform.position, e);
                    break;
                case 1:
                    {
                        var from = e.transform.position + Vector3.up * 1.4f * def.scale;
                        var d = Hero.Flat(e.attackAim - from).normalized;
                        projs.Add(new HostProj { pos = from + d * 0.5f, dir = d, speed = 13f, left = def.range + 4, radius = 0.32f, damage = dmg, fromEnemy = e });
                        break;
                    }
                case 4:
                    e.state = 7; e.hookT = 0;
                    break;
                case 6:
                    {
                        var from = e.transform.position + Vector3.up * 1.4f * def.scale;
                        var d0 = Hero.Flat(e.attackAim - from).normalized;
                        int n = e.phase > 0 ? 7 : 5;
                        int vid = ++volleyIds;
                        for (int k = 0; k < n; k++)
                        {
                            var d = Quaternion.Euler(0, (k - (n - 1) / 2f) * 12f, 0) * d0;
                            projs.Add(new HostProj { pos = from + d * 0.8f, dir = d, speed = 14f, left = 22f, radius = 0.35f, damage = Mathf.RoundToInt(16 * e.damageMul), fromEnemy = e, volley = vid });
                        }
                        break;
                    }
            }
        }

        void HeroesInCircle(Vector3 center, float radius, int dmg, Vector3 from, Enemy attacker = null, HitFx fx = HitFx.None)
        {
            if (attacker && fx == HitFx.None) fx = attacker.Effect;
            // blinded: an enemy swinging from inside the smoke misses half its blows
            if (attacker && InZone(attacker.transform.position, ZoneKind.Smoke) && Random.value < 0.5f)
            {
                Combo("Blind swing", attacker.transform.position);
                return;
            }
            foreach (var p in g.players)
                if (p.hero && !p.hero.down && Hero.Flat(p.hero.Pos - center).magnitude < radius + 0.35f)
                {
                    dmgSrc = attacker ? "blow: " + attacker.def.name : "area";
                    HitPlayer(p, dmg, from, fx);
                    dmgSrc = null;
                    if (attacker && attacker.Alive && p.Has(R.ThornedMail) && !p.hero.Dodging)
                        HitEnemy(attacker, dmg * 0.4f * p.Count(R.ThornedMail), p, false, 0, false);
                    if (attacker && attacker.Alive && p.gear[1].valid && p.gear[1].A == AMod.Spiked && !p.hero.Dodging)
                        HitEnemy(attacker, dmg * 0.15f, p, false, 0, false);
                    if (attacker && attacker.Alive && p.gear[1].valid && !p.hero.Dodging && Hero.Flat(attacker.transform.position - p.hero.Pos).magnitude < 3.5f)
                    {
                        if (p.gear[1].A == AMod.Molten && !attacker.def.boss) { attacker.burnT = Mathf.Max(attacker.burnT, 3f); attacker.burnDps = Mathf.Max(attacker.burnDps, 4f); }
                        if (p.gear[1].A == AMod.Frostforged) attacker.slowT = Mathf.Max(attacker.slowT, 2f);
                    }
                }
        }

        string dmgSrc;   // tests: what is hurting the heroes (balance breakdown)
        void HitPlayer(PlayerInfo p, int amount, Vector3 from, HitFx fx = HitFx.None)
        {
            if (g.godMode && amount > 0)
            {
                string k = dmgSrc ?? "other";
                g.godBy.TryGetValue(k, out var v); g.godBy[k] = v + amount;
            }
            w.Reset(Msg.HitPlayer).U8(p.pid).U16(amount).V2(from).U8((byte)fx);
            g.SendTo(p, w, true);
        }

        // ------------------------------------------------------------ boss

        void BossThink(Enemy e, Hero target, float d)
        {
            var def = e.def;
            float hpFrac = e.hp / e.maxHp;
            if (e.phase == 0 && hpFrac < 0.5f)
            {
                // enrage: a roar and a burst of fire, then the faster second phase
                e.phase = 1; g.HostNotice(def.name + " grows furious!");
                e.phaseCd = now + 3f;   // the new move comes soon after the roar
                e.state = 3; e.stateT = 1.7f;
                e.attackDir = Hero.Flat(target.Pos - e.transform.position).normalized;
                Announce(e, 7, e.transform.position, 1.2f, 5f);
                var at = e.transform.position;
                After(0.9f, () => { if (e && e.Alive) HeroesInCircle(at, 5f, Mathf.RoundToInt(15 * e.damageMul), at); });
                return;
            }
            if (def.id == EnemyType.EmberCrown && e.phase == 1 && hpFrac < 0.25f)
            {
                // the third phase: the crown ignites, the floor around it burns for good, everything gets faster
                e.phase = 2; g.HostNotice("The Ember Crown ignites!");
                e.phaseCd = now + 2f;
                e.state = 3; e.stateT = 2.0f;
                e.attackDir = Hero.Flat(target.Pos - e.transform.position).normalized;
                Announce(e, 7, e.transform.position, 1.4f, 7f);
                var at = e.transform.position;
                After(1.2f, () =>
                {
                    if (!e || !e.Alive) return;
                    HeroesInCircle(at, 7f, Mathf.RoundToInt(22 * e.damageMul), at, null, HitFx.Burn);
                    for (int i = 0; i < 10; i++) { var z = at + Quaternion.Euler(0, i * 36, 0) * Vector3.forward * 8f; if (c.Walkable(z)) AddZone(ZoneKind.Burn, z, 1.6f, 9999f, 255); }
                });
                return;
            }
            if (def.summons != null && def.summons.Length > 0 && ((e.summons == 0 && hpFrac < 0.7f) || (e.summons == 1 && hpFrac < 0.35f)))
            {
                e.summons++;
                e.state = 3; e.stateT = 1.6f;
                e.attackDir = Hero.Flat(target.Pos - e.transform.position).normalized;
                Announce(e, 5, e.transform.position, 1.2f, 0);
                if (e.room < 0 || e.room >= c.rooms.Count) return;
                var r = c.rooms[e.room];
                var kinds = def.summons;
                After(1.0f, () =>
                {
                    if (!e || !e.Alive) return;
                    int n = kinds.Length + N - 1;
                    for (int i = 0; i < n; i++) SpawnEnemy(kinds[i % kinds.Length], SpawnPoint(r, false), e.room);
                });
                return;
            }
            if (e.attackCd > 0) return;
            float wmul = e.phase > 0 ? 0.8f : 1f;
            var pos = e.transform.position;
            e.attackDir = Hero.Flat(target.Pos - pos).normalized;
            float roll = Random.value;
            // enraged: the second-phase move, its own motion and warning
            if (e.phase > 0 && e.phaseCd <= now && Random.value < 0.5f) { PhaseMove(e, target); e.phaseCd = now + (e.phase > 1 ? 6f : 11f); return; }
            // each boss has one move of its own, more often once enraged
            if (e.sigCd <= now && Random.value < (e.phase > 0 ? 0.45f : 0.22f)) { Signature(e, target); e.sigCd = now + 9f; return; }
            if (d < 5f && !def.ranged)
            {
                e.state = 2;
                if (!def.slam || roll < 0.6f)
                {
                    e.attackKind = 0; e.attackAim = pos + e.attackDir * 2.6f * def.scale / 2.1f; e.attackRadius = 3.2f * Mathf.Max(0.85f, def.scale / 2.1f); e.stateT = def.windup * wmul * 1.12f;
                }
                else
                {
                    e.attackKind = 2; e.attackAim = pos; e.attackRadius = 6.5f; e.stateT = 1.35f * wmul;
                }
                e.transform.rotation = Quaternion.LookRotation(e.attackDir);
                Announce(e, e.attackKind, e.attackAim, e.stateT, e.attackRadius);
                e.attackCd = Random.Range(0.6f, 1.2f);
                return;
            }
            // ranged options: rain on every hero, a charge, a fan of bolts, a single bolt
            var opts = new List<int>();
            if (def.rain) opts.Add(3);
            if (def.charge && !def.ranged) opts.Add(4);
            if (def.volley) opts.Add(6);
            if (def.ranged) { opts.Add(1); if (d < 5f && def.slam) opts.Add(2); }
            if (opts.Count == 0 || (!def.ranged && roll < 0.2f)) return;   // walk closer
            int pick = opts[Random.Range(0, opts.Count)];
            switch (pick)
            {
                case 3:
                    {
                        e.state = 3; e.stateT = 1.8f * wmul;
                        float windup = 1.3f * wmul;
                        foreach (var p in g.players)
                        {
                            if (!p.hero || p.hero.down) continue;
                            var at = p.hero.Pos;
                            Announce(e, 3, at, windup, 2.6f);
                            int dmg = Mathf.RoundToInt(22 * e.damageMul);
                            var fx = def.rainFx; var zone = def.rainZone;
                            After(windup, () =>
                            {
                                HeroesInCircle(at, 2.6f, dmg, at, null, fx);
                                if (zone.HasValue && e && e.Alive) AddZone(zone.Value, at, 2.2f, 6f, 255);
                            });
                        }
                        e.attackCd = Random.Range(2.5f, 3.5f);
                        break;
                    }
                case 4:
                    e.state = 2; e.attackKind = 4; e.stateT = 0.7f * wmul;
                    e.attackAim = target.Pos; e.attackRadius = 1.6f;
                    e.transform.rotation = Quaternion.LookRotation(e.attackDir);
                    Announce(e, 4, e.attackAim, e.stateT, e.attackRadius);
                    e.attackCd = Random.Range(2f, 3f);
                    break;
                case 6:
                    e.state = 2; e.attackKind = 6; e.stateT = 0.9f * wmul;
                    e.attackAim = target.Pos; e.attackRadius = 0.35f;
                    e.transform.rotation = Quaternion.LookRotation(e.attackDir);
                    Announce(e, 6, e.attackAim, e.stateT, e.attackRadius);
                    e.attackCd = Random.Range(2f, 3f);
                    break;
                case 2:
                    e.state = 2; e.attackKind = 2; e.attackAim = pos; e.attackRadius = 5.5f; e.stateT = 1.2f * wmul;
                    Announce(e, 2, e.attackAim, e.stateT, e.attackRadius);
                    e.attackCd = Random.Range(1f, 1.8f);
                    break;
                default:
                    e.state = 2; e.attackKind = 1; e.stateT = def.windup * wmul;
                    e.attackAim = target.Pos; e.attackRadius = 0.35f;
                    e.transform.rotation = Quaternion.LookRotation(e.attackDir);
                    Announce(e, 1, e.attackAim, e.stateT, e.attackRadius);
                    e.attackCd = Random.Range(0.8f, 1.4f);
                    break;
            }
        }

        /// <summary>
        /// Second-phase moves (enraged bosses only): leaps onto the target, a whirlwind, a drowning scream, lines of
        /// bone, a marching hammer. Damage and zones here; the motion and warning in Enemy.AttackVisual (kind 9).
        /// </summary>
        void PhaseMove(Enemy e, Hero target)
        {
            var def = e.def; var pos = e.transform.position;
            e.attackDir = Hero.Flat(target.Pos - pos).normalized;
            if (e.attackDir.sqrMagnitude < 0.01f) e.attackDir = e.transform.forward;
            e.transform.rotation = Quaternion.LookRotation(e.attackDir);
            var room = e.room >= 0 && e.room < c.rooms.Count ? c.rooms[e.room] : null;   // spawned outside a room (tests)
            System.Func<Vector3, bool> ok = p => c.Walkable(p) && (room == null || room.Contains(p, 0.8f));
            int Dmg(float b) => Mathf.RoundToInt(b * e.damageMul);
            e.state = 3; e.stateT = 2.4f;
            e.attackCd = Random.Range(1.6f, 2.4f);
            switch (def.id)
            {
                case EnemyType.Huntmaster:     // "Whirlwind": three spinning cuts around him
                    {
                        Announce(e, 9, pos, 0.55f, 3.6f);
                        for (int k = 0; k < 3; k++)
                            After(0.55f + k * 0.42f, () => { if (e && e.Alive) HeroesInCircle(e.transform.position, 3.6f, Dmg(13), e.transform.position, e); });
                        break;
                    }
                case EnemyType.BogMother:      // "Drowning scream": everyone near is slowed and poisoned, the bog spreads
                    {
                        Announce(e, 9, pos, 1.3f, 7f);
                        After(1.3f, () => { if (!e || !e.Alive) return; HeroesInCircle(pos, 7f, Dmg(10), pos, null, HitFx.Slow); AddZone(ZoneKind.Poison, pos, 3.2f, 6f, 255); });
                        break;
                    }
                case EnemyType.BoneAbbot:      // "Grave lines": three rows of bone spikes run out toward the heroes
                    {
                        Announce(e, 9, target.Pos, 1.0f, 0f);
                        for (int l = -1; l <= 1; l++)
                        {
                            var dir = Quaternion.Euler(0, l * 24f, 0) * e.attackDir;
                            for (int i = 1; i <= 6; i++)
                            {
                                var at = pos + dir * (i * 1.6f);
                                if (!ok(at)) break;
                                After(1.0f + i * 0.12f, () => Hazard(HazardKind.Spikes, at));
                            }
                        }
                        break;
                    }
                case EnemyType.Forgemaster:    // "Hammer march": three slams stepping forward, each leaves lava
                    {
                        Announce(e, 9, pos + e.attackDir * 2.2f, 0.9f, 2.4f);
                        for (int k = 0; k < 3; k++)
                        {
                            var at = pos + e.attackDir * (2.2f + k * 2.4f);
                            if (!ok(at)) break;
                            After(0.9f + k * 0.55f, () => { if (!e || !e.Alive) return; AddZone(ZoneKind.Lava, at, 1.4f, 5f, 255); HeroesInCircle(at, 2.4f, Dmg(20), at, null, HitFx.Burn); });
                        }
                        break;
                    }
                case EnemyType.AshColossus:    // "Ash quake": three slams marching forward, each a wider ring
                    {
                        Announce(e, 9, pos + e.attackDir * 2.5f, 1.0f, 3f);
                        for (int k = 0; k < 3; k++)
                        {
                            var at = pos + e.attackDir * (2.5f + k * 3f);
                            if (!ok(at)) break;
                            float rad = 2.6f + k * 0.8f;
                            After(1.0f + k * 0.6f, () => { if (!e || !e.Alive) return; HeroesInCircle(at, rad, Dmg(24), at, e); Vfx.Shockwave(at, rad, new Color(0.7f, 0.66f, 0.6f)); });
                        }
                        break;
                    }
                case EnemyType.DrownedAbbess:  // "Undertow": everyone near is dragged slow, black water spreads
                    {
                        Announce(e, 9, pos, 1.2f, 8f);
                        After(1.2f, () => { if (!e || !e.Alive) return; HeroesInCircle(pos, 8f, Dmg(12), pos, null, HitFx.Slow); AddZone(ZoneKind.Bog, pos, 3.5f, 8f, 255); });
                        break;
                    }
                default:                       // leaps: the Siege Captain, the Rime Warden, the Ashen King land on the target
                    {
                        var aim = target.Pos;
                        if (!ok(aim)) aim = pos + e.attackDir * 3f;
                        float wind = 1.15f;
                        Announce(e, 9, aim, wind, 3.4f);
                        After(wind, () =>
                        {
                            if (!e || !e.Alive) return;
                            var land = aim - e.attackDir * (0.6f + def.radius);
                            if (ok(land)) e.transform.position = land;
                            HeroesInCircle(aim, 3.4f, Dmg(28), aim, e, def.id == EnemyType.RimeWarden ? HitFx.Slow : HitFx.None);
                            if (def.id == EnemyType.RimeWarden)
                                for (int i = 0; i < 6; i++) { var at = aim + Quaternion.Euler(0, i * 60, 0) * Vector3.forward * 3.2f; if (ok(at)) After(0.1f * i, () => Hazard(HazardKind.Icicle, at)); }
                            if (def.id == EnemyType.AshenKing || def.id == EnemyType.CinderMarshal || def.id == EnemyType.EmberCrown)
                                for (int i = 0; i < 6; i++) { var at = aim + Quaternion.Euler(0, i * 60, 0) * Vector3.forward * 2.8f; if (ok(at)) AddZone(ZoneKind.Burn, at, 1.4f, 4f, 255); }
                        });
                        break;
                    }
            }
        }

        /// <summary>The boss's own move, built from hazards and ground zones so every peer sees it.</summary>
        void Signature(Enemy e, Hero target)
        {
            var def = e.def; var pos = e.transform.position;
            e.attackDir = Hero.Flat(target.Pos - pos).normalized;
            e.transform.rotation = Quaternion.LookRotation(e.attackDir);
            e.state = 3; e.stateT = 2.2f;
            e.attackCd = Random.Range(1.5f, 2.2f);
            Announce(e, 8, target.Pos, 1.1f, 0f);
            var room = e.room >= 0 && e.room < c.rooms.Count ? c.rooms[e.room] : null;   // spawned outside a room (tests)
            System.Func<Vector3, bool> ok = p => c.Walkable(p) && (room == null || room.Contains(p, 0.8f));
            switch (def.id)
            {
                case EnemyType.SiegeCaptain:   // "Call the catapults": boulders around every hero
                    g.HostNotice("The Siege Captain calls the catapults!");
                    foreach (var p in g.players)
                        if (p.hero && !p.hero.down)
                            for (int i = 0; i < 3; i++)
                            {
                                var at = p.hero.Pos + Quaternion.Euler(0, i * 120 + Random.Range(0, 60), 0) * Vector3.forward * Random.Range(0.5f, 3f);
                                if (ok(at)) After(i * 0.35f, () => Hazard(HazardKind.SiegeStrike, at));
                            }
                    break;
                case EnemyType.Huntmaster:     // "Hunting horn": bandits rush in, then a charge
                    g.HostNotice("The Huntmaster sounds his horn!");
                    if (room != null) for (int i = 0; i < 1 + N; i++) SpawnEnemy(EnemyType.Bandit, SpawnPoint(room, false), e.room);
                    After(1.2f, () => { if (e && e.Alive && target) { e.state = 2; e.attackKind = 4; e.stateT = 0.6f; e.attackAim = target.Pos; e.attackRadius = 1.6f; Announce(e, 4, e.attackAim, e.stateT, e.attackRadius); } });
                    break;
                case EnemyType.BogMother:      // "Bog eruption": poison pools burst under every hero
                    foreach (var p in g.players)
                        if (p.hero && !p.hero.down)
                        {
                            var at = p.hero.Pos;
                            Announce(e, 3, at, 1.2f, 2.6f);
                            After(1.2f, () => { HeroesInCircle(at, 2.6f, Mathf.RoundToInt(14 * e.damageMul), at, null, HitFx.Poison); AddZone(ZoneKind.Poison, at, 2.6f, 7f, 255); });
                        }
                    break;
                case EnemyType.RimeWarden:     // "Glacial ring": icicles fall in a circle around him
                    for (int i = 0; i < 10; i++)
                    {
                        var at = pos + Quaternion.Euler(0, i * 36, 0) * Vector3.forward * 5.5f;
                        if (ok(at)) After(i * 0.08f, () => Hazard(HazardKind.Icicle, at));
                    }
                    break;
                case EnemyType.BoneAbbot:      // "Bone prison": spikes close in around the target
                    for (int i = 0; i < 6; i++)
                    {
                        var at = target.Pos + Quaternion.Euler(0, i * 60, 0) * Vector3.forward * 2.2f;
                        if (ok(at)) Hazard(HazardKind.Spikes, at);
                    }
                    After(0.5f, () => { if (target && ok(target.Pos)) Hazard(HazardKind.Spikes, target.Pos); });
                    break;
                case EnemyType.Forgemaster:    // "Molten fissure": a line of lava toward the target
                    for (int i = 1; i <= 4; i++)
                    {
                        var at = pos + e.attackDir * (i * 2.6f);
                        if (!ok(at)) break;
                        After(0.5f + i * 0.2f, () => { AddZone(ZoneKind.Lava, at, 1.6f, 6f, 255); HeroesInCircle(at, 1.6f, Mathf.RoundToInt(16 * e.damageMul), at, null, HitFx.Burn); });
                    }
                    break;
                case EnemyType.CinderMarshal:  // "Fire on the walls": burning shot falls around every hero
                    g.HostNotice("The Cinder Marshal calls down the fire!");
                    foreach (var p in g.players)
                        if (p.hero && !p.hero.down)
                            for (int i = 0; i < 4; i++)
                            {
                                var at = p.hero.Pos + Quaternion.Euler(0, i * 90 + Random.Range(0, 60), 0) * Vector3.forward * Random.Range(0.5f, 3.2f);
                                if (ok(at)) After(i * 0.3f, () => { Hazard(HazardKind.SiegeStrike, at); AddZone(ZoneKind.Burn, at, 1.2f, 4f, 255); });
                            }
                    break;
                case EnemyType.AshColossus:    // "Ashfall": grey boulders rain over the whole room
                    for (int i = 0; i < 6 + 2 * N; i++)
                    {
                        var at = (room != null ? room.Center : pos) + new Vector3(Random.Range(-9f, 9f), 0, Random.Range(-9f, 9f));
                        if (ok(at)) After(0.4f + i * 0.15f, () => Hazard(HazardKind.SiegeStrike, at));
                    }
                    break;
                case EnemyType.DrownedAbbess:  // "Black tide": the water rises under every hero
                    foreach (var p in g.players)
                        if (p.hero && !p.hero.down)
                        {
                            var at = p.hero.Pos;
                            Announce(e, 3, at, 1.1f, 2.8f);
                            After(1.1f, () => { HeroesInCircle(at, 2.8f, Mathf.RoundToInt(16 * e.damageMul), at, null, HitFx.Slow); AddZone(ZoneKind.Bog, at, 2.8f, 7f, 255); });
                        }
                    break;
                case EnemyType.EmberCrown:     // "Crown of embers": two rings of fire, the outer one after the inner
                    for (int ring = 0; ring < 2; ring++)
                        for (int i = 0; i < 8 + ring * 4; i++)
                        {
                            var at = pos + Quaternion.Euler(0, i * (360f / (8 + ring * 4)), 0) * Vector3.forward * (4.5f + ring * 3f);
                            float t = 0.8f + ring * 0.8f;
                            if (ok(at)) After(t, () => AddZone(ZoneKind.Burn, at, 1.8f, 5f, 255));
                        }
                    break;
                default:                       // the Ashen King: "Crown of embers", a ring of fire around him
                    for (int i = 0; i < 8; i++)
                    {
                        var at = pos + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 4.5f;
                        if (ok(at)) After(0.8f, () => AddZone(ZoneKind.Burn, at, 1.8f, 5f, 255));
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ projectiles and zones

        void Projectiles(float dt)
        {
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                float step = p.speed * dt;
                bool end = false;
                if (Physics.Raycast(p.pos, p.dir, out var hit, step + 0.1f, Layers.SolidMask)) { step = hit.distance; end = true; }
                p.pos += p.dir * step;
                p.left -= step;
                if (p.left <= 0) end = true;

                if (p.fire) foreach (var z in new List<Zone>(g.zones.Values))
                        if (z.kind == ZoneKind.Oil && Hero.Flat(z.pos - p.pos).magnitude < z.radius) Explode(z);

                if (p.fromEnemy != null)
                {
                    foreach (var pl in g.players)
                        if (pl.hero && !pl.hero.down && Hero.Flat(pl.hero.Pos - p.pos).magnitude < 0.45f + p.radius)
                        {
                            // one bolt of a fan per hero: the rest fly past
                            if (p.volley > 0 && !volleyHits.Add(((long)p.volley << 8) | pl.pid)) { end = true; break; }
                            if (volleyHits.Count > 4096) volleyHits.Clear();
                            dmgSrc = "bolt: " + (p.fromEnemy ? p.fromEnemy.def.name : "?"); HitPlayer(pl, (int)p.damage, p.pos, p.fromEnemy ? p.fromEnemy.Effect : HitFx.None); dmgSrc = null; end = true; break;
                        }
                }
                else if (!end)
                {
                    foreach (var e in g.enemies.Values)
                        if (e && e.Alive && Hero.Flat(e.transform.position - p.pos).magnitude < e.def.radius + p.radius + 0.2f)
                        {
                            curSlot = p.slot;
                            if (p.blast <= 0) HitEnemy(e, p.damage, p.owner, p.fire, 0);
                            curSlot = -1;
                            end = true; break;
                        }
                }
                if (end)
                {
                    if (p.blast > 0) { curSlot = p.slot; Blast(p.pos, p.blast, p.damage, p.owner, p.fire, 0); curSlot = -1; }
                    projs.RemoveAt(i);
                }
            }
        }

        void Zones(float dt)
        {
            foreach (var z in new List<Zone>(g.zones.Values))
            {
                z.tick -= dt;
                if (z.tick > 0) continue;
                var owner = g.Player(z.owner);
                switch (z.kind)
                {
                    case ZoneKind.Burn:
                        z.tick = 0.5f;
                        foreach (var sz in g.zones.Values)
                            if (sz.kind == ZoneKind.Sanctuary && Hero.Flat(sz.pos - z.pos).magnitude < sz.radius + z.radius * 0.5f)
                            {
                                if (!z.holy) { z.holy = true; Combo("Holy Fire", z.pos); }
                                foreach (var hp in g.players)
                                    if (hp.hero && !hp.hero.down && Hero.Flat(hp.hero.Pos - z.pos).magnitude < z.radius + 1f) HealPlayer(hp, 4);
                                break;
                            }
                        foreach (var e in new List<Enemy>(g.enemies.Values))
                            if (e && e.Alive && Hero.Flat(e.transform.position - z.pos).magnitude < z.radius + e.def.radius)
                                HitEnemy(e, 14 * 0.5f, owner, true, 0);
                        break;
                    case ZoneKind.Sanctuary:
                        z.tick = 1f;
                        foreach (var e in new List<Enemy>(g.enemies.Values))
                            if (e && e.Alive && Hero.Flat(e.transform.position - z.pos).magnitude < z.radius) HitEnemy(e, 12, owner, false, 0);
                        foreach (var p in g.players)
                            if (p.hero && !p.hero.down && Hero.Flat(p.hero.Pos - z.pos).magnitude < z.radius) HealPlayer(p, 8);
                        break;
                    case ZoneKind.Poison:
                    case ZoneKind.Lava:
                    case ZoneKind.Bog:
                        {
                            z.tick = 0.5f;
                            var fx = z.kind == ZoneKind.Lava ? HitFx.Burn : z.kind == ZoneKind.Poison ? HitFx.Poison : HitFx.Slow;
                            int dmg = z.kind == ZoneKind.Lava ? 7 : z.kind == ZoneKind.Poison ? 3 : 0;
                            foreach (var p in g.players)
                                if (p.hero && !p.hero.down && Hero.Flat(p.hero.Pos - z.pos).magnitude < z.radius * 0.92f)
                                { dmgSrc = "ground: " + z.kind; HitPlayer(p, dmg, z.pos, fx); dmgSrc = null; }
                            if (z.kind == ZoneKind.Lava)
                                foreach (var e in new List<Enemy>(g.enemies.Values))
                                    if (e && e.Alive && !e.def.boss && Hero.Flat(e.transform.position - z.pos).magnitude < z.radius) HitEnemy(e, 10, null, true, 0, false);
                            break;
                        }
                    default:
                        z.tick = 1f;
                        break;
                }
            }
        }

        public Zone AddZone(ZoneKind kind, Vector3 pos, float radius, float life, int owner)
        {
            ushort id = nextZone++;
            var z = new Zone(id, kind, pos, radius, life, owner);
            g.zones[id] = z;
            w.Reset(Msg.Zone).U16(id).U8((byte)kind).V2(pos).F(radius).F(life).U8(owner);
            g.Broadcast(w, true);
            if (kind == ZoneKind.Burn) IgniteOil(pos, radius);
            return z;
        }

        void Explode(Zone z)
        {
            if (!g.zones.ContainsKey(z.id)) return;
            g.zones.Remove(z.id);
            z.ExplodeVisual();
            z.Destroy();
            w.Reset(Msg.ZoneEnd).U16(z.id).Bool(true);
            g.Broadcast(w, true);
            var owner = g.Player(z.owner);
            float dmg = ClassDef.Get(HeroClass.Rogue).abilities[1].damage;
            bool kindle = AnyHas(R.Kindling);
            float rad = z.radius + 0.8f + (kindle ? 1.2f : 0f);
            if (kindle) dmg *= 1.5f;
            Combo("Oil Explosion", z.pos);
            foreach (var e in new List<Enemy>(g.enemies.Values))
                if (e && e.Alive && Hero.Flat(e.transform.position - z.pos).magnitude < rad + e.def.radius) HitEnemy(e, dmg, owner, true, 0.6f);
            AddZone(ZoneKind.Burn, z.pos, z.radius, 3f, z.owner);
        }

        void IgniteOil(Vector3 center, float radius)
        {
            foreach (var z in new List<Zone>(g.zones.Values))
                if (z.kind == ZoneKind.Oil && Hero.Flat(z.pos - center).magnitude < radius + z.radius * 0.8f) Explode(z);
        }

        void HealPlayer(PlayerInfo p, int amount)
        {
            w.Reset(Msg.HealPlayer).U8(p.pid).U16(amount);
            g.SendTo(p, w, true);
        }

        // ------------------------------------------------------------ hero abilities

        public void ResolveCast(PlayerInfo p, int packed, Vector3 pos, Vector3 dir, Vector3 aim, int target)
        {
            var hero = p.hero;
            if (!hero || hero.down) return;
            int slot = packed & 15, variant = slot == 0 ? Mathf.Clamp((packed >> 4) & 7, 0, 4) : 0;
            bool swept = (packed & 128) != 0;
            var ab = slot == 0 ? Hero.Vary(hero.Ability(0), variant) : hero.Ability(slot);
            if (swept && slot == 0 && ab.fx == Eff.Cone)
            {
                // the owner traces the blade and reports what it passes through (SwingHit); props still break by cone
                swings[p.pid] = new Swing { ab = ab, variant = variant, until = Time.time + 1.2f, from = pos };
                swings[p.pid].hit.Clear();
                var d0 = Hero.Flat(dir).normalized;
                BreakProps(Breakables.HitCone(new Vector3(pos.x, 0, pos.z), d0, ab.range, ab.radius), pos);
                return;
            }
            pos.y = 0; aim.y = 0;
            dir = Hero.Flat(dir); if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward; dir.Normalize();
            float aimDist = Mathf.Min(Hero.Flat(aim - pos).magnitude, Mathf.Max(ab.range, 1f));
            aim = pos + Hero.Flat(aim - pos).normalized * aimDist;
            float big = p.Has(R.BigBang) ? 1.3f : 1f;
            curSlot = slot;
            stunCombo = false;
            curFrom = pos;
            curKnock = ab.fx == Eff.Cone ? 0.6f : ab.fx == Eff.Dash ? 1.2f : 0f;
            if (slot == 0) curKnock = variant switch { 2 => 1.6f, 3 => 2.4f, 4 => 1.8f, _ => curKnock };
            try { Resolve(p, hero, ab, slot, pos, dir, aim, aimDist, big, target); } finally { curSlot = -1; curKnock = 0; }
        }

        class Swing { public AbilityDef ab; public int variant; public float until; public Vector3 from; public readonly HashSet<int> hit = new HashSet<int>(); }
        readonly Dictionary<int, Swing> swings = new Dictionary<int, Swing>();

        /// <summary>The hero's blade passed through this enemy during their current swing (reported by the owner).</summary>
        public void SwingHit(PlayerInfo p, int enemyId)
        {
            if (!swings.TryGetValue(p.pid, out var s) || Time.time > s.until || !p.hero) return;
            if (!g.enemies.TryGetValue((ushort)enemyId, out var e) || !e || !e.Alive) return;
            if (s.hit.Contains(enemyId)) return;
            // sanity: it has to be within reach of the hero
            if (Hero.Flat(e.transform.position - p.hero.Pos).magnitude > s.ab.range + e.def.radius + 1.8f) return;
            s.hit.Add(enemyId);
            curSlot = 0; curFrom = p.hero.Pos;
            curKnock = s.variant switch { 2 => 1.6f, 3 => 2.4f, 4 => 1.8f, _ => 0.6f };
            try { HitEnemy(e, s.ab.damage, p, false, 0); } finally { curSlot = -1; curKnock = 0; }
        }

        void Resolve(PlayerInfo p, Hero hero, AbilityDef ab, int slot, Vector3 pos, Vector3 dir, Vector3 aim, float aimDist, float big, int target)
        {
            switch (ab.fx)
            {
                case Eff.Cone:
                    {
                        float range = ab.range + (p.Has(R.WideArc) ? 0.6f : 0f), arc = ab.radius + (p.Has(R.WideArc) ? 40f : 0f);
                        foreach (var e in new List<Enemy>(g.enemies.Values))
                        {
                            if (!e || !e.Alive) continue;
                            var to = Hero.Flat(e.transform.position - pos);
                            if (to.magnitude > range + e.def.radius) continue;
                            if (to.magnitude > 0.6f && Vector3.Angle(dir, to) > arc * 0.5f) continue;
                            HitEnemy(e, ab.damage, p, false, 0);
                        }
                        BreakProps(Breakables.HitCone(pos, dir, range, arc), pos);
                        break;
                    }
                case Eff.Bolt:
                    foreach (var d in Spread(dir, p))
                        projs.Add(new HostProj { pos = pos + Vector3.up * 1.35f + d * 0.5f, dir = d, speed = 26, left = ab.range, radius = ab.radius, damage = ab.damage, owner = p, fire = ab.fire, slot = slot });
                    break;
                case Eff.Fireball:
                    foreach (var d in Spread(Hero.Flat(aim - pos).normalized, p))
                        projs.Add(new HostProj { pos = pos + Vector3.up * 1.35f + d * 0.5f, dir = d, speed = 20, left = Mathf.Max(1f, aimDist), radius = 0.6f, damage = ab.damage, blast = ab.radius * big, owner = p, fire = true, slot = slot });
                    break;
                case Eff.Dash:
                    {
                        var end = pos + dir * ab.range;
                        foreach (var e in new List<Enemy>(g.enemies.Values))
                            if (e && e.Alive && DistToSegment(e.transform.position, pos, end) < ab.radius + e.def.radius)
                                HitEnemy(e, ab.damage, p, false, ab.stun);
                        BreakProps(Breakables.HitSegment(pos, end, ab.radius), pos);
                        break;
                    }
                case Eff.Blink:
                    Blast(pos, ab.radius * big, ab.damage, p, true, 0);
                    break;
                case Eff.Slam:
                    Blast(pos, ab.radius * big, ab.damage, p, ab.fire, ab.stun);
                    break;
                case Eff.BurnZone:
                    After(aimDist / 18f, () => AddZone(ZoneKind.Burn, aim, ab.radius * big, ab.duration, p.pid));
                    break;
                case Eff.OilZone:
                    After(aimDist / 18f, () => AddZone(ZoneKind.Oil, aim, ab.radius * big, ab.duration, p.pid));
                    break;
                case Eff.Smoke:
                    After(aimDist / 18f, () => AddZone(ZoneKind.Smoke, aim, ab.radius * big, ab.duration, p.pid));
                    break;
                case Eff.Meteor:
                    After(1.0f, () =>
                    {
                        Blast(aim, ab.radius * big, ab.damage, p, true, 0.8f);
                        AddZone(ZoneKind.Burn, aim, ab.radius * 0.6f, ab.duration, p.pid);
                    });
                    break;
                case Eff.Spin:
                    {
                        int ticks = Mathf.RoundToInt(ab.duration / 0.25f);
                        for (int i = 0; i < ticks; i++)
                            After(i * 0.25f, () =>
                            {
                                if (!hero || hero.down) return;
                                foreach (var e in new List<Enemy>(g.enemies.Values))
                                    if (e && e.Alive && Hero.Flat(e.transform.position - hero.Pos).magnitude < ab.radius + e.def.radius) HitEnemy(e, ab.damage, p, false, 0);
                            });
                        break;
                    }
                case Eff.Heal:
                    foreach (var o in g.players)
                        if (o.hero && !o.hero.down && Hero.Flat(o.hero.Pos - pos).magnitude < ab.radius) HealPlayer(o, (int)ab.damage);
                    break;
                case Eff.Ward:
                    AddZone(ZoneKind.Ward, pos, ab.radius * big, ab.duration, p.pid);
                    break;
                case Eff.Sanctuary:
                    AddZone(ZoneKind.Sanctuary, pos, ab.radius * big, ab.duration, p.pid);
                    break;
                case Eff.Hook:
                    {
                        Enemy best = null;
                        if (target != 0xFFFF && g.enemies.TryGetValue((ushort)target, out var t) && t && t.Alive && Hero.Flat(t.transform.position - pos).magnitude < ab.range + 2) best = t;
                        if (!best)
                        {
                            float bd = float.MaxValue;
                            foreach (var e in g.enemies.Values)
                            {
                                if (!e || !e.Alive) continue;
                                var to = Hero.Flat(e.transform.position - pos);
                                float along = Vector3.Dot(to, dir);
                                if (along < 0 || along > ab.range) continue;
                                if ((to - dir * along).magnitude > ab.radius + e.def.radius + 0.6f) continue;
                                if (along < bd) { bd = along; best = e; }
                            }
                        }
                        if (best)
                        {
                            if (!best.def.boss)
                            {
                                var to = Hero.Flat(best.transform.position - pos).normalized;
                                var dest = pos + to * (1.2f + best.def.radius);
                                if (c.Walkable(dest)) { best.transform.position = dest; w.Reset(Msg.Pull).U16(best.id).V2(dest); g.Broadcast(w, true); }
                            }
                            if (best.burnT > 0)
                            {
                                Combo("Chain Fire", best.transform.position);
                                foreach (var o in new List<Enemy>(g.enemies.Values))
                                    if (o && o.Alive && o != best && Hero.Flat(o.transform.position - best.transform.position).magnitude < 4.5f) { o.burnT = 4f; o.burnDps = 8; }
                            }
                            HitEnemy(best, ab.damage, p, false, ab.stun);
                        }
                        break;
                    }
            }
        }

        IEnumerable<Vector3> Spread(Vector3 d, PlayerInfo p)
        {
            yield return d;
            if (!p.Has(R.SplitShot)) yield break;
            yield return Quaternion.Euler(0, 12, 0) * d;
            yield return Quaternion.Euler(0, -12, 0) * d;
        }

        bool AnyHas(R r) { foreach (var p in g.players) if (p.Has(r)) return true; return false; }

        void TreasureReward()
        {
            var b = (Blessing)Random.Range(0, 4);
            g.ApplyBlessing(b);
            w.Reset(Msg.Blessing).U8((byte)b);
            g.Broadcast(w, true);
            GrantRandomRelics();
            foreach (var op in g.players) OfferGear(op);
        }

        void Combo(string name, Vector3 at)
        {
            g.ShowCombo(name, at);
            w.Reset(Msg.Combo).Str(name).V2(at);
            g.Broadcast(w, true);
        }

        void FxLine(int kind, Vector3 a, Vector3 b)
        {
            Fx.Line(kind, a, b);
            w.Reset(Msg.FxLine).U8(kind).V3(a).V3(b);
            g.Broadcast(w, false);
        }

        int curSlot = -1;
        Vector3 curFrom; float curKnock;   // knockback for the hits being resolved
        bool stunCombo;

        static bool Stacks(R r) => r == R.IronHeart || r == R.Whetstone || r == R.ThornedMail || r == R.LuckyCoin;

        public void GrantRelic(PlayerInfo p, R r)
        {
            if (p.Has(r) && !Stacks(r)) return;
            p.relics.Add(r);
            g.OnRelic(p, r);
            w.Reset(Msg.Relic).U8(p.pid).U8((byte)r);
            g.Broadcast(w, true);
        }

        /// <summary>Put a random piece of this rarity straight on a player (the forge and supplies at run start).</summary>
        public void GiveGear(PlayerInfo p, int slot, Rarity rarity)
        {
            var gr = Gear.Random(slot == 0 ? GearSlot.Weapon : GearSlot.Armor, 0);
            gr.rarity = rarity;
            p.gear[slot] = gr;
            var gw = new Writer(); gw.Reset(Msg.GearSet).U8(p.pid); gr.Write(gw);
            g.Broadcast(gw, true);
            g.OnGear(p, slot);
        }

        /// <summary>Offer a random weapon or armour piece to a player (they take it with G).</summary>
        public void OfferGear(PlayerInfo p, GearSlot? slot = null, Rarity? rarity = null)
        {
            var sl = slot ?? (Random.value < 0.5f ? GearSlot.Weapon : GearSlot.Armor);
            var gr = Gear.Random(sl, g.floor);
            if (rarity.HasValue) gr.rarity = rarity.Value;
            p.offer[(int)sl] = gr;
            w.Reset(Msg.GearOffer); gr.Write(w);
            g.SendTo(p, w, true);
        }

        public void GrantRandomRelics()
        {
            foreach (var p in g.players)
            {
                var pool = new List<R>();
                for (int i = 0; i < (int)R.Count; i++)
                {
                    var r = (R)i;
                    if ((!p.Has(r) || Stacks(r)) && Feats.RelicOpen(r)) pool.Add(r);
                }
                if (p.cls != HeroClass.Pyromancer) pool.Remove(R.SplitShot);
                if (pool.Count > 0) GrantRelic(p, pool[Random.Range(0, pool.Count)]);
            }
        }

        void Blast(Vector3 center, float radius, float damage, PlayerInfo owner, bool fire, float stun)
        {
            var pf = curFrom; var pk = curKnock;
            curFrom = center; curKnock = stun > 0 ? 2.4f : 1.4f;
            try { BlastHits(center, radius, damage, owner, fire, stun); } finally { curFrom = pf; curKnock = pk; }
        }

        void BlastHits(Vector3 center, float radius, float damage, PlayerInfo owner, bool fire, float stun)
        {
            foreach (var e in new List<Enemy>(g.enemies.Values))
                if (e && e.Alive && Hero.Flat(e.transform.position - center).magnitude < radius + e.def.radius) HitEnemy(e, damage, owner, fire, stun);
            if (fire) IgniteOil(center, radius);
            if (owner != null)
            {
                BreakProps(Breakables.HitCircle(center, radius), center);
                BreakProps(Breakables.ChandeliersOver(center, radius * 0.8f), center);
            }
        }

        /// <summary>A hero parried or perfectly dodged this enemy: it reels.</summary>
        public void Parried(Enemy e, bool parry)
        {
            if (!e || !e.Alive || e.def.boss && !parry) return;
            e.stunT = Mathf.Max(e.stunT, e.def.boss ? 0.8f : 1.3f);
            e.state = 4;
            e.pendingClear();
            e.hp -= 1;
            e.ShowDamage(1, 0, e.transform.position + e.transform.forward);
            w.Reset(Msg.Damage).U16(e.id).U16(1).U8(0).V2(e.transform.position + e.transform.forward);
            g.Broadcast(w, true);
            if (e.hp <= 0) Kill(e, null);
        }

        /// <summary>Shatter the props an attack broke, here and on every client.</summary>
        void BreakProps(List<int> idx, Vector3 from)
        {
            if (idx.Count == 0) return;
            foreach (int i in idx.ToArray())
            {
                Breakables.Break(i, from);
                w.Reset(Msg.Break).U16(i).V2(from);
                g.Broadcast(w, true);
                var at = Breakables.PosOf(i); at.y = 0;
                switch (Breakables.KindOf(i))
                {
                    case Breakables.Kind.Keg: After(Breakables.FuseTime, () => KegBlast(at)); break;
                    case Breakables.Kind.Chandelier: After(Breakables.DropTime, () => Crush(at)); break;
                }
            }
        }

        /// <summary>Autotest: break one prop as if struck.</summary>
        public void DebugBreak(int i, Vector3 from) => BreakProps(new List<int> { i }, from);

        /// <summary>A powder keg goes up: hurts everything close (heroes less), sets off nearby kegs and brings chandeliers down.</summary>
        void KegBlast(Vector3 at)
        {
            if (g.state != GameState.Play) return;
            float dmg = 70f * (1f + 0.15f * g.floor);
            foreach (var e in new List<Enemy>(g.enemies.Values))
                if (e && e.Alive && Hero.Flat(e.transform.position - at).magnitude < 3.4f + e.def.radius)
                {
                    var pf = curFrom; var pk = curKnock; curFrom = at; curKnock = 2.2f;
                    HitEnemy(e, e.def.boss ? dmg * 0.5f : dmg, null, true, 0.6f, false);
                    curFrom = pf; curKnock = pk;
                }
            HeroesInCircle(at, 2.6f, Mathf.RoundToInt(16 * DmgScale), at, null, HitFx.Burn);
            IgniteOil(at, 3.4f);
            BreakProps(Breakables.HitCircle(at, 3.4f), at);
            BreakProps(Breakables.ChandeliersOver(at, 4f), at);
        }

        /// <summary>A chandelier lands: heavy damage underneath.</summary>
        void Crush(Vector3 at)
        {
            if (g.state != GameState.Play) return;
            float dmg = 90f * (1f + 0.15f * g.floor);
            foreach (var e in new List<Enemy>(g.enemies.Values))
                if (e && e.Alive && Hero.Flat(e.transform.position - at).magnitude < 2.3f + e.def.radius)
                {
                    HitEnemy(e, e.def.boss ? dmg * 0.4f : dmg, null, false, 1.2f, false);
                    if (e.Alive) Combo("Crushed", e.transform.position);
                }
            HeroesInCircle(at, 1.8f, Mathf.RoundToInt(20 * DmgScale), at, null);
        }

        public static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0;
            var ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
            return (a + ab * t - p).magnitude;
        }

        public void HitEnemy(Enemy e, float dmg, PlayerInfo src, bool fire, float stun, bool scale = true)
        {
            if (!e || !e.Alive || e.state == 0) return;
            float d = dmg;
            bool crit = false;
            string combo = null;
            if (scale)
            {
                d *= g.dmgMul;
                if (src != null)
                {
                    d *= Omens.HeroDmg;
                    d *= 1f + 0.06f * Shop.Power(Up.Might, src.Lv(Up.Might));
                    d *= 1f + Skills.Sum(src, n => n.dmg);
                    d *= 1f + src.GearDamage;
                    if (src.Has(R.GlassCrown)) d *= 1.35f;
                    if (curSlot == 0) d *= 1f + 0.25f * src.Count(R.Whetstone);
                    if (fire && src.Has(R.Kindling)) d *= 1.3f;
                    if (src.Has(R.Executioner) && e.hp < e.maxHp * 0.3f) d *= 1.5f;
                    // striking out of your own smoke: double
                    if (src.hero && OwnSmoke(src)) { d *= 2f; if (Random.value < 0.25f) Combo("From the smoke", e.transform.position); }
                    foreach (var o in g.players)
                        if (o != src && o.Has(R.WarBanner) && o.hero && src.hero && !o.hero.down && Hero.Flat(o.hero.Pos - src.hero.Pos).magnitude < 8f) d *= 1.12f;
                    if (src.hero && src.hero.Vanished)
                    {
                        var tgt = e.targetPid >= 0 ? g.Player(e.targetPid) : null;
                        if (tgt != null && tgt != src && tgt.hero && tgt.hero.Taunting) { d *= 2.5f; combo = "Backstab"; }
                        else d *= 2f;
                    }
                }
                if (e.stunT > 0)
                {
                    if (AnyHas(R.Conductor)) d *= 1.3f;
                    if (fire) { d *= 1.5f; combo ??= "Melt"; }
                }
                float critChance = 0.1f + (src != null ? 0.15f * src.Count(R.LuckyCoin) : 0f);
                if (src != null && src.gear[0].valid && src.gear[0].W == WMod.Ashen) critChance += 0.06f * src.gear[0].Power;
                if (src != null && src.gear[0].valid && src.gear[0].W == WMod.Venom && (e.burnT > 0 || e.slowT > 0 || e.stunT > 0)) d *= 1f + 0.2f * src.gear[0].Power;
                crit = Random.value < critChance;
                if (crit) d *= 1.5f;
            }
            // damage type against what it's made of
            float typeMul = 1f;
            if (src != null && src.hero) typeMul = DamageTypes.Factor(DamageTypes.Of(src.hero.def.id, fire), DamageTypes.Of(e.def.id));
            else if (fire) typeMul = DamageTypes.Factor(DmgType.Fire, DamageTypes.Of(e.def.id));
            d *= typeMul * e.TakenMul;
            // where the blow came from (flinch direction, shield blocks, ragdoll push)
            var from = curFrom != Vector3.zero ? curFrom : src?.hero ? src.hero.Pos : e.transform.position - e.transform.forward;
            // shield bearers turn some frontal blows aside
            bool blocked = false;
            if (scale && src != null && !fire && !e.def.boss && e.def.weaponL == "kite_shield" && e.state != 4 && e.stunT <= 0)
            {
                var toFrom = Hero.Flat(from - e.transform.position).normalized;
                if (Vector3.Dot(e.transform.forward, toFrom) > 0.35f && Random.value < 0.28f) { blocked = true; d *= 0.25f; crit = false; }
            }
            int amount = Mathf.Max(1, Mathf.RoundToInt(d));
            e.hp -= amount;
            // big blows (and slams) knock ordinary, man-sized enemies off their feet
            bool knock = !blocked && !e.def.boss && e.def.scale < 1.4f && e.hp > 0 && (amount >= Mathf.Max(45f, e.maxHp * 0.55f) || (curKnock >= 2f && amount >= 12));
            int flags = (crit ? 1 : 0) | (fire ? 2 : 0) | (blocked ? 4 : 0) | (knock ? 8 : 0) | (typeMul >= 1.15f ? 16 : 0) | (typeMul <= 0.8f ? 32 : 0);
            e.ShowDamage(amount, flags, from);
            w.Reset(Msg.Damage).U16(e.id).U16(amount).U8(flags).V2(from);
            g.Broadcast(w, true);
            if (blocked) { if (e.hp <= 0) Kill(e, src); return; }
            // heavy blows stagger ordinary enemies
            if (knock) { e.stunT = Mathf.Max(e.stunT, 2.2f); e.state = 4; }   // down and back up (CharacterRig.Knockdown)
            else if (!e.def.boss && amount >= Mathf.Max(30f, e.maxHp * 0.3f) && e.Alive) { e.stunT = Mathf.Max(e.stunT, 0.45f); e.state = 4; }
            if (combo != null) Combo(combo, e.transform.position);
            if (fire && !e.def.boss) { e.burnT = Mathf.Max(e.burnT, 2f); e.burnDps = Mathf.Max(e.burnDps, 4); }

            if (src != null && scale)
            {
                if (curSlot == 0 && src.Has(R.VampireFang)) HealPlayer(src, 2 * src.Count(R.VampireFang));
                var wpn = src.gear[0];
                if (wpn.valid && curSlot >= 0)
                {
                    switch (wpn.W)
                    {
                        case WMod.Flame: if (!e.def.boss) { e.burnT = Mathf.Max(e.burnT, 2.5f); e.burnDps = Mathf.Max(e.burnDps, 3f * wpn.Power); } break;
                        case WMod.Frost: e.slowT = Mathf.Max(e.slowT, 1.5f); break;
                        case WMod.Storm: if (Random.value < 0.12f * wpn.Power) Thunder(e, src); break;
                        case WMod.Blood: if (curSlot == 0) HealPlayer(src, Mathf.RoundToInt(1 + wpn.Power)); break;
                    }
                }
                if (curSlot == 0 && src.Has(R.EmberCore) && !e.def.boss) { e.burnT = Mathf.Max(e.burnT, 3f); e.burnDps = Mathf.Max(e.burnDps, 6); }
                if (src.Has(R.FrostSigil)) e.slowT = 2f;
                if (src.Has(R.HeavyHand)) stun *= 1.5f;
                if (stun > 0 && src.Has(R.TinderBox) && !e.def.boss) { e.burnT = Mathf.Max(e.burnT, 3f); e.burnDps = Mathf.Max(e.burnDps, 8); }
                if (curSlot >= 0 && src.Has(R.OilPouch) && Random.value < 0.12f && !OilNear(e.transform.position))
                    AddZone(ZoneKind.Oil, e.transform.position, 2.2f, 6f, src.pid);
                if (curSlot == 0 && src.Has(R.ThunderRing) && ++src.thunderCount % 5 == 0) Thunder(e, src);
                // Ember Burst: stunning blows on enemies standing in fire
                if (stun > 0 && !stunCombo && InZone(e.transform.position, ZoneKind.Burn))
                {
                    stunCombo = true;
                    Combo("Ember Burst", e.transform.position);
                    var at = e.transform.position;
                    foreach (var o in new List<Enemy>(g.enemies.Values))
                        if (o && o.Alive && Hero.Flat(o.transform.position - at).magnitude < 3f + o.def.radius) HitEnemy(o, 40, src, true, 0, false);
                }
            }

            if (curKnock > 0 && e.hp > 0)
            {
                var away = Hero.Flat(e.transform.position - curFrom);
                if (away.sqrMagnitude < 0.01f) away = Hero.Flat(Random.insideUnitSphere);
                float resist = e.def.boss ? 0.12f : e.def.id == EnemyType.Brute ? 0.4f : 1f;
                e.knockVel = away.normalized * curKnock * resist * 7f;
            }
            if (stun > 0 && e.hp > 0)
            {
                if (e.def.boss) { if (e.state != 2 && e.state != 7) e.stunT = Mathf.Max(e.stunT, stun * 0.3f); }
                else { e.stunT = Mathf.Max(e.stunT, stun); e.state = 4; }
            }
            if (e.hp <= 0) Kill(e, src);
        }

        bool OwnSmoke(PlayerInfo p)
        {
            foreach (var z in g.zones.Values)
                if (z.kind == ZoneKind.Smoke && z.owner == p.pid && Hero.Flat(z.pos - p.hero.Pos).magnitude < z.radius) return true;
            return false;
        }

        public bool InZone(Vector3 p, ZoneKind k)
        {
            foreach (var z in g.zones.Values) if (z.kind == k && Hero.Flat(z.pos - p).magnitude < z.radius) return true;
            return false;
        }

        bool OilNear(Vector3 p)
        {
            foreach (var z in g.zones.Values) if (z.kind == ZoneKind.Oil && Hero.Flat(z.pos - p).magnitude < z.radius + 1.5f) return true;
            return false;
        }

        void Thunder(Enemy from, PlayerInfo src)
        {
            var hit = new List<Enemy>();
            var cur = from;
            for (int k = 0; k < 3; k++)
            {
                Enemy best = null; float bd = 8f;
                foreach (var o in g.enemies.Values)
                {
                    if (!o || !o.Alive || o == from || hit.Contains(o)) continue;
                    float dd = Hero.Flat(o.transform.position - cur.transform.position).magnitude;
                    if (dd < bd) { bd = dd; best = o; }
                }
                if (!best) break;
                FxLine(0, cur.transform.position + Vector3.up * 1.2f, best.transform.position + Vector3.up * 1.2f);
                hit.Add(best);
                cur = best;
            }
            foreach (var o in hit) HitEnemy(o, 20, src, false, 0, false);
        }

        void Kill(Enemy e, PlayerInfo src = null)
        {
            if (src != null && src.Has(R.Bloodlust)) HealPlayer(src, 6);
            if (src != null && src.gear[1].valid && src.gear[1].A == AMod.Bone) HealPlayer(src, 4);
            if (src != null && src.gear[0].valid && src.gear[0].W == WMod.Radiant && src.hero)
            {
                int heal = Mathf.RoundToInt(3 + 2 * src.gear[0].Power);
                foreach (var o in g.players)
                    if (o.hero && !o.hero.down && Hero.Flat(o.hero.Pos - src.hero.Pos).magnitude < 7f) HealPlayer(o, heal);
                Vfx.Pillar(e.transform.position, new Color(1f, 0.92f, 0.6f), 0.6f, 0.8f);
            }
            if (g.me != null) Camp.Gain(Camp.KillSouls(e.def.id), g.me);
            e.Die();
            g.enemies.Remove(e.id);
            w.Reset(Msg.EnemyDie).U16(e.id);
            g.Broadcast(w, true);
            if (e.elite)
            {
                g.HostNotice("The champion has fallen! Its treasure is yours.");
                GrantRandomRelics();
                foreach (var p in g.players) OfferGear(p);
            }
            if (e.def.id == EnemyType.Mimic) TreasureReward();
            if (e.def.id == EnemyType.Thief) foreach (var p in g.players) OfferGear(p);
            if (e.def.boss)
            {
                foreach (var o in new List<Enemy>(g.enemies.Values)) if (o && o.Alive) Kill(o);
                g.HostNotice(e.def.name + " has fallen!");
                if (c.KingFloor) g.HostCrownBroken();
                if (Omens.On)
                {
                    // the Torment prize: a legendary piece for every hero
                    foreach (var p in g.players) OfferGear(p, null, Rarity.Legendary);
                    g.HostNotice("Torment's prize: a legendary for everyone");
                }
                if (c.FinalFloor) endT = now + 4f;
            }
        }

        // ------------------------------------------------------------ interactables

        public void Interact(PlayerInfo p, int room, int opt)
        {
            if (room < 0 || room >= c.rooms.Count || !p.hero || p.hero.down) return;
            var r = c.rooms[room];
            if (g.roomState[room] == 3) return;
            byte st = g.roomState[room];
            switch (r.type)
            {
                case RoomType.Boss:
                    {
                        if (st != 2 || opt < 0 || opt >= g.nextAreas.Length) return;
                        bool all = true;
                        foreach (var o in g.players)
                            if (o.hero && !o.hero.down && Hero.Flat(o.hero.Pos - r.Center).magnitude > r.rect.width * 0.75f) all = false;
                        if (!all) { g.HostNotice("Gather everyone at the portal"); return; }
                        g.HostRoom(room, 3);
                        g.HostNextFloor(g.nextAreas[opt]);
                        return;
                    }
                case RoomType.Smithy:
                    Smith(p, opt);   // paid by the buyer
                    return;
                case RoomType.Merchant:
                    // the buyer already paid with their own souls
                    if (opt == 0) HealPlayer(p, 9999);
                    else if (opt == 1)
                    {
                        var pool = new List<R>();
                        for (int i = 0; i < (int)R.Count; i++) { var rr = (R)i; if ((!p.Has(rr) || Stacks(rr)) && Feats.RelicOpen(rr)) pool.Add(rr); }
                        if (p.cls != HeroClass.Pyromancer) pool.Remove(R.SplitShot);
                        if (pool.Count > 0) GrantRelic(p, pool[Random.Range(0, pool.Count)]);
                    }
                    else OfferGear(p);
                    g.HostNotice(p.name + " traded with the merchant");
                    return;
                case RoomType.Altar:
                    cursed = true;
                    GrantRandomRelics(); GrantRandomRelics();
                    g.HostRoom(room, 3);
                    g.HostNotice(p.name + " took the altar's bargain: two relics each, but enemies hit harder on this floor");
                    return;
                case RoomType.Secret:
                    if (st == 0)
                    {
                        g.HostRoom(room, 2);   // the cracked wall breaks
                        g.HostNotice(p.name + " found a hidden passage!");
                        return;
                    }
                    {
                        var b = (Blessing)Random.Range(0, 4);
                        g.ApplyBlessing(b);
                        w.Reset(Msg.Blessing).U8((byte)b);
                        g.Broadcast(w, true);
                        g.HostRoom(room, 3);
                        GrantRandomRelics();
                        foreach (var op in g.players) OfferGear(op, GearSlot.Weapon);
                        return;
                    }
                case RoomType.Shrine:
                    foreach (var o in g.players) if (o.hero && !o.hero.down) HealPlayer(o, 999);
                    g.HostRoom(room, 3);
                    g.HostNotice(p.name + " prayed at the shrine: everyone is healed");
                    break;
                case RoomType.Treasure:
                    {
                        g.HostRoom(room, 3);
                        if (Random.value < mimicChance)
                        {
                            // the chest bites back
                            var at = r.Center + new Vector3(0, 0, 0.5f);
                            var m = SpawnEnemy(EnemyType.Mimic, at, -1);
                            m.stateT = 0.6f; m.engage = true;
                            g.HostNotice("The chest was a mimic!");
                            break;
                        }
                        TreasureReward();
                        break;
                    }

            }
        }
    }
}
