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
        public static bool RawDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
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

    public abstract class Seat
    {
        public readonly Transform Root; public readonly List<Knob> Knobs = new List<Knob>(); protected readonly Game G; public float LookYaw, LookPitch; protected Vector3 Eye; public Knob Hover { get; protected set; } public Knob Holding { get; protected set; }
        protected float fov = 66, shake;
        protected Seat(Game g, string name) { G = g; Root = new GameObject(name).transform; Root.SetParent(g.transform, false); }

        protected Knob Add(Vector3 pos, float r, Func<string> hint, Action click = null, bool hold = false, int id = -1, Transform part = null, Func<bool> active = null)
        { var k = new Knob { Pos = pos, R = r, Hint = hint, Click = click, Hold = hold, Id = id, Part = part, Active = active }; Knobs.Add(k); return k; }

        protected void Look(float limit)
        {
            if (!G.Bot) { var d = Inp.Look * (G.Sensitivity * .085f * fov / 66f); LookYaw = Mathf.Clamp(LookYaw + d.x, -limit, limit); LookPitch = Mathf.Clamp(LookPitch - d.y, -82, 78); }
        }
        protected void Pick()
        {
            Hover = null; float best = 1; var ray = Root.InverseTransformDirection(G.Rig.Cam.transform.forward); var o = Root.InverseTransformPoint(G.Rig.Cam.transform.position); ray.Normalize();
            foreach (var k in Knobs) { if (k.Active != null && !k.Active()) continue; var d = k.Pos - o; float along = Vector3.Dot(d, ray); if (along < .05f) continue; float off = (d - ray * along).magnitude / k.R; if (off < best) { best = off; Hover = k; } }
            Holding = null; if (Hover == null || G.Bot) return; if (Hover.Hold) { if (Inp.Hold) Holding = Hover; } else if (Inp.Click) Hover.Click?.Invoke();
        }
        public void Shake(float a) => shake = Mathf.Max(shake, a);
        protected Vector3 ShakeOffset(float dt) { shake = Mathf.MoveTowards(shake, 0, dt * .9f); float t = Time.time * 31; return new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * (shake * .12f); }
        public abstract void DrawHud(PixelScreen h);
        public virtual void Destroy() { if (Root != null) UnityEngine.Object.Destroy(Root.gameObject); }
    }
}
