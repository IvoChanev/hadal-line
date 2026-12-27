using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Two scripted players. They use the same inputs people do, so a dive they can finish is a dive people can finish.</summary>
    public sealed class Bots
    {
        readonly SimState s; readonly WorldGen w; readonly System.Action<Role, Cmd, int, float, float> act;
        List<Vector2> route; int wp, target = -1; float think, actCd, settle, stuck; Vector3 lastPos; int lastPhoto; float backOff;
        public float Skill = 1f;

        public Bots(Sim sim, float skill = 1f) : this(sim.S, sim.W, (r, c, a, x, z) => sim.Command(r, c, a, x, z), skill) { }
        /// <summary>Works on a guest too: it only reads the replicated state and sends ordinary commands.</summary>
        public Bots(SimState state, WorldGen world, System.Action<Role, Cmd, int, float, float> command, float skill = 1f)
        {
            s = state; w = world; act = command; Skill = skill; lastPhoto = 0;
        }
        void Do(Role r, Cmd c, int a = 0, float x = 0, float z = 0) => act(r, c, a, x, z);

        static float YawErr(float yaw, float want) => Mathf.DeltaAngle(yaw, want);

        public PilotInput Pilot(float dt)
        {
            var p = PilotInput.Idle; actCd -= dt;
            if (s.Phase == Phase.Descent) return p;
            for (int i = 0; i < 4; i++) if (s.IsTripped((Breaker)i) && Act()) Do(Role.Pilot, Cmd.ResetBreaker, i);
            if (!s.Lamp && Act()) Do(Role.Pilot, Cmd.ToggleLamp);
            bool hush = s.Phase == Phase.Dive && (s.Listener == ListenerMode.Stalk || s.Listener == ListenerMode.PassBy);
            if (!hush) for (int i = 0; i < s.Leaks.Length; i++) if (s.Leaks[i] > 0) { p.Weld = (sbyte)i; break; }
            if (p.Weld < 0) { if (s.Co2 > 42 || (scrubbing && s.Co2 > 5)) p.Scrub = scrubbing = true; else { scrubbing = false; if (s.Battery < 25 && !hush) p.Crank = true; } }
            bool wantPump = s.Water > (s.Pump ? 1 : 14) && !hush; if (wantPump != s.Pump && Act()) Do(Role.Pilot, Cmd.TogglePump);

            if (s.Listener == ListenerMode.Charge)
            {
                float e = YawErr(s.Yaw, Sim.Bearing(s.Pos, s.ListenerPos)); p.Turn = Mathf.Clamp(e / 25f, -1, 1);
                float d = (s.ListenerPos - s.Pos).magnitude; if (Mathf.Abs(e) < 30 && d < 30 && s.FlashCd <= 0 && Act()) Do(Role.Pilot, Cmd.Flash);
                return p;
            }
            if (s.Phase != Phase.Dive) return p;
            if (hush) { if (s.Drill && Act()) Do(Role.Pilot, Cmd.ToggleDrill); return p; }

            if (s.AllDone) { if (Act()) Do(Role.Pilot, Cmd.Ballast); return p; }
            if (target < 0 || s.IsDone(target)) PickTarget();
            var site = w.Sites[target]; var goal = site.Pos; Vector2 me = new Vector2(s.Pos.x, s.Pos.z), g = new Vector2(goal.x, goal.z);
            float range = (g - me).magnitude, stop = site.Kind == SiteKind.Specimen ? 17f : site.Kind == SiteKind.BlackBox ? 5f : 9f;

            Vector2 aim = g;
            if (range > 30 && route != null)
            {
                while (wp < route.Count - 1 && (route[wp] - me).magnitude < 7) wp++;
                aim = route[Mathf.Min(wp, route.Count - 1)];
            }
            float want = Sim.Bearing(s.Pos, new Vector3(aim.x, 0, aim.y)), err = YawErr(s.Yaw, want);
            p.Turn = Mathf.Clamp(err / 22f, -1, 1);
            float cruise = w.Height(s.Pos.x, s.Pos.z); var ahead = me + (aim - me).normalized * 6; cruise = Mathf.Max(cruise, w.Height(ahead.x, ahead.y)); cruise = Mathf.Max(cruise, -30) + 6.5f;
            p.Lift = Mathf.Clamp((cruise - s.Pos.y) * .5f - s.Vel.y * .4f, -1, 1);
            if (range > stop) p.Thrust = Mathf.Abs(err) < 24 ? Mathf.Clamp(Mathf.Min((range - stop) * .16f + .25f, .85f), 0, 1) : 0; else p.Thrust = Mathf.Clamp(-s.Speed, -1, 1);
            if (backOff > 0) { backOff -= dt; p.Thrust = -.8f; p.Lift = 1; }
            stuck = (s.Pos - lastPos).magnitude < .01f && range > stop ? stuck + dt : 0; lastPos = s.Pos; if (stuck > 5) { stuck = 0; backOff = 2.5f; route = w.Route(me, site.Node); wp = 0; }

            if (range <= stop + 3 && Mathf.Abs(s.Speed) < .9f)
            {
                if (site.Kind == SiteKind.Specimen && Mathf.Abs(err) < 10 && !s.PhotoValid && s.FlashCd <= 0 && s.Film > 0 && Act(1.5f)) Do(Role.Pilot, Cmd.Flash);
                if (site.Kind == SiteKind.BlackBox && range < 7 && Act(1f)) Do(Role.Pilot, Cmd.Grab);
                if (site.Kind == SiteKind.Relay && Act(1.2f))
                {
                    int div = 1; for (int i = s.CodeLen + 1; i < WorldGen.CodeLength; i++) div *= 10; int digit = w.Code / div % 10; Do(Role.Pilot, Cmd.Key, digit);
                }
                if (site.Kind == SiteKind.Core)
                {
                    if (!s.Drill && s.DrillJam <= 0 && s.DrillHeat < .3f && Act()) Do(Role.Pilot, Cmd.ToggleDrill);
                    // reacts late, as if the number had to be read out loud
                    settle += dt; if (settle > 2.2f / Skill) { settle = 0; heardTarget = s.RpmTarget; }
                    p.Rpm = Mathf.Clamp((heardTarget - s.Rpm) / 40f, -1, 1);
                }
            }
            return p;
        }
        bool scrubbing; float heardTarget = 500;

        bool Act(float cd = .6f) { if (actCd > 0) return false; actCd = cd / Skill; return true; }

        void PickTarget()
        {
            float best = 1e9f; var me = new Vector2(s.Pos.x, s.Pos.z);
            for (int i = 0; i < 4; i++)
            {
                if (s.IsDone(i)) continue; var r = w.Route(me, w.Sites[i].Node); float len = 0; for (int k = 1; k < r.Count; k++) len += (r[k] - r[k - 1]).magnitude;
                if (len < best) { best = len; target = i; route = r; }
            }
            wp = 0;
        }

        float opCd, react;
        public OperatorInput Operator(float dt)
        {
            var o = new OperatorInput(); opCd -= dt; if (s.Phase == Phase.Descent) return o;
            if (s.Phase == Phase.Ascent) { o.Winch = s.Tension < .8f ? -1 : 0; if (!s.ShipPower) { react += dt; if (react > 3) { Do(Role.Operator, Cmd.ShipBreaker); react = 0; } } if (s.Climber > .2f && s.PulseCd <= 0) Do(Role.Operator, Cmd.Pulse); return o; }
            o.Winch = s.Slack < 14 ? 1 : s.Slack > 32 ? -1 : 0;
            bool trouble = !s.ShipPower || s.Climber >= 0 || s.AttachedCount > 0 || s.PhotoValid;
            react = trouble ? react + dt : 0; if (react < 3.5f / Skill) return Ping(o);
            react = 0;
            if (!s.ShipPower) Do(Role.Operator, Cmd.ShipBreaker);
            else if ((s.Climber >= 0 || s.AttachedCount > 0) && s.PulseCd <= 0) Do(Role.Operator, Cmd.Pulse);
            else if (s.PhotoValid && s.PhotoId != lastPhoto) { lastPhoto = s.PhotoId; Do(Role.Operator, Cmd.Classify, w.SpeciesIndex); }
            return Ping(o);
        }
        OperatorInput Ping(OperatorInput o)
        {
            if (opCd <= 0 && s.Listener == ListenerMode.Roam) { opCd = 28; Do(Role.Operator, Cmd.Ping); }
            if (s.Listener == ListenerMode.Stalk && s.Decoys > 0 && s.DecoyTime <= 0 && s.PhaseTime > 200) Do(Role.Operator, Cmd.Decoy, 0, s.Pos.x + 140, s.Pos.z + 60);
            return o;
        }
    }
}
