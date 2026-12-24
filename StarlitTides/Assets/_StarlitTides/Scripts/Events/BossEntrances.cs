// The bosses' entrances: three quick films for each boss (BossCinematic runs and films them).
// No two are staged alike, and each can be filmed from the left or the right.
//
//   Old Bull        0 leaps right across the bow, in slow motion    1 his crown rises first, the camera circles him
//                   2 the camera runs along his pod to its leader
//   Jelly Queen     0 from straight above, winding out to the boat  1 her bell rises over the lens
//                   2 over her shoulder, her court lighting up round her
//   Manta           0 her shadow passes under the boat              1 she leaps over the camera
//                   2 one wing stands out of the sea like a sail, then she rolls through the air
//   Frostfin        0 her fin comes straight at the lens and under  1 she stands up in front of the bow
//                   2 her tail rises, hangs, and comes down
//   Storm Singer    0 three flashes of lightning: a breach          1 her calves blow, one after the other, then she does
//                   2 her flukes lift past the boat and slide under
//   Star Whale      0 she carries the camera up into the aurora     1 along the whole of her side, then far out
//                   2 her family among hanging stars, from high up
//   Kraken          0 one closed eye, and it opens                  1 its arms rise round the boat
//                   2 over its head at the little boat
//
// A take only poses things (it may be skipped at any frame); Station puts the boss where the fight starts.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    // ------------------------------------------------------------------ moves without a target

    public static partial class BossMoves
    {
        public static float Ease01(float t) { return Smooth(t); }
        /// <summary>0..1 as t goes from a to b, eased.</summary>
        public static float Span(float t, float a, float b) { return Smooth((t - a) / Mathf.Max(0.0001f, b - a)); }

        /// <summary>A leap in an arc from one spot on the water to another, nose along its path. 'u' 0..1.</summary>
        public static void Arc(Rig r, Vector3 from, Vector3 to, float height, float u, float roll)
        {
            if (!r.Alive) return;
            Vector3 way = Flat(to - from);
            r.pos = Vector3.Lerp(from, to, u);
            r.depth = -0.6f + 4f * height * u * (1f - u);
            r.yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            r.pitch = Mathf.Atan2(4f * height * (1f - 2f * u), Mathf.Max(1f, way.magnitude)) * Mathf.Rad2Deg;
            r.roll = roll;
            r.Apply();
        }

        /// <summary>A spray, ripple and sound where something comes out of the sea or falls back in.</summary>
        public static void Plunge(Vector3 at, float size, bool big)
        {
            Splash(at);
            SeaEventDirector.Ripple(at, size, big ? 3.5f : 2f, big ? 1.4f : 0.7f);
            BossKit.Cue(big ? AudioManager.SeaCue.BigSplash : AudioManager.SeaCue.MediumSplash, at, big ? 1.1f : 0.8f);
        }

        /// <summary>A whale's breath: a tall soft jet of spray that falls back ('height' in metres).</summary>
        public static void Spray(Vector3 at, float height)
        {
            VfxLibrary v = VfxLibrary.Instance;
            ParticleSystemRenderer look = v != null && v.splash != null ? v.splash.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
            if (look == null) return;
            var go = new GameObject("Breath");
            go.SetActive(false);
            go.transform.SetPositionAndRotation(new Vector3(at.x, BossDirector.Water(at) + 0.3f, at.z), Quaternion.Euler(-90f, 0f, 0f));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            float speed = Mathf.Sqrt(2f * 9.81f * height);
            main.duration = 0.55f; main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(height * 0.05f, height * 0.14f);
            main.startColor = new Color(0.72f, 0.88f, 1f, 0.5f);
            main.gravityModifier = 1f;
            main.maxParticles = 150;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission; emission.rateOverTime = 210f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 7f; shape.radius = height * 0.02f;
            var grow = ps.sizeOverLifetime; grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.6f));
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = look.sharedMaterial;
            go.SetActive(true);
            ps.Play();
        }

        /// <summary>A whale's breach for the camera (BreachMotion, as SkyBreach): no mark, no hit.</summary>
        public class Breach
        {
            readonly Rig r;
            readonly BreachMotion motion;
            readonly Vector3 origin;
            readonly float yaw;
            float t;
            bool up, down;
            public bool Slammed { get { return down; } }
            public bool Done { get { return t >= motion.Duration; } }
            /// <summary>0 at the start, 1 when she slams down.</summary>
            public float Flight { get { return t / motion.SlamTime; } }
            public float SlamTime { get { return motion.SlamTime; } }

            public Breach(Rig r, Vector3 origin, float yaw, float roll, float gravity, float from)
            {
                this.r = r; this.origin = Flat(origin); this.yaw = yaw;
                motion = BreachMotion.Create(r.length, 0.8f, 78f, roll, 9.81f * gravity);
                t = from;
            }

            public void Step(float dt)
            {
                if (!r.Alive || Done) return;
                t += dt;
                motion.Pose(t, origin, yaw, out Vector3 p, out Quaternion q);
                r.Set(p, q);
                if (!up && t >= 0f) { up = true; Plunge(origin, r.length * 0.4f, false); }
                if (!down && t >= motion.SlamTime)
                {
                    down = true;
                    Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, c = Flat(p);
                    for (int k = -1; k <= 1; k++) Splash(c + fwd * (r.length * 0.3f * k));
                    SeaEventDirector.Burst(c);
                    Plunge(c, r.length * 0.9f, true);
                    Rumble(0.4f + r.length * 0.02f);
                }
                if (Done) { r.yaw = yaw; r.pitch = 0f; r.roll = motion.roll; }
            }
        }

        /// <summary>A creature's nose and tail tip, from its pose.</summary>
        public static Vector3 Nose(Rig r) { return r.Alive ? r.go.transform.position + r.go.transform.forward * r.length * 0.5f : r.pos; }
        public static Vector3 Tail(Rig r) { return r.Alive ? r.go.transform.position - r.go.transform.forward * r.length * 0.5f : r.pos; }
    }

    // ------------------------------------------------------------------ Lantern Bay

    public partial class OldBull
    {
        BossMoves.Rig herald;   // the bull and four of his pod, only for the film (the fight's dolphins hunt on their own)
        readonly List<BossMoves.Rig> heralds = new List<BossMoves.Rig>();

        public override int Takes { get { return 3; } }

        public override void Arrive(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            GameObject prefab = enc != null ? enc.dolphin : null;
            herald = BossMoves.Rig.Make(d, this, prefab, BullScale, "Old Bull (entrance)", Color.clear, true);
            if (herald.Alive) Dress(herald.go);
            herald.pos = BossKit.Boat + Vector3.forward * 30f; herald.depth = -8f; herald.Apply();
            heralds.Clear();
            for (int i = 0; i < 4; i++)
            {
                BossMoves.Rig p = BossMoves.Rig.Make(d, this, prefab, 1f, "Pod (entrance)", Color.clear, true);
                p.pos = herald.pos + new Vector3(i * 2f, 0f, 6f); p.depth = -8f; p.Apply();
                heralds.Add(p);
            }
        }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            switch (take)
            {
                case 0: return AcrossTheBow(c);
                case 1: return TheCrown(c);
                default: return AlongThePod(c);
            }
        }

        // They dive and are gone; the fight's own dolphins come in later.
        public override void Station(BossDirector d, bool snap)
        {
            if (snap) { herald.Show(false); foreach (var p in heralds) p.Show(false); }
            else d.StartCoroutine(DiveAway());
        }

        IEnumerator DiveAway()
        {
            float t = 0f;
            while (t < 1.5f)
            {
                float dt = Time.deltaTime;
                t += dt;
                Away(herald, dt);
                foreach (var p in heralds) Away(p, dt);
                yield return null;
            }
            if (herald != null) herald.Show(false);
            foreach (var p in heralds) p.Show(false);
        }

        static void Away(BossMoves.Rig r, float dt)
        {
            if (r == null || !r.Alive) return;
            r.pos += r.Forward * 9f * dt;
            r.Ease(-28f, 0f, -r.length * 1.4f, dt, 0.4f);
            r.Apply();
        }

        // Calm water, a trail of ripples from one side, and he sails right across the moonlit sky.
        IEnumerator AcrossTheBow(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, from = b + new Vector3(s * 11f, 0f, 19f), to = b + new Vector3(-s * 10f, 0f, 16f + c.Vary * 5f);
            Vector3 eye = b + new Vector3(s * 1.5f, 1.2f, 6f);
            float ripple = 0f;
            BossKit.Cue(AudioManager.SeaCue.DolphinCall, from, 1.2f);
            yield return c.Shot(0.6f, u =>
            {
                Vector3 p = Vector3.Lerp(from + new Vector3(s * 12f, 0f, 3f), from, u);
                herald.pos = p; herald.yaw = -s * 90f; herald.depth = -1.4f; herald.pitch = 10f * u; herald.Apply();
                if (Time.time > ripple) { ripple = Time.time + 0.1f; SeaEventDirector.Ripple(p, 2.5f, 2f, 0.5f); }
                c.Follow(eye, from + Vector3.up * 0.8f, 6f, 46f);
            });
            BossMoves.Plunge(from, 4f, false);
            c.Title(-(int)s);
            yield return c.Shot(1.5f, u =>
            {
                c.Slow(u > 0.18f && u < 0.72f ? 0.38f : 1f);
                BossMoves.Arc(herald, from, to, 6.2f, u, s * 18f * Mathf.Sin(u * Mathf.PI));
                // Two of the pod follow him over, lower and a beat behind.
                for (int i = 0; i < 2; i++)
                {
                    float k = Mathf.Clamp01((u - 0.22f - i * 0.13f) / 0.6f);
                    Vector3 off = new Vector3(0f, 0f, 5f + i * 3f);
                    BossMoves.Arc(heralds[i], from + off, Vector3.Lerp(from, to, 0.75f) + off, 3f, k, 0f);
                }
                c.Follow(eye, herald.go != null ? herald.go.transform.position : from, 7f, Mathf.Lerp(46f, 40f, u), -s * 3f * u);
            });
            c.Slow(1f);
            BossMoves.Plunge(to, 7f, true);
            c.Shake(0.7f);
            yield return c.Shot(0.9f, u =>
            {
                BossMoves.Arc(herald, to, to + (to - from) * 0.5f, -5f, u * 0.5f, 0f);
                c.Follow(eye, to + Vector3.up * 0.5f, 5f, 40f);
            });
        }

        // The five gold points break the surface before he does. He stands up out of the water and looks at the boat.
        IEnumerator TheCrown(BossCinematic c)
        {
            float s = c.Side, L = herald.length;
            Vector3 at = BossKit.Boat + new Vector3(0f, 0f, 15f);
            bool broke = false;
            for (int i = 0; i < heralds.Count; i++) heralds[i].depth = -12f;
            yield return c.Shot(4.3f, u =>
            {
                float up = BossMoves.Span(u, 0.04f, 0.42f), down = BossMoves.Span(u, 0.88f, 1f);
                herald.pos = at;
                herald.yaw = 180f;
                herald.pitch = Mathf.Lerp(62f, 80f, up) + Mathf.Sin(Time.time * 1.6f) * 2f;
                herald.roll = Mathf.Sin(Time.time * 1.1f) * 5f;
                herald.depth = Mathf.Lerp(-L * 0.62f, L * 0.06f, up) - down * L * 0.8f;
                herald.Apply();
                if (!broke && u > 0.12f) { broke = true; BossMoves.Plunge(at, 3.5f, false); }
                if (u > 0.4f) c.Title((int)s);
                if (u > 0.5f && u < 0.5f + Time.deltaTime) BossKit.Cue(AudioManager.SeaCue.DolphinCall, at, 1.2f);
                // From close on the crown, round behind him, until the boat is in the picture.
                float turn = Mathf.Lerp(12f, 158f, BossMoves.Span(u, 0.2f, 0.95f)) * s;
                Vector3 eye = at + Quaternion.Euler(0f, turn, 0f) * Vector3.back * Mathf.Lerp(4.6f, 8.5f, u);
                eye.y = Mathf.Lerp(0.8f, 4.2f, BossMoves.Span(u, 0.25f, 1f));
                c.Look(eye, at + Vector3.up * Mathf.Lerp(0.6f, 2f, up), Mathf.Lerp(38f, 52f, u));
            });
        }

        // Alongside the pod as it runs past the boat: one, two, three, four... and the one in gold at the front.
        IEnumerator AlongThePod(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat;
            float x = b.x + s * 8f;
            BossKit.Cue(AudioManager.SeaCue.DolphinCall, b, 1.1f);
            var was = new float[5];
            yield return c.Shot(3.5f, u =>
            {
                float lead = b.z + Mathf.Lerp(9f, 25f, u);
                Porpoise(herald, new Vector3(x, 0f, lead), 1.9f, 1.25f, 0f, ref was[4]);
                for (int i = 0; i < 4; i++)
                    Porpoise(heralds[i], new Vector3(x + (i % 2 == 0 ? 1.2f : -1.4f), 0f, lead - 6.5f - i * 3.4f), 1.1f, 0.95f, 0.8f + i * 1.7f, ref was[i]);
                float z = lead + Mathf.Lerp(-19f, 5f, BossMoves.Ease01(u));
                c.Look(new Vector3(x + s * Mathf.Lerp(5f, 9f, u), Mathf.Lerp(1.1f, 2f, u), z), new Vector3(x, 0.9f, z + Mathf.Lerp(3.5f, -3.5f, u)), 52f, s * 2f);
                if (u > 0.62f) c.Title(-(int)s);
            });
            // He goes up once more, over the camera's shoulder and on ahead.
            Vector3 from = herald.pos, to = from + new Vector3(-s * 3f, 0f, 15f);
            BossMoves.Plunge(from, 4f, false);
            Vector3 eye0 = new Vector3(x + s * 9f, 2f, from.z + 5f);
            yield return c.Shot(1.25f, u =>
            {
                c.Slow(u > 0.25f && u < 0.6f ? 0.5f : 1f);
                BossMoves.Arc(herald, from, to, 5f, u, s * 25f * Mathf.Sin(u * Mathf.PI));
                for (int i = 0; i < 4; i++) Away(heralds[i], Time.deltaTime);
                c.Follow(Vector3.Lerp(eye0, new Vector3(x + s * 5f, 2.4f, from.z - 5f), BossMoves.Ease01(u)), herald.go != null ? herald.go.transform.position : to, 9f, 50f);
            });
            c.Slow(1f);
            BossMoves.Plunge(to, 6f, true);
        }

        static void Porpoise(BossMoves.Rig r, Vector3 at, float height, float period, float phase, ref float was)
        {
            float a = Time.time * Mathf.PI * 2f / period + phase, h = Mathf.Sin(a);
            r.pos = at; r.yaw = 0f; r.roll = 0f;
            r.depth = -0.5f + height * h;
            r.pitch = Mathf.Atan2(height * Mathf.Cos(a) * Mathf.PI * 2f / period, BossKit.Tide + 5f) * Mathf.Rad2Deg;
            r.Apply();
            if (was > 0f && r.depth <= 0f) BossMoves.Plunge(at + Vector3.forward * r.length * 0.4f, 2.5f, false);
            was = r.depth;
        }
    }

    // ------------------------------------------------------------------ Glow Reef

    public partial class JellyQueen
    {
        bool staged;
        readonly List<Jellyfish> court = new List<Jellyfish>();

        public override int Takes { get { return 3; } }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            staged = true;
            court.Clear();
            switch (take)
            {
                case 0: return FromAbove(c);
                case 1: return BellRises(c);
                default: return Court(d, c);
            }
        }

        public override void Station(BossDirector d, bool snap)
        {
            staged = false;
            wantDistance = 34f; wantSink = 0f;
            distance = snap ? 34f : pos.z - SeaEventDirector.BoatZ;
            if (snap) sink = 0f;
            foreach (Jellyfish j in court) if (j != null) j.gameObject.SetActive(false);
            court.Clear();
        }

        void Stage(Vector3 at, float deep) { pos.x = at.x; pos.z = at.z; sink = deep; }

        // A light deep under the water, then the whole of her from above, winding out until the boat comes in below.
        IEnumerator FromAbove(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(0f, 0f, 27f);
            int beat = 0;
            yield return c.Shot(4.3f, u =>
            {
                Stage(at, Mathf.Lerp(7f, 0f, BossMoves.Span(u, 0f, 0.55f)));
                if ((beat == 0 && u > 0.22f) || (beat == 1 && u > 0.5f) || (beat == 2 && u > 0.78f))
                {
                    beat++; pulse = 1f;
                    SeaEventDirector.Ripple(at, 6f + beat * 3f, 2.5f, 1.5f);
                    BossKit.Cue(AudioManager.SeaCue.RingFlash, at, 0.7f);
                }
                float k = BossMoves.Span(u, 0.1f, 1f);
                Vector3 mid = Vector3.Lerp(at, Vector3.Lerp(b, at, 0.46f), k);
                mid.y = Mathf.Lerp(13f, 42f, k);
                c.Down(mid, 90f, s * Mathf.Lerp(105f, 0f, k), 50f);
                if (u > 0.42f) c.Title((int)s);
            });
        }

        // The lens floats on the water and her bell comes up in front of it, higher and higher.
        IEnumerator BellRises(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(0f, 0f, 31f);
            bool broke = false, flash = false;
            float ripple = 0f;
            yield return c.Shot(4.2f, u =>
            {
                float up = BossMoves.Span(u, 0.06f, 0.6f);
                Stage(at, Mathf.Lerp(9f, -3.2f, up) + 3.2f * BossMoves.Span(u, 0.82f, 1f));
                if (Time.time > ripple && u < 0.55f)
                {
                    ripple = Time.time + 0.12f;
                    Vector2 r = Random.insideUnitCircle * 6f;
                    SeaEventDirector.Ripple(at + new Vector3(r.x, 0f, r.y), 3f, 2f, 0.6f);
                }
                if (!broke && u > 0.3f)
                {
                    broke = true; c.Shake(0.4f); BossMoves.Rumble(0.3f);
                    BossMoves.Plunge(at + Vector3.back * 5f, 9f, true);
                }
                if (!flash && u > 0.62f) { flash = true; pulse = 1f; SeaEventDirector.Burst(at + Vector3.up * 5f); BossKit.Cue(AudioManager.SeaCue.RingFlash, at, 1f); }
                if (u > 0.55f) c.Title(-(int)s);
                Vector3 eye = at + new Vector3(s * Mathf.Lerp(5f, 2f, u), Mathf.Lerp(0.7f, 1.6f, u), -Mathf.Lerp(11f, 19f, BossMoves.Ease01(u)));
                c.Look(eye, at + Vector3.up * Mathf.Lerp(0.8f, 4.2f, up), Mathf.Lerp(50f, 56f, u));
            });
        }

        // From behind her: the boat small in the dark, and one after another the lights of her court come up between.
        IEnumerator Court(BossDirector d, BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(0f, 0f, 30f);
            EncounterDirector enc = EncounterDirector.Instance;
            const int Count = 11;
            for (int i = 0; i < Count; i++)
            {
                GameObject go = d.Puppet(enc != null ? enc.moonJelly : null, Random.Range(1.3f, 2.1f), "Court Jelly");
                if (go != null) court.Add(go.GetComponent<Jellyfish>());
            }
            int lit = 0;
            yield return c.Shot(4.3f, u =>
            {
                Stage(at, Mathf.Lerp(2f, -0.8f, BossMoves.Span(u, 0f, 0.5f)));
                for (int i = 0; i < court.Count; i++)
                {
                    if (court[i] == null) continue;
                    float a = (i / (float)Count - 0.5f) * 230f, r = 9.5f + (i * 37 % 10) * 0.75f;
                    float when = 0.1f + 0.05f * (i * 7 % Count), up = BossMoves.Span(u, when, when + 0.22f);
                    Vector3 p = at + Quaternion.Euler(0f, a, 0f) * Vector3.back * r;
                    p.y = BossDirector.Water(p) + Mathf.Lerp(-6f, 0.35f, up) + Mathf.Sin(Time.time * 1.3f + i) * 0.15f;
                    court[i].transform.position = p;
                    court[i].Animate(Time.deltaTime, Vector3.zero, Mathf.Sin(Mathf.Clamp01(up) * Mathf.PI));
                }
                int now = Mathf.FloorToInt(BossMoves.Span(u, 0.15f, 0.75f) * 4f);
                if (now > lit) { lit = now; pulse = 0.8f; BossKit.Cue(AudioManager.SeaCue.RingFlash, at, 0.6f); }
                if (u > 0.5f) c.Title(-(int)s);
                Vector3 eye = at + new Vector3(s * Mathf.Lerp(15f, 6f, BossMoves.Ease01(u)), Mathf.Lerp(5.5f, 9.5f, u), Mathf.Lerp(12f, 17f, u));
                c.Look(eye, Vector3.Lerp(at, b, 0.32f) + Vector3.up * 1f, 50f);
            });
        }
    }

    // ------------------------------------------------------------------ Sunset Channel

    public partial class MantaMatriarch
    {
        public override int Takes { get { return 3; } }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            rig.lean = 0f;
            switch (take)
            {
                case 0: return UnderTheBoat(c);
                case 1: return OverTheLens(c);
                default: return WingSail(c);
            }
        }

        // High over the boat: something with wings far wider than it slides out from underneath.
        IEnumerator UnderTheBoat(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat;
            rig.lean = 1f;
            BossKit.Cue(AudioManager.SeaCue.WaveSweep, b, 0.8f);
            yield return c.Shot(4.2f, u =>
            {
                float z = Mathf.Lerp(-19f, 34f, u);
                rig.pos = b + new Vector3(s * 5f * Mathf.Sin(u * 2.6f), 0f, z);
                rig.yaw = s * Mathf.Cos(u * 2.6f) * 9f;
                rig.pitch = 0f;
                rig.roll = Mathf.Sin(u * 6f) * 7f * s;
                rig.depth = Mathf.Lerp(-2.6f, -1.1f, BossMoves.Span(u, 0.55f, 0.85f));
                rig.Apply();
                if (u > 0.4f) c.Title((int)s);
                // Straight down at first; as she draws ahead the view lifts after her toward the horizon.
                float lift = BossMoves.Span(u, 0.52f, 1f);
                Vector3 eye = b + new Vector3(0f, Mathf.Lerp(25f, 13f, lift), Mathf.Lerp(-1f, 3f, u) - 8f * lift);
                c.Down(eye, Mathf.Lerp(90f, 24f, lift), s * Mathf.Lerp(-28f, 0f, BossMoves.Span(u, 0f, 0.7f)), 50f);
            });
        }

        // She comes straight down the lane and leaps; her white belly goes over the camera and she lands before the bow.
        IEnumerator OverTheLens(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, from = b + new Vector3(-s * 1f, 0f, 50f), to = b + new Vector3(-s * 3f, 0f, 17f);
            Vector3 eye = b + new Vector3(s * 7f, 0.9f, 32f);
            yield return c.Shot(0.8f, u =>
            {
                rig.pos = from + Vector3.forward * 16f * (1f - u);
                rig.yaw = 180f; rig.roll = 0f; rig.depth = Mathf.Lerp(-1.8f, -0.7f, u); rig.pitch = 14f * u;
                rig.Apply();
                c.Follow(eye, rig.pos + Vector3.up * 1.5f, 10f, 44f);
            });
            BossMoves.Plunge(from, 7f, false);
            yield return c.Shot(1.7f, u =>
            {
                c.Slow(u > 0.3f && u < 0.66f ? 0.42f : 1f);
                BossMoves.Arc(rig, from, to, 9f, u, -s * 22f * Mathf.Sin(u * Mathf.PI));
                if (u > 0.4f) c.Title((int)s);
                c.Follow(eye, rig.go != null ? rig.go.transform.position : to, 13f, Mathf.Lerp(44f, 62f, Mathf.Sin(u * Mathf.PI)));
            });
            c.Slow(1f);
            BossMoves.Plunge(to, 12f, true);
            SeaEventDirector.Burst(to);
            BossMoves.Rumble(0.5f);
            c.Shake(1f);
            yield return c.Shot(0.8f, u =>
            {
                BossMoves.Arc(rig, to, to + new Vector3(0f, 0f, -12f), -5f, u * 0.5f, 0f);
                c.Follow(eye, to + Vector3.up, 6f, 44f);
            });
        }

        // Swimming on her side, one wing stands up out of the sea like a dark sail. Then she turns over in the air.
        IEnumerator WingSail(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 3f, 0f, 25f);
            float ripple = 0f;
            yield return c.Shot(2.7f, u =>
            {
                float over = BossMoves.Span(u, 0.05f, 0.4f) * (1f - BossMoves.Span(u, 0.82f, 1f));
                rig.pos = at + Vector3.forward * u * 6f;
                rig.yaw = 0f; rig.pitch = 0f;
                rig.roll = -s * 76f * over;
                rig.depth = Mathf.Lerp(-1.5f, 0.3f, over);
                rig.Apply();
                if (Time.time > ripple && over > 0.4f) { ripple = Time.time + 0.14f; SeaEventDirector.Ripple(rig.pos, 3.5f, 2f, 0.6f); }
                if (u > 0.35f) c.Title(-(int)s);
                Vector3 eye = rig.pos + new Vector3(s * 12f, Mathf.Lerp(0.9f, 1.8f, u), Mathf.Lerp(11f, -6f, BossMoves.Ease01(u)));
                c.Look(eye, rig.pos + Vector3.up * 2.2f * over, 46f, -s * 4f * over);
            });
            Vector3 from = rig.pos, to = from + new Vector3(0f, 0f, 17f), eye0 = from + new Vector3(s * 12f, 1.8f, -6f);
            BossMoves.Plunge(from, 6f, false);
            yield return c.Shot(1.4f, u =>
            {
                c.Slow(u > 0.25f && u < 0.65f ? 0.45f : 1f);
                BossMoves.Arc(rig, from, to, 6.5f, u, -s * 360f * BossMoves.Ease01(u));
                c.Follow(Vector3.Lerp(eye0, eye0 + new Vector3(-s * 5f, 1.5f, -4f), u), rig.go != null ? rig.go.transform.position : to, 9f, 48f);
            });
            c.Slow(1f);
            rig.roll = 0f; rig.pitch = -10f;
            BossMoves.Plunge(to, 10f, true);
            c.Shake(0.7f);
        }
    }

    // ------------------------------------------------------------------ Orca Strait

    public partial class Frostfin
    {
        public override int Takes { get { return 3; } }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            switch (take)
            {
                case 0: return TheFin(c);
                case 1: return BeforeTheBow(c);
                default: return TheTail(c);
            }
        }

        // A long lens at the waterline and one tall fin, coming. It fills the picture, sinks, and passes under the boat.
        IEnumerator TheFin(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, eye = b + new Vector3(s * 1.6f, 0.8f, 9f);
            BossKit.Cue(AudioManager.SeaCue.OrcaCall, b + Vector3.forward * 40f, 1.2f);
            float ripple = 0f;
            rig.lean = 0.4f;
            yield return c.Shot(2.9f, u =>
            {
                float run = Mathf.Lerp(0.35f * u, u * u, 0.6f) / 0.74f, dive = BossMoves.Span(u, 0.86f, 1f);
                rig.pos = b + new Vector3(-s * Mathf.Sin(u * 5f) * 1.6f * (1f - u), 0f, Mathf.Lerp(66f, 17f, Mathf.Clamp01(run)));
                rig.yaw = 180f; rig.roll = 0f;
                rig.thrash = u;
                rig.pitch = -18f * dive;
                rig.depth = Mathf.Lerp(-0.45f, -5f, dive);   // the fin and the top of her back cut the water
                rig.Apply();
                if (Time.time > ripple) { ripple = Time.time + 0.12f; SeaEventDirector.Ripple(rig.pos + Vector3.back * 5f, 3.5f, 2f, 0.6f); }
                if (u > 0.45f) c.Title((int)s);
                if (u > 0.8f) c.Shake(0.45f);
                c.Look(eye + Vector3.up * 0.8f * dive, rig.pos + Vector3.up * 1.7f, Mathf.Lerp(13f, 44f, u * u));
            });
            BossMoves.Plunge(b + new Vector3(0f, 0f, 14f), 7f, false);
            c.Shake(0.8f);
            BossMoves.Rumble(0.4f);
            // And from above: a black and white shape, longer than the boat many times over, going by beneath.
            yield return c.Shot(1.4f, u =>
            {
                rig.pos = b + new Vector3(s * 1f, 0f, Mathf.Lerp(17f, -20f, u));
                rig.pitch = 0f; rig.yaw = 180f;
                rig.depth = -2.8f;
                rig.Apply();
                c.Down(b + new Vector3(0f, Mathf.Lerp(23f, 20f, u), -1f), 90f, s * Mathf.Lerp(24f, 14f, u), 48f);
            });
            c.CutBack = true;   // she is behind the boat now; she comes back ahead under the black
        }

        // From the deck: the sea in front of the bow swells, and she stands up out of it, taller than the mast.
        IEnumerator BeforeTheBow(BossCinematic c)
        {
            float s = c.Side, L = rig.length;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 1.5f, 0f, 11f);
            bool broke = false, called = false;
            rig.lean = 0f;
            yield return c.Shot(4.3f, u =>
            {
                float up = BossMoves.Span(u, 0.1f, 0.44f), down = BossMoves.Span(u, 0.8f, 1f);
                rig.pos = at;
                rig.yaw = 180f + s * 8f;
                rig.pitch = Mathf.Lerp(66f, 82f, up) + Mathf.Sin(Time.time * 0.9f) * 2f;
                rig.roll = Mathf.Sin(Time.time * 0.8f) * 4f + s * (30f + 24f * BossMoves.Span(u, 0.45f, 0.7f));   // she turns one eye to you
                rig.depth = Mathf.Lerp(-L * 0.75f, L * 0.1f, up) - down * L * 0.75f;
                rig.Apply();
                if (!broke && u > 0.17f) { broke = true; BossMoves.Plunge(at, 7f, true); c.Shake(0.55f); BossMoves.Rumble(0.35f); }
                if (!called && u > 0.48f) { called = true; BossKit.Cue(AudioManager.SeaCue.OrcaCall, at, 1.3f); }
                if (u > 0.48f) c.Title((int)s);
                Vector3 eye = BossKit.Boat + new Vector3(s * Mathf.Lerp(4.2f, 3f, u), Mathf.Lerp(1.9f, 2.5f, u), Mathf.Lerp(-7.5f, -5.5f, u));
                c.Look(eye, at + Vector3.up * Mathf.Lerp(0.8f, 3.4f, up), Mathf.Lerp(46f, 43f, u));
            });
        }

        // Her tail lifts clear of the water and hangs there, dripping. Then it comes down.
        IEnumerator TheTail(BossCinematic c)
        {
            float s = c.Side, L = rig.length;
            Vector3 b = BossKit.Boat, at = b + new Vector3(s * 5f, 0f, 27f);   // (her head; the tail is toward -s)
            rig.lean = 0f;
            rig.yaw = s * 90f;
            Vector3 mark = at - Vector3.right * s * L * 0.72f;
            System.Action<float> pose = p =>
            {
                rig.yaw = s * 90f; rig.roll = 0f; rig.pitch = p;
                rig.pos = rig.About(at, -L * 0.12f, L * 0.3f);
                rig.Apply();
            };
            yield return c.Shot(2.7f, u =>
            {
                float up = BossMoves.Span(u, 0f, 0.55f);
                pose(Mathf.Lerp(0f, -64f, up) + Mathf.Sin(Time.time * 2.1f) * 2.5f * up);
                if (u > 0.4f) c.Title(-(int)s);
                Vector3 eye = mark + new Vector3(-s * Mathf.Lerp(7f, 3f, u), Mathf.Lerp(1f, 1.4f, u), -Mathf.Lerp(16f, 13f, u));
                c.Follow(eye, Vector3.Lerp(mark + Vector3.up * 1f, BossMoves.Tail(rig), 0.75f), 5f, 48f, s * 2f);
            });
            Vector3 last = mark + new Vector3(-s * 3f, 1.4f, -13f);
            yield return c.Shot(0.34f, u =>
            {
                pose(Mathf.Lerp(-64f, 5f, u * u * u));
                c.Follow(last, Vector3.Lerp(mark + Vector3.up * 1.5f, BossMoves.Tail(rig), 0.6f), 9f, 48f, s * 2f);
            });
            BossMoves.Plunge(mark, 11f, true);
            BossMoves.Splash(mark + new Vector3(1.5f, 0f, -1.5f));
            BossMoves.Splash(mark + new Vector3(-1.5f, 0f, -2.5f));
            BossMoves.Rumble(0.6f);
            c.Shake(1.2f);
            yield return c.Shot(1f, u =>
            {
                pose(Mathf.Lerp(5f, -4f, u));
                c.Follow(last, mark + Vector3.up * 1.5f, 6f, 48f, s * 2f * (1f - u));
            });
        }
    }

    // ------------------------------------------------------------------ Storm Reach

    public partial class StormSinger
    {
        public override int Takes { get { return 3; } }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            switch (take)
            {
                case 0: return ThreeFlashes(c);
                case 1: return TheCalvesFirst(d, c);
                default: return Flukes(c);
            }
        }

        public override void Station(BossDirector d, bool snap)
        {
            if (SkyController.Instance != null) SkyController.Instance.eventDim = 0f;
            base.Station(d, snap);
        }

        // The run can end in the middle of the film: never leave the sky dark.
        public override void Cleanup(BossDirector d)
        {
            if (SkyController.Instance != null) SkyController.Instance.eventDim = 0f;
            base.Cleanup(d);
        }

        static void Flash(float strength)
        {
            if (SkyController.Instance != null) SkyController.Instance.TriggerLightning(strength);
        }

        // Near dark. A flash: an empty sea. A flash: she is hanging in the air. A flash as she comes down.
        IEnumerator ThreeFlashes(BossCinematic c)
        {
            float s = c.Side;
            SkyController sky = SkyController.Instance;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 6f, 0f, 54f), eye = b + new Vector3(s * 5f, 1.5f, 13f);
            foreach (var calf in calves) { calf.escort = false; calf.Show(false); }
            float dark = 0f;
            rig.pos = at; rig.depth = -20f; rig.Apply();
            yield return c.Shot(0.6f, u =>
            {
                dark = 0.75f;
                if (sky != null) sky.eventDim = dark;
                if (u > 0.3f && u < 0.3f + Time.deltaTime / 0.6f * 1.01f) Flash(0.55f);
                c.Look(eye, at + Vector3.up * 5f, 36f);
            });
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, at, 1f);
            var breach = new BossMoves.Breach(rig, at, s * 65f, s * 130f, 1.6f, 0f);
            bool second = false, third = false;
            while (!breach.Slammed)
            {
                breach.Step(Time.deltaTime);
                float f = breach.Flight;
                if (!second && f > 0.4f) { second = true; Flash(1f); c.Title((int)s); }
                if (second && !third) Hold(sky, f);
                if (!third && f > 0.86f) { third = true; Flash(0.8f); }
                c.Slow(f > 0.42f && f < 0.6f ? 0.45f : 1f);
                c.Look(eye + Vector3.back * f, at + Vector3.up * Mathf.Lerp(5f, 7.5f, Mathf.Sin(Mathf.Clamp01(f) * Mathf.PI)), Mathf.Lerp(36f, 32f, f));
                yield return null;
            }
            c.Slow(1f);
            c.Shake(1.1f);
            yield return c.Shot(0.7f, u =>
            {
                breach.Step(Time.deltaTime);
                if (sky != null) sky.eventDim = dark * (1f - u);
                c.Look(eye + Vector3.back, at + Vector3.up * 5f, 32f);
            });
        }

        // The great flash flickers on while she hangs there, so there is time to see her.
        static void Hold(SkyController sky, float f)
        {
            if (sky != null && f < 0.66f) sky.lightning = Mathf.Max(sky.lightning, 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 31f));
        }

        // Low behind a calf. It blows, its twin blows, the camera climbs past them, and the sea ahead turns out to be her.
        IEnumerator TheCalvesFirst(BossDirector d, BossCinematic c)
        {
            float s = c.Side, L = rig.length;
            Vector3 b = BossKit.Boat;
            BossMoves.Rig near = s < 0f ? calfA : calfB, far = s < 0f ? calfB : calfA;
            foreach (var calf in calves) calf.escort = false;
            int blow = 0;
            yield return c.Shot(4.6f, u =>
            {
                rig.pos = b + new Vector3(-s * 2f, 0f, Mathf.Lerp(46f, 50f, u));
                rig.yaw = 0f; rig.pitch = 0f; rig.roll = 0f;
                rig.depth = Mathf.Lerp(-L * 0.3f, -L * 0.06f, BossMoves.Span(u, 0.3f, 0.62f));
                rig.Apply();
                Beside(near, rig.pos + new Vector3(s * 9f, 0f, -17f), u, 0f);
                Beside(far, rig.pos + new Vector3(-s * 11f, 0f, -9f), u, 1.7f);
                if (blow == 0 && u > 0.14f) { blow++; Blow(d, near, 1f); }
                if (blow == 1 && u > 0.34f) { blow++; Blow(d, far, 1f); }
                if (blow == 2 && u > 0.62f) { blow++; Blow(d, rig, 1.6f); BossMoves.Rumble(0.35f); c.Shake(0.5f); BossKit.Cue(AudioManager.SeaCue.WhaleSong, rig.pos, 1f); c.Title(-(int)s); }
                float k = BossMoves.Span(u, 0.2f, 0.85f);
                Vector3 eye = Vector3.Lerp(near.pos + new Vector3(s * 4.5f, 1.7f, -10f), rig.pos + new Vector3(s * 7f, 15f, -37f), k);
                c.Look(eye, Vector3.Lerp(near.pos + new Vector3(0f, 1.2f, 4f), rig.pos + new Vector3(0f, 1.5f, 4f), k), Mathf.Lerp(44f, 54f, k));
            });
        }

        static void Beside(BossMoves.Rig r, Vector3 at, float u, float phase)
        {
            r.pos = at; r.yaw = 0f; r.pitch = 0f; r.roll = 0f;
            r.depth = -r.length * 0.09f + Mathf.Sin(Time.time * 1.4f + phase) * 0.3f;
            r.Apply();
        }

        static void Blow(BossDirector d, BossMoves.Rig r, float size)
        {
            Vector3 p = BossMoves.Flat(r.pos) + r.Forward * (r.length * 0.3f);
            BossMoves.Spray(p, (2.5f + r.length * 0.16f) * size);
            BossMoves.Splash(p);
            BossKit.Cue(AudioManager.SeaCue.Breath, p, 1f);
        }

        // Past the little boat, a back like an island rolls over; the flukes come up as wide as the lane and slide down.
        IEnumerator Flukes(BossCinematic c)
        {
            float s = c.Side, L = rig.length;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 4f, 0f, 24f);
            Vector3 fwd = Quaternion.Euler(0f, -s * 28f, 0f) * Vector3.forward;
            rig.lean = 0f;
            bool blown = false, gone = false;
            foreach (var calf in calves) { calf.escort = false; calf.Show(false); }
            yield return c.Shot(4.3f, u =>
            {
                float roll = BossMoves.Span(u, 0f, 0.42f), lift = BossMoves.Span(u, 0.34f, 0.66f), slide = BossMoves.Span(u, 0.72f, 1f);
                rig.yaw = -s * 28f;
                rig.pos = at + fwd * (L * (0.5f * roll - 0.3f + 0.1f * lift));
                rig.pitch = Mathf.Lerp(Mathf.Lerp(14f, -20f, roll), -76f, lift);
                rig.depth = -L * 0.22f + L * 0.17f * Mathf.Sin(roll * Mathf.PI) * (1f - lift) - L * 0.04f * lift - L * 0.8f * slide;
                rig.roll = Mathf.Sin(Time.time * 0.8f) * 3f;
                rig.Apply();
                if (!blown && u > 0.08f) { blown = true; BossMoves.Spray(BossMoves.Nose(rig), 7f); BossKit.Cue(AudioManager.SeaCue.Breath, rig.pos, 1.1f); }
                if (!gone && u > 0.9f) { gone = true; BossMoves.Plunge(rig.pos, 9f, true); c.Shake(0.4f); }
                if (u > 0.5f) c.Title((int)s);
                c.Slow(u > 0.6f && u < 0.72f ? 0.5f : 1f);
                Vector3 eye = BossKit.Boat + new Vector3(s * Mathf.Lerp(6f, 7f, u), Mathf.Lerp(1.5f, 4f, BossMoves.Ease01(u)), Mathf.Lerp(-7.5f, -10f, u));
                c.Look(eye, at + new Vector3(0f, Mathf.Lerp(1.5f, 5f, lift), 0f), Mathf.Lerp(40f, 46f, u));
            });
            c.Slow(1f);
        }
    }

    // ------------------------------------------------------------------ Aurora Deep

    public partial class StarWhale
    {
        readonly List<EventProps.Prop> sky = new List<EventProps.Prop>();

        public override int Takes { get { return 3; } }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            sky.Clear();
            switch (take)
            {
                case 0: return IntoTheAurora(d, c);
                case 1: return AlongHerSide(d, c);
                default: return Constellation(d, c);
            }
        }

        public override void Station(BossDirector d, bool snap)
        {
            foreach (var p in sky) d.Props.Kill(p);
            sky.Clear();
            base.Station(d, snap);
        }

        // She breaches and the camera goes up with her, and on up, into the aurora; then the sea shakes.
        IEnumerator IntoTheAurora(BossDirector d, BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 4f, 0f, 56f), eye = b + new Vector3(s * 8f, 1.3f, 20f);
            foreach (var calf in calves) { calf.escort = false; calf.Show(false); }
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, at, 1.1f);
            var breach = new BossMoves.Breach(rig, at, -s * 70f, s * 140f, 1.45f, -0.35f);
            bool thud = false;
            float after = 0f;
            while (after < 1.1f)
            {
                float dt = Time.deltaTime;
                breach.Step(dt);
                float f = breach.Flight;
                if (breach.Slammed)
                {
                    if (!thud) { thud = true; c.Shake(1.3f); }
                    after += dt;
                }
                if (f > 0.45f) c.Title((int)s);
                // Up with her nose, past it at the top to the sky, and back down to the fall of white water.
                float past = BossMoves.Span(f, 0.36f, 0.62f), back = BossMoves.Span(f, 0.82f, 1.05f);
                Vector3 her = Vector3.Lerp(at + Vector3.up * 2f, BossMoves.Nose(rig), BossMoves.Span(f, 0f, 0.15f));
                her.y = Mathf.Max(1f, her.y);
                Vector3 look = Vector3.Lerp(Vector3.Lerp(her, at + new Vector3(0f, 32f, 10f), past), at + Vector3.up * 5f, back);
                c.Follow(eye, look, 5f, Mathf.Lerp(Mathf.Lerp(44f, 60f, past), 50f, back), s * 3f * past * (1f - back));
                yield return null;
            }
        }

        // From her tail to her eye, close enough to touch, and it takes a while. Then all of her, and the boat.
        IEnumerator AlongHerSide(BossDirector d, BossCinematic c)
        {
            float s = c.Side, L = rig.length;
            Vector3 b = BossKit.Boat, at = b + new Vector3(-s * 7f, 0f, 26f);
            bool blown = false;
            foreach (var calf in calves) calf.escort = false;
            yield return c.Shot(5.2f, u =>
            {
                rig.pos = at; rig.yaw = 0f; rig.pitch = 0f;
                rig.roll = s * 5f;   // she leans a little toward the lens
                rig.depth = -L * 0.035f + Mathf.Sin(Time.time * 0.8f) * 0.25f;
                rig.Apply();
                Vector3 side = rig.pos + new Vector3(-s * 13f, 0f, -8f);
                for (int i = 0; i < calves.Count; i++)
                {
                    calves[i].pos = side + new Vector3(-s * i * 7f, 0f, i * 11f);
                    calves[i].yaw = calves[i].pitch = 0f; calves[i].depth = -1.2f; calves[i].Apply();
                }
                float run = BossMoves.Span(u, 0f, 0.62f), pull = BossMoves.Span(u, 0.6f, 0.98f);
                Vector3 close = rig.pos + new Vector3(s * 9f, 1.5f, Mathf.Lerp(-L * 0.55f, L * 0.42f, run));
                Vector3 wide = rig.pos + new Vector3(s * 25f, 19f, -36f);
                Vector3 seeClose = rig.pos + new Vector3(0f, 0.9f, Mathf.Lerp(-L * 0.38f, L * 0.3f, run));
                if (!blown && u > 0.6f)
                {
                    blown = true;
                    Vector3 p = BossMoves.Flat(rig.pos) + Vector3.forward * L * 0.3f;
                    BossMoves.Spray(p, 9f);
                    BossKit.Cue(AudioManager.SeaCue.Breath, p, 1.2f);
                    BossKit.Cue(AudioManager.SeaCue.WhaleSong, p, 0.9f);
                }
                if (u > 0.66f) c.Title((int)s);
                c.Look(Vector3.Lerp(close, wide, pull), Vector3.Lerp(seeClose, rig.pos + new Vector3(s * 3f, 0f, -4f), pull), Mathf.Lerp(50f, 52f, pull));
            });
        }

        // High up among hanging stars: three shapes of light swim below, two small and one vast. The stars let go.
        IEnumerator Constellation(BossDirector d, BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat, at = b + new Vector3(0f, 0f, 27f);
            const int Count = 16;
            var spots = new Vector3[Count];
            for (int i = 0; i < Count; i++)
            {
                float a = i / (float)Count * Mathf.PI * 2f, r = 17f + (i * 7 % 5) * 2.4f;
                spots[i] = at + new Vector3(Mathf.Cos(a) * r, 11f + (i * 5 % 7), Mathf.Sin(a) * r);
            }
            var landed = new bool[Count];
            foreach (var calf in calves) calf.escort = false;
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, at, 1.1f);
            yield return c.Shot(5f, u =>
            {
                rig.pos = at + Vector3.forward * u * 7f; rig.yaw = Mathf.Sin(u * 3f) * 7f * s; rig.pitch = 0f; rig.roll = 0f;
                rig.depth = Mathf.Lerp(-3.4f, -1.4f, BossMoves.Span(u, 0.1f, 0.6f));
                rig.Apply();
                for (int i = 0; i < calves.Count; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    calves[i].pos = rig.pos + new Vector3(side * (12f + 1.5f * Mathf.Sin(u * 4f + i)), 0f, -7f - i * 5f + 5f * u);
                    calves[i].yaw = -side * Mathf.Sin(u * 5f) * 8f; calves[i].pitch = calves[i].roll = 0f; calves[i].depth = -1.3f; calves[i].Apply();
                }
                while (sky.Count < Count && u > 0.04f + sky.Count * 0.026f)
                {
                    var p = d.Props.Glow(spots[sky.Count], Star, 0.85f, 0f, Vector3.zero, 1.6f, 0.8f, PropShape.Star);
                    if (p != null) p.withTide = false;
                    sky.Add(p);
                    if (p == null) break;
                }
                for (int i = 0; i < sky.Count; i++)
                {
                    if (sky[i] == null || !sky[i].Alive) continue;
                    float fall = Mathf.Clamp01((u - 0.66f - i * 0.011f) / 0.13f);
                    Vector3 p = spots[i];
                    p.y = Mathf.Lerp(p.y, 0f, fall * fall);
                    sky[i].t.position = p;
                    if (fall >= 1f && !landed[i])
                    {
                        landed[i] = true;
                        SeaEventDirector.Ripple(p, 4f, 2.5f, 1f);
                        d.Props.Kill(sky[i]);
                        if (i % 5 == 0) BossKit.Cue(AudioManager.SeaCue.RingFlash, p, 0.6f);
                    }
                }
                if (u > 0.4f) c.Title(-(int)s);
                float k = BossMoves.Ease01(u);
                float pitch = Mathf.Lerp(88f, 38f, BossMoves.Span(u, 0.35f, 1f)), yaw = s * Mathf.Lerp(80f, 0f, k);
                Vector3 mid = Vector3.Lerp(rig.pos, at + Vector3.back * 6f, k);
                c.Down(mid - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * Mathf.Lerp(48f, 40f, k), pitch, yaw, 54f);
            });
        }
    }

    // ------------------------------------------------------------------ Kraken Hollow

    public partial class Kraken
    {
        readonly List<Arm> shown = new List<Arm>();

        public override int Takes { get { return 3; } }

        public override void Arrive(BossDirector d)
        {
            Build(d);
            quiet = true;
            mood = 0f;
            shown.Clear();
        }

        public override IEnumerator Take(int take, BossDirector d, BossCinematic c)
        {
            switch (take)
            {
                case 0: return TheEye(c);
                case 1: return ArmsRound(c);
                default: return OverItsHead(c);
            }
        }

        public override void Station(BossDirector d, bool snap)
        {
            foreach (Arm a in shown) Release(a);
            shown.Clear();
            wantX = 0f; wantZ = Ahead; headUpWant = 1f; lidWant = 0f;
            if (snap) { headX = 0f; headZ = Ahead; headUp = 1f; lid = 0f; }
            quiet = false;
        }

        void Head(float x, float ahead, float up) { headX = wantX = x; headZ = wantZ = ahead; headUp = headUpWant = up; }

        void TakeArms(int count)
        {
            for (int i = 0; i < count; i++) { Arm a = TakeArm(); if (a != null) { shown.Add(a); Show(a, true); } }
        }

        // One arm of a ring round 'centre', 'k' 0..1 of the way up, curling in over it.
        void Ring(int i, Vector3 centre, float angle, float radius, float visible, float bend, float k)
        {
            Vector3 surf = centre + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            surf.y = 0f;
            Emerge(shown[i], surf, centre - surf, visible, bend + 6f * Mathf.Sin(Time.time * 1.1f + i), (1f - k) * (visible + 7f),
                   ArmPose(1.3f + 0.5f * Mathf.Sin(Time.time * 1.3f + i), 7f, 0.5f, 2.2f));
        }

        // A wall of wet skin. It is an eyelid. It opens, finds the boat, and the camera is thrown back.
        IEnumerator TheEye(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat;
            Head(0f, 60f, 1f);
            lid = lidWant = 1f;
            bool open = false, thrown = false;
            yield return c.Shot(5f, u =>
            {
                Vector3 at = eye != null && u > 0f ? eye.transform.position : new Vector3(b.x * 0f, EyeAbove, b.z + 60f);
                Vector3 to = b - at; to.y = 0f; to.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, to);
                if (!open && u > 0.17f) { open = true; lidWant = 0f; c.Shake(0.7f); BossMoves.Rumble(0.45f); BossKit.Cue(AudioManager.SeaCue.EyeOpen, at, 1.5f); }
                pupil = u < 0.38f ? Mathf.Lerp(0.6f, 0.18f, BossMoves.Span(u, 0.26f, 0.36f)) : 0.18f;
                if (!thrown && u > 0.43f)
                {
                    thrown = true; TakeArms(8); c.Shake(1f); BossMoves.Rumble(0.6f);
                    BossKit.Cue(AudioManager.SeaCue.ArmRise, at, 1.2f);
                }
                Vector3 centre = new Vector3(0f, 0f, b.z + 62f);
                for (int i = 0; i < shown.Count; i++)
                    Ring(i, centre, i * 45f + 20f, 26f + (i % 3) * 3f, 21f + (i % 3) * 3f, 8f,
                         BossMoves.Span(u, 0.42f + (i % 4) * 0.02f, 0.62f + (i % 4) * 0.02f) * (1f - BossMoves.Span(u, 0.84f, 1f)));
                if (u > 0.6f) c.Title(-(int)s);
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01((u - 0.43f) / 0.2f), 3f);
                Vector3 close = at + to * Mathf.Lerp(12.5f, 9.5f, u / 0.43f) + right * s * 2f + Vector3.up * 0.8f;
                Vector3 wide = b + new Vector3(s * 5f, 3.2f, Mathf.Lerp(8f, 4f, u));
                c.Look(Vector3.Lerp(close, wide, k), Vector3.Lerp(at, at + Vector3.up * 5f, k), Mathf.Lerp(30f, 50f, k));
            });
        }

        // The sea round the boat opens in eight places. The camera turns with nowhere to look away to, and ends on the head.
        IEnumerator ArmsRound(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat;
            Head(0f, 56f, 0f);
            lid = 1f; lidWant = 1f;
            TakeArms(8);
            BossMoves.Rumble(0.5f);
            BossKit.Cue(AudioManager.SeaCue.ArmRise, b, 1.3f);
            int splash = 0;
            bool risen = false, open = false;
            yield return c.Shot(5.4f, u =>
            {
                for (int i = 0; i < shown.Count; i++)
                {
                    float from = 0.02f + i * 0.035f;
                    Ring(i, b, 22.5f + i * 45f * s, 22f, 17f + (i % 3) * 2f, 16f, BossMoves.Span(u, from, from + 0.2f) * (1f - BossMoves.Span(u, 0.68f, 0.9f)));
                }
                while (splash < shown.Count && u > 0.05f + splash * 0.035f)
                {
                    Splash(b + Quaternion.Euler(0f, 22.5f + splash * 45f * s, 0f) * Vector3.forward * 22f, 7f);
                    splash++; c.Shake(0.35f);
                }
                if (!risen && u > 0.46f)
                {
                    risen = true; headUpWant = 1f;
                    c.Shake(0.8f); BossMoves.Rumble(0.6f);
                    BossKit.Cue(AudioManager.SeaCue.BigSplash, b + Vector3.forward * 50f, 1.5f);
                    for (int i = 0; i < 4; i++) Splash(b + new Vector3(-9f + i * 6f, 0f, 48f), 8f);
                }
                if (!open && u > 0.74f) { open = true; lidWant = 0f; BossKit.Cue(AudioManager.SeaCue.EyeOpen, b + Vector3.forward * 50f, 1.4f); }
                if (u > 0.7f) c.Title((int)s);
                float turn = s * Mathf.Lerp(200f, 0f, BossMoves.Span(u, 0f, 0.62f));
                Vector3 eye = b + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0f, -Mathf.Lerp(7f, 11f, u));
                eye.y = Mathf.Lerp(1.4f, 5.5f, u);
                c.Look(eye, b + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, Mathf.Lerp(4.5f, 5f, u), 14f), Mathf.Lerp(64f, 50f, u));
            });
        }

        // High behind it as it surfaces: water pours off the great head, and beyond it, very small, one light.
        IEnumerator OverItsHead(BossCinematic c)
        {
            float s = c.Side;
            Vector3 b = BossKit.Boat;
            Head(0f, 46f, 0f);
            headUpWant = 1f;
            lid = 1f; lidWant = 1f;
            TakeArms(6);
            BossMoves.Rumble(0.6f);
            BossKit.Cue(AudioManager.SeaCue.BigSplash, b + Vector3.forward * 46f, 1.4f);
            float next = 0f;
            bool arms = false;
            yield return c.Shot(4.8f, u =>
            {
                Vector3 h = b + new Vector3(0f, 0f, 46f); h.x = 0f;
                if (u < 0.4f && Time.time > next) { next = Time.time + 0.2f; Splash(h + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-7f, 7f)), 7f); }
                if (u > 0.4f) lidWant = 0f;
                if (!arms && u > 0.3f) { arms = true; c.Shake(0.6f); BossKit.Cue(AudioManager.SeaCue.ArmRise, b, 1.2f); }
                // Three arms each side make a lane down to the boat.
                for (int i = 0; i < shown.Count; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    int row = i / 2;
                    float from = 0.3f + row * 0.09f;
                    float k = BossMoves.Span(u, from, from + 0.22f);
                    Vector3 surf = b + new Vector3(side * (21f - row * 2f), 0f, 26f - row * 13f);
                    Emerge(shown[i], surf, Vector3.left * side, 17f, 14f + 6f * Mathf.Sin(Time.time + i), (1f - k) * 25f,
                           ArmPose(1.3f + 0.4f * Mathf.Sin(Time.time * 1.2f + i), 7f, 0.5f, 2f));
                }
                if (u > 0.5f) c.Title(-(int)s);
                Vector3 eye = h + new Vector3(s * Mathf.Lerp(24f, 30f, BossMoves.Ease01(u)), Mathf.Lerp(11f, 34f, BossMoves.Span(u, 0f, 0.8f)), Mathf.Lerp(30f, 24f, u));   // (wide of the head: the boat has to show past it)
                c.Look(eye, Vector3.Lerp(h + Vector3.up * 6f, b + new Vector3(0f, 0f, 9f), BossMoves.Span(u, 0.15f, 0.7f)), Mathf.Lerp(52f, 40f, BossMoves.Span(u, 0.45f, 1f)));
            });
        }
    }
}
