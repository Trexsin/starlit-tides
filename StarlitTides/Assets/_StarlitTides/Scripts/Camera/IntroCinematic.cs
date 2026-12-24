// IntroCinematic: the sunset flythrough before a run.
//
// Plays the intro Timeline (IntroTimeline.playable) before the game starts:
//   1. Sunset over the mountains
//   2. The village lights up
//   3. The bridge over the lagoon
//   4. The forest and the lighthouse
//   5. The sea starts to glow, then the camera settles behind the boat
// The Timeline has a Cinemachine track (the camera shots, with smooth blends
// where clips overlap) and an Animation track that eases the sunset into dusk
// (SkyController.sunset 1 -> 0.85, where Lantern Bay begins; VoyageDirector
// darkens it into night as the run goes on) and wakes up the plankton
// (OceanController.nightGlow 0 -> 1).
// Press Space, Enter or Esc to skip. When it ends, the run starts.
//
// The handover: the Timeline only borrows the camera, so the moment it stops the picture would jump
// to whatever camera has the highest priority. The last shot is given that priority while the intro
// plays, and gives it up when the run starts: the camera glides from it to the sailing view.
// A skip can come in any shot, so it goes through a blink of black.

using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;

namespace StarlitTides
{
    public class IntroCinematic : MonoBehaviour
    {
        public static IntroCinematic Instance { get; private set; }

        public PlayableDirector director;
        [Tooltip("Play the intro as soon as the scene starts. The UI builder turns this off so the main menu starts it.")]
        public bool playOnStart = true;

        public bool IsPlaying { get; private set; }

        const float Glide = 1.7f, SkipOut = 0.18f, SkipIn = 0.45f;
        const int LastShotPriority = 30;   // over the sailing camera (10), under a boss film (40)
        CinemachineCamera lastShot;
        bool skipping;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            if (director != null) director.stopped += HandleStopped;
        }

        void OnDisable()
        {
            if (director != null) director.stopped -= HandleStopped;
        }

        void Start()
        {
            if (playOnStart) Play();
        }

        public void Play()
        {
            if (director == null)
            {
                StartGame();
                return;
            }

            if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.Intro);
            IsPlaying = true;
            skipping = false;
            if (lastShot == null) lastShot = FindLastShot();
            if (lastShot != null) lastShot.Priority.Value = LastShotPriority;
            director.time = 0;
            director.Play();
        }

        void Update()
        {
            if (!IsPlaying) return;
            if (!skipping && StarlitInput.Instance != null && StarlitInput.Instance.SkipPressed) StartCoroutine(Skip());
        }

        IEnumerator Skip()
        {
            skipping = true;
            ScreenFader fader = FindAnyObjectByType<ScreenFader>();
            if (fader != null) yield return fader.FadeOut(SkipOut);
            // Behind the black: straight to the sailing view.
            if (lastShot != null) lastShot.Priority.Value = 0;
            yield return null;   // (Cinemachine only notices a new priority on the next frame)
            CinemachineBrain brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (IsPlaying) director.Stop();
            if (brain != null) brain.ResetState();   // no blend from the shot it left
            yield return null;
            yield return null;
            if (fader != null) yield return fader.FadeIn(SkipIn);
            skipping = false;
        }

        // The brain's usual blend is slower: the boat already answers the helm, so the view has to be there soon.
        IEnumerator GlideToBoat()
        {
            CinemachineBrain brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (brain == null) yield break;
            CinemachineBlendDefinition usual = brain.DefaultBlend;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, Glide);
            yield return null;   // (the blend starts, with this length, when the brain next looks)
            yield return null;
            brain.DefaultBlend = usual;
        }

        // The shot that starts last on the Timeline (its camera drifts from that time).
        CinemachineCamera FindLastShot()
        {
            CameraDrift last = null;
            foreach (CameraDrift drift in GetComponentsInChildren<CameraDrift>(true))
                if (last == null || drift.startTime > last.startTime) last = drift;
            return last != null ? last.GetComponent<CinemachineCamera>() : null;
        }

        // Called by the director when the Timeline finishes or is skipped.
        void HandleStopped(PlayableDirector playable)
        {
            if (!IsPlaying) return;
            StartGame();
        }

        void StartGame()
        {
            IsPlaying = false;
            if (lastShot != null)
            {
                lastShot.Priority.Value = 0;
                StartCoroutine(GlideToBoat());
            }
            if (GameManager.Instance != null) GameManager.Instance.StartRun();
        }
    }
}
