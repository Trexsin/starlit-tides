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
        /// <summary>Asked before a hit lands; return true to block it (Bubble Shield, Breakwater).</summary>
        public static Func<Obstacle, bool> BlockHit;
        /// <summary>A hit was blocked (the Bubble Shield took it).</summary>
        public static event Action<Obstacle> OnHitBlocked;

        [Header("Steering")]
        public float lateralSpeed = 12.5f;   // left/right
        public float forwardSpeed = 7f;      // forward/back
        public float acceleration = 5.5f;    // how quickly we reach the input speed
        [Tooltip("Holding back drifts the boat toward the camera at this share of forwardSpeed (the sea also slows), so the boat slows down but keeps way on.")]
        public float brakeDrift = 0.45f;
        [Tooltip("How quickly braking bites (lower = more momentum, like a real hull shedding speed through drag).")]
        public float brakeResponse = 1.6f;
        public float edgeSoftness = 1.2f;    // slow down this close to the lane edge
        [Tooltip("Bumping the lane edge faster than this (m/s) makes a ripple.")]
        public float edgeBumpSpeed = 6f;

        [Header("Dash")]
        public float dashSpeed = 24f;
        public float dashDuration = 0.18f;
        [Tooltip("Seconds between dashes. Too short and players can dash through everything.")]
        public float dashCooldown = 3.5f;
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
        public float bankAngle = 5f;         // a little roll when moving sideways
        public float turnAngle = 28f;        // most the bow swings toward where the boat is going
        public float pitchFromSpeed = 4f;
        public float tiltFollow = 6f;        // how fast the boat follows the wave slope
        const float HullHalfLength = 1.2f, HullHalfBeam = 0.5f;
        // The paper hull's dry line: its rim at the bow, stern and both sides (x, y above the keel,
        // z in metres in the hull's frame; w = the clearance it keeps above the waves).
        static readonly Vector4[] PaperDryPoints =
        {
            new Vector4(0f, RimHeight, HullHalfLength, MinFreeboard), new Vector4(0f, RimHeight, -HullHalfLength, MinFreeboard),
            new Vector4(-HullHalfBeam, RimHeight, 0f, MinFreeboard), new Vector4(HullHalfBeam, RimHeight, 0f, MinFreeboard),
        };
        Vector4[] dryPoints;
        float shapeHalfLength = HullHalfLength, shapeHalfBeam = HullHalfBeam;

        /// <summary>
        /// A vessel skin's own shape (BoatModel): where the waves are sampled for the tilt, and the
        /// points (hull frame, metres; w = clearance) that must stay above the waves. Null = the paper hull.
        /// Purely visual: the boat steers and collides the same in every skin.
        /// </summary>
        public void SetHullShape(Vector4[] points, float halfLength, float halfBeam)
        {
            dryPoints = points != null && points.Length > 0 ? points : null;
            shapeHalfLength = dryPoints != null ? Mathf.Clamp(halfLength, HullHalfLength, 3.2f) : HullHalfLength;
            shapeHalfBeam = dryPoints != null ? Mathf.Clamp(halfBeam, HullHalfBeam, 1.65f) : HullHalfBeam;
        }
        const float SitDepth = 0.26f;        // how deep the hull sits below the water around it (m)
        const float RimHeight = 0.64f;       // the hull's rim above its keel (m)
        const float MinFreeboard = 0.18f;    // the rim stays at least this far above the highest wave under it
        const float YawSpring = 55f, YawDamping = 10f;
        const float MaxStep = 1f / 30f;   // a little under critical damping: a soft overshoot
        static readonly Vector3 TurnPivot = new Vector3(0f, 0f, -0.75f);
        float yaw, yawVel, roll;
        bool floatReady;
        /// <summary>How fast the boat is rising (+) or dropping (-) with the waves, m/s.</summary>
        public float HeaveVelocity { get; private set; }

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
        /// <summary>The way the last dash went (world space, flat, unit length).</summary>
        public Vector3 DashDirection { get { return dashDirection; } }
        /// <summary>-1..1, smoothed: holding forward speeds the whole sea up (DifficultyManager), back slows it.</summary>
        public float Throttle { get; private set; }
        /// <summary>1 right after a forward dash, fading to 0: a short burst of extra speed.</summary>
        public float Surge { get; private set; }
        const float RideSurge = 1.25f;   // the speed of a dash and a little more, held for the whole ride
        float ridingUntil;
        /// <summary>Carried by a wave (Wave Ride): the burst of speed holds until it ends or something hits the boat.</summary>
        public bool IsRiding { get { return Time.time < ridingUntil; } }
        public void RideWave(float seconds) { ridingUntil = Time.time + seconds; }
        public bool IsInvulnerable { get { return Time.time < invulnerableUntil || IsAirborne || BossCinematic.Safe; } }

        // ---- carried over the sea (Whale Leap) ----
        float airborneUntil, lift;
        /// <summary>Metres above the water the boat is being carried (0 = afloat).</summary>
        public float Lift { get; set; }
        /// <summary>Up in the air: nothing on the water can touch it, and it can't pick up orbs.</summary>
        public bool IsAirborne { get { return Time.time < airborneUntil; } }
        /// <summary>Off the water for 'seconds' (whatever carries it sets Lift).</summary>
        public void TakeOff(float seconds) { airborneUntil = Time.time + seconds; Release(); }

        // ---- held by a tentacle (Kraken Hollow) ----
        /// <summary>Raised when a dash tears the boat out of a tentacle's grip.</summary>
        public static event Action OnBreakFree;
        float heldUntil;
        Vector3 heldAnchor;
        float heldPull;
        /// <summary>True while a tentacle has hold of the boat: the helm is weak, it is dragged toward the
        /// holder, and the lantern drains faster. A dash tears it free.</summary>
        public bool IsHeld { get { return Time.time < heldUntil; } }
        /// <summary>Backing water (steering back) right now.</summary>
        public bool IsBraking { get; private set; }
        /// <summary>Grabbed: held for 'seconds', dragged toward 'anchor' at up to 'pull' m/s.</summary>
        public void Grab(Vector3 anchor, float seconds, float pull)
        {
            if (IsAirborne) return;
            heldUntil = Mathf.Max(heldUntil, Time.time + seconds);
            heldAnchor = anchor;
            heldPull = pull;
        }
        /// <summary>Moves what the boat is being dragged toward (the holder moves).</summary>
        public void SetHoldAnchor(Vector3 anchor) { heldAnchor = anchor; }
        public void Release() { heldUntil = 0f; }
        /// <summary>The lantern's drain multiplier from being held (DifficultyManager reads it).</summary>
        public static float HoldDrainMul { get { return Instance != null && Instance.IsHeld ? 2.5f : 1f; } }
        /// <summary>The obstacle that last landed a real hit (not one a shield blocked), and when.</summary>
        public Obstacle LastHitBy { get; private set; }
        public float LastHitTime { get { return lastHitTime; } }

        /// <summary>Untouchable for a moment (Second Wind).</summary>
        public void GrantInvulnerability(float seconds) { invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds); }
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
        float heaveVel, wavePitch, wavePitchVel, waveRoll, waveRollVel;
        bool sinking;
        Coroutine sinkRoutine;
        Vector3 mooring;   // where the boat starts a run
        float lastEdgeBump = -10f;

        void Awake()
        {
            Instance = this;
            mooring = transform.position;

            // Kinematic: we move the boat ourselves. The Rigidbody is only
            // there so trigger collisions get reported.
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;

            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            BoatModel.Upgrade(this);   // the finer hull, rigging and lantern, and the lid that keeps the sea out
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
            // Auto-accelerate (Settings): full throttle without holding forward; back still slows
            // (half back = cruising). Only the sea speeds up: the boat stays where it is steered.
            if (canSteer && SettingsManager.Instance != null && SettingsManager.Instance.AutoAccelerate)
                wantThrottle = 1f + 2f * Mathf.Min(0f, input.y);
            // Easing off the sea speed to brake takes a moment: a hull carries its momentum.
            float throttleRate = wantThrottle < 0f && wantThrottle < Throttle ? 1.5f : 4f;
            Throttle = Mathf.Lerp(Throttle, wantThrottle, 1f - Mathf.Exp(-throttleRate * Time.deltaTime));
            Surge = IsRiding ? RideSurge : Mathf.MoveTowards(Surge, 0f, Time.deltaTime * 1.4f);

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
            // With no input, dash forward.
            Vector3 direction = new Vector3(input.x, 0f, input.y);
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            // Snap near-pure directions so W+Space is a clean forward dash and A/D+Space clean sideways.
            if (Mathf.Abs(direction.x) < 0.3f) direction.x = 0f;
            if (Mathf.Abs(direction.z) < 0.3f) direction.z = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;

            dashDirection = direction.normalized;
            // A forward dash is also a burst of speed: the whole sea rushes past faster for a moment.
            if (dashDirection.z > 0.4f) Surge = 1f;
            lastDashTime = Time.time;
            Haptics.Play(Haptics.Kind.Light);
            dashEndTime = Time.time + dashDuration / BulletTime.Pace;   // (as far as ever while the sea is slowed)
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + dashInvulnerability + RunModifiers.DashInvulnAdd);
            if (OnDash != null) OnDash();
            if (IsHeld)
            {
                heldUntil = 0f;   // a dash tears free of a tentacle
                if (OnBreakFree != null) OnBreakFree();
            }
        }

        /// <summary>The dash is ready again at once (a smashed Star Geode).</summary>
        public void RefillDash() { lastDashTime = Mathf.Min(lastDashTime, Time.time - DashCooldown); }

        /// <summary>Tide Memory: puts the boat at 'to' (inside the lane), still in the water and free of anything that held it.</summary>
        public void CarryTo(Vector3 to)
        {
            Vector2 laneZ = PlayArea.LaneZ;
            transform.position = new Vector3(Mathf.Clamp(to.x, -PlayArea.HalfWidth, PlayArea.HalfWidth), transform.position.y, Mathf.Clamp(to.z, laneZ.x, laneZ.y));
            velocity = externalVelocity = Vector3.zero;
            Release();
        }

        /// <summary>Shoves the boat (the orcas' wave-wash). The push fades out by itself.</summary>
        public void Push(Vector3 push)
        {
            if (IsAirborne) return;
            push.y = 0f;
            externalVelocity += push;
        }

        void Steer(Vector2 input, bool canSteer)
        {
            float dt = Time.deltaTime;
            float own = dt * BulletTime.Pace;   // Bullet Time slows the sea, not the boat's own way through it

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
            if (IsHeld) topSpeed *= 0.3f;   // a tentacle has hold: the helm barely answers

            Vector3 wantDrift = Vector3.zero;
            if (canSteer)
            {
                wantDrift.x = wind * windPush + slope.x * waveSlide * (0.25f + rough);
                wantDrift.z = slope.z * waveSlide * 0.4f * (0.25f + rough);
            }
            seaDrift = Vector3.Lerp(seaDrift, wantDrift, 1f - Mathf.Exp(-2.5f * dt));

            // Braking (back) never stops the boat dead: it falls back only part way, and the drag bleeds
            // the speed off over a second or two instead of at once.
            float wantZ = input.y * forwardSpeed * topSpeed;
            bool braking = wantZ < 0f;
            IsBraking = braking;
            if (braking) wantZ *= brakeDrift;
            Vector3 targetVelocity = new Vector3(input.x * lateralSpeed * steerBoost * topSpeed, 0f, wantZ);
            float response = acceleration * grip;
            float responseZ = braking && targetVelocity.z < velocity.z ? brakeResponse * grip : response;
            if (IsDashing)
            {
                targetVelocity = dashDirection * dashSpeed;
                response = responseZ = 30f;
            }

            // Ease toward the target. Using Exp() makes it feel the same at any frame rate.
            float blend = 1f - Mathf.Exp(-response * own);
            float blendZ = 1f - Mathf.Exp(-responseZ * own);
            velocity.x = Mathf.Lerp(velocity.x, targetVelocity.x, blend);
            velocity.y = Mathf.Lerp(velocity.y, targetVelocity.y, blend);
            velocity.z = Mathf.Lerp(velocity.z, targetVelocity.z, blendZ);

            float halfWidth = PlayArea.HalfWidth;
            Vector2 laneZ = PlayArea.LaneZ;
            float sideSpeed = velocity.x;

            Vector3 position = transform.position + velocity * own + (externalVelocity + seaDrift) * dt;
            if (IsHeld)
            {
                // Dragged toward whatever holds it.
                Vector3 toward = heldAnchor - transform.position; toward.y = 0f;
                position += Vector3.ClampMagnitude(toward, heldPull * dt);
            }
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
            // The springs below are stepped explicitly: a long frame (a hitch) must not throw the
            // boat about, so they never take a step longer than MaxStep.
            float dt = Mathf.Min(Time.deltaTime, MaxStep);
            Vector3 position = transform.position;
            position.y -= lift;   // the springs work on where it would float; the lift goes back on at the end
            Vector3 waterNormal = Vector3.up;
            float halfLength = shapeHalfLength, halfBeam = shapeHalfBeam;

            // Five samples: the middle, bow and stern, both sides (as far apart as the hull is
            // long and wide). The hull sits down in the water, SitDepth below their average, and
            // tilts to the slope between them.
            OceanController ocean = OceanController.Instance;
            float c = 0f, bow = 0f, stern = 0f, port = 0f, starboard = 0f;
            if (ocean != null)
            {
                c = ocean.GetWaterHeight(position);
                bow = ocean.GetWaterHeight(position + Vector3.forward * halfLength);
                stern = ocean.GetWaterHeight(position + Vector3.back * halfLength);
                port = ocean.GetWaterHeight(position + Vector3.left * halfBeam);
                starboard = ocean.GetWaterHeight(position + Vector3.right * halfBeam);
                waterNormal = new Vector3(-(starboard - port) / (2f * halfBeam), 1f, -(bow - stern) / (2f * halfLength)).normalized;
            }

            // Pitch and roll with the wave slope (85% of it, so it isn't too wobbly), each on its
            // own spring: the hull has inertia, so it swings into a new slope, overshoots a
            // little and rocks back, rolling faster than it pitches (it is narrow, not long).
            Vector3 up = Vector3.Lerp(Vector3.up, waterNormal, 0.85f);
            float pitchTarget = Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg;
            float rollTarget2 = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
            if (dt > 0f)
            {
                float wp = tiltFollow * 1.1f, wr = tiltFollow * 1.5f;
                wavePitchVel += (wp * wp * (pitchTarget - wavePitch) - 2f * 0.5f * wp * wavePitchVel) * dt;
                waveRollVel += (wr * wr * (rollTarget2 - waveRoll) - 2f * 0.38f * wr * waveRollVel) * dt;
                wavePitch = Mathf.Clamp(wavePitch + wavePitchVel * dt, -30f, 30f);
                waveRoll = Mathf.Clamp(waveRoll + waveRollVel * dt, -30f, 30f);
            }
            waveTilt = Quaternion.Euler(wavePitch, 0f, -waveRoll);

            // Steering: the bow points where the boat is going through the water (its sideways speed
            // against the flow of the tide), on a soft spring so it swings in, overshoots a touch and
            // settles. It turns about a point near the stern, so the bow swings and the stern skids.
            float tide = ocean != null ? ocean.tideSpeed : 8f;
            Vector3 through = new Vector3(velocity.x + externalVelocity.x + seaDrift.x * 0.4f, 0f, Mathf.Max(2f, tide + velocity.z));
            float heading = Mathf.Atan2(through.x, through.z) * Mathf.Rad2Deg * 0.6f;
            float yawTarget = Mathf.Clamp(heading, -turnAngle, turnAngle);
            // Crabbing into the wind (leeway).
            float gust = windPush > 0f ? seaDrift.x / windPush : 0f;
            yawTarget -= Mathf.Clamp(gust, -1.3f, 1.3f) * windHeel * 0.5f;
            if (dt > 0f)
            {
                yawVel += ((yawTarget - yaw) * YawSpring - yawVel * YawDamping) * dt;
                yaw += yawVel * dt;
            }
            // Only a little lean: into the turn while it swings, and away from the wind.
            float rollTarget = -velocity.x / lateralSpeed * bankAngle - Mathf.Clamp(yawVel * 0.05f, -4f, 4f);
            rollTarget -= Mathf.Clamp(gust, -1.3f, 1.3f) * windHeel;
            roll = Mathf.Lerp(roll, rollTarget, 1f - Mathf.Exp(-5f * dt));
            float pitch = -velocity.z / forwardSpeed * pitchFromSpeed;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Quaternion lean = Quaternion.Euler(pitch, 0f, roll);
            Quaternion rotation = waveTilt * turn * lean;
            Vector3 pivot = TurnPivot - turn * TurnPivot;

            if (ocean != null)
            {
                // The hull's dry line (its rim, or a vessel's gunwale, deck edge and overhanging
                // parts) stays above the waves under each of its points, with the boat tilted as it
                // is drawn this frame: a hard floor, so the sea never washes over the side or into
                // the boat, however long the vessel is.
                float floor = float.MinValue;
                Vector4[] dry = dryPoints ?? PaperDryPoints;
                for (int i = 0; i < dry.Length; i++)
                {
                    Vector3 o = pivot + rotation * new Vector3(dry[i].x, dry[i].y, dry[i].z);
                    float need = ocean.GetWaterHeight(new Vector3(position.x + o.x, 0f, position.z + o.z)) + dry[i].w - o.y;
                    if (need > floor) floor = need;
                }
                float target = Mathf.Max((c * 2f + bow + stern + port + starboard) / 6f + floatHeight - SitDepth, floor);
                // Buoyancy as a damped spring: the more the hull is pushed under, the harder the
                // water lifts it. A light paper boat answers quickly, so it rides the swell
                // closely, but it is lifted a beat late by a sharp crest, floats up a touch past
                // it and settles. The dry-line rule above is a hard floor.
                if (!floatReady || dt <= 0f || Mathf.Abs(target - position.y) > 1.5f)
                {
                    position.y = target;
                    heaveVel = 0f;
                }
                else
                {
                    const float omega = 11f, damping = 0.55f;
                    heaveVel += (omega * omega * (target - position.y) - 2f * damping * omega * heaveVel) * dt;
                    position.y += heaveVel * dt;
                    if (position.y < floor) { position.y = floor; heaveVel = Mathf.Max(heaveVel, 0f); }
                }
                HeaveVelocity = floatReady ? heaveVel : 0f;
                floatReady = true;
            }
            lift = Lift;
            position.y += lift;
            transform.position = position;

            if (visual != null)
            {
                visual.rotation = rotation;
                visual.localPosition = pivot;
            }
        }

        // After a crash the boat blinks until it can be hit again.
        void BlinkWhileInvulnerable()
        {
            if (blinkRenderers == null) return;

            bool fromDash = Time.time - lastDashTime <= dashInvulnerability + RunModifiers.DashInvulnAdd;
            bool blinking = Time.time < invulnerableUntil && !BossCinematic.Playing && !IsDashing && !fromDash;
            bool visible = !blinking || Mathf.Repeat(Time.time * 12f, 1f) > 0.35f;

            foreach (Renderer r in blinkRenderers)
                if (r != null) r.enabled = visible;
        }

        void OnTriggerEnter(Collider other)
        {
            if (sinking) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            if (IsAirborne) return;

            Orb orb = other.GetComponentInParent<Orb>();
            if (orb != null)
            {
                orb.Collect(this);
                return;
            }

            Obstacle obstacle = other.GetComponentInParent<Obstacle>();
            if (obstacle != null) TakeHit(obstacle);
        }

        /// <summary>Scales the light every hit takes (rocks, pieces, creatures, hazards alike).</summary>
        public const float CollisionDrain = 0.85f;

        public void TakeHit(Obstacle obstacle)
        {
            if (IsInvulnerable || obstacle.HasHitBoat) return;
            if (AttackDirector.Fooled(obstacle)) return;   // it is after a paper double, not the boat

            if (BlockHit != null && BlockHit(obstacle))
            {
                // Blocked: no damage, a softer bounce, and a moment to get clear.
                obstacle.MarkBlocked();
                invulnerableUntil = Time.time + 0.6f;
                if (OnHitBlocked != null) OnHitBlocked(obstacle);
                if (!obstacle.isActiveAndEnabled) return;   // it burst (Breakwater): nothing left to bounce off
                Vector3 off = transform.position - obstacle.transform.position;
                off.y = 0f;
                velocity = off.normalized * 5f;
                return;
            }

            obstacle.OnBoatHit(this);
            Haptics.Play(Haptics.Kind.Heavy);
            invulnerableUntil = Time.time + hitInvulnerability;
            lastHitTime = Time.time;
            LastHitBy = obstacle;
            Surge = ridingUntil = 0f;

            // Bounce away from the obstacle.
            Vector3 away = transform.position - obstacle.transform.position;
            away.y = 0f;
            velocity = away.normalized * 8f;

            float damage = obstacle.lightDamage * CollisionDrain * RunModifiers.DamageTakenMul * Harbour.DeepHitMul;
            if (obstacle.type == ObstacleType.SeaCreature || obstacle.type == ObstacleType.Jellyfish)
                damage *= RunModifiers.CreatureDamageMul * (AttackDirector.Instance != null ? AttackDirector.Instance.CreatureDamage : 1f);
            if (lightMeter != null) lightMeter.Damage(damage);
            if (OnHit != null) OnHit(obstacle);
        }

        // Game over: the light is gone and the boat slowly sinks.
        public void Sink(float duration)
        {
            if (sinking) return;
            sinking = true;
            sinkRoutine = StartCoroutine(SinkRoutine(duration));
        }

        /// <summary>Afloat again where a run starts, still in the water (a revive).</summary>
        public void Refloat()
        {
            if (sinkRoutine != null) StopCoroutine(sinkRoutine);
            sinkRoutine = null;
            sinking = false;
            transform.position = mooring;
            velocity = externalVelocity = seaDrift = Vector3.zero;
            Throttle = Surge = ridingUntil = 0f;
            yaw = yawVel = roll = heaveVel = wavePitch = wavePitchVel = waveRoll = waveRollVel = 0f;
            lift = Lift = 0f;
            airborneUntil = 0f;
            dashEndTime = dashPressedAt = -10f;
            lastHitTime = -100f;
            floatReady = false;
            Release();
            GrantInvulnerability(2f);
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
                transform.position = startPosition + Vector3.down * ((1.2f + lift) * eased) + Vector3.back * (3f * t);
                if (visual != null) visual.rotation = Quaternion.Slerp(startRotation, endRotation, eased);
                yield return null;
            }
        }
    }
}
