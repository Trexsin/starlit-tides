// MusicComposer: writes and renders the soundtrack, one piece per zone and one per boss.
//
// Every zone has its own key, tempo, chords and instruments, matched to its place on the voyage:
//   Lantern Bay     D major, 68 bpm   felt piano tune, harp, flute, warm pad, harbour bell (sunset harbour lullaby)
//   Glow Reef       E lydian, 66 bpm  glass pad, glass bells, kalimba, bubbles, marimba     (emerald, underwater)
//   Sunset Channel  G major, 84 bpm   harp, flute, hand drums                               (racing the last light)
//   Orca Strait     C# minor, 60 bpm  glass harmonica, cello drone, celesta, distant taiko  (icy moonlit night)
//   Storm Reach     D minor, 76 bpm   dark pad, tremolo strings, whale song, toms           (under the storm)
//   Aurora Deep     F lydian, 64 bpm  choir, shimmer bells, celestial arps, brass swells    (majestic aurora)
//   Kraken Hollow   Eb dorian, 56 bpm glass harmonica, bowed drone, music box, cello glides, frame drum (something vast below)
//   Kraken Hollow   for now plays Aurora Deep's piece (its own comes with the zone's sound)
// Each piece is two stems in perfect sync: the bed (calm, always playing) and the drive (rhythm and
// motion, faded in by the AudioManager as the voyage heats up). Boss pieces are faster and minor, with
// taiko, string ostinatos and brass: a core stem and a rage stem that joins as the fight goes on.
// Pieces loop seamlessly (16 bars; Lantern Bay 24). Each also renders its stings: a zone's arrival chime, a boss's
// entrance and its calmed bloom. All of this runs on a background thread.

using System;
using System.Collections.Generic;

namespace StarlitTides
{
    public sealed class RenderedTrack
    {
        public float[] bed, drive, sting, sting2, ambience;   // interleaved stereo at Synth.Rate
        /// <summary>The piece's tempo: its beat grid starts on the loop's first sample (stings land on it).</summary>
        public float bpm;
        /// <summary>Semitones that move an effect rendered in A into the piece's key (its relative major if minor).</summary>
        public int keyShift;
        /// <summary>The same, chord by chord: an effect's A major chord lands on the I, IV or V that fits what is sounding.</summary>
        public int[] chordShift;
        public float chordSeconds;
    }

    public static class MusicComposer
    {
        /// <summary>Zones with their own music (the voyage's zone count).</summary>
        public const int ZoneCount = 7;
        /// <summary>Each zone's key (MIDI root) and whether it is minor: SFX are pitched to match.</summary>
        public static readonly int[] ZoneKey = { 50, 52, 55, 49, 50, 53, 51 };
        public static readonly bool[] ZoneMinor = { false, false, false, true, true, false, true };

        static readonly int[] MajorPenta = { 0, 2, 4, 7, 9 }, MinorPenta = { 0, 3, 5, 7, 10 };
        static readonly int[] Maj = { 0, 4, 7 }, Min = { 0, 3, 7 }, MinAdd9 = { 0, 3, 7, 14 };
        static readonly int[] Maj7 = { 0, 4, 7, 11 }, Maj9 = { 0, 4, 7, 11, 14 }, M7 = { 0, 3, 7, 10 }, M9 = { 0, 3, 7, 10, 14 }, M11 = { 0, 3, 7, 10, 17 };
        static readonly int[] Add9 = { 0, 4, 7, 14 }, Sus2 = { 0, 2, 7, 14 }, Sus4 = { 0, 5, 7 }, Sus47 = { 0, 5, 7, 10, 14 }, SixNine = { 0, 4, 7, 9, 14 }, Maj7s11 = { 0, 4, 7, 11, 18 };

        sealed class Chord
        {
            public readonly int root; public readonly int[] iv;
            public Chord(int root, int[] iv) { this.root = root; this.iv = iv; }
        }
        static Chord C(int root, int[] iv) { return new Chord(root, iv); }

        sealed class Score
        {
            public int key; public float bpm; public int bars = 16; public int barsPerChord = 2;
            public Chord[] chords; public int[] penta;
            public float Beat { get { return 60f / bpm; } }
            public float Seconds { get { return bars * 4 * Beat; } }
            public int Beats { get { return bars * 4; } }
            public float ChordBeats { get { return barsPerChord * 4; } }
            public int Slots { get { return bars / barsPerChord; } }
            public double T(float beat) { return beat * Beat; }
            public Chord At(float beat) { return chords[((int)(beat / ChordBeats)) % chords.Length]; }
            public Chord Slot(int i) { return chords[i % chords.Length]; }
        }

        // ================================================================== public

        public static RenderedTrack Zone(int zone)
        {
            RenderedTrack r;
            switch (Math.Max(0, Math.Min(ZoneCount - 1, zone)))
            {
                case 0: r = LanternBay(); break;
                case 1: r = GlowReef(); break;
                case 2: r = SunsetChannel(); break;
                case 3: r = OrcaStrait(); break;
                case 4: r = StormReach(); break;
                case 5: r = AuroraDeep(); break;
                default: r = KrakenHollow(); break;
            }
            r.ambience = SoundBank.ZoneAmbience(zone);
            return r;
        }

        public static RenderedTrack Boss(int zone)
        {
            return BossPiece(Math.Max(0, Math.Min(ZoneCount - 1, zone)));
        }

        // ================================================================== helpers

        static Mix NewMix(Score s, int seed, float room = 0.86f, float damp = 0.35f)
        {
            Mix m = new Mix(s.Seconds, 8f, true, seed);
            // Depth comes from contrast: the instruments stay clear and present (open tone, no 5.5 kHz
            // blanket) and the hall sits behind them, darker and 45 ms late, so the ear hears a near
            // and a far instead of one wash.
            m.Room = Math.Min(0.91f, room + 0.02f); m.Damp = damp + 0.2f;
            m.PreDelay = 0.045f;
            m.VerbTone = 3600f;
            m.Warmth = 9500f;
            m.EchoTime = s.Beat * 0.75f;   // dotted eighth
            return m;
        }

        static RenderedTrack Pack(Mix bed, Mix drive, float rms)
        {
            RenderedTrack r = new RenderedTrack();
            r.bed = bed.Finish();
            r.drive = drive.Finish();
            Synth.Air(r.bed, 0.8f, 1.6f, 1f, true);
            Synth.Air(r.drive, 0.8f, 1.6f, 1f, true);
            float g = Synth.MasterGain(rms, 0.85f, r.bed, r.drive);
            Synth.Finalise(r.bed, g);
            Synth.Finalise(r.drive, g);
            return r;
        }

