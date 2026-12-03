// DailyVoyage: one seeded voyage per day, the same for every player.
//
// When it is switched on in the harbour, GameManager.StartRun seeds the run's
// random streams (GameRandom) with today's UTC date as yyyymmdd, so spawns,
// encounters, power-ups, card offers and routes repeat for everyone. Harbour
// upgrades are left out so the runs are comparable; the Tide Pact still counts.
// The seed is sent with the score and the daily board is filtered by it.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class DailyVoyage
    {
        const string Key = "ST_Daily";

        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(Key, 0) == 1; }
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Today's seed: the UTC date as yyyymmdd.</summary>
        public static int TodaySeed
        {
            get { DateTime d = DateTime.UtcNow; return d.Year * 10000 + d.Month * 100 + d.Day; }
        }

        /// <summary>The seed of the run under way, or 0 for a normal run.</summary>
        public static int RunSeed { get; private set; }

        public static bool IsDailyRun { get { return RunSeed != 0; } }

        /// <summary>"2026-12-04" style.</summary>
        public static string Label(int seed)
        {
            return (seed / 10000) + "-" + (seed / 100 % 100).ToString("00") + "-" + (seed % 100).ToString("00");
        }

        /// <summary>Called by GameManager.StartRun before GameRandom.BeginRun.</summary>
        public static void BeginRun()
        {
            RunSeed = Enabled ? TodaySeed : 0;
            if (RunSeed != 0) GameRandom.NextRunSeed = RunSeed;
        }
    }
}
