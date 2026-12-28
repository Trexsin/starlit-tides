// Octopus: the five octopus creatures of Kraken Hollow (docs/zone7-kraken-hollow.md §6).
//
// Octopuses hunt nothing like jellyfish. They stalk, ambush and GRAB, and the
// attacks here copy what field studies describe:
//   - the POUNCE: a target-guided lunge under a second, "cat-like" on crabs;
//   - the WEB-OVER (parachute attack): arms and the web between them spread
//     wide and dropped over the prey, which is then held;
//   - the REACH: an arm sent out of a den, led by one arm, to seize prey and
//     haul it in;
//   - jet propulsion to close or open distance, and ink to cover an escape.
// And the Kraken legend: arms rising out of the sea to latch onto a vessel and
// drag it toward the beast.
//
//   Ringlet  blue-ringed octopus. Lurks half-sunk and dull (camouflage) and
//            STALKS the line you sail, edging across to cut you off. Close
//            ahead, it flares its rings (the warning display), then pounces
//            through the air and drops its web over the spot marked in red.
//   Reacher  giant Pacific octopus. A den drifts in; its arm rises, sways and
//            searches, then leans toward you while a red path on the water
//            shows where it will strike (it follows you until the caution sign,
//            then locks). It lashes out along that path, anywhere within its
//            reach (a circle of about 9 m), and if it touches the boat it
//            coils round it and DRAGS you toward the den.
//   Inkjet   common octopus. Waits at the lane edge, mantle pulsing, then jets
//            straight at the red-marked spot and throws its web over it,
//            leaving ink behind; from mid-zone sometimes a decoy too.
//   Mimic    mimic octopus. Poses as an orb beside a chain (no star flare, an
//            odd bob, a magenta tinge; plain with Night Eyes). Close up it
//            unfurls and throws itself sideways over you.
//   Dumbo    dumbo octopus, friendly. A flock flaps ahead leaving a trail of
//            orbs. Never solid.
//
// A grab is a hit and more: the octopus clings to the boat (or the Reacher's
// arm holds it), the helm barely answers, the lantern drains faster, and the
// Reacher hauls you toward its den. A dash tears free (and stuns a clinging
// octopus); otherwise it lets go after a moment.
//
// The bodies are OctopusKit models (TentacleRig arms, StarlitCephalopod skin),
// built once into templates at run time and pooled. Hits are analytic (no
// colliders): pounces and webs test a circle where they land, and the
// Reacher's arm tests its own spine (TentacleRig.Hits), so what you see is
// exactly what hits. Every attack path is marked in red (SeaEventDirector.Danger).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class Octopus : Obstacle
    {
        public enum Kind { Ringlet, Reacher, Inkjet, Mimic, Dumbo }
        enum Step { Idle, Windup, Strike, Lie, Grab, Recover, Leave }

        [Header("Octopus")]
        public Kind kind;
        public OctopusModel model;
        public Transform reachMount;      // Reacher: the arm's mount (pitch, yaw and stretch)
        public TentacleRig reach;         // Reacher: the arm
        public Transform disguise;        // Mimic: the orb it poses as
        public Renderer tinge;            // Mimic: its faint magenta tell
        public Transform[] fins = new Transform[0];   // Dumbo: the ear fins

        static readonly int FlashId = Shader.PropertyToID("_RingFlash");
        static readonly List<Octopus> pouncing = new List<Octopus>();
        static float lastPounce = -10f;
        static float reachBusyUntil = -10f;   // one Reacher path at a time (the next may show as an arm comes down)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pouncing.Clear(); lastPounce = -10f; reachBusyUntil = -10f; }

        // Reach and grip.
        public const float ReachRange = 9.5f;     // the Reacher's circle
        const float WebRadius = 1.6f;             // a pounce or web-over covers this circle
        const float ClingTime = 1.05f, HoldTime = 1.3f, HoldPull = 5.5f;

        Step step;
        int attacksLeft, attacksMade, index;
        bool hasToken, charging, stunned, decoy, disguised, hidden, fixedAim;
        float fixedX;
        float charge, chargeTime, cooldown, stunLeft, closest, flash, life, side, slot;
        Vector3 current, aim, dir, start;
        float strikeLeft, travel, holdZ, sinkSpeed, grabLeft;
        Vector3 grabOffset;
        AttackDirector.AimMode aimMode;
        readonly LightLine line = new LightLine();
        readonly List<Vector3> pts = new List<Vector3>();
        Renderer[] skin;
        MaterialPropertyBlock block;
        float baseFloat, baseBob, baseBobSpeed;
        Vector3 modelScale = Vector3.one;
        bool armOut;
        float reachYaw;

        // Stunned: it goes limp, tips over and sinks; 'under' is how far it has gone down, on top of its usual height.
        float under, limp, limpAge, limpTime, limpSide = 1f, limpArm, bubbleTimer;
        Quaternion modelRest = Quaternion.identity;
        const float LimpTime = 1.8f, LimpDepth = 2.8f;
        float LimpSink { get { return Mathf.Clamp01((limpAge / Mathf.Max(0.1f, limpTime) - 0.25f) / 0.75f); } }

        public override bool IsCreature { get { return kind != Kind.Dumbo && !decoy; } }
        public override bool Stunnable
        {
            get
            {
                if (stunned || decoy || kind == Kind.Dumbo || step == Step.Leave || charmLeft > 0f) return false;
                if (kind == Kind.Reacher) return armOut;   // only while the arm is out
                return true;
            }
        }
        public override bool IsThreatening { get { return charging || step == Step.Grab; } }
        public override bool IsHostile { get { return Stunnable && (attacksLeft > 0 || IsThreatening); } }
        protected override bool TracksApproach { get { return (kind == Kind.Ringlet || kind == Kind.Inkjet) && !decoy && !stunned && !hidden && step != Step.Grab; } }
        public bool IsStunned { get { return stunned; } }
        float charmLeft, charmSide = 1f;   // charmed by Siren Song: it swims beside the boat
        /// <summary>Where a marker should hover: over a Reacher's target while it attacks, otherwise over the body.</summary>
        public Vector3 MarkPoint { get { return kind == Kind.Reacher && armOut ? Vector3.Lerp(transform.position, aim, 0.5f) : transform.position; } }

        protected override void Awake()
        {
            base.Awake();
            baseFloat = floatOffset; baseBob = bobAmplitude; baseBobSpeed = bobSpeed;
            if (model != null) { modelScale = model.transform.localScale; modelRest = model.transform.localRotation; }
            block = new MaterialPropertyBlock();
        }

        // The skin renderers (found after the first frame: a pooled copy's arms rebuild their skins in their own Awake).
        void CollectSkin()
        {
            var list = new List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(FlashId)) list.Add(r);
            skin = list.ToArray();
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // facing the boat
            step = Step.Idle;
            attacksLeft = 0; attacksMade = 0;
            hasToken = charging = stunned = decoy = disguised = hidden = fixedAim = false;
            cooldown = 0f; flash = -1f; life = 0f; sinkSpeed = 0f;
            under = limp = 0f;
            charmLeft = 0f;
            extraDrift = current = Vector3.zero;
            floatOffset = baseFloat; bobAmplitude = baseBob; bobSpeed = baseBobSpeed;
            if (model != null)
            {
                model.gameObject.SetActive(true);
                model.transform.localScale = modelScale;
                model.transform.localRotation = modelRest;
                model.Mood = kind == Kind.Dumbo ? 1f : 0f;
                model.Glow = 1f;
                FreeArms();
            }
            armOut = false;
            if (reachMount != null) reachMount.localScale = Vector3.one;
            if (disguise != null) disguise.gameObject.SetActive(false);
            if (tinge != null) tinge.gameObject.SetActive(false);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseToken();
            LetGoOfBoat();
            line.Clear();
        }

        // ------------------------------------------------------------------ starting a behaviour

        /// <summary>A ringlet lurking ahead; 'slot' spreads a group across the line it stalks.</summary>
        public void BeginRinglet(float slot)
        {
            this.slot = slot;
            attacksLeft = AttackDirector.Instance != null && AttackDirector.Instance.Pressure >= 0.55f ? 2 : 1;
            cooldown = GameRandom.Encounter.Range(0f, 0.5f);
            Hide(true);
        }

        /// <summary>A den octopus's arm: 'attempts' reaches, each along a new red path.</summary>
        public void BeginReacher(int attempts, float delay)
        {
            attacksLeft = Mathf.Clamp(attempts, 1, 3);
            cooldown = delay;
            transform.rotation = Quaternion.identity;
            if (model != null) model.gameObject.SetActive(false);
            Park();
        }

        /// <summary>A den's arm that strikes once at lane position x (where the boat was), its path locked from the
        /// start: The Watcher's answer to a boat that lingers in its gaze.</summary>
        public void BeginStrikeAt(float x)
        {
            BeginReacher(1, 0f);
            fixedAim = true;
            fixedX = Mathf.Clamp(x, -Lane, Lane);
        }

        /// <summary>An inkjet waiting at one lane edge (side -1/+1); index staggers the pod.</summary>
        public void BeginInkjet(float side, int index, int attempts)
        {
            this.side = side; this.index = index;
            attacksLeft = Mathf.Clamp(attempts, 1, 2);
            holdZ = 15f + index * 6f;
            cooldown = 0.7f + index * 1f;
        }

        /// <summary>A dark octopus-shaped blob of ink left behind by a jet: no light, no hits; it dissolves.</summary>
        public void BeginDecoy()
        {
            decoy = true;
            step = Step.Leave;
            sinkSpeed = 0.55f;
            life = 1.8f;
            if (model != null) { model.Glow = 0.04f; model.Mood = 0f; }
        }

        /// <summary>A mimic posing as an orb. 'nightEyes' makes its tinge plain.</summary>
        public void BeginMimic(bool nightEyes)
        {
            disguised = true;
            attacksLeft = 1;
            if (model != null) model.gameObject.SetActive(false);
            if (disguise != null) disguise.gameObject.SetActive(true);
            if (tinge != null)
            {
                tinge.gameObject.SetActive(true);
                tinge.transform.localScale = Vector3.one * (nightEyes ? 1.5f : 0.95f);
                tinge.GetPropertyBlock(block);
                block.SetColor("_Color", nightEyes ? new Color(2.4f, 0.2f, 2.2f) : new Color(0.5f, 0.06f, 0.45f));
                tinge.SetPropertyBlock(block);
            }
            // Off the sea's rhythm: a quicker, bigger bob than the real orbs around it.
            bobAmplitude = 0.16f; bobSpeed = 2.9f;
            floatOffset = 0.75f;
        }

        /// <summary>One of a dumbo flock (index in the flock of 'count'); it holds ahead of the boat for 'seconds'.</summary>
        public void BeginDumbo(int index, int count, float seconds)
        {
            this.index = index;
            side = count;
            life = seconds;
            holdZ = 15f + (index / 2) * 3.2f + (index % 2) * 1.4f;
        }

        // ------------------------------------------------------------------ shared helpers

        static float Tide { get { return OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f; } }
        static float Telegraph { get { return AttackDirector.Instance != null ? AttackDirector.Instance.TelegraphTime : 1f; } }
        static float Pressure { get { return AttackDirector.Instance != null ? Mathf.Clamp01(AttackDirector.Instance.Pressure) : 0.5f; } }
        float Haste { get { return (AttackDirector.Instance != null ? AttackDirector.Instance.Haste : 1f) * Mathf.Pow(0.85f, attacksMade); } }
        static float Lane { get { return PlayArea.HalfWidth; } }
        static Color Red { get { return SeaEventDirector.Danger; } }
        static Color RedLocked { get { return SeaEventDirector.DangerLocked; } }

        void SetFlash(float f)
        {
            if (Mathf.Abs(f - flash) < 0.01f) return;
            if (skin == null) CollectSkin();
            flash = f;
            foreach (Renderer r in skin)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FlashId, f);
                r.SetPropertyBlock(block);
            }
        }

        void Face(Vector3 direction, float dt, float rate = 6f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            Quaternion want = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = dt > 0f ? Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rate * dt)) : want;
        }

        // All eight arms held in one pose (curl: + gathers under the body, - spreads the web open).
        void PoseArms(float curl, float tipCurl, float wave, float waveSpeed = 2f)
        {
            if (model == null) return;
            for (int i = 0; i < model.arms.Length; i++)
            {
                TentacleRig a = model.arms[i];
                if (a == null) continue;
                model.Hold(i, true);
                TentacleRig.Pose p = a.pose;
                p.curl = curl; p.tipCurl = tipCurl; p.tipPower = 3f;
                p.wave = wave; p.sway = wave * 0.6f; p.waveSpeed = waveSpeed; p.waveLength = 1.1f;
                p.side = 0f; p.phase = i * 0.8f;
                a.pose = p;
            }
        }

        void FreeArms()
        {
            if (model == null) return;
            for (int i = 0; i < model.arms.Length; i++) { model.Hold(i, false); if (model.arms[i] != null) model.arms[i].Wave = -1f; }
        }

        // Lurking: half-sunk, dull (camouflaged); or up and lit to hunt.
        void Hide(bool on)
        {
            hidden = on;
            floatOffset = on ? baseFloat - 0.42f : baseFloat;
            if (model != null) model.Glow = on ? 0.15f : 1f;
            SetFlash(0f);
        }

        void ReleaseToken()
        {
            if (hasToken && AttackDirector.Instance != null) AttackDirector.Instance.EndStrike(this);
            hasToken = false;
            pouncing.Remove(this);
        }

        static float Distance2D(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }

        // A hit that lands takes hold: true if the boat is now held.
        bool HitAndGrab(BoatController boat, Vector3 anchor, float seconds, float pull)
        {
            if (boat.IsInvulnerable || HasHitBoat) return false;
            ArmHit();
            boat.TakeHit(this);
            bool real = boat.LastHitBy == this && boat.LastHitTime >= Time.time - 0.001f;
            if (real) boat.Grab(anchor, seconds, pull);
            return real;
        }

        void LetGoOfBoat()
        {
            if (step != Step.Grab) return;
            BoatController boat = BoatController.Instance;
            if (boat != null && boat.IsHeld) boat.Release();
        }

        static void Ripple(Vector3 p, float radius, float strength, float life)
        {
            OceanController ocean = OceanController.Instance;
            if (ocean != null) ocean.AddRipple(new Vector3(p.x, ocean.GetWaterHeight(p), p.z), radius, strength, life);
        }

        static void Splash(Vector3 p)
        {
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
        }

        static float Water(Vector3 p) { return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f; }

        void BeginAttack(float time)
        {
            AttackDirector director = AttackDirector.Instance;
            aimMode = director != null ? director.PickAim() : AttackDirector.AimMode.Lead;
            if (director != null) director.ReportAttackStart(this);
            step = Step.Windup;
            charging = true;
            charge = 0f; chargeTime = time;
            closest = float.MaxValue;
            ArmHit();
            Cue(kind == Kind.Reacher ? AudioManager.SeaCue.ArmRise : AudioManager.SeaCue.RingFlash, transform.position);
        }

        static void Cue(AudioManager.SeaCue cue, Vector3 p)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(cue, p);
        }

        void EndAttack(bool hitPossible)
        {
            bool hit = HasHitBoat;
            if (AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, hit);
            if (!hit && hitPossible && closest < 1.8f && NearMissDetector.Instance != null) NearMissDetector.Instance.AwardDodge();
            ReleaseToken();
            charging = false;
            line.Clear();
            attacksLeft--;
            attacksMade++;
        }

        // The red circle where a pounce or a web will land.
        List<Vector3> Circle(Vector3 c, float r, int n)
        {
            pts.Clear();
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Time.time * 0.8f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = Water(p) + 0.12f;
                pts.Add(p);
            }
            return pts;
        }

        // A red path from 'a' to 'b' on the water, closed by a small ring at the end.
        List<Vector3> Path(Vector3 a, Vector3 b, float ring)
        {
            pts.Clear();
            float len = Distance2D(a, b);
            int n = Mathf.Clamp(Mathf.RoundToInt(len / 1.2f), 3, 16);
            for (int i = 1; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                p.y = Water(p) + 0.1f;
                pts.Add(p);
            }
            for (int i = 0; i < 8; i++)
            {
                float t = i / 8f * Mathf.PI * 2f;
                Vector3 p = b + new Vector3(Mathf.Cos(t) * ring, 0f, Mathf.Sin(t) * ring);
                p.y = Water(p) + 0.1f;
                pts.Add(p);
            }
            return pts;
        }

        public override void Stun(float seconds, Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            LetGoOfBoat();
            if (charging) EndAttack(false);
            charging = false;
            line.Clear();
            GoLimp(seconds);
            if (reach != null) { reach.Mood = 1f; reach.Wave = -1f; }
            Vector3 away = transform.position - from; away.y = 0f;
            current = (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 3f;
            int orbs = kind == Kind.Mimic ? 3 : kind == Kind.Reacher ? 2 : 1;
            Vector3 at = kind == Kind.Reacher && reach != null ? reach.JointWorld(reach.JointCount / 2) : transform.position;
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(at, orbs);
            if (disguised) Unveil();
            hidden = false;   // (it goes down from where it lay, half-sunk or not)
        }

        /// <summary>Thrown back by a blast of light: it lets go or breaks off its attack, but keeps the attempt.
        /// (A Reacher's arm is rooted in its den: it drops back under the water.)</summary>
        public override void Shove(Vector3 from, float metres)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            LetGoOfBoat();   // a clinging one is torn off, as by a dash
            if (step == Step.Grab) return;
            BreakOff();
            cooldown = Mathf.Max(cooldown, 1.6f * Haste);
            if (kind == Kind.Reacher) { Splash(transform.position); Park(); return; }
            if (kind == Kind.Mimic) { attacksLeft = 0; Leave(0.9f); }   // seen through: it slinks off
            else if (kind == Kind.Ringlet) Hide(true);
            Vector3 away = transform.position - from; away.y = 0f;
            Slide(away.sqrMagnitude > 0.01f ? away : Vector3.right, metres);
        }

        // Stops whatever attack it was making, with nothing learned from it.
        void BreakOff()
        {
            ReleaseToken();
            if (charging && AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, true);
            charging = false;
            step = Step.Idle;
            line.Clear();
            SetFlash(0f);
            FreeArms();
            if (disguised) Unveil();
            if (model != null) model.transform.localScale = modelScale;
        }

        // Only the free swimmers: an arm is rooted in its den, and a mimic has given itself away by then.
        public override bool Charmable { get { return (kind == Kind.Ringlet || kind == Kind.Inkjet) && IsHostile && step != Step.Grab; } }
        public override bool IsCharmed { get { return charmLeft > 0f; } }

        public override void Charm(float seconds, float side)
        {
            if (!Charmable) return;
            BreakOff();
            Hide(false);
            charmLeft = seconds;
            charmSide = side;
            attacksLeft = 0;
        }

        public override void EndCharm()
        {
            if (charmLeft <= 0f) return;
            charmLeft = 0f;
            current = new Vector3(charmSide * 4f, 0f, 0f);
            Leave(0.9f);
        }

        void TickCharmed(float dt, BoatController boat)
        {
            charmLeft -= dt;
            if (charmLeft <= 0f) { charmLeft = 0.01f; EndCharm(); return; }
            Vector3 to = EscortSpot(boat.transform.position, charmSide) - transform.position; to.y = 0f;
            extraDrift = Vector3.ClampMagnitude(to * 3f, 16f) + new Vector3(0f, 0f, OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f);
            Face(Vector3.forward, dt, 5f);
            if (model != null) { model.Mood = 1f; model.Glow = 0.9f + 0.3f * Mathf.Sin(Time.time * 3f); }
            PoseArms(0.2f, 1.5f, 0.35f, 2.5f);
        }

        void GoLimp(float seconds)
        {
            stunned = true;
            limpTime = stunLeft = Mathf.Max(LimpTime, seconds);   // long enough to be seen going under
            limpAge = 0f; bubbleTimer = 0f;
            limpSide = Random.value < 0.5f ? -1f : 1f;
            limpArm = reachMount != null ? Mathf.DeltaAngle(0f, reachMount.eulerAngles.x) : 0f;
            SetFlash(0f);
            if (model != null) { model.Glow = 0.7f; model.Mood = 1f; model.transform.localScale = modelScale; }
        }

        public override void Scare(Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            LetGoOfBoat();
            BreakOff();
            attacksLeft = 0;
            Leave(0.9f);
        }

        public override void SendAway(Vector3 from)
        {
            if (Stunnable) Stun(1.5f, from);
            attacksLeft = 0;
        }

        // ------------------------------------------------------------------ update

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            BoatController boat = BoatController.Instance;
            GameManager game = GameManager.Instance;
            bool playing = game != null && game.IsPlaying;
            if (boat == null) return;

            if (stunned) { TickStunned(dt); return; }
            if (step == Step.Leave) { TickLeave(dt); return; }
            if (charmLeft > 0f) { TickCharmed(dt, boat); return; }
            if (limp > 0f || under != 0f)
            {
                // Coming round: rights itself and rises again.
                limp = Mathf.MoveTowards(limp, 0f, dt / 0.9f);
                under = Mathf.MoveTowards(under, 0f, LimpDepth / 1.1f * dt);
                PlaceLimp();
            }
            if (step == Step.Grab && kind != Kind.Reacher) { TickCling(dt, boat, playing); return; }
            switch (kind)
            {
                case Kind.Ringlet: TickRinglet(dt, boat, playing); break;
                case Kind.Reacher: TickReacher(dt, boat, playing); break;
                case Kind.Inkjet: TickInkjet(dt, boat, playing); break;
                case Kind.Mimic: TickMimic(dt, boat, playing); break;
                case Kind.Dumbo: TickDumbo(dt, boat); break;
            }
        }

        // Tips the body over and holds it 'under' below where it would float.
        void PlaceLimp()
        {
            if (kind == Kind.Reacher) return;
            transform.position += Vector3.down * under;
            if (model != null) model.transform.localRotation = Quaternion.AngleAxis(limpSide * 70f * Mathf.SmoothStep(0f, 1f, limp), Vector3.forward) * modelRest;
        }

        void TickStunned(float dt)
        {
            // Goes limp, its lights fading, and sinks in a trail of bubbles; a hunter with attempts left comes back.
            stunLeft -= dt;
            limpAge += dt;
            float u = LimpSink;
            float glow = Mathf.Lerp(1.1f + 0.35f * Mathf.Sin(limpAge * 21f), 0.08f, u);
            SetFlash(0.45f * (1f - u) * (0.6f + 0.4f * Mathf.Sin(limpAge * 21f)));
            if (kind == Kind.Reacher)
            {
                // The arm wilts: it falls slack toward the water as the den draws it down.
                extraDrift = new Vector3(0f, 0f, Tide * 0.45f);
                if (reachMount != null)
                {
                    float fall = Mathf.Clamp01(limpAge / limpTime);
                    reachMount.rotation = Quaternion.Euler(Mathf.LerpAngle(limpArm, 12f, fall * fall), reachYaw, 0f);
                    reachMount.localPosition += Vector3.down * Mathf.Lerp(0.2f, 5f, u) * dt;
                }
                if (reach != null)
                {
                    TentacleRig.Pose p = reach.pose;
                    float k = 1f - Mathf.Exp(-4f * dt);
                    p.curl = Mathf.Lerp(p.curl, 1.6f, k); p.tipCurl = Mathf.Lerp(p.tipCurl, 1.5f, k);
                    p.wave = Mathf.Lerp(p.wave, 0.2f, k); p.sway = Mathf.Lerp(p.sway, 0.25f, k); p.waveSpeed = 1.2f;
                    reach.pose = p;
                    reach.Glow = glow;
                }
            }
            else
            {
                current *= Mathf.Exp(-1.2f * dt);
                extraDrift = current + new Vector3(0f, 0f, Tide * 0.45f);
                limp = Mathf.Clamp01(limpAge / 0.8f);
                if (u <= 0f) under = Mathf.MoveTowards(under, -0.35f, 1.2f * dt);   // bobs up on its side first
                else under += 2f * u * (LimpDepth + 0.35f) / (limpTime * 0.75f) * dt;
                PlaceLimp();
                PoseArms(Mathf.Lerp(0.4f, -0.7f, limp), 1.5f, 0.25f, 1.4f);   // arms slack, trailing up after it
                if (model != null) model.Glow = glow;
            }
            bubbleTimer -= dt;
            if (bubbleTimer <= 0f)
            {
                bubbleTimer = 0.14f;
                Vector3 at = kind == Kind.Reacher && reach != null ? reach.JointWorld(reach.JointCount / 3) : transform.position;
                AbilityFx.Bubbles(at, 0.7f, 3);
                if (Random.value < 0.35f) Ripple(at, 1.5f, 1.2f, 0.6f);
            }
            if (stunLeft > 0f) return;
            stunned = false;
            SetFlash(0f);
            FreeArms();
            if (attacksLeft > 0 && kind != Kind.Mimic)
            {
                if (model != null) { model.Glow = 1f; model.Mood = 0f; }
                step = kind == Kind.Reacher ? Step.Recover : Step.Idle;
                cooldown = 1.2f;
                floatOffset = baseFloat;
                if (kind == Kind.Reacher) Park();
                if (kind == Kind.Ringlet) Hide(true);
            }
            else Leave(0.9f);
        }

        void Leave(float sink)
        {
            LetGoOfBoat();
            step = Step.Leave;
            charging = false;
            ReleaseToken();
            line.Clear();
            sinkSpeed = sink;
            life = 2.2f;
        }

        void TickLeave(float dt)
        {
            // Sinks away (dissolving, for a decoy), then it's gone.
            life -= dt;
            floatOffset -= sinkSpeed * dt;
            if (decoy && model != null) model.transform.localScale = modelScale * (0.6f + 0.4f * Mathf.Clamp01(life / 1.8f));
            if (kind == Kind.Reacher && reachMount != null) reachMount.localPosition += Vector3.down * 3f * dt;
            if (under > 0f) { under += 2f * dt; PlaceLimp(); }   // it was stunned: straight on down, still limp
            if (life <= 0f) { ShowReach(false); Despawn(); }
        }

        // ---- clinging to the boat (ringlet, inkjet, mimic after a grab) ----

        void StartCling(BoatController boat)
        {
            step = Step.Grab;
            grabLeft = ClingTime;
            Vector3 off = transform.position - boat.transform.position; off.y = 0f;
            float s = off.x >= 0f ? 1f : -1f;
            grabOffset = new Vector3(s * 0.55f, 0.35f, 0.45f);
            SetFlash(1f);
            if (model != null) model.Mood = 0f;
            Splash(boat.transform.position);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#FF6A50>GRABBED!</color>  Dash to tear free");
        }

        void TickCling(float dt, BoatController boat, bool playing)
        {
            grabLeft -= dt;
            Transform b = boat.transform;
            Vector3 p = b.position + Quaternion.Euler(0f, b.eulerAngles.y, 0f) * grabOffset;
            transform.position = p;
            Face(b.position - p, dt, 12f);
            // Arms wrapped round the hull, writhing; the rings pulse.
            PoseArms(2.6f, 9f, 0.45f, 5f);
            SetFlash(0.5f + 0.5f * Mathf.Sin(Time.time * 14f));
            boat.SetHoldAnchor(b.position);
            bool tornFree = !boat.IsHeld && grabLeft > 0.12f;
            if (grabLeft > 0f && boat.IsHeld && playing) return;
            // Lets go: torn off by a dash (flung away, stunned) or slips off and dives.
            step = Step.Idle;
            FreeArms();
            charging = false;
            if (boat.IsHeld) boat.Release();
            Vector3 away = new Vector3(Mathf.Sign(grabOffset.x) * 2.2f, 0f, 1.5f);
            transform.position = p + away;
            if (kind == Kind.Inkjet) InkCloud.Spawn(transform.position);
            Splash(transform.position);
            if (tornFree)
            {
                attacksLeft = 0;
                current = away.normalized * 4f;
                GoLimp(1.2f);
            }
            else Leave(1f);
        }

        // ---- Ringlet: stalks your line half-sunk, flares its rings, pounces and webs over you ----

        const float PounceRange = 12.5f;

        void TickRinglet(float dt, BoatController boat, bool playing)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            AttackDirector director = AttackDirector.Instance;
            float dz = pos.z - b.z, dx = Mathf.Abs(pos.x - b.x);
            if (model != null) model.LookAt(b + Vector3.up * 0.5f);
            switch (step)
            {
                case Step.Idle:
                {
                    // Stalking: creeps across to the line the boat will sail, keeping low.
                    cooldown -= dt;
                    if (attacksLeft <= 0) { if (dz < -3f) Leave(0.6f); extraDrift = Vector3.zero; break; }
                    if (dz < 45f && dz > 1f && director != null)
                    {
                        float wantX = Mathf.Clamp(director.Aim(dz / Tide, AttackDirector.AimMode.Lead).x + slot, -Lane, Lane);
                        float speed = 2.5f + 2.5f * Pressure;
                        extraDrift = new Vector3(Mathf.Clamp((wantX - pos.x) * 1.4f, -speed, speed), 0f, 1.5f);
                    }
                    else extraDrift = Vector3.zero;
                    Face(b - pos, dt, 2f);
                    pouncing.RemoveAll(o => o == null || !o.isActiveAndEnabled);
                    int pool = director != null ? director.MaxStrikers + 1 : 2;
                    if (playing && director != null && cooldown <= 0f && dz > 4f && dz < PounceRange && dx < 7.5f
                        && pouncing.Count < pool && Time.time - lastPounce > 0.3f)
                    {
                        pouncing.Add(this);
                        lastPounce = Time.time;
                        Hide(false);
                        BeginAttack(Mathf.Max(0.42f, Telegraph * 0.75f + 0.15f));
                        travel = 0.45f;   // flight time, set properly below
                        aim = director.Aim(chargeTime + travel, aimMode, this);
                        Ripple(pos, 1.4f, 2f, 0.4f);
                    }
                    break;
                }
                case Step.Windup:
                {
                    // The warning display: rings flashing faster and brighter; it rises, gathers its arms
                    // under it and holds its place.
                    extraDrift = new Vector3(0f, 0f, Tide);
                    charge += dt;
                    float t = Mathf.Clamp01(charge / chargeTime);
                    SetFlash(Mathf.Sin(charge * (18f + 34f * t)) > -0.3f ? 0.5f + 0.5f * t : 0.2f);
                    PoseArms(1.5f + 0.6f * t, 7f, 0.25f, 4f);
                    travel = Mathf.Clamp(Distance2D(pos, aim) / 15f, 0.32f, 0.6f);
                    float signLeft = chargeTime - charge + travel;
                    float escape = WebRadius + 0.9f;
                    if (director != null && signLeft > director.CautionWindow(escape))
                    {
                        Vector3 want = director.Aim(signLeft, aimMode, this);
                        aim = Vector3.MoveTowards(aim, want, 12f * dt);
                    }
                    else if (!line.Locked) line.Lock(RedLocked);
                    aim.y = 0f;
                    aim.z = b.z;
                    line.Show(Circle(aim, WebRadius, 12), Red, 0.28f);
                    Face(aim - pos, dt, 10f);
                    if (director != null) director.Warn(aim, t, signLeft, escape);
                    if (!playing) { step = Step.Idle; EndAttack(false); Hide(true); break; }
                    if (charge >= chargeTime)
                    {
                        step = Step.Strike;
                        start = pos;
                        charge = 0f;
                        Ripple(pos, 1.8f, 2.6f, 0.4f);
                        Splash(pos);
                    }
                    break;
                }
                case Step.Strike:
                {
                    // The pounce: an arc through the air, arms and web flung open, closing as it lands.
                    extraDrift = new Vector3(0f, 0f, Tide);
                    charge += dt;
                    float k = Mathf.Clamp01(charge / travel);
                    Vector3 p = Vector3.Lerp(start, aim, k);
                    p.y = Mathf.Lerp(start.y, Water(aim) + 0.2f, k) + 4f * 1.5f * k * (1f - k);
                    transform.position = p;
                    Face(aim - start, dt, 14f);
                    if (k < 0.8f) PoseArms(-0.9f, -2f, 0.15f, 3f);
                    else PoseArms(1.8f, 7f, 0.3f, 4f);
                    SetFlash(1f);
                    if (director != null && k < 1f) director.Warn(aim, 1f, travel - charge, WebRadius + 0.9f);
                    line.Show(Circle(aim, WebRadius, 12), RedLocked, 0.28f);
                    if (k >= 1f)
                    {
                        Ripple(aim, WebRadius * 1.3f, 3f, 0.5f);
                        Splash(aim);
                        closest = Mathf.Max(0f, Distance2D(b, aim) - WebRadius);
                        bool held = Distance2D(b, aim) <= WebRadius + 0.5f && HitAndGrab(boat, b, ClingTime, 0f);
                        EndAttack(true);
                        if (held) { StartCling(boat); break; }
                        // Missed: it sinks back down to stalk again (or leaves).
                        step = Step.Idle;
                        FreeArms();
                        cooldown = 1.3f * Haste;
                        if (attacksLeft > 0) Hide(true); else Leave(0.7f);
                    }
                    break;
                }
            }
        }

        // ---- Reacher: a den's arm that searches, aims along a red path, lashes out and drags you in ----

        const float ReachEscape = 2.4f;
        const float RiseTime = 0.55f, LashTime = 0.2f, LieTime = 0.35f;

        // Hides the arm under the water and holds the den well ahead of the boat.
        void Park()
        {
            if (step != Step.Recover) step = Step.Idle;
            extraDrift = new Vector3(0f, 0f, Tide);
            charging = false;
            ShowReach(false);
            if (reach != null) { reach.Glow = 1f; reach.Mood = 0f; reach.Wave = -1f; }
            if (reachMount != null) { reachMount.localPosition = new Vector3(0f, -0.3f, 0f); reachMount.localScale = Vector3.one; }
            Vector3 p = transform.position;
            p.z = SeaEventDirector.BoatZ + 70f;
            transform.position = p;
        }

        // Hidden under the water: not drawn and not bent (the rig stays active so a pooled copy's skin is built up front).
        void ShowReach(bool on)
        {
            armOut = on;
            if (reach == null) return;
            reach.animate = on;
            if (reach.Renderer != null) reach.Renderer.enabled = on;
        }

        // The point the arm will strike: the aim, pulled in to its reach from where the den will be ('centre').
        static Vector3 ClampToReach(Vector3 target, Vector3 c)
        {
            c.y = 0f;
            Vector3 d = target - c; d.y = 0f;
            float max = ReachRange - 0.4f;
            if (d.magnitude > max) d = d.normalized * max;
            Vector3 p = c + d;
            p.x = Mathf.Clamp(p.x, -Lane - 1f, Lane + 1f);
            return p;
        }

        // Poses the arm: yaw toward 'target', pitched (negative = up), stretched to reach 'dist' metres.
        void AimArm(Vector3 target, float pitch, float stretch)
        {
            if (reachMount == null) return;
            Vector3 d = target - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) reachYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            reachMount.rotation = Quaternion.Euler(pitch, reachYaw, 0f);
            reachMount.localScale = new Vector3(1f, 1f, stretch);
        }

        float StretchTo(Vector3 target)
        {
            float len = reach != null ? reach.Length : 10.5f;
            return Mathf.Clamp(Distance2D(transform.position, target) / (len * 0.97f), 0.45f, 1.05f);
        }

        void TickReacher(float dt, BoatController boat, bool playing)
        {
            AttackDirector director = AttackDirector.Instance;
            Vector3 b = boat.transform.position;
            Vector3 den = transform.position;
            switch (step)
            {
                case Step.Idle:
                case Step.Recover:
                {
                    // Waiting under the water, out of sight ahead.
                    extraDrift = new Vector3(0f, 0f, Tide);
                    cooldown -= dt;
                    if (attacksLeft <= 0) { Leave(0f); life = 0.1f; break; }
                    if (!playing || cooldown > 0f || director == null) break;
                    if (!fixedAim && (Time.time < reachBusyUntil || !director.TryBeginStrike(this))) break;
                    if (reach == null) { attacksLeft = 0; break; }
                    hasToken = !fixedAim;
                    float warn = Telegraph * 1.05f + 0.6f;
                    BeginAttack(RiseTime + warn);
                    if (!fixedAim) reachBusyUntil = Time.time + chargeTime - 0.3f;
                    // The den comes up beside your course, a little ahead of where you will be when it strikes:
                    // the arm lashes back across at you.
                    float s = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
                    Vector3 future = fixedAim ? new Vector3(fixedX, 0f, b.z) : director.Aim(chargeTime, aimMode, this);
                    float x = future.x + s * GameRandom.Encounter.Range(3.5f, 6.5f);
                    if (Mathf.Abs(x) > Lane + 2f) x = future.x - s * GameRandom.Encounter.Range(3.5f, 6.5f);
                    Vector3 p = transform.position;
                    p.x = Mathf.Clamp(x, -Lane - 2f, Lane + 2f);
                    p.z = b.z + Tide * (chargeTime + LashTime) + GameRandom.Encounter.Range(3f, 6f);
                    transform.position = p;
                    aim = ClampToReach(future, p + Vector3.back * Tide * (chargeTime + LashTime));
                    extraDrift = Vector3.zero;
                    ShowReach(true);
                    AimArm(aim, 70f, 0.6f);
                    reach.Wave = -1f; reach.Mood = 0f; reach.Glow = 1f;
                    Ripple(p, 2.6f, 3f, 0.6f);
                    Splash(p);
                    break;
                }
                case Step.Windup:
                {
                    extraDrift = Vector3.zero;   // the den drifts in with the tide
                    charge += dt;
                    float left = chargeTime - charge + LashTime;
                    float t = Mathf.Clamp01(charge / chargeTime);
                    if (charge < RiseTime)
                    {
                        // Rises out of the water, searching: tall, swaying, the tip curling.
                        float k = Mathf.SmoothStep(0f, 1f, charge / RiseTime);
                        AimArm(aim, Mathf.Lerp(70f, -78f, k), Mathf.Lerp(0.6f, 0.75f, k));
                        TentacleRig.Pose p = TentacleRig.Pose.Rest;
                        p.curl = 0.5f; p.tipCurl = 6f; p.wave = 0.6f; p.sway = 0.5f; p.waveSpeed = 3f;
                        reach.pose = p;
                        break;
                    }
                    // Aiming: leans toward you, coiled to strike, a colour wave racing up and down it.
                    float escape = ReachEscape;
                    if (!fixedAim && director != null && left > director.CautionWindow(escape))
                    {
                        Vector3 want = ClampToReach(director.Aim(left, aimMode, this), den + Vector3.back * Tide * left);
                        aim = Vector3.MoveTowards(aim, want, 9f * dt);
                    }
                    else if (!line.Locked) line.Lock(RedLocked);
                    aim.y = 0f;
                    float lean = Mathf.Clamp01((charge - RiseTime) / Mathf.Max(0.1f, chargeTime - RiseTime));
                    AimArm(aim, Mathf.Lerp(-78f, -52f, lean), 0.75f);
                    TentacleRig.Pose coil = TentacleRig.Pose.Rest;
                    coil.curl = 1.2f + 0.5f * lean; coil.tipCurl = 7f; coil.wave = 0.35f; coil.sway = 0.25f; coil.waveSpeed = 5f;
                    reach.pose = coil;
                    reach.Wave = Mathf.Repeat(charge * 2.2f, 1.2f) - 0.1f;
                    line.Show(Path(den, aim, 0.9f), Red, 0.3f);
                    if (director != null) director.Warn(aim, t, left, escape);
                    if (!playing) { EndAttack(false); Park(); cooldown = 1f; break; }
                    if (charge >= chargeTime) { step = Step.Strike; charge = 0f; reach.Wave = -1f; }
                    break;
                }
                case Step.Strike:
                {
                    // The lash: it whips down flat along the path and stretches to the end of it.
                    charge += dt;
                    float k = Mathf.Clamp01(charge / LashTime);
                    float stretch = Mathf.Lerp(0.75f, StretchTo(aim), k);
                    AimArm(aim, Mathf.Lerp(-52f, 2f, k * k), stretch);
                    TentacleRig.Pose coil = TentacleRig.Pose.Rest, flat = TentacleRig.Pose.Rest;
                    coil.curl = 1.7f; coil.tipCurl = 7f; coil.wave = 0.3f;
                    flat.curl = 0.03f; flat.tipCurl = 2.5f; flat.wave = 0.06f; flat.sway = 0.05f; flat.waveSpeed = 2f;
                    reach.pose = TentacleRig.Pose.Lerp(coil, flat, k);
                    line.Show(Path(den, aim, 0.9f), RedLocked, 0.3f);
                    if (k > 0.5f && TryGrab(boat, den)) break;
                    if (k >= 1f)
                    {
                        step = Step.Lie; charge = 0f;
                        line.Clear();
                        for (int i = 1; i <= 4; i++) Ripple(Vector3.Lerp(den, aim, i / 4f), 1.8f, 3f, 0.5f);
                        Splash(aim);
                        Cue(AudioManager.SeaCue.Slam, aim);
                    }
                    break;
                }
                case Step.Lie:
                {
                    // Lies along the path a moment, feeling for you, then slides under.
                    charge += dt;
                    TentacleRig.Pose p = TentacleRig.Pose.Rest;
                    p.curl = 0.05f; p.tipCurl = 3f + 2f * Mathf.Sin(Time.time * 6f); p.wave = 0.15f; p.sway = 0.12f; p.waveSpeed = 3f;
                    reach.pose = p;
                    if (charge <= LieTime && TryGrab(boat, den)) break;
                    if (charging && charge > LieTime) EndAttack(true);
                    if (charge > LieTime && reachMount != null) reachMount.localPosition += Vector3.down * 3.2f * dt;
                    if (charge > LieTime + 0.6f) { step = Step.Recover; Park(); cooldown = 0.6f * Haste; }
                    break;
                }
                case Step.Grab:
                {
                    // Coiled round the boat: the arm follows it, stretched taut, hauling it toward the den.
                    grabLeft -= dt;
                    AimArm(b, 4f, StretchTo(b) * 1.03f);
                    TentacleRig.Pose p = TentacleRig.Pose.Rest;
                    p.curl = 0.12f; p.tipCurl = 11f; p.tipPower = 6f; p.wave = 0.25f; p.sway = 0.2f; p.waveSpeed = 6f;
                    reach.pose = p;
                    reach.Wave = Mathf.Repeat(Time.time * 2.5f, 1.2f) - 0.1f;
                    boat.SetHoldAnchor(den);
                    if (grabLeft > 0f && boat.IsHeld && playing) break;
                    bool tornFree = !boat.IsHeld && grabLeft > 0.12f;
                    if (boat.IsHeld) boat.Release();
                    reach.Wave = -1f;
                    step = Step.Lie; charge = LieTime;   // slides under
                    if (tornFree) { reach.Glow = 0.4f; cooldown = 1.2f; }
                    break;
                }
            }
        }

        bool TryGrab(BoatController boat, Vector3 den)
        {
            if (reach == null) return false;
            Vector3 b = boat.transform.position;
            closest = Mathf.Min(closest, Mathf.Max(0f, Distance2D(b, aim) - 1f));
            if (!reach.Hits(b, 0.8f)) return false;
            if (!HitAndGrab(boat, den, HoldTime, HoldPull)) return false;
            EndAttack(true);
            step = Step.Grab;
            grabLeft = HoldTime;
            line.Clear();
            Splash(b);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#FF6A50>SEIZED!</color>  Dash to tear free");
            return true;
        }

        // ---- Inkjet: waits at the lane edge, then jets at the red-marked spot and webs over it ----

        const float InkjetRadius = 1.25f;
        const float InkjetEscape = WebRadius + 1f;

        void TickInkjet(float dt, BoatController boat, bool playing)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            AttackDirector director = AttackDirector.Instance;
            float tide = Tide;
            if (model != null) model.LookAt(b + Vector3.up * 0.5f);
            switch (step)
            {
                case Step.Idle:
                {
                    // On station at the lane edge, a fixed distance ahead.
                    float dz = pos.z - b.z;
                    float wantX = side * (Lane + 1.2f);
                    extraDrift = new Vector3((wantX - pos.x) * 1.6f, 0f, tide + (holdZ - dz) * 1.2f);
                    Face(b - pos, dt, 3f);
                    if (model != null) model.transform.localScale = modelScale;
                    cooldown -= dt;
                    if (attacksLeft <= 0) { Leave(0.9f); break; }
                    if (playing && cooldown <= 0f && Mathf.Abs(dz - holdZ) < 3f && director != null && director.TryBeginStrike(this))
                    {
                        hasToken = true;
                        travel = 18f + 8f * Pressure;   // jet speed
                        BeginAttack(Telegraph * 0.9f + 0.55f);
                        aim = director.Intercept(pos, travel, chargeTime, aimMode, this);
                        aim.z = b.z;
                    }
                    break;
                }
                case Step.Windup:
                {
                    // The mantle pulses; the red line it will jet along and the circle it will web over show,
                    // follow you, then lock.
                    extraDrift = new Vector3(0f, 0f, tide);
                    charge += dt;
                    float t = Mathf.Clamp01(charge / chargeTime);
                    if (model != null)
                    {
                        float pulse = 1f + (0.06f + 0.14f * t) * Mathf.Sin(charge * (9f + 14f * t));
                        model.transform.localScale = new Vector3(modelScale.x * pulse, modelScale.y / Mathf.Sqrt(pulse), modelScale.z * pulse);
                        PoseArms(0.9f + 0.6f * t, 6f, 0.3f, 5f);
                        for (int i = 0; i < model.arms.Length; i++) if (model.arms[i] != null) model.arms[i].Wave = Mathf.Repeat(charge * 1.8f, 1.2f) - 0.1f;
                    }
                    float flight = Distance2D(pos, aim) / travel;
                    float signLeft = chargeTime - charge + flight;
                    if (director != null && signLeft > director.CautionWindow(InkjetEscape))
                    {
                        Vector3 want = director.Intercept(pos, travel, chargeTime - charge, aimMode, this);
                        want.z = b.z;
                        aim = Vector3.MoveTowards(aim, want, 10f * dt);
                    }
                    else if (!line.Locked) line.Lock(RedLocked);
                    aim.y = 0f;
                    line.Show(Path(pos, aim, WebRadius), Red, 0.26f);
                    Face(pos - aim, dt, 6f);   // octopuses jet mantle first
                    if (director != null) director.Warn(aim, t, signLeft, InkjetEscape);
                    if (!playing) { step = Step.Idle; EndAttack(false); cooldown = 1f; break; }
                    if (charge >= chargeTime)
                    {
                        Vector3 d = aim - pos; d.y = 0f;
                        dir = d.sqrMagnitude > 0.01f ? d.normalized : new Vector3(-side, 0f, -1f).normalized;
                        step = Step.Strike;
                        start = pos;
                        strikeLeft = d.magnitude / travel;
                        Ripple(pos, 2.2f, 3f, 0.5f);
                        InkCloud.Spawn(pos);   // the smoke screen it leaves at the edge
                        Cue(AudioManager.SeaCue.Jet, pos);
                        if (model != null) model.transform.localScale = modelScale;
                        PoseArms(0.15f, 1.5f, 0.1f, 2f);   // streamlined, arms trailing
                        if (Progress > 0.5f && GameRandom.Encounter.Value < 0.45f) Decoy(pos);
                    }
                    break;
                }
                case Step.Strike:
                {
                    // The jet, then the web flung open over the marked spot.
                    extraDrift = dir * travel + new Vector3(0f, 0f, tide);
                    strikeLeft -= dt;
                    line.Show(Path(start, aim, WebRadius), RedLocked, 0.26f);
                    if (director != null && strikeLeft > 0f) director.Warn(aim, 1f, strikeLeft, InkjetEscape);
                    if (strikeLeft < 0.18f) { Face(dir, dt, 14f); PoseArms(-0.8f, -2f, 0.15f, 3f); }
                    else Face(-dir, dt, 12f);
                    // Brushing past the body on the way counts too.
                    if (Distance2D(pos, b) < InkjetRadius && HitAndGrab(boat, b, ClingTime, 0f)) { EndAttack(true); StartCling(boat); break; }
                    if (strikeLeft <= 0f)
                    {
                        transform.position = new Vector3(aim.x, pos.y, aim.z);
                        Ripple(aim, WebRadius * 1.3f, 3f, 0.5f);
                        Splash(aim);
                        closest = Mathf.Max(0f, Distance2D(b, aim) - WebRadius);
                        bool held = Distance2D(b, aim) <= WebRadius + 0.5f && HitAndGrab(boat, b, ClingTime, 0f);
                        EndAttack(true);
                        if (held) { StartCling(boat); break; }
                        // Missed: an ink puff and back to the nearer edge.
                        InkCloud.Spawn(aim + Vector3.forward * 2f);
                        FreeArms();
                        side = aim.x >= 0f ? 1f : -1f;
                        step = Step.Idle;
                        cooldown = 1.2f * Haste;
                        holdZ = 15f + index * 6f;
                    }
                    break;
                }
            }
        }

        static float Progress
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                return v != null ? v.ZoneProgress + (v.Voyage > 1 ? 1f : 0f) : 0f;
            }
        }

        void Decoy(Vector3 at)
        {
            GameObject t = OctopusCreatures.Template(Kind.Inkjet);
            if (t == null) return;
            GameObject go = PoolManager.Spawn(t, at, transform.rotation);
            Octopus o = go != null ? go.GetComponent<Octopus>() : null;
            if (o != null) { o.transform.rotation = transform.rotation; o.BeginDecoy(); }
        }

        // ---- Mimic: an orb that isn't; close up it unfurls and throws its web over you ----

        const float MimicLunge = 3.6f;

        void TickMimic(float dt, BoatController boat, bool playing)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            AttackDirector director = AttackDirector.Instance;
            float tide = Tide;
            float dz = pos.z - b.z;
            if (disguised)
            {
                // Creeps sideways toward your line as it drifts in, slowly, like an orb on a cross-current.
                float creep = dz > 10f && dz < 50f ? Mathf.Clamp((b.x - pos.x) * 0.5f, -1.4f, 1.4f) : 0f;
                extraDrift = new Vector3(creep, 0f, 0f);
                if (disguise != null) disguise.Rotate(0f, 70f * dt, 0f, Space.World);
                // Unfurls with just enough room for the caution sign (never later than 12 m out).
                float need = director != null ? director.CautionWindow(MimicLunge) + 0.2f : 0.8f;
                if (playing && dz > 0f && dz < Mathf.Max(12f, tide * need) && Mathf.Abs(pos.x - b.x) < 8f)
                {
                    Unveil();
                    BeginAttack(Mathf.Max(0.25f, dz / tide - 0.15f));
                    float bx = director != null ? director.Aim(chargeTime, aimMode, this).x : b.x;
                    aim = new Vector3(pos.x + Mathf.Clamp(bx - pos.x, -MimicLunge, MimicLunge), 0f, b.z);
                    start = pos;
                }
                else if (dz < -2f) Leave(0.8f);
                return;
            }
            if (step != Step.Windup) return;
            // Arms flared, a magenta flash; it throws itself across and drops its web on the marked circle.
            extraDrift = new Vector3(0f, 0f, tide);
            charge += dt;
            float k = Mathf.Clamp01(charge / chargeTime);
            Vector3 p = Vector3.Lerp(start, aim, k);
            p.y = Mathf.Lerp(start.y, Water(aim) + 0.2f, k) + 4f * 1.1f * k * (1f - k);
            transform.position = p;
            Face(aim - start, dt, 10f);
            if (model != null) model.transform.localScale = modelScale * Mathf.Lerp(0.5f, 1.1f, Mathf.SmoothStep(0f, 1f, k * 2f));
            if (k < 0.8f) PoseArms(-1f, -2.5f, 0.2f, 3f); else PoseArms(1.8f, 7f, 0.3f, 4f);
            line.Show(Circle(aim, WebRadius, 12), RedLocked, 0.28f);
            if (director != null) director.Warn(aim, k, chargeTime - charge, MimicLunge);
            if (k < 1f) return;
            Ripple(aim, WebRadius * 1.3f, 3f, 0.5f);
            Splash(aim);
            closest = Mathf.Max(0f, Distance2D(b, aim) - WebRadius);
            bool held = Distance2D(b, aim) <= WebRadius + 0.5f && HitAndGrab(boat, b, ClingTime, 0f);
            EndAttack(true);
            if (held) { StartCling(boat); return; }
            // Dodged: it gives up the light it was hoarding, ahead of you.
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(new Vector3(b.x, 0f, b.z + 3f), 3);
            FreeArms();
            Leave(1f);
        }

        void Unveil()
        {
            disguised = false;
            bobAmplitude = baseBob; bobSpeed = baseBobSpeed;
            floatOffset = baseFloat;
            if (disguise != null) disguise.gameObject.SetActive(false);
            if (tinge != null) tinge.gameObject.SetActive(false);
            if (model != null) { model.gameObject.SetActive(true); model.Mood = 0f; model.Glow = 1f; }
            SetFlash(1f);
            AbilityFx.Flare(transform.position + Vector3.up * 0.8f, 2.2f, new Color(2.6f, 0.4f, 2.4f), 0.35f);
            Ripple(transform.position, 1.6f, 2.4f, 0.4f);
        }

        // ---- Dumbo: a friendly flock flapping ahead, leaving a trail of orbs ----

        void TickDumbo(float dt, BoatController boat)
        {
            Vector3 pos = transform.position, b = boat.transform.position;
            life -= dt;
            float count = Mathf.Max(1f, side);
            // The flock follows one slow, easy weave; each keeps its place in it.
            float weave = Mathf.Sin(Time.time * 0.33f + count) * Lane * 0.45f;
            float slot = (index % 2 == 0 ? -1f : 1f) * (0.9f + 0.5f * (index / 2));
            float wantX = Mathf.Clamp(weave + slot, -Lane + 1f, Lane - 1f);
            float dz = pos.z - b.z;
            extraDrift = new Vector3((wantX - pos.x) * 1.2f, 0f, Tide + (holdZ - dz) * 1.1f);
            Face(new Vector3((wantX - pos.x) * 0.3f, 0f, -1f), dt, 2f);
            if (model != null) model.LookAt(b + Vector3.up);
            // Ear fins flap; the body lifts a little on each beat.
            float beat = Mathf.Sin(Time.time * 5.2f + index * 0.9f);
            for (int i = 0; i < fins.Length; i++)
                if (fins[i] != null) fins[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * (18f + 28f * beat));
            floatOffset = baseFloat + 0.08f * beat;
            // The leader drops an orb now and then: the trail you follow.
            if (index == 0)
            {
                cooldown -= dt;
                if (cooldown <= 0f && life > 1.5f && dz < holdZ + 3f && SeaEventDirector.Instance != null)
                {
                    cooldown = 0.5f;
                    SeaEventDirector.Instance.SpawnOrb(new Vector3(wantX - slot, 0f, pos.z - 2f));
                }
            }
            if (life <= 0f) Leave(1.1f);
        }

        // ------------------------------------------------------------------ sucker lights / marked lines

        /// <summary>A row of small lights on the water (sucker lights, a jet's line) that can follow and lock.</summary>
        internal class LightLine
        {
            readonly List<EventProps.Prop> dots = new List<EventProps.Prop>();
            Color locked;
            public bool Locked { get; private set; }

            static EventProps Props { get { return SeaEventDirector.Instance != null ? SeaEventDirector.Instance.Props : null; } }

            public void Show(List<Vector3> points, Color color, float size)
            {
                EventProps props = Props;
                if (props == null) return;
                foreach (EventProps.Prop d in dots) if (!d.Alive) { Clear(); break; }
                while (dots.Count < points.Count)
                {
                    EventProps.Prop p = props.Glow(points[dots.Count], Locked ? locked : color, size, 0f, Vector3.zero, 0.7f, 0.6f, PropShape.Orb);
                    if (p == null) return;
                    p.withTide = false;
                    dots.Add(p);
                }
                for (int i = 0; i < dots.Count; i++)
                    if (dots[i].Alive) dots[i].t.position = i < points.Count ? points[i] : points[points.Count - 1];
            }

            public void Lock(Color color)
            {
                Locked = true;
                locked = color;
                EventProps props = Props;
                if (props == null) return;
                foreach (EventProps.Prop d in dots) props.Recolor(d, color, 0.9f, 0.6f);
            }

            public void Clear()
            {
                EventProps props = Props;
                foreach (EventProps.Prop d in dots) if (props != null) props.Kill(d);
                dots.Clear();
                Locked = false;
            }
        }
    }

    /// <summary>Builds each octopus once (OctopusKit) into an inactive template for the pool.</summary>
    public static class OctopusCreatures
    {
        static readonly Dictionary<Octopus.Kind, GameObject> templates = new Dictionary<Octopus.Kind, GameObject>();
        static Transform root;

        public static GameObject Template(Octopus.Kind kind)
        {
            GameObject t;
            if (templates.TryGetValue(kind, out t) && t != null) return t;
            if (root == null) { var r = new GameObject("Octopus Templates"); r.SetActive(false); root = r.transform; }
            t = Build(kind);
            if (t != null) templates[kind] = t;
            return t;
        }

        // How many of each wait in the pool (the Kraken sends four Reachers at once).
        static readonly (Octopus.Kind kind, int count)[] ready =
        {
            (Octopus.Kind.Ringlet, 9), (Octopus.Kind.Reacher, 4), (Octopus.Kind.Inkjet, 4), (Octopus.Kind.Mimic, 3), (Octopus.Kind.Dumbo, 6),
        };
        static EncounterDirector filler;   // who fills the pool, or has filled it (gone after a scene load, like the pool)

        /// <summary>Builds the templates and a few pooled copies of each, one octopus at a time (together they are
        /// about 180 arms, a long frame if made at once). It happens once a scene, so call it whenever octopuses
        /// may be near. One wanted before its turn is simply made then.</summary>
        public static void Prewarm()
        {
            EncounterDirector host = EncounterDirector.Instance;
            if (host == null || filler == host) return;
            filler = host;
            host.StartCoroutine(Fill());
        }

        static IEnumerator Fill()
        {
            var gap = new WaitForSeconds(0.1f);
            foreach (var (kind, count) in ready)
            {
                GameObject t = Template(kind);
                yield return gap;
                for (int i = 0; i < count; i++) { PoolManager.AddCopy(t); yield return gap; }
            }
            for (int i = 0; i < InkCloud.MaxClouds; i++) { PoolManager.AddCopy(InkCloud.Template()); yield return gap; }
        }

        /// <summary>One octopus of a kind from the pool, at p (call its Begin... next).</summary>
        public static Octopus Spawn(Octopus.Kind kind, Vector3 p)
        {
            GameObject t = Template(kind);
            if (t == null) return null;
            GameObject go = PoolManager.Spawn(t, p, Quaternion.identity);
            return go != null ? go.GetComponent<Octopus>() : null;
        }

        static OctopusKit.Spec Small(string name, float size, OctopusKit.Palette palette, int seed, float droop)
        {
            OctopusKit.Spec s = OctopusKit.SmallSpec(name, size, palette, seed);
            s.armJoints = 14; s.armSides = 6; s.armDroop = droop;
            return s;
        }

        static GameObject Build(Octopus.Kind kind)
        {
            var go = new GameObject("Octopus " + kind);
            go.transform.SetParent(root, false);
            Octopus o = go.AddComponent<Octopus>();
            o.kind = kind;
            o.type = ObstacleType.SeaCreature;
            o.followWaves = 1f;
            o.bobAmplitude = 0.06f;
            o.despawnZ = -30f;
            o.despawnX = 60f;
            switch (kind)
            {
                case Octopus.Kind.Ringlet:
                    o.model = OctopusKit.Build(Small("Ringlet", 0.5f, OctopusKit.Ringlet, 11, 22f), go.transform);
                    o.lightDamage = 0.12f; o.radius = 0.9f; o.floatOffset = 0.12f;
                    break;
                case Octopus.Kind.Inkjet:
                    o.model = OctopusKit.Build(Small("Inkjet", 0.85f, OctopusKit.Inkjet, 23, 28f), go.transform);
                    o.lightDamage = 0.2f; o.radius = 1.2f; o.floatOffset = 0.2f;
                    break;
                case Octopus.Kind.Mimic:
                    o.model = OctopusKit.Build(Small("Mimic", 0.6f, OctopusKit.Mimic, 31, 20f), go.transform);
                    o.lightDamage = 0.15f; o.radius = 1f; o.floatOffset = 0.14f;
                    MimicDisguise(o);
                    break;
                case Octopus.Kind.Dumbo:
                    o.model = OctopusKit.Build(Small("Dumbo", 0.62f, OctopusKit.Dumbo, 41, 58f), go.transform);
                    o.lightDamage = 0f; o.radius = 0.8f; o.floatOffset = 0.3f;
                    o.model.idleWrithe = 0.6f;
                    DumboFins(o);
                    break;
                case Octopus.Kind.Reacher:
                {
                    o.lightDamage = 0.28f; o.radius = 1f; o.floatOffset = 0f; o.bobAmplitude = 0f;
                    var mount = new GameObject("Reach Mount");
                    mount.transform.SetParent(go.transform, false);
                    var shape = new TentacleRig.Shape
                    {
                        length = 10.5f, baseRadius = 0.46f, tipRadius = 0.03f, joints = 34, sides = 12,
                        suckerSize = 0.42f, suckerSpacing = 2.6f, suckerTo = 0.86f, webWidth = 0f, seed = 77,
                    };
                    o.reachMount = mount.transform;
                    o.reach = TentacleRig.Create(mount.transform, shape, OctopusKit.MaterialFor(OctopusKit.Reacher), "Reacher Arm");
                    o.reach.animate = true;
                    break;
                }
            }
            if (o.model != null) o.visual = o.model.transform;
            go.SetActive(false);
            return go;
        }

        static void MimicDisguise(Octopus o)
        {
            OrbSpawner spawner = OrbSpawner.Instance != null ? OrbSpawner.Instance : Object.FindAnyObjectByType<OrbSpawner>();
            Orb orb = spawner != null && spawner.orbPrefab != null ? spawner.orbPrefab.GetComponent<Orb>() : null;
            if (orb != null && orb.visual != null)
            {
                // The orb's look without its behaviour (and without the star flare a real orb adds: the first tell).
                GameObject look = Object.Instantiate(orb.visual.gameObject, o.transform);
                look.name = "Orb Disguise";
                look.transform.localPosition = orb.visual.localPosition + Vector3.up * (orb.floatOffset - 0.75f);
                foreach (MonoBehaviour mb in look.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
                foreach (Collider c in look.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (Light l in look.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
                o.disguise = look.transform;
            }
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit != null)
            {
                GameObject tinge = kit.Shape("Mimic Tinge", kit.Glow(new Color(0.5f, 0.06f, 0.45f), 0.4f, 1.2f, 0f, 0f, 0.2f));
                tinge.transform.SetParent(o.transform, false);
                tinge.transform.localPosition = o.disguise != null ? o.disguise.localPosition : Vector3.zero;
                tinge.SetActive(true);
                o.tinge = tinge.GetComponent<Renderer>();
            }
        }

        static void DumboFins(Octopus o)
        {
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit == null || o.model == null || o.model.body == null) return;
            Material m = kit.Glow(new Color(1.3f, 0.75f, 0.95f), 0.9f, 1f, 0f, 0f, 0.3f);
            float S = 0.62f;
            o.fins = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var pivot = new GameObject(i == 0 ? "Fin L" : "Fin R");
                pivot.transform.SetParent(o.model.transform, false);
                pivot.transform.localPosition = new Vector3(s * 0.3f * S, 0.82f * S, -0.28f * S);
                GameObject fin = kit.Shape("Ear Fin", m);
                fin.transform.SetParent(pivot.transform, false);
                fin.transform.localPosition = new Vector3(s * 0.22f * S, 0f, 0f);
                fin.transform.localScale = new Vector3(0.42f * S, 0.06f * S, 0.3f * S);
                fin.SetActive(true);
                o.fins[i] = pivot.transform;
            }
        }
    }
}
