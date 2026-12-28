// StarlitDiagnostics: a self-running performance and release check for builds.
//
// Not in release builds: it is compiled into the editor, development builds and builds
// made with GameBuilder's -diagnostics flag (docs/building.md). There it is off unless the
// game is launched with   -starlitDiag
//   open "StarlitTides.app" --args -starlitDiag
// It then writes to Player.log:
//   1. what screen size the game really gets in each fullscreen mode (the size
//      asked for, the safe area, the display, the window), to track down black
//      borders around the picture
//   2. the frame rate in every zone of the voyage (average, median and the
//      slowest 1% of frames), at the current quality and resolution
// and quits. It never writes the player's settings.
//
//   -starlitCompare (with -starlitDiag): draws the same paused frame with the game's
//   own full-screen passes (StarlitFullScreenFeature) and with URP's stock Full
//   Screen Pass feature, under several quality / MSAA / colour-depth settings, and
//   logs how far the pictures differ next to the frame-to-frame noise floor.
//   Result lines: "[Starlit Diag] COMPARE".
//
//   -starlitTour (with -starlitDiag): the release check. Photographs the main menu,
//   the Settings screen and every zone of the voyage with the game's own screenshot
//   (exactly what the player sees), then the last zone's guardian (calmed at once) and
//   the loop back round, counts every error, exception and failed assertion the game
//   logged, and quits. Result line: "[Starlit Diag] TOUR RESULT".
//
//   -starlitSwap (with -starlitDiag): opens the "drop a card" screen with 3, 4 and 5
//   abilities held (Paper Double coming in) and photographs each, plain and with the
//   second held card selected, as swap_<n>.png and swap_<n>_hover.png next to Player.log.
//
//   -starlitHarbour (with -starlitDiag): opens the harbour on the main menu and photographs
//   each tab (harbour_0_upgrades, harbour_1_log, harbour_2_pact, harbour_3_shipyard, plus a node selected) next to
//   Player.log, then quits. It reads the player's own pearls and upgrades and changes nothing.
//
//   -starlitRogue (with -starlitDiag): jumps to Sunset Channel, starts the Rogue Wave and
//   photographs it every 0.7 s as rogue_<n>.png next to Player.log.
//
//   -starlitOrca (with -starlitDiag): jumps to Orca Strait, starts an orca hunt where every
//   attack is a tail slap, and photographs it every 0.25 s as orca_<n>.png (logging each
//   orca's position, depth and pitch, and any move too fast to be swimming).

#if UNITY_EDITOR || DEVELOPMENT_BUILD || STARLIT_DIAG
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Playables;

