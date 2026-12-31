// Jellyfish: a glowing obstacle that pulses and swims in patterns.
//
// The pulsing bell and swaying tentacles are done in the shader
// (StarlitJellyfish.shader). This script only moves it around:
//   Sine   - weaves left and right
//   Circle - swims in small loops
//   Dart   - picks a new spot every pulse and glides to it
//   Drift  - drifts with the current like real jellyfish do: a weak
//            pulse forward, carried sideways by the water. A bloom is many
//            jellies sharing one current, so the whole field slides together.
// It also makes its light and water glow pulse along with the bell.
//
// The body (JellyModel) and its swimming are driven from here: one swim cycle
// (JellyModel.Pulse/Thrust) is sent to the shader each frame, so the bell's
// stroke, the push it gives, the small lift and the tentacles trailing behind
// all happen together. The bell tips toward the way it swims.
//
// Hunting jellies:
//   Sting  (bloom jellies) Box jellyfish have eyes and swim toward light,
//          so the lantern draws them. When the boat passes close ahead, a
//          jelly contracts its bell (it glows hot, rings pulse) and darts in
//          a straight line at where the boat will be, stinging as it goes and
//          with a pulse at the end. The aim locks before the dart, so a
//          sideways step dodges it. One dart each (two from Orca Strait on).
//   Lash   (lion's mane) The lion's mane trails the longest tentacles in the
//          sea, a net many metres long. Here it holds station ahead of the
//          boat and whips its tentacle curtain across the lane: the line it
//          will strike along glows and ripples, slides to follow you, locks,
//          and then lashes down. Two or three lashes, quicker each time.
// Both ask the AttackDirector for a turn (darts have their own small pool so
// a bloom feels alive; in Glow Reef two at once at most) and use its aim. A burst
// of light stuns a jelly: it dims, sinks away and leaves an orb.

using UnityEngine;

namespace StarlitTides
{
    public class Jellyfish : Obstacle
    {
        public enum SwimPattern { Sine, Circle, Dart, Drift }

        [Header("Jellyfish")]
        public float pulseSpeed = 2.4f;   // keep the same as the material's Pulse Speed
        public float swimWidth = 2.5f;
        public float swimFrequency = 0.6f;
        public Light glowLight;
        public float glowLightBase = 1.2f;
        public WaterDisturber waterGlow;

        public enum Hunting { Drift, Sting, Lash }
        enum Step { Idle, Windup, Strike, Leave }

        // Bloom darts share their own small pool (on top of the director's spacing).
        static readonly System.Collections.Generic.List<Jellyfish> darting = new System.Collections.Generic.List<Jellyfish>();
        static float lastDart = -10f;

        static readonly Color WarnBell = new Color(4.5f, 1.4f, 0.35f, 1f);
        static readonly int BellColorId = Shader.PropertyToID("_BellColor");

        SwimPattern pattern;
        Hunting hunting;
        Vector3 current;          // the bloom's sea current
        int attacksLeft;
        bool charging, hasToken, stunned;
        Step step;
        AttackDirector.AimMode aimMode;
        Vector3 aim, dartDir, lashEnd;
        float dartLeft, dartSpeed, closest, stationX;
        int attacksMade;
        LineRenderer tentacles;
        static Material tentacleMat;
        MaterialPropertyBlock tentacleBlock;
        static readonly int TentacleColorId = Shader.PropertyToID("_Color");
        float charge, chargeTime, attackCooldown;
        float limpAge, limpSide = 1f, bubbleTimer;   // stunned: it tips over and sinks out of sight
        const float LimpTime = 2.9f;
        float charmLeft, charmSide = 1f;   // charmed by Siren Song: it swims beside the boat
        float LimpSink { get { return Mathf.Clamp01((limpAge - 0.5f) / 1.9f); } }
        float markTimer;
        Collider hitCollider;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        Color baseBell;
        bool hasBell;
        float baseFloat;
        float startX;
        float dartTargetX;
        float nextDartTime;
        float weave, weavePhase;  // the swim pattern's sideways offset (moved by deltas, never snapped)

