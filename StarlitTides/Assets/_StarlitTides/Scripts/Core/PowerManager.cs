// PowerManager: keeps laptops cool and the battery going.
//
// Left alone the GPU stays busy even in menus, which heats the machine and
// drains the battery. Each of these is a player setting:
//   - Frame rate: 30 fps, 60 fps or match the display (vSync, the default).
//     Never faster than the display can show.
//   - 30 fps in menus (default on): menus, the pause screen and game over run at
//     30 fps. Nothing there needs 60, and it halves the work.
//   - Battery saver (default off): on battery power (Mac or Windows) the game is
//     capped at 30 fps, god rays are switched off and far-off scenery is sparser.
//     It never touches the resolution. Back to normal when plugged in.
// It never touches anything while the display auto-detect is measuring.

using UnityEngine;

namespace StarlitTides
{
    [DefaultExecutionOrder(-900)]
    public class PowerManager : MonoBehaviour
    {
        public static PowerManager Instance { get; private set; }

        /// <summary>True while the battery saver is active (on battery, and the player has it switched on).</summary>
        public static bool OnBattery { get; private set; }

        /// <summary>Re-applies the frame rate and battery saver after a settings change.</summary>
        public static void Reapply()
        {
            if (Instance == null) return;
            Instance.applied = false;
            Instance.batteryCheck = 0f;
        }


        bool menuMode;
        bool applied;
        float batteryCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Power Manager");
            DontDestroyOnLoad(go);
            go.AddComponent<PowerManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            OnBattery = ReadBattery();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static bool ReadBattery()
        {
            // Desktops report Unknown / NotCharging with no battery: only Discharging counts.
            bool enabled = SettingsManager.Instance == null || SettingsManager.Instance.BatterySaver;
            return enabled && SystemInfo.batteryStatus == BatteryStatus.Discharging;
        }

        void Update()
        {
            // ---- battery saver ----
            batteryCheck -= Time.unscaledDeltaTime;
            if (batteryCheck <= 0f)
            {
                batteryCheck = 5f;
                bool battery = ReadBattery();
                if (battery != OnBattery)
                {
                    OnBattery = battery;
                    Debug.Log("[Starlit Tides] Battery saver " + (battery ? "on (running on battery)" : "off (plugged in)"));
                    if (SettingsManager.Instance != null) SettingsManager.Instance.ReapplyQuality();   // god rays, render scale
                    if (DisplayManager.Instance != null) DisplayManager.Instance.ApplyRenderScale();    // (refreshes the Settings detail line)
                    applied = false;                                                                      // frame rate
                }
            }

            // ---- frame rate (30 fps outside of play if chosen) ----
            DisplayManager display = DisplayManager.Instance;
            if (display != null && display.Detecting) { applied = false; return; }   // auto-detect owns the frame rate
            GameManager game = GameManager.Instance;
            SettingsManager settings = SettingsManager.Instance;
            bool menu = game != null && game.State != GameState.Playing && game.State != GameState.Intro;
            if (applied && menu == menuMode) return;
            menuMode = menu;
            applied = true;
            int choice = settings != null ? settings.FrameRate : SettingsManager.FrameRateMatch;
            if (menu && (settings == null || settings.MenuLowFps)) choice = SettingsManager.FrameRate30;
            if (OnBattery) choice = SettingsManager.FrameRate30;   // the battery saver's main saving
            ApplyFrameRate(choice);
        }

        /// <summary>
        /// 30 / 60: vSync when the display runs at exactly that rate (perfectly even
        /// frames, and FramePacer can lock the clock), otherwise a frame cap.
        /// Match display: vSync.
        /// </summary>
        static void ApplyFrameRate(int choice)
        {
            double hz = Screen.currentResolution.refreshRateRatio.value;
            if (hz < 1.0) hz = 60.0;
            int fps = choice == SettingsManager.FrameRate30 ? 30 : choice == SettingsManager.FrameRate60 ? 60 : 0;
            if (Application.isMobilePlatform)
            {
                // Phones and tablets ignore vSyncCount and run at 30 fps unless asked for more.
                // "Match display" is 60 there: a 120 Hz phone at 120 runs hot and throttles.
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = choice == SettingsManager.FrameRate30 ? 30 : Mathf.Min(60, Mathf.RoundToInt((float)hz));
                return;
            }
            if (fps >= hz - 1.5) fps = 0;   // 60 on a 50 Hz screen: the display's rate is the most it can show
            if (fps == 0 || System.Math.Abs(hz - fps) < 1.5)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = fps;
            }
        }
    }
}
