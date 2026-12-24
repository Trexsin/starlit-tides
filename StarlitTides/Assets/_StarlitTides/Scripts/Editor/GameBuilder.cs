// GameBuilder: builds the game from the Starlit Tides menu.
//   Starlit Tides > Build > Windows   -> Builds/Windows/StarlitTides.exe
//   Starlit Tides > Build > macOS     -> Builds/macOS/StarlitTides.app
//   Starlit Tides > Build > Android   -> Builds/Android/StarlitTides.apk (side-loadable test build)
//   Starlit Tides > Build > iOS       -> Builds/iOS (an Xcode project: open Unity-iPhone.xcodeproj, Run)
//     Batch: -teamId <Apple team> signs it automatically; -iosSimulator builds for the Simulator.
// The Windows build needs the "Windows Build Support (Mono)" module
// (Unity Hub > Installs > 6000.6.11f1 > Manage > Add modules).
//
// Release builds hold no testing shortcuts. Batch: -diagnostics compiles the -starlitDiag
// performance and release checks in (for measuring only, never for a release).

#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static class GameBuilder
    {
        /// <summary>Unique app ID (letters, digits and dots only, so it is valid on every platform).</summary>
        public const string BundleId = "com.starlittidesteam.starlittides";

        [MenuItem("Starlit Tides/Build/Windows", priority = 50)]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/StarlitTides.exe");
        }

        [MenuItem("Starlit Tides/Build/macOS", priority = 51)]
        public static void BuildMac()
        {
            Build(BuildTarget.StandaloneOSX, "Builds/macOS/StarlitTides.app");
        }

        [MenuItem("Starlit Tides/Build/Android", priority = 52)]
        public static void BuildAndroid()
        {
            Landscape();
            // The game stays inside the notch / camera cut-out.
            PlayerSettings.Android.renderOutsideSafeArea = false;
            // Even frame times on 90 / 120 Hz screens (Android's own frame pacing library).
            PlayerSettings.Android.optimizedFramePacing = true;
            // 64-bit ARM through IL2CPP: what every current phone runs (and what Google Play asks for).
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            // A plain .apk, signed with Unity's debug key: install it straight onto a phone.
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/StarlitTides.apk");
        }

        [MenuItem("Starlit Tides/Build/iOS", priority = 53)]
        public static void BuildIOS()
        {
            Landscape();
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.statusBarHidden = true;
            // Swipes from the screen edges steer the boat; iOS needs a second swipe to pull down
            // Control Center or go home. The HUD keeps clear of the Dynamic Island (SafeArea).
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            PlayerSettings.iOS.hideHomeButton = true;
            string[] args = System.Environment.GetCommandLineArgs();
            PlayerSettings.iOS.sdkVersion = args.Contains("-iosSimulator") ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;   // Apple-silicon Macs
            int team = System.Array.IndexOf(args, "-teamId");
            if (team >= 0 && team + 1 < args.Length)
            {
                PlayerSettings.iOS.appleDeveloperTeamID = args[team + 1];
                PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            }
            Build(BuildTarget.iOS, "Builds/iOS");
        }

        // IL2CPP turns the scripts into machine code. A Mono build ships them as Assembly-CSharp.dll,
        // which anyone can open, read and change. Mono only where this Unity can't do IL2CPP for the
        // target (Windows builds made on a Mac).
        static void ChooseBackend(BuildTarget target)
        {
            string engine = BuildPipeline.GetPlaybackEngineDirectory(target, BuildOptions.None);
            bool il2cpp = Directory.Exists(Path.Combine(engine, "Variations", "il2cpp"));
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, il2cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
            if (!il2cpp) Debug.LogWarning("[Starlit Tides] No IL2CPP module for " + target + ": building with Mono, whose scripts are easy to read and change.");
        }

        // Phones: landscape only, either way up.
        static void Landscape()
        {
            PlayerSettings.enableFrameTimingStats = true;   // CPU / GPU frame times for the diagnostics and the dynamic resolution
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        static void Build(BuildTarget target, string path)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                string module = target == BuildTarget.StandaloneWindows64 ? "Windows Build Support (Mono)" :
                                target == BuildTarget.Android ? "Android Build Support (with OpenJDK and SDK & NDK Tools)" :
                                target == BuildTarget.iOS ? "iOS Build Support" : "Mac Build Support";
                string message = "The build module for " + target + " isn't installed.\n\n" +
                                 "Unity Hub > Installs > " + Application.unityVersion + " > Manage > Add modules > " + module;
                if (Application.isBatchMode) Debug.LogError("[Starlit Tides] " + message);
                else EditorUtility.DisplayDialog("Starlit Tides", message, "OK");
                return;
            }

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[Starlit Tides] No scenes in File > Build Profiles. Add StarlitBay first.");
                return;
            }

            // Player settings for the final game.
            PlayerSettings.companyName = "Starlit Tides Team";
            PlayerSettings.productName = "Starlit Tides";
            // Our own bundle ID: the URP template's default is shared by every
            // project made from it, so macOS could confuse this app with another
            // Unity game (Finder/`open` launching the wrong one).
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, BundleId);
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, BundleId);
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = false;
            // No Unity splash: the game opens straight onto its own menu.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.012f, 0.018f, 0.055f);   // LoadingScreen's night colour (iOS ignores it: see IosLaunchScreen)
            if (group == BuildTargetGroup.Standalone) ChooseBackend(target);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = scenes;
            options.locationPathName = path;
            options.target = target;
            options.targetGroup = group;
            // Release player (no development build); LZ4HC packs the data
            // smaller and still loads fast. -cleanBuild skips cached results.
            options.options = BuildOptions.CompressWithLz4HC;
            if (System.Environment.GetCommandLineArgs().Contains("-cleanBuild"))
                options.options |= BuildOptions.CleanBuildCache;
            if (System.Environment.GetCommandLineArgs().Contains("-diagnostics"))
                options.extraScriptingDefines = new[] { "STARLIT_DIAG" };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Starlit Tides] Build succeeded: " + path + " (" + (summary.totalSize / (1024 * 1024)) + " MB, " + summary.totalTime.TotalSeconds.ToString("0") + " s)");
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(path);
            }
            else
            {
                Debug.LogError("[Starlit Tides] Build " + summary.result + " with " + summary.totalErrors + " errors. See the Console.");
            }
        }
    }
}
#endif
