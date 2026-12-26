// RouteChoice: after each zone is cleared the run freezes and the player picks
// one of two routes for the next zone: a safe one, or a risky one that pays
// more pearls. The route lasts until the next zone is cleared.
//
// Before the route comes the bargain: up to two of the bargains not struck yet,
// on a screen of their own (never among a level's cards), to take one or sail on.
//
// Routes only change RunModifiers (ApplyCurrent runs inside RunModifiers.Reset,
// so cards and routes stack). The pick uses the level-up card screen and waits
// for any level-up picks to finish first.
//
// Also hands out the harbour's run-start gifts: the Keepsake blessing (a pick
// of three with Fortune's Favour) and Head Start's free level. Wayfinder adds a
// third route to every choice.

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

        const int BargainsShown = 2;

        bool pending, bargainPending, keepsakePending, headStartPending;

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

        void HandleZoneCleared(VoyageDirector.Zone zone, float time, float par) { pending = bargainPending = true; }

        void HandleRunStarted()
        {
            pending = bargainPending = false;
            keepsakePending = Harbour.Owns(Harbour.KeepsakeId) || Harbour.Owns(Harbour.FavourId);   // (nothing on a Daily Voyage)
            headStartPending = Harbour.Owns(Harbour.HeadStartId);
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Playing || PhotoMode.IsActive) return;
            if (game.lightMeter != null && game.lightMeter.IsEmpty) return;

            LevelSystem levels = LevelSystem.Instance;
            CardPickView view = CardPickView.Instance;
            bool busy = view == null || view.IsOpen || (levels != null && levels.Owed);
            if (keepsakePending && !busy)
            {
                keepsakePending = false;
                if (Harbour.Owns(Harbour.FavourId)) ChooseKeepsake(game, view); else GiveKeepsake();
                return;
            }
            if (headStartPending && !busy && !keepsakePending)
            {
                headStartPending = false;
                ActivityDirector.BonusXp(1f);   // one full level: the card screen opens as usual
                if (HudView.Instance != null) HudView.Instance.PopupAppend("HEAD START", 2f);
                return;
            }

            if (!pending || busy) return;
            if (bargainPending)
            {
                bargainPending = false;
                if (OfferBargains(game, view, levels)) return;   // the route follows, after any cards the bargain brings
            }
            pending = false;
            Offer(game, view);
        }

        static bool OfferBargains(GameManager game, CardPickView view, LevelSystem levels)
        {
            List<Card> bargains = RunCards.OfferBargains(BargainsShown, levels != null ? levels.Level : 1);
            if (bargains.Count == 0) return false;
            game.BeginLevelUp();
            view.OpenBargains(bargains, card =>
            {
                RunCards.Take(card);
                game.EndLevelUp();
                if (HudView.Instance != null) HudView.Instance.Popup("<color=#FF8095>" + card.name.ToUpper() + "</color>");
            }, game.EndLevelUp);
            return true;
        }

        void Offer(GameManager game, CardPickView view)
        {
            // The finished zone's route ends here.
            Current = null;
            RunCards.Rebuild();

            Route safe = Safe[GameRandom.Offers.Range(0, Safe.Length)];
            Route risky = Dangerous[GameRandom.Offers.Range(0, Dangerous.Length)];
            bool riskyFirst = GameRandom.Offers.Value < 0.5f;
            List<Route> routes = new List<Route> { riskyFirst ? risky : safe, riskyFirst ? safe : risky };
            if (Harbour.Owns(Harbour.WayfinderId))
            {
                // A third course: another of either kind, never one already on offer.
                Route[] pool = GameRandom.Offers.Value < 0.5f ? Safe : Dangerous;
                Route extra = pool[GameRandom.Offers.Range(0, pool.Length)];
                if (routes.Contains(extra)) extra = pool[(Array.IndexOf(pool, extra) + 1) % pool.Length];
                routes.Insert(GameRandom.Offers.Range(0, 3), extra);
            }
            List<Card> cards = new List<Card>();
            Dictionary<Card, Route> lookup = new Dictionary<Card, Route>();
            foreach (Route route in routes) { Card c = AsCard(route); cards.Add(c); lookup[c] = route; }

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

        static List<Card> KeepsakePool()
        {
            List<Card> blessings = new List<Card>();
            if (!RunCards.HasFreeSlot(CardKind.Blessing, 1)) return blessings;
            foreach (Card c in Cards.All)
                if (c.kind == CardKind.Blessing && !c.noSlot && c.rarity <= Rarity.Rare && RunCards.Rank(c) == 0) blessings.Add(c);
            return blessings;
        }

        /// <summary>Fortune's Favour: three blessings on the card screen, keep one.</summary>
        static void ChooseKeepsake(GameManager game, CardPickView view)
        {
            List<Card> pool = KeepsakePool(), offer = new List<Card>();
            while (pool.Count > 0 && offer.Count < 3)
            {
                int i = GameRandom.Offers.Range(0, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            if (offer.Count == 0) return;
            game.BeginLevelUp();
            view.Open(offer, "KEEPSAKE", "Fortune's Favour: choose a blessing to carry", card =>
            {
                if (card != null) RunCards.Take(card);
                game.EndLevelUp();
            });
        }

        static void GiveKeepsake()
        {
            List<Card> blessings = KeepsakePool();
            if (blessings.Count == 0) return;
            Card pick = blessings[GameRandom.Offers.Range(0, blessings.Count)];
            RunCards.Take(pick);
            if (HudView.Instance != null) HudView.Instance.PopupAppend("KEEPSAKE  <color=#FFD27A>" + pick.name.ToUpper() + "</color>", 3f);
        }
    }
}
