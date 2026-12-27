using UnityEngine;

namespace HadalLine
{
    /// <summary>The steel ball itself, inside and out: two people back to back, two windows, one hatch.</summary>
    public sealed class Cabin
    {
        public const float R = 1.45f; const float FrontHole = 24.5f, RearHole = 12f;
        public readonly Transform Ball; readonly Game g; readonly Transform inside, outside, water, hatchWheel, hatchJet, suitHand, stranger, strangerHead, fist; readonly Transform[] hollow = new Transform[2], jets = new Transform[SimState.LeakCount], cracks = new Transform[SimState.LeakCount], chest = new Transform[2], head = new Transform[2], props = new Transform[2];
        readonly Transform[] fuses = new Transform[SimState.FuseCount], glassCracks = new Transform[4], dents = new Transform[5], scarIn = new Transform[SimState.LeakCount], scarOut = new Transform[SimState.LeakCount]; readonly Material[] fuseLamps = new Material[SimState.FuseCount]; readonly Material loadLamp; readonly PixelScreen load = new PixelScreen(60, 11); Transform crank, dancer, sparkle, arcs; int shownLoad = -1;
        readonly Material headlamps, tail; float flicker = 1, flash, spin, fistT = 1, fistSide = 1; bool fistPunch; readonly float[] jerk = new float[2], jerkV = new float[2];

