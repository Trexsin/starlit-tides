// Harbour: lasting upgrades bought with pearls between runs (HarbourView is the screen).
//
// Levels are stored in PlayerPrefs ("ST_Harbour_<id>"). Apply() runs at the end
// of every RunModifiers.Reset, before cards and the route add theirs, so the
// upgrades hold for the whole run (not on a Daily Voyage). Keepsake is applied by RouteChoice when a
// run starts (it needs the run's cards to be cleared first).

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class Harbour
    {
        public sealed class Upgrade
        {
            public string id;
            public string name;
            public string glyph;
            public int[] costs;
            /// <summary>What the upgrade does at a level (level 0 = not bought).</summary>
            public Func<int, string> describe;
            public Action<int> apply;
            public int MaxLevel { get { return costs.Length; } }
        }

        public const string KeepsakeId = "keepsake";

        public static readonly Upgrade[] All =
        {
            new Upgrade
            {
                id = "deep_lantern", name = "Deeper Lantern", glyph = "O", costs = new[] { 4, 8, 14 },
                describe = l => "The lantern holds " + (10 * l) + "% more light",
                apply = l => RunModifiers.MaxLightAdd += 0.1f * l,
            },
            new Upgrade
            {
                id = "slow_wick", name = "Slow Wick", glyph = "~", costs = new[] { 4, 8, 14 },
                describe = l => "Light fades " + (6 * l) + "% slower",
                apply = l => RunModifiers.DrainMul *= 1f - 0.06f * l,
            },
            new Upgrade
            {
                id = "keen_eye", name = "Keen Eye", glyph = "*", costs = new[] { 3, 6, 10 },
                describe = l => (10 * l) + "% more XP from orbs",
                apply = l => RunModifiers.XpMul *= 1f + 0.1f * l,
            },
            new Upgrade
            {
                id = KeepsakeId, name = "Keepsake", glyph = "+", costs = new[] { 12 },
                describe = l => l > 0 ? "Every run starts with a random blessing" : "Start every run with a random blessing",
                apply = l => { },
            },
            new Upgrade
            {
                id = "pearl_diver", name = "Pearl Diver", glyph = "@", costs = new[] { 6, 12 },
                describe = l => (25 * l) + "% more pearls",
                apply = l => RunModifiers.PearlMul *= 1f + 0.25f * l,
            },
        };

        public static int Level(Upgrade u) { return PlayerPrefs.GetInt("ST_Harbour_" + u.id, 0); }

        public static int Level(string id)
        {
            foreach (Upgrade u in All) if (u.id == id) return Level(u);
            return 0;
        }

        /// <summary>The price of the next level, or -1 when maxed.</summary>
        public static int NextCost(Upgrade u)
        {
            int l = Level(u);
            return l < u.MaxLevel ? u.costs[l] : -1;
        }

        public static bool Buy(Upgrade u)
        {
            int cost = NextCost(u);
            if (cost < 0 || !Pearls.Spend(cost)) return false;
            PlayerPrefs.SetInt("ST_Harbour_" + u.id, Level(u) + 1);
            PlayerPrefs.Save();
            return true;
        }

        public static void Apply()
        {
            if (DailyVoyage.IsDailyRun) return;   // daily runs are comparable
            foreach (Upgrade u in All)
            {
                int l = Level(u);
                if (l > 0 && u.apply != null) u.apply(l);
            }
        }
    }
}
