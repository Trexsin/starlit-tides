// Pearls: the currency kept between runs, spent on upgrades in the harbour.
//
// Earned during a run and banked straight away, so quitting mid-run keeps them:
//
// Pearls are rare on purpose: a good run finds two or three, a short one often
// none, and harbour prices are small numbers to match.
//
//   zone under par     1 (nothing over par)            VoyageDirector.ClearZone
//   guardian calmed    1 (2 if flawless)               BossDirector.Calmed
//   distance           1 per 5 km, when the run ends   VoyageLog.EndRun
//   captain's log      1-3 per goal, claimed           VoyageLog.Claim (unscaled)
//   sea event prize    1: Shell Game, Argonaut Drift,  SeaPrizes.Give
//                      or bought in the Moonlit Market
//   (other events and activities pay score, XP and prizes)
//
// Every amount is scaled by RunModifiers.PearlMul (Pearl Diver, risky routes);
// fractions carry over to the next pearl earned in the same run.

using System;
using UnityEngine;

namespace StarlitTides
{
    public static class Pearls
    {
        const string Key = "ST_Pearls";

        static float carry;

        public static int Total { get { return SaveVault.GetInt(Key, 0); } }
        public static int RunEarned { get; private set; }
        public static event Action OnChanged;

        public static void BeginRun()
        {
            RunEarned = 0;
            carry = 0f;
        }

        /// <summary>Earns pearls (scaled by PearlMul), banks them and shows them on the popup. Returns how many.</summary>
        public static int Earn(int amount)
        {
            if (RunGuard.Tampered) return 0;
            float scaled = amount * RunModifiers.PearlMul + carry;
            int n = Mathf.FloorToInt(scaled + 0.001f);
            carry = Mathf.Max(0f, scaled - n);
            if (n <= 0) return 0;
            RunEarned += n;
            SaveVault.SetInt(Key, Total + n);
            SaveVault.Save();   // a few times a run at most, so a crash never loses them
            if (HudView.Instance != null) HudView.Instance.PopupAppend("<color=#F2E6FF>+" + n + (n == 1 ? " PEARL" : " PEARLS") + "</color>");
            if (OnChanged != null) OnChanged();
            return n;
        }

        /// <summary>Puts pearls straight into the harbour (refunds, log rewards): not scaled, no popup.</summary>
        public static void Refund(int amount)
        {
            if (amount <= 0) return;
            SaveVault.SetInt(Key, Total + amount);
            SaveVault.Save();
            if (OnChanged != null) OnChanged();
        }

        /// <summary>Pays for something, or returns false. Not written to disk yet: the caller adds what was
        /// bought and then calls SaveVault.Save, so a crash can't take the pearls and leave nothing.</summary>
        public static bool Spend(int amount)
        {
            if (amount <= 0 || Total < amount) return false;
            SaveVault.SetInt(Key, Total - amount);
            return true;
        }

        /// <summary>After a purchase is complete: the harbour screens refresh.</summary>
        public static void NotifyChanged() { if (OnChanged != null) OnChanged(); }
    }
}
