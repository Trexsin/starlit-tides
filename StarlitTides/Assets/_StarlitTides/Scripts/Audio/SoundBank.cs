// SoundBank: every sound effect and ambience loop, synthesised.
//
// Water is built the way it sounds: an impact, a washing body, rising bubbles, then droplets. Creatures
// get soft, distant voices (whale songs glide through a vocal formant). Tonal effects (orb chimes,
// level up, card reveals) are rendered in A and the AudioManager pitches them into the zone's key.
// Ambience loops are seamless: their noise is filtered circularly and their swells complete whole
// cycles per loop. All of it is pure maths, safe on a background thread.

using System;
using System.Collections.Generic;

namespace StarlitTides
{
    public static partial class SoundBank
    {
        const int Rate = Synth.Rate;

        // ================================================================== effects

        // The bank renders in four groups at once (on worker threads), so every sound is ready within a
        // couple of seconds of starting the game instead of trickling in. Each group has its own seeds,
        // so the result is the same however the threads are scheduled.
        public static Dictionary<string, List<float[]>> Effects()
        {
            Action<Action<string, float[]>>[] groups =
            {
                add => { int s = 1000; CoreEffects(add, ref s); },
                add => { int s = 3000; ActionEffects(add, ref s); },
                add => { int s = 5000; ExtraEffects(add, ref s); },
                add => { int s = 7000; CreatureEffects(add, ref s); },
            };
            var parts = new Dictionary<string, List<float[]>>[groups.Length];
            System.Threading.Tasks.Parallel.For(0, groups.Length, g =>
            {
                var part = new Dictionary<string, List<float[]>>();
                groups[g]((name, data) =>
                {
                    List<float[]> list;
                    if (!part.TryGetValue(name, out list)) part[name] = list = new List<float[]>();
                    list.Add(data);
                });
                parts[g] = part;
            });
            var d = new Dictionary<string, List<float[]>>();
            foreach (var part in parts)
                foreach (var kv in part)
                {
                    List<float[]> list;
                    if (!d.TryGetValue(kv.Key, out list)) d[kv.Key] = list = new List<float[]>();
                    list.AddRange(kv.Value);
                }
            return d;
        }

        static void CoreEffects(Action<string, float[]> add, ref int seed)
        {

            // ---- pickups and combo
            // The orb: a tapped glass per step of the chain (SoundBank.Extras OrbGlass): eight that climb, then
            // five that loop as an endless rising scale (no pitch-shifted chipmunks).
            for (int i = 0; i < OrbRungs + OrbLoop; i++)
            {
                int take = i;
                add("orb", OrbShot(++seed, m => OrbGlass(m, take, false)));
                add("dare_orb", OrbShot(++seed, m => OrbGlass(m, take, true)));
            }
            add("combo", Shot(0.55f, 0.45f, ++seed, m =>          // every 10 in a row: a quick run up the bars, a glint on top
            {
                m.Warmth = 13000f;
                int[] n = { 81, 85, 88, 93, 97 };
                for (int i = 0; i < n.Length; i++) Inst.Modal(m, i * 0.032, n[i], 0.5f + 0.1f * i, new Bus(0.8f, -0.4f + i * 0.2f, 0.22f), BarR, BarA, BarT, 0.8f);
                Inst.Modal(m, 0.17, 105, 0.18f, new Bus(0.6f, 0.3f, 0.3f), new[] { 1f }, new[] { 1f }, new[] { 0.09f }, 1f);
                NoiseShape(m, 0, 0.2f, 2500f, 7000f, 0.7f, 0, 0.12f, 0.05f, 0.25f, new Bus(0.6f, 0f, 0.15f), -0.4f, 0.4f);
            }, 0.9f, 0.4f, true));
            add("combo_end", Shot(0.3f, 0.3f, ++seed, m =>        // the chain breaks: two soft bars stepping down (a shrug, not a buzzer)
            {
                Inst.Modal(m, 0, 76, 0.5f, new Bus(0.8f, 0.1f, 0.2f), BarR, BarA, new[] { 0.16f, 0.06f, 0.03f, 0.015f }, 1.5f);
                Inst.Modal(m, 0.09, 69, 0.45f, new Bus(0.8f, -0.1f, 0.2f), BarR, BarA, new[] { 0.2f, 0.07f, 0.03f, 0.015f }, 1.5f);
            }, 0.6f, 0.35f, true));
            add("starburst", Shot(2.6f, 3f, ++seed, m =>
            {
                m.EchoTime = 0.25f;
                Inst.Riser(m, 0, 0.6f, 0.4f, new Bus(0.8f, 0f, 0.5f));
                int[] n = { 69, 76, 81, 85, 88, 93 };
                for (int i = 0; i < n.Length; i++) Inst.Glass(m, 0.55 + i * 0.05, n[i], 0.4f, new Bus(0.8f, -0.5f + i * 0.2f, 0.6f, 0.25f));
                foreach (int c in new[] { 69, 73, 76 }) Inst.Choir(m, 0.5, 1.6f, c, 0.16f, new Bus(1f, 0f, 0.6f), 0, 0.3f, 1.2f);
                for (int i = 0; i < 12; i++) Inst.Sparkle(m, 0.6 + m.Range(0f, 1.4f), m.Rng.Next(88, 101), 0.2f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.7f, 0.3f));
            }));
            add("starburst_end", Shot(1f, 2f, ++seed, m =>
            {
                int[] n = { 93, 88, 85, 81, 76, 69 };
                for (int i = 0; i < n.Length; i++) Inst.Sparkle(m, i * 0.07, n[i], 0.35f, new Bus(0.7f, 0.5f - i * 0.2f, 0.6f, 0.2f));
            }, 0.6f));

            // ---- boat
            for (int v = 0; v < 2; v++)
                add("dash", Shot(0.7f, 0.8f, ++seed, m =>
                {
                    float p = v == 0 ? -0.3f : 0.3f;
                    // The kick off the water lands at once (a push of spray and a low thump), then the rush of air.
                    NoiseShape(m, 0, 0.12f, 1800f, 900f, 0.8f, 1, 0.002f, 0.04f, 0.8f, new Bus(0.8f, 0f, 0.15f));
                    Inst.Drum(m, 0, 0.45f, new Bus(0.8f, 0f, 0.05f), 75f, 45f, 0.02f, 0.07f, 900f, 0.01f, 0.2f, 0.25f);
                    NoiseShape(m, 0.01, 0.5f, 450f, 1600f, 0.9f, 0, 0.05f, 0.14f, 0.9f, new Bus(0.8f, p, 0.25f), p, -p);
                }));
            for (int v = 0; v < 2; v++)
                add("hit_rock", Shot(0.9f, 1.2f, ++seed, m =>
                {
                    float f = v == 0 ? 180f : 205f;
                    Inst.Modal(m, 0, Inst.Midi(f), 0.9f, new Bus(0.8f, 0f, 0.25f), new[] { 1f, 2.28f, 4.05f, 6.8f }, new[] { 1f, 0.6f, 0.35f, 0.2f }, new[] { 0.14f, 0.08f, 0.05f, 0.03f }, 1.5f, 0.05f);
                    Inst.Drum(m, 0, 0.7f, new Bus(0.8f, 0f, 0.2f), 70f, 30f, 0.03f, 0.15f, 400f, 0.02f, 0.3f, 0.6f);
                    Splash(m, 0.03, 0.35f, new Bus(0.5f, 0f, 0.2f));
                }));
            add("hit_creature", Shot(1.2f, 1.5f, ++seed, m =>
            {
                Inst.Drum(m, 0, 1f, new Bus(0.9f, 0f, 0.25f), 55f, 40f, 0.04f, 0.25f, 500f, 0.03f, 0.4f, 1f);
                Splash(m, 0.02, 0.7f, new Bus(0.7f, 0f, 0.25f));
                Inst.Modal(m, 0, Inst.Midi(160f), 0.5f, new Bus(0.6f, 0f, 0.2f), new[] { 1f, 2.28f, 4.05f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.12f, 0.07f, 0.04f }, 1.5f, 0.05f);
            }));
            add("near_miss", Shot(0.32f, 0.3f, ++seed, m =>       // a close shave: air whipping past, then a two-note glint
            {
                m.Warmth = 12000f;
                NoiseShape(m, 0, 0.26f, 700f, 3200f, 1.1f, 0, 0.04f, 0.07f, 0.5f, new Bus(0.75f, 0f, 0.1f), -0.6f, 0.6f);
                Inst.Modal(m, 0.08, 85, 0.4f, new Bus(0.75f, -0.2f, 0.2f), BarR, BarA, BarT, 0.8f);
                Inst.Modal(m, 0.12, 88, 0.42f, new Bus(0.75f, 0.2f, 0.2f), BarR, BarA, BarT, 0.8f);
            }, 0.9f, 0.35f, true));
            add("warn", Shot(0.4f, 0.6f, ++seed, m =>
            {
                Bus b = new Bus(0.8f, 0f, 0.25f);
                Inst.Modal(m, 0, 64, 0.7f, b, new[] { 1f, 2.4f }, new[] { 1f, 0.15f }, new[] { 0.1f, 0.03f }, 3f);
                Inst.Modal(m, 0.11, 69, 0.8f, b, new[] { 1f, 2.4f }, new[] { 1f, 0.15f }, new[] { 0.12f, 0.03f }, 3f);
            }, 0.7f));