        /// <summary>
        /// Writes down the piece's tempo, key and harmony for the AudioManager. Every tonal effect is an A major
        /// chord or a run over one, so over each chord it is moved to the key's I, IV or V, whichever shares
        /// the most notes with the chord and rubs a semitone against the fewest. All three stay in the key.
        /// (Boss pieces are minor whatever their zone is: their effects take the relative major of that.)
        /// </summary>
        static void Stamp(RenderedTrack r, Score s)
        {
            int tonic = s.penta == MinorPenta ? s.key + 3 : s.key;
            r.bpm = s.bpm;
            r.keyShift = Shift(tonic);
            r.chordSeconds = s.ChordBeats * s.Beat;
            r.chordShift = new int[s.Slots];
            int[] roots = { 0, 7, 5 };
            for (int i = 0; i < r.chordShift.Length; i++)
            {
                Chord c = s.Slot(i);
                int best = 0, bestScore = int.MinValue;
                foreach (int root in roots)
                {
                    int score = 0;
                    foreach (int iv in Maj)
                    {
                        int note = tonic + root + iv;
                        if (InChord(s, c, note)) score += 2;
                        else if (InChord(s, c, note + 1) || InChord(s, c, note - 1)) score -= 1;
                    }
                    if (score > bestScore) { bestScore = score; best = root; }
                }
                r.chordShift[i] = Shift(tonic + best);
            }
        }

        /// <summary>Semitones from A to a note, kept within -7..4 so effects stay in their own register.</summary>
        static int Shift(int midi)
        {
            int d = Pc(midi - 69);
            return d > 4 ? d - 12 : d;
        }

        static float Fold(float midi, float lo, float hi)
        {
            while (midi < lo) midi += 12f;
            while (midi > hi) midi -= 12f;
            return midi;
        }

        static int Pc(int midi) { return ((midi % 12) + 12) % 12; }

        static bool InChord(Score s, Chord c, int midi)
        {
            foreach (int iv in c.iv) if (Pc(s.key + c.root + iv) == Pc(midi)) return true;
            return false;
        }

        /// <summary>The chord's notes folded into lo..hi (a close voicing).</summary>
        static List<float> Voicing(Score s, Chord c, float lo, float hi, bool skipRoot)
        {
            var list = new List<float>();
            foreach (int iv in c.iv)
            {
                if (skipRoot && iv % 12 == 0) continue;
                float p = Fold(s.key + c.root + iv, lo, hi);
                if (!list.Contains(p)) list.Add(p);
            }
            list.Sort();
            return list;
        }

        /// <summary>Every chord tone between lo and hi, ascending.</summary>
        static List<float> ArpTones(Score s, Chord c, float lo, float hi)
        {
            var list = new List<float>();
            for (int midi = (int)Math.Ceiling(lo); midi <= hi; midi++) if (InChord(s, c, midi)) list.Add(midi);
            return list;
        }

        static List<int> ScaleNotes(Score s, int lo, int hi)
        {
            var list = new List<int>();
            for (int midi = lo; midi <= hi; midi++)
                if (Array.IndexOf(s.penta, Pc(midi - s.key)) >= 0) list.Add(midi);
            return list;
        }

        static float Root(Score s, Chord c, float lo) { return Fold(s.key + c.root, lo, lo + 11.5f); }

        // ------------------------------------------------------------------ parts

        static void PadPart(Mix m, Score s, float lo, float hi, float vel, Bus b, PadStyle st, bool skipRoot = true)
        {
            for (int i = 0; i < s.Slots; i++)
            {
                Chord c = s.Slot(i);
                double t0 = s.T(i * s.ChordBeats);
                float dur = s.ChordBeats * s.Beat + 0.3f;
                foreach (float note in Voicing(s, c, lo, hi, skipRoot))
                    Inst.Pad(m, t0 + m.Range(0f, 0.06f), dur, note, vel * m.Range(0.9f, 1.05f), b.With(1f, m.Range(-0.15f, 0.15f)), st);
            }
        }

        static void ChoirPart(Mix m, Score s, float lo, float hi, float vel, Bus b, int vowel)
        {
            for (int i = 0; i < s.Slots; i++)
            {
                Chord c = s.Slot(i);
                float dur = s.ChordBeats * s.Beat + 0.4f;
                foreach (float note in Voicing(s, c, lo, hi, true))
                    Inst.Choir(m, s.T(i * s.ChordBeats) + m.Range(0f, 0.08f), dur, note, vel * m.Range(0.9f, 1.05f), b.With(1f, m.Range(-0.2f, 0.2f)), vowel);
            }
        }

        /// <summary>The chord root held under each chord.</summary>
        static void RootPart(Mix m, Score s, float lo, float vel, Bus b, PadStyle st)
        {
            for (int i = 0; i < s.Slots; i++)
                Inst.Pad(m, s.T(i * s.ChordBeats), s.ChordBeats * s.Beat + 0.2f, Root(s, s.Slot(i), lo), vel, b, st);
        }

        /// <summary>A bass line from a 16-step bar pattern: R root, F fifth, O octave, '.' rest.</summary>
        static void BassPart(Mix m, Score s, float lo, float vel, Bus b, string pattern, Held play)
        {
            for (int bar = 0; bar < s.bars; bar++)
            {
                Chord c = s.At(bar * 4);
                float root = Root(s, c, lo);
                for (int j = 0; j < 16; j++)
                {
                    char ch = pattern[j % pattern.Length];
                    if (ch == '.') continue;
                    int next = j + 1;
                    while (next < 16 && pattern[next % pattern.Length] == '.') next++;
                    float note = ch == 'F' ? root + 7f : ch == 'O' ? root + 12f : root;
                    float dur = (next - j) * 0.25f * s.Beat * 0.92f;
                    play(m, s.T(bar * 4 + j * 0.25f) + m.Range(0f, 0.008f), dur, note, vel * m.Range(0.9f, 1.05f), b);
                }
            }
        }

        /// <summary>An arpeggio over each chord's tones; pattern entries index the tones (-1 rests).</summary>
        static void ArpPart(Mix m, Score s, int[] pattern, float stepBeats, float lo, float hi, float vel, Bus b, Pluck play,
                            float swing = 0f, float[] accents = null, float panWidth = 0.25f)
        {
            int steps = (int)(s.Beats / stepBeats);
            for (int i = 0; i < steps; i++)
            {
                int idx = pattern[i % pattern.Length];
                if (idx < 0) continue;
                float beat = i * stepBeats + ((i & 1) == 1 ? swing * stepBeats : 0f);
                List<float> tones = ArpTones(s, s.At(i * stepBeats), lo, hi);
                if (tones.Count == 0) continue;
                float note = tones[idx % tones.Count];
                float acc = accents != null ? accents[i % accents.Length] : 1f;
                float pan = panWidth * (float)Math.Sin(i * 0.7f);
                play(m, s.T(beat) + m.Range(0f, 0.01f), note, vel * acc * m.Range(0.85f, 1.05f), b.With(1f, pan));
            }
        }

        static void HeldArpPart(Mix m, Score s, int[] pattern, float stepBeats, float lo, float hi, float vel, Bus b, Held play, float gate = 0.9f)
        {
            int steps = (int)(s.Beats / stepBeats);
            for (int i = 0; i < steps; i++)
            {
                int idx = pattern[i % pattern.Length];
                if (idx < 0) continue;
                List<float> tones = ArpTones(s, s.At(i * stepBeats), lo, hi);
                if (tones.Count == 0) continue;
                play(m, s.T(i * stepBeats) + m.Range(0f, 0.008f), stepBeats * s.Beat * gate, tones[idx % tones.Count], vel * m.Range(0.88f, 1.05f), b);
            }
        }

