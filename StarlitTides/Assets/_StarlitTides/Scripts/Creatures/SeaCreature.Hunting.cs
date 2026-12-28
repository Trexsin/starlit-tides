// SeaCreature (hunting): hit-and-run attacks, each based on what the real
// animal does.
//
// No creature follows the boat around. Each one comes in, makes 1 to 3
// attempts (more in later zones), and leaves: straight away if it lands a
// hit, or once it has used its attempts. Between attempts it backs off to a
// distance. Every attempt is telegraphed and committed: once the aim locks,
// the attack doesn't steer after you, so a clear sideways move always dodges.
// The creature is solid only during the attack itself.
//
// Aiming comes from the AttackDirector's model of the boat (smoothed velocity
// and turning, the real intercept for a charge, the player's dodge habit).
// Anchored spots slide to follow your course for the first 60% of the warning
// (you can see them move), then hold still.
//
// Most attacks are "anchored" in the sea: the danger spot (bubbles, a shadow,
// a ring on the water) appears ahead of the boat where it is heading and is
// carried toward it by the tide like everything else, so you watch it come
// and steer around it.
//
//   Carousel  (orcas) Orcas herd prey by circling it ("carousel feeding"),
//             (Their swimming is simulated in the water's frame, see
//             "orca swimming" below: they only ever move the way they face,
//             turn in arcs, bank into turns, beat their flukes faster the
//             faster they go, and roll up to breathe now and then.)
//             then take turns charging and ramming, and stun fish with tail
//             slaps. Here the pod circles in an arc ahead of the boat, fins
//             showing. One at a time an orca turns in (splash, its back breaks
//             the surface, a line of rings marks its path) and rams straight
//             through where the boat was heading, then swims back to the arc.
//             In later zones some surface ahead and lift their tail for a slap
//             that hits a marked ring.
//   PodPass   (dolphin pods) Travelling dolphins porpoise: long leaps between
//             short stretches at the surface. The pod crosses the lane ahead
//             in a staggered line, timed to cross your path; each landing spot
//             is marked a leap ahead. They're dangerous only at the surface
//             between leaps, so you thread the gaps. Then they turn and cross
//             again further ahead, or leave.
//   BowRider  (Lantern Bay dolphins) Ride the bow wave beside the boat (out
//             of the way, harmless) for a few seconds, then one show-off leap
//             across your path onto a marked spot, and away. Light damage:
//             they teach the rhythm.
//   Surfacer  (sea turtles) Turtles swim submerged and come up to breathe,
//             and big ones ram and bite. One swims in under your bow and
//             shadows you (a dark shape, a trail of bubbles), then picks its
//             spot: the bubbles boil there and it shoots straight up under
//             the boat. Commit to a move when the bubbles boil. Two attempts
//             or more, quicker each time.
//   Breacher  (manta rays) Mantas glide just under the surface, barrel-roll,
//             and breach: leap clear and come down with a slap. Its shadow
//             slides into your path ahead and holds there; the ring marks
//             where it will land; it breaches up out of the shadow and
//             belly-flops on the spot.
// Humpbacks blow a bubble net ahead of the boat where it's heading (it does
// not follow you) and lunge up through it as you arrive (BeginBubbleNet).
//
// A burst of light stuns a creature (Stun): it stops, dims, drifts away,
// leaves orbs and swims off. A blast that only pushes (Shove) breaks off the
// attack and throws it back, but it keeps its attempt and comes again. A charmed
// one (Charm) gives up the hunt and swims beside the boat for a while.

using UnityEngine;

namespace StarlitTides
{
    public partial class SeaCreature
    {
        public enum HuntStyle { None, BowRider, PodPass, Surfacer, Breacher, Carousel }
        enum HuntStep { Enter, Position, Windup, Strike, Regroup, Stunned, Flee, Shoved, Charmed }

        static readonly Color WarnGlow = new Color(4.6f, 1.5f, 0.4f, 1f);
        static readonly Color StunGlow = new Color(0.12f, 0.2f, 0.45f, 1f);
        static readonly Color DazedGlow = new Color(0.9f, 1.5f, 2.2f, 1f);
        static readonly Color CharmGlow = new Color(2.2f, 1.3f, 3.2f, 1f);
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        const float MaxHuntSeconds = 40f;
        // After a stun wears off the creature is wary: light can't stun it again for this long.
        const float StunWarySeconds = 4f;
        const float SlapRadius = 3.2f;
        // How far the boat has to move sideways to get clear of each attack (its body or ring, plus the
        // boat's half-width): sizes the caution sign (AttackDirector.CautionWindow).
        const float RamEscape = 2f, BowEscape = 2.1f, PodEscape = 1.8f, BreachEscape = 3f, LungeEscape = 3.6f;
        // A bow rider's leap is solid from 75% of its 1.1 s flight.
        const float BowLand = 0.83f;

        HuntStyle hunt;
        HuntStep step;
        float stepTime, huntTime;
        int attemptsLeft, attemptsMade;
        float waitSide = 1f;
        int podSlot;
        Vector3 huntPos;           // where it is (x, z), relative to the boat's frame; height is worked out each frame
        Vector3 aim;               // where the attack lands
        Vector3 strikeFrom, strikeDir;
        float strikeLength, strikeSpeed, windupTime, regroupTime, rideTime;
        bool aimLocked, hasToken, landed, tailSlap, slammed, firstPosition;
        AttackDirector.AimMode aimMode;
        float closestEdge;
        float stunLeft, stunWaryUntil;
        Vector3 stunVelocity;
        bool droppedOrbs;
        // Stunned: it goes limp, rolls over and sinks (see TickLimp).
        Quaternion limpFrom = Quaternion.identity, limpPose = Quaternion.identity;
        float limpAge, limpTime, limpExtra, limpSide = 1f, limpEase;
        float limpDepth, limpHeight, limpFall;   // caught in the air: it drops back into the sea first
        float bubbleTimer;
        bool drowned, gentle;         // sinking for good / a calmed boss, which dives instead
        float markTimer;
        float yaw;
        float warmth;              // 0..1: the warning glow
        Color baseGlowColor, baseRimColor;
        bool hasGlowColors;
        float baseDamage = -1f;

        // orcas
        float arcAngle, arcDir = 1f, arcSpeed;
        Vector3 slapFrom;          // tail slap: where it set off from (boat frame)
        // Tail slap: share of the warning spent swimming under to the spot (the rest is the
        // headstand), and the fastest it swims there (m/s past the boat).
        const float SlapTravel = 0.6f, SlapSwim = 16f;
        /// <summary>Diagnostics: every orca attack is a tail slap.</summary>
        public static bool DebugForceTailSlap;
        /// <summary>Diagnostics: the hunt step and attack in words.</summary>
        public string DebugState { get { return hunt + "/" + step + (tailSlap ? " slap" : "") + " t " + stepTime.ToString("F2") + " depth " + depth.ToString("F2"); } }
        float swimSpeed;           // speed through the water (m/s)
        float yawRate;             // degrees per second, smoothed (it drives the bank)
        bool steered;              // this frame's heading comes from the swim model
        float strokePhase;         // fluke beat (radians)
        float strokeShaderSpeed = -1f, strokeShaderAmount = -1f, driveSmooth;
        float nextBreath, breathClock = -1f;
        // dolphin passes
        float passHold, passSpeed, nextLeap, leapStartTime = -100f;
        // mantas
        float nextRoll, rollStart = -100f;
        // humpbacks
        bool netWarn;
        // pushed back, or charmed
        const float ShoveTime = 0.8f, ShoveEase = 3f;
        Vector3 shoveVelocity;
        float charmLeft, charmSide = 1f, passAhead = 0.5f;

        public bool IsHunting { get { return hunt != HuntStyle.None; } }
        public override bool IsCreature { get { return true; } }
        /// <summary>A boss (the Old Bull) shrugs off every stun.</summary>
        [System.NonSerialized] public bool stunImmune;
        // Not while already stunned or leaving, nor while wary from the last stun.
        public override bool Stunnable { get { return !stunImmune && step != HuntStep.Flee && step != HuntStep.Charmed && !IsStunned && Time.time >= stunWaryUntil; } }
        /// <summary>Hunting and stunned by light right now.</summary>
        public bool IsStunned { get { return hunt != HuntStyle.None && step == HuntStep.Stunned; } }
        public override bool IsThreatening
        {
            get { return hunt != HuntStyle.None ? step == HuntStep.Windup || step == HuntStep.Strike : phase == Phase.Ring || phase == Phase.Lunge; }
        }

        public override bool IsHostile
        {
            get { return hunt != HuntStyle.None ? attemptsLeft > 0 && step != HuntStep.Flee && step != HuntStep.Stunned && step != HuntStep.Charmed : IsThreatening; }
        }

        // ------------------------------------------------------------------ set-up

