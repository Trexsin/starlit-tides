// LoadingScreen: covers the launch while the game's GPU code is made. On phones at every launch,
// on Mac and PC only at the first one after an install or an update.
//
// The graphics driver turns a shader into GPU code the first time it is drawn with a given
// setup (render target, blending, mesh layout...) and keeps the result on the device for later
// launches. After an install or an update there is none yet: the title screen's first frame
// asked for all of it at once and the game stood still for ~8 seconds (iPhone 16 Pro Max; ~4.5 on an M4 Mac).
//
// On phones every setup the game draws was recorded once, one recording for each quality
// preset (GpuRecorder, saved in Resources/GpuCode). At launch this
//   1. shows one of the five loading screens (LoadingArt), whose picture fills as the work goes on,
//      and holds back the 3D cameras,
//   2. makes the GPU code from the recordings a few setups at a time, so the picture keeps moving:
//      the chosen preset first, then the others, so auto-detect and Settings can change preset
//      without a pause. A slow phone finishes the others on the menu.
//   3. lets the game draw under the cover (ShaderWarmup too), then fades the cover away.
// The phone keeps the code, so the long wait happens once per install. Later launches are ready in a
// moment: the picture still plays through once (ShowSeconds), unless the screen is tapped.
//
// With no recording for this kind of phone the cover still hides the first, slow frame.
// Re-record after changing shaders or render settings: docs/building.md.
//
// On Mac and PC nothing is recorded (a real Metal GPU gives an empty recording). There the game draws
// itself under the cover a few materials at a time (ShaderWarmup). One material alone can hold a frame up for a second,
// and movement would stutter: the picture only fills, in step with the counter under it, and starts to move when the work is done.

using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        const float ComputerPatience = 40f;       // a slow PC: show the rest at once

        const float ShowSeconds = 2.4f;           // the picture takes at least this long to fill
        const float FullSeconds = 0.5f;           // and stays full this long
        const float AliveSeconds = 1.2f;          // on a computer, where it only moves from then on
        const float StillClock = 2f;              // the moment it stands at until then, in seconds

        static LoadingScreen instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Holding = false; Covering = false; instance = null; }

        // After the scene's Awakes, before its Starts and its first frame.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!PhoneProfile.Active && !FirstOnComputer()) return;
            if (FindAnyObjectByType<UIManager>() == null) return;
            GameObject go = new GameObject("Loading Screen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.Build();
            Holding = Covering = true;
        }

        // Later launches of the same build have their GPU code: straight to the menu. (The diagnostics time the menu itself.)
        static bool FirstOnComputer()
        {
            return !Application.isEditor && !PlayerPrefs.GetString(DoneKey, "").StartsWith(Application.buildGUID + ":")
                   && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitDiag") < 0;
        }

        CanvasGroup group;
        LoadingArt art;
        Camera blank;
        EventSystem events;
        readonly List<Camera> held = new List<Camera>();
        readonly HashSet<int> ready = new HashSet<int>();   // the presets whose code is made
        float progress, shown, giveUpAt, clock;
        bool tapped, still, counting;
        float pace = 1f;       // how fast the picture moves: it sets off gently after standing still
        int percent = -1;

        IEnumerator Start()
        {
            StartCoroutine(GiveCamerasBack());
            float start = Time.realtimeSinceStartup;
            yield return null;   // Settings and auto-detect choose the preset in their Start

            int level = SettingsManager.Instance != null ? SettingsManager.Instance.QualityLevel : QualitySettings.GetQualityLevel();
            // This preset, then the ones the phone doesn't have yet, nearest first.
            bool computer = !PhoneProfile.Active;
            List<int> todo = new List<int>();
            if (!computer) todo.Add(level);
            for (int d = 1; !computer && d < QualitySettings.names.Length; d++)
                foreach (int other in new[] { level - d, level + d })
                    if (other >= 0 && other < QualitySettings.names.Length && !Kept(other) && Recording(other) != null) todo.Add(other);
            giveUpAt = start + PatienceSeconds;
            for (int i = 0; i < todo.Count && Time.realtimeSinceStartup < giveUpAt; i++) yield return Make(todo[i], true, i, todo.Count);
            float made = Time.realtimeSinceStartup;
            if (computer) ShaderWarmup.HideScene();   // it comes back a little at a time
            else progress = 1f;

            // Draw for real, still under the cover.
            Holding = false;
            if (!computer && ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
            yield return null;
            yield return null;
            while (ShaderWarmup.Busy && !(computer && Time.realtimeSinceStartup > start + ComputerPatience))
            {
                // The first materials take the longest: this curve makes the counter run about evenly.
                if (computer) progress = Mathf.Pow(ShaderWarmup.Progress, 0.4f) * 0.95f;
                yield return null;
            }
            if (computer)
            {
                ShaderWarmup.ShowScene();
                if (ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
                yield return null;
                yield return null;
                progress = 1f;
                still = false;
                Holding = true;   // the picture has the computer to itself while it moves
                StartCoroutine(GiveCamerasBack());
                PlayerPrefs.SetString(DoneKey, Application.buildGUID + ":");
                PlayerPrefs.Save();
            }
            Debug.Log("[Starlit Load] loading screen: GPU code " + ((made - start) * 1000f).ToString("0") + " ms, first drawing "
                      + ((Time.realtimeSinceStartup - made) * 1000f).ToString("0") + " ms");

            // The game is ready: let the picture finish.
            while (shown < 1f && !tapped) yield return null;
            for (float t = 0f; t < (computer ? AliveSeconds : FullSeconds) && !tapped; t += Time.unscaledDeltaTime) yield return null;
            if (Holding)
            {
                Holding = false;
                yield return null;
                yield return null;
            }

            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.6f)
            {
                group.alpha = 1f - t * t * (3f - 2f * t);
                yield return null;
            }
            Covering = false;
            if (events != null) events.sendNavigationEvents = true;
            Destroy(group.gameObject);
            art.Release();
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
                float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (still) shown = Mathf.Max(shown, progress);
                else
                {
                    pace = Mathf.MoveTowards(pace, 1f, step / 0.6f);
                    clock += step * pace;
                    shown = Mathf.MoveTowards(shown, progress, step * pace / ShowSeconds);
                }
                if (counting) Count();
                art.Draw(clock, shown);
                if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame) tapped = true;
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

        void Count()
        {
            int now = Mathf.FloorToInt(shown * 100f);
            if (now == percent) return;
            percent = now;
            art.Say("Preparing the sea, only this once: " + percent + "%");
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
            bool first = SettingsManager.Instance == null || !Kept(SettingsManager.Instance.QualityLevel);
            art = LoadingArt.Random(root);
            art.Say(first ? "Preparing the sea. Only the first launch takes this long." : "Preparing the sea");   // (a phone; a computer counts)
            if (!PhoneProfile.Active) { still = counting = true; pace = 0f; clock = StillClock; }
            art.Draw(clock, shown);
        }
    }
}
