// RouteChoice: after each zone is cleared the run freezes and the player picks
// one of two routes for the next zone: a safe one, or a risky one that pays
// more pearls. The route lasts until the next zone is cleared.
//
// Routes only change RunModifiers (ApplyCurrent runs inside RunModifiers.Reset,
// so cards and routes stack). The pick uses the level-up card screen and waits
// for any level-up picks to finish first.
//
// Also hands out the harbour's Keepsake blessing when a run starts.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class RouteChoice : MonoBehaviour
    {
        public sealed class Route
        {
            public string name;
            public string glyph;
            public string line;
            public Color color;
            public float pearlMul = 1f;
            public Action apply;
        }

        static readonly Color Calm = new Color(0.55f, 0.9f, 1f);
        static readonly Color Risky = new Color(1f, 0.55f, 0.45f);

        static readonly Route[] Safe =
        {
            new Route { name = "Calm Waters", glyph = "~", color = Calm, line = "Light fades 15% slower.", apply = () => RunModifiers.DrainMul *= 0.85f },
            new Route { name = "Plankton Drift", glyph = "o", color = Calm, line = "Orbs give 20% more light.", apply = () => RunModifiers.OrbLightMul *= 1.2f },
            new Route { name = "Moon Current", glyph = "*", color = Calm, line = "30% more XP.", apply = () => RunModifiers.XpMul *= 1.3f },
        };

        static readonly Route[] Dangerous =
        {
            new Route { name = "Storm Lane", glyph = "!", color = Risky, pearlMul = 2f, line = "Creatures strike in bigger packs.", apply = () => RunModifiers.StrikersAdd += 1 },
            new Route { name = "Dark Water", glyph = "x", color = Risky, pearlMul = 1.75f, line = "Light fades 25% faster.\n25% more score.", apply = () => { RunModifiers.DrainMul *= 1.25f; RunModifiers.ScoreMul *= 1.25f; } },
            new Route { name = "Hunting Grounds", glyph = "^", color = Risky, pearlMul = 2f, line = "Encounters come sooner and hit 20% harder.", apply = () => { RunModifiers.EncounterGapMul *= 0.7f; RunModifiers.CreatureDamageMul *= 1.2f; } },
        };

        public static Route Current { get; private set; }

        bool pending, keepsakePending;

        public static void Clear() { Current = null; }

        public static void ApplyCurrent()
        {
            if (Current == null) return;
            if (Current.apply != null) Current.apply();
            RunModifiers.PearlMul *= Current.pearlMul;
        }

        void OnEnable()
        {
            VoyageDirector.OnZoneCleared += HandleZoneCleared;
            GameManager.OnRunStarted += HandleRunStarted;
        }

        void OnDisable()
        {
            VoyageDirector.OnZoneCleared -= HandleZoneCleared;
            GameManager.OnRunStarted -= HandleRunStarted;
        }

        void HandleZoneCleared(VoyageDirector.Zone zone, float time, float par) { pending = true; }

        void HandleRunStarted()
        {
            pending = false;
            keepsakePending = Harbour.Level(Harbour.KeepsakeId) > 0 && !DailyVoyage.IsDailyRun;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Playing || PhotoMode.IsActive) return;
            if (game.lightMeter != null && game.lightMeter.IsEmpty) return;

            if (keepsakePending) { keepsakePending = false; GiveKeepsake(); }

            if (!pending) return;
            LevelSystem levels = LevelSystem.Instance;
            CardPickView view = CardPickView.Instance;
            if (view == null || view.IsOpen || (levels != null && levels.Pending > 0)) return;
            pending = false;
            Offer(game, view);
        }

        void Offer(GameManager game, CardPickView view)
        {
            // The finished zone's route ends here.
            Current = null;
            RunCards.Rebuild();

            Route safe = Safe[GameRandom.Offers.Range(0, Safe.Length)];
            Route risky = Dangerous[GameRandom.Offers.Range(0, Dangerous.Length)];
            bool riskyFirst = GameRandom.Offers.Value < 0.5f;
            List<Card> cards = new List<Card> { AsCard(riskyFirst ? risky : safe), AsCard(riskyFirst ? safe : risky) };
            Dictionary<Card, Route> lookup = new Dictionary<Card, Route> { { cards[0], riskyFirst ? risky : safe }, { cards[1], riskyFirst ? safe : risky } };

            game.BeginLevelUp();
            view.Open(cards, "CHART A COURSE", "Pick a route for the next zone", card =>
            {
                Route r;
                if (card != null && lookup.TryGetValue(card, out r)) Current = r;
                RunCards.Rebuild();
                game.EndLevelUp();
                if (Current != null && HudView.Instance != null)
                    HudView.Instance.Popup(Current.name.ToUpper() + (Current.pearlMul > 1f ? "  <color=#F2E6FF>PEARLS x" + Current.pearlMul.ToString("0.##") + "</color>" : ""));
            });
        }

        static Card AsCard(Route r)
        {
            string pearls = r.pearlMul > 1f ? "\n<color=#F2E6FF>Pearls x" + r.pearlMul.ToString("0.##") + "</color>" : "\n<color=#8FA3C7>Pearls as usual</color>";
            return new Card
            {
                id = "route_" + r.name, name = r.name, kind = CardKind.Route, maxRank = 1, glyph = r.glyph, color = r.color,
                describe = rank => r.line + pearls,
            };
        }

        static void GiveKeepsake()
        {
            List<Card> blessings = new List<Card>();
            if (!RunCards.HasFreeSlot(CardKind.Blessing, 1)) return;
            foreach (Card c in Cards.All)
                if (c.kind == CardKind.Blessing && !c.noSlot && c.rarity <= Rarity.Rare && RunCards.Rank(c) == 0) blessings.Add(c);
            if (blessings.Count == 0) return;
            Card pick = blessings[GameRandom.Offers.Range(0, blessings.Count)];
            RunCards.Take(pick);
            if (HudView.Instance != null) HudView.Instance.PopupAppend("KEEPSAKE  <color=#FFD27A>" + pick.name.ToUpper() + "</color>", 3f);
        }
    }
}
