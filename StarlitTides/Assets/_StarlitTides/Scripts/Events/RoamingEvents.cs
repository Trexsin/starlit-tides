// Roaming sea events: they can turn up in any zone (SeaEventDirector.Roaming), one per zone, and
// each asks for something no other event does.
//
//   ShellGame      watch and pick: a pearl goes under one of three shells, the shells change places,
//                  and you sail into the one you think has it. Three rounds, each quicker.
//   SilverShoal    herd: a shoal of silver fish shies away from the boat. Push it into the moon nets.
//   LostCalf       look after: a whale calf swims at your side, so you need room for two. Bring it to
//                  its mother.
//   StarGeodes     smash: golden geodes that only a dash breaks. Each one broken readies the dash
//                  again, so a row of them can be taken in one go.
//
// RoamingEvents.Bold.cs has the three about risking light: MoonlitMarket, LightThief, CursedTreasure.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public abstract class RoamingEvent : SeaEvent
    {
        protected static float BoatX { get { return SeaEventDirector.BoatX; } }
        protected static float BoatZ { get { return SeaEventDirector.BoatZ; } }
        protected static float Tide { get { return SeaEventDirector.Tide; } }
        /// <summary>How far to each side the boat can sail.</summary>
        protected static float Reach { get { return PlayArea.HalfWidth - 1f; } }
        protected static float Rand(float a, float b) { return GameRandom.Encounter.Range(a, b); }
        protected static float Ease(float t) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)); }

        protected static void Filler(float scale) { if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = scale; }

        protected static void Say(string text) { if (HudView.Instance != null) HudView.Instance.Popup(text); }

        protected static void Cue(AudioManager.SeaCue cue, Vector3 at, float volume = 1f)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(cue, at, volume);
        }

        /// <summary>How well it went, 0..1: the share of the pay, and the prize too when 'won'.</summary>
        protected static void Finish(SeaEventDirector d, float share, bool won, string message)
        {
            if (won) d.WinPrize();
            if (share > 0f) SeaEventDirector.Pay(share, 0.15f, 1000f, SeaEventDirector.EventXp, message);
            else Say(message);
        }

        public override void Cleanup(SeaEventDirector d) { Filler(1f); }
    }

    // ------------------------------------------------------------------------ Shell Game
    public class ShellGame : RoamingEvent
    {
        public override string Title { get { return "Shell Game"; } }
        public override string Hint { get { return "Keep your eye on the pearl, then sail into its shell"; } }
        public override Color Tint { get { return new Color(1f, 0.82f, 0.86f); } }
        public override Prize Prize { get { return Prize.Pearl; } }
        public override string Progress(SeaEventDirector d) { return choosing ? "CHOOSE A SHELL" : found + " / " + Rounds + " pearls found"; }

        const int Rounds = 3;
        const float Spacing = 8.5f, Ahead = 20f, Pick = 3.1f;
        int found;
        bool choosing;

        class Shell { public EventProps.Prop prop; public Transform lid; public GameObject pearl; public float x, dz, open; public bool holds; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.3f);
            for (int round = 0; round < Rounds; round++)
            {
                float centre = Mathf.Clamp(BoatX, -Reach + Spacing, Reach - Spacing);
                float z = BoatZ + Ahead;
                var shells = new List<Shell>();
                for (int i = 0; i < 3; i++)
                {
                    var s = new Shell { x = centre + (i - 1) * Spacing };
                    GameObject go = ObstacleKit.Shell(out s.lid, out s.pearl);
                    if (go == null) yield break;
                    go.transform.position = new Vector3(s.x, 0f, z);
                    s.prop = d.Props.Adopt(go, 0.25f, false);
                    shells.Add(s);
                }
                Shell holds = shells[GameRandom.Encounter.Range(0, 3)];
                foreach (Shell s in shells) s.holds = s == holds;
                SeaEventDirector.Ripple(new Vector3(centre, 0f, z), 8f, 1.6f, 1.4f);

                // Open, so the pearl can be seen, then shut.
                for (float t = 0f; t < 1.9f; t += Time.deltaTime)
                {
                    foreach (Shell s in shells) s.open = Ease(t / 0.45f) * (1f - Ease((t - 1.5f) / 0.35f));
                    Place(shells, ref z);
                    yield return null;
                }

                // They change places, more often and quicker each round and further into the voyage.
                int swaps = 3 + round * 2;
                float each = Mathf.Lerp(0.62f, 0.36f, round / (float)(Rounds - 1)) - 0.06f * Mathf.Clamp01(AttackDirector.Heat);
                int last = -1;
                for (int n = 0; n < swaps; n++)
                {
                    int still = GameRandom.Encounter.Range(0, 3);
                    if (still == last) still = (still + 1) % 3;   // not the same two again
                    last = still;
                    Shell a = shells[(still + 1) % 3], b = shells[(still + 2) % 3];
                    float ax = a.x, bx = b.x;
                    for (float t = 0f; t < each; t += Time.deltaTime)
                    {
                        float k = Ease(t / each), side = Mathf.Sin(k * Mathf.PI) * 2.7f;
                        a.x = Mathf.Lerp(ax, bx, k); b.x = Mathf.Lerp(bx, ax, k);
                        a.dz = side; b.dz = -side;
                        Place(shells, ref z);
                        yield return null;
                    }
                    a.x = bx; b.x = ax; a.dz = b.dz = 0f;
                    SeaEventDirector.Ripple(new Vector3((ax + bx) * 0.5f, 0f, z), 3f, 1.2f, 0.6f);
                }

                // Now they drift in: sail into one.
                choosing = true;
                Shell picked = null;
                float speed = Mathf.Min(Tide, 10.5f);   // always time to cross to any of the three
                while (picked == null && z > BoatZ - 3f)
                {
                    z -= speed * Time.deltaTime;
                    Place(shells, ref z, false);
                    if (Mathf.Abs(z - BoatZ) < 2.2f)
                        foreach (Shell s in shells) if (Mathf.Abs(s.x - BoatX) < Pick) picked = s;
                    yield return null;
                }
                choosing = false;

                bool right = picked == holds;
                if (right)
                {
                    found++;
                    Vector3 at = new Vector3(picked.x, 0.6f, z);
                    SeaEventDirector.Burst(at);
                    AbilityFx.Flare(at, 5f, new Color(2.4f, 2f, 1.5f), 0.4f);
                    GameManager game = GameManager.Instance;
                    if (game != null && game.lightMeter != null) game.lightMeter.Add(0.06f);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectChain();
                    Say("<color=#FFE6D0>THE PEARL!</color>");
                    holds.holds = false;   // taken
                }
                else Say(picked == null ? "They drift away unopened" : "Empty...");
                // All three open, so it is plain where it was.
                for (float t = 0f; t < 0.9f; t += Time.deltaTime)
                {
                    foreach (Shell s in shells) s.open = Ease(t / 0.25f);
                    z -= speed * Time.deltaTime;
                    Place(shells, ref z, false);
                    yield return null;
                }
                foreach (Shell s in shells) d.Kill(s.prop);
            }
            Finish(d, found / (float)Rounds, found == Rounds, found == Rounds ? "<color=#FFD27A>NOTHING GETS PAST YOU</color>" : found + (found == 1 ? " pearl found" : " pearls found"));
        }

        // Until they are let go the shells keep their distance ahead of the boat.
        static void Place(List<Shell> shells, ref float z, bool hold = true)
        {
            if (hold) z = Mathf.Lerp(z, BoatZ + Ahead, 1f - Mathf.Exp(-3f * Time.deltaTime));
            foreach (Shell s in shells)
            {
                if (!s.prop.Alive) continue;
                s.prop.t.position = new Vector3(s.x, s.prop.t.position.y, z + s.dz);
                s.lid.localRotation = Quaternion.Euler(s.open * 68f, 0f, 0f);
                s.pearl.SetActive(s.holds && s.open > 0.12f);   // a shut shell must not give it away
            }
        }
    }

    // ------------------------------------------------------------------------ Silver Shoal
    public class SilverShoal : RoamingEvent
    {
        public override string Title { get { return "Silver Shoal"; } }
        public override string Hint { get { return "The fish shy away from your boat. Drive them into the moon nets"; } }
        public override Color Tint { get { return new Color(0.72f, 0.92f, 1f); } }
        public override Prize Prize { get { return Prize.Bright; } }
        public override string Progress(SeaEventDirector d) { return Mathf.Min(caught, Goal) + " / " + Goal + " fish netted"; }

        const int Fish = 28, Goal = 14, Nets = 5, PerNet = 7;
        const float Ahead = 12f, Half = 4.4f, Shy = 9f;
        static readonly Color Silver = new Color(1.3f, 1.8f, 2.4f), Glint = new Color(2.3f, 2.2f, 1.7f), Gold = new Color(1.4f, 0.8f, 0.12f), Post = new Color(0.3f, 0.5f, 1.2f);

        class Swimmer { public EventProps.Prop prop; public Vector2 home; public float phase; public bool netted; public Vector3 to; public float left; }
        class Net { public Vector3 at; public EventProps.Prop l, r, lTop, rTop; public bool done; }
        int caught;

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.45f);
            float x = Mathf.Clamp(BoatX + (BoatX > 0f ? -6f : 6f), -Reach, Reach), v = 0f, z = BoatZ + 40f;
            var shoal = new List<Swimmer>();
            for (int i = 0; i < Fish; i++)
            {
                EventProps.Prop p = d.Glow(new Vector3(x, 0.2f, z), i % 5 == 0 ? Glint : Silver, Rand(0.95f, 1.35f), 0f, Vector3.zero, 1.2f, 1f, PropShape.Fish);
                if (p == null) yield break;
                p.withTide = false;
                p.form = PropShape.Orb;   // turned here: they face the way they swim through the water
                float a = Rand(0f, 6.28f), r = Mathf.Sqrt(Rand(0.02f, 1f));
                shoal.Add(new Swimmer { prop = p, home = new Vector2(Mathf.Cos(a) * r * 3.6f, Mathf.Sin(a) * r * 2.6f), phase = Rand(0f, 6.28f) });
            }

            var nets = new List<Net>();
            float nextNet = Time.time + 0.5f, netX = x;
            float end = Time.time + 45f;
            while (Time.time < end)
            {
                float dt = Time.deltaTime;
                if (nets.Count < Nets && Time.time >= nextNet)
                {
                    nextNet = Time.time + 3.7f;
                    netX = Mathf.Clamp(netX + GameRandom.Encounter.Sign * Rand(5f, 11f), -Reach * 0.75f, Reach * 0.75f);
                    netX = ActivityDirector.OpenWater(netX, SeaEventDirector.SpawnZ, Half + 0.5f, 4f, -Reach * 0.8f, Reach * 0.8f);
                    nets.Add(Cast(d, netX));
                }

                // The shoal shies from the boat, wanders a little, and turns back at the edges of the lane.
                float dx = x - BoatX;
                float push = Mathf.Clamp(dx / 1.6f, -1f, 1f) * Mathf.Clamp01(1f - Mathf.Abs(dx) / Shy) * 13f;
                push += Mathf.Sin(Time.time * 0.7f) * 1.2f;
                if (Mathf.Abs(x) > Reach * 0.85f) push -= Mathf.Sign(x) * 9f;
                v = Mathf.Lerp(v, push, 1f - Mathf.Exp(-3f * dt));
                x = Mathf.Clamp(x + v * dt, -Reach, Reach);
                z = Mathf.Lerp(z, BoatZ + Ahead, 1f - Mathf.Exp(-1.6f * dt));

                bool left = false;
                foreach (Net n in nets)
                {
                    if (n.done) continue;
                    left = true;
                    n.at += Vector3.back * Tide * dt;
                    if (n.at.z > z) continue;
                    n.done = true;
                    Haul(d, n, shoal);
                }
                int free = Swim(d, shoal, x, z, v, dt);
                if ((nets.Count >= Nets && !left) || free == 0) break;
                yield return null;
            }
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { Swim(d, shoal, x, z += 9f * Time.deltaTime, v, Time.deltaTime); yield return null; }
            Finish(d, Mathf.Clamp01(caught / (float)Goal), caught >= Goal, caught >= Goal ? "<color=#FFD27A>THE NETS ARE FULL</color>" : caught + " fish netted");
        }

        static Net Cast(SeaEventDirector d, float x)
        {
            Net n = new Net { at = new Vector3(x, 0f, SeaEventDirector.SpawnZ) };
            n.l = d.Column(n.at + Vector3.left * Half, Post, 0.26f, 5f, 0f);
            n.r = d.Column(n.at + Vector3.right * Half, Post, 0.26f, 5f, 0f);
            n.lTop = d.Glow(n.at + new Vector3(-Half, 5.2f, 0f), Post, 1.3f, 0f, default(Vector3), 1f, 0.8f, PropShape.Lotus);
            n.rTop = d.Glow(n.at + new Vector3(Half, 5.2f, 0f), Post, 1.3f, 0f, default(Vector3), 1f, 0.8f, PropShape.Lotus);
            // The net itself: a line of small lights sagging between the posts.
            for (int i = 1; i < 8; i++)
            {
                float k = i / 8f;
                d.Glow(n.at + new Vector3(Mathf.Lerp(-Half, Half, k), 4.6f - 1.7f * Mathf.Sin(k * Mathf.PI), 0f), Post, 0.36f, 0f, default(Vector3), 1.2f, 0.6f, PropShape.Spark);
            }
            return n;
        }

        // The net passes the shoal: the fish between its posts are caught, as many as it holds.
        void Haul(SeaEventDirector d, Net n, List<Swimmer> shoal)
        {
            int got = 0;
            foreach (Swimmer s in shoal)
            {
                if (s.netted || !s.prop.Alive || got >= PerNet || Mathf.Abs(s.prop.t.position.x - n.at.x) > Half) continue;
                got++;
                s.netted = true;
                s.left = 0.7f;
                s.to = n.at + Vector3.up * 3f;
                d.Props.Recolor(s.prop, Gold, 1.4f, 0.8f);
            }
            caught += got;
            if (got == 0) return;
            foreach (EventProps.Prop p in new[] { n.l, n.r, n.lTop, n.rTop }) d.Props.Recolor(p, Gold, 1.4f, 0.6f);
            SeaEventDirector.Burst(n.at + Vector3.up * 2f);
            SeaEventDirector.Ripple(n.at, 5f, 2f, 1.2f);
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null) game.lightMeter.Add(0.006f * got);
            Say("+" + got + " fish");
        }

        static int Swim(SeaEventDirector d, List<Swimmer> shoal, float x, float z, float v, float dt)
        {
            int free = 0;
            foreach (Swimmer s in shoal)
            {
                if (!s.prop.Alive) continue;
                Transform t = s.prop.t;
                if (s.netted)
                {
                    s.left -= dt;
                    s.to += Vector3.back * Tide * dt;
                    t.position = Vector3.Lerp(t.position, s.to, 1f - Mathf.Exp(-6f * dt));
                    if (s.left <= 0f) d.Kill(s.prop);
                    continue;
                }
                free++;
                float w = Time.time * 1.7f + s.phase;
                Vector3 want = new Vector3(x + s.home.x + Mathf.Sin(w) * 0.6f, 0f, z + s.home.y + Mathf.Cos(w * 0.8f) * 0.7f);
                Vector3 p = Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-(4f + s.phase * 0.5f) * dt));   // some turn sooner than others
                float side = dt > 0f ? (p.x - t.position.x) / dt : 0f;
                // Now and then one leaps.
                float leap = Mathf.Max(0f, Mathf.Sin(w * 0.9f + s.phase * 3f) - 0.8f) * 5f;
                p.y = AbilitySystem.WaterHeight(p) + 0.12f + leap;
                t.position = p;
                t.rotation = Quaternion.LookRotation(new Vector3(side, leap > 0f ? Mathf.Cos(w * 0.9f + s.phase * 3f) * 5f : 0f, 9f));
            }
            return free;
        }
    }

    // ------------------------------------------------------------------------ Lost Calf
    public class LostCalf : RoamingEvent
    {
        public override string Title { get { return "Lost Calf"; } }
        public override string Hint { get { return "A whale calf swims beside you. Leave room for two on the way to its mother"; } }
        public override Color Tint { get { return new Color(0.6f, 0.85f, 1f); } }
        public override Prize Prize { get { return Prize.Fill; } }
        public override string Progress(SeaEventDirector d)
        {
            return bumps == 0 ? "the calf is safe" : bumps == 1 ? "the calf is hurt" : "the calf can't take another knock";
        }

        const float Length = 4.4f, Beside = 3.9f, Sail = 25f;
        const int Bearable = 3;
        int bumps;

        public override IEnumerator Run(SeaEventDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.humpback == null) yield break;
            Filler(0.8f);
            float side = BoatX > 0f ? -1f : 1f, x = BoatX + side * 14f, z = BoatZ + 16f, vx = 0f, vz = 0f, depth = -2.5f;
            EventProps.Prop calf = d.Creature(enc.humpback, Length, new Vector3(x, 0f, z), depth);
            if (calf == null) yield break;
            Cue(AudioManager.SeaCue.WhaleSong, new Vector3(x, 0f, z), 0.7f);
            // A little light follows it, so it isn't lost among the dolphins; it reddens as the calf is hurt.
            EventProps.Prop spark = d.Glow(calf.t.position, new Color(0.15f, 0.75f, 0.9f), 0.7f, 0f, Vector3.zero, 0.8f, 0.8f, PropShape.Star);
            if (spark != null) spark.withTide = false;

            float start = Time.time, sore = 1.5f, dive = 0f, nextBreath = Time.time + 3f;
            bool lost = false;
            while (Time.time - start < Sail)
            {
                float dt = Time.deltaTime;
                sore -= dt; dive -= dt;
                // It changes sides, under the boat, when there is no water left on this one.
                if (Mathf.Abs(BoatX + side * Beside) > Reach + 0.5f && dive <= 0f) { side = -side; dive = 1.1f; }
                x = Mathf.SmoothDamp(x, BoatX + side * Beside, ref vx, 0.28f, 60f, Mathf.Max(0.0001f, dt));
                z = Mathf.SmoothDamp(z, BoatZ + 1.6f + Mathf.Sin(Time.time * 0.8f) * 0.5f, ref vz, 0.5f, 40f, Mathf.Max(0.0001f, dt));
                float want = dive > 0f ? -2.2f : -0.28f + Mathf.Sin(Time.time * 1.6f) * 0.12f;
                depth = Mathf.MoveTowards(depth, want, 3.4f * dt);
                Pose(calf, x, z, depth, vx, Mathf.Sin(Time.time * 1.6f) * 5f);
                Follow(spark, calf);
                if (Time.time >= nextBreath)
                {
                    nextBreath = Time.time + Rand(3.5f, 5f);
                    Cue(AudioManager.SeaCue.Breath, calf.t.position, 0.5f);
                    AbilityFx.Motes(calf.t.position + Vector3.up * 0.5f, 7, new Color(0.7f, 1f, 1.3f), 0.4f, 2.2f, 0.25f);
                }
                if (sore <= 0f && dive <= 0f && Touches(calf.t.position))
                {
                    bumps++;
                    if (spark != null) d.Props.Recolor(spark, bumps == 1 ? new Color(1.2f, 0.6f, 0.1f) : new Color(1.4f, 0.12f, 0.08f), 0.8f, 0.8f);
                    sore = 1.8f;
                    dive = 0.6f;
                    SeaEventDirector.Ripple(calf.t.position, 4f, 2.4f, 1f);
                    if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, calf.t.position);
                    Cue(AudioManager.SeaCue.MediumSplash, calf.t.position, 0.9f);
                    if (bumps >= Bearable) { lost = true; break; }
                    Say("<color=#FFB0A0>THE CALF IS HURT</color>");
                }
                yield return null;
            }

            if (lost)
            {
                d.Kill(spark);
                for (float t = 0f; t < 1.5f; t += Time.deltaTime) { depth -= 3f * Time.deltaTime; Pose(calf, x, z -= 4f * Time.deltaTime, depth, vx, 25f); yield return null; }
                Finish(d, 0.15f, false, "The calf slips away");
                yield break;
            }

            // Home: the mother breaches ahead, and it swims off to her.
            float out_ = x > 0f ? 1f : -1f;
            Vector3 meet = new Vector3(out_ * 17f, 0f, BoatZ + 46f);
            BreachMotion leap = BreachMotion.Create(14f, 0.65f, 74f, out_ * 130f);
            EventProps.Prop mother = d.Creature(enc.humpback, 14f, meet + Vector3.down * 12f, 0f);
            if (mother != null) mother.afloat = false;
            Cue(AudioManager.SeaCue.WhaleSong, meet, 1.2f);
            float at = -leap.ApproachTime;
            bool rose = false, slammed = false;
            Finish(d, 1f - bumps * 0.25f, true, bumps == 0 ? "<color=#FFD27A>SAFE AND SOUND</color>" : "The calf is home");
            while (at < leap.Duration)
            {
                float dt = Time.deltaTime;
                at += dt;
                meet += Vector3.back * Tide * 0.35f * dt;
                if (mother != null && mother.Alive)
                {
                    Vector3 p; Quaternion q;
                    leap.Pose(at, meet, out_ > 0f ? -70f : 70f, out p, out q);
                    mother.t.SetPositionAndRotation(p, q);
                }
                if (!rose && at > 0.1f) { rose = true; Big(meet, 9f); }
                if (!slammed && at > leap.SlamTime) { slammed = true; Big(meet + new Vector3(-out_ * 3f, 0f, 0f), 15f); }
                x = Mathf.Lerp(x, meet.x, 1f - Mathf.Exp(-0.9f * dt));
                z = Mathf.MoveTowards(z, meet.z - 6f, 15f * dt);
                Pose(calf, x, z, -0.3f + Mathf.Sin(Time.time * 5f) * 0.35f, (meet.x - x) * 0.9f, Mathf.Cos(Time.time * 5f) * 16f);
                Follow(spark, calf);
                yield return null;
            }
        }

        static void Follow(EventProps.Prop spark, EventProps.Prop calf)
        {
            if (spark != null && spark.Alive && calf.Alive) spark.t.position = calf.t.position + Vector3.up * (2.3f + 0.15f * Mathf.Sin(Time.time * 3f));
        }

        static void Pose(EventProps.Prop calf, float x, float z, float depth, float vx, float pitch)
        {
            if (!calf.Alive) return;
            calf.lift = depth;
            calf.t.position = new Vector3(x, calf.t.position.y, z);
            calf.t.rotation = Quaternion.LookRotation(new Vector3(vx, 0f, Mathf.Max(8f, Tide))) * Quaternion.Euler(pitch, 0f, Mathf.Clamp(-vx * 2f, -25f, 25f));
        }

        static void Big(Vector3 at, float size)
        {
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, at);
            SeaEventDirector.Ripple(at, size, 3f, 2.4f);
            Cue(AudioManager.SeaCue.BigSplash, at, 0.9f);
        }

        // Anything solid the calf has run into.
        static bool Touches(Vector3 p)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.lightDamage <= 0f) continue;
                Vector3 off = o.transform.position - p; off.y = 0f;
                if (off.sqrMagnitude > 81f) continue;
                foreach (Collider c in o.Shapes)
                {
                    if (c == null || !c.enabled) continue;
                    Vector3 near = c.ClosestPoint(new Vector3(p.x, c.bounds.center.y, p.z)) - p;
                    near.y = 0f;
                    if (near.sqrMagnitude < 0.75f * 0.75f) return true;
                }
            }
            return false;
        }
    }

    // ------------------------------------------------------------------------ Star Geodes
    public class StarGeodes : RoamingEvent
    {
        public override string Title { get { return "Star Geodes"; } }
        public override string Hint { get { return "Only a dash breaks them. Each one you smash readies your dash again"; } }
        public override Color Tint { get { return new Color(1f, 0.85f, 0.5f); } }
        public override Prize Prize { get { return Prize.Recharge; } }
        public override string Progress(SeaEventDirector d) { return smashed + " / " + total + " smashed" + (missed > 0 ? "  (" + Mathf.Max(0, missed) + " missed)" : ""); }

        const float Window = 0.5f, SmashReach = 2.7f, Touch = 1.7f;   // seconds after a dash that still smash; metres
        int smashed, missed, total;
        float dashedAt = -9f;
        bool listening;

        class Geode { public EventProps.Prop prop, mark; public bool done; }

        void Dashed() { dashedAt = Time.time; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.35f);
            BoatController.OnDash += Dashed;
            listening = true;
            int[] rows = Tide >= 13f ? new[] { 1, 2, 3, 3 } : new[] { 1, 2, 3 };
            foreach (int n in rows) total += n;
            var geodes = new List<Geode>();
            int row = 0, inRow = 0;
            float x = BoatX, wait = 0.2f, lean = 1f;
            while (true)
            {
                wait -= Time.deltaTime;
                if (row < rows.Length && wait <= 0f)
                {
                    // In a row each is a dash's length to one side of the last; between rows there is time to recharge.
                    if (inRow == 0) lean = x > 0f ? -1f : 1f;
                    x += inRow == 0 ? Rand(-7f, 7f) : lean * Rand(3.5f, 5f);
                    x = Mathf.Clamp(x, -Reach * 0.85f, Reach * 0.85f);
                    geodes.Add(Spawn(d, x));
                    if (++inRow >= rows[row]) { row++; inRow = 0; wait = 4.1f; }
                    else wait = 0.85f;
                }

                bool any = row < rows.Length;
                Vector3 b = new Vector3(BoatX, 0f, BoatZ);
                foreach (Geode g in geodes)
                {
                    if (g.done) continue;
                    any = true;
                    if (!g.prop.Alive) { g.done = true; missed++; continue; }
                    Vector3 p = g.prop.t.position; p.y = 0f;
                    float dist = (p - b).magnitude;
                    if (dist < SmashReach && Time.time - dashedAt < Window) Smash(d, g, p);
                    else if (dist < Touch)
                    {
                        g.done = true; missed++;
                        d.StrikeAt(p, Touch + 0.5f, 0.1f);
                        AbilityFx.Sparks(p + Vector3.up, 14, new Color(1.6f, 1.1f, 0.4f), 6f);
                        d.Kill(g.prop); d.Kill(g.mark);
                    }
                    else if (p.z < BoatZ - 5f) { g.done = true; missed++; d.Kill(g.mark); }
                }
                if (!any) break;
                yield return null;
            }
            yield return SeaEventDirector.Wait(0.6f);
            bool won = smashed >= total - 1;   // one may get away
            Finish(d, smashed / (float)total, won, smashed == total ? "<color=#FFD27A>EVERY GEODE SMASHED</color>" : smashed + " / " + total + " geodes smashed");
        }

        static Geode Spawn(SeaEventDirector d, float x)
        {
            // Past the spawn row, so the water round it can be kept clear of rocks.
            Vector3 at = new Vector3(x, 0f, SeaEventDirector.SpawnZ + 22f);
            if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(at, 6f, 5f);
            GameObject go = ObstacleKit.Geode();
            if (go != null) go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Rand(0f, 360f), 0f));
            return new Geode
            {
                prop = d.Props.Adopt(go, -0.2f) ?? d.Glow(at, new Color(1.4f, 0.8f, 0.12f), 2f, 0f, default(Vector3), 0.7f, 0.8f, PropShape.Crystal),
                mark = d.Glow(at + Vector3.up * 4.1f, new Color(1.3f, 0.7f, 0.1f), 1.1f, 0f, default(Vector3), 0.8f, 0.6f, PropShape.Chevron),
            };
        }

        void Smash(SeaEventDirector d, Geode g, Vector3 p)
        {
            g.done = true;
            smashed++;
            BoatController boat = BoatController.Instance;
            if (boat != null) { boat.RefillDash(); boat.GrantInvulnerability(0.35f); }
            Color gold = new Color(2.6f, 1.8f, 0.6f);
            AbilityFx.Flare(p + Vector3.up, 6f, gold, 0.35f);
            AbilityFx.Sparks(p + Vector3.up * 0.8f, 40, gold, 11f, 0.5f, 0.3f);
            AbilityFx.Sparks(p + Vector3.up * 0.8f, 18, new Color(0.5f, 2f, 1.6f), 8f, 0.6f, 0.26f);
            SeaEventDirector.Burst(p + Vector3.up);
            SeaEventDirector.Ripple(p, 6f, 2.6f, 1f);
            Haptics.Play(Haptics.Kind.Heavy);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.18f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStrikeImpact(p);
            d.Kill(g.prop); d.Kill(g.mark);
            for (int i = 0; i < 2; i++) d.SpawnOrb(p + new Vector3(i == 0 ? -1.2f : 1.2f, 0f, 9f + i * 2.5f), 1.2f);
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (listening) { BoatController.OnDash -= Dashed; listening = false; }
            base.Cleanup(d);
        }
    }
}
