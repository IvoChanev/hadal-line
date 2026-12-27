using System.IO;
using UnityEngine;

namespace HadalLine
{
    public enum Phase : byte { Lobby, Descent, Dive, Bottom, Ended }
    public enum Role : byte { Pilot, Engineer }
    /// <summary>Three for each biome, in order: 1-3 graveyard, 4-6 furnace, 7-9 cathedral.</summary>
    public enum Foe : byte { None, Shark, Suit, Lamprey, Squid, Listener, Crab, Angler, Passenger, Hands }
    /// <summary>What the visitor is doing. Press is the test you can fail, Grip means it has hold of something.</summary>
    public enum Mode : byte { Stalk, Turn, Press, Grip, Leave }
    public enum SiteKind : byte { Specimen, Core, Relay, BlackBox, Drop }
    public enum EndReason : byte { None, Bottom, Imploded, Flooded, Suffocated, CrewLost }
    /// <summary>The box between the two seats. It carries two at a time, a third one overloads it.</summary>
    public enum Fuse : byte { Lamp, Drive, Shock, Sonar }

    public enum Cmd : byte { Lamp, Cabin, Torch, Shock, Flare, Fuse, Key, Punch, Slap, Ready, Swap, Level, Chat }

    public enum Ev : byte
    {
        Click, Collide, LeakBurst, LeakSealed, Groan, FuseBlown, Shock, Flare, Photo, TaskDone, Wrong, DrillJam, HatchOpen, HatchShut,
        CrewHurt, CrewDown, Caught, Freed, Snagged, SnagCut, FoeSeen, FoePress, FoeHurt, FoeLeave, FoeGrip, FoeStep, Punch, Scare,
        Slap, Panic, Calmed, Drop, PhaseChange, Chat, Mimic, Ready, Overload, Trip, Zap, VentHit, Settle, Ended
    }

    public struct GameEvent
    {
        public Ev Type; public Vector3 Pos; public float A; public int B; public string S;

        public void Write(BinaryWriter w)
        {
            w.Write((byte)Type); w.Write(Pos.x); w.Write(Pos.y); w.Write(Pos.z); w.Write(A); w.Write(B); w.Write(S ?? "");
        }
        public static GameEvent Read(BinaryReader r) => new GameEvent
        {
            Type = (Ev)r.ReadByte(), Pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
            A = r.ReadSingle(), B = r.ReadInt32(), S = r.ReadString()
        };
    }

    /// <summary>
    /// What one player is holding down right now, sent many times a second. Both seats use the same one.
    /// X, Y, Z drive the ball from the front seat, wind the motor from the rear seat, and swim outside.
    /// </summary>
    public struct SeatInput
    {
        public float X, Y, Z, LookYaw, LookPitch; public bool Use, Pump, Hatch, Weld, Reel, Music, Noise;
        public void Write(BinaryWriter w)
        {
            w.Write(X); w.Write(Y); w.Write(Z); w.Write(LookYaw); w.Write(LookPitch);
            w.Write((byte)((Use ? 1 : 0) | (Pump ? 2 : 0) | (Hatch ? 4 : 0) | (Weld ? 8 : 0) | (Reel ? 16 : 0) | (Music ? 32 : 0) | (Noise ? 64 : 0)));
        }
        public static SeatInput Read(BinaryReader r)
        {
            var i = new SeatInput { X = Clean(r.ReadSingle()), Y = Clean(r.ReadSingle()), Z = Clean(r.ReadSingle()), LookYaw = Angle(r.ReadSingle()), LookPitch = Angle(r.ReadSingle()) };
            int b = r.ReadByte(); i.Use = (b & 1) != 0; i.Pump = (b & 2) != 0; i.Hatch = (b & 4) != 0; i.Weld = (b & 8) != 0; i.Reel = (b & 16) != 0; i.Music = (b & 32) != 0; i.Noise = (b & 64) != 0; return i;
        }
        public Quaternion Look => Quaternion.Euler(LookPitch, LookYaw, 0);
        public bool Still => Mathf.Abs(X) < .1f && Mathf.Abs(Y) < .1f && Mathf.Abs(Z) < .1f;
        /// <summary>Same view, hands off everything.</summary>
        public SeatInput Idle => new SeatInput { LookYaw = LookYaw, LookPitch = LookPitch };
        static float Clean(float v) => float.IsNaN(v) ? 0f : Mathf.Clamp(v, -1f, 1f);
        static float Angle(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Repeat(v + 180f, 360f) - 180f;
    }

