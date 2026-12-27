using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public enum Phantom : byte { Hand, Eyes, Figure, Prints, Feet, Face, Twin, Hair }

    /// <summary>
    /// Things that are not there. Each player's machine makes up its own, so the other one can never confirm them.
    /// They stay at the edge of what you can see, and they are gone when you look straight at them.
    /// </summary>
    public sealed class Phantoms
    {
        sealed class One { public Transform T; public bool OnGlass; public float Life; public Transform[] Parts; }
        readonly Transform root, frame; readonly WorldGen w; readonly Dictionary<Phantom, One> made = new Dictionary<Phantom, One>(); One now; Phantom kind; float t, len, stare, side, angle; int seat; Vector3 at; Quaternion turn;
        public bool Active => now != null; public Phantom Kind => kind;
        /// <summary>Set for one frame when a print lands on the glass.</summary>
        public bool Tapped { get; private set; } int landed;

        public Phantoms(Transform parent, WorldGen gen) { w = gen; root = Kit.Go("Not there", parent).transform; frame = Kit.Go("window", root).transform; }

        // the front window is a wide one, the rear one is small. Both are seen in the same axes: +Z is out
        float Rim => seat == 0 ? .60f : .30f;
        Vector3 Round(float a, float r, float z) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);

        public void Begin(Phantom p, SimState s, int who, Transform cam, float luck)
        {
            Stop(); seat = who; if (!made.TryGetValue(p, out now)) made[p] = now = Make(p); kind = p; t = stare = 0; landed = 0; side = luck < .5f ? -1 : 1; now.T.gameObject.SetActive(true); float yaw = s.Yaw + (seat == 0 ? 0 : 180);
            // from the sides and from above: never from where the instruments are
            angle = Mathf.Lerp(-.25f, 1.15f, luck * 7 % 1); if (side < 0) angle = Mathf.PI - angle; len = p switch { Phantom.Hand => 8, Phantom.Eyes => 9, Phantom.Figure => 10, Phantom.Prints => 11, Phantom.Feet => 9, Phantom.Face => 7f, Phantom.Twin => 12, _ => 9 };
            float off = side * (seat == 0 ? Mathf.Lerp(9, 17, luck * 3 % 1) : 6), far = p == Phantom.Twin ? 27 : p == Phantom.Eyes ? 17 : 14.5f; turn = Quaternion.Euler(0, yaw + off, 0); at = s.Pos + turn * Vector3.forward * far; float g = w.Height(at.x, at.z); if (p == Phantom.Figure) at.y = Mathf.Max(g, s.Pos.y - 3.4f); else at.y = Mathf.Max(g + 2.5f, s.Pos.y + (p == Phantom.Twin ? 1.5f : 0));
        }
        public void Stop() { if (now != null) now.T.gameObject.SetActive(false); now = null; }

        public void Tick(Transform ball, Transform cam, bool inside, float dt)
        {
            Tapped = false; if (now == null) return; t += dt; if (t > len || now.OnGlass && !inside) { Stop(); return; } frame.SetPositionAndRotation(ball.position, ball.rotation * Quaternion.Euler(0, seat == 0 ? 0 : 180, 0)); float k = t / len, soft = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI); Vector3 look = now.OnGlass ? now.T.position : at;
            // looking at it properly makes it stop being there
            if (kind != Phantom.Prints && kind != Phantom.Twin) { float a = Vector3.Angle(cam.forward, (kind == Phantom.Hand ? now.Parts[0].position : look + (kind == Phantom.Figure ? Vector3.up * 2.6f : Vector3.zero)) - cam.position); stare = Mathf.Max(0, stare + (a < (now.OnGlass ? 11 : 6) ? dt : -dt)); if (stare > (kind == Phantom.Figure ? 1.4f : .8f) && t < len - .35f) t = len - .35f; }
            float leave = Mathf.Clamp01((len - t) / .35f);
            switch (kind)
            {
                case Phantom.Hand:
                    {
                        // one finger at a time, round the edge of the frame
                        float creep = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 4.5f)) * leave, big = seat == 0 ? 1.55f : 1.0f; var d = Round(angle, 1, 0); float drum = Mathf.Max(0, Mathf.Sin(t * 5)) * 5; now.T.SetParent(frame, false); now.T.localPosition = Round(angle, Rim + big * Mathf.Lerp(.17f, -.045f, creep), 1.735f); now.T.localRotation = Quaternion.LookRotation(Vector3.back, -d) * Quaternion.Euler(-6 - drum, 0, Mathf.Sin(t * .8f) * 4); now.T.localScale = Vector3.one * big; break;
                    }
                case Phantom.Feet: now.T.SetParent(frame, false); now.T.localPosition = new Vector3(side * Rim * .3f + Mathf.Sin(t * .7f) * .03f, Mathf.Lerp(Rim + .62f, Rim - .13f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 4)) * leave), 2.05f); now.T.localRotation = Quaternion.Euler(Mathf.Sin(t * .9f) * 5, 160 + Mathf.Sin(t * .5f) * 25, Mathf.Sin(t * .7f) * 4); break;
                case Phantom.Hair: now.T.SetParent(frame, false); now.T.localPosition = new Vector3(side * Rim * .45f, Rim + Mathf.Lerp(.75f, .17f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 5)) * leave), 1.95f); now.T.localRotation = Quaternion.Euler(0, 180, 180 + Mathf.Sin(t * .6f) * 5); break;
                case Phantom.Face: { float x = Mathf.Lerp(-1.5f, 1.5f, k) * side; now.T.SetParent(frame, false); now.T.localPosition = new Vector3(x * (seat == 0 ? 1 : .55f), -Rim * .72f + .12f * soft, 1.98f); now.T.localRotation = Quaternion.Euler(-8, 180 + x * -28, side * 14); break; }
                case Phantom.Prints:
                    int n = Mathf.Min(now.Parts.Length, Mathf.FloorToInt(t / 1.1f) + 1); if (n > landed) { landed = n; Tapped = true; } now.T.SetParent(frame, false); now.T.localPosition = Vector3.zero; now.T.localRotation = Quaternion.identity; for (int i = 0; i < now.Parts.Length; i++) { var p = now.Parts[i]; bool on = i < n && t < len - 1.5f + i * .25f; if (p.gameObject.activeSelf != on) p.gameObject.SetActive(on); float a = angle + i * 2.1f, r = Rim * (.30f + .32f * (i % 3) * .5f); p.localPosition = Round(a, r, 1.625f); p.localRotation = Quaternion.Euler(0, 180, (i % 2 * 2 - 1) * 18 + i * 7); p.localScale = new Vector3(i % 2 == 0 ? 1 : -1, 1, .12f) * (seat == 0 ? 1.35f : .8f); } break;
                case Phantom.Eyes: now.T.SetParent(root, false); now.T.SetPositionAndRotation(at, Quaternion.LookRotation(cam.position - at)); for (int i = 0; i < now.Parts.Length; i++) { bool on = t > .5f + i * .8f && t < len - .2f && Mathf.Repeat(t * .37f + i * .29f, 1) > .06f; if (now.Parts[i].gameObject.activeSelf != on) now.Parts[i].gameObject.SetActive(on); } break;
                case Phantom.Figure: now.T.SetParent(root, false); if (t > len - .35f && t % .12f < .06f) now.T.gameObject.SetActive(false); else now.T.gameObject.SetActive(true); now.T.SetPositionAndRotation(at, Quaternion.Euler(0, Quaternion.LookRotation(cam.position - at).eulerAngles.y, 0)); now.Parts[0].localRotation = Quaternion.Euler(0, 0, Mathf.SmoothStep(0, 38, Mathf.Clamp01((t - 2) / 4))); break; // the head goes slowly over to one side
                case Phantom.Twin: now.T.SetParent(root, false); now.T.SetPositionAndRotation(at + turn * new Vector3(side * k * 5, -k * 3, k * 9), turn * Quaternion.Euler(4, 180 - side * 25 * k, Mathf.Sin(t * .6f) * 3)); now.Parts[0].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 4) * 28); break; // somebody in there waves
            }
        }

        One Make(Phantom p)
        {
            var o = new One { T = Kit.Go(p.ToString(), root).transform, OnGlass = p != Phantom.Eyes && p != Phantom.Figure && p != Phantom.Twin }; var k = new MeshKit(); var pale = new Color(.78f, .84f, .82f);
            switch (p)
            {
                case Phantom.Hand: { var m = Kit.Mat("skin", .34f); o.Parts = new[] { Kit.Go("hand", o.T, Horrors.Hand(pale, false), m).transform }; k.Col(pale * .9f).Tube(new Vector3(0, -.12f, -.01f), new Vector3(.02f, -.36f, -.05f), .034f, .040f, 7, false).Tube(new Vector3(.02f, -.36f, -.05f), new Vector3(-.10f, -.75f, -.20f), .040f, .05f, 7); k.Col(.05f, .04f, .05f); for (int i = 0; i < 4; i++) { float x = -.036f + i * .024f, l = i == 0 || i == 3 ? .075f : .095f; k.Ball(new Vector3(x * 1.5f, .045f + l, .030f), new Vector3(.0065f, .011f, .005f), 6, 4); } Kit.Go("arm", o.T, k.Build(), m); break; }
                case Phantom.Eyes: o.Parts = new Transform[6]; for (int i = 0; i < 6; i++) { k = new MeshKit().Col(1.0f, 1.0f, .72f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .13f, 0, 0), new Vector3(.05f, .066f, .04f), 6, 4); var m = Kit.Mat(Kit.Tex("white"), 1.4f); m.SetFloat("_FogAmount", .45f); o.Parts[i] = Kit.Go("pair", o.T, k.Build(), m, new Vector3(Mathf.Sin(i * 2.4f) * (1 + i * .7f), Mathf.Cos(i * 1.9f) * (.6f + i * .35f), i * .3f)).transform; } break;
                case Phantom.Figure: { var m = Kit.Mat(Kit.Tex("skin"), .05f); m.SetFloat("_FogAmount", .75f); k.Col(pale * .8f); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .11f, 0, 0), new Vector3(s * .13f, 1.25f, 0), .055f, .085f, 7); k.Tube(new Vector3(s * .24f, 2.12f, 0), new Vector3(s * .33f, 1.45f, .03f), .055f, .045f, 6); k.Tube(new Vector3(s * .33f, 1.45f, .03f), new Vector3(s * .31f, .62f, .10f), .045f, .03f, 6); for (int i = 0; i < 3; i++) k.Tube(new Vector3(s * .31f, .62f, .10f), new Vector3(s * (.28f + i * .03f), .38f, .12f), .013f, .006f, 4); } k.Tube(new Vector3(0, 1.2f, 0), new Vector3(0, 2.15f, 0), .15f, .20f, 9, true, false, 3); k.Tube(new Vector3(0, 2.15f, 0), new Vector3(0, 2.38f, .02f), .10f, .055f, 8, false); Kit.Go("body", o.T, k.Build(), m); var h = Kit.Go("neck", o.T, null, null, new Vector3(0, 2.36f, .02f)).transform; k = new MeshKit().Col(pale).Ball(new Vector3(0, .19f, .02f), new Vector3(.13f, .20f, .15f), 11, 8); Kit.Go("head", h, k.Build(), m); k = new MeshKit().Col(.004f, .004f, .004f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .052f, .22f, .135f), new Vector3(.034f, .042f, .03f), 8, 5); k.Ball(new Vector3(0, .07f, .125f), new Vector3(.04f, .075f, .04f), 8, 5); Kit.Go("holes", h, k.Build(), Kit.Mat("white")); o.Parts = new[] { h }; o.T.localScale = Vector3.one * 1.25f; break; }
                case Phantom.Prints: { o.Parts = new Transform[6]; var m = Kit.Blend(Kit.Tex("glass"), new Color(.75f, .85f, .82f, .55f), .22f, false); for (int i = 0; i < 6; i++) o.Parts[i] = Kit.Go("print", o.T, Horrors.Hand(Color.white, false), m).transform; break; }
                case Phantom.Feet: { var m = Kit.Mat("skin", .20f); foreach (int s in new[] { -1, 1 }) { var a = new Vector3(s * .10f, .9f, 0); var b = new Vector3(s * .09f, 0, 0); k.Col(pale * .85f).Tube(a, b, .062f, .036f, 8, false, false, 3); k.Tube(b, b + new Vector3(s * .02f, -.11f, .15f), .042f, .034f, 7); for (int i = 0; i < 5; i++) { var q = b + new Vector3(s * (.02f + (i - 2) * .016f), -.11f, .15f); k.Tube(q, q + new Vector3(0, -.035f, .035f), .011f, .008f, 5); } } Kit.Go("legs", o.T, k.Build(), m); k = new MeshKit().Col(.42f, .44f, .5f); for (int i = 0; i < 12; i++) { float a0 = i * .5236f, a1 = a0 + .5236f; Vector3 C(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * .8f); k.Quad(C(a0, .22f, 1.0f), C(a0, .27f, .30f + .05f * (i % 3)), C(a1, .27f, .30f + .05f * ((i + 1) % 3)), C(a1, .22f, 1.0f), C((a0 + a1) / 2, 1, 0), new Rect(0, 0, .3f, 1)); } Kit.Go("hem", o.T, k.Build(), Kit.Mat("canvas", .03f, false, true)); break; }
                case Phantom.Face: { var h = Kit.Go("someone", o.T, null, null, new Vector3(0, -.74f, 0)).transform; Horrors.Stranger(h); break; }
                case Phantom.Hair: { var h = Kit.Go("someone", o.T, null, null, new Vector3(0, -.74f, 0)).transform; Horrors.Stranger(h); k.Col(.03f, .03f, .035f).Ball(new Vector3(0, .05f, -.03f), new Vector3(.108f, .125f, .110f), 11, 6); for (int i = 0; i < 26; i++) { float a = i * .2417f; var a0 = new Vector3(Mathf.Cos(a) * .10f, .06f, -.03f + Mathf.Sin(a) * .10f); if (a0.z > .045f) continue; k.Tube(a0, a0 * 1.25f + new Vector3(0, .38f + (i * 7 % 5) * .06f, 0), .010f, .003f, 3, false); } Kit.Go("hair", o.T, k.Build(), Kit.Mat("canvas", .02f)); break; }
                case Phantom.Twin: { var m = Kit.Mat(Kit.Tex("hull"), .02f); m.SetFloat("_FogAmount", .6f); k.Col(1.4f, 1.0f, .5f).Ball(Vector3.zero, Vector3.one * 1.7f, 20, 14); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .85f, -1.95f, 1.3f), new Vector3(s * .85f, -1.95f, -1.3f), .09f, .09f, 6).Tube(new Vector3(s * .85f, -1.95f, 0), new Vector3(s * .7f, -1.3f, 0), .06f, .06f, 5); Kit.Go("ball", o.T, k.Build(), m); var glow = Kit.Mat(Kit.Tex("white"), .9f); glow.SetFloat("_FogAmount", .5f); Kit.Go("window", o.T, new MeshKit().Col(1.2f, .72f, .30f).Tube(new Vector3(0, 0, 1.52f), new Vector3(0, 0, 1.66f), .62f, .60f, 18).Build(), glow); var dark = Kit.Mat("white"); k = new MeshKit().Col(.004f, .004f, .004f).Ball(new Vector3(0, .05f, 1.70f), new Vector3(.17f, .22f, .03f), 10, 6).Ball(new Vector3(0, -.38f, 1.68f), new Vector3(.34f, .24f, .03f), 10, 6); Kit.Go("somebody", o.T, k.Build(), dark); k = new MeshKit().Col(.004f, .004f, .004f).Tube(Vector3.zero, new Vector3(0, .34f, 0), .05f, .04f, 5).Ball(new Vector3(0, .40f, 0), new Vector3(.075f, .09f, .03f), 7, 5); o.Parts = new[] { Kit.Go("arm", o.T, k.Build(), dark, new Vector3(.27f, -.28f, 1.70f)).transform }; break; }
            }
            return o;
        }
    }
}
