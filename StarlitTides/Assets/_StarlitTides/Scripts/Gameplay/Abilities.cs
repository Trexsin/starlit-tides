// Abilities: the light abilities run by AbilitySystem. Each has a job of its own, so no two cards do the
// same thing. This file holds the base class, the things abilities set afloat (SeaGift) and six of them;
// six more are in Abilities.New.cs, Moon Mirror and Bottled Light in Abilities.Light.cs, and Dark Lantern,
// Little Mimic and Tide Memory in Abilities.Night.cs.
//
// Each has 5 ranks (Cards.cs describes them). Numbers per rank are listed with R(rank1, ..., rank5). They
// tick on game time, so they freeze with the level-up screen and the pause menu. At rank 5, with its
// partner blessing, each can evolve (Evolved), which does more of the same job:
//
//   Common     Firefly Lure   collect    fetches an orb you missed          -> Firefly Crown       two at a time, all their light
//              Moonbeam       recover    win back light after a hit         -> Full Moon           half of it, and sooner
//              Starcall       recharge   a blue star feeds your abilities   -> Meteor Shower       two stars, richer and sooner
//              Bottled Light  save       keeps light a full lantern spills  -> Bottled Dawn        a bigger bottle that keeps it all
//   Uncommon   Lantern Flare  push       throws creatures and rocks back    -> Supernova           18 m, and a second wave
//              Lotus Bloom    heal       a flower across the lane           -> Maelstrom           more light, a wide whirl
//   Rare       Wisp Orbit     stun       wisps at your side that stun       -> Constellation       six wisps and stunning threads
//              Glow Trail     trap       a dash leaves a wall that stuns   -> Comet Tail        wider, longer, stuns seven
//              Breakwater     smash      sails through rocks                -> Icebreaker          longer, and every dash
//              Paper Double   decoy      a hunter attacks a paper boat      -> Paper Fleet         three doubles
//              Siren Song     ally       a hunter swims with you            -> Leviathan Lullaby   three of them
//              Moon Mirror    parry      turns back an attack, if timed    -> Eclipse             longer, and stands on after a parry
//              Dark Lantern   hide       attacks go for where you last were -> Midnight Sail     longer, and orbs keep their light
//              Little Mimic   copy       repeats your last active ability -> Perfect Mimic      at full strength
//   Legendary  Bubble Shield  block      takes one hit                      -> Nautilus Shell      two hits
//              Whale Leap     escape     carries you over everything        -> Sky Whale           longer, and it gathers orbs
//              Tide Memory    undo       back 3 s, with the light hits took -> Turning Tide       back 5 s, and sooner
//
// The rarity follows how much further an ability takes an average player (measured on a model of the light
// economy: about 10-20% for a Common, 20-30% Uncommon, 25-45% Rare, 40-55% Legendary). They are a safety
// net: steering is the main defence, so recharges are long. Score is never an ability's purpose.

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
        /// <summary>False for a boat skin's own ability (DragonWakes, WaveRide, BulletTime, IceRoad, KrakensDebt, FromTheAshes): cards don't feed it or count it.</summary>
        public virtual bool FromCard { get { return true; } }
        /// <summary>The rank it should have now, and the key that casts it (-1: none).</summary>
        public virtual int HeldRank { get { return RunCards.Rank(Cards.Find(Id)); } }
        public virtual int Key { get { return RunCards.KeyOf(Cards.Find(Id)); } }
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

        /// <summary>Active abilities: false when there is nothing to use it on (the press is refused, and costs nothing).</summary>
        protected virtual bool CanCast() { return true; }

        /// <summary>An active ability's key went down. A press just before it has recharged still counts;
        /// an earlier one is refused (false).</summary>
        public bool Press()
        {
            if (wait > PressMemory * Haste || !CanCast()) { LastDenied = Time.time; return false; }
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

        /// <summary>Active abilities: this is a good moment to cast it. The ability bar lights up for it.</summary>
        public virtual bool WouldCatch(Vector3 boat) { return false; }

        /// <summary>It can be used now. (Bottled Light can be poured before it is full.)</summary>
        public virtual bool Usable { get { return Ready01 >= 0.999f; } }
        /// <summary>False for an ability with no recharge for others to speed up (Bottled Light).</summary>
        public virtual bool Recharges { get { return true; } }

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
        /// <summary>The lantern just lost 'amount' light to a hit.</summary>
        public virtual void OnHurt(float amount, BoatController boat) { }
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
        /// <summary>False for abilities Echo Lantern can't repeat.</summary>
        public virtual bool Echoes { get { return true; } }

        /// <summary>Starcall: hands back 'share' of the full recharge.</summary>
        public virtual void Refund(float share) { if (wait > 0f) wait = Mathf.Max(0f, wait - cooldown * share); }

        /// <summary>Little Mimic: does its work once more at 'k' (0..1) of its strength, if there is trouble for it
        /// right now (false: not yet). It costs no recharge and doesn't count as a cast.</summary>
        public virtual bool Repeat(BoatController boat, float k) { return false; }
    }

    // ------------------------------------------------------------------------ something to reach
    /// <summary>What an ability sets afloat ahead for the boat to sail to: moonlit water, a fallen star, a
    /// lotus. It drifts in with the tide in open water, and is lost if the boat lets it pass.</summary>
    public class SeaGift
    {
        public Vector3 At { get; private set; }
        public bool Out { get; private set; }

        /// <summary>Puts it 'seconds' of tide ahead, as near to 'x' as there is clear water.</summary>
        public void Place(Vector3 boat, float x, float seconds)
        {
            float half = PlayArea.OrbHalfWidth - 2f;
            float z = boat.z + Mathf.Clamp(AbilityHelp.Tide * seconds, 18f, 60f);
            x = Mathf.Clamp(x, -half, half);
            OrbPlacement.ClearX(ref x, z, 2f, 3f, -half, half);
            At = new Vector3(x, 0f, z);
            Out = true;
        }

        /// <summary>Drifts in with the tide. True in the frame the boat reaches it.</summary>
        public bool Reach(float dt, BoatController boat, float radius)
        {
            if (!Out) return false;
            At += Vector3.back * AbilityHelp.Tide * dt;
            Vector3 d = At - boat.transform.position; d.y = 0f;
            if (d.magnitude <= radius && !boat.IsAirborne) { Out = false; return true; }
            if (d.z < -9f) Out = false;
            return false;
        }

        public void Clear() { Out = false; }
        public Vector3 OnWater(float up) { return new Vector3(At.x, AbilitySystem.WaterHeight(At) + up, At.z); }
    }

    // ------------------------------------------------------------------------ Lantern Flare
    // Active. The lantern flares, and the light throws everything close to the boat back: creatures lose
    // the attack they were making (not the attempt: they come again), and loose rocks slide aside.
    // Supernova: twice as far, and a second wave follows the first.
    public class LanternFlare : Ability
    {
        public LanternFlare(AbilitySystem s) : base(s) { }
        public override string Id { get { return "lantern_flare"; } }

        static readonly Color Warm = new Color(2.4f, 1.6f, 0.65f);
        static readonly Color Nova = new Color(3.2f, 2.8f, 1.9f);
        const float WaveGap = 1.2f, EyeReach = 32f;
        GameObject burst;
        Material mat;
        Light light;
        float burstT = -1f, waveTimer, reach;
        int wavesLeft;
        readonly List<Obstacle> near = new List<Obstacle>();

        float Radius { get { return Evolved ? 18f : R(8f, 8.5f, 9f, 9.5f, 10f); } }

        // An attack is on its way, or a rock is about to hit.
        public override bool WouldCatch(Vector3 b)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null) continue;
                if (o is KrakenEyeBody && o.Stunnable) return true;
                if (o.IsThreatening && o.Stunnable && Within(o, b, Radius)) return true;
            }
            return HuntersWithin(b, Radius, 2) || Breakwater.InPath(BoatController.Instance, 0.6f) != null;
        }

        static bool Within(Obstacle o, Vector3 b, float radius)
        {
            Octopus arm = o as Octopus;
            Vector3 d = (arm != null ? arm.MarkPoint : o.transform.position) - b; d.y = 0f;
            return d.magnitude - o.radius * 0.6f <= radius;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(28f, 26.5f, 25f, 23.5f, 22f);
            Vector3 p = boat.transform.position;
            if (playing) wait -= dt * Haste;
            if (playing && Called())
            {
                wait = cooldown;
                LastFired = Time.time;
                wavesLeft = Evolved ? 2 : 1;
                waveTimer = 0f;
            }
            if (playing && wavesLeft > 0 && (waveTimer -= dt) <= 0f)
            {
                waveTimer = WaveGap;
                wavesLeft--;
                Fire(p, 1f);
            }

            if (burstT >= 0f)
            {
                burstT += dt / 0.4f;
                float t = Mathf.Clamp01(burstT);
                burst.transform.position = new Vector3(p.x, AbilitySystem.WaterHeight(p), p.z);
                burst.transform.localScale = Vector3.one * Mathf.Lerp(1f, reach * 2f, EaseOut(t));
                mat.SetFloat(AbilitySystem.FadeId, Mathf.Pow(1f - t, 1.5f));
                light.intensity = 2.2f * (1f - t) * (1f - t);
                if (burstT >= 1f) { burstT = -1f; burst.SetActive(false); }
            }
        }

        // One smaller wave: half the strength is half the water it covers, and half the push.
        public override bool Repeat(BoatController boat, float k)
        {
            Vector3 p = boat.transform.position;
            if (wavesLeft > 0 || !WouldCatch(p)) return false;
            Fire(p, k);
            return true;
        }

        void Fire(Vector3 p, float k)
        {
            reach = Radius * Mathf.Sqrt(k);
            near.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.isActiveAndEnabled) continue;
                // The Kraken's open eye is far off, but a flare in the dark still blinds it.
                if (Within(o, p, o is KrakenEyeBody && o.Stunnable ? EyeReach : reach)) near.Add(o);
            }
            float metres = (Evolved ? 14f : R(9f, 9.5f, 10f, 10.5f, 11f)) * k;
            foreach (Obstacle o in near)   // (pushing can change the active list)
            {
                if (o is KrakenEyeBody) o.Stun(1f, p); else o.Shove(p, metres);
            }

            if (burst == null)
            {
                mat = sys.Glow(Warm, 0.03f, 1.2f, 1.6f, 0f, 0.2f);
                burst = sys.Shape("Lantern Flare", mat);
                light = sys.PointLight(burst, new Color(1f, 0.8f, 0.5f), 14f, 0f);
            }
            mat.SetColor("_Color", Evolved ? Nova : Warm);
            if (Evolved && wavesLeft == 1 && HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.3f, 0.45f);
            light.range = reach * 2.2f;
            burst.SetActive(true);
            burstT = 0f;
            AbilitySystem.Ripple(p, reach, 1.4f, 0.8f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p + Vector3.up * 0.4f);
            Color fx = Evolved ? new Color(3f, 2.6f, 1.8f) : new Color(2.8f, 1.7f, 0.6f);
            AbilityFx.Flare(p + Vector3.up * 0.9f, Evolved ? 10f : 5f, fx * 0.7f, Evolved ? 0.4f : 0.28f);
            AbilityFx.Sparks(p + Vector3.up * 0.5f, Evolved ? 80 : 40, fx * 0.8f, reach * 1.8f, 0.2f);
            AbilityFx.Motes(p, Evolved ? 30 : 14, fx * 0.35f, reach * 0.55f, 1.4f);
        }

        public override void Hide()
        {
            if (burst != null) burst.SetActive(false);
            burstT = -1f;
            wavesLeft = 0;
        }
    }

    // ------------------------------------------------------------------------ Wisp Orbit
    // Wisps of light circle the boat. A wisp that touches a creature stuns it,
    // dims, and takes a moment to glow again. The one ability that stuns.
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
            cooldown = Evolved ? 12f : R(24f, 22f, 20f, 18f, 16f);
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
        public override bool Echoes { get { return false; } }
        public override void Refund(float share)
        {
            foreach (Wisp w in wisps) if (w.recharge > 0f) w.recharge = Mathf.Max(0f, w.recharge - cooldown * share);
        }
    }

    // ------------------------------------------------------------------------ Moonbeam
    // Passive. After a hit, a column of moonlight falls on the sea ahead. Sail into it before the tide
    // carries it past and part of the light you lost comes back.
    // Full Moon: half of it comes back, and the moon is ready again much sooner.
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

        const float Depth = 3.2f, Height = 34f, MoonHigh = 10.5f, Width = 2.2f, Reach = 3f;
        const float SmallHit = 0.04f;   // a graze isn't worth the moon
        const int Rays = 6;

        class Rig
        {
            public GameObject root;
            public Transform outer, core, moon, sigil;
            public readonly Transform[] rays = new Transform[Rays];
        }

        Rig rig;
        readonly List<Material> mats = new List<Material>();
        readonly SeaGift spot = new SeaGift();
        Light light;
        float age, owed, fade, moteTimer, rippleTimer;

        public override void OnHurt(float amount, BoatController boat)
        {
            if (wait > 0f || spot.Out || amount < SmallHit) return;
            wait = cooldown;
            LastFired = Time.time;
            owed = amount * (Evolved ? 0.5f : R(0.2f, 0.225f, 0.25f, 0.275f, 0.3f));
            Vector3 b = boat.transform.position;
            float side = b.x > 6f ? -1f : b.x < -6f ? 1f : Random.value < 0.5f ? -1f : 1f;
            spot.Place(b, b.x + side * Random.Range(6f, 10f), 3.2f);
            age = 0f;
            if (rig == null)
            {
                rig = Build("Moonbeam");
                GameObject lightGo = new GameObject("Moonbeam Light");
                lightGo.transform.SetParent(sys.transform, false);
                light = sys.PointLight(lightGo, new Color(0.7f, 0.8f, 1f), 16f, 0f);
            }
            rig.root.SetActive(true);
            light.enabled = true;
            AbilityFx.Flare(spot.OnWater(1f), 5f, new Color(1.2f, 1.5f, 2.6f), 0.3f);
            AbilityFx.Pillar(spot.OnWater(0f), Height * 0.6f, Width * 0.5f, new Color(1.2f, 1.4f, 2.4f), 0.35f);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 18f : R(40f, 37f, 34f, 31f, 28f);
            if (playing) wait -= dt * Haste;
            if (rig == null || (!spot.Out && fade <= 0f)) return;
            if (playing && spot.Reach(dt, boat, Reach))
            {
                if (boat.lightMeter != null) boat.lightMeter.Add(owed);
                Vector3 b = boat.transform.position;
                Color moon = new Color(1.1f, 1.35f, 2.4f);
                AbilityFx.Flare(b + Vector3.up, 6f, moon, 0.4f);
                AbilityFx.Motes(b, 26, moon * 0.7f, 1.8f, 3f, 0.35f);
                AbilitySystem.Ripple(b, 4f, 1.4f, 0.9f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.SmallSplash, b, 0.8f);
            }
            if (playing) age += dt;
            fade = Mathf.MoveTowards(fade, spot.Out ? 1f : 0f, dt * 3.5f);
            if (fade <= 0f) { Hide(); return; }

            foreach (Material m in mats) m.SetFloat(AbilitySystem.FadeId, fade);
            Vector3 c = spot.OnWater(-0.6f);
            Place(rig, c, age, fade, 1f);
            light.intensity = 5f * fade;
            light.transform.position = c + Vector3.up * 3f;
            if (!playing || !spot.Out) return;
            moteTimer -= dt;
            if (moteTimer <= 0f)
            {
                moteTimer = 0.07f;
                AbilityFx.Motes(c, 2, new Color(1f, 1.2f, 2f) * fade, Width * 0.8f, 2.4f, 0.35f);
                AbilityFx.Glow(c + Vector3.up * 0.9f, Width * 3f, new Color(0.3f, 0.4f, 0.8f) * fade, 0.14f);
            }
            rippleTimer -= dt;
            if (rippleTimer <= 0f) { rippleTimer = 0.3f; AbilitySystem.Ripple(c, Width * 1.4f, 1.1f, 0.6f); }
        }

        void Place(Rig r, Vector3 c, float age, float fade, float side)
        {
            float land = Mathf.Clamp01(age / 0.35f);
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

        public override void Hide()
        {
            if (rig != null) rig.root.SetActive(false);
            if (light != null) light.enabled = false;
            spot.Clear();
            fade = 0f;
        }
    }

    // ------------------------------------------------------------------------ Starcall
    // Passive. Now and then a blue star falls into the sea ahead. Catch it and it gives your other
    // abilities part of their recharge back. (The golden stars are Starburst's: these are blue, with a
    // thin blue beam over them.) It is only offered once you hold another ability.
    // Meteor Shower: two stars at a time, on both sides of you, each worth more, and sooner.
    public class Starcall : Ability
    {
        public Starcall(AbilitySystem s) : base(s) { }
        public override string Id { get { return "starcall"; } }

        static readonly Color Trail = new Color(0.45f, 0.75f, 1f);
        static readonly Color Blue = new Color(0.45f, 1.1f, 3f);
        const float FallTime = 0.6f, Reach = 2.6f;

        class Star
        {
            public readonly SeaGift gift = new SeaGift();
            public GameObject go;
            public Transform gem;
            public Material mat;
            public Light light;
            public float age;
            public bool landed;
        }

        readonly Star[] stars = new Star[2];
        float moteTimer;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 28f : R(50f, 47.5f, 45f, 42.5f, 40f);
            if (playing)
            {
                wait -= dt * Haste;
                if (wait <= 0f && sys.AnyRecharging(this)) Call(boat.transform.position);
                moteTimer -= dt;
            }
            foreach (Star s in stars)
            {
                if (s == null) continue;
                if (playing && s.gift.Out)
                {
                    s.age += dt;
                    if (s.gift.Reach(dt, boat, s.landed ? Reach : -1f)) Catch(boat);
                }
                bool show = s.gift.Out && s.landed;
                if (s.go.activeSelf != show) s.go.SetActive(show);
                if (!show) continue;
                float bob = Mathf.Sin(Time.time * 2.6f) * 0.15f;
                s.go.transform.position = s.gift.OnWater(1.2f + bob);
                s.gem.localRotation = Quaternion.Euler(0f, Time.time * 120f, 0f);
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 5f);
                s.gem.localScale = Vector3.one * 2.4f * pulse;
                s.light.intensity = 2.4f * pulse;
                if (playing && moteTimer <= 0f) AbilityFx.Motes(s.go.transform.position, 1, Blue * 0.5f, 0.7f, 1.6f, 0.3f);
            }
            if (moteTimer <= 0f) moteTimer = 0.12f;
        }

        void Call(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            float side = Random.value < 0.5f ? -1f : 1f;
            for (int i = 0; i < (Evolved ? 2 : 1); i++)
            {
                if (stars[i] == null) stars[i] = Make();
                Star s = stars[i];
                float x = b.x + (i == 0 ? side : -side) * Random.Range(5f, 11f);
                if (!Evolved && Mathf.Abs(x) > PlayArea.OrbHalfWidth - 2f) x = 2f * b.x - x;
                s.gift.Place(b, x, 3.6f);
                s.age = 0f;
                s.landed = false;
                Fall(s);
            }
        }

        void Fall(Star s)
        {
            Vector3 to = s.gift.At + Vector3.back * AbilityHelp.Tide * FallTime;   // where the tide will have it by then
            to.y = AbilitySystem.WaterHeight(to);
            GameObject prefab = PowerUpManager.Instance != null ? PowerUpManager.Instance.shootingStarPrefab : null;
            GameObject go = prefab != null ? PoolManager.Spawn(prefab, to + new Vector3(s.gift.At.x >= 0f ? 30f : -30f, 65f, 40f), Quaternion.identity) : null;
            ShootingStar star = go != null ? go.GetComponent<ShootingStar>() : null;
            if (star != null) star.Launch(go.transform.position, to, FallTime, Trail, null);
            sys.StartCoroutine(Land(s));
        }

        System.Collections.IEnumerator Land(Star s)
        {
            yield return new WaitForSeconds(FallTime);
            if (!s.gift.Out || s.landed) yield break;
            s.landed = true;
            Vector3 p = s.gift.OnWater(0f);
            AbilitySystem.Ripple(p, 3f, 1.4f, 1f);
            AbilityFx.Flare(p + Vector3.up, 6f, Blue, 0.35f);
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 26, Blue, 8f, 0.75f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, p, 0.7f);
        }

        void Catch(BoatController boat)
        {
            sys.FeedOthers(this, Evolved ? 0.4f : R(0.2f, 0.225f, 0.25f, 0.275f, 0.3f));
            Vector3 b = boat.transform.position;
            AbilitySystem.Ripple(b, 3f, 1.2f, 0.8f);
            AbilityFx.Flare(b + Vector3.up, 6f, Blue, 0.35f);
            AbilityFx.Sparks(b + Vector3.up * 0.8f, 30, Blue, 6f, 0.7f, 0.2f);
            AbilityFx.Motes(b, 18, Blue * 0.6f, 1.6f, 2.6f, 0.32f);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#7FC4FF>Abilities charged</color>");
        }

        Star Make()
        {
            Star s = new Star { go = new GameObject("Blue Star") };
            s.go.transform.SetParent(sys.transform, false);
            s.mat = sys.Glow(Blue, 1.4f, 0.8f, 1.6f, 0f, 0.3f);
            s.gem = PropLook.Child(s.go.transform, "Star", PropMeshes.Get(PropShape.Star), s.mat).transform;
            MeshRenderer flare = PropLook.Child(s.go.transform, "Twinkle", PropMeshes.Twinkle, sys.Glow(Blue * 0.8f, 1f, 0f, 0f));
            flare.transform.localScale = Vector3.one * 5.5f;
            flare.gameObject.AddComponent<FaceCamera>();
            GameObject beam = sys.Shape("Beam", sys.Glow(new Color(0.15f, 0.5f, 1.8f), 0.7f, 1f, 0f, 1f, 0.4f), true);
            beam.transform.SetParent(s.go.transform, false);
            beam.transform.localScale = new Vector3(0.8f, 22f, 0.8f);
            beam.SetActive(true);
            s.light = sys.PointLight(s.go, new Color(0.45f, 0.7f, 1f), 9f, 2.4f);
            s.go.SetActive(false);
            return s;
        }

        public override void Refund(float share) { }   // (it never feeds itself)

        public override void Hide()
        {
            foreach (Star s in stars) if (s != null) { s.gift.Clear(); s.go.SetActive(false); }
        }
    }

    // ------------------------------------------------------------------------ Glow Trail
    // A dash with a hunter about leaves a wall of glowing plankton where the boat was. It keeps level with
    // the boat instead of drifting off with the tide, so a hunter coming for you swims into it and is
    // stunned. A wall stuns each hunter once and only so many in all, then it bursts: without that limit one
    // dash stopped a whole pack, over and over (it cut the hits taken by more than three quarters). A dash
    // in empty water costs nothing.
    // Comet Tail: a wider wall that lasts longer, stuns seven for longer and comes back sooner.
    public class GlowTrail : Ability
    {
        public GlowTrail(AbilitySystem s) : base(s) { }
        public override string Id { get { return "glow_trail"; } }

        static readonly Color Plankton = new Color(0.5f, 2.2f, 1.4f);
        const float HunterRange = 26f;

        class Mote
        {
            public GameObject go;
            public Material mat;
            public WaterDisturber water;
            public Vector3 pos;
            public float age = 99f, life, drift;
            public bool wall;      // catches hunters (the rest is only Comet Tail's wake)
        }

        readonly List<Mote> motes = new List<Mote>();
        readonly List<Obstacle> caught = new List<Obstacle>();
        readonly HashSet<Obstacle> stunned = new HashSet<Obstacle>();   // by this wall
        float dropUntil = -1f, nextDrop, nextWake;
        int room;                  // hunters this wall can still hold

        public override void OnDash(BoatController boat)
        {
            int attacking;
            if (wait > 0f || AbilitySystem.CountHostile(boat.transform.position, HunterRange, out attacking) == 0) return;
            wait = cooldown;
            room = Evolved ? 7 : Rank >= 4 ? 4 : 3;
            stunned.Clear();
            foreach (Mote m in motes) if (m.wall) Fade(m);   // (one wall at a time)
            dropUntil = Time.time + boat.dashDuration + 0.25f;
            nextDrop = 0f;
            LastFired = Time.time;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 11f : R(16f, 15.5f, 15f, 14f, 13f);
            if (playing) wait -= dt * Haste;
            float reach = Evolved ? 3.8f : R(3f, 3.1f, 3.2f, 3.3f, 3.4f);

            if (playing && room > 0 && Time.time < dropUntil && Time.time >= nextDrop)
            {
                nextDrop = Time.time + 0.07f;
                Drop(boat.transform.position, Evolved ? 9f : R(6f, 6.5f, 7f, 7.5f, 8f), 0f, reach);
            }
            // Comet Tail leaves a little plankton behind the boat all the time, for the look of it.
            if (Evolved && playing && !boat.IsAirborne && Time.time >= nextWake)
            {
                nextWake = Time.time + 0.16f;
                Drop(boat.transform.position - Vector3.forward * 1.3f, 1.7f, AbilityHelp.Tide, 0f);
            }

            foreach (Mote m in motes)
            {
                if (m.age >= m.life) { if (m.go.activeSelf) m.go.SetActive(false); continue; }
                if (playing) { m.age += dt; m.pos.z -= m.drift * dt; }
                float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 6f + m.pos.x);
                m.go.transform.position = new Vector3(m.pos.x, AbilitySystem.WaterHeight(m.pos) + 0.25f, m.pos.z);
                m.go.transform.localScale = Vector3.one * (!m.wall ? 0.3f : Evolved ? 0.65f : 0.45f) * pulse;
                float fade = Mathf.Clamp01((m.life - m.age) / 0.6f);
                m.mat.SetFloat(AbilitySystem.FadeId, fade * Mathf.Clamp01(m.age / 0.1f));
                m.water.strength = (m.wall ? 1.2f : 0.8f) * fade;
                if (playing && m.wall && room > 0) Catch(m.pos, reach);
            }
        }

        void Catch(Vector3 at, float reach)
        {
            caught.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                // (a jellyfish only passing by, or the Kraken's eye, doesn't use the wall up)
                Obstacle o = thing as Obstacle;
                if (o == null || o is KrakenEyeBody || !o.Stunnable || !o.IsHostile || stunned.Contains(o)) continue;
                Vector3 d = o.transform.position - at; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= reach) caught.Add(o);
            }
            foreach (Obstacle o in caught)   // (stunning can change the active list)
            {
                if (room <= 0) break;
                room--;
                stunned.Add(o);
                o.Stun(Evolved ? 3.5f : R(1.5f, 1.65f, 1.8f, 1.95f, 2.1f), at);
                Vector3 p = o.transform.position;
                AbilityFx.StunBurst(p);
                AbilityFx.Flare(p + Vector3.up * 0.8f, 4f, Plankton, 0.3f);
            }
            if (room > 0) return;
            foreach (Mote m in motes)
            {
                if (!m.wall || m.age >= m.life) continue;
                Fade(m);
                AbilityFx.Motes(m.pos, 5, Plankton * 0.7f, 1f, 1f, 0.3f);
            }
        }

        static void Fade(Mote m) { m.life = Mathf.Min(m.life, m.age + 0.5f); }

        void Drop(Vector3 at, float life, float drift, float reach)
        {
            Mote m = null;
            foreach (Mote candidate in motes) if (!candidate.go.activeSelf) { m = candidate; break; }
            if (m == null)
            {
                if (motes.Count >= 30) return;
                m = new Mote { mat = sys.Glow(Plankton, 1.8f, 0.6f, 2f, 0f, 0.5f) };
                m.go = sys.Shape("Plankton Glow", m.mat);
                m.water = m.go.AddComponent<WaterDisturber>();
                m.water.maxHeightAboveWater = 1.5f;
                motes.Add(m);
            }
            m.wall = reach > 0f;
            m.water.radius = m.wall ? 1.6f : 1.1f;
            m.pos = new Vector3(at.x, 0f, at.z);
            m.age = 0f;
            m.life = life;
            m.drift = drift;
            m.go.SetActive(true);
            AbilityFx.Motes(at, m.wall ? 2 : 1, Plankton * 0.7f, 0.6f, 0.8f, 0.3f);
        }

        public override void Hide()
        {
            foreach (Mote m in motes) { m.go.SetActive(false); m.age = 99f; }
            dropUntil = -1f;
            room = 0;
        }
    }

    // ------------------------------------------------------------------------ Bubble Shield
    // A bubble around the boat that takes one hit for you, pops, and slowly
    // grows back. Nautilus Shell: two layers, so two hits, and it grows back sooner.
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
        public override bool Echoes { get { return false; } }
        protected override void OnLost() { charges = 0; popT = -1f; }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 55f : R(110f, 101f, 92f, 83f, 75f);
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
            }
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.25f, 0.3f);
            if (HudView.Instance != null) HudView.Instance.Popup("Blocked");
            return true;
        }

        public override void Hide()
        {
            if (outer != null) outer.SetActive(false);
            if (inner != null) inner.SetActive(false);
        }
    }
}
