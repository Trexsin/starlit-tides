// CardPickView: the level-up screen. Three cards, pick one.
//
// Each card is a small tarot-like plate: a painting of what it does at the
// top (UiKit.CardArt), its kind on a badge, its rank as gems on the edge of
// the picture, the name, an ornament, and what it does. The frame colour says
// what kind of card it is:
//
//   blessing   gold         ability    moonlit silver-blue
//   evolution  bright gold, with light running over the picture
//   bargain    crimson      gift       sea green      route   its own colour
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
    public class CardPickView : MonoBehaviour
    {
        public static CardPickView Instance { get; private set; }

        [Tooltip("Real seconds before a card can be picked.")]
        public float inputLock = 0.55f;
        [Tooltip("Real seconds the chosen card is shown before the screen closes.")]
        public float chooseTime = 0.42f;

        const float CardW = 372f, CardH = 576f, ArtW = 348f, ArtH = 244f, Inset = 12f, Spacing = 410f;

        static readonly Color AbilityTone = new Color(0.62f, 0.9f, 1f);
        static readonly Color BargainTone = new Color(1f, 0.42f, 0.52f);
        static readonly Color GiftTone = new Color(0.45f, 1f, 0.85f);
        static readonly Color EvolutionTone = new Color(1f, 0.86f, 0.42f);
        static readonly Color BargainBody = new Color(0.075f, 0.03f, 0.055f, 1f);
        static readonly Color EvolutionBody = new Color(0.065f, 0.055f, 0.045f, 1f);

        class Slot
        {
            public RectTransform root, art, pipRow, badge;
            public CanvasGroup group;
            public Button button;
            public CardSlotView view;
            public Image aura, shadow, body, tint, dimmer, frame, frameInner, crest, crestGlow, artEdge, shine, flash, badgeBack, divider, dividerGem, keyBack, keyRing, artFallbackGlow;
            public RawImage picture;
            public TextMeshProUGUI title, tag, description, note, key, fallbackGlyph;
            public Image[] pips;
            public Color tone;
            public float lift;
            public Card card;
        }

        Canvas canvas;
        CanvasGroup screen;
        TextMeshProUGUI heading, subheading, hint;
        Image spot, ornamentL, ornamentR, gemL, gemR;
        readonly List<Slot> slots = new List<Slot>();

        Action<Card> onChosen;
        bool open, unlocked;
        float openedAt;
        int chosen = -1;
        float chosenAt;
        Color spotColor = new Color(0.5f, 0.7f, 1f);

        public bool IsOpen { get { return open; } }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ open / choose

        public void Open(List<Card> cards, int level, Action<Card> done)
        {
            Open(cards, "LEVEL " + level, null, done);
        }

        /// <summary>Opens with a custom heading; a null subheading is worked out from the cards.</summary>
        public void Open(List<Card> cards, string title, string sub, Action<Card> done)
        {
            if (canvas == null) Build();
            onChosen = done;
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
            subheading.text = sub != null ? sub : anyEvolution ? "An ability is ready to evolve" : anyBargain ? "Choose a blessing, or strike a bargain" : "Choose a blessing";
            Layout(cards.Count);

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
            openedAt = Time.unscaledTime;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Choose(int index)
        {
            if (!open || !unlocked || chosen >= 0) return;
            if (index < 0 || index >= slots.Count || slots[index].card == null || !slots[index].root.gameObject.activeSelf) return;
            chosen = index;
            chosenAt = Time.unscaledTime;
            screen.interactable = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
        }

        void Close()
        {
            open = false;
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

            if (unlocked && chosen < 0)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Choose(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Choose(1);
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Choose(2);
                }
                // Keep something selected for keyboard / gamepad players.
                EventSystem es = EventSystem.current;
                if (es != null && es.currentSelectedGameObject == null && slots.Count > 0) es.SetSelectedGameObject(slots[0].button.gameObject);
            }

            float pick = chosen >= 0 ? Mathf.Clamp01((now - chosenAt) / chooseTime) : 0f;
            Color wantSpot = spotColor;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.card == null) continue;
                bool lit = chosen < 0 ? unlocked && s.view.Highlighted : i == chosen;
                if (lit) wantSpot = s.card.color;

                // Deal in one after another: rise, fade and settle with a little overshoot.
                float t = Mathf.Clamp01((age - 0.06f - i * 0.08f) / 0.42f);
                float appear = UiKit.EaseOutBack(t);
                s.lift = Mathf.MoveTowards(s.lift, lit ? 1f : 0f, dt * 6f);
                float lift = UiKit.EaseOut(s.lift);
                float bob = Mathf.Sin(now * 1.3f + i * 1.7f) * 3f;
                float y = -12f + (1f - appear) * -90f + lift * 18f + bob;
                float scale = Mathf.Lerp(0.92f, 1f, appear) * (1f + 0.035f * lift);
                float alpha = Mathf.Clamp01(t * 2.2f);
                if (chosen >= 0)
                {
                    if (i == chosen) { scale *= 1f + 0.07f * UiKit.EaseOut(pick); y += 10f * pick; }
                    else { scale *= 1f - 0.08f * pick; y -= 60f * pick * pick; alpha *= 1f - pick; }
                }
                s.root.anchoredPosition = new Vector2(s.root.anchoredPosition.x, y);
                s.root.localScale = new Vector3(scale, scale, 1f);
                s.group.alpha = alpha;

                // Frame and aura brighten on the card under the cursor.
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2.4f + i);
                s.frame.color = UiKit.Alpha(Color.Lerp(s.tone, Color.white, 0.15f * lift), Mathf.Lerp(0.55f, 1f, lift));
                s.frameInner.color = UiKit.Alpha(s.tone, Mathf.Lerp(0.12f, 0.28f, lift));
                s.aura.color = UiKit.Alpha(s.card.color, Mathf.Lerp(0.0f, 0.42f, lift) + 0.05f * pulse);
                s.crestGlow.color = UiKit.Alpha(s.tone, 0.2f + 0.3f * lift + 0.1f * pulse);
                s.artEdge.color = UiKit.Alpha(s.tone, Mathf.Lerp(0.25f, 0.6f, lift));
                s.keyRing.color = UiKit.Alpha(s.tone, Mathf.Lerp(0.35f, 0.9f, lift));
                s.dimmer.color = UiKit.Alpha(Color.black, unlocked && chosen < 0 ? 0.22f * (1f - lift) : 0f);
                if (s.artFallbackGlow.enabled) s.artFallbackGlow.color = UiKit.Alpha(s.card.color, 0.5f + 0.2f * pulse);

                // Light runs over the picture: always on evolutions, once on hover for the rest.
                bool evo = s.card.kind == CardKind.Evolution;
                float period = evo ? 2.6f : 3.4f;
                float sweep = ((now + i * 0.7f) % period) / 1.1f;
                bool running = (evo || lit) && sweep <= 1f;
                s.shine.enabled = running;
                if (running)
                {
                    s.shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-ArtW * 0.9f, ArtW * 0.9f, sweep), 0f);
                    s.shine.color = UiKit.Alpha(Color.white, (evo ? 0.16f : 0.1f) * Mathf.Sin(sweep * Mathf.PI));
                }

                float flash = i == chosen ? Mathf.Clamp01(1f - pick * 1.6f) : 0f;
                s.flash.color = UiKit.Alpha(Color.white, 0.55f * flash * flash);
            }

            spotColor = Color.Lerp(spotColor, wantSpot, 1f - Mathf.Exp(-dt * 5f));
            spot.color = UiKit.Alpha(spotColor, 0.16f);

            if (chosen >= 0 && pick >= 1f)
            {
                Card card = slots[chosen].card;
                Action<Card> done = onChosen;
                Close();
                if (done != null) done(card);   // may open the screen again for the next level
            }
        }

        // ------------------------------------------------------------------ content

        static Color ToneOf(Card card)
        {
            switch (card.kind)
            {
                case CardKind.Ability: return AbilityTone;
                case CardKind.Bargain: return BargainTone;
                case CardKind.Gift: return GiftTone;
                case CardKind.Evolution: return EvolutionTone;
                case CardKind.Route: return Color.Lerp(card.color, Color.white, 0.2f);
                default: return UiKit.Gold;
            }
        }

        void Fill(Slot s, Card card, int index)
        {
            s.card = card;
            s.tone = ToneOf(card);
            s.lift = 0f;
            int rank = RunCards.Rank(card) + 1;   // the rank this pick would give

            // The painting (or, if a card has none, its letters in a glow).
            Texture2D art = UiKit.CardArt(card);
            s.picture.texture = art;
            s.picture.enabled = art != null;
            s.fallbackGlyph.enabled = art == null;
            s.artFallbackGlow.enabled = art == null;
            s.fallbackGlyph.text = card.glyph;

            s.title.text = card.name.ToUpper();
            s.title.color = card.kind == CardKind.Bargain ? new Color(1f, 0.78f, 0.8f) : Color.Lerp(s.tone, Color.white, 0.35f);
            s.description.text = card.describe != null ? card.describe(Mathf.Min(rank, card.maxRank)) : "";

            string tag;
            switch (card.kind)
            {
                case CardKind.Bargain: tag = "BARGAIN"; break;
                case CardKind.Gift: tag = "GIFT"; break;
                case CardKind.Route: tag = "ROUTE"; break;
                case CardKind.Evolution: tag = "EVOLUTION"; break;
                case CardKind.Ability: tag = rank == 1 ? "NEW ABILITY" : "ABILITY"; break;
                default: tag = rank == 1 ? "NEW BLESSING" : "BLESSING"; break;
            }
            s.tag.text = tag;
            s.tag.color = Color.Lerp(s.tone, Color.white, 0.25f);
            s.badge.sizeDelta = new Vector2(s.tag.GetPreferredValues(tag).x + 30f, 28f);
            s.badgeBack.color = new Color(0.02f, 0.03f, 0.08f, 0.78f);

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
                Color c = card.color;
                if (p < rank - 1) c.a = 0.85f;
                else if (p == rank - 1) c = Color.Lerp(c, Color.white, 0.45f);
                else c = new Color(0.25f, 0.3f, 0.42f, 0.9f);
                s.pips[p].color = c;
                s.pips[p].rectTransform.localScale = Vector3.one * (p == rank - 1 ? 1.25f : 1f);
            }
            for (int p = 0; p < s.pips.Length; p++)
                s.pips[p].rectTransform.anchoredPosition = new Vector2((p - (shown - 1) * 0.5f) * 21f, 0f);
            s.pipRow.sizeDelta = new Vector2(shown * 21f + 18f, 24f);

            s.body.color = card.kind == CardKind.Bargain ? BargainBody : card.kind == CardKind.Evolution ? EvolutionBody : UiKit.Night;
            s.tint.color = UiKit.Alpha(card.color, 0.05f);
            s.divider.color = UiKit.Alpha(s.tone, 0.55f);
            s.dividerGem.color = s.tone;
            s.crest.color = Color.Lerp(s.tone, Color.white, 0.4f);

            // Abilities say what they evolve with, so evolutions can be planned.
            s.note.text = "";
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
            for (int i = 0; i < slots.Count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * Spacing;
                slots[i].root.anchoredPosition = new Vector2(x, -12f);
            }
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

            heading = UiKit.Text("Heading", root, "LEVEL 2", true, 70, UiKit.Gold, TextAlignmentOptions.Center, centre, new Vector2(0, 380), new Vector2(1400, 96), 12f);
            if (UiKit.TitleGlow != null) heading.fontSharedMaterial = UiKit.TitleGlow;
            ornamentL = UiKit.Image("Ornament L", root, UiKit.FadeSide, UiKit.Alpha(UiKit.Gold, 0.7f), centre, Vector2.zero, new Vector2(240, 2));
            ornamentR = UiKit.Image("Ornament R", root, UiKit.FadeSide, UiKit.Alpha(UiKit.Gold, 0.7f), centre, Vector2.zero, new Vector2(240, 2));
            gemL = UiKit.Image("Gem L", root, UiKit.Diamond, UiKit.Gold, centre, Vector2.zero, new Vector2(12, 12));
            gemR = UiKit.Image("Gem R", root, UiKit.Diamond, UiKit.Gold, centre, Vector2.zero, new Vector2(12, 12));
            subheading = UiKit.Text("Subheading", root, "Choose a blessing", false, 27, UiKit.Alpha(UiKit.Ink, 0.88f), TextAlignmentOptions.Center, centre, new Vector2(0, 318), new Vector2(1400, 44), 1f);
            hint = UiKit.Text("Hint", root, "<color=#FFD27A>1  2  3</color>   choose        <color=#FFD27A>ARROWS</color>   browse        <color=#FFD27A>ENTER</color>   take",
                false, 20, UiKit.Muted, TextAlignmentOptions.Center, centre, new Vector2(0, -408), new Vector2(1400, 34), 2f);

            for (int i = 0; i < 3; i++) slots.Add(BuildSlot(root, i));
            for (int i = 0; i < slots.Count; i++)
            {
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = slots[(i + slots.Count - 1) % slots.Count].button;
                nav.selectOnRight = slots[(i + 1) % slots.Count].button;
                slots[i].button.navigation = nav;
            }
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

            // Frame: an outer line in the card's tone, a faint inner line, a gem at the crown.
            s.frame = UiKit.Image("Frame", r, UiKit.Outline, Color.white, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            s.frameInner = UiKit.Image("Frame Inner", r, UiKit.OutlineThin, Color.white, centre, Vector2.zero, new Vector2(CardW - 12, CardH - 12), true, 0.5f);
            s.crestGlow = UiKit.Image("Crest Glow", r, UiKit.Glow, Color.white, top, new Vector2(0, 0), new Vector2(46, 46));
            s.crest = UiKit.Image("Crest", r, UiKit.Diamond, Color.white, top, new Vector2(0, 0), new Vector2(18, 18));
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
