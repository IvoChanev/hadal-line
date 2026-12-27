using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Rear seat: sonar, tools, fuses, pump and the hatch. Also the one who has to go through it.</summary>
    public sealed class EngineerSeat : Seat
    {
        const float SonarRange = 72; readonly PixelScreen sonar = new PixelScreen(128, 96), hull = new PixelScreen(72, 96); readonly Transform pump; readonly Transform[] fuses = new Transform[3]; readonly Material[] fuseLamps = new Material[3]; readonly Material drillLamp; readonly Transform visor; Vector3 fuseHome(int i) => fuseC + fuseR * new Vector3(-.13f + i * .13f, -.014f, 0); static readonly Vector3 fuseC = new Vector3(-1.03f, -.05f, .66f); static readonly Quaternion fuseR = Quaternion.LookRotation(new Vector3(-1.03f, 0, .42f).normalized); bool wasOut; float seatYaw, seatPitch; public float OutYaw, OutPitch;

        public EngineerSeat(Game g, Transform ball) : base(g, "Engineer seat", ball, 180)
        {
            Eye = new Vector3(0, .15f, .30f); LookPitch = 20; Desk(); Vitals(); Screen_("SONAR", sonar, -.12f, .035f, .37f, .278f, () => "SONAR: THE BALL IS IN THE MIDDLE, UP IS AHEAD"); Screen_("HULL", hull, .235f, .035f, .208f, .278f, () => G.S.LeakTotal > 0 ? G.S.LeakTotal + " LEAKING" : "HULL IS TIGHT");
            Switch("CABIN LIGHT", -.30f, () => G.S.Cabin, () => G.S.Cabin ? "CABIN LIGHT ON  [F]" : "CABIN LIGHT OFF  [F]", () => G.Send(Cmd.Cabin)); Switch("CAMERA", 0, () => false, () => G.S.InFrame ? "TAKE THE PHOTO  [E]" : "CAMERA  [E]", () => G.Send(Cmd.Photo)); Switch("DRILL", .30f, () => G.LastEngineerInput.Use && Here(SiteKind.Core), () => G.S.DrillJam > 0 ? "DRILL IS JAMMED" : $"DRILL  [HOLD E]  HEAT {G.S.DrillHeat * 100:0}%", null, 3); drillLamp = Bulb(D(.40f, -.17f, .01f), .012f);

            // fuses, left wall
            Vector3 L(float x, float y, float z) => fuseC + fuseR * new Vector3(x, y, z); Kit.Go("fuse box", Root, new MeshKit().At(fuseC, fuseR.eulerAngles).Col(.8f, .85f, .8f).Box(new Vector3(0, 0, .03f), new Vector3(.48f, .42f, .05f)).Build(), Kit.Mat("panel", .06f)); Kit.Label("FUSES", Root, L(0, .175f, 0), fuseR, .046f, Ink, Dark);
            for (int i = 0; i < 3; i++) { int id = i; string n = ((Fuse)i).ToString().ToUpperInvariant(); float x = -.13f + i * .13f; fuseLamps[i] = Bulb(L(x, .105f, 0), .017f); fuses[i] = Kit.Go("fuse", Root, new MeshKit().Col(1.5f, 1.4f, 1.2f).Box(new Vector3(0, .02f, -.015f), new Vector3(.045f, .09f, .03f)).Build(), Kit.Mat("metal", .3f), fuseHome(i), fuseR).transform; Kit.Label(n, Root, L(x, -.13f, 0), fuseR, .036f, Ink, Dark); Add(L(x, 0, 0), .064f, () => n + (G.S.IsBlown((Fuse)id) ? " FUSE BLOWN - CLICK TO REPLACE" : " FUSE OK"), () => G.Send(Cmd.Fuse, id)); }
            // keypad, right wall
            var kc = new Vector3(1.03f, -.03f, .66f); var kr = Quaternion.LookRotation(new Vector3(1.03f, 0, .42f).normalized); Vector3 KL(float x, float y, float z) => kc + kr * new Vector3(x, y, z); Kit.Go("keypad", Root, new MeshKit().At(kc, kr.eulerAngles).Col(.8f, .85f, .8f).Box(new Vector3(0, 0, .03f), new Vector3(.37f, .50f, .05f)).Build(), Kit.Mat("panel", .06f)); Kit.Label("STATION CODE", Root, KL(0, .215f, 0), kr, .036f, Ink, Dark);
            string keys = "123456789C0"; for (int i = 0; i < keys.Length; i++) { char ch = keys[i]; float x = -.096f + i % 3 * .096f, y = .12f - i / 3 * .096f; var s = new PixelScreen(11, 11); s.Clear(new Color32(150, 145, 120, 255)); s.Box(0, 0, 11, 11, new Color32(80, 78, 66, 255)); s.Text(3, 2, ch.ToString(), Dark); s.Apply(); Kit.Panel("key " + ch, Root, s.Tex, KL(x, y, 0), kr, .076f, .076f, .35f); int dgt = ch == 'C' ? -1 : ch - '0'; Add(KL(x, y, 0), .044f, () => ch == 'C' ? "CLEAR" : "KEY " + ch, () => G.Send(Cmd.Key, dgt)); }

            var pp = new Vector3(-.76f, -.50f, .52f); pump = Wheel("PUMP", pp, new Vector3(.8f, .45f, -.3f).normalized, new Color(.5f, 1.1f, 1.4f)); Add(pp, .15f, () => $"PUMP THE WATER OUT  [HOLD Q]  {G.S.Water:0}%", null, true, 1); var hd = new Vector3(0, SimState.HatchDir.y, -SimState.HatchDir.z); Add(hd * (Cabin.R - .24f), .21f, () => G.S.Suit == SuitMode.Cling ? "HOLD IT SHUT!  [HOLD G]" : "GO OUTSIDE  [HOLD G]", null, true, 2);

            // looking out through the port of a diving helmet
            visor = Kit.Go("visor", g.transform).transform; var v = new MeshKit().Col(.8f, .75f, .6f); v.Tube(new Vector3(0, 0, .035f), new Vector3(0, 0, .15f), .150f, .138f, 20, false, true); for (int i = 0; i < 20; i++) { float a = i * .314159f, b = a + .314159f; v.Tube(new Vector3(Mathf.Cos(a) * .141f, Mathf.Sin(a) * .141f, .15f), new Vector3(Mathf.Cos(b) * .141f, Mathf.Sin(b) * .141f, .15f), .007f, .007f, 4, false); } Kit.Go("port", visor, v.Build(), Kit.Mat("brass", .035f)); v = new MeshKit().Col(1.6f, 1.1f, .4f).Tube(new Vector3(.24f, -.26f, .22f), new Vector3(.19f, -.18f, .50f), .055f, .048f, 8); v.Col(.35f, .33f, .3f).Ball(new Vector3(.185f, -.175f, .54f), new Vector3(.055f, .06f, .075f), 8, 5); v.Col(1.2f, 1.2f, 1.2f).Tube(new Vector3(.185f, -.15f, .52f), new Vector3(.172f, -.15f, .73f), .014f, .008f, 6); Kit.Go("welder", visor, v.Build(), Kit.Mat("canvas", .05f)); visor.gameObject.SetActive(false);
        }
        bool Here(SiteKind k) { int j = G.World.Current(G.S); return j >= 0 && G.S.AtSite && G.World.Sites[j].Kind == k; }

        public EngineerInput Tick(float dt, Vector3 diver)
        {
            var s = G.S; var i = new EngineerInput(); if (s.Out != wasOut) { wasOut = s.Out; if (s.Out) { seatYaw = LookYaw; seatPitch = LookPitch; OutYaw = s.Yaw + 180; OutPitch = 25; } else { LookYaw = 0; LookPitch = 20; } } if (visor.gameObject.activeSelf != s.Out) visor.gameObject.SetActive(s.Out);
            if (s.Out) return Swim(i, dt, diver); Sit(dt); i.LookYaw = LookYaw; i.LookPitch = LookPitch; if (G.Bot) return i;
            i.Use = Inp.Held(Key.E) || Holding?.Id == 3; i.Pump = Inp.Held(Key.Q) || Holding?.Id == 1; i.Hatch = Inp.Held(Key.G) || Holding?.Id == 2; if (Inp.Down(Key.F)) G.Send(Cmd.Cabin); if (Inp.Down(Key.E) && Here(SiteKind.Specimen)) G.Send(Cmd.Photo); int d = Inp.Digit(); if (d >= 0) G.Send(Cmd.Key, d); if (Inp.Down(Key.Backspace)) G.Send(Cmd.Key, -1); return i;
        }

        EngineerInput Swim(EngineerInput i, float dt, Vector3 diver)
        {
            var s = G.S; Hover = null; Holding = null; bool awake = s.DiverAir > 0; if (!G.Bot) { var d = Inp.Look * (G.Sensitivity * .085f); OutYaw += d.x; OutPitch = Mathf.Clamp(OutPitch - d.y, -85, 85); } else { OutYaw = G.LastEngineerInput.LookYaw; OutPitch = G.LastEngineerInput.LookPitch; }
            var cam = G.Rig.Cam; float sway = Mathf.Sin(Time.time * .8f) * 1.6f; cam.transform.SetPositionAndRotation(diver + Vector3.up * (Mathf.Sin(Time.time * 1.1f) * .03f), Quaternion.Euler(OutPitch + (awake ? 0 : 25), OutYaw, sway + (awake ? 0 : 40))); cam.transform.position += cam.transform.rotation * ShakeOffset(dt); cam.fieldOfView = fov = 72; visor.SetPositionAndRotation(cam.transform.position, cam.transform.rotation * Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * .8f, 0, 0)); i.LookYaw = Mathf.DeltaAngle(0, OutYaw); i.LookPitch = OutPitch; if (G.Bot) return i;
            i.X = Inp.Axis(Key.A, Key.D); i.Z = Inp.Axis(Key.S, Key.W); i.Y = Inp.Axis(Key.LeftCtrl, Key.LeftShift); i.Weld = Inp.Hold; i.Use = Inp.Held(Key.E); if (Inp.Down(Key.F)) G.Send(Cmd.Torch); return i;
        }
        public void HideVisor() { if (visor.gameObject.activeSelf) visor.gameObject.SetActive(false); }
        public void DestroyVisor() { if (visor != null) Object.Destroy(visor.gameObject); }

        protected override void Moving(float dt)
        {
            var s = G.S; if (G.LastEngineerInput.Pump && !s.Out) pump.Rotate(0, 0, -420 * dt, Space.Self); Glow(drillLamp, s.DrillHeat > .7f, new Color(1, .1f, .05f));
            for (int i = 0; i < 3; i++) { bool b = s.IsBlown((Fuse)i); fuseLamps[i].SetColor("_Color", b ? new Color(1, .08f, .03f) * (Mathf.Repeat(Time.time * 2, 1) < .5f ? 1 : .2f) : new Color(.1f, .9f, .25f)); fuseLamps[i].SetFloat("_Emission", b ? 1.6f : .5f); fuses[i].localPosition = Vector3.Lerp(fuses[i].localPosition, fuseHome(i) + (b ? Vector3.down * .035f : Vector3.zero), dt * 14); }
        }

        // ------------------------------------------------------------------ screens

        static readonly Color32 Rock = new Color32(16, 52, 32, 255), Violet = new Color32(220, 120, 255, 255);
        protected override void DrawScreens()
        {
            var s = G.S; if (s.Power <= 0) { sonar.Clear(Off); hull.Clear(Off); sonar.Apply(); hull.Apply(); return; } Sonar(s); Hull(s); sonar.Apply(); hull.Apply();
        }

        void Sonar(SimState s)
        {
            var p = sonar; p.Clear(new Color32(3, 12, 8, 255)); const float cx = 48, cy = 48, k = 45f / SonarRange; var w = G.World; float yaw = s.Yaw * Mathf.Deg2Rad, sn = Mathf.Sin(yaw), cs = Mathf.Cos(yaw); Vector2 Rel(Vector3 at) { float x = at.x - s.Pos.x, z = at.z - s.Pos.z; return new Vector2(x * cs - z * sn, x * sn + z * cs); }
            if (s.Phase == Phase.Dive) for (int y = 0; y < 96; y += 3) for (int x = 0; x < 96; x += 3) { float rx = (x + 1 - cx) / k, rz = (cy - y - 1) / k; if (rx * rx + rz * rz > SonarRange * SonarRange) continue; float h = w.Height(s.Pos.x + rx * cs + rz * sn, s.Pos.z - rx * sn + rz * cs); if (h > s.Pos.y + 5) p.Fill(x, y, 3, 3, h > s.Pos.y + 20 ? Rock : new Color32(10, 34, 22, 255)); }
            p.Circle(cx, cy, 45, Dim); p.Circle(cx, cy, Sim.ShockRange * k, new Color32(150, 60, 40, 255), 2); float sweep = Time.time * 2.1f; p.Line(cx, cy, cx + Mathf.Sin(sweep) * 44, cy - Mathf.Cos(sweep) * 44, new Color32(40, 120, 70, 255)); p.Fill(47, 45, 3, 7, Crt); p.Fill(46, 48, 5, 3, Crt); int ty = 4; p.Text(99, ty, "SONAR", Dim); ty += 13;
            void Blip(Vector3 at, string name, Color32 c, int size, bool range) { var r = Rel(at); float m = r.magnitude, d3 = (at - s.Pos).magnitude; var q = m > SonarRange ? r * (SonarRange / m) : r; if (Mathf.Repeat(Time.time, .5f) < .38f) { p.Disc(cx + q.x * k, cy - q.y * k, size, c); } p.Text(99, ty, name, c); ty += 9; if (range) { p.Text(99, ty, d3.ToString("0"), c, 2); ty += 18; } ty += 3; }
            int job = w.Current(s); if (job >= 0 && s.Phase == Phase.Dive) { var r = Rel(w.Sites[job].Pos); float m = r.magnitude; var q = m > SonarRange ? r * (SonarRange / m) : r; p.Box((int)(cx + q.x * k) - 2, (int)(cy - q.y * k) - 2, 5, 5, Amber); }
            if (s.Shark != SharkMode.Away) Blip(s.SharkPos, "SHARK", Bad, 3, true); if (s.Squid != SquidMode.Away) Blip(s.SquidPos, "SQUID", Violet, 4, true); if (s.Suit != SuitMode.Away) Blip(s.SuitPos, s.Suit == SuitMode.Cling ? "HATCH" : "???", Amber, 2, s.Suit == SuitMode.Walk); if (ty == 17) p.Text(99, 17, "CLEAR", Dim);
        }

        void Hull(SimState s)
        {
            var p = hull; p.Clear(new Color32(3, 12, 8, 255)); p.TextC(36, 3, "HULL", Dim); const float cx = 36, cy = 40; p.Circle(cx, cy, 25, s.LeakTotal > 0 ? Amber : Crt); p.Fill(30, 13, 13, 3, Crt); p.Fill(33, 65, 7, 2, Crt); int wy = (int)(48 * s.Water / 100); for (int y = 0; y < wy; y++) { float half = Mathf.Sqrt(Mathf.Max(0, 24 * 24 - (24 - y) * (24 - y))); for (int x = (int)-half; x <= half; x++) if (((x + y) & 1) == 0) p.Px((int)cx + x, (int)cy + 24 - y, new Color32(50, 120, 160, 255)); }
            for (int i = 0; i < SimState.LeakCount; i++) if (s.Leaks[i] > 0) { var d = SimState.LeakDir[i]; var f = new Vector2(d.x, -d.z); if (Mathf.Repeat(Time.time, .5f) < .35f) p.Disc(cx + f.x * 24, cy + f.y * 24, 3, Bad); } p.TextC(36, 72, s.LeakTotal > 0 ? s.LeakTotal + " LEAK" + (s.LeakTotal > 1 ? "S" : "") : "TIGHT", s.LeakTotal > 0 ? Bad : Crt);
            if (Here(SiteKind.Core)) { p.Text(3, 82, "DRILL", Dim); p.Box(35, 82, 35, 6, Dim); p.Fill(36, 83, (int)(33 * s.DrillProgress), 4, Crt); p.Text(3, 89, "HEAT", Dim); p.Box(35, 89, 35, 6, Dim); p.Fill(36, 90, (int)(33 * s.DrillHeat), 4, s.DrillHeat > .75f ? Bad : Amber); } else if (Here(SiteKind.Relay)) { string e = s.CodeLen > 0 ? s.CodeEntered.ToString(new string('0', s.CodeLen)) : ""; p.TextC(36, 83, e.PadRight(4, '_'), Amber); } else if (s.InFrame) p.TextC(36, 83, "IN FRAME", Crt); else p.TextC(36, 83, "WATER " + s.Water.ToString("0"), s.Water > 50 ? Bad : Dim);
        }

        // ------------------------------------------------------------------ hud

        public override void DrawHud(PixelScreen h)
        {
            var s = G.S; if (!s.Out)
            {
                base.DrawHud(h); if (s.HatchWork > 0) Bar(h, "OPENING THE HATCH", s.HatchWork, Amber); else if (s.Suit == SuitMode.Cling) Bar(h, "HATCH", s.Force, Bad); else if (Here(SiteKind.Core) && s.DrillProgress > 0) { Bar(h, "DRILL", s.DrillProgress, Crt); Bar(h, s.DrillHeat > .78f ? "TOO HOT" : "HEAT", s.DrillHeat, s.DrillHeat > .78f ? Bad : Amber, 13); }
                else if (Here(SiteKind.Relay)) { string e = s.CodeLen > 0 ? s.CodeEntered.ToString(new string('0', s.CodeLen)) : ""; h.TextC(h.W / 2, 176, string.Join(" ", e.PadRight(4, '_').ToCharArray()), Amber, 2); } return;
            }
            marks.Clear(); int cx = h.W / 2, cy = h.H / 2; h.Px(cx, cy, Ink); int job = G.World.Current(s); float bd = 1e9f; int leak = -1; for (int i = 0; i < SimState.LeakCount; i++) if (s.Leaks[i] > 0) { float d = (s.LeakPos(i) - s.DiverPos).magnitude; if (d < bd) { bd = d; leak = i; } }
            if (leak >= 0) { Mark(h, s.LeakPos(leak), "LEAK", Bad); if (G.LastEngineerInput.Weld && bd > Sim.WeldReach) h.TextC(cx, cy + 14, "TOO FAR AWAY. GET CLOSER", Amber); else if (bd < 3.2f) Bar(h, "WELD", 1 - s.Leaks[leak], Crt); } if (job >= 0 && s.AtSite && G.World.Sites[job].Kind == SiteKind.BlackBox) Mark(h, G.World.Sites[job].Pos + Vector3.up * .4f, "BLACK BOX", Amber); Mark(h, s.HatchPos - s.Rot * SimState.HatchDir * .5f, "HATCH", Crt); if (s.Suit == SuitMode.Walk) Mark(h, s.SuitPos + Vector3.up * 1.8f, "?", Bad);
            h.Shade(cx - 60, h.H - 40, 120, 12, new Color32(0, 0, 0, 255), .6f); h.Text(cx - 56, h.H - 38, "AIR", s.DiverAir < 30 ? Bad : Ink); h.Box(cx - 34, h.H - 38, 90, 7, Dim); h.Fill(cx - 33, h.H - 37, (int)(88 * s.DiverAir / 100), 5, s.DiverAir < 30 ? Mathf.Repeat(Time.time, .4f) < .25f ? Bad : Dim : Crt); if ((s.HatchPos - s.DiverPos).magnitude < 2) h.TextC(cx, cy + 26, "[E] GO INSIDE", Crt); if (s.DiverAir <= 0) h.Shade(0, 0, h.W, h.H, new Color32(0, 0, 0, 255), .55f + .3f * Mathf.Sin(Time.time * 2));
        }
        static void Bar(PixelScreen h, string t, float v, Color32 c, int dy = 0) { int cx = h.W / 2, y = 172 + dy; h.Shade(cx - 92, y - 2, 184, 12, new Color32(0, 0, 0, 255), .65f); h.TextR(cx - 4, y, t, c); h.Box(cx, y, 88, 7, Dim); h.Fill(cx + 1, y + 1, (int)(86 * Mathf.Clamp01(v)), 5, c); }

        /// <summary>A tag over something in the world, pinned to the edge of the glass when it is out of view.</summary>
        readonly System.Collections.Generic.List<Vector2Int> marks = new System.Collections.Generic.List<Vector2Int>();
        void Mark(PixelScreen h, Vector3 at, string t, Color32 c)
        {
            var cam = G.Rig.Cam; var v = cam.transform.InverseTransformPoint(at); float m = (at - G.S.DiverPos).magnitude, tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), asp = h.W / (float)h.H; Vector2 p = v.z > .05f ? new Vector2(v.x / (v.z * tan * asp), v.y / (v.z * tan)) : new Vector2(v.x, v.y).normalized * 9; bool off = Mathf.Abs(p.x) > .62f || Mathf.Abs(p.y) > .58f; if (off) p *= Mathf.Min(.62f / Mathf.Max(.001f, Mathf.Abs(p.x)), .58f / Mathf.Max(.001f, Mathf.Abs(p.y)));
            int x = (int)((p.x * .5f + .5f) * h.W), y = (int)((.5f - p.y * .5f) * h.H); while (marks.Exists(q => Mathf.Abs(q.x - x) < 50 && Mathf.Abs(q.y - y) < 22)) y -= 24; marks.Add(new Vector2Int(x, y)); if (off) { var d = p.normalized; for (int i = 0; i < 7; i++) h.Disc(x + d.x * i * 1.5f, y - d.y * i * 1.5f, (7 - i) * .5f, c); h.TextC(x - (int)(d.x * 26), y - 3 + (int)(d.y * 12), t, c); } else { h.Box(x - 5, y - 5, 11, 11, c); h.TextC(x, y - 15, t + " " + m.ToString("0") + "M", c); }
        }
    }
}
