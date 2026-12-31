// HarbourView.Shipyard: the harbour's fourth tab, where the boat skins are
// bought and worn.
//
// Left, the stage: the chosen boat rocking in its own light (BoatPreview), framed
// in its rarity's colour, its name, epithet and rarity over the top and a line of
// lore under it. Right, the six skins in a column (paper / accent / glow swatch,
// name, rarity gem, and EQUIPPED, OWNED or the price), and under them the button:
// BUY, SET SAIL, or SAILING when the boat already wears it. Everything changes with a click, never
// because the mouse passed over it: a click on a boat puts it on the stage and, if it is owned, to sea.
// Only the button spends pearls (or Enter on the row, for keyboard and gamepad).
// The rows squeeze to fit however many skins there are, so the last one never
// sits under the button.
// A skin that evolves (SkinForms) has its three forms at the stage's top right: a click (or left /
// right) wears an earned one. An earlier look keeps the highest form's ability and stat. A form not
// earned yet can be looked at. One just earned says NEW, on its button, on the boat's row, on the tab
// and on the menu's harbour button, until the Shipyard has shown it. Along
// the bottom, over the lore: the quests that earn the next form (QuestStrip).
// Dragging the boat, with the mouse or a finger, turns it all the way round (StageTurn; the gamepad's
// right stick does it too). A small DRAG TO TURN says so until someone has.
// Legendary rows shimmer gold; the Mythic row's frame drifts through the aurora.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public partial class HarbourView
    {
        class SkinRow
        {
            public BoatSkin skin;
            public RectTransform rt;
            public Button button;
            public Image aura, bg, edge, gem, chip, chipEdge, pearl;
            public TextMeshProUGUI name, rarity, state;
            public float punch;
        }

        const float StageX = -296f, StageY = -40f, StageW = 1088f, StageH = 712f;
        const float ListX = 568f, ListW = 540f, ListTop = 240f, ListSpan = 560f;

        readonly List<SkinRow> skinRows = new List<SkinRow>();
        BoatPreview preview;
        RawImage stage;
        StageTurn stageTurn;
        CanvasGroup turnHint;
        BoatSkin shownSkin;
        Image stageEdge, stageGlow, sGem, actBg, actEdge;
        TextMeshProUGUI sName, sEpithet, sRarity, sLine, actText, actNote;
        RectTransform actRt;
        float actPunch;
        int shownForm = 1;
        GameObject formRoot;
        QuestStrip quests;
        readonly Image[] formBg = new Image[SkinForms.Highest], formEdge = new Image[SkinForms.Highest];
        readonly TextMeshProUGUI[] formText = new TextMeshProUGUI[SkinForms.Highest];
        TextMeshProUGUI formAbility, formDoes, formStat, formNote;
        static readonly string[] Numerals = { "I", "II", "III" };
        readonly TextMeshProUGUI[] formState = new TextMeshProUGUI[SkinForms.Highest];
        BoatSkin fresh;      // its new form is on the stage for the first time
        SkinRow hovered;     // the row under the mouse: lit, nothing more
        Vector2 lastMouse = new Vector2(-1f, -1f);

        static float RowGap { get { return Mathf.Min(92f, ListSpan / Mathf.Max(1, BoatSkins.All.Length)); } }

        static Color RarityTint(Rarity r, float time, float offset = 0f)
        {
            return r == Rarity.Mythic ? Rarities.Aurora(time, offset) : Rarities.Color(r);
        }

        // ------------------------------------------------------------------ building

        void BuildShipyard(Transform root)
        {
            // The stage.
            RectTransform frame = UiKit.Rect("Stage", root, C, new Vector2(StageX, StageY), new Vector2(StageW, StageH));
            stageGlow = UiKit.Image("Glow", frame, UiKit.Glow, Color.clear, C, Vector2.zero, new Vector2(StageW + 220, StageH + 220));
            UiKit.Image("Back", frame, UiKit.Rounded, new Color(0.016f, 0.022f, 0.055f, 1f), C, Vector2.zero, new Vector2(StageW, StageH), true);
            stage = UiKit.Raw("Boat", frame, null, C, Vector2.zero, new Vector2(StageW - 16, StageH - 16));
            stage.raycastTarget = true;   // (dragging turns the boat)
            stageTurn = stage.gameObject.AddComponent<StageTurn>();
            UiKit.Image("Shade Top", frame, UiKit.FadeDown, new Color(0.01f, 0.015f, 0.04f, 0.75f), new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(StageW - 16, 190));
            UiKit.Image("Shade Bottom", frame, UiKit.FadeUp, new Color(0.01f, 0.015f, 0.04f, 0.7f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(StageW - 16, 130));
            stageEdge = UiKit.Image("Edge", frame, UiKit.OutlineThin, Hairline, C, Vector2.zero, new Vector2(StageW, StageH), true);

            Vector2 topLeft = new Vector2(0f, 1f);
            sGem = UiKit.Image("Gem", frame, UiKit.Diamond, Gold, topLeft, new Vector2(46, -48), new Vector2(18, 18));
            sRarity = UiKit.Text("Rarity", frame, "", true, 16, Gold, TextAlignmentOptions.Left, topLeft, new Vector2(66, -48), new Vector2(320, 24), 6f);
            sName = UiKit.Text("Name", frame, "", true, 44, Ink, TextAlignmentOptions.Left, topLeft, new Vector2(36, -96), new Vector2(800, 58), 3f);
            sName.textWrappingMode = TextWrappingModes.NoWrap;
            if (UiKit.TitleGlow != null) sName.fontSharedMaterial = UiKit.TitleGlow;
            sEpithet = UiKit.Text("Epithet", frame, "", false, 20, UiKit.Alpha(Ink, 0.7f), TextAlignmentOptions.Left, topLeft, new Vector2(38, -140), new Vector2(800, 28));
            sEpithet.fontStyle |= FontStyles.Italic;
            sLine = UiKit.Text("Lore", frame, "", false, 19, UiKit.Alpha(Ink, 0.82f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0, 38), new Vector2(StageW - 120, 30));
            UiKit.Shadow(sName);
            UiKit.Shadow(sLine);

            RectTransform turn = UiKit.Rect("Turn Hint", frame, L, new Vector2(36, -20), new Vector2(230, 30));
            UiKit.Shadow(UiKit.Text("Arrows", turn, "<  >", true, 20, Gold, TextAlignmentOptions.Left, L, Vector2.zero, new Vector2(60, 30), 2f));
            UiKit.Shadow(UiKit.Text("Text", turn, "DRAG TO TURN", true, 15, UiKit.Alpha(Ink, 0.85f), TextAlignmentOptions.Left, L, new Vector2(52, 0), new Vector2(200, 30), 4f));
            turnHint = turn.gameObject.AddComponent<CanvasGroup>();

            BuildForms(frame);
            quests = new QuestStrip(frame, new Vector2(0.5f, 0f), new Vector2(0, 134), StageW - 48);

            // The list.
            UiKit.Text("Heading", root, "THE SHIPYARD", true, 17, UiKit.Alpha(Gold, 0.85f), TextAlignmentOptions.Left, C, new Vector2(ListX - ListW * 0.5f + 160, 292), new Vector2(320, 24), 6f);
            UiKit.Text("Note", root, "Sail a boat and finish its quests to evolve it.", false, 15, Muted, TextAlignmentOptions.Right, C, new Vector2(ListX + ListW * 0.5f - 170, 292), new Vector2(340, 22));
            for (int i = 0; i < BoatSkins.All.Length; i++) skinRows.Add(BuildSkinRow(root, BoatSkins.All[i], new Vector2(ListX, ListTop - i * RowGap)));

            // The button.
            actRt = UiKit.Rect("Act", root, C, new Vector2(ListX, -342), new Vector2(ListW, 64));
            actBg = UiKit.Image("Back", actRt, UiKit.Pill, Gold, C, Vector2.zero, new Vector2(ListW, 64), true, 1.2f);
            actBg.raycastTarget = true;
            actEdge = UiKit.Image("Edge", actRt, UiKit.OutlineThin, Color.clear, C, Vector2.zero, new Vector2(ListW, 64), true, 1f);
            actText = UiKit.Text("Label", actRt, "", true, 22, DarkText, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(ListW - 40, 56), 4f);
            actText.textWrappingMode = TextWrappingModes.NoWrap;
            Bold(actText);
            Button b = actRt.gameObject.AddComponent<Button>();
            b.targetGraphic = actBg;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => ActOn(shownSkin, true));
            actNote = UiKit.Text("Act Note", root, "", false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(ListX, -392), new Vector2(ListW, 22));
        }

        // The stage's top right: I, II, III, then the ability, the stat and what the form still asks for.
        void BuildForms(RectTransform frame)
        {
            Vector2 topRight = new Vector2(1f, 1f);
            RectTransform root = UiKit.Rect("Forms", frame, topRight, Vector2.zero, Vector2.zero);
            formRoot = root.gameObject;
            for (int i = 0; i < SkinForms.Highest; i++)
            {
                int form = i + 1;
                Vector2 size = new Vector2(112, 54);
                RectTransform rt = UiKit.Rect("Form " + form, root, topRight, new Vector2(-36 - (SkinForms.Highest - form) * 122, -24), size);
                formBg[i] = UiKit.Image("Back", rt, UiKit.Pill, ChipDark, C, Vector2.zero, size, true, 1.6f);
                formBg[i].raycastTarget = true;
                formEdge[i] = UiKit.Image("Edge", rt, UiKit.OutlineThin, Hairline, C, Vector2.zero, size, true, 1.4f);
                formText[i] = UiKit.Text("Numeral", rt, Numerals[i], true, 19, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 9), new Vector2(size.x, 28), 2f);
                Bold(formText[i]);
                formState[i] = UiKit.Text("State", rt, "", true, 12, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -13), new Vector2(size.x, 18), 2f);
                Bold(formState[i]);
                Button b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = formBg[i];
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => PickForm(form));
            }
            formAbility = UiKit.Text("Ability", root, "", false, 18, Ink, TextAlignmentOptions.Right, topRight, new Vector2(-38, -84), new Vector2(640, 26));
            formDoes = UiKit.Text("Does", root, "", false, 17, Ink, TextAlignmentOptions.Right, topRight, new Vector2(-38, -108), new Vector2(490, 24));
            formStat = UiKit.Text("Stat", root, "", false, 17, UiKit.Alpha(Ink, 0.8f), TextAlignmentOptions.Right, topRight, new Vector2(-38, -132), new Vector2(490, 24));
            formNote = UiKit.Text("Note", root, "", false, 16, Muted, TextAlignmentOptions.Right, topRight, new Vector2(-38, -156), new Vector2(490, 22));
            foreach (TextMeshProUGUI t in new[] { formAbility, formDoes, formStat, formNote }) UiKit.Shadow(t);
        }

        SkinRow BuildSkinRow(Transform parent, BoatSkin skin, Vector2 position)
        {
            var r = new SkinRow { skin = skin };
            Vector2 size = new Vector2(ListW, Mathf.Min(80f, RowGap - 8f));
            r.rt = UiKit.Rect("Skin " + skin.id, parent, C, position, size);
            r.aura = UiKit.Image("Aura", r.rt, UiKit.Glow, Color.clear, C, Vector2.zero, size + new Vector2(140, 120));
            r.bg = UiKit.Image("Back", r.rt, UiKit.Rounded, Surface, C, Vector2.zero, size, true, 1.6f);
            r.bg.raycastTarget = true;
            r.edge = UiKit.Image("Edge", r.rt, UiKit.OutlineThin, Hairline, C, Vector2.zero, size, true, 1.1f);
            UiKit.Image("Rarity Bar", r.rt, UiKit.Pill, UiKit.Alpha(Rarities.Color(skin.rarity), 0.85f), L, new Vector2(8, 0), new Vector2(4, 52), true, 4f);

            // Swatch: three overlapping discs (paper, accent, glow).
            for (int k = 2; k >= 0; k--)
            {
                Vector2 at = new Vector2(30 + k * 16, 0);
                UiKit.Image("Swatch Ring " + k, r.rt, UiKit.Circle, new Color(0.02f, 0.03f, 0.07f, 1f), L, at - new Vector2(2, 0), new Vector2(34, 34));
                UiKit.Image("Swatch " + k, r.rt, UiKit.Circle, skin.swatch[k], L, at, new Vector2(30, 30));
            }
            r.name = UiKit.Text("Name", r.rt, skin.name, true, 21, Ink, TextAlignmentOptions.Left, L, new Vector2(104, 12), new Vector2(260, 28), 1f);
            r.name.textWrappingMode = TextWrappingModes.NoWrap;
            r.name.enableAutoSizing = true;
            r.name.fontSizeMin = 15f;
            r.name.fontSizeMax = 21f;
            r.gem = UiKit.Image("Gem", r.rt, UiKit.RarityGem(skin.rarity), Rarities.Color(skin.rarity), L, new Vector2(106, -15), new Vector2(12, 12));
            r.rarity = UiKit.Text("Rarity", r.rt, Rarities.Name(skin.rarity).ToUpper(), true, 12, Rarities.Color(skin.rarity), TextAlignmentOptions.Left, L, new Vector2(122, -15), new Vector2(200, 18), 4f);

            r.chip = UiKit.Image("Chip", r.rt, UiKit.Pill, ChipDark, R, new Vector2(-16, 0), new Vector2(132, 38), true, 1.6f);
            r.chipEdge = UiKit.Image("Edge", r.chip.rectTransform, UiKit.OutlineThin, UiKit.Alpha(Pearl, 0.2f), C, Vector2.zero, new Vector2(132, 38), true, 1.4f);
            r.pearl = UiKit.Image("Pearl", r.chip.rectTransform, PearlSprite, Color.white, L, new Vector2(24, 0), new Vector2(16, 16));
            r.state = UiKit.Text("State", r.chip.rectTransform, "", true, 15, Pearl, TextAlignmentOptions.Center, C, new Vector2(6, 1), new Vector2(124, 34), 2f);
            r.state.textWrappingMode = TextWrappingModes.NoWrap;
            Bold(r.state);

            r.button = r.rt.gameObject.AddComponent<Button>();
            r.button.transition = Selectable.Transition.None;
            r.button.targetGraphic = r.bg;
            r.button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
            r.button.onClick.AddListener(() => ActOn(r.skin, false));
            return r;
        }

        // ------------------------------------------------------------------ the stage

        void ShowStage(bool on)
        {
            if (on && preview == null)
            {
                preview = new BoatPreview(1272, 832);
                if (stage != null) stage.texture = preview.Texture;
                stageTurn.preview = preview;
            }
            if (preview == null) return;
            if (on) lastMouse = new Vector2(-1f, -1f);
            preview.SetActive(on);
            hovered = null;
            fresh = null;
            if (!on) return;
            BoatSkin s = shownSkin != null ? shownSkin : BoatSkins.Equipped;
            if (!SkinForms.IsNew(s))   // a boat with a new form comes first, the one being sailed before the others
            {
                if (SkinForms.IsNew(BoatSkins.Equipped)) s = BoatSkins.Equipped;
                else foreach (BoatSkin other in BoatSkins.All) if (SkinForms.IsNew(other)) { s = other; break; }
            }
            shownSkin = s;
            Arrive(s);   // (a voyage may have brought a form since)
            Show(s);
            Refresh();
        }

        // Which form of a boat the stage starts with: a new one the first time, else the one it wears.
        void Arrive(BoatSkin s)
        {
            shownForm = SkinForms.Look(s);
            fresh = SkinForms.IsNew(s) ? s : null;
            if (fresh == null) return;
            shownForm = SkinForms.Earned(s);
            SkinForms.MarkSeen(s);
            actPunch = 1f;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Claim);
        }

        void Show(BoatSkin skin)
        {
            if (skin == null) return;
            bool changed = skin != shownSkin;
            shownSkin = skin;
            if (changed) Arrive(skin);
            if (preview != null && tab == 3 && open) preview.Show(skin, shownForm);
            if (changed) Refresh();
        }

        GameObject FirstSkinRow()
        {
            BoatSkin s = shownSkin != null ? shownSkin : BoatSkins.Equipped;
            foreach (SkinRow r in skinRows) if (r.skin == s) return r.button.gameObject;
            return skinRows.Count > 0 ? skinRows[0].button.gameObject : null;
        }

        bool SelectSkinRow(GameObject selected)
        {
            foreach (SkinRow r in skinRows)
            {
                if (r.button.gameObject != selected) continue;
                if (r != hovered) hovered = null;   // (picked with keys)
                Show(r.skin);
                return true;
            }
            return false;
        }

        /// <summary>Lights the skin row under the mouse. The stage keeps the boat it has until a click.</summary>
        void HoverSkinRow()
        {
            Mouse m = Mouse.current;
            if (m == null || canvas == null) return;
            Vector2 p = m.position.ReadValue();
            if ((p - lastMouse).sqrMagnitude < 1f) return;
            bool first = lastMouse.x < 0f;
            lastMouse = p;
            hovered = null;
            if (first) return;   // the tab just opened under a resting mouse
            Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            foreach (SkinRow r in skinRows)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(r.rt, p, uiCam)) continue;
                hovered = r;
                return;
            }
        }

        // A click or a tap, not Enter or a gamepad button.
        static bool Pointed
        {
            get
            {
                Mouse m = Mouse.current;
                Touchscreen touch = Touchscreen.current;
                return (m != null && m.leftButton.wasReleasedThisFrame) || (touch != null && touch.primaryTouch.press.wasReleasedThisFrame);
            }
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Puts a form on the stage, and on the boat if it has been earned.</summary>
        void PickForm(int form)
        {
            if (!open || SkinForms.Of(shownSkin) == null || form < 1 || form > SkinForms.Highest) return;
            bool earned = BoatSkins.Owns(shownSkin) && form <= SkinForms.Earned(shownSkin);
            if (form == shownForm && (!earned || form == SkinForms.Look(shownSkin))) return;   // (a new form can be on the stage while an earlier look is still worn)
            shownForm = form;
            if (earned) SkinForms.SetLook(shownSkin, form);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(earned ? AudioManager.Ui.Equip : AudioManager.Ui.Click);
            Show(shownSkin);
            RefreshShipyard();
        }

        void ReadFormKeys()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((kb != null && kb.leftArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.left.wasPressedThisFrame)) PickForm(shownForm - 1);
            else if ((kb != null && kb.rightArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.right.wasPressedThisFrame)) PickForm(shownForm + 1);
        }

        void ActOn(BoatSkin skin, bool fromButton)
        {
            if (!open || skin == null) return;
            SkinRow row = skinRows.Find(x => x.skin == skin);
            if (row != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(row.button.gameObject);   // the stage follows the selected row
            Show(skin);
            if (!fromButton && Pointed && !BoatSkins.Owns(skin))
            {   // looking costs nothing: the button buys
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Click);
                return;
            }
            bool done = false;
            if (BoatSkins.IsEquipped(skin)) done = false;
            else if (BoatSkins.Owns(skin)) { BoatSkins.Equip(skin); done = true; }
            else if (BoatSkins.CanBuy(skin)) { done = BoatSkins.Buy(skin); if (done) pursePunch = 1f; }
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayUi(done ? AudioManager.Ui.Equip : BoatSkins.Owns(skin) ? AudioManager.Ui.Click : AudioManager.Ui.Deny);
            if (done) { actPunch = 1f; if (row != null) row.punch = 1f; }
            else if (row != null && !BoatSkins.Owns(skin)) row.punch = -1f;   // a shake: not enough pearls
            Refresh();
        }

        // ------------------------------------------------------------------ refresh / animate

        void RefreshShipyard()
        {
            if (skinRows.Count == 0) return;
            int total = Pearls.Total;
            foreach (SkinRow r in skinRows)
            {
                BoatSkin s = r.skin;
                bool owned = BoatSkins.Owns(s), worn = BoatSkins.IsEquipped(s);
                r.pearl.enabled = !owned;
                if (worn)
                {
                    r.state.text = "SAILING";
                    r.state.color = DarkText;
                    r.chip.color = Gold;
                    r.chipEdge.color = Color.clear;
                }
                else if (BoatSkins.Locked(s))
                {
                    r.pearl.enabled = false;
                    r.state.text = "LOCKED";
                    r.state.color = UiKit.Alpha(Muted, 0.8f);
                    r.chip.color = ChipDark;
                    r.chipEdge.color = UiKit.Alpha(Muted, 0.2f);
                }
                else if (owned)
                {
                    r.state.text = "OWNED";
                    r.state.color = Ink;
                    r.chip.color = new Color(1f, 1f, 1f, 0.006f);
                    r.chipEdge.color = UiKit.Alpha(Ink, 0.3f);
                }
                else
                {
                    bool afford = total >= s.cost;
                    r.state.text = "    " + s.cost;
                    r.state.color = afford ? Pearl : UiKit.Alpha(Muted, 0.8f);
                    r.chip.color = ChipDark;
                    r.chipEdge.color = UiKit.Alpha(Pearl, afford ? 0.35f : 0.15f);
                    r.pearl.color = afford ? Color.white : new Color(0.5f, 0.55f, 0.65f, 0.7f);
                }
                if (owned && (s == fresh || SkinForms.IsNew(s)))
                {
                    r.state.text = "NEW FORM";
                    r.state.color = DarkText;
                    r.chip.color = Coral;
                    r.chipEdge.color = Color.clear;
                }
                r.name.color = worn ? Gold : Ink;
                int earned = owned ? SkinForms.Earned(s) : 1;
                r.rarity.text = Rarities.Name(s.rarity).ToUpper() + (earned > 1 ? "   FORM " + Numerals[earned - 1] : "");
            }

            BoatSkin k = shownSkin != null ? shownSkin : BoatSkins.Equipped;
            if (k == null || sName == null) return;
            sName.text = k.name;
            sEpithet.text = SkinForms.Epithet(k, shownForm);
            RefreshForms(k);
            sLine.text = k.line;
            sRarity.text = Rarities.Name(k.rarity).ToUpper();
            sGem.sprite = UiKit.RarityGem(k.rarity);

            bool kOwned = BoatSkins.Owns(k), kWorn = BoatSkins.IsEquipped(k);
            if (kWorn)
            {
                actBg.color = UiKit.Alpha(Gold, 0.12f);
                actEdge.color = UiKit.Alpha(Gold, 0.5f);
                actText.text = "SAILING IN IT NOW";
                actText.color = Gold;
                actNote.text = "Your boat wears it on every voyage";
            }
            else if (kOwned)
            {
                actBg.color = Gold;
                actEdge.color = Color.clear;
                actText.text = "SET SAIL IN IT";
                actText.color = DarkText;
                actNote.text = "Yours to wear whenever you like";
            }
            else if (BoatSkins.Locked(k))
            {
                actBg.color = ChipDark;
                actEdge.color = UiKit.Alpha(Muted, 0.25f);
                actText.text = "LOCKED";
                actText.color = UiKit.Alpha(Muted, 0.8f);
                actNote.text = k.unlockNote;
            }
            else if (total >= k.cost)
            {
                actBg.color = Gold;
                actEdge.color = Color.clear;
                actText.text = "BUY   " + k.cost + " PEARLS";
                actText.color = DarkText;
                actNote.text = "You have " + total + (total == 1 ? " pearl" : " pearls");
            }
            else
            {
                actBg.color = ChipDark;
                actEdge.color = UiKit.Alpha(Pearl, 0.25f);
                actText.text = k.cost + " PEARLS";
                actText.color = UiKit.Alpha(Pearl, 0.6f);
                actNote.text = (k.cost - total) + " more to find   ·   you have " + total;
            }
        }

        void RefreshForms(BoatSkin k)
        {
            SkinForms.Path path = SkinForms.Of(k);
            formRoot.SetActive(path != null);
            quests.Show(null, 0, false);
            stage.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (path == null) return;
            int earned = BoatSkins.Owns(k) ? SkinForms.Earned(k) : 0, look = earned > 0 ? SkinForms.Look(k) : 0;
            quests.Show(k, Mathf.Max(shownForm, Mathf.Max(1, earned) + 1), false);
            if (quests.Visible) stage.uvRect = new Rect(0f, -0.06f, 1f, 1f);   // the boat a little higher, clear of the quests
            for (int i = 0; i < SkinForms.Highest; i++)
            {
                int form = i + 1;
                bool on = form == shownForm;
                formBg[i].color = on ? (form <= earned ? Gold : new Color(0.2f, 0.23f, 0.34f, 1f)) : ChipDark;
                formText[i].color = on ? (form <= earned ? DarkText : Ink) : form <= earned ? Ink : UiKit.Alpha(Muted, 0.6f);
                formEdge[i].color = form == look ? UiKit.Alpha(Gold, 0.8f) : UiKit.Alpha(Ink, form <= earned ? 0.3f : 0.1f);
                bool isNew = k == fresh && form == earned;
                formState[i].text = isNew ? "NEW" : earned == 0 ? "PREVIEW" : form == look ? "WEARING" : form <= earned ? "WEAR" : "LOCKED";
                formState[i].color = isNew && !on ? Coral : UiKit.Alpha(formText[i].color, on ? 0.85f : 0.7f);
            }
            if (shownForm == 1 && earned < 2)
            {
                formAbility.text = "<color=#FFD27A>" + path.ability + "</color>   sleeps until form II";
                formDoes.text = formStat.text = formNote.text = "";
                return;
            }
            // Whatever look it wears, an evolved boat has the highest form's ability and stat.
            int power = shownForm <= earned ? earned : shownForm;
            formAbility.text = "<color=#FFD27A>" + path.ability + "</color>";
            formDoes.text = path.describe(power);
            formStat.text = path.stat(power);
            if (shownForm <= earned)
            {
                bool isFresh = k == fresh && shownForm == earned;
                formNote.text = isFresh ? (look == earned ? "A new form! Its power is yours in any look" : "A new form! Click it to wear it") : shownForm < earned ? "Form " + Numerals[earned - 1] + "'s power stays with this look" : "Yours in any look, on every voyage but the Daily";
                formNote.color = isFresh ? Gold : Muted;
                return;
            }
            formNote.text = shownForm > 2 && earned < 2 ? "Not earned yet: form II comes first" : "Not earned yet";
            formNote.color = Pearl;
        }

        void AnimateShipyard(GameObject selected, float pulse)
        {
            if (tab != 3 || skinRows.Count == 0) return;
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            HoverSkinRow();
            if (preview != null)
            {
                Gamepad pad = Gamepad.current;
                float stick = pad != null ? pad.rightStick.ReadValue().x : 0f;
                if (Mathf.Abs(stick) > 0.15f) preview.Turn(-stick * 170f * dt);
                preview.Tick();
                turnHint.alpha = Mathf.MoveTowards(turnHint.alpha, preview.Turned ? 0f : 0.75f + 0.25f * Mathf.Sin(t * 2.4f), dt * 2f);
            }
            ReadFormKeys();

            for (int i = 0; i < skinRows.Count; i++)
            {
                SkinRow r = skinRows[i];
                bool sel = r == hovered || (hovered == null && r.button.gameObject == selected), shown = r.skin == shownSkin;
                Color tint = RarityTint(r.skin.rarity, t, i);
                bool fancy = r.skin.rarity >= Rarity.Legendary;
                r.bg.color = sel ? new Color(0.07f, 0.09f, 0.18f, 0.98f) : (shown ? new Color(0.05f, 0.065f, 0.13f, 0.98f) : Surface);
                float edgeA = sel ? 0.85f : shown ? 0.55f : fancy ? 0.22f + 0.12f * Mathf.Sin(t * 2f + i) : 0f;
                r.edge.color = edgeA > 0f ? UiKit.Alpha(tint, edgeA) : Hairline;
                r.aura.color = UiKit.Alpha(tint, (sel ? 0.06f + 0.04f * pulse : 0f) + (fancy ? 0.02f + 0.015f * Mathf.Sin(t * 1.6f + i) : 0f));
                if (r.skin.rarity == Rarity.Mythic) { r.gem.color = tint; r.rarity.color = tint; }
                if (r.punch > 0f) r.punch = Mathf.MoveTowards(r.punch, 0f, dt * 4f);
                else if (r.punch < 0f) r.punch = Mathf.MoveTowards(r.punch, 0f, dt * 3f);
                float s = 1f + 0.05f * Mathf.Sin(Mathf.Max(0f, r.punch) * Mathf.PI) + (sel ? 0.012f : 0f);
                r.rt.localScale = new Vector3(s, s, 1f);
                float shake = Mathf.Max(0f, -r.punch);
                r.rt.anchoredPosition = new Vector2(ListX + Mathf.Sin(shake * 40f) * 6f * shake, r.rt.anchoredPosition.y);
            }

            BoatSkin k = shownSkin != null ? shownSkin : BoatSkins.Equipped;
            if (k != null)
            {
                Color tint = RarityTint(k.rarity, t);
                sGem.color = tint;
                sRarity.color = tint;
                float glowA = k.rarity == Rarity.Mythic ? 0.07f + 0.03f * Mathf.Sin(t * 1.4f) : k.rarity == Rarity.Legendary ? 0.05f + 0.02f * Mathf.Sin(t * 1.8f) : k.rarity == Rarity.Rare ? 0.03f : 0.015f;
                stageGlow.color = UiKit.Alpha(tint, glowA);
                stageEdge.color = UiKit.Alpha(tint, k.rarity == Rarity.Common ? 0.25f : 0.55f);
            }
            actPunch = Mathf.MoveTowards(actPunch, 0f, dt * 4f);
            bool canAct = k != null && !BoatSkins.IsEquipped(k) && (BoatSkins.Owns(k) || BoatSkins.CanBuy(k));
            float a = 1f + 0.06f * Mathf.Sin(actPunch * Mathf.PI) + (canAct ? 0.012f * pulse : 0f);
            actRt.localScale = new Vector3(a, a, 1f);
        }
    }
}
