using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>The trench and everything in it, built from the same seed on both machines and posed from the shared state.</summary>
    public sealed class WorldView
    {
        public readonly Transform Root; readonly WorldGen w; readonly Material snow; readonly Transform snowT;
        readonly Transform[] crew = new Transform[SimState.DrownedCount]; readonly Vector3[] crewPos = new Vector3[SimState.DrownedCount];
        readonly ListenerBody listener; readonly Mesh cable; readonly Vector3[] cableV = new Vector3[17 * 3]; readonly GameObject cableGo, boxGo, decoyGo; Vector3 drift;
        public Transform FaceAnchor; // where a thing clinging to the hull should be seen from inside

        public WorldView(Transform parent, WorldGen gen)
        {
            w = gen; Root = new GameObject("Trench").transform; Root.SetParent(parent, false);
            BuildTerrain(); BuildScatter();
            foreach (var s in w.Sites)
                switch (s.Kind)
                {
                    case SiteKind.Specimen: BuildSpecimen(Root, s.Pos, w.SpeciesTable[w.SpeciesIndex]); break;
                    case SiteKind.Core: BuildVents(s.Pos); break;
                    case SiteKind.Relay: BuildStation(s.Pos); break;
                    case SiteKind.BlackBox: boxGo = BuildWreck(s.Pos); break;
                }
            BuildWhale(w.Nodes[w.WhaleNode]);
            var fig = Figure();
            for (int i = 0; i < crew.Length; i++) { crew[i] = Kit.Go("Crew " + i, Root, fig, Kit.Mat("skin", .02f)).transform; Kit.Go("suit", crew[i], suitMesh, Kit.Mat("suit")); crew[i].gameObject.SetActive(false); }
            listener = new ListenerBody(Root);
            cable = new Mesh(); cable.MarkDynamic(); var tris = new List<int>(); var cols = new Color[cableV.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            for (int i = 0; i < 16; i++) for (int k = 0; k < 3; k++) { int a = i * 3 + k, b = i * 3 + (k + 1) % 3; tris.AddRange(new[] { a, a + 3, b, b, a + 3, b + 3 }); }
            cable.vertices = cableV; cable.colors = cols; cable.uv = new Vector2[cableV.Length]; cable.normals = System.Array.ConvertAll(cableV, _ => Vector3.up); cable.SetTriangles(tris, 0); cable.bounds = new Bounds(Vector3.zero, Vector3.one * 5000);
            cableGo = Kit.Go("Tether", Root, cable, Kit.Mat("metal", .05f, false, true));
            decoyGo = Kit.Go("Decoy", Root, new MeshKit().Col(1, .4f, .2f).Tube(Vector3.down * .6f, Vector3.up * .6f, .3f, .3f, 6).Build(), Kit.Mat("warn", 1.2f)); decoyGo.SetActive(false);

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

        static Mesh figMesh, suitMesh;
        /// <summary>One of the crew. Origin at the feet, facing +Z.</summary>
        static Mesh Figure()
        {
            if (figMesh != null) return figMesh; var k = new MeshKit(); // skin
            k.Ball(new Vector3(0, 1.66f, .02f), new Vector3(.125f, .17f, .14f), 8, 6); k.Col(.02f, .02f, .02f); foreach (int s in new[] { -1, 1 }) k.Ball(new Vector3(s * .05f, 1.69f, .125f), new Vector3(.034f, .042f, .03f), 6, 4); k.Ball(new Vector3(0, 1.575f, .125f), new Vector3(.045f, .062f, .03f), 7, 4);
            k.Col(.9f, .95f, .95f); foreach (int s in new[] { -1, 1 }) { k.Ball(new Vector3(s * .27f, .74f, .06f), new Vector3(.05f, .11f, .05f), 5, 3); for (int f = 0; f < 3; f++) k.Tube(new Vector3(s * (.24f + f * .03f), .68f, .06f), new Vector3(s * (.23f + f * .04f), .5f, .1f), .016f, .008f, 3, false); }
            figMesh = k.Build("crew skin"); k = new MeshKit(); // work suit
            k.Tube(new Vector3(0, .85f, 0), new Vector3(0, 1.45f, 0), .17f, .21f, 8, true, false, 2); k.Tube(new Vector3(0, 1.45f, 0), new Vector3(0, 1.54f, 0), .2f, .07f, 8, false);
            foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .22f, 1.42f, 0), new Vector3(s * .27f, .8f, .06f), .07f, .05f, 5); k.Tube(new Vector3(s * .09f, .87f, 0), new Vector3(s * .1f, .02f, -.05f), .09f, .065f, 5, true, false, 2); }
            suitMesh = k.Build("crew suit"); return figMesh;
        }
        public static GameObject MakeFigure(Transform parent) { var g = Kit.Go("figure", parent, Figure(), Kit.Mat("skin", .02f)); Kit.Go("suit", g.transform, suitMesh, Kit.Mat("suit")); return g; }

        // ------------------------------------------------------------------ per frame

        public void Tick(SimState s, Vector3 capsule, bool underwater, float dt)
        {
            for (int i = 0; i < crew.Length; i++)
            {
                var d = s.Crew[i]; bool on = d.Mode != DrownedMode.Dormant && d.Pos.y > -500; if (crew[i].gameObject.activeSelf != on) { crew[i].gameObject.SetActive(on); crewPos[i] = d.Pos; } if (!on) continue;
                if ((crewPos[i] - d.Pos).sqrMagnitude > 25) crewPos[i] = d.Pos; crewPos[i] = Vector3.Lerp(crewPos[i], d.Pos, 1 - Mathf.Exp(-dt * 10));
                if (d.Mode == DrownedMode.Attached && FaceAnchor != null)
                {
                    float sw = Mathf.Sin(Time.time * .9f + i * 2); crew[i].position = FaceAnchor.TransformPoint(new Vector3((i % 3 - 1) * .27f + sw * .04f, -1.66f - (i % 2) * .1f, (i % 3) * .16f)); crew[i].rotation = FaceAnchor.rotation * Quaternion.Euler(4, 180 + sw * 6, (i % 3 - 1) * 16 + sw * 5); continue;
                }
                var to = capsule - crewPos[i]; to.y = 0; crew[i].position = crewPos[i]; if (to.sqrMagnitude > .01f) crew[i].rotation = Quaternion.LookRotation(to) * Quaternion.Euler(d.Lit ? 0 : 9, 0, Mathf.Sin(i * 3.7f) * 9);
            }
            listener.Tick(s.ListenerPos, s.ListenerDir, s.Listener == ListenerMode.Charge ? 1 : s.Listener == ListenerMode.PassBy ? .25f : .1f, dt);
            boxGo.SetActive(!s.IsDone(w.IndexOf(SiteKind.BlackBox))); decoyGo.SetActive(s.DecoyTime > 0); if (s.DecoyTime > 0) decoyGo.transform.position = s.DecoyPos;

            // tether with a bit of belly in it
            cableGo.SetActive(!s.Snapped); if (!s.Snapped)
            {
                Vector3 a = capsule + Vector3.up * 1.7f, b = s.Phase == Phase.Dive ? w.Clump : a + Vector3.up * 120; float sag = Mathf.Clamp(s.Slack, 0, 60) * .35f;
                for (int i = 0; i <= 16; i++) { float t = i / 16f; var p = Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag); for (int k = 0; k < 3; k++) { float an = k * 2.094f; cableV[i * 3 + k] = p + new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)) * .05f; } }
                cable.vertices = cableV;
            }
            drift += new Vector3(.12f, .05f, .07f) * dt; drift = new Vector3(Mathf.Repeat(drift.x, 26), Mathf.Repeat(drift.y, 26), Mathf.Repeat(drift.z, 26));
            Shader.SetGlobalVector("_HSnow", new Vector4(drift.x, drift.y, drift.z, underwater ? 1.3f : 0)); Shader.SetGlobalVector("_HSnowHole", new Vector4(capsule.x, capsule.y, capsule.z, 1.95f));
        }

        /// <summary>Water colour for a depth in metres. Daylight is gone long before you arrive.</summary>
        public static Color Water(float depth) { float t = Mathf.Clamp01(depth / 200f), u = Mathf.Clamp01((depth - 120) / 900f); var c = Color.Lerp(new Color(.05f, .26f, .28f), new Color(.006f, .045f, .075f), Mathf.Sqrt(t)); return Color.Lerp(c, new Color(.0008f, .0014f, .002f), Mathf.Pow(u, .45f)); }

        /// <summary>Lies the survey camera tells: things on the plate that were not in the window.</summary>
        public System.Action StageOmen(int omen, Vector3 pos, float yaw)
        {
            if (omen == 0) return null; var made = new List<GameObject>(); var r = Quaternion.Euler(0, yaw, 0);
            void Put(Vector3 local, float lean) { var g = MakeFigure(Root); g.transform.SetPositionAndRotation(pos + r * local, r * Quaternion.Euler(0, 180, lean)); made.Add(g); }
            if (omen == 1) Put(new Vector3(.45f, -1.7f, 3.1f), 12); else if (omen == 2) { Put(new Vector3(-2.6f, -1.6f, 7), 0); Put(new Vector3(3.2f, -1.9f, 8), 0); Put(new Vector3(-4.2f, -1.7f, 10), 0); Put(new Vector3(5.4f, -1.8f, 11), 0); }
            else { var keepP = listener.HeadPos; var keepD = listener.HeadDir; listener.Pose(pos + r * new Vector3(-6.5f, 1, 13), r * new Vector3(.25f, 0, -1), 1); return () => listener.Pose(keepP, keepD, .1f); }
            return () => { foreach (var g in made) Object.DestroyImmediate(g); };
        }
        public void Destroy() { if (Root != null) Object.Destroy(Root.gameObject); }
    }

    /// <summary>The Listener: fifty metres of it, following its own head through the water.</summary>
    public sealed class ListenerBody
    {
        const int Seg = 30, Sides = 9; const float Len = 1.75f; readonly Vector3[] node = new Vector3[Seg]; readonly Vector3[] v = new Vector3[Seg * (Sides + 1)], n = new Vector3[Seg * (Sides + 1)]; readonly Mesh body; readonly Transform head, jaw; float gape, time; bool placed;
        public Vector3 HeadPos { get; private set; } public Vector3 HeadDir { get; private set; } = Vector3.forward;

        public ListenerBody(Transform root)
        {
            var g = Kit.Go("The Listener", root); body = new Mesh(); body.MarkDynamic(); var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new List<int>();
            for (int i = 0; i < Seg; i++) for (int k = 0; k <= Sides; k++) { uv[i * (Sides + 1) + k] = new Vector2(k / (float)Sides * 3, i * .5f); float sh = 1 - i / (float)Seg * .5f; c[i * (Sides + 1) + k] = new Color(sh, sh * .95f, sh * .95f); }
            for (int i = 0; i < Seg - 1; i++) for (int k = 0; k < Sides; k++) { int a = i * (Sides + 1) + k, b = a + Sides + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            body.vertices = v; body.uv = uv; body.colors = c; body.normals = n; body.SetTriangles(t, 0); body.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); Kit.Go("body", g.transform, body, Kit.Mat("flesh", .01f, true, true));

            head = Kit.Go("head", g.transform).transform; var k2 = new MeshKit(); k2.Ball(new Vector3(0, .5f, 1.3f), new Vector3(2.05f, 1.75f, 3.9f), 11, 8); k2.Col(.8f, .74f, .72f); for (int i = 0; i < 7; i++) { float a = Mathf.Lerp(-2.4f, -.74f, i / 6f) + 3.14f; k2.Tube(new Vector3(Mathf.Cos(a) * 1.6f, .6f + Mathf.Sin(a) * 1.5f, 0), new Vector3(Mathf.Cos(a) * 3.6f, .6f + Mathf.Sin(a) * 3.3f, -4), .22f, .02f, 5, false); }
            Kit.Go("skull", head, k2.Build(), Kit.Mat("flesh", .01f, true)); var teeth = new MeshKit(); var low = new MeshKit();
            for (int i = 0; i < 15; i++) { float a = Mathf.Lerp(-1.15f, 1.15f, i / 14f), l = .7f + (i * 7 % 5) * .17f; var p = new Vector3(Mathf.Sin(a) * 1.75f, -.35f, 1.4f + Mathf.Cos(a) * 3.3f); teeth.Tube(p, p + new Vector3(0, -l, .1f), .12f, .01f, 4, false); if (i % 2 == 0) low.Tube(p + Vector3.down * .3f, p + new Vector3(0, l * .7f, 0), .12f, .01f, 4, false); }
            Kit.Go("teeth", head, teeth.Build(), Kit.Mat("bone", .05f)); jaw = Kit.Go("jaw", head, new MeshKit().Col(.72f, .55f, .55f).Ball(new Vector3(0, -.75f, 1.5f), new Vector3(1.75f, .6f, 3.4f), 9, 5).Build(), Kit.Mat("flesh", .01f, true)).transform; Kit.Go("low teeth", jaw, low.Build(), Kit.Mat("bone", .05f));
            // it has eyes. They have not worked for a very long time.
            var e = new MeshKit(); var pu = new MeshKit().Col(.03f, .03f, .035f); foreach (int s in new[] { -1, 1 }) { e.Col(.92f, .9f, .78f).Ball(new Vector3(s * 1.62f, .85f, 2.5f), new Vector3(.62f, .8f, .85f), 10, 7); pu.Ball(new Vector3(s * 2.07f, .85f, 2.62f), new Vector3(.22f, .36f, .4f), 9, 5); }
            Kit.Go("eyes", head, e.Build(), Kit.Mat("white", .10f, true)); Kit.Go("pupils", head, pu.Build(), Kit.Mat("white"));
        }

        public void Pose(Vector3 p, Vector3 dir, float open) { placed = false; Tick(p, dir, open, 1); gape = open; jaw.localRotation = Quaternion.Euler(open * 38, 0, 0); }

        public void Tick(Vector3 p, Vector3 dir, float open, float dt)
        {
            time += dt; if (dir.sqrMagnitude < .01f) dir = Vector3.forward; dir.Normalize(); if (!placed || (p - HeadPos).sqrMagnitude > 900) { placed = true; HeadPos = p; HeadDir = dir; for (int i = 0; i < Seg; i++) node[i] = p - dir * (i * Len); }
            float s = 1 - Mathf.Exp(-dt * 9); HeadPos = Vector3.Lerp(HeadPos, p, s); HeadDir = Vector3.Slerp(HeadDir, dir, s).normalized; var side0 = Vector3.Cross(Vector3.up, HeadDir).normalized;
            node[0] = HeadPos - HeadDir * 1.2f; for (int i = 1; i < Seg; i++) { var d = node[i] - node[i - 1]; if (d.sqrMagnitude < 1e-4f) d = -HeadDir; node[i] = node[i - 1] + d.normalized * Len; }
            for (int i = 0; i < Seg; i++)
            {
                var fw = (i == 0 ? node[0] - node[1] : node[i - 1] - node[i]).normalized; var sd = Vector3.Cross(Vector3.up, fw); sd = sd.sqrMagnitude < .001f ? side0 : sd.normalized; var up = Vector3.Cross(fw, sd); float t = i / (Seg - 1f), r = Mathf.Lerp(1.95f, .1f, t * t) * (1 + .08f * Mathf.Sin(i * 1.9f));
                var c = node[i] + sd * (Mathf.Sin(time * 2.1f - i * .42f) * (.15f + t * 1.7f));
                for (int k = 0; k <= Sides; k++) { float a = k * 6.28319f / Sides; var o = sd * Mathf.Cos(a) + up * (Mathf.Sin(a) * (Mathf.Sin(a) > 0 ? 1.35f : 1f)); v[i * (Sides + 1) + k] = c + o * r; n[i * (Sides + 1) + k] = o.normalized; }
            }
            body.vertices = v; body.normals = n; head.SetPositionAndRotation(HeadPos, Quaternion.LookRotation(HeadDir)); gape = Mathf.Lerp(gape, open, dt * 3); jaw.localRotation = Quaternion.Euler(gape * 38 + Mathf.Sin(time * 1.3f) * 2, 0, 0);
        }
    }
}
