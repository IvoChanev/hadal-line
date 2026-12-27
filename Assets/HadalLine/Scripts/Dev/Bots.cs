using UnityEngine;

namespace HadalLine
{
    /// <summary>Two scripted players. They use the same inputs people do, so a dive they can finish is a dive people can finish.</summary>
    public sealed class Bots
    {
        readonly SimState s; WorldGen w; readonly System.Func<WorldGen> world; readonly System.Action<Role, Cmd, int> act; readonly float skill; Navigator nav;
        readonly float[] cd = new float[2], notice = new float[2], typed = new float[2]; readonly int[] seen = new int[2]; readonly bool[] calm = new bool[2], tune = new bool[2]; float stuck, backOff; Vector3 lastPos; bool cool, pumping, rest;
        /// <summary>Set by tests: this bot ignores every visitor.</summary>
        public bool Blind;

        public Bots(Sim sim, float skill = 1f) : this(sim.S, () => sim.W, (r, c, a) => sim.Command(r, c, a), skill) { }
        /// <summary>Works on a guest too: it only reads the replicated state and sends ordinary commands.</summary>
        public Bots(SimState state, System.Func<WorldGen> gen, System.Action<Role, Cmd, int> command, float skill = 1f) { s = state; world = gen; act = command; this.skill = skill; }

        /// <summary>Two fuses at a time, picked for whatever is out there.</summary>
        void Sockets(int i, bool awake)
        {
            int F(Fuse a, Fuse b) => 1 << (int)a | 1 << (int)b; int want = F(Fuse.Drive, Fuse.Lamp); if (awake && s.Mode != Mode.Leave) want = s.Foe switch { Foe.Shark => F(Fuse.Shock, Fuse.Sonar), Foe.Crab => F(Fuse.Shock, Fuse.Lamp), Foe.Angler => s.FoeRange < 26 ? F(Fuse.Drive, Fuse.Shock) : F(Fuse.Drive, Fuse.Sonar), _ => want };
            for (int k = 0; k < SimState.FuseCount; k++) if (s.HasFuse((Fuse)k) && (want >> k & 1) == 0) { Do(i, Cmd.Fuse, Sim.FuseCode((Fuse)k, false), .9f); return; } for (int k = 0; k < SimState.FuseCount; k++) if (!s.HasFuse((Fuse)k) && (want >> k & 1) == 1) { Do(i, Cmd.Fuse, Sim.FuseCode((Fuse)k, true), .9f); return; }
        }

        bool Ready(int i, float next) { if (cd[i] > 0) return false; cd[i] = next / skill; return true; }
        void Do(int i, Cmd c, int a = 0, float next = .6f) { if (Ready(i, next)) act((Role)i, c, a); }
        /// <summary>Whose turn it is to get wet. They take turns, unless somebody is stuck out there.</summary>
        int Turn => s.C[0].Out && !s.C[1].Out ? 0 : s.C[1].Out && !s.C[0].Out ? 1 : 1 - s.Dives % 2;

