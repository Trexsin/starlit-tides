// PhoneHeat: how warm the phone says it is.
//
// A phone that gets hot slows its GPU down, and an iPhone goes further: once iOS calls the
// heat "serious" it shows every game at 30 fps at most, however little there is to draw
// (measured on an iPhone 16 Pro Max: 30.0 fps in every zone and on every preset).
// So the way to stay at 60 is to never get that hot. DisplayManager draws a little smaller
// as soon as the phone reports Warm, which is well before that point; the effects stay on.
//
// iOS: NSProcessInfo.thermalState (Plugins/iOS/StarlitHeat.mm).
// Android 10+: PowerManager.getCurrentThermalStatus. Anything else always reads Cool.

using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace StarlitTides
{
    public static class PhoneHeat
    {
        public enum Level { Cool = 0, Warm = 1, Hot = 2, Critical = 3 }

        const float Every = 2f;   // seconds between looks
        static float nextLook = -1f;
        static Level level = Level.Cool;

        /// <summary>How warm the phone is right now (Cool on anything that can't say).</summary>
        public static Level Now
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                if (now < nextLook) return level;
                nextLook = now + Every;
                Level read = Read();
                if (read != level) Debug.Log("[Starlit Tides] The phone is now " + read);
                level = read;
                return level;
            }
        }

        /// <summary>The phone itself holds the screen at 30 fps now (an iPhone from Hot up).</summary>
        public static bool HeldAt30 { get { return Application.platform == RuntimePlatform.IPhonePlayer && Now >= Level.Hot; } }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int StarlitThermalState();

        static Level Read() { return (Level)Mathf.Clamp(StarlitThermalState(), 0, 3); }
#elif UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject power;
        static bool unavailable;

        // Android's scale is finer: 0 none, 1 light, 2 moderate, 3 severe, 4 and up critical.
        static Level Read()
        {
            if (unavailable) return Level.Cool;
            try
            {
                if (power == null)
                {
                    using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
                        if (version.GetStatic<int>("SDK_INT") < 29) { unavailable = true; return Level.Cool; }
                    using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                }
                int status = power.Call<int>("getCurrentThermalStatus");
                return status >= 4 ? Level.Critical : status == 3 ? Level.Hot : status >= 1 ? Level.Warm : Level.Cool;
            }
            catch (System.Exception) { unavailable = true; return Level.Cool; }
        }
#else
        static Level Read() { return Level.Cool; }
#endif
    }
}
