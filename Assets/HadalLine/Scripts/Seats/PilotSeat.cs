using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Front seat: the big window, the drive, the headlamp and the shock button. Cannot see behind the ball.</summary>
    public sealed class PilotSeat : Seat
    {
        readonly PixelScreen nav = new PixelScreen(96, 72), note = new PixelScreen(126, 94); readonly Transform reel, shockCap, bar; readonly Material shockLamp, lampLamp; float needle;

        public PilotSeat(Game g, Transform ball) : base(g, "Pilot seat", ball, 0)
        {
            Eye = new Vector3(0, .15f, .20f); LookPitch = 13; Desk(); Vitals(); Screen_("NAV", nav, -.20f, .035f, .34f, .255f, () => $"HEADING {G.S.Heading:000}   DEPTH {G.S.Depth:0}"); Screen_("NOTES", note, .20f, .035f, .34f, .255f, () => "[T] TYPE   [V] TALK");
            Switch("HEADLAMP", -.30f, () => G.S.Lamp, () => G.S.IsBlown(Fuse.Lamp) ? "LAMP FUSE IS BLOWN" : G.S.Lamp ? "HEADLAMP ON  [F]" : "HEADLAMP OFF  [F]", () => G.Send(Cmd.Lamp)); lampLamp = Bulb(D(-.21f, -.17f, .01f), .012f);
            // the big red one
            var sp = D(0, -.17f, .012f); Kit.Go("shock plate", Root, new MeshKit().At(sp, DashRot.eulerAngles).Box(Vector3.zero, new Vector3(.17f, .10f, .012f)).Build(), Kit.Mat("warn", .15f)); shockLamp = Kit.Mat(Kit.Tex("white"), .4f); shockCap = Kit.Go("shock button", Root, new MeshKit().Tube(Vector3.zero, new Vector3(0, 0, -.04f), .036f, .032f, 10).Build(), shockLamp, sp, DashRot).transform; Kit.Label("SHOCK", Root, D(0, -.236f, .006f), DashRot, .034f, Ink, Dark); Add(sp, .07f, () => G.S.IsBlown(Fuse.Shock) ? "SHOCK FUSE IS BLOWN" : G.S.ShockCd > 0 ? "CHARGING..." : "SHOCK THE HULL  [SPACE]", () => G.Send(Cmd.Shock));
            var wp = new Vector3(.76f, -.50f, .52f); reel = Wheel("REEL IN", wp, new Vector3(-.8f, .45f, -.3f).normalized, new Color(1.4f, 1.1f, .4f)); Add(wp, .15f, () => G.S.Out ? "REEL YOUR PARTNER IN  [HOLD R]" : "REEL (NOBODY IS OUTSIDE)", null, true, 1);
            var bp = new Vector3(0, 1.02f, .62f); bar = Kit.Go("weights", Root, new MeshKit().Col(2.2f, .3f, .2f).Tube(Vector3.up * .1f, Vector3.down * .13f, .013f, .013f, 5).Tube(new Vector3(-.09f, -.13f, 0), new Vector3(.09f, -.13f, 0), .02f, .02f, 6).Build(), Kit.Mat("white", .12f), bp).transform; Kit.Label("DROP WEIGHTS", Root, bp + new Vector3(0, .04f, .03f), Quaternion.LookRotation(new Vector3(0, .75f, .6f)), .036f, new Color32(20, 16, 8, 255), new Color32(210, 160, 40, 255));
            Add(bp + Vector3.down * .1f, .13f, () => G.S.AllDone ? "DROP THE WEIGHTS TOGETHER  [HOLD E]" : $"WEIGHTS LOCKED: {4 - G.S.DoneCount} JOBS LEFT", null, true, 2);
        }

        public PilotInput Tick(float dt)
        {
            var i = new PilotInput(); Sit(dt); i.LookYaw = LookYaw; i.LookPitch = LookPitch; if (G.Bot) return i;
            i.Thrust = Inp.Axis(Key.S, Key.W); i.Turn = Inp.Axis(Key.A, Key.D); i.Lift = Mathf.Clamp(Inp.Axis(Key.LeftCtrl, Key.LeftShift) + Inp.Axis(Key.C, Key.Q), -1, 1); i.Reel = Inp.Held(Key.R) || Holding?.Id == 1; i.Use = Inp.Held(Key.E) || Holding?.Id == 2;
            if (Inp.Down(Key.F)) G.Send(Cmd.Lamp); if (Inp.Down(Key.Space)) G.Send(Cmd.Shock); return i;
        }

        protected override void Moving(float dt)
        {
            var s = G.S; if (G.LastPilotInput.Reel && s.Out) reel.Rotate(0, 0, -380 * dt, Space.Self); bar.localPosition = Vector3.Lerp(bar.localPosition, new Vector3(0, 1.02f - s.Weights * .07f, .62f), dt * 10); shockCap.localScale = new Vector3(1, 1, Mathf.MoveTowards(shockCap.localScale.z, s.ShockCd > 2.7f ? .3f : 1, dt * 6));
            bool ready = s.ShockCd <= 0 && !s.IsBlown(Fuse.Shock) && s.Power >= 5; shockLamp.SetColor("_Color", ready ? new Color(1, .10f, .05f) : new Color(.18f, .03f, .02f)); shockLamp.SetFloat("_Emission", ready ? s.Shark == SharkMode.Charge ? 1 + Mathf.Sin(Time.time * 12) * .7f : .6f : .1f); Glow(lampLamp, s.LampLit, new Color(.2f, 1, .3f));
        }

        protected override void DrawScreens()
        {
            var s = G.S; var w = G.World; if (s.Power <= 0) { nav.Clear(Off); note.Clear(Off); nav.Apply(); note.Apply(); return; } nav.Clear(new Color32(4, 14, 9, 255)); int job = w.Current(s); bool code = s.AtSite && job >= 0 && w.Sites[job].Kind == SiteKind.Relay;
            if (code) { nav.TextC(48, 4, "STATION CODE", Dim); nav.TextC(48, 22, w.Code.ToString(), Amber, 3); nav.TextC(48, 54, "READ IT", Crt); nav.TextC(48, 63, "OUT LOUD", Crt); }
            else if (job >= 0 && s.Phase == Phase.Dive)
            {
                float a = needle * Mathf.Deg2Rad; Vector2 c = new Vector2(27, 36), f = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)), q = new Vector2(-f.y, f.x); nav.Circle(c.x, c.y, 24, Dim); nav.TextC(28, 2, "", Dim); for (float t = -13; t <= 17; t += .5f) { float half = t > 4 ? (17 - t) * .8f : 3; for (float u = -half; u <= half; u += .5f) nav.Px(Mathf.RoundToInt(c.x + f.x * t + q.x * u), Mathf.RoundToInt(c.y + f.y * t + q.y * u), s.AtSite ? Crt : Amber); }
                nav.Text(58, 6, "GO", Dim); nav.Text(58, 16, Mathf.Min(999, G.Nav.Distance).ToString("0"), Crt, 2); nav.Text(58, 33, "METRES", Dim); nav.Text(58, 48, s.AtSite ? "ARRIVED" : "SPEED", s.AtSite ? Crt : Dim); if (!s.AtSite) nav.Text(58, 58, Mathf.Abs(s.Speed).ToString("0.0"), Crt);
            }
            else { nav.TextC(48, 10, s.Phase == Phase.Dive ? "JOBS DONE" : s.Phase == Phase.Ascent ? "GOING UP" : "GOING DOWN", Amber); nav.TextC(48, 26, s.Depth.ToString("0"), Crt, 3); nav.TextC(48, 54, "METRES DEEP", Dim); }
            nav.Apply(); note.Clear(new Color32(10, 9, 5, 255)); var brown = new Color32(120, 82, 30, 255); int y = 3; foreach (var l in Split(Coach.Title(s, w), 20)) { note.Text(3, y, l, Amber); y += 9; } note.Fill(0, y + 1, 126, 1, brown); y += 5; foreach (var l in Split(Coach.Step(s, w, Role.Pilot, G.Solo), 20)) { note.Text(3, y, l, Crt); y += 9; }
            if (s.Out) { note.Fill(0, 76, 126, 1, brown); note.Text(3, 81, "PARTNER AIR " + s.DiverAir.ToString("0"), s.DiverAir < 30 ? Bad : Ink); } note.Apply();
        }

        public override void DrawHud(PixelScreen h)
        {
            base.DrawHud(h); var s = G.S; int job = G.World.Current(s); if (s.Phase != Phase.Dive || job < 0) return; var goal = G.World.Sites[job].Pos; var aim = G.Nav.Distance < 28 ? new Vector3(goal.x, 0, goal.z) : new Vector3(G.Nav.Aim.x, 0, G.Nav.Aim.y); needle = Mathf.LerpAngle(needle, Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, aim)), 1 - Mathf.Exp(-Time.deltaTime * 5));
            // compass strip: put the mark in the middle and drive
            int cx = h.W / 2, y = 34; const int half = 90; h.Shade(cx - half, y, half * 2, 13, new Color32(0, 0, 0, 255), .6f); for (int a = -80; a <= 80; a += 20) h.Fill(cx + a, y + 10, 1, 2, Dim); h.Fill(cx, y + 9, 1, 4, Ink); float n = Mathf.DeltaAngle(0, needle), x = Mathf.Clamp(n, -half + 6, half - 6); bool off = Mathf.Abs(n) > half - 6; var col = Mathf.Abs(n) < 12 ? Crt : Amber;
            if (off) { string t = n < 0 ? "<<< TURN" : "TURN >>>"; if (Mathf.Repeat(Time.time, .7f) < .5f) { if (n < 0) h.Text(cx - half + 4, y + 3, t, col); else h.TextR(cx + half - 4, y + 3, t, col); } } else { for (int i = 0; i < 5; i++) h.Fill(cx + (int)x - i, y + 7 - i, i * 2 + 1, 1, col); }
            h.TextC(cx, y + 16, s.AtSite ? "YOU ARE HERE" : G.Nav.Distance.ToString("0") + " M", col);
        }
    }
}
