// PhoneProfile: the graphics choices made for phones and tablets.
//
// A phone's GPU is a fraction of a laptop's, its screen has ~3x the pixels per inch, and
// it throttles when it warms up. On a phone (or on a desktop build launched with
// -starlitPhoneProfile, to measure the phone setup on a Mac's GPU of the same kind):
//   - the first launch measures the phone and picks the quality and 3D resolution
//     (DisplayManager.PhoneDetectRoutine), preferring the higher quality preset over a
//     sharper picture; the phone's TIER (below) is only where that search starts
//   - the dynamic resolution keeps 60 fps in heavy moments by drawing fewer pixels, and keeps
//     the phone from getting so hot that it cuts the frame rate itself (PhoneHeat)
//   - HIGH quality is never trimmed: every option at its most, as on a desktop (100% 3D
//     resolution, MSAA 4x, Ultra shadows and reflections, full bloom, FSR when the dynamic
//     resolution is at work). Only that resolution gives way, never the effects.
//     Medium and Low get the phone trims (Trim): the plain upscale with no sharpening pass,
//     SMAA instead of MSAA (stair-steps show at half resolution), hard shadows, a quarter-size bloom and a half-size copy of the picture
//     for the sea's refraction, none of which shows much on a dense phone screen.
//
// Tiers, guessed once from the chip and memory:
//   High  recent flagships (iPhone 13 Pro and newer with 6 GB+, Snapdragon 8 Gen 2+, Immortalis)
//   Mid   most mid-range phones (Adreno 6xx / 7xx, Mali-G6x / G7x, older iPhones)
//   Low   older or budget phones (Adreno 5xx and lower, Mali-G5x and lower, PowerVR, < 4 GB)
// 60 fps is the target on every tier: if a phone still misses it with the dynamic resolution
// at its smallest, the smallest goes a step lower for the session (Lighten). The effects
// themselves are never switched off behind the player's back.

