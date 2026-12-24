// Synth: the small DSP kit the game's music, ambience and sound effects are rendered with.
//
// Everything is plain maths on arrays of floats, so it runs on background threads.
// A Mix is a stereo render target with a dry bus, a reverb send and an echo send. Sounds are
// written into it note by note; Finish() runs the echo and the reverb and returns interleaved
// stereo. A looping Mix folds its tail back onto the start, so reverb and long notes ring across
// the loop point and the loop is seamless.

using System;
using Unity.Collections;

namespace StarlitTides
{
    /// <summary>How a sound is placed: level, pan (-1..1), reverb and echo send.</summary>
    public struct Bus
    {
        public float gain, pan, verb, echo;
        public Bus(float gain, float pan = 0f, float verb = 0.3f, float echo = 0f)
        {
            this.gain = gain; this.pan = pan; this.verb = verb; this.echo = echo;
        }
        public Send Make(float panOffset = 0f, float gainMul = 1f)
        {
            float p = Math.Max(-1f, Math.Min(1f, pan + panOffset));
            double a = (p + 1f) * Math.PI * 0.25;
            float g = gain * gainMul * 1.41421356f;
            Send s;
            s.gl = (float)Math.Cos(a) * g;
            s.gr = (float)Math.Sin(a) * g;
            s.vl = s.gl * verb;
            s.vr = s.gr * verb;
            s.echo = gain * gainMul * echo;
            return s;
        }
        public Bus With(float gainMul, float panOffset = 0f)
        {
            return new Bus(gain * gainMul, Math.Max(-1f, Math.Min(1f, pan + panOffset)), verb, echo);
        }
    }

    public struct Send { public float gl, gr, vl, vr, echo; }

    public struct OnePole
    {
        public float z, a;
        public void Set(float hz) { a = 1f - (float)Math.Exp(-2.0 * Math.PI * Math.Max(5f, hz) / Synth.Rate); }
        public float Lp(float x) { z += a * (x - z); return z; }
        public float Hp(float x) { z += a * (x - z); return x - z; }
    }

    /// <summary>Zero-delay state-variable filter (low, band and high pass from one state).</summary>
    public struct Svf
    {
        float ic1, ic2, a1, a2, a3, k;
        public void Set(float hz, float q)
        {
            double g = Math.Tan(Math.PI * Math.Min(Math.Max(hz, 10f), Synth.Rate * 0.45f) / Synth.Rate);
            k = 1f / Math.Max(0.05f, q);
            a1 = (float)(1.0 / (1.0 + g * (g + k)));
            a2 = (float)(g * a1);
            a3 = (float)(g * a2);
        }
        public float Low(float v0) { float b; return Run(v0, out b); }
        public float Band(float v0) { float b; Run(v0, out b); return b; }
        public float High(float v0) { float b; float l = Run(v0, out b); return v0 - k * b - l; }
        float Run(float v0, out float band)
        {
            float v3 = v0 - ic2;
            float v1 = a1 * ic1 + a2 * v3;
            float v2 = ic2 + a2 * ic1 + a3 * v3;
            ic1 = 2f * v1 - ic1;
            ic2 = 2f * v2 - ic2;
            band = v1;
            return v2;
        }
    }

