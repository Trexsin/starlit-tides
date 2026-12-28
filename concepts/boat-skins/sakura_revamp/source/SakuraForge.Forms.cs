// SakuraForge, the forms (scratch): what the Sakura Drift could grow into. Same pearl hull, cherry wood, lanterns and flowers; new outlines.
//   weep    a weeping cherry: one old trunk, curtains of blossom hanging round the boat
//   garden  the deck has become a mossy garden with an old tree, stones and a red bridge
//   bough   one great bough from the stern arches over the whole boat and dips ahead of the bow (III: a second streams out behind)
//   wing, arch   tried and dropped (wings belong to the Phoenix and the Crane; the avenue read as clipped shrubs)      2 = Form II, 3 = Form III: weep2_w ...
using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static void Dress(Sk k, int n, float r0, float r1, float dens, params Vector3[] p)
        {
            for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n, r = Mathf.Lerp(r0, r1, t) * k.R(0.82f, 1.20f); Vector3 q = Spline(p, t) + new Vector3(k.R(-0.06f, 0.06f), r * 0.24f + k.R(-0.03f, 0.04f), k.R(-0.06f, 0.06f)); Cloud(k, q, new Vector3(r * k.R(0.92f, 1.22f), r * k.R(0.50f, 0.70f), r * k.R(0.92f, 1.22f)), dens, 0.060f); }
        }
        /// <summary>A long hanging strand, thin at the top, that drifts back a little and ends in buds.</summary>
        static void Strand(Sk k, Vector3 a, float len, Vector3 lean)
        {
            Vector3 P(float u) => a + Vector3.down * (len * u) + lean * (u * u); Tube(k.mb["bark"], P, u => 0.0045f, 7, 4, 1f); int n = Mathf.Max(4, Mathf.RoundToInt(len / 0.034f));
            for (int i = 0; i < n; i++) { float u = (i + 0.5f) / n, f = 0.6f + 0.4f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.25f)); Vector3 d = new Vector3(k.R(-1, 1), k.R(-0.5f, 0.3f), k.R(-1, 1)).normalized; Bloom(k.mb["bloom"], P(u) + d * 0.026f, d, k.R(0, 6), 0.052f * f * k.R(0.85f, 1.15f), u > 0.94f ? 3 : u > 0.80f ? 2 : u > 0.45f ? 1 : 0, (d + Vector3.up * 0.5f).normalized); }
        }
        static void Roots(Sk k, Vector3 c, float r, float reach, int n) { for (int i = 0; i < n; i++) { float a = i * 6.283f / n + 0.4f; Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); Bough(k, r, r * 0.25f, c + Vector3.up * 0.12f + o * 0.02f, c + Vector3.up * 0.035f + o * reach * 0.5f, c + Vector3.up * 0.008f + o * reach); } }

        static void Sk3(Sk k, string name)
        {
            bool three = name.EndsWith("3"); string what = name.Substring(0, name.Length - 1); if (what == "wheel") { WheelBoat(k, three); return; } if (what == "petal") { PetalBoat(k, three); return; } if (what == "ship" || what == "fan" || what == "blade") { SkBoat(k, what, three); return; } float wide = what == "wing" ? 0.80f : what == "arch" ? 0.76f : 0.78f, z0 = what == "arch" && three ? -1.44f : -1.22f, z1 = what == "arch" && three ? 1.46f : 1.28f, lift = three ? 0.36f : 0.29f; const float ex = 0.62f, ey = 1.9f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(wide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.1f : 2.7f)), 0.60f), 0.44f + lift * Mathf.Pow(a, 2.6f), -0.12f + 0.48f * Mathf.Pow(a, 3.0f)); };
            var H = SkHull(k, "inlay", "deck", "trim", 0.026f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.30f : -0.14f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.24f, 0.11f, 0.89f);
            Fit2(k, H, new[] { 0.2f, 0.32f, 0.44f, 0.56f, 0.68f, 0.8f }, three ? 0.90f : 0.86f); if (three) Fit2(k, H, new float[0], 0.80f); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["trim"], v => deck(E, v), v => 0.014f, 12, 8, 1f); } Fallen(k, deck, three ? 130 : 100, 0.046f);
            // the bow curls up like a young shoot; on Form III the lantern rides on it
            Vector3 n = H(0.992f, 1f); n.x = 0f; float cu = three ? 1.35f : 0.8f; Vector3 tip = n + new Vector3(0f, 0.34f * cu, 0.02f); Tube(k.mb["trim"], u => Bez(n + new Vector3(0, -0.14f, -0.05f), n + new Vector3(0, 0.10f * cu, 0.10f * cu), n + new Vector3(0, 0.36f * cu, 0.20f * cu), tip, u), u => Mathf.Lerp(0.038f, 0.012f, u), 28, 10, 1f); Sphere(k.mb["gold"], tip, 0.024f, 10, 8);
            if (what == "torii") Torii(k, three, H); else if (what == "robe") Robe(k, three); else if (what == "armour") Armour(k, three, H); else if (what == "weep") Weep(k, three); else if (what == "garden") Garden(k, three, prof, z0, z1, ex, ey); else if (what == "bough") LongBough(k, three); else if (what == "wing") Wings(k, three); else if (what == "arch") Avenue(k, three, z0, z1); else throw new ArgumentException(name);
            k.air = 14; k.airAt = q => new Vector3(q.R(-0.8f, 0.8f), q.R(0.6f, 1.2f), q.R(-0.9f, 0.7f));
        }

        static void Weep(Sk k, bool three)
        {
            // one old trunk that twists up from the stern and leans over the deck
            float s = three ? 1.16f : 1f; Vector3 V(float x, float y, float z) => new Vector3(x, 0.24f + (y - 0.24f) * s, z); Vector3 foot = new Vector3(0.10f, 0.24f, -0.66f); Roots(k, foot, 0.062f, 0.30f, 6);
            Bough(k, 0.150f, 0.060f, foot + Vector3.down * 0.06f, V(-0.12f, 0.62f, -0.76f), V(0.10f, 0.98f, -0.58f), V(0.04f, 1.30f, -0.30f), V(0f, 1.46f, 0.02f));
            var ends = new List<Vector3>(); int arms = three ? 9 : 6; for (int i = 0; i < arms; i++) { float a = (i + 0.25f) * 6.283f / arms; Vector3 o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); float r = three ? 0.92f : 0.66f; Vector3 c = V(0.03f, 1.36f, -0.20f), m = c + o * r * 0.55f + Vector3.up * 0.24f, e = c + new Vector3(o.x * r, -0.02f, o.z * r * 1.06f); Bough(k, 0.044f, 0.012f, c, m, e); Dress(k, three ? 4 : 3, 0.21f, 0.12f, 0.80f, c + o * 0.12f + Vector3.up * 0.10f, m, e); ends.Add(e); }
            Cloud(k, V(0.02f, 1.62f, -0.18f), new Vector3(0.34f, 0.15f, 0.34f), 0.8f, 0.060f);
            // the curtains: long at the sides, parted at the front and the back so the deck and its lantern stay in view
            int count = three ? 84 : 46; for (int i = 0; i < count; i++) { float a = i * 6.283f / count + k.R(-0.03f, 0.03f), sd = Mathf.Abs(Mathf.Sin(a)), r = (three ? 0.94f : 0.70f) * k.R(0.86f, 1.06f); if (sd < 0.34f) continue; Vector3 o = new Vector3(Mathf.Sin(a) * r + 0.03f, 0f, Mathf.Cos(a) * r * 1.06f - 0.20f); Strand(k, V(0f, 1.36f, 0f) + o + Vector3.down * 0.02f, (three ? 0.98f : 0.62f) * Mathf.Lerp(0.45f, 1f, sd) * k.R(0.72f, 1.08f), new Vector3(o.x * 0.10f, 0f, three ? -0.26f : -0.12f)); }
            Lamp(k, V(0f, 1.30f, -0.94f), 0.10f, 1.0f); Lamp(k, V(0.02f, 1.32f, 0.44f), 0.16f, 0.95f); if (three) { Lamp(k, V(-0.40f, 1.30f, 0.30f), 0.30f, 0.75f); Lamp(k, V(0.44f, 1.30f, 0.16f), 0.22f, 0.75f); }
        }

        static void Garden(Sk k, bool three, Func<float, Sec> prof, float z0, float z1, float ex, float ey)
        {
            float top = three ? 0.40f : 0.17f, zc = three ? -0.42f : -0.50f; Vector2 mid = new Vector2(three ? 0.04f : 0.10f, zc);
            float Rise(float x, float z) { float d = Mathf.Sqrt(Mathf.Pow((x - mid.x) / 0.56f, 2f) + Mathf.Pow((z - mid.y) / (three ? 0.70f : 0.56f), 2f)); return top * Mathf.Exp(-d * d * 1.5f) + 0.020f * Mathf.Sin(x * 9f + 1f) * Mathf.Cos(z * 8f); }
            Vector3 Moss(float a, float b) { float u = Mathf.Lerp(0.07f, 0.93f, a), y = 0.34f; Sec q = prof(u); float t = Mathf.Pow(Mathf.Clamp01((y - q.k) / (q.g - q.k)), 1f / ey), z = Mathf.Lerp(z0, z1, u), x = q.w * Mathf.Pow(t, ex) * 0.975f * (2f * b - 1f), e = 1f - Mathf.Pow(Mathf.Abs(2f * b - 1f), 6f); return new Vector3(x, y + Rise(x, z) * e, z); }
            float Y(float x, float z) => 0.34f + Rise(x, z); Surf(k.mb["moss"], k.mb["moss"], Moss, 54, 26, (a, b) => new Vector2(a * 2f, b), 0.02f); Fallen(k, Moss, three ? 130 : 100, 0.044f);
            void Rock(float x, float z, float r, float sq) { int s0 = k.mb["stone"].v.Count; Sphere(k.mb["stone"], new Vector3(x, Y(x, z) + r * sq * 0.35f, z), r, 16, 11, sq); float q = k.R(0, 9); for (int i = s0; i < k.mb["stone"].v.Count; i++) { Vector3 p = k.mb["stone"].v[i]; Vector3 c = new Vector3(x, Y(x, z) + r * sq * 0.35f, z), d = p - c; k.mb["stone"].v[i] = c + d * (1f + 0.16f * Mathf.Sin(d.x / r * 2.7f + q) * Mathf.Cos(d.z / r * 2.3f + q * 2f) + 0.08f * Mathf.Sin(d.y / r * 5f + d.x / r * 4f)); } }
            Rock(-0.42f, -0.10f, 0.13f, 0.75f); Rock(-0.31f, 0.06f, 0.075f, 0.7f); Rock(0.46f, -0.46f, 0.12f, 0.8f); Rock(0.40f, 0.52f, 0.10f, 0.7f); Rock(-0.30f, 0.66f, 0.08f, 0.7f); if (three) { Rock(-0.40f, -0.78f, 0.14f, 0.9f); Rock(0.42f, -0.16f, 0.10f, 0.8f); Rock(0.30f, -0.90f, 0.10f, 0.8f); }
            for (int i = 0; i < 6; i++) { float t = i / 5f, x = 0.16f * Mathf.Sin(t * 5.2f) - 0.02f, z = Mathf.Lerp(0.86f, -0.10f, t); Tube(k.mb["stone"], u => new Vector3(x, Y(x, z) + 0.022f * u, z), u => u > 0.99f ? 0.001f : 0.085f - 0.012f * u, 8, 14, 1f); }   // stepping stones
            // a stone lantern
            { float x = -0.36f, z = 0.34f, y = Y(x, z); float[] h = { 0f, 0.05f, 0.05f, 0.21f, 0.21f, 0.25f, 0.25f, 0.36f, 0.355f, 0.40f, 0.45f, 0.50f }, r = { 0.085f, 0.075f, 0.035f, 0.032f, 0.075f, 0.080f, 0.050f, 0.050f, 0.120f, 0.085f, 0.030f, 0.004f }; for (int i = 0; i + 1 < h.Length; i++) { int I = i; if (h[i + 1] > h[i] + 0.0001f || true) Tube(k.mb[i == 6 ? "anther" : "stone"], u => new Vector3(x, y + Mathf.Lerp(h[I], h[I + 1] + 0.0005f, u), z), u => Mathf.Lerp(r[I], r[I + 1], u), 1, 8, 1f); } }
            // the tree
            float s = three ? 1.0f : 0.94f; Vector3 f = new Vector3(mid.x, Y(mid.x, mid.y), mid.y); Vector3 V(float x, float y, float z) => f + new Vector3(x, y * s, z); Roots(k, f, 0.060f, 0.30f, 6);
            Bough(k, 0.130f, 0.055f, V(0f, -0.08f, 0f), V(-0.16f, 0.30f, -0.12f), V(0.04f, 0.58f, -0.02f), V(-0.02f, 0.86f, 0.12f)); Bough(k, 0.060f, 0.018f, V(-0.12f, 0.36f, -0.10f), V(-0.40f, 0.56f, -0.18f), V(-0.62f, 0.60f, -0.02f)); Bough(k, 0.055f, 0.018f, V(0.04f, 0.58f, -0.02f), V(0.34f, 0.72f, -0.12f), V(0.60f, 0.74f, 0.02f)); Bough(k, 0.050f, 0.014f, V(-0.02f, 0.82f, 0.10f), V(-0.02f, 0.92f, 0.40f), V(0.06f, 0.82f, 0.70f));
            Dress(k, 6, 0.27f, 0.27f, 0.85f, V(-0.26f, 0.98f, 0.04f), V(0.02f, 1.10f, -0.14f), V(0.28f, 0.98f, 0.10f)); Dress(k, 4, 0.20f, 0.15f, 0.85f, V(-0.36f, 0.62f, -0.18f), V(-0.64f, 0.64f, 0f)); Dress(k, 4, 0.20f, 0.15f, 0.85f, V(0.34f, 0.78f, -0.12f), V(0.62f, 0.80f, 0.04f)); Dress(k, 5, 0.21f, 0.12f, 0.85f, V(-0.02f, 1.0f, 0.22f), V(0f, 0.98f, 0.44f), V(0.06f, 0.86f, 0.74f));
            for (int i = 0; i < 16; i++) { float a = i * 0.393f; Strand(k, V(0.60f * Mathf.Cos(a), 0.66f + 0.06f * Mathf.Sin(a * 3f), 0.06f + 0.44f * Mathf.Sin(a)), k.R(0.10f, 0.26f), Vector3.back * 0.04f); }
            Lamp(k, V(0.06f, 0.80f, 0.72f), 0.12f, 1.05f); Lamp(k, V(-0.62f, 0.58f, -0.02f), 0.10f, 0.85f); Lamp(k, V(0.62f, 0.72f, 0.02f), 0.14f, 0.85f);
            if (three)
            {   // a red bridge arches from rail to rail before the hill
                const float zb = 0.40f, wd = 0.15f; Vector3 B(float a, float b) { float x = 2f * a - 1f; return new Vector3(x * 0.82f, 0.50f + 0.34f * (1f - x * x), zb + (2f * b - 1f) * wd); } Surf(k.mb["red"], k.mb["red"], B, 34, 4, (a, b) => new Vector2(a, b), 0.035f); for (int i = 0; i <= 16; i++) { float a = i / 16f; Tube(k.mb["trim"], u => B(a, u) + Vector3.up * 0.020f, u => 0.009f, 3, 6, 1f); }
                foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["red"], u => B(u, E) + Vector3.up * 0.19f, u => 0.017f, 34, 8, 1f); Tube(k.mb["red"], u => B(u, E) + Vector3.up * 0.10f, u => 0.010f, 34, 7, 1f); for (int i = 0; i <= 6; i++) { float a = 0.02f + 0.96f * i / 6f; Vector3 p = B(a, E); Tube(k.mb["red"], u => p + Vector3.up * (0.24f * u - 0.02f), u => 0.018f, 3, 8, 1f); Sphere(k.mb["gold"], p + Vector3.up * 0.235f, 0.024f, 10, 8, 1.2f); } }
            }
        }

        static void LongBough(Sk k, bool three)
        {
            Vector3 f = new Vector3(0.06f, 0.24f, -0.72f); Roots(k, f, 0.062f, 0.30f, 6);
            float h = three ? 1.16f : 1f; Vector3[] arc = { f + Vector3.down * 0.05f, new Vector3(-0.08f, 0.66f * h, -0.98f), new Vector3(-0.02f, 1.16f * h, -0.92f), new Vector3(0.04f, 1.50f * h, -0.46f), new Vector3(0f, 1.62f * h, 0.12f), new Vector3(-0.03f, 1.52f * h, 0.74f), new Vector3(0f, 1.18f * h, 1.28f), new Vector3(0.02f, 0.92f * h, 1.52f) };
            Tube(k.mb["bark"], u => Spline(arc, u), u => Mathf.Lerp(0.150f, 0.016f, Mathf.Pow(u, 0.62f)) * (1f + 0.09f * Mathf.Sin(u * 40f) + 0.05f * Mathf.Sin(u * 93f)), 96, 12, 4f);
            void Clothe(Vector3[] p, float t0, int n, float r0, float r1, float side, float drop, float back)
            {   // one unbroken bank of flowers, broad in the middle and drawn out to a point, with a fringe beneath
                for (int i = 0; i < n; i++) { float t = Mathf.Lerp(t0, 1f, (i + 0.5f) / n), e = Mathf.Lerp(r0, r1, (float)i / n); Vector3 c = Spline(p, t); float w = side * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.12f + 0.80f * i / n)); foreach (float s in new[] { -1f, 0f, 1f }) { if (s != 0f && w < 0.12f) continue; Cloud(k, c + new Vector3(s * w + k.R(-0.03f, 0.03f), e * 0.30f - Mathf.Abs(s) * 0.10f, k.R(-0.05f, 0.05f)), new Vector3(e, e * 0.56f, e * 1.15f) * k.R(0.88f, 1.12f), 0.80f, 0.060f); if (s != 0f) { Vector3 to = c + new Vector3(s * w, -0.06f, 0f); Tube(k.mb["bark"], u => Vector3.Lerp(c, to, u), u => 0.018f - 0.008f * u, 3, 6, 1f); Strand(k, to + new Vector3(s * 0.08f, 0f, 0f), drop * k.R(0.55f, 1.1f), new Vector3(0f, 0f, back)); Strand(k, to + new Vector3(s * -0.02f, 0f, 0.10f), drop * k.R(0.4f, 0.9f), new Vector3(0f, 0f, back)); } } }
            }
            Clothe(arc, 0.36f, three ? 13 : 12, three ? 0.23f : 0.24f, 0.09f, three ? 0.24f : 0.22f, three ? 0.46f : 0.32f, -0.08f); Lamp(k, arc[7] + new Vector3(0f, -0.01f, 0f), 0.06f, 1.15f);
            if (three)
            {   // the second bough streams out over the wake
                Vector3[] tail = { new Vector3(-0.06f, 0.92f, -0.98f), new Vector3(0.10f, 1.26f, -1.22f), new Vector3(0.06f, 1.24f, -1.62f), new Vector3(-0.06f, 0.96f, -2.02f), new Vector3(0f, 0.74f, -2.34f) }; Bough(k, 0.070f, 0.012f, tail); Clothe(tail, 0.20f, 8, 0.15f, 0.06f, 0.14f, 0.30f, -0.16f); Lamp(k, tail[4], 0.05f, 0.85f);
            }
            Lamp(k, new Vector3(0.02f, 1.52f * h, 0.06f), 0.30f, 0.95f);
        }

        static void Wings(Sk k, bool three)
        {
            void Wing(float s, Vector3 root, float span, float rise, float sweep, int feathers, float r0, bool low)
            {
                Vector3 V(float x, float y, float z) => root + new Vector3(s * x, y, z); Vector3[] spar = { V(-0.03f, -0.10f, 0.02f), V(0.10f * span, 0.36f * rise, 0.06f), V(0.44f * span, 0.72f * rise, -0.02f), V(0.80f * span, 0.92f * rise, -0.30f * sweep), V(1.02f * span, 0.86f * rise, -0.72f * sweep) }; Bough(k, low ? 0.056f : 0.080f, 0.016f, spar); Dress(k, low ? 5 : 7, r0 * 0.80f, r0 * 0.66f, 0.85f, spar[1] + Vector3.up * 0.10f, spar[2], spar[3], spar[4]);
                for (int i = 0; i < feathers; i++)
                {   // boughs that stream back off the spar like feathers, longest near the tip
                    float t = Mathf.Lerp(0.40f, 0.98f, i / (feathers - 1f)); Vector3 a = Spline(spar, t); float len = Mathf.Lerp(0.42f, 0.80f, t) * (low ? 0.8f : 1f) * sweep; Vector3 m = a + new Vector3(s * 0.04f, -0.02f, -len * 0.5f), e = a + new Vector3(s * 0.13f * t, -0.16f - 0.10f * t, -len); Bough(k, 0.026f, 0.008f, a, m, e); Dress(k, 4, r0 * 0.74f, r0 * 0.36f, 0.85f, a + (m - a) * 0.3f, m, e); for (int q = 0; q < 2; q++) Strand(k, Vector3.Lerp(m, e, k.R(0.2f, 0.9f)), k.R(0.10f, 0.24f), Vector3.back * 0.05f);
                }
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Roots(k, new Vector3(s * 0.42f, 0.24f, -0.02f), 0.040f, 0.17f, 4); Wing(s, new Vector3(s * 0.45f, 0.28f, -0.02f), three ? 1.10f : 0.82f, three ? 1.42f : 1.08f, three ? 1.05f : 0.95f, three ? 5 : 4, three ? 0.205f : 0.20f, false);
                if (three) { Roots(k, new Vector3(s * 0.32f, 0.24f, -0.74f), 0.030f, 0.13f, 4); Wing(s, new Vector3(s * 0.34f, 0.28f, -0.72f), 0.80f, 0.56f, 0.85f, 3, 0.15f, true); }
            }
            // a bent rod at the stern carries the lantern between the wings
            Tube(k.mb["trim"], u => Bez(new Vector3(0f, 0.20f, -0.92f), new Vector3(0f, 0.90f, -1.12f), new Vector3(0f, 1.24f, -0.86f), new Vector3(0f, 1.10f, -0.48f), u), u => Mathf.Lerp(0.034f, 0.012f, u), 34, 10, 1f); Sphere(k.mb["gold"], new Vector3(0f, 1.10f, -0.48f), 0.022f, 10, 8); Lamp(k, new Vector3(0f, 1.10f, -0.48f), 0.07f, 1.15f); foreach (float s in new[] { -1f, 1f }) Lamp(k, new Vector3(s * (three ? 0.92f : 0.76f), three ? 1.42f : 1.10f, three ? -0.02f : -0.04f), 0.12f, 0.8f);
        }

        static void Avenue(Sk k, bool three, float z0, float z1)
        {
            float[] zs = three ? new[] { -1.00f, -0.36f, 0.26f, 0.84f } : new[] { -0.78f, -0.04f, 0.66f }, hs = three ? new[] { 1.86f, 1.60f, 1.36f, 1.14f } : new[] { 1.60f, 1.38f, 1.16f };
            for (int j = 0; j < zs.Length; j++)
            {
                float z = zs[j], h = hs[j], w = 0.60f - (j == zs.Length - 1 ? 0.13f : j == 0 ? 0.07f : 0f), o = w + 0.10f; float r = Mathf.Lerp(0.205f, 0.150f, j / (zs.Length - 1f)); Vector3 crown = new Vector3((j % 2 == 0 ? -0.05f : 0.05f), h, z + 0.05f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float S = s; Vector3 V(float x, float y, float dz) => new Vector3(S * x, y, z + dz); Vector3[] p = { V(w - 0.16f, 0.20f, 0f), V(w + 0.02f, 0.52f, -0.02f), V(o + 0.03f, 0.40f + (h - 0.4f) * 0.56f, 0.01f), V(o * 0.62f, h - 0.10f, 0.03f), crown }; Bough(k, 0.066f, 0.030f, p);
                    Dress(k, 5, r * 0.78f, r * 1.08f, 0.85f, p[2], p[3], crown); for (int i = 0; i < 5; i++) Strand(k, Vector3.Lerp(p[2], p[3], i / 4f) + new Vector3(S * 0.05f, -0.04f, k.R(-0.10f, 0.10f)), k.R(0.12f, three ? 0.42f : 0.32f) * (1f - 0.10f * i), Vector3.back * 0.04f);
                }
                Lamp(k, crown + Vector3.down * 0.06f, 0.10f, j == 0 ? 1.1f : 0.86f);
            }
        }
    }
}
