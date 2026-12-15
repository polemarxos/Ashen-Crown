using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace AshenCrown
{
    public enum NetEv { Connected, Data, Disconnected }

    public struct NetEvent
    {
        public NetEv type;
        public int conn;
        public byte[] data;
        public int len;
    }

    /// <summary>Host: connections are numbered from 1. Client: the host is connection 0.</summary>
    public interface ITransport
    {
        bool IsHost { get; }
        void Send(int conn, byte[] data, int len, bool reliable);
        void Poll(List<NetEvent> into);
        void Close();
        string Status { get; }
    }

    /// <summary>Plain UDP with a small reliable-ordered channel (resend until acked). For LAN / direct IP.</summary>
    public class UdpTransport : ITransport
    {
        public const int DefaultPort = 27789;
        const byte KUnrel = 0, KRel = 1, KAck = 2, KHello = 3, KWelcome = 4, KBye = 5, KPing = 6;

        class Peer
        {
            public int id;
            public EndPoint ep;
            public ushort sendSeq, recvSeq;
            public readonly Dictionary<ushort, (byte[] pkt, float sent)> pending = new Dictionary<ushort, (byte[], float)>();
            public readonly Dictionary<ushort, byte[]> early = new Dictionary<ushort, byte[]>();
            public float heard, pinged;
            public bool up;
        }

        readonly Socket sock;
        readonly bool host;
        readonly List<Peer> peers = new List<Peer>();
        readonly byte[] rx = new byte[65536];
        readonly List<NetEvent> queue = new List<NetEvent>();
        int nextId = 1;
        float helloAt, startAt;
        string status = "";

        public bool IsHost => host;
        public string Status => status;

        public static UdpTransport Host(int port) => new UdpTransport(true, null, port);
        public static UdpTransport Connect(string address, int port) => new UdpTransport(false, address, port);

        UdpTransport(bool isHost, string address, int port)
        {
            host = isHost;
            sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            try { sock.IOControl(-1744830452, new byte[] { 0 }, null); } catch { } // ignore ICMP resets on Windows
            if (host)
            {
                sock.Bind(new IPEndPoint(IPAddress.Any, port));
                status = "Hosting on UDP " + port;
            }
            else
            {
                sock.Bind(new IPEndPoint(IPAddress.Any, 0));
                IPAddress ip;
                if (!IPAddress.TryParse(address, out ip))
                {
                    var list = Dns.GetHostAddresses(address);
                    ip = Array.Find(list, a => a.AddressFamily == AddressFamily.InterNetwork) ?? list[0];
                }
                peers.Add(new Peer { id = 0, ep = new IPEndPoint(ip, port), heard = Time.realtimeSinceStartup });
                startAt = Time.realtimeSinceStartup;
                status = "Connecting to " + address + ":" + port;
            }
        }

        void Raw(Peer p, byte kind, ushort seq, byte[] data, int len)
        {
            var pkt = new byte[3 + len];
            pkt[0] = kind; pkt[1] = (byte)seq; pkt[2] = (byte)(seq >> 8);
            if (len > 0) Buffer.BlockCopy(data, 0, pkt, 3, len);
            SendPkt(p, pkt);
        }

        void SendPkt(Peer p, byte[] pkt)
        {
            try { sock.SendTo(pkt, p.ep); } catch (Exception e) { status = "send: " + e.Message; }
        }

        public void Send(int conn, byte[] data, int len, bool reliable)
        {
            var p = peers.Find(x => x.id == conn);
            if (p == null || !p.up) return;
            if (!reliable) { Raw(p, KUnrel, 0, data, len); return; }
            ushort s = p.sendSeq++;
            var pkt = new byte[3 + len];
            pkt[0] = KRel; pkt[1] = (byte)s; pkt[2] = (byte)(s >> 8);
            Buffer.BlockCopy(data, 0, pkt, 3, len);
            p.pending[s] = (pkt, Time.realtimeSinceStartup);
            SendPkt(p, pkt);
        }

        public void Poll(List<NetEvent> into)
        {
            float now = Time.realtimeSinceStartup;
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            for (int guard = 0; guard < 2000; guard++)
            {
                int n;
                try
                {
                    if (sock.Available <= 0) break;
                    n = sock.ReceiveFrom(rx, ref from);
                }
                catch (SocketException) { break; }
                if (n < 3) continue;
                Handle(from, n, now);
            }

            if (!host && peers.Count > 0 && !peers[0].up)
            {
                if (now - helloAt > 0.4f) { helloAt = now; Raw(peers[0], KHello, (ushort)Proto.Version, null, 0); }
                if (now - startAt > 12f) { status = "No answer from host"; queue.Add(new NetEvent { type = NetEv.Disconnected, conn = 0 }); peers.Clear(); }
            }

            for (int i = peers.Count - 1; i >= 0; i--)
            {
                var p = peers[i];
                if (!p.up) continue;
                foreach (var kv in p.pending)
                    if (now - kv.Value.sent > 0.25f) { SendPkt(p, kv.Value.pkt); }
                var keys = new List<ushort>(p.pending.Keys);
                foreach (var k in keys) if (now - p.pending[k].sent > 0.25f) p.pending[k] = (p.pending[k].pkt, now);
                if (now - p.pinged > 1f) { p.pinged = now; Raw(p, KPing, 0, null, 0); }
                if (now - p.heard > 10f)
                {
                    queue.Add(new NetEvent { type = NetEv.Disconnected, conn = p.id });
                    peers.RemoveAt(i);
                }
            }
            into.AddRange(queue);
            queue.Clear();
        }

        void Handle(EndPoint from, int n, float now)
        {
            byte kind = rx[0];
            ushort seq = (ushort)(rx[1] | (rx[2] << 8));
            var p = peers.Find(x => x.ep.Equals(from));
            if (p == null)
            {
                if (!host || kind != KHello) return;
                if (seq != Proto.Version) return;
                p = new Peer { id = nextId++, ep = from, heard = now, up = true };
                peers.Add(p);
                queue.Add(new NetEvent { type = NetEv.Connected, conn = p.id });
            }
            p.heard = now;
            switch (kind)
            {
                case KHello: if (host) Raw(p, KWelcome, 0, null, 0); break;
                case KWelcome:
                    if (!host && !p.up) { p.up = true; status = "Connected"; queue.Add(new NetEvent { type = NetEv.Connected, conn = 0 }); }
                    break;
                case KBye:
                    queue.Add(new NetEvent { type = NetEv.Disconnected, conn = p.id });
                    peers.Remove(p);
                    break;
                case KAck: p.pending.Remove(seq); break;
                case KPing: break;
                case KUnrel: Deliver(p, rx, 3, n - 3); break;
                case KRel:
                    Raw(p, KAck, seq, null, 0);
                    short diff = (short)(seq - p.recvSeq);
                    if (diff < 0) break; // duplicate
                    var copy = new byte[n - 3];
                    Buffer.BlockCopy(rx, 3, copy, 0, n - 3);
                    if (diff > 0) { p.early[seq] = copy; break; }
                    Deliver(p, copy, 0, copy.Length);
                    p.recvSeq++;
                    while (p.early.TryGetValue(p.recvSeq, out var nx)) { p.early.Remove(p.recvSeq); Deliver(p, nx, 0, nx.Length); p.recvSeq++; }
                    break;
            }
        }

        void Deliver(Peer p, byte[] src, int off, int len)
        {
            if (!p.up) return;
            var d = new byte[len];
            Buffer.BlockCopy(src, off, d, 0, len);
            queue.Add(new NetEvent { type = NetEv.Data, conn = p.id, data = d, len = len });
        }

        public void Close()
        {
            foreach (var p in peers) if (p.up) for (int i = 0; i < 3; i++) Raw(p, KBye, 0, null, 0);
            try { sock.Close(); } catch { }
        }
    }
}
