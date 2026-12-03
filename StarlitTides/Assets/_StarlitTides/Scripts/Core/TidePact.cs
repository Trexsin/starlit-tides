// TidePact: optional vows sworn in the harbour before a run. Each vow makes the
// sea harder and adds 25% score and 25% pearls; the number of vows is the pact
// level sent to the leaderboard.
//
// Vows are saved in PlayerPrefs ("ST_Pact_<id>") and stay on until turned off.
// Apply() runs inside RunModifiers.Reset; the level is locked when a run starts.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class TidePact
    {
        public sealed class Vow
        {
            public string id;
            public string name;
            public string line;
            public Action apply;
        }

        public const float RewardPerVow = 0.25f;

        public static readonly Vow[] All =
        {
            new Vow { id = "hungry_sea", name = "Hungry Sea", line = "Creatures strike in bigger packs", apply = () => RunModifiers.StrikersAdd += 1 },
            new Vow { id = "thin_wick", name = "Thin Wick", line = "Light fades 25% faster", apply = () => RunModifiers.DrainMul *= 1.25f },
            new Vow { id = "short_warning", name = "Short Warning", line = "30% less warning before attacks", apply = () => RunModifiers.TelegraphMul *= 0.7f },
        };

        /// <summary>The pact level of the run under way (0-3).</summary>
        public static int RunLevel { get; private set; }

        public static bool IsOn(Vow v) { return PlayerPrefs.GetInt("ST_Pact_" + v.id, 0) == 1; }

        public static void Toggle(Vow v)
        {
            PlayerPrefs.SetInt("ST_Pact_" + v.id, IsOn(v) ? 0 : 1);
            PlayerPrefs.Save();
        }

        /// <summary>How many vows are on right now.</summary>
        public static int Level
        {
            get { int n = 0; foreach (Vow v in All) if (IsOn(v)) n++; return n; }
        }

        public static void BeginRun() { RunLevel = Level; }

        public static void Apply()
        {
            foreach (Vow v in All) if (IsOn(v) && v.apply != null) v.apply();
            float reward = 1f + RewardPerVow * RunLevel;
            RunModifiers.ScoreMul *= reward;
            RunModifiers.PearlMul *= reward;
        }
    }
}