        /// <summary>Drum pattern: one 16-step string per bar (cycled). '.' rest, 'o' ghost, 'x' hit, 'X' accent.</summary>
        static void PercPart(Mix m, Score s, string[] bars, float vel, Bus b, Hit hit, float swing = 0f)
        {
            for (int bar = 0; bar < s.bars; bar++)
            {
                string p = bars[bar % bars.Length];
                for (int j = 0; j < 16 && j < p.Length; j++)
                {
                    float v = p[j] == 'X' ? 1f : p[j] == 'x' ? 0.7f : p[j] == 'o' ? 0.35f : 0f;
                    if (v == 0f) continue;
                    float beat = bar * 4 + j * 0.25f + ((j & 1) == 1 ? swing * 0.25f : 0f);
                    hit(m, s.T(beat) + m.Range(-0.004f, 0.006f), vel * v * m.Range(0.85f, 1.05f), b);
                }
            }
        }

        /// <summary>
        /// A melody built from two short motifs (A and B) laid out by 'form', one character per two bars:
        /// 'A' the motif, 'a' the motif with a new ending, 'B'/'b' likewise, '.' rest. Notes come from the
        /// key's pentatonic scale, and every note on a strong beat lands on a chord tone.
        /// </summary>
        static void MelodyPart(Mix m, Score s, int lo, int hi, float vel, Bus b, Held play, string form, float legato = 0.95f)
        {
            List<int> notes = ScaleNotes(s, lo, hi);
            if (notes.Count < 4) return;
            float[][] rhythms =
            {
                new[] { 0f, 1.5f, 1.5f, 0.5f, 2f, 2f, 5f, 1f, 6f, 2f },
                new[] { 0f, 1f, 1f, 1f, 2f, 1.5f, 3.5f, 0.5f, 4f, 4f },
                new[] { 0.5f, 1f, 1.5f, 1f, 2.5f, 1.5f, 4f, 1f, 5f, 3f },
                new[] { 0f, 3f, 3f, 1f, 4f, 4f },
                new[] { 0f, 0.5f, 0.5f, 0.5f, 1f, 1f, 2f, 2f, 4f, 1.5f, 5.5f, 0.5f, 6f, 2f },
            };
            float[] rA = rhythms[m.Rng.Next(rhythms.Length)];
            float[] rB = rhythms[m.Rng.Next(rhythms.Length)];
            int[] cA = Contour(m, rA.Length / 2), cB = Contour(m, rB.Length / 2);
            int idx = notes.Count / 2;
            for (int p = 0; p < form.Length && p * 8 < s.Beats; p++)
            {
                char f = form[p];
                if (f == '.') continue;
                bool isB = f == 'B' || f == 'b';
                float[] r = isB ? rB : rA;
                int[] c = (isB ? cB : cA).Clone() as int[];
                if (f == 'a' || f == 'b') { for (int k = c.Length / 2; k < c.Length; k++) c[k] = m.Rng.Next(-2, 3); }
                // Start each phrase on a chord tone near the middle of the range.
                Chord first = s.At(p * 8 + r[0]);
                idx = Snap(s, first, notes, Math.Max(1, Math.Min(notes.Count - 2, (idx + notes.Count / 2) / 2)));
                for (int k = 0; k < r.Length / 2; k++)
                {
                    float beat = p * 8 + r[k * 2];
                    float len = r[k * 2 + 1];
                    if (k > 0) idx = Math.Max(0, Math.Min(notes.Count - 1, idx + c[k]));
                    bool strong = Math.Abs(beat - Math.Round(beat)) < 0.01f && ((int)Math.Round(beat)) % 2 == 0;
                    if (strong || k == r.Length / 2 - 1) idx = Snap(s, s.At(beat), notes, idx);
                    play(m, s.T(beat) + m.Range(0f, 0.012f), len * s.Beat * legato, notes[idx], vel * m.Range(0.85f, 1.05f) * (k == 0 ? 1.05f : 1f), b);
                }
            }
        }

        static int[] Contour(Mix m, int n)
        {
            int[] c = new int[n];
            int[] steps = { -2, -1, -1, 0, 1, 1, 2 };
            for (int i = 0; i < n; i++) c[i] = steps[m.Rng.Next(steps.Length)];
            return c;
        }

        static int Snap(Score s, Chord c, List<int> notes, int idx)
        {
            for (int d = 0; d <= 2; d++)
            {
                if (idx + d < notes.Count && InChord(s, c, notes[idx + d])) return idx + d;
                if (idx - d >= 0 && InChord(s, c, notes[idx - d])) return idx - d;
            }
            return idx;
        }

        static void Sparkles(Mix m, Score s, int count, int lo, int hi, float vel, Bus b, Pluck play = null)
        {
            List<int> notes = ScaleNotes(s, lo, hi);
            if (notes.Count == 0) return;
            for (int i = 0; i < count; i++)
            {
                float beat = m.Range(0f, s.Beats - 1f);
                (play ?? new Pluck(Inst.Sparkle))(m, s.T(beat), notes[m.Rng.Next(notes.Count)], vel * m.Range(0.5f, 1f), b.With(1f, m.Range(-0.7f, 0.7f)));
            }
        }

        /// <summary>Glass bells on random chord tones, 'perBar' on average.</summary>
        static void BellPart(Mix m, Score s, float perBar, float lo, float hi, float vel, Bus b, Pluck play)
        {
            for (int bar = 0; bar < s.bars; bar++)
            {
                int hits = (int)perBar + (m.Chance(perBar - (int)perBar) ? 1 : 0);
                for (int h = 0; h < hits; h++)
                {
                    float beat = bar * 4 + m.Rng.Next(8) * 0.5f;
                    List<float> tones = ArpTones(s, s.At(beat), lo, hi);
                    if (tones.Count == 0) continue;
                    play(m, s.T(beat), tones[m.Rng.Next(tones.Count)], vel * m.Range(0.6f, 1f), b.With(1f, m.Range(-0.6f, 0.6f)));
                }
            }
        }

        static void Risers(Mix m, Score s, int everyBars, float beats, float vel, Bus b)
        {
            for (int bar = everyBars; bar <= s.bars; bar += everyBars)
                Inst.Riser(m, s.T(bar * 4 - beats), beats * s.Beat, vel, b);
        }

        /// <summary>Broken chords on the felt piano: a low note, then the chord rolled upward.</summary>
        static void BrokenChords(Mix m, Score s, float vel, Bus b)
        {
            for (int bar = 0; bar < s.bars; bar++)
            {
                Chord c = s.At(bar * 4);
                float bass = Root(s, c, 45f);
                Inst.EPiano(m, s.T(bar * 4), 2.6f * s.Beat, bass, vel * 1.1f, b.With(1f, -0.15f));
                List<float> upper = Voicing(s, c, 62f, 77f, true);
                for (int j = 0; j < upper.Count && j < 3; j++)
                    Inst.EPiano(m, s.T(bar * 4 + 1) + j * 0.07, 1.8f * s.Beat, upper[j], vel * 0.75f, b.With(1f, 0.1f + j * 0.08f));
                if (upper.Count > 0)
                {
                    float extra = upper[m.Rng.Next(upper.Count)] + (m.Chance(0.4f) ? 12f : 0f);
                    Inst.EPiano(m, s.T(bar * 4 + (bar % 2 == 0 ? 2.5f : 3f)), 1.2f * s.Beat, extra, vel * 0.55f, b.With(1f, 0.25f));
                }
            }
        }

