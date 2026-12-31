// SkillsView: everything the boat has picked up on this voyage and what each of it does.
//
//        YOUR SKILLS                       level 7
//   ABILITIES                    BLESSINGS
//   [pic] Lantern Flare  ooo Q   [pic] Swift Sail  oo.
//         what it does now             what it does now
//   YOUR BOAT                    BARGAINS
//
// Tab (gamepad: the right stick pressed in; phones: the cards button beside pause) opens it at sea, and
// the pause menu has a button for it. The voyage waits while it is open (UIManager, Screen.Skills).
// Each text is the card's own (Card.describe) at the rank held, so it is always what the card does now.
// A long list scrolls: wheel, finger, up / down or the stick. Built in code the first time it is opened.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public class SkillsView : MonoBehaviour
    {
        public static SkillsView Instance { get; private set; }

        const float ListW = 1500f, ListH = 740f, ColumnGap = 44f, ColumnW = (ListW - ColumnGap) * 0.5f;
        const float RowH = 104f, RowGap = 10f, HeadH = 44f, GroupGap = 20f, Picture = 76f;
        static readonly Color BargainTone = new Color(1f, 0.45f, 0.55f);
        static readonly Vector2 C = new Vector2(0.5f, 0.5f), TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), L = new Vector2(0f, 0.5f);

        Canvas canvas;
        CanvasGroup screen;
        RectTransform content;
        ScrollRect scroll;
        TextMeshProUGUI under, keys;
        Button back;
        Image backEdge;
        readonly List<Image> aurora = new List<Image>();   // frames of evolved abilities
        float openedAt;

        public bool IsOpen { get { return canvas != null && canvas.enabled; } }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Called by UIManager.Show. 'atSea': opened straight from the voyage, not from the pause menu.</summary>
        public void SetOpen(bool on, bool atSea)
        {
            if (!on)
            {
                if (canvas != null) canvas.enabled = false;
                return;
            }
            if (canvas == null) Build();
            Fill();
            back.GetComponentInChildren<TextMeshProUGUI>().text = atSea ? "SAIL ON" : "BACK";
            keys.text = Application.isMobilePlatform ? "" : "<color=#FFD27A>" + StarlitInput.SkillsKeyName + "</color>  or  <color=#FFD27A>" + (StarlitInput.UsingGamepad ? "START" : "ESC") + "</color>";
            openedAt = Time.unscaledTime;
            screen.alpha = 0f;
            canvas.enabled = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(back.gameObject);
        }

        void Update()
        {
            if (!IsOpen) return;
            float now = Time.unscaledTime;
            screen.alpha = Mathf.Clamp01((now - openedAt) / 0.15f);
            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null) es.SetSelectedGameObject(back.gameObject);   // (a click beside it lets go of it)
            backEdge.color = UiKit.Alpha(UiKit.Gold, 0.7f + 0.3f * Mathf.Sin(now * 2.5f));
            for (int i = 0; i < aurora.Count; i++) aurora[i].color = Rarities.Aurora(now, i);

            float over = content.sizeDelta.y - ListH;
            if (over <= 0f) return;
            float move = 0f;
            Keyboard k = Keyboard.current;
            if (k != null) move = (k.upArrowKey.isPressed || k.wKey.isPressed ? 1f : 0f) - (k.downArrowKey.isPressed || k.sKey.isPressed ? 1f : 0f);
            Gamepad g = Gamepad.current;
            if (g != null) move += g.leftStick.ReadValue().y + g.dpad.ReadValue().y;
            if (Mathf.Abs(move) > 0.2f) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + move * 900f / over * Time.unscaledDeltaTime);
        }

        // ------------------------------------------------------------------ the list

        void Fill()
        {
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            aurora.Clear();

            // Abilities in the order of their keys, then the ones that work by themselves; an evolution sits under its ability.
            var abilities = new List<Card>();
            foreach (Card c in RunCards.HeldIn(CardKind.Ability)) if (c.active) abilities.Add(c);
            abilities.Sort((a, b) => RunCards.KeyOf(a).CompareTo(RunCards.KeyOf(b)));
            foreach (Card c in RunCards.HeldIn(CardKind.Ability)) if (!c.active) abilities.Add(c);

            float left = 0f, right = 0f;
            if (abilities.Count > 0) Head(0, ref left, "ABILITIES", UiKit.Gold);
            foreach (Card c in abilities)
            {
                CardRow(0, ref left, c);
                Card evolution = Cards.EvolutionOf(c.id);
                if (RunCards.Rank(evolution) > 0) CardRow(0, ref left, evolution);
            }
            if (SkinForms.PowerName.Length > 0)
            {
                Head(0, ref left, "YOUR BOAT", UiKit.Gold);
                Card own = SkinForms.Button;
                Row(0, ref left, SkinForms.PowerName, SkinForms.PowerDoes + ". Also " + SkinForms.PowerStat + ".", UiKit.CardArt(own), own != null ? own.glyph : Initials(SkinForms.PowerName),
                    own != null ? own.color : UiKit.Gold, Rarities.Color(SkinForms.Sailing.rarity), 0, 0, own != null && own.active ? StarlitInput.AbilityKeyName(StarlitInput.PowerKey) : "");
            }

            bool blessed = false, bargained = false;
            foreach (KeyValuePair<Card, int> held in RunCards.Held)
                if (held.Key.kind == CardKind.Blessing) { if (!blessed) { Head(1, ref right, "BLESSINGS", UiKit.Gold); blessed = true; } CardRow(1, ref right, held.Key); }
            foreach (KeyValuePair<Card, int> held in RunCards.Held)
                if (held.Key.kind == CardKind.Bargain) { if (!bargained) { Head(1, ref right, "BARGAINS", BargainTone); bargained = true; } CardRow(1, ref right, held.Key); }

            bool none = left + right <= 0f;
            if (none)
                UiKit.Text("None", content, "No skills yet.\nCatch orbs to level up, then pick your first one.", false, 30, UiKit.Ink, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0, -260), new Vector2(1200, 120));
            int level = LevelSystem.Instance != null ? LevelSystem.Instance.Level : 1;
            under.text = "Level " + level;
            float height = Mathf.Max(left, right);
            content.sizeDelta = new Vector2(ListW, height);
            scroll.vertical = height > ListH;
            scroll.verticalNormalizedPosition = 1f;
        }

        static string Initials(string name)
        {
            string s = "";
            foreach (string word in name.Split(' ')) if (s.Length < 2 && word.Length > 0) s += char.ToUpperInvariant(word[0]);
            return s;
        }

        static float ColumnX(int column) { return column * (ColumnW + ColumnGap); }

        void Head(int column, ref float y, string text, Color color)
        {
            if (y > 0f) y += GroupGap;
            UiKit.Text(text, content, text, true, 20, color, TextAlignmentOptions.Left, TopLeft, new Vector2(ColumnX(column) + 4f, -y), new Vector2(ColumnW, 30f), 6f);
            y += HeadH;
        }

        void CardRow(int column, ref float y, Card card)
        {
            int rank = RunCards.Rank(card);
            bool evolution = card.kind == CardKind.Evolution, bargain = card.kind == CardKind.Bargain;
            Image frame = Row(column, ref y, card.name, card.describe(rank), UiKit.CardArt(card), card.glyph, card.color, bargain ? BargainTone : card.RarityColor,
                              evolution || bargain ? 0 : rank, evolution || bargain ? 0 : card.maxRank,
                              evolution ? "EVOLVED" : card.IsActive ? StarlitInput.AbilityKeyName(RunCards.KeyOf(card)) : "");
            if (evolution) aurora.Add(frame);
        }

        Image Row(int column, ref float y, string title, string text, Texture2D art, string glyph, Color color, Color tone, int rank, int ranks, string tag)
        {
            RectTransform row = UiKit.Rect(title, content, TopLeft, new Vector2(ColumnX(column), -y), new Vector2(ColumnW, RowH));
            y += RowH + RowGap;
            UiKit.Image("Back", row, UiKit.Rounded, new Color(0.05f, 0.07f, 0.15f, 0.86f), C, Vector2.zero, new Vector2(ColumnW, RowH), true, 1.5f);
            UiKit.Image("Edge", row, UiKit.OutlineThin, UiKit.Alpha(tone, 0.3f), C, Vector2.zero, new Vector2(ColumnW, RowH), true, 0.9f);

            Vector2 size = new Vector2(Picture, Picture);
            RectTransform mask = UiKit.Mask("Picture", row, UiKit.RoundedSmall, L, new Vector2(14f, 0f), size);
            if (art != null) UiKit.Raw("Art", mask, art, C, Vector2.zero, size).uvRect = UiKit.IconCrop;
            else
            {
                UiKit.Image("Dark", mask, null, UiKit.Night, C, Vector2.zero, size);
                UiKit.Image("Light", mask, UiKit.Glow, UiKit.Alpha(color, 0.4f), C, Vector2.zero, size * 1.5f);
                UiKit.Text("Glyph", mask, glyph, true, 30, Color.Lerp(color, Color.white, 0.4f), TextAlignmentOptions.Center, C, Vector2.zero, size);
            }
            Image frame = UiKit.Image("Frame", row, UiKit.OutlineThin, tone, L, new Vector2(14f, 0f), size, true, 0.8f);

            const float textX = Picture + 32f;
            TextMeshProUGUI name = UiKit.Text("Name", row, title, true, 24, Color.Lerp(tone, Color.white, 0.55f), TextAlignmentOptions.Left, TopLeft, new Vector2(textX, -10f), new Vector2(400f, 32f), 1f);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            float pipX = textX + name.GetPreferredValues(title).x + 24f;
            for (int p = 0; p < ranks; p++)
                UiKit.Image("Rank", row, UiKit.Diamond, p < rank ? Color.Lerp(color, Color.white, 0.3f) : new Color(0.3f, 0.35f, 0.48f, 0.8f), TopLeft, new Vector2(pipX + p * 15f, -20f), new Vector2(12f, 12f));
            if (tag.Length > 0)
            {
                TextMeshProUGUI t = UiKit.Text("Tag", row, tag, true, 17, UiKit.Night, TextAlignmentOptions.Center, TopRight, new Vector2(-14f, -11f), new Vector2(100f, 28f));
                float width = Mathf.Max(30f, t.GetPreferredValues(tag).x + 20f);
                t.rectTransform.sizeDelta = new Vector2(width, 28f);
                Image cap = UiKit.Image("Cap", row, UiKit.RoundedSmall, UiKit.Gold, TopRight, new Vector2(-14f, -11f), new Vector2(width, 28f), true, 2f);
                cap.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
            }
            // (Long texts shrink a little rather than run out of the row.)
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\d[\d.]* (s|m)\b[.,:]?", "<nobr>$0</nobr>");   // ("22 s" stays on one line)
            TextMeshProUGUI does = UiKit.Text("Does", row, text, false, 21, UiKit.Ink, TextAlignmentOptions.TopLeft, TopLeft, new Vector2(textX, -43f), new Vector2(ColumnW - textX - 16f, 56f));
            does.enableAutoSizing = true;
            does.fontSizeMax = 21f;
            does.fontSizeMin = 15f;
            return frame;
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            GameObject go = new GameObject("Skills", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;   // (like the card picks: never up together)
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            TouchControls.Fit(scaler);
            screen = go.AddComponent<CanvasGroup>();
            Transform root = go.transform;

            Image dim = UiKit.Image("Dim", root, null, new Color(0.01f, 0.015f, 0.045f, 0.8f), C, Vector2.zero, new Vector2(6000, 4000));
            dim.raycastTarget = true;
            TextMeshProUGUI heading = UiKit.Text("Heading", root, "YOUR SKILLS", true, 54, UiKit.Gold, TextAlignmentOptions.Center, C, new Vector2(0, 466), new Vector2(1200, 76), 10f);
            if (UiKit.TitleGlow != null) heading.fontSharedMaterial = UiKit.TitleGlow;
            under = UiKit.Text("Level", root, "", false, 24, UiKit.Muted, TextAlignmentOptions.Center, C, new Vector2(0, 418), new Vector2(800, 34), 1f);

            RectTransform window = UiKit.Rect("List", root, C, new Vector2(0, 18), new Vector2(ListW + 8f, ListH));
            Image grip = window.gameObject.AddComponent<Image>();   // (something for the wheel and the finger to hold)
            grip.color = Color.clear;
            window.gameObject.AddComponent<RectMask2D>();
            content = UiKit.Rect("Content", window, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(ListW, ListH));
            scroll = window.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = window;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;

            Vector2 size = new Vector2(340, 72);
            RectTransform b = UiKit.Rect("Back Button", root, C, new Vector2(0, -426), size);
            Image face = UiKit.Image("Back", b, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.92f), C, Vector2.zero, size, true, 0.6f);
            face.raycastTarget = true;
            backEdge = UiKit.Image("Edge", b, UiKit.OutlineThin, UiKit.Gold, C, Vector2.zero, size, true, 0.5f);
            UiKit.Text("Label", b, "", true, 28, UiKit.Gold, TextAlignmentOptions.Center, C, Vector2.zero, size, 5f);
            back = b.gameObject.AddComponent<Button>();
            back.targetGraphic = face;
            back.navigation = new Navigation { mode = Navigation.Mode.None };   // (up and down scroll)
            back.onClick.AddListener(() => { UIManager ui = FindAnyObjectByType<UIManager>(); if (ui != null) ui.CloseSkills(); });
            keys = UiKit.Text("Keys", root, "", false, 20, UiKit.Muted, TextAlignmentOptions.Center, C, new Vector2(0, -486), new Vector2(600, 30), 1f);
            canvas.enabled = false;
        }
    }
}
