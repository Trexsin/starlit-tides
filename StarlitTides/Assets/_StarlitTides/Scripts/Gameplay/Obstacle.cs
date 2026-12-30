// Obstacle: rocks and drifting logs. (Jellyfish and SeaCreature build on this class.)
//
// It drifts with the tide like everything else, and can also:
//   - rollSpeed:     roll around (logs)
//   - spinSpeed:     slowly turn on the water
//   - sidewaysDrift: slide across the lane (logs)
// Hitting one costs a lot of light. BoatController.TakeHit() calls OnBoatHit(),
// which adds the splash, ripple, screen shake and flash.
// It also remembers how close the boat came, for the near-miss bonus.

using UnityEngine;

namespace StarlitTides
{
    public enum ObstacleType { Rock, Log, Jellyfish, SeaCreature }

    public class Obstacle : DriftingObject
    {
        [Header("Obstacle")]
        public ObstacleType type = ObstacleType.Rock;
        [Tooltip("Light lost when the boat hits this.")]
        public float lightDamage = 0.25f;
        [Tooltip("Rough size, used for spawn spacing and near misses.")]
        public float radius = 1.2f;
        public Transform visual;

        [Header("Movement")]
        public float rollSpeed = 0f;
        public float spinSpeed = 0f;
        [Tooltip("Random sideways speed range (logs). The direction is picked at spawn.")]
        public Vector2 sidewaysDrift = Vector2.zero;

        public bool HasHitBoat { get; private set; }

        Collider[] shapes;
        /// <summary>All its colliders, on or off (OrbPlacement measures from them).</summary>
        public Collider[] Shapes { get { if (shapes == null) shapes = GetComponentsInChildren<Collider>(true); return shapes; } }

        // Logs float: they tilt and pitch along their length with the waves under them.
        float logYaw;
        protected override bool UsesWaveTilt { get { return type == ObstacleType.Log; } }
        protected override float TiltRadius { get { return Mathf.Max(radius, 0.6f); } }
        // Closest the boat has come, from its centre to our edge.
        public float ClosestApproach { get; private set; }
        public bool NearMissAwarded { get; set; }

        protected virtual void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        }

        protected override void OnSpawned()
        {
            HasHitBoat = false;
            shove = Vector3.zero;
            NearMissAwarded = false;
            ClosestApproach = float.MaxValue;

            // Random facing. Logs only turn a little so they lie across the lane.
            float angle = Random.Range(0f, 360f);
            if (type == ObstacleType.Log) angle = Random.Range(-35f, 35f);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
            logYaw = angle;

            if (sidewaysDrift != Vector2.zero)
            {
                // Drift toward the middle of the lane so logs cross your path.
                float speed = GameRandom.Spawn.Range(sidewaysDrift.x, sidewaysDrift.y);
                float direction = transform.position.x > 0f ? -1f : 1f;
                extraDrift = new Vector3(speed * direction, 0f, 0f);
            }
            if (PlacedOnSpawn) OrbPlacement.MakeRoom(this);   // landed on orbs that were already out: move them clear
        }

        /// <summary>False for pieces that are only in place after OnSpawned (they call OrbPlacement.MakeRoom themselves).</summary>
        protected virtual bool PlacedOnSpawn { get { return true; } }

        protected override void Tick(float dt)
        {
            if (visual != null && rollSpeed != 0f) visual.Rotate(rollSpeed * dt, 0f, 0f, Space.Self);
            if (type == ObstacleType.Log)
            {
                logYaw += spinSpeed * dt;
                transform.rotation = WaveTilt * Quaternion.Euler(0f, logYaw, 0f);
            }
            else if (spinSpeed != 0f) transform.Rotate(0f, spinSpeed * dt, 0f, Space.World);

            // Track how close the boat gets (ignoring height), for the near-miss bonus.
            BoatController boat = BoatController.Instance;
            if (boat != null && TracksApproach)
            {
                Vector3 offset = boat.transform.position - transform.position;
                offset.y = 0f;
                ClosestApproach = Mathf.Min(ClosestApproach, offset.magnitude - radius);
            }
        }

        /// <summary>True while it is winding up or making an attack (abilities aim for these first).</summary>
        public virtual bool IsThreatening { get { return false; } }

        /// <summary>True for a creature that still has an attack to make. Abilities wait for these: one that
        /// is leaving, has spent its attacks or is only drifting by isn't worth a long recharge.</summary>
        public virtual bool IsHostile { get { return IsThreatening; } }

