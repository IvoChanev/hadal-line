using UnityEngine;

namespace HadalLine
{
    /// <summary>Two scripted players. They use the same inputs people do, so a dive they can finish is a dive people can finish.</summary>
    public sealed class Bots
    {
        readonly SimState s; readonly WorldGen w; readonly System.Action<Role, Cmd, int> act; readonly float skill; readonly Navigator nav;
        float pilotCd, engCd, stuck, backOff, typed; Vector3 lastPos; readonly int[] seen = new int[2]; readonly float[] notice = new float[2]; int me; bool cool, pumping;

        public Bots(Sim sim, float skill = 1f) : this(sim.S, sim.W, (r, c, a) => sim.Command(r, c, a), skill) { }
        /// <summary>Works on a guest too: it only reads the replicated state and sends ordinary commands.</summary>
        public Bots(SimState state, WorldGen world, System.Action<Role, Cmd, int> command, float skill = 1f) { s = state; w = world; act = command; this.skill = skill; nav = new Navigator(world); }

        bool Ready(ref float cd, float next) { if (cd > 0) return false; cd = next / skill; return true; }
        bool SquidHere => s.Squid == SquidMode.Watch || s.Squid == SquidMode.Grab || s.Squid == SquidMode.Approach && (s.SquidPos - s.Pos).magnitude < 45;
        /// <summary>Seconds since the current trouble started: nobody reacts at once.</summary>
        void Watch(int who, float dt) { me = who; int now = (int)s.Shark * 100 + (SquidHere ? 10 : 0) + (int)s.Suit; if (now != seen[me]) { seen[me] = now; notice[me] = 0; } notice[me] += dt; }
        bool Awake => notice[me] > 1.6f / skill;

        public PilotInput Pilot(float dt)
        {
            var p = new PilotInput(); pilotCd -= dt; Watch(0, dt); if (s.Phase == Phase.Descent) return p;
            if (SquidHere && Awake) { if (s.Lamp && Ready(ref pilotCd, .6f)) act(Role.Pilot, Cmd.Lamp, 0); return p; }
            if (!SquidHere && !s.Lamp && Ready(ref pilotCd, .6f)) act(Role.Pilot, Cmd.Lamp, 0);
            // told the distance out loud, so a little late
            if (s.Shark == SharkMode.Charge && s.SharkRange < 17.5f - 3.3f * (1 / skill - 1) && s.ShockCd <= 0 && Ready(ref pilotCd, 1)) act(Role.Pilot, Cmd.Shock, 0);
            if (s.Phase == Phase.Ascent) return p;
            if (s.Out) { p.Reel = s.DiverAir < 22 || s.Suit == SuitMode.Hold || s.Shark == SharkMode.Turn || s.Shark == SharkMode.Charge; return p; }
            if (s.Suit == SuitMode.Cling && Awake) { p.Turn = 1; return p; }
            if (s.Suit == SuitMode.Walk && Awake) { p.Turn = Mathf.Clamp(Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, s.SuitPos)) / 22f, -1, 1); return p; }
            int j = w.Current(s); if (j < 0) { p.Use = true; return p; }
            if (s.LeakTotal > 0 && s.Water < 85 && s.Shark == SharkMode.Away) { p.Thrust = Mathf.Clamp(-s.Speed, -1, 1); return p; }

