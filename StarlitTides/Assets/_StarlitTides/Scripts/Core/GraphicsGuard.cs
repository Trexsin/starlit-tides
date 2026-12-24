// GraphicsGuard: if the game crashes or freezes with some graphics settings,
// the next launch falls back to safe ones, so nobody gets locked out of the
// settings screen.
//
// A counter in PlayerPrefs ("ST_GfxGuard") is raised (and saved to disk at
// once) when the game starts and whenever a graphics setting is applied. After
// a stretch of smooth frames, or on a normal quit, it goes back to 0. So if it
// is still raised when the game starts, the last launch (or the last settings
// change) never got that far:
//
//   1 strike   graphics go back to the defaults (the settings everyone starts with)
//   2+ strikes Low quality, no anti-aliasing / shadows, 70% render resolution,
//              Unity's own saved window size cleared
//
// Runs before the first scene loads, so SettingsManager and DisplayManager
// read the safe values in their Awake. A short notice on screen says so.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class GraphicsGuard : MonoBehaviour
    {
        const string Key = "ST_GfxGuard";
        /// <summary>Bump to put every player's graphics and screen settings back to defaults once.</summary>
        const int ResetVersion = 1;
        const string ResetKey = "ST_GfxResetVersion";
        const float StableSeconds = 8f;
        const int StableFrames = 240;

        static readonly string[] GraphicsKeys =
        {
            "ST_Quality", "ST_AntiAliasing", "ST_Shadows", "ST_Reflections", "ST_ColorDepth",
            "ST_DisplayWidth", "ST_RenderPercentIndex", "ST_FrameRate", "ST_AdaptiveResolution", "ST_DynamicStep", "ST_DynamicRoom",
        };

        static readonly string[] UnityScreenKeys =
        {
            "Screenmanager Resolution Width", "Screenmanager Resolution Height", "Screenmanager Fullscreen mode",
            "Screenmanager Resolution Use Native", "Screenmanager Resolution Window Width", "Screenmanager Resolution Window Height",
        };

        static GraphicsGuard instance;
        /// <summary>0 normal start; 1 defaults restored; 2 safe settings forced.</summary>
        public static int Recovered { get; private set; }

        float armedAt;
        int armedFrame;
        bool armed;
        GameObject notice;
        float noticeUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (PlayerPrefs.GetInt(ResetKey, 0) < ResetVersion)
            {
                foreach (string k in GraphicsKeys) PlayerPrefs.DeleteKey(k);
                foreach (string k in UnityScreenKeys) PlayerPrefs.DeleteKey(k);
                PlayerPrefs.SetInt(ResetKey, ResetVersion);
                PlayerPrefs.Save();
            }
            // Phones: measure again when the phone presets change (5: High is the most of every option).
            if (Application.isMobilePlatform && PlayerPrefs.GetInt("ST_PhoneDefaults", 0) < 5)
            {
                foreach (string k in GraphicsKeys) PlayerPrefs.DeleteKey(k);
                PlayerPrefs.DeleteKey("ST_MenuLowFps");
                PlayerPrefs.DeleteKey("ST_DisplayAutoDetected");
                PlayerPrefs.SetInt("ST_PhoneDefaults", 5);
                PlayerPrefs.Save();
            }
            // Computers: High used to stop short of the maximum. A player still on that mix moves up to the
            // new High and is measured again; anyone who chose their own options keeps them (as Custom).
            if (!Application.isMobilePlatform && PlayerPrefs.GetInt("ST_PresetVersion", 1) < 2)
            {
                int top = QualitySettings.names.Length - 1;
                if (PlayerPrefs.GetInt("ST_Quality", top) == top && PlayerPrefs.GetInt("ST_AntiAliasing", 1) == 1 && PlayerPrefs.GetInt("ST_Shadows", 3) == 3
                    && PlayerPrefs.GetInt("ST_Reflections", 1) == 1 && PlayerPrefs.GetInt("ST_ColorDepth", 0) == 0)
                {
                    foreach (string k in new[] { "ST_AntiAliasing", "ST_Shadows", "ST_Reflections", "ST_ColorDepth", "ST_DisplayAutoDetected" }) PlayerPrefs.DeleteKey(k);
                }
                PlayerPrefs.SetInt("ST_PresetVersion", 2);
                PlayerPrefs.Save();
            }
            int strikes = PlayerPrefs.GetInt(Key, 0);
            if (strikes >= 1)
            {
                foreach (string k in GraphicsKeys) PlayerPrefs.DeleteKey(k);
                Recovered = 1;
                if (strikes >= 2)
                {
                    PlayerPrefs.SetInt("ST_Quality", 0);
                    PlayerPrefs.SetInt("ST_AntiAliasing", 0);
                    PlayerPrefs.SetInt("ST_Shadows", 0);
                    PlayerPrefs.SetInt("ST_Reflections", 0);
                    PlayerPrefs.SetInt("ST_ColorDepth", 0);
                    PlayerPrefs.SetInt("ST_RenderPercentIndex", 3);   // 70%
                    PlayerPrefs.SetInt("ST_FrameRate", 1);            // 60 fps
                    foreach (string k in UnityScreenKeys) PlayerPrefs.DeleteKey(k);
                    Recovered = 2;
                }
                Debug.LogWarning("GraphicsGuard: the last launch didn't settle (" + strikes + "), graphics reset (" + (Recovered == 2 ? "safe" : "defaults") + ").");
            }
            PlayerPrefs.SetInt(Key, strikes + 1);
            PlayerPrefs.Save();

            GameObject go = new GameObject("Graphics Guard");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GraphicsGuard>();
            instance.Mark();
        }

        /// <summary>Called whenever graphics settings are applied: a crash before they settle resets them next launch.</summary>
        public static void Arm()
        {
            if (instance == null) return;
            if (!instance.armed)
            {
                PlayerPrefs.SetInt(Key, Mathf.Max(1, PlayerPrefs.GetInt(Key, 0)));
                PlayerPrefs.Save();
            }
            instance.Mark();
        }

        void Mark()
        {
            armed = true;
            armedAt = Time.realtimeSinceStartup;
            armedFrame = Time.frameCount;
        }

        void Settle()
        {
            armed = false;
            PlayerPrefs.SetInt(Key, 0);
            PlayerPrefs.Save();
        }

        void Update()
        {
            if (armed && Time.realtimeSinceStartup - armedAt > StableSeconds && Time.frameCount - armedFrame > StableFrames) Settle();
            if (Recovered > 0 && notice == null && noticeUntil == 0f && Time.frameCount > 30) ShowNotice();
            if (notice != null && Time.realtimeSinceStartup > noticeUntil) { Destroy(notice); notice = null; }
        }

        void OnApplicationQuit() { if (armed) Settle(); }   // a normal quit is not a crash

        // Phones never quit: the app goes to the background and the system may close it there
        // later, which must not count as a crash (it reset everyone's graphics settings).
        void OnApplicationPause(bool paused) { if (paused && armed) Settle(); }

        void ShowNotice()
        {
            noticeUntil = Time.realtimeSinceStartup + 9f;
            notice = new GameObject("Graphics Notice", typeof(RectTransform));
            notice.transform.SetParent(transform, false);
            Canvas c = notice.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 200;
            CanvasScaler s = notice.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            Vector2 bottom = new Vector2(0.5f, 0f);
            UiKit.Image("Back", notice.transform, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.9f), bottom, new Vector2(0, 60), new Vector2(1100, 64), true, 1.2f);
            UiKit.Image("Edge", notice.transform, UiKit.OutlineThin, UiKit.Alpha(UiKit.Gold, 0.5f), bottom, new Vector2(0, 60), new Vector2(1100, 64), true, 0.9f);
            string line = Recovered == 2 ? "The game didn't start properly last time, so graphics were set to safe settings."
                                         : "The game didn't start properly last time, so graphics went back to the defaults.";
            UiKit.Text("Line", notice.transform, line + "  <color=#8FA3C7>Change them in Settings.</color>", false, 22, UiKit.Ink, TextAlignmentOptions.Center, bottom, new Vector2(0, 60), new Vector2(1060, 56));
        }
    }
}
