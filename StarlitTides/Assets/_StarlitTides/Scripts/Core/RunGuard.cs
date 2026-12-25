// RunGuard: decides whether a run counts.
//
//   Practice   a testing shortcut was used in this run (PlaytestKeys, diagnostics,
//              zone jumps). The run plays on, but sets no records and can't be posted.
//   Tampered   the game's memory or clock was changed (Guarded.cs, Tick below). Until
//              the game is restarted: no pearls, no records, no posting.
//
// What was changed goes along with the run's report (RunReporter). The server's ban bot
// decides what comes of it (leaderboard-api/lib/ban-rules.js).
//
// This keeps honest players honest. The leaderboard doesn't trust it: the server has
// its own clock and its own limits (leaderboard-api/lib).

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class RunGuard
    {
        public static bool Tampered { get; private set; }
        public static bool Practice { get; private set; }
        /// <summary>True if the run may set records and go on the leaderboard.</summary>
        public static bool Counts { get { return !Tampered && !Practice; } }

        /// <summary>What was changed, in the ban bot's words, or "" (the names are in ban-rules.js).</summary>
        public static string Sign { get; private set; } = "";
        /// <summary>A random ID, so one incident reported with several runs counts once.</summary>
        public static string Incident { get; private set; } = "";
        public const string Memory = "memory", TimeScale = "timescale", Clock = "clock", EditedSave = "save";

        // Speed hacks make the engine's clock run fast. The system's date isn't sped up with it.
        // (Not Time.unscaledDeltaTime: FramePacer sets that one itself.)
        const double Window = 10.0;       // seconds per check
        const int FastWindows = 3;        // in a row: one can be the computer's date being set
        static double engineStart;
        static DateTime dateStart;
        static int fast;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Tampered = false; Practice = false; Sign = Incident = ""; }

        /// <summary>Called by GameManager.StartRun.</summary>
        public static void BeginRun()
        {
            Practice = false;
            fast = 0;
            StartWindow();
        }

        /// <summary>Called by GameManager every frame of play.</summary>
        public static void Tick()
        {
            // The game only ever slows time down. (Editor test runs may fast-forward.)
            if (Time.timeScale > 1.01f && !Application.isEditor) MarkTampered(TimeScale, "time runs too fast");

            double engine = Time.realtimeSinceStartupAsDouble - engineStart;
            if (engine < Window) return;
            double date = (DateTime.UtcNow - dateStart).TotalSeconds;
            fast = engine > date * 1.25 + 0.5 ? fast + 1 : 0;
            if (fast >= FastWindows) MarkTampered(Clock, "the clock runs too fast");
            StartWindow();
        }

        static void StartWindow()
        {
            engineStart = Time.realtimeSinceStartupAsDouble;
            dateStart = DateTime.UtcNow;
        }

        public static void MarkPractice() { Practice = true; }

        public static void MarkTampered(string sign, string why)
        {
            if (Tampered) return;
            Tampered = true;
            Note(sign);
            Debug.LogWarning("[Starlit Tides] This session doesn't count: " + why + ".");
        }

        /// <summary>The save was edited outside the game. It has been refused, so the new one still counts.</summary>
        public static void NoteEditedSave() { Note(EditedSave); }

        static void Note(string sign)
        {
            Sign = sign;
            Incident = Guid.NewGuid().ToString("N");
        }
    }
}
