using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Every sound in the game is computed once at start-up. 22 kHz and a little crushed, like it came off a disc.</summary>
    public static class Synth
    {
        public const int Rate = 22050; static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); static readonly System.Random rng = new System.Random(12345);
        static float N() => (float)rng.NextDouble() * 2 - 1; static float Sin(float hz, float t) => Mathf.Sin(6.2831853f * hz * t); static float Env(float t, float a, float d) => t < a ? t / a : Mathf.Exp(-(t - a) / d);

        sealed class LP { float y; readonly float k; public LP(float hz) { k = 1 - Mathf.Exp(-6.2831853f * hz / Rate); } public float Run(float x) => y += (x - y) * k; }
        sealed class Reso { float a, b; readonly float f, q; public Reso(float hz, float damp) { f = 2 * Mathf.Sin(Mathf.PI * hz / Rate); q = damp; } public float Run(float x) { a += f * b; float h = x - a - q * b; b += f * h; return b; } }

        public static AudioClip Get(string n) => clips.TryGetValue(n, out var c) && c != null ? c : clips[n] = Make(n);
        public static readonly string[] All = { "engine", "deep", "pump", "drill", "static", "breath", "heart", "alarm", "leakloop", "rain", "vent", "listenerloop", "room", "winch", "scrub", "drag", "ping", "echo", "collide", "hit", "roar", "moan", "knock", "burst", "groan0", "groan1", "groan2", "trip", "click", "flash", "done", "wrong", "grab", "jam", "pulse", "snap", "powerdown", "powerup", "thump", "telex", "mimic", "ballast", "decoy", "box", "thunder", "whisper", "sting", "weld" };
        public static void Warm() { foreach (var n in All) Get(n); }

        static AudioClip Gen(string n, float len, Func<float, float> f, float peak, bool loop = false)
        {
            int c = (int)(len * Rate); int x = loop ? Rate / 4 : 0; var d = new float[c + x]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate);
            if (loop) for (int i = 0; i < x; i++) { float k = i / (float)x; d[i] = d[i] * Mathf.Sqrt(k) + d[c + i] * Mathf.Sqrt(1 - k); } // fold the tail over the head so the loop has no click
            var o = new float[c]; float m = 1e-6f; for (int i = 0; i < c; i++) m = Mathf.Max(m, Mathf.Abs(d[i])); for (int i = 0; i < c; i++) { float v = d[i] / m * peak; if (!loop) v *= Mathf.Clamp01((c - i) / 200f); o[i] = Mathf.Round(v * 1024) / 1024; }
            var a = AudioClip.Create(n, c, 1, Rate, false); a.SetData(o, 0); return a;
        }

        static AudioClip Make(string n)
        {
            var l1 = new LP(90); var l2 = new LP(400); var l3 = new LP(1800); var r1 = new Reso(180, .05f); var r2 = new Reso(430, .04f); var r3 = new Reso(1100, .03f); float ph = 0;
            float Fm(float hz) { ph += hz / Rate; return Mathf.Sin(ph * 6.2831853f); }
            switch (n)
            {
                // loops
                case "engine": return Gen(n, 3, t => l2.Run(Mathf.Sign(Sin(46, t)) * .5f + Sin(92.3f, t) * .4f + N() * .5f) * (1 + .25f * Sin(7.67f, t)), .7f, true);
                case "deep": return Gen(n, 9, t => l1.Run(l1.Run(N())) * 14 + Sin(31, t) * .25f * (1 + Sin(.22f, t)) + Sin(47.5f, t) * .1f * (1 + Sin(.33f, t)), .75f, true);
                case "pump": return Gen(n, 2, t => { float p = Mathf.Repeat(t * 3, 1); return l3.Run(N()) * Mathf.Exp(-p * 7) + Sin(62, t) * .5f; }, .7f, true);
                case "drill": return Gen(n, 2, t => r2.Run(N() * .4f) + Mathf.Repeat(t * 118, 1) * .5f + Mathf.Repeat(t * 121.5f, 1) * .4f, .75f, true);
                case "static": return Gen(n, 3, t => N() * .5f + (rng.NextDouble() < .002 ? N() * 3 : 0), .5f, true);
                case "breath": return Gen(n, 4, t => { float p = t / 2f % 2; float e = p < .8f ? Mathf.Sin(p / .8f * 3.14f) : p > 1 && p < 1.95f ? Mathf.Sin((p - 1) / .95f * 3.14f) * .75f : 0; return (p < 1 ? r3.Run(N() * .3f) : r2.Run(N() * .22f) + l3.Run(N()) * .3f) * e; }, .7f, true);
                case "heart": return Gen(n, 1, t => Sin(52 - t * 20, t) * Env(t, .01f, .06f) + (t > .27f ? Sin(44, t) * Env(t - .27f, .01f, .07f) * .75f : 0), .9f, true);
                case "alarm": return Gen(n, 1.2f, t => t % 1.2f < .5f ? Mathf.Sign(Sin(t % .25f < .125f ? 640 : 510, t)) * .5f : 0, .35f, true);
                case "leakloop": return Gen(n, 2, t => r3.Run(N() * .5f) + N() * .5f, .6f, true);
                case "rain": return Gen(n, 6, t => l3.Run(N()) * (1 + .3f * Sin(.33f, t)) + l1.Run(N()) * 4 * (1 + Sin(.17f, t)), .6f, true);
                case "vent": return Gen(n, 4, t => l2.Run(N()) * (1 + .4f * Sin(1.25f, t)) * 2 + r1.Run(N() * .1f), .6f, true);
                case "listenerloop": return Gen(n, 8, t => { float s = Mathf.Max(0, Sin(.25f, t)); return (Fm(58 + 26 * Sin(.125f, t) + 5 * Sin(5.5f, t)) + .4f * r1.Run(N() * .15f)) * (.15f + s) + l1.Run(N()) * 3; }, .8f, true);
                case "room": return Gen(n, 4, t => Sin(50, t) * .3f + Sin(100, t) * .2f + Sin(150, t) * .06f + l2.Run(N()) * .3f, .5f, true);
                case "winch": return Gen(n, 2, t => l2.Run(Mathf.Repeat(t * 34, 1) * 2 - 1) + (Mathf.Repeat(t * 9, 1) < .05f ? N() * .5f : 0), .6f, true);
                case "scrub": return Gen(n, 1, t => r2.Run(N() * .25f) * (.5f + .5f * Sin(2, t)) + (Mathf.Repeat(t * 8, 1) < .04f ? N() : 0), .6f, true);
                case "drag": return Gen(n, 5, t => r1.Run(l2.Run(N()) * .4f) * (.5f + .5f * Sin(.4f, t)) * Mathf.Abs(Sin(.6f, t)), .7f, true);
                // one-shots
                case "ping": return Gen(n, 3.2f, t => (Sin(1480, t) + .4f * Sin(1484, t)) * Env(t, .005f, .55f) + .25f * Sin(1480, t) * Env(Mathf.Max(0, t - .5f), .2f, .5f), .75f);
                case "echo": return Gen(n, 2, t => Sin(1180 - 60 * t, t) * Env(t, .15f, .4f), .5f);
                case "collide": return Gen(n, 2, t => (r1.Run(t < .03f ? N() * 2 : 0) + r2.Run(t < .02f ? N() : 0) * .7f + l1.Run(N()) * 6 * Env(t, .002f, .1f)) * Env(t, .001f, .6f), .9f);
                case "hit": return Gen(n, 3.4f, t => Mathf.Clamp((r1.Run(t < .06f ? N() * 3 : N() * .02f) + l2.Run(N()) * 5 * Env(t, .001f, .16f) + Sin(38 - 5 * t, t) * 2 * Env(t, .002f, .5f)) * 1.5f, -1, 1) * Env(t, .001f, 1.1f), 1);
                case "roar": return Gen(n, 4.4f, t => { float e = Mathf.Clamp01(t * 2.4f) * Mathf.Exp(-Mathf.Max(0, t - 1.4f) * 1.05f); float w = Fm(74 + 58 * Mathf.Exp(-t * 1.1f) + 9 * N() + 12 * Sin(23, t)); return Mathf.Clamp((w * 2 + r2.Run(N() * .5f) + l2.Run(N()) * 3) * e, -1, 1); }, 1);
                case "moan": return Gen(n, 6.5f, t => { float e = Mathf.Sin(Mathf.Clamp01(t / 6.5f) * 3.14f); return (Fm(92 - 34 * Mathf.Sin(t * .7f) + 3 * Sin(4.6f, t)) + .35f * r1.Run(N() * .1f)) * e * e; }, .8f);
                case "knock": return Gen(n, 1.7f, t => { float s = 0; foreach (float k in new[] { 0f, .42f, .84f }) if (t >= k) s += (r1.Run(t - k < .006f ? 3 : 0) + Sin(118, t) * 1.4f) * Env(t - k, .001f, .07f); return s; }, .95f);
                case "burst": return Gen(n, 1.6f, t => (N() * Env(t, .001f, .03f) * 2 + r3.Run(N() * .6f) * Env(t, .01f, .7f)), .9f);
                case "groan0": case "groan1": case "groan2": { float b = n == "groan0" ? 82 : n == "groan1" ? 61 : 117; return Gen(n, 4, t => { float e = Mathf.Sin(Mathf.Clamp01(t / 4) * 3.14f); float w = Mathf.Repeat(t * (b + 20 * Mathf.Sin(t * 1.7f + b)) * .23f, 1) < .1f ? 1 : 0; return (r1.Run(w * .7f) + r2.Run(w * .3f)) * e; }, .85f); }
                case "trip": return Gen(n, .7f, t => N() * Env(t, .001f, .012f) + r2.Run(t < .01f ? 2 : 0) * Env(t, .001f, .1f) + Sin(110, t) * Env(t, .01f, .12f) * .5f, .8f);
                case "click": return Gen(n, .12f, t => N() * Env(t, .0005f, .006f) + Sin(900, t) * Env(t, .001f, .012f) * .5f, .55f);
                case "flash": return Gen(n, 2.6f, t => N() * Env(t, .001f, .05f) + (t > .15f ? Sin(1800 + 2600 * t, t) * .07f * Mathf.Clamp01(t) : 0), .75f);
                case "done": return Gen(n, 1.6f, t => (t < .4f ? Sin(392, t) : t < .8f ? Sin(494, t) : Sin(587, t)) * Env(t % .4f, .01f, .3f), .5f);
                case "wrong": return Gen(n, 1.2f, t => Mathf.Sign(Sin(t < .5f ? 155 : 116, t)) * (t % .5f < .4f ? .5f : 0), .5f);
                case "grab": return Gen(n, 1.6f, t => l2.Run(Mathf.Repeat(t * 70, 1) - .5f) * (t < 1 ? 1 : 0) + (t > 1 ? r1.Run(t < 1.02f ? 3 : 0) * Env(t - 1, .001f, .2f) : 0), .75f);
                case "jam": return Gen(n, 1.6f, t => (r3.Run(N() * .6f) + Mathf.Repeat(t * (150 - 70 * t), 1) - .5f) * Env(t, .01f, .7f), .85f);
                case "pulse": return Gen(n, 2.2f, t => (Mathf.Sign(Sin(60, t)) * .5f + N() * .6f * (Sin(60, t) > .7f ? 1 : .15f)) * Env(t, .02f, .6f), .9f);
                case "snap": return Gen(n, 3, t => N() * Env(t, .001f, .05f) * 2 + Fm(900 * Mathf.Exp(-t * 2) + 60) * Env(t, .01f, .7f), .95f);
                case "powerdown": return Gen(n, 2.4f, t => l3.Run(Mathf.Repeat(t * 120 * Mathf.Exp(-t * 1.1f), 1) - .5f) * Mathf.Exp(-t * .8f) + N() * Env(t, .001f, .02f), .75f);
                case "powerup": return Gen(n, 1.8f, t => l3.Run(Mathf.Repeat(t * (30 + 60 * Mathf.Min(1, t)) * .5f, 1) - .5f) * Mathf.Clamp01(t * 2) * Mathf.Clamp01(1.8f - t) + N() * Env(t, .001f, .02f), .65f);
                case "thump": return Gen(n, .8f, t => Sin(58, t) * Env(t, .002f, .09f) + r1.Run(t < .01f ? 1.2f : 0) * .8f, .9f);
                case "telex": return Gen(n, .9f, t => t % .075f < .012f ? N() * (rng.NextDouble() < .9 ? 1 : 0) : 0, .4f);
                case "mimic": return Gen(n, 3, t => (Fm(130 + 34 * Mathf.Sin(t * 6.1f) + 20 * Mathf.Sin(t * 17)) > .55f ? 1 : -.2f) * r2.Run(N() * .22f) * Mathf.Abs(Sin(1.9f, t)) + N() * .06f, .7f);
                case "ballast": return Gen(n, 3.5f, t => r1.Run(t < .05f ? 3 : 0) + l1.Run(N()) * 14 * Env(t, .03f, .9f) + l3.Run(N()) * Env(t, .4f, 1), .95f);
                case "decoy": return Gen(n, 2, t => Sin(t % .25f < .12f ? 880 : 1240, t) * .5f * Env(t, .01f, 1), .5f);
                case "box": return Gen(n, .5f, t => Sin(2350, t) * Env(t, .001f, .025f), .5f);
                case "thunder": return Gen(n, 6, t => l1.Run(N()) * 9 * Env(t, .05f, 1.5f) * (1 + .7f * Sin(2.3f, t) * Sin(.9f, t)), .85f);
                case "whisper": return Gen(n, 3.5f, t => r3.Run(N() * .35f) * Mathf.Abs(Sin(2.7f, t)) * Mathf.Abs(Sin(.71f, t)) * Mathf.Sin(t / 3.5f * 3.14f), .5f);
                case "sting": return Gen(n, 3.4f, t => (Sin(233, t) + Sin(247, t) + Sin(349.5f, t) + Sin(370, t) + N() * .3f) * Env(t, .02f, .85f) + Sin(41, t) * 2 * Env(t, .01f, .8f), .95f);
                case "weld": return Gen(n, 1.5f, t => N() * (Sin(100, t) > .3f ? .8f : .1f) + r3.Run(N() * .2f), .45f, true);
                default: Debug.LogError("No sound " + n); return Gen(n, .1f, _ => 0, 0);
            }
        }
    }
}
