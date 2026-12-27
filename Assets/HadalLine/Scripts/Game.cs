using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>Entry point: menus, network glue, and the loop that ties simulation, seats, sound and picture together.</summary>
    public sealed class Game : MonoBehaviour
    {
        enum Screen_ { Menu, HowTo, Settings, Room, Join, Play, Report }
        public struct Line { public string Show; public bool Mine; public float At; }

        public Ps1Rig Rig { get; private set; } public AudioDirector Audio { get; private set; } public SimState S { get; private set; } = new SimState(); public WorldGen World { get; private set; } public Navigator Nav { get; private set; } public Sim HostSim { get; private set; }
        public bool Bot; public float Sensitivity = 1, Volume = .8f; public bool VoiceOn = true, Hints = true, ScaresOn = true, Solo; public Role ActiveRole { get; private set; } = Role.Pilot;
        /// <summary>What each seat is holding, as far as this machine knows.</summary>
        public readonly SeatInput[] LastIn = new SeatInput[2];
        public readonly List<Line> Chat = new List<Line>(); public float Breath { get; private set; } public PilotSeat Pilot => pilot; public EngineerSeat Engineer => eng; public Cabin Ball => cabin; public bool Outside => S.C[(int)ActiveRole].Out; Seat Mine => ActiveRole == Role.Pilot ? (Seat)pilot : eng; Crew Me => S.C[(int)ActiveRole];
        /// <summary>Where the pilot's arrow points. Usually the truth.</summary>
        public Vector3 GoalAim { get; private set; } public float GoalRange { get; private set; }
        /// <summary>A sonar contact that only exists in the head of whoever is looking.</summary>
        public float GhostBlip { get; private set; } public float GhostYaw { get; private set; }
        /// <summary>What the pilot's notes say instead, for a moment, when the pilot is the only one who can read it.</summary>
        public string Lie { get; private set; }
        /// <summary>The thermometer on the outside of the ball.</summary>
        public float HeatOutside { get; private set; } = 4;

        Screen_ screen = Screen_.Menu; Link net; NetLink finder; Voice voice; WorldView view; Cabin cabin; PilotSeat pilot; EngineerSeat eng; Horrors horrors; Transform ghostFace; Sim menuSim; WorldView menuView; Cabin menuCabin; Role hostRole = Role.Pilot; int difficulty, seed; string address = "", roomCode = "", notice = ""; bool paused, typing, card; string draft = "";
        float acc, sendCd, beatCd, sinceState, fade = 1, glitch, white, endTime, photoUntil, lookSum, lastYaw, lastPitch, stars, ghostCd = 8, faceT, madT, lieT, tuneT, goneT; bool didFuse; Phantom lastPhantom; int learned, howPage, best; bool wasDry; Vector3 vPos; readonly Vector3[] vDiver = new Vector3[2], vDiverVel = new Vector3[2]; readonly bool[] wasOut = new bool[2]; float vYaw, vPitch, vRoll; readonly List<Line> subs = new List<Line>(); readonly PixelScreen photo = new PixelScreen(160, 110); Bots bots; DevHarness dev;
        static readonly float[] hardness = { .6f, 1f, 1.35f }; static readonly string[] contracts = { "FIRST DIVE (EASY)", "STANDARD", "NO SURVIVORS (HARD)" };
        static readonly Color32 Amber = new Color32(255, 186, 84, 255), Dim = new Color32(132, 120, 92, 255), Red = new Color32(230, 60, 44, 255), White = new Color32(222, 220, 204, 255), Black = new Color32(0, 0, 0, 255), Good = new Color32(120, 230, 140, 255), Violet = new Color32(200, 140, 255, 255);

        void Awake()
        {
            culture = System.Globalization.CultureInfo.CurrentCulture; System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; // 0.5, never 0,5
            Application.runInBackground = true; QualitySettings.vSyncCount = 1; Sensitivity = PlayerPrefs.GetFloat("hadal.sens", 1); Volume = PlayerPrefs.GetFloat("hadal.vol", .8f); VoiceOn = PlayerPrefs.GetInt("hadal.voice", 1) == 1; best = PlayerPrefs.GetInt("hadal.best", 0); address = PlayerPrefs.GetString("hadal.addr", "");
            dev = DevHarness.FromArgs(this); Hints = dev != null || PlayerPrefs.GetInt("hadal.hints", 1) == 1; ScaresOn = dev != null || PlayerPrefs.GetInt("hadal.scares", 1) == 1; AudioListener.volume = dev != null ? 0 : Volume; // automated tests are always silent
            GameWindow.Begin(dev == null);
            Rig = new Ps1Rig(transform); Audio = new AudioDirector(this); var v = new GameObject("Voice", typeof(AudioSource)); v.transform.SetParent(transform, false); voice = v.AddComponent<Voice>(); horrors = new Horrors(transform); if (dev == null) OpenMenu(); else dev.Begin();
        }
        System.Globalization.CultureInfo culture;
        void OnDestroy() { if (culture != null) System.Globalization.CultureInfo.CurrentCulture = culture; net?.Dispose(); finder?.Dispose(); Inp.Unhook(); }

        // ------------------------------------------------------------------ session

        void OpenMenu()
        {
            screen = Screen_.Menu; net?.Dispose(); net = null; finder?.Dispose(); finder = null; PeerReady = false; ClearDive(); Solo = false; paused = typing = false;
            if (menuSim == null) { menuSim = new Sim(1977, 1); menuView = new WorldView(transform, menuSim.W); menuCabin = new Cabin(this); }
        }
        void ClearMenu() { if (menuSim == null) return; menuView.Destroy(); menuCabin.Destroy(); menuSim = null; menuView = null; menuCabin = null; }
        static int NewSeed => UnityEngine.Random.Range(1, 1 << 28);

        /// <summary>Opens a line and puts you straight into the ball, hanging from the ship. Your partner climbs in when they have the code.</summary>
        public void HostRoom(Role role, int? sd = null) { hostRole = role; net?.Dispose(); PeerReady = false; net = RelayLink.Host(); notice = ""; StartAsHost(sd ?? NewSeed); }
        public void HostLan(Role role, int? sd = null) { hostRole = role; net?.Dispose(); PeerReady = false; net = NetLink.Host(dev != null); if (net.Error != null) { notice = net.Error; net.Dispose(); net = null; screen = Screen_.Menu; return; } notice = ""; StartAsHost(sd ?? NewSeed); }
        public void JoinRoom(string code) { roomCode = RelayLink.CleanCode(code); screen = Screen_.Room; PeerReady = false; if (roomCode.Length < 6) { notice = "A ROOM CODE HAS AT LEAST 6 CHARACTERS"; return; } net?.Dispose(); net = RelayLink.Join(roomCode); notice = ""; }
        public void JoinHost(string a) { address = a.Trim(); if (dev == null) PlayerPrefs.SetString("hadal.addr", address); net?.Dispose(); net = NetLink.Join(address); notice = "DIALLING " + address.ToUpperInvariant() + " ..."; }
        public string RoomCode => net?.Code; public string LinkError => net?.Error ?? notice; bool Dialling => screen == Screen_.Join || screen == Screen_.Room;
        public void StartSolo(int sd, int diff) { Solo = true; hostRole = Role.Pilot; difficulty = diff; BeginDive(sd, Role.Pilot, true); }
        void StartAsHost(int sd) { BeginDive(sd, hostRole, true); if (PeerReady) Welcome(); }
        /// <summary>The partner is on the line: tell them which dive this is and let them take the other seat.</summary>
        void Welcome() { S.Partner = true; S.Ready = 0; net.Send(Msg.Start, w => { w.Write(seed); w.Write((byte)difficulty); w.Write((byte)hostRole); }); }

        // test hooks used by DevHarness
        public bool Freeze, HoldReady; public void SnapView() { vPos = S.Pos; vYaw = S.Yaw; vPitch = S.Pitch; vRoll = S.Roll; for (int i = 0; i < 2; i++) { vDiver[i] = S.C[i].Pos; vDiverVel[i] = Vector3.zero; } } public void TestRole(Role r) => ActiveRole = r; public void TestEvent(GameEvent e) => OnEvent(e); public string ScreenName => screen.ToString(); public bool Typing => typing; public bool Paused => paused; public Voice VoiceBox => voice; public void TestMenu() => OpenMenu(); public void JoinHostFromTest(string a) { screen = Screen_.Join; PeerReady = false; JoinHost(a); } public bool Scaring => horrors.Active; public void TestAgain() => StartAsHost(NewSeed); public void TestGhost(float face, float mad, float blip) { faceT = face; madT = mad; GhostBlip = blip; GhostYaw = S.Yaw + 60; } public void TestPhantom(Phantom p, float luck) => view.Phantoms.Begin(p, S, (int)ActiveRole, Rig.Cam.transform, luck); public void TestLie(string t) { Lie = t; lieT = 5; } public Transform SceneRoot => view.Root;
        public bool PeerReady; public bool InPlay => screen == Screen_.Play; public bool HasPeer => net != null && net.Connected; public int Difficulty => difficulty; public void SetDifficulty(int d) => difficulty = d;

        void ClearDive() { pilot?.DestroyVisor(); eng?.DestroyVisor(); cabin?.Destroy(); view?.Destroy(); if (ghostFace != null) Destroy(ghostFace.gameObject); ghostFace = null; cabin = null; pilot = null; eng = null; view = null; HostSim = null; bots = null; horrors.Stop(); S = new SimState(); Resources.UnloadUnusedAssets(); voice.Close(); Audio.Silence(); Chat.Clear(); subs.Clear(); photoUntil = 0; GhostBlip = faceT = madT = lieT = tuneT = goneT = stars = 0; Lie = null; didFuse = false; ghostCd = 8; LastIn[0] = LastIn[1] = default; Rig.Wobble = Rig.Glitch = Rig.White = Rig.Red = Rig.Under = Rig.Heat = Rig.Fade = 0; }

        void BeginDive(int sd, Role role, bool host)
        {
            ClearDive(); ClearMenu(); seed = sd; ActiveRole = role; if (host) { HostSim = new Sim(sd, hardness[difficulty]) { Solo = Solo && !Bot }; if (Solo) HostSim.S.Partner = true; S = HostSim.S; World = HostSim.W; } else { World = new WorldGen(sd); S = new SimState { Partner = true, Pos = World.Start + Vector3.up * (WorldGen.Fall + Sim.HangHeight) }; }
            cabin = new Cabin(this); pilot = new PilotSeat(this, cabin.Ball); eng = new EngineerSeat(this, cabin.Ball); Scenery(); vPos = S.Pos; vYaw = S.Yaw; acc = 0; fade = 1; glitch = white = lookSum = 0; learned = 0; paused = typing = false; wasOut[0] = wasOut[1] = false; wasDry = true; screen = Screen_.Play;
            if (Bot && !Freeze) bots = new Bots(S, () => World, (r, c, a) => { if (c != Cmd.Ready || !HoldReady) Send(c, a, null, r); }); if (!Solo && VoiceOn && !Bot) voice.Open();
        }
        /// <summary>Everything that belongs to one biome.</summary>
        void Scenery() { view?.Destroy(); Nav = new Navigator(World); view = new WorldView(transform, World) { Camera_ = Rig.Cam.transform }; view.Ears(Audio.Out); if (view.Top != null) view.Top.Thunder = () => Audio.One("thunder", Outside ? .3f : .6f, UnityEngine.Random.Range(.7f, 1.1f), UnityEngine.Random.Range(-.6f, .6f)); }

        /// <summary>Discrete actions. The host applies them directly, a guest sends them down the line.</summary>
        public void Send(Cmd c, int a = 0, string text = null, Role? role = null)
        {
            var r = role ?? ActiveRole; if (c == Cmd.Fuse && role == null) didFuse = true; if (HostSim == null) { net?.Send(Msg.Command, w => { w.Write((byte)c); w.Write(a); w.Write(text ?? ""); }); return; }
            if (c == Cmd.Swap) Swap(); else if (c == Cmd.Level) { if (S.Phase == Phase.Lobby) { difficulty = Mathf.Clamp(a, 0, 2); HostSim.Hard = hardness[difficulty]; Audio.One("click", .5f); SendLobby(); } } else HostSim.Command(r, c, a, text);
        }
        void Swap() { if (S.Phase != Phase.Lobby || Solo) return; hostRole = Other(hostRole); S.Ready = 0; Seated(hostRole); SendLobby(); }
        void Seated(Role r) { if (ActiveRole == r) return; ActiveRole = r; fade = .8f; Audio.One("trip", .4f); }

        void Pump()
        {
            if (net == null) return; net.Tick(); if ((beatCd -= Time.unscaledDeltaTime) < 0) { beatCd = 1; net.Send(Msg.Beat); }
            if (net.IsHost && !net.Connected) PeerReady = false; if (net.Connected && net.SilentFor > 20) net.Kick();
            for (int n = 0; n < 400 && net != null && net.Inbox.TryDequeue(out var p); n++) { try { Handle(p); } catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { Debug.LogWarning("Dropped a malformed packet: " + p.Type); } }
            if (net == null) return;
            if (net.IsHost && net.Error != null && !net.Connected) { string why = net.Error; OpenMenu(); notice = why; return; }
            if (!net.IsHost && Dialling) { if (net.Error != null) { notice = net.Error.ToUpperInvariant(); net.Dispose(); net = null; } else if (net.Connected && !PeerReady) { PeerReady = true; net.Send(Msg.Hello, w => w.Write(Link.Version)); } return; }
            if (net.Connected || Dialling) return; if (net.IsHost) { if (screen == Screen_.Report) return; if (S.Phase == Phase.Lobby) { if (S.Partner) { S.Partner = false; S.Ready = 0; Sub("YOUR PARTNER CLIMBED OUT"); } return; } } // the ball stays on the crane until somebody comes back
            OpenMenu(); notice = "THE LINE WENT DEAD. YOUR PARTNER IS GONE.";
        }

        void Handle(Link.Packet p)
        {
            using (var r = new BinaryReader(new MemoryStream(p.Data)))
            {
                if (net.IsHost) switch (p.Type)
                {
                    case Msg.Hello: if (r.ReadInt32() != Link.Version) { net.Send(Msg.Full); net.Kick(); notice = "PARTNER HAS A DIFFERENT GAME VERSION"; Sub(notice, 8); return; } PeerReady = true; Audio.One("done", .5f); if (HostSim != null && S.Phase == Phase.Lobby) { Sub("YOUR PARTNER CLIMBED IN"); Welcome(); } break;
                    case Msg.Input: if (HostSim != null) { int i = 1 - (int)hostRole; HostSim.In[i] = LastIn[i] = SeatInput.Read(r); } break;
                    case Msg.Command: { var c = (Cmd)r.ReadByte(); int a = r.ReadInt32(); string t = r.ReadString(); if (c == Cmd.Swap) Swap(); else if (c != Cmd.Level) HostSim?.Command(Other(hostRole), c, a, t); break; }
                    case Msg.Voice: voice.Receive(p.Data); break;
                }
                else switch (p.Type)
                {
                    case Msg.Full: OpenMenu(); screen = Screen_.Room; notice = "THAT LINE IS TAKEN, OR RUNS ANOTHER VERSION"; break;
                    case Msg.Lobby: hostRole = (Role)(r.ReadByte() & 1); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); if (screen == Screen_.Play) Seated(Other(hostRole)); break;
                    case Msg.Start: { int sd = r.ReadInt32(); difficulty = Mathf.Clamp(r.ReadByte(), 0, 2); hostRole = (Role)(r.ReadByte() & 1); BeginDive(sd, Other(hostRole), false); break; }
                    case Msg.State: if (screen == Screen_.Play || screen == Screen_.Report) { S.Sync(new Wire(r)); S.Biome = (byte)Mathf.Min(S.Biome, SimState.Biomes - 1); var a = SeatInput.Read(r); var b = SeatInput.Read(r); if (ActiveRole == Role.Engineer) LastIn[0] = a; else LastIn[1] = b; sinceState = 0; } break;
                    case Msg.Event: if (screen == Screen_.Play || screen == Screen_.Report) OnEvent(GameEvent.Read(r)); break;
                    case Msg.Voice: voice.Receive(p.Data); break;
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
            Audio.OnEvent(e); int me = (int)ActiveRole; bool outside = Outside, mine = e.B == me; var foe = (Foe)(e.B & 255);
            switch (e.Type)
            {
                case Ev.Chat: { bool my = (e.B & 1) == me; Chat.Add(new Line { Show = (my ? "YOU: " : "PARTNER: ") + e.S, Mine = my, At = Time.time }); if (Chat.Count > 30) Chat.RemoveAt(0); if (!my) Audio.One("telex", .6f); break; }
                case Ev.Mimic: if (mine) voice.Mimic(e.A); break; // only ever something a partner really said
                case Ev.Ready: if (!mine) Sub((S.Ready >> e.B & 1) == 1 ? "YOUR PARTNER IS READY" : "YOUR PARTNER IS NOT READY"); break;
                case Ev.Collide: Jolt(.4f + e.A * .2f); glitch = Mathf.Max(glitch, .25f); break; case Ev.Groan: Sub("[HULL GROANS]", 2); Jolt(.12f); break;
                case Ev.LeakBurst: Sub(e.A > 0 ? "[AN OLD SEAM SPLITS OPEN]" : "[THE HULL CRACKS]"); Jolt(.6f); break; case Ev.LeakSealed: Sub("LEAK WELDED SHUT"); break; case Ev.FuseBlown: Sub($"[THE {((Fuse)(e.B & 3)).ToString().ToUpperInvariant()} FUSE POPS OUT]"); break;
                case Ev.Overload: Sub("THREE FUSES. THE BOX CANNOT TAKE IT", 4); break; case Ev.Trip: Sub("[EVERY FUSE BLOWS AT ONCE]", 5); cabin?.Blackout(); Jolt(.7f); glitch = Mathf.Max(glitch, .5f); break; case Ev.Settle: Sub("[THE HULL BENDS. IT WILL NOT BEND BACK]", 5); break;
                case Ev.Zap: view?.Zapped(e.B); if ((Rig.Cam.transform.position - e.Pos).magnitude < 8 + e.A * 3) { Sub("[STUNG. THE ELECTRICITY IS OUT]", 2.5f); glitch = Mathf.Max(glitch, .55f); white = Mathf.Max(white, .28f); Jolt(.5f + e.A * .3f); } break;
                case Ev.VentHit: if ((Rig.Cam.transform.position - e.Pos).magnitude < 26) { Sub("[SCALDING STEAM. IT THROWS THE BALL UP]"); Jolt(1.5f); Rig.Red = Mathf.Max(Rig.Red, .35f); glitch = Mathf.Max(glitch, .25f); } break;
                case Ev.Shock: cabin?.Flash(); white = Mathf.Max(white, .22f); glitch = Mathf.Max(glitch, .3f); Jolt(.3f); break; case Ev.Flare: Sub("FLARE AWAY", 2); break; case Ev.Wrong: Sub(e.S, 3); break; case Ev.DrillJam: Sub("[THE DRILL JAMS]"); Jolt(.8f); break;
                case Ev.Photo: if (view != null) { photoUntil = Time.time + 7; var undo = view.StageOmen(S.PhotoOmen, e.Pos, e.A); Rig.Photograph(photo, e.Pos, e.A, S.Pitch); undo?.Invoke(); white = .5f; } break;
                case Ev.TaskDone: Sub(e.A > 0 ? "JOB DONE. ONE MORE, THEN WE GO DEEPER" : "BOTH JOBS DONE. FIND THE HOLE", 5); break; case Ev.HatchOpen: if (mine) fade = 1; else Sub("YOUR PARTNER IS OUTSIDE"); break; case Ev.HatchShut: if (mine) fade = .9f; else Sub("YOUR PARTNER IS BACK INSIDE"); break;
                case Ev.CrewHurt: if (mine) { Jolt(1.4f); glitch = .8f; Rig.Red = .6f; } else Sub("[YOUR PARTNER IS HURT]"); break; case Ev.CrewDown: if (!mine) Sub("[NO ANSWER ON THE RADIO]", 5); break;
                case Ev.Caught: Sub(mine ? "[SOMETHING HAS YOUR LEG]" : "[YOUR PARTNER IS CAUGHT]", 5); if (mine) { Jolt(1.3f); glitch = .7f; } break; case Ev.Freed: Sub(mine ? "YOU ARE FREE" : "YOUR PARTNER IS FREE"); break; case Ev.Snagged: Sub("[OLD NETS WRAP ROUND THE BALL]", 5); Jolt(1.2f); break; case Ev.SnagCut: Sub("THE NET FALLS AWAY"); Jolt(.4f); break;
                case Ev.Slap: if (mine) { Mine.Slapped(e.A); stars = 1; white = Mathf.Max(white, .18f); } else { cabin?.Slapped(e.B, e.A); cabin?.Swing(e.A, false); } if (Solo) cabin?.Slapped(e.B, e.A); break;
                case Ev.Punch: if (e.B / 3 == me) { cabin?.Swing(e.B % 3 == 0 ? -1 : 1, true); Jolt(.15f); } if (e.A <= 0) Sub("[ONE LETS GO]", 1.5f); break;
                case Ev.Scare: GetScared(foe, (e.B >> 8 >> me & 1) == 1); break;
                case Ev.Panic: Sub(mine ? "[YOU CANNOT BREATHE. YOU CANNOT MOVE]" : "[YOUR PARTNER IS SCREAMING]", 5); break; case Ev.Calmed: if (mine) Sub("YOU CAN THINK AGAIN"); break;
                case Ev.FoeSeen: Jolt(.12f); Sub(foe switch { Foe.Shark => "[SOMETHING HUGE IS IN THE WATER]", Foe.Suit => "[HEAVY FOOTSTEPS ON THE SEA FLOOR]", Foe.Lamprey => "[WET, QUICK THINGS, MANY OF THEM]", Foe.Squid => "[TWO LIGHTS IN THE DARK, FAR APART]", Foe.Listener => "[CLICKING. IT STOPS WHEN YOU STOP]", Foe.Crab => "[SCRAPING, COMING DOWN]", Foe.Angler => "[A SMALL, WARM LIGHT AHEAD]", Foe.Passenger => "[SOMEBODY BREATHES OUT]", _ => "[THE MUD IS MOVING]" }, 4); view?.Phantoms.Stop(); break;
                case Ev.FoePress: Jolt(foe == Foe.Crab ? 1.6f : foe == Foe.Hands ? 1.2f : .35f); break; case Ev.FoeGrip: Jolt(foe == Foe.Squid ? 1.8f : mine || outside ? 1 : .3f); glitch = Mathf.Max(glitch, .6f); break; case Ev.FoeHurt: Sub(foe == Foe.Shark && e.A > 0 ? "[IT TURNS BACK FOR ANOTHER RUN]" : "[IT DID NOT LIKE THAT]"); break; case Ev.FoeStep: Jolt(foe == Foe.Crab ? .12f : e.B < 0 ? .18f : 0); break;
                case Ev.FoeLeave: if (e.A == 0) Sub(foe switch { Foe.Shark => "[THE SHARK VEERS AWAY]", Foe.Suit => "[THE SUIT FALLS. IT IS EMPTY]", Foe.Lamprey => "[THE GLASS IS CLEAR]", Foe.Squid => "[THE SQUID LOSES INTEREST]", Foe.Listener => "[IT SWIMS ON]", Foe.Crab => "[IT LETS GO, SMOKING]", Foe.Angler => "[THE LIGHT GOES OUT]", Foe.Passenger => "[THERE ARE ONLY TWO OF YOU]", _ => "[THE HANDS SINK BACK INTO THE MUD]" }); break;
                case Ev.Drop: if (e.B < SimState.Biomes - 1) fade = 1; Jolt(1.4f); break; case Ev.PhaseChange: if (e.B == (int)Phase.Dive) { Sub($"{World.B.Name}. {S.Depth:0} METRES", 5); Jolt(.5f); } else if (e.B == (int)Phase.Descent && S.Biome == 0) { Sub("THE CRANE STARTS TO TURN", 4); Jolt(.6f); } break; case Ev.Ended: endTime = Time.time; if (e.B == (int)EndReason.Imploded) { glitch = 1; white = 1; } if (dev == null && S.Depth > best) { best = (int)S.Depth; PlayerPrefs.SetInt("hadal.best", best); } break;
            }
        }

        void GetScared(Foe f, bool me)
        {
            if (!me) { Sub("[YOUR PARTNER SCREAMS]"); return; } Rig.Red = .7f; if (!ScaresOn) { Jolt(.9f); Audio.One("hit", .6f); return; } horrors.Jump(f); Audio.Scream(f); Jolt(2.4f); glitch = 1; white = Mathf.Max(white, .35f);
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
            bool playing = screen == Screen_.Play; sinceState += dt; int me = (int)ActiveRole;
            if (playing)
            {
                if (typing) TypeLine(); else if (!paused && (Inp.RawDown(Key.T) || Inp.RawDown(Key.Enter))) { typing = true; draft = ""; Inp.Typed = ""; } else if (Inp.RawDown(Key.Escape)) paused = !paused; if (Inp.RawDown(Key.F1)) card = !card;
                if (!typing && !paused) { if (Solo && Inp.RawDown(Key.Tab)) { Seated(Other(ActiveRole)); me = (int)ActiveRole; } if (S.Phase == Phase.Lobby && RoomCode != null && Inp.RawDown(Key.C)) { GUIUtility.systemCopyBuffer = RoomCode; copiedUntil = Time.time + 2; Audio.One("click", .5f); } }
            }
            Inp.Locked = paused || typing || !playing || S.Phase == Phase.Ended;
            if (World.Biome != S.Biome) { World = HostSim != null ? HostSim.W : new WorldGen(seed, S.Biome); Scenery(); SnapView(); fade = 1; Resources.UnloadUnusedAssets(); } // the floor went away: somewhere else now

            // voice first, some things down here listen to it
            bool ptt = playing && !paused && !typing && Inp.Held(Key.V) && !Solo; voice.Tick(ptt, S.AnyOut ? .72f : 1, 1, b => net?.Send(Msg.Voice, w => w.Write(b), true));

            // where things appear to be right now, between two updates of the truth
            float ahead = Mathf.Min(.15f, HostSim != null ? acc : sinceState); var tp = S.Pos + S.Vel * ahead; float k = 1 - Mathf.Exp(-dt * 11); vPos = (vPos - tp).sqrMagnitude > 400 ? tp : Vector3.Lerp(vPos + S.Vel * dt, tp, k); vYaw = Mathf.LerpAngle(vYaw + S.YawVel * dt, S.Yaw + S.YawVel * ahead, k); vPitch = Mathf.Lerp(vPitch, S.Pitch, k); vRoll = Mathf.Lerp(vRoll, S.Roll, k);
            for (int i = 0; i < 2; i++)
            {
                var c = S.C[i]; if (c.Out != wasOut[i]) { wasOut[i] = c.Out; vDiver[i] = c.Pos; vDiverVel[i] = c.Vel; } if (!c.Out) continue; if (i == me) Sim.MoveDiver(ref vDiver[i], ref vDiverVel[i], LastIn[i], S, i, World, LastIn[1 - i].Reel && !S.C[1 - i].Out, dt); else vDiver[i] += c.Vel * dt; var at = c.Pos + c.Vel * ahead; vDiver[i] = (vDiver[i] - at).sqrMagnitude > 25 ? at : Vector3.Lerp(vDiver[i], at, 1 - Mathf.Exp(-dt * (HostSim != null ? 12 : 4)));
            }

            if ((navCd -= dt) < 0) { navCd = .15f; int job = World.Current(S); if (S.Phase == Phase.Dive) Nav.Tick(S.Pos, job); if (Sim.Lured(S)) { GoalAim = S.FoePos; GoalRange = S.FoeRange; } else if (job >= 0 && S.Phase == Phase.Dive) { var goal = World.Sites[job].Pos; GoalRange = Nav.Distance; GoalAim = Nav.Distance < 28 ? new Vector3(goal.x, 0, goal.z) : new Vector3(Nav.Aim.x, 0, Nav.Aim.y); } }
            cabin.Pose(vPos, vYaw, vPitch, vRoll); (me == 0 ? (Seat)eng : pilot).HideVisor(); var mine = Mine.Tick(dt, vDiver[me]); if (voice.Talking && voice.Level > .12f) mine.Noise = true; if (bots != null && playing) mine = bots.Think(me, dt); if (!playing) mine = default; LastIn[me] = mine;
            if (Solo && !Freeze) LastIn[1 - me] = bots != null && playing ? bots.Think(1 - me, dt) : LastIn[1 - me].Idle; Learn(mine); if (!playing && (HostSim == null)) mine = default;

            if (HostSim != null) StepHost(dt); else if (net != null && (sendCd -= dt) < 0) { sendCd = 1 / 30f; net.Send(Msg.Input, w => mine.Write(w), true); }
            if (view == null || World.Biome != S.Biome) return; // changed under our feet: the next frame builds it
            bool pressed = S.Foe != Foe.None && (S.Mode == Mode.Press || S.Mode == Mode.Grip), alarm = (S.Hull < 35 || S.Air < 15 || S.Water > 45 || S.Load > SimState.SafeLoad || pressed && S.Foe != Foe.Listener && S.Foe != Foe.Angler) && Mathf.Repeat(Time.time * 1.6f, 1) < .5f && S.Phase == Phase.Dive && S.Foe != Foe.Squid;
            Ghosts(dt, playing); view.Tick(S, cabin.Ball, vDiver, LastIn, me, dt); pilot.Animate(dt); eng.Animate(dt); cabin.Gone = goneT > 0; cabin.Tick(S, ActiveRole, LastIn, Outside, madT > 0, dt); cabin.Light(S, view, ActiveRole, LastIn, vDiver, alarm, dt); horrors.Tick(Rig.Cam.transform, dt); Audio.Tick(S, view, playing);
            bool dry = view.Dry(vPos); if (wasDry && !dry) { Audio.One("splash", 1); Jolt(1.5f); white = .3f; Sub("[THE SEA CLOSES OVER YOU]", 4); } wasDry = dry;

            float fear = pressed ? .55f : S.Foe != Foe.None && S.Mode != Mode.Leave ? .3f : 0, mad = Mathf.Clamp01(1 - Me.Sanity / 45); if (Me.Panic > 0) mad = 1; Breath = Mathf.MoveTowards(Breath, Mathf.Clamp01(.2f + fear + mad * .3f + (S.AnyOut ? .15f : 0) + (Outside ? (100 - Me.Air) * .004f : 0)), dt * .4f);
            Warmth(dt); bool under = !Outside && S.Water > 0 && .15f < Cabin.WaterLevel(S); Rig.Under = Mathf.Lerp(Rig.Under, Outside ? .55f : under ? 1 : 0, dt * 8); Rig.Wobble = Mathf.Max(Outside ? .16f + (30 - Mathf.Min(30, Me.Air)) * .015f : S.Air < 15 ? .4f : 0, mad * .32f + (Me.Panic > 0 ? .45f : 0)); Rig.Red = Mathf.MoveTowards(Rig.Red, S.Air < 8 ? .5f : Me.Panic > 0 ? .25f + .2f * Mathf.Sin(Time.time * 7) : 0, dt * .7f); Rig.Vignette = 1.35f + (1 - S.Hull / 100) * .5f + mad * .8f + (S.AnyLight ? 0 : .3f);
            fade = Mathf.MoveTowards(fade, 0, dt * .7f); glitch = Mathf.MoveTowards(glitch, 0, dt * .8f); white = Mathf.MoveTowards(white, 0, dt * 1.9f); stars = Mathf.MoveTowards(stars, 0, dt * .9f); float over = S.Phase == Phase.Ended ? Time.time - endTime : 0; float dead = S.Phase == Phase.Ended ? Mathf.Clamp01((over - .5f) * 1.2f) : S.Phase == Phase.Bottom ? Mathf.Clamp01((S.PhaseTime - Sim.BottomTime + 1.2f)) : 0; Rig.Fade = Mathf.Max(fade, dead); Rig.White = white; Rig.Glitch = glitch;
            if (S.Phase == Phase.Ended && playing && over > 3.2f) { screen = Screen_.Report; paused = typing = false; voice.Close(); horrors.Stop(); } if (screen == Screen_.Report) DrawReport(); else DrawPlayHud();
        }
        float navCd;
        /// <summary>The second depth is hot. The nearer the chimneys, the more the picture swims.</summary>
        void Warmth(float dt)
        {
            float heat = 0; if (S.Biome == 1 && S.Phase == Phase.Dive) { float close = 0; foreach (var v in World.Vents) close = Mathf.Max(close, Mathf.Clamp01(1 - (v.Pos - S.Pos).magnitude / 34) * (.55f + .45f * v.Force(S.Time))); heat = .30f + .7f * close; } Rig.Heat = Mathf.MoveTowards(Rig.Heat, heat, dt * .6f); HeatOutside = Mathf.Lerp(HeatOutside, S.Biome == 1 ? 38 + heat * 220 : 4 - S.Biome, dt);
        }

        void StepHost(float dt)
        {
            HostSim.In[0] = LastIn[0]; HostSim.In[1] = LastIn[1]; if (!(Solo && paused) && !Freeze) acc += dt; int guard = 0; while (acc >= Sim.Dt && guard++ < 12) { acc -= Sim.Dt; HostSim.Step(); } if (guard >= 12) acc = 0;
            foreach (var e in HostSim.Events.ToArray()) { OnEvent(e); if (net != null) net.Send(Msg.Event, w => e.Write(w)); } HostSim.Events.Clear();
            if (net != null && (sendCd -= dt) < 0) { sendCd = .05f; net.Send(Msg.State, w => { S.Sync(new Wire(w)); LastIn[0].Write(w); LastIn[1].Write(w); }, true); }
        }

        /// <summary>What a tired mind adds. None of it is real, and only the person losing it can see or hear it.</summary>
        void Ghosts(float dt, bool playing)
        {
            faceT -= dt; madT -= dt; goneT -= dt; tuneT -= dt; if ((lieT -= dt) < 0) Lie = null; GhostBlip = Mathf.Max(0, GhostBlip - dt); if (ghostFace == null) { ghostFace = Kit.Go("nobody", cabin.Ball).transform; Horrors.Stranger(ghostFace); ghostFace.gameObject.SetActive(false); }
            bool face = faceT > 0 && !Outside; if (ghostFace.gameObject.activeSelf != face) ghostFace.gameObject.SetActive(face); if (face) { int d = ActiveRole == Role.Pilot ? 1 : -1; ghostFace.localPosition = new Vector3(d * .12f, d > 0 ? -.72f : -.76f, d * 1.86f); ghostFace.localRotation = Quaternion.Euler(0, d > 0 ? 180 : 0, 8); }
            var ph = view.Phantoms; ph.Tick(cabin.Ball, Rig.Cam.transform, !Outside, dt); if (ph.Tapped) Audio.One("tap", .22f, UnityEngine.Random.Range(.45f, .6f)); bool busy = S.Foe != Foe.None && S.Mode != Mode.Leave && S.Mode != Mode.Stalk;
            if (!playing || Freeze || S.Phase != Phase.Dive || Me.Sanity > 78 || busy) return; if ((ghostCd -= dt) > 0) return; float sick = 1 - Me.Sanity / 78; ghostCd = Mathf.Lerp(21, 5.5f, Mathf.Sqrt(sick)) * UnityEngine.Random.Range(.7f, 1.3f); float R(float a, float b) => UnityEngine.Random.Range(a, b);
            // first only what could just as well be your imagination
            int level = Me.Sanity > 55 ? 0 : Me.Sanity > 30 ? 1 : 2; if (!Outside && !ph.Active && R(0, 1) < .58f || Outside && R(0, 1) < .3f)
            {
                Phantom p; int g = 0; do p = Outside ? (Phantom)UnityEngine.Random.Range(1, 3) : (Phantom)UnityEngine.Random.Range(0, level == 0 ? 3 : level == 1 ? 6 : 8); while (p == lastPhantom && g++ < 5); lastPhantom = p; ph.Begin(p, S, (int)ActiveRole, Rig.Cam.transform, R(0, 1)); if (p == Phantom.Hand) Audio.One("creak", .18f, R(1.2f, 1.5f)); else if (p >= Phantom.Face) Audio.One("whisper", .5f, .7f); return;
            }
            switch (UnityEngine.Random.Range(0, level == 0 ? 4 : level == 1 ? 9 : 12))
            {
                case 0: Audio.One("whisper", .3f + sick * .5f, R(.7f, 1.1f), R(-1, 1)); break; case 1: Audio.One("knock", .25f + sick * .5f, .9f, R(-1, 1)); if (level > 0) Sub("[KNOCKING, FROM OUTSIDE]"); break; case 2: GhostBlip = 4; GhostYaw = R(0, 360); break; case 3: Audio.One("humming", .16f + sick * .3f, R(.8f, .95f), R(-.8f, .8f)); break;
                case 4: Lie = lies[UnityEngine.Random.Range(0, lies.Length)]; lieT = 3.2f; Audio.One("telex", .2f, .8f); break; case 5: if (!Solo) { Chat.Add(new Line { Show = "PARTNER: " + lies[UnityEngine.Random.Range(0, lies.Length)], At = Time.time }); Audio.One("telex", .5f, .9f); } break; case 6: if (!voice.Mimic(R(0, 1))) Audio.One("whisper", .7f, .6f); break; case 7: Sub(wrong[UnityEngine.Random.Range(0, wrong.Length)], 3); break; case 8: Audio.One("musicbox", .3f, .62f, .6f); break;
                case 9: faceT = .4f; Audio.One("sting", .3f, 1.4f); break; case 10: madT = 5; break; default: if (Mathf.Abs(Mine.LookYaw) < 60) goneT = 4; else Audio.One("scream", .10f, .7f, R(-1, 1)); break; // turn round now, and there is nobody in the other seat
            }
        }
        static readonly string[] wrong = { "[SOMEBODY LAUGHS, VERY SOFTLY]", "[THE HATCH WHEEL TURNS A LITTLE]", "[YOUR PARTNER IS OUTSIDE]", "[BREATHING. NOT YOURS]", "[A CHILD COUNTS TO THREE]", "[IT KNOWS YOUR NAME]" };
        static readonly string[] lies = { "DO NOT TURN ROUND", "I AM NOT IN MY SEAT", "WHO IS THAT TALKING", "IT SOUNDS LIKE YOU", "OPEN THE HATCH", "I CAN SEE THE SKY", "THERE ARE THREE OF US", "THIS IS NOT THE WAY UP", "WE ARE ALREADY DEAD", "IT IS BEHIND YOU", "LET IT IN" };

        void TypeLine() { foreach (char c in Inp.Typed) if (draft.Length < 48) draft += char.ToUpperInvariant(c); if (Inp.RawDown(Key.Backspace) && draft.Length > 0) draft = draft.Substring(0, draft.Length - 1); if (Inp.RawDown(Key.Escape)) typing = false; if (Inp.RawDown(Key.Enter)) { if (draft.Trim().Length > 0) Send(Cmd.Chat, 0, draft); typing = false; } }

        // ------------------------------------------------------------------ hud

        /// <summary>Ticks off the controls people try on the way down, so everyone arrives knowing their own.</summary>
        void Learn(in SeatInput i)
        {
            if (Bot || S.Phase != Phase.Lobby && (S.Phase != Phase.Descent || S.Biome > 0)) return; bool pil = ActiveRole == Role.Pilot; float y = Mine.LookYaw, q = Mine.LookPitch; lookSum += Mathf.Abs(y - lastYaw) + Mathf.Abs(q - lastPitch); lastYaw = y; lastPitch = q; int k = pil ? 0 : 8; void Did(int n, bool b) { if (b && (learned >> (k + n) & 1) == 0) { learned |= 1 << (k + n); Audio.One("click", .6f, 1.4f); } }
            Did(0, lookSum > 90); Did(1, pil ? Mathf.Abs(i.X) > .5f : i.Z > .5f); Did(2, Inp.Down(Key.F)); if (S.Phase == Phase.Descent) Did(pil ? 6 : 3, pil ? S.ShockCd > 2 : Inp.Down(Key.Space)); Did(4, pil ? i.Pump : Inp.Zoom); Did(5, SimState.Facing(i)); Did(pil ? 3 : 6, pil ? S.HasFuse(Fuse.Shock) : didFuse); Did(7, i.Music);
        }
        static readonly string[] lessons = { "[MOUSE] LOOK AROUND", "[A] [D] TURN THE BALL", "[F] HEADLAMP OFF AND ON", "SHOCK FUSE IN, ON YOUR LEFT", "[Q] PUMP (HOLD)", "TURN ROUND TO YOUR PARTNER", "[SPACE] SHOCK THE HULL", "[X] MUSIC BOX (HOLD)", "[MOUSE] LOOK AROUND", "[W] WIND THE MOTOR (HOLD)", "[F] CABIN LIGHT OFF AND ON", "[SPACE] FIRE A FLARE", "[RMB] LEAN IN TO THE SONAR", "TURN ROUND TO YOUR PARTNER", "CLICK A FUSE, ON YOUR RIGHT", "[X] MUSIC BOX (HOLD)" };
        static readonly string[] roles = { "PILOT: TRY EACH OF THESE", "ENGINEER: TRY EACH OF THESE" };

        void DrawPlayHud()
        {
            var h = Rig.Hud; if (S.Phase == Phase.Ended) return; bool pil = ActiveRole == Role.Pilot; int c = h.W / 2; if (S.Phase == Phase.Bottom) { if (S.PhaseTime > 2 && S.PhaseTime < 7) h.TextC(c, 214, $"{S.Depth:0} METRES", White); if (typing) TypeBox(h); return; } Mine.DrawHud(h);
            if (Hints)
            {
                // what to do, always in the same place
                string title = Coach.Title(S, World), step = Coach.Step(S, World, ActiveRole, Solo), alert = Coach.Alert(S, World, ActiveRole, Solo); bool pressed = S.Foe != Foe.None && S.Mode != Mode.Leave && S.Mode != Mode.Turn, hot = pressed || Me.Panic > 0 || S.C[1 - (int)ActiveRole].Panic > 0 || S.C[0].Out && !S.C[0].Awake || S.C[1].Out && !S.C[1].Awake || S.C[0].Caught || S.C[1].Caught; if (alert != null && hot && (S.Mode != Mode.Stalk || Me.Panic > 0)) step = "THIS CAN WAIT"; int w = Mathf.Max(PixelScreen.Width(title), PixelScreen.Width(step)) + 12; h.Shade(c - w / 2, 4, w, 25, Black, .68f); h.TextC(c, 8, title, Dim); h.TextC(c, 18, step, White);
                if (alert != null) { int y0 = pil && S.Phase == Phase.Dive && !Outside ? 62 : 34; foreach (var l in Seat.Split(alert, Mathf.Min(52, h.W / 6 - 6))) { int aw = PixelScreen.Width(l) + 12; h.Shade(c - aw / 2, y0, aw, 13, hot ? new Color32(120, 14, 8, 255) : new Color32(110, 70, 8, 255), hot && Mathf.Repeat(Time.time, .5f) < .25f ? .95f : .7f); h.TextC(c, y0 + 3, l, White); y0 += 13; } }
                var rows = new List<string> { "" }; foreach (var t in Coach.Keys(S, ActiveRole).Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries)) { string add = t.Trim(); if (PixelScreen.Width(rows[rows.Count - 1] + "  " + add) > h.W - 8 && rows[rows.Count - 1] != "") rows.Add(add); else rows[rows.Count - 1] += (rows[rows.Count - 1] == "" ? "" : "  ") + add; } int ky = h.H - 2 - rows.Count * 9; h.Shade(0, ky - 2, h.W, h.H - ky + 2, Black, .6f); foreach (var r in rows) { h.TextC(c, ky, r, Dim); ky += 9; }
                if (S.Phase == Phase.Lobby) DrawLobby(h); else if (S.Phase == Phase.Descent && S.Biome == 0) Lessons(h, 44); else if (S.Phase == Phase.Descent) { h.TextC(c, 66, World.B.Name, Amber, 3); h.TextC(c, 94, World.B.Line, White); }
                if (S.Phase != Phase.Lobby && !Outside && !(S.Phase == Phase.Descent && S.Biome == 0)) { int y = h.H - 84; void V(string n, float v, bool bad, Color32 col) { h.Shade(3, y - 2, 86, 10, Black, .5f); h.Text(5, y, n, bad ? Red : Dim); h.Box(50, y, 36, 6, bad ? Red : Dim); h.Fill(51, y + 1, (int)(34 * Mathf.Clamp01(v / 100)), 4, bad ? Red : col); y += 10; } V("HULL", S.Hull, S.Hull < 35, White); { int lost = Mathf.RoundToInt(34 * (100 - S.MaxHull) / 100); if (lost > 0) for (int i = 0; i < lost; i++) h.Fill(84 - i, y - 9 + i % 2, 1, 4 - i % 2, new Color32(120, 26, 18, 255)); } V("AIR", S.Air, S.Air < 20, White); V("WATER", S.Water, S.Water > 45, White); V("POWER", S.Power, S.Power < 15, White); V("SANITY", Me.Sanity, Me.Sanity < 30, Violet); if (!Solo) { var m = S.C[1 - (int)ActiveRole]; V("PARTNER", m.Sanity, m.Sanity < 30, Violet); } }
            }
            else if (S.Phase == Phase.Lobby) DrawLobby(h);
            subs.RemoveAll(s => s.At < Time.time); int sy = h.H - 32; if (Outside) sy = h.H - 54; for (int i = subs.Count - 1; i >= 0; i--) { int w = PixelScreen.Width(subs[i].Show) + 8; h.Shade(c - w / 2, sy - 2, w, 11, Black, .75f); h.TextC(c, sy, subs[i].Show, White); sy -= 12; }
            if (!typing) for (int i = Chat.Count - 1, y = 150; i >= 0 && i > Chat.Count - 4 && Time.time - Chat[i].At < 12; i--, y -= 11) { int w = PixelScreen.Width(Chat[i].Show) + 8; h.Shade(3, y - 2, w, 11, Black, .8f); h.Text(7, y, Chat[i].Show, Chat[i].Mine ? Dim : Amber); }
            if (Time.time < photoUntil) { int x = h.W - photo.W - 10, y = 90; h.Fill(x - 5, y - 5, photo.W + 10, photo.H + 22, new Color32(206, 200, 178, 255)); h.Blit(photo, x, y); h.Text(x, y + photo.H + 5, photoUntil - Time.time < 4.5f && S.PhotoOmen > 0 ? "WHAT IS THAT BEHIND IT" : "PHOTO TAKEN", Black); }
            if (stars > 0) for (int i = 0; i < 7; i++) { float a = Time.time * 5 + i * .9f, r = 60 + 14 * Mathf.Sin(i * 2.1f); int x = c + (int)(Mathf.Cos(a) * r * 1.5f), y = h.H / 2 + (int)(Mathf.Sin(a) * r * .5f) - 20; if (stars > i * .09f) { h.Line(x - 4, y, x + 4, y, Amber); h.Line(x, y - 4, x, y + 4, Amber); h.Line(x - 2, y - 2, x + 2, y + 2, White); h.Line(x - 2, y + 2, x + 2, y - 2, White); } }
            if (typing) TypeBox(h); if (voice.Talking) { h.Text(6, 6, "TALKING", Red); h.Box(52, 6, 42, 7, Dim); h.Fill(53, 7, (int)(40 * voice.Level), 5, Red); } if (!Solo && VoiceOn && voice.Status != "" && S.Phase == Phase.Lobby) h.Text(6, 34, voice.Status, Dim);
            if (Solo && S.Phase != Phase.Lobby) h.TextR(h.W - 5, h.H - 32, S.C[1 - (int)ActiveRole].Out ? "[TAB] SWITCH TO THE DIVER" : "[TAB] SWITCH SEAT", Amber); if (card) DrawCard(h, 34); if (paused) { h.Shade(0, 0, h.W, h.H, Black, .78f); h.TextC(c, 26, "PAUSED", White, 2); if (!Solo) h.TextC(c, 46, "THE SEA IS NOT", Dim); int py = 66; if (Button(h, c, py, "RETURN")) paused = false; Options(h, py + 22); if (Button(h, c, py + 152, "LEAVE THE DIVE")) OpenMenu(); }
        }
        void TypeBox(PixelScreen h) { h.Fill(0, h.H - 13, h.W, 13, Black); h.Text(6, h.H - 10, "SAY> " + draft + (Mathf.Repeat(Time.time, .6f) < .3f ? "_" : ""), Amber); }
        void Lessons(PixelScreen h, int y) { int x = 8, k = ActiveRole == Role.Pilot ? 0 : 8; h.Shade(x - 4, y - 5, 178, 116, Black, .6f); h.Text(x, y, roles[(int)ActiveRole], Amber); for (int i = 0; i < 8; i++) { bool d = (learned >> (k + i) & 1) == 1; h.Box(x, y + 13 + i * 12, 7, 7, d ? Good : Dim); if (d) h.Fill(x + 2, y + 15 + i * 12, 3, 3, Good); h.Text(x + 12, y + 13 + i * 12, lessons[k + i], d ? Good : White); } }

        /// <summary>The lobby is the ball itself. This is only the clipboard.</summary>
        void DrawLobby(PixelScreen h)
        {
            bool host = HostSim != null; int x = 4, w = 176, y = 36; h.Shade(x, y, w, 150, Black, .66f); h.Box(x, y, w, 150, Dim); y += 7; x += 8; h.Text(x, y, "YOUR SEAT", Dim); h.Text(x + 66, y, ActiveRole == Role.Pilot ? "PILOT (FRONT)" : "ENGINEER (BACK)", Amber); h.Text(x, y + 10, "[TAB] " + (Solo ? "TAKE THE OTHER SEAT" : "SWAP SEATS"), White); y += 27;
            for (int i = 0; i < 3; i++) { bool on = difficulty == i; if (host || on) h.Text(x, y, (host ? $"[{i + 1}] " : "") + contracts[i], on ? Amber : Dim); if (on) h.Text(x + 152, y, "<", Amber); y += 10; } y += 7;
            if (!Solo) { if (S.Partner) h.Text(x, y, "YOUR PARTNER IS IN THE BALL", Good); else if (net is RelayLink) { if (RoomCode == null) h.Text(x, y, "OPENING A ROOM" + new string('.', 1 + (int)(Time.time * 2) % 3), Dim); else { h.Text(x, y, "ROOM CODE", Dim); h.Text(x, y + 10, RoomCode, Amber, 2); h.Text(x, y + 28, Time.time < copiedUntil ? "COPIED" : "[C] COPY, THEN SEND IT", White); } } else { h.Text(x, y, "TELL THEM YOUR ADDRESS:", Dim); var ips = addresses ??= NetLink.LocalAddresses(); for (int i = 0; i < Mathf.Min(2, ips.Count); i++) h.Text(x, y + 11 + i * 10, ips[i], White); } }
            y = 158; bool Ready(int i) => (S.Ready >> i & 1) == 1; int me = (int)ActiveRole; h.Text(x, y, Ready(me) ? "YOU ARE READY" : "[R] READY", Ready(me) ? Good : White); if (!Solo && S.Partner) h.Text(x, y + 12, Ready(1 - me) ? "PARTNER IS READY" : "PARTNER IS NOT READY", Ready(1 - me) ? Good : Dim); if (Solo || S.Partner) return; h.Text(x, y + 12, "ONE SEAT IS EMPTY", Dim);
        }

        static readonly string[] pilotCard = { "W S A D  DRIVE AND TURN", "SHIFT CTRL   UP / DOWN", "F        HEADLAMP", "SPACE    SHOCK THE HULL", "E        COOL THE DRILL, DIVE LEVER" }, engCard = { "W        WIND THE MOTOR UP (HOLD, THEN REST)", "F        CABIN LIGHT", "SPACE    FIRE A FLARE", "E        DRILL, CAMERA, DIVE LEVER", "RMB      LEAN IN TO THE SONAR" };
        static readonly string[] bothCard = { "", "BOTH OF YOU:", "Q PUMP   G HATCH   R REEL PARTNER IN", "X MUSIC BOX (HOLD): CALMS YOU BOTH, BUT IT IS HEARD", "0-9 STATION CODE   LMB FUSES, WHEELS, PUNCH", "FUSES: TWO AT A TIME. THREE BLOW IN 5 SECONDS.", "TURN ROUND: LOOK AT YOUR PARTNER TO STAY SANE.", "            LMB SLAPS THEM OUT OF A PANIC", "V TALK (HOLD)   T TYPE", "", "OUTSIDE: WASD SHIFT CTRL SWIM   F TORCH", "         LMB WELD, CUT, BURN   E GRAB, GO IN" };
        void DrawCard(PixelScreen h, int y) { bool p = ActiveRole == Role.Pilot; var cc = new List<string>(p ? pilotCard : engCard); cc.AddRange(bothCard); int w = 340, x = (h.W - w) / 2, hh = 24 + cc.Count * 11; h.Shade(x, y, w, hh, Black, .9f); h.Box(x, y, w, hh, Dim); h.TextC(h.W / 2, y + 6, p ? "PILOT" : "ENGINEER", Amber); for (int i = 0; i < cc.Count; i++) h.Text(x + 10, y + 20 + i * 11, cc[i], White); }

        // ------------------------------------------------------------------ menus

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
            if (Button(h, c, y, "JUMPSCARES: " + (ScaresOn ? "ON" : "OFF"))) { ScaresOn = !ScaresOn; PlayerPrefs.SetInt("hadal.scares", ScaresOn ? 1 : 0); } y += 18;
            if (Button(h, c, y, GameWindow.Label)) GameWindow.Toggle();
        }
        void Set(float s, float v) { Sensitivity = Mathf.Clamp(Sensitivity + s, .1f, 4); Volume = Mathf.Clamp01(Volume + v); PlayerPrefs.SetFloat("hadal.sens", Sensitivity); PlayerPrefs.SetFloat("hadal.vol", Volume); }

        void MenuBackdrop(float dt)
        {
            if (menuSim == null) { Rig.Lights.Clear(); Rig.Fog = Color.black; Rig.Ambient = Color.black; Rig.Fade = 0; return; }
            // the ball on its crane, seen from the sea
            var s = menuSim.S; acc += dt; for (int g = 0; acc >= Sim.Dt && g < 8; g++) { acc -= Sim.Dt; menuSim.Step(); } if (acc > .2f) acc = 0; float t = Time.time * .05f; var at = s.Pos; menuCabin.Pose(at, s.Yaw + 30, s.Pitch, s.Roll); var eye = new Vector3(at.x + 13 + Mathf.Sin(t) * 2, menuView.Top.Y + 3.2f + Mathf.Sin(Time.time * .5f) * .5f, at.z + 15 + Mathf.Cos(t) * 2); var aside = Vector3.Cross(Vector3.up, at - eye).normalized * (screen == Screen_.Menu ? -4.6f : 0); Rig.Cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(at.x, at.y + .5f, at.z) + aside - eye) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * .4f) * 1.5f)); Rig.Cam.fieldOfView = 48;
            menuView.Tick(s, menuCabin.Ball, vDiver, LastIn, -1, dt); menuCabin.Tick(s, Role.Pilot, LastIn, true, false, dt); menuCabin.Light(s, menuView, Role.Pilot, LastIn, vDiver, false, dt); Rig.Fade = 0; Rig.Vignette = 1.5f; Rig.Wobble = .06f; Rig.Under = Rig.Red = 0;
        }

        static readonly string[][] monsters =
        {
            new[] { "THE JELLYFISH PATCHES   0 - 640 M", "SHARK", "IT CIRCLES, THEN CHARGES. THE ENGINEER SEES HOW FAR IT IS, THE PILOT SHOCKS IT [SPACE] UNDER 20 METRES. TOO EARLY DOES NOTHING.", "THE SUIT", "A DIVING SUIT WITH NOBODY IN IT. IT CANNOT MOVE IN THE LIGHT: LAMP, TORCH OR FLARE. AT THE HATCH: ONE HOLDS [G], THE OTHER SHAKES IT OFF.", "LAMPREYS", "THEY BITE ON TO BOTH WINDOWS. EVERYBODY PUNCHES THE MOUTHS ON THEIR OWN GLASS [LMB] UNTIL THEY LET GO." },
            new[] { "THE FURNACE   640 - 3900 M", "SQUID", "LIGHT DRAWS IT. BOTH OF YOU: LIGHTS OFF [F], HANDS OFF, WAIT. NEVER SHOCK IT.", "LISTENER", "IT HAS NO EYES. NO MOTOR, NO PUMP, NO TALKING, OR THE ENGINEER FIRES A FLARE [SPACE] FOR IT TO CHASE. THE MUSIC BOX CALLS IT.", "CRAB", "IT LANDS ON THE ROOF AND OPENS THE HULL. THE PILOT SHOCKS IT [SPACE] AGAIN AND AGAIN. THE ENGINEER WINDS [W]: THAT CHARGES THE SHOCK TWICE AS FAST." },
            new[] { "THE CATHEDRAL   3900 - 10400 M", "ANGLER", "THE PILOT'S ARROW STARTS TO LIE AND POINTS AT ITS LIGHT. THE SONAR DOES NOT LIE. TURN AWAY AND LEAVE.", "PASSENGER", "COUNT THE PEOPLE IN THE BALL. IF THERE ARE THREE, BOTH TURN ROUND AND LOOK AT EACH OTHER UNTIL THERE ARE TWO.", "HANDS", "THEY HOLD THE BALL DOWN. ONE SWIMS OUT AND BURNS THEM, THE OTHER PULLS UP: PILOT [SHIFT], ENGINEER [W]." }
        };

        void DrawMenus()
        {
            var h = Rig.Hud; int c = h.W / 2; Inp.Locked = true;
            switch (screen)
            {
                case Screen_.Menu:
                    c = 126;
                    h.Shade(c - 118, 24, 236, 218, Black, .5f); h.TextC(c, 34, "HADAL LINE", White, 3); h.TextC(c, 62, "TWO PEOPLE. ONE STEEL BALL. DOWN.", Dim); int y = 88; if (Button(h, c, y, "HOST A ROOM")) { HostRoom(hostRole); return; } y += 18; if (Button(h, c, y, "JOIN WITH A CODE")) { screen = Screen_.Room; notice = ""; roomCode = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "SOLO PRACTICE")) { StartSolo(NewSeed, difficulty); return; } y += 18; if (Button(h, c, y, "HOW TO PLAY")) { screen = Screen_.HowTo; howPage = 0; } y += 18; if (Button(h, c, y, "SETTINGS")) screen = Screen_.Settings; y += 18; if (Button(h, c, y, "SAME NETWORK (NO INTERNET)")) { screen = Screen_.Join; notice = ""; PeerReady = false; } y += 18; if (Button(h, c, y, "QUIT")) Application.Quit(); h.TextC(c, 222, notice != "" ? notice : best > 0 ? $"DEEPEST SO FAR: {best} M" : "", notice != "" ? Red : Dim); h.TextR(h.W - 5, h.H - 10, "V" + Application.version, Dim); h.Text(5, h.H - 10, GameWindow.Full ? "[F11] WINDOW" : "[F11] FULLSCREEN", Dim); break;
                case Screen_.HowTo:
                    h.Shade(20, 6, h.W - 40, 258, Black, .84f); int ty = howPage == 0 ? 34 : 40; void Entry(string a, string b) { h.Text(34, ty, a, Amber); ty = h.Wrap(34, ty + 10, (h.W - 68) / 6, b, White, 9) + (howPage == 0 ? 3 : 6); } h.TextC(c, 14, howPage == 0 ? "HOW TO PLAY" : monsters[howPage - 1][0], Amber, howPage == 0 ? 2 : 1);
                    if (howPage == 0) { Entry("GO DEEPER", "THREE DEPTHS. IN EACH ONE DO TWO JOBS, FIND THE HOLE AND BOTH HOLD [E]. TALK TO EACH OTHER: HOLD [V]."); Entry("PILOT", "STEERS, WORKS THE LAMP AND THE SHOCK, COOLS THE DRILL."); Entry("ENGINEER", "WINDS THE MOTOR, WATCHES THE SONAR, DRILLS, TAKES PHOTOS, FIRES FLARES."); Entry("BOTH", "PUMP, CODES, AND SWIMMING OUT TO WELD LEAKS OR CUT YOU FREE. IF ONE GETS CAUGHT OUT THERE, THE OTHER GOES AFTER THEM."); Entry("FUSE BOX", "BETWEEN THE SEATS. IT RUNS TWO OF FOUR: LAMP, DRIVE, SHOCK, SONAR. A THIRD OVERLOADS IT: 5 SECONDS, THEN ALL GO OUT."); Entry("SANITY", "THE DARK EATS IT, THEN YOU SEE THINGS. LOOK AT EACH OTHER OR HOLD [X], THE MUSIC BOX, TO GET IT BACK. SLAP A PARTNER WHO PANICS."); Entry("THE HULL", "WELDING STOPS WATER, NOT DAMAGE. EVERY HIT WEAKENS THE HULL FOR THE REST OF THE DIVE."); }
                    else for (int i = 1; i < 7; i += 2) { Entry(monsters[howPage - 1][i], monsters[howPage - 1][i + 1]); ty += 6; }
                    if (Button(h, c - 70, 250, howPage == 0 ? "THE MONSTERS >" : howPage < 3 ? "DEEPER >" : "< THE BASICS")) howPage = (howPage + 1) % 4; if (Button(h, c + 70, 250, "BACK")) screen = Screen_.Menu; break;
                case Screen_.Settings: h.Shade(c - 132, 30, 264, 216, Black, .7f); h.TextC(c, 40, "SETTINGS", Amber, 2); Options(h, 66); h.TextC(c, 180, "WARNING: LOUD NOISES, FLASHING LIGHT", Dim); h.TextC(c, 194, "HOLD [V] TO TALK. RECENT SPEECH STAYS IN", Dim); h.TextC(c, 204, "MEMORY FOR ONE DIVE. THINGS MAY REPEAT IT.", Dim); if (Button(h, c, 226, "BACK")) screen = Screen_.Menu; break;
                case Screen_.Room:
                    bool calling = net != null; if (!calling) { roomCode = RelayLink.CleanCode(roomCode + Inp.Typed); if (Inp.RawDown(Key.Backspace) && roomCode.Length > 0) roomCode = roomCode.Substring(0, roomCode.Length - 1); if (Inp.PasteDown) roomCode = RelayLink.CleanCode(GUIUtility.systemCopyBuffer); }
                    h.Shade(c - 140, 40, 280, 190, Black, .7f); h.TextC(c, 52, "JOIN WITH A CODE", Amber, 2); h.TextC(c, 80, "TYPE OR PASTE YOUR PARTNER'S ROOM CODE", Dim); h.Box(c - 90, 92, 180, 27, Dim); h.TextC(c, 99, roomCode + (!calling && Mathf.Repeat(Time.time, .6f) < .3f ? "_" : " "), White, 2);
                    if (calling) h.TextC(c, 140, "CALLING" + new string('.', 1 + (int)(Time.time * 2) % 3), Amber); else { if (Button(h, c - 45, 138, "PASTE")) roomCode = RelayLink.CleanCode(GUIUtility.systemCopyBuffer); if (Button(h, c + 45, 138, "CONNECT", roomCode.Length >= 6) || Inp.RawDown(Key.Enter) && roomCode.Length > 0) JoinRoom(roomCode); }
                    h.TextC(c, 172, notice, Red); if (Button(h, c, 206, "BACK")) { notice = ""; OpenMenu(); } break;
                case Screen_.Join:
                    if (finder == null && dev == null) finder = NetLink.Listen();
                    foreach (char ch in Inp.Typed) if (address.Length < 40 && (char.IsLetterOrDigit(ch) || ch == '.' || ch == ':' || ch == '-')) address += ch; if (Inp.RawDown(Key.Backspace) && address.Length > 0) address = address.Substring(0, address.Length - 1);
                    h.Shade(c - 140, 40, 280, 190, Black, .7f); h.TextC(c, 48, "SAME NETWORK", Amber, 2); if (Button(h, c, 68, "HOST ON THIS NETWORK")) { finder?.Dispose(); finder = null; HostLan(hostRole); return; } h.TextC(c, 84, "OR TYPE YOUR PARTNER'S ADDRESS", Dim); h.Box(c - 100, 94, 200, 17, Dim); h.TextC(c, 99, address + (Mathf.Repeat(Time.time, .6f) < .3f ? "_" : " "), White); if ((Button(h, c, 124, "CONNECT") || Inp.RawDown(Key.Enter)) && address.Length > 0 && net == null) { PeerReady = false; JoinHost(address); }
                    if (finder?.Found != null) { h.TextC(c, 148, "HEARD ON YOUR NETWORK:", Dim); if (Button(h, c, 162, finder.Found) && net == null) { PeerReady = false; JoinHost(finder.Found); } } else h.TextC(c, 152, "LISTENING FOR HOSTS ON YOUR NETWORK...", Dim); h.TextC(c, 186, notice.Length > 44 ? notice.Substring(0, 44) : notice, Red); if (Button(h, c, 210, "BACK")) { finder?.Dispose(); finder = null; notice = ""; OpenMenu(); } break;
            }
        }
        List<string> addresses; float copiedUntil;

        void DrawReport()
        {
            var h = Rig.Hud; h.Clear(Black); int c = h.W / 2; bool won = S.End == EndReason.Bottom; string head = S.End switch { EndReason.Bottom => "YOU REACHED THE BOTTOM", EndReason.Imploded => "THE HULL GAVE WAY", EndReason.Flooded => "THE BALL FLOODED", EndReason.Suffocated => "THE AIR RAN OUT", _ => "ONE OF YOU NEVER CAME BACK" };
            string body = S.End switch { EndReason.Bottom => "THERE IS NO FLOOR DOWN HERE.\nIT WAS ONLY EVER A CLOSED EYE.", EndReason.Imploded => "IT TOOK ABOUT TWO MILLISECONDS.\nTIP: NO TORCH GIVES YOU THE OLD HULL BACK. STEER ROUND JELLYFISH AND STEAM, AND DEAL WITH VISITORS EARLY.", EndReason.Flooded => "THE LIGHTS STAYED ON FOR ANOTHER HOUR.\nTIP: WELD LEAKS EARLY. BOTH CAN PUMP, BUT THE PUMP ONLY BUYS TIME.", EndReason.Suffocated => "THE BALL WAS FOUND SHUT, FROM THE INSIDE.\nTIP: AIR IS YOUR CLOCK. KEEP MOVING BETWEEN JOBS.", _ => "THE HOSE CAME UP CUT. THE SUIT CAME UP LATER, WALKING.\nTIP: HOLD [R] TO REEL A PARTNER IN BEFORE THEIR AIR RUNS OUT. IF THEY ARE CAUGHT, SWIM AFTER THEM." };
            h.TextC(c, 26, head, won ? Amber : Red, 2); int y = 52; foreach (var para in body.Split('\n')) foreach (var l in Seat.Split(para, 66)) { h.TextC(c, y, l, White); y += 11; } y = 94; int m = (int)(S.Time / 60), sec = (int)(S.Time % 60), jobs = won ? 6 : S.Biome * 2 + Mathf.Min(2, S.DoneCount); void Row(string a, string b, Color32 col) { h.Text(c - 100, y, a, Dim); h.TextR(c + 100, y, b, col); y += 12; }
            Row("DEPTH", $"{S.Depth:0} M", Amber); if (best > 0) Row("YOUR DEEPEST", $"{best} M", White); Row("HOW FAR", won ? "THE VERY BOTTOM" : World.B.Name, White); Row("JOBS DONE", jobs + " / 6", White); Row("TIME BELOW", $"{m}:{sec:00}", White); Row("HULL LEFT", $"{Mathf.Max(0, S.MaxHull):0} %", S.MaxHull < 50 ? Red : White); Row("TIMES OUTSIDE", S.Dives.ToString(), White); Row("THINGS THAT CAME", S.Faced.ToString(), White); Row("THINGS THAT GOT YOU", S.Scares.ToString(), White); Row("SLAPS", S.Slaps.ToString(), White);
            if (Solo) { if (Button(h, c - 50, 226, "DIVE AGAIN")) { StartSolo(NewSeed, difficulty); return; } if (Button(h, c + 50, 226, "MENU")) OpenMenu(); }
            else if (net != null && net.IsHost) { if (Button(h, c - 62, 226, "BACK TO THE SHIP")) { StartAsHost(NewSeed); return; } if (Button(h, c + 62, 226, "MENU")) OpenMenu(); } else { h.TextC(c, 218, "WAITING FOR THE HOST TO HAUL YOU UP", Dim); if (Button(h, c, 236, "LEAVE")) OpenMenu(); }
        }
    }
}