            var site = w.Sites[j]; nav.Tick(s.Pos, j); var aim = nav.Aim; float left = nav.Distance; var here = new Vector2(s.Pos.x, s.Pos.z); float err = Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, new Vector3(aim.x, 0, aim.y))), stop = WorldGen.Reach(site.Kind) - 3.5f; p.Turn = Mathf.Clamp(err / 22f, -1, 1);
            if (left > stop) p.Thrust = Mathf.Abs(err) < 26 ? Mathf.Clamp((left - stop) * .12f + .2f, 0, .9f) : 0; else p.Thrust = Mathf.Clamp(-s.Speed, -1, 1);
            var ahead = here + (aim - here).normalized * 7; float cruise = Mathf.Max(w.Height(ahead.x, ahead.y), w.Height(s.Pos.x, s.Pos.z), -30) + 6; p.Lift = Mathf.Clamp((cruise - s.Pos.y) * .4f - s.Vel.y * .4f, -1, 1); if (Mathf.Abs(p.Lift) < .15f) p.Lift = 0;
            if (backOff > 0) { backOff -= dt; p.Thrust = -.8f; p.Lift = 1; } stuck = (s.Pos - lastPos).magnitude < .01f && left > stop ? stuck + dt : 0; lastPos = s.Pos; if (stuck > 5) { stuck = 0; backOff = 2.5f; }
            return p;
        }

        public EngineerInput Engineer(float dt)
        {
            var o = new EngineerInput(); engCd -= dt; Watch(1, dt); if (s.Phase == Phase.Descent) return o; if (s.Phase == Phase.Ascent) { Fuses(); o.Pump = s.Water > 5; return o; }
            if (SquidHere && Awake) { if (s.Cabin && Ready(ref engCd, .7f)) act(Role.Engineer, Cmd.Cabin, 0); if (s.TorchLit && Ready(ref engCd, .7f)) act(Role.Engineer, Cmd.Torch, 0); if (!s.Out) return o; }
            else if (!SquidHere) { if (!s.Cabin && Ready(ref engCd, .7f)) act(Role.Engineer, Cmd.Cabin, 0); if (!s.Torch && Ready(ref engCd, .7f)) act(Role.Engineer, Cmd.Torch, 0); }
            if (s.Out) return Swim();
            Fuses(); if (s.Suit == SuitMode.Cling) { o.Hatch = Awake; return o; }
            int j = w.Current(s); bool safe = s.Shark == SharkMode.Away && s.Squid == SquidMode.Away && s.Suit != SuitMode.Walk;
            if (j < 0) { o.Use = true; if (s.LeakTotal == 0) return o; }
            if (s.Water > 80) pumping = true; else if (s.Water < 70) pumping = false; if (pumping || !safe && s.Water > 20 || s.LeakTotal == 0 && s.Water > 12) o.Pump = true;
            else if (s.LeakTotal > 0 && safe && s.Vel.magnitude < 1.5f) o.Hatch = true;
            else if (s.AtSite && j >= 0) switch (w.Sites[j].Kind)
                {
                    case SiteKind.Specimen: if (s.InFrame && Ready(ref engCd, 1.5f)) act(Role.Engineer, Cmd.Photo, 0); break;
                    case SiteKind.Core: if (s.DrillHeat > .8f) cool = true; else if (s.DrillHeat < .15f) cool = false; o.Use = !cool; break;
                    case SiteKind.Relay: if ((typed += dt) > 1.1f / skill) { typed = 0; int div = 1; for (int i = s.CodeLen + 1; i < WorldGen.CodeLength; i++) div *= 10; act(Role.Engineer, Cmd.Key, w.Code / div % 10); } break;
                    case SiteKind.BlackBox: o.Hatch = safe && s.Vel.magnitude < 1.2f; break;
                }
            return o;
        }
        void Fuses() { for (int i = 0; i < 3; i++) if (s.IsBlown((Fuse)i) && Ready(ref engCd, 2.2f)) act(Role.Engineer, Cmd.Fuse, i); }

        EngineerInput Swim()
        {
            var o = new EngineerInput(); int leak = -1; float bd = 1e9f; for (int i = 0; i < SimState.LeakCount; i++) if (s.Leaks[i] > 0) { float d = (s.LeakPos(i) - s.DiverPos).magnitude; if (d < bd) { bd = d; leak = i; } }
            int j = w.Current(s); bool box = j >= 0 && w.Sites[j].Kind == SiteKind.BlackBox && s.AtSite, home = s.DiverAir < 30 || s.Shark != SharkMode.Away || leak < 0 && !box; Vector3 goal, look;
            if (s.Suit == SuitMode.Hold) { o.Weld = true; return o; }
            if (s.Suit == SuitMode.Walk && (s.SuitPos - s.DiverPos).magnitude < 15 && Awake) { Face(ref o, s.SuitPos + Vector3.up - s.DiverPos); o.Weld = (s.SuitPos - s.DiverPos).magnitude < 3; return o; }
            if (home) { goal = s.HatchPos; look = goal; o.Use = (goal - s.DiverPos).magnitude < 1.9f; } else if (leak >= 0) { goal = s.Pos + s.Rot * SimState.LeakDir[leak] * 3; look = s.LeakPos(leak); o.Weld = bd < 2.2f; } else { goal = w.Sites[j].Pos + Vector3.up; look = goal; o.Use = (w.Sites[j].Pos - s.DiverPos).magnitude < 2.6f; }
            Vector3 a = s.DiverPos - s.Pos, b = goal - s.Pos; var way = goal - s.DiverPos; // round the hull, not through it
            if (Vector3.Angle(a, b) > 50 && a.magnitude < 6) way = Vector3.RotateTowards(a.normalized, b.normalized, .7f, 0) * 3.2f - a; else if (b.magnitude > 6 && Vector3.Dot(-a, way.normalized) > 0 && Vector3.Cross(way.normalized, a).magnitude < 2.3f) way = Vector3.ProjectOnPlane(way, a.normalized) + a.normalized * .5f;
            Face(ref o, look - s.DiverPos); var local = Quaternion.Inverse(o.Look) * Vector3.ClampMagnitude(way, 1); o.X = local.x; o.Z = local.z; o.Y = (o.Look * new Vector3(0, local.y, 0)).y; return o;
        }
        static void Face(ref EngineerInput o, Vector3 d) { if (d.sqrMagnitude < .001f) d = Vector3.forward; d.Normalize(); o.LookYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; o.LookPitch = -Mathf.Asin(d.y) * Mathf.Rad2Deg; }
    }
}
