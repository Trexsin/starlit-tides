// Orca Strait's sea events.
//
//   Whirlpool    two whirlpools open in the lane, one after the other. Their
//                spiral of foam pulls the boat in (harder near the middle) and
//                swings it around; the churning core hurts. A ring of orbs
//                circles each one: worth a brave pass along the rim.
//   IceFloeMaze  rows of flat ice floes drift down the strait, each row with
//                one channel through it that wanders from row to row. Orbs
//                mark some of the channels.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class Whirlpool : SeaEvent
    {
        public override string Title { get { return "Whirlpool"; } }
        public override Prize Prize { get { return Prize.Calm; } }
        public override string Hint { get { return "Fight the pull! Stay off the middle"; } }
        public override bool Danger { get { return true; } }
        public override Color Tint { get { return new Color(0.55f, 0.85f, 1f); } }

        const float PullRadius = 18f, CoreRadius = 2.2f, OrbRing = 7f, Lead = 24f;
        static readonly Color Foam = new Color(0.9f, 1.4f, 1.9f), FoamDeep = new Color(0.25f, 0.7f, 1.4f);

        class Pool
        {
            public Vector3 centre;
            public float spin, born;
            public readonly List<EventProps.Prop> foam = new List<EventProps.Prop>();
            public readonly List<Vector2> foamOrbit = new List<Vector2>();   // radius, phase
            public readonly List<Orb> orbs = new List<Orb>();
            public readonly List<float> orbPhase = new List<float>();
        }

        public override IEnumerator Run(SeaEventDirector d)
        {
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null) difficulty.FillerScale = 0.5f;
            var pools = new List<Pool>();
            float start = Time.time, side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            int made = 0;
            float x = 0f, lead = -1f;   // metres until the next one opens (its water is kept clear from before it comes into view)
            while (Time.time - start < 36f)
            {
                if (made < 2 && lead < 0f && Time.time - start >= made * 12f)
                {
                    x = side * GameRandom.Encounter.Range(SeaEventDirector.Lane * 0.1f, SeaEventDirector.Lane * 0.45f);
                    lead = Lead;
                    if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(x, 0f, SeaEventDirector.SpawnZ + Lead), OrbRing + 1.5f, OrbRing + 1.5f);
                }
                else if (lead >= 0f)
                {
                    lead -= DifficultyManager.MetresThisFrame;
                    if (lead < 0f)
                    {
                        pools.Add(Open(d, x, made == 0 ? 1f : -1f));
                        side = -side;
                        made++;
                    }
                }
                bool any = false;
                foreach (Pool p in pools)
                {
                    p.centre += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;
                    if (p.centre.z < SeaEventDirector.BoatZ - 30f) { foreach (var f in p.foam) d.Kill(f); continue; }
                    any = true;
                    Turn(p);
                    Pull(d, p);
                }
                if (made >= 2 && !any) break;
                yield return null;
            }
            d.PaySurvived(0.15f, 1000f);
        }

        Pool Open(SeaEventDirector d, float x, float spin)
        {
            var p = new Pool { centre = new Vector3(x, 0f, SeaEventDirector.SpawnZ), spin = spin, born = Time.time };
            // Three spiral arms of foam.
            for (int arm = 0; arm < 3; arm++)
                for (int i = 0; i < 12; i++)
                {
                    float r = 1.5f + i * 1.15f;
                    EventProps.Prop f = d.Glow(p.centre, i < 4 ? Foam : FoamDeep, Mathf.Lerp(0.8f, 0.45f, i / 11f), 0f, Vector3.zero, 1.2f, 0.8f, PropShape.Puff);
                    if (f == null) continue;
                    f.withTide = false;
                    p.foam.Add(f);
                    p.foamOrbit.Add(new Vector2(r, arm * 2.094f + r * 0.45f));
                }
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Orb o = d.SpawnOrb(p.centre + new Vector3(Mathf.Cos(a) * OrbRing, 0f, Mathf.Sin(a) * OrbRing), 1.2f);
                if (o != null) { p.orbs.Add(o); p.orbPhase.Add(a); }
            }
            SeaEventDirector.Ripple(p.centre, 10f, 2.5f, 2.5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, p.centre, 0.7f);
            return p;
        }

        // Faster near the middle, like real water.
        static float AngularSpeed(float r) { return 2.6f / (0.35f + r / 5f); }

        static void Turn(Pool p)
        {
            float t = Time.time - p.born;
            for (int i = 0; i < p.foam.Count; i++)
            {
                if (!p.foam[i].Alive) continue;
                Vector2 o = p.foamOrbit[i];
                float a = o.y + p.spin * AngularSpeed(o.x) * t;
                p.foam[i].t.position = p.centre + new Vector3(Mathf.Cos(a) * o.x, 0.1f, Mathf.Sin(a) * o.x);
            }
            for (int i = 0; i < p.orbs.Count; i++)
            {
                Orb orb = p.orbs[i];
                if (orb == null || !orb.gameObject.activeInHierarchy) continue;
                float a = p.orbPhase[i] + p.spin * AngularSpeed(OrbRing) * t;
                Vector3 at = p.centre + new Vector3(Mathf.Cos(a) * OrbRing, 0f, Mathf.Sin(a) * OrbRing);
                orb.transform.position = new Vector3(at.x, orb.transform.position.y, at.z);
            }
            if (Random.value < 0.25f) SeaEventDirector.Ripple(p.centre, 3f, 2.2f, 0.8f);
        }

        void Pull(SeaEventDirector d, Pool p)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 off = p.centre - boat.transform.position; off.y = 0f;
            float dist = off.magnitude;
            if (dist > PullRadius || dist < 0.01f) return;
            float k = 1f - dist / PullRadius;
            Vector3 inward = off / dist;
            Vector3 around = Vector3.Cross(Vector3.up, inward) * p.spin;
            // A steady pull (the push fades, so this settles at about pull/2 m/s).
            boat.Push((inward * 11f * k + around * 6f * k) * Time.deltaTime);
            if (dist < CoreRadius && d.StrikeAt(p.centre, CoreRadius, 0.12f)) boat.Push(-inward * 10f);
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
        }
    }

    public class IceFloeMaze : SeaEvent
    {
        public override string Title { get { return "Ice Floe Maze"; } }
        public override Prize Prize { get { return Prize.Fill; } }
        public override string Hint { get { return "Follow the open water!"; } }
        public override Color Tint { get { return new Color(0.75f, 0.92f, 1f); } }

        public override IEnumerator Run(SeaEventDirector d)
        {
            GameObject floe = d.FloeTemplate();
            if (floe == null) yield break;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null) difficulty.FillerScale = 0.25f;

            const int rows = 12;
            const float rowSpacing = 15f, floeWidth = 5.2f, channel = 8.5f;
            float lane = SeaEventDirector.Lane;
            float gap = GameRandom.Encounter.Range(-lane * 0.4f, lane * 0.4f);
            float metres = rowSpacing;
            int row = 0;
            while (row < rows)
            {
                metres += DifficultyManager.MetresThisFrame;
                if (metres >= rowSpacing)
                {
                    metres = 0f;
                    float from = row > 0 ? Mathf.Max(-lane * 0.7f, gap - 7f) : -lane * 0.7f, to = row > 0 ? Mathf.Min(lane * 0.7f, gap + 7f) : lane * 0.7f;
                    if (row > 0) gap += GameRandom.Encounter.Range(-7f, 7f);
                    gap = OrbPlacement.OpenGapNear(gap, SeaEventDirector.SpawnZ, 5f, from, to, true);
                    float jitter = GameRandom.Encounter.Range(0f, floeWidth);
                    for (float x = -lane - 2f - jitter; x <= lane + 2f; x += floeWidth)
                    {
                        if (Mathf.Abs(x - gap) < channel * 0.5f + floeWidth * 0.5f - 0.6f) continue;
                        Vector3 p = new Vector3(x, 0f, SeaEventDirector.SpawnZ + GameRandom.Encounter.Range(-1.2f, 1.2f));
                        if (ObstacleCourse.Active && ObstacleCourse.Instance.InOpening(p, floeWidth * 0.5f)) continue;   // a formation's opening stays open
                        PoolManager.Spawn(floe, p, Quaternion.Euler(0f, GameRandom.Encounter.Range(-12f, 12f), 0f));
                    }
                    if (row % 2 == 1) d.SpawnOrb(new Vector3(gap, 0f, SeaEventDirector.SpawnZ), 1.2f);
                    row++;
                }
                yield return null;
            }
            // Until the last row has drifted past the boat.
            yield return SeaEventDirector.Wait((SeaEventDirector.SpawnZ - SeaEventDirector.BoatZ + 6f) / SeaEventDirector.Tide);
            d.PaySurvived(0.16f, 1100f);
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
        }
    }
}
