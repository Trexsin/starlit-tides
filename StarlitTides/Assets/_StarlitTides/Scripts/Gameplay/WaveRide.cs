// WaveRide: the Indigo Tide's own ability, from its second form on (SkinForms). It isn't a card and
// has no key: a dash forward sets it off whenever it has recharged.
//
// A painted wave rises behind the boat and carries it: for 2 seconds (3 in the third form) the whole
// sea rushes past as fast as in a dash (BoatController.RideWave). It protects from nothing, so it is
// up to the captain where to use it, and a hit throws the boat off the wave.

using UnityEngine;

namespace StarlitTides
{
    public class WaveRide : Ability
    {
        public const string CardId = "wave_ride";

        public WaveRide(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return -1; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        static readonly Color Spray = new Color(0.8f, 1.1f, 1.7f);
        const float RiseTime = 0.3f, FallTime = 0.45f;
        const float Early = 0.3f;   // a dash this many seconds before it has recharged still counts

        Transform wave;
        float up;            // 0 no wave, 1 at its full height
        float sprayTimer;
        float rideEnds;      // when the ride under way runs out (0: none)
        bool told;           // its name is shown once a voyage

        protected override void OnGained() { told = false; }

        public override void OnDash(BoatController boat)
        {
            if (wait > Early || boat.IsAirborne || boat.DashDirection.z <= 0.4f) return;
            wait = cooldown;
            LastFired = Time.time;
            boat.RideWave(R(2f, 3f));
            rideEnds = Time.time + R(2f, 3f);
            sprayTimer = 0f;
            if (SpeedFx.Instance != null) SpeedFx.Instance.AddKick(1.5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, boat.transform.position, 0.6f);
            if (!told && HudView.Instance != null) HudView.Instance.Popup("WAVE RIDE");
            told = true;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(24f, 18f);
            if (playing) wait -= dt * Haste;
            bool riding = boat.IsRiding;
            if (rideEnds > 0f && !riding)
            {
                if (Time.time >= rideEnds) SkinForms.Count(SkinForms.On.Ride);   // (a hit ends it early)
                rideEnds = 0f;
            }
            up = Mathf.MoveTowards(up, riding ? 1f : 0f, dt / (riding ? RiseTime : FallTime));
            if (up <= 0f) { Hide(); return; }
            if (wave == null && !Build()) return;

            // It stands on the water behind the stern, and swings with the boat.
            Vector3 b = boat.transform.position;
            float yaw = boat.visual != null ? boat.visual.eulerAngles.y : 0f;
            b.y = AbilitySystem.WaterHeight(b - Vector3.forward * 1.5f);
            wave.SetPositionAndRotation(b, Quaternion.Euler(0f, yaw, 0f));
            float high = Mathf.SmoothStep(0f, 1f, up);
            wave.localScale = new Vector3(Mathf.Lerp(0.8f, 1f, high), Mathf.Max(0.02f, high * (1f + 0.05f * Mathf.Sin(Time.time * 7f))), Mathf.Lerp(0.8f, 1f, high));
            wave.gameObject.SetActive(true);

            // Spray flies off both shoulders of the wave.
            sprayTimer -= dt;
            if (!riding || !playing || sprayTimer > 0f) return;
            sprayTimer = 0.06f;
            for (int side = -1; side <= 1; side += 2)
                AbilityFx.Sparks(wave.TransformPoint(new Vector3(side * 2.4f, 0.4f, -1.2f)), 2, Spray, 3.5f, 0.7f, 0.12f);
        }

        bool Build()
        {
            GameObject prefab = Resources.Load<GameObject>("BoatSkins/indigo_ridden_wave");
            if (prefab == null) return false;
            wave = Object.Instantiate(prefab, sys.transform).transform;
            return true;
        }

        public override void Hide()
        {
            up = rideEnds = 0f;
            if (wave != null && wave.gameObject.activeSelf) wave.gameObject.SetActive(false);
        }
    }
}
