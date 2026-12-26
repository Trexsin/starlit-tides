// ComboSystem: chain orbs for a score multiplier.
//
// Collect orbs quickly one after another to build a combo.
// - Each orb within "comboWindow" seconds of the last one adds 1 to the combo.
// - Every 5 in a row raises the score multiplier by 0.5 (x1, x1.5, x2 ... up to x6).
// - Each step of the multiplier also makes orbs give more light (+2% per step, +20% at x6).
// - The boat's glowing wake gets longer and brighter as the combo grows.
// - Waiting too long, or crashing, ends the combo.

using System;
using UnityEngine;

namespace StarlitTides
{
    public class ComboSystem : MonoBehaviour
    {
        public static ComboSystem Instance { get; private set; }

        // Sends (combo count, multiplier).
        public static event Action<int, float> OnComboChanged;
        // Sends the combo count that was lost.
        public static event Action<int> OnComboEnded;

        [Tooltip("Seconds you have to grab the next orb before the combo ends.")]
        public float comboWindow = 2.6f;
        public int orbsPerStep = 5;
        public float multiplierPerStep = 0.5f;
        public float maxMultiplier = 6f;
        [Tooltip("Extra light per orb for each step of the multiplier above x1 (0.02 = +2%).")]
        public float lightPerStep = 0.02f;

        [Header("Light trail")]
        public BoatWake boatWake;
        public WaterDisturber boatGlow;
        [Tooltip("How much longer/brighter the wake gets per orb in the combo.")]
        public float trailGrowthPerOrb = 0.06f;
        public float maxTrailBoost = 3f;

        public int Combo { get; private set; }
        public float Multiplier { get; private set; }
        // 1 right after an orb, 0 when the combo is about to end (for a UI timer bar).
        public float TimeLeft01 { get { return Combo > 0 ? Mathf.Clamp01(timer / Window) : 0f; } }
        /// <summary>Seconds allowed between orbs right now (run modifiers included).</summary>
        public float Window { get { return comboWindow + RunModifiers.ComboWindowAdd; } }
        /// <summary>Extra light an orb gives at the current multiplier (0.25 = +25%).</summary>
        public float LightBonus { get { return (Multiplier - 1f) / Mathf.Max(0.01f, multiplierPerStep) * lightPerStep; } }
        /// <summary>What an orb's light is multiplied by right now (1 with no combo).</summary>
        public static float LightMul { get { return Instance != null ? 1f + Instance.LightBonus : 1f; } }

        float timer;
        float baseTrailLife = -1f;

        void Awake()
        {
            Instance = this;
            Multiplier = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            Orb.OnCollected += HandleOrb;
            BoatController.OnHit += HandleHit;
            GameManager.OnRunStarted += ResetCombo;
            GameManager.OnRevived += ResetCombo;
        }

        void OnDisable()
        {
            Orb.OnCollected -= HandleOrb;
            BoatController.OnHit -= HandleHit;
            GameManager.OnRunStarted -= ResetCombo;
            GameManager.OnRevived -= ResetCombo;
        }

        void Update()
        {
            if (Combo > 0 && !BossCinematic.Playing)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f) EndCombo();
            }
            UpdateTrail();
        }

        void HandleOrb(Orb orb)
        {
            Combo++;
            timer = Window;

            int steps = Combo / orbsPerStep;
            Multiplier = Mathf.Min(1f + steps * multiplierPerStep, maxMultiplier);

            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.comboMultiplier = Multiplier;
                ScoreManager.Instance.BestCombo = Mathf.Max(ScoreManager.Instance.BestCombo, Combo);
            }
            if (OnComboChanged != null) OnComboChanged(Combo, Multiplier);
        }

        void HandleHit(Obstacle obstacle)
        {
            EndCombo();
        }

        void EndCombo()
        {
            if (Combo == 0) return;
            int lost = Combo;
            ResetCombo();
            if (OnComboEnded != null) OnComboEnded(lost);
        }

        void ResetCombo()
        {
            Combo = 0;
            timer = 0f;
            Multiplier = 1f;
            if (ScoreManager.Instance != null) ScoreManager.Instance.comboMultiplier = 1f;
            if (OnComboChanged != null) OnComboChanged(0, 1f);
        }

        // The wake and water glow grow with the combo.
        void UpdateTrail()
        {
            float target = Mathf.Min(1f + Combo * trailGrowthPerOrb, maxTrailBoost);

            if (boatWake != null)
                boatWake.comboBoost = Mathf.MoveTowards(boatWake.comboBoost, target, Time.deltaTime * 2f);

            if (boatGlow != null)
            {
                if (baseTrailLife < 0f) baseTrailLife = boatGlow.trailLife;
                float boost = boatWake != null ? boatWake.comboBoost : target;
                boatGlow.trailLife = baseTrailLife * boost;
                boatGlow.strengthMultiplier = Mathf.Lerp(1f, 1.8f, (boost - 1f) / (maxTrailBoost - 1f));
            }
        }
    }
}
