// SoundBank.Actions: the small sounds that let every action answer back. The menus and the harbour,
// setting sail, steering and wave slaps, pausing, shields, grabs, stuns, abilities coming ready, low
// light and relighting, perfect chains, gates, boss phases, the weather turning, events ending.
//
// Same rules as the rest of the bank, kept stricter here because these play often: rendered in A (the
// AudioManager pitches the tonal ones into the zone's key), only notes of the A major pentatonic, a
// clear attack so each sound reads at once, and short tails (Shot caps and fades them). Menu sounds are fixed takes
// (no random pitch): the same action always sounds the same, so it reads as an answer, not as noise.

using System;

namespace StarlitTides
{
    public static partial class SoundBank
    {
        static void ActionEffects(Action<string, float[]> add, ref int seed)
        {
            // ================================================================ menus and the harbour

            add("ui_hover", Shot(0.08f, 0.1f, ++seed, m =>          // a fingertip on a tine: a tiny, dry tick with a note in it
                Inst.Modal(m, 0, 93, 0.3f, new Bus(0.7f, 0f, 0.05f), BarR, BarA, new[] { 0.035f, 0.015f, 0.008f, 0.004f }, 0.8f), 0.4f, 0.2f));

            add("ui_back", Shot(0.6f, 0.6f, ++seed, m =>            // two notes stepping down: "back"
            {
                Inst.Kalimba(m, 0, 76, 0.32f, new Bus(0.75f, 0.1f, 0.3f));
                Inst.Kalimba(m, 0.075, 69, 0.3f, new Bus(0.75f, -0.1f, 0.3f));
                Flutter(m, 0, 0.16f, 30f, 0.18f, new Bus(0.6f, 0f, 0.2f));
            }, 0.6f, 0.5f));

            add("ui_open", Shot(0.9f, 1.2f, ++seed, m =>            // a chart unrolled: paper, a soft lift of air, two harp notes
            {
                Flutter(m, 0, 0.35f, 24f, 0.3f, new Bus(0.7f, -0.2f, 0.25f));
                NoiseShape(m, 0, 0.5f, 450f, 1500f, 0.7f, 1, 0.18f, 0.12f, 0.35f, new Bus(0.7f, 0f, 0.3f), -0.3f, 0.3f);
                Inst.HarpTone(m, 0.08, 57, 0.3f, new Bus(0.8f, -0.1f, 0.4f), 1.8f, 0.45f);
                Inst.HarpTone(m, 0.15, 64, 0.26f, new Bus(0.8f, 0.1f, 0.4f), 1.8f, 0.45f);
            }, 0.65f));

            add("ui_close", Shot(0.9f, 1.2f, ++seed, m =>           // the same chart rolled away
            {
                Flutter(m, 0, 0.3f, 22f, 0.25f, new Bus(0.7f, 0.2f, 0.25f));
                NoiseShape(m, 0, 0.45f, 1500f, 450f, 0.7f, 1, 0.05f, 0.14f, 0.3f, new Bus(0.7f, 0f, 0.3f), 0.3f, -0.3f);
                Inst.HarpTone(m, 0.04, 64, 0.26f, new Bus(0.8f, 0.1f, 0.4f), 1.6f, 0.45f);
                Inst.HarpTone(m, 0.11, 57, 0.3f, new Bus(0.8f, -0.1f, 0.4f), 1.8f, 0.45f);
            }, 0.6f));

            add("ui_tab", Shot(0.5f, 0.5f, ++seed, m =>             // a page turned, a light tap
            {
                Flutter(m, 0, 0.2f, 32f, 0.3f, new Bus(0.7f, 0f, 0.2f));
                Inst.Wood(m, 0.02, 1000f, 0.3f, new Bus(0.7f, 0f, 0.2f));
                Inst.Kalimba(m, 0.03, 81, 0.18f, new Bus(0.7f, 0f, 0.3f));
            }, 0.55f, 0.5f));

            add("ui_page", Shot(0.6f, 0.6f, ++seed, m =>            // turning a page of the Voyage Guide
            {
                Flutter(m, 0, 0.32f, 34f, 0.3f, new Bus(0.7f, -0.2f, 0.25f));
                NoiseShape(m, 0.02, 0.3f, 600f, 1300f, 0.8f, 0, 0.08f, 0.08f, 0.22f, new Bus(0.6f, 0f, 0.25f), -0.4f, 0.4f);
            }, 0.55f, 0.5f));

            add("ui_toggle_on", Shot(0.6f, 0.6f, ++seed, m =>
            {
                Inst.Kalimba(m, 0, 76, 0.3f, new Bus(0.75f, -0.1f, 0.3f));
                Inst.Kalimba(m, 0.06, 81, 0.3f, new Bus(0.75f, 0.1f, 0.3f));
            }, 0.55f, 0.5f));

            add("ui_toggle_off", Shot(0.6f, 0.6f, ++seed, m =>
            {
                Inst.Kalimba(m, 0, 81, 0.28f, new Bus(0.75f, 0.1f, 0.3f));
                Inst.Kalimba(m, 0.06, 76, 0.28f, new Bus(0.75f, -0.1f, 0.3f));
            }, 0.5f, 0.5f));

            add("ui_buy", Shot(1.4f, 1.8f, ++seed, m =>             // an upgrade bought: a warm root, a rising chord, pearls settling
            {
                Inst.HarpTone(m, 0, 57, 0.36f, new Bus(0.85f, 0f, 0.35f), 2.2f, 0.45f);
                int[] n = { 69, 73, 76 };
                for (int i = 0; i < n.Length; i++) Inst.Glass(m, 0.04 + i * 0.05, n[i], 0.3f, new Bus(0.8f, -0.25f + i * 0.25f, 0.5f, 0.15f));
                Inst.Celesta(m, 0.2, 81, 0.2f, new Bus(0.75f, 0f, 0.55f, 0.2f));
                for (int i = 0; i < 5; i++) Inst.Bubble(m, 0.1 + i * m.Range(0.03f, 0.06f), m.Range(1500f, 2300f), 0.08f, new Bus(0.6f, m.Range(-0.5f, 0.5f), 0.3f), 0.015f, 1.15f);
            }, 0.7f));

            add("ui_deny", Shot(0.5f, 0.5f, ++seed, m =>            // not enough pearls: two muffled knocks, low and gentle (never a buzzer)
            {
                Bus b = new Bus(0.8f, 0f, 0.2f);
                Inst.Modal(m, 0, 52, 0.55f, b, new[] { 1f, 2.3f }, new[] { 1f, 0.2f }, new[] { 0.09f, 0.03f }, 3f);
                Inst.Modal(m, 0.11, 50, 0.45f, b, new[] { 1f, 2.3f }, new[] { 1f, 0.2f }, new[] { 0.09f, 0.03f }, 3f);
            }, 0.55f, 0.4f));

            add("ui_claim", Shot(1.6f, 2f, ++seed, m =>             // pearls poured into the purse: a little cascade, then a warm note under it
            {
                int[] n = { 88, 85, 81, 78, 76, 73, 69 };
                for (int i = 0; i < n.Length; i++) Inst.Celesta(m, i * 0.05 + m.Range(0f, 0.012f), n[i], 0.17f + i * 0.012f, new Bus(0.75f, 0.45f - i * 0.15f, 0.5f, 0.15f));
                Inst.HarpTone(m, 0.32, 57, 0.32f, new Bus(0.85f, 0f, 0.4f), 2.2f, 0.45f);
                Inst.Glass(m, 0.34, 81, 0.18f, new Bus(0.8f, 0f, 0.6f, 0.2f));
            }, 0.7f));

            add("ui_refund", Shot(1.2f, 1.6f, ++seed, m =>          // everything given back: a soft fall of glass
            {
                int[] n = { 81, 76, 73, 69 };
                for (int i = 0; i < n.Length; i++) Inst.Glass(m, i * 0.08, n[i], 0.26f, new Bus(0.8f, 0.3f - i * 0.2f, 0.55f, 0.15f));
                NoiseShape(m, 0, 0.6f, 1600f, 400f, 0.7f, 1, 0.08f, 0.2f, 0.25f, new Bus(0.6f, 0f, 0.3f), 0.4f, -0.4f);
            }, 0.65f));

            add("ui_equip", Shot(1.4f, 1.8f, ++seed, m =>          // a new hull on the slip: canvas, a small bell
            {
                Flutter(m, 0, 0.5f, 18f, 0.4f, new Bus(0.7f, -0.3f, 0.3f));
                Inst.TempleBell(m, 0.08, 69, 0.18f, new Bus(0.8f, 0f, 0.55f));
                Inst.Glass(m, 0.12, 76, 0.24f, new Bus(0.8f, 0.2f, 0.55f, 0.15f));
            }, 0.7f));

            // ================================================================ the run

            add("set_sail", Shot(2.6f, 3f, ++seed, m =>            // the sail fills, the boat creaks off, a rolled chord, the harbour bell
            {
                m.EchoTime = 0.3f;
                Flutter(m, 0, 0.9f, 13f, 0.45f, new Bus(0.7f, -0.3f, 0.3f));
                NoiseShape(m, 0.1, 1.6f, 220f, 650f, 0.7f, 1, 0.5f, 0.6f, 0.5f, new Bus(0.8f, 0f, 0.3f), -0.2f, 0.2f);
                Creak(m, 0.2, 0.06f);
                int[] n = { 57, 64, 69, 73, 76 };
                for (int i = 0; i < n.Length; i++) Inst.HarpTone(m, 0.3 + i * 0.09, n[i], 0.26f, new Bus(0.85f, -0.4f + i * 0.2f, 0.45f, 0.15f), 2.4f, 0.45f);
                Inst.TempleBell(m, 0.85, 57, 0.22f, new Bus(0.85f, 0f, 0.7f));
            }, 0.8f));

            add("pause", Shot(1f, 1.4f, ++seed, m =>               // a slow breath out
            {
                NoiseShape(m, 0, 0.9f, 1500f, 280f, 0.7f, 1, 0.06f, 0.35f, 0.35f, new Bus(0.7f, 0f, 0.4f));
                Inst.Glass(m, 0.02, 64, 0.24f, new Bus(0.8f, 0.1f, 0.6f, 0.15f));
                Inst.Glass(m, 0.14, 57, 0.24f, new Bus(0.8f, -0.1f, 0.6f, 0.15f));
            }, 0.6f));

            add("resume", Shot(1f, 1.4f, ++seed, m =>              // and in again
            {
                NoiseShape(m, 0, 0.55f, 280f, 1500f, 0.7f, 1, 0.4f, 0.12f, 0.3f, new Bus(0.7f, 0f, 0.4f));
                Inst.Glass(m, 0.3, 64, 0.22f, new Bus(0.8f, -0.1f, 0.6f, 0.15f));
                Inst.Glass(m, 0.4, 69, 0.24f, new Bus(0.8f, 0.1f, 0.6f, 0.15f));
            }, 0.6f));

            // ================================================================ the boat

            for (int v = 0; v < 3; v++)                             // carving a hard turn: water peeling off the hull
                add("carve", Shot(0.8f, 0.6f, ++seed, m =>
                {
                    NoiseShape(m, 0, 0.6f, 420f + v * 60f, 1250f + v * 120f, 0.8f, 0, 0.14f, 0.2f, 0.6f, new Bus(0.8f, 0f, 0.25f));
                    NoiseShape(m, 0.08, 0.45f, 1800f, 2600f, 0.9f, 1, 0.1f, 0.12f, 0.12f, new Bus(0.6f, 0f, 0.25f));
                    for (int i = 0; i < 6; i++) Inst.Bubble(m, 0.15 + m.Range(0f, 0.35f), m.Range(500f, 1100f), 0.07f, new Bus(0.6f, m.Range(-0.4f, 0.4f), 0.2f), 0.025f);
                }, 0.7f, 0.5f));

            add("shield_block", Shot(1.2f, 1.4f, ++seed, m =>      // the bubble takes it: a soft dome "bong", a burst of bubbles
            {
                Inst.Modal(m, 0, 64, 0.6f, new Bus(0.85f, 0f, 0.45f), new[] { 1f, 2.4f, 4.1f }, new[] { 1f, 0.25f, 0.06f }, new[] { 0.6f, 0.2f, 0.07f }, 6f);
                NoiseShape(m, 0, 0.3f, 800f, 320f, 0.7f, 1, 0.01f, 0.08f, 0.3f, new Bus(0.7f, 0f, 0.3f));
                for (int i = 0; i < 16; i++) Inst.Bubble(m, m.Range(0.02f, 0.4f), m.Range(450f, 1300f), m.Range(0.08f, 0.18f), new Bus(0.65f, m.Range(-0.6f, 0.6f), 0.3f), m.Range(0.02f, 0.045f));
                Inst.Glass(m, 0.06, 76, 0.16f, new Bus(0.75f, 0f, 0.55f, 0.15f));
            }, 0.75f));

            add("grab", Shot(1.2f, 1.2f, ++seed, m =>              // an arm takes hold: a wet pull and a low groan
            {
                NoiseShape(m, 0, 0.4f, 380f, 900f, 1.4f, 0, 0.03f, 0.14f, 0.55f, new Bus(0.8f, 0f, 0.25f));
                for (int i = 0; i < 7; i++) Inst.Bubble(m, 0.04 + i * m.Range(0.03f, 0.07f), m.Range(280f, 480f), 0.14f, new Bus(0.65f, m.Range(-0.4f, 0.4f), 0.3f), 0.04f, 1.3f);
                Inst.Glide(m, 0.05, 1f, new[] { 72f, 60f, 54f }, 0.32f, new Bus(0.8f, 0f, 0.4f), new[] { 1f, 0.6f, 0.4f, 0.25f }, 0f, 0f, 380f, 0.15f, 0.4f, 0.35f);
            }, 0.75f));

            add("break_free", Shot(1.2f, 1.4f, ++seed, m =>        // torn loose: water rips away, the light lifts
            {
                NoiseShape(m, 0, 0.5f, 300f, 2200f, 0.7f, 1, 0.06f, 0.2f, 0.55f, new Bus(0.8f, 0f, 0.3f), -0.4f, 0.4f);
                Splash(m, 0.05, 0.3f, new Bus(0.6f, 0f, 0.3f));
                Inst.Glass(m, 0.18, 76, 0.26f, new Bus(0.8f, -0.1f, 0.55f, 0.15f));
                Inst.Glass(m, 0.26, 81, 0.26f, new Bus(0.8f, 0.1f, 0.55f, 0.15f));
            }, 0.75f));

            // ================================================================ gates

            add("gate", Shot(0.32f, 0.32f, ++seed, m =>             // threading a gap: air through the opening and one bright bar (stepped up the scale per gate)
            {
                m.Warmth = 12000f;
                NoiseShape(m, 0, 0.24f, 900f, 2600f, 0.9f, 0, 0.03f, 0.06f, 0.5f, new Bus(0.75f, 0f, 0.1f), -0.5f, 0.5f);
                Inst.Modal(m, 0, 76, 0.55f, new Bus(0.8f, 0f, 0.2f), BarR, BarA, BarT, 0.8f);
                Inst.Modal(m, 0, 64, 0.2f, new Bus(0.7f, 0f, 0.1f), new[] { 1f }, new[] { 1f }, new[] { 0.06f }, 1.5f);
            }, 0.9f, 0.35f, true));

            // ================================================================ light

            add("perfect_chain", Shot(0.7f, 0.45f, ++seed, m =>     // every orb of a chain: a quick run up, landing on a bright bell
            {
                m.Warmth = 13000f;
                int[] n = { 81, 85, 88, 93 };
                for (int i = 0; i < n.Length; i++) Inst.Modal(m, i * 0.05, n[i], 0.45f + 0.08f * i, new Bus(0.8f, -0.3f + i * 0.2f, 0.22f), BarR, BarA, BarT, 0.8f);
                Inst.Modal(m, 0.2, 93, 0.5f, new Bus(0.8f, 0f, 0.35f), BellR, BellA, new[] { 0.5f, 0.25f, 0.12f, 0.06f }, 1f);
                Inst.Modal(m, 0.2, 81, 0.3f, new Bus(0.8f, 0f, 0.3f), BellR, BellA, new[] { 0.45f, 0.2f, 0.1f, 0.05f }, 1f);
                NoiseShape(m, 0.15, 0.3f, 3000f, 8000f, 0.7f, 0, 0.05f, 0.08f, 0.18f, new Bus(0.6f, 0f, 0.3f), -0.5f, 0.5f);
            }, 0.75f, 0.45f, true));

            add("combo_step", Shot(0.3f, 0.3f, ++seed, m =>        // the multiplier steps up: a grace-note flick up a major triad and a soft thump under it
            {
                m.Warmth = 13000f;
                int[] n = { 81, 85, 88 };
                for (int i = 0; i < n.Length; i++) Inst.Modal(m, i * 0.03, n[i], 0.32f + 0.1f * i, new Bus(0.75f, -0.25f + 0.25f * i, 0.2f), BarR, BarA, BarT, 0.8f);
                Inst.Drum(m, 0, 0.4f, new Bus(0.8f, 0f, 0.03f), 95f, 70f, 0.015f, 0.06f, 1800f, 0.008f, 0.15f, 0.25f);
            }, 0.6f, 0.35f, true));

            add("low_light", Shot(2.2f, 2.4f, ++seed, m =>         // the lantern is low: a far-off buoy bell and a breath of low tone (a reminder, not an alarm)
            {
                Inst.TempleBell(m, 0, 57, 0.28f, new Bus(0.8f, 0f, 0.6f));
                Inst.Pad(m, 0, 1.4f, 45, 0.16f, new Bus(0.9f, 0f, 0.35f), Inst.SubBass);
            }, 0.6f));

            add("relight", Shot(2.6f, 3f, ++seed, m =>             // Second Wind: a breath in, a choir, a bell
            {
                Inst.Riser(m, 0, 0.7f, 0.22f, new Bus(0.75f, 0f, 0.5f));
                foreach (int c in new[] { 69, 73, 76 }) Inst.Choir(m, 0.6, 1.6f, c, 0.13f, new Bus(1f, 0f, 0.6f), 0, 0.3f, 1.3f);
                Inst.TempleBell(m, 0.7, 69, 0.3f, new Bus(0.85f, 0f, 0.6f));
                int[] n = { 81, 85, 88 };
                for (int i = 0; i < n.Length; i++) Inst.Glass(m, 0.72 + i * 0.06, n[i], 0.22f, new Bus(0.8f, -0.3f + i * 0.3f, 0.6f, 0.2f));
            }, 0.8f));

            // ================================================================ abilities and creatures

            add("ability_ready", Shot(0.25f, 0.3f, ++seed, m =>    // an ability has charged: one quiet bright bar and a breath of air
            {
                m.Warmth = 12000f;
                Inst.Modal(m, 0, 88, 0.45f, new Bus(0.8f, 0f, 0.25f), BarR, BarA, BarT, 1f);
                NoiseShape(m, 0, 0.18f, 4000f, 6500f, 0.8f, 0, 0.05f, 0.05f, 0.12f, new Bus(0.6f, 0.2f, 0.2f));
            }, 0.5f, 0.35f, true));

            add("stun", Shot(1.2f, 1.6f, ++seed, m =>              // a creature lulled: a soft low bell that bends down, a little glimmer
            {
                Inst.Modal(m, 0, 57, 0.5f, new Bus(0.85f, 0f, 0.5f), new[] { 1f, 2.76f }, new[] { 1f, 0.2f }, new[] { 0.8f, 0.25f }, 5f);
                Inst.Glide(m, 0, 0.7f, new[] { 330f, 300f, 275f }, 0.14f, new Bus(0.75f, 0f, 0.55f), new[] { 1f, 0.2f }, 0f, 0f, 0f, 0.05f, 0.4f);
                Inst.Sparkle(m, 0.1, 81, 0.1f, new Bus(0.6f, -0.3f, 0.6f, 0.2f));
                Inst.Sparkle(m, 0.17, 85, 0.08f, new Bus(0.6f, 0.3f, 0.6f, 0.2f));
            }, 0.7f));

            add("boss_phase", Shot(2.6f, 3f, ++seed, m =>          // a boss gathers itself: one deep drum, a bell, a drone
            {
                Inst.Taiko(m, 0, 0.5f, new Bus(0.85f, 0f, 0.45f));
                Inst.TempleBell(m, 0.02, 42, 0.34f, new Bus(0.85f, 0f, 0.6f));
                foreach (int c in new[] { 42, 49 }) Inst.Pad(m, 0.05, 1.6f, c, 0.1f, new Bus(1f, 0f, 0.5f), Inst.Drone);
            }, 0.8f));

            add("boss_rage", Shot(2.8f, 3f, ++seed, m =>           // enraged: two drums and a dark, low swell
            {
                Inst.Riser(m, 0, 0.5f, 0.2f, new Bus(0.75f, 0f, 0.4f));
                Inst.Taiko(m, 0.5, 0.6f, new Bus(0.85f, 0f, 0.45f));
                Inst.Taiko(m, 0.78, 0.45f, new Bus(0.85f, 0f, 0.45f));
                foreach (int c in new[] { 42, 45, 49 }) Inst.Pad(m, 0.5, 2f, c, 0.1f, new Bus(1f, 0f, 0.5f), Inst.DarkPad);
            }, 0.85f));

            // ================================================================ sea and weather

            add("event_end", Shot(1.6f, 2f, ++seed, m =>           // a sea event passes: a harp settling home
            {
                Inst.HarpTone(m, 0, 76, 0.26f, new Bus(0.85f, 0.15f, 0.45f, 0.15f), 2f, 0.45f);
                Inst.HarpTone(m, 0.12, 69, 0.3f, new Bus(0.85f, -0.15f, 0.45f, 0.15f), 2.2f, 0.45f);
                Inst.Glass(m, 0.24, 81, 0.18f, new Bus(0.8f, 0f, 0.6f, 0.2f));
            }, 0.65f));

            add("weather_storm", Shot(4f, 2.5f, ++seed, m =>       // a storm on the way: wind gathering, thunder far off
            {
                NoiseShape(m, 0, 3.6f, 180f, 650f, 0.7f, 1, 1.6f, 1.2f, 0.6f, new Bus(0.85f, 0f, 0.35f), -0.5f, 0.5f);
                NoiseShape(m, 1.2, 2.6f, 60f, 90f, 0.7f, 1, 0.6f, 1f, 0.8f, new Bus(0.9f, 0f, 0.3f));
            }, 0.7f));

            add("weather_clear", Shot(3f, 3f, ++seed, m =>         // the storm lifts: a breeze through a wind chime
            {
                NoiseShape(m, 0, 2.4f, 400f, 900f, 0.7f, 1, 0.9f, 0.8f, 0.3f, new Bus(0.75f, 0f, 0.4f), 0.4f, -0.4f);
                int[] pen = { 76, 78, 81, 83, 85, 88 };
                for (int i = 0; i < 7; i++) Inst.Glass(m, 0.3 + i * m.Range(0.18f, 0.32f), pen[m.Rng.Next(pen.Length)], m.Range(0.1f, 0.18f), new Bus(0.75f, m.Range(-0.7f, 0.7f), 0.65f, 0.15f));
            }, 0.65f));
        }
    }
}
