// FlyingFish: a curtain of flying fish crossing the lane (Sunset Channel).
//
// A long shoal glides over the water from one side to the other, wing to wing, with a single gap in it. The gap
// travels with the fish, so the place to be is where it will be when the row reaches the boat, not where it is.
// Light scares the fish near it down and opens a second way through.
//
// The whole row is one creature. Its own position follows the boat along the row, so whatever looks for it (the
// caution sign, abilities) finds the part that matters.

using UnityEngine;

namespace StarlitTides
{
    public class FlyingFish : WildCreature
    {
        /// <summary>Fish in one curtain.</summary>
        public const int Count = 24;
        // Size of a fish by the boat against its model (2 m long, 4 m across the wings). Far off they are drawn at
        // full size, or the row and its gap couldn't be made out in time.
        const float Size = 0.62f, SmallWithin = 14f, FullBeyond = 34f;
        const float Spacing = 1.75f, Half = 26f, RiseAhead = 62f, HitX = 1.05f, HitZ = 1f;

        float gapWidth, gapAtBoat, speed;   // speed: along the row, + is to the right
        Transform[] fish;
        readonly float[] up = new float[Count];      // how far each has risen, 0..1
        readonly bool[] scared = new bool[Count];
        readonly bool[] wet = new bool[Count];       // under the surface last frame
        Transform[] wings;
        float height, nextStun, nextSplash;
        bool passed;

        public override bool Stunnable { get { return !Leaving && Time.time >= nextStun && height > 0.3f; } }
        public override bool IsThreatening { get { return !Leaving && height > 0.5f && SecondsAway < 2.5f; } }
        protected override int StunOrbs { get { return 2; } }

        float SecondsAway { get { return Boat != null ? (transform.position.z - Boat.transform.position.z) / Tide : 9f; } }

        protected override void Awake()
        {
            base.Awake();
            fish = new Transform[visual.childCount];
            wings = new Transform[fish.Length];
            for (int i = 0; i < fish.Length; i++) { fish[i] = visual.GetChild(i); wings[i] = fish[i].Find("Wings"); }
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            followWaves = 0f;
            passed = false;
            height = nextStun = 0f;
            for (int i = 0; i < Count; i++) { up[i] = 0f; scared[i] = false; wet[i] = true; }
            Begin(0f, 7f, 4f);
        }

        /// <summary>The gap, 'width' metres wide, will be at 'x' when the row reaches the boat, travelling at 'along' m/s.</summary>
        public void Begin(float x, float width, float along)
        {
            gapAtBoat = x; gapWidth = width; speed = along;
        }

        // Where the middle of the gap is this many seconds before the row reaches the boat.
        float GapX(float secondsAway) { return gapAtBoat - speed * secondsAway; }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            BoatController boat = Boat;
            if (boat == null) return;
            Vector3 b = boat.transform.position, p = transform.position;
            p.x = Mathf.Clamp(b.x, -Half, Half);
            transform.position = p;
            float away = SecondsAway;
            float gap = GapX(away);
            if (p.z < b.z - 2.5f) passed = true;
            if (p.z < b.z - 13f) { Despawn(); return; }
            bool flying = !passed && !Leaving && p.z < b.z + RiseAhead;
            height = Mathf.MoveTowards(height, flying ? 1f : 0f, dt * 1.4f);
            if (Leaving && height <= 0f) { Despawn(); return; }