namespace StarlitTides
{
    public class StarlitDiagnostics : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitDiag") < 0) return;
            Application.runInBackground = true;   // finish even if another window is put in front
            var go = new GameObject("Starlit Diagnostics");
            DontDestroyOnLoad(go);
            go.AddComponent<StarlitDiagnostics>();
            Application.logMessageReceived += CountProblems;
        }

        // Every error / exception / assert logged while the diagnostics run.
        static int problemCount;
        static readonly List<string> problems = new List<string>();

        static void CountProblems(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            problemCount++;
            if (problems.Count < 12) problems.Add(type + ": " + message + (string.IsNullOrEmpty(stack) ? "" : " @ " + stack.Split('\n')[0]));
        }

        static void Log(string s) { Debug.Log("[Starlit Diag] " + s); }

        IEnumerator Tour()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            int shots = 0;
            System.Func<string, IEnumerator> shot = name => Capture(dir, name, () => shots++);
            UIManager ui = FindAnyObjectByType<UIManager>();

            foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>()) if (d.state == PlayState.Playing) d.Stop();
            yield return new WaitForSecondsRealtime(2f);
            yield return shot("tour_0_menu");
            if (ui != null)
            {
                ui.OpenSettings();
                yield return new WaitForSecondsRealtime(1.2f);
                yield return shot("tour_1_settings");
                SettingsView view = FindAnyObjectByType<SettingsView>();
                if (view != null && view.shadowsDropdown != null)
                {
                    // A pending change (not applied): the APPLY button lights up.
                    view.shadowsDropdown.value = 0;
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return shot("tour_2_settings_pending");
                }
                ui.CloseSettings();   // (drops the pending change)
                yield return new WaitForSecondsRealtime(0.8f);
            }

            // PLAY, the way a player starts (fade, intro); the intro is skipped to save time.
            if (ui != null) ui.Play();
            yield return new WaitForSecondsRealtime(1.5f);
            float wait = 0f;
            while (GameManager.Instance != null && !GameManager.Instance.IsPlaying && wait < 12f)
            {
                foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>()) if (d.state == PlayState.Playing) d.time = d.duration - 0.05;
                wait += 0.25f;
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) { Log("intro didn't hand over: starting the run directly"); GameManager.Instance.StartRun(); }
            yield return new WaitForSecondsRealtime(1f);
            VoyageDirector voyage = VoyageDirector.Instance;
            int zones = voyage != null ? voyage.zones.Length : 1;
            for (int z = 0; z < zones; z++)
            {
                if (voyage != null && z > 0) voyage.DebugJumpToZone(z);
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 7f) { KeepAlive(); yield return null; }
                yield return shot("tour_zone" + (z + 1) + "_" + (voyage != null ? voyage.Current.name.Replace(' ', '_') : "zone"));
            }
            // The voyage's end: the last zone's guardian (photographed in its intro and first phase), calmed
            // at once, and the loop back round to the start of the next voyage.
            BossDirector bosses = BossDirector.Instance;
            if (voyage != null && bosses != null)
            {
                int last = voyage.ZoneIndex;
                voyage.DebugSkipToEnd(3f);
                float t1 = Time.realtimeSinceStartup;
                while (!bosses.Busy && Time.realtimeSinceStartup - t1 < 25f) { KeepAlive(); yield return null; }
                string boss = bosses.Current != null ? bosses.Current.GetType().Name : "none";
                Log("last zone's guardian: " + boss);
                if (bosses.Busy)
                {
                    float[] at = { 4.5f, 7.5f, 8.5f, 9.5f, 10.0f, 10.5f, 11.0f };
                    t1 = Time.realtimeSinceStartup;
                    for (int i = 0; i < at.Length; i++)
                    {
                        while (Time.realtimeSinceStartup - t1 < at[i]) { KeepAlive(); yield return null; }
                        yield return shot("tour_boss_" + boss + "_" + i);
                    }
                    bosses.AddCalm(1f, "tour");
                }
                t1 = Time.realtimeSinceStartup;
                while (voyage.ZoneIndex == last && Time.realtimeSinceStartup - t1 < 45f) { KeepAlive(); yield return null; }
                Log("after the last zone: " + voyage.Current.name + (voyage.ZoneIndex == last ? " (STUCK: no loop)" : " (looped)"));
                t1 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t1 < 6f) { KeepAlive(); yield return null; }
                yield return shot("tour_loop_" + voyage.Current.name.Replace(' ', '_'));
            }
            MemoryCensus();
            Log("TOUR RESULT: " + shots + " screenshots, " + problemCount + " errors/exceptions logged" + (problemCount == 0 ? " (clean)" : ""));
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        // ---------------------------------------------------------------- full-screen pass comparison

        IEnumerator Compare()
        {
            UIManager ui = FindAnyObjectByType<UIManager>();
            if (ui != null) ui.Play();
            yield return new WaitForSecondsRealtime(2f);
            foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>()) if (d.state == PlayState.Playing) d.Stop();
            float wait = 0f;
            while (GameManager.Instance != null && !GameManager.Instance.IsPlaying && wait < 10f) { wait += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) GameManager.Instance.StartRun();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { KeepAlive(); yield return null; }
            // Freeze everything that moves, so two frames can be compared pixel for pixel:
            // game time, the game's scripts (they drive the sea and sky clocks, lights and
            // the camera), the camera rig, particles, and the HUD (it animates in real time).
            Time.timeScale = 0f;
            foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>())
            {
                string ns = m.GetType().Namespace ?? "";
                if (m == this || m is FramePacer) continue;
                if (ns == "StarlitTides" || ns.StartsWith("Unity.Cinemachine")) m.enabled = false;
            }
            foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>()) ps.Pause(false);
            foreach (Canvas cv in FindObjectsByType<Canvas>()) if (cv.isRootCanvas) cv.enabled = false;
            // (Dithering adds fresh noise every frame.)
            var dither = Camera.main != null ? Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
            if (dither != null) dither.dithering = false;
            yield return new WaitForSecondsRealtime(0.5f);

            var camData = Camera.main != null ? Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
            SkyController sky = FindAnyObjectByType<SkyController>();
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            // quality level, MSAA samples, 64-bit colour, SMAA, god rays
            var configs = new (string name, int level, int msaa, bool hdr64, bool smaa, bool rays)[]
            {
                ("High SMAA 32-bit rays", 2, 1, false, true, true),
                ("High MSAA4x 64-bit rays", 2, 4, true, false, true),
                ("Low MSAA4x 64-bit", 0, 4, true, false, false),
                ("Medium MSAA2x 32-bit", 1, 2, false, false, false),
            };
            foreach (var c in configs)
            {
                QualitySettings.SetQualityLevel(Mathf.Min(c.level, QualitySettings.names.Length - 1), true);
                var asset = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                if (asset != null)
                {
                    asset.renderScale = 1f;
                    asset.msaaSampleCount = c.msaa;
                    asset.hdrColorBufferPrecision = c.hdr64 ? UnityEngine.Rendering.Universal.HDRColorBufferPrecision._64Bits : UnityEngine.Rendering.Universal.HDRColorBufferPrecision._32Bits;
                }
                if (Camera.main != null) Camera.main.allowMSAA = c.msaa > 1;
                if (camData != null) camData.antialiasing = c.smaa ? UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing : UnityEngine.Rendering.Universal.AntialiasingMode.None;
                if (sky != null) sky.godRayQuality = c.rays ? 1f : 0f;
                if (c.level == 0) Shader.EnableKeyword("STARLIT_QUALITY_LOW"); else Shader.DisableKeyword("STARLIT_QUALITY_LOW");

                Texture2D a = null, b = null, again = null;
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Grab(t => a = t);
                UseStockPasses(true);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Grab(t => b = t);
                UseStockPasses(false);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Grab(t => again = t);
                Log("COMPARE " + c.name + ": ours vs URP stock " + Difference(a, b) + " | noise floor (ours twice) " + Difference(a, again));

                // GPU time per frame, uncapped, for the same frozen frame.
                int savedVSync = QualitySettings.vSyncCount, savedTarget = Application.targetFrameRate;
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                float oursMs = 0f, stockMs = 0f;
                yield return new WaitForSecondsRealtime(1f);
                yield return GpuTime(3f, v => oursMs = v);
                UseStockPasses(true);
                yield return new WaitForSecondsRealtime(1f);
                yield return GpuTime(3f, v => stockMs = v);
                UseStockPasses(false);
                QualitySettings.vSyncCount = savedVSync; Application.targetFrameRate = savedTarget;
                Log("COMPARE " + c.name + " GPU: ours " + oursMs.ToString("0.00") + " ms, URP stock " + stockMs.ToString("0.00") + " ms per frame");
                string file = c.name.Replace(' ', '_');
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "compare_" + file + "_ours.png"), a.EncodeToPNG());
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "compare_" + file + "_stock.png"), b.EncodeToPNG());
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "compare_" + file + "_ours_again.png"), again.EncodeToPNG());
                Destroy(a); Destroy(b); Destroy(again);
            }
            Log("COMPARE done, " + problemCount + " errors/exceptions logged");
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        static IEnumerator GpuTime(float seconds, System.Action<float> done)
        {
            var timings = new FrameTiming[1];
            double sum = 0; int n = 0;
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0) { sum += timings[0].gpuFrameTime; n++; }
            }
            done(n > 0 ? (float)(sum / n) : 0f);
        }

        static IEnumerator Grab(System.Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            done(ScreenCapture.CaptureScreenshotAsTexture());
        }

        static string Difference(Texture2D x, Texture2D y)
        {
            if (x == null || y == null || x.width != y.width || x.height != y.height) return "size mismatch";
            Color32[] p = x.GetPixels32(), q = y.GetPixels32();
            int max = 0; long sum = 0, over1 = 0, over3 = 0;
            for (int i = 0; i < p.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(p[i].r - q[i].r), Mathf.Max(Mathf.Abs(p[i].g - q[i].g), Mathf.Abs(p[i].b - q[i].b)));
                if (d > max) max = d;
                sum += d;
                if (d > 1) over1++;
                if (d > 3) over3++;
            }
            return "max " + max + "/255, mean " + (sum / (double)p.Length).ToString("0.000") + ", pixels off by >1: "
                   + (100.0 * over1 / p.Length).ToString("0.000") + "%, by >3: " + (100.0 * over3 / p.Length).ToString("0.000") + "%";
        }

        // Swaps the game's StarlitFullScreenFeatures for URP's stock Full Screen Pass
        // features set up the same way (and back), for the comparison.
        static readonly Dictionary<UnityEngine.Rendering.Universal.ScriptableRendererFeature, UnityEngine.Rendering.Universal.ScriptableRendererFeature> swapped =
            new Dictionary<UnityEngine.Rendering.Universal.ScriptableRendererFeature, UnityEngine.Rendering.Universal.ScriptableRendererFeature>();

        static void UseStockPasses(bool stock)
        {
            var asset = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (asset == null) return;
            var field = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var datas = field != null ? field.GetValue(asset) as UnityEngine.Rendering.Universal.ScriptableRendererData[] : null;
            if (datas == null) return;
            foreach (var data in datas)
            {
                if (data == null) continue;
                var list = data.rendererFeatures;
                for (int i = 0; i < list.Count; i++)
                {
                    if (stock && list[i] is StarlitFullScreenFeature own)
                    {
                        var f = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>();
                        f.name = own.name;
                        f.passMaterial = own.passMaterial;
                        f.passIndex = 0;
                        f.injectionPoint = (UnityEngine.Rendering.Universal.FullScreenPassRendererFeature.InjectionPoint)own.injectionPoint;
                        f.fetchColorBuffer = true;
                        f.requirements = own.kind == StarlitFullScreenFeature.Kind.Atmosphere
                            ? UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Color | UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Depth
                            : UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Color;
                        swapped[f] = own;
                        list[i] = f;
                    }
                    else if (!stock && list[i] != null && swapped.TryGetValue(list[i], out var original))
                    {
                        swapped.Remove(list[i]);
                        Destroy(list[i]);
                        list[i] = original;
                    }
                }
                data.SetDirty();
            }
        }

        static IEnumerator Capture(string dir, string name, System.Action counted)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
            counted();
            Log("screenshot " + name + ".png");
            yield return new WaitForSecondsRealtime(0.4f);
        }

        static string DisplayState(string label)
        {
            var b = new StringBuilder(label + ": ");
            b.Append("screen " + Screen.width + "x" + Screen.height + " mode " + Screen.fullScreenMode);
            Rect safe = Screen.safeArea;
            b.Append(" | safeArea " + safe.x + "," + safe.y + " " + safe.width + "x" + safe.height);
            b.Append(" | display system " + Display.main.systemWidth + "x" + Display.main.systemHeight + " rendering " + Display.main.renderingWidth + "x" + Display.main.renderingHeight);
            b.Append(" | currentRes " + Screen.currentResolution.width + "x" + Screen.currentResolution.height);
            DisplayInfo info = Screen.mainWindowDisplayInfo;
            b.Append(" | displayInfo " + info.width + "x" + info.height + " workArea " + info.workArea.width + "x" + info.workArea.height + "@" + info.workArea.x + "," + info.workArea.y);
            b.Append(" | windowPos " + Screen.mainWindowPosition);
            Resolution[] all = Screen.resolutions;
            if (all.Length > 0) b.Append(" | resolutions " + all.Length + ", largest " + all[all.Length - 1].width + "x" + all[all.Length - 1].height);
            return b.ToString();
        }

        IEnumerator Start()
        {
            // Let the first-launch auto-detect finish first (it measures the frame rate too).
            yield return new WaitForSecondsRealtime(3f);
            while (DisplayManager.Instance != null && DisplayManager.Instance.Detecting) yield return new WaitForSecondsRealtime(0.5f);
            Log(DisplayState("start"));
            Log("focused " + Application.isFocused + ", quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", resolution " + (DisplayManager.Instance != null ? DisplayManager.Instance.ResolutionLabel() : "?") + ", vSync " + QualitySettings.vSyncCount + ", targetFps " + Application.targetFrameRate);

            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitTour") >= 0) { yield return Tour(); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitCompare") >= 0) { yield return Compare(); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitHarbour") >= 0) { yield return HarbourShots(); yield break; }

            // -starlitPhone: zones 1, 4 and the last, then the cost of each feature at the phone's
            // own settings (not forced to High / 100%), uncapped at the screen's 120 Hz.
            bool phoneRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitPhone") >= 0;
            bool costOnly = phoneRun || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitCost") >= 0;
            bool zonesOnly = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitZones") >= 0;
            if (!costOnly && !zonesOnly) {
            // ---- 1. fullscreen modes ----
            Vector2Int native = DisplayManager.NativeSize();
            Screen.SetResolution(native.x, native.y, FullScreenMode.MaximizedWindow);
            yield return new WaitForSecondsRealtime(3f);
            Log(DisplayState("MaximizedWindow " + native.x + "x" + native.y));
            Screen.SetResolution(native.x, native.y, FullScreenMode.FullScreenWindow);
            yield return new WaitForSecondsRealtime(3f);
            Log(DisplayState("FullScreenWindow " + native.x + "x" + native.y));
            Rect safe = Screen.safeArea;
            if (safe.height > 0 && (int)safe.height != native.y)
            {
                Screen.SetResolution((int)safe.width, (int)safe.height, FullScreenMode.FullScreenWindow);
                yield return new WaitForSecondsRealtime(3f);
                Log(DisplayState("FullScreenWindow safeArea " + (int)safe.width + "x" + (int)safe.height));
            }
            if (DisplayManager.Instance != null) DisplayManager.Instance.SetFullscreen(true);
            yield return new WaitForSecondsRealtime(3f);
            Log(DisplayState("game's own fullscreen"));
            }

            // ---- 2. frame rate through the voyage ----
            UIManager ui = FindAnyObjectByType<UIManager>();
            if (ui != null) ui.Play();
            yield return new WaitForSecondsRealtime(2f);
            foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>()) if (d.state == PlayState.Playing) d.Stop();
            float wait = 0f;
            while (GameManager.Instance != null && !GameManager.Instance.IsPlaying && wait < 10f) { wait += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) GameManager.Instance.StartRun();

            VoyageDirector voyage = VoyageDirector.Instance;
            int zones = voyage != null ? voyage.zones.Length : 1;
            MemoryCensus();

            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitSwap") >= 0) { yield return SwapShots(); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitRogue") >= 0) { yield return RogueShots(); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitOrca") >= 0) { yield return OrcaShots(); yield break; }

            // -starlitNatural: sail the end of Lantern Bay, cross into Glow Reef the normal way,
            // wait for its real jellyfish bloom and photograph it (the case players saw magenta in).
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitNatural") >= 0)
            {
                string logDir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
                yield return new WaitForSecondsRealtime(4f);
                if (voyage != null) voyage.DebugSkipToEnd(10f);
                float waitStart = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - waitStart < 40f && !(EncounterDirector.Instance != null && EncounterDirector.Instance.CurrentEncounter == EncounterKind.JellyBloom))
                { KeepAlive(); yield return null; }
                Log("bloom started: " + (EncounterDirector.Instance != null ? EncounterDirector.Instance.CurrentEncounter.ToString() : "?") + " zone " + (voyage != null ? voyage.Current.name : "?"));
                for (int shot = 0; shot < 5; shot++)
                {
                    float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < 1.6f) { KeepAlive(); yield return null; }
                    int jellies = 0, shown = 0;
                    foreach (DriftingObject d in DriftingObject.Active)
                    {
                        if (!(d is Jellyfish)) continue;
                        jellies++;
                        foreach (Renderer r in d.GetComponentsInChildren<Renderer>(true))
                        {
                            Material m = r.sharedMaterial;
                            if (shown < 6)
                                Log("   " + d.name + "/" + r.name + " vis " + r.isVisible + " mat " + (m != null ? m.name : "NULL") + " shader " + (m != null && m.shader != null ? m.shader.name + " ok " + m.shader.isSupported : "NULL")
                                    + " tex " + (m != null && m.HasProperty("_MainTex") ? (m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "MISSING") : "-")
                                    + " pos " + d.transform.position.ToString("F1") + " scale " + r.transform.lossyScale.ToString("F2"));
                        }
                        shown++;
                    }
                    string path = System.IO.Path.Combine(logDir, "natural_" + shot + ".png");
                    ScreenCapture.CaptureScreenshot(path);
                    Log("screenshot natural_" + shot + " with " + jellies + " jellyfish");
                }
                Log("done");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }

            // -starlitShot: jellyfish right in front of the boat, photographed by the game itself.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitShot") >= 0)
            {
                yield return new WaitForSecondsRealtime(3f);
                // The boat's wake: sailing straight, then a hard sideways shove (turn spray).
                {
                    string logDir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(logDir, "wake_straight.png"));
                    Log("screenshot wake_straight.png");
                    yield return new WaitForSecondsRealtime(1f);
                    if (BoatController.Instance != null) BoatController.Instance.Push(new Vector3(14f, 0f, 0f));
                    yield return new WaitForSecondsRealtime(0.45f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(logDir, "wake_turn.png"));
                    Log("screenshot wake_turn.png");
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                // Glow Reef with a full moon-jelly bloom ahead (the case that drew magenta squares).
                if (voyage != null) voyage.DebugJumpToZone(1);
                yield return new WaitForSecondsRealtime(2f);
                EncounterDirector bloomDirector = EncounterDirector.Instance;
                if (bloomDirector != null && bloomDirector.moonJelly != null)
                {
                    float boatZ0 = BoatController.Instance != null ? BoatController.Instance.transform.position.z : 0f;
                    for (int j = 0; j < 25; j++)
                    {
                        Vector3 p = new Vector3(Random.Range(-20f, 20f), 0f, boatZ0 + Random.Range(25f, 60f));
                        GameObject g = PoolManager.Spawn(bloomDirector.moonJelly, p, Quaternion.identity);
                        Jellyfish jf = g != null ? g.GetComponent<Jellyfish>() : null;
                        if (jf != null) jf.BeginDrift(new Vector3(0.8f, 0f, 0f));
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    string bloomPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.consoleLogPath), "jelly_bloom.png");
                    ScreenCapture.CaptureScreenshot(bloomPath);
                    Log("screenshot " + bloomPath);
                    yield return new WaitForSecondsRealtime(1f);
                }
                EncounterDirector enc = EncounterDirector.Instance;
                ObstacleSpawner spawner = FindAnyObjectByType<ObstacleSpawner>();
                var shotPrefabs = new List<GameObject>();
                if (enc != null) { shotPrefabs.Add(enc.moonJelly); shotPrefabs.Add(enc.lionsMane); }
                if (spawner != null) foreach (GameObject g in spawner.jellyfishPrefabs) shotPrefabs.Add(g);
                string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
                for (int shot = 0; shot < 2; shot++)
                {
                    float bz = BoatController.Instance != null ? BoatController.Instance.transform.position.z : 0f;
                    float x = -6f;
                    foreach (GameObject prefab in shotPrefabs)
                    {
                        if (prefab == null) continue;
                        GameObject go = PoolManager.Spawn(prefab, new Vector3(x, 0f, bz + 14f), Quaternion.identity);
                        Log("shot spawn " + prefab.name + " at x " + x + " active " + (go != null && go.activeInHierarchy));
                        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            Material m = r.sharedMaterial;
                            string tex = m != null && m.HasProperty("_MainTex") ? (m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "MISSING") : "-";
                            Log("   " + r.name + " enabled " + r.enabled + " material " + (m != null ? m.name : "NULL") + " shader " + (m != null ? m.shader.name + " supported " + m.shader.isSupported : "none") + " texture " + tex);
                        }
                        x += 6f;
                    }
                    yield return new WaitForSecondsRealtime(0.6f);
                    string path = System.IO.Path.Combine(dir, "jelly_shot_" + shot + ".png");
                    ScreenCapture.CaptureScreenshot(path);
                    Log("screenshot " + path);
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                Log("done");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
            for (int z = costOnly && !phoneRun ? zones - 1 : 0; z < zones; z++)
            {
                if (phoneRun && z != 0 && z != Mathf.Min(3, zones - 1) && z != zones - 1) continue;
                // Uncapped, so the timings show the real work (a capped Apple GPU clocks down and stretches it).
                if (phoneRun) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = Application.isMobilePlatform ? 120 : -1; }
                if (zonesOnly && voyage != null && z > 0)
                {
                    // A real transition: skip to 8 s before the border and sail across it.
                    voyage.DebugSkipToEnd(8f);
                    StartCoroutine(TraceTransition(16f, "zone " + (z + 1)));
                    yield return Measure(16f, "zone " + (z + 1) + " TRANSITION");
                    // A zone with a guardian holds at its end until it is calmed: calm it at once and sail on.
                    float hold = Time.realtimeSinceStartup;
                    while (voyage.ZoneIndex != z && Time.realtimeSinceStartup - hold < 40f)
                    {
                        if (BossDirector.Instance != null && BossDirector.Instance.Busy) BossDirector.Instance.AddCalm(1f, "diag");
                        KeepAlive();
                        yield return null;
                    }
                    if (voyage.ZoneIndex != z) { Log("zone " + (z + 1) + " never came: jumping"); voyage.DebugJumpToZone(z); }
                }
                else if (voyage != null && z > 0) voyage.DebugJumpToZone(z);
                yield return new WaitForSecondsRealtime(zonesOnly ? 0f : 3f);   // let the zone's look and first encounter arrive
                yield return Measure(zonesOnly ? 8f : 4f, "zone " + (z + 1) + " " + (voyage != null ? voyage.zones[z].name : ""));
            }

            if (zonesOnly) { Log("done"); yield return new WaitForSecondsRealtime(0.5f); Application.Quit(); yield break; }
            // ---- 3. what costs the most: uncapped (vSync off), High, native, Aurora Deep ----
            // Each feature is measured against a fresh baseline right before it (the
            // GPU clock wanders), and twice, to see through the noise.
            int savedVSync = QualitySettings.vSyncCount, savedTarget = Application.targetFrameRate;
            if (!phoneRun) QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            var asset = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (asset != null && !phoneRun) asset.renderScale = 1f;
            if (phoneRun && voyage != null) { voyage.DebugJumpToZone(0); yield return new WaitForSecondsRealtime(4f); }   // the heaviest zone
            if (phoneRun) Log("phone settings: " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", render scale " + (asset != null ? asset.renderScale.ToString("0.00") : "?")
                              + ", screen " + Screen.width + "x" + Screen.height + ", msaa " + (asset != null ? asset.msaaSampleCount : 0));
            var tests = new List<KeyValuePair<string, System.Action<bool>>>();
            OceanController ocean = OceanController.Instance;
            Renderer oceanRenderer = null;
            if (ocean != null && ocean.oceanMaterial != null)
                foreach (Renderer r in FindObjectsByType<Renderer>()) if (r.sharedMaterial == ocean.oceanMaterial) { oceanRenderer = r; break; }
            if (oceanRenderer != null) tests.Add(new KeyValuePair<string, System.Action<bool>>("ocean", on => oceanRenderer.enabled = on));
            if (ocean != null && ocean.oceanMaterial != null)
                tests.Add(new KeyValuePair<string, System.Action<bool>>("ocean high detail (LOW keyword on)", on => { if (on) Shader.DisableKeyword("STARLIT_QUALITY_LOW"); else Shader.EnableKeyword("STARLIT_QUALITY_LOW"); }));
            if (asset != null)
                foreach (var f in Features(asset)) { var ff = f; tests.Add(new KeyValuePair<string, System.Action<bool>>(f.name, on => ff.SetActive(on))); }
            var camData = Camera.main != null ? Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
            if (camData != null) tests.Add(new KeyValuePair<string, System.Action<bool>>("post-processing", on => camData.renderPostProcessing = on));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("sea scenery", on => { foreach (DriftingObject d in DriftingObject.Active) if (d is SeaDecor) foreach (Renderer r in d.GetComponentsInChildren<Renderer>()) r.enabled = on; }));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("lane objects (orbs, rocks, creatures)", on => { foreach (DriftingObject d in DriftingObject.Active) if (!(d is SeaDecor)) foreach (Renderer r in d.GetComponentsInChildren<Renderer>()) r.enabled = on; }));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("particles", on => { foreach (ParticleSystemRenderer r in FindObjectsByType<ParticleSystemRenderer>()) r.enabled = on; }));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("terrain (coast, grass)", on => { foreach (Terrain tr in Terrain.activeTerrains) { tr.drawHeightmap = on; tr.drawTreesAndFoliage = on; } }));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("grass only", on => { foreach (Terrain tr in Terrain.activeTerrains) tr.drawTreesAndFoliage = on; }));
            var pointLights = new List<Light>();
            foreach (Light l in FindObjectsByType<Light>()) if (l.type != LightType.Directional && l.enabled) pointLights.Add(l);
            tests.Add(new KeyValuePair<string, System.Action<bool>>("point / spot lights (" + pointLights.Count + ")", on => { foreach (Light l in pointLights) if (l != null) l.enabled = on; }));
            if (camData != null) tests.Add(new KeyValuePair<string, System.Action<bool>>("shadows", on => camData.renderShadows = on));
            var meshes = new List<Renderer>();
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>()) if (r.enabled && r.isVisible && r.gameObject.isStatic) meshes.Add(r);
            tests.Add(new KeyValuePair<string, System.Action<bool>>("static scenery meshes (" + meshes.Count + ")", on => { foreach (Renderer r in meshes) if (r != null) r.enabled = on; }));
            tests.Add(new KeyValuePair<string, System.Action<bool>>("sky", on => { if (Camera.main != null) Camera.main.clearFlags = on ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor; }));
            GameManager gm = GameManager.Instance;
            for (int round = 0; round < (costOnly ? 1 : 2); round++)
                foreach (var t in tests)
                {
                    QualitySettings.vSyncCount = 0; Application.targetFrameRate = Application.isMobilePlatform ? 120 : -1;   // (-1 is 30 fps on a phone)
                    if (gm != null) gm.Pause();   // freeze the scene so both readings see the same thing
                    yield return new WaitForSecondsRealtime(0.6f);
                    float baseFps = 0f, offFps = 0f;
                    yield return MeasureAvg(3f, v => baseFps = v);
                    t.Value(false);
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return MeasureAvg(3f, v => offFps = v);
                    t.Value(true);
                    float ms = 1000f / Mathf.Max(1f, baseFps) - 1000f / Mathf.Max(1f, offFps);
                    Log("COST " + t.Key + ": " + ms.ToString("0.0") + " ms (with " + baseFps.ToString("0.0") + " fps, without " + offFps.ToString("0.0") + " fps)");
                }
            if (gm != null) gm.Resume();
            QualitySettings.vSyncCount = savedVSync; Application.targetFrameRate = savedTarget;
            if (DisplayManager.Instance != null) DisplayManager.Instance.ApplyRenderScale();

            Log("done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        // Every half second: how the zone change is going (all values should glide, not jump).
        IEnumerator TraceTransition(float seconds, string label)
        {
            float end = Time.realtimeSinceStartup + seconds;
            var line = new StringBuilder(label + " glide:");
            while (Time.realtimeSinceStartup < end)
            {
                VoyageDirector v = VoyageDirector.Instance;
                SkyController sky = SkyController.Instance;
                float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 0f;
                line.Append(" [" + (v != null ? v.Current.name.Split(' ')[0] : "?") + " tide " + tide.ToString("0.0")
                    + " fov+" + (SpeedFx.Instance != null ? SpeedFx.Instance.FovBoost : 0f).ToString("0.0")
                    + " sunset " + (sky != null ? sky.sunset : 0f).ToString("0.00")
                    + " storm " + (sky != null ? sky.storm : 0f).ToString("0.00")
                    + " aurora " + (sky != null ? sky.aurora : 0f).ToString("0.00") + "]");
                yield return new WaitForSecondsRealtime(1f);
            }
            Log(line.ToString());
        }

        // What is actually in memory, by kind, and the biggest single items.
        static void MemoryCensus()
        {
            var biggest = new List<KeyValuePair<long, string>>();
            void Sum<T>(string label) where T : Object
            {
                long total = 0; int count = 0;
                foreach (T o in Resources.FindObjectsOfTypeAll<T>())
                {
                    long b = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o);
                    total += b; count++;
                    biggest.Add(new KeyValuePair<long, string>(b, typeof(T).Name + " '" + o.name + "'"));
                }
                Log("census " + label + ": " + count + " objects, " + (total >> 20) + " MB");
            }
            Sum<RenderTexture>("render textures");
            Sum<Texture2D>("textures");
            Sum<Cubemap>("cubemaps");
            Sum<Texture3D>("3D textures");
            Sum<Mesh>("meshes");
            Sum<AudioClip>("audio clips");
            Sum<Shader>("shaders");
            Sum<Material>("materials");
            Sum<TerrainData>("terrain data");
            biggest.Sort((x, y) => y.Key.CompareTo(x.Key));
            for (int i = 0; i < Mathf.Min(12, biggest.Count); i++) Log("census biggest: " + (biggest[i].Key >> 20) + " MB " + biggest[i].Value);
        }

        static IEnumerator MeasureAvg(float seconds, System.Action<float> done)
        {
            int frames = 0;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) { yield return null; frames++; }
            done(frames / Mathf.Max(0.001f, Time.realtimeSinceStartup - start));
        }

        IEnumerator Measure(float seconds, string label)
        {
            var frames = new List<float>();
            var gameSteps = new List<float>();
            double cpuSum = 0, gpuSum = 0, mainSum = 0, waitSum = 0, renderSum = 0; int timed = 0;
            var spikes = new StringBuilder();
            int spikeCount = 0;
            float start = Time.realtimeSinceStartup;
            float end = start + seconds;
            var timings = new FrameTiming[1];
            while (Time.realtimeSinceStartup < end)
            {
                KeepAlive();
                float before = Time.realtimeSinceStartup;
                yield return null;
                float dt = Time.realtimeSinceStartup - before;   // real time (FramePacer may lock the game clock)
                frames.Add(dt);
                gameSteps.Add(Time.deltaTime);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
                {
                    cpuSum += timings[0].cpuFrameTime; gpuSum += timings[0].gpuFrameTime; mainSum += timings[0].cpuMainThreadFrameTime; timed++;
                    waitSum += timings[0].cpuMainThreadPresentWaitTime; renderSum += timings[0].cpuRenderThreadFrameTime;
                }
                if (dt > 0.024f)
                {
                    spikeCount++;
                    if (spikeCount <= 12)
                        spikes.Append(" [" + (Time.realtimeSinceStartup - start).ToString("0.0") + "s " + (dt * 1000f).ToString("0") + "ms gpu "
                            + timings[0].gpuFrameTime.ToString("0.0") + " main " + timings[0].cpuMainThreadFrameTime.ToString("0.0")
                            + " " + (EncounterDirector.Instance != null && EncounterDirector.Instance.CurrentEncounter.HasValue ? EncounterDirector.Instance.CurrentEncounter.Value.ToString() : "-") + "]");
                }
            }
            if (timed > 0)
                Log(label + " timing: cpu frame " + (cpuSum / timed).ToString("0.0") + " ms, main thread " + (mainSum / timed).ToString("0.0") + " ms (present wait " + (waitSum / timed).ToString("0.0")
                    + ", render thread " + (renderSum / timed).ToString("0.0") + "), gpu " + (gpuSum / timed).ToString("0.0")
                    + " ms; " + spikeCount + " frames over 24 ms" + spikes);
            else Log(label + ": " + spikeCount + " frames over 24 ms (no GPU timing available)" + spikes);
            // How even the game's own time steps are (what decides smooth motion on screen).
            float stepMean = 0f; foreach (float g in gameSteps) stepMean += g; stepMean /= Mathf.Max(1, gameSteps.Count);
            float stepVar = 0f; foreach (float g in gameSteps) stepVar += (g - stepMean) * (g - stepMean);
            float stepJitter = Mathf.Sqrt(stepVar / Mathf.Max(1, gameSteps.Count)) * 1000f;
            float realMean = 0f; foreach (float f in frames) realMean += f; realMean /= Mathf.Max(1, frames.Count);
            float realVar = 0f; foreach (float f in frames) realVar += (f - realMean) * (f - realMean);
            Log(label + " pacing: game step jitter " + stepJitter.ToString("0.00") + " ms, real frame jitter " + (Mathf.Sqrt(realVar / Mathf.Max(1, frames.Count)) * 1000f).ToString("0.00")
                + " ms, clock locked " + FramePacer.Locked);
            frames.Sort();
            float sum = 0f; foreach (float f in frames) sum += f;
            float avg = frames.Count / Mathf.Max(0.001f, sum);
            float median = 1f / frames[frames.Count / 2];
            float low1 = 1f / frames[Mathf.Min(frames.Count - 1, (int)(frames.Count * 0.99f))];
            int creatures = 0, total = 0;
            foreach (DriftingObject d in DriftingObject.Active) { total++; if (d is SeaCreature || d is Jellyfish) creatures++; }
            Log(label + " memory: Unity allocated " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB, reserved " + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20)
                + " MB, scripts heap " + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20) + "/" + (UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20) + " MB, graphics driver " + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20) + " MB");
            Log(label + ": avg " + avg.ToString("0.0") + " fps, median " + median.ToString("0.0") + ", 1% low " + low1.ToString("0.0")
                + " (" + frames.Count + " frames, " + total + " drifting objects, " + creatures + " creatures)");
        }

        static List<UnityEngine.Rendering.Universal.ScriptableRendererFeature> Features(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset asset)
        {
            var list = new List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
            var field = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var datas = field != null ? field.GetValue(asset) as UnityEngine.Rendering.Universal.ScriptableRendererData[] : null;
            if (datas != null) foreach (var d in datas) if (d != null) foreach (var f in d.rendererFeatures) if (f != null && !list.Contains(f)) list.Add(f);
            return list;
        }

        // Keep the light up so the run lasts through every zone.
        IEnumerator OrcaShots()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            yield return new WaitForSecondsRealtime(2f);
            VoyageDirector voyage = VoyageDirector.Instance;
            if (voyage != null) voyage.DebugJumpToZone(3);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { KeepAlive(); yield return null; }
            SeaCreature.DebugForceTailSlap = true;
            if (EncounterDirector.Instance != null) EncounterDirector.Instance.DebugStart(EncounterKind.OrcaHunt);
            var last = new Dictionary<SeaCreature, Vector3>();
            int shot = 0, jumps = 0;
            // -starlitNoShots: log only (screenshots slow the frame rate, which hides small jumps).
            bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitNoShots") < 0;
            float biggest = 0f, biggestDt = 0f, fastest = 0f;
            float next = Time.realtimeSinceStartup, end = Time.realtimeSinceStartup + 22f;
            while (Time.realtimeSinceStartup < end)
            {
                KeepAlive();
                // An orca moving faster than any orca swims (45 m/s past the water, 2 m at least) is a jump.
                foreach (SeaCreature c in FindObjectsByType<SeaCreature>())
                {
                    if (c.behaviour != SeaCreature.Behaviour.OrcaHunt || !c.gameObject.activeInHierarchy) continue;
                    Vector3 p = c.transform.position;
                    Vector3 was;
                    if (last.TryGetValue(c, out was))
                    {
                        Vector3 d = p - was; d.z += SeaEventDirector.Tide * Time.deltaTime;
                        if (d.magnitude > biggest) { biggest = d.magnitude; biggestDt = Time.deltaTime; }
                        fastest = Mathf.Max(fastest, d.magnitude / Mathf.Max(Time.deltaTime, 1e-4f));
                        if (d.magnitude > 0.5f && d.magnitude / Mathf.Max(Time.deltaTime, 1e-4f) > 40f)
                            Log("orca FAST " + c.name + " " + d.ToString("F2") + " in " + (Time.deltaTime * 1000f).ToString("F0") + " ms at " + p.ToString("F1") + " " + c.DebugState);
                        if (d.magnitude > Mathf.Max(2f, 45f * Time.deltaTime)) { jumps++; Log("orca JUMP " + d.magnitude.ToString("F1") + " m in one frame at " + p.ToString("F1")); }
                    }
                    last[c] = p;
                }
                if (Time.realtimeSinceStartup >= next)
                {
                    next += 0.25f;
                    if (shots) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "orca_" + shot.ToString("000") + ".png"));
                    var b = new StringBuilder("orca_" + shot.ToString("000") + ":");
                    foreach (SeaCreature c in FindObjectsByType<SeaCreature>())
                        if (c.behaviour == SeaCreature.Behaviour.OrcaHunt && c.gameObject.activeInHierarchy)
                            b.Append("  " + c.name + " " + c.transform.position.ToString("F1") + " pitch " + (-Mathf.DeltaAngle(0f, c.transform.eulerAngles.x)).ToString("F0"));
                    Log(b.ToString());
                    shot++;
                }
                yield return null;
            }
            SeaCreature.DebugForceTailSlap = false;
            Log("ORCA DONE, jumps " + jumps + ", biggest move in one frame " + biggest.ToString("F2") + " m (frame " + (biggestDt * 1000f).ToString("F0") + " ms), fastest " + fastest.ToString("F1") + " m/s, problems " + problemCount);
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        IEnumerator RogueShots()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            yield return new WaitForSecondsRealtime(2f);
            VoyageDirector voyage = VoyageDirector.Instance;
            if (voyage != null) voyage.DebugJumpToZone(2);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { KeepAlive(); yield return null; }
            if (SeaEventDirector.Instance != null) SeaEventDirector.Instance.DebugStart("Sunset Channel", 0);
            for (int shot = 0; shot < 22; shot++)
            {
                float t1 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t1 < 0.7f) { KeepAlive(); yield return null; }
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "rogue_" + shot.ToString("00") + ".png"));
            }
            Log("ROGUE DONE in " + (voyage != null ? voyage.Current.name : "?") + ", problems " + problemCount);
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        IEnumerator HarbourShots()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>()) if (d.state == PlayState.Playing) d.Stop();
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "harbour_menu.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            HarbourView view = HarbourView.Instance;
            if (view == null) { Log("HARBOUR: no HarbourView"); Application.Quit(); yield break; }
            view.Open();
            string[] names = { "harbour_0_upgrades", "harbour_1_log", "harbour_2_pact", "harbour_3_shipyard" };
            for (int t = 0; t < names.Length; t++)
            {
                view.DebugTab(t);
                yield return new WaitForSecondsRealtime(1.2f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, names[t] + ".png"));
                yield return new WaitForSecondsRealtime(0.5f);
                if (t == 0)
                {
                    view.DebugSelect(3);
                    yield return new WaitForSecondsRealtime(0.8f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "harbour_0_upgrades_selected.png"));
                    yield return new WaitForSecondsRealtime(0.5f);
                }
            }
            Log("HARBOUR DONE, pearls " + Pearls.Total + ", invested " + Harbour.Invested + ", problems " + problemCount);
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        IEnumerator SwapShots()
        {
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            yield return new WaitForSecondsRealtime(3f);
            if (GameManager.Instance != null) GameManager.Instance.BeginLevelUp();
            string[] ids = { "wisp_orbit", "lantern_flare", "bubble_shield", "starcall", "moonbeam" };
            Card incoming = Cards.Find("paper_double");
            CardPickView view = CardPickView.Instance;
            for (int n = 3; n <= 5 && view != null && incoming != null; n++)
            {
                RunCards.Clear();
                var held = new List<Card>();
                for (int i = 0; i < n; i++)
                {
                    Card c = Cards.Find(ids[i]);
                    if (c == null) continue;
                    for (int r = 0; r <= i % 3; r++) RunCards.Take(c);
                    held.Add(c);
                }
                view.OpenReplace(incoming, held, _ => { }, () => { });
                yield return new WaitForSecondsRealtime(1.6f);
                view.DebugSelect(-1);
                yield return new WaitForSecondsRealtime(0.3f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "swap_" + n + ".png"));
                yield return new WaitForSecondsRealtime(0.4f);
                view.DebugSelect(1);
                yield return new WaitForSecondsRealtime(0.8f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "swap_" + n + "_hover.png"));
                Log("screenshot swap_" + n + " and swap_" + n + "_hover");
                yield return new WaitForSecondsRealtime(0.4f);
            }
            Log("SWAP DONE, problems " + problemCount);
            foreach (string p in problems) Log("   " + p);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        static void KeepAlive()
        {
            BoatController boat = BoatController.Instance;
            RunGuard.MarkPractice();
            RunModifiers.DamageTakenMul = 0f;   // deep zones hit an un-upgraded boat hard enough to end the tour
            if (boat != null && boat.lightMeter != null && boat.lightMeter.Value < 0.5f) boat.lightMeter.Add(0.5f);
        }
    }
}
#endif
