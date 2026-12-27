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

        public Ps1Rig Rig { get; private set; } public AudioDirector Audio { get; private set; } public SimState S { get; private set; } = new SimState(); public WorldGen World { get; private set; } public Navigator Nav { get; private set; } public Sim HostSim { get; private set; }
        public bool Bot; public float Sensitivity = 1, Volume = .8f; public bool VoiceOn = true, Hints = true, Solo; public Role ActiveRole { get; private set; } = Role.Pilot; public PilotInput LastPilotInput; public EngineerInput LastEngineerInput;
        public readonly List<Line> Chat = new List<Line>(); public float Breath { get; private set; } public PilotSeat Pilot => pilot; public EngineerSeat Engineer => eng; public Cabin Ball => cabin; public bool Outside => ActiveRole == Role.Engineer && S.Out;

        Screen_ screen = Screen_.Menu; Link net; NetLink finder; Voice voice; WorldView view; WorldGen menuGen; WorldView menuView; Transform menuBall; Cabin cabin; PilotSeat pilot; EngineerSeat eng; Role hostRole = Role.Pilot; int difficulty; int seed; string address = "", roomCode = "", notice = ""; bool paused, typing, card; string draft = "";
        float acc, sendCd, beatCd, sinceState, fade = 1, glitch, white, endTime, photoUntil, lookSum, lastYaw, lastPitch; int learned, howPage; Vector3 vPos, vDiver, vDiverVel; float vYaw, vPitch, vRoll; bool wasOut; readonly List<Line> subs = new List<Line>(); readonly PixelScreen photo = new PixelScreen(160, 110); Bots bots; DevHarness dev;
        static readonly float[] hardness = { .6f, 1f, 1.35f }; static readonly string[] contracts = { "FIRST DIVE (EASY)", "STANDARD", "NO SURVIVORS (HARD)" };
        static readonly Color32 Amber = new Color32(255, 186, 84, 255), Dim = new Color32(132, 120, 92, 255), Red = new Color32(230, 60, 44, 255), White = new Color32(222, 220, 204, 255), Black = new Color32(0, 0, 0, 255);

        void Awake()
        {
            culture = System.Globalization.CultureInfo.CurrentCulture; System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; // 0.5, never 0,5
            Application.runInBackground = true; QualitySettings.vSyncCount = 1; Sensitivity = PlayerPrefs.GetFloat("hadal.sens", 1); Volume = PlayerPrefs.GetFloat("hadal.vol", .8f); VoiceOn = PlayerPrefs.GetInt("hadal.voice", 1) == 1; Hints = dev != null || PlayerPrefs.GetInt("hadal.hints", 1) == 1; address = PlayerPrefs.GetString("hadal.addr", "");
            dev = DevHarness.FromArgs(this); AudioListener.volume = dev != null ? 0 : Volume; // automated tests are always silent
            GameWindow.Begin(dev == null);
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
        public bool Freeze; public void SnapView() { vPos = S.Pos; vYaw = S.Yaw; } public void TestRole(Role r) => ActiveRole = r; public void TestPhoto() => OnEvent(new GameEvent { Type = Ev.Photo, Pos = S.Pos }); public string ScreenName => screen.ToString(); public bool Typing => typing; public bool Paused => paused; public Voice VoiceBox => voice; public void TestScreen(string n) => screen = (Screen_)Enum.Parse(typeof(Screen_), n); public void TestMenu() => OpenMenu(); public void JoinHostFromTest(string a) { screen = Screen_.Join; PeerReady = false; JoinHost(a); }
        public bool PeerReady; public bool InPlay => screen == Screen_.Play; public bool HasPeer => net != null && net.Connected; public void SetDifficulty(int d) => difficulty = d;

        void ClearDive() { eng?.DestroyVisor(); cabin?.Destroy(); view?.Destroy(); cabin = null; pilot = null; eng = null; view = null; HostSim = null; bots = null; S = new SimState(); Resources.UnloadUnusedAssets(); voice.Close(); Audio.Silence(); Chat.Clear(); subs.Clear(); photoUntil = 0; Rig.Wobble = Rig.Glitch = Rig.White = Rig.Red = Rig.Under = Rig.Fade = 0; }

        void BeginDive(int sd, Role role, bool host)
        {
            ClearDive(); if (menuView != null) { menuView.Destroy(); menuView = null; Destroy(menuBall.gameObject); } seed = sd; ActiveRole = role; if (host) { HostSim = new Sim(sd, hardness[difficulty]) { Solo = Solo && !Bot }; S = HostSim.S; World = HostSim.W; } else { S = new SimState { Phase = Phase.Descent }; World = new WorldGen(sd); S.Pos = World.Start + Vector3.up * 900; }
            Nav = new Navigator(World); view = new WorldView(transform, World); cabin = new Cabin(this); pilot = new PilotSeat(this, cabin.Ball); eng = new EngineerSeat(this, cabin.Ball);
            vPos = S.Pos; vYaw = S.Yaw; acc = 0; fade = 1; glitch = white = lookSum = 0; learned = 0; paused = typing = wasOut = false; screen = Screen_.Play; LastPilotInput = default; LastEngineerInput = default; if (Bot && !Freeze) bots = new Bots(S, World, (r, c, a) => Send(c, a, null, r)); if (!Solo && VoiceOn && !Bot) voice.Open();
        }

        /// <summary>Discrete actions. The host applies them directly, a guest sends them down the line.</summary>
        public void Send(Cmd c, int a = 0, string text = null, Role? role = null)
        {
            var r = role ?? ActiveRole; if (HostSim != null) HostSim.Command(r, c, a, text); else net?.Send(Msg.Command, w => { w.Write((byte)c); w.Write(a); w.Write(text ?? ""); });
        }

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
                    case Msg.Engineer: if (HostSim != null && hostRole != Role.Engineer) HostSim.O = LastEngineerInput = EngineerInput.Read(r); break;
                    case Msg.Command: { var c = (Cmd)r.ReadByte(); int a = r.ReadInt32(); string t = r.ReadString(); HostSim?.Command(Other(hostRole), c, a, t); break; }
                    case Msg.Voice: voice.Receive(p.Data); break;
                }
                else switch (p.Type)
                {
                    case Msg.Full: notice = "THAT LINE IS TAKEN, OR RUNS ANOTHER VERSION"; net.Dispose(); net = null; PeerReady = false; if (!Dialling) screen = Screen_.Room; break;
                    case Msg.Lobby: hostRole = (Role)r.ReadByte(); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); if (Dialling) screen = Screen_.Lobby; break;
                    case Msg.Start: { int sd = r.ReadInt32(); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); hostRole = (Role)r.ReadByte(); BeginDive(sd, Other(hostRole), false); break; }
                    case Msg.State: if (screen == Screen_.Play || screen == Screen_.Report) { S.Sync(new Wire(r)); var a = PilotInput.Read(r); var b = EngineerInput.Read(r); if (ActiveRole == Role.Engineer) LastPilotInput = a; else LastEngineerInput = b; sinceState = 0; } break;
                    case Msg.Event: if (screen == Screen_.Play || screen == Screen_.Report) OnEvent(GameEvent.Read(r)); break;
                    case Msg.Voice: voice.Receive(p.Data); break;
                    case Msg.ToLobby: ClearDive(); screen = Screen_.Lobby; break;
                }
            }
        }
        static Role Other(Role r) => r == Role.Pilot ? Role.Engineer : Role.Pilot;
        void SendLobby() => net?.Send(Msg.Lobby, w => { w.Write((byte)hostRole); w.Write((byte)difficulty); });

        // ------------------------------------------------------------------ events

        void Sub(string t, float hold = 3.5f) { subs.RemoveAll(x => x.Show == t); subs.Add(new Line { Show = t, At = Time.time + hold }); if (subs.Count > 3) subs.RemoveAt(0); }
        void Jolt(float a) { pilot?.Shake(a); eng?.Shake(a); }

        void OnEvent(GameEvent e)
        {
            Audio.OnEvent(e); bool p = ActiveRole == Role.Pilot, outside = Outside;
            switch (e.Type)
            {
                case Ev.Chat: { bool mine = (Role)(e.B & 1) == ActiveRole; Chat.Add(new Line { Show = (mine ? "YOU: " : "PARTNER: ") + e.S, Mine = mine, At = Time.time }); if (Chat.Count > 30) Chat.RemoveAt(0); if (!mine) Audio.One("telex", .6f); break; }
                case Ev.Mimic: voice.Mimic(e.A); break; // only ever something a partner really said
                case Ev.Collide: Jolt(.4f + e.A * .2f); glitch = Mathf.Max(glitch, .25f); break; case Ev.Groan: Sub("[HULL GROANS]", 2); Jolt(.12f); break;
                case Ev.LeakBurst: Sub("[THE HULL CRACKS]"); Jolt(.6f); break; case Ev.LeakSealed: Sub("LEAK WELDED SHUT. HULL REPAIRED"); break; case Ev.FuseBlown: Sub("[A FUSE BLOWS]"); break;
                case Ev.Shock: cabin?.Flash(); white = Mathf.Max(white, .22f); glitch = Mathf.Max(glitch, .3f); Jolt(.3f); break; case Ev.Wrong: Sub(e.S, 3); break; case Ev.DrillJam: Sub("[THE DRILL JAMS]"); Jolt(.8f); break;
                case Ev.Photo: if (view != null) { photoUntil = Time.time + 7; var undo = view.StageOmen(S.PhotoOmen, e.Pos, S.Yaw); Rig.Photograph(photo, e.Pos, S.Yaw, S.Pitch); undo?.Invoke(); white = .5f; } break;
                case Ev.TaskDone: Sub(e.A >= 4 ? "THAT IS ALL OF THEM. TIME TO GO HOME" : $"JOB DONE. {4 - (int)e.A} LEFT", 5); break; case Ev.HatchOpen: fade = Mathf.Max(fade, ActiveRole == Role.Engineer ? 1 : 0); if (p) Sub("YOUR PARTNER IS OUTSIDE"); break; case Ev.HatchShut: if (!p) fade = .9f; else Sub("YOUR PARTNER IS BACK INSIDE"); break;
                case Ev.DiverHurt: if (outside) { Jolt(1.4f); glitch = .8f; Rig.Red = .6f; } else Sub("[YOUR PARTNER IS HURT]"); break; case Ev.DiverDown: if (!outside) Sub("[NO ANSWER ON THE RADIO]", 5); break;
                case Ev.SharkSeen: Sub("[SOMETHING HUGE IS IN THE WATER]", 4); break; case Ev.SharkCharge: Jolt(.3f); break; case Ev.SharkHurt: Sub(e.A > 0 ? "[IT TURNS BACK FOR ANOTHER RUN]" : "[THE SHARK VEERS AWAY]"); break; case Ev.SharkBite: Jolt(e.B == 1 && !outside ? .3f : 2.2f); glitch = 1; if (e.B == 0) Sub("[IT BITES THE BALL]"); break;
                case Ev.SquidSeen: Sub("[TWO LIGHTS IN THE DARK, FAR APART]", 4); break; case Ev.SquidWatch: Jolt(.25f); break; case Ev.SquidGrab: Jolt(1.8f); glitch = .7f; break; case Ev.SquidLeave: Sub("[THE SQUID LOSES INTEREST]"); break;
                case Ev.SuitSeen: Sub("[HEAVY FOOTSTEPS ON THE SEA FLOOR]", 4); break; case Ev.SuitCling: Sub("[METAL HANDS ON THE HATCH]"); Jolt(.5f); break; case Ev.SuitForce: Jolt(.18f); break; case Ev.SuitIn: Sub("[THE HATCH OPENS. WATER POURS IN]", 5); Jolt(2); glitch = 1; break; case Ev.SuitGrab: Jolt(1); glitch = .6f; break; case Ev.SuitFall: Sub("[THE SUIT FALLS. IT IS EMPTY]"); break;
                case Ev.Weights: Sub("WEIGHTS AWAY. GOING UP", 5); Jolt(1.4f); break; case Ev.PhaseChange: if (e.B == (int)Phase.Dive) { Sub("ON THE SEA FLOOR. 3800 METRES DOWN", 5); Jolt(.5f); } break; case Ev.Ended: endTime = Time.time; if (e.B == (int)EndReason.Imploded) { glitch = 1; white = 1; } break;
            }
        }

        // ------------------------------------------------------------------ main loop

        void Update()
        {
            Inp.Hook(); float dt = Mathf.Min(Time.deltaTime, .1f); AudioListener.volume = dev != null ? 0 : Volume; GameWindow.Tick(); Rig.Resize(); Rig.Hud.Clear(PixelScreen.Clear0); dev?.Tick(); Pump();
            if (screen == Screen_.Play || screen == Screen_.Report) Play(dt); else { MenuBackdrop(dt); Audio.Menu(); DrawMenus(); }
            bool free = screen != Screen_.Play || paused; if (!Application.isBatchMode) { Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free; }
            Inp.Typed = "";
        }
        void LateUpdate() { Rig.Present(); dev?.AfterPicture(); if (Application.isBatchMode && dev != null && dev.WantsPicture) Rig.RenderNow(); }

        void Play(float dt)
        {
            bool playing = screen == Screen_.Play; sinceState += dt;
            if (playing)
            {
                if (typing) TypeLine(); else if (!paused && (Inp.RawDown(Key.T) || Inp.RawDown(Key.Enter))) { typing = true; draft = ""; Inp.Typed = ""; } else if (Inp.RawDown(Key.Escape)) paused = !paused; if (Inp.RawDown(Key.F1)) card = !card;
                if (Solo && !typing && !paused && Inp.RawDown(Key.Tab)) { ActiveRole = Other(ActiveRole); fade = .7f; Audio.One("trip", .4f); }
            }
            Inp.Locked = paused || typing || !playing || S.Phase == Phase.Ended;

            // voice first, its loudness is a gameplay input
            bool ptt = playing && !paused && !typing && Inp.Held(Key.V) && !Solo; voice.Tick(ptt, S.Out ? .72f : 1, 1, b => net?.Send(Msg.Voice, w => w.Write(b), true));

            // where things appear to be right now, between two updates of the truth
            float ahead = Mathf.Min(.15f, HostSim != null ? acc : sinceState); var tp = S.Pos + S.Vel * ahead; float k = 1 - Mathf.Exp(-dt * 11); vPos = (vPos - tp).sqrMagnitude > 400 ? tp : Vector3.Lerp(vPos + S.Vel * dt, tp, k); vYaw = Mathf.LerpAngle(vYaw + S.YawVel * dt, S.Yaw + S.YawVel * ahead, k); vPitch = Mathf.Lerp(vPitch, S.Pitch, k); vRoll = Mathf.Lerp(vRoll, S.Roll, k);

            if (S.Out != wasOut) { wasOut = S.Out; vDiver = S.DiverPos; vDiverVel = S.DiverVel; } if (S.Out) { if (ActiveRole == Role.Engineer) Sim.MoveDiver(ref vDiver, ref vDiverVel, LastEngineerInput, S, World, LastPilotInput.Reel, dt); else vDiver += S.DiverVel * dt; var dt2 = S.DiverPos + S.DiverVel * ahead; vDiver = (vDiver - dt2).sqrMagnitude > 25 ? dt2 : Vector3.Lerp(vDiver, dt2, 1 - Mathf.Exp(-dt * (HostSim != null ? 12 : 4))); }

            if ((navCd -= dt) < 0) { navCd = .15f; Nav.Tick(S.Pos, World.Current(S)); } cabin.Pose(vPos, vYaw, vPitch, vRoll); var pi = default(PilotInput); var ei = default(EngineerInput); if (ActiveRole == Role.Pilot) { eng.HideVisor(); pi = pilot.Tick(dt); } else ei = eng.Tick(dt, vDiver);
            if (bots != null && playing) { if (Solo || ActiveRole == Role.Pilot) pi = bots.Pilot(dt); if (Solo || ActiveRole == Role.Engineer) ei = bots.Engineer(dt); } if (!playing) { pi = default; ei = default; } if (Solo && bots == null) { if (ActiveRole == Role.Pilot) { ei.LookYaw = LastEngineerInput.LookYaw; ei.LookPitch = LastEngineerInput.LookPitch; } else { pi.LookYaw = LastPilotInput.LookYaw; pi.LookPitch = LastPilotInput.LookPitch; } }
            if (Freeze) { if (ActiveRole == Role.Pilot) ei = LastEngineerInput; else pi = LastPilotInput; }
            if (Solo || ActiveRole == Role.Pilot) LastPilotInput = pi; if (Solo || ActiveRole == Role.Engineer) LastEngineerInput = ei; Learn(pi, ei);

            if (HostSim != null) StepHost(dt, pi, ei); else if (net != null && (sendCd -= dt) < 0) { sendCd = 1 / 30f; if (ActiveRole == Role.Pilot) net.Send(Msg.Pilot, w => pi.Write(w), true); else net.Send(Msg.Engineer, w => ei.Write(w), true); }
            bool alarm = (S.Hull < 35 || S.Air < 15 || S.Water > 45 || S.Suit == SuitMode.Cling || S.Shark == SharkMode.Charge || S.Squid == SquidMode.Grab) && Mathf.Repeat(Time.time * 1.6f, 1) < .5f && S.Phase != Phase.Descent;
            view.Tick(S, cabin.Ball, vDiver, LastEngineerInput, Outside, true, dt); pilot.Animate(dt); eng.Animate(dt); cabin.Tick(S, ActiveRole, LastPilotInput, LastEngineerInput, Outside, dt); cabin.Light(S, ActiveRole, LastEngineerInput, vDiver, view.SparkAt, alarm, dt); Audio.Tick(S, playing);
            float fear = S.Shark == SharkMode.Charge || S.Squid == SquidMode.Watch || S.Squid == SquidMode.Grab || S.Suit == SuitMode.Cling || S.Suit == SuitMode.Hold ? .55f : S.Shark != SharkMode.Away || S.Suit == SuitMode.Walk ? .3f : 0; Breath = Mathf.MoveTowards(Breath, Mathf.Clamp01(.2f + fear + (S.Out ? .15f : 0) + (Outside ? (100 - S.DiverAir) * .004f : 0)), dt * .4f);
            bool under = !Outside && S.Water > 0 && .15f < Cabin.WaterLevel(S); Rig.Under = Mathf.Lerp(Rig.Under, Outside ? .55f : under ? 1 : 0, dt * 8); Rig.Wobble = Outside ? .16f + (30 - Mathf.Min(30, S.DiverAir)) * .015f : S.Air < 15 ? .4f : 0; Rig.Red = Mathf.MoveTowards(Rig.Red, S.Air < 8 ? .5f : 0, dt * .5f); Rig.Vignette = 1.35f + (1 - S.Hull / 100) * .5f + (S.AnyLight ? 0 : .3f);

            fade = Mathf.MoveTowards(fade, 0, dt * .7f); glitch = Mathf.MoveTowards(glitch, 0, dt * .8f); white = Mathf.MoveTowards(white, 0, dt * 1.9f); float over = S.Phase == Phase.Ended ? Time.time - endTime : 0; float dead = S.Phase == Phase.Ended ? Mathf.Clamp01((over - .5f) * 1.2f) : 0; Rig.Fade = Mathf.Max(fade, dead); Rig.White = white; Rig.Glitch = glitch;
            if (S.Phase == Phase.Ended && playing && over > 3.2f) { screen = Screen_.Report; paused = typing = false; voice.Close(); } if (screen == Screen_.Report) DrawReport(); else DrawPlayHud();
        }

        float navCd;

        void StepHost(float dt, PilotInput pi, EngineerInput ei)
        {
            if (Solo || hostRole == Role.Pilot) HostSim.P = pi; if (Solo || hostRole == Role.Engineer) HostSim.O = ei; if (!(Solo && paused) && !Freeze) acc += dt; int guard = 0; while (acc >= Sim.Dt && guard++ < 12) { acc -= Sim.Dt; HostSim.Step(); } if (guard >= 12) acc = 0;
            foreach (var e in HostSim.Events.ToArray()) { OnEvent(e); if (net != null) net.Send(Msg.Event, w => e.Write(w)); } HostSim.Events.Clear();
            if (net != null && (sendCd -= dt) < 0) { sendCd = .05f; net.Send(Msg.State, w => { S.Sync(new Wire(w)); HostSim.P.Write(w); HostSim.O.Write(w); }, true); }
        }
        void TypeLine() { foreach (char c in Inp.Typed) if (draft.Length < 48) draft += char.ToUpperInvariant(c); if (Inp.RawDown(Key.Backspace) && draft.Length > 0) draft = draft.Substring(0, draft.Length - 1); if (Inp.RawDown(Key.Escape)) typing = false; if (Inp.RawDown(Key.Enter)) { if (draft.Trim().Length > 0) Send(Cmd.Chat, 0, draft); typing = false; } }

        // ------------------------------------------------------------------ hud and menus

        /// <summary>Ticks off the controls people try on the way down, so everyone arrives knowing their own.</summary>
        void Learn(PilotInput p, EngineerInput e)
        {
            if (S.Phase != Phase.Descent || Bot) return; bool pil = ActiveRole == Role.Pilot; float y = pil ? pilot.LookYaw : eng.LookYaw, q = pil ? pilot.LookPitch : eng.LookPitch; lookSum += Mathf.Abs(y - lastYaw) + Mathf.Abs(q - lastPitch); lastYaw = y; lastPitch = q; int k = pil ? 0 : 4; void Did(int i, bool b) { if (b && (learned >> (k + i) & 1) == 0) { learned |= 1 << (k + i); Audio.One("click", .6f, 1.4f); } }
            Did(0, lookSum > 90); if (pil) { Did(1, Mathf.Abs(p.Turn) > .5f); Did(2, !Inp.Locked && Inp.Down(Key.F)); Did(3, !Inp.Locked && Inp.Down(Key.Space)); } else { Did(1, !Inp.Locked && Inp.Down(Key.F)); Did(2, Inp.Zoom); Did(3, e.Pump); }
        }
        static readonly string[] lessons = { "[MOUSE] LOOK AROUND", "[A] [D] TURN THE BALL", "[F] HEADLAMP OFF AND ON", "[SPACE] SHOCK THE HULL", "[MOUSE] LOOK AROUND", "[F] CABIN LIGHT OFF AND ON", "[RMB] LEAN IN TO THE SONAR", "[Q] HOLD TO PUMP WATER" };
        static readonly string[] roles = { "YOU ARE THE PILOT. YOU DRIVE.", "YOU ARE THE ENGINEER. YOU FIX." };

        void DrawPlayHud()
        {
            var h = Rig.Hud; if (S.Phase == Phase.Ended) return; bool pil = ActiveRole == Role.Pilot; (pil ? (Seat)pilot : eng).DrawHud(h); int c = h.W / 2;
            if (Hints)
            {
                // what to do, always in the same place
                string title = Coach.Title(S, World), step = Coach.Step(S, World, ActiveRole, Solo), alert = Coach.Alert(S, World, ActiveRole, Solo); if (alert != null && (S.Squid != SquidMode.Away && S.Squid != SquidMode.Leave || S.Shark == SharkMode.Charge || S.Suit == SuitMode.Cling || S.Suit == SuitMode.Hold || S.Out && S.DiverAir <= 0)) step = "THIS CAN WAIT"; int w = Mathf.Max(PixelScreen.Width(title), PixelScreen.Width(step)) + 12; h.Shade(c - w / 2, 4, w, 25, Black, .68f); h.TextC(c, 8, title, Dim); h.TextC(c, 18, step, White);
                if (alert != null) { int y0 = pil && S.Phase == Phase.Dive ? 62 : 34; var ls = Seat.Split(alert, Mathf.Min(52, h.W / 6 - 6)); bool hot = S.Shark != SharkMode.Away || S.Squid != SquidMode.Away || S.Suit != SuitMode.Away || S.Out && S.DiverAir <= 0; foreach (var l in ls) { int aw = PixelScreen.Width(l) + 12; h.Shade(c - aw / 2, y0, aw, 13, hot ? new Color32(120, 14, 8, 255) : new Color32(110, 70, 8, 255), hot && Mathf.Repeat(Time.time, .5f) < .25f ? .95f : .7f); h.TextC(c, y0 + 3, l, White); y0 += 13; } }
                string keys = Coach.Keys(S, World, ActiveRole); h.Shade(0, h.H - 11, h.W, 11, Black, .6f); h.TextC(c, h.H - 9, keys, Dim);
                if (S.Phase == Phase.Descent) { int x = 8, y = 44, k = pil ? 0 : 4; h.Shade(x - 4, y - 5, 190, 68, Black, .6f); h.Text(x, y, roles[(int)ActiveRole], Amber); for (int i = 0; i < 4; i++) { bool d = (learned >> (k + i) & 1) == 1; h.Box(x, y + 13 + i * 12, 7, 7, d ? Good : Dim); if (d) h.Fill(x + 2, y + 15 + i * 12, 3, 3, Good); h.Text(x + 12, y + 13 + i * 12, lessons[k + i], d ? Good : White); } }
                else if (!Outside) { int y = h.H - 52; void V(string n, float v, bool bad) { h.Shade(3, y - 2, 74, 10, Black, .5f); h.Text(5, y, n, bad ? Red : Dim); h.Box(38, y, 36, 6, bad ? Red : Dim); h.Fill(39, y + 1, (int)(34 * Mathf.Clamp01(v / 100)), 4, bad ? Red : White); y += 10; } V("HULL", S.Hull, S.Hull < 35); V("AIR", S.Air, S.Air < 20); V("WATER", S.Water, S.Water > 45); V("POWER", S.Power, S.Power < 15); }
            }
            subs.RemoveAll(s => s.At < Time.time); int sy = h.H - 26; if (Outside) sy = h.H - 54; for (int i = subs.Count - 1; i >= 0; i--) { int w = PixelScreen.Width(subs[i].Show) + 8; h.Shade(c - w / 2, sy - 2, w, 11, Black, .75f); h.TextC(c, sy, subs[i].Show, White); sy -= 12; }
            if (!typing) for (int i = Chat.Count - 1, y = 150; i >= 0 && i > Chat.Count - 4 && Time.time - Chat[i].At < 12; i--, y -= 11) { int w = PixelScreen.Width(Chat[i].Show) + 8; h.Shade(3, y - 2, w, 11, Black, .8f); h.Text(7, y, Chat[i].Show, Chat[i].Mine ? Dim : Amber); }
            if (Time.time < photoUntil) { int x = h.W - photo.W - 10, y = 90; h.Fill(x - 5, y - 5, photo.W + 10, photo.H + 22, new Color32(206, 200, 178, 255)); h.Blit(photo, x, y); h.Text(x, y + photo.H + 5, photoUntil - Time.time < 4.5f && S.PhotoOmen > 0 ? "WHAT IS THAT BEHIND IT" : "PHOTO TAKEN", Black); }
            if (typing) { h.Fill(0, h.H - 13, h.W, 13, Black); h.Text(6, h.H - 10, "SAY> " + draft + (Mathf.Repeat(Time.time, .6f) < .3f ? "_" : ""), Amber); } if (voice.Talking) { h.Text(6, 6, "TALKING", Red); h.Box(52, 6, 42, 7, Dim); h.Fill(53, 7, (int)(40 * voice.Level), 5, Red); } if (!Solo && VoiceOn && voice.Status != "" && S.PhaseTime < 12 && S.Phase == Phase.Descent) h.Text(6, 34, voice.Status, Dim);
            if (Solo) h.TextR(h.W - 5, h.H - 22, S.Out && pil ? "[TAB] SWITCH TO THE DIVER" : "[TAB] SWITCH SEAT", Amber); if (card) DrawCard(h, ActiveRole, 40); if (paused) { h.Shade(0, 0, h.W, h.H, Black, .78f); h.TextC(c, 40, "PAUSED", White, 2); if (!Solo) h.TextC(c, 62, "THE SEA IS NOT", Dim); int py = 86; if (Button(h, c, py, "RETURN")) paused = false; Options(h, py + 22); if (Button(h, c, py + 132, "LEAVE THE DIVE")) OpenMenu(); }
        }
        static readonly Color32 Good = new Color32(120, 230, 140, 255);
        static readonly string[] pilotCard = { "W S      FORWARD / BACK", "A D      TURN", "SHIFT CTRL (Q C)   UP / DOWN", "F        HEADLAMP", "SPACE    SHOCK THE HULL", "R        REEL YOUR PARTNER IN (HOLD)", "E        DROP THE WEIGHTS, WHEN ALL IS DONE", "RMB      LEAN CLOSER", "V TALK (HOLD)    T TYPE", "", "SHARK: [SPACE] WHEN IT IS UNDER 20 M", "SQUID: LAMP OFF, HANDS OFF", "SUIT: TURN YOUR LAMP ON IT" };
        static readonly string[] engCard = { "G        HATCH: GO OUT, OR HOLD IT SHUT", "E        TOOL: DRILL, CAMERA", "Q        PUMP (HOLD)", "0-9      STATION CODE", "F        CABIN LIGHT", "LMB      CLICK FUSES, SWITCHES, WHEELS", "OUTSIDE  WASD SWIM, LMB WELD, F TORCH,", "         E GRAB / GO BACK IN", "V TALK (HOLD)    T TYPE", "", "SHARK: CALL OUT ITS DISTANCE", "SQUID: CABIN LIGHT OFF", "SUIT AT THE HATCH: HOLD [G]" };
        void DrawCard(PixelScreen h, Role r, int y) { var cc = r == Role.Pilot ? pilotCard : engCard; int w = 280, x = (h.W - w) / 2; h.Shade(x, y, w, 24 + cc.Length * 11, Black, .88f); h.Box(x, y, w, 24 + cc.Length * 11, Dim); h.TextC(h.W / 2, y + 6, r == Role.Pilot ? "PILOT" : "ENGINEER", Amber); for (int i = 0; i < cc.Length; i++) h.Text(x + 10, y + 20 + i * 11, cc[i], White); }

        bool Button(PixelScreen h, int cx, int y, string t, bool enabled = true, bool on = false)
        {
            var m = Rig.Mouse(Inp.MousePos); int w = PixelScreen.Width(t) + 14; bool over = enabled && m.x >= cx - w / 2 && m.x < cx + w / 2 && m.y >= y - 4 && m.y < y + 11; if (over) { h.Shade(cx - w / 2, y - 4, w, 15, Amber, .9f); h.TextC(cx, y, t, Black); } else { if (on) h.Box(cx - w / 2, y - 4, w, 15, Amber); h.TextC(cx, y, t, enabled ? on ? Amber : White : Dim); }
            if (over && Inp.RawClick) { Audio.One("click", .5f); return true; } return false;
        }
        void Options(PixelScreen h, int y)
        {
            int c = h.W / 2; h.TextC(c, y, "MOUSE " + Sensitivity.ToString("0.0"), White); if (Button(h, c - 70, y, "-")) Set(-.1f, 0); if (Button(h, c + 70, y, "+")) Set(.1f, 0); y += 18; h.TextC(c, y, "VOLUME " + Mathf.RoundToInt(Volume * 10), White); if (Button(h, c - 70, y, "-")) Set(0, -.1f); if (Button(h, c + 70, y, "+")) Set(0, .1f); y += 18;
            if (Button(h, c, y, "VOICE CHAT: " + (VoiceOn ? "ON" : "OFF"))) { VoiceOn = !VoiceOn; PlayerPrefs.SetInt("hadal.voice", VoiceOn ? 1 : 0); if (!VoiceOn) voice.Close(); else if (screen == Screen_.Play && !Solo) voice.Open(); } y += 18;
            if (Button(h, c, y, "ON-SCREEN HINTS: " + (Hints ? "ON" : "OFF"))) { Hints = !Hints; PlayerPrefs.SetInt("hadal.hints", Hints ? 1 : 0); } y += 18;
            if (Button(h, c, y, GameWindow.Label)) GameWindow.Toggle();
        }
        void Set(float s, float v) { Sensitivity = Mathf.Clamp(Sensitivity + s, .1f, 4); Volume = Mathf.Clamp01(Volume + v); PlayerPrefs.SetFloat("hadal.sens", Sensitivity); PlayerPrefs.SetFloat("hadal.vol", Volume); }

        void MenuBackdrop(float dt)
        {
            if (menuView == null) { Rig.Lights.Clear(); Rig.Fog = Color.black; Rig.Ambient = Color.black; Rig.Fade = 0; return; }
            // the ball hangs in the dark, lamp on, and the old one goes round it
            float t = Time.time * .06f; if (menuBall == null) { menuBall = new GameObject("menu ball").transform; menuBall.SetParent(transform, false); } var p = menuGen.Start + new Vector3(Mathf.Sin(t) * 4, -2.5f, Mathf.Cos(t) * 4); float yaw = Time.time * 2.2f; var rot = Quaternion.Euler(-2, yaw, Mathf.Sin(t * 3) * 3); Rig.Cam.transform.SetPositionAndRotation(p, rot); Rig.Cam.fieldOfView = 60; var f = rot * Vector3.forward; menuBall.position = p + Vector3.down * 60;
            Rig.Fog = WorldView.Water(3800); Rig.FogDensity = .026f; Rig.Ambient = new Color(.003f, .005f, .007f); Rig.Lights.Clear(); Rig.Lights.Add(HLight.Spot(p + Vector3.down * .5f, f, 46, 34, new Color(1.5f, 1.5f, 1.25f))); Rig.Fade = 0; Rig.Vignette = 1.7f; Rig.Wobble = .12f; Rig.Under = Rig.Red = 0; float a = Time.time * .22f; menuView.Tick(new SimState { Phase = Phase.Descent, Pos = p, Shark = SharkMode.Circle, SharkPos = p + new Vector3(Mathf.Cos(a) * 15, 3.5f, Mathf.Sin(a) * 15), SharkDir = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) }, menuBall, p, default, false, true, dt);
        }

        void DrawMenus()
        {
            var h = Rig.Hud; int c = h.W / 2; Inp.Locked = true;
            switch (screen)
            {
                case Screen_.Menu:
                    h.Shade(c - 118, 24, 236, 218, Black, .5f); h.TextC(c, 34, "HADAL LINE", White, 3); h.TextC(c, 62, "TWO PEOPLE. ONE STEEL BALL. 3800 METRES.", Dim); int y = 88; if (Button(h, c, y, "HOST A ROOM")) HostRoom(hostRole); y += 18; if (Button(h, c, y, "JOIN WITH A CODE")) { screen = Screen_.Room; notice = ""; roomCode = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "SOLO PRACTICE")) { StartSolo(UnityEngine.Random.Range(1, 1 << 30), difficulty); return; } y += 18; if (Button(h, c, y, "HOW TO PLAY")) { screen = Screen_.HowTo; howPage = 0; } y += 18; if (Button(h, c, y, "SETTINGS")) screen = Screen_.Settings; y += 18; if (Button(h, c, y, "SAME NETWORK (NO INTERNET)")) { screen = Screen_.Join; notice = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "QUIT")) Application.Quit(); h.TextC(c, 222, notice, Red); h.TextR(h.W - 5, h.H - 10, "V" + Application.version, Dim); h.Text(5, h.H - 10, GameWindow.Full ? "[F11] WINDOW" : "[F11] FULLSCREEN", Dim); break;
                case Screen_.HowTo:
                    h.Shade(20, 10, h.W - 40, 250, Black, .82f); h.TextC(c, 18, howPage == 0 ? "HOW TO PLAY" : "WHAT LIVES DOWN THERE", Amber, 2); int ty = 44; void Entry(string a, string b) { h.Text(34, ty, a, Amber); ty = h.Wrap(34, ty + 11, (h.W - 68) / 6, b, White, 10) + 7; }
                    if (howPage == 0) { Entry("YOU SIT BACK TO BACK IN A STEEL BALL", "DO FOUR JOBS ON THE SEA FLOOR, THEN GO HOME. THE GAME ALWAYS TELLS YOU THE NEXT STEP. TALK TO EACH OTHER: HOLD [V]."); Entry("PILOT", "DRIVES. FOLLOW THE ARROW TO EACH JOB. WORKS THE HEADLAMP AND THE ELECTRIC SHOCK. REELS THE PARTNER IN."); Entry("ENGINEER", "WATCHES THE SONAR, DRILLS, TAKES PHOTOS, TYPES CODES, CHANGES FUSES AND PUMPS WATER."); Entry("LEAKS", "CAN ONLY BE FIXED FROM OUTSIDE. THE ENGINEER SWIMS OUT THROUGH THE HATCH AND WELDS THE CRACK. WATCH YOUR AIR."); }
                    else { Entry("THE SHARK", "OLDER THAN PEOPLE. IT CIRCLES, THEN CHARGES. LET IT COME CLOSE. UNDER 20 METRES, SHOCK THE HULL. TOO EARLY DOES NOTHING. THE ENGINEER SEES THE DISTANCE, THE PILOT HAS THE BUTTON."); Entry("THE SQUID", "EYES AS BIG AS YOUR WINDOW. LIGHT DRAWS IT. BOTH OF YOU: LIGHTS OFF, HANDS OFF, UNTIL IT GETS BORED. NEVER SHOCK IT."); Entry("THE SUIT", "AN OLD DIVING SUIT WITH NOBODY IN IT. IT CANNOT MOVE WHILE YOUR LAMP IS ON IT. IF IT REACHES THE HATCH: ENGINEER HOLDS IT SHUT, PILOT SHAKES IT OFF."); }
                    if (Button(h, c - 60, 246, howPage == 0 ? "THE MONSTERS >" : "< THE BASICS")) howPage = 1 - howPage; if (Button(h, c + 60, 246, "BACK")) screen = Screen_.Menu; break;
                case Screen_.Settings: h.Shade(c - 128, 44, 256, 184, Black, .7f); h.TextC(c, 54, "SETTINGS", Amber, 2); Options(h, 84); h.TextC(c, 180, "HOLD [V] TO TALK. RECENT SPEECH STAYS IN", Dim); h.TextC(c, 190, "MEMORY FOR ONE DIVE. THINGS MAY REPEAT IT.", Dim); if (Button(h, c, 212, "BACK")) screen = Screen_.Menu; break;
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
                    bool host = net != null && net.IsHost, ready = PeerReady && HasPeer; h.Shade(c - 170, 16, 340, 240, Black, .7f); h.TextC(c, 26, "PRE-DIVE", Amber, 2); var mine = host ? hostRole : Other(hostRole); h.TextC(c, 50, "YOUR SEAT", Dim); if (host) { if (Button(h, c - 62, 64, "PILOT (DRIVES)", true, hostRole == Role.Pilot)) { hostRole = Role.Pilot; SendLobby(); } if (Button(h, c + 62, 64, "ENGINEER (FIXES)", true, hostRole == Role.Engineer)) { hostRole = Role.Engineer; SendLobby(); } } else h.TextC(c, 64, mine == Role.Pilot ? "PILOT (DRIVES)" : "ENGINEER (FIXES)", White);
                    h.TextC(c, 88, "DIFFICULTY", Dim); if (host) { for (int i = 0; i < 3; i++) if (Button(h, c, 102 + i * 16, contracts[i], true, difficulty == i)) { difficulty = i; SendLobby(); } } else h.TextC(c, 118, contracts[difficulty], White);
                    if (host) { if (ready) { h.TextC(c, 160, "PARTNER ON THE LINE", Amber); } else if (net is RelayLink) {
                            string rc = net.Code; if (rc == null) h.TextC(c, 172, "OPENING A ROOM" + new string('.', 1 + (int)(Time.time * 2) % 3), Dim); else { h.TextC(c, 153, "ROOM CODE - SEND IT TO YOUR PARTNER", Dim); h.TextC(c, 164, rc, Amber, 3); if (Button(h, c, 194, Time.time < copiedUntil ? "COPIED" : "COPY CODE")) { GUIUtility.systemCopyBuffer = rc; copiedUntil = Time.time + 2; } } } else { h.TextC(c, 158, "WAITING FOR A PARTNER. YOUR ADDRESS:", Dim); var ips = addresses ??= NetLink.LocalAddresses(); for (int i = 0; i < Mathf.Min(3, ips.Count); i++) h.TextC(c, 171 + i * 10, ips[i], White); h.TextC(c, 204, "PORT 47777 TCP", Dim); } if (Button(h, c, 220, "DIVE", ready)) { StartAsHost(UnityEngine.Random.Range(1, 1 << 30)); return; } } else h.TextC(c, 170, "WAITING FOR THE HOST TO RELEASE THE CLAMPS", Dim); if (Button(h, c, 240, "LEAVE")) OpenMenu(); break;
            }
        }
        List<string> addresses; float copiedUntil;

        void DrawReport()
        {
            var h = Rig.Hud; h.Clear(Black); int c = h.W / 2; bool home = S.End == EndReason.Recovered; string head = S.End switch { EndReason.Recovered => "YOU MADE IT HOME", EndReason.Imploded => "THE HULL GAVE WAY", EndReason.Flooded => "THE BALL FLOODED", EndReason.Suffocated => "THE AIR RAN OUT", _ => "THE ENGINEER NEVER CAME BACK" };
            string body = S.End switch { EndReason.Recovered => "PEOPLE SENT DOWN: 2.\nPEOPLE COUNTED AT THE HATCH: 3.", EndReason.Imploded => "IT TOOK ABOUT TWO MILLISECONDS.\nTIP: SHOCK THE SHARK UNDER 20 METRES. WELDING ALSO REPAIRS THE HULL.", EndReason.Flooded => "THE LIGHTS STAYED ON FOR ANOTHER HOUR.\nTIP: WELD LEAKS EARLY. THE PUMP ONLY BUYS TIME.", EndReason.Suffocated => "THE BALL WAS FOUND SHUT, FROM THE INSIDE.\nTIP: AIR IS YOUR CLOCK. KEEP MOVING BETWEEN JOBS.", _ => "THE HOSE CAME UP CUT. THE SUIT CAME UP LATER, WALKING.\nTIP: PILOT, HOLD [R] TO REEL A DIVER IN BEFORE THEIR AIR RUNS OUT." };
            h.TextC(c, 34, head, home ? Amber : Red, 2); int y = 64; foreach (var para in body.Split('\n')) foreach (var l in Seat.Split(para, 64)) { h.TextC(c, y, l, White); y += 11; } y = 122; int m = (int)(S.Time / 60), sec = (int)(S.Time % 60); void Row(string a, string b) { h.Text(c - 100, y, a, Dim); h.TextR(c + 100, y, b, White); y += 12; }
            Row("JOBS DONE", S.DoneCount + " / 4"); Row("TIME BELOW", $"{m}:{sec:00}"); Row("HULL", Mathf.Max(0, S.Hull).ToString("0") + "%"); Row("AIR LEFT", S.Air.ToString("0") + "%"); Row("TIMES OUTSIDE", S.Dives.ToString()); Row("THINGS THAT CAME", S.Faced.ToString()); int score = S.DoneCount * 20 + (S.End == EndReason.Recovered ? 20 : 0) + (home ? (int)(S.Hull * .1f) : 0) - S.Mistakes * 5; Row("GRADE", !home ? "LOST AT SEA" : score >= 105 ? "A" : score >= 85 ? "B" : score >= 60 ? "C" : "D");
            if (Solo) { if (Button(h, c - 50, 226, "DIVE AGAIN")) { StartSolo(UnityEngine.Random.Range(1, 1 << 30), difficulty); return; } if (Button(h, c + 50, 226, "MENU")) OpenMenu(); }
            else if (net != null && net.IsHost) { if (Button(h, c, 226, "BACK TO PRE-DIVE")) { net.Send(Msg.ToLobby); ClearDive(); screen = Screen_.Lobby; } } else { h.TextC(c, 218, "WAITING FOR THE HOST", Dim); if (Button(h, c, 236, "LEAVE")) OpenMenu(); }
        }
    }
}
