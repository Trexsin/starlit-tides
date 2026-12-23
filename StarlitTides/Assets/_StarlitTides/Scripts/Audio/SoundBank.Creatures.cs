// SoundBank.Creatures: whale, orca and dolphin voices, modelled on what they really sound like.
//
//   Humpback whales sing in units (long harmonic moans, rising "whoops", high wavering cries, pulsed
//   grunts) strung into phrases, and repeat a theme with small changes. Heard through a lot of water.
//   Orcas make pulsed calls: a train of clicks so fast it buzzes, its rate (the pitch) jumping and
//   sweeping, nasal and metallic, often with a faint high whistle riding on top (biphonation). They
//   also whistle and click to find their way.
//   Dolphins are heard by their blow: a sharp, wet chuff as they break the surface and a quick gulp
//   of air (their whistles, synthesised, only ever sounded like a toy slide whistle).
//   All three blow when they surface: a whale's is a roar of air and spray, a dolphin's a sharp chuff.
//
// Every take is generated from its own seed, so there are many different calls; the AudioManager deals
// them out without repeats, lets a pod call when it is sighted and then only now and then, and has
// other members of the pod answer.

using System;

namespace StarlitTides
{
    public static partial class SoundBank
    {
        static void CreatureEffects(Action<string, float[]> add, ref int seed)
        {
            // ---- humpback whales: phrases of 2-4 units
            for (int v = 0; v < 8; v++)
            {
                int take = v;
                add("whale_song", Shot(4.2f, 1f, ++seed, m => HumpbackPhrase(m, take), 0.9f, 0.95f));
            }

            // ---- orcas
            for (int v = 0; v < 9; v++)
            {
                int take = v;
                add("orca", Shot(1.5f, 0.8f, ++seed, m => OrcaCall(m, take), 0.9f, 0.8f));
            }
            for (int v = 0; v < 3; v++)
                add("orca_clicks", Shot(1.4f, 0.4f, ++seed, m =>
                {
                    m.Warmth = 7000f;
                    Clicks(m, 0, 18 + m.Rng.Next(14), m.Range(0.07f, 0.1f), m.Range(0.02f, 0.035f), m.Range(2600f, 3400f), 0.6f, new Bus(0.7f, m.Range(-0.3f, 0.3f), 0.4f));
                }, 0.9f, 0.6f));

            // ---- dolphins: the sharp "pff-chh" of a blow as one breaks the surface, then the quick gulp of air.
            // (Synthesised whistles came out as a toy slide whistle, so dolphins are heard by their breath.)
            for (int v = 0; v < 5; v++)
                add("dolphin_blow", Shot(0.55f, 0.3f, ++seed, m => DolphinBlow(m), 0.9f, 0.45f));

            // ---- breaths: two big whale blows, two orca blows, two dolphin chuffs (the Breath cue picks any)
            for (int v = 0; v < 6; v++)
            {
                int size = v / 2;   // 0 whale, 1 orca, 2 dolphin
                add("breath", Shot(size == 0 ? 1.6f : size == 1 ? 1f : 0.5f, 0.5f, ++seed, m => Blow(m, size), 0.9f, 0.6f));
            }
        }

        // ================================================================== whales

        static void HumpbackPhrase(Mix m, int take)
        {
            m.Warmth = 6800f;   // far off through water: the top is softened, but the voice still carries over the music
            m.EchoTime = m.Range(0.38f, 0.55f); m.EchoFeedback = 0.32f;
            Bus b = new Bus(0.85f, m.Range(-0.3f, 0.3f), 0.75f, 0.18f);
            double t = 0;
            int units = 2 + m.Rng.Next(3);
            int theme = m.Rng.Next(5);              // the unit the phrase keeps coming back to
            float key = m.Range(0.85f, 1.15f);
            for (int u = 0; u < units && t < 2.3; u++)
            {
                int kind = (u % 2 == 0) ? theme : m.Rng.Next(5);
                t += HumpbackUnit(m, t, kind, key * m.Range(0.96f, 1.04f), b) + m.Range(0.12f, 0.5f);
            }
        }

