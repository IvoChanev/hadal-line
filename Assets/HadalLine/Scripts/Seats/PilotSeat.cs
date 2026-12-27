using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Front seat: the big window, the steering, the headlamp and the shock button. Cannot see behind the ball.</summary>
    public sealed class PilotSeat : Seat
    {
        readonly PixelScreen nav = new PixelScreen(96, 72), note = new PixelScreen(126, 94); readonly Transform shockCap; readonly Material shockLamp, lampLamp; float needle;

        public PilotSeat(Game g, Transform ball) : base(g, "Pilot seat", ball, 0)
        {
            Eye = new Vector3(0, .15f, .20f); LookPitch = homePitch = 13; Desk(); Vitals(); Screen_("NAV", nav, -.20f, .035f, .34f, .255f, () => $"HEADING {G.S.Heading:000}   DEPTH {G.S.Depth:0}"); Screen_("NOTES", note, .20f, .035f, .34f, .255f, () => "[T] TYPE   [V] TALK");
            Switch("HEADLAMP", -.30f, () => G.S.Lamp, () => !G.S.HasFuse(Fuse.Lamp) ? "THE LAMP FUSE IS NOT IN" : G.S.Lamp ? "HEADLAMP ON  [F]" : "HEADLAMP OFF  [F]", () => G.Send(Cmd.Lamp)); lampLamp = Bulb(D(-.21f, -.17f, .01f), .012f);
            (shockCap, shockLamp) = BigButton("SHOCK", 0, () => !G.S.HasFuse(Fuse.Shock) ? "THE SHOCK FUSE IS NOT IN" : G.S.ShockCd > 0 ? "CHARGING..." : "SHOCK THE HULL  [SPACE]", () => G.Send(Cmd.Shock));
            Switch("COOLANT", .30f, () => Mine.Use && Here(SiteKind.Core), () => $"COOL THE DRILL  [HOLD E]  {G.S.Coolant * 100:0}%", null, UseId); Shared();
        }

        protected override void Own(ref SeatInput i)
        {
            i.Z = Inp.Axis(Key.S, Key.W); i.X = Inp.Axis(Key.A, Key.D); i.Y = Inp.Axis(Key.LeftCtrl, Key.LeftShift); if (Inp.Down(Key.F)) G.Send(Cmd.Lamp); if (Inp.Down(Key.Space)) G.Send(Cmd.Shock);
        }

        protected override void Moving(float dt)
        {
            var s = G.S; bool ready = s.ShockCd <= 0 && s.ShockLive && s.Power >= 5; Press(shockCap, shockLamp, s.ShockCd > 2.7f, ready, new Color(1, .10f, .05f), s.Is(Foe.Shark, Mode.Press) ? 1 + Mathf.Sin(Time.time * 12) * .7f : .6f, dt); Glow(lampLamp, s.LampLit, new Color(.2f, 1, .3f));
        }

        protected override void DrawScreens()
        {
            var s = G.S; var w = G.World; if (!s.Current) { nav.Clear(Off); note.Clear(Off); nav.Apply(); note.Apply(); return; } bool lie = Sim.Lured(s); nav.Clear(lie && Random.value < .3f ? new Color32(26, 8, 30, 255) : new Color32(4, 14, 9, 255)); int job = w.Current(s);
            if (s.Phase == Phase.Lobby) { nav.TextC(48, 8, G.RoomCode != null ? "ROOM CODE" : "ABOVE WATER", Dim); if (G.RoomCode != null) nav.TextC(48, 26, G.RoomCode, Amber, G.RoomCode.Length > 7 ? 1 : 2); else nav.TextC(48, 28, G.Solo ? "SOLO" : "...", Amber); nav.TextC(48, 54, s.Partner || G.Solo ? "CREW COMPLETE" : "ONE SEAT EMPTY", Crt); }
            else if (Here(SiteKind.Relay)) CodeScreen(nav, w.Code[1]);
            else if (job >= 0 && s.Phase == Phase.Dive)
            {
                float a = needle * Mathf.Deg2Rad; Vector2 c = new Vector2(27, 36), f = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)), q = new Vector2(-f.y, f.x); nav.Circle(c.x, c.y, 24, Dim); for (float t = -13; t <= 17; t += .5f) { float half = t > 4 ? (17 - t) * .8f : 3; for (float u = -half; u <= half; u += .5f) nav.Px(Mathf.RoundToInt(c.x + f.x * t + q.x * u), Mathf.RoundToInt(c.y + f.y * t + q.y * u), s.AtSite ? Crt : Amber); }
                nav.Text(58, 6, "GO", Dim); nav.Text(58, 16, Mathf.Min(999, G.GoalRange).ToString("0"), Crt, 2); nav.Text(58, 33, "METRES", Dim); nav.Text(58, 48, s.AtSite ? "ARRIVED" : "SPEED", s.AtSite ? Crt : Dim); if (!s.AtSite) nav.Text(58, 58, Mathf.Abs(s.Speed).ToString("0.0"), Crt);
            }
            else { nav.TextC(48, 10, "GOING DEEPER", Amber); nav.TextC(48, 26, s.Depth.ToString("0"), Crt, 3); nav.TextC(48, 54, "METRES", Dim); }
            nav.Apply(); note.Clear(new Color32(10, 9, 5, 255)); var brown = new Color32(120, 82, 30, 255); int y = 3; foreach (var l in Split(Coach.Title(s, w), 20)) { note.Text(3, y, l, Amber); y += 9; } note.Fill(0, y + 1, 126, 1, brown); y += 5; foreach (var l in Split(Coach.Step(s, w, Role.Pilot, G.Solo), 20)) { note.Text(3, y, l, Crt); y += 9; }
            note.Fill(0, 76, 126, 1, brown); if (Mate.Out) note.Text(3, 81, "PARTNER AIR " + Mate.Air.ToString("0"), Mate.Air < 30 ? Bad : Ink); else note.Text(3, 81, s.Biome == 1 && s.Phase == Phase.Dive ? $"WATER {G.HeatOutside:0} C" : $"DEPTH {s.Depth:0} M", s.Biome == 1 ? Amber : Dim); if (G.Lie != null) { note.Clear(new Color32(10, 9, 5, 255)); int ly = 26; foreach (var l in Split(G.Lie, 10)) { note.TextC(63, ly, l, Bad, 2); ly += 18; } } note.Apply();
        }

        public override void DrawHud(PixelScreen h)
        {
            base.DrawHud(h); var s = G.S; int job = G.World.Current(s); if (Me.Out || s.Phase != Phase.Dive || job < 0) return; bool lie = Sim.Lured(s); needle = Mathf.LerpAngle(needle, Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, G.GoalAim)), 1 - Mathf.Exp(-Time.deltaTime * (lie ? 2 : 5)));
            // compass strip: put the mark in the middle and drive
            int cx = h.W / 2, y = 34; const int half = 90; h.Shade(cx - half, y, half * 2, 13, Black, .6f); for (int a = -80; a <= 80; a += 20) h.Fill(cx + a, y + 10, 1, 2, Dim); h.Fill(cx, y + 9, 1, 4, Ink); float n = Mathf.DeltaAngle(0, needle) + (lie && Random.value < .12f ? Random.Range(-14f, 14f) : 0), x = Mathf.Clamp(n, -half + 6, half - 6); bool off = Mathf.Abs(n) > half - 6; var col = Mathf.Abs(n) < 12 ? Crt : Amber;
            if (off) { string t = n < 0 ? "<<< TURN" : "TURN >>>"; if (Mathf.Repeat(Time.time, .7f) < .5f) { if (n < 0) h.Text(cx - half + 4, y + 3, t, col); else h.TextR(cx + half - 4, y + 3, t, col); } } else { for (int i = 0; i < 5; i++) h.Fill(cx + (int)x - i, y + 7 - i, i * 2 + 1, 1, col); }
            h.TextC(cx, y + 16, s.AtSite ? "YOU ARE HERE" : G.GoalRange.ToString("0") + " M", col);
        }
        internal static void CodeScreen(PixelScreen p, int code) { int c = p.W / 2; p.TextC(c, 4, "CODE FOR", Dim); p.TextC(c, 13, "PARTNER", Dim); p.TextC(c, 27, code.ToString(), Amber, 3); p.TextC(c, 54, "READ IT", Crt); p.TextC(c, 63, "OUT LOUD", Crt); }
    }
}
