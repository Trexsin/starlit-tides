// Haptics: short vibrations for a few game events on phones (dash, hits, card picks).
// iPhone: the Taptic Engine through Plugins/iOS/StarlitHaptics.mm. Android: a short
// one-shot of the vibrator. Off in Settings > Vibration; nothing on desktop.

using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace StarlitTides
{
    public static class Haptics
    {
        public enum Kind { Light = 0, Medium = 1, Heavy = 2, Tick = 3 }

        static float lastAt = -1f;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void StarlitHaptic(int style);
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool androidFailed;
#endif

        public static void Play(Kind kind)
        {
            if (!Application.isMobilePlatform) return;
            if (SettingsManager.Instance != null && !SettingsManager.Instance.Vibration) return;
            // Never a buzz: at most one every 60 ms.
            if (Time.unscaledTime - lastAt < 0.06f) return;
            lastAt = Time.unscaledTime;
#if UNITY_IOS && !UNITY_EDITOR
            StarlitHaptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            Android(kind);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Android(Kind kind)
        {
            if (androidFailed) return;
            try
            {
                if (vibrator == null)
                {
                    using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                long ms = kind == Kind.Heavy ? 40 : kind == Kind.Medium ? 22 : 10;
                int amplitude = kind == Kind.Heavy ? 255 : kind == Kind.Medium ? 160 : 80;
                using (AndroidJavaClass effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (AndroidJavaObject oneShot = effect.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    vibrator.Call("vibrate", oneShot);
            }
            catch (System.Exception e)
            {
                androidFailed = true;
                Debug.LogWarning("Haptics: " + e.Message);
            }
        }

        // Referenced so Unity adds the VIBRATE permission to the Android manifest; never called.
        static void KeepVibratePermission() { Handheld.Vibrate(); }
#endif
    }
}
