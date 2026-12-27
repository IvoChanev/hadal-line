using UnityEngine;
using UnityEngine.InputSystem;

namespace HadalLine
{
    /// <summary>
    /// Fullscreen or window. The choice is ours, not the player's leftover Unity setting: that one can get stuck on "window".
    /// F11 and the settings button switch it. Alt+Enter is handled by Unity, and noticed here.
    /// </summary>
    public static class GameWindow
    {
        const string Pref = "hadal.full"; static bool remember, held; static int waited, tries;
        public static bool Full { get; private set; } = true;
        public static string Label => "SCREEN: " + (Full ? "FULLSCREEN" : "WINDOW") + " [F11]";
        static bool Real => !Application.isBatchMode && !Application.isEditor;

        public static void Begin(bool save) { remember = save; Full = !save || PlayerPrefs.GetInt(Pref, 1) == 1; if (Real && (Full || Screen.fullScreen)) Apply(); }
        public static void Toggle() { Full = !Full; Save(); tries = 0; if (Real) Apply(); }
        public static void Tick()
        {
            if (Inp.RawDown(Key.F11)) { Toggle(); return; }
            if (!Real) return;
            if (Screen.fullScreen == Full) { held = true; return; }
            if (held) { Full = Screen.fullScreen; Save(); tries = 0; Apply(); } // it was right and then changed: someone pressed Alt+Enter
            else if (++waited > 40 && tries < 3) { tries++; Apply(); } // a switch takes a few frames, and one asked for while loading can be dropped
        }
        static void Save() { if (remember) { PlayerPrefs.SetInt(Pref, Full ? 1 : 0); PlayerPrefs.Save(); } }
        static void Apply()
        {
            held = false; waited = 0; var d = Screen.mainWindowDisplayInfo;
            if (Full) Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); else { int h = d.height * 2 / 3; Screen.SetResolution(Mathf.Min(h * 16 / 9, d.width * 9 / 10), h, FullScreenMode.Windowed); }
        }
    }
}
