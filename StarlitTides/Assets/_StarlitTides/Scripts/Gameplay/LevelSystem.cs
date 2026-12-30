// LevelSystem: orbs are XP too.
//
// Every orb still refills light, and also gives XP:
//   0.5 XP per orb (half that for orbs a stunned creature drops), a little more
//   on a big combo (+0.05 per step of the combo multiplier, so +0.5 at x6), +1
//   for a secret orb found in the lighthouse beam, double during Starburst,
//   times RunModifiers.XpMul. A Perfect Chain gives +1 (OrbSpawner); a
//   completed activity gives 35% of a level, a sea event 20%, a calmed boss 50%
//   (ActivityDirector.BonusXp).
// XP needed for the next level grows exponentially: 30, then x1.4 each level
// (30, 42, 59, 82, 115, 161, 226, 316, 442, 619 ...). The first level comes
// about a minute in; a good run leaves Lantern Bay (boss included) at level
// 3, a near-flawless one at 4; the end of Aurora Deep is about level 9, so
// Mythic cards (level 10) are for long runs, and every level after that is a
// real climb.
//
// A level-up is a moment: the run slows for a beat, a ring of light washes
// over the sea, a chime climbs a little higher with each level, then the run
// freezes (GameState.LevelUp) and CardPickView offers three cards (two once
// Moonlit Gamble is held; its own two extra picks still offer three). Taking a
// new card when its group's slots are full asks which held card it replaces
// (RunCards.NeedsReplace); an offer with such a card can also be turned down,
// for nothing in return, so nobody is forced to give up a card. Several level-ups
// in a row are picked one after another before the run continues, which eases
// back in from slow motion.
// At level 8 a fourth ability slot opens.
//
// Each new zone after the first also gives back a little light.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class LevelSystem : MonoBehaviour
    {
        public static LevelSystem Instance { get; private set; }

        /// <summary>The new level.</summary>
        public static event Action<int> OnLevelUp;

        [Header("XP curve")]
        public float firstLevelXp = 30f;
        [Tooltip("Each level needs this many times the XP of the one before.")]
        public float xpGrowth = 1.4f;

        [Header("XP from orbs")]
        public float xpPerOrb = 0.5f;
        [Tooltip("Extra XP per orb for each step of the combo multiplier above x1.")]
        public float comboBonusPerStep = 0.05f;
        public float secretOrbBonus = 1f;

        [Header("Flow")]
        [Tooltip("Light given back when a new zone starts (after the first).")]
        public float zoneLightRefill = 0.15f;
        [Tooltip("Real seconds the game takes to ease back to full speed after a pick.")]
        public float resumeEase = 0.5f;
        [Tooltip("Real seconds of slow motion before the card screen opens.")]
        public float levelBeat = 0.45f;

        public int Level { get; private set; } = 1;
        public float Xp { get; private set; }
        public int Pending { get; private set; }
        public float XpToNext { get { return Mathf.Round(firstLevelXp * Mathf.Pow(xpGrowth, Level - 1)); } }
        public float Progress01 { get { return Mathf.Clamp01(Xp / Mathf.Max(1f, XpToNext)); } }
        /// <summary>The level the current card pick is for.</summary>
        public int PickingLevel { get; private set; }

        /// <summary>True while cards are still to be picked (levels, or Moonlit Gamble's extra ones).</summary>
        public bool Owed { get { return Pending > 0 || extraPicks > 0; } }

        int extraPicks;      // picks still owed by Moonlit Gamble, taken before the next level's
        bool pickingExtra;   // the offer on screen is one of them
        int redraws;         // offers that can still be drawn again this voyage (Blank Page, the Wayfarer's own)

        Coroutine ease, beat;
        List<Card> offer;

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
            extraPicks = 0;
            pickingExtra = false;
            redraws = SkinForms.Redraws;
            if (beat != null) { StopCoroutine(beat); beat = null; TimeEffects.Clear(TimeEffect.LevelEase); }
            RunCards.Clear();
        }

        void HandleOrb(Orb orb)
        {
            float worth = orb != null ? orb.xpValue : 1f;
            float xp = xpPerOrb * worth;
            ComboSystem combo = ComboSystem.Instance;
            if (combo != null && combo.Multiplier > 1f) xp += (combo.Multiplier - 1f) / Mathf.Max(0.01f, combo.multiplierPerStep) * comboBonusPerStep * worth;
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
            game.lightMeter.Add(zoneLightRefill + RunModifiers.ZoneRefillAdd);
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            // Hold the freeze: short hit-stops and slow motions restore the time scale when they end.
            if (game.State == GameState.LevelUp) { Time.timeScale = 0f; return; }

            if (Pending > 0 && beat == null && game.State == GameState.Playing && !PhotoMode.IsActive && !BossCinematic.Playing
                && game.lightMeter != null && !game.lightMeter.IsEmpty && CardPickView.Instance != null)
                beat = StartCoroutine(LevelBeat());
            // Moonlit Gamble is struck between zones, not at a level: its cards follow at once.
            else if (extraPicks > 0 && Pending == 0 && beat == null && game.State == GameState.Playing && !PhotoMode.IsActive && !BossCinematic.Playing
                && game.lightMeter != null && !game.lightMeter.IsEmpty && CardPickView.Instance != null && !CardPickView.Instance.IsOpen)
            {
                if (ease != null) { StopCoroutine(ease); ease = null; TimeEffects.Clear(TimeEffect.LevelEase); }
                game.BeginLevelUp();
                OpenPick();
            }
        }

        // The beat before the card screen: slow motion, a ring of light, the chime. Then the freeze.
        IEnumerator LevelBeat()
        {
            if (ease != null) { StopCoroutine(ease); ease = null; }
            int level = Level - Pending + 1;
            Celebrate(level);
            float t = 0f;
            while (t < levelBeat)
            {
                GameManager g = GameManager.Instance;
                if (g == null || g.State != GameState.Playing || PhotoMode.IsActive) break;
                t += Time.unscaledDeltaTime;
                TimeEffects.Set(TimeEffect.LevelEase, Mathf.Lerp(0.6f, 0.15f, t / levelBeat));
                yield return null;
            }
            TimeEffects.Clear(TimeEffect.LevelEase);
            beat = null;
            GameManager game = GameManager.Instance;
            // (Photo mode opened during the beat: the cards wait until it closes.)
            if (game == null || game.State != GameState.Playing || PhotoMode.IsActive || Pending <= 0 || CardPickView.Instance == null
                || game.lightMeter == null || game.lightMeter.IsEmpty) yield break;
            game.BeginLevelUp();
            OpenPick();
        }

        /// <summary>Moonlit Gamble: more cards right after this one.</summary>
        public void GrantExtraPicks(int count) { extraPicks += count; }

        void OpenPick()
        {
            pickingExtra = extraPicks > 0;
            PickingLevel = pickingExtra ? Level - Pending : Level - Pending + 1;   // (an extra pick belongs to the last level picked for)
            offer = RunCards.Offer(pickingExtra ? 3 : RunModifiers.OfferSize, PickingLevel);
            ShowOffer();
        }

        void ShowOffer()
        {
            CardPickView.Instance.OfferRedraw(redraws > 0 ? Redraw : (Action)null, redraws);
            if (pickingExtra) CardPickView.Instance.Open(offer, PickingLevel, Choose, Picked, "MOONLIT GAMBLE", extraPicks > 1 ? "Two more cards: take the first" : "One more card");
            else CardPickView.Instance.Open(offer, PickingLevel, Choose, Picked);
        }

        // Blank Page: other cards in place of these.
        void Redraw()
        {
            redraws--;
            SkinForms.Count(SkinForms.On.Redraw);
            offer = RunCards.Offer(pickingExtra ? 3 : RunModifiers.OfferSize, PickingLevel, offer);
            ShowOffer();
        }

        void Choose(Card card)
        {
            List<Card> rivals = RunCards.NeedsReplace(card, PickingLevel);
            if (rivals != null)
            {
                // Its slots are full: pick the card it replaces (or go back to the offer).
                CardPickView.Instance.OpenReplace(card, rivals, old => { RunCards.Replace(old, card); Picked(); }, ShowOffer);
                return;
            }
            RunCards.Take(card);
            Picked();
        }

        // A card was taken, or the offer was turned down.
        void Picked()
        {
            if (pickingExtra) extraPicks--;
            else Pending = Mathf.Max(0, Pending - 1);
            if (extraPicks > 0 || Pending > 0) { OpenPick(); return; }
            pickingExtra = false;

            GameManager game = GameManager.Instance;
            if (game == null) return;
            game.EndLevelUp();
            if (ease != null) StopCoroutine(ease);
            ease = StartCoroutine(EaseBackIn());
        }

        // A burst of light from the boat and a ring washing over the sea, with a harp sweep.
        void Celebrate(int level)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayLevelUp(level);
            if (level == UnlockSlotLevel && LittleStar.Instance != null) LittleStar.Say(LittleStar.Mood.Happy, "New ability slot!");
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 p = boat.transform.position;
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, 8f, 1.3f, 1.4f);
            Color gold = new Color(2.6f, 2.0f, 1.0f);
            AbilityFx.Flare(p + Vector3.up * 1f, 7f, gold, 0.5f);
            AbilityFx.Shockwave(p, 14f, gold * 0.6f, 0.9f);
            AbilityFx.Shockwave(p, 22f, gold * 0.25f, 1.3f);
            AbilityFx.Pillar(p, 18f, 1.6f, gold * 0.7f, 0.7f);
            AbilityFx.Motes(p, 24, gold * 0.5f, 3f, 2.2f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.2f, 0.35f);
        }

        /// <summary>The level at which the fourth ability slot opens.</summary>
        public const int UnlockSlotLevel = 8;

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
