// SettingsManager: loads, saves and applies the player's settings.
//
// Everything is kept in PlayerPrefs so it's remembered between sessions:
//   volumes (master, music, effects), quality level (Low / Medium / High),
//   fullscreen, FPS counter, whether the intro cinematic plays, and auto-accelerate.
// The volume settings are slider positions; Gain() turns them into loudness on an
// audio taper, so every part of a slider is heard (a linear slider barely changes
// until its last quarter). Effects also sets the ambience (sea, wind, boat).
// Quality also changes a few scene settings that URP's quality levels can't
// (grass distance, rain amount, ocean shader detail, bloom, god rays).
// Screen mode and the two resolutions live in DisplayManager (same object).
// Display: brightness, gamma, contrast, saturation and glow (bloom strength).
// Each is a slider with 0.5 as the picture the game was made with; they change
// straight away (like the volumes). The first four are applied to the finished
// picture by the sharpening pass (StarlitSharpen.shader), glow scales the night
// volume's bloom.
//
// Every graphics and power choice is exposed on the Settings screen:
//   anti-aliasing, shadows, reflections, colour depth, frame rate, the battery
//   saver, 30 fps in menus and the automatic resolution drop. The defaults are the
//   balanced values; changing the quality preset resets shadows and reflections
//   to that preset's own values, which can then be changed one by one.

