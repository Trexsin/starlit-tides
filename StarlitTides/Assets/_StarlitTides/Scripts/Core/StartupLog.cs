// StartupLog: how long the game takes to come up, written to the player log
// (Xcode / devicectl console, adb logcat, Player.log) as "[Starlit Load]" lines:
// when the engine is ready, when the scene has loaded, the first frame, any
// frame slower than 0.1 s in the first 30 seconds, anything StartupLog.Slow is
// told about (pool prewarms over 30 ms), and how many errors were logged by then.

using UnityEngine;

namespace StarlitTides
{
    public class StartupLog : MonoBehaviour
    {
        const float Watch = 30f;
        static int errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BeforeScene()
        {
            errors = 0;
            Application.logMessageReceived += Count;
            Debug.Log("[Starlit Load] engine ready at " + Time.realtimeSinceStartup.ToString("0.00") + " s");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AfterScene()
        {
            Debug.Log("[Starlit Load] scene loaded at " + Time.realtimeSinceStartup.ToString("0.00") + " s");
            if (FindAnyObjectByType<StartupLog>() != null) return;
            GameObject go = new GameObject("Startup Log");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<StartupLog>();
        }

        static void Count(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        }

        /// <summary>Logs a startup step that took more than 30 ms (start = Time.realtimeSinceStartup before it).</summary>
        public static void Slow(string what, float start)
        {
            float ms = (Time.realtimeSinceStartup - start) * 1000f;
            if (ms > 30f && Time.realtimeSinceStartup < Watch) Debug.Log("[Starlit Load] " + what + ": " + ms.ToString("0") + " ms");
        }

        int frames;

        void Update()
        {
            frames++;
            float now = Time.realtimeSinceStartup;
            if (frames == 1) Debug.Log("[Starlit Load] first frame at " + now.ToString("0.00") + " s");
            else if (Time.unscaledDeltaTime > 0.1f) Debug.Log("[Starlit Load] slow frame at " + now.ToString("0.00") + " s: " + (Time.unscaledDeltaTime * 1000f).ToString("0") + " ms");
            if (now > Watch)
            {
                Debug.Log("[Starlit Load] " + frames + " frames in the first " + Watch.ToString("0") + " s, " + errors + " errors / exceptions logged");
                Application.logMessageReceived -= Count;
                Destroy(gameObject);
            }
        }
    }
}
