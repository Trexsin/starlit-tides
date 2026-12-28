// StormOarfish: ribbons of silver that hold lightning between them (Storm Reach).
//
// Three rear up in a row across the lane and lightning jumps from crown to crown. Each of the two spans burns for
// half a beat and then goes dark, turn about, so one of them opens as the other closes: read the beat, pick the
// span and ease the throttle to arrive in the dark. Before it strikes a fish draws its head back and sparks run
// along the span; then it throws its head forward and the forks come down to the water. Its coils never stop
// running back along it. Light puts a fish under, and the lightning it held with it.

using UnityEngine;

namespace StarlitTides
{
    public class StormOarfish : WildCreature
    {
        const float Period = 2.3f, Lit = 0.55f, WarnShare = 0.13f;   // of each beat: burning, and sparking just before
        const float RiseAhead = 82f, RiseTime = 1.7f, Under = 8.5f, BodyHalf = 0.8f, BodyLength = 13f;

        StormOarfish next;         // the one to its right: this fish draws the span between them
        float darkAt;              // a moment this span is in the middle of its dark
        Transform crown, span;
        GameObject[] bolts;
        MeshRenderer halo;
        float risen, sway, charge, thrown, nextSpark;
        BodyMotion body;
        StormOarfish before;       // the one to its left, whose span ends at this crown
        Vector3 crownRest;
        readonly System.Collections.Generic.List<Transform> eyes = new System.Collections.Generic.List<Transform>();
        Vector3[] eyeRest;
        MeshRenderer pool;         // the light of the span on the water
        bool wasLit;
        int shape;
        float nextShape;

        public override bool Stunnable { get { return base.Stunnable && risen > 0.4f; } }
        public override bool IsThreatening { get { return Stunnable && Boat != null && transform.position.z - Boat.transform.position.z < 35f && transform.position.z > Boat.transform.position.z - 2f; } }
        protected override int StunOrbs { get { return 2; } }
        bool Holding { get { return risen > 0.95f && !Stunned && !Leaving && isActiveAndEnabled; } }
        Vector3 Crown { get { return crown.position; } }

        protected override void Awake()
        {
            base.Awake();
            crown = visual.Find("Crown");
            crownRest = crown.localPosition;
            body = new BodyMotion(visual);
            foreach (Transform t in visual) if (t.name == "Eye") eyes.Add(t);
            eyeRest = new Vector3[eyes.Count];
            for (int i = 0; i < eyeRest.Length; i++) eyeRest[i] = eyes[i].localPosition;
            span = new GameObject("Span").transform;
            span.SetParent(transform, false);
            bolts = new GameObject[3];
            for (int i = 0; i < bolts.Length; i++) bolts[i] = ObstacleKit.Lightning(span, 11 + i * 7);
            halo = AbilityFx.Halo(crown, 3f, HaloDim);
            pool = AbilityFx.Halo(transform, 1f, Color.black);
            pool.transform.localScale = new Vector3(22f, 5f, 1f);
            pool.enabled = false;
        }

        static readonly Color HaloDim = new Color(0.12f, 0.22f, 0.5f), HaloBright = new Color(0.45f, 0.75f, 1.5f);

        protected override void OnSpawned()
        {
            base.OnSpawned();
            visual.localRotation = Quaternion.Euler(0f, 180f, 0f);   // it faces the boat, its body trailing away behind it
            visual.localPosition = Vector3.down * Under;
            followWaves = 0.35f;
            despawnZ = -30f;
            risen = 0f;
            wasLit = false;
            sway = Random.value * 6f;
            next = before = null;
            charge = thrown = nextSpark = 0f;
            HideBolts();
            AbilityFx.SetHalo(halo, HaloDim);
        }

        /// <summary>Holds lightning to 'right' (null: the last of the row). The span is dark at the time 'dark', and every beat from then.</summary>
        public void Hold(StormOarfish right, float dark) { next = right; darkAt = dark; if (right != null) right.before = this; }

