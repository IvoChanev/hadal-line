using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>The capsule: two metres of steel, one small window, and no idea where you are.</summary>
    public sealed class PilotSeat : Seat
    {
        const float R = 1.15f; const float HoleAngle = 18.5f;
        static readonly Color32 Ink = new Color32(214, 206, 170, 255), Dark = new Color32(18, 22, 20, 255), Crt = new Color32(120, 255, 160, 255), Dim = new Color32(40, 110, 66, 255), Amber = new Color32(255, 176, 60, 255), Bad = new Color32(255, 70, 50, 255);
        static readonly Vector3[] leakDir = { new Vector3(-.62f, .5f, .55f), new Vector3(.68f, .52f, .4f), new Vector3(-.93f, .12f, -.35f), new Vector3(.86f, .05f, -.5f), new Vector3(.05f, .35f, -.94f), new Vector3(.25f, .95f, -.25f) };

        readonly PixelScreen nav = new PixelScreen(96, 72), telex = new PixelScreen(126, 94); readonly List<Gauge> gauges = new List<Gauge>(); readonly Transform[] jets = new Transform[SimState.LeakCount]; readonly Transform water; readonly Material waterMat;
        readonly Dictionary<string, Transform> levers = new Dictionary<string, Transform>(); readonly Material lineLamp, alertLamp; readonly Material[] breakerLamps = new Material[4]; Transform scrubWheel, crankWheel, ballast, face; readonly Transform cabin;
        float nextDraw, lean, flicker = 1, flash; public float Breath { get; private set; } public readonly Transform FaceAnchor; float hallucination;

        sealed class Gauge { public Transform Needle; public System.Func<float> Value; public float Shown; }

        public PilotSeat(Game g) : base(g, "Capsule")
        {
            Eye = new Vector3(0, .12f, -.12f); LookPitch = 13; cabin = new GameObject("Cabin").transform; cabin.SetParent(Root, false);
            var hull = new MeshKit().Col(.95f, 1, .95f).Ball(Vector3.zero, Vector3.one * R, 22, 16, HoleAngle, 180, true, 1.4f).Build(); Kit.Go("hull", cabin, hull, Kit.Mat("hull"));
            float hr = Mathf.Sin(HoleAngle * Mathf.Deg2Rad) * R, hz = Mathf.Cos(HoleAngle * Mathf.Deg2Rad) * R; var k = new MeshKit();
            k.Col(.75f, .75f, .72f).Tube(new Vector3(0, 0, hz - .02f), new Vector3(0, 0, 1.27f), hr, hr * .97f, 22, false, true, 2); k.Col(1.25f, 1.15f, .85f); // window throat
            for (int i = 0; i < 16; i++) { float a = i * 6.28319f / 16; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); k.Tube(o * (hr + .045f) + Vector3.forward * (hz - .075f), o * (hr + .045f) + Vector3.forward * (hz + .02f), .019f, .019f, 6); }
            for (int i = 0; i < 22; i++) { float a0 = i * 6.28319f / 22, a1 = (i + 1) * 6.28319f / 22; Vector3 o0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), o1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0), f = Vector3.forward * (hz - .045f); k.Quad(o0 * (hr - .01f) + f, o0 * (hr + .09f) + f, o1 * (hr + .09f) + f, o1 * (hr - .01f) + f, Vector3.back, new Rect(0, 0, .3f, .3f)); }
            // ribs and pipes, so there is never a clean stretch of wall to rest your eyes on
            k.Col(.7f, .72f, .7f); foreach (float z in new[] { .45f, -.25f, -.75f }) { float rr = Mathf.Sqrt(R * R - z * z) - .02f; for (int i = 0; i < 20; i++) { float a0 = i * .31416f, a1 = (i + 1) * .31416f; k.Tube(new Vector3(Mathf.Cos(a0) * rr, Mathf.Sin(a0) * rr, z), new Vector3(Mathf.Cos(a1) * rr, Mathf.Sin(a1) * rr, z), .024f, .024f, 4, false); } }
            k.Col(1.1f, .7f, .5f); foreach (float x in new[] { -.42f, -.33f, .38f }) k.Tube(new Vector3(x, .86f, .5f), new Vector3(x * 1.15f, .84f, -.62f), .022f, .022f, 5, false, false, 3);
            k.Col(.6f, .62f, .6f).Box(new Vector3(0, -.62f, -.35f), new Vector3(.55f, .1f, .5f)); k.Box(new Vector3(0, -.2f, -.66f), new Vector3(.5f, .8f, .08f)); Kit.Go("fittings", cabin, k.Build(), Kit.Mat("metal"));

            BuildDash(); BuildSides();
            lineLamp = Lamp(D(.17f, .175f, .012f), "LINE", D(.235f, .175f, .012f)); alertLamp = Lamp(D(-.17f, .175f, .012f), "ALERT", D(-.10f, .175f, .012f));

            // leaks
            var jetMat = Kit.Blend(Kit.Tex("jet"), new Color(.8f, .9f, .92f, .9f), .10f, false); jetMat.SetVector("_Scroll", new Vector4(0, -4, 0, 0));
            for (int i = 0; i < jets.Length; i++)
            {
                var dir = leakDir[i].normalized; var p = dir * (R - .03f); int id = i; var jk = new MeshKit(); jk.Col(.75f, .9f, .95f); var to = Vector3.Lerp(-dir, new Vector3(0, -.8f, .1f), .45f); jk.Tube(Vector3.zero, to * .5f, .004f, .014f, 5, false, false, 3, 3); jk.Tube(to * .5f, to * .9f + Vector3.down * .35f, .014f, .045f, 5, false, false, 2, 3);
                jets[i] = Kit.Go("leak " + i, cabin, jk.Build(), jetMat, p).transform; jets[i].gameObject.SetActive(false);
                Add(p, .17f, () => $"WELD LEAK  {Mathf.CeilToInt(G.S.Leaks[id] * 100)}%  [HOLD]", null, true, 100 + i, null, () => G.S.Leaks[id] > 0);
            }
            var disc = new MeshKit().Wall(new Vector3(-1, 0, -1), Vector3.right * 2, Vector3.forward * 2, Vector3.up, 8, 8, 1.2f); waterMat = Kit.Blend(Kit.Tex("water"), new Color(.8f, .95f, .95f, .85f), .12f, false); waterMat.SetVector("_Scroll", new Vector4(.03f, .02f)); water = Kit.Go("bilge water", cabin, disc.Build(), waterMat).transform;
            FaceAnchor = new GameObject("outside the glass").transform; FaceAnchor.SetParent(Root, false); FaceAnchor.localPosition = new Vector3(0, 0, 1.52f);
        }

        // ------------------------------------------------------------------ construction

        static readonly Vector3 dashC = new Vector3(0, -.43f, .60f), dashU = new Vector3(0, .60f, .80f), dashN = new Vector3(0, .80f, -.60f); static readonly Quaternion dashRot = Quaternion.LookRotation(-dashN, dashU);
        static Vector3 D(float x, float y, float o) => dashC + Vector3.right * x + dashU * y + dashN * o;

        void BuildDash()
        {
            var k = new MeshKit().Col(1.1f, 1.15f, 1.1f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, dashU * .46f, dashN, 14, 6, 2f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, Vector3.down * .4f, Vector3.back, 10, 4, 2f); Kit.Go("dash", cabin, k.Build(), Kit.Mat("panel"));
            var b = new MeshKit().Col(.5f, .5f, .48f); foreach (float x in new[] { -.165f, .165f }) { b.At(D(x, .035f, .004f), dashRot.eulerAngles); b.Box(Vector3.zero, new Vector3(.325f, .255f, .012f)); } Kit.Go("bezels", cabin, b.Build(), Kit.Mat("metal"));
            Kit.Panel("NAV", cabin, nav.Tex, D(-.165f, .035f, .014f), dashRot, .295f, .222f, 1.05f); Kit.Panel("TELEX", cabin, telex.Tex, D(.165f, .035f, .014f), dashRot, .295f, .222f, 1.05f);
            Add(D(-.165f, .035f, 0), .13f, () => $"HDG {G.S.Heading:000}  DEPTH {G.S.Depth:0}  ALT {Alt():0}  SPD {G.S.Speed:0.0}"); Add(D(.165f, .035f, 0), .13f, () => "TELEX  [T] TYPE  [V] TALK" + (G.LineLit ? "" : "   LINE IS DARK"));

            void Dial(string n, float x, float y, System.Func<float> v, System.Func<string> hint, bool redLow, bool redHigh)
            {
                var s = new PixelScreen(40, 40); s.Clear(PixelScreen.Clear0); s.Disc(19.5f, 19.5f, 19.5f, new Color32(60, 60, 52, 255)); s.Disc(19.5f, 19.5f, 17.5f, Dark);
                for (int i = 0; i <= 10; i++) { float a = (225 - i * 27) * Mathf.Deg2Rad; bool red = redLow && i <= 2 || redHigh && i >= 8; s.Line(19.5f + Mathf.Cos(a) * 16, 19.5f - Mathf.Sin(a) * 16, 19.5f + Mathf.Cos(a) * 12.5f, 19.5f - Mathf.Sin(a) * 12.5f, red ? Bad : Ink); }
                s.TextC(20, 27, n, Ink); for (int i = 0; i < s.Buf.Length; i++) if (s.Buf[i].a == 0) s.Buf[i] = new Color32(48, 56, 51, 255); s.Apply(); Kit.Panel(n, cabin, s.Tex, D(x, y, .008f), dashRot, .132f, .132f, .42f);
                var nd = Kit.Go("needle", cabin, new MeshKit().Col(1.6f, .45f, .2f).Box(new Vector3(0, .02f, 0), new Vector3(.006f, .055f, .002f)).Build(), Kit.Mat("white", .7f), D(x, y, .016f), dashRot).transform; gauges.Add(new Gauge { Needle = nd, Value = v }); Add(D(x, y, 0), .06f, hint);
            }
            Dial("HULL", -.41f, .115f, () => G.S.Hull / 100, () => $"HULL INTEGRITY {G.S.Hull:0}%", true, false); Dial("O2", -.55f, .115f, () => G.S.O2 / 100, () => $"OXYGEN {G.S.O2:0}%", true, false);
            Dial("CO2", -.41f, -.03f, () => G.S.Co2 / 100, () => $"CO2 {G.S.Co2:0}%  (TURN THE SCRUBBER, LEFT)", false, true); Dial("BATT", -.55f, -.03f, () => G.S.Battery / 100, () => $"BATTERY {G.S.Battery:0}%  (CRANK, RIGHT)", true, false);
            Dial("NOISE", .41f, .115f, () => G.S.Noise, () => $"NOISE {G.S.Noise * 100:0}%  IT CAN HEAR THIS", false, true); Dial("WATER", .55f, .115f, () => G.S.Water / 100, () => $"BILGE WATER {G.S.Water:0}%", false, true);
            Dial("RPM", .41f, -.03f, () => G.S.Rpm / 1000, () => $"DRILL {G.S.Rpm:0} RPM  [Z] LESS  [X] MORE", false, false); Dial("HEAT", .55f, -.03f, () => G.S.DrillHeat, () => G.S.DrillJam > 0 ? "DRILL JAMMED" : $"DRILL HEAT {G.S.DrillHeat * 100:0}%", false, true);

            Switch("LAMP", -.36f, () => G.S.Lamp, () => G.S.Lamp ? "LAMP ON  [F]" : "LAMP OFF  [F]", () => G.Send(Cmd.ToggleLamp)); Switch("DRIVE", -.22f, () => G.S.Engine, () => G.S.Engine ? "DRIVE ON  [R] TO KILL" : "DRIVE OFF  [R]", () => G.Send(Cmd.ToggleEngine));
            Switch("PUMP", -.08f, () => G.S.Pump, () => G.S.Pump ? "BILGE PUMP ON (LOUD)  [B]" : "BILGE PUMP OFF  [B]", () => G.Send(Cmd.TogglePump)); Switch("DRILL", .08f, () => G.S.Drill, () => G.S.DrillJam > 0 ? $"JAMMED {G.S.DrillJam:0}s" : G.S.Drill ? "DRILL TURNING  [G]" : "CORE DRILL  [G]", () => G.Send(Cmd.ToggleDrill));
            Switch("ARM", .22f, () => false, () => "GRAB ARM  [E]", () => G.Send(Cmd.Grab)); Switch("CAMERA", .36f, () => G.S.FlashCd > 0, () => G.S.FlashCd > 0 ? $"CAPACITOR CHARGING {G.S.FlashCd:0.0}" : $"FLASH / CAMERA  [SPACE]  {G.S.Film} PLATES", () => G.Send(Cmd.Flash));
        }

        void Switch(string n, float x, System.Func<bool> on, System.Func<string> hint, System.Action act)
        {
            Kit.Label(n, cabin, D(x, -.212f, .006f), dashRot, .034f, Ink, Dark); var k = new MeshKit().Col(1.6f, 1.5f, 1.3f).Tube(Vector3.zero, new Vector3(0, 0, -.045f), .008f, .012f, 6); var p = Kit.Go("switch " + n, cabin, k.Build(), Kit.Mat("metal", .15f), D(x, -.165f, .004f), dashRot).transform; levers[n] = p; switchOn[n] = on; Add(D(x, -.175f, .01f), .055f, hint, act);
        }
        readonly Dictionary<string, System.Func<bool>> switchOn = new Dictionary<string, System.Func<bool>>();

        Material Lamp(Vector3 p, string n, Vector3 labelAt)
        {
            var m = Kit.Mat(Kit.Tex("white"), .1f); Kit.Go("lamp " + n, cabin, new MeshKit().Ball(Vector3.zero, Vector3.one * .014f, 7, 4).Build(), m, p); Kit.Label(n, cabin, labelAt, dashRot, .022f, Ink, Dark); return m;
        }

        void BuildSides()
        {
            // breakers, hard left
            var c = new Vector3(-.90f, -.02f, .20f); var rot = Quaternion.LookRotation(new Vector3(c.x, 0, c.z + .1f).normalized); Vector3 L(float x, float y, float z) => c + rot * new Vector3(x, y, z);
            var k = new MeshKit().At(c, rot.eulerAngles).Col(.8f, .85f, .8f); k.Box(new Vector3(0, 0, .03f), new Vector3(.36f, .30f, .05f)); Kit.Go("breaker box", cabin, k.Build(), Kit.Mat("panel")); Kit.Label("BREAKERS", cabin, L(0, .125f, 0), rot, .028f, Ink, Dark); string[] nm = { "LAMP", "DRIVE", "PUMP", "COMMS" };
            for (int i = 0; i < 4; i++)
            {
                int id = i; float x = -.12f + i * .08f; breakerLamps[i] = Kit.Mat(Kit.Tex("white"), .4f); Kit.Go("lamp", cabin, new MeshKit().Ball(Vector3.zero, Vector3.one * .011f, 6, 4).Build(), breakerLamps[i], L(x, .075f, 0)); levers["brk" + i] = Kit.Go("breaker", cabin, new MeshKit().Col(1.5f, 1.4f, 1.2f).Box(new Vector3(0, .02f, -.015f), new Vector3(.025f, .055f, .03f)).Build(), Kit.Mat("metal", .1f), L(x, -.01f, 0), rot).transform; Kit.Label(nm[i], cabin, L(x, -.085f, 0), rot, .02f, Ink, Dark);
                Add(L(x, 0, 0), .042f, () => nm[id] + (G.S.IsTripped((Breaker)id) ? " BREAKER TRIPPED - CLICK TO RESET" : " BREAKER OK"), () => G.Send(Cmd.ResetBreaker, id));
            }
            Transform Wheel(string n, Vector3 p, Vector3 face, Color col)
            {
                var r = Quaternion.LookRotation(-face); var w = new MeshKit().Col(col); for (int i = 0; i < 10; i++) { float a = i * .62832f, b = a + .62832f; w.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .13f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .13f, .014f, .014f, 5, false); }
                for (int i = 0; i < 3; i++) { float a = i * 2.0944f; w.Tube(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .13f, .01f, .01f, 4, false); } w.Tube(new Vector3(.13f, 0, 0), new Vector3(.13f, 0, -.07f), .014f, .014f, 5); Kit.Label(n, cabin, p + Vector3.up * .185f, r, .032f, Ink, Dark); return Kit.Go(n, cabin, w.Build(), Kit.Mat("metal", .08f), p, r).transform;
            }
            var sp = new Vector3(-.72f, -.42f, -.12f); scrubWheel = Wheel("CO2 SCRUBBER", sp, new Vector3(.8f, .45f, .1f).normalized, new Color(.5f, 1.3f, .8f)); Add(sp, .15f, () => $"CO2 SCRUBBER  {G.S.Co2:0}%  [HOLD]", null, true, 1);
            var cp = new Vector3(.72f, -.42f, -.12f); crankWheel = Wheel("DYNAMO", cp, new Vector3(-.8f, .45f, .1f).normalized, new Color(1.4f, 1.1f, .4f)); Add(cp, .15f, () => $"HAND DYNAMO  BATT {G.S.Battery:0}%  [HOLD]", null, true, 2);

            // relay keypad, hard right
            var kc = new Vector3(.90f, .0f, .20f); var kr = Quaternion.LookRotation(new Vector3(kc.x, 0, kc.z + .1f).normalized); Vector3 KL(float x, float y, float z) => kc + kr * new Vector3(x, y, z); var kb = new MeshKit().At(kc, kr.eulerAngles).Col(.8f, .85f, .8f); kb.Box(new Vector3(0, 0, .03f), new Vector3(.26f, .36f, .05f)); Kit.Go("keypad", cabin, kb.Build(), Kit.Mat("panel")); Kit.Label("RELAY CODE", cabin, KL(0, .155f, 0), kr, .026f, Ink, Dark);
            string keys = "123456789C0"; for (int i = 0; i < keys.Length; i++) { char ch = keys[i]; float x = -.07f + i % 3 * .07f, y = .09f - i / 3 * .07f; var s = new PixelScreen(11, 11); s.Clear(new Color32(150, 145, 120, 255)); s.Box(0, 0, 11, 11, new Color32(80, 78, 66, 255)); s.Text(3, 2, ch.ToString(), Dark); s.Apply(); Kit.Panel("key " + ch, cabin, s.Tex, KL(x, y, 0), kr, .055f, .055f, .1f); int dgt = ch == 'C' ? -1 : ch - '0'; Add(KL(x, y, 0), .032f, () => ch == 'C' ? "CLEAR" : "KEY " + ch, () => G.Send(Cmd.Key, dgt)); }

            // ballast release, overhead
            var bp = new Vector3(0, .80f, .28f); ballast = Kit.Go("ballast", cabin, new MeshKit().Col(2.2f, .3f, .2f).Tube(Vector3.zero, Vector3.down * .13f, .013f, .013f, 5).Tube(new Vector3(-.09f, -.13f, 0), new Vector3(.09f, -.13f, 0), .02f, .02f, 6).Build(), Kit.Mat("white", .12f), bp).transform; Kit.Label("BALLAST RELEASE", cabin, bp + new Vector3(0, .015f, -.02f), Quaternion.LookRotation(new Vector3(0, .55f, .8f)), .036f, new Color32(20, 16, 8, 255), new Color32(210, 160, 40, 255));
            Add(bp + Vector3.down * .1f, .12f, () => G.S.Phase != Phase.Dive ? "BALLAST RELEASE (LOCKED)" : G.S.BallastArmed ? "PULL AGAIN TO DROP THE WEIGHTS" : G.S.AllDone ? "BALLAST RELEASE - GO HOME" : $"ABORT DIVE? ONLY {G.S.DoneCount} OF 4 TASKS DONE", () => G.Send(Cmd.Ballast));
        }

        float Alt() => Mathf.Max(0, G.S.Pos.y - G.World.Height(G.S.Pos.x, G.S.Pos.z) - Sim.Radius);

        // ------------------------------------------------------------------ per frame

        public PilotInput Tick(float dt, Vector3 pos, float yaw, float pitch, float roll, bool active)
        {
            var s = G.S; Root.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, roll)); var input = PilotInput.Idle; if (!active) { DrawScreens(); return input; }
            Look(170); float zoom = Inp.Zoom ? 1 : 0; lean = Mathf.MoveTowards(lean, zoom, dt * 5); fov = Mathf.Lerp(66 - s.Co2 * .07f, 27, lean);
            // the hull really does come in on you
            float squeeze = 1 - .10f * (1 - s.Hull / 100f) - .025f * Mathf.Sin(Time.time * .35f) * (1 - s.Hull / 130f); cabin.localScale = Vector3.Lerp(cabin.localScale, new Vector3(squeeze, squeeze, 1), dt);
            var cam = G.Rig.Cam; cam.transform.SetPositionAndRotation(Root.TransformPoint(Eye + new Vector3(0, Mathf.Sin(Time.time * (1.4f + s.Co2 * .02f)) * .004f, lean * .05f)), Root.rotation * Quaternion.Euler(LookPitch, LookYaw, 0)); cam.transform.position += cam.transform.rotation * ShakeOffset(dt); cam.fieldOfView = fov; Pick();

            // controls
            input.Thrust = Inp.Axis(Key.S, Key.W); input.Turn = Inp.Axis(Key.A, Key.D); input.Lift = Inp.Axis(Key.LeftCtrl, Key.LeftShift) + Inp.Axis(Key.C, Key.Q); input.Lift = Mathf.Clamp(input.Lift, -1, 1); input.Rpm = Inp.Axis(Key.Z, Key.X);
            if (Holding != null) { if (Holding.Id == 1) input.Scrub = true; else if (Holding.Id == 2) input.Crank = true; else if (Holding.Id >= 100) input.Weld = (sbyte)(Holding.Id - 100); }
            if (Inp.Down(Key.F)) G.Send(Cmd.ToggleLamp); if (Inp.Down(Key.R)) G.Send(Cmd.ToggleEngine); if (Inp.Down(Key.B)) G.Send(Cmd.TogglePump); if (Inp.Down(Key.G)) G.Send(Cmd.ToggleDrill); if (Inp.Down(Key.E)) G.Send(Cmd.Grab); if (Inp.Down(Key.Space)) G.Send(Cmd.Flash);
            int dg = Inp.Digit(); if (dg >= 0) G.Send(Cmd.Key, dg); if (Inp.Down(Key.Backspace)) G.Send(Cmd.Key, -1);
            if (G.Bot) input = PilotInput.Idle;

            // moving parts
            foreach (var g in gauges) { float v = Mathf.Clamp01(g.Value()); g.Shown = Mathf.Lerp(g.Shown, v + (Random.value - .5f) * .012f, dt * 6); g.Needle.localRotation = dashRot * Quaternion.Euler(0, 0, 135 - g.Shown * 270); }
            foreach (var kv in switchOn) levers[kv.Key].localRotation = dashRot * Quaternion.Euler(kv.Value() ? 32 : -32, 0, 0); for (int i = 0; i < 4; i++) { bool tr = s.IsTripped((Breaker)i); breakerLamps[i].SetColor("_Color", tr ? new Color(1, .08f, .03f) * (Mathf.Repeat(Time.time * 2, 1) < .5f ? 1 : .2f) : new Color(.1f, .9f, .25f)); breakerLamps[i].SetFloat("_Emission", tr ? 1.4f : .5f); levers["brk" + i].localPosition = Vector3.Lerp(levers["brk" + i].localPosition, breakerHome(i) + (tr ? Vector3.down * .035f : Vector3.zero), dt * 14); }
            var ps = G.LastPilotInput; if (ps.Scrub) scrubWheel.Rotate(0, 0, -260 * dt, Space.Self); if (ps.Crank) crankWheel.Rotate(0, 0, -420 * dt, Space.Self); ballast.localPosition = Vector3.Lerp(ballast.localPosition, new Vector3(0, s.BallastArmed || s.Phase == Phase.Ascent ? .74f : .80f, .28f), dt * 10);
            bool alarm = s.Hull < 35 || s.O2 < 15 || s.Co2 > 65 || s.Water > 45 || s.Battery < 8; bool blink = Mathf.Repeat(Time.time * 1.6f, 1) < .5f; lineLamp.SetColor("_Color", G.LineLit ? new Color(.2f, 1, .3f) : new Color(.03f, .08f, .04f)); lineLamp.SetFloat("_Emission", G.LineLit ? 2 : .1f); alertLamp.SetColor("_Color", alarm && blink ? new Color(1, .1f, .05f) : new Color(.1f, .02f, .02f)); alertLamp.SetFloat("_Emission", alarm && blink ? 2 : .1f);

            for (int i = 0; i < jets.Length; i++) { bool on = s.Leaks[i] > 0; if (jets[i].gameObject.activeSelf != on) jets[i].gameObject.SetActive(on); if (on) { float j = .5f + s.Leaks[i] * .5f; jets[i].localScale = new Vector3(j * Random.Range(.75f, 1.25f), j * Random.Range(.9f, 1.1f), j * Random.Range(.75f, 1.25f)); } }
            float level = Mathf.Lerp(-1.02f, .62f, s.Water / 100f), wr = Mathf.Sqrt(Mathf.Max(.02f, R * R - level * level)) * .74f; water.localPosition = new Vector3(0, level + Mathf.Sin(Time.time * 1.7f) * .008f, 0); water.localScale = new Vector3(wr, 1, wr); water.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch * -.3f, 0, roll * -.3f); water.gameObject.SetActive(s.Water > 1);

            Lighting(s, dt, pos, yaw, pitch, alarm && blink); DrawScreens();
            float under = s.Water > 0 && Eye.y < level ? 1 : 0; G.Rig.Under = Mathf.Lerp(G.Rig.Under, under, dt * 8); G.Rig.Wobble = Mathf.Clamp01((s.Co2 - 38) / 55f); G.Rig.Red = Mathf.Lerp(G.Rig.Red, s.O2 < 8 || s.Co2 > 92 ? .55f : 0, dt); G.Rig.Vignette = 1.35f + s.Co2 * .016f + (1 - s.Hull / 100) * .5f; Breath = Mathf.Clamp01(.25f + s.Co2 / 90f + (s.Listener == ListenerMode.Stalk || s.Listener == ListenerMode.Charge ? .35f : 0) + (100 - s.O2) * .003f);
            return input;
        }
        Vector3 breakerHome(int i) { var c = new Vector3(-.90f, -.02f, .20f); return c + Quaternion.LookRotation(new Vector3(c.x, 0, c.z + .1f).normalized) * new Vector3(-.12f + i * .08f, -.01f, 0); }

        public void OnFlash() { flash = 1; }

        void Lighting(SimState s, float dt, Vector3 pos, float yaw, float pitch, bool red)
        {
            var rig = G.Rig; rig.Lights.Clear(); flash = Mathf.MoveTowards(flash, 0, dt * 2.2f); var water = WorldView.Water(s.Depth); rig.Fog = water; rig.FogDensity = Mathf.Lerp(.05f, .026f, Mathf.Clamp01(s.Depth / 1500)); rig.Ambient = water * .8f + new Color(.004f, .005f, .006f);
            bool sick = s.Battery < 15 || s.Listener == ListenerMode.Charge || (s.ListenerPos - pos).magnitude < 22; if (Random.value < dt * (sick ? 9 : .25f)) flicker = Random.Range(.05f, .6f); flicker = Mathf.MoveTowards(flicker, 1, dt * 3.5f); float cab = s.Battery > 0 ? flicker : 0;
            var fw = Quaternion.Euler(pitch + 6, yaw, 0) * Vector3.forward; if (s.LampLit) rig.Lights.Add(HLight.Spot(pos + fw * 1.75f + Vector3.up * .5f, fw, 46, 32, new Color(2.3f, 2.25f, 1.85f) * Mathf.Lerp(.35f, 1, flicker)));
            if (flash > 0) rig.Lights.Add(HLight.Point(pos + fw * 2.4f + Vector3.up, 55, new Color(3, 3.1f, 3.2f) * flash));
            rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(0, .82f, -.15f)), 2.3f, new Color(.95f, .62f, .30f) * (.95f * cab))); rig.Lights.Add(HLight.Point(Root.TransformPoint(D(-.1f, .1f, .28f)), 1.0f, new Color(.16f, .55f, .28f) * (.8f * cab))); if (red) rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(0, .5f, .5f)), 2.4f, new Color(1.5f, .06f, .03f)));
            if (s.AttachedCount > 0) rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(.05f, -.12f, 1.12f)), 1.25f, new Color(.55f, .75f, .62f) * (.7f + .3f * flicker))); // cabin glow on whatever is pressed against the glass
            if (s.Phase != Phase.Dive && s.Depth < 700) rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(0, 0, 1.3f)), 1.9f, water * 7)); // daylight through the glass
        }

        void DrawScreens()
        {
            if (Time.time < nextDraw) return; nextDraw = Time.time + .1f; var s = G.S; nav.Clear(new Color32(4, 14, 9, 255));
            if (s.Battery <= 0) { nav.Clear(new Color32(2, 3, 2, 255)); telex.Clear(new Color32(2, 3, 2, 255)); nav.Apply(); telex.Apply(); return; }
            var w = G.World; bool relay = s.Docked >= 0 && w.Sites[s.Docked].Kind == SiteKind.Relay && !s.IsDone(s.Docked), core = s.Docked >= 0 && w.Sites[s.Docked].Kind == SiteKind.Core && !s.IsDone(s.Docked);
            nav.Text(2, 2, "HDG", Dim); nav.Text(24, 2, s.Heading.ToString("000"), Crt, 2); nav.Text(64, 2, "SPD", Dim); nav.Text(64, 11, s.Speed.ToString("0.0"), Crt);
            if (relay)
            {
                nav.Text(2, 21, "RELAY LINKED", Amber); nav.Text(2, 31, "KEY " + new string('I', w.CodeVariant + 1), Crt); for (int i = 0; i < WorldGen.CodeLength; i++) nav.Glyph(4 + i * 23, 41, w.Glyphs[i], Amber, 2);
                string e = s.CodeLen > 0 ? s.CodeEntered.ToString(new string('0', s.CodeLen)) : ""; nav.Text(2, 62, "CODE:" + e.PadRight(4, '_'), Crt);
            }
            else if (core)
            {
                nav.Text(2, 21, s.DrillJam > 0 ? "JAMMED" : s.Drill ? "DRILLING" : "VENT IN REACH", Amber); nav.Text(2, 32, s.Rpm.ToString("0"), Crt, 2); nav.Text(54, 38, "RPM", Dim); nav.Text(2, 50, "CORE", Dim); nav.Box(28, 50, 64, 7, Dim); nav.Fill(29, 51, (int)(62 * s.DrillProgress), 5, Crt); nav.Text(2, 61, "HEAT", Dim); nav.Box(28, 61, 64, 7, Dim); nav.Fill(29, 62, (int)(62 * s.DrillHeat), 5, Bad);
            }
            else
            {
                nav.Text(2, 22, "DEPTH", Dim); nav.Text(38, 20, s.Depth.ToString("0"), s.Depth > 3830 ? Bad : Crt, 2); float alt = Alt(); nav.Text(2, 40, "ALT", Dim); nav.Text(38, 38, s.Phase == Phase.Dive ? alt.ToString("0") : "---", alt < 3 && s.Phase == Phase.Dive ? Bad : Crt, 2);
                for (int i = -4; i <= 4; i++) { int hd = Mathf.RoundToInt(s.Yaw / 10) * 10 + i * 10; float x = 48 + (hd - s.Yaw) * 1.1f; nav.Fill((int)x, 60, 1, hd % 30 == 0 ? 6 : 3, Dim); int hh = (hd % 360 + 360) % 360; if (hh % 90 == 0) nav.TextC((int)x + 1, 64, "NESW"[hh / 90].ToString(), Crt); } nav.Fill(48, 56, 1, 4, Amber);
            }
            nav.Apply();
            telex.Clear(new Color32(10, 9, 5, 255)); telex.Text(2, 1, "TELEX", new Color32(120, 82, 30, 255)); telex.TextR(124, 1, G.LineLit ? "LINE" : s.Quality < .3f ? "NO LINE" : "IDLE", G.LineLit ? Crt : new Color32(120, 82, 30, 255)); telex.Fill(0, 9, 126, 1, new Color32(120, 82, 30, 255)); int y = 88;
            for (int i = G.Telex.Count - 1; i >= 0 && y > 12; i--) { var ln = Split(G.Telex[i].Show, 20); for (int j = ln.Count - 1; j >= 0 && y > 12; j--) { y -= 9; telex.Text(3, y, ln[j], G.Telex[i].Mine ? new Color32(140, 100, 45, 255) : Amber); } y -= 2; }
            telex.Apply();
        }
        public static List<string> Split(string s, int n) { var l = new List<string>(); string c = ""; foreach (var w in s.Split(' ')) { if (c.Length + w.Length + 1 > n && c.Length > 0) { l.Add(c); c = w; } else c = c.Length == 0 ? w : c + " " + w; } l.Add(c); return l; }

        public override void DrawHud(PixelScreen h)
        {
            int cx = h.W / 2, cy = h.H / 2; var col = Hover != null ? new Color32(255, 230, 170, 255) : new Color32(150, 150, 140, 255); h.Px(cx, cy, col); if (Hover != null) { h.Px(cx - 2, cy, col); h.Px(cx + 2, cy, col); h.Px(cx, cy - 2, col); h.Px(cx, cy + 2, col); string t = Hover.Hint(); int w = PixelScreen.Width(t) + 6; h.Shade(cx - w / 2, cy + 12, w, 11, new Color32(0, 0, 0, 255), .7f); h.TextC(cx, cy + 14, t, col); }
        }
    }
}
