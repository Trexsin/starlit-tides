// SeaPrizes: what a sea event or an activity is played for.
//
// Every event names its prize on the banner and under the zone's name, and pays it on top of the
// usual light, points and XP when it is done well (SeaEventDirector.WinPrize):
//
//   Card       a whole level: the card screen opens
//   Pearl      one pearl for the harbour
//   Starburst  the golden star's Starburst, there and then
//   Recharge   every ability is ready again
//   Ward       a small light circles the boat and takes the next hit for you (two at most)
//   Fill       the lantern is filled to the brim
//   Bright     orbs give 40% more light for a minute
//   Calm       light fades 40% slower for a minute
//
// A prize that would be wasted (a recharge with nothing recharging, a full lantern) becomes a ward.
// Bright and Calm go through RunModifiers like cards do (Apply runs at the end of Reset).

using UnityEngine;

namespace StarlitTides
{
    public enum Prize { None, Card, Pearl, Starburst, Recharge, Ward, Fill, Bright, Calm }

    public static class SeaPrizes
    {
        public const float Lasts = 60f;      // seconds of play for Bright and Calm
        public const int MaxWards = 2;
        const float BrightMul = 1.4f, CalmMul = 0.6f;

        static float brightLeft, calmLeft;
        static readonly Transform[] wardLights = new Transform[MaxWards];

