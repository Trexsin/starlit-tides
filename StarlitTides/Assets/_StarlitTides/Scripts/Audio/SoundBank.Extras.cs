// SoundBank.Extras: the orb voice (a tapped glass) and the sounds for moments that used to pass in silence: the
// multiplier topping out, the combo about to lapse, a boss being calmed bit by bit, a Captain's Log
// goal reached mid-run, an encounter survived, every kilometre sailed, sky strikes falling and landing,
// and the boat braking.
//
// Pickup sounds follow the arcade rules: the attack is the message (the glass's tick lands on the frame
// the orb is caught), the note says the chain is still climbing, and the ring is short so a fast chain
// reads as a melody instead of a smear.

using System;

namespace StarlitTides
{
    public static partial class SoundBank
    {
        /// <summary>The orb's scale: F# major pentatonic (F# G# A# C# D#). Rendered in F# because every zone's key
        /// is within a few semitones of it, so the chimes keep the same bright register in every zone.</summary>
        public static readonly int[] OrbScale = { 0, 2, 4, 7, 9 };
        const int OrbRoot = 42;   // F#2
        /// <summary>Semitones from A to the key the orb is rendered in (AudioManager.OrbPitch).</summary>
        public const int OrbKeyFromA = -3;
        /// <summary>Orb takes 0..OrbRungs-1 climb for real (A#5 up to D#7); the OrbLoop takes after them repeat as an endless rising scale.</summary>
        public const int OrbRungs = 8, OrbLoop = 5;

        // A short glockenspiel bar (the family of every quick reward sound).
        static readonly float[] BarR = { 1f, 2.76f, 5.4f, 8.93f }, BarA = { 1f, 0.22f, 0.07f, 0.02f }, BarT = { 0.26f, 0.08f, 0.035f, 0.015f };
        // A small, round bell.
        static readonly float[] BellR = { 1f, 2f, 3f, 4.2f }, BellA = { 1f, 0.3f, 0.12f, 0.05f };

        // The orb is a tapped glass with an echo, "tung, tungg, tunggg", one step higher (and ringing a
        // little longer) for every orb of the chain. The first
        // eight walk up the pentatonic from A#5 to D#7, each a single clear glass. After that it becomes a
        // Shepard-Risset scale: every take is one degree rung in a couple of octaves, weighted by a bell
        // curve centred on D#7 (where the climb stopped), so each step moves every octave up while the top
        // one fades and a new bottom one fades in: the chain keeps rising for as long as it goes and never
        // turns piercing.
        static void OrbTake(int take, out int degree, out float centre, out float width, out float vel)
        {
            int step = take < OrbRungs ? take + 2 : OrbRungs + 2 + (take - OrbRungs);   // the climb starts on A#
            degree = step % 5;
            if (take < OrbRungs)
            {
                centre = OrbRoot + 36 + OrbScale[degree] + 12 * (step / 5);   // A#5 ... D#7
                width = 3.5f;   // narrow: one glass, no octaves under it
                vel = 0.7f + 0.03f * take;
            }
            else
            {
                centre = 99f;  // where the climb stopped (D#7), so the first loop step lands above it, not below
                width = 6f;
                vel = 0.95f;
            }
        }

        // A struck glass: the bending modes of a goblet (each split in two a hair apart, so it shimmers),
        // the fundamental carrying the note and ringing longest, the upper modes bright but brief.
        static readonly float[] GlassR = { 1f, 1.0016f, 2.32f, 2.326f, 4.24f, 6.62f };
        static readonly float[] GlassA = { 0.62f, 0.38f, 0.15f, 0.08f, 0.05f, 0.015f };
        static readonly float[] GlassT = { 1.1f, 1f, 0.3f, 0.28f, 0.1f, 0.05f };

        /// <summary>One glass. 'ring' stretches the fundamental (tung, tungg, tunggg as the chain grows).</summary>
        static void Glass(Mix m, double t, float midi, float vel, Bus b, float ring)
        {
            float[] taus = (float[])GlassT.Clone();
            taus[0] *= ring; taus[1] *= ring;
            Inst.Modal(m, t, midi, vel, b, GlassR, GlassA, taus, 0.4f, 0f, 4f);
            // The tap: a soft fingertip on the rim, felt more than heard.
            NoiseShape(m, t, 0.004f, 4200f, 3800f, 1.2f, 0, 0.0006f, 0.002f, vel * 0.05f, b);
        }

