using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// A room anyone can join with a short code. Both players connect outwards to a Unity Relay server,
    /// so routers and firewalls need no setup. Runs on the main thread: call Tick every frame.
    /// </summary>
    public sealed class RelayLink : Link
    {
        // Encrypted UDP first. Some schools, offices and hotels block UDP, so fall back to a secure web socket.
        public static string[] Protocols = { "dtls", "wss" }; const float Patience = 9f; const int MaxPayload = 1100;

        NetworkDriver driver; NetworkConnection peer; NetworkPipeline sure, fast; bool closed; float lastHeard;
        readonly Queue<byte[]> waiting = new Queue<byte[]>(); // reliable packets the transport had no room for yet
        public string Protocol { get; private set; } = "";
        public override float SilentFor => Connected ? Time.realtimeSinceStartup - lastHeard : 0;

        RelayLink(bool host) : base(host) { }
        public static RelayLink Host() { var l = new RelayLink(true); l.Guard(l.OpenRoom()); return l; }
        public static RelayLink Join(string code) { var l = new RelayLink(false); l.Guard(l.EnterRoom(code)); return l; }

        public static string CleanCode(string s) { var r = ""; foreach (char c in (s ?? "").ToUpperInvariant()) if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') r += c; return r.Length > 12 ? r.Substring(0, 12) : r; }

        async void Guard(Task t)
        {
            try { await t; }
            catch (Exception e)
            {
                if (closed) return; Debug.LogWarning("Room: " + e.GetType().Name + ": " + e.Message);
                var why = (e as RelayServiceException)?.Reason;
                Error = why == RelayExceptionReason.JoinCodeNotFound || why == RelayExceptionReason.InvalidRequest || why == RelayExceptionReason.AllocationNotFound || why == RelayExceptionReason.EntityNotFound ? "NO ROOM WITH THAT CODE"
                    : e is TimeoutException ? "THE ROOM DID NOT ANSWER. TRY AGAIN." : why == RelayExceptionReason.RateLimited ? "TOO MANY TRIES. WAIT A MINUTE." : "CANNOT REACH THE ROOM SERVER. CHECK INTERNET.";
            }
        }

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn || AuthenticationService.Instance.IsExpired) await AuthenticationService.Instance.SignInAnonymouslyAsync(); // no account, no personal data
        }

        async Task OpenRoom()
        {
            await SignIn();
            foreach (var p in Protocols)
            {
                if (closed) return; var a = await RelayService.Instance.CreateAllocationAsync(1); if (closed) return; // no region given: the SDK picks the nearest
                Create(a.ToRelayServerData(p), p); if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || driver.Listen() != 0) throw new InvalidOperationException("bind failed");
                if (!await Until(() => driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established)) { Drop(); continue; }
                var code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId); if (!closed) Code = code; Debug.Log($"Room open in {a.Region} over {p}"); return;
            }
            if (!closed) throw new TimeoutException();
        }

        async Task EnterRoom(string code)
        {
            await SignIn();
            foreach (var p in Protocols)
            {
                if (closed) return; var a = await RelayService.Instance.JoinAllocationAsync(code); if (closed) return;
                Create(a.ToRelayServerData(p), p); if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new InvalidOperationException("bind failed"); peer = driver.Connect();
                if (await Until(() => Connected)) { Debug.Log($"Joined room in {a.Region} over {p}"); return; } Drop();
            }
            if (!closed) throw new TimeoutException();
        }

        async Task<bool> Until(Func<bool> ok) { float end = Time.realtimeSinceStartup + Patience; while (!closed && driver.IsCreated && Time.realtimeSinceStartup < end) { if (ok()) return true; await Task.Yield(); } return false; }

        void Create(RelayServerData data, string p)
        {
            Drop(); Protocol = p; var s = new NetworkSettings(); s.WithRelayParameters(ref data); s.WithReliableStageParameters(windowSize: 64);
            driver = p == "wss" ? NetworkDriver.Create(new WebSocketNetworkInterface(), s) : NetworkDriver.Create(new UDPNetworkInterface(), s);
            sure = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage)); fast = driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
        }
        void Drop() { if (driver.IsCreated) driver.Dispose(); peer = default; }

        public override void Tick()
        {
            if (closed || !driver.IsCreated) return; driver.ScheduleUpdate().Complete();
            if (IsHost)
            {
                if (Code != null && driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid) { Error = "THE ROOM WAS CLOSED BY THE SERVER"; Hangup(); return; }
                for (var c = driver.Accept(); c.IsCreated; c = driver.Accept())
                {
                    if (Connected) { Write(c, Frame(Msg.Full, null), sure); driver.ScheduleFlushSend().Complete(); driver.Disconnect(c); continue; } // exactly two people on this line
                    peer = c; Opened();
                }
            }
            NetworkEvent.Type e;
            while (peer.IsCreated && (e = driver.PopEventForConnection(peer, out var r)) != NetworkEvent.Type.Empty)
            {
                if (e == NetworkEvent.Type.Connect) Opened();
                else if (e == NetworkEvent.Type.Disconnect) { Hangup(); break; }
                else if (e == NetworkEvent.Type.Data)
                {
                    lastHeard = Time.realtimeSinceStartup; int n = r.Length; if (n < 1) continue; if (Inbox.Count > 4000) { Kick(); break; }
                    using (var b = new NativeArray<byte>(n, Allocator.Temp)) { r.ReadBytes(b); var d = new byte[n - 1]; if (n > 1) NativeArray<byte>.Copy(b, 1, d, 0, n - 1); Inbox.Enqueue(new Packet { Type = (Msg)b[0], Data = d }); }
                }
            }
            while (Connected && waiting.Count > 0 && Write(peer, waiting.Peek(), sure)) waiting.Dequeue();
            if (waiting.Count > 2000) Kick();
        }
        void Opened() { while (Inbox.TryDequeue(out _)) { } waiting.Clear(); lastHeard = Time.realtimeSinceStartup; Connected = true; }
        void Hangup() { peer = default; Connected = false; waiting.Clear(); }

        static byte[] Frame(Msg t, Action<BinaryWriter> fill) { using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) { w.Write((byte)t); fill?.Invoke(w); w.Flush(); return ms.ToArray(); } }
        bool Write(NetworkConnection c, byte[] d, NetworkPipeline p)
        {
            if (driver.BeginSend(p, c, out var w, d.Length) != 0) return false;
            using (var b = new NativeArray<byte>(d, Allocator.Temp)) w.WriteBytes(b); return driver.EndSend(w) >= 0;
        }
        public override void Send(Msg t, Action<BinaryWriter> fill = null, bool droppable = false)
        {
            if (!Connected || closed) return; var d = Frame(t, fill); if (d.Length > MaxPayload) { Debug.LogError($"{t} packet is {d.Length} bytes, the limit is {MaxPayload}"); return; }
            if (droppable) Write(peer, d, fast); else waiting.Enqueue(d); // sent on the next Tick, in order
        }
        public override void Kick() { if (driver.IsCreated && peer.IsCreated) { driver.Disconnect(peer); driver.ScheduleFlushSend().Complete(); } Hangup(); }
        public override void Dispose() { if (closed) return; Kick(); closed = true; Code = null; if (driver.IsCreated) { driver.ScheduleUpdate().Complete(); driver.Dispose(); } }
    }
}
