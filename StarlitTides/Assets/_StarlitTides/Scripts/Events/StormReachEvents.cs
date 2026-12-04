// Storm Reach's sea events.
//
//   LightningStrikes  the storm picks out the boat. A ring of light marks where
//                     each bolt will land (most aimed where you're heading); a
//                     second and a half later it strikes. A bolt that misses
//                     charges the plankton where it hit: an orb.
//   GiantSwells       four huge swells lift the whole sea. The boat slides on
//                     the slopes and the helm goes light (the same handling as a
//                     storm sea); a line of orbs rides each crest.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class LightningStrikes : SeaEvent
    {
        public override string Title { get { return "Lightning"; } }
        public override string Hint { get { return "The storm is aiming at you. Steer out of the rings"; } }
        public override Color Tint { get { return new Color(0.8f, 0.85f, 1f); } }

        const float Radius = 3.2f;
        static readonly Color Mark = new Color(1.4f, 1.6f, 2.4f), Bolt = new Color(2.2f, 2.4f, 3.2f);

        class Strike { public Vector3 at; public float when; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            var strikes = new List<Strike>();
            float start = Time.time, next = 0f;
            float lastX = SeaEventDirector.BoatX, velX = 0f;
            while (Time.time - start < 26f || strikes.Count > 0)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                velX = Mathf.Lerp(velX, (SeaEventDirector.BoatX - lastX) / dt, 0.1f);
                lastX = SeaEventDirector.BoatX;

                if (Time.time - start < 24f && Time.time >= next)
                {
                    next = Time.time + GameRandom.Encounter.Range(1.4f, 2.2f);
                    float warn = 1.5f * RunModifiers.TelegraphMul;
                    // Most bolts lead the boat; some fall anywhere.
                    float x = GameRandom.Encounter.Value < 0.6f ? SeaEventDirector.BoatX + velX * warn * 0.8f
                                                              : GameRandom.Encounter.Range(-SeaEventDirector.Lane, SeaEventDirector.Lane);
                    x = Mathf.Clamp(x, -SeaEventDirector.Lane, SeaEventDirector.Lane);
                    // Placed so it drifts in to the boat's row as it strikes.
                    Vector3 at = new Vector3(x, 0f, SeaEventDirector.BoatZ + SeaEventDirector.Tide * warn);
                    d.Ring(at, Radius, Mark, warn + 0.1f);
                    strikes.Add(new Strike { at = at, when = Time.time + warn });
                }

                for (int i = strikes.Count - 1; i >= 0; i--)
                {
                    Strike s = strikes[i];
                    s.at += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;
                    if (Time.time < s.when) continue;
                    strikes.RemoveAt(i);
                    Hit(d, s.at);
                }
                yield return null;
            }
            if (d.HitsThisEvent == 0) SeaEventDirector.Reward(0.1f, 500f, "The storm missed  <color=#FFD27A>+10% light</color>");
        }

        static void Hit(SeaEventDirector d, Vector3 at)
        {
            if (SkyController.Instance != null) SkyController.Instance.TriggerLightning(1f);
            d.Column(at, Bolt, 0.45f, 80f, 0.35f);
            SeaEventDirector.Burst(at);
            SeaEventDirector.Ripple(at, 6f, 3f, 1.5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.BigSplash, at, 0.8f);
            if (!d.StrikeAt(at, Radius, 0.12f)) d.SpawnOrb(at + Vector3.forward * 2f, 0.8f);
        }
    }

    public class GiantSwells : SeaEvent
    {
        public override bool HoldsEncounters { get { return false; } }   // the hunters keep coming
        public override string Title { get { return "Giant Swells"; } }
        public override string Hint { get { return "Huge swells lift the sea. Ride the crests for their orbs"; } }
        public override Color Tint { get { return new Color(0.6f, 0.8f, 1f); } }

        public override IEnumerator Run(SeaEventDirector d)
        {
            OceanController ocean = OceanController.Instance;
            if (ocean == null) yield break;
            for (int swell = 0; swell < 4; swell++)
            {
                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, new Vector3(0f, 0f, SeaEventDirector.BoatZ + 40f), 1f);
                yield return Ease(ocean, 1f, 3f);
                // A line of orbs rides the crest across the lane.
                float lean = GameRandom.Encounter.Range(-0.25f, 0.25f);
                for (int i = 0; i < 6; i++)
                {
                    float x = Mathf.Lerp(-SeaEventDirector.OrbLane * 0.85f, SeaEventDirector.OrbLane * 0.85f, i / 5f);
                    d.SpawnOrb(new Vector3(x, 0f, SeaEventDirector.SpawnZ + x * lean), 0.7f);
                }
                yield return SeaEventDirector.Wait(1.5f);
                yield return Ease(ocean, 0.15f, 2.5f);
            }
            yield return Ease(ocean, 0f, 2f);
            if (d.HitsThisEvent == 0) SeaEventDirector.Reward(0.1f, 500f, "Rode the swells  <color=#FFD27A>+10% light</color>");
        }

        static IEnumerator Ease(OceanController ocean, float to, float seconds)
        {
            float from = ocean.swell, t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / seconds;
                ocean.swell = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (OceanController.Instance != null) OceanController.Instance.swell = 0f;
        }
    }
}
