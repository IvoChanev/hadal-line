using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// The whole game, minus pictures and sound. Runs only on the host (or in solo) at a fixed step.
    /// No scene objects are touched here, which is why the bots can play hundreds of dives headless.
    /// </summary>
    public sealed class Sim
    {
        public const float Dt = 1f / 50f, Radius = 1.7f, DescentTime = 42f, Hose = 15f, ShockRange = 20f, SquidGap = 4.4f, WeldTime = 4f, OutCold = 25f;
        public readonly SimState S = new SimState();
        public readonly WorldGen W;
        public readonly List<GameEvent> Events = new List<GameEvent>();
        public PilotInput P; public EngineerInput O;
        public readonly float Hard; // 0.6 first dive, 1 standard, 1.35 brutal
        /// <summary>One person in both seats: one switch works every light and one pair of hands drops the weights.</summary>
        public bool Solo;

        readonly System.Random rng;
        float impactCd, groanCd = 14, leakCd = 9999, threatCd = 30, waitForStop, downTime, mimicCd = 20, photoCd;
        int intro, lastThreat = -1;

        public Sim(int seed, float hard)
        {
            W = new WorldGen(seed); Hard = hard; rng = new System.Random(seed ^ 0x5eed);
            S.Phase = Phase.Descent; S.Pos = W.Start + Vector3.up * 900f;
        }

        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();
        void Emit(Ev t, Vector3 pos = default, float a = 0, int b = 0, string s = null) => Events.Add(new GameEvent { Type = t, Pos = pos, A = a, B = b, S = s });
        public static Vector3 Dir(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        static float To(float v, float target, float step) => Mathf.MoveTowards(v, target, step);
        public static float Bearing(Vector3 from, Vector3 to) { var d = to - from; return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f; }

        // ------------------------------------------------------------------ switches and buttons

        public void Command(Role role, Cmd c, int a = 0, string text = null)
        {
            if (S.Phase == Phase.Ended || S.Phase == Phase.Lobby) return;
            if (c == Cmd.Chat) { if (string.IsNullOrWhiteSpace(text)) return; text = text.ToUpperInvariant(); Emit(Ev.Chat, default, 0, (int)role, text.Length > 60 ? text.Substring(0, 60) : text); return; }
            if (role == Role.Pilot)
            {
                if (c == Cmd.Lamp) { S.Lamp = !S.Lamp; if (Solo) S.Cabin = S.Torch = S.Lamp; Emit(Ev.Click); }
                else if (c == Cmd.Shock) Shock();
                return;
            }
            switch (c)
            {
                case Cmd.Cabin: S.Cabin = !S.Cabin; if (Solo) S.Lamp = S.Torch = S.Cabin; Emit(Ev.Click); break;
                case Cmd.Torch: S.Torch = !S.Torch; if (Solo) S.Lamp = S.Cabin = S.Torch; Emit(Ev.Click); break;
                case Cmd.Fuse: if (!S.Out && a >= 0 && a < 3) { S.Blown = (byte)(S.Blown & ~(1 << a)); Emit(Ev.Click); } break;
                case Cmd.Key: Key(a); break;
                case Cmd.Photo: Photo(); break;
            }
        }

        void Shock()
        {
            if (S.ShockCd > 0) return;
            if (S.Power < 5 || S.IsBlown(Fuse.Shock)) { Emit(Ev.Wrong, S.Pos, 0, 0, S.IsBlown(Fuse.Shock) ? "SHOCK FUSE IS BLOWN" : "NOT ENOUGH POWER"); S.ShockCd = .5f; return; }
            S.ShockCd = 3; if (S.Phase != Phase.Descent) S.Power = Mathf.Max(0, S.Power - 13); Emit(Ev.Shock, S.Pos);
            if (S.Shark == SharkMode.Charge)
            {
                if (S.SharkRange < ShockRange) { S.SharkNeed--; Emit(Ev.SharkHurt, S.SharkPos, S.SharkNeed); if (S.SharkNeed <= 0) SharkGo(SharkMode.Flee); else PickRush(); }
                else Emit(Ev.Wrong, S.Pos, 0, 0, "TOO EARLY! LET IT GET CLOSER");
            }
            if (S.Squid == SquidMode.Watch) { SquidGo(SquidMode.Grab); squeezeCd = 4; Emit(Ev.SquidGrab, S.SquidPos); } else if (S.Squid == SquidMode.Grab) { S.Hull -= 4 * Hard; S.Calm = 0; Emit(Ev.Wrong, S.Pos, 0, 0, "IT SQUEEZES HARDER"); }
            if (S.Out && (S.DiverPos - S.Pos).magnitude < 5) HurtDiver(14);
        }

        void Photo()
        {
            int sp = W.IndexOf(SiteKind.Specimen); if (S.Out || photoCd > 0 || S.Phase != Phase.Dive || W.Current(S) != sp) return; photoCd = 2;
            if (!S.InFrame) { Emit(Ev.Wrong, S.Pos, 0, 0, "NOTHING IN FRAME. THE PILOT HAS TO FACE IT"); return; }
            S.PhotoId++; S.PhotoPos = S.Pos; S.PhotoYaw = S.Yaw; S.PhotoPitch = S.Pitch; S.PhotoOmen = rng.Next(1, 4); // something neither of you saw
            Emit(Ev.Photo, S.Pos, 1, S.PhotoId); Complete(sp);
        }

        void Key(int d)
        {
            int rel = W.IndexOf(SiteKind.Relay); Emit(Ev.Click); if (S.Out || !S.AtSite || W.Current(S) != rel) return;
            if (d < 0 || d > 9) { S.CodeLen = 0; S.CodeEntered = 0; return; }
            S.CodeEntered = S.CodeEntered * 10 + d; S.CodeLen++; if (S.CodeLen < WorldGen.CodeLength) return;
            bool ok = S.CodeEntered == W.Code; S.CodeLen = 0; S.CodeEntered = 0;
            if (ok) Complete(rel); else { S.Mistakes++; Emit(Ev.Wrong, S.Pos, 1, 0, "WRONG CODE. TRY AGAIN"); }
        }

        void Complete(int site)
        {
            if (S.IsDone(site)) return; S.Done |= (byte)(1 << site); Emit(Ev.TaskDone, S.Pos, S.DoneCount, site);
            if (S.DoneCount == 1) leakCd = 12; // the first leak always comes here, once the basics are familiar
        }

        void End(EndReason r) { if (S.Phase == Phase.Ended) return; S.End = r; S.Phase = Phase.Ended; S.PhaseTime = 0; Emit(Ev.Ended, S.Pos, 0, (int)r); }
        void Go(Phase p) { S.Phase = p; S.PhaseTime = 0; Emit(Ev.PhaseChange, S.Pos, 0, (int)p); }

        // ------------------------------------------------------------------ step

        public void Step()
        {
            if (S.Phase == Phase.Ended || S.Phase == Phase.Lobby) return;
            const float dt = Dt; S.Time += dt; S.PhaseTime += dt; S.ShockCd = To(S.ShockCd, 0, dt); impactCd -= dt; photoCd -= dt;
            switch (S.Phase)
            {
                case Phase.Descent: StepDescent(dt); break;
                case Phase.Dive: StepMotion(dt); StepDiver(dt); StepTasks(dt); StepDirector(dt); StepShark(dt); StepSquid(dt); StepSuit(dt); break;
                case Phase.Ascent: StepAscent(dt); break;
            }
            if (S.Phase != Phase.Ended) StepLife(dt);
        }

        void StepDescent(float dt)
        {
            float t = Mathf.Clamp01(S.PhaseTime / DescentTime), e = 1 - (1 - t) * (1 - t) * (1 - .35f * t), y = Mathf.Lerp(W.Start.y + 900f, W.Start.y, e);
            S.Vel = new Vector3(0, (y - S.Pos.y) / dt, 0); S.Pos = new Vector3(W.Start.x, y, W.Start.z);
            S.YawVel = To(S.YawVel, P.Turn * 30 + Mathf.Sin(S.Time * .21f) * 2f, dt * 25); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            S.Pitch = Mathf.Sin(S.Time * .7f) * 2f; S.Roll = Mathf.Sin(S.Time * .53f) * 2.5f; S.Depth = Mathf.Lerp(0, WorldGen.SurfaceDepth - W.Start.y, e); S.Speed = 0;
            if (t >= 1) { S.Vel = Vector3.zero; Go(Phase.Dive); }
        }

        void StepMotion(float dt)
        {
            bool live = S.DriveLive && S.Squid != SquidMode.Grab; float pace = S.Out ? .35f : 1, th = live ? P.Thrust * pace : 0, tu = live ? P.Turn * pace : 0, li = live ? P.Lift * pace : 0;
            S.YawVel = To(S.YawVel, tu * 38f, dt * (Mathf.Abs(tu) > .05f ? 44f : 34f)); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            var fwd = Dir(S.Yaw); var acc = fwd * (th * (th < 0 ? 1.9f : 3.2f)) + Vector3.up * (li * 2f);
            // the ball floats itself off the bottom, so W, A and D are enough to get around
            float alt = S.Pos.y - W.Height(S.Pos.x, S.Pos.z); if (li > -.05f && alt < 5) acc.y += (5 - alt) * .9f;
            var drift = S.Out || S.AtSite ? Vector3.zero : new Vector3(Mathf.Sin(S.Time * .031f + 1), 0, Mathf.Cos(S.Time * .023f)) * .2f;
            S.Vel += acc * dt; S.Vel -= (S.Vel - drift) * (.52f * dt); S.Vel.y -= S.Vel.y * .4f * dt; if (S.Squid == SquidMode.Grab) S.Vel *= 1 - 3 * dt;
            S.Pos += S.Vel * dt; S.Speed = Vector3.Dot(S.Vel, fwd); S.Depth = WorldGen.SurfaceDepth - S.Pos.y;

            float lim = WorldGen.Half - 8; S.Pos.x = Mathf.Clamp(S.Pos.x, -lim, lim); S.Pos.z = Mathf.Clamp(S.Pos.z, -lim, lim); S.Pos.y = Mathf.Min(S.Pos.y, WorldGen.RimY + 30);
            var n = W.Normal(S.Pos.x, S.Pos.z); float pen = W.Height(S.Pos.x, S.Pos.z) + Radius / Mathf.Max(.35f, n.y) - S.Pos.y;
            if (pen > 0) { S.Pos += n * (pen * n.y); Impact(n); }
            foreach (var s in W.Sites)
            {
                if (s.Kind == SiteKind.BlackBox) continue; var d = Flat(S.Pos - s.Pos); float r = (s.Kind == SiteKind.Relay ? 3.4f : 1.6f) + Radius;
                if (d.magnitude < r && S.Pos.y < s.Pos.y + 9f && d.sqrMagnitude > .001f) { var nn = new Vector3(d.x, 0, d.y).normalized; S.Pos += nn * (r - d.magnitude); Impact(nn); }
            }
            S.Pitch = Mathf.Lerp(S.Pitch, -S.Vel.y * 3.2f + th * 3f + Mathf.Sin(S.Time * .6f), dt * 1.6f); S.Roll = Mathf.Lerp(S.Roll, -S.YawVel * .25f + Mathf.Sin(S.Time * .47f) * 1.4f, dt * 1.6f);
        }

        void Impact(Vector3 n)
        {
            float into = -Vector3.Dot(S.Vel, n); if (into <= 0) return; S.Vel += n * (into * 1.2f); if (into < 1.5f || impactCd > 0) return;
            impactCd = 1; S.Hull -= (into - 1.1f) * 2.4f * Hard; Emit(Ev.Collide, S.Pos, into); if (S.DoneCount > 0 && R() < .1f * into * Hard) Leak();
        }

        void Leak()
        {
            int start = rng.Next(SimState.LeakCount);
            for (int k = 0; k < SimState.LeakCount; k++) { int i = (start + k) % SimState.LeakCount; if (S.Leaks[i] <= 0) { S.Leaks[i] = 1; Emit(Ev.LeakBurst, S.LeakPos(i), 0, i); return; } }
        }
        void Blow(Fuse f) { if (S.IsBlown(f)) return; S.Blown |= (byte)(1 << (int)f); Emit(Ev.FuseBlown, S.Pos, 0, (int)f); }

        void StepLife(float dt)
        {
            if (S.Phase != Phase.Descent)
            {
                float use = (S.LampLit ? .2f : 0) + (S.CabinLit ? .06f : 0) + (S.DriveLive ? .28f * Mathf.Max(Mathf.Abs(P.Thrust), Mathf.Abs(P.Turn) * .4f, Mathf.Abs(P.Lift) * .5f) : 0) + (drilling ? .3f : 0);
                S.Power = Mathf.Clamp(S.Power + (.95f - use) * dt, 0, 100); S.Air -= .075f * Hard * dt;
            }
            if (S.Air <= 0) { S.Air = 0; End(EndReason.Suffocated); return; }
            int leaks = S.LeakTotal; bool pump = O.Pump && !S.Out && S.Power > 0;
            S.Water = Mathf.Clamp(S.Water + (leaks * .75f * Hard - (pump ? 3.4f : 0) - (leaks == 0 ? .1f : 0)) * dt, 0, 100);
            if (S.Water > 65 && R() < dt * .04f) Blow((Fuse)rng.Next(3)); if (S.Water >= 100) { End(EndReason.Flooded); return; }
            if (S.Phase == Phase.Dive)
            {
                float deep = Mathf.Clamp(-(S.Pos.y + 34) / 45f, 0, 3); if (deep > .1f) S.Hull -= deep * .8f * dt;
                if ((groanCd -= dt) <= 0) { groanCd = R(14, 34) / (1 + deep); Emit(Ev.Groan, S.Pos, deep); }
                if (leaks == 0 && !S.Out && S.Squid != SquidMode.Grab && (leakCd -= dt) <= 0) { leakCd = R(100, 150) / Hard; Leak(); }
            }
            if (S.Hull <= 0) { S.Hull = 0; End(EndReason.Imploded); }
        }

        // ------------------------------------------------------------------ outside

        public const float WeldReach = 2.7f;
        /// <summary>Shared by the host and by the diver's own machine, which runs it ahead so swimming feels immediate.</summary>
        public static void MoveDiver(ref Vector3 pos, ref Vector3 vel, in EngineerInput o, SimState s, WorldGen w, bool reel, float dt)
        {
            var want = Vector3.zero; bool awake = s.DiverAir > 0; if (awake) want = Vector3.ClampMagnitude(o.Look * new Vector3(o.X, 0, o.Z) + Vector3.up * o.Y, 1) * (s.Suit == SuitMode.Hold ? .5f : 3.2f);
            vel = Vector3.Lerp(vel, want + (awake ? Vector3.zero : Vector3.down * .4f), dt * 2.6f); if (reel) vel = Vector3.Lerp(vel, (s.HatchPos - pos).normalized * 5.5f, dt * 6); pos += vel * dt;
            var d = pos - s.Pos; const float skin = Radius + .5f; if (d.magnitude < skin) { var n = d.sqrMagnitude > .01f ? d.normalized : Vector3.up; pos = s.Pos + n * skin; vel -= n * Mathf.Min(0, Vector3.Dot(vel, n)); }
            float g = w.Height(pos.x, pos.z) + 1.1f; if (pos.y < g) { pos.y = g; if (vel.y < 0) vel.y = 0; }
            d = pos - s.Pos; if (d.magnitude > Hose) { var n = d.normalized; pos = s.Pos + n * Hose; vel -= n * Mathf.Max(0, Vector3.Dot(vel, n)); }
        }

        void HurtDiver(float air) { if (!S.Out || S.DiverAir <= 0) return; S.DiverAir = Mathf.Max(0, S.DiverAir - air * Mathf.Lerp(1, Hard, .5f)); Emit(Ev.DiverHurt, S.DiverPos, air); }

        void StepDiver(float dt)
        {
            S.Welding = false;
            if (!S.Out)
            {
                bool open = O.Hatch && S.Suit != SuitMode.Cling && S.Squid != SquidMode.Grab; S.HatchWork = Mathf.Clamp01(S.HatchWork + (open ? dt / 1.8f : -dt * 2)); if (S.HatchWork < 1) return;
                S.Out = true; S.HatchWork = 0; S.DiverAir = 100; S.DiverPos = S.HatchPos; S.DiverVel = Vector3.zero; downTime = 0; S.Dives++; Emit(Ev.HatchOpen, S.HatchPos); return;
            }
            MoveDiver(ref S.DiverPos, ref S.DiverVel, O, S, W, P.Reel, dt); bool awake = S.DiverAir > 0;
            if (awake) { S.DiverAir -= 1.05f * Mathf.Lerp(1, Hard, .5f) * dt; if (S.DiverAir <= 0) { S.DiverAir = 0; Emit(Ev.DiverDown, S.DiverPos); } }
            else if ((downTime += dt) > OutCold) { End(EndReason.DiverLost); return; }

            var look = O.Look * Vector3.forward;
            if (awake && O.Weld)
            {
                int best = -1; float bd = WeldReach; for (int i = 0; i < SimState.LeakCount; i++) { if (S.Leaks[i] <= 0) continue; var to = S.LeakPos(i) - S.DiverPos; if (to.magnitude < bd && Vector3.Angle(look, to) < 38) { bd = to.magnitude; best = i; } }
                S.Welding = true; if (best >= 0) { S.Leaks[best] -= dt / WeldTime; if (S.Leaks[best] <= 0) { S.Leaks[best] = 0; S.Hull = Mathf.Min(100, S.Hull + 6); Emit(Ev.LeakSealed, S.LeakPos(best), 0, best); } }
                var ts = S.SuitPos - S.DiverPos; if (S.Suit == SuitMode.Hold || S.Suit == SuitMode.Walk && ts.magnitude < 3.2f && Vector3.Angle(look, ts) < 45) { burn += dt; if (burn > 1.4f) SuitGo(SuitMode.Fall); }
            }
            int bb = W.IndexOf(SiteKind.BlackBox); if (awake && O.Use && W.Current(S) == bb && (W.Sites[bb].Pos - S.DiverPos).magnitude < 2.8f) Complete(bb);

            float home = (S.HatchPos - S.DiverPos).magnitude; if (home < 1.4f && P.Reel || home < 2 && O.Use && awake) { S.Out = false; S.DiverAir = 100; S.HatchWork = 0; if (S.Suit == SuitMode.Hold) SuitGo(SuitMode.Fall); Emit(Ev.HatchShut, S.HatchPos); return; }
            if ((mimicCd -= dt) <= 0) { mimicCd = R(24, 45); Emit(Ev.Mimic, default, R()); } // borrowed voices, only ever on the radio
        }
        float burn;

        // ------------------------------------------------------------------ jobs

        bool drilling;
        void StepTasks(float dt)
        {
            drilling = false; S.AtSite = false; S.InFrame = false; S.DrillJam = To(S.DrillJam, 0, dt); int job = W.Current(S);
            if (job < 0)
            {
                bool together = Solo ? P.Use || O.Use : P.Use && O.Use; S.Weights = Mathf.Clamp01(S.Weights + (together && !S.Out ? dt / 2 : -dt)); if (S.Weights >= 1) StartAscent(); return;
            }
            var s = W.Sites[job]; var d = s.Pos - S.Pos; float flat = Flat(d).magnitude; S.AtSite = flat < WorldGen.Reach(s.Kind) && Mathf.Abs(d.y) < 18;
            if (s.Kind == SiteKind.Specimen) S.InFrame = S.AtSite && Vector2.Angle(Flat(Dir(S.Yaw)), Flat(d)) < 20;
            if (s.Kind != SiteKind.Core) return;
            if (O.Use && !S.Out && S.AtSite && S.DrillJam <= 0 && S.Vel.magnitude < 1.6f && S.Power > 0)
            {
                drilling = true; S.DrillProgress += dt / 16f; S.DrillHeat += dt / 5.5f;
                if (S.DrillHeat >= 1) { S.DrillHeat = .5f; S.DrillJam = 5; S.Mistakes++; Emit(Ev.DrillJam, S.Pos); }
                if (S.DrillProgress >= 1) { S.DrillProgress = 1; Complete(job); }
            }
            else S.DrillHeat = To(S.DrillHeat, 0, dt / 3.2f);
        }

        // ------------------------------------------------------------------ who comes next

        /// <summary>One visitor at a time. The first three encounters introduce each of them in turn, after that nobody knows.</summary>
        void StepDirector(float dt)
        {
            if (S.PhaseTime < 25 || S.Shark != SharkMode.Away || S.Squid != SquidMode.Away || S.Suit != SuitMode.Away || S.Weights > 0) return; if ((threatCd -= dt) > 0) return;
            int pick = next >= 0 ? next : intro < 3 ? intro : (lastThreat + 1 + rng.Next(2)) % 3; next = pick;
            if (pick == 2)
            {
                // it walks, so it only bothers with a ball that has stopped
                waitForStop += dt; if (S.Vel.magnitude > 1.4f) { if (waitForStop < 40) return; if (intro >= 3) { next = rng.Next(2); waitForStop = 0; } return; }
                if (!SpawnSuit()) return;
            }
            else if (pick == 0) { SharkGo(SharkMode.Circle); circle = R(0, 6.28f); circleFor = R(8, 12); S.SharkNeed = 1 + (S.Faced >= 4 ? 1 : 0) + (Hard > 1.2f ? 1 : 0); S.SharkPos = SharkAt(60); S.SharkDir = Dir(R(0, 360)); Emit(Ev.SharkSeen, S.SharkPos); }
            else
            {
                S.Squid = SquidMode.Approach; squidTime = 0; S.Calm = S.Anger = 0; var a = Dir(S.Yaw + R(-50, 50)); S.SquidPos = S.Pos + a * 78 + Vector3.up * 12; S.SquidDir = -a; Emit(Ev.SquidSeen, S.SquidPos);
            }
            next = -1; waitForStop = 0; lastThreat = pick; intro++; S.Faced++;
        }
        int next = -1;
        void Settle() => threatCd = R(26, 42) / Hard;

        // ------------------------------------------------------------------ the shark: let it come, then burn it

        float sharkTime, circle, circleFor, waveCd; Vector3 rushFrom;
        void SharkGo(SharkMode m) { S.Shark = m; sharkTime = 0; }
        Vector3 SharkAt(float r) => S.Pos + new Vector3(Mathf.Cos(circle) * r, 7, Mathf.Sin(circle) * r);

        void MoveShark(Vector3 target, float speed, float turn, float dt)
        {
            var want = target - S.SharkPos; if (want.sqrMagnitude > .01f) S.SharkDir = Vector3.RotateTowards(S.SharkDir, want.normalized, turn * dt, 1f).normalized;
            S.SharkPos += S.SharkDir * (speed * dt); if (S.Phase == Phase.Ascent) { S.SharkPos += S.Vel * dt; return; }
            float g = W.Height(S.SharkPos.x, S.SharkPos.z) + 3f; if (S.SharkPos.y < g) S.SharkPos.y = Mathf.Lerp(S.SharkPos.y, g, dt * 6);
        }
        /// <summary>Lines up along the canyon, so it comes out of open water and not out of a wall.</summary>
        void PickRush()
        {
            float best = 1e9f; for (int i = 0; i < 12; i++) { float a = R(0, 360), h = R(0, 12); if (S.Phase == Phase.Dive) for (int k = 1; k <= 5; k++) { var p = S.Pos + Dir(a) * (k * 10); h = Mathf.Max(h, W.Height(p.x, p.z) - S.Pos.y + R(0, 8)); } if (h < best) { best = h; rushFrom = Dir(a) * 62 + Vector3.up * 5; } }
            SharkGo(SharkMode.Turn);
        }

        void StepShark(float dt)
        {
            if (S.Shark == SharkMode.Away) return; sharkTime += dt; bool prey = S.Out && S.DiverAir > 0 && (S.DiverPos - S.HatchPos).magnitude > 2.2f; var target = prey ? S.DiverPos : S.Pos;
            switch (S.Shark)
            {
                case SharkMode.Circle: circle += dt * .34f; MoveShark(SharkAt(Mathf.Lerp(46, 30, sharkTime / 10)), 14, 2.2f, dt); if (sharkTime > circleFor) PickRush(); break;
                case SharkMode.Turn: MoveShark(S.Pos + rushFrom, 25, 3.2f, dt); if ((S.Pos + rushFrom - S.SharkPos).magnitude < 7 || sharkTime > 5) { S.SharkPos = S.Pos + rushFrom; S.SharkDir = -rushFrom.normalized; SharkGo(SharkMode.Charge); Emit(Ev.SharkCharge, S.SharkPos); } break;
                case SharkMode.Charge:
                    MoveShark(target, 11.5f * Mathf.Lerp(1, Hard, .5f), 2.4f, dt); float d = (target - S.SharkPos).magnitude;
                    if (prey && d < 2.2f) { HurtDiver(42); S.DiverVel += S.SharkDir * 7; SharkGo(SharkMode.Flee); Emit(Ev.SharkBite, S.SharkPos, 0, 1); }
                    else if (!prey && d < 3.4f) { Bite(); SharkGo(SharkMode.Flee); }
                    else if (sharkTime > 12) SharkGo(SharkMode.Flee);
                    break;
                case SharkMode.Flee: MoveShark(S.SharkPos + (S.SharkPos - S.Pos).normalized * 40 + Vector3.up * 12, 19, 2.4f, dt); if (sharkTime > 5) { S.Shark = SharkMode.Away; Settle(); waveCd = R(6, 10) / Hard; } break;
            }
        }

        void Bite()
        {
            S.Hull -= 14 * Hard; Emit(Ev.SharkBite, S.SharkPos); Leak(); if (R() < .4f * Hard) Leak(); S.YawVel = R(90, 190) * (R() < .5f ? -1 : 1); if (S.Phase == Phase.Dive) S.Vel += S.SharkDir * 4.5f;
            if (R() < .75f) Blow((Fuse)rng.Next(2)); if (R() < .2f * Hard) Blow(Fuse.Shock);
        }

        // ------------------------------------------------------------------ the squid: light brings it, darkness bores it

        float squidTime, squeezeCd;
        void SquidGo(SquidMode m) { S.Squid = m; squidTime = 0; S.Calm = 0; if (m != SquidMode.Grab) S.Anger = 0; }

        void StepSquid(float dt)
        {
            if (S.Squid == SquidMode.Away) return; squidTime += dt; var f = S.Rot * Vector3.forward; var side = S.Rot * Vector3.right; bool hidden = !S.AnyLight && P.Still;
            switch (S.Squid)
            {
                case SquidMode.Approach:
                {
                    var goal = S.Pos + f * 11 + Vector3.up; S.SquidDir = Vector3.Slerp(S.SquidDir, (S.Pos - S.SquidPos).normalized, dt * 2).normalized; S.SquidPos = Vector3.MoveTowards(S.SquidPos, goal, 8.5f * dt);
                    float g = W.Height(S.SquidPos.x, S.SquidPos.z) + 3; if (S.SquidPos.y < g) S.SquidPos.y = Mathf.Lerp(S.SquidPos.y, g, dt * 5);
                    if ((S.SquidPos - goal).magnitude < 3 || squidTime > 16) { SquidGo(SquidMode.Watch); Emit(Ev.SquidWatch, S.SquidPos); }
                    break;
                }
                case SquidMode.Watch:
                    S.SquidPos = Vector3.Lerp(S.SquidPos, S.Pos + f * SquidGap, dt * 1.8f); S.SquidDir = Vector3.Slerp(S.SquidDir, side, dt * 1.8f).normalized; if (squidTime < 2.5f) break;
                    if (hidden) { S.Calm += dt / 5.5f; S.Anger = To(S.Anger, 0, dt * .1f); } else S.Anger += dt / 4.2f * Hard;
                    if (S.Calm >= 1) { SquidGo(SquidMode.Leave); Emit(Ev.SquidLeave, S.SquidPos); } else if (S.Anger >= 1) { SquidGo(SquidMode.Grab); squeezeCd = 4; Emit(Ev.SquidGrab, S.SquidPos); }
                    break;
                case SquidMode.Grab:
                    S.SquidPos = Vector3.Lerp(S.SquidPos, S.Pos + f * SquidGap, dt * 4); S.SquidDir = Vector3.Slerp(S.SquidDir, side, dt * 4).normalized; S.Hull -= 1.5f * Hard * dt; S.YawVel += Mathf.Sin(S.Time * 1.9f) * 26 * dt;
                    if ((squeezeCd -= dt) <= 0) { squeezeCd = R(6, 9) / Hard; Leak(); }
                    S.Calm = Mathf.Clamp01(S.Calm + (hidden ? dt / 4.5f : -dt / 8)); if (S.Calm >= 1 || squidTime > 28) { SquidGo(SquidMode.Leave); Emit(Ev.SquidLeave, S.SquidPos, 1); }
                    break;
                case SquidMode.Leave: S.SquidPos += (S.SquidDir * -5 + Vector3.up * 3 + f * 5) * dt * Mathf.Min(2, squidTime); if (squidTime > 6) { S.Squid = SquidMode.Away; Settle(); } break;
            }
        }

        // ------------------------------------------------------------------ the suit: it walks when you are not looking

        float suitTime, litTime, stepCd, forceCd;
        void SuitGo(SuitMode m) { S.Suit = m; suitTime = 0; burn = 0; if (m == SuitMode.Cling) { S.Force = 0; S.Grip = 1; forceCd = .5f; Emit(Ev.SuitCling, S.SuitPos); } else if (m == SuitMode.Hold) Emit(Ev.SuitGrab, S.SuitPos); else if (m == SuitMode.Fall) Emit(Ev.SuitFall, S.SuitPos); }

        bool SpawnSuit()
        {
            for (int i = 0; i < 24; i++)
            {
                var p = S.Pos + Dir(S.Yaw + 180 + R(-100, 100)) * R(24, 36); float h = W.Height(p.x, p.z); if (h > S.Pos.y + 1 || h < S.Pos.y - 26) continue;
                S.SuitPos = new Vector3(p.x, h, p.z); litTime = 0; S.SuitLit = false; S.Force = 0; S.Suit = SuitMode.Walk; suitTime = 0; Emit(Ev.SuitSeen, S.SuitPos); return true;
            }
            return false;
        }

        void StepSuit(float dt)
        {
            if (S.Suit == SuitMode.Away) return; suitTime += dt; bool prey = S.Out && S.DiverAir > 0;
            switch (S.Suit)
            {
                case SuitMode.Walk:
                {
                    var target = prey ? S.DiverPos : S.HatchPos; var to = target - S.SuitPos; float dist = to.magnitude, flat = Flat(to).magnitude;
                    if (dist > 58) { S.Suit = SuitMode.Away; threatCd = 10; return; }
                    var fromBall = S.SuitPos + Vector3.up - S.Pos; S.SuitLit = S.LampLit && fromBall.magnitude < 34 && Vector2.Angle(Flat(Dir(S.Yaw)), Flat(fromBall)) < 27; if (S.TorchLit && dist < 20 && Vector3.Angle(O.Look * Vector3.forward, -to) < 26) S.SuitLit = true;
                    if (S.SuitLit) { if ((litTime += dt) > 6.5f) SuitGo(SuitMode.Fall); return; }
                    var d = Flat(to).normalized * (1.8f * Mathf.Lerp(1, Hard, .5f) * dt); S.SuitPos.x += d.x; S.SuitPos.z += d.y; float g = W.Height(S.SuitPos.x, S.SuitPos.z);
                    S.SuitPos.y = Mathf.Max(g, To(S.SuitPos.y, flat < 6 ? target.y - 1 : g, 3.2f * dt)); if ((stepCd -= dt) <= 0) { stepCd = 1.15f; Emit(Ev.SuitStep, S.SuitPos, dist); }
                    if (prey && dist < 1.9f) SuitGo(SuitMode.Hold); else if (!prey && dist < 2.3f) SuitGo(SuitMode.Cling);
                    break;
                }
                case SuitMode.Hold: if (!S.Out || S.DiverAir <= 0) { SuitGo(SuitMode.Fall); break; } S.SuitPos = Vector3.Lerp(S.SuitPos, S.DiverPos + O.Look * new Vector3(0, 0, .95f) + Vector3.down * 1.95f, dt * 8); S.DiverAir = Mathf.Max(.01f, S.DiverAir - 6 * Hard * dt); if (P.Reel) { burn += dt * .7f; if (burn > 1.4f) SuitGo(SuitMode.Fall); } break;
                case SuitMode.Cling:
                {
                    S.SuitPos = S.HatchPos + Vector3.down * .6f; bool held = O.Hatch && !S.Out, shaken = Mathf.Abs(S.Speed) > 2.6f || Mathf.Abs(S.YawVel) > 24;
                    S.Force = Mathf.Clamp01(S.Force + (held ? -dt / 22 : dt / 13f * Hard)); S.Grip -= (held ? dt / 12 : 0) + (shaken ? dt / 6 : 0); if ((forceCd -= dt) <= 0) { forceCd = R(1.6f, 3); Emit(Ev.SuitForce, S.SuitPos, S.Force); }
                    if (S.Force >= 1) { S.Water = Mathf.Min(96, S.Water + 40); S.Hull -= 6 * Hard; S.Mistakes++; Emit(Ev.SuitIn, S.SuitPos); SuitGo(SuitMode.Fall); } else if (S.Grip <= 0) SuitGo(SuitMode.Fall);
                    break;
                }
                case SuitMode.Fall: S.SuitPos.y = Mathf.Max(W.Height(S.SuitPos.x, S.SuitPos.z) - suitTime * .5f, S.SuitPos.y - 2.6f * dt); S.Force = To(S.Force, 0, dt); if (suitTime > 4) { S.Suit = SuitMode.Away; Settle(); } break;
            }
        }

        // ------------------------------------------------------------------ going home

        Vector3 ascentFrom;
        void StartAscent()
        {
            ascentFrom = S.Pos; S.Ascent = 0; S.AtSite = false; S.Squid = SquidMode.Away; S.Suit = SuitMode.Away; S.Shark = SharkMode.Away; S.Force = 0; waveCd = 7; Emit(Ev.Weights, S.Pos); Go(Phase.Ascent);
        }

        void StepAscent(float dt)
        {
            S.YawVel = To(S.YawVel, (S.DriveLive ? P.Turn : 0) * 60f, dt * 75); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360); S.Pitch = Mathf.Sin(S.Time * 1.3f) * 3.5f; S.Roll = Mathf.Sin(S.Time * 1.1f) * 4f - S.YawVel * .08f;
            S.Ascent += dt / 75f; float y = Mathf.Lerp(ascentFrom.y, ascentFrom.y + 1100, S.Ascent); S.Vel = new Vector3(0, (y - S.Pos.y) / dt, 0); S.Pos.y = y; S.Speed = 0; S.Depth = Mathf.Lerp(WorldGen.SurfaceDepth - ascentFrom.y, 0, S.Ascent);
            // it follows you up
            if (S.Shark == SharkMode.Away && (waveCd -= dt) <= 0 && S.Ascent < .86f) { S.SharkNeed = 1; PickRush(); S.SharkPos = S.Pos + rushFrom + Dir(R(0, 360)) * 24 + Vector3.down * 20; S.Faced++; Emit(Ev.SharkSeen, S.SharkPos); }
            StepShark(dt); if (S.Ascent >= 1) End(EndReason.Recovered);
        }
    }
}
