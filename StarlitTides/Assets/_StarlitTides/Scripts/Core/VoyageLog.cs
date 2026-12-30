// VoyageLog: the Captain's Log, one-off goals that pay pearls when claimed in
// the harbour, plus the pearls a run earns for its distance.
//
// Goals are spread from "set sail once" to "calm a guardian under all three
// vows", so there is always a near goal and a far one in view. Each counts a
// lasting stat kept in the SaveVault ("ST_Log_<stat>"); a claimed goal is
// "ST_LogDone_<id>". Stats are fed by the game's own events, hooked once when
// the game loads, so no scene object is needed.
//
// Pearls are rare: a goal pays 1 to 3, about 40 in the whole log. Distance
// pays 1 pearl per 5 km (through Pearls.Earn so PearlMul counts), so only a
// long voyage finds one that way.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class VoyageLog
    {
        public sealed class Goal
        {
            public string id, title, line, stat;
            public int target, reward;
        }

        public const float MetresPerPearl = 5000f;

        public static readonly Goal[] All =
        {
            G("first_voyage",   "First Voyage",         "Set sail once",                         "runs", 1, 1),
            G("leave_bay",      "Past the Bay",         "Reach the second zone",                 "zone", 2, 1),
            G("first_guardian", "Gentle Hands",         "Calm a guardian",                       "bosses", 1, 1),
            G("helper",         "Good Neighbour",       "Finish 3 sea activities",               "activities", 3, 1),
            G("combo20",        "Rhythm of the Sea",    "Reach a 20 combo",                      "combo", 20, 1),
            G("zone3",          "Open Water",           "Reach the third zone",                  "zone", 3, 1),
            G("par3",           "Fair Winds",           "Beat par in 3 zones",                   "underpar", 3, 1),
            G("voyages10",      "Old Salt",             "Set sail 10 times",                     "runs", 10, 1),
            G("clean_set",      "Threading the Needle", "Clear a set piece without a hit",       "setpieces", 1, 1),
            G("daily",          "Same Sea, Same Stars", "Sail a Daily Voyage",                   "daily", 1, 1),
            G("zone4",          "Far Shores",           "Reach the fourth zone",                 "zone", 4, 2),
            G("guardians3",     "Tide Whisperer",       "Calm 3 guardians",                      "bosses", 3, 2),
            G("vow",            "Sworn",                "Cross a zone under a Tide Pact vow",    "vowzone", 1, 2),
            G("flawless",       "Untouched",            "Calm a guardian without a hit",         "flawless", 1, 2),
            G("combo50",        "Endless Current",      "Reach a 50 combo",                      "combo", 50, 2),
            G("zone5",          "Into the Storm",       "Reach the fifth zone",                  "zone", 5, 2),
            G("activities15",   "Friend of the Deep",   "Finish 15 sea activities",              "activities", 15, 2),
            G("par12",          "Racing the Moon",      "Beat par in 12 zones",                  "underpar", 12, 2),
            G("zone6",          "Aurora's Edge",        "Reach the sixth zone",                  "zone", 6, 3),
            G("pact2",          "Bound by Oath",        "Cross a zone under 2 vows",             "vowzone", 2, 2),
            G("guardians10",    "Guardian Keeper",      "Calm 10 guardians",                     "bosses", 10, 3),
            G("voyages40",      "Sea Legs",             "Set sail 40 times",                     "runs", 40, 2),
            G("star_whale",     "The Last Song",        "Calm the guardian of the sixth zone",   "finalboss", 1, 3),
            G("pact3",          "Tide-Bound",           "Calm a guardian under all 3 vows",      "pact3boss", 1, 3),
            G("zone7",          "Into the Hollow",      "Reach the seventh zone",                "zone", 7, 3),
            G("kraken",         "Three Hearts",         "Calm the Kraken",                       "krakenboss", 1, 3),
        };

        static Goal G(string id, string title, string line, string stat, int target, int reward)
        {
            return new Goal { id = id, title = title, line = line, stat = stat, target = target, reward = reward };
        }

        public static event Action OnChanged;

        // ------------------------------------------------------------------ stats

        public static string StatKey(string stat) { return "ST_Log_" + stat; }
        public static string ClaimKey(Goal g) { return "ST_LogDone_" + g.id; }

        public static int Stat(string stat) { return SaveVault.GetInt(StatKey(stat), 0); }

        static void Raise(string stat, int value)
        {
            if (RunGuard.Tampered || value <= Stat(stat)) return;
            SaveVault.SetInt(StatKey(stat), value);
            Changed();
        }

        static void Bump(string stat) { Raise(stat, Stat(stat) + 1); }

        static void Changed() { if (OnChanged != null) OnChanged(); }

        // ------------------------------------------------------------------ goals

        public static int Progress(Goal g) { return Mathf.Min(Stat(g.stat), g.target); }
        public static bool IsDone(Goal g) { return Stat(g.stat) >= g.target; }
        public static bool IsClaimed(Goal g) { return SaveVault.GetInt(ClaimKey(g), 0) == 1; }
        public static bool CanClaim(Goal g) { return IsDone(g) && !IsClaimed(g); }

        public static int Claimable
        {
            get { int n = 0; foreach (Goal g in All) if (CanClaim(g)) n++; return n; }
        }

        public static int ClaimedCount
        {
            get { int n = 0; foreach (Goal g in All) if (IsClaimed(g)) n++; return n; }
        }

        /// <summary>Pays a finished goal's pearls. Returns how many (0 if it can't be claimed).</summary>
        public static int Claim(Goal g)
        {
            if (!CanClaim(g)) return 0;
            SaveVault.SetInt(ClaimKey(g), 1);
            CaptainLevel.AddForGoal(g.reward);
            Pearls.Refund(g.reward);   // saves
            Changed();
            return g.reward;
        }

        // ------------------------------------------------------------------ the run

        static int distancePearls;   // paid for this run's distance so far (a revived run runs out of light twice)

        /// <summary>Called by GameManager when the light runs out: distance pearls and Captain XP.</summary>
        public static void EndRun()
        {
            ScoreManager score = ScoreManager.Instance;
            if (score == null) return;
            int pearls = Mathf.FloorToInt(score.Distance / MetresPerPearl) - distancePearls;
            if (pearls > 0) { distancePearls += pearls; Pearls.Earn(pearls); }
            CaptainLevel.Bank();
            SaveVault.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnRunStarted += HandleRunStarted;
            VoyageDirector.OnZoneStarted -= HandleZoneStarted;
            VoyageDirector.OnZoneStarted += HandleZoneStarted;
            VoyageDirector.OnZoneCleared -= HandleZoneCleared;
            VoyageDirector.OnZoneCleared += HandleZoneCleared;
            BossDirector.OnBossCalmed -= HandleBoss;
            BossDirector.OnBossCalmed += HandleBoss;
            ActivityDirector.OnActivityEnded -= HandleActivity;
            ActivityDirector.OnActivityEnded += HandleActivity;
            ObstacleCourse.OnSetPieceFinished -= HandleSetPiece;
            ObstacleCourse.OnSetPieceFinished += HandleSetPiece;
            ComboSystem.OnComboChanged -= HandleCombo;
            ComboSystem.OnComboChanged += HandleCombo;
        }

        static int Stage { get { return VoyageDirector.Instance != null ? VoyageDirector.Instance.Stage : 0; } }

        static void HandleRunStarted()
        {
            distancePearls = 0;
            Bump("runs");
            if (DailyVoyage.IsDailyRun) Bump("daily");
        }

        static void HandleZoneStarted(VoyageDirector.Zone zone, int voyage) { Raise("zone", Mathf.Min(7, Stage + 1)); }

        static void HandleZoneCleared(VoyageDirector.Zone zone, float time, float par)
        {
            if (time <= par) Bump("underpar");
            if (TidePact.RunLevel > 0) Raise("vowzone", TidePact.RunLevel);
        }

        static void HandleBoss(Boss b)
        {
            Bump("bosses");
            BossDirector d = BossDirector.Instance;
            if (d != null && d.HitsThisBoss == 0) Bump("flawless");
            if (TidePact.RunLevel >= 3) Raise("pact3boss", 1);
            if (Stage >= 5) Raise("finalboss", 1);
            if (b is Kraken) Raise("krakenboss", 1);
        }

        static void HandleActivity(Activity a, bool succeeded) { if (succeeded) Bump("activities"); }

        static void HandleSetPiece(bool clean) { if (clean) Bump("setpieces"); }

        static void HandleCombo(int combo, float multiplier) { if (!RunGuard.Tampered && combo > Stat("combo")) SaveVault.SetInt(StatKey("combo"), combo); }
    }
}
