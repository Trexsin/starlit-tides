// RunModifiers: every multiplier that can change during one run.
//
// Cards picked on level-up and the Tide Pact write into these; the game reads
// them in the one place that already decides each value:
//
//   DrainMul, OrbLightMul, TideMul   DifficultyManager (DrainPerSecond, OrbValue, TideSpeed)
//   EmberOrbAdd                      Orb (extra light from an orb caught while the lantern is under EmberBelow)
//   MaxLightAdd                      LightMeter (the meter can hold more than 100%)
//   DashCooldownMul, DashInvulnAdd   BoatController
//   DamageTakenMul, CreatureDamageMul BoatController.TakeHit
//   ComboWindowAdd                   ComboSystem
//   ScoreMul                         ScoreManager.TotalMultiplier
//   StarburstAdd, GoldenStarMul      PowerUpManager
//   EncounterGapMul                  EncounterDirector
//   StrikersAdd, TelegraphMul        AttackDirector (how many creatures strike at once, warning time)
//   XpMul                            LevelSystem
//   MagnetRadius                     Orb (orbs drift to the boat from this far away)
//   NearMissLight                    NearMissDetector (light given back for a near miss)
//   PearlMul                         Pearls.Earn
//   AbilityHaste, EchoChance         Ability (recharge speed; chance to recharge at once after firing)
//   SecondWind                       AbilitySystem (relight once per zone)
//   Luck                             RunCards.Offer (Rare and better cards more likely)
//   OfferSize                        LevelSystem (how many cards a level offers)
//   ZoneRefillAdd                    LevelSystem (extra light when a new zone starts)
//
// Everything goes back to neutral when a run starts (GameManager.StartRun);
// harbour upgrades, the boat's form (SkinForms), the Tide Pact and the chosen route are added
// back on every reset.

namespace StarlitTides
{
    public static class RunModifiers
    {
        public static float DrainMul = 1f;
        public static float OrbLightMul = 1f;
        /// <summary>Last Ember works while the lantern holds less light than this.</summary>
        public const float EmberBelow = 0.3f;
        public static float EmberOrbAdd = 0f;
        public static float TideMul = 1f;
        public static float MaxLightAdd = 0f;
        public static float DashCooldownMul = 1f;
        public static float DashInvulnAdd = 0f;
        public static float DamageTakenMul = 1f;
        public static float CreatureDamageMul = 1f;
        public static float ComboWindowAdd = 0f;
        public static float ScoreMul = 1f;
        public static float StarburstAdd = 0f;
        public static float GoldenStarMul = 1f;
        public static float EncounterGapMul = 1f;
        public static int StrikersAdd = 0;
        public static float TelegraphMul = 1f;
        public static float XpMul = 1f;
        public static float MagnetRadius = 0f;
        public static float NearMissLight = 0f;
        public static float PearlMul = 1f;
        public static float AbilityHaste = 1f;
        public static float EchoChance = 0f;
        public static bool SecondWind;
        public static float Luck = 0f;
        public static int OfferSize = 3;
        public static float ZoneRefillAdd = 0f;

        public static void Reset()
        {
            DrainMul = 1f;
            OrbLightMul = 1f;
            EmberOrbAdd = 0f;
            TideMul = 1f;
            MaxLightAdd = 0f;
            DashCooldownMul = 1f;
            DashInvulnAdd = 0f;
            DamageTakenMul = 1f;
            CreatureDamageMul = 1f;
            ComboWindowAdd = 0f;
            ScoreMul = 1f;
            StarburstAdd = 0f;
            GoldenStarMul = 1f;
            EncounterGapMul = 1f;
            StrikersAdd = 0;
            TelegraphMul = 1f;
            XpMul = 1f;
            MagnetRadius = 0f;
            NearMissLight = 0f;
            PearlMul = 1f;
            AbilityHaste = 1f;
            EchoChance = 0f;
            SecondWind = false;
            Luck = 0f;
            OfferSize = 3;
            ZoneRefillAdd = 0f;
            Harbour.Apply();
            SkinForms.Apply();
            TidePact.Apply();
            RouteChoice.ApplyCurrent();
            SeaPrizes.Apply();
        }
    }
}