        void ResetHunt()
        {
            if (baseDamage < 0f) baseDamage = lightDamage;
            lightDamage = baseDamage;
            hunt = HuntStyle.None;
            step = HuntStep.Enter;
            hasToken = false;
            droppedOrbs = false;
            warmth = 0f;
            netWarn = false;
            stunLeft = 0f;
            stunWaryUntil = 0f;
            limpEase = 0f; limpHeight = 0f;
            drowned = gentle = false;

            if (materialInstance != null && materialInstance.HasProperty(GlowColorId))
            {
                if (!hasGlowColors)
                {
                    baseGlowColor = materialInstance.GetColor(GlowColorId);
                    baseRimColor = materialInstance.HasProperty(RimColorId) ? materialInstance.GetColor(RimColorId) : baseGlowColor;
                    hasGlowColors = true;
                }
                materialInstance.SetColor(GlowColorId, baseGlowColor);
                if (materialInstance.HasProperty(RimColorId)) materialInstance.SetColor(RimColorId, baseRimColor);
            }
        }

        void BeginHunting(HuntStyle style, float side, int slot, int attempts)
        {
            hunt = style;
            waitSide = side >= 0f ? 1f : -1f;
            podSlot = Mathf.Max(0, slot);
            attemptsLeft = Mathf.Clamp(attempts, 1, 3);
            attemptsMade = 0;
            step = HuntStep.Enter; stepTime = 0f; huntTime = 0f;
            huntPos = transform.position; huntPos.y = 0f;
            harmless = false;
            porpoise = false; leapPlanned = false; leapStart = -100f; lastHeight = 0f;
            NearMissAwarded = true;   // attacks judge their own near misses
            depth = targetDepth = RestDepth(); depthRate = 2f;
            // Start at that depth now, so it isn't drawn at the surface for a frame before it sinks.
            float water = OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(huntPos) : 0f;
            transform.position = new Vector3(huntPos.x, water * followWaves + floatOffset + depth, huntPos.z);
            hasToken = false; droppedOrbs = false; warmth = 0f;
            firstPosition = true;
            yaw = transform.eulerAngles.y;
            if (hitCollider != null) hitCollider.enabled = false;
            if (telegraph != null) telegraph.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>Lantern Bay dolphins: ride beside the boat, one leap across your path, then away.</summary>
        public void BeginBowRider(float side, int slot)
        {
            BeginHunting(HuntStyle.BowRider, side, slot, 1);
            lightDamage = Mathf.Min(baseDamage, 0.12f);
            rideTime = 3f + slot * 1.6f;
        }

        /// <summary>A pod dolphin: porpoising passes across the lane ahead, timed to cross your path.</summary>
        public void BeginPodPass(float side, int slot, int passes) { BeginHunting(HuntStyle.PodPass, side, slot, passes); }

        /// <summary>A sea turtle that surfaces to breathe in your path.</summary>
        public void BeginSurfacer(float side, int slot, int attempts) { BeginHunting(HuntStyle.Surfacer, side, slot, attempts); }

        /// <summary>A manta that breaches out of its shadow and belly-flops onto a marked spot.</summary>
        public void BeginBreacher(float side, int attempts) { BeginHunting(HuntStyle.Breacher, side, 0, attempts); nextRoll = Time.time + 2f; }

        /// <summary>An orca that circles ahead with its pod and takes its turn to ram (or tail-slap).</summary>
        public void BeginCarousel(float side, int slot, int attempts)
        {
            BeginHunting(HuntStyle.Carousel, side, slot, attempts);
            arcAngle = side > 0f ? 40f + slot * 22f : 140f - slot * 22f;
            arcDir = side > 0f ? 1f : -1f;
            arcSpeed = 0f;
            yaw = 0f; yawRate = 0f;            // pacing the boat, facing up the lane
            swimSpeed = Tide();
            nextBreath = GameRandom.Encounter.Range(0.8f, 2.5f);
            breathClock = -1f;
        }

        /// <summary>Humpback: the bubble net is already ahead of the boat; the whale lunges up through it after 'ring' seconds.</summary>
        public void BeginBubbleNet(float ring, AttackDirector.AimMode mode = AttackDirector.AimMode.Lead)
        {
            BeginLunge(ring);
            netWarn = true;
            aimMode = mode;
            NearMissAwarded = true;
        }

        float RestDepth()
        {
            switch (hunt)
            {
                case HuntStyle.Surfacer: return -1.6f;
                case HuntStyle.Breacher: return -0.9f;
                case HuntStyle.Carousel: return StalkDepth();
                default: return -0.05f;
            }
        }

        static Vector3 BoatPosition()
        {
            return BoatController.Instance != null ? BoatController.Instance.transform.position : Vector3.zero;
        }

        static float Telegraph { get { return AttackDirector.Instance != null ? AttackDirector.Instance.TelegraphTime : 1f; } }
        static float Pressure { get { return AttackDirector.Instance != null ? Mathf.Clamp01(AttackDirector.Instance.Pressure) : 0.5f; } }
        // Pauses between attacks shrink through the voyage, and again with every attempt this creature has made.
        float Haste { get { return (AttackDirector.Instance != null ? AttackDirector.Instance.Haste : 1f) * Mathf.Pow(0.8f, attemptsMade); } }

        // Where the boat will be across the lane in 'seconds', the way this attack aims.
        float LeadX(float seconds)
        {
            AttackDirector director = AttackDirector.Instance;
            Vector3 p = director != null ? director.Aim(seconds, aimMode, this) : BoatPosition();
            return Mathf.Clamp(p.x, -PlayArea.HalfWidth + 1f, PlayArea.HalfWidth - 1f);
        }

        // Anchored spots follow the boat's course for the first 60% of the warning, then hold.
        // Also locks the moment the caution sign comes up ('signLeft' seconds before the hit): once the
        // sign shows, the spot never moves again.
        void SlideAim(float t, float secondsToImpact, float dt, float signLeft, float escape)
        {
            if (t >= 0.6f || SignUp(signLeft, escape)) { aimLocked = true; return; }
            aim.x = Mathf.MoveTowards(aim.x, LeadX(secondsToImpact), 6f * dt);
        }

        /// <summary>True once the caution sign for a hit 'secondsLeft' away is showing: aims lock then.</summary>
        static bool SignUp(float secondsLeft, float escape)
        {
            AttackDirector d = AttackDirector.Instance;
            return d != null && secondsLeft <= d.CautionWindow(escape);
        }

        static float ClampLaneX(float x, float extra = 0f)
        {
            float half = PlayArea.ObstacleHalfWidth + extra;
            return Mathf.Clamp(x, -half, half);
        }

        void SetStep(HuntStep next)
        {
            step = next;
            stepTime = 0f;
        }

        // ------------------------------------------------------------------ every frame

        void HuntTick(float dt)
        {
            stepTime += dt;
            huntTime += dt;
            float tide = Tide();
            extraDrift = new Vector3(0f, 0f, tide);   // cancels the tide; anchored moves are done explicitly
            Vector3 before = huntPos;
            steered = false;
            bool solid = false;
            float height = 0f, pitch = 0f, roll = 0f;
            Vector3 face = Vector3.zero;   // optional facing direction (boat frame); zero = the way it swims

            GameManager game = GameManager.Instance;
            bool playing = game != null && game.IsPlaying;
            bool over = game != null && (game.State == GameState.GameOver || game.State == GameState.Menu || game.State == GameState.Intro);
            if (over && step != HuntStep.Flee) StartFlee();

            if (step == HuntStep.Stunned)
            {
                huntPos += stunVelocity * dt;
                stunVelocity *= Mathf.Exp(-1.8f * dt);
                huntPos.z -= tide * 0.5f * dt;
                if (gentle) { targetDepth = -bodyLength * 0.9f - 2f; depthRate = 3f; pitch = -22f * Mathf.Clamp01(stepTime / 0.7f); }
                else TickLimp(dt, ref height);
                stunLeft -= dt;
                if (stunLeft <= 0f) RecoverFromStun();
            }
            else if (step == HuntStep.Shoved)
            {
                // Thrown back by a blast of light: it tumbles off, then gathers itself and comes again.
                huntPos += shoveVelocity * dt;
                shoveVelocity *= Mathf.Exp(-ShoveEase * dt);
                targetDepth = RestDepth(); depthRate = 3f;
                float tumble = 1f - Mathf.Clamp01(stepTime / ShoveTime);
                roll = waitSide * 70f * tumble * Mathf.Sin(stepTime * 9f);
                if (limpHeight > 0f)
                {
                    limpFall += 16f * dt;
                    limpHeight = Mathf.Max(0f, limpHeight - limpFall * dt);
                    if (limpHeight <= 0f) Splash(huntPos, 0.8f);
                    height = limpHeight;
                }
                if (stepTime >= ShoveTime && limpHeight <= 0f)
                {
                    if (attemptsLeft <= 0) StartFlee();
                    else { regroupTime = 1.6f * Haste; SetStep(hunt == HuntStyle.BowRider ? HuntStep.Position : HuntStep.Regroup); }
                }
            }
            else if (step == HuntStep.Charmed)
            {
                // Under the song: it keeps pace beside the boat, close to the surface, and harms nothing.
                charmLeft -= dt;
                Vector3 b = BoatPosition(), spot = EscortSpot(b, charmSide);
                huntPos = Vector3.MoveTowards(huntPos, Vector3.Lerp(huntPos, spot, 1f - Mathf.Exp(-3f * dt)), (tide + 18f) * dt);
                bool leaper = hunt == HuntStyle.PodPass || hunt == HuntStyle.BowRider;
                targetDepth = leaper ? -0.05f : -bodyLength * 0.06f; depthRate = 2.5f;
                if (leaper) height = Mathf.Max(0f, Mathf.Sin(huntTime * 2.4f + Seed)) * 0.7f;
                face = Vector3.forward;
                if (charmLeft <= 0f || BoatController.Instance == null) StartFlee();
            }
            else if (step == HuntStep.Flee && drowned)
            {
                // Out of attempts: it never rights itself, just goes on down.
                huntPos.z -= tide * 0.5f * dt;
                TickLimp(dt, ref height);
                targetDepth = -bodyLength * 0.9f - 4f;
                if (stepTime > 1.8f) { Despawn(); return; }
            }
            else if (step == HuntStep.Flee)
            {
                // Dive and swim off to the side the creature is on; it drops behind as it slows.
                float away = Mathf.Abs(huntPos.x) > 0.5f ? Mathf.Sign(huntPos.x) : waitSide;
                huntPos.x += away * 7f * dt;
                huntPos.z -= tide * 0.4f * dt;
                targetDepth = -bodyLength * 0.9f - 2f; depthRate = 1.6f;
                if (stepTime > 4f) { Despawn(); return; }
            }
            else
            {
                if (huntTime > MaxHuntSeconds && step != HuntStep.Strike) { StartFlee(); }
                else
                {
                    switch (hunt)
                    {
                        case HuntStyle.Carousel: TickCarousel(dt, tide, playing, ref solid, ref pitch, ref height, ref face); break;
                        case HuntStyle.PodPass: TickPodPass(dt, tide, playing, ref solid, ref pitch, ref height); break;
                        case HuntStyle.BowRider: TickBowRider(dt, tide, playing, ref solid, ref pitch, ref height); break;
                        case HuntStyle.Surfacer: TickSurfacer(dt, tide, playing, ref solid, ref pitch); break;
                        case HuntStyle.Breacher: TickBreacher(dt, tide, playing, ref solid, ref pitch, ref roll, ref height); break;
                    }
                }
            }

            // ---- place it on the sea ----
            float depthBefore = depth;
            depth = Mathf.MoveTowards(depth, targetDepth, depthRate * dt);
            float depthSpeed = (depth - depthBefore) / Mathf.Max(dt, 1e-4f);
            OceanController ocean = OceanController.Instance;
            float water = ocean != null ? ocean.GetWaterHeight(huntPos) : 0f;
            transform.position = new Vector3(huntPos.x, water * followWaves + floatOffset + depth + height, huntPos.z);

            // Facing: the given direction, or the way it really swims through the water (its movement past
            // the boat plus the tide it keeps pace with: holding station means facing forward, like the boat).
            Vector3 swim = face.sqrMagnitude > 0.01f ? face.normalized * 10f
                         : (huntPos - before) / Mathf.Max(dt, 1e-4f) + new Vector3(0f, 0f, tide);
            swim.y = 0f;
            if (!steered && swim.sqrMagnitude > 1f && step != HuntStep.Stunned && !drowned)
            {
                float want = Mathf.Atan2(swim.x, swim.z) * Mathf.Rad2Deg;
                float turnRate = step == HuntStep.Strike ? 380f : step == HuntStep.Windup ? 300f : 200f;
                yaw = Mathf.MoveTowardsAngle(yaw, want, turnRate * dt);
            }
            if (behaviour == Behaviour.OrcaHunt && step != HuntStep.Stunned && !drowned)
            {
                Vector3 through = (huntPos - before) / Mathf.Max(dt, 1e-4f) + new Vector3(0f, 0f, tide);
                OrcaBody(dt, steered ? swimSpeed : through.magnitude, depthSpeed, ref pitch, ref roll);
            }
            Quaternion pose = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-pitch, 0f, roll);
            if (IsLimp) pose = limpPose;
            else if (limpEase > 0f)
            {
                // Coming round: it rolls upright again on its way back.
                limpEase = Mathf.MoveTowards(limpEase, 0f, dt / 0.9f);
                pose = Quaternion.Slerp(pose, limpPose, Mathf.SmoothStep(0f, 1f, limpEase));
            }
            transform.rotation = pose;

            if (hitCollider != null) hitCollider.enabled = solid && playing;
            if (solid && hitCollider != null && hitCollider.enabled) TrackClosest();
            if (telegraph != null)
                telegraph.transform.SetPositionAndRotation(new Vector3(huntPos.x, water + 0.05f, huntPos.z), Quaternion.identity);
            ApplyGlow(dt);
        }

