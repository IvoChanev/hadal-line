using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Everything small that lives, blows or watches down there. Only pictures: the rules are in WorldGen and Sim.</summary>
    public abstract class Life
    {
        protected static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        protected static float Rnd(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();
        /// <param name="t">The dive's own clock, smoothed, so both players see the same thing at the same moment.</param>
        public abstract void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt);
        public virtual void Lights(Vector3 ball, List<HLight> l) { }
    }

    /// <summary>Soft lanterns with a sting. The glow is how you see them coming.</summary>
    public sealed class JellySwarm : Life
    {
        sealed class One { public Jelly J; public GameObject Go; public Transform Bell; public MeshRenderer[] Skins; public float Hot, Beat; public Vector3 At; }
        static readonly Color[] tint = { new Color(1.0f, .38f, .72f), new Color(.35f, .85f, 1.0f), new Color(1.0f, .68f, .30f), new Color(.66f, .45f, 1.0f) };
        readonly List<One> all = new List<One>(); readonly Material[] bell = new Material[4], core = new Material[4]; readonly Material hotBell, hotCore; float now;

        public JellySwarm(Transform parent, WorldGen w)
        {
            var root = Kit.Go("Jellyfish", parent).transform; for (int i = 0; i < 4; i++) { bell[i] = Kit.Blend(Kit.Tex("glass"), new Color(tint[i].r, tint[i].g, tint[i].b, .62f), .42f, false); core[i] = Kit.Mat(Kit.Tex("coral"), 1.5f); core[i].SetColor("_Color", tint[i]); core[i].SetFloat("_FogAmount", .8f); }
            hotBell = Kit.Blend(Kit.Tex("white"), new Color(.8f, .95f, 1, .9f), 1.6f, false); hotCore = Kit.Mat(Kit.Tex("white"), 3); var cap = new Mesh[3]; var heart = new Mesh[3]; for (int i = 0; i < 3; i++) Shapes(i, out cap[i], out heart[i]);
            foreach (var j in w.Jellies) { int v = j.Size > 1.1f ? j.Kind % 2 : 2; var o = new One { J = j, Go = Kit.Go("jelly", root), Beat = Rnd(new System.Random(all.Count), .8f, 1.3f) / (.5f + j.Size * .5f) }; o.Bell = Kit.Go("bell", o.Go.transform, cap[v], bell[j.Kind]).transform; var h = Kit.Go("heart", o.Go.transform, heart[v], core[j.Kind]); o.Skins = new[] { o.Bell.GetComponent<MeshRenderer>(), h.GetComponent<MeshRenderer>() }; o.Go.transform.localScale = Vector3.one * j.Size; o.Go.transform.localRotation = Quaternion.Euler(0, j.Phase * 57, 0); o.Go.SetActive(false); all.Add(o); }
        }
        /// <summary>Unit size: the bell is one across, the threads hang three and a half down. 0 and 1 are the big ones, 2 is a small one with less to draw.</summary>
        static void Shapes(int v, out Mesh cap, out Mesh heart)
        {
            var up = new Vector3(-90, 0, 0); int seg = v == 2 ? 9 : 16; var k = new MeshKit().At(Vector3.zero, up); k.Ball(Vector3.zero, new Vector3(1, 1, v == 1 ? .62f : .88f), seg, v == 2 ? 4 : 7, 0, 98); k.Col(1.5f, 1.5f, 1.5f); for (int i = 0; i < seg; i++) { float a = i * 6.28319f / seg, b = a + 6.28319f / seg, m = (a + b) / 2; k.Quad(new Vector3(Mathf.Cos(a), Mathf.Sin(a), -.12f), new Vector3(Mathf.Cos(b), Mathf.Sin(b), -.12f), new Vector3(Mathf.Cos(m) * .92f, Mathf.Sin(m) * .92f, -.42f), new Vector3(Mathf.Cos(m) * .92f, Mathf.Sin(m) * .92f, -.42f), new Vector3(Mathf.Cos(m), Mathf.Sin(m), 0), new Rect(0, 0, .5f, .5f)); }
            k.At(Vector3.zero).Col(.8f, .8f, .9f); k.Root = 0; k.Sway = .11f; int arms = v == 2 ? 3 : 5; for (int i = 0; i < arms; i++) { float a = i * 6.28319f / arms; var side = new Vector3(Mathf.Cos(a + 1.57f), 0, Mathf.Sin(a + 1.57f)); for (int j = 0; j < 6; j++) { Vector3 P(int n) => new Vector3(Mathf.Cos(a + n * .2f), 0, Mathf.Sin(a + n * .2f)) * (.26f - n * .012f) + Vector3.down * (.12f + n * .34f); float w0 = .20f * (1 - j / 7f), w1 = .20f * (1 - (j + 1) / 7f); k.Quad(P(j) - side * w0, P(j + 1) - side * w1, P(j + 1) + side * w1, P(j) + side * w0, Vector3.forward, new Rect(0, 0, 1, 1)); } } cap = k.Build();
            k = new MeshKit { Root = 0, Sway = .11f }; int threads = v == 2 ? 7 : 16; for (int i = 0; i < threads; i++) { float a = i * 6.28319f / threads, len = 2.2f + (i * 7 % 5) * .3f; Vector3 p = new Vector3(Mathf.Cos(a) * .9f, -.1f, Mathf.Sin(a) * .9f); int parts = v == 2 ? 3 : 5; for (int j = 0; j < parts; j++) { var q = p + new Vector3(Mathf.Sin(j * 2.1f + i) * .07f, -len / parts, Mathf.Cos(j * 1.7f + i) * .07f); k.Tube(p, q, .017f, .013f, 3, false); p = q; } }
            k.Sway = 0; k.At(new Vector3(0, .22f, 0), up).Col(1.2f, 1.2f, 1.2f); for (int i = 0; i < 4; i++) { float a = i * 1.5708f + .4f; k.Ball(new Vector3(Mathf.Cos(a) * .3f, Mathf.Sin(a) * .3f, .05f), new Vector3(.2f, .2f, .10f), 8, 4); } heart = k.Build();
        }
        public void Zapped(int i) { if (i >= 0 && i < all.Count) all[i].Hot = 1; }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            now = t; foreach (var o in all)
            {
                o.At = o.J.At(t); float d = (o.At - eye).sqrMagnitude; bool on = d < 78 * 78; Show(o.Go, on); if (!on) continue; o.Go.transform.position = o.At; float beat = Mathf.Sin(t * 2.2f * o.Beat + o.J.Phase), sq = Mathf.Max(0, beat); o.Bell.localScale = new Vector3(1 - sq * .16f, 1 + sq * .20f, 1 - sq * .16f);
                bool was = o.Hot > 0; o.Hot = Mathf.MoveTowards(o.Hot, 0, dt * 1.3f); bool hot = o.Hot > 0 && Mathf.Repeat(Time.time * 15, 1) < .6f; if (was || hot) { o.Skins[0].sharedMaterial = hot ? hotBell : bell[o.J.Kind]; o.Skins[1].sharedMaterial = hot ? hotCore : core[o.J.Kind]; }
            }
        }
        public override void Lights(Vector3 ball, List<HLight> l)
        {
            One a = null; float best = 18 * 18; foreach (var o in all) { float d = (o.At - ball).sqrMagnitude / Mathf.Max(.3f, o.J.Size); if (d < best) { best = d; a = o; } } if (a == null) return; l.Add(HLight.Point(a.At, 5 + a.J.Size * 4.5f, (a.Hot > 0 ? new Color(1.6f, 2.2f, 3) : tint[a.J.Kind] * (.8f + .25f * Mathf.Sin(now * 2.2f * a.Beat + a.J.Phase))) * .9f));
        }
    }

    /// <summary>Chimneys that breathe. First the glow and the pebbles, then the steam.</summary>
    public sealed class VentField : Life
    {
        sealed class One { public Vent V; public GameObject Steam; public Transform Embers; public Material Glow; public bool Was, Warned; public float F, R; }
        readonly List<One> all = new List<One>(); public System.Action<Vector3, bool> Heard;
        public VentField(Transform parent, WorldGen w)
        {
            var root = Kit.Go("Vents", parent).transform; var rock = Kit.Mat("rock", .03f, true); var white = Kit.Blend(Kit.Tex("jet"), new Color(1, .93f, .86f, .75f), .42f, false); white.SetVector("_Scroll", new Vector4(.1f, -3.4f, 0, 0));
            var col = new MeshKit().Col(1, .9f, .8f); col.Tube(new Vector3(0, -.2f, 0), new Vector3(0, 5, 0), .42f, 1.1f, 9, false, false, 5, 4); col.Col(.8f, .74f, .7f).Tube(new Vector3(0, 5, 0), new Vector3(.4f, Vent.Reach, 0), 1.1f, 3.3f, 9, false, false, 7, 6); col.Col(1.1f, .8f, .5f).Tube(new Vector3(0, -.2f, 0), new Vector3(0, 7, 0), .2f, .55f, 6, false, false, 5, 5); var column = col.Build();
            var em = new MeshKit(); var er = new System.Random(4); for (int i = 0; i < 26; i++) { em.Col(1.4f, .5f + (float)er.NextDouble() * .4f, .12f); em.Ball(new Vector3(Rnd(er, -.7f, .7f), Rnd(er, 0, 2.6f), Rnd(er, -.7f, .7f)), Vector3.one * Rnd(er, .02f, .06f), 4, 3); } var embers = em.Build();
            int n = 0; foreach (var v in w.Vents)
            {
                var r = new System.Random(w.Seed + n++); var o = new One { V = v, Glow = Kit.Mat(Kit.Tex("coral"), .8f) }; var g = Kit.Go("vent", root, null, null, v.Pos).transform; float z = v.Size; var k = new MeshKit(); var tone = w.B.Rock; float down = -z * 3f - .8f;
                k.Col(tone * .85f).Tube(new Vector3(0, down, 0), new Vector3(0, -.05f, 0), 1.7f * z, .62f * z, 10, false, false, 5, 2); k.Col(tone * 1.15f).Tube(new Vector3(0, -.12f, 0), new Vector3(0, .1f, 0), .72f * z, .66f * z, 10, false); k.Col(tone * .3f).Tube(new Vector3(0, -.9f, 0), new Vector3(0, .1f, 0), .30f * z, .60f * z, 10, false, true); for (int i = 0; i < 10; i++) { float a0 = i * .62832f, a1 = a0 + .62832f; Vector3 A(float a, float q) => new Vector3(Mathf.Cos(a) * q * z, .1f, Mathf.Sin(a) * q * z); k.Col(tone * 1.1f).Quad(A(a0, .59f), A(a0, .67f), A(a1, .67f), A(a1, .59f), Vector3.up, new Rect(0, 0, .3f, .3f)); }
                for (int i = 0; i < 7; i++) { float a = Rnd(r, 0, 6.28f), q = Rnd(r, 1.2f, 2.6f) * z; k.Col(tone * Rnd(r, .6f, 1.1f)).Ball(new Vector3(Mathf.Cos(a) * q, down + .9f, Mathf.Sin(a) * q), Vector3.one * Rnd(r, .3f, .8f), 6, 4); } for (int i = 0; i < 5; i++) { float a = Rnd(r, 0, 6.28f), y = Rnd(r, down + 1, -.5f), q = Mathf.Lerp(1.7f, .62f, (y - down) / -down) * z; var at = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); k.Col(1.3f, 1.0f, .35f).Ball(at, new Vector3(.16f, .12f, .16f), 6, 4); } Kit.Go("chimney", g, k.Build(), rock); var vein = new MeshKit(); for (int i = 0; i < 6; i++) { float a = i * 1.047f + Rnd(r, -.3f, .3f), y = -.1f; Vector3 On(float yy, float aa) { float q = Mathf.Lerp(.63f, 1.72f, yy / down) * z; return new Vector3(Mathf.Cos(aa) * q, yy, Mathf.Sin(aa) * q); } var a0 = On(y, a); for (int j = 0; j < 6; j++) { y -= Rnd(r, .25f, .6f) * z; a += Rnd(r, -.35f, .35f); var a1 = On(y, a); vein.Col(1.3f, 1.0f - j * .1f, 1).Tube(a0, a1, .055f - j * .007f, .048f - j * .007f, 4, false); a0 = a1; } } Kit.Go("veins", g, vein.Build(), o.Glow);
                o.Glow.SetColor("_Color", new Color(1, .42f, .10f)); Kit.Go("throat", g, new MeshKit().Col(1.3f, 1.1f, 1).Tube(new Vector3(0, -.52f, 0), new Vector3(0, -.42f, 0), .44f * z, .44f * z, 10).Build(), o.Glow); o.Steam = Kit.Go("steam", g, column, white); o.Steam.SetActive(false); o.Embers = Kit.Go("embers", g, embers, Kit.Mat("white", 1.8f)).transform; o.Embers.gameObject.SetActive(false); all.Add(o);
            }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            foreach (var o in all)
            {
                o.F = o.V.Force(t); o.R = o.V.Rumble(t); bool near = (o.V.Pos - eye).sqrMagnitude < 85 * 85; if (o.R > 0 && !o.Warned && near) Heard?.Invoke(o.V.Pos, false); o.Warned = o.R > 0; if (o.F > 0 && !o.Was && near) Heard?.Invoke(o.V.Pos, true); o.Was = o.F > 0; bool on = o.F > .01f && near; Show(o.Steam, on); if (on) { o.Steam.transform.localScale = new Vector3((.7f + .3f * o.F) * Random.Range(.92f, 1.08f), Mathf.Lerp(.2f, 1, o.F), (.7f + .3f * o.F) * Random.Range(.92f, 1.08f)); o.Steam.transform.localRotation = Quaternion.Euler(0, Time.time * 90, 0); }
                bool hot = (o.R > 0 || o.F > 0) && near; Show(o.Embers.gameObject, hot); if (hot) { o.Embers.localPosition = Vector3.up * Mathf.Repeat(Time.time * (o.F > 0 ? 9 : 1.6f), o.F > 0 ? 7 : 1.6f); o.Embers.localRotation = Quaternion.Euler(0, Time.time * 70, 0); } o.Glow.SetFloat("_Emission", .35f + .2f * Mathf.Sin(t * 1.3f + o.V.Phase) + o.R * 1.6f + o.F * 2);
            }
        }
        public override void Lights(Vector3 ball, List<HLight> l)
        {
            One a = null; float best = 1e9f; foreach (var o in all) { float d = (o.V.Pos - ball).magnitude - (o.F + o.R) * 16; if (d < 42 && d < best) { best = d; a = o; } } if (a != null) l.Add(HLight.Point(a.V.Pos + Vector3.up * (1.2f + a.F * 3), 13 + a.F * 14 + a.R * 5, new Color(1.5f, .52f, .14f) * (.55f + a.R * .9f + a.F * 1.5f)));
        }
    }

    /// <summary>Clams as big as the ball. They shut when something comes near, and they are not gentle about it.</summary>
    public sealed class ClamBed : Life
    {
        sealed class One { public Transform Top; public Vector3 At; public float Open, Size; public GameObject Go; public bool Shut; }
        readonly List<One> all = new List<One>(); public System.Action<Vector3> Thud;
        public ClamBed(Transform parent, WorldGen w, List<(Vector3 at, float yaw, float size)> spots)
        {
            var root = Kit.Go("Clams", parent).transform; Mesh Shell(bool top) { var k = new MeshKit(); int n = 14; float s = top ? 1 : -1; Vector3 P(int i, float r, float lift) { float a = Mathf.Lerp(-1.65f, 1.65f, i / (float)n), wave = i % 2 == 0 ? 1 : .86f; return new Vector3(Mathf.Sin(a) * r * wave * 1.15f, s * lift, Mathf.Cos(a) * r * wave * .95f + .35f); } for (int i = 0; i < n; i++) { float[] rr = { .04f, .45f, .8f, 1f }, up = { .34f, .50f, .36f, .02f }; for (int j = 0; j < 3; j++) { float sh = (i % 2 == 0 ? 1.1f : .8f) * (1 - j * .1f); k.Col(1.05f * sh, .82f * sh, .70f * sh).Quad(P(i, rr[j], up[j]), P(i, rr[j + 1], up[j + 1]), P(i + 1, rr[j + 1], up[j + 1]), P(i + 1, rr[j], up[j]), new Vector3(0, s, 0), new Rect(0, 0, 1, 1)); k.Col(1.15f, .95f, 1.05f).Quad(P(i, rr[j], up[j] - .05f), P(i, rr[j + 1], up[j + 1] - .012f), P(i + 1, rr[j + 1], up[j + 1] - .012f), P(i + 1, rr[j], up[j] - .05f), new Vector3(0, -s, 0), new Rect(0, 0, 1, 1)); } } k.Col(.8f, .6f, .5f).Ball(new Vector3(0, s * .10f, -.02f), new Vector3(.34f, .18f, .16f), 9, 5); return k.Build(); }
            var hi = Shell(true); var lo = Shell(false); var flesh = new MeshKit(); for (int i = 0; i < 12; i++) { float a = Mathf.Lerp(-1.5f, 1.5f, i / 11f); flesh.Col(.55f, .22f, .55f).Ball(new Vector3(Mathf.Sin(a) * .85f, .02f, Mathf.Cos(a) * .72f + .35f), new Vector3(.20f, .07f, .16f), 6, 4); } flesh.Col(.75f, .35f, .55f).Ball(new Vector3(0, -.12f, .5f), new Vector3(.75f, .16f, .6f), 12, 6); var meat = flesh.Build(); var pearl = new MeshKit().Col(1.2f, 1.1f, .95f).Ball(new Vector3(0, .12f, .62f), Vector3.one * .17f, 12, 8).Build();
            foreach (var p in spots) { var g = Kit.Go("clam", root, null, null, p.at, Quaternion.Euler(-6, p.yaw, 4)); g.transform.localScale = Vector3.one * p.size; var m = Kit.Mat("coral", .03f, true, true); Kit.Go("lower", g.transform, lo, m); Kit.Go("flesh", g.transform, meat, Kit.Mat("flesh", .28f, true)); Kit.Go("pearl", g.transform, pearl, Kit.Mat("white", .75f)); all.Add(new One { At = p.at, Size = p.size, Go = g, Top = Kit.Go("upper", g.transform, hi, m).transform, Open = 1 }); }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            for (int i = 0; i < all.Count; i++) { var o = all[i]; float d = (o.At - ball.position).magnitude; bool on = d < 75; Show(o.Go, on); if (!on) continue; bool shut = d < 8 + o.Size * 1.6f; if (shut && !o.Shut) Thud?.Invoke(o.At); o.Shut = shut; o.Open = Mathf.MoveTowards(o.Open, shut ? 0 : 1, dt * (shut ? 5 : .16f)); o.Top.localRotation = Quaternion.Euler(-o.Open * (36 + 5 * Mathf.Sin(t * .6f + i)), 0, 0); }
        }
    }

    /// <summary>Small crabs, always going somewhere. They all stop at the same moment when something bigger arrives.</summary>
    public sealed class Crablets : Life
    {
        sealed class One { public GameObject Go; public Vector2 Home; public float Dir, Seed, Size, Walk; public Vector3 At; } readonly List<One> all = new List<One>(); readonly WorldGen w;
        public Crablets(Transform parent, WorldGen gen, List<Vector2> homes)
        {
            w = gen; var root = Kit.Go("Small crabs", parent).transform; var k = new MeshKit().Col(1.5f, .55f, .35f).Ball(new Vector3(0, .34f, 0), new Vector3(.48f, .22f, .34f), 9, 5); k.Col(1.3f, .45f, .3f); foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 4; i++) { float z = -.24f + i * .16f; var a = new Vector3(s * .40f, .32f, z); var b = new Vector3(s * .78f, .52f, z * 1.5f); var c = new Vector3(s * 1.0f, 0, z * 1.9f); k.Tube(a, b, .045f, .035f, 4).Tube(b, c, .035f, .012f, 4); } var e = new Vector3(s * .42f, .36f, .28f); var f = new Vector3(s * .62f, .44f, .60f); k.Tube(e, f, .05f, .05f, 5).Ball(f + new Vector3(-s * .05f, .02f, .14f), new Vector3(.12f, .09f, .17f), 7, 4); } var body = k.Build(); k = new MeshKit().Col(.02f, .02f, .02f); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .12f, .48f, .28f), new Vector3(s * .14f, .62f, .32f), .02f, .04f, 5); var eyes = k.Build();
            var r = new System.Random(gen.Seed); foreach (var h in homes) { var g = Kit.Go("crab", root); Kit.Go("body", g.transform, body, Kit.Mat("coral", .05f, true)); Kit.Go("eyes", g.transform, eyes, Kit.Mat("white")); all.Add(new One { Go = g, Home = h, Seed = Rnd(r, 0, 100), Size = Rnd(r, .28f, .85f) }); g.SetActive(false); }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            bool hush = s.Foe != Foe.None && s.Mode != Mode.Leave; foreach (var o in all)
            {
                bool on = new Vector2(o.Home.x - eye.x, o.Home.y - eye.z).sqrMagnitude < 48 * 48; Show(o.Go, on); if (!on) continue; float go = hush || Mathf.Sin(t * .37f + o.Seed) < -.35f ? 0 : 1; o.Walk += go * dt; float q = o.Walk * .35f + o.Seed; var p = o.Home + new Vector2(Mathf.Sin(q * 1.3f) * 4.5f, Mathf.Sin(q * .9f + 1) * 4.5f); var n = o.Home + new Vector2(Mathf.Sin((q + .03f) * 1.3f) * 4.5f, Mathf.Sin((q + .03f) * .9f + 1) * 4.5f); var d = n - p; var at = new Vector3(p.x, w.Height(p.x, p.y) + (go > 0 ? Mathf.Abs(Mathf.Sin(o.Walk * 17)) * .05f : 0), p.y); if (d.sqrMagnitude > 1e-6f) o.Dir = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 90;
                if (hush) o.Dir = Mathf.Atan2(ball.position.x - at.x, ball.position.z - at.z) * Mathf.Rad2Deg; o.Go.transform.SetPositionAndRotation(at, Quaternion.Slerp(o.Go.transform.rotation, Quaternion.FromToRotation(Vector3.up, w.Normal(p.x, p.y)) * Quaternion.Euler(0, o.Dir, go * Mathf.Sin(o.Walk * 17) * 5), dt * 6)); o.Go.transform.localScale = Vector3.one * o.Size;
            }
        }
    }

    /// <summary>They kneel with their backs to you. Look away, and they do not.</summary>
    public sealed class Watchers : Life
    {
        sealed class One { public Transform T; public float Home, Turned; public bool Seen; } readonly List<One> all = new List<One>(); public System.Action<Vector3> Moved;
        public Watchers(Transform parent, List<(Vector3 at, float yaw, float size)> spots)
        {
            var root = Kit.Go("The congregation", parent).transform; var k = new MeshKit().Col(1.0f, .97f, 1.05f); k.Tube(new Vector3(0, -.3f, -.1f), new Vector3(0, 1.0f, -.05f), 1.0f, .55f, 10, false, false, 3); k.Tube(new Vector3(0, 1.0f, -.05f), new Vector3(0, 1.85f, .08f), .55f, .36f, 10, true, false, 2); k.Ball(new Vector3(0, .15f, .75f), new Vector3(.75f, .35f, .7f), 10, 5); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .42f, 1.65f, .05f), new Vector3(s * .48f, 1.10f, .45f), .17f, .14f, 7); k.Tube(new Vector3(s * .48f, 1.10f, .45f), new Vector3(s * .06f, 1.45f, .72f), .14f, .08f, 7); k.Tube(new Vector3(s * .05f, 1.38f, .72f), new Vector3(s * .02f, 1.78f, .78f), .06f, .025f, 5); }
            for (int i = 0; i < 12; i++) { float a = Mathf.Lerp(-2.45f, 2.45f, i / 12f) + 1.5708f, b = Mathf.Lerp(-2.45f, 2.45f, (i + 1) / 12f) + 1.5708f; Vector3 F(float q, float r, float z) => new Vector3(Mathf.Cos(q) * r, 2.18f + Mathf.Sin(q) * r * 1.2f, z); k.Quad(F(a, .29f, .36f), F(a, .38f, .30f), F(b, .38f, .30f), F(b, .29f, .36f), Vector3.forward, new Rect(0, 0, .3f, .3f)); k.Quad(F(a, .38f, .30f), F(a, .36f, -.12f), F(b, .36f, -.12f), F(b, .38f, .30f), new Vector3(Mathf.Cos((a + b) / 2), Mathf.Sin((a + b) / 2), 0), new Rect(0, 0, .5f, .5f)); } k.Ball(new Vector3(0, 2.2f, -.10f), new Vector3(.37f, .44f, .30f), 10, 7); var robe = k.Build();
            k = new MeshKit().Col(.004f, .003f, .006f).Ball(new Vector3(0, 2.19f, .06f), new Vector3(.31f, .38f, .24f), 10, 7); var face = k.Build(); k = new MeshKit().Col(.7f, .8f, 1.5f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .10f, 2.24f, .27f), Vector3.one * .018f, 5, 4); var glint = k.Build(); int n = 0;
            foreach (var p in spots) { var t = Kit.Go("statue", root, null, null, p.at, Quaternion.Euler(0, p.yaw, 0)).transform; t.localScale = Vector3.one * p.size; Kit.Go("robe", t, robe, Kit.Mat("stone", .01f, true)); Kit.Go("no face", t, face, Kit.Mat("white")); if (n++ % 3 == 0) Kit.Go("glint", t, glint, Kit.Mat("white", 1.1f)); all.Add(new One { T = t, Home = p.yaw }); }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            foreach (var o in all)
            {
                var d = o.T.position + Vector3.up * 1.6f - eye; float m = d.magnitude; bool near = m < 70; if (o.T.gameObject.activeSelf != near) o.T.gameObject.SetActive(near); if (!near) { o.T.rotation = Quaternion.Euler(0, o.Home, 0); o.Seen = false; continue; }
                bool looking = Vector3.Angle(gaze, d) < 48; if (looking) { if (o.Turned > .5f && m < 26) { Moved?.Invoke(o.T.position); o.Turned = 0; } o.Seen = true; continue; } if (!o.Seen || m > 55) continue; // it has been looked at, and now nobody is watching
                o.T.rotation = Quaternion.Euler(0, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg, 0); o.Turned = 1;
            }
        }
        Vector3 gaze = Vector3.forward; public void Gaze(Vector3 forward) => gaze = forward;
    }

    /// <summary>Lids in the rock. They open when the ball goes by, and they follow it.</summary>
    public sealed class WallEyes : Life
    {
        sealed class One { public Transform T, Ball, Up, Low; public float Open; } readonly List<One> all = new List<One>();
        public WallEyes(Transform parent, List<(Vector3 at, Vector3 face, float size)> spots)
        {
            var root = Kit.Go("Eyes in the walls", parent).transform; var k = new MeshKit().Col(1.0f, .93f, .80f).Ball(Vector3.zero, Vector3.one, 14, 9); k.Col(.55f, .35f, 1.2f).Ball(new Vector3(0, 0, .52f), new Vector3(.62f, .62f, .52f), 14, 6); k.Col(.004f, .004f, .004f).Ball(new Vector3(0, 0, .74f), new Vector3(.16f, .42f, .33f), 10, 6); var ball = k.Build();
            Mesh Lid(int s) { var q = new MeshKit().Col(.85f, .72f, .80f); for (int j = 0; j < 5; j++) for (int i = 0; i < 12; i++) { Vector3 P(int a, int b) => Quaternion.Euler(0, Mathf.Lerp(-95, 95, a / 12f), 0) * (Quaternion.Euler(-s * b * 19, 0, 0) * Vector3.forward * 1.09f); q.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), P(i, j) + P(i + 1, j + 1), new Rect(0, 0, .4f, .4f)); } return q.Build(); }
            var up = Lid(1); var low = Lid(-1); var rim = new MeshKit().Col(.9f, .85f, 1.0f); for (int i = 0; i < 14; i++) { float a = i * .4488f, b = a + .4488f; rim.Tube(new Vector3(Mathf.Cos(a) * 1.2f, Mathf.Sin(a) * 1.15f, .05f), new Vector3(Mathf.Cos(b) * 1.2f, Mathf.Sin(b) * 1.15f, .05f), .24f, .24f, 6, false); } var ring = rim.Build();
            foreach (var p in spots) { var o = new One { T = Kit.Go("eye", root, null, null, p.at, Quaternion.LookRotation(p.face)).transform }; o.T.localScale = Vector3.one * p.size; Kit.Go("socket", o.T, ring, Kit.Mat("rock", 0, true)); o.Ball = Kit.Go("ball", o.T, ball, Kit.Mat("white", .22f, true)).transform; var skin = Kit.Mat("flesh", .01f, true, true); o.Up = Kit.Go("lid", o.T, up, skin).transform; o.Low = Kit.Go("lid", o.T, low, skin).transform; all.Add(o); }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            for (int i = 0; i < all.Count; i++) { var o = all[i]; var d = ball.position - o.T.position; float m = d.magnitude; if (m > 60) { if (o.T.gameObject.activeSelf) o.T.gameObject.SetActive(false); o.Open = 0; continue; } if (!o.T.gameObject.activeSelf) o.T.gameObject.SetActive(true); bool on = m < 25 && Mathf.Repeat(t * .21f + i * .37f, 1) > .05f; o.Open = Mathf.MoveTowards(o.Open, on ? 1 : 0, dt * (on ? .9f : 4)); o.Up.localRotation = Quaternion.Euler(-o.Open * 42, 0, 0); o.Low.localRotation = Quaternion.Euler(o.Open * 34, 0, 0); var want = Quaternion.LookRotation(Vector3.RotateTowards(o.T.forward, d.normalized, .75f, 0)); o.Ball.rotation = Quaternion.Slerp(o.Ball.rotation, want, dt * 5); }
        }
    }

    /// <summary>A cloud of small silver fish. It opens round the ball, and it is gone before anything else arrives.</summary>
    public sealed class Shoal : Life
    {
        sealed class One { public Transform T; public Vector3 Home; public float Seed, Away; } readonly List<One> all = new List<One>();
        public Shoal(Transform parent, WorldGen w)
        {
            var root = Kit.Go("Shoals", parent).transform; var r = new System.Random(w.Seed + 3); var meshes = new Mesh[2]; for (int q = 0; q < 2; q++) { var k = new MeshKit(); for (int i = 0; i < 46; i++) { var p = new Vector3(Rnd(r, -3, 3), Rnd(r, -1.4f, 1.4f), Rnd(r, -4, 4)); float s = Rnd(r, .10f, .22f); k.Col(.8f, .95f, 1.1f).Quad(p + new Vector3(0, 0, s * 1.6f), p + new Vector3(0, s * .45f, 0), p + new Vector3(0, 0, -s), p + new Vector3(0, -s * .45f, 0), Vector3.right, new Rect(0, 0, 1, 1)); k.Quad(p + new Vector3(0, 0, -s * .8f), p + new Vector3(0, s * .4f, -s * 1.6f), p + new Vector3(0, -s * .4f, -s * 1.6f), p + new Vector3(0, 0, -s * .8f), Vector3.right, new Rect(0, 0, 1, 1)); } meshes[q] = k.Build(); }
            foreach (var e in w.Edges) for (int i = 2; i < e.Path.Count - 2; i += 6) { var p = e.Path[i]; all.Add(new One { T = Kit.Go("shoal", root, meshes[i % 2], Kit.Mat("metal", .12f, false, true)).transform, Home = new Vector3(p.x, w.Height(p.x, p.y) + Rnd(r, 5, 10), p.y), Seed = Rnd(r, 0, 60) }); }
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            bool hide = s.Foe != Foe.None; foreach (var o in all) { bool on = (o.Home - eye).sqrMagnitude < 60 * 60 && o.Away < 1; Show(o.T.gameObject, on); o.Away = Mathf.MoveTowards(o.Away, hide ? 1 : 0, dt * (hide ? .5f : .1f)); if (!on) continue; float q = t * .23f + o.Seed; Vector3 At(float a) => o.Home + new Vector3(Mathf.Sin(a) * 9, Mathf.Sin(a * 1.7f) * 1.5f, Mathf.Cos(a * .8f) * 9); var p = At(q); var d = p - ball.position; float m = d.magnitude; if (m < 7) p += d / Mathf.Max(.1f, m) * (7 - m); o.T.SetPositionAndRotation(p + Vector3.up * o.Away * 30, Quaternion.LookRotation(At(q + .05f) - At(q))); o.T.localScale = new Vector3(1 + .15f * Mathf.Sin(t * 5 + o.Seed), 1, 1); }
        }
    }

    /// <summary>Every few minutes something goes over that is longer than the canyon is wide. It has never once looked down.</summary>
    public sealed class Drifter : Life
    {
        const float Every = 165, Lasts = 46; const int N = 16; readonly DynTube body; readonly Transform[] fin = new Transform[4]; readonly float phase; bool was; public System.Action Song;
        public Drifter(Transform parent, WorldGen w)
        {
            phase = 60 + w.Seed % 50; var m = Kit.Mat(Kit.Tex("shark"), .012f); m.SetFloat("_FogAmount", .30f); m.SetFloat("_PixelLit", 1); body = new DynTube("Something passing over", parent, m, N, 11, j => { float t = j / (N - 1f); return 7.5f * Mathf.Sqrt(Mathf.Max(.02f, Mathf.Sin(Mathf.Min(1, t * 1.05f + .06f) * 2.6f))) * (1 - t * .55f); }, (j, s) => new Color(.5f, .55f, .62f)); var k = new MeshKit().Col(.5f, .55f, .62f).Ball(new Vector3(0, 0, 8), new Vector3(1.8f, .5f, 9), 9, 5); for (int i = 0; i < 4; i++) fin[i] = Kit.Go("fin", body.Go.transform, k.Build(), m).transform; body.Go.SetActive(false);
        }
        public override void Tick(SimState s, Transform ball, Vector3 eye, float t, float dt)
        {
            float c = Mathf.Repeat(t + phase, Every); int turn = Mathf.FloorToInt((t + phase) / Every); bool on = s.Phase == Phase.Dive && turn > 0 && c < Lasts; Show(body.Go, on); if (on && !was) { Song?.Invoke(); anchor = ball.position; var fw = ball.forward; fw.y = 0; way = Quaternion.Euler(0, turn % 2 == 0 ? 78 : -78, 0) * fw.normalized; ahead = fw.normalized * 54; } was = on; if (!on) return;
            float u = c / Lasts; var dir = way; var side = new Vector3(dir.z, 0, -dir.x); var head = anchor + ahead + dir * Mathf.Lerp(-120, 170, u) + Vector3.up * (13 + Mathf.Sin(u * 3) * 3); for (int j = 0; j < N; j++) body.P[j] = head - dir * (j * 6.2f) + Vector3.up * (Mathf.Sin(t * .7f - j * .45f) * j * .42f); body.Apply();
            for (int i = 0; i < 4; i++) { int j = i < 2 ? 4 : 11; float q = i % 2 * 2 - 1; fin[i].SetPositionAndRotation(body.P[j] + side * (q * (i < 2 ? 6 : 3)), Quaternion.LookRotation(side * q - dir * .6f + Vector3.up * (Mathf.Sin(t * .7f + i / 2) * .45f))); fin[i].localScale = Vector3.one * (i < 2 ? 1 : .55f); }
        }
        Vector3 anchor, way, ahead;
    }
}