        static void Bubbles(Mix m, Score s, int count, float vel, Bus b)
        {
            for (int i = 0; i < count; i++)
            {
                double t0 = m.Range(0f, s.Seconds - 1f);
                int burst = 1 + m.Rng.Next(4);
                for (int k = 0; k < burst; k++)
                    Inst.Bubble(m, t0 + k * m.Range(0.05f, 0.14f), m.Range(320f, 950f), vel * m.Range(0.5f, 1f), b.With(1f, m.Range(-0.6f, 0.6f)), m.Range(0.025f, 0.06f));
            }
        }

        /// <summary>A soft whale call in the key (the Storm Reach bed and boss).</summary>
        static void WhaleMoans(Mix m, Score s, int count, float vel, Bus b)
        {
            for (int i = 0; i < count; i++)
            {
                double t0 = s.Seconds * (i + 0.2f + m.Range(0f, 0.4f)) / count;
                float root = Synth.Hz(s.key - 12 + s.penta[m.Rng.Next(s.penta.Length)]);
                float[] hz = { root * 0.8f, root * 1.25f, root * 1.12f, root * 1.5f, root * 1.0f };
                Inst.Glide(m, t0, m.Range(3.5f, 5f), hz, vel, b.With(1f, m.Range(-0.5f, 0.5f)), new[] { 1f, 0.5f, 0.3f, 0.15f, 0.08f }, 0.7f, 18f, 650f, 0.8f, 1.6f);
            }
        }

        // ================================================================== zones

        // Lantern Bay is written out by hand rather than generated: a lullaby over a falling bass,
        // 24 bars in three sections (A, A' with a full cadence, B with the tune on the flute), so the
        // loop is long enough not to wear thin. Plain triads and sevenths, no clustered extensions.
        static readonly int[] Dom7 = { 0, 4, 7, 10 };
        static readonly int[] LanternBass = { 50, 49, 47, 45, 43, 42, 40, 45,  50, 49, 47, 45, 43, 40, 45, 38,  43, 45, 42, 47, 43, 42, 40, 45 };
        // bar, beat, length (beats), midi
        static readonly float[] LanternTune =
        {
            0, 0, 2, 78,  0, 2, 1, 76,  0, 3, 1, 74,
            1, 0, 3, 73,  1, 3, 1, 69,
            2, 0, 1.5f, 71,  2, 1.5f, 0.5f, 73,  2, 2, 1, 74,  2, 3, 1, 78,
            3, 0, 3, 76,
            4, 0, 1, 74,  4, 1, 1, 71,  4, 2, 1, 74,  4, 3, 1, 79,
            5, 0, 1.5f, 78,  5, 1.5f, 0.5f, 76,  5, 2, 2, 74,
            6, 0, 1, 71,  6, 1, 1, 74,  6, 2, 1.5f, 79,  6, 3.5f, 0.5f, 78,
            7, 0, 3, 76,

            8, 0, 2, 78,  8, 2, 1, 76,  8, 3, 1, 74,
            9, 0, 2, 73,  9, 2, 1, 76,  9, 3, 1, 81,
            10, 0, 2, 78,  10, 2, 1, 74,  10, 3, 1, 71,
            11, 0, 3, 73,
            12, 0, 1, 71,  12, 1, 1, 74,  12, 2, 2, 79,
            13, 0, 2, 76,  13, 2, 1, 74,  13, 3, 1, 71,
            14, 0, 1.5f, 73,  14, 1.5f, 0.5f, 74,  14, 2, 1, 76,  14, 3, 1, 73,
            15, 0, 4, 74,
        };
        static readonly float[] LanternFlute =
        {
            16, 0, 3, 78,  16, 3, 1, 74,
            17, 0, 2, 76,  17, 2, 2, 73,
            18, 0, 3, 81,  18, 3, 1, 78,
            19, 0, 1.5f, 78,  19, 1.5f, 0.5f, 76,  19, 2, 2, 74,
            20, 0, 1, 71,  20, 1, 1, 74,  20, 2, 2, 78,
            21, 0, 2, 76,  21, 2, 2, 73,
            22, 0, 1.5f, 74,  22, 1.5f, 0.5f, 76,  22, 2, 2, 79,
            23, 0, 3, 76,  23, 3, 1, 73,
        };

        /// <summary>Plays a written line (bar, beat, length, midi quads), each two-bar phrase easing off toward its end.</summary>
        static void Line(Mix m, Score s, float[] q, float vel, Bus b, Held play, float legato = 1f)
        {
            for (int i = 0; i + 3 < q.Length; i += 4)
            {
                float beat = q[i] * 4 + q[i + 1];
                float inPhrase = beat % 8f / 8f;
                float v = vel * (1.05f - 0.22f * inPhrase) * m.Range(0.92f, 1.04f);
                play(m, s.T(beat) + m.Range(0f, 0.014f), q[i + 2] * s.Beat * legato, q[i + 3], v, b);
            }
        }

