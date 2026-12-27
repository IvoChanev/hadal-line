using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Above the first biome: a night storm, the ship, and the crane the ball hangs from until both of you are ready.</summary>
    public sealed class Surface
    {
        const int N = 45; const float Cell = 6, Deck = 7, Side = -6; public readonly GameObject Go; readonly Vector3 at; readonly Mesh sea; readonly Vector3[] v = new Vector3[N * N], n = new Vector3[N * N]; readonly Transform seaT, cable, rain, hook; float time, nextBolt = 4, boltT = 9; public float Bolt { get; private set; } public System.Action Thunder;

        public Surface(Transform parent, WorldGen w)
        {
            at = new Vector3(w.Start.x, w.SurfaceY, w.Start.z); Go = Kit.Go("The surface", parent, null, null, at); var uv = new Vector2[N * N]; var c = new Color[N * N]; var t = new List<int>();
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { uv[j * N + i] = new Vector2(i, j) * .8f; c[j * N + i] = new Color(.55f, .75f, .85f); if (i < N - 1 && j < N - 1) { int a = j * N + i; t.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 }); } }
            sea = new Mesh(); sea.MarkDynamic(); sea.vertices = v; sea.uv = uv; sea.colors = c; sea.SetTriangles(t, 0); sea.bounds = new Bounds(Vector3.zero, Vector3.one * 600); seaT = Kit.Go("the sea", Go.transform, sea, Kit.Mat("water", .02f, true, true, .3f)).transform;
            Ship(); cable = Kit.Go("cable", Go.transform, new MeshKit().Col(.5f, .5f, .5f).Tube(Vector3.zero, Vector3.up, .035f, .035f, 6, false).Build(), Kit.Mat("metal", .02f)).transform; hook = Kit.Go("hook", Go.transform, new MeshKit().Col(1.6f, 1.2f, .3f).Box(new Vector3(0, .3f, 0), new Vector3(.4f, .5f, .3f)).Tube(new Vector3(0, .05f, 0), new Vector3(0, -.25f, 0), .06f, .06f, 6).Build(), Kit.Mat("warn", .02f)).transform;
            var rng = new System.Random(2); float R() => (float)rng.NextDouble(); var k = new MeshKit(); for (int i = 0; i < 700; i++) { float a = R() * 6.28f, r = 2.6f + R() * R() * 24; var p = new Vector3(Mathf.Cos(a) * r, R() * 24, Mathf.Sin(a) * r); foreach (int up in new[] { 0, 24 }) k.Quad(p + Vector3.up * up, p + new Vector3(.12f, .95f + up, 0), p + new Vector3(.14f, .95f + up, .012f), p + new Vector3(.02f, up, .012f), new Vector3(-Mathf.Cos(a), 0, -Mathf.Sin(a)), new Rect(0, 0, 1, 1)); }
            rain = Kit.Go("rain", Go.transform, k.Build(), Kit.Blend(Kit.Tex("white"), new Color(.55f, .65f, .75f, .22f), .10f, false)).transform;
        }

        void Ship()
        {
            var g = Go.transform; var k = new MeshKit().Col(.85f, .5f, .42f); // red lead below, dirty paint above
            k.Wall(new Vector3(Side, -6, -34), new Vector3(0, 0, 68), new Vector3(0, 6.6f, 0), Vector3.right, 24, 3, .22f); k.Col(.62f, .7f, .74f).Wall(new Vector3(Side, .6f, -34), new Vector3(0, 0, 68), new Vector3(0, Deck - .6f, 0), Vector3.right, 24, 3, .22f); k.Wall(new Vector3(Side, -6, 34), new Vector3(-7, 0, 20), new Vector3(0, Deck + 6, 0), new Vector3(1, 0, .4f), 7, 5, .22f); k.Wall(new Vector3(Side, -6, -34), new Vector3(-12, 0, 0), new Vector3(0, Deck + 6, 0), Vector3.back, 5, 5, .22f); k.Col(.5f, .5f, .48f).Wall(new Vector3(Side - 14, Deck, -34), new Vector3(14, 0, 0), new Vector3(0, 0, 88), Vector3.up, 6, 24, .2f); Kit.Go("hull", g, k.Build(), Kit.Mat("rust", 0, true, true));
            k = new MeshKit().Col(1.5f, 1.45f, 1.3f); k.Wall(new Vector3(Side - 2, Deck, -30), new Vector3(0, 0, 20), Vector3.up * 8, Vector3.right, 8, 4, .2f); k.Wall(new Vector3(Side - 2, Deck, -10), new Vector3(-9, 0, 0), Vector3.up * 8, Vector3.forward, 5, 4, .2f); k.Wall(new Vector3(Side - 2, Deck + 8, -26), new Vector3(0, 0, 12), Vector3.up * 3.5f, Vector3.right, 5, 2, .2f); k.Tube(new Vector3(Side - 6, Deck + 8, -24), new Vector3(Side - 6, Deck + 15, -25), 1.5f, 1.3f, 10, false, false, 3); Kit.Go("bridge", g, k.Build(), Kit.Mat("hull", .01f, true, true));
            k = new MeshKit().Col(1.4f, 1.3f, 1.1f); for (int i = 0; i <= 22; i++) k.Tube(new Vector3(Side, Deck, -34 + i * 3.1f), new Vector3(Side, Deck + 1.1f, -34 + i * 3.1f), .04f, .04f, 4, false); foreach (float y in new[] { .55f, 1.1f }) k.Tube(new Vector3(Side, Deck + y, -34), new Vector3(Side, Deck + y, 34), .035f, .035f, 4, false, false, 12);
            // the crane, reaching out over the side
            k.Col(1.9f, 1.3f, .3f).Tube(new Vector3(Side - 3, Deck, 0), new Vector3(Side - 3, Deck + 6, 0), .7f, .55f, 8, true, false, 3); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(Side - 4.5f, Deck + 5.5f, s * .45f), new Vector3(0, Deck + 8.6f, s * .12f), .11f, .09f, 5, true, false, 4); k.Tube(new Vector3(Side - 3, Deck + 9.5f, s * .3f), new Vector3(0, Deck + 8.6f, s * .12f), .05f, .05f, 4, false, false, 3); } for (int i = 0; i < 7; i++) { float q = i / 7f; k.Tube(Vector3.Lerp(new Vector3(Side - 3, Deck + 6.4f, -.4f), new Vector3(0, Deck + 8.6f, -.12f), q), Vector3.Lerp(new Vector3(Side - 3, Deck + 6.4f, .4f), new Vector3(0, Deck + 8.6f, .12f), q + .12f), .05f, .05f, 4, false); } k.Tube(new Vector3(Side - 3, Deck + 6, 0), new Vector3(Side - 3, Deck + 9.6f, 0), .3f, .1f, 6); k.Tube(new Vector3(0, Deck + 8.6f, -.25f), new Vector3(0, Deck + 8.6f, .25f), .32f, .32f, 10); Kit.Go("crane and rails", g, k.Build(), Kit.Mat("metal", .01f, true));
            k = new MeshKit(); for (int i = 0; i < 14; i++) { if (i % 5 == 2) k.Col(.25f, .2f, .12f); else k.Col(1, .78f, .38f); k.Tube(new Vector3(Side - .02f, 4.2f, -31 + i * 4.8f), new Vector3(Side + .06f, 4.2f, -31 + i * 4.8f), .27f, .27f, 10); } for (int i = 0; i < 5; i++) k.Col(1, .8f, .42f).Box(new Vector3(Side - 1.95f, Deck + 9.6f, -24.5f + i * 2.2f), new Vector3(.1f, 1.1f, 1.5f)); for (int i = 0; i < 6; i++) if (i != 3) k.Col(.9f, .7f, .35f).Box(new Vector3(Side - 1.95f, Deck + 4, -28 + i * 3.1f), new Vector3(.1f, .7f, .7f)); k.Col(1.2f, .1f, .05f).Ball(new Vector3(0, Deck + 9.2f, 0), Vector3.one * .16f, 7, 5); Kit.Go("windows", g, k.Build(), Kit.Mat("white", 1.0f)); k = new MeshKit().Col(1, .95f, .8f); k.Ball(LampAt, new Vector3(.3f, .3f, .3f), 8, 5); Kit.Go("floodlight", g, k.Build(), Kit.Mat("white", 2)); Kit.Label("MV ACHERON", g, new Vector3(Side + .05f, 2.4f, 18), Quaternion.LookRotation(Vector3.left), 1.7f, new Color32(210, 205, 185, 255), new Color32(46, 52, 54, 255));
        }
        static readonly Vector3 LampAt = new Vector3(Side - .4f, Deck + 2.6f, 5.5f);

        static float Wave(float x, float z, float t) => Mathf.Sin(x * .11f + t * 1.1f) * .62f + Mathf.Sin(z * .15f - t * .9f + x * .04f) * .5f + Mathf.Sin((x + z) * .29f + t * 1.9f) * .22f;
        public void Tick(SimState s, Transform ball, float dt)
        {
            bool on = s.Pos.y > at.y - 70; if (Go.activeSelf != on) Go.SetActive(on); if (!on) { Bolt = 0; return; } time += dt; float ox = 0, oz = 0; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = (i - N / 2) * Cell + ox, z = (j - N / 2) * Cell + oz; v[j * N + i] = new Vector3(x, Wave(x, z, time), z); n[j * N + i] = new Vector3(Wave(x - 1, z, time) - Wave(x + 1, z, time), 2, Wave(x, z - 1, time) - Wave(x, z + 1, time)).normalized; } sea.vertices = v; sea.normals = n;
            bool held = s.Phase == Phase.Lobby || s.Phase == Phase.Descent && s.PhaseTime < Sim.WinchTime - .4f; var top = new Vector3(0, Deck + 8.3f, 0); var end = held ? Go.transform.InverseTransformPoint(ball.TransformPoint(new Vector3(0, 1.75f, 0))) : Vector3.MoveTowards(hook.localPosition, new Vector3(0, 5, 0), dt * 3); hook.localPosition = end + (held ? Vector3.up * .15f : Vector3.zero); var dir = top - end; cable.localPosition = end + (held ? Vector3.up * .4f : Vector3.zero); cable.localRotation = Quaternion.FromToRotation(Vector3.up, dir); cable.localScale = new Vector3(1, dir.magnitude - (held ? .4f : 0), 1);
            bool wet = ball.position.y > at.y + 1; if (rain.gameObject.activeSelf != wet) rain.gameObject.SetActive(wet); rain.position = new Vector3(ball.position.x, ball.position.y - 8 - Mathf.Repeat(time * 21, 24), ball.position.z);
            // lightning, and what follows it
            if (s.Pos.y > at.y - 2) { boltT += dt; if ((nextBolt -= dt) < 0) { nextBolt = Random.Range(5f, 13f); boltT = 0; late = Random.Range(.5f, 1.6f); } if (late > 0 && boltT > late) { late = 0; Thunder?.Invoke(); } Bolt = boltT < .55f ? (1 - boltT / .55f) * (Mathf.Repeat(boltT * 13, 1) < .6f ? 1 : .25f) : 0; } else Bolt = 0;
        }
        float late;
        public Vector3 Flood => at + LampAt;
        public Vector3 DeckLight => at + new Vector3(Side + 1.5f, Deck + 3, -14);
        public float Y => at.y;
    }
}
