// CardPickView: the level-up screen. Three cards, pick one.
//
// Built in code at runtime on its own overlay canvas, using the HUD's fonts
// and sprites so it matches the rest of the UI. Works with the mouse (hover
// and click), the keyboard (arrows + Enter, or 1 / 2 / 3) and a gamepad
// (d-pad + A).
//
// The cards stay locked for the first half second, so a dash press that was
// already on its way doesn't pick a card by accident.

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
        public float chooseTime = 0.3f;

        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color TextColor = new Color(0.85f, 0.93f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color PanelColor = new Color(0.03f, 0.05f, 0.12f, 0.95f);
        static readonly Color BargainPanel = new Color(0.13f, 0.035f, 0.07f, 0.95f);
        static readonly Color EvolutionPanel = new Color(0.14f, 0.1f, 0.03f, 0.96f);

        class Slot
        {
            public RectTransform root;
            public CanvasGroup group;
            public Button button;
            public CardSlotView view;
            public Image edge, panel, emblem;
            public TextMeshProUGUI glyph, title, tag, description, key;
            public Image[] pips;
            public Card card;
        }

        Canvas canvas;
        CanvasGroup screen;
        TextMeshProUGUI heading, subheading, hint;
        readonly List<Slot> slots = new List<Slot>();
        TMP_FontAsset titleFont, bodyFont;
        Material titleGlow;
        Sprite rounded, glow;

        Action<Card> onChosen;
        bool open, unlocked;
        float openedAt;
        int chosen = -1;
        float chosenAt;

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
            float age = now - openedAt;
            screen.alpha = Mathf.Clamp01(age / 0.2f);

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
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.card == null) continue;
                // Cards deal in one after another with a little overshoot.
                float t = Mathf.Clamp01((age - i * 0.07f) / 0.32f);
                float appear = EaseOutBack(t);
                bool lit = chosen < 0 ? unlocked && s.view.Highlighted : i == chosen;
                float scale = appear * (lit ? 1.06f : 1f);
                if (chosen >= 0) scale *= i == chosen ? 1f + 0.08f * pick : 1f - 0.1f * pick;
                s.root.localScale = new Vector3(scale, scale, 1f);
                s.group.alpha = Mathf.Clamp01(t * 2f) * (chosen >= 0 && i != chosen ? 1f - pick : 1f);

                Color edge = s.card.color;
                edge.a = lit ? 0.95f : 0.28f;
                s.edge.color = edge;
                Color e = s.card.color;
                e.a = (lit ? 0.75f : 0.45f) + 0.1f * Mathf.Sin(now * 3f + i);
                s.emblem.color = e;
            }

            if (chosen >= 0 && pick >= 1f)
            {
                Card card = slots[chosen].card;
                Action<Card> done = onChosen;
                Close();
                if (done != null) done(card);   // may open the screen again for the next level
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        // ------------------------------------------------------------------ content

        void Fill(Slot s, Card card, int index)
        {
            s.card = card;
            int rank = RunCards.Rank(card) + 1;   // the rank this pick would give
            s.glyph.text = card.glyph;
            s.title.text = card.name.ToUpper();
            s.description.text = card.describe != null ? card.describe(Mathf.Min(rank, card.maxRank)) : "";

            switch (card.kind)
            {
                case CardKind.Bargain:
                    s.tag.text = "BARGAIN";
                    s.tag.color = new Color(1f, 0.55f, 0.6f);
                    break;
                case CardKind.Gift:
                    s.tag.text = "GIFT";
                    s.tag.color = Muted;
                    break;
                case CardKind.Route:
                    s.tag.text = "ROUTE";
                    s.tag.color = card.color;
                    break;
                case CardKind.Evolution:
                    s.tag.text = "EVOLUTION";
                    s.tag.color = Gold;
                    break;
                case CardKind.Ability:
                    s.tag.text = rank == 1 ? "NEW ABILITY" : "ABILITY  \u2022  RANK " + rank + " OF " + card.maxRank;
                    s.tag.color = rank == 1 ? new Color(0.6f, 0.95f, 1f) : Muted;
                    break;
                default:
                    s.tag.text = rank == 1 ? "NEW BLESSING" : "RANK " + rank + " OF " + card.maxRank;
                    s.tag.color = rank == 1 ? Gold : Muted;
                    break;
            }

            bool showPips = card.kind == CardKind.Blessing || card.kind == CardKind.Ability;
            for (int p = 0; p < s.pips.Length; p++)
            {
                bool used = showPips && p < card.maxRank;
                s.pips[p].gameObject.SetActive(used);
                if (!used) continue;
                Color c = card.color;
                c.a = p < rank - 1 ? 0.9f : p == rank - 1 ? 1f : 0.18f;
                s.pips[p].color = p == rank - 1 ? Color.Lerp(c, Color.white, 0.35f) : c;
            }
            s.panel.color = card.kind == CardKind.Bargain ? BargainPanel : card.kind == CardKind.Evolution ? EvolutionPanel : PanelColor;

            // Abilities say what they evolve with, so evolutions can be planned.
            if (card.kind == CardKind.Ability)
            {
                Card evolution = Cards.EvolutionOf(card.id);
                Card partner = evolution != null ? Cards.Find(evolution.requiresBlessing) : null;
                if (partner != null)
                    s.description.text += "\n<size=78%><color=#FFD27A>Evolves at rank 5 with " + partner.name + "</color></size>";
            }
            s.key.text = (index + 1).ToString();
        }

        void Layout(int count)
        {
            float spacing = 440f;
            for (int i = 0; i < slots.Count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * spacing;
                slots[i].root.anchoredPosition = new Vector2(x, -20f);
            }
        }

        // ------------------------------------------------------------------ building

        void FindStyle()
        {
            HudView hud = HudView.Instance != null ? HudView.Instance : FindAnyObjectByType<HudView>();
            if (hud != null)
            {
                if (hud.bestText != null) titleFont = hud.bestText.font;
                if (hud.scoreText != null) bodyFont = hud.scoreText.font;
                if (hud.comboText != null) titleGlow = hud.comboText.fontSharedMaterial;
                if (hud.comboBar != null) rounded = hud.comboBar.sprite;
                if (hud.meterGlow != null) glow = hud.meterGlow.sprite;
            }
            if (titleFont == null) titleFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = titleFont;
        }

        void Build()
        {
            FindStyle();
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

            Image dim = Stretch("Dim", go.transform).gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.7f);

            Vector2 centre = new Vector2(0.5f, 0.5f);
            heading = Label("Heading", go.transform, "LEVEL 2", titleFont, 72, Gold, TextAlignmentOptions.Center, centre, new Vector2(0, 345), new Vector2(1400, 100));
            if (titleGlow != null) heading.fontSharedMaterial = titleGlow;
            heading.characterSpacing = 10f;
            subheading = Label("Subheading", go.transform, "Choose a blessing", bodyFont, 32, TextColor, TextAlignmentOptions.Center, centre, new Vector2(0, 272), new Vector2(1400, 50));
            hint = Label("Hint", go.transform, "Click a card, press 1  2  3, or use the arrows and Enter", bodyFont, 24, Muted, TextAlignmentOptions.Center, centre, new Vector2(0, -350), new Vector2(1400, 40));

            for (int i = 0; i < 3; i++) slots.Add(BuildSlot(go.transform, i));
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
            s.root = Rect("Card " + (index + 1), parent, centre, Vector2.zero, new Vector2(400, 520));
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();

            s.edge = Picture("Edge", s.root, rounded, Color.white, centre, Vector2.zero, new Vector2(412, 532));
            s.edge.type = Image.Type.Sliced;
            s.panel = Picture("Panel", s.root, rounded, PanelColor, centre, Vector2.zero, new Vector2(400, 520));
            s.panel.type = Image.Type.Sliced;
            s.panel.raycastTarget = true;

            s.button = s.root.gameObject.AddComponent<Button>();
            s.button.transition = Selectable.Transition.None;
            s.button.targetGraphic = s.panel;
            int captured = index;
            s.button.onClick.AddListener(() => Choose(captured));
            s.view = s.root.gameObject.AddComponent<CardSlotView>();

            s.emblem = Picture("Emblem", s.root, glow, Color.white, top, new Vector2(0, -40), new Vector2(200, 200));
            s.glyph = Label("Glyph", s.root, "", titleFont, 86, Color.white, TextAlignmentOptions.Center, top, new Vector2(0, -78), new Vector2(200, 120));
            s.glyph.enableAutoSizing = true;
            s.glyph.fontSizeMin = 40f;
            s.glyph.fontSizeMax = 86f;
            if (titleGlow != null) s.glyph.fontSharedMaterial = titleGlow;
            s.title = Label("Name", s.root, "", titleFont, 34, Gold, TextAlignmentOptions.Center, top, new Vector2(0, -232), new Vector2(370, 50));
            s.title.characterSpacing = 3f;
            s.tag = Label("Tag", s.root, "", bodyFont, 20, Muted, TextAlignmentOptions.Center, top, new Vector2(0, -282), new Vector2(370, 30));
            s.tag.characterSpacing = 5f;

            s.pips = new Image[5];
            for (int p = 0; p < 5; p++)
            {
                s.pips[p] = Picture("Pip " + (p + 1), s.root, rounded, Color.white, top, new Vector2((p - 2) * 34f, -322), new Vector2(26, 7));
                s.pips[p].type = Image.Type.Sliced;
            }

            s.description = Label("Description", s.root, "", bodyFont, 27, TextColor, TextAlignmentOptions.Top, top, new Vector2(0, -338), new Vector2(350, 142));
            s.description.enableAutoSizing = true;
            s.description.fontSizeMin = 19f;
            s.description.fontSizeMax = 27f;
            s.key = Label("Key", s.root, "", bodyFont, 22, Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(60, 30));
            return s;
        }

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