        /// <summary>The orb's own render: unlike other one-shots it keeps its room and a ping-pong echo, so
        /// each glass rings on and answers itself softly while the chain climbs.</summary>
        static float[] OrbShot(int seed, Action<Mix> draw)
        {
            Mix m = new Mix(0.4f, 2.2f, false, seed);
            m.Room = 0.75f; m.Damp = 0.6f; m.PreDelay = 0.02f; m.Warmth = 8500f;   // a rounder, warmer glass
            m.EchoTime = 0.21f; m.EchoFeedback = 0.3f;
            draw(m);
            float[] o = m.Finish();
            int fadeFrom = m.Length + (int)(1.2f * Rate), end = m.Frames;
            for (int i = fadeFrom; i < end; i++)
            {
                float x = 1f - (i - fadeFrom) / (float)Math.Max(1, end - fadeFrom);
                o[i * 2] *= x * x; o[i * 2 + 1] *= x * x;
            }
            return Trim(Loudness.Clip(o));
        }

        static void OrbGlass(Mix m, int take, bool dare)
        {
            int degree; float centre, width, vel;
            OrbTake(take, out degree, out centre, out width, out vel);
            float ring = 1f + 0.07f * Math.Min(take, 10);
            for (int o = 0; o < 7; o++)
            {
                float midi = OrbRoot + OrbScale[degree] + 12 * o;
                float x = (midi - centre) / width;
                // The bell curve, tilted 3 dB an octave towards the top: left level, the lower glass would pull
                // the ear down an octave.
                float w = (float)(Math.Exp(-0.5 * x * x) * Math.Pow(2.0, (midi - centre) / 24.0));
                if (w < 0.06f || midi > 111f) continue;
                float pan = Math.Max(-0.3f, Math.Min(0.3f, (midi - centre) / 30f));
                Glass(m, 0, midi, vel * w, new Bus(0.8f, pan, 0.35f, 0.35f), ring);
                if (dare) Glass(m, 0.04, midi + 7, vel * w * 0.5f, new Bus(0.8f, -pan, 0.4f, 0.4f), ring);   // the risky orb: a second glass a fifth up
            }
        }

