// GlassSquid: a shoal that chases the lantern (Aurora Deep).
//
// They come up ahead of the boat and follow its every turn, a moment late, swimming backwards in strokes with their
// arms toward it. One that gets close swells and throws its arms wide, darts, and wraps them over the side of the
// hull, and drinks the light for as long as it holds on. They are fragile and not clever: a rock the
// boat slips past is a rock they swim into. A dash shakes off all that cling.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class GlassSquid : WildCreature
    {
        const float ChaseTime = 15f, ClingTime = 6f, DartTime = 0.32f, Glow = 0.55f;
        const float DrinkPerSecond = 0.011f;   // light each one takes, before the creature damage of the moment
        const int MaxClinging = 5;
        const float Size = 1.55f;

        static readonly GlassSquid[] holds = new GlassSquid[MaxClinging];   // who has which place on the hull
        public static int Clinging { get { int n = 0; foreach (GlassSquid s in holds) if (s != null) n++; return n; } }
        // The places: along the hull (z), and which side.
        static readonly Vector2[] Places = { new Vector2(1f, 0.1f), new Vector2(-1f, 0.35f), new Vector2(1f, -0.85f), new Vector2(-1f, -0.65f), new Vector2(1f, 1.05f) };
        const float HullSide = 0.98f;

        enum Step { Chase, Glow, Dart, Cling }
        Step step;
        float stepAge, slotX, slotZ, speedX, top, phase, sink, yaw;
        int tries;
        MeshRenderer halo;
        Vector3 dartFrom, hold;
        BodyMotion body;
        Transform fins;
        float spread, curl, reach, swell, slope, nextMote;
        int place;
        bool token;

        public override bool IsThreatening { get { return !Stunned && !Leaving && step != Step.Chase; } }

        static readonly Color HaloDim = new Color(0.08f, 0.32f, 0.5f), HaloBright = new Color(0.3f, 0.95f, 1.3f);

        protected override void Awake()
        {
            base.Awake();
            halo = AbilityFx.Halo(visual, 1.5f, HaloDim);
            body = new BodyMotion(visual.Find("Body"));
            fins = visual.Find("Fins");
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            Release();
            step = Step.Chase;
            stepAge = speedX = sink = yaw = spread = curl = swell = slope = 0f;
            reach = 1f;
            followWaves = 0f;   // it sets its own height, on the wave it is in
            tries = 2;
            phase = Random.value * 6f;
            bobAmplitude = 0f;
            Begin(0, 1);
        }

        protected override void OnDisable() { Release(); base.OnDisable(); }

        /// <summary>Its place in the shoal: 'index' of 'count'.</summary>
        public void Begin(int index, int count)
        {
            slotX = (index % 3 - 1) * 2.1f + GameRandom.Encounter.Range(-0.6f, 0.6f);
            slotZ = 4.5f + (index / 3) * 2.4f + GameRandom.Encounter.Range(-0.5f, 0.5f);
            top = GameRandom.Encounter.Range(7.8f, 9.6f);   // slower across than the boat: a hard turn leaves them behind
        }

        void Release()
        {
            for (int i = 0; i < holds.Length; i++) if (holds[i] == this) holds[i] = null;
            if (token && AttackDirector.Instance != null) AttackDirector.Instance.EndStrike(this);
            token = false;
        }

        void Go(Step s) { step = s; stepAge = 0f; }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            stepAge += dt;
            BoatController boat = Boat;
            if (boat == null) return;
            Vector3 b = boat.transform.position, p = transform.position;
            if (Stunned || Leaving)
            {
                sink += dt * (Stunned ? 1.1f : 1.6f);
                if (Leaving) p += new Vector3(Mathf.Sign(p.x - b.x) * 5f, 0f, -2f) * dt;
                if (sink > 2.2f) { Despawn(); return; }
            }
            else
            {
                if (Sailing && Dashed(p)) return;
                Obstacle rock = RockAt(p);
                if (rock != null) { Shatter(p); return; }
                switch (step)
                {
                    case Step.Chase: p = Chase(p, b, dt); break;
                    case Step.Glow: p = Chase(p, b, dt); WindUp(b); break;
                    case Step.Dart: p = Dart(p, b); break;
                    case Step.Cling: p = Drink(b, dt); break;
                }
            }
            transform.position = new Vector3(p.x, step == Step.Cling ? Mathf.Lerp(transform.position.y, b.y, 1f - Mathf.Exp(-20f * dt)) : Water(p), p.z);
            Pose(dt, b);
        }

        // It keeps its place ahead of the bow and steers after the boat, always a little behind the turn.
        Vector3 Chase(Vector3 p, Vector3 b, float dt)
        {
            float want = Mathf.Clamp((b.x + slotX - p.x) * 2.6f, -top, top);
            speedX = Mathf.Lerp(speedX, want, 1f - Mathf.Exp(-3.2f * dt));
            p.x += speedX * dt;
            float goal = b.z + slotZ, close = Mathf.Clamp((goal - p.z) * 1.5f, -9f, 9f);
            p.z += (Tide + close) * dt;
            if (step != Step.Chase) return p;
            if (Age > ChaseTime || tries <= 0) { Leave(); return p; }
            bool near = Mathf.Abs(p.z - goal) < 1.5f && Mathf.Abs(p.x - b.x) < 3.4f;
            if (near && stepAge > 0.7f && Clinging < MaxClinging && AttackDirector.Instance != null && AttackDirector.Instance.TryBeginStrike(this))
            {
                token = true;
                Go(Step.Glow);
            }
            return p;
        }

        void WindUp(Vector3 b)
        {
            float time = Glow * RunModifiers.TelegraphMul;
            if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(transform.position, 0.3f, time - stepAge + DartTime, 1.8f);
            if (stepAge < time) return;
            dartFrom = transform.position;
            // It goes for where the boat is now: a boat that keeps turning isn't there any more.
            hold = new Vector3(b.x, 0f, b.z);
            Go(Step.Dart);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Jet, dartFrom, 0.5f);
        }

        Vector3 Dart(Vector3 p, Vector3 b)
        {
            float t = Mathf.Clamp01(stepAge / DartTime);
            p = Vector3.Lerp(dartFrom, hold, t);
            if (t < 1f) return p;
            tries--;
            float miss = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(b.x, b.z));
            bool caught = miss < 1.45f && Clinging < MaxClinging && !Boat.IsInvulnerable && Sailing;
            if (caught && BoatController.BlockHit != null && BoatController.BlockHit(this)) { Release(); Leave(); return p; }   // a shield keeps it off
            if (token && AttackDirector.Instance != null) AttackDirector.Instance.EndStrike(this);
            token = false;
            if (!caught) { Go(Step.Chase); return p; }
            place = Free(p.x - b.x);
            holds[place] = this;
            Go(Step.Cling);
            SplashFx.Play(p, 0.35f, 3f, false);
            Haptics.Play(Haptics.Kind.Light);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.SmallSplash, b, 0.8f);
            return p;
        }

        // The first free place, on the side it came to if there is one.
        static int Free(float side)
        {
            int any = 0;
            for (int i = holds.Length - 1; i >= 0; i--)
            {
                if (holds[i] != null) continue;
                any = i;
                if (Places[i].x * side > 0f) return i;
            }
            return any;
        }

        Vector3 Drink(Vector3 b, float dt)
        {
            // It takes light in sips: motes run from the lantern down to it.
            if (Time.time > nextMote)
            {
                nextMote = Time.time + 0.45f;
                AbilityFx.Motes(visual.position + Vector3.up * 0.3f, 2, new Color(1.2f, 0.8f, 0.35f), 0.35f, 0.7f, 0.2f);
            }
            if (Sailing && Boat.lightMeter != null)
                Boat.lightMeter.Spend(DrinkPerSecond * (AttackDirector.Instance != null ? AttackDirector.Instance.CreatureDamage : 1f) * dt);
            if (stepAge > ClingTime || Boat.IsAirborne) { Release(); Leave(); }
            Vector2 at = Places[place];
            hold = new Vector3(at.x * HullSide, 0f, at.y);
            return Vector3.Lerp(transform.position, b + hold, stepAge > 0.15f ? 1f : 1f - Mathf.Exp(-25f * dt));
        }

        bool Dashed(Vector3 p)
        {
            if (step != Step.Cling || !Boat.IsDashing) return false;
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 4, new Color(0.4f, 1.3f, 1.8f), 6f);
            Stun(1f, p);
            return true;
        }

        static Obstacle RockAt(Vector3 p)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.IsCreature || o.lightDamage <= 0f) continue;
                Vector3 d = o.transform.position - p;
                float r = o.radius * 0.85f + 0.3f;
                if (d.x * d.x + d.z * d.z < r * r && OrbPlacement.Solid(o)) return o;
            }
            return null;
        }

        // It breaks on the rock like a glass float, and gives back what it drank.
        void Shatter(Vector3 p)
        {
            Vector3 at = p + Vector3.up * 0.5f;
            AbilityFx.Sparks(at, 8, new Color(0.4f, 1.4f, 1.9f), 7f);
            AbilityFx.Motes(at, 6, new Color(0.3f, 0.9f, 1.2f), 0.8f, 1.6f, 0.3f);
            SplashFx.Play(p, 0.5f, 3.5f, false);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.SmallSplash, p, 1f);
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(p, 1);
            Broken++;
            Despawn();
        }

        /// <summary>How many have been led into rocks since the game started (for tests).</summary>
        public static int Broken { get; private set; }

        protected override void OnStunned(Vector3 from) { Release(); }

        void Pose(float dt, Vector3 b)
        {
            // It swims in strokes: the mantle draws in and it shoots forward with its arms trailing together, then it
            // fills again and they drift open.
            bool cling = step == Step.Cling && !Stunned && !Leaving;
            phase += dt * (step == Step.Glow ? 16f : cling ? 5f : 6.5f);
            float stroke = Mathf.Sin(phase), late = Mathf.Sin(phase - 0.9f);
            float wantSpread = 0.04f - 0.07f * late, wantCurl = 0.1f, wantReach = 1f + 0.06f * late, wantSwell = 0f;
            if (Stunned) { wantSpread = 0.2f; wantCurl = 0.16f; wantReach = 0.9f; }
            else if (step == Step.Glow) { wantSpread = 0.62f; wantCurl = 0.05f; wantReach = 0.6f; wantSwell = 0.24f; }   // arms thrown wide like a flower
            else if (step == Step.Dart) { wantSpread = 0.16f; wantCurl = 0.02f; wantReach = 1f; wantSwell = -0.16f; }    // reaching for the hull
            else if (cling) { wantSpread = 0.2f + 0.06f * stroke; wantCurl = 0.14f; wantReach = 0.62f; wantSwell = 0.08f + 0.08f * stroke; }
            float ease = 1f - Mathf.Exp(-(step == Step.Dart ? 22f : 9f) * dt);
            spread = Mathf.Lerp(spread, wantSpread, ease); curl = Mathf.Lerp(curl, wantCurl, ease); reach = Mathf.Lerp(reach, wantReach, ease); swell = Mathf.Lerp(swell, wantSwell, ease);
            body.spread = spread; body.curl = curl; body.reach = Mathf.Max(0.1f, reach); body.stroke = phase * 0.8f;
            body.Apply();

            AbilityFx.SetHalo(halo, Stunned ? Color.black : step == Step.Glow ? HaloBright * (0.8f + 0.2f * stroke) : cling ? HaloBright * 0.55f : HaloDim, 1.6f);
            float thin = 1f - 0.09f * stroke + swell, leap = step == Step.Dart ? Mathf.Sin(Mathf.Clamp01(stepAge / DartTime) * Mathf.PI) * 0.8f : 0f;
            visual.localScale = new Vector3(thin, thin, 1f + 0.09f * stroke - 0.5f * swell) * Size;
            fins.localScale = new Vector3(1f + 0.2f * late, 1f, 1f);

            Quaternion want;
            Vector3 at;
            if (cling)
            {
                // It hangs down the outside of the hull with its arms reaching up over the rail.
                float side = Places[place].x;
                at = new Vector3(side * 0.36f, 0.66f + 0.04f * stroke, -0.15f);
                want = Quaternion.LookRotation(new Vector3(side, -0.42f + 0.14f * Mathf.Sin(phase * 0.5f), -0.7f), Vector3.up) * Quaternion.Euler(0f, 0f, 14f * late);
            }
            else
            {
                // It lies along the slope of the wave it swims through, riding high enough to be seen.
                Vector3 p = transform.position;
                float rise = Water(p + Vector3.forward * 1.1f) - Water(p + Vector3.back * 1.3f);
                slope = Mathf.Lerp(slope, Mathf.Atan2(rise, 2.4f) * Mathf.Rad2Deg, 1f - Mathf.Exp(-14f * dt));
                yaw = Mathf.Lerp(yaw, speedX * 4.2f, 1f - Mathf.Exp(-8f * dt));
                at = Vector3.up * (0.46f + 0.06f * stroke + leap - sink);
                float tip = step == Step.Dart ? 24f : step == Step.Glow ? -20f : -5f + 4f * stroke;   // rearing up before it goes
                if (step == Step.Dart) { Vector3 d = p - b; yaw = Mathf.Lerp(yaw, Mathf.Atan2(d.x, Mathf.Max(0.5f, d.z)) * Mathf.Rad2Deg, 1f - Mathf.Exp(-14f * dt)); }
                want = Quaternion.Euler(tip - slope, yaw, Stunned ? sink * 90f : -speedX * 3f);
            }
            float turn = 1f - Mathf.Exp(-(cling ? 16f : 20f) * dt);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, want, turn);
            visual.localPosition = Vector3.Lerp(visual.localPosition, at, cling ? turn : 1f - Mathf.Exp(-30f * dt));
        }
    }
}
