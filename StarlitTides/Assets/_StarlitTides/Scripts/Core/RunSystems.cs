// RunSystems: adds the run's roguelite systems at runtime.
//
// These are pure code (no meshes or materials to generate), so instead of
// living in the scene file they are added whenever a scene with a GameManager
// loads, including after a retry reloads the scene:
//
//   AttackDirector + ThreatIndicators   how hard the creatures hunt, off-screen warning arrows
//   LittleStar                          the comet that shows and tells the player what to do
//   LevelSystem                         XP from orbs, levels, level-up flow
//   AbilitySystem                       the light abilities (cards)
//   CardPickView                        the "choose a card" screen
//   ReviveView                          the question when the light runs out: revive (once a run) or end the voyage
//   SkillsView                          the list of skills held and what each does (Tab, or the pause menu)
//   XpHud                               level and XP bar under the light meter, cards held
//   PacingDirector + VoyageHud          the beats inside a zone, zone progress and par
//   SeaEventDirector                    the zone's sea events
//   ActivityDirector                    optional challenges (gates, hold the light...)
//   BossDirector                        the boss at the end of a zone (Calm meter); adds BossCinematic, its entrance
//   RouteChoice                         the bargains and the route card after each zone, keepsake blessing
//   ObstacleCourse                      rocks laid out as designed formations and set pieces
//   ZoneTitleCard                       the big title that announces each new zone
//   HarbourView                         the harbour button and upgrades panel on the menu
//   FishSchools + SeaStardust           glowing fish under the sea, motes of light drifting above it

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
                go.AddComponent<LittleStar>();
            }

            if (LevelSystem.Instance == null)
            {
                GameObject go = new GameObject("Level System");
                go.AddComponent<LevelSystem>();
                go.AddComponent<AbilitySystem>();
                go.AddComponent<CardPickView>();
                go.AddComponent<ReviveView>();
                go.AddComponent<SkillsView>();
                go.AddComponent<XpHud>();
            }

            if (PacingDirector.Instance == null && VoyageDirector.Instance != null)
            {
                GameObject go = new GameObject("Voyage Pacing");
                go.AddComponent<PacingDirector>();
                go.AddComponent<VoyageHud>();
                go.AddComponent<SeaEventDirector>();
                go.AddComponent<ActivityDirector>();
                go.AddComponent<BossDirector>();
                go.AddComponent<RouteChoice>();
                go.AddComponent<ObstacleCourse>();
                go.AddComponent<ZoneTitleCard>();
                go.AddComponent<KrakenForeshadow>();
            }

            if (FishSchools.Instance == null)
            {
                GameObject go = new GameObject("Fish Schools");
                go.AddComponent<FishSchools>();
                go.AddComponent<SeaStardust>();
            }

            if (TouchControls.Instance == null && Application.isMobilePlatform)
                new GameObject("Touch Controls").AddComponent<TouchControls>();

            if (HarbourView.Instance == null)
            {
                GameObject go = new GameObject("Harbour");
                go.AddComponent<HarbourView>();
                go.AddComponent<VoyageGuide>();
            }
        }
    }
}
