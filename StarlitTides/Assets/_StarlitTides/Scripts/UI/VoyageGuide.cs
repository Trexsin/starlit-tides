// VoyageGuide: the main menu's "Voyage Guide", an illustrated how-to-play.
//
// Five short pages, read left to right:
//
//   The Basics     steer, gather light, dodge (the whole game in three cards)
//   Controls       keyboard and gamepad side by side, drawn as key caps
//   Read the Sea   the warning sign, and how each creature attacks
//   Grow Stronger  XP, level-ups, the three kinds of card, rarity, combos
//   The Voyage     the zones, the guardians, routes, challenges, the harbour
//
// Built at runtime into UIManager.howToPlayScreen (whatever the scene built there
// is cleared), so the scene needs no rebuild; the menu button is renamed too.
// Pages turn with the tabs, Previous / Next, Q / E, A / D, the arrow keys or
// LB / RB. Next is the selected button, so Enter / gamepad A reads on, and on the
// last page it becomes Set Sail. Esc / gamepad B goes back to the menu.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public class VoyageGuide : MonoBehaviour
    {
        public const string Title = "VOYAGE GUIDE";
        static readonly string[] PageNames = { "THE BASICS", "CONTROLS", "READ THE SEA", "GROW STRONGER", "THE VOYAGE" };
        const int PageCount = 5;

        static readonly Vector2 C = new Vector2(0.5f, 0.5f);
        static readonly Color Gold = UiKit.Gold, Ink = UiKit.Ink, Muted = UiKit.Muted;
        static readonly Color Cyan = new Color(0.5f, 0.91f, 1f);
        static readonly Color Coral = new Color(1f, 0.56f, 0.42f);
        static readonly Color Warn = new Color(1f, 0.74f, 0.3f);
        static readonly Color Surface = new Color(0.05f, 0.07f, 0.15f, 0.78f);
        static readonly Color DarkText = new Color(0.07f, 0.05f, 0.03f);
        const string GoldHex = "#FFD27A";
        static readonly int[] SteerPattern = { 1, 1, 3, 3, 0 };
        const float W = 1640f, H = 940f;

        class GuideButton
        {
            public Button button;
            public RectTransform rt;
            public Image back, edge, glow;
            public TextMeshProUGUI label;
            public bool primary;
            public float lit;
        }

        UIManager ui;
        bool built, open;
        float openTime, pageTime;
        int page;

        RectTransform content;
        CanvasGroup contentGroup;
        readonly CanvasGroup[] pages = new CanvasGroup[PageCount];
        readonly List<System.Action<float>>[] anims = new List<System.Action<float>>[PageCount];
        readonly Image[] tabBack = new Image[PageCount], tabLine = new Image[PageCount];
        readonly TextMeshProUGUI[] tabText = new TextMeshProUGUI[PageCount];
        readonly Image[] dots = new Image[PageCount];
        readonly List<GuideButton> buttons = new List<GuideButton>();
        readonly List<Image> stars = new List<Image>();
        readonly List<Vector3> twinkle = new List<Vector3>();
        GuideButton next, prev;

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (ui == null) { ui = FindAnyObjectByType<UIManager>(); if (ui == null) return; }
            if (!built) Build();
            if (content == null) return;

            bool showing = ui.Current == UIManager.Screen.HowToPlay;
            if (showing && !open)
            {
                open = true;
                openTime = Time.unscaledTime;
                SetPage(0, false);
            }
            else if (!showing) open = false;
            if (!open) return;

            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            bool back = (k != null && (k.qKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame)) ||
                        (g != null && (g.leftShoulder.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame));
            bool fwd = (k != null && (k.eKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame)) ||
                       (g != null && (g.rightShoulder.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame));
            if (back && page > 0) SetPage(page - 1, true);
            else if (fwd && page < PageCount - 1) SetPage(page + 1, true);
            // (Esc is UIManager's; gamepad B is not)
            if (g != null && g.buttonEast.wasPressedThisFrame) { Back(); ui.BackToMenu(); return; }

            // Keep Next selected for keyboard / gamepad players.
            EventSystem es = EventSystem.current;
            if (es != null && (es.currentSelectedGameObject == null || !IsOurs(es.currentSelectedGameObject)))
                es.SetSelectedGameObject(next.button.gameObject);

            Animate();
        }

        bool IsOurs(GameObject go)
        {
            foreach (GuideButton b in buttons) if (b.button.gameObject == go) return b.button.interactable;
            return false;
        }

        void SetPage(int index, bool sound)
        {
            page = Mathf.Clamp(index, 0, PageCount - 1);
            pageTime = Time.unscaledTime;
            for (int i = 0; i < PageCount; i++)
            {
                bool on = i == page;
                pages[i].gameObject.SetActive(on);
                tabText[i].color = on ? Gold : Muted;
                tabLine[i].color = on ? Gold : Color.clear;
                tabBack[i].color = on ? UiKit.Alpha(Gold, 0.07f) : new Color(1f, 1f, 1f, 0.001f);
            }
            bool last = page == PageCount - 1;
            next.label.text = last ? "SET SAIL" : "NEXT";
            prev.button.interactable = page > 0;
            EventSystem es = EventSystem.current;
            if (open && es != null) es.SetSelectedGameObject(next.button.gameObject);
            if (sound && AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Page);
        }

        void Next()
        {
            if (page < PageCount - 1) { SetPage(page + 1, true); return; }
            Click();
            ui.Play();
        }

        void Prev() { if (page > 0) SetPage(page - 1, true); }

        static void Click() { if (AudioManager.Instance != null) AudioManager.Instance.PlayClick(); }
        static void Back() { if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Back); }

        void Animate()
        {
            float now = Time.unscaledTime;

            // Opening: the panel rises in.
            float o = UiKit.EaseOut((now - openTime) / 0.35f);
            contentGroup.alpha = o;
            content.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, o);

            // Turning a page: the new one slides in from the side.
            float p = UiKit.EaseOut((now - pageTime) / 0.32f);
            pages[page].alpha = p;
            ((RectTransform)pages[page].transform).anchoredPosition = new Vector2(Mathf.Lerp(36f, 0f, p), -40f);

            float t = now - pageTime;
            foreach (System.Action<float> a in anims[page]) a(t);

            for (int i = 0; i < stars.Count; i++)
            {
                Vector3 tw = twinkle[i];
                stars[i].color = UiKit.Alpha(Ink, tw.x * (0.55f + 0.45f * Mathf.Sin(now * tw.y + tw.z)));
            }

            for (int i = 0; i < PageCount; i++)
            {
                bool on = i == page;
                RectTransform d = dots[i].rectTransform;
                d.sizeDelta = Vector2.Lerp(d.sizeDelta, on ? new Vector2(30f, 8f) : new Vector2(8f, 8f), Time.unscaledDeltaTime * 14f);
                dots[i].color = on ? Gold : UiKit.Alpha(Muted, i < page ? 0.6f : 0.3f);
            }

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (GuideButton b in buttons)
            {
                bool want = b.button.interactable && selected == b.button.gameObject;
                b.lit = Mathf.MoveTowards(b.lit, want ? 1f : 0f, Time.unscaledDeltaTime * 7f);
                float s = 1f + 0.05f * UiKit.EaseOut(b.lit);
                b.rt.localScale = new Vector3(s, s, 1f);
                float dim = b.button.interactable ? 1f : 0.35f;
                if (b.primary)
                {
                    b.back.color = Color.Lerp(new Color(0.9f, 0.7f, 0.4f), new Color(1f, 0.86f, 0.58f), b.lit);
                    b.glow.color = UiKit.Alpha(Gold, (0.1f + 0.22f * b.lit) * (0.85f + 0.15f * Mathf.Sin(now * 3f)));
                }
                else
                {
                    b.back.color = UiKit.Alpha(Surface, 0.9f * dim);
                    b.edge.color = UiKit.Alpha(Color.Lerp(Ink, Gold, b.lit), (0.25f + 0.55f * b.lit) * dim);
                    b.label.color = UiKit.Alpha(Color.Lerp(Ink, Gold, b.lit), dim);
                }
            }
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            built = true;
            if (ui.howToPlayScreen == null) return;
            Transform screen = ui.howToPlayScreen.transform;

            // The scene's old text panel goes; the menu button gets the new name.
            var old = new List<GameObject>();
            foreach (Transform child in screen) old.Add(child.gameObject);
            foreach (GameObject go in old) Destroy(go);
            screen.gameObject.name = "Voyage Guide";
            if (ui.menuScreen != null)
                foreach (TextMeshProUGUI label in ui.menuScreen.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (label.text.Trim().ToUpperInvariant() == "HOW TO PLAY") label.text = Title;

            // Backdrop: the bay stays faintly visible behind a dark glass panel.
            Image dim = UiKit.Stretch("Dim", screen).gameObject.AddComponent<Image>();
            dim.color = new Color(0.005f, 0.01f, 0.03f, 0.72f);
            UiKit.Image("Shade Top", screen, UiKit.FadeDown, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000, 380));
            UiKit.Image("Shade Bottom", screen, UiKit.FadeUp, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 320));

            content = UiKit.Rect("Content", screen, C, Vector2.zero, new Vector2(W, H));
            contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            Image frame = UiKit.Image("Frame", content, UiKit.Rounded, new Color(0.016f, 0.022f, 0.055f, 0.95f), C, Vector2.zero, new Vector2(W, H), true);
            frame.raycastTarget = true;
            UiKit.Image("Sky", content, UiKit.FadeDown, new Color(0.08f, 0.1f, 0.24f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(W - 30, 300));
            UiKit.Image("Sea", content, UiKit.FadeUp, new Color(0.02f, 0.08f, 0.15f, 0.45f), new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(W - 30, 220));
            UiKit.Image("Moon Glow", content, UiKit.Glow, UiKit.Alpha(Gold, 0.05f), C, new Vector2(0, 420), new Vector2(900, 200));
            BuildStars();
            UiKit.Image("Frame Edge", content, UiKit.Outline, UiKit.Alpha(Gold, 0.22f), C, Vector2.zero, new Vector2(W, H), true);
            for (int i = 0; i < 4; i++)
            {
                Vector2 at = new Vector2(i % 2 == 0 ? -W * 0.5f + 14f : W * 0.5f - 14f, i < 2 ? H * 0.5f - 14f : -H * 0.5f + 14f);
                UiKit.Image("Corner Gem " + i, content, UiKit.Diamond, UiKit.Alpha(Gold, 0.55f), C, at, new Vector2(9, 9));
            }

            BuildHeader();
            BuildTabs();
            for (int i = 0; i < PageCount; i++)
            {
                RectTransform rt = UiKit.Rect(PageNames[i], content, C, new Vector2(0, -40), new Vector2(W, 580));
                pages[i] = rt.gameObject.AddComponent<CanvasGroup>();
                anims[i] = new List<System.Action<float>>();
            }
            BuildBasics(pages[0].transform, anims[0]);
            BuildControls(pages[1].transform);
            BuildSea(pages[2].transform, anims[2]);
            BuildGrowth(pages[3].transform);
            BuildVoyage(pages[4].transform, anims[4]);
            BuildFooter();

            ui.howToPlayFirst = next.button;
            SetPage(0, false);
        }

        void BuildStars()
        {
            System.Random rng = new System.Random(11);
            for (int i = 0; i < 46; i++)
            {
                // Only in the sky over the header: never behind the pages' text.
                float x = (float)rng.NextDouble() * (W - 120f) - (W - 120f) * 0.5f;
                float y = H * 0.5f - 24f - (float)rng.NextDouble() * 130f;
                if (Mathf.Abs(x) < 330f && y > 340f) continue;   // keep the title clear
                float size = 1.5f + (float)rng.NextDouble() * 2.5f;
                stars.Add(UiKit.Image("Star", content, UiKit.Circle, UiKit.Alpha(Ink, 0.3f), C, new Vector2(x, y), new Vector2(size, size)));
                twinkle.Add(new Vector3(0.12f + (float)rng.NextDouble() * 0.4f, 0.6f + (float)rng.NextDouble() * 1.8f, (float)rng.NextDouble() * 6.28f));
            }
        }

        void BuildHeader()
        {
            TextMeshProUGUI title = UiKit.Text("Heading", content, Title, true, 46, Gold, TextAlignmentOptions.Center, C, new Vector2(0, 412), new Vector2(900, 60), 14f);
            if (UiKit.TitleGlow != null) title.fontSharedMaterial = UiKit.TitleGlow;
            UiKit.Text("Subheading", content, "Everything a new captain needs to know before setting sail", false, 19, Muted,
                       TextAlignmentOptions.Center, C, new Vector2(0, 368), new Vector2(900, 28), 1f);

            // Close (Esc).
            RectTransform close = UiKit.Rect("Close", content, C, new Vector2(W * 0.5f - 64f, 412), new Vector2(50, 50));
            Image closeBg = UiKit.Image("Back", close, UiKit.Circle, Surface, C, Vector2.zero, new Vector2(50, 50));
            closeBg.raycastTarget = true;
            UiKit.Image("Ring", close, UiKit.RingThin, UiKit.Alpha(Ink, 0.3f), C, Vector2.zero, new Vector2(50, 50));
            UiKit.Text("X", close, "×", true, 30, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 2), new Vector2(50, 50));
            UiKit.Text("Key", content, Application.isMobilePlatform ? "" : "ESC", true, 11, UiKit.Alpha(Muted, 0.7f), TextAlignmentOptions.Center, C, new Vector2(W * 0.5f - 64f, 374), new Vector2(60, 16), 2f);
            Button b = close.gameObject.AddComponent<Button>();
            b.targetGraphic = closeBg;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { Back(); ui.BackToMenu(); });
        }

        void BuildTabs()
        {
            // Numbered text tabs with a gold underline on the open one.
            const float gap = 10f, y = 308f;
            float[] widths = new float[PageCount];
            float total = gap * (PageCount - 1);
            for (int i = 0; i < PageCount; i++) { widths[i] = 92f + PageNames[i].Length * 13f; total += widths[i]; }
            float x = -total * 0.5f;
            for (int i = 0; i < PageCount; i++)
            {
                int captured = i;
                float w = widths[i];
                RectTransform rt = UiKit.Rect("Tab " + PageNames[i], content, C, new Vector2(x + w * 0.5f, y), new Vector2(w, 48));
                x += w + gap;
                tabBack[i] = UiKit.Image("Back", rt, UiKit.Rounded, Color.clear, C, Vector2.zero, new Vector2(w, 48), true, 2f);
                tabBack[i].raycastTarget = true;
                tabLine[i] = UiKit.Image("Underline", rt, UiKit.Pill, Gold, C, new Vector2(0, -24), new Vector2(w - 36f, 3), true, 8f);
                tabText[i] = UiKit.Text("Label", rt, "<color=#5E6C8C>" + (i + 1) + "</color>  " + PageNames[i], true, 18, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(w, 44), 3f);
                tabText[i].textWrappingMode = TextWrappingModes.NoWrap;
                Button b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = tabBack[i];
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => SetPage(captured, true));
            }
            UiKit.Image("Header Rule", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.22f), C, new Vector2(0, 276), new Vector2(W - 80f, 2));
        }

        void BuildFooter()
        {
            const float y = -404f;
            UiKit.Image("Footer Rule", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.14f), C, new Vector2(0, -360), new Vector2(W - 80f, 2));
            prev = MakeButton(content, "PREVIOUS", new Vector2(-W * 0.5f + 190f, y), new Vector2(240, 60), false, Prev);
            next = MakeButton(content, "NEXT", new Vector2(W * 0.5f - 190f, y), new Vector2(260, 64), true, Next);

            float x0 = -(PageCount - 1) * 22f * 0.5f;
            for (int i = 0; i < PageCount; i++)
                dots[i] = UiKit.Image("Dot " + i, content, UiKit.Pill, Muted, C, new Vector2(x0 + i * 22f, y + 8f), new Vector2(8, 8), true, 8f);
            UiKit.Text("Hint", content, Application.isMobilePlatform ? "" : Kb("Q / E") + "  or  " + Kb("A / D") + "  turn pages     " + Kb("ENTER") + "  next     " + Kb("ESC") + "  back",
                       false, 15, Muted, TextAlignmentOptions.Center, C, new Vector2(0, y - 26f), new Vector2(760, 22)).textWrappingMode = TextWrappingModes.NoWrap;
        }

        GuideButton MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, bool primary, UnityAction action)
        {
            GuideButton b = new GuideButton { primary = primary };
            b.rt = UiKit.Rect(label + " Button", parent, C, pos, size);
            b.glow = UiKit.Image("Glow", b.rt, UiKit.Glow, Color.clear, C, Vector2.zero, size * 1.9f);
            b.back = UiKit.Image("Back", b.rt, UiKit.Rounded, primary ? Gold : Surface, C, Vector2.zero, size, true, 2f);
            b.back.raycastTarget = true;
            b.edge = UiKit.Image("Edge", b.rt, UiKit.OutlineThin, UiKit.Alpha(primary ? Color.white : Ink, primary ? 0.35f : 0.25f), C, Vector2.zero, size, true, 1.2f);
            b.label = UiKit.Text("Label", b.rt, label, true, primary ? 24 : 20, primary ? DarkText : Ink, TextAlignmentOptions.Center, C, new Vector2(0, 1), size, 6f);
            b.label.textWrappingMode = TextWrappingModes.NoWrap;
            if (primary) b.label.fontStyle |= FontStyles.Bold;
            b.button = b.rt.gameObject.AddComponent<Button>();
            b.button.targetGraphic = b.back;
            b.button.transition = Selectable.Transition.None;
            b.button.navigation = new Navigation { mode = Navigation.Mode.None };
            b.button.onClick.AddListener(action);
            b.rt.gameObject.AddComponent<HoverSelect>();
            buttons.Add(b);
            return b;
        }

        // ------------------------------------------------------------------ page 1: the basics

        void BuildBasics(Transform root, List<System.Action<float>> anim)
        {
            Headline(root, "Keep your lantern burning",
                     "A paper boat, a small lantern and a long night sea. Sail as far as you can before the light runs out.");

            // 1 Steer
            RectTransform steer = StepCard(root, new Vector2(-500, -20), 1, Cyan, "STEER",
                "Guide your paper boat left and right through the glowing sea. It sails forward on its own.");
            if (Application.isMobilePlatform) TouchSteer(steer, anim);
            else
            {
            float[] kx = { 0f, -54f, 0f, 54f }, ky = { 106f, 54f, 54f, 54f };
            string[] keys = { "W", "A", "S", "D" };
            var caps = new Image[4];
            for (int i = 0; i < 4; i++) caps[i] = KeyCap(steer, keys[i], new Vector2(kx[i], ky[i]), 46f);
            UiKit.Text("Or", steer, "or  " + Kb("ARROW KEYS") + "  /  " + Kb("LEFT STICK"), false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 8), new Vector2(400, 24));
            anim.Add(t =>
            {
                // A little steering pattern: left, left, right, right.
                int lit = SteerPattern[(int)(t / 0.55f) % SteerPattern.Length];
                for (int i = 0; i < 4; i++) caps[i].color = i == lit ? UiKit.Alpha(Cyan, 0.95f) : UiKit.Alpha(Ink, 0.3f);
            });
            }

            // 2 Gather light
            RectTransform light = StepCard(root, new Vector2(0, -20), 2, Gold, "GATHER LIGHT",
                "Your light fades slowly. Sail through glowing orbs to refill it. When it runs out, the voyage ends.");
            Image orbGlow = UiKit.Image("Orb Glow", light, UiKit.Glow, UiKit.Alpha(Cyan, 0.4f), C, new Vector2(-70, 76), new Vector2(150, 150));
            UiKit.Image("Orb Ring", light, UiKit.RingThin, UiKit.Alpha(Cyan, 0.6f), C, new Vector2(-70, 76), new Vector2(70, 70));
            Image orb = UiKit.Image("Orb", light, UiKit.Circle, new Color(0.85f, 0.98f, 1f), C, new Vector2(-70, 76), new Vector2(40, 40));
            Image meterBack = UiKit.Image("Meter", light, UiKit.Pill, new Color(1f, 1f, 1f, 0.06f), C, new Vector2(70, 76), new Vector2(30, 120), true, 4f);
            UiKit.Image("Meter Edge", light, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.35f), C, new Vector2(70, 76), new Vector2(30, 120), true, 2f);
            Image fill = UiKit.Image("Fill", meterBack.rectTransform, UiKit.Pill, Gold, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(20, 60), true, 4f);
            fill.rectTransform.pivot = new Vector2(0.5f, 0f);
            Image fillGlow = UiKit.Image("Fill Glow", light, UiKit.Glow, UiKit.Alpha(Gold, 0.2f), C, new Vector2(70, 76), new Vector2(110, 170));
            UiKit.Text("Meter Label", light, "LIGHT", true, 12, UiKit.Alpha(Gold, 0.8f), TextAlignmentOptions.Center, C, new Vector2(70, 4), new Vector2(80, 18), 3f);
            UiKit.Image("Arrow", light, UiKit.Diamond, UiKit.Alpha(Ink, 0.45f), C, new Vector2(0, 76), new Vector2(10, 10));
            anim.Add(t =>
            {
                // The light drains, an orb is caught, it jumps back up.
                float c = t % 3f;
                float level = c < 2.4f ? Mathf.Lerp(0.92f, 0.32f, c / 2.4f) : Mathf.Lerp(0.32f, 0.92f, UiKit.EaseOut((c - 2.4f) / 0.3f));
                fill.rectTransform.sizeDelta = new Vector2(20f, 112f * level);
                float flash = c > 2.3f ? Mathf.Clamp01(1f - (c - 2.4f) / 0.6f) : 0f;
                orb.rectTransform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(t * 4f) - 0.4f * flash);
                orbGlow.color = UiKit.Alpha(Cyan, 0.32f + 0.1f * Mathf.Sin(t * 4f) + 0.4f * flash);
                fillGlow.color = UiKit.Alpha(Gold, 0.12f + 0.35f * flash);
            });

            // 3 Dodge
            RectTransform dodge = StepCard(root, new Vector2(500, -20), 3, Coral, "DODGE",
                "Rocks and sea creatures knock light out of your lantern. When a warning sign flashes, steer away. If the light goes out, you can revive once a voyage.");
            Image pulse = WarningSign(dodge, new Vector2(0, 78), 104f);
            anim.Add(t => PulseRing(pulse, t, 104f));

            // Tip.
            RectTransform tip = UiKit.Rect("Tip", root, C, new Vector2(0, -258), new Vector2(1240, 58));
            UiKit.Image("Back", tip, UiKit.Rounded, UiKit.Alpha(Gold, 0.06f), C, Vector2.zero, new Vector2(1240, 58), true, 2f);
            UiKit.Image("Edge", tip, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.25f), C, Vector2.zero, new Vector2(1240, 58), true, 1.2f);
            Chip(tip, "TIP", new Vector2(-560, 0), Gold);
            UiKit.Text("Text", tip, "Tap " + (Application.isMobilePlatform ? "the " + Kb("double arrow") + " button to " : Kb("SPACE") + " to ") + Kb("DASH") + ": a quick burst of speed that makes you untouchable for a moment.",
                       false, 20, Ink, TextAlignmentOptions.Left, C, new Vector2(60, 0), new Vector2(1060, 50));
        }

        // Phones: a thumb sliding along the steering track, in place of the keys.
        void TouchSteer(RectTransform steer, List<System.Action<float>> anim)
        {
            Vector2 size = new Vector2(230f, 78f);
            UiKit.Image("Track", steer, UiKit.Pill, new Color(1f, 1f, 1f, 0.06f), C, new Vector2(0, 82), size, true, 0.5f);
            UiKit.Image("Track Edge", steer, UiKit.OutlineThin, UiKit.Alpha(Ink, 0.35f), C, new Vector2(0, 82), size, true, 0.7f);
            Image glow = UiKit.Image("Thumb Glow", steer, UiKit.Glow, UiKit.Alpha(Cyan, 0.35f), C, new Vector2(0, 82), new Vector2(150, 150));
            Image thumb = UiKit.Image("Thumb", steer, UiKit.Circle, UiKit.Alpha(Cyan, 0.9f), C, new Vector2(0, 82), new Vector2(58, 58));
            UiKit.Text("Or", steer, "Drag anywhere on the " + Kb("LEFT") + " side", false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 14), new Vector2(400, 24));
            anim.Add(t => glow.rectTransform.anchoredPosition = thumb.rectTransform.anchoredPosition = new Vector2(76f * Mathf.Sin(t * 1.6f), 82f));
        }

        // ------------------------------------------------------------------ page 2: controls

        void BuildControls(Transform root)
        {
            string[][] keyboard =
            {
                new[] { "Steer", "W", "A", "S", "D", "or", "ARROWS" },
                new[] { "Dash", "SPACE" },
                new[] { "Active abilities", "Q", "E", "F", "C", "V" },
                new[] { "Look around the ship", "DRAG", "or", "2 FINGERS" },
                new[] { "Pause", "ESC" },
                new[] { "Choose a card", "1", "2", "3", "or", "CLICK" },
                new[] { "Photo mode", "P" },
                new[] { "Harbour  (main menu)", "H" },
                new[] { "Retry after a wreck", "R" },
            };
            string[][] gamepad =
            {
                new[] { "Steer", "LEFT STICK", "or", "D-PAD" },
                new[] { "Dash", "A" },
                new[] { "Active abilities", "X", "B", "RB", "LB", "RT" },
                new[] { "Pause", "START" },
                new[] { "Choose a card", "D-PAD", "+", "A" },
                new[] { "Photo mode", "SELECT" },
                new[] { "Harbour  (main menu)", "X" },
                new[] { "Retry after a wreck", "Y" },
            };
            string[][] touch =
            {
                new[] { "Steer", "DRAG ON THE LEFT" },
                new[] { "Dash", "BIG BUTTON" },
                new[] { "Active abilities", "PICTURE BUTTONS" },
                new[] { "Slow down", "SMALL BUTTON" },
                new[] { "Look around the ship", "SWIPE ON THE RIGHT" },
                new[] { "Pause", "TOP RIGHT" },
                new[] { "Choose a card", "TAP IT" },
                new[] { "Arrow buttons instead", "SETTINGS" },
                new[] { "Upgrades  (main menu)", "HARBOUR" },
            };
            if (Application.isMobilePlatform) ControlPanel(root, "TOUCH", new Vector2(-385, 30), touch);
            else ControlPanel(root, "KEYBOARD", new Vector2(-385, 30), keyboard);
            ControlPanel(root, "GAMEPAD", new Vector2(385, 30), gamepad);

            RectTransform note = UiKit.Rect("Note", root, C, new Vector2(0, -258), new Vector2(1240, 58));
            UiKit.Image("Back", note, UiKit.Rounded, UiKit.Alpha(Cyan, 0.05f), C, Vector2.zero, new Vector2(1240, 58), true, 2f);
            UiKit.Image("Edge", note, UiKit.OutlineThin, UiKit.Alpha(Cyan, 0.25f), C, Vector2.zero, new Vector2(1240, 58), true, 1.2f);
            UiKit.Image("Icon", note, UiKit.Sparkle, Cyan, C, new Vector2(-580, 0), new Vector2(26, 26));
            UiKit.Text("Text", note, Kb("ACTIVE") + " abilities wait for you to cast them. " + Kb("PASSIVE") + " ones work by themselves. Every ability card says which it is.",
                       false, 20, Ink, TextAlignmentOptions.Left, C, new Vector2(40, 0), new Vector2(1120, 50));
        }

        void ControlPanel(Transform root, string title, Vector2 at, string[][] rows)
        {
            Vector2 size = new Vector2(730, 470);
            RectTransform panel = UiKit.Rect(title, root, C, at, size);
            Card(panel, size, Gold, 0.18f);
            UiKit.Text("Title", panel, title, true, 21, Gold, TextAlignmentOptions.Left, C, new Vector2(-10, 196), new Vector2(660, 30), 8f);
            UiKit.Image("Rule", panel, UiKit.FadeSide, UiKit.Alpha(Gold, 0.2f), C, new Vector2(0, 170), new Vector2(660, 2));
            for (int r = 0; r < rows.Length; r++)
            {
                float y = 138f - r * 42f;   // nine rows fit
                if (r % 2 == 0) UiKit.Image("Stripe", panel, UiKit.RoundedSmall, new Color(1f, 1f, 1f, 0.025f), C, new Vector2(0, y), new Vector2(690, 40), true);
                UiKit.Text("Action", panel, rows[r][0], false, 20, Ink, TextAlignmentOptions.Left, C, new Vector2(-180, y), new Vector2(310, 40));
                float x = 0f;
                for (int i = 1; i < rows[r].Length; i++)
                {
                    string k = rows[r][i];
                    if (k == "or" || k == "+")
                    {
                        UiKit.Text("Sep", panel, k, false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(x + 14f, y), new Vector2(28, 30));
                        x += 30f;
                        continue;
                    }
                    float w = KeyWidth(k, 40f);
                    KeyCap(panel, k, new Vector2(x + w * 0.5f, y), 40f);
                    x += w + 8f;
                }
            }
        }

        // ------------------------------------------------------------------ page 3: read the sea

        void BuildSea(Transform root, List<System.Action<float>> anim)
        {
            // The warning sign: the one rule that covers every attack.
            Vector2 size = new Vector2(480, 560);
            RectTransform sign = UiKit.Rect("Warning Sign", root, C, new Vector2(-560, 0), size);
            Card(sign, size, Warn, 0.4f);
            UiKit.Image("Glow", sign, UiKit.Glow, UiKit.Alpha(Warn, 0.08f), C, new Vector2(0, 130), new Vector2(460, 300));
            UiKit.Text("Title", sign, "THE WARNING SIGN", true, 23, Warn, TextAlignmentOptions.Center, C, new Vector2(0, 236), new Vector2(440, 34), 5f);
            Image ring = WarningSign(sign, new Vector2(0, 112), 130f);
            anim.Add(t => PulseRing(ring, t, 130f));
            UiKit.Text("Body", sign,
                "Before a creature strikes, a warning sign flashes where it will hit.\n\n" +
                "Steer away the moment you see it. Once the sign is up the attack is aimed, so moving out of the way always works.",
                false, 19, Ink, TextAlignmentOptions.Top, C, new Vector2(0, -88), new Vector2(410, 200));
            UiKit.Image("Rule", sign, UiKit.FadeSide, UiKit.Alpha(Warn, 0.25f), C, new Vector2(0, -205), new Vector2(400, 2));
            UiKit.Text("Hint", sign, Kb("Night Eyes") + " cards give you longer warnings.", false, 17, Muted,
                       TextAlignmentOptions.Center, C, new Vector2(0, -238), new Vector2(420, 30));

            // The creatures, in the order you meet them.
            Creature(root, new Vector2(-10, 190), new Color(0.55f, 0.92f, 0.62f), UiKit.Leaf, "TURTLES", "LANTERN BAY",
                     "Only solid when they surface to breathe. Watch for the rising shell.");
            Creature(root, new Vector2(530, 190), Cyan, UiKit.Sparkle, "DOLPHINS", "LANTERN BAY",
                     "Harmless in mid-leap, solid between leaps. Cross while they fly.");
            Creature(root, new Vector2(-10, 0), new Color(1f, 0.58f, 0.86f), UiKit.Crescent, "JELLYFISH", "GLOW REEF",
                     "Blooms drift with the current and give no warning. Find the gap.");
            Creature(root, new Vector2(530, 0), new Color(0.62f, 0.76f, 1f), UiKit.Diamond, "ORCAS", "ORCA STRAIT",
                     "Fins gather at the edge, then the pod charges across. Leave their lane.");
            Creature(root, new Vector2(-10, -190), new Color(0.78f, 0.62f, 1f), UiKit.Ring, "HUMPBACKS", "STORM REACH",
                     "A ring of bubbles means one is about to lunge up. Get out of the ring!");
            Creature(root, new Vector2(530, -190), new Color(1f, 0.8f, 0.55f), UiKit.Star5, "ISLANDS & WRECKS", "EVERY ZONE",
                     "Reefs, islets and wrecks form channels. Look ahead and pick your gap early.");
        }

        void Creature(Transform root, Vector2 at, Color tint, Sprite glyph, string name, string zone, string body)
        {
            Vector2 size = new Vector2(510, 170);
            RectTransform tile = UiKit.Rect(name, root, C, at, size);
            Card(tile, size, tint, 0.25f);
            Medallion(tile, new Vector2(-190, 0), tint, glyph, 92f);
            TextMeshProUGUI n = UiKit.Text("Name", tile, name, true, 21, tint, TextAlignmentOptions.Left, C, new Vector2(40, 48), new Vector2(340, 30), 3f);
            n.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Text("Zone", tile, zone, true, 12, UiKit.Alpha(Muted, 0.85f), TextAlignmentOptions.Left, C, new Vector2(40, 22), new Vector2(340, 18), 4f);
            UiKit.Text("Body", tile, body, false, 18, Ink, TextAlignmentOptions.TopLeft, C, new Vector2(40, -34), new Vector2(340, 80));
        }

        // ------------------------------------------------------------------ page 4: grow stronger

        void BuildGrowth(Transform root)
        {
            // The loop, as a row of steps.
            string[] steps = { "COLLECT ORBS", "EARN XP", "LEVEL UP", "CHOOSE 1 OF 3 CARDS" };
            Color[] stepTint = { Cyan, Cyan, Gold, Gold };
            float[] widths = new float[steps.Length];
            float total = 0f;
            for (int i = 0; i < steps.Length; i++) { widths[i] = 70f + steps[i].Length * 13.5f; total += widths[i] + (i > 0 ? 56f : 0f); }
            float x = -total * 0.5f;
            for (int i = 0; i < steps.Length; i++)
            {
                if (i > 0)
                {
                    UiKit.Image("Link", root, UiKit.FadeSide, UiKit.Alpha(Gold, 0.4f), C, new Vector2(x + 28f, 246), new Vector2(44, 2));
                    UiKit.Image("Arrow", root, UiKit.Diamond, UiKit.Alpha(Gold, 0.8f), C, new Vector2(x + 28f, 246), new Vector2(10, 10));
                    x += 56f;
                }
                RectTransform chip = UiKit.Rect(steps[i], root, C, new Vector2(x + widths[i] * 0.5f, 246), new Vector2(widths[i], 50));
                UiKit.Image("Back", chip, UiKit.Rounded, UiKit.Alpha(stepTint[i], 0.08f), C, Vector2.zero, new Vector2(widths[i], 50), true, 2f);
                UiKit.Image("Edge", chip, UiKit.OutlineThin, UiKit.Alpha(stepTint[i], 0.45f), C, Vector2.zero, new Vector2(widths[i], 50), true, 1.2f);
                UiKit.Text("Label", chip, steps[i], true, 17, stepTint[i], TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(widths[i], 44), 3f)
                     .textWrappingMode = TextWrappingModes.NoWrap;
                x += widths[i];
            }

            // Three example cards, one of each kind.
            MiniCard(root, new Vector2(-620, 0), "lantern_flare", "ABILITY", "Lantern Flare", Rarity.Uncommon,
                     "Active: cast it with a key to throw back what is close to the boat.");
            MiniCard(root, new Vector2(-340, 0), "night_eyes", "BLESSING", "Night Eyes", Rarity.Common,
                     "A lasting boost. This one gives longer warnings.");
            MiniCard(root, new Vector2(-60, 0), "blood_moon", "BARGAIN", "Blood Moon", Rarity.Legendary,
                     "Power with a price, offered after each zone. Take it or sail on.");

            // Rarity.
            Vector2 size = new Vector2(700, 340);
            RectTransform panel = UiKit.Rect("Rarity", root, C, new Vector2(445, 0), size);
            Card(panel, size, Gold, 0.2f);
            UiKit.Text("Title", panel, "RARITY", true, 20, Gold, TextAlignmentOptions.Left, C, new Vector2(-180, 134), new Vector2(300, 28), 8f);
            for (int i = 0; i < 5; i++)
            {
                Rarity r = (Rarity)i;
                float y = 84f - i * 50f;
                Color c = Rarities.Color(r);
                UiKit.Image("Gem Glow", panel, UiKit.Glow, UiKit.Alpha(c, 0.3f), C, new Vector2(-312, y), new Vector2(60, 60));
                UiKit.Image("Gem", panel, UiKit.RarityGem(r), c, C, new Vector2(-312, y), new Vector2(28, 28));
                UiKit.Text("Name", panel, Rarities.Name(r).ToUpperInvariant(), true, 18, c, TextAlignmentOptions.Left, C, new Vector2(-158, y), new Vector2(240, 30), 3f);
                int level = Rarities.Unlock(r);
                UiKit.Text("Unlock", panel, level <= 1 ? "from the start" : "from level " + level, false, 16, Muted,
                           TextAlignmentOptions.Left, C, new Vector2(0, y), new Vector2(160, 30));
            }
            UiKit.Image("Divider", panel, UiKit.Pill, UiKit.Alpha(Gold, 0.15f), C, new Vector2(85, -10), new Vector2(2, 270), true, 8f);
            UiKit.Text("Notes", panel,
                "Rarer cards are stronger and show up as you level.\n\n" +
                "Hold " + Kb("3 abilities") + " (a 4th slot opens at level " + LevelSystem.UnlockSlotLevel + ") and " + Kb(Cards.BlessingSlots + " blessings") + ".\n\n" +
                "Pair an ability with the right blessing and a " + Hex(Rarities.Color(Rarity.Mythic), "Mythic evolution") + " may appear.",
                false, 17, Ink, TextAlignmentOptions.TopLeft, C, new Vector2(225, -14), new Vector2(240, 280));

            // Score.
            Tile(root, new Vector2(-405, -246), new Vector2(790, 96), Gold, "x6", "COMBOS",
                 "Grab orbs one after another. Every 5 in a row raises your score multiplier, up to x6, and orbs give more light.");
            Tile(root, new Vector2(405, -246), new Vector2(790, 96), Cyan, null, "CLOSE CALLS & THE GOLDEN STAR",
                 "Slip past danger by a hair for bonus points. Catch the golden star for a Starburst of extra score.");
        }

        void MiniCard(Transform root, Vector2 at, string art, string kind, string name, Rarity rarity, string line)
        {
            Vector2 size = new Vector2(260, 340);
            Color rc = Rarities.Color(rarity);
            RectTransform card = UiKit.Rect(name, root, C, at, size);
            UiKit.Image("Glow", card, UiKit.Glow, UiKit.Alpha(rc, 0.1f), C, Vector2.zero, size * 1.5f);
            Card(card, size, rc, 0.55f);
            Vector2 artSize = new Vector2(240, 180);
            RectTransform mask = UiKit.Mask("Art Mask", card, UiKit.Rounded, C, new Vector2(0, 70), artSize, 2.4f);
            Texture2D tex = Resources.Load<Texture2D>("CardArt/" + art);
            if (tex != null) Cover(UiKit.Raw("Art", mask, tex, C, Vector2.zero, artSize), tex, artSize);
            UiKit.Image("Art Fade", mask, UiKit.FadeUp, new Color(0.016f, 0.022f, 0.055f, 0.8f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(240, 60));
            UiKit.Image("Gem", card, UiKit.RarityGem(rarity), rc, C, new Vector2(100, 142), new Vector2(20, 20));
            Chip(card, kind, new Vector2(0, -42), rc);
            UiKit.Text("Name", card, name, true, 19, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -78), new Vector2(240, 28), 1f);
            UiKit.Text("Line", card, line, false, 16, Muted, TextAlignmentOptions.Top, C, new Vector2(0, -130), new Vector2(226, 70));
        }

        // ------------------------------------------------------------------ page 5: the voyage

        void BuildVoyage(Transform root, List<System.Action<float>> anim)
        {
            Headline(root, "Sail from the harbour into the unknown", null);

            // The route: six named zones and one left to find.
            string[] zones = { "LANTERN BAY", "GLOW REEF", "SUNSET CHANNEL", "ORCA STRAIT", "STORM REACH", "AURORA DEEP", "???" };
            Color[] tints =
            {
                new Color(1f, 0.8f, 0.45f), new Color(0.4f, 0.95f, 0.85f), new Color(1f, 0.6f, 0.45f), new Color(0.62f, 0.76f, 1f),
                new Color(0.75f, 0.65f, 1f), new Color(0.55f, 1f, 0.7f), UiKit.Alpha(Muted, 0.6f),
            };
            const float y = 150f, x0 = -690f, step = 230f;
            UiKit.Image("Route", root, UiKit.FadeSide, UiKit.Alpha(Gold, 0.4f), C, new Vector2(0, y), new Vector2(1500, 2));
            var nodeGlow = new Image[zones.Length];
            for (int i = 0; i < zones.Length; i++)
            {
                Vector2 p = new Vector2(x0 + i * step, y);
                bool unknown = i == zones.Length - 1;
                nodeGlow[i] = UiKit.Image("Glow", root, UiKit.Glow, UiKit.Alpha(tints[i], 0.3f), C, p, new Vector2(96, 96));
                UiKit.Image("Ring", root, UiKit.RingThin, UiKit.Alpha(tints[i], 0.75f), C, p, new Vector2(44, 44));
                UiKit.Image("Node", root, unknown ? UiKit.Ring : UiKit.Circle, tints[i], C, p, new Vector2(22, 22));
                UiKit.Text("Number", root, "ZONE " + (i + 1), true, 11, UiKit.Alpha(Muted, 0.8f), TextAlignmentOptions.Center, C, p + new Vector2(0, 40), new Vector2(120, 16), 3f);
                UiKit.Text("Name", root, zones[i], true, 15, tints[i], TextAlignmentOptions.Center, C, p + new Vector2(0, -42), new Vector2(220, 22), 2f)
                     .textWrappingMode = TextWrappingModes.NoWrap;
            }
            Image boatGlow = UiKit.Image("Boat Glow", root, UiKit.Glow, UiKit.Alpha(Gold, 0.5f), C, new Vector2(x0, y), new Vector2(70, 70));
            Image boat = UiKit.Image("Boat", root, UiKit.Sparkle, new Color(1f, 0.95f, 0.8f), C, new Vector2(x0, y), new Vector2(24, 24));
            anim.Add(t =>
            {
                // A spark sails the route, slowing into the unknown.
                float u = Mathf.Repeat(t / 9f, 1f);
                float x = x0 + Mathf.Sin(u * Mathf.PI * 0.5f) * step * (zones.Length - 1);
                boat.rectTransform.anchoredPosition = boatGlow.rectTransform.anchoredPosition = new Vector2(x, y);
                boat.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 40f);
                float fade = Mathf.Clamp01((1f - u) * 8f) * Mathf.Clamp01(u * 20f);
                boat.color = UiKit.Alpha(boat.color, fade);
                boatGlow.color = UiKit.Alpha(Gold, 0.5f * fade);
                Image last = nodeGlow[zones.Length - 1];
                last.color = UiKit.Alpha(Muted, 0.15f + 0.15f * Mathf.Sin(t * 1.6f));
            });

            // Guardians.
            Vector2 band = new Vector2(1400, 104);
            RectTransform guardian = UiKit.Rect("Guardians", root, C, new Vector2(0, 30), band);
            Card(guardian, band, Coral, 0.3f);
            Sprite boss = Icon("log_bosses");
            if (boss != null) UiKit.Image("Icon", guardian, boss, Color.white, C, new Vector2(-640, 0), new Vector2(78, 78));
            else Medallion(guardian, new Vector2(-640, 0), Coral, UiKit.Star5, 78f);
            UiKit.Text("Title", guardian, "A GUARDIAN WAITS AT THE END OF EVERY ZONE", true, 20, Coral, TextAlignmentOptions.Left, C, new Vector2(60, 24), new Vector2(1240, 28), 4f);
            UiKit.Text("Body", guardian,
                "Survive its attacks to calm it: every round you get through without a hit calms it more. Calm it fully to refill your light and win a free card.",
                false, 18, Ink, TextAlignmentOptions.TopLeft, C, new Vector2(60, -18), new Vector2(1240, 50));

            // Between zones, and between voyages.
            InfoTile(root, new Vector2(-540, -180), "wayfinder", new Color(0.55f, 0.85f, 1f), "CHOOSE YOUR ROUTE",
                     "After each zone, pick the next route: a safe one, or a risky one that pays more pearls.");
            InfoTile(root, new Vector2(0, -180), "log_activities", new Color(0.55f, 1f, 0.75f), "CHALLENGES & EVENTS",
                     "Sail into a beacon of light to take on a challenge for score and XP. Sea events change the waters for a while.");
            InfoTile(root, new Vector2(540, -180), "pearl", new Color(1f, 0.92f, 0.85f), "HARBOUR & PEARLS",
                     "Every run raises your Captain Level, which opens upgrades in the " + Kb("Harbour") + ". Pearls buy them, and deeper zones need pearls invested.");
        }

        void InfoTile(Transform root, Vector2 at, string icon, Color tint, string title, string body)
        {
            Vector2 size = new Vector2(520, 210);
            RectTransform tile = UiKit.Rect(title, root, C, at, size);
            Card(tile, size, tint, 0.25f);
            Sprite s = Icon(icon);
            if (s != null) UiKit.Image("Icon", tile, s, Color.white, C, new Vector2(-200, 52), new Vector2(76, 76));
            else Medallion(tile, new Vector2(-200, 52), tint, UiKit.Sparkle, 70f);
            UiKit.Text("Title", tile, title, true, 20, tint, TextAlignmentOptions.Left, C, new Vector2(50, 52), new Vector2(360, 30), 3f)
                 .textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Text("Body", tile, body, false, 18, Ink, TextAlignmentOptions.TopLeft, C, new Vector2(0, -42), new Vector2(460, 100));
        }

        // ------------------------------------------------------------------ pieces

        void Headline(Transform root, string title, string lead)
        {
            TextMeshProUGUI t = UiKit.Text("Headline", root, title, true, 32, Gold, TextAlignmentOptions.Center, C, new Vector2(0, lead != null ? 252 : 246), new Vector2(1400, 46), 3f);
            UiKit.Shadow(t);
            if (lead != null)
                UiKit.Text("Lead", root, lead, false, 21, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 208), new Vector2(1300, 32));
        }

        RectTransform StepCard(Transform root, Vector2 at, int number, Color tint, string title, string body)
        {
            Vector2 size = new Vector2(460, 380);
            RectTransform card = UiKit.Rect(title, root, C, at, size);
            Card(card, size, tint, 0.3f);
            UiKit.Image("Glow", card, UiKit.Glow, UiKit.Alpha(tint, 0.08f), C, new Vector2(0, 80), new Vector2(440, 260));
            UiKit.Image("Badge", card, UiKit.Circle, tint, C, new Vector2(-190, 150), new Vector2(42, 42));
            TextMeshProUGUI n = UiKit.Text("Number", card, number.ToString(), true, 22, DarkText, TextAlignmentOptions.Center, C, new Vector2(-190, 151), new Vector2(42, 42));
            n.fontStyle |= FontStyles.Bold;
            UiKit.Text("Title", card, title, true, 25, tint, TextAlignmentOptions.Center, C, new Vector2(0, -44), new Vector2(420, 34), 6f);
            UiKit.Text("Body", card, body, false, 19, Ink, TextAlignmentOptions.Top, C, new Vector2(0, -122), new Vector2(400, 110));
            return card;
        }

        static void Card(RectTransform rt, Vector2 size, Color tint, float edge)
        {
            UiKit.Image("Back", rt, UiKit.Rounded, Surface, C, Vector2.zero, size, true, 1.6f);
            UiKit.Image("Sheen", rt, UiKit.FadeDown, UiKit.Alpha(tint, 0.05f), new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(size.x - 12f, Mathf.Min(140f, size.y * 0.6f)));
            UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(tint, edge), C, Vector2.zero, size, true, 1.2f);
        }

        static void Chip(RectTransform parent, string text, Vector2 at, Color tint)
        {
            float w = 36f + text.Length * 11f;
            UiKit.Image("Chip", parent, UiKit.Pill, UiKit.Alpha(tint, 0.16f), C, at, new Vector2(w, 26), true, 4f);
            UiKit.Text("Chip Text", parent, text, true, 13, tint, TextAlignmentOptions.Center, C, at + new Vector2(0, 1), new Vector2(w, 26), 4f)
                 .textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void Tile(Transform root, Vector2 at, Vector2 size, Color tint, string badge, string title, string body)
        {
            RectTransform tile = UiKit.Rect(title, root, C, at, size);
            Card(tile, size, tint, 0.28f);
            Vector2 icon = new Vector2(-size.x * 0.5f + 52f, 0);
            UiKit.Image("Glow", tile, UiKit.Glow, UiKit.Alpha(tint, 0.25f), C, icon, new Vector2(90, 90));
            UiKit.Image("Ring", tile, UiKit.RingThin, UiKit.Alpha(tint, 0.7f), C, icon, new Vector2(58, 58));
            if (badge != null) UiKit.Text("Badge", tile, badge, true, 20, tint, TextAlignmentOptions.Center, C, icon + new Vector2(0, 1), new Vector2(58, 58));
            else UiKit.Image("Star", tile, UiKit.Star5, tint, C, icon, new Vector2(30, 30));
            float textX = 50f, textW = size.x - 130f;
            UiKit.Text("Title", tile, title, true, 17, tint, TextAlignmentOptions.Left, C, new Vector2(textX, 24), new Vector2(textW, 24), 3f);
            UiKit.Text("Body", tile, body, false, 17, Ink, TextAlignmentOptions.TopLeft, C, new Vector2(textX, -14), new Vector2(textW, 50));
        }

        static void Medallion(RectTransform parent, Vector2 at, Color tint, Sprite glyph, float size)
        {
            UiKit.Image("Glow", parent, UiKit.Glow, UiKit.Alpha(tint, 0.28f), C, at, Vector2.one * size * 1.5f);
            UiKit.Image("Disc", parent, UiKit.Circle, new Color(0.03f, 0.04f, 0.1f, 0.9f), C, at, Vector2.one * size);
            UiKit.Image("Ring", parent, UiKit.RingThin, UiKit.Alpha(tint, 0.8f), C, at, Vector2.one * size);
            UiKit.Image("Glyph", parent, glyph, tint, C, at, Vector2.one * size * 0.45f);
        }

        /// <summary>The game's warning sign; returns the ring that pulses out of it.</summary>
        static Image WarningSign(RectTransform parent, Vector2 at, float size)
        {
            Image ring = UiKit.Image("Pulse", parent, UiKit.RingThin, UiKit.Alpha(Warn, 0.5f), C, at, Vector2.one * size);
            UiKit.Image("Glow", parent, UiKit.Glow, UiKit.Alpha(Warn, 0.3f), C, at, Vector2.one * size * 1.8f);
            UiKit.Image("Sign", parent, UiKit.Diamond, Warn, C, at, Vector2.one * size);
            UiKit.Image("Inner", parent, UiKit.Diamond, new Color(0.08f, 0.05f, 0.03f), C, at, Vector2.one * size * 0.8f);
            TextMeshProUGUI mark = UiKit.Text("Mark", parent, "!", true, size * 0.5f, Warn, TextAlignmentOptions.Center, C, at + new Vector2(0, 2), Vector2.one * size);
            mark.fontStyle |= FontStyles.Bold;
            return ring;
        }

        static void PulseRing(Image ring, float t, float size)
        {
            float u = Mathf.Repeat(t / 1.4f, 1f);
            ring.rectTransform.sizeDelta = Vector2.one * size * Mathf.Lerp(0.9f, 2.1f, UiKit.EaseOut(u));
            ring.color = UiKit.Alpha(Warn, 0.6f * (1f - u));
        }

        static float KeyWidth(string label, float height) { return Mathf.Max(height, 24f + label.Length * 13f); }

        /// <summary>A key cap; returns its edge, which can light up.</summary>
        static Image KeyCap(RectTransform parent, string label, Vector2 at, float height)
        {
            float w = KeyWidth(label, height);
            Vector2 size = new Vector2(w, height);
            RectTransform rt = UiKit.Rect("Key " + label, parent, C, at, size);
            UiKit.Image("Shadow", rt, UiKit.RoundedSmall, new Color(0f, 0f, 0.02f, 0.55f), C, new Vector2(0, -4), size, true);
            UiKit.Image("Cap", rt, UiKit.RoundedSmall, new Color(0.1f, 0.13f, 0.25f, 1f), C, Vector2.zero, size, true);
            UiKit.Image("Top", rt, UiKit.FadeDown, new Color(1f, 1f, 1f, 0.06f), new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(w - 8f, height * 0.5f));
            Image edge = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(Ink, 0.3f), C, Vector2.zero, size, true);
            TextMeshProUGUI t = UiKit.Text("Label", rt, label, true, label.Length > 2 ? 14 : 19, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 1), size, label.Length > 2 ? 2f : 0f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return edge;
        }

        static void Cover(RawImage img, Texture tex, Vector2 box)
        {
            // Fill the box, cropping the painting's sides or (towards the top) its ends.
            float ta = (float)tex.width / tex.height, ba = box.x / box.y;
            if (ta > ba) { float w = ba / ta; img.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f); }
            else { float h = ta / ba; img.uvRect = new Rect(0f, Mathf.Clamp01(0.62f - h * 0.5f), 1f, h); }
        }

        static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

        /// <summary>One of the harbour's painted medallions (Resources/HarbourIcons).</summary>
        static Sprite Icon(string name)
        {
            Sprite sprite;
            if (iconCache.TryGetValue(name, out sprite)) return sprite;
            Texture2D tex = Resources.Load<Texture2D>("HarbourIcons/" + name);
            sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            iconCache[name] = sprite;
            return sprite;
        }

        static string Kb(string k) { return "<color=" + GoldHex + ">" + k + "</color>"; }

        static string Hex(Color c, string text) { return "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + text + "</color>"; }
    }
}
