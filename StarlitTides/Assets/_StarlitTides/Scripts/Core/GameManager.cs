// GameManager: keeps track of what state the game is in.
//
//   Menu -> Intro -> Playing <-> Paused
//                     |  ^
//                     v  |
//                    LevelUp   (frozen while a card is picked)
//                     |
//                     v
//                   GameOver -> Retry (reloads the scene)
//                     |
//                     +-> Playing   (once a run: revive at the start of the zone)
//
// When the light runs out for the first time in a run, ReviveView asks before the run is over:
// Revive (the zone starts again with a full lantern; cards, level, score and distance stay)
// or end the voyage. Only the end of the voyage is recorded (OnGameOver).
//
// Other scripts listen to the events below instead of checking every frame.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarlitTides
{
    public enum GameState { Menu, Intro, Playing, Paused, GameOver, LevelUp }

    [DefaultExecutionOrder(-50)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public static event Action<GameState> OnStateChanged;
        public static event Action OnRunStarted;
        public static event Action OnGameOver;
        /// <summary>The boat is back at the start of its zone: whatever was under way in it starts over.</summary>
        public static event Action OnRevived;

        [Header("References")]
        public BoatController boat;
        public LightMeter lightMeter;

        [Header("Flow")]
        [Tooltip("Skip the menu and intro and start playing right away.")]
        public bool autoStartGameplay = true;
        [Tooltip("Calm seconds at the start of a run: no obstacles, no light drain.")]
        public float gracePeriod = 2.5f;
        [Tooltip("How long the boat takes to sink before the game over screen.")]
        public float darknessDuration = 2.2f;

        public GameState State { get; private set; }

        // Seconds spent playing this run. The difficulty is based on this.
        public float RunTime { get { return (float)runTime.Value; } }
        GuardedDouble runTime;

        public bool IsPlaying { get { return State == GameState.Playing; } }
        /// <summary>No spawns and no light drain: the start of a run, and while a boss is being introduced.</summary>
        public bool InGracePeriod { get { return IsPlaying && (RunTime < graceUntil || BossCinematic.Playing); } }

        UIManager ui;
        bool gameOverSent;   // OnGameOver has gone out: the run is recorded and its screen is up
        float graceUntil;    // run time at which the calm start is over
        bool reviveUsed, choosing;   // choosing: the light is out and the player is asked

        /// <summary>The run's one revive is still there.</summary>
        public bool CanRevive { get { return !reviveUsed && ReviveView.Instance != null && VoyageDirector.Instance != null; } }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            if (lightMeter != null) lightMeter.OnEmpty += HandleLightEmpty;
        }

        void OnDisable()
        {
            if (lightMeter != null) lightMeter.OnEmpty -= HandleLightEmpty;
        }

        void Start()
        {
            ui = FindAnyObjectByType<UIManager>();
            SetState(GameState.Menu);
            if (autoStartGameplay) StartRun();
        }

        // Closed while the revive was on offer: the run counts as it stands.
        void OnApplicationQuit()
        {
            CaptainLevel.Bank();
            if (choosing) EndRun();
        }

        // A phone call or the home button mid-run: come back to the pause menu, not to a crash.
        void OnApplicationPause(bool paused)
        {
            if (paused) CaptainLevel.Bank();   // phones may close the game while it is away
            if (paused && Application.isMobilePlatform && State == GameState.Playing) Pause();
        }

        void Update()
        {
            if (State == GameState.Playing)
            {
                runTime.Value += Time.deltaTime;
                RunGuard.Tick();
            }

            StarlitInput input = StarlitInput.Instance;
            if (input == null) return;

            // Photo mode uses Esc to close itself, so don't pause or restart while it's open.
            if (PhotoMode.IsActive) return;

            // Esc toggles pause. (In the settings opened from the pause menu it only goes back: UIManager.)
            if (input.PausePressed)
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused && (ui == null || ui.Current == UIManager.Screen.Pause)) Resume();
            }

            // R sails again after a game over (once the run is recorded: not while the boat is still sinking).
            if (State == GameState.GameOver && gameOverSent && input.RestartPressed)
            {
                if (ui != null) ui.Retry(); else Restart();
            }
        }

        public void SetState(GameState newState)
        {
            State = newState;

            // The player can only steer while playing.
            if (StarlitInput.Instance != null)
                StarlitInput.Instance.gameplayEnabled = newState == GameState.Playing;

            if (OnStateChanged != null) OnStateChanged(newState);
        }

        // Starts a new run. Later the intro cutscene will call this.
        public void StartRun()
        {
            runTime.Value = 0.0;
            gameOverSent = reviveUsed = choosing = false;
            graceUntil = gracePeriod;
            RunGuard.BeginRun();
            TimeEffects.ClearAll();
            Time.timeScale = 1f;
            // Fresh random streams and neutral modifiers before anything reacts to the new run.
            DailyVoyage.BeginRun();
            TidePact.BeginRun();
            GameRandom.BeginRun();
            RouteChoice.Clear();
            Pearls.BeginRun();
            CaptainLevel.BeginRun();
            SkinForms.BeginRun();
            RunModifiers.Reset();
            if (lightMeter != null) lightMeter.ResetMeter();
            SetState(GameState.Playing);
            if (OnRunStarted != null) OnRunStarted();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            // Always back to normal speed; any slow motion or hit-stop from before the pause is dropped.
            TimeEffects.ClearAll();
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        /// <summary>Freezes the run while the player picks a level-up card (LevelSystem).</summary>
        public void BeginLevelUp()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            SetState(GameState.LevelUp);
        }

        public void EndLevelUp()
        {
            if (State != GameState.LevelUp) return;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        public void Restart()
        {
            CaptainLevel.LeaveRun();
            Time.timeScale = 1f;
            int sceneIndex = SceneManager.GetActiveScene().buildIndex;
            if (sceneIndex < 0) sceneIndex = 0;
            SceneManager.LoadScene(sceneIndex);
        }

        void HandleLightEmpty()
        {
            if (State == GameState.Playing) StartCoroutine(DarknessRoutine());
        }

        // The light ran out: the boat sinks into the dark, then the game is over.
        IEnumerator DarknessRoutine()
        {
            SetState(GameState.GameOver);
            VoyageLog.EndRun();   // distance pearls and log stats, before the game over screen reads them
            if (boat != null) boat.Sink(darknessDuration);
            Time.timeScale = 1f;

            yield return new WaitForSecondsRealtime(darknessDuration);

            if (!CanRevive) { EndRun(); yield break; }
            choosing = true;
            ReviveView.Instance.Open(VoyageDirector.Instance.Current.name, () => StartCoroutine(ReviveRoutine()), EndRun);
        }

        // Through black, so the sea can be set back unseen.
        IEnumerator ReviveRoutine()
        {
            choosing = false;
            reviveUsed = true;
            if (ui != null && ui.fader != null) yield return ui.fader.FadeOut(0.45f);
            Revive();
            if (ui != null && ui.fader != null) yield return ui.fader.FadeIn(0.9f);
        }

        void Revive()
        {
            TimeEffects.ClearAll();
            Time.timeScale = 1f;
            // The sea around the boat: creatures, rocks and orbs still drifting go back to their pools.
            foreach (DriftingObject o in new List<DriftingObject>(DriftingObject.Active))
                if ((o is Obstacle || o is Orb || o is InkCloud) && o.GetComponent<PooledObject>() != null) PoolManager.Despawn(o.gameObject);
            VoyageDirector.Instance.RestartZone();
            if (OnRevived != null) OnRevived();
            if (boat != null) boat.Refloat();
            if (lightMeter != null) lightMeter.ResetMeter(true);
            graceUntil = RunTime + gracePeriod;
            SetState(GameState.Playing);
            VoyageDirector.Instance.AnnounceZone();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayRelight();
        }

        void EndRun()
        {
            choosing = false;
            gameOverSent = true;
            if (OnGameOver != null) OnGameOver();
        }
    }
}
