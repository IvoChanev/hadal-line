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
        public static readonly string[] All = { "engine", "deep", "pump", "drill", "static", "breath", "heart", "alarm", "leakloop", "listenerloop", "sharkloop", "bubbles", "drag", "weld", "collide", "hit", "roar", "moan", "knock", "boot", "creak", "burst", "groan0", "groan1", "groan2", "trip", "click", "flash", "done", "wrong", "jam", "pulse", "powerup", "telex", "ballast", "box", "whisper", "sting", "storm", "winch", "steam", "flare", "hum", "thunder", "splash", "slap", "scream", "clicks", "tap", "punch", "snap", "whoosh", "musicbox", "humming", "buzz", "zap", "allout", "clam", "rumble", "scrape", "song", "choir", "bell" };
        public static void Warm() { foreach (var n in All) Get(n); }

        static AudioClip Gen(string n, float len, Func<float, float> f, float peak, bool loop = false)
        {
            int c = (int)(len * Rate); int x = loop ? Rate / 4 : 0; var d = new float[c + x]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate);
            if (loop) for (int i = 0; i < x; i++) { float k = i / (float)x; d[i] = d[i] * Mathf.Sqrt(k) + d[c + i] * Mathf.Sqrt(1 - k); } // fold the tail over the head so the loop has no click
            var o = new float[c]; float m = 1e-6f; for (int i = 0; i < c; i++) m = Mathf.Max(m, Mathf.Abs(d[i])); for (int i = 0; i < c; i++) { float v = d[i] / m * peak; if (!loop) v *= Mathf.Clamp01((c - i) / 200f); o[i] = Mathf.Round(v * 1024) / 1024; }
            var a = AudioClip.Create(n, c, 1, Rate, false); a.SetData(o, 0); return a;
        }

        /// <summary>The tune in the box: sixteen bars somebody half remembers. A note number for each beat, 0 is a rest.</summary>
        static readonly int[] tune = { 76, 0, 72, 69, 0, 72, 76, 0, 74, 71, 0, 0, 74, 0, 71, 68, 0, 71, 74, 0, 72, 69, 0, 0, 69, 0, 72, 76, 0, 81, 80, 0, 76, 77, 0, 74, 76, 0, 72, 71, 0, 68, 69, 0, 0, 0, 0, 0 };
        static float Hz(int note) => 440 * Mathf.Pow(2, (note - 69) / 12f);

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
                case "listenerloop": return Gen(n, 8, t => { float s = Mathf.Max(0, Sin(.25f, t)); return (Fm(58 + 26 * Sin(.125f, t) + 5 * Sin(5.5f, t)) + .4f * r1.Run(N() * .15f)) * (.15f + s) + l1.Run(N()) * 3; }, .8f, true);
                case "sharkloop": return Gen(n, 2, t => { float q = t % 1; return (Sin(41, t) * Env(q, .02f, .16f) + (q > .34f ? Sin(46, t) * Env(q - .34f, .02f, .2f) * .8f : 0)) + l1.Run(N()) * 1.2f; }, .85f, true);
                case "bubbles": return Gen(n, 5, t => { float s = 0; for (int i = 0; i < 4; i++) { float q = Mathf.Repeat(t * (1.7f + i * .63f) + i * .31f, 1); s += Mathf.Sin(6.2831853f * (260 + i * 90 + q * 500) * q * .3f) * Mathf.Exp(-q * 9) * (Sin(.2f + i * .07f, t) > -.2f ? 1 : 0); } return s + l2.Run(N()) * .35f; }, .55f, true);
                case "drag": return Gen(n, 5, t => r1.Run(l2.Run(N()) * .4f) * (.5f + .5f * Sin(.4f, t)) * Mathf.Abs(Sin(.6f, t)), .7f, true);
                // one-shots
                case "collide": return Gen(n, 2, t => (r1.Run(t < .03f ? N() * 2 : 0) + r2.Run(t < .02f ? N() : 0) * .7f + l1.Run(N()) * 6 * Env(t, .002f, .1f)) * Env(t, .001f, .6f), .9f);
                case "hit": return Gen(n, 3.4f, t => Mathf.Clamp((r1.Run(t < .06f ? N() * 3 : N() * .02f) + l2.Run(N()) * 5 * Env(t, .001f, .16f) + Sin(38 - 5 * t, t) * 2 * Env(t, .002f, .5f)) * 1.5f, -1, 1) * Env(t, .001f, 1.1f), 1);
                case "roar": return Gen(n, 4.4f, t => { float e = Mathf.Clamp01(t * 2.4f) * Mathf.Exp(-Mathf.Max(0, t - 1.4f) * 1.05f); float w = Fm(74 + 58 * Mathf.Exp(-t * 1.1f) + 9 * N() + 12 * Sin(23, t)); return Mathf.Clamp((w * 2 + r2.Run(N() * .5f) + l2.Run(N()) * 3) * e, -1, 1); }, 1);
                case "moan": return Gen(n, 6.5f, t => { float e = Mathf.Sin(Mathf.Clamp01(t / 6.5f) * 3.14f); return (Fm(92 - 34 * Mathf.Sin(t * .7f) + 3 * Sin(4.6f, t)) + .35f * r1.Run(N() * .1f)) * e * e; }, .8f);
                case "knock": return Gen(n, 1.7f, t => { float s = 0; foreach (float k in new[] { 0f, .42f, .84f }) if (t >= k) s += (r1.Run(t - k < .006f ? 3 : 0) + Sin(118, t) * 1.4f) * Env(t - k, .001f, .07f); return s; }, .95f);
                case "boot": return Gen(n, 1.4f, t => (r1.Run(t < .012f ? 2.4f : 0) + Sin(64 - 20 * t, t) * 1.3f + l1.Run(N()) * 3) * Env(t, .002f, .16f) + r3.Run(t > .05f && t < .058f ? 1 : 0) * .25f, .9f);
                case "creak": return Gen(n, 1.6f, t => { float w = Mathf.Repeat(t * (38 + 16 * Mathf.Sin(t * 5.2f)), 1) < .12f ? 1 : 0; return (r2.Run(w * .9f) + r3.Run(w * .35f)) * Mathf.Sin(Mathf.Clamp01(t / 1.6f) * 3.14f); }, .8f);
                case "burst": return Gen(n, 1.6f, t => (N() * Env(t, .001f, .03f) * 2 + r3.Run(N() * .6f) * Env(t, .01f, .7f)), .9f);
                case "groan0": case "groan1": case "groan2": { float b = n == "groan0" ? 82 : n == "groan1" ? 61 : 117; return Gen(n, 4, t => { float e = Mathf.Sin(Mathf.Clamp01(t / 4) * 3.14f); float w = Mathf.Repeat(t * (b + 20 * Mathf.Sin(t * 1.7f + b)) * .23f, 1) < .1f ? 1 : 0; return (r1.Run(w * .7f) + r2.Run(w * .3f)) * e; }, .85f); }
                case "trip": return Gen(n, .7f, t => N() * Env(t, .001f, .012f) + r2.Run(t < .01f ? 2 : 0) * Env(t, .001f, .1f) + Sin(110, t) * Env(t, .01f, .12f) * .5f, .8f);
                case "click": return Gen(n, .12f, t => N() * Env(t, .0005f, .006f) + Sin(900, t) * Env(t, .001f, .012f) * .5f, .55f);
                case "flash": return Gen(n, 2.6f, t => N() * Env(t, .001f, .05f) + (t > .15f ? Sin(1800 + 2600 * t, t) * .07f * Mathf.Clamp01(t) : 0), .75f);
                case "done": return Gen(n, 1.6f, t => (t < .4f ? Sin(392, t) : t < .8f ? Sin(494, t) : Sin(587, t)) * Env(t % .4f, .01f, .3f), .5f);
                case "wrong": return Gen(n, 1.2f, t => Mathf.Sign(Sin(t < .5f ? 155 : 116, t)) * (t % .5f < .4f ? .5f : 0), .5f);
                case "jam": return Gen(n, 1.6f, t => (r3.Run(N() * .6f) + Mathf.Repeat(t * (150 - 70 * t), 1) - .5f) * Env(t, .01f, .7f), .85f);
                case "pulse": return Gen(n, 2.2f, t => (Mathf.Sign(Sin(60, t)) * .5f + N() * .6f * (Sin(60, t) > .7f ? 1 : .15f)) * Env(t, .02f, .6f), .9f);
                case "powerup": return Gen(n, 1.8f, t => l3.Run(Mathf.Repeat(t * (30 + 60 * Mathf.Min(1, t)) * .5f, 1) - .5f) * Mathf.Clamp01(t * 2) * Mathf.Clamp01(1.8f - t) + N() * Env(t, .001f, .02f), .65f);
                case "telex": return Gen(n, .9f, t => t % .075f < .012f ? N() * (rng.NextDouble() < .9 ? 1 : 0) : 0, .4f);
                case "ballast": return Gen(n, 3.5f, t => r1.Run(t < .05f ? 3 : 0) + l1.Run(N()) * 14 * Env(t, .03f, .9f) + l3.Run(N()) * Env(t, .4f, 1), .95f);
                case "box": return Gen(n, .5f, t => Sin(2350, t) * Env(t, .001f, .025f), .5f);
                case "whisper": return Gen(n, 3.5f, t => r3.Run(N() * .35f) * Mathf.Abs(Sin(2.7f, t)) * Mathf.Abs(Sin(.71f, t)) * Mathf.Sin(t / 3.5f * 3.14f), .5f);
                case "sting": return Gen(n, 3.4f, t => (Sin(233, t) + Sin(247, t) + Sin(349.5f, t) + Sin(370, t) + N() * .3f) * Env(t, .02f, .85f) + Sin(41, t) * 2 * Env(t, .01f, .8f), .95f);
                case "weld": return Gen(n, 1.5f, t => N() * (Sin(100, t) > .3f ? .8f : .1f) + r3.Run(N() * .2f), .45f, true);
                // v0.6: the storm above, the new things below, and an open hand
                case "storm": return Gen(n, 9, t => l2.Run(N()) * (2.2f + Sin(.22f, t) + .7f * Sin(.67f, t)) + r2.Run(N() * .05f) * (.5f + .5f * Sin(.33f, t)) + l3.Run(N()) * .35f + l1.Run(N()) * 5 * Mathf.Max(0, Sin(.11f, t)), .7f, true);
                case "winch": return Gen(n, 2, t => { float p = Mathf.Repeat(t * 9, 1); return r2.Run(p < .06f ? N() * 1.4f : 0) + l2.Run(Mathf.Repeat(t * 58, 1) - .5f) * .8f + r3.Run(N() * .04f); }, .7f, true);
                case "steam": return Gen(n, 2, t => N() * .7f + r3.Run(N() * .5f) * .5f * (1 + .3f * Sin(6, t)), .6f, true);
                case "flare": return Gen(n, 2, t => l3.Run(N()) * (.8f + .5f * Sin(17, t) * Sin(2.5f, t)) + (rng.NextDouble() < .004 ? N() * 2 : 0), .5f, true);
                case "hum": return Gen(n, 6, t => (Sin(220, t) * .5f + Sin(330.5f, t) * .35f + Sin(441, t) * .22f + Sin(277, t) * .25f * (.5f + .5f * Sin(.5f, t))) * (.55f + .45f * Sin(.3333f, t)), .45f, true);
                case "thunder": return Gen(n, 5, t => l1.Run(N()) * 16 * (Env(t, .02f, 1.3f) + .6f * Env(Mathf.Max(0, t - .7f), .2f, .9f)) + l2.Run(N()) * 3 * Env(t, .005f, .18f), 1);
                case "splash": return Gen(n, 3.2f, t => l3.Run(N()) * 1.6f * Env(t, .01f, .45f) + l1.Run(N()) * 14 * Env(t, .01f, .3f) + Sin(180 - 40 * t, t) * .2f * Env(t, .05f, .4f), 1);
                case "slap": return Gen(n, .42f, t => N() * 1.6f * Env(t, .0004f, .009f) + r3.Run(N() * Env(t, .0004f, .02f)) * 1.4f + r2.Run(t < .004f ? 2.4f : 0) * Env(t, .001f, .05f) + (t > .009f ? N() * .7f * Env(t - .009f, .0004f, .016f) : 0), 1);
                case "scream": return Gen(n, 1.9f, t => { float e = Mathf.Clamp01(t * 60) * Mathf.Exp(-Mathf.Max(0, t - .55f) * 2.6f); float w = Fm(760 + 420 * Mathf.Exp(-t * 3) + 130 * Sin(27, t) + 260 * N()); return Mathf.Clamp((w * 1.2f + Sin(1480 + 300 * Sin(31, t), t) * .5f + r3.Run(N() * .6f) + N() * .5f + Mathf.Sign(Sin(93, t)) * .5f) * e * 1.6f, -1, 1); }, 1);
                case "clicks": return Gen(n, 1.5f, t => { float s = 0; for (int i = 0; i < 9; i++) { float k = .04f + i * (.17f - i * .008f); if (t >= k) s += (Sin(2100 - i * 90, t) + N() * .6f) * Env(t - k, .0005f, .006f) + r2.Run(t - k < .002f ? 1.5f : 0) * .3f; } return s; }, .7f);
                case "tap": return Gen(n, .5f, t => r3.Run(t < .003f ? 3 : 0) + r2.Run(t < .005f ? 2 : 0) + (t > .11f ? r3.Run(t < .113f ? 2 : 0) : 0) + N() * .6f * Env(t, .0005f, .008f), .8f);
                case "punch": return Gen(n, .5f, t => Sin(95 - 60 * t, t) * 1.5f * Env(t, .001f, .05f) + l3.Run(N()) * 1.4f * Env(t, .001f, .03f) + r3.Run(t > .02f && t < .024f ? 1.4f : 0) * .5f, .95f);
                case "snap": return Gen(n, .9f, t => N() * Env(t, .0005f, .02f) * 1.4f + r1.Run(t < .01f ? 2 : 0) + (t > .1f ? N() * Env(t - .1f, .0005f, .012f) : 0), .85f);
                case "whoosh": return Gen(n, 4, t => l2.Run(N()) * 4 * Mathf.Sin(Mathf.Clamp01(t / 4) * 3.14f) + Sin(70 - 11 * t, t) * .8f * Mathf.Sin(Mathf.Clamp01(t / 4) * 3.14f), .9f);
                // v0.7: a music box, a box of fuses, and what grows round here
                case "musicbox": { const float beat = .27f; return Gen(n, tune.Length * beat, t => { float s = 0; int i = (int)(t / beat); for (int j = 0; j < 8; j++) { int q = i - j; if (q < 0) continue; int note = tune[q % tune.Length]; float a = t - q * beat; if (note > 0) s += (Sin(Hz(note + 12), a) + .35f * Sin(Hz(note + 12) * 2.76f, a) * Mathf.Exp(-a * 9) + .2f * Sin(Hz(note + 12) * 5.4f, a) * Mathf.Exp(-a * 25)) * Env(a, .001f, .5f); if (q % 6 == 0) s += Sin(Hz(q / 6 % 4 == 1 ? 52 : q / 6 % 4 == 3 ? 53 : 57), a) * .5f * Env(a, .002f, .7f); } return s + (t % .09f < .003f ? N() * .06f : 0); }, .6f, true); }
                case "humming": return Gen(n, 6.5f, t => { const float beat = .52f; int note = tune[(int)(t / beat) % tune.Length]; if (note > 0) r3.Run(0); float hz = note > 0 ? Hz(note - 12) : Hz(57); ph += hz * (1 + .012f * Sin(5.2f, t)) / Rate; float w = Mathf.Sin(ph * 6.2831853f) + .35f * Mathf.Sin(ph * 12.566f) + .12f * Mathf.Sin(ph * 18.85f); return (w + l3.Run(N()) * .12f) * (note > 0 ? 1 : .35f) * Mathf.Sin(Mathf.Clamp01(t / 6.5f) * 3.14f) * (.7f + .3f * Mathf.Sin(t / beat % 1 * 3.14f)); }, .5f);
                case "buzz": return Gen(n, 2, t => l3.Run(Mathf.Sign(Sin(100, t)) * .6f + Mathf.Sign(Sin(200.5f, t)) * .3f) + (rng.NextDouble() < .006 ? N() * 2 : 0) + N() * .12f * (Sin(100, t) > .5f ? 1 : 0), .55f, true);
                case "zap": return Gen(n, 1.1f, t => (N() * (Sin(120, t) > .2f ? 1 : .1f) + Mathf.Sign(Sin(2400 - 1900 * Mathf.Min(1, t * 3), t)) * .4f) * Env(t, .001f, .16f) + (t > .2f && rng.NextDouble() < .01 ? N() * 2 : 0) * Env(t, .01f, .4f) + Sin(55, t) * Env(t, .002f, .15f), .9f);
                case "allout": return Gen(n, 3.2f, t => l2.Run(Mathf.Repeat(t * (90 * Mathf.Exp(-t * 1.3f)), 1) - .5f) * 2 * Mathf.Clamp01(3.2f - t) + N() * Env(t, .001f, .03f) * 1.5f + Sin(48, t) * Env(t, .002f, .4f), .9f);
                case "clam": return Gen(n, 1.5f, t => (r1.Run(t < .012f ? 3 : 0) * 1.2f + Sin(70 - 25 * t, t) * 1.4f + l1.Run(N()) * 5) * Env(t, .001f, .2f) + l3.Run(N()) * .6f * Env(t, .01f, .3f), .9f);
                case "rumble": return Gen(n, 3, t => (l1.Run(N()) * 14 + r1.Run(rng.NextDouble() < .004 ? N() * 3 : 0) * .7f) * Mathf.Sin(Mathf.Clamp01(t / 3) * 3.14f), .9f);
                case "scrape": return Gen(n, 1.8f, t => (l2.Run(N()) * 2 + r2.Run(N() * .25f) + r1.Run(Mathf.Repeat(t * 31, 1) < .1f ? .8f : 0)) * Mathf.Sin(Mathf.Clamp01(t / 1.8f) * 3.14f) * (.6f + .4f * Sin(3.1f, t)), .8f);
                case "song": return Gen(n, 11, t => { float e = Mathf.Sin(Mathf.Clamp01(t % 5.5f / 5) * 3.14f), up = t < 5.5f ? 1 : .8f; return (Fm((62 + 40 * Mathf.Sin(t * .9f) * Mathf.Sin(t * .31f) + 2.5f * Sin(3.7f, t)) * up) + .3f * Mathf.Sin(ph * 12.566f + 1) + r1.Run(N() * .03f)) * e * e; }, .85f);
                case "choir": return Gen(n, 12, t => { float s = 0; int i = 0; foreach (float hz in new[] { 110f, 130.8f, 164.8f, 207.6f, 220f }) { i++; float v = .5f + .5f * Sin(.0833f * i, t + i); s += (Sin(hz * 1.001f, t) + Sin(hz * .996f, t) + .4f * Sin(hz * 2.003f, t)) * v * v; } return s * .3f + r2.Run(N() * .02f) * .6f; }, .5f, true);
                case "bell": return Gen(n, 6, t => (Sin(98, t) + .6f * Sin(196.7f, t) * Mathf.Exp(-t * .6f) + .5f * Sin(233, t) * Mathf.Exp(-t * .9f) + .35f * Sin(392.5f, t) * Mathf.Exp(-t * 1.8f) + .25f * Sin(538, t) * Mathf.Exp(-t * 3)) * Env(t, .004f, 1.8f), .8f);
                default: Debug.LogError("No sound " + n); return Gen(n, .1f, _ => 0, 0);
            }
        }
    }
}
