// XpHud: level, XP bar and the cards you hold, beside the light meter.
//
//   LEVEL 4                 12 / 18
//   [=============-------]
//   (S)(L)(M) ...           one emblem per card held, rank as small pips
//
// Added at runtime under the HUD canvas (so it shows and hides with the HUD),
// using the HUD's own fonts and sprites. The bar fills smoothly; on a level-up
// it fills to the end, flashes, and starts again.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class XpHud : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color BarColor = new Color(0.55f, 1f, 0.75f);

        RectTransform root;
        TextMeshProUGUI levelText, xpText;
        Image barFill, barGlow;
        readonly List<Image> icons = new List<Image>();
        readonly List<TextMeshProUGUI> iconLetters = new List<TextMeshProUGUI>();
        readonly List<Image[]> iconPips = new List<Image[]>();
        readonly List<Card> iconCards = new List<Card>();
        TMP_FontAsset titleFont, bodyFont;
        Sprite rounded, glow;

        float shown;          // displayed fill (0..1, can run past 1 while catching up a level)
        int shownLevel = 1;
        float flash;
        bool iconsDirty = true;

        void OnEnable() { RunCards.OnChanged += MarkDirty; LevelSystem.OnLevelUp += HandleLevelUp; }
        void OnDisable() { RunCards.OnChanged -= MarkDirty; LevelSystem.OnLevelUp -= HandleLevelUp; }
        void MarkDirty() { iconsDirty = true; }
        void HandleLevelUp(int level) { flash = 1f; }

        void LateUpdate()
        {
            if (root == null && !TryBuild()) return;
            LevelSystem levels = LevelSystem.Instance;
            if (levels == null) return;

            // The fill catches up smoothly; a level-up runs it to the end before it wraps.
            float target = levels.Progress01 + (levels.Level - shownLevel);
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * Mathf.Max(0.6f, Mathf.Abs(target - shown) * 4f));
            while (shown >= 1f && shownLevel < levels.Level) { shown -= 1f; shownLevel++; }
            if (levels.Level < shownLevel) { shownLevel = levels.Level; shown = levels.Progress01; }   // a new run

            barFill.fillAmount = Mathf.Clamp01(shown);
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 1.5f);
            Color g = BarColor; g.a = 0.55f * flash;   // only glows as a level comes up
            barGlow.color = g;
            barFill.color = Color.Lerp(BarColor, Color.white, flash * 0.7f);
            levelText.text = "LEVEL " + shownLevel;
            xpText.text = Mathf.FloorToInt(levels.Xp) + " / " + Mathf.RoundToInt(levels.XpToNext) + " XP";

            if (iconsDirty) RefreshIcons();
            UpdateAbilityIcons();
        }

        // Abilities: the emblem dims while recharging and pops when it fires.
        void UpdateAbilityIcons()
        {
            AbilitySystem abilities = AbilitySystem.Instance;
            if (abilities == null) return;
            for (int i = 0; i < iconCards.Count && i < icons.Count; i++)
            {
                Card card = iconCards[i];
                if (card.kind != CardKind.Ability) continue;
                float ready = abilities.Cooldown01(card.id);
                float fired = Mathf.Clamp01(1f - abilities.SinceFired(card.id) / 0.35f);
                Color c = card.color; c.a = Mathf.Lerp(0.25f, 0.9f, ready) + 0.1f * fired;
                icons[i].color = c;
                icons[i].rectTransform.localScale = Vector3.one * (1f + 0.35f * fired + (ready >= 1f ? 0.04f * Mathf.Sin(Time.unscaledTime * 4f + i) : 0f));
            }
        }

        bool TryBuild()
        {
            HudView hud = HudView.Instance;
            if (hud == null) return false;
            titleFont = hud.bestText != null ? hud.bestText.font : TMP_Settings.defaultFontAsset;
            bodyFont = hud.scoreText != null ? hud.scoreText.font : titleFont;
            rounded = hud.comboBar != null ? hud.comboBar.sprite : null;
            glow = hud.meterGlow != null ? hud.meterGlow.sprite : null;

            Vector2 topLeft = new Vector2(0f, 1f);
            root = Rect("XP", hud.transform, topLeft, new Vector2(252, -78), new Vector2(340, 110));
            levelText = Label("Level", root, "LEVEL 1", titleFont, 26, Gold, TextAlignmentOptions.Left, topLeft, Vector2.zero, new Vector2(200, 36));
            levelText.characterSpacing = 6f;
            xpText = Label("XP", root, "", bodyFont, 18, Muted, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(0, -6), new Vector2(160, 28));

            barGlow = Picture("Bar Glow", root, glow, BarColor, topLeft, new Vector2(-20, -28), new Vector2(380, 36));
            Image track = Picture("Bar Track", root, rounded, new Color(1f, 1f, 1f, 0.15f), topLeft, new Vector2(0, -40), new Vector2(340, 9));
            track.type = Image.Type.Sliced;
            barFill = Picture("Bar", root, rounded, BarColor, topLeft, new Vector2(0, -40), new Vector2(340, 9));
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0f;
            return true;
        }

        void RefreshIcons()
        {
            iconsDirty = false;
            int i = 0;
            foreach (KeyValuePair<Card, int> held in RunCards.Held)
            {
                if (i >= 12) break;
                EnsureIcon(i);
                Card card = held.Key;
                Color c = card.color; c.a = 0.85f;
                icons[i].color = c;
                icons[i].gameObject.SetActive(true);
                iconLetters[i].text = card.glyph;
                Image[] pips = iconPips[i];
                for (int p = 0; p < pips.Length; p++)
                {
                    bool used = (card.kind == CardKind.Blessing || card.kind == CardKind.Ability) && p < card.maxRank;
                    pips[p].gameObject.SetActive(used);
                    Color pc = card.color; pc.a = p < held.Value ? 0.95f : 0.2f;
                    pips[p].color = pc;
                }
                i++;
            }
            for (; i < icons.Count; i++) icons[i].gameObject.SetActive(false);
            iconCards.Clear();
            foreach (KeyValuePair<Card, int> held in RunCards.Held) { if (iconCards.Count >= 12) break; iconCards.Add(held.Key); }
        }

        void EnsureIcon(int index)
        {
            while (icons.Count <= index)
            {
                int n = icons.Count;
                Vector2 topLeft = new Vector2(0f, 1f);
                Image icon = Picture("Card " + n, root, glow, Color.white, topLeft, new Vector2(-6 + n * 30f, -56), new Vector2(40, 40));
                TextMeshProUGUI letter = Label("Glyph", icon.rectTransform, "", titleFont, 18, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 30));
                Image[] pips = new Image[5];
                for (int p = 0; p < 5; p++)
                {
                    pips[p] = Picture("Pip", icon.rectTransform, rounded, Color.white, new Vector2(0.5f, 0f), new Vector2((p - 2) * 6f, 1f), new Vector2(4, 3));
                }
                icons.Add(icon);
                iconLetters.Add(letter);
                iconPips.Add(pips);
            }
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
                                     TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 box)
        {
            RectTransform rt = Rect(name, parent, anchor, position, box);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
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
