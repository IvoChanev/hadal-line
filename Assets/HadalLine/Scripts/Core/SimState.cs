using System.IO;
using UnityEngine;

namespace HadalLine
{
    public enum Phase : byte { Lobby, Descent, Dive, Ascent, Ended }
    public enum Role : byte { Pilot, Engineer }
    public enum SharkMode : byte { Away, Circle, Turn, Charge, Flee }
    public enum SquidMode : byte { Away, Approach, Watch, Grab, Leave }
    public enum SuitMode : byte { Away, Walk, Cling, Hold, Fall } // Cling = on the hatch, Hold = has the diver
    public enum SiteKind : byte { Specimen, Core, Relay, BlackBox }
    public enum EndReason : byte { None, Recovered, Imploded, Flooded, Suffocated, DiverLost }
    public enum Fuse : byte { Lamp, Drive, Shock }

    public enum Cmd : byte
    {
        Lamp, Shock,                    // pilot
        Cabin, Torch, Fuse, Key, Photo, // engineer
        Chat                            // both
    }

    public enum Ev : byte
    {
        Click, Collide, LeakBurst, LeakSealed, Groan, FuseBlown, Shock, Photo, TaskDone, Wrong, DrillJam, HatchOpen, HatchShut,
        DiverHurt, DiverDown, SharkSeen, SharkCharge, SharkHurt, SharkBite, SquidSeen, SquidWatch, SquidGrab, SquidLeave,
        SuitSeen, SuitStep, SuitCling, SuitForce, SuitFall, SuitIn, SuitGrab, Weights, PhaseChange, Chat, Mimic, Ended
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

    /// <summary>What the pilot is holding down right now. Sent many times a second.</summary>
    public struct PilotInput
    {
        public float Thrust, Turn, Lift, LookYaw, LookPitch; public bool Use, Reel;
        public void Write(BinaryWriter w) { w.Write(Thrust); w.Write(Turn); w.Write(Lift); w.Write(LookYaw); w.Write(LookPitch); w.Write(Use); w.Write(Reel); }
        public static PilotInput Read(BinaryReader r) => new PilotInput
        {
            Thrust = Clean(r.ReadSingle()), Turn = Clean(r.ReadSingle()), Lift = Clean(r.ReadSingle()),
            LookYaw = Angle(r.ReadSingle()), LookPitch = Angle(r.ReadSingle()), Use = r.ReadBoolean(), Reel = r.ReadBoolean()
        };
        public bool Still => Mathf.Abs(Thrust) < .1f && Mathf.Abs(Turn) < .1f && Mathf.Abs(Lift) < .1f;
        internal static float Clean(float v) => float.IsNaN(v) ? 0f : Mathf.Clamp(v, -1f, 1f);
        internal static float Angle(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Repeat(v + 180f, 360f) - 180f;
    }

    /// <summary>What the engineer is holding down. X, Y, Z swim when outside; the look angles aim the torch and the welder.</summary>
    public struct EngineerInput
    {
        public float X, Y, Z, LookYaw, LookPitch; public bool Use, Pump, Hatch, Weld;
        public void Write(BinaryWriter w) { w.Write(X); w.Write(Y); w.Write(Z); w.Write(LookYaw); w.Write(LookPitch); w.Write(Use); w.Write(Pump); w.Write(Hatch); w.Write(Weld); }
        public static EngineerInput Read(BinaryReader r) => new EngineerInput
        {
            X = PilotInput.Clean(r.ReadSingle()), Y = PilotInput.Clean(r.ReadSingle()), Z = PilotInput.Clean(r.ReadSingle()),
            LookYaw = PilotInput.Angle(r.ReadSingle()), LookPitch = PilotInput.Angle(r.ReadSingle()),
            Use = r.ReadBoolean(), Pump = r.ReadBoolean(), Hatch = r.ReadBoolean(), Weld = r.ReadBoolean()
        };
        public Quaternion Look => Quaternion.Euler(LookPitch, LookYaw, 0);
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

    /// <summary>Everything both players' machines need to know. The host owns it, the guest receives copies.</summary>
    public sealed class SimState
    {
        public const int LeakCount = 6, SiteCount = 4;
        /// <summary>Where the hull can crack, seen from the middle of the ball. The same spots leak inside and get welded outside.</summary>
        public static readonly Vector3[] LeakDir =
        {
            new Vector3(-.62f, .42f, .60f).normalized, new Vector3(.70f, .45f, .50f).normalized, new Vector3(-.96f, .10f, -.20f).normalized,
            new Vector3(.93f, .05f, -.32f).normalized, new Vector3(.52f, -.12f, -.82f).normalized, new Vector3(-.25f, .95f, .22f).normalized
        };
        public static readonly Vector3 HatchDir = new Vector3(0, .848f, -.53f).normalized;

