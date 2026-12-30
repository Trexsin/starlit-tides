// LightVision: darkness closes in as the boat's light fades.
//
// LightMeter shrinks the boat's own light as the meter drains; this adds the
// screen-space half. A post-processing Volume with a heavy dark vignette and lower
// exposure fades in below 50% light. Near empty it "breathes" like a dying
// flame. Each orb you collect pushes the darkness back. Past a zone's par time
// the rising dark (VoyageDirector.Dark01) closes the screen edges in too.

using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public class LightVision : MonoBehaviour
    {
        public LightMeter lightMeter;
        [Tooltip("Volume with the darkness effect. Its weight is set from the light meter.")]
        public Volume darknessVolume;

        [Tooltip("Darkness starts creeping in below this light value.")]
        [Range(0f, 1f)] public float startBelow = 0.5f;
        [Tooltip("How strong the darkness is when the light is empty.")]
        [Range(0f, 1f)] public float maxWeight = 1f;
        [Tooltip("How much of the darkness the rising dark (past par) can bring on its own.")]
        [Range(0f, 1f)] public float risingDarkWeight = 0.55f;

        /// <summary>Extra darkness an event asks for (0..1), such as the New Moon.</summary>
        public static float EventDarkness;

        float currentWeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { EventDarkness = 0f; }

        void Update()
        {
            if (lightMeter == null || darknessVolume == null) return;

            // 0 when the light is above startBelow, 1 when it's empty.
            float light = lightMeter.Burning ? 0.45f : lightMeter.SmoothValue;   // (From the Ashes: its own fire lights the sea)
            float darkness = 1f - Mathf.Clamp01(light / startBelow);
            darkness = darkness * darkness;   // gentle at first, strong near the end

            // Near empty, the darkness pulses slowly like a dying flame.
            if (darkness > 0.6f)
                darkness *= 0.9f + 0.1f * Mathf.Sin(Time.unscaledTime * 5f);

            // Ease toward the target so orb pickups push the dark back smoothly.
            VoyageDirector voyage = VoyageDirector.Instance;
            if (voyage != null) darkness = Mathf.Max(darkness, voyage.Dark01 * risingDarkWeight);
            darkness = Mathf.Max(darkness, Mathf.Max(EventDarkness, InkCloud.Darkness));
            if (BossCinematic.Playing) darkness *= 0.3f;   // a boss's entrance can be seen even with the light nearly gone
            float target = darkness * maxWeight;
            currentWeight = Mathf.MoveTowards(currentWeight, target, Time.unscaledDeltaTime * 1.5f);
            darknessVolume.weight = currentWeight;
        }
    }
}