using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StarlitTides
{
    public static class PhoneProfile
    {
        public enum Level { Low = 0, Mid = 1, High = 2 }

        static int forced = -1;
        static int tier = -1;

        /// <summary>True on phones and tablets (or with -starlitPhoneProfile).</summary>
        public static bool Active
        {
            get
            {
                if (forced < 0) forced = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starlitPhoneProfile") >= 0 ? 1 : 0;
                return Application.isMobilePlatform || forced == 1;
            }
        }

        /// <summary>The phone's tier (High off phones). -starlitTier 0/1/2 overrides it, for testing.</summary>
        public static Level Tier
        {
            get
            {
                if (tier < 0)
                {
                    tier = (int)Guess();
                    string[] args = System.Environment.GetCommandLineArgs();
                    int i = System.Array.IndexOf(args, "-starlitTier");
                    if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int t)) tier = Mathf.Clamp(t, 0, 2);
                    if (Active)
                        Debug.Log("[Starlit Tides] Phone tier " + (Level)tier + " (" + SystemInfo.graphicsDeviceName + ", " + SystemInfo.systemMemorySize + " MB, " + SystemInfo.processorCount + " cores)");
                }
                return (Level)tier;
            }
        }

        static Level Guess()
        {
            if (!Application.isMobilePlatform) return Level.High;
            int ram = SystemInfo.systemMemorySize;
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();

            if (Application.platform == RuntimePlatform.IPhonePlayer)
                return ram >= 5500 ? Level.High : ram >= 3500 ? Level.Mid : Level.Low;

            Level byGpu = Level.Mid;
            int adreno = Number(gpu, "adreno");
            int mali = Number(gpu, "mali-g");
            if (gpu.Contains("immortalis") || gpu.Contains("xclipse 9")) byGpu = Level.High;
            else if (adreno > 0) byGpu = adreno >= 740 && adreno < 800 || adreno >= 830 ? Level.High : adreno >= 610 ? Level.Mid : Level.Low;
            else if (mali > 0) byGpu = mali >= 610 || mali == 68 || mali == 76 || mali == 77 || mali == 78 || mali == 57 && ram >= 6000 ? Level.Mid : Level.Low;
            else if (gpu.Contains("powervr")) byGpu = Level.Low;
            // Little memory means a budget phone whatever the chip.
            if (ram > 0 && ram < 3800) return Level.Low;
            if (ram > 0 && ram < 5800 && byGpu == Level.High) return Level.Mid;
            return byGpu;
        }

        // The first number after a word: "adreno (tm) 642l" -> 642, "mali-g78 mc14" -> 78.
        static int Number(string text, string word)
        {
            int at = text.IndexOf(word, System.StringComparison.Ordinal);
            if (at < 0) return 0;
            int i = at + word.Length;
            while (i < text.Length && !char.IsDigit(text[i])) { if (i - at - word.Length > 6) return 0; i++; }
            int n = 0;
            while (i < text.Length && char.IsDigit(text[i])) n = n * 10 + (text[i++] - '0');
            return n;
        }

        // ---------------------------------------------------------------- defaults

        // The defaults before the first launch's auto-detect (DisplayManager.PhoneDetectRoutine)
        // has measured the phone: the tier's starting guess. (Measured on an M4 Mac at phone
        // settings: Medium at 60% costs the GPU ~3x what Low at 50% does, mostly the sea's
        // per-pixel detail, so the guess matters on slower phones.)
        /// <summary>Default quality preset: High on the High tier, Medium on Mid, Low on Low (SettingsManager.Preset).</summary>
        public static int Quality { get { return Mathf.Min((int)Tier, QualitySettings.names.Length - 1); } }
        /// <summary>
        /// The phone trims apply: on a phone at Medium or Low quality. High quality is never trimmed.
        /// </summary>
        public static bool Trim
        {
            get
            {
                if (!Active) return false;
                SettingsManager s = SettingsManager.Instance;
                return s == null || s.QualityLevel < QualitySettings.names.Length - 1;
            }
        }
        /// <summary>The smallest fraction of the screen the dynamic resolution may draw (lower after Lighten).</summary>
        public static float DynamicFloor { get { return Lightened ? 0.34f : 0.4f; } }

        /// <summary>
        /// The fraction of the screen to draw the 3D at, kept to at least "lines" rows. A percentage alone
        /// is unfair to a 720p budget phone: half of its screen is only 360 rows, and 540 cost it no more
        /// than they cost a 1080p one.
        /// </summary>
        public static float AtLeast(float scale, float lines)
        {
            float rows = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
            return Mathf.Min(1f, Mathf.Max(scale, lines / rows));
        }
        public const float MinLines = 540f;
        /// <summary>The fewest rows in a heavy moment.</summary>
        public static float DynamicMinLines { get { return Lightened ? 360f : 430f; } }

        /// <summary>Set once this session's dynamic resolution has been allowed a step lower.</summary>
        public static bool Lightened { get; private set; }

        /// <summary>
        /// The phone misses 60 even at the dynamic resolution's smallest picture: let it go a
        /// step smaller, for this session only. False when it already has.
        /// </summary>
        public static bool Lighten()
        {
            if (!Active || Lightened) return false;
            Lightened = true;
            Debug.Log("[Starlit Tides] Holding 60 fps: the dynamic resolution may now go down to " + Mathf.RoundToInt(DynamicFloor * 100f) + "%.");
            return true;
        }

        static readonly System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        static readonly System.Reflection.FieldInfo OpaqueDownsampling = typeof(UniversalRenderPipelineAsset).GetField("m_OpaqueDownsampling", Private);
        static readonly System.Reflection.FieldInfo SoftShadows = typeof(UniversalRenderPipelineAsset).GetField("m_SoftShadowsSupported", Private);

        /// <summary>
        /// The URP asset choices URP keeps no public setter for, on the Medium and Low assets only
        /// (each quality level has its own asset, so High's stays whole). Players only: never
        /// saved into the project.
        /// </summary>
        public static void ApplyPipeline(UniversalRenderPipelineAsset asset)
        {
            if (!Trim || asset == null || Application.isEditor) return;
            if (OpaqueDownsampling != null) OpaqueDownsampling.SetValue(asset, Downsampling._2xBilinear);
            if (SoftShadows != null) SoftShadows.SetValue(asset, false);   // hard edges: soft ones take several samples a pixel
        }

        public static void ApplyBloom(Bloom bloom)
        {
            if (!Trim || bloom == null) return;
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
        }
    }
}
