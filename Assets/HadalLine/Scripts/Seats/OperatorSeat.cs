using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>The control room topside. Every map, every manual, and nobody to tell you what the capsule can see.</summary>
    public sealed class OperatorSeat : Seat
    {
        public static readonly Vector3 Where = new Vector3(0, 4000, 0); public const int CW = 320, CH = 240, Map = 224;
        static readonly Color32 G1 = new Color32(110, 255, 150, 255), G2 = new Color32(48, 140, 80, 255), G3 = new Color32(18, 54, 32, 255), Bg = new Color32(3, 12, 8, 255), Amber = new Color32(255, 180, 60, 255), Red = new Color32(255, 70, 50, 255), Paper = new Color32(196, 186, 150, 255), Ink = new Color32(38, 32, 26, 255), InkRed = new Color32(150, 30, 20, 255);
        public static readonly string[] Names = { "CHART", "HYDROPHONE", "TETHER", "MISSION", "CODEX" };

        readonly PixelScreen[] scr = new PixelScreen[5]; readonly PixelScreen mapBg = new PixelScreen(Map, Map); public readonly PixelScreen Photo = new PixelScreen(200, 150); int photoShown; readonly Transform[] pos = new Transform[5]; readonly Transform lampT, visitor, doorVisitor; readonly Material rain, breakerMat;
        public int Focus = -1; float focusT, nextDraw, flicker = 1, lightning, nextBolt = 6; Vector2 cur = new Vector2(112, 112); Vector2? mark; public float Dial = 0; int page; readonly float[,] fall = new float[150, 160]; int fallHead; float nextFall, pingAge = 99; readonly float[] tens = new float[180]; int tensHead; public float WinchAxis { get; private set; }

        public OperatorSeat(Game g) : base(g, "Control room")
        {
            Root.position = Where; Eye = new Vector3(0, 1.28f, -.05f); LookPitch = 10; for (int i = 0; i < 5; i++) scr[i] = new PixelScreen(CW, CH);
            var k = new MeshKit(); Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward; k.Wall(new Vector3(-2, 0, -2.3f), X * 4, Y * 2.5f, Z, 8, 6, 1); k.Wall(new Vector3(-2, 0, -2.3f), Z * 4.3f, Y * 2.5f, X, 9, 6, 1); k.Wall(new Vector3(2, 0, -2.3f), Z * 4.3f, Y * 2.5f, -X, 9, 6, 1);
            k.Wall(new Vector3(-2, 0, 2), X * 4, Y * 1.55f, -Z, 8, 4, 1); k.Wall(new Vector3(-2, 2.15f, 2), X * 4, Y * .35f, -Z, 8, 1, 1); k.Wall(new Vector3(-2, 1.55f, 2), X * .7f, Y * .6f, -Z, 2, 2, 1); k.Wall(new Vector3(1.3f, 1.55f, 2), X * .7f, Y * .6f, -Z, 2, 2, 1); Kit.Go("walls", Root, k.Build(), Kit.Mat("wall"));
            k = new MeshKit(); k.Wall(new Vector3(-2, 0, -2.3f), X * 4, Z * 4.3f, Y, 8, 8, 1); k.Col(.5f, .5f, .5f).Wall(new Vector3(-2, 2.5f, -2.3f), X * 4, Z * 4.3f, -Y, 8, 8, 1); Kit.Go("floor", Root, k.Build(), Kit.Mat("floor"));
            // desk
            k = new MeshKit(); k.Wall(new Vector3(-1.75f, .80f, .42f), X * 3.5f, Z * 1.2f, Y, 12, 5, 1); k.Wall(new Vector3(-1.75f, .70f, .42f), X * 3.5f, Y * .1f, -Z, 12, 1, 1); foreach (float x in new[] { -1.6f, 1.6f }) k.Box(new Vector3(x, .36f, 1), new Vector3(.3f, .72f, 1)); Kit.Go("desk", Root, k.Build(), Kit.Mat("wood"));
            // four monitors in an arc
            var kit = new MeshKit(); float[] ang = { -57, -19.5f, 19.5f, 57 };
            for (int i = 0; i < 4; i++)
            {
                var r = Quaternion.Euler(0, ang[i], 0); var c = new Vector3(0, 1.10f, 0) + r * new Vector3(0, 0, 1.12f); kit.At(c, r.eulerAngles).Col(.95f, 1, .92f); kit.Box(new Vector3(0, 0, .24f), new Vector3(.62f, .50f, .40f)); kit.Col(.55f, .58f, .54f); kit.Box(new Vector3(0, .225f, .025f), new Vector3(.62f, .05f, .05f)); kit.Box(new Vector3(0, -.225f, .025f), new Vector3(.62f, .05f, .05f)); kit.Box(new Vector3(-.29f, 0, .025f), new Vector3(.045f, .5f, .05f)); kit.Box(new Vector3(.29f, 0, .025f), new Vector3(.045f, .5f, .05f)); kit.Box(new Vector3(0, -.28f, .2f), new Vector3(.3f, .08f, .25f));
                pos[i] = Kit.Panel(Names[i], Root, scr[i].Tex, c + r * new Vector3(0, 0, .035f), r, .54f, .405f, 1).transform; Kit.Label(Names[i], Root, c + r * new Vector3(0, .225f, -.002f), r, .03f, new Color32(220, 210, 170, 255), new Color32(30, 34, 30, 255)); int id = i; Add(c, .27f, () => Names[id] + (G.S.ShipPower ? "" : " (NO POWER)"), () => SetFocus(id));
            }
            Kit.Go("monitors", Root, kit.Build(), Kit.Mat("panel")); var br = Quaternion.Euler(58, 0, 0); pos[4] = Kit.Panel("CODEX", Root, scr[4].Tex, new Vector3(0, .845f, .60f), br, .34f, .255f, .02f).transform; Kit.Go("binder", Root, new MeshKit().At(new Vector3(0, .832f, .612f), br.eulerAngles).Col(.8f, .25f, .2f).Box(Vector3.zero, new Vector3(.38f, .29f, .02f)).Build(), Kit.Mat("suit", .1f)); Add(new Vector3(0, .845f, .6f), .15f, () => "CODEX", () => SetFocus(4));
            // window on the storm, and what is on the other side of it
            var sea = Kit.Mat("sea", .8f); sea.SetVector("_Scroll", new Vector4(.02f, .03f)); Kit.Go("sea", Root, new MeshKit().Wall(new Vector3(-6, -1, 6), X * 12, Y * 3.1f, -Z, 8, 4, .3f).Build(), sea); rain = Kit.Blend(Kit.Tex("rain"), new Color(.35f, .45f, .5f, 1), .5f, true); rain.SetVector("_Scroll", new Vector4(.04f, 1.6f)); Kit.Go("rain", Root, new MeshKit().Wall(new Vector3(-1.3f, 1.55f, 2.02f), X * 2.6f, Y * .6f, -Z, 8, 3, 1.4f).Build(), rain);
            k = new MeshKit().Col(.8f, .8f, .8f); foreach (float x in new[] { -1.3f, -.43f, .43f, 1.3f }) k.Box(new Vector3(x, 1.85f, 1.98f), new Vector3(.06f, .62f, .07f)); k.Box(new Vector3(0, 1.55f, 1.98f), new Vector3(2.7f, .05f, .1f)); k.Box(new Vector3(0, 2.15f, 1.98f), new Vector3(2.7f, .05f, .1f));
            // door behind you, with a porthole in it
            k.Col(.95f, .9f, .85f).Box(new Vector3(.35f, .98f, -2.27f), new Vector3(.9f, 1.95f, .06f)); k.Col(1.3f, 1.2f, 1).Tube(new Vector3(.35f, 1.55f, -2.25f), new Vector3(.35f, 1.55f, -2.2f), .2f, .2f, 12, false, true); k.Tube(new Vector3(.02f, 1, -2.2f), new Vector3(.02f, 1.18f, -2.2f), .02f, .02f, 5); foreach (float x in new[] { -1.9f, 1.9f }) k.Tube(new Vector3(x, 2.3f, -2.2f), new Vector3(x, 2.3f, 1.9f), .05f, .05f, 6, false, false, 5); Kit.Go("trim", Root, k.Build(), Kit.Mat("metal"));
            Kit.Go("door glass", Root, new MeshKit().Col(.02f, .03f, .035f).Tube(new Vector3(.35f, 1.55f, -2.236f), new Vector3(.35f, 1.55f, -2.232f), .17f, .17f, 12).Build(), Kit.Mat("white", .2f)); visitor = WorldView.MakeFigure(Root).transform; visitor.localPosition = new Vector3(.75f, .32f, 2.75f); visitor.localRotation = Quaternion.Euler(6, 188, 4); doorVisitor = WorldView.MakeFigure(Root).transform; doorVisitor.localPosition = new Vector3(.35f, -.02f, -1.75f); doorVisitor.localRotation = Quaternion.Euler(8, 0, 5);
            // breaker on the left wall behind your shoulder: you have to turn your back on the door or the window
            var bp = new Vector3(-1.93f, 1.35f, -.75f); Kit.Go("ship breaker", Root, new MeshKit().Col(1.1f, 1.1f, 1).Box(bp, new Vector3(.12f, .55f, .42f)).Build(), Kit.Mat("panel")); breakerMat = Kit.Mat(Kit.Tex("white"), .5f); Kit.Go("breaker lamp", Root, new MeshKit().Ball(bp + new Vector3(.07f, .18f, 0), Vector3.one * .03f, 7, 5).Build(), breakerMat); Kit.Go("breaker handle", Root, new MeshKit().Col(2, .4f, .3f).Box(bp + new Vector3(.09f, -.04f, 0), new Vector3(.06f, .2f, .05f)).Build(), Kit.Mat("white", .1f)); Kit.Label("SHIP POWER", Root, bp + new Vector3(.065f, .24f, 0), Quaternion.Euler(0, -90, 0), .05f, new Color32(20, 16, 8, 255), new Color32(210, 160, 40, 255)); Add(bp, .28f, () => G.S.ShipPower ? "SHIP POWER" : "RESET SHIP POWER", () => G.Send(Cmd.ShipBreaker));
            lampT = Kit.Go("lamp", Root, new MeshKit().Col(1.2f, 1, .7f).Tube(Vector3.zero, Vector3.down * .4f, .008f, .008f, 4).Tube(Vector3.down * .4f, Vector3.down * .52f, .05f, .15f, 8, false).Build(), Kit.Mat("metal", .2f, false, true), new Vector3(0, 2.5f, .1f)).transform; BuildMap();
        }

        void SetFocus(int i) { Focus = i; }
        public void OnPing() => pingAge = 0;
        public void OnPhoto() { photoShown = -1; }

        void BuildMap()
        {
            var w = G.World; float C(int x, int y) { var p = ToWorld(new Vector2(x, y)); return w.Height(p.x, p.y); }
            for (int y = 0; y < Map; y++) for (int x = 0; x < Map; x++) { float h = C(x, y); Color32 c = h > 20 ? new Color32(5, 20, 12, 255) : h > -2 ? new Color32(10, 40, 24, 255) : h > -45 ? new Color32(20, 74, 44, 255) : new Color32(1, 4, 6, 255); if (h > 20 && ((x + y) & 3) == 0) c = new Color32(9, 30, 18, 255); if (Mathf.Floor(h / 14) != Mathf.Floor(C(x + 1, y) / 14) || Mathf.Floor(h / 14) != Mathf.Floor(C(x, y + 1) / 14)) c = h > 12 ? new Color32(16, 52, 32, 255) : new Color32(40, 120, 70, 255); mapBg.Px(x, y, c); }
        }
        static Vector2 ToMap(Vector3 p) => new Vector2((p.x + WorldGen.Half) / (2 * WorldGen.Half) * Map, (WorldGen.Half - p.z) / (2 * WorldGen.Half) * Map);
        static Vector2 ToWorld(Vector2 m) => new Vector2(m.x / Map * 2 * WorldGen.Half - WorldGen.Half, WorldGen.Half - m.y / Map * 2 * WorldGen.Half);

        // ------------------------------------------------------------------ per frame

        public OperatorInput Tick(float dt, bool active)
        {
            var s = G.S; pingAge += dt; Record(s, dt); var o = new OperatorInput(); if (photoShown != s.PhotoId && s.PhotoId > 0) { photoShown = s.PhotoId; G.TakePhotograph(Photo); }
            if (!active) return o;
            if (Focus < 0) Look(178); else if (Inp.ZoomDown) Focus = -1;
            if (Focus >= 0) { if (Inp.Down(Key.Q)) Focus = (Focus + 4) % 5; if (Inp.Down(Key.E)) Focus = (Focus + 1) % 5; }
            focusT = Mathf.MoveTowards(focusT, Focus >= 0 ? 1 : 0, dt * 4.5f); float e = focusT * focusT * (3 - 2 * focusT); var cam = G.Rig.Cam; float sway = Mathf.Sin(Time.time * .5f) * 1.3f; var baseP = Root.TransformPoint(Eye); var baseR = Quaternion.Euler(LookPitch, LookYaw, sway);
            if (Focus >= 0) { var t = pos[Focus]; last = Focus; }
            { var t = pos[last]; var fp = t.position - t.forward * (last == 4 ? .36f : .52f); cam.transform.SetPositionAndRotation(Vector3.Lerp(baseP, fp, e), Quaternion.Slerp(baseR, t.rotation * Quaternion.Euler(0, 0, sway * .3f), e)); if (Focus >= 0) { LookYaw = Mathf.MoveTowardsAngle(LookYaw, t.eulerAngles.y > 180 ? t.eulerAngles.y - 360 : t.eulerAngles.y, dt * 200); LookPitch = Mathf.MoveTowards(LookPitch, last == 4 ? 45 : 10, dt * 100); } }
            cam.transform.position += cam.transform.rotation * ShakeOffset(dt); fov = 62; cam.fieldOfView = fov; if (Focus < 0 && focusT < .3f) Pick(); else { Hover = null; Holding = null; }

            WinchAxis = o.Winch = Inp.Axis(Key.S, Key.W); if (Focus >= 0) FocusInput(s, dt); if (G.Bot) o.Winch = 0;
            if (Time.time > nextDraw) { nextDraw = Time.time + .07f; for (int i = 0; i < 5; i++) { if (i < 4 && !s.ShipPower) scr[i].Clear(new Color32(2, 3, 2, 255)); else Draw(i, s); scr[i].Apply(); } }
            Lighting(s, dt); return o;
        }
        int last;

        void FocusInput(SimState s, float dt)
        {
            if (Focus == 0)
            {
                var d = Inp.Look * (.22f * G.Sensitivity); cur = new Vector2(Mathf.Clamp(cur.x + d.x, 0, Map - 1), Mathf.Clamp(cur.y - d.y, 0, Map - 1)); if (Inp.Click) mark = cur; if (Inp.Down(Key.Space)) G.Send(Cmd.Ping); if (Inp.Down(Key.G)) { var w = ToWorld(cur); G.Send(Cmd.Decoy, 0, w.x, w.y); }
            }
            else if (Focus == 1) Dial = Mathf.Repeat(Dial + Inp.Look.x * .18f * G.Sensitivity + Inp.Axis(Key.A, Key.D) * 60 * dt, 360);
            else if (Focus == 2) { if (Inp.Down(Key.Space)) G.Send(Cmd.Pulse); }
            else if (Focus == 3) { int n = Inp.Digit(); if (n >= 1 && n <= 8) G.Send(Cmd.Classify, n - 1); }
            else if (Focus == 4) { if (Inp.Down(Key.A) || Inp.Down(Key.LeftArrow)) page = (page + Pages - 1) % Pages; if (Inp.Down(Key.D) || Inp.Down(Key.RightArrow) || Inp.Click) page = (page + 1) % Pages; }
        }
        public void ShowPage(int p) => page = p;

        void Lighting(SimState s, float dt)
        {
            var rig = G.Rig; rig.Lights.Clear(); rig.Fog = new Color(.002f, .003f, .004f); rig.FogDensity = .05f; rig.Ambient = new Color(.010f, .013f, .016f); rig.Under = rig.Wobble = rig.Red = 0; rig.Vignette = 1.5f; float dread = Mathf.Max(0, s.Climber);
            if (Random.value < dt * (.3f + dread * 5)) flicker = Random.Range(.1f, .7f); flicker = Mathf.MoveTowards(flicker, 1, dt * 3); float a = Mathf.Sin(Time.time * .8f) * 7; lampT.localRotation = Quaternion.Euler(a * .4f, 0, a); var lp = lampT.TransformPoint(Vector3.down * .55f);
            if (s.ShipPower) { rig.Lights.Add(HLight.Point(lp, 4.2f, new Color(1.15f, .78f, .40f) * (.95f * flicker))); rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(0, 1.15f, .65f)), 1.9f, new Color(.12f, .5f, .27f))); }
            else rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(-1.75f, 1.6f, -.75f)), 2.6f, new Color(1.1f, .05f, .02f) * (Mathf.Repeat(Time.time, 1.1f) < .6f ? 1 : .15f)));
            if ((nextBolt -= dt) < 0) { nextBolt = Random.Range(7f, 22f); lightning = 1; G.Audio.Thunder(); } lightning = Mathf.MoveTowards(lightning, 0, dt * 1.7f); float bolt = lightning > .75f || lightning < .55f && lightning > .3f ? lightning : 0; if (bolt > 0) { rig.Lights.Add(HLight.Point(Root.TransformPoint(new Vector3(0, 2.3f, 3.2f)), 7, new Color(1.3f, 1.6f, 2) * bolt)); }
            breakerMat.SetColor("_Color", s.ShipPower ? new Color(.1f, .8f, .2f) : new Color(1, .1f, .05f)); breakerMat.SetFloat("_Emission", s.ShipPower ? .6f : 1.6f); // something has come all the way up the cable
            visitor.gameObject.SetActive(dread > .55f && dread < .86f || G.OperatorDead); doorVisitor.gameObject.SetActive(dread > .86f && !G.OperatorDead || G.OperatorDead); if (G.OperatorDead) { doorVisitor.position = G.Rig.Cam.transform.position + G.Rig.Cam.transform.forward * .42f + Vector3.down * 1.66f; doorVisitor.rotation = Quaternion.LookRotation(-Vector3.ProjectOnPlane(G.Rig.Cam.transform.forward, Vector3.up)); rig.Lights.Add(HLight.Point(G.Rig.Cam.transform.position, 1.6f, new Color(.9f, 1, 1))); }
        }

        // ------------------------------------------------------------------ hydrophone recording

        float Bump(float brg, float at, float width) { float d = Mathf.DeltaAngle(brg, at) / width; return Mathf.Exp(-d * d); }
        void Record(SimState s, float dt)
        {
            if (s.Phase == Phase.Dive || s.Phase == Phase.Ascent) if (Time.time > nextFall)
            {
                nextFall = Time.time + .16f; fallHead = (fallHead + 1) % 150; float ld = (s.ListenerPos - s.Pos).magnitude, lb = Sim.Bearing(s.Pos, s.ListenerPos), t = Time.time; var core = G.World.SiteOf(SiteKind.Core).Pos; var bb = G.World.SiteOf(SiteKind.BlackBox).Pos; bool boxOn = !s.IsDone(G.World.IndexOf(SiteKind.BlackBox)); float bd = (bb - s.Pos).magnitude; float floor = .05f + s.Noise * .62f; // your own racket drowns out everything else
                float la = Mathf.Clamp01(1.25f - ld / 260f) * (.45f + .55f * Mathf.Max(0, Mathf.Sin(t * 1.9f))), lw = Mathf.Lerp(20, 8, Mathf.Clamp01(ld / 160f)), vd = (core - s.Pos).magnitude;
                for (int i = 0; i < 160; i++) { float b = i * 2.25f, v = floor * Random.Range(.3f, 1f); if (s.ShipPower && s.Phase != Phase.Descent) { v = Mathf.Max(v, la * Bump(b, lb, lw)); v = Mathf.Max(v, Mathf.Clamp01(1 - vd / 330f) * .4f * Bump(b, Sim.Bearing(s.Pos, core), 6)); if (boxOn && Mathf.Repeat(t, 1.6f) < .3f) v = Mathf.Max(v, Mathf.Clamp01(1.15f - bd / 420f) * .95f * Bump(b, Sim.Bearing(s.Pos, bb), 3.2f)); if (s.DecoyTime > 0) v = Mathf.Max(v, .8f * Bump(b, Sim.Bearing(s.Pos, s.DecoyPos), 4)); } fall[fallHead, i] = Mathf.Clamp01(v); }
                tensHead = (tensHead + 1) % tens.Length; tens[tensHead] = s.Tension + (s.Climber >= 0 ? Mathf.Abs(Mathf.Sin(t * 5)) * .12f * (.4f + s.Climber) : 0);
            }
        }

        // ------------------------------------------------------------------ screens

        void Draw(int i, SimState s) { var p = scr[i]; switch (i) { case 0: Chart(p, s); break; case 1: Hydro(p, s); break; case 2: Tether(p, s); break; case 3: Mission(p, s); break; default: Codex(p, s); break; } }

        void Chart(PixelScreen p, SimState s)
        {
            p.Clear(Bg); p.Blit(mapBg, 4, 8); const int ox = 4, oy = 8; p.Box(ox - 1, oy - 1, Map + 2, Map + 2, G2); var w = G.World;
            for (int i = 0; i < 4; i++) { var site = w.Sites[i]; bool done = s.IsDone(i); var c = done ? G2 : Amber; if (site.Kind == SiteKind.BlackBox) { var m = ToMap(new Vector3(site.SearchCenter.x, 0, site.SearchCenter.y)); p.Circle(ox + m.x, oy + m.y, WorldGen.SearchRadius / (2 * WorldGen.Half) * Map, c, 3); p.TextC((int)(ox + m.x), (int)(oy + m.y) - 3, site.Letter.ToString(), c); } else { var m = ToMap(site.Pos); p.Box((int)(ox + m.x) - 5, (int)(oy + m.y) - 5, 11, 11, c); p.TextC((int)(ox + m.x) + 1, (int)(oy + m.y) - 3, site.Letter.ToString(), c); } }
            var cl = ToMap(w.Clump); p.Circle(ox + cl.x, oy + cl.y, 2.5f, G1); if (s.Phase != Phase.Dive) { p.TextC(ox + Map / 2, 110, s.Phase == Phase.Descent ? "CAPSULE DESCENDING" : "CAPSULE ASCENDING", Amber); }
            else
            {
                var f = ToMap(s.FixPos); float age = s.FixAge; bool on = Mathf.Repeat(Time.time, .8f) < .55f || age < 4; if (on) { p.Line(ox + f.x - 6, oy + f.y, ox + f.x + 6, oy + f.y, G1); p.Line(ox + f.x, oy + f.y - 6, ox + f.x, oy + f.y + 6, G1); }
                float unc = Mathf.Min(70, 3 + age * 1.6f) / (2 * WorldGen.Half) * Map; p.Circle(ox + f.x, oy + f.y, unc, G2, 2); if (pingAge < 2.2f) p.Circle(ox + f.x, oy + f.y, pingAge * 40, G1); if (s.Echo && age < 7) { var ec = ToMap(s.EchoPos); if (Mathf.Repeat(Time.time, .3f) < .2f) { p.Disc(ox + ec.x, oy + ec.y, 4, Red); p.Circle(ox + ec.x, oy + ec.y, 7, Red); } }
                if (s.DecoyTime > 0) { var d = ToMap(s.DecoyPos); p.Circle(ox + d.x, oy + d.y, 2 + Mathf.Repeat(Time.time * 12, 9), Amber); }
                if (mark.HasValue) { p.Line(ox + f.x, oy + f.y, ox + mark.Value.x, oy + mark.Value.y, Amber, 3); p.Box((int)(ox + mark.Value.x) - 1, (int)(oy + mark.Value.y) - 1, 3, 3, Amber); }
            }
            if (Focus == 0) { p.Line(ox + cur.x - 4, oy + cur.y, ox + cur.x + 4, oy + cur.y, Paper); p.Line(ox + cur.x, oy + cur.y - 4, ox + cur.x, oy + cur.y + 4, Paper); }
            int x = 234; p.Text(x, 8, "CHART", G1); p.Text(x, 17, "NORTH IS UP", G2); p.Text(x, 34, "LAST FIX", G2); p.Text(x, 43, s.Phase == Phase.Dive ? (int)s.FixAge + "S AGO" : "--", s.FixAge > 45 ? Red : G1, 1); var from = s.FixPos; var tgt = ToWorld(Focus == 0 ? cur : mark ?? cur); var tw = new Vector3(tgt.x, 0, tgt.y); var fl = new Vector3(from.x, 0, from.z); p.Text(x, 60, "FIX>CURSOR", G2); p.Text(x, 70, Sim.Bearing(fl, tw).ToString("000"), G1, 2); p.Text(x + 40, 77, "BRG", G2); p.Text(x, 88, (tw - fl).magnitude.ToString("0"), G1, 2); p.Text(x + 40, 95, "M", G2); if (mark.HasValue) { var mw = ToWorld(mark.Value); var mk = new Vector3(mw.x, 0, mw.y); p.Text(x, 110, "MARK " + Sim.Bearing(fl, mk).ToString("000"), Amber); p.Text(x, 119, "     " + (mk - fl).magnitude.ToString("0") + "M", Amber); }
            p.Text(x, 138, s.PingCd > 0 ? "PING " + Mathf.CeilToInt(s.PingCd) + "S" : "PING READY", s.PingCd > 0 ? G2 : G1); p.Text(x, 147, "[SPACE] LOUD", G2); p.Text(x, 162, "DECOYS: " + s.Decoys, s.Decoys > 0 ? G1 : Red); p.Text(x, 171, "[G] AT CURSOR", G2); if (s.IsTripped(Breaker.Comms)) p.Wrap(x, 188, 14, "NO RETURN. CAPSULE COMMS BREAKER?", Red);
        }

        void Hydro(PixelScreen p, SimState s)
        {
            p.Clear(Bg); p.Text(6, 5, "PASSIVE ARRAY - BEARING FROM CAPSULE", G1); for (int r = 0; r < 150; r++) { int row = (fallHead - r + 300) % 150; for (int i = 0; i < 160; i++) { float v = fall[row, i]; v = v * v; if (v < .02f) continue; var c = new Color32((byte)(v > .6f ? 200 * v : 20 * v), (byte)(40 + 215 * v), (byte)(30 + 90 * v), 255); p.Px(i * 2, 30 + r, c); p.Px(i * 2 + 1, 30 + r, c); } }
            for (int b = 0; b < 360; b += 45) { int x = (int)(b / 360f * CW); p.Fill(x, 26, 1, 4, G2); p.Text(Mathf.Min(x + 2, CW - 18), 17, b.ToString("000"), G2); } int dx = (int)(Dial / 360 * CW); p.Line(dx, 26, dx, 180, Amber, 2); p.TextC(Mathf.Clamp(dx, 14, CW - 14), 184, Dial.ToString("000"), Amber); p.Text(6, 198, "[MOUSE] TURN THE DIAL AND LISTEN", G2);
            p.Text(6, 209, "SELF NOISE", G2); p.Box(70, 209, 100, 7, G2); p.Fill(71, 210, (int)(98 * s.Noise), 5, s.Noise > .4f ? Red : G1); if (s.Noise > .4f) p.Text(176, 209, "TOO LOUD TO HEAR", Red); string st = s.Phase == Phase.Descent ? "CALIBRATING" : (s.ListenerPos - s.Pos).magnitude < 60 && s.Noise < .5f ? "*** LARGE CONTACT, VERY CLOSE ***" : ""; p.Text(6, 224, st, Red);
        }

        void Tether(PixelScreen p, SimState s)
        {
            p.Clear(Bg); p.Text(6, 5, "TETHER AND WINCH", G1); if (s.Snapped) { p.TextC(160, 100, "CABLE PARTED", Red, 3); p.TextC(160, 130, "ACOUSTIC FALLBACK ONLY. NO POWER TO CAPSULE.", Amber); return; }
            float sl = s.Slack; bool up = s.Phase == Phase.Ascent; p.Text(6, 22, "PAID OUT", G2); p.Text(6, 32, up || s.Phase == Phase.Descent ? s.Depth.ToString("0") : s.Paid.ToString("0"), G1, 2); p.Text(96, 22, "SLACK", G2); p.Text(96, 32, up ? "--" : sl.ToString("0"), sl < 3 || sl > 60 ? Red : G1, 2); p.Text(166, 22, "TENSION", G2); p.Text(166, 32, (s.Tension * 100).ToString("0") + "%", s.Tension > .85f ? Red : G1, 2);
            string adv = up ? (s.Tension > .85f ? "EASE OFF" : "[S] REEL IN") : s.Snagged ? "SNAGGED. [S] REEL IN" : sl < 5 ? "[W] PAY OUT" : sl > 55 ? "[S] REEL IN" : "HOLDING"; p.Text(6, 54, "WINCH: " + adv, sl < 5 || sl > 55 || s.Snagged || s.Tension > .85f ? Amber : G2);
            p.Box(6, 68, 224, 90, G2); for (int i = 0; i < tens.Length; i++) { float v = tens[(tensHead - i + tens.Length * 2) % tens.Length]; p.Px(227 - i, 156 - (int)(Mathf.Clamp01(v / 1.3f) * 86), v > .85f ? Red : G1); p.Px(227 - i, 157 - (int)(Mathf.Clamp01(v / 1.3f) * 86), v > .85f ? Red : G1); } p.Line(7, 90, 229, 90, Red, 3); p.Text(10, 80, "PARTS HERE", Red);
            // the cable, drawn as a line, with whatever is on it
            p.Text(246, 14, "SHIP", G1); p.Line(270, 26, 270, 206, G2); p.Box(262, 206, 17, 12, G1); if (s.AttachedCount > 0) { p.Text(236, 222, "HULL CONTACT", Mathf.Repeat(Time.time, .5f) < .3f ? Red : Amber); } if (s.Climber >= 0) { float y = Mathf.Lerp(204, 28, s.Climber); if (Mathf.Repeat(Time.time, .5f) < .35f) p.Disc(270, y, 4, Red); p.TextR(262, (int)y - 3, "?", Red); p.Text(6, 166, "LOAD ON CABLE. ASCENDING.", Mathf.Repeat(Time.time, .5f) < .3f ? Red : Amber); }
            p.Text(6, 180, s.PulseCd > 0 ? "PULSE CHARGING " + Mathf.CeilToInt(s.PulseCd) : "[SPACE] PULSE THE CABLE", s.PulseCd > 0 ? G2 : G1); p.Text(6, 190, "BURNS WHATEVER TOUCHES CABLE OR HULL", G2); p.Text(6, 199, "COSTS CAPSULE BATTERY 9%", G2); p.Text(6, 214, "GENERATOR LOAD", G2); p.Box(94, 214, 100, 7, G2); p.Fill(95, 215, (int)(98 * Mathf.Clamp01(s.ShipStress)), 5, s.ShipStress > .55f ? Red : G1);
        }

        static string Order(SiteKind k) => k switch { SiteKind.Specimen => "PHOTOGRAPH AND IDENTIFY SPECIMEN", SiteKind.Core => "DRILL A CORE AT THE VENTS", SiteKind.Relay => "RESTART RELAY 'KHARON'", _ => "RECOVER THE BLACK BOX" };

        void Mission(PixelScreen p, SimState s)
        {
            p.Clear(Bg); p.Text(6, 5, "MISSION ORDERS", G1); p.TextR(314, 5, s.DoneCount + "/4", G1); var w = G.World; int y = 18; for (int i = 0; i < 4; i++) { bool d = s.IsDone(i); p.Text(6, y, w.Sites[i].Letter + (d ? " [X] " : " [ ] ") + Order(w.Sites[i].Kind), d ? G2 : Amber); y += 10; }
            y = 62; p.Fill(6, 59, 308, 1, G2); bool at = s.Docked >= 0 && !s.IsDone(s.Docked); var k = at ? w.Sites[s.Docked].Kind : SiteKind.BlackBox; if (s.Phase == Phase.Ascent) { p.TextC(160, 90, "BRING THEM UP", Amber, 2); p.TextC(160, 114, "HYDROPHONE: CALL ITS BEARING", G1); p.TextC(160, 124, "TETHER: REEL IN BETWEEN SURGES", G1); p.Box(40, 145, 240, 10, G2); p.Fill(41, 146, (int)(238 * s.Ascent), 8, G1); return; }
            if (at && k == SiteKind.Core) { p.Text(6, y, "CORE DRILL TELEMETRY", G1); p.Text(6, 78, "ROCK RESONANCE", G2); p.Text(6, 90, s.RpmTarget.ToString("0"), Amber, 5); p.Text(130, 117, "RPM. READ IT OUT.", G2); p.Wrap(6, 136, 50, "IT SHIFTS EVERY FEW SECONDS. OFF BY MORE THAN 50 AND THE BIT SCREAMS. EVERYTHING HEARS IT.", G2); p.Box(6, 170, 308, 10, G2); p.Fill(7, 171, (int)(306 * s.DrillProgress), 8, G1); }
            else if (at && k == SiteKind.Relay) { p.Text(6, y, "RELAY 'KHARON' LINKED", G1); p.Wrap(6, 78, 50, "FOUR GLYPHS ON THE CAPSULE SCREEN. HAVE THE PILOT DESCRIBE THEM IN ORDER, AND READ OUT THE KEY NUMBER.\n\nCODEX PAGE 7 TURNS EACH GLYPH INTO A DIGIT. ONE WRONG CODE SOUNDS THE ALARM.", G1); }
            else if (s.PhotoId > 0 && !s.IsDone(w.IndexOf(SiteKind.Specimen))) { p.Blit(Photo, 6, 64); p.Box(5, 63, 202, 152, G2); int tx = 212; p.Text(tx, 64, "PLATE " + s.PhotosTaken, G1); if (s.PhotoValid) { p.Text(tx, 76, "SPECIMEN!", Amber); p.Text(tx, 88, "CODEX P.6", G2); p.Text(tx, 97, "PRESS 1-8:", G2); for (int i = 0; i < 8; i++) { string n = w.SpeciesTable[i].Name; p.Text(tx, 109 + i * 10, (i + 1) + " " + (n.Length > 15 ? n.Substring(0, 15) : n), G1); } } else p.Wrap(tx, 80, 16, "NOTHING USABLE. CLOSER THAN 25M, FACING IT.", Red); p.Text(6, 222, s.PhotoValid ? "COUNT THE ARMS. LOOK FOR EYES. STALK OR SQUAT?" : "", G2); }
            else if (s.AllDone) { p.TextC(160, 90, "RECALL", Amber, 4); p.Wrap(20, 130, 46, "ALL ORDERS COMPLETE. TELL THE PILOT TO PULL THE BALLAST RELEASE. IT WILL NOT LET YOU GO QUIETLY.", G1); }
            else { p.Text(6, y, "PROCEDURE", G1); y = 76; string[] t = { "1. CHART: PING FOR A FIX, SET A MARK, READ THE BEARING.", "2. ASK FOR THE PILOT'S HEADING. TURN THEM ONTO IT.", "3. TETHER: KEEP SLACK BETWEEN 10 AND 40.", "4. HYDROPHONE: HAVE THEM STOP, THEN LISTEN.", "5. BLACK BOX: IT CLICKS. FOLLOW THE THIN BROKEN LINE ON THE HYDROPHONE TO IT.", "6. IF IT COMES CLOSE: SILENCE. EVERYTHING OFF." }; foreach (var l in t) y = p.Wrap(6, y, 50, l, G1) + 4; }
        }

        const int Pages = 9;
        void Codex(PixelScreen p, SimState s)
        {
            p.Clear(Paper); p.Box(3, 3, CW - 6, CH - 6, new Color32(150, 138, 104, 255)); void T(string t) { p.Text(12, 10, t, InkRed, 2); p.Fill(12, 27, 296, 1, Ink); } p.TextC(160, 228, "< A    PAGE " + (page + 1) + " / " + Pages + "    D >", new Color32(110, 98, 74, 255)); var w = G.World; int y = 34; void B(string t) { y = p.Wrap(12, y, 49, t, Ink) + 4; }
            switch (page)
            {
                case 0: T("YOUR DUTY"); B("THE PILOT HAS A WINDOW THE SIZE OF A DINNER PLATE. YOU HAVE THE MAP. NEITHER OF YOU IS ENOUGH."); B("P.2 FINDING YOUR WAY\nP.3 THE TETHER\nP.4 THE LISTENER\nP.5 THE CREW\nP.6 SPECIMENS\nP.7 RELAY GLYPHS\nP.8 FALSE VOICES\nP.9 COMING HOME"); B("THE LINE IS THE ONLY THING HOLDING THEM. IT IS ALSO THE ONLY WAY UP."); break;
                case 1: T("FINDING YOUR WAY"); B("PING GIVES YOU A TRUE POSITION. IT RINGS THE HULL LIKE A BELL. EVERYTHING HEARS IT."); B("BETWEEN PINGS YOU ARE GUESSING. ASK FOR HEADING AND SPEED. AT SPEED 4 THE CAPSULE COVERS 40 M IN TEN SECONDS."); B("HEADING 000 IS NORTH, 090 EAST, 180 SOUTH, 270 WEST."); B("STAY BELOW THE CANYON RIM. ABOVE IT NOTHING HIDES YOUR SOUND."); B("THE BLACK CIRCLE ON THE CHART HAS NO FLOOR. CROSS IT. DO NOT GO DOWN IT."); break;
                case 2: T("THE TETHER"); B("PAY OUT AS THEY MOVE AWAY, REEL IN AS THEY COME BACK. TOO TIGHT DRAGS THEM BACKWARDS AND THEN PARTS. TOO LOOSE SNAGS."); B("THE TETHER CARRIES POWER, YOUR VOICE, AND ANYTHING WITH HANDS."); B("PULSE: 4000 VOLTS DOWN THE CABLE. CLEARS THE CABLE AND THE HULL. TAKES 9% OF THE CAPSULE BATTERY. THREE IN QUICK SUCCESSION TRIPS OUR GENERATOR."); B("GENERATOR BREAKER: LEFT WALL, BEHIND YOU."); break;
                case 3: T("THE LISTENER"); B("BLIND. FIFTY METRES. IT HUNTS BY SOUND: DRIVE, PUMP, DRILL, PING, IMPACTS. AND TALKING."); B("ON THE HYDROPHONE: A WIDE BAND THAT SWELLS AND FADES. THE CLOSER, THE WIDER."); B("WHEN IT CIRCLES, STOP EVERYTHING. HANDS OFF THE CONTROLS. NINE SECONDS OF SILENCE AND IT LOSES INTEREST. IT MAY PASS THE WINDOW. LET IT."); B("IF IT CHARGES, SILENCE WILL NOT SAVE THEM. CALL ITS BEARING. THE PILOT FACES IT AND FIRES THE FLASH INSIDE 40 M."); B("DECOYS BUY YOU TWENTY SECONDS."); break;
                case 4: T("THE CREW"); B("THEY WENT DOWN BEFORE YOU. THEY STAND ON THE BOTTOM AND WAIT."); B("THEY DO NOT MOVE WHILE THE LAMP IS ON THEM. THEY MOVE WHEN IT IS NOT."); B("THEY MAKE NO SOUND AND GIVE NO ECHO. ONLY THE PILOT CAN SEE THEM. ASK."); B("KNOCKING MEANS ONE IS ON THE HULL. OUTRUN IT AT FULL SPEED, OR PULSE THE CABLE."); B("LEFT ALONE, IT WILL FIND THE CABLE AND CLIMB. YOU HAVE ABOUT A MINUTE. IT IS NOT CLIMBING TOWARDS THE CAPSULE."); break;
                case 5: T("SPECIMENS"); for (int i = 0; i < 8; i++) { int cx = 10 + i % 2 * 152, cy = 33 + i / 2 * 48; var sp = w.SpeciesTable[i]; p.Box(cx, cy, 148, 45, new Color32(150, 138, 104, 255)); Icon(p, cx + 22, cy + 42, sp); p.Text(cx + 46, cy + 4, (i + 1) + "." + sp.Name, InkRed); p.Text(cx + 46, cy + 16, sp.Tall ? "TALL STALK" : "SQUAT BODY", Ink); p.Text(cx + 46, cy + 25, sp.Arms + " ARMS", Ink); p.Text(cx + 46, cy + 34, sp.Eyes ? "MANY EYES" : "NO EYES", Ink); } break;
                case 6: T("RELAY GLYPHS"); p.Text(12, 32, "GLYPH    KEY I   KEY II  KEY III", Ink); for (int i = 0; i < WorldGen.GlyphCount; i++) { int gy = 43 + i * 18; p.Glyph(18, gy, i, Ink, 1); p.Shade(12, gy + 12, 206, 1, Ink, .3f); for (int v = 0; v < 3; v++) p.Text(76 + v * 48, gy + 1, w.GlyphDigits[v, i].ToString(), InkRed); } p.Wrap(226, 44, 13, "SEVERAL ARE NEAR TWINS. MAKE THEM DESCRIBE THE DIFFER-ENCE.\n\nWRONG CODE = ALARM.\n\nC KEY CLEARS.", Ink); break;
                case 7: T("FALSE VOICES"); B("SOMETHING DOWN THERE HAS LEARNED TO USE THE LINE. IT REPEATS. IT IMITATES. IT WILL USE YOUR OWN VOICE."); B("THE PILOT HAS A GREEN 'LINE' LAMP. IT IS LIT ONLY WHILE YOU ARE REALLY SPEAKING. IF THE LAMP IS DARK, NOBODY IS TALKING TO THEM. TELL THEM THIS EARLY."); B("TRUE CAPSULE MESSAGES ARE STAMPED WITH THEIR DEPTH. IF THE STAMP IS WRONG, SO IS THE PILOT."); B("IF THE PILOT STOPS ASKING QUESTIONS, ASK ONE ONLY THEY CAN ANSWER."); break;
                default: T("COMING HOME"); B("FOUR TASKS, THEN THE RED BALLAST BAR ABOVE THE PILOT'S HEAD. TWO PULLS."); B("THE ASCENT IS LOUD AND IT KNOWS. IT WILL COME AGAIN AND AGAIN FROM ONE BEARING AT A TIME. CALL IT. THEY TURN. THEY FLASH."); B("HOLD [S] TO REEL. EASE OFF WHEN TENSION PASSES 85, OR THE CABLE GOES."); B("THE BAR ALSO WORKS EARLY. NO PAY, BUT YOU LIVE."); B("COUNT THEM WHEN YOU OPEN THE HATCH."); break;
            }
        }
        static void Icon(PixelScreen p, int x, int y, Species s)
        {
            int h = s.Tall ? 24 : 7, r = s.Tall ? 2 : 8; p.Fill(x - r, y - h, r * 2 + 1, h, Ink); p.Disc(x, y - h - 2, s.Tall ? 4 : 8, Ink); for (int i = 0; i < s.Arms; i++) { float a = Mathf.Lerp(3.3f, -.16f, i / (s.Arms - 1f)); p.Line(x, y - h - 3, x + Mathf.Cos(a) * 15, y - h - 3 - Mathf.Sin(a) * 11, Ink); } if (s.Eyes) for (int i = 0; i < 3; i++) p.Px(x + (i - 1) * (s.Tall ? 1 : 4), y - h / 2 - (i % 2) * 3, Paper);
        }

        public override void DrawHud(PixelScreen h)
        {
            if (Focus >= 0 && focusT > .92f)
            {
                int x = (h.W - CW) / 2, y = 6; h.Shade(0, 0, h.W, h.H, new Color32(0, 0, 0, 255), .55f); h.Blit(scr[Focus], x, y); h.Box(x - 1, y - 1, CW + 2, CH + 2, new Color32(70, 74, 66, 255)); h.TextC(h.W / 2, 250, "[Q] " + Names[(Focus + 4) % 5] + "    [RMB] LEAN BACK    [E] " + Names[(Focus + 1) % 5] + "    [W/S] WINCH", new Color32(170, 170, 150, 255));
                var s = G.S; if (s.Phase == Phase.Dive || s.Phase == Phase.Ascent) { int lx = 4; if (s.Phase == Phase.Dive) { bool bad = s.Slack < 5 || s.Slack > 55; h.Text(lx, 10, "SLACK", G2); h.Text(lx, 19, s.Snapped ? "GONE" : s.Slack.ToString("0"), bad ? Red : G1, 2); } h.Text(lx, 42, "TENSION", G2); h.Text(lx, 51, (s.Tension * 100).ToString("0"), s.Tension > .85f ? Red : G1, 2); if (s.Climber >= 0) { h.Text(lx, 76, "ON CABLE", Red); h.Text(lx, 85, (s.Climber * 100).ToString("0") + "%", Red, 2); } if (s.AttachedCount > 0) h.Text(lx, 110, "ON HULL", Red); }
                return;
            }
            int cx = h.W / 2, cy = h.H / 2; h.Px(cx, cy, Hover != null ? Amber : Paper); if (Hover != null) { h.Px(cx - 2, cy, Amber); h.Px(cx + 2, cy, Amber); string t = Hover.Hint(); int w = PixelScreen.Width(t) + 6; h.Shade(cx - w / 2, cy + 12, w, 11, new Color32(0, 0, 0, 255), .7f); h.TextC(cx, cy + 14, t, Amber); }
        }
    }
}
