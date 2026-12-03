// LevelSystem: orbs are XP too.
//
// Every orb still refills light, and now also gives XP:
//   1 XP per orb, more on a big combo (+0.5 per step of the combo multiplier),
//   +2 for a secret orb found in the lighthouse beam, double during Starburst,
//   times RunModifiers.XpMul (Plankton Sense).
// XP needed for the next level: 6, 10, 14, 18 ... (6 + 4 per level), so the
// first level comes about fifteen seconds in and later ones further apart.
//
// On a level-up the sea flashes, the run freezes (GameState.LevelUp) and
// CardPickView offers three cards. Several level-ups in a row are picked one
// after another before the run continues, which eases back in from slow motion.
//
// Each new zone after the first also gives back a little light.

using System;
using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    public class LevelSystem : MonoBehaviour
    {
        public static LevelSystem Instance { get; private set; }

        /// <summary>The new level.</summary>
        public static event Action<int> OnLevelUp;

        [Header("XP curve")]
        public float firstLevelXp = 6f;
        public float extraXpPerLevel = 4f;

        [Header("XP from orbs")]
        public float xpPerOrb = 1f;
        [Tooltip("Extra XP per orb for each step of the combo multiplier above x1.")]
        public float comboBonusPerStep = 0.5f;
        public float secretOrbBonus = 2f;

        [Header("Flow")]
        [Tooltip("Light given back when a new zone starts (after the first).")]
        public float zoneLightRefill = 0.15f;
        [Tooltip("Real seconds the game takes to ease back to full speed after a pick.")]
        public float resumeEase = 0.5f;

        public int Level { get; private set; } = 1;
        public float Xp { get; private set; }
        public int Pending { get; private set; }
        public float XpToNext { get { return firstLevelXp + extraXpPerLevel * (Level - 1); } }
        public float Progress01 { get { return Mathf.Clamp01(Xp / Mathf.Max(1f, XpToNext)); } }
        /// <summary>The level the current card pick is for.</summary>
        public int PickingLevel { get; private set; }

        Coroutine ease;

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
            Orb.OnCollected += HandleOrb;
            GameManager.OnRunStarted += ResetLevels;
            VoyageDirector.OnZoneStarted += HandleZone;
        }

        void OnDisable()
        {
            Orb.OnCollected -= HandleOrb;
            GameManager.OnRunStarted -= ResetLevels;
            VoyageDirector.OnZoneStarted -= HandleZone;
        }

        void ResetLevels()
        {
            Level = 1;
            Xp = 0f;
            Pending = 0;
            RunCards.Clear();
        }

        void HandleOrb(Orb orb)
        {
            float xp = xpPerOrb;
            ComboSystem combo = ComboSystem.Instance;
            if (combo != null && combo.Multiplier > 1f) xp += (combo.Multiplier - 1f) / Mathf.Max(0.01f, combo.multiplierPerStep) * comboBonusPerStep;
            if (orb != null && orb.IsSecret) xp += secretOrbBonus;
            if (PowerUpManager.Instance != null && PowerUpManager.Instance.StarburstActive) xp *= 2f;
            AddXp(xp * RunModifiers.XpMul);
        }

        public void AddXp(float amount)
        {
            GameManager game = GameManager.Instance;
            if (game == null || (game.State != GameState.Playing && game.State != GameState.LevelUp)) return;
            Xp += Mathf.Max(0f, amount);
            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                Pending++;
                if (OnLevelUp != null) OnLevelUp(Level);
            }
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            VoyageDirector v = VoyageDirector.Instance;
            GameManager game = GameManager.Instance;
            if (v == null || v.Stage == 0 || game == null || !game.IsPlaying || game.lightMeter == null) return;
            game.lightMeter.Add(zoneLightRefill);
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            // Hold the freeze: short hit-stops and slow motions restore the time scale when they end.
            if (game.State == GameState.LevelUp) { Time.timeScale = 0f; return; }

            if (Pending > 0 && game.State == GameState.Playing && !PhotoMode.IsActive
                && game.lightMeter != null && !game.lightMeter.IsEmpty && CardPickView.Instance != null)
            {
                Celebrate();
                game.BeginLevelUp();
                OpenPick();
            }
        }

        void OpenPick()
        {
            PickingLevel = Level - Pending + 1;
            CardPickView.Instance.Open(RunCards.Offer(3, PickingLevel), PickingLevel, Choose);
        }

        void Choose(Card card)
        {
            RunCards.Take(card);
            Pending = Mathf.Max(0, Pending - 1);
            if (Pending > 0) { OpenPick(); return; }

            GameManager game = GameManager.Instance;
            if (game == null) return;
            game.EndLevelUp();
            if (ease != null) StopCoroutine(ease);
            ease = StartCoroutine(EaseBackIn());
        }

        // A burst of light from the boat as the run freezes.
        void Celebrate()
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 p = boat.transform.position;
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, 6f, 3.5f, 1.2f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.2f, 0.35f);
        }

        // Out of the freeze through a moment of slow motion, so the player can get their bearings.
        IEnumerator EaseBackIn()
        {
            float t = 0f;
            while (t < 1f)
            {
                GameManager game = GameManager.Instance;
                if (game == null || game.State != GameState.Playing) break;
                t += Time.unscaledDeltaTime / Mathf.Max(0.05f, resumeEase);
                TimeEffects.Set(TimeEffect.LevelEase, Mathf.Lerp(0.25f, 1f, t * t));
                yield return null;
            }
            TimeEffects.Clear(TimeEffect.LevelEase);
            ease = null;
        }
    }
}