        // Body animation (JellyModel + StarlitJellyBell.shader).
        Renderer[] bells;
        MaterialPropertyBlock bellBlock;
        float cyclePhase;
        Vector3 swimVel, visualBase;
        Quaternion visualRot = Quaternion.identity;
        const float Lift = 0.04f;   // object units, same as the material's _Lift
        static readonly int CycleId = Shader.PropertyToID("_Cycle"), DrivenId = Shader.PropertyToID("_Driven"),
            TrailId = Shader.PropertyToID("_Trail"), WarmId = Shader.PropertyToID("_Warm"), DimId = Shader.PropertyToID("_Dim"),
            FlashId = Shader.PropertyToID("_Flash"), LobedId = Shader.PropertyToID("_Lobed"), PhaseId = Shader.PropertyToID("_Phase"),
            LiftId = Shader.PropertyToID("_Lift");
        float warmth;

        protected override void Awake()
        {
            base.Awake();
            if (glowLight != null) glowLightBase = glowLight.intensity;
            hitCollider = GetComponent<Collider>();
            renderers = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            foreach (Renderer r in renderers)
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(BellColorId)) { baseBell = r.sharedMaterial.GetColor(BellColorId); hasBell = true; break; }
            baseFloat = floatOffset;
            SetUpBody();
        }

