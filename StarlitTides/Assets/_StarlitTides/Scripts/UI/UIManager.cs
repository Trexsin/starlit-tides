// UIManager: decides which screen is showing and moves between them.
//
//   Main Menu -> (fade) -> Intro cinematic -> Playing (HUD)
//        |                                      |   Esc
//        +-> Voyage Guide / Settings            +-> Pause -> Skills / Settings / Main Menu
//                                               |   Tab
//                                               +-> Skills (SkillsView; the voyage waits) -> back
//                                               |   light runs out
//                                               +-> Game Over -> Retry / Main Menu
//
// Retry reloads the scene and skips straight back into a new run (no menu,
// no intro). Every change of screen goes through a short fade.

using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarlitTides
{
    public class UIManager : MonoBehaviour
    {
        public enum Screen { None, Menu, HowToPlay, Settings, Pause, GameOver, Skills }

        // Set before reloading the scene, so a retry skips the menu.
        static bool retryRequested;
        // The intro plays once per session (unless turned off in Settings).
        static bool introPlayedThisSession;

        [Header("Screens")]
        public CanvasGroup menuScreen;
        public CanvasGroup howToPlayScreen;
        public CanvasGroup settingsScreen;
        public CanvasGroup pauseScreen;
        public CanvasGroup gameOverScreen;
        public Canvas hudCanvas;
        public ScreenFader fader;
        public GameOverView gameOverView;
        public SettingsView settingsView;

        [Header("First button selected on each screen (keyboard / gamepad)")]
        public Button menuFirst;
        public Button howToPlayFirst;
        public Button settingsFirst;
        public Button pauseFirst;
        public Button gameOverFirst;

        public Screen Current { get; private set; }
        Screen settingsReturnTo = Screen.Menu;
        bool skillsAtSea;          // the skills were opened straight from the voyage: closing them sails on
        bool busy;
        QuestStrip quests;         // the pause screen shows what the boat is working toward
        CanvasGroup hudGroup;
        float hudShown = 1f;       // 0 while the intro plays, then the HUD fades in

        void OnEnable()
        {
            GameManager.OnStateChanged += HandleStateChanged;
            HighScoreManager.OnRunRecorded += HandleRunRecorded;
        }

        void OnDisable()
        {
            GameManager.OnStateChanged -= HandleStateChanged;
            HighScoreManager.OnRunRecorded -= HandleRunRecorded;
        }

        void Start()
        {
            // Phone apps aren't quit from inside: the home gesture does that.
            if (Application.isMobilePlatform && menuScreen != null)
            {
                Transform quit = menuScreen.transform.Find("QUIT Button");
                if (quit != null) quit.gameObject.SetActive(false);
            }
            ShowVersion();
            AddSkillsButton();
            // ...and have no P key for photo mode.
            if (Application.isMobilePlatform && pauseScreen != null)
                foreach (TMPro.TextMeshProUGUI t in pauseScreen.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                    if (t.text.Contains("Press P")) t.gameObject.SetActive(false);
            if (retryRequested)
            {
                retryRequested = false;
                Show(Screen.None);
                if (GameManager.Instance != null) GameManager.Instance.StartRun();
                StartCoroutine(fader.FadeIn(0.6f));
            }
            else
            {
                Show(Screen.Menu);
                StartCoroutine(fader.FadeIn(1.5f));
            }
        }

        // Which version this is, over the credits on the main menu.
        void ShowVersion()
        {
            if (menuScreen == null) return;
            UiKit.Shadow(UiKit.Text("Version", menuScreen.transform, "Version " + Application.version, false, 24, UiKit.Ink, TMPro.TextAlignmentOptions.Right,
                                    new Vector2(1f, 0f), new Vector2(-40f, 56f), new Vector2(400f, 34f), 1f));
        }

        // SKILLS on the pause menu, under RESUME: made from the buttons the scene was built with.
        void AddSkillsButton()
        {
            Transform settings = pauseScreen != null ? pauseScreen.transform.Find("SETTINGS Button") : null;
            Transform menu = pauseScreen != null ? pauseScreen.transform.Find("MAIN MENU Button") : null;
            if (settings == null || menu == null || pauseFirst == null) return;
            GameObject go = Instantiate(settings.gameObject, pauseScreen.transform);
            go.name = "SKILLS Button";
            go.transform.SetSiblingIndex(settings.GetSiblingIndex());   // (up and down go through the buttons by where they stand)
            go.GetComponentInChildren<TMPro.TextMeshProUGUI>().text = "SKILLS";
            Button skills = go.GetComponent<Button>();
            skills.onClick = new Button.ButtonClickedEvent();
            skills.onClick.AddListener(OpenSkills);
            float step = ((RectTransform)settings).anchoredPosition.y - ((RectTransform)menu).anchoredPosition.y;
            foreach (Transform t in pauseScreen.transform)
            {
                RectTransform rt = t as RectTransform;
                if (rt == null || rt.anchorMin == Vector2.zero || t == pauseFirst.transform || t == go.transform) continue;
                rt.anchoredPosition += new Vector2(0f, rt.anchoredPosition.y > ((RectTransform)go.transform).anchoredPosition.y ? 0f : -step);
            }
            foreach (Transform t in pauseScreen.transform)   // half a step up, so the group keeps its place
                if (((RectTransform)t).anchorMin != Vector2.zero) ((RectTransform)t).anchoredPosition += new Vector2(0f, step * 0.5f);
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            bool playing = game != null && (game.State == GameState.Playing || game.State == GameState.LevelUp);
            // The HUD is laid out unseen while the intro plays: building all its text the moment the run
            // starts made the picture catch. Then it fades in as the camera glides to the boat.
            bool intro = game != null && game.State == GameState.Intro;
            hudCanvas.enabled = (playing || intro) && !PhotoMode.IsActive;
            if (intro || hudShown < 1f)
            {
                if (hudGroup == null) hudGroup = hudCanvas.GetComponent<CanvasGroup>();
                if (hudGroup == null) hudGroup = hudCanvas.gameObject.AddComponent<CanvasGroup>();
                hudShown = intro ? 0f : playing ? Mathf.MoveTowards(hudShown, 1f, Time.unscaledDeltaTime / 0.8f) : 1f;
                hudGroup.alpha = hudShown;
                hudGroup.blocksRaycasts = !intro;
            }

            // Esc / gamepad Start goes "back" from the sub-screens.
            StarlitInput input = StarlitInput.Instance;
            if (input != null && input.PausePressed && !busy)
            {
                if (Current == Screen.HowToPlay) Show(Screen.Menu);
                else if (Current == Screen.Settings)
                {
                    // Esc on the display page goes back to the settings, not out of them.
                    if (settingsView != null && settingsView.DisplayOpen) settingsView.CloseDisplay(true);
                    else Show(settingsReturnTo);
                }
                else if (Current == Screen.Skills) CloseSkills();
            }
            else if (input != null && input.SkillsPressed && !busy && !PhotoMode.IsActive && game != null)
            {
                if (Current == Screen.Skills) CloseSkills();
                else if (Current == Screen.Pause || (Current == Screen.None && game.State == GameState.Playing)) OpenSkills();
            }
        }

        // ------------------------------------------------------------------
        // Showing screens
        // ------------------------------------------------------------------
        public void Show(Screen screen)
        {
            Current = screen;
            SetVisible(menuScreen, screen == Screen.Menu);
            SetVisible(howToPlayScreen, screen == Screen.HowToPlay);
            SetVisible(settingsScreen, screen == Screen.Settings);
            SetVisible(pauseScreen, screen == Screen.Pause);
            SetVisible(gameOverScreen, screen == Screen.GameOver);
            if (SkillsView.Instance != null) SkillsView.Instance.SetOpen(screen == Screen.Skills, skillsAtSea);   // (selects its own button)
            if (screen == Screen.Skills) return;

            if (screen == Screen.Settings && settingsView != null) settingsView.Open();   // (unapplied changes from last time are dropped)
            if (screen == Screen.Pause && pauseScreen != null)
            {
                if (quests == null) quests = new QuestStrip(pauseScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -392f), 1300f);
                quests.Show(SkinForms.Sailing, SkinForms.Sailing != null ? SkinForms.Earned(SkinForms.Sailing) + 1 : 0, true);
            }
            if (screen == Screen.GameOver && gameOverView != null) gameOverView.Show();

            // Give keyboard / gamepad navigation a starting point.
            Button first = null;
            if (screen == Screen.Menu) first = menuFirst;
            else if (screen == Screen.HowToPlay) first = howToPlayFirst;
            else if (screen == Screen.Settings) first = settingsFirst;
            else if (screen == Screen.Pause) first = pauseFirst;
            else if (screen == Screen.GameOver) first = gameOverFirst;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
        }

        static void SetVisible(CanvasGroup group, bool visible)
        {
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        void HandleStateChanged(GameState state)
        {
            if (state == GameState.Paused) Show(skillsAtSea ? Screen.Skills : Screen.Pause);
            // A run is under way: no menu screen may stay on top of it, however the run started.
            else if (state == GameState.Playing && Current != Screen.None) Show(Screen.None);
        }

        // The run has been saved: now show the Game Over screen.
        void HandleRunRecorded(bool newBest)
        {
            Show(Screen.GameOver);
        }

        // ------------------------------------------------------------------
        // Button actions (hooked up by the UI builder)
        // ------------------------------------------------------------------
        public void Play()
        {
            if (!busy) StartCoroutine(PlayRoutine());
        }

        IEnumerator PlayRoutine()
        {
            busy = true;
            yield return fader.FadeOut(0.6f);
            Show(Screen.None);

            bool playIntro = SettingsManager.Instance == null || SettingsManager.Instance.PlayIntro;
            if (playIntro && !introPlayedThisSession && IntroCinematic.Instance != null)
            {
                introPlayedThisSession = true;
                IntroCinematic.Instance.Play();
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.StartRun();
            }

            yield return fader.FadeIn(0.9f);
            busy = false;
        }

        public void OpenHowToPlay() { Show(Screen.HowToPlay); }
        public void BackToMenu() { Show(Screen.Menu); }

        public void OpenSettings()
        {
            settingsReturnTo = Current == Screen.Pause ? Screen.Pause : Screen.Menu;
            Show(Screen.Settings);
        }

        public void CloseSettings() { Show(settingsReturnTo); }

        /// <summary>The skills held on this voyage. Opened at sea, the voyage waits until they are closed.</summary>
        public void OpenSkills()
        {
            GameManager game = GameManager.Instance;
            if (busy || game == null || SkillsView.Instance == null) return;
            if (game.State == GameState.Playing) { skillsAtSea = true; game.Pause(); }   // (HandleStateChanged shows them)
            else if (game.State == GameState.Paused) Show(Screen.Skills);
        }

        public void CloseSkills()
        {
            if (Current != Screen.Skills) return;
            bool sail = skillsAtSea;
            skillsAtSea = false;
            if (sail) Resume(); else Show(Screen.Pause);
        }

        public void Resume()
        {
            if (GameManager.Instance != null) GameManager.Instance.Resume();
        }

        public void Retry()
        {
            if (!busy) StartCoroutine(ReloadRoutine(true));
        }

        public void MainMenu()
        {
            if (!busy) StartCoroutine(ReloadRoutine(false));
        }

        IEnumerator ReloadRoutine(bool retry)
        {
            busy = true;
            Time.timeScale = 1f;
            yield return fader.FadeOut(0.5f);
            retryRequested = retry;
            GameManager.Instance.Restart();
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