        static RenderedTrack LanternBay()
        {
            Score s = new Score
            {
                key = 50, bpm = 68, bars = 24, barsPerChord = 1, penta = MajorPenta,
                chords = new[]
                {
                    C(0, Maj), C(7, Maj), C(9, M7), C(7, Maj), C(5, Maj), C(0, Maj), C(2, M7), C(7, Dom7),     // D A/C# Bm7 A G D/F# Em7 A7
                    C(0, Maj), C(7, Maj), C(9, M7), C(7, Maj), C(5, Maj), C(2, M7), C(7, Dom7), C(0, Maj),     // ... G Em7 A7 D
                    C(5, Maj7), C(7, Maj), C(4, M7), C(9, M7), C(5, Maj7), C(4, M7), C(2, M7), C(7, Dom7),     // Gmaj7 A F#m7 Bm7 Gmaj7 F#m7 Em7 A7
                },
            };
            PadStyle softPad = Inst.WarmPad; softPad.attack = 1.3f; softPad.release = 2.6f; softPad.bloom = 0.3f;
            PadStyle hum = Inst.WarmPad; hum.voices = 2; hum.attack = 0.5f; hum.release = 1.8f; hum.bright = 4f; hum.bloom = 0.2f;

            Mix bed = NewMix(s, 101, 0.88f);
            bed.Warmth = 10500f;
            PadPart(bed, s, 59, 74, 0.085f, new Bus(1f, 0f, 0.55f), softPad);
            for (int bar = 0; bar < s.bars; bar++)
            {
                Chord c = s.Slot(bar);
                float bass = LanternBass[bar];
                bool bSection = bar >= 16;
                // Felt piano: the bass note on the downbeat, the chord's fifth softly on beat three.
                Inst.EPiano(bed, s.T(bar * 4) + bed.Range(0f, 0.01f), 3.6f * s.Beat, bass, 0.26f, new Bus(0.9f, -0.12f, 0.35f));
                Inst.EPiano(bed, s.T(bar * 4 + 2) + bed.Range(0f, 0.01f), 1.8f * s.Beat, Fold(s.key + c.root + 7, bass + 3, bass + 14.5f), 0.13f, new Bus(0.85f, -0.05f, 0.35f));
                Inst.Pad(bed, s.T(bar * 4), 4f * s.Beat, bass, 0.035f, new Bus(0.9f, 0f, 0.3f), hum);
                // Harp: unhurried quarter notes rising through the chord in A, gentle eighths in B.
                List<float> tones = ArpTones(s, c, 54, 71);
                int[] pat = bSection ? new[] { 0, 1, 2, 3, 4, 3, 2, 1 } : new[] { 0, 2, 3, 4 };
                float step = bSection ? 0.5f : 1f;
                for (int j = 0; j < pat.Length && tones.Count > 0; j++)
                {
                    float acc = j == 0 ? 1f : 0.8f;
                    Inst.Harp(bed, s.T(bar * 4 + j * step) + bed.Range(0f, 0.012f), tones[pat[j] % tones.Count], 0.11f * acc * bed.Range(0.88f, 1.04f),
                              new Bus(0.9f, 0.18f * (float)Math.Sin(j * 0.9f + bar), 0.42f, 0.08f));
                }
            }
            Line(bed, s, LanternTune, 0.3f, new Bus(0.95f, 0.08f, 0.5f, 0.16f), Inst.EPiano, 1.05f);
            Line(bed, s, LanternFlute, 0.17f, new Bus(0.85f, 0.1f, 0.55f, 0.14f), Inst.Flute, 0.92f);
            ChoirPart(bed, s, 62, 74, 0.035f, new Bus(0.9f, 0f, 0.7f), 1);   // a faint "oo" (loudest under the B section's open voicings)
            // Lantern chimes at the ends of phrases, and the harbour bell at the top of the A and B sections.
            int[] chimeBars = { 3, 7, 11, 19, 23 };
            foreach (int bar in chimeBars)
            {
                List<float> hi = ArpTones(s, s.Slot(bar), 81, 88);
                if (hi.Count > 0) Inst.Celesta(bed, s.T(bar * 4 + 3), hi[bar % hi.Count], 0.06f, new Bus(0.7f, 0.45f, 0.75f, 0.3f));
            }
            Inst.TempleBell(bed, s.T(0), 62, 0.08f, new Bus(0.8f, -0.4f, 0.9f));
            Inst.TempleBell(bed, s.T(64), 62, 0.07f, new Bus(0.8f, -0.4f, 0.9f));

            // Drive: a kalimba ripple on the off-beats, a soft heartbeat kick, brushes and a round bass.
            Mix drive = NewMix(s, 102, 0.85f);
            drive.Warmth = 10000f;
            ArpPart(drive, s, new[] { -1, 0, -1, 2, -1, 1, -1, 3 }, 0.5f, 69, 86, 0.075f, new Bus(0.85f, 0f, 0.5f, 0.2f), Inst.Kalimba, 0.05f, null, 0.4f);
            PercPart(drive, s, new[] { "x.......x......." }, 0.17f, new Bus(0.8f, 0f, 0.2f), Inst.Kick);
            PercPart(drive, s, new[] { "....o.......o...", "....o.......o.o." }, 0.035f, new Bus(0.6f, 0.3f, 0.3f), Inst.Brush, 0.08f);
            for (int bar = 0; bar < s.bars; bar++)
                Inst.Pad(drive, s.T(bar * 4), 4f * s.Beat - 0.05f, Fold(LanternBass[bar], 36f, 47.5f), 0.14f, new Bus(0.9f, 0f, 0.1f), Inst.SubBass);

            RenderedTrack r = Pack(bed, drive, 0.12f); Stamp(r, s);
            r.sting = ArrivalSting(s, 301, (m, t, n, v, b) => Inst.Celesta(m, t, n, v, b));
            return r;
        }

        static RenderedTrack GlowReef()
        {
            Score s = new Score
            {
                key = 52, bpm = 60, penta = MajorPenta,
                chords = new[] { C(0, Maj9), C(9, M9), C(5, Maj7s11), C(7, Sus2), C(0, Maj7), C(4, M7), C(9, M11), C(7, Sus47) },
            };
            Mix bed = NewMix(s, 111, 0.9f, 0.3f);
            PadPart(bed, s, 59, 76, 0.14f, new Bus(1f, 0f, 0.6f), Inst.GlassPad);
            BellPart(bed, s, 0.9f, 67, 81, 0.14f, new Bus(0.8f, 0f, 0.65f, 0.3f), Inst.Glass);
            MelodyPart(bed, s, 64, 79, 0.2f, new Bus(0.8f, -0.15f, 0.5f, 0.25f), (m, t, d, n, v, b) => Inst.Kalimba(m, t, n, v, b), ".A.a.B.A");
            Bubbles(bed, s, 16, 0.07f, new Bus(0.7f, 0f, 0.5f));
            RootPart(bed, s, 40f, 0.2f, new Bus(0.9f, 0f, 0.2f), Inst.SubBass);

            Mix drive = NewMix(s, 112, 0.86f);
            ArpPart(drive, s, new[] { 0, 2, 1, 3, 2, 4, 1, 3 }, 0.5f, 57, 74, 0.24f, new Bus(0.9f, 0f, 0.4f, 0.12f), Inst.Marimba, 0f,
                    new[] { 1f, 0.6f, 0.6f, 0.9f, 0.6f, 0.6f, 0.9f, 0.6f });
            PercPart(drive, s, new[] { "x.......x......." }, 0.24f, new Bus(0.8f, 0f, 0.3f), Inst.FrameDrum);
            PercPart(drive, s, new[] { "......x.......x." }, 0.05f, new Bus(0.6f, 0.3f, 0.3f), Inst.Brush);
            BassPart(drive, s, 40f, 0.28f, new Bus(0.9f, 0f, 0.1f), "R.....R...F.R...", Inst.PluckBass);

            RenderedTrack r = Pack(bed, drive, 0.12f); Stamp(r, s);
            r.sting = ArrivalSting(s, 311, Inst.Glass);
            return r;
        }