        /// <summary>Hits that will still be taken for the boat.</summary>
        public static int Wards { get; private set; }
        public static bool BrightOn { get { return brightLeft > 0f; } }
        public static bool CalmOn { get { return calmLeft > 0f; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { brightLeft = calmLeft = 0f; Wards = 0; }

        public static string Name(Prize p)
        {
            switch (p)
            {
                case Prize.Card: return "A FREE CARD";
                case Prize.Pearl: return "A PEARL";
                case Prize.Starburst: return "STARBURST";
                case Prize.Recharge: return "ABILITIES READY";
                case Prize.Ward: return "A WARD";
                case Prize.Fill: return "A FULL LANTERN";
                case Prize.Bright: return "BRIGHT ORBS";
                case Prize.Calm: return "A SLOW FLAME";
                default: return "";
            }
        }

        /// <summary>What it does, for the moment it is won.</summary>
        static string Says(Prize p)
        {
            switch (p)
            {
                case Prize.Recharge: return "every ability is ready";
                case Prize.Ward: return "the next hit is taken for you";
                case Prize.Bright: return "orbs give 40% more light for a minute";
                case Prize.Calm: return "light fades 40% slower for a minute";
                default: return "";
            }
        }

        public static Color Tint(Prize p)
        {
            switch (p)
            {
                case Prize.Card: return new Color(1f, 0.82f, 0.45f);
                case Prize.Pearl: return new Color(0.95f, 0.9f, 1f);
                case Prize.Starburst: return new Color(1f, 0.75f, 0.3f);
                case Prize.Recharge: return new Color(0.5f, 0.75f, 1f);
                case Prize.Ward: return new Color(0.55f, 0.95f, 1f);
                case Prize.Fill: return new Color(1f, 0.7f, 0.45f);
                case Prize.Bright: return new Color(0.6f, 1f, 0.75f);
                default: return new Color(0.75f, 0.7f, 1f);
            }
        }

        public static PropShape Shape(Prize p)
        {
            switch (p)
            {
                case Prize.Card: return PropShape.Lotus;
                case Prize.Starburst: return PropShape.Star;
                case Prize.Recharge: return PropShape.Crystal;
                case Prize.Ward: return PropShape.Chevron;
                case Prize.Calm: return PropShape.Lantern;
                case Prize.Bright: return PropShape.Spark;
                default: return PropShape.Orb;
            }
        }

        public static string Coloured(Prize p) { return "<color=#" + ColorUtility.ToHtmlStringRGB(Tint(p)) + ">" + Name(p) + "</color>"; }

        /// <summary>The prize an event offers right now: a recharge is no use before the first ability.</summary>
        public static Prize Offered(Prize p)
        {
            AbilitySystem a = AbilitySystem.Instance;
            return p == Prize.Recharge && (a == null || !a.HasAny) ? Prize.Ward : p;
        }

        public static void Give(Prize p)
        {
            GameManager game = GameManager.Instance;
            BoatController boat = BoatController.Instance;
            if (p == Prize.None || game == null || !game.IsPlaying || boat == null) return;
            LightMeter meter = game.lightMeter;
            AbilitySystem abilities = AbilitySystem.Instance;
            if (p == Prize.Recharge && (abilities == null || !abilities.AnyRecharging(null))) p = Prize.Ward;
            if (p == Prize.Fill && (meter == null || meter.Value > meter.MaxValue * 0.9f)) p = Prize.Ward;

            // (the popup first: a pearl or a card adds its own line to it)
            string says = Says(p);
            if (HudView.Instance != null) HudView.Instance.Popup(Coloured(p) + (says.Length > 0 ? "  <size=55%>" + says + "</size>" : ""));
            switch (p)
            {
                case Prize.Card: ActivityDirector.BonusXp(1f); break;
                case Prize.Pearl: Pearls.Earn(1); break;
                case Prize.Starburst: if (PowerUpManager.Instance != null) PowerUpManager.Instance.StartStarburst(boat.transform.position); break;
                case Prize.Recharge: abilities.FeedOthers(null, 1f); break;
                case Prize.Ward: Wards = Mathf.Min(MaxWards, Wards + 1); break;
                case Prize.Fill: meter.Add(meter.MaxValue); break;
                case Prize.Bright: brightLeft = Lasts; RunCards.Rebuild(); break;
                case Prize.Calm: calmLeft = Lasts; RunCards.Rebuild(); break;
            }

            Vector3 at = boat.transform.position;
            Color c = Tint(p);
            AbilityFx.Flare(at + Vector3.up, 7f, c * 2.2f, 0.45f);
            AbilityFx.Pillar(at, 16f, 1.4f, c * 1.6f, 0.7f);
            AbilityFx.Motes(at, 22, c * 1.2f, 2.6f, 2.2f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectChain();
        }

        /// <summary>Called at the end of RunModifiers.Reset.</summary>
        public static void Apply()
        {
            if (brightLeft > 0f) RunModifiers.OrbLightMul *= BrightMul;
            if (calmLeft > 0f) RunModifiers.DrainMul *= CalmMul;
        }

        /// <summary>A new run: nothing carries over.</summary>
        public static void Clear()
        {
            bool on = brightLeft > 0f || calmLeft > 0f;
            brightLeft = calmLeft = 0f;
            Wards = 0;
            if (on) RunCards.Rebuild();
        }

        /// <summary>Every frame (SeaEventDirector): the minute runs down while sailing, and the wards circle the boat.</summary>
        public static void Tick(Transform home, bool playing)
        {
            if (playing && (brightLeft > 0f || calmLeft > 0f))
            {
                bool bright = brightLeft > 0f, calm = calmLeft > 0f;
                brightLeft = Mathf.Max(0f, brightLeft - Time.deltaTime);
                calmLeft = Mathf.Max(0f, calmLeft - Time.deltaTime);
                bool brightOver = bright && brightLeft <= 0f, calmOver = calm && calmLeft <= 0f;
                if (brightOver || calmOver)
                {
                    RunCards.Rebuild();
                    if (HudView.Instance != null) HudView.Instance.PopupIfQuiet(brightOver ? "The orbs dim again" : "The flame burns as before");
                }
            }

            BoatController boat = BoatController.Instance;
            for (int i = 0; i < MaxWards; i++)
            {
                bool on = i < Wards && boat != null;
                if (!on) { if (wardLights[i] != null && wardLights[i].gameObject.activeSelf) wardLights[i].gameObject.SetActive(false); continue; }
                if (wardLights[i] == null)
                {
                    Color c = Tint(Prize.Ward);
                    MeshRenderer r = PropLook.Child(home, "Ward", PropMeshes.Get(PropShape.Chevron), PropLook.Shared(c * 2f, 1.5f, 0.6f));
                    r.transform.localScale = Vector3.one * 0.6f;
                    wardLights[i] = r.transform;
                }
                if (!wardLights[i].gameObject.activeSelf) wardLights[i].gameObject.SetActive(true);
                float a = Time.time * 2.4f + i * Mathf.PI;
                wardLights[i].position = boat.transform.position + new Vector3(Mathf.Cos(a) * 1.9f, 0.9f + Mathf.Sin(Time.time * 3f + i) * 0.12f, Mathf.Sin(a) * 1.9f);
                wardLights[i].rotation = Quaternion.Euler(0f, Time.time * 160f, 0f);
            }
        }

        /// <summary>A ward takes a hit (asked last, after the abilities).</summary>
        public static bool TryBlock(Obstacle obstacle)
        {
            if (Wards <= 0 || obstacle == null || obstacle.lightDamage <= 0f) return false;
            Wards--;
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                Vector3 p = boat.transform.position;
                Color c = Tint(Prize.Ward) * 2.2f;
                AbilityFx.Flare(p + Vector3.up * 0.8f, 6f, c, 0.3f);
                AbilityFx.Sparks(p + Vector3.up * 0.8f, 26, c, 7f, 0.55f, 0.2f);
            }
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.2f, 0.3f);
            if (HudView.Instance != null) HudView.Instance.Popup("THE WARD TOOK IT");
            return true;
        }
    }
}
