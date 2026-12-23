// Cards: what a level-up can give you.
//
//   Ability   a light ability with up to 5 ranks (AbilitySystem). An active one waits
//             for its key; a passive one works by itself. The card says which
//   Blessing  a lasting upgrade with up to 3 ranks (each rank adds to it)
//   Bargain   a strong upside with a real downside; one rank
//   Gift      the fallback once everything else is maxed: a one-off refill
//   Evolution a card that transforms an ability. It appears once the ability is
//             at rank 5 while you hold its partner blessing, and the next offer
//             always includes it. It takes no slot.
//
// Every card has a rarity, and the rarity says how strong it is and how often
// it turns up: Common (small, steady upgrades), Uncommon, Rare, Legendary
// (changes how you play) and Mythic (evolutions and Heart of the Sea). The
// rarer tiers unlock as you level (Uncommon 2, Rare 3, Legendary 6, Mythic 10)
// and grow more likely through the run (Rarities.TierWeights). Each card of an
// offer rolls a tier first, then a card from that tier. Every offer with
// nothing Rare or better makes the next a little luckier (pity), and Lucky
// Current tilts the odds too. Offers are laid out from Common to Mythic.
//
// Slots: 3 abilities (4 from level 8, one more with Heart of the Sea) and 4
// blessings (bargains and Heart of the Sea take none). Full slots never stop
// new cards from appearing: upgrading a card you hold works as always, and
// taking a new one asks which held card of its group it replaces
// (NeedsReplace / Replace). The new card starts at rank 1; the replaced one is
// gone, with its evolution, but may be offered again later.
//
// A card's Apply(rank) writes its total effect at that rank into RunModifiers.
// RunCards keeps the ranks held this run and rebuilds RunModifiers from them
// after every pick, so effects never stack up by accident.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StarlitTides
{
    public enum CardKind { Blessing, Bargain, Gift, Ability, Evolution, Route }

    public enum Rarity { Common, Uncommon, Rare, Legendary, Mythic }

    /// <summary>What each rarity looks like and when it turns up.</summary>
    public static class Rarities
    {
        static readonly string[] names = { "Common", "Uncommon", "Rare", "Legendary", "Mythic" };
        static readonly Color[] colors =
        {
            new Color(0.78f, 0.82f, 0.88f),   // driftglass silver
            new Color(0.32f, 0.86f, 0.58f),   // sea green
            new Color(0.32f, 0.65f, 1f),      // tide blue
            new Color(1f, 0.72f, 0.3f),       // sunken gold
            new Color(1f, 0.45f, 0.82f),      // aurora rose (its frame shifts through the aurora)
        };
        static readonly int[] unlock = { 1, 2, 3, 6, 10 };

        // Chance of each tier (percent) for levels 2-5, 6-11 and 12+.
        static readonly float[][] table =
        {
            new[] { 50f, 32f, 18f, 0f, 0f },
            new[] { 34f, 30f, 23f, 10f, 3f },
            new[] { 22f, 28f, 28f, 16f, 6f },
        };

        public static string Name(Rarity r) { return names[(int)r]; }
        public static Color Color(Rarity r) { return colors[(int)r]; }
        /// <summary>The first level at which a card of this rarity can be offered.</summary>
        public static int Unlock(Rarity r) { return unlock[(int)r]; }

        /// <summary>The aurora colour a Mythic frame is showing at 'time' (offset per card).</summary>
        public static Color Aurora(float time, float offset = 0f)
        {
            // Sky blue -> violet -> rose and back: never the green or gold of the other tiers.
            float h = 0.74f + 0.17f * Mathf.Sin(time * 0.6f + offset);
            return UnityEngine.Color.HSVToRGB(h, 0.5f, 1f);
        }

        /// <summary>Tier weights at a level, with locked tiers at zero, before luck and pity.</summary>
        public static float[] TierWeights(int level)
        {
            float[] row = table[level < 6 ? 0 : level < 12 ? 1 : 2];
            float[] w = new float[5];
            for (int i = 0; i < 5; i++) w[i] = level >= unlock[i] ? row[i] : 0f;
            return w;
        }
    }

    public sealed class Card
    {
        public string id;
        public string name;
        public CardKind kind;
        public Rarity rarity;
        public int maxRank = 3;
        /// <summary>Takes no blessing slot (Heart of the Sea).</summary>
        public bool noSlot;
        /// <summary>Abilities: cast with a key. The others are passive and work by themselves.</summary>
        public bool active;
        /// <summary>One or two letters drawn in the card's emblem.</summary>
        public string glyph;
        public Color color;
        /// <summary>What the card does in total at a given rank.</summary>
        public Func<int, string> describe;
        /// <summary>Writes the total effect at a given rank into RunModifiers.</summary>
        public Action<int> apply;
        /// <summary>Optional one-off effect when the card is taken (gifts).</summary>
        public Action onTake;
        /// <summary>Evolutions: the ability that must be at its last rank...</summary>
        public string requiresAbility;
        /// <summary>...and the blessing that must be held.</summary>
        public string requiresBlessing;

        /// <summary>An active ability, or the evolution of one.</summary>
        public bool IsActive { get { return kind == CardKind.Evolution ? Cards.Find(requiresAbility).active : active; } }

        public Color RarityColor { get { return Rarities.Color(rarity); } }
    }

    public static class Cards
    {
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static string Pct(float f) { return Mathf.RoundToInt(f * 100f) + "%"; }
        static string Sec(float s) { return s.ToString("0.#") + " s"; }
        static float At(int r, params float[] v) { return v[Mathf.Clamp(r - 1, 0, v.Length - 1)]; }

        public const int BlessingSlots = 4;

        public static readonly Card[] All =
        {
            // ================================================================ abilities (AbilitySystem)
            new Card
            {
                id = "glow_trail", name = "Glow Trail", kind = CardKind.Ability, rarity = Rarity.Legendary, maxRank = 5, glyph = "GT", color = C(0.45f, 1f, 0.8f),
                describe = r => "Dashing near a hunter leaves glowing plankton for " + Sec(At(r, 6f, 6.5f, 7f, 7.5f, 8f)) + ". What swims into it is stunned for " + Sec(At(r, 1.5f, 1.65f, 1.8f, 1.95f, 2.1f)) + ". Every " + Sec(At(r, 16f, 14.5f, 13f, 11.5f, 10f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "firefly_lure", name = "Firefly Lure", kind = CardKind.Ability, rarity = Rarity.Common, maxRank = 5, glyph = "FF", color = C(0.85f, 1f, 0.45f),
                describe = r => "Every " + Sec(At(r, 7f, 6f, 5f, 4.5f, 4f)) + " a firefly fetches an orb you would miss, for half its light.",
                apply = r => { },
            },
            new Card
            {
                id = "wisp_orbit", name = "Wisp Orbit", kind = CardKind.Ability, rarity = Rarity.Uncommon, maxRank = 5, glyph = "WI", color = C(0.5f, 0.95f, 1f),
                describe = r => new[] { "2 slow wisps", "2 wisps", "2 fast wisps", "3 fast wisps", "3 swift wisps" }[r - 1] + " of light circle the boat and stun what they touch for " + Sec(At(r, 0.7f, 0.8f, 0.9f, 1f, 1.1f)) + ". Each wisp recharges in " + Sec(At(r, 20f, 19f, 18f, 17f, 16f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "starcall", name = "Starcall", kind = CardKind.Ability, rarity = Rarity.Uncommon, maxRank = 5, glyph = "SC", color = C(1f, 0.92f, 0.55f),
                describe = r => (r >= 5 ? "Two stars fall" : "A star falls") + " on a creature about to attack and stuns all within " + At(r, 3f, 3.4f, 3.8f, 4.2f, 4.8f) + " m for " + Sec(At(r, 1.3f, 1.4f, 1.5f, 1.65f, 1.8f)) + ". Every " + Sec(At(r, 24f, 23f, 22f, 21f, 20f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "paper_cranes", name = "Paper Cranes", kind = CardKind.Ability, rarity = Rarity.Common, maxRank = 5, glyph = "PC", color = C(1f, 0.95f, 0.85f),
                describe = r => "Every " + Sec(At(r, 20f, 19f, 18f, 17f, 16f)) + " the boat folds " + new[] { "a paper crane", "a paper crane", "2 paper cranes", "2 paper cranes", "3 paper cranes" }[r - 1] + (r >= 3 ? ". Each picks its own hunter and stuns it for " : " that flies to the nearest hunter and stuns it for ") + Sec(At(r, 0.6f, 0.65f, 0.7f, 0.8f, 0.9f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "lantern_flare", name = "Lantern Flare", kind = CardKind.Ability, rarity = Rarity.Uncommon, active = true, maxRank = 5, glyph = "FL", color = C(1f, 0.75f, 0.35f),
                describe = r => "Your lantern flares " + (r >= 5 ? "three times" : "twice") + ", stunning everything within " + At(r, 7.5f, 8f, 8.5f, 9.25f, 10f) + " m for " + Sec(At(r, 1.1f, 1.2f, 1.3f, 1.45f, 1.6f)) + ". Every " + Sec(At(r, 28f, 26f, 24f, 22f, 20f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "moonbeam", name = "Moonbeam", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "MB", color = C(0.75f, 0.85f, 1f),
                describe = r => "A column of moonlight sweeps the sea ahead" + (r >= 3 ? " and back again" : "") + ", stunning everything it crosses for " + Sec(At(r, 1.1f, 1.2f, 1.3f, 1.45f, 1.6f)) + ". Every " + Sec(At(r, 33f, 31f, 29f, 27f, 25f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "bubble_shield", name = "Bubble Shield", kind = CardKind.Ability, rarity = Rarity.Legendary, maxRank = 5, glyph = "BS", color = C(0.45f, 0.75f, 1f),
                describe = r => "A bubble blocks the next hit, then grows back in " + Sec(At(r, 40f, 36f, 32f, 28f, 24f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "siren_song", name = "Siren Song", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "SS", color = C(0.8f, 0.65f, 1f),
                describe = r => "A lullaby breaks off every attack around you. For " + Sec(At(r, 5f, 5.5f, 6f, 6.5f, 7f)) + " nothing within 18 m can start another. Every " + Sec(At(r, 25f, 23.5f, 22f, 20.5f, 19f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "lotus_bloom", name = "Lotus Bloom", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "LB", color = C(1f, 0.6f, 0.82f),
                describe = r => "A lotus opens round the boat for " + Sec(At(r, 3f, 3.4f, 3.8f, 4.2f, 4.6f)) + ". It draws in orbs and stuns what swims in for " + Sec(At(r, 1f, 1.15f, 1.3f, 1.45f, 1.6f)) + ". Every " + Sec(At(r, 25f, 23.5f, 22f, 20.5f, 19f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "breakwater", name = "Breakwater", kind = CardKind.Ability, rarity = Rarity.Rare, maxRank = 5, glyph = "BW", color = C(0.55f, 0.9f, 0.95f),
                describe = r => "The next loose rock or wreck to hit your boat bursts into " + At(r, 2f, 2f, 3f, 3f, 4f) + " orbs and does no harm. Every " + Sec(At(r, 30f, 27f, 24f, 21f, 18f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "whale_song", name = "Whale Song", kind = CardKind.Ability, rarity = Rarity.Legendary, active = true, maxRank = 5, glyph = "WS", color = C(0.55f, 0.8f, 1f),
                describe = r => "A spirit whale breaches beside you and stuns every creature within " + At(r, 18f, 19.5f, 21f, 22.5f, 24f) + " m for " + Sec(At(r, 2f, 2.2f, 2.4f, 2.6f, 2.8f)) + ", and any that come near in the next " + Sec(At(r, 3f, 3.5f, 4f, 4.5f, 5f)) + ". Every " + Sec(At(r, 30f, 28.5f, 27f, 25.5f, 24f)) + ".",
                apply = r => { },
            },

            // ================================================================ blessings
            new Card
            {
                id = "swift_sail", name = "Swift Sail", rarity = Rarity.Common, glyph = "S", color = C(0.45f, 0.85f, 1f),
                describe = r => "Your dash recharges " + Pct(0.18f * r) + " faster.",
                apply = r => RunModifiers.DashCooldownMul *= 1f - 0.18f * r,
            },
            new Card
            {
                id = "steady_hands", name = "Steady Hands", rarity = Rarity.Common, glyph = "H", color = C(1f, 0.7f, 0.35f),
                describe = r => "Combos last " + (0.5f * r).ToString("0.0") + " s longer between orbs.",
                apply = r => RunModifiers.ComboWindowAdd += 0.5f * r,
            },
            new Card
            {
                id = "bright_wake", name = "Bright Wake", rarity = Rarity.Common, glyph = "W", color = C(0.55f, 0.95f, 0.95f),
                describe = r => "+" + Pct(0.1f * r) + " score.",
                apply = r => RunModifiers.ScoreMul *= 1f + 0.1f * r,
            },
            new Card
            {
                id = "night_eyes", name = "Night Eyes", rarity = Rarity.Common, glyph = "N", color = C(0.7f, 0.85f, 1f),
                describe = r => "Creature attacks are telegraphed " + Pct(0.25f * r) + " longer.",
                apply = r => RunModifiers.TelegraphMul *= 1f + 0.25f * r,
            },
            new Card
            {
                id = "moon_magnet", name = "Moon Magnet", rarity = Rarity.Uncommon, glyph = "M", color = C(0.75f, 0.8f, 1f),
                describe = r => "Orbs within " + (1.5f + 1.5f * r).ToString("0.#") + " m drift into your boat.",
                apply = r => RunModifiers.MagnetRadius = Mathf.Max(RunModifiers.MagnetRadius, 1.5f + 1.5f * r),
            },
            new Card
            {
                id = "close_call", name = "Close Call", rarity = Rarity.Uncommon, glyph = "C", color = C(0.6f, 1f, 0.75f),
                describe = r => "Every near miss gives back " + Pct(0.02f * r) + " light.",
                apply = r => RunModifiers.NearMissLight += 0.02f * r,
            },
            new Card
            {
                id = "tidewalker", name = "Tidewalker", rarity = Rarity.Uncommon, glyph = "D", color = C(0.7f, 0.6f, 1f),
                describe = r => "Your dash keeps you untouchable " + (0.1f * r).ToString("0.0") + " s longer.",
                apply = r => RunModifiers.DashInvulnAdd += 0.1f * r,
            },
            new Card
            {
                id = "plankton_sense", name = "Plankton Sense", rarity = Rarity.Uncommon, glyph = "P", color = C(0.5f, 1f, 0.6f),
                describe = r => "+" + Pct(0.15f * r) + " XP.",
                apply = r => RunModifiers.XpMul *= 1f + 0.15f * r,
            },
            new Card
            {
                id = "lucky_current", name = "Lucky Current", rarity = Rarity.Uncommon, glyph = "LC", color = C(0.45f, 1f, 0.75f),
                describe = r => "Rare, Legendary and Mythic cards are " + Pct(0.15f * r) + " more likely.",
                apply = r => RunModifiers.Luck += 0.15f * r,
            },
            new Card
            {
                id = "deep_lantern", name = "Deep Lantern", rarity = Rarity.Rare, glyph = "L", color = C(1f, 0.82f, 0.45f),
                describe = r => "Your lantern holds " + Pct(0.15f * r) + " more light.",
                apply = r => RunModifiers.MaxLightAdd += 0.15f * r,
            },
            new Card
            {
                id = "thick_paper", name = "Thick Paper", rarity = Rarity.Rare, glyph = "T", color = C(0.9f, 0.75f, 0.6f),
                describe = r => "Hits cost " + Pct(0.1f * r) + " less light.",
                apply = r => RunModifiers.DamageTakenMul *= 1f - 0.1f * r,
            },
            new Card
            {
                id = "starfall", name = "Starfall", rarity = Rarity.Rare, glyph = "F", color = C(1f, 0.9f, 0.4f),
                describe = r => "Golden stars fall " + Pct(0.2f * r) + " more often. Starburst lasts " + (1.5f * r).ToString("0.#") + " s longer.",
                apply = r => { RunModifiers.GoldenStarMul *= 1f - 0.2f * r; RunModifiers.StarburstAdd += 1.5f * r; },
            },
            new Card
            {
                id = "echo_lantern", name = "Echo Lantern", rarity = Rarity.Legendary, glyph = "EL", color = C(1f, 0.8f, 0.55f),
                describe = r => "After an ability fires, there is a " + Pct(At(r, 0.1f, 0.15f, 0.2f)) + " chance it recharges at once.",
                apply = r => RunModifiers.EchoChance = Mathf.Max(RunModifiers.EchoChance, At(r, 0.1f, 0.15f, 0.2f)),
            },
            new Card
            {
                id = "second_wind", name = "Second Wind", rarity = Rarity.Legendary, maxRank = 1, glyph = "2W", color = C(1f, 0.85f, 0.6f),
                describe = r => "Once per zone, when your lantern would go out, it relights to 30% and you are untouchable for 2 s.",
                apply = r => RunModifiers.SecondWind = true,
            },
            new Card
            {
                id = "heart_of_the_sea", name = "Heart of the Sea", rarity = Rarity.Mythic, maxRank = 1, noSlot = true, glyph = "HS", color = C(0.55f, 1f, 0.95f),
                describe = r => "Opens one more ability slot. Takes no blessing slot.",
                apply = r => { },
            },

            // ================================================================ bargains
            new Card
            {
                id = "moonlit_gamble", name = "Moonlit Gamble", kind = CardKind.Bargain, rarity = Rarity.Rare, maxRank = 1, glyph = "G", color = C(1f, 0.45f, 0.6f),
                describe = r => "+40% score, but orbs give back 20% less light.",
                apply = r => { RunModifiers.ScoreMul *= 1.4f; RunModifiers.OrbLightMul *= 0.8f; },
            },
            new Card
            {
                id = "reckless_current", name = "Reckless Current", kind = CardKind.Bargain, rarity = Rarity.Rare, maxRank = 1, glyph = "R", color = C(1f, 0.5f, 0.35f),
                describe = r => "The sea runs 15% faster (more distance, less light lost per metre), but hits cost 20% more light.",
                apply = r => { RunModifiers.TideMul *= 1.15f; RunModifiers.DamageTakenMul *= 1.2f; },
            },
            new Card
            {
                id = "blood_moon", name = "Blood Moon", kind = CardKind.Bargain, rarity = Rarity.Legendary, maxRank = 1, glyph = "BM", color = C(1f, 0.35f, 0.35f),
                describe = r => "Abilities recharge 30% faster, but your light fades 20% faster.",
                apply = r => { RunModifiers.AbilityHaste *= 1.3f; RunModifiers.DrainMul *= 1.2f; },
            },

            // ================================================================ evolutions (AbilitySystem), all Mythic
            new Card
            {
                id = "supernova", name = "Supernova", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "SN", color = C(1f, 0.9f, 0.6f),
                requiresAbility = "lantern_flare", requiresBlessing = "deep_lantern",
                describe = r => "Lantern Flare becomes a blinding nova. Its three flares reach 18 m and stun for 2.2 s, and the first to catch a creature gives you 10% light.",
                apply = r => { },
            },
            new Card
            {
                id = "constellation", name = "Constellation", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "CO", color = C(0.7f, 0.95f, 1f),
                requiresAbility = "wisp_orbit", requiresBlessing = "moon_magnet",
                describe = r => "Six wisps, joined by threads of light, that recharge in 9 s. Anything that crosses a thread is stunned.",
                apply = r => { },
            },
            new Card
            {
                id = "meteor_shower", name = "Meteor Shower", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "MS", color = C(1f, 0.85f, 0.45f),
                requiresAbility = "starcall", requiresBlessing = "starfall",
                describe = r => "Starcall drops four stars, each on its own hunter, twice as often. During Starburst, stars rain on every hunter in sight.",
                apply = r => { },
            },
            new Card
            {
                id = "nautilus_shell", name = "Nautilus Shell", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "NS", color = C(1f, 0.8f, 0.85f),
                requiresAbility = "bubble_shield", requiresBlessing = "thick_paper",
                describe = r => "The bubble holds two charges, and every blocked hit bursts into a flare that stuns everything nearby.",
                apply = r => { },
            },
            new Card
            {
                id = "full_moon", name = "Full Moon", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "FM", color = C(0.85f, 0.9f, 1f),
                requiresAbility = "moonbeam", requiresBlessing = "bright_wake",
                describe = r => "Two wider moonbeams sweep in from both sides, cross in front of you and sweep back.",
                apply = r => { },
            },
            new Card
            {
                id = "comet_tail", name = "Comet Tail", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "CT", color = C(0.55f, 1f, 0.85f),
                requiresAbility = "glow_trail", requiresBlessing = "tidewalker",
                describe = r => "Your boat always leaves a trail of glowing plankton, and dash trails are bigger and last 9 s.",
                apply = r => { },
            },
            new Card
            {
                id = "firefly_crown", name = "Firefly Crown", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "FC", color = C(0.9f, 1f, 0.5f),
                requiresAbility = "firefly_lure", requiresBlessing = "moon_magnet",
                describe = r => "A crown of fireflies fetches two orbs at a time from further away, twice as often, for their full light.",
                apply = r => { },
            },
            new Card
            {
                id = "thousand_cranes", name = "Thousand Cranes", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "TC", color = C(1f, 0.9f, 0.8f),
                requiresAbility = "paper_cranes", requiresBlessing = "swift_sail",
                describe = r => "Paper Cranes fly twice as often, and every dash sends a flock of five cranes at the hunters around you.",
                apply = r => { },
            },
            new Card
            {
                id = "leviathan_lullaby", name = "Leviathan Lullaby", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "LL", color = C(0.85f, 0.7f, 1f),
                requiresAbility = "siren_song", requiresBlessing = "night_eyes",
                describe = r => "Siren Song puts the sea to sleep: every creature within 24 m is stunned for 2 s, and none can attack for 9 s.",
                apply = r => { },
            },
            new Card
            {
                id = "maelstrom", name = "Maelstrom", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "MA", color = C(0.4f, 0.9f, 1f),
                requiresAbility = "lotus_bloom", requiresBlessing = "close_call",
                describe = r => "The lotus opens twice as wide and for 6 s: a maelstrom of petals that stuns creatures and draws in orbs from 9 m.",
                apply = r => { },
            },
            new Card
            {
                id = "icebreaker", name = "Icebreaker", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "IB", color = C(0.75f, 0.95f, 1f),
                requiresAbility = "breakwater", requiresBlessing = "thick_paper",
                describe = r => "Breakwater comes twice as often and its chunks stun creatures within 7 m. Dash into a rock to smash it at any time.",
                apply = r => { },
            },
            new Card
            {
                id = "sky_whale", name = "Sky Whale", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "SW", color = C(0.65f, 0.85f, 1f),
                requiresAbility = "whale_song", requiresBlessing = "echo_lantern",
                describe = r => "Whale Song comes 25% more often, and the whale swims up into the sky and drops a star on each of the next five attackers.",
                apply = r => { },
            },
        };

        /// <summary>Offered only when there aren't enough other cards left.</summary>
        public static readonly Card Feast = new Card
        {
            id = "plankton_feast", name = "Plankton Feast", kind = CardKind.Gift, rarity = Rarity.Common, maxRank = 9999, glyph = "+", color = C(0.4f, 1f, 0.9f),
            describe = r => "Restore 20% light.",
            apply = r => { },
            onTake = () =>
            {
                GameManager game = GameManager.Instance;
                if (game != null && game.lightMeter != null) game.lightMeter.Add(0.2f);
            },
        };

        /// <summary>The evolution an ability can become (or null).</summary>
        public static Card EvolutionOf(string abilityId)
        {
            foreach (Card c in All) if (c.kind == CardKind.Evolution && c.requiresAbility == abilityId) return c;
            return null;
        }

        public static Card Find(string id)
        {
            foreach (Card c in All) if (c.id == id) return c;
            return id == Feast.id ? Feast : null;
        }
    }

    /// <summary>The cards held this run.</summary>
    public static class RunCards
    {
        static readonly Dictionary<string, int> ranks = new Dictionary<string, int>();
        static readonly List<string> order = new List<string>();   // in the order they were first taken
        static readonly Dictionary<string, int> keys = new Dictionary<string, int>();   // active abilities: which key casts each
        static int pity;   // offers in a row with nothing Rare or better

        public static event Action OnChanged;

        public static int Rank(Card card) { int r; return card != null && ranks.TryGetValue(card.id, out r) ? r : 0; }

        /// <summary>The key (0 = the first) that casts an active ability, or the one it would get. An ability
        /// keeps its key for as long as it is held; an evolution has its ability's. -1 for anything else.</summary>
        public static int KeyOf(Card card)
        {
            if (card == null || !card.IsActive) return -1;
            int key;
            if (keys.TryGetValue(card.kind == CardKind.Evolution ? card.requiresAbility : card.id, out key)) return key;
            for (key = 0; key < StarlitInput.AbilityKeys; key++) if (!keys.ContainsValue(key)) return key;
            return -1;
        }

        /// <summary>Held cards (blessings and bargains), in the order they were taken.</summary>
        public static IEnumerable<KeyValuePair<Card, int>> Held
        {
            get
            {
                foreach (string id in order)
                {
                    Card c = Cards.Find(id);
                    if (c != null && c.kind != CardKind.Gift) yield return new KeyValuePair<Card, int>(c, ranks[id]);
                }
            }
        }

        /// <summary>Ability slots at a level: 3, a 4th from level 8, one more with Heart of the Sea.</summary>
        public static int AbilitySlots(int level)
        {
            return 3 + (level >= LevelSystem.UnlockSlotLevel ? 1 : 0) + Rank(Cards.Find("heart_of_the_sea"));
        }

        /// <summary>Held cards of a slot group (abilities, or blessings that take a slot).</summary>
        public static List<Card> HeldIn(CardKind kind)
        {
            var list = new List<Card>();
            foreach (KeyValuePair<Card, int> held in Held)
                if (held.Key.kind == kind && !held.Key.noSlot) list.Add(held.Key);
            return list;
        }

        /// <summary>True if a new card of this kind would fit without replacing one.</summary>
        public static bool HasFreeSlot(CardKind kind, int level)
        {
            if (kind == CardKind.Ability) return HeldIn(CardKind.Ability).Count < AbilitySlots(level);
            if (kind == CardKind.Blessing) return HeldIn(CardKind.Blessing).Count < Cards.BlessingSlots;
            return true;
        }

        /// <summary>The held cards a new card would have to replace (its group's slots are full), or null.</summary>
        public static List<Card> NeedsReplace(Card card, int level)
        {
            if (card == null || Rank(card) > 0 || card.noSlot) return null;
            if (card.kind != CardKind.Ability && card.kind != CardKind.Blessing) return null;
            if (HasFreeSlot(card.kind, level)) return null;
            List<Card> held = HeldIn(card.kind);
            return held.Count > 0 ? held : null;
        }

        public static void Clear()
        {
            ranks.Clear();
            order.Clear();
            keys.Clear();
            pity = 0;
            if (OnChanged != null) OnChanged();
        }

        public static void Take(Card card)
        {
            if (card == null) return;
            if (card.kind != CardKind.Gift)
            {
                int r = Rank(card);
                if (r >= card.maxRank) return;
                if (r == 0) order.Add(card.id);
                if (r == 0 && card.active) keys[card.id] = KeyOf(card);
                ranks[card.id] = r + 1;
                Rebuild();
            }
            if (card.onTake != null) card.onTake();
            if (OnChanged != null) OnChanged();
        }

        /// <summary>Gives up 'old' (and its evolution) and takes 'card' at rank 1 in its place.</summary>
        public static void Replace(Card old, Card card)
        {
            if (old != null && ranks.ContainsKey(old.id))
            {
                ranks.Remove(old.id);
                order.Remove(old.id);
                int key;
                if (keys.TryGetValue(old.id, out key)) { keys.Remove(old.id); if (card.active) keys[card.id] = key; }   // the new one takes over its key
                Card evolution = old.kind == CardKind.Ability ? Cards.EvolutionOf(old.id) : null;
                if (evolution != null && ranks.ContainsKey(evolution.id)) { ranks.Remove(evolution.id); order.Remove(evolution.id); }
            }
            Take(card);   // rebuilds and tells everyone
        }

        /// <summary>Recomputes every run modifier from the cards held.</summary>
        public static void Rebuild()
        {
            RunModifiers.Reset();
            foreach (KeyValuePair<string, int> pair in ranks)
            {
                Card c = Cards.Find(pair.Key);
                if (c != null && c.apply != null) c.apply(pair.Value);
            }
        }

        static bool EvolutionReady(Card c)
        {
            Card ability = Cards.Find(c.requiresAbility);
            return ability != null && Rank(ability) >= ability.maxRank && Rank(Cards.Find(c.requiresBlessing)) > 0;
        }

        /// <summary>Three (or 'count') different cards to choose from, laid out from Common to Mythic.</summary>
        public static List<Card> Offer(int count, int level)
        {
            var offer = new List<Card>();

            // An evolution that is ready always comes first (one per offer; any others come next time).
            foreach (Card c in Cards.All)
                if (c.kind == CardKind.Evolution && Rank(c) == 0 && EvolutionReady(c)) { offer.Add(c); break; }

            // Candidates, by tier. Upgrades of held cards are twice as likely, so builds come together.
            var pool = new List<Card>();
            var weights = new List<float>();
            foreach (Card c in Cards.All)
            {
                if (c.kind == CardKind.Evolution || c.kind == CardKind.Route || c.kind == CardKind.Gift) continue;
                int r = Rank(c);
                if (r >= c.maxRank) continue;
                if (r == 0 && level < Rarities.Unlock(c.rarity)) continue;
                float w = r > 0 ? 2f : 1f;
                if (c.kind == CardKind.Ability) w *= 1.15f;
                if (c.kind == CardKind.Bargain) w *= 0.6f;
                pool.Add(c);
                weights.Add(w);
            }

            bool needAbility = HeldIn(CardKind.Ability).Count == 0;   // until you have an ability, every offer includes one
            bool bargain = false;
            int guard = 0;
            while (offer.Count < count && pool.Count > 0 && guard++ < 40)
            {
                float[] tiers = Rarities.TierWeights(level);
                for (int t = (int)Rarity.Rare; t < 5; t++) tiers[t] *= 1f + RunModifiers.Luck;
                if (level >= Rarities.Unlock(Rarity.Rare)) tiers[(int)Rarity.Rare] += pity * 6f;

                // Only tiers that still have a card that may be picked.
                float total = 0f;
                for (int t = 0; t < 5; t++)
                {
                    bool any = false;
                    for (int i = 0; i < pool.Count && !any; i++) any = (int)pool[i].rarity == t && Allowed(pool[i], needAbility, bargain);
                    if (!any) tiers[t] = 0f;
                    total += tiers[t];
                }
                if (total <= 0f)
                {
                    // Nothing in the table's tiers: fall back to any allowed card.
                    if (needAbility) { needAbility = false; continue; }
                    for (int t = 0; t < 5; t++)
                        for (int i = 0; i < pool.Count; i++) if ((int)pool[i].rarity == t && Allowed(pool[i], false, bargain)) { tiers[t] = 1f; total += 1f; break; }
                    if (total <= 0f) break;
                }
                float roll = GameRandom.Offers.Value * total;
                int tier = 4;
                for (int t = 0; t < 5; t++) { if (tiers[t] <= 0f) continue; tier = t; roll -= tiers[t]; if (roll <= 0f) break; }

                float sum = 0f;
                for (int i = 0; i < pool.Count; i++) if ((int)pool[i].rarity == tier && Allowed(pool[i], needAbility, bargain)) sum += weights[i];
                if (sum <= 0f) { needAbility = false; continue; }
                float pickRoll = GameRandom.Offers.Value * sum;
                int pick = -1;
                for (int i = 0; i < pool.Count; i++)
                {
                    if ((int)pool[i].rarity != tier || !Allowed(pool[i], needAbility, bargain)) continue;
                    pick = i;
                    pickRoll -= weights[i];
                    if (pickRoll <= 0f) break;
                }
                if (pick < 0) break;
                Card chosen = pool[pick];
                pool.RemoveAt(pick);
                weights.RemoveAt(pick);
                needAbility = false;
                if (chosen.kind == CardKind.Bargain) bargain = true;
                offer.Add(chosen);
            }
            if (offer.Count < count && !offer.Contains(Cards.Feast)) offer.Add(Cards.Feast);

            bool lucky = false;
            foreach (Card c in offer) if (c.rarity >= Rarity.Rare) lucky = true;
            pity = lucky ? 0 : pity + 1;
            return offer.OrderBy(c => (int)c.rarity).ToList();
        }

        static bool Allowed(Card c, bool needAbility, bool bargainTaken)
        {
            if (needAbility && c.kind != CardKind.Ability) return false;
            if (bargainTaken && c.kind == CardKind.Bargain) return false;
            return true;
        }
    }
}
