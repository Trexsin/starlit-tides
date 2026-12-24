// CourseObstacle: one piece of an obstacle course (ObstacleCourse, ObstacleKit).
//
// Unlike the scattered rocks, a course piece keeps the facing the course gives
// it (so walls, dividers and rings line up), and it can move:
//
//   Slide    glides from side to side (floes, barrels, buoys in a crossing)
//   Spin     turns on the spot like a turnstile (a fallen temple lintel)
//   Topple   a standing column or mast falls across the lane as the boat comes
//            near; a line of warning spikes shows where it will land first
//   Rise     a column sleeping under the water bursts up as the boat comes
//            near; a ring of spikes and bubbles marks the spot first
//   Pulse    a rune gate whose beam switches on and off; it flickers just
//            before it comes on
//
// Topple and Rise go by the seconds until the boat reaches the piece, so they
// read the same at any tide speed. All warnings use the danger colour (coral).

using UnityEngine;

namespace StarlitTides
{
    public enum CourseMotion { None, Slide, Spin, Topple, Rise, Pulse }

    public class CourseObstacle : Obstacle
    {
        [Header("Course piece")]
        [Tooltip("Half the length of a long piece (along its local X); 0 for round ones.")]
        public float halfLength;
        [Tooltip("Floating pieces tilt with the waves.")]
        public bool floats;
        [Tooltip("Glowing parts that flare up while the piece warns (runes, lanterns).")]
        public Renderer[] warnGlows = new Renderer[0];

        [Tooltip("Dressing that only some copies wear (a lantern on one islet in a few), so a band doesn't repeat.")]
        public GameObject[] extras = new GameObject[0];
        [Range(0f, 1f)] public float extraChance = 0.25f;
        [Tooltip("Each copy is drawn this much bigger or smaller (0.1 = +-10%).")]
        public float sizeJitter;

        [Tooltip("Breakwater can't burst it (an island, a gate, an arch, a Kraken arm).")]
        public bool stands;

        [Header("Topple")]
        public Collider standCollider;
        public Collider fallenCollider;
        public float fallLength = 5.5f;
        [Tooltip("A Kraken arm: when the boat is within reach as it warns, it turns to fall at the boat.")]
        public bool aimsAtBoat;

        [Header("Pulse (rune gate)")]
        public Transform beam;
        public Collider beamCollider;

        public CourseMotion Motion { get; private set; }
        /// <summary>The fallen or risen state is reached (or the beam is on right now).</summary>
        public bool Armed { get; private set; }

        /// <summary>Topple: 0 standing .. 1 down. Rise: 0 asleep .. 1 up.</summary>
        public float MotionState { get { return state; } }
        /// <summary>Topple and Rise: the warning has started.</summary>
        public bool Warned { get { return warned; } }
        /// <summary>Pulse: it is about to come on (the flicker before it closes).</summary>
        public bool PulseWarning { get; private set; }

        public static readonly Color Danger = new Color(3.2f, 0.3f, 0.2f);

        float yaw;
        float a, b, c;            // motion parameters (see Configure)
        float lastSlide;
        float state;              // topple angle 0..1 / rise 0..1
        float warnStart = -1f;
        bool warned;
        Vector3 visualHome;
        Vector3[] glowScale;
        float nextBubble;

        // Islands, gates, arches, moving traps and Kraken arms stand; everything loose can be burst.
        public override bool Breakable
        {
            get
            {
                bool loose = Motion == CourseMotion.None || Motion == CourseMotion.Slide || (Motion == CourseMotion.Rise && Armed);
                return loose && !stands && lightDamage > 0f;
            }
        }