        /// <summary>One unit of a humpback song; returns its length in seconds.</summary>
        static float HumpbackUnit(Mix m, double t, int kind, float k, Bus b)
        {
            float f, d;
            float[] hz;
            float[] harm;
            float formant, vibHz = 0f, vibC = 0f, att, rel;
            switch (kind)
            {
                case 0:   // the long moan: low and rich, sliding up and settling
                    f = m.Range(150f, 240f) * k; d = m.Range(1.4f, 2.1f);
                    hz = new[] { f, f * m.Range(1.25f, 1.45f), f * m.Range(1.08f, 1.2f) };
                    harm = new[] { 1f, 0.7f, 0.5f, 0.35f, 0.22f, 0.12f };
                    formant = m.Range(700f, 1000f); vibHz = m.Range(0.3f, 0.6f); vibC = 10f; att = 0.35f; rel = 0.6f;
                    break;
                case 1:   // the whoop: a smooth upsweep that blooms at the top
                    f = m.Range(170f, 230f) * k; d = m.Range(0.7f, 1f);
                    hz = new[] { f, f * 1.5f, f * 3.2f, f * 3.5f };
                    harm = new[] { 1f, 0.45f, 0.2f, 0.08f };
                    formant = 900f; att = 0.12f; rel = 0.3f;
                    break;
                case 2:   // the cry: high, tonal, wavering, like a far voice
                    f = m.Range(650f, 950f) * k; d = m.Range(1.2f, 1.8f);
                    hz = new[] { f * 0.92f, f * 1.12f, f, f * 1.16f, f * 0.88f };
                    harm = new[] { 1f, 0.28f, 0.08f };
                    formant = 1300f; vibHz = m.Range(4.5f, 6f); vibC = 22f; att = 0.2f; rel = 0.5f;
                    break;
                case 3:   // the groan: a slow fall into the deep
                    f = m.Range(260f, 380f) * k; d = m.Range(1.2f, 1.7f);
                    hz = new[] { f, f * 0.9f, f * 0.55f, f * 0.42f };
                    harm = new[] { 1f, 0.65f, 0.45f, 0.3f, 0.15f };
                    formant = 800f; vibHz = 0.5f; vibC = 8f; att = 0.25f; rel = 0.6f;
                    break;
                default:  // the call-and-echo: a rise and a softer answer a fifth below
                    f = m.Range(300f, 420f) * k; d = m.Range(1f, 1.4f);
                    hz = new[] { f * 0.8f, f, f * 1.05f, f * 0.95f };
                    harm = new[] { 1f, 0.4f, 0.18f, 0.08f };
                    formant = 800f; vibHz = 5f; vibC = 12f; att = 0.15f; rel = 0.45f;
                    float[] low = new float[hz.Length];
                    for (int i = 0; i < low.Length; i++) low[i] = hz[i] * 0.667f;
                    Inst.Glide(m, t + d * 0.55, d * 0.8f, low, 0.22f, b, harm, vibHz, vibC, formant * 0.8f, att, rel);
                    break;
            }
            Inst.Glide(m, t, d, hz, 0.42f, b, harm, vibHz, vibC, formant, att, rel);
            // A second voice a few cents off: the slow beating of a real throat, never a clean oscillator.
            float[] near = new float[hz.Length];
            for (int i = 0; i < near.Length; i++) near[i] = hz[i] * 1.006f;
            Inst.Glide(m, t + 0.02, d, near, 0.18f, b.With(1f, 0.2f), harm, vibHz * 1.1f, vibC, formant, att, rel);
            return d;
        }

        // ================================================================== orcas

