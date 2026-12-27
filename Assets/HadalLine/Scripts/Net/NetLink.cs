using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HadalLine
{
    public enum Msg : byte { Hello, Full, Lobby, Start, State, Event, Pilot, Operator, Command, Voice, ToLobby, Beat }

    /// <summary>
    /// The line between the two players: one TCP connection, length-prefixed packets, reader and writer threads.
    /// The host decides everything; the guest only ever sends its own inputs.
    /// </summary>
    public sealed class NetLink : IDisposable
    {
        public static int Port = 47777; // tests move this
        public const int BeaconPort = 47778, MaxPacket = 32 * 1024, Version = 1; const string Beacon = "HADAL-LINE/1";
        public struct Packet { public Msg Type; public byte[] Data; }

        TcpListener listener; TcpClient peer; NetworkStream stream; Thread readT, writeT, acceptT; UdpClient udp; volatile bool closed; BlockingCollection<byte[]> outbox; long lastHeard;
        public readonly ConcurrentQueue<Packet> Inbox = new ConcurrentQueue<Packet>(); public readonly bool IsHost;
        public volatile bool Connected; public volatile string Error; public volatile string Found; // LAN host spotted by its beacon
        public float SilentFor => Connected ? (Environment.TickCount64Safe() - Interlocked.Read(ref lastHeard)) / 1000f : 0;

        NetLink(bool host) { IsHost = host; }

        public static NetLink Host(bool loopbackOnly = false)
        {
            var n = new NetLink(true);
            try { n.listener = new TcpListener(loopbackOnly ? IPAddress.Loopback : IPAddress.Any, Port); n.listener.Start(); } catch (Exception e) { n.Error = "CANNOT OPEN PORT " + Port + ": " + e.Message; return n; }
            n.acceptT = Run(n.AcceptLoop, "accept"); if (!loopbackOnly) Run(n.BeaconLoop, "beacon"); return n;
        }
        public static NetLink Join(string address)
        {
            var n = new NetLink(false);
            Run(() =>
            {
                try
                {
                    string host = address.Trim(); int port = Port; int c = host.LastIndexOf(':'); if (c > 0 && host.IndexOf(':') == c && int.TryParse(host.Substring(c + 1), out int p)) { port = p; host = host.Substring(0, c); }
                    var t = new TcpClient(); var ar = t.BeginConnect(host, port, null, null); if (!ar.AsyncWaitHandle.WaitOne(6000)) { t.Close(); throw new Exception("NO ANSWER FROM " + host); }
                    t.EndConnect(ar); if (n.closed) { t.Close(); return; } n.Attach(t);
                }
                catch (Exception e) { n.Error = e.Message; }
            }, "connect"); return n;
        }
        /// <summary>Listens for hosts on the local network.</summary>
        public static NetLink Listen()
        {
            var n = new NetLink(false);
            Run(() =>
            {
                try
                {
                    n.udp = new UdpClient(); n.udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); n.udp.Client.Bind(new IPEndPoint(IPAddress.Any, BeaconPort));
                    while (!n.closed) { var from = new IPEndPoint(IPAddress.Any, 0); var d = n.udp.Receive(ref from); if (Encoding.ASCII.GetString(d) == Beacon) n.Found = from.Address.ToString(); }
                }
                catch { /* no LAN discovery, typing the address still works */ }
            }, "discover"); return n;
        }

        static Thread Run(Action a, string name) { var t = new Thread(() => { try { a(); } catch (Exception) { } }) { IsBackground = true, Name = "hadal " + name }; t.Start(); return t; }

        void AcceptLoop()
        {
            while (!closed)
            {
                var c = listener.AcceptTcpClient();
                if (Connected) { try { var b = Frame(Msg.Full, null); c.GetStream().Write(b, 0, b.Length); } catch { } c.Close(); continue; } // exactly two people on this line
                Attach(c);
            }
        }
        void BeaconLoop()
        {
            using (var u = new UdpClient { EnableBroadcast = true })
            {
                var d = Encoding.ASCII.GetBytes(Beacon); while (!closed) { if (!Connected) try { u.Send(d, d.Length, new IPEndPoint(IPAddress.Broadcast, BeaconPort)); } catch { } Thread.Sleep(1000); }
            }
        }

        void Attach(TcpClient c)
        {
            c.NoDelay = true; c.SendTimeout = 8000; peer = c; stream = c.GetStream(); var box = outbox = new BlockingCollection<byte[]>(600); Interlocked.Exchange(ref lastHeard, Environment.TickCount64Safe()); while (Inbox.TryDequeue(out _)) { } Connected = true;
            var st = stream; readT = Run(() => { try { ReadLoop(st); } finally { Drop(c); } }, "read"); writeT = Run(() => { try { foreach (var b in box.GetConsumingEnumerable()) st.Write(b, 0, b.Length); } finally { Drop(c); } }, "write");
        }
        void Drop(TcpClient c) { if (peer != c) return; Connected = false; try { c.Close(); } catch { } try { outbox?.CompleteAdding(); } catch { } }

        void ReadLoop(NetworkStream s)
        {
            var head = new byte[4]; while (!closed)
            {
                Fill(s, head, 4); int len = head[0] | head[1] << 8 | head[2] << 16 | head[3] << 24; if (len < 1 || len > MaxPacket) throw new InvalidDataException("bad packet"); var body = new byte[len]; Fill(s, body, len);
                Interlocked.Exchange(ref lastHeard, Environment.TickCount64Safe()); if (Inbox.Count > 4000) throw new InvalidDataException("flood"); var data = new byte[len - 1]; Buffer.BlockCopy(body, 1, data, 0, len - 1); Inbox.Enqueue(new Packet { Type = (Msg)body[0], Data = data });
            }
        }
        static void Fill(NetworkStream s, byte[] b, int n) { int o = 0; while (o < n) { int r = s.Read(b, o, n - o); if (r <= 0) throw new EndOfStreamException(); o += r; } }

        static byte[] Frame(Msg t, Action<BinaryWriter> fill)
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) { w.Write(0); w.Write((byte)t); fill?.Invoke(w); w.Flush(); var b = ms.ToArray(); int len = b.Length - 4; b[0] = (byte)len; b[1] = (byte)(len >> 8); b[2] = (byte)(len >> 16); b[3] = (byte)(len >> 24); return b; }
        }
        public void Send(Msg t, Action<BinaryWriter> fill = null, bool droppable = false)
        {
            var q = outbox; if (!Connected || q == null || q.IsAddingCompleted) return; if (droppable && q.Count > 20) return; // never let old snapshots pile up behind a slow link
            try { q.TryAdd(Frame(t, fill)); } catch (InvalidOperationException) { }
        }
        public void Kick() { var p = peer; if (p != null) Drop(p); }
        public void Dispose() { closed = true; Connected = false; try { listener?.Stop(); } catch { } try { udp?.Close(); } catch { } try { peer?.Close(); } catch { } try { outbox?.CompleteAdding(); } catch { } }

        public static List<string> LocalAddresses()
        {
            var l = new List<string>(); try { foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()) { if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue; foreach (var a in ni.GetIPProperties().UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address)) l.Add(a.Address.ToString()); } } catch { } return l;
        }
    }

    static class Environment
    {
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); public static long TickCount64Safe() => clock.ElapsedMilliseconds;
    }
}
