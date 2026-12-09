// Pearls: the currency kept between runs, spent on upgrades in the harbour.
//
// Earned during a run and banked straight away, so quitting mid-run keeps them:
//
//   zone cleared       1 (2 more under par)          VoyageDirector.ClearZone
//   boss calmed        3 (5 if flawless)              BossDirector.Calmed
//   activity done      1                              ActivityDirector.Finish
//   distance           1 per 800 m, when the run ends VoyageLog.EndRun
//   captain's log      a set amount per goal, claimed  VoyageLog.Claim (unscaled)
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

        public static int Total { get { return PlayerPrefs.GetInt(Key, 0); } }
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
            float scaled = amount * RunModifiers.PearlMul + carry;
            int n = Mathf.FloorToInt(scaled + 0.001f);
            carry = Mathf.Max(0f, scaled - n);
            if (n <= 0) return 0;
            RunEarned += n;
            PlayerPrefs.SetInt(Key, Total + n);
            PlayerPrefs.Save();   // a few times a run at most, so a crash never loses them
            if (HudView.Instance != null) HudView.Instance.PopupAppend("<color=#F2E6FF>+" + n + (n == 1 ? " PEARL" : " PEARLS") + "</color>");
            if (OnChanged != null) OnChanged();
            return n;
        }

        /// <summary>Puts pearls straight into the harbour (refunds, log rewards): not scaled, no popup.</summary>
        public static void Refund(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(Key, Total + amount);
            PlayerPrefs.Save();
            if (OnChanged != null) OnChanged();
        }

        public static bool Spend(int amount)
        {
            if (amount <= 0 || Total < amount) return false;
            PlayerPrefs.SetInt(Key, Total - amount);
            PlayerPrefs.Save();
            if (OnChanged != null) OnChanged();
            return true;
        }
    }
}