        // Swap in the modelled body and hand its swim cycle to the shader.
        void SetUpBody()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer r in renderers)
            {
                if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null || r.sharedMaterial.shader.name != "StarlitTides/JellyBell") continue;
                JellyModel.Species species = JellyModel.SpeciesOf(r.sharedMaterial);
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = JellyModel.Get(species);
                list.Add(r);
            }
            bells = list.ToArray();
            if (bells.Length == 0) return;
            bellBlock = new MaterialPropertyBlock();
            cyclePhase = Random.value;
            if (visual != null) { visualBase = visual.localPosition; visualRot = visual.localRotation; }
            bool lion = JellyModel.SpeciesOf(bells[0].sharedMaterial) == JellyModel.Species.LionsMane;
            foreach (Renderer r in bells)
            {
                r.GetPropertyBlock(bellBlock);
                bellBlock.SetFloat(DrivenId, 1f);
                bellBlock.SetFloat(LobedId, lion ? 1f : 0f);
                bellBlock.SetFloat(PhaseId, cyclePhase);
                bellBlock.SetFloat(LiftId, Lift);
                r.SetPropertyBlock(bellBlock);
            }
        }

        /// <summary>Where this jelly is in its swim cycle (cycles; the fraction is the phase).</summary>
        public float Cycle { get { return Time.time * pulseSpeed / (Mathf.PI * 2f) + cyclePhase; } }

        /// <summary>The push of the current stroke (averages 1 over a cycle).</summary>
        public float Thrust { get { return JellyModel.Thrust(Cycle); } }

        /// <summary>Animates the body: the stroke, a small lift, the bell tipping toward
        /// 'swim' (m/s through the water) and the tentacles trailing behind. Bosses
        /// that move a jelly themselves call this every frame.</summary>
        public void Animate(float dt, Vector3 swim, float flash)
        {
            if (bells == null || bells.Length == 0) return;
            float cycle = Cycle;
            swimVel = Vector3.Lerp(swimVel, swim, 1f - Mathf.Exp(-dt * 3f));
            Vector3 flat = new Vector3(swimVel.x, 0f, swimVel.z);
            float speed = flat.magnitude;
            if (visual != null)
            {
                // Lifts a little on each stroke (the shader drags the tentacles behind it).
                float pulse = JellyModel.Pulse(cycle - 0.08f);
                visual.localPosition = visualBase + Vector3.up * ((pulse - 0.4f) * Lift * visual.localScale.y);
                // The bell leads: it tips toward where it is swimming, up to 28 degrees.
                Quaternion tip = speed > 0.05f
                    ? Quaternion.AngleAxis(Mathf.Min(28f, speed * 2.6f), Vector3.Cross(Vector3.up, flat / speed))
                    : Quaternion.identity;
                if (stunned) tip = Quaternion.AngleAxis(limpSide * 75f * Mathf.SmoothStep(0f, 1f, limpAge / 1.3f), Vector3.forward) * tip;
                visual.localRotation = tip * visualRot;
            }
            // The tentacles stream out the other way (object space, so the tilt is accounted for).
            Vector3 trail = visual != null ? visual.InverseTransformDirection(-flat) : -flat;
            trail = trail.normalized * Mathf.Clamp01(speed / 12f) * 0.55f;
            foreach (Renderer r in bells)
            {
                if (r == null) continue;
                r.GetPropertyBlock(bellBlock);
                bellBlock.SetFloat(CycleId, cycle);
                bellBlock.SetVector(TrailId, trail);
                bellBlock.SetFloat(WarmId, stunned ? 0f : warmth);
                bellBlock.SetFloat(DimId, stunned ? Mathf.Lerp(0.2f, 1f, LimpSink) : 0f);
                bellBlock.SetFloat(FlashId, flash);
                r.SetPropertyBlock(bellBlock);
            }
        }

        public override bool IsCreature { get { return true; } }
        public override bool Stunnable { get { return !stunned && charmLeft <= 0f; } }
        public override bool IsThreatening { get { return charging; } }
        public override bool IsHostile { get { return !stunned && (charging || (hunting != Hunting.Drift && attacksLeft > 0)); } }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            pattern = (SwimPattern)GameRandom.Spawn.Range(0, 3);
            startX = transform.position.x;
            dartTargetX = startX;
            nextDartTime = 0f;
            extraDrift = Vector3.zero;
            current = Vector3.zero;
            weave = 0f; weavePhase = Seed;
            swimVel = Vector3.zero;
            hunting = Hunting.Drift;
            attacksLeft = 0;
            charging = false; hasToken = false; stunned = false;
            step = Step.Idle; attacksMade = 0;
            charmLeft = 0f;
            ShowTentacles(false);
            attackCooldown = 0f;
            floatOffset = baseFloat;
            if (hitCollider != null) hitCollider.enabled = true;
            SetBellWarmth(0f);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseToken();
        }

        /// <summary>Drift with a sea current (m/s), as part of a bloom.</summary>
        public void BeginDrift(Vector3 current)
        {
            pattern = SwimPattern.Drift;
            current.y = 0f;
            this.current = current;
            extraDrift = current;
        }

        /// <summary>A bloom jelly: drawn to the boat and stings when it's close.</summary>
        public void BeginSting()
        {
            hunting = Hunting.Sting;
            attacksLeft = AttackDirector.Instance != null && AttackDirector.Instance.Pressure >= 0.55f ? 2 : 1;
            attackCooldown = GameRandom.Encounter.Range(0f, 0.6f);
        }

        /// <summary>A lion's mane: slows as it nears the boat and drops its tentacle net over a wide ring.</summary>
        public void BeginLash()
        {
            hunting = Hunting.Lash;
            attacksLeft = Mathf.Clamp(AttackDirector.Instance != null ? AttackDirector.Instance.StrikesPerHunter : 2, 2, 3);
            attackCooldown = 0.3f;
            stationX = transform.position.x;
        }

        public override void Stun(float seconds, Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            stunned = true;
            limpAge = 0f; bubbleTimer = 0f;
            limpSide = Random.value < 0.5f ? -1f : 1f;
            charging = false;
            step = Step.Leave;
            ReleaseToken();
            ShowTentacles(false);
            SetBellWarmth(0f);
            if (hitCollider != null) hitCollider.enabled = false;
            Vector3 away = transform.position - from; away.y = 0f;
            current = (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 3f;
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(transform.position, hunting == Hunting.Lash ? 3 : 1);
        }

        /// <summary>Thrown back by a blast of light: the sting is broken off, but it will try again.</summary>
        public override void Shove(Vector3 from, float metres)
        {
            if (stunned || charmLeft > 0f || !isActiveAndEnabled) return;
            BreakOff();
            attackCooldown = Mathf.Max(attackCooldown, 1.6f * Haste);
            Vector3 away = transform.position - from; away.y = 0f;
            Slide(away.sqrMagnitude > 0.01f ? away : Vector3.right, metres);
        }

        public override void Scare(Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            Shove(from, 6f);
            attacksLeft = 0;
            step = Step.Leave;
        }

        void BreakOff()
        {
            ReleaseToken();
            if (charging && AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, true);   // (nothing learned from it)
            charging = false;
            if (step != Step.Leave) step = Step.Idle;
            extraDrift = current;
            ShowTentacles(false);
            SetBellWarmth(0f);
        }

        public override bool Charmable { get { return IsHostile && charmLeft <= 0f; } }
        public override bool IsCharmed { get { return charmLeft > 0f; } }

        public override void Charm(float seconds, float side)
        {
            if (!Charmable) return;
            BreakOff();
            charmLeft = seconds;
            charmSide = side;
            if (hitCollider != null) hitCollider.enabled = false;
        }

        public override void EndCharm() { if (charmLeft > 0f) LeaveCharm(); }

        // The song is over: it drifts off to its own side and never stings again.
        void LeaveCharm()
        {
            charmLeft = 0f;
            hunting = Hunting.Drift;
            pattern = SwimPattern.Drift;
            attacksLeft = 0;
            current = new Vector3(charmSide * 4f, 0f, 0f);
        }

        void ReleaseToken()
        {
            if (hasToken && AttackDirector.Instance != null) AttackDirector.Instance.EndStrike(this);
            hasToken = false;
            darting.Remove(this);
        }

        void SetBellWarmth(float t)
        {
            warmth = t;   // (the modelled body reads it in Animate)
            if (!hasBell || renderers == null) return;
            Color c = t > 0f ? Color.Lerp(baseBell, WarnBell, t) : baseBell;
            if (stunned) c = baseBell * Mathf.Lerp(0.85f, 0.25f, LimpSink);
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BellColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        static float Tide { get { return OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f; } }
        static float Telegraph { get { return AttackDirector.Instance != null ? AttackDirector.Instance.TelegraphTime : 1f; } }
        static float Pressure { get { return AttackDirector.Instance != null ? Mathf.Clamp01(AttackDirector.Instance.Pressure) : 0.5f; } }
        float Haste { get { return (AttackDirector.Instance != null ? AttackDirector.Instance.Haste : 1f) * Mathf.Pow(0.8f, attacksMade); } }
        const float StingRadius = 1.9f;
        const float LashWidth = 1.15f;

        // Hits the boat if it is within 'radius' of p (or of the segment p..q); tracks the closest pass.
        void StingAt(Vector3 p, Vector3 q, float radius, BoatController boat)
        {
            Vector3 b = boat.transform.position;
            float d = DistanceToSegment(new Vector2(b.x, b.z), new Vector2(p.x, p.z), new Vector2(q.x, q.z)) - radius;
            closest = Mathf.Min(closest, Mathf.Max(0f, d));
            if (d <= 0f && !boat.IsInvulnerable && !HasHitBoat) { ArmHit(); boat.TakeHit(this); }
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        void Ripple(Vector3 p, float radius, float strength, float life)
        {
            OceanController ocean = OceanController.Instance;
            if (ocean != null) ocean.AddRipple(new Vector3(p.x, ocean.GetWaterHeight(p), p.z), radius, strength, life);
        }

        void EndAttack(bool hitPossible)
        {
            bool hit = HasHitBoat;
            if (AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, hit);
            if (!hit && hitPossible && closest < 1.8f && NearMissDetector.Instance != null) NearMissDetector.Instance.AwardDodge();
            ReleaseToken();
            charging = false;
            SetBellWarmth(0f);
            attacksLeft--;
            attacksMade++;
        }

        // ---- bloom jellies: drawn to the light, they dart at the boat ----
        void TickSting(float dt, BoatController boat, bool playing)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            AttackDirector director = AttackDirector.Instance;
            switch (step)
            {
                case Step.Idle:
                {
                    extraDrift = current;
                    attackCooldown -= dt;
                    float dz = pos.z - b.z, dx = Mathf.Abs(pos.x - b.x);
                    // Glow Reef teaches the sting: one more jelly at once than the zone's other hunters (so two), and never
                    // both in the same moment, so there is always a way to step.
                    VoyageDirector voyage = VoyageDirector.Instance;
                    bool reef = voyage != null && voyage.ZoneIndex == 1;
                    int pool = director != null ? director.MaxStrikers + (reef ? 1 : 2) : 3;
                    darting.RemoveAll(j => j == null || !j.isActiveAndEnabled);
                    if (playing && attacksLeft > 0 && attackCooldown <= 0f && dz > 1.5f && dz < 16f && dx < 11f
                        && darting.Count < pool && Time.time - lastDart > (reef ? 0.5f : 0.25f) && director != null)
                    {
                        darting.Add(this);
                        lastDart = Time.time;
                        aimMode = director.PickAim();
                        director.ReportAttackStart(this);
                        step = Step.Windup;
                        charging = true; charge = 0f;
                        chargeTime = Telegraph * 0.7f + 0.1f;
                        dartSpeed = 11f + 6f * Pressure;
                        closest = float.MaxValue;
                        markTimer = 0f;
                        ArmHit();
                    }
                    break;
                }
                case Step.Windup:
                {
                    // The bell contracts and glows; it holds its place in the water (against the tide).
                    extraDrift = new Vector3(0f, 0f, Tide);
                    charge += dt;
                    float t = Mathf.Clamp01(charge / chargeTime);
                    SetBellWarmth(t);
                    // The aim follows the boat until the caution sign comes up, then holds.
                    float signLeft = chargeTime - charge + new Vector2(aim.x - pos.x, aim.z - pos.z).magnitude / Mathf.Max(1f, dartSpeed);
                    if (t < 0.75f && director != null && signLeft > director.CautionWindow(StingRadius + 0.2f)) aim = director.Intercept(pos, dartSpeed, chargeTime - charge, aimMode, this);
                    aim.y = 0f;
                    markTimer -= dt;
                    if (markTimer <= 0f)
                    {
                        markTimer = t > 0.65f ? 0.09f : 0.15f;
                        Ripple(pos, 1.2f + 0.8f * t, 1.2f + 2f * t, 0.3f);
                        Ripple(Vector3.Lerp(pos, aim, 0.5f), 1f, 0.8f + 1.6f * t, 0.3f);
                        Ripple(aim, StingRadius * (0.7f + 0.4f * t), 1f + 2f * t, 0.3f);
                    }
                    if (director != null) director.Warn(aim, t, signLeft, StingRadius + 0.2f);
                    if (!playing) { step = Step.Idle; EndAttack(false); break; }
                    if (charge >= chargeTime)
                    {
                        Vector3 d = aim - pos; d.y = 0f;
                        dartDir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back;
                        dartLeft = d.magnitude / dartSpeed + 0.25f;
                        step = Step.Strike;
                        Ripple(pos, 2f, 2.5f, 0.4f);
                    }
                    break;
                }
                case Step.Strike:
                {
                    // The dart: a straight jet, stinging anything it brushes, and a pulse at the end.
                    extraDrift = dartDir * dartSpeed + new Vector3(0f, 0f, Tide);
                    SetBellWarmth(1f);
                    // A long dart is still coming: keep the caution sign up over the spot until it lands.
                    if (AttackDirector.Instance != null && dartLeft > 0.25f) AttackDirector.Instance.Warn(aim, 1f, dartLeft - 0.25f, StingRadius + 0.2f);
                    StingAt(pos, pos, StingRadius * 0.7f, boat);
                    dartLeft -= dt;
                    if (dartLeft <= 0f)
                    {
                        Ripple(pos, StingRadius * 1.2f, 3f, 0.5f);
                        StingAt(pos, pos, StingRadius, boat);
                        EndAttack(true);
                        step = Step.Idle;
                        attackCooldown = 1.4f * Haste;
                        extraDrift = current;
                    }
                    break;
                }
            }
        }

        // ---- lion's mane: holds station ahead and lashes its tentacle curtain across the lane ----
        void TickLash(float dt, BoatController boat, bool playing)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            AttackDirector director = AttackDirector.Instance;
            float tide = Tide;
            if (step == Step.Leave || stunned) { extraDrift = current; ShowTentacles(false); return; }

            float dz = pos.z - b.z;
            bool onStation = dz < 24f;
            if (!onStation) { extraDrift = current; ShowTentacles(false); return; }

            // On station: keep ~17 m ahead, drifting slowly over toward the boat's side of the lane.
            float holdZ = (17f + Mathf.Sin(Time.time * 0.5f + Seed) * 1.5f - dz) * 1.5f;
            stationX = Mathf.MoveTowards(stationX, Mathf.Clamp(b.x * 0.6f, -PlayArea.ObstacleHalfWidth * 0.7f, PlayArea.ObstacleHalfWidth * 0.7f), 1.5f * dt);
            extraDrift = new Vector3((stationX - pos.x) * 1.5f, 0f, tide + holdZ);

            Vector3 restEnd = pos + new Vector3(Mathf.Sin(Time.time * 0.7f + Seed) * 1.5f, 0f, -7f);
            switch (step)
            {
                case Step.Idle:
                    DrawTentacles(pos, restEnd, 0.12f, 0.35f);
                    attackCooldown -= dt;
                    if (attacksLeft <= 0) { step = Step.Leave; break; }
                    if (playing && attackCooldown <= 0f && director != null && director.TryBeginStrike(this))
                    {
                        hasToken = true;
                        aimMode = director.PickAim();
                        director.ReportAttackStart(this);
                        step = Step.Windup;
                        charging = true; charge = 0f;
                        chargeTime = Telegraph * 0.95f + 0.3f;
                        closest = float.MaxValue;
                        lashEnd = LashLine(pos, b, director.Aim(chargeTime, aimMode, this).x);
                        markTimer = 0f;
                        ArmHit();
                    }
                    break;
                case Step.Windup:
                {
                    charge += dt;
                    float t = Mathf.Clamp01(charge / chargeTime);
                    SetBellWarmth(t);
                    // The line it will strike along slides after you for 60% of the warning, then locks.
                    if (t < 0.6f && director != null && chargeTime - charge > director.CautionWindow(LashWidth + 0.5f))
                    {
                        Vector3 want = LashLine(pos, b, director.Aim(chargeTime - charge, aimMode, this).x);
                        lashEnd = Vector3.MoveTowards(lashEnd, want, 9f * dt);
                    }
                    Vector3 end = new Vector3(lashEnd.x, 0f, b.z - 6f);
                    // Tentacles reach out along the line as the warning runs.
                    DrawTentacles(pos, Vector3.Lerp(restEnd, end, Mathf.SmoothStep(0f, 1f, t)), 0.1f + 0.12f * t, 0.4f + 1.4f * t);
                    markTimer -= dt;
                    if (markTimer <= 0f)
                    {
                        markTimer = t > 0.65f ? 0.1f : 0.16f;
                        for (float f = 0.15f; f <= 1.001f; f += 0.17f) Ripple(Vector3.Lerp(pos, end, f), 1.1f, 0.9f + 1.8f * t, 0.3f);
                    }
                    if (director != null) director.Warn(new Vector3(Mathf.Lerp(pos.x, end.x, dz / Mathf.Max(1f, pos.z - end.z)), 0f, b.z), t, chargeTime - charge, LashWidth + 0.5f);
                    if (!playing) { step = Step.Idle; EndAttack(false); attackCooldown = 1f; break; }
                    if (charge >= chargeTime) { step = Step.Strike; charge = 0f; for (float f = 0.1f; f <= 1.001f; f += 0.1f) Ripple(Vector3.Lerp(pos, end, f), 1.6f, 3f, 0.5f); }
                    break;
                }
                case Step.Strike:
                {
                    // The lash: the curtain slams down along the line and stings everything on it.
                    charge += dt;
                    Vector3 end = new Vector3(lashEnd.x, 0f, b.z - 6f);
                    DrawTentacles(pos, end, 0.32f, 3.2f);
                    StingAt(pos, end, LashWidth, boat);
                    SetBellWarmth(1f);
                    if (charge > 0.4f)
                    {
                        EndAttack(true);
                        step = Step.Idle;
                        attackCooldown = 0.9f * Haste;
                    }
                    break;
                }
            }
        }

        // The tentacle line from the bell, through the boat's row at 'crossX', to 6 m behind the boat.
        static Vector3 LashLine(Vector3 bell, Vector3 boat, float crossX)
        {
            float toBoat = Mathf.Max(1f, bell.z - boat.z);
            float toEnd = bell.z - (boat.z - 6f);
            float x = bell.x + (Mathf.Clamp(crossX, -PlayArea.HalfWidth, PlayArea.HalfWidth) - bell.x) * toEnd / toBoat;
            return new Vector3(x, 0f, boat.z - 6f);
        }

        void ShowTentacles(bool on)
        {
            if (tentacles != null && tentacles.gameObject.activeSelf != on) tentacles.gameObject.SetActive(on);
        }

        void DrawTentacles(Vector3 from, Vector3 to, float width, float glow)
        {
            if (tentacles == null)
            {
                if (tentacleMat == null && AbilitySystem.Instance != null)
                    tentacleMat = AbilitySystem.Instance.Glow(new Color(1.6f, 0.45f, 0.9f), 1.3f, 0f, 0f, 0f, 0.7f);
                if (tentacleMat == null) return;
                GameObject go = new GameObject("Lion's Mane Tentacles");
                go.transform.SetParent(transform, false);
                tentacles = go.AddComponent<LineRenderer>();
                tentacles.sharedMaterial = tentacleMat;
                tentacles.positionCount = 14;
                tentacles.useWorldSpace = true;
                tentacles.numCapVertices = 2;
                tentacles.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tentacles.receiveShadows = false;
            }
            ShowTentacles(true);
            OceanController ocean = OceanController.Instance;
            Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized);
            for (int i = 0; i < 14; i++)
            {
                float f = i / 13f;
                Vector3 p = Vector3.Lerp(from, to, f) + side * Mathf.Sin(f * 9f - Time.time * 3f + Seed) * 0.35f * f;
                p.y = (ocean != null ? ocean.GetWaterHeight(p) : 0f) + 0.15f;
                tentacles.SetPosition(i, p);
            }
            tentacles.widthMultiplier = width;
            Color c = Color.Lerp(new Color(1.6f, 0.45f, 0.9f), WarnBell, Mathf.Clamp01((glow - 0.4f) / 1.4f)) * glow;
            if (tentacleBlock == null) tentacleBlock = new MaterialPropertyBlock();
            tentacleBlock.SetColor(TentacleColorId, c);
            tentacles.SetPropertyBlock(tentacleBlock);
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);

            float age = Time.time - SpawnTime;
            BoatController boat = BoatController.Instance;
            GameManager game = GameManager.Instance;
            bool playing = game != null && game.IsPlaying;
            if (charmLeft > 0f)
            {
                charmLeft -= dt;
                if (charmLeft <= 0f || boat == null) LeaveCharm();
            }
            if (boat != null && !stunned && charmLeft <= 0f)
            {
                if (hunting == Hunting.Sting) TickSting(dt, boat, playing);
                else if (hunting == Hunting.Lash) TickLash(dt, boat, playing);
            }
            if (stunned)
            {
                // Tips over, dims and sinks in a trail of bubbles; it's only gone once it is deep under.
                limpAge += dt;
                floatOffset -= Mathf.Lerp(0.2f, 3.2f, LimpSink) * Mathf.Clamp(radius / 1.5f, 1f, 1.8f) * dt;
                if (limpAge >= LimpTime) { Despawn(); return; }
                SetBellWarmth(0f);
                bubbleTimer -= dt;
                if (bubbleTimer <= 0f) { bubbleTimer = 0.16f; AbilityFx.Bubbles(transform.position, radius * 0.5f, 3); }
            }
            // Hunting jellies drive their own drift (darts, holding station); the rest drift with the current.
            bool hunted = hunting != Hunting.Drift && !stunned;
            if (!hunted) extraDrift = pattern == SwimPattern.Drift ? current : Vector3.zero;
            if (stunned)
            {
                current *= Mathf.Exp(-1.2f * dt);
                extraDrift = current + new Vector3(0f, 0f, Tide * 0.45f);   // hangs in the water: seen sinking before the tide takes it past
            }
            if (charmLeft > 0f && boat != null)
            {
                Vector3 to = EscortSpot(boat.transform.position, charmSide) - transform.position; to.y = 0f;
                extraDrift = Vector3.ClampMagnitude(to * 3f, 16f) + new Vector3(0f, 0f, OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f);
            }
            Vector3 position = transform.position;

            // The swim pattern. It moves the jelly by deltas, so a dart or a lash (which drive it
            // through extraDrift) never snaps back to where the pattern "should" be; and it swims in
            // strokes, pushed by each contraction, coasting between them.
            bool steering = charmLeft > 0f || hunted && (hunting == Hunting.Lash || step != Step.Idle);
            float thrust = 0.45f + 0.55f * Thrust;
            if (!steering && !stunned)
            {
                if (pattern == SwimPattern.Sine)
                {
                    weavePhase += dt * swimFrequency * Mathf.PI * 2f * thrust;
                    float w = Mathf.Sin(weavePhase) * swimWidth;
                    position.x += w - weave; weave = w;
                }
                else if (pattern == SwimPattern.Circle)
                {
                    weavePhase += dt * swimFrequency * 3f * thrust;
                    float w = Mathf.Cos(weavePhase) * swimWidth * 0.6f;
                    position.x += w - weave; weave = w;
                    position.z += Mathf.Sin(weavePhase) * swimWidth * 0.6f * dt * 3f * thrust;
                }
                else if (pattern == SwimPattern.Drift)
                {
                    // Each stroke gives a little push "up-current" (they swim against it).
                    position.z += Thrust * 0.25f * dt;
                }
                else // Dart
                {
                    if (age >= nextDartTime)
                    {
                        nextDartTime = age + Mathf.PI * 2f / pulseSpeed;   // once per pulse
                        dartTargetX = Mathf.Clamp(position.x + GameRandom.Spawn.Range(-swimWidth, swimWidth), -PlayArea.ObstacleHalfWidth, PlayArea.ObstacleHalfWidth);
                    }
                    position.x = Mathf.MoveTowards(position.x, dartTargetX, dt * 3f * thrust);
                }
                if (pattern != SwimPattern.Drift)
                {
                    position.x = Mathf.Clamp(position.x, -PlayArea.ObstacleHalfWidth, PlayArea.ObstacleHalfWidth);
                }
            }
            Vector3 moved = dt > 0f ? (position - transform.position) / dt : Vector3.zero;
            transform.position = position;

            // Pulse the light and water glow (0..1, same timing as the shader).
            float pulse = bells != null && bells.Length > 0 ? JellyModel.Pulse(Cycle) : 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
            float hot = charging ? 1f + 2f * Mathf.Clamp01(step == Step.Strike ? 1f : charge / Mathf.Max(0.05f, chargeTime)) : 1f;
            if (stunned) hot = Mathf.Lerp(0.8f, 0.15f, LimpSink);
            if (glowLight != null) glowLight.intensity = Mathf.Lerp(glowLightBase * 0.5f, glowLightBase * 1.3f, pulse) * hot;
            if (waterGlow != null) waterGlow.strengthMultiplier = 0.6f + pulse * 0.8f;

            // How it swims through the water (not counting the current that carries it): the pattern's
            // own motion plus its darts and station-keeping.
            Vector3 swim = moved + extraDrift - current;
            if (stunned) swim = Vector3.zero;
            Animate(dt, swim, 0f);
        }
    }
}
