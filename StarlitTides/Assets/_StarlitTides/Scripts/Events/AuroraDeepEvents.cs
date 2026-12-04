// Aurora Deep's sea events.
//
//   MeteorShower  stars fall into the sea. A golden ring marks each landing
//                 spot two seconds ahead (half of them where you're heading);
//                 the star streaks down and bursts. What it leaves behind is
//                 stardust: two rich orbs, if you dare to go and get them.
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
        public override string Hint { get { return "Stars are falling. Dodge the rings, then grab the stardust"; } }
        public override Color Tint { get { return new Color(1f, 0.85f, 0.5f); } }

        const float Radius = 3f, Flight = 0.8f;
        static readonly Color Mark = new Color(2.4f, 1.7f, 0.5f), Trail = new Color(1f, 0.85f, 0.5f);

        class Meteor { public Vector3 at; public float when; public bool launched; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            PowerUpManager power = PowerUpManager.Instance;
            var meteors = new List<Meteor>();
            float start = Time.time, next = 0f;
            float lastX = SeaEventDirector.BoatX, velX = 0f;
            while (Time.time - start < 26f || meteors.Count > 0)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                velX = Mathf.Lerp(velX, (SeaEventDirector.BoatX - lastX) / dt, 0.1f);
                lastX = SeaEventDirector.BoatX;

                if (Time.time - start < 24f && Time.time >= next)
                {
                    next = Time.time + GameRandom.Encounter.Range(1.1f, 1.7f);
                    float warn = 2f * RunModifiers.TelegraphMul;
                    float x = GameRandom.Encounter.Value < 0.5f ? SeaEventDirector.BoatX + velX * warn * 0.7f
                                                              : GameRandom.Encounter.Range(-SeaEventDirector.Lane, SeaEventDirector.Lane);
                    x = Mathf.Clamp(x, -SeaEventDirector.Lane, SeaEventDirector.Lane);
                    Vector3 at = new Vector3(x, 0f, SeaEventDirector.BoatZ + SeaEventDirector.Tide * warn + GameRandom.Encounter.Range(0f, 12f));
                    d.Ring(at, Radius, Mark, warn + 0.1f);
                    meteors.Add(new Meteor { at = at, when = Time.time + warn });
                }

                for (int i = meteors.Count - 1; i >= 0; i--)
                {
                    Meteor m = meteors[i];
                    m.at += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;
                    if (!m.launched && Time.time >= m.when - Flight)
                    {
                        m.launched = true;
                        Launch(power, m.at + Vector3.back * SeaEventDirector.Tide * Flight);
                    }
                    if (Time.time < m.when) continue;
                    meteors.RemoveAt(i);
                    Impact(d, m.at);
                }
                yield return null;
            }
            if (d.HitsThisEvent == 0) SeaEventDirector.Reward(0.1f, 600f, "Not a scratch  <color=#FFD27A>+10% light</color>");
        }

        // The game's own shooting star, aimed at the sea instead of the horizon.
        static void Launch(PowerUpManager power, Vector3 landing)
        {
            if (power == null || power.shootingStarPrefab == null) return;
            float side = Random.value < 0.5f ? -1f : 1f;
            Vector3 from = landing + new Vector3(side * Random.Range(20f, 45f), Random.Range(55f, 75f), Random.Range(30f, 60f));
            GameObject go = PoolManager.Spawn(power.shootingStarPrefab, from, Quaternion.identity);
            ShootingStar star = go != null ? go.GetComponent<ShootingStar>() : null;
            if (star != null) star.Launch(from, landing, Flight, Trail, null);
        }

        static void Impact(SeaEventDirector d, Vector3 at)
        {
            SeaEventDirector.Burst(at);
            SeaEventDirector.Ripple(at, 7f, 3.2f, 1.8f);
            d.Column(at, new Color(2.4f, 1.8f, 0.8f), 1.2f, 6f, 0.5f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, at, 0.9f);
            d.StrikeAt(at, Radius, 0.12f);
            // Stardust, a little downstream of the splash.
            d.SpawnOrb(at + new Vector3(-1.2f, 0f, 3f), 1.5f);
            d.SpawnOrb(at + new Vector3(1.2f, 0f, 5f), 1.5f);
        }
    }

    public class NewMoon : SeaEvent
    {
        public override bool HoldsEncounters { get { return false; } }   // the hunters keep coming
        public override string Title { get { return "New Moon"; } }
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
