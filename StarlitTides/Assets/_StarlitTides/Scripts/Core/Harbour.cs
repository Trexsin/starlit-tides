// Harbour: lasting upgrades bought with pearls between runs (HarbourView is the screen).
//
// Three wings, each a different way to get further:
//
//   Lantern   keep the light: more light, slower fade, softer hits
//   Sails     ride the tide: dash, abilities, warning time, XP
//   Fortune   chart your fate: pearls, luck, keepsakes, extra routes
//
// Upgrades sit in four tiers. A tier opens once enough pearls are invested in
// the harbour as a whole (Invested, the sum of everything bought), so early
// pearls always have something cheap to go to and later tiers become goals.
// Each wing ends in one capstone that changes how a run plays rather than
// adding raw numbers. Prices are steep on purpose (about 2200 pearls in all,
// many dozens of runs): each upgrade should feel earned. Bonuses stay modest:
// a maxed harbour is roughly a vow and a half of help, so skill still decides
// the run and the Tide Pact has room to push back.
//
// Levels are stored in PlayerPrefs ("ST_Harbour_<id>"), so the ids of the
// first five upgrades are kept. Refund gives every pearl back (no penalty):
// trying another build should be free. Apply() runs at the end of every
// RunModifiers.Reset, before cards and the route add theirs (not on a Daily
// Voyage). Keepsake, Fortune's Favour, Head Start and Wayfinder are read by
// RouteChoice.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class Harbour
    {
        public enum Wing { Lantern, Sails, Fortune }

        public sealed class Upgrade
        {
            public string id;
            public string name;
            public Wing wing;
            /// <summary>1-4; tier 4 is the wing's capstone.</summary>
            public int tier;
            public int[] costs;
            /// <summary>What the upgrade does at a level (level 0 = not bought).</summary>
            public Func<int, string> describe;
            public Action<int> apply;
            public int MaxLevel { get { return costs.Length; } }
        }

        public const string KeepsakeId = "keepsake";
        public const string FavourId = "fortunes_favour";
        public const string HeadStartId = "head_start";
        public const string WayfinderId = "wayfinder";

        /// <summary>Pearls invested before each tier opens (index = tier - 1).</summary>
        public static readonly int[] TierGate = { 0, 75, 300, 750 };

        /// <summary>The harbour's name at each tier, shown as its rank.</summary>
        public static readonly string[] RankNames = { "Driftwood Dock", "Lantern Pier", "Moonlit Quay", "Starlit Harbour" };

        public static readonly string[] WingNames = { "Lantern", "Sails", "Fortune" };
        public static readonly string[] WingLines = { "Keep the light burning", "Ride the tide faster", "Chart your own fate" };

        static string Pct(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        public static readonly Upgrade[] All =
        {
            // ---------------------------------------------------------- Lantern
            new Upgrade
            {
                id = "deep_lantern", name = "Deeper Lantern", wing = Wing.Lantern, tier = 1, costs = new[] { 8, 15, 25, 40, 60 },
                describe = l => "Lantern holds " + Pct(0.06f * l) + " more light",
                apply = l => RunModifiers.MaxLightAdd += 0.06f * l,
            },
            new Upgrade
            {
                id = "slow_wick", name = "Slow Wick", wing = Wing.Lantern, tier = 1, costs = new[] { 8, 15, 25, 40, 60 },
                describe = l => "Light fades " + Pct(0.03f * l) + " slower",
                apply = l => RunModifiers.DrainMul *= 1f - 0.03f * l,
            },
            new Upgrade
            {
                id = "ember_catch", name = "Ember Catch", wing = Wing.Lantern, tier = 2, costs = new[] { 20, 35, 55 },
                describe = l => "Orbs give " + Pct(0.04f * l) + " more light",
                apply = l => RunModifiers.OrbLightMul *= 1f + 0.04f * l,
            },
            new Upgrade
            {
                id = "tempered_glass", name = "Tempered Glass", wing = Wing.Lantern, tier = 3, costs = new[] { 30, 50, 80 },
                describe = l => "Hits cost " + Pct(0.06f * l) + " less light",
                apply = l => RunModifiers.DamageTakenMul *= 1f - 0.06f * l,
            },
            new Upgrade
            {
                id = "lighthouse_keeper", name = "Lighthouse Keeper", wing = Wing.Lantern, tier = 4, costs = new[] { 200 },
                describe = l => "Every new zone refills twice the light",
                apply = l => RunModifiers.ZoneRefillAdd += 0.15f,
            },

            // ---------------------------------------------------------- Sails
            new Upgrade
            {
                id = "keen_eye", name = "Keen Eye", wing = Wing.Sails, tier = 1, costs = new[] { 6, 12, 22, 35 },
                describe = l => Pct(0.08f * l) + " more XP",
                apply = l => RunModifiers.XpMul *= 1f + 0.08f * l,
            },
            new Upgrade
            {
                id = "swift_tack", name = "Swift Tack", wing = Wing.Sails, tier = 1, costs = new[] { 10, 18, 30, 45 },
                describe = l => "Dash recharges " + Pct(0.05f * l) + " faster",
                apply = l => RunModifiers.DashCooldownMul *= 1f - 0.05f * l,
            },
            new Upgrade
            {
                id = "ghost_hull", name = "Ghost Hull", wing = Wing.Sails, tier = 2, costs = new[] { 20, 35, 55 },
                describe = l => "Dashing shields you " + (0.04f * l).ToString("0.00") + " s longer",
                apply = l => RunModifiers.DashInvulnAdd += 0.04f * l,
            },
            new Upgrade
            {
                id = "quick_hands", name = "Quick Hands", wing = Wing.Sails, tier = 3, costs = new[] { 30, 50, 80 },
                describe = l => "Abilities recharge " + Pct(0.05f * l) + " faster",
                apply = l => RunModifiers.AbilityHaste *= 1f + 0.05f * l,
            },
            new Upgrade
            {
                id = "weather_eye", name = "Weather Eye", wing = Wing.Sails, tier = 3, costs = new[] { 30, 50, 80 },
                describe = l => Pct(0.06f * l) + " more warning before attacks",
                apply = l => RunModifiers.TelegraphMul *= 1f + 0.06f * l,
            },
            new Upgrade
            {
                id = HeadStartId, name = "Head Start", wing = Wing.Sails, tier = 4, costs = new[] { 220 },
                describe = l => "Every run begins with a free card pick",
                apply = l => { },
            },

            // ---------------------------------------------------------- Fortune
            new Upgrade
            {
                id = "pearl_diver", name = "Pearl Diver", wing = Wing.Fortune, tier = 1, costs = new[] { 12, 22, 35, 55 },
                describe = l => Pct(0.1f * l) + " more pearls",
                apply = l => RunModifiers.PearlMul *= 1f + 0.1f * l,
            },
            new Upgrade
            {
                id = "lodestone", name = "Lodestone", wing = Wing.Fortune, tier = 1, costs = new[] { 8, 15, 25 },
                describe = l => "Orbs drift to you from " + (0.5f * l).ToString("0.0") + " m",
                apply = l => RunModifiers.MagnetRadius = Mathf.Max(RunModifiers.MagnetRadius, 0.5f * l),
            },
            new Upgrade
            {
                id = KeepsakeId, name = "Keepsake", wing = Wing.Fortune, tier = 2, costs = new[] { 45 },
                describe = l => "Every run starts with a random blessing",
                apply = l => { },
            },
            new Upgrade
            {
                id = WayfinderId, name = "Wayfinder", wing = Wing.Fortune, tier = 2, costs = new[] { 40 },
                describe = l => "Route choices offer a third course",
                apply = l => { },
            },
            new Upgrade
            {
                id = "lucky_star", name = "Lucky Star", wing = Wing.Fortune, tier = 3, costs = new[] { 30, 50, 80 },
                describe = l => "Rare cards " + Pct(0.08f * l) + " more likely",
                apply = l => RunModifiers.Luck += 0.08f * l,
            },
            new Upgrade
            {
                id = FavourId, name = "Fortune's Favour", wing = Wing.Fortune, tier = 4, costs = new[] { 200 },
                describe = l => "Choose your keepsake from three blessings",
                apply = l => { },
            },
        };

        static string Key(Upgrade u) { return "ST_Harbour_" + u.id; }

        /// <summary>Bump to give every player a fresh harbour (pearls, upgrades, Captain's Log) once.</summary>
        const int SaveVersion = 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Migrate()
        {
            if (PlayerPrefs.GetInt("ST_HarbourVersion", 1) >= SaveVersion) return;
            // The harbour was rebuilt: everyone starts it fresh. Vows, scores and settings are kept.
            PlayerPrefs.DeleteKey("ST_Pearls");
            foreach (Upgrade u in All) PlayerPrefs.DeleteKey(Key(u));
            foreach (VoyageLog.Goal g in VoyageLog.All)
            {
                PlayerPrefs.DeleteKey("ST_LogDone_" + g.id);
                PlayerPrefs.DeleteKey("ST_Log_" + g.stat);
            }
            PlayerPrefs.SetInt("ST_HarbourVersion", SaveVersion);
            PlayerPrefs.Save();
        }

        public static int Level(Upgrade u) { return Mathf.Min(PlayerPrefs.GetInt(Key(u), 0), u.MaxLevel); }

        public static int Level(string id)
        {
            if (DailyVoyage.IsDailyRun) return 0;   // daily runs are comparable
            foreach (Upgrade u in All) if (u.id == id) return Level(u);
            return 0;
        }

        public static bool Owns(string id) { return Level(id) > 0; }

        /// <summary>Pearls spent on an upgrade so far.</summary>
        public static int Spent(Upgrade u)
        {
            int l = Level(u), sum = 0;
            for (int i = 0; i < l; i++) sum += u.costs[i];
            return sum;
        }

        /// <summary>Pearls invested in the whole harbour (opens tiers).</summary>
        public static int Invested
        {
            get { int sum = 0; foreach (Upgrade u in All) sum += Spent(u); return sum; }
        }

        /// <summary>The price of everything in the harbour.</summary>
        public static int TotalCost
        {
            get { int sum = 0; foreach (Upgrade u in All) foreach (int c in u.costs) sum += c; return sum; }
        }

        /// <summary>The highest open tier (1-4).</summary>
        public static int Rank
        {
            get
            {
                int invested = Invested, rank = 1;
                for (int t = 1; t < TierGate.Length; t++) if (invested >= TierGate[t]) rank = t + 1;
                return rank;
            }
        }

        public static bool IsOpen(Upgrade u) { return Invested >= TierGate[Mathf.Clamp(u.tier - 1, 0, TierGate.Length - 1)]; }

        /// <summary>The price of the next level, or -1 when maxed.</summary>
        public static int NextCost(Upgrade u)
        {
            int l = Level(u);
            return l < u.MaxLevel ? u.costs[l] : -1;
        }

        public static bool CanBuy(Upgrade u)
        {
            int cost = NextCost(u);
            return cost > 0 && IsOpen(u) && Pearls.Total >= cost;
        }

        /// <summary>How many upgrades could be bought right now.</summary>
        public static int Affordable
        {
            get { int n = 0; foreach (Upgrade u in All) if (CanBuy(u)) n++; return n; }
        }

        public static bool Buy(Upgrade u)
        {
            if (!IsOpen(u)) return false;
            int cost = NextCost(u);
            if (cost < 0 || !Pearls.Spend(cost)) return false;
            PlayerPrefs.SetInt(Key(u), Level(u) + 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Takes every upgrade back and returns all the pearls. Returns how many.</summary>
        public static int RefundAll()
        {
            int back = Invested;
            foreach (Upgrade u in All) PlayerPrefs.DeleteKey(Key(u));
            if (back > 0) Pearls.Refund(back);
            PlayerPrefs.Save();
            return back;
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
