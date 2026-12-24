// Abilities.New: the six abilities that do something other than a plain stun
// around the boat. Like the others they have 5 ranks (Cards.cs describes them)
// and evolve at rank 5 with their partner blessing. Siren Song, Lotus Bloom and
// Whale Song are active (cast with a key); the rest work by themselves.
//
//   Firefly Lure  (Common)     a firefly fetches an orb you would miss, for half its light
//                 -> Firefly Crown     two at a time, twice as often, from further away, full light
//   Paper Cranes  (Common)     homing paper cranes, one to a hunter
//                 -> Thousand Cranes   twice as often, and a flock of five on every dash
//   Siren Song    (Rare)       a lullaby: nothing in earshot starts an attack while it lasts
//                 -> Leviathan Lullaby the sea falls asleep: a wide stun and a longer, wider lull
//   Lotus Bloom   (Rare)       a lotus opens round the boat, stuns what swims in and draws in orbs
//                 -> Maelstrom         twice as wide, open for longer
//   Breakwater    (Rare)       a rock that hits the boat bursts into orbs instead
//                 -> Icebreaker        twice as often, the chunks stun, and a dash smashes rocks for free
//   Whale Song    (Legendary)  a spirit whale swims beside you, takes every hit, and its song ends hunts for good
//                 -> Sky Whale         sooner, and the whale leaves into the sky and drops stars on the next attackers

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    static class AbilityHelp
    {
        public static float Tide { get { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f; } }

        /// <summary>Hostile creatures light can stun within 'radius' of 'centre'.</summary>
        public static List<Obstacle> CreaturesNear(Vector3 centre, float radius, List<Obstacle> into)
        {
            into.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable || !o.IsHostile || !o.isActiveAndEnabled) continue;
                Vector3 d = o.transform.position - centre; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= radius) into.Add(o);
            }
            return into;
        }

        /// <summary>A falling star (Starcall's) onto a creature; its light stuns everything around where it lands.</summary>
        public static void StarStrike(Obstacle target, float radius, float stun)
        {
            if (target == null) return;
            AbilitySystem.Claim(target, 1f);
            Vector3 to = target.transform.position; to.y = AbilitySystem.WaterHeight(to);
            GameObject prefab = PowerUpManager.Instance != null ? PowerUpManager.Instance.shootingStarPrefab : null;
            ShootingStar star = null;
            if (prefab != null)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 from = to + new Vector3(side * 30f, 65f, 40f);
                GameObject go = PoolManager.Spawn(prefab, from, Quaternion.identity);
                star = go != null ? go.GetComponent<ShootingStar>() : null;
                if (star != null)
                {
                    star.Launch(from, to, 0.5f, new Color(1f, 0.92f, 0.6f), () => Land(target, to, radius, stun));
                    AbilityFx.Reticle(to, radius, new Color(2.2f, 1.9f, 1f), 0.5f);
                }
            }
            if (star == null) Land(target, to, radius, stun);
        }

        static void Land(Obstacle target, Vector3 fallback, float radius, float stun)
        {
            Vector3 p = target != null && target.isActiveAndEnabled ? target.transform.position : fallback;
            p.y = AbilitySystem.WaterHeight(p);
            AbilitySystem.StunAround(p, radius, stun);
            AbilitySystem.Ripple(p, radius, 1.3f, 0.9f);
            Color hot = new Color(3f, 2.6f, 1.4f);
            AbilityFx.Flare(p + Vector3.up * 1.2f, 8f, hot, 0.3f);
            AbilityFx.Pillar(p, 14f, 2f, hot * 0.7f, 0.45f);
            AbilityFx.Shockwave(p, radius * 1.3f, hot, 0.5f);
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 30, hot, 10f, 0.7f);
        }
    }

    // ------------------------------------------------------------------------ Firefly Lure
    // Fireflies hover over the lantern. When one is ready it darts to an orb
    // the boat is about to miss (off to the side or already level with you),
    // brings it home and the lantern drinks half its light.
    public class FireflyLure : Ability
    {
        public FireflyLure(AbilitySystem s) : base(s) { }
        public override string Id { get { return "firefly_lure"; } }

        static readonly Color Fly = new Color(1.6f, 2.2f, 0.7f);
        const float FlightTime = 0.38f;
        float Range { get { return Evolved ? 16f : 10f; } }

        class Firefly
        {
            public GameObject go;
            public Light light;
            public Orb target;
            public Vector3 from;
            public float t = -1f;
        }

        readonly Firefly[] flies = new Firefly[2];
        readonly List<Orb> picked = new List<Orb>();

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(7f, 6f, 5f, 4.5f, 4f) * (Evolved ? 0.5f : 1f);
            Vector3 b = boat.transform.position;
            int count = Evolved ? 2 : 1;
            for (int i = 0; i < flies.Length; i++)
            {
                if (flies[i] != null) continue;
                Firefly f = new Firefly();
                f.go = sys.Shape("Firefly", sys.Glow(Fly, 1.8f, 0.7f, 1.8f, 0f, 0.5f));
                f.light = sys.PointLight(f.go, new Color(0.85f, 1f, 0.45f), 3.5f, 1.2f);
                flies[i] = f;
            }
            if (playing) wait -= dt * Haste;

            if (playing && wait <= 0f)
            {
                picked.Clear();
                for (int i = 0; i < count; i++)
                {
                    Orb orb = FindMissedOrb(b);
                    if (orb == null) break;
                    picked.Add(orb);
                    Firefly f = flies[i];
                    f.target = orb;
                    f.from = f.go.activeSelf ? f.go.transform.position : b + Vector3.up * 1.4f;
                    f.t = 0f;
                }
                if (picked.Count > 0) { wait = cooldown; LastFired = Time.time; }
            }

            for (int i = 0; i < flies.Length; i++)
            {
                Firefly f = flies[i];
                bool used = i < count;
                f.go.SetActive(used);
                if (!used) { f.t = -1f; continue; }
                float time = Time.time + i * 2.1f;
                Vector3 home = b + new Vector3(Mathf.Cos(time * 2.2f) * 1.1f, 1.5f + Mathf.Sin(time * 3.1f) * 0.2f, Mathf.Sin(time * 2.2f) * 0.8f);
                if (f.t < 0f)
                {
                    f.go.transform.position = Vector3.Lerp(f.go.transform.position, home, 1f - Mathf.Exp(-dt * 8f));
                }
                else
                {
                    if (playing) f.t += dt / FlightTime;
                    bool alive = f.target != null && f.target.isActiveAndEnabled && !f.target.isHidden;
                    Vector3 to = alive ? f.target.transform.position + Vector3.up * 0.5f : home;
                    float k = Mathf.Clamp01(f.t);
                    Vector3 p = Vector3.Lerp(f.from, to, EaseOut(k));
                    p.y += Mathf.Sin(k * Mathf.PI) * 1.2f;
                    f.go.transform.position = p;
                    if (f.t >= 1f)
                    {
                        if (alive) Fetch(f.target, boat);
                        f.target = null;
                        f.t = -1f;
                    }
                }
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 9f + i);
                f.go.transform.localScale = Vector3.one * (f.t >= 0f ? 0.3f : 0.22f) * pulse;
                f.light.intensity = (f.t >= 0f ? 1.8f : 0.9f) * pulse;
            }
        }

        // An orb within reach the boat won't sail through by itself: off to the side, or level with the boat.
        Orb FindMissedOrb(Vector3 b)
        {
            Orb best = null;
            float bestD = Range;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb o = thing as Orb;
                if (o == null || o.GetType() != typeof(Orb) || o.isHidden || !o.isActiveAndEnabled || picked.Contains(o)) continue;
                bool taken = false;
                foreach (Firefly f in flies) if (f != null && f.target == o) taken = true;
                if (taken) continue;
                Vector3 d = o.transform.position - b; d.y = 0f;
                if (d.z > Range * 0.8f || d.z < -3f) continue;
                bool missed = Mathf.Abs(d.x) > 2.6f || d.z < 0.8f;
                if (!missed) continue;
                float dist = d.magnitude;
                if (dist < bestD) { bestD = dist; best = o; }
            }
            return best;
        }

        void Fetch(Orb orb, BoatController boat)
        {
            if (!Evolved) orb.lightValue *= 0.5f;
            Vector3 p = orb.transform.position;
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 10, Fly, 4f, 0.5f, 0.16f);
            orb.Collect(boat);
            Vector3 b = boat.transform.position;
            AbilityFx.Glow(b + Vector3.up * 1.2f, 2.5f, Fly * 0.4f, 0.3f);
        }

        public override void Hide()
        {
            foreach (Firefly f in flies) if (f != null) { f.go.SetActive(false); f.t = -1f; f.target = null; }
        }
    }

    // ------------------------------------------------------------------------ Paper Cranes
    // The boat folds paper cranes from its own sail and sends them after the
    // nearest creatures. A crane glides in, pecks, and its light stuns.
    public class PaperCranes : Ability
    {
        public PaperCranes(AbilitySystem s) : base(s) { }
        public override string Id { get { return "paper_cranes"; } }

        static readonly Color Paper = new Color(2.2f, 2.1f, 1.8f);
        const float Speed = 20f, Range = 26f;

        class Crane
        {
            public GameObject go;
            public Transform wings;
            public TrailRenderer trail;
            public Obstacle target;
            public Vector3 pos, vel;
            public float life;
        }

        readonly List<Crane> cranes = new List<Crane>();
        readonly List<Obstacle> near = new List<Obstacle>();
        Material paperMat;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(20f, 19f, 18f, 17f, 16f) * (Evolved ? 0.5f : 1f);
            if (playing) wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (playing && wait <= 0f)
            {
                // One crane to a creature. Folding fewer than it could takes that much less time.
                int n = Mathf.RoundToInt(R(1f, 1f, 2f, 2f, 3f)), sent = Launch(b, n);
                if (sent > 0) { wait = cooldown * sent / n; LastFired = Time.time; }
            }

            float stun = R(0.6f, 0.65f, 0.7f, 0.8f, 0.9f);
            foreach (Crane c in cranes)
            {
                if (!c.go.activeSelf) continue;
                if (playing)
                {
                    c.life += dt;
                    bool alive = c.target != null && c.target.isActiveAndEnabled && c.target.Stunnable;
                    if (!alive && AbilitySystem.Targets(b, Range, near).Count > 0)
                    {
                        // Something else got to it first: on to the next one.
                        c.target = near[0];
                        AbilitySystem.Claim(c.target, 2.4f);
                        c.life = Mathf.Min(c.life, 0.6f);
                        alive = true;
                    }
                    Vector3 aim = alive ? c.target.transform.position + Vector3.up * 0.6f : c.pos + c.vel;
                    Vector3 want = (aim - c.pos).normalized * Speed;
                    c.vel = Vector3.Lerp(c.vel, want, 1f - Mathf.Exp(-dt * (3f + c.life * 6f)));
                    c.pos += c.vel * dt;
                    c.pos.z -= AbilityHelp.Tide * 0.1f * dt;
                    if (alive && Vector3.Distance(c.pos, aim) < 1.1f + c.target.radius * 0.5f)
                    {
                        Peck(c.pos, stun);
                        c.go.SetActive(false);
                        continue;
                    }
                    if (c.life > 2.4f || (!alive && c.life > 0.6f)) { Fade(c); continue; }
                }
                c.go.transform.position = c.pos;
                if (c.vel.sqrMagnitude > 0.01f) c.go.transform.rotation = Quaternion.LookRotation(c.vel.normalized, Vector3.up);
                float flap = Mathf.Sin(Time.time * 18f + c.life * 3f);
                c.wings.localScale = new Vector3(1.4f + 0.5f * flap, 0.35f, 0.9f);
            }
        }

        public override void OnDash(BoatController boat)
        {
            if (!Evolved) return;
            if (Launch(boat.transform.position, 5) > 0) LastFired = Time.time;
        }

        int Launch(Vector3 b, int count)
        {
            AbilitySystem.Targets(b, Range, near);
            count = Mathf.Min(count, near.Count);
            if (count == 0) return 0;
            for (int i = 0; i < count; i++)
            {
                Obstacle target = near[i];
                AbilitySystem.Claim(target, 2.4f);
                Crane c = Get();
                float side = (i % 2 == 0 ? 1f : -1f) * (0.5f + i * 0.3f);
                c.pos = b + new Vector3(side * 0.4f, 2.2f, -0.4f);
                c.vel = new Vector3(side * 6f, 6f, 4f);
                c.target = target;
                c.life = 0f;
                c.go.SetActive(true);
                c.trail.Clear();
                AbilityFx.Flare(c.pos, 1.4f, Paper * 0.6f, 0.2f);
            }
            AbilityFx.Motes(b + Vector3.up * 2f, 6, Paper * 0.4f, 0.8f, 1f, 0.25f);
            return count;
        }

        Crane Get()
        {
            foreach (Crane c in cranes) if (!c.go.activeSelf) return c;
            if (paperMat == null) paperMat = sys.Glow(Paper, 1.3f, 0.8f, 1.6f, 0f, 0.2f);
            Crane n = new Crane();
            n.go = new GameObject("Paper Crane");
            n.go.transform.SetParent(sys.transform, false);
            MeshRenderer body = PropLook.Child(n.go.transform, "Body", PropMeshes.Get(PropShape.Chevron), paperMat);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.35f, 0.9f, 0.35f);
            n.wings = PropLook.Child(n.go.transform, "Wings", PropMeshes.Get(PropShape.Shard), paperMat).transform;
            n.wings.localRotation = Quaternion.Euler(0f, 0f, 90f);
            n.trail = n.go.AddComponent<TrailRenderer>();
            n.trail.sharedMaterial = AbilityFx.RibbonMaterial;
            n.trail.time = 0.25f;
            n.trail.widthMultiplier = 0.18f;
            n.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Paper * 0.35f, 0f), new GradientColorKey(Paper * 0.2f, 1f) },
                      new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            n.trail.colorGradient = g;
            n.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            n.trail.receiveShadows = false;
            n.go.SetActive(false);
            cranes.Add(n);
            return n;
        }

        static void Peck(Vector3 p, float stun)
        {
            AbilitySystem.StunAround(p, 1.6f, stun);
            AbilitySystem.Ripple(p, 1.8f, 1f, 0.5f);
            AbilityFx.Flare(p, 3f, Paper, 0.22f);
            AbilityFx.Shockwave(p, 2.2f, Paper * 0.6f, 0.35f);
            AbilityFx.Sparks(p, 16, Paper, 6f, 0.4f, 0.16f);
        }

        static void Fade(Crane c)
        {
            AbilityFx.Motes(c.pos, 4, Paper * 0.3f, 0.4f, 0.6f, 0.2f);
            c.go.SetActive(false);
        }

        public override void Hide()
        {
            foreach (Crane c in cranes) c.go.SetActive(false);
        }
    }

    // ------------------------------------------------------------------------ Siren Song
    // Active. A lullaby rolls out over the water in soft lilac motes. For as long as it's
    // sung, nothing that hears it starts an attack (AttackDirector.Lull); a creature
    // already striking is shaken out of it.
    public class SirenSong : Ability
    {
        public SirenSong(AbilitySystem s) : base(s) { }
        public override string Id { get { return "siren_song"; } }

        static readonly Color Song = new Color(1.6f, 1.1f, 2.4f);
        readonly List<Obstacle> near = new List<Obstacle>();
        float ringT = -1f, songLeft, hushTimer;
        Vector3 ringAt;

        float Radius { get { return Evolved ? 24f : 18f; } }

        public override bool WouldCatch(Vector3 b) { return HuntersWithin(b, Radius, 2); }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(25f, 23.5f, 22f, 20.5f, 19f);
            if (playing) wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (playing && Called()) Sing(b);
            if (songLeft > 0f && playing)
            {
                songLeft -= dt;
                hushTimer -= dt;
                if (hushTimer <= 0f) { hushTimer = 0.25f; Hush(b); }
            }

            // Three rings follow the first, a beat apart.
            if (ringT >= 0f && playing)
            {
                float before = ringT;
                ringT += dt;
                for (int i = 1; i <= 3; i++)
                    if (before < i * 0.22f && ringT >= i * 0.22f) AbilityFx.Shockwave(ringAt, Radius * (1f - i * 0.15f), Song * (0.4f - i * 0.08f), 0.9f);
                if (ringT > 1f) ringT = -1f;
            }
        }

        void Sing(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            AbilityHelp.CreaturesNear(b, Radius, near);
            songLeft = Evolved ? 9f : R(5f, 5.5f, 6f, 6.5f, 7f);
            hushTimer = 0f;
            if (Evolved) AbilitySystem.StunAround(b, Radius, 2f);
            foreach (Obstacle o in near)
            {
                if (!Evolved && o.IsThreatening) o.Stun(0.5f, b);
                AbilityFx.Motes(o.transform.position + Vector3.up * 0.8f, 6, Song * 0.6f, 0.8f, 1.6f, 0.3f);
            }
            ringAt = b;
            ringT = 0f;
            AbilitySystem.Ripple(b, 5f, 1.1f, 1f);
            AbilityFx.Flare(b + Vector3.up * 1.2f, 5f, Song, 0.4f);
            AbilityFx.Shockwave(b, Radius, Song * 0.6f, 0.9f);
            AbilityFx.Motes(b, 16, Song * 0.5f, 2.5f, 2f, 0.35f);
            if (Evolved && HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.15f, 0.4f);
        }

        // Whatever is in earshot now, newcomers too, can't start an attack.
        void Hush(Vector3 b)
        {
            foreach (Obstacle o in AbilityHelp.CreaturesNear(b, Radius, near))
            {
                AttackDirector.Lull(o, 0.6f);
                if (Random.value < 0.35f) AbilityFx.Motes(o.transform.position + Vector3.up * 0.8f, 1, Song * 0.5f, 0.6f, 1.4f, 0.28f);
            }
            AbilityFx.Motes(b, 1, Song * 0.45f, 2.2f, 1.6f, 0.3f);
        }

        public override void Hide() { ringT = -1f; songLeft = 0f; }
    }

    // ------------------------------------------------------------------------ Lotus Bloom
    // Active. A lotus of light opens round the boat and rides
    // along with it. For as long as it's open, whatever swims into the petals is
    // stunned (once per bloom) and loose orbs drift in to the lantern.
    // Maelstrom: a second, wider crown of petals spins round the first.
    //
    // The look: two crowns of cupped petals that open out of a bud, float on the
    // waves and fold up again. Petals, never a flat disc or a ring on the water.
    public class LotusBloom : Ability
    {
        public LotusBloom(AbilitySystem s) : base(s) { }
        public override string Id { get { return "lotus_bloom"; } }

        static readonly Color Rose = new Color(1.6f, 0.35f, 0.75f);
        static readonly Color Heart = new Color(1.7f, 0.8f, 0.85f);
        static readonly Color Whirl = new Color(0.35f, 1.3f, 1.7f);
        const float OpenTime = 0.5f, CloseTime = 0.5f;
        const float Petals = 4.5f;   // reach of the lotus itself
        GameObject root;
        Transform outer, inner, whirl;
        Material outerMat, innerMat, whirlMat;
        Light light;
        float age = -1f, spin, moteTimer, pulse;
        readonly HashSet<Obstacle> caught = new HashSet<Obstacle>();

        float Radius { get { return Evolved ? Petals * 2f : Petals; } }
        float Life { get { return Evolved ? 6f : R(3f, 3.4f, 3.8f, 4.2f, 4.6f); } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(25f, 23.5f, 22f, 20.5f, 19f);
            Vector3 b = boat.transform.position;
            if (playing) wait -= dt * Haste;
            if (playing && age < 0f && Called()) Open(b);
            if (age < 0f) return;

            if (playing)
            {
                age += dt;
                if (age >= Life) { Hide(); return; }
                AbilitySystem.OrbPull = Radius;
                if (AbilitySystem.StunAround(b, Radius, R(1f, 1.15f, 1.3f, 1.45f, 1.6f), caught) > 0) pulse = 1f;
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 2.5f);
                spin += dt;
                moteTimer -= dt;
                if (moteTimer <= 0f)
                {
                    moteTimer = 0.14f;
                    AbilityFx.Motes(b, 1, Rose * 0.5f, Petals * 0.8f, 1.1f, 0.28f);
                    if (Evolved) AbilityFx.Motes(b, 1, Whirl * 0.5f, Radius * 0.9f, 0.7f, 0.3f);
                }
            }
            Place(b);
        }

        // A creature is nearly on you: opened any earlier, it would fold before the attack lands.
        public override bool WouldCatch(Vector3 b)
        {
            int attacking;
            if (AbilitySystem.CountHostile(b, 6f, out attacking) > 0) return true;
            AbilitySystem.CountHostile(b, Evolved ? 14f : 9f, out attacking);
            return attacking > 0;
        }

        void Place(Vector3 b)
        {
            // Float on the waves: height and tilt from the water around the boat.
            const float Reach = 3f;
            float left = Water(b, -Reach, 0f), right = Water(b, Reach, 0f), back = Water(b, 0f, -Reach), front = Water(b, 0f, Reach);
            Vector3 up = new Vector3(left - right, Reach * 2f, back - front).normalized;
            root.transform.position = new Vector3(b.x, (left + right + back + front) * 0.25f + 0.15f, b.z);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);

            // Out of a tall, narrow bud into a wide flower, and back into the bud at the end.
            float close = Mathf.Clamp01((age - (Life - CloseTime)) / CloseTime);
            float open = Spring(Mathf.Clamp01(age / OpenTime)) * (1f - close * close);
            float fade = Mathf.Clamp01(age / 0.12f) * (1f - close * close) * (1f + 0.6f * pulse);
            float wide = Mathf.LerpUnclamped(0.3f, 1f, open) * (1f + 0.05f * pulse), tall = Mathf.LerpUnclamped(2.6f, 1f, open);
            Crown(outer, Petals, wide, tall, spin * 14f);
            Crown(inner, Petals * 0.62f, wide, tall * 2f, 22.5f - spin * 10f);
            outerMat.SetFloat(AbilitySystem.FadeId, fade);
            innerMat.SetFloat(AbilitySystem.FadeId, fade);
            whirl.gameObject.SetActive(Evolved);
            if (Evolved)
            {
                Crown(whirl, Radius, wide, tall, -spin * 150f);
                whirl.localPosition = Vector3.up * 0.3f;   // wider than a wave: ride a little higher
                whirlMat.SetFloat(AbilitySystem.FadeId, fade);
            }
            light.range = Radius * 2f;
            light.intensity = 1.2f * fade;
        }

        static float Water(Vector3 b, float x, float z) { return AbilitySystem.WaterHeight(new Vector3(b.x + x, 0f, b.z + z)); }

        static void Crown(Transform t, float radius, float wide, float tall, float yaw)
        {
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.localScale = new Vector3(radius * wide, radius * tall, radius * wide);
        }

        // 0 to 1, opening a touch too far before it settles.
        static float Spring(float t)
        {
            float x = t - 1f;
            return 1f + 2.2f * x * x * x + 1.2f * x * x;
        }

        void Open(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            if (root == null)
            {
                root = new GameObject("Lotus Bloom");
                root.transform.SetParent(sys.transform, false);
                outerMat = sys.Glow(Rose, 0.34f, 0.15f, 0f, 0.8f, 0.3f);
                innerMat = sys.Glow(Heart, 0.2f, 0.12f, 0f, 0.9f, 0.3f);
                whirlMat = sys.Glow(Whirl, 0.3f, 0.15f, 0f, 0.8f, 0.5f);
                outer = PropLook.Child(root.transform, "Outer Petals", PropMeshes.LotusPetals, outerMat).transform;
                inner = PropLook.Child(root.transform, "Inner Petals", PropMeshes.LotusPetals, innerMat).transform;
                whirl = PropLook.Child(root.transform, "Maelstrom", PropMeshes.LotusPetals, whirlMat).transform;
                light = sys.PointLight(root, new Color(1f, 0.6f, 0.8f), Radius * 2f, 0f);
            }
            root.SetActive(true);
            age = 0f;
            pulse = 0f;
            moteTimer = 0f;
            caught.Clear();
            AbilitySystem.Ripple(b, Petals, 1f, 0.8f);
            AbilityFx.Flare(b + Vector3.up * 0.9f, 4.5f, Heart * 0.7f, 0.3f);
            AbilityFx.Motes(b, 12, Rose * 0.6f, Petals * 0.6f, 1.6f, 0.32f);
        }

        public override void Hide()
        {
            if (root != null) root.SetActive(false);
            if (age >= 0f) AbilitySystem.OrbPull = 0f;
            age = -1f;
        }
    }

    // ------------------------------------------------------------------------ Whale Song
    // Active. A whale made of starlight breaches beside the boat and swims along with it.
    // While it is there it takes every hit meant for the boat (rocks and bosses too), and
    // its song ends hunts: a creature that hears it turns and leaves for good, however many
    // attacks it had left. A stun only costs a hunter one of them.
    // Sky Whale: it comes sooner, and it leaves up into the sky, from where a star falls on
    // each creature that attacks next (five in all).
    public class WhaleSong : Ability
    {
        public WhaleSong(AbilitySystem s) : base(s) { }
        public override string Id { get { return "whale_song"; } }

        static readonly Color Spirit = new Color(0.9f, 1.5f, 2.6f);
        const float Radius = 22f;
        const float SingAt = 0.3f;                                    // the song, just after the key; the hits stop at once
        const float RiseTime = 1.6f, RollTime = 1.6f, LeaveTime = 1.1f;   // the breach, each roll at the surface, the way out
        const float StarSeconds = 15f;

        float Seconds { get { return R(4f, 4.5f, 5f, 5.5f, 6f); } }
        bool Here { get { return left > 0f; } }

        GameObject whale;
        Material mat;
        Light light;
        float left, age, leaving, side = 1f, moteTimer;
        Vector3 beside;   // the boat's place, followed a little late
        bool sang, landed;
        int starsLeft;
        float starsUntil, nextStar;
        readonly HashSet<Obstacle> heard = new HashSet<Obstacle>();
        readonly List<Obstacle> near = new List<Obstacle>();

        public override bool WouldCatch(Vector3 b) { return HuntersWithin(b, Radius, 2); }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(36f, 34f, 32f, 30f, 28f) * (Evolved ? 0.75f : 1f);
            Vector3 b = boat.transform.position;
            if (playing)
            {
                wait -= dt * Haste;
                DropStars(b);
                if (Called()) Call(b);
            }
            if (!Here) return;
            if (playing)
            {
                left -= dt;
                age += dt;
                leaving = Mathf.MoveTowards(leaving, left < LeaveTime ? 1f : 0f, dt / LeaveTime);
                beside = Vector3.Lerp(beside, b, 1f - Mathf.Exp(-6f * dt));
                if (!sang && age >= SingAt) Sing(b);
                if (sang) SendHuntersAway(b);
                moteTimer -= dt;
                if (moteTimer <= 0f) { moteTimer = 0.16f; AbilityFx.Motes(b, 1, Spirit * 0.45f, 1.8f, 1.2f, 0.3f); }
                if (!Here) { Leave(); return; }
            }
            Place();
        }

        // It takes the hit. AbilitySystem asks the whale first, so no bubble or breakwater is spent on it.
        public override bool TryBlock(Obstacle obstacle)
        {
            if (!Here) return false;
            BoatController boat = BoatController.Instance;
            Vector3 at = obstacle.transform.position;
            if (boat != null) at = Vector3.MoveTowards(boat.transform.position, at, 1.5f);
            at.y = AbilitySystem.WaterHeight(at) + 0.8f;
            AbilityFx.Flare(at, 5f, Spirit, 0.3f);
            AbilityFx.Shockwave(at, 4f, Spirit * 0.6f, 0.45f);
            AbilityFx.Sparks(at, 20, Spirit, 7f, 0.5f);
            AbilitySystem.Ripple(at, 3f, 1.2f, 0.8f);
            return true;
        }

        void Call(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            heard.Clear();
            sang = false;
            if (Here)   // called again while it's here (Echo Lantern): it stays, and sings again
            {
                left = Seconds;
                return;
            }
            if (whale == null)
            {
                mat = sys.Glow(Spirit, 0.5f, 1.6f, 2.2f, 0f, 0.45f);
                whale = new GameObject("Spirit Whale");
                whale.transform.SetParent(sys.transform, false);
                MeshRenderer body = PropLook.Child(whale.transform, "Body", PropMeshes.Get(PropShape.Fish), mat);
                body.transform.localScale = new Vector3(6f, 4.5f, 9f);
                light = sys.PointLight(whale, new Color(0.6f, 0.8f, 1f), 18f, 0f);
            }
            left = Seconds;
            age = 0f;
            leaving = 0f;
            moteTimer = 0f;
            landed = false;
            beside = b;
            side = Random.value < 0.5f ? -1f : 1f;
            if (Mathf.Abs(b.x + side * 6.5f) > PlayArea.ObstacleHalfWidth + 4f) side = -side;
            whale.SetActive(true);
            Splash(new Vector3(b.x + side * 6.5f, 0f, b.z - 3f), 6f);
        }

        // Where it swims, from the boat: up out of the water in one big leap, then rolling along
        // at the surface, and down at the end (Sky Whale: up). The height is over the water.
        Vector3 Path(float a, float gone)
        {
            float k = Mathf.SmoothStep(0f, 1f, a / RiseTime);
            bool rising = a < RiseTime;
            float wave = Mathf.Sin(Mathf.PI * (rising ? a / RiseTime : (a - RiseTime) / RollTime));
            float y = -2.6f + (rising ? 8.5f : 2.9f) * wave * wave + (Evolved ? 26f : -5f) * gone * gone;
            return new Vector3(side * Mathf.Lerp(6.5f, 4.5f, k), y, Mathf.Lerp(-3f, 1.5f, k));
        }

        void Place()
        {
            const float Ahead = 0.05f, Swim = 12f;
            Vector3 at = Path(age, leaving);
            Vector3 next = Path(age + Ahead, leaving > 0f ? leaving + Ahead / LeaveTime : 0f);
            Vector3 p = new Vector3(beside.x + at.x, 0f, beside.z + at.z);
            p.y = AbilitySystem.WaterHeight(p) + at.y;
            whale.transform.position = p;
            whale.transform.rotation = Quaternion.LookRotation((next - at) / Ahead + Vector3.forward * Swim, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);

            // Bright in the leap, softer while it swims along, so it doesn't hide the sea beside you.
            float fade = Mathf.Clamp01(age / 0.25f) * Mathf.Lerp(1f, 0.6f, (age - RiseTime * 0.7f) / 0.6f) * (1f - Mathf.Clamp01((leaving - 0.5f) / 0.5f));
            mat.SetFloat(AbilitySystem.FadeId, fade);
            light.intensity = 4f * fade;

            if (!landed && age >= RiseTime * 0.8f)
            {
                landed = true;
                Splash(p, 5f);
            }
        }

        static void Splash(Vector3 at, float size)
        {
            at.y = AbilitySystem.WaterHeight(at);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, at);
            AbilitySystem.Ripple(at, size, 1.3f, 1.1f);
        }

        void Sing(Vector3 b)
        {
            sang = true;
            Color c = Spirit;
            AbilitySystem.Ripple(b, 10f, 1.2f, 1.4f);
            AbilityFx.Flare(whale.transform.position, 12f, c, 0.5f);
            AbilityFx.Shockwave(b, Radius, c * 0.6f, 0.9f);
            AbilityFx.Shockwave(b, Radius * 0.6f, c * 0.3f, 1.2f);
            AbilityFx.Motes(b, 30, c * 0.4f, 6f, 2.4f, 0.4f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.2f, 0.45f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, b, 1f);
        }

        // Everything in earshot, newcomers too, once each.
        void SendHuntersAway(Vector3 b)
        {
            near.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.isActiveAndEnabled || heard.Contains(o) || !Hears(o)) continue;
                Vector3 d = o.transform.position - b; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= Radius) near.Add(o);
            }
            foreach (Obstacle o in near)   // (leaving can change the active list)
            {
                heard.Add(o);
                o.SendAway(b);
                AbilityFx.StunBurst(o.transform.position);
            }
        }

        // What light can stun, and hunters another stun has already caught or left wary. Not bosses.
        static bool Hears(Obstacle o)
        {
            if (o.Stunnable) return true;
            SeaCreature hunter = o as SeaCreature;
            if (hunter != null) return !hunter.stunImmune && (hunter.IsHostile || hunter.IsStunned);
            Octopus octopus = o as Octopus;
            return octopus != null && octopus.IsCreature && octopus.IsStunned;
        }

        void Leave()
        {
            Hide();
            if (!Evolved) return;
            starsLeft = 5;
            starsUntil = Time.time + StarSeconds;
            nextStar = Time.time + 0.4f;
        }

        // Sky Whale: once it has gone, its stars wait for the next attackers.
        void DropStars(Vector3 b)
        {
            if (starsLeft <= 0 || Time.time < nextStar) return;
            if (Time.time > starsUntil) { starsLeft = 0; return; }
            if (AbilitySystem.Targets(b, 35f, near).Count == 0 || !near[0].IsThreatening) return;
            AbilityHelp.StarStrike(near[0], 3.5f, 2.5f);
            starsLeft--;
            nextStar = Time.time + 0.35f;
        }

        protected override void OnLost() { starsLeft = 0; }

        public override void Hide()
        {
            if (whale != null) whale.SetActive(false);
            if (light != null) light.intensity = 0f;
            left = 0f;
        }
    }

    // ------------------------------------------------------------------------ Breakwater
    // The one ability for rocks. A loose rock, log or piece of wreckage that runs into the
    // boat bursts into chunks instead of hurting it, and light comes out of it as orbs. It
    // waits for the touch itself: guessing even a quarter of a second ahead mostly spent it
    // on rocks that would have slid past. Islands, gates and Kraken arms stand (Obstacle.Breakable).
    // Icebreaker: twice as often, the chunks stun creatures, and a dash into a rock breaks
    // it without using the ability up.
    public class Breakwater : Ability
    {
        public Breakwater(AbilitySystem s) : base(s) { }
        public override string Id { get { return "breakwater"; } }

        static readonly Color Foam = new Color(1.2f, 2f, 2.3f);
        static readonly Color Amber = new Color(2.4f, 1.6f, 0.7f);
        const float RamLead = 0.12f, RamRadius = 0.75f;   // Icebreaker: how soon and how wide a dash smashes
        const float StunRadius = 7f;
        const int Chunks = 12;

        class Chunk
        {
            public Transform t;
            public Material mat;
            public Vector3 velocity, spin;
            public float age, size;
        }

        readonly List<Chunk> chunks = new List<Chunk>();
        int nextChunk;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(30f, 27f, 24f, 21f, 18f) * (Evolved ? 0.5f : 1f);
            if (!playing) return;
            wait -= dt * Haste;
            MoveChunks(dt);

            Obstacle rock = Evolved && boat.IsDashing ? InDashPath(boat) : null;   // (a dash is untouchable: no hit to wait for)
            if (rock == null) return;
            Burst(rock);
            rock.MarkBlocked();
            rock.Despawn();
        }

        public override bool TryBlock(Obstacle rock)
        {
            if (wait > 0f || !rock.Breakable) return false;
            wait = cooldown;
            Burst(rock);
            rock.Despawn();
            return true;
        }

        static Obstacle InDashPath(BoatController boat)
        {
            Vector3 b = boat.transform.position;
            Vector3 heading = boat.Velocity + boat.ExternalVelocity + Vector3.forward * AbilityHelp.Tide;   // over the water
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.HasHitBoat) continue;
                Vector3 d = o.transform.position - b;
                if (Mathf.Abs(d.x) > 9f || d.z < -6f || d.z > 14f || !o.Breakable) continue;
                Vector3 closing = heading - o.extraDrift;
                closing.y = 0f;
                foreach (Collider c in o.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled) continue;
                    for (float t = 0f; t <= RamLead + 0.01f; t += RamLead / 2f)
                    {
                        Vector3 at = b + closing * t;
                        Vector3 gap = c.ClosestPoint(at) - at;
                        gap.y *= 0.5f;   // the boat has some height
                        if (gap.sqrMagnitude < RamRadius * RamRadius) return o;
                    }
                }
            }
            return null;
        }

        void Burst(Obstacle rock)
        {
            LastFired = Time.time;
            Vector3 p = rock.transform.position;
            p.y = AbilitySystem.WaterHeight(p);
            float size = Mathf.Clamp(rock.radius, 0.9f, 3f);

            OrbSpawner orbs = OrbSpawner.Instance;
            if (orbs != null) orbs.SpawnDrop(p, Mathf.RoundToInt(R(2f, 2f, 3f, 3f, 4f)));
            if (Evolved) AbilitySystem.StunAround(p, StunRadius, 1.5f);

            // Chunks of the rock itself, thrown up and out, in a splash with warm light inside.
            Renderer skin = Skin(rock);
            for (int i = 0; i < Chunks; i++) Throw(p, size, i, skin != null ? skin.sharedMaterial : null);
            if (VfxLibrary.Instance != null && VfxLibrary.Instance.splash != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
            AbilitySystem.Ripple(p, 2.5f + size, 1.8f, 0.9f);
            AbilityFx.Flare(p + Vector3.up * 0.7f, 5f + size, Amber, 0.4f);
            AbilityFx.Glow(p + Vector3.up * 0.4f, 3f + size, Amber * 0.6f, 0.7f);
            AbilityFx.Sparks(p + Vector3.up * 0.5f, Evolved ? 46 : 28, Foam, Evolved ? 11f : 7f, 0.6f, 0.2f);
            AbilityFx.Motes(p, 10, Amber * 0.5f, size, 1.5f, 0.3f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.15f);
        }

        // The biggest solid part of the piece: its material makes the chunks.
        static Renderer Skin(Obstacle rock)
        {
            Renderer best = null;
            float most = 0f;
            foreach (MeshRenderer r in rock.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;   // glows
                float v = r.bounds.size.sqrMagnitude;
                if (v > most) { most = v; best = r; }
            }
            return best;
        }

        void Throw(Vector3 at, float size, int i, Material skin)
        {
            Chunk c;
            if (chunks.Count < Chunks * 2)
            {
                c = new Chunk { mat = sys.Glow(Foam, 0.8f, 0.6f, 1f, 0f, 0.2f) };
                c.t = PropLook.Child(sys.transform, "Breakwater Chunk", ObstacleKit.ChunkMesh(chunks.Count % 3), c.mat).transform;
                chunks.Add(c);
            }
            else { c = chunks[nextChunk]; nextChunk = (nextChunk + 1) % chunks.Count; }
            c.t.GetComponent<MeshRenderer>().sharedMaterial = skin != null ? skin : c.mat;
            float a = (i + Random.value) / Chunks * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            c.t.position = at + outward * size * 0.4f + Vector3.up * Random.Range(0.2f, 0.9f);
            c.t.rotation = Random.rotation;
            c.velocity = outward * Random.Range(2.5f, 6f) + Vector3.up * Random.Range(4f, 8f) + Vector3.forward * 2f;
            c.spin = Random.insideUnitSphere * 420f;
            c.size = size * Random.Range(0.28f, 0.6f);
            c.age = 0f;
            c.t.gameObject.SetActive(true);
        }

        void MoveChunks(float dt)
        {
            foreach (Chunk c in chunks)
            {
                if (!c.t.gameObject.activeSelf) continue;
                c.age += dt;
                c.velocity += Vector3.down * 16f * dt;
                Vector3 p = c.t.position + (c.velocity + Vector3.back * AbilityHelp.Tide * 0.6f) * dt;
                c.t.position = p;
                c.t.Rotate(c.spin * dt, Space.World);
                c.t.localScale = Vector3.one * c.size;
                bool sunk = c.velocity.y < 0f && p.y < AbilitySystem.WaterHeight(p) - c.size;
                if (sunk) AbilitySystem.Ripple(p, 0.8f, 0.5f, 0.5f);
                if (sunk || c.age > 2.5f) c.t.gameObject.SetActive(false);
            }
        }

        public override void Hide()
        {
            foreach (Chunk c in chunks) c.t.gameObject.SetActive(false);
        }
    }
}
