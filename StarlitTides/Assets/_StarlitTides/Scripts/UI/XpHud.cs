// XpHud: level, XP, the blessings you hold, and the ability bar.
//
//   (light)  LEVEL 4                12 / 18 XP        beside the light meter
//   (meter)  (~~~~~~~~~~~~~*------)               a glass tube filling with water (TideTube),
//                                                  the star riding on the water's front
//            (o)(o)(o)   (o)                          blessings with rank pips, then the bargains struck
//
//                 [ab][ab][ab][ab]  |  [dash][skills]  bottom centre (phones: top left, only the abilities)
//
// Ability slots show the card's painting; a dark sweep runs round while it
// recharges, the frame lights up when it's ready, and the slot flashes and
// pops when it fires. The active abilities come first, full size, with their
// key on a cap at the top; the cap turns gold when casting now would catch a
// hunter, and the slot shakes if the key comes too early. Passive ones follow,
// smaller and without a key. (Phones cast from TouchControls' buttons.) Each frame is in its card's rarity colour; evolved
// abilities get the shifting Mythic aurora. Open slots show as empty frames,
// and until level 8 a locked fourth slot shows "LV 8". Blessing chips are
// framed in their rarity colour too. The dash slot works the same way from the
// boat's dash cooldown; the little cards after it show the key that lists every skill held (SkillsView). The XP bar brightens and pulses as it nears full.
//
// Added at runtime under the HUD canvas (so it shows and hides with the HUD).
// The XP bar fills smoothly; on a level-up it runs to the end, flashes, and
// starts again.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class XpHud : MonoBehaviour
    {
        static readonly Color BarColor = new Color(0.55f, 1f, 0.78f);
        const float RowWidth = 600f, BarWidth = 300f, BarHeight = 22f, SlotSize = 70f, SlotGap = 12f, ChipSize = 34f, ChipStep = 42f, BargainGap = 18f, PassiveScale = 0.8f;
        static readonly Color CapWaiting = new Color(0.45f, 0.5f, 0.62f);

        static readonly CardKind[] ChipKinds = { CardKind.Blessing, CardKind.Bargain };

        class Slot
        {
            public RectTransform root;
            public Image glow, back, frame, sweep, flash;
            public RawImage art;
            public TextMeshProUGUI glyph, label;
            public Image[] pips;
            public Card card;
            public float pop;
            public bool wasReady;
            public RectTransform cap;   // the key that casts it
            public Image capBack;
            public TextMeshProUGUI capText;
            public float x, scale = 1f;
        }

        RectTransform root, barTip, chipRow, abilityRow;
        CanvasGroup abilityGroup;
        TextMeshProUGUI levelText, xpText;
        TideTube tube;
        Image barGlow, barTipGlow;
        readonly List<Slot> chips = new List<Slot>();
        readonly List<Slot> abilitySlots = new List<Slot>();
        Slot dash, skills;   // (skills: the key that lists everything held, SkillsView)
        Image divider;

        float shown;          // displayed fill (0..1, can run past 1 while catching up a level)
        int shownLevel = 1, levelTextShown = -1, xpShown = -1, xpNextShown = -1;
        float flash;
        bool iconsDirty = true, padNames;
        float lastDash = 1f;

        void OnEnable() { RunCards.OnChanged += MarkDirty; LevelSystem.OnLevelUp += HandleLevelUp; }
        void OnDisable() { RunCards.OnChanged -= MarkDirty; LevelSystem.OnLevelUp -= HandleLevelUp; }
        void MarkDirty() { iconsDirty = true; }
        void HandleLevelUp(int level) { flash = 1f; iconsDirty = true; }

        void LateUpdate()
        {
            if (root == null && !TryBuild()) return;
            LevelSystem levels = LevelSystem.Instance;
            if (levels == null) return;
            float dt = Time.unscaledDeltaTime;

            // The fill catches up smoothly; a level-up runs it to the end before it wraps.
            float target = levels.Progress01 + (levels.Level - shownLevel);
            shown = Mathf.MoveTowards(shown, target, dt * Mathf.Max(0.6f, Mathf.Abs(target - shown) * 4f));
            while (shown >= 1f && shownLevel < levels.Level) { shown -= 1f; shownLevel++; }
            if (levels.Level < shownLevel) { shownLevel = levels.Level; shown = levels.Progress01; }   // a new run

            float fill = Mathf.Clamp01(shown);
            flash = Mathf.MoveTowards(flash, 0f, dt * 1.5f);
            // Nearly full: the bar brightens and pulses, so the coming level-up is felt.
            float near = Mathf.Clamp01((fill - 0.75f) / 0.25f);
            float throb = near * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (4f + near * 4f)));
            float now = Time.unscaledTime, twinkle = 0.5f + 0.5f * Mathf.Sin(now * 4f);
            tube.Set(fill, Mathf.Max(flash, 0.35f * throb), now);
            barGlow.color = UiKit.Alpha(BarColor, 0.5f * flash + 0.3f * throb);
            barTip.anchoredPosition = new Vector2(tube.Front(0f), 0f);   // always on the water's front, so there is never a gap
            barTip.localScale = Vector3.one * (0.94f + 0.1f * twinkle + 0.4f * flash);
            barTipGlow.color = UiKit.Alpha(BarColor, 0.6f + 0.15f * twinkle);
            if (shownLevel != levelTextShown)
            {
                levelTextShown = shownLevel;
                levelText.text = "LEVEL <size=130%>" + shownLevel + "</size>";
            }
            int xp = Mathf.FloorToInt(levels.Xp), next = Mathf.RoundToInt(levels.XpToNext);
            if (xp != xpShown || next != xpNextShown)
            {
                xpShown = xp; xpNextShown = next;
                xpText.text = xp + " <color=#7F8AA8>/ " + next + " XP</color>";
            }

            if (padNames != StarlitInput.UsingGamepad) { padNames = StarlitInput.UsingGamepad; iconsDirty = true; }
            if (iconsDirty) RefreshIcons();
            UpdateAbilities(dt);
        }

        // ------------------------------------------------------------------ live state

        void UpdateAbilities(float dt)
        {
            GameManager game = GameManager.Instance;
            // (Not under the cards: their hints and the row of held cards stand in the same place.)
            bool show = game != null && (game.IsPlaying || game.State == GameState.Paused);
            abilityGroup.alpha = Mathf.MoveTowards(abilityGroup.alpha, show ? 1f : 0f, dt * 3f);

            AbilitySystem abilities = AbilitySystem.Instance;
            float now = Time.unscaledTime;
            for (int i = 0; i < abilitySlots.Count; i++)
            {
                Slot s = abilitySlots[i];
                if (s.card == null || !s.root.gameObject.activeSelf) continue;
                float ready = abilities != null ? abilities.Cooldown01(s.card.id) : 1f;
                bool fired = abilities != null && abilities.SinceFired(s.card.id) < 0.05f;
                Card evo = Cards.EvolutionOf(s.card.id);
                bool evolved = evo != null && RunCards.Rank(evo) > 0;
                Animate(s, ready, fired, evolved ? Rarities.Aurora(now, i) : s.card.RarityColor, s.card.color, now, dt, i);
                if (!s.card.IsActive || abilities == null) continue;
                bool good = abilities.Usable(s.card.id) && show && abilities.WouldCatch(s.card.id);
                s.capBack.color = Color.Lerp(s.capBack.color, good ? UiKit.Gold : abilities.Usable(s.card.id) ? UiKit.Ink : CapWaiting, dt * 12f);
                float early = 1f - abilities.SinceDenied(s.card.id) / 0.3f;
                s.root.anchoredPosition = new Vector2(s.x + (early > 0f ? Mathf.Sin(now * 70f) * 5f * early : 0f), 0f);
            }

            BoatController boat = BoatController.Instance;
            float d = boat != null ? boat.DashCooldown01 : 1f;
            bool dashed = d < lastDash - 0.2f;
            lastDash = d;
            Animate(dash, d, dashed, UiKit.Gold, new Color(1f, 0.85f, 0.55f), now, dt, 9);
        }

        static void Animate(Slot s, float ready, bool fired, Color tone, Color glowColor, float now, float dt, int i)
        {
            bool isReady = ready >= 0.999f;
            if (fired) s.pop = 1f;
            if (isReady && !s.wasReady && !fired) s.pop = Mathf.Max(s.pop, 0.45f);   // a small "ready" blink
            s.wasReady = isReady;
            s.pop = Mathf.MoveTowards(s.pop, 0f, dt * 2.8f);

            s.sweep.fillAmount = isReady ? 0f : 1f - ready;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3f + i);
            s.frame.color = UiKit.Alpha(Color.Lerp(tone, Color.white, s.pop * 0.6f), isReady ? 0.85f + 0.15f * pulse : 0.35f);
            s.glow.color = UiKit.Alpha(glowColor, (isReady ? 0.22f + 0.12f * pulse : 0f) + 0.6f * s.pop);
            s.art.color = isReady ? Color.white : new Color(0.62f, 0.66f, 0.78f);
            s.flash.color = UiKit.Alpha(Color.white, 0.6f * s.pop * s.pop);
            float scale = s.scale * (1f + 0.16f * s.pop * s.pop);
            s.root.localScale = new Vector3(scale, scale, 1f);
        }

        // ------------------------------------------------------------------ cards held

        void RefreshIcons()
        {
            iconsDirty = false;
            int level = LevelSystem.Instance != null ? LevelSystem.Instance.Level : 1;
            int open = RunCards.AbilitySlots(level);
            int chip = 0, ability = 0;
            // Active abilities first, in the order of their keys.
            List<Card> bar = RunCards.HeldIn(CardKind.Ability);
            List<Card> passive = bar.FindAll(c => !c.active);
            bar.RemoveAll(c => !c.active);
            bar.Sort((a, b) => RunCards.KeyOf(a).CompareTo(RunCards.KeyOf(b)));
            bar.AddRange(passive);
            foreach (Card card in bar)
            {
                if (ability >= open) break;
                Slot s = EnsureAbility(ability++);
                Show(s, card, RunCards.Rank(card));
                s.scale = card.active ? 1f : PassiveScale;
                ShowKey(s, StarlitInput.AbilityKeyName(RunCards.KeyOf(card)));   // (empty for a passive one, and on phones)
            }
            dash.label.text = StarlitInput.DashKeyName;
            ShowKey(skills, StarlitInput.SkillsKeyName);
            // Blessings, then a gap and the bargains in crimson. (An evolution shows as an aurora frame on its ability.)
            float chipX = ChipSize * 0.5f;
            foreach (CardKind kind in ChipKinds)
            {
                if (kind == CardKind.Bargain && chip > 0) chipX += BargainGap;
                foreach (KeyValuePair<Card, int> held in RunCards.Held)
                {
                    Card card = held.Key;
                    if (card.kind != kind || chip >= 8) continue;
                    Slot s = EnsureChip(chip++);
                    s.root.anchoredPosition = new Vector2(chipX, 2f);
                    chipX += ChipStep;
                    Show(s, card, held.Value);
                    s.frame.color = UiKit.Alpha(kind == CardKind.Bargain ? new Color(1f, 0.45f, 0.55f) : card.RarityColor, 0.8f);
                    s.glow.color = UiKit.Alpha(card.color, 0.25f);
                }
            }
            // Open slots as empty frames (once you hold an ability), and the slot that opens at level 8.
            int shown = ability;
            if (ability > 0)
            {
                for (; shown < open; shown++) ShowEmpty(EnsureAbility(shown), "");
                if (level < LevelSystem.UnlockSlotLevel) ShowEmpty(EnsureAbility(shown++), "LV " + LevelSystem.UnlockSlotLevel);
            }
            // The boat skin's own ability takes no slot: it sits last, with its own key if it has one.
            Card own = SkinForms.Button;
            if (own != null)
            {
                Slot s = EnsureAbility(shown++);
                Show(s, own, 1);
                s.scale = own.active ? 1f : PassiveScale;
                ShowKey(s, own.active ? StarlitInput.AbilityKeyName(StarlitInput.PowerKey) : "");
            }
            for (int i = shown; i < abilitySlots.Count; i++) { abilitySlots[i].root.gameObject.SetActive(false); abilitySlots[i].card = null; }
            ability = shown;
            for (int i = chip; i < chips.Count; i++) { chips[i].root.gameObject.SetActive(false); chips[i].card = null; }

            // Centre the ability row with the dash slot at its right end.
            float width = ability * SlotSize + Mathf.Max(0, ability - 1) * SlotGap;
            float total = width + (ability > 0 ? 34f : 0f) + SlotSize;
            float x = -total * 0.5f + SlotSize * 0.5f;
            if (Application.isMobilePlatform) x = (SlotSize - RowWidth) * 0.5f;   // phones: from the left, under the XP bar
            for (int i = 0; i < ability; i++) { abilitySlots[i].x = x; abilitySlots[i].root.anchoredPosition = new Vector2(x, 0f); x += SlotSize + SlotGap; }
            divider.enabled = ability > 0 && !Application.isMobilePlatform;
            if (ability > 0) { x += 34f - SlotGap; divider.rectTransform.anchoredPosition = new Vector2(x - SlotSize * 0.5f - 17f, 0f); }
            dash.root.anchoredPosition = new Vector2(x, 0f);
            skills.root.anchoredPosition = new Vector2(x + SlotSize + SlotGap, 0f);
            skills.root.gameObject.SetActive(!Application.isMobilePlatform && (ability > 0 || chip > 0));
        }

        static void ShowKey(Slot s, string key)
        {
            s.cap.gameObject.SetActive(key.Length > 0);
            s.capText.text = key;
            s.cap.sizeDelta = new Vector2(Mathf.Max(26f, s.capText.GetPreferredValues(key).x + 14f), 26f);
        }

        static void ShowEmpty(Slot s, string label)
        {
            bool locked = label.Length > 0;
            s.card = null;
            s.cap.gameObject.SetActive(false);
            s.root.gameObject.SetActive(true);
            s.root.localScale = Vector3.one * PassiveScale;
            s.art.enabled = false;
            s.glyph.enabled = true;
            s.glyph.text = locked ? "" : "+";
            s.glyph.color = new Color(0.5f, 0.58f, 0.75f, 0.35f);
            s.sweep.fillAmount = 0f;
            s.flash.color = Color.clear;
            s.glow.color = Color.clear;
            s.frame.color = new Color(0.6f, 0.68f, 0.85f, locked ? 0.14f : 0.28f);
            s.label.text = label;
            foreach (Image p in s.pips) p.gameObject.SetActive(false);
        }

        static void Show(Slot s, Card card, int rank)
        {
            s.label.text = "";
            s.card = card;
            s.root.gameObject.SetActive(true);
            Texture2D art = UiKit.CardArt(card);
            s.art.texture = art;
            s.art.enabled = art != null;
            s.glyph.enabled = art == null;
            s.glyph.text = card.glyph;
            s.glyph.color = card.color;
            for (int p = 0; p < s.pips.Length; p++)
            {
                bool used = (card.kind == CardKind.Blessing || card.kind == CardKind.Ability) && p < card.maxRank;
                s.pips[p].gameObject.SetActive(used);
                s.pips[p].color = p < rank ? Color.Lerp(card.color, Color.white, 0.3f) : new Color(0.3f, 0.35f, 0.48f, 0.8f);
                int n = Mathf.Min(card.maxRank, s.pips.Length);
                float step = s.pips[p].rectTransform.sizeDelta.x + 3f;
                s.pips[p].rectTransform.anchoredPosition = new Vector2((p - (n - 1) * 0.5f) * step, s.pips[p].rectTransform.anchoredPosition.y);
            }
        }

        // ------------------------------------------------------------------ building

        bool TryBuild()
        {
            HudView hud = HudView.Instance;
            if (hud == null) return false;
            Vector2 topLeft = new Vector2(0f, 1f);
            Vector2 left = new Vector2(0f, 0.5f);

            // Beside the light meter (HudSkin puts the meter at 40, -30, 150 wide).
            root = UiKit.Rect("Level", hud.transform, topLeft, new Vector2(HudSkin.Margin + 170f, -48f), new Vector2(BarWidth, 110f));
            Image shade = UiKit.Image("Shade", root, UiKit.Glow, new Color(0.01f, 0.01f, 0.05f, 0.38f), new Vector2(0.4f, 0.5f), new Vector2(-40f, 0f), new Vector2(BarWidth + 340f, 260f));
            shade.transform.SetAsFirstSibling();
            levelText = UiKit.Text("Level", root, "LEVEL 1", true, 20, UiKit.Gold, TextAlignmentOptions.BottomLeft, topLeft, new Vector2(0f, 6f), new Vector2(200, 34), 5f);
            UiKit.Shadow(levelText);
            xpText = UiKit.Text("XP", root, "", false, 15, UiKit.Ink, TextAlignmentOptions.BottomRight, new Vector2(1f, 1f), new Vector2(0f, 2f), new Vector2(170, 28), 1f);
            UiKit.Shadow(xpText);

            // XP bar: the glass tube, and the star on the water inside it.
            Vector2 centre = new Vector2(0.5f, 0.5f);
            RectTransform bar = UiKit.Rect("Bar", root, topLeft, new Vector2(0f, -35f), new Vector2(BarWidth, BarHeight));
            barGlow = UiKit.Image("Glow", bar, UiKit.Glow, Color.clear, centre, Vector2.zero, new Vector2(BarWidth + 80f, 84f));
            tube = UiKit.Rect("Tube", bar, centre, Vector2.zero, new Vector2(BarWidth, BarHeight)).gameObject.AddComponent<TideTube>();
            tube.raycastTarget = false;
            barTip = UiKit.Rect("Star", bar, left, Vector2.zero, Vector2.zero);
            barTip.pivot = centre;   // (UiKit.Rect puts the pivot at the anchor, which would push the star right of the water)
            barTipGlow = UiKit.Image("Glow", barTip, UiKit.Glow, Color.clear, centre, Vector2.zero, new Vector2(62f, 62f));
            UiKit.Image("Sparkle", barTip, UiKit.Sparkle, Color.white, centre, Vector2.zero, new Vector2(36f, 36f));

            chipRow = UiKit.Rect("Blessings", root, topLeft, new Vector2(0f, -62f), new Vector2(BarWidth, ChipSize + 12f));

            // The ability bar, bottom centre.
            abilityRow = UiKit.Rect("Abilities", hud.transform, new Vector2(0.5f, 0f), new Vector2(0f, 46f + SlotSize * 0.5f), new Vector2(RowWidth, SlotSize));
            abilityRow.pivot = new Vector2(0.5f, 0.5f);
            abilityGroup = abilityRow.gameObject.AddComponent<CanvasGroup>();
            abilityGroup.alpha = 0f;
            abilityGroup.blocksRaycasts = false;
            Image rowShade = UiKit.Image("Shade", abilityRow, UiKit.Glow, new Color(0.01f, 0.01f, 0.05f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(900f, 230f));
            rowShade.transform.SetAsFirstSibling();
            divider = UiKit.Image("Divider", abilityRow, UiKit.Diamond, UiKit.Alpha(UiKit.Gold, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f));
            dash = BuildSlot(abilityRow, "Dash", SlotSize, false);
            dash.art.texture = UiKit.CardArt(Cards.Find("swift_sail"));
            dash.art.enabled = dash.art.texture != null;
            dash.glyph.enabled = dash.art.texture == null;
            dash.glyph.text = "»";
            dash.label.text = "SPACE";
            foreach (Image p in dash.pips) p.gameObject.SetActive(false);
            skills = BuildSlot(abilityRow, "Skills", SlotSize, false);
            skills.root.localScale = Vector3.one * PassiveScale;
            skills.art.enabled = skills.glyph.enabled = false;
            skills.frame.color = UiKit.Alpha(UiKit.Ink, 0.3f);
            TouchControls.SkillsIcon(skills.back.transform, 0.9f, new Color(0.03f, 0.04f, 0.09f, 1f));
            if (Application.isMobilePlatform)
            {
                // The boat sails where the bar would sit, and the DASH button shows its own recharge:
                // the abilities go top left under the blessings, without the dash slot.
                dash.root.gameObject.SetActive(false);
                rowShade.enabled = false;
                abilityRow.anchorMin = abilityRow.anchorMax = topLeft;
                abilityRow.pivot = new Vector2(0f, 1f);
                abilityRow.anchoredPosition = new Vector2(HudSkin.Margin + 170f, -166f);
                abilityRow.localScale = Vector3.one * 0.9f;
            }
            return true;
        }

        Slot EnsureAbility(int index)
        {
            while (abilitySlots.Count <= index) abilitySlots.Add(BuildSlot(abilityRow, "Ability " + (abilitySlots.Count + 1), SlotSize, true));
            return abilitySlots[index];
        }

        Slot EnsureChip(int index)
        {
            while (chips.Count <= index)
            {
                Slot s = BuildSlot(chipRow, "Blessing " + (chips.Count + 1), ChipSize, true);
                s.root.anchorMin = s.root.anchorMax = new Vector2(0f, 0.5f);
                chips.Add(s);
            }
            return chips[index];
        }

        static Slot BuildSlot(Transform parent, string name, float size, bool pips)
        {
            Slot s = new Slot();
            Vector2 c = new Vector2(0.5f, 0.5f);
            bool small = size < 50f;
            float ppu = small ? 1.6f : 1f;
            s.root = UiKit.Rect(name, parent, c, Vector2.zero, new Vector2(size, size));
            s.glow = UiKit.Image("Glow", s.root, UiKit.Glow, Color.clear, c, Vector2.zero, new Vector2(size * 2.1f, size * 2.1f));
            s.back = UiKit.Image("Back", s.root, UiKit.RoundedSmall, new Color(0.015f, 0.02f, 0.06f, 0.85f), c, Vector2.zero, new Vector2(size, size), true, ppu);
            float inset = small ? 3f : 4f;
            RectTransform mask = UiKit.Mask("Picture", s.root, UiKit.RoundedSmall, c, Vector2.zero, new Vector2(size - inset * 2f, size - inset * 2f), ppu);
            s.art = UiKit.Raw("Art", mask, null, c, Vector2.zero, new Vector2(size - inset * 2f, size - inset * 2f));
            s.art.uvRect = UiKit.IconCrop;
            s.glyph = UiKit.Text("Glyph", mask, "", true, size * 0.4f, Color.white, TextAlignmentOptions.Center, c, Vector2.zero, new Vector2(size, size));
            s.sweep = UiKit.Image("Recharge", mask, UiKit.Circle, new Color(0.01f, 0.015f, 0.05f, 0.72f), c, Vector2.zero, new Vector2(size * 1.5f, size * 1.5f));
            s.sweep.type = Image.Type.Filled;
            s.sweep.fillMethod = Image.FillMethod.Radial360;
            s.sweep.fillOrigin = (int)Image.Origin360.Top;
            s.sweep.fillClockwise = false;
            s.sweep.fillAmount = 0f;
            s.flash = UiKit.Image("Flash", mask, null, Color.clear, c, Vector2.zero, new Vector2(size, size));
            s.frame = UiKit.Image("Frame", s.root, UiKit.OutlineThin, Color.white, c, Vector2.zero, new Vector2(size, size), true, small ? 1.2f : 0.8f);

            s.pips = new Image[5];
            float pip = small ? 5f : 7f;
            for (int p = 0; p < 5; p++)
            {
                s.pips[p] = UiKit.Image("Rank", s.root, UiKit.Diamond, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, -pip - 3f), new Vector2(pip, pip));
                s.pips[p].gameObject.SetActive(false);
            }
            s.label = UiKit.Text("Label", s.root, "", false, 12, UiKit.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(100f, 18f), 3f);
            if (!pips) foreach (Image p in s.pips) p.enabled = false;

            // The key cap, sitting on the top edge.
            s.cap = UiKit.Rect("Key", s.root, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(26f, 26f));
            UiKit.Image("Shade", s.cap, UiKit.Glow, new Color(0.01f, 0.01f, 0.05f, 0.6f), c, Vector2.zero, new Vector2(58f, 52f));
            s.capBack = UiKit.Image("Back", s.cap, UiKit.RoundedSmall, UiKit.Ink, c, Vector2.zero, Vector2.zero, true, 2f);
            s.capBack.rectTransform.anchorMin = Vector2.zero;
            s.capBack.rectTransform.anchorMax = Vector2.one;
            s.capText = UiKit.Text("Name", s.cap, "", true, 16, UiKit.Night, TextAlignmentOptions.Center, c, Vector2.zero, new Vector2(100f, 26f));
            s.cap.gameObject.SetActive(false);
            return s;
        }
    }
}