        static RenderedTrack SunsetChannel()
        {
            Score s = new Score
            {
                key = 55, bpm = 70, penta = MajorPenta,
                chords = new[] { C(0, Add9), C(9, M7), C(5, Maj9), C(7, Sus2), C(0, Add9), C(4, M7), C(9, M9), C(10, Maj7) },
            };
            Mix bed = NewMix(s, 121, 0.86f);
            PadPart(bed, s, 59, 76, 0.13f, new Bus(1f, 0f, 0.5f), Inst.WarmPad);
            ArpPart(bed, s, new[] { 0, 1, 2, 3 }, 1f, 55, 74, 0.18f, new Bus(0.9f, -0.1f, 0.4f, 0.15f), Inst.Harp);
            MelodyPart(bed, s, 64, 79, 0.22f, new Bus(0.8f, 0.15f, 0.55f, 0.18f), Inst.Flute, "A.a.B.a.");
            Sparkles(bed, s, 4, 79, 91, 0.05f, new Bus(0.6f, 0f, 0.8f, 0.3f));

            Mix drive = NewMix(s, 122, 0.82f);
            PercPart(drive, s, new[] { "x.....x.........", "x.....x.....x..." }, 0.24f, new Bus(0.8f, -0.1f, 0.3f), Inst.FrameDrum);
            PercPart(drive, s, new[] { "..o...o...o...o." }, 0.04f, new Bus(0.6f, 0.35f, 0.3f), Inst.Brush, 0.1f);
            BassPart(drive, s, 43f, 0.28f, new Bus(0.9f, 0f, 0.1f), "R..R..F.R..O.F..", Inst.PluckBass);
            ArpPart(drive, s, new[] { 0, 2, 1, 3, 2, 4, 3, 1 }, 0.5f, 62, 79, 0.14f, new Bus(0.85f, 0.1f, 0.4f, 0.2f), Inst.Harp);

            RenderedTrack r = Pack(bed, drive, 0.12f); Stamp(r, s);
            r.sting = ArrivalSting(s, 321, Inst.Harp);
            return r;
        }

        static RenderedTrack OrcaStrait()
        {
            Score s = new Score
            {
                key = 49, bpm = 56, penta = MinorPenta,
                chords = new[] { C(0, M9), C(8, Maj7), C(5, M11), C(7, Sus47), C(0, M9), C(3, Maj9), C(8, Maj7s11), C(7, Sus47) },
            };
            Mix bed = NewMix(s, 131, 0.93f, 0.25f);
            PadPart(bed, s, 56, 73, 0.14f, new Bus(1f, 0f, 0.65f), Inst.Harmonica);
            RootPart(bed, s, 37f, 0.2f, new Bus(0.9f, 0f, 0.4f), Inst.Drone);
            MelodyPart(bed, s, 68, 81, 0.2f, new Bus(0.8f, 0.2f, 0.6f, 0.35f), (m, t, d, n, v, b) => Inst.Celesta(m, t, n, v, b), "A.a.B.A.");
            Sparkles(bed, s, 5, 80, 91, 0.05f, new Bus(0.6f, 0f, 0.85f, 0.3f));

            Mix drive = NewMix(s, 132, 0.9f, 0.3f);
            BassPart(drive, s, 37f, 0.28f, new Bus(0.9f, 0f, 0.2f), "R...R...R...F...", Inst.PluckBass);
            PercPart(drive, s, new[] { "x...............", "................" }, 0.28f, new Bus(0.8f, 0f, 0.75f), Inst.Taiko);
            PadPart(drive, s, 49, 63, 0.08f, new Bus(0.9f, 0f, 0.5f), Inst.StringsTrem);

            RenderedTrack r = Pack(bed, drive, 0.115f); Stamp(r, s);
            r.sting = ArrivalSting(s, 331, (m, t, n, v, b) => Inst.Celesta(m, t, n, v, b));
            return r;
        }

        static RenderedTrack StormReach()
        {
            Score s = new Score
            {
                key = 50, bpm = 66, penta = MinorPenta,
                chords = new[] { C(0, M9), C(8, Maj7), C(5, M9), C(7, Sus47), C(0, M9), C(3, Maj9), C(8, Maj7s11), C(7, Sus47) },
            };
            Mix bed = NewMix(s, 141, 0.9f, 0.35f);
            PadPart(bed, s, 50, 67, 0.16f, new Bus(1f, 0f, 0.55f), Inst.DarkPad);
            PadPart(bed, s, 38, 52, 0.09f, new Bus(0.9f, 0f, 0.45f), Inst.StringsTrem);
            WhaleMoans(bed, s, 2, 0.12f, new Bus(0.8f, 0f, 0.85f, 0.2f));
            RootPart(bed, s, 26f, 0.22f, new Bus(0.9f, 0f, 0.2f), Inst.SubBass);

            Mix drive = NewMix(s, 142, 0.84f);
            PercPart(drive, s, new[] { "x.......x.......", "x.......x...o..." }, 0.24f, new Bus(0.8f, -0.15f, 0.4f), Inst.LowTom);
            PercPart(drive, s, new[] { "x...............", "................" }, 0.32f, new Bus(0.85f, 0f, 0.6f), Inst.Taiko);
            HeldArpPart(drive, s, new[] { 0, 2, 4, 2, 0, 2, 3, 2 }, 0.5f, 50, 66, 0.14f, new Bus(0.85f, 0.1f, 0.4f), (m, t, d, n, v, b) => Inst.Pad(m, t, d, n, v, b, Inst.Spiccato), 0.6f);


            RenderedTrack r = Pack(bed, drive, 0.12f); Stamp(r, s);
            r.sting = ArrivalSting(s, 341, Inst.Glass);
            return r;
        }

        static RenderedTrack AuroraDeep()
        {
            Score s = new Score
            {
                key = 53, bpm = 58, penta = MajorPenta,
                chords = new[] { C(0, Maj9), C(4, M7), C(9, M9), C(5, Maj7s11), C(0, SixNine), C(2, M9), C(5, Maj9), C(7, Sus47) },
            };
            Mix bed = NewMix(s, 151, 0.94f, 0.2f);
            ChoirPart(bed, s, 57, 72, 0.13f, new Bus(1f, 0f, 0.7f), 0);
            BellPart(bed, s, 0.9f, 72, 86, 0.12f, new Bus(0.8f, 0f, 0.7f, 0.35f), Inst.Glass);
            ArpPart(bed, s, new[] { 0, 2, 4, 1, 3, 5, 2, 4 }, 1f, 65, 84, 0.13f, new Bus(0.85f, 0f, 0.5f, 0.3f), Inst.Harp);
            RootPart(bed, s, 29f, 0.2f, new Bus(0.9f, 0f, 0.3f), Inst.SubBass);
            Sparkles(bed, s, 6, 79, 91, 0.05f, new Bus(0.6f, 0f, 0.85f, 0.35f));

            Mix drive = NewMix(s, 152, 0.9f, 0.25f);
            ArpPart(drive, s, new[] { 0, 1, 2, 3, 4, 5, 4, 3, 2, 3, 4, 5, 6, 5, 4, 2 }, 0.5f, 62, 84, 0.12f, new Bus(0.8f, 0f, 0.5f, 0.32f), Inst.Kalimba);
            PercPart(drive, s, new[] { "x...............", "x.......x......." }, 0.22f, new Bus(0.8f, 0f, 0.25f), Inst.Kick);
            PadPart(drive, s, 53, 67, 0.07f, new Bus(0.9f, 0f, 0.6f), Inst.Brass);

            RenderedTrack r = Pack(bed, drive, 0.115f); Stamp(r, s);
            r.sting = ArrivalSting(s, 351, Inst.Glass);
            return r;
        }

