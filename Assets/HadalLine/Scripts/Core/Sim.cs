using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// The whole game, minus pictures and sound. Runs only on the host (or in solo) at a fixed step.
    /// No scene objects are touched here, which is why the bots can play hundreds of dives headless.
    /// The nine visitors live in Foes.cs.
    /// </summary>
    public sealed partial class Sim
    {
        public const float Dt = 1f / 50f, Radius = 1.7f, Hose = 15f, ShockRange = 20f, SquidGap = 4.4f, WeldTime = 4f, WeldReach = 2.7f, OutCold = 25f, WinchTime = 8f, HangHeight = 6.5f, BottomTime = 17f, OverloadTime = 5f, TuneTime = 12f, ShockCost = 9f;
        public static float DescentTime(int biome) => biome == 0 ? 44f : 26f;
        public readonly SimState S = new SimState();
        public WorldGen W { get; private set; }
        public readonly List<GameEvent> Events = new List<GameEvent>();
        /// <summary>What each seat is holding: 0 is the pilot, 1 the engineer.</summary>
        public readonly SeatInput[] In = new SeatInput[2];
        public float Hard; // 0.6 first dive, 1 standard, 1.35 brutal
        /// <summary>One person in both seats: one switch works every light, and nobody has to be in two places at once.</summary>
        public bool Solo;

        readonly System.Random rng; readonly int seed; readonly SeatInput[] act = new SeatInput[2]; readonly float[] down = new float[2];
        float impactCd, groanCd = 14, leakCd = 9999, mimicCd = 20, snagCd = 9999, slapCd, depthFrom; bool caughtOnce; float[] zapAt; int[] ventTurn; readonly float[] ventHurt = new float[2];

        public Sim(int seed, float hard)
        {
            this.seed = seed; Enter(0); Hard = hard; rng = new System.Random(seed ^ 0x5eed);
            S.Phase = Phase.Lobby; S.Pos = Hang; S.Yaw = 0;
        }
        /// <summary>Drops the ball into a biome at once. Only the tests use this.</summary>
        public void Skip(int biome, bool quiet = true) { S.Biome = (byte)biome; Enter(biome); S.Pos = W.Start; S.Vel = Vector3.zero; S.Depth = W.B.Floor; S.Done = 0; S.Foe = Foe.None; S.Snag = 0; if (quiet) threatCd = snagCd = leakCd = 9999; Go(Phase.Dive); }
        void Enter(int biome) { W = new WorldGen(seed, biome); zapAt = new float[W.Jellies.Count]; ventTurn = new int[W.Vents.Count]; for (int i = 0; i < ventTurn.Length; i++) ventTurn[i] = -1; }
        /// <summary>Where the ball hangs before the dive, from the crane on the ship's side.</summary>
        Vector3 Hang => new Vector3(W.Start.x, W.SurfaceY + HangHeight, W.Start.z);

        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();
        void Emit(Ev t, Vector3 pos = default, float a = 0, int b = 0, string s = null) => Events.Add(new GameEvent { Type = t, Pos = pos, A = a, B = b, S = s });
        void Say(string s) => Emit(Ev.Wrong, S.Pos, 0, 0, s);
        public static Vector3 Dir(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        static float To(float v, float target, float step) => Mathf.MoveTowards(v, target, step);
        public static float Bearing(Vector3 from, Vector3 to) { var d = to - from; return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f; }

        // who is where, and who is doing what
        bool Inside(int i) => !S.C[i].Out;
        /// <summary>Everybody who has to help is helping. Alone, one pair of hands is enough.</summary>
        bool Both(bool a, bool b) => Solo ? a || b : a && b;
        bool Used(int i) => act[i].Use && Inside(i);

        // ------------------------------------------------------------------ switches and buttons

        public void Command(Role role, Cmd c, int a = 0, string text = null)
        {
            if (S.Phase == Phase.Ended) return; int me = (int)role; var crew = S.C[me];
            if (c == Cmd.Chat) { if (string.IsNullOrWhiteSpace(text)) return; text = text.ToUpperInvariant(); Emit(Ev.Chat, default, 0, me, text.Length > 60 ? text.Substring(0, 60) : text); return; }
            if (c == Cmd.Slap) { Slap(me); return; }
            if (S.Phase == Phase.Lobby) { if (c == Cmd.Ready) { S.Ready ^= (byte)(1 << me); Emit(Ev.Ready, S.Pos, 0, me); } else if (c == Cmd.Lamp || c == Cmd.Cabin) Lights(role, c); return; }
            if (crew.Panic > 0) return; // hands shaking too hard to work anything
            switch (c)
            {
                case Cmd.Lamp: case Cmd.Cabin: case Cmd.Torch: Lights(role, c); break;
                case Cmd.Shock: if (role == Role.Pilot && !crew.Out) Shock(); break;
                case Cmd.Flare: if (role == Role.Engineer && !crew.Out) Flare(); break;
                case Cmd.Fuse: if (!crew.Out) PushFuse(a & 3, (a & 8) != 0); break;
                case Cmd.Key: Key(me, a); break;
                case Cmd.Punch: Punch(me, a); break;
            }
        }

        /// <summary>The number to send to put a fuse in or pull it out. It names the wanted state, so two people grabbing the same one do not undo each other.</summary>
        public static int FuseCode(Fuse f, bool on) => (int)f | (on ? 8 : 0);
        void PushFuse(int f, bool on)
        {
            if (S.HasFuse((Fuse)f) == on) return; S.Fuses = (byte)(on ? S.Fuses | 1 << f : S.Fuses & ~(1 << f)); Emit(Ev.Click); if (on && S.Load == SimState.SafeLoad + 1) Emit(Ev.Overload, S.Pos);
        }
        /// <summary>Two fuses run for ever. With three the box heats up, and after five seconds every one of them is out.</summary>
        void StepFuses(float dt)
        {
            if (S.Load <= SimState.SafeLoad) { S.Overload = To(S.Overload, 0, dt); return; }
            if ((S.Overload += dt) < OverloadTime) return; S.Overload = 0; S.Fuses = 0; S.Mistakes++; Emit(Ev.Trip, S.Pos);
        }

        void Lights(Role role, Cmd c)
        {
            var crew = S.Of(role); bool on;
            if (c == Cmd.Torch) on = crew.Torch = !crew.Torch; else if (role == Role.Pilot) on = S.Lamp = !S.Lamp; else on = S.Cabin = !S.Cabin;
            if (Solo) S.Lamp = S.Cabin = S.C[0].Torch = S.C[1].Torch = on; Emit(Ev.Click);
        }

        void Slap(int me)
        {
            int you = 1 - me; if (slapCd > 0 || S.C[me].Out || S.C[you].Out || S.Phase == Phase.Lobby && !S.Partner && !Solo) return; if (!SimState.Facing(In[me])) return;
            slapCd = .35f; S.Slaps++; Emit(Ev.Slap, S.Pos, R() < .5f ? -1 : 1, you); var c = S.C[you];
            if (c.Panic > 0) { c.Panic = 0; c.Sanity = Mathf.Max(c.Sanity, 40); Emit(Ev.Calmed, S.Pos, 0, you); } // slapped back to your senses
        }

        void Shock()
        {
            if (S.ShockCd > 0) return;
            if (S.Power < 5 || !S.ShockLive) { Say(!S.HasFuse(Fuse.Shock) ? "THE SHOCK FUSE IS NOT IN" : "NOT ENOUGH POWER"); S.ShockCd = .5f; return; }
            S.ShockCd = 3; if (S.Phase == Phase.Dive) S.Power = Mathf.Max(0, S.Power - ShockCost); Emit(Ev.Shock, S.Pos); FoeShocked();
            for (int i = 0; i < 2; i++) if (S.C[i].Out && (S.C[i].Pos - S.Pos).magnitude < 5) Hurt(i, 14);
        }

        /// <summary>The engineer's answer to the shock button: a burning, hissing light that things look at instead of you.</summary>
        void Flare()
        {
            if (S.FlareCd > 0) return; S.FlareCd = 13; S.FlareLife = 9; S.FlarePos = S.Pos + S.Rot * new Vector3(0, .6f, -3); Emit(Ev.Flare, S.FlarePos);
            if (S.Foe == Foe.Squid) Say("LIGHT ONLY MAKES IT CURIOUS");
        }

        void Key(int me, int d)
        {
            var c = S.C[me]; int job = W.Current(S); Emit(Ev.Click); if (c.Out || c.CodeOk || !S.AtSite || S.Phase != Phase.Dive || job < 0 || W.Sites[job].Kind != SiteKind.Relay) return;
            if (d < 0 || d > 9) { c.CodeLen = 0; c.CodeIn = 0; return; }
            c.CodeIn = c.CodeIn * 10 + d; c.CodeLen++; if (c.CodeLen < WorldGen.CodeLength) return;
            c.CodeOk = c.CodeIn == W.Code[me]; c.CodeLen = 0; c.CodeIn = 0;
            if (!c.CodeOk) { S.Mistakes++; Say("WRONG CODE. TRY AGAIN"); } else if (S.C[1 - me].CodeOk) Complete(job); else Emit(Ev.Click);
        }

        void Complete(int site)
        {
            if (S.IsDone(site)) return; S.Done |= (byte)(1 << site); S.Job = S.Heat = S.Jam = 0; S.Coolant = 1; Emit(Ev.TaskDone, S.Pos, S.JobsLeft, site); S.Air = Mathf.Min(100, S.Air + 14); Cheer(12);
            if (S.DoneCount == 1) { leakCd = Mathf.Min(leakCd, 14); if (S.Biome < 2) snagCd = R(16, 26); } // trouble always comes here first, once the basics are familiar
        }

        void End(EndReason r) { if (S.Phase == Phase.Ended) return; S.End = r; S.Phase = Phase.Ended; S.PhaseTime = 0; Emit(Ev.Ended, S.Pos, 0, (int)r); }
        void Go(Phase p) { S.Phase = p; S.PhaseTime = 0; Emit(Ev.PhaseChange, S.Pos, S.Biome, (int)p); }

        // ------------------------------------------------------------------ step

        public void Step()
        {
            if (S.Phase == Phase.Ended) return;
            const float dt = Dt; S.Time += dt; S.PhaseTime += dt; S.ShockCd = To(S.ShockCd, 0, dt * (1 + S.Wind)); S.Stun = To(S.Stun, 0, dt); S.Tune = To(S.Tune, 0, dt); S.FlareCd = To(S.FlareCd, 0, dt); impactCd -= dt; slapCd -= dt;
            for (int i = 0; i < 2; i++) act[i] = S.C[i].Panic > 0 ? In[i].Idle : In[i];
            switch (S.Phase)
            {
                case Phase.Lobby: StepLobby(); return;
                case Phase.Descent: StepDescent(dt); StepFlare(dt); break;
                case Phase.Dive: StepMotion(dt); StepWater(dt); for (int i = 0; i < 2 && S.Phase == Phase.Dive; i++) StepCrew(i, dt); if (S.Phase != Phase.Dive) return; StepJobs(dt); if (S.Phase != Phase.Dive) return; StepFlare(dt); StepDirector(dt); StepFoe(dt); break;
                case Phase.Bottom: StepBottom(dt); return;
            }
            if (S.Phase != Phase.Ended) { StepFuses(dt); StepLife(dt); } if (S.Phase != Phase.Ended) for (int i = 0; i < 2; i++) StepMind(i, dt);
        }

        void StepLobby()
        {
            // hanging from the crane in a storm, waiting for two people to say they are ready
            float t = S.Time; S.Pos = Hang + new Vector3(Mathf.Sin(t * .62f) * .55f, Mathf.Sin(t * .9f) * .16f, Mathf.Sin(t * .47f + 1) * .35f); S.Yaw = Mathf.Sin(t * .17f) * 9; S.Pitch = Mathf.Sin(t * .47f + 1.4f) * 3; S.Roll = -Mathf.Sin(t * .62f + .3f) * 4.5f; S.Depth = 0;
            if (!Solo && !S.Partner) { S.Ready &= 3; return; }
            if (S.Ready == 3 || Solo && S.Ready != 0) { S.Time = 0; depthFrom = 0; S.Ready = 3; Go(Phase.Descent); }
        }

        void StepDescent(float dt)
        {
            float t = S.PhaseTime, all = DescentTime(S.Biome), top = W.Start.y + WorldGen.Fall, y; bool crane = S.Biome == 0;
            if (crane && t < WinchTime) { float k = t / WinchTime; y = Mathf.Lerp(W.SurfaceY + HangHeight, W.SurfaceY - 4, k * k * (3 - 2 * k)); }
            else { float u = Mathf.Clamp01(crane ? (t - WinchTime) / (all - WinchTime) : t / all), e = 1 - (1 - u) * (1 - u) * (1 - .35f * u); if (crane) e = e * Mathf.Clamp01(u * 5 + .1f); y = Mathf.Lerp(crane ? W.SurfaceY - 4 : top, W.Start.y, e); }
            S.Vel = new Vector3(0, (y - S.Pos.y) / dt, 0); S.Pos = new Vector3(W.Start.x, y, W.Start.z); float gone = Mathf.Clamp01((top - y) / WorldGen.Fall); S.Depth = Mathf.Lerp(depthFrom, W.B.Floor, gone);
            S.YawVel = To(S.YawVel, (crane && t < WinchTime ? 0 : act[0].X * 30) + Mathf.Sin(S.Time * .21f) * 2f, dt * 25); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            S.Pitch = Mathf.Sin(S.Time * .7f) * 2f; S.Roll = Mathf.Sin(S.Time * .53f) * 2.5f; S.Speed = 0; if (t >= all) { S.Vel = Vector3.zero; threatCd = 20; intro = 0; Go(Phase.Dive); }
        }

        /// <summary>Through the hole in the floor: the next biome, or the very bottom.</summary>
        void Sink()
        {
            S.Plunge = 0; S.Done = 0; S.Snag = 0; S.FlareLife = 0; S.AtSite = S.InFrame = false; S.Foe = Foe.None; S.Danger = S.Ward = 0; S.Vel = Vector3.zero; S.YawVel = 0; next = -1; foreach (var c in S.C) { c.CodeOk = false; c.CodeLen = c.CodeIn = 0; }
            depthFrom = S.Depth; Emit(Ev.Drop, S.Pos, 0, S.Biome); if (S.Biome == SimState.Biomes - 1) { bottomFrom = S.Pos; Go(Phase.Bottom); return; }
            S.Biome++; Enter(S.Biome); S.Pos = W.Start + Vector3.up * WorldGen.Fall; S.Air = Mathf.Min(100, S.Air + 22); S.MaxHull = Mathf.Max(12, S.MaxHull - 4); S.Hull = Mathf.Min(S.MaxHull, S.Hull + 8); Emit(Ev.Settle, S.Pos); leakCd = 60; snagCd = 9999; Cheer(10); Go(Phase.Descent);
        }

        Vector3 bottomFrom;
        void StepBottom(float dt)
        {
            // nothing left to do but look
            float k = Mathf.Clamp01(S.PhaseTime / BottomTime); S.Pos = bottomFrom + Vector3.down * (130 * (1 - (1 - k) * (1 - k))); S.Depth = Mathf.Lerp(depthFrom, Biome_.Bottom, 1 - (1 - k) * (1 - k)); S.YawVel = To(S.YawVel, 0, dt * 10); S.Pitch = Mathf.Lerp(S.Pitch, 26, dt * .5f); S.Roll = Mathf.Sin(S.Time * .4f) * 2; if (k >= 1) End(EndReason.Bottom);
        }

        void StepMotion(float dt)
        {
            var p = Inside(0) ? act[0] : default; bool held = S.Snag > 0 || S.Is(Foe.Squid, Mode.Grip) || S.Is(Foe.Hands, Mode.Press); bool live = S.DriveLive && !held; float pace = S.AnyOut ? .35f : S.Is(Foe.Crab, Mode.Press) ? .5f : 1, push = pace * (.85f + .5f * S.Wind), th = live ? p.Z * push : 0, tu = live ? p.X * pace : 0, li = live ? p.Y * pace : 0;
            S.YawVel = To(S.YawVel, tu * 38f, dt * (Mathf.Abs(tu) > .05f ? 44f : 34f)); S.Yaw = Mathf.Repeat(S.Yaw + S.YawVel * dt, 360);
            var fwd = Dir(S.Yaw); var acc = fwd * (th * (th < 0 ? 1.9f : 3.2f)) + Vector3.up * (li * 2f);
            // the ball floats itself off the bottom, so W, A and D are enough to get around
            float ground = W.Height(S.Pos.x, S.Pos.z); for (int i = 0; i < 4; i++) { var o = Dir(i * 90) * 3.6f; ground = Mathf.Max(ground, W.Height(S.Pos.x + o.x, S.Pos.z + o.z) - 1); } float alt = S.Pos.y - ground; if (li > -.05f && alt < 5) acc.y += (5 - alt) * .9f; if (S.Is(Foe.Hands, Mode.Press)) acc.y = alt > 4 ? -1.4f : 0;
            var drift = S.AnyOut || S.AtSite || held ? Vector3.zero : new Vector3(Mathf.Sin(S.Time * .031f + 1), 0, Mathf.Cos(S.Time * .023f)) * .2f;
            S.Vel += acc * dt; S.Vel -= (S.Vel - drift) * (.52f * dt); S.Vel.y -= S.Vel.y * .4f * dt; if (held) S.Vel *= 1 - 3 * dt;
            S.Pos += S.Vel * dt; S.Speed = Vector3.Dot(S.Vel, fwd); S.Depth = W.B.Floor - (S.Pos.y - W.Start.y);

            float lim = WorldGen.Half - 8; S.Pos.x = Mathf.Clamp(S.Pos.x, -lim, lim); S.Pos.z = Mathf.Clamp(S.Pos.z, -lim, lim); S.Pos.y = Mathf.Clamp(S.Pos.y, -36, WorldGen.RimY + 30);
            var n = W.Normal(S.Pos.x, S.Pos.z); float pen = W.Height(S.Pos.x, S.Pos.z) + Radius / Mathf.Max(.35f, n.y) - S.Pos.y;
            if (pen > 0) { S.Pos += n * (pen * n.y); Impact(n); }
            foreach (var s in W.Sites)
            {
                if (s.Kind == SiteKind.BlackBox || s.Kind == SiteKind.Drop) continue; var d = Flat(S.Pos - s.Pos); float r = (s.Kind == SiteKind.Relay ? 3.4f : 1.6f) + Radius;
                if (d.magnitude < r && S.Pos.y < s.Pos.y + 9f && d.sqrMagnitude > .001f) { var nn = new Vector3(d.x, 0, d.y).normalized; S.Pos += nn * (r - d.magnitude); Impact(nn); }
            }
            foreach (var q in W.Posts) { var d = Flat(S.Pos - q.Pos); float r = q.R + Radius; if (S.Pos.y < q.Pos.y + Radius * .5f && d.sqrMagnitude < r * r && d.sqrMagnitude > .001f) { var nn = new Vector3(d.x, 0, d.y).normalized; S.Pos += nn * (r - d.magnitude); Impact(nn); } }
            S.Pitch = Mathf.Lerp(S.Pitch, -S.Vel.y * 3.2f + th * 3f + Mathf.Sin(S.Time * .6f), dt * 1.6f); S.Roll = Mathf.Lerp(S.Roll, -S.YawVel * .25f + Mathf.Sin(S.Time * .47f) * 1.4f + (held ? Mathf.Sin(S.Time * 3) * 3 : 0), dt * 1.6f);

            // the motor: the engineer winds it up, and it has to rest before it burns out
            // winding it also charges the shock twice as fast
            bool wind = Inside(1) && act[1].Z > .5f && (S.DriveLive || S.ShockLive); S.Wind = To(S.Wind, wind ? 1 : 0, dt / (wind ? 3.5f : 8)); if (!S.Is(Foe.Hands, Mode.Press)) S.WindHeat = To(S.WindHeat, wind ? 1 : 0, dt / (wind ? 11 : 5));
            if (S.WindHeat >= 1) { S.WindHeat = .35f; S.Wind = 0; S.Mistakes++; Blow(Fuse.Drive); Say("THE MOTOR BURNT OUT. PUT ITS FUSE BACK"); }
        }

        void Impact(Vector3 n)
        {
            float into = -Vector3.Dot(S.Vel, n); if (into <= 0) return; S.Vel += n * (into * 1.2f); if (into < 1.7f || impactCd > 0) return;
            impactCd = 1; Damage((into - 1.3f) * 1.9f * Hard); Emit(Ev.Collide, S.Pos, into); if (S.DoneCount > 0 && R() < .06f * into * Hard) Leak();
        }

        /// <summary>Half of every hit never comes back, whatever you weld afterwards.</summary>
        void Damage(float d, float lasting = .5f) { S.Hull -= d; S.MaxHull = Mathf.Max(5, S.MaxHull - d * lasting); }

        void Leak()
        {
            int start = rng.Next(SimState.LeakCount), at = -1; if (R() < .5f) for (int k = 0; k < SimState.LeakCount; k++) { int i = (start + k) % SimState.LeakCount; if (S.Leaks[i] <= 0 && S.Scars[i] > 0) { at = i; break; } } // an old seam goes first
            for (int k = 0; k < SimState.LeakCount && at < 0; k++) { int i = (start + k) % SimState.LeakCount; if (S.Leaks[i] <= 0) at = i; } if (at < 0) return;
            S.Leaks[at] = 1; Damage(1.5f + S.Scars[at], 1); Emit(Ev.LeakBurst, S.LeakPos(at), S.Scars[at], at);
        }
        void Blow(Fuse f) { if (!S.HasFuse(f)) return; S.Fuses &= (byte)~(1 << (int)f); Emit(Ev.FuseBlown, S.Pos, 0, (int)f); }

        // ------------------------------------------------------------------ what the water itself does to you

        void StepWater(float dt)
        {
            float t = S.Time;
            for (int k = 0; k < zapAt.Length; k++)
            {
                if (t < zapAt[k]) continue; var j = W.Jellies[k]; if (Mathf.Abs(j.Home.x - S.Pos.x) > 24 || Mathf.Abs(j.Home.z - S.Pos.z) > 24) continue; var at = j.At(t);
                if (S.Stun <= 0 && j.Touches(S.Pos, Radius, t)) Zap(k, at, j.Size);
                for (int i = 0; i < 2; i++) if (S.C[i].Out && t >= zapAt[k] && j.Touches(S.C[i].Pos, .4f, t)) { zapAt[k] = t + 6; Hurt(i, 5 + j.Size * 5); S.C[i].Vel += (S.C[i].Pos - at).normalized * 4; Emit(Ev.Zap, at, j.Size, k); }
            }
            for (int k = 0; k < ventTurn.Length; k++)
            {
                var v = W.Vents[k]; float f = v.Force(t); if (f <= 0) continue; int turn = v.Turn(t);
                if (v.Holds(S.Pos, Radius))
                {
                    S.Vel += (Vector3.up * 11 + new Vector3(S.Pos.x - v.Pos.x, 0, S.Pos.z - v.Pos.z).normalized * 3) * (f * dt); S.YawVel += Mathf.Sin(t * 9) * 90 * dt;
                    if (ventTurn[k] != turn) { ventTurn[k] = turn; Damage(4 * Mathf.Lerp(1, Hard, .6f)); Unnerve(0, 4); Unnerve(1, 4); Emit(Ev.VentHit, v.Pos, v.Size, k); if (R() < .25f * Hard) Leak(); }
                }
                for (int i = 0; i < 2; i++) if (S.C[i].Out && t > ventHurt[i] && v.Holds(S.C[i].Pos, .4f)) { ventHurt[i] = t + 4; Hurt(i, 16); S.C[i].Vel += Vector3.up * 5; }
            }
        }

        /// <summary>A jellyfish against the steel: everything electric goes dead for a moment. The big ones throw a fuse as well.</summary>
        void Zap(int k, Vector3 at, float size)
        {
            zapAt[k] = S.Time + 7; S.Stun = .7f + size * .6f; Damage((.8f + size * 1.1f) * Mathf.Lerp(1, Hard, .5f), .4f); S.Vel = S.Vel * .4f + (S.Pos - at).normalized * 1.4f; Unnerve(0, 2 + size); Unnerve(1, 2 + size); Emit(Ev.Zap, at, size, k);
            if (size > 1.5f && R() < .5f) Blow((Fuse)rng.Next(SimState.FuseCount));
        }

        void StepLife(float dt)
        {
            int pumps = 0; for (int i = 0; i < 2; i++) if (act[i].Pump && Inside(i) && S.Current) pumps++; if (S.Hull > S.MaxHull) S.Hull = S.MaxHull;
            if (S.Phase == Phase.Dive)
            {
                var p = Inside(0) ? act[0] : default; float use = (S.LampLit ? .2f : 0) + (S.CabinLit ? .06f : 0) + (S.DriveLive ? .28f * Mathf.Max(Mathf.Abs(p.Z), Mathf.Abs(p.X) * .4f, Mathf.Abs(p.Y) * .5f) : 0) + (drilling ? .3f : 0) + pumps * .15f;
                S.Power = Mathf.Clamp(S.Power + (1.0f + S.Wind * .6f - use) * dt, 0, 100); S.Air -= .085f * Hard * (S.Biome == 1 ? 1.12f : 1) * dt; // it is hard to breathe in the heat
            }
            else S.Power = Mathf.Min(100, S.Power + dt * 3);
            if (S.Air <= 0) { S.Air = 0; End(EndReason.Suffocated); return; }
            int leaks = S.LeakTotal; float seep = S.Phase == Phase.Dive ? Mathf.Max(0, 82 - S.MaxHull) * .0055f * Hard : 0; // a worn hull weeps at every seam
            S.Water = Mathf.Clamp(S.Water + (leaks * .7f * Hard + seep - pumps * 2.6f - (leaks == 0 && seep <= 0 ? .1f : 0)) * dt, 0, 100);
            if (S.Water > 65 && R() < dt * .04f) Blow((Fuse)rng.Next(SimState.FuseCount)); if (S.Water >= 100) { End(EndReason.Flooded); return; }
            if (S.Phase == Phase.Dive)
            {
                if ((groanCd -= dt) <= 0) { groanCd = R(14, 34); Emit(Ev.Groan, S.Pos, S.Biome); }
                bool calm = S.Foe == Foe.None && !S.AnyOut && S.Snag <= 0; if (leaks == 0 && calm && (leakCd -= dt) <= 0) { leakCd = R(100, 150) / Hard * Mathf.Lerp(.6f, 1, S.MaxHull / 100); Leak(); }
                // old nets and cables: the ball is stuck fast until someone swims under it with the torch
                else if (calm && leaks == 0 && !S.AtSite && S.Vel.magnitude > 2 && (snagCd -= dt) <= 0) { snagCd = 9999; S.Snag = 1; S.Vel *= .1f; threatCd = Mathf.Max(threatCd, 14); Emit(Ev.Snagged, S.UnderPos); }
            }
            if (S.Hull <= 0) { S.Hull = 0; End(EndReason.Imploded); }
        }

        // ------------------------------------------------------------------ nerves

        void Cheer(float a) { foreach (var c in S.C) c.Sanity = Mathf.Min(100, c.Sanity + a); }
        void Unnerve(int i, float a) { var c = S.C[i]; if (c.Panic <= 0) c.Sanity = Mathf.Max(0, c.Sanity - a * Mathf.Lerp(1, Hard, .5f)); }

        void StepMind(int i, float dt)
        {
            var c = S.C[i]; var o = S.C[1 - i]; bool together = Inside(i) && !o.Out, looking = together && S.CabinLit && SimState.Facing(In[i]), met = looking && (Solo || SimState.Facing(In[1 - i]));
            if (c.Panic > 0) { if ((c.Panic -= dt) <= 0) { c.Panic = 0; c.Sanity = 35; Emit(Ev.Calmed, S.Pos, 0, i); } return; }
            // the music box between the seats: wind it, and for a while it sounds like home
            if (Inside(i) && act[i].Music) S.Tune = Mathf.Min(TuneTime, S.Tune + dt * 5); if (S.Tune > 0 && Inside(i)) c.Sanity = Mathf.Min(100, c.Sanity + dt * (S.Foe == Foe.None || S.Mode == Mode.Leave ? 3.2f : 1));
            if (S.Phase == Phase.Descent) { c.Sanity = Mathf.Min(100, c.Sanity + dt * (looking ? 4 : .7f)); return; }
            float fall = .20f + S.Biome * .09f; if (!c.Out && !S.CabinLit) fall += .3f; if (c.Out) fall += .35f; else if (!together) fall += .25f; if (S.Water > 50) fall += .2f; if (S.Foe != Foe.None && S.Mode != Mode.Leave) fall += S.Mode == Mode.Stalk ? .25f : .7f;
            c.Sanity = Mathf.Clamp(c.Sanity + (looking ? met ? 6.5f : 2.5f : -fall * Hard) * dt, 0, 100);
            if (c.Sanity <= 0) { c.Panic = Solo ? 5 : 10; Emit(Ev.Panic, S.Pos, 0, i); S.Scares++; Emit(Ev.Scare, S.Pos, 0, (int)Foe.None | 1 << (8 + i)); }
        }

        // ------------------------------------------------------------------ outside

        /// <summary>Shared by the host and by the swimmer's own machine, which runs it ahead so swimming feels immediate.</summary>
        public static void MoveDiver(ref Vector3 pos, ref Vector3 vel, in SeatInput o, SimState s, int who, WorldGen w, bool reel, float dt)
        {
            var c = s.C[who]; var want = Vector3.zero; bool awake = c.Awake && c.Panic <= 0, stuck = c.Caught || s.Is(Foe.Suit, Mode.Grip) && s.FoeN == who; if (awake) want = Vector3.ClampMagnitude(o.Look * new Vector3(o.X, 0, o.Z) + Vector3.up * o.Y, 1) * (stuck ? .25f : 3.2f);
            vel = Vector3.Lerp(vel, want + (c.Awake ? Vector3.zero : Vector3.down * .4f), dt * 2.6f); if (reel && !c.Caught) vel = Vector3.Lerp(vel, (s.HatchPos - pos).normalized * 5.5f, dt * 6); pos += vel * dt;
            var d = pos - s.Pos; const float skin = Radius + .5f; if (d.magnitude < skin) { var n = d.sqrMagnitude > .01f ? d.normalized : Vector3.up; pos = s.Pos + n * skin; vel -= n * Mathf.Min(0, Vector3.Dot(vel, n)); }
            float g = w.Height(pos.x, pos.z) + 1.1f; if (pos.y < g) { pos.y = g; if (vel.y < 0) vel.y = 0; }
            foreach (var q in w.Posts) { var v = Flat(pos - q.Pos); float r = q.R + .45f; if (pos.y < q.Pos.y && v.sqrMagnitude < r * r && v.sqrMagnitude > .001f) { var o2 = v.normalized * (r - v.magnitude); pos.x += o2.x; pos.z += o2.y; } }
            d = pos - s.Pos; if (d.magnitude > Hose) { var n = d.normalized; pos = s.Pos + n * Hose; vel -= n * Mathf.Max(0, Vector3.Dot(vel, n)); }
        }

        void Hurt(int i, float air) { var c = S.C[i]; if (!c.Out || !c.Awake) return; c.Air = Mathf.Max(0, c.Air - air * Mathf.Lerp(1, Hard, .5f)); Unnerve(i, 10); Emit(Ev.CrewHurt, c.Pos, air, i); }
        void Catch(int i) { var c = S.C[i]; if (c.Caught || !c.Out) return; c.Caught = true; c.Free = 0; Emit(Ev.Caught, c.Pos, 0, i); }
        void Untangle(int i) { var c = S.C[i]; c.Caught = false; c.Free = 0; Emit(Ev.Freed, c.Pos, 0, i); }

        void StepCrew(int i, float dt)
        {
            var c = S.C[i]; var o = act[i]; int mate = 1 - i; var m = S.C[mate]; c.Welding = false;
            if (!c.Out)
            {
                bool open = o.Hatch && !S.HatchBlocked && c.Panic <= 0; c.Hatch = Mathf.Clamp01(c.Hatch + (open ? dt / 1.6f : -dt * 2)); if (c.Hatch < 1) return;
                c.Out = true; c.Caught = false; c.Hatch = 0; c.Air = 100; c.Pos = S.HatchPos; c.Vel = Vector3.zero; down[i] = 0; S.Dives++; Emit(Ev.HatchOpen, S.HatchPos, 0, i); return;
            }
            bool reeled = act[mate].Reel && !m.Out; MoveDiver(ref c.Pos, ref c.Vel, o, S, i, W, reeled, dt); bool awake = c.Awake && c.Panic <= 0;
            if (c.Awake) { c.Air -= 1.0f * Mathf.Lerp(1, Hard, .5f) * dt; if (c.Air <= 0) { c.Air = 0; Emit(Ev.CrewDown, c.Pos, 0, i); } }
            else if ((down[i] += dt) > OutCold) { End(EndReason.CrewLost); return; }
            if (c.Caught) { if (awake && o.Use) c.Free += dt / 14; if (c.Free >= 1) Untangle(i); } // alone it takes most of your air

            if (awake && o.Weld) { c.Welding = true; Torch(i, o, dt); }
            int job = W.Current(S); if (awake && o.Use && !c.Caught && job >= 0 && W.Sites[job].Kind == SiteKind.BlackBox && (W.Sites[job].Pos - c.Pos).magnitude < 2.8f) { Complete(job); if (!Solo && (!caughtOnce || R() < .5f)) { caughtOnce = true; Catch(i); } }

            float home = (S.HatchPos - c.Pos).magnitude; if (!c.Caught && (home < 1.4f && reeled || home < 2 && o.Use && awake) && !S.HatchBlocked) { c.Out = false; c.Air = 100; c.Hatch = 0; if (S.Is(Foe.Suit, Mode.Grip) && S.FoeN == i) FoeGo(Mode.Leave); Emit(Ev.HatchShut, S.HatchPos, 0, i); return; }
            if ((mimicCd -= dt) <= 0) { mimicCd = R(24, 45); Emit(Ev.Mimic, default, R(), mate); } // borrowed voices, only ever on the radio
        }

        /// <summary>One tool for everything out there: it welds cracks, cuts nets, burns fingers and frees your partner.</summary>
        void Torch(int i, in SeatInput o, float dt)
        {
            var c = S.C[i]; var look = o.Look * Vector3.forward; var at = c.Pos; float bd = WeldReach; int best = -1; // 0-5 leaks, 6 net, 7 partner, 8 hands, 9 suit
            void Try(int id, Vector3 p, float reach = WeldReach, float cone = 40) { var to = p - at; float d = to.magnitude; if (d < reach && d < bd + (reach - WeldReach) && Vector3.Angle(look, to) < cone) { bd = d; best = id; } }
            for (int k = 0; k < SimState.LeakCount; k++) if (S.Leaks[k] > 0) Try(k, S.LeakPos(k)); if (S.Snag > 0) Try(6, S.UnderPos); if (S.Is(Foe.Hands, Mode.Press)) Try(8, S.UnderPos); if (S.C[1 - i].Out && S.C[1 - i].Caught) Try(7, S.C[1 - i].Pos, 3.4f, 50);
            if (S.Foe == Foe.Suit) { if (S.Mode == Mode.Grip && S.FoeN == i) best = 9; else if (S.Mode == Mode.Stalk || S.Mode == Mode.Grip) Try(9, S.FoePos + Vector3.up, 3.4f, 50); }
            if (best < 0) return;
            if (best < 6) { S.Leaks[best] -= dt / (WeldTime * (1 + .2f * Mathf.Min(4, S.Scars[best]))); if (S.Leaks[best] <= 0) { S.Leaks[best] = 0; if (S.Scars[best] < 250) S.Scars[best]++; S.Hull = Mathf.Min(S.MaxHull, S.Hull + 3); Emit(Ev.LeakSealed, S.LeakPos(best), 0, best); } }
            else if (best == 6) { S.Snag -= dt / 5; if (S.Snag <= 0) { S.Snag = 0; Emit(Ev.SnagCut, S.UnderPos); } }
            else if (best == 7) { var m = S.C[1 - i]; m.Free += dt / 2.5f; if (m.Free >= 1) Untangle(1 - i); }
            else if (best == 8) BurnHands(i, dt); else if ((burn += dt) > 1.4f) FoeGo(Mode.Leave);
        }

        // ------------------------------------------------------------------ jobs

        bool drilling;
        void StepJobs(float dt)
        {
            drilling = false; S.AtSite = false; S.InFrame = false; S.Jam = To(S.Jam, 0, dt); S.Coolant = Mathf.Min(1, S.Coolant + dt / 8); int job = W.Current(S); if (job < 0) return;
            var s = W.Sites[job]; var d = s.Pos - S.Pos; float flat = Flat(d).magnitude; S.AtSite = flat < WorldGen.Reach(s.Kind) && (s.Kind == SiteKind.Drop || Mathf.Abs(d.y) < 18); bool quiet = S.Vel.magnitude < 1.8f;
            switch (s.Kind)
            {
                case SiteKind.Drop:
                {
                    // both pull the lever, and the floor goes away
                    bool go = S.AtSite && !S.AnyOut && S.Snag <= 0 && !S.Is(Foe.Hands, Mode.Press) && Both(act[0].Use, act[1].Use); S.Plunge = Mathf.Clamp01(S.Plunge + (go ? dt / 2 : -dt)); if (S.Plunge >= 1) Sink(); break;
                }
                case SiteKind.Specimen:
                {
                    // the front seat keeps it in the window, the rear seat holds the shutter open. The current pushes the ball about
                    float off = Vector2.Angle(Flat(Dir(S.Yaw)), Flat(d)); S.InFrame = S.AtSite && off < 15; if (S.AtSite && !Solo) S.YawVel += Mathf.Sin(S.Time * .8f) * 16 * dt; bool snap = S.InFrame && (Solo ? Used(0) || Used(1) : Used(1));
                    S.Job = Mathf.Clamp01(S.Job + (snap ? dt / 8 : S.InFrame ? 0 : -dt / 16)); if (S.Job < 1) break; S.PhotoId++; S.PhotoOmen = rng.Next(1, 4); Emit(Ev.Photo, S.Pos, S.Yaw, S.PhotoId); Complete(job); break;
                }
                case SiteKind.Core:
                {
                    // the rear seat drills, the front seat cools it. Coolant runs out, so it takes a rhythm
                    bool can = S.AtSite && quiet && S.Jam <= 0 && S.Power > 0; drilling = can && (Solo ? Used(0) || Used(1) : Used(1)); bool cool = S.AtSite && !Solo && Used(0) && S.Coolant > .02f;
                    if (cool) { S.Coolant = Mathf.Max(0, S.Coolant - dt / 3.2f); S.Heat = To(S.Heat, 0, dt / 2.6f); } if (!drilling) { S.Heat = To(S.Heat, 0, dt / (Solo ? 3.2f : 7)); break; }
                    S.Job += dt / 18; S.Heat += dt / 5.5f; if (S.Heat >= 1) { S.Heat = .5f; S.Jam = 5; S.Mistakes++; Emit(Ev.DrillJam, S.Pos); } if (S.Job >= 1) Complete(job); break;
                }
            }
        }

        void StepFlare(float dt)
        {
            if (S.FlareLife <= 0) return; S.FlareLife = Mathf.Max(0, S.FlareLife - dt); float g = W.Height(S.FlarePos.x, S.FlarePos.z) + .3f; S.FlarePos += (S.Rot * Vector3.back * .8f + Vector3.down * .7f) * dt; if (S.FlarePos.y < g) S.FlarePos.y = g;
        }
    }
}