    /// <summary>One symmetrical reader/writer, so the snapshot layout is only described once.</summary>
    public sealed class Wire
    {
        readonly BinaryWriter w; readonly BinaryReader r;
        public Wire(BinaryWriter writer) { w = writer; }
        public Wire(BinaryReader reader) { r = reader; }
        public void F(ref float v) { if (r != null) v = r.ReadSingle(); else w.Write(v); }
        public void I(ref int v) { if (r != null) v = r.ReadInt32(); else w.Write(v); }
        public void B(ref bool v) { if (r != null) v = r.ReadBoolean(); else w.Write(v); }
        public void Y(ref byte v) { if (r != null) v = r.ReadByte(); else w.Write(v); }
        public void V(ref Vector3 v) { F(ref v.x); F(ref v.y); F(ref v.z); }
    }

    /// <summary>One of the two people. Either of them can put the suit on and go through the hatch.</summary>
    public sealed class Crew
    {
        public bool Out, Welding, Torch = true, Caught; public Vector3 Pos, Vel;
        public float Air = 100, Hatch, Free, Sanity = 100, Panic;
        /// <summary>Digits typed so far, and whether this person's half of the code is right.</summary>
        public int CodeLen, CodeIn; public bool CodeOk;
        public bool Awake => Air > 0;
        public bool TorchLit => Out && Torch && Air > 0;
        public void Sync(Wire x)
        {
            x.B(ref Out); x.B(ref Welding); x.B(ref Torch); x.B(ref Caught); x.V(ref Pos); x.V(ref Vel);
            x.F(ref Air); x.F(ref Hatch); x.F(ref Free); x.F(ref Sanity); x.F(ref Panic); x.I(ref CodeLen); x.I(ref CodeIn); x.B(ref CodeOk);
        }
    }

    /// <summary>Everything both players' machines need to know. The host owns it, the guest receives copies.</summary>
    public sealed class SimState
    {
        public const int LeakCount = 6, SiteCount = 3, Biomes = 3, JobsPerBiome = 2, FuseCount = 4, SafeLoad = 2;
        /// <summary>Where the hull can crack, seen from the middle of the ball. The same spots leak inside and get welded outside.</summary>
        public static readonly Vector3[] LeakDir =
        {
            new Vector3(-.62f, .42f, .60f).normalized, new Vector3(.70f, .45f, .50f).normalized, new Vector3(-.76f, .60f, -.26f).normalized,
            new Vector3(.93f, .05f, -.32f).normalized, new Vector3(.52f, -.12f, -.82f).normalized, new Vector3(-.25f, .95f, .22f).normalized
        };
        public static readonly Vector3 HatchDir = new Vector3(0, .848f, -.53f).normalized, UnderDir = new Vector3(.25f, -.72f, .65f).normalized;

        public Phase Phase; public EndReason End; public byte Biome, Ready; public bool Partner; public float Time, PhaseTime;
        // the ball
        public Vector3 Pos, Vel; public float Yaw, Pitch, Roll, YawVel, Depth, Speed;
        public float Hull = 100, Air = 100, Water, Power = 100, ShockCd, FlareCd, Wind, WindHeat;
        /// <summary>The best the hull can still be. Every hit and every crack takes some of it away, and nothing down here gives it back.</summary>
        public float MaxHull = 100;
        public bool Lamp = true, Cabin = true;
        /// <summary>Which fuses are pushed in, a bit for each. Overload counts the seconds with too many of them.</summary>
        public byte Fuses = 3; public float Overload;
        /// <summary>Seconds without any electricity after a jellyfish, and seconds of tune left in the music box.</summary>
        public float Stun, Tune;
        public float[] Leaks = new float[LeakCount]; public float Snag;
        /// <summary>How often each spot has been welded. Old seams split first.</summary>
        public byte[] Scars = new byte[LeakCount];
        public Vector3 FlarePos; public float FlareLife;
        // jobs
        public byte Done; public bool AtSite, InFrame; public float Job, Heat, Jam, Coolant = 1, Plunge;
        public int PhotoId, PhotoOmen;
        public readonly Crew[] C = { new Crew(), new Crew() };
        // whatever has come for you. Danger is how close it is to getting you, Ward how close you are to being rid of it.
        public Foe Foe; public Mode Mode; public Vector3 FoePos, FoeDir = Vector3.forward; public float Danger, Ward; public int FoeN; public bool FoeLit;
        public int Mistakes, Dives, Faced, Slaps, Scares;

