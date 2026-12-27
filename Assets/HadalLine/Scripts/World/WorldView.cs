using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>One biome and everything in it, built from the same seed on both machines and posed from the shared state.</summary>
    public sealed class WorldView
    {
        public readonly Transform Root; readonly WorldGen w; readonly Transform land, spark0, spark1, flare, net; readonly Material snow; public readonly Surface Top;
        public readonly SharkBody Shark; public readonly SquidBody Squid; public readonly SuitBody Suit; public readonly SuitBody[] Diver = new SuitBody[2]; readonly LampreySwarm lampreys; readonly ListenerBody listener; readonly CrabBody crab; readonly AnglerBody angler; readonly HandsBody hands; readonly Colossus eyes; readonly DynTube[] hose = new DynTube[2]; readonly GameObject boxGo; readonly List<Life> life = new List<Life>(); readonly JellySwarm jellies; readonly VentField vents; readonly Watchers watchers; public readonly Phantoms Phantoms; float clock; Vector3 drift, suitAt, suitDir = Vector3.forward, flareAt; float suitLimp;
        public readonly Vector3[] SparkAt = new Vector3[2]; public Vector3 FlareAt => flareAt; public Vector3 LureAt => angler?.LureAt ?? default;

        public WorldView(Transform parent, WorldGen gen)
        {
            Kit.Outdoors = true; w = gen; Root = new GameObject("Trench").transform; Root.SetParent(parent, false); land = Kit.Go("land", Root).transform; BuildTerrain(); BuildScatter(); new Dressing(land, w, life); if (w.Biome == 0) life.Add(jellies = new JellySwarm(Root, w)); if (w.Biome == 1) life.Add(vents = new VentField(Root, w)); life.Add(new Drifter(Root, w)); Phantoms = new Phantoms(Root, w);
            foreach (var l in life) { if (l is Watchers a) watchers = a; }
            foreach (var s in w.Sites)
                switch (s.Kind)
                {
                    case SiteKind.Specimen: BuildSpecimen(land, s.Pos, w.Creature); break;
                    case SiteKind.Core: BuildVents(s.Pos); break;
                    case SiteKind.Relay: BuildStation(s.Pos); break;
                    case SiteKind.BlackBox: boxGo = BuildWreck(s.Pos); break;
                    case SiteKind.Drop: BuildDrop(); break;
                }
            if (w.HasLandmark) switch (w.Biome) { case 0: BuildShipwreck(w.Landmark); break; case 1: BuildWhale(w.Landmark); break; default: BuildFace(w.Landmark); break; }
            // only what can turn up here
            switch (w.Biome) { case 0: Top = new Surface(Root, w); Suit = new SuitBody(Root, true); lampreys = Biting(Root); break; case 1: Squid = new SquidBody(Root); listener = new ListenerBody(Root); crab = new CrabBody(Root); break; default: angler = new AnglerBody(Root); hands = new HandsBody(Root); eyes = new Colossus(Root); break; }
            Shark = new SharkBody(Root); if (Suit == null) Suit = new SuitBody(Root, true); if (Squid == null) Squid = new SquidBody(Root); // these three also like to be photographed
            Diver[0] = new SuitBody(Root, false, new Color(.8f, 1.35f, 2.2f)); Diver[1] = new SuitBody(Root, false); var sm0 = new MeshKit(); for (int i = 0; i < 9; i++) { var d = Quaternion.Euler(i * 40, i * 77, 0) * Vector3.forward; sm0.Col(1, .95f, .8f).Tube(Vector3.zero, d * .22f, .012f, .002f, 3, false); } var star = sm0.Build();
            for (int i = 0; i < 2; i++) { hose[i] = new DynTube("Air hose", Root, Kit.Mat("white", .03f, true, true), 14, 5, _ => .035f, (a, k) => a % 2 == 0 ? new Color(.75f, .55f, .12f) : new Color(.55f, .4f, .1f)); hose[i].Go.SetActive(false); } spark0 = Kit.Go("spark", Root, star, Kit.Mat("white", 3)).transform; spark1 = Kit.Go("spark", Root, star, Kit.Mat("white", 3)).transform; flare = Kit.Go("flare", Root, star, Kit.Mat("white", 3)).transform; flare.localScale = Vector3.one * 2; Kit.Go("ember", flare, new MeshKit().Col(1, .5f, .15f).Ball(Vector3.zero, Vector3.one * .08f, 7, 5).Build(), Kit.Mat("white", 3)); foreach (var t in new[] { spark0, spark1, flare }) t.gameObject.SetActive(false); net = BuildNet();

            // marine snow
            var rng = new System.Random(3); var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int i = 0; i < 1500; i++) { var p = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()); int b = v.Count; for (int k = 0; k < 3; k++) v.Add(p); uv.Add(new Vector2(-1, -1)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, -1)); tr.Add(b); tr.Add(b + 1); tr.Add(b + 2); }
            var sm = new Mesh(); sm.SetVertices(v); sm.SetUVs(0, uv); sm.SetTriangles(tr, 0); sm.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); snow = new Material(Kit.Load("Snow")); snow.SetColor("_Color", w.Biome == 1 ? new Color(2.2f, .75f, .25f) : w.Biome == 2 ? new Color(.85f, .8f, 1) : new Color(.8f, .9f, .85f)); Kit.Go("Marine snow", Root, sm, snow);
            Kit.Outdoors = false;
        }

        /// <summary>These are the only ones that come into the window frame, right up to the glass.</summary>
        static LampreySwarm Biting(Transform t) { Kit.Outdoors = false; var l = new LampreySwarm(t); Kit.Outdoors = true; return l; }
        /// <summary>The sounds these things make, handed to whoever has the loudspeakers.</summary>
        public void Ears(System.Action<string, Vector3, float, float> play)
        {
            foreach (var l in life) switch (l) { case ClamBed c: c.Thud = p => play("clam", p, .9f, 1); break; case Watchers c: c.Moved = p => play("scrape", p, .8f, 1); break; case VentField c: c.Heard = (p, on) => play(on ? "burst" : "rumble", p, on ? .8f : .7f, on ? .55f : 1); break; case Drifter c: c.Song = () => play("song", default, .8f, 1); break; }
        }
        public void Zapped(int i) => jellies?.Zapped(i);
        /// <summary>The nearest steam, 0 when there is none: how loud the hiss should be, and where from.</summary>
        public float Hiss(SimState s, out Vector3 at) { at = default; float best = 0; foreach (var v in w.Vents) { float k = v.Force(clock) * Mathf.Clamp01(1 - (v.Pos - s.Pos).magnitude / 42); if (k > best) { best = k; at = v.Pos; } } return best; }
        public void LifeLights(SimState s, Vector3 ball, List<HLight> l) { if (s.Phase != Phase.Dive) return; foreach (var x in life) x.Lights(ball, l); }

        // ------------------------------------------------------------------ the ground

        void BuildTerrain()
        {
            const int C = 20; int n = WorldGen.N; var mat = Kit.Mat("rock", 0, true, false, .25f); var tone = w.B.Rock;
            for (int cj = 0; cj < n - 1; cj += C) for (int ci = 0; ci < n - 1; ci += C)
            {
                var k = new MeshKit(); Vector3 P(int i, int j) => new Vector3(i * WorldGen.Cell - WorldGen.Half, w.H[j * n + i], j * WorldGen.Cell - WorldGen.Half);
                for (int j = cj; j < cj + C; j++) for (int i = ci; i < ci + C; i++)
                {
                    Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j); float shade = .8f + WorldGen.Fbm(new Vector2(i * .2f, j * .2f), 77) * .5f; k.Col(tone * shade);
                    float steep = Mathf.Max(Mathf.Abs(a.y - c.y), Mathf.Abs(b.y - d.y)); k.Quad(a, b, c, d, Vector3.up, new Rect(0, 0, 1.3f, 1.3f * Mathf.Clamp(steep / 5f, 1, 4)));
                }
                Kit.Go($"rock {ci},{cj}", land, k.Build("rock"), mat);
            }
        }

        void BuildScatter()
        {
            var rng = new System.Random(w.Seed + 5); float R() => (float)rng.NextDouble(); var rocks = new MeshKit(); var a = new MeshKit(); var b = new MeshKit(); var glow = new MeshKit(); var tone = w.B.Rock; Vector3 G(Vector2 q, float up = 0) => new Vector3(q.x, w.Height(q.x, q.y) + up, q.y); Vector2 Near(Vector2 p, float d) => p + new Vector2(R() - .5f, R() - .5f) * d; bool Clear(Vector2 q) { foreach (var s in w.Sites) if ((new Vector2(s.Pos.x, s.Pos.z) - q).magnitude < (s.Kind == SiteKind.Drop ? 21 : 11)) return false; return true; }
            foreach (var e in w.Edges) for (int pi = 0; pi < e.Path.Count; pi++)
            {
                var p = e.Path[pi]; var along = (e.Path[Mathf.Min(pi + 1, e.Path.Count - 1)] - e.Path[Mathf.Max(pi - 1, 0)]).normalized; var across = new Vector2(-along.y, along.x);
                for (int i = 0; i < 2; i++) { var q = Near(p, 24); float s = .4f + R() * R() * 2.6f, g = .7f + R() * .4f; rocks.At(G(q), new Vector3(R() * 40, R() * 360, R() * 40)).Col(tone * g).Ball(Vector3.zero, new Vector3(s, s * .7f, s * 1.2f), 5, 3); }
                if (w.Biome == 0)
                {
                    // kelp, and what the sea has collected over the years
                    if (R() < .25f) { var q = Near(p, 22); int n = 3 + rng.Next(4); for (int i = 0; i < n; i++) { var c = G(Near(q, 4), -.2f); float h = 4 + R() * 8, ph = R() * 6; for (int j = 0; j < 5; j++) { Vector3 A(float t) => c + new Vector3(Mathf.Sin(ph + t * 4) * t * 1.1f, t * h, Mathf.Cos(ph + t * 3) * t * .8f); var u0 = A(j / 5f); var u1 = A((j + 1) / 5f); a.Col(.22f, .34f, .16f).Tube(u0, u1, .06f, .05f, 4, false); var lf = Quaternion.Euler(0, ph * 57 + j * 130, 0) * Vector3.forward; a.Col(.30f, .46f, .18f).Quad(u1, u1 + lf * .5f + Vector3.up * .35f, u1 + lf * 1.1f + Vector3.up * .1f, u1 + lf * .5f - Vector3.up * .05f, Vector3.up, new Rect(0, 0, .5f, .5f)); } } }
                    if (R() < .16f) b.At(G(Near(p, 12)), new Vector3(R() * 60, R() * 360, 70)).Col(.7f, .5f, .4f).Tube(Vector3.zero, Vector3.up * 3.4f, .75f, .75f, 7, true, false, 2);
                    if (R() < .14f) { var c = G(p + across * 7, -.6f); b.At(c, new Vector3(R() * 14, R() * 360, 62 + R() * 30)).Col(.55f, .42f, .36f); b.Tube(Vector3.zero, Vector3.up * 9, .22f, .13f, 6, true, false, 4); b.Tube(new Vector3(-1.6f, 6, 0), new Vector3(1.6f, 6, 0), .09f, .09f, 5); }
                    if (R() < .10f) { b.At(G(p - across * 6, .2f), new Vector3(20, R() * 360, 24)).Col(.6f, .5f, .45f); b.Tube(Vector3.zero, Vector3.up * 2.6f, .16f, .13f, 6); b.Tube(new Vector3(-.7f, 2.3f, 0), new Vector3(.7f, 2.3f, 0), .1f, .1f, 5); for (int i = -4; i < 4; i++) { float u = i * .3f, z = u + .3f; b.Tube(new Vector3(Mathf.Sin(u) * 1.3f, 1.3f - Mathf.Cos(u) * 1.3f, 0), new Vector3(Mathf.Sin(z) * 1.3f, 1.3f - Mathf.Cos(z) * 1.3f, 0), .14f, .12f, 5); } }
                }
                else if (w.Biome == 1)
                {
                    // the ground is split, and it glows underneath
                    if (R() < .75f) { var q = Near(p, 20); float dir = R() * 6.28f; for (int i = 0; i < 6; i++) { dir += (R() - .5f) * 1.5f; float l = 1 + R() * 1.6f, wd = .10f + R() * .22f; var z = q + new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * l; var sd = new Vector2(-Mathf.Sin(dir), Mathf.Cos(dir)) * wd; if (Clear(q)) glow.Col(1.5f, .42f + R() * .25f, .06f).Quad(G(q - sd, .14f), G(z - sd * .8f, .14f), G(z + sd * .8f, .14f), G(q + sd, .14f), Vector3.up, new Rect(0, 0, 1, 1)); q = z; } }
                    if (R() < .5f) { var q = Near(p, 16); for (int i = 0; i < 8; i++) { var c = G(Near(q, 2.2f), -.2f); var tip = c + new Vector3(R() - .5f, 1.2f + R() * 2.6f, R() - .5f); a.Col(.85f, .78f, .7f).Tube(c, tip, .09f, .07f, 5, false); a.Col(.95f, .10f, .08f).Tube(tip, tip + (tip - c) * .16f, .11f, .02f, 5, false); } }
                    if (R() < .30f) { var q = p + across * (6 + R() * 4) * (R() < .5f ? 1 : -1); if (Clear(q)) { var c = G(q, -.5f); float h = 4 + R() * 9; var lean = new Vector3(R() - .5f, 0, R() - .5f) * 1.6f; rocks.At(Vector3.zero).Col(tone * .8f).Tube(c, c + lean + Vector3.up * h, 1.3f, .45f, 7, false, false, 4); glow.Col(1.4f, .5f, .12f).Tube(c + lean + Vector3.up * (h - .1f), c + lean + Vector3.up * (h + .06f), .38f, .3f, 7); } }
                }
                else
                {
                    // ribs over the road, as if you were already inside something
                    if (pi % 2 == 1 && Clear(p)) { float hw = 9 + R() * 3, h = 15 + R() * 6; foreach (int s in new[] { -1, 1 }) { Vector3 q = G(p + across * (s * hw), -1.5f); for (int j = 1; j <= 7; j++) { float t = j / 7f, an = t * 1.62f; var flat = p + across * (s * hw * Mathf.Cos(an) * (1 + .28f * Mathf.Sin(an * 1.9f))) + along * (Mathf.Sin(t * 3) * 1.2f); var z = new Vector3(flat.x, w.Height(p.x, p.y) + Mathf.Sin(an) * h, flat.y); if (R() < .04f && j > 4) break; a.Col(.95f, .92f, 1.0f).Tube(q, z, Mathf.Lerp(.95f, .28f, (j - 1) / 7f), Mathf.Lerp(.95f, .28f, t), 6, j == 7); q = z; } } }
                    if (R() < .8f) { var q = Near(p, 20); int n = 2 + rng.Next(5); for (int i = 0; i < n; i++) { var c = G(Near(q, 3.4f), -.1f); float h = .8f + R() * 3.4f; var tip = c + new Vector3((R() - .5f) * .8f, h, (R() - .5f) * .8f); a.Col(.35f, .3f, .5f).Tube(c, tip, .05f, .03f, 4, false); glow.Col(R() < .2f ? new Color(1.0f, .5f, .9f) : new Color(.45f, .55f, 1.3f)).Ball(tip, Vector3.one * (.09f + R() * .11f), 6, 4); } }
                    if (R() < .14f) { b.At(G(Near(p, 16), .2f), new Vector3(R() * 80, R() * 360, 0)).Col(.9f, .88f, .95f); b.Ball(Vector3.zero, new Vector3(1.1f, .9f, 1.4f), 8, 6); b.Col(.02f, .02f, .03f); foreach (int s in new[] { -1, 1 }) b.Ball(new Vector3(s * .42f, .15f, 1.12f), Vector3.one * .33f, 7, 5); }
                }
            }
            Kit.Go("boulders", land, rocks.Build(), Kit.Mat("rock", 0, true)); Kit.Go("growth", land, a.Build(), Kit.Mat(w.Biome == 0 ? "canvas" : "bone", 0, w.Biome == 2, w.Biome == 0)); Kit.Go("litter", land, b.Build(), Kit.Mat(w.Biome == 2 ? "bone" : "rust", 0, true)); Kit.Go("glow", land, glow.Build(), Kit.Mat("white", w.Biome == 1 ? 1.1f : .8f));
        }

        /// <summary>The features (stalk, arms, eyes) differ every time.</summary>
        public static GameObject BuildSpecimen(Transform root, Vector3 pos, Species sp)
        {
            var g = Kit.Go("Specimen", root, null, null, pos + Vector3.down * .3f); var k = new MeshKit(); float h = sp.Tall ? 5.6f : 1.3f; k.Col(.95f, .85f, .85f);
            k.Tube(Vector3.zero, Vector3.up * h, sp.Tall ? .55f : 1.5f, sp.Tall ? .4f : 1.25f, 8, true, false, 4); k.Ball(Vector3.up * (h + .5f), sp.Tall ? new Vector3(1.05f, .95f, 1.05f) : new Vector3(1.6f, 1.1f, 1.6f), 9, 5);
            for (int i = 0; i < sp.Arms; i++)
            {
                float a = i * 6.28319f / sp.Arms; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Vector3 p = Vector3.up * (h + .7f) + o * .8f; k.Col(1f, .72f, .72f);
                for (int j = 0; j < 5; j++) { var q = p + o * (.75f - j * .08f) + Vector3.up * (j < 2 ? .75f : j < 3 ? .2f : -.35f); k.Tube(p, q, .24f - j * .035f, .205f - j * .035f, 5, false); p = q; }
                k.Col(1, .95f, .8f).Ball(p, Vector3.one * .2f, 5, 3);
            }
            Kit.Go("body", g.transform, k.Build(), Kit.Mat("flesh", .02f, true));
            if (sp.Eyes)
            {
                var e = new MeshKit(); var pu = new MeshKit().Col(.01f, .01f, .01f); float r = sp.Tall ? .56f : 1.42f, y = h * .55f;
                for (int i = 0; i < 9; i++) { float a = i * 6.28319f / 9; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var p = o * r + Vector3.up * (y + (i % 2) * .75f - .3f); e.Ball(p, Vector3.one * .3f, 7, 5); pu.Ball(p + o * .2f, Vector3.one * .16f, 6, 4); }
                Kit.Go("eyes", g.transform, e.Build(), Kit.Mat("white", .12f)); Kit.Go("pupils", g.transform, pu.Build(), Kit.Mat("white"));
            }
            return g;
        }

        void BuildVents(Vector3 p)
        {
            var k = new MeshKit(); var rng = new System.Random(w.Seed + 9);
            for (int i = 0; i < 7; i++)
            {
                float a = i * .9f, r = i == 0 ? 0 : 2.5f + i * .5f; float x = p.x + Mathf.Cos(a) * r, z = p.z + Mathf.Sin(a) * r, h = i == 0 ? 7 : 2 + (float)rng.NextDouble() * 3.5f; var b = new Vector3(x, w.Height(x, z) - .5f, z);
                k.Col(.75f, .62f, .5f).Tube(b, b + new Vector3(.3f, h, .2f), .95f, .4f, 7, false, false, 3); k.Col(2.2f, .7f, .25f).Tube(b + new Vector3(.3f, h - .1f, .2f), b + new Vector3(.3f, h + .05f, .2f), .34f, .3f, 7);
            }
            Kit.Go("vents", land, k.Build(), Kit.Mat("rock", .06f, true));
        }

        void BuildStation(Vector3 p)
        {
            var g = Kit.Go("Old station", land, null, null, p + Vector3.up * 2.4f, Quaternion.Euler(4, w.Seed % 360, 7)); var k = new MeshKit();
            k.Tube(new Vector3(-4.6f, 0, 0), new Vector3(4.6f, 0, 0), 2.1f, 2.1f, 10, true, false, 4, 4); k.Tube(new Vector3(0, 0, -4), new Vector3(0, 0, 4), 1.6f, 1.6f, 9, true, false, 3, 3); k.Tube(new Vector3(1, 1.5f, 0), new Vector3(1.2f, 7.5f, 0), .16f, .08f, 5, false, false, 4);
            foreach (float x in new[] { -3.4f, 3.4f }) foreach (float z in new[] { -1.8f, 1.8f }) k.Tube(new Vector3(x, -1, z * .6f), new Vector3(x * 1.2f, -5f, z * 1.7f), .2f, .2f, 5, false, false, 2);
            Kit.Go("hull", g.transform, k.Build(), Kit.Mat("rust", 0, true));
            var l = new MeshKit().Col(1, .12f, .05f).Ball(new Vector3(1.2f, 7.6f, 0), Vector3.one * .3f, 6, 4); for (int i = -1; i <= 1; i++) l.Col(.9f, .75f, .35f).Tube(new Vector3(i * 2.6f, .35f, 2.02f), new Vector3(i * 2.6f, .35f, 2.14f), .36f, .36f, 8); Kit.Go("lights", g.transform, l.Build(), Kit.Mat("white", 1.1f));
        }

        GameObject BuildWreck(Vector3 p)
        {
            var k = new MeshKit(); k.At(p + new Vector3(4.6f, .6f, 1), new Vector3(12, 40, 82)).Tube(Vector3.zero, Vector3.up * 8, 1.5f, 1.1f, 8, false, false, 4, 3); k.At(p + new Vector3(-4.5f, 0, -3), new Vector3(20, 80, 30)).Box(Vector3.zero, new Vector3(3, .2f, 2)); Kit.Go("wreck", land, k.Build(), Kit.Mat("rust", 0, true, true));
            return Kit.Go("Black box", land, new MeshKit().At(p + Vector3.up * .35f, new Vector3(8, 30, 0)).Col(1, .45f, .2f).Box(Vector3.zero, new Vector3(1.1f, .6f, .7f)).Build(), Kit.Mat("warn", .5f));
        }

        /// <summary>The hole down. Somebody has marked it with lamps, all the way round, long before you.</summary>
        void BuildDrop()
        {
            var k = new MeshKit(); var g = new MeshKit(); for (int i = 0; i < 10; i++) { float a = i * .62832f; var q = w.Abyss + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 19.5f; var b = new Vector3(q.x, w.Height(q.x, q.y) - .3f, q.y); var t = b + new Vector3(-Mathf.Cos(a) * .5f, 3.4f, -Mathf.Sin(a) * .5f); k.Col(.7f, .7f, .7f).Tube(b, t, .1f, .07f, 5, false, false, 2); g.Col(i % 5 == 3 ? new Color(.2f, .05f, .03f) : new Color(1.2f, .25f, .08f)).Ball(t + Vector3.up * .15f, Vector3.one * .34f, 7, 5); } Kit.Go("posts", land, k.Build(), Kit.Mat("rust", 0, true)); var lit = Kit.Mat(Kit.Tex("white"), 1.3f); lit.SetFloat("_FogAmount", .35f); Kit.Go("lamps", land, g.Build(), lit);
            var dark = Kit.Mat(Kit.Tex("white"), 0); dark.SetFloat("_FogAmount", .30f); var d = new MeshKit().Col(.004f, .005f, .006f); float y = w.Sites[2].Pos.y - 5; for (int i = 0; i < 20; i++) { Vector3 P(int n) { float a = n * .314159f; return new Vector3(w.Abyss.x + Mathf.Cos(a) * 18.6f, y, w.Abyss.y + Mathf.Sin(a) * 18.6f); } var m = new Vector3(w.Abyss.x, y, w.Abyss.y); d.Quad(m, P(i), P(i + 1), m, Vector3.up, new Rect(0, 0, 1, 1)); } Kit.Go("the dark", land, d.Build(), dark);
        }

        void BuildWhale(Vector2 at)
        {
            var g = Kit.Go("Whale fall", land, null, null, new Vector3(at.x, w.Height(at.x, at.y), at.y), Quaternion.Euler(0, w.Seed * 7 % 360, 0)); var k = new MeshKit();
            for (int i = 0; i < 13; i++)
            {
                float z = i * 1.9f - 12, y = .8f + Mathf.Sin(i / 12f * 3.14f) * .8f, r = Mathf.Sin((i + 1.5f) / 14f * 3.14f) * 4.2f; k.Ball(new Vector3(0, y, z), new Vector3(.55f, .5f, .7f), 6, 3); if (i < 2 || i > 9) continue;
                foreach (int s in new[] { -1, 1 }) { Vector3 q = new Vector3(0, y, z); for (int j = 1; j <= 4; j++) { float a = j / 4f * 2.2f; var n = new Vector3(s * Mathf.Sin(a) * r * .8f, y + (1 - Mathf.Cos(a)) * r * .62f, z + j * .15f); k.Tube(q, n, .2f, .17f, 5, false); q = n; } }
            }
            k.Ball(new Vector3(0, 1.2f, 14.5f), new Vector3(1.5f, 1.1f, 3.4f), 8, 5); Kit.Go("bones", g.transform, k.Build(), Kit.Mat("bone", 0, true));
        }

        /// <summary>A freighter on its side, broken in the middle. The name on it is the name of your own ship.</summary>
        void BuildShipwreck(Vector2 at)
        {
            float y = w.Height(at.x, at.y); var g = Kit.Go("Shipwreck", land, null, null, new Vector3(at.x, y + 2.5f, at.y), Quaternion.Euler(6, w.Seed * 13 % 360, 28)).transform; var k = new MeshKit().Col(.8f, .75f, .72f); for (int half = 0; half < 2; half++) { int s = half * 2 - 1; for (int i = 0; i < 6; i++) { float z0 = 3 + i * 3, z1 = z0 + 3, w0 = 5 * Mathf.Sqrt(1 - Mathf.Pow(i / 6.4f, 3)), w1 = 5 * Mathf.Sqrt(1 - Mathf.Pow((i + 1) / 6.4f, 3)); float sag = half * -1.6f; foreach (int e in new[] { -1, 1 }) { k.Quad(new Vector3(e * w0, 5 + sag, s * z0), new Vector3(e * w1, 5 + sag, s * z1), new Vector3(e * w1 * .55f, -4 + sag, s * z1), new Vector3(e * w0 * .55f, -4 + sag, s * z0), new Vector3(e, -.2f, 0), new Rect(0, 0, 1.5f, 3)); } if (i % 2 == 0) k.Quad(new Vector3(-w0, 4.9f + sag, s * z0), new Vector3(-w1, 4.9f + sag, s * z1), new Vector3(w1, 4.9f + sag, s * z1), new Vector3(w0, 4.9f + sag, s * z0), Vector3.up, new Rect(0, 0, 3, 1)); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * w0, 5 + sag, s * z0), new Vector3(e * w0 * .55f, -4 + sag, s * z0), .16f, .16f, 4, false); } }
            k.Box(new Vector3(0, 7.4f, 13), new Vector3(5, 5, 5)); k.Tube(new Vector3(0, 5, 8), new Vector3(.5f, 12, 8), .6f, .5f, 8, false, true); Kit.Go("hull", g, k.Build(), Kit.Mat("rust", 0, true, true)); var l = new MeshKit().Col(.02f, .02f, .025f); foreach (int e in new[] { -1, 1 }) for (int i = 0; i < 3; i++) l.Box(new Vector3(e * 2.52f, 8, 11.6f + i * 1.5f), new Vector3(.06f, .9f, .9f)); l.Col(1, .7f, .3f).Box(new Vector3(2.53f, 6.2f, 14.6f), new Vector3(.06f, .8f, .8f)); Kit.Go("windows", g, l.Build(), Kit.Mat("white", .8f)); Kit.Label("MV ACHERON", g, new Vector3(4.6f, 3.4f, -9), Quaternion.LookRotation(new Vector3(-1, .1f, 0)), 1.2f, new Color32(150, 145, 125, 255), new Color32(30, 30, 28, 255));
        }

        /// <summary>It has been here longer than the sea. Only the upper half is showing.</summary>
        void BuildFace(Vector2 at)
        {
            float y = w.Height(at.x, at.y); var g = Kit.Go("The face", land, null, null, new Vector3(at.x, y - 1.5f, at.y), Quaternion.Euler(-38, w.Seed * 11 % 360, 9)).transform; var k = new MeshKit().Col(.9f, .87f, .98f); k.Ball(new Vector3(0, 3, -1), new Vector3(8.5f, 9.5f, 7.5f), 20, 14); k.Ball(new Vector3(0, 7.5f, 4.4f), new Vector3(6.4f, 1.3f, 2.2f), 14, 6); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * 4.6f, .6f, 4.4f), new Vector3(2.4f, 2.0f, 2.0f), 9, 6); k.Tube(new Vector3(0, 6.6f, 6.2f), new Vector3(0, 2.2f, 8.4f), .7f, 1.5f, 7); for (int i = 0; i < 12; i++) { float a = Mathf.Lerp(-1.05f, 1.05f, i / 11f); k.Box(new Vector3(Mathf.Sin(a) * 4.3f, -1.5f - i % 3 * .15f, 1.4f + Mathf.Cos(a) * 5.2f), new Vector3(.72f, 2.3f, .7f)); } Kit.Go("stone", g, k.Build(), Kit.Mat("bone", 0, true)); k = new MeshKit().Col(.006f, .005f, .01f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * 3.1f, 4.6f, 5.2f), new Vector3(1.9f, 1.7f, 1.6f), 12, 8); Kit.Go("sockets", g, k.Build(), Kit.Mat("white")); k = new MeshKit().Col(.45f, .55f, 1.4f); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) k.Ball(new Vector3(s * 3.1f + Mathf.Sin(i * 2.3f) * 1.1f, 3.7f + i % 3 * .3f, 6.7f), Vector3.one * .1f, 5, 3); Kit.Go("things living in it", g, k.Build(), Kit.Mat("white", .9f));
        }

        Transform BuildNet()
        {
            // draped over the front of the ball, from below
            var k = new MeshKit(); Vector3 P(int i, int j) { var d = Quaternion.LookRotation(SimState.UnderDir) * Quaternion.Euler((j - 4) * 13, (i - 5) * 13, 0) * Vector3.forward; return d * (1.80f + .10f * Mathf.Sin(i * 2.3f + j * 1.7f)); } for (int i = 0; i <= 10; i++) for (int j = 0; j <= 8; j++) { k.Col(.75f, .68f, .45f); if (i < 10) k.Tube(P(i, j), P(i + 1, j), .018f, .018f, 4, false); if (j < 8) k.Tube(P(i, j), P(i, j + 1), .018f, .018f, 4, false); }
            for (int i = 0; i < 4; i++) { Vector3 a = P(1 + i * 3 > 10 ? 10 : 1 + i * 3, 8), b = a * 1.6f + new Vector3(i - 1.5f, -9, i % 2 * 2 - 1); k.Tube(a, b, .035f, .035f, 4, false, false, 3); } var t = Kit.Go("net", Root, k.Build(), Kit.Mat("canvas", .015f, true, true)).transform; t.gameObject.SetActive(false); return t;
        }

        /// <summary>One of your own, strapped into a seat. Origin at the hips, facing +Z. Returns the head so it can turn.</summary>
        public static Transform MakeCrew(Transform parent, Color overalls, Color cap, out Transform chest)
        {
            chest = Kit.Go("partner", parent).transform; var k = new MeshKit().Col(overalls); k.Tube(Vector3.zero, new Vector3(0, .40f, .01f), .15f, .19f, 9, true, false, 2); k.Tube(new Vector3(0, .40f, .01f), new Vector3(0, .48f, .01f), .18f, .07f, 9); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .20f, .38f, 0), new Vector3(s * .25f, .14f, .10f), .065f, .055f, 6); k.Tube(new Vector3(s * .25f, .14f, .10f), new Vector3(s * .15f, .10f, .34f), .055f, .045f, 6); } Kit.Go("overalls", chest, k.Build(), Kit.Mat("suit", .02f));
            var head = Kit.Go("head", chest, null, null, new Vector3(0, .60f, .02f)).transform; k = new MeshKit().Col(1.15f, .88f, .72f); k.Ball(Vector3.zero, new Vector3(.088f, .115f, .10f), 9, 7); k.Tube(new Vector3(0, -.14f, -.01f), new Vector3(0, -.07f, 0), .05f, .05f, 7, false); k.Ball(new Vector3(0, -.01f, .10f), new Vector3(.016f, .026f, .022f), 5, 3); Kit.Go("face", head, k.Build(), Kit.Mat("skin", .03f));
            k = new MeshKit().Col(1.3f, 1.3f, 1.25f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .036f, .022f, .083f), new Vector3(.019f, .014f, .014f), 6, 4); k.Col(.02f, .02f, .02f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .036f, .022f, .092f), new Vector3(.008f, .009f, .009f), 5, 3); k.Col(.25f, .08f, .07f).Box(new Vector3(0, -.055f, .088f), new Vector3(.04f, .008f, .012f)); k.Col(cap).Ball(new Vector3(0, .045f, -.008f), new Vector3(.099f, .092f, .108f), 9, 6, 0, 180); k.Col(.08f, .08f, .08f); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .085f, 0, 0), new Vector3(s * .112f, 0, 0), .036f, .036f, 8); k.Tube(new Vector3(.10f, -.02f, .02f), new Vector3(.045f, -.065f, .115f), .006f, .006f, 4); Kit.Go("eyes, cap, headset", head, k.Build(), Kit.Mat("white", .02f)); return head;
        }

        // ------------------------------------------------------------------ per frame

        /// <param name="ball">Where the ball is being drawn right now (smoother than the state).</param>
        /// <param name="own">The seat this player is in. Their own suit is hidden when they are outside.</param>
        public void Tick(SimState s, Transform ball, Vector3[] divers, SeatInput[] ins, int own, float dt)
        {
            var bp = ball.position; var br = ball.rotation; Vector3 With(Vector3 p) => bp + br * (Quaternion.Inverse(s.Rot) * (p - s.Pos)); bool A(Foe f) => s.Foe == f; bool ownOut = own >= 0 && s.C[own].Out;
            clock = Mathf.Abs(clock - s.Time) > .4f ? s.Time : Mathf.Lerp(clock + dt, s.Time, dt * 2); if (s.Phase != Phase.Lobby && (s.Phase != Phase.Descent || s.Depth > w.B.Floor - 150)) { var cam = Camera_; if (cam != null) { watchers?.Gaze(cam.forward); foreach (var l in life) l.Tick(s, ball, cam.position, clock, dt); } }
            Top?.Tick(s, ball, dt); bool deep = s.Phase == Phase.Bottom; if (land.gameObject.activeSelf == (deep && s.PhaseTime > 4.5f)) land.gameObject.SetActive(!(deep && s.PhaseTime > 4.5f));
            Shark.Tick(A(Foe.Shark), s.FoePos, s.FoeDir, s.Is(Foe.Shark, Mode.Press) ? 1 : .22f, dt); bool near = s.Is(Foe.Squid, Mode.Press) || s.Is(Foe.Squid, Mode.Grip); Squid.Tick(A(Foe.Squid), near ? With(s.FoePos) : s.FoePos, s.FoeDir, ownOut && s.Is(Foe.Squid, Mode.Stalk) ? divers[own] : bp, s.Is(Foe.Squid, Mode.Grip) ? 1 : near ? .55f : 0, dt);
            lampreys?.Tick(A(Foe.Lamprey) && s.Mode != Mode.Leave, s, ball, dt); listener?.Tick(A(Foe.Listener), s.FoePos, s.FoeDir, bp, s.FoeLit && s.Mode == Mode.Press, s.Danger, dt); crab?.Tick(A(Foe.Crab), s, ball, s.Vel, dt); angler?.Tick(A(Foe.Angler), s.FoePos, s.FoeDir, s.FoeRange < 20, dt); hands?.Tick(A(Foe.Hands), s, ball, w, dt); eyes?.Tick(deep, bp + Vector3.down * EndDrop(s), ball, s.PhaseTime / Sim.BottomTime, dt);

            if (A(Foe.Suit))
            {
                if ((suitAt - s.FoePos).sqrMagnitude > 40 || !Suit.Root.gameObject.activeSelf) suitAt = s.FoePos; suitAt = Vector3.Lerp(suitAt, s.FoePos, 1 - Mathf.Exp(-dt * 9)); int prey = s.Mode == Mode.Grip ? s.FoeN & 1 : s.C[0].Out ? 0 : s.C[1].Out ? 1 : -1; var goal = prey >= 0 && s.Mode != Mode.Press ? divers[prey] : bp; var to = goal - suitAt; to.y = 0; bool fall = s.Mode == Mode.Leave; if (to.sqrMagnitude > .04f && !fall) suitDir = Vector3.Slerp(suitDir, to.normalized, dt * 4).normalized; suitLimp = Mathf.MoveTowards(suitLimp, fall ? 1 : 0, dt * .7f);
                if (s.Mode == Mode.Press) { var h = bp + br * (SimState.HatchDir * 2.35f); var up = (h - bp).normalized; Suit.Tick(true, h + up * .25f, Quaternion.LookRotation(-up, Vector3.ProjectOnPlane(Vector3.up, up) + Vector3.up * .01f), 2, 3, dt, -20); }
                else { bool walk = s.Mode == Mode.Stalk; Suit.Tick(true, suitAt + Vector3.up * (1.30f - suitLimp * .9f), Quaternion.LookRotation(suitDir) * Quaternion.Euler(walk ? 9 : suitLimp * -78, 0, walk && !s.FoeLit ? Mathf.Sin(Time.time * 2.7f) * 5 : 0), s.Mode == Mode.Grip ? 2 : fall ? 4 : 1, s.FoeLit ? 0 : 2.7f, dt); }
            }
            else Suit.Tick(false, default, default, 0, 0, dt);

            for (int i = 0; i < 2; i++)
            {
                var c = s.C[i]; var o = ins[i]; bool mine = own == i; var at = divers[i]; float lean = Mathf.Clamp(c.Vel.magnitude * 14, 0, 50), kick = c.Caught && c.Awake ? Mathf.Sin(Time.time * 11) * 14 : 0; Diver[i].Tick(c.Out && !mine, at, Quaternion.Euler(0, o.LookYaw + kick, 0) * Quaternion.Euler(c.Awake ? lean : 70, 0, kick), !c.Awake ? 4 : c.Caught ? 2 : c.Welding ? 3 : 0, 1, dt, Mathf.Clamp(o.LookPitch, -40, 50) - lean); hose[i].Go.SetActive(c.Out);
                if (c.Out) { var a = bp + br * (SimState.HatchDir * 1.75f + new Vector3(i * .24f - .12f, 0, 0)); hose[i].Hang(a, mine ? at + Quaternion.Euler(0, o.LookYaw, 0) * new Vector3(.25f, -.3f, -.5f) : Diver[i].Root.TransformPoint(new Vector3(.15f, .75f, -.35f)), Mathf.Clamp(5 - (at - a).magnitude * .4f, .3f, 1.6f), bp, 1.95f); }
                bool arc = c.Out && c.Welding; var sp = i == 0 ? spark0 : spark1; sp.gameObject.SetActive(arc); if (arc) { SparkAt[i] = mine ? at + o.Look * new Vector3(.17f, -.15f, .74f) : Diver[i].Glove.position; sp.position = SparkAt[i]; sp.rotation = Random.rotation; sp.localScale = Vector3.one * Random.Range(.5f, 1.5f); }
            }
            flare.gameObject.SetActive(s.FlareLit); if (s.FlareLit) { if ((flareAt - s.FlarePos).sqrMagnitude > 9) flareAt = s.FlarePos; flareAt = Vector3.Lerp(flareAt, s.FlarePos, dt * 9); flare.SetPositionAndRotation(flareAt, Random.rotation); flare.localScale = Vector3.one * Random.Range(1.2f, 2.6f); }
            net.gameObject.SetActive(s.Snag > 0); if (s.Snag > 0) { net.SetPositionAndRotation(bp, br); net.localScale = Vector3.one * (1 + (1 - s.Snag) * .06f); } boxGo?.SetActive(!s.IsDone(w.IndexOf(SiteKind.BlackBox)));
            drift += new Vector3(.12f, w.Biome == 1 ? .5f : .05f, .07f) * dt; drift = new Vector3(Mathf.Repeat(drift.x, 26), Mathf.Repeat(drift.y, 26), Mathf.Repeat(drift.z, 26)); Shader.SetGlobalVector("_HSnow", new Vector4(drift.x, drift.y, drift.z, Dry(bp) ? 0 : 1.3f)); Shader.SetGlobalVector("_HSnowHole", new Vector4(bp.x, bp.y, bp.z, 1.95f));
        }
        static float EndDrop(SimState s) { float k = Mathf.Clamp01(s.PhaseTime / Sim.BottomTime); return 130 * (1 - k) * (1 - k); }
        /// <summary>The eyes of whoever is playing on this machine.</summary>
        public Transform Camera_;
        public bool Dry(Vector3 at) => Top != null && at.y > Top.Y;

        /// <summary>The colour of the water or the night outside, how far you can see in it, and the lightning.</summary>
        public void Air(SimState s, Ps1Rig rig, out Color tone, out float bolt)
        {
            bolt = 0; if (Dry(rig.Cam.transform.position)) { bolt = Top.Bolt; tone = new Color(.010f, .016f, .024f); rig.Fog = tone + new Color(.10f, .12f, .17f) * bolt; rig.FogDensity = .011f; rig.Ambient = new Color(.016f, .021f, .030f) + new Color(.20f, .23f, .30f) * bolt; return; }
            float k = s.Phase == Phase.Descent ? Mathf.Clamp01(s.PhaseTime / Sim.DescentTime(s.Biome)) : s.Phase == Phase.Lobby ? 0 : 1; var from = s.Biome == 0 ? new Color(.010f, .055f, .062f) : Biome_.All[s.Biome - 1].Water * .5f; tone = Color.Lerp(from, w.B.Water, Mathf.SmoothStep(0, 1, k * 1.3f)); if (s.Phase == Phase.Bottom) tone = Color.Lerp(tone, new Color(.004f, .002f, .001f), s.PhaseTime * .25f); rig.Fog = tone; rig.FogDensity = Mathf.Lerp(.045f, w.B.Fog, k); rig.Ambient = tone * .8f + new Color(.004f, .005f, .006f); if (s.Biome == 1 && s.Phase == Phase.Dive) rig.Ambient += new Color(.012f, .004f, .001f) * (1 + .25f * Mathf.Sin(Time.time * .8f));
        }
        public void ShipLights(SimState s, List<HLight> l)
        {
            if (Top == null || !Top.Go.activeSelf || s.Pos.y < Top.Y - 25) return; l.Add(HLight.Spot(Top.Flood, new Vector3(6.4f, -3.4f, -5), 40, 30, new Color(1.3f, 1.25f, 1.05f))); l.Add(HLight.Point(Top.DeckLight, 30, new Color(1.3f, .75f, .3f)));
        }

        /// <summary>Lies the camera tells: something on the photograph that was not in the window.</summary>
        public System.Action StageOmen(int omen, Vector3 pos, float yaw)
        {
            if (omen == 0) return null; var r = Quaternion.Euler(0, yaw, 0);
            if (omen == 1 && !Suit.Root.gameObject.activeSelf) { var at = pos + r * new Vector3(1.1f, -.2f, 4.2f); Suit.Tick(true, at, r * Quaternion.Euler(0, 188, 0), 1, 0, 1); return () => Suit.Tick(false, default, default, 0, 0, 0); }
            if (omen == 2 && !Shark.Go.activeSelf) { Shark.Pose(pos + r * new Vector3(-7, 3.5f, 13), r * new Vector3(.35f, -.08f, -1), .8f); return () => Shark.Go.SetActive(false); }
            if (omen == 3 && !Squid.Go.activeSelf) { Squid.Pose(pos + r * new Vector3(1.5f, 3.6f, 13), r * new Vector3(-1, -.12f, .1f), pos); return () => Squid.Go.SetActive(false); }
            return null;
        }
        public void Destroy() { if (Root != null) Object.Destroy(Root.gameObject); }
    }
}
