// Instruments: the voices the music and sound effects are played on, all synthesised.
//
// Pad() is a general subtractive voice (pads, strings, brass, drones, choir); Modal() rings a set of
// decaying partials (harp, music box, kalimba, marimba, glass bells, temple bells, wood); the rest are
// percussion and water textures. Every voice writes into a Mix through a Bus.

using System;

namespace StarlitTides
{
    public delegate void Pluck(Mix m, double t, float midi, float vel, Bus b);
    public delegate void Held(Mix m, double t, float dur, float midi, float vel, Bus b);
    public delegate void Hit(Mix m, double t, float vel, Bus b);

    public struct PadStyle
    {
        public float[] table;
        public int voices;
        public float detune, attack, release, bright, bloom;
        public float wobbleHz, wobble, tremHz, trem, vibHz, vibCents;
    }

    public static class Inst
    {
        const int Rate = Synth.Rate;

        // ------------------------------------------------------------------ presets

        public static readonly PadStyle WarmPad = new PadStyle { table = Synth.SoftT, voices = 3, detune = 7f, attack = 2.4f, release = 3.4f, bright = 2.2f, bloom = 0.45f, wobbleHz = 0.08f, wobble = 0.22f, vibHz = 0.25f, vibCents = 3f };
        public static readonly PadStyle GlassPad = new PadStyle { table = Synth.TriT, voices = 3, detune = 9f, attack = 2.6f, release = 3.6f, bright = 3.2f, bloom = 0.5f, wobbleHz = 0.06f, wobble = 0.45f, vibHz = 0.2f, vibCents = 4f };
        public static readonly PadStyle DarkPad = new PadStyle { table = Synth.SoftT, voices = 3, detune = 10f, attack = 2.5f, release = 3f, bright = 1.8f, bloom = 0.5f, wobbleHz = 0.05f, wobble = 0.3f, vibHz = 0.2f, vibCents = 3f };
        public static readonly PadStyle Harmonica = new PadStyle { table = Synth.GlassT, voices = 2, detune = 4f, attack = 1.8f, release = 3f, bright = 4.5f, bloom = 0.3f, tremHz = 3.2f, trem = 0.18f, vibHz = 0.3f, vibCents = 2f };
        public static readonly PadStyle Drone = new PadStyle { table = Synth.SoftSawT, voices = 2, detune = 4f, attack = 2f, release = 2.5f, bright = 3.2f, bloom = 0.4f, vibHz = 4.6f, vibCents = 5f };
        public static readonly PadStyle Spiccato = new PadStyle { table = Synth.SoftSawT, voices = 2, detune = 6f, attack = 0.02f, release = 0.16f, bright = 3.2f, bloom = 0.3f };
        public static readonly PadStyle StringsLong = new PadStyle { table = Synth.SoftSawT, voices = 2, detune = 6f, attack = 0.7f, release = 1.2f, bright = 3.5f, bloom = 0.4f, vibHz = 5.3f, vibCents = 6f };
        public static readonly PadStyle StringsTrem = new PadStyle { table = Synth.SoftSawT, voices = 2, detune = 6f, attack = 0.9f, release = 1.2f, bright = 3.2f, bloom = 0.4f, tremHz = 11f, trem = 0.45f, vibHz = 5.1f, vibCents = 5f };
        public static readonly PadStyle Brass = new PadStyle { table = Synth.SoftSawT, voices = 2, detune = 5f, attack = 0.45f, release = 0.6f, bright = 4.2f, bloom = 0.8f, vibHz = 5f, vibCents = 4f };
        public static readonly PadStyle SubBass = new PadStyle { table = Synth.WarmT, voices = 1, attack = 0.04f, release = 0.35f, bright = 3f, bloom = 0.2f };

