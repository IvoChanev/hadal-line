using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Entry point: menus, lobby, network glue, and the loop that ties simulation, seats, sound and picture together.</summary>
    public sealed class Game : MonoBehaviour
    {
        enum Screen_ { Menu, HowTo, Settings, Room, Join, Lobby, Play, Report }
        public struct Line { public string Show; public bool Mine; public float At; }

        public Ps1Rig Rig { get; private set; } public AudioDirector Audio { get; private set; } public SimState S { get; private set; } = new SimState(); public WorldGen World { get; private set; } public Sim HostSim { get; private set; }
        public bool Bot; public float Sensitivity = 1, Volume = .8f; public bool VoiceOn = true, Solo; public Role ActiveRole { get; private set; } = Role.Pilot; public PilotInput LastPilotInput = PilotInput.Idle; public OperatorInput LastOperatorInput;
        readonly List<Line>[] telex = { new List<Line>(), new List<Line>() }; public List<Line> Telex => telex[(int)ActiveRole]; public bool LineLit => S.Phase != Phase.Ended && (voice.Receiving && ActiveRole == Role.Pilot || Time.time < lineUntil); float lineUntil;
        public float Breath => pilot?.Breath ?? 0; public int OperatorFocus => oper?.Focus ?? -1; public float Dial => oper?.Dial ?? 0; public bool OperatorDead => S.End == EndReason.OperatorTaken; public PilotSeat Pilot => pilot; public OperatorSeat Oper => oper;

        Screen_ screen = Screen_.Menu; Link net; NetLink finder; Voice voice; WorldView view; WorldGen menuGen; WorldView menuView; PilotSeat pilot; OperatorSeat oper; Role hostRole = Role.Pilot; int difficulty = 1; int seed; string address = "", roomCode = "", notice = ""; bool paused, typing, card; string draft = "";
        float acc, sendCd, beatCd, sinceState, fade = 1, glitch, white, endTime; Vector3 vPos; float vYaw, vPitch, vRoll; readonly List<Line> subs = new List<Line>(); Bots bots; DevHarness dev;
        static readonly float[] hardness = { .75f, 1f, 1.3f }; static readonly string[] contracts = { "SHALLOW NERVES", "STANDARD CONTRACT", "NO SURVIVORS" };
        static readonly Color32 Amber = new Color32(255, 186, 84, 255), Dim = new Color32(132, 120, 92, 255), Red = new Color32(230, 60, 44, 255), White = new Color32(222, 220, 204, 255), Black = new Color32(0, 0, 0, 255);

        void Awake()
        {
            culture = System.Globalization.CultureInfo.CurrentCulture; System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; // 0.5, never 0,5
            Application.runInBackground = true; QualitySettings.vSyncCount = 1; Sensitivity = PlayerPrefs.GetFloat("hadal.sens", 1); Volume = PlayerPrefs.GetFloat("hadal.vol", .8f); VoiceOn = PlayerPrefs.GetInt("hadal.voice", 1) == 1; address = PlayerPrefs.GetString("hadal.addr", "");
            dev = DevHarness.FromArgs(this); AudioListener.volume = dev != null ? 0 : Volume; // automated tests are always silent
            Rig = new Ps1Rig(transform); Audio = new AudioDirector(this); var v = new GameObject("Voice", typeof(AudioSource)); v.transform.SetParent(transform, false); voice = v.AddComponent<Voice>(); if (dev == null) OpenMenu(); else dev.Begin();
        }
        System.Globalization.CultureInfo culture;
        void OnDestroy() { if (culture != null) System.Globalization.CultureInfo.CurrentCulture = culture; net?.Dispose(); finder?.Dispose(); Inp.Unhook(); }

        // ------------------------------------------------------------------ session

        void OpenMenu()
        {
            screen = Screen_.Menu; net?.Dispose(); net = null; finder?.Dispose(); finder = null; ClearDive(); Solo = false; paused = typing = false;
            if (menuView == null) { menuGen = new WorldGen(1977); menuView = new WorldView(transform, menuGen); }
        }
        public void HostLobby(Role role) { hostRole = role; net?.Dispose(); net = NetLink.Host(dev != null); if (net.Error != null) { notice = net.Error; net.Dispose(); net = null; screen = Screen_.Menu; return; } notice = ""; screen = Screen_.Lobby; }
        public void HostRoom(Role role) { hostRole = role; net?.Dispose(); PeerReady = false; net = RelayLink.Host(); notice = ""; screen = Screen_.Lobby; }
        public void JoinRoom(string code) { roomCode = RelayLink.CleanCode(code); screen = Screen_.Room; PeerReady = false; if (roomCode.Length < 6) { notice = "A ROOM CODE HAS AT LEAST 6 CHARACTERS"; return; } net?.Dispose(); net = RelayLink.Join(roomCode); notice = ""; }
        public string RoomCode => net?.Code; public string LinkError => net?.Error ?? notice; bool Dialling => screen == Screen_.Join || screen == Screen_.Room;
        public void JoinHost(string a) { address = a.Trim(); if (dev == null) PlayerPrefs.SetString("hadal.addr", address); net?.Dispose(); net = NetLink.Join(address); notice = "DIALLING " + address.ToUpperInvariant() + " ..."; }
        public void StartSolo(int sd, int diff) { Solo = true; hostRole = Role.Pilot; difficulty = diff; BeginDive(sd, Role.Pilot, true); }
        public void StartAsHost(int sd) { seed = sd; net.Send(Msg.Start, w => { w.Write(seed); w.Write((byte)difficulty); w.Write((byte)hostRole); }); BeginDive(seed, hostRole, true); }
        // test hooks used by DevHarness
        public bool Freeze; public void SnapView() { vPos = S.Pos; vYaw = S.Yaw; } public void TestRole(Role r) => ActiveRole = r; public string ScreenName => screen.ToString(); public bool Typing => typing; public bool Paused => paused; public Voice VoiceBox => voice; public void TestScreen(string n) => screen = (Screen_)Enum.Parse(typeof(Screen_), n); public void TestMenu() => OpenMenu(); public void JoinHostFromTest(string a) { screen = Screen_.Join; PeerReady = false; JoinHost(a); }
        public bool PeerReady; public bool InPlay => screen == Screen_.Play; public bool HasPeer => net != null && net.Connected; public void SetDifficulty(int d) => difficulty = d;

        void ClearDive() { pilot?.Destroy(); oper?.Destroy(); view?.Destroy(); pilot = null; oper = null; view = null; HostSim = null; bots = null; S = new SimState(); Resources.UnloadUnusedAssets(); voice.Close(); Audio.Silence(); foreach (var t in telex) t.Clear(); subs.Clear(); Rig.Wobble = Rig.Glitch = Rig.White = Rig.Red = Rig.Under = Rig.Fade = 0; }

        void BeginDive(int sd, Role role, bool host)
        {
            ClearDive(); if (menuView != null) { menuView.Destroy(); menuView = null; } seed = sd; ActiveRole = role; if (host) { HostSim = new Sim(sd, hardness[difficulty]); S = HostSim.S; World = HostSim.W; } else { S = new SimState { Phase = Phase.Descent }; World = new WorldGen(sd); S.Pos = World.Start + Vector3.up * 900; }
            view = new WorldView(transform, World); if (Solo || role == Role.Pilot) { pilot = new PilotSeat(this); view.FaceAnchor = pilot.FaceAnchor; } if (Solo || role == Role.Operator) oper = new OperatorSeat(this);
            vPos = S.Pos; vYaw = S.Yaw; acc = 0; fade = 1; glitch = white = 0; paused = typing = false; screen = Screen_.Play; LastPilotInput = PilotInput.Idle; LastOperatorInput = default; lineUntil = 0; if (Bot && !Freeze) bots = new Bots(S, World, (r, c, a, x, z) => Send(c, a, x, z, null, r)); if (!Solo && VoiceOn && !Bot) voice.Open();
            AddLine(Role.Pilot, "TOPSIDE: CLAMPS RELEASED. " + SurfaceNote(), false); AddLine(Role.Operator, "CAPSULE AWAY. READ THE CODEX WHILE IT FALLS.", false); Sub(ActiveRole == Role.Pilot ? "[F1] CONTROLS" : "CLICK A SCREEN TO LEAN IN.  [F1] CONTROLS", 9);
        }
        string SurfaceNote() => new[] { "52 SECONDS TO THE FLOOR.", "NOBODY HAS ASKED ABOUT THE LAST CREW. DON'T.", "THE FLOOR IS 3800 METRES DOWN." }[Mathf.Abs(seed) % 3];

        /// <summary>Discrete actions. The host applies them directly, a guest sends them down the line.</summary>
        public void Send(Cmd c, int a = 0, float x = 0, float z = 0, string text = null, Role? role = null)
        {
            var r = role ?? ActiveRole; if (HostSim != null) HostSim.Command(r, c, a, x, z, text); else net?.Send(Msg.Command, w => { w.Write((byte)c); w.Write(a); w.Write(x); w.Write(z); w.Write(text ?? ""); });
        }
        public void TakePhotograph(PixelScreen into) { var undo = view.StageOmen(S.PhotoOmen, S.PhotoPos, S.PhotoYaw); Rig.Photograph(into, S.PhotoPos, S.PhotoYaw, S.PhotoPitch); undo?.Invoke(); }

        void Pump()
        {
            if (net == null) return; net.Tick(); if ((beatCd -= Time.unscaledDeltaTime) < 0) { beatCd = 1; net.Send(Msg.Beat); }
            if (net.IsHost && !net.Connected) PeerReady = false; if (net.Connected && net.SilentFor > 20) net.Kick();
            for (int n = 0; n < 400 && net != null && net.Inbox.TryDequeue(out var p); n++) { try { Handle(p); } catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { Debug.LogWarning("Dropped a malformed packet: " + p.Type); } }
            if (net == null) return;
            if (net.IsHost && net.Error != null && !net.Connected) { string why = net.Error; OpenMenu(); PeerReady = false; notice = why; return; }
            if (!net.IsHost && Dialling) { if (net.Error != null) { notice = net.Error.ToUpperInvariant(); net.Dispose(); net = null; } else if (net.Connected && !PeerReady) { PeerReady = true; net.Send(Msg.Hello, w => w.Write(Link.Version)); } return; }
            if (!net.Connected && (screen == Screen_.Play || screen == Screen_.Report || screen == Screen_.Lobby && !net.IsHost)) { bool over = screen == Screen_.Report; if (over && net.IsHost) return; OpenMenu(); PeerReady = false; notice = "THE LINE WENT DEAD. YOUR PARTNER IS GONE."; }
        }

        void Handle(Link.Packet p)
        {
            using (var r = new BinaryReader(new MemoryStream(p.Data)))
            {
                if (net.IsHost) switch (p.Type)
                {
                    case Msg.Hello: if (r.ReadInt32() != Link.Version) { net.Send(Msg.Full); net.Kick(); notice = "PARTNER HAS A DIFFERENT GAME VERSION"; return; } PeerReady = true; Audio.One("done", .5f); SendLobby(); break;
                    case Msg.Pilot: if (HostSim != null && hostRole != Role.Pilot) HostSim.P = LastPilotInput = PilotInput.Read(r); break;
                    case Msg.Operator: if (HostSim != null && hostRole != Role.Operator) HostSim.O = LastOperatorInput = OperatorInput.Read(r); break;
                    case Msg.Command: { var c = (Cmd)r.ReadByte(); int a = r.ReadInt32(); float x = r.ReadSingle(), z = r.ReadSingle(); string t = r.ReadString(); HostSim?.Command(hostRole == Role.Pilot ? Role.Operator : Role.Pilot, c, a, x, z, t); break; }
                    case Msg.Voice: voice.Receive(p.Data); break;
                }
                else switch (p.Type)
                {
                    case Msg.Full: notice = "THAT LINE IS TAKEN, OR RUNS ANOTHER VERSION"; net.Dispose(); net = null; PeerReady = false; if (!Dialling) screen = Screen_.Room; break;
                    case Msg.Lobby: hostRole = (Role)r.ReadByte(); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); if (Dialling) screen = Screen_.Lobby; break;
                    case Msg.Start: { int sd = r.ReadInt32(); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); hostRole = (Role)r.ReadByte(); BeginDive(sd, hostRole == Role.Pilot ? Role.Operator : Role.Pilot, false); break; }
                    case Msg.State: if (screen == Screen_.Play || screen == Screen_.Report) { S.Sync(new Wire(r)); LastPilotInputFrom(r); sinceState = 0; } break;
                    case Msg.Event: if (screen == Screen_.Play || screen == Screen_.Report) OnEvent(GameEvent.Read(r)); break;
                    case Msg.Voice: voice.Receive(p.Data); break;
                    case Msg.ToLobby: ClearDive(); screen = Screen_.Lobby; break;
                }
            }
        }
        void LastPilotInputFrom(BinaryReader r) { var a = PilotInput.Read(r); var b = OperatorInput.Read(r); if (ActiveRole == Role.Operator) LastPilotInput = a; else LastOperatorInput = b; }
        void SendLobby() => net?.Send(Msg.Lobby, w => { w.Write((byte)hostRole); w.Write((byte)difficulty); });

        // ------------------------------------------------------------------ events

        void AddLine(Role to, string t, bool mine) { var l = telex[(int)to]; l.Add(new Line { Show = t, Mine = mine, At = Time.time }); if (l.Count > 30) l.RemoveAt(0); }
        void Sub(string t, float hold = 3.5f) { subs.RemoveAll(x => x.Show == t); subs.Add(new Line { Show = t, At = Time.time + hold }); if (subs.Count > 3) subs.RemoveAt(0); }

        void OnEvent(GameEvent e)
        {
            Audio.OnEvent(e); bool p = ActiveRole == Role.Pilot;
            switch (e.Type)
            {
                case Ev.Chat: { var from = (Role)(e.B & 1); var to = from == Role.Pilot ? Role.Operator : Role.Pilot; AddLine(from, "> " + e.S, true); AddLine(to, to == Role.Pilot ? "TOPSIDE: " + e.S : $"[{S.Depth:0}] {e.S}", false); if (to == Role.Pilot) lineUntil = Time.time + 5; if (to == ActiveRole) Audio.One("telex", .6f); break; }
                case Ev.Mimic: { var to = (Role)(e.B & 1); if (to != ActiveRole && !Solo) break; bool spoke = to == ActiveRole && e.A < .65f && voice.Mimic(e.A / .65f); if (!spoke) { AddLine(to, to == Role.Pilot ? "TOPSIDE: " + e.S : $"[{10900 + seed % 90}] {e.S}", false); if (to == ActiveRole) { Audio.One("telex", .5f, .8f); Audio.One("mimic", .3f, .8f); } } break; }
                case Ev.Ping: if (p) Sub("[SONAR PING RINGS THE HULL]"); oper?.OnPing(); break;
                case Ev.Collide: if (p) { pilot?.Shake(.4f + e.A * .2f); glitch = Mathf.Max(glitch, .25f); } break;
                case Ev.Hit: if (p) { pilot?.Shake(2.2f); glitch = 1; } else { oper?.Shake(.3f); Sub("[THE CABLE JERKS]"); } break;
                case Ev.Roar: Sub(p ? "[IT IS COMING. FACE IT. FLASH IT.]" : $"[IT IS CHARGING - BEARING {Sim.Bearing(S.Pos, e.Pos):000}]", 5); if (p) pilot?.Shake(.8f); break;
                case Ev.Stalked: if (p) Sub("[SOMETHING VAST IS CIRCLING YOU]", 5); break; case Ev.Moan: if (p && e.A < 260) Sub("[DISTANT MOAN]"); break;
                case Ev.Knock: if (p) { Sub("[KNOCKING ON THE HULL]"); pilot?.Shake(.25f); } break; case Ev.LeakBurst: if (p) { Sub("[RIVET BURSTS - WATER]"); pilot?.Shake(.6f); } break; case Ev.Groan: if (p) { Sub("[HULL GROANS]", 2); pilot?.Shake(.12f); } break;
                case Ev.BreakerTrip: if (p) Sub("[" + ((Breaker)e.B).ToString().ToUpperInvariant() + " BREAKER TRIPS - LEFT WALL]"); break; case Ev.Flash: if (p) { white = .8f; pilot?.OnFlash(); } break; case Ev.Photo: if (!p) { oper?.OnPhoto(); Sub(e.A > .5f ? "NEW PLATE - SPECIMEN IN FRAME" : "NEW PLATE"); } break;
                case Ev.TaskDone: Sub("ORDER " + World.Sites[Mathf.Clamp(e.B, 0, 3)].Letter + " COMPLETE" + (S.DoneCount >= 4 || e.A >= 4 ? ". TIME TO LEAVE." : ""), 5); break; case Ev.Wrong: Sub(e.S, 5); break; case Ev.Grab: if (p) Sub("BLACK BOX SECURED"); break; case Ev.GrabFail: if (p) Sub("NOTHING IN REACH / NOT READY", 1.5f); break; case Ev.DrillJam: if (p) { Sub("[DRILL SEIZES]"); pilot?.Shake(.8f); } break;
                case Ev.Pulse: if (p) { Sub("[4000 VOLTS THROUGH THE HULL]"); white = .5f; glitch = .8f; } break; case Ev.PulseKill: Sub("[SOMETHING LETS GO]"); break; case Ev.Snag: Sub(e.A > .5f ? "CABLE FREE" : "CABLE SNAGGED ON ROCK"); break; case Ev.Snap: Sub("THE CABLE HAS PARTED", 6); pilot?.Shake(1.5f); oper?.Shake(1); break;
                case Ev.ShipPowerOut: if (!p) { Sub("GENERATOR TRIPPED - BREAKER ON THE LEFT WALL BEHIND YOU", 6); oper?.Shake(.2f); if (oper != null) oper.Focus = -1; } break; case Ev.ClimberStart: if (!p) Sub("[THE CABLE BEGINS TO TREMBLE]", 5); break; case Ev.ClimberThump: if (!p) oper?.Shake(e.A * .35f); break;
                case Ev.BallastArmed: if (p) Sub("PULL AGAIN TO DROP THE WEIGHTS"); break; case Ev.BallastDrop: Sub(e.B == 1 ? "DIVE ABORTED - RISING" : "WEIGHTS AWAY - RISING", 5); pilot?.Shake(1.4f); break; case Ev.Repelled: Sub("[IT RECOILS]"); break;
                case Ev.PhaseChange: if (e.B == (int)Phase.Dive) { Sub("BOTTOM. 3800 METRES.", 5); pilot?.Shake(.5f); } break; case Ev.Ended: endTime = Time.time; if (e.B == (int)EndReason.OperatorTaken && !p) { glitch = 1; oper?.Shake(2); if (oper != null) oper.Focus = -1; } else if (e.B == (int)EndReason.Imploded && p) { glitch = 1; white = 1; } break;
            }
        }

        // ------------------------------------------------------------------ main loop

        void Update()
        {
            Inp.Hook(); float dt = Mathf.Min(Time.deltaTime, .1f); AudioListener.volume = dev != null ? 0 : Volume; Rig.Resize(); Rig.Hud.Clear(PixelScreen.Clear0); dev?.Tick(); Pump();
            if (screen == Screen_.Play || screen == Screen_.Report) Play(dt); else { MenuBackdrop(dt); Audio.Menu(); DrawMenus(); }
            bool free = screen != Screen_.Play || paused; if (!Application.isBatchMode) { Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free; }
            Inp.Typed = "";
        }
        void LateUpdate() { Rig.Present(); if (Application.isBatchMode && dev != null && dev.WantsPicture) Rig.RenderNow(); }

        void Play(float dt)
        {
            bool playing = screen == Screen_.Play; sinceState += dt;
            if (playing)
            {
                if (typing) TypeLine(); else if (!paused && (Inp.RawDown(Key.T) || Inp.RawDown(Key.Enter))) { typing = true; draft = ""; Inp.Typed = ""; }
                else if (Inp.RawDown(Key.Escape)) { if (!paused && ActiveRole == Role.Operator && oper.Focus >= 0) oper.Focus = -1; else paused = !paused; } if (Inp.RawDown(Key.F1)) card = !card;
                if (Solo && !typing && !paused && Inp.RawDown(Key.Tab)) { ActiveRole = ActiveRole == Role.Pilot ? Role.Operator : Role.Pilot; fade = .7f; Audio.One("trip", .4f); }
            }
            Inp.Locked = paused || typing || !playing || S.Phase == Phase.Ended;

            // voice first, its loudness is a gameplay input
            bool ptt = playing && !paused && !typing && Inp.Held(Key.V) && !Solo; voice.Tick(ptt, S.Quality, 1, b => net?.Send(Msg.Voice, w => w.Write(b), true));

            // where things appear to be right now, between two updates of the truth
            float ahead = Mathf.Min(.15f, HostSim != null ? acc : sinceState); var tp = S.Pos + S.Vel * ahead; float k = 1 - Mathf.Exp(-dt * 11); vPos = (vPos - tp).sqrMagnitude > 400 ? tp : Vector3.Lerp(vPos + S.Vel * dt, tp, k); vYaw = Mathf.LerpAngle(vYaw + S.YawVel * dt, S.Yaw + S.YawVel * ahead, k); vPitch = Mathf.Lerp(vPitch, S.Pitch, k); vRoll = Mathf.Lerp(vRoll, S.Roll, k);

            var pi = PilotInput.Idle; var oi = default(OperatorInput); if (pilot != null) pi = pilot.Tick(dt, vPos, vYaw, vPitch, vRoll, ActiveRole == Role.Pilot); if (oper != null) oi = oper.Tick(dt, ActiveRole == Role.Operator);
            if (bots != null && playing) { if (Solo || ActiveRole == Role.Pilot) pi = bots.Pilot(dt); if (Solo || ActiveRole == Role.Operator) oi = bots.Operator(dt); }
            else if (Solo && ActiveRole == Role.Pilot) oi.Winch = S.Slack < 14 ? 1 : S.Slack > 34 ? -1 : 0; // nobody topside, so the winch minds itself
            pi.Voice = ActiveRole == Role.Pilot && voice.Talking ? voice.Level : 0; if (!playing) { pi = PilotInput.Idle; oi = default; }
            if (Solo || ActiveRole == Role.Pilot) LastPilotInput = pi; if (Solo || ActiveRole == Role.Operator) LastOperatorInput = oi;

            if (HostSim != null) StepHost(dt, pi, oi); else if (net != null && (sendCd -= dt) < 0) { sendCd = 1 / 30f; if (ActiveRole == Role.Pilot) net.Send(Msg.Pilot, w => pi.Write(w), true); else net.Send(Msg.Operator, w => oi.Write(w), true); }
            view.Tick(S, vPos, ActiveRole == Role.Pilot, dt); Audio.Tick(S, playing);

            fade = Mathf.MoveTowards(fade, 0, dt * .7f); glitch = Mathf.MoveTowards(glitch, 0, dt * .8f); white = Mathf.MoveTowards(white, 0, dt * 1.9f); float over = S.Phase == Phase.Ended ? Time.time - endTime : 0; float dead = S.Phase == Phase.Ended ? Mathf.Clamp01((over - (S.End == EndReason.OperatorTaken ? 1.1f : .5f)) * 1.2f) : 0; Rig.Fade = Mathf.Max(fade, dead); Rig.White = white; Rig.Glitch = Mathf.Max(glitch, Mathf.Clamp01((.35f - S.Quality) * (ActiveRole == Role.Operator && S.ShipPower ? 1 : 0)));
            if (S.Phase == Phase.Ended && playing && over > 3.2f) { screen = Screen_.Report; paused = typing = false; voice.Close(); } if (screen == Screen_.Report) DrawReport(); else DrawPlayHud();
        }

        void StepHost(float dt, PilotInput pi, OperatorInput oi)
        {
            if (Solo || hostRole == Role.Pilot) HostSim.P = pi; if (Solo || hostRole == Role.Operator) HostSim.O = oi; if (!(Solo && paused) && !Freeze) acc += dt; int guard = 0; while (acc >= Sim.Dt && guard++ < 12) { acc -= Sim.Dt; HostSim.Step(); } if (guard >= 12) acc = 0;
            foreach (var e in HostSim.Events.ToArray()) { OnEvent(e); if (net != null) net.Send(Msg.Event, w => e.Write(w)); } HostSim.Events.Clear();
            if (net != null && (sendCd -= dt) < 0) { sendCd = .05f; net.Send(Msg.State, w => { S.Sync(new Wire(w)); HostSim.P.Write(w); HostSim.O.Write(w); }, true); }
        }
        void TypeLine() { foreach (char c in Inp.Typed) if (draft.Length < 48) draft += char.ToUpperInvariant(c); if (Inp.RawDown(Key.Backspace) && draft.Length > 0) draft = draft.Substring(0, draft.Length - 1); if (Inp.RawDown(Key.Escape)) typing = false; if (Inp.RawDown(Key.Enter)) { if (draft.Trim().Length > 0) Send(Cmd.Chat, text: draft); typing = false; } }

        // ------------------------------------------------------------------ hud and menus

        void DrawPlayHud()
        {
            var h = Rig.Hud; if (S.Phase != Phase.Ended) (ActiveRole == Role.Pilot ? (Seat)pilot : oper).DrawHud(h); int y = h.H - 42; subs.RemoveAll(s => s.At < Time.time); if (S.Phase == Phase.Ended) return; bool focus = OperatorFocus >= 0 && ActiveRole == Role.Operator;
            bool top = ActiveRole == Role.Pilot; if (focus) y = h.H - 34; if (top) y = 8 + (subs.Count - 1) * 12; // keep the instruments clear
            for (int i = subs.Count - 1; i >= 0; i--) { int w = PixelScreen.Width(subs[i].Show) + 8; h.Shade((h.W - w) / 2, y - 2, w, 11, Black, .75f); h.TextC(h.W / 2, y, subs[i].Show, White); y -= 12; }
            var t = Telex; if (t.Count > 0 && Time.time - t[t.Count - 1].At < 9 && !typing) { var s = t[t.Count - 1]; int w = PixelScreen.Width(s.Show) + 8; h.Shade((h.W - w) / 2, h.H - 12, w, 11, Black, .8f); h.TextC(h.W / 2, h.H - 10, s.Show, s.Mine ? Dim : Amber); }
            if (typing) { h.Fill(0, h.H - 13, h.W, 13, Black); h.Text(6, h.H - 10, "TELEX> " + draft + (Mathf.Repeat(Time.time, .6f) < .3f ? "_" : ""), Amber); } if (voice.Talking) { h.Text(6, 6, "TALKING", Red); h.Box(52, 6, 42, 7, Dim); h.Fill(53, 7, (int)(40 * voice.Level), 5, Red); } if (!Solo && VoiceOn && voice.Status != "" && S.PhaseTime < 12 && S.Phase == Phase.Descent) h.Text(6, 6, voice.Status, Dim);
            if (Solo && !focus) h.TextR(h.W - 5, 5, "[TAB] SWITCH SEAT", Dim); if (card) DrawCard(h, ActiveRole, 26); if (paused) { h.Shade(0, 0, h.W, h.H, Black, .75f); h.TextC(h.W / 2, 50, "PAUSED", White, 2); if (!Solo) h.TextC(h.W / 2, 72, "THE SEA IS NOT", Dim); int py = 100; if (Button(h, h.W / 2, py, "RETURN")) paused = false; Options(h, py + 22); if (Button(h, h.W / 2, py + 96, "LEAVE THE DIVE")) OpenMenu(); }
        }
        static readonly string[] pilotCard = { "W S      AHEAD / ASTERN", "A D      TURN", "SHIFT CTRL (Q C)   UP / DOWN", "MOUSE    LOOK    RMB  LEAN CLOSER", "LMB      USE / HOLD ON WHEELS AND LEAKS", "F LAMP   R DRIVE   B BILGE PUMP", "G DRILL  Z X  DRILL RPM   E GRAB ARM", "SPACE    CAMERA FLASH", "0-9      RELAY KEYPAD", "V TALK (IT HEARS YOU)   T TELEX", "", "WATCH CO2: SCRUBBER WHEEL, LOWER LEFT.", "DARK 'LINE' LAMP = NOBODY IS TALKING." };
        static readonly string[] operCard = { "LMB      LEAN INTO A SCREEN", "RMB      LEAN BACK    Q E  NEXT SCREEN", "W S      WINCH OUT / IN (ALWAYS WORKS)", "CHART    SPACE PING   LMB MARK   G DECOY", "HYDRO    MOUSE TURNS THE DIAL", "TETHER   SPACE  PULSE THE CABLE", "MISSION  1-8  IDENTIFY SPECIMEN", "CODEX    A D  TURN PAGES", "V TALK   T TELEX", "", "SLACK BETWEEN 10 AND 40.", "THE GENERATOR BREAKER IS BEHIND YOU." };
        void DrawCard(PixelScreen h, Role r, int y) { var c = r == Role.Pilot ? pilotCard : operCard; int w = 270, x = (h.W - w) / 2; h.Shade(x, y, w, 24 + c.Length * 11, Black, .85f); h.Box(x, y, w, 24 + c.Length * 11, Dim); h.TextC(h.W / 2, y + 6, r == Role.Pilot ? "PILOT" : "OPERATOR", Amber); for (int i = 0; i < c.Length; i++) h.Text(x + 10, y + 20 + i * 11, c[i], White); }

        bool Button(PixelScreen h, int cx, int y, string t, bool enabled = true, bool on = false)
        {
            var m = Rig.Mouse(Inp.MousePos); int w = PixelScreen.Width(t) + 14; bool over = enabled && m.x >= cx - w / 2 && m.x < cx + w / 2 && m.y >= y - 4 && m.y < y + 11; if (over) { h.Shade(cx - w / 2, y - 4, w, 15, Amber, .9f); h.TextC(cx, y, t, Black); } else { if (on) h.Box(cx - w / 2, y - 4, w, 15, Amber); h.TextC(cx, y, t, enabled ? on ? Amber : White : Dim); }
            if (over && Inp.RawClick) { Audio.One("click", .5f); return true; } return false;
        }
        void Options(PixelScreen h, int y)
        {
            int c = h.W / 2; h.TextC(c, y, "MOUSE " + Sensitivity.ToString("0.0"), White); if (Button(h, c - 70, y, "-")) Set(-.1f, 0); if (Button(h, c + 70, y, "+")) Set(.1f, 0); y += 18; h.TextC(c, y, "VOLUME " + Mathf.RoundToInt(Volume * 10), White); if (Button(h, c - 70, y, "-")) Set(0, -.1f); if (Button(h, c + 70, y, "+")) Set(0, .1f); y += 18;
            if (Button(h, c, y, "VOICE CHAT: " + (VoiceOn ? "ON" : "OFF"))) { VoiceOn = !VoiceOn; PlayerPrefs.SetInt("hadal.voice", VoiceOn ? 1 : 0); if (!VoiceOn) voice.Close(); else if (screen == Screen_.Play && !Solo) voice.Open(); }
        }
        void Set(float s, float v) { Sensitivity = Mathf.Clamp(Sensitivity + s, .1f, 4); Volume = Mathf.Clamp01(Volume + v); PlayerPrefs.SetFloat("hadal.sens", Sensitivity); PlayerPrefs.SetFloat("hadal.vol", Volume); }

        void MenuBackdrop(float dt)
        {
            if (menuView == null) { Rig.Lights.Clear(); Rig.Fog = Color.black; Rig.Ambient = Color.black; Rig.Fade = 0; return; }
            float t = Time.time * .035f; var p = menuGen.Start + new Vector3(Mathf.Sin(t) * 5, -4.5f + Mathf.Sin(t * 1.7f), Mathf.Cos(t) * 5); float yaw = Time.time * 2.2f; var rot = Quaternion.Euler(4, yaw, Mathf.Sin(t * 3) * 3); Rig.Cam.transform.SetPositionAndRotation(p, rot); Rig.Cam.fieldOfView = 60; var f = rot * Vector3.forward;
            Rig.Fog = WorldView.Water(3800); Rig.FogDensity = .026f; Rig.Ambient = new Color(.003f, .005f, .007f); Rig.Lights.Clear(); Rig.Lights.Add(HLight.Spot(p + Vector3.down * .5f, f, 46, 34, new Color(1.5f, 1.5f, 1.25f))); Rig.Fade = 0; Rig.Vignette = 1.7f; Rig.Wobble = .12f; var s = new SimState { Phase = Phase.Descent, Pos = p }; float a = Time.time * .16f; s.ListenerPos = p + new Vector3(Mathf.Cos(a) * 17, 5, Mathf.Sin(a) * 17); s.ListenerDir = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); s.Snapped = true; menuView.Tick(s, p, true, dt);
        }

        void DrawMenus()
        {
            var h = Rig.Hud; int c = h.W / 2; Inp.Locked = true;
            switch (screen)
            {
                case Screen_.Menu:
                    h.Shade(c - 118, 24, 236, 218, Black, .5f); h.TextC(c, 34, "HADAL LINE", White, 3); h.TextC(c, 62, "ONE SINKS. ONE LISTENS.", Dim); int y = 88; if (Button(h, c, y, "HOST A ROOM")) HostRoom(hostRole); y += 18; if (Button(h, c, y, "JOIN WITH A CODE")) { screen = Screen_.Room; notice = ""; roomCode = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "SOLO (BOTH SEATS)")) { StartSolo(UnityEngine.Random.Range(1, 1 << 30), difficulty); return; } y += 18; if (Button(h, c, y, "HOW TO PLAY")) screen = Screen_.HowTo; y += 18; if (Button(h, c, y, "SETTINGS")) screen = Screen_.Settings; y += 18; if (Button(h, c, y, "SAME NETWORK (NO INTERNET)")) { screen = Screen_.Join; notice = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "QUIT")) Application.Quit(); h.TextC(c, 222, notice, Red); h.TextR(h.W - 5, h.H - 10, "V" + Application.version, Dim); break;
                case Screen_.HowTo:
                    h.Shade(20, 10, h.W - 40, 250, Black, .8f); h.TextC(c, 18, "HOW TO PLAY", Amber, 2); string[] txt = { "TWO PEOPLE, TWO SCREENS. DO NOT LOOK AT EACH OTHER'S.", "THE PILOT SITS IN A STEEL BALL 3800 METRES DOWN. ONE SMALL WINDOW, A COMPASS, NO MAP. WHATEVER BREAKS, THE PILOT FIXES.", "THE OPERATOR SITS TOPSIDE WITH THE CHART, THE HYDROPHONE, THE WINCH AND THE CODEX, AND CANNOT SEE ANYTHING THE PILOT SEES.", "FOUR ORDERS EACH DIVE. EVERY ONE NEEDS BOTH OF YOU. THEN DROP THE BALLAST AND SURVIVE THE WAY UP.", "ONE THING DOWN THERE HUNTS BY SOUND. OTHERS ONLY MOVE IN THE DARK. YOU CANNOT BE QUIET AND KEEP THE LIGHTS ON AND KEEP BREATHING ALL AT ONCE.", "AND NOT EVERY VOICE ON THE LINE BELONGS TO YOUR PARTNER." }; int ty = 42; foreach (var s in txt) ty = h.Wrap(34, ty, (h.W - 68) / 6, s, White, 10) + 5; if (Button(h, c, 244, "BACK")) screen = Screen_.Menu; break;
                case Screen_.Settings: h.Shade(c - 118, 50, 236, 170, Black, .7f); h.TextC(c, 62, "SETTINGS", Amber, 2); Options(h, 96); h.TextC(c, 158, "HOLD [V] TO TALK. RECENT SPEECH STAYS IN", Dim); h.TextC(c, 168, "MEMORY FOR ONE DIVE. THINGS MAY REPEAT IT.", Dim); if (Button(h, c, 198, "BACK")) screen = Screen_.Menu; break;
                case Screen_.Room:
                    bool calling = net != null; if (!calling) { roomCode = RelayLink.CleanCode(roomCode + Inp.Typed); if (Inp.RawDown(Key.Backspace) && roomCode.Length > 0) roomCode = roomCode.Substring(0, roomCode.Length - 1); if (Inp.PasteDown) roomCode = RelayLink.CleanCode(GUIUtility.systemCopyBuffer); }
                    h.Shade(c - 140, 40, 280, 190, Black, .7f); h.TextC(c, 52, "JOIN WITH A CODE", Amber, 2); h.TextC(c, 80, "TYPE OR PASTE YOUR PARTNER'S ROOM CODE", Dim); h.Box(c - 90, 92, 180, 27, Dim); h.TextC(c, 99, roomCode + (!calling && Mathf.Repeat(Time.time, .6f) < .3f ? "_" : " "), White, 2);
                    if (calling) h.TextC(c, 140, "CALLING" + new string('.', 1 + (int)(Time.time * 2) % 3), Amber); else { if (Button(h, c - 45, 138, "PASTE")) roomCode = RelayLink.CleanCode(GUIUtility.systemCopyBuffer); if (Button(h, c + 45, 138, "CONNECT", roomCode.Length >= 6) || Inp.RawDown(Key.Enter) && roomCode.Length > 0) JoinRoom(roomCode); }
                    h.TextC(c, 172, notice, Red); if (Button(h, c, 206, "BACK")) OpenMenu(); break;
                case Screen_.Join:
                    if (finder == null && dev == null) finder = NetLink.Listen();
                    foreach (char ch in Inp.Typed) if (address.Length < 40 && (char.IsLetterOrDigit(ch) || ch == '.' || ch == ':' || ch == '-')) address += ch; if (Inp.RawDown(Key.Backspace) && address.Length > 0) address = address.Substring(0, address.Length - 1);
                    h.Shade(c - 140, 40, 280, 190, Black, .7f); h.TextC(c, 48, "SAME NETWORK", Amber, 2); if (Button(h, c, 68, "HOST ON THIS NETWORK")) { HostLobby(hostRole); break; } h.TextC(c, 84, "OR TYPE YOUR PARTNER'S ADDRESS", Dim); h.Box(c - 100, 94, 200, 17, Dim); h.TextC(c, 99, address + (Mathf.Repeat(Time.time, .6f) < .3f ? "_" : " "), White); if ((Button(h, c, 124, "CONNECT") || Inp.RawDown(Key.Enter)) && address.Length > 0 && net == null) { PeerReady = false; JoinHost(address); }
                    if (finder?.Found != null) { h.TextC(c, 148, "HEARD ON YOUR NETWORK:", Dim); if (Button(h, c, 162, finder.Found) && net == null) { PeerReady = false; JoinHost(finder.Found); } } else h.TextC(c, 152, "LISTENING FOR HOSTS ON YOUR NETWORK...", Dim); h.TextC(c, 186, notice.Length > 44 ? notice.Substring(0, 44) : notice, Red); if (Button(h, c, 210, "BACK")) { finder?.Dispose(); finder = null; OpenMenu(); } break;
                case Screen_.Lobby:
                    bool host = net != null && net.IsHost, ready = PeerReady && HasPeer; h.Shade(c - 170, 16, 340, 240, Black, .7f); h.TextC(c, 26, "PRE-DIVE", Amber, 2); var mine = host ? hostRole : hostRole == Role.Pilot ? Role.Operator : Role.Pilot; h.TextC(c, 50, "YOUR SEAT", Dim); if (host) { if (Button(h, c - 56, 64, "PILOT (BELOW)", true, hostRole == Role.Pilot)) { hostRole = Role.Pilot; SendLobby(); } if (Button(h, c + 62, 64, "OPERATOR (TOPSIDE)", true, hostRole == Role.Operator)) { hostRole = Role.Operator; SendLobby(); } } else h.TextC(c, 64, mine == Role.Pilot ? "PILOT (BELOW)" : "OPERATOR (TOPSIDE)", White);
                    h.TextC(c, 88, "CONTRACT", Dim); if (host) { for (int i = 0; i < 3; i++) if (Button(h, c, 102 + i * 16, contracts[i], true, difficulty == i)) { difficulty = i; SendLobby(); } } else h.TextC(c, 118, contracts[difficulty], White);
                    if (host) { if (ready) { h.TextC(c, 160, "PARTNER ON THE LINE", Amber); } else if (net is RelayLink) {
                            string rc = net.Code; if (rc == null) h.TextC(c, 172, "OPENING A ROOM" + new string('.', 1 + (int)(Time.time * 2) % 3), Dim); else { h.TextC(c, 153, "ROOM CODE - SEND IT TO YOUR PARTNER", Dim); h.TextC(c, 164, rc, Amber, 3); if (Button(h, c, 194, Time.time < copiedUntil ? "COPIED" : "COPY CODE")) { GUIUtility.systemCopyBuffer = rc; copiedUntil = Time.time + 2; } } } else { h.TextC(c, 158, "WAITING FOR A PARTNER. YOUR ADDRESS:", Dim); var ips = addresses ??= NetLink.LocalAddresses(); for (int i = 0; i < Mathf.Min(3, ips.Count); i++) h.TextC(c, 171 + i * 10, ips[i], White); h.TextC(c, 204, "PORT 47777 TCP", Dim); } if (Button(h, c, 220, "DIVE", ready)) { StartAsHost(UnityEngine.Random.Range(1, 1 << 30)); return; } } else h.TextC(c, 170, "WAITING FOR THE HOST TO RELEASE THE CLAMPS", Dim); if (Button(h, c, 240, "LEAVE")) OpenMenu(); break;
            }
        }
        List<string> addresses; float copiedUntil;

        void DrawReport()
        {
            var h = Rig.Hud; h.Clear(Black); int c = h.W / 2; bool home = S.End == EndReason.Recovered || S.End == EndReason.Aborted; string head = S.End switch { EndReason.Recovered => "CAPSULE RECOVERED", EndReason.Aborted => "DIVE ABORTED", EndReason.Imploded => "HULL LOST", EndReason.Flooded => "CAPSULE FLOODED", EndReason.Suffocated => "NO RESPONSE FROM PILOT", _ => "NO RESPONSE FROM SHIP" };
            string body = S.End switch { EndReason.Recovered => "OCCUPANTS SENT DOWN: 1.\nOCCUPANTS COUNTED AT THE HATCH: 2.", EndReason.Aborted => "THE PILOT IS ALIVE. THE CLIENT IS NOT PLEASED.", EndReason.Imploded => "IT TOOK ABOUT TWO MILLISECONDS. THE HYDROPHONE KEPT RECORDING. IT IS STILL RECORDING.", EndReason.Flooded => "THE LINE STAYED OPEN FOR ELEVEN MINUTES AFTER THE WATER REACHED THE MICROPHONE.", EndReason.Suffocated => "THE CAPSULE WAS WINCHED UP INTACT. THE PILOT WAS NOT INSIDE.", _ => "THE CONTROL ROOM DOOR WAS OPEN. THE FLOOR WAS WET. THE PILOT WENT ON REPORTING FOR ANOTHER HOUR." };
            h.TextC(c, 34, head, home ? Amber : Red, 2); int y = 64; foreach (var para in body.Split('\n')) foreach (var l in PilotSeat.Split(para, 58)) { h.TextC(c, y, l, White); y += 11; } y = 122; int m = (int)(S.Time / 60), sec = (int)(S.Time % 60); void Row(string a, string b) { h.Text(c - 100, y, a, Dim); h.TextR(c + 100, y, b, White); y += 12; }
            Row("ORDERS COMPLETE", S.DoneCount + " / 4"); Row("TIME BELOW", $"{m}:{sec:00}"); Row("HULL", Mathf.Max(0, S.Hull).ToString("0") + "%"); Row("OXYGEN LEFT", S.O2.ToString("0") + "%"); Row("MISTAKES", S.Strikes.ToString()); int score = S.DoneCount * 20 + (S.End == EndReason.Recovered ? 20 : 0) + (home ? (int)(S.Hull * .1f) : 0) - S.Strikes * 5 - (S.Snapped ? 5 : 0); Row("GRADE", !home ? "LOST AT SEA" : score >= 100 ? "A" : score >= 85 ? "B" : score >= 60 ? "C" : "D");
            if (Solo) { if (Button(h, c - 50, 226, "DIVE AGAIN")) { StartSolo(UnityEngine.Random.Range(1, 1 << 30), difficulty); return; } if (Button(h, c + 50, 226, "MENU")) OpenMenu(); }
            else if (net != null && net.IsHost) { if (Button(h, c, 226, "BACK TO PRE-DIVE")) { net.Send(Msg.ToLobby); ClearDive(); screen = Screen_.Lobby; } } else { h.TextC(c, 218, "WAITING FOR THE HOST", Dim); if (Button(h, c, 236, "LEAVE")) OpenMenu(); }
        }
    }
}
