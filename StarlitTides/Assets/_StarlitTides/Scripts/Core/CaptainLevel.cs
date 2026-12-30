// CaptainLevel: the captain's own level, kept between runs. It opens the harbour's upgrades
// (Harbour.Upgrade.opensAt); pearls still pay for them.
//
// Not the XP of LevelSystem: that one starts again every run and brings cards. On screen this
// one is always called Captain Level, and card XP bonuses (Keen Eye, skins) don't touch it.
//
// Every run pays, however short:
//
//   distance            1 per 50 m
//   zone cleared        20 for Lantern Bay, 10 more for each zone after it, 80 at most
//   guardian calmed     40
//   sea activity done   10
//   captain's log goal  25 for each pearl it pays, when claimed (VoyageLog.Claim)
//   tide pact           +25% for each vow, like pearls
//
// About 30 for a run that ends in Lantern Bay, 270 for one that ends in Sunset Channel, 1,300
// for a whole voyage. Level 2 costs 150 and every level after that 100 more than the one
// before, so level 15, where the last upgrade opens, is at 11,200.
//
// XP is banked at every zone border, when the light runs out, when a run is left and when the
// game closes or goes to the background. Bank always works from the whole run so far and pays
// what is new, so calling it twice is harmless.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class CaptainLevel
    {
        const string Key = "ST_CaptainXp";

        const int FirstCost = 150, CostStep = 100;
        const float MetresPerXp = 50f;
        const int ZoneXp = 20, ZoneStep = 10, LastZone = 6, GuardianXp = 40, ActivityXp = 10, XpPerLogPearl = 25;

        /// <summary>Everything earned so far.</summary>
        public static int Xp { get { return SaveVault.GetInt(Key, 0); } }

        /// <summary>XP to get from a level to the next.</summary>
        public static int CostAfter(int level) { return FirstCost + CostStep * (Mathf.Max(1, level) - 1); }

        /// <summary>All the XP it takes to reach a level (level 1 = 0).</summary>
        public static int XpAt(int level)
        {
            int n = Mathf.Max(1, level) - 1;
            return FirstCost * n + CostStep * n * (n - 1) / 2;
        }

        public static int LevelAt(int xp)
        {
            int level = 1;
            while (xp >= CostAfter(level)) { xp -= CostAfter(level); level++; }
            return level;
        }

        public static int Level { get { return LevelAt(Xp); } }
        /// <summary>XP gained since the current level began, and what the next level costs.</summary>
        public static int Into { get { return Xp - XpAt(Level); } }
        public static int Need { get { return CostAfter(Level); } }

        // ------------------------------------------------------------------ the run

        static float events;      // XP from zones, guardians and activities, before vows
        static int levelBefore = 1;
        static bool running;

        /// <summary>XP banked in the run under way (or the last one).</summary>
        public static int RunEarned { get; private set; }

        /// <summary>What the run's levels opened, for the Game Over screen (or "").</summary>
        public static string News
        {
            get
            {
                int level = Level;
                if (level <= levelBefore) return "";
                string opened = Harbour.OpenedBetween(levelBefore, level);
                return "Captain Level " + level + (opened.Length > 0 ? ": " + opened + (opened.Contains(",") ? " open" : " opens") + " in the harbour" : " reached");
            }
        }

        /// <summary>Called by GameManager.StartRun.</summary>
        public static void BeginRun()
        {
            events = 0f;
            RunEarned = 0;
            levelBefore = Level;
            running = true;
        }

        /// <summary>Pays what the run has earned since the last time. Tampered and practice runs earn nothing.</summary>
        public static void Bank()
        {
            ScoreManager score = ScoreManager.Instance;
            if (!running || score == null || !RunGuard.Counts) return;
            float total = (events + score.Distance / MetresPerXp) * (1f + TidePact.RewardPerVow * TidePact.RunLevel);
            int more = Mathf.FloorToInt(total + 0.001f) - RunEarned;
            if (more <= 0) return;
            RunEarned += more;
            SaveVault.SetInt(Key, Xp + more);
            SaveVault.Save();
        }

        /// <summary>The run is being left (menu, restart): pays the rest, and nothing more until the next one starts.</summary>
        public static void LeaveRun()
        {
            Bank();
            running = false;
        }

        /// <summary>A claimed Captain's Log goal. The caller saves.</summary>
        public static void AddForGoal(int pearls) { SaveVault.SetInt(Key, Xp + pearls * XpPerLogPearl); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { events = 0f; RunEarned = 0; levelBefore = 1; running = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            VoyageDirector.OnZoneCleared -= HandleZoneCleared;
            VoyageDirector.OnZoneCleared += HandleZoneCleared;
            BossDirector.OnBossCalmed -= HandleBoss;
            BossDirector.OnBossCalmed += HandleBoss;
            ActivityDirector.OnActivityEnded -= HandleActivity;
            ActivityDirector.OnActivityEnded += HandleActivity;
        }

        static void HandleZoneCleared(VoyageDirector.Zone zone, float time, float par)
        {
            int stage = VoyageDirector.Instance != null ? VoyageDirector.Instance.Stage : 0;
            events += ZoneXp + ZoneStep * Mathf.Min(stage, LastZone);
            Bank();
        }

        static void HandleBoss(Boss b) { events += GuardianXp; }
        static void HandleActivity(Activity a, bool succeeded) { if (succeeded) events += ActivityXp; }

        // ------------------------------------------------------------------ saves from before there was a level

        // Up to 0.5.0 upgrades opened in tiers, by pearls invested in the harbour.
        static readonly int[] OldTierGate = { 0, 15, 60, 160 };

        /// <summary>Once per save, called by Harbour when the game loads: a captain who has sailed before starts
        /// at a level that fits what the Captain's Log remembers, and no lower than what was open to them needs.</summary>
        public static void CarryOver()
        {
            if (SaveVault.GetInt(Key, -1) >= 0) return;
            int runs = VoyageLog.Stat("runs"), xp = 0;
            if (runs > 0)
            {
                // The log has no total distance. Every cleared zone ends with a guardian, so a guardian
                // stands for its zone too: about 55 for the way, 25 for the border, 40 for itself.
                xp = runs * 30 + VoyageLog.Stat("bosses") * 120 + VoyageLog.Stat("activities") * ActivityXp;
                foreach (VoyageLog.Goal g in VoyageLog.All) if (VoyageLog.IsClaimed(g)) xp += g.reward * XpPerLogPearl;

                int pearls = Harbour.Invested + Pearls.Total;   // (a refund may have just been taken)
                foreach (Harbour.Upgrade u in Harbour.All)
                    if (Harbour.Level(u) > 0 || pearls >= OldTierGate[u.tier - 1]) xp = Mathf.Max(xp, XpAt(u.opensAt));
            }
            SaveVault.SetInt(Key, xp);
            SaveVault.Save();
        }

        /// <summary>A fresh harbour starts from level 1 (Harbour.Migrate).</summary>
        public static void Forget() { SaveVault.DeleteKey(Key); }
    }
}
