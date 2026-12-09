// AmbientWhale: a 14 m humpback whale that breaches far out at sea now and then.
//
// Pure scenery, never an obstacle. Every 20-40 seconds it bursts out of the
// water off to one side of the lane, steep and rolling, and crashes down on its
// side with a huge splash and ripple (BreachMotion has the real numbers). It
// plays in the menu as well as during a run, so the sea always feels alive.

using UnityEngine;

namespace StarlitTides
{
    public class AmbientWhale : MonoBehaviour
    {
        public Transform whale;
        public GameObject splashVfx;
        [Tooltip("Seconds between breaches (random in this range).")]
        public Vector2 interval = new Vector2(20f, 40f);
        [Tooltip("Body length in metres (the humpback model is 14 m).")]
        public float bodyLength = 14f;
        [Tooltip("Share of the body that clears the water at the top (random in this range).")]
        public Vector2 clearFraction = new Vector2(0.55f, 0.75f);
        [Tooltip("Pitch above the horizon as it leaves the water (degrees, random in this range).")]
        public Vector2 exitPitch = new Vector2(66f, 82f);
        [Tooltip("How far to the side of the lane it surfaces (metres).")]
        public Vector2 sideDistance = new Vector2(30f, 42f);   // just outside the channel buoys
        [Tooltip("How far ahead it surfaces (metres).")]
        public Vector2 aheadDistance = new Vector2(38f, 70f);   // closer, so the low camera sees it loom

        float nextBreach;
        float breachStart = -100f;
        BreachMotion motion;
        Vector3 origin;
        float heading;
        bool active, splashedOut, splashedIn;

        void Start()
        {
            nextBreach = Time.time + Random.Range(6f, 14f);
            if (whale != null) whale.gameObject.SetActive(false);
        }

        void Update()
        {
            if (whale == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused) return;

            if (!active && Time.time >= nextBreach) Begin();
            if (!active) return;

            float time = Time.time - breachStart;
            if (time > motion.Duration)
            {
                active = false;
                whale.gameObject.SetActive(false);
                return;
            }

            // The tide carries the whole scene toward the camera, so drift with it.
            Vector3 drift = Vector3.back * Tide() * time * 0.5f;
            motion.Pose(time, origin + drift, heading, out Vector3 position, out Quaternion rotation);
            whale.SetPositionAndRotation(position, rotation);

            OceanController ocean = OceanController.Instance;
            float surface = ocean != null ? ocean.GetWaterHeight(position) : 0f;
            if (!splashedOut && time > 0.12f)
            {
                splashedOut = true;
                Splash(origin + drift, 0.8f);
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayCue(AudioManager.SeaCue.WhaleSong, position, 0.8f);
                    AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, position);
                }
            }
            if (!splashedIn && time >= motion.SlamTime)
            {
                splashedIn = true;
                // The slam lands where most of the body is: a little ahead of the centre.
                Vector3 slam = position + whale.forward * bodyLength * 0.15f;
                slam.y = surface;
                Splash(slam, 1.6f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, slam);   // the deep whoomp of the landing
            }
        }

        void Begin()
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            origin = new Vector3(side * Random.Range(sideDistance.x, sideDistance.y), 0f, Random.Range(aheadDistance.x, aheadDistance.y));
            // Mostly side-on to the camera (the best silhouette), leaning toward the lane and the boat.
            Vector3 dir = new Vector3(-side, 0f, Random.Range(-0.9f, 0.4f)).normalized;
            heading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float roll = (Random.value < 0.5f ? -1f : 1f) * Random.Range(95f, 170f);
            motion = BreachMotion.Create(bodyLength, Random.Range(clearFraction.x, clearFraction.y), Random.Range(exitPitch.x, exitPitch.y), roll);

            // (It swims up from below first: the clock starts that long before it breaks the surface.)
            breachStart = Time.time + motion.ApproachTime;
            splashedOut = splashedIn = false;
            active = true;
            nextBreach = breachStart + motion.Duration + Random.Range(interval.x, interval.y);
            whale.gameObject.SetActive(true);
            motion.Pose(-motion.ApproachTime, origin + Vector3.back * Tide() * -motion.ApproachTime * 0.5f, heading, out Vector3 p, out Quaternion r);
            whale.SetPositionAndRotation(p, r);
        }

        static float Tide() { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 0f; }

        void Splash(Vector3 at, float size)
        {
            Vector3 p = new Vector3(at.x, 0f, at.z);
            if (splashVfx != null && VfxLibrary.Instance != null) VfxLibrary.Instance.Play(splashVfx, p);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, 12f * size, 3f, 3f);
        }
    }
}
