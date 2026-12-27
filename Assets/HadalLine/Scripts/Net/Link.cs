using System;
using System.Collections.Concurrent;
using System.IO;

namespace HadalLine
{
    public enum Msg : byte { Hello, Full, Lobby, Start, State, Event, Pilot, Engineer, Command, Voice, ToLobby, Beat }

    /// <summary>
    /// The line between the two players. RelayLink goes through a room code and works from anywhere,
    /// NetLink is a direct connection for two machines on the same network.
    /// </summary>
    public abstract class Link : IDisposable
    {
        public const int Version = 3; // both players must match
        public struct Packet { public Msg Type; public byte[] Data; }

        public readonly ConcurrentQueue<Packet> Inbox = new ConcurrentQueue<Packet>(); public readonly bool IsHost;
        public volatile bool Connected; public volatile string Error;
        /// <summary>Room code to read out to your partner. Null until the room is open, and always null on a direct link.</summary>
        public volatile string Code;
        protected Link(bool host) { IsHost = host; }

        public abstract float SilentFor { get; }
        /// <summary>Droppable packets (positions, voice) may be lost. Everything else arrives, in order.</summary>
        public abstract void Send(Msg t, Action<BinaryWriter> fill = null, bool droppable = false);
        public abstract void Kick();
        public abstract void Dispose();
        public virtual void Tick() { }
    }
}
