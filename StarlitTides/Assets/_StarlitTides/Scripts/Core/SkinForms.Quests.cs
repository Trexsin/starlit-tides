// SkinForms.Quests: how a skin's forms are earned. Each form asks for zones cleared in the skin and
// for quests of its own. The quests for form II are about what that boat is; those for form III are
// mostly about using the ability form II gave it. The rarer the skin, the longer the way:
//
//              zones for II / III   quests for II / III
//   Common            5 / 15               2 / 2
//   Rare              8 / 30               2 / 3
//   Legendary        12 / 45               3 / 3
//   Mythic           16 / 60               3 / 4
//
// Only what is done while sailing in the skin counts, on any voyage that counts (RunGuard).
// Everything adds up from voyage to voyage. A finished quest is told at sea once it is quiet, and
// again on the Game Over screen; QuestStrip shows them all in the Shipyard and on the pause screen.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class SkinForms
    {
        /// <summary>What a quest counts.</summary>
        public enum On { Activity, Redraw, Zone, UnderPar, CleanRun, CleanZone, Flawless, Kraken, StormReach, Combo, Ride, Scare, Shatter, NearMiss, Slowed, CleanMinute, Crossing, Rekindle, DimCalm, Reborn, Drag }

        public sealed class Quest
        {
            public string id, title, line;
            public On on;
            public int target;
            /// <summary>Counts the best reached, not a sum.</summary>
            public bool best;
        }

        static Quest Q(string id, On on, int target, string title, string line) { return new Quest { id = id, on = on, target = target, title = title, line = line }; }
        static Quest Best(string id, On on, int target, string title, string line) { Quest q = Q(id, on, target, title, line); q.best = true; return q; }

        static readonly Quest[] none = new Quest[0];

        static string ZonesKey(BoatSkin s) { return "ST_FormZones_" + s.id; }
        static string QuestKey(BoatSkin s, Quest q) { return "ST_FormQuest_" + s.id + "_" + q.id; }

        /// <summary>How many zones must be cleared in the skin for a form (2 or 3).</summary>
        public static int ZonesFor(BoatSkin s, int form)
        {
            switch (s.rarity)
            {
                case Rarity.Common: return form >= 3 ? 15 : 5;
                case Rarity.Rare: return form >= 3 ? 30 : 8;
                case Rarity.Mythic: return form >= 3 ? 60 : 16;
                default: return form >= 3 ? 45 : 12;
            }
        }

        public static Quest[] Quests(BoatSkin s, int form)
        {
            Path p = Of(s);
            return p == null || form < 2 ? none : form >= 3 ? p.ascend : p.awaken;
        }

        public static int Zones(BoatSkin s) { return SaveVault.GetInt(ZonesKey(s), 0); }
        public static int Progress(BoatSkin s, Quest q) { return Mathf.Min(q.target, SaveVault.GetInt(QuestKey(s, q), 0)); }

        // Has everything the form asks for been done?
        static bool Ready(BoatSkin s, int form)
        {
            if (Of(s) == null || Zones(s) < ZonesFor(s, form)) return false;
            foreach (Quest q in Quests(s, form)) if (Progress(s, q) < q.target) return false;
            return true;
        }

        // ------------------------------------------------------------------ this voyage

        /// <summary>The skin this voyage counts for (null before the first).</summary>
        public static BoatSkin Sailing { get { return sailing; } }

        static readonly List<string> done = new List<string>();      // quests finished this voyage
        static readonly List<string> untold = new List<string>();    // messages still to be shown at sea
        static bool telling;
        static int hitsInZone;
        static string evolved;       // the form this voyage brought, in words

        static void BeginQuests()
        {
            done.Clear();
            untold.Clear();
            telling = false;
            evolved = null;
            hitsInZone = 0;
            unhurt = 0f;
            dim = false;
        }

        /// <summary>What this voyage did for its skin, for the Game Over screen (or "").</summary>
        public static string News
        {
            get
            {
                if (Of(sailing) == null) return "";
                string s = "";
                if (evolved != null) s = evolved + "! See its new form in the Shipyard\n";
                else if (done.Count > 0) s = (done.Count > 1 ? "Quests done: " : "Quest done: ") + string.Join(", ", done) + "\n";
                int next = Earned(sailing) + 1;
                if (next > Highest) return s.TrimEnd();
                int need = ZonesFor(sailing, next), finished = 0;
                Quest[] quests = Quests(sailing, next);
                foreach (Quest q in quests) if (Progress(sailing, q) >= q.target) finished++;
                return s + "Form " + (next == 2 ? "II" : "III") + ": " + Mathf.Min(need, Zones(sailing)) + " / " + need + " zones, " + finished + " / " + quests.Length + " quests";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            VoyageDirector.OnZoneCleared -= HandleZoneCleared;
            VoyageDirector.OnZoneCleared += HandleZoneCleared;
            VoyageDirector.OnZoneStarted -= HandleZoneStarted;
            VoyageDirector.OnZoneStarted += HandleZoneStarted;
            BossDirector.OnBossStarted -= HandleBossStarted;
            BossDirector.OnBossStarted += HandleBossStarted;
            BossDirector.OnBossCalmed -= HandleBossCalmed;
            BossDirector.OnBossCalmed += HandleBossCalmed;
            ActivityDirector.OnActivityEnded -= HandleActivity;
            ActivityDirector.OnActivityEnded += HandleActivity;
            BoatController.OnHit -= HandleHit;
            BoatController.OnHit += HandleHit;
            ComboSystem.OnComboChanged -= HandleCombo;
            ComboSystem.OnComboChanged += HandleCombo;
            NearMissDetector.OnNearMiss -= HandleNearMiss;
            NearMissDetector.OnNearMiss += HandleNearMiss;
        }

        static void HandleZoneStarted(VoyageDirector.Zone zone, int voyage)
        {
            hitsInZone = 0;   // (a revive starts the zone again too)
            unhurt = 0f;
            dim = false;
            if (VoyageDirector.Instance != null) Count(On.Zone, VoyageDirector.Instance.Stage + 1);
        }

        static void HandleZoneCleared(VoyageDirector.Zone zone, float time, float par)
        {
            if (Counting)
            {
                int before = Earned(sailing);
                SaveVault.SetInt(ZonesKey(sailing), Zones(sailing) + 1);
                Evolve(before);
            }
            if (time <= par) Count(On.UnderPar);
            if (hitsInZone == 0) Count(On.CleanZone);
            if (zone.name == "Storm Reach") Count(On.StormReach);
        }

        static void HandleBossStarted(Boss b) { if (hitsInZone == 0) Count(On.CleanRun); }

        static void HandleBossCalmed(Boss b)
        {
            if (b is Kraken) Count(On.Kraken);
            if (BossDirector.Instance == null) return;
            if (BossDirector.Instance.HitsThisBoss == 0) Count(On.Flawless);
            if (BossDirector.Instance.LightAtCalm < 0.2f) Count(On.DimCalm);   // (the lantern is full again by now)
        }

        static void HandleActivity(Activity a, bool succeeded) { if (succeeded) Count(On.Activity); }
        static void HandleHit(Obstacle o) { hitsInZone++; unhurt = 0f; }

        static float unhurt;   // seconds since the last hit, or the last minute counted
        static bool dim;       // the light has been under 25% and not over 60% since

        /// <summary>Called every frame at sea (AbilitySystem): what no event tells.</summary>
        public static void Watch(float dt, LightMeter meter)
        {
            if ((unhurt += dt) >= 60f) { unhurt = 0f; Count(On.CleanMinute); }
            if (meter.Value < 0.25f) dim = true;
            else if (dim && meter.Value > 0.6f) { dim = false; Count(On.Rekindle); }
        }

        static void HandleNearMiss(int points) { Count(On.NearMiss); }
        static void HandleCombo(int combo, float multiplier) { if (combo > 0) Count(On.Combo, combo); }

        static bool Counting { get { return RunGuard.Counts && Of(sailing) != null; } }

        /// <summary>Counts something for the quests of the skin being sailed (for a best: how far it got).</summary>
        public static void Count(On what, int amount = 1)
        {
            if (!Counting) return;
            for (int form = 2; form <= Highest; form++)
                foreach (Quest q in Quests(sailing, form))
                {
                    if (q.on != what) continue;
                    int had = Progress(sailing, q), now = Mathf.Min(q.target, q.best ? Mathf.Max(had, amount) : had + amount);
                    if (now == had) continue;
                    int before = Earned(sailing);
                    SaveVault.SetInt(QuestKey(sailing, q), now);
                    if (now < q.target) continue;
                    SaveVault.Save();
                    done.Add(q.title);
                    Say("Quest done! " + q.title);
                    Evolve(before);
                }
        }

        static void Evolve(int before)
        {
            int now = Earned(sailing);
            if (now == before) return;
            SaveVault.Save();
            evolved = sailing.name + (now == 3 ? " ascends" : " awakens");
            Say("Your boat has a new form for the next run!");
        }

        static void Say(string message)
        {
            untold.Add(message);
            if (telling || HudView.Instance == null) return;
            telling = true;
            HudView.Instance.StartCoroutine(Tell());
        }

        // One at a time, once the sea is under way again, the zone's title has gone and nothing else is being said.
        static IEnumerator Tell()
        {
            while (untold.Count > 0)
            {
                yield return null;
                GameManager game = GameManager.Instance;
                VoyageDirector voyage = VoyageDirector.Instance;
                if (game == null || !game.IsPlaying || (voyage != null && voyage.Stage > 0 && voyage.ZoneTime < 9f)) continue;
                if (LittleStar.Talking) continue;
                LittleStar.Say(LittleStar.Mood.Happy, untold[0]);
                untold.RemoveAt(0);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Claim);
                yield return new WaitForSeconds(3f);
            }
            telling = false;
        }
    }
}
