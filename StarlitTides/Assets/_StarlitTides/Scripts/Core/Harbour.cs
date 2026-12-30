// Harbour: lasting upgrades bought with pearls between runs (HarbourView is the screen).
//
// Three wings, each a different way to get further:
//
//   Lantern   keep the light: more light, slower fade, softer hits
//   Sails     ride the tide: dash, abilities, warning time, XP
//   Fortune   chart your fate: pearls, luck, keepsakes, extra routes
//
// Upgrades sit in four tiers and open one by one with the Captain Level
// (Upgrade.opensAt, CaptainLevel), so every run brings the next one closer. Four are
// open from the start, with room for 102 pearls: a low level never keeps anyone from
// investing what the next zones need. Each wing ends in one capstone that changes how a run plays rather than
// adding raw numbers. Pearls are rare (a good run finds two or three, a short
// one often none), so prices are small numbers: about 500 pearls in all, well
// over a hundred runs, and every single pearl matters. Each bonus stays small.
//
// The deep: what opens the voyage is the harbour as a whole. Every zone after
// Lantern Bay needs some pearls invested (ZoneNeeds). Short of that the deep pulls
// at the lantern there: light fades faster and hits cost more, by how much is
// missing (ZonePull). With nothing bought a good run ends in Glow Reef or early in
// Sunset Channel; with a zone's need met it plays at its normal numbers, so skill
// decides the rest. Any upgrade counts, so there is no wrong build. On a
// Daily Voyage nobody's harbour counts, so everyone feels the full pull. DifficultyManager reads DeepDrainMul,
// BoatController DeepHitMul, VoyageHud / GameOverView / HarbourView say it in words.
//
// Levels are stored in the SaveVault ("ST_Harbour_<id>"), so the ids of the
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
            /// <summary>The Captain Level that opens it.</summary>
            public int opensAt;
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

        /// <summary>The Captain Level at which each tier's first upgrade opens (index = tier - 1).</summary>
        public static readonly int[] TierLevel = { 1, 4, 8, 13 };

        /// <summary>The harbour's name at each tier.</summary>
        public static readonly string[] RankNames = { "Driftwood Dock", "Lantern Pier", "Moonlit Quay", "Starlit Harbour" };

        public static readonly string[] WingNames = { "Lantern", "Sails", "Fortune" };
        public static readonly string[] WingLines = { "Keep the light burning", "Ride the tide faster", "Chart your own fate" };

        static string Pct(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        public static readonly Upgrade[] All =
        {
            // ---------------------------------------------------------- Lantern
            new Upgrade
            {
                id = "deep_lantern", name = "Deeper Lantern", wing = Wing.Lantern, tier = 1, opensAt = 1, costs = new[] { 2, 4, 6, 9, 12 },
                describe = l => "Lantern holds " + Pct(0.04f * l) + " more light",
                apply = l => RunModifiers.MaxLightAdd += 0.04f * l,
            },
            new Upgrade
            {
                id = "slow_wick", name = "Slow Wick", wing = Wing.Lantern, tier = 1, opensAt = 1, costs = new[] { 2, 4, 6, 9, 12 },
                describe = l => "Light fades " + Pct(0.02f * l) + " slower",
                apply = l => RunModifiers.DrainMul *= 1f - 0.02f * l,
            },
            new Upgrade
            {
                id = "ember_catch", name = "Ember Catch", wing = Wing.Lantern, tier = 2, opensAt = 4, costs = new[] { 4, 8, 12 },
                describe = l => "Orbs give " + Pct(0.03f * l) + " more light",
                apply = l => RunModifiers.OrbLightMul *= 1f + 0.03f * l,
            },
            new Upgrade
            {
                id = "tempered_glass", name = "Tempered Glass", wing = Wing.Lantern, tier = 3, opensAt = 8, costs = new[] { 6, 10, 15 },
                describe = l => "Hits cost " + Pct(0.04f * l) + " less light",
                apply = l => RunModifiers.DamageTakenMul *= 1f - 0.04f * l,
            },
            new Upgrade
            {
                id = "lighthouse_keeper", name = "Lighthouse Keeper", wing = Wing.Lantern, tier = 4, opensAt = 13, costs = new[] { 45 },
                describe = l => "Every new zone refills half again as much light",
                apply = l => RunModifiers.ZoneRefillAdd += 0.075f,
            },

            // ---------------------------------------------------------- Sails
            new Upgrade
            {
                id = "keen_eye", name = "Keen Eye", wing = Wing.Sails, tier = 1, opensAt = 3, costs = new[] { 2, 4, 6, 9 },
                describe = l => Pct(0.05f * l) + " more XP",
                apply = l => RunModifiers.XpMul *= 1f + 0.05f * l,
            },
            new Upgrade
            {
                id = "swift_tack", name = "Swift Tack", wing = Wing.Sails, tier = 1, opensAt = 1, costs = new[] { 2, 4, 7, 10 },
                describe = l => "Dash recharges " + Pct(0.03f * l) + " faster",
                apply = l => RunModifiers.DashCooldownMul *= 1f - 0.03f * l,
            },
            new Upgrade
            {
                id = "ghost_hull", name = "Ghost Hull", wing = Wing.Sails, tier = 2, opensAt = 6, costs = new[] { 4, 8, 12 },
                describe = l => "Dashing shields you " + (0.025f * l).ToString("0.00") + " s longer",
                apply = l => RunModifiers.DashInvulnAdd += 0.025f * l,
            },
            new Upgrade
            {
                id = "quick_hands", name = "Quick Hands", wing = Wing.Sails, tier = 3, opensAt = 10, costs = new[] { 6, 10, 15 },
                describe = l => "Abilities recharge " + Pct(0.03f * l) + " faster",
                apply = l => RunModifiers.AbilityHaste *= 1f + 0.03f * l,
            },
            new Upgrade
            {
                id = "weather_eye", name = "Weather Eye", wing = Wing.Sails, tier = 3, opensAt = 9, costs = new[] { 6, 10, 15 },
                describe = l => Pct(0.04f * l) + " more warning before attacks",
                apply = l => RunModifiers.TelegraphMul *= 1f + 0.04f * l,
            },
            new Upgrade
            {
                id = HeadStartId, name = "Head Start", wing = Wing.Sails, tier = 4, opensAt = 14, costs = new[] { 50 },
                describe = l => "Every run begins with a free card pick",
                apply = l => { },
            },

            // ---------------------------------------------------------- Fortune
            new Upgrade
            {
                id = "pearl_diver", name = "Pearl Diver", wing = Wing.Fortune, tier = 1, opensAt = 2, costs = new[] { 3, 6, 9, 13 },
                describe = l => Pct(0.06f * l) + " more pearls",
                apply = l => RunModifiers.PearlMul *= 1f + 0.06f * l,
            },
            new Upgrade
            {
                id = "lodestone", name = "Lodestone", wing = Wing.Fortune, tier = 1, opensAt = 1, costs = new[] { 2, 4, 7 },
                describe = l => "Orbs drift to you from " + (0.35f * l).ToString("0.0") + " m",
                apply = l => RunModifiers.MagnetRadius = Mathf.Max(RunModifiers.MagnetRadius, 0.35f * l),
            },
            new Upgrade
            {
                id = KeepsakeId, name = "Keepsake", wing = Wing.Fortune, tier = 2, opensAt = 7, costs = new[] { 15 },
                describe = l => "Every run starts with a random blessing",
                apply = l => { },
            },
            new Upgrade
            {
                id = WayfinderId, name = "Wayfinder", wing = Wing.Fortune, tier = 2, opensAt = 5, costs = new[] { 12 },
                describe = l => "Route choices offer a third course",
                apply = l => { },
            },
            new Upgrade
            {
                id = "lucky_star", name = "Lucky Star", wing = Wing.Fortune, tier = 3, opensAt = 11, costs = new[] { 6, 10, 15 },
                describe = l => "Rare cards " + Pct(0.05f * l) + " more likely",
                apply = l => RunModifiers.Luck += 0.05f * l,
            },
            new Upgrade
            {
                id = FavourId, name = "Fortune's Favour", wing = Wing.Fortune, tier = 4, opensAt = 15, costs = new[] { 45 },
                describe = l => "Choose your keepsake from three blessings",
                apply = l => { },
            },
        };

        public static string Key(Upgrade u) { return "ST_Harbour_" + u.id; }

        /// <summary>Bump to give every player a fresh harbour (pearls, upgrades, Captain Level, Captain's Log) once.</summary>
        const int SaveVersion = 4;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Migrate()
        {
            if (SaveVault.GetInt("ST_HarbourVersion", 1) < SaveVersion) StartFresh();
            CaptainLevel.CarryOver();
        }

        static void StartFresh()
        {
            // The harbour was rebuilt: everyone starts it fresh. Vows, scores and settings are kept.
            SaveVault.DeleteKey("ST_Pearls");
            CaptainLevel.Forget();
            foreach (Upgrade u in All) SaveVault.DeleteKey(Key(u));
            foreach (VoyageLog.Goal g in VoyageLog.All)
            {
                SaveVault.DeleteKey(VoyageLog.ClaimKey(g));
                SaveVault.DeleteKey(VoyageLog.StatKey(g.stat));
            }
            SaveVault.SetInt("ST_HarbourVersion", SaveVersion);
            SaveVault.Save();
        }

        public static int Level(Upgrade u) { return Mathf.Clamp(SaveVault.GetInt(Key(u), 0), 0, u.MaxLevel); }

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

        /// <summary>Pearls invested in the whole harbour (readies the boat for deeper zones).</summary>
        public static int Invested
        {
            get { int sum = 0; foreach (Upgrade u in All) sum += Spent(u); return sum; }
        }

        /// <summary>The price of everything in the harbour.</summary>
        public static int TotalCost
        {
            get { int sum = 0; foreach (Upgrade u in All) foreach (int c in u.costs) sum += c; return sum; }
        }

        /// <summary>The highest tier with something open (1-4).</summary>
        public static int Rank
        {
            get
            {
                int level = CaptainLevel.Level, rank = 1;
                for (int t = 1; t < TierLevel.Length; t++) if (level >= TierLevel[t]) rank = t + 1;
                return rank;
            }
        }

        public static bool IsOpen(Upgrade u) { return CaptainLevel.Level >= u.opensAt; }

        /// <summary>The next upgrade to open for a captain of this level, or null when all are open.</summary>
        public static Upgrade NextToOpen(int level)
        {
            Upgrade next = null;
            foreach (Upgrade u in All) if (u.opensAt > level && (next == null || u.opensAt < next.opensAt)) next = u;
            return next;
        }

        /// <summary>The names of the upgrades opened by going from one Captain Level to another, or "".</summary>
        public static string OpenedBetween(int from, int to)
        {
            string names = "";
            for (int level = from + 1; level <= to; level++)
                foreach (Upgrade u in All) if (u.opensAt == level) names += (names.Length > 0 ? ", " : "") + u.name;
            return names;
        }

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
            SaveVault.SetInt(Key(u), Level(u) + 1);
            SaveVault.Save();
            Pearls.NotifyChanged();
            return true;
        }

        /// <summary>Takes every upgrade back and returns all the pearls. Returns how many.</summary>
        public static int RefundAll()
        {
            int back = Invested;
            foreach (Upgrade u in All) SaveVault.DeleteKey(Key(u));
            if (back > 0) Pearls.Refund(back);
            SaveVault.Save();
            return back;
        }

        // ------------------------------------------------------------------ the deep

        /// <summary>Pearls invested before the boat is ready for each zone (index = zone).</summary>
        public static readonly int[] ZoneNeeds = { 0, 6, 15, 35, 60, 110, 160 };
        /// <summary>How much faster light fades in each zone with nothing invested (1 = twice as fast).</summary>
        static readonly float[] ZonePull = { 0f, 0.6f, 1.3f, 1.8f, 2.1f, 2.3f, 2.5f };
        /// <summary>Hits cost more by this share of the same pull.</summary>
        const float PullOnHits = 0.25f;
        /// <summary>The pull builds up over this much of a zone, so crossing a border is never a jolt.</summary>
        const float PullEase = 0.15f;

        static int runInvested;   // what the run under way sailed with (upgrades are only bought in the harbour)

        static int NeedAt(int stage) { return ZoneNeeds[Mathf.Clamp(stage, 0, ZoneNeeds.Length - 1)]; }

        static float PullAt(int stage)
        {
            int need = NeedAt(stage);
            if (need <= 0) return 0f;
            return ZonePull[Mathf.Clamp(stage, 0, ZonePull.Length - 1)] * Mathf.Clamp01(1f - runInvested / (float)need);
        }

        /// <summary>How hard the deep pulls at the lantern right now (0 = the harbour is ready for this zone).</summary>
        public static float DeepPull
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                if (v == null || v.Stage <= 0) return 0f;
                return Mathf.Lerp(PullAt(v.Stage - 1), PullAt(v.Stage), v.ZoneProgress / PullEase);
            }
        }

        public static float DeepDrainMul { get { return 1f + DeepPull; } }
        public static float DeepHitMul { get { return 1f + DeepPull * PullOnHits; } }

        /// <summary>Pearls still missing for the zone the run is in (0 = ready, or a Daily Voyage, where pearls don't help).</summary>
        public static int RunShortfall
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                return v == null || DailyVoyage.IsDailyRun ? 0 : Mathf.Max(0, NeedAt(v.Stage) - runInvested);
            }
        }

        /// <summary>The last zone (index) the harbour is ready for, with this much invested.</summary>
        public static int ReadyZone(int invested)
        {
            int zone = 0;
            for (int i = 1; i < ZoneNeeds.Length; i++) if (invested >= ZoneNeeds[i]) zone = i;
            return zone;
        }

        public static void Apply()
        {
            runInvested = DailyVoyage.IsDailyRun ? 0 : Invested;
            if (DailyVoyage.IsDailyRun) return;   // daily runs are comparable
            foreach (Upgrade u in All)
            {
                int l = Level(u);
                if (l > 0 && u.apply != null) u.apply(l);
            }
        }
    }
}