        // The slowest, lowest piece: a bowed drone and a glass harmonica, a music-box motif that comes and
        // goes, deep cello glides where other zones have whale song, and only a soft frame drum and brushes.
        static RenderedTrack KrakenHollow()
        {
            Score s = new Score
            {
                key = 51, bpm = 56, penta = MinorPenta,
                chords = new[] { C(0, M9), C(5, Add9), C(0, M11), C(10, Maj9), C(3, Maj7), C(5, Sus2), C(0, M9), C(10, Sus47) },
            };
            Mix bed = NewMix(s, 161, 0.94f, 0.3f);
            PadPart(bed, s, 55, 72, 0.13f, new Bus(1f, 0f, 0.7f), Inst.Harmonica);
            RootPart(bed, s, 31f, 0.22f, new Bus(0.9f, 0f, 0.35f), Inst.Drone);
            MelodyPart(bed, s, 70, 84, 0.15f, new Bus(0.75f, 0.15f, 0.7f, 0.4f), (m, t, d, n, v, b) => Inst.MusicBox(m, t, n, v, b), "A..B.a..");
            CelloGlides(bed, s, 3, 0.11f, new Bus(0.85f, 0f, 0.7f, 0.15f));
            Sparkles(bed, s, 4, 78, 89, 0.04f, new Bus(0.55f, 0f, 0.85f, 0.35f));

            Mix drive = NewMix(s, 162, 0.9f, 0.35f);
            PercPart(drive, s, new[] { "x.......o.......", "x.....o...o....." }, 0.24f, new Bus(0.8f, -0.1f, 0.5f), Inst.FrameDrum);
            PercPart(drive, s, new[] { "..o...o...o...o.", "..o...o...o.o.o." }, 0.05f, new Bus(0.6f, 0.25f, 0.4f), Inst.Brush);
            BassPart(drive, s, 39f, 0.24f, new Bus(0.9f, 0f, 0.25f), "R.......F.......", Inst.PluckBass);
            PadPart(drive, s, 46, 60, 0.07f, new Bus(0.9f, 0f, 0.5f), Inst.StringsLong);

            RenderedTrack r = Pack(bed, drive, 0.11f); Stamp(r, s);
            r.sting = ArrivalSting(s, 361, (m, t, n, v, b) => Inst.MusicBox(m, t, n, v, b));
            return r;
        }

        /// <summary>Slow bowed slides low in the key: the deep's voice in Kraken Hollow.</summary>
        static void CelloGlides(Mix m, Score s, int count, float vel, Bus b)
        {
            for (int i = 0; i < count; i++)
            {
                double t0 = s.Seconds * (i + 0.15f + m.Range(0f, 0.5f)) / count;
                float root = Synth.Hz(s.key - 12 + s.penta[m.Rng.Next(s.penta.Length)]);
                float[] hz = { root, root, root * 1.335f, root * 1.19f, root * 1.12f, root };
                Inst.Glide(m, t0, m.Range(5f, 7f), hz, vel, b.With(1f, m.Range(-0.4f, 0.4f)), new[] { 1f, 0.6f, 0.42f, 0.25f, 0.15f, 0.08f }, 5f, 12f, 520f, 1.2f, 2.2f, 0.08f);
            }
        }

        /// <summary>A zone's arrival: a harp sweep up its scale, a bell on the tonic, a chord swelling under.</summary>
        static float[] ArrivalSting(Score s, int seed, Pluck bell)
        {
            Mix m = new Mix(4f, 5f, false, seed);
            m.Room = 0.9f; m.EchoTime = s.Beat * 0.75f;
            List<int> notes = ScaleNotes(s, s.key + 12, s.key + 31);
            for (int i = 0; i < notes.Count && i < 11; i++)
                Inst.HarpTone(m, i * 0.085, notes[i], 0.22f + i * 0.012f, new Bus(0.9f, -0.5f + i * 0.09f, 0.45f, 0.15f), 2f, 0.5f);
            bell(m, 0.95, s.key + 19, 0.32f, new Bus(0.9f, 0f, 0.6f, 0.3f));
            bell(m, 1.05, s.key + 24, 0.18f, new Bus(0.8f, 0.3f, 0.6f, 0.3f));
            foreach (float n in Voicing(s, s.chords[0], s.key + 7, s.key + 22, false))
                Inst.Pad(m, 0.2, 2.2f, n, 0.12f, new Bus(1f, 0f, 0.6f), Inst.WarmPad);
            return Loudness.Clip(m.Finish());
        }

        // ================================================================== bosses

