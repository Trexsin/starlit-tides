// Loudness: every rendered sound is levelled by how loud it SOUNDS, not by its highest peak.
//
// Peak-normalising made a soft bell (low crest) 10 dB louder than a rock hit (one sharp spike, little
// body), and a zone's ambience up to 8 dB louder than another's. Here each one-shot is set so its
// loudest 400 ms (the "short-term loudness" window of EBU R128 / ITU-R BS.1770) sits at ClipRef, and
// each loop so its average sits at LoopRef. Bass counts less (as it does to the ear): the measurement
// runs through a 40 Hz high-pass and a +4 dB lift above ~1.6 kHz, a simple stand-in for the
// standard's K-weighting. A sharp transient that would then pass the ceiling is rounded off by a soft
// knee rather than turned down, so the body of the sound keeps its level.
// After this, the AudioManager's mix table alone decides how loud each sound is in the game.
//
// Pure maths: safe on a background thread.

using System;

namespace StarlitTides
{
    public static class Loudness
    {
        /// <summary>Short-term (400 ms) loudness every one-shot is set to, dB of full scale.</summary>
        public const float ClipRef = -15f;
        /// <summary>Average loudness every ambience loop is set to.</summary>
        public const float LoopRef = -20f;
        const float Ceiling = 0.97f, Knee = 0.62f;

        /// <summary>The weighted signal (mono sum of interleaved stereo) the meters read: close to the
        /// BS.1770 K-weighting (a high-pass that only drops the deep sub, and +4 dB above ~1.6 kHz).</summary>
        static float[] Weighted(float[] s)
        {
            int frames = s.Length / 2;
            float[] w = new float[frames];
            OnePole hp1 = new OnePole(), hp2 = new OnePole(), shelf = new OnePole();
            hp1.Set(40f); hp2.Set(40f); shelf.Set(1600f);
            for (int i = 0; i < frames; i++)
            {
                float x = 0.5f * (s[2 * i] + s[2 * i + 1]);
                x = hp2.Hp(hp1.Hp(x));
                w[i] = x + 0.58f * (x - shelf.Lp(x));   // high shelf, +4 dB
            }
            return w;
        }

        /// <summary>Loudest 400 ms window, dB.</summary>
        public static float ShortTermMax(float[] s)
        {
            float[] w = Weighted(s);
            // A sound shorter than the window is measured over its own length (it is heard as a whole).
            int win = Math.Max(1, Math.Min(w.Length, (int)(0.4f * Synth.Rate)));
            double sum = 0, best = 0;
            for (int i = 0; i < w.Length; i++)
            {
                sum += w[i] * w[i];
                if (i >= win) sum -= w[i - win] * w[i - win];
                double ms = sum / win;
                if (ms > best) best = ms;
            }
            return (float)(10.0 * Math.Log10(best + 1e-12));
        }

        /// <summary>Average loudness, dB.</summary>
        public static float Average(float[] s)
        {
            float[] w = Weighted(s);
            double sum = 0;
            for (int i = 0; i < w.Length; i++) sum += w[i] * w[i];
            return (float)(10.0 * Math.Log10(sum / Math.Max(1, w.Length) + 1e-12));
        }

        /// <summary>Sets a one-shot's short-term loudness to ClipRef (in place) and returns it.</summary>
        public static float[] Clip(float[] s) { return Scale(s, ClipRef - ShortTermMax(s)); }

        /// <summary>Sets a loop's average loudness to LoopRef (in place) and returns it.</summary>
        public static float[] Loop(float[] s) { return Scale(s, LoopRef - Average(s)); }

        static float[] Scale(float[] s, float db)
        {
            if (s == null || s.Length == 0) return s;
            float g = (float)Math.Pow(10.0, Math.Max(-40f, Math.Min(30f, db)) / 20.0);
            for (int i = 0; i < s.Length; i++)
            {
                float y = s[i] * g, a = Math.Abs(y);
                if (a > Knee)   // round off only what would pass the ceiling
                {
                    a = Knee + (Ceiling - Knee) * (float)Math.Tanh((a - Knee) / (Ceiling - Knee));
                    y = y < 0f ? -a : a;
                }
                s[i] = y;
            }
            return s;
        }
    }
}