        public Cabin(Game game)
        {
            g = game; Ball = new GameObject("The ball").transform; Ball.SetParent(g.transform, false); inside = Kit.Go("inside", Ball).transform; outside = Kit.Go("outside", Ball).transform; float hr = Mathf.Sin(FrontHole * Mathf.Deg2Rad) * R, hz = Mathf.Cos(FrontHole * Mathf.Deg2Rad) * R, rr = Mathf.Sin(RearHole * Mathf.Deg2Rad) * R, rz = Mathf.Cos(RearHole * Mathf.Deg2Rad) * R;
            Kit.Go("hull", inside, new MeshKit().Col(.95f, 1, .95f).Ball(Vector3.zero, Vector3.one * R, 24, 18, FrontHole, 180 - RearHole, true, 1.6f).Build(), Kit.Mat("hull")); var k = new MeshKit();
            void Window(float rad, float z, int s)
            {
                k.Col(.75f, .75f, .72f).Tube(new Vector3(0, 0, s * (z - .02f)), new Vector3(0, 0, s * 1.66f), rad, rad * .99f, 22, false, true, 2); k.Col(1.25f, 1.15f, .85f); int n = rad > .4f ? 16 : 12; for (int i = 0; i < n; i++) { float a = i * 6.28319f / n; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (rad + .045f); k.Tube(o + Vector3.forward * (s * (z - .085f)), o + Vector3.forward * (s * (z + .02f)), .019f, .019f, 6); }
                for (int i = 0; i < 22; i++) { float a0 = i * 6.28319f / 22, a1 = (i + 1) * 6.28319f / 22; Vector3 o0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), o1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0), f = Vector3.forward * (s * (z - .055f)); k.Quad(o0 * (rad - .01f) + f, o0 * (rad + .09f) + f, o1 * (rad + .09f) + f, o1 * (rad - .01f) + f, Vector3.back * s, new Rect(0, 0, .3f, .3f));
                    // the same frame seen from the sea: its back, its edge, and the lip where the port meets the hull
                    var f2 = f + Vector3.forward * (s * .008f); k.Quad(o0 * (rad - .01f) + f2, o0 * (rad + .09f) + f2, o1 * (rad + .09f) + f2, o1 * (rad - .01f) + f2, Vector3.forward * s, new Rect(0, 0, .3f, .3f)); var g0 = Vector3.forward * (s * (z - .015f)); k.Quad(o0 * (rad - .01f) + f, o1 * (rad - .01f) + f, o1 * (rad - .01f) + g0, o0 * (rad - .01f) + g0, -(o0 + o1), new Rect(0, 0, .3f, .1f)); var lip = Vector3.forward * (s * 1.662f); k.Quad(o0 * (rad * .99f) + lip, o0 * (rad + .07f) + lip, o1 * (rad + .07f) + lip, o1 * (rad * .99f) + lip, Vector3.forward * s, new Rect(0, 0, .3f, .3f)); }
            }
            Window(hr, hz, 1); Window(rr, rz, -1);
            k.Col(.7f, .72f, .7f); foreach (float z in new[] { .82f, .18f, -.28f, -1.12f }) { float q = Mathf.Sqrt(R * R - z * z) - .02f; for (int i = 0; i < 22; i++) { float a0 = i * .285599f, a1 = (i + 1) * .285599f; k.Tube(new Vector3(Mathf.Cos(a0) * q, Mathf.Sin(a0) * q, z), new Vector3(Mathf.Cos(a1) * q, Mathf.Sin(a1) * q, z), .024f, .024f, 4, false); } }
            k.Col(1.1f, .7f, .5f); foreach (float x in new[] { -.55f, -.45f, .5f }) k.Tube(new Vector3(x, 1.06f, .7f), new Vector3(x * 1.1f, 1.08f, -.62f), .024f, .024f, 5, false, false, 3); k.Col(1.4f, 1.2f, .7f).Tube(new Vector3(0, 1.40f, .05f), new Vector3(0, 1.30f, .05f), .05f, .09f, 8);
            // two seats sharing one backrest
            k.Col(.6f, .62f, .6f).Box(new Vector3(0, -.58f, .20f), new Vector3(.46f, .10f, .42f)); k.Box(new Vector3(0, -.58f, -.30f), new Vector3(.46f, .10f, .42f)); k.Box(new Vector3(0, -.28f, -.05f), new Vector3(.44f, .52f, .05f)); k.Box(new Vector3(0, -.95f, -.05f), new Vector3(.3f, .7f, .3f));
            // hatch, over the engineer's head
            var hd = SimState.HatchDir; k.Col(1, .95f, .85f).Tube(hd * (R + .05f), hd * (R - .09f), .37f, .37f, 16, true, false); k.Col(.7f, .7f, .68f).Tube(hd * (R - .02f), hd * (R - .12f), .30f, .30f, 14); Kit.Go("fittings", inside, k.Build(), Kit.Mat("metal"));
            var w = new MeshKit().Col(1.5f, .35f, .2f); for (int i = 0; i < 12; i++) { float a = i * .523599f, b = a + .523599f; w.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .19f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .19f, .018f, .018f, 5, false); } for (int i = 0; i < 4; i++) { float a = i * 1.5708f; w.Tube(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .19f, .013f, .013f, 5, false); } w.Tube(new Vector3(0, 0, .12f), Vector3.zero, .025f, .03f, 6); hatchWheel = Kit.Go("hatch wheel", inside, w.Build(), Kit.Mat("white", .10f), hd * (R - .24f), Quaternion.LookRotation(hd, Vector3.forward)).transform;
            Kit.Label("HATCH", inside, hd * (R - .10f) + new Vector3(0, -.24f, -.36f), Quaternion.LookRotation(new Vector3(0, .5f, -.86f)), .05f, new Color32(20, 16, 8, 255), new Color32(210, 160, 40, 255));

            var jetMat = Kit.Blend(Kit.Tex("jet"), new Color(.8f, .9f, .92f, .9f), .10f, false); jetMat.SetVector("_Scroll", new Vector4(0, -4, 0, 0));
            Transform Jet(Vector3 dir) { var jk = new MeshKit().Col(.75f, .9f, .95f); var to = Vector3.Lerp(-dir, new Vector3(0, -.8f, 0), .45f); jk.Tube(Vector3.zero, to * .55f, .005f, .016f, 5, false, false, 3, 3); jk.Tube(to * .55f, to * 1.0f + Vector3.down * .4f, .016f, .05f, 5, false, false, 2, 3); var j = Kit.Go("leak", inside, jk.Build(), jetMat, dir * (R - .03f)).transform; j.gameObject.SetActive(false); return j; }
            var bubble = Kit.Blend(Kit.Tex("jet"), new Color(.7f, .9f, 1, .8f), .25f, false); bubble.SetVector("_Scroll", new Vector4(0, -1.6f, 0, 0));
            for (int i = 0; i < jets.Length; i++)
            {
                var dir = SimState.LeakDir[i]; jets[i] = Jet(dir); var c = Kit.Go("crack", outside, null, null, dir * 1.715f, Quaternion.LookRotation(dir)).transform; cracks[i] = c; var ck = new MeshKit().Col(1.6f, .75f, .25f); var rng = new System.Random(i); Vector3 p = new Vector3(-.26f, -.08f, 0); for (int q = 0; q < 6; q++) { var n = p + new Vector3(.09f, ((float)rng.NextDouble() - .45f) * .16f, 0); ck.Tube(p, n, .022f, .022f, 4, false); if (q % 2 == 1) ck.Tube(n, n + new Vector3(.03f, .11f * (q - 2.5f) * .5f, 0), .016f, .004f, 4, false); p = n; } Kit.Go("glow", c, ck.Build(), Kit.Mat("white", 1.1f));
                var up = Quaternion.Inverse(Quaternion.LookRotation(dir)) * Vector3.up; Kit.Go("bubbles", c, new MeshKit().Tube(Vector3.zero, Vector3.forward * .25f + up * .5f, .03f, .09f, 6, false, false, 2, 2).Tube(Vector3.forward * .25f + up * .5f, Vector3.forward * .3f + up * 2.6f, .09f, .26f, 6, false, false, 4, 4).Build(), bubble);
            }
            hatchJet = Jet(hd); var hk = new MeshKit().Col(.55f, .56f, .5f); for (int i = 0; i < 4; i++) hk.Tube(new Vector3(-.06f + i * .04f, 0, 0), new Vector3(-.07f + i * .045f, -.17f + (i == 0 ? .05f : 0), .03f), .022f, .017f, 6); hk.Ball(new Vector3(0, .06f, 0), new Vector3(.10f, .10f, .05f), 8, 5); suitHand = Kit.Go("its glove", inside, hk.Build(), Kit.Mat("brass", .03f), hd * (R - .1f)).transform; suitHand.gameObject.SetActive(false);
            var waterMat = Kit.Blend(Kit.Tex("water"), new Color(.8f, .95f, .95f, .85f), .12f, false); waterMat.SetVector("_Scroll", new Vector4(.03f, .02f)); water = Kit.Go("water inside", inside, new MeshKit().Wall(new Vector3(-1, 0, -1), Vector3.right * 2, Vector3.forward * 2, Vector3.up, 8, 8, 1.2f).Build(), waterMat).transform;

            for (int i = 0; i < 2; i++) { head[i] = WorldView.MakeCrew(inside, i == 0 ? new Color(1.1f, 1.7f, 2.6f) : new Color(3.2f, 1.7f, .6f), i == 0 ? new Color(.05f, .12f, .24f) : new Color(.45f, .14f, .03f), out chest[i]); chest[i].localPosition = new Vector3(0, -.50f, i == 0 ? .19f : -.29f); var hk2 = new MeshKit().Col(.004f, .004f, .004f); foreach (int s in new[] { -1, 1 }) hk2.Ball(new Vector3(s * .036f, .022f, .082f), new Vector3(.026f, .024f, .022f), 7, 5); hk2.Ball(new Vector3(0, -.062f, .08f), new Vector3(.03f, .04f, .022f), 7, 5); hollow[i] = Kit.Go("hollow", head[i], hk2.Build(), Kit.Mat("white")).transform; hollow[i].gameObject.SetActive(false); }
            stranger = Kit.Go("the passenger", inside, null, null, StrangerAt).transform; strangerHead = Horrors.Stranger(stranger); stranger.gameObject.SetActive(false);
            fist = Kit.Go("your hand", g.transform, Horrors.Hand(new Color(1.15f, .88f, .72f), true), Kit.Mat("skin", .05f)).transform; fist.gameObject.SetActive(false);
            loadLamp = Kit.Mat(Kit.Tex("white"), .2f); FuseBox(); MusicBox(); Wear(hr, rr);

            // ---- from outside
            k = new MeshKit().Col(2.0f, 1.45f, .5f).Ball(Vector3.zero, Vector3.one * 1.7f, 24, 18, Mathf.Asin((hr + .02f) / 1.7f) * Mathf.Rad2Deg, 180 - Mathf.Asin((rr + .02f) / 1.7f) * Mathf.Rad2Deg, false, 1.6f); Kit.Go("shell", outside, k.Build(), Kit.Mat("hull", .01f, true)); k = new MeshKit().Col(1.3f, 1.3f, 1.25f);
            void Ring(float rad, float z) { for (int i = 0; i < 20; i++) { float a = i * .314159f, b = a + .314159f; k.Tube(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, z), new Vector3(Mathf.Cos(b) * rad, Mathf.Sin(b) * rad, z), .05f, .05f, 5, false); } }
            Ring(hr + .06f, 1.65f); Ring(rr + .06f, -1.69f); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * .85f, -1.95f, 1.3f), new Vector3(s * .85f, -1.95f, -1.3f), .08f, .08f, 7, true, false, 4); foreach (float z in new[] { .75f, -.75f }) k.Tube(new Vector3(s * .85f, -1.95f, z), new Vector3(s * .7f, -1.35f, z * .8f), .055f, .055f, 6); k.Tube(new Vector3(s * 2.0f, -.25f, -.75f), new Vector3(s * 2.0f, -.25f, .15f), .26f, .30f, 12, false, false, 2); k.Tube(new Vector3(s * 2.0f, -.25f, -.75f), new Vector3(s * 2.0f, -.25f, .15f), .24f, .28f, 12, false, true, 2); for (int i = 0; i < 12; i++) { float a0 = i * .523599f, a1 = a0 + .523599f; Vector3 E(float a, float r, float z) => new Vector3(s * 2.0f + Mathf.Cos(a) * r, -.25f + Mathf.Sin(a) * r, z); k.Quad(E(a0, .235f, -.752f), E(a0, .265f, -.752f), E(a1, .265f, -.752f), E(a1, .235f, -.752f), Vector3.back, new Rect(0, 0, .1f, .1f)); k.Quad(E(a0, .275f, .152f), E(a0, .305f, .152f), E(a1, .305f, .152f), E(a1, .275f, .152f), Vector3.forward, new Rect(0, 0, .1f, .1f)); } k.Tube(new Vector3(s * 1.6f, -.25f, -.3f), new Vector3(s * 1.78f, -.25f, -.3f), .07f, .07f, 6); k.Tube(new Vector3(s * .5f, 1.45f, .9f), new Vector3(s * .5f, 1.55f, 1.32f), .13f, .17f, 10, true); }
            k.Tube(hd * 1.55f, hd * 1.86f, .46f, .44f, 16); k.Col(1.8f, .5f, .3f); for (int i = 0; i < 12; i++) { float a = i * .523599f, b = a + .523599f; var q = Quaternion.LookRotation(hd, Vector3.forward); k.Tube(hd * 1.96f + q * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .24f, hd * 1.96f + q * new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .24f, .025f, .025f, 5, false); } k.Col(1.4f, 1.35f, 1.2f); foreach (float deg in new[] { 26f, 13, -13, -26 }) { var c = new Vector3(0, Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad)) * 1.74f; k.Tube(c + new Vector3(.5f, 0, .08f), c + new Vector3(.9f, 0, .30f), .025f, .025f, 5); } Kit.Go("frame", outside, k.Build(), Kit.Mat("metal", .01f, true));
            headlamps = Kit.Mat(Kit.Tex("white"), 1); tail = Kit.Mat(Kit.Tex("white"), 1); foreach (int s in new[] { -1, 1 }) { Kit.Go("headlamp", outside, new MeshKit().Tube(new Vector3(s * .5f, 1.555f, 1.325f), new Vector3(s * .5f, 1.558f, 1.34f), .15f, .15f, 12).Build(), headlamps); props[(s + 1) / 2] = Kit.Go("propeller", outside, new MeshKit().Col(1.2f, 1, .6f).Box(Vector3.zero, new Vector3(.46f, .09f, .03f)).Box(Vector3.zero, new Vector3(.09f, .46f, .03f)).Build(), Kit.Mat("brass", .02f), new Vector3(s * 2.0f, -.25f, -.35f)).transform; }
            Kit.Go("tail lamp", outside, new MeshKit().Ball(new Vector3(0, -.75f, -1.60f), Vector3.one * .09f, 8, 5).Build(), tail); Kit.Go("name plate", outside, new MeshKit().At(new Vector3(1.46f, .42f, .80f) * .955f, Quaternion.LookRotation(new Vector3(-1.46f, -.42f, -.80f)).eulerAngles).Col(1.1f, 1.0f, .8f).Box(Vector3.zero, new Vector3(1.30f, .21f, .148f)).Build(), Kit.Mat("metal", .01f)); Kit.Label("HADAL LINE 03", outside, new Vector3(1.46f, .42f, .80f), Quaternion.LookRotation(new Vector3(-1.46f, -.42f, -.80f)), .17f, new Color32(30, 26, 18, 255), new Color32(200, 150, 50, 255));
        }

        // ------------------------------------------------------------------ what hangs between the seats

        static readonly Vector3 boxAt = new Vector3(-1.13f, -.02f, -.04f), tuneAt = new Vector3(1.06f, -.20f, -.02f); static readonly Quaternion boxR = Quaternion.LookRotation(Vector3.left), tuneR = Quaternion.LookRotation(Vector3.right);
        /// <summary>Where each fuse sits, in the ball's own axes.</summary>
        public static Vector3 FuseAt(int i) => boxAt + boxR * new Vector3(-.213f + i * .142f, -.02f, -.05f); public static Vector3 MusicAt => tuneAt;

        void FuseBox()
        {
            Vector3 L(float x, float y, float z) => boxAt + boxR * new Vector3(x, y, z); var ink = new Color32(214, 206, 170, 255); var dark = new Color32(18, 22, 20, 255); var k = new MeshKit().At(boxAt, boxR.eulerAngles).Col(.85f, .9f, .85f).Box(new Vector3(0, 0, .04f), new Vector3(.66f, .46f, .10f)); k.Col(1.5f, 1.2f, .4f).Box(new Vector3(0, .205f, -.018f), new Vector3(.64f, .03f, .02f)).Box(new Vector3(0, -.205f, -.018f), new Vector3(.64f, .03f, .02f)); k.Col(.25f, .26f, .25f); for (int i = 0; i < 4; i++) k.Box(new Vector3(-.213f + i * .142f, -.02f, -.012f), new Vector3(.085f, .17f, .006f)); k.Col(1.2f, .8f, .5f); foreach (float x in new[] { -.22f, -.08f, .1f, .24f }) k.Tube(new Vector3(x, .23f, .05f), new Vector3(x * .8f, .80f, .30f), .022f, .022f, 6); foreach (float x in new[] { -.15f, .15f }) k.Tube(new Vector3(x, -.23f, .05f), new Vector3(x * .9f, -.72f, .28f), .026f, .026f, 6); Kit.Go("fuse box", inside, k.Build(), Kit.Mat("panel", .07f));
            for (int i = 0; i < SimState.FuseCount; i++)
            {
                float x = -.213f + i * .142f; fuseLamps[i] = Kit.Mat(Kit.Tex("white"), .5f); Kit.Go("fuse lamp", inside, new MeshKit().Ball(Vector3.zero, Vector3.one * .015f, 7, 4).Build(), fuseLamps[i], L(x, .10f, -.015f)); k = new MeshKit().Col(1.7f, 1.3f, .5f); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(0, s * .040f, 0), new Vector3(0, s * .068f, 0), .024f, .024f, 8); k.Col(1.5f, .35f, .2f).Box(new Vector3(0, 0, -.045f), new Vector3(.03f, .06f, .025f)).Box(new Vector3(0, 0, -.022f), new Vector3(.012f, .02f, .03f)); k.Col(1.2f, 1.5f, 1.5f).Tube(new Vector3(0, -.04f, 0), new Vector3(0, .04f, 0), .019f, .019f, 8); fuses[i] = Kit.Go("fuse", inside, k.Build(), Kit.Mat("metal", .34f), FuseAt(i), boxR).transform; Kit.Label(((Fuse)i).ToString().ToUpperInvariant(), inside, L(x, -.145f, -.013f), boxR, .034f, ink, dark);
            }
            Kit.Panel("load", inside, load.Tex, L(-.06f, .155f, -.012f), boxR, .30f, .055f, .8f); Kit.Go("overload lamp", inside, new MeshKit().Ball(Vector3.zero, Vector3.one * .026f, 8, 5).Build(), loadLamp, L(.20f, .155f, -.015f)); k = new MeshKit().Col(1, .9f, .5f); for (int i = 0; i < 9; i++) k.Tube(Vector3.zero, Quaternion.Euler(i * 40, i * 77, 0) * Vector3.forward * .13f, .006f, .001f, 3); sparkle = Kit.Go("sparks", inside, k.Build(), Kit.Mat("white", 3), L(0, 0, -.05f)).transform; Show(sparkle, false);
        }

        void MusicBox()
        {
            // somebody's daughter gave it to somebody, a long time ago
            Vector3 L(float x, float y, float z) => tuneAt + tuneR * new Vector3(x, y, z); var k = new MeshKit().At(tuneAt, tuneR.eulerAngles).Col(.9f, .9f, .9f).Box(new Vector3(0, -.10f, .06f), new Vector3(.40f, .03f, .30f)); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .15f, -.11f, .02f), new Vector3(s * .15f, -.26f, .19f), .014f, .014f, 5); Kit.Go("shelf", inside, k.Build(), Kit.Mat("metal", .03f));
            k = new MeshKit().At(tuneAt, tuneR.eulerAngles).Col(1.7f, 1.3f, 1.2f).Box(new Vector3(0, -.025f, .02f), new Vector3(.24f, .12f, .17f)); k.Col(1.4f, 1.0f, .9f); var m = k.M; k.M = m * Matrix4x4.TRS(new Vector3(0, .035f, .105f), Quaternion.Euler(18, 0, 0), Vector3.one); k.Box(new Vector3(0, .085f, 0), new Vector3(.24f, .17f, .02f)); Kit.Go("music box", inside, k.Build(), Kit.Mat("wood", .16f)); Kit.Go("velvet", inside, new MeshKit().At(L(0, .037f, .02f), tuneR.eulerAngles).Col(.5f, .05f, .08f).Box(Vector3.zero, new Vector3(.21f, .008f, .14f)).Build(), Kit.Mat("white", .10f)); var mir = new MeshKit().Col(.45f, .55f, .6f); mir.M = Matrix4x4.TRS(tuneAt, tuneR, Vector3.one) * Matrix4x4.TRS(new Vector3(0, .035f, .092f), Quaternion.Euler(18, 0, 0), Vector3.one); mir.Box(new Vector3(0, .085f, 0), new Vector3(.18f, .12f, .006f)); Kit.Go("mirror", inside, mir.Build(), Kit.Mat("white", .12f));
            crank = Kit.Go("crank", inside, new MeshKit().Col(1.8f, 1.4f, .5f).Tube(Vector3.zero, new Vector3(.045f, 0, 0), .008f, .008f, 6).Tube(new Vector3(.04f, 0, 0), new Vector3(.04f, .055f, 0), .007f, .007f, 6).Tube(new Vector3(.04f, .055f, 0), new Vector3(.085f, .055f, 0), .012f, .012f, 7).Build(), Kit.Mat("brass", .25f), L(.12f, -.025f, .02f), tuneR).transform;
            k = new MeshKit().Col(1.6f, 1.5f, 1.4f); k.Tube(Vector3.zero, new Vector3(0, .012f, 0), .045f, .04f, 12); k.Tube(new Vector3(0, .012f, 0), new Vector3(0, .05f, 0), .004f, .005f, 5); k.Col(1.7f, .9f, 1.0f).Tube(new Vector3(0, .046f, 0), new Vector3(0, .066f, 0), .036f, .010f, 9); k.Col(1.6f, 1.3f, 1.1f).Tube(new Vector3(0, .066f, 0), new Vector3(0, .092f, 0), .009f, .011f, 6).Ball(new Vector3(0, .104f, 0), Vector3.one * .012f, 7, 5); foreach (int s in new[] { -1, 1 }) k.Tube(new Vector3(s * .008f, .088f, 0), new Vector3(s * .026f, .122f, 0), .0035f, .002f, 4).Tube(new Vector3(s * .026f, .122f, 0), new Vector3(s * .004f, .142f, 0), .0035f, .002f, 4); dancer = Kit.Go("dancer", inside, k.Build(), Kit.Mat("skin", .4f), L(0, .04f, .01f), tuneR).transform;
        }

        // ------------------------------------------------------------------ what the dive does to the ball, and what no torch can undo

        static readonly Vector3[] dentDir = { new Vector3(.62f, .72f, .30f), new Vector3(-.30f, .93f, .10f), new Vector3(.86f, .42f, -.22f), new Vector3(-.80f, -.36f, .48f), new Vector3(.72f, -.42f, -.55f) };
        void Wear(float hr, float rr)
        {
            var bead = Kit.Mat("metal", .05f); for (int i = 0; i < scarIn.Length; i++)
            {
                var d = SimState.LeakDir[i]; var rng = new System.Random(40 + i); MeshKit Plate(float size, Color c) { var k = new MeshKit().Col(c).Box(Vector3.zero, new Vector3(size, size * .72f, .035f)); k.Col(1.5f, 1.4f, 1.3f); for (int s = -1; s <= 1; s += 2) for (int q = 0; q < 6; q++) { float x = (q - 2.5f) * size * .18f; k.Ball(new Vector3(x, s * size * .36f, -.012f + (float)rng.NextDouble() * .01f), new Vector3(size * .10f, size * .05f, .025f), 6, 4); if (q % 5 == 0) k.Ball(new Vector3(x, s * size * .24f, -.02f), Vector3.one * .02f, 6, 4); } return k; }
                scarOut[i] = Kit.Go("patch", outside, Plate(.55f, new Color(1.3f, .8f, .55f)).Build(), bead, d * 1.715f, Quaternion.LookRotation(-d) * Quaternion.Euler(0, 0, i * 37)).transform; scarIn[i] = Kit.Go("patch inside", inside, Plate(.26f, new Color(1.0f, .55f, .35f)).Col(.35f, .16f, .08f).Tube(new Vector3(.02f, -.08f, -.006f), new Vector3(.03f, -.36f, .05f), .02f, .006f, 5).Build(), bead, d * (R - .02f), Quaternion.LookRotation(d)).transform; Show(scarOut[i], false); Show(scarIn[i], false);
            }
            for (int i = 0; i < dents.Length; i++) { var d = dentDir[i].normalized; var k = new MeshKit().Col(.62f, .60f, .56f).Ball(Vector3.zero, new Vector3(.34f, .27f, .13f), 12, 7); k.Col(.22f, .20f, .18f); for (int q = 0; q < 5; q++) { float a = q * 1.26f + i; k.Tube(new Vector3(0, 0, -.13f), new Vector3(Mathf.Cos(a) * .25f, Mathf.Sin(a) * .2f, -.055f), .006f, .002f, 4); } dents[i] = Kit.Go("dent", inside, k.Build(), Kit.Mat("hull"), d * (R + .02f), Quaternion.LookRotation(d)).transform; Show(dents[i], false); }
            for (int lv = 0; lv < 4; lv++) { var k = new MeshKit().Col(.85f, .95f, 1); var rng = new System.Random(70 + lv); float U() => (float)rng.NextDouble(); foreach (int s in new[] { 1, -1 }) { float rad = s > 0 ? hr : rr, z = s * 1.60f; float ca = lv * 2.3f + (s > 0 ? .6f : 2); var c = new Vector3(Mathf.Cos(ca), Mathf.Sin(ca), 0) * rad * (.86f - lv * .17f); int arms = 6 + lv * 2; for (int q = 0; q < arms; q++) { float a = q * 6.283f / arms + U() * .5f; var p = c; float step = rad * (.13f + lv * .035f); for (int j = 0; j < 6; j++) { a += (U() - .5f) * .75f; var n = p + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * step * (.6f + U() * .6f); if (n.magnitude > rad * .985f) break; float w = Mathf.Lerp(.0042f, .0014f, j / 6f) * (s > 0 ? 1 : .6f); k.Tube(p + Vector3.forward * z, n + Vector3.forward * z, w, w, 3, false); p = n; } } } glassCracks[lv] = Kit.Go("cracked glass", inside, k.Build(), Kit.Mat("white", .10f, false, true)).transform; Show(glassCracks[lv], false); }
            var ark = new MeshKit().Col(.7f, 1.1f, 2.2f); var ar = new System.Random(9); for (int i = 0; i < 9; i++) { var p = Quaternion.Euler(ar.Next(360), ar.Next(360), 0) * Vector3.forward; var turn = Quaternion.Euler(ar.Next(-16, 16), ar.Next(-16, 16), ar.Next(-16, 16)); for (int j = 0; j < 9; j++) { var n = (turn * Quaternion.Euler(ar.Next(-14, 14), ar.Next(-14, 14), 0) * p).normalized; ark.Tube(p * 1.80f, n * 1.80f, .014f, .010f, 4, false); p = n; } } arcs = Kit.Go("arcs", Ball, ark.Build(), Kit.Mat("white", 2.4f, false, true)).transform; Show(arcs, false);
        }

        void Between(SimState s, SeatInput[] ins, float dt)
        {
            bool hot = s.Load > SimState.SafeLoad; for (int i = 0; i < fuses.Length; i++) { bool on = s.HasFuse((Fuse)i); fuses[i].localPosition = Vector3.Lerp(fuses[i].localPosition, FuseAt(i) + (on ? Vector3.zero : boxR * new Vector3(0, -.03f, -.075f)) + (hot && on ? Random.insideUnitSphere * .003f : Vector3.zero), dt * 14); fuses[i].localRotation = Quaternion.Slerp(fuses[i].localRotation, boxR * Quaternion.Euler(on ? 0 : -24, 0, 0), dt * 14); Glow(fuseLamps[i], on && s.Current, hot ? new Color(1, .4f, .05f) : new Color(.15f, 1, .3f)); }
            Glow(loadLamp, hot && Mathf.Repeat(Time.time * (3 + s.Overload * 2), 1) < .5f, new Color(1, .06f, .03f)); Show(sparkle, hot && Random.value < s.Overload * .16f); sparkle.localRotation = Random.rotation; sparkle.localPosition = FuseAt(Random.Range(0, 4)) + Vector3.right * .04f; int now = s.Load * 10 + (hot ? Mathf.CeilToInt(Sim.OverloadTime - s.Overload) : 0); if (now != shownLoad) { shownLoad = now; load.Clear(new Color32(6, 12, 8, 255)); load.TextC(30, 2, hot ? "OUT IN " + now % 10 : "LOAD " + s.Load + "/2", hot ? new Color32(255, 70, 50, 255) : new Color32(120, 255, 160, 255)); load.Apply(); }
            bool winding = ins[0].Music && !s.C[0].Out || ins[1].Music && !s.C[1].Out; if (winding) crank.Rotate(-520 * dt, 0, 0, Space.Self); else if (s.Tune > 0) crank.Rotate(60 * dt, 0, 0, Space.Self); if (s.Tune > 0) dancer.Rotate(0, (60 + s.Tune * 6) * dt, 0, Space.Self);
            for (int i = 0; i < glassCracks.Length; i++) Show(glassCracks[i], s.MaxHull < 86 - i * 15); for (int i = 0; i < dents.Length; i++) Show(dents[i], s.MaxHull < 91 - i * 12); for (int i = 0; i < scarIn.Length; i++) { bool sc = s.Scars[i] > 0; Show(scarIn[i], sc && s.Leaks[i] <= 0); Show(scarOut[i], sc && s.Leaks[i] <= 0); }
            Show(arcs, s.Stun > 0 && Mathf.Repeat(Time.time * 13, 1) < .6f); if (s.Stun > 0) arcs.localRotation = Random.rotation;
        }
        static void Glow(Material m, bool on, Color c) { m.SetColor("_Color", on ? c : c * .12f); m.SetFloat("_Emission", on ? 1.7f : .15f); }
        /// <summary>The box threw every fuse at once: a moment of nothing at all.</summary>
        public void Blackout() => flicker = -6;
        /// <summary>For somebody who has been down here too long, the other seat can be empty.</summary>
        public bool Gone;

        static readonly Vector3 StrangerAt = new Vector3(.62f, -.56f, -.05f);
        /// <summary>Where the lampreys bite, seen from the seat behind that window: 0-2 in front, 3-5 at the back.</summary>
        public static Vector3 MouthAt(int i) => i switch { 0 => new Vector3(-.28f, .17f, 1.50f), 1 => new Vector3(.29f, .10f, 1.50f), 2 => new Vector3(0, -.22f, 1.50f), 3 => new Vector3(-.125f, .10f, 1.52f), 4 => new Vector3(.13f, .05f, 1.52f), _ => new Vector3(-.01f, -.12f, 1.52f) };

        public void Pose(Vector3 p, float yaw, float pitch, float roll) { Ball.SetPositionAndRotation(p, Quaternion.Euler(pitch, yaw, roll)); Shader.SetGlobalVector("_HBall", new Vector4(p.x, p.y, p.z, 1.69f)); }
        public void Flash() => flash = 1;
        /// <summary>Somebody's head takes a hit.</summary>
        public void Slapped(int seat, float side) => jerkV[seat] += side * 900;
        /// <summary>Your own hand: a slap from the side, or a punch straight ahead.</summary>
        public void Swing(float side, bool punch) { fistT = 0; fistSide = side; fistPunch = punch; }

        static void Show(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        /// <param name="who">The seat this player is in, so their own body stays out of the way.</param>
        public void Tick(SimState s, Role who, SeatInput[] ins, bool viewOutside, bool madness, float dt)
        {
            Show(outside, viewOutside); float t = Time.time; float squeeze = 1 - .08f * (1 - s.Hull / 100f) - .02f * Mathf.Sin(t * .35f) * (1 - s.Hull / 130f); inside.localScale = Vector3.Lerp(inside.localScale, new Vector3(squeeze, squeeze, 1), dt); // the hull really does come in on you
            for (int i = 0; i < jets.Length; i++) { bool on = s.Leaks[i] > 0, weep = !on && s.MaxHull < 82 && s.Scars[i] > 0; Show(jets[i], on || weep); Show(cracks[i], on); if (weep) jets[i].localScale = new Vector3(.22f, Random.Range(.25f, .5f), .22f); if (!on) continue; float j = .5f + s.Leaks[i] * .5f; jets[i].localScale = new Vector3(j * Random.Range(.75f, 1.25f), j * Random.Range(.9f, 1.1f), j * Random.Range(.75f, 1.25f)); cracks[i].localScale = Vector3.one * (.35f + .65f * s.Leaks[i]); }
            bool atHatch = s.Is(Foe.Suit, Mode.Press); float forced = atHatch ? s.Danger : 0; bool gap = forced > .35f, holding = ins[0].Hatch || ins[1].Hatch; Show(hatchJet, gap); if (gap) hatchJet.localScale = Vector3.one * (forced * Random.Range(1.0f, 1.6f)); spin += dt * (atHatch ? (holding ? -60 : 150) * (Mathf.Repeat(t, .9f) < .45f ? 1 : .1f) : 0); hatchWheel.localRotation = Quaternion.LookRotation(SimState.HatchDir, Vector3.forward) * Quaternion.Euler(0, 0, spin + Mathf.Max(s.C[0].Hatch, s.C[1].Hatch) * 400);
            Show(suitHand, forced > .5f); if (forced > .5f) { suitHand.localPosition = SimState.HatchDir * (R - .08f - (forced - .5f) * .5f) + new Vector3(.25f, 0, 0); suitHand.localRotation = Quaternion.Euler(Mathf.Sin(t * 7) * 14, 160, Mathf.Sin(t * 5) * 10); }
            float level = WaterLevel(s), wr = Mathf.Sqrt(Mathf.Max(.02f, R * R - level * level)) * .74f; water.localPosition = new Vector3(0, level + Mathf.Sin(t * 1.7f) * .008f, 0); water.localScale = new Vector3(wr, 1, wr); water.gameObject.SetActive(s.Water > 1);
            Between(s, ins, dt);

            for (int i = 0; i < 2; i++)
            {
                bool here = (int)who != i && !Gone && !s.C[i].Out && !viewOutside && (i == 0 || s.Phase != Phase.Lobby || s.Partner || g.Solo) && (i == 1 || s.Phase != Phase.Lobby || s.Partner || g.Solo); Show(chest[i], here); if (!here) continue; float ly = ins[i].LookYaw, lp = ins[i].LookPitch; bool panic = s.C[i].Panic > 0; if (panic) { ly = Mathf.Sin(t * 9) * 50; lp = 20 + Mathf.Sin(t * 13) * 12; }
                jerkV[i] += (-jerk[i] * 160 - jerkV[i] * 10) * dt; jerk[i] += jerkV[i] * dt; float body = Mathf.Clamp(ly * .45f, -70, 70); chest[i].localRotation = Quaternion.Slerp(chest[i].localRotation, Quaternion.Euler(0, body + i * 180, 0), dt * 8); head[i].localRotation = Quaternion.Slerp(head[i].localRotation, Quaternion.Euler(Mathf.Clamp(lp, -45, 40), Mathf.Clamp(ly - body, -100, 100), 0), dt * 10) * Quaternion.Euler(0, jerk[i] * dt * 6, jerk[i] * dt * -9); Show(hollow[i], madness);
            }

            // the one who was not on the list. It is always looking at you, whoever you are
            bool third = s.Foe == Foe.Passenger && s.Mode != Mode.Leave && !viewOutside; Show(stranger, third && !(s.FoeLit && Mathf.Repeat(t * 9, 1) < s.Ward * .8f)); if (third)
            {
                var eye = g.Rig.Cam.transform.position; var to = Ball.InverseTransformPoint(eye) - StrangerAt; to.y = 0; stranger.localPosition = StrangerAt + to.normalized * (s.Danger * .16f) + Random.insideUnitSphere * (.003f + s.Ward * .02f); stranger.localRotation = Quaternion.Slerp(stranger.localRotation, Quaternion.LookRotation(to.normalized), dt * 1.5f); strangerHead.rotation = Quaternion.Slerp(strangerHead.rotation, Quaternion.LookRotation(eye - strangerHead.position, Ball.up) * Quaternion.Euler(0, 0, 12 + Mathf.Sin(t * .7f) * 9), dt * 5);
            }

            if (fistT < 1)
            {
                fistT = Mathf.Min(1, fistT + dt * (fistPunch ? 4.2f : 3.4f)); var cam = g.Rig.Cam.transform; float k = fistT, reach = Mathf.Sin(k * 3.14159f); Show(fist, true); if (fistPunch) fist.SetPositionAndRotation(cam.TransformPoint(new Vector3(fistSide * .16f, -.20f + reach * .10f, .18f + reach * .42f)), cam.rotation * Quaternion.Euler(-14, fistSide * -10, 0)); else fist.SetPositionAndRotation(cam.TransformPoint(new Vector3(fistSide * Mathf.Lerp(.42f, -.30f, k), -.10f + reach * .06f, .20f + reach * .20f)), cam.rotation * Quaternion.Euler(0, fistSide * Mathf.Lerp(40, -60, k), fistSide * -80)); if (fistT >= 1) Show(fist, false);
            }
            headlamps.SetColor("_Color", new Color(1, .96f, .8f) * (s.LampLit ? 1 : .06f)); headlamps.SetFloat("_Emission", s.LampLit ? 1.6f : .05f); tail.SetColor("_Color", new Color(1, .06f, .03f) * (s.LampLit ? 1 : .1f)); foreach (var q in props) q.Rotate(0, 0, (s.DriveLive ? ins[0].Z * 900 + ins[0].X * 300 : 0) * dt, Space.Self);
        }
        public static float WaterLevel(SimState s) => Mathf.Lerp(-1.32f, .66f, s.Water / 100f);

        /// <summary>All the light there is, for whichever pair of eyes is looking. The shader takes eight, so the ones that matter come first.</summary>
        public void Light(SimState s, WorldView view, Role who, SeatInput[] ins, Vector3[] divers, bool alarm, float dt)
        {
            var rig = g.Rig; var L = rig.Lights; L.Clear(); int me = (int)who; bool isOut = s.C[me].Out; flash = Mathf.MoveTowards(flash, 0, dt * 1.9f); view.Air(s, rig, out var tone, out float bolt); var pos = Ball.position; var rot = Ball.rotation;
            bool sick = s.Power < 15 || s.Foe != Foe.None && (s.Mode == Mode.Press || s.Mode == Mode.Grip); if (flicker > 0 && Random.value < dt * (sick ? 7 : s.MaxHull < 60 ? 1 : .25f)) flicker = Random.Range(.05f, .6f); flicker = Mathf.MoveTowards(flicker, 1, dt * 3.5f);
            if (flash > 0) L.Add(HLight.Point(pos + rot * new Vector3(0, .4f, 1.9f), 46, new Color(1.5f, 2.1f, 3.4f) * (flash * (Mathf.Repeat(Time.time * 17, 1) < .7f ? 1 : .3f)))); if (bolt > .02f) L.Add(HLight.Point(pos + new Vector3(18, 34, 30), 150, new Color(1.6f, 1.9f, 2.6f) * bolt));
            if (s.LampLit) { var fw = rot * Quaternion.Euler(6, 0, 0) * Vector3.forward; L.Add(HLight.Spot(pos + fw * 1.75f + Vector3.up * .5f, fw, 46, 32, new Color(2.3f, 2.25f, 1.85f) * Mathf.Lerp(.35f, 1, flicker))); }
            void Torch(int i) { if (!s.C[i].TorchLit) return; var f = ins[i].Look * Vector3.forward; L.Add(HLight.Spot(divers[i] + Vector3.up * .22f - f * .3f, f, 30, 30, new Color(1.7f, 1.75f, 1.6f))); } Torch(me);
            if (s.FlareLit) L.Add(HLight.Point(view.FlareAt, 34, new Color(3.2f, 1.0f, .25f) * (Random.Range(.7f, 1.1f) * Mathf.Min(1, s.FlareLife)))); if (s.Foe == Foe.Angler && s.Mode != Mode.Leave) L.Add(HLight.Point(view.LureAt, 22, new Color(.7f, 1.5f, 1.25f) * (1 + .25f * Mathf.Sin(Time.time * 2.3f))));
            if (s.CabinLit) L.Add(HLight.Point(rot * new Vector3(0, 1.12f, .05f) + pos, 3.0f, new Color(1.0f, .66f, .32f) * (1.55f * Mathf.Max(0, flicker)))); for (int i = 0; i < 2; i++) if (s.C[i].Out && s.C[i].Welding) L.Add(HLight.Point(view.SparkAt[i], 6, new Color(1.6f, 1.9f, 2.6f) * Random.Range(.25f, 1.2f)));
            if (s.Stun > 0) L.Add(HLight.Point(pos, 7, new Color(.5f, .9f, 2.2f) * Random.Range(.1f, 1.1f))); view.LifeLights(s, pos, L); if (s.Load > SimState.SafeLoad && !isOut) L.Add(HLight.Point(pos + rot * new Vector3(-.8f, .1f, -.04f), 1.8f, new Color(1.4f, .5f, .1f) * Random.Range(.2f, 1)));
            view.ShipLights(s, L); float scr = s.Power > 0 ? s.CabinLit ? .75f : .42f : 0; if (alarm && !isOut) L.Add(HLight.Point(pos + rot * new Vector3(0, .7f, 0), 2.8f, new Color(1.5f, .06f, .03f))); if (!isOut) { int f = me == 0 ? 1 : -1; L.Add(HLight.Point(pos + rot * new Vector3(0, -.12f, .72f * f), 1.15f, new Color(.16f, .55f, .28f) * scr)); L.Add(HLight.Point(pos + rot * new Vector3(0, -.12f, -.72f * f), 1.15f, new Color(.16f, .55f, .28f) * scr)); }
            Torch(1 - me); if (s.LampLit) { var bk = rot * new Vector3(0, -.12f, -1); L.Add(HLight.Spot(pos + bk * 1.8f, bk, 24, 62, new Color(1.5f, .10f, .05f))); } if (s.Phase == Phase.Descent) L.Add(HLight.Point(pos + rot * new Vector3(0, 0, 1.5f), 2.2f, tone * 5));
        }
        public void Destroy() { if (Ball != null) Object.Destroy(Ball.gameObject); if (fist != null) Object.Destroy(fist.gameObject); }
    }
}
