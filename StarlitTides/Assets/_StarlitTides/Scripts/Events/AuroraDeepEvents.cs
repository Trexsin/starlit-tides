// Aurora Deep's sea events.
//
//   MeteorShower  stars fall into the sea. A golden ring marks each landing spot
//                 about a second ahead, a star hangs above it and drops in the last
//                 moments, and sailing into a ring sets it off early. Now and then a
//                 whole row falls, sweeping across the lane, all but a gap.
//                 What a star leaves behind is stardust, if you dare to go and get it.
//   NewMoon       the moon sets and the sky goes dark. Only your lantern and
//                 the plankton light the sea, and every orb gives double light.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class MeteorShower : SeaEvent
    {
        public override string Title { get { return "Meteor Shower"; } }
        public override Prize Prize { get { return Prize.Starburst; } }
        public override string Hint { get { return "Stars are falling. Dodge the rings, then grab the stardust"; } }
        public override Color Tint { get { return new Color(1f, 0.85f, 0.5f); } }

        const float Radius = 2.7f;
        static readonly Color Mark = new Color(2.4f, 1.7f, 0.5f);

        public override IEnumerator Run(SeaEventDirector d)
        {
            float start = Time.time, next = 0.5f;
            float lastX = SeaEventDirector.BoatX, velX = 0f;
            int beat = 0;
            System.Func<bool> live = () => d.Current == this;
            while (Time.time - start < 24f)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                velX = Mathf.Lerp(velX, (SeaEventDirector.BoatX - lastX) / dt, 0.1f);
                lastX = SeaEventDirector.BoatX;
                if (Time.time - start >= next)
                {
                    beat++;
                    AttackDirector a = AttackDirector.Instance;
                    float warn = Mathf.Max(0.8f, 0.85f + (a != null ? a.TelegraphTime : 0.6f) * 0.9f);
                    if (beat % 4 == 0)
                    {
                        // A sweep: a row falls from one side to the other, all but a gap.
                        float gap = Mathf.Clamp(SeaEventDirector.AimX(warn) + GameRandom.Encounter.Range(-6f, 6f), -SeaEventDirector.Lane + 3.5f, SeaEventDirector.Lane - 3.5f);
                        SeaEventDirector.StarRow(d.Props, gap, 7f, Radius, Mark, warn + 0.2f, 0.07f, GameRandom.Encounter.Value < 0.5f ? 1f : -1f, 0.12f, live);
                        d.SpawnOrb(new Vector3(gap, 0f, SeaEventDirector.BoatZ + SeaEventDirector.Tide * (warn + 0.4f) + 4f), 1.5f);
                        next = Time.time + 2.4f;
                    }
                    else
                    {
                        // Where you are heading, then (every other beat) where you would dodge to, and a flanking pair.
                        float x = SeaEventDirector.AimX(warn, beat % 2 == 0 ? AttackDirector.AimMode.Read : AttackDirector.AimMode.Lead);
                        Fall(d, x, warn, live);
                        if (beat % 3 == 0)
                        {
                            float side = x > 0f ? -1f : 1f;
                            Fall(d, x + side * 5.4f, warn + 0.18f, live);
                        }
                        next = Time.time + GameRandom.Encounter.Range(0.75f, 1.15f);
                    }
                }
                yield return null;
            }
            yield return SeaEventDirector.Wait(1.6f);
            d.PaySurvived(0.17f, 1200f, "Not a scratch");
        }

        // One star onto a ring; the stardust it leaves is a little way on, if you dare to go and get it.
        static void Fall(SeaEventDirector d, float x, float warn, System.Func<bool> live)
        {
            x = Mathf.Clamp(x, -SeaEventDirector.Lane, SeaEventDirector.Lane);
            d.StartCoroutine(SeaEventDirector.Slam(d.Props, x, Radius, Mark, warn, 0.12f, live, 28f));
            d.StartCoroutine(Dust(d, x, warn));
        }

        static IEnumerator Dust(SeaEventDirector d, float x, float warn)
        {
            yield return SeaEventDirector.Wait(warn + 0.35f);
            if (d.Current == null) yield break;
            d.SpawnOrb(new Vector3(x + (x > 0f ? -1.2f : 1.2f), 0f, SeaEventDirector.BoatZ + 11f), 1.2f);
        }
    }

    public class NewMoon : SeaEvent
    {
        public override bool HoldsEncounters { get { return false; } }   // the hunters keep coming
        public override string Title { get { return "New Moon"; } }
        public override Prize Prize { get { return Prize.Card; } }
        public override int Gather { get { return 14; } }
        public override string Hint { get { return "Only your lantern lights the sea. Every orb gives double light"; } }
        public override Color Tint { get { return new Color(0.7f, 0.7f, 1f); } }

        bool listening;

        public override IEnumerator Run(SeaEventDirector d)
        {
            SkyController sky = SkyController.Instance;
            Orb.OnCollected += Double;
            listening = true;
            float start = Time.time, fall = 3f, hold = 21f, rise = 3f;
            while (Time.time - start < fall + hold + rise)
            {
                float t = Time.time - start;
                float dark = t < fall ? t / fall : t < fall + hold ? 1f : 1f - (t - fall - hold) / rise;
                dark = Mathf.SmoothStep(0f, 1f, dark);
                if (sky != null) sky.eventDim = dark;
                LightVision.EventDarkness = dark * 0.35f;
                yield return null;
            }
            d.PayCaught(0.15f, 1200f);
        }

        static void Double(Orb orb)
        {
            if (orb == null) return;
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null) game.lightMeter.Add(orb.lightValue);
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (listening) { Orb.OnCollected -= Double; listening = false; }
            if (SkyController.Instance != null) SkyController.Instance.eventDim = 0f;
            LightVision.EventDarkness = 0f;
        }
    }
}
