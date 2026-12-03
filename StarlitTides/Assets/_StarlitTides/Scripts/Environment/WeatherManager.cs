// WeatherManager: weather that changes over a run.
//
// The weather changes as your score rises:
//   Calm night  ->  Storm  ->  Aurora night
// Storm: heavy clouds, rain, lightning, rougher waves and thicker fog.
//        Every raindrop that hits the sea makes the plankton spark.
// Aurora: the storm clears and glowing curtains of light fill the sky.
// Changes blend over several seconds, so the sky never "snaps".
//
// Wind and sea state (what makes steering hard, read by BoatController):
//   - Wave height = the zone's sea state, raised further by a storm.
//   - Wind = the zone's wind plus the storm's, blowing across the lane. It
//     comes in gusts (slow noise squared, so strong gusts are rarer than
//     moderate ones) and veers from one side to the other every 12-22 s,
//     passing through a lull, the way a real squall line shifts.
//   - Roughness 0..1 sums it up: 0 on a calm night, ~0.9 in a full storm,
//     1 under the giant whale's swell.

using System;
using UnityEngine;

namespace StarlitTides
{
    public enum Weather { Calm, Storm, Aurora }

    public class WeatherManager : MonoBehaviour
    {
        public static WeatherManager Instance { get; private set; }

        public static event Action<Weather> OnWeatherChanged;
        // Sends the flash strength (the AudioManager plays thunder a moment later).
        public static event Action<float> OnLightning;

        [Header("Score needed for each weather")]
        public int stormAtScore = 3000;
        public int auroraAtScore = 7500;

        [Header("Blending")]
        [Tooltip("Seconds to blend from one weather to the next.")]
        public float transitionTime = 12f;   // in step with the voyage's 14 s look blend

        [Header("Storm")]
        public ParticleSystem rain;
        public float maxRainRate = 1400f;
        public float stormWaveScale = 1.7f;
        public Vector2 lightningInterval = new Vector2(3f, 8f);
        [Tooltip("Glowing sparks per second where rain hits the sea.")]
        public float rainSparksPerSecond = 5f;

        [Header("Debug: force a weather (leave on Auto to follow the score)")]
        public bool forceWeather = false;
        public Weather forcedWeather = Weather.Calm;

        [Header("Wind")]
        [Tooltip("Seconds between possible wind shifts (random in this range).")]
        public Vector2 windShiftInterval = new Vector2(12f, 22f);
        [Tooltip("How much wind a full storm adds (0..1).")]
        public float stormWind = 0.9f;

        public Weather Current { get; private set; }
        /// <summary>0..1: how far the storm has blended in.</summary>
        public float StormAmount { get { return storm; } }
        /// <summary>Sideways wind across the lane right now, about -1.2..1.2 (gusts included). 0 outside a run.</summary>
        public float WindLateral { get; private set; }
        /// <summary>0..1: how much the wind can blow at all right now (zone + storm).</summary>
        public float WindStrength { get; private set; }
        /// <summary>0 = calm sea, 1 = the roughest (big storm waves or the whale's swell).</summary>
        public float Roughness { get; private set; }

        float windSide = 1f, windSideSmooth, windShiftTimer = 10f, windSeed;
        bool galeTipShown;

        // 0..1 amounts that ease toward their targets.
        float storm;
        float aurora;
        float lightningTimer;
        float sparkTimer;
        float refreshTimer = -1f;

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
            GameManager.OnRunStarted += HandleRunStarted;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= HandleRunStarted;
        }

        void HandleRunStarted()
        {
            SetWeather(Weather.Calm);
            galeTipShown = false;
            windSeed = UnityEngine.Random.Range(0f, 100f);
            windSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            windSideSmooth = windSide;
        }

        void Update()
        {
            ChooseWeather();
            BlendWeather();
            UpdateWind();
            UpdateRain();
            UpdateLightning();
            RefreshReflectionsWhenSettled();
        }

        void ChooseWeather()
        {
            Weather wanted = Current;
            if (forceWeather)
            {
                wanted = forcedWeather;
            }
            else if (GameManager.Instance != null && GameManager.Instance.IsPlaying && ScoreManager.Instance != null)
            {
                int score = ScoreManager.Instance.Score;
                if (score >= auroraAtScore) wanted = Weather.Aurora;
                else if (score >= stormAtScore) wanted = Weather.Storm;
                else wanted = Weather.Calm;
            }

            if (wanted != Current) SetWeather(wanted);
        }

        void SetWeather(Weather weather)
        {
            if (weather == Current) return;
            Current = weather;
            refreshTimer = transitionTime;   // update reflections once the sky has changed
            if (OnWeatherChanged != null) OnWeatherChanged(weather);
        }