        bool TryToken(bool playing)
        {
            AttackDirector director = AttackDirector.Instance;
            if (!playing || director == null || !director.TryBeginStrike(this)) return false;
            hasToken = true;
            aimMode = director.PickAim();
            director.ReportAttackStart(this);
            return true;
        }

        // The end of one attempt: leave after a hit or the last attempt, otherwise back off and try again.
        void FinishAttempt(float backOff)
        {
            ReleaseToken();
            if (telegraph != null) telegraph.Stop();
            bool hit = HasHitBoat;
            if (AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, hit);
            if (!hit && closestEdge >= 0.15f && closestEdge < 1.8f && NearMissDetector.Instance != null)
                NearMissDetector.Instance.AwardDodge();
            attemptsLeft--;
            attemptsMade++;
            if (hit || attemptsLeft <= 0)
            {
                // Outplayed every attempt: it gives up and leaves a little light behind.
                if (!hit && attemptsLeft <= 0 && hunt != HuntStyle.BowRider && OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(huntPos, 1);
                StartFlee();
                return;
            }
            regroupTime = backOff;
            SetStep(HuntStep.Regroup);
        }

        void BeginAttempt(float duration)
        {
            SetStep(HuntStep.Windup);
            windupTime = duration;
            aimLocked = false;
            markTimer = 0f;
            closestEdge = float.MaxValue;
            ArmHit();
        }

        void StartStrike()
        {
            SetStep(HuntStep.Strike);
            strikeFrom = huntPos;
            landed = false;
            slammed = false;
            warmth = 1f;
        }

        // ------------------------------------------------------------------ orcas: carousel, ram, tail slap

        Vector3 ArcSpot(Vector3 b)
        {
            float a = arcAngle * Mathf.Deg2Rad;
            float cx = Mathf.Clamp(b.x, -8f, 8f);
            float x = ClampLaneX(cx + Mathf.Cos(a) * 13f, 3f);
            return new Vector3(x, 0f, b.z + 4f + Mathf.Sin(a) * 9f);
        }

        void TickCarousel(float dt, float tide, bool playing, ref bool solid, ref float pitch, ref float height, ref Vector3 face)
        {
            Vector3 b = BoatPosition();
            steered = true;
            switch (step)
            {
                case HuntStep.Enter:
                {
                    Vector3 spot = ArcSpot(b);
                    SwimToward(spot, 16f + tide * 0.4f, tide, dt);
                    Breathe(dt);
                    if ((huntPos - spot).sqrMagnitude < 4f || stepTime > 2.5f) SetStep(HuntStep.Position);
                    break;
                }
                case HuntStep.Position:
                {
                    // Circling ahead of the boat, fins showing: the carousel. The spot on the
                    // circle eases to a stop and back at each end, so the orca swings round in an arc.
                    if (arcAngle > 150f) arcDir = -1f;
                    if (arcAngle < 30f) arcDir = 1f;
                    arcSpeed = Mathf.MoveTowards(arcSpeed, arcDir * 38f, 45f * dt);
                    arcAngle = Mathf.Clamp(arcAngle + arcSpeed * dt, 15f, 165f);
                    SwimToward(ArcSpot(b), 18f, tide, dt);
                    Breathe(dt);
                    float wait = (firstPosition ? 0.6f + podSlot * 0.45f : 0.45f) * Haste;
                    // (It finishes a breath before it turns in.)
                    if (stepTime > wait && breathClock < 0f && TryToken(playing))
                    {
                        firstPosition = false;
                        tailSlap = DebugForceTailSlap || (AttackDirector.Instance != null && AttackDirector.Instance.Pressure >= 0.6f && GameRandom.Encounter.Value < 0.35f);
                        if (tailSlap)
                        {
                            // The slap spot: ahead, where the boat is heading, carried toward it by the tide.
                            // A longer warning when the spot is far, so it can really swim there.
                            float warn = Telegraph * 0.85f + 0.1f;
                            aim = new Vector3(LeadX(warn), 0f, b.z + 1.5f + tide * warn);
                            Vector3 reach = aim - huntPos; reach.y = 0f;
                            float need = reach.magnitude / (SlapSwim * SlapTravel);
                            if (need > warn)
                            {
                                warn = Mathf.Min(need, 2.4f);
                                aim = new Vector3(LeadX(warn), 0f, b.z + 1.5f + tide * warn);
                            }
                            slapFrom = huntPos;
                            BeginAttempt(warn);
                        }
                        else
                        {
                            BeginAttempt(Telegraph * 0.55f);
                            Splash(huntPos, 0.8f);   // the turn: a splash
                            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.OrcaCall, huntPos, 0.7f);
                        }
                    }
                    break;
                }
                case HuntStep.Windup:
                {
                    float t = Mathf.Clamp01(stepTime / Mathf.Max(0.05f, windupTime));
                    warmth = t;
                    if (!tailSlap)
                    {
                        // Ram: turn in, back breaking the surface; the aim locks two thirds of the way in.
                        if (!aimLocked)
                        {
                            // Where a charge at full speed from here actually meets the boat.
                            AttackDirector director = AttackDirector.Instance;
                            aim = director != null ? director.Intercept(huntPos, RamSpeed(), windupTime - stepTime, aimMode, this) : b;
                            if (t >= 0.8f || SignUp(windupTime - stepTime + StrikeLead(), RamEscapeAlong(aim - huntPos))) aimLocked = true;
                        }
                        targetDepth = -bodyLength * 0.05f; depthRate = 1.5f;
                        // It starts the turn while still pacing the boat: half of the way round by the
                        // end of the warning, easing off a little speed to gather itself.
                        float strikeYaw = YawOf(RamWater(aim - huntPos, tide));
                        SteerSwim(SwimVector(Mathf.LerpAngle(0f, strikeYaw, 0.85f * t), tide * 0.92f), dt, 150f);
                        SwimForward(tide, dt);
                        Mark(t, aim, 2f, true);
                    }
                    else
                    {
                        // Tail slap: it sinks a little and swims under to the spot (fin slicing the
                        // surface, body facing the way it goes), then tips forward into a headstand
                        // with the tail raised. It travels the whole way: no jump to the spot.
                        aim.z -= tide * dt;
                        SlideAim(t, windupTime - stepTime + 0.25f, dt, windupTime - stepTime + 0.25f, SlapRadius + 0.2f);
                        steered = false;   // face the way it really swims through the water
                        float u = Mathf.Clamp01(t / SlapTravel);
                        huntPos = Vector3.Lerp(slapFrom, aim, u * u * (3f - 2f * u));
                        huntPos.y = 0f;
                        float w = Mathf.Clamp01((t - SlapTravel) / (1f - SlapTravel));
                        w = w * w * (3f - 2f * w);
                        pitch = -70f * w;
                        targetDepth = Mathf.Lerp(-bodyLength * 0.3f, -bodyLength * 0.47f + 1.4f, w); depthRate = 6f;
                        Mark(t, aim, SlapRadius, false);
                    }
                    if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, t, windupTime - stepTime + StrikeLead(), tailSlap ? SlapRadius + 0.2f : RamEscapeAlong(aim - huntPos));
                    if (stepTime >= windupTime)
                    {
                        StartStrike();
                        if (!tailSlap)
                        {
                            Vector3 d = aim - huntPos; d.y = 0f;
                            strikeDir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back;
                            strikeSpeed = RamSpeed();
                            strikeLength = d.magnitude + 12f;
                            targetDepth = -bodyLength * 0.015f; depthRate = 3f;
                            Splash(huntPos, 1f);
                        }
                    }
                    break;
                }
                case HuntStep.Strike:
                    if (!tailSlap)
                    {
                        // The ram is committed to its line; the body swings onto the line it is
                        // really swimming through the water (its speed plus the tide it keeps pace with).
                        huntPos += strikeDir * strikeSpeed * dt;
                        solid = true;
                        float run = RamRun(b, strikeDir);
                        if (run > 0f && AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, 1f, run / strikeSpeed, RamEscapeAlong(strikeDir));
                        SteerSwim(RamWater(strikeDir, tide), dt, 420f, 1600f, true);
                        swimSpeed = RamWater(strikeDir, tide).magnitude;
                        if ((huntPos - strikeFrom).magnitude >= strikeLength) FinishAttempt(GameRandom.Encounter.Range(1.1f, 1.7f) * Haste);
                    }
                    else
                    {
                        aim.z -= tide * dt;
                        huntPos = aim;
                        float s = Mathf.Clamp01(stepTime / 0.25f);
                        // The tail comes down hard, then the body settles level as it slides back under.
                        pitch = s < 1f ? Mathf.Lerp(-70f, -10f, s) : Mathf.Lerp(-10f, 0f, Mathf.Clamp01((stepTime - 0.25f) / 0.45f));
                        if (!slammed && AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, 1f, 0.25f - stepTime, SlapRadius + 0.2f);
                        targetDepth = -bodyLength * 0.2f; depthRate = 8f;
                        if (!slammed && s >= 1f)
                        {
                            slammed = true;
                            Splash(aim, 2f);
                            if (OceanController.Instance != null) OceanController.Instance.AddRipple(aim, SlapRadius * 1.3f, 3.5f, 0.8f);
                            SlapHit(aim, SlapRadius);
                        }
                        if (stepTime > 0.7f) FinishAttempt(GameRandom.Encounter.Range(1.1f, 1.7f) * Haste);
                    }
                    break;
                case HuntStep.Regroup:
                {
                    // Back to the circle, a little deeper while it gets round.
                    SwimToward(ArcSpot(b), 20f, tide, dt);
                    targetDepth = -bodyLength * 0.4f; depthRate = 2f;
                    if (breathClock < 0f) nextBreath -= dt;
                    if (stepTime >= regroupTime) SetStep(HuntStep.Position);
                    break;
                }
            }
        }

