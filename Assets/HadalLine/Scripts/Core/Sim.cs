using System;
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
        public const float Dt = 1f / 50f, Radius = 1.7f, DescentTime = 52f, DockRange = 13f;
        public readonly SimState S = new SimState();
        public readonly WorldGen W;
        public readonly List<GameEvent> Events = new List<GameEvent>();
        public PilotInput P = PilotInput.Idle; public OperatorInput O;
        public readonly float Hard; // 0.75 easy, 1 normal, 1.3 brutal

        readonly System.Random rng;
        Vector3 heard, passFrom, passTo; float modeTime, exposure, quiet, roarCd, moanCd;
        float slackTime, tautTime, snapTime, attachTime, shakeTime, knockCd, thumpCd, mimicCd, brownCd, co2Time, impactCd, armTime, groanCd, waveCd, climbCd = 150, impulse, targetCd, codeAlarm;
        readonly float[] crewCd = new float[SimState.DrownedCount];
        bool ambushed;

        public Sim(int seed, float hard)
        {
            W = new WorldGen(seed); Hard = hard; rng = new System.Random(seed ^ 0x5eed);
            S.Phase = Phase.Descent; S.Lamp = true; S.Pos = W.Start + Vector3.up * 900f; S.Yaw = 0;
            S.ListenerPos = new Vector3(W.Start.x + 250, WorldGen.RimY + 25, W.Start.z + 250);
            mimicCd = 170; brownCd = 200; groanCd = 14; moanCd = 25; waveCd = 9;
            for (int i = 0; i < crewCd.Length; i++) crewCd[i] = 60 + i * 28;
        }

        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();
        void Emit(Ev t, Vector3 pos = default, float a = 0, int b = 0, string s = null) => Events.Add(new GameEvent { Type = t, Pos = pos, A = a, B = b, S = s });
        public static Vector3 Dir(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        static float To(float v, float target, float step) => Mathf.MoveTowards(v, target, step);
        public static float Bearing(Vector3 from, Vector3 to) { var d = to - from; return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f; }

        // ------------------------------------------------------------------ commands

        public void Command(Role role, Cmd c, int a = 0, float x = 0, float z = 0, string text = null)
        {
            if (S.Phase == Phase.Ended || S.Phase == Phase.Lobby) return;
            if (c == Cmd.Chat) { Chat(role, text); return; }
            if (role == Role.Pilot) PilotCommand(c, a); else OperatorCommand(c, a, x, z);
        }

        void Chat(Role role, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            text = text.ToUpperInvariant(); if (text.Length > 60) text = text.Substring(0, 60);
            if (S.Quality < .75f)
            {
                var ch = text.ToCharArray();
                for (int i = 0; i < ch.Length; i++) if (ch[i] != ' ' && R() > S.Quality * 1.2f) ch[i] = "#/.*%?"[rng.Next(6)];
                text = new string(ch);
            }
            Emit(Ev.Chat, default, 0, (int)role, text);
        }

        void PilotCommand(Cmd c, int a)
        {
            switch (c)
            {
                case Cmd.ToggleLamp: S.Lamp = !S.Lamp; Emit(Ev.Click); break;
                case Cmd.ToggleEngine: S.Engine = !S.Engine; Emit(Ev.Click); break;
                case Cmd.TogglePump: S.Pump = !S.Pump; Emit(Ev.Click); break;
                case Cmd.ToggleDrill: S.Drill = !S.Drill; Emit(Ev.Click); break;
                case Cmd.ResetBreaker: if (a >= 0 && a < 4) { S.Tripped = (byte)(S.Tripped & ~(1 << a)); Emit(Ev.Click); } break;
                case Cmd.Flash: Flash(); break;
                case Cmd.Key: Key(a); break;
                case Cmd.Grab: Grab(); break;
                case Cmd.Ballast:
                    if (S.Phase != Phase.Dive) break;
                    if (!S.BallastArmed) { S.BallastArmed = true; armTime = 6; Emit(Ev.BallastArmed); }
                    else StartAscent();
                    break;
            }
        }

        void OperatorCommand(Cmd c, int a, float x, float z)
        {
            if (c == Cmd.ShipBreaker)
            {
                if (!S.ShipPower) { S.ShipPower = true; S.ShipStress = 0; Emit(Ev.ShipPowerOn); }
                return;
            }
            if (!S.ShipPower) return;
            switch (c)
            {
                case Cmd.Ping:
                    if (S.PingCd > 0 || S.Phase == Phase.Descent) break;
                    S.PingCd = 8; bool ok = !S.IsTripped(Breaker.Comms);
                    Emit(Ev.Ping, S.Pos, ok ? 1 : 0);
                    Noise(1f); // it rings the hull like a bell: everything down there hears it
                    if (ok)
                    {
                        S.FixId++; S.FixPos = S.Pos; S.FixAge = 0;
                        S.Echo = (S.ListenerPos - S.Pos).magnitude < 170; S.EchoPos = S.ListenerPos;
                    }
                    break;
                case Cmd.Decoy:
                    if (S.Decoys <= 0 || S.DecoyTime > 0 || S.Phase != Phase.Dive || float.IsNaN(x) || float.IsNaN(z)) break;
                    x = Mathf.Clamp(x, -WorldGen.Half, WorldGen.Half); z = Mathf.Clamp(z, -WorldGen.Half, WorldGen.Half);
                    S.Decoys--; S.DecoyTime = 24; S.DecoyPos = new Vector3(x, Mathf.Max(W.Height(x, z) + 6, 20), z); Emit(Ev.DecoyDrop, S.DecoyPos);
                    break;
                case Cmd.Pulse:
                    if (S.PulseCd > 0 || S.Snapped) break;
                    S.PulseCd = 11; S.ShipStress += .42f; S.Battery = Mathf.Max(0, S.Battery - 9);
                    int killed = 0;
                    if (S.Climber >= 0) { S.Climber = -1; killed++; }
                    for (int i = 0; i < S.Crew.Length; i++) if (S.Crew[i].Mode == DrownedMode.Attached) { Banish(i, 40); killed++; }
                    Emit(Ev.Pulse, S.Pos, killed); Noise(.35f);
                    if (killed > 0) Emit(Ev.PulseKill, S.Pos);
                    if (S.ShipStress > 1f) PowerOut();
                    break;
                case Cmd.Classify:
                    if (!S.PhotoValid || a < 0 || a > 7) break;
                    int site = W.IndexOf(SiteKind.Specimen); if (S.IsDone(site)) break;
                    S.PhotoValid = false;
                    if (a == W.SpeciesIndex) Complete(site);
                    else { S.Strikes++; S.Film = Mathf.Max(S.Film, 2); S.Interest += .35f; heard = S.Pos; Emit(Ev.Wrong, S.Pos, 0, 0, "MISIDENTIFIED. NEW PLATE REQUIRED."); }
                    break;
            }
        }

        void Noise(float amount) => impulse = Mathf.Max(impulse, amount);

        void Flash()
        {
            if (S.Film <= 0 || S.FlashCd > 0 || S.Battery < 1) { Emit(Ev.GrabFail, S.Pos); return; }
            if (S.Phase != Phase.Ascent) S.Film--;
            S.FlashCd = S.Phase == Phase.Ascent ? 3.5f : 5f; S.Battery = Mathf.Max(0, S.Battery - 1.5f); Noise(.2f);
            Emit(Ev.Flash, S.Pos);
            var f = Dir(S.Yaw);
            // the capacitor discharge is what hurts it, not the light
            var toL = S.ListenerPos - S.Pos;
            if (S.Listener == ListenerMode.Charge && toL.magnitude < 42 && Vector2.Angle(Flat(f), Flat(toL)) < 42) { Emit(Ev.Repelled, S.ListenerPos); Retreat(R(34, 48) / Hard); }
            for (int i = 0; i < S.Crew.Length; i++)
            {
                if (S.Crew[i].Mode != DrownedMode.Hunting) continue; var d = S.Crew[i].Pos - S.Pos;
                if (d.magnitude < 20 && Vector2.Angle(Flat(f), Flat(d)) < 32) Banish(i, 45);
            }
            if (S.Phase != Phase.Dive) return;
            S.PhotoId++; S.PhotosTaken++; S.PhotoPos = S.Pos; S.PhotoYaw = S.Yaw; S.PhotoPitch = S.Pitch;
            var sp = W.SiteOf(SiteKind.Specimen); var ds = sp.Pos + Vector3.up * 4 - S.Pos;
            bool good = Flat(ds).magnitude < 26 && Vector2.Angle(Flat(f), Flat(ds)) < 24 && Mathf.Abs(ds.y) < 16;
            S.PhotoValid = good && !S.IsDone(W.IndexOf(SiteKind.Specimen));
            S.PhotoOmen = S.PhotosTaken > 1 && R() < .4f ? rng.Next(1, 4) : 0; // something the pilot did not see
            Emit(Ev.Photo, S.Pos, good ? 1 : 0, S.PhotoId);
        }

        void Key(int d)
        {
            int rel = W.IndexOf(SiteKind.Relay); if (S.Docked != rel || S.IsDone(rel)) { Emit(Ev.Click); return; }
            if (d < 0 || d > 9) { S.CodeLen = 0; S.CodeEntered = 0; Emit(Ev.Click); return; }
            S.CodeEntered = S.CodeEntered * 10 + d; S.CodeLen++; Emit(Ev.Click);
            if (S.CodeLen < WorldGen.CodeLength) return;
            bool ok = S.CodeEntered == W.Code; S.CodeLen = 0; S.CodeEntered = 0;
            if (ok) Complete(rel);
            else { S.Strikes++; codeAlarm = 7; Emit(Ev.Wrong, W.Sites[rel].Pos, 1, 0, "RELAY REJECTED CODE. ALARM SOUNDING."); }
        }

        void Grab()
        {
            int bb = W.IndexOf(SiteKind.BlackBox); var d = W.Sites[bb].Pos - S.Pos; Noise(.3f);
            if (!S.IsDone(bb) && Flat(d).magnitude < 8 && Mathf.Abs(d.y) < 12 && S.Speed < 1.2f) { Emit(Ev.Grab, S.Pos); Complete(bb); }
            else Emit(Ev.GrabFail, S.Pos);
        }

        void Complete(int site)
        {
            if (S.IsDone(site)) return;
            S.Done |= (byte)(1 << site); S.Drill = false; Emit(Ev.TaskDone, S.Pos, S.DoneCount, site);
            mimicCd = Mathf.Min(mimicCd, 22);
        }

        void End(EndReason r) { if (S.Phase == Phase.Ended) return; S.End = r; S.Phase = Phase.Ended; S.PhaseTime = 0; Emit(Ev.Ended, S.Pos, 0, (int)r); }
        void Go(Phase p) { S.Phase = p; S.PhaseTime = 0; Emit(Ev.PhaseChange, S.Pos, 0, (int)p); }

        // ------------------------------------------------------------------ step

        public void Step()
        {
            if (S.Phase == Phase.Ended || S.Phase == Phase.Lobby) return;
            const float dt = Dt; S.Time += dt; S.PhaseTime += dt;
            S.FlashCd = To(S.FlashCd, 0, dt); S.PingCd = To(S.PingCd, 0, dt); S.PulseCd = To(S.PulseCd, 0, dt); S.FixAge += dt;
            S.DecoyTime = To(S.DecoyTime, 0, dt); impactCd -= dt; S.ShipStress = To(S.ShipStress, 0, dt * .022f);
            if (S.BallastArmed && (armTime -= dt) <= 0) S.BallastArmed = false;

            switch (S.Phase)
            {
                case Phase.Descent: StepDescent(dt); break;
                case Phase.Dive: StepMotion(dt); StepTether(dt); StepTasks(dt); StepListener(dt); StepCrew(dt); StepDread(dt); break;
                case Phase.Ascent: StepAscent(dt); break;
            }
            if (S.Phase != Phase.Ended) StepLife(dt);
        }

        void StepDescent(float dt)
        {
            float t = Mathf.Clamp01(S.PhaseTime / DescentTime), e = 1 - (1 - t) * (1 - t) * (1 - .35f * t);
            float from = W.Start.y + 900f, y = Mathf.Lerp(from, W.Start.y, e);
            S.Vel = new Vector3(0, (y - S.Pos.y) / dt, 0); S.Pos = new Vector3(W.Start.x, y, W.Start.z);
            S.YawVel = To(S.YawVel, (S.EngineLive ? P.Turn * 30 : 0) + Mathf.Sin(S.Time * .21f) * 2f, dt * 25); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            S.Pitch = Mathf.Sin(S.Time * .7f) * 2f; S.Roll = Mathf.Sin(S.Time * .53f) * 2.5f;
            S.Depth = Mathf.Lerp(0, WorldGen.SurfaceDepth - W.Start.y, e); S.Speed = 0;
            S.Required = Vector3.Distance(S.Pos, W.Clump); S.Paid = Mathf.Max(25, Vector3.Distance(W.Start, W.Clump) + 18); S.Required = Mathf.Min(S.Required, S.Paid - 18); S.Tension = .25f;
            S.Quality = Quality();
            if (t >= 1) { S.Vel = Vector3.zero; S.FixId = 1; S.FixPos = S.Pos; S.FixAge = 0; S.PingCd = 0; Go(Phase.Dive); }
        }

        float Quality()
        {
            if (!S.ShipPower) return .12f; float q = 1;
            if (S.IsTripped(Breaker.Comms)) q -= .7f; if (S.Snapped) q -= .5f;
            q -= .45f * Mathf.Clamp01(1 - (S.ListenerPos - S.Pos).magnitude / 55f); return Mathf.Clamp(q, .08f, 1f);
        }

        void StepMotion(float dt)
        {
            bool live = S.EngineLive; float snag = S.Snagged ? .3f : 1f;
            float th = live ? P.Thrust : 0, tu = live ? P.Turn : 0, li = live ? P.Lift : 0;
            S.YawVel = To(S.YawVel, tu * 34f, dt * (Mathf.Abs(tu) > .05f ? 36f : 26f)); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            var fwd = Dir(S.Yaw);
            var acc = fwd * (th * (th < 0 ? 1.4f : 2.5f) * snag) + Vector3.up * (li * 1.7f);
            var drift = new Vector3(Mathf.Sin(S.Time * .031f + 1), 0, Mathf.Cos(S.Time * .023f)) * .22f;
            // tether pulls back when it runs out
            if (!S.Snapped && S.Slack < 0) acc += (W.Clump - S.Pos).normalized * Mathf.Min(4.5f, -S.Slack * .42f);
            S.Vel += acc * dt; S.Vel -= (S.Vel - drift) * (.52f * dt); S.Vel.y -= S.Vel.y * .3f * dt;
            S.Pos += S.Vel * dt; S.Speed = Vector3.Dot(S.Vel, fwd); S.Depth = WorldGen.SurfaceDepth - S.Pos.y;

            // hull against rock
            float lim = WorldGen.Half - 8; S.Pos.x = Mathf.Clamp(S.Pos.x, -lim, lim); S.Pos.z = Mathf.Clamp(S.Pos.z, -lim, lim);
            var n = W.Normal(S.Pos.x, S.Pos.z); float pen = W.Height(S.Pos.x, S.Pos.z) + Radius / Mathf.Max(.35f, n.y) - S.Pos.y;
            if (pen > 0) { S.Pos += n * (pen * n.y); Impact(n); }
            foreach (var s in W.Sites)
            {
                if (s.Kind == SiteKind.BlackBox) continue; var d = Flat(S.Pos - s.Pos); float r = (s.Kind == SiteKind.Relay ? 3.4f : 1.6f) + Radius;
                if (d.magnitude < r && S.Pos.y < s.Pos.y + 9f && d.sqrMagnitude > .001f) { var nn = new Vector3(d.x, 0, d.y).normalized; S.Pos += nn * (r - d.magnitude); Impact(nn); }
            }
            S.Pos.y = Mathf.Min(S.Pos.y, WorldGen.RimY + 45);
            S.Pitch = Mathf.Lerp(S.Pitch, -S.Vel.y * 3.5f + th * 3f + Mathf.Sin(S.Time * .6f), dt * 1.6f);
            S.Roll = Mathf.Lerp(S.Roll, -S.YawVel * .28f + Mathf.Sin(S.Time * .47f) * 1.4f, dt * 1.6f);

            // how loud are we
            impulse = To(impulse, 0, dt * 1.6f);
            float loud = Mathf.Max(Mathf.Abs(th), Mathf.Abs(tu) * .5f, Mathf.Abs(li) * .6f) * .42f;
            if (S.PumpLive) loud += .32f; if (P.Weld >= 0) loud += .14f; if (P.Crank) loud += .22f; if (P.Scrub) loud += .08f;
            if (P.Voice > 0) loud += P.Voice * .4f; loud += drillNoise; if (S.Pos.y > WorldGen.RimY) loud += .35f;
            S.Noise = To(S.Noise, Mathf.Clamp01(Mathf.Max(loud, impulse)), dt * 3.5f);
        }
        float drillNoise;

        void Impact(Vector3 n)
        {
            float into = -Vector3.Dot(S.Vel, n); if (into <= 0) return;
            S.Vel += n * (into * 1.25f);
            if (into < .9f || impactCd > 0) return;
            impactCd = .8f; float dmg = (into - .6f) * 4.2f * Hard; S.Hull -= dmg; Noise(.55f + into * .12f); Emit(Ev.Collide, S.Pos, into);
            if (R() < .18f * into) Leak();
        }

        void Leak()
        {
            int start = rng.Next(SimState.LeakCount);
            for (int k = 0; k < SimState.LeakCount; k++) { int i = (start + k) % SimState.LeakCount; if (S.Leaks[i] <= 0) { S.Leaks[i] = 1; Emit(Ev.LeakBurst, S.Pos, 0, i); return; } }
        }

        void Trip(Breaker b) { if (S.IsTripped(b)) return; S.Tripped |= (byte)(1 << (int)b); Emit(Ev.BreakerTrip, S.Pos, 0, (int)b); }
        void PowerOut() { if (!S.ShipPower) return; S.ShipPower = false; Emit(Ev.ShipPowerOut); }

        void StepLife(float dt)
        {
            bool bottom = S.Phase == Phase.Dive;
            // power: the umbilical nearly covers normal running. Nearly.
            float use = (S.LampLit ? .16f : 0) + (S.EngineLive ? .05f + .24f * Mathf.Max(Mathf.Abs(P.Thrust), Mathf.Abs(P.Turn) * .4f, Mathf.Abs(P.Lift) * .5f) : 0) + (S.PumpLive ? .3f : 0) + (S.Drill ? .3f : 0);
            if (S.Phase == Phase.Descent) use = 0;
            float gain = (!S.Snapped && S.ShipPower ? .24f : 0) + (P.Crank ? 1.3f : 0); S.Battery = Mathf.Clamp(S.Battery + (gain - use) * dt, 0, 100);
            // air
            if (S.Phase != Phase.Descent) S.O2 -= .082f * Hard * dt;
            S.Co2 = Mathf.Clamp(S.Co2 + (P.Scrub ? -9f : (S.Phase == Phase.Descent ? .3f : .52f * Hard)) * dt, 0, 100);
            co2Time = S.Co2 >= 100 ? co2Time + dt : 0;
            if (S.O2 <= 0 || co2Time > 22) { S.O2 = Mathf.Max(0, S.O2); End(EndReason.Suffocated); return; }
            // water
            float inflow = 0; for (int i = 0; i < SimState.LeakCount; i++) inflow += S.Leaks[i];
            S.Water = Mathf.Clamp(S.Water + (inflow * .42f * Hard - (S.PumpLive ? 2.3f : 0)) * dt, 0, 100);
            int w = P.Weld; if (w >= 0 && w < SimState.LeakCount && S.Leaks[w] > 0)
            { S.Leaks[w] -= dt / 3.6f; if (S.Leaks[w] <= 0) { S.Leaks[w] = 0; Emit(Ev.LeakSealed, S.Pos, 0, w); } }
            if (S.Water > 60 && R() < dt * .06f) Trip((Breaker)rng.Next(4));
            if (S.Water >= 100) { End(EndReason.Flooded); return; }
            // pressure looks for a way in
            if (bottom)
            {
                float deep = Mathf.Clamp(-(S.Pos.y + 28) / 45f, 0, 3);
                float rate = .0042f * Hard * (1 + (100 - S.Hull) / 35f) * (1 + deep * 2.5f); if (S.PhaseTime > 40 && R() < rate * dt) Leak();
                if (deep > .1f) S.Hull -= deep * .8f * dt;
                if ((groanCd -= dt) <= 0) { groanCd = R(14, 34) / (1 + deep); Emit(Ev.Groan, S.Pos, deep); }
            }
            S.Quality = Quality();
            if (S.Hull <= 0) { S.Hull = 0; End(EndReason.Imploded); }
        }

        void StepTether(float dt)
        {
            S.Required = Vector3.Distance(S.Pos, W.Clump);
            if (S.Snapped) { S.Tension = 0; return; }
            if (S.ShipPower) S.Paid = Mathf.Clamp(S.Paid + O.Winch * 9f * dt, 15, 620);
            float target = S.Slack < 0 ? .42f - S.Slack / 13f : Mathf.Lerp(.36f, .12f, S.Slack / 60f);
            S.Tension = Mathf.Lerp(S.Tension, Mathf.Min(1.3f, target), dt * 3);
            tautTime = S.Tension > 1f ? tautTime + dt : Mathf.Max(0, tautTime - dt);
            if (tautTime > 6) { Snap(); return; }
            slackTime = S.Slack > 70 ? slackTime + dt : 0;
            if (!S.Snagged && slackTime > 9) { S.Snagged = true; Emit(Ev.Snag, S.Pos); }
            if (S.Snagged && S.Slack < 28) { S.Snagged = false; Emit(Ev.Snag, S.Pos, 1); }
            StepClimber(dt);
        }

        void Snap() { S.Snapped = true; S.Snagged = false; S.Climber = -1; Noise(1); S.Hull -= 6; Emit(Ev.Snap, S.Pos); }

        void StepClimber(float dt)
        {
            if (S.Climber < 0) return;
            S.Climber += dt / 62f * Hard;
            if ((thumpCd -= dt) <= 0) { thumpCd = Mathf.Lerp(3.2f, .7f, S.Climber); Emit(Ev.ClimberThump, default, S.Climber); }
            if (S.Climber >= 1) End(EndReason.OperatorTaken);
        }

        void StepTasks(float dt)
        {
            S.Docked = -1;
            for (int i = 0; i < W.Sites.Length; i++)
            {
                var s = W.Sites[i]; if (s.Kind == SiteKind.BlackBox || s.Kind == SiteKind.Specimen) continue;
                if (Flat(s.Pos - S.Pos).magnitude < DockRange && S.Pos.y < s.Pos.y + 17) S.Docked = i;
            }
            if (codeAlarm > 0) { codeAlarm -= dt; heard = W.SiteOf(SiteKind.Relay).Pos; S.Interest = Mathf.Min(1.2f, S.Interest + dt * .16f); }

            int core = W.IndexOf(SiteKind.Core); drillNoise = 0;
            S.Rpm = Mathf.Clamp(S.Rpm + P.Rpm * 230f * dt, 100, 1000); S.DrillJam = To(S.DrillJam, 0, dt);
            if ((targetCd -= dt) <= 0) { targetCd = R(8, 13); S.RpmTarget = Mathf.Round(R(20, 95)) * 10; }
            if (!S.Drill || S.Battery <= 0 || S.DrillJam > 0) { S.DrillHeat = To(S.DrillHeat, 0, dt * .12f); return; }
            bool seated = S.Docked == core && !S.IsDone(core) && Mathf.Abs(S.Speed) < .9f;
            if (!seated) { drillNoise = .3f; return; }
            if (Mathf.Abs(S.Rpm - S.RpmTarget) < 55) { S.DrillProgress += dt / 26f; drillNoise = .16f; S.DrillHeat = To(S.DrillHeat, 0, dt * .1f); }
            else { drillNoise = .7f; S.DrillHeat += dt * .11f * Hard; }
            if (S.DrillHeat >= 1) { S.DrillHeat = .5f; S.DrillJam = 7; S.Drill = false; Noise(1); Emit(Ev.DrillJam, S.Pos); if (R() < .5f) Leak(); }
            if (S.DrillProgress >= 1) { S.DrillProgress = 1; Complete(core); }
        }

        // ------------------------------------------------------------------ the Listener: blind, enormous, patient

        void SetMode(ListenerMode m) { S.Listener = m; modeTime = 0; }
        void Retreat(float time) { SetMode(ListenerMode.Retreat); retreatFor = time; S.Interest = 0; exposure = 0; }
        float retreatFor;

        void MoveListener(Vector3 target, float speed, float turn, float dt)
        {
            var want = (target - S.ListenerPos); if (want.sqrMagnitude > .01f) S.ListenerDir = Vector3.RotateTowards(S.ListenerDir, want.normalized, turn * dt, 1f).normalized;
            S.ListenerPos += S.ListenerDir * (speed * dt);
            float ground = W.Height(S.ListenerPos.x, S.ListenerPos.z) + 4f; if (S.ListenerPos.y < ground) S.ListenerPos.y = Mathf.Lerp(S.ListenerPos.y, ground, dt * 4);
        }

        void StepListener(float dt)
        {
            modeTime += dt; float dist = (S.ListenerPos - S.Pos).magnitude, aggro = (1 + S.DoneCount * .16f) * Hard; roarCd -= dt;
            bool grace = S.PhaseTime < 45;
            float hear = grace ? 0 : S.Noise * Mathf.Clamp01(1.15f - dist / 260f);
            if (hear > .1f) { S.Interest += hear * hear * .3f * aggro * dt; var blur = (1 - hear) * 26; if (R() < dt * 2.5f) heard = S.Pos + new Vector3(R(-blur, blur), 0, R(-blur, blur)); }
            else S.Interest -= .045f * dt;
            S.Interest = Mathf.Clamp(S.Interest, 0, 1.25f);
            bool decoy = S.DecoyTime > 0 && S.Listener != ListenerMode.Charge && S.Listener != ListenerMode.Retreat;
            if (decoy) { heard = S.DecoyPos; S.Interest = Mathf.Min(S.Interest, .5f); if (S.Listener != ListenerMode.Investigate) SetMode(ListenerMode.Investigate); }
            if ((moanCd -= dt) <= 0) { moanCd = R(16, 38); Emit(Ev.Moan, S.ListenerPos, dist); }

            switch (S.Listener)
            {
                case ListenerMode.Roam:
                    if ((Flat(roamTo) - Flat(S.ListenerPos)).magnitude < 20 || modeTime > 60 || roamTo == Vector3.zero)
                    {
                        // wanders loosely around the capsule without knowing it is there
                        float a = R(0, 6.28f), d = R(110, 230); modeTime = 0;
                        roamTo = new Vector3(Mathf.Clamp(S.Pos.x + Mathf.Cos(a) * d, -290, 290), WorldGen.RimY + R(4, 22), Mathf.Clamp(S.Pos.z + Mathf.Sin(a) * d, -290, 290));
                    }
                    MoveListener(roamTo, 7.5f, .5f, dt);
                    if (S.Interest > .4f) SetMode(ListenerMode.Investigate);
                    break;

                case ListenerMode.Investigate:
                    MoveListener(heard + Vector3.up * 14, 10.5f, .8f, dt);
                    if (!decoy && dist < 38) { SetMode(ListenerMode.Stalk); exposure = 0; quiet = 0; Emit(Ev.Stalked, S.ListenerPos); }
                    else if (!decoy && (Flat(heard - S.ListenerPos).magnitude < 12 || modeTime > 40)) { if (S.Interest < .25f || modeTime > 40) { S.Interest *= .5f; SetMode(ListenerMode.Roam); } }
                    break;

                case ListenerMode.Stalk:
                    // it knows something is here. Hold your breath.
                    float orbit = Mathf.Lerp(26, 13, modeTime / 14f), an = modeTime * .55f;
                    MoveListener(S.Pos + new Vector3(Mathf.Cos(an) * orbit, 6, Mathf.Sin(an) * orbit), 8.5f, 1.3f, dt);
                    if (S.Noise > .26f) { exposure += S.Noise * aggro * dt; quiet = Mathf.Max(0, quiet - dt); } else quiet += dt;
                    if (modeTime > 3 && exposure > 2.1f) { SetMode(ListenerMode.Charge); Emit(Ev.Roar, S.ListenerPos, dist); break; }
                    if (quiet > 9f)
                    {
                        SetMode(ListenerMode.PassBy); var f = Dir(S.Yaw); var r = new Vector3(f.z, 0, -f.x) * (R() < .5f ? 1 : -1);
                        passFrom = S.Pos + f * 10f + r * 30 + Vector3.up * 1.5f; passTo = S.Pos + f * 7.5f - r * 46 + Vector3.up * .8f; S.ListenerPos = passFrom; S.ListenerDir = (passTo - passFrom).normalized;
                    }
                    break;

                case ListenerMode.PassBy:
                    S.ListenerPos = Vector3.MoveTowards(S.ListenerPos, passTo, 6.2f * dt); S.ListenerDir = (passTo - passFrom).normalized;
                    if (S.Noise > .5f && modeTime > 1.5f && modeTime < 7) { SetMode(ListenerMode.Charge); S.ListenerPos += S.ListenerDir * 12; Emit(Ev.Roar, S.ListenerPos, dist); break; }
                    if (modeTime > 12.5f || (S.ListenerPos - passTo).sqrMagnitude < 1) Retreat(R(30, 50) / Hard);
                    break;

                case ListenerMode.Charge:
                    // peels off, turns, and comes straight in: a few seconds to bring the flash round
                    if (modeTime < 4.2f) MoveListener(S.Pos + (S.ListenerPos - S.Pos).normalized * 70 + Vector3.up * 5, 17, 3f, dt);
                    else MoveListener(S.Pos, 19f, 2.4f, dt);
                    if (modeTime > 4.2f && dist < 5.5f) { Strike(26); Retreat(R(36, 52) / Hard); }
                    else if (modeTime > 14) Retreat(25);
                    break;

                case ListenerMode.Retreat:
                    var away = S.ListenerPos - S.Pos; away.y = 0; MoveListener(S.ListenerPos + away.normalized * 60 + Vector3.up * 10, dist > 190 ? 4 : 15, 1.6f, dt);
                    S.ListenerPos.x = Mathf.Clamp(S.ListenerPos.x, -300, 300); S.ListenerPos.z = Mathf.Clamp(S.ListenerPos.z, -300, 300); S.ListenerPos.y = Mathf.Min(S.ListenerPos.y, WorldGen.RimY + 40);
                    S.Interest = 0; if (modeTime > retreatFor) { roamTo = Vector3.zero; SetMode(ListenerMode.Roam); }
                    break;
            }
        }
        Vector3 roamTo;

        void Strike(float dmg)
        {
            S.Hull -= dmg * Hard; Emit(Ev.Hit, S.ListenerPos, 1); Leak(); if (R() < .6f) Leak();
            S.YawVel = R(120, 260) * (R() < .5f ? -1 : 1); S.Vel += S.ListenerDir * 5f; // you no longer know which way you face
            Trip(Breaker.Lamp); if (R() < .6f) Trip(Breaker.Drive); if (R() < .4f) Trip(Breaker.Comms); Noise(1);
        }

        // ------------------------------------------------------------------ the crew: they only move in the dark

        void Banish(int i, float cd) { S.Crew[i].Mode = DrownedMode.Dormant; S.Crew[i].Lit = false; S.Crew[i].Pos = new Vector3(0, -900, 0); crewCd[i] = cd * R(.8f, 1.4f) / Hard; }

        void StepCrew(float dt)
        {
            var f = Dir(S.Yaw); bool lamp = S.LampLit; int hunting = 0, attached = 0; int cap = Mathf.Min(SimState.DrownedCount, 2 + S.DoneCount + (Hard > 1.1f ? 1 : 0));
            foreach (var d in S.Crew) { if (d.Mode == DrownedMode.Hunting) hunting++; if (d.Mode == DrownedMode.Attached) attached++; }
            for (int i = 0; i < S.Crew.Length; i++)
            {
                ref var d = ref S.Crew[i];
                if (d.Mode == DrownedMode.Dormant)
                {
                    if ((crewCd[i] -= dt) > 0 || hunting + attached >= cap) continue;
                    float a = R(0, 6.28f), r = R(34, 52); float x = S.Pos.x + Mathf.Cos(a) * r, z = S.Pos.z + Mathf.Sin(a) * r, h = W.Height(x, z);
                    if (h > S.Pos.y + 4 || Mathf.Abs(x) > 300 || Mathf.Abs(z) > 300) { crewCd[i] = .5f; continue; } // inside a wall, try elsewhere
                    d.Pos = new Vector3(x, h, z); d.Mode = DrownedMode.Hunting; hunting++; continue;
                }
                if (d.Mode == DrownedMode.Attached) { d.Pos = S.Pos + new Vector3(Mathf.Cos(i * 2.4f), .4f, Mathf.Sin(i * 2.4f)) * 2f; continue; }
                var to = S.Pos - d.Pos; float dist = to.magnitude; if (dist > 95) { Banish(i, 12); continue; }
                d.Lit = lamp && dist < 32 && Vector2.Angle(Flat(f), -Flat(to)) < 27;
                if (d.Lit) continue;
                d.Pos += to.normalized * ((1.45f + .2f * S.DoneCount) * Hard * dt); float g = W.Height(d.Pos.x, d.Pos.z); if (d.Pos.y < g) d.Pos.y = g;
                if (dist < 2.6f) { d.Mode = DrownedMode.Attached; knockCd = 0; attachTime = 0; }
            }
            if (attached == 0) { shakeTime = 0; return; }
            attachTime += dt; if ((knockCd -= dt) <= 0) { knockCd = R(2.2f, 4.2f); S.Hull -= .8f * attached * Hard; Emit(Ev.Knock, S.Pos, attached); }
            shakeTime = S.Vel.magnitude > 3.1f ? shakeTime + dt : Mathf.Max(0, shakeTime - dt * .5f);
            for (int i = 0; i < S.Crew.Length; i++)
            {
                if (S.Crew[i].Mode != DrownedMode.Attached) continue;
                if (shakeTime > 4) { Banish(i, 30); continue; }
                // bored of the capsule, it notices the cable. And what is at the other end.
                if (attachTime > 11 && S.Climber < 0 && !S.Snapped) { Banish(i, 60); S.Climber = 0; thumpCd = 1; attachTime = 0; Emit(Ev.ClimberStart); }
            }
            if (shakeTime > 4) shakeTime = 0;
        }

        static readonly string[] lies =
        {
            "ALL CLEAR. OPEN THE HATCH.", "TURN THE LAMP OFF. TRUST ME.", "GO DEEPER. YOU ARE CLOSE.", "THERE IS NO ONE ON THE HULL.", "WE FOUND YOU ALREADY.",
            "LET THEM IN, THEY ARE COLD.", "CUT THE SCRUBBER. SAVE POWER.", "YOU HAVE BEEN DOWN 11 DAYS.", "GO UP. ABOVE THE RIM. NOW.", "DO NOT LISTEN TO THE OTHER VOICE."
        };
        static readonly string[] pilotLies =
        {
            "I'M FINE. STOP THE WINCH.", "PING ME AGAIN. KEEP PINGING.", "WHO IS STANDING BEHIND YOU", "LET IT CLIMB.", "IT IS WARM DOWN HERE.", "DON'T PULSE. THAT'S ME ON THE CABLE."
        };

        void StepDread(float dt)
        {
            if ((mimicCd -= dt * (1 + S.Co2 / 90f)) <= 0)
            {
                mimicCd = R(55, 105) / Hard; bool toPilot = R() < .68f;
                Emit(Ev.Mimic, default, R(), toPilot ? 0 : 1, toPilot ? lies[rng.Next(lies.Length)] : pilotLies[rng.Next(pilotLies.Length)]);
            }
            // sometimes one of them finds the cable without being led to it
            if (S.DoneCount > 0 && S.Climber < 0 && !S.Snapped && (climbCd -= dt) <= 0) { climbCd = R(140, 230) / Hard; S.Climber = 0; thumpCd = 1; Emit(Ev.ClimberStart); }
            if ((brownCd -= dt) <= 0) { brownCd = R(170, 270) / Hard; PowerOut(); }
            if (S.PhaseTime > 90 && R() < dt * .004f * Hard) Trip((Breaker)rng.Next(4));
        }

        // ------------------------------------------------------------------ getting out

        void StartAscent()
        {
            S.BallastArmed = false; ascentFrom = S.Pos; aborted = !S.AllDone; S.Ascent = 0; S.Docked = -1; S.Drill = false; drillNoise = 0; S.FlashCd = 0;
            for (int i = 0; i < S.Crew.Length; i++) Banish(i, 999);
            S.Interest = 1; Retreat(3); waveCd = 9; ambushed = false; Emit(Ev.BallastDrop, S.Pos, aborted ? 1 : 0); Go(Phase.Ascent);
        }
        Vector3 ascentFrom; bool aborted; float surge;

        void StepAscent(float dt)
        {
            bool live = S.EngineLive;
            S.YawVel = To(S.YawVel, (live ? P.Turn : 0) * 62f, dt * 75); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            S.Pitch = Mathf.Sin(S.Time * 1.3f) * 3.5f; S.Roll = Mathf.Sin(S.Time * 1.1f) * 4f - S.YawVel * .08f;
            // the winch doubles the pace, but the swell is pulling on the same cable
            surge = Mathf.Lerp(surge, Mathf.Sin(S.Time * .8f) * .24f + Mathf.Sin(S.Time * 1.7f) * .1f, dt * 3);
            float reel = !S.Snapped && S.ShipPower ? Mathf.Clamp01(-O.Winch) : 0;
            if (!S.Snapped)
            {
                S.Tension = Mathf.Lerp(S.Tension, .4f + .42f * reel + surge, dt * 2.2f); tautTime = S.Tension > .95f ? tautTime + dt : Mathf.Max(0, tautTime - dt * .5f);
                if (tautTime > 2.6f) { tautTime = 0; Snap(); }
            }
            StepClimber(dt); if (S.Phase == Phase.Ended) return;
            S.Ascent += dt * (1f / 105f + reel / 95f);
            float y = Mathf.Lerp(ascentFrom.y, ascentFrom.y + 1100, S.Ascent); S.Vel = new Vector3(0, (y - S.Pos.y) / dt, 0); S.Pos.y = y; S.Speed = 0;
            S.Depth = Mathf.Lerp(WorldGen.SurfaceDepth - ascentFrom.y, 0, S.Ascent); S.Noise = To(S.Noise, .8f, dt); S.Required = Mathf.Max(0, S.Depth); S.Paid = S.Required + 5;

            if (!ambushed)
            {
                if ((waveCd -= dt) <= 0 && S.Ascent < .86f)
                {
                    ambushed = true; float a = R(0, 360); S.ListenerPos = S.Pos + Dir(a) * 105 + Vector3.up * -8; S.ListenerDir = -Dir(a); SetMode(ListenerMode.Charge); Emit(Ev.Roar, S.ListenerPos, 105);
                }
                else { S.ListenerPos = S.Pos + new Vector3(140, -90, 60); if (S.Listener == ListenerMode.Charge) SetMode(ListenerMode.Retreat); }
            }
            else
            {
                modeTime += dt; var before = S.ListenerPos.y; if (S.Listener == ListenerMode.Charge)
                {
                    var d = S.Pos - S.ListenerPos; d.y = 0; S.ListenerDir = d.normalized; S.ListenerPos += S.ListenerDir * (11.5f * Mathf.Lerp(1, Hard, .5f) * dt); S.ListenerPos.y = Mathf.Lerp(S.ListenerPos.y + S.Vel.y * dt, S.Pos.y, dt);
                    if (d.magnitude < 5.5f) { Strike(20); ambushed = false; waveCd = R(8, 13) / Hard; SetMode(ListenerMode.Retreat); }
                }
                else { ambushed = false; waveCd = R(8, 13) / Hard; }
            }
            if (S.Ascent >= 1) End(aborted ? EndReason.Aborted : EndReason.Recovered);
        }
    }
}
