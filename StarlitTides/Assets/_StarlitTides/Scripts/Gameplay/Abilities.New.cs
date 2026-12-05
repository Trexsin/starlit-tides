// Abilities.New: the five abilities that do something other than a plain stun
// around the boat. Like the others they fire by themselves, have 5 ranks
// (Cards.cs describes them) and evolve at rank 5 with their partner blessing.
//
//   Firefly Lure  (Common)     a firefly fetches an orb you would miss, for half its light
//                 -> Firefly Crown     two at a time, twice as often, full light
//   Paper Cranes  (Uncommon)   homing paper cranes peck the nearest creatures
//                 -> Thousand Cranes   twice as often, and a flock of five on every dash
//   Siren Song    (Rare)       a lullaby stops a group of creatures from attacking
//                 -> Leviathan Lullaby the sea falls asleep: a wide stun, then a long lull
//   Undertow      (Rare)       a whirlpool where you are holds anything that follows you in
//                 -> Maelstrom         twice as wide, and catches everything close the moment it opens
//   Whale Song    (Legendary)  a spirit whale breaches beside you and stuns everything near
//                 -> Sky Whale         sooner, and the whale swims into the sky raining stars

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    static class AbilityHelp
    {
        public static float Tide { get { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f; } }

        /// <summary>Stunnable creatures within 'radius' of 'centre'.</summary>
        public static List<Obstacle> CreaturesNear(Vector3 centre, float radius, List<Obstacle> into)
        {
            into.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable || !o.isActiveAndEnabled) continue;
                Vector3 d = o.transform.position - centre; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= radius) into.Add(o);
            }
            return into;
        }

        /// <summary>A falling star (Starcall's) onto a creature; its light stuns everything around where it lands.</summary>
        public static void StarStrike(Obstacle target, float radius, float stun)
        {
            if (target == null) return;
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
        const float Range = 10f, FlightTime = 0.38f;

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
                if (d.z > 8f || d.z < -3f) continue;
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
            if (playing && wait <= 0f && AbilitySystem.NearestCreature(b, Range) != null)
            {
                int n = Mathf.RoundToInt(R(1f, 1f, 2f, 2f, 3f));
                if (Launch(b, n) > 0) { wait = cooldown; LastFired = Time.time; }
            }

            float stun = R(0.6f, 0.65f, 0.7f, 0.8f, 0.9f);
            foreach (Crane c in cranes)
            {
                if (!c.go.activeSelf) continue;
                if (playing)
                {
                    c.life += dt;
                    bool alive = c.target != null && c.target.isActiveAndEnabled;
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
            AbilityHelp.CreaturesNear(b, Range, near);
            near.Sort((x, y) =>
            {
                int t = (y.IsThreatening ? 1 : 0) - (x.IsThreatening ? 1 : 0);
                if (t != 0) return t;
                return Vector3.Distance(x.transform.position, b).CompareTo(Vector3.Distance(y.transform.position, b));
            });
            if (near.Count == 0) return 0;
            for (int i = 0; i < count; i++)
            {
                Obstacle target = near[i % near.Count];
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
    // When a group of creatures gathers, a lullaby rolls out over the water in
    // soft lilac rings. Every creature it reaches forgets to attack for a while
    // (AttackDirector.Lull); one already striking is shaken out of it.
    public class SirenSong : Ability
    {
        public SirenSong(AbilitySystem s) : base(s) { }
        public override string Id { get { return "siren_song"; } }

        static readonly Color Song = new Color(1.6f, 1.1f, 2.4f);
        readonly List<Obstacle> near = new List<Obstacle>();
        float ringT = -1f;
        Vector3 ringAt;

        float Radius { get { return Evolved ? 16f : 12f; } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(30f, 28.5f, 27f, 25.5f, 24f);
            if (playing) wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (playing && wait <= 0f && AbilityHelp.CreaturesNear(b, Radius, near).Count >= (Evolved ? 1 : 2)) Sing(b);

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
            float lull = R(2f, 2.3f, 2.6f, 2.9f, 3.2f);
            if (Evolved) AbilitySystem.StunAround(b, Radius, 2f);
            foreach (Obstacle o in near)
            {
                AttackDirector.Lull(o, Evolved ? 5f : lull);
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

        public override void Hide() { ringT = -1f; }
    }

    // ------------------------------------------------------------------------ Undertow
    // When something closes in, the sea opens a whirlpool where the boat is. The
    // boat sails on; whatever follows it in is held in the swirl.
    public class Undertow : Ability
    {
        public Undertow(AbilitySystem s) : base(s) { }
        public override string Id { get { return "undertow"; } }

        static readonly Color Swirl = new Color(0.4f, 1.6f, 2f);
        const float Life = 2.6f;
        GameObject root;
        Transform sigilA, sigilB;
        Material matA, matB;
        Vector3 pos;
        float age = -1f, swirlTimer;
        readonly HashSet<Obstacle> held = new HashSet<Obstacle>();

        float Radius { get { return Evolved ? 6.4f : 3.2f; } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(28f, 26.5f, 25f, 23.5f, 22f);
            Vector3 b = boat.transform.position;
            if (playing && age < 0f) wait -= dt * Haste;
            if (playing && age < 0f && wait <= 0f
                && (AbilitySystem.AnyCreatureWithin(b, 9f) || AbilitySystem.NearestCreature(b, 14f, true) != null)) Open(b);
            if (age < 0f) return;

            float hold = R(1f, 1.15f, 1.3f, 1.45f, 1.6f);
            if (playing)
            {
                age += dt;
                pos.z -= AbilityHelp.Tide * dt;   // it stays put on the water while the boat sails on
                AbilitySystem.StunAround(pos, Radius, hold, held);
                swirlTimer -= dt;
                if (swirlTimer <= 0f)
                {
                    swirlTimer = 0.12f;
                    AbilitySystem.Ripple(pos, Radius * 0.8f, 1f, 0.4f);
                    AbilityFx.Motes(pos, 2, Swirl * 0.5f, Radius * 0.8f, 0.6f, 0.3f);
                }
            }
            float fade = Mathf.Clamp01(age / 0.25f) * (1f - Mathf.Clamp01((age - (Life - 0.5f)) / 0.5f));
            float water = AbilitySystem.WaterHeight(pos);
            Vector3 at = new Vector3(pos.x, water + 0.08f, pos.z);
            sigilA.position = at;
            sigilB.position = at + Vector3.up * 0.04f;
            sigilA.rotation = Quaternion.Euler(0f, -Time.time * 260f, 0f);
            sigilB.rotation = Quaternion.Euler(0f, -Time.time * 420f + 30f, 0f);
            sigilA.localScale = Vector3.one * Radius * 2.1f;
            sigilB.localScale = Vector3.one * Radius * 1.3f;
            matA.SetFloat(AbilitySystem.FadeId, fade);
            matB.SetFloat(AbilitySystem.FadeId, fade);
            if (age >= Life) Hide();
        }

        void Open(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            if (root == null)
            {
                root = new GameObject("Undertow");
                root.transform.SetParent(sys.transform, false);
                matA = sys.Glow(Swirl * 0.7f, 0.8f, 0f, 0f, 0f, 0.5f);
                matB = sys.Glow(Swirl, 1.2f, 0f, 0f, 0f, 0.4f);
                sigilA = PropLook.Child(root.transform, "Swirl", PropMeshes.Rosette, matA).transform;
                sigilB = PropLook.Child(root.transform, "Eye", PropMeshes.Rosette, matB).transform;
            }
            root.SetActive(true);
            pos = new Vector3(b.x, 0f, b.z);
            age = 0f;
            held.Clear();
            if (Evolved) AbilitySystem.StunAround(b, 8f, R(1f, 1.15f, 1.3f, 1.45f, 1.6f), held);
            AbilitySystem.Ripple(b, Radius * 1.3f, 1.3f, 1f);
            AbilityFx.Shockwave(b, Radius * 1.4f, Swirl * 0.6f, 0.5f);
            AbilityFx.Glow(b + Vector3.up * 0.3f, Radius * 2.5f, Swirl * 0.25f, 0.6f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, b);
        }

        public override void Hide()
        {
            if (root != null) root.SetActive(false);
            age = -1f;
        }
    }

    // ------------------------------------------------------------------------ Whale Song
    // A whale made of starlight rises beside the boat, breaches, and the wave of
    // light from its song stuns every creature near. Sky Whale: it keeps rising
    // into the sky and stars fall from it onto the creatures around you.
    public class WhaleSong : Ability
    {
        public WhaleSong(AbilitySystem s) : base(s) { }
        public override string Id { get { return "whale_song"; } }

        static readonly Color Spirit = new Color(0.9f, 1.5f, 2.6f);
        const float Radius = 16f, Duration = 1.8f;
        GameObject whale;
        Material mat;
        Light light;
        float t = -1f, side = 1f;
        bool sang, splashed;
        readonly List<Obstacle> near = new List<Obstacle>();

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(40f, 38f, 36f, 34f, 32f) * (Evolved ? 0.75f : 1f);
            Vector3 b = boat.transform.position;
            if (playing && t < 0f) wait -= dt * Haste;
            if (playing && t < 0f && wait <= 0f && AbilitySystem.AnyCreatureWithin(b, Radius)) Begin(b);
            if (t < 0f) return;
            if (playing) t += dt / Duration;
            float k = Mathf.Clamp01(t);

            // An arc beside the boat: up out of the water, over, and back down (Sky Whale: on up into the sky).
            float water = AbilitySystem.WaterHeight(b);
            float x = b.x + side * Mathf.Lerp(6f, 2.5f, k);
            float z = b.z + Mathf.Lerp(-2f, 10f, k);
            float y = Evolved ? water - 3f + 22f * k * k + 6f * Mathf.Sin(k * Mathf.PI) : water - 3f + 9f * Mathf.Sin(k * Mathf.PI);
            Vector3 p = new Vector3(x, y, z);
            Vector3 vel = new Vector3(-side * 3.5f, Evolved ? 44f * k + 18f * Mathf.Cos(k * Mathf.PI) : 28f * Mathf.Cos(k * Mathf.PI), 12f);
            whale.transform.position = p;
            whale.transform.rotation = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);
            float fade = Mathf.Clamp01(k / 0.15f) * (1f - Mathf.Clamp01((k - 0.8f) / 0.2f));
            mat.SetFloat(AbilitySystem.FadeId, fade);
            light.intensity = 4f * fade;

            if (!sang && k >= 0.42f)
            {
                sang = true;
                Sing(b);
            }
            if (!Evolved && !splashed && k >= 0.92f)
            {
                splashed = true;
                Vector3 s = new Vector3(x, water, z);
                if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, s);
                AbilitySystem.Ripple(s, 5f, 1.3f, 1f);
            }
            if (t >= 1f) Hide();
        }

        void Begin(Vector3 b)
        {
            wait = cooldown;
            LastFired = Time.time;
            if (whale == null)
            {
                mat = sys.Glow(Spirit, 0.5f, 1.6f, 2.2f, 0f, 0.45f);
                whale = new GameObject("Spirit Whale");
                whale.transform.SetParent(sys.transform, false);
                MeshRenderer body = PropLook.Child(whale.transform, "Body", PropMeshes.Get(PropShape.Fish), mat);
                body.transform.localScale = new Vector3(6f, 4.5f, 9f);
                light = sys.PointLight(whale, new Color(0.6f, 0.8f, 1f), 18f, 0f);
            }
            side = Random.value < 0.5f ? -1f : 1f;
            if (Mathf.Abs(b.x + side * 6f) > PlayArea.ObstacleHalfWidth + 4f) side = -side;
            whale.SetActive(true);
            t = 0f;
            sang = false;
            splashed = false;
            Vector3 rise = new Vector3(b.x + side * 6f, AbilitySystem.WaterHeight(b), b.z - 2f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, rise);
            AbilitySystem.Ripple(rise, 6f, 1.3f, 1.2f);
        }

        void Sing(Vector3 b)
        {
            AbilityHelp.CreaturesNear(b, Radius, near);
            AbilitySystem.StunAround(b, Radius, 2f);
            AbilitySystem.Ripple(b, 10f, 1.2f, 1.4f);
            Color c = Spirit;
            AbilityFx.Flare(whale.transform.position, 12f, c, 0.5f);
            AbilityFx.Shockwave(b, Radius, c * 0.6f, 0.9f);
            AbilityFx.Shockwave(b, Radius * 0.6f, c * 0.3f, 1.2f);
            AbilityFx.Motes(b, 30, c * 0.4f, 6f, 2.4f, 0.4f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.2f, 0.45f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, b, 1f);

            // Sky Whale: stars fall on up to five creatures (the ones just stunned and any others in sight).
            if (!Evolved) return;
            AbilityHelp.CreaturesNear(b, 35f, near);
            for (int i = 0; i < near.Count && i < 5; i++) AbilityHelp.StarStrike(near[i], 3.5f, 2.5f);
        }

        public override void Hide()
        {
            if (whale != null) whale.SetActive(false);
            if (light != null) light.intensity = 0f;
            t = -1f;
        }
    }
}
