// CardPickView: the level-up screen. Three cards (or two), pick one.
//
// Each card is a small tarot-like plate: a painting of what it does at the
// top (UiKit.CardArt), its kind on a badge (and, for an ability, a second one:
// gold ACTIVE with the key that casts it, or a quiet PASSIVE), its rank as gems on the edge of
// the picture, the name, an ornament, and what it does. The frame says how
// rare (and how strong) the card is, in five ways at once, so it reads even
// without colour:
//
//   Common     silver frame, round gem, plain
//   Uncommon   sea-green frame with an inner line, leaf gem
//   Rare       tide-blue frame, diamond gem, light sweeps over the picture
//   Legendary  gold frame, star gem, faster sweep, rising motes, a glow
//   Mythic     aurora frame that shifts colour, crescent gem, motes, glow
//
// The rarity's name sits on a ribbon at the top. Bargains keep a crimson body
// and badge; routes keep their own colour. Cards are dealt from Common to
// Mythic, and before they land a beam in the colour of the best card on offer
// rises behind them (with a chime for Legendary and Mythic).
//
// Swapping: when a new card's slots are full, OpenReplace asks which held card
// to drop for it. Each held card wears a red DROP badge and says what you lose
// (its rank, and its evolution); the subheading spells out the trade for the
// card under the cursor ("Drop Wisp Orbit (rank 3) for Paper Double"). The
// incoming card stands on the left under "TAKING", apart from the held cards
// under "DROP ONE" (it can't be clicked; it stays lit through the pick). Escape,
// Backspace, the gamepad's B or the Back button return to the offer.
//
// Turning it down: an offer with a card that would mean dropping one has a "Keep my
// cards" button under it (K, or the gamepad's Y), so nobody has to give up a card
// they want. The bargains between zones (OpenBargains) have the same button as "Sail on".
// The cues that go with it, and with swapping, are in CardPickView.Cues.cs.
//
// Built in code at runtime on its own overlay canvas. Works with the mouse
// (hover and click), the keyboard (arrows + Enter, or 1 / 2 / 3) and a gamepad
// (d-pad + A). The cards stay locked for the first half second, so a dash
// press that was already on its way doesn't pick a card by accident.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public partial class CardPickView : MonoBehaviour
    {
        public static CardPickView Instance { get; private set; }

        [Tooltip("Real seconds before a card can be picked.")]
        public float inputLock = 0.55f;
        [Tooltip("Real seconds the chosen card is shown before the screen closes.")]
        public float chooseTime = 0.42f;
        [Tooltip("The same for a card that replaces another: the old one falls, the new one flies in.")]
        public float swapTime = 0.78f;
        [Tooltip("The same for an offer turned down.")]
        public float keepTime = 0.72f;

        const float CardW = 372f, CardH = 576f, ArtW = 348f, ArtH = 244f, Inset = 12f, Spacing = 410f, TightSpacing = 330f, TightScale = 0.82f,
                     SwapSpacing = 280f, SwapScale = 0.7f, SwapGap = 90f, LabelY = 250f;
        const int MaxSlots = 5, MoteCount = 5;

        static readonly Color BargainTone = new Color(1f, 0.42f, 0.52f);
        static readonly Color BargainBody = new Color(0.075f, 0.03f, 0.055f, 1f);
        static readonly Color DropTone = new Color(1f, 0.55f, 0.48f);

        class Slot
        {
            public RectTransform root, art, pipRow, badge, use;
            public Image useBack;
            public TextMeshProUGUI useText;
            public CanvasGroup group;
            public Button button;
            public CardSlotView view;
            public Image aura, shadow, body, tint, dimmer, frame, frameInner, crest, crestGlow, artEdge, shine, flash, badgeBack, divider, dividerGem, keyBack, keyRing, artFallbackGlow;
            public RawImage picture;
            public TextMeshProUGUI title, tag, description, note, key, fallbackGlyph;
            public Image[] pips;
            public Image[] motes;
            public RectTransform ribbon;
            public Image ribbonBack, ribbonGemL, ribbonGemR;
            public TextMeshProUGUI ribbonText;
            public Color tone;
            public float lift, x;
            public int fresh;          // the rank gem this pick would light (-1: none)
            public bool forcesDrop;    // taking it means dropping a held card
            public Card card;
        }

        Canvas canvas;
        CanvasGroup screen;
        TextMeshProUGUI heading, subheading, hint;
        Image spot, beam, ornamentL, ornamentR, gemL, gemR;
        Foot backFoot, keepFoot, redrawFoot;
        readonly List<Slot> slots = new List<Slot>();
        Slot incomingSlot;                               // swapping: the card coming in, shown left of the held ones
        TextMeshProUGUI takeLabel, dropLabel;
        Image swapLine, swapGem;

        Action<Card> onChosen;
        Action onBack, onKeep;   // onKeep: null when the offer can't be turned down
        Card incoming;          // while swapping: the card that takes the dropped one's place
        int shownTrade = -2;    // which card the subheading describes (-1: none, OnKeep: the button)
        const int OnKeep = -3, OnRedraw = -4;
        Action onRedraw, nextRedraw;   // draws the offer again (null: it can't be)
        int redrawsLeft;
        bool redrawing;                // turned down to be drawn again
        string subText;
        bool open, unlocked, replacing, dealing;   // dealing: bargains are on offer
        int pickLevel = 1, shownCount;
        float cardScale = 1f, cardY = -26f;
        Color beamColor;
        float beamStrength;
        float openedAt;
        int chosen = -1;
        bool kept;              // the offer was turned down
        float chosenAt;         // when either happened
        bool Decided { get { return chosen >= 0 || kept; } }
        float DecideTime { get { return kept ? keepTime : replacing ? swapTime : chooseTime; } }
        Color spotColor = new Color(0.5f, 0.7f, 1f);

        public bool IsOpen { get { return open; } }

        /// <summary>Diagnostics only: selects card 'index' as the keyboard would (-1 selects nothing).</summary>
        public void DebugSelect(int index)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return;
            es.SetSelectedGameObject(index >= 0 && index < slots.Count ? slots[index].button.gameObject : null);
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ open / choose

        /// <summary>Call before Open: that offer can be drawn again ('left' more times this voyage). Null: it can't.</summary>
        public void OfferRedraw(Action redraw, int left) { nextRedraw = redraw; redrawsLeft = left; }

        /// <summary>A level's offer. 'keep' runs if the player turns it down, which they can when a card in it
        /// would mean dropping one they hold. 'title' and 'sub' replace the usual heading and subheading.</summary>
        public void Open(List<Card> cards, int level, Action<Card> done, Action keep = null, string title = null, string sub = null)
        {
            pickLevel = level;
            bool fullAbility = false, fullBlessing = false;
            foreach (Card c in cards)
                if (RunCards.NeedsReplace(c, level) != null) { if (c.kind == CardKind.Ability) fullAbility = true; else fullBlessing = true; }
            string group = fullAbility && fullBlessing ? "card" : fullAbility ? "ability" : "blessing";
            bool full = fullAbility || fullBlessing;
            incoming = null;
            shownTrade = -1;
            OpenInternal(cards, title != null ? title : "LEVEL " + level, full
                ? "Slots full: a new " + group + " means dropping one you hold. Upgrades are free"
                : sub, done, false, null, full ? keep : null);
        }

        /// <summary>Opens with a custom heading; a null subheading is worked out from the cards.</summary>
        public void Open(List<Card> cards, string title, string sub, Action<Card> done)
        {
            incoming = null;
            OpenInternal(cards, title, sub, done, false, null);
        }

        /// <summary>The bargains between zones: strike one, or turn them down ('refuse').</summary>
        public void OpenBargains(List<Card> bargains, Action<Card> strike, Action refuse)
        {
            incoming = null;
            shownTrade = -1;
            OpenInternal(bargains, bargains.Count > 1 ? "STRIKE A BARGAIN?" : "A BARGAIN?", "Power with a price, for the rest of the voyage", strike, false, null, refuse);
        }

        /// <summary>Asks which held card 'incoming' replaces. 'back' returns to the offer.</summary>
        public void OpenReplace(Card incoming, List<Card> held, Action<Card> replace, Action back)
        {
            string group = incoming.kind == CardKind.Ability ? "AN ABILITY" : "A BLESSING";
            this.incoming = incoming;
            shownTrade = -2;
            OpenInternal(held, "DROP " + group, TradeText(-1), replace, true, back);
        }

        void OpenInternal(List<Card> cards, string title, string sub, Action<Card> done, bool replace, Action back, Action keep = null)
        {
            if (canvas == null) Build();
            onChosen = done;
            onBack = back;
            onKeep = keep;
            onRedraw = replace ? null : nextRedraw;
            nextRedraw = null;
            redrawing = false;
            replacing = replace;
            heading.text = title;
            bool anyBargain = false, anyEvolution = false;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                bool used = i < cards.Count;
                s.root.gameObject.SetActive(used);
                if (!used) { s.card = null; continue; }
                Fill(s, cards[i], i);
                if (cards[i].kind == CardKind.Bargain) anyBargain = true;
                if (cards[i].kind == CardKind.Evolution) anyEvolution = true;
            }
            bool showIncoming = replace && incoming != null;
            incomingSlot.root.gameObject.SetActive(showIncoming);
            if (showIncoming) Fill(incomingSlot, incoming, -1); else incomingSlot.card = null;
            dealing = anyBargain;
            keepFoot.label.text = FootLabel(dealing ? "SAIL ON" : "KEEP MY CARDS", dealing ? "no bargain" : "take nothing");
            subheading.text = sub != null ? sub : anyEvolution ? "An ability is ready to evolve" : "Choose a card";
            subText = subheading.text;
            Layout(cards.Count);
            foreach (Slot s in slots) s.x = s.root.anchoredPosition.x;
            incomingSlot.x = incomingSlot.root.anchoredPosition.x;
            FillHeld(cards);
            threadShow = aside = 0f;

            // The beam behind the cards takes the colour of the best card on offer.
            Rarity best = Rarity.Common;
            bool anyRoute = false;
            foreach (Card c in cards) { if (c.rarity > best) best = c.rarity; if (c.kind == CardKind.Route) anyRoute = true; }
            beamColor = Rarities.Color(best);
            beamStrength = replace || anyRoute ? 0f : best >= Rarity.Legendary ? 1f : best == Rarity.Rare ? 0.45f : 0.15f;
            spotColor = replace || anyRoute ? new Color(0.5f, 0.7f, 1f) : beamColor;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCardsOpen(best, replace || anyRoute);
            string keys = "<color=#FFD27A>" + (cards.Count > 1 ? "1 - " + cards.Count : "1") + "</color>";
            if (Application.isMobilePlatform) hint.text = replace ? "Tap the card to drop" : "Tap a card to take it";
            else hint.text = replace
                ? keys + "   drop that card        <color=#FFD27A>ARROWS</color>   browse"
                : keys + "   choose        <color=#FFD27A>ARROWS</color>   browse        <color=#FFD27A>ENTER</color>   take";
            hint.rectTransform.anchoredPosition = new Vector2(0f, keep == null && onRedraw == null ? -408f : heldCount > 0 ? -496f : -424f);   // (under the held cards, or the button)
            backFoot.root.gameObject.SetActive(replace);
            keepFoot.root.gameObject.SetActive(keep != null);
            redrawFoot.root.gameObject.SetActive(onRedraw != null);
            if (onRedraw != null) redrawFoot.label.text = FootLabel("DRAW NEW CARDS", redrawsLeft == 1 ? "once" : redrawsLeft + " left");
            keepFoot.x = keep != null && onRedraw != null ? -225f : 0f;   // (side by side)
            redrawFoot.x = keep != null ? 225f : 0f;
            backFoot.lift = keepFoot.lift = redrawFoot.lift = 0f;

            // Space the ornaments to the heading's width.
            float half = heading.GetPreferredValues(title).x * 0.5f + 40f;
            ornamentL.rectTransform.anchoredPosition = new Vector2(-half - 130f, 380f);
            ornamentR.rectTransform.anchoredPosition = new Vector2(half + 130f, 380f);
            gemL.rectTransform.anchoredPosition = new Vector2(-half, 380f);
            gemR.rectTransform.anchoredPosition = new Vector2(half, 380f);

            canvas.enabled = true;
            screen.alpha = 0f;
            screen.interactable = false;
            screen.blocksRaycasts = true;
            open = true;
            unlocked = false;
            chosen = -1;
            kept = false;
            openedAt = Time.unscaledTime;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Choose(int index)
        {
            if (!open || !unlocked || Decided) return;
            if (index < 0 || index >= slots.Count || slots[index].card == null || !slots[index].root.gameObject.activeSelf) return;
            chosen = index;
            chosenAt = Time.unscaledTime;
            screen.interactable = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCardPicked();
            Haptics.Play(Haptics.Kind.Medium);
        }

        // Turns the offer down: the cards fold away (After, in Cues).
        void Keep()
        {
            if (!open || !unlocked || onKeep == null || Decided) return;
            kept = true;
            chosenAt = Time.unscaledTime;
            screen.interactable = false;
            subheading.text = dealing ? "No bargain. You sail on as you are" : "Your cards stay as they are";
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Close);
            Haptics.Play(Haptics.Kind.Light);
        }

        // Blank Page: the cards fold away as when turned down, and others are dealt.
        void Redraw()
        {
            if (!open || !unlocked || onRedraw == null || Decided) return;
            kept = redrawing = true;
            chosenAt = Time.unscaledTime;
            screen.interactable = false;
            subheading.text = "A blank page: new cards";
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Close);
            Haptics.Play(Haptics.Kind.Light);
        }

        void Back()
        {
            if (!open || !replacing || chosen >= 0) return;
            Action back = onBack;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Back);
            Close();
            if (back != null) back();
        }

        void Close()
        {
            open = false;
            incoming = null;
            canvas.enabled = false;
            screen.blocksRaycasts = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Update()
        {
            if (!open) return;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            float age = now - openedAt;
            screen.alpha = Mathf.Clamp01(age / 0.22f);

            if (!unlocked && age >= inputLock)
            {
                unlocked = true;
                screen.interactable = true;
                EventSystem es = EventSystem.current;
                if (es != null && slots.Count > 0) es.SetSelectedGameObject(slots[0].button.gameObject);
            }

            if (unlocked && !Decided)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Choose(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Choose(1);
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Choose(2);
                    else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Choose(3);
                    else if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) Choose(4);
                    else if (replacing && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) { Back(); return; }
                    else if (kb.kKey.wasPressedThisFrame) Keep();
                    else if (kb.rKey.wasPressedThisFrame) Redraw();
                }
                Gamepad pad = Gamepad.current;
                if (replacing && pad != null && pad.buttonEast.wasPressedThisFrame) { Back(); return; }
                if (pad != null && pad.buttonNorth.wasPressedThisFrame) Keep();
                if (pad != null && pad.buttonWest.wasPressedThisFrame) Redraw();
                // Keep something selected for keyboard / gamepad players.
                EventSystem es = EventSystem.current;
                if (es != null && es.currentSelectedGameObject == null && slots.Count > 0) es.SetSelectedGameObject(slots[0].button.gameObject);
            }

            float elapsed = Decided ? now - chosenAt : 0f;
            float pick = Decided ? Mathf.Clamp01(elapsed / DecideTime) : 0f;
            if (Decided) screen.alpha = 1f - Mathf.Clamp01((pick - 0.86f) / 0.14f);

            // What the player points at: a card, the keep button or nothing.
            int under = redrawing || (!Decided && unlocked && onRedraw != null && redrawFoot.view.Selected) ? OnRedraw
                : kept || (!Decided && unlocked && onKeep != null && keepFoot.view.Selected) ? OnKeep : chosen >= 0 ? chosen : -1;
            bool onFoot = under == OnKeep || under == OnRedraw;
            for (int i = 0; i < slots.Count && under == -1 && unlocked; i++)
                if (slots[i].card != null && slots[i].root.gameObject.activeSelf && slots[i].view.Highlighted) under = i;
            aside = Mathf.MoveTowards(aside, onFoot ? 1f : 0f, dt * 6f);

            Color wantSpot = onFoot ? UiKit.Gold : spotColor;
            bool swapping = replacing && incomingSlot.card != null && incomingSlot.root.gameObject.activeSelf;
            for (int i = -1; i < slots.Count; i++)
            {
                // i = -1 is the incoming card while swapping: lit throughout, never picked. On a
                // swap the incoming card is the one that rises; the dropped card sinks with the rest.
                bool incomingCard = i < 0;
                Slot s = incomingCard ? incomingSlot : slots[i];
                if (s == null || s.card == null || !s.root.gameObject.activeSelf) continue;
                bool lit = incomingCard ? unlocked || chosen >= 0 : i == under;
                if (lit) wantSpot = s.card.kind == CardKind.Route ? s.card.color : s.tone;
                bool route = s.card.kind == CardKind.Route;
                Rarity rarity = s.card.rarity;
                if (!route && rarity == Rarity.Mythic) s.tone = Rarities.Aurora(now, i * 1.3f);

                // Deal in one after another: rise, fade and settle with a little overshoot.
                float t = Mathf.Clamp01((age - 0.06f - i * 0.08f) / 0.42f);
                float appear = UiKit.EaseOutBack(t);
                s.lift = Mathf.MoveTowards(s.lift, lit ? 1f : 0f, dt * 6f);
                float lift = UiKit.EaseOut(s.lift);
                float bob = Mathf.Sin(now * 1.3f + i * 1.7f) * 3f;
                float y = cardY + (1f - appear) * -90f + lift * 18f + bob;
                float scale = Mathf.Lerp(0.92f, 1f, appear) * (1f + 0.035f * lift) * cardScale;
                float alpha = Mathf.Clamp01(t * 2.2f), x = s.x, turn = 0f, squeeze = 1f, flash = 0f;
                y -= 10f * aside;
                scale *= 1f - 0.03f * aside;
                bool leaving = replacing && !incomingCard;   // a held card on the swap screen: it trembles when pointed at
                if (leaving && !Decided) turn = Mathf.Sin(now * 21f) * 0.55f * lift;
                if (Decided)
                {
                    Motion m = After(i, s, elapsed, pick);
                    x += m.x;
                    y += m.y;
                    turn = m.turn;
                    scale *= m.scale;
                    squeeze = m.squeeze;
                    alpha *= m.alpha;
                    flash = m.flash;
                }
                s.root.anchoredPosition = new Vector2(x, y);
                s.root.localRotation = Quaternion.Euler(0f, 0f, turn);
                s.root.localScale = new Vector3(scale * squeeze, scale, 1f);
                s.group.alpha = alpha;

                // Frame and aura brighten on the card under the cursor.
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2.4f + i);
                s.frame.color = UiKit.Alpha(Color.Lerp(s.tone, Color.white, 0.15f * lift), Mathf.Lerp(0.55f, 1f, lift));
                s.frameInner.color = UiKit.Alpha(s.tone, Mathf.Lerp(rarity >= Rarity.Rare ? 0.3f : 0.18f, 0.45f, lift));
                float auraBase = route ? 0f : rarity >= Rarity.Legendary ? 0.16f : rarity == Rarity.Rare ? 0.06f : 0f;
                s.aura.color = UiKit.Alpha(route ? s.card.color : s.tone, auraBase + Mathf.Lerp(0.0f, 0.42f, lift) + 0.05f * pulse);
                if (!route)
                {
                    s.ribbonText.color = Color.Lerp(s.tone, Color.white, 0.2f);
                    s.ribbonGemL.color = s.ribbonGemR.color = s.tone;
                    s.ribbonBack.color = Color.Lerp(new Color(0.02f, 0.03f, 0.08f, 0.95f), UiKit.Alpha(s.tone, 0.95f), 0.18f);
                    s.divider.color = UiKit.Alpha(s.tone, 0.55f);
                    s.dividerGem.color = s.tone;
                }
                AnimateMotes(s, now, i, !route && rarity >= Rarity.Legendary);
                s.crestGlow.color = UiKit.Alpha(s.tone, 0.2f + 0.3f * lift + 0.1f * pulse);
                s.artEdge.color = UiKit.Alpha(s.tone, Mathf.Lerp(0.25f, 0.6f, lift));
                s.keyRing.color = UiKit.Alpha(s.tone, Mathf.Lerp(0.35f, 0.9f, lift));
                s.dimmer.color = UiKit.Alpha(Color.black, unlocked && !Decided ? 0.22f * (1f - lift) + 0.26f * aside : 0f);
                if (leaving)
                {
                    s.frame.color = Color.Lerp(s.frame.color, DropTone, lift);
                    s.aura.color = Color.Lerp(s.aura.color, UiKit.Alpha(DropTone, 0.5f + 0.12f * pulse), lift);
                    s.tint.color = UiKit.Alpha(DropTone, 0.05f + 0.22f * lift);
                }
                else if (s.fresh >= 0) s.pips[s.fresh].rectTransform.localScale = Vector3.one * (1.25f + 0.35f * pulse * lift);   // the rank it would give
                if (s.artFallbackGlow.enabled) s.artFallbackGlow.color = UiKit.Alpha(s.card.color, 0.5f + 0.2f * pulse);

                // Light runs over the picture: always on Rare and better (faster the rarer), on hover for the rest.
                bool sweeps = !route && rarity >= Rarity.Rare;
                float period = rarity == Rarity.Mythic ? 2.6f : rarity == Rarity.Legendary ? 3.4f : 5f;
                float sweep = ((now + i * 0.7f) % period) / 1.1f;
                bool running = (sweeps || lit) && sweep <= 1f;
                s.shine.enabled = running;
                if (running)
                {
                    s.shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-ArtW * 0.9f, ArtW * 0.9f, sweep), 0f);
                    s.shine.color = UiKit.Alpha(Color.white, (rarity >= Rarity.Legendary ? 0.17f : 0.11f) * Mathf.Sin(sweep * Mathf.PI));
                }

                s.flash.color = UiKit.Alpha(Color.white, flash);
            }

            // The subheading spells out what the choice under the cursor does.
            if (under != shownTrade && !kept)
            {
                if (replacing && incoming != null) { shownTrade = under; subheading.text = TradeText(under); }
                else if (under == OnRedraw) { shownTrade = under; subheading.text = "<color=#FFD27A>Draw new cards</color> in place of these"; }
                else if (onKeep == null && onRedraw != null) { shownTrade = under; subheading.text = subText; }
                else if (onKeep != null && under != -1) { shownTrade = under; subheading.text = OfferText(under); }
            }
            UpdateFoot(replacing ? backFoot : keepFoot, now, dt, age, elapsed);
            UpdateFoot(redrawFoot, now, dt, age, elapsed);
            UpdateHeld(now, dt, age, elapsed, under);
            UpdateThread(now, dt, pick, under);

            spotColor = Color.Lerp(spotColor, wantSpot, 1f - Mathf.Exp(-dt * 5f));
            spot.color = UiKit.Alpha(spotColor, 0.16f);
            if (takeLabel.gameObject.activeSelf)
            {
                float show = Mathf.Clamp01((age - 0.2f) / 0.3f) * (1f - Mathf.Clamp01(pick * 2.5f));
                takeLabel.alpha = show;
                dropLabel.alpha = show;
                swapLine.color = UiKit.Alpha(UiKit.Gold, 0.5f * show);
                swapGem.color = UiKit.Alpha(UiKit.Gold, show);
            }

            // The beam rises fast as the screen opens, then settles to a soft column.
            float rise = Mathf.Clamp01(age / 0.35f);
            float settle = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((age - 0.35f) / 0.8f));
            beam.color = UiKit.Alpha(beamColor, 0.55f * beamStrength * rise * settle * (1f - pick));
            beam.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(340f, 760f, 1f - settle) * (0.5f + 0.5f * rise), 1700f * UiKit.EaseOut(rise));

            if (Decided && pick >= 1f)
            {
                Card card = chosen >= 0 ? slots[chosen].card : null;
                Action<Card> done = onChosen;
                Action keep = redrawing ? onRedraw : onKeep;
                Close();
                if (card == null) { keep(); return; }
                if (done != null) done(card);   // may open the screen again for the next level
            }
        }

        // ------------------------------------------------------------------ content

        /// <summary>The swap subheading: what you give up for the incoming card ('held' = slot index, -1 = none yet).</summary>
        string TradeText(int held)
        {
            if (incoming == null) return "";
            string gain = "<color=#FFD27A>" + incoming.name + "</color>";
            if (held < 0 || held >= slots.Count || slots[held].card == null)
                return "Choose the card to give up for " + gain + ". It starts at rank 1";
            Card old = slots[held].card;
            string lose = "<color=#FF9A8A>" + old.name + " (rank " + RunCards.Rank(old) + ")</color>";
            return "Drop " + lose + " for " + gain + " at rank 1";
        }

        static Color ToneOf(Card card)
        {
            if (card.kind == CardKind.Route) return Color.Lerp(card.color, Color.white, 0.2f);
            return card.RarityColor;
        }

        void AnimateMotes(Slot s, float now, int index, bool on)
        {
            for (int m = 0; m < s.motes.Length; m++)
            {
                Image mote = s.motes[m];
                mote.enabled = on;
                if (!on) continue;
                float k = Mathf.Repeat(now * 0.32f + m * 0.21f + index * 0.37f, 1f);
                float x = (Mathf.Repeat(m * 0.618f + index * 0.29f, 1f) - 0.5f) * ArtW * 0.85f + Mathf.Sin(now * 1.7f + m) * 8f;
                mote.rectTransform.anchoredPosition = new Vector2(x, -Inset - ArtH + 20f + k * (ArtH - 30f));
                float size = 9f + 6f * Mathf.Repeat(m * 0.37f, 1f);
                mote.rectTransform.sizeDelta = new Vector2(size, size);
                mote.color = UiKit.Alpha(Color.Lerp(s.tone, Color.white, 0.4f), Mathf.Sin(k * Mathf.PI) * 0.85f);
            }
        }

        void Fill(Slot s, Card card, int index)
        {
            s.card = card;
            s.tone = ToneOf(card);
            s.lift = 0f;
            bool route = card.kind == CardKind.Route;
            bool isIncoming = index < 0;
            bool dropping = replacing && !isIncoming;   // a held card on the swap screen
            int held = RunCards.Rank(card);
            int rank = dropping ? Mathf.Max(1, held) : held + 1;   // the rank this pick would give (or, dropping, the rank held)
            s.fresh = -1;
            s.forcesDrop = !replacing && !route && RunCards.NeedsReplace(card, pickLevel) != null;

            // The painting (or, if a card has none, its letters in a glow).
            Texture2D art = UiKit.CardArt(card);
            s.picture.texture = art;
            s.picture.enabled = art != null;
            s.fallbackGlyph.enabled = art == null;
            s.artFallbackGlow.enabled = art == null;
            s.fallbackGlyph.text = card.glyph;

            s.title.text = card.name.ToUpper();
            s.title.color = card.kind == CardKind.Bargain ? new Color(1f, 0.78f, 0.8f) : Color.Lerp(s.tone, Color.white, route ? 0.35f : 0.55f);
            s.description.text = card.describe != null ? card.describe(Mathf.Min(rank, card.maxRank)) : "";

            string tag;
            switch (card.kind)
            {
                case CardKind.Bargain: tag = "BARGAIN"; break;
                case CardKind.Gift: tag = "GIFT"; break;
                case CardKind.Route: tag = "ROUTE"; break;
                case CardKind.Evolution: tag = "EVOLUTION"; break;
                case CardKind.Ability: tag = rank == 1 && !dropping ? "NEW ABILITY" : "ABILITY"; break;
                default: tag = rank == 1 && !dropping ? "NEW BLESSING" : "BLESSING"; break;
            }
            if (dropping) tag = "DROP";
            s.tag.text = tag;
            s.tag.color = dropping ? DropTone : card.kind == CardKind.Bargain ? BargainTone : Color.Lerp(s.tone, Color.white, 0.25f);
            s.badge.sizeDelta = new Vector2(s.tag.GetPreferredValues(tag).x + 30f, 28f);
            s.badgeBack.color = new Color(0.02f, 0.03f, 0.08f, 0.78f);

            // Active or passive (abilities and their evolutions).
            bool castable = card.kind == CardKind.Ability || card.kind == CardKind.Evolution;
            s.use.gameObject.SetActive(castable);
            if (castable)
            {
                // A card that has to replace another gets its key when you choose which.
                string key = card.IsActive && !isIncoming && RunCards.NeedsReplace(card, pickLevel) == null ? StarlitInput.AbilityKeyName(RunCards.KeyOf(card)) : "";
                string use = !card.IsActive ? "PASSIVE" : key.Length > 0 ? "ACTIVE  [" + key + "]" : "ACTIVE";
                s.useText.text = use;
                s.useText.color = card.IsActive ? UiKit.Night : UiKit.Ink;
                s.useBack.color = card.IsActive ? UiKit.Gold : new Color(0.02f, 0.03f, 0.08f, 0.78f);
                s.use.sizeDelta = new Vector2(s.useText.GetPreferredValues(use).x + 26f, 28f);
            }

            // Rank gems: lit for ranks held, the new one bright, the rest dark.
            bool showPips = card.kind == CardKind.Blessing || card.kind == CardKind.Ability;
            s.pipRow.gameObject.SetActive(showPips);
            int shown = 0;
            for (int p = 0; p < s.pips.Length; p++)
            {
                bool used = showPips && p < card.maxRank;
                s.pips[p].gameObject.SetActive(used);
                if (!used) continue;
                shown++;
                Color c = route ? card.color : s.tone;
                bool fresh = !dropping && p == rank - 1;
                if (fresh) s.fresh = p;
                if (p < rank - 1 || (dropping && p < rank)) c.a = 0.85f;
                else if (fresh) c = Color.Lerp(c, Color.white, 0.45f);
                else c = new Color(0.25f, 0.3f, 0.42f, 0.9f);
                s.pips[p].color = c;
                s.pips[p].rectTransform.localScale = Vector3.one * (fresh ? 1.25f : 1f);
            }
            for (int p = 0; p < s.pips.Length; p++)
                s.pips[p].rectTransform.anchoredPosition = new Vector2((p - (shown - 1) * 0.5f) * 21f, 0f);
            s.pipRow.sizeDelta = new Vector2(shown * 21f + 18f, 24f);

            s.body.color = card.kind == CardKind.Bargain ? BargainBody : route ? UiKit.Night : Color.Lerp(UiKit.Night, new Color(s.tone.r, s.tone.g, s.tone.b, 1f), card.rarity >= Rarity.Legendary ? 0.09f : 0.05f);
            s.frameInner.enabled = route || card.rarity >= Rarity.Uncommon;
            s.ribbon.gameObject.SetActive(!route);
            if (!route)
            {
                string label = Rarities.Name(card.rarity).ToUpper();
                s.ribbonText.text = label;
                float w = s.ribbonText.GetPreferredValues(label).x;
                s.ribbon.sizeDelta = new Vector2(w + 74f, 30f);
                s.ribbonGemL.sprite = s.ribbonGemR.sprite = UiKit.RarityGem(card.rarity);
                s.ribbonGemL.rectTransform.anchoredPosition = new Vector2(-w * 0.5f - 18f, 0f);
                s.ribbonGemR.rectTransform.anchoredPosition = new Vector2(w * 0.5f + 18f, 0f);
            }
            s.crest.enabled = route;
            s.tint.color = UiKit.Alpha(card.color, 0.05f);
            s.divider.color = UiKit.Alpha(s.tone, 0.55f);
            s.dividerGem.color = s.tone;
            s.crest.color = Color.Lerp(s.tone, Color.white, 0.4f);

            // Abilities say what they evolve with, so evolutions can be planned.
            s.note.text = "";
            Card evolved = card.kind == CardKind.Ability ? Cards.EvolutionOf(card.id) : null;
            if (dropping)
            {
                s.note.text = evolved != null && RunCards.Rank(evolved) > 0
                    ? "You lose rank " + rank + " and " + evolved.name
                    : "You lose rank " + rank + " of " + card.maxRank;
                s.note.color = UiKit.Alpha(DropTone, 0.95f);
                s.key.text = (index + 1).ToString();
                return;
            }
            if (isIncoming)
            {
                s.note.text = "Comes in at rank 1";
                s.note.color = UiKit.Alpha(UiKit.Gold, 0.95f);
                return;
            }
            if (s.forcesDrop)
            {
                s.note.text = "Slots full: you'll pick one to drop";
                s.note.color = UiKit.Alpha(new Color(1f, 0.7f, 0.6f), 0.95f);
                s.key.text = (index + 1).ToString();
                return;
            }
            if (card.kind == CardKind.Ability)
            {
                Card evolution = Cards.EvolutionOf(card.id);
                Card partner = evolution != null ? Cards.Find(evolution.requiresBlessing) : null;
                if (partner != null) s.note.text = "Evolves at rank 5 with " + partner.name;
            }
            else if (card.kind == CardKind.Blessing && rank > 1) s.note.text = "Rank " + rank + " of " + card.maxRank;
            s.note.color = UiKit.Alpha(card.kind == CardKind.Ability ? UiKit.Gold : UiKit.Muted, 0.9f);
            s.key.text = (index + 1).ToString();
        }

        void Layout(int count)
        {
            shownCount = Mathf.Min(count, slots.Count);
            bool swap = incomingSlot.root.gameObject.activeSelf;
            takeLabel.gameObject.SetActive(swap);
            dropLabel.gameObject.SetActive(swap);
            swapLine.gameObject.SetActive(swap);
            swapGem.gameObject.SetActive(swap);
            if (swap)
            {
                // The incoming card on the left, a gap with a gold line, then the held cards.
                int total = count + 1;
                float spacing = total > 5 ? SwapSpacing : TightSpacing;
                cardScale = total > 5 ? SwapScale : TightScale;
                cardY = -44f;
                float width = (total - 1) * spacing + SwapGap;
                float left = -width * 0.5f;
                incomingSlot.root.anchoredPosition = new Vector2(left, cardY);
                for (int i = 0; i < slots.Count; i++)
                    slots[i].root.anchoredPosition = new Vector2(left + SwapGap + (i + 1) * spacing, cardY);
                float firstHeld = left + SwapGap + spacing, lastHeld = left + SwapGap + count * spacing;
                takeLabel.rectTransform.anchoredPosition = new Vector2(left, LabelY);
                dropLabel.rectTransform.anchoredPosition = new Vector2((firstHeld + lastHeld) * 0.5f, LabelY);
                float mid = (left + firstHeld) * 0.5f;
                swapLine.rectTransform.anchoredPosition = new Vector2(mid, cardY);
                swapLine.rectTransform.sizeDelta = new Vector2(CardH * cardScale, 2f);
                swapGem.rectTransform.anchoredPosition = new Vector2(mid, cardY);
            }
            else
            {
                float spacing = count > 3 ? TightSpacing : Spacing;
                cardScale = count > 3 ? TightScale : 1f;
                cardY = -26f;
                for (int i = 0; i < slots.Count; i++)
                {
                    float x = (i - (count - 1) * 0.5f) * spacing;
                    slots[i].root.anchoredPosition = new Vector2(x, cardY);
                }
            }
            // Arrow keys move among the cards on show only.
            for (int i = 0; i < shownCount; i++)
            {
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = slots[(i + shownCount - 1) % shownCount].button;
                nav.selectOnRight = slots[(i + 1) % shownCount].button;
                if (replacing) nav.selectOnDown = backFoot.button;
                else if (onKeep != null) nav.selectOnDown = keepFoot.button;
                slots[i].button.navigation = nav;
            }
            Navigation backNav = new Navigation { mode = Navigation.Mode.Explicit };
            if (shownCount > 0) backNav.selectOnUp = slots[shownCount / 2].button;
            backFoot.button.navigation = backNav;
            keepFoot.button.navigation = backNav;
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            GameObject go = new GameObject("Card Pick", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            TouchControls.Fit(scaler);
            screen = go.AddComponent<CanvasGroup>();
            Transform root = go.transform;

            // Backdrop: the sea dimmed, darker at the top and bottom, a soft light behind the cards.
            Image dim = Stretch("Dim", root).gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.015f, 0.045f, 0.62f);
            dim.raycastTarget = true;
            Image top = UiKit.Image("Shade Top", root, UiKit.FadeDown, new Color(0.01f, 0.01f, 0.04f, 0.75f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000, 380));
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            Image bottom = UiKit.Image("Shade Bottom", root, UiKit.FadeUp, new Color(0.01f, 0.01f, 0.04f, 0.8f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 340));
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            Vector2 centre = new Vector2(0.5f, 0.5f);
            spot = UiKit.Image("Spot", root, UiKit.Glow, Color.white, centre, new Vector2(0, -20), new Vector2(1900, 1050));
            beam = UiKit.Image("Beam", root, UiKit.Glow, Color.clear, centre, new Vector2(0, -60), new Vector2(560, 1400));

            heading = UiKit.Text("Heading", root, "LEVEL 2", true, 70, UiKit.Gold, TextAlignmentOptions.Center, centre, new Vector2(0, 380), new Vector2(1400, 96), 12f);
            if (UiKit.TitleGlow != null) heading.fontSharedMaterial = UiKit.TitleGlow;
            ornamentL = UiKit.Image("Ornament L", root, UiKit.FadeSide, UiKit.Alpha(UiKit.Gold, 0.7f), centre, Vector2.zero, new Vector2(240, 2));
            ornamentR = UiKit.Image("Ornament R", root, UiKit.FadeSide, UiKit.Alpha(UiKit.Gold, 0.7f), centre, Vector2.zero, new Vector2(240, 2));
            gemL = UiKit.Image("Gem L", root, UiKit.Diamond, UiKit.Gold, centre, Vector2.zero, new Vector2(12, 12));
            gemR = UiKit.Image("Gem R", root, UiKit.Diamond, UiKit.Gold, centre, Vector2.zero, new Vector2(12, 12));
            subheading = UiKit.Text("Subheading", root, "Choose a blessing", false, 27, UiKit.Alpha(UiKit.Ink, 0.88f), TextAlignmentOptions.Center, centre, new Vector2(0, 326), new Vector2(1400, 44), 1f);
            hint = UiKit.Text("Hint", root, "<color=#FFD27A>1  2  3</color>   choose        <color=#FFD27A>ARROWS</color>   browse        <color=#FFD27A>ENTER</color>   take",
                false, 20, UiKit.Muted, TextAlignmentOptions.Center, centre, new Vector2(0, -408), new Vector2(1400, 34), 2f);

            for (int i = 0; i < MaxSlots; i++) slots.Add(BuildSlot(root, i));

            // Swapping: the incoming card (shown, not pickable), the two group labels and a line between them.
            incomingSlot = BuildSlot(root, -1);
            incomingSlot.root.name = "Incoming Card";
            incomingSlot.button.interactable = false;
            incomingSlot.button.navigation = new Navigation { mode = Navigation.Mode.None };
            incomingSlot.body.raycastTarget = false;
            incomingSlot.view.enabled = false;
            incomingSlot.keyBack.enabled = incomingSlot.keyRing.enabled = incomingSlot.key.enabled = false;
            incomingSlot.root.gameObject.SetActive(false);
            takeLabel = UiKit.Text("Take Label", root, "TAKING", true, 24, UiKit.Gold, TextAlignmentOptions.Center, centre, new Vector2(0, LabelY), new Vector2(360, 36), 8f);
            dropLabel = UiKit.Text("Drop Label", root, "DROP ONE", true, 24, DropTone, TextAlignmentOptions.Center, centre, new Vector2(0, LabelY), new Vector2(600, 36), 8f);
            swapLine = UiKit.Image("Swap Line", root, UiKit.FadeSide, UiKit.Gold, centre, Vector2.zero, new Vector2(400, 2));
            swapLine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            swapGem = UiKit.Image("Swap Gem", root, UiKit.Diamond, UiKit.Gold, centre, Vector2.zero, new Vector2(14, 14));
            takeLabel.gameObject.SetActive(false);
            dropLabel.gameObject.SetActive(false);
            swapLine.gameObject.SetActive(false);
            swapGem.gameObject.SetActive(false);

            BuildCues(root);
            canvas.enabled = false;
        }

        Slot BuildSlot(Transform parent, int index)
        {
            Slot s = new Slot();
            Vector2 centre = new Vector2(0.5f, 0.5f);
            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 bottom = new Vector2(0.5f, 0f);
            s.root = Rect("Card " + (index + 1), parent, centre, Vector2.zero, new Vector2(CardW, CardH));
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();
            Transform r = s.root;

            s.aura = UiKit.Image("Aura", r, UiKit.Glow, Color.clear, centre, Vector2.zero, new Vector2(CardW + 300, CardH + 300));
            s.shadow = UiKit.Image("Shadow", r, UiKit.Rounded, new Color(0f, 0f, 0.02f, 0.55f), centre, new Vector2(0, -16), new Vector2(CardW + 10, CardH + 10), true, 0.6f);
            s.body = UiKit.Image("Body", r, UiKit.Rounded, UiKit.Night, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            s.body.raycastTarget = true;
            s.tint = UiKit.Image("Tint", r, UiKit.FadeUp, Color.clear, bottom, new Vector2(0, 6), new Vector2(CardW - 12, CardH * 0.55f));
            s.tint.rectTransform.pivot = new Vector2(0.5f, 0f);

            s.button = s.root.gameObject.AddComponent<Button>();
            s.button.transition = Selectable.Transition.None;
            s.button.targetGraphic = s.body;
            int captured = index;
            s.button.onClick.AddListener(() => Choose(captured));
            s.view = s.root.gameObject.AddComponent<CardSlotView>();

            // The picture window, with rounded corners, fading into the card at the bottom.
            s.art = UiKit.Mask("Art", r, UiKit.Rounded, top, new Vector2(0, -Inset), new Vector2(ArtW, ArtH), 1.4f);
            s.art.pivot = new Vector2(0.5f, 1f);
            s.art.anchoredPosition = new Vector2(0, -Inset);
            s.artFallbackGlow = UiKit.Image("Glow", s.art, UiKit.Glow, Color.white, centre, Vector2.zero, new Vector2(260, 260));
            s.fallbackGlyph = UiKit.Text("Glyph", s.art, "", true, 90, Color.white, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(240, 140));
            s.picture = UiKit.Raw("Picture", s.art, null, centre, Vector2.zero, new Vector2(ArtW, ArtH));
            Image fade = UiKit.Image("Fade", s.art, UiKit.FadeUp, new Color(0.02f, 0.025f, 0.07f, 0.92f), bottom, Vector2.zero, new Vector2(ArtW, 96));
            fade.rectTransform.pivot = new Vector2(0.5f, 0f);
            Image topFade = UiKit.Image("Top Fade", s.art, UiKit.FadeDown, new Color(0.02f, 0.025f, 0.07f, 0.45f), top, Vector2.zero, new Vector2(ArtW, 70));
            topFade.rectTransform.pivot = new Vector2(0.5f, 1f);
            s.shine = UiKit.Image("Shine", s.art, UiKit.FadeSide, Color.clear, centre, Vector2.zero, new Vector2(70, ArtH * 2.2f));
            s.shine.rectTransform.localRotation = Quaternion.Euler(0, 0, -24f);
            s.shine.enabled = false;
            s.artEdge = UiKit.Image("Art Edge", r, UiKit.Outline, Color.white, top, new Vector2(0, -Inset), new Vector2(ArtW, ArtH), true, 1.4f);
            s.artEdge.rectTransform.pivot = new Vector2(0.5f, 1f);
            s.artEdge.rectTransform.anchoredPosition = new Vector2(0, -Inset);

            // Kind badge, top-left of the picture.
            s.badge = Rect("Badge", r, new Vector2(0f, 1f), new Vector2(Inset + 12, -Inset - 12), new Vector2(120, 28));
            s.badge.pivot = new Vector2(0f, 1f);
            s.badge.anchoredPosition = new Vector2(Inset + 12, -Inset - 12);
            s.badgeBack = UiKit.Image("Back", s.badge, UiKit.Pill, Color.black, centre, Vector2.zero, Vector2.zero, true, 1.15f);
            Stretchy(s.badgeBack.rectTransform);
            Image badgeEdge = UiKit.Image("Edge", s.badge, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.18f), centre, Vector2.zero, Vector2.zero, true, 0.7f);
            Stretchy(badgeEdge.rectTransform);
            s.tag = UiKit.Text("Tag", s.badge, "", false, 14, Color.white, TextAlignmentOptions.Center, centre, new Vector2(0, 0), new Vector2(200, 28), 4f);
            s.tag.fontStyle = FontStyles.Bold;
            Stretchy(s.tag.rectTransform);

            // Active / passive, top-right of the picture.
            s.use = Rect("Use", r, new Vector2(1f, 1f), Vector2.zero, new Vector2(100, 28));
            s.use.pivot = new Vector2(1f, 1f);
            s.use.anchoredPosition = new Vector2(-Inset - 12, -Inset - 12);
            s.useBack = UiKit.Image("Back", s.use, UiKit.Pill, UiKit.Gold, centre, Vector2.zero, Vector2.zero, true, 1.15f);
            Stretchy(s.useBack.rectTransform);
            Image useEdge = UiKit.Image("Edge", s.use, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.18f), centre, Vector2.zero, Vector2.zero, true, 0.7f);
            Stretchy(useEdge.rectTransform);
            s.useText = UiKit.Text("Text", s.use, "", false, 14, Color.white, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(200, 28), 3f);
            s.useText.fontStyle = FontStyles.Bold;
            Stretchy(s.useText.rectTransform);

            // Rank gems on the lower edge of the picture.
            s.pipRow = Rect("Ranks", r, top, new Vector2(0, -Inset - ArtH), new Vector2(120, 24));
            Image pipBack = UiKit.Image("Back", s.pipRow, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.92f), centre, Vector2.zero, Vector2.zero, true, 1.3f);
            Stretchy(pipBack.rectTransform);
            Image pipEdge = UiKit.Image("Edge", s.pipRow, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.16f), centre, Vector2.zero, Vector2.zero, true, 0.85f);
            Stretchy(pipEdge.rectTransform);
            s.pips = new Image[5];
            for (int p = 0; p < 5; p++) s.pips[p] = UiKit.Image("Rank " + (p + 1), s.pipRow, UiKit.Diamond, Color.white, centre, Vector2.zero, new Vector2(12, 12));

            s.title = UiKit.Text("Name", r, "", true, 30, UiKit.Gold, TextAlignmentOptions.Center, top, new Vector2(0, -Inset - ArtH - 22), new Vector2(CardW - 36, 44), 3f);
            s.title.rectTransform.pivot = new Vector2(0.5f, 1f);
            s.title.enableAutoSizing = true;
            s.title.fontSizeMin = 20f;
            s.title.fontSizeMax = 30f;
            s.title.textWrappingMode = TextWrappingModes.NoWrap;

            float divY = -Inset - ArtH - 74;
            s.divider = UiKit.Image("Divider", r, UiKit.FadeSide, Color.white, top, new Vector2(0, divY), new Vector2(230, 2));
            s.dividerGem = UiKit.Image("Divider Gem", r, UiKit.Diamond, Color.white, top, new Vector2(0, divY), new Vector2(10, 10));

            s.description = UiKit.Text("Description", r, "", false, 22, UiKit.Ink, TextAlignmentOptions.Top, top, new Vector2(0, divY - 16), new Vector2(CardW - 56, 150));
            s.description.rectTransform.pivot = new Vector2(0.5f, 1f);
            s.description.textWrappingMode = TextWrappingModes.Normal;
            s.description.enableAutoSizing = true;
            s.description.fontSizeMin = 16f;
            s.description.fontSizeMax = 22f;
            s.description.lineSpacing = 6f;

            s.note = UiKit.Text("Note", r, "", false, 16, UiKit.Gold, TextAlignmentOptions.Center, bottom, new Vector2(0, 62), new Vector2(CardW - 40, 26), 1f);
            s.note.fontStyle = FontStyles.Italic;

            // Key badge at the foot of the card.
            s.keyBack = UiKit.Image("Key", r, UiKit.Circle, new Color(0.02f, 0.03f, 0.08f, 1f), bottom, new Vector2(0, 26), new Vector2(34, 34));
            s.keyRing = UiKit.Image("Key Ring", r, UiKit.RingThin, Color.white, bottom, new Vector2(0, 26), new Vector2(34, 34));
            s.key = UiKit.Text("Key Text", r, "", true, 17, UiKit.Ink, TextAlignmentOptions.Center, bottom, new Vector2(0, 27), new Vector2(34, 34));
            if (Application.isMobilePlatform) s.keyBack.enabled = s.keyRing.enabled = s.key.enabled = false;   // number keys

            // Frame: an outer line in the card's tone, a faint inner line, a gem at the crown.
            s.frame = UiKit.Image("Frame", r, UiKit.Outline, Color.white, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            s.frameInner = UiKit.Image("Frame Inner", r, UiKit.OutlineThin, Color.white, centre, Vector2.zero, new Vector2(CardW - 12, CardH - 12), true, 0.5f);
            s.crestGlow = UiKit.Image("Crest Glow", r, UiKit.Glow, Color.white, top, new Vector2(0, 0), new Vector2(46, 46));
            s.crest = UiKit.Image("Crest", r, UiKit.Diamond, Color.white, top, new Vector2(0, 0), new Vector2(18, 18));

            // Rarity ribbon across the top edge: a gem, the rarity's name, a gem.
            s.ribbon = Rect("Rarity", r, top, new Vector2(0, 0), new Vector2(160, 30));
            s.ribbon.pivot = new Vector2(0.5f, 0.5f);
            s.ribbonBack = UiKit.Image("Back", s.ribbon, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.95f), centre, Vector2.zero, Vector2.zero, true, 1.2f);
            Stretchy(s.ribbonBack.rectTransform);
            Image ribbonEdge = UiKit.Image("Edge", s.ribbon, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.22f), centre, Vector2.zero, Vector2.zero, true, 0.8f);
            Stretchy(ribbonEdge.rectTransform);
            s.ribbonText = UiKit.Text("Name", s.ribbon, "", true, 15, Color.white, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(220, 30), 5f);
            s.ribbonGemL = UiKit.Image("Gem L", s.ribbon, UiKit.Circle, Color.white, centre, Vector2.zero, new Vector2(15, 15));
            s.ribbonGemR = UiKit.Image("Gem R", s.ribbon, UiKit.Circle, Color.white, centre, Vector2.zero, new Vector2(15, 15));

            // Motes that rise over the picture of Legendary and Mythic cards.
            s.motes = new Image[MoteCount];
            for (int m = 0; m < MoteCount; m++)
            {
                s.motes[m] = UiKit.Image("Mote " + (m + 1), r, UiKit.Sparkle, Color.clear, top, Vector2.zero, new Vector2(12, 12));
                s.motes[m].enabled = false;
            }
            s.dimmer = UiKit.Image("Dimmer", r, UiKit.Rounded, Color.clear, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            s.flash = UiKit.Image("Flash", r, UiKit.Rounded, Color.clear, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            return s;
        }

        static void Stretchy(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------ shared helpers (also used by other views)

        internal static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        internal static RectTransform Stretch(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        internal static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
                                     TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 box)
        {
            RectTransform rt = Rect(name, parent, anchor, position, box);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        internal static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rt = Rect(name, parent, anchor, position, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
