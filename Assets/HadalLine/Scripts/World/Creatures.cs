using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>A bendy tube through a list of points, rebuilt every frame: arms, hoses, cables.</summary>
    public sealed class DynTube
    {
        public readonly GameObject Go; public readonly Vector3[] P; readonly float[] r; readonly Vector3[] v, n; readonly Mesh m; readonly int sides;
        public DynTube(string name, Transform parent, Material mat, int count, int sides, Func<int, float> radius, Func<int, int, Color> col, float vTile = .6f)
        {
            this.sides = sides; P = new Vector3[count]; r = new float[count]; int w = sides + 1; v = new Vector3[count * w]; n = new Vector3[count * w]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new List<int>();
            for (int i = 0; i < count; i++) { r[i] = radius(i); for (int k = 0; k < w; k++) { uv[i * w + k] = new Vector2(k / (float)sides * 2, i * vTile); c[i * w + k] = col(i, k % sides); } }
            for (int i = 0; i < count - 1; i++) for (int k = 0; k < sides; k++) { int a = i * w + k, b = a + w; t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
            m = new Mesh(); m.MarkDynamic(); m.vertices = v; m.uv = uv; m.colors = c; m.normals = n; m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); Go = Kit.Go(name, parent, m, mat);
        }
        public void Apply()
        {
            var up = Vector3.up; for (int i = 0; i < P.Length; i++)
            {
                var f = (P[Mathf.Min(i + 1, P.Length - 1)] - P[Mathf.Max(i - 1, 0)]).normalized; if (f.sqrMagnitude < .5f) f = Vector3.forward; var s = Vector3.Cross(up, f); if (s.sqrMagnitude < .02f) s = Vector3.Cross(Vector3.right, f); s.Normalize(); up = Vector3.Cross(f, s);
                for (int k = 0; k <= sides; k++) { float a = k * 6.28319f / sides; var o = s * Mathf.Cos(a) + up * Mathf.Sin(a); v[i * (sides + 1) + k] = P[i] + o * r[i]; n[i * (sides + 1) + k] = o; }
            }
            m.vertices = v; m.normals = n;
        }
        /// <summary>A line with some belly in it.</summary>
        /// <summary>A slack line from a to b that lies over the ball instead of cutting through it.</summary>
        public void Hang(Vector3 a, Vector3 b, float sag, Vector3 c, float rad) { Vector3 da = (a - c).normalized, db = (b - c).normalized; for (int i = 0; i < P.Length; i++) { float t = i / (P.Length - 1f); P[i] = Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag) + new Vector3(Mathf.Sin(Time.time * .7f + t * 5), 0, Mathf.Cos(Time.time * .6f + t * 4)) * (.14f * Mathf.Sin(t * Mathf.PI)); float r = (P[i] - c).magnitude; P[i] = Vector3.Lerp(P[i], c + Vector3.Slerp(da, db, t) * Mathf.Max(rad, r), Mathf.Clamp01((rad + .5f - r) * 2.5f)); } Apply(); }
    }

    /// <summary>The old one. Eighteen metres, and it has been doing this for longer than there have been people. Position is the tip of the snout.</summary>
    public sealed class SharkBody
    {
        const int Rings = 18, Sides = 12; const float Len = 18; static readonly float[] prof = { .35f, 1.05f, 1.55f, 1.85f, 2.05f, 2.2f, 2.25f, 2.2f, 2.05f, 1.85f, 1.6f, 1.32f, 1.05f, .8f, .58f, .4f, .27f, .2f };
        public readonly GameObject Go; readonly Transform root, jaw, tail; readonly List<(Transform t, float z)> fins = new List<(Transform, float)>(); readonly Mesh body; readonly Vector3[] v = new Vector3[Rings * (Sides + 1)], n = new Vector3[Rings * (Sides + 1)]; float time, gape; Vector3 pos, dir = Vector3.forward; bool placed;

        public SharkBody(Transform parent)
        {
            Go = Kit.Go("The shark", parent); root = Go.transform; var skin = Kit.Mat("shark", .015f, true, true); body = new Mesh(); body.MarkDynamic(); var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new List<int>();
            for (int i = 0; i < Rings; i++) for (int k = 0; k <= Sides; k++) { float a = k * 6.28319f / Sides, belly = Mathf.Clamp01(-Mathf.Sin(a) * 1.6f + .1f); uv[i * (Sides + 1) + k] = new Vector2(k / (float)Sides * 4, i * .45f); c[i * (Sides + 1) + k] = Color.Lerp(new Color(.62f, .66f, .72f), new Color(1.9f, 1.85f, 1.75f), belly); }
            for (int i = 0; i < Rings - 1; i++) for (int k = 0; k < Sides; k++) { int a = i * (Sides + 1) + k, b = a + Sides + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            body.vertices = v; body.uv = uv; body.colors = c; body.normals = n; body.SetTriangles(t, 0); body.bounds = new Bounds(Vector3.zero, Vector3.one * 60); Kit.Go("body", root, body, skin);

            // the mouth: a dark red hole under the snout with two rows of teeth in each jaw
            var hole = new MeshKit().Col(.55f, .10f, .09f).Ball(new Vector3(0, -.75f, -1.9f), new Vector3(1.42f, .72f, 1.75f), 12, 7); Kit.Go("throat", root, hole.Build(), Kit.Mat("flesh", .04f, true)); var gum = new MeshKit(); var teeth = new MeshKit().Col(1.25f, 1.2f, 1.05f); var low = new MeshKit().Col(1.25f, 1.2f, 1.05f);
            jaw = Kit.Go("jaw", root, null, null, new Vector3(0, -1.0f, -3.4f)).transform; var j = new MeshKit().Col(1.5f, 1.4f, 1.35f).Ball(new Vector3(0, -.42f, 1.35f), new Vector3(1.38f, .42f, 1.75f), 12, 6); j.Col(.6f, .14f, .12f).Ball(new Vector3(0, -.2f, 1.35f), new Vector3(1.2f, .3f, 1.55f), 10, 5); Kit.Go("lower", jaw, j.Build(), skin);
            for (int row = 0; row < 2; row++) for (int i = 0; i < 17; i++)
            {
                float a = Mathf.Lerp(-1.35f, 1.35f, i / 16f) + row * .06f, l = (.52f + (i * 7 % 4) * .06f) * (1 - row * .3f), rr = 1 - row * .13f; var p = new Vector3(Mathf.Sin(a) * 1.36f * rr, -.62f, -2.0f + Mathf.Cos(a) * 1.62f * rr); teeth.Tube(p, p + new Vector3(0, -l, -.08f), .125f, .004f, 4, false);
                var q = new Vector3(Mathf.Sin(a) * 1.22f * rr, -.16f, 1.35f + Mathf.Cos(a) * 1.55f * rr); low.Tube(q, q + new Vector3(0, l * .85f, -.05f), .11f, .004f, 4, false);
            }
            Kit.Go("teeth", root, teeth.Build(), Kit.Mat("bone", .10f)); Kit.Go("low teeth", jaw, low.Build(), Kit.Mat("bone", .10f));
            // dead black eyes, gills, old wounds
            var e = new MeshKit(); foreach (int s in new[] { -1, 1 }) { e.Col(.62f, .6f, .56f).Ball(new Vector3(s * 1.50f, .32f, -2.75f), new Vector3(.16f, .34f, .36f), 9, 6); e.Col(.012f, .012f, .015f).Ball(new Vector3(s * 1.58f, .32f, -2.72f), new Vector3(.16f, .28f, .3f), 9, 6); e.Col(.05f, .04f, .045f); for (int i = 0; i < 5; i++) e.At(new Vector3(s * (2.1f + i * .03f), .1f, -4.9f - i * .42f), new Vector3(0, 0, s * 8)).Box(Vector3.zero, new Vector3(.12f, 1.7f - i * .12f, .09f)); e.At(Vector3.zero); } Kit.Go("eyes and gills", root, e.Build(), Kit.Mat("white", .02f, true));
            void Fin(string name, float z, Vector3 a, Vector3 b, Vector3 d, Vector3 f, float shade) { var k = new MeshKit().Col(shade, shade * 1.04f, shade * 1.1f); k.Quad(a, b, d, f, Vector3.Cross(b - a, d - a), new Rect(0, 0, 1.5f, 1.5f)); var tr = Kit.Go(name, root, k.Build(), skin, new Vector3(0, 0, z)).transform; fins.Add((tr, z)); }
            Fin("dorsal", -8, new Vector3(0, 1.9f, 1.5f), new Vector3(0, 4.5f, -1.1f), new Vector3(0, 4.1f, -1.6f), new Vector3(0, 1.7f, -1.7f), .6f); Fin("second dorsal", -14, new Vector3(0, .6f, .5f), new Vector3(0, 1.4f, -.5f), new Vector3(0, 1.2f, -.7f), new Vector3(0, .5f, -.6f), .6f);
            foreach (int s in new[] { -1, 1 }) { Fin("pectoral", -6.4f, new Vector3(s * 1.7f, -.8f, 1.2f), new Vector3(s * 5.4f, -2.2f, -1.4f), new Vector3(s * 5.1f, -2.2f, -2.1f), new Vector3(s * 1.7f, -.9f, -.9f), .75f); Fin("pelvic", -12, new Vector3(s * .7f, -.6f, .4f), new Vector3(s * 1.7f, -1.5f, -.7f), new Vector3(s * 1.4f, -1.4f, -.9f), new Vector3(s * .6f, -.6f, -.5f), .8f); }
            var tk = new MeshKit().Col(.6f, .63f, .68f); tk.Quad(new Vector3(0, .1f, .5f), new Vector3(0, 3.5f, -2.3f), new Vector3(0, 3.1f, -2.7f), new Vector3(0, 0, -.7f), Vector3.right, new Rect(0, 0, 1.5f, 1.5f)); tk.Quad(new Vector3(0, .1f, .5f), new Vector3(0, -2.5f, -1.7f), new Vector3(0, -2.3f, -2.1f), new Vector3(0, 0, -.7f), Vector3.right, new Rect(0, 0, 1.5f, 1.5f)); tail = Kit.Go("tail", root, tk.Build(), skin).transform; Go.SetActive(false);
        }

        public void Pose(Vector3 p, Vector3 d, float open) { placed = false; Tick(true, p, d, open, .02f); gape = open; jaw.localRotation = Quaternion.Euler(gape * 44, 0, 0); }
        public Vector3 Pos => pos; public Vector3 Facing => dir;

        public void Tick(bool on, Vector3 p, Vector3 d, float open, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); placed = false; } if (!on) return; time += dt * (open > .4f ? 1.8f : 1); if (d.sqrMagnitude < .01f) d = Vector3.forward; if (!placed || (p - pos).sqrMagnitude > 600) { placed = true; pos = p; dir = d.normalized; }
            float s = 1 - Mathf.Exp(-dt * 10); pos = Vector3.Lerp(pos, p, s); dir = Vector3.Slerp(dir, d.normalized, s).normalized; root.SetPositionAndRotation(pos, Quaternion.LookRotation(dir)); gape = Mathf.Lerp(gape, open, dt * 3); jaw.localRotation = Quaternion.Euler(gape * 44 + Mathf.Sin(time) * 1.5f, 0, 0);
            for (int i = 0; i < Rings; i++)
            {
                float t = i / (Rings - 1f), z = -t * Len, r = prof[i], x = Sway(z); for (int k = 0; k <= Sides; k++) { float a = k * 6.28319f / Sides; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * (Mathf.Sin(a) > 0 ? 1.05f : .92f), 0); float under = i > 0 && i < 4 && Mathf.Sin(a) < -.1f ? .42f : 1; v[i * (Sides + 1) + k] = new Vector3(x + o.x * r, o.y * r * under + (i < 3 ? .32f - i * .05f : 0), z); n[i * (Sides + 1) + k] = o; }
            }
            body.vertices = v; body.normals = n; foreach (var f in fins) f.t.localPosition = new Vector3(Sway(f.z), 0, f.z); tail.localPosition = new Vector3(Sway(-Len), 0, -Len + .3f); tail.localRotation = Quaternion.Euler(0, Mathf.Cos(time * 2.3f - 3.1f) * 24, 0);
        }
        float Sway(float z) { float t = -z / Len; return Mathf.Sin(time * 2.3f - t * 3.4f) * t * t * 1.5f; }
    }

    /// <summary>Position is the middle of the head. The arms point along Dir. The eyes are on either side and never leave you.</summary>
    public sealed class SquidBody
    {
        const int Arms = 8, N = 14; public readonly GameObject Go; readonly Transform root; readonly Transform[] eyes = new Transform[2]; readonly Material iris; readonly DynTube[] arm = new DynTube[Arms + 2]; float time, wrap, lid = 1; Vector3 pos, dir = Vector3.forward; bool placed; public Vector3 Pos => pos; public Vector3 Facing => dir;

        public SquidBody(Transform parent)
        {
            Go = new GameObject("The squid"); Go.transform.SetParent(parent, false); root = Kit.Go("head", Go.transform).transform; var skin = Kit.Mat("squid", .03f, true, true); var k = new MeshKit().Col(1, 1, 1); k.Ball(Vector3.zero, new Vector3(1.75f, 1.6f, 2.1f), 12, 8); float[] zs = { -1.2f, -2.4f, -4.5f, -7.5f, -10.5f, -13, -14.6f }, rs = { 1.5f, 2.2f, 2.5f, 2.3f, 1.6f, .75f, .06f };
            for (int i = 0; i < zs.Length - 1; i++) k.Tube(new Vector3(0, .1f, zs[i]), new Vector3(0, .1f, zs[i + 1]), rs[i], rs[i + 1], 12, false, false, 2, 2); foreach (int s in new[] { -1, 1 }) k.Quad(new Vector3(s * 1.2f, .2f, -9), new Vector3(s * 4.6f, .2f, -12), new Vector3(s * 3.2f, .2f, -13.6f), new Vector3(s * .2f, .2f, -14.8f), Vector3.up, new Rect(0, 0, 2, 2)); Kit.Go("mantle", root, k.Build(), skin);
            iris = Kit.Mat(Kit.Tex("white"), .35f); iris.SetFloat("_PixelLit", 1); iris.SetFloat("_FogAmount", .55f);
            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1; var lidRing = new MeshKit().Col(.75f, .6f, .6f); for (int q = 0; q < 14; q++) { float a = q * .4488f, b = a + .4488f; lidRing.Tube(new Vector3(s * 1.75f, Mathf.Sin(a) * 1.12f, Mathf.Cos(a) * 1.12f), new Vector3(s * 1.75f, Mathf.Sin(b) * 1.12f, Mathf.Cos(b) * 1.12f), .2f, .2f, 5, false); } Kit.Go("lid", root, lidRing.Build(), skin);
                eyes[i] = Kit.Go("eye", root, new MeshKit().Col(.80f, .74f, .62f).Ball(Vector3.zero, Vector3.one * 1.1f, 16, 11).Build(), iris, new Vector3(s * 1.4f, 0, 0)).transform; var ik = new MeshKit().Col(1.0f, .50f, .06f).Ball(new Vector3(0, 0, .44f), new Vector3(.86f, .86f, .72f), 18, 9); for (int q = 0; q < 40; q++) { float a = q * .15708f, r1 = q % 2 == 0 ? .80f : .66f; Vector3 On(float r) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, .445f + .72f * Mathf.Sqrt(1 - r * r / .7396f)); if (q % 4 < 2) ik.Col(.40f, .13f, .01f); else ik.Col(1.7f, 1.15f, .35f); ik.Tube(On(.42f), On(r1), .022f, .006f, 4, false); } Kit.Go("iris", eyes[i], ik.Build(), iris); var pu = new MeshKit().Col(.45f, .20f, .02f).Ball(new Vector3(0, 0, .60f), new Vector3(.48f, .52f, .59f), 16, 9); Kit.Go("ring", eyes[i], pu.Build(), iris); Kit.Go("pupil", eyes[i], new MeshKit().Col(.004f, .004f, .006f).Ball(new Vector3(0, 0, .72f), new Vector3(.36f, .40f, .50f), 16, 9).Build(), Kit.Mat("white")); Kit.Go("glint", eyes[i], new MeshKit().Ball(new Vector3(.2f, .24f, 1.12f), Vector3.one * .055f, 6, 4).Build(), Kit.Mat("white", .8f));
            }
            for (int i = 0; i < arm.Length; i++) { bool club = i >= Arms; arm[i] = new DynTube("arm", Go.transform, skin, N, 6, j => club ? (j > N - 4 ? .34f : .13f) * (j == N - 1 ? .2f : 1) : Mathf.Lerp(.42f, .05f, j / (N - 1f)), (j, side) => side < 2 ? (j % 2 == 0 ? new Color(2.3f, 2.4f, 2.2f) : new Color(1.5f, 1.4f, 1.3f)) : new Color(1, .95f, .95f)); }
            Go.SetActive(false);
        }

        public void Pose(Vector3 p, Vector3 d, Vector3 ball) { placed = false; Tick(true, p, d, ball, 0, .02f); }

        /// <param name="grip">0 swimming free, 1 wrapped round the ball.</param>
        public void Tick(bool on, Vector3 p, Vector3 d, Vector3 ball, float grip, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); placed = false; } if (!on) return; time += dt; if (d.sqrMagnitude < .01f) d = Vector3.forward; if (!placed || (p - pos).sqrMagnitude > 600) { placed = true; pos = p; dir = d.normalized; wrap = grip; }
            float s = 1 - Mathf.Exp(-dt * 8); pos = Vector3.Lerp(pos, p, s); dir = Vector3.Slerp(dir, d.normalized, s).normalized; wrap = Mathf.MoveTowards(wrap, grip, dt * .5f); root.SetPositionAndRotation(pos, Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, Mathf.Sin(time * .5f) * 4));
            lid = Mathf.Repeat(time, 6.3f) < .16f ? .12f : Mathf.MoveTowards(lid, 1, dt * 5); iris.SetFloat("_Emission", .16f + .12f * Mathf.Sin(time * 1.7f) * Mathf.Sin(time * .6f) + .14f * grip); foreach (var e in eyes) { var look = ball + Vector3.up * .1f - e.position; if (Vector3.Dot(look.normalized, (e.position - pos).normalized) < .1f) look = e.position - pos; e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(look + UnityEngine.Random.insideUnitSphere * .03f), s); e.localScale = new Vector3(1, lid, 1); }
            var start = (pos - ball).normalized; if (start.sqrMagnitude < .5f) start = Vector3.forward; var u = Vector3.Cross(start, Mathf.Abs(start.y) > .8f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(start, u); float ahead = Mathf.Atan2(Vector3.Dot(dir, w), Vector3.Dot(dir, u));
            for (int i = 0; i < arm.Length; i++)
            {
                bool club = i >= Arms; float a = (club ? (i - Arms) * 3.1416f + .4f : i * 6.28319f / Arms), len = club ? 1.15f : .72f; var o = root.right * Mathf.Cos(a) + root.up * Mathf.Sin(a); var b = pos + dir * 1.7f + o * (club ? .4f : 1f); float fan = club ? (i - Arms) * 5.4f - 2.7f : (i / (Arms - 1f) - .5f) * 4.9f;
                for (int j = 0; j < N; j++)
                {
                    float t = j / (N - 1f); var free = b + dir * (j * len) + o * (Mathf.Sin(t * 2.6f) * 1.3f + Mathf.Sin(time * 1.3f + i * 1.7f - j * .5f) * t * .9f) + root.up * (Mathf.Cos(time * .9f + i - j * .4f) * t * .7f);
                    float wa = ahead + fan * Mathf.SmoothStep(0, 1, t * 2.4f) + Mathf.Sin(time * .3f + i) * .1f; var side = u * Mathf.Cos(wa) + w * Mathf.Sin(wa); float an = (52 + t * Mathf.Lerp(18, 153, Mathf.Clamp01(wrap * 1.6f - .6f))) * Mathf.Deg2Rad; var held = ball + (start * Mathf.Cos(an) + side * Mathf.Sin(an)) * (2.12f + .07f * Mathf.Sin(time * 2.2f + i + j * .7f)); if (j == 0) held = b; var at = Vector3.Lerp(free, held, Mathf.SmoothStep(0, 1, wrap * 2.4f)); var off = at - ball; float r = off.magnitude; arm[i].P[j] = r < 2.14f ? ball + off * (2.14f / Mathf.Max(.01f, r)) : at; // round the hull, never through it
                }
                arm[i].Apply();
            }
        }
    }

    /// <summary>A diving suit, new or very old. Origin at the chest, facing +Z.</summary>
    public sealed class SuitBody
    {
        public readonly Transform Root; readonly Transform[] limb = new Transform[4]; readonly Transform head; float phase; readonly bool old; public readonly Transform Glove;

        public SuitBody(Transform parent, bool derelict)
        {
            old = derelict; Root = Kit.Go(derelict ? "The suit" : "Diver", parent).transform; var cloth = Kit.Mat("canvas", .01f, true); var metal = derelict ? Kit.Mat("brass", .015f, true) : Kit.Mat("metal", .05f, true); Color tc = derelict ? new Color(.62f, .60f, .5f) : new Color(2.1f, 1.45f, .45f), mc = derelict ? new Color(.9f, .85f, .75f) : new Color(3.0f, 2.9f, 2.6f);
            var k = new MeshKit().Col(tc); k.Tube(new Vector3(0, -.42f, 0), new Vector3(0, .02f, 0), .27f, .33f, 10, true, false, 2); k.Tube(new Vector3(0, .02f, 0), new Vector3(0, .34f, 0), .33f, .26f, 10, false, false, 2); Kit.Go("body", Root, k.Build(), cloth);
            k = new MeshKit().Col(mc); k.Ball(new Vector3(0, .32f, .02f), new Vector3(.40f, .15f, .33f), 12, 6); k.Tube(new Vector3(0, .36f, 0), new Vector3(0, .5f, 0), .22f, .22f, 12, false); foreach (float x in new[] { -.13f, .13f }) k.Box(new Vector3(x, .08f, .33f), new Vector3(.17f, .22f, .08f)); k.Tube(new Vector3(0, -.40f, 0), new Vector3(0, -.33f, 0), .30f, .30f, 10); k.Box(new Vector3(0, .05f, -.36f), new Vector3(.36f, .46f, .16f)); Kit.Go("corselet", Root, k.Build(), metal);
            head = Kit.Go("helmet", Root, null, null, new Vector3(0, .66f, 0)).transform; k = new MeshKit().Col(mc); k.Ball(Vector3.zero, new Vector3(.285f, .30f, .285f), 14, 10); void Port(Vector3 d, float r) { d.Normalize(); k.Tube(d * .23f, d * .335f, r * 1.22f, r * 1.22f, 12, false); k.Tube(d * .23f, d * .335f, r, r, 12, false, true); k.Tube(d * .325f, d * .338f, r * 1.24f, r * 1.24f, 12, false); }
            Port(Vector3.forward, .125f); Port(new Vector3(1, .1f, .25f), .085f); Port(new Vector3(-1, .1f, .25f), .085f); Port(new Vector3(0, .8f, .6f), .07f); if (derelict) for (int i = -1; i <= 1; i++) { k.Tube(new Vector3(i * .06f, -.1f, .345f), new Vector3(i * .06f + (i == 1 ? .05f : 0), .1f, .345f + (i == 1 ? .06f : 0)), .009f, .009f, 4); } k.Tube(new Vector3(.12f, .1f, -.24f), new Vector3(.17f, .13f, -.36f), .05f, .05f, 6); Kit.Go("dome", head, k.Build(), metal);
            k = new MeshKit().Col(derelict ? new Color(.004f, .004f, .005f) : new Color(1, .82f, .5f)); foreach (var d in new[] { (Vector3.forward, .125f), (new Vector3(1, .1f, .25f).normalized, .085f), (new Vector3(-1, .1f, .25f).normalized, .085f), (new Vector3(0, .8f, .6f).normalized, .07f) }) k.Tube(d.Item1 * .27f, d.Item1 * .30f, d.Item2, d.Item2, 12); Kit.Go("glass", head, k.Build(), Kit.Mat("white", derelict ? 0 : .35f));
            if (derelict) { k = new MeshKit().Col(.8f, .8f, .7f); var rng = new System.Random(4); for (int i = 0; i < 16; i++) { float a = (float)rng.NextDouble() * 6.28f, h = (float)rng.NextDouble() * 1.4f - .7f; var o = new Vector3(Mathf.Cos(a), h, Mathf.Sin(a) - .3f).normalized; k.Tube(o * .27f, o * (.31f + (float)rng.NextDouble() * .07f), .035f, .012f, 5); } Kit.Go("barnacles", head, k.Build(), Kit.Mat("bone", 0, true)); } else Kit.Go("lamp", head, new MeshKit().Col(1, .95f, .8f).Tube(new Vector3(.2f, .27f, .12f), new Vector3(.2f, .27f, .3f), .06f, .075f, 8).Build(), Kit.Mat("white", 1.3f));
            for (int i = 0; i < 4; i++)
            {
                bool leg = i >= 2; int s = i % 2 * 2 - 1; limb[i] = Kit.Go(leg ? "leg" : "arm", Root, null, null, leg ? new Vector3(s * .15f, -.40f, 0) : new Vector3(s * .34f, .22f, 0)).transform; k = new MeshKit().Col(tc);
                if (leg) { k.Tube(Vector3.zero, new Vector3(s * .02f, -.38f, .03f), .15f, .125f, 8, true, false, 2); k.Tube(new Vector3(s * .02f, -.38f, .03f), new Vector3(s * .02f, -.70f, 0), .125f, .115f, 8, true, false, 2); } else { k.Tube(Vector3.zero, new Vector3(s * .08f, -.30f, .02f), .125f, .10f, 8, true, false, 2); k.Tube(new Vector3(s * .08f, -.30f, .02f), new Vector3(s * .06f, -.58f, .14f), .10f, .085f, 8, true, false, 2); } Kit.Go("cloth", limb[i], k.Build(), cloth);
                k = new MeshKit().Col(mc); if (leg) { k.Box(new Vector3(s * .02f, -.80f, .06f), new Vector3(.22f, .18f, .38f)); k.Tube(new Vector3(s * .02f, -.71f, 0), new Vector3(s * .02f, -.67f, 0), .13f, .13f, 8); } else { k.Tube(new Vector3(s * .06f, -.55f, .13f), new Vector3(s * .06f, -.60f, .15f), .10f, .10f, 8); k.Col(mc * .55f).Ball(new Vector3(s * .06f, -.68f, .18f), new Vector3(.075f, .11f, .075f), 7, 5); } Kit.Go("fittings", limb[i], k.Build(), metal);
            }
            Glove = Kit.Go("glove", limb[1], null, null, new Vector3(.06f, -.78f, .2f)).transform; Root.gameObject.SetActive(false);
        }

        /// <param name="gait">0 floating, 1 walking, 2 reaching out with both arms, 3 working with one hand, 4 falling limp</param>
        public void Tick(bool on, Vector3 chest, Quaternion rot, int gait, float speed, float dt, float nod = 0)
        {
            if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on); if (!on) return; phase += dt * speed; float t = Time.time, s = Mathf.Sin(phase); Root.SetPositionAndRotation(chest, rot); Quaternion A(float x, float z = 0) => Quaternion.Euler(x, 0, z); Quaternion l, r, ll, lr;
            switch (gait)
            {
                case 1: l = A(-34 + s * 14, -4); r = A(-26 - s * 14, 4); ll = A(-s * 27); lr = A(s * 27); break; case 2: l = A(-92 + Mathf.Sin(t * 5) * 9, 6); r = A(-84 + Mathf.Sin(t * 6.1f) * 11, -6); ll = A(6); lr = A(-9); break;
                case 3: l = A(-30, -14); r = A(-84 + Mathf.Sin(t * 21) * 2, -10); ll = A(18 + Mathf.Sin(t * 1.2f) * 6); lr = A(8 - Mathf.Sin(t * 1.4f) * 6); break; case 4: l = A(-150 + s * 9, -25); r = A(-140 - s * 9, 25); ll = A(-22, -8); lr = A(-14, 8); break;
                default: l = A(-38 + Mathf.Sin(t * 1.7f) * 14, -30); r = A(-38 + Mathf.Sin(t * 1.7f + 1) * 14, 30); ll = A(14 + Mathf.Sin(t * 2.3f) * 17); lr = A(14 - Mathf.Sin(t * 2.3f) * 17); break;
            }
            float k = 1 - Mathf.Exp(-dt * 9); limb[0].localRotation = Quaternion.Slerp(limb[0].localRotation, l, k); limb[1].localRotation = Quaternion.Slerp(limb[1].localRotation, r, k); limb[2].localRotation = Quaternion.Slerp(limb[2].localRotation, ll, k); limb[3].localRotation = Quaternion.Slerp(limb[3].localRotation, lr, k);
            head.localRotation = Quaternion.Euler(nod + (old ? 14 : 0), old && gait == 1 ? Mathf.Sin(phase * .5f) * 7 : 0, old ? 9 + s * 3 : 0);
        }
    }
}