        static void ExtraEffects(Action<string, float[]> add, ref int seed)
        {
            // ---- the combo
            add("combo_max", Shot(0.8f, 0.5f, ++seed, m =>        // the multiplier is full: a swell into a bright, open chord
            {
                m.Warmth = 13000f;
                // The chord lands on the catch (no wind-up: a reward that arrives late feels detached), then it blooms.
                int[] n = { 76, 81, 85, 88 };
                for (int i = 0; i < n.Length; i++) Inst.Modal(m, i * 0.012, n[i], 0.45f, new Bus(0.8f, -0.45f + i * 0.3f, 0.3f), BarR, BarA, BarT, 0.8f);
                Inst.Modal(m, 0, 69, 0.5f, new Bus(0.8f, 0f, 0.3f), BellR, BellA, new[] { 0.6f, 0.3f, 0.15f, 0.07f }, 1f);
                Inst.Drum(m, 0, 0.5f, new Bus(0.8f, 0f, 0.05f), 60f, 50f, 0.02f, 0.12f, 800f, 0.01f, 0.1f, 0.4f);
                NoiseShape(m, 0.05, 0.45f, 4500f, 7000f, 0.7f, 0, 0.08f, 0.14f, 0.12f, new Bus(0.6f, 0f, 0.4f), -0.6f, 0.6f);
            }, 0.9f, 0.45f, true));

            add("combo_tick", Shot(0.05f, 0.08f, ++seed, m =>     // the combo is about to lapse: a dry clock tick
                Inst.Wood(m, 0, 1500f, 0.6f, new Bus(0.75f, 0f, 0.05f)), 0.5f, 0.15f));

            // ---- bosses, encounters, the log, the distance
            add("calm_gain", Shot(0.45f, 0.4f, ++seed, m =>       // a boss calmed a little: two soft bells settling down a fourth, a hush of air
            {
                Inst.Modal(m, 0, 81, 0.45f, new Bus(0.8f, 0.15f, 0.3f), BellR, BellA, new[] { 0.35f, 0.15f, 0.08f, 0.04f }, 3f);
                Inst.Modal(m, 0.08, 76, 0.5f, new Bus(0.8f, -0.15f, 0.3f), BellR, BellA, new[] { 0.45f, 0.18f, 0.08f, 0.04f }, 3f);
                NoiseShape(m, 0, 0.35f, 2200f, 900f, 0.7f, 1, 0.08f, 0.12f, 0.2f, new Bus(0.6f, 0f, 0.2f));
            }, 0.7f, 0.45f, true));

            add("log_goal", Shot(0.6f, 0.45f, ++seed, m =>        // a Captain's Log goal reached: a quill stroke, then "ding-ding"
            {
                m.Warmth = 12000f;
                NoiseShape(m, 0, 0.12f, 3500f, 5500f, 1.2f, 0, 0.02f, 0.04f, 0.25f, new Bus(0.6f, 0f, 0.05f), -0.3f, 0.3f);
                Inst.Modal(m, 0.1, 88, 0.45f, new Bus(0.8f, -0.15f, 0.3f), BellR, BellA, new[] { 0.4f, 0.2f, 0.1f, 0.05f }, 1f);
                Inst.Modal(m, 0.2, 93, 0.5f, new Bus(0.8f, 0.15f, 0.3f), BellR, BellA, new[] { 0.5f, 0.22f, 0.1f, 0.05f }, 1f);
            }, 0.8f, 0.45f, true));

            add("encounter_clear", Shot(0.6f, 0.4f, ++seed, m =>  // the danger has passed: a breath out and a low, open fifth
            {
                NoiseShape(m, 0, 0.5f, 1400f, 450f, 0.7f, 1, 0.1f, 0.18f, 0.35f, new Bus(0.7f, 0f, 0.2f));
                Inst.HarpTone(m, 0.06, 57, 0.4f, new Bus(0.8f, -0.1f, 0.3f), 0.6f, 0.45f);
                Inst.HarpTone(m, 0.11, 64, 0.35f, new Bus(0.8f, 0.1f, 0.3f), 0.6f, 0.45f);
            }, 0.6f, 0.45f));

            add("milestone", Shot(0.9f, 0.55f, ++seed, m =>       // another kilometre: a buoy bell passing, a knock of its frame
            {
                Inst.Modal(m, 0, 69, 0.55f, new Bus(0.8f, 0f, 0.35f), new[] { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.51f },
                           new[] { 0.6f, 1f, 0.5f, 0.3f, 0.35f, 0.12f }, new[] { 1.1f, 0.8f, 0.6f, 0.4f, 0.3f, 0.18f }, 2f);
                Inst.Wood(m, 0.005, 900f, 0.25f, new Bus(0.7f, 0f, 0.1f));
            }, 0.7f, 0.5f));

            // ---- sky strikes (SeaEventDirector.Slam)
            add("star_fall", Shot(0.3f, 0.12f, ++seed, m =>       // a star dropping out of the sky: a falling whistle
            {
                m.Warmth = 12000f;
                Inst.Glide(m, 0, 0.3f, new[] { 2600f, 1500f, 750f }, 0.35f, new Bus(0.7f, 0f, 0.15f), new[] { 1f, 0.15f }, 0f, 0f, 0f, 0.03f, 0.03f);
                NoiseShape(m, 0, 0.3f, 7000f, 2500f, 0.8f, 0, 0.05f, 0.4f, 0.18f, new Bus(0.6f, 0f, 0.1f));
            }, 0.7f, 0.3f));

            add("strike_impact", Shot(0.6f, 0.4f, ++seed, m =>   // it lands: a crack, a deep boom and the sea thrown up
            {
                NoiseShape(m, 0, 0.06f, 3500f, 1500f, 0.7f, 2, 0.0005f, 0.015f, 0.6f, new Bus(0.8f, 0f, 0.1f));
                Inst.Drum(m, 0, 1f, new Bus(0.9f, 0f, 0.15f), 46f, 70f, 0.03f, 0.22f, 600f, 0.02f, 0.35f, 0.6f);
                Splash(m, 0.015, 0.55f, new Bus(0.6f, 0f, 0.2f));
            }, 0.9f, 0.5f));

            // ---- the boat
            add("brake", Shot(0.45f, 0.25f, ++seed, m =>         // backing water: a low rush of drag along the hull
            {
                NoiseShape(m, 0, 0.42f, 900f, 350f, 0.8f, 0, 0.05f, 0.16f, 0.6f, new Bus(0.75f, 0f, 0.1f), -0.2f, 0.2f);
                Lap(m, 0.05, 0.35f);
            }, 0.6f, 0.3f));

            // ---- abilities
            add("lotus", Shot(1.6f, 1.6f, ++seed, m =>            // a lotus opens on the water: paper petals unfolding, a harp run up, one soft bell and a few bubbles
            {
                m.EchoTime = 0.2f;
                Flutter(m, 0, 0.4f, 20f, 0.35f, new Bus(0.7f, 0f, 0.3f));
                int[] run = { 69, 73, 76, 81, 85 };
                for (int i = 0; i < run.Length; i++) Inst.HarpTone(m, 0.03 + i * 0.055, run[i], 0.4f, new Bus(0.8f, -0.4f + i * 0.2f, 0.45f, 0.15f), 1.6f, 0.45f);
                Inst.Glass(m, 0.32, 88, 0.3f, new Bus(0.8f, 0f, 0.6f, 0.2f));
                for (int i = 0; i < 8; i++) Inst.Bubble(m, m.Range(0f, 0.5f), m.Range(300f, 800f), m.Range(0.06f, 0.14f), new Bus(0.6f, m.Range(-0.5f, 0.5f), 0.3f), m.Range(0.03f, 0.06f));
            }, 0.8f, 0.8f));
            add("breakwater", Shot(1.3f, 1.3f, ++seed, m =>       // a rock bursts: a crack, stones rattling back into the water, and light spilling out as a harp run
            {
                Inst.Drum(m, 0, 0.7f, new Bus(0.8f, 0f, 0.2f), 80f, 45f, 0.02f, 0.12f, 900f, 0.012f, 0.5f, 0.5f);
                NoiseShape(m, 0, 0.1f, 2600f, 900f, 0.8f, 1, 0.001f, 0.025f, 0.7f, new Bus(0.7f, 0f, 0.15f));
                for (int i = 0; i < 9; i++) Inst.Wood(m, 0.05 + i * 0.035 + m.Range(0f, 0.03f), m.Range(420f, 1300f), m.Range(0.12f, 0.3f), new Bus(0.6f, m.Range(-0.7f, 0.7f), 0.2f));
                Splash(m, 0.12, 0.4f, new Bus(0.5f, 0f, 0.25f));
                int[] run = { 73, 76, 81, 85 };
                for (int i = 0; i < run.Length; i++) Inst.HarpTone(m, 0.14 + i * 0.06, run[i], 0.32f, new Bus(0.8f, -0.3f + i * 0.2f, 0.45f, 0.15f), 1.3f, 0.5f);
            }, 0.8f, 0.8f));
            add("moon_mirror", Shot(0.8f, 1f, ++seed, m =>       // a breath of silver as the mirror goes up: short, so the moment stays clear
            {
                Inst.Glide(m, 0, 0.16f, new[] { 900f, 1700f }, 0.16f, new Bus(0.6f, 0f, 0.4f), new[] { 1f, 0.2f }, 0f, 0f, 0f, 0.01f, 0.06f);
                Inst.Glass(m, 0.01, 88, 0.28f, new Bus(0.7f, 0f, 0.5f, 0.15f));
            }));
            add("mirror_turn", Shot(1.5f, 1.4f, ++seed, m =>       // the parry: a bright strike on glass, then a chord opening upward
            {
                Inst.Drum(m, 0, 0.45f, new Bus(0.7f, 0f, 0.25f), 110f, 60f, 0.02f, 0.1f, 1400f, 0.01f, 0.4f, 0.5f);
                Inst.Glass(m, 0, 81, 0.6f, new Bus(0.85f, 0f, 0.5f, 0.2f));
                int[] run = { 81, 85, 88, 93 };
                for (int i = 0; i < run.Length; i++) Inst.HarpTone(m, 0.03 + i * 0.045, run[i], 0.4f, new Bus(0.8f, -0.3f + i * 0.2f, 0.45f, 0.15f), 1.4f, 0.55f);
                Inst.Sparkle(m, 0.24, 100, 0.25f, new Bus(0.6f, 0.3f, 0.6f, 0.2f));
            }, 0.8f, 0.8f));
            add("bottle_pour", Shot(1.5f, 1.3f, ++seed, m =>       // a cork, a glugging bottle, and warm light running out of it
            {
                Inst.Wood(m, 0, 620f, 0.35f, new Bus(0.7f, 0.1f, 0.2f));
                for (int i = 0; i < 9; i++) Inst.Bubble(m, 0.06 + i * 0.06, 320f + i * 45f, 0.26f, new Bus(0.7f, 0.1f, 0.3f), 0.05f);
                int[] run = { 69, 73, 76, 81 };
                for (int i = 0; i < run.Length; i++) Inst.HarpTone(m, 0.1 + i * 0.09, run[i], 0.36f, new Bus(0.8f, -0.2f + i * 0.15f, 0.45f, 0.15f), 1.5f, 0.4f);
            }, 0.8f, 0.8f));
            add("lantern_shut", Shot(1.2f, 1.1f, ++seed, m =>      // the shutter snaps to, and the light sinks into a low hush
            {
                Inst.Wood(m, 0, 480f, 0.45f, new Bus(0.75f, 0f, 0.15f));
                Inst.Wood(m, 0.05, 330f, 0.3f, new Bus(0.7f, 0.1f, 0.2f));
                Inst.Glide(m, 0.04, 0.5f, new[] { 520f, 170f }, 0.22f, new Bus(0.7f, 0f, 0.4f), new[] { 1f, 0.25f }, 0f, 0f, 0f, 0.03f, 0.25f);
                NoiseShape(m, 0.04, 0.8f, 700f, 220f, 0.8f, 0, 0.06f, 0.3f, 0.35f, new Bus(0.6f, 0f, 0.4f));
            }, 0.7f, 0.7f));
            add("mimic", Shot(1f, 0.9f, ++seed, m =>               // the little mimic has a go: a hop out of the water and a chirp of glass
            {
                for (int i = 0; i < 4; i++) Inst.Bubble(m, i * 0.05, 420f + i * 130f, 0.28f, new Bus(0.7f, -0.25f, 0.3f), 0.045f);
                Inst.Glass(m, 0.16, 85, 0.3f, new Bus(0.75f, -0.2f, 0.45f, 0.15f));
                Inst.Glass(m, 0.25, 93, 0.24f, new Bus(0.75f, 0.1f, 0.5f, 0.15f));
            }, 0.7f, 0.7f));
            add("tide_back", Shot(1.7f, 1.5f, ++seed, m =>         // the tide runs backwards: a harp run falling, water drawn in, and one bell where it lets go
            {
                NoiseShape(m, 0, 0.4f, 500f, 2200f, 0.8f, 0, 0.3f, 0.06f, 0.55f, new Bus(0.7f, 0f, 0.35f), -0.4f, 0.4f);
                int[] run = { 93, 88, 85, 81, 76, 73 };
                for (int i = 0; i < run.Length; i++) Inst.HarpTone(m, i * 0.055, run[i], 0.36f, new Bus(0.8f, 0.4f - i * 0.16f, 0.45f, 0.15f), 1.4f, 0.45f);
                Inst.Glass(m, 0.38, 81, 0.45f, new Bus(0.85f, 0f, 0.55f, 0.2f));
                Splash(m, 0.36, 0.3f, new Bus(0.5f, 0f, 0.3f));
            }, 0.8f, 0.8f));
        }
    }
}