        static readonly float[] MusicBoxR = { 1f, 3f, 5.93f, 2f }, MusicBoxA = { 1f, 0.1f, 0.04f, 0.06f }, MusicBoxT = { 1.6f, 0.35f, 0.1f, 0.5f };
        static readonly float[] KalimbaR = { 1f, 5.4f, 13.2f }, KalimbaA = { 1f, 0.1f, 0.02f }, KalimbaT = { 1.1f, 0.07f, 0.025f };
        static readonly float[] MarimbaR = { 1f, 3.93f, 9.2f }, MarimbaA = { 1f, 0.28f, 0.06f }, MarimbaT = { 0.55f, 0.09f, 0.03f };
        static readonly float[] GlassR = { 1f, 2.76f, 5.4f, 8.93f }, GlassA = { 1f, 0.2f, 0.06f, 0.015f }, GlassT = { 2.8f, 1.1f, 0.45f, 0.2f };
        static readonly float[] CelestaR = { 1f, 2f, 3f, 4.1f }, CelestaA = { 1f, 0.28f, 0.09f, 0.05f }, CelestaT = { 1.5f, 0.5f, 0.25f, 0.12f };
        static readonly float[] TempleR = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.51f, 2.66f, 3.01f }, TempleA = { 0.7f, 1f, 0.55f, 0.35f, 0.4f, 0.15f, 0.12f, 0.08f }, TempleT = { 7f, 4.5f, 3.6f, 2.6f, 2.2f, 1.2f, 1f, 0.7f };
        static readonly float[] WoodR = { 1f, 2.71f }, WoodA = { 1f, 0.35f }, WoodT = { 0.022f, 0.008f };
        static readonly float[] SparkR = { 1f, 2.76f, 5.4f }, SparkA = { 1f, 0.1f, 0.02f }, SparkT = { 0.9f, 0.3f, 0.1f };

