using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public sealed class AudioDirector
    {
        readonly Game g; readonly GameObject go; readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>(); readonly List<AudioSource> pool = new List<AudioSource>(); int next; float dripCd;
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
        public void Silence() { foreach (var a in loops.Values) { a.Stop(); a.volume = 0; } foreach (var a in pool) a.Stop(); }

        float Pan(Vector3 at) { var c = g.Rig.Cam.transform; var d = at - c.position; return d.sqrMagnitude < .01f ? 0 : Mathf.Clamp(Vector3.Dot(d.normalized, c.right), -1, 1) * .85f; }

        public void Menu() { Loop("deep", .5f); Loop("drag", .12f, .7f, .3f); }

        public void Tick(SimState s, bool playing)
        {
            bool alive = playing && s.Phase != Phase.Ended, outside = g.Outside; float on = alive ? 1 : 0, p = alive && !outside ? 1 : 0, o = alive && outside ? 1 : 0; var pi = g.LastPilotInput; var ei = g.LastEngineerInput; float th = s.DriveLive ? Mathf.Max(Mathf.Abs(pi.Thrust), Mathf.Abs(pi.Turn) * .5f, Mathf.Abs(pi.Lift) * .6f) : 0;
            Loop("engine", (p + o * .4f) * (s.DriveLive ? .06f + th * .40f : 0), .7f + th * .5f, 0, 2); Loop("deep", on * .42f + (playing ? 0 : .3f)); Loop("pump", p * (ei.Pump && !s.Out ? .45f : 0), 1, 0, 9); bool drill = ei.Use && !s.Out && s.AtSite && s.DrillJam <= 0 && s.DrillProgress > 0 && s.DrillProgress < 1; Loop("drill", p * (drill ? .5f : 0), .7f + s.DrillHeat * .6f, 0, 9);
            Loop("weld", s.Welding ? p * .15f + o * .45f : 0, 1, 0, 9); Loop("leakloop", p * Mathf.Clamp01(s.LeakTotal * .22f)); Loop("bubbles", o * .35f + p * (s.Out ? .06f : 0), 1); Loop("breath", on * (.08f + g.Breath * .5f) + o * .15f, .8f + g.Breath * .55f); Loop("heart", on * Mathf.Clamp01(g.Breath * 1.4f - .5f), .9f + g.Breath * .6f); Loop("static", o * .05f);
            Loop("alarm", p * (s.Hull < 35 || s.Air < 15 || s.Water > 45 || s.Suit == SuitMode.Cling ? .16f : 0)); float sr = (s.SharkPos - g.Rig.Cam.transform.position).magnitude; Loop("sharkloop", on * (s.Shark == SharkMode.Away || s.Shark == SharkMode.Flee ? 0 : Mathf.Lerp(.75f, .22f, sr / 60)), s.Shark == SharkMode.Charge ? Mathf.Lerp(2.0f, 1.1f, sr / 60) : .8f, 0, 2);
            Loop("listenerloop", on * (s.Squid == SquidMode.Watch || s.Squid == SquidMode.Grab ? .5f : s.Squid == SquidMode.Away ? 0 : .2f), .7f, Pan(s.SquidPos), 1); Loop("drag", on * (s.Suit == SuitMode.Cling ? .7f : s.Squid == SquidMode.Grab ? .8f : s.Squid == SquidMode.Watch ? .3f : 0), s.Squid == SquidMode.Grab ? .7f : 1.2f, Mathf.Sin(Time.time * .5f) * .8f);
            if (on > 0 && (dripCd -= Time.deltaTime) < 0) { dripCd = Random.Range(2f, 9f); One("box", .05f, Random.Range(.3f, .5f), Random.Range(-.9f, .9f)); if (!s.AnyLight && Random.value < .4f) One("whisper", .3f, Random.Range(.8f, 1.1f), Random.Range(-1f, 1f)); }
        }

        public void OnEvent(GameEvent e)
        {
            float pan = Pan(e.Pos), rnd = Random.Range(.94f, 1.06f), far = Mathf.Clamp01(1 - (e.Pos - g.Rig.Cam.transform.position).magnitude / 45); bool outside = g.Outside; float v = outside ? .55f : 1;
            switch (e.Type)
            {
                case Ev.Click: One("click", .5f * v, rnd); break; case Ev.Collide: One("collide", v * Mathf.Clamp01(.4f + e.A * .2f), rnd); break; case Ev.LeakBurst: One("burst", .9f * v, rnd); break; case Ev.LeakSealed: One("done", .35f, 1.3f); break; case Ev.Groan: One("groan" + Random.Range(0, 3), v * .7f, Random.Range(.7f, 1), Random.Range(-.7f, .7f)); break;
                case Ev.FuseBlown: One("trip", .8f * v); break; case Ev.Shock: One("pulse", .8f); break; case Ev.Photo: One("flash", .8f); break; case Ev.TaskDone: One("done", .55f); break; case Ev.Wrong: One("wrong", .4f); break; case Ev.DrillJam: One("jam", v); break; case Ev.HatchOpen: case Ev.HatchShut: One("ballast", .7f, 1.3f); One("collide", .5f, .7f); break;
                case Ev.DiverHurt: One("hit", outside ? .9f : .2f, 1.2f); break; case Ev.DiverDown: One("sting", .5f, .7f); break; case Ev.SharkSeen: One("moan", .7f, .6f, pan); break; case Ev.SharkCharge: One("roar", .8f, .7f * rnd, pan); break; case Ev.SharkHurt: One("roar", .9f, 1.35f, pan); break; case Ev.SharkBite: One("hit", 1); break;
                case Ev.SquidSeen: One("moan", .55f, 1.15f, pan); break; case Ev.SquidWatch: One("sting", .45f, .55f); break; case Ev.SquidGrab: One("groan1", 1, .7f); One("roar", .7f, .5f); break; case Ev.SquidLeave: One("moan", .5f, .8f, pan); break;
                case Ev.SuitSeen: One("boot", .5f, .8f, pan); break; case Ev.SuitStep: One("boot", .15f + far * .8f, rnd, pan); break; case Ev.SuitCling: One("knock", .95f, rnd); break; case Ev.SuitForce: One("creak", .5f + e.A * .5f, rnd); break; case Ev.SuitIn: One("burst", 1, .7f); One("sting", .9f); break; case Ev.SuitGrab: One("sting", .7f, 1.1f); break; case Ev.SuitFall: One("collide", .5f, .6f, pan); break;
                case Ev.Weights: One("ballast", 1); break; case Ev.Ended: One(e.B == (int)EndReason.Recovered ? "powerup" : "sting", 1); if (e.B == (int)EndReason.Imploded) One("hit", 1, .7f); break;
            }
        }
    }
}
