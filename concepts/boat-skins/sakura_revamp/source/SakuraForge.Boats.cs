// SakuraForge, the forms, third round (scratch): the BOAT changes, nothing is stood on top of it.
//   ship    an old Japanese sailing ship: tall stem, lattice sides, one great blossom sail (III: a foresail and a roofed stern)
//   fan     a slim racer whose sails are folding fans (III: three of them)
//   blade   the hull is a curved sword, temper line and all; its guard and wrapped hilt make the stern (III: two more blades at its sides)
using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static void SkBoat(Sk k, string what, bool three) { if (what == "ship") Ship(k, three); else if (what == "fan") FanBoat(k, three); else Blade(k, three); k.air = 14; k.airAt = q => new Vector3(q.R(-0.8f, 0.8f), q.R(0.6f, 1.2f), q.R(-0.9f, 0.7f)); }

        static void Ship(Sk k, bool three)
        {
            float z0 = three ? -1.44f : -1.26f, z1 = three ? 1.36f : 1.24f, wide = three ? 0.86f : 0.80f; const float ex = 0.52f, ey = 1.9f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(wide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.2f : 5.5f)), e > 0 ? 0.66f : 0.42f), 0.46f + (e > 0 ? 0.34f : three ? 0.50f : 0.38f) * Mathf.Pow(a, 2.5f), -0.12f + (e > 0 ? 0.42f : 0.34f) * Mathf.Pow(a, 3f)); };
            var H = SkHull(k, "inlay", "deck", "trim", 0.030f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.40f : -0.24f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.25f, 0.06f, 0.88f); Fit2(k, H, new[] { 0.22f, 0.36f, 0.5f, 0.64f, 0.78f }, 0.88f); Fit2(k, H, new float[0], 0.76f); Fallen(k, deck, 90, 0.046f);
            // the stem: one great beam that carries the line of the keel up and ahead
            Vector3 n = H(0.985f, 1f); n.x = 0f; float up = three ? 0.62f : 0.46f; Vector3 St(float u) => Bez(n + new Vector3(0f, -0.34f, -0.26f), n + new Vector3(0f, -0.06f, 0f), n + new Vector3(0f, up * 0.5f, 0.12f), n + new Vector3(0f, up, 0.30f), u); Tube(k.mb["trim"], St, u => 0.050f + 0.016f * u, 24, 4, 1f); foreach (float g in new[] { 0.52f, 0.90f }) { float G = g; Tube(k.mb["au"], u => St(G + 0.09f * u), u => 0.072f + 0.012f * G, 3, 4, 1f); }
            // lattice bulwarks stand on the rail amidships
            foreach (float s in new[] { -1f, 1f })
            {
                float S = s, u0 = 0.20f, u1 = 0.74f, hh = three ? 0.24f : 0.19f; Vector3 B(float a, float b) { Vector3 p = H(Mathf.Lerp(u0, u1, a), S); return p + new Vector3(S * 0.02f * b, hh * b, 0f); } foreach (float e in new[] { 0.5f, 1f }) { float E = e; if (e == 1f) Tube(k.mb["trim"], a => B(a, E), a => 0.022f, 50, 8, 1f); }
                int c = 16; for (int i = 0; i < c; i++) foreach (float d in new[] { 0f, 1f }) { float A = i / (float)c, D = d; Tube(k.mb["pearl"], v => B(A + v / c, D < 0.5f ? v : 1f - v), v => 0.0095f, 5, 5, 1f); } foreach (float a in new[] { 0f, 0.33f, 0.67f, 1f }) { float A = a; Tube(k.mb["trim"], v => B(A, v * 1.12f), v => 0.021f, 2, 8, 1f); Sphere(k.mb["au"], B(A, 1.16f), 0.028f, 10, 8); }
            }
            void Sail(Vector3 c, float half, float top, float foot, float belly, float mastFoot)
            {
                Vector3 F(float a, float b) { float x = 2f * a - 1f; float arc = Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.10f + 0.80f * b)); return c + new Vector3(x * half * (1f - 0.10f * b), Mathf.Lerp(top, foot, b) + 0.10f * (1f - x * x) * b * b, 0.05f + belly * arc * (1f - 0.55f * x * x)); }
                k.cloth.Add(("silk:bsail", F, 40, 34, (a, b) => new Vector2(a, b))); Tube(k.mb["au"], u => F(u, 0.998f), u => 0.007f, 40, 5, 1f); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["au"], u => F(E, u), u => 0.007f, 34, 5, 1f); Vector3 r = H(0.24f, 2f * E - 1f), q = F(E, 0.99f); Tube(k.mb["cord"], u => Vector3.Lerp(q, r, u) + Vector3.down * 0.05f * Mathf.Sin(Mathf.PI * u), u => 0.007f, 14, 5, 1f); }
                Tube(k.mb["trim"], u => c + new Vector3((2f * u - 1f) * half * 1.09f, top + 0.012f, 0.03f), u => 0.018f + 0.018f * Mathf.Sin(Mathf.PI * u), 24, 10, 1f); foreach (float e in new[] { -1f, 1f }) Sphere(k.mb["au"], c + new Vector3(e * half * 1.10f, top + 0.012f, 0.03f), 0.032f, 10, 8); Tube(k.mb["trim"], u => c + new Vector3(0f, Mathf.Lerp(mastFoot, top + 0.16f, u), -0.03f), u => 0.048f - 0.016f * u, 8, 12, 1f); Sphere(k.mb["au"], c + new Vector3(0f, top + 0.18f, -0.03f), 0.050f, 14, 10, 1.1f);
            }
            float T = three ? 2.16f : 1.88f; Sail(new Vector3(0f, 0f, three ? 0.02f : -0.02f), three ? 1.04f : 0.86f, T, 0.80f, three ? 0.34f : 0.28f, 0.2f); foreach (float s in new[] { -1f, 1f }) Lamp(k, new Vector3(s * (three ? 1.13f : 0.94f), T, 0.05f), 0.06f, three ? 1.05f : 0.95f); if (!three) return;
            Sail(new Vector3(0f, 0f, 0.98f), 0.50f, 1.56f, 0.94f, 0.20f, 0.3f);
            // the stern is roofed: a curved gable over the helm, the same white and rose as the hull
            const float ra = -1.42f, rb = -0.72f; Vector3 R(float a, float b) { float x = 2f * a - 1f, m = Mathf.Abs(x); return new Vector3(x * 0.78f, 1.30f - 0.40f * Mathf.Pow(m, 0.85f) + 0.17f * Mathf.Pow(m, 4f) + 0.07f * Mathf.Pow(Mathf.Abs(2f * b - 1f), 2f), Mathf.Lerp(ra, rb, b)); }
            Skin(k, k.mb["top"], k.mb["trim"], R, 40, 12, (a, b) => new Vector2(b, a), 0.035f, null, Vector3.up); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["au"], u => R(u, E), u => 0.020f, 40, 8, 1f); Tube(k.mb["trim"], u => R(E, u), u => 0.020f, 14, 8, 1f); } Tube(k.mb["trim"], u => R(0.5f, u) + Vector3.up * 0.02f, u => 0.034f, 14, 8, 1f); Mon(k, R(0.5f, 0f) + new Vector3(0f, -0.10f, -0.02f), Vector3.back, Vector3.up, 0.12f);
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -1.26f, -0.80f }) { float S = s, Z = z; Tube(k.mb["trim"], u => new Vector3(S * 0.56f, Mathf.Lerp(0.30f, 0.99f, u), Z), u => 0.026f, 3, 10, 1f); }
        }

        static void FoldFan(Sk k, Vector3 o, float R, float half, float yaw, float roll, float lean, int folds)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-lean, 0f, roll); float inner = 0.36f;
            Vector3 P(float a, float r) { float th = Mathf.Lerp(-half, half, a) * Mathf.Deg2Rad, zig = Mathf.Abs((a * folds) % 1f * 2f - 1f); return o + q * new Vector3(Mathf.Sin(th) * r * R, Mathf.Cos(th) * r * R, (zig - 0.5f) * 0.085f * r * R / 1.4f + 0.16f * R * r * r); }
            Skin(k, k.mb["bfan"], k.mb["bfan"], (a, b) => P(a, Mathf.Lerp(inner, 1f, b)), folds * 4, 10, (a, b) => new Vector2(a, b), 0.012f); for (int i = 0; i <= folds; i++) { float A = i / (float)folds; bool end = i == 0 || i == folds; Tube(k.mb[end ? "au" : "trim"], u => P(A, Mathf.Lerp(-0.05f, end ? 1.03f : 0.99f, u)), u => (end ? 0.024f : 0.0125f) * Mathf.Lerp(1.1f, 0.7f, u), 12, 7, 1f); }
            Tube(k.mb["au"], u => P(u, 1.002f), u => 0.010f, folds * 4, 6, 1f); Sphere(k.mb["au"], o, 0.070f, 16, 12); Mon(k, o + q * new Vector3(0f, 0.02f, -0.055f), q * Vector3.back, Vector3.up, 0.115f);
        }
        static void FanBoat(Sk k, bool three)
        {
            float z0 = three ? -1.46f : -1.34f, z1 = three ? 1.54f : 1.42f, wide = three ? 0.70f : 0.64f; const float ex = 0.66f, ey = 1.8f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(wide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 1.9f : 2.6f)), 0.68f), 0.42f + (three ? 0.50f : 0.38f) * Mathf.Pow(a, 2.6f), -0.10f + 0.52f * Mathf.Pow(a, 3f)); };
            var H = SkHull(k, "inlay", "deck", "trim", 0.026f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.44f : -0.34f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.22f, 0.13f, 0.86f); Fit2(k, H, new[] { 0.24f, 0.36f, 0.48f, 0.60f, 0.72f }, 0.86f); Fallen(k, deck, 80, 0.044f);
            foreach (float e in new[] { 0.006f, 0.994f }) { float d = e > 0.5f ? 1f : -1f; Vector3 n = H(e, 1f); n.x = 0f; Vector3 t = n + new Vector3(0f, 0.42f, -0.02f * d); Tube(k.mb["trim"], u => Bez(n + new Vector3(0f, -0.14f, -0.06f * d), n + new Vector3(0f, 0.10f, 0.13f * d), n + new Vector3(0f, 0.40f, 0.18f * d), t, u), u => Mathf.Lerp(0.038f, 0.012f, u), 28, 10, 1f); Lamp(k, t, 0.04f, d > 0 ? 0.95f : 0.85f); }
            Tube(k.mb["trim"], u => new Vector3(0f, Mathf.Lerp(0.18f, 0.50f, u), 0.06f), u => 0.075f - 0.02f * u, 5, 12, 1f); FoldFan(k, new Vector3(0f, 0.52f, 0.06f), three ? 1.52f : 1.32f, three ? 72f : 66f, 0f, 0f, 6f, three ? 20 : 16);
            if (three) foreach (float s in new[] { -1f, 1f }) { Vector3 f = new Vector3(s * 0.42f, 0.56f, -0.46f); Tube(k.mb["trim"], u => f + Vector3.down * 0.34f * (1f - u), u => 0.045f, 3, 10, 1f); FoldFan(k, f, 1.00f, 40f, s * 16f, -s * 46f, 4f, 11); }
        }

        static void Blade(Sk k, bool three)
        {
            float z0 = three ? -1.34f : -1.24f, z1 = three ? 1.66f : 1.50f, wide = three ? 0.62f : 0.60f; const float ex = 0.86f, ey = 1.25f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(wide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 1.7f : 4.5f)), e > 0 ? 0.86f : 0.45f), 0.40f + (e > 0 ? 0.66f : 0.12f) * Mathf.Pow(a, 2.3f), -0.14f + (e > 0 ? 0.98f : 0.18f) * Mathf.Pow(a, e > 0 ? 2.5f : 3f)); };
            var H = SkHull(k, "steel", "deck", "au", 0.020f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.34f : -0.06f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.21f, 0.05f, 0.76f); Fallen(k, deck, 80, 0.044f);
            foreach (float r in new[] { 0.24f, 0.40f, 0.56f, 0.70f }) { float R = r; Tube(k.mb["trim"], u => { float t = Mathf.Lerp(-0.96f, 0.96f, u); Vector3 p = H(R, t); p.x *= 0.955f; p.y += 0.02f; return p; }, u => 0.015f, 30, 7, 1f); }
            // the guard: a cherry flower of dark iron edged in gold, standing across the stern; the hilt sweeps up behind it
            float g = three ? 0.66f : 0.54f; Vector3 c = new Vector3(0f, 0.62f, z0 - 0.02f), nn = new Vector3(0f, 0.34f, -1f).normalized, up = Vector3.Cross(nn, Vector3.right).normalized; if (up.y < 0) up = -up;
            for (int i = 0; i < 5; i++)
            {
                float q = i * 72f * Mathf.Deg2Rad; Vector3 y = up * Mathf.Cos(q) + Vector3.right * Mathf.Sin(q), x = Vector3.right * Mathf.Cos(q) - up * Mathf.Sin(q); foreach (float f in new[] { -1f, 1f }) { float F = f; Vector3 P(float a, float b) { Vector3 p = PetalAt(Mathf.Lerp(-38f, 38f, a), b, g, 38f); return c + x * p.x + y * p.y + nn * (F * (0.034f - 0.020f * b)); } Skin(k, k.mb["ink"], k.mb["ink"], P, 24, 8, (a, b) => new Vector2(a, b), 0.004f); if (f > 0) Tube(k.mb["au"], u => P(u, 1f) - nn * 0.014f, u => 0.017f, 48, 7, 1f); Vector3 I(float a, float b) { Vector3 p = PetalAt(Mathf.Lerp(-26f, 26f, a), Mathf.Lerp(0.34f, 0.84f, b), g, 38f); return c + x * p.x + y * p.y + nn * (F * 0.040f); } Skin(k, k.mb["mon"], k.mb["mon"], I, 16, 8, (a, b) => new Vector2(a, 0.12f + 0.88f * b), 0.012f); }
            }
            float hl = three ? 1.02f : 0.84f; Vector3 Hl(float u) => c + Bez(Vector3.zero, new Vector3(0f, 0.14f, -0.36f) * hl, new Vector3(0f, 0.46f, -0.66f) * hl, new Vector3(0f, 0.92f, -0.80f) * hl, u); Tube(k.mb["wrap"], Hl, u => 0.092f - 0.012f * Mathf.Sin(Mathf.PI * u), 40, 18, 3f); foreach (var e in new[] { (0.0f, 0.085f, 0.108f), (0.93f, 0.09f, 0.100f) }) { var E = e; Tube(k.mb["au"], u => Hl(E.Item1 + E.Item2 * u * 0.98f), u => E.Item3, 4, 18, 1f); } Sphere(k.mb["au"], Hl(1f), 0.100f, 16, 12, 0.7f);
            Vector3 end = Hl(0.97f); foreach (float s in new[] { -1f, 1f }) { float S = s; Vector3 t = end + new Vector3(S * 0.30f, -0.16f, -0.02f); Twist(k, u => Bez(end, end + new Vector3(S * 0.12f, 0.10f, -0.06f), end + new Vector3(S * 0.28f, 0.08f, -0.04f), t, u), u => 0.014f, 7f, "shu"); Lamp(k, t, 0.02f, three ? 1.05f : 0.95f); }
            // the back of the blade runs on past the bow to a point
            if (!three) return; foreach (float s in new[] { -1f, 1f })
            {   // two more blades, drawn along the sides, their points ahead and out
                float S = s; Vector3 M(float u) => Bez(new Vector3(S * 0.92f, 0.34f, -1.16f), new Vector3(S * 1.12f, 0.22f, -0.40f), new Vector3(S * 1.12f, 0.26f, 0.46f), new Vector3(S * 0.92f, 0.74f, 1.22f), u); float Wd(float u) => 0.150f * Mathf.Pow(Mathf.Clamp01((1f - u) / 0.22f), 0.62f) + 0.0015f;
                foreach (float f in new[] { -1f, 1f }) { float F = f; Vector3 P(float a, float b) { float w = Wd(a); Vector3 m = M(a); return m + new Vector3(S * (0.10f * (1f - b) * w / 0.15f) + F * 0.030f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, b * 1.0f) * 0.62f) * (w / 0.15f), (2f * b - 1f) * w, 0f); } Skin(k, k.mb["steel"], k.mb["steel"], P, 60, 10, (a, b) => new Vector2(a, b), 0.003f, null, new Vector3(F, 0f, 0f)); if (f > 0) Tube(k.mb["au"], u => P(u, 1f) - Vector3.right * 0.028f * (Wd(u) / 0.15f), u => 0.013f, 60, 7, 1f); }
                Vector3 b0 = M(0f); Vector3 bk = new Vector3(0f, 0.12f, -1f).normalized; Tube(k.mb["wrap"], u => b0 + bk * (0.44f * u) + Vector3.up * 0.10f * u * u, u => 0.052f, 14, 12, 1.4f); Sphere(k.mb["au"], b0 + bk * 0.45f + Vector3.up * 0.10f, 0.058f, 12, 9); Mon(k, b0 + bk * 0.03f, bk, Vector3.up, 0.17f); Mon(k, b0 - bk * 0.01f, -bk, Vector3.up, 0.17f);
                foreach (float z in new[] { -0.66f, 0.24f }) { float Z = z; Vector3 r = H(Mathf.InverseLerp(z0, z1, z), S * 0.96f); float u0 = Mathf.InverseLerp(-1.16f, 1.22f, z); Vector3 t = M(u0) + Vector3.up * 0.08f; Tube(k.mb["wrap"], u => Bez(r, r + new Vector3(S * 0.14f, 0.13f, 0f), t + new Vector3(-S * 0.12f, 0.12f, 0f), t, u), u => 0.034f, 18, 10, 1.6f); }
            }
        }
    }
}
