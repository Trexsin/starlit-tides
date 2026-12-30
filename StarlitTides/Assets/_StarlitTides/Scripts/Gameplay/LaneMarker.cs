// LaneMarker: a glowing channel buoy or a small reef that marks the lane edge.
//
// It is pure decoration: it drifts with the tide like everything else, but has
// no collider, so it can never hit the boat (the boat can't reach it anyway).
// The light on top breathes slowly, each marker out of step with the others.

using UnityEngine;

namespace StarlitTides
{
    public class LaneMarker : DriftingObject
    {
        [Tooltip("The glow halo (and lamp) that pulses.")]
        public Transform glow;
        public float pulseSpeed = 1.4f;
        [Range(0f, 1f)] public float pulseAmount = 0.25f;
        [Tooltip("Gentle rocking on the waves (degrees).")]
        public float rockAngle = 6f;

        Vector3 glowScale = Vector3.one;
        float yaw;

        protected override bool UsesWaveTilt { get { return rockAngle > 0f; } }
        protected override float OrbitalSway { get { return 0.8f; } }
        protected override bool LingersBehind { get { return true; } }

        void Awake()
        {
            if (glow != null) glowScale = glow.localScale;
        }

        protected override void OnSpawned()
        {
            yaw = Random.Range(0f, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        protected override void Tick(float dt)
        {
            float t = Time.time + Seed;
            if (glow != null) glow.localScale = glowScale * (1f + Mathf.Sin(t * pulseSpeed) * pulseAmount);
            if (rockAngle > 0f)
            {
                // Tilts with the waves under it, plus a small rock of its own.
                transform.rotation = WaveTilt * Quaternion.Euler(Mathf.Sin(t * 0.9f) * rockAngle * 0.4f, yaw, Mathf.Cos(t * 0.7f) * rockAngle * 0.4f);
            }
        }
    }
}