        void BlendWeather()
        {
            float stormTarget = Current == Weather.Storm ? 1f : 0f;
            float auroraTarget = Current == Weather.Aurora ? 1f : 0f;
            float step = Time.deltaTime / transitionTime;
            storm = Mathf.MoveTowards(storm, stormTarget, step);
            aurora = Mathf.MoveTowards(aurora, auroraTarget, step);

            SkyController sky = SkyController.Instance;
            if (sky != null)
            {
                sky.storm = storm;
                sky.aurora = aurora;
            }

            // The zone's own sea state, raised further by a storm.
            OceanController ocean = OceanController.Instance;
            float zoneSea = DifficultyManager.Instance != null ? DifficultyManager.Instance.ZoneSeaState : 1f;
            if (ocean != null) ocean.waveScale = Mathf.Max(zoneSea, Mathf.Lerp(1f, stormWaveScale, storm));
        }

        void UpdateWind()
        {
            GameManager game = GameManager.Instance;
            bool playing = game != null && game.IsPlaying;
            float zoneWind = DifficultyManager.Instance != null ? DifficultyManager.Instance.ZoneWind : 0f;
            float target = playing ? Mathf.Clamp01(zoneWind + storm * stormWind) : 0f;
            WindStrength = Mathf.MoveTowards(WindStrength, target, Time.deltaTime * 0.15f);

            // Now and then the wind veers to the other side, through a lull.
            windShiftTimer -= Time.deltaTime;
            if (windShiftTimer <= 0f)
            {
                windShiftTimer = UnityEngine.Random.Range(windShiftInterval.x, windShiftInterval.y);
                if (UnityEngine.Random.value < 0.6f) windSide = -windSide;
            }
            windSideSmooth = Mathf.MoveTowards(windSideSmooth, windSide, Time.deltaTime * 0.3f);

            // Gusts: slow noise, squared (strong gusts are rarer), plus a little flutter.
            float t = Time.time + windSeed;
            float gust = Mathf.PerlinNoise(t * 0.33f, 0.5f);
            gust = gust * gust;
            float flutter = (Mathf.PerlinNoise(t * 1.7f, 3.1f) - 0.5f) * 0.3f;
            WindLateral = windSideSmooth * WindStrength * (0.45f + 0.8f * gust + flutter);

            OceanController ocean = OceanController.Instance;
            float waves = ocean != null ? ocean.waveScale * (1f + ocean.swell) : 1f;
            Roughness = Mathf.Clamp01((waves - 1f) / 0.8f);

            if (playing && !galeTipShown && WindStrength > 0.55f)
            {
                galeTipShown = true;
                if (HudView.Instance != null) HudView.Instance.Popup("Gale! Wind and waves push the boat. Steer against them");
            }
        }

        void UpdateRain()
        {
            if (rain != null)
            {
                ParticleSystem.EmissionModule emission = rain.emission;
                emission.rateOverTime = maxRainRate * storm * storm;
                if (storm > 0.01f && !rain.isPlaying) rain.Play();
            }

            // Bioluminescent rain: drops hitting the sea make little glowing ripples.
            OceanController ocean = OceanController.Instance;
            if (ocean == null || storm < 0.2f) return;

            sparkTimer -= Time.deltaTime * rainSparksPerSecond * storm;
            while (sparkTimer <= 0f)
            {
                sparkTimer += 1f;
                Vector3 spot = new Vector3(UnityEngine.Random.Range(-1f, 1f) * (PlayArea.ObstacleHalfWidth + 6f), 0f, UnityEngine.Random.Range(0f, 60f));
                ocean.AddRipple(spot, UnityEngine.Random.Range(0.4f, 0.9f), 1.2f, 0.8f);
            }
        }

        void UpdateLightning()
        {
            if (storm < 0.5f) return;

            lightningTimer -= Time.deltaTime;
            if (lightningTimer > 0f) return;
            lightningTimer = UnityEngine.Random.Range(lightningInterval.x, lightningInterval.y);

            float strength = UnityEngine.Random.Range(0.6f, 1f);
            if (SkyController.Instance != null) SkyController.Instance.TriggerLightning(strength);
            if (OnLightning != null) OnLightning(strength);
        }

        // Re-render the sea's reflections once the new weather has fully blended in.
        void RefreshReflectionsWhenSettled()
        {
            if (refreshTimer < 0f) return;
            refreshTimer -= Time.deltaTime;
            if (refreshTimer < 0f && ReflectionProbeRefresher.Instance != null)
                ReflectionProbeRefresher.Instance.Refresh();
        }
    }
}