        float RamSpeed() { return 18f + 8f * Pressure; }

        // Seconds from the end of the orca's windup to the hit: the ram's run to the spot, or the slap coming down.
        float StrikeLead()
        {
            if (tailSlap) return 0.25f;
            Vector3 d = aim - huntPos; d.y = 0f;
            return RamRun(BoatPosition(), d) / RamSpeed();
        }

        // How far the ram's head still has to swim before the body reaches the boat: to the point on
        // its line nearest the boat, less half the body (the head arrives first).
        float RamRun(Vector3 boat, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return 0f;
            Vector3 toBoat = boat - huntPos; toBoat.y = 0f;
            return Mathf.Max(0f, Vector3.Dot(toBoat, dir.normalized) - bodyLength * 0.5f);
        }

        // Sideways distance to get off a ram's line: the body's half-width plus the boat's, more when the
        // line comes in at a slant (a ram straight across the lane is left by speeding up or easing off).
        static float RamEscapeAlong(Vector3 dir)
        {
            dir.y = 0f;
            float along = dir.sqrMagnitude > 0.0001f ? Mathf.Abs(dir.normalized.z) : 1f;
            return Mathf.Min(4.5f, RamEscape / Mathf.Max(0.45f, along));
        }

        // ------------------------------------------------------------------ orca swimming
        //
        // Everything here happens in the water's frame. The sea flows past the boat at
        // the tide speed, so an orca "keeping pace" is really swimming forward at the
        // tide speed. Its body always points along its velocity through the water (no
        // sliding sideways), it turns with a limited turn rate (tighter when slow, about
        // half a body length of radius), speeds up and slows down at realistic rates,
        // and it banks into its turns. Killer whales beat their flukes up and down at a
        // frequency that scales with speed (about 1.4 x speed / body length, Fish 1998
        // and Rohr & Fish 2004), and travelling orcas roll up to breathe: head and
        // blowhole first, then the back arches and the dorsal fin follows it down.

        static Vector3 SwimVector(float yawDegrees, float speed)
        {
            return Quaternion.Euler(0f, yawDegrees, 0f) * Vector3.forward * speed;
        }

        static float YawOf(Vector3 v) { return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }

        // Water velocity of a ram along 'dir' (boat frame) at ram speed.
        Vector3 RamWater(Vector3 dir, float tide)
        {
            dir.y = 0f;
            Vector3 d = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
            return d * RamSpeed() + new Vector3(0f, 0f, tide);
        }

