using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Six mouths looking for something soft. They cannot tell glass from skin.</summary>
    public sealed class LampreySwarm
    {
        const int N = 9; public readonly GameObject Go; readonly DynTube[] body = new DynTube[6]; readonly Transform[] mouth = new Transform[6]; readonly float[] on = new float[6]; float time;
        public LampreySwarm(Transform parent)
        {
            Go = Kit.Go("The lampreys", parent); var skin = Kit.Mat("flesh", .03f, true, true); for (int i = 0; i < 6; i++)
            {
                float r = i < 3 ? .15f : .085f; body[i] = new DynTube("eel", Go.transform, skin, N, 7, j => r * (j == 0 ? .92f : Mathf.Lerp(1.05f, .08f, j / (N - 1f))), (j, s) => s < 3 ? new Color(.75f, .8f, .7f) : new Color(.35f, .42f, .40f));
                mouth[i] = Kit.Go("mouth", Go.transform, Ring(r, 3), Kit.Mat("bone", .22f, false, true)).transform; Kit.Go("gullet", mouth[i], new MeshKit().Col(.45f, .06f, .06f).Ball(new Vector3(0, 0, -.02f), new Vector3(r * .95f, r * .95f, r * .5f), 12, 5).Build(), Kit.Mat("flesh", .25f));
            }
            Go.SetActive(false);
        }
        /// <summary>A round mouth facing +Z: rings of hooked teeth, all pointing in.</summary>
        public static Mesh Ring(float r, int rings)
        {
            var k = new MeshKit(); for (int q = 0; q < rings; q++) { int n = 16 - q * 3; float a0 = q * .2f, rr = r * (1 - q * .27f); for (int i = 0; i < n; i++) { float a = a0 + i * 6.28319f / n; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); k.Col(1.5f, 1.25f, .8f).Tube(o * rr + Vector3.forward * (r * .12f), o * rr * .72f + Vector3.forward * (r * .55f), r * .075f, .001f, 4, false); } }
            k.Col(.9f, .45f, .42f); for (int i = 0; i < 16; i++) { float a = i * .3927f, b = a + .3927f; k.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * r, r * .14f, r * .14f, 5, false); } return k.Build();
        }
        public void Tick(bool show, SimState s, Transform ball, float dt)
        {
            if (Go.activeSelf != show) { Go.SetActive(show); for (int i = 0; i < 6; i++) on[i] = 0; } if (!show) return; time += dt; bool press = s.Mode == Mode.Press; for (int i = 0; i < 6; i++)
            {
                int left = SimState.TeethLeft(s.FoeN, i); bool stuck = press && left > 0; on[i] = Mathf.MoveTowards(on[i], stuck ? 1 : 0, dt * (stuck ? 1.2f : .8f)); int f = i < 3 ? 1 : -1; var m = Cabin.MouthAt(i); var home = ball.TransformPoint(new Vector3(m.x * f, m.y, (m.z + .1f) * f)); var outw = ball.TransformDirection(new Vector3(m.x * f * .7f, m.y * .7f + .1f, f)).normalized; float sw = time * 1.7f + i * 1.3f; var side = Vector3.Cross(outw, Vector3.up).normalized;
                var away = s.Mode == Mode.Stalk ? s.FoePos + Quaternion.Euler(0, sw * 40, 0) * Vector3.forward * (1.2f + i * .25f) + Vector3.up * Mathf.Sin(sw) : home + outw * 7 + Vector3.up * Mathf.Sin(sw); var head = Vector3.Lerp(away, home, Mathf.SmoothStep(0, 1, on[i])); if (stuck) head += (Vector3)Random.insideUnitCircle * .004f; var dir = Vector3.Slerp((home - away).normalized, -outw, on[i]);
                mouth[i].SetPositionAndRotation(head, Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, time * (stuck ? 70 : 10))); mouth[i].localScale = Vector3.one * (1 + .1f * Mathf.Sin(time * 9 + i)); float len = i < 3 ? 2.6f : 1.6f; for (int j = 0; j < N; j++) { float t = j / (N - 1f); body[i].P[j] = head - dir * (t * len + .03f) + side * (Mathf.Sin(sw * 3 - t * 6) * t * .45f) + Vector3.up * (Mathf.Cos(sw * 2.3f - t * 4) * t * .3f); } body[i].Apply();
            }
        }
    }

    /// <summary>No eyes. It never needed them. The fans on its head open when it has heard you.</summary>
    public sealed class ListenerBody
    {
        const int N = 14; public readonly GameObject Go; readonly Transform head, jaw; readonly Transform[] fans = new Transform[2]; readonly DynTube body; readonly DynTube[] arm = new DynTube[2]; float time, open; Vector3 pos, dir = Vector3.forward; bool placed;
        public ListenerBody(Transform parent)
        {
            Go = Kit.Go("The listener", parent); var skin = Kit.Mat("skin", .015f, true, true); head = Kit.Go("head", Go.transform).transform; var k = new MeshKit().Col(1.0f, .98f, .92f); k.Ball(new Vector3(0, .1f, 0), new Vector3(.62f, .55f, 1.15f), 14, 9); k.Ball(new Vector3(0, .35f, -.3f), new Vector3(.5f, .45f, .9f), 12, 7); k.Col(.8f, .74f, .7f); foreach (int s in new[] { -1, 1 }) { k.Ball(new Vector3(s * .3f, .22f, .72f), new Vector3(.17f, .12f, .12f), 8, 5); } Kit.Go("skull", head, k.Build(), skin); // two smooth dents where eyes should be
            k = new MeshKit().Col(.4f, .05f, .06f).Ball(new Vector3(0, -.12f, .55f), new Vector3(.36f, .22f, .6f), 10, 6); Kit.Go("throat", head, k.Build(), Kit.Mat("flesh", .05f, true)); k = new MeshKit().Col(1.3f, 1.2f, 1.0f); for (int i = 0; i < 13; i++) { float a = Mathf.Lerp(-1.3f, 1.3f, i / 12f); var p = new Vector3(Mathf.Sin(a) * .42f, -.10f, .35f + Mathf.Cos(a) * .72f); k.Tube(p, p + new Vector3(0, -.26f - i % 3 * .05f, 0), .035f, .002f, 4, false); } Kit.Go("teeth", head, k.Build(), Kit.Mat("bone", .1f));
            jaw = Kit.Go("jaw", head, null, null, new Vector3(0, -.2f, -.1f)).transform; k = new MeshKit().Col(.95f, .92f, .86f).Ball(new Vector3(0, -.1f, .55f), new Vector3(.45f, .14f, .72f), 11, 6); k.Col(1.3f, 1.2f, 1); for (int i = 0; i < 11; i++) { float a = Mathf.Lerp(-1.2f, 1.2f, i / 10f); var p = new Vector3(Mathf.Sin(a) * .38f, -.02f, .5f + Mathf.Cos(a) * .62f); k.Tube(p, p + new Vector3(0, .22f + i % 2 * .07f, 0), .03f, .002f, 4, false); } Kit.Go("lower", jaw, k.Build(), skin);
            for (int i = 0; i < 2; i++) { int s = i * 2 - 1; fans[i] = Kit.Go("fan", head, null, null, new Vector3(s * .5f, .25f, -.35f)).transform; k = new MeshKit(); for (int q = 0; q < 6; q++) { float a = (-20 + q * 26) * Mathf.Deg2Rad, b = a + .45f; Vector3 A = new Vector3(s * Mathf.Cos(a), Mathf.Sin(a), -.25f) * 1.5f, B = new Vector3(s * Mathf.Cos(b), Mathf.Sin(b), -.25f) * 1.5f; k.Col(1.0f, .5f, .48f).Quad(Vector3.zero, A, (A + B) * .47f, B, Vector3.forward, new Rect(0, 0, 1, 1)); k.Col(1.1f, 1, .9f).Tube(Vector3.zero, A, .035f, .01f, 4, false); } Kit.Go("membrane", fans[i], k.Build(), Kit.Mat("flesh", .05f, true, true)); }
            body = new DynTube("body", Go.transform, skin, N, 9, j => j == 0 ? .42f : Mathf.Lerp(.62f, .05f, j / (N - 1f)), (j, s) => j % 2 == 0 ? new Color(.95f, .92f, .86f) : new Color(.72f, .68f, .64f)); for (int i = 0; i < 2; i++) arm[i] = new DynTube("arm", Go.transform, skin, 7, 5, j => Mathf.Lerp(.12f, .03f, j / 6f), (j, s) => new Color(.9f, .86f, .8f)); Go.SetActive(false);
        }
        public void Tick(bool on, Vector3 p, Vector3 d, Vector3 ball, bool heard, float danger, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); placed = false; } if (!on) return; time += dt; if (!placed || (p - pos).sqrMagnitude > 600) { placed = true; pos = p; dir = d; } float s = 1 - Mathf.Exp(-dt * 8); pos = Vector3.Lerp(pos, p, s); dir = Vector3.Slerp(dir, d.normalized, s).normalized; open = Mathf.MoveTowards(open, heard ? 1 : danger * .6f, dt * 2.5f);
            var face = Vector3.Slerp(dir, (ball - pos).normalized, .35f + open * .65f); head.SetPositionAndRotation(pos, Quaternion.LookRotation(face) * Quaternion.Euler(Mathf.Sin(time * 1.1f) * 5, 0, Mathf.Sin(time * .8f) * 14 * (1 - open))); jaw.localRotation = Quaternion.Euler(8 + open * 52, 0, 0); for (int i = 0; i < 2; i++) fans[i].localRotation = Quaternion.Euler(0, (i * 2 - 1) * Mathf.Lerp(62, -8, open) + Mathf.Sin(time * (heard ? 30 : 2)) * 4, 0);
            var right = Vector3.Cross(Vector3.up, dir).normalized; for (int j = 0; j < N; j++) { float t = j / (N - 1f); body.P[j] = pos - face * Mathf.Min(.7f, t * 9) - dir * (t * 9.5f) + right * (Mathf.Sin(time * 2.1f - t * 5) * t * 1.3f) + Vector3.up * (Mathf.Sin(time * 1.3f - t * 3) * t * .7f); } body.Apply();
            for (int i = 0; i < 2; i++) { int q = i * 2 - 1; var a = pos - dir * 1.5f + right * (q * .45f); var hand = Vector3.Lerp(a + right * (q * 1.2f) + Vector3.down * 1.2f + dir * .5f, pos + (ball - pos).normalized * 2.3f + right * (q * .8f), .35f + open * .5f); for (int j = 0; j < 7; j++) { float t = j / 6f; arm[i].P[j] = Vector3.Lerp(a, hand, t) + right * (q * Mathf.Sin(t * 3.14f) * .6f) + Vector3.up * (Mathf.Sin(time * 1.9f + t * 3 + i) * .12f); } arm[i].Apply(); }
        }
    }

    /// <summary>Twelve metres from foot to foot. It lands on the roof and starts opening the tin.</summary>
    public sealed class CrabBody
    {
        public readonly GameObject Go; readonly Transform shell; readonly DynTube[] leg = new DynTube[8]; readonly Transform[] claw = new Transform[4]; float time, hold;
        public CrabBody(Transform parent)
        {
            Go = Kit.Go("The crab", parent); var mat = Kit.Mat("squid", .02f, true, true); shell = Kit.Go("shell", Go.transform).transform; var k = new MeshKit().Col(1.1f, .75f, .6f).Ball(Vector3.zero, new Vector3(1.35f, .75f, 1.5f), 13, 8); k.Col(1.4f, 1.05f, .8f); var rng = new System.Random(8); for (int i = 0; i < 26; i++) { float a = (float)rng.NextDouble() * 6.28f, h = (float)rng.NextDouble() * .9f + .1f; var o = new Vector3(Mathf.Cos(a), h, Mathf.Sin(a)).normalized; k.Tube(Vector3.Scale(o, new Vector3(1.3f, .7f, 1.45f)), Vector3.Scale(o, new Vector3(1.3f, .7f, 1.45f)) + o * .35f, .09f, .01f, 5, false); } Kit.Go("carapace", shell, k.Build(), mat);
            k = new MeshKit().Col(.01f, .01f, .012f); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) k.Ball(new Vector3(s * (.22f + i * .2f), .05f - i * .06f, 1.45f - i * .12f), Vector3.one * (.13f - i * .02f), 8, 5); Kit.Go("eyes", shell, k.Build(), Kit.Mat("white", .02f)); for (int i = 0; i < 8; i++) leg[i] = new DynTube("leg", Go.transform, mat, 7, 6, j => j == 2 || j == 4 ? .17f : Mathf.Lerp(.15f, .05f, j / 6f), (j, s) => j % 2 == 0 ? new Color(1.5f, .8f, .55f) : new Color(.95f, .5f, .4f));
            for (int i = 0; i < 4; i++) { int s = i % 2 * 2 - 1; claw[i] = Kit.Go("claw", Go.transform).transform; k = new MeshKit().Col(1.6f, .85f, .55f); k.Ball(Vector3.zero, new Vector3(.20f, .26f, .17f), 9, 6); foreach (int q in new[] { -1, 1 }) { k.Tube(new Vector3(q * .10f, -.16f, 0), new Vector3(q * .17f, -.42f, .02f), .085f, .06f, 6, false); k.Tube(new Vector3(q * .17f, -.42f, .02f), new Vector3(q * .03f, -.66f, .04f), .06f, .008f, 6, false); } Kit.Go("pincer", claw[i], k.Build(), mat); } Go.SetActive(false);
        }
        public void Tick(bool on, SimState s, Transform ball, Vector3 vel, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); hold = 0; } if (!on) return; time += dt; bool there = s.Mode == Mode.Press; hold = Mathf.MoveTowards(hold, there ? 1 : 0, dt * 1.4f); var c = Vector3.Lerp(ball.position + (s.FoePos - s.Pos), ball.TransformPoint(new Vector3(0, 2.25f, .5f)), hold); bool hurt = s.FoeLit; var jig = hurt ? Random.insideUnitSphere * .07f : Vector3.zero;
            shell.SetPositionAndRotation(c + jig, ball.rotation * Quaternion.Euler(18 + Mathf.Sin(time * 1.3f) * 4, Mathf.Sin(time * .6f) * 10, 0)); for (int i = 0; i < 8; i++)
            {
                float a = (i + .5f) * .7854f, tap = there ? Mathf.Max(0, Mathf.Sin(time * 5 + i * 2.1f)) * .16f : 0; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var root = shell.TransformPoint(new Vector3(o.x * 1.1f, -.1f, o.z * 1.2f)); var foot = Vector3.Lerp(c + ball.rotation * (o * (3.6f + Mathf.Sin(time * 3 + i) * .5f)) + Vector3.down * 2.6f, ball.TransformPoint(new Vector3(o.x * 1.5f, -.75f, o.z * 1.5f) * (1.06f + tap)), hold); var knee = Vector3.Lerp(root, foot, .42f) + ball.rotation * (o * 1.7f) + Vector3.up * .5f;
                for (int j = 0; j < 7; j++) { float t = j / 6f; leg[i].P[j] = (1 - t) * (1 - t) * root + 2 * t * (1 - t) * knee + t * t * foot + jig; } leg[i].Apply();
            }
            for (int i = 0; i < 4; i++) { int f = i < 2 ? 1 : -1, q = i % 2 * 2 - 1; float snap = Mathf.Max(0, Mathf.Sin(time * 3.1f + i * 1.9f)); float w = f > 0 ? .27f : .12f; claw[i].localScale = Vector3.one * (f > 0 ? 1 : .55f); claw[i].SetPositionAndRotation(ball.TransformPoint(new Vector3(q * w * f, Mathf.Lerp(.62f, f > 0 ? .34f : .22f, snap), (1.82f - snap * .06f) * f)) + Vector3.up * ((1 - hold) * 3) + jig, ball.rotation * Quaternion.Euler(f > 0 ? 8 : -8, f > 0 ? 0 : 180, q * f * -14)); }
        }
    }

    /// <summary>The light is the part you are meant to see.</summary>
    public sealed class AnglerBody
    {
        public readonly GameObject Go; readonly Transform fish, jaw, bulb; readonly DynTube rod; readonly Material glow; float time, gape; Vector3 pos; bool placed; public Vector3 LureAt { get; private set; }
        public AnglerBody(Transform parent)
        {
            Go = Kit.Go("The angler", parent); fish = Kit.Go("fish", Go.transform).transform; var skin = Kit.Mat("flesh", .008f, true, true); var k = new MeshKit().Col(.42f, .36f, .34f); k.Ball(new Vector3(0, .3f, -2.4f), new Vector3(1.9f, 1.8f, 2.7f), 14, 9); k.Tube(new Vector3(0, .3f, -4.6f), new Vector3(0, .3f, -7), .9f, .18f, 9, false, false, 3); foreach (int s in new[] { -1, 1 }) k.Quad(new Vector3(s * 1.6f, .1f, -2.6f), new Vector3(s * 3.1f, .7f, -3.6f), new Vector3(s * 2.9f, -.6f, -3.9f), new Vector3(s * 1.6f, -.5f, -3.1f), Vector3.up, new Rect(0, 0, 1, 1)); k.Quad(new Vector3(0, .5f, -6.6f), new Vector3(0, 1.9f, -8.4f), new Vector3(0, -1.3f, -8.4f), new Vector3(0, .1f, -6.6f), Vector3.right, new Rect(0, 0, 1, 1)); Kit.Go("body", fish, k.Build(), skin);
            k = new MeshKit().Col(.30f, .03f, .04f).Ball(new Vector3(0, -.2f, -.7f), new Vector3(1.45f, 1.0f, 1.2f), 12, 7); Kit.Go("throat", fish, k.Build(), Kit.Mat("flesh", .03f, true)); k = new MeshKit().Col(1.5f, 1.45f, 1.2f); Teeth(k, 1.42f, .55f, -1, 15, 1.15f); Kit.Go("teeth", fish, k.Build(), Kit.Mat("bone", .06f, true)); jaw = Kit.Go("jaw", fish, null, null, new Vector3(0, -.45f, -1.3f)).transform; k = new MeshKit().Col(.45f, .38f, .36f).Ball(new Vector3(0, -.35f, .95f), new Vector3(1.55f, .42f, 1.35f), 12, 6); Kit.Go("lower", jaw, k.Build(), skin); k = new MeshKit().Col(1.5f, 1.45f, 1.2f); k.At(new Vector3(0, -.1f, 1.3f)); Teeth(k, 1.36f, 0, 1, 13, 1.45f); Kit.Go("low teeth", jaw, k.Build(), Kit.Mat("bone", .06f, true));
            k = new MeshKit().Col(1, 1, .92f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * 1.15f, 1.25f, -.75f), Vector3.one * .16f, 8, 5); Kit.Go("eyes", fish, k.Build(), Kit.Mat("white", .35f)); rod = new DynTube("rod", Go.transform, skin, 9, 5, j => Mathf.Lerp(.09f, .03f, j / 8f), (j, s) => new Color(.6f, .5f, .45f)); glow = Kit.Mat(Kit.Tex("white"), 1.6f); glow.SetColor("_Color", new Color(.65f, 1, .85f)); glow.SetFloat("_FogAmount", .35f); bulb = Kit.Go("lure", Go.transform, new MeshKit().Ball(Vector3.zero, new Vector3(.24f, .32f, .24f), 10, 7).Build(), glow).transform; Go.SetActive(false);
        }
        /// <summary>Half a circle of needles. Way -1 hangs down, 1 stands up.</summary>
        public static void Teeth(MeshKit k, float r, float y, int way, int n, float len) { for (int i = 0; i < n; i++) { float a = Mathf.Lerp(-1.45f, 1.45f, i / (n - 1f)), l = len * (.45f + .55f * Mathf.Abs(Mathf.Sin(i * 2.4f))); var p = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r * .75f - .2f); k.Tube(p, p + new Vector3(-Mathf.Sin(a) * .12f, way * l, .1f), .055f, .004f, 4, false); } }
        public void Tick(bool on, Vector3 p, Vector3 toBall, bool near, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); placed = false; } if (!on) return; time += dt; if (!placed || (p - pos).sqrMagnitude > 600) { placed = true; pos = p; } pos = Vector3.Lerp(pos, p, 1 - Mathf.Exp(-dt * 7)); var q = Quaternion.LookRotation(toBall.sqrMagnitude > .01f ? toBall : Vector3.forward); LureAt = pos + new Vector3(Mathf.Sin(time * 1.1f) * .25f, Mathf.Sin(time * 1.7f) * .2f, 0); bulb.position = LureAt; bulb.localScale = Vector3.one * (1 + .12f * Mathf.Sin(time * 2.3f)); glow.SetFloat("_Emission", 1.5f + .5f * Mathf.Sin(time * 2.3f));
            fish.SetPositionAndRotation(pos + q * new Vector3(0, -1.9f, -2.6f), q * Quaternion.Euler(0, Mathf.Sin(time * .9f) * 6, 0)); gape = Mathf.MoveTowards(gape, near ? 1 : .35f, dt * .7f); jaw.localRotation = Quaternion.Euler(12 + gape * 34 + Mathf.Sin(time * 1.4f) * 3, 0, 0); Vector3 a = fish.TransformPoint(new Vector3(0, 2.0f, -1.2f)), b = LureAt + Vector3.up * .3f, m = (a + b) * .5f + Vector3.up * 1.6f; for (int j = 0; j < 9; j++) { float t = j / 8f; rod.P[j] = (1 - t) * (1 - t) * a + 2 * t * (1 - t) * m + t * t * b; } rod.Apply();
        }
    }

    /// <summary>They come up out of the mud, and they do not end where arms end.</summary>
    public sealed class HandsBody
    {
        const int Count = 10, N = 10; public readonly GameObject Go; readonly DynTube[] arm = new DynTube[Count]; readonly Transform[] hand = new Transform[Count]; float time, hold; readonly Vector3[] root = new Vector3[Count]; bool placed;
        public HandsBody(Transform parent)
        {
            Go = Kit.Go("The hands", parent); var skin = Kit.Mat("skin", .02f, true, true); var mesh = Horrors.Hand(new Color(.95f, .97f, .92f), false); for (int i = 0; i < Count; i++) { arm[i] = new DynTube("arm", Go.transform, skin, N, 6, j => j == 4 || j == 7 ? .10f : .075f, (j, s) => new Color(.9f, .93f, .88f) * (j % 2 == 0 ? 1 : .85f)); hand[i] = Kit.Go("hand", Go.transform, mesh, skin).transform; hand[i].localScale = Vector3.one * 1.5f; } Go.SetActive(false);
        }
        /// <summary>Where each one holds on, ball-local. The first three are on the big window, two more on the small one.</summary>
        static Vector3 Grip(int i) => i switch { 0 => new Vector3(-.40f, -.30f, 1.70f), 1 => new Vector3(.38f, -.34f, 1.70f), 2 => new Vector3(.05f, -.52f, 1.68f), 3 => new Vector3(-.16f, -.20f, -1.76f), 4 => new Vector3(.18f, -.12f, -1.76f), 5 => new Vector3(.55f, -1.35f, 1.15f), 6 => new Vector3(.25f, -1.45f, 1.05f), 7 => new Vector3(-1.45f, -.95f, .3f), 8 => new Vector3(1.55f, -.85f, -.2f), _ => new Vector3(-.4f, -1.6f, -.7f) };
        public void Tick(bool on, SimState s, Transform ball, WorldGen w, float dt)
        {
            if (Go.activeSelf != on) { Go.SetActive(on); placed = false; hold = 0; } if (!on) return; time += dt; if (!placed) { placed = true; for (int i = 0; i < Count; i++) { float a = i * 2.4f, r = 1.2f + i % 4 * .6f; var p = s.Pos + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); p.y = w.Height(p.x, p.z) - .4f; root[i] = p; } } hold = Mathf.MoveTowards(hold, s.Mode == Mode.Press ? 1 : s.Mode == Mode.Stalk ? .45f : 0, dt * (s.Mode == Mode.Leave ? .6f : .35f));
            for (int i = 0; i < Count; i++)
            {
                bool gone = s.Mode == Mode.Press && i / (float)Count < s.Ward * .9f - .1f; float h = Mathf.SmoothStep(0, 1, Mathf.Clamp01(hold * 1.5f - i * .05f)) * (gone ? .55f : 1); var g = Grip(i); var at = ball.TransformPoint(g); var tip = Vector3.Lerp(root[i] + Vector3.down, at, h) + (h < 1 ? new Vector3(Mathf.Sin(time * 2 + i), Mathf.Cos(time * 1.6f + i), Mathf.Sin(time * 1.3f + i * 2)) * (.35f * (1 - h)) : Vector3.zero); var side = ball.TransformDirection(new Vector3(g.x, 0, g.z)).normalized;
                for (int j = 0; j < N; j++) { float t = j / (N - 1f); arm[i].P[j] = Vector3.Lerp(root[i], tip, t) + side * (Mathf.Sin(t * 3.14f) * (1.1f + .25f * Mathf.Sin(time * 1.2f + i))); } arm[i].Apply(); var inw = (ball.position - tip).normalized; float drum = Mathf.Max(0, Mathf.Sin(time * 6 + i * 1.7f)) * 8; hand[i].SetPositionAndRotation(tip, Quaternion.LookRotation(inw, Vector3.ProjectOnPlane(tip - arm[i].P[N - 2], inw) + Vector3.up * .01f) * Quaternion.Euler(-drum, 0, 0));
            }
        }
    }

    /// <summary>What is at the bottom. Two of them, so that nobody has to miss it.</summary>
    public sealed class Colossus
    {
        readonly Transform[] eye = new Transform[2], ball = new Transform[2], up = new Transform[2], low = new Transform[2]; readonly Material iris; bool placed;
        public Colossus(Transform parent)
        {
            iris = Kit.Mat(Kit.Tex("white"), .5f); iris.SetFloat("_FogAmount", .16f); var lidMat = Kit.Mat(Kit.Tex("flesh"), .05f); lidMat.SetFloat("_FogAmount", .5f); lidMat.SetFloat("_Cull", 0); for (int i = 0; i < 2; i++)
            {
                eye[i] = Kit.Go("the eye", parent).transform; ball[i] = Kit.Go("eyeball", eye[i], new MeshKit().Col(.55f, .50f, .36f).Ball(Vector3.zero, Vector3.one * 22, 26, 18).Build(), iris).transform; var k = new MeshKit().Col(1.0f, .42f, .05f).Ball(new Vector3(0, 0, 9.5f), new Vector3(15, 15, 13), 26, 12); for (int q = 0; q < 60; q++) { float a = q * .10472f, r1 = q % 2 == 0 ? 14 : 11; Vector3 On(float r) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 9.6f + 13 * Mathf.Sqrt(1 - r * r / 225f)); if (q % 3 == 0) k.Col(1.8f, 1.2f, .3f); else k.Col(.4f, .10f, .01f); k.Tube(On(6), On(r1), .42f, .1f, 4, false); } Kit.Go("iris", ball[i], k.Build(), iris);
                Kit.Go("pupil", ball[i], new MeshKit().Col(.002f, .002f, .002f).Ball(new Vector3(0, 0, 14.5f), new Vector3(2.6f, 8.2f, 8.9f), 18, 11).Build(), iris); up[i] = Kit.Go("lid", eye[i], Lid(1), lidMat).transform; low[i] = Kit.Go("lid", eye[i], Lid(-1), lidMat).transform; eye[i].gameObject.SetActive(false);
            }
        }
        static Mesh Lid(int s) { var k = new MeshKit(); for (int j = 0; j < 7; j++) for (int i = 0; i < 22; i++) { Vector3 P(int a, int b) { float yaw = Mathf.Lerp(-100, 100, a / 22f), pit = b / 7f * 100; return Quaternion.Euler(0, yaw, 0) * (Quaternion.Euler(-s * pit, 0, 0) * Vector3.forward * 23.4f); } k.Col(.7f + (i * 7 + j * 3) % 5 * .08f, .55f, .55f).Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), P(i, j), new Rect(0, 0, .7f, .7f)); } return k.Build(); }
        public void Tick(bool on, Vector3 end, Transform view, float k, float dt)
        {
            if (!on) { if (placed) foreach (var e in eye) e.gameObject.SetActive(false); placed = false; return; } if (!placed) { placed = true; float yaw = view.eulerAngles.y; for (int i = 0; i < 2; i++) { eye[i].gameObject.SetActive(true); var d = Quaternion.Euler(i == 0 ? 27 : -26, yaw + i * 180, 0) * Vector3.forward; eye[i].position = end + d * 66; eye[i].rotation = Quaternion.LookRotation(-d); } }
            float open = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - .42f) / .22f)), jit = Mathf.Sin(Time.time * .9f) * 2; iris.SetFloat("_Emission", .12f + open * .55f); for (int i = 0; i < 2; i++) { up[i].localRotation = Quaternion.Euler(-open * 38, 0, 0); low[i].localRotation = Quaternion.Euler(open * 32, 0, 0); ball[i].rotation = Quaternion.Slerp(ball[i].rotation, Quaternion.LookRotation(view.position - eye[i].position) * Quaternion.Euler(jit, jit * .7f + (k < .7f ? 16 : 0), 0), dt * (k < .7f ? 1 : 3)); }
        }
    }

    /// <summary>Bodies and faces that turn up in more than one place, and the ones that jump at you.</summary>
    public sealed class Horrors
    {
        /// <summary>An open hand, palm facing +Z, fingers up. With an arm if it is yours.</summary>
        public static Mesh Hand(Color c, bool sleeve)
        {
            var k = new MeshKit().Col(c); k.Ball(new Vector3(0, 0, 0), new Vector3(.052f, .062f, .022f), 9, 5); for (int i = 0; i < 4; i++) { float x = -.036f + i * .024f, l = i == 0 || i == 3 ? .075f : .095f; Vector3 a = new Vector3(x, .045f, 0), b = new Vector3(x * 1.35f, .045f + l * .55f, .012f), d = new Vector3(x * 1.5f, .045f + l, .036f); k.Tube(a, b, .0125f, .0115f, 5, false); k.Tube(b, d, .0115f, .008f, 5); } k.Tube(new Vector3(.045f, -.02f, 0), new Vector3(.088f, .03f, .025f), .015f, .011f, 5); k.Tube(new Vector3(0, -.05f, 0), new Vector3(0, -.13f, -.01f), .032f, .034f, 7, false); if (sleeve) k.Col(.9f, .8f, .5f).Tube(new Vector3(0, -.12f, -.01f), new Vector3(0, -.42f, -.06f), .045f, .065f, 8); return k.Build();
        }

        /// <summary>Someone who sits very still. Returns the head.</summary>
        public static Transform Stranger(Transform at)
        {
            var k = new MeshKit().Col(.55f, .6f, .62f); k.Tube(Vector3.zero, new Vector3(0, .50f, .01f), .13f, .15f, 9, true, false, 2); k.Tube(new Vector3(0, .50f, .01f), new Vector3(0, .60f, .01f), .14f, .05f, 9, false); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .16f, .46f, 0), new Vector3(s * .20f, .10f, .08f), .045f, .035f, 6); k.Tube(new Vector3(s * .20f, .10f, .08f), new Vector3(s * .07f, .02f, .30f), .035f, .026f, 6); } Kit.Go("clothes", at, k.Build(), Kit.Mat("canvas", .03f)); var h = Kit.Go("head", at, null, null, new Vector3(0, .74f, .02f)).transform; Face(h, new Color(1.0f, 1.03f, 1.0f), .16f, 0, out _); return h;
        }
        /// <summary>A long pale face looking along +Z. Jaw is the part that drops.</summary>
        static void Face(Transform h, Color skin, float glow, int eyes, out Transform jaw, float teeth = 0)
        {
            var mat = Kit.Mat("skin", glow); var k = new MeshKit().Col(skin).Ball(Vector3.zero, new Vector3(.092f, .135f, .105f), 12, 9); k.Tube(new Vector3(0, .01f, .095f), new Vector3(0, -.03f, .118f), .008f, .016f, 5); foreach (int s in new[] { -1, 1 }) k.Col(skin * .72f).Ball(new Vector3(s * .062f, -.045f, .062f), new Vector3(.022f, .045f, .03f), 6, 4); Kit.Go("face", h, k.Build(), mat); k = new MeshKit().Col(.003f, .003f, .003f); if (eyes != 2) foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .038f, .028f, .087f), new Vector3(.026f, .031f, .024f), 9, 6); k.Ball(new Vector3(0, -.078f, .078f), new Vector3(.035f, .05f, .032f), 9, 6); Kit.Go("holes", h, k.Build(), Kit.Mat("white"));
            if (eyes == 1) { k = new MeshKit().Col(1.2f, 1.2f, 1.1f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .038f, .028f, .107f), Vector3.one * .0045f, 5, 4); Kit.Go("glints", h, k.Build(), Kit.Mat("white", 1.4f)); }
            jaw = Kit.Go("jaw", h, null, null, new Vector3(0, -.05f, .01f)).transform; k = new MeshKit().Col(skin * .9f).Ball(new Vector3(0, -.075f, .055f), new Vector3(.052f, .03f, .05f), 9, 5); Kit.Go("chin", jaw, k.Build(), mat); if (teeth > 0) { k = new MeshKit().Col(1.2f, 1.1f, .85f); for (int i = 0; i < 9; i++) { float a = Mathf.Lerp(-1, 1, i / 8f); var p = new Vector3(Mathf.Sin(a) * .036f, -.062f, .098f + (Mathf.Cos(a) - 1) * .03f); k.Tube(p, p + Vector3.down * teeth, .005f, .001f, 4, false); } Kit.Go("teeth", h, k.Build(), Kit.Mat("bone", glow)); k = new MeshKit().Col(1.2f, 1.1f, .85f); for (int i = 0; i < 9; i++) { float a = Mathf.Lerp(-1, 1, i / 8f); var p = new Vector3(Mathf.Sin(a) * .036f, -.058f, .088f + (Mathf.Cos(a) - 1) * .03f); k.Tube(p, p + Vector3.up * teeth, .005f, .001f, 4, false); } Kit.Go("low teeth", jaw, k.Build(), Kit.Mat("bone", glow)); }
        }

        // ------------------------------------------------------------------ jumpscares

        sealed class Scare { public Transform T, Upper, Jaw; public float Drop, From = 1.15f, To = .30f; }
        readonly Transform root; readonly Dictionary<Foe, Scare> made = new Dictionary<Foe, Scare>(); Scare now; float t = 9, len; public bool Active => t < len;
        public Horrors(Transform parent) { root = Kit.Go("nightmares", parent).transform; }

        public void Jump(Foe f, float seconds = .95f) { if (now != null) now.T.gameObject.SetActive(false); if (!made.TryGetValue(f, out now)) made[f] = now = Make(f); now.T.gameObject.SetActive(true); t = 0; len = seconds; }
        public void Stop() { if (now != null) now.T.gameObject.SetActive(false); t = 9; len = 0; }

        /// <summary>Straight at your face: a hop out of the dark, then a shaking, biting close-up.</summary>
        public void Tick(Transform cam, float dt)
        {
            if (now == null || t >= len) return; t += dt; if (t >= len) { now.T.gameObject.SetActive(false); return; } float k = t / len, rush = 1 - Mathf.Pow(1 - Mathf.Clamp01(k * 4.5f), 3), z = Mathf.Lerp(now.From, now.To, rush) - k * .03f; var jit = Random.insideUnitSphere * (.012f * rush); now.T.SetPositionAndRotation(cam.TransformPoint(new Vector3(jit.x, jit.y - .01f, z)), cam.rotation * Quaternion.Euler(jit.y * 300, 180 + jit.x * 300, Mathf.Sin(t * 47) * 5)); float bite = Mathf.Abs(Mathf.Sin(t * 15)); if (now.Jaw != null) now.Jaw.localRotation = Quaternion.Euler(now.Drop * (.55f + .45f * bite) * rush, 0, 0); if (now.Upper != null) now.Upper.localRotation = Quaternion.Euler(-now.Drop * .5f * (.55f + .45f * bite) * rush, 0, 0);
        }

        Scare Make(Foe f)
        {
            var s = new Scare { T = Kit.Go("scare " + f, root).transform }; var k = new MeshKit(); Material flesh = Kit.Mat("flesh", .75f), bone = Kit.Mat("bone", .9f), white = Kit.Mat("white", .9f), black = Kit.Mat("white");
            switch (f)
            {
                case Foe.Shark: case Foe.Angler:
                {
                    bool sh = f == Foe.Shark; s.Drop = 40; s.From = 2; s.To = .46f; k.Col(.5f, .05f, .05f).Ball(new Vector3(0, 0, -.16f), new Vector3(.30f, .27f, .16f), 14, 8); Kit.Go("throat", s.T, k.Build(), flesh); s.Upper = Kit.Go("upper", s.T, null, null, new Vector3(0, .05f, -.12f)).transform; s.Jaw = Kit.Go("lower", s.T, null, null, new Vector3(0, -.05f, -.12f)).transform;
                    foreach (int d in new[] { 1, -1 }) { k = new MeshKit().Col(sh ? new Color(1.3f, .5f, .5f) : new Color(.5f, .4f, .38f)); for (int i = 0; i < 14; i++) { float a = Mathf.Lerp(-1.5f, 1.5f, i / 14f), b = Mathf.Lerp(-1.5f, 1.5f, (i + 1) / 14f); k.Tube(new Vector3(Mathf.Sin(a) * .26f, d * .04f, Mathf.Cos(a) * .2f), new Vector3(Mathf.Sin(b) * .26f, d * .04f, Mathf.Cos(b) * .2f), .045f, .045f, 6, false); } if (d > 0) k.Col(sh ? new Color(.5f, .55f, .62f) : new Color(.25f, .2f, .2f)).Ball(new Vector3(0, .13f, .02f), new Vector3(.30f, .10f, .26f), 12, 6); Kit.Go("gum", d > 0 ? s.Upper : s.Jaw, k.Build(), Kit.Mat("flesh", .5f)); k = new MeshKit().Col(1.2f, 1.18f, 1.05f); for (int row = 0; row < 2; row++) for (int i = 0; i < 15; i++) { float a = Mathf.Lerp(-1.35f, 1.35f, i / 14f) + row * .07f, r = 1 - row * .16f, l = (sh ? .075f : .06f + .11f * Mathf.Abs(Mathf.Sin(i * 2.4f))) * (1 - row * .25f); var p = new Vector3(Mathf.Sin(a) * .25f * r, d * .02f, Mathf.Cos(a) * .2f * r + .01f); k.Tube(p, p + new Vector3(-Mathf.Sin(a) * .02f, -d * l, .01f), sh ? .021f : .010f, .001f, 4, false); } Kit.Go("teeth", d > 0 ? s.Upper : s.Jaw, k.Build(), bone); }
                    k = new MeshKit().Col(sh ? new Color(.004f, .004f, .004f) : new Color(1.1f, 1.1f, 1)); foreach (int x in new[] { -1, 1 }) k.Ball(new Vector3(x * .23f, .17f, .10f), Vector3.one * (sh ? .034f : .028f), 8, 6); Kit.Go("eyes", s.Upper, k.Build(), sh ? black : white); break;
                }
                case Foe.Suit: // the port of the helmet, and the man who is still in it
                {
                    s.Drop = 30; s.To = .27f; var inner = Kit.Go("diver", s.T, null, null, new Vector3(0, 0, -.06f)).transform; inner.localScale = Vector3.one * 1.02f; Face(inner, new Color(.62f, .85f, .74f), .75f, 1, out s.Jaw, .02f); k.Col(1.3f, 1.0f, .55f); for (int i = 0; i < 22; i++) { float a = i * .285599f, b = a + .285599f; k.Tube(new Vector3(Mathf.Cos(a) * .19f, Mathf.Sin(a) * .19f, .02f), new Vector3(Mathf.Cos(b) * .19f, Mathf.Sin(b) * .19f, .02f), .032f, .032f, 6, false); if (i % 2 == 0) k.Tube(new Vector3(Mathf.Cos(a) * .19f, Mathf.Sin(a) * .19f, .03f), new Vector3(Mathf.Cos(a) * .19f, Mathf.Sin(a) * .19f, .07f), .013f, .013f, 6); } k.Tube(new Vector3(-.07f, -.18f, .06f), new Vector3(-.05f, .18f, .06f), .008f, .008f, 5); k.Tube(new Vector3(0, 0, -.3f), new Vector3(0, 0, .02f), .3f, .2f, 18, false, true); Kit.Go("helmet", s.T, k.Build(), Kit.Mat("brass", .6f)); break;
                }
                case Foe.Lamprey: s.From = 1.6f; s.To = .36f; Kit.Go("ring", s.T, LampreySwarm.Ring(.24f, 4), bone); k.Col(.55f, .04f, .05f).Ball(new Vector3(0, 0, -.05f), new Vector3(.23f, .23f, .12f), 16, 6); Kit.Go("gullet", s.T, k.Build(), flesh); break;
                case Foe.Squid: // an eye that fills everything, and under it the beak
                {
                    s.Drop = 34; s.From = 2; s.To = .52f; k.Col(.75f, .2f, .22f).Ball(new Vector3(0, .08f, -.12f), new Vector3(.40f, .36f, .14f), 16, 8); Kit.Go("skin", s.T, k.Build(), Kit.Mat("squid", .7f)); k = new MeshKit().Col(1.0f, .55f, .1f).Ball(new Vector3(0, .10f, 0), new Vector3(.21f, .21f, .09f), 18, 9); for (int i = 0; i < 28; i++) { float a = i * .2244f; k.Col(.35f, .08f, .01f).Tube(new Vector3(Mathf.Cos(a) * .10f, .10f + Mathf.Sin(a) * .10f, .083f), new Vector3(Mathf.Cos(a) * .19f, .10f + Mathf.Sin(a) * .19f, .042f), .006f, .002f, 4, false); } Kit.Go("iris", s.T, k.Build(), white); Kit.Go("pupil", s.T, new MeshKit().Col(.002f, .002f, .002f).Ball(new Vector3(0, .10f, .035f), new Vector3(.11f, .045f, .07f), 14, 8).Build(), black);
                    s.Upper = Kit.Go("beak", s.T, null, null, new Vector3(0, -.20f, 0)).transform; s.Jaw = Kit.Go("beak", s.T, null, null, new Vector3(0, -.22f, 0)).transform; Kit.Go("horn", s.Upper, new MeshKit().Col(.09f, .06f, .05f).Tube(new Vector3(0, .04f, -.03f), new Vector3(0, -.05f, .16f), .085f, .004f, 8).Build(), Kit.Mat("bone", .5f)); Kit.Go("horn", s.Jaw, new MeshKit().Col(.09f, .06f, .05f).Tube(new Vector3(0, -.05f, -.03f), new Vector3(0, .02f, .13f), .08f, .004f, 8).Build(), Kit.Mat("bone", .5f)); break;
                }
                case Foe.Listener: s.Drop = 62; s.To = .25f; Face(s.T, new Color(1.05f, 1.0f, .92f), .7f, 2, out s.Jaw, .045f); k = new MeshKit().Col(.85f, .8f, .74f); foreach (int x in new[] { -1, 1 }) k.Ball(new Vector3(x * .038f, .03f, .082f), new Vector3(.026f, .018f, .022f), 8, 5); foreach (int x in new[] { -1, 1 }) for (int i = 0; i < 6; i++) { float a = (-30 + i * 24) * Mathf.Deg2Rad, b = a + .42f; k.Col(1.1f, .4f, .4f).Quad(new Vector3(x * .08f, .02f, -.02f), new Vector3(x * (.08f + Mathf.Cos(a) * .26f), .02f + Mathf.Sin(a) * .26f, -.06f), new Vector3(x * (.08f + Mathf.Cos((a + b) / 2) * .24f), .02f + Mathf.Sin((a + b) / 2) * .24f, -.05f), new Vector3(x * (.08f + Mathf.Cos(b) * .26f), .02f + Mathf.Sin(b) * .26f, -.06f), Vector3.forward, new Rect(0, 0, 1, 1)); } Kit.Go("fans", s.T, k.Build(), Kit.Mat("flesh", .7f, false, true)); break;
                case Foe.Crab: // mouthparts, and far too many eyes
                {
                    s.Drop = 26; s.From = 1.7f; s.To = .42f; k.Col(1.3f, .55f, .38f).Ball(new Vector3(0, .06f, -.10f), new Vector3(.34f, .24f, .12f), 14, 8); Kit.Go("shell", s.T, k.Build(), Kit.Mat("squid", .7f)); k = new MeshKit().Col(.004f, .004f, .004f); for (int i = 0; i < 9; i++) k.Ball(new Vector3((i - 4) * .062f, .15f + Mathf.Sin(i * 2.1f) * .035f, .01f), Vector3.one * (.022f + i % 3 * .009f), 8, 5); Kit.Go("eyes", s.T, k.Build(), black); k = new MeshKit().Col(1.2f, 1.2f, 1.1f); for (int i = 0; i < 9; i++) k.Ball(new Vector3((i - 4) * .062f + .006f, .16f + Mathf.Sin(i * 2.1f) * .035f, .03f + i % 3 * .009f), Vector3.one * .005f, 5, 3); Kit.Go("glints", s.T, k.Build(), white);
                    s.Upper = Kit.Go("mandibles", s.T).transform; s.Jaw = Kit.Go("mandibles", s.T).transform; foreach (int x in new[] { -1, 1 }) { k = new MeshKit().Col(1.6f, .75f, .45f); for (int q = 0; q < 3; q++) { float y = -.02f - q * .07f; k.Tube(new Vector3(x * .20f, y, -.02f), new Vector3(x * .17f, y - .02f, .10f), .035f, .028f, 6); k.Tube(new Vector3(x * .17f, y - .02f, .10f), new Vector3(x * .015f, y - .05f, .16f), .028f, .003f, 6); } Kit.Go("side", x < 0 ? s.Upper : s.Jaw, k.Build(), Kit.Mat("squid", .8f)); } break;
                }
                case Foe.Passenger: s.Drop = 74; s.To = .23f; Face(s.T, new Color(1.05f, 1.08f, 1.05f), .85f, 1, out s.Jaw, .012f); k = new MeshKit().Col(.02f, .02f, .02f); for (int i = 0; i < 16; i++) { float a = Mathf.Lerp(-.4f, 3.54f, i / 15f); var p = new Vector3(Mathf.Cos(a) * .09f, .03f + Mathf.Sin(a) * .11f, -.01f); k.Tube(p, new Vector3(p.x * 1.35f, -.22f - i % 3 * .05f, .02f), .014f, .003f, 4, false); } Kit.Go("wet hair", s.T, k.Build(), black); break;
                case Foe.Hands:
                {
                    s.To = .34f; s.Drop = 40; Face(s.T, new Color(.55f, .62f, .58f), .35f, 0, out s.Jaw); var m = Hand(new Color(1.0f, 1.03f, .98f), false); for (int i = 0; i < 7; i++) { float a = i * .8976f + .3f; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var h = Kit.Go("hand", s.T, m, Kit.Mat("skin", .8f), o * .20f + Vector3.forward * .07f, Quaternion.LookRotation(Vector3.forward, -o)); h.transform.localScale = Vector3.one * 1.25f; Kit.Go("arm", s.T, new MeshKit().Col(.9f, .93f, .88f).Tube(o * .33f + Vector3.forward * .05f, o * .8f, .045f, .06f, 6, false).Build(), Kit.Mat("skin", .55f)); } break;
                }
                default: // your partner, almost
                {
                    s.Drop = 58; s.To = .24f; Face(s.T, new Color(1.2f, .92f, .76f), .7f, 0, out s.Jaw, .03f); k = new MeshKit().Col(1.0f, .35f, .08f).Ball(new Vector3(0, .055f, -.012f), new Vector3(.10f, .10f, .112f), 10, 6); k.Col(.08f, .08f, .08f); foreach (int x in new[] { -1, 1 }) k.Tube(new Vector3(x * .088f, 0, 0), new Vector3(x * .118f, 0, 0), .036f, .036f, 8); Kit.Go("cap and headset", s.T, k.Build(), Kit.Mat("white", .45f)); break;
                }
            }
            s.T.gameObject.SetActive(false); return s;
        }
    }
}