    /// <summary>Fast white noise (xorshift).</summary>
    public struct Noise
    {
        uint s;
        public Noise(int seed) { s = (uint)(seed * 747796405 + 2891336453) | 1u; }
        public float Next()
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            return s * (2f / 4294967296f) - 1f;
        }
    }

    public static class Synth
    {
        public const int Rate = 32000;
        public const int TableSize = 4096;
        const int TableMask = TableSize - 1;

        public static readonly float[] SineT = Build(h => h == 1 ? 1f : 0f, 1);
        /// <summary>A soft, rounded saw: warm pads and strings.</summary>
        public static readonly float[] SoftSawT = Build(h => (1f / h) / (1f + (h / 7f) * (h / 7f)), 14);
        /// <summary>Odd harmonics, gentle: glassy pads and flutes.</summary>
        public static readonly float[] TriT = Build(h => (h % 2 == 1) ? 1f / (h * h) : 0f, 9);
        /// <summary>Organ-like glass: a few bright partials.</summary>
        public static readonly float[] GlassT = Build(h => h == 1 ? 1f : h == 2 ? 0.42f : h == 3 ? 0.18f : h == 4 ? 0.1f : h == 6 ? 0.04f : 0f, 6);
        /// <summary>Soft and round (harmonics fall off as 1/h^2): warm pads.</summary>
        public static readonly float[] SoftT = Build(h => 1f / (h * h), 8);
        /// <summary>Round and dark: bass and drones.</summary>
        public static readonly float[] WarmT = Build(h => (1f / (h * h * 0.7f + 0.3f)) * (h % 2 == 0 ? 0.6f : 1f), 8);

        public static float[] Build(Func<int, float> amp, int harmonics)
        {
            float[] t = new float[TableSize];
            double peak = 0;
            for (int h = 1; h <= harmonics; h++)
            {
                float a = amp(h);
                if (a == 0f) continue;
                for (int i = 0; i < TableSize; i++) t[i] += a * (float)Math.Sin(2.0 * Math.PI * h * i / TableSize);
            }
            for (int i = 0; i < TableSize; i++) peak = Math.Max(peak, Math.Abs(t[i]));
            if (peak > 0) for (int i = 0; i < TableSize; i++) t[i] = (float)(t[i] / peak);
            return t;
        }

        /// <summary>Table lookup, phase in cycles (any value).</summary>
        public static float Lookup(float[] t, float phase)
        {
            phase -= (float)Math.Floor(phase);
            float x = phase * TableSize;
            int i = (int)x;
            float f = x - i;
            i &= TableMask;
            return t[i] + (t[(i + 1) & TableMask] - t[i]) * f;
        }

        public static float Sin(float phase) { return Lookup(SineT, phase); }

        /// <summary>Sine for a phase already in 0..1 (no wrap: the oscillators keep their phase there).</summary>
        public static float SinFast(float phase)
        {
            float x = phase * TableSize;
            int i = (int)x;
            float f = x - i;
            i &= TableMask;
            return SineT[i] + (SineT[(i + 1) & TableMask] - SineT[i]) * f;
        }

        /// <summary>Lookup for a phase already in 0..1.</summary>
        public static float LookupFast(float[] t, float phase)
        {
            float x = phase * TableSize;
            int i = (int)x;
            float f = x - i;
            i &= TableMask;
            return t[i] + (t[(i + 1) & TableMask] - t[i]) * f;
        }

        public static float Hz(float midi) { return 440f * (float)Math.Pow(2.0, (midi - 69f) / 12.0); }

        /// <summary>Per-sample multiplier for an exponential decay with time constant 'tau' seconds.</summary>
        public static float Decay(float tau) { return (float)Math.Exp(-1.0 / (Math.Max(1e-4f, tau) * Rate)); }

        public static float Smooth(float x) { x = x < 0f ? 0f : x > 1f ? 1f : x; return x * x * (3f - 2f * x); }

        /// <summary>Gain that brings the stems' sum to a loudness and keeps its peak under 'ceiling'.</summary>
        public static float MasterGain(float targetRms, float ceiling, params float[][] stems)
        {
            int n = 0;
            foreach (float[] s in stems) if (s != null) n = Math.Max(n, s.Length);
            double sum = 0; float peak = 1e-6f;
            for (int i = 0; i < n; i++)
            {
                float v = 0f;
                foreach (float[] s in stems) if (s != null && i < s.Length) v += s[i];
                sum += v * v;
                peak = Math.Max(peak, Math.Abs(v));
            }
            float rms = (float)Math.Sqrt(sum / Math.Max(1, n)) + 1e-6f;
            return Math.Min(targetRms / rms, ceiling / peak * 1.25f);
        }

        /// <summary>Applies a gain and a soft knee so peaks round off instead of clipping.</summary>
        public static void Finalise(float[] s, float gain)
        {
            if (s == null) return;
            for (int i = 0; i < s.Length; i++)
            {
                float v = s[i] * gain;
                float a = Math.Abs(v);
                if (a > 0.6f) v = Math.Sign(v) * (0.6f + 0.38f * (float)Math.Tanh((a - 0.6f) / 0.38f));
                s[i] = v;
            }
        }

        /// <summary>Scales a one-shot so its peak is 'peak' (with the soft knee).</summary>
        public static float[] Peak(float[] s, float peak = 0.9f)
        {
            float p = 1e-6f;
            for (int i = 0; i < s.Length; i++) p = Math.Max(p, Math.Abs(s[i]));
            Finalise(s, peak / p);
            return s;
        }

        /// <summary>
        /// Presence and air for a rendered stereo piece. The instruments are voiced dark and the hall
        /// darker still, which left the top of the spectrum falling off a cliff above 1 kHz (a blanket
        /// over everything). This tilts it back up the way a mastering EQ would: a broad shelf from
        /// ~1.2 kHz ('presence') and a second from ~3 kHz ('air'), plus a touch of harmonic excitement
        /// (the upper band softly saturated, only its new overtones kept) so bells and tines get a
        /// sheen. Loops warm the filters on their own end first, so the seam stays clean.
        /// </summary>
        public static void Air(float[] s, float presence, float air, float excite, bool loop)
        {
            if (s == null || s.Length < 4) return;
            int frames = s.Length / 2;
            for (int c = 0; c < 2; c++)
            {
                OnePole p1 = new OnePole(), a1 = new OnePole(), e1 = new OnePole(), e2 = new OnePole();
                p1.Set(1200f); a1.Set(3000f); e1.Set(4000f); e2.a = e1.a;
                int warm = loop ? Math.Min(frames, 512) : 0;
                for (int i = frames - warm; i < frames; i++)
                {
                    float x = s[i * 2 + c];
                    float hp = p1.Hp(x); a1.Hp(x);
                    e2.Hp(e1.Hp((float)Math.Tanh(hp * 5f) * 0.2f));
                }
                for (int i = 0; i < frames; i++)
                {
                    float x = s[i * 2 + c];
                    float hp = p1.Hp(x);
                    float ha = a1.Hp(x);
                    float e = e2.Hp(e1.Hp((float)Math.Tanh(hp * 5f) * 0.2f));
                    s[i * 2 + c] = x + presence * hp + air * ha + excite * e;
                }
            }
        }

        /// <summary>Freeverb-style stereo reverb: eight damped combs and four allpasses per side.</summary>
        public static void Reverb(NativeArray<float> inL, NativeArray<float> inR, NativeArray<float> outL, NativeArray<float> outR, int frames,
                                  float room, float damp, float wet, float preDelay, float tone)
        {
            float scale = Rate / 44100f;
            int[] combT = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
            int[] apT = { 556, 441, 341, 225 };
            const int spread = 23;
            float fb = room * 0.28f + 0.7f;
            float d1 = damp * 0.4f, d2 = 1f - d1;
            var cL = new float[8][]; var cR = new float[8][];
            var fL = new float[8]; var fR = new float[8];
            var ciL = new int[8]; var ciR = new int[8];
            for (int c = 0; c < 8; c++) { cL[c] = new float[(int)(combT[c] * scale)]; cR[c] = new float[(int)((combT[c] + spread) * scale)]; }
            var aL = new float[4][]; var aR = new float[4][];
            var aiL = new int[4]; var aiR = new int[4];
            for (int a = 0; a < 4; a++) { aL[a] = new float[(int)(apT[a] * scale)]; aR[a] = new float[(int)((apT[a] + spread) * scale)]; }
            int pd = Math.Max(1, (int)(preDelay * Rate));
            var pre = new float[pd];
            int pi = 0;
            OnePole toneLp = new OnePole(); toneLp.Set(tone);
            OnePole lowCut = new OnePole(); lowCut.Set(120f);
            const float gainIn = 0.015f;
            for (int i = 0; i < frames; i++)
            {
                float x = pre[pi];
                pre[pi] = (inL[i] + inR[i]);
                if (++pi == pd) pi = 0;
                x = lowCut.Hp(toneLp.Lp(x)) * gainIn;
                float accL = 0f, accR = 0f;
                for (int c = 0; c < 8; c++)
                {
                    float[] b = cL[c]; int k = ciL[c];
                    float y = b[k];
                    fL[c] = y * d2 + fL[c] * d1;
                    b[k] = x + fL[c] * fb;
                    ciL[c] = ++k == b.Length ? 0 : k;
                    accL += y;

                    b = cR[c]; k = ciR[c];
                    y = b[k];
                    fR[c] = y * d2 + fR[c] * d1;
                    b[k] = x + fR[c] * fb;
                    ciR[c] = ++k == b.Length ? 0 : k;
                    accR += y;
                }
                for (int a = 0; a < 4; a++)
                {
                    float[] b = aL[a]; int k = aiL[a];
                    float bo = b[k];
                    float o = -accL + bo;
                    b[k] = accL + bo * 0.5f;
                    aiL[a] = ++k == b.Length ? 0 : k;
                    accL = o;

                    b = aR[a]; k = aiR[a];
                    bo = b[k];
                    o = -accR + bo;
                    b[k] = accR + bo * 0.5f;
                    aiR[a] = ++k == b.Length ? 0 : k;
                    accR = o;
                }
                outL[i] += accL * wet;
                outR[i] += accR * wet;
            }
        }
    }

    /// <summary>A stereo render target with reverb and echo sends.</summary>
    public sealed class Mix
    {
        public readonly int Length;     // frames that repeat (the loop) or the one-shot's body
        public readonly int Frames;     // Length plus the tail
        public readonly bool Loop;
        // Outside the managed heap: a piece takes about ten of these, several megabytes each. As plain arrays each
        // one set off a garbage collection, and those stop the whole game (20 ms at every new zone).
        NativeArray<float> L, R, VL, VR, E;
        public readonly Random Rng;
        int seedCounter;
        bool anyEcho;

        public float Room = 0.86f, Damp = 0.5f, Wet = 1.0f, PreDelay = 0.025f, VerbTone = 4000f;
        /// <summary>A gentle two-pole low-pass over the whole mix: nothing glassy or hissy gets through.</summary>
        public float Warmth = 7000f;
        public float EchoTime = 0.375f, EchoFeedback = 0.38f, EchoTone = 3200f;

        public Mix(float seconds, float tail, bool loop, int seed)
        {
            Length = (int)(seconds * Synth.Rate);
            Frames = Length + (int)(tail * Synth.Rate);
            Loop = loop;
            L = Buffer(); R = Buffer();
            VL = Buffer(); VR = Buffer();
            E = Buffer();
            Rng = new Random(seed);
            seedCounter = seed * 7919;
        }

        NativeArray<float> Buffer() { return new NativeArray<float>(Frames, Allocator.Persistent); }   // (all zeros)

        public float Seconds { get { return Length / (float)Synth.Rate; } }
        public int At(double seconds) { return (int)Math.Round(seconds * Synth.Rate); }
        public int NextSeed() { return ++seedCounter; }
        public float Range(float a, float b) { return a + (float)Rng.NextDouble() * (b - a); }
        public bool Chance(float p) { return Rng.NextDouble() < p; }

        public void Put(int i, float s, ref Send d)
        {
            if (i < 0 && Loop) i += Length;   // a note nudged before the loop start rings at its end
            if ((uint)i >= (uint)Frames) return;
            L[i] += s * d.gl; R[i] += s * d.gr;
            VL[i] += s * d.vl; VR[i] += s * d.vr;
            if (d.echo != 0f) { E[i] += s * d.echo; anyEcho = true; }
        }

        /// <summary>Writes a different signal to each side (stereo textures).</summary>
        public void PutStereo(int i, float l, float r, float gain, float verb)
        {
            if ((uint)i >= (uint)Frames) return;
            L[i] += l * gain; R[i] += r * gain;
            VL[i] += l * gain * verb; VR[i] += r * gain * verb;
        }

        /// <summary>Runs echo and reverb, folds a loop's tail onto its start, returns interleaved stereo.
        /// Call it once: it frees the mix's buffers.</summary>
        public float[] Finish()
        {
            if (anyEcho)
            {
                int d = Math.Max(1, (int)(EchoTime * Synth.Rate));
                float[] bl = new float[d], br = new float[d];
                OnePole lpL = new OnePole(), lpR = new OnePole();
                lpL.Set(EchoTone); lpR.Set(EchoTone);
                int k = 0;
                for (int i = 0; i < Frames; i++)
                {
                    float oL = bl[k], oR = br[k];
                    bl[k] = lpL.Lp(E[i] + oR * EchoFeedback);   // ping-pong: left feeds right
                    br[k] = lpR.Lp(oL * EchoFeedback);
                    if (++k == d) k = 0;
                    L[i] += oL; R[i] += oR;
                    VL[i] += oL * 0.6f; VR[i] += oR * 0.6f;
                }
            }
            Synth.Reverb(VL, VR, L, R, Frames, Room, Damp, Wet, PreDelay, VerbTone);

            OnePole hpL = new OnePole(), hpR = new OnePole();
            hpL.Set(28f); hpR.Set(28f);
            OnePole w1L = new OnePole(), w2L = new OnePole(), w1R = new OnePole(), w2R = new OnePole();
            w1L.Set(Warmth); w2L.a = w1R.a = w2R.a = w1L.a;
            int n = Loop ? Length : Frames;
            float[] o = new float[n * 2];
            for (int i = 0; i < Frames; i++)
            {
                int j = Loop ? i % Length : i;
                o[j * 2] += hpL.Hp(w2L.Lp(w1L.Lp(L[i])));
                o[j * 2 + 1] += hpR.Hp(w2R.Lp(w1R.Lp(R[i])));
            }
            L.Dispose(); R.Dispose(); VL.Dispose(); VR.Dispose(); E.Dispose();
            return o;
        }
    }
}