        // Turn and speed up/slow down toward a wanted velocity through the water.
        // (A ram is a burst: it may snap round much harder than normal swimming.)
        void SteerSwim(Vector3 wantWater, float dt, float maxTurn, float turnAccel = 420f, bool burst = false)
        {
            wantWater.y = 0f;
            float wantSpeed = wantWater.magnitude;
            if (wantSpeed > 0.5f)
            {
                float error = Mathf.DeltaAngle(yaw, YawOf(wantWater));
                float radius = Mathf.Max(1.5f, bodyLength * 0.5f);
                float cap = burst ? maxTurn : Mathf.Min(maxTurn, Mathf.Max(swimSpeed, 2f) / radius * Mathf.Rad2Deg);
                float wantRate = Mathf.Clamp(error * (burst ? 8f : 3f), -cap, cap);
                yawRate = Mathf.MoveTowards(yawRate, wantRate, turnAccel * dt);
                yaw += yawRate * dt;
            }
            else yawRate = Mathf.MoveTowards(yawRate, 0f, turnAccel * dt);
            swimSpeed = Mathf.MoveTowards(swimSpeed, wantSpeed, (wantSpeed > swimSpeed ? 7f : 5f) * dt);
        }

        // Move along the heading at the swim speed (minus the tide, to get the boat's frame).
        void SwimForward(float tide, float dt)
        {
            huntPos += (SwimVector(yaw, swimSpeed) - new Vector3(0f, 0f, tide)) * dt;
            huntPos.y = 0f;
        }

        // Arrive at a spot (boat frame), closing at up to 'maxClose' m/s.
        void SwimToward(Vector3 target, float maxClose, float tide, float dt)
        {
            Vector3 d = target - huntPos; d.y = 0f;
            float dist = d.magnitude;
            Vector3 close = dist > 0.05f ? d / dist * Mathf.Min(maxClose, dist * 1.5f) : Vector3.zero;
            Vector3 water = close + new Vector3(0f, 0f, tide);
            // Dropping back means swimming slower, never turning round against the current.
            if (tide > 4f) water.z = Mathf.Max(water.z, tide * 0.35f);
            SteerSwim(water, dt, 110f);
            SwimForward(tide, dt);
        }