        public static void MusicBox(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, MusicBoxR, MusicBoxA, MusicBoxT, 3f, 0f); }
        public static void Kalimba(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, KalimbaR, KalimbaA, KalimbaT, 3f, 0f); }
        public static void Marimba(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, MarimbaR, MarimbaA, MarimbaT, 2.5f, 0f); }
        public static void Glass(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, GlassR, GlassA, GlassT, 3.5f, 0f); }
        public static void Celesta(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, CelestaR, CelestaA, CelestaT, 3f, 0f); }
        public static void TempleBell(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, TempleR, TempleA, TempleT, 3f, 0f, 9f); }
        public static void Sparkle(Mix m, double t, float midi, float vel, Bus b) { Modal(m, t, midi, vel, b, SparkR, SparkA, SparkT, 4f, 0f); }
        public static void Wood(Mix m, double t, float hz, float vel, Bus b) { Modal(m, t, Midi(hz), vel, b, WoodR, WoodA, WoodT, 0.5f, 0.12f); }

        public static float Midi(float hz) { return 69f + 12f * (float)(Math.Log(hz / 440.0) / Math.Log(2.0)); }

        /// <summary>A harp: harmonic partials, the high ones dying first. 'bright' 0..1.</summary>
        public static void Harp(Mix m, double t, float midi, float vel, Bus b) { HarpTone(m, t, midi, vel, b, 2.6f, 0.6f); }
        public static void HarpTone(Mix m, double t, float midi, float vel, Bus b, float decay, float bright)
        {
            const int P = 6;
            float[] r = new float[P], a = new float[P], tau = new float[P];
            float d = decay * Math.Max(0.5f, Math.Min(1.6f, (84f - midi) / 24f + 0.6f));
            for (int k = 0; k < P; k++)
            {
                r[k] = (k + 1) * (1f + 0.0004f * (k + 1) * (k + 1));
                a[k] = (float)(Math.Pow(bright, k) / Math.Pow(k + 1, 1.1));
                tau[k] = d / (1f + 0.75f * k);
            }
            Modal(m, t, midi, vel, b, r, a, tau, 4f, 0f);
        }

        // ------------------------------------------------------------------ tonal voices

        public static void Pad(Mix m, double t, float dur, float midi, float vel, Bus b, PadStyle st)
        {
            float f = Synth.Hz(midi);
            int i0 = m.At(t);
            int sus = (int)(dur * Rate);
            int n = sus + (int)(st.release * Rate);
            int att = Math.Max(1, (int)(st.attack * Rate));
            float relK = Synth.Decay(st.release / 4.5f);
            int voices = Math.Max(1, st.voices);
            float baseCut = Math.Min(f * st.bright * 1.35f, 11000f);   // open enough that pads have a surface, not just a hum
            for (int v = 0; v < voices; v++)
            {
                float spread = voices == 1 ? 0f : (v / (float)(voices - 1)) * 2f - 1f;
                float fv = f * (float)Math.Pow(2.0, spread * st.detune / 1200.0);
                Send s = b.Make(spread * 0.45f, vel / (float)Math.Sqrt(voices));
                float ph = (float)m.Rng.NextDouble(), lfo = (float)m.Rng.NextDouble(), wob = (float)m.Rng.NextDouble();
                float inc = fv / Rate;
                float vibInc = st.vibHz / Rate, tremInc = st.tremHz / Rate, wobInc = st.wobbleHz / Rate;
                OnePole lp1 = new OnePole(), lp2 = new OnePole();
                float rel = 1f, step = inc, trem = 1f;
                for (int k = 0; k < n; k++)
                {
                    if ((k & 15) == 0)   // the slow movements run at a control rate
                    {
                        if ((k & 31) == 0)
                        {
                            float open = (1f - st.bloom) + st.bloom * Synth.Smooth(k / (float)att);
                            float cut = baseCut * open * (1f + st.wobble * Synth.Sin(wob + k * wobInc));
                            lp1.Set(cut); lp2.a = lp1.a;
                        }
                        step = inc;
                        if (st.vibCents > 0f)
                        {
                            float depth = st.vibHz > 2f ? Synth.Smooth((k - Rate * 0.3f) / (Rate * 0.6f)) : 1f;   // sung vibrato comes in late
                            step *= 1f + 0.000578f * st.vibCents * depth * Synth.Sin(lfo + k * vibInc);
                        }
                        trem = st.trem > 0f ? 1f - st.trem * (0.5f + 0.5f * Synth.Sin(lfo + k * tremInc)) : 1f;
                    }
                    ph += step;
                    if (ph >= 1f) ph -= 1f;
                    float x = lp2.Lp(lp1.Lp(Synth.LookupFast(st.table, ph)));
                    float env = k < att ? Synth.Smooth(k / (float)att) : 1f;
                    if (k >= sus) { rel *= relK; env *= rel; }
                    m.Put(i0 + k, x * env * trem, ref s);
                }
            }
        }

        /// <summary>Partials at 'ratios' of the note, each with its own level and decay time.</summary>
        public static void Modal(Mix m, double t, float midi, float vel, Bus b, float[] ratios, float[] amps, float[] taus,
                                 float attackMs = 1.5f, float click = 0f, float maxSec = 6f)
        {
            float f = Synth.Hz(midi);
            int i0 = m.At(t);
            int P = ratios.Length;
            float[] ph = new float[P], inc = new float[P], a = new float[P], dk = new float[P];
            float longest = 0.01f;
            for (int p = 0; p < P; p++)
            {
                float fp = f * ratios[p];
                if (fp > Rate * 0.44f) continue;
                inc[p] = fp / Rate;
                a[p] = amps[p];
                dk[p] = Synth.Decay(taus[p]);
                longest = Math.Max(longest, taus[p]);
            }
            int n = (int)(Math.Min(longest * 5f, maxSec) * Rate);
            int att = Math.Max(1, (int)(attackMs * Rate / 1000f));
            Send s = b.Make(0f, vel);
            Noise nz = new Noise(m.NextSeed());
            OnePole hp = new OnePole(); hp.Set(2500f);
            for (int k = 0; k < n; k++)
            {
                float x = 0f;
                for (int p = 0; p < P; p++)
                {
                    if (a[p] == 0f) continue;
                    ph[p] += inc[p];
                    if (ph[p] >= 1f) ph[p] -= 1f;
                    x += a[p] * Synth.SinFast(ph[p]);
                    a[p] *= dk[p];
                }
                if (k < att) x *= k / (float)att;
                if (click > 0f && k < 200) x += hp.Hp(nz.Next()) * click * (1f - k / 200f);
                m.Put(i0 + k, x, ref s);
            }
        }

        /// <summary>
        /// An acoustic piano note. Each partial is two strings a hair apart (the slow beating that makes a
        /// piano sound alive), partials are stretched sharp up the series (string stiffness), the hammer
        /// strikes near the 1/8 point (that partial goes quiet) and brightens with velocity, high partials
        /// die first, and a few ms of felt noise give the strike. 'decay' scales the ring.
        /// </summary>
        public static void Piano(Mix m, double t, float midi, float vel, Bus b, float decay = 1f)
        {
            float f = Synth.Hz(midi);
            const int MaxP = 16;
            float[] r = new float[MaxP * 2], a = new float[MaxP * 2], tau = new float[MaxP * 2];
            float stiff = 0.00012f * (float)Math.Pow(2.0, (midi - 60f) / 18.0);
            float t1 = decay * Math.Max(0.3f, Math.Min(2.6f, 1.7f - (midi - 60f) * 0.04f));
            float tilt = 1.7f - 0.9f * Math.Max(0f, Math.Min(1f, vel));   // a soft touch is darker
            float node = (float)Math.Sin(Math.PI * 0.12);
            int n = 0;
            for (int k = 1; k <= MaxP; k++)
            {
                float ratio = k * (float)Math.Sqrt(1.0 + stiff * k * k);
                if (f * ratio > 12000f) break;
                float amp = (float)(Math.Pow(k, -tilt) * Math.Abs(Math.Sin(Math.PI * k * 0.12)) / node);
                float tk = t1 / (1f + 0.5f * (k - 1));
                r[n] = ratio * 0.99925f; a[n] = amp * 0.55f; tau[n] = tk; n++;
                r[n] = ratio * 1.00075f; a[n] = amp * 0.45f; tau[n] = tk * 0.8f; n++;
            }
            Array.Resize(ref r, n); Array.Resize(ref a, n); Array.Resize(ref tau, n);
            Modal(m, t, midi, vel, b, r, a, tau, 0.7f, 0f, 3f);
            NoiseHit(m, t, vel * vel * 0.05f, b, Math.Min(f * 4f, 7000f), 0.6f, 0.0004f, 0.004f);   // felt on steel
            Modal(m, t, Midi(95f), vel * 0.1f, b, new[] { 1f, 2.3f }, new[] { 1f, 0.4f }, new[] { 0.015f, 0.008f }, 1f);   // the key bottoming out
        }

        /// <summary>Felt electric piano: soft FM tine with a little hammer.</summary>
        public static void EPiano(Mix m, double t, float dur, float midi, float vel, Bus b)
        {
            float f = Synth.Hz(midi);
            int i0 = m.At(t);
            float tau = Math.Max(0.7f, Math.Min(3.2f, 1.4f + (66f - midi) / 20f));
            int sus = (int)(dur * Rate);
            int n = Math.Min(sus + (int)(0.8f * Rate), (int)(tau * 5f * Rate));
            Send s = b.Make(0f, vel);
            float dk = Synth.Decay(tau), ik = Synth.Decay(0.3f), relK = Synth.Decay(0.14f);
            float amp = 1f, idx = 1f, rel = 1f, ph = 0f, inc = f / Rate;
            float index = 0.3f + 0.7f * vel;
            float tr = (float)m.Rng.NextDouble();
            OnePole lp = new OnePole(); lp.Set(2400f + 2200f * vel);   // the tine's bark on a firm note is what makes it sing
            OnePole nlp = new OnePole(); nlp.Set(900f);
            Noise nz = new Noise(m.NextSeed());
            for (int k = 0; k < n; k++)
            {
                ph += inc;
                if (ph >= 1f) ph -= 1f;
                float mod = Synth.Sin(ph) * (index * idx + 0.2f);
                float x = Synth.Sin(ph + mod * 0.159f) + 0.06f * idx * Synth.Sin(ph * 2f);
                float env = amp * (k < 96 ? k / 96f : 1f);
                if (k >= sus) { rel *= relK; env *= rel; }
                env *= 1f - 0.06f * (0.5f + 0.5f * Synth.Sin(tr + k * (4.6f / Rate)));
                float hammer = k < 900 ? nlp.Lp(nz.Next()) * (1f - k / 900f) * 0.035f * vel : 0f;
                m.Put(i0 + k, lp.Lp(x * env + hammer), ref s);
                amp *= dk; idx *= ik;
            }
        }

        /// <summary>A breathy flute with a late vibrato.</summary>
        public static void Flute(Mix m, double t, float dur, float midi, float vel, Bus b)
        {
            float f = Synth.Hz(midi);
            int i0 = m.At(t);
            int sus = (int)(dur * Rate);
            int n = sus + (int)(0.4f * Rate);
            int att = (int)(0.07f * Rate);
            float relK = Synth.Decay(0.09f);
            Send s = b.Make(0f, vel);
            float ph = 0f, inc = f / Rate, vp = (float)m.Rng.NextDouble(), rel = 1f;
            Noise nz = new Noise(m.NextSeed());
            Svf bp = new Svf(); bp.Set(f * 2f, 1.4f);
            OnePole lp = new OnePole(); lp.Set(Math.Min(f * 5f, 7000f));
            for (int k = 0; k < n; k++)
            {
                float tt = k / (float)Rate;
                float vib = 1f + 0.000578f * 14f * Synth.Smooth((tt - 0.25f) / 0.5f) * Synth.Sin(vp + tt * 5.1f);
                ph += inc * vib;
                if (ph >= 1f) ph -= 1f;
                float x = Synth.Sin(ph) + 0.16f * Synth.Sin(ph * 2f) + 0.05f * Synth.Sin(ph * 3f);
                float env = k < att ? Synth.Smooth(k / (float)att) : 1f;
                if (k >= sus) { rel *= relK; env *= rel; }
                float chiff = k < att * 2 ? 1f - k / (2f * att) : 0f;
                float breath = bp.Band(nz.Next()) * (0.12f + 0.3f * chiff);
                m.Put(i0 + k, lp.Lp(x + breath) * env, ref s);
            }
        }

        /// <summary>A soft choir: formant-shaped voices. vowel 0 = "ah", 1 = "oo", 2 = "eh".</summary>
        public static void Choir(Mix m, double t, float dur, float midi, float vel, Bus b, int vowel = 0, float attack = 0.9f, float release = 2f)
        {
            float f = Synth.Hz(midi);
            float[] F, A, W;
            if (vowel == 1) { F = new[] { 320f, 800f, 2240f }; A = new[] { 1f, 0.35f, 0.08f }; W = new[] { 70f, 100f, 160f }; }
            else if (vowel == 2) { F = new[] { 530f, 1840f, 2480f }; A = new[] { 1f, 0.42f, 0.22f }; W = new[] { 80f, 120f, 170f }; }
            else { F = new[] { 730f, 1090f, 2440f }; A = new[] { 1f, 0.5f, 0.22f }; W = new[] { 90f, 110f, 170f }; }
            int H = Math.Max(1, Math.Min(40, (int)(6000f / f)));
            float[] table = Synth.Build(h =>
            {
                float hz = h * f, w = 0.02f / h;
                for (int i = 0; i < 3; i++) { float x = (hz - F[i]) / W[i]; w += A[i] / (1f + x * x); }
                return w;
            }, H);
            PadStyle st = new PadStyle { table = table, voices = 3, detune = 9f, attack = attack, release = release, bright = 30f, bloom = 0f, vibHz = 5f, vibCents = 9f };
            Pad(m, t, dur, midi, vel, b, st);
        }

        public static void Bass(Mix m, double t, float dur, float midi, float vel, Bus b) { Pad(m, t, dur, midi, vel, b, SubBass); }

        /// <summary>A plucked, rounded bass (the filter closes after the pluck).</summary>
        public static void PluckBass(Mix m, double t, float dur, float midi, float vel, Bus b)
        {
            float f = Synth.Hz(midi);
            int i0 = m.At(t);
            int sus = (int)(dur * Rate);
            int n = sus + (int)(0.25f * Rate);
            Send s = b.Make(0f, vel);
            float ph = 0f, inc = f / Rate, amp = 1f, g = 1f, rel = 1f;
            float dk = Synth.Decay(0.9f), gk = Synth.Decay(0.11f), relK = Synth.Decay(0.05f);
            OnePole lp1 = new OnePole(), lp2 = new OnePole();
            for (int k = 0; k < n; k++)
            {
                if ((k & 15) == 0) { lp1.Set(f * (1.3f + 6f * g)); lp2.a = lp1.a; }
                ph += inc;
                if (ph >= 1f) ph -= 1f;
                float x = lp2.Lp(lp1.Lp(Synth.Lookup(Synth.SoftSawT, ph))) * 0.7f + 0.5f * Synth.Sin(ph);
                float env = amp * (k < 64 ? k / 64f : 1f);
                if (k >= sus) { rel *= relK; env *= rel; }
                m.Put(i0 + k, x * env, ref s);
                amp *= dk; g *= gk;
            }
        }

        /// <summary>A sliding tone through 'hz' points (whale songs, sirens, whistles).</summary>
        public static void Glide(Mix m, double t, float dur, float[] hz, float vel, Bus b, float[] harm,
                                 float vibHz = 0f, float vibCents = 0f, float formant = 0f, float attack = 0.3f, float release = 0.6f, float rasp = 0f)
        {
            int i0 = m.At(t);
            int n = (int)(dur * Rate);
            int att = Math.Max(1, (int)(attack * Rate)), rel = Math.Max(1, (int)(release * Rate));
            Send s = b.Make(0f, vel);
            float ph = 0f, vp = (float)m.Rng.NextDouble();
            Svf bp = new Svf(); if (formant > 0f) bp.Set(formant, 1.3f);
            Noise nz = new Noise(m.NextSeed());
            OnePole rlp = new OnePole(); rlp.Set(60f);
            int P = hz.Length;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)n * (P - 1);
                int i = Math.Min(P - 2, (int)pos);
                float fr = Synth.Smooth(pos - i);
                float f = hz[i] + (hz[i + 1] - hz[i]) * fr;
                if (vibCents > 0f) f *= 1f + 0.000578f * vibCents * Synth.Sin(vp + k * vibHz / Rate);
                ph += f / Rate;
                if (ph >= 1f) ph -= 1f;
                float x = 0f;
                for (int h = 0; h < harm.Length; h++) if (f * (h + 1) < Rate * 0.44f) x += harm[h] * Synth.Sin(ph * (h + 1));
                if (formant > 0f) x = 0.45f * x + 1.4f * bp.Band(x);
                if (rasp > 0f) x *= 1f + rasp * rlp.Lp(nz.Next()) * 8f;
                float env = Synth.Smooth(k / (float)att) * Synth.Smooth((n - k) / (float)rel);
                m.Put(i0 + k, x * env, ref s);
            }
        }

        // ------------------------------------------------------------------ percussion

        public static void Taiko(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 48f, 75f, 0.035f, 0.42f, 650f, 0.05f, 0.55f, 1.4f); }
        public static void LowTom(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 88f, 44f, 0.03f, 0.24f, 1500f, 0.02f, 0.3f, 0.9f); }
        public static void HighTom(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 132f, 66f, 0.03f, 0.2f, 1800f, 0.02f, 0.3f, 0.8f); }
        public static void Kick(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 42f, 50f, 0.025f, 0.22f, 300f, 0.01f, 0.05f, 0.8f); }
        public static void FrameDrum(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 92f, 28f, 0.02f, 0.16f, 1100f, 0.03f, 0.35f, 0.7f); }
        public static void FrameSlap(Mix m, double t, float vel, Bus b) { Drum(m, t, vel, b, 240f, 40f, 0.01f, 0.05f, 2400f, 0.025f, 0.8f, 0.4f); }

        /// <summary>A drum: a sine that drops from base+drop to base Hz, with a filtered noise skin.</summary>
        public static void Drum(Mix m, double t, float vel, Bus b, float baseHz, float drop, float dropTau, float tau,
                                float skinHz, float skinTau, float skin, float seconds)
        {
            int i0 = m.At(t);
            int n = (int)(seconds * Rate);
            Send s = b.Make(0f, vel);
            float ph = 0f, amp = 1f, na = 1f, g = 1f;
            float dk = Synth.Decay(tau), nk = Synth.Decay(skinTau), gk = Synth.Decay(dropTau);
            Noise nz = new Noise(m.NextSeed());
            Svf sk = new Svf(); sk.Set(skinHz, 0.9f);
            for (int k = 0; k < n; k++)
            {
                ph += (baseHz + drop * g) / Rate;
                if (ph >= 1f) ph -= 1f;
                float x = Synth.SinFast(ph) * amp + sk.Low(nz.Next()) * na * skin;
                if (k < 40) x *= k / 40f;
                m.Put(i0 + k, x, ref s);
                amp *= dk; na *= nk; g *= gk;
            }
        }

        public static void Shaker(Mix m, double t, float vel, Bus b) { NoiseHit(m, t, vel, b, 6500f, 0.9f, 0.014f, 0.03f); }
        public static void Brush(Mix m, double t, float vel, Bus b) { NoiseHit(m, t, vel, b, 3800f, 0.6f, 0.03f, 0.08f); }
        public static void Tick(Mix m, double t, float vel, Bus b) { Wood(m, t, 2600f, vel, b); }
        public static void Block(Mix m, double t, float vel, Bus b) { Wood(m, t, 1700f, vel, b); }

        /// <summary>Band-passed noise with a soft swell and a decay.</summary>
        public static void NoiseHit(Mix m, double t, float vel, Bus b, float hz, float q, float attack, float tau)
        {
            int i0 = m.At(t);
            int att = Math.Max(1, (int)(attack * Rate));
            int n = att + (int)(tau * 6f * Rate);
            Send s = b.Make(0f, vel);
            Noise nz = new Noise(m.NextSeed());
            Svf bp = new Svf(); bp.Set(hz, q);
            float dk = Synth.Decay(tau), amp = 1f;
            for (int k = 0; k < n; k++)
            {
                float env;
                if (k < att) env = Synth.Smooth(k / (float)att);
                else { amp *= dk; env = amp; }
                m.Put(i0 + k, bp.Band(nz.Next()) * env * 2f, ref s);
            }
        }

        /// <summary>A soft rising wash of air that ends on the beat.</summary>
        public static void Riser(Mix m, double t, float dur, float vel, Bus b)
        {
            int i0 = m.At(t);
            int n = (int)(dur * Rate);
            Send s = b.Make(0f, vel);
            Noise nz = new Noise(m.NextSeed());
            Svf bp = new Svf();
            for (int k = 0; k < n; k++)
            {
                float x = k / (float)n;
                if ((k & 31) == 0) bp.Set(900f + 6000f * x * x, 0.8f);
                float env = (float)Math.Pow(x, 2.4) * Math.Min(1f, (n - k) / (0.03f * Rate));
                m.Put(i0 + k, bp.Band(nz.Next()) * env * 1.6f, ref s);
            }
        }

        /// <summary>A single bubble: a quick sine that rises in pitch as it rings out.</summary>
        public static void Bubble(Mix m, double t, float hz, float vel, Bus b, float tau = 0.04f, float rise = 1.6f)
        {
            int i0 = m.At(t);
            int n = (int)(tau * 6f * Rate);
            Send s = b.Make(0f, vel);
            float ph = 0f, amp = 1f, dk = Synth.Decay(tau);
            for (int k = 0; k < n; k++)
            {
                float tt = k / (float)Rate;
                ph += hz * (1f + rise * tt / (tau * 6f)) / Rate;
                if (ph >= 1f) ph -= 1f;
                float env = amp * (k < 64 ? Synth.Smooth(k / 64f) : 1f);
                m.Put(i0 + k, Synth.SinFast(ph) * env, ref s);
                amp *= dk;
            }
        }
    }
}
