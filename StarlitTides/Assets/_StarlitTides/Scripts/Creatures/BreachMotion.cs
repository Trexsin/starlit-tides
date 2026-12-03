// BreachMotion: how a big whale really breaches.
//
// Suction-cup tags on humpbacks (Segre et al. 2020, eLife 9:e51760) show
// whales leaving the water at up to ~9 m/s, pitched 14-82 degrees above the
// horizon, often rolled 90-180 degrees about their long axis. A full breach
// is steep: the head and up to about two thirds of the body clear the water
// while the tail stays low, and the whale twists and comes down on its side
// or back. It never flies level through the air.
//
// So the motion is split in two:
//   - the centre of mass follows a ballistic arc under real gravity (rise and
//     fall times are sqrt(2h/g), so a bigger whale hangs longer), drifting
//     forward a little along its heading
//   - the body stays steep on the way up, then tips forward and rolls onto its
//     side while it falls, slamming down at ~15 degrees
// After the slam it keeps sliding under for a moment instead of vanishing.
//
// Positions are relative to the spot where the whale breaks the surface.

using UnityEngine;

namespace StarlitTides
{
    public struct BreachMotion
    {
        public float length;        // body length (m)
        public float exitPitch;     // degrees above horizontal as it leaves the water
        public float apexPitch;     // at the top
        public float landPitch;     // when it slams back down
        public float roll;          // total roll about the long axis (signed degrees)
        public float startY, apexY, endY;   // centre of mass heights (m, water = 0)
        public float travel;        // forward drift of the centre over the breach (m)
        public float riseTime, fallTime, sinkTime;

        public float Duration { get { return riseTime + fallTime + sinkTime; } }
        /// <summary>Seconds from the start until the body slams back onto the water.</summary>
        public float SlamTime { get { return riseTime + fallTime * 0.86f; } }

        /// <summary>A breach for a whale 'length' metres long that clears 'clearFraction' of its body.</summary>
        public static BreachMotion Create(float length, float clearFraction, float exitPitch, float rollDegrees, float gravity = 9.81f)
        {
            BreachMotion m = new BreachMotion();
            m.length = length;
            m.exitPitch = Mathf.Clamp(exitPitch, 40f, 85f);
            m.apexPitch = m.exitPitch - 8f;
            m.landPitch = 15f;
            m.roll = rollDegrees;

            float half = length * 0.5f;
            // Start with the snout just under the surface.
            m.startY = -half * Mathf.Sin(m.exitPitch * Mathf.Deg2Rad) - 0.3f;
            // At the top 'clearFraction' of the (tilted) body is above the water.
            float sinApex = Mathf.Sin(m.apexPitch * Mathf.Deg2Rad);
            m.apexY = length * sinApex * (Mathf.Clamp(clearFraction, 0.3f, 0.85f) - 0.5f);
            m.endY = -length * 0.22f;
            m.travel = length * 0.3f;

            float g = Mathf.Max(1f, gravity);
            m.riseTime = Mathf.Sqrt(2f * Mathf.Max(0.5f, m.apexY - m.startY) / g);
            m.fallTime = Mathf.Sqrt(2f * Mathf.Max(0.5f, m.apexY - m.endY) / g);
            m.sinkTime = 0.9f;
            return m;
        }

        /// <summary>Centre offset (heading frame: x = 0, y = up, z = forward), pitch and roll at 'time' seconds.</summary>
        public void Evaluate(float time, out Vector3 offset, out float pitch, out float rollNow)
        {
            float flight = riseTime + fallTime;
            float y;
            if (time < riseTime)
            {
                // Rising: decelerating under gravity.
                float u = Mathf.Clamp01(time / riseTime);
                y = startY + (apexY - startY) * (1f - (1f - u) * (1f - u));
                pitch = Mathf.Lerp(exitPitch, apexPitch, u);
            }
            else if (time < flight)
            {
                // Falling: accelerating, and tipping forward onto its side.
                float v = Mathf.Clamp01((time - riseTime) / fallTime);
                y = apexY - (apexY - endY) * v * v;
                pitch = Mathf.Lerp(apexPitch, landPitch, v * v);
            }
            else
            {
                // Under water again: it keeps going, levelling out and sinking a little more.
                float w = Mathf.Clamp01((time - flight) / Mathf.Max(0.01f, sinkTime));
                y = endY - length * 0.12f * w;
                pitch = Mathf.Lerp(landPitch, 0f, w);
            }

            float k = Mathf.Clamp01(time / flight);
            float z = travel * (Mathf.Min(time, flight + sinkTime) / flight - 0.3f);
            offset = new Vector3(0f, y, z);

            // The roll starts as it leaves the water and is complete by the slam.
            float r = Mathf.Clamp01((k - 0.08f) / 0.78f);
            rollNow = roll * r * r * (3f - 2f * r);
        }

        /// <summary>World pose for a breach that starts at 'origin' (on the water) heading along 'yaw' degrees.</summary>
        public void Pose(float time, Vector3 origin, float yaw, out Vector3 position, out Quaternion rotation)
        {
            Evaluate(time, out Vector3 offset, out float pitch, out float rollNow);
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            position = origin + heading * offset;
            rotation = heading * Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, rollNow);
        }
    }
}
