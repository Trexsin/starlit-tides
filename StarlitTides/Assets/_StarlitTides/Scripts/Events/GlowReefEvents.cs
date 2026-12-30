// Glow Reef's sea events.
//
//   CoralSpawning  the reef spawns: glowing motes rise all over the sea, and
//                  clusters of hidden orbs drift down the lane. When a cluster
//                  nears, a spawning plume bursts up through it and reveals its
//                  orbs (worth extra points). The boat's own light also reveals
//                  any hidden orb within a few metres.
//   JellySwarm     three bands of moon jellies drift across the lane on the
//                  current, each with one gap to slip through (an orb marks it).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class CoralSpawning : SeaEvent
    {
        public override bool HoldsEncounters { get { return false; } }   // the hunters keep coming
        public override string Title { get { return "Coral Spawning"; } }
        public override Prize Prize { get { return Prize.Bright; } }
        public override int Gather { get { return 14; } }
        public override string Hint { get { return "Look for orbs in the glow!"; } }
        public override Color Tint { get { return new Color(1f, 0.62f, 0.86f); } }

        static readonly Color Spawn1 = new Color(2.2f, 0.9f, 1.8f), Spawn2 = new Color(1.6f, 1.9f, 2.2f);

        class Cluster { public List<Orb> orbs = new List<Orb>(); public float plumeAhead; public bool burst; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            var clusters = new List<Cluster>();
            float start = Time.time, nextCluster = 0f, nextMote = 0f;
            while (Time.time - start < 26f)
            {
                float t = Time.time - start;
                if (t < 20f && Time.time >= nextCluster)
                {
                    nextCluster = Time.time + GameRandom.Encounter.Range(3f, 4f);
                    clusters.Add(SpawnCluster(d));
                }

                // The sea is full of rising spawn.
                if (t < 22f && Time.time >= nextMote)
                {
                    nextMote = Time.time + 0.06f;
                    Vector3 p = new Vector3(GameRandom.Encounter.Range(-SeaEventDirector.Lane - 6f, SeaEventDirector.Lane + 6f), 0.1f,
                                            SeaEventDirector.BoatZ + GameRandom.Encounter.Range(12f, 95f));
                    d.Glow(p, GameRandom.Encounter.Value < 0.6f ? Spawn1 : Spawn2, GameRandom.Encounter.Range(0.3f, 0.5f), GameRandom.Encounter.Range(2f, 3.5f),
                           new Vector3(0f, GameRandom.Encounter.Range(0.8f, 1.6f), 0f), 1.6f, 0.4f, PropShape.Spark);
                }

                foreach (Cluster c in clusters)
                {
                    if (c.burst || c.orbs.Count == 0 || c.orbs[0] == null) continue;
                    Vector3 centre = c.orbs[c.orbs.Count / 2].transform.position;
                    if (centre.z - SeaEventDirector.BoatZ > c.plumeAhead) continue;
                    c.burst = true;
                    Plume(d, centre, c.orbs);
                }
                RevealNearBoat();
                yield return null;
            }
            d.PayCaught(0.12f, 900f);
        }

        Cluster SpawnCluster(SeaEventDirector d)
        {
            var c = new Cluster { plumeAhead = GameRandom.Encounter.Range(40f, 62f) };
            int count = GameRandom.Encounter.Range(4, 7);
            float x = GameRandom.Encounter.Range(-SeaEventDirector.OrbLane * 0.8f, SeaEventDirector.OrbLane * 0.8f);
            float dir = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            for (int i = 0; i < count; i++)
            {
                // A short diagonal trail: one sweep of the tiller collects it.
                Vector3 p = new Vector3(x + dir * i * 1.6f, 0f, SeaEventDirector.SpawnZ + i * 3f);
                Orb orb = d.SpawnOrb(p, 1.1f, true);
                if (orb != null) c.orbs.Add(orb);
            }
            return c;
        }

        void Plume(SeaEventDirector d, Vector3 centre, List<Orb> orbs)
        {
            SeaEventDirector.Ripple(centre, 7f, 2.8f, 2.2f);
            SeaEventDirector.Burst(centre);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = centre + new Vector3(GameRandom.Encounter.Range(-3f, 3f), 0.2f, GameRandom.Encounter.Range(-5f, 5f));
                d.Glow(p, i % 2 == 0 ? Spawn1 : Spawn2, GameRandom.Encounter.Range(0.3f, 0.5f), GameRandom.Encounter.Range(1.6f, 2.6f),
                       new Vector3(0f, GameRandom.Encounter.Range(2.5f, 4.5f), 0f), 1.8f, 0.4f, PropShape.Spark);
            }
            foreach (Orb o in orbs) Reveal(o);
        }

        static void Reveal(Orb o)
        {
            if (o == null || !o.isHidden || !o.gameObject.activeInHierarchy) return;
            o.SetHidden(false);
            SeaEventDirector.Burst(o.transform.position);
        }

        // The boat's own light finds hidden orbs right beside it.
        static void RevealNearBoat()
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 b = boat.transform.position;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb o = thing as Orb;
                if (o == null || !o.isHidden) continue;
                Vector3 dlt = o.transform.position - b; dlt.y = 0f;
                if (dlt.sqrMagnitude < 4.5f * 4.5f) Reveal(o);
            }
        }
    }

    public class JellySwarm : SeaEvent
    {
        public override string Title { get { return "Jelly Swarm"; } }
        public override Prize Prize { get { return Prize.Recharge; } }
        public override string Hint { get { return "Find the gaps!"; } }
        public override bool Danger { get { return true; } }
        public override Color Tint { get { return new Color(0.75f, 0.7f, 1f); } }

        public override IEnumerator Run(SeaEventDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.moonJelly == null) yield break;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null) difficulty.FillerScale = 0.5f;   // the swarm is the hazard
            var swarm = new List<Jellyfish>();
            float gapX = GameRandom.Encounter.Range(-SeaEventDirector.Lane * 0.5f, SeaEventDirector.Lane * 0.5f);
            for (int band = 0; band < 3; band++)
            {
                // Each band rides its own current; its gap is a reachable step from the last.
                float drift = (GameRandom.Encounter.Value < 0.5f ? -1f : 1f) * GameRandom.Encounter.Range(0.8f, 1.4f);
                float travel = (SeaEventDirector.SpawnZ - SeaEventDirector.BoatZ) / SeaEventDirector.Tide;
                float upstream = -drift * travel;
                if (band > 0) gapX = Mathf.Clamp(gapX + GameRandom.Encounter.Range(-10f, 10f), -SeaEventDirector.Lane * 0.6f, SeaEventDirector.Lane * 0.6f);
                // (where the boat will meet it; with the throttle or the brake on, the row has slid less or more by then)
                gapX = OrbPlacement.OpenGap(gapX, SeaEventDirector.SpawnZ + 3.5f, 6.5f, 6f, SeaEventDirector.Lane * 0.6f, Mathf.Abs(upstream) * 0.3f);
                float gap = gapX + upstream;
                float minX = -SeaEventDirector.Lane - 3f + Mathf.Min(0f, upstream), maxX = SeaEventDirector.Lane + 3f + Mathf.Max(0f, upstream);
                for (float x = minX; x <= maxX; x += 2.7f)
                {
                    float at = x + GameRandom.Encounter.Range(-0.6f, 0.6f);
                    if (Mathf.Abs(at - gap) < 3.4f) continue;
                    Vector3 p = new Vector3(at, 0f, SeaEventDirector.SpawnZ + GameRandom.Encounter.Range(0f, 7f));
                    Jellyfish j = SeaEventDirector.Spawn<Jellyfish>(enc.moonJelly, p);
                    if (j == null) continue;
                    j.BeginDrift(new Vector3(drift, 0f, 0f));
                    if (GameRandom.Encounter.Value < 0.35f) j.BeginSting();
                    swarm.Add(j);
                }
                // An orb in the gap: the way through pays.
                // (it waits where the gap will be when it arrives, and moves if the boat's speed changes that)
                Orb orb = d.SpawnOrb(new Vector3(gapX, 0f, SeaEventDirector.SpawnZ + 3f), 1.5f);
                if (orb != null) d.StartCoroutine(KeepInGap(orb, gap, gapX, drift));
                yield return SeaEventDirector.Wait(7f);
            }
            float end = Time.time + 14f;
            while (Time.time < end)
            {
                bool any = false;
                foreach (Jellyfish j in swarm) if (j != null && j.gameObject.activeInHierarchy) { any = true; break; }
                if (!any) break;
                yield return null;
            }
            d.PaySurvived(0.14f, 1000f);
        }

        // The jellies ride the current and the orb doesn't, so how far the gap slides before it arrives depends on
        // the boat's speed: speeding up or slowing down after a band is out would leave its orb among the jellies.
        // This keeps the orb where the gap will be when it reaches the boat. It moves by steps, so a nudge clear of
        // a rock (OrbPlacement) or a magnet's pull still counts, and gently, so a dash's short surge doesn't jerk it.
        static IEnumerator KeepInGap(Orb orb, float gap, float at, float drift)
        {
            const float Slide = 3f;   // m/s
            float spawned = orb.SpawnTime;
            while (true)
            {
                yield return null;
                if (orb == null || !orb.isActiveAndEnabled || orb.SpawnTime != spawned) yield break;   // caught or gone (and perhaps out again as another orb)
                gap += drift * Time.deltaTime;
                Vector3 p = orb.transform.position;
                float ahead = p.z - SeaEventDirector.BoatZ;
                if (ahead < 1f) yield break;
                float want = Mathf.Clamp(gap + drift * ahead / SeaEventDirector.Tide, -SeaEventDirector.OrbLane, SeaEventDirector.OrbLane);
                float next = Mathf.MoveTowards(at, want, Slide * Time.deltaTime);
                p.x += next - at;
                at = next;
                orb.transform.position = p;
            }
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
        }
    }
}
