// Abilities.New: the other six light abilities (Abilities.cs holds the base class, the first six and the
// list of what each is for). Breakwater, Siren Song and Whale Leap are active (cast with a key); Firefly
// Lure, Paper Double and Lotus Bloom work by themselves.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    static class AbilityHelp
    {
        public static float Tide { get { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f; } }
    }

    // ------------------------------------------------------------------------ Firefly Lure
    // A firefly hovers over the lantern. When it is ready it darts to an orb the boat is about to
    // miss (off to the side or already level with you) and brings its light home: more of it with
    // every rank. Firefly Crown: two at a time, from further away, with all their light.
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
            cooldown = Evolved ? 16f : 22f;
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
            if (!Evolved) orb.lightValue *= R(0.4f, 0.5f, 0.6f, 0.7f, 0.8f);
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

    // ------------------------------------------------------------------------ Paper Double
    // Passive. A dash with a hunter about leaves a folded paper boat behind, which sails off to the side.
    // The next hunter to attack takes it for the real one (AttackDirector.DecoyFor) and spends its attack
    // on it. A double nobody goes for sinks after a couple of seconds.
    // Paper Fleet: three doubles, each for a hunter of its own.
    public class PaperDouble : Ability
    {
        public PaperDouble(AbilitySystem s) : base(s) { }
        public override string Id { get { return "paper_double"; } }

        static readonly Color Paper = new Color(2.1f, 1.8f, 1.3f);
        static readonly Color Candle = new Color(1f, 0.75f, 0.4f);
        const float Alone = 2.2f;        // seconds it waits for a hunter to fall for it
        const float Fooled = 4.5f;       // and at most this long once one has
        const float Apart = 8f, SailSpeed = 8f, HunterRange = 26f;

        class Boat
        {
            public GameObject go;
            public Material mat;
            public Light light;
            public AttackDirector.Decoy decoy;
            public float x, z, age, taken, sink, gap;
        }

        readonly Boat[] boats = new Boat[3];
        static Mesh folded;

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 11f : R(18f, 16.5f, 15f, 13.5f, 12f);
            if (playing) wait -= dt * Haste;
            foreach (Boat d in boats)
            {
                if (d == null || !d.go.activeSelf) continue;
                if (playing)
                {
                    d.age += dt;
                    if (d.decoy != null)
                    {
                        if (d.decoy.hunter != null) d.taken += dt;
                        bool lost = d.decoy.hunter != null && !d.decoy.hunter.isActiveAndEnabled;
                        if (d.decoy.spent) { Burst(d); continue; }
                        if (lost || d.taken > Fooled || (d.decoy.hunter == null && d.age > Alone)) Drop(d);
                    }
                    if (d.decoy == null)
                    {
                        d.sink += dt / 0.7f;
                        if (d.sink >= 1f) { d.go.SetActive(false); continue; }
                    }
                    d.x = Mathf.MoveTowards(d.x, d.gap, SailSpeed * dt);
                    if (d.decoy != null)
                    {
                        if (d.decoy.ahead > 0f) d.z = Mathf.MoveTowards(d.z, boat.transform.position.z + d.decoy.ahead, SailSpeed * dt);
                        d.decoy.position = new Vector3(d.x, 0f, d.z);
                    }
                }
                Vector3 p = new Vector3(d.x, 0f, d.z);
                p.y = AbilitySystem.WaterHeight(p) + 0.1f + Mathf.Sin(Time.time * 3f + d.gap) * 0.05f - d.sink * 1.2f;
                d.go.transform.position = p;
                float lean = Mathf.Clamp(d.gap - d.x, -1f, 1f);
                d.go.transform.rotation = Quaternion.Euler(d.sink * 25f, lean * 24f, Mathf.Sin(Time.time * 2.2f) * 5f - lean * 6f);
                d.go.transform.localScale = Vector3.one * 1.7f * Mathf.Clamp01(d.age / 0.18f);
                d.mat.SetFloat(AbilitySystem.FadeId, 1f - d.sink);
                d.light.intensity = 2f * (1f - d.sink) * (0.85f + 0.15f * Mathf.Sin(Time.time * 11f));
            }
        }

        public override void OnDash(BoatController boat)
        {
            int attacking;
            Vector3 b = boat.transform.position;
            // A dash in empty water costs nothing.
            if (wait > 0f || AbilitySystem.CountHostile(b, HunterRange, out attacking) == 0) return;
            wait = cooldown;
            LastFired = Time.time;
            // It sails the other way from the dash, wherever there is room.
            float half = PlayArea.HalfWidth - 1.5f;
            float dash = boat.DashDirection.x;
            float side = Mathf.Abs(dash) > 0.2f ? -Mathf.Sign(dash) : b.x > 0f ? -1f : 1f;
            if (Mathf.Abs(b.x + side * Apart) > half) side = -side;
            for (int i = 0; i < (Evolved ? 3 : 1); i++)
            {
                float x = b.x + side * Apart * (i == 0 ? 1f : i == 1 ? -1.1f : 1.9f);
                if (Mathf.Abs(x) > half) x = b.x + Mathf.Sign(-x) * Apart * (1f + 0.45f * i);
                Launch(i, b, Mathf.Clamp(x, -half, half));
            }
            AbilityFx.Flare(b + Vector3.up * 0.8f, 3f, Paper * 0.5f, 0.22f);
            AbilityFx.Motes(b, 10, Paper * 0.4f, 1f, 1.2f, 0.24f);
        }

        void Launch(int i, Vector3 from, float to)
        {
            Boat d = boats[i];
            if (d == null)
            {
                d = boats[i] = new Boat { mat = sys.Glow(Paper, 0.1f, 0.45f, 0f, 0f, 0.12f) };
                d.go = new GameObject("Paper Double");
                d.go.transform.SetParent(sys.transform, false);
                PropLook.Child(d.go.transform, "Paper", Folded, d.mat);
                MeshRenderer flame = PropLook.Child(d.go.transform, "Candle", PropMeshes.Twinkle, sys.Glow(Candle * 2f, 1f, 0f, 0f));
                flame.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                flame.gameObject.AddComponent<FaceCamera>();
                d.light = sys.PointLight(d.go, Candle, 6f, 2f);
            }
            Drop(d);
            d.x = from.x; d.z = from.z; d.gap = to;
            d.age = d.taken = d.sink = 0f;
            d.decoy = AttackDirector.AddDecoy(new Vector3(to, 0f, d.z));
            d.go.SetActive(true);
        }

        static void Drop(Boat d)
        {
            if (d.decoy != null) AttackDirector.RemoveDecoy(d.decoy);
            d.decoy = null;
        }

        // Its hunter struck: nothing but scraps of paper.
        void Burst(Boat d)
        {
            Drop(d);
            Vector3 p = d.go.transform.position;
            d.go.SetActive(false);
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 34, Paper * 0.7f, 6f, 0.8f, 0.26f);
            AbilityFx.Motes(p, 14, Paper * 0.4f, 1.2f, 1.4f, 0.3f);
            AbilitySystem.Ripple(p, 2.5f, 1.3f, 0.7f);
            if (HudView.Instance != null) HudView.Instance.Popup("FOOLED");
        }

        /// <summary>The folded paper boat, for anything else that needs one.</summary>
        public static Mesh Folded { get { if (folded == null) folded = Fold(); return folded; } }

        // The classic folded boat: two pointed sides and the fold standing up between them.
        static Mesh Fold()
        {
            var mb = new MeshBuilder(1);
            Vector3 bow = new Vector3(0f, 0.55f, 1.05f), stern = new Vector3(0f, 0.55f, -1.05f), top = new Vector3(0f, 0.95f, 0f);
            Vector3 keelF = new Vector3(0f, 0f, 0.55f), keelB = new Vector3(0f, 0f, -0.55f);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 rim = new Vector3(0.45f * k, 0.42f, 0f), foldF = new Vector3(0.05f * k, 0.3f, 0.5f), foldB = new Vector3(0.05f * k, 0.3f, -0.5f), face = new Vector3(k, 0.2f, 0f);
                Side(mb, bow, keelF, rim, face); Side(mb, keelF, keelB, rim, face); Side(mb, keelB, stern, rim, face);
                Side(mb, foldF, foldB, top, face);
            }
            return mb.ToMesh("Folded Boat");
        }

        static void Side(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 face)
        {
            Vector2 u = new Vector2(0f, 0f), v = new Vector2(1f, 0f), w = new Vector2(0.5f, 1f);
            mb.Triangle(0, a, b, c, u, v, w, face);
            mb.Triangle(0, a, b, c, u, v, w, -face);
        }

        public override void Hide()
        {
            foreach (Boat d in boats) if (d != null) { Drop(d); d.go.SetActive(false); }
        }
    }

    // ------------------------------------------------------------------------ Siren Song
    // Active. The song charms the most dangerous hunter in earshot. It breaks off its attack, swims at the
    // boat's side, and takes the next creature's attack meant for you; then, or when the song wears off,
    // it leaves for good. Bosses and a den's arms don't hear it.
    // Leviathan Lullaby: three hunters at once, from further off, and each takes an attack.
    public class SirenSong : Ability
    {
        public SirenSong(AbilitySystem s) : base(s) { }
        public override string Id { get { return "siren_song"; } }

        static readonly Color Song = new Color(1.6f, 1.1f, 2.4f);
        readonly List<Obstacle> near = new List<Obstacle>();
        readonly List<Obstacle> allies = new List<Obstacle>();
        float moteTimer;

        float Radius { get { return Evolved ? 24f : 18f; } }

        public override bool WouldCatch(Vector3 b) { return Hearing(b).Count > 0; }
        protected override bool CanCast() { BoatController boat = BoatController.Instance; return boat != null && Hearing(boat.transform.position).Count > 0; }

        // The hunters that can be charmed now, the ones attacking first, then the nearest.
        List<Obstacle> Hearing(Vector3 b)
        {
            near.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Charmable || !o.isActiveAndEnabled) continue;
                Vector3 d = o.transform.position - b; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= Radius) near.Add(o);
            }
            near.Sort((x, y) =>
            {
                if (x.IsThreatening != y.IsThreatening) return x.IsThreatening ? -1 : 1;
                return (x.transform.position - b).sqrMagnitude.CompareTo((y.transform.position - b).sqrMagnitude);
            });
            return near;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 26f : R(38f, 35.5f, 33f, 30.5f, 28f);
            if (!playing) return;
            wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (Called() && Hearing(b).Count > 0)   // (gone since the key went down: the song keeps)
            {
                wait = cooldown;
                LastFired = Time.time;
                Sing(b, 1f);
            }
            allies.RemoveAll(o => o == null || !o.isActiveAndEnabled || !o.IsCharmed);
            moteTimer -= dt;
            if (moteTimer > 0f) return;
            moteTimer = 0.16f;
            foreach (Obstacle o in allies)
            {
                AbilityFx.Motes(o.transform.position + Vector3.up * 0.8f, 1, Song * 0.6f, 0.9f, 1.5f, 0.3f);
                AbilityFx.Glow(o.transform.position + Vector3.up * 0.3f, 2.5f + o.radius, Song * 0.22f, 0.3f);
            }
        }

        // A shorter song, once a hunter in earshot attacks.
        public override bool Repeat(BoatController boat, float k)
        {
            Vector3 b = boat.transform.position;
            if (Hearing(b).Count == 0 || !near[0].IsThreatening) return false;
            Sing(b, k);
            return true;
        }

        // (call Hearing first)
        void Sing(Vector3 b, float k)
        {
            float side = near[0].transform.position.x >= b.x ? 1f : -1f;
            int n = Mathf.Min(near.Count, Evolved ? 3 : 1);
            for (int i = 0; i < n; i++)
            {
                Obstacle o = near[i];
                o.Charm((Evolved ? 14f : R(8f, 9f, 10f, 11f, 12f)) * k, i < 2 ? (i == 0 ? side : -side) : side * 2f);
                if (!allies.Contains(o)) allies.Add(o);
                AbilityFx.Motes(o.transform.position + Vector3.up * 0.8f, 16, Song * 0.7f, 1.2f, 1.8f, 0.32f);
                AbilityFx.Flare(o.transform.position + Vector3.up, 4f, Song, 0.4f);
            }
            AbilitySystem.Ripple(b, 5f, 1.1f, 1f);
            AbilityFx.Flare(b + Vector3.up * 1.2f, 5f, Song, 0.4f);
            AbilityFx.Motes(b, 20, Song * 0.5f, 2.5f, 2f, 0.35f);
        }

        // An ally throws itself in the way of a creature's attack, and is gone.
        public override bool TryBlock(Obstacle obstacle)
        {
            if (obstacle.type != ObstacleType.SeaCreature && obstacle.type != ObstacleType.Jellyfish) return false;
            foreach (Obstacle ally in allies)
            {
                if (ally == null || !ally.IsCharmed || ally == obstacle) continue;
                Vector3 at = ally.transform.position + Vector3.up * 0.6f;
                AbilityFx.Flare(at, 5f, Song, 0.3f);
                AbilityFx.Sparks(at, 26, Song, 7f, 0.5f);
                AbilitySystem.Ripple(at, 3f, 1.3f, 0.8f);
                ally.EndCharm();
                allies.Remove(ally);
                if (HudView.Instance != null) HudView.Instance.Popup("<color=#D2A8FF>YOUR ALLY TOOK IT</color>");
                return true;
            }
            return false;
        }

        protected override void OnLost()
        {
            foreach (Obstacle o in allies) if (o != null) o.EndCharm();
            allies.Clear();
        }
    }

    // ------------------------------------------------------------------------ Lotus Bloom
    // Passive. A lotus opens on the far side of the lane. Cross over and sail through it before the tide
    // carries it past, and it gives its light to the lantern.
    // Maelstrom: a wide whirl of petals round it, so it is easy to reach, with twice the light, and sooner.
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
        const float OpenTime = 0.6f, Petals = 3.4f;
        GameObject root;
        Transform outer, inner, whirl;
        Material outerMat, innerMat, whirlMat, scentMat;
        Light light;
        readonly SeaGift flower = new SeaGift();
        float age, close = 1f, spin, moteTimer;

        float Reach { get { return Evolved ? 6.5f : 3.2f; } }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 36f : R(60f, 57f, 54f, 51f, 48f);
            if (playing)
            {
                wait -= dt * Haste;
                if (wait <= 0f && !flower.Out && close >= 1f) Open(boat.transform.position);
            }
            if (root == null || !root.activeSelf) return;
            if (playing)
            {
                if (flower.Reach(dt, boat, Reach)) Give(boat);
                age += dt;
                spin += dt;
                close = flower.Out ? 0f : Mathf.MoveTowards(close, 1f, dt / 0.5f);
                if (close >= 1f) { root.SetActive(false); return; }
                moteTimer -= dt;
                if (moteTimer <= 0f)
                {
                    moteTimer = 0.14f;
                    AbilityFx.Motes(flower.OnWater(0.2f), 1, Rose * 0.6f, Petals * 0.8f, 1.6f, 0.3f);
                    if (Evolved) AbilityFx.Motes(flower.OnWater(0.2f), 1, Whirl * 0.5f, Reach * 0.9f, 0.8f, 0.3f);
                }
            }
            Place(flower.At);
        }

        void Give(BoatController boat)
        {
            if (boat.lightMeter != null) boat.lightMeter.Add(Evolved ? 0.15f : R(0.06f, 0.065f, 0.07f, 0.075f, 0.08f));
            Vector3 b = boat.transform.position;
            AbilitySystem.Ripple(b, Petals * 1.3f, 1.3f, 0.9f);
            AbilityFx.Flare(b + Vector3.up * 0.9f, 6f, Heart * 0.8f, 0.4f);
            AbilityFx.Motes(b, 28, Rose * 0.6f, Petals * 0.7f, 2.4f, 0.34f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.SmallSplash, b, 0.8f);
        }

        void Place(Vector3 b)
        {
            // Float on the waves: height and tilt from the water around it.
            const float Span = 2.4f;
            float left = Water(b, -Span, 0f), right = Water(b, Span, 0f), back = Water(b, 0f, -Span), front = Water(b, 0f, Span);
            Vector3 up = new Vector3(left - right, Span * 2f, back - front).normalized;
            root.transform.position = new Vector3(b.x, (left + right + back + front) * 0.25f + 0.15f, b.z);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);

            // Out of a tall, narrow bud into a wide flower, and back into the bud at the end.
            float open = Spring(Mathf.Clamp01(age / OpenTime)) * (1f - close * close);
            float fade = Mathf.Clamp01(age / 0.12f) * (1f - close * close);
            float wide = Mathf.LerpUnclamped(0.3f, 1f, open), tall = Mathf.LerpUnclamped(2.6f, 1f, open);
            Crown(outer, Petals, wide, tall * 1.2f, spin * 14f);
            Crown(inner, Petals * 0.62f, wide, tall * 2.2f, 22.5f - spin * 10f);
            outerMat.SetFloat(AbilitySystem.FadeId, fade);
            innerMat.SetFloat(AbilitySystem.FadeId, fade);
            scentMat.SetFloat(AbilitySystem.FadeId, fade);
            whirl.gameObject.SetActive(Evolved);
            if (Evolved)
            {
                Crown(whirl, Reach, wide, tall, -spin * 150f);
                whirl.localPosition = Vector3.up * 0.3f;   // wider than a wave: ride a little higher
                whirlMat.SetFloat(AbilitySystem.FadeId, fade);
            }
            light.range = Reach * 4f;
            light.intensity = 2.2f * fade;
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
                light = sys.PointLight(root, new Color(1f, 0.6f, 0.8f), 12f, 0f);
                // A soft column of rose light over it, so it can be seen from across the lane.
                scentMat = sys.Glow(Rose, 0.4f, 0.7f, 0f, 1f, 0.4f);
                GameObject scent = sys.Shape("Scent", scentMat, true);
                scent.transform.SetParent(root.transform, false);
                scent.transform.localScale = new Vector3(1.3f, 16f, 1.3f);
                scent.SetActive(true);
            }
            float side = Mathf.Abs(b.x) < 2f ? (Random.value < 0.5f ? -1f : 1f) : -Mathf.Sign(b.x);
            flower.Place(b, side * PlayArea.HalfWidth * Random.Range(0.4f, 0.7f), 3.8f);
            root.SetActive(true);
            age = 0f;
            close = 0f;
            moteTimer = 0f;
            Place(flower.At);
            AbilitySystem.Ripple(flower.At, Petals, 1f, 0.8f);
            AbilityFx.Pillar(flower.OnWater(0f), 14f, 1.4f, Heart * 0.7f, 0.6f);
        }

        public override void Hide()
        {
            if (root != null) root.SetActive(false);
            flower.Clear();
            close = 1f;
        }
    }

    // ------------------------------------------------------------------------ Whale Leap
    // Active. A whale made of starlight rises under the boat and carries it over the sea for a few seconds.
    // Up there nothing can touch it: rocks, creatures and bosses pass below. So do the orbs.
    // Sky Whale: it flies for longer, and gathers the orbs it passes over.
    public class WhaleLeap : Ability
    {
        public WhaleLeap(AbilitySystem s) : base(s) { }
        public override string Id { get { return "whale_leap"; } }

        static readonly Color Spirit = new Color(0.9f, 1.5f, 2.6f);
        const float RiseTime = 0.55f, FallTime = 0.6f, High = 4.4f, Under = 1.5f;
        const float Clear = 0.5f;       // still untouchable just after it sets the boat down
        const float GatherRadius = 4f;

        float Seconds { get { return Evolved ? 5f : R(3f, 3.15f, 3.3f, 3.45f, 3.6f); } }

        GameObject whale;
        Material mat;
        Light light;
        float age = -1f, length, lastHeight, moteTimer;
        BoatController carried;
        readonly List<Orb> orbs = new List<Orb>();

        // Trouble it would carry you over: an attack on its way, or a rock about to hit.
        public override bool WouldCatch(Vector3 b)
        {
            int attacking;
            AbilitySystem.CountHostile(b, 16f, out attacking);
            return attacking > 0 || Breakwater.InPath(BoatController.Instance, 0.6f) != null;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 32f : R(45f, 42.5f, 40f, 38f, 36f);
            if (playing)
            {
                wait -= dt * Haste;
                if (Called()) { wait = cooldown; LastFired = Time.time; TakeOff(boat, Seconds); }
            }
            if (age < 0f) return;
            if (playing)
            {
                age += dt;
                if (age >= length) { Land(boat); return; }
                if (Evolved) Gather(boat);
                moteTimer -= dt;
                if (moteTimer <= 0f) { moteTimer = 0.07f; AbilityFx.Motes(whale.transform.position - Vector3.forward * 2f, 2, Spirit * 0.5f, 1.8f, -0.6f, 0.32f); }
            }
            float up = Mathf.SmoothStep(0f, 1f, age / RiseTime) * Mathf.SmoothStep(0f, 1f, (length - age) / FallTime);
            float height = up * (High + 0.35f * Mathf.Sin(age * 3.2f));
            boat.Lift = height;

            // The whale holds the boat on its back, nose up on the way out and down on the way in.
            Vector3 b = boat.transform.position;
            float climb = dt > 0f ? (height - lastHeight) / dt : 0f;
            lastHeight = height;
            whale.transform.position = b + new Vector3(0f, -Under - 1.6f * (1f - up), 0.4f);
            float roll = Mathf.Clamp(-boat.Velocity.x * 1.4f, -18f, 18f);
            whale.transform.rotation = Quaternion.LookRotation(new Vector3(boat.Velocity.x * 0.25f, Mathf.Clamp(climb, -9f, 9f), 12f), Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            float fade = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((length - age) / 0.3f);
            mat.SetFloat(AbilitySystem.FadeId, fade * 0.85f);
            light.intensity = 4f * fade;
        }

        // A shorter flight, once there is something to be carried over.
        public override bool Repeat(BoatController boat, float k)
        {
            if (age >= 0f || !WouldCatch(boat.transform.position)) return false;
            TakeOff(boat, Seconds * k);
            return true;
        }

        void TakeOff(BoatController boat, float seconds)
        {
            if (whale == null)
            {
                mat = sys.Glow(new Color(0.35f, 0.95f, 2.4f), 0.13f, 0.7f, 0f, 0f, 0.4f);
                whale = new GameObject("Spirit Whale");
                whale.transform.SetParent(sys.transform, false);
                // The voyage's own humpback, as a spirit (scaled to about 10 m).
                EncounterDirector creatures = EncounterDirector.Instance;
                MeshFilter humpback = creatures != null && creatures.humpback != null ? creatures.humpback.GetComponentInChildren<MeshFilter>(true) : null;
                Mesh mesh = humpback != null ? humpback.sharedMesh : PropMeshes.Get(PropShape.Fish);
                MeshRenderer body = PropLook.Child(whale.transform, "Body", mesh, mat);
                body.transform.localScale = Vector3.one * (10f / Mathf.Max(0.1f, mesh.bounds.size.z));
                light = sys.PointLight(whale, new Color(0.6f, 0.8f, 1f), 18f, 0f);
            }
            length = seconds;
            // (called again in the air, by Echo Lantern: it just flies on)
            age = age >= 0f ? Mathf.Min(age, RiseTime) : 0f;
            carried = boat;
            boat.TakeOff(length - age + Clear);
            whale.SetActive(true);
            Splash(boat.transform.position, 6f);
            AbilityFx.Flare(boat.transform.position, 9f, Spirit, 0.45f);
            AbilityFx.Motes(boat.transform.position, 24, Spirit * 0.45f, 3f, 2.8f, 0.38f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.2f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, boat.transform.position, 0.8f);
        }

        void Land(BoatController boat)
        {
            Hide();
            Splash(boat.transform.position, 5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, boat.transform.position, 0.9f);
        }

        void Gather(BoatController boat)
        {
            orbs.Clear();
            Vector3 b = boat.transform.position;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb o = thing as Orb;
                if (o == null || o.isHidden || !o.isActiveAndEnabled) continue;
                Vector3 d = o.transform.position - b; d.y = 0f;
                if (d.magnitude <= GatherRadius) orbs.Add(o);
            }
            foreach (Orb o in orbs) o.Collect(boat);   // (collecting changes the active list)
        }

        static void Splash(Vector3 at, float size)
        {
            at.y = AbilitySystem.WaterHeight(at);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, at);
            AbilitySystem.Ripple(at, size, 1.3f, 1.1f);
        }

        public override void Hide()
        {
            if (whale != null) whale.SetActive(false);
            if (light != null) light.intensity = 0f;
            if (age >= 0f && carried != null) carried.Lift = 0f;
            age = -1f;
            lastHeight = 0f;
        }
    }

    // ------------------------------------------------------------------------ Breakwater
    // Active, and the one ability for rocks. For a few seconds the boat smashes through loose rocks, logs
    // and wreckage in its way instead of being hurt by them. Creatures still hurt. The first rock of each
    // use leaves one small orb. Islands, gates and Kraken arms stand (Obstacle.Breakable).
    // Icebreaker: it lasts longer, and every dash smashes rocks, whether it is ready or not.
    public class Breakwater : Ability
    {
        public Breakwater(AbilitySystem s) : base(s) { }
        public override string Id { get { return "breakwater"; } }

        static readonly Color Foam = new Color(1.2f, 2f, 2.3f);
        static readonly Color Amber = new Color(2.4f, 1.6f, 0.7f);
        protected const float RamLead = 0.12f, RamRadius = 0.8f;   // how soon and how wide it smashes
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
        float foamTimer;
        protected float left;
        protected bool paid;
        /// <summary>The light inside a smashed rock.</summary>
        protected virtual Color Inside { get { return Amber; } }

        // A rock is coming at the bow.
        public override bool WouldCatch(Vector3 b) { return left > 0f || InPath(BoatController.Instance, 0.9f) != null; }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 28f : R(44f, 41.5f, 39f, 36.5f, 34f);
            if (!playing) return;
            wait -= dt * Haste;
            MoveChunks(dt);
            if (Called())
            {
                wait = cooldown;
                LastFired = Time.time;
                paid = false;
                Break(boat, Seconds);
            }
            if (left > 0f)
            {
                left -= dt;
                // A bow wave of light, thinning as it runs out.
                foamTimer -= dt;
                if (foamTimer <= 0f)
                {
                    foamTimer = 0.05f;
                    Vector3 bow = boat.transform.position + Vector3.forward * 1.5f;
                    float k = Mathf.Clamp01(left / 0.6f);
                    AbilityFx.Glow(bow + Vector3.up * 0.3f, 2.8f, Foam * 0.35f * k, 0.14f);
                    AbilityFx.Sparks(bow + Vector3.up * 0.2f, 2, Foam * k, 5f, 0.45f, 0.18f);
                }
            }
            if (left <= 0f && !(Evolved && boat.IsDashing)) return;
            for (int i = 0; i < 3; i++)
            {
                Obstacle rock = InPath(boat, RamLead);
                if (rock == null) return;
                Smash(rock);
            }
        }

        float Seconds { get { return Evolved ? 5f : R(2f, 2.25f, 2.5f, 2.75f, 3f); } }

        void Break(BoatController boat, float seconds)
        {
            left = seconds;
            Vector3 p = boat.transform.position;
            AbilityFx.Flare(p + Vector3.up * 0.6f, 5f, Foam, 0.3f);
            AbilityFx.Sparks(p + Vector3.up * 0.4f, 22, Foam, 6f, 0.4f, 0.2f);
            AbilitySystem.Ripple(p, 4f, 1.6f, 0.8f);
        }

        // For less time, once a rock is in the way (and it leaves no orb).
        public override bool Repeat(BoatController boat, float k)
        {
            if (left > 0f || InPath(boat, 0.5f) == null) return false;
            paid = true;
            Break(boat, Seconds * k);
            return true;
        }

        // One that touches the boat before the look ahead has caught it.
        public override bool TryBlock(Obstacle rock)
        {
            if (left <= 0f || !rock.Breakable || !Solid(rock)) return false;
            Smash(rock);
            return true;
        }

        public static bool Solid(Obstacle o)
        {
            foreach (Collider c in o.Shapes) if (c != null && c.enabled) return true;
            return false;   // (a lightning strike is dressed up as a rock)
        }

        /// <summary>The loose rock the boat will run into within 'lead' seconds as it is sailing now (or null).</summary>
        public static Obstacle InPath(BoatController boat, float lead)
        {
            if (boat == null) return null;
            Vector3 b = boat.transform.position;
            Vector3 heading = boat.Velocity + boat.ExternalVelocity + Vector3.forward * AbilityHelp.Tide;   // over the water
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.HasHitBoat) continue;
                Vector3 d = o.transform.position - b;
                if (Mathf.Abs(d.x) > 9f || d.z < -6f || d.z > 14f + AbilityHelp.Tide * lead || !o.Breakable) continue;
                Vector3 closing = heading - o.extraDrift;
                closing.y = 0f;
                int steps = Mathf.Max(2, Mathf.CeilToInt(closing.magnitude * lead / 1.2f));
                foreach (Collider c in o.Shapes)
                {
                    if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                    for (int i = 0; i <= steps; i++)
                    {
                        Vector3 at = b + closing * (lead * i / steps);
                        Vector3 gap = c.ClosestPoint(at) - at;
                        gap.y *= 0.5f;   // the boat has some height
                        if (gap.sqrMagnitude < RamRadius * RamRadius) return o;
                    }
                }
            }
            return null;
        }

        protected void Smash(Obstacle rock)
        {
            Vector3 p = rock.transform.position;
            p.y = AbilitySystem.WaterHeight(p);
            float size = Mathf.Clamp(rock.radius, 0.9f, 3f);
            if (!paid && left > 0f && OrbSpawner.Instance != null) { paid = true; OrbSpawner.Instance.SpawnDrop(p, 1); }

            // Chunks of the rock itself, thrown up and out, in a splash with warm light inside.
            Renderer skin = Skin(rock);
            for (int i = 0; i < Chunks; i++) Throw(p, size, i, skin != null ? skin.sharedMaterial : null);
            if (VfxLibrary.Instance != null && VfxLibrary.Instance.splash != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
            AbilitySystem.Ripple(p, 2.5f + size, 1.8f, 0.9f);
            AbilityFx.Flare(p + Vector3.up * 0.7f, 5f + size, Inside, 0.4f);
            AbilityFx.Glow(p + Vector3.up * 0.4f, 3f + size, Inside * 0.6f, 0.7f);
            AbilityFx.Sparks(p + Vector3.up * 0.5f, 28, Foam, 7f, 0.6f, 0.2f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.15f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, p, 0.8f);
            rock.MarkBlocked();
            rock.Despawn();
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

        protected void MoveChunks(float dt)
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
            left = 0f;
        }
    }
}
