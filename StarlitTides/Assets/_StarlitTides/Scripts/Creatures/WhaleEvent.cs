// WhaleEvent: the giant glowing whale.
//
// Every couple of minutes a giant bioluminescent whale leaps out of the sea:
//   1. Warning  - the sea ahead glows brighter and brighter, the camera rumbles
//   2. Breach   - the whale arcs out of the water with a huge glowing splash
//   3. Waves    - when it crashes back down, rows of glowing waves roll toward
//                 you. Each row has one gap. Find it, or dash through!
// The breach follows BreachMotion: the centre of mass flies a ballistic arc
// while the body stays steep, then tips and rolls onto its side for the slam,
// the way real humpbacks breach. Its waves are Obstacles, so they use the
// same collisions, near misses and pooling as rocks.

using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace StarlitTides
{
    public class WhaleEvent : MonoBehaviour
    {
        public static WhaleEvent Instance { get; private set; }

        public static event Action OnWarning;
        public static event Action OnBreach;
        public static event Action OnSplashDown;

        [Tooltip("Off when the EncounterDirector decides when the whale comes.")]
        public bool autoSchedule = true;

        [Header("References")]
        public Transform whale;
        public GameObject waveSegmentPrefab;
        public GameObject bigSplashVfx;
        public CinemachineImpulseSource rumble;

        [Header("Timing (seconds of play)")]
        public float firstWhaleAt = 55f;
        public Vector2 interval = new Vector2(80f, 110f);

        [Header("Breach")]
        public float warningTime = 2.5f;
        [Tooltip("Body length in metres (the glowing whale is 30 m).")]
        public float bodyLength = 30f;
        [Tooltip("Share of the body that clears the water at the top.")]
        public float clearFraction = 0.66f;
        [Tooltip("Gravity for the breach. A little under 9.81 lets the giant hang in the air a moment longer.")]
        public float breachGravity = 8f;
        [Tooltip("Share of the tide the whale drifts with (it lives in the moving water; the rest it swims against).")]
        [Range(0f, 1f)] public float tideDrift = 0.5f;

        [Header("Waves")]
        public int waveRows = 3;
        public float rowSpacing = 14f;
        public float segmentWidth = 4f;
        [Tooltip("Extra swell added to the ocean (1 = waves twice as big) right after the splash.")]
        public float swell = 1.2f;

        public bool IsActive { get; private set; }

        float nextWhaleTime;

        void Awake()
        {
            Instance = this;
            if (whale != null) whale.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameManager.OnRunStarted += ResetTimer;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= ResetTimer;
        }

        void ResetTimer()
        {
            nextWhaleTime = firstWhaleAt;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlaying || IsActive) return;
            // The EncounterDirector calls the whale in Storm Reach / Aurora Deep.
            if (!autoSchedule) return;
            if (game.RunTime >= nextWhaleTime)
            {
                nextWhaleTime = game.RunTime + GameRandom.Encounter.Range(interval.x, interval.y);
                StartCoroutine(WhaleRoutine());
            }
        }

        // Starts the event right now (handy for testing and demos).
        public void TriggerNow()
        {
            if (!IsActive) StartCoroutine(WhaleRoutine());
        }

        IEnumerator WhaleRoutine()
        {
            IsActive = true;
            OceanController ocean = OceanController.Instance;

            // The whale breaches side-on across the lane ahead of you, so you see its whole body.
            float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            Vector3 dir = new Vector3(-side, 0f, -0.45f).normalized;
            float heading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float roll = side * GameRandom.Encounter.Range(110f, 160f);
            BreachMotion motion = BreachMotion.Create(bodyLength, clearFraction, GameRandom.Encounter.Range(70f, 80f), roll, breachGravity);
            // It lives in the water, so the tide carries it toward you like everything else (its splash
            // and ripples too); it swims on against part of it. It starts far enough out that it still
            // lands where it always did.
            float tide = ocean != null ? Mathf.Max(0f, ocean.tideSpeed) : 0f;
            float drift = tide * tideDrift;
            Vector3 origin = new Vector3(side * 19f, 0f, 56f + drift * motion.SlamTime);
            float approach = Mathf.Min(motion.ApproachTime, warningTime);

            // ---- 1. Warning: the sea glows ahead, the camera rumbles; in the last moment it swims up ----
            if (OnWarning != null) OnWarning();
            float t = 0f;
            bool shown = false;
            while (t < warningTime)
            {
                t += Time.deltaTime;
                float time = t - warningTime;   // (negative: seconds before it breaks the surface)
                Vector3 here = origin + Vector3.back * drift * time;
                if (ocean != null && Mathf.Repeat(t, 0.3f) < Time.deltaTime)
                    ocean.AddRipple(here, 4f + t * 3f, 1.5f + t, 1.2f);
                if (rumble != null && Mathf.Repeat(t, 0.6f) < Time.deltaTime)
                    rumble.GenerateImpulseWithForce(0.15f + t * 0.1f);
                if (time >= -approach)
                {
                    motion.Pose(time, here, heading, out Vector3 under, out Quaternion underRot);
                    whale.SetPositionAndRotation(under, underRot);
                    if (!shown) { shown = true; whale.gameObject.SetActive(true); }
                }
                yield return null;
            }

            // ---- 2. Breach: steep out of the water, a twist in the air, a slam on its side ----
            if (OnBreach != null) OnBreach();
            Vector3 at = origin;
            motion.Pose(0f, at, heading, out Vector3 position, out Quaternion rotation);
            whale.SetPositionAndRotation(position, rotation);
            whale.gameObject.SetActive(true);
            bool splashedOut = false;
            bool splashedIn = false;
            float elapsed = 0f;
            while (elapsed < motion.Duration)
            {
                elapsed += Time.deltaTime;
                at = origin + Vector3.back * drift * elapsed;
                motion.Pose(elapsed, at, heading, out position, out rotation);
                whale.SetPositionAndRotation(position, rotation);

                if (!splashedOut && elapsed > 0.15f)
                {
                    splashedOut = true;
                    Splash(at, 1f);
                }
                if (!splashedIn && elapsed >= motion.SlamTime)
                {
                    splashedIn = true;
                    Vector3 slam = position + whale.forward * bodyLength * 0.15f;
                    slam.y = 0f;
                    Splash(slam, 1.6f);
                    if (OnSplashDown != null) OnSplashDown();
                    SpawnWaves(slam.z);
                    StartCoroutine(Swell());
                }
                yield return null;
            }

            whale.gameObject.SetActive(false);
            IsActive = false;
        }

        void Splash(Vector3 position, float size)
        {
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(bigSplashVfx, position);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(position, 10f * size, 3f, 2.5f);
            if (rumble != null) rumble.GenerateImpulseWithForce(0.6f * size);
        }

        // Rows of glowing waves across the lane, each with one random gap.
        void SpawnWaves(float startZ)
        {
            if (waveSegmentPrefab == null) return;
            float laneWidth = PlayArea.ObstacleHalfWidth * 2f;
            int segments = Mathf.RoundToInt(laneWidth / segmentWidth);
            WhaleWave piece = waveSegmentPrefab.GetComponent<WhaleWave>();
            float surge = piece != null ? piece.surgeSpeed : 0f;

            // Each row's gap is close to the last one, so the boat can always
            // reach it in time, even across the full lane.
            int gap = GameRandom.Encounter.Range(segments / 4, segments - segments / 4);
            for (int row = 0; row < waveRows; row++)
            {
                float z = startZ - 4f - row * rowSpacing;
                int last = gap;
                if (row > 0) gap += GameRandom.Encounter.Range(-3, 4);
                gap = OrbPlacement.OpenSlot(gap, Mathf.Max(0, last - 3), Mathf.Min(segments - 1, last + 3),
                                            -laneWidth * 0.5f + segmentWidth * 0.5f, segmentWidth, segmentWidth, z, surge);   // (never where a rock will be)
                for (int i = 0; i < segments; i++)
                {
                    if (i == gap) continue;
                    float x = -laneWidth * 0.5f + segmentWidth * (i + 0.5f);
                    PoolManager.Spawn(waveSegmentPrefab, new Vector3(x, 0f, z), Quaternion.identity);
                }
            }
        }

        // The whole sea swells up after the splash, then calms down again.
        IEnumerator Swell()
        {
            OceanController ocean = OceanController.Instance;
            if (ocean == null) yield break;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 7f;
                ocean.swell = swell * Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f);
                yield return null;
            }
            ocean.swell = 0f;
        }
    }
}
