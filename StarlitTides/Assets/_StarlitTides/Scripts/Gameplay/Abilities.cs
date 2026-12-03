// Abilities: the six light abilities run by AbilitySystem.
//
// Each has 5 ranks (Cards.cs describes them). Numbers per rank are listed
// with R(rank1, ..., rank5). They tick on game time, so they freeze with the
// level-up screen and the pause menu. At rank 5, with its partner blessing,
// each can evolve (Evolved), which changes how it works:
//
//   Lantern Flare -> Supernova       15 m nova, 3 s stun, gives back 10% light
//   Wisp Orbit    -> Constellation   six wisps joined by stunning threads of light
//   Starcall      -> Meteor Shower   two stars, faster; during Starburst stars rain
//   Bubble Shield -> Nautilus Shell  two charges; a block bursts into a flare
//   Moonbeam      -> Full Moon       two wider beams sweep in from both sides
//   Glow Trail    -> Comet Tail      a constant plankton wake; bigger, longer dash trails

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public abstract class Ability
    {
        protected readonly AbilitySystem sys;
        protected Ability(AbilitySystem system) { sys = system; }

        public abstract string Id { get; }
        public int Rank { get; private set; }
        public float LastFired { get; protected set; } = -99f;
        /// <summary>Its evolution card is held (AbilitySystem sets this).</summary>
        public bool Evolved;

        protected float wait;       // seconds until it can fire again
        protected float cooldown;   // full cooldown at this rank

        /// <summary>0 just fired, 1 ready.</summary>
        public virtual float Ready01 { get { return cooldown <= 0f ? 1f : Mathf.Clamp01(1f - wait / cooldown); } }

        public void SetRank(int rank)
        {
            if (rank == Rank) return;
            int old = Rank;
            Rank = rank;
            if (old == 0 && rank > 0) { wait = 0.8f; OnGained(); }
            if (rank == 0) { Hide(); OnLost(); }
        }

        protected virtual void OnGained() { }
        protected virtual void OnLost() { }

        public abstract void Tick(float dt, bool playing, BoatController boat);
        public virtual void Hide() { }
        public virtual void OnDash(BoatController boat) { }
        public virtual bool TryBlock(Obstacle obstacle) { return false; }

        /// <summary>The value for the current rank.</summary>
        protected float R(params float[] perRank) { return perRank[Mathf.Clamp(Rank - 1, 0, perRank.Length - 1)]; }

        protected static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    }

    // ------------------------------------------------------------------------ Lantern Flare
    // When something comes close, the lantern flares: a bubble of light bursts
    // out of the boat and stuns everything inside it.
    public class LanternFlare : Ability
    {
        public LanternFlare(AbilitySystem s) : base(s) { }
        public override string Id { get { return "lantern_flare"; } }

        static readonly Color Warm = new Color(2.4f, 1.6f, 0.65f);
        static readonly Color Nova = new Color(3.2f, 2.8f, 1.9f);
        GameObject burst;
        Material mat;
        Light light;
        float burstT = -1f;

        float Radius { get { return Evolved ? 15f : R(5f, 5.5f, 6f, 6.5f, 7.5f); } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(7f, 6.5f, 6f, 5.5f, 5f);
            Vector3 p = boat.transform.position;
            if (playing) wait -= dt;
            // Supernova reaches far, but only spends itself early on a creature that is attacking.
            bool reason = Evolved
                ? AbilitySystem.AnyCreatureWithin(p, 4f) || AbilitySystem.NearestCreature(p, Radius, true) != null
                : AbilitySystem.AnyCreatureWithin(p, Radius);
            if (playing && wait <= 0f && reason) Fire(p);

            if (burstT >= 0f)
            {
                burstT += dt / 0.4f;
                float t = Mathf.Clamp01(burstT);
                burst.transform.position = new Vector3(p.x, AbilitySystem.WaterHeight(p), p.z);
                burst.transform.localScale = Vector3.one * Mathf.Lerp(1f, Radius * 2f, EaseOut(t));
                mat.SetFloat(AbilitySystem.FadeId, Mathf.Pow(1f - t, 1.5f));
                light.intensity = 7f * (1f - t);
                if (burstT >= 1f) { burstT = -1f; burst.SetActive(false); }
            }
        }

        void Fire(Vector3 p)
        {
            wait = cooldown;
            LastFired = Time.time;
            int stunned = AbilitySystem.StunAround(p, Radius, Evolved ? 3f : R(1.5f, 1.7f, 1.9f, 2.2f, 2.5f));
            if (burst == null)
            {
                mat = sys.Glow(Warm, 0.05f, 2.4f, 3f, 0f, 0.2f);
                burst = sys.Shape("Lantern Flare", mat);
                light = sys.PointLight(burst, new Color(1f, 0.8f, 0.5f), 14f, 0f);
            }
            mat.SetColor("_Color", Evolved ? Nova : Warm);
            if (Evolved)
            {
                // Supernova: the whole sea flashes, and the burst feeds the lantern.
                GameManager game = GameManager.Instance;
                if (stunned > 0 && game != null && game.lightMeter != null) game.lightMeter.Add(0.1f);
                if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.3f, 0.45f);
            }
            light.range = Radius * 2.2f;
            burst.SetActive(true);
            burstT = 0f;
            AbilitySystem.Ripple(p, Radius, 3.5f, 0.8f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);
        }

        public override void Hide()
        {
            if (burst != null) burst.SetActive(false);
            burstT = -1f;
        }
    }

    // ------------------------------------------------------------------------ Wisp Orbit
    // Wisps of light circle the boat. A wisp that touches a creature stuns it,
    // dims, and takes a moment to glow again.
    public class WispOrbit : Ability
    {
        public WispOrbit(AbilitySystem s) : base(s) { }
        public override string Id { get { return "wisp_orbit"; } }

        static readonly Color Cool = new Color(0.6f, 1.7f, 2.4f);

        class Wisp
        {
            public GameObject go;
            public Material mat;
            public Light light;
            public float recharge;
        }

        readonly List<Wisp> wisps = new List<Wisp>();
        readonly List<LineRenderer> threads = new List<LineRenderer>();
        readonly Dictionary<Obstacle, float> threadHits = new Dictionary<Obstacle, float>();
        readonly List<Obstacle> targets = new List<Obstacle>();
        Material threadMat;
        float angle;

        int Count { get { return Evolved ? 6 : Mathf.RoundToInt(R(1f, 2f, 2f, 3f, 3f)); } }

        public override float Ready01
        {
            get
            {
                int n = Mathf.Min(Count, wisps.Count);
                if (n == 0) return 1f;
                int ready = 0;
                for (int i = 0; i < n; i++) if (wisps[i].recharge <= 0f) ready++;
                return ready / (float)n;
            }
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 1.2f : R(3f, 2.8f, 2.5f, 2.2f, 1.8f);
            int count = Count;
            while (wisps.Count < count)
            {
                Wisp w = new Wisp();
                w.mat = sys.Glow(Cool, 1.6f, 0.9f, 1.5f, 0f, 0.4f);
                w.go = sys.Shape("Wisp", w.mat);
                w.light = sys.PointLight(w.go, new Color(0.6f, 0.9f, 1f), 4.5f, 1.6f);
                WaterDisturber glow = w.go.AddComponent<WaterDisturber>();
                glow.radius = 1.4f; glow.strength = 1f; glow.maxHeightAboveWater = 2.5f;
                wisps.Add(w);
            }

            angle += (Evolved ? 120f : R(150f, 165f, 180f, 195f, 210f)) * dt;
            float orbit = Evolved ? 3.8f : Rank >= 4 ? 3.2f : 2.8f;
            float stun = R(1.2f, 1.4f, 1.6f, 1.8f, 2f);
            Vector3 b = boat.transform.position;
            for (int i = 0; i < wisps.Count; i++)
            {
                Wisp w = wisps[i];
                if (i >= count) { w.go.SetActive(false); continue; }
                w.go.SetActive(true);
                float a = (angle + i * 360f / count) * Mathf.Deg2Rad;
                Vector3 p = b + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbit;
                p.y = AbilitySystem.WaterHeight(p) + 0.9f + Mathf.Sin(Time.time * 2.3f + i) * 0.15f;
                w.go.transform.position = p;

                if (playing && w.recharge > 0f) w.recharge -= dt;
                bool ready = w.recharge <= 0f;
                float charge = ready ? 1f : 1f - Mathf.Clamp01(w.recharge / cooldown);
                w.go.transform.localScale = Vector3.one * Mathf.Lerp(0.26f, 0.5f, ready ? 1f : charge * 0.6f);
                w.mat.SetFloat(AbilitySystem.FadeId, ready ? 1f : 0.3f);
                w.light.intensity = ready ? 1.6f : 0.35f;

                if (playing && ready && AbilitySystem.StunAround(p, 1.1f, stun) > 0)
                {
                    w.recharge = cooldown;
                    LastFired = Time.time;
                    AbilitySystem.Ripple(p, 2f, 2.5f, 0.6f);
                }
            }
            UpdateThreads(count, playing);
        }

        // Constellation: a thread of light between neighbouring wisps; crossing one stuns.
        void UpdateThreads(int count, bool playing)
        {
            int needed = Evolved ? count : 0;
            while (threads.Count < needed)
            {
                if (threadMat == null) threadMat = sys.Glow(new Color(0.8f, 1.5f, 2.4f), 1.4f, 0f, 0f, 0f, 0.6f);
                GameObject go = new GameObject("Constellation Thread");
                go.transform.SetParent(sys.transform, false);
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = threadMat;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.widthMultiplier = 0.09f;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                threads.Add(line);
            }
            for (int i = 0; i < threads.Count; i++)
            {
                LineRenderer line = threads[i];
                if (i >= needed) { line.gameObject.SetActive(false); continue; }
                Wisp a = wisps[i], b = wisps[(i + 1) % count];
                bool live = a.recharge <= 0f && b.recharge <= 0f;
                line.gameObject.SetActive(true);
                Vector3 pa = a.go.transform.position, pb = b.go.transform.position;
                line.SetPosition(0, pa);
                line.SetPosition(1, pb);
                line.widthMultiplier = live ? 0.09f : 0.03f;
                if (!playing || !live) continue;

                targets.Clear();
                foreach (DriftingObject thing in DriftingObject.Active)
                {
                    Obstacle o = thing as Obstacle;
                    if (o == null || !o.Stunnable) continue;
                    float last;
                    if (threadHits.TryGetValue(o, out last) && Time.time - last < 2.5f) continue;
                    if (DistanceToSegment(o.transform.position, pa, pb) <= 0.7f + o.radius * 0.4f) targets.Add(o);
                }
                foreach (Obstacle o in targets)
                {
                    o.Stun(1.5f, Vector3.Lerp(pa, pb, 0.5f));
                    threadHits[o] = Time.time;
                    LastFired = Time.time;
                }
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
            Vector2 ab = B - A;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(P - A, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(P, A + ab * t);
        }

        public override void Hide()
        {
            foreach (Wisp w in wisps) w.go.SetActive(false);
            foreach (LineRenderer line in threads) line.gameObject.SetActive(false);
        }

        protected override void OnLost()
        {
            foreach (Wisp w in wisps) w.recharge = 0f;
        }
    }

    // ------------------------------------------------------------------------ Moonbeam
    // A column of moonlight drops onto the sea ahead and sweeps across the
    // lane, stunning everything it passes over.
    public class Moonbeam : Ability
    {
        public Moonbeam(AbilitySystem s) : base(s) { }
        public override string Id { get { return "moonbeam"; } }

        static readonly Color Moon = new Color(1.1f, 1.35f, 2.2f);
        const float Depth = 8f, Ahead = 7f, Duration = 1.3f, Height = 34f;

        GameObject beam, beam2;
        Material mat;
        Light light;
        float sweepT = -1f;
        float dir = 1f;
        float rippleTimer;
        readonly HashSet<Obstacle> hit = new HashSet<Obstacle>();
        readonly List<Obstacle> targets = new List<Obstacle>();

        float Width { get { return R(2.2f, 2.5f, 2.8f, 3.1f, 3.5f) * (Evolved ? 1.3f : 1f); } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(8f, 7.2f, 6.5f, 5.8f, 5f);
            Vector3 b = boat.transform.position;
            if (playing && sweepT < 0f) wait -= dt;
            if (playing && sweepT < 0f && wait <= 0f && CreatureAhead(b)) Begin();
            if (sweepT < 0f) return;

            if (playing) sweepT += dt / Duration;
            float t = Mathf.Clamp01(sweepT);
            float half = PlayArea.ObstacleHalfWidth + 2f;
            float s = t * t * (3f - 2f * t);
            Vector3 c = new Vector3(Mathf.Lerp(-half * dir, half * dir, s), 0f, b.z + Ahead);
            c.y = AbilitySystem.WaterHeight(c) - 0.6f;
            beam.transform.position = c;
            beam.transform.localScale = new Vector3(Width, Height, Depth);
            // Full Moon: a second beam comes in from the other side and crosses the first.
            Vector3 c2 = new Vector3(-c.x, 0f, c.z);
            c2.y = AbilitySystem.WaterHeight(c2) - 0.6f;
            if (beam2 != null)
            {
                beam2.SetActive(Evolved);
                beam2.transform.position = c2;
                beam2.transform.localScale = new Vector3(Width, Height, Depth);
            }
            float fade = Mathf.Sqrt(Mathf.Sin(t * Mathf.PI));
            mat.SetFloat(AbilitySystem.FadeId, fade);
            light.intensity = 4f * fade;
            light.transform.position = c + Vector3.up * 3f;

            if (playing)
            {
                float stun = R(2f, 2.2f, 2.5f, 2.8f, 3f);
                targets.Clear();
                foreach (DriftingObject thing in DriftingObject.Active)
                {
                    Obstacle o = thing as Obstacle;
                    if (o == null || !o.Stunnable || hit.Contains(o)) continue;
                    if (InBeam(o, c) || (Evolved && InBeam(o, c2))) targets.Add(o);
                }
                foreach (Obstacle o in targets) { o.Stun(stun, c); hit.Add(o); }

                rippleTimer -= dt;
                if (rippleTimer <= 0f)
                {
                    rippleTimer = 0.06f;
                    AbilitySystem.Ripple(c + new Vector3(0f, 0f, Random.Range(-Depth, Depth) * 0.7f), Width * 1.2f, 2.6f, 0.5f);
                }
            }
            if (sweepT >= 1f) Hide();
        }

        bool InBeam(Obstacle o, Vector3 c)
        {
            Vector3 d = o.transform.position - c;
            float dx = d.x / (Width + o.radius * 0.5f), dz = d.z / (Depth + o.radius * 0.5f);
            return dx * dx + dz * dz <= 1f;
        }

        static bool CreatureAhead(Vector3 b)
        {
            float half = PlayArea.ObstacleHalfWidth + 2f;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable) continue;
                Vector3 p = o.transform.position;
                if (p.z > b.z - 3f && p.z < b.z + 18f && Mathf.Abs(p.x) < half) return true;
            }
            return false;
        }

        void Begin()
        {
            wait = cooldown;
            LastFired = Time.time;
            dir = -dir;
            hit.Clear();
            sweepT = 0f;
            if (beam == null)
            {
                mat = sys.Glow(Moon, 1.1f, 0.7f, 2.5f, 1f, 0.35f);
                beam = sys.Shape("Moonbeam", mat, true);
                beam2 = sys.Shape("Moonbeam (Full Moon)", mat, true);
                GameObject lightGo = new GameObject("Moonbeam Light");
                lightGo.transform.SetParent(sys.transform, false);
                light = sys.PointLight(lightGo, new Color(0.7f, 0.8f, 1f), 14f, 0f);
            }
            beam.SetActive(true);
            light.enabled = true;
        }

        public override void Hide()
        {
            if (beam != null) beam.SetActive(false);
            if (beam2 != null) beam2.SetActive(false);
            if (light != null) light.enabled = false;
            sweepT = -1f;
        }
    }

    // ------------------------------------------------------------------------ Starcall
    // A star falls on a hunting creature, the one winding up an attack if there
    // is one (so the star can cut the attack short), otherwise the nearest after
    // a short wait; where it lands, the light stuns everything around it.
    public class Starcall : Ability
    {
        public Starcall(AbilitySystem s) : base(s) { }
        public override string Id { get { return "starcall"; } }

        static readonly Color StarColor = new Color(1f, 0.92f, 0.6f);
        float meteorTimer;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(9f, 8f, 7f, 6f, 5f) * (Evolved ? 0.7f : 1f);
            if (!playing) return;

            // Meteor Shower: during Starburst, stars rain on every creature in sight.
            if (Evolved && PowerUpManager.Instance != null && PowerUpManager.Instance.StarburstActive)
            {
                meteorTimer -= dt;
                if (meteorTimer <= 0f)
                {
                    meteorTimer = 0.6f;
                    var near = new List<Obstacle>();
                    foreach (DriftingObject thing in DriftingObject.Active)
                    {
                        Obstacle o = thing as Obstacle;
                        if (o != null && o.Stunnable && Vector3.Distance(o.transform.position, boat.transform.position) < 35f) near.Add(o);
                    }
                    if (near.Count > 0) { Launch(near[Random.Range(0, near.Count)]); LastFired = Time.time; }
                }
            }

            wait -= dt;
            if (wait > 0f) return;
            Vector3 b = boat.transform.position;
            Obstacle target = AbilitySystem.NearestCreature(b, 30f, true);
            if (target == null && wait < -2f) target = AbilitySystem.NearestCreature(b, 30f);
            if (target == null) return;
            wait = cooldown;
            LastFired = Time.time;
            Launch(target);
            if (Rank >= 5 || Evolved)
            {
                // A second star for a second creature, if there is one.
                Obstacle second = null; float best = 30f;
                foreach (DriftingObject thing in DriftingObject.Active)
                {
                    Obstacle o = thing as Obstacle;
                    if (o == null || !o.Stunnable || o == target) continue;
                    float d = Vector3.Distance(o.transform.position, b);
                    if (d < best) { best = d; second = o; }
                }
                if (second != null) Launch(second);
            }
        }

        void Launch(Obstacle target)
        {
            Vector3 to = target.transform.position; to.y = AbilitySystem.WaterHeight(to);
            GameObject prefab = PowerUpManager.Instance != null ? PowerUpManager.Instance.shootingStarPrefab : null;
            ShootingStar star = null;
            if (prefab != null)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 from = to + new Vector3(side * 35f, 70f, 45f);
                GameObject go = PoolManager.Spawn(prefab, from, Quaternion.identity);
                star = go != null ? go.GetComponent<ShootingStar>() : null;
                if (star != null) star.Launch(from, to, 0.55f, StarColor, () => Impact(target, to));
            }
            if (star == null) Impact(target, to);
        }

        void Impact(Obstacle target, Vector3 fallback)
        {
            Vector3 p = target != null && target.isActiveAndEnabled ? target.transform.position : fallback;
            p.y = AbilitySystem.WaterHeight(p);
            float radius = R(3f, 3.4f, 3.8f, 4.2f, 4.8f);
            AbilitySystem.StunAround(p, radius, R(2.5f, 2.7f, 3f, 3.2f, 3.5f));
            AbilitySystem.Ripple(p, radius, 4f, 1f);
            if (VfxLibrary.Instance != null)
            {
                VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.5f);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, p, 0.8f);
        }
    }

    // ------------------------------------------------------------------------ Glow Trail
    // A dash leaves a trail of glowing plankton behind the boat. It lingers
    // where you were, so a creature striking at your old spot runs into it.
    public class GlowTrail : Ability
    {
        public GlowTrail(AbilitySystem s) : base(s) { }
        public override string Id { get { return "glow_trail"; } }

        static readonly Color Plankton = new Color(0.5f, 2.2f, 1.4f);

        class Mote
        {
            public GameObject go;
            public Material mat;
            public Vector3 pos;
            public float age = 99f;
            public readonly HashSet<Obstacle> hit = new HashSet<Obstacle>();
        }

        readonly List<Mote> motes = new List<Mote>();
        float dropUntil = -1f, nextDrop, nextWake;
        BoatController lastBoat;

        public override float Ready01 { get { return lastBoat != null ? lastBoat.DashCooldown01 : 1f; } }

        public override void OnDash(BoatController boat)
        {
            dropUntil = Time.time + boat.dashDuration + 0.25f;
            nextDrop = 0f;
            LastFired = Time.time;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            lastBoat = boat;
            float life = Evolved ? 6f : R(2.5f, 3f, 3.5f, 4f, 4.5f);
            float radius = R(1.6f, 1.7f, 1.9f, 2f, 2.3f) * (Evolved ? 1.5f : 1f);
            float stun = R(1.5f, 1.7f, 1.9f, 2.2f, 2.5f);

            if (playing && Time.time < dropUntil && Time.time >= nextDrop)
            {
                nextDrop = Time.time + 0.07f;
                Drop(boat.transform.position);
            }
            // Comet Tail: the boat always leaves a little plankton behind it.
            if (Evolved && playing && Time.time >= nextWake)
            {
                nextWake = Time.time + 0.5f;
                Drop(boat.transform.position - Vector3.forward * 1.2f);
            }

            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            foreach (Mote m in motes)
            {
                if (m.age >= life) { if (m.go.activeSelf) m.go.SetActive(false); continue; }
                if (playing) { m.age += dt; m.pos.z -= tide * 0.15f * dt; }
                float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 6f + m.pos.x);
                m.go.transform.position = new Vector3(m.pos.x, AbilitySystem.WaterHeight(m.pos) + 0.25f, m.pos.z);
                m.go.transform.localScale = Vector3.one * (Evolved ? 0.65f : 0.45f) * pulse;
                float fade = 1f - Mathf.Clamp01((m.age - (life - 0.6f)) / 0.6f);
                m.mat.SetFloat(AbilitySystem.FadeId, fade * Mathf.Clamp01(m.age / 0.1f));
                if (playing && m.age < life) AbilitySystem.StunAround(m.pos, radius, stun, m.hit);
            }
        }

        void Drop(Vector3 at)
        {
            Mote m = null;
            foreach (Mote candidate in motes) if (!candidate.go.activeSelf) { m = candidate; break; }
            if (m == null)
            {
                if (motes.Count >= (Evolved ? 28 : 16)) return;
                m = new Mote();
                m.mat = sys.Glow(Plankton, 1.8f, 0.6f, 2f, 0f, 0.5f);
                m.go = sys.Shape("Plankton Glow", m.mat);
                WaterDisturber glow = m.go.AddComponent<WaterDisturber>();
                glow.radius = 1.6f; glow.strength = 1.2f; glow.maxHeightAboveWater = 1.5f;
                motes.Add(m);
            }
            m.pos = new Vector3(at.x, 0f, at.z);
            m.age = 0f;
            m.hit.Clear();
            m.go.SetActive(true);
        }

        public override void Hide()
        {
            foreach (Mote m in motes) { m.go.SetActive(false); m.age = 99f; }
            dropUntil = -1f;
        }
    }

    // ------------------------------------------------------------------------ Bubble Shield
    // A bubble around the boat that takes one hit for you, pops, and slowly
    // grows back. Nautilus Shell: two layers (two charges), and every blocked
    // hit bursts into a flare.
    public class BubbleShield : Ability
    {
        public BubbleShield(AbilitySystem s) : base(s) { }
        public override string Id { get { return "bubble_shield"; } }

        static readonly Color Bubble = new Color(0.5f, 1.3f, 2.1f);
        static readonly Color Pearl = new Color(2.2f, 1.6f, 1.7f);
        const float Size = 3.6f;

        GameObject outer, inner;
        Material outerMat, innerMat;
        int charges;
        float popT = -1f, growT = 1f, innerGrowT = 1f;

        int MaxCharges { get { return Evolved ? 2 : 1; } }

        public override float Ready01 { get { return charges >= MaxCharges ? 1f : base.Ready01; } }

        protected override void OnGained() { charges = 1; growT = 0f; }
        protected override void OnLost() { charges = 0; popT = -1f; }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(22f, 19f, 16f, 14f, 12f);
            Vector3 b = boat.transform.position;
            if (charges < MaxCharges && playing)
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    charges++;
                    wait = cooldown;
                    if (charges == 1) growT = 0f; else innerGrowT = 0f;
                    AbilitySystem.Ripple(b, 2.5f, 2f, 0.6f);
                }
            }

            if (outer == null)
            {
                outerMat = sys.Glow(Bubble, 0.03f, 2f, 3.2f, 0f, 0.35f);
                outer = sys.Shape("Bubble Shield", outerMat);
                innerMat = sys.Glow(Pearl, 0.02f, 1.6f, 2f, 0f, 0.5f);
                inner = sys.Shape("Nautilus Shell", innerMat);
            }
            outerMat.SetColor("_Color", Evolved ? Color.Lerp(Bubble, Pearl, 0.4f) : Bubble);
            Vector3 centre = b + Vector3.up * 0.35f;
            float wobble = 1f + 0.03f * Mathf.Sin(Time.time * 2.2f);

            // Outer layer: the first charge, or the pop animation.
            if (popT >= 0f)
            {
                popT += dt / 0.35f;
                Show(outer, outerMat, centre, Size * (1f + 0.5f * popT), 1f - Mathf.Clamp01(popT));
                if (popT >= 1f) popT = -1f;
            }
            else if (charges >= 1)
            {
                growT = Mathf.Min(1f, growT + dt / 0.4f);
                Show(outer, outerMat, centre, Size * Overshoot(growT) * wobble, 1f);
            }
            else outer.SetActive(false);

            // Inner layer: the Nautilus Shell's second charge.
            if (charges >= 2)
            {
                innerGrowT = Mathf.Min(1f, innerGrowT + dt / 0.4f);
                Show(inner, innerMat, centre, Size * 0.8f * Overshoot(innerGrowT) / wobble, 1f);
            }
            else inner.SetActive(false);
        }

        static float Overshoot(float t)
        {
            float x = t - 1f;
            return 1f + 2.7f * x * x * x + 1.7f * x * x;
        }

        static void Show(GameObject go, Material m, Vector3 at, float scale, float fade)
        {
            go.SetActive(true);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            m.SetFloat(AbilitySystem.FadeId, fade);
        }

        public override bool TryBlock(Obstacle obstacle)
        {
            if (charges <= 0) return false;
            if (charges >= MaxCharges) wait = cooldown;   // start regrowing from now
            charges--;
            popT = 0f;
            LastFired = Time.time;
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                Vector3 p = boat.transform.position;
                AbilitySystem.Ripple(p, 3.5f, 3.5f, 0.8f);
                if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                if (Evolved)
                {
                    // The shell bursts into a flare.
                    AbilitySystem.StunAround(p, 6f, 2f);
                    AbilitySystem.Ripple(p, 6f, 3.5f, 0.8f);
                    if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);
                }
            }
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.25f, 0.3f);
            if (HudView.Instance != null) HudView.Instance.Popup("BLOCKED");
            return true;
        }

        public override void Hide()
        {
            if (outer != null) outer.SetActive(false);
            if (inner != null) inner.SetActive(false);
        }
    }
}
