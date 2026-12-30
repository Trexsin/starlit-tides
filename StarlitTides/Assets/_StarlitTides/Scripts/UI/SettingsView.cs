// SettingsView: connects the Settings screen's sliders, toggles, dropdowns and
// buttons to the SettingsManager / DisplayManager, and shows the current values.
//
// Two columns: General (volumes, fullscreen, FPS counter, intro, battery saver,
// 30 fps in menus, automatic resolution drop, auto-accelerate) and Graphics (quality preset,
// display resolution, 3D resolution, anti-aliasing, shadows, reflections, colour
// depth, frame rate, auto-detect).
//
// LOW, MEDIUM and HIGH are presets: each sets every graphics option at once, HIGH to the
// best there is. Changing one option by itself turns the preset into CUSTOM, and CUSTOM
// brings that mix back after trying a preset (SettingsManager.GraphicsMix).
//
// Changes wait for the Apply button: the screen edits a pending copy of the
// settings, Apply hands it to the managers, and Back (or leaving the screen)
// drops whatever wasn't applied. The volume sliders are the exception: they
// change straight away, so you can hear the level while you drag (Effects plays a
// soft chime as it moves, and the music isn't muffled while this screen is open).
//
// DISPLAY (a button beside APPLY and BACK) opens the display page: brightness,
// gamma, contrast, saturation and glow. Those change straight away too, and the
// rest of the screen (dimming included) is hidden while the page is open, so the
// real picture shows above it. RESET puts them back as the game was made; DONE
// (or Esc) returns to the settings. The page is made at runtime from copies of
// the screen's own controls.
//
// On a phone the desktop-only rows (fullscreen, display resolution, keyboard hints)
// are hidden, "Arrow buttons" and "Vibration" toggles are added, and the
// two columns become one scrolling list of bigger rows (PhoneLayout), with bigger
// buttons along the bottom. GRAPHICS comes first there: four big LOW / MEDIUM / HIGH /
// CUSTOM buttons and auto-detect; the options the presets set are at the end of the list.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class SettingsView : MonoBehaviour
    {
        public Slider masterSlider;
        public Slider musicSlider;
        public Slider sfxSlider;
        public TextMeshProUGUI qualityText;
        public Button qualityLeft;
        public Button qualityRight;
        [Tooltip("Display resolution: the size of the whole picture (DisplayManager.DisplayOptions).")]
        public TMP_Dropdown resolutionDropdown;
        [Tooltip("3D resolution: 100% .. 50% of the display resolution.")]
        public TMP_Dropdown renderDropdown;
        public TMP_Dropdown antiAliasingDropdown;
        public TMP_Dropdown shadowsDropdown;
        public TMP_Dropdown reflectionsDropdown;
        public TMP_Dropdown colorDepthDropdown;
        public TMP_Dropdown frameRateDropdown;
        public TextMeshProUGUI resolutionDetail;
        public Button autoDetectButton;
        public Toggle fullscreenToggle;
        public Toggle fpsToggle;
        public Toggle introToggle;
        public Toggle batterySaverToggle;
        public Toggle menuFpsToggle;
        public Toggle adaptiveToggle;
        [Tooltip("Auto-accelerate. Made at runtime under the last General toggle if the scene has none.")]
        public Toggle autoAccelToggle;
        Toggle touchArrowsToggle, vibrationToggle;   // phones only
        Toggle lookToggle;                           // made at runtime
        [Tooltip("Applies the pending changes.")]
        public Button applyButton;
        [Tooltip("'Unapplied changes' / 'Settings applied'.")]
        public TextMeshProUGUI applyStatus;

        /// <summary>Everything the screen can change (except the volumes, which are live).</summary>
        struct Values
        {
            public SettingsManager.GraphicsMix gfx;
            public int display;
            public bool fullscreen, showFps, intro, batterySaver, menuFps, autoAccel, arrows, vibration, look;
        }

        // The display page.
        GameObject displayPage;
        Button displayButton, displayDone;
        Slider[] displaySliders;
        TextMeshProUGUI[] displayValues;
        readonly List<GameObject> hiddenForDisplay = new List<GameObject>();

        /// <summary>True while the display page is open.</summary>
        public bool DisplayOpen { get { return displayPage != null && displayPage.activeSelf; } }

        Values pending;
        bool seenFullscreen;   // the Fullscreen setting last time we looked (it can change under us)
        // The player's own mix of graphics options: what CUSTOM goes back to.
        SettingsManager.GraphicsMix customMix;
        bool hasCustom;
        bool refreshing;
        float appliedMessageUntil;
        float nextChime;
        CanvasGroup screenGroup;

        /// <summary>True while the screen shows changes that haven't been applied.</summary>
        public bool Dirty { get { return !pending.Equals(Saved()); } }

        void Awake()
        {
            masterSlider.onValueChanged.AddListener(v => { if (!refreshing) SettingsManager.Instance.SetMasterVolume(v); });
            musicSlider.onValueChanged.AddListener(v => { if (!refreshing) SettingsManager.Instance.SetMusicVolume(v); });
            sfxSlider.onValueChanged.AddListener(v => { if (!refreshing) { SettingsManager.Instance.SetSfxVolume(v); Chime(); } });
            screenGroup = GetComponent<CanvasGroup>();
            if (autoAccelToggle == null) autoAccelToggle = MakeAutoAccelToggle();
            bool phone = Application.isMobilePlatform;
            lookToggle = CloneToggle(adaptiveToggle, phone ? "Look around (swipe the right side)" : "Look around (drag or two-finger slide)");
            if (!phone) PackToggles();
            if (phone)
            {
                touchArrowsToggle = CloneToggle(adaptiveToggle, "Arrow buttons (instead of drag to steer)");
                vibrationToggle = CloneToggle(adaptiveToggle, "Vibration");
            }
            BuildDisplayPage();
            qualityLeft.onClick.AddListener(() => ChangeQuality(-1));
            qualityRight.onClick.AddListener(() => ChangeQuality(1));
            Bind(fullscreenToggle, v => pending.fullscreen = v);
            Bind(fpsToggle, v => pending.showFps = v);
            Bind(introToggle, v => pending.intro = v);
            Bind(batterySaverToggle, v => pending.batterySaver = v);
            Bind(menuFpsToggle, v => pending.menuFps = v);
            Bind(adaptiveToggle, v => pending.gfx.adaptive = v);
            Bind(autoAccelToggle, v => pending.autoAccel = v);
            Bind(touchArrowsToggle, v => pending.arrows = v);
            Bind(vibrationToggle, v => pending.vibration = v);
            Bind(lookToggle, v => pending.look = v);

            Bind(resolutionDropdown, null, i => pending.display = i);
            var percents = new List<string>();
            for (int i = 0; i < DisplayManager.RenderFractions.Length; i++) percents.Add(DisplayManager.RenderOptionLabel(i));
            Bind(renderDropdown, percents, i => pending.gfx.render = i);
            Bind(antiAliasingDropdown, new List<string>(SettingsManager.AntiAliasingNames), i => pending.gfx.antiAliasing = i);
            Bind(shadowsDropdown, new List<string>(SettingsManager.ShadowNames), i => pending.gfx.shadows = i);
            Bind(reflectionsDropdown, new List<string>(SettingsManager.ReflectionNames), i => pending.gfx.reflections = i);
            Bind(colorDepthDropdown, new List<string>(SettingsManager.ColorDepthNames), i => pending.gfx.colorDepth = i);
            Bind(frameRateDropdown, new List<string>(SettingsManager.FrameRateNames), i => pending.gfx.frameRate = i);
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
            if (autoDetectButton != null) autoDetectButton.onClick.AddListener(() =>
            {
                // Auto-detect measures and saves real settings: drop the pending edits first.
                if (DisplayManager.Instance == null) return;
                pending = Saved();
                DisplayManager.Instance.AutoDetect();
                Refresh();
            });
            Transform hint = transform.Find("Graphics Hint");
            if (hint != null) hint.GetComponent<TextMeshProUGUI>().text = PresetHint;
            Transform controls = transform.Find("Hint");
            if (controls != null) controls.GetComponent<TextMeshProUGUI>().text = ControlsHint;
            // The line under the options shrinks to fit instead of running out of the column.
            if (resolutionDetail != null) { resolutionDetail.enableAutoSizing = true; resolutionDetail.fontSizeMin = 13f; resolutionDetail.fontSizeMax = resolutionDetail.fontSize; }
            if (phone) PhoneLayout();
        }

        public const string ControlsHint = "WASD / arrows steer, Space dash, Q E F C V abilities\nDrag to look around, Esc pause, P photo mode. Gamepad supported";
        public const string PresetHint = "A preset sets every option here. Change one yourself and it becomes Custom.";

        // Desktop: the General toggles share the space they had, one row more, a little closer together.
        void PackToggles()
        {
            Toggle[] rows = { fullscreenToggle, fpsToggle, introToggle, batterySaverToggle, menuFpsToggle, adaptiveToggle, autoAccelToggle, lookToggle };
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                RectTransform rt = (RectTransform)rows[i].transform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 76f - i * 48f);
            }
        }

        Toggle CloneToggle(Toggle source, string text)
        {
            if (source == null) return null;
            GameObject go = Instantiate(source.gameObject, source.transform.parent, false);
            go.name = text + " Toggle";
            TextMeshProUGUI label = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = text;
            Toggle toggle = go.GetComponent<Toggle>();
            toggle.onValueChanged.RemoveAllListeners();
            return toggle;
        }

        // ---------------------------------------------------------------- phones

        const float PhoneScale = 1.45f, PhoneRow = 66f;

        // LOW / MEDIUM / HIGH / CUSTOM: the quality preset as one row of buttons, the chosen one lit.
        Button[] qualityButtons;
        Image[] qualityFills;
        TextMeshProUGUI[] qualityNames;
        ScrollRect phoneScroll;
        float advancedY;   // where ADVANCED GRAPHICS starts in the list

        RectTransform MakeQualityButtons()
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            RectTransform row = UiKit.Rect("Quality Buttons", transform, mid, new Vector2(400f, 0f), new Vector2(700f, 64f));
            int count = CustomChoice + 1;
            qualityButtons = new Button[count];
            qualityFills = new Image[count];
            qualityNames = new TextMeshProUGUI[count];
            const float Gap = 12f;
            float width = (700f - Gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                int level = i;
                string label = ChoiceName(i);
                Vector2 at = new Vector2(-350f + width * 0.5f + i * (width + Gap), 0f);
                Image fill = UiKit.Image(label + " Quality", row, UiKit.RoundedSmall, UiKit.Glass, mid, at, new Vector2(width, 64f), true);
                fill.raycastTarget = true;
                UiKit.Image("Edge", fill.transform, UiKit.OutlineThin, UiKit.Alpha(UiKit.Ink, 0.35f), mid, Vector2.zero, new Vector2(width, 64f), true);
                qualityNames[i] = UiKit.Text("Name", fill.transform, label.ToUpper(), true, 24f, UiKit.Ink, TextAlignmentOptions.Center, mid, Vector2.zero, new Vector2(width, 40f), 3f);
                Button button = fill.gameObject.AddComponent<Button>();
                button.targetGraphic = fill;
                button.onClick.AddListener(() => { PickQuality(level); Haptics.Play(Haptics.Kind.Tick); });
                qualityFills[i] = fill;
                qualityButtons[i] = button;
            }
            return row;
        }

        void ShowQualityButtons(bool free)
        {
            if (qualityButtons == null) return;
            for (int i = 0; i < qualityButtons.Length; i++)
            {
                bool on = i == Choice;
                qualityFills[i].color = on ? UiKit.Gold : UiKit.Glass;
                qualityNames[i].color = on ? UiKit.Night : UiKit.Ink;
                qualityNames[i].fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                qualityButtons[i].interactable = free;
            }
        }

        // A thin bar at the list's right edge: shows there is more below.
        static void AddScrollbar(ScrollRect scroll, RectTransform viewport)
        {
            RectTransform bar = UiKit.Rect("Scrollbar", viewport.parent, new Vector2(0.5f, 0.5f), viewport.anchoredPosition + new Vector2(viewport.sizeDelta.x * 0.5f + 6f, 0f), new Vector2(10f, viewport.sizeDelta.y - 20f));
            bar.SetSiblingIndex(viewport.GetSiblingIndex() + 1);
            Image track = bar.gameObject.AddComponent<Image>();
            track.sprite = UiKit.Pill; track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = 4f;
            track.color = UiKit.Alpha(UiKit.Ink, 0.12f);
            RectTransform handle = UiKit.Stretch("Handle", bar);
            Image grip = handle.gameObject.AddComponent<Image>();
            grip.sprite = UiKit.Pill; grip.type = Image.Type.Sliced; grip.pixelsPerUnitMultiplier = 4f;
            grip.color = UiKit.Alpha(UiKit.Gold, 0.8f);
            Scrollbar s = bar.gameObject.AddComponent<Scrollbar>();
            s.targetGraphic = grip;
            s.handleRect = handle;
            s.direction = Scrollbar.Direction.BottomToTop;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = s;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        void PhoneLayout()
        {
            Transform screen = transform;
            foreach (string n in new[] { "Fullscreen Toggle", "Display resolution Label", "Display resolution Dropdown", "Hint", "Graphics Hint" })
            {
                Transform t = screen.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            if (batterySaverToggle != null)
            {
                TextMeshProUGUI label = batterySaverToggle.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null) label.text = "Battery saver (30 fps)";
            }

            // The list: between the title and the APPLY status line, clipped, scrolled by dragging.
            RectTransform viewport = new GameObject("Phone List", typeof(RectTransform)).GetComponent<RectTransform>();
            viewport.SetParent(screen, false);
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(0.5f, 0.5f);
            viewport.anchoredPosition = new Vector2(0f, 22f);
            viewport.sizeDelta = new Vector2(1560f, 690f);
            Transform title = screen.Find("Title");
            viewport.SetSiblingIndex(title != null ? title.GetSiblingIndex() + 1 : 1);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image catcher = viewport.gameObject.AddComponent<Image>();   // so a drag between rows still scrolls
            catcher.color = Color.clear;
            RectTransform content = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            AddScrollbar(scroll, viewport);
            phoneScroll = scroll;

            // The preset is the row of buttons here, not the desktop's < HIGH > stepper.
            foreach (Component c in new Component[] { screen.Find("Quality Label"), qualityLeft, qualityText, qualityRight })
                if (c != null) c.gameObject.SetActive(false);
            Transform graphicsHeader = screen.Find("Graphics Header"), advancedHeader = null;
            if (graphicsHeader != null)
            {
                advancedHeader = Instantiate(graphicsHeader.gameObject, screen, false).transform;
                advancedHeader.name = "Advanced Header";
                TextMeshProUGUI text = advancedHeader.GetComponent<TextMeshProUGUI>();
                if (text != null) text.text = "ADVANCED GRAPHICS";
            }

            var rows = new List<Transform[]>
            {
                Items("Graphics Header"),
                new Transform[] { MakeQualityButtons() },
                Items(autoDetectButton), Items(resolutionDetail),
                Items("General Header"),
                Items(masterSlider), Items(musicSlider), Items(sfxSlider),
                Items(autoAccelToggle), Items(touchArrowsToggle), Items(lookToggle), Items(vibrationToggle), Items(introToggle), Items(fpsToggle), Items(menuFpsToggle), Items(batterySaverToggle),
                Items("Advanced Header"),
                Items(renderDropdown), Items(antiAliasingDropdown), Items(shadowsDropdown), Items(reflectionsDropdown), Items(colorDepthDropdown), Items(frameRateDropdown),
                Items(adaptiveToggle),
            };
            float y = 20f;
            foreach (Transform[] items in rows)
            {
                if (items == null || items.Length == 0 || items[0] == null) continue;
                bool header = items[0].name.EndsWith("Header");
                if (header && y > 20f) y += 24f * PhoneScale;
                if (items[0].name == "Advanced Header") advancedY = y;
                float step = (items[0].name == "Quality Buttons" ? 84f : PhoneRow) * PhoneScale;
                RectTransform row = new GameObject(items[0].name + " Row", typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(content, false);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.sizeDelta = Vector2.zero;
                row.anchoredPosition = new Vector2(0f, -y - step * 0.5f);
                row.localScale = Vector3.one * PhoneScale;
                // Keep each piece where it sat beside the others; the column's centre goes to the row's.
                Vector2 origin = ((RectTransform)items[0]).anchoredPosition;
                origin.x = origin.x < 0f ? -400f : 400f;
                foreach (Transform item in items)
                {
                    if (item == null) continue;
                    RectTransform rt = (RectTransform)item;
                    Vector2 at = rt.anchoredPosition;
                    rt.SetParent(row, false);
                    rt.anchoredPosition = at - origin;
                }
                y += step;
            }
            content.sizeDelta = new Vector2(0f, y + 30f);

            // Bigger buttons along the bottom (DISPLAY, APPLY, BACK).
            float buttonsY = applyButton != null ? ((RectTransform)applyButton.transform).anchoredPosition.y : -405f;
            string[] names = { "DISPLAY Button", "APPLY Button", "BACK Button" };
            for (int i = 0; i < names.Length; i++)
            {
                Transform b = screen.Find(names[i]);
                if (b == null) continue;
                RectTransform rt = (RectTransform)b;
                rt.localScale = Vector3.one * 1.25f;
                rt.anchoredPosition = new Vector2((i - 1) * 440f, buttonsY + 8f);
            }
            if (applyStatus != null) applyStatus.rectTransform.anchoredPosition += new Vector2(0f, -4f);
        }

        // A row's pieces: a control and its label (named like it), or objects found by name.
        Transform[] Items(Component control)
        {
            if (control == null) return null;
            Transform t = control.transform;
            string n = t.name;
            int cut = n.LastIndexOf(' ');
            Transform label = cut > 0 && !(control is Toggle) ? t.parent.Find(n.Substring(0, cut) + " Label") : null;
            return label != null ? new[] { t, label } : new[] { t };
        }

        Transform[] Items(string name, params Component[] more)
        {
            var list = new List<Transform> { transform.Find(name) };
            foreach (Component c in more) if (c != null) list.Add(c.transform);
            return list.ToArray();
        }

        // A copy of the last General toggle, one row lower; the keyboard hint moves down to make room.
        Toggle MakeAutoAccelToggle()
        {
            if (adaptiveToggle == null) return null;
            RectTransform source = (RectTransform)adaptiveToggle.transform;
            GameObject go = Instantiate(adaptiveToggle.gameObject, source.parent, false);
            go.name = "Auto-accelerate Toggle";
            RectTransform rt = (RectTransform)go.transform;
            rt.anchoredPosition = source.anchoredPosition + new Vector2(0f, -55f);
            TextMeshProUGUI label = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "Auto-accelerate (back to slow down)";
            Transform hint = source.parent.Find("Hint");
            if (hint != null)
            {
                RectTransform h = (RectTransform)hint;
                h.anchoredPosition = new Vector2(h.anchoredPosition.x, rt.anchoredPosition.y - 54f);
                h.sizeDelta = new Vector2(h.sizeDelta.x, 52f);
            }
            Toggle toggle = go.GetComponent<Toggle>();
            toggle.onValueChanged.RemoveAllListeners();
            return toggle;
        }

        // ---------------------------------------------------------------- display page

        void BuildDisplayPage()
        {
            Transform screen = transform;
            Transform panelSource = screen.Find("Panel");
            Transform labelSource = screen.Find("Master volume Label");
            if (applyButton == null || masterSlider == null || panelSource == null || labelSource == null) return;

            // DISPLAY joins APPLY and BACK along the bottom.
            RectTransform apply = (RectTransform)applyButton.transform;
            float buttonsY = apply.anchoredPosition.y;
            displayButton = CloneButton(applyButton, "DISPLAY", screen, "DISPLAY Button");
            ((RectTransform)displayButton.transform).anchoredPosition = new Vector2(-400f, buttonsY);
            apply.anchoredPosition = new Vector2(0f, buttonsY);
            Transform back = screen.Find("BACK Button");
            if (back != null) ((RectTransform)back).anchoredPosition = new Vector2(400f, buttonsY);
            displayButton.onClick.AddListener(OpenDisplay);

            displayPage = new GameObject("Display Page", typeof(RectTransform));
            RectTransform page = (RectTransform)displayPage.transform;
            page.SetParent(screen, false);
            page.anchorMin = Vector2.zero;
            page.anchorMax = Vector2.one;
            page.offsetMin = page.offsetMax = Vector2.zero;

            // A low panel, so the picture above it shows the changes.
            RectTransform panel = (RectTransform)Instantiate(panelSource.gameObject, page, false).transform;
            panel.name = "Panel";
            panel.anchoredPosition = new Vector2(0f, -262f);
            panel.sizeDelta = new Vector2(1180f, 440f);
            Transform headerSource = screen.Find("General Header");
            if (headerSource != null)
            {
                GameObject header = Instantiate(headerSource.gameObject, page, false);
                header.name = "Display Header";
                ((RectTransform)header.transform).anchoredPosition = new Vector2(0f, -82f);
                header.GetComponent<TextMeshProUGUI>().text = "DISPLAY";
            }

            int count = SettingsManager.DisplayNames.Length;
            displaySliders = new Slider[count];
            displayValues = new TextMeshProUGUI[count];
            for (int i = 0; i < count; i++)
            {
                float y = -132f - i * 52f;
                TextMeshProUGUI label = CloneLabel(labelSource, page, SettingsManager.DisplayNames[i] + " Label", new Vector2(-400f, y), new Vector2(300f, 50f));
                label.text = SettingsManager.DisplayNames[i];

                GameObject go = Instantiate(masterSlider.gameObject, page, false);
                go.name = SettingsManager.DisplayNames[i] + " Slider";
                RectTransform rt = (RectTransform)go.transform;
                rt.anchoredPosition = new Vector2(40f, y);
                rt.sizeDelta = new Vector2(480f, 24f);
                Slider slider = go.GetComponent<Slider>();
                slider.onValueChanged.RemoveAllListeners();
                int index = i;
                slider.onValueChanged.AddListener(v =>
                {
                    if (refreshing || SettingsManager.Instance == null) return;
                    SettingsManager.Instance.SetDisplay(index, v);
                    ShowDisplay();
                });
                displaySliders[i] = slider;

                TextMeshProUGUI value = CloneLabel(labelSource, page, SettingsManager.DisplayNames[i] + " Value", new Vector2(400f, y), new Vector2(150f, 50f));
                value.alignment = TextAlignmentOptions.Right;
                displayValues[i] = value;
            }

            Button reset = CloneButton(applyButton, "RESET", page, "RESET Button");
            ((RectTransform)reset.transform).anchoredPosition = new Vector2(-180f, -420f);
            reset.onClick.AddListener(() => { if (SettingsManager.Instance != null) SettingsManager.Instance.ResetDisplay(); ShowDisplay(); });
            displayDone = CloneButton(applyButton, "DONE", page, "DONE Button");
            ((RectTransform)displayDone.transform).anchoredPosition = new Vector2(180f, -420f);
            displayDone.onClick.AddListener(() => CloseDisplay(true));

            displayPage.SetActive(false);
        }

        static Button CloneButton(Button source, string text, Transform parent, string name)
        {
            GameObject go = Instantiate(source.gameObject, parent, false);
            go.name = name;
            Button button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.interactable = true;
            CanvasGroup fade = go.GetComponent<CanvasGroup>();
            if (fade != null) fade.alpha = 1f;
            TextMeshProUGUI label = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = text;
            return button;
        }

        static TextMeshProUGUI CloneLabel(Transform source, Transform parent, string name, Vector2 position, Vector2 size)
        {
            GameObject go = Instantiate(source.gameObject, parent, false);
            go.name = name;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return go.GetComponent<TextMeshProUGUI>();
        }

        void OpenDisplay()
        {
            if (displayPage == null || DisplayOpen) return;
            hiddenForDisplay.Clear();
            foreach (Transform child in transform)
            {
                if (child.gameObject == displayPage || !child.gameObject.activeSelf) continue;
                hiddenForDisplay.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
            displayPage.SetActive(true);
            ShowDisplay();
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(displaySliders[0].gameObject);
        }

        /// <summary>Back from the display page to the settings ('select' puts the cursor on DISPLAY).</summary>
        public void CloseDisplay(bool select)
        {
            if (!DisplayOpen) return;
            displayPage.SetActive(false);
            foreach (GameObject go in hiddenForDisplay) if (go != null) go.SetActive(true);
            hiddenForDisplay.Clear();
            PlayerPrefs.Save();
            if (select && displayButton != null && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(displayButton.gameObject);
        }

        // Shows the display sliders and their values (without triggering the change events).
        void ShowDisplay()
        {
            SettingsManager settings = SettingsManager.Instance;
            if (settings == null || displaySliders == null) return;
            bool was = refreshing;
            refreshing = true;
            for (int i = 0; i < displaySliders.Length; i++)
            {
                float s = settings.GetDisplay(i);
                displaySliders[i].value = s;
                displayValues[i].text = SettingsManager.DisplayLabel(i, s);
            }
            refreshing = was;
        }

        // A soft chime at the new effects level while the slider moves (not on every step).
        void Chime()
        {
            if (Time.unscaledTime < nextChime || AudioManager.Instance == null) return;
            nextChime = Time.unscaledTime + 0.18f;
            AudioManager.Instance.Play("orb", 1f);
        }

        void Bind(Toggle toggle, System.Action<bool> set)
        {
            if (toggle != null) toggle.onValueChanged.AddListener(v =>
            {
                if (refreshing) return;
                set(v); Refresh();
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(v ? AudioManager.Ui.ToggleOn : AudioManager.Ui.ToggleOff);
            });
        }

        void Bind(TMP_Dropdown dropdown, List<string> options, System.Action<int> set)
        {
            if (dropdown == null) return;
            if (options != null) { dropdown.ClearOptions(); dropdown.AddOptions(options); }
            dropdown.onValueChanged.AddListener(i => { if (!refreshing) { set(i); Refresh(); } });
        }

        // Live updates: the auto-detect status, a window resize, the fullscreen switch.
        void OnEnable()
        {
            if (DisplayManager.Instance != null) DisplayManager.Instance.Changed += OnDisplayChanged;
        }

        void OnDisable()
        {
            if (DisplayManager.Instance != null) DisplayManager.Instance.Changed -= OnDisplayChanged;
        }

        void Update()
        {
            AudioManager.SettingsOpen = screenGroup != null && screenGroup.interactable;
            if (DisplayOpen && !AudioManager.SettingsOpen) CloseDisplay(false);   // the screen was closed underneath it
            // (Fades the "Settings applied" note out.)
            if (appliedMessageUntil > 0f && Time.unscaledTime > appliedMessageUntil) { appliedMessageUntil = 0f; Refresh(); }
        }

        void OnDisplayChanged()
        {
            // Something changed the real settings (auto-detect, the automatic resolution
            // drop): follow them, unless the player is in the middle of editing.
            DisplayManager display = DisplayManager.Instance;
            // (Alt+Enter or the Mac's green button: not an edit of the player's on this screen.)
            bool full = SettingsManager.Instance != null && SettingsManager.Instance.Fullscreen;
            if (full != seenFullscreen) { seenFullscreen = full; pending.fullscreen = full; }
            if (!Dirty || (display != null && display.Detecting)) pending = Saved();
            Refresh();
        }

        /// <summary>Called when the screen opens: shows the saved settings, nothing pending.</summary>
        public void Open()
        {
            CloseDisplay(false);
            pending = Saved();
            seenFullscreen = pending.fullscreen;
            hasCustom = SettingsManager.LoadCustomMix(out customMix);
            appliedMessageUntil = 0f;
            Refresh();
        }

        // The choices in order: the presets, then CUSTOM.
        static int CustomChoice { get { return QualitySettings.names.Length; } }
        static string ChoiceName(int choice) { return choice >= CustomChoice ? "Custom" : QualitySettings.names[Mathf.Max(0, choice)]; }
        /// <summary>The preset the pending options make up, or CUSTOM.</summary>
        int Choice { get { return pending.gfx.Custom ? CustomChoice : pending.gfx.quality; } }

        // The desktop's < > buttons (CUSTOM is in the round once there is a mix to go back to).
        void ChangeQuality(int direction)
        {
            int count = CustomChoice + (hasCustom ? 1 : 0);
            PickQuality((Choice + direction + count) % count);
        }

        void PickQuality(int choice)
        {
            if (choice < CustomChoice) pending.gfx = SettingsManager.Preset(choice);
            else
            {
                if (hasCustom) pending.gfx = customMix;
                // On a phone the options are further down the list: go to them.
                if (phoneScroll != null) { StopAllCoroutines(); StartCoroutine(ScrollTo(advancedY)); }
            }
            Refresh();
        }

        System.Collections.IEnumerator ScrollTo(float y)
        {
            RectTransform content = phoneScroll.content;
            phoneScroll.StopMovement();
            float from = content.anchoredPosition.y;
            float to = Mathf.Clamp(y, 0f, Mathf.Max(0f, content.sizeDelta.y - phoneScroll.viewport.sizeDelta.y));
            // (A finger on the list takes over.)
            for (float t = 0f; t < 1f && !(UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.isPressed);)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.35f);
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
        }

        static Values Saved()
        {
            Values v = new Values();
            SettingsManager s = SettingsManager.Instance;
            if (s != null)
            {
                v.gfx = s.CurrentMix; v.fullscreen = s.Fullscreen; v.showFps = s.ShowFps;
                v.intro = s.PlayIntro; v.batterySaver = s.BatterySaver; v.menuFps = s.MenuLowFps;
                v.autoAccel = s.AutoAccelerate; v.arrows = s.TouchArrows; v.vibration = s.Vibration; v.look = s.LookAround;
            }
            DisplayManager d = DisplayManager.Instance;
            if (d != null) v.display = d.DisplayIndex;
            return v;
        }

        /// <summary>Hands the pending changes to the managers (only what changed).</summary>
        public void Apply()
        {
            SettingsManager s = SettingsManager.Instance;
            DisplayManager d = DisplayManager.Instance;
            if (s == null) return;
            Values want = pending;
            Values now = Saved();
            if (hasCustom) SettingsManager.SaveCustomMix(customMix);
            if (!want.gfx.Same(now.gfx)) s.ApplyMix(want.gfx);
            if (want.menuFps != now.menuFps) s.SetMenuLowFps(want.menuFps);
            if (want.batterySaver != now.batterySaver) s.SetBatterySaver(want.batterySaver);
            if (want.showFps != now.showFps) s.SetShowFps(want.showFps);
            if (want.intro != now.intro) s.SetPlayIntro(want.intro);
            if (want.autoAccel != now.autoAccel) s.SetAutoAccelerate(want.autoAccel);
            if (want.arrows != now.arrows) s.SetTouchArrows(want.arrows);
            if (want.vibration != now.vibration) s.SetVibration(want.vibration);
            if (want.look != now.look) s.SetLookAround(want.look);
            if (d != null && want.display != now.display) d.SetDisplayResolution(want.display);
            if (want.fullscreen != now.fullscreen) s.SetFullscreen(want.fullscreen);   // last: it changes the window
            PlayerPrefs.Save();
            pending = Saved();
            appliedMessageUntil = Time.unscaledTime + 2.5f;
            Refresh();
        }

        static void Show(TMP_Dropdown dropdown, int value, bool interactable = true)
        {
            if (dropdown == null) return;
            dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, dropdown.options.Count - 1));
            dropdown.RefreshShownValue();
            dropdown.interactable = interactable;
        }

        static void Show(Toggle toggle, bool value)
        {
            if (toggle != null) toggle.SetIsOnWithoutNotify(value);
        }

        // Shows the pending values (without triggering the change events).
        public void Refresh()
        {
            SettingsManager settings = SettingsManager.Instance;
            if (settings == null) return;

            DisplayManager display = DisplayManager.Instance;
            bool free = display == null || !display.Detecting;
            bool custom = pending.gfx.Custom;
            if (custom && free) { customMix = pending.gfx; hasCustom = true; }   // (auto-detect's tries don't count)

            refreshing = true;
            masterSlider.value = settings.MasterVolume;
            musicSlider.value = settings.MusicVolume;
            sfxSlider.value = settings.SfxVolume;
            qualityText.text = ChoiceName(Choice).ToUpper();
            Show(fullscreenToggle, pending.fullscreen);
            Show(fpsToggle, pending.showFps);
            Show(introToggle, pending.intro);
            Show(batterySaverToggle, pending.batterySaver);
            Show(menuFpsToggle, pending.menuFps);
            Show(adaptiveToggle, pending.gfx.adaptive);
            Show(autoAccelToggle, pending.autoAccel);
            Show(touchArrowsToggle, pending.arrows);
            Show(vibrationToggle, pending.vibration);
            Show(lookToggle, pending.look);
            ShowDisplay();

            Show(antiAliasingDropdown, pending.gfx.antiAliasing, free);
            Show(shadowsDropdown, pending.gfx.shadows, free);
            Show(reflectionsDropdown, pending.gfx.reflections, free);
            Show(colorDepthDropdown, pending.gfx.colorDepth, free);
            Show(frameRateDropdown, pending.gfx.frameRate, free);
            qualityLeft.interactable = qualityRight.interactable = free;
            ShowQualityButtons(free);
            if (display != null && resolutionDropdown != null)
            {
                // Rebuild the list only when it changed (a different display).
                bool same = resolutionDropdown.options.Count == display.DisplayOptions.Count;
                for (int i = 0; same && i < display.DisplayOptions.Count; i++)
                    same = resolutionDropdown.options[i].text == display.DisplayOptionLabel(i);
                if (!same)
                {
                    resolutionDropdown.ClearOptions();
                    var labels = new List<string>();
                    for (int i = 0; i < display.DisplayOptions.Count; i++) labels.Add(display.DisplayOptionLabel(i));
                    resolutionDropdown.AddOptions(labels);
                }
                Show(resolutionDropdown, pending.display, free);
                Show(renderDropdown, pending.gfx.render, free);
                if (resolutionDetail != null) resolutionDetail.text = (custom && free && string.IsNullOrEmpty(display.Status) ? "Custom, based on " + ChoiceName(pending.gfx.quality) + "   \u2022   " : "") + display.DetailLabel();
                if (autoDetectButton != null) autoDetectButton.interactable = free;
            }

            bool dirty = Dirty;
            if (applyButton != null)
            {
                applyButton.interactable = dirty && free;
                // Fade the whole button (text too) while there is nothing to apply.
                CanvasGroup fade = applyButton.GetComponent<CanvasGroup>();
                if (fade == null) fade = applyButton.gameObject.AddComponent<CanvasGroup>();
                fade.alpha = applyButton.interactable ? 1f : 0.35f;
            }
            if (applyStatus != null)
            {
                if (dirty) { applyStatus.text = "You have changes: press APPLY to use them (BACK discards them)"; applyStatus.color = new Color(1f, 0.82f, 0.5f); }
                else if (appliedMessageUntil > 0f) { applyStatus.text = "Settings applied"; applyStatus.color = new Color(0.55f, 0.92f, 1f); }
                else applyStatus.text = "";
            }
            refreshing = false;
        }
    }
}
