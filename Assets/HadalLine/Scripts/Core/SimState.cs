using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HadalLine
{
    public enum Phase : byte { Lobby, Descent, Dive, Ascent, Ended }
    public enum Role : byte { Pilot, Operator }
    public enum ListenerMode : byte { Roam, Investigate, Stalk, PassBy, Charge, Retreat }
    public enum DrownedMode : byte { Dormant, Hunting, Attached }
    public enum SiteKind : byte { Specimen, Core, Relay, BlackBox }
    public enum EndReason : byte { None, Recovered, Aborted, Imploded, Flooded, Suffocated, OperatorTaken }
    public enum Breaker : byte { Lamp, Drive, Pump, Comms }

    public enum Cmd : byte
    {
        // pilot
        ToggleLamp, ToggleEngine, TogglePump, ToggleDrill, ResetBreaker, Flash, Key, Grab, Ballast,
        // operator
        Ping, Decoy, Pulse, Classify, ShipBreaker,
        // both
        Chat
    }

    public enum Ev : byte
    {
        Ping, Collide, Hit, Roar, Moan, Knock, LeakBurst, LeakSealed, Groan, BreakerTrip, Click, Flash, Photo,
        TaskDone, Wrong, Grab, GrabFail, DrillJam, Pulse, PulseKill, Snag, Snap, ShipPowerOut, ShipPowerOn,
        ClimberStart, ClimberThump, Chat, Mimic, BallastArmed, BallastDrop, PhaseChange, DecoyDrop, Repelled, Stalked, Ended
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

    /// <summary>Continuous controls held by the pilot. Sent many times a second.</summary>
    public struct PilotInput
    {
        public float Thrust, Turn, Lift, Rpm, Voice; public bool Scrub, Crank; public sbyte Weld; // Weld = leak index or -1
        public static PilotInput Idle => new PilotInput { Weld = -1 };
        public void Write(BinaryWriter w)
        {
            w.Write(Thrust); w.Write(Turn); w.Write(Lift); w.Write(Rpm); w.Write(Voice); w.Write(Scrub); w.Write(Crank); w.Write(Weld);
        }
        public static PilotInput Read(BinaryReader r) => new PilotInput
        {
            Thrust = Clean(r.ReadSingle()), Turn = Clean(r.ReadSingle()), Lift = Clean(r.ReadSingle()), Rpm = Clean(r.ReadSingle()),
            Voice = Clean(r.ReadSingle()), Scrub = r.ReadBoolean(), Crank = r.ReadBoolean(), Weld = r.ReadSByte()
        };
        internal static float Clean(float v) => float.IsNaN(v) ? 0f : Mathf.Clamp(v, -1f, 1f);
    }

    public struct OperatorInput
    {
        public float Winch, Voice;
        public void Write(BinaryWriter w) { w.Write(Winch); w.Write(Voice); }
        public static OperatorInput Read(BinaryReader r) => new OperatorInput { Winch = PilotInput.Clean(r.ReadSingle()), Voice = PilotInput.Clean(r.ReadSingle()) };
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

    public struct Drowned { public Vector3 Pos; public DrownedMode Mode; public bool Lit; }

    /// <summary>Everything both players' machines need to know. The host owns it, the guest receives copies.</summary>
    public sealed class SimState
    {
        public const int LeakCount = 6, DrownedCount = 7, SiteCount = 4;

        public Phase Phase; public EndReason End; public float Time, PhaseTime;
        // capsule
        public Vector3 Pos, Vel; public float Yaw, Pitch, Roll, YawVel, Depth, Speed;
        public float Hull = 100, O2 = 100, Co2, Battery = 100, Water, Noise, Quality = 1;
        public bool Lamp, Engine = true, Pump, Drill, BallastArmed;
        public byte Tripped; // bit per Breaker
        public float[] Leaks = new float[LeakCount];
        public int Film = 12; public float FlashCd;
        // tasks
        public byte Done; public int Docked = -1;
        public float Rpm = 300, RpmTarget = 500, DrillProgress, DrillHeat, DrillJam;
        public int CodeLen, CodeEntered;
        public int PhotoId; public Vector3 PhotoPos; public float PhotoYaw, PhotoPitch; public bool PhotoValid; public int PhotoOmen;
        // tether
        public float Paid = 20, Required = 10, Tension = .2f; public bool Snapped, Snagged;
        public float Climber = -1, PulseCd, ShipStress; public bool ShipPower = true;
        // sonar
        public int FixId; public Vector3 FixPos; public float FixAge, PingCd; public bool Echo; public Vector3 EchoPos;
        public int Decoys = 3; public Vector3 DecoyPos; public float DecoyTime;
        // things that live down here
        public Vector3 ListenerPos, ListenerDir = Vector3.forward; public ListenerMode Listener; public float Interest;
        public Drowned[] Crew = new Drowned[DrownedCount];
        public float Ascent;
        public int Strikes, PhotosTaken;

        public bool IsDone(int site) => (Done & (1 << site)) != 0;
        public bool AllDone => Done == (1 << SiteCount) - 1;
        public int DoneCount { get { int n = 0; for (int i = 0; i < SiteCount; i++) if (IsDone(i)) n++; return n; } }
        public bool IsTripped(Breaker b) => (Tripped & (1 << (int)b)) != 0;
        public bool LampLit => Lamp && Battery > 0 && !IsTripped(Breaker.Lamp);
        public bool EngineLive => Engine && Battery > 0 && !IsTripped(Breaker.Drive);
        public bool PumpLive => Pump && Battery > 0 && !IsTripped(Breaker.Pump);
        public float Slack => Paid - Required;
        public int Heading => (Mathf.RoundToInt(Yaw) % 360 + 360) % 360;
        public int AttachedCount { get { int n = 0; foreach (var d in Crew) if (d.Mode == DrownedMode.Attached) n++; return n; } }

        public void Sync(Wire x)
        {
            byte ph = (byte)Phase, en = (byte)End, li = (byte)Listener;
            x.Y(ref ph); x.Y(ref en); x.Y(ref li); Phase = (Phase)ph; End = (EndReason)en; Listener = (ListenerMode)li;
            x.F(ref Time); x.F(ref PhaseTime);
            x.V(ref Pos); x.V(ref Vel); x.F(ref Yaw); x.F(ref Pitch); x.F(ref Roll); x.F(ref YawVel); x.F(ref Depth); x.F(ref Speed);
            x.F(ref Hull); x.F(ref O2); x.F(ref Co2); x.F(ref Battery); x.F(ref Water); x.F(ref Noise); x.F(ref Quality);
            x.B(ref Lamp); x.B(ref Engine); x.B(ref Pump); x.B(ref Drill); x.B(ref BallastArmed); x.Y(ref Tripped);
            for (int i = 0; i < LeakCount; i++) x.F(ref Leaks[i]);
            x.I(ref Film); x.F(ref FlashCd); x.Y(ref Done); x.I(ref Docked);
            x.F(ref Rpm); x.F(ref RpmTarget); x.F(ref DrillProgress); x.F(ref DrillHeat); x.F(ref DrillJam);
            x.I(ref CodeLen); x.I(ref CodeEntered);
            x.I(ref PhotoId); x.V(ref PhotoPos); x.F(ref PhotoYaw); x.F(ref PhotoPitch); x.B(ref PhotoValid); x.I(ref PhotoOmen);
            x.F(ref Paid); x.F(ref Required); x.F(ref Tension); x.B(ref Snapped); x.B(ref Snagged);
            x.F(ref Climber); x.F(ref PulseCd); x.F(ref ShipStress); x.B(ref ShipPower);
            x.I(ref FixId); x.V(ref FixPos); x.F(ref FixAge); x.F(ref PingCd); x.B(ref Echo); x.V(ref EchoPos);
            x.I(ref Decoys); x.V(ref DecoyPos); x.F(ref DecoyTime);
            x.V(ref ListenerPos); x.V(ref ListenerDir); x.F(ref Interest);
            for (int i = 0; i < DrownedCount; i++)
            {
                byte m = (byte)Crew[i].Mode; x.Y(ref m); Crew[i].Mode = (DrownedMode)m;
                x.V(ref Crew[i].Pos); x.B(ref Crew[i].Lit);
            }
            x.F(ref Ascent); x.I(ref Strikes); x.I(ref PhotosTaken);
        }
    }
}