        // How near this fish is to striking with either span (0..1), and whether one has just struck.
        float Gathering(out bool struck)
        {
            struck = false;
            float most = 0f;
            for (int i = 0; i < 2; i++)
            {
                StormOarfish of = i == 0 ? this : before;
                if (of == null || of.next == null || !of.Holding || !of.next.Holding) continue;
                float beat = of.Beat(Time.time);
                most = Mathf.Max(most, Mathf.Clamp01((beat - (1f - WarnShare * 1.6f)) / (WarnShare * 1.6f)));
                if (beat < 0.12f) struck = true;
            }
            return most;
        }

        /// <summary>Half a beat: the other span's dark falls this much later.</summary>
        public const float HalfBeat = Period * 0.5f;

        // 0..1 through the beat; it starts as the lightning strikes.
        float Beat(float time) { return Mathf.Repeat((time - darkAt) / Period + Lit + (1f - Lit) * 0.5f, 1f); }

        /// <summary>Whether this span burns at that time (if both fish are still up).</summary>
        public bool Burns(float time) { return next != null && Beat(time) < Lit; }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            BoatController boat = Boat;
            if (boat == null) return;
            Vector3 b = boat.transform.position, p = transform.position;
            bool up = !Stunned && !Leaving && p.z < b.z + RiseAhead;
            if (up && risen <= 0f) Surface(p);
            risen = Mathf.MoveTowards(risen, up ? 1f : 0f, dt / RiseTime);
            if ((Stunned || Leaving) && risen <= 0f) { HideBolts(); Despawn(); return; }

            float ease = 1f - (1f - risen) * (1f - risen);
            float t = Time.time + sway;
            visual.localPosition = new Vector3(0f, -Under * (1f - ease) + 0.18f * Mathf.Sin(t * 1.3f), 0f);
            visual.localRotation = Quaternion.Euler(Stunned ? 18f * (1f - risen) : 1.5f * Mathf.Sin(t * 0.9f), 180f + 5f * Mathf.Sin(t * 0.7f), Stunned ? 40f * (1f - risen) : 2f * Mathf.Sin(t * 1.1f));

            // The neck sways; it draws back as the charge gathers and whips forward as it lets go.
            bool struck;
            float gather = Gathering(out struck);
            charge = Mathf.Lerp(charge, struck ? 0f : gather, 1f - Mathf.Exp(-14f * dt));
            thrown = Mathf.MoveTowards(thrown, struck ? 1f : 0f, dt * (struck ? 12f : 2.2f));
            body.lean = Stunned ? new Vector2(1.4f, 0.6f) * (1f - risen) : new Vector2(0.45f * Mathf.Sin(t * 1.05f), 0.3f * Mathf.Sin(t * 0.8f) - 1.1f * charge + 0.9f * thrown);
            body.Apply();
            Vector3 lean = new Vector3(body.lean.x, 0f, body.lean.y);
            crown.localPosition = crownRest + lean;
            for (int i = 0; i < eyeRest.Length; i++) eyes[i].localPosition = eyeRest[i] + lean * Mathf.Pow(Mathf.Clamp01((eyeRest[i].y - 0.5f) / 4.2f), 2f);   // (as the shader bends the neck)
            if (charge > 0.2f && Time.time > nextSpark && p.z < b.z + 60f)
            {
                nextSpark = Time.time + 0.09f;
                AbilityFx.Sparks(Crown, 2, HaloBright, 3f, 0.6f, 0.13f);
            }

            Lightning(b, p);
            float dz = b.z - p.z;
            if (risen > 0.6f && !Stunned && Mathf.Abs(b.x - p.x) < BodyHalf && dz > -2f && dz < BodyLength && Sailing && !boat.IsAirborne) boat.TakeHit(this);
        }

        void Surface(Vector3 p)
        {
            SplashFx.Play(new Vector3(p.x, Water(p), p.z), 1.6f, 6f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.ArmRise, p, 0.8f);
        }

