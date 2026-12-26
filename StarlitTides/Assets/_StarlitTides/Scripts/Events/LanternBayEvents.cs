// Lantern Bay's sea events.
//
//   LanternFestival  the village sets its sky lanterns free; they rise and drift
//                    over the lane, and now and then one drops a spark of light
//                    onto the water (an orb). A gift: Lantern Bay teaches.
//   FogRollIn        a sea fog rolls in from the bay. Rocks and logs only show
//                    late, so each one lights a ring on the water as it nears.
//                    A trail of orbs leads the way through.
//                    Coming through without a hit pays light.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class LanternFestival : SeaEvent
    {
        public override bool HoldsEncounters { get { return false; } }   // the hunters keep coming
        public override string Title { get { return "Lantern Festival"; } }
        public override Prize Prize { get { return Prize.Starburst; } }
        public override int Gather { get { return 12; } }
        public override string Hint { get { return "The village sets its lanterns free. Catch the light they drop"; } }
        public override Color Tint { get { return new Color(1f, 0.78f, 0.45f); } }

        class Lantern { public EventProps.Prop prop; public float dropZ, phase; public bool drops; }
        const int MaxDrops = 10;

        public override IEnumerator Run(SeaEventDirector d)
        {
            var lanterns = new List<Lantern>();
            int dropped = 0;   // a few lanterns drop an orb, not most of them
            float launchUntil = Time.time + 16f, nextLaunch = 0f;
            float end = Time.time + 30f;
            Color warm = new Color(1.6f, 0.6f, 0.12f);
            while (Time.time < end)
            {
                if (Time.time < launchUntil && Time.time >= nextLaunch)
                {
                    nextLaunch = Time.time + GameRandom.Encounter.Range(0.35f, 0.6f);
                    // They rise from the water ahead and drift with the sea (and a breeze).
                    Vector3 p = new Vector3(GameRandom.Encounter.Range(-SeaEventDirector.Lane - 4f, SeaEventDirector.Lane + 4f), GameRandom.Encounter.Range(1.5f, 3f),
                                            GameRandom.Encounter.Range(55f, 100f));
                    Vector3 v = new Vector3(GameRandom.Encounter.Range(-0.4f, 0.4f), GameRandom.Encounter.Range(0.5f, 1.1f), 0f);
                    EventProps.Prop prop = d.Glow(p, warm, GameRandom.Encounter.Range(1.3f, 1.8f), 0f, v, 1.2f, 0.5f, PropShape.Lantern);
                    if (prop != null)
                    {
                        bool drops = dropped < MaxDrops && GameRandom.Encounter.Value < 0.4f;
                        if (drops) dropped++;
                        lanterns.Add(new Lantern { prop = prop, phase = GameRandom.Encounter.Range(0f, 6.28f), dropZ = SeaEventDirector.BoatZ + GameRandom.Encounter.Range(35f, 80f), drops = drops });
                    }
                }

                bool any = false;
                foreach (Lantern l in lanterns)
                {
                    if (!l.prop.Alive) continue;
                    Transform t = l.prop.t;
                    if (t.position.y > 32f) { d.Kill(l.prop); continue; }
                    any = true;
                    // A gentle sway, like a paper lantern in the air.
                    t.position += new Vector3(Mathf.Sin(Time.time * 1.3f + l.phase) * 0.3f * Time.deltaTime, 0f, 0f);
                    if (l.drops && t.position.z < l.dropZ)
                    {
                        l.drops = false;
                        Vector3 at = new Vector3(t.position.x, 0f, t.position.z);
                        d.SpawnOrb(at, 1f);
                        SeaEventDirector.Burst(t.position);
                        SeaEventDirector.Ripple(at, 2.5f, 1.8f, 1.2f);
                    }
                }
                if (!any && Time.time > launchUntil) break;
                yield return null;
            }
            d.PayCaught(0.12f, 800f);
        }
    }

    public class FogRollIn : SeaEvent
    {
        public override string Title { get { return "Sea Fog"; } }
        public override Prize Prize { get { return Prize.Ward; } }
        public override string Hint { get { return "Fog rolls in from the bay. Follow the lights, watch for the rocks' rings"; } }
        public override Color Tint { get { return new Color(0.75f, 0.85f, 1f); } }

        readonly HashSet<Obstacle> marked = new HashSet<Obstacle>();

        public override IEnumerator Run(SeaEventDirector d)
        {
            SkyController sky = SkyController.Instance;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null) difficulty.FillerScale = 1.25f;   // a few more rocks in the murk
            float nextLight = Time.time + 2.5f, lightX = SeaEventDirector.BoatX;
            float start = Time.time, rollIn = 5f, hold = 18f, rollOut = 5f;
            while (Time.time - start < rollIn + hold + rollOut)
            {
                float t = Time.time - start;
                float fog = t < rollIn ? t / rollIn : t < rollIn + hold ? 1f : 1f - (t - rollIn - hold) / rollOut;
                if (sky != null) sky.eventFog = Mathf.SmoothStep(0f, 1f, fog);
                MarkHazards();
                // A trail of lights leads through the murk, each a step to one side of the last.
                if (Time.time >= nextLight && t < rollIn + hold)
                {
                    nextLight = Time.time + 1.6f;
                    lightX = Mathf.Clamp(lightX + GameRandom.Encounter.Range(-9f, 9f), -SeaEventDirector.OrbLane * 0.8f, SeaEventDirector.OrbLane * 0.8f);
                    d.SpawnOrb(new Vector3(lightX, 0f, SeaEventDirector.BoatZ + 46f), 1.2f);
                }
                yield return null;
            }
            d.PaySurvived(0.15f, 800f, "Through the fog");
        }

        // A ring lights up under each hazard as it comes out of the fog.
        void MarkHazards()
        {
            float boatZ = SeaEventDirector.BoatZ;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || marked.Contains(o)) continue;
                float ahead = o.transform.position.z - boatZ;
                if (ahead < 20f || ahead > 48f) continue;
                marked.Add(o);
                SeaEventDirector.Ripple(o.transform.position, o.radius + 1.6f, 2.2f, 1.6f);
            }
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (SkyController.Instance != null) SkyController.Instance.eventFog = 0f;
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
            marked.Clear();
        }
    }
}
