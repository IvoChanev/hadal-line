using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Rear seat: the sonar, the motor, the drill, the camera shutter, the cabin light and the flares. Sees what the pilot cannot.</summary>
    public sealed class EngineerSeat : Seat
    {
        const float SonarRange = 72; readonly PixelScreen sonar = new PixelScreen(128, 96), hull = new PixelScreen(72, 96); readonly Transform flareCap; readonly Material flareLamp, heatLamp;

        public EngineerSeat(Game g, Transform ball) : base(g, "Engineer seat", ball, 1)
        {
            Eye = new Vector3(0, .15f, .30f); LookPitch = homePitch = 20; Desk(); Vitals(); Screen_("SONAR", sonar, -.12f, .035f, .37f, .278f, () => "SONAR: THE BALL IS IN THE MIDDLE, UP IS AHEAD"); Screen_("HULL", hull, .235f, .035f, .208f, .278f, () => G.S.LeakTotal > 0 ? G.S.LeakTotal + " LEAKING" : "HULL IS TIGHT");
            Switch("CABIN LIGHT", -.42f, () => G.S.Cabin, () => G.S.Cabin ? "CABIN LIGHT ON  [F]" : "CABIN LIGHT OFF  [F]", () => G.Send(Cmd.Cabin)); (flareCap, flareLamp) = BigButton("FLARE", -.14f, () => G.S.FlareCd > 0 ? $"LOADING THE NEXT FLARE {G.S.FlareCd:0}" : "FIRE A FLARE BEHIND US  [SPACE]", () => G.Send(Cmd.Flare));
            Switch("DRILL / CAMERA", .14f, () => Mine.Use, () => G.S.Jam > 0 ? "DRILL IS JAMMED" : "WORK THE TOOL  [HOLD E]", null, UseId); Switch("MOTOR", .42f, () => Mine.Z > .5f, () => $"WIND THE MOTOR UP  [HOLD W]  HEAT {G.S.WindHeat * 100:0}%", null, MotorId); heatLamp = Bulb(D(.50f, -.165f, .01f), .012f); Shared();
        }

        protected override void Own(ref SeatInput i)
        {
            i.Z = Inp.Held(Key.W) || Holding?.Id == MotorId ? 1 : 0; if (Inp.Down(Key.F)) G.Send(Cmd.Cabin); if (Inp.Down(Key.Space)) G.Send(Cmd.Flare);
        }

        protected override void Moving(float dt) { var s = G.S; Glow(heatLamp, s.WindHeat > .7f || s.Heat > .7f, new Color(1, .1f, .05f)); Press(flareCap, flareLamp, s.FlareCd > 12.6f, s.FlareCd <= 0, new Color(1, .45f, .08f), .8f, dt); }

        // ------------------------------------------------------------------ screens

        static readonly Color32 Rock = new Color32(16, 52, 32, 255), Violet = new Color32(220, 120, 255, 255);
        protected override void DrawScreens()
        {
            var s = G.S; if (!s.Current) { sonar.Clear(Off); hull.Clear(Off); sonar.Apply(); hull.Apply(); return; } Sonar(s); Hull(s); sonar.Apply(); hull.Apply();
        }

        void Sonar(SimState s)
        {
            var p = sonar; p.Clear(new Color32(3, 12, 8, 255)); var w = G.World;
            if (s.Phase == Phase.Lobby) { p.TextC(64, 14, G.RoomCode != null ? "ROOM CODE" : "ABOVE WATER", Dim); if (G.RoomCode != null) p.TextC(64, 32, G.RoomCode, Amber, 2); else p.TextC(64, 34, G.Solo ? "SOLO" : "...", Amber); p.TextC(64, 62, s.Partner || G.Solo ? "CREW COMPLETE" : "ONE SEAT EMPTY", Crt); p.TextC(64, 76, "SONAR STARTS BELOW", Dim); return; }
            if (Here(SiteKind.Relay)) { PilotSeat.CodeScreen(p, w.Code[0]); return; }
            if (!s.SonarLive && s.Phase != Phase.Descent) { p.TextC(64, 22, "SONAR IS OFF", Bad); p.TextC(64, 40, "ITS FUSE IS NOT IN", Dim); p.TextC(64, 58, "FUSE BOX:", Dim); p.TextC(64, 68, "ON YOUR RIGHT >>", Mathf.Repeat(Time.time, 1) < .6f ? Amber : Dim); return; }
            const float cx = 48, cy = 48, k = 45f / SonarRange; float yaw = s.Yaw * Mathf.Deg2Rad, sn = Mathf.Sin(yaw), cs = Mathf.Cos(yaw); Vector2 Rel(Vector3 at) { float x = at.x - s.Pos.x, z = at.z - s.Pos.z; return new Vector2(x * cs - z * sn, x * sn + z * cs); }
            if (s.Phase == Phase.Dive) for (int y = 0; y < 96; y += 3) for (int x = 0; x < 96; x += 3) { float rx = (x + 1 - cx) / k, rz = (cy - y - 1) / k; if (rx * rx + rz * rz > SonarRange * SonarRange) continue; float h = w.Height(s.Pos.x + rx * cs + rz * sn, s.Pos.z - rx * sn + rz * cs); if (h > s.Pos.y + 5) p.Fill(x, y, 3, 3, h > s.Pos.y + 20 ? Rock : new Color32(10, 34, 22, 255)); }
            p.Circle(cx, cy, 45, Dim); p.Circle(cx, cy, Sim.ShockRange * k, new Color32(150, 60, 40, 255), 2); float sweep = Time.time * 2.1f; p.Line(cx, cy, cx + Mathf.Sin(sweep) * 44, cy - Mathf.Cos(sweep) * 44, new Color32(40, 120, 70, 255)); p.Fill(47, 45, 3, 7, Crt); p.Fill(46, 48, 5, 3, Crt); int ty = 4; p.Text(99, ty, "SONAR", Dim); ty += 13;
            void Blip(Vector3 at, string name, Color32 c, int size, bool range) { var r = Rel(at); float m = r.magnitude, d3 = (at - s.Pos).magnitude; var q = m > SonarRange ? r * (SonarRange / m) : r; if (Mathf.Repeat(Time.time, .5f) < .38f) { p.Disc(cx + q.x * k, cy - q.y * k, size, c); } p.Text(99, ty, name, c); ty += 9; if (range) { p.Text(99, ty, d3.ToString("0"), c, 2); ty += 18; } ty += 3; }
            int job = w.Current(s); if (job >= 0 && s.Phase == Phase.Dive) { var r = Rel(w.Sites[job].Pos); float m = r.magnitude; var q = m > SonarRange ? r * (SonarRange / m) : r; p.Box((int)(cx + q.x * k) - 2, (int)(cy - q.y * k) - 2, 5, 5, Amber); }
            switch (s.Foe)
            {
                case Foe.Shark: Blip(s.FoePos, "SHARK", Bad, 3, true); break; case Foe.Suit: Blip(s.FoePos, s.Mode == Mode.Press ? "HATCH" : "???", Amber, 2, s.Mode == Mode.Stalk); break; case Foe.Lamprey: Blip(s.FoePos, s.Mode == Mode.Press ? "GLASS" : "SWARM", Amber, 2, false); break; case Foe.Squid: Blip(s.FoePos, "SQUID", Violet, 4, true); break;
                case Foe.Listener: Blip(s.FoePos, "BLIND", Violet, 3, true); break; case Foe.Crab: Blip(s.FoePos, "ROOF", Amber, 3, false); break; case Foe.Angler: Blip(s.FoePos, "LURE", Bad, 3, true); break; case Foe.Hands: Blip(s.FoePos, "BELOW", Bad, 2, false); break;
            }
            foreach (var v in w.Vents) if (v.Blowing(s.Time) || v.Rumble(s.Time) > 0) { var r = Rel(v.Pos); if (r.magnitude < SonarRange) p.Circle(cx + r.x * k, cy - r.y * k, 2, Amber); } if (s.Biome == 0) foreach (var j in w.Jellies) { if (j.Size < .7f) continue; var r = Rel(j.At(s.Time)); if (r.magnitude < SonarRange) p.Disc(cx + r.x * k, cy - r.y * k, j.Size > 1.5f ? 1 : 0, new Color32(90, 170, 190, 255)); }
            if (G.GhostBlip > 0) Blip(s.Pos + Quaternion.Euler(0, G.GhostYaw, 0) * Vector3.forward * (18 + G.GhostBlip * 9), "SHARK", Bad, 3, true); // not there, but only a clear head knows that
            if (ty == 17) p.Text(99, 17, "CLEAR", Dim); if (s.FlareLit) { var r = Rel(s.FlarePos); p.Disc(cx + r.x * k, cy - r.y * k, 1, Amber); }
        }

        void Hull(SimState s)
        {
            var p = hull; p.Clear(new Color32(3, 12, 8, 255)); p.TextC(36, 3, "HULL", Dim); const float cx = 36, cy = 34; p.Circle(cx, cy, 21, s.LeakTotal > 0 ? Amber : Crt); p.Fill(30, 11, 13, 3, Crt); p.Fill(33, 55, 7, 2, Crt); int wy = (int)(40 * s.Water / 100); for (int y = 0; y < wy; y++) { float half = Mathf.Sqrt(Mathf.Max(0, 20 * 20 - (20 - y) * (20 - y))); for (int x = (int)-half; x <= half; x++) if (((x + y) & 1) == 0) p.Px((int)cx + x, (int)cy + 20 - y, new Color32(50, 120, 160, 255)); }
            for (int i = 0; i < SimState.LeakCount; i++) if (s.Leaks[i] > 0) { var d = SimState.LeakDir[i]; if (Mathf.Repeat(Time.time, .5f) < .35f) p.Disc(cx + d.x * 20, cy - d.z * 20, 3, Bad); } for (int i = 0; i < SimState.LeakCount; i++) if (s.Scars[i] > 0 && s.Leaks[i] <= 0) { var d = SimState.LeakDir[i]; p.Box((int)(cx + d.x * 20) - 1, (int)(cy - d.z * 20) - 1, 3, 3, Amber); } p.TextC(36, 60, s.LeakTotal > 0 ? s.LeakTotal + " LEAK" + (s.LeakTotal > 1 ? "S" : "") : s.MaxHull > 82 ? "TIGHT" : "WORN " + s.MaxHull.ToString("0") + "%", s.LeakTotal > 0 ? Bad : s.MaxHull > 82 ? Crt : Amber);
            // it counts the people, too
            int crew = (s.Partner ? 2 : 1) - (s.C[0].Out ? 1 : 0) - (s.C[1].Out ? 1 : 0) + (s.Foe == Foe.Passenger && s.Mode != Mode.Leave ? 1 : 0); p.TextC(36, 70, "PEOPLE " + crew, crew > 2 ? Mathf.Repeat(Time.time, .5f) < .3f ? Bad : Amber : Dim); void B(int y, string n, float v, Color32 c) { p.Text(2, y, n, Dim); p.Box(35, y, 36, 6, Dim); p.Fill(36, y + 1, (int)(34 * Mathf.Clamp01(v)), 4, c); }
            if (Here(SiteKind.Core)) { B(80, "DRILL", s.Job, Crt); B(88, "HEAT", s.Heat, s.Heat > .75f ? Bad : Amber); } else if (Here(SiteKind.Specimen)) { p.TextC(36, 79, s.InFrame ? "IN FRAME" : "NOT IN", s.InFrame ? Crt : Bad); B(88, "PHOTO", s.Job, Crt); } else { B(80, "SPEED", s.Wind, Crt); B(88, "HEAT", s.WindHeat, s.WindHeat > .75f ? Bad : Amber); }
        }
    }
}
