using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    public static class Inp
    {
        /// <summary>True while a menu or the message line has the keyboard.</summary>
        public static bool Locked; public static string Typed = ""; static Keyboard hooked;
        public static bool Held(Key k) => !Locked && Keyboard.current != null && Keyboard.current[k].isPressed;
        public static bool Down(Key k) => !Locked && RawDown(k);
        public static bool RawDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame && !(k == Key.Enter && Keyboard.current.altKey.isPressed); // Alt+Enter is fullscreen
        public static float Axis(Key neg, Key pos) => (Held(pos) ? 1 : 0) - (Held(neg) ? 1 : 0);
        public static Vector2 Look => Locked || Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue();
        public static bool Click => !Locked && RawClick; public static bool RawClick => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool Hold => !Locked && Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool Zoom => !Locked && Mouse.current != null && Mouse.current.rightButton.isPressed;
        public static Vector2 MousePos => Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
        public static bool PasteDown => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed && RawDown(Key.V);
        public static int Digit() { for (int i = 0; i < 10; i++) if (Down(i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1)) || Down(Key.Numpad0 + i)) return i; return -1; }
        static void OnText(char c) { if (c >= 32 && c < 127) Typed += c; }
        public static void Hook() { if (Keyboard.current == hooked) return; if (hooked != null) hooked.onTextInput -= OnText; hooked = Keyboard.current; if (hooked != null) hooked.onTextInput += OnText; }
        public static void Unhook() { if (hooked != null) hooked.onTextInput -= OnText; hooked = null; }
    }

    /// <summary>A thing you can point at. No colliders: the seat never moves, so an angle check is enough.</summary>
    public sealed class Knob
    {
        public Func<string> Hint; public Vector3 Pos; public float R; public Action Click; public bool Hold; public Func<bool> Active; public int Id;
    }

    /// <summary>
    /// One of the two chairs. Both face away from the middle of the ball, so each works in its own "forward".
    /// Most of the fittings are the same on both sides: pump, reel, keypad, hatch and the dive lever.
    /// The fuse box and the music box hang between the two, and there is only one of each.
    /// Either person can also be the one outside, so the swimming lives here too.
    /// </summary>
    public abstract class Seat
    {
        protected static readonly Color32 Ink = new Color32(214, 206, 170, 255), Dark = new Color32(18, 22, 20, 255), Crt = new Color32(120, 255, 160, 255), Dim = new Color32(40, 110, 66, 255), Amber = new Color32(255, 176, 60, 255), Bad = new Color32(255, 70, 50, 255), Off = new Color32(3, 5, 4, 255), Black = new Color32(0, 0, 0, 255);
        public const int PumpId = 1, HatchId = 2, UseId = 3, ReelId = 4, MusicId = 5, MotorId = 6;
        public readonly Transform Root; public readonly List<Knob> Knobs = new List<Knob>(); protected readonly Game G; protected readonly int Idx; public float LookYaw, LookPitch, OutYaw, OutPitch; protected Vector3 Eye; public Knob Hover { get; protected set; } public Knob Holding { get; protected set; }
        protected Crew Me => G.S.C[Idx]; protected Crew Mate => G.S.C[1 - Idx]; protected Role Who => (Role)Idx; protected SeatInput Mine => G.LastIn[Idx];
        protected float fov = 66, shake, lean, homePitch; float nextDraw; readonly List<Gauge> gauges = new List<Gauge>(); readonly Dictionary<string, Transform> levers = new Dictionary<string, Transform>(); readonly Dictionary<string, Func<bool>> switchOn = new Dictionary<string, Func<bool>>();
        sealed class Gauge { public Transform Needle; public Func<float> Value; public float Shown; }

        protected Seat(Game g, string name, Transform ball, int idx) { G = g; Idx = idx; Root = new GameObject(name).transform; Root.SetParent(ball, false); Root.localRotation = Quaternion.Euler(0, idx * 180, 0); }

        protected Knob Add(Vector3 pos, float r, Func<string> hint, Action click = null, bool hold = false, int id = -1, Func<bool> active = null)
        { var k = new Knob { Pos = pos, R = r, Hint = hint, Click = click, Hold = hold, Id = id, Active = active }; Knobs.Add(k); return k; }
        /// <summary>From the ball's own axes to this seat's.</summary>
        Vector3 Local(Vector3 p) => Idx == 0 ? p : new Vector3(-p.x, p.y, -p.z);

        // ------------------------------------------------------------------ the console in front of a seat

        static readonly Vector3 dashC = new Vector3(0, -.43f, .89f), dashU = new Vector3(0, .60f, .80f), dashN = new Vector3(0, .80f, -.60f); protected static readonly Quaternion DashRot = Quaternion.LookRotation(-dashN, dashU);
        protected static Vector3 D(float x, float y, float o) => dashC + Vector3.right * x + dashU * y + dashN * o;

        protected void Desk()
        {
            var k = new MeshKit().Col(1.1f, 1.15f, 1.1f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, dashU * .46f, dashN, 14, 6, 2f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, Vector3.down * .4f, Vector3.back, 10, 4, 2f); 
            // closed all round: whoever swims past the window sees the back of it, with its cables and its dust
            Vector3 T(float x) => D(x, .21f, 0); Vector3 B(float x) => D(x, -.25f, 0); Vector3 L(float x) => D(x, -.25f, 0) + Vector3.down * .4f; Vector3 H(float x) => new Vector3(x, -.98f, 1.02f); Vector3 E(float x) => T(x) + new Vector3(0, -.05f, .05f); const float w = .62f;
            k.Quad(T(-w), E(-w), E(w), T(w), new Vector3(0, 1, 1), new Rect(0, 0, 2, .1f)); k.Col(.8f, .84f, .8f).Wall(E(-w), Vector3.right * 2 * w, H(-w) - E(-w), Vector3.forward, 10, 6, 2f); k.Quad(L(-w), L(w), H(w), H(-w), Vector3.down, new Rect(0, 0, 2, .5f)); foreach (int s in new[] { -1, 1 }) { k.Quad(T(s * w), B(s * w), H(s * w), E(s * w), Vector3.right * s, new Rect(0, 0, 1, 1)); k.Quad(B(s * w), L(s * w), H(s * w), H(s * w), Vector3.right * s, new Rect(0, 0, 1, 1)); }
            Kit.Go("dash", Root, k.Build(), Kit.Mat("panel")); k = new MeshKit(); for (int i = 0; i < 7; i++) { float x = -.48f + i * .16f, s = i % 2 * .05f; k.Col(i % 3 == 0 ? new Color(1.6f, .3f, .2f) : i % 3 == 1 ? new Color(.25f, .25f, .3f) : new Color(1.3f, 1.1f, .3f)); Vector3 a = new Vector3(x, -.44f - s, 1.10f), b = new Vector3(x + .05f, -.62f, 1.16f), c = new Vector3(x - .04f + s, -.86f, 1.07f); k.Tube(a, b, .013f, .013f, 5).Tube(b, c, .013f, .013f, 5); k.Col(.6f, .6f, .58f).Box(a, new Vector3(.055f, .055f, .05f)); } k.Col(.9f, .9f, .85f).Box(new Vector3(0, -.70f, 1.075f), new Vector3(.30f, .12f, .04f)); Kit.Go("back of the dash", Root, k.Build(), Kit.Mat("metal", .05f)); Kit.Label("DO NOT OPEN", Root, new Vector3(0, -.70f, 1.10f), Quaternion.Euler(0, 180, 0), .05f, Bad, Dark);
        }
        protected void Screen_(string n, PixelScreen s, float x, float y, float w, float h, Func<string> hint)
        {
            Kit.Go("bezel", Root, new MeshKit().Col(.5f, .5f, .48f).At(D(x, y, .004f), DashRot.eulerAngles).Box(Vector3.zero, new Vector3(w + .03f, h + .03f, .012f)).Build(), Kit.Mat("metal")); Kit.Panel(n, Root, s.Tex, D(x, y, .014f), DashRot, w, h, 1.05f); Add(D(x, y, 0), Mathf.Min(w, h) * .55f, hint);
        }
        protected void Dial(string n, float x, float y, Func<float> v, Func<string> hint, bool redLow, bool redHigh)
        {
            var s = new PixelScreen(40, 40); s.Clear(PixelScreen.Clear0); s.Disc(19.5f, 19.5f, 19.5f, new Color32(60, 60, 52, 255)); s.Disc(19.5f, 19.5f, 17.5f, Dark);
            for (int i = 0; i <= 10; i++) { float a = (225 - i * 27) * Mathf.Deg2Rad; bool red = redLow && i <= 2 || redHigh && i >= 6; s.Line(19.5f + Mathf.Cos(a) * 16, 19.5f - Mathf.Sin(a) * 16, 19.5f + Mathf.Cos(a) * 12.5f, 19.5f - Mathf.Sin(a) * 12.5f, red ? Bad : Ink); }
            s.TextC(20, 29, n, Ink); for (int i = 0; i < s.Buf.Length; i++) if (s.Buf[i].a == 0) s.Buf[i] = new Color32(48, 56, 51, 255); s.Apply(); Kit.Panel(n, Root, s.Tex, D(x, y, .008f), DashRot, .145f, .145f, .42f);
            var nd = Kit.Go("needle", Root, new MeshKit().Col(1.6f, .45f, .2f).Box(new Vector3(0, .016f, 0), new Vector3(.007f, .052f, .002f)).Build(), Kit.Mat("white", .7f), D(x, y, .016f), DashRot).transform; gauges.Add(new Gauge { Needle = nd, Value = v }); Add(D(x, y, 0), .068f, hint);
        }
        /// <summary>The same four numbers in front of both of you.</summary>
        protected void Vitals()
        {
            Dial("HULL", -.52f, .115f, () => G.S.Hull / 100, () => $"HULL {G.S.Hull:0}%   IT CAN NEVER BE MORE THAN {G.S.MaxHull:0}% AGAIN", true, false); Dial("AIR", -.52f, -.045f, () => G.S.Air / 100, () => $"AIR IN THE BALL {G.S.Air:0}%", true, false);
            Dial("WATER", .52f, .115f, () => G.S.Water / 100, () => $"WATER INSIDE {G.S.Water:0}%", false, true); Dial("POWER", .52f, -.045f, () => G.S.Power / 100, () => $"POWER {G.S.Power:0}%", true, false);
        }
        protected void Switch(string n, float x, Func<bool> on, Func<string> hint, Action act, int holdId = -1)
        {
            Kit.Label(n, Root, D(x, -.212f, .006f), DashRot, .034f, Ink, Dark); var k = new MeshKit().Col(1.6f, 1.5f, 1.3f).Tube(Vector3.zero, new Vector3(0, 0, -.045f), .008f, .012f, 6); levers[n] = Kit.Go("switch " + n, Root, k.Build(), Kit.Mat("metal", .15f), D(x, -.165f, .004f), DashRot).transform; switchOn[n] = on; Add(D(x, -.178f, .01f), .06f, hint, act, holdId >= 0, holdId);
        }
        /// <summary>The one big button each seat has: shock in front, flare at the back.</summary>
        protected (Transform cap, Material lamp) BigButton(string n, float x, Func<string> hint, Action act)
        {
            var p = D(x, -.17f, .012f); Kit.Go(n + " plate", Root, new MeshKit().At(p, DashRot.eulerAngles).Box(Vector3.zero, new Vector3(.17f, .10f, .012f)).Build(), Kit.Mat("warn", .15f)); var m = Kit.Mat(Kit.Tex("white"), .4f); var cap = Kit.Go(n + " button", Root, new MeshKit().Tube(Vector3.zero, new Vector3(0, 0, -.04f), .036f, .032f, 10).Build(), m, p, DashRot).transform; Kit.Label(n, Root, D(x, -.236f, .006f), DashRot, .034f, Ink, Dark); Add(p, .07f, hint, act); return (cap, m);
        }
        protected static void Press(Transform cap, Material lamp, bool down, bool ready, Color c, float glow, float dt)
        {
            cap.localScale = new Vector3(1, 1, Mathf.MoveTowards(cap.localScale.z, down ? .3f : 1, dt * 6)); lamp.SetColor("_Color", ready ? c : c * .17f); lamp.SetFloat("_Emission", ready ? glow : .1f);
        }
        protected Material Bulb(Vector3 p, float r = .014f) { var m = Kit.Mat(Kit.Tex("white"), .1f); Kit.Go("bulb", Root, new MeshKit().Ball(Vector3.zero, Vector3.one * r, 7, 4).Build(), m, p); return m; }
        protected static void Glow(Material m, bool on, Color c) { m.SetColor("_Color", on ? c : c * .12f); m.SetFloat("_Emission", on ? 1.8f : .15f); }
        protected Transform Wheel(string n, Vector3 p, Vector3 face, Color col, float r = .13f)
        {
            var q = Quaternion.LookRotation(-face); var w = new MeshKit().Col(col); for (int i = 0; i < 10; i++) { float a = i * .62832f, b = a + .62832f; w.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * r, .014f, .014f, 5, false); }
            for (int i = 0; i < 3; i++) { float a = i * 2.0944f; w.Tube(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r, .01f, .01f, 4, false); } w.Tube(new Vector3(r, 0, 0), new Vector3(r, 0, -.07f), .014f, .014f, 5); Kit.Label(n, Root, p + Vector3.up * (r + .06f) + face * .02f, q, .036f, Ink, Dark); return Kit.Go("wheel", Root, w.Build(), Kit.Mat("metal", .08f), p, q).transform;
        }

        // ------------------------------------------------------------------ what both seats have

        Transform pump, reel, lever, visor;
        static readonly Vector3 signC = new Vector3(-1.10f, .02f, .60f), padC = new Vector3(1.03f, -.03f, .66f), pumpP = new Vector3(-.76f, -.50f, .52f), reelP = new Vector3(.76f, -.50f, .52f), leverP = new Vector3(-.58f, .84f, .58f); static readonly Quaternion signR = Quaternion.LookRotation(new Vector3(-1.10f, 0, .60f).normalized), padR = Quaternion.LookRotation(new Vector3(1.03f, 0, .42f).normalized);

        protected void Shared()
        {
            // the fuse box and the music box hang in the middle, between the two of you
            for (int i = 0; i < SimState.FuseCount; i++) { var fu = (Fuse)i; string n = fu.ToString().ToUpperInvariant(); Add(Local(Cabin.FuseAt(i)), .066f, () => n + (G.S.HasFuse(fu) ? " FUSE IS IN - CLICK TO PULL IT" : G.S.Load >= SimState.SafeLoad ? " FUSE - THIS WILL OVERLOAD THE BOX" : " FUSE IS OUT - CLICK TO PUSH IT IN"), () => G.Send(Cmd.Fuse, Sim.FuseCode(fu, !G.S.HasFuse(fu)))); }
            Add(Local(Cabin.MusicAt), .16f, () => G.S.Tune > 0 ? "MUSIC BOX: IT PLAYS" : "WIND THE MUSIC BOX  [HOLD X]", null, true, MusicId);
            var sign = new PixelScreen(72, 56); sign.Clear(new Color32(206, 190, 140, 255)); sign.Box(0, 0, 72, 56, Dark); sign.TextC(36, 5, "FUSES", Bad, 2); sign.TextC(36, 23, "TWO AT A", Dark); sign.TextC(36, 32, "TIME.", Dark); sign.TextC(36, 44, "<< BOX", Dark); sign.Apply(); Vector3 Q(float x, float y, float z) { var v = signC + signR * new Vector3(x, y, z); return Idx == 0 ? v : new Vector3(-v.x, v.y, v.z); } var sr = Idx == 0 ? signR : Quaternion.LookRotation(new Vector3(1.10f, 0, .60f).normalized); if (Idx == 0) { Kit.Go("sign board", Root, new MeshKit().At(Q(0, 0, .012f), sr.eulerAngles).Col(.6f, .6f, .55f).Box(Vector3.zero, new Vector3(.37f, .30f, .02f)).Build(), Kit.Mat("metal")); Kit.Panel("sign", Root, sign.Tex, Q(0, 0, 0), sr, .345f, .27f, .10f); }
            // keypad, right wall
            Vector3 K(float x, float y, float z) => padC + padR * new Vector3(x, y, z); Kit.Go("keypad", Root, new MeshKit().At(padC, padR.eulerAngles).Col(.8f, .85f, .8f).Box(new Vector3(0, 0, .03f), new Vector3(.37f, .50f, .05f)).Build(), Kit.Mat("panel", .06f)); Kit.Label("STATION CODE", Root, K(0, .215f, 0), padR, .036f, Ink, Dark);
            string keys = "123456789C0"; for (int i = 0; i < keys.Length; i++) { char ch = keys[i]; float x = -.096f + i % 3 * .096f, y = .12f - i / 3 * .096f; var s = new PixelScreen(11, 11); s.Clear(new Color32(150, 145, 120, 255)); s.Box(0, 0, 11, 11, new Color32(80, 78, 66, 255)); s.Text(3, 2, ch.ToString(), Dark); s.Apply(); Kit.Panel("key " + ch, Root, s.Tex, K(x, y, 0), padR, .076f, .076f, .35f); int dgt = ch == 'C' ? -1 : ch - '0'; Add(K(x, y, 0), .044f, () => ch == 'C' ? "CLEAR" : "KEY " + ch, () => G.Send(Cmd.Key, dgt)); }

            pump = Wheel("PUMP", pumpP, new Vector3(.8f, .45f, -.3f).normalized, new Color(.5f, 1.1f, 1.4f)); Add(pumpP, .15f, () => $"PUMP THE WATER OUT  [HOLD Q]  {G.S.Water:0}%", null, true, PumpId);
            reel = Wheel("REEL IN", reelP, new Vector3(-.8f, .45f, -.3f).normalized, new Color(1.4f, 1.1f, .4f)); Add(reelP, .15f, () => Mate.Out ? "REEL YOUR PARTNER IN  [HOLD R]" : "REEL (NOBODY IS OUTSIDE)", null, true, ReelId);
            var lq = Quaternion.LookRotation(new Vector3(-.55f, .55f, .6f).normalized); Kit.Go("lever box", Root, new MeshKit().At(leverP + lq * new Vector3(0, 0, .05f), lq.eulerAngles).Col(.8f, .8f, .75f).Box(Vector3.zero, new Vector3(.15f, .20f, .06f)).Build(), Kit.Mat("warn", .1f)); lever = Kit.Go("dive lever", Root, new MeshKit().Col(2, .4f, .2f).Tube(Vector3.zero, new Vector3(0, 0, -.13f), .012f, .012f, 6).Ball(new Vector3(0, 0, -.14f), Vector3.one * .026f, 7, 5).Build(), Kit.Mat("white", .16f), leverP, lq).transform; Kit.Label("GO DEEPER", Root, leverP + lq * new Vector3(0, -.13f, .01f), lq, .036f, Black, new Color32(210, 160, 40, 255)); Add(leverP + lq * new Vector3(0, 0, -.05f), .12f, () => Here(SiteKind.Drop) ? G.Solo ? "GO DEEPER  [HOLD E]" : "GO DEEPER, BOTH TOGETHER  [HOLD E]" : "DIVE LEVER (FIND THE HOLE FIRST)", null, true, UseId);
            Add(Local(SimState.HatchDir) * (Cabin.R - .24f), .21f, () => G.S.Is(Foe.Suit, Mode.Press) ? "HOLD IT SHUT!  [HOLD G]" : "GO OUTSIDE  [HOLD G]", null, true, HatchId);
            // your partner's head, when you have turned round
            Add(new Vector3(0, .12f, Idx == 0 ? -.29f : -.19f), .17f, () => Mate.Panic > 0 ? "SLAP THEM OUT OF IT!  [LMB]" : "SLAP  [LMB]", () => { G.Send(Cmd.Slap); }, false, -1, () => !Mate.Out && Mathf.Abs(LookYaw) > 128);
            for (int i = 0; i < 3; i++) { int id = Idx * 3 + i; Add(Cabin.MouthAt(id) + Vector3.back * .1f, Idx == 0 ? .17f : .10f, () => "PUNCH IT!  [LMB]", () => G.Send(Cmd.Punch, id), false, -1, () => G.S.Is(Foe.Lamprey, Mode.Press) && SimState.TeethLeft(G.S.FoeN, id) > 0); }

            // looking out through the port of a diving helmet
            visor = Kit.Go("visor", G.transform).transform; var v = new MeshKit().Col(.8f, .75f, .6f); v.Tube(new Vector3(0, 0, .035f), new Vector3(0, 0, .15f), .150f, .138f, 20, false, true); for (int i = 0; i < 20; i++) { float a = i * .314159f, b = a + .314159f; v.Tube(new Vector3(Mathf.Cos(a) * .141f, Mathf.Sin(a) * .141f, .15f), new Vector3(Mathf.Cos(b) * .141f, Mathf.Sin(b) * .141f, .15f), .007f, .007f, 4, false); } Kit.Go("port", visor, v.Build(), Kit.Mat("brass", .035f));
            v = new MeshKit().Col(Idx == 0 ? new Color(.6f, 1.0f, 1.7f) : new Color(1.6f, 1.1f, .4f)).Tube(new Vector3(.24f, -.26f, .22f), new Vector3(.19f, -.18f, .50f), .055f, .048f, 8); v.Col(.35f, .33f, .3f).Ball(new Vector3(.185f, -.175f, .54f), new Vector3(.055f, .06f, .075f), 8, 5); v.Col(1.2f, 1.2f, 1.2f).Tube(new Vector3(.185f, -.15f, .52f), new Vector3(.172f, -.15f, .73f), .014f, .008f, 6); Kit.Go("welder", visor, v.Build(), Kit.Mat("canvas", .05f)); visor.gameObject.SetActive(false);
        }
        protected bool Here(SiteKind k) { int j = G.World.Current(G.S); return j >= 0 && G.S.AtSite && G.World.Sites[j].Kind == k; }

        /// <summary>Needles, levers and screens. Runs for both seats, because you can turn round and look at the other one.</summary>
        public void Animate(float dt)
        {
            var s = G.S; var i = Mine; bool inside = !Me.Out; foreach (var g in gauges) { float v = Mathf.Clamp01(g.Value()); g.Shown = Mathf.Lerp(g.Shown, v + (UnityEngine.Random.value - .5f) * .012f, dt * 6); g.Needle.localRotation = DashRot * Quaternion.Euler(0, 0, 135 - g.Shown * 270); }
            foreach (var kv in switchOn) levers[kv.Key].localRotation = DashRot * Quaternion.Euler(kv.Value() ? 32 : -32, 0, 0);
            if (inside && i.Pump) pump.Rotate(0, 0, -420 * dt, Space.Self); if (inside && i.Reel && Mate.Out) reel.Rotate(0, 0, -380 * dt, Space.Self); lever.localRotation = Quaternion.Slerp(lever.localRotation, Quaternion.LookRotation(new Vector3(-.55f, .55f, .6f).normalized) * Quaternion.Euler(inside && i.Use && Here(SiteKind.Drop) ? 45 : -35, 0, 0), dt * 9);
            Moving(dt); if (Time.time >= nextDraw) { nextDraw = Time.time + .09f; DrawScreens(); }
        }
        protected abstract void Moving(float dt);
        protected abstract void DrawScreens();
        /// <summary>The keys only this seat has.</summary>
        protected abstract void Own(ref SeatInput i);

        // ------------------------------------------------------------------ one frame in the chair

        bool wasOut;
        public SeatInput Tick(float dt, Vector3 diver)
        {
            var i = new SeatInput(); if (Me.Out != wasOut) { wasOut = Me.Out; if (Me.Out) { OutYaw = G.S.Yaw + 180; OutPitch = 25; } else { LookYaw = 0; LookPitch = homePitch; } } if (visor.gameObject.activeSelf != Me.Out) visor.gameObject.SetActive(Me.Out);
            if (Me.Out) { Swim(ref i, dt, diver); return i; } Sit(dt); i.LookYaw = LookYaw; i.LookPitch = LookPitch; if (G.Bot) return i; bool H(Key k, int id) => Inp.Held(k) || Holding?.Id == id;
            if (G.S.Phase == Phase.Lobby) { if (Inp.Down(Key.R)) G.Send(Cmd.Ready); if (Inp.Down(Key.Tab) && !G.Solo) G.Send(Cmd.Swap); int l = Inp.Digit(); if (l >= 1 && l <= 3) G.Send(Cmd.Level, l - 1); }
            else { int d = Inp.Digit(); if (d >= 0) G.Send(Cmd.Key, d); if (Inp.Down(Key.Backspace)) G.Send(Cmd.Key, -1); }
            i.Use = H(Key.E, UseId); i.Pump = H(Key.Q, PumpId); i.Hatch = H(Key.G, HatchId); i.Reel = H(Key.R, ReelId); i.Music = H(Key.X, MusicId); Own(ref i); return i;
        }

        void Swim(ref SeatInput i, float dt, Vector3 diver)
        {
            Hover = null; Holding = null; bool awake = Me.Awake; if (!G.Bot) { var d = Inp.Look * (G.Sensitivity * .085f); OutYaw += d.x; OutPitch = Mathf.Clamp(OutPitch - d.y, -85, 85); } else { OutYaw = Mine.LookYaw; OutPitch = Mine.LookPitch; }
            var cam = G.Rig.Cam; float sway = Mathf.Sin(Time.time * .8f) * 1.6f; cam.transform.SetPositionAndRotation(diver + Vector3.up * (Mathf.Sin(Time.time * 1.1f) * .03f), Quaternion.Euler(OutPitch + (awake ? 0 : 25), OutYaw, sway + (awake ? 0 : 40))); cam.transform.position += cam.transform.rotation * ShakeOffset(dt); cam.fieldOfView = fov = 72; visor.SetPositionAndRotation(cam.transform.position, cam.transform.rotation * Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * .8f, 0, 0)); i.LookYaw = Mathf.DeltaAngle(0, OutYaw); i.LookPitch = OutPitch; if (G.Bot) return;
            i.X = Inp.Axis(Key.A, Key.D); i.Z = Inp.Axis(Key.S, Key.W); i.Y = Inp.Axis(Key.LeftCtrl, Key.LeftShift); i.Weld = Inp.Hold; i.Use = Inp.Held(Key.E); if (Inp.Down(Key.F)) G.Send(Cmd.Torch);
        }
        public void HideVisor() { if (visor.gameObject.activeSelf) visor.gameObject.SetActive(false); wasOut = Me.Out; }
        public void DestroyVisor() { if (visor != null) UnityEngine.Object.Destroy(visor.gameObject); }

        // ------------------------------------------------------------------ looking around

        protected void Look(float limit) { if (!G.Bot) { var d = Inp.Look * (G.Sensitivity * .085f * fov / 66f); LookYaw = Mathf.Clamp(LookYaw + d.x, -limit, limit); LookPitch = Mathf.Clamp(LookPitch - d.y, -84, 78); } }
        protected void Sit(float dt)
        {
            Look(175); lean = Mathf.MoveTowards(lean, Inp.Zoom ? 1 : 0, dt * 5); fov = Mathf.Lerp(66, 27, lean); kickV += (-kick * 130 - kickV * 9) * dt; kick += kickV * dt; var cam = G.Rig.Cam; cam.transform.SetPositionAndRotation(Root.TransformPoint(Eye + new Vector3(kick.y * -.002f, Mathf.Sin(Time.time * 1.5f) * .004f, lean * .05f)), Root.rotation * Quaternion.Euler(LookPitch, LookYaw, 0) * Quaternion.Euler(kick)); cam.transform.position += cam.transform.rotation * ShakeOffset(dt); cam.fieldOfView = fov; Pick();
        }
        Vector3 kick, kickV;
        /// <summary>Your head after somebody's open hand has met it.</summary>
        public void Slapped(float side) { kickV += new Vector3(-90, side * 520, side * -380); shake = Mathf.Max(shake, 1.1f); }
        protected void Pick()
        {
            Hover = null; float best = 1; var ray = Root.InverseTransformDirection(G.Rig.Cam.transform.forward); var o = Root.InverseTransformPoint(G.Rig.Cam.transform.position); ray.Normalize();
            foreach (var k in Knobs) { if (k.Active != null && !k.Active()) continue; var d = k.Pos - o; float along = Vector3.Dot(d, ray); if (along < .05f) continue; float off = (d - ray * along).magnitude / k.R; if (off < best) { best = off; Hover = k; } }
            Holding = null; if (Hover == null || G.Bot) return; if (Hover.Hold) { if (Inp.Hold) Holding = Hover; } else if (Inp.Click) Hover.Click?.Invoke();
        }
        public void Shake(float a) => shake = Mathf.Max(shake, a);
        protected Vector3 ShakeOffset(float dt) { shake = Mathf.MoveTowards(shake, 0, dt * .9f); float t = Time.time * 31; return new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * (shake * .12f); }

        // ------------------------------------------------------------------ hud

        public virtual void DrawHud(PixelScreen h)
        {
            if (Me.Out) { HudOutside(h); return; }
            int cx = h.W / 2, cy = h.H / 2; var col = Hover != null ? new Color32(255, 230, 170, 255) : new Color32(150, 150, 140, 255); h.Px(cx, cy, col); if (Hover != null) { h.Px(cx - 2, cy, col); h.Px(cx + 2, cy, col); h.Px(cx, cy - 2, col); h.Px(cx, cy + 2, col); string t = Hover.Hint(); int w = PixelScreen.Width(t) + 6; h.Shade(cx - w / 2, cy + 12, w, 11, Black, .7f); h.TextC(cx, cy + 14, t, col); }
            var s = G.S; int line = 0; void B(string t, float v, Color32 c) { Bar(h, t, v, c, line * 13); line++; } if (s.Phase != Phase.Dive) return;
            if (s.Load > SimState.SafeLoad) B("OVERLOAD", s.Overload / Sim.OverloadTime, Mathf.Repeat(Time.time, .3f) < .15f ? Bad : Amber); else if (Mine.Music) B("MUSIC BOX", s.Tune / Sim.TuneTime, Amber); if (Me.Hatch > 0) B("OPENING THE HATCH", Me.Hatch, Amber); if (s.Plunge > 0) B("GOING DEEPER", s.Plunge, Amber);
            if (s.Mode == Mode.Press || s.Mode == Mode.Grip) switch (s.Foe)
                {
                    case Foe.Suit: if (s.Mode == Mode.Grip) break; B("HATCH FORCED", s.Danger, Bad); B("SHAKING IT OFF", s.Ward, Crt); break;
                    case Foe.Lamprey: B("GLASS CRACKING", s.Danger, Bad); break; case Foe.Squid: B("IT LOSES INTEREST", s.Ward, Crt); break; case Foe.Listener: B("IT HEARS US", s.Danger, Bad); B("IT MOVES ON", s.Ward, Crt); break;
                    case Foe.Crab: B("HULL CRACKING", s.Danger, Bad); B("LETTING GO", s.Ward, Crt); break; case Foe.Passenger: B("IT LEANS CLOSER", s.Danger, Bad); B("IT IS FADING", s.Ward, Crt); break; case Foe.Hands: B("PULLED DOWN", s.Danger, Bad); B("LETTING GO", s.Ward, Crt); break;
                }
            if (line >= 3) return; if (Here(SiteKind.Core) && (s.Job > 0 || s.Heat > 0)) { B("DRILL", s.Job, Crt); B(s.Heat > .78f ? "TOO HOT" : "HEAT", s.Heat, s.Heat > .78f ? Bad : Amber); if (Idx == 0 && !G.Solo) B("COOLANT", s.Coolant, new Color32(90, 170, 255, 255)); }
            else if (Here(SiteKind.Specimen) && s.Job > 0) B("EXPOSING THE PHOTO", s.Job, Crt); else if (Here(SiteKind.Relay)) h.TextC(cx, 176, CodeText(), Me.CodeOk ? Crt : Amber, 2);
        }
        /// <summary>What this seat has typed so far.</summary>
        protected string CodeText() { string e = Me.CodeOk ? "OK " : Me.CodeLen > 0 ? Me.CodeIn.ToString(new string('0', Me.CodeLen)) : ""; return Me.CodeOk ? "OK" : string.Join(" ", e.PadRight(WorldGen.CodeLength, '_').ToCharArray()); }

        void HudOutside(PixelScreen h)
        {
            var s = G.S; var at = Me.Pos; marks.Clear(); int cx = h.W / 2, cy = h.H / 2; h.Px(cx, cy, Ink); int job = G.World.Current(s); float bd = 1e9f; int leak = -1; for (int i = 0; i < SimState.LeakCount; i++) if (s.Leaks[i] > 0) { float d = (s.LeakPos(i) - at).magnitude; if (d < bd) { bd = d; leak = i; } }
            int line = 0; void B(string t, float v, Color32 c) { Bar(h, t, v, c, line * 13); line++; } bool weld = Mine.Weld, far = false; void Work(Vector3 p, string tag, Color32 c, string bar, float v, float reach) { Mark(h, p, tag, c); float d = (p - at).magnitude; if (d < reach + .6f) B(bar, v, Crt); else if (weld && d < reach + 4) far = true; }
            if (Mate.Out && Mate.Caught) Work(Mate.Pos, "PARTNER", Bad, "CUTTING THEM FREE", Mate.Free, 3.4f); if (s.Is(Foe.Hands, Mode.Press)) Work(s.UnderPos, "HANDS", Bad, "BURNING", s.Ward, Sim.WeldReach); if (s.Snag > 0) Work(s.UnderPos, "NET", Bad, "CUTTING THE NET", 1 - s.Snag, Sim.WeldReach); if (leak >= 0) Work(s.LeakPos(leak), "LEAK", Bad, "WELD", 1 - s.Leaks[leak], Sim.WeldReach);
            if (far && line == 0) h.TextC(cx, cy + 14, "TOO FAR AWAY. GET CLOSER", Amber); if (Me.Caught) B("STRUGGLING FREE", Me.Free, Amber); if (job >= 0 && s.AtSite && G.World.Sites[job].Kind == SiteKind.BlackBox) Mark(h, G.World.Sites[job].Pos + Vector3.up * .4f, "BLACK BOX", Amber); Mark(h, s.HatchPos - s.Rot * SimState.HatchDir * .5f, "HATCH", Crt); if (s.Is(Foe.Suit, Mode.Stalk)) Mark(h, s.FoePos + Vector3.up * 1.8f, "?", Bad);
            h.Shade(cx - 60, h.H - 40, 120, 12, Black, .6f); h.Text(cx - 56, h.H - 38, "AIR", Me.Air < 30 ? Bad : Ink); h.Box(cx - 34, h.H - 38, 90, 7, Dim); h.Fill(cx - 33, h.H - 37, (int)(88 * Me.Air / 100), 5, Me.Air < 30 ? Mathf.Repeat(Time.time, .4f) < .25f ? Bad : Dim : Crt); if ((s.HatchPos - at).magnitude < 2 && !Me.Caught) h.TextC(cx, cy + 26, "[E] GO INSIDE", Crt); if (!Me.Awake) h.Shade(0, 0, h.W, h.H, Black, .55f + .3f * Mathf.Sin(Time.time * 2));
        }
        protected static void Bar(PixelScreen h, string t, float v, Color32 c, int dy = 0) { int cx = h.W / 2, y = 172 + dy; h.Shade(cx - 112, y - 2, 206, 12, Black, .65f); h.TextR(cx - 4, y, t, c); h.Box(cx, y, 88, 7, Dim); h.Fill(cx + 1, y + 1, (int)(86 * Mathf.Clamp01(v)), 5, c); }

        /// <summary>A tag over something in the world, pinned to the edge of the glass when it is out of view.</summary>
        readonly List<Vector2Int> marks = new List<Vector2Int>();
        void Mark(PixelScreen h, Vector3 at, string t, Color32 c)
        {
            var cam = G.Rig.Cam; var v = cam.transform.InverseTransformPoint(at); float m = (at - Me.Pos).magnitude, tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), asp = h.W / (float)h.H; Vector2 p = v.z > .05f ? new Vector2(v.x / (v.z * tan * asp), v.y / (v.z * tan)) : new Vector2(v.x, v.y).normalized * 9; bool off = Mathf.Abs(p.x) > .62f || Mathf.Abs(p.y) > .58f; if (off) p *= Mathf.Min(.62f / Mathf.Max(.001f, Mathf.Abs(p.x)), .58f / Mathf.Max(.001f, Mathf.Abs(p.y)));
            int x = (int)((p.x * .5f + .5f) * h.W), y = (int)((.5f - p.y * .5f) * h.H); while (marks.Exists(q => Mathf.Abs(q.x - x) < 50 && Mathf.Abs(q.y - y) < 22)) y -= 24; marks.Add(new Vector2Int(x, y)); if (off) { var d = p.normalized; for (int i = 0; i < 7; i++) h.Disc(x + d.x * i * 1.5f, y - d.y * i * 1.5f, (7 - i) * .5f, c); h.TextC(x - (int)(d.x * 26), y - 3 + (int)(d.y * 12), t, c); } else { h.Box(x - 5, y - 5, 11, 11, c); h.TextC(x, y - 15, t + " " + m.ToString("0") + "M", c); }
        }
        public static List<string> Split(string s, int n) { var l = new List<string>(); string c = ""; foreach (var w in s.Split(' ')) { if (c.Length + w.Length + 1 > n && c.Length > 0) { l.Add(c); c = w; } else c = c.Length == 0 ? w : c + " " + w; } l.Add(c); return l; }
    }
}
