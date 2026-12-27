using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// The nine things that come for you, three in each biome. Every one has a different answer:
    ///   SHARK      the pilot shocks the hull, but only when it is close, and only the engineer sees how close
    ///   SUIT       cannot move in light (lamp in front, flare behind); at the hatch, hold it shut and shake it off
    ///   LAMPREYS   stuck to both windows: everybody punches their own glass
    ///   SQUID      every light off, hands off
    ///   LISTENER   blind: no motor, no pump, no talking. A flare draws it away
    ///   CRAB       both pull the steam valve at the same time
    ///   ANGLER     its light bends the pilot's arrow. The sonar knows better: turn away
    ///   PASSENGER  a third person in the ball. Turn round and look at each other until it is gone
    ///   HANDS      hold the ball down. One swims under and burns them, the other pulls up
    /// Failing one costs hull, air or nerves, and it lets you know with its face.
    /// </summary>
    public sealed partial class Sim
    {
        float threatCd = 20, foeT, burn, wait, strikeCd, stepCd; int intro, next = -1, last = -1, strikes, hits; bool struck;

        void FoeGo(Mode m)
        {
            S.Mode = m; foeT = 0; burn = 0; if (m == Mode.Leave) { Emit(Ev.FoeLeave, S.FoePos, struck ? 1 : 0, (int)S.Foe); if (!struck) Cheer(9); }
            else if (m == Mode.Press) Emit(Ev.FoePress, S.FoePos, 0, (int)S.Foe); else if (m == Mode.Grip) Emit(Ev.FoeGrip, S.FoePos, 0, (int)S.Foe);
        }
        void Gone() { S.Foe = Foe.None; S.Danger = S.Ward = 0; S.FoeLit = false; threatCd = R(20, 32) / Mathf.Lerp(1, Hard, .6f); }

        /// <summary>It got you. Everyone in the mask sees it up close. They grow bolder: every hit costs more than the one before.</summary>
        void Strike(float hull, bool leak, float nerves = 20, int who = 3)
        {
            struck = true; S.Hull -= hull * Mathf.Lerp(1, Hard, .6f) * (1 + .22f * hits++); if (leak) Leak(); S.Scares++; Emit(Ev.Scare, S.FoePos, hull, (int)S.Foe | who << 8); for (int i = 0; i < 2; i++) if ((who >> i & 1) == 1) Unnerve(i, nerves);
        }

        // ------------------------------------------------------------------ who comes next

        /// <summary>One visitor at a time. Each biome introduces its three in turn, after that nobody knows.</summary>
        void StepDirector(float dt)
        {
            if (S.Foe != Foe.None || S.Snag > 0 || S.Plunge > 0 || S.PhaseTime < 14) return; if ((threatCd -= dt) > 0) return;
            if (next < 0) { next = intro < 3 ? intro : (last + 1 + rng.Next(2)) % 3; wait = 0; }
            var f = (Foe)(1 + S.Biome * 3 + next); wait += dt; if (!CanCome(f)) { if (wait > 25 && intro >= 3) next = -1; else if (wait > 25) { next = (next + 1) % 3; wait = 0; } return; }
            if (!Come(f)) return; last = next; next = -1; intro++; S.Faced++;
        }

        bool CanCome(Foe f)
        {
            int job = W.Current(S); switch (f)
            {
                case Foe.Suit: return S.Vel.magnitude < 1.6f; // it walks, so it only bothers with a ball that has stopped
                case Foe.Lamprey: case Foe.Crab: case Foe.Passenger: return !S.AnyOut && S.LeakTotal < 2;
                case Foe.Angler: return !S.AnyOut && job >= 0 && Flat(W.Sites[job].Pos - S.Pos).magnitude > 50;
                case Foe.Hands: return !S.AnyOut && S.Pos.y - W.Height(S.Pos.x, S.Pos.z) < 12 && Flat(S.Pos).magnitude > .1f && (Flat(S.Pos) - W.Abyss).magnitude > 24;
                default: return true;
            }
        }

        /// <summary>Also used by the tests, to meet one of them on purpose.</summary>
        public bool Come(Foe f)
        {
            S.Foe = f; S.Mode = Mode.Stalk; foeT = burn = 0; S.Danger = S.Ward = 0; S.FoeLit = false; S.FoeN = 0; strikes = 0; struck = false; strikeCd = 0; S.FoeDir = Dir(R(0, 360));
            switch (f)
            {
                case Foe.Shark: circle = R(0, 6.28f); circleFor = R(7, 11); S.FoeN = 1 + (S.Faced >= 6 ? 1 : 0) + (Hard > 1.2f ? 1 : 0); S.FoePos = SharkAt(60); break;
                case Foe.Suit: if (!PlaceSuit()) { S.Foe = Foe.None; return false; } break;
                case Foe.Lamprey: S.FoePos = S.Pos + S.Rot * new Vector3(6, 2, 22); break;
                case Foe.Squid: { var a = Dir(S.Yaw + R(-50, 50)); S.FoePos = S.Pos + a * 78 + Vector3.up * 12; S.FoeDir = -a; break; }
                case Foe.Listener: circle = R(0, 6.28f); S.FoePos = S.Pos + new Vector3(Mathf.Cos(circle), .1f, Mathf.Sin(circle)) * 46; break;
                case Foe.Crab: S.FoePos = S.Pos + Vector3.up * 26 + S.Rot * new Vector3(1, 0, 4); break;
                case Foe.Angler: S.FoePos = LurePlace(); break;
                case Foe.Passenger: S.FoePos = S.Pos; break;
                case Foe.Hands: S.FoePos = S.UnderPos + Vector3.down * 6; break;
            }
            Emit(Ev.FoeSeen, S.FoePos, 0, (int)f); return true;
        }

        void StepFoe(float dt)
        {
            if (S.Foe == Foe.None) return; foeT += dt;
            switch (S.Foe)
            {
                case Foe.Shark: Shark(dt); break; case Foe.Suit: Suit(dt); break; case Foe.Lamprey: Lampreys(dt); break; case Foe.Squid: Squid(dt); break; case Foe.Listener: Listener(dt); break;
                case Foe.Crab: Crab(dt); break; case Foe.Angler: Angler(dt); break; case Foe.Passenger: Passenger(dt); break; case Foe.Hands: Hands(dt); break;
            }
        }

        /// <summary>What the shock button does to whoever is there. It is only ever the right answer for two of them.</summary>
        void FoeShocked()
        {
            switch (S.Foe)
            {
                case Foe.Shark: if (S.Mode != Mode.Press) break; if (S.FoeRange < ShockRange) { S.FoeN--; Emit(Ev.FoeHurt, S.FoePos, S.FoeN, (int)Foe.Shark); if (S.FoeN <= 0) FoeGo(Mode.Leave); else PickRush(); } else Say("TOO EARLY! LET IT GET CLOSER"); break;
                case Foe.Squid: if (S.Mode == Mode.Press) FoeGo(Mode.Grip); else if (S.Mode == Mode.Grip) { S.Hull -= 4 * Hard; S.Ward = 0; Say("IT SQUEEZES HARDER"); } break;
                case Foe.Listener: if (S.Mode == Mode.Press) { S.Danger += .45f; Say("IT HEARD THAT"); } break;
                case Foe.Angler: if (S.FoeRange < ShockRange) { Emit(Ev.FoeHurt, S.FoePos, 0, (int)Foe.Angler); FoeGo(Mode.Leave); } break;
                case Foe.Lamprey: Say("THEY LIKE IT"); break; case Foe.Crab: Say("ITS SHELL IS TOO THICK"); break;
            }
        }

        void Punch(int me, int which)
        {
            if (!S.Is(Foe.Lamprey, Mode.Press) || which < me * 3 || which >= me * 3 + 3 || S.C[me].Out) return; int left = SimState.TeethLeft(S.FoeN, which); if (left == 0) return;
            S.FoeN -= 1 << (which * 2); Emit(Ev.Punch, S.Pos, left - 1, which); if (S.FoeN == 0) FoeGo(Mode.Leave);
        }

        // ------------------------------------------------------------------ 1. the shark: let it come, then burn it

        float circle, circleFor; Vector3 rushFrom;
        Vector3 SharkAt(float r) => S.Pos + new Vector3(Mathf.Cos(circle) * r, 7, Mathf.Sin(circle) * r);

        void MoveFoe(Vector3 target, float speed, float turn, float dt)
        {
            var want = target - S.FoePos; if (want.sqrMagnitude > .01f) S.FoeDir = Vector3.RotateTowards(S.FoeDir, want.normalized, turn * dt, 1f).normalized; S.FoePos += S.FoeDir * (speed * dt);
            float g = W.Height(S.FoePos.x, S.FoePos.z) + 3f; if (S.FoePos.y < g) S.FoePos.y = Mathf.Lerp(S.FoePos.y, g, dt * 6);
        }
        /// <summary>Lines up along the canyon, so it comes out of open water and not out of a wall.</summary>
        void PickRush()
        {
            float best = 1e9f; for (int i = 0; i < 12; i++) { float a = R(0, 360), h = R(0, 12); for (int k = 1; k <= 5; k++) { var p = S.Pos + Dir(a) * (k * 10); h = Mathf.Max(h, W.Height(p.x, p.z) - S.Pos.y + R(0, 8)); } if (h < best) { best = h; rushFrom = Dir(a) * 62 + Vector3.up * 5; } }
            FoeGo(Mode.Turn);
        }
        int Prey() { int b = -1; float bd = 1e9f; for (int i = 0; i < 2; i++) { var c = S.C[i]; if (!c.Out || !c.Awake || (c.Pos - S.HatchPos).magnitude < 2.2f) continue; float d = (c.Pos - S.FoePos).magnitude; if (d < bd) { bd = d; b = i; } } return b; }

        void Shark(float dt)
        {
            int prey = Prey(); var target = prey >= 0 ? S.C[prey].Pos : S.Pos;
            switch (S.Mode)
            {
                case Mode.Stalk: circle += dt * .34f; MoveFoe(SharkAt(Mathf.Lerp(46, 30, foeT / 10)), 14, 2.2f, dt); if (foeT > circleFor) PickRush(); break;
                case Mode.Turn: MoveFoe(S.Pos + rushFrom, 25, 3.2f, dt); if ((S.Pos + rushFrom - S.FoePos).magnitude < 7 || foeT > 5) { S.FoePos = S.Pos + rushFrom; S.FoeDir = -rushFrom.normalized; FoeGo(Mode.Press); } break;
                case Mode.Press:
                    MoveFoe(target, 11.5f * Mathf.Lerp(1, Hard, .5f), 2.4f, dt); float d = (target - S.FoePos).magnitude; S.Danger = Mathf.Clamp01(1 - d / 62);
                    if (prey >= 0 && d < 2.2f) { Hurt(prey, 42); S.C[prey].Vel += S.FoeDir * 7; Strike(0, false, 20, 1 << prey); FoeGo(Mode.Leave); }
                    else if (prey < 0 && d < 3.4f)
                    {
                        Strike(14, true); if (R() < .4f * Hard) Leak(); S.YawVel = R(90, 190) * (R() < .5f ? -1 : 1); S.Vel += S.FoeDir * 4.5f; if (R() < .75f) Blow((Fuse)rng.Next(2)); if (R() < .2f * Hard) Blow(Fuse.Shock); FoeGo(Mode.Leave);
                    }
                    else if (foeT > 12) FoeGo(Mode.Leave); break;
                case Mode.Leave: MoveFoe(S.FoePos + (S.FoePos - S.Pos).normalized * 40 + Vector3.up * 12, 19, 2.4f, dt); if (foeT > 5) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 2. the suit: it walks when nothing shines on it

        bool PlaceSuit()
        {
            for (int i = 0; i < 24; i++)
            {
                var p = S.Pos + Dir(S.Yaw + 180 + R(-100, 100)) * R(24, 34); float h = W.Height(p.x, p.z); if (h > S.Pos.y + 1 || h < S.Pos.y - 26) continue;
                S.FoePos = new Vector3(p.x, h, p.z); lit = 0; return true;
            }
            return false;
        }
        float lit;

        void Suit(float dt)
        {
            int prey = Prey();
            switch (S.Mode)
            {
                case Mode.Stalk:
                {
                    var target = prey >= 0 ? S.C[prey].Pos : S.HatchPos; var to = target - S.FoePos; float dist = to.magnitude, flat = Flat(to).magnitude; if (dist > 58) { Gone(); threatCd = 10; return; }
                    var from = S.FoePos + Vector3.up - S.Pos; bool l = S.LampLit && from.magnitude < 34 && Vector2.Angle(Flat(Dir(S.Yaw)), Flat(from)) < 27 || S.FlareLit && (S.FlarePos - S.FoePos).magnitude < 20; for (int i = 0; i < 2; i++) if (S.C[i].TorchLit && dist < 20 && Vector3.Angle(In[i].Look * Vector3.forward, S.FoePos + Vector3.up - S.C[i].Pos) < 26) l = true;
                    S.FoeLit = l; if (l) { lit += dt; S.Ward = Mathf.Clamp01(lit / 6); if (lit > 6) FoeGo(Mode.Leave); return; }
                    var d = Flat(to).normalized * (1.9f * Mathf.Lerp(1, Hard, .5f) * dt); S.FoePos.x += d.x; S.FoePos.z += d.y; float g = W.Height(S.FoePos.x, S.FoePos.z); S.Danger = Mathf.Clamp01(1 - dist / 40);
                    S.FoePos.y = Mathf.Max(g, To(S.FoePos.y, flat < 6 ? target.y - 1 : g, 3.2f * dt)); if ((stepCd -= dt) <= 0) { stepCd = 1.15f; Emit(Ev.FoeStep, S.FoePos, dist, (int)Foe.Suit); }
                    if (prey >= 0 && dist < 1.9f) { S.FoeN = prey; Strike(0, false, 14, 1 << prey); FoeGo(Mode.Grip); } else if (prey < 0 && dist < 2.3f && !S.AnyOut) { S.Danger = 0; S.Ward = 0; FoeGo(Mode.Press); }
                    break;
                }
                case Mode.Grip:
                {
                    var c = S.C[S.FoeN]; if (!c.Out || !c.Awake) { FoeGo(Mode.Leave); break; } S.FoePos = Vector3.Lerp(S.FoePos, c.Pos + In[S.FoeN].Look * new Vector3(0, 0, .95f) + Vector3.down * 1.95f, dt * 8);
                    c.Air = Mathf.Max(.01f, c.Air - 6 * Hard * dt); if (act[1 - S.FoeN].Reel && Inside(1 - S.FoeN)) { burn += dt * .7f; if (burn > 1.4f) FoeGo(Mode.Leave); } break;
                }
                case Mode.Press:
                {
                    // forcing the hatch. Anybody can hold it shut, moving the ball shakes it loose
                    S.FoePos = S.HatchPos + Vector3.down * .6f; bool held = act[0].Hatch && Inside(0) || act[1].Hatch && Inside(1), shaken = Mathf.Abs(S.Speed) > 2.6f || Mathf.Abs(S.YawVel) > 24;
                    S.Danger = Mathf.Clamp01(S.Danger + (held ? -dt / 22 : dt / 13f * Hard)); S.Ward += (held ? dt / 12 : 0) + (shaken ? dt / 6 : 0); if ((strikeCd -= dt) <= 0) { strikeCd = R(1.6f, 3); Emit(Ev.FoeStep, S.FoePos, S.Danger, -1); }
                    if (S.Danger >= 1) { S.Water = Mathf.Min(92, S.Water + 36); Strike(6, false, 24); S.Mistakes++; FoeGo(Mode.Leave); } else if (S.Ward >= 1) FoeGo(Mode.Leave); break;
                }
                case Mode.Leave: S.FoePos.y = Mathf.Max(W.Height(S.FoePos.x, S.FoePos.z) - foeT * .5f, S.FoePos.y - 2.6f * dt); S.Danger = To(S.Danger, 0, dt); if (foeT > 4) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 3. lampreys: everybody cleans their own window

        void Lampreys(float dt)
        {
            switch (S.Mode)
            {
                case Mode.Stalk: S.FoePos = Vector3.Lerp(S.FoePos, S.Pos + S.Rot * new Vector3(0, .3f, 2.4f), dt * .9f); if (foeT > 5) { S.FoeN = 0xFFF; FoeGo(Mode.Press); } break; // six mouths, three punches each
                case Mode.Press:
                    for (int i = 0; i < 2; i++) if (S.C[i].Out) S.FoeN &= i == 0 ? 0xFC0 : 0x03F; if (S.FoeN == 0) { FoeGo(Mode.Leave); break; } int on = 0; for (int i = 0; i < 6; i++) if (SimState.TeethLeft(S.FoeN, i) > 0) on++;
                    S.FoePos = S.Pos; S.Ward = 1 - on / 6f; S.Power = Mathf.Max(0, S.Power - on * .35f * dt); S.Danger += dt / 19 * Hard * (.5f + on / 12f);
                    if (S.Danger >= 1) { int who = ((S.FoeN & 0x3F) != 0 ? 1 : 0) | ((S.FoeN & 0xFC0) != 0 ? 2 : 0); Strike(8, true, 20, who); FoeGo(Mode.Leave); } break;
                default: S.FoeN = 0; if (foeT > 3) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 4. the squid: light brings it, darkness bores it

        void Squid(float dt)
        {
            var f = S.Rot * Vector3.forward; var side = S.Rot * Vector3.right; bool hidden = !S.AnyLight && (act[0].Still || !Inside(0)) && act[1].Z < .5f;
            switch (S.Mode)
            {
                case Mode.Stalk:
                {
                    var goal = S.Pos + f * 11 + Vector3.up; S.FoeDir = Vector3.Slerp(S.FoeDir, (S.Pos - S.FoePos).normalized, dt * 2).normalized; S.FoePos = Vector3.MoveTowards(S.FoePos, goal, 8.5f * dt);
                    float g = W.Height(S.FoePos.x, S.FoePos.z) + 3; if (S.FoePos.y < g) S.FoePos.y = Mathf.Lerp(S.FoePos.y, g, dt * 5); if ((S.FoePos - goal).magnitude < 3 || foeT > 16) FoeGo(Mode.Press); break;
                }
                case Mode.Press:
                    S.FoePos = Vector3.Lerp(S.FoePos, S.Pos + f * SquidGap, dt * 1.8f); S.FoeDir = Vector3.Slerp(S.FoeDir, side, dt * 1.8f).normalized; if (foeT < 2.5f) break;
                    if (hidden) { S.Ward += dt / 5.5f; S.Danger = To(S.Danger, 0, dt * .1f); } else S.Danger += dt / 4.2f * Hard; if (S.Ward >= 1) FoeGo(Mode.Leave); else if (S.Danger >= 1) { S.Ward = 0; Strike(3, false, 18); strikeCd = 4; FoeGo(Mode.Grip); } break;
                case Mode.Grip:
                    S.FoePos = Vector3.Lerp(S.FoePos, S.Pos + f * SquidGap, dt * 4); S.FoeDir = Vector3.Slerp(S.FoeDir, side, dt * 4).normalized; S.Hull -= 1.3f * Hard * dt; S.YawVel += Mathf.Sin(S.Time * 1.9f) * 26 * dt; if ((strikeCd -= dt) <= 0) { strikeCd = R(7, 10) / Hard; Leak(); }
                    S.Ward = Mathf.Clamp01(S.Ward + (hidden ? dt / 4.5f : -dt / 8)); if (S.Ward >= 1 || foeT > 26) FoeGo(Mode.Leave); break;
                default: S.FoePos += (S.FoeDir * -5 + Vector3.up * 3 + f * 5) * dt * Mathf.Min(2, foeT); S.Danger = 0; if (foeT > 6) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 5. the listener: it has no eyes

        /// <summary>Anything that makes a sound out there or in here, talking included.</summary>
        public bool Noisy => S.DriveLive && Inside(0) && !act[0].Still || Inside(1) && act[1].Z > .5f || drilling || S.C[0].Welding || S.C[1].Welding || act[0].Steam || act[1].Steam || S.Power > 0 && (act[0].Pump && Inside(0) || act[1].Pump && Inside(1)) || act[0].Noise || act[1].Noise || act[0].Hatch || act[1].Hatch;

        void Listener(float dt)
        {
            circle += dt * (S.Mode == Mode.Stalk ? .4f : .55f); Vector3 Ring(float r, float y) => S.Pos + new Vector3(Mathf.Cos(circle) * r, y, Mathf.Sin(circle) * r);
            switch (S.Mode)
            {
                case Mode.Stalk: MoveFoe(Ring(Mathf.Lerp(40, 9, foeT / 9), 1), 13, 2.6f, dt); if (foeT > 9) FoeGo(Mode.Press); break;
                case Mode.Press:
                {
                    if (S.FlareLit) { MoveFoe(S.FlarePos, 9, 3, dt); S.Ward += dt / 3.5f; if (S.Ward >= 1) FoeGo(Mode.Leave); break; }
                    MoveFoe(Ring(Mathf.Lerp(6.2f, 4.2f, S.Danger), .6f), 5.5f, 3.4f, dt); if (foeT < 2.5f) break; bool heard = Noisy; S.FoeLit = heard;
                    S.Danger = Mathf.Max(0, S.Danger + (heard ? dt / 3.2f * Hard : -dt / 10)); if (!heard) S.Ward += dt / 9; if (S.Danger >= 1) { Strike(11, true, 24); S.Power = Mathf.Max(0, S.Power - 30); FoeGo(Mode.Leave); } else if (S.Ward >= 1) FoeGo(Mode.Leave); break;
                }
                default: MoveFoe(S.FoePos + (S.FoePos - S.Pos).normalized * 30 + Vector3.up * 4, 13, 2.4f, dt); if (foeT > 5) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 6. the crab: scald it off, together

        void Crab(float dt)
        {
            switch (S.Mode)
            {
                case Mode.Stalk: S.FoePos = Vector3.Lerp(S.FoePos, S.Pos + S.Rot * new Vector3(0, 1.9f, .6f), dt * Mathf.Min(3, foeT * .6f)); if (foeT > 5.5f) FoeGo(Mode.Press); break;
                case Mode.Press:
                {
                    S.FoePos = S.Pos + S.Rot * new Vector3(0, 1.9f, .6f); bool a = act[0].Steam && Inside(0) && S.Power > 0, b = act[1].Steam && Inside(1) && S.Power > 0, both = a && b || (Solo || S.AnyOut) && (a || b); S.FoeLit = a || b;
                    S.Ward = Mathf.Max(0, S.Ward + (both ? dt / (S.AnyOut && !Solo ? 7 : 3.2f) : -dt / 9)); S.Danger += dt / 20 * Hard; if ((stepCd -= dt) <= 0) { stepCd = R(.5f, 1.6f); Emit(Ev.FoeStep, S.FoePos, S.Danger, (int)Foe.Crab); }
                    if (S.Ward >= 1) { Emit(Ev.FoeHurt, S.FoePos, 0, (int)Foe.Crab); FoeGo(Mode.Leave); }
                    else if (S.Danger >= 1) { S.Danger = .15f; Strike(9, true, 18); Blow((Fuse)rng.Next(3)); if (++strikes >= 2) FoeGo(Mode.Leave); } break;
                }
                default: S.FoePos += (S.Rot * new Vector3(4, 0, -2) + Vector3.down * foeT * 2) * dt; if (foeT > 4) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 7. the angler: the arrow lies

        Vector3 LurePlace()
        {
            // some other way down the canyons, as far from the honest direction as there is room for
            var site = W.Sites[Mathf.Max(0, W.Current(S))]; float honest = Bearing(S.Pos, site.Pos), best = -1e9f; var at = S.Pos + Dir(S.Yaw) * 40;
            for (int i = 0; i < 24; i++) { float a = i * 15, h = 0; for (int k = 1; k <= 4; k++) { var p = S.Pos + Dir(a) * (k * 10); h = Mathf.Max(h, W.Height(p.x, p.z) - S.Pos.y); } float score = -Mathf.Max(0, h) * 4 + Mathf.Min(120, Mathf.Abs(Mathf.DeltaAngle(a, honest))) - Mathf.Abs(Mathf.DeltaAngle(a, S.Yaw)) * .35f; if (score > best) { best = score; at = S.Pos + Dir(a) * 40; } }
            at.y = Mathf.Max(W.Height(at.x, at.z) + 3, S.Pos.y); return at;
        }

        void Angler(float dt)
        {
            float d = S.FoeRange; S.FoeDir = (S.Pos - S.FoePos).normalized;
            switch (S.Mode)
            {
                case Mode.Stalk: case Mode.Press:
                {
                    // drifts after you, slower than the ball. Being further away than it would like is what makes it give up
                    S.FoePos += S.FoeDir * ((d > 24 ? 1.6f : 2.4f) * Mathf.Lerp(1, Hard, .5f) * dt); float g = W.Height(S.FoePos.x, S.FoePos.z) + 2.5f; if (S.FoePos.y < g) S.FoePos.y = g; S.Danger = Mathf.Clamp01(1 - (d - 8) / 34); bool away = d > 25 && Vector3.Dot(S.Vel, S.FoeDir) > .8f || d > 44; if (away) S.Ward += dt / 7;
                    if (S.Mode == Mode.Stalk && d < 24) FoeGo(Mode.Press); else if (S.Mode == Mode.Press && d > 30) { S.Mode = Mode.Stalk; }
                    if (d < 8.5f) { Strike(16, true, 26); S.Vel += S.FoeDir * 5; S.YawVel = 140; FoeGo(Mode.Leave); } else if (S.Ward >= 1 || d > 62) FoeGo(Mode.Leave); break;
                }
                default: S.FoePos += (S.FoeDir * -7 + Vector3.down * 2) * dt; if (foeT > 5) Gone(); break;
            }
        }
        /// <summary>While its light is near, the pilot's arrow points at it.</summary>
        public static bool Lured(SimState s) => s.Foe == Foe.Angler && s.Mode != Mode.Leave;

        // ------------------------------------------------------------------ 8. the passenger: count the people

        void Passenger(float dt)
        {
            S.FoePos = S.Pos + S.Rot * new Vector3(.6f, -.1f, -.05f);
            switch (S.Mode)
            {
                case Mode.Stalk: if (foeT > 6) FoeGo(Mode.Press); break;
                case Mode.Press:
                {
                    if (S.AnyOut) break; bool a = SimState.Facing(In[0]), b = SimState.Facing(In[1]); S.FoeLit = a && b; if (Both(a, b)) S.Ward += dt / 3; else S.Danger += dt / 19 * Hard;
                    if (S.Ward >= 1) FoeGo(Mode.Leave); else if (S.Danger >= 1) { Strike(0, false, 40); S.Water = Mathf.Min(92, S.Water + 20); S.Cabin = false; S.Mistakes++; FoeGo(Mode.Leave); } break;
                }
                default: if (foeT > 3) Gone(); break;
            }
        }

        // ------------------------------------------------------------------ 9. the hands: they want you to stay

        void Hands(float dt)
        {
            S.FoePos = S.UnderPos;
            switch (S.Mode)
            {
                case Mode.Stalk: S.Vel *= 1 - dt * .8f; if (foeT > 4) FoeGo(Mode.Press); break;
                case Mode.Press: S.FoeLit = act[0].Y > .5f && Inside(0) || act[1].Steam && Inside(1); S.Danger += dt / 38 * Hard; S.Ward = Mathf.Max(0, S.Ward - dt / 60); if (S.Danger >= 1) { S.Danger = .2f; Strike(12, true, 20); if (++strikes >= 2) FoeGo(Mode.Leave); } break;
                default: S.Danger = To(S.Danger, 0, dt); if (foeT > 4) Gone(); break;
            }
        }
        /// <summary>Burning them works twice as fast while somebody pulls the ball up.</summary>
        void BurnHands(int who, float dt)
        {
            S.Ward += dt / (S.FoeLit ? 4.5f : 8); if (S.Ward > .35f && S.FoeN == 0) { S.FoeN = 1; if (!Solo && Inside(1 - who) && R() < .5f) { Strike(0, false, 14, 1 << who); Catch(who); } } // one of them lets go of the ball and takes you instead
            if (S.Ward >= 1) FoeGo(Mode.Leave);
        }
    }
}