            // ---- water
            for (int v = 0; v < 3; v++) add("splash_s", Shot(0.8f, 0.6f, ++seed, m => Splash(m, 0, 0.18f + v * 0.06f, new Bus(0.8f, 0f, 0.2f))));
            for (int v = 0; v < 3; v++) add("splash_m", Shot(1.3f, 0.8f, ++seed, m => Splash(m, 0, 0.5f + v * 0.1f, new Bus(0.8f, 0f, 0.22f))));
            for (int v = 0; v < 2; v++) add("splash_b", Shot(2f, 1f, ++seed, m => Splash(m, 0, 1f + v * 0.15f, new Bus(0.85f, 0f, 0.25f))));
            add("bubble_net", Shot(2.8f, 1.5f, ++seed, m =>
            {
                for (int i = 0; i < 160; i++)
                {
                    float x = i / 160f;
                    Inst.Bubble(m, x * 2.4 + m.Range(0f, 0.05f), m.Range(300f, 700f) * (1f + 1.2f * x), m.Range(0.08f, 0.2f), new Bus(0.7f, (float)Math.Sin(x * 12f) * 0.6f, 0.4f), m.Range(0.03f, 0.07f));
                }
                NoiseShape(m, 0, 2.6f, 300f, 300f, 0.7f, 1, 1.2f, 0.6f, 0.4f, new Bus(0.8f, 0f, 0.3f));
            }));
            add("wave_sweep", Shot(2.8f, 1.5f, ++seed, m =>
            {
                NoiseShape(m, 0, 2.6f, 300f, 2200f, 0.7f, 1, 0.7f, 0.8f, 0.9f, new Bus(0.8f, 0f, 0.3f), -0.6f, 0.6f);
                NoiseShape(m, 0.6, 2f, 3500f, 3000f, 0.9f, 0, 0.6f, 0.6f, 0.12f, new Bus(0.6f, 0f, 0.3f), -0.3f, 0.6f);
            }));

            // ---- creatures
            add("whale_breach", Shot(2f, 1.5f, ++seed, m =>
            {
                NoiseShape(m, 0, 1f, 200f, 1800f, 0.7f, 1, 0.5f, 0.3f, 0.7f, new Bus(0.8f, 0f, 0.3f));
                for (int i = 0; i < 4; i++) Splash(m, 0.5 + i * 0.18, 0.3f, new Bus(0.6f, m.Range(-0.4f, 0.4f), 0.3f));
            }));
            add("whale_splashdown", Shot(2.6f, 2f, ++seed, m =>
            {
                Splash(m, 0, 1.5f, new Bus(0.85f, 0f, 0.3f));
                Inst.Drum(m, 0, 1f, new Bus(0.9f, 0f, 0.3f), 38f, 40f, 0.05f, 0.6f, 250f, 0.04f, 0.4f, 2f);
                NoiseShape(m, 0.05, 2.5f, 1200f, 300f, 0.7f, 1, 0.02f, 1f, 0.6f, new Bus(0.8f, 0f, 0.3f));
            }));
            add("whale_warning", Shot(3f, 3f, ++seed, m =>
            {
                NoiseShape(m, 0, 2.6f, 80f, 160f, 0.7f, 1, 1.6f, 0.5f, 0.8f, new Bus(0.9f, 0f, 0.3f));
                WhaleSong(m, 0.3, 2, 0.5f);
            }, 0.9f, 0.9f));
            // ---- weather
            for (int v = 0; v < 3; v++) add("thunder", Thunder(++seed, v == 0));

