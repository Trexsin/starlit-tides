// Cards: what a level-up can give you.
//
//   Ability   a light ability with up to 5 ranks, fired by itself (AbilitySystem)
//   Blessing  a lasting upgrade with up to 3 ranks (each rank adds to it)
//   Bargain   a strong upside with a real downside; one rank, offered from level 3
//   Gift      the fallback once everything else is maxed: a one-off refill
//   Evolution a gold card that transforms an ability. It appears once the
//             ability is at rank 5 while you hold its partner blessing, and the
//             next offer always includes it. It takes no slot.
//
// A card's Apply(rank) writes its total effect at that rank into RunModifiers.
// RunCards keeps the ranks held this run and rebuilds RunModifiers from them
// after every pick, so effects never stack up by accident.
//
// You can hold up to 4 abilities and 4 blessings (bargains don't count): once a
// group is full, only upgrades of what you hold are offered from it.
// Offers (three cards) are drawn from GameRandom.Offers: no card twice, at most
// one bargain, cards you already hold a little more likely (so builds form),
// and until you have an ability, every offer includes one.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public enum CardKind { Blessing, Bargain, Gift, Ability, Evolution, Route }

    public sealed class Card
    {
        public string id;
        public string name;
        public CardKind kind;
        public int maxRank = 3;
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
    }

    public static class Cards
    {
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static string Pct(float f) { return Mathf.RoundToInt(f * 100f) + "%"; }

        public const int MaxAbilities = 4;
        public const int MaxBlessings = 4;

        static string Sec(float s) { return s.ToString("0.#") + " s"; }

        public static readonly Card[] All =
        {
            // ---------------------------------------------------------------- abilities (AbilitySystem)
            new Card
            {
                id = "lantern_flare", name = "Lantern Flare", kind = CardKind.Ability, maxRank = 5, glyph = "FL", color = C(1f, 0.75f, 0.35f),
                describe = r => "When a creature comes close, your lantern flares and stuns everything within " + new[] { 5f, 5.5f, 6f, 6.5f, 7.5f }[r - 1] + " m. Every " + Sec(new[] { 7f, 6.5f, 6f, 5.5f, 5f }[r - 1]) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "wisp_orbit", name = "Wisp Orbit", kind = CardKind.Ability, maxRank = 5, glyph = "WI", color = C(0.5f, 0.95f, 1f),
                describe = r => new[] { "A wisp", "2 wisps", "2 faster wisps", "3 wisps", "3 fast wisps" }[r - 1] + " of light circle the boat and stun what they touch.",
                apply = r => { },
            },
            new Card
            {
                id = "moonbeam", name = "Moonbeam", kind = CardKind.Ability, maxRank = 5, glyph = "MB", color = C(0.75f, 0.85f, 1f),
                describe = r => "A column of moonlight sweeps the sea ahead, stunning everything it crosses. Every " + Sec(new[] { 8f, 7.2f, 6.5f, 5.8f, 5f }[r - 1]) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "starcall", name = "Starcall", kind = CardKind.Ability, maxRank = 5, glyph = "SC", color = C(1f, 0.92f, 0.55f),
                describe = r => (r >= 5 ? "Two stars fall" : "A star falls") + " on a creature about to attack and stuns all within " + new[] { 3f, 3.4f, 3.8f, 4.2f, 4.8f }[r - 1] + " m. Every " + Sec(new[] { 9f, 8f, 7f, 6f, 5f }[r - 1]) + ".",
                apply = r => { },
            },
            new Card
            {
                id = "glow_trail", name = "Glow Trail", kind = CardKind.Ability, maxRank = 5, glyph = "GT", color = C(0.45f, 1f, 0.8f),
                describe = r => "Dashing leaves glowing plankton for " + Sec(new[] { 2.5f, 3f, 3.5f, 4f, 4.5f }[r - 1]) + ". Creatures that swim into it are stunned.",
                apply = r => { },
            },
            new Card
            {
                id = "bubble_shield", name = "Bubble Shield", kind = CardKind.Ability, maxRank = 5, glyph = "BS", color = C(0.45f, 0.75f, 1f),
                describe = r => "A bubble blocks the next hit, then grows back in " + Sec(new[] { 22f, 19f, 16f, 14f, 12f }[r - 1]) + ".",
                apply = r => { },
            },

            // ---------------------------------------------------------------- blessings
            new Card
            {
                id = "swift_sail", name = "Swift Sail", glyph = "S", color = C(0.45f, 0.85f, 1f),
                describe = r => "Your dash recharges " + Pct(0.18f * r) + " faster.",
                apply = r => RunModifiers.DashCooldownMul *= 1f - 0.18f * r,
            },
            new Card
            {
                id = "deep_lantern", name = "Deep Lantern", glyph = "L", color = C(1f, 0.82f, 0.45f),
                describe = r => "Your lantern holds " + Pct(0.15f * r) + " more light.",
                apply = r => RunModifiers.MaxLightAdd += 0.15f * r,
            },
            new Card
            {
                id = "steady_hands", name = "Steady Hands", glyph = "H", color = C(1f, 0.7f, 0.35f),
                describe = r => "Combos last " + (0.5f * r).ToString("0.0") + " s longer between orbs.",
                apply = r => RunModifiers.ComboWindowAdd += 0.5f * r,
            },
            new Card
            {
                id = "moon_magnet", name = "Moon Magnet", glyph = "M", color = C(0.75f, 0.8f, 1f),
                describe = r => "Orbs within " + (1.5f + 1.5f * r).ToString("0.#") + " m drift into your boat.",
                apply = r => RunModifiers.MagnetRadius = Mathf.Max(RunModifiers.MagnetRadius, 1.5f + 1.5f * r),
            },
            new Card
            {
                id = "starfall", name = "Starfall", glyph = "F", color = C(1f, 0.9f, 0.4f),
                describe = r => "Golden stars fall " + Pct(0.2f * r) + " more often. Starburst lasts " + (1.5f * r).ToString("0.#") + " s longer.",
                apply = r => { RunModifiers.GoldenStarMul *= 1f - 0.2f * r; RunModifiers.StarburstAdd += 1.5f * r; },
            },
            new Card
            {
                id = "close_call", name = "Close Call", glyph = "C", color = C(0.6f, 1f, 0.75f),
                describe = r => "Every near miss gives back " + Pct(0.03f * r) + " light.",
                apply = r => RunModifiers.NearMissLight += 0.03f * r,
            },
            new Card
            {
                id = "thick_paper", name = "Thick Paper", glyph = "T", color = C(0.9f, 0.75f, 0.6f),
                describe = r => "Hits cost " + Pct(0.12f * r) + " less light.",
                apply = r => RunModifiers.DamageTakenMul *= 1f - 0.12f * r,
            },
            new Card
            {
                id = "bright_wake", name = "Bright Wake", glyph = "W", color = C(0.55f, 0.95f, 0.95f),
                describe = r => "+" + Pct(0.1f * r) + " score.",
                apply = r => RunModifiers.ScoreMul *= 1f + 0.1f * r,
            },
            new Card
            {
                id = "tidewalker", name = "Tidewalker", glyph = "D", color = C(0.7f, 0.6f, 1f),
                describe = r => "Your dash keeps you untouchable " + (0.1f * r).ToString("0.0") + " s longer.",
                apply = r => RunModifiers.DashInvulnAdd += 0.1f * r,
            },
            new Card
            {
                id = "plankton_sense", name = "Plankton Sense", glyph = "P", color = C(0.5f, 1f, 0.6f),
                describe = r => "+" + Pct(0.15f * r) + " XP from orbs.",
                apply = r => RunModifiers.XpMul *= 1f + 0.15f * r,
            },

            // ---------------------------------------------------------------- evolutions (AbilitySystem)
            new Card
            {
                id = "supernova", name = "Supernova", kind = CardKind.Evolution, maxRank = 1, glyph = "SN", color = C(1f, 0.9f, 0.6f),
                requiresAbility = "lantern_flare", requiresBlessing = "deep_lantern",
                describe = r => "Lantern Flare becomes a blinding nova 15 m wide that stuns for 3 s and gives you back 10% light.",
                apply = r => { },
            },
            new Card
            {
                id = "constellation", name = "Constellation", kind = CardKind.Evolution, maxRank = 1, glyph = "CO", color = C(0.7f, 0.95f, 1f),
                requiresAbility = "wisp_orbit", requiresBlessing = "moon_magnet",
                describe = r => "Six wisps, joined by threads of light. Anything that crosses a thread is stunned.",
                apply = r => { },
            },
            new Card
            {
                id = "meteor_shower", name = "Meteor Shower", kind = CardKind.Evolution, maxRank = 1, glyph = "MS", color = C(1f, 0.85f, 0.45f),
                requiresAbility = "starcall", requiresBlessing = "starfall",
                describe = r => "Starcall drops two stars 30% more often, and during Starburst stars rain on every creature in sight.",
                apply = r => { },
            },
            new Card
            {
                id = "nautilus_shell", name = "Nautilus Shell", kind = CardKind.Evolution, maxRank = 1, glyph = "NS", color = C(1f, 0.8f, 0.85f),
                requiresAbility = "bubble_shield", requiresBlessing = "thick_paper",
                describe = r => "The bubble holds two charges, and every blocked hit bursts into a flare that stuns everything nearby.",
                apply = r => { },
            },
            new Card
            {
                id = "full_moon", name = "Full Moon", kind = CardKind.Evolution, maxRank = 1, glyph = "FM", color = C(0.85f, 0.9f, 1f),
                requiresAbility = "moonbeam", requiresBlessing = "bright_wake",
                describe = r => "Two wider moonbeams sweep in from both sides and cross in front of you.",
                apply = r => { },
            },
            new Card
            {
                id = "comet_tail", name = "Comet Tail", kind = CardKind.Evolution, maxRank = 1, glyph = "CT", color = C(0.55f, 1f, 0.85f),
                requiresAbility = "glow_trail", requiresBlessing = "tidewalker",
                describe = r => "Your boat always leaves a trail of glowing plankton, and dash trails are bigger and last 6 s.",
                apply = r => { },
            },

            // ---------------------------------------------------------------- bargains
            new Card
            {
                id = "moonlit_gamble", name = "Moonlit Gamble", kind = CardKind.Bargain, maxRank = 1, glyph = "G", color = C(1f, 0.45f, 0.6f),
                describe = r => "+40% score, but orbs give back 20% less light.",
                apply = r => { RunModifiers.ScoreMul *= 1.4f; RunModifiers.OrbLightMul *= 0.8f; },
            },
            new Card
            {
                id = "reckless_current", name = "Reckless Current", kind = CardKind.Bargain, maxRank = 1, glyph = "R", color = C(1f, 0.5f, 0.35f),
                describe = r => "The sea runs 15% faster (more distance, less light lost per metre), but hits cost 20% more light.",
                apply = r => { RunModifiers.TideMul *= 1.15f; RunModifiers.DamageTakenMul *= 1.2f; },
            },
        };

        /// <summary>Offered only when there aren't enough other cards left.</summary>
        public static readonly Card Feast = new Card
        {
            id = "plankton_feast", name = "Plankton Feast", kind = CardKind.Gift, maxRank = 9999, glyph = "+", color = C(0.4f, 1f, 0.9f),
            describe = r => "Restore 30% light.",
            apply = r => { },
            onTake = () =>
            {
                GameManager game = GameManager.Instance;
                if (game != null && game.lightMeter != null) game.lightMeter.Add(0.3f);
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

        public static event Action OnChanged;

        public static int Rank(Card card) { int r; return card != null && ranks.TryGetValue(card.id, out r) ? r : 0; }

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

        public static void Clear()
        {
            ranks.Clear();
            order.Clear();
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
                ranks[card.id] = r + 1;
                Rebuild();
            }
            if (card.onTake != null) card.onTake();
            if (OnChanged != null) OnChanged();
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

        /// <summary>Three (or 'count') different cards to choose from.</summary>
        public static List<Card> Offer(int count, int level)
        {
            int abilities = 0, blessings = 0;
            foreach (KeyValuePair<string, int> pair in ranks)
            {
                Card held = Cards.Find(pair.Key);
                if (held == null) continue;
                if (held.kind == CardKind.Ability) abilities++;
                else if (held.kind == CardKind.Blessing) blessings++;
            }

            var pool = new List<Card>();
            var weights = new List<float>();
            var offer = new List<Card>();
            foreach (Card c in Cards.All)
            {
                int r = Rank(c);
                if (r >= c.maxRank) continue;
                if (c.kind == CardKind.Evolution)
                {
                    // Ready to evolve: always offered (one per offer; any others come next time).
                    Card ability = Cards.Find(c.requiresAbility);
                    if (ability != null && Rank(ability) >= ability.maxRank && Rank(Cards.Find(c.requiresBlessing)) > 0 && offer.Count == 0)
                        offer.Add(c);
                    continue;
                }
                if (c.kind == CardKind.Bargain && level < 3) continue;
                if (r == 0 && c.kind == CardKind.Ability && abilities >= Cards.MaxAbilities) continue;
                if (r == 0 && c.kind == CardKind.Blessing && blessings >= Cards.MaxBlessings) continue;
                pool.Add(c);
                float w = c.kind == CardKind.Bargain ? 0.4f : r > 0 ? 1.3f : 1f;
                if (c.kind == CardKind.Ability) w *= 1.15f;
                weights.Add(w);
            }

            bool bargain = false;
            bool needAbility = abilities == 0;   // the first offers always include an ability
            while (offer.Count < count && pool.Count > 0)
            {
                float total = 0f;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (needAbility && pool[i].kind != CardKind.Ability) continue;
                    total += weights[i];
                }
                if (needAbility && total <= 0f) { needAbility = false; continue; }
                float roll = GameRandom.Offers.Value * total;
                int pick = pool.Count - 1;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (needAbility && pool[i].kind != CardKind.Ability) continue;
                    roll -= weights[i];
                    pick = i;
                    if (roll <= 0f) break;
                }
                needAbility = false;
                Card chosen = pool[pick];
                pool.RemoveAt(pick);
                weights.RemoveAt(pick);
                if (chosen.kind == CardKind.Bargain)
                {
                    if (bargain) continue;
                    bargain = true;
                }
                offer.Add(chosen);
            }
            while (offer.Count < count && !offer.Contains(Cards.Feast)) offer.Add(Cards.Feast);
            return offer;
        }
    }
}
