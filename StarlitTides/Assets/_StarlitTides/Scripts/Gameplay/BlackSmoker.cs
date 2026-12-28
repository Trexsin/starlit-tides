// BlackSmoker: old chimneys on a ridge, and the vent at their foot (Kraken Hollow).
//
// A row of them bars most of the lane. The vents blow in turn along the row: the next one glows and the water over it
// boils higher and higher, then a jet of steam bursts out of it. Sail onto one that is blowing and it throws the boat over the rocks; onto a dark one, and
// the chimneys are right behind it. Or steer for the open water at the end of the row.

using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    public class BlackSmoker : Obstacle
    {
        /// <summary>The vent lies this far in front of its chimneys.</summary>
        public const float MouthAhead = 4.2f;
        public const float Beat = 1.15f;
        const float Catch = 1.9f, Blow = Beat * 1.2f, JetHeight = 7.5f;
        const float FlightTime = 1.35f, FlightHeight = 6.4f;

        static readonly Color Ember = new Color(1.1f, 0.4f, 0.1f);

        Transform mouth, jet, steam;
        MeshRenderer glowLow, glowHigh;
        float start, power, over, nextBubble;   // over: how far the jet shoots past its height as it breaks out
        int index, count = 1;
        bool wasBlowing;

        /// <summary>Raised when a vent throws the boat.</summary>
        public static event System.Action OnToss;

        protected override bool TracksApproach { get { return power <= 0f; } }

        protected override void Awake()
        {
            SphereCollider c = new GameObject("Rock").AddComponent<SphereCollider>();
            c.transform.SetParent(transform, false);
            c.center = new Vector3(0.1f, 0.6f, 0f); c.radius = 1.55f; c.isTrigger = true;
            base.Awake();
            mouth = visual.Find("Mouth"); jet = mouth.Find("Jet"); steam = mouth.Find("Steam");
            glowLow = AbilityFx.Halo(mouth, 5f, Color.black);
            glowHigh = AbilityFx.Halo(mouth, 2f, Color.black);
            glowHigh.transform.localPosition += Vector3.up * 0.3f;
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.identity;
            // Each cluster is turned its own way; the vent stays in front, toward the boat.
            Transform rock = visual.Find("Chimneys"), embers = visual.Find("Embers");
            Quaternion turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            rock.localRotation = turn; embers.localRotation = turn;
            followWaves = 0.1f;
            power = over = nextBubble = 0f;
            wasBlowing = false;
            Begin(0, 1, Time.time);
        }

        /// <summary>Its place in the row: number 'place' of 'of', the round starting at 'from'.</summary>
        public void Begin(int place, int of, float from) { index = place; count = Mathf.Max(1, of); start = from; }

        // Seconds since this vent's turn began (negative: until it does).
        float Turn(float time)
        {
            float round = count * Beat, t = Mathf.Repeat(time - start - index * Beat, round);
            return t > round - Beat ? t - round : t;
        }

        /// <summary>Whether it blows at that time.</summary>
        public bool Blows(float time) { float t = Turn(time); return t >= 0f && t < Blow; }
        public Vector3 Mouth { get { return mouth.position; } }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            float turn = Turn(Time.time);
            bool blowing = turn >= 0f && turn < Blow;
            float glow = blowing ? 1f : turn < 0f ? Mathf.Clamp01(1f + turn / Beat) : 0f;
            power = Mathf.MoveTowards(power, blowing ? 1f : 0f, dt * (blowing ? 7f : 3f));

            Vector3 m = mouth.position;
            m.y = AbilitySystem.WaterHeight(m) + 0.05f;
            mouth.position = m;
            float pulse = glow * (0.85f + 0.15f * Mathf.Sin(Time.time * 16f));
            AbilityFx.SetHalo(glowLow, Ember * (0.6f * pulse), 2f);
            AbilityFx.SetHalo(glowHigh, Ember * pulse, 2f);
            // The boil: small and slow at first, then quick and tall; while it blows, spray thrown out all round its foot.
            if (glow > 0.15f && Time.time > nextBubble && BoatController.Instance != null && m.z < BoatController.Instance.transform.position.z + 55f)
            {
                nextBubble = Time.time + (blowing ? 0.07f : Mathf.Lerp(0.28f, 0.07f, glow));
                Vector2 round = Random.insideUnitCircle;
                Vector3 at = m + new Vector3(round.x, 0.1f, round.y) * 0.9f;
                if (blowing) SplashFx.Spray(at, new Vector3(round.x * 5f, 3.5f, round.y * 5f), 0.8f, 0.2f, 3);
                else SplashFx.Spray(at, new Vector3(round.x, 1.5f + 3f * glow, round.y), 0.5f, 0.1f + 0.1f * glow, 2);
            }
            bool shown = power > 0.02f;
            if (jet.gameObject.activeSelf != shown) { jet.gameObject.SetActive(shown); steam.gameObject.SetActive(shown); }
            if (blowing && !wasBlowing) over = 1f;
            over = Mathf.MoveTowards(over, 0f, dt * 2.4f);
            if (shown)
            {
                // It bursts out narrow and too high, settles, and throbs; at the end it sinks and spreads.
                float tall = power * (1f + 0.35f * over * over + 0.05f * Mathf.Sin(Time.time * 19f)), thick = blowing ? 1f - 0.35f * over : 1.25f - 0.25f * power;
                jet.localScale = new Vector3(thick, JetHeight * tall, thick);
                float cloud = blowing ? 0.75f + 0.25f * power : 1.35f - 0.35f * power;
                steam.localScale = new Vector3(cloud, JetHeight * 1.05f * tall, cloud);
            }
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            if (blowing && !wasBlowing && m.z < boat.transform.position.z + 60f)
            {
                SplashFx.Play(m, 0.9f, 6f, false);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Jet, m, 0.9f);
            }
            wasBlowing = blowing;
            Vector3 off = boat.transform.position - m; off.y = 0f;
            if (blowing && off.magnitude < Catch && !boat.IsAirborne && boat.Lift <= 0f && GameManager.Instance != null && GameManager.Instance.IsPlaying) Toss(boat);
        }

        static void Toss(BoatController boat)
        {
            EncounterDirector host = EncounterDirector.Instance;
            if (host == null) return;
            boat.TakeOff(FlightTime + 0.1f);
            host.StartCoroutine(Fly(boat));
            SplashFx.Play(boat.transform.position, 1.6f, 7f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, boat.transform.position, 0.9f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.16f);
            if (OnToss != null) OnToss();
        }

        // Up on the jet and down again further on. It comes down a little later if there is rock right below.
        static IEnumerator Fly(BoatController boat)
        {
            float age = 0f, set = 0f, held = 0f;
            while (age < FlightTime)
            {
                yield return null;
                GameManager game = GameManager.Instance;
                if (boat == null) yield break;
                if (game == null || game.State == GameState.GameOver || game.State == GameState.Menu) { boat.Lift = 0f; yield break; }
                if (!Mathf.Approximately(boat.Lift, set)) yield break;   // a whale has it now
                float dt = Time.deltaTime;
                age += dt;
                if (age > FlightTime * 0.8f && held < 0.8f && RockBelow(boat.transform.position)) { age -= dt; held += dt; boat.TakeOff(FlightTime - age + 0.1f); }
                float s = Mathf.Clamp01(age / FlightTime) * 2f - 1f;
                set = FlightHeight * (1f - s * s);
                boat.Lift = set;
            }
            boat.Lift = 0f;
            boat.GrantInvulnerability(0.35f);
            Vector3 at = boat.transform.position;
            at.y = AbilitySystem.WaterHeight(at);
            SplashFx.Play(at, 1.2f, 5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, at, 1f);
        }

        static bool RockBelow(Vector3 p)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.IsCreature || o.lightDamage <= 0f) continue;
                Vector3 d = o.transform.position - p;
                if (Mathf.Abs(d.x) < o.radius + 0.9f && d.z > -o.radius - 0.8f && d.z < o.radius + 4.5f && OrbPlacement.Solid(o)) return true;
            }
            return false;
        }
    }
}