        public bool IsDone(int site) => (Done & (1 << site)) != 0;
        public int DoneCount { get { int n = 0; for (int i = 0; i < SiteCount; i++) if (IsDone(i)) n++; return n; } }
        public int JobsLeft => Mathf.Max(0, JobsPerBiome - DoneCount);
        public bool HasFuse(Fuse f) => (Fuses & (1 << (int)f)) != 0;
        public int Load { get { int n = 0; for (int i = 0; i < FuseCount; i++) if (HasFuse((Fuse)i)) n++; return n; } }
        /// <summary>There is electricity at all.</summary>
        public bool Current => Power > 0 && Stun <= 0;
        bool Live(Fuse f) => Current && HasFuse(f);
        public bool LampLit => Lamp && Live(Fuse.Lamp);
        public bool CabinLit => Cabin && Current;
        public bool SonarLive => Live(Fuse.Sonar); public bool ShockLive => Live(Fuse.Shock);
        public bool FlareLit => FlareLife > 0;
        public bool AnyLight => LampLit || CabinLit || C[0].TorchLit || C[1].TorchLit || FlareLit;
        public bool DriveLive => Live(Fuse.Drive);
        public bool AnyOut => C[0].Out || C[1].Out;
        public bool BothOut => C[0].Out && C[1].Out;
        public Crew Of(Role r) => C[(int)r];
        public int LeakTotal { get { int n = 0; foreach (var l in Leaks) if (l > 0) n++; return n; } }
        public Quaternion Rot => Quaternion.Euler(Pitch, Yaw, Roll);
        public Vector3 HatchPos => Pos + Rot * HatchDir * 2.55f;
        public Vector3 LeakPos(int i) => Pos + Rot * LeakDir[i] * 1.7f;
        /// <summary>Under the front of the ball: where a net or a pair of hands takes hold.</summary>
        public Vector3 UnderPos => Pos + Rot * UnderDir * 1.95f;
        public float FoeRange => (FoePos - Pos).magnitude;
        public bool Is(Foe f, Mode m) => Foe == f && Mode == m;
        /// <summary>The hatch cannot be used while something is holding on to the ball there.</summary>
        public bool HatchBlocked => Is(Foe.Suit, Mode.Press) || Is(Foe.Squid, Mode.Grip) || Is(Foe.Crab, Mode.Press);
        public int Heading => (Mathf.RoundToInt(Yaw) % 360 + 360) % 360;
        /// <summary>True when this person has turned round far enough to face the other one.</summary>
        public static bool Facing(in SeatInput i) => Mathf.Abs(i.LookYaw) > 128 && Mathf.Abs(i.LookPitch) < 42;
        public static int TeethLeft(int foeN, int i) => foeN >> (i * 2) & 3;

        public void Sync(Wire x)
        {
            byte ph = (byte)Phase, en = (byte)End, fo = (byte)Foe, mo = (byte)Mode;
            x.Y(ref ph); x.Y(ref en); x.Y(ref fo); x.Y(ref mo); Phase = (Phase)ph; End = (EndReason)en; Foe = (Foe)fo; Mode = (Mode)mo;
            x.Y(ref Biome); x.Y(ref Ready); x.B(ref Partner); x.F(ref Time); x.F(ref PhaseTime);
            x.V(ref Pos); x.V(ref Vel); x.F(ref Yaw); x.F(ref Pitch); x.F(ref Roll); x.F(ref YawVel); x.F(ref Depth); x.F(ref Speed);
            x.F(ref Hull); x.F(ref Air); x.F(ref Water); x.F(ref Power); x.F(ref ShockCd); x.F(ref FlareCd); x.F(ref Wind); x.F(ref WindHeat);
            x.B(ref Lamp); x.B(ref Cabin); x.Y(ref Fuses); x.F(ref Overload); x.F(ref Stun); x.F(ref Tune); x.F(ref MaxHull); for (int i = 0; i < LeakCount; i++) { x.F(ref Leaks[i]); x.Y(ref Scars[i]); } x.F(ref Snag); x.V(ref FlarePos); x.F(ref FlareLife);
            x.Y(ref Done); x.B(ref AtSite); x.B(ref InFrame); x.F(ref Job); x.F(ref Heat); x.F(ref Jam); x.F(ref Coolant); x.F(ref Plunge); x.I(ref PhotoId); x.I(ref PhotoOmen);
            C[0].Sync(x); C[1].Sync(x);
            x.V(ref FoePos); x.V(ref FoeDir); x.F(ref Danger); x.F(ref Ward); x.I(ref FoeN); x.B(ref FoeLit);
            x.I(ref Mistakes); x.I(ref Dives); x.I(ref Faced); x.I(ref Slaps); x.I(ref Scares);
        }
    }
}