        protected override bool UsesWaveTilt { get { return floats; } }
        protected override float TiltRadius { get { return Mathf.Max(radius, halfLength * 0.6f, 0.6f); } }
        protected override bool TracksApproach { get { return halfLength <= 0f && Motion != CourseMotion.Topple && Motion != CourseMotion.Spin && (Motion != CourseMotion.Rise || Armed); } }

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) visualHome = visual.localPosition;
            glowScale = new Vector3[warnGlows != null ? warnGlows.Length : 0];
            for (int i = 0; i < glowScale.Length; i++) glowScale[i] = warnGlows[i] != null ? warnGlows[i].transform.localScale : Vector3.one;
        }

        protected override void OnSpawned()
        {
            Quaternion keep = transform.rotation;   // the course's facing (set before the pool switched us on)
            base.OnSpawned();
            yaw = keep.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Motion = CourseMotion.None;
            a = b = c = 0f;
            lastSlide = 0f;
            state = 0f;
            warnStart = -1f;
            warned = false;
            Armed = true;
            if (visual != null)
            {
                visual.localPosition = visualHome;
                visual.localRotation = Quaternion.identity;
                if (sizeJitter > 0f) visual.localScale = Vector3.one * (1f + Random.Range(-sizeJitter, sizeJitter));
            }
            if (extras != null)
                foreach (GameObject e in extras) if (e != null) e.SetActive(Random.value < extraChance);
            SetColliders(true, false);
            if (beam != null) beam.localScale = Vector3.one;
            if (beamCollider != null) beamCollider.enabled = true;
            OrbPlacement.MakeRoom(this);
        }

        // (Its facing and motion come after the base class's part of the spawn.)
        protected override bool PlacedOnSpawn { get { return false; } }

        /// <summary>Slide: how far from where it is now it will be at 'phase' (0..1) of its swing.</summary>
        public float SlideOffset(float phase) { return a * Mathf.Sin(phase * Mathf.PI * 2f) - lastSlide; }

        /// <summary>Slide: how far from where it is now it will be in this many seconds.</summary>
        public float SlideIn(float seconds) { return SlideOffset((Time.time + seconds) / Mathf.Max(0.5f, b) + c); }

        /// <summary>Sets what the piece does. Slide: a = amplitude (m), b = period (s), c = phase (0..1).
        /// Spin: a = degrees per second. Topple: a = seconds before the boat arrives that it falls,
        /// b = warning seconds. Rise: same as Topple. Pulse: a = period, b = share of it switched on, c = phase.</summary>
        public void Configure(CourseMotion motion, float pa, float pb, float pc)
        {
            Motion = motion;
            a = pa; b = pb; c = pc;
            switch (motion)
            {
                case CourseMotion.Topple:
                    Armed = false;
                    SetColliders(true, false);
                    break;
                case CourseMotion.Rise:
                    Armed = false;
                    if (visual != null) visual.localPosition = visualHome + Vector3.down * RiseDepth;
                    SetColliders(false, false);
                    break;
                case CourseMotion.Pulse:
                    Armed = false;
                    break;
            }
            OrbPlacement.MakeRoom(this);   // a moving piece covers more (or less) water than a still one
        }

        float RiseDepth { get { return 7.5f; } }

        void SetColliders(bool stand, bool fallen)
        {
            if (standCollider != null) standCollider.enabled = stand;
            if (fallenCollider != null) fallenCollider.enabled = fallen;
            if (standCollider == null && fallenCollider == null)
                foreach (Collider col in GetComponentsInChildren<Collider>(true))
                    if (col != beamCollider) col.enabled = stand;
        }

        /// <summary>Seconds until the boat's row reaches this piece (negative once it has passed).</summary>
        float SecondsToBoat()
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return 99f;
            float tide = OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f;
            return (transform.position.z - boat.transform.position.z) / tide;
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (floats) transform.rotation = WaveTilt * Quaternion.Euler(0f, yaw, 0f);

            switch (Motion)
            {
                case CourseMotion.Slide: TickSlide(); break;
                case CourseMotion.Spin:
                    yaw += a * dt;
                    if (!floats) transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    break;
                case CourseMotion.Topple: TickTopple(dt); break;
                case CourseMotion.Rise: TickRise(dt); break;
                case CourseMotion.Pulse: TickPulse(); break;
            }
        }

        void TickSlide()
        {
            float period = Mathf.Max(0.5f, b);
            float off = a * Mathf.Sin((Time.time / period + c) * Mathf.PI * 2f);
            Vector3 p = transform.position;
            p.x += off - lastSlide;
            transform.position = p;
            lastSlide = off;
        }

        // ------------------------------------------------------------------ topple

        void TickTopple(float dt)
        {
            float t = SecondsToBoat();
            if (!warned && t < a + b)
            {
                warned = true;
                warnStart = Time.time;
                if (aimsAtBoat) AimFallAtBoat(t);
                MarkFallLine(b + 0.7f);
            }
            if (warned && state < 1f)
            {
                if (t > a)
                {
                    // Creak and shiver before the fall.
                    float shake = Mathf.Sin(Time.time * 38f) * 1.6f * Mathf.Clamp01((Time.time - warnStart) / Mathf.Max(0.1f, b));
                    if (visual != null) visual.localRotation = Quaternion.Euler(0f, 0f, -shake - 2f);
                    Flare(1f);
                    WarnBoat(t - a + 0.5f, FallMidpoint());
                }
                else
                {
                    state = Mathf.MoveTowards(state, 1f, dt / 0.55f);
                    float eased = state * state;   // tips slowly, then crashes down
                    if (visual != null) visual.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Lerp(2f, 88f, eased));
                    if (eased > 0.45f && !Armed)
                    {
                        Armed = true;
                        SetColliders(false, true);
                    }
                    if (state >= 1f) Landed();
                }
            }
        }

        // A Kraken arm reaches for you: if the boat will be within its reach (a circle of fallLength
        // round its base) when it falls, it turns to fall across where the boat is heading. The fall line
        // is marked now and stays put, so a sideways move still gets clear.
        void AimFallAtBoat(float secondsToBoat)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            float tide = OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f;
            float fallIn = Mathf.Max(0f, secondsToBoat - a);
            float boatX = AttackDirector.Instance != null ? AttackDirector.Instance.Aim(fallIn + 0.3f, AttackDirector.Instance.PickAim()).x : boat.transform.position.x;
            // Where the base will be relative to the boat when it falls.
            Vector3 d = new Vector3(boatX - transform.position.x, 0f, -(a * tide));
            if (d.magnitude > fallLength + 1.5f || d.sqrMagnitude < 0.01f) return;
            d.Normalize();
            yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Vector3 FallDirection { get { return transform.rotation * Vector3.right; } }
        Vector3 FallMidpoint() { Vector3 d = FallDirection; d.y = 0f; return transform.position + d.normalized * fallLength * 0.55f; }

        void MarkFallLine(float life)
        {
            SeaEventDirector events = SeaEventDirector.Instance;
            if (events == null) return;
            Vector3 d = FallDirection; d.y = 0f; d.Normalize();
            int n = Mathf.Max(3, Mathf.RoundToInt(fallLength / 1.1f));
            for (int i = 1; i <= n; i++)
            {
                Vector3 p = transform.position + d * (fallLength * i / n);
                p.y = 0.15f;
                events.Glow(p, Danger, 0.38f, life, Vector3.zero, 1.6f, 0.4f, PropShape.Shard);
            }
        }

        void Landed()
        {
            Vector3 p = FallMidpoint();
            p.y = 0f;
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, fallLength * 0.7f, 2.2f, 1.1f);
            if (VfxLibrary.Instance != null && VfxLibrary.Instance.splash != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, p, 0.8f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.18f);
            Flare(0f);
        }

        // ------------------------------------------------------------------ rise

        void TickRise(float dt)
        {
            float t = SecondsToBoat();
            if (!warned && t < a + b)
            {
                warned = true;
                warnStart = Time.time;
                SeaEventDirector events = SeaEventDirector.Instance;
                if (events != null) events.Ring(new Vector3(transform.position.x, 0f, transform.position.z), radius + 0.35f, Danger, b + 0.5f, 10);
            }
            if (!warned) return;
            if (state < 1f && t > a)
            {
                // Bubbles boil up where it will break the surface.
                if (Time.time > nextBubble && OceanController.Instance != null)
                {
                    nextBubble = Time.time + 0.45f;
                    OceanController.Instance.AddRipple(transform.position, radius * 1.4f, 1.1f, 0.6f);
                }
                if (visual != null) visual.localPosition = visualHome + Vector3.down * (RiseDepth - 0.6f * Mathf.Clamp01((Time.time - warnStart) / Mathf.Max(0.1f, b)));
                WarnBoat(t - a + 0.4f, transform.position);
            }
            else if (state < 1f)
            {
                if (state == 0f)
                {
                    Vector3 p = transform.position; p.y = 0f;
                    if (VfxLibrary.Instance != null && VfxLibrary.Instance.splash != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                    if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, radius * 2.6f, 2.4f, 1f);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, p, 0.9f);
                }
                state = Mathf.MoveTowards(state, 1f, dt / 0.42f);
                float eased = 1f - (1f - state) * (1f - state);
                if (visual != null) visual.localPosition = visualHome + Vector3.down * ((RiseDepth - 0.6f) * (1f - eased));
                if (eased > 0.6f && !Armed)
                {
                    Armed = true;
                    SetColliders(true, false);
                }
            }
        }

        // ------------------------------------------------------------------ pulse

        void TickPulse()
        {
            if (beam == null) return;
            float period = Mathf.Max(1f, a);
            float phase = Mathf.Repeat(Time.time / period + c, 1f);
            float onShare = Mathf.Clamp(b, 0.2f, 0.8f);
            float warnShare = Mathf.Min(0.45f / period, 1f - onShare);
            bool on = phase < onShare;
            bool warning = !on && phase > 1f - warnShare;
            PulseWarning = warning;
            float thick = on ? 1f : warning ? (Mathf.Sin(Time.time * 45f) > 0f ? 0.55f : 0.18f) : 0.16f;
            if (on && phase < 0.04f) thick = 1.3f;   // a bright snap as it comes on
            beam.localScale = new Vector3(1f, thick, thick);
            if (beamCollider != null) beamCollider.enabled = on;
            Armed = on;
            Flare(on || warning ? 1f : 0f);
        }

        // ------------------------------------------------------------------ shared

        void WarnBoat(float secondsLeft, Vector3 at)
        {
            AttackDirector attack = AttackDirector.Instance;
            if (attack == null) return;
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            // Only when the boat is actually in the way.
            float reach = Motion == CourseMotion.Topple ? fallLength * 0.6f + 1.2f : radius + 1.5f;
            Vector3 off = boat.transform.position - at; off.y = 0f;
            if (Mathf.Abs(off.x) > reach + 2f) return;
            attack.Warn(at, 0.5f, secondsLeft, reach);
        }

        void Flare(float amount)
        {
            if (warnGlows == null || glowScale == null) return;
            float k = 1f + amount * (0.35f + 0.25f * Mathf.Sin(Time.time * 18f));
            for (int i = 0; i < warnGlows.Length && i < glowScale.Length; i++)
                if (warnGlows[i] != null) warnGlows[i].transform.localScale = glowScale[i] * k;
        }
    }
}