            // The fish fill the row from one edge of the gap round to the other.
            float fill = Half * 2f - gapWidth, step = fill / (Count - 1);
            float dir = Mathf.Sign(speed);
            bool hit = false;
            float t = Time.time;
            Vector3 size = Vector3.one * Mathf.Lerp(Size, 1f, Mathf.InverseLerp(SmallWithin, FullBeyond, p.z - b.z));
            for (int i = 0; i < fish.Length; i++)
            {
                float x = Mathf.Repeat(gap + gapWidth * 0.5f + step * i + Half, Half * 2f) - Half;
                bool down = scared[i] || !flying;
                up[i] = Mathf.MoveTowards(up[i], down ? 0f : 1f, dt * (scared[i] ? 3f : 1.6f));
                float edge = Mathf.Clamp01((Half - Mathf.Abs(x)) / 2.5f);   // they leap out at one side and dive at the other
                // Each skims and soars in its own time: tail in the water at the bottom of its glide, a metre and a half up at the top.
                float hop = t * (2.3f + 0.35f * Mathf.Sin(i * 7.7f)) + i * 2.4f, sin = Mathf.Sin(hop), rise = Mathf.SmoothStep(0f, 1f, up[i]) * edge;
                float y = Mathf.Lerp(-1.6f, 0.8f + 0.6f * sin, rise);
                Vector3 at = new Vector3(x, 0f, p.z + 0.55f * Mathf.Sin(i * 2.4f));
                bool shown = y > -1.5f, under = y < 0.1f;
                float sea = Water(at);
                y += sea;
                if (fish[i].gameObject.activeSelf != shown) fish[i].gameObject.SetActive(shown);
                if (!shown) continue;
                fish[i].localScale = size;
                // Nose up as it breaks out and climbs, down as it falls; it banks a little toward where it drifts.
                float leaving = rise < 0.95f && !down ? 26f * (1f - rise) : 0f;
                fish[i].SetPositionAndRotation(new Vector3(x, y, at.z), Quaternion.Euler(-24f * Mathf.Cos(hop) * rise - leaving + (down ? 38f * (1f - up[i] * 0.5f) : 0f), dir * (100f + 9f * Mathf.Sin(hop * 0.43f)), 15f * Mathf.Sin(hop * 0.61f + i)));
                // Wings stay folded along the body in the water and snap open in the air.
                float open = Mathf.SmoothStep(0.25f, 1f, (rise - 0.35f) / 0.4f);
                wings[i].localScale = new Vector3(open, 1f, 1f);
                if (under != wet[i])
                {
                    wet[i] = under;
                    if (p.z < b.z + 55f && t > nextSplash) { nextSplash = t + 0.05f; SplashFx.Play(new Vector3(x, sea, at.z), 0.32f, 3.4f, false); }
                }
                if (up[i] * edge > 0.6f && Mathf.Abs(x - b.x) < HitX && Mathf.Abs(p.z - b.z) < HitZ) hit = true;
                // The tail cuts the water at the bottom of the glide and throws a thread of spray behind it.
                if (flying && t > nextSplash && sin < -0.86f && edge > 0.5f && p.z < b.z + 45f)
                {
                    nextSplash = t + 0.07f;
                    SplashFx.Spray(new Vector3(x - dir * 0.6f * Size, sea + 0.1f, at.z), new Vector3(-dir * 1.5f, 2.2f, 0f), 0.7f, 0.13f, 3);
                }
            }
            if (hit && Sailing && !boat.IsAirborne) boat.TakeHit(this);
            if (flying && !passed) Warn(b, gap, away);
        }

        // The sign shows only while the boat is on course for the fish.
        void Warn(Vector3 b, float gap, float away)
        {
            if (AttackDirector.Instance == null || away <= 0f) return;
            float half = gapWidth * 0.5f - HitX, off = Mathf.Abs(b.x - gapAtBoat);
            if (off <= half) return;
            foreach (Transform f in fish)
                if (f.gameObject.activeSelf && Mathf.Abs(f.position.x + speed * away - b.x) < HitX + 0.4f)
                {
                    AttackDirector.Instance.Warn(new Vector3(b.x, 0f, transform.position.z), 0.4f, away, off - half);
                    return;
                }
        }

        // Light doesn't stop the shoal: the fish round it dive, and the row goes on with a hole in it.
        public override void Stun(float seconds, Vector3 from)
        {
            if (!Stunnable || !isActiveAndEnabled) return;
            nextStun = Time.time + 2.5f;
            float centre = Boat != null ? Boat.transform.position.x : from.x, away = Mathf.Max(0f, SecondsAway);
            for (int i = 0; i < fish.Length; i++)
                if (Mathf.Abs(fish[i].position.x + speed * away - centre) < 4.5f) scared[i] = true;
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(transform.position, StunOrbs);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, transform.position, 0.7f);
        }

        /// <summary>A boat this wide can pass the row at x when it gets there (for tests).</summary>
        public bool OpenAtArrival(float x) { return Mathf.Abs(x - gapAtBoat) < gapWidth * 0.5f - HitX; }
        /// <summary>Where the gap will be when the row reaches the boat.</summary>
        public float GapAtArrival { get { return gapAtBoat; } }
    }
}