        public Phase Phase; public EndReason End; public float Time, PhaseTime;
        // the ball
        public Vector3 Pos, Vel; public float Yaw, Pitch, Roll, YawVel, Depth, Speed;
        public float Hull = 100, Air = 100, Water, Power = 100, ShockCd;
        public bool Lamp = true, Cabin = true, Torch = true;
        public byte Blown; // bit per Fuse
        public float[] Leaks = new float[LeakCount];
        // jobs
        public byte Done; public bool AtSite, InFrame;
        public float DrillProgress, DrillHeat, DrillJam, Weights;
        public int CodeLen, CodeEntered;
        public int PhotoId, PhotoOmen; public Vector3 PhotoPos; public float PhotoYaw, PhotoPitch;
        // whoever is outside
        public bool Out, Welding; public Vector3 DiverPos, DiverVel; public float DiverAir = 100, HatchWork;
        // the three of them
        public SharkMode Shark; public Vector3 SharkPos, SharkDir = Vector3.forward; public int SharkNeed;
        public SquidMode Squid; public Vector3 SquidPos, SquidDir = Vector3.forward; public float Calm, Anger;
        public SuitMode Suit; public Vector3 SuitPos; public bool SuitLit; public float Force, Grip;
        public float Ascent; public int Mistakes, Dives, Faced;

        public bool IsDone(int site) => (Done & (1 << site)) != 0;
        public bool AllDone => Done == (1 << SiteCount) - 1;
        public int DoneCount { get { int n = 0; for (int i = 0; i < SiteCount; i++) if (IsDone(i)) n++; return n; } }
        public bool IsBlown(Fuse f) => (Blown & (1 << (int)f)) != 0;
        public bool LampLit => Lamp && Power > 0 && !IsBlown(Fuse.Lamp);
        public bool CabinLit => Cabin && Power > 0;
        public bool TorchLit => Out && Torch && DiverAir > 0;
        public bool AnyLight => LampLit || CabinLit || TorchLit;
        public bool DriveLive => Power > 0 && !IsBlown(Fuse.Drive);
        public int LeakTotal { get { int n = 0; foreach (var l in Leaks) if (l > 0) n++; return n; } }
        public Quaternion Rot => Quaternion.Euler(Pitch, Yaw, Roll);
        public Vector3 HatchPos => Pos + Rot * HatchDir * 2.55f;
        public Vector3 LeakPos(int i) => Pos + Rot * LeakDir[i] * 1.7f;
        public float SharkRange => (SharkPos - Pos).magnitude;
        public int Heading => (Mathf.RoundToInt(Yaw) % 360 + 360) % 360;

        public void Sync(Wire x)
        {
            byte ph = (byte)Phase, en = (byte)End, sh = (byte)Shark, sq = (byte)Squid, su = (byte)Suit;
            x.Y(ref ph); x.Y(ref en); x.Y(ref sh); x.Y(ref sq); x.Y(ref su); Phase = (Phase)ph; End = (EndReason)en; Shark = (SharkMode)sh; Squid = (SquidMode)sq; Suit = (SuitMode)su;
            x.F(ref Time); x.F(ref PhaseTime);
            x.V(ref Pos); x.V(ref Vel); x.F(ref Yaw); x.F(ref Pitch); x.F(ref Roll); x.F(ref YawVel); x.F(ref Depth); x.F(ref Speed);
            x.F(ref Hull); x.F(ref Air); x.F(ref Water); x.F(ref Power); x.F(ref ShockCd);
            x.B(ref Lamp); x.B(ref Cabin); x.B(ref Torch); x.Y(ref Blown); for (int i = 0; i < LeakCount; i++) x.F(ref Leaks[i]);
            x.Y(ref Done); x.B(ref AtSite); x.B(ref InFrame); x.F(ref DrillProgress); x.F(ref DrillHeat); x.F(ref DrillJam); x.F(ref Weights); x.I(ref CodeLen); x.I(ref CodeEntered);
            x.I(ref PhotoId); x.I(ref PhotoOmen); x.V(ref PhotoPos); x.F(ref PhotoYaw); x.F(ref PhotoPitch);
            x.B(ref Out); x.B(ref Welding); x.V(ref DiverPos); x.V(ref DiverVel); x.F(ref DiverAir); x.F(ref HatchWork);
            x.V(ref SharkPos); x.V(ref SharkDir); x.I(ref SharkNeed); x.V(ref SquidPos); x.V(ref SquidDir); x.F(ref Calm); x.F(ref Anger);
            x.V(ref SuitPos); x.B(ref SuitLit); x.F(ref Force); x.F(ref Grip);
            x.F(ref Ascent); x.I(ref Mistakes); x.I(ref Dives); x.I(ref Faced);
        }
    }
}
