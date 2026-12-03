// BoatController: steers, dashes and floats the paper boat.
//
// The boat stays inside the "play lane" (its size comes from PlayArea).
// It never really travels forward: the tide carries everything else toward it.
//
// - Steering: the velocity eases toward the input, so it feels smooth.
// - Dash (Space): a quick burst of speed, and you can't be hit for a moment.
// - Floating: the height and tilt come from the same wave maths as the ocean
//   shader (OceanController), so the boat rides the waves you can see.
// - Banking: the boat leans into turns like a real boat.
// - Collisions: orbs and obstacles have trigger colliders that call OnTriggerEnter.
// - Rough sea (WeatherManager): real small boats get harder to steer in wind and
//   waves, and the game copies the three main reasons:
//     leeway     - wind pushes the hull sideways, in gusts, so you must hold
//                  some steering against it; the boat heels and crabs into it
//     wave slide - on a sloping wave face gravity pulls the boat downhill
//                  (sideways and forward/back), so big waves shove it about
//     lost grip  - in steep waves the rudder works in disturbed water (wave
//                  orbital motion, crests lifting the stern), so the boat
//                  answers the helm more slowly and tops out a little lower.
//                  The steeper the face under the boat, the worse it gets.

using System;
using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    [RequireComponent(typeof(Rigidbody))]
    public class BoatController : MonoBehaviour
    {
        public static BoatController Instance { get; private set; }

        public static event Action OnDash;
        public static event Action<Obstacle> OnHit;
        /// <summary>Asked before a hit lands; return true to block it (the Bubble Shield).</summary>
        public static Func<Obstacle, bool> BlockHit;

        [Header("Steering")]
        public float lateralSpeed = 12.5f;   // left/right
        public float forwardSpeed = 7f;      // forward/back
        public float acceleration = 5.5f;    // how quickly we reach the input speed
        public float edgeSoftness = 1.2f;    // slow down this close to the lane edge
        [Tooltip("Bumping the lane edge faster than this (m/s) makes a ripple.")]
        public float edgeBumpSpeed = 6f;

        [Header("Dash")]
        public float dashSpeed = 24f;
        public float dashDuration = 0.18f;
        [Tooltip("Seconds between dashes. Too short and players can dash through everything.")]
        public float dashCooldown = 2.5f;
        [Tooltip("Seconds you can't be hit at the start of a dash.")]
        public float dashInvulnerability = 0.2f;
        [Tooltip("A dash pressed this many real seconds before the cooldown ends still fires when it does.")]
        public float dashBuffer = 0.12f;

        [Header("Getting hit")]
        public float hitInvulnerability = 1.0f;
        [Tooltip("Share of the sea's speed lost right after a hit.")]
        [Range(0f, 1f)] public float hitSlowdown = 0.55f;
        [Tooltip("Share of the steering speed lost right after a hit.")]
        [Range(0f, 1f)] public float hitSteerLoss = 0.3f;
        [Tooltip("Seconds the boat stays slowed before it starts to pick up speed again.")]
        public float hitSlowHold = 0.35f;
        [Tooltip("Seconds it takes to get back to full speed after the hold.")]
        public float hitRecovery = 1.6f;
        public Renderer[] blinkRenderers;

        [Header("Floating and leaning")]
        public float floatHeight = 0.02f;
        public float bankAngle = 18f;        // roll when moving sideways
        public float turnAngle = 12f;        // turn the nose when moving sideways
        public float pitchFromSpeed = 4f;
        public float tiltFollow = 6f;        // how fast the boat follows the wave slope

        [Header("Rough sea")]
        [Tooltip("Sideways drift (m/s) from a full-strength gust of wind.")]
        public float windPush = 4.5f;
        [Tooltip("Sideways push (m/s) per unit of wave slope: the boat slides down wave faces.")]
        public float waveSlide = 16f;
        [Tooltip("Share of the steering response lost in the roughest sea, on a steep face.")]
        [Range(0f, 1f)] public float roughGripLoss = 0.65f;
        [Tooltip("Share of the top steering speed lost in the roughest sea.")]
        [Range(0f, 1f)] public float roughSpeedLoss = 0.18f;
        [Tooltip("Heel (degrees) in a full gust.")]
        public float windHeel = 9f;

        [Header("References")]
        public LightMeter lightMeter;
        public Transform visual;             // the model that tilts and leans

        public Vector3 Velocity { get { return velocity; } }
        /// <summary>A shove from outside (an orca's wave), fading out over ~0.5 s.</summary>
        public Vector3 ExternalVelocity { get { return externalVelocity; } }
        public bool IsDashing { get { return Time.time < dashEndTime; } }
        /// <summary>-1..1, smoothed: holding forward speeds the whole sea up (DifficultyManager), back slows it.</summary>
        public float Throttle { get; private set; }
        /// <summary>1 right after a forward dash, fading to 0: a short burst of extra speed.</summary>
        public float Surge { get; private set; }
        public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }
        /// <summary>1 just after a hit, easing back to 0 as the boat picks up speed again.</summary>
        public float HitSlow
        {
            get
            {
                float since = Time.time - lastHitTime;
                if (since < 0.1f) return since / 0.1f;   // a quick drop, not a snap
                if (since < 0.1f + hitSlowHold) return 1f;
                float t = Mathf.Clamp01((since - 0.1f - hitSlowHold) / Mathf.Max(0.05f, hitRecovery));
                return 1f - t * t * (3f - 2f * t);
            }
        }
        /// <summary>1 on a calm sea, down to ~0.75 in a storm: the share of the boat's sideways reach left.</summary>
        public float Handling { get; private set; } = 1f;
        /// <summary>The current sideways (and forward/back) push of wind and waves, m/s.</summary>
        public Vector3 SeaDrift { get { return seaDrift; } }
        // 0 right after a dash, 1 when the dash is ready again.
        public float DashCooldown01 { get { return Mathf.Clamp01((Time.time - lastDashTime) / DashCooldown); } }
        /// <summary>Seconds between dashes right now (run modifiers included).</summary>
        public float DashCooldown { get { return dashCooldown * RunModifiers.DashCooldownMul; } }

        Vector3 velocity;
        Vector3 externalVelocity;
        Vector3 seaDrift;
        Vector3 dashDirection;
        float dashEndTime = -10f;
        float lastDashTime = -10f;
        float dashPressedAt = -10f;
        float invulnerableUntil;
        float lastHitTime = -100f;
        Quaternion waveTilt = Quaternion.identity;
        bool sinking;
        float lastEdgeBump = -10f;

        void Awake()
        {
            Instance = this;

            // Kinematic: we move the boat ourselves. The Rigidbody is only
            // there so trigger collisions get reported.
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;

            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (sinking) return;

            Vector2 input = Vector2.zero;
            if (StarlitInput.Instance != null) input = StarlitInput.Instance.Move;

            // Throttle: forward/back input eases in and out (the sea speeds up or slows down).
            bool canSteer = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            float wantThrottle = canSteer ? Mathf.Clamp(input.y, -1f, 1f) : 0f;
            Throttle = Mathf.Lerp(Throttle, wantThrottle, 1f - Mathf.Exp(-4f * Time.deltaTime));
            Surge = Mathf.MoveTowards(Surge, 0f, Time.deltaTime * 1.4f);

            TryDash(input);
            Steer(input, canSteer);
            FloatAndTilt();
            BlinkWhileInvulnerable();
        }

        void TryDash(Vector2 input)
        {
            StarlitInput inputReader = StarlitInput.Instance;
            if (inputReader == null || !inputReader.gameplayEnabled) { dashPressedAt = -10f; return; }
            if (inputReader.DashPressed) dashPressedAt = Time.unscaledTime;
            if (Time.unscaledTime - dashPressedAt > dashBuffer) return;
            if (Time.time - lastDashTime < DashCooldown) return;
            dashPressedAt = -10f;

            // Dash the way the player is steering: left, right, forward, or diagonally.
            // With no input, dash sideways the way we're already moving (or right if still).
            Vector3 direction = new Vector3(input.x, 0f, input.y);
            if (direction.sqrMagnitude < 0.01f)
            {
                float side = velocity.x < 0f ? -1f : 1f;
                direction = new Vector3(side, 0f, 0f);
            }
            // Snap near-pure directions so W+Space is a clean forward dash and A/D+Space clean sideways.
            if (Mathf.Abs(direction.x) < 0.3f) direction.x = 0f;
            if (Mathf.Abs(direction.z) < 0.3f) direction.z = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = new Vector3(velocity.x < 0f ? -1f : 1f, 0f, 0f);

            dashDirection = direction.normalized;
            // A forward dash is also a burst of speed: the whole sea rushes past faster for a moment.
            if (dashDirection.z > 0.4f) Surge = 1f;
            lastDashTime = Time.time;
            dashEndTime = Time.time + dashDuration;
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + dashInvulnerability + RunModifiers.DashInvulnAdd);
            if (OnDash != null) OnDash();
        }

        /// <summary>Shoves the boat (the orcas' wave-wash). The push fades out by itself.</summary>
        public void Push(Vector3 push)
        {
            push.y = 0f;
            externalVelocity += push;
        }

        void Steer(Vector2 input, bool canSteer)
        {
            float dt = Time.deltaTime;

            // Faster tides (later zones) get a little more steering, so the game stays fair.
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            float steerBoost = 1f + Mathf.Clamp01((tide - 8f) / 14f) * 0.3f;

            // Wind and waves: less grip on the helm, a little less top speed, and a push to fight.
            WeatherManager weather = WeatherManager.Instance;
            float rough = weather != null ? weather.Roughness : 0f;
            float wind = weather != null && canSteer ? weather.WindLateral : 0f;
            Vector3 slope = Vector3.zero;
            OceanController ocean = OceanController.Instance;
            if (ocean != null) { Vector3 n = ocean.GetWaterNormal(transform.position); slope = new Vector3(n.x, 0f, n.z); }
            float steep = Mathf.Clamp01(slope.magnitude / 0.3f);
            float grip = 1f - roughGripLoss * rough * (0.45f + 0.55f * steep);
            float seaSpeed = 1f - roughSpeedLoss * rough;
            Handling = Mathf.Lerp(Handling, seaSpeed - 0.1f * rough, 1f - Mathf.Exp(-dt));
            float topSpeed = seaSpeed * (1f - hitSteerLoss * HitSlow);

            Vector3 wantDrift = Vector3.zero;
            if (canSteer)
            {
                wantDrift.x = wind * windPush + slope.x * waveSlide * (0.25f + rough);
                wantDrift.z = slope.z * waveSlide * 0.4f * (0.25f + rough);
            }
            seaDrift = Vector3.Lerp(seaDrift, wantDrift, 1f - Mathf.Exp(-2.5f * dt));

            Vector3 targetVelocity = new Vector3(input.x * lateralSpeed * steerBoost * topSpeed, 0f, input.y * forwardSpeed * topSpeed);
            float response = acceleration * grip;
            if (IsDashing)
            {
                targetVelocity = dashDirection * dashSpeed;
                response = 30f;
            }

            // Ease toward the target. Using Exp() makes it feel the same at any frame rate.
            float blend = 1f - Mathf.Exp(-response * dt);
            velocity = Vector3.Lerp(velocity, targetVelocity, blend);

            float halfWidth = PlayArea.HalfWidth;
            Vector2 laneZ = PlayArea.LaneZ;
            float sideSpeed = velocity.x;

            Vector3 position = transform.position + (velocity + externalVelocity + seaDrift) * dt;
            externalVelocity *= Mathf.Exp(-2f * dt);
            position.x = SoftClamp(position.x, -halfWidth, halfWidth, ref velocity.x);
            position.z = SoftClamp(position.z, laneZ.x, laneZ.y, ref velocity.z);
            transform.position = position;

            // Steering hard into the channel edge: a soft bump and a glowing ripple,
            // so the edge feels like a place rather than an invisible wall.
            bool atEdge = Mathf.Abs(position.x) >= halfWidth - 0.05f && Mathf.Sign(sideSpeed) == Mathf.Sign(position.x);
            if (atEdge && Mathf.Abs(sideSpeed) > edgeBumpSpeed && Time.time - lastEdgeBump > 0.6f)
            {
                lastEdgeBump = Time.time;
                velocity.x = -Mathf.Sign(position.x) * 2.5f;
                if (OceanController.Instance != null)
                    OceanController.Instance.AddRipple(position + Vector3.right * Mathf.Sign(position.x) * 0.8f, 1.6f, 0.9f, 1.2f);
            }
        }

        // Keeps a value inside min..max, and slows the velocity down near the edges.
        float SoftClamp(float value, float min, float max, ref float speed)
        {
            if (value < min + edgeSoftness && speed < 0f) speed *= Mathf.Clamp01((value - min) / edgeSoftness);
            if (value > max - edgeSoftness && speed > 0f) speed *= Mathf.Clamp01((max - value) / edgeSoftness);
            return Mathf.Clamp(value, min, max);
        }

        void FloatAndTilt()
        {
            Vector3 position = transform.position;
            Vector3 waterNormal = Vector3.up;

            OceanController ocean = OceanController.Instance;
            if (ocean != null)
            {
                position.y = ocean.GetWaterHeight(position) + floatHeight;
                waterNormal = ocean.GetWaterNormal(position);
            }
            transform.position = position;

            // Tilt with the wave slope (80% of it, so it isn't too wobbly).
            Vector3 up = Vector3.Lerp(Vector3.up, waterNormal, 0.8f);
            Quaternion slope = Quaternion.FromToRotation(Vector3.up, up);
            waveTilt = Quaternion.Slerp(waveTilt, slope, 1f - Mathf.Exp(-tiltFollow * Time.deltaTime));

            // Lean and turn into the movement.
            float roll = -velocity.x / lateralSpeed * bankAngle;
            float yaw = velocity.x / lateralSpeed * turnAngle;
            // Heeling away from the wind and crabbing into it (leeway).
            float gust = windPush > 0f ? seaDrift.x / windPush : 0f;
            roll -= Mathf.Clamp(gust, -1.3f, 1.3f) * windHeel;
            yaw -= Mathf.Clamp(gust, -1.3f, 1.3f) * windHeel * 0.5f;
            float pitch = -velocity.z / forwardSpeed * pitchFromSpeed;
            Quaternion lean = Quaternion.Euler(pitch, yaw, roll);

            if (visual != null) visual.rotation = waveTilt * lean;
        }

        // After a crash the boat blinks until it can be hit again.
        void BlinkWhileInvulnerable()
        {
            if (blinkRenderers == null) return;

            bool fromDash = Time.time - lastDashTime <= dashInvulnerability + RunModifiers.DashInvulnAdd;
            bool blinking = IsInvulnerable && !IsDashing && !fromDash;
            bool visible = !blinking || Mathf.Repeat(Time.time * 12f, 1f) > 0.35f;

            foreach (Renderer r in blinkRenderers)
                if (r != null) r.enabled = visible;
        }

        void OnTriggerEnter(Collider other)
        {
            if (sinking) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

            Orb orb = other.GetComponentInParent<Orb>();
            if (orb != null)
            {
                orb.Collect(this);
                return;
            }

            Obstacle obstacle = other.GetComponentInParent<Obstacle>();
            if (obstacle != null) TakeHit(obstacle);
        }

        public void TakeHit(Obstacle obstacle)
        {
            if (IsInvulnerable || obstacle.HasHitBoat) return;

            if (BlockHit != null && BlockHit(obstacle))
            {
                // Blocked: no damage, a softer bounce, and a moment to get clear.
                obstacle.MarkBlocked();
                invulnerableUntil = Time.time + 0.6f;
                Vector3 off = transform.position - obstacle.transform.position;
                off.y = 0f;
                velocity = off.normalized * 5f;
                return;
            }

            obstacle.OnBoatHit(this);
            invulnerableUntil = Time.time + hitInvulnerability;
            lastHitTime = Time.time;
            Surge = 0f;

            // Bounce away from the obstacle.
            Vector3 away = transform.position - obstacle.transform.position;
            away.y = 0f;
            velocity = away.normalized * 8f;

            float damage = obstacle.lightDamage * RunModifiers.DamageTakenMul;
            if (obstacle.type == ObstacleType.SeaCreature || obstacle.type == ObstacleType.Jellyfish) damage *= RunModifiers.CreatureDamageMul;
            if (lightMeter != null) lightMeter.Damage(damage);
            if (OnHit != null) OnHit(obstacle);
        }

        // Game over: the light is gone and the boat slowly sinks.
        public void Sink(float duration)
        {
            if (sinking) return;
            sinking = true;
            StartCoroutine(SinkRoutine(duration));
        }

        IEnumerator SinkRoutine(float duration)
        {
            Vector3 startPosition = transform.position;
            Quaternion startRotation = Quaternion.identity;
            if (visual != null) startRotation = visual.rotation;
            Quaternion endRotation = startRotation * Quaternion.Euler(25f, 0f, 35f);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / duration;
                float eased = t * t;   // starts slow, speeds up
                transform.position = startPosition + Vector3.down * (1.2f * eased) + Vector3.back * (3f * t);
                if (visual != null) visual.rotation = Quaternion.Slerp(startRotation, endRotation, eased);
                yield return null;
            }
        }
    }
}
