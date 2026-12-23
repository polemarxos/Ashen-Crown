using System;
using System.Text;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>Message ids. Bump Proto.Version when the format changes.</summary>
    public enum Msg : byte
    {
        Hello = 1,        // C->S name, class, version
        Welcome,          // S->C your pid
        Reject,           // S->C reason
        Lobby,            // S->C full player list
        SetClass,         // C->S class
        StartFloor,       // S->C seed, floor, players
        PState,           // C->S own state (unreliable)
        PStates,          // S->C all players (unreliable)
        EStates,          // S->C all enemies (unreliable)
        Cast,             // C->S slot, pos, dir, aim, target
        CastFx,           // S->C pid + cast (others draw it)
        EnemySpawn,       // S->C id, type, pos, yaw, maxHp
        EnemyAttack,      // S->C id, kind, pos, dir, aim, windup
        EnemyDie,         // S->C id
        Damage,           // S->C enemy id, amount, flags (numbers, flash)
        HitPlayer,        // S->C pid, amount, from
        HealPlayer,       // S->C pid, amount
        Room,             // S->C room index, state
        Respawn,          // S->C pids
        Zone,             // S->C zone spawn (id, kind, pos, radius, life, owner)
        ZoneEnd,          // S->C zone id (exploded / expired)
        Blessing,         // S->C blessing kind
        Interact,         // C->S room index (stairs, shrine, chest)
        Notice,           // S->C text
        GameEnd,          // S->C won flag
        Pull,             // S->C enemy id moved to pos (hook)
        Leave,            // C->S / S->C goodbye
        Relic,            // S->C pid, relic
        Combo,            // S->C name, pos
        FxLine,           // S->C kind, from, to (lightning)
        Loadout,          // C->S camp upgrade levels
        GearOffer,        // S->owner gear found (slot, mod, rarity)
        Equip,            // C->S take the offered gear in slot
        GearSet,          // S->C pid now wears gear
        Hazard,           // S->C area hazard kind, pos (siege strike, icicle, spikes)
        Break,            // S->C breakable prop index, from (barrel, crate, urn)
        Parry,            // C->S enemy id, parry flag (a hero parried / perfectly dodged it)
        SwingHit,         // C->S enemy id the owner's blade passed through (swept melee)
        Escape,           // S->C enemy id slipped away (the thief)
        EquipGear,        // C->S wear this piece from my bag (slot, mod, rarity)
    }

    public static class Proto
    {
        public const int Version = 14;   // 14: supplies + forge in the loadout, Dare bit in the torment byte
        public const int VersionPrev = 13;   // 13: enemy variants (affix bits in EnemySpawn)
    }

    public class Writer
    {
        public byte[] buf = new byte[2048];
        public int len;

        public Writer Reset(Msg m) { len = 0; U8((byte)m); return this; }
        void Need(int n) { if (len + n > buf.Length) Array.Resize(ref buf, Math.Max(buf.Length * 2, len + n)); }
        public Writer U8(int v) { Need(1); buf[len++] = (byte)v; return this; }
        public Writer Bool(bool v) => U8(v ? 1 : 0);
        public Writer U16(int v) { Need(2); buf[len++] = (byte)v; buf[len++] = (byte)(v >> 8); return this; }
        public Writer I32(int v) { Need(4); for (int i = 0; i < 4; i++) buf[len++] = (byte)(v >> (8 * i)); return this; }
        public Writer F(float v) { var b = BitConverter.GetBytes(v); Need(4); Buffer.BlockCopy(b, 0, buf, len, 4); len += 4; return this; }
        public Writer V3(Vector3 v) => F(v.x).F(v.y).F(v.z);
        public Writer V2(Vector3 v) => F(v.x).F(v.z);
        public Writer Yaw(float deg) => U16(Mathf.RoundToInt(Mathf.Repeat(deg, 360f) / 360f * 65535f));
        public Writer Str(string s)
        {
            var b = Encoding.UTF8.GetBytes(s ?? "");
            int n = Math.Min(b.Length, 255);
            U8(n); Need(n); Buffer.BlockCopy(b, 0, buf, len, n); len += n; return this;
        }
        public byte[] ToArray() { var a = new byte[len]; Buffer.BlockCopy(buf, 0, a, 0, len); return a; }
    }

    public class Reader
    {
        byte[] b; int p, end;
        public Reader(byte[] data, int length) { b = data; p = 0; end = length; }
        public bool More => p < end;
        public int U8() => p < end ? b[p++] : 0;
        public bool Bool() => U8() != 0;
        public int U16() { int v = U8(); v |= U8() << 8; return v; }
        public int I32() { int v = 0; for (int i = 0; i < 4; i++) v |= U8() << (8 * i); return v; }
        public float F() { if (p + 4 > end) { p = end; return 0; } float v = BitConverter.ToSingle(b, p); p += 4; return v; }
        public Vector3 V3() => new Vector3(F(), F(), F());
        public Vector3 V2() { float x = F(), z = F(); return new Vector3(x, 0, z); }
        public float Yaw() => U16() / 65535f * 360f;
        public string Str() { int n = U8(); n = Math.Min(n, end - p); var s = Encoding.UTF8.GetString(b, p, n); p += n; return s; }
    }
}
