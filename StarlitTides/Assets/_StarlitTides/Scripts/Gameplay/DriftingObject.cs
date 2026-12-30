// DriftingObject: the base class for everything the tide carries toward you
// (orbs, rocks, logs, jellyfish).
//
// Every frame it:
//   1. moves toward the camera (-Z) at the tide speed, plus its own drift
//   2. floats on the waves: it rises and falls on a damped spring (buoyancy
//      against its own weight, so it lags a wave a touch and settles), and
//      objects that opt in tilt with the slope under them and drift in the
//      little circles the water itself makes under each passing wave
//   3. goes back to the pool once it has passed behind the camera
// Child classes add their own behaviour in OnSpawned() and Tick().

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public abstract class DriftingObject : MonoBehaviour
    {
        [Header("Drift")]
        [Tooltip("Height above (+) or below (-) the water surface.")]
        public float floatOffset = 0f;
        public float bobAmplitude = 0.1f;
        public float bobSpeed = 1.5f;
        [Tooltip("Extra movement on top of the tide, in m/s.")]
        public Vector3 extraDrift = Vector3.zero;
        [Tooltip("Remove the object when it goes behind this Z.")]
        public float despawnZ = -28f;
        [Tooltip("Remove the object when it drifts further than this from the lane centre (X). Scenery far out at sea uses a bigger value.")]
        public float despawnX = 45f;
        [Tooltip("1 = ride the waves fully, 0 = stay at a fixed height.")]
        [Range(0f, 1f)] public float followWaves = 1f;

        public float SpawnTime { get; private set; }
        // A random number per object, so they don't all bob in sync.
        protected float Seed { get; private set; }

        // Floating: the height it is springing toward, its vertical speed, the smoothed
        // wave tilt and the orbital drift applied last frame (taken off again before moving).
        float heaveY, heaveVelocity;
        bool heaveReady;
        Quaternion waveTilt = Quaternion.identity;
        Vector3 lastSway;

        /// <summary>The tilt of the water under the object (only for UsesWaveTilt objects).
        /// Subclasses put it in front of their own rotation: WaveTilt * Quaternion.Euler(0, yaw, 0).</summary>
        protected Quaternion WaveTilt { get { return waveTilt; } }
        /// <summary>True for things that lie on the water and should tilt with it (logs, buoys, lanterns).</summary>
        protected virtual bool UsesWaveTilt { get { return false; } }
        /// <summary>Half the size of the part resting on the water: the slope is measured across it.</summary>
        protected virtual float TiltRadius { get { return 0.8f; } }
        /// <summary>How much the object follows the water's orbits sideways (0 = not at all).</summary>
        protected virtual float OrbitalSway { get { return 0f; } }

        /// <summary>May drift on behind the boat while the player looks that way. Only for things nothing counts:
        /// orbs and creatures always leave at the same place, so looking around never changes the run.</summary>
        protected virtual bool LingersBehind { get { return false; } }

        // Every drifting object currently in the world. The spawners use this to
        // avoid putting things on top of each other.
        static List<DriftingObject> activeObjects = new List<DriftingObject>();
        public static IReadOnlyList<DriftingObject> Active { get { return activeObjects; } }

        protected virtual void OnEnable()
        {
            SpawnTime = Time.time;
            Seed = Random.value * 100f;
            heaveReady = false;
            heaveVelocity = 0f;
            waveTilt = Quaternion.identity;
            lastSway = Vector3.zero;
            activeObjects.Add(this);
            OnSpawned();
        }

        protected virtual void OnDisable()
        {
            activeObjects.Remove(this);
        }

        // Called every time the object comes out of the pool.
        protected virtual void OnSpawned() { }

        // Called every frame after moving.
        protected virtual void Tick(float dt) { }

        protected virtual void Update()
        {
            float dt = Time.deltaTime;
            OceanController ocean = OceanController.Instance;

            float tideSpeed = 6f;
            if (ocean != null) tideSpeed = ocean.tideSpeed;

            // 1. Drift with the tide.
            Vector3 position = transform.position - lastSway;
            position += (Vector3.back * tideSpeed + extraDrift) * dt;

            // 2. Float on the water and bob gently.
            float waterHeight = 0f;
            if (ocean != null) waterHeight = ocean.GetWaterHeight(position);
            float bob = Mathf.Sin((Time.time + Seed) * bobSpeed) * bobAmplitude;
            float target = waterHeight * followWaves + floatOffset + bob;
            if (!heaveReady || followWaves <= 0f || dt <= 0f || Mathf.Abs(target - heaveY) > 2f)
            {
                heaveY = target;
                heaveVelocity = 0f;
                heaveReady = true;
            }
            else
            {
                // Buoyancy is a spring (more of the object under water = more lift) damped
                // by the water. Bigger things bob slower; all of them follow a swell closely
                // but trail the short chop a little and overshoot a touch.
                float omega = 7.5f / Mathf.Sqrt(Mathf.Max(TiltRadius, 0.35f));
                heaveVelocity += (omega * omega * (target - heaveY) - 2f * 0.45f * omega * heaveVelocity) * dt;
                heaveY += heaveVelocity * dt;
            }
            position.y = heaveY;

            // Loose floating things ride the water's orbits: forward on a crest, back in a trough.
            lastSway = Vector3.zero;
            if (ocean != null && OrbitalSway > 0f && followWaves > 0f)
                lastSway = ocean.GetOrbitalOffset(position) * (OrbitalSway * followWaves);

            // Tilt with the slope across the object (four samples around it).
            if (ocean != null && UsesWaveTilt)
            {
                float r = TiltRadius;
                float dx = ocean.GetWaterHeight(position + Vector3.right * r) - ocean.GetWaterHeight(position + Vector3.left * r);
                float dz = ocean.GetWaterHeight(position + Vector3.forward * r) - ocean.GetWaterHeight(position + Vector3.back * r);
                Vector3 normal = new Vector3(-dx / (2f * r), 1f, -dz / (2f * r)).normalized;
                Quaternion slope = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, normal, followWaves));
                waveTilt = Quaternion.Slerp(waveTilt, slope, 1f - Mathf.Exp(-6f * dt));
            }

            transform.position = position + lastSway;
            Tick(dt);

            // 3. Gone past the camera (or far off to the side)? Back to the pool.
            // (While the player looks back, scenery and rocks drift on a little: they would vanish in plain view.)
            float end = LingersBehind ? despawnZ - 45f * OrbitCamera.LookingBack : despawnZ;
            if (position.z < end || Mathf.Abs(position.x) > despawnX) Despawn();
        }

        public void Despawn()
        {
            PoolManager.Despawn(gameObject);
        }
    }
}
