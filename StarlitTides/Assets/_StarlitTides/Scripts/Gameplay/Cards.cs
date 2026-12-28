// Cards: what a level-up can give you.
//
//   Ability   a light ability with up to 5 ranks (AbilitySystem). An active one waits
//             for its key; a passive one works by itself. The card says which
//   Blessing  a lasting upgrade with up to 3 ranks (each rank adds to it)
//   Bargain   a strong upside with a real downside; one rank. Never among a level's
//             cards: bargains have an offer of their own after each zone (RouteChoice)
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
        /// <summary>Optional one-off effect when the card is taken (gifts, Moonlit Gamble).</summary>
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
        static string Sec2(float s) { return s.ToString("0.##") + " s"; }
        static float At(int r, params float[] v) { return v[Mathf.Clamp(r - 1, 0, v.Length - 1)]; }

        public const int BlessingSlots = 4;

        public static readonly Card[] All =
        {
            // ================================================================ abilities (AbilitySystem): one job each
            new Card
            {
                id = "firefly_lure", name = "Firefly Lure", kind = CardKind.Ability, rarity = Rarity.Common, maxRank = 5, glyph = "FF", color = C(0.85f, 1f, 0.45f),
                describe = r => "A firefly fetches an orb you missed, for " + Pct(At(r, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f)) + " of its light. Every 22 s.",
                apply = r => { },
            },
            new Card
            {
                id = "moonbeam", name = "Moonbeam", kind = CardKind.Ability, rarity = Rarity.Common, maxRank = 5, glyph = "MB", color = C(0.75f, 0.85f, 1f),
                describe = r => "After a hit, moonlight falls on the sea ahead. Reach it to win back " + Pct(At(r, 0.2f, 0.225f, 0.25f, 0.275f, 0.3f)) + " of the light you lost. Every " + Sec(At(r, 40f, 37f, 34f, 31f, 28f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "starcall", name = "Starcall", kind = CardKind.Ability, rarity = Rarity.Common, maxRank = 5, glyph = "SC", color = C(0.45f, 0.7f, 1f),
                describe = r => "A blue star falls ahead. Catch it and your other abilities get " + Pct(At(r, 0.2f, 0.225f, 0.25f, 0.275f, 0.3f)) + " of their recharge back. Every " + Sec(At(r, 50f, 47.5f, 45f, 42.5f, 40f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "bottled_light", name = "Bottled Light", kind = CardKind.Ability, rarity = Rarity.Common, active = true, maxRank = 5, glyph = "BL", color = C(1f, 0.8f, 0.4f),
                describe = r => "With a full lantern, half of what orbs spill fills a bottle. Pour it out when you need light. Holds " + (100f * At(r, 0.1f, 0.125f, 0.15f, 0.175f, 0.2f)).ToString("0.#") + "%.",
                apply = r => { },
            },
            new Card
            {
                id = "lantern_flare", name = "Lantern Flare", kind = CardKind.Ability, rarity = Rarity.Uncommon, active = true, maxRank = 5, glyph = "FL", color = C(1f, 0.75f, 0.35f),
                describe = r => "A burst of light throws back creatures and loose rocks within " + At(r, 8f, 8.5f, 9f, 9.5f, 10f).ToString("0.#") + " m. Every " + Sec(At(r, 28f, 26.5f, 25f, 23.5f, 22f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "lotus_bloom", name = "Lotus Bloom", kind = CardKind.Ability, rarity = Rarity.Uncommon, maxRank = 5, glyph = "LB", color = C(1f, 0.6f, 0.82f),
                describe = r => "A lotus opens across the lane. Reach it for " + (100f * At(r, 0.06f, 0.065f, 0.07f, 0.075f, 0.08f)).ToString("0.#") + "%" + " light. Every " + Sec(At(r, 60f, 57f, 54f, 51f, 48f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "wisp_orbit", name = "Wisp Orbit", kind = CardKind.Ability, rarity = Rarity.Rare, maxRank = 5, glyph = "WI", color = C(0.5f, 0.95f, 1f),
                describe = r => new[] { "2 slow wisps", "2 wisps", "2 fast wisps", "3 fast wisps", "3 swift wisps" }[r - 1] + " circle the boat and stun what they touch. Each recharges in " + Sec(At(r, 24f, 22f, 20f, 18f, 16f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "glow_trail", name = "Glow Trail", kind = CardKind.Ability, rarity = Rarity.Rare, maxRank = 5, glyph = "GT", color = C(0.45f, 1f, 0.8f),
                describe = r => "Dashing near a hunter leaves glowing plankton for " + Sec(At(r, 6f, 6.5f, 7f, 7.5f, 8f)) + ". It stuns the first " + (r >= 4 ? "four" : "three") + " hunters to swim in. Every " + Sec(At(r, 16f, 15.5f, 15f, 14f, 13f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "breakwater", name = "Breakwater", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "BW", color = C(0.55f, 0.9f, 0.95f),
                describe = r => "Smash through rocks and wrecks for " + Sec2(At(r, 2f, 2.25f, 2.5f, 2.75f, 3f)) + ". Creatures still hurt. Every " + Sec(At(r, 44f, 41.5f, 39f, 36.5f, 34f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "paper_double", name = "Paper Double", kind = CardKind.Ability, rarity = Rarity.Rare, maxRank = 5, glyph = "PD", color = C(1f, 0.95f, 0.85f),
                describe = r => "Dash near a hunter to leave a paper boat behind. The next attack goes for that instead. Every " + Sec(At(r, 18f, 16.5f, 15f, 13.5f, 12f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "siren_song", name = "Siren Song", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "SS", color = C(0.8f, 0.65f, 1f),
                describe = r => "Charm a hunter for " + Sec(At(r, 8f, 9f, 10f, 11f, 12f)) + ". It swims with you and takes the next creature attack. Every " + Sec(At(r, 38f, 35.5f, 33f, 30.5f, 28f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "moon_mirror", name = "Moon Mirror", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "MM", color = C(0.72f, 0.85f, 1f),
                describe = r => "Cast just before an attack lands to turn it back (" + At(r, 0.3f, 0.325f, 0.35f, 0.375f, 0.4f).ToString("0.###") + " s window). Not for rocks. Every " + Sec(At(r, 36f, 34f, 32f, 30f, 28f)) + ", half that if it works.",
                apply = r => { },
            },
            new Card
            {
                id = "dark_lantern", name = "Dark Lantern", kind = CardKind.Ability, rarity = Rarity.Rare, active = true, maxRank = 5, glyph = "DL", color = C(0.5f, 0.58f, 1f),
                describe = r => "Shut your lantern for " + Sec2(At(r, 2.5f, 2.75f, 3f, 3.25f, 3.5f)) + ". Attacks go for where you were last seen, but orbs give no light. Every " + Sec(At(r, 38f, 36f, 34f, 32f, 30f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "little_mimic", name = "Little Mimic", kind = CardKind.Ability, rarity = Rarity.Rare, maxRank = 5, glyph = "LM", color = C(0.95f, 0.5f, 0.8f),
                describe = r => "A tame mimic learns the active ability you just used. At the next trouble it repeats it at " + Pct(At(r, 0.5f, 0.55f, 0.6f, 0.65f, 0.7f)) + " strength. Every " + Sec(At(r, 40f, 37.5f, 35f, 32.5f, 30f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "bubble_shield", name = "Bubble Shield", kind = CardKind.Ability, rarity = Rarity.Legendary, maxRank = 5, glyph = "BS", color = C(0.45f, 0.75f, 1f),
                describe = r => "A bubble blocks one hit of any kind, then grows back in " + Sec(At(r, 110f, 101f, 92f, 83f, 75f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "whale_leap", name = "Whale Leap", kind = CardKind.Ability, rarity = Rarity.Legendary, active = true, maxRank = 5, glyph = "WL", color = C(0.55f, 0.8f, 1f),
                describe = r => "A whale carries you over everything for " + Sec2(At(r, 3f, 3.15f, 3.3f, 3.45f, 3.6f)) + ". No orbs up there. Every " + Sec(At(r, 45f, 42.5f, 40f, 38f, 36f)) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "tide_memory", name = "Tide Memory", kind = CardKind.Ability, rarity = Rarity.Legendary, active = true, maxRank = 5, glyph = "TM", color = C(0.72f, 0.6f, 1f),
                describe = r => "Go back to where you were 3 s ago, and win back the light hits cost you since. Every " + Sec(At(r, 90f, 84f, 78f, 71f, 65f)) + ".",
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
                id = "last_ember", name = "Last Ember", rarity = Rarity.Common, glyph = "E", color = C(1f, 0.55f, 0.3f),
                describe = r => "Below " + Pct(RunModifiers.EmberBelow) + " light, orbs give " + Pct(0.15f * r) + " more light.",
                apply = r => RunModifiers.EmberOrbAdd += 0.15f * r,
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
                describe = r => "Take two more cards now. After that, every level offers 2 cards, not 3.",
                apply = r => RunModifiers.OfferSize = 2,
                onTake = () => { if (LevelSystem.Instance != null) LevelSystem.Instance.GrantExtraPicks(2); },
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

            // ================================================================ evolutions (AbilitySystem), all Mythic: more of the same job
            new Card
            {
                id = "firefly_crown", name = "Firefly Crown", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "FC", color = C(0.9f, 1f, 0.5f),
                requiresAbility = "firefly_lure", requiresBlessing = "moon_magnet",
                describe = r => "Two fireflies fetch missed orbs, from further away, for all their light. Every 16 s.",
                apply = r => { },
            },
            new Card
            {
                id = "full_moon", name = "Full Moon", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "FM", color = C(0.85f, 0.9f, 1f),
                requiresAbility = "moonbeam", requiresBlessing = "last_ember",
                describe = r => "Moonbeam wins back half the light you lost, and is ready again in 18 s.",
                apply = r => { },
            },
            new Card
            {
                id = "meteor_shower", name = "Meteor Shower", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "MS", color = C(0.5f, 0.75f, 1f),
                requiresAbility = "starcall", requiresBlessing = "starfall",
                describe = r => "Two blue stars fall, one on each side of you. Each gives back 40% of every recharge. Every 28 s.",
                apply = r => { },
            },
            new Card
            {
                id = "bottled_dawn", name = "Bottled Dawn", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "BD", color = C(1f, 0.72f, 0.5f),
                requiresAbility = "bottled_light", requiresBlessing = "steady_hands",
                describe = r => "The bottle keeps all the light that orbs spill, and holds 30%.",
                apply = r => { },
            },
            new Card
            {
                id = "supernova", name = "Supernova", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "SN", color = C(1f, 0.9f, 0.6f),
                requiresAbility = "lantern_flare", requiresBlessing = "deep_lantern",
                describe = r => "Lantern Flare reaches 18 m, throws harder, and a second wave follows the first.",
                apply = r => { },
            },
            new Card
            {
                id = "maelstrom", name = "Maelstrom", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "MA", color = C(0.4f, 0.9f, 1f),
                requiresAbility = "lotus_bloom", requiresBlessing = "close_call",
                describe = r => "The lotus spins a whirl of petals 6.5 m wide. Touch any of it for 15% light. Every 36 s.",
                apply = r => { },
            },
            new Card
            {
                id = "constellation", name = "Constellation", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "CO", color = C(0.7f, 0.95f, 1f),
                requiresAbility = "wisp_orbit", requiresBlessing = "moon_magnet",
                describe = r => "Six wisps that recharge in 12 s, joined by threads of light that stun what crosses them.",
                apply = r => { },
            },
            new Card
            {
                id = "comet_tail", name = "Comet Tail", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "CT", color = C(0.55f, 1f, 0.85f),
                requiresAbility = "glow_trail", requiresBlessing = "tidewalker",
                describe = r => "The plankton spreads wider, lasts 9 s and stuns seven hunters for 3.5 s. Every 11 s.",
                apply = r => { },
            },
            new Card
            {
                id = "icebreaker", name = "Icebreaker", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "IB", color = C(0.75f, 0.95f, 1f),
                requiresAbility = "breakwater", requiresBlessing = "thick_paper",
                describe = r => "Breakwater lasts 5 s and recharges in 28 s. Every dash smashes through rocks too.",
                apply = r => { },
            },
            new Card
            {
                id = "paper_fleet", name = "Paper Fleet", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "PF", color = C(1f, 0.9f, 0.8f),
                requiresAbility = "paper_double", requiresBlessing = "swift_sail",
                describe = r => "A dash leaves three paper boats, and each fools a hunter of its own. Every 11 s.",
                apply = r => { },
            },
            new Card
            {
                id = "leviathan_lullaby", name = "Leviathan Lullaby", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "LL", color = C(0.85f, 0.7f, 1f),
                requiresAbility = "siren_song", requiresBlessing = "night_eyes",
                describe = r => "Charms three hunters within 24 m for 14 s, and each takes an attack for you. Every 26 s.",
                apply = r => { },
            },
            new Card
            {
                id = "eclipse", name = "Eclipse", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "EC", color = C(1f, 0.85f, 0.65f),
                requiresAbility = "moon_mirror", requiresBlessing = "night_eyes",
                describe = r => "A 0.5 s window, and the mirror stands one more second after a parry. Every 22 s, half that if it works.",
                apply = r => { },
            },
            new Card
            {
                id = "midnight_sail", name = "Midnight Sail", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "MI", color = C(0.55f, 0.5f, 1f),
                requiresAbility = "dark_lantern", requiresBlessing = "swift_sail",
                describe = r => "The lantern stays shut for 4.5 s, and orbs still give their light. Every 20 s.",
                apply = r => { },
            },
            new Card
            {
                id = "perfect_mimic", name = "Perfect Mimic", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "PM", color = C(1f, 0.6f, 0.9f),
                requiresAbility = "little_mimic", requiresBlessing = "lucky_current",
                describe = r => "The mimic repeats your active abilities at full strength. Every 24 s.",
                apply = r => { },
            },
            new Card
            {
                id = "nautilus_shell", name = "Nautilus Shell", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "NS", color = C(1f, 0.8f, 0.85f),
                requiresAbility = "bubble_shield", requiresBlessing = "thick_paper",
                describe = r => "The bubble blocks two hits, and each grows back in 55 s.",
                apply = r => { },
            },
            new Card
            {
                id = "sky_whale", name = "Sky Whale", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "SW", color = C(0.65f, 0.85f, 1f),
                requiresAbility = "whale_leap", requiresBlessing = "echo_lantern",
                describe = r => "The whale flies for 5 s and gathers the orbs it passes over. Every 32 s.",
                apply = r => { },
            },
            new Card
            {
                id = "turning_tide", name = "Turning Tide", kind = CardKind.Evolution, rarity = Rarity.Mythic, maxRank = 1, glyph = "TT", color = C(0.8f, 0.65f, 1f),
                requiresAbility = "tide_memory", requiresBlessing = "plankton_sense",
                describe = r => "Go back 5 s instead of 3, and win back what hits cost you in that time. Every 50 s.",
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

        /// <summary>Up to 'count' bargains not struck yet, of the rarities open at this level (none left: an empty list).</summary>
        public static List<Card> OfferBargains(int count, int level)
        {
            var open = new List<Card>();
            foreach (Card c in Cards.All)
                if (c.kind == CardKind.Bargain && Rank(c) == 0 && level >= Rarities.Unlock(c.rarity)) open.Add(c);
            while (open.Count > count) open.RemoveAt(GameRandom.Offers.Range(0, open.Count));
            return open.OrderBy(c => (int)c.rarity).ToList();
        }

        /// <summary>Three (or 'count') different cards to choose from, laid out from Common to Mythic. No bargains.
        /// 'avoid': the offer being drawn again (Blank Page), whose cards don't come back, ready evolutions apart.</summary>
        public static List<Card> Offer(int count, int level, List<Card> avoid = null)
        {
            var offer = new List<Card>();

            // An evolution that is ready always comes first (one per offer; any others come next time).
            foreach (Card c in Cards.All)
                if (c.kind == CardKind.Evolution && Rank(c) == 0 && EvolutionReady(c)) { offer.Add(c); break; }

            // Candidates, by tier. Upgrades of held cards are 3 times as likely, so builds come together.
            var pool = new List<Card>();
            var weights = new List<float>();
            foreach (Card c in Cards.All)
            {
                if (c.kind == CardKind.Evolution || c.kind == CardKind.Route || c.kind == CardKind.Gift || c.kind == CardKind.Bargain) continue;
                int r = Rank(c);
                if (r >= c.maxRank || (avoid != null && avoid.Contains(c))) continue;
                if (r == 0 && level < Rarities.Unlock(c.rarity)) continue;
                if (r == 0 && c.id == "starcall" && HeldIn(CardKind.Ability).All(a => a.id == "bottled_light")) continue;   // it needs an ability with a recharge to feed
                if (r == 0 && c.id == "little_mimic" && !HeldIn(CardKind.Ability).Any(a => a.active)) continue;   // and the mimic one to copy
                float w = r > 0 ? 3f : 1f;
                if (c.kind == CardKind.Ability) w *= 1.15f;
                pool.Add(c);
                weights.Add(w);
            }

            if (avoid != null && offer.Count + pool.Count < count) return Offer(count, level);   // too few others left

            bool needAbility = HeldIn(CardKind.Ability).Count == 0;   // until you have an ability, every offer includes one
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
                    for (int i = 0; i < pool.Count && !any; i++) any = (int)pool[i].rarity == t && Allowed(pool[i], needAbility);
                    if (!any) tiers[t] = 0f;
                    total += tiers[t];
                }
                if (total <= 0f)
                {
                    // Nothing in the table's tiers: fall back to any allowed card.
                    if (needAbility) { needAbility = false; continue; }
                    for (int t = 0; t < 5; t++)
                        for (int i = 0; i < pool.Count; i++) if ((int)pool[i].rarity == t) { tiers[t] = 1f; total += 1f; break; }
                    if (total <= 0f) break;
                }
                float roll = GameRandom.Offers.Value * total;
                int tier = 4;
                for (int t = 0; t < 5; t++) { if (tiers[t] <= 0f) continue; tier = t; roll -= tiers[t]; if (roll <= 0f) break; }

                float sum = 0f;
                for (int i = 0; i < pool.Count; i++) if ((int)pool[i].rarity == tier && Allowed(pool[i], needAbility)) sum += weights[i];
                if (sum <= 0f) { needAbility = false; continue; }
                float pickRoll = GameRandom.Offers.Value * sum;
                int pick = -1;
                for (int i = 0; i < pool.Count; i++)
                {
                    if ((int)pool[i].rarity != tier || !Allowed(pool[i], needAbility)) continue;
                    pick = i;
                    pickRoll -= weights[i];
                    if (pickRoll <= 0f) break;
                }
                if (pick < 0) break;
                Card chosen = pool[pick];
                pool.RemoveAt(pick);
                weights.RemoveAt(pick);
                needAbility = false;
                offer.Add(chosen);
            }
            if (offer.Count < count && !offer.Contains(Cards.Feast)) offer.Add(Cards.Feast);

            bool lucky = false;
            foreach (Card c in offer) if (c.rarity >= Rarity.Rare) lucky = true;
            pity = lucky ? 0 : pity + 1;
            return offer.OrderBy(c => (int)c.rarity).ToList();
        }

        static bool Allowed(Card c, bool needAbility) { return !needAbility || c.kind == CardKind.Ability; }
    }
}
