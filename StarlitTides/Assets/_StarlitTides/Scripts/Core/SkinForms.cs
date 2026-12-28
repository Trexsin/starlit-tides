// SkinForms: a boat skin evolves as you sail in it. Every skin starts in form I; those listed
// here have two more, each with its own look and a small stat. Form II brings an ability of the
// skin's own, form III a better version of it:
//
//   Wayfarer        XP +5 / 10%                                  Blank Page         draw new cards, 1 / 2 a voyage (LevelSystem)
//   Indigo Tide     hits cost -8 / 12%                           Wave Ride          a dash forward rides a wave, 2 / 3 seconds (WaveRide)
//   Night Blade     dash back 6 / 10% sooner, near misses +1 / 1.5% light  Bullet Time  the sea slows as an attack lands, 1.2 / 1.6 seconds (BulletTime)
//   Celestial Wyrm  max light, warning +8 / 12%, recharge +6 / 9%  The Dragon Wakes  6 / 8 seconds of storm (DragonWakes)
//
// A form is earned, never bought: zones cleared in the skin and the form's quests, and the rarer
// the skin, the more of both (SkinForms.Quests). (Called forms, not evolutions: ability cards
// evolve.) The highest form earned gives the power; the look can be any form earned. A Daily
// Voyage keeps the look but leaves the stat and the ability out, so its runs compare fairly.
//
// Progress is kept in the SaveVault. The power is fixed when a voyage starts, so a form earned at
// sea is sailed from the next voyage on.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static partial class SkinForms
    {
        public const int Highest = 3;

        public sealed class Path
        {
            public string skin;
            /// <summary>The baked vessels of forms II and III (Resources paths), and a few words for each.</summary>
            public string[] vessels, epithets;
            public string ability;
            /// <summary>What the ability and the stat do at form II or III.</summary>
            public Func<int, string> describe, stat;
            /// <summary>Writes the stat into RunModifiers.</summary>
            public Action<int> apply;
            /// <summary>What forms II and III ask for besides the zones.</summary>
            public Quest[] awaken, ascend;
            /// <summary>For an ability that recharges: how the ability bar draws it (it is never offered as a card). Active: it has a key.</summary>
            public Card button;
        }

        static readonly Path[] paths =
        {
            new Path
            {
                skin = "wayfarer",
                vessels = new[] { "BoatSkins/wayfarer_2", "BoatSkins/wayfarer_3" },
                epithets = new[] { "Dressed for the lantern festival", "The lantern ship, every light burning" },
                ability = "Blank Page",
                describe = f => f >= 3 ? "Draw new cards twice a voyage" : "Draw new cards once a voyage",
                stat = f => f >= 3 ? "+10% XP" : "+5% XP",
                apply = f => RunModifiers.XpMul *= f >= 3 ? 1.1f : 1.05f,
                // (light for its new lanterns and friends for its sail; then its ability, and the open sea)
                awaken = new[]
                {
                    Best("oil", On.Combo, 15, "Oil for the Lamps", "Reach a 15 combo"),
                    Q("kindness", On.Activity, 3, "A Sail Sewn by Friends", "Finish 3 sea activities"),
                },
                ascend = new[]
                {
                    Q("course", On.Redraw, 5, "Choose Your Course", "Draw new cards with Blank Page 5 times"),
                    Best("far", On.Zone, 4, "Far Shores", "Reach the fourth zone"),
                },
            },
            new Path
            {
                skin = "indigo",
                vessels = new[] { "BoatSkins/indigo_2", "BoatSkins/indigo_3" },
                epithets = new[] { "A small hull joins it, silk slung between", "Two hulls, one fan, one tide" },
                ability = "Wave Ride",
                describe = f => "Dash forward to ride a wave: " + (f >= 3 ? "3" : "2") + " seconds of speed",
                stat = f => (f >= 3 ? "Hits cost 12% less light" : "Hits cost 8% less light"),
                apply = f => RunModifiers.DamageTakenMul *= f >= 3 ? 0.88f : 0.92f,
                // (a boat of speed and thin porcelain; then the wave itself)
                awaken = new[]
                {
                    Q("current", On.UnderPar, 3, "Read the Current", "Clear 3 zones under par"),
                    Q("unchipped", On.CleanRun, 2, "Unchipped", "Reach a guardian without a hit, twice"),
                },
                ascend = new[]
                {
                    Q("crest", On.Ride, 40, "Crest to Crest", "Ride 40 waves to their end without a hit"),
                    Q("mended", On.Flawless, 3, "Mended in Gold", "Calm 3 guardians without a hit"),
                    Best("storm", On.Zone, 5, "Porcelain in the Storm", "Reach the fifth zone"),
                },
                button = new Card { id = WaveRide.CardId, name = "Wave Ride", kind = CardKind.Gift, rarity = Rarity.Rare, active = false, glyph = "WR", color = new Color(0.4f, 0.55f, 1f) },
            },
            new Path
            {
                skin = "nightblade",
                vessels = new[] { "BoatSkins/nightblade_2", "BoatSkins/nightblade_3" },
                epithets = new[] { "Wider wings, and two more engines", "The Black Wing, five engines burning" },
                ability = "Bullet Time",
                describe = f => "The sea slows for " + (f >= 3 ? "1.6" : "1.2") + " seconds as an attack lands",
                stat = f => f >= 3 ? "Dash back 10% sooner, near misses give 1.5% light" : "Dash back 6% sooner, near misses give 1% light",
                apply = f =>
                {
                    RunModifiers.DashCooldownMul *= f >= 3 ? 0.9f : 0.94f;
                    RunModifiers.NearMissLight += f >= 3 ? 0.015f : 0.01f;
                },
                // (a racer: close, fast and unmarked; then the slowed sea, and the fastest line through the deep)
                awaken = new[]
                {
                    Q("needle", On.NearMiss, 100, "Thread the Needle", "Slip past 100 dangers"),
                    Q("redline", On.UnderPar, 5, "Redline", "Clear 5 zones under par"),
                    Q("scratch", On.CleanRun, 3, "Not a Scratch", "Reach a guardian without a hit, 3 times"),
                },
                ascend = new[]
                {
                    Q("frame", On.Slowed, 30, "Frame by Frame", "Come through Bullet Time 30 times without a hit"),
                    Q("ghost", On.Flawless, 4, "Ghost in the Water", "Calm 4 guardians without a hit"),
                    Best("lights", On.Zone, 6, "Past the City Lights", "Reach the sixth zone"),
                },
                button = new Card { id = BulletTime.CardId, name = "Bullet Time", kind = CardKind.Gift, rarity = Rarity.Legendary, active = false, glyph = "BT", color = new Color(0.85f, 0.35f, 1f) },
            },
            new Path
            {
                skin = "wyrm",
                vessels = new[] { "BoatSkins/wyrm_2", "BoatSkins/wyrm_3" },
                epithets = new[] { "The storm gathers in its scales", "Four wings, and the storm itself" },
                ability = "The Dragon Wakes",
                describe = f => (f >= 3 ? "8" : "6") + " seconds: hunters flee, loose rocks shatter, orbs fly in",
                stat = f => f >= 3 ? "+12% max light and warning, +9% recharge" : "+8% max light and warning, +6% recharge",
                apply = f =>
                {
                    RunModifiers.MaxLightAdd += f >= 3 ? 0.12f : 0.08f;
                    RunModifiers.TelegraphMul *= f >= 3 ? 1.12f : 1.08f;
                    RunModifiers.AbilityHaste *= f >= 3 ? 1.09f : 1.06f;
                },
                // (it has to be worthy of the storm; then it has to rule the sea with it)
                awaken = new[]
                {
                    Best("breath", On.Combo, 40, "One Long Breath", "Reach a 40 combo"),
                    Q("stormborn", On.StormReach, 3, "Storm-born", "Clear Storm Reach 3 times"),
                    Q("worthy", On.Flawless, 5, "Worthy", "Calm 5 guardians without a hit"),
                },
                ascend = new[]
                {
                    Q("giveway", On.Scare, 30, "The Sea Gives Way", "Frighten off 30 hunters with The Dragon Wakes"),
                    Q("reefbreaker", On.Shatter, 30, "Reefbreaker", "Shatter 30 rocks with The Dragon Wakes"),
                    Q("scales", On.CleanZone, 5, "Unmarked Scales", "Clear 5 zones, guardian and all, without a hit"),
                    Q("crown", On.Kraken, 1, "Crown of the Deep", "Calm the Kraken"),
                },
                button = new Card { id = DragonWakes.CardId, name = "The Dragon Wakes", kind = CardKind.Gift, rarity = Rarity.Mythic, active = true, glyph = "DW", color = new Color(0.45f, 0.7f, 1f) },
            },
        };

        const string GivenKey = "ST_FormsGiven";   // the test menu gave forms: runs don't count until it takes them back
        static string LookKey(BoatSkin s) { return "ST_BoatForm_" + s.id; }

        /// <summary>The skin's forms, or null if it has only the first.</summary>
        public static Path Of(BoatSkin s) { return s == null ? null : Array.Find(paths, p => p.skin == s.id); }

        // ------------------------------------------------------------------ earned

        /// <summary>The highest form earned (1 to 3).</summary>
        public static int Earned(BoatSkin s) { return !Ready(s, 2) ? 1 : Ready(s, 3) ? 3 : 2; }

        /// <summary>The form it is drawn in: the one chosen in the Shipyard, else the highest earned.</summary>
        public static int Look(BoatSkin s)
        {
            int earned = Earned(s), chosen = PlayerPrefs.GetInt(LookKey(s), 0);
            return chosen >= 1 && chosen < earned ? chosen : earned;
        }

        /// <summary>Chooses the look (the highest form keeps following what is earned). The power stays the highest form's.</summary>
        public static void SetLook(BoatSkin s, int form)
        {
            int earned = Earned(s);
            if (form < 1 || form > earned || form == Look(s)) return;
            if (form == earned) PlayerPrefs.DeleteKey(LookKey(s)); else PlayerPrefs.SetInt(LookKey(s), form);
            PlayerPrefs.Save();
            if (BoatSkins.IsEquipped(s)) BoatSkins.Wear(s);
        }

        /// <summary>The baked vessel of a form (Resources path).</summary>
        public static string Vessel(BoatSkin s, int form)
        {
            Path p = Of(s);
            return p == null || form < 2 ? s.vessel : p.vessels[Mathf.Min(form, Highest) - 2];
        }

        public static string Epithet(BoatSkin s, int form)
        {
            Path p = Of(s);
            return p == null || form < 2 ? s.epithet : p.epithets[Mathf.Min(form, Highest) - 2];
        }

        // ------------------------------------------------------------------ the voyage under way

        static BoatSkin sailing;   // the skin this voyage counts for
        static int power;          // the form whose stat and ability it has (1: none)

        static Path Power { get { return power >= 2 ? Of(sailing) : null; } }

        /// <summary>Called by GameManager.StartRun, once DailyVoyage knows what kind of run this is.</summary>
        public static void BeginRun()
        {
            sailing = BoatSkins.Equipped;
            power = DailyVoyage.IsDailyRun ? 1 : Earned(sailing);
            BeginQuests();
            if (SaveVault.GetInt(GivenKey, 0) == 1) RunGuard.MarkPractice();
        }

        /// <summary>Called inside RunModifiers.Reset.</summary>
        public static void Apply() { if (Power != null) Power.apply(power); }

        /// <summary>Blank Page: how many offers of cards this voyage can be drawn again.</summary>
        public static int Redraws { get { return Power != null && sailing.id == "wayfarer" ? power - 1 : 0; } }

        /// <summary>The skin's own ability, if it recharges (or null): it gets a place on the ability bar.</summary>
        public static Card Button { get { return Power != null ? Power.button : null; } }
        /// <summary>Its rank: 1 at form II, 2 at form III, 0 if this voyage doesn't have it.</summary>
        public static int ButtonRank(string id) { return Button != null && Button.id == id ? power - 1 : 0; }

        /// <summary>Testing only (editor menu): gives a skin's form, or takes them all back (1).</summary>
        public static void DebugSetForm(BoatSkin s, int form)
        {
            if (Of(s) == null) return;
            RunGuard.MarkPractice();
            if (form > 1) SaveVault.SetInt(GivenKey, 1); else SaveVault.DeleteKey(GivenKey);
            SaveVault.SetInt(ZonesKey(s), form > 1 ? ZonesFor(s, form) : 0);
            for (int f = 2; f <= Highest; f++)
                foreach (Quest q in Quests(s, f)) SaveVault.SetInt(QuestKey(s, q), f <= form ? q.target : 0);
            SaveVault.Save();
            PlayerPrefs.DeleteKey(LookKey(s));
            if (BoatSkins.IsEquipped(s)) BoatSkins.Wear(s);
        }
    }
}
