using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>The trench and everything in it, built from the same seed on both machines and posed from the shared state.</summary>
    public sealed class WorldView
    {
        public readonly Transform Root; readonly WorldGen w; readonly Material snow; readonly Transform snowT;
        public readonly SharkBody Shark; public readonly SquidBody Squid; public readonly SuitBody Suit, Diver; readonly DynTube hose; readonly GameObject boxGo; readonly Transform spark; Vector3 drift, suitAt, suitDir = Vector3.forward; float suitLimp;

        public WorldView(Transform parent, WorldGen gen)
        {
            w = gen; Root = new GameObject("Trench").transform; Root.SetParent(parent, false);
            BuildTerrain(); BuildScatter();
            foreach (var s in w.Sites)
                switch (s.Kind)
                {
                    case SiteKind.Specimen: BuildSpecimen(Root, s.Pos, w.Creature); break;
                    case SiteKind.Core: BuildVents(s.Pos); break;
                    case SiteKind.Relay: BuildStation(s.Pos); break;
                    case SiteKind.BlackBox: boxGo = BuildWreck(s.Pos); break;
                }
            BuildWhale(w.Nodes[w.WhaleNode]);
            Shark = new SharkBody(Root); Squid = new SquidBody(Root); Suit = new SuitBody(Root, true); Diver = new SuitBody(Root, false);
            hose = new DynTube("Air hose", Root, Kit.Mat("white", .03f, true, true), 14, 5, _ => .035f, (i, k) => i % 2 == 0 ? new Color(.75f, .55f, .12f) : new Color(.55f, .4f, .1f)); hose.Go.SetActive(false); var sm0 = new MeshKit(); for (int i = 0; i < 9; i++) { var d = Quaternion.Euler(i * 40, i * 77, 0) * Vector3.forward; sm0.Col(1, .95f, .8f).Tube(Vector3.zero, d * .22f, .012f, .002f, 3, false); } spark = Kit.Go("spark", Root, sm0.Build(), Kit.Mat("white", 3)).transform; spark.gameObject.SetActive(false);

            // marine snow
            var rng = new System.Random(3); var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 1500; i++) { var p = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()); int b = v.Count; for (int k = 0; k < 3; k++) v.Add(p); uv.Add(new Vector2(-1, -1)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, -1)); t.Add(b); t.Add(b + 1); t.Add(b + 2); }
            var sm = new Mesh(); sm.SetVertices(v); sm.SetUVs(0, uv); sm.SetTriangles(t, 0); sm.bounds = new Bounds(Vector3.zero, Vector3.one * 9000);
            snow = new Material(Kit.Load("Snow")); snow.SetColor("_Color", new Color(.8f, .9f, .85f)); snowT = Kit.Go("Marine snow", Root, sm, snow).transform;
        }

        // ------------------------------------------------------------------ geometry

        void BuildTerrain()
        {
            const int C = 20; int n = WorldGen.N; var mat = Kit.Mat("rock", 0, true, false, .25f);
            for (int cj = 0; cj < n - 1; cj += C) for (int ci = 0; ci < n - 1; ci += C)
            {
                var k = new MeshKit(); Vector3 P(int i, int j) => new Vector3(i * WorldGen.Cell - WorldGen.Half, w.H[j * n + i], j * WorldGen.Cell - WorldGen.Half);
                for (int j = cj; j < cj + C; j++) for (int i = ci; i < ci + C; i++)
                {
                    Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j); float shade = .8f + WorldGen.Fbm(new Vector2(i * .2f, j * .2f), 77) * .5f; k.Col(shade, shade, shade);
                    float steep = Mathf.Max(Mathf.Abs(a.y - c.y), Mathf.Abs(b.y - d.y)); k.Quad(a, b, c, d, Vector3.up, new Rect(0, 0, 1.3f, 1.3f * Mathf.Clamp(steep / 5f, 1, 4)));
                }
                Kit.Go($"rock {ci},{cj}", Root, k.Build("rock"), mat);
            }
        }

        void BuildScatter()
        {
            var rng = new System.Random(w.Seed + 5); float R() => (float)rng.NextDouble(); var rocks = new MeshKit(); var worms = new MeshKit(); var junk = new MeshKit();
            foreach (var e in w.Edges) foreach (var p in e.Path)
            {
                for (int i = 0; i < 2; i++)
                {
                    var q = p + new Vector2(R() - .5f, R() - .5f) * 24; var at = new Vector3(q.x, w.Height(q.x, q.y), q.y); float s = .4f + R() * R() * 2.6f; float g = .7f + R() * .4f;
                    rocks.At(at, new Vector3(R() * 40, R() * 360, R() * 40)).Col(g, g, g).Ball(Vector3.zero, new Vector3(s, s * .7f, s * 1.2f), 5, 3);
                }
                if (R() < .35f) { var q = p + new Vector2(R() - .5f, R() - .5f) * 16; for (int i = 0; i < 7; i++) { var z = q + new Vector2(R() - .5f, R() - .5f) * 2.2f; var b = new Vector3(z.x, w.Height(z.x, z.y) - .2f, z.y); var tip = b + new Vector3(R() - .5f, 1.2f + R() * 2.4f, R() - .5f); worms.At(Vector3.zero).Col(.8f, .78f, .7f).Tube(b, tip, .09f, .07f, 5, false); worms.Col(.75f, .12f, .1f).Tube(tip, tip + (tip - b) * .16f, .11f, .02f, 5, false); } }
                if (R() < .07f) { var b = new Vector3(p.x + 5, w.Height(p.x + 5, p.y), p.y); junk.At(b, new Vector3(R() * 60, R() * 360, 70)).Col(.7f, .5f, .4f).Tube(Vector3.zero, Vector3.up * 3.4f, .75f, .75f, 7, true, false, 2); }
            }
            Kit.Go("boulders", Root, rocks.Build(), Kit.Mat("rock", 0, true)); Kit.Go("tube worms", Root, worms.Build(), Kit.Mat("bone")); Kit.Go("drums", Root, junk.Build(), Kit.Mat("rust"));
        }

        /// <summary>The features (stalk, arms, eyes) are what the operator counts on the photograph.</summary>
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
                var e = new MeshKit(); var pu = new MeshKit().Col(.01f, .01f, .01f); float r = sp.Tall ? .56f : 1.42f, y = sp.Tall ? h * .55f : h * .55f;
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
            Kit.Go("vents", Root, k.Build(), Kit.Mat("rock", .06f, true));
        }

        void BuildStation(Vector3 p)
        {
            var g = Kit.Go("Relay KHARON", Root, null, null, p + Vector3.up * 2.4f, Quaternion.Euler(4, w.Seed % 360, 7)); var k = new MeshKit();
            k.Tube(new Vector3(-4.6f, 0, 0), new Vector3(4.6f, 0, 0), 2.1f, 2.1f, 10, true, false, 4, 4); k.Tube(new Vector3(0, 0, -4), new Vector3(0, 0, 4), 1.6f, 1.6f, 9, true, false, 3, 3); k.Tube(new Vector3(1, 1.5f, 0), new Vector3(1.2f, 7.5f, 0), .16f, .08f, 5, false, false, 4);
            foreach (float x in new[] { -3.4f, 3.4f }) foreach (float z in new[] { -1.8f, 1.8f }) k.Tube(new Vector3(x, -1, z * .6f), new Vector3(x * 1.2f, -5f, z * 1.7f), .2f, .2f, 5, false, false, 2);
            Kit.Go("hull", g.transform, k.Build(), Kit.Mat("rust", 0, true));
            var l = new MeshKit().Col(1, .12f, .05f).Ball(new Vector3(1.2f, 7.6f, 0), Vector3.one * .3f, 6, 4); for (int i = -1; i <= 1; i++) l.Col(.9f, .75f, .35f).Tube(new Vector3(i * 2.6f, .35f, 2.02f), new Vector3(i * 2.6f, .35f, 2.14f), .36f, .36f, 8); Kit.Go("lights", g.transform, l.Build(), Kit.Mat("white", 1.1f));
        }

        GameObject BuildWreck(Vector3 p)
        {
            var k = new MeshKit(); k.At(p + new Vector3(4.6f, .6f, 1), new Vector3(12, 40, 82)).Tube(Vector3.zero, Vector3.up * 8, 1.5f, 1.1f, 8, false, false, 4, 3); k.At(p + new Vector3(-4.5f, 0, -3), new Vector3(20, 80, 30)).Box(Vector3.zero, new Vector3(3, .2f, 2)); Kit.Go("wreck", Root, k.Build(), Kit.Mat("rust", 0, true, true));
            return Kit.Go("Black box", Root, new MeshKit().At(p + Vector3.up * .35f, new Vector3(8, 30, 0)).Col(1, .45f, .2f).Box(Vector3.zero, new Vector3(1.1f, .6f, .7f)).Build(), Kit.Mat("warn", .5f));
        }

        void BuildWhale(Vector2 at)
        {
            var g = Kit.Go("Whale fall", Root, null, null, new Vector3(at.x, w.Height(at.x, at.y), at.y), Quaternion.Euler(0, w.Seed * 7 % 360, 0)); var k = new MeshKit();
            for (int i = 0; i < 13; i++)
            {
                float z = i * 1.9f - 12, y = .8f + Mathf.Sin(i / 12f * 3.14f) * .8f, r = Mathf.Sin((i + 1.5f) / 14f * 3.14f) * 4.2f; k.Ball(new Vector3(0, y, z), new Vector3(.55f, .5f, .7f), 6, 3); if (i < 2 || i > 9) continue;
                foreach (int s in new[] { -1, 1 }) { Vector3 q = new Vector3(0, y, z); for (int j = 1; j <= 4; j++) { float a = j / 4f * 2.2f; var n = new Vector3(s * Mathf.Sin(a) * r * .8f, y + (1 - Mathf.Cos(a)) * r * .62f, z + j * .15f); k.Tube(q, n, .2f, .17f, 5, false); q = n; } }
            }
            k.Ball(new Vector3(0, 1.2f, 14.5f), new Vector3(1.5f, 1.1f, 3.4f), 8, 5); Kit.Go("bones", g.transform, k.Build(), Kit.Mat("bone", 0, true));
        }

        /// <summary>One of your own, strapped into a seat. Origin at the hips, facing +Z. Returns the head so it can turn.</summary>
        public static Transform MakeCrew(Transform parent, Color overalls, Color cap, out Transform chest)
        {
            chest = Kit.Go("partner", parent).transform; var k = new MeshKit().Col(overalls); k.Tube(Vector3.zero, new Vector3(0, .40f, .01f), .15f, .19f, 9, true, false, 2); k.Tube(new Vector3(0, .40f, .01f), new Vector3(0, .48f, .01f), .18f, .07f, 9, false); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .20f, .38f, 0), new Vector3(s * .25f, .14f, .10f), .065f, .055f, 6); k.Tube(new Vector3(s * .25f, .14f, .10f), new Vector3(s * .15f, .10f, .34f), .055f, .045f, 6); } Kit.Go("overalls", chest, k.Build(), Kit.Mat("suit", .02f));
            var head = Kit.Go("head", chest, null, null, new Vector3(0, .60f, .02f)).transform; k = new MeshKit().Col(1.15f, .88f, .72f); k.Ball(Vector3.zero, new Vector3(.088f, .115f, .10f), 9, 7); k.Tube(new Vector3(0, -.14f, -.01f), new Vector3(0, -.07f, 0), .05f, .05f, 7, false); k.Ball(new Vector3(0, -.01f, .10f), new Vector3(.016f, .026f, .022f), 5, 3); Kit.Go("face", head, k.Build(), Kit.Mat("skin", .03f));
            k = new MeshKit().Col(1.3f, 1.3f, 1.25f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .036f, .022f, .083f), new Vector3(.019f, .014f, .014f), 6, 4); k.Col(.02f, .02f, .02f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .036f, .022f, .092f), new Vector3(.008f, .009f, .009f), 5, 3); k.Col(.25f, .08f, .07f).Box(new Vector3(0, -.055f, .088f), new Vector3(.04f, .008f, .012f)); k.Col(cap).Ball(new Vector3(0, .045f, -.008f), new Vector3(.099f, .092f, .108f), 9, 6, 0, 180); k.Col(.08f, .08f, .08f); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .085f, 0, 0), new Vector3(s * .112f, 0, 0), .036f, .036f, 8); k.Tube(new Vector3(.10f, -.02f, .02f), new Vector3(.045f, -.065f, .115f), .006f, .006f, 4); Kit.Go("eyes, cap, headset", head, k.Build(), Kit.Mat("white", .02f)); return head;
        }

        // ------------------------------------------------------------------ per frame

        /// <param name="ball">Where the ball is being drawn right now (smoother than the state).</param>
        /// <param name="ownDiver">True when this player is the one outside, so their own suit is not in the way.</param>
        public void Tick(SimState s, Transform ball, Vector3 diver, EngineerInput eng, bool ownDiver, bool underwater, float dt)
        {
            var bp = ball.position; Shark.Tick(s.Shark != SharkMode.Away, s.SharkPos, s.SharkDir, s.Shark == SharkMode.Charge ? 1 : .22f, dt);
            bool near = s.Squid == SquidMode.Watch || s.Squid == SquidMode.Grab; var sp = s.SquidPos; if (near) sp = bp + ball.rotation * (Quaternion.Inverse(s.Rot) * (s.SquidPos - s.Pos)); Squid.Tick(s.Squid != SquidMode.Away, sp, s.SquidDir, ownDiver && s.Squid == SquidMode.Approach ? diver : bp, s.Squid == SquidMode.Grab ? 1 : s.Squid == SquidMode.Watch ? .55f : 0, dt);

            bool on = s.Suit != SuitMode.Away; if (on)
            {
                if ((suitAt - s.SuitPos).sqrMagnitude > 40 || !Suit.Root.gameObject.activeSelf) suitAt = s.SuitPos; suitAt = Vector3.Lerp(suitAt, s.SuitPos, 1 - Mathf.Exp(-dt * 9)); var goal = s.Out && s.Suit != SuitMode.Cling ? diver : bp; var to = goal - suitAt; to.y = 0; if (to.sqrMagnitude > .04f && s.Suit != SuitMode.Fall) suitDir = Vector3.Slerp(suitDir, to.normalized, dt * 4).normalized; suitLimp = Mathf.MoveTowards(suitLimp, s.Suit == SuitMode.Fall ? 1 : 0, dt * .7f);
                if (s.Suit == SuitMode.Cling) { var h = ball.position + ball.rotation * (SimState.HatchDir * 2.35f); var up = (h - bp).normalized; Suit.Tick(true, h + up * .25f, Quaternion.LookRotation(-up, Vector3.ProjectOnPlane(Vector3.up, up) + Vector3.up * .01f), 2, 3, dt, -20); }
                else Suit.Tick(true, suitAt + Vector3.up * (1.30f - suitLimp * .9f), Quaternion.LookRotation(suitDir) * Quaternion.Euler(s.Suit == SuitMode.Walk ? 9 : suitLimp * -78, 0, s.Suit == SuitMode.Walk && !s.SuitLit ? Mathf.Sin(Time.time * 2.7f) * 5 : 0), s.Suit == SuitMode.Hold ? 2 : s.Suit == SuitMode.Fall ? 4 : 1, s.SuitLit ? 0 : 2.7f, dt);
            }
            else Suit.Tick(false, default, default, 0, 0, dt);

            bool awake = s.DiverAir > 0; float lean = Mathf.Clamp(s.DiverVel.magnitude * 14, 0, 50); Diver.Tick(s.Out && !ownDiver, diver, Quaternion.Euler(0, eng.LookYaw, 0) * Quaternion.Euler(awake ? lean : 70, 0, 0), !awake ? 4 : s.Welding ? 3 : 0, 1, dt, Mathf.Clamp(eng.LookPitch, -40, 50) - lean); hose.Go.SetActive(s.Out);
            if (s.Out) { var a = bp + ball.rotation * (SimState.HatchDir * 1.75f); hose.Hang(a, ownDiver ? diver + Quaternion.Euler(0, eng.LookYaw, 0) * new Vector3(.25f, -.3f, -.5f) : Diver.Root.TransformPoint(new Vector3(.15f, .75f, -.35f)), Mathf.Clamp(5 - (diver - a).magnitude * .4f, .3f, 1.6f), bp, 1.95f); }
            bool arc = s.Out && s.Welding; spark.gameObject.SetActive(arc); if (arc) { SparkAt = ownDiver ? diver + eng.Look * new Vector3(.17f, -.15f, .74f) : Diver.Glove.position; spark.position = SparkAt; spark.rotation = Random.rotation; spark.localScale = Vector3.one * Random.Range(.5f, 1.5f); }
            boxGo.SetActive(!s.IsDone(w.IndexOf(SiteKind.BlackBox)));
            drift += new Vector3(.12f, .05f, .07f) * dt; drift = new Vector3(Mathf.Repeat(drift.x, 26), Mathf.Repeat(drift.y, 26), Mathf.Repeat(drift.z, 26));
            Shader.SetGlobalVector("_HSnow", new Vector4(drift.x, drift.y, drift.z, underwater ? 1.3f : 0)); Shader.SetGlobalVector("_HSnowHole", new Vector4(bp.x, bp.y, bp.z, 1.95f));
        }
        public Vector3 SparkAt { get; private set; }

        /// <summary>Water colour for a depth in metres. Daylight is gone long before you arrive.</summary>
        public static Color Water(float depth) { float t = Mathf.Clamp01(depth / 200f), u = Mathf.Clamp01((depth - 120) / 900f); var c = Color.Lerp(new Color(.05f, .26f, .28f), new Color(.006f, .045f, .075f), Mathf.Sqrt(t)); return Color.Lerp(c, new Color(.0008f, .0014f, .002f), Mathf.Pow(u, .45f)); }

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
