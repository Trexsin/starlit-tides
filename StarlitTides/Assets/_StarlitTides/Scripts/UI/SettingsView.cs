// SettingsView: connects the Settings screen's sliders, toggles, dropdowns and
// buttons to the SettingsManager / DisplayManager, and shows the current values.
//
// Two columns: General (volumes, fullscreen, FPS counter, intro, battery saver,
// 30 fps in menus, automatic resolution drop, auto-accelerate) and Graphics (quality preset,
// display resolution, 3D resolution, anti-aliasing, shadows, reflections, colour
// depth, frame rate, auto-detect).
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
        [Tooltip("Applies the pending changes.")]
        public Button applyButton;
        [Tooltip("'Unapplied changes' / 'Settings applied'.")]
        public TextMeshProUGUI applyStatus;

        /// <summary>Everything the screen can change (except the volumes, which are live).</summary>
        struct Values
        {
            public int quality, antiAliasing, shadows, reflections, colorDepth, frameRate, display, render;
            public bool fullscreen, showFps, intro, batterySaver, menuFps, adaptive, autoAccel;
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
            BuildDisplayPage();
            qualityLeft.onClick.AddListener(() => ChangeQuality(-1));
            qualityRight.onClick.AddListener(() => ChangeQuality(1));
            Bind(fullscreenToggle, v => pending.fullscreen = v);
            Bind(fpsToggle, v => pending.showFps = v);
            Bind(introToggle, v => pending.intro = v);
            Bind(batterySaverToggle, v => pending.batterySaver = v);
            Bind(menuFpsToggle, v => pending.menuFps = v);
            Bind(adaptiveToggle, v => pending.adaptive = v);
            Bind(autoAccelToggle, v => pending.autoAccel = v);

            Bind(resolutionDropdown, null, i => pending.display = i);
            var percents = new List<string>();
            for (int i = 0; i < DisplayManager.RenderFractions.Length; i++) percents.Add(DisplayManager.RenderOptionLabel(i));
            Bind(renderDropdown, percents, i => pending.render = i);
            Bind(antiAliasingDropdown, new List<string>(SettingsManager.AntiAliasingNames), i => pending.antiAliasing = i);
            Bind(shadowsDropdown, new List<string>(SettingsManager.ShadowNames), i => pending.shadows = i);
            Bind(reflectionsDropdown, new List<string>(SettingsManager.ReflectionNames), i => pending.reflections = i);
            Bind(colorDepthDropdown, new List<string>(SettingsManager.ColorDepthNames), i => pending.colorDepth = i);
            Bind(frameRateDropdown, new List<string>(SettingsManager.FrameRateNames), i => pending.frameRate = i);
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
            if (autoDetectButton != null) autoDetectButton.onClick.AddListener(() =>
            {
                // Auto-detect measures and saves real settings: drop the pending edits first.
                if (DisplayManager.Instance == null) return;
                pending = Saved();
                DisplayManager.Instance.AutoDetect();
                Refresh();
            });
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
            AudioManager.Instance.Play("orb", 0.3f);
        }

        void Bind(Toggle toggle, System.Action<bool> set)
        {
            if (toggle != null) toggle.onValueChanged.AddListener(v => { if (!refreshing) { set(v); Refresh(); } });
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
            if (!Dirty || (display != null && display.Detecting)) pending = Saved();
            Refresh();
        }

        /// <summary>Called when the screen opens: shows the saved settings, nothing pending.</summary>
        public void Open()
        {
            CloseDisplay(false);
            pending = Saved();
            appliedMessageUntil = 0f;
            Refresh();
        }

        // The quality preset brings its own shadows and reflections (changeable afterwards).
        void ChangeQuality(int direction)
        {
            int count = QualitySettings.names.Length;
            pending.quality = (pending.quality + direction + count) % count;
            pending.shadows = SettingsManager.PresetShadows(pending.quality);
            pending.reflections = SettingsManager.PresetReflections(pending.quality);
            Refresh();
        }

        static Values Saved()
        {
            Values v = new Values();
            SettingsManager s = SettingsManager.Instance;
            if (s != null)
            {
                v.quality = s.QualityLevel; v.antiAliasing = s.AntiAliasing; v.shadows = s.Shadows; v.reflections = s.Reflections;
                v.colorDepth = s.ColorDepth; v.frameRate = s.FrameRate; v.fullscreen = s.Fullscreen; v.showFps = s.ShowFps;
                v.intro = s.PlayIntro; v.batterySaver = s.BatterySaver; v.menuFps = s.MenuLowFps; v.adaptive = s.AdaptiveResolution;
                v.autoAccel = s.AutoAccelerate;
            }
            DisplayManager d = DisplayManager.Instance;
            if (d != null) { v.display = d.DisplayIndex; v.render = d.RenderIndex; }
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
            // The preset first: it resets shadows and reflections, which are set after it.
            if (want.quality != now.quality) s.SetQuality(want.quality);
            if (want.shadows != s.Shadows) s.SetShadows(want.shadows);
            if (want.reflections != s.Reflections) s.SetReflections(want.reflections);
            if (want.antiAliasing != now.antiAliasing) s.SetAntiAliasing(want.antiAliasing);
            if (want.colorDepth != now.colorDepth) s.SetColorDepth(want.colorDepth);
            if (want.frameRate != now.frameRate) s.SetFrameRate(want.frameRate);
            if (want.menuFps != now.menuFps) s.SetMenuLowFps(want.menuFps);
            if (want.batterySaver != now.batterySaver) s.SetBatterySaver(want.batterySaver);
            if (want.adaptive != now.adaptive) s.SetAdaptiveResolution(want.adaptive);
            if (want.showFps != now.showFps) s.SetShowFps(want.showFps);
            if (want.intro != now.intro) s.SetPlayIntro(want.intro);
            if (want.autoAccel != now.autoAccel) s.SetAutoAccelerate(want.autoAccel);
            if (d != null && want.display != now.display) d.SetDisplayResolution(want.display);
            if (d != null && want.render != now.render) d.SetRenderResolution(want.render);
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

            refreshing = true;
            masterSlider.value = settings.MasterVolume;
            musicSlider.value = settings.MusicVolume;
            sfxSlider.value = settings.SfxVolume;
            qualityText.text = QualitySettings.names[Mathf.Clamp(pending.quality, 0, QualitySettings.names.Length - 1)].ToUpper();
            Show(fullscreenToggle, pending.fullscreen);
            Show(fpsToggle, pending.showFps);
            Show(introToggle, pending.intro);
            Show(batterySaverToggle, pending.batterySaver);
            Show(menuFpsToggle, pending.menuFps);
            Show(adaptiveToggle, pending.adaptive);
            Show(autoAccelToggle, pending.autoAccel);
            ShowDisplay();

            DisplayManager display = DisplayManager.Instance;
            bool free = display == null || !display.Detecting;
            Show(antiAliasingDropdown, pending.antiAliasing, free);
            Show(shadowsDropdown, pending.shadows, free);
            Show(reflectionsDropdown, pending.reflections, free);
            Show(colorDepthDropdown, pending.colorDepth, free);
            Show(frameRateDropdown, pending.frameRate, free);
            qualityLeft.interactable = qualityRight.interactable = free;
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
                Show(renderDropdown, pending.render, free);
                if (resolutionDetail != null) resolutionDetail.text = display.DetailLabel();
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