        void Lightning(Vector3 b, Vector3 p)
        {
            bool live = next != null && Holding && next.Holding && p.z > b.z - 12f;
            float beat = live ? Beat(Time.time) : 1f;
            bool lit = live && beat < Lit, sparks = live && beat > 1f - WarnShare;
            AbilityFx.SetHalo(halo, Color.Lerp(HaloDim, HaloBright, Mathf.Max(charge, lit ? 1f : 0f)));
            if (!lit && !sparks) { HideBolts(); wasLit = false; return; }

            // The bolt jumps to a new shape many times a second.
            Vector3 from = Crown, to = next.Crown, along = to - from;
            span.position = (from + to) * 0.5f;
            span.rotation = Quaternion.FromToRotation(Vector3.right, along.normalized);
            if (Time.time >= nextShape) { nextShape = Time.time + 0.06f; shape = (shape + Random.Range(1, bolts.Length)) % bolts.Length; }
            // It strikes thick, burns, and thins out before it goes dark.
            float thick = lit ? (beat < 0.05f ? 1.7f : Mathf.Lerp(1.05f, 0.5f, Mathf.InverseLerp(Lit * 0.75f, Lit, beat))) : 0.22f;
            for (int i = 0; i < bolts.Length; i++)
            {
                bool on = i == shape && (lit || Mathf.Sin(Time.time * 60f) > 0f);
                if (bolts[i].activeSelf != on) bolts[i].SetActive(on);
                // Only a full strike reaches down to the water; the sparks before it stay up on the span.
                bolts[i].transform.localScale = new Vector3(along.magnitude, lit ? Mathf.Clamp(span.position.y - Water(span.position), 3f, 7f) / 5.1f : 0.22f, 1f);
                bolts[i].transform.GetChild(1).gameObject.SetActive(thick > 0.8f);   // the wide glow goes first: it is about to let up
            }
            Burning(lit, thick, b, p);
            if (lit && !wasLit)
            {
                AbilityFx.Sparks(from, 6, HaloBright, 6f, 0.4f, 0.2f);
                AbilityFx.Sparks(to, 6, HaloBright, 6f, 0.4f, 0.2f);
                AbilityFx.Flare(from, 3.4f, HaloBright, 0.2f);
                AbilityFx.Flare(to, 3.4f, HaloBright, 0.2f);
                if (AudioManager.Instance != null && p.z < b.z + 70f) AudioManager.Instance.PlayCue(AudioManager.SeaCue.RingFlash, span.position, 0.7f);
            }
            wasLit = lit;

            float left = p.x + 0.7f, right = next.transform.position.x - 0.7f;
            bool inside = b.x > left && b.x < right;
            if (lit && inside && Mathf.Abs(b.z - p.z) < 0.7f && Sailing && !Boat.IsAirborne) Boat.TakeHit(this);

            // The sign shows while the boat is due to meet this span burning.
            float seconds = (p.z - b.z) / Tide;
            if (inside && seconds > 0f && Burns(Time.time + seconds) && AttackDirector.Instance != null)
                AttackDirector.Instance.Warn(new Vector3(b.x, 0f, p.z), 0.4f, seconds, Mathf.Min(b.x - left, right - b.x) + 1.4f);
        }

        // Where the forks meet the sea it spits, and the water between the two lights up.
        void Burning(bool lit, float thick, Vector3 b, Vector3 p)
        {
            if (pool.enabled != lit) pool.enabled = lit;
            if (!lit) return;
            Vector3 middle = span.position;
            middle.y = Water(middle) + 0.3f;
            pool.transform.position = middle;
            AbilityFx.SetHalo(pool, new Color(0.1f, 0.24f, 0.75f) * thick * (0.8f + 0.2f * Mathf.Sin(Time.time * 47f)), 2.5f);
            if (Time.time < nextSpark || p.z > b.z + 55f) return;
            nextSpark = Time.time + 0.06f;
            Vector3 at = Vector3.Lerp(Crown, next.Crown, Random.value);
            at.y = Water(at) + 0.1f;
            AbilityFx.Sparks(at, 2, HaloBright, 3.5f, 0.9f, 0.14f);
        }

        void HideBolts()
        {
            if (pool != null) pool.enabled = false;
            foreach (GameObject g in bolts) if (g.activeSelf) g.SetActive(false);
        }

        protected override void OnStunned(Vector3 from)
        {
            HideBolts();
            SplashFx.Play(new Vector3(transform.position.x, Water(transform.position), transform.position.z), 1.2f, 5f);
        }
    }
}