        static void OrcaCall(Mix m, int take)
        {
            m.Warmth = 7500f;
            m.EchoTime = 0.26f; m.EchoFeedback = 0.28f;
            Bus b = new Bus(0.8f, m.Range(-0.25f, 0.25f), 0.55f, 0.14f);
            float k = m.Range(0.85f, 1.12f);
            float formant = m.Range(1000f, 1450f);
            float[] contour;
            float d;
            switch (take % 5)
            {
                case 0: d = m.Range(0.8f, 1.1f); contour = new[] { 620f, 1250f, 1320f, 1150f, 560f }; break;     // "wee-ooo": up, hold, a long fall
                case 1: d = m.Range(0.6f, 0.85f); contour = new[] { 1500f, 1400f, 1000f, 760f }; break;          // a falling scream
                case 2: d = m.Range(0.5f, 0.7f); contour = new[] { 700f, 1100f, 1050f, 1350f }; break;           // a rising question
                case 3: d = m.Range(0.9f, 1.2f); contour = new[] { 520f, 540f, 1000f, 1020f, 760f, 740f }; break; // stepped: plateaus with jumps
                default: d = m.Range(0.7f, 1f); contour = new[] { 900f, 1200f, 900f, 1250f, 820f }; break;        // a wavering call
            }
            for (int i = 0; i < contour.Length; i++) contour[i] *= k;
            // The voice: harmonically rich, as a fast pulse train is, shaped by the head's resonance.
            Inst.Glide(m, 0, d, contour, 0.4f, b, new[] { 1f, 0.5f, 0.28f, 0.15f, 0.07f }, m.Range(5f, 8f), 12f, formant, 0.05f, 0.18f);
            // The nasal grit underneath: the same contour as actual pulses, quieter.
            PulseCall(m, 0, d, contour, formant, formant * 2.1f, 0.22f, b, 0.02f, 0.05f, 0.18f, 0.4f);
            // Biphonation: a thin, high whistle riding over many calls.
            if (m.Chance(0.5f))
            {
                float h = m.Range(4200f, 5600f);
                Inst.Glide(m, 0.06, d * 0.8f, new[] { h, h * 1.2f, h * 1.08f }, 0.05f, b.With(0.8f), new[] { 1f }, 0f, 0f, 0f, 0.1f, 0.15f);
            }
            // Sometimes a short pure whistle after the call.
            if (take >= 5 && m.Chance(0.6f))
            {
                float w = m.Range(2400f, 3400f);
                Inst.Glide(m, d + 0.12, 0.45f, new[] { w, w * 1.25f, w * 0.92f }, 0.14f, b, new[] { 1f, 0.08f }, 0f, 0f, 0f, 0.05f, 0.12f);
            }
        }

        // ================================================================== dolphins

        static void DolphinBlow(Mix m)
        {
            m.Warmth = 9000f;
            Bus b = new Bus(0.8f, m.Range(-0.25f, 0.25f), 0.3f);
            float tone = m.Range(0.85f, 1.15f);
            // The blowhole pops open: a short, wet burst of air.
            NoiseShape(m, 0, 0.16f, 2600f * tone, 1300f * tone, 0.9f, 0, 0.002f, m.Range(0.05f, 0.07f), 0.9f, b);
            // The breath itself, rushing out and dying away.
            NoiseShape(m, 0.005, 0.26f, 1300f * tone, 650f * tone, 0.7f, 1, 0.006f, m.Range(0.07f, 0.1f), 0.55f, b);
            // A spatter of spray off the blowhole.
            for (int i = 0; i < 4 + m.Rng.Next(4); i++)
                NoiseShape(m, m.Range(0.02f, 0.2f), 0.012f, m.Range(3000f, 5000f), 2500f, 1.5f, 0, 0.0008f, 0.004f, m.Range(0.08f, 0.18f), b.With(1f, m.Range(-0.4f, 0.4f)));
            // The quick gulp of air before it dives again.
            NoiseShape(m, m.Range(0.24f, 0.32f), 0.12f, 800f * tone, 1700f * tone, 0.9f, 0, 0.04f, 0.04f, 0.32f, b);
        }

        // ================================================================== shared voices

