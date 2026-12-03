// RunSystems: adds the run's roguelite systems at runtime.
//
// These are pure code (no meshes or materials to generate), so instead of
// living in the scene file they are added whenever a scene with a GameManager
// loads, including after a retry reloads the scene:
//
//   AttackDirector + ThreatIndicators   how hard the creatures hunt, off-screen warning arrows
//   LevelSystem                         XP from orbs, levels, level-up flow
//   AbilitySystem                       the light abilities (cards)
//   CardPickView                        the "choose a card" screen
//   XpHud                               level and XP bar under the light meter, cards held

using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarlitTides
{
    public static class RunSystems
    {
        static bool installed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { installed = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!installed) { installed = true; SceneManager.sceneLoaded += (scene, mode) => Ensure(); }
            Ensure();
        }

        static void Ensure()
        {
            if (GameManager.Instance == null) return;

            if (AttackDirector.Instance == null)
            {
                GameObject go = new GameObject("Attack Director");
                go.AddComponent<AttackDirector>();
                go.AddComponent<ThreatIndicators>();
            }

            if (LevelSystem.Instance == null)
            {
                GameObject go = new GameObject("Level System");
                go.AddComponent<LevelSystem>();
                go.AddComponent<AbilitySystem>();
                go.AddComponent<CardPickView>();
                go.AddComponent<XpHud>();
            }
        }
    }
}