using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StarlitTides
{
    [DefaultExecutionOrder(-60)]
    public class SettingsManager : MonoBehaviour
    {
        public static SettingsManager Instance { get; private set; }

        public float MasterVolume { get; private set; }
        public float MusicVolume { get; private set; }
        public float SfxVolume { get; private set; }
        public int QualityLevel { get; private set; }
        public bool Fullscreen { get; private set; }
        public bool ShowFps { get; private set; }
        public bool PlayIntro { get; private set; }
        /// <summary>The boat keeps the throttle open without holding forward (back still slows). Off by default.</summary>
        public bool AutoAccelerate { get; private set; }
        /// <summary>Phones: arrow buttons instead of drag steering (TouchControls). Off by default.</summary>
        public bool TouchArrows { get; private set; }
        /// <summary>Phones: short vibrations on dash, hits and card picks (Haptics). On by default.</summary>
        public bool Vibration { get; private set; }
        /// <summary>Turn the view round the ship with the mouse, touchpad or a swipe (OrbitCamera). On by default.</summary>
        public bool LookAround { get; private set; } = true;

        // The mix the game was tuned at, reached with the music and effects sliders at DefaultLevel.
        const float MusicMix = 0.55f, SfxMix = 0.8f, AmbienceMix = 0.6f;
        public const float DefaultLevel = 0.75f, DefaultMaster = 0.95f;

        /// <summary>Slider position (0..1) to loudness: a squared audio taper, about -12 dB at half.</summary>
        // ---- Display ----
        public static readonly string[] DisplayNames = { "Brightness", "Gamma", "Contrast", "Saturation", "Glow" };
        public const int DisplayBrightness = 0, DisplayGamma = 1, DisplayContrast = 2, DisplaySaturation = 3, DisplayGlow = 4;
        public const float DisplayNeutral = 0.5f;
        static readonly string[] DisplayKeys = { "ST_Brightness", "ST_Gamma", "ST_Contrast", "ST_Saturation", "ST_Glow" };
        readonly float[] display = { DisplayNeutral, DisplayNeutral, DisplayNeutral, DisplayNeutral, DisplayNeutral };
        static readonly int DisplayId = Shader.PropertyToID("_StarlitDisplay");
        static readonly int DisplayOnId = Shader.PropertyToID("_StarlitDisplayOn");

        /// <summary>Slider position (0..1) of display setting i.</summary>
        public float GetDisplay(int i) { return display[i]; }

        static float Around(float s, float low, float high)
        {
            s = Mathf.Clamp01(s);
            return s < 0.5f ? Mathf.Lerp(low, 1f, s * 2f) : Mathf.Lerp(1f, high, (s - 0.5f) * 2f);
        }

        /// <summary>What slider position s means for display setting i: brightness -1..1, the others multipliers (1 = as made).</summary>
        public static float DisplayValue(int i, float s)
        {
            switch (i)
            {
                case DisplayBrightness: return (Mathf.Clamp01(s) - 0.5f) * 2f;
                case DisplayGamma: return Around(s, 0.6f, 1.6f);
                case DisplayContrast: return Around(s, 0.6f, 1.5f);
                default: return Around(s, 0f, 1.8f);   // saturation, glow
            }
        }

        /// <summary>The value shown beside display setting i's slider.</summary>
        public static string DisplayLabel(int i, float s)
        {
            float v = DisplayValue(i, s);
            if (i == DisplayBrightness) { int p = Mathf.RoundToInt(v * 100f); return p > 0 ? "+" + p : p.ToString(); }
            if (i == DisplayGamma) return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            return Mathf.RoundToInt(v * 100f) + "%";
        }

        public void SetDisplay(int i, float value)
        {
            display[i] = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(DisplayKeys[i], display[i]);
            ApplyDisplay();
        }

        public void ResetDisplay()
        {
            for (int i = 0; i < display.Length; i++) { display[i] = DisplayNeutral; PlayerPrefs.SetFloat(DisplayKeys[i], DisplayNeutral); }
            PlayerPrefs.Save();
            ApplyDisplay();
        }

        void ApplyDisplay()
        {
            float lift = DisplayValue(DisplayBrightness, display[0]) * 0.15f;
            float gamma = DisplayValue(DisplayGamma, display[1]);
            float contrast = DisplayValue(DisplayContrast, display[2]);
            float saturation = DisplayValue(DisplaySaturation, display[3]);
            Shader.SetGlobalVector(DisplayId, new Vector4(lift, 1f / gamma, contrast, saturation));
            bool on = Mathf.Abs(lift) > 1e-4f || Mathf.Abs(gamma - 1f) > 1e-4f || Mathf.Abs(contrast - 1f) > 1e-4f || Mathf.Abs(saturation - 1f) > 1e-4f;
            Shader.SetGlobalFloat(DisplayOnId, on ? 1f : 0f);
            ApplyGlow();
        }

        float baseBloom = -1f;

        void ApplyGlow()
        {
            UnityEngine.Rendering.Volume v = NightVolume();
            if (v == null || v.sharedProfile == null) return;
            if (v.profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom))
            {
                if (baseBloom < 0f) baseBloom = bloom.intensity.value;
                bloom.intensity.Override(baseBloom * DisplayValue(DisplayGlow, display[DisplayGlow]));
            }
        }

        public static float Gain(float slider) { slider = Mathf.Clamp01(slider); return slider * slider; }
        static float Relative(float slider) { return Gain(slider) / Gain(DefaultLevel); }

        // ---- Graphics and power options ----
        public static readonly string[] AntiAliasingNames = { "Off", "SMAA", "MSAA 2x", "MSAA 4x" };
        public static readonly string[] ShadowNames = { "Off", "Low", "Medium", "High", "Ultra" };
        public static readonly string[] ReflectionNames = { "Low", "High", "Ultra" };
        public static readonly string[] ColorDepthNames = { "Standard", "High (less banding)" };
        // The choices stop at the display's refresh rate: faster frames are never
        // seen (they only tear) but keep the GPU at full power. Any higher saved
        // value loads as Match display.
        public static readonly string[] FrameRateNames = { "30 fps", "60 fps", "Match display" };
        public const int FrameRate30 = 0, FrameRate60 = 1, FrameRateMatch = 2;

        /// <summary>0 Off, 1 SMAA, 2 MSAA 2x, 3 MSAA 4x.</summary>
        public int AntiAliasing { get; private set; }
        /// <summary>0 Off, 1 Low, 2 Medium, 3 High, 4 Ultra.</summary>
        public int Shadows { get; private set; }
        /// <summary>0 Low (128 px), 1 High (256 px), 2 Ultra (512 px) sea reflections.</summary>
        public int Reflections { get; private set; }
        /// <summary>0 Standard (32-bit HDR), 1 High (64-bit HDR).</summary>
        public int ColorDepth { get; private set; }
        /// <summary>FrameRate30 / FrameRate60 / FrameRateMatch.</summary>
        public int FrameRate { get; private set; }
        /// <summary>Menus, pause and game over at 30 fps.</summary>
        public bool MenuLowFps { get; private set; }
        /// <summary>While unplugged: 30 fps and fewer effects (never a lower resolution). Off by default.</summary>
        public bool BatterySaver { get; private set; }
        /// <summary>Lower the 3D resolution by itself if the frame rate keeps dropping.</summary>
        public bool AdaptiveResolution { get; private set; }

        // ---- Graphics presets ----
        // LOW / MEDIUM / HIGH set every graphics option at once; HIGH is the best of each. Change one
        // option by itself and the mix no longer matches its preset: that is CUSTOM (never stored as
        // such, only worked out, so it can't disagree with the options).

        /// <summary>Every graphics option a preset sets, and the quality level under them (sea detail, bloom, god rays, grass).</summary>
        public struct GraphicsMix
        {
            /// <summary>render is an index into DisplayManager.RenderFractions; the others are the lists above.</summary>
            public int quality, render, antiAliasing, shadows, reflections, colorDepth, frameRate;
            /// <summary>The 3D resolution may drop by itself in heavy moments.</summary>
            public bool adaptive;

            public bool Same(GraphicsMix o)
            {
                return quality == o.quality && render == o.render && antiAliasing == o.antiAliasing && shadows == o.shadows
                    && reflections == o.reflections && colorDepth == o.colorDepth && frameRate == o.frameRate && adaptive == o.adaptive;
            }
            /// <summary>True when this isn't exactly its quality level's preset.</summary>
            public bool Custom { get { return !Same(Preset(quality)); } }
        }

        /// <summary>
        /// What a preset sets. High is the most every option offers, on phones too; the automatic 3D
        /// resolution stays on in all of them, so the frame rate holds without touching the effects.
        /// </summary>
        public static GraphicsMix Preset(int level)
        {
            int top = QualitySettings.names.Length - 1;
            level = Mathf.Clamp(level, 0, top);
            GraphicsMix m = new GraphicsMix { quality = level, frameRate = FrameRateMatch, adaptive = true };
            if (level == top)
            {
                m.render = 0;   // 100%
                m.antiAliasing = AntiAliasingNames.Length - 1;
                m.shadows = ShadowNames.Length - 1;
                m.reflections = ReflectionNames.Length - 1;
                m.colorDepth = ColorDepthNames.Length - 1;
            }
            else if (PhoneProfile.Active)
            {
                m.render = level >= 1 ? 4 : 5;   // 60% / 50%
                m.antiAliasing = 1;
                m.shadows = level >= 1 ? 1 : 0;
            }
            else
            {
                m.render = level >= 1 ? 0 : 2;   // 100% / 80%
                m.antiAliasing = 1;
                m.shadows = level + 1;
                m.reflections = level >= 1 ? 1 : 0;
            }
            return m;
        }

        /// <summary>The graphics options in use.</summary>
        public GraphicsMix CurrentMix
        {
            get
            {
                return new GraphicsMix
                {
                    quality = QualityLevel, render = DisplayManager.Instance != null ? DisplayManager.Instance.RenderIndex : 0,
                    antiAliasing = AntiAliasing, shadows = Shadows, reflections = Reflections, colorDepth = ColorDepth,
                    frameRate = FrameRate, adaptive = AdaptiveResolution
                };
            }
        }

        /// <summary>The saved quality level (the best on a computer, the phone's tier on a phone, until one is chosen).</summary>
        public static int SavedQuality
        {
            get
            {
                int top = Mathf.Max(0, QualitySettings.names.Length - 1);
                return Mathf.Clamp(PlayerPrefs.GetInt("ST_Quality", PhoneProfile.Active ? PhoneProfile.Quality : top), 0, top);
            }
        }

        const string CustomKey = "ST_CustomMix";

        /// <summary>Remembers the player's own mix, so CUSTOM brings it back after trying a preset.</summary>
        public static void SaveCustomMix(GraphicsMix mix) { PlayerPrefs.SetString(CustomKey, JsonUtility.ToJson(new SavedMix(mix))); }

        /// <summary>The player's last own mix. False when there is none yet.</summary>
        public static bool LoadCustomMix(out GraphicsMix mix)
        {
            mix = new GraphicsMix();
            string json = PlayerPrefs.GetString(CustomKey, "");
            if (json.Length == 0) return false;
            try { mix = JsonUtility.FromJson<SavedMix>(json).ToMix(); }
            catch (System.ArgumentException) { return false; }
            return mix.Custom;
        }

        [System.Serializable]
        class SavedMix
        {
            public int quality, render, antiAliasing, shadows, reflections, colorDepth, frameRate;
            public bool adaptive;
            public SavedMix() { }
            public SavedMix(GraphicsMix m)
            {
                quality = m.quality; render = m.render; antiAliasing = m.antiAliasing; shadows = m.shadows;
                reflections = m.reflections; colorDepth = m.colorDepth; frameRate = m.frameRate; adaptive = m.adaptive;
            }
            public GraphicsMix ToMix()
            {
                return Clamped(new GraphicsMix
                {
                    quality = quality, render = render, antiAliasing = antiAliasing, shadows = shadows,
                    reflections = reflections, colorDepth = colorDepth, frameRate = frameRate, adaptive = adaptive
                });
            }
        }

        static GraphicsMix Clamped(GraphicsMix m)
        {
            m.quality = Mathf.Clamp(m.quality, 0, QualitySettings.names.Length - 1);
            m.render = Mathf.Clamp(m.render, 0, DisplayManager.RenderFractions.Length - 1);
            m.antiAliasing = Mathf.Clamp(m.antiAliasing, 0, AntiAliasingNames.Length - 1);
            m.shadows = Mathf.Clamp(m.shadows, 0, ShadowNames.Length - 1);
            m.reflections = Mathf.Clamp(m.reflections, 0, ReflectionNames.Length - 1);
            m.colorDepth = Mathf.Clamp(m.colorDepth, 0, ColorDepthNames.Length - 1);
            m.frameRate = Mathf.Clamp(m.frameRate, 0, FrameRateNames.Length - 1);
            return m;
        }

        public string QualityName { get { return QualitySettings.names[QualityLevel]; } }
        /// <summary>The sharpening strength for the quality level; DisplayManager adds more when upscaling.</summary>
        public float BaseSharpness { get; private set; }

        void Awake()
        {
            Instance = this;
            // Resolution / screen mode (added after the UI was built, so add it if missing).
            if (GetComponent<DisplayManager>() == null) gameObject.AddComponent<DisplayManager>();
            // Volumes were saved as plain gains before the audio taper: keep the same loudness.
            if (PlayerPrefs.GetInt("ST_AudioVersion", 1) < 2)
            {
                if (PlayerPrefs.HasKey("ST_MasterVolume"))
                    PlayerPrefs.SetFloat("ST_MasterVolume", Mathf.Sqrt(Mathf.Clamp01(PlayerPrefs.GetFloat("ST_MasterVolume"))));
                if (PlayerPrefs.HasKey("ST_MusicVolume"))
                    PlayerPrefs.SetFloat("ST_MusicVolume", Mathf.Clamp01(DefaultLevel * Mathf.Sqrt(Mathf.Max(0f, PlayerPrefs.GetFloat("ST_MusicVolume")) / MusicMix)));
                if (PlayerPrefs.HasKey("ST_SfxVolume"))
                    PlayerPrefs.SetFloat("ST_SfxVolume", Mathf.Clamp01(DefaultLevel * Mathf.Sqrt(Mathf.Max(0f, PlayerPrefs.GetFloat("ST_SfxVolume")) / SfxMix)));
                PlayerPrefs.SetInt("ST_AudioVersion", 2);
            }
            MasterVolume = PlayerPrefs.GetFloat("ST_MasterVolume", DefaultMaster);
            MusicVolume = PlayerPrefs.GetFloat("ST_MusicVolume", DefaultLevel);
            SfxVolume = PlayerPrefs.GetFloat("ST_SfxVolume", DefaultLevel);
            // Phones sail on their own by default: the thumb steers, it doesn't also hold "forward".
            AutoAccelerate = PlayerPrefs.GetInt("ST_AutoAccelerate", Application.isMobilePlatform ? 1 : 0) == 1;
            TouchArrows = PlayerPrefs.GetInt("ST_TouchArrows", 0) == 1;
            Vibration = PlayerPrefs.GetInt("ST_Vibration", 1) == 1;
            LookAround = PlayerPrefs.GetInt("ST_LookAround", 1) == 1;
            for (int i = 0; i < display.Length; i++) display[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(DisplayKeys[i], DisplayNeutral));
            // Settings v2 (the sharper renderer): start everyone on High once.
            if (PlayerPrefs.GetInt("ST_SettingsVersion", 1) < 2)
            {
                PlayerPrefs.DeleteKey("ST_Quality");
                PlayerPrefs.SetInt("ST_SettingsVersion", 2);
            }
            // Phones and tablets start lower (they heat up and throttle long before a laptop does),
            // by how capable the phone is (PhoneProfile).
            bool mobile = PhoneProfile.Active;
            QualityLevel = SavedQuality;
            Fullscreen = PlayerPrefs.GetInt("ST_Fullscreen", 1) == 1;
            ShowFps = PlayerPrefs.GetInt("ST_ShowFps", 0) == 1;
            PlayIntro = PlayerPrefs.GetInt("ST_PlayIntro", 1) == 1;
            // Whatever the player hasn't set comes from the quality level's preset.
            GraphicsMix preset = Preset(QualityLevel);
            AntiAliasing = Mathf.Clamp(PlayerPrefs.GetInt("ST_AntiAliasing", preset.antiAliasing), 0, AntiAliasingNames.Length - 1);
            Shadows = Mathf.Clamp(PlayerPrefs.GetInt("ST_Shadows", preset.shadows), 0, ShadowNames.Length - 1);
            Reflections = Mathf.Clamp(PlayerPrefs.GetInt("ST_Reflections", preset.reflections), 0, ReflectionNames.Length - 1);
            ColorDepth = Mathf.Clamp(PlayerPrefs.GetInt("ST_ColorDepth", preset.colorDepth), 0, ColorDepthNames.Length - 1);
            FrameRate = Mathf.Clamp(PlayerPrefs.GetInt("ST_FrameRate", preset.frameRate), 0, FrameRateNames.Length - 1);
            MenuLowFps = PlayerPrefs.GetInt("ST_MenuLowFps", mobile ? 0 : 1) == 1;   // phones: 60 everywhere
            BatterySaver = PlayerPrefs.GetInt("ST_BatterySaver", 0) == 1;   // off unless the player turns it on
            AdaptiveResolution = PlayerPrefs.GetInt("ST_AdaptiveResolution", 1) == 1;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Application.isEditor) RestoreAssets();
        }

        void Start()
        {
            ApplyAll();
        }

        public void ApplyAll()
        {
            AudioListener.volume = Gain(MasterVolume);
            ApplyAudio();
            ApplyQuality();
            ApplyDisplay();
            // (Fullscreen and the native size are applied by DisplayManager.Start.)
        }

        void ApplyAudio()
        {
            AudioManager audio = AudioManager.Instance;
            if (audio == null) return;
            audio.musicVolume = Mathf.Min(1f, MusicMix * Relative(MusicVolume));
            audio.sfxVolume = SfxMix * Relative(SfxVolume);
            audio.ambienceVolume = Mathf.Min(1f, AmbienceMix * Relative(SfxVolume));
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = value;
            AudioListener.volume = Gain(value);
            PlayerPrefs.SetFloat("ST_MasterVolume", value);
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = value;
            PlayerPrefs.SetFloat("ST_MusicVolume", value);
            ApplyAudio();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = value;
            PlayerPrefs.SetFloat("ST_SfxVolume", value);
            ApplyAudio();
        }

        /// <summary>Switches to a preset: every graphics option at once.</summary>
        public void SetQuality(int level) { ApplyMix(Preset(level)); }

        /// <summary>Sets every graphics option together (a preset, or the player's own mix).</summary>
        public void ApplyMix(GraphicsMix mix)
        {
            mix = Clamped(mix);
            bool resize = mix.quality != QualityLevel || mix.render != CurrentMix.render;
            QualityLevel = mix.quality;
            AntiAliasing = mix.antiAliasing;
            Shadows = mix.shadows;
            Reflections = mix.reflections;
            ColorDepth = mix.colorDepth;
            FrameRate = mix.frameRate;
            AdaptiveResolution = mix.adaptive;
            PlayerPrefs.SetInt("ST_Quality", QualityLevel);
            PlayerPrefs.SetInt("ST_AntiAliasing", AntiAliasing);
            PlayerPrefs.SetInt("ST_Shadows", Shadows);
            PlayerPrefs.SetInt("ST_Reflections", Reflections);
            PlayerPrefs.SetInt("ST_ColorDepth", ColorDepth);
            PlayerPrefs.SetInt("ST_FrameRate", FrameRate);
            PlayerPrefs.SetInt("ST_AdaptiveResolution", AdaptiveResolution ? 1 : 0);
            ApplyQuality();   // (also the frame rate, and saves)
            DisplayManager display = DisplayManager.Instance;
            if (display == null) return;
            if (resize) display.SetRenderResolution(mix.render);
            display.ClearStatus();   // "Auto-picked ..." no longer holds
        }

        public void SetMenuLowFps(bool value)
        {
            MenuLowFps = value;
            PlayerPrefs.SetInt("ST_MenuLowFps", value ? 1 : 0);
            PlayerPrefs.Save();
            PowerManager.Reapply();
        }

        public void SetBatterySaver(bool value)
        {
            BatterySaver = value;
            PlayerPrefs.SetInt("ST_BatterySaver", value ? 1 : 0);
            PlayerPrefs.Save();
            PowerManager.Reapply();
        }

        public void SetFullscreen(bool value)
        {
            Fullscreen = value;
            PlayerPrefs.SetInt("ST_Fullscreen", value ? 1 : 0);
            // Fullscreen at the display's native size, or a 75% window (not Unity's
            // last saved size, which could be tiny or stretched).
            if (DisplayManager.Instance != null) DisplayManager.Instance.SetFullscreen(value);
            else Screen.fullScreen = value;
        }

        /// <summary>The screen mode was changed outside the Settings screen (Alt+Enter, the Mac's green button): remember it.</summary>
        public void FollowFullscreen(bool value)
        {
            Fullscreen = value;
            PlayerPrefs.SetInt("ST_Fullscreen", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetShowFps(bool value)
        {
            ShowFps = value;
            PlayerPrefs.SetInt("ST_ShowFps", value ? 1 : 0);
        }

        public void SetAutoAccelerate(bool value)
        {
            AutoAccelerate = value;
            PlayerPrefs.SetInt("ST_AutoAccelerate", value ? 1 : 0);
        }

        public void SetTouchArrows(bool value)
        {
            TouchArrows = value;
            PlayerPrefs.SetInt("ST_TouchArrows", value ? 1 : 0);
        }

        public void SetVibration(bool value)
        {
            Vibration = value;
            PlayerPrefs.SetInt("ST_Vibration", value ? 1 : 0);
            if (value) Haptics.Play(Haptics.Kind.Medium);
        }

        public void SetLookAround(bool value)
        {
            LookAround = value;
            PlayerPrefs.SetInt("ST_LookAround", value ? 1 : 0);
        }

        public void SetPlayIntro(bool value)
        {
            PlayIntro = value;
            PlayerPrefs.SetInt("ST_PlayIntro", value ? 1 : 0);
        }

        /// <summary>Re-applies the current quality (the battery saver switching on or off).</summary>
        public void ReapplyQuality() { ApplyQuality(); }

        // Applies the URP quality level, then the extra scene tweaks for it.
        // 0 = lowest. The project's levels are Low, Medium, High.
        static int lastTargets = -1;   // (static: a Retry reloads the scene, but the targets and the GPU code made for them stay)

        void ApplyQuality()
        {
            GraphicsGuard.Arm();   // a crash before these settle resets them next launch
            QualitySettings.SetQualityLevel(QualityLevel, true);
            int maxLevel = Mathf.Max(1, QualitySettings.names.Length - 1);
            float q = QualityLevel / (float)maxLevel;   // 0 on Low, 1 on High

            // Grass: how far it's drawn and how thick it is.
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                terrain.detailObjectDistance = Mathf.Lerp(55f, 120f, q);
                terrain.detailObjectDensity = Mathf.Lerp(0.45f, 1f, q);
            }

            // Sea reflections (the player's choice): a smaller probe texture is much cheaper.
            ReflectionProbe probe = FindAnyObjectByType<ReflectionProbe>();
            if (probe != null)
            {
                int size = Reflections <= 0 ? 128 : Reflections == 1 ? 256 : 512;
                if (probe.resolution != size)
                {
                    probe.resolution = size;
                    if (ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
                }
            }

            // Shadows, MSAA and colour depth live on the quality level's URP asset.
            ApplyPipelineOptions();
            // New render targets need new GPU code: draw everything once more in advance.
            int targets = QualityLevel * 100 + AntiAliasing * 10 + ColorDepth;
            if (targets != lastTargets) { lastTargets = targets; ShaderWarmup.Rerun(); }

            // Rain: fewer drops on lower settings.
            WeatherManager weather = WeatherManager.Instance;
            if (weather != null) weather.maxRainRate = Mathf.Lerp(500f, 1000f, q);

            // Anti-aliasing (the player's choice). SMAA is a cheap post pass on the camera;
            // MSAA is set on the URP asset (ApplyPipelineOptions) and costs more memory.
            Camera cam = Camera.main;
            if (cam != null)
            {
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = AntiAliasing == 1 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                data.antialiasingQuality = q < 0.25f || PhoneProfile.Trim ? AntialiasingQuality.Medium : AntialiasingQuality.High;
                cam.allowMSAA = AntiAliasing >= 2;
                data.renderShadows = Shadows > 0;
            }

            // Contrast-adaptive sharpening after post-processing (StarlitSharpen.shader).
            // Low gets the strongest pass. DisplayManager adds more when the 3D is
            // rendered below the screen's resolution, and sets URP's render scale on
            // this level's asset (each quality level has its own URP asset).
            BaseSharpness = Mathf.Lerp(0.7f, 0.45f, q);
            if (PhoneProfile.Trim) BaseSharpness = 0f;   // dense phone pixels: no sharpening pass below High
            if (DisplayManager.Instance != null) DisplayManager.Instance.ApplyRenderScale();
            else Shader.SetGlobalFloat("_StarlitSharpness", BaseSharpness);

            // STARLIT_QUALITY_LOW (Low only) switches off, in the shaders: ocean ripple
            // detail, lantern reflections, the boat's glowing wake and the star glints
            // (StarlitOcean), and the outline pass and paint noise (StarlitStylized).
            if (q < 0.25f) Shader.EnableKeyword("STARLIT_QUALITY_LOW");
            else Shader.DisableKeyword("STARLIT_QUALITY_LOW");

            // Bloom is the most expensive post effect at native resolution (~3 ms on
            // an M-series laptop). High keeps the smooth high-quality filter; Medium
            // drops it; Low also blurs at quarter size (soft glows hide the difference).
            ApplyBloomQuality(QualityLevel, maxLevel);

            // Moon god rays (a screen-space march): High only, and off in the battery saver.
            SkyController sky = FindAnyObjectByType<SkyController>();
            if (sky != null) sky.godRayQuality = q > 0.75f && !PowerManager.OnBattery ? 1f : 0f;
            if (PowerManager.Instance != null) PowerManager.Reapply();   // the level's vSync setting, then the frame rate
            // (The sea field reads the quality itself: AmbientSeaField, 45% .. 100% density.)

            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- URP asset options

        struct AssetState { public int msaa, shadowRes, cascades; public float distance; public HDRColorBufferPrecision precision; }

        // The URP assets as saved in the project, restored when play mode ends so the
        // editor never saves a runtime choice into them.
        readonly System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, AssetState> originals =
            new System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, AssetState>();

        void ApplyPipelineOptions()
        {
            UniversalRenderPipelineAsset asset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) asset = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            if (!originals.ContainsKey(asset))
                originals[asset] = new AssetState
                {
                    msaa = asset.msaaSampleCount, shadowRes = asset.mainLightShadowmapResolution, cascades = asset.shadowCascadeCount,
                    distance = asset.shadowDistance, precision = asset.hdrColorBufferPrecision
                };

            asset.msaaSampleCount = AntiAliasing == 3 ? 4 : AntiAliasing == 2 ? 2 : 1;
            asset.hdrColorBufferPrecision = ColorDepth == 1 ? HDRColorBufferPrecision._64Bits : HDRColorBufferPrecision._32Bits;

            // Off / Low / Medium / High / Ultra: shadow map size, cascades and how far shadows reach.
            int[] res = { 512, 512, 1024, 2048, 4096 };
            int[] cascades = { 1, 1, 1, 2, 4 };
            float[] distance = { 0f, 35f, 50f, 70f, 100f };
            asset.mainLightShadowmapResolution = res[Shadows];
            asset.shadowCascadeCount = cascades[Shadows];
            asset.shadowDistance = distance[Shadows];
            PhoneProfile.ApplyPipeline(asset);
        }

        void RestoreAssets()
        {
            foreach (var pair in originals)
            {
                UniversalRenderPipelineAsset a = pair.Key;
                if (a == null) continue;
                a.msaaSampleCount = pair.Value.msaa;
                a.mainLightShadowmapResolution = pair.Value.shadowRes;
                a.shadowCascadeCount = pair.Value.cascades;
                a.shadowDistance = pair.Value.distance;
                a.hdrColorBufferPrecision = pair.Value.precision;
            }
            originals.Clear();
        }

        UnityEngine.Rendering.Volume nightVolume;

        UnityEngine.Rendering.Volume NightVolume()
        {
            if (nightVolume == null)
            {
                // The night look's volume, found by name (other global volumes are flashes and overlays).
                foreach (UnityEngine.Rendering.Volume v in FindObjectsByType<UnityEngine.Rendering.Volume>())
                    if (v.name == "Global Volume (Starlit Night)" || v.name == "Global Volume") { nightVolume = v; break; }
            }
            return nightVolume;
        }

        void ApplyBloomQuality(int level, int maxLevel)
        {
            NightVolume();
            if (nightVolume == null || nightVolume.sharedProfile == null) return;
            // .profile makes a runtime copy, so the saved asset is never changed.
            if (nightVolume.profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom))
            {
                bloom.highQualityFiltering.Override(level >= maxLevel);
                bloom.downscale.Override(level == 0 ? UnityEngine.Rendering.Universal.BloomDownscaleMode.Quarter : UnityEngine.Rendering.Universal.BloomDownscaleMode.Half);
                PhoneProfile.ApplyBloom(bloom);
            }
        }
    }
}
