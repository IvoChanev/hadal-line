using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public sealed class AudioDirector
    {
        readonly Game g; readonly GameObject go; readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>(); readonly List<AudioSource> pool = new List<AudioSource>(); int next; float boxCd, dripCd;
        public AudioDirector(Game game)
        {
            g = game; go = new GameObject("Audio"); go.transform.SetParent(g.transform, false); Synth.Warm(); for (int i = 0; i < 20; i++) { var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0; pool.Add(a); }
        }
        void Loop(string n, float vol, float pitch = 1, float pan = 0, float speed = 4)
        {
            if (!loops.TryGetValue(n, out var a)) { if (vol < .005f) return; a = go.AddComponent<AudioSource>(); a.clip = Synth.Get(n); a.loop = true; a.volume = 0; a.spatialBlend = 0; loops[n] = a; }
            a.volume = Mathf.MoveTowards(a.volume, Mathf.Clamp01(vol), Time.unscaledDeltaTime * speed); a.pitch = pitch; a.panStereo = pan; if (a.volume > .001f && !a.isPlaying) a.Play(); else if (a.volume <= .001f && a.isPlaying) a.Stop();
        }
        public void One(string n, float vol = 1, float pitch = 1, float pan = 0) { if (vol < .01f) return; var a = pool[next = (next + 1) % pool.Count]; a.clip = Synth.Get(n); a.volume = Mathf.Clamp01(vol); a.pitch = pitch; a.panStereo = Mathf.Clamp(pan, -1, 1); a.Play(); }
        public void Thunder() { if (g.ActiveRole == Role.Operator) One("thunder", Random.Range(.25f, .6f), Random.Range(.8f, 1.1f), Random.Range(-.6f, .6f)); }
        public void Silence() { foreach (var a in loops.Values) { a.Stop(); a.volume = 0; } foreach (var a in pool) a.Stop(); }

        float Pan(Vector3 at) { var c = g.Rig.Cam.transform; var d = at - c.position; return d.sqrMagnitude < .01f ? 0 : Mathf.Clamp(Vector3.Dot(d.normalized, c.right), -1, 1) * .85f; }

        public void Menu() { Loop("deep", .5f); Loop("drag", .12f, .7f, .3f); }

        public void Tick(SimState s, bool playing)
        {
            bool pilot = g.ActiveRole == Role.Pilot; bool alive = playing && s.Phase != Phase.Ended; float p = alive && pilot ? 1 : 0, o = alive && !pilot ? 1 : 0; var pi = g.LastPilotInput; float ld = (s.ListenerPos - s.Pos).magnitude;
            // capsule
            float th = s.EngineLive ? Mathf.Max(Mathf.Abs(pi.Thrust), Mathf.Abs(pi.Turn) * .5f, Mathf.Abs(pi.Lift) * .6f) : 0; Loop("engine", p * (s.EngineLive ? .07f + th * .42f : 0), .7f + th * .5f, 0, 2); Loop("deep", p * .42f + (playing ? 0 : .3f)); Loop("pump", p * (s.PumpLive ? .4f : 0)); Loop("drill", p * (s.Drill && s.DrillJam <= 0 && s.Battery > 0 ? .5f : 0), .5f + s.Rpm / 900f);
            Loop("scrub", p * (pi.Scrub || pi.Crank ? .4f : 0), pi.Crank ? 1.3f : 1, pi.Crank ? .5f : -.5f, 9); Loop("weld", p * (pi.Weld >= 0 ? .4f : 0), 1, 0, 9); float leak = 0; foreach (var l in s.Leaks) leak += l; Loop("leakloop", p * Mathf.Clamp01(leak * .3f)); Loop("breath", p * (.10f + g.Breath * .5f), .8f + g.Breath * .55f); Loop("heart", p * Mathf.Clamp01(g.Breath * 1.4f - .6f), .9f + g.Breath * .6f);
            Loop("alarm", p * (s.Hull < 35 || s.O2 < 15 || s.Co2 > 65 || s.Water > 45 ? .16f : 0)); Loop("listenerloop", p * Mathf.Pow(Mathf.Clamp01(1 - ld / 75f), 1.5f) * .7f, .8f, Pan(s.ListenerPos), 1); Loop("drag", p * Mathf.Clamp01(s.AttachedCount * .5f) * .8f, 1, Mathf.Sin(Time.time * .5f) * .8f); Loop("static", Mathf.Max(p * (g.LineLit ? .05f + (1 - s.Quality) * .16f : 0), o * (1 - s.Quality) * .05f));
            // ship
            bool hydro = o > 0 && g.OperatorFocus == 1 && s.ShipPower && (s.Phase == Phase.Dive || s.Phase == Phase.Ascent); Loop("rain", o * (hydro ? .10f : .38f)); Loop("room", o * (s.ShipPower ? .10f : 0)); Loop("winch", o * (Mathf.Abs(g.LastOperatorInput.Winch) > .1f && s.ShipPower && !s.Snapped ? .3f : 0), g.LastOperatorInput.Winch > 0 ? 1.1f : .85f);
            float Steer(Vector3 at, float w) { float d = Mathf.DeltaAngle(g.Dial, Sim.Bearing(s.Pos, at)) / w; return Mathf.Exp(-d * d); } var core = g.World != null ? g.World.SiteOf(SiteKind.Core).Pos : Vector3.zero; var bb = g.World != null ? g.World.SiteOf(SiteKind.BlackBox).Pos : Vector3.zero; float mask = 1 - s.Noise * .75f;
            if (pilot || !hydro) { if (!pilot) Loop("listenerloop", 0); Loop("vent", 0); } else { Loop("listenerloop", Steer(s.ListenerPos, 26) * Mathf.Clamp01(1.25f - ld / 260f) * mask); Loop("vent", Steer(core, 18) * Mathf.Clamp01(1 - (core - s.Pos).magnitude / 330f) * .6f * mask); Loop("engine", s.Noise * .5f, .8f); Loop("static", .05f); if ((boxCd -= Time.deltaTime) < 0) { boxCd = 1.6f; if (!s.IsDone(g.World.IndexOf(SiteKind.BlackBox))) One("box", Steer(bb, 16) * Mathf.Clamp01(1.15f - (bb - s.Pos).magnitude / 420f) * mask); } }
            if (p > 0 && (dripCd -= Time.deltaTime) < 0) { dripCd = Random.Range(2f, 9f); One("box", .05f, Random.Range(.3f, .5f), Random.Range(-.9f, .9f)); if (s.Co2 > 60 && Random.value < .4f) One("whisper", .4f, Random.Range(.8f, 1.1f), Random.Range(-1f, 1f)); }
        }

        public void OnEvent(GameEvent e)
        {
            bool pilot = g.ActiveRole == Role.Pilot; float pan = pilot ? Pan(e.Pos) : 0, rnd = Random.Range(.94f, 1.06f), v = pilot ? 1 : 0;
            switch (e.Type)
            {
                case Ev.Ping: One("ping", pilot ? .75f : .45f, pilot ? .8f : 1); if (!pilot && g.S.Echo) One("echo", .5f); break;
                case Ev.Collide: One("collide", v * Mathf.Clamp01(.4f + e.A * .2f), rnd); break; case Ev.Hit: One("hit", pilot ? 1 : .2f); break; case Ev.Roar: One("roar", pilot ? 1 : .3f, rnd * .9f, pan); break;
                case Ev.Moan: One("moan", v * Mathf.Clamp01(.75f - e.A / 420f), rnd * .85f, pan); break; case Ev.Knock: One("knock", v * .95f, rnd, Random.Range(-.8f, .8f)); break; case Ev.LeakBurst: One("burst", v * .9f, rnd); break; case Ev.LeakSealed: One("click", v * .8f, .6f); break;
                case Ev.Groan: One("groan" + Random.Range(0, 3), v * .75f, Random.Range(.7f, 1), Random.Range(-.7f, .7f)); break; case Ev.BreakerTrip: One("trip", v * .8f, 1, -.5f); break; case Ev.Click: One("click", v * .5f, rnd); break; case Ev.Flash: One("flash", v * .8f); break; case Ev.Photo: if (!pilot) One("telex", .5f); break;
                case Ev.TaskDone: One("done", .55f); break; case Ev.Wrong: One("wrong", .5f); break; case Ev.Grab: One("grab", v * .8f); break; case Ev.GrabFail: One("click", v * .5f, .5f); break; case Ev.DrillJam: One("jam", v); break; case Ev.Pulse: One("pulse", pilot ? .9f : .6f); break; case Ev.PulseKill: One("roar", pilot ? .35f : .2f, 2.1f); break;
                case Ev.Snag: One("groan0", .6f); break; case Ev.Snap: One("snap", .9f); break; case Ev.ShipPowerOut: One("powerdown", pilot ? 0 : .8f); break; case Ev.ShipPowerOn: One("powerup", pilot ? 0 : .7f); break; case Ev.ClimberStart: One("groan1", pilot ? 0 : .5f, .6f); break; case Ev.ClimberThump: One("thump", pilot ? 0 : .15f + e.A * .8f, rnd); break;
                case Ev.BallastArmed: One("click", v, .5f); break; case Ev.BallastDrop: One("ballast", pilot ? 1 : .4f); break; case Ev.DecoyDrop: One("decoy", pilot ? .15f : .5f); break; case Ev.Repelled: One("roar", pilot ? .9f : .2f, 1.35f, pan); break; case Ev.Stalked: One("moan", v * .8f, .55f, pan); break; case Ev.Ended: One(e.B == (int)EndReason.Recovered || e.B == (int)EndReason.Aborted ? "powerup" : "sting", 1); if (e.B == (int)EndReason.Imploded) One("hit", 1, .7f); break;
            }
        }
    }
}
