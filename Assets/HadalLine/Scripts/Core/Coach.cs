using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// Says in plain words what each player should be doing right now. Every rule of the game has a line here,
    /// so nobody has to read a manual first. The HUD, the consoles and the menus all use it.
    /// </summary>
    public static class Coach
    {
        public static string Job(SiteKind k) => k switch { SiteKind.Specimen => "PHOTOGRAPH THE CREATURE", SiteKind.Core => "DRILL THE VENT", SiteKind.Relay => "RESTART THE OLD STATION", _ => "BRING BACK THE BLACK BOX" };

        /// <summary>Where something is, in the pilot's terms.</summary>
        public static string Side(SimState s, Vector3 at) { float a = Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, at)); return Mathf.Abs(a) < 40 ? "AHEAD" : Mathf.Abs(a) > 140 ? "BEHIND" : a > 0 ? "RIGHT" : "LEFT"; }

        /// <summary>The headline: which job, or what phase of the dive.</summary>
        public static string Title(SimState s, WorldGen w)
        {
            if (s.Phase == Phase.Descent) return "GOING DOWN"; if (s.Phase == Phase.Ascent) return "GOING HOME"; int j = w.Current(s);
            return j < 0 ? "ALL JOBS DONE" : $"JOB {s.DoneCount + 1} OF 4: {Job(w.Sites[j].Kind)}";
        }

        /// <summary>The next step of the current job, for one seat.</summary>
        public static string Step(SimState s, WorldGen w, Role r, bool solo)
        {
            bool pilot = r == Role.Pilot; if (s.Phase == Phase.Descent) return "TRY YOUR CONTROLS ON THE WAY";
            if (s.Phase == Phase.Ascent) return pilot ? "THE SHARK FOLLOWS. SHOCK IT WHEN IT IS CLOSE" : "WATCH THE SONAR. CALL OUT THE SHARK"; int j = w.Current(s);
            if (j < 0) return s.Out ? pilot ? "HOLD [R] TO REEL YOUR PARTNER IN" : "GET BACK INSIDE FIRST" : solo ? "HOLD [E] TO DROP THE WEIGHTS" : "BOTH HOLD [E] TO DROP THE WEIGHTS"; var k = w.Sites[j].Kind;
            if (pilot && s.Out) return solo ? "YOUR DIVER IS OUTSIDE. [TAB] TO SWIM" : "HOLD STILL. [R] REELS YOUR PARTNER IN";
            if (s.Out && !(s.AtSite && k == SiteKind.BlackBox)) return s.LeakTotal > 0 ? "WELD THE CRACK, THEN GO BACK INSIDE" : "GO BACK TO THE HATCH AND PRESS [E]";
            if (!s.AtSite) return pilot ? "FOLLOW THE ARROW" : "WATCH THE SONAR WHILE YOUR PARTNER DRIVES";
            switch (k)
            {
                case SiteKind.Specimen: return pilot ? s.InFrame ? "GOOD. SAY 'PHOTO' TO YOUR PARTNER" : "TURN UNTIL IT IS IN YOUR WINDOW" : s.InFrame ? "PRESS [E] TO TAKE THE PHOTO" : "THE PILOT HAS TO FACE IT FIRST";
                case SiteKind.Core: return s.DrillJam > 0 ? "DRILL JAMMED. WAIT" : pilot ? s.Vel.magnitude > 1.5f ? "STOP HERE" : "HOLD STILL. YOUR PARTNER DRILLS" : s.Vel.magnitude > 1.5f ? "THE PILOT HAS TO STOP FIRST" : s.DrillHeat > .78f ? "TOO HOT! LET GO!" : "HOLD [E] TO DRILL. LET GO WHEN IT GETS HOT";
                case SiteKind.Relay: return pilot ? "TELL YOUR PARTNER THE CODE: " + w.Code : "ASK FOR THE CODE. TYPE IT WITH THE NUMBER KEYS";
                default: return pilot ? "STOP HERE. YOUR PARTNER SWIMS OUT TO GET IT" : s.Out ? "SWIM TO THE ORANGE BOX AND PRESS [E]" : "HOLD [G] TO GO OUT AND GET IT";
            }
        }

        /// <summary>What is going wrong and how to survive it. Null when all is well. The most urgent thing wins.</summary>
        public static string Alert(SimState s, WorldGen w, Role r, bool solo)
        {
            bool pilot = r == Role.Pilot, outside = !pilot && s.Out; if (s.Phase != Phase.Dive && s.Phase != Phase.Ascent) return null;
            if (s.Out && s.DiverAir <= 0) return pilot ? "YOUR PARTNER IS OUT COLD! HOLD [R] TO REEL THEM IN!" : "NO AIR. ONLY THE PILOT CAN SAVE YOU";
            if (s.Suit == SuitMode.Hold) return pilot ? "IT HAS YOUR PARTNER! HOLD [R]!" : "IT HAS YOU! HOLD [LMB] AND BURN IT!";
            if (s.Suit == SuitMode.Cling) return pilot ? s.DriveLive ? "IT IS AT THE HATCH! DRIVE OR SPIN TO SHAKE IT OFF!" : "IT IS AT THE HATCH! PARTNER: HOLD [G]!" : "IT IS OPENING THE HATCH! HOLD [G] TO KEEP IT SHUT!";
            if (s.Shark == SharkMode.Charge)
            {
                int m = Mathf.RoundToInt(s.SharkRange); bool near = m < Sim.ShockRange; if (outside) return $"SHARK {m} M! GET BEHIND THE BALL!";
                if (pilot && s.IsBlown(Fuse.Shock)) return "SHARK! THE SHOCK FUSE IS BLOWN!"; if (pilot) return solo ? near ? $"SHARK {m} M - NOW! [SPACE]!" : $"SHARK {m} M - WAIT..." : "SHARK COMING! YOUR PARTNER SEES HOW FAR. [SPACE] UNDER 20 M!";
                return near ? $"SHARK {m} M - TELL THE PILOT: NOW!" : $"SHARK {m} M - WAIT...";
            }
            if (s.Squid == SquidMode.Watch || s.Squid == SquidMode.Grab || s.Squid == SquidMode.Approach)
            {
                string head = s.Squid == SquidMode.Grab ? "THE SQUID HAS US! " : s.Squid == SquidMode.Watch ? "IT IS LOOKING IN! " : "GIANT SQUID! ";
                if (pilot && s.LampLit) return head + (solo ? "[F] LIGHTS OFF!" : "[F] LAMP OFF!"); if (!pilot && !s.Out && s.CabinLit) return head + (solo ? "[F] LIGHTS OFF!" : "[F] CABIN LIGHT OFF!"); if (outside && s.TorchLit) return head + "[F] TORCH OFF!";
                if (s.AnyLight) return head + "TELL YOUR PARTNER: LIGHTS OFF!"; return pilot ? head + "STAY DARK. TOUCH NOTHING" : head + "STAY DARK. WAIT";
            }
            if (s.Shark == SharkMode.Circle || s.Shark == SharkMode.Turn) return outside ? "SHARK! GET BACK INSIDE!" : pilot ? s.Out ? "SHARK! REEL YOUR PARTNER IN: HOLD [R]" : "SHARK CIRCLING. READY TO SHOCK [SPACE]" : "SHARK CIRCLING. CALL OUT ITS DISTANCE";
            if (s.Suit == SuitMode.Walk)
            {
                if (outside) return s.SuitLit ? "KEEP YOUR TORCH ON IT" : "SOMETHING WALKS TOWARDS YOU. SHINE YOUR TORCH ON IT!"; string at = Side(s, s.SuitPos);
                return s.SuitLit ? "IT CANNOT MOVE IN THE LIGHT. KEEP IT THERE" : pilot ? $"SOMETHING WALKS UP FROM {(at == "LEFT" || at == "RIGHT" ? "THE " + at : at)}. TURN YOUR LAMP ON IT!" : $"SOMETHING IS WALKING TO US - {at}. TELL THE PILOT";
            }
            if (outside && s.DiverAir < 30) return "LOW AIR! GO BACK TO THE HATCH"; if (pilot && s.Out && s.DiverAir < 25) return "PARTNER LOW ON AIR. HOLD [R] TO REEL THEM IN";
            if (s.Pos.y < -40 && s.Phase == Phase.Dive) return "TOO DEEP! THE HULL IS GIVING WAY. GO UP";
            for (int i = 0; i < 3; i++) if (s.IsBlown((Fuse)i)) { string n = ((Fuse)i).ToString().ToUpperInvariant(); return pilot ? n + " IS DEAD. ASK YOUR PARTNER FOR A FUSE" : s.Out ? null : n + " FUSE BLOWN. LOOK LEFT AND CLICK IT"; }
            if (s.LeakTotal > 0 && s.Phase == Phase.Dive) return outside ? "FOLLOW THE MARKER. HOLD [LMB] CLOSE TO THE LEAK" : pilot ? s.Out ? null : "WE ARE LEAKING. STOP SO YOUR PARTNER CAN GO OUT" : s.Water > 80 ? "NEARLY FULL! HOLD [Q] TO PUMP, THEN GO OUT AND WELD" : "LEAK! HOLD [G], SWIM OUT AND WELD IT";
            if (s.Water > 25) return pilot ? null : outside ? null : "HOLD [Q] TO PUMP THE WATER OUT"; if (s.Air < 15) return "THE BALL IS RUNNING OUT OF AIR. HURRY"; return null;
        }

        /// <summary>The keys that do something for you right now.</summary>
        public static string Keys(SimState s, WorldGen w, Role r)
        {
            if (r == Role.Pilot) return "[WASD] DRIVE   [SHIFT/CTRL] UP/DOWN   [F] LAMP   [SPACE] SHOCK" + (s.Out ? "   [R] REEL IN" : "");
            return s.Out ? "[WASD] SWIM  [SHIFT/CTRL] UP/DOWN  [LMB] WELD  [F] TORCH  [E] GRAB / GO IN" : "[G] HATCH   [Q] PUMP   [E] TOOL   [F] CABIN LIGHT   [RMB] LEAN CLOSER";
        }
    }
}