        /// <summary>True for a loose rock, log or piece of wreckage that Breakwater can smash and Lantern Flare can push. Only the plain
        /// ones by default: waves, bosses and creatures build on this class too.</summary>
        public virtual bool Breakable { get { return GetType() == typeof(Obstacle) && lightDamage > 0f; } }

        /// <summary>True for creatures (SeaCreature, Jellyfish); rocks and logs are not.</summary>
        public virtual bool IsCreature { get { return Stunnable; } }
        protected override bool LingersBehind { get { return !IsCreature; } }

        /// <summary>True while light can stun it right now (a creature that isn't already stunned,
        /// leaving, or wary from its last stun); rocks and logs never can be.</summary>
        public virtual bool Stunnable { get { return false; } }

        /// <summary>A burst of light stuns the creature for 'seconds', pushing it away from 'from'.
        /// It stops attacking and drops a few orbs; a hunter with attempts left comes back afterwards.</summary>
        public virtual void Stun(float seconds, Vector3 from) { }

        /// <summary>Scripted calm (a boss ending): stun it and make sure it leaves afterwards.</summary>
        public virtual void SendAway(Vector3 from) { Stun(1.5f, from); }

        /// <summary>Frightened off (The Dragon Wakes): it breaks off its attack and leaves for good, unhurt, dropping nothing.</summary>
        public virtual void Scare(Vector3 from) { SendAway(from); }

        /// <summary>Taken by the kraken (Kraken's Debt): it goes limp where it is, sinks, and doesn't come back.</summary>
        public virtual void DragUnder(Vector3 from) { SendAway(from); }

        Vector3 shove;

        /// <summary>A blast of light pushes it about 'metres' away from 'from' (Lantern Flare). A creature loses
        /// the attack it was making, but not the attempt: it comes back and tries again. A loose rock slides
        /// off to the side, out of the boat's way. Anything else stands.</summary>
        public virtual void Shove(Vector3 from, float metres)
        {
            if (!Breakable) return;
            float side = transform.position.x - from.x;
            if (Mathf.Abs(side) < 0.3f) side = from.x > 0f ? -1f : 1f;   // dead ahead: toward the wider side
            Slide(new Vector3(Mathf.Sign(side), 0f, 0.3f), metres);
        }

        /// <summary>Slides it 'metres' across the water, fast at first and easing to a stop.</summary>
        protected void Slide(Vector3 direction, float metres) { shove = direction.normalized * metres * ShoveEase; }
        const float ShoveEase = 3f;

        /// <summary>True for a hunter that Siren Song can charm right now.</summary>
        public virtual bool Charmable { get { return false; } }

        /// <summary>True while it swims with the boat as an ally (Siren Song).</summary>
        public virtual bool IsCharmed { get { return false; } }

        /// <summary>It gives up the hunt and swims on the boat's 'side' (-1 or 1) for 'seconds', then leaves for good.</summary>
        public virtual void Charm(float seconds, float side) { }

        /// <summary>The charm is spent: it leaves now.</summary>
        public virtual void EndCharm() { }

        /// <summary>Where a charmed creature swims: beside the boat, a little ahead.</summary>
        protected Vector3 EscortSpot(Vector3 boat, float side)
        {
            float x = boat.x + side * (3.2f + radius * 0.6f);
            return new Vector3(x, 0f, boat.z + 1.5f + Mathf.Sin(Time.time * 0.9f + Seed) * 0.8f);
        }

        protected override void Update()
        {
            if (shove != Vector3.zero)
            {
                float dt = Time.deltaTime;
                transform.position += shove * dt;
                shove *= Mathf.Exp(-ShoveEase * dt);
                if (shove.sqrMagnitude < 0.01f) shove = Vector3.zero;
            }
            base.Update();
        }

        /// <summary>The hit was blocked (Bubble Shield): it counts as spent, without the crash effects.</summary>
        public void MarkBlocked()
        {
            HasHitBoat = true;
        }

        /// <summary>Lets a creature that attacks again and again land a fresh hit with its next strike.</summary>
        public void ArmHit()
        {
            HasHitBoat = false;
        }

        /// <summary>False while the obstacle can't hit you (a submerged turtle, a stalking orca),
        /// so slipping past it there doesn't count as a near miss.</summary>
        protected virtual bool TracksApproach { get { return true; } }

        // Called by the boat when it crashes into this obstacle.
        public virtual void OnBoatHit(BoatController boat)
        {
            HasHitBoat = true;

            Vector3 hitPoint = Vector3.Lerp(transform.position, boat.transform.position, 0.5f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.hit != null ? VfxLibrary.Instance.hit : VfxLibrary.Instance.splash, hitPoint);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(hitPoint, 3.5f, 2.5f, 1.8f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.PlayHit();
        }
    }
}
