// MoonTern: a sea bird of light that steals orbs (Lantern Bay).
//
// It never touches the boat. It glides in, picks an orb of the chain ahead, hangs over it for a beat, folds its wings
// and drops on it, and carries it off in its bill, weaving low in front of you for a few seconds. Sail under it and
// it shies, dropping the light and one more; leave it and it climbs away with it. A race for the orbs, then a chase.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class MoonTern : WildCreature
    {
        const float CarryTime = 7.5f, CatchX = 1.7f, CatchZ = 2.6f, FlySpeed = 15f;
        const float DiveFrom = 8f, HoverTime = 0.35f;   // metres from the orb where it stops to aim, and for how long

        static readonly HashSet<Orb> wanted = new HashSet<Orb>();

        Transform stolen;
        BodyMotion wings;
        MeshRenderer glow;
        Orb target;
        bool carrying;
        float carryAge, side, altitude, phase, roll;
        float weaveCentre, weaveWidth;
        float hover, dive, flare, beat, pitch;   // aiming (s), wings folded for the drop 0..1, pulling out 1..0, strength of the stroke
        Vector3 last;

        /// <summary>It has light in its bill.</summary>
        public bool Carrying { get { return carrying; } }
        public override bool IsThreatening { get { return target != null && altitude < 2.5f; } }
        protected override int StunOrbs { get { return carrying ? 2 : 1; } }

        protected override void Awake()
        {
            base.Awake();
            wings = new BodyMotion(visual.Find("Wing Left"), visual.Find("Wing Right"));
            stolen = visual.Find("Stolen Light");
            glow = AbilityFx.Halo(stolen, 5f, new Color(0.9f, 0.45f, 0.12f));
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            followWaves = 0f;
            carrying = false;
            carryAge = roll = hover = dive = flare = pitch = 0f;
            beat = 1f;
            altitude = 7f;
            visual.localScale = Vector3.one * 1.35f;
            phase = Random.value * 6f;
            side = transform.position.x < 0f ? -1f : 1f;
            last = transform.position;
            SetTarget(null);
            stolen.gameObject.SetActive(false);
        }

        protected override void OnDisable() { SetTarget(null); base.OnDisable(); }

        void SetTarget(Orb orb)
        {
            if (target != null) wanted.Remove(target);
            target = orb;
            hover = 0f;
            if (orb != null) wanted.Add(orb);
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            BoatController boat = Boat;
            if (boat == null || dt <= 0f) return;
            // The base class has just moved it with the tide: it flies in still air, so what it adds is its own speed.
            Vector3 p = transform.position, b = boat.transform.position;

            if (Stunned) { altitude = Mathf.MoveTowards(altitude, -1.5f, 4f * dt); if (altitude <= -1.4f) { Despawn(); return; } }
            else if (Leaving)
            {
                altitude += (2f + StateAge * 3f) * dt;
                p += new Vector3(side * 9f, 0f, Tide + 6f) * dt;
                if (altitude > 16f) { Despawn(); return; }
            }
            else if (carrying) p = Carry(p, b, dt);
            else p = Hunt(p, b, dt);

            transform.position = new Vector3(p.x, transform.position.y, p.z);
            Pose(dt);
        }

        Vector3 Hunt(Vector3 p, Vector3 b, float dt)
        {
            if (target != null && (!target.isActiveAndEnabled || target.isHidden || target.transform.position.z < b.z + 4f)) SetTarget(null);
            if (target == null && Age > 0.8f) SetTarget(Choose(b));
            if (Age > 14f && target == null) { Leave(); return p; }

            Vector3 goal = target != null ? target.transform.position : new Vector3(b.x + side * 7f, 0f, b.z + 20f);
            Vector3 to = goal - p; to.y = 0f;
            float d = to.magnitude;
            // It keeps up with the tide's drift and closes at its own speed on top.
            float speed = FlySpeed + (target == null ? Tide : 0f), want = 4.6f, sink = 7f;
            bool aiming = target != null && d < DiveFrom && hover < HoverTime;
            if (aiming) { hover += dt; speed = Tide; want = 5f; }   // it hangs on beating wings over the light
            else if (target != null && hover >= HoverTime) { speed = FlySpeed * 1.25f; want = Mathf.Lerp(0.6f, 4.8f, Mathf.Clamp01((d - 0.6f) / (DiveFrom - 1.5f))); sink = 14f; }
            dive = Mathf.MoveTowards(dive, target != null && !aiming && hover >= HoverTime ? 1f : 0f, dt * 6f);
            p += Vector3.ClampMagnitude(to, speed * dt);
            altitude = Mathf.MoveTowards(altitude, want, sink * dt);
            if (target != null && d < 0.8f && altitude < 1.4f) Snatch();
            return p;
        }

        Orb Choose(Vector3 b)
        {
            Orb best = null;
            float bestScore = float.MaxValue;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb o = thing as Orb;
                if (o == null || o.GetType() != typeof(Orb) || o.isHidden || o.IsGolden || wanted.Contains(o)) continue;
                Vector3 q = o.transform.position;
                float ahead = q.z - b.z;
                if (ahead < 12f || ahead > 60f) continue;
                float score = ahead + Mathf.Abs(q.x - transform.position.x) * 0.5f;
                if (score < bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        void Snatch()
        {
            Vector3 at = target.transform.position;
            Orb orb = target;
            SetTarget(null);
            orb.Despawn();
            carrying = true;
            carryAge = 0f;
            flare = 1f;
            stolen.gameObject.SetActive(true);
            weaveCentre = Mathf.Clamp(at.x, -PlayArea.HalfWidth * 0.55f, PlayArea.HalfWidth * 0.55f);
            weaveWidth = GameRandom.Encounter.Range(3.5f, 6f);
            phase = 0f;
            SplashFx.Play(at, 0.45f, 4f, false);
            SplashFx.Spray(at + Vector3.up * 0.3f, new Vector3(0f, 3.2f, Tide + 4f), 1.4f, 0.16f, 7);
            AbilityFx.Motes(at, 8, new Color(1.1f, 0.7f, 0.25f), 0.8f, 1.4f, 0.3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.SmallSplash, at, 0.9f);
        }

        // It flaunts what it took: weaving low ahead of the bow, a little nearer all the time.
        Vector3 Carry(Vector3 p, Vector3 b, float dt)
        {
            carryAge += dt;
            float ahead = Mathf.Lerp(11f, 1.5f, Mathf.SmoothStep(0f, 1f, (carryAge - 0.6f) / 3f));
            float x = weaveCentre + weaveWidth * Mathf.Sin(carryAge * 1.05f);
            p.x = Mathf.MoveTowards(p.x, x, 9f * dt);
            p.z = Mathf.MoveTowards(p.z, b.z + ahead, (Tide + 9f) * dt);
            altitude = Mathf.MoveTowards(altitude, 2.3f + 0.3f * Mathf.Sin(carryAge * 2.4f), 5f * dt);
            if (Mathf.Abs(p.x - b.x) < CatchX && Mathf.Abs(p.z - b.z) < CatchZ && !Boat.IsAirborne && Sailing) GiveBack(b);
            else if (carryAge > CarryTime) Leave();
            return p;
        }

        void GiveBack(Vector3 b)
        {
            carrying = false;
            stolen.gameObject.SetActive(false);
            Vector3 at = transform.position + Vector3.up * altitude;
            flare = 1f;
            roll += (b.x > transform.position.x ? 1f : -1f) * 75f;   // it shies away over one wing
            AbilityFx.Sparks(at, 6, new Color(1.5f, 0.9f, 0.35f), 5f);
            AbilityFx.Flare(at, 3f, new Color(1.6f, 1f, 0.4f), 0.35f);
            SeaEventDirector sea = SeaEventDirector.Instance;
            if (sea != null)
                for (int i = 0; i < 2; i++) sea.SpawnOrb(new Vector3(b.x + (i == 0 ? -0.6f : 0.6f), 0f, b.z + 8f + i * 4f));
            if (HudView.Instance != null) HudView.Instance.PopupIfQuiet("The thief drops its light!", 2f);
            Leave();
        }

        void Pose(float dt)
        {
            Vector3 p = transform.position;
            // Its heading through the air, not over the drifting sea.
            Vector3 v = (p - last) / dt + Vector3.forward * Tide * 0.6f;
            last = p;
            float bank = Stunned ? 70f : Mathf.Clamp(-v.x * 4.5f, -42f, 42f);
            roll = Mathf.Lerp(roll, bank, 1f - Mathf.Exp(-6f * dt));
            float yaw = Mathf.Atan2(v.x, Mathf.Max(3f, v.z)) * Mathf.Rad2Deg;
            dive = Mathf.MoveTowards(dive, carrying || Leaving || Stunned ? 0f : dive, dt * 9f);
            flare = Mathf.MoveTowards(flare, 0f, dt * 2.2f);
            bool aiming = target != null && hover > 0f && hover < HoverTime;
            float aim = Stunned ? 35f : flare > 0f ? -34f * flare : aiming ? -20f : Mathf.Lerp(Leaving ? -16f : -3f, 48f, dive);
            pitch = Mathf.Lerp(pitch, aim, 1f - Mathf.Exp(-11f * dt));
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(pitch, yaw, roll), 1f - Mathf.Exp(-12f * dt));

            // The stroke: slow and deep in cruise with a glide now and then, quick when it hovers, climbs or pulls out.
            float hard = Leaving || flare > 0f || aiming ? 1f : 0f;
            float glide = hard > 0f || carrying ? 1f : Mathf.SmoothStep(0.15f, 1f, 0.5f + 1.2f * Mathf.Sin(Age * 1.3f + Seed));
            beat = Mathf.Lerp(beat, Stunned || dive > 0.3f ? 0f : glide, 1f - Mathf.Exp(-6f * dt));
            phase += dt * Mathf.Lerp(carrying ? 8f : 6.5f, 14f, hard);
            float down = Mathf.Sin(phase), late = Mathf.Sin(phase - 1.15f);
            wings.flap = Stunned ? 0.7f : Mathf.Lerp(0.14f + 0.5f * beat * down, 0.3f, dive) + 0.45f * flare;
            wings.bend = Stunned ? 0.25f : Mathf.Lerp(-0.12f + 0.42f * beat * late, -0.1f, dive);   // the tips follow late, so the wing rolls through its stroke
            wings.fold = Stunned ? 0.5f : 0.95f * dive - 0.18f * flare + 0.16f * beat * Mathf.Max(0f, Mathf.Cos(phase));
            wings.Apply();
            // Each downstroke lifts the body a little.
            visual.localPosition = Vector3.up * (altitude - 0.1f * beat * down);
        }
    }
}
