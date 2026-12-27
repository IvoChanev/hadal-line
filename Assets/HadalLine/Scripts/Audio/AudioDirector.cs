using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public sealed class AudioDirector
    {
        readonly Game g; readonly GameObject go; readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>(); readonly List<AudioSource> pool = new List<AudioSource>(); int next; float dripCd, clickCd;
        public AudioDirector(Game game)
        {
            g = game; go = new GameObject("Audio"); go.transform.SetParent(g.transform, false); Synth.Warm(); for (int i = 0; i < 24; i++) { var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0; pool.Add(a); }
        }
        void Loop(string n, float vol, float pitch = 1, float pan = 0, float speed = 4)
        {
            if (!loops.TryGetValue(n, out var a)) { if (vol < .005f) return; a = go.AddComponent<AudioSource>(); a.clip = Synth.Get(n); a.loop = true; a.volume = 0; a.spatialBlend = 0; loops[n] = a; }
            a.volume = Mathf.MoveTowards(a.volume, Mathf.Clamp01(vol), Time.unscaledDeltaTime * speed); a.pitch = pitch; a.panStereo = pan; if (a.volume > .001f && !a.isPlaying) a.Play(); else if (a.volume <= .001f && a.isPlaying) a.Stop();
        }
        public void One(string n, float vol = 1, float pitch = 1, float pan = 0) { if (vol < .01f) return; var a = pool[next = (next + 1) % pool.Count]; a.clip = Synth.Get(n); a.volume = Mathf.Clamp01(vol); a.pitch = pitch; a.panStereo = Mathf.Clamp(pan, -1, 1); a.Play(); }
        public void Silence() { foreach (var a in loops.Values) { a.Stop(); a.volume = 0; } foreach (var a in pool) a.Stop(); }

        float Pan(Vector3 at) { var c = g.Rig.Cam.transform; var d = at - c.position; return d.sqrMagnitude < .01f ? 0 : Mathf.Clamp(Vector3.Dot(d.normalized, c.right), -1, 1) * .85f; }

        /// <summary>A sound from somewhere in the water: quieter with distance. No place given means it is everywhere.</summary>
        public void Out(string n, Vector3 at, float vol, float pitch) { if (at == default) { One(n, vol * .6f, pitch); return; } float far = Mathf.Clamp01(1 - (at - g.Rig.Cam.transform.position).magnitude / 60); One(n, vol * far * far * (g.Outside ? 1 : .8f), pitch * Random.Range(.92f, 1.08f), Pan(at)); }

        public void Menu() { Loop("storm", .32f); Loop("deep", .25f); Loop("drag", .08f, .7f, .3f); }

        public void Tick(SimState s, WorldView view, bool playing)
        {
            bool alive = playing && s.Phase != Phase.Ended, outside = g.Outside, dry = view.Dry(g.Rig.Cam.transform.position); float on = alive ? 1 : 0, p = alive && !outside ? 1 : 0, o = alive && outside ? 1 : 0, wet = dry ? 0 : on; var a = g.LastIn[0]; var b = g.LastIn[1]; bool pin = !s.C[0].Out, ein = !s.C[1].Out; float th = s.DriveLive && pin && s.Phase == Phase.Dive ? Mathf.Max(Mathf.Abs(a.Z), Mathf.Abs(a.X) * .5f, Mathf.Abs(a.Y) * .6f) : 0; var me = s.C[(int)g.ActiveRole];
            Loop("storm", dry ? p * .42f : 0, .85f, 0, 1.5f); Loop("winch", p * (s.Phase == Phase.Descent && s.Biome == 0 && s.PhaseTime < Sim.WinchTime ? .5f : 0), 1, 0, 3); Loop("engine", (p + o * .4f) * (dry ? 0 : s.DriveLive ? .06f + th * .32f + s.Wind * .16f : 0), .7f + th * .35f + s.Wind * .45f, 0, 2); Loop("deep", wet * .42f + (playing ? 0 : .3f), s.Biome == 1 ? .85f : s.Biome == 2 ? .7f : 1);
            Loop("pump", p * (a.Pump && pin || b.Pump && ein ? .45f : 0), 1, 0, 9); float hiss = view.Hiss(s, out var from); Loop("steam", (p * .5f + o * .7f) * hiss, .75f, hiss > 0 ? Pan(from) : 0, 5); Loop("buzz", (p + o * .3f) * (s.Load > SimState.SafeLoad ? .25f + s.Overload * .09f : s.Stun > 0 ? .3f : 0), .8f + s.Overload * .14f, 0, 9); Loop("musicbox", (p + o * .15f) * (s.Tune > 0 ? .34f : 0), Mathf.Lerp(.5f, 1, Mathf.Clamp01(s.Tune / 5)), .35f, 3); Loop("choir", wet * (s.Biome == 2 && s.Phase == Phase.Dive ? .13f : 0), .9f, 0, .3f); bool drill = b.Use && ein && s.AtSite && s.Jam <= 0 && s.Job > 0 && s.Job < 1 && s.Heat > .05f; Loop("drill", p * (drill ? .5f : 0), .7f + s.Heat * .6f, 0, 9); Loop("flare", s.FlareLit ? .3f * on : 0, 1, Pan(s.FlarePos));
            bool weld = s.C[0].Welding || s.C[1].Welding; Loop("weld", weld ? p * .15f + o * .45f : 0, 1, 0, 9); Loop("leakloop", p * Mathf.Clamp01(s.LeakTotal * .22f)); Loop("bubbles", o * .35f + p * (s.AnyOut ? .06f : 0)); float mad = Mathf.Clamp01(1 - me.Sanity / 45); Loop("breath", on * (.08f + g.Breath * .5f) + o * .15f, .8f + g.Breath * .55f); Loop("heart", on * Mathf.Clamp01(Mathf.Max(g.Breath * 1.4f - .5f, mad * .8f, me.Panic > 0 ? 1 : 0)), .9f + g.Breath * .6f + (me.Panic > 0 ? .5f : 0)); Loop("static", o * .05f + p * mad * .05f);
            Loop("alarm", p * (s.Phase == Phase.Dive && (s.Hull < 35 || s.Air < 15 || s.Water > 45 || s.Load > SimState.SafeLoad || s.Is(Foe.Suit, Mode.Press)) ? .16f : 0)); float sr = (s.FoePos - g.Rig.Cam.transform.position).magnitude; bool press = s.Mode == Mode.Press, grip = s.Mode == Mode.Grip, here = s.Mode != Mode.Leave; bool Is(Foe f) => s.Foe == f && here;
            Loop("sharkloop", on * (Is(Foe.Shark) ? Mathf.Lerp(.75f, .22f, sr / 60) : Is(Foe.Hands) ? .35f : 0), Is(Foe.Shark) && press ? Mathf.Lerp(2.0f, 1.1f, sr / 60) : .8f, 0, 2); Loop("listenerloop", on * (Is(Foe.Squid) ? press || grip ? .5f : .2f : Is(Foe.Listener) ? .4f : 0), Is(Foe.Listener) ? 1.25f : .7f, Pan(s.FoePos), 1); Loop("hum", on * (Is(Foe.Angler) ? Mathf.Lerp(.55f, .15f, sr / 50) : 0) + (s.Phase == Phase.Bottom ? .5f * on : 0), s.Phase == Phase.Bottom ? .4f : .9f, Is(Foe.Angler) ? Pan(s.FoePos) : 0, 1);
            Loop("drag", on * (s.Is(Foe.Suit, Mode.Press) ? .7f : s.Is(Foe.Squid, Mode.Grip) ? .8f : s.Is(Foe.Squid, Mode.Press) ? .3f : Is(Foe.Lamprey) && press ? .5f : Is(Foe.Hands) ? .6f : 0), s.Is(Foe.Squid, Mode.Grip) ? .7f : Is(Foe.Lamprey) ? 1.7f : 1.2f, Mathf.Sin(Time.time * .5f) * .8f); if (alive && Is(Foe.Passenger)) Loop("breath", .5f + s.Danger * .4f, .55f);
            if (alive && (clickCd -= Time.deltaTime) < 0) { if (Is(Foe.Listener)) { clickCd = Random.Range(.9f, 2.4f) * (s.FoeLit ? .4f : 1); One("clicks", .55f, Random.Range(.8f, 1.15f), Pan(s.FoePos)); } else clickCd = .5f; }
            if (on > 0 && (dripCd -= Time.deltaTime) < 0) { dripCd = Random.Range(2f, 9f); if (!dry) One("box", .05f, Random.Range(.3f, .5f), Random.Range(-.9f, .9f)); if (s.Phase == Phase.Dive && Random.value < .10f) { if (s.Biome == 2) One("bell", .22f, Random.Range(.6f, .8f), Random.Range(-1f, 1f)); else if (s.Biome == 1) One("rumble", .3f, .7f, Random.Range(-1f, 1f)); else One("creak", .16f, .5f, Random.Range(-1f, 1f)); } if (!s.AnyLight && Random.value < .4f) One("whisper", .3f, Random.Range(.8f, 1.1f), Random.Range(-1f, 1f)); }
        }

        public void Scream(Foe f) { One("scream", .95f, f switch { Foe.Shark => .55f, Foe.Squid => .45f, Foe.Crab => 1.35f, Foe.Angler => .65f, Foe.Listener => 1.5f, Foe.Lamprey => 1.7f, Foe.Suit => .8f, Foe.Hands => .9f, Foe.Passenger => 1.15f, _ => 1.25f }); One("hit", .8f); One("sting", .7f, 1.2f); }

        public void OnEvent(GameEvent e)
        {
            float pan = Pan(e.Pos), rnd = Random.Range(.94f, 1.06f), far = Mathf.Clamp01(1 - (e.Pos - g.Rig.Cam.transform.position).magnitude / 45); bool outside = g.Outside; float v = outside ? .55f : 1; var f = (Foe)(e.B & 255);
            switch (e.Type)
            {
                case Ev.Click: One("click", .5f * v, rnd); break; case Ev.Ready: One("done", .4f, 1.2f); break; case Ev.Collide: One("collide", v * Mathf.Clamp01(.4f + e.A * .2f), rnd); break; case Ev.LeakBurst: One("burst", .9f * v, rnd); break; case Ev.LeakSealed: One("done", .35f, 1.3f); break; case Ev.Groan: One("groan" + Random.Range(0, 3), v * .7f, Random.Range(.7f, 1) - g.S.Biome * .08f, Random.Range(-.7f, .7f)); break;
                case Ev.FuseBlown: One("trip", .8f * v); break; case Ev.Overload: One("wrong", .6f * v, 1.2f); break; case Ev.Trip: One("trip", v); One("allout", .9f * v); break; case Ev.Zap: Out("zap", e.Pos, 1.1f, 1.2f - e.A * .15f); break; case Ev.VentHit: Out("burst", e.Pos, 1.2f, .6f); Out("collide", e.Pos, .8f, .8f); break; case Ev.Settle: One("groan0", v, .6f); One("creak", .8f * v, .6f); break; case Ev.Shock: One("pulse", .8f); break; case Ev.Flare: One("ballast", .5f, 1.9f); break; case Ev.Photo: One("flash", .8f); break; case Ev.TaskDone: One("done", .55f); break; case Ev.Wrong: One("wrong", .4f); break; case Ev.DrillJam: One("jam", v); break; case Ev.HatchOpen: case Ev.HatchShut: One("ballast", .7f, 1.3f); One("collide", .5f, .7f); break;
                case Ev.CrewHurt: One("hit", e.B == (int)g.ActiveRole ? .9f : .2f, 1.2f); break; case Ev.CrewDown: One("sting", .5f, .7f); break; case Ev.Caught: One("sting", .8f, .9f); break; case Ev.Freed: case Ev.SnagCut: One("snap", .8f, rnd); break; case Ev.Snagged: One("creak", .9f, .8f); One("collide", .7f, .8f); break; case Ev.Slap: One("slap", 1, rnd, e.A * .4f); break; case Ev.Punch: One("punch", outside ? .3f : .9f, rnd); break; case Ev.Panic: One("sting", .8f, 1.3f); break; case Ev.Drop: One("whoosh", 1); One("groan1", .8f, .6f); break;
                case Ev.PhaseChange: if (e.B == (int)Phase.Descent && g.S.Biome == 0) One("collide", .9f, .8f); else if (e.B == (int)Phase.Bottom) One("whoosh", 1, .7f); break;
                case Ev.FoeSeen: switch (f) { case Foe.Shark: One("moan", .7f, .6f, pan); break; case Foe.Suit: One("boot", .5f, .8f, pan); break; case Foe.Lamprey: One("drag", .7f, 1.8f, pan); break; case Foe.Squid: One("moan", .55f, 1.15f, pan); break; case Foe.Listener: One("clicks", .8f, .9f, pan); break; case Foe.Crab: One("groan2", .6f, .8f); break; case Foe.Angler: One("moan", .4f, 1.6f, pan); break; case Foe.Passenger: One("whisper", .6f, .9f); break; case Foe.Hands: One("groan1", .7f, .5f); break; } break;
                case Ev.FoePress: switch (f) { case Foe.Shark: One("roar", .8f, .7f * rnd, pan); break; case Foe.Suit: One("knock", .95f, rnd); break; case Foe.Lamprey: One("punch", .9f, .8f); One("punch", .8f, .7f, .5f); break; case Foe.Squid: One("sting", .45f, .55f); break; case Foe.Listener: One("clicks", 1, .7f); break; case Foe.Crab: One("collide", 1, .8f); break; case Foe.Angler: One("sting", .4f, .8f, pan); break; case Foe.Passenger: One("whisper", .9f, .7f); One("sting", .3f, .5f); break; case Foe.Hands: One("collide", .8f, .6f); One("creak", .8f, .7f); break; } break;
                case Ev.FoeGrip: One("groan1", 1, .7f); One(f == Foe.Squid ? "roar" : "sting", .7f, f == Foe.Squid ? .5f : 1.1f); break; case Ev.FoeHurt: One("roar", .9f, f == Foe.Shark ? 1.35f : f == Foe.Crab ? 1.9f : 1.1f, pan); break; case Ev.FoeLeave: if (e.A == 0) One("moan", .45f, .8f, pan); if (f == Foe.Suit) One("collide", .5f, .6f, pan); break;
                case Ev.FoeStep: if (e.B < 0) One("creak", .5f + e.A * .5f, rnd); else if (f == Foe.Crab) { One("tap", .9f, rnd, Random.Range(-.8f, .8f)); if (Random.value < .3f) One("creak", .5f, 1.4f); } else One("boot", .15f + far * .8f, rnd, pan); break;
                case Ev.Ended: One(e.B == (int)EndReason.Bottom ? "groan1" : "sting", 1, e.B == (int)EndReason.Bottom ? .4f : 1); if (e.B == (int)EndReason.Imploded) One("hit", 1, .7f); break;
            }
        }
    }
}
