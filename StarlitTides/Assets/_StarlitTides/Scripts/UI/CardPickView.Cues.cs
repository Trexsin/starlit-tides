// CardPickView's cues: what shows the player, without reading, what each choice does.
//
//   Offer with full slots    Everything the player holds of the full kind lies in a small row
//                            under the cards. Point at a new card and the row glows red (one of
//                            these goes); at an upgrade and its held card glows green with the
//                            rank it would get; at "Keep my cards" and the row glows gold while
//                            the offer steps back. The line under the heading says the same.
//   Turning it down          The offered cards fold up and fall away one by one, a ring runs
//                            off the button and the held cards hop in turn: they are all here.
//   Dropping a card          Lights run from the incoming card to the one under the cursor,
//                            which turns red and trembles. On the pick it falls away and the
//                            new card flies into its place.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public partial class CardPickView
    {
        const float FootY = -360f, HeldY = -436f, HeldSize = 60f, HeldStep = 76f, HeldGroupGap = 34f;
        const int MaxHeld = 10, ThreadDots = 13;

        static readonly Color UpgradeTone = new Color(0.49f, 1f, 0.76f);

        /// <summary>A button under the cards: a key, a word and a quieter note.</summary>
        class Foot
        {
            public RectTransform root;
            public CanvasGroup group;
            public Button button;
            public CardSlotView view;
            public Image glow, edge, ring;
            public TextMeshProUGUI label;
            public float lift, x;
        }

        /// <summary>A card the player holds, small, under a full-slots offer.</summary>
        class HeldCard
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image aura, frame, flash, rankBack;
            public RawImage picture;
            public TextMeshProUGUI rankText;
            public Card card;
            public int rank;
            public float x, lift;
            public Color tone;
        }

        readonly List<HeldCard> heldRow = new List<HeldCard>();
        TextMeshProUGUI heldLabel;
        int heldCount;
        Image[] thread;      // the lights from the incoming card to the one it would replace
        Image landing;       // the ring where the new card lands
        float threadShow, threadX;
        float aside;         // 0-1: "Keep my cards" is selected, so the offer steps back

        // ------------------------------------------------------------------ content

        /// <summary>The line under the heading of a full-slots offer: what the choice under the cursor does.</summary>
        string OfferText(int under)
        {
            if (dealing)
                return under == OnKeep ? "Strike no bargain and <color=#FFD27A>sail on as you are</color>"
                    : "<color=#FF8095>" + slots[under].card.name + "</color> lasts the whole voyage and takes no slot";
            if (under == OnKeep) return "Take nothing and <color=#FFD27A>keep every card you hold</color>";
            Card card = slots[under].card;
            string name = "<color=#FFD27A>" + card.name + "</color>";
            if (slots[under].forcesDrop)
                return "Slots full: " + name + " would <color=#FF9A8A>replace one of your " + (card.kind == CardKind.Ability ? "abilities" : "blessings") + "</color>";
            int rank = RunCards.Rank(card);
            if (rank > 0) return name + " goes up to <color=#7DFFC2>rank " + (rank + 1) + "</color>. You lose nothing";
            if (card.kind == CardKind.Evolution) return "<color=#7DFFC2>" + Cards.Find(card.requiresAbility).name + " evolves</color>. You lose nothing";
            return name + " fits without dropping a card";
        }

        // The held cards of every kind that is full and has a new card on offer.
        void FillHeld(List<Card> cards)
        {
            heldCount = 0;
            bool show = onKeep != null;
            float x = 0f;
            if (show)
                foreach (CardKind kind in new[] { CardKind.Ability, CardKind.Blessing })
                {
                    bool full = false;
                    foreach (Card c in cards) full |= c.kind == kind && RunCards.NeedsReplace(c, pickLevel) != null;
                    if (!full) continue;
                    if (heldCount > 0) x += HeldGroupGap;
                    foreach (Card c in RunCards.HeldIn(kind))
                    {
                        if (heldCount >= heldRow.Count) break;
                        HeldCard h = heldRow[heldCount++];
                        h.card = c;
                        h.rank = RunCards.Rank(c);
                        h.x = x;
                        h.lift = 0f;
                        h.tone = c.RarityColor;
                        h.picture.texture = UiKit.CardArt(c);
                        h.picture.enabled = h.picture.texture != null;
                        x += HeldStep;
                    }
                }
            float shift = (x - HeldStep) * 0.5f;
            for (int i = 0; i < heldRow.Count; i++)
            {
                heldRow[i].root.gameObject.SetActive(i < heldCount);
                heldRow[i].x -= shift;
            }
            heldLabel.gameObject.SetActive(heldCount > 0);
            if (heldCount > 0) heldLabel.rectTransform.anchoredPosition = new Vector2(heldRow[0].x - HeldSize * 0.5f - 22f, HeldY);
        }

        // ------------------------------------------------------------------ every frame

        void UpdateFoot(Foot f, float now, float dt, float age, float elapsed)
        {
            if (!f.root.gameObject.activeSelf) return;
            float appear = Mathf.Clamp01((age - 0.32f) / 0.3f);
            bool pressed = kept && f == (redrawing ? redrawFoot : keepFoot);
            f.lift = Mathf.MoveTowards(f.lift, unlocked && f.view.Selected || pressed ? 1f : 0f, dt * 7f);
            float lift = UiKit.EaseOut(f.lift), breath = 0.5f + 0.5f * Mathf.Sin(now * 2.2f);
            float punch = pressed ? Mathf.Sin(Mathf.Clamp01(elapsed / 0.22f) * Mathf.PI) * 0.07f : 0f;
            f.root.anchoredPosition = new Vector2(f.x, FootY - 26f * (1f - UiKit.EaseOut(appear)));
            f.root.localScale = Vector3.one * (1f + 0.04f * lift + punch);
            f.group.alpha = appear;
            f.glow.color = UiKit.Alpha(UiKit.Gold, 0.06f + 0.05f * breath + 0.3f * lift);
            f.edge.color = UiKit.Alpha(Color.Lerp(UiKit.Gold, Color.white, 0.25f * lift), Mathf.Lerp(0.5f, 1f, lift));

            // Turned down: a ring runs off the button.
            float run = pressed ? Mathf.Clamp01(elapsed / 0.5f) : 0f;
            f.ring.enabled = run > 0f && run < 1f;
            if (!f.ring.enabled) return;
            float grow = 110f * UiKit.EaseOut(run);
            f.ring.rectTransform.sizeDelta = f.root.sizeDelta + new Vector2(grow, grow * 0.55f);
            f.ring.color = UiKit.Alpha(UiKit.Gold, 0.9f * (1f - run));
        }

        void UpdateHeld(float now, float dt, float age, float elapsed, int under)
        {
            if (heldCount == 0) return;
            Slot focus = under >= 0 ? slots[under] : null;
            string grows = focus == null ? null : focus.card.kind == CardKind.Evolution ? focus.card.requiresAbility : focus.card.id;
            heldLabel.alpha = Mathf.Clamp01((age - 0.4f) / 0.3f);
            for (int i = 0; i < heldCount; i++)
            {
                HeldCard h = heldRow[i];
                bool upgrade = h.card.id == grows, atRisk = focus != null && focus.forcesDrop && focus.card.kind == h.card.kind;
                bool safe = kept || under == OnKeep;
                // At risk they glow in a slow wave: any one of them, not all.
                float want = safe || upgrade ? 1f : atRisk ? 0.55f + 0.3f * Mathf.Sin(now * 4f - i * 1.1f) : 0f;
                Color tone = safe ? UiKit.Gold : upgrade ? UpgradeTone : atRisk ? DropTone : h.card.RarityColor;
                h.lift = Mathf.MoveTowards(h.lift, want, dt * 6f);
                h.tone = Color.Lerp(h.tone, tone, 1f - Mathf.Exp(-dt * 14f));

                float appear = Mathf.Clamp01((age - 0.36f - i * 0.04f) / 0.3f);
                float hop = kept ? Mathf.Clamp01((elapsed - 0.1f - i * 0.06f) / 0.32f) : 0f;
                float y = HeldY - 30f * (1f - UiKit.EaseOut(appear)) + 4f * (safe || upgrade ? h.lift : 0f) + 18f * Mathf.Sin(hop * Mathf.PI);
                h.root.anchoredPosition = new Vector2(h.x, y);
                h.root.localScale = Vector3.one * (1f + (safe || upgrade ? 0.08f * h.lift : 0f));
                h.group.alpha = appear;
                h.frame.color = UiKit.Alpha(h.tone, Mathf.Lerp(0.6f, 1f, h.lift));
                h.aura.color = UiKit.Alpha(h.tone, 0.55f * h.lift);
                h.flash.color = UiKit.Alpha(Color.Lerp(UiKit.Gold, Color.white, 0.5f), hop > 0f ? 0.6f * (1f - hop) : 0f);

                // The rank it has or, pointed at an upgrade, the one it would get.
                bool more = upgrade && focus.card.kind != CardKind.Evolution;
                h.rankText.text = (more ? h.rank + 1 : h.rank).ToString();
                h.rankText.color = more ? UiKit.Night : UiKit.Ink;
                h.rankBack.color = more ? UpgradeTone : new Color(0.02f, 0.03f, 0.08f, 0.95f);
            }
        }

        // Lights along a shallow curve under the cards, from the incoming one to the one it would replace.
        void UpdateThread(float now, float dt, float pick, int under)
        {
            bool on = replacing && under >= 0 && !Decided;
            if (on) threadX = threadShow <= 0f ? slots[under].x : Mathf.Lerp(threadX, slots[under].x, 1f - Mathf.Exp(-dt * 14f));
            threadShow = Mathf.MoveTowards(threadShow, on ? 1f : 0f, dt * 6f);
            float bottom = cardY - CardH * 0.5f * cardScale - 8f, from = incomingSlot.x;
            for (int i = 0; i < thread.Length; i++)
            {
                Image dot = thread[i];
                dot.enabled = threadShow > 0f;
                if (!dot.enabled) continue;
                float t = Mathf.Repeat(now * 0.55f + i / (float)thread.Length, 1f), u = 1f - t;
                // A cubic curve whose two middle points lie straight below its ends.
                float x = (u * u * u + 3f * u * u * t) * from + (3f * u * t * t + t * t * t) * threadX;
                dot.rectTransform.anchoredPosition = new Vector2(x, bottom - 3f * u * t * 40f);
                float size = Mathf.Lerp(18f, 34f, t);
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                dot.color = UiKit.Alpha(Color.Lerp(UiKit.Gold, DropTone, t * t), threadShow * Mathf.Sin(t * Mathf.PI) * 0.95f);
            }

            float land = replacing && chosen >= 0 ? Mathf.Clamp01((pick - LandAt) / (1f - LandAt)) : 0f;
            landing.enabled = land > 0f && land < 1f;
            if (!landing.enabled) return;
            landing.rectTransform.anchoredPosition = new Vector2(slots[chosen].x, cardY);
            float grow = 130f * UiKit.EaseOut(land);
            landing.rectTransform.sizeDelta = new Vector2(CardW, CardH) * cardScale + new Vector2(grow, grow);
            landing.color = UiKit.Alpha(UiKit.Gold, 0.85f * (1f - land));
        }

        /// <summary>Where a card is after the decision, on top of its resting place.</summary>
        struct Motion { public float x, y, turn, scale, squeeze, alpha, flash; }

        const float LandAt = 0.66f;   // of the swap: when the new card is in place

        // 'i' is the slot (-1: the incoming card).
        Motion After(int i, Slot s, float elapsed, float pick)
        {
            Motion m = new Motion { scale = 1f, squeeze = 1f, alpha = 1f };
            if (kept)
            {
                // Folds up on itself and falls, the next card a moment later.
                float t = Mathf.Clamp01((elapsed - 0.07f * i) / 0.46f), e = t * t * (3f - 2f * t);
                float side = i - (shownCount - 1) * 0.5f;
                m.squeeze = 1f - 0.92f * e;
                m.y = 26f * Mathf.Sin(t * Mathf.PI) - 150f * t * t;
                m.x = side * 46f * e;
                m.turn = side * -11f * e;
                m.scale = 1f - 0.16f * e;
                m.alpha = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
            }
            else if (!replacing)
            {
                if (i == chosen) { m.scale = 1f + 0.07f * UiKit.EaseOut(pick); m.y = 10f * pick; float f = Mathf.Clamp01(1f - pick * 1.6f); m.flash = 0.55f * f * f; }
                else { m.scale = 1f - 0.08f * pick; m.y = -60f * pick * pick; m.alpha = 1f - pick; }
            }
            else if (i < 0)
            {
                // Over the held cards, into the empty place.
                float t = Mathf.Clamp01((pick - 0.1f) / (LandAt - 0.1f)), e = t * t * (3f - 2f * t), landed = Mathf.Clamp01((pick - LandAt) / (1f - LandAt));
                m.x = (slots[chosen].x - s.x) * e;
                m.y = 54f * Mathf.Sin(e * Mathf.PI);
                m.turn = -5f * Mathf.Sin(e * Mathf.PI);
                m.scale = 1f + 0.07f * Mathf.Sin(e * Mathf.PI) + 0.04f * Mathf.Sin(landed * Mathf.PI);
                m.flash = landed > 0f ? 0.32f * (1f - landed) * (1f - landed) : 0f;
            }
            else if (i == chosen)
            {
                float t = Mathf.Clamp01(pick / 0.6f);
                m.y = 14f * Mathf.Sin(Mathf.Clamp01(t * 3f) * Mathf.PI) - 420f * t * t;
                m.turn = 15f * t * t;
                m.scale = 1f - 0.12f * t;
                m.alpha = 1f - Mathf.Clamp01((t - 0.35f) / 0.65f);
            }
            return m;
        }

        // ------------------------------------------------------------------ building

        void BuildCues(Transform root)
        {
            Vector2 centre = new Vector2(0.5f, 0.5f);
            thread = new Image[ThreadDots];
            for (int i = 0; i < ThreadDots; i++)
            {
                thread[i] = UiKit.Image("Thread " + (i + 1), root, UiKit.Glow, Color.clear, centre, Vector2.zero, new Vector2(16f, 16f));
                thread[i].enabled = false;
            }
            landing = UiKit.Image("Landing", root, UiKit.Outline, Color.clear, centre, Vector2.zero, new Vector2(CardW, CardH), true);
            landing.enabled = false;

            // Under the cards: back to the offer (replacing only), or turn the offer down.
            backFoot = BuildFoot("Back", root, 230f, "BACK", "", "ESC", Back);
            keepFoot = BuildFoot("Keep", root, 430f, "KEEP MY CARDS", "take nothing", "K", Keep);
            redrawFoot = BuildFoot("Redraw", root, 430f, "DRAW NEW CARDS", "2 left", "R", Redraw);

            heldLabel = UiKit.Text("You Hold", root, "YOU HOLD", false, 16, UiKit.Muted, TextAlignmentOptions.Right, centre, Vector2.zero, new Vector2(160f, 30f), 3f);
            heldLabel.rectTransform.pivot = new Vector2(1f, 0.5f);
            for (int i = 0; i < MaxHeld; i++) heldRow.Add(BuildHeld(root, i));
        }

        HeldCard BuildHeld(Transform parent, int index)
        {
            Vector2 centre = new Vector2(0.5f, 0.5f), size = new Vector2(HeldSize, HeldSize);
            HeldCard h = new HeldCard();
            h.root = Rect("Held " + (index + 1), parent, centre, new Vector2(0f, HeldY), size);
            h.group = h.root.gameObject.AddComponent<CanvasGroup>();
            h.aura = UiKit.Image("Aura", h.root, UiKit.Glow, Color.clear, centre, Vector2.zero, size + new Vector2(64f, 64f));
            UiKit.Image("Body", h.root, UiKit.RoundedSmall, UiKit.Night, centre, Vector2.zero, size, true);
            RectTransform art = UiKit.Mask("Art", h.root, UiKit.RoundedSmall, centre, Vector2.zero, size - new Vector2(4f, 4f));
            h.picture = UiKit.Raw("Picture", art, null, centre, Vector2.zero, size);
            h.picture.uvRect = UiKit.IconCrop;
            h.flash = UiKit.Image("Flash", h.root, UiKit.RoundedSmall, Color.clear, centre, Vector2.zero, size, true);
            h.frame = UiKit.Image("Frame", h.root, UiKit.OutlineThin, Color.white, centre, Vector2.zero, size, true);
            Vector2 corner = new Vector2(1f, 0f);
            h.rankBack = UiKit.Image("Rank", h.root, UiKit.Circle, UiKit.Night, corner, Vector2.zero, new Vector2(24f, 24f));
            h.rankBack.rectTransform.pivot = centre;
            h.rankBack.rectTransform.anchoredPosition = new Vector2(-5f, 5f);
            h.rankText = UiKit.Text("Text", h.rankBack.transform, "", false, 15, UiKit.Ink, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(24f, 24f));
            h.rankText.fontStyle = FontStyles.Bold;
            h.root.gameObject.SetActive(false);
            return h;
        }

        static string FootLabel(string text, string note) { return text + (note.Length > 0 ? "   <size=17><color=#94A8CC>" + note + "</color></size>" : ""); }

        Foot BuildFoot(string name, Transform parent, float width, string text, string note, string key, UnityEngine.Events.UnityAction click)
        {
            Vector2 centre = new Vector2(0.5f, 0.5f), size = new Vector2(width, 48f);
            Foot f = new Foot();
            f.root = Rect(name, parent, centre, new Vector2(0f, FootY), size);
            f.group = f.root.gameObject.AddComponent<CanvasGroup>();
            f.glow = UiKit.Image("Glow", f.root, UiKit.Glow, Color.clear, centre, Vector2.zero, size + new Vector2(150f, 90f));
            f.ring = UiKit.Image("Ring", f.root, UiKit.OutlineThin, Color.clear, centre, Vector2.zero, size, true, 0.6f);
            f.ring.enabled = false;
            Image back = UiKit.Image("Back", f.root, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.92f), centre, Vector2.zero, Vector2.zero, true, 0.9f);
            Stretchy(back.rectTransform);
            back.raycastTarget = true;
            f.edge = UiKit.Image("Edge", f.root, UiKit.OutlineThin, UiKit.Gold, centre, Vector2.zero, Vector2.zero, true, 0.6f);
            Stretchy(f.edge.rectTransform);

            bool keys = !Application.isMobilePlatform;
            float capW = key.Length > 1 ? 46f : 30f;
            f.label = UiKit.Text("Label", f.root, FootLabel(text, note), true, 21, UiKit.Gold, TextAlignmentOptions.Center, centre, new Vector2(keys ? capW * 0.5f : 0f, 0f), size, 3f);
            if (keys)
            {
                Image cap = UiKit.Image("Key", f.root, UiKit.OutlineThin, UiKit.Alpha(UiKit.Gold, 0.8f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(capW, 28f), true, 1f);
                cap.rectTransform.pivot = new Vector2(0f, 0.5f);
                cap.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                TextMeshProUGUI k = UiKit.Text("Key Text", cap.transform, key, false, 16, UiKit.Gold, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(capW, 28f));
                k.fontStyle = FontStyles.Bold;
            }
            f.button = f.root.gameObject.AddComponent<Button>();
            f.button.transition = Selectable.Transition.None;   // (UpdateFoot lights it)
            f.button.targetGraphic = back;
            f.button.onClick.AddListener(click);
            f.view = f.root.gameObject.AddComponent<CardSlotView>();   // hovering selects it, so no card stays lit behind it
            f.root.gameObject.SetActive(false);
            return f;
        }
    }
}
