// Abilities: the six light abilities run by AbilitySystem.
//
// Each has 5 ranks (Cards.cs describes them). Numbers per rank are listed
// with R(rank1, ..., rank5). They tick on game time, so they freeze with the
// level-up screen and the pause menu. At rank 5, with its partner blessing,
// each can evolve (Evolved), which changes how it works:
//
// Rarities go by how much an ability does and how much of the time it is any use:
//   Common     Firefly Lure, Paper Cranes              small, steady help
//   Uncommon   Wisp Orbit, Starcall, Lantern Flare     catches a hunter or two close by
//   Rare       Moonbeam, Siren Song, Lotus Bloom, Breakwater   changes a whole attack, if the moment is right
//   Legendary  Glow Trail, Bubble Shield, Whale Song   strong whatever comes
// An active one needs good timing (pressed carelessly it catches about a third as much), so for its
// rarity it does more or recharges sooner than a passive one.
//
// Stunning abilities recharge slowly on purpose (16-30 s at rank 1): they are a safety net, dodging is
// the main defence. A stun costs a creature one attack however long it lasts, so what makes an ability
// strong is how many hunters it catches a minute. Passive ones wait for creatures that still have an
// attack to make (Obstacle.IsHostile) and never fire at one that is only passing. The newer abilities
// live in Abilities.New.cs.
//
//   Lantern Flare -> Supernova       three 18 m flares, 2.2 s stun, gives back 10% light
//   Wisp Orbit    -> Constellation   six wisps joined by stunning threads of light
//   Starcall      -> Meteor Shower   four stars, twice as often; during Starburst stars rain
//   Bubble Shield -> Nautilus Shell  two charges; a block bursts into a flare
//   Moonbeam      -> Full Moon       two wider beams sweep in from both sides and back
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
        const float PressMemory = 0.35f;
        float pressedUntil = -1f;

        /// <summary>When a press last came too early.</summary>
        public float LastDenied { get; private set; } = -99f;

        /// <summary>An active ability's key went down. A press just before it has recharged still counts;
        /// an earlier one is refused (false).</summary>
        public bool Press()
        {
            if (wait > PressMemory * Haste) { LastDenied = Time.time; return false; }
            pressedUntil = Time.time + PressMemory + 0.1f;
            return true;
        }

        /// <summary>True once, when the key was pressed and it has recharged.</summary>
        protected bool Called()
        {
            if (wait > 0f || Time.time > pressedUntil) return false;
            pressedUntil = -1f;
            return true;
        }

        /// <summary>Active abilities: casting it now would catch a hunter. The ability bar lights up for it.</summary>
        public virtual bool WouldCatch(Vector3 boat) { return false; }

        public virtual float Ready01 { get { return cooldown <= 0f ? 1f : Mathf.Clamp01(1f - wait / cooldown); } }

        public void SetRank(int rank)
        {
            if (rank == Rank) return;
            int old = Rank;
            Rank = rank;
            if (old == 0 && rank > 0) { wait = 0.8f; pressedUntil = -1f; OnGained(); }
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

        /// <summary>A crowd of hunters within 'radius', or one that is attacking.</summary>
        protected static bool HuntersWithin(Vector3 centre, float radius, int crowd)
        {
            int attacking;
            int hostile = AbilitySystem.CountHostile(centre, radius, out attacking);
            return hostile >= crowd || attacking > 0;
        }

        protected static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }

        /// <summary>How fast cooldowns run (Blood Moon).</summary>
        protected static float Haste { get { return RunModifiers.AbilityHaste; } }

        /// <summary>Echo Lantern: right after firing, the ability is ready again (almost) at once.</summary>
        public virtual void Echo() { wait = Mathf.Min(wait, 0.35f); }
    }

    // ------------------------------------------------------------------------ Lantern Flare
    // Active. The lantern flares: a bubble of light bursts out of the boat and stuns
    // everything inside it.
    public class LanternFlare : Ability
    {
        public LanternFlare(AbilitySystem s) : base(s) { }
        public override string Id { get { return "lantern_flare"; } }

        static readonly Color Warm = new Color(2.4f, 1.6f, 0.65f);
        static readonly Color Nova = new Color(3.2f, 2.8f, 1.9f);
        GameObject burst;
        Material mat;
        Light light;
        float burstT = -1f, pulseTimer;
        int pulsesLeft;
        bool fed;
        const float PulseGap = 1.4f;

        float Radius { get { return Evolved ? 18f : R(7.5f, 8f, 8.5f, 9.25f, 10f); } }

        public override bool WouldCatch(Vector3 b) { return HuntersWithin(b, Radius, 2); }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(28f, 26f, 24f, 22f, 20f);
            Vector3 p = boat.transform.position;
            if (playing) wait -= dt * Haste;
            if (playing && Called())
            {
                wait = cooldown;
                LastFired = Time.time;
                pulsesLeft = Rank >= 5 ? 3 : 2;
                pulseTimer = 0f;
                fed = false;
            }
            // It flares a few times, a beat apart: a pod strikes one after another, and the later ones still meet the light.
            if (playing && pulsesLeft > 0 && (pulseTimer -= dt) <= 0f)
            {
                pulseTimer = PulseGap;
                pulsesLeft--;
                Fire(p);
            }

            if (burstT >= 0f)
            {
                burstT += dt / 0.4f;
                float t = Mathf.Clamp01(burstT);
                burst.transform.position = new Vector3(p.x, AbilitySystem.WaterHeight(p), p.z);
                burst.transform.localScale = Vector3.one * Mathf.Lerp(1f, Radius * 2f, EaseOut(t));
                mat.SetFloat(AbilitySystem.FadeId, Mathf.Pow(1f - t, 1.5f));
                light.intensity = 2.2f * (1f - t) * (1f - t);
                if (burstT >= 1f) { burstT = -1f; burst.SetActive(false); }
            }
        }

        void Fire(Vector3 p)
        {
            int stunned = AbilitySystem.StunAround(p, Radius, Evolved ? 2.2f : R(1.1f, 1.2f, 1.3f, 1.45f, 1.6f));
            if (burst == null)
            {
                mat = sys.Glow(Warm, 0.03f, 1.2f, 1.6f, 0f, 0.2f);
                burst = sys.Shape("Lantern Flare", mat);
                light = sys.PointLight(burst, new Color(1f, 0.8f, 0.5f), 14f, 0f);
            }
            mat.SetColor("_Color", Evolved ? Nova : Warm);
            if (Evolved)
            {
                // Supernova: the whole sea flashes, and the burst feeds the lantern.
                GameManager game = GameManager.Instance;
                if (!fed && stunned > 0 && game != null && game.lightMeter != null) { fed = true; game.lightMeter.Add(0.1f); }
                if (pulsesLeft == 2 && HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.3f, 0.45f);
            }
            light.range = Radius * 2.2f;
            burst.SetActive(true);
            burstT = 0f;
            AbilitySystem.Ripple(p, Radius, 1.1f, 0.8f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);

            // Flash, two shockwaves (a fast bright one and a wide soft one), sparks, then motes.
            Color fx = Evolved ? new Color(3f, 2.6f, 1.8f) : new Color(2.8f, 1.7f, 0.6f);
            AbilityFx.Flare(p + Vector3.up * 0.9f, Evolved ? 10f : 5f, fx * 0.7f, Evolved ? 0.4f : 0.28f);
            AbilityFx.Shockwave(p, Radius, fx * 0.55f, 0.5f);
            AbilityFx.Shockwave(p, Radius * 0.75f, fx * 0.18f, 0.75f);
            if (Evolved) AbilityFx.Shockwave(p, Radius * 1.25f, fx * 0.35f, 0.9f);
            AbilityFx.Sparks(p + Vector3.up * 0.5f, Evolved ? 80 : 36, fx * 0.8f, Radius * 1.5f, 0.3f);
            AbilityFx.Motes(p, Evolved ? 30 : 14, fx * 0.35f, Radius * 0.55f, 1.4f);
        }

        public override void Hide()
        {
            if (burst != null) burst.SetActive(false);
            burstT = -1f;
            pulsesLeft = 0;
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
            public MeshRenderer halo;
            public TrailRenderer trail;
            public float recharge;
        }

        readonly List<Wisp> wisps = new List<Wisp>();
        readonly List<LineRenderer> threads = new List<LineRenderer>();
        readonly Dictionary<Obstacle, float> threadHits = new Dictionary<Obstacle, float>();
        readonly List<Obstacle> targets = new List<Obstacle>();
        Material threadMat;
        float angle;

        int Count { get { return Evolved ? 6 : Mathf.RoundToInt(R(2f, 2f, 2f, 3f, 3f)); } }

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
            cooldown = Evolved ? 9f : R(20f, 19f, 18f, 17f, 16f);
            int count = Count;
            while (wisps.Count < count)
            {
                Wisp w = new Wisp();
                w.mat = sys.Glow(Cool, 1.6f, 0.9f, 1.5f, 0f, 0.4f);
                w.go = sys.Shape("Wisp", w.mat);
                w.light = sys.PointLight(w.go, new Color(0.6f, 0.9f, 1f), 4.5f, 1.6f);
                WaterDisturber glow = w.go.AddComponent<WaterDisturber>();
                glow.radius = 1.4f; glow.strength = 1f; glow.maxHeightAboveWater = 2.5f;
                w.halo = AbilityFx.Halo(w.go.transform, 3f, Cool * 0.35f);
                w.trail = AddTrail(w.go, Cool);
                wisps.Add(w);
            }

            angle += (Evolved ? 120f : R(120f, 150f, 175f, 195f, 210f)) * dt;
            float orbit = Evolved ? 3.8f : Rank >= 4 ? 3.2f : 2.8f;
            float stun = R(0.7f, 0.8f, 0.9f, 1f, 1.1f);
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

                if (playing && w.recharge > 0f) w.recharge -= dt * Haste;
                bool ready = w.recharge <= 0f;
                float charge = ready ? 1f : 1f - Mathf.Clamp01(w.recharge / cooldown);
                w.go.transform.localScale = Vector3.one * Mathf.Lerp(0.26f, 0.5f, ready ? 1f : charge * 0.6f);
                w.mat.SetFloat(AbilitySystem.FadeId, ready ? 1f : 0.3f);
                w.light.intensity = ready ? 1.6f : 0.35f;
                AbilityFx.SetHalo(w.halo, Cool * (ready ? 0.35f : 0.1f));
                w.trail.emitting = ready;

                if (playing && ready && AbilitySystem.StunAround(p, 1.1f, stun) > 0)
                {
                    w.recharge = cooldown;
                    LastFired = Time.time;
                    AbilitySystem.Ripple(p, 2f, 1.1f, 0.6f);
                    AbilityFx.Flare(p, 3f, Cool * 1.4f, 0.22f);
                    AbilityFx.Shockwave(p, 2.4f, Cool, 0.4f);
                    AbilityFx.Sparks(p, 14, Cool * 1.3f, 6f, 0.4f, 0.18f);
                }
            }
            UpdateThreads(count, playing);
        }

        static TrailRenderer AddTrail(GameObject go, Color color)
        {
            TrailRenderer t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = AbilityFx.RibbonMaterial;
            t.time = 0.32f;
            t.minVertexDistance = 0.12f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            t.widthMultiplier = 0.42f;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color * 0.5f, 0f), new GradientColorKey(color * 0.35f, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            t.colorGradient = g;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.numCapVertices = 2;
            return t;
        }

        // Constellation: a thread of light between neighbouring wisps; crossing one stuns.
        void UpdateThreads(int count, bool playing)
        {
            int needed = Evolved ? count : 0;
            while (threads.Count < needed)
            {
                if (threadMat == null) threadMat = AbilityFx.RibbonMaterial;
                GameObject go = new GameObject("Constellation Thread");
                go.transform.SetParent(sys.transform, false);
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = threadMat;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.widthMultiplier = 0.3f;
                line.numCapVertices = 2;
                line.textureMode = LineTextureMode.Stretch;
                Color tc = new Color(0.5f, 0.9f, 1.4f);
                line.startColor = tc; line.endColor = tc;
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
                line.widthMultiplier = live ? 0.3f + 0.05f * Mathf.Sin(Time.time * 7f + i) : 0.08f;
                if (!playing || !live) continue;

                targets.Clear();
                foreach (DriftingObject thing in DriftingObject.Active)
                {
                    Obstacle o = thing as Obstacle;
                    if (o == null || !o.Stunnable) continue;
                    float last;
                    if (threadHits.TryGetValue(o, out last) && Time.time - last < 6f) continue;
                    if (DistanceToSegment(o.transform.position, pa, pb) <= 0.7f + o.radius * 0.4f) targets.Add(o);
                }
                foreach (Obstacle o in targets)
                {
                    o.Stun(0.9f, Vector3.Lerp(pa, pb, 0.5f));
                    AbilityFx.StunBurst(o.transform.position);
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
            foreach (Wisp w in wisps) { w.go.SetActive(false); if (w.trail != null) w.trail.Clear(); }
            foreach (LineRenderer line in threads) line.gameObject.SetActive(false);
        }

        protected override void OnLost()
        {
            foreach (Wisp w in wisps) w.recharge = 0f;
        }

        public override void Echo() { }   // each wisp recharges on its own
    }

    // ------------------------------------------------------------------------ Moonbeam
    // Active. A column of moonlight drops onto the sea ahead, on the side with the
    // most hunters, and sweeps across the lane, stunning everything it passes over.
    //
    // The look, in layers: a crescent moon hangs over the beam; a hot narrow
    // core of light falls from it inside a soft curtain of moonlight; thin
    // shafts circle inside the curtain; where it meets the sea an eight-petal
    // moon sigil turns slowly, motes drift up and the water glows. The beam
    // lands wide and narrows to its width (it "falls" into place), then fades.
    public class Moonbeam : Ability
    {
        public Moonbeam(AbilitySystem s) : base(s) { }
        public override string Id { get { return "moonbeam"; } }

        static readonly Color Moon = new Color(1.1f, 1.35f, 2.2f);
        const float Depth = 8f, Ahead = 7f, Duration = 1.3f, Height = 34f, MoonHigh = 10.5f;
        const int Rays = 6;

        class Rig
        {
            public GameObject root;
            public Transform outer, core, moon, sigil;
            public readonly Transform[] rays = new Transform[Rays];
        }

        Rig rig, rig2;
        readonly List<Material> mats = new List<Material>();
        float moteTimer;
        Light light;
        float sweepT = -1f;
        float dir = 1f;
        int passesLeft;
        float rippleTimer;
        readonly HashSet<Obstacle> hit = new HashSet<Obstacle>();
        readonly List<Obstacle> targets = new List<Obstacle>();

        float Width { get { return R(2.2f, 2.5f, 2.8f, 3.1f, 3.5f) * (Evolved ? 1.3f : 1f); } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(33f, 31f, 29f, 27f, 25f);
            Vector3 b = boat.transform.position;
            if (playing && sweepT < 0f) wait -= dt * Haste;
            if (playing && sweepT < 0f && Called()) Begin(b);
            if (sweepT < 0f) return;

            if (playing) sweepT += dt / Duration;
            float t = Mathf.Clamp01(sweepT);
            float half = PlayArea.ObstacleHalfWidth + 2f;
            float s = t * t * (3f - 2f * t);
            Vector3 c = new Vector3(Mathf.Lerp(-half * dir, half * dir, s), 0f, b.z + Ahead);
            c.y = AbilitySystem.WaterHeight(c) - 0.6f;
            // Full Moon: a second beam comes in from the other side and crosses the first.
            Vector3 c2 = new Vector3(-c.x, 0f, c.z);
            c2.y = AbilitySystem.WaterHeight(c2) - 0.6f;

            float fade = Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)));
            foreach (Material m in mats) m.SetFloat(AbilitySystem.FadeId, fade);
            Place(rig, c, t, fade, dir);
            if (rig2 != null)
            {
                rig2.root.SetActive(Evolved);
                if (Evolved) Place(rig2, c2, t, fade, -dir);
            }
            light.intensity = 6f * fade;
            light.transform.position = c + Vector3.up * 3f;

            if (playing)
            {
                float stun = R(1.1f, 1.2f, 1.3f, 1.45f, 1.6f);
                targets.Clear();
                foreach (DriftingObject thing in DriftingObject.Active)
                {
                    Obstacle o = thing as Obstacle;
                    if (o == null || !o.Stunnable || hit.Contains(o)) continue;
                    if (InBeam(o, c) || (Evolved && InBeam(o, c2))) targets.Add(o);
                }
                foreach (Obstacle o in targets) { o.Stun(stun, c); hit.Add(o); AbilityFx.StunBurst(o.transform.position); }

                // Motes of moonlight drifting up inside the beam, a glow where it meets the sea, a halo round the moon.
                moteTimer -= dt;
                if (moteTimer <= 0f)
                {
                    moteTimer = 0.035f;
                    Emit(c, fade);
                    if (Evolved) Emit(c2, fade);
                }

                rippleTimer -= dt;
                if (rippleTimer <= 0f)
                {
                    rippleTimer = 0.06f;
                    AbilitySystem.Ripple(c + new Vector3(0f, 0f, Random.Range(-Depth, Depth) * 0.7f), Width * 1.2f, 1.2f, 0.5f);
                }
            }
            if (sweepT >= 1f && passesLeft > 0)
            {
                // Back the way it came, for whatever swam in behind it.
                passesLeft--;
                sweepT = 0f;
                dir = -dir;
                hit.Clear();
            }
            else if (sweepT >= 1f) Hide();
        }

        void Emit(Vector3 c, float fade)
        {
            Color mc = new Color(1f, 1.2f, 2f) * fade;
            float water = AbilitySystem.WaterHeight(c);
            AbilityFx.Motes(c + new Vector3(0f, 0f, Random.Range(-Depth, Depth) * 0.6f), 2, mc, Width * 0.7f, 2.4f, 0.35f);
            AbilityFx.Glow(new Vector3(c.x, water + 0.3f, c.z), Width * 3.2f, new Color(0.35f, 0.45f, 0.9f) * fade, 0.12f);
            AbilityFx.Glow(new Vector3(c.x, water + MoonHigh, c.z), Width * 3.6f, new Color(0.3f, 0.38f, 0.8f) * fade, 0.12f);
        }

        void Place(Rig r, Vector3 c, float t, float fade, float side)
        {
            float land = Mathf.Clamp01(t / 0.2f);
            float w = Mathf.Lerp(2.2f, 1f, 1f - (1f - land) * (1f - land));   // lands wide, narrows into place
            float width = Width * w;
            float time = Time.time;
            r.outer.position = c;
            r.outer.localScale = new Vector3(width, Height, Depth * 0.7f * w);
            float flicker = 1f + Mathf.Sin(time * 23f) * 0.05f;
            r.core.position = c;
            r.core.localScale = new Vector3(Width * 0.2f * flicker, Height, Width * 0.2f * flicker);
            for (int i = 0; i < Rays; i++)
            {
                float a = i / (float)Rays * Mathf.PI * 2f + time * 1.4f * side;
                float reach = 0.55f + 0.35f * Mathf.Sin(time * 2.3f + i * 1.7f);
                r.rays[i].position = c + new Vector3(Mathf.Cos(a) * width * 0.7f * reach, 0f, Mathf.Sin(a) * Depth * 0.5f * reach * w);
                r.rays[i].localScale = new Vector3(0.07f, Height * (0.75f + 0.1f * Mathf.Sin(time * 3f + i)), 0.07f);
            }
            float water = c.y + 0.6f;
            Camera cam = Camera.main;
            r.moon.position = new Vector3(c.x, water + MoonHigh + Mathf.Sin(time * 1.5f) * 0.25f, c.z);
            r.moon.rotation = (cam != null ? cam.transform.rotation : Quaternion.identity) * Quaternion.Euler(0f, 0f, 22f * side);
            r.moon.localScale = Vector3.one * Width * 1.6f * (0.7f + 0.3f * fade);
            r.sigil.position = new Vector3(c.x, water + 0.1f, c.z);
            r.sigil.rotation = Quaternion.Euler(0f, time * 40f * side, 0f);
            r.sigil.localScale = Vector3.one * Width * 2.6f * (0.6f + 0.4f * land);
        }

        bool InBeam(Obstacle o, Vector3 c)
        {
            Vector3 d = o.transform.position - c;
            float dx = d.x / (Width + o.radius * 0.5f), dz = d.z / (Depth + o.radius * 0.5f);
            return dx * dx + dz * dz <= 1f;
        }

        public override bool WouldCatch(Vector3 b) { float side; return HuntersAhead(b, out side); }

        // Two creatures where the beam will pass, or one attacking. 'side' is where most of them are (0 = nowhere).
        static bool HuntersAhead(Vector3 b, out float side)
        {
            float half = PlayArea.ObstacleHalfWidth + 2f;
            int hostile = 0, attacking = 0;
            side = 0f;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable || !o.IsHostile) continue;
                Vector3 p = o.transform.position;
                if (p.z < b.z || p.z > b.z + Ahead + Depth || Mathf.Abs(p.x) > half) continue;
                hostile++;
                side += Mathf.Sign(p.x) * (o.IsThreatening ? 3f : 1f);
                if (o.IsThreatening) attacking++;
            }
            return hostile >= 2 || attacking > 0;
        }

        Material Mat(Color color, float core, float rim, float edge, float beam, float shimmer)
        {
            Material m = sys.Glow(color, core, rim, edge, beam, shimmer);
            mats.Add(m);
            return m;
        }

        Rig Build(string name)
        {
            if (mats.Count == 0)
            {
                Mat(new Color(0.55f, 0.7f, 1.25f), 0.22f, 1.5f, 2f, 1f, 0.35f);    // 0 curtain
                Mat(new Color(1.6f, 1.8f, 2.6f), 1.6f, 0.2f, 3f, 1f, 0.25f);       // 1 core
                Mat(new Color(1.1f, 1.3f, 2.3f), 1.1f, 0f, 0f, 1f, 0.6f);          // 2 shafts
                Mat(new Color(1.8f, 2.0f, 2.8f), 1.6f, 0f, 0f, 0f, 0.15f);         // 3 crescent
                Mat(new Color(0.45f, 0.6f, 1.25f), 0.7f, 0f, 0f, 0f, 0.5f);        // 4 sigil
            }
            var r = new Rig { root = new GameObject(name) };
            r.root.transform.SetParent(sys.transform, false);
            r.outer = Part(sys.Shape("Curtain", mats[0], true), r.root.transform);
            r.core = Part(sys.Shape("Core", mats[1], true), r.root.transform);
            for (int i = 0; i < Rays; i++) r.rays[i] = Part(sys.Shape("Shaft", mats[2], true), r.root.transform);
            r.moon = PropLook.Child(r.root.transform, "Crescent", PropMeshes.Crescent, mats[3]).transform;
            r.sigil = PropLook.Child(r.root.transform, "Moon Sigil", PropMeshes.Rosette, mats[4]).transform;
            r.root.SetActive(false);
            return r;
        }

        static Transform Part(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, true);
            go.SetActive(true);
            return go.transform;
        }

        void Begin(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            float side;
            HuntersAhead(b, out side);
            dir = side != 0f ? -Mathf.Sign(side) : -dir;   // it lands on their side first
            passesLeft = Rank >= 3 ? 1 : 0;
            hit.Clear();
            sweepT = 0f;
            if (rig == null)
            {
                rig = Build("Moonbeam");
                rig2 = Build("Moonbeam (Full Moon)");
                GameObject lightGo = new GameObject("Moonbeam Light");
                lightGo.transform.SetParent(sys.transform, false);
                light = sys.PointLight(lightGo, new Color(0.7f, 0.8f, 1f), 16f, 0f);
            }
            rig.root.SetActive(true);
            light.enabled = true;
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                float half = PlayArea.ObstacleHalfWidth + 2f;
                Vector3 start = new Vector3(-half * dir, 0f, boat.transform.position.z + Ahead);
                float water = AbilitySystem.WaterHeight(start);
                AbilityFx.Shockwave(start, Width * 2.5f, new Color(1f, 1.3f, 2.2f), 0.6f);
                AbilityFx.Flare(new Vector3(start.x, water + 1f, start.z), 6f, new Color(1.2f, 1.5f, 2.6f), 0.3f);
                AbilityFx.Flare(new Vector3(start.x, water + MoonHigh, start.z), 9f, new Color(1.1f, 1.3f, 2.4f), 0.45f);
                AbilityFx.Pillar(start, Height * 0.6f, Width * 0.5f, new Color(1.2f, 1.4f, 2.4f), 0.35f);
            }
        }

        public override void Hide()
        {
            if (rig != null) rig.root.SetActive(false);
            if (rig2 != null) rig2.root.SetActive(false);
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
        const float Range = 32f;
        readonly List<Obstacle> targets = new List<Obstacle>();
        float meteorTimer;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(24f, 23f, 22f, 21f, 20f) * (Evolved ? 0.5f : 1f);
            if (!playing) return;

            // Meteor Shower: during Starburst, stars rain on every creature in sight.
            if (Evolved && PowerUpManager.Instance != null && PowerUpManager.Instance.StarburstActive)
            {
                meteorTimer -= dt;
                if (meteorTimer <= 0f)
                {
                    meteorTimer = 0.6f;
                    if (AbilitySystem.Targets(boat.transform.position, Range, targets).Count > 0) { Launch(targets[0]); LastFired = Time.time; }
                }
            }

            wait -= dt * Haste;
            if (wait > 0f) return;
            // The attackers come first in the list; with nobody attacking it waits a moment before taking the nearest.
            AbilitySystem.Targets(boat.transform.position, Range, targets);
            if (targets.Count == 0 || (!targets[0].IsThreatening && wait > -2f)) return;
            wait = cooldown;
            LastFired = Time.time;
            int stars = Evolved ? 4 : Rank >= 5 ? 2 : 1;   // each on a creature of its own
            for (int i = 0; i < stars && i < targets.Count; i++) Launch(targets[i]);
        }

        void Launch(Obstacle target)
        {
            AbilitySystem.Claim(target, 1f);
            Vector3 to = target.transform.position; to.y = AbilitySystem.WaterHeight(to);
            GameObject prefab = PowerUpManager.Instance != null ? PowerUpManager.Instance.shootingStarPrefab : null;
            ShootingStar star = null;
            if (prefab != null)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 from = to + new Vector3(side * 35f, 70f, 45f);
                GameObject go = PoolManager.Spawn(prefab, from, Quaternion.identity);
                star = go != null ? go.GetComponent<ShootingStar>() : null;
                if (star != null)
                {
                    star.Launch(from, to, 0.55f, StarColor, () => Impact(target, to));
                    AbilityFx.Reticle(to, R(3f, 3.4f, 3.8f, 4.2f, 4.8f), new Color(2.2f, 1.9f, 1f), 0.55f);
                }
            }
            if (star == null) Impact(target, to);
        }

        void Impact(Obstacle target, Vector3 fallback)
        {
            Vector3 p = target != null && target.isActiveAndEnabled ? target.transform.position : fallback;
            p.y = AbilitySystem.WaterHeight(p);
            float radius = R(3f, 3.4f, 3.8f, 4.2f, 4.8f);
            AbilitySystem.StunAround(p, radius, R(1.3f, 1.4f, 1.5f, 1.65f, 1.8f));
            AbilitySystem.Ripple(p, radius, 1.4f, 1f);
            if (VfxLibrary.Instance != null)
            {
                VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.5f);
            }
            Color hot = new Color(3f, 2.6f, 1.4f);
            AbilityFx.Flare(p + Vector3.up * 1.2f, 10f, hot, 0.35f);
            AbilityFx.Pillar(p, 16f, 2.4f, hot * 0.8f, 0.5f);
            AbilityFx.Shockwave(p, radius * 1.3f, hot, 0.55f);
            AbilityFx.Shockwave(p, radius * 0.8f, hot * 0.4f, 0.8f);
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 44, hot, 11f, 0.75f);
            AbilityFx.Motes(p, 14, hot * 0.5f, radius * 0.6f, 1.8f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, p, 0.8f);
        }
    }

    // ------------------------------------------------------------------------ Glow Trail
    // A dash with a hunter about leaves a wall of glowing plankton where the boat was (then it
    // recharges; a dash in empty water costs nothing). It keeps level with the boat instead of
    // drifting off with the tide, so a creature striking at your old spot runs into it.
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
            public float age = 99f, life, drift;
            public readonly HashSet<Obstacle> hit = new HashSet<Obstacle>();
        }

        readonly List<Mote> motes = new List<Mote>();
        float dropUntil = -1f, nextDrop, nextWake;

        public override void OnDash(BoatController boat)
        {
            int attacking;
            if (wait > 0f || AbilitySystem.CountHostile(boat.transform.position, 26f, out attacking) == 0) return;
            wait = cooldown;
            dropUntil = Time.time + boat.dashDuration + 0.25f;
            nextDrop = 0f;
            LastFired = Time.time;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(16f, 14.5f, 13f, 11.5f, 10f);
            if (playing) wait -= dt * Haste;
            float life = Evolved ? 9f : R(6f, 6.5f, 7f, 7.5f, 8f);
            float radius = R(2.8f, 3f, 3.2f, 3.4f, 3.6f) * (Evolved ? 1.2f : 1f);
            float stun = R(1.5f, 1.65f, 1.8f, 1.95f, 2.1f);

            if (playing && Time.time < dropUntil && Time.time >= nextDrop)
            {
                nextDrop = Time.time + 0.07f;
                Drop(boat.transform.position, life, 0f);
            }
            // Comet Tail: the boat always leaves a little plankton, which falls slowly behind it.
            if (Evolved && playing && Time.time >= nextWake)
            {
                nextWake = Time.time + 0.5f;
                Drop(boat.transform.position - Vector3.forward * 1.2f, 6f, 0.15f * AbilityHelp.Tide);
            }

            foreach (Mote m in motes)
            {
                if (m.age >= m.life) { if (m.go.activeSelf) m.go.SetActive(false); continue; }
                if (playing) { m.age += dt; m.pos.z -= m.drift * dt; }
                float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 6f + m.pos.x);
                m.go.transform.position = new Vector3(m.pos.x, AbilitySystem.WaterHeight(m.pos) + 0.25f, m.pos.z);
                m.go.transform.localScale = Vector3.one * (Evolved ? 0.65f : 0.45f) * pulse;
                float fade = 1f - Mathf.Clamp01((m.age - (m.life - 0.6f)) / 0.6f);
                m.mat.SetFloat(AbilitySystem.FadeId, fade * Mathf.Clamp01(m.age / 0.1f));
                if (playing && m.age < m.life) AbilitySystem.StunAround(m.pos, radius, stun, m.hit);
            }
        }

        void Drop(Vector3 at, float life, float drift)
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
            m.life = life;
            m.drift = drift;
            m.hit.Clear();
            m.go.SetActive(true);
            AbilityFx.Shockwave(at, Evolved ? 1.8f : 1.3f, Plankton * 0.6f, 0.45f);
            AbilityFx.Motes(at, 2, Plankton * 0.7f, 0.6f, 0.8f, 0.3f);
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
        public override void Echo() { }   // a free extra bubble would be too much
        protected override void OnLost() { charges = 0; popT = -1f; }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(40f, 36f, 32f, 28f, 24f);
            Vector3 b = boat.transform.position;
            if (charges < MaxCharges && playing)
            {
                wait -= dt * Haste;
                if (wait <= 0f)
                {
                    charges++;
                    wait = cooldown;
                    if (charges == 1) growT = 0f; else innerGrowT = 0f;
                    AbilitySystem.Ripple(b, 2.5f, 1f, 0.6f);
                    AbilityFx.Shockwave(b, Size * 0.75f, Bubble, 0.5f);
                    AbilityFx.Motes(b, 8, Bubble * 0.8f, 1.6f, 1f, 0.3f);
                }
            }

            if (outer == null)
            {
                outerMat = sys.Glow(Bubble, 0.03f, 2f, 3.2f, 0f, 0.35f);
                outerMat.SetFloat("_Iridescence", 0.7f);
                outer = sys.Shape("Bubble Shield", outerMat);
                innerMat = sys.Glow(Pearl, 0.02f, 1.6f, 2f, 0f, 0.5f);
                innerMat.SetFloat("_Iridescence", 0.45f);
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
            if (charges <= 0 || obstacle.lightDamage <= 0f) return false;   // a harmless bump doesn't pop it
            if (charges >= MaxCharges) wait = cooldown;   // start regrowing from now
            charges--;
            popT = 0f;
            LastFired = Time.time;
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                Vector3 p = boat.transform.position;
                AbilitySystem.Ripple(p, 3.5f, 1.2f, 0.8f);
                if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                Color shell = Evolved ? new Color(2.4f, 1.8f, 2f) : new Color(1f, 1.8f, 2.6f);
                AbilityFx.Flare(p + Vector3.up * 0.8f, 6f, shell, 0.25f);
                AbilityFx.Shockwave(p, 4.5f, shell, 0.45f);
                AbilityFx.Sparks(p + Vector3.up * 0.8f, 34, shell, 7f, 0.55f, 0.2f);
                if (Evolved)
                {
                    // The shell bursts into a flare.
                    AbilitySystem.StunAround(p, 6f, 1.3f);
                    AbilitySystem.Ripple(p, 6f, 1.2f, 0.8f);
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