        /// <summary>
        /// A pulsed call: impulses at 'rate' Hz (a contour) rung through two formant resonances. Slow rates
        /// sound like a creak or a grunt; fast ones blur into a buzzing, nasal tone whose pitch is the rate.
        /// </summary>
        static void PulseCall(Mix m, double t, float dur, float[] rate, float f1, float f2, float vel, Bus b,
                              float jitter = 0.03f, float attack = 0.03f, float release = 0.08f, float bright = 0.5f)
        {
            int i0 = m.At(t);
            int n = (int)(dur * Rate);
            Send s = b.Make(0f, vel);
            Svf r1 = new Svf(), r2 = new Svf();
            OnePole hp = new OnePole(); hp.Set(180f);
            OnePole soft = new OnePole(); soft.Set(5500f);   // a pulse of flesh, not a digital spike
            Noise nz = new Noise(m.NextSeed());
            int att = Math.Max(1, (int)(attack * Rate)), rel = Math.Max(1, (int)(release * Rate));
            int P = rate.Length;
            float ph = 0f, r0 = rate[0];
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)n * (P - 1);
                int i = Math.Min(P - 2, (int)pos);
                float r = rate[i] + (rate[i + 1] - rate[i]) * Synth.Smooth(pos - i);
                if ((k & 31) == 0)
                {
                    float track = (float)Math.Pow(r / r0, 0.3);   // the mouth shape follows the pitch a little
                    r1.Set(f1 * track, 3.5f); r2.Set(f2 * track, 5f);
                }
                ph += r / Rate;
                float x = 0f;
                if (ph >= 1f) { ph -= 1f; x = 1f; ph += jitter * nz.Next(); }
                x = soft.Lp(x * 6f);
                float y = r1.Band(x) + bright * r2.Band(x);
                float env = Synth.Smooth(k / (float)att) * Synth.Smooth((n - k) / (float)rel);
                m.Put(i0 + k, hp.Hp(y) * env * 4f, ref s);
            }
        }

        /// <summary>An echolocation click train: the gap eases from startGap to endGap.</summary>
        static void Clicks(Mix m, double t, int count, float startGap, float endGap, float hz, float vel, Bus b)
        {
            double tt = t;
            for (int i = 0; i < count; i++)
            {
                float x = count > 1 ? i / (float)(count - 1) : 0f;
                NoiseShape(m, tt, 0.006f, hz, hz * 0.85f, 1.4f, 0, 0.0006f, 0.0014f, vel * m.Range(0.6f, 1f), b);   // rounded ticks, not digital spikes
                tt += startGap * Math.Pow(endGap / startGap, x);
            }
        }

        /// <summary>A blow at the surface. size 0 = a whale's roar of air and spray, 1 = an orca's, 2 = a dolphin's chuff.</summary>
        static void Blow(Mix m, int size)
        {
            float s = size == 0 ? 1f : size == 1 ? 0.6f : 0.3f;
            Bus b = new Bus(0.8f, m.Range(-0.2f, 0.2f), 0.3f);
            // The exhale: a burst, then a rushing column of air.
            NoiseShape(m, 0, 0.08f + 0.1f * s, 2500f, 1500f, 0.7f, 1, 0.003f, 0.04f, 0.9f, b);
            NoiseShape(m, 0.01, 0.3f + 0.9f * s, 900f + 500f * (1f - s), 500f, 0.7f, 0, 0.02f, 0.12f + 0.4f * s, 0.8f, b);
            NoiseShape(m, 0.01, 0.25f + 0.7f * s, 220f + 200f * (1f - s), 220f, 0.7f, 1, 0.03f, 0.1f + 0.3f * s, 0.45f * s + 0.1f, b);
            // Spray falling back (the big ones).
            if (size < 2)
                for (int i = 0; i < (int)(14 * s); i++)
                    Inst.Bubble(m, 0.2 + m.Range(0f, 0.6f * s), m.Range(1400f, 3000f), m.Range(0.03f, 0.07f), b.With(1f, m.Range(-0.5f, 0.5f)), m.Range(0.01f, 0.02f), 0.6f);
            // The quick inhale after.
            float gap = 0.35f + 0.6f * s;
            NoiseShape(m, gap, 0.15f + 0.25f * s, 1200f, 2200f, 0.8f, 0, 0.08f * s + 0.03f, 0.08f, 0.35f, b);
        }
    }
}
