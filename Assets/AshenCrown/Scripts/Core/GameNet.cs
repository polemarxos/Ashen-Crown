using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    public partial class Game
    {
        public static readonly int[] msgCount = new int[64];   // per message type, for tests

        // ------------------------------------------------------------ sending

        /// <summary>Client -> host (or straight into the host's handler when we are the host).</summary>
        public void Send(Writer msg, bool reliable)
        {
            if (IsHost) { if (me != null) OnHostMessage(me, new Reader(msg.ToArray(), msg.len)); return; }
            net?.Send(0, msg.buf, msg.len, reliable);
        }

        void BroadcastW(bool reliable, int exceptPid = -1)
        {
            if (net == null || !IsHost) return;
            foreach (var p in players)
                if (!p.local && p.pid != exceptPid) net.Send(p.conn, w.buf, w.len, reliable);
        }

        public void Broadcast(Writer msg, bool reliable, int exceptPid = -1)
        {
            if (net == null || !IsHost) return;
            foreach (var p in players)
                if (!p.local && p.pid != exceptPid) net.Send(p.conn, msg.buf, msg.len, reliable);
        }

        public void SendTo(PlayerInfo p, Writer msg, bool reliable)
        {
            if (p.local) { OnClientMessage(new Reader(msg.ToArray(), msg.len)); return; }
            net?.Send(p.conn, msg.buf, msg.len, reliable);
        }

        // ------------------------------------------------------------ receiving

        void Poll()
        {
            if (net == null) return;
            events.Clear();
            net.Poll(events);
            foreach (var e in events)
            {
                switch (e.type)
                {
                    case NetEv.Connected:
                        if (!IsHost) { w.Reset(Msg.Hello).Str(Settings.PlayerName).U8((byte)Settings.cls).U16(Proto.Version); WriteUps(w); Custom.Load(Settings.cls).Write(w); Send(w, true); }
                        break;
                    case NetEv.Disconnected:
                        if (IsHost)
                        {
                            var p = players.Find(x => x.conn == e.conn && !x.local);
                            if (p != null) Drop(p);
                        }
                        else
                        {
                            net?.Close(); net = null;
                            Leave(true);
                            Notice("Lost connection to the host", 5);
                        }
                        break;
                    case NetEv.Data:
                        if (e.len < 1) break;
                        if (IsHost)
                        {
                            var p = players.Find(x => x.conn == e.conn && !x.local);
                            var r = new Reader(e.data, e.len);
                            if (p == null) HostHello(e.conn, r);
                            else OnHostMessage(p, r);
                        }
                        else OnClientMessage(new Reader(e.data, e.len));
                        break;
                }
                if (net == null) break;
            }
        }

        void Drop(PlayerInfo p)
        {
            players.Remove(p);
            if (p.hero) Destroy(p.hero.gameObject);
            Notice(p.name + " left");
            BroadcastLobby();
        }

        void HostHello(int conn, Reader r)
        {
            var m = (Msg)r.U8();
            if (m != Msg.Hello) return;
            string name = r.Str();
            var cls = (HeroClass)Mathf.Clamp(r.U8(), 0, 3);
            int ver = r.U16();
            if (ver != Proto.Version) { w.Reset(Msg.Reject).Str("Different game version"); net.Send(conn, w.buf, w.len, true); return; }
            if (state != GameState.Lobby) { w.Reset(Msg.Reject).Str("The run already started"); net.Send(conn, w.buf, w.len, true); return; }
            if (players.Count >= 4) { w.Reset(Msg.Reject).Str("The party is full"); net.Send(conn, w.buf, w.len, true); return; }
            var p = new PlayerInfo { pid = nextPid++, conn = conn, name = string.IsNullOrWhiteSpace(name) ? "Player" : name, cls = cls };
            ReadUps(r, p);
            p.look = Custom.Read(r);
            players.Add(p);
            w.Reset(Msg.Welcome).U8(p.pid);
            net.Send(conn, w.buf, w.len, true);
            BroadcastLobby();
            Notice(p.name + " joined");
            Sfx.Ui("chime");
        }

        /// <summary>Host side: a message from a player (including our own player).</summary>
        void OnHostMessage(PlayerInfo p, Reader r)
        {
            var m = (Msg)r.U8();
            msgCount[(int)m & 63]++;
            switch (m)
            {
                case Msg.SetClass:
                    if (state == GameState.Lobby) { p.cls = (HeroClass)Mathf.Clamp(r.U8(), 0, 3); p.look = Custom.Read(r); BroadcastLobby(); }
                    break;
                case Msg.PState:
                    if (p.hero && !p.local) p.hero.ReadState(r, Time.time);
                    break;
                case Msg.Cast:
                    {
                        int slot = r.U8(); var pos = r.V3(); var dir = r.V2(); var aim = r.V3(); int target = r.U16();
                        if ((state == GameState.Play || InCamp) && p.hero) sim?.ResolveCast(p, slot, pos, dir, aim, target);
                        // others draw it
                        if (!p.local || net != null)
                        {
                            var cw = new Writer();
                            cw.Reset(Msg.CastFx).U8(p.pid).U8(slot).V3(pos).V2(dir).V3(aim).U16(target);
                            Broadcast(cw, true, p.pid);
                        }
                        if (!p.local && p.hero) p.hero.CastVisual(slot, pos, dir, aim, target);
                        break;
                    }
                case Msg.SwingHit:
                    {
                        int eid = r.U16();
                        if ((state == GameState.Play || InCamp) && p.hero) sim?.SwingHit(p, eid);
                        break;
                    }
                case Msg.Parry:
                    {
                        int eid = r.U16(); bool par = r.Bool();
                        if (state == GameState.Play && enemies.TryGetValue((ushort)eid, out var pe)) sim?.Parried(pe, par);
                        break;
                    }
                case Msg.Interact:
                    if (state == GameState.Play) { int ri = r.U8(); int opt = r.U8(); sim?.Interact(p, ri, opt); }
                    break;
                case Msg.Loadout:
                    ReadUps(r, p);
                    break;
                case Msg.Equip:
                    {
                        int slot = r.U8() & 1;
                        if (!p.offer[slot].valid) break;
                        p.gear[slot] = p.offer[slot];
                        p.offer[slot] = default;
                        var gw = new Writer(); gw.Reset(Msg.GearSet).U8(p.pid); p.gear[slot].Write(gw);
                        Broadcast(gw, true);
                        OnGear(p, slot);
                        break;
                    }
                case Msg.EquipGear:
                    {
                        // a piece from the player's own bag (the bag lives on the owner's PC)
                        var gr = Gear.Read(r);
                        int slot = (int)gr.slot & 1;
                        p.gear[slot] = gr;
                        var gw = new Writer(); gw.Reset(Msg.GearSet).U8(p.pid); p.gear[slot].Write(gw);
                        Broadcast(gw, true);
                        OnGear(p, slot);
                        break;
                    }
                case Msg.Leave:
                    if (!p.local) Drop(p);
                    break;
            }
        }

        /// <summary>Client side (and host for messages addressed to its own player).</summary>
        void OnClientMessage(Reader r)
        {
            var m = (Msg)r.U8();
            msgCount[(int)m & 63]++;
            switch (m)
            {
                case Msg.Welcome:
                    me = new PlayerInfo { pid = r.U8(), name = Settings.PlayerName, cls = Settings.cls, local = true, look = Custom.Load(Settings.cls) };
                    SyncSkills(me);
                    break;
                case Msg.Reject:
                    Notice("Host refused: " + r.Str(), 6);
                    Leave(true);
                    break;
                case Msg.Lobby:
                    {
                        int n = r.U8();
                        var list = new List<PlayerInfo>();
                        for (int i = 0; i < n; i++)
                        {
                            int pid = r.U8(); string name = r.Str(); var cls = (HeroClass)r.U8();
                            var p = players.Find(x => x.pid == pid) ?? new PlayerInfo { pid = pid };
                            p.name = name; p.cls = cls;
                            for (int k = 0; k < Skills.Nodes; k++) p.skills[(int)cls][k] = (byte)r.U8();
                            p.look = Custom.Read(r);
                            p.local = me != null && pid == me.pid;
                            if (p.local) SyncSkills(p);
                            if (p.local) me = p;
                            list.Add(p);
                        }
                        foreach (var old in players) if (!list.Contains(old) && old.hero) Destroy(old.hero.gameObject);
                        players.Clear(); players.AddRange(list);
                        Difficulty.level = (Diff)Mathf.Clamp(r.U8(), 0, 2); Difficulty.SetTormentByte(r.U8());
                        if (state == GameState.Play || state == GameState.End || (state == GameState.Lobby && camp == null)) { state = GameState.Lobby; EnterCamp(); }
                        else SyncCampHeroes();
                        break;
                    }
                case Msg.StartFloor:
                    {
                        int s = r.I32(); int f = r.U8(); var ar = (Area)r.U8();
                        int no = r.U8(); var opts = new Area[no];
                        for (int k = 0; k < no; k++) opts[k] = (Area)r.U8();
                        int n = r.U8();
                        var list = new List<PlayerInfo>();
                        for (int i = 0; i < n; i++)
                        {
                            int pid = r.U8(); string name = r.Str(); var cls = (HeroClass)r.U8();
                            var p = players.Find(x => x.pid == pid) ?? new PlayerInfo { pid = pid };
                            p.name = name; p.cls = cls; p.local = me != null && pid == me.pid;
                            p.look = Custom.Read(r);
                            if (p.local) me = p;
                            list.Add(p);
                        }
                        players.Clear(); players.AddRange(list);
                        Difficulty.level = (Diff)Mathf.Clamp(r.U8(), 0, 2); Difficulty.SetTormentByte(r.U8());
                        if (f == 0) { dmgMul = 1; cdMul = 1; hpBonus = 0; staminaBonus = 0; }
                        LoadFloor(s, f, ar, opts);
                        break;
                    }
                case Msg.PStates:
                    {
                        int n = r.U8();
                        for (int i = 0; i < n; i++)
                        {
                            int pid = r.U8();
                            var p = Player(pid);
                            if (p != null && p.hero && !p.local) p.hero.ReadState(r, Time.time);
                            else Hero.SkipState(r);
                        }
                        break;
                    }
                case Msg.EStates:
                    {
                        int n = r.U16();
                        for (int i = 0; i < n; i++)
                        {
                            ushort id = (ushort)r.U16(); var pos = r.V2(); float yaw = r.Yaw(); int st = r.U8(); int hpPct = r.U8();
                            if (enemies.TryGetValue(id, out var e) && e) e.Snapshot(pos, yaw, (byte)st, hpPct / 255f);
                        }
                        break;
                    }
                case Msg.CastFx:
                    {
                        int pid = r.U8(); int slot = r.U8(); var pos = r.V3(); var dir = r.V2(); var aim = r.V3(); int target = r.U16();
                        var p = Player(pid);
                        if (p?.hero && !p.local) p.hero.CastVisual(slot, pos, dir, aim, target);
                        break;
                    }
                case Msg.Escape:
                    {
                        ushort id = (ushort)r.U16();
                        if (enemies.TryGetValue(id, out var e) && e) { enemies.Remove(id); e.Escape(); }
                        break;
                    }
                case Msg.EnemySpawn:
                    {
                        ushort id = (ushort)r.U16(); var type = (EnemyType)r.U8(); var pos = r.V2(); float yaw = r.Yaw(); float hp = r.F(); int room = r.U8(); int flags = r.U8(); bool elite = (flags & 1) != 0; var affix = (Affix)(flags >> 1);
                        if (!enemies.ContainsKey(id)) enemies[id] = Enemy.Spawn(id, type, pos, yaw, hp, room, elite, affix);
                        break;
                    }
                case Msg.EnemyAttack:
                    {
                        ushort id = (ushort)r.U16(); int kind = r.U8(); var pos = r.V2(); var dir = r.V2(); var aim = r.V3(); float windup = r.F(); float radius = r.F();
                        if (enemies.TryGetValue(id, out var e) && e) e.AttackVisual(kind, pos, dir, aim, windup, radius);
                        break;
                    }
                case Msg.EnemyDie:
                    {
                        ushort id = (ushort)r.U16();
                        if (enemies.TryGetValue(id, out var e) && e) { Camp.Gain(Camp.KillSouls(e.def.id), me); e.Die(); }
                        enemies.Remove(id);
                        break;
                    }
                case Msg.Damage:
                    {
                        ushort id = (ushort)r.U16(); int amount = r.U16(); int flags = r.U8(); var from = r.V2();
                        if (enemies.TryGetValue(id, out var e) && e) e.ShowDamage(amount, flags, from);
                        break;
                    }
                case Msg.HitPlayer:
                    {
                        int pid = r.U8(); int amount = r.U16(); var from = r.V2(); var fx = (HitFx)r.U8();
                        if (me != null && pid == me.pid && me.hero) me.hero.TakeHit(amount, from, fx);
                        break;
                    }
                case Msg.HealPlayer:
                    {
                        int pid = r.U8(); int amount = r.U16();
                        if (me != null && pid == me.pid && me.hero) me.hero.Heal(amount);
                        break;
                    }
                case Msg.Room:
                    {
                        int idx = r.U8(); int st = r.U8();
                        ApplyRoom(idx, (byte)st);
                        break;
                    }
                case Msg.Respawn:
                    {
                        int n = r.U8();
                        for (int i = 0; i < n; i++)
                        {
                            int pid = r.U8();
                            if (me != null && pid == me.pid && me.hero) me.hero.Respawn();
                        }
                        break;
                    }
                case Msg.Break:
                    {
                        int bi = r.U16(); var bf = r.V2();
                        Breakables.Break(bi, bf);
                        break;
                    }
                case Msg.Hazard:
                    {
                        var hk = (HazardKind)r.U8(); var hp = r.V2();
                        Hazards.Show(hk, hp);
                        break;
                    }
                case Msg.Zone:
                    {
                        ushort id = (ushort)r.U16(); var kind = (ZoneKind)r.U8(); var pos = r.V2(); float rad = r.F(); float life = r.F(); int owner = r.U8();
                        if (!zones.ContainsKey(id)) zones[id] = new Zone(id, kind, pos, rad, life, owner);
                        break;
                    }
                case Msg.ZoneEnd:
                    {
                        ushort id = (ushort)r.U16(); bool boom = r.Bool();
                        if (zones.TryGetValue(id, out var z)) { if (boom) z.ExplodeVisual(); z.Destroy(); zones.Remove(id); }
                        break;
                    }
                case Msg.Blessing:
                    ApplyBlessing((Blessing)r.U8());
                    break;
                case Msg.Notice:
                    Notice(r.Str(), 4);
                    break;
                case Msg.GameEnd:
                    won = r.Bool(); act2Done = r.Bool();
                    state = GameState.End;
                    RecordRun();
                    if (won) Celebrate();
                    Sfx.Ui(won ? "chime" : "death");
                    break;
                case Msg.GearOffer:
                    {
                        var gr = Gear.Read(r);
                        if (me != null) { me.offer[(int)gr.slot] = gr; offerSlot = (int)gr.slot; offerT = 15f; Sfx.Ui("chime"); }
                        break;
                    }
                case Msg.GearSet:
                    {
                        var p = Player(r.U8()); var gr = Gear.Read(r);
                        if (p != null) { p.gear[(int)gr.slot] = gr; p.offer[(int)gr.slot] = default; OnGear(p, (int)gr.slot); }
                        break;
                    }
                case Msg.Relic:
                    {
                        var p = Player(r.U8()); var rel = (R)r.U8();
                        if (p != null) { p.relics.Add(rel); OnRelic(p, rel); }
                        break;
                    }
                case Msg.Combo:
                    {
                        string name = r.Str(); var at = r.V2();
                        ShowCombo(name, at);
                        break;
                    }
                case Msg.FxLine:
                    {
                        int kind = r.U8(); var a = r.V3(); var b = r.V3();
                        Fx.Line(kind, a, b);
                        break;
                    }
                case Msg.Pull:
                    {
                        ushort id = (ushort)r.U16(); var pos = r.V2();
                        if (enemies.TryGetValue(id, out var e) && e) e.Teleport(pos);
                        break;
                    }
            }
        }

        // ------------------------------------------------------------ shared effects

        public void ApplyRoom(int idx, byte st)
        {
            if (idx < 0 || idx >= roomState.Length) return;
            // Untouchable: a fight you were in, cleared without taking a hit
            var rm = castle.rooms[idx];
            bool fightRoom = rm.type == RoomType.Combat || rm.type == RoomType.Elite || rm.type == RoomType.Ambush || rm.type == RoomType.Arena || rm.type == RoomType.Boss;
            if (fightRoom && st == 1) RunStats.hurtThisRoom = false;
            if (fightRoom && st == 2 && roomState[idx] == 1 && me?.hero && !me.hero.down && rm.Contains(me.hero.Pos, 1f) && !RunStats.hurtThisRoom && !godMode)
            { RunStats.roomsUntouched++; Feats.Award(Feat.Untouchable); }
            roomState[idx] = st;
            if (st == 1)
            {
                view?.SetRoomGates(idx, true);
                // pull stragglers into the fight
                if (me?.hero && !me.hero.down)
                {
                    var room = castle.rooms[idx];
                    if (!room.Contains(me.hero.transform.position, 0.6f))
                    {
                        Door best = null; float bd = float.MaxValue;
                        foreach (var d in room.doors) { float dd = (d.pos - me.hero.transform.position).sqrMagnitude; if (dd < bd) { bd = dd; best = d; } }
                        if (best != null) me.hero.Teleport(best.pos - best.outward * 2.5f);
                    }
                }
                var rr = castle.rooms[idx];
                if (rr.type == RoomType.Boss) { Notice(EnemyDef.Get(castle.biome.boss).name + " awakens", 4); Sfx.Play("roar", rr.Center, 1f, 0.3f); }
                if (rr.type == RoomType.Arena) arenaEnd = Time.time + Sim.ArenaTime;
            }
            else if (st == 2)
            {
                var rr = castle.rooms[idx];
                if (rr.type == RoomType.Secret) { view?.BreakSecret(idx); return; }
                view?.SetRoomGates(idx, false);
                if (rr.type == RoomType.Boss && nextAreas.Length > 0)
                {
                    view?.SpawnPortals(idx, nextAreas);
                    Notice(nextAreas.Length > 1 ? "Choose your path: step through a portal" : nextAreas[0] == Area.Castle ? "The way to the castle is open" : "The way on is open", 4);
                }
                else Notice("Room cleared", 2.5f);
                Sfx.Ui("chime");
            }
            else if (st == 3)
            {
                if (view && view.interactables.TryGetValue(idx, out var t) && t)
                {
                    Fx.Burst(t.position + Vector3.up, new Color(1f, 0.8f, 0.4f), 1.5f, 40, 1.2f, 0.3f);
                    foreach (var l in t.GetComponentsInChildren<Light>()) l.intensity *= 0.3f;
                    foreach (var ps in t.GetComponentsInChildren<ParticleSystem>()) ps.Stop();
                }
            }
        }

        public void ApplyBlessing(Blessing b)
        {
            switch (b)
            {
                case Blessing.Might: dmgMul += 0.15f; break;
                case Blessing.Vigor: hpBonus += 20; foreach (var p in players) if (p.hero) { p.hero.maxHp += 20; p.hero.hp += 20; } break;
                case Blessing.Haste: cdMul *= 0.88f; break;
                case Blessing.Endurance: staminaBonus += 25; foreach (var p in players) if (p.hero) p.hero.maxStamina += 25; break;
            }
            Notice(Blessings.Name(b), 4);
            Sfx.Ui("heal");
        }

        // host -> all, applied locally too
        public void HostRoom(int idx, byte st)
        {
            ApplyRoom(idx, st);
            var mw = new Writer(); mw.Reset(Msg.Room).U8(idx).U8(st);
            Broadcast(mw, true);
        }

        /// <summary>Every standing hero strikes their class's victory pose.</summary>
        void Celebrate()
        {
            foreach (var p in players) if (p.hero) p.hero.Celebrate();
        }

        public void HostNotice(string text)
        {
            Notice(text, 4);
            var mw = new Writer(); mw.Reset(Msg.Notice).Str(text);
            Broadcast(mw, true);
        }

        public void HostGameEnd(bool victory)
        {
            if (state == GameState.End) return;
            act2Done = victory && castle != null && castle.FinalFloor;
            won = victory || crownBroken;
            state = GameState.End;
            RecordRun();
            if (won) Celebrate();
            Sfx.Ui(won ? "chime" : "death");
            var mw = new Writer(); mw.Reset(Msg.GameEnd).Bool(won).Bool(act2Done);
            Broadcast(mw, true);
        }

        /// <summary>Host: the Ashen King is dead. The run counts as won from here; the portals offer Act 2 or a way out.</summary>
        public void HostCrownBroken()
        {
            crownBroken = true;
            HostNotice("The crown is broken! Go deeper into Act II, or leave victorious");
        }

        public void HostNextFloor(Area next)
        {
            if (next == Area.Count) { HostGameEnd(true); return; }
            BeginFloor(seed, floor + 1, next);
        }

        static void WriteUps(Writer o)
        {
            for (int i = 0; i < (int)Up.Count; i++) o.U8(Camp.level[i]);
            for (int c = 0; c < 4; c++) foreach (var b in Skills.Ranks((HeroClass)c)) o.U8(b);   // skill trees of every class
            Shop.WriteKit(o);   // supplies + forge (Proto 14)
        }
        static void ReadUps(Reader r, PlayerInfo p)
        {
            for (int i = 0; i < (int)Up.Count; i++) p.ups[i] = (byte)r.U8();
            for (int c = 0; c < 4; c++) for (int k = 0; k < Skills.Nodes; k++) p.skills[c][k] = (byte)r.U8();
            Shop.ReadKit(r, p);
        }

        /// <summary>Copy this PC's skill trees into the local player.</summary>
        public static void SyncSkills(PlayerInfo p)
        {
            for (int c = 0; c < 4; c++) System.Array.Copy(Skills.Ranks((HeroClass)c), p.skills[c], Skills.Nodes);
        }

        /// <summary>Camp upgrades changed in the lobby: tell the host (it applies Might on our damage).</summary>
        public void SendLoadout()
        {
            if (me != null) { for (int i = 0; i < (int)Up.Count; i++) me.ups[i] = (byte)Camp.level[i]; SyncSkills(me); Shop.FillKit(me); }
            if (IsHost) { if (state == GameState.Lobby) BroadcastLobby(); return; }
            if (net == null) return;
            w.Reset(Msg.Loadout); WriteUps(w); Send(w, true);
        }

        void RecordRun()
        {
            Camp.bestFloor = Mathf.Max(Camp.bestFloor, floor + 1);
            if (won) Camp.wins++;
            SellGear();
            Camp.Save();
            if (net == null) RunSave.Clear();   // the run is over: nothing to continue
            if (won)
            {
                Feats.Award(Feat.CrownBreaker);
                if (Difficulty.level == Diff.Hard) Feats.Award(Feat.Veteran);
                if (Difficulty.level == Diff.Hard && Difficulty.torment >= 3) Feats.Award(Feat.Tormented);
                if (RunStats.time < 35 * 60) Feats.Award(Feat.Swift);
                if (IsHost) Difficulty.OnWin();
            }
            if (act2Done && !Feats.Has(Feat.Ascendant)) { Feats.Award(Feat.Ascendant); Camp.souls += 1000; Camp.Save(); }
            // class XP: every floor cleared, plus the crown
            if (me != null)
            {
                int cleared = act2Done ? Castle.FloorsTotal : won && floor < Castle.FloorsPerAct ? Castle.FloorsPerAct : floor;
                Skills.Gain(me.cls, Mathf.RoundToInt(Skills.RunXp(cleared, won) * Difficulty.Reward));
                for (int c = 0; c < 4; c++) if (Skills.Level((HeroClass)c) >= 5) Feats.Award(Feat.MasterOfArms);
            }
        }

        public void ShowCombo(string name, Vector3 at)
        {
            if (name == "Into the lava" || name == "Swallowed by the bog" || name == "Poisoned pit") { RunStats.envKills++; Feats.Add("envkills"); }
            Fx.Num(at + Vector3.up * 2.6f, name.ToUpperInvariant() + "!", new Color(1f, 0.78f, 0.25f), 1.5f);
            Sfx.Play("chime", at, 0.5f);
        }

        public int offerSlot = -1;
        public float offerT;

        /// <summary>
        /// Take the gear just found: worn straight away over starting gear, otherwise into the bag (swap it in the
        /// inventory). A full bag leaves it where it lies.
        /// </summary>
        public void TakeOffer()
        {
            if (me == null || offerSlot < 0 || !me.offer[offerSlot].valid) return;
            var off = me.offer[offerSlot];
            if (!me.gear[offerSlot].valid) { Send(w.Reset(Msg.Equip).U8(offerSlot), true); offerT = 0; return; }
            if (me.bag.Count >= PlayerInfo.BagMax) { Notice("Your bag is full: sell or drop something first (I)", 2.5f); Sfx.Ui("click"); return; }
            me.bag.Add(off);
            me.offer[offerSlot] = default;
            offerSlot = -1; offerT = 0;
            Notice($"In your bag: {off.Name(me.cls)}  ·  I to look", 3f);
            Sfx.Ui("chime");
        }

        /// <summary>Wear the piece at bag index i; what was worn goes back into the bag in its place.</summary>
        public void EquipFromBag(int i)
        {
            if (me == null || i < 0 || i >= me.bag.Count) return;
            var g = me.bag[i];
            int slot = (int)g.slot & 1;
            var old = me.gear[slot];
            me.bag.RemoveAt(i);
            if (old.valid) me.bag.Insert(i, old);
            var gw = new Writer(); gw.Reset(Msg.EquipGear); g.Write(gw);
            Send(gw, true);
        }

        /// <summary>Drop the piece at bag index i (it is lost).</summary>
        public void DropFromBag(int i) { if (me != null && i >= 0 && i < me.bag.Count) me.bag.RemoveAt(i); }

        /// <summary>Everything carried and worn is sold for souls when a run ends (each player on their own PC).</summary>
        public int lastSaleCount, lastSaleSouls;
        void SellGear()
        {
            lastSaleCount = lastSaleSouls = 0;
            if (me == null) return;
            foreach (var b in me.bag) { lastSaleCount++; lastSaleSouls += b.Value; }
            for (int s = 0; s < 2; s++) if (me.gear[s].valid) { lastSaleCount++; lastSaleSouls += me.gear[s].Value; }
            lastSaleSouls = Mathf.RoundToInt(lastSaleSouls * Difficulty.Reward);
            Camp.souls += lastSaleSouls;
            me.bag.Clear();
        }

        public void OnGear(PlayerInfo p, int slot)
        {
            if (p.hero) { p.hero.Dress(); p.hero.RecalcStats(); }
            if (p.local)
            {
                var gr = p.gear[slot];
                Notice($"Equipped {gr.Name(p.cls)}", 3f);
                Sfx.Ui("heal");
                if (offerSlot == slot) offerSlot = -1;
            }
        }

        public void OnRelic(PlayerInfo p, R r)
        {
            if (p.local) { RunStats.relics = p.relics.Count; if (p.relics.Count >= 8) Feats.Award(Feat.Collector); }
            var d = RelicDef.Get(r);
            if (p.local)
            {
                Notice($"Relic: {d.name} · {d.desc}", 4.5f);
                Sfx.Ui("heal");
                if (p.hero) p.hero.RecalcStats();
            }
            else if (p.hero) p.hero.RecalcStats();
        }

        public void SendInteract(int room, int option = 0) => Send(w.Reset(Msg.Interact).U8(room).U8(option), true);

        public void SendSwingHit(int enemyId)
        {
            if (IsHost) { sim?.SwingHit(me, enemyId); return; }
            var cw = new Writer();
            cw.Reset(Msg.SwingHit).U16(enemyId);
            Send(cw, true);
        }

        public void SendParry(int enemyId, bool parry)
        {
            if (IsHost) { if (enemies.TryGetValue((ushort)enemyId, out var e)) sim?.Parried(e, parry); return; }
            var cw = new Writer();
            cw.Reset(Msg.Parry).U16(enemyId).Bool(parry);
            Send(cw, true);
        }

        public void SendCast(int slot, Vector3 pos, Vector3 dir, Vector3 aim, int target)
        {
            var cw = new Writer();
            cw.Reset(Msg.Cast).U8(slot).V3(pos).V2(dir).V3(aim).U16(target);
            Send(cw, true);
        }

        void SendMyState()
        {
            w.Reset(Msg.PState);
            me.hero.WriteState(w);
            net.Send(0, w.buf, w.len, false);
        }

        void SendPlayerStates()
        {
            w.Reset(Msg.PStates).U8(players.Count);
            foreach (var p in players)
            {
                w.U8(p.pid);
                if (p.hero) p.hero.WriteState(w); else Hero.WriteEmpty(w);
            }
            BroadcastW(false);
        }

        void SendEnemyStates()
        {
            int n = 0;
            foreach (var e in enemies.Values) if (e) n++;
            w.Reset(Msg.EStates).U16(n);
            foreach (var kv in enemies)
            {
                var e = kv.Value;
                if (!e) continue;
                w.U16(kv.Key).V2(e.transform.position).Yaw(e.transform.eulerAngles.y).U8(e.state).U8(Mathf.Clamp(Mathf.RoundToInt(e.hp / e.maxHp * 255f), 0, 255));
            }
            BroadcastW(false);
        }
    }
}
