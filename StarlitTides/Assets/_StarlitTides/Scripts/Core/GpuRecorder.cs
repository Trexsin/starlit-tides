// GpuRecorder: records every setup the game draws, for LoadingScreen to prepare at launch.
//
// Only in the editor, development builds and -diagnostics builds, and only when the game is
// started with the environment variable STARLIT_RECORD_GPU set to a quality preset (iOS gives
// apps no command line). Use a test install: it sets that preset.
//   SIMCTL_CHILD_STARLIT_RECORD_GPU=High xcrun simctl launch booted ...
// Record in the iOS Simulator: on a real iPhone the file came out empty, and the simulator's works there.
// It shows the menus, every zone with its newcomer, sea events and boss, every boat skin and form,
// every ability, and the other screens (~4 minutes), saves Documents/iOS_High.graphicsstate (Android_High on Android) and quits.
// docs/building.md has the whole recipe.

#if UNITY_EDITOR || DEVELOPMENT_BUILD || STARLIT_DIAG
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public class GpuRecorder : MonoBehaviour
    {
        public static bool Recording { get { return trace != null; } }

        static GraphicsStateCollection trace;
        static int level;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            trace = null;
            string preset = System.Environment.GetEnvironmentVariable("STARLIT_RECORD_GPU");
            if (string.IsNullOrEmpty(preset)) return;
            level = System.Array.IndexOf(QualitySettings.names, preset);
            if (level < 0) { Debug.LogError("[Starlit GPU] no quality preset called " + preset); return; }
            trace = new GraphicsStateCollection();
            Debug.Log("[Starlit GPU] recording " + preset + ": " + (trace.BeginTrace() ? "started" : "NOT SUPPORTED here"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (trace == null) return;
            GameObject go = new GameObject("GPU Recorder");
            DontDestroyOnLoad(go);
            go.AddComponent<GpuRecorder>();
        }

        IEnumerator Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            yield return null;
            SettingsManager.Instance.SetQuality(level);
            while (LoadingScreen.Covering || (DisplayManager.Instance != null && DisplayManager.Instance.Detecting)) yield return null;
            SettingsManager.Instance.SetQuality(level);   // (auto-detect may have picked another)
            yield return Wait(4f);   // the title screen, and ShaderWarmup's drawing

            UIManager ui = FindAnyObjectByType<UIManager>();
            ui.OpenSettings(); yield return Wait(1f);
            ui.CloseSettings(); ui.OpenHowToPlay(); yield return Wait(1f);
            ui.Show(UIManager.Screen.Menu);
            if (HarbourView.Instance != null)
            {
                HarbourView.Instance.Open();
                for (int tab = 0; tab < 4; tab++) { HarbourView.Instance.DebugTab(tab); yield return Wait(0.8f); }
                HarbourView.Instance.Close();
            }

            ui.Show(UIManager.Screen.None);
            GameManager.Instance.StartRun();
            VoyageDirector voyage = VoyageDirector.Instance;
            var abilities = new List<Card>();
            foreach (Card c in Cards.All) if (c.kind == CardKind.Ability || c.kind == CardKind.Evolution) abilities.Add(c);
            var looks = new List<(BoatSkin skin, int form)>();
            foreach (BoatSkin s in BoatSkins.All)
                for (int f = 1; f <= (SkinForms.Of(s) != null ? SkinForms.Highest : 1); f++) looks.Add((s, f));
            for (int z = 0; z < voyage.zones.Length; z++)
            {
                voyage.DebugJumpToZone(z);
                // A share of the abilities and boats in each zone, so all of them are seen by the last one.
                RunCards.Clear();
                for (int i = z; i < abilities.Count; i += voyage.zones.Length) RunCards.Take(abilities[i]);
                yield return Wait(3f);
                if (EncounterDirector.Instance != null) EncounterDirector.Instance.DebugStart(EncounterKind.MoonTerns + z % 7);
                for (int i = z; i < looks.Count; i += voyage.zones.Length)
                {
                    BoatSkins.Wear(looks[i].skin, looks[i].form);
                    yield return Wait(1f);
                    PressEverything();
                    yield return Wait(1.5f);
                }
                yield return Wait(4f);
                if (SeaEventDirector.Instance != null)
                    for (int e = 0; e < (z == 0 ? SeaEventDirector.Instance.DebugCount(voyage.Current.name) : z == voyage.zones.Length - 1 ? 3 : 2); e++) { SeaEventDirector.Instance.DebugStart(voyage.Current.name, e); yield return Wait(3.5f); }
                if (BossDirector.Instance != null) { BossDirector.Instance.DebugStart(z); yield return Wait(8f); BossDirector.Instance.DebugArm(); }
                Debug.Log("[Starlit GPU] " + voyage.Current.name + ": " + trace.totalGraphicsStateCount + " setups");
            }
            // The wave the Indigo rides (Wave Ride), which needs a voyage in that skin's form.
            GameObject wave = Resources.Load<GameObject>("BoatSkins/indigo_ridden_wave");
            if (wave != null && BoatController.Instance != null)
            {
                Destroy(Instantiate(wave, BoatController.Instance.transform.position + Vector3.forward * 6f, Quaternion.identity), 1f);
                yield return Wait(1f);
            }
            if (CardPickView.Instance != null)
            {
                List<Card> cards = new List<Card> { Cards.All[0], Cards.All[7], Cards.All[14] };
                GameManager.Instance.BeginLevelUp();
                CardPickView.Instance.Open(cards, 3, c => { });
                yield return Wait(2f);
            }
            ui.Show(UIManager.Screen.Pause); yield return Wait(1f);
            ui.Show(UIManager.Screen.GameOver); yield return Wait(2f);

            trace.EndTrace();
            string file = Path.Combine(Application.persistentDataPath, (Application.platform == RuntimePlatform.Android ? "Android_" : "iOS_") + QualitySettings.names[level] + ".graphicsstate");
            bool saved = trace.SaveToFile(file);
            Debug.Log("[Starlit GPU] " + (saved ? "saved " : "COULD NOT SAVE ") + file + ": " + trace.variantCount + " shader variants, " + trace.totalGraphicsStateCount + " setups");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        // A dash and every ability key, as if touched in the next frame.
        static void PressEverything()
        {
            TouchControls.DashFrame = Time.frameCount + 1;
            for (int i = 0; i < TouchControls.AbilityFrame.Length; i++) TouchControls.AbilityFrame[i] = Time.frameCount + 1;
        }

        // Keeps the boat alight, and takes the first card if a level-up or a route choice stops the voyage.
        static IEnumerator Wait(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                RunGuard.MarkPractice();
                GameManager game = GameManager.Instance;
                if (game != null && game.IsPlaying && game.lightMeter != null && game.lightMeter.Value < 0.6f) game.lightMeter.Add(0.5f);
                yield return null;
            }
        }
    }
}
#endif