            // ---- abilities
            add("flare", Shot(1.4f, 2f, ++seed, m =>
            {
                NoiseShape(m, 0, 0.9f, 300f, 3500f, 0.7f, 1, 0.12f, 0.3f, 0.6f, new Bus(0.8f, 0f, 0.3f));
                Inst.Drum(m, 0.05, 0.4f, new Bus(0.8f, 0f, 0.4f), 70f, 40f, 0.04f, 0.3f, 300f, 0.02f, 0.2f, 1f);
                int[] n = { 81, 88, 93 };
                for (int i = 0; i < 3; i++) Inst.Glass(m, 0.1 + i * 0.03, n[i], 0.35f, new Bus(0.8f, -0.3f + i * 0.3f, 0.6f, 0.2f));
                for (int i = 0; i < 6; i++) Inst.Sparkle(m, 0.2 + m.Range(0f, 0.6f), m.Rng.Next(90, 101), 0.2f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.6f));
            }));
            add("wisp", Shot(1f, 1.5f, ++seed, m =>
            {
                for (int i = 0; i < 9; i++) Inst.Sparkle(m, i * 0.05, 88 + (i * 5) % 12, 0.3f, new Bus(0.7f, (float)Math.Sin(i * 0.9f) * 0.7f, 0.5f, 0.2f));
                NoiseShape(m, 0, 0.6f, 5000f, 6000f, 2f, 0, 0.2f, 0.2f, 0.15f, new Bus(0.6f, 0f, 0.4f), -0.6f, 0.6f);
            }));
            add("moonbeam", Shot(2.4f, 3f, ++seed, m =>
            {
                foreach (int c in new[] { 69, 76, 81, 85 }) Inst.Choir(m, 0, 1.8f, c, 0.16f, new Bus(1f, 0f, 0.6f), 1, 0.3f, 1.2f);
                Inst.Glass(m, 0.15, 93, 0.35f, new Bus(0.8f, 0f, 0.7f, 0.3f));
                Inst.Pad(m, 0, 1.6f, 45, 0.3f, new Bus(0.9f, 0f, 0.3f), Inst.SubBass);
                NoiseShape(m, 0, 2f, 7000f, 7000f, 0.7f, 2, 0.5f, 0.6f, 0.1f, new Bus(0.6f, 0f, 0.5f));
            }));
            add("starcall", Shot(1.8f, 2f, ++seed, m =>
            {
                Inst.Glide(m, 0, 0.6f, new[] { 2600f, 1800f, 700f }, 0.25f, new Bus(0.6f, 0.4f, 0.4f), new[] { 1f, 0.2f }, 0f, 0f, 0f, 0.05f, 0.1f);
                Inst.Drum(m, 0.6, 0.6f, new Bus(0.8f, 0f, 0.4f), 60f, 40f, 0.04f, 0.3f, 400f, 0.02f, 0.3f, 1f);
                Splash(m, 0.6, 0.45f, new Bus(0.6f, 0f, 0.3f));
                for (int i = 0; i < 10; i++) Inst.Sparkle(m, 0.62 + m.Range(0f, 0.5f), m.Rng.Next(86, 100), 0.22f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.6f, 0.2f));
            }));
            add("bubble_shield", Shot(1.2f, 1.5f, ++seed, m =>
            {
                Inst.Glide(m, 0, 0.25f, new[] { 280f, 620f }, 0.45f, new Bus(0.8f, 0f, 0.3f), new[] { 1f, 0.3f }, 0f, 0f, 0f, 0.02f, 0.08f);
                for (int i = 0; i < 25; i++) Inst.Bubble(m, m.Range(0f, 0.6f), m.Range(400f, 1300f), m.Range(0.1f, 0.25f), new Bus(0.7f, m.Range(-0.6f, 0.6f), 0.3f), m.Range(0.02f, 0.05f));
                Inst.Glass(m, 0.1, 88, 0.3f, new Bus(0.7f, 0f, 0.5f, 0.2f));
            }));
            add("firefly", Shot(1.5f, 1.5f, ++seed, m =>
            {
                int[] pen = { 81, 83, 85, 88, 90, 93, 95, 97 };
                for (int i = 0; i < 16; i++) Inst.Sparkle(m, m.Range(0f, 1.2f), pen[m.Rng.Next(pen.Length)], m.Range(0.2f, 0.4f), new Bus(0.7f, m.Range(-0.8f, 0.8f), 0.5f, 0.2f));
                Inst.Kalimba(m, 0, 76, 0.3f, new Bus(0.7f, 0f, 0.4f, 0.2f));
                Inst.Kalimba(m, 0.12, 81, 0.3f, new Bus(0.7f, 0f, 0.4f, 0.2f));
            }));
            add("cranes", Shot(1.2f, 1.2f, ++seed, m =>
            {
                Flutter(m, 0, 0.9f, 22f, 0.7f, new Bus(0.7f, -0.3f, 0.3f));
                Flutter(m, 0.15, 0.7f, 19f, 0.5f, new Bus(0.7f, 0.4f, 0.3f));
                Inst.Glass(m, 0.05, 85, 0.3f, new Bus(0.7f, 0f, 0.5f, 0.2f));
                Inst.Glass(m, 0.2, 88, 0.25f, new Bus(0.7f, 0f, 0.5f, 0.2f));
            }));
            add("siren", Shot(2.2f, 3f, ++seed, m =>
            {
                m.EchoTime = 0.3f;
                Inst.Glide(m, 0, 2f, new[] { 440f, 554f, 659f, 554f, 494f }, 0.45f, new Bus(0.8f, 0f, 0.7f, 0.25f), new[] { 1f, 0.5f, 0.3f, 0.2f, 0.1f, 0.05f }, 5f, 20f, 800f, 0.2f, 0.6f);
            }, 0.9f, 0.9f));
            add("undertow", Shot(2.2f, 1.5f, ++seed, m =>
            {
                NoiseShape(m, 0, 1f, 200f, 700f, 0.8f, 1, 0.5f, 0.3f, 0.6f, new Bus(0.8f, 0f, 0.3f), -0.5f, 0.5f);
                NoiseShape(m, 0.8, 1.2f, 700f, 250f, 0.8f, 1, 0.05f, 0.5f, 0.5f, new Bus(0.8f, 0f, 0.3f), 0.5f, -0.5f);
                Inst.Glide(m, 0, 2f, new[] { 60f, 45f, 40f }, 0.5f, new Bus(0.9f, 0f, 0.2f), new[] { 1f }, 0f, 0f, 0f, 0.4f, 0.6f);
                for (int i = 0; i < 30; i++) Inst.Bubble(m, m.Range(0.2f, 1.6f), m.Range(250f, 700f), m.Range(0.08f, 0.2f), new Bus(0.7f, m.Range(-0.6f, 0.6f), 0.3f), m.Range(0.03f, 0.07f));
            }));
            add("glow_trail", Shot(0.6f, 1f, ++seed, m =>
            {
                for (int i = 0; i < 5; i++) Inst.Sparkle(m, i * 0.04, 90 + i * 2, 0.2f, new Bus(0.6f, -0.4f + i * 0.2f, 0.5f));
            }, 0.5f));

            // ---- moments
            add("level_up", Shot(2.2f, 3f, ++seed, m =>
            {
                m.EchoTime = 0.22f;
                int[] pen = { 69, 71, 73, 76, 78, 81, 83, 85, 88, 90, 93 };
                for (int i = 0; i < pen.Length; i++) Inst.HarpTone(m, i * 0.065, pen[i], 0.28f + i * 0.01f, new Bus(0.85f, -0.5f + i * 0.1f, 0.4f, 0.15f), 2f, 0.55f);
                foreach (int c in new[] { 81, 85, 88 }) Inst.Glass(m, 0.75, c, 0.35f, new Bus(0.85f, 0f, 0.6f, 0.25f));
                for (int i = 0; i < 6; i++) Inst.Sparkle(m, 0.8 + m.Range(0f, 0.6f), m.Rng.Next(93, 103), 0.2f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.7f));
            }));
            add("cards_open", Shot(1.2f, 2f, ++seed, m =>
            {
                Flutter(m, 0, 0.45f, 26f, 0.4f, new Bus(0.7f, 0f, 0.3f));
                NoiseShape(m, 0, 0.5f, 800f, 2400f, 1f, 0, 0.2f, 0.12f, 0.35f, new Bus(0.7f, 0f, 0.3f), -0.4f, 0.4f);
                Inst.Glass(m, 0.2, 76, 0.3f, new Bus(0.8f, -0.2f, 0.6f, 0.2f));
                Inst.Glass(m, 0.3, 81, 0.3f, new Bus(0.8f, 0.2f, 0.6f, 0.2f));
            }));
            add("card_pick", Shot(1.2f, 2f, ++seed, m =>
            {
                Flutter(m, 0, 0.25f, 30f, 0.5f, new Bus(0.7f, 0f, 0.25f));
                foreach (int c in new[] { 76, 81, 85 }) Inst.Glass(m, 0.04, c, 0.35f, new Bus(0.8f, 0f, 0.55f, 0.2f));
                Inst.HarpTone(m, 0.04, 57, 0.4f, new Bus(0.8f, 0f, 0.4f), 2f, 0.5f);
            }));
            add("reveal_legendary", Shot(2.6f, 4f, ++seed, m =>
            {
                Inst.TempleBell(m, 0, 57, 0.6f, new Bus(0.85f, 0f, 0.6f));
                foreach (int c in new[] { 69, 73, 76 }) Inst.Choir(m, 0.1, 2f, c, 0.14f, new Bus(1f, 0f, 0.6f), 0, 0.5f, 1.5f);
                foreach (int c in new[] { 88, 93, 97 }) Inst.Glass(m, 0.3, c, 0.25f, new Bus(0.8f, m.Range(-0.4f, 0.4f), 0.7f, 0.3f));
            }));
            add("reveal_mythic", Shot(3f, 4f, ++seed, m =>
            {
                Inst.TempleBell(m, 0, 45, 0.8f, new Bus(0.9f, 0f, 0.6f));
                Inst.Pad(m, 0, 2.2f, 33, 0.4f, new Bus(0.9f, 0f, 0.3f), Inst.SubBass);
                foreach (int c in new[] { 57, 64, 69, 73, 76 }) Inst.Choir(m, 0.15, 2.4f, c, 0.12f, new Bus(1f, 0f, 0.6f), 0, 0.6f, 1.8f);
                for (int i = 0; i < 14; i++) Inst.Sparkle(m, 0.4 + m.Range(0f, 1.6f), m.Rng.Next(86, 103), 0.2f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.7f, 0.3f));
            }));
            add("click", Shot(0.3f, 0.4f, ++seed, m =>   // a felt-tipped tap with a soft note in it
            {
                Inst.Wood(m, 0, 720f, 0.6f, new Bus(0.8f, 0f, 0.2f));
                Inst.Kalimba(m, 0.002, 76, 0.28f, new Bus(0.75f, 0f, 0.3f));
            }, 0.6f, 0.5f));
            add("activity_start", Shot(1.6f, 2.5f, ++seed, m =>
            {
                int[] n = { 69, 73, 76, 81, 85, 88 };
                for (int i = 0; i < n.Length; i++) Inst.HarpTone(m, i * 0.06, n[i], 0.25f, new Bus(0.8f, -0.4f + i * 0.15f, 0.4f, 0.15f), 2f, 0.5f);
                Inst.Glass(m, 0.4, 81, 0.4f, new Bus(0.85f, 0f, 0.6f, 0.25f));
                Inst.Glass(m, 0.55, 88, 0.3f, new Bus(0.85f, 0.2f, 0.6f, 0.25f));
            }));
            add("activity_win", Shot(2.2f, 3f, ++seed, m =>
            {
                int[] n = { 69, 73, 76, 81, 85 };
                for (int i = 0; i < n.Length; i++) Inst.Glass(m, i * 0.07, n[i], 0.4f, new Bus(0.85f, -0.4f + i * 0.2f, 0.6f, 0.2f));
                foreach (int c in new[] { 57, 64, 69, 73 }) Inst.Choir(m, 0.25, 1.5f, c, 0.12f, new Bus(1f, 0f, 0.6f), 0, 0.3f, 1.4f);
                Inst.HarpTone(m, 0.35, 93, 0.3f, new Bus(0.8f, 0f, 0.5f, 0.2f), 2f, 0.5f);
            }));
            add("activity_fail", Shot(1.6f, 2.5f, ++seed, m =>
            {
                Inst.Glass(m, 0, 73, 0.4f, new Bus(0.8f, 0.1f, 0.5f));
                Inst.Glass(m, 0.28, 69, 0.4f, new Bus(0.8f, -0.1f, 0.5f));
                foreach (int c in new[] { 54, 57, 61 }) Inst.Pad(m, 0.2, 1.2f, c, 0.12f, new Bus(1f, 0f, 0.5f), Inst.WarmPad);
            }, 0.7f));
            add("event_start", Shot(2.4f, 3f, ++seed, m =>
            {
                Inst.Riser(m, 0, 1.1f, 0.3f, new Bus(0.8f, 0f, 0.5f));
                Inst.TempleBell(m, 1.1, 57, 0.4f, new Bus(0.85f, 0f, 0.7f));
                Inst.Pad(m, 1.1, 1.4f, 45, 0.3f, new Bus(0.9f, 0f, 0.3f), Inst.SubBass);
            }));
            add("setpiece_start", Shot(3f, 5f, ++seed, m =>
            {
                Inst.TempleBell(m, 0, 45, 0.9f, new Bus(0.9f, 0f, 0.65f));
                Inst.Taiko(m, 0, 0.6f, new Bus(0.85f, 0f, 0.6f));
                foreach (int c in new[] { 45, 52, 57 }) Inst.Pad(m, 0.1, 2.4f, c, 0.12f, new Bus(1f, 0f, 0.5f), Inst.Drone);
            }));
            // ---- Kraken Hollow
            add("ring_flash", Shot(0.5f, 1.2f, ++seed, m =>   // the blue rings: a soft glass ping, two quick strikes
            {
                Inst.Glass(m, 0, 88, 0.45f, new Bus(0.8f, 0f, 0.55f, 0.2f));
                Inst.Glass(m, 0.07, 93, 0.3f, new Bus(0.75f, 0.15f, 0.55f, 0.2f));
            }, 0.6f));
            add("jet", Shot(0.7f, 0.6f, ++seed, m =>          // a low whoosh of water through the siphon
            {
                NoiseShape(m, 0, 0.6f, 260f, 900f, 0.7f, 1, 0.04f, 0.4f, 0.55f, new Bus(0.85f, 0f, 0.25f));
                Inst.Bubble(m, 0.05, 420f, 0.25f, new Bus(0.6f, -0.2f, 0.3f), 0.05f, 1.4f);
                Inst.Bubble(m, 0.12, 520f, 0.2f, new Bus(0.6f, 0.2f, 0.3f), 0.05f, 1.4f);
            }, 0.7f));
            add("ink", Shot(1.4f, 1.6f, ++seed, m =>          // a muffled bloom: a soft low swell and a few bubbles
            {
                NoiseShape(m, 0, 1.2f, 500f, 140f, 0.6f, 1, 0.25f, 0.8f, 0.45f, new Bus(0.85f, 0f, 0.5f));
                Inst.Pad(m, 0, 1f, 39, 0.3f, new Bus(0.9f, 0f, 0.4f), Inst.SubBass);
                for (int i = 0; i < 5; i++) Inst.Bubble(m, 0.1 + i * m.Range(0.06f, 0.14f), m.Range(280f, 520f), 0.12f, new Bus(0.6f, m.Range(-0.5f, 0.5f), 0.4f), 0.05f, 1.3f);
            }, 0.65f));
            add("arm_rise", Shot(1.8f, 1.5f, ++seed, m =>     // an arm lifting out: water pouring off it
            {
                NoiseShape(m, 0, 1.6f, 900f, 2200f, 0.5f, 1, 0.3f, 0.9f, 0.4f, new Bus(0.8f, 0f, 0.45f));
                NoiseShape(m, 0.2, 1.3f, 300f, 600f, 0.6f, 1, 0.3f, 0.7f, 0.35f, new Bus(0.8f, 0f, 0.35f));
                for (int i = 0; i < 9; i++) Splash(m, 0.5 + m.Range(0f, 1.1f), m.Range(0.08f, 0.2f), new Bus(0.55f, m.Range(-0.6f, 0.6f), 0.4f));
            }, 0.7f));
            add("slam", Shot(1.4f, 1.6f, ++seed, m =>         // a great arm landing: a low, warm thud under the splash
            {
                Inst.Taiko(m, 0, 0.9f, new Bus(0.85f, 0f, 0.5f));
                Inst.Pad(m, 0, 0.8f, 31, 0.45f, new Bus(0.9f, 0f, 0.3f), Inst.SubBass);
                Splash(m, 0.02, 0.9f, new Bus(0.7f, 0f, 0.4f));
            }, 0.8f));
            add("eye_open", Shot(2.6f, 2.4f, ++seed, m =>     // the eye opening: a deep exhale and a low glass tone
            {
                NoiseShape(m, 0, 2.2f, 380f, 170f, 0.5f, 1, 0.5f, 1.4f, 0.5f, new Bus(0.85f, 0f, 0.6f));
                Inst.Glide(m, 0.1, 2.3f, new[] { 46f, 52f, 49f }, 0.4f, new Bus(0.85f, 0f, 0.5f), new[] { 1f, 0.5f, 0.3f, 0.15f }, 0f, 0f, 400f, 0.6f, 1.2f, 0.06f);
                Inst.Glass(m, 0.6, 63, 0.18f, new Bus(0.8f, 0f, 0.8f, 0.3f));
            }, 0.75f));
            add("game_over", Shot(4f, 4f, ++seed, m =>
            {
                m.EchoTime = 0.4f;
                int[] n = { 81, 76, 72, 69, 64, 60, 57 };
                for (int i = 0; i < n.Length; i++) Inst.HarpTone(m, i * 0.22, n[i], 0.3f, new Bus(0.85f, 0.4f - i * 0.12f, 0.5f, 0.2f), 2.6f, 0.45f);
                foreach (int c in new[] { 57, 60, 64, 71 }) Inst.Pad(m, 0.3, 3f, c, 0.11f, new Bus(1f, 0f, 0.6f), Inst.WarmPad);
                NoiseShape(m, 0, 1.2f, 1800f, 300f, 0.8f, 1, 0.05f, 0.5f, 0.3f, new Bus(0.7f, 0f, 0.4f));
            }));
            add("new_best", Shot(3f, 4f, ++seed, m =>
            {
                m.EchoTime = 0.25f;
                int[] pen = { 69, 73, 76, 81, 85, 88, 93 };
                for (int i = 0; i < pen.Length; i++) Inst.HarpTone(m, i * 0.07, pen[i], 0.3f, new Bus(0.85f, -0.5f + i * 0.15f, 0.4f, 0.2f), 2.2f, 0.55f);
                foreach (int c in new[] { 69, 73, 76, 81 }) Inst.Choir(m, 0.5, 2f, c, 0.13f, new Bus(1f, 0f, 0.6f), 0, 0.4f, 1.6f);
                foreach (int c in new[] { 85, 88, 93 }) Inst.Glass(m, 0.55, c, 0.35f, new Bus(0.85f, m.Range(-0.4f, 0.4f), 0.6f, 0.25f));
                for (int i = 0; i < 12; i++) Inst.Sparkle(m, 0.6 + m.Range(0f, 1.6f), m.Rng.Next(88, 103), 0.2f, new Bus(0.6f, m.Range(-0.8f, 0.8f), 0.7f, 0.3f));
            }));
        }

        // ================================================================== shared loops

        /// <summary>The open sea: swells rolling in, washing, fizzing foam, little laps.</summary>
        public static float[] Waves()
        {
            Mix m = new Mix(32f, 3f, true, 7001);
            m.Room = 0.6f;
            int L = m.Length;
            float[] env = LoopEnv(m.Rng, L, new[] { 3, 4, 6 }, 0f, 1f);
            int lag1 = (int)(0.6f * Rate), lag2 = (int)(1.3f * Rate), wide = (int)(1.5f * Rate);
            for (int side = 0; side < 2; side++)
            {
                float[] surf = Circular(L, 7100 + side, (x, st) => st.Lp2(x, 380f));
                float[] wash = Circular(L, 7110 + side, (x, st) => st.Band(x, 900f, 0.6f));
                float[] fizz = Circular(L, 7120 + side, (x, st) => st.Lp(st.High(x, 3000f), 7000f));
                int off = side * wide;
                for (int i = 0; i < L; i++)
                {
                    float e = env[(i + off) % L];
                    float e1 = env[(i + off - lag1 + L) % L];
                    float e2 = env[(i + off - lag2 + L) % L];
                    float v = surf[i] * (0.25f + 0.75f * e) * 2.2f + wash[i] * e1 * e1 * 0.9f + fizz[i] * e2 * e2 * e2 * 0.09f;
                    if (side == 0) m.PutStereo(i, v, 0f, 1f, 0f); else m.PutStereo(i, 0f, v, 1f, 0f);
                }
            }
            for (float t = 0.3f; t < m.Seconds - 0.6f; t += m.Range(2f, 4.5f)) Lap(m, t, m.Range(0.1f, 0.22f));
            return Loudness.Loop(m.Finish());
        }

        public static float[] Wind()
        {
            Mix m = new Mix(24f, 2f, true, 7201);
            int L = m.Length;
            for (int side = 0; side < 2; side++)
            {
                float[] gust = LoopEnv(m.Rng, L, new[] { 2, 3, 5 }, 0f, 1.5f);
                float[] tone = LoopEnv(m.Rng, L, new[] { 1, 2, 3 }, 0f, 1f);
                float[] broad = Circular(L, 7210 + side, (x, st) => st.Lp2(x, 700f));
                float[] res = CircularVar(L, 7220 + side, tone, 380f, 650f, 1.4f);
                for (int i = 0; i < L; i++)
                {
                    float v = broad[i] * gust[i] * 1.6f + res[i] * (0.3f + 0.7f * gust[i]) * 0.9f;
                    if (side == 0) m.PutStereo(i, v, 0f, 1f, 0f); else m.PutStereo(i, 0f, v, 1f, 0f);
                }
            }
            return Loudness.Loop(m.Finish());
        }

        public static float[] Rain()
        {
            Mix m = new Mix(20f, 1.5f, true, 7301);
            m.Room = 0.5f;
            int L = m.Length;
            float[] env = LoopEnv(m.Rng, L, new[] { 2, 3 }, 0.8f, 1f);
            for (int side = 0; side < 2; side++)
            {
                float[] hiss = Circular(L, 7310 + side, (x, st) => st.Lp2(st.High(x, 1500f), 5000f));
                float[] patter = Circular(L, 7320 + side, (x, st) => st.Band(x, 900f, 0.5f));
                for (int i = 0; i < L; i++)
                {
                    float v = (hiss[i] * 0.7f + patter[i] * 0.45f) * env[i];
                    if (side == 0) m.PutStereo(i, v, 0f, 1f, 0.05f); else m.PutStereo(i, 0f, v, 1f, 0.05f);
                }
            }
            for (int i = 0; i < 1100; i++)
                Inst.Bubble(m, m.Range(0f, m.Seconds), m.Range(1500f, 4500f), m.Range(0.03f, 0.1f), new Bus(0.8f, m.Range(-0.9f, 0.9f), 0.15f), m.Range(0.004f, 0.012f), 0.3f);
            for (int i = 0; i < 300; i++)
                NoiseShape(m, m.Range(0f, m.Seconds), 0.06f, 1500f, 1200f, 1f, 0, 0.001f, 0.01f, m.Range(0.05f, 0.15f), new Bus(0.8f, m.Range(-0.9f, 0.9f), 0.15f));
            return Loudness.Loop(m.Finish());
        }

        /// <summary>Water past the hull: a gurgling wash, a fizz of spray and the odd soft slosh.</summary>
        public static float[] BoatWater()
        {
            // No pitched bubbles here: a hundred of them looping every 16 s came across as a ball bouncing
            // the whole run. The hull's sound is all noise: a wash, a low rumble and a fizz that breathe.
            Mix m = new Mix(16f, 1.5f, true, 7401);
            m.Room = 0.4f;
            int L = m.Length;
            for (int side = 0; side < 2; side++)
            {
                float[] e1 = LoopEnv(m.Rng, L, new[] { 5, 7, 9 }, 0.2f, 1f);
                float[] e2 = LoopEnv(m.Rng, L, new[] { 3, 4 }, 0.3f, 1f);
                float[] gurgle = Circular(L, 7410 + side, (x, st) => st.Band(x, 500f, 1.1f));
                float[] low = Circular(L, 7420 + side, (x, st) => st.Lp2(x, 250f));
                float[] fizz = Circular(L, 7430 + side, (x, st) => st.Lp(st.High(x, 1800f), 6000f));
                for (int i = 0; i < L; i++)
                {
                    float v = gurgle[i] * e1[i] * 1.2f + low[i] * e2[i] * 1.4f + fizz[i] * e1[(i + L / 3) % L] * 0.12f;
                    if (side == 0) m.PutStereo(i, v, 0f, 1f, 0.05f); else m.PutStereo(i, 0f, v, 1f, 0.05f);
                }
            }
            for (float t = 0.5f; t < m.Seconds - 0.6f; t += m.Range(2.5f, 5f)) Lap(m, t, m.Range(0.1f, 0.2f));
            return Loudness.Loop(m.Finish());
        }

        // ================================================================== zone ambience

        /// <summary>The zone's own layer of ambience over the sea (24 s loop).</summary>
        public static float[] ZoneAmbience(int zone)
        {
            Mix m = new Mix(24f, 4f, true, 7600 + zone);
            int L = m.Length;
            switch (Math.Max(0, Math.Min(MusicComposer.ZoneCount - 1, zone)))
            {
                case 0:   // Lantern Bay: creaking moorings, knocks on the pier, water at the stones
                    // (no bell here: two long temple bells overlapped round the loop into a hum that never stopped)
                    m.Room = 0.75f;
                    AddLoopNoise(m, 7640, 0.7f, (x, st) => st.Lp2(x, 450f), LoopEnv(m.Rng, L, new[] { 2, 3 }, 0.3f, 1.2f));   // the harbour water, softly
                    for (int i = 0; i < 3; i++) Creak(m, m.Range(1f, 22f), 0.05f);
                    for (int i = 0; i < 4; i++)
                        Inst.Modal(m, m.Range(0f, 23f), Inst.Midi(m.Range(115f, 145f)), 0.15f, new Bus(0.7f, m.Range(-0.6f, 0.6f), 0.3f), new[] { 1f, 2.3f }, new[] { 1f, 0.4f }, new[] { 0.12f, 0.05f }, 1f, 0.05f);
                    for (int i = 0; i < 10; i++) Lap(m, m.Range(0f, 23.5f), m.Range(0.1f, 0.25f));
                    break;
                case 1:   // Glow Reef: snapping-shrimp crackle, bubble streams, a low hum of the reef
                    m.Room = 0.7f;
                    // The shrimp: soft, rounded ticks well back in the space (sharp, dry ones read as a glitch in the audio).
                    for (int i = 0; i < 140; i++)
                        NoiseShape(m, m.Range(0f, 23.9f), 0.014f, 2000f, 1800f, 1.2f, 0, 0.0015f, 0.004f, m.Range(0.015f, 0.05f), new Bus(0.6f, m.Range(-0.9f, 0.9f), 0.45f));
                    for (int s = 0; s < 6; s++)
                    {
                        double t0 = m.Range(0f, 21f); int count = m.Rng.Next(8, 20); float pan = m.Range(-0.7f, 0.7f);
                        for (int k = 0; k < count; k++) Inst.Bubble(m, t0 + k * m.Range(0.08f, 0.2f), m.Range(600f, 900f) * (1f + k * 0.04f), m.Range(0.08f, 0.2f), new Bus(0.7f, pan, 0.4f), m.Range(0.02f, 0.05f));
                    }
                    AddLoopNoise(m, 7650, 0.5f, (x, st) => st.Lp2(x, 150f), LoopEnv(m.Rng, L, new[] { 1, 2 }, 0.6f, 1f));
                    break;
                case 2:   // Sunset Channel: a warm breeze, water
                    m.Room = 0.7f;
                    AddLoopNoise(m, 7660, 0.9f, (x, st) => st.Lp2(x, 600f), LoopEnv(m.Rng, L, new[] { 2, 3, 5 }, 0.2f, 1.3f));
                    for (int i = 0; i < 14; i++) Lap(m, m.Range(0f, 23.5f), m.Range(0.1f, 0.22f));
                    break;
                case 3:   // Orca Strait: an icy whistle of wind, ice tinkling, a far creak of ice
                    m.Room = 0.9f; m.Damp = 0.25f;
                    {
                        float[] e = LoopEnv(m.Rng, L, new[] { 1, 2, 3 }, 0f, 1f);
                        float[] whistle = CircularVar(L, 7670, e, 700f, 1100f, 4f);
                        float[] low = Circular(L, 7671, (x, st) => st.Lp2(x, 400f));
                        float[] g = LoopEnv(m.Rng, L, new[] { 2, 3 }, 0.3f, 1f);
                        for (int i = 0; i < L; i++)
                        {
                            float w = whistle[i] * e[i] * e[i] * 0.5f, lw = low[i] * g[i] * 0.8f;
                            m.PutStereo(i, w + lw * 0.8f, w * 0.8f + lw, 1f, 0.1f);
                        }
                    }
                    for (int i = 0; i < 14; i++)
                        Inst.Modal(m, m.Range(0f, 23.5f), m.Range(82f, 91f), m.Range(0.02f, 0.04f), new Bus(0.7f, m.Range(-0.8f, 0.8f), 0.6f), new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.3f, 0.1f }, new[] { 0.25f, 0.08f, 0.03f });
                    Inst.Glide(m, 9, 1.2f, new[] { 90f, 75f, 70f }, 0.05f, new Bus(0.7f, -0.4f, 0.7f), new[] { 1f, 0.6f, 0.4f, 0.3f }, 0f, 0f, 500f, 0.2f, 0.4f, 1.2f);
                    break;
                case 4:   // Storm Reach: the deep rumble of a heavy sea, the boat creaking
                    m.Room = 0.7f;
                    AddLoopNoise(m, 7680, 2.4f, (x, st) => st.Lp2(x, 90f), LoopEnv(m.Rng, L, new[] { 2, 3, 5 }, 0.3f, 1f));
                    for (int i = 0; i < 5; i++) Creak(m, m.Range(0.5f, 22.5f), 0.06f);
                    break;
                case 5: goto default;
                case 6:   // Kraken Hollow: groans of the deep, bubble streams, suckers popping far off, a slow swell
                    m.Room = 0.9f; m.Damp = 0.3f;
                    AddLoopNoise(m, 7690, 1.6f, (x, st) => st.Lp2(x, 120f), LoopEnv(m.Rng, L, new[] { 1, 2 }, 0.25f, 1.4f));
                    for (int i = 0; i < 3; i++)
                    {
                        float g = m.Range(38f, 52f);
                        Inst.Glide(m, m.Range(0.5f, 19f), m.Range(3f, 4.5f), new[] { g, g * 0.85f, g * 0.92f, g * 0.78f }, 0.07f,
                                   new Bus(0.75f, m.Range(-0.6f, 0.6f), 0.75f), new[] { 1f, 0.6f, 0.45f, 0.3f, 0.2f }, 0f, 0f, 320f, 0.8f, 1.4f, 0.9f);
                    }
                    for (int s = 0; s < 4; s++)
                    {
                        double t0 = m.Range(0f, 21f); int count = m.Rng.Next(6, 14); float pan = m.Range(-0.7f, 0.7f);
                        for (int k = 0; k < count; k++) Inst.Bubble(m, t0 + k * m.Range(0.1f, 0.24f), m.Range(300f, 520f) * (1f + k * 0.03f), m.Range(0.05f, 0.12f), new Bus(0.7f, pan, 0.5f), m.Range(0.03f, 0.06f));
                    }
                    for (int i = 0; i < 12; i++)
                        Inst.Bubble(m, m.Range(0f, 23.5f), m.Range(900f, 1400f), m.Range(0.02f, 0.045f), new Bus(0.6f, m.Range(-0.9f, 0.9f), 0.75f), 0.012f, 2.2f);
                    break;
                default:  // Aurora Deep: a shimmer of high tones breathing in and out, crystal crackle, a low hum
                    m.Room = 0.92f; m.Damp = 0.2f;
                    {
                        int[] notes = { 77, 79, 81, 84, 86 };
                        for (int n = 0; n < notes.Length; n++)
                        {
                            float f = Synth.Hz(notes[n]) / Rate;
                            float[] e = LoopEnv(m.Rng, L, new[] { 1 + n % 3, 2 + n % 2 }, 0f, 2f);
                            float ph = 0f, pan = -0.6f + n * 0.3f;
                            float gl = (1f - pan) * 0.5f, gr = (1f + pan) * 0.5f;
                            for (int i = 0; i < L; i++)
                            {
                                ph += f; if (ph >= 1f) ph -= 1f;
                                float v = Synth.Sin(ph) * e[i] * 0.03f;
                                m.PutStereo(i, v * gl, v * gr, 1f, 0.8f);
                            }
                        }
                        float h1 = Synth.Hz(41) / Rate, h2 = Synth.Hz(53) / Rate, p1 = 0f, p2 = 0f;
                        for (int i = 0; i < L; i++)
                        {
                            p1 += h1; if (p1 >= 1f) p1 -= 1f;
                            p2 += h2; if (p2 >= 1f) p2 -= 1f;
                            float trem = 0.6f + 0.4f * Synth.Sin(i * 6f / L);
                            float v = (Synth.Sin(p1) + 0.5f * Synth.Sin(p2)) * trem * 0.06f;
                            m.PutStereo(i, v, v, 1f, 0.3f);
                        }
                    }
                    for (int i = 0; i < 40; i++) Inst.Sparkle(m, m.Range(0f, 23.5f), m.Range(86f, 95f), m.Range(0.02f, 0.04f), new Bus(0.7f, m.Range(-0.9f, 0.9f), 0.6f));
                    break;
            }
            return Loudness.Loop(m.Finish());
        }

        // ================================================================== building blocks

        // A one-shot. Effects play over music that already has its own reverb, so they stay close and short:
        // the tail is capped at half the body (0.2 to 1 s), the room is small, and everything after
        // the first fifth of the tail fades out on a curve instead of ringing on. The tone is left open
        // (no 6 kHz blanket) so the attack of each sound is heard first: that is what makes it read.
        // 'hall': the chimes of the combo family. They play along with the music, so they ring in the same hall
        // as its instruments (MusicComposer.NewMix: same pre-delay, tone and size) instead of a small dry room
        // of their own, which made them sit on top of it like a separate recording.
        const float HallTail = 1.5f;
        static float[] Shot(float seconds, float tail, int seed, Action<Mix> draw, float peak = 0.9f, float room = 0.5f, bool hall = false)
        {
            tail = hall ? HallTail : Math.Min(tail, Math.Min(1f, Math.Max(0.2f, seconds * 0.5f)));
            Mix m = new Mix(seconds, tail, false, seed);
            m.Room = Math.Min(room, 0.7f) * 0.6f;
            m.Damp = 0.6f;
            m.PreDelay = 0.012f;
            m.Warmth = 10500f;
            m.EchoFeedback = 0.22f;
            if (hall) { m.Room = 0.84f; m.Damp = 0.55f; m.PreDelay = 0.045f; m.VerbTone = 3600f; m.Wet = 1.7f; }
            draw(m);
            if (hall) m.Warmth = Math.Min(m.Warmth, 9500f);   // no brighter than the instruments
            float[] o = m.Finish();
            int fadeFrom = m.Length + (int)(tail * 0.2f * Rate), end = m.Frames;
            for (int i = fadeFrom; i < end; i++)
            {
                float x = 1f - (i - fadeFrom) / (float)Math.Max(1, end - fadeFrom);
                float g = x * x * x;
                o[i * 2] *= g; o[i * 2 + 1] *= g;
            }
            return Trim(Loudness.Clip(o));   // 'peak' is unused: the AudioManager's mix table sets each level
        }

        /// <summary>Cuts trailing near-silence (60 dB under the peak), with a short fade.</summary>
        static float[] Trim(float[] s)
        {
            float peak = 1e-6f;
            for (int i = 0; i < s.Length; i++) peak = Math.Max(peak, Math.Abs(s[i]));
            float floor = Math.Max(0.0003f, peak * 0.001f);
            int last = s.Length - 1;
            while (last > 0 && Math.Abs(s[last]) < floor) last--;
            int frames = Math.Min(s.Length / 2, last / 2 + (int)(0.05f * Rate));
            float[] o = new float[frames * 2];
            Array.Copy(s, o, o.Length);
            int fade = Math.Min(frames, (int)(0.05f * Rate));
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                int k = (frames - 1 - i) * 2;
                o[k] *= g; o[k + 1] *= g;
            }
            return o;
        }

        /// <summary>
        /// Noise through a filter gliding from f0 to f1 (mode 0 band, 1 low, 2 high); swell over 'attack',
        /// then an exponential decay 'tau', cut at 'dur'. The sound pans from panFrom to panTo.
        /// </summary>
        public static void NoiseShape(Mix m, double t, float dur, float f0, float f1, float q, int mode,
                                      float attack, float tau, float vel, Bus b, float panFrom = 0f, float panTo = 0f)
        {
            int i0 = m.At(t);
            int n = (int)(dur * Rate);
            int att = Math.Max(1, (int)(attack * Rate));
            Noise nz = new Noise(m.NextSeed());
            Svf f = new Svf();
            float dk = Synth.Decay(tau), amp = 1f;
            Send s = b.Make(panFrom, vel);
            bool moving = panFrom != panTo;
            int fadeOut = Math.Min(n, (int)(0.01f * Rate));
            for (int k = 0; k < n; k++)
            {
                float x = k / (float)n;
                if ((k & 31) == 0)
                {
                    f.Set(f0 * (float)Math.Pow(f1 / f0, x), q);
                    if (moving) s = b.Make(panFrom + (panTo - panFrom) * x, vel);
                }
                float env;
                if (k < att) env = Synth.Smooth(k / (float)att);
                else { amp *= dk; env = amp; }
                if (k > n - fadeOut) env *= (n - k) / (float)fadeOut;
                float w = nz.Next();
                float y = mode == 1 ? f.Low(w) : mode == 2 ? f.High(w) : f.Band(w) * 1.6f;
                m.Put(i0 + k, y * env, ref s);
            }
        }

        /// <summary>A splash: the impact, the washing body, a low whump, a few bubbles, then droplets.</summary>
        public static void Splash(Mix m, double t, float size, Bus b)
        {
            NoiseShape(m, t, 0.25f, 1100f + 1400f * size, 800f, 0.7f, 1, 0.004f, 0.03f + 0.06f * size, 0.6f, b);
            NoiseShape(m, t + 0.005, 0.4f + 1.2f * size, 1600f, 500f, 0.9f, 0, 0.008f, 0.18f + 0.5f * size, 0.75f, b);
            if (size > 0.4f) Inst.Drum(m, t, Math.Min(1f, 0.7f * size), b, 55f, 30f, 0.04f, 0.18f + 0.15f * size, 300f, 0.02f, 0.3f, 1f);
            // A few bubbles, low and nearly flat in pitch, under the wash. (Loud, steeply rising ones were
            // "bloop-boing" toy sounds, and a porpoising pod strung them into a ball bouncing all run.)
            int bubbles = 3 + (int)(10 * size);
            for (int i = 0; i < bubbles; i++)
            {
                double bt = t + 0.02 + Math.Pow(m.Rng.NextDouble(), 1.8) * (0.25 + 0.6 * size);
                Inst.Bubble(m, bt, m.Range(400f, 1400f) / (0.6f + 0.6f * size), m.Range(0.025f, 0.06f), b.With(1f, m.Range(-0.5f, 0.5f)), m.Range(0.015f, 0.035f), 0.3f);
            }
            // Droplets falling back: tiny ticks of water, not tones.
            int drops = 4 + (int)(18 * size);
            for (int i = 0; i < drops; i++)
                NoiseShape(m, t + 0.12 + m.Range(0f, 0.4f + 0.8f * size), 0.02f, m.Range(2200f, 4200f), 1800f, 1.4f, 0, 0.001f, 0.005f, m.Range(0.05f, 0.14f), b.With(1f, m.Range(-0.7f, 0.7f)));
        }

        /// <summary>A small lap of water against a hull or stone: a soft slosh that swells and drains away
        /// (no pitched bubbles and no hard attack: repeated, those read as a ball bouncing).</summary>
        static void Lap(Mix m, double t, float vel)
        {
            Bus b = new Bus(0.8f, m.Range(-0.6f, 0.6f), 0.2f);
            float f = m.Range(500f, 750f);
            NoiseShape(m, t, 0.45f, f, f * 0.55f, 0.8f, 0, m.Range(0.05f, 0.09f), 0.12f, vel, b);
            NoiseShape(m, t + 0.04, 0.5f, 1800f, 900f, 0.7f, 0, 0.08f, 0.14f, vel * 0.3f, b);   // the wash running back off
        }

        /// <summary>Wood or rope under strain: a rasping tone through a formant.</summary>
        static void Creak(Mix m, double t, float vel)
        {
            float f = m.Range(150f, 210f);
            Inst.Glide(m, t, m.Range(0.5f, 0.9f), new[] { f, f * 1.2f, f * 0.95f }, vel, new Bus(0.7f, m.Range(-0.7f, 0.7f), 0.3f),
                       new[] { 1f, 0.6f, 0.4f, 0.3f, 0.2f }, 0f, 0f, 900f, 0.1f, 0.2f, 0.6f);
        }

        /// <summary>Paper wings: band-passed noise beating at 'rate' Hz.</summary>
        static void Flutter(Mix m, double t, float dur, float rate, float vel, Bus b)
        {
            int i0 = m.At(t);
            int n = (int)(dur * Rate);
            Noise nz = new Noise(m.NextSeed());
            Svf f = new Svf(); f.Set(2200f, 0.8f);
            Send s = b.Make(0f, vel);
            for (int k = 0; k < n; k++)
            {
                float beat = 0.5f + 0.5f * Synth.Sin(k * rate / Rate);
                float env = Synth.Smooth(k / (0.05f * Rate)) * Synth.Smooth((n - k) / (0.2f * Rate));
                m.Put(i0 + k, f.Band(nz.Next()) * beat * beat * beat * env * 2f, ref s);
            }
        }

        static void WhaleSong(Mix m, double t, int variant, float vel = 0.5f)
        {
            m.EchoTime = 0.42f; m.EchoFeedback = 0.3f;
            Bus b = new Bus(0.85f, 0f, 0.8f, 0.2f);
            switch (variant)
            {
                case 0: Inst.Glide(m, t, 4.5f, new[] { 150f, 240f, 320f, 260f, 210f }, vel, b, new[] { 1f, 0.55f, 0.32f, 0.18f, 0.1f, 0.05f }, 0.6f, 15f, 700f, 0.8f, 1.6f); break;
                case 1: Inst.Glide(m, t, 2.6f, new[] { 90f, 110f, 380f, 300f }, vel, b, new[] { 1f, 0.4f, 0.2f, 0.1f }, 0.8f, 10f, 600f, 0.4f, 1f); break;
                default: Inst.Glide(m, t, 3.5f, new[] { 70f, 85f, 78f, 60f }, vel, b, new[] { 1f, 0.7f, 0.5f, 0.35f, 0.2f, 0.12f }, 0.5f, 12f, 450f, 0.6f, 1.4f, 0.5f); break;
            }
        }

        static float[] Thunder(int seed, bool close)
        {
            Mix m = new Mix(5f, 2f, false, seed);
            m.Room = 0.8f;
            if (close)
            {
                NoiseShape(m, 0, 0.3f, 1500f, 1500f, 0.7f, 2, 0.001f, 0.05f, 0.9f, new Bus(0.8f, 0f, 0.3f));
                NoiseShape(m, 0, 0.8f, 3000f, 800f, 0.7f, 1, 0.001f, 0.25f, 0.6f, new Bus(0.8f, 0f, 0.3f));
            }
            int n = m.Length;
            float[] bump = new float[n];
            int count = 14;
            int fadeAt = n - (int)(0.8f * Rate);   // the rumble dies away before the body ends (the hall carries on)
            for (int i = 0; i < count; i++)
            {
                int start = (int)(m.Range(0.05f, 3.5f) * Rate);
                float a = m.Range(0.3f, 1f) * (1f - i / (float)count * 0.5f);
                int att = (int)(m.Range(0.05f, 0.3f) * Rate);
                float dk = Synth.Decay(m.Range(0.3f, 1.2f)), amp = a;
                for (int k = start; k < n; k++)
                {
                    int r = k - start;
                    float e = r < att ? a * Synth.Smooth(r / (float)att) : (amp *= dk);
                    bump[k] += e * (k > fadeAt ? Synth.Smooth((n - k) / (float)(n - fadeAt)) : 1f);
                    if (r > att && amp < 0.001f) break;
                }
            }
            for (int side = 0; side < 2; side++)
            {
                Noise nz = new Noise(seed * 3 + side);
                OnePole lp1 = new OnePole(), lp2 = new OnePole();
                lp1.Set(260f); lp2.Set(260f);
                // Rolls rather than booms: strikes come every few seconds and overlap, and the deep sub under
                // ~70 Hz piled up into a constant weight that made the whole zone louder than its neighbours.
                Svf sub = new Svf(); sub.Set(75f, 0.7f);
                float brown = 0f;
                for (int i = 0; i < n; i++)
                {
                    brown = brown * 0.995f + nz.Next() * 0.05f;
                    float v = sub.High(lp2.Lp(lp1.Lp(brown))) * bump[i] * 6f;
                    if (side == 0) m.PutStereo(i, v, 0f, 1f, 0.3f); else m.PutStereo(i, 0f, v, 1f, 0.3f);
                }
            }
            return Trim(Loudness.Clip(m.Finish()));
        }

        // ------------------------------------------------------------------ seamless noise

        /// <summary>Per-sample filter state for circular noise.</summary>
        public sealed class FilterState
        {
            OnePole a, b, c;
            Svf s;
            float lastHz = -1f;
            public float Lp(float x, float hz) { if (a.a == 0f) a.Set(hz); return a.Lp(x); }
            public float Lp2(float x, float hz) { if (b.a == 0f) { b.Set(hz); c.Set(hz); } return c.Lp(b.Lp(x)); }
            public float High(float x, float hz) { if (lastHz != hz) { s.Set(hz, 0.7f); lastHz = hz; } return s.High(x); }
            public float Band(float x, float hz, float q) { if (lastHz != hz) { s.Set(hz, q); lastHz = hz; } return s.Band(x) * 1.6f; }
        }

        /// <summary>
        /// White noise filtered so that it loops seamlessly: the filter is warmed up on the end of the
        /// sequence before it runs through it, so the last sample flows into the first.
        /// </summary>
        static float[] Circular(int L, int seed, Func<float, FilterState, float> filter)
        {
            Noise nz = new Noise(seed);
            float[] w = new float[L];
            for (int i = 0; i < L; i++) w[i] = nz.Next();
            FilterState st = new FilterState();
            int warm = Math.Min(L, Rate);
            for (int i = L - warm; i < L; i++) filter(w[i], st);
            float[] o = new float[L];
            for (int i = 0; i < L; i++) o[i] = filter(w[i], st);
            return o;
        }

        /// <summary>Circular noise through a resonant band whose centre follows 'env' between lo and hi Hz.</summary>
        static float[] CircularVar(int L, int seed, float[] env, float lo, float hi, float q)
        {
            Noise nz = new Noise(seed);
            float[] w = new float[L];
            for (int i = 0; i < L; i++) w[i] = nz.Next();
            Svf s = new Svf();
            int warm = Math.Min(L, Rate);
            float[] o = new float[L];
            for (int pass = 0; pass < 2; pass++)
            {
                int from = pass == 0 ? L - warm : 0;
                for (int i = from; i < L; i++)
                {
                    if ((i & 31) == 0) s.Set(lo + (hi - lo) * env[i], q);
                    float y = s.Band(w[i]) * 2f;
                    if (pass == 1) o[i] = y;
                }
            }
            return o;
        }

        static void AddLoopNoise(Mix m, int seed, float gain, Func<float, FilterState, float> filter, float[] env)
        {
            float[] l = Circular(m.Length, seed, filter), r = Circular(m.Length, seed + 1, filter);
            for (int i = 0; i < m.Length; i++) m.PutStereo(i, l[i] * env[i], r[i] * env[i], gain, 0.05f);
        }

        /// <summary>A smooth 0..1 swell that repeats exactly over L samples (whole cycles only).</summary>
        static float[] LoopEnv(Random r, int L, int[] cycles, float floor, float pow)
        {
            float[] e = new float[L];
            float[] ph = new float[cycles.Length];
            for (int c = 0; c < cycles.Length; c++) ph[c] = (float)r.NextDouble();
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < L; i++)
            {
                float v = 0f;
                for (int c = 0; c < cycles.Length; c++) v += Synth.Sin(ph[c] + (float)((double)i * cycles[c] / L)) / (c + 1);
                e[i] = v;
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            float span = Math.Max(1e-6f, hi - lo);
            for (int i = 0; i < L; i++) e[i] = floor + (1f - floor) * (float)Math.Pow((e[i] - lo) / span, pow);
            return e;
        }
    }
}
