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
        public static bool Zoom => !Locked && Mouse.current != null && Mouse.current.rightButton.isPressed; public static bool ZoomDown => !Locked && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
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
        public Func<string> Hint; public Vector3 Pos; public float R; public Action Click; public bool Hold; public Func<bool> Active; public int Id; public Transform Part;
    }

    /// <summary>One of the two chairs. Both face away from the middle of the ball, so each works in its own "forward".</summary>
    public abstract class Seat
    {
        protected static readonly Color32 Ink = new Color32(214, 206, 170, 255), Dark = new Color32(18, 22, 20, 255), Crt = new Color32(120, 255, 160, 255), Dim = new Color32(40, 110, 66, 255), Amber = new Color32(255, 176, 60, 255), Bad = new Color32(255, 70, 50, 255), Off = new Color32(3, 5, 4, 255);
        public readonly Transform Root; public readonly List<Knob> Knobs = new List<Knob>(); protected readonly Game G; public float LookYaw, LookPitch; protected Vector3 Eye; public Knob Hover { get; protected set; } public Knob Holding { get; protected set; }
        protected float fov = 66, shake, lean; float nextDraw; readonly List<Gauge> gauges = new List<Gauge>(); readonly Dictionary<string, Transform> levers = new Dictionary<string, Transform>(); readonly Dictionary<string, Func<bool>> switchOn = new Dictionary<string, Func<bool>>();
        sealed class Gauge { public Transform Needle; public Func<float> Value; public float Shown; }

        protected Seat(Game g, string name, Transform ball, float turn) { G = g; Root = new GameObject(name).transform; Root.SetParent(ball, false); Root.localRotation = Quaternion.Euler(0, turn, 0); }

        protected Knob Add(Vector3 pos, float r, Func<string> hint, Action click = null, bool hold = false, int id = -1, Func<bool> active = null)
        { var k = new Knob { Pos = pos, R = r, Hint = hint, Click = click, Hold = hold, Id = id, Active = active }; Knobs.Add(k); return k; }

        // ------------------------------------------------------------------ the console in front of a seat

        static readonly Vector3 dashC = new Vector3(0, -.43f, .89f), dashU = new Vector3(0, .60f, .80f), dashN = new Vector3(0, .80f, -.60f); protected static readonly Quaternion DashRot = Quaternion.LookRotation(-dashN, dashU);
        protected static Vector3 D(float x, float y, float o) => dashC + Vector3.right * x + dashU * y + dashN * o;

        protected void Desk()
        {
            var k = new MeshKit().Col(1.1f, 1.15f, 1.1f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, dashU * .46f, dashN, 14, 6, 2f); k.Wall(D(-.62f, -.25f, 0), Vector3.right * 1.24f, Vector3.down * .4f, Vector3.back, 10, 4, 2f); Kit.Go("dash", Root, k.Build(), Kit.Mat("panel"));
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
            Dial("HULL", -.52f, .115f, () => G.S.Hull / 100, () => $"HULL {G.S.Hull:0}%", true, false); Dial("AIR", -.52f, -.045f, () => G.S.Air / 100, () => $"AIR IN THE BALL {G.S.Air:0}%", true, false);
            Dial("WATER", .52f, .115f, () => G.S.Water / 100, () => $"WATER INSIDE {G.S.Water:0}%", false, true); Dial("POWER", .52f, -.045f, () => G.S.Power / 100, () => $"POWER {G.S.Power:0}%", true, false);
        }
        protected void Switch(string n, float x, Func<bool> on, Func<string> hint, Action act, int holdId = -1)
        {
            Kit.Label(n, Root, D(x, -.212f, .006f), DashRot, .034f, Ink, Dark); var k = new MeshKit().Col(1.6f, 1.5f, 1.3f).Tube(Vector3.zero, new Vector3(0, 0, -.045f), .008f, .012f, 6); levers[n] = Kit.Go("switch " + n, Root, k.Build(), Kit.Mat("metal", .15f), D(x, -.165f, .004f), DashRot).transform; switchOn[n] = on; Add(D(x, -.178f, .01f), .06f, hint, act, holdId >= 0, holdId);
        }
        protected Material Bulb(Vector3 p, float r = .014f) { var m = Kit.Mat(Kit.Tex("white"), .1f); Kit.Go("bulb", Root, new MeshKit().Ball(Vector3.zero, Vector3.one * r, 7, 4).Build(), m, p); return m; }
        protected static void Glow(Material m, bool on, Color c) { m.SetColor("_Color", on ? c : c * .12f); m.SetFloat("_Emission", on ? 1.8f : .15f); }
        protected Transform Wheel(string n, Vector3 p, Vector3 face, Color col)
        {
            var r = Quaternion.LookRotation(-face); var w = new MeshKit().Col(col); for (int i = 0; i < 10; i++) { float a = i * .62832f, b = a + .62832f; w.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .13f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .13f, .014f, .014f, 5, false); }
            for (int i = 0; i < 3; i++) { float a = i * 2.0944f; w.Tube(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .13f, .01f, .01f, 4, false); } w.Tube(new Vector3(.13f, 0, 0), new Vector3(.13f, 0, -.07f), .014f, .014f, 5); if (n != null) Kit.Label(n, Root, p + Vector3.up * .19f, r, .036f, Ink, Dark); return Kit.Go("wheel", Root, w.Build(), Kit.Mat("metal", .08f), p, r).transform;
        }

        /// <summary>Needles, levers and screens. Runs for both seats, because you can turn round and look at the other one.</summary>
        public void Animate(float dt)
        {
            foreach (var g in gauges) { float v = Mathf.Clamp01(g.Value()); g.Shown = Mathf.Lerp(g.Shown, v + (UnityEngine.Random.value - .5f) * .012f, dt * 6); g.Needle.localRotation = DashRot * Quaternion.Euler(0, 0, 135 - g.Shown * 270); }
            foreach (var kv in switchOn) levers[kv.Key].localRotation = DashRot * Quaternion.Euler(kv.Value() ? 32 : -32, 0, 0); Moving(dt); if (Time.time >= nextDraw) { nextDraw = Time.time + .09f; DrawScreens(); }
        }
        protected abstract void Moving(float dt);
        protected abstract void DrawScreens();

        // ------------------------------------------------------------------ looking around

        protected void Look(float limit) { if (!G.Bot) { var d = Inp.Look * (G.Sensitivity * .085f * fov / 66f); LookYaw = Mathf.Clamp(LookYaw + d.x, -limit, limit); LookPitch = Mathf.Clamp(LookPitch - d.y, -84, 78); } }
        protected void Sit(float dt)
        {
            Look(175); lean = Mathf.MoveTowards(lean, Inp.Zoom ? 1 : 0, dt * 5); fov = Mathf.Lerp(66, 27, lean); var cam = G.Rig.Cam; cam.transform.SetPositionAndRotation(Root.TransformPoint(Eye + new Vector3(0, Mathf.Sin(Time.time * 1.5f) * .004f, lean * .05f)), Root.rotation * Quaternion.Euler(LookPitch, LookYaw, 0)); cam.transform.position += cam.transform.rotation * ShakeOffset(dt); cam.fieldOfView = fov; Pick();
        }
        protected void Pick()
        {
            Hover = null; float best = 1; var ray = Root.InverseTransformDirection(G.Rig.Cam.transform.forward); var o = Root.InverseTransformPoint(G.Rig.Cam.transform.position); ray.Normalize();
            foreach (var k in Knobs) { if (k.Active != null && !k.Active()) continue; var d = k.Pos - o; float along = Vector3.Dot(d, ray); if (along < .05f) continue; float off = (d - ray * along).magnitude / k.R; if (off < best) { best = off; Hover = k; } }
            Holding = null; if (Hover == null || G.Bot) return; if (Hover.Hold) { if (Inp.Hold) Holding = Hover; } else if (Inp.Click) Hover.Click?.Invoke();
        }
        public void Shake(float a) => shake = Mathf.Max(shake, a);
        protected Vector3 ShakeOffset(float dt) { shake = Mathf.MoveTowards(shake, 0, dt * .9f); float t = Time.time * 31; return new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * (shake * .12f); }

        public virtual void DrawHud(PixelScreen h)
        {
            int cx = h.W / 2, cy = h.H / 2; var col = Hover != null ? new Color32(255, 230, 170, 255) : new Color32(150, 150, 140, 255); h.Px(cx, cy, col); if (Hover == null) return; h.Px(cx - 2, cy, col); h.Px(cx + 2, cy, col); h.Px(cx, cy - 2, col); h.Px(cx, cy + 2, col); string t = Hover.Hint(); int w = PixelScreen.Width(t) + 6; h.Shade(cx - w / 2, cy + 12, w, 11, new Color32(0, 0, 0, 255), .7f); h.TextC(cx, cy + 14, t, col);
        }
        public static List<string> Split(string s, int n) { var l = new List<string>(); string c = ""; foreach (var w in s.Split(' ')) { if (c.Length + w.Length + 1 > n && c.Length > 0) { l.Add(c); c = w; } else c = c.Length == 0 ? w : c + " " + w; } l.Add(c); return l; }
    }
}
