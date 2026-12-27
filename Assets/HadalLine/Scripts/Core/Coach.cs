using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// Says in plain words what each player should be doing right now. Every rule of the game has a line here,
    /// so nobody has to read a manual first. The HUD, the consoles and the menus all use it.
    /// </summary>
    public static class Coach
    {
        public static string Job(SiteKind k) => k switch { SiteKind.Specimen => "PHOTOGRAPH THE CREATURE", SiteKind.Core => "DRILL THE VENT", SiteKind.Relay => "RESTART THE OLD STATION", SiteKind.BlackBox => "BRING BACK THE BLACK BOX", _ => "GO DEEPER" };
        public static string Name(Foe f) => f switch { Foe.Shark => "SHARK", Foe.Suit => "THE SUIT", Foe.Lamprey => "LAMPREYS", Foe.Squid => "SQUID", Foe.Listener => "LISTENER", Foe.Crab => "CRAB", Foe.Angler => "ANGLER", Foe.Passenger => "PASSENGER", Foe.Hands => "HANDS", _ => "YOUR OWN MIND" };

        /// <summary>Where something is, in the pilot's terms.</summary>
        public static string Side(SimState s, Vector3 at) { float a = Mathf.DeltaAngle(s.Yaw, Sim.Bearing(s.Pos, at)); return Mathf.Abs(a) < 40 ? "AHEAD" : Mathf.Abs(a) > 140 ? "BEHIND" : a > 0 ? "RIGHT" : "LEFT"; }

        /// <summary>The headline: which job, or what part of the dive.</summary>
        public static string Title(SimState s, WorldGen w)
        {
            switch (s.Phase)
            {
                case Phase.Lobby: return "ON THE CRANE"; case Phase.Descent: return s.Biome == 0 && s.PhaseTime < Sim.WinchTime ? "GOING DOWN" : "SINKING TO " + w.B.Name; case Phase.Bottom: return "THE BOTTOM";
                default: int j = w.Current(s); return j < 0 ? "" : w.Sites[j].Kind == SiteKind.Drop ? "THE WAY DOWN IS OPEN" : $"JOB {s.DoneCount + 1} OF {SimState.JobsPerBiome}: {Job(w.Sites[j].Kind)}";
            }
        }

        /// <summary>The next step, for one seat.</summary>
        public static string Step(SimState s, WorldGen w, Role r, bool solo)
        {
            bool pilot = r == Role.Pilot; var me = s.Of(r); var mate = s.C[1 - (int)r];
            if (s.Phase == Phase.Lobby) { bool ok = (s.Ready >> (int)r & 1) == 1; return !solo && !s.Partner ? "WAITING FOR A PARTNER TO CLIMB IN" : ok ? "WAITING FOR YOUR PARTNER" : "PRESS [R] WHEN YOU ARE READY"; }
            if (s.Phase == Phase.Descent) return s.Biome == 0 ? "TRY YOUR CONTROLS ON THE WAY" : "CATCH YOUR BREATH. WIND THE MUSIC BOX [X]"; if (s.Phase == Phase.Bottom) return "LOOK DOWN"; int j = w.Current(s); if (j < 0) return ""; var k = w.Sites[j].Kind;
            if (me.Out) return k == SiteKind.BlackBox && s.AtSite && s.LeakTotal == 0 ? "SWIM TO THE ORANGE BOX AND PRESS [E]" : s.LeakTotal > 0 ? "WELD THE CRACK, THEN GO BACK INSIDE" : "GO BACK TO THE HATCH AND PRESS [E]";
            if (mate.Out) return solo ? "YOUR DIVER IS OUTSIDE. [TAB] TO SWIM" : pilot ? "HOLD STILL. [R] REELS YOUR PARTNER IN" : "KEEP WATCH. [R] REELS YOUR PARTNER IN";
            if (!s.AtSite) return pilot ? k == SiteKind.Drop ? "FOLLOW THE ARROW TO THE HOLE" : s.Biome == 0 ? "FOLLOW THE ARROW. STEER ROUND THE JELLYFISH" : s.Biome == 1 ? "FOLLOW THE ARROW. KEEP OFF THE STEAM" : "FOLLOW THE ARROW" : s.SonarLive ? "HOLD [W] FOR SPEED. WATCH THE SONAR" : "HOLD [W] FOR SPEED. SWAP FUSES IF YOU NEED SONAR";
            switch (k)
            {
                case SiteKind.Drop: return solo ? "HOLD [E] TO GO DOWN" : "BOTH HOLD [E] TO GO DOWN";
                case SiteKind.Specimen: return pilot ? s.InFrame ? "KEEP IT IN THE MIDDLE OF YOUR WINDOW" : "TURN UNTIL IT IS IN YOUR WINDOW" : s.InFrame ? "HOLD [E] TO EXPOSE THE PHOTO" : "THE PILOT HAS TO FACE IT FIRST";
                case SiteKind.Core: return s.Jam > 0 ? "DRILL JAMMED. WAIT" : s.Vel.magnitude > 1.6f ? pilot ? "STOP HERE" : "THE PILOT HAS TO STOP FIRST" : solo ? s.Heat > .78f ? "TOO HOT! LET GO!" : "HOLD [E] TO DRILL. LET GO WHEN IT GETS HOT" : pilot ? "HOLD [E] TO COOL THE DRILL WHEN IT GETS HOT" : s.Heat > .78f ? "TOO HOT! LET GO!" : "HOLD [E] TO DRILL";
                case SiteKind.Relay: return me.CodeOk ? $"YOUR HALF IS DONE. PARTNER TYPES {w.Code[1 - (int)r]}" : $"PARTNER TYPES {w.Code[1 - (int)r]}. ASK FOR YOURS, USE THE NUMBER KEYS";
                default: return "HOLD [G] TO SWIM OUT AND GET IT. EITHER OF YOU";
            }
        }

        /// <summary>What is going wrong and how to survive it. Null when all is well. The most urgent thing wins.</summary>
        public static string Alert(SimState s, WorldGen w, Role r, bool solo)
        {
            if (s.Phase != Phase.Dive) return null; bool pilot = r == Role.Pilot; int i = (int)r; var me = s.C[i]; var mate = s.C[1 - i]; bool outside = me.Out;
            if (me.Panic > 0) return solo ? "YOU ARE PANICKING. BREATHE" : "YOU ARE PANICKING! ONLY A SLAP HELPS"; if (mate.Panic > 0 && !solo && !outside && !mate.Out) return "YOUR PARTNER PANICS! TURN ROUND AND SLAP THEM!";
            if (outside && !me.Awake) return "NO AIR. ONLY YOUR PARTNER CAN SAVE YOU";
            if (mate.Out && mate.Caught) return outside ? "SWIM TO YOUR PARTNER. HOLD [LMB] TO CUT THEM FREE!" : solo ? "YOUR DIVER IS CAUGHT. [TAB] AND HOLD [E]" : "YOUR PARTNER IS CAUGHT! HOLD [G], SWIM OUT, CUT THEM FREE!";
            if (me.Caught) return "YOU ARE CAUGHT! " + (solo ? "HOLD [E] TO STRUGGLE FREE" : "CALL YOUR PARTNER. [E] TO STRUGGLE"); if (mate.Out && !mate.Awake) return outside ? "PARTNER OUT COLD! GET INSIDE AND HOLD [R]!" : "YOUR PARTNER IS OUT COLD! HOLD [R] TO REEL THEM IN!";
            if (s.Load > SimState.SafeLoad && !outside) return $"OVERLOAD! ALL OUT IN {Mathf.CeilToInt(Sim.OverloadTime - s.Overload)}. {Box(pilot)}, PULL ONE!";
            string f = FoeLine(s, pilot, i, outside, mate.Out, solo); if (f != null) return f;
            if (outside && me.Air < 30) return "LOW AIR! GO BACK TO THE HATCH"; if (!outside && mate.Out && mate.Air < 25) return "PARTNER LOW ON AIR. HOLD [R] TO REEL THEM IN";
            if (s.Snag > 0) return outside ? "FOLLOW THE MARKER. HOLD [LMB] TO CUT THE NET" : mate.Out ? null : "STUCK IN A NET! ONE OF YOU: HOLD [G] AND CUT IT";
            if (!outside && s.Load == 0) return $"EVERY FUSE IS OUT! {Box(pilot)}: PUT TWO BACK"; if (!outside && !s.HasFuse(Fuse.Drive)) return $"NO DRIVE FUSE, WE CANNOT MOVE. {Box(pilot)}";
            if (s.LeakTotal > 0) return outside ? "FOLLOW THE MARKER. HOLD [LMB] CLOSE TO THE LEAK" : s.Water > 75 ? "NEARLY FULL! BOTH HOLD [Q] TO PUMP" : mate.Out ? "HOLD [Q] TO PUMP WHILE THEY WELD" : "LEAK! ONE OF YOU: HOLD [G], SWIM OUT, WELD IT";
            if (s.Water > 22) return outside ? null : "HOLD [Q] TO PUMP THE WATER OUT"; if (me.Sanity < 40 && !outside) return s.Tune > 0 ? "LISTEN TO IT. BREATHE" : mate.Out ? "YOU ARE LOSING IT. WIND THE MUSIC BOX [X]" : "YOU ARE LOSING IT. HOLD [X], OR LOOK AT PARTNER"; if (s.WindHeat > .8f && !pilot) return "THE MOTOR IS TOO HOT! LET GO OF [W]"; if (s.Air < 15) return "THE BALL IS RUNNING OUT OF AIR. HURRY"; return null;
        }

        /// <summary>The fuse box hangs between the seats, so it is on a different hand for each of them.</summary>
        static string Box(bool pilot) => pilot ? "TURN LEFT" : "TURN RIGHT";

        static string FoeLine(SimState s, bool pilot, int i, bool outside, bool mateOut, bool solo)
        {
            bool press = s.Mode == Mode.Press; if (s.Foe == Foe.None || s.Mode == Mode.Leave) return null;
            switch (s.Foe)
            {
                case Foe.Shark:
                    if (press)
                    {
                        int m = Mathf.RoundToInt(s.FoeRange); bool near = m < Sim.ShockRange; if (outside) return $"SHARK {m} M! GET BEHIND THE BALL!"; if (!s.HasFuse(Fuse.Shock)) return $"SHARK! WE NEED THE SHOCK FUSE! {Box(pilot)}!"; if (!pilot && !s.SonarLive) return "SHARK COMING! NO SONAR! TURN RIGHT, SONAR FUSE IN!";
                        if (pilot) return solo ? near ? $"SHARK {m} M - NOW! [SPACE]!" : $"SHARK {m} M - WAIT..." : "SHARK COMING! PARTNER SEES HOW FAR. [SPACE] UNDER 20 M!"; return near ? $"SHARK {m} M - TELL THE PILOT: NOW!" : $"SHARK {m} M - WAIT...";
                    }
                    return outside ? "SHARK! GET BACK INSIDE!" : mateOut ? "SHARK! REEL YOUR PARTNER IN: HOLD [R]" : !s.HasFuse(Fuse.Shock) ? $"SHARK CIRCLING. {Box(pilot)}: SHOCK FUSE IN" : !s.HasFuse(Fuse.Sonar) ? $"SHARK CIRCLING. {Box(pilot)}: SONAR FUSE IN" : pilot ? "SHARK CIRCLING. READY TO SHOCK [SPACE]" : "SHARK CIRCLING. CALL OUT ITS DISTANCE";
                case Foe.Suit:
                    if (s.Mode == Mode.Grip) return s.FoeN == i ? "IT HAS YOU! HOLD [LMB] AND BURN IT!" : outside ? "IT HAS YOUR PARTNER! BURN IT!" : "IT HAS YOUR PARTNER! HOLD [R]!"; if (press) return outside ? "IT IS AT THE HATCH!" : pilot ? "IT IS OPENING THE HATCH! DRIVE OR SPIN! PARTNER HOLDS [G]!" : "IT IS OPENING THE HATCH! HOLD [G] TO KEEP IT SHUT!";
                    if (outside) return s.FoeLit ? "KEEP YOUR TORCH ON IT" : "SOMETHING WALKS TOWARDS YOU. SHINE YOUR TORCH ON IT!"; if (s.FoeLit) return "IT CANNOT MOVE IN THE LIGHT. KEEP IT THERE"; string at = Side(s, s.FoePos); return pilot ? $"SOMETHING WALKS UP FROM {(at == "LEFT" || at == "RIGHT" ? "THE " + at : at)}. TURN YOUR LAMP ON IT!" : $"SOMETHING IS WALKING TO US - {at}. {(at == "BEHIND" ? "[SPACE] FLARE!" : "TELL THE PILOT")}";
                case Foe.Lamprey: if (!press) return "SOMETHING IS SWIMMING AT THE WINDOWS"; return outside ? "THEY ARE ON THE GLASS!" : (s.FoeN >> (i * 6) & 0x3F) != 0 ? "LAMPREYS! LOOK AT EACH MOUTH AND PUNCH IT [LMB]!" : "YOUR WINDOW IS CLEAR. HURRY YOUR PARTNER UP";
                case Foe.Squid:
                {
                    string head = s.Mode == Mode.Grip ? "THE SQUID HAS US! " : press ? "IT IS LOOKING IN! " : "GIANT SQUID! "; if (outside ? s.C[i].TorchLit : pilot ? s.LampLit : s.CabinLit) return head + "[F] LIGHTS OFF!";
                    if (s.AnyLight) return head + "TELL YOUR PARTNER: LIGHTS OFF!"; return pilot ? head + "STAY DARK. TOUCH NOTHING" : head + "STAY DARK. WAIT";
                }
                case Foe.Listener: if (!press) return "IT IS BLIND, BUT IT HEARS. GET READY TO BE QUIET"; return s.FlareLit ? "IT HEARS THE FLARE. STAY QUIET" : s.FoeLit ? "IT HEARS YOU! STOP EVERYTHING! DO NOT TALK!" : pilot || outside || s.FlareCd > 0 ? "QUIET. TOUCH NOTHING. DO NOT TALK" : s.Tune > 0 ? "THE MUSIC BOX! IT HEARS IT! STAY STILL" : "QUIET. OR [SPACE] FLARE TO DRAW IT AWAY";
                case Foe.Crab: return !press ? "SOMETHING HEAVY LANDS ON THE ROOF" : outside ? "IT IS ON THE BALL! KEEP AWAY FROM IT!" : !s.HasFuse(Fuse.Shock) ? $"CRAB! {Box(pilot)}: SHOCK FUSE IN!" : pilot ? "CRAB! SHOCK IT [SPACE] AGAIN AND AGAIN!" : "CRAB! HOLD [W] TO CHARGE THE SHOCK FASTER!";
                case Foe.Angler: if (outside) return "THAT LIGHT IS NOT YOUR FRIEND"; if (press) return pilot ? "THAT IS NOT OUR GOAL! TURN AWAY FROM THE LIGHT!" : "IT IS CLOSE! TELL THE PILOT: DRIVE AWAY!"; if (!pilot && !s.SonarLive) return "IS THAT LIGHT REAL? TURN RIGHT, SONAR FUSE IN"; return pilot && !solo ? "THE ARROW FLICKERS. ASK YOUR PARTNER WHAT IS AHEAD" : "THE ARROW IS LYING! A LURE - " + Side(s, s.FoePos) + ". DRIVE AWAY!";
                case Foe.Passenger: return !press ? "HOW MANY PEOPLE ARE BREATHING?" : solo ? "SOMEONE ELSE IS IN HERE. TURN ROUND AND STARE!" : s.FoeLit ? "KEEP LOOKING AT EACH OTHER" : "SOMEONE ELSE IS IN HERE! BOTH TURN ROUND, LOOK AT EACH OTHER!";
                default: if (!press) return "THE SEA FLOOR IS MOVING"; if (outside) return "BURN THE HANDS UNDER THE BALL! HOLD [LMB]!"; return mateOut ? pilot ? "HOLD [SHIFT] TO PULL UP WHILE THEY BURN!" : "HOLD [W] FOR POWER WHILE THEY BURN!" : "HANDS HOLD US! ONE GOES OUT [G] AND BURNS THEM!";
            }
        }

        /// <summary>The keys that do something for you right now.</summary>
        public static string Keys(SimState s, Role r)
        {
            if (s.Phase == Phase.Lobby) return "[R] READY   [TAB] SWAP SEATS   [V] TALK   [T] TYPE   TURN ROUND TO SEE YOUR PARTNER"; if (s.Of(r).Out) return "[WASD] SWIM  [SHIFT/CTRL] UP/DOWN  [LMB] TORCH TOOL  [F] LIGHT  [E] GRAB / GO IN";
            string all = "  [Q] PUMP  [G] HATCH  [X] MUSIC BOX" + (s.C[1 - (int)r].Out ? "  [R] REEL IN" : ""); return (r == Role.Pilot ? "[WASD] DRIVE  [SHIFT/CTRL] UP/DOWN  [F] LAMP  [SPACE] SHOCK" : "[W] MOTOR  [E] TOOL  [F] LIGHT  [SPACE] FLARE  [RMB] LEAN") + all;
        }
    }
}
