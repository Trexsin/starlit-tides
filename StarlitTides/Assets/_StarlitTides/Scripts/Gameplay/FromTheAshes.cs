// FromTheAshes: the Emberwing Phoenix's own ability, from its second form on (SkinForms). It isn't a card
// and has no key: it sets itself off when the lantern goes out, once a voyage (LightMeter.Relight).
//
// The boat burns on for 6 seconds, with embers strewn over the sea ahead. Catch 5 orbs (4 in the third
// form) before the fire dies and the phoenix is reborn with 25% light (40%). Miss, and the light is gone.
// It comes after Second Wind and before the revive, and uses up neither.

using UnityEngine;

namespace StarlitTides
{
    public class FromTheAshes : Ability
    {
        public const string CardId = "from_the_ashes";

        public FromTheAshes(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return -1; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        const float Burn = 6f;
        const int RingPoints = 48;
        static readonly Color Ember = new Color(3f, 0.5f, 0.22f);

        /// <summary>How far off orbs are drawn to the boat while it burns (0: it doesn't).</summary>
        public static float OrbPull { get; private set; }

        float left;                  // seconds of fire
        int caught;
        bool used;                   // this voyage
        float moteTimer;
        LightMeter meter;
        LineRenderer ring;

        int Need { get { return Rank >= 2 ? 4 : 5; } }
        public override float Ready01 { get { return left > 0f ? left / Burn : used ? 0f : 1f; } }

        protected override void OnGained() { used = false; Orb.OnCollected -= HandleOrb; Orb.OnCollected += HandleOrb; }
        protected override void OnLost() { Orb.OnCollected -= HandleOrb; }

        /// <summary>The light has just run out: true if the boat burns on instead.</summary>
        public bool Catch(LightMeter m)
        {
            BoatController boat = BoatController.Instance;
            if (Rank <= 0 || used || boat == null || m == null) return false;
            used = true;
            LastFired = Time.time;
            left = Burn;
            caught = 0;
            moteTimer = 0f;
            meter = m;
            meter.Burning = true;
            OrbPull = 3f;
            boat.GrantInvulnerability(1.5f);
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnEmbers(7, 0.8f, Burn - 0.6f);
            Vector3 p = boat.transform.position;
            AbilityFx.Flare(p + Vector3.up, 7f, Ember, 0.45f);
            AbilityFx.Sparks(p + Vector3.up * 0.6f, 40, Ember, 8f, 0.6f, 0.2f);
            AbilitySystem.Ripple(p, 6f, 1.6f, 1f);
            Haptics.Play(Haptics.Kind.Heavy);
            if (HudView.Instance != null) HudView.Instance.Popup("From the ashes: catch " + Need + " orbs");
            return true;
        }

        void HandleOrb(Orb orb)
        {
            if (left <= 0f) return;
            caught++;
            if (caught < Need && HudView.Instance != null) HudView.Instance.Popup(caught + " / " + Need);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            if (!playing || left <= 0f) return;
            left -= dt;
            Vector3 b = boat.transform.position;
            if (caught >= Need) { Rise(b, boat); return; }
            if (left <= 0f) { End(0f); return; }

            DrawRing(b);
            moteTimer -= dt;
            if (moteTimer > 0f) return;
            moteTimer = 0.05f;
            AbilityFx.Motes(b + Vector3.up * 0.5f, 2, Ember * 0.8f, 1.6f, 2.2f, 0.34f);
        }

        void Rise(Vector3 b, BoatController boat)
        {
            End(Rank >= 2 ? 0.4f : 0.25f);
            boat.GrantInvulnerability(2f);
            AbilityFx.Pillar(b, 22f, 2.4f, Ember * 0.8f, 0.9f);
            AbilityFx.Flare(b + Vector3.up, 10f, Ember, 0.5f);
            AbilityFx.Sparks(b + Vector3.up * 0.8f, 70, Ember, 11f, 0.7f, 0.24f);
            AbilitySystem.Ripple(b, 9f, 2.2f, 1.3f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.35f, 0.5f);
            Haptics.Play(Haptics.Kind.Heavy);
            if (HudView.Instance != null) HudView.Instance.Popup("Reborn");
            SkinForms.Count(SkinForms.On.Reborn);
        }

        void End(float light)
        {
            left = 0f;
            Hide();
            if (meter != null) meter.EndBurning(light);
        }

        // A ring of fire on the water round the boat, as long as the time left.
        void DrawRing(Vector3 b)
        {
            if (ring == null)
            {
                var go = new GameObject("Ashes Ring");
                go.transform.SetParent(sys.transform, false);
                ring = go.AddComponent<LineRenderer>();
                ring.sharedMaterial = AbilityFx.RibbonMaterial;
                ring.useWorldSpace = true;
                ring.widthMultiplier = 0.3f;
                ring.positionCount = RingPoints;
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.receiveShadows = false;
            }
            ring.gameObject.SetActive(true);
            float arc = Mathf.Clamp01(left / Burn) * Mathf.PI * 2f;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = arc * i / (RingPoints - 1f);
                Vector3 p = b + new Vector3(Mathf.Sin(a) * 3.8f, 0f, Mathf.Cos(a) * 3.8f);
                p.y = AbilitySystem.WaterHeight(p) + 0.3f;
                ring.SetPosition(i, p);
            }
            ring.startColor = ring.endColor = left < 2f && Mathf.Repeat(left * 4f, 1f) < 0.4f ? new Color(1f, 0.85f, 0.6f) : new Color(1f, 0.28f, 0.12f);
        }

        public override void Hide()
        {
            OrbPull = 0f;
            if (left > 0f) { left = 0f; if (meter != null) meter.Burning = false; }   // the voyage ended or began anew
            if (ring != null && ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
        }
    }
}