        // A breath every few seconds while circling: it rolls up and back down.
        void Breathe(float dt)
        {
            if (breathClock < 0f)
            {
                targetDepth = StalkDepth(); depthRate = 1.5f;
                nextBreath -= dt;
                if (nextBreath <= 0f) breathClock = 0f;
                return;
            }
            float before = breathClock;
            breathClock += dt;
            if (breathClock < 0.7f) { targetDepth = -bodyLength * 0.025f; depthRate = 1.8f; }
            else { targetDepth = StalkDepth() - 0.35f; depthRate = 1.1f; }
            if (before < 0.6f && breathClock >= 0.6f)
            {
                // The blow: a burst of spray and the breath.
                Vector3 head = huntPos + SwimVector(yaw, bodyLength * 0.3f);
                float water = OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(head) : 0f;
                if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, new Vector3(head.x, water + 0.4f, head.z));
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Breath, head, 0.8f);
            }
            if (breathClock > 2f)
            {
                breathClock = -1f;
                nextBreath = GameRandom.Encounter.Range(4.5f, 8f);
            }
        }

        // Bank, pitch with the dive or climb, a small heave with each fluke beat, and the
        // fluke beat itself (driven through the shader's animation clock).
        void OrcaBody(float dt, float waterSpeed, float depthSpeed, ref float pitch, ref float roll)
        {
            if (!steered) yawRate = Mathf.MoveTowards(yawRate, 0f, 300f * dt);
            roll -= Mathf.Clamp(yawRate * 0.2f, -30f, 30f);   // banks into the turn (negative z = right side down)
            float climb = Mathf.Atan2(depthSpeed, Mathf.Max(waterSpeed, 2f)) * Mathf.Rad2Deg * 1.4f;
            pitch += Mathf.Clamp(climb, -28f, 28f);

            float length = Mathf.Max(1f, bodyLength);
            // Gathering itself for a charge, the beat quickens and the body flexes harder; flat out it thrashes.
            float drive = step == HuntStep.Strike ? 1f : step == HuntStep.Windup ? warmth * warmth : 0f;
            driveSmooth = Mathf.MoveTowards(driveSmooth, drive, (drive > driveSmooth ? 6f : 2.5f) * dt);
            float beatsPerSecond = Mathf.Clamp(0.8f * waterSpeed / length, 0.4f, 1.7f) * (1f + 0.45f * driveSmooth);
            strokePhase = Mathf.Repeat(strokePhase + beatsPerSecond * 2f * Mathf.PI * dt, 2f * Mathf.PI * 1000f);
            pitch += Mathf.Sin(strokePhase) * (2.6f + 3.2f * driveSmooth);   // the body pitches against each beat

            if (materialInstance == null) return;
            if (strokeShaderSpeed < 0f) strokeShaderSpeed = Mathf.Max(0.1f, materialInstance.GetFloat("_SwimSpeed"));
            // The shader's body wave runs at (time + _AnimTime) * _SwimSpeed: set the offset so its phase is ours.
            materialInstance.SetFloat("_AnimTime", strokePhase / strokeShaderSpeed - Time.timeSinceLevelLoad);
            if (strokeShaderAmount < 0f) strokeShaderAmount = materialInstance.GetFloat("_SwimAmount");
            materialInstance.SetFloat("_SwimAmount", strokeShaderAmount * 2.3f * Mathf.Clamp(0.6f + 0.6f * waterSpeed / length, 0.65f, 1.25f) * (1f + 0.45f * driveSmooth));
        }

        // Hits whatever is inside a ring (tail slaps): no collider needed, the ring is the warning.
        void SlapHit(Vector3 centre, float radius)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 d = boat.transform.position - centre; d.y = 0f;
            float edge = d.magnitude - radius;
            closestEdge = Mathf.Min(closestEdge, Mathf.Max(0f, edge));
            if (edge <= 0f && !boat.IsInvulnerable && !HasHitBoat) { ArmHit(); boat.TakeHit(this); }
        }

        // ------------------------------------------------------------------ dolphins: porpoising passes

        const float PorpoiseLeap = 0.9f;

        void StartPass(Vector3 b, float tide)
        {
            float dir = huntPos.x >= b.x ? -1f : 1f;
            passSpeed = 8f + 1.5f * Pressure;
            // Fooled by a paper double: the line crosses well ahead, where the double has sailed to.
            AttackDirector.Decoy decoy = AttackDirector.DecoyFor(this);
            passAhead = decoy != null ? 9f : 0.5f;
            if (decoy != null) decoy.ahead = passAhead;
            strikeDir = new Vector3(dir, 0f, 0f);
            // Swim against the tide just enough to cross the boat's path as the sea brings the line to it.
            float secondsToBoat = Mathf.Abs(huntPos.x - b.x) / passSpeed;
            float close = huntPos.z - (b.z + passAhead);
            float approach = close / Mathf.Max(0.5f, secondsToBoat);
            passHold = Mathf.Clamp01(1f - approach / Mathf.Max(1f, tide));
            nextLeap = Time.time + podSlot * 0.22f;
            leapStartTime = -100f;
            StartStrike();
            ArmHit();
            closestEdge = float.MaxValue;
            if (podSlot == 0 && AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.DolphinCall, huntPos);
        }

        void TickPodPass(float dt, float tide, bool playing, ref bool solid, ref float pitch, ref float height)
        {
            Vector3 b = BoatPosition();
            switch (step)
            {
                case HuntStep.Enter:
                case HuntStep.Position:
                    if (playing) StartPass(b, tide);
                    break;
                case HuntStep.Strike:
                {
                    // Keep the timing right as the boat speeds up or slows down: until the pod is
                    // close, it adjusts its pace so the line still crosses the boat's path.
                    float ahead = (b.x - huntPos.x) * strikeDir.x;
                    if (ahead > 6f)
                    {
                        float secondsToBoat = ahead / passSpeed;
                        float close = huntPos.z - (b.z + passAhead);
                        float wantHold = Mathf.Clamp01(1f - close / Mathf.Max(0.5f, secondsToBoat) / Mathf.Max(1f, tide));
                        passHold = Mathf.MoveTowards(passHold, wantHold, dt * 0.8f);
                    }
                    huntPos.x += strikeDir.x * passSpeed * dt;
                    huntPos.z -= tide * (1f - passHold) * dt;
                    // Porpoising: a long leap, a short stretch at the surface, again.
                    float lt = (Time.time - leapStartTime) / PorpoiseLeap;
                    if (lt > 1f && Time.time >= nextLeap)
                    {
                        leapStartTime = Time.time;
                        lt = 0f;
                        nextLeap = Time.time + PorpoiseLeap + GameRandom.Encounter.Range(0.3f, 0.45f);
                        Splash(huntPos, 0.6f, false);   // leaving the water: seen, not heard (the landing is)
                    }
                    if (lt >= 0f && lt <= 1f)
                    {
                        height = 1.8f * 4f * lt * (1f - lt);
                        pitch = Mathf.Lerp(35f, -35f, lt);
                        if (lt > 0.9f && !landed) { landed = true; }
                    }
                    else if (landed) { landed = false; Splash(huntPos, 0.7f); }
                    targetDepth = -0.05f; depthRate = 4f;
                    solid = height < safeHeight;
                    // Mark where this leap comes down (between leaps: where the next one will), the next danger spot.
                    Vector3 vel = new Vector3(strikeDir.x * passSpeed, 0f, -tide * (1f - passHold));
                    float toLanding = lt >= 0f && lt <= 1f ? (1f - lt) * PorpoiseLeap : Mathf.Max(0f, nextLeap - Time.time) + PorpoiseLeap;
                    Vector3 landing = huntPos + vel * toLanding;
                    markTimer -= dt;
                    if (markTimer <= 0f && OceanController.Instance != null)
                    {
                        markTimer = 0.15f;
                        OceanController.Instance.AddRipple(new Vector3(landing.x, OceanController.Instance.GetWaterHeight(landing), landing.z), 1.6f, 2.2f, 0.4f);
                    }
                    if (AttackDirector.Instance != null && Mathf.Abs(landing.z - b.z) < 12f) AttackDirector.Instance.Warn(landing, 0.7f, toLanding, PodEscape);
                    // Out the far side of the lane: the pass is over.
                    float edge = PlayArea.ObstacleHalfWidth + 7f;
                    if (strikeDir.x * huntPos.x > edge || huntPos.z < b.z - 6f) FinishAttempt(1.2f * Haste);
                    break;
                }
                case HuntStep.Regroup:
                {
                    // Under the surface, out of the lane, swim on ahead for the next pass.
                    targetDepth = -2.5f; depthRate = 2f;
                    float side = huntPos.x >= 0f ? 1f : -1f;
                    Vector3 spot = new Vector3(side * (PlayArea.ObstacleHalfWidth + 8f + podSlot * 1.8f), 0f, b.z + 26f + podSlot * 4f);
                    huntPos = Vector3.MoveTowards(huntPos, spot, (tide + 10f) * dt);
                    if (stepTime >= regroupTime && (huntPos - spot).sqrMagnitude < 4f && playing) StartPass(b, tide);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ bow riders (Lantern Bay)

        void TickBowRider(float dt, float tide, bool playing, ref bool solid, ref float pitch, ref float height)
        {
            Vector3 b = BoatPosition();
            Vector3 ride = new Vector3(ClampLaneX(b.x + waitSide * (6.5f + podSlot * 2f), 2f), 0f, b.z + 2f + podSlot * 3f + Mathf.Sin(huntTime * 0.6f + Seed) * 1.2f);
            switch (step)
            {
                case HuntStep.Enter:
                    huntPos = Vector3.MoveTowards(huntPos, ride, (tide * 0.6f + 8f) * dt);
                    if ((huntPos - ride).sqrMagnitude < 3f || stepTime > 4f) SetStep(HuntStep.Position);
                    break;
                case HuntStep.Position:
                    // Riding the bow wave: playful little hops, never solid.
                    huntPos = Vector3.Lerp(huntPos, ride, 1f - Mathf.Exp(-2.5f * dt));
                    height = Mathf.Max(0f, Mathf.Sin(huntTime * 2.4f + Seed)) * 0.5f;
                    if (stepTime > rideTime && TryToken(playing))
                    {
                        BeginAttempt(Telegraph * 1.3f);
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.DolphinCall, huntPos, 0.6f);
                    }
                    break;
                case HuntStep.Windup:
                {
                    float t = Mathf.Clamp01(stepTime / windupTime);
                    warmth = t;
                    huntPos = Vector3.Lerp(huntPos, ride, 1f - Mathf.Exp(-2.5f * dt));
                    if (!aimLocked)
                    {
                        aim = new Vector3(LeadX(windupTime - stepTime + 1.1f), 0f, b.z + 1f + tide * 1.1f);
                        if (t >= 0.6f || SignUp(windupTime - stepTime + BowLand, BowEscape)) aimLocked = true;
                    }
                    else aim.z = b.z + 1f + tide * 1.1f;   // stays a leap ahead until it jumps
                    Mark(t, aim, 1.6f, false);
                    if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, t, windupTime - stepTime + BowLand, BowEscape);
                    if (stepTime >= windupTime) StartStrike();
                    break;
                }
                case HuntStep.Strike:
                {
                    // The leap: from beside the boat to the marked spot, which the tide brings to the boat.
                    aim.z -= tide * dt;
                    float lt = stepTime / 1.1f;
                    if (stepTime < BowLand && AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, 1f, BowLand - stepTime, BowEscape);
                    if (lt <= 1f)
                    {
                        huntPos = Vector3.Lerp(strikeFrom, aim, lt);
                        height = 2.2f * 4f * lt * (1f - lt);
                        pitch = Mathf.Lerp(35f, -35f, lt);
                        solid = lt > 0.75f && height < safeHeight + 0.4f;
                    }
                    else
                    {
                        if (!landed) { landed = true; Splash(aim, 0.9f); }
                        huntPos = aim;
                        solid = stepTime < 1.35f;
                        if (stepTime > 1.45f) FinishAttempt(0f);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ turtles: ambush from below

        // How long it shadows the boat before committing, and how long the locked spot boils before it comes up.
        float TurtleChase { get { return Mathf.Lerp(1.5f, 0.8f, Pressure); } }
        float TurtleLock { get { return Telegraph * 0.75f + 0.25f; } }
        const float TurtleReach = 1.7f;

        void TickSurfacer(float dt, float tide, bool playing, ref bool solid, ref float pitch)
        {
            Vector3 b = BoatPosition();
            // Waiting its turn: submerged, off to one side and a little ahead (a dark shape, harmless).
            Vector3 hold = new Vector3(ClampLaneX(b.x + waitSide * (7f + podSlot * 3f)), 0f, b.z + 8f + podSlot * 3f);
            switch (step)
            {
                case HuntStep.Enter:
                case HuntStep.Regroup:
                    targetDepth = -1.6f; depthRate = 2f;
                    huntPos = Vector3.MoveTowards(huntPos, hold, (tide + 10f) * dt);
                    if ((huntPos - hold).sqrMagnitude < 6f && stepTime >= (step == HuntStep.Regroup ? regroupTime : 0.3f)) SetStep(HuntStep.Position);
                    break;
                case HuntStep.Position:
                    huntPos = Vector3.Lerp(huntPos, hold, 1f - Mathf.Exp(-3f * dt));
                    targetDepth = -1.6f;
                    if (stepTime > (0.4f + podSlot * 0.3f) * Haste && TryToken(playing))
                    {
                        BeginAttempt(TurtleChase + TurtleLock);
                        aim = huntPos;
                        if (telegraph != null) telegraph.Play(true);
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BubbleNet, huntPos, 0.4f);
                    }
                    break;
                case HuntStep.Windup:
                {
                    // It swims in under the bow and shadows the boat (a dark shape, bubbles), then picks its
                    // spot: the bubbles boil there and it comes straight up. Commit to a move once they boil.
                    float t = Mathf.Clamp01(stepTime / windupTime);
                    warmth = t;
                    if (stepTime < TurtleChase && !SignUp(windupTime - stepTime + 0.1f, TurtleReach + 0.2f))
                    {
                        float left = windupTime - stepTime;
                        Vector3 want = new Vector3(LeadX(left), 0f, b.z + 1.4f);
                        huntPos = Vector3.MoveTowards(huntPos, want, (9f + 5f * Pressure + tide * 0.3f) * dt);
                        aim = huntPos;
                        targetDepth = -1.2f; depthRate = 2f;
                        Mark(t * 0.6f, aim, 1.4f, false);
                    }
                    else
                    {
                        if (!aimLocked) { aimLocked = true; Splash(aim, 0.4f); }
                        huntPos = Vector3.MoveTowards(huntPos, aim, 12f * dt);
                        targetDepth = -0.9f; depthRate = 2f;
                        Mark(t, aim, TurtleReach + 0.4f, false);
                    }
                    if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, t, windupTime - stepTime + 0.1f, TurtleReach + 0.2f);
                    if (stepTime >= windupTime)
                    {
                        StartStrike();
                        huntPos = aim;
                        targetDepth = 0.15f; depthRate = 9f;
                        Splash(aim, 1f);
                        if (OceanController.Instance != null) OceanController.Instance.AddRipple(aim, TurtleReach * 1.4f, 3f, 0.6f);
                        if (telegraph != null) telegraph.Stop();
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Breath, aim);
                    }
                    break;
                }
                case HuntStep.Strike:
                    // Up it comes, shell first, and snaps at whatever is above it; then a breath and down again.
                    huntPos = aim;
                    pitch = Mathf.Lerp(-35f, -6f, Mathf.Clamp01(stepTime / 0.4f)) + Mathf.Sin(stepTime * 1.7f + Seed) * 4f;
                    if (stepTime < 0.45f && depth > -0.8f) SlapHit(aim, TurtleReach);
                    if (stepTime > 0.95f) { targetDepth = -1.6f; depthRate = 3f; FinishAttempt(GameRandom.Encounter.Range(0.6f, 1f) * Haste); }
                    break;
            }
        }

        // ------------------------------------------------------------------ mantas: breach and belly-flop

        float BreachWarn { get { return Telegraph * 1.2f + 0.15f; } }
        const float BreachLeap = 1.3f;

        void TickBreacher(float dt, float tide, bool playing, ref bool solid, ref float pitch, ref float roll, ref float height)
        {
            Vector3 b = BoatPosition();
            Vector3 hold = new Vector3(ClampLaneX(b.x + waitSide * 9f), 0f, b.z + 1f + tide * (BreachWarn + BreachLeap * 0.8f) + Mathf.Sin(huntTime * 0.4f + Seed) * 2f);
            // Now and then a lazy barrel roll while it glides (mantas roll as they feed).
            float rt = (Time.time - rollStart) / 2f;
            if (rt >= 0f && rt <= 1f) roll = Mathf.SmoothStep(0f, 360f, rt) * waitSide;
            switch (step)
            {
                case HuntStep.Enter:
                case HuntStep.Regroup:
                    targetDepth = -0.9f; depthRate = 1.5f;
                    huntPos = Vector3.MoveTowards(huntPos, hold, (tide + 8f) * dt);
                    if ((huntPos - hold).sqrMagnitude < 4f && stepTime >= (step == HuntStep.Regroup ? regroupTime : 0.5f)) SetStep(HuntStep.Position);
                    break;
                case HuntStep.Position:
                    huntPos = Vector3.Lerp(huntPos, hold, 1f - Mathf.Exp(-2f * dt));
                    targetDepth = -0.9f;
                    if (Time.time > nextRoll) { rollStart = Time.time; nextRoll = Time.time + GameRandom.Encounter.Range(4f, 7f); }
                    if (stepTime > 0.7f * Haste && TryToken(playing))
                    {
                        BeginAttempt(BreachWarn);
                        aim = new Vector3(LeadX(BreachWarn + BreachLeap), 0f, huntPos.z);
                    }
                    break;
                case HuntStep.Windup:
                {
                    // The shadow slides into your path and holds there as the sea brings it in.
                    float t = Mathf.Clamp01(stepTime / windupTime);
                    warmth = t;
                    aim.z -= tide * dt;
                    SlideAim(t, windupTime - stepTime + BreachLeap, dt, windupTime - stepTime + BreachLeap * 0.75f, BreachEscape);
                    huntPos.x = Mathf.MoveTowards(huntPos.x, aim.x, 8f * dt);
                    huntPos.z = aim.z;
                    targetDepth = -0.35f; depthRate = 1.5f;
                    Mark(t, aim, 3.4f, false);
                    if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, t, windupTime - stepTime + BreachLeap * 0.75f, BreachEscape);
                    if (stepTime >= windupTime) { StartStrike(); huntPos.x = aim.x; Splash(huntPos, 0.9f); }
                    break;
                }
                case HuntStep.Strike:
                {
                    // Breach: straight up out of the shadow, a twist, and a belly-flop on the same spot.
                    aim.z -= tide * dt;
                    huntPos = aim;
                    float lt = stepTime / BreachLeap;
                    if (lt < 0.75f && AttackDirector.Instance != null) AttackDirector.Instance.Warn(aim, 1f, BreachLeap * 0.75f - stepTime, BreachEscape);
                    if (lt <= 1f)
                    {
                        height = 4f * 4f * lt * (1f - lt);
                        pitch = Mathf.Lerp(50f, -50f, lt);
                        roll = Mathf.Sin(lt * Mathf.PI) * 30f * waitSide;
                        solid = lt > 0.75f && height < safeHeight + 0.6f;
                    }
                    else
                    {
                        if (!landed) { landed = true; Splash(aim, 2f); if (OceanController.Instance != null) OceanController.Instance.AddRipple(aim, 4f, 3f, 0.8f); }
                        solid = stepTime < BreachLeap + 0.3f;
                        targetDepth = -0.9f;
                        if (stepTime > BreachLeap + 0.4f) FinishAttempt(1f * Haste);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ warnings

        // Pulsing rings on the water at 'p' (and, for a charge, along the path to it).
        void Mark(float t, Vector3 p, float radius, bool line)
        {
            markTimer -= Time.deltaTime;
            if (markTimer > 0f) return;
            markTimer = t > 0.65f ? 0.1f : 0.16f;
            OceanController ocean = OceanController.Instance;
            if (ocean == null) return;
            float strength = 1.2f + 2.3f * t;
            ocean.AddRipple(new Vector3(p.x, ocean.GetWaterHeight(p), p.z), radius * (0.7f + 0.5f * t), strength, 0.35f);
            if (line)
            {
                Vector3 mid = Vector3.Lerp(huntPos, p, 0.5f);
                ocean.AddRipple(new Vector3(mid.x, ocean.GetWaterHeight(mid), mid.z), radius * 0.8f, strength * 0.7f, 0.3f);
            }
        }

        void TrackClosest()
        {
            Vector3 b = BoatPosition();
            Vector3 c = hitCollider.ClosestPoint(b);
            Vector2 d = new Vector2(c.x - b.x, c.z - b.z);
            closestEdge = Mathf.Min(closestEdge, d.magnitude);
        }

        void ReleaseToken()
        {
            if (hasToken && AttackDirector.Instance != null) AttackDirector.Instance.EndStrike(this);
            hasToken = false;
        }

        /// <summary>Thrown back about 'metres' by a blast of light: the attack is broken off, the attempt is kept.</summary>
        public override void Shove(Vector3 from, float metres)
        {
            if (!isActiveAndEnabled || stunImmune) return;
            if (hunt == HuntStyle.None && !IsThreatening) { Vector3 d = transform.position - from; d.y = 0f; Slide(d, metres); return; }
            if (hunt != HuntStyle.None && (step == HuntStep.Flee || step == HuntStep.Stunned || step == HuntStep.Charmed)) return;
            OceanController sea = OceanController.Instance;
            float level = transform.position.y - (sea != null ? sea.GetWaterHeight(transform.position) : 0f) * followWaves - floatOffset;
            if (hunt == HuntStyle.None)
            {
                // A lunging humpback has one lunge: thrown off it, it leaves.
                BeginHunting(HuntStyle.Breacher, transform.position.x >= 0f ? 1f : -1f, 0, 1);
                attemptsLeft = 0;
                netWarn = false;
            }
            depth = targetDepth = Mathf.Min(level, 0f);
            limpHeight = Mathf.Max(level, 0f);
            limpFall = -1.5f;
            breathClock = -1f;
            BreakOff();
            Vector3 away = huntPos - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = new Vector3(waitSide, 0f, 0f);
            shoveVelocity = away.normalized * metres * ShoveEase;
            SetStep(HuntStep.Shoved);
            Splash(huntPos, 0.8f);
        }

        // Stops whatever attack it was making, with nothing learned from it.
        void BreakOff()
        {
            ReleaseToken();
            if (telegraph != null) telegraph.Stop();
            if (AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, true);
            warmth = 0f;
            if (hitCollider != null) hitCollider.enabled = false;
        }

        public override bool Charmable { get { return hunt != HuntStyle.None && !stunImmune && IsHostile && step != HuntStep.Shoved; } }
        public override bool IsCharmed { get { return hunt != HuntStyle.None && step == HuntStep.Charmed; } }

        public override void Charm(float seconds, float side)
        {
            if (!Charmable) return;
            BreakOff();
            charmLeft = seconds;
            charmSide = side;
            waitSide = side;      // (and leaves on that side)
            attemptsLeft = 0;
            breathClock = -1f;
            depth = targetDepth = Mathf.Min(depth, 0f);
            SetStep(HuntStep.Charmed);
            Splash(huntPos, 0.5f);
        }

        public override void EndCharm() { if (IsCharmed) StartFlee(); }

        public override void SendAway(Vector3 from)
        {
            attemptsLeft = 0;
            stunWaryUntil = 0f;
            gentle = stunImmune;  // a calmed boss dives and leaves, it doesn't drown
            stunImmune = false;
            if (!IsStunned) Stun(1.5f, from);   // already stunned: it leaves when the stun ends
        }

        public override void Scare(Vector3 from)
        {
            if (!isActiveAndEnabled || !Stunnable) return;
            if (hunt == HuntStyle.None) { Shove(from, 6f); return; }   // (a lunging humpback: thrown off its one lunge)
            BreakOff();
            attemptsLeft = 0;
            StartFlee();
        }

        // A stun costs the creature the attempt it was on; with attempts left it shakes it off and
        // comes back for another, so light buys time but dodging is what ends a hunt.
        void RecoverFromStun()
        {
            attemptsLeft--;
            attemptsMade++;
            stunWaryUntil = Time.time + StunWarySeconds;
            if (attemptsLeft <= 0 || hunt == HuntStyle.BowRider || huntTime > MaxHuntSeconds * 0.75f) { StartFlee(); return; }
            regroupTime = Mathf.Max(0.2f, 1.6f * Haste - limpExtra);   // the time it took to sink comes off the wait
            SetStep(HuntStep.Regroup);
        }

        /// <summary>Limp in the water: stunned, or sinking for good.</summary>
        bool IsLimp { get { return hunt != HuntStyle.None && !gentle && (step == HuntStep.Stunned || drowned); } }
        /// <summary>0 while it floats on the surface, to 1 when it has gone under.</summary>
        float LimpSink { get { return Mathf.Clamp01((limpAge / Mathf.Max(0.1f, limpTime) - 0.3f) / 0.7f); } }

        // Knocked senseless: it drops out of the air, rolls over at the surface, then its tail goes down
        // and it slides under in a trail of bubbles, head last.
        void TickLimp(float dt, ref float height)
        {
            limpAge += dt;
            float u = LimpSink;
            if (limpHeight > 0f)
            {
                limpFall += 16f * dt;
                limpHeight -= limpFall * dt;
                if (limpHeight <= 0f) { limpHeight = 0f; Splash(huntPos, 1f); }
                height = limpHeight;
            }
            if (u <= 0f)
            {
                // One caught below comes up to the surface first, so it is seen going down.
                targetDepth = 0.12f + bodyLength * 0.02f - floatOffset;   // its middle just clear of the water
                depthRate = Mathf.Max(2.5f, 1.3f * (targetDepth - limpDepth) / Mathf.Max(0.1f, limpTime * 0.3f));
            }
            else
            {
                float deep = bodyLength * 0.5f + 1.6f;
                targetDepth = -deep;
                depthRate = 2f * u * deep / (limpTime * 0.7f);
            }

            // Mantas and turtles are flat: they tilt and slip under edge first. The rest roll onto their side.
            float over = behaviour == Behaviour.MantaGlide ? 48f : behaviour == Behaviour.TurtlePaddle ? 125f : 95f;
            float struggle = Mathf.Sin(limpAge * 8f) * 13f * (1f - u);
            Quaternion rest = Quaternion.Euler(0f, yaw + limpSide * 14f * limpAge, 0f)
                            * Quaternion.Euler(-Mathf.Lerp(4f, 42f, u) + struggle * 0.3f, 0f, limpSide * over + struggle);
            limpPose = Quaternion.Slerp(limpFrom, rest, Mathf.SmoothStep(0f, 1f, limpAge / 0.6f));
            limpEase = 1f;

            bubbleTimer -= dt;
            if (bubbleTimer <= 0f && limpHeight <= 0f)
            {
                bubbleTimer = 0.14f;
                AbilityFx.Bubbles(huntPos, bodyLength * 0.16f + 0.2f, bodyLength >= 5f ? 5 : 3);
                OceanController ocean = OceanController.Instance;
                if (ocean != null && Random.value < 0.4f)
                    ocean.AddRipple(new Vector3(huntPos.x, ocean.GetWaterHeight(huntPos), huntPos.z), 1f + bodyLength * 0.25f, 1.2f, 0.7f);
            }
        }

        void StartFlee()
        {
            drowned = step == HuntStep.Stunned && !gentle;
            ReleaseToken();
            if (telegraph != null && hunt != HuntStyle.None) telegraph.Stop();
            SetStep(HuntStep.Flee);
        }

        // ------------------------------------------------------------------ light

        public override void Stun(float seconds, Vector3 from)
        {
            if (!isActiveAndEnabled || !Stunnable) return;
            // Exactly where and how it is right now: it goes limp from there, in the air or under water.
            OceanController sea = OceanController.Instance;
            float level = transform.position.y - (sea != null ? sea.GetWaterHeight(transform.position) : 0f) * followWaves - floatOffset;
            limpFrom = transform.rotation;
            if (hunt == HuntStyle.None)
            {
                // Not hunting (a lunging humpback, a crossing creature): take over its movement for the stun.
                BeginHunting(HuntStyle.Breacher, transform.position.x >= 0f ? 1f : -1f, 0, 1);
            }
            depth = targetDepth = Mathf.Min(level, 0f);
            limpDepth = depth;
            limpHeight = Mathf.Max(level, 0f);
            limpFall = -1.5f;
            limpAge = 0f;
            limpSide = Random.value < 0.5f ? -1f : 1f;
            bubbleTimer = 0f;
            ReleaseToken();
            if (telegraph != null) telegraph.Stop();
            SetStep(HuntStep.Stunned);
            // Long enough to be seen going under, however short the stun.
            limpTime = gentle ? Mathf.Max(0.2f, seconds) : Mathf.Max(seconds, Mathf.Lerp(1.9f, 3f, Mathf.InverseLerp(2f, 14f, bodyLength)));
            limpExtra = limpTime - Mathf.Max(0.2f, seconds);
            stunLeft = limpTime;
            Vector3 away = huntPos - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = new Vector3(waitSide, 0f, 0f);
            stunVelocity = away.normalized * 7f;
            warmth = 0f;
            if (hitCollider != null) hitCollider.enabled = false;
            Splash(huntPos, 0.6f);
            if (!droppedOrbs)
            {
                droppedOrbs = true;
                int orbs = bodyLength >= 10f ? 4 : bodyLength >= 5f ? 3 : 2;
                if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(huntPos, orbs);
            }
        }

        // Warning glow (hot orange) and stun glow (dim blue) on the creature's own material.
        void ApplyGlow(float dt)
        {
            if (step != HuntStep.Windup && step != HuntStep.Strike && !netWarn) warmth = Mathf.MoveTowards(warmth, 0f, dt * 2.5f);
            bool stunned = IsStunned || drowned;
            float sink = !stunned ? 0f : gentle ? 1f : LimpSink;
            // Its light flickers pale while it floats, then goes out as it sinks.
            float dim = gentle ? 0.85f : 0.7f + 0.15f * Mathf.Sin(limpAge * 21f);
            Color stunGlow = Color.Lerp(DazedGlow, StunGlow, sink);

            if (glowLight != null)
                glowLight.intensity = baseLight * (0.8f + 0.2f * Mathf.Sin(Time.time * 1.6f + Seed)) * (1f + 2f * warmth)
                                      * (stunned ? Mathf.Lerp(0.8f, 0.15f, sink) : 1f) * (depth < -2f ? 0.5f : 1f);

            if (!hasGlowColors || materialInstance == null) return;
            Color glow = Color.Lerp(baseGlowColor, WarnGlow, warmth);
            Color rim = Color.Lerp(baseRimColor, WarnGlow * 0.8f, warmth);
            if (stunned) { glow = Color.Lerp(glow, stunGlow, dim); rim = Color.Lerp(rim, stunGlow, dim); }
            if (step == HuntStep.Charmed) { glow = Color.Lerp(glow, CharmGlow, 0.65f); rim = Color.Lerp(rim, CharmGlow, 0.65f); }
            materialInstance.SetColor(GlowColorId, glow);
            if (materialInstance.HasProperty(RimColorId)) materialInstance.SetColor(RimColorId, rim);
        }

        // Humpback: the bubble net sits still in the sea ahead (the tide brings it to the boat) and
        // glows hotter as the lunge comes.
        void TrackRing(ref Vector3 position, float dt)
        {
            if (!netWarn) return;
            float t = Mathf.Clamp01(phaseTime / Mathf.Max(0.1f, ringTime));
            warmth = t;
            // The net follows your course for the first 60% of the warning, then settles.
            if (t < 0.6f && !SignUp(ringTime - phaseTime + 0.15f, LungeEscape)) position.x = Mathf.MoveTowards(position.x, LeadX(ringTime - phaseTime + 0.2f), 7f * dt);
            // The whale rises under it during the last part, so it breaks the surface the moment the warning ends.
            if (t > 0.55f) { targetDepth = -bodyLength * 0.6f; depthRate = bodyLength * 0.95f; }
            else if (t > 0.08f) { targetDepth = -bodyLength * 1.1f; depthRate = bodyLength * 0.85f; }   // a dark shape climbs under the ring
            markTimer -= dt;
            OceanController ocean = OceanController.Instance;
            if (markTimer <= 0f && ocean != null)
            {
                markTimer = t > 0.65f ? 0.1f : 0.2f;
                ocean.AddRipple(new Vector3(position.x, ocean.GetWaterHeight(position), position.z), t > 0.65f ? 4.4f : 3.8f, 1.4f + 2f * t, 0.35f);
            }
            if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(new Vector3(position.x, 0f, position.z), t, ringTime - phaseTime + 0.15f, LungeEscape);
        }
    }
}
