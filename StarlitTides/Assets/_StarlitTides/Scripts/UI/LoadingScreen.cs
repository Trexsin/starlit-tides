// LoadingScreen: covers a phone's launch while the game's GPU code is made.
//
// The graphics driver turns a shader into GPU code the first time it is drawn with a given
// setup (render target, blending, mesh layout...) and keeps the result on the phone for later
// launches. After an install or an update there is none yet: the title screen's first frame
// asked for all of it at once and the game stood still for ~8 seconds (iPhone 16 Pro Max).
//
// So every setup the game draws was recorded once, one recording for each quality
// preset (GpuRecorder, saved in Resources/GpuCode). At launch this
//   1. shows the title over a dark sea, with a progress bar, and holds back the 3D cameras,
//   2. makes the GPU code from the recordings a few setups at a time, so the picture keeps moving:
//      the chosen preset first, then the others, so auto-detect and Settings can change preset
//      without a pause. A slow phone finishes the others on the menu.
//   3. lets the game draw under the cover (ShaderWarmup too), then fades the cover away.
// The phone keeps the code, so all of this happens once per install.
//
// With no recording for this kind of phone the cover still hides the first, slow frame.
// Re-record after changing shaders or render settings: docs/building.md.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace StarlitTides
{
    [DefaultExecutionOrder(32000)]   // its LateUpdate is the last word on which cameras draw
    public class LoadingScreen : MonoBehaviour
    {
        /// <summary>True while the 3D is held back at launch (nothing but the loading screen is drawn).</summary>
        public static bool Holding { get; private set; }
        /// <summary>True until the loading screen has faded.</summary>
        public static bool Covering { get; private set; }

        const string DoneKey = "ST_GpuCodeFor";   // the build, then the presets whose GPU code the phone has kept
        const float PatienceSeconds = 15f;        // a slow phone: start with what is ready, make the rest on the menu

        static LoadingScreen instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Holding = false; Covering = false; instance = null; }

        // After the scene's Awakes, before its Starts and its first frame.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!PhoneProfile.Active || FindAnyObjectByType<UIManager>() == null) return;
            GameObject go = new GameObject("Loading Screen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.Build();
            Holding = Covering = true;
        }

        CanvasGroup group;
        RectTransform fill;
        Camera blank;
        EventSystem events;
        readonly List<Camera> held = new List<Camera>();
        readonly HashSet<int> ready = new HashSet<int>();   // the presets whose code is made
        float progress, shown, giveUpAt;

        IEnumerator Start()
        {
            StartCoroutine(GiveCamerasBack());
            float start = Time.realtimeSinceStartup;
            yield return null;   // Settings and auto-detect choose the preset in their Start

            int level = SettingsManager.Instance != null ? SettingsManager.Instance.QualityLevel : QualitySettings.GetQualityLevel();
            // This preset, then the ones the phone doesn't have yet, nearest first.
            List<int> todo = new List<int> { level };
            for (int d = 1; d < QualitySettings.names.Length; d++)
                foreach (int other in new[] { level - d, level + d })
                    if (other >= 0 && other < QualitySettings.names.Length && !Kept(other) && Recording(other) != null) todo.Add(other);
            giveUpAt = start + PatienceSeconds;
            for (int i = 0; i < todo.Count && Time.realtimeSinceStartup < giveUpAt; i++) yield return Make(todo[i], true, i, todo.Count);
            float made = Time.realtimeSinceStartup;
            progress = 1f;

            // Draw for real, still under the cover.
            Holding = false;
            if (ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
            yield return null;
            yield return null;
            while (ShaderWarmup.Busy) yield return null;
            Debug.Log("[Starlit Load] loading screen: GPU code " + ((made - start) * 1000f).ToString("0") + " ms, first drawing "
                      + ((Time.realtimeSinceStartup - made) * 1000f).ToString("0") + " ms");

            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.6f)
            {
                group.alpha = 1f - t * t * (3f - 2f * t);
                yield return null;
            }
            Covering = false;
            if (events != null) events.sendNavigationEvents = true;
            Destroy(group.gameObject);
            Destroy(blank.gameObject);

            foreach (int late in todo) yield return Make(late, false);   // whatever a slow phone still misses
        }

        /// <summary>Waits until a preset's GPU code is made (at once if it is, or if nothing is recorded for this phone).</summary>
        public static IEnumerator Ready(int level)
        {
            while (Holding) yield return null;
            if (instance != null) yield return instance.Make(level, false);
        }

        // ------------------------------------------------------------------ the GPU code

        static GraphicsStateCollection Recording(int level)
        {
            string platform = Application.platform == RuntimePlatform.Android ? "Android" : "iOS";
            return Resources.Load<GraphicsStateCollection>("GpuCode/" + platform + "_" + QualitySettings.names[level]);
        }

        readonly HashSet<int> making = new HashSet<int>();

        // A new build (or a reinstall) starts over.
        static bool Kept(int level)
        {
            string kept = PlayerPrefs.GetString(DoneKey, "");
            return kept.StartsWith(Application.buildGUID + ":") && kept.IndexOf((char)('0' + level), Application.buildGUID.Length) >= 0;
        }

        static void Keep(int level)
        {
            if (Kept(level)) return;
            string kept = PlayerPrefs.GetString(DoneKey, "");
            if (!kept.StartsWith(Application.buildGUID + ":")) kept = Application.buildGUID + ":";
            PlayerPrefs.SetString(DoneKey, kept + level);
            PlayerPrefs.Save();
        }

        // Under the cover ("covered") it moves the bar, as part "part" of "parts", and stops when the patience runs out.
        IEnumerator Make(int level, bool covered, int part = 0, int parts = 1)
        {
            while (making.Contains(level)) yield return null;
            if (ready.Contains(level)) yield break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || STARLIT_DIAG
            if (GpuRecorder.Recording) yield break;   // it must see each setup drawn for the first time
#endif
            GraphicsStateCollection code = Recording(level);
            if (code == null || code.totalGraphicsStateCount == 0) { ready.Add(level); yield break; }

            making.Add(level);
            // The loading screen's own few setups first, or it would wait behind the rest.
            yield return null;
            yield return null;
            float start = Time.realtimeSinceStartup, longest = 0f;
            int total = code.totalGraphicsStateCount;
            // The driver makes them one after another (~30 ms each) and a frame can't finish before the ones it was
            // given, so they go in small helpings that keep the picture moving. Later launches find them on the phone
            // and take all at once.
            bool kept = Kept(level);
            int helping = kept ? total : 1, frames = 0;
            while (!code.isWarmedUp && frames < total * 2 && !(covered && Time.realtimeSinceStartup > giveUpAt))
            {
                while (!covered && GameManager.Instance != null && GameManager.Instance.IsPlaying) yield return null;   // never while sailing
                JobHandle job = code.WarmUpProgressively(helping);
                JobHandle.ScheduleBatchedJobs();
                do { yield return null; } while (!job.IsCompleted);
                job.Complete();
                float took = Time.unscaledDeltaTime;
                if (!kept) helping = took < 0.035f ? Mathf.Min(helping + 1, 12) : took > 0.07f ? 1 : helping;
                if (covered) progress = (part + code.completedWarmupCount / (float)total) / parts;
                longest = Mathf.Max(longest, took);
                frames++;
            }
            Debug.Log("[Starlit Load] GPU code for " + QualitySettings.names[level] + ": " + code.completedWarmupCount + " of " + total + " setups in "
                      + ((Time.realtimeSinceStartup - start) * 1000f).ToString("0") + " ms, " + frames + " helpings, longest frame " + (longest * 1000f).ToString("0") + " ms");
            if (code.isWarmedUp) Keep(level);
            making.Remove(level);
            if (code.isWarmedUp || !covered) ready.Add(level);
        }

        // ------------------------------------------------------------------ holding the 3D back

        // The game's cameras stay on for the scripts (Camera.main only finds a camera that is on),
        // and are off just while the frame is drawn.
        void LateUpdate()
        {
            if (Covering)
            {
                shown = Mathf.MoveTowards(shown, progress, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 2.5f);
                fill.anchorMax = new Vector2(Mathf.Clamp01(shown), 1f);
                if (events == null && EventSystem.current != null) { events = EventSystem.current; events.sendNavigationEvents = false; }
            }
            if (blank != null) blank.enabled = Holding;
            if (!Holding) return;
            foreach (Camera c in Camera.allCameras)
            {
                if (c == blank) continue;
                c.enabled = false;
                held.Add(c);
            }
        }

        IEnumerator GiveCamerasBack()
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            do
            {
                yield return end;
                foreach (Camera c in held) if (c != null) c.enabled = true;
                held.Clear();
            }
            while (Holding);
        }

        // ------------------------------------------------------------------ the picture

        void Build()
        {
            // Something has to draw the screen: a camera that sees nothing.
            blank = new GameObject("Loading Camera").AddComponent<Camera>();
            blank.transform.SetParent(transform, false);
            blank.cullingMask = 0;
            blank.clearFlags = CameraClearFlags.SolidColor;
            blank.backgroundColor = Color.black;
            blank.allowHDR = blank.allowMSAA = false;
            blank.depth = -100f;
            UniversalAdditionalCameraData data = blank.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = data.renderShadows = false;
            data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.Off;

            GameObject go = new GameObject("Cover", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            TouchControls.Fit(scaler);
            go.AddComponent<GraphicRaycaster>();   // the menu underneath can't be pressed yet
            group = go.AddComponent<CanvasGroup>();
            Transform root = go.transform;

            Image night = UiKit.Stretch("Night", root).gameObject.AddComponent<Image>();
            night.color = new Color(0.012f, 0.018f, 0.055f, 1f);
            Image glow = UiKit.Image("Sea Glow", root, UiKit.FadeUp, new Color(0.05f, 0.16f, 0.34f, 0.55f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 620));
            glow.rectTransform.pivot = new Vector2(0.5f, 0f);

            // The menu's own title in its own place, so it stays put when the cover fades.
            Vector2 left = new Vector2(0f, 0.5f);
            UIManager ui = FindAnyObjectByType<UIManager>();
            Transform title = ui != null && ui.menuScreen != null ? ui.menuScreen.transform.Find("Title") : null;
            if (title != null) Instantiate(title.gameObject, root, false).name = "Title";
            else UiKit.Text("Title", root, "STARLIT TIDES", true, 112, new Color(1f, 0.9f, 0.72f), TextAlignmentOptions.Left, left, new Vector2(750, 250), new Vector2(1200, 150));

            Image track = UiKit.Image("Bar", root, null, UiKit.Alpha(UiKit.Gold, 0.16f), left, new Vector2(154, 150), new Vector2(480, 3));
            track.rectTransform.pivot = left;
            Image bar = UiKit.Image("Fill", track.transform, null, UiKit.Gold, left, Vector2.zero, Vector2.zero);
            fill = bar.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            bool first = SettingsManager.Instance == null || !Kept(SettingsManager.Instance.QualityLevel);
            TextMeshProUGUI note = UiKit.Text("Note", root, first ? "Preparing the sea. Only the first launch takes this long." : "Preparing the sea", false, 26, UiKit.Muted,
                                              TextAlignmentOptions.Left, left, new Vector2(154, 112), new Vector2(1100, 40));
            note.rectTransform.pivot = left;
        }
    }
}
