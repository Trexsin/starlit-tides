// ScoreManager: adds up the score.
//
//   score = distance points + orb points + bonus points
//   - distance: 1 point per metre the tide carries you
//   - orbs:     50 points each, times the combo multiplier
//   - bonuses:  near misses and events
// The Starburst power-up doubles everything using powerUpMultiplier.

using System;
using UnityEngine;

namespace StarlitTides
{
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        // Sends (new score, points just added).
        public static event Action<int, int> OnScoreChanged;
        // Sends the total number of orbs collected.
        public static event Action<int> OnOrbCollected;

        public int pointsPerOrb = 50;
        public float pointsPerMetre = 1f;

        [Header("Multipliers (set by ComboSystem and PowerUpManager)")]
        public float comboMultiplier = 1f;
        public float powerUpMultiplier = 1f;

        public float Distance { get { return (float)distance.Value; } }
        public int OrbsCollected { get { return orbs.Value; } }
        public int Score { get { return (int)Math.Min(int.MaxValue, Math.Floor(score.Value)); } }
        public int BestCombo { get; set; }
        public int NearMisses { get; set; }
        public float TotalMultiplier { get { return comboMultiplier * powerUpMultiplier; } }

        // Doubles, so fractions of a metre still count however high the score gets
        // (a float loses them past a few million). Guarded against memory editors.
        GuardedDouble score, distance;
        GuardedInt orbs;
        int lastReportedScore;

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
            GameManager.OnRunStarted += ResetScore;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= ResetScore;
        }

        public void ResetScore()
        {
            score.Value = 0.0;
            distance.Value = 0.0;
            orbs.Value = 0;
            BestCombo = 0;
            NearMisses = 0;
            lastReportedScore = 0;
            comboMultiplier = 1f;
            powerUpMultiplier = 1f;
            if (OnScoreChanged != null) OnScoreChanged(0, 0);
        }

        void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlaying) return;
            if (OceanController.Instance == null) return;

            // Distance travelled this frame = tide speed * time.
            float metres = OceanController.Instance.tideSpeed * Time.deltaTime;
            distance.Value += metres;
            score.Value += metres * pointsPerMetre * powerUpMultiplier * RunModifiers.ScoreMul;

            // Only tell listeners when the whole-number score changes.
            if (Score != lastReportedScore) ReportScore();
        }

        public void AddOrb()
        {
            orbs.Value++;
            AddPoints(pointsPerOrb * TotalMultiplier);
            if (OnOrbCollected != null) OnOrbCollected(OrbsCollected);
        }

        // Extra points from near misses and events. Starburst doubles these too.
        public void AddBonus(float points)
        {
            AddPoints(points * powerUpMultiplier);
        }

        void AddPoints(float points)
        {
            score.Value += points * RunModifiers.ScoreMul;
            ReportScore();
        }

        void ReportScore()
        {
            int added = Score - lastReportedScore;
            lastReportedScore = Score;
            if (OnScoreChanged != null) OnScoreChanged(Score, added);
        }
    }
}