        static RenderedTrack BossPiece(int zone)
        {
            float[] bpms = { 100f, 104f, 108f, 112f, 120f, 96f, 92f };
            int key = ZoneKey[zone];
            Chord[] chords = zone == 5
                ? new[] { C(0, MinAdd9), C(8, Maj), C(3, Maj), C(10, Maj), C(5, Min), C(8, Maj7), C(10, Maj), C(0, Add9) }
                : new[] { C(0, MinAdd9), C(8, Maj), C(3, Maj), C(10, Maj), C(0, MinAdd9), C(8, Maj7), C(5, M7), C(7, Sus4) };
            Score s = new Score { key = key, bpm = bpms[zone], penta = MinorPenta, chords = chords };
            int seed = 500 + zone * 10;

            // -------- core: drums, ostinato, bass, pad and brass
            Mix core = NewMix(s, seed + 1, 0.8f, 0.4f);
            if (zone == 0)
            {
                PercPart(core, s, new[] { "X.....x.X...x...", "X.....x.X...x.x." }, 0.5f, new Bus(0.85f, -0.1f, 0.3f), Inst.FrameDrum);
                PercPart(core, s, new[] { "....x.......x...", "....x.......x.xx" }, 0.32f, new Bus(0.75f, 0.15f, 0.3f), Inst.FrameSlap);
                PercPart(core, s, new[] { "x...............", "x.......x......." }, 0.45f, new Bus(0.85f, 0f, 0.5f), Inst.Taiko);
            }
            else
            {
                PercPart(core, s, new[] { "X.....x.X...x...", "X.....x.X...x.x.", "X.....x.X...x...", "X..x..x.X.x.xxxx" }, 0.62f, new Bus(0.85f, 0f, 0.45f), Inst.Taiko);
                PercPart(core, s, new[] { "....x.......x...", "....x.......x..x" }, 0.34f, new Bus(0.75f, -0.2f, 0.3f), Inst.LowTom);
            }
            PercPart(core, s, new[] { "................", "................", "................", "........x.x.xXxX" }, 0.42f, new Bus(0.75f, 0.2f, 0.3f), Inst.HighTom);

            int lo = key + 2, hi = key + 21;
            switch (zone)
            {
                case 0: ArpPart(core, s, new[] { 0, 0, 2, 0, 3, 0, 2, 1 }, 0.5f, lo, hi, 0.25f, new Bus(0.9f, 0f, 0.3f, 0.12f), Inst.Harp); break;
                case 1: ArpPart(core, s, new[] { 0, 2, 1, 3 }, 0.5f, lo, hi, 0.27f, new Bus(0.9f, 0f, 0.3f, 0.15f), Inst.Marimba); break;
                case 2: ArpPart(core, s, new[] { 0, 1, 2, 3, 2, 1 }, 0.25f, lo, hi + 5, 0.18f, new Bus(0.85f, 0f, 0.3f, 0.12f), Inst.Harp); break;
                case 3: ArpPart(core, s, new[] { 0, 2, 4, 2 }, 0.5f, lo + 12, hi + 12, 0.2f, new Bus(0.85f, 0.1f, 0.45f, 0.2f), (m, t, n, v, b) => Inst.Celesta(m, t, n, v, b)); break;
                case 5: ArpPart(core, s, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 0.25f, lo + 12, hi + 12, 0.14f, new Bus(0.8f, 0f, 0.45f, 0.25f), Inst.Kalimba); break;
            }
            if (zone == 6)   // strings coiling in 3+3+2
                HeldArpPart(core, s, new[] { 0, 1, 2, 0, 1, 2, 3, 2 }, 0.5f, key - 3, key + 14, 0.22f, new Bus(0.85f, 0f, 0.3f),
                            (m, t, d, n, v, b) => Inst.Pad(m, t, d, n, v, b, Inst.Spiccato), 0.5f);
            else if (zone >= 2)
                HeldArpPart(core, s, new[] { 0, 0, 1, 0, 2, 0, 1, 0 }, zone == 4 ? 0.25f : 0.5f, key - 3, key + 14, 0.2f, new Bus(0.85f, 0f, 0.3f),
                            (m, t, d, n, v, b) => Inst.Pad(m, t, d, n, v, b, Inst.Spiccato), 0.5f);
            BassPart(core, s, key - 24, 0.32f, new Bus(0.9f, 0f, 0.1f), "R.R.R.R.R.R.F.O.", Inst.PluckBass);
            PadPart(core, s, key + 2, key + 19, 0.1f, new Bus(0.9f, 0f, 0.45f), Inst.DarkPad);
            PadPart(core, s, key - 5, key + 9, 0.085f, new Bus(0.85f, 0f, 0.4f), Inst.Brass, false);
            if (zone == 4) WhaleMoans(core, s, 1, 0.1f, new Bus(0.8f, 0f, 0.8f, 0.2f));

            // -------- rage: a lead melody, more drums, voices
            Mix rage = NewMix(s, seed + 2, 0.82f, 0.4f);
            int mlo = key + 12, mhi = key + 27;
            switch (zone)
            {
                case 0: case 2: MelodyPart(rage, s, mlo, mhi, 0.3f, new Bus(0.85f, 0.1f, 0.4f, 0.15f), Inst.Flute, "AaBaAaBb"); break;
                case 1: case 3: MelodyPart(rage, s, mlo + 5, mhi + 7, 0.28f, new Bus(0.85f, 0.1f, 0.5f, 0.25f), (m, t, d, n, v, b) => Inst.Glass(m, t, n, v, b), "AaBaAaBb"); break;
                default: MelodyPart(rage, s, mlo - 5, mhi - 5, 0.2f, new Bus(0.85f, 0f, 0.4f, 0.1f), (m, t, d, n, v, b) => Inst.Pad(m, t, d, n, v, b, Inst.Brass), "AaBaAaBb", 1f); break;
            }
            PercPart(rage, s, new[] { "..x...x...x...x.", "..x...x...x.x.x.", "..x...x...x...x.", "x.x.x.x.x.x.xxxx" }, 0.22f, new Bus(0.75f, 0.25f, 0.3f), Inst.HighTom);
            PercPart(rage, s, new[] { "xoxoxoxoxoxoxoxo" }, 0.05f, new Bus(0.6f, -0.3f, 0.3f), Inst.Brush);
            if (zone >= 4) ChoirPart(rage, s, key + 2, key + 17, 0.11f, new Bus(0.9f, 0f, 0.6f), zone == 5 ? 0 : 1);
            else PadPart(rage, s, key + 12, key + 26, 0.07f, new Bus(0.85f, 0f, 0.5f), Inst.StringsLong);
            Risers(rage, s, 4, 2f, 0.12f, new Bus(0.7f, 0f, 0.5f));

            RenderedTrack r = Pack(core, rage, 0.14f); Stamp(r, s);
            r.sting = BossIntroSting(s, seed + 3);
            r.sting2 = BossCalmedSting(s, seed + 4);
            return r;
        }

        static float[] BossIntroSting(Score s, int seed)
        {
            Mix m = new Mix(4f, 5f, false, seed);
            m.Room = 0.88f;
            Inst.Riser(m, 0.0, 1.2f, 0.25f, new Bus(0.8f, 0f, 0.6f));
            Inst.Taiko(m, 1.2, 1f, new Bus(0.9f, 0f, 0.6f));
            Inst.Taiko(m, 1.62, 0.8f, new Bus(0.9f, -0.2f, 0.6f));
            Inst.Taiko(m, 1.95, 0.9f, new Bus(0.9f, 0.2f, 0.6f));
            Inst.Taiko(m, 2.3, 1f, new Bus(0.9f, 0f, 0.7f));
            foreach (float n in Voicing(s, s.chords[0], s.key - 5, s.key + 12, false))
                Inst.Pad(m, 1.2, 2.2f, n, 0.16f, new Bus(1f, 0f, 0.5f), Inst.Brass);
            Inst.Pad(m, 1.2, 2.4f, s.key - 24, 0.4f, new Bus(1f, 0f, 0.2f), Inst.SubBass);
            return Loudness.Clip(m.Finish());
        }

        static float[] BossCalmedSting(Score s, int seed)
        {
            Mix m = new Mix(4f, 6f, false, seed);
            m.Room = 0.92f; m.Damp = 0.25f; m.EchoTime = 0.3f;
            int[] major = { 0, 4, 7, 14 };
            Score bright = new Score { key = s.key, bpm = s.bpm, penta = MajorPenta, chords = new[] { C(0, major) } };
            List<int> notes = ScaleNotes(bright, s.key + 12, s.key + 36);
            for (int i = 0; i < notes.Count && i < 14; i++)
                Inst.HarpTone(m, i * 0.06, notes[i], 0.2f + i * 0.01f, new Bus(0.9f, -0.6f + i * 0.09f, 0.5f, 0.2f), 2.2f, 0.5f);
            Inst.Glass(m, 0.85, s.key + 24, 0.4f, new Bus(0.9f, -0.2f, 0.7f, 0.3f));
            Inst.Glass(m, 0.95, s.key + 28, 0.3f, new Bus(0.9f, 0.2f, 0.7f, 0.3f));
            Inst.Glass(m, 1.05, s.key + 31, 0.28f, new Bus(0.9f, 0f, 0.7f, 0.3f));
            foreach (float n in Voicing(bright, bright.chords[0], s.key + 4, s.key + 19, false))
                Inst.Choir(m, 0.3, 2.6f, n, 0.12f, new Bus(1f, 0f, 0.6f), 0, 0.6f, 2f);
            return Loudness.Clip(m.Finish());
        }
    }
}