        public SeatInput Think(int i, float dt)
        {
            if (w != world()) { w = world(); nav = new Navigator(w); } var o = new SeatInput(); var c = s.C[i]; var m = s.C[1 - i]; cd[i] -= dt; int now = (int)s.Foe * 10 + (s.Mode == Mode.Turn ? 0 : (int)s.Mode); if (now != seen[i]) { seen[i] = now; notice[i] = 0; } notice[i] += dt; bool awake = notice[i] > 1.5f / skill && !Blind;
            if (s.Phase == Phase.Lobby) { if (s.Partner && (s.Ready >> i & 1) == 0) Do(i, Cmd.Ready, 0, 3); return o; } if (s.Phase != Phase.Dive) { if (s.Phase == Phase.Descent && c.Sanity < 90) o.LookYaw = 178; return o; }
            if (m.Panic > 0 && !c.Out && !m.Out) { o.LookYaw = 178; Do(i, Cmd.Slap, 0, 1); return o; } if (c.Out) return Swim(i, awake);
            if (i == 1 || m.Out) Sockets(i, awake);
            if (m.Out && (m.Caught || !m.Awake)) { if (m.Caught) o.Hatch = !s.HatchBlocked; else o.Reel = true; return o; }

            bool foe = s.Foe != Foe.None && s.Mode != Mode.Leave && awake; if (!(s.Foe == Foe.Squid && s.Mode != Mode.Leave)) { if (i == 0 && !s.Lamp) Do(0, Cmd.Lamp); if (i == 1 && !s.Cabin) Do(1, Cmd.Cabin); }
            if (foe) switch (s.Foe)
                {
                    case Foe.Shark: if (m.Out) { o.Reel = true; return o; } if (i == 0 && s.Mode == Mode.Press && s.FoeRange < 17.5f - 3.3f * (1 / skill - 1) && s.ShockCd <= 0) Do(0, Cmd.Shock, 0, 1); break;
                    case Foe.Suit:
                        if (s.Mode == Mode.Grip) { o.Reel = true; return o; } if (s.Mode == Mode.Press) { o.Hatch = true; if (i == 0) o.X = 1; return o; }
                        if (i == 0) { o.X = Mathf.Clamp(Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, s.FoePos)) / 22f, -1, 1); return o; } if (Coach.Side(s, s.FoePos) == "BEHIND" && s.FlareCd <= 0) Do(1, Cmd.Flare); break;
                    case Foe.Lamprey: if (s.Mode == Mode.Press) for (int k = i * 3; k < i * 3 + 3; k++) if (SimState.TeethLeft(s.FoeN, k) > 0) { Do(i, Cmd.Punch, k, .45f); break; } break;
                    case Foe.Squid: if (s.Mode == Mode.Stalk && s.FoeRange > 45) break; if (i == 0 && s.Lamp) Do(0, Cmd.Lamp); if (i == 1 && s.Cabin) Do(1, Cmd.Cabin); return o;
                    case Foe.Listener: if (s.Mode == Mode.Stalk && notice[i] < 7) break; if (i == 1 && s.Danger > .3f && s.FlareCd <= 0) Do(1, Cmd.Flare); return o;
                    case Foe.Crab: if (s.Mode == Mode.Press) { if (i == 1) o.Z = 1; else if (s.ShockCd <= 0 && s.ShockLive) Do(0, Cmd.Shock, 0, .4f); return o; } break;
                    case Foe.Angler: if (i == 0) { float back = Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.FoePos, s.Pos)); o.X = Mathf.Clamp(back / 22, -1, 1); o.Z = Mathf.Abs(back) < 50 ? .9f : 0; if (s.FoeRange < 16 && s.ShockCd <= 0) Do(0, Cmd.Shock, 0, 1); Climb(ref o, Sim.Dir(s.Yaw)); return o; } break;
                    case Foe.Passenger: if (s.Mode == Mode.Press) { o.LookYaw = 178; return o; } break;
                    case Foe.Hands: if (s.Mode != Mode.Press) break; if (m.Out || i != Turn) { if (i == 0) o.Y = 1; else o.Z = 1; } else o.Hatch = true; return o;
                }

            // the ordinary work, shared out between the two
            bool safe = s.Foe == Foe.None || s.Mode == Mode.Leave || Blind; if (s.Water > 70) pumping = true; else if (s.Water < 45) pumping = false; int job = w.Current(s); var kind = w.Sites[Mathf.Max(0, job)].Kind; bool still = s.Vel.magnitude < 1.5f, trouble = s.LeakTotal > 0 || s.Snag > 0;
            o.Pump = pumping || s.Water > 15 && (i == 1 || trouble && m.Out); if (pumping) { if (i == 0) Brake(ref o); return o; }
            if (safe && !m.Out && s.Tune < 1 && c.Sanity < 55) tune[i] = true; if (!safe || s.Tune > 9) tune[i] = false; o.Music = tune[i]; if (c.Sanity < 38) calm[i] = true; else if (c.Sanity > 72) calm[i] = false; bool look = safe && !s.AnyOut && !trouble && (calm[0] || calm[1]); if (look) { o.LookYaw = 178; if (i == 0) Brake(ref o); return o; }
            if (m.Out) { o.Reel = m.Air < 22; return o; }
            if (trouble) { if (i == 0) Brake(ref o); if (safe && still && i == Turn) o.Hatch = true; return o; }
            if (i == 1) { if (s.WindHeat > .75f) rest = true; else if (s.WindHeat < .2f) rest = false; if (!s.AtSite && !rest && safe) o.Z = 1; } else if (!s.AtSite || kind == SiteKind.Specimen || !still) Drive(ref o, job, dt);
            if (s.AtSite) switch (kind)
                {
                    case SiteKind.Drop: o.Use = true; if (i == 0) Drive(ref o, job, dt); break;
                    case SiteKind.Specimen: o.Use = i == 1; break;
                    case SiteKind.Core: if (i == 0) o.Use = s.Heat > .55f; else { if (s.Heat > .85f) cool = true; else if (s.Heat < .4f) cool = false; o.Use = !cool; } break;
                    case SiteKind.Relay: if (!c.CodeOk && (typed[i] += dt) > 1.1f / skill) { typed[i] = 0; int div = 1; for (int k = c.CodeLen + 1; k < WorldGen.CodeLength; k++) div *= 10; act((Role)i, Cmd.Key, w.Code[i] / div % 10); } break;
                    case SiteKind.BlackBox: o.Hatch = safe && still && i == Turn; break;
                }
            return o;
        }

        void Brake(ref SeatInput o) => o.Z = Mathf.Clamp(-s.Speed, -1, 1);
        void Climb(ref SeatInput o, Vector3 ahead) { var a = s.Pos + ahead * 7; float cruise = Mathf.Max(w.Height(a.x, a.z), w.Height(s.Pos.x, s.Pos.z), -30) + 6; o.Y = Mathf.Clamp((cruise - s.Pos.y) * .4f - s.Vel.y * .4f, -1, 1); if (Mathf.Abs(o.Y) < .15f) o.Y = 0; }
        void Drive(ref SeatInput p, int job, float dt)
        {
            var site = w.Sites[job]; nav.Tick(s.Pos, job); var aim = nav.Aim; float left = nav.Distance; float err = Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, new Vector3(aim.x, 0, aim.y))), stop = WorldGen.Reach(site.Kind) - 3.5f; err += Dodge(new Vector2(aim.x - s.Pos.x, aim.y - s.Pos.z).normalized); p.X = Mathf.Clamp(err / 22f, -1, 1);
            if (left > stop) p.Z = Mathf.Abs(err) < 26 ? Mathf.Clamp((left - stop) * .12f + .2f, 0, .9f) : 0; else { Brake(ref p); if (site.Kind != SiteKind.Specimen) p.X = 0; }
            Climb(ref p, new Vector3(aim.x - s.Pos.x, 0, aim.y - s.Pos.z).normalized); if (backOff > 0) { backOff -= dt; p.Z = -.8f; p.Y = 1; } stuck = (s.Pos - lastPos).magnitude < .01f && left > stop ? stuck + dt : 0; lastPos = s.Pos; if (stuck > 5) { stuck = 0; backOff = 2.5f; }
        }

        /// <summary>Which way to lean, in degrees, to go round jellyfish and steam.</summary>
        float Dodge(Vector2 dir)
        {
            float lean = 0, near = 17; void Look(Vector3 at, float wide) { var r = new Vector2(at.x - s.Pos.x, at.z - s.Pos.z); float ahead = Vector2.Dot(r, dir), side = r.x * dir.y - r.y * dir.x; if (ahead < -1 || ahead > near || Mathf.Abs(side) > wide) return; near = ahead; lean = (side > 0 ? -1 : 1) * 40 * (1.1f - ahead / 20); }
            foreach (var j in w.Jellies) { var at = j.At(s.Time); if (s.Pos.y < at.y + j.Size + 2.4f && s.Pos.y > at.y - j.Tail - 2.4f) Look(at, j.Size + 3); } foreach (var v in w.Vents) if (v.Blowing(s.Time) || v.Rumble(s.Time) > 0) Look(v.Pos, 4.6f); return lean;
        }

        SeatInput Swim(int i, bool awake)
        {
            var o = new SeatInput(); var c = s.C[i]; var m = s.C[1 - i]; int leak = -1; float bd = 1e9f; for (int k = 0; k < SimState.LeakCount; k++) if (s.Leaks[k] > 0) { float d = (s.LeakPos(k) - c.Pos).magnitude; if (d < bd) { bd = d; leak = k; } }
            if (s.Foe == Foe.Squid && s.Mode != Mode.Leave ? c.Torch : !c.Torch) Do(i, Cmd.Torch, 0, .7f);
            int j = w.Current(s); bool box = j >= 0 && w.Sites[j].Kind == SiteKind.BlackBox && s.AtSite, hands = s.Is(Foe.Hands, Mode.Press), mate = m.Out && m.Caught, home = c.Air < 30 || s.Foe == Foe.Shark && !Blind || leak < 0 && s.Snag <= 0 && !box && !hands && !mate; Vector3 goal, look;
            if (s.Foe == Foe.Suit && s.Mode == Mode.Grip) { if (s.FoeN == i) { o.Weld = true; return o; } } if (c.Caught) { o.Use = !m.Out && m.Panic > 0 || c.Air < 45; return o; }
            if (s.Is(Foe.Suit, Mode.Stalk) && (s.FoePos - c.Pos).magnitude < 15 && awake) { Face(ref o, s.FoePos + Vector3.up - c.Pos); o.Weld = (s.FoePos - c.Pos).magnitude < 3; return o; }
            if (home) { goal = s.HatchPos; look = goal; o.Use = (goal - c.Pos).magnitude < 1.9f; }
            else if (mate) { goal = m.Pos + (c.Pos - m.Pos).normalized * 1.5f; look = m.Pos; o.Weld = (m.Pos - c.Pos).magnitude < 3; }
            else if (hands || s.Snag > 0) { goal = s.Pos + s.Rot * SimState.UnderDir * 3.6f; look = s.UnderPos; o.Weld = (look - c.Pos).magnitude < 2.4f; }
            else if (leak >= 0) { goal = s.Pos + s.Rot * SimState.LeakDir[leak] * 3; look = s.LeakPos(leak); o.Weld = bd < 2.2f; } else { goal = w.Sites[j].Pos + Vector3.up; look = goal; o.Use = (w.Sites[j].Pos - c.Pos).magnitude < 2.6f; }
            Vector3 a = c.Pos - s.Pos, b = goal - s.Pos; var way = goal - c.Pos; // round the hull, not through it
            if (Vector3.Angle(a, b) > 50 && a.magnitude < 6) way = Vector3.RotateTowards(a.normalized, b.normalized, .7f, 0) * 3.2f - a; else if (b.magnitude > 6 && Vector3.Dot(-a, way.normalized) > 0 && Vector3.Cross(way.normalized, a).magnitude < 2.3f) way = Vector3.ProjectOnPlane(way, a.normalized) + a.normalized * .5f;
            Face(ref o, look - c.Pos); var local = Quaternion.Inverse(o.Look) * Vector3.ClampMagnitude(way, 1); o.X = local.x; o.Z = local.z; o.Y = (o.Look * new Vector3(0, local.y, 0)).y; return o;
        }
        static void Face(ref SeatInput o, Vector3 d) { if (d.sqrMagnitude < .001f) d = Vector3.forward; d.Normalize(); o.LookYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; o.LookPitch = -Mathf.Asin(d.y) * Mathf.Rad2Deg; }
    }
}
