// SakuraForge, the forms, second round (scratch): Japanese heritage in the Sakura's white and pink; no trees.
//   torii    a vermilion shrine gate stands on the boat, straw rope and paper streamers across it (III: a row of gates)
//   robe     a painted silk robe spread on its lacquer stand for a sail (III: worn in layers, with a long train over the stern)
//   armour   the boat dressed as a warrior: white plates laced in pink silk, a helmet at the bow with golden horns (III: greater horns, banners)
// Names: torii2_w ... (SakuraForge.Forms holds the hull they share)
using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        /// <summary>A sheet with two true faces: 'front' is on the side that looks away from 'from'.</summary>
        static void Skin(Sk k, MB front, MB back, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, float thick, Vector3? from = null, Vector3? toward = null)
        {
            const float e = 0.006f; var P = new Vector3[na + 1, nb + 1]; var N = new Vector3[na + 1, nb + 1]; float vote = 0f;
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++)
            {
                float a = i / (float)na, b = j / (float)nb, a1 = Mathf.Clamp(a, 0.02f, 0.98f), b1 = Mathf.Clamp(b, 0.02f, 0.98f); P[i, j] = f(a, b); Vector3 n = Vector3.Cross(f(Mathf.Min(1f, a + e), b) - f(Mathf.Max(0f, a - e), b), f(a, Mathf.Min(1f, b + e)) - f(a, Mathf.Max(0f, b - e)));
                if (n.sqrMagnitude < 1e-18f) n = Vector3.Cross(f(a1 + e, b1) - f(a1 - e, b1), f(a1, b1 + e) - f(a1, b1 - e)); N[i, j] = (n * 1e6f).normalized; vote += Vector3.Dot(N[i, j], toward ?? (P[i, j] - (from ?? new Vector3(0f, 0.6f, P[i, j].z))));
            }
            foreach (int side in new[] { 1, -1 })
            {
                MB m = (side > 0) == (vote >= 0f) ? front : back; int s = m.v.Count; for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++) m.V(P[i, j] + N[i, j] * (side * thick * 0.5f), N[i, j] * side, uv(i / (float)na, j / (float)nb));
                for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++) { int q = s + i * (nb + 1) + j, l = q + nb + 1; m.t.AddRange(side > 0 ? new[] { q, l, q + 1, q + 1, l, l + 1 } : new[] { q, q + 1, l, q + 1, l + 1, l }); }
            }
        }
        /// <summary>A cherry flower crest in pink enamel and gold, facing n.</summary>
        static void Mon(Sk k, Vector3 c, Vector3 n, Vector3 up, float r, string face = "mon")
        {
            n.Normalize(); Vector3 x = Vector3.Cross(up, n).normalized, y = Vector3.Cross(n, x);
            for (int i = 0; i < 5; i++)
            {
                float q = i * 72f * Mathf.Deg2Rad; Vector3 u = y * Mathf.Cos(q) + x * Mathf.Sin(q), v = x * Mathf.Cos(q) - y * Mathf.Sin(q);
                Vector3 P(float a, float b) { Vector3 p = PetalAt(Mathf.Lerp(-37f, 37f, a), b, r, 37f); return c + v * p.x + u * p.y + n * (r * (0.05f + 0.16f * b * b - 0.10f * Mathf.Abs(2f * a - 1f) * b)); }
                Skin(k, k.mb[face], k.mb[face], P, 26, 12, (a, b) => new Vector2(a, 0.12f + 0.88f * b), r * 0.05f); Tube(k.mb["au"], w => P(w, 1f), w => r * 0.030f, 48, 7, 1f); Tube(k.mb["au"], w => c + u * (r * (0.08f + 0.34f * w)) + n * (r * 0.17f), w => r * 0.016f, 2, 6, 1f); Sphere(k.mb["au"], c + u * (r * 0.44f) + n * (r * 0.18f), r * 0.045f, 9, 7);
            }
            Sphere(k.mb["au"], c + n * (r * 0.12f), r * 0.13f, 14, 10, 1f);
        }
        static void Twist(Sk k, Func<float, Vector3> path, Func<float, float> rad, float turns, string mat = "straw")
        {
            for (int w = 0; w < 3; w++) { float ph = w * 2.0944f; Tube(k.mb[mat], u => { Vector3 p = path(u), d = (path(Mathf.Min(1f, u + 0.01f)) - path(Mathf.Max(0f, u - 0.01f))).normalized, a = Vector3.Cross(d, Vector3.forward).normalized, b = Vector3.Cross(d, a); float q = u * turns * 6.283f + ph; return p + (a * Mathf.Cos(q) + b * Mathf.Sin(q)) * rad(u) * 0.55f; }, u => rad(u) * 0.62f, 110, 7, 10f); }
        }
        /// <summary>A folded paper streamer.</summary>
        static void Shide(Sk k, Vector3 at, float s)
        {
            Vector3 p = at; for (int i = 0; i < 4; i++) { float sd = i % 2 == 0 ? 1f : -1f; Vector3 q = p; Skin(k, k.mb["washi"], k.mb["washi"], (a, b) => q + new Vector3((a - 0.5f) * 0.085f * s + sd * 0.030f * s * b, -0.105f * s * b, sd * 0.012f * s * (2f * a - 1f)), 2, 2, (a, b) => new Vector2(a, b), 0.004f); p = q + new Vector3(sd * 0.030f * s + sd * -0.055f * s * -1f, -0.098f * s, 0f); }
        }

        static void Gate(Sk k, float z, float foot, float w, float h, float y0, float s, bool crest)
        {
            // two pillars leaning together, a tie beam through them, and the curved lintel on top
            foreach (float sd in new[] { -1f, 1f })
            {
                float S = sd; Vector3 A(float t) => new Vector3(S * Mathf.Lerp(foot, w * 0.80f, t), Mathf.Lerp(y0, h, t), z); Tube(k.mb["shu"], A, t => 0.062f * s * (1f - 0.10f * t), 10, 18, 1f); Tube(k.mb["ink"], t => A(t * 0.17f), t => 0.076f * s, 3, 18, 1f); foreach (float g in new[] { 0.175f, 0.70f, 0.965f }) { float G = g; Tube(k.mb["au"], t => A(G + 0.022f * t), t => 0.072f * s, 2, 18, 1f); }
            }
            float yn = Mathf.Lerp(y0, h, 0.80f); void Beam(string m, float half, float y, float hh, float dd, float curve, float flare) { Vector3 B(float a, float b, float c) { float x = 2f * a - 1f; return new Vector3(x * half * (1f + flare * c), y + curve * Mathf.Pow(Mathf.Abs(x), 2.6f) + hh * c, z + dd * b); } Skin(k, k.mb[m], k.mb[m], (a, b) => B(a, 2f * b - 1f, 1f), 40, 3, (a, b) => new Vector2(a, b), 0.004f); Skin(k, k.mb[m], k.mb[m], (a, b) => B(a, 2f * b - 1f, -1f), 40, 3, (a, b) => new Vector2(a, b), 0.004f); foreach (float e in new[] { -1f, 1f }) { float E = e; Skin(k, k.mb[m], k.mb[m], (a, b) => B(a, E, 2f * b - 1f), 40, 3, (a, b) => new Vector2(a, b), 0.004f); Skin(k, k.mb["au"], k.mb["au"], (a, b) => B(E < 0 ? -0.001f : 1.001f, 2f * a - 1f, 2f * b - 1f), 3, 3, (a, b) => new Vector2(a, b), 0.010f); } }
            Beam("shu", w * 0.98f, yn, 0.045f * s, 0.040f * s, 0f, 0f); Beam("shu", w * 1.10f, h + 0.045f * s, 0.048f * s, 0.070f * s, 0.085f * s, 0.02f); Beam("ink", w * 1.17f, h + 0.128f * s, 0.036f * s, 0.105f * s, 0.10f * s, 0.05f);
            foreach (float e in new[] { -1f, 1f }) { float E = e; Tube(k.mb["au"], u => { float x = 2f * u - 1f; return new Vector3(x * w * 1.225f, h + 0.166f * s + 0.10f * s * Mathf.Pow(Mathf.Abs(x), 2.6f), z + E * 0.105f * s); }, u => 0.010f * s, 40, 6, 1f); }
            Tube(k.mb["shu"], t => new Vector3(0f, Mathf.Lerp(yn, h, t), z), t => 0.050f * s, 2, 4, 1f); if (crest) foreach (float e in new[] { -1f, 1f }) Mon(k, new Vector3(0f, Mathf.Lerp(yn, h, 0.52f), z + e * 0.062f * s), new Vector3(0f, 0f, e), Vector3.up, 0.155f * s);
        }

        static void Torii(Sk k, bool three, Func<float, float, Vector3> H)
        {
            (float z, float foot, float w, float h, float s)[] gates = three ? new[] { (-0.58f, 0.46f, 0.96f, 1.98f, 1.12f), (-0.02f, 0.58f, 0.78f, 1.62f, 0.95f), (0.54f, 0.44f, 0.62f, 1.28f, 0.80f) } : new[] { (-0.24f, 0.62f, 0.84f, 1.66f, 1.05f) };
            for (int i = 0; i < gates.Length; i++)
            {
                var g = gates[i]; Gate(k, g.z, g.foot, g.w, g.h, 0.20f, g.s, i == 0); float yr = Mathf.Lerp(0.20f, g.h, 0.70f), half = Mathf.Lerp(g.foot, g.w * 0.80f, 0.70f); if (i == 1) continue;
                Vector3 R(float u) { float x = 2f * u - 1f; return new Vector3(x * half, yr - 0.15f * g.s * (1f - x * x), g.z - 0.085f * g.s); } Twist(k, R, u => 0.020f * g.s + 0.034f * g.s * Mathf.Sin(Mathf.PI * u), 9f); foreach (float u in new[] { 0.20f, 0.40f, 0.60f, 0.80f }) Shide(k, R(u) + Vector3.down * 0.04f * g.s, 1.15f * g.s); foreach (float u in new[] { 0.30f, 0.50f, 0.70f }) { Vector3 a = R(u) + Vector3.down * 0.03f * g.s; Tube(k.mb["straw"], t => a + Vector3.down * (0.17f * g.s * t), t => Mathf.Lerp(0.012f, 0.034f, t) * g.s, 4, 9, 6f); }
            }
            var o = gates[0]; foreach (float s in new[] { -1f, 1f }) Lamp(k, new Vector3(s * o.w * 1.06f, o.h + 0.02f, o.z), 0.10f, three ? 1.15f : 1.0f); if (three) foreach (float s in new[] { -1f, 1f }) Lamp(k, new Vector3(s * gates[1].w * 1.04f, gates[1].h, gates[1].z), 0.08f, 0.8f);
            // big enamel flowers ride the sides of the hull, gold rail between them
            foreach (float s in new[] { -1f, 1f }) foreach (float u in three ? new[] { 0.30f, 0.50f, 0.70f } : new[] { 0.40f }) { Vector3 p = H(u, s * 0.80f), nn = new Vector3(s, -0.18f, 0f).normalized; Mon(k, p + nn * 0.012f, nn, Vector3.up, 0.125f); }
        }

        static void Robe(Sk k, bool three)
        {
            float top = three ? 2.02f : 1.78f, zk = three ? 0.02f : -0.06f, sl = three ? 1.12f : 0.98f, bodyW = 0.35f; string back = null;
            // the lacquer stand
            foreach (float s in new[] { -1f, 1f }) { float S = s; Tube(k.mb["ink"], u => new Vector3(S * 0.30f, Mathf.Lerp(0.20f, top + 0.13f, u), zk + 0.060f), u => 0.028f, 4, 12, 1f); Sphere(k.mb["au"], new Vector3(S * 0.30f, top + 0.15f, zk + 0.060f), 0.040f, 14, 10, 1f); Tube(k.mb["ink"], u => new Vector3(S * 0.30f, 0.265f, zk + 0.06f + (2f * u - 1f) * 0.26f), u => 0.032f, 3, 10, 1f); Tube(k.mb["au"], u => new Vector3(S * (sl + 0.06f + 0.10f * u), top + 0.012f, zk + 0.02f), u => 0.030f - 0.004f * u, 2, 12, 1f); }
            Tube(k.mb["ink"], u => new Vector3((2f * u - 1f) * (sl + 0.10f), top + 0.012f, zk + 0.02f), u => 0.024f, 3, 12, 1f); Tube(k.mb["ink"], u => new Vector3((2f * u - 1f) * 0.42f, 0.62f, zk + 0.06f), u => 0.018f, 3, 10, 1f);
            void Layer(string mat, int i)
            {
                float grow = i * 0.055f, dz = i * 0.030f, len = (three ? 2.72f : 1.42f) + i * (three ? 0.115f : 0.05f), drop = (three ? 0.98f : 0.74f) + grow, reach = sl + i * 0.018f; Vector3 p0 = new Vector3(0f, top, zk + dz * 0.3f), p1 = new Vector3(0f, 1.0f, zk + dz - 0.02f), p2 = three ? new Vector3(0f, 0.38f - i * 0.012f, zk - 0.18f) : new Vector3(0f, 0.62f, zk - 0.10f + dz), p3 = three ? new Vector3(0f, 1.42f - i * 0.020f, -1.36f - i * 0.05f) : new Vector3(0f, 0.36f - grow * 0.4f, zk - 0.26f + dz), p4 = new Vector3(0f, 0.40f - i * 0.030f, -2.02f - i * 0.12f);
                Vector3 Mid(float b) => three ? (b < 0.55f ? Bez(p0, p1, new Vector3(0f, 0.50f, zk - 0.02f), new Vector3(0f, 0.44f - i * 0.020f, -0.46f), b / 0.55f) : Bez(new Vector3(0f, 0.44f - i * 0.020f, -0.46f), new Vector3(0f, 0.54f - i * 0.018f, -0.82f), p3, p4, (b - 0.55f) / 0.45f)) : Bez(p0, p1, p2, p3, b);
                Vector3 Body(float a, float b) { float x = 2f * a - 1f, w = bodyW * (1f + (three ? 0.62f : 0.42f) * Mathf.Pow(b, 1.6f)) + grow * b * 0.7f; Vector3 c = Mid(b); float fold = (0.012f + 0.030f * b) * Mathf.Sin(x * 8.5f); return new Vector3(x * w, c.y + (three && b > 0.4f ? fold * 0.45f : 0f) - 0.03f * Mathf.Abs(x) * (1f - b), c.z + (three && b > 0.4f ? 0f : fold) - 0.05f * x * x * b); }
                k.cloth.Add((mat, Body, 36, 46, (a, b) => new Vector2(0.5f + (2f * a - 1f) * 0.165f * (1f + 0.35f * b), b))); Tube(k.mb["au"], u => Body(u, 0.998f), u => 0.007f, 40, 5, 1f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float S = s; Vector3 Sleeve(float a, float b) { float x = Mathf.Lerp(bodyW * 0.96f, reach, a), r = 1f - 0.13f * Mathf.Pow(a, 9f) - 0.10f * Mathf.Pow(1f - a, 9f); float y = top - 0.035f * a - drop * b * r; return new Vector3(S * (x + 0.03f * b * a), y, zk + dz * (0.3f + b) + 0.020f * Mathf.Sin(a * 9f + i) * b - 0.16f * a * b); }
                    k.cloth.Add((mat, S > 0 ? Sleeve : (Func<float, float, Vector3>)((a, b) => Sleeve(1f - a, b)), 22, 20, S > 0 ? (a, b) => new Vector2(0.665f + 0.325f * a, b * 0.60f) : (Func<float, float, Vector2>)((a, b) => new Vector2(0.335f - 0.325f * (1f - a), b * 0.60f)))); Tube(k.mb["au"], u => Sleeve(1f, u), u => 0.006f, 20, 5, 1f); Tube(k.mb["au"], u => Sleeve(u, 0.998f), u => 0.006f, 24, 5, 1f);
                }
            }
            string[] dyes = three ? new[] { "F7C3D4", "E98AAE", "FFF2EE", "D9608F" } : new[] { "F2A9C2" }; for (int i = dyes.Length; i >= 1; i--) Layer("silk:weave:" + dyes[i - 1], i); Layer("silk:robe", 0); if (back != null) return;
            // the collar, folded back, and silk cords
            Tube(k.mb["washi"], u => { float x = 2f * u - 1f; return new Vector3(x * 0.19f, top + 0.045f - 0.075f * (1f - x * x), zk - 0.035f - 0.02f * (1f - x * x)); }, u => 0.030f, 24, 9, 1f); foreach (float s in new[] { -1f, 1f }) { Lamp(k, new Vector3(s * (sl + 0.12f), top, zk + 0.02f), 0.10f, three ? 1.05f : 0.95f); }
            if (three) foreach (float s in new[] { -1f, 1f }) Mon(k, new Vector3(s * 0.30f, top + 0.20f, zk + 0.02f), Vector3.back, Vector3.up, 0.13f);
        }

        /// <summary>Overlapping rows of laced plates over a surface: f(along, down); outw is which way they face.</summary>
        static void Rows(Sk k, int rows, Func<float, float, Vector3> f, Func<float, Vector3> outw, float tile, int seg, float kick = 0.032f, int tone = 0)
        {
            for (int r = 0; r < rows; r++) { int R = r; Vector3 P(float a, float b) => f(a, (R + b * 1.22f) / (rows + 0.22f)) + outw(a) * (kick * b + 0.004f); int t = Mathf.Clamp(tone + Mathf.FloorToInt(3f * r / rows), 0, 2); MB m = k.mb["lame" + (2 - t)]; Skin(k, m, k.mb["ink"], P, seg, 3, (a, b) => new Vector2(a * tile, b), 0.014f, null, outw(0.5f)); Tube(k.mb["au"], u => P(u, 1f), u => 0.0065f, seg, 5, 1f); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["au"], u => P(E, u), u => 0.0065f, 3, 5, 1f); } }
        }
        static void Horn(Sk k, Vector3 o, float s, float size, float lean)
        {   // a flat golden blade that sweeps out and up, and opens into a notched tip
            Vector3 C(float u) => o + Bez(Vector3.zero, new Vector3(s * 0.34f, 0.02f, 0f), new Vector3(s * 0.66f, 0.36f, 0f), new Vector3(s * 0.52f, 1.05f, 0f), u) * size + new Vector3(0f, 0f, lean * u * u * size);
            Vector3 F(float a, float b) { Vector3 d = (C(Mathf.Min(1f, a + 0.01f)) - C(Mathf.Max(0f, a - 0.01f))).normalized, n = Vector3.Cross(d, Vector3.forward).normalized; float w = size * (0.045f + 0.040f * Mathf.Sin(Mathf.PI * a) + 0.10f * Mathf.Pow(a, 5f)); float x = 2f * b - 1f; return C(a) + n * (x * w) + d * (a > 0.9f ? (a - 0.9f) * 10f * size * 0.09f * (Mathf.Abs(x) - 0.55f) : 0f) + Vector3.forward * (0.012f * (1f - x * x)); }
            Skin(k, k.mb["au"], k.mb["au"], F, 44, 8, (a, b) => new Vector2(a, b), 0.018f);
        }
        static void Armour(Sk k, bool three, Func<float, float, Vector3> H)
        {
            // skirts of plates hang along both sides of the hull
            foreach (float s in new[] { -1f, 1f })
            {
                float S = s; int panels = three ? 6 : 5; for (int i = 0; i < panels; i++) { float u0 = Mathf.Lerp(0.13f, 0.84f, i / (float)panels) + 0.006f, u1 = Mathf.Lerp(0.13f, 0.84f, (i + 1f) / panels) - 0.006f; Vector3 F(float a, float b) { float u = Mathf.Lerp(u0, u1, S > 0 ? 1f - a : a); Vector3 p = H(u, S), q = H(u, S * 0.70f); Vector3 c = Vector3.Lerp(p, q, b * 0.9f); return new Vector3(p.x + S * (0.045f + 0.035f * b), c.y - 0.07f * b, c.z); } Rows(k, three ? 4 : 3, F, a => new Vector3(S, 0.10f, 0f).normalized, 0.24f, 8, 0.026f); }
                // the great shoulder guards, raised off the rail on their cords
                float w = three ? 0.60f : 0.50f, h = three ? 0.84f : 0.62f, zc = -0.22f; Vector3 G(float a, float b) { float z = zc + (S > 0 ? 0.5f - a : a - 0.5f) * w * (1f + 0.18f * b); return new Vector3(S * (0.80f + (three ? 0.50f : 0.38f) * Mathf.Pow(Mathf.Max(0f, b), 0.85f) - 0.10f * Mathf.Pow(2f * a - 1f, 2f)), 0.46f + h - h * b, z); } Rows(k, three ? 7 : 5, G, a => new Vector3(S * 0.86f, 0.46f, 0f).normalized, 0.40f, 14, 0.034f);
                Skin(k, k.mb["pearl"], k.mb["pearl"], (a, b) => G(a, -0.12f + 0.13f * b) + new Vector3(S * 0.03f, 0.015f, 0f), 14, 3, (a, b) => new Vector2(a, b), 0.024f); Tube(k.mb["au"], u => G(u, -0.125f) + new Vector3(S * 0.03f, 0.015f, 0f), u => 0.013f, 14, 7, 1f); Mon(k, G(0.5f, 0.40f) + new Vector3(S * 0.86f, 0.46f, 0f).normalized * 0.075f, new Vector3(S * 0.86f, 0.46f, 0f), Vector3.up, three ? 0.17f : 0.14f);
                foreach (float a0 in new[] { 0.12f, 0.88f }) { Vector3 g = G(a0, -0.10f), t = new Vector3(S * 0.60f, 0.40f, g.z); Tube(k.mb["ink"], u => Bez(t, t + Vector3.up * 0.30f, g + new Vector3(-S * 0.10f, 0.10f, 0f), g, u), u => 0.017f, 14, 8, 1f); }
            }
            // the helmet on the foredeck, facing the sea ahead
            float R = three ? 0.36f : 0.30f; Vector3 c0 = new Vector3(0f, 0.60f, 0.56f); Vector3 Dome(float a, float b) { float th = b * Mathf.PI * 0.5f, ph = a * 2f * Mathf.PI, rib = 1f + 0.012f * Mathf.Abs(Mathf.Sin(a * 16f * Mathf.PI)); return c0 + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * R * rib, Mathf.Cos(th) * R * 0.96f, Mathf.Sin(th) * Mathf.Sin(ph) * R * 1.12f * rib); }
            Skin(k, k.mb["pearl"], k.mb["ink"], (a, b) => Dome(1f - a, b), 96, 18, (a, b) => new Vector2(a, b), 0.02f, c0); for (int i = 0; i < 16; i++) { float A = i / 16f; Tube(k.mb["au"], u => Dome(A, Mathf.Lerp(0.14f, 0.99f, u)), u => 0.0075f, 16, 6, 1f); } Tube(k.mb["au"], u => Dome(u, 1f), u => 0.020f, 60, 8, 1f); Sphere(k.mb["au"], c0 + Vector3.up * R * 0.97f, 0.055f, 14, 10, 0.6f);
            Tube(k.mb["ink"], u => c0 + Vector3.down * 0.42f * (1f - u), u => 0.10f, 2, 12, 1f);
            // its neck guard flares round the back; a visor and the crest in front
            Vector3 Neck(float a, float b) { float ph = Mathf.Lerp(-200f, 20f, a) * Mathf.Deg2Rad; float r = R * (1.02f + 0.62f * b); return c0 + new Vector3(Mathf.Cos(ph) * r, -0.01f - 0.24f * b * (R / 0.30f), Mathf.Sin(ph) * r * 1.08f); } Rows(k, three ? 5 : 4, Neck, a => { float ph = Mathf.Lerp(-200f, 20f, a) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(ph), 0.35f, Mathf.Sin(ph)).normalized; }, 0.9f, 40, 0.022f);
            Skin(k, k.mb["ink"], k.mb["ink"], (a, b) => { float ph = Mathf.Lerp(28f, 152f, a) * Mathf.Deg2Rad, r = R * (1.02f + 0.36f * b * Mathf.Sin(Mathf.PI * a)); return c0 + new Vector3(Mathf.Cos(ph) * r, -0.05f * b, Mathf.Sin(ph) * r * 1.12f); }, 30, 6, (a, b) => new Vector2(a, b), 0.02f);
            Vector3 brow = c0 + new Vector3(0f, R * 0.52f, R * 1.02f); foreach (float s in new[] { -1f, 1f }) { Horn(k, brow, s, three ? 1.12f : 0.80f, -0.10f); if (three) Horn(k, brow + new Vector3(0f, -0.05f, 0.03f), s, 0.62f, 0.06f); } foreach (float e in new[] { -1f, 1f }) Mon(k, brow + new Vector3(0f, three ? 0.12f : 0.08f, e * 0.03f), new Vector3(0f, 0f, e), Vector3.up, three ? 0.20f : 0.15f);
            // cords in a bow at the back of the helmet; lanterns at the stern
            Vector3 kn = c0 + new Vector3(0f, R * 0.40f, -R * 1.10f); foreach (float s in new[] { -1f, 1f }) { float S = s; Twist(k, u => Bez(kn, kn + new Vector3(S * 0.22f, 0.14f, -0.06f), kn + new Vector3(S * 0.22f, -0.10f, -0.08f), kn, u), u => 0.013f, 7f, "shu"); Twist(k, u => Bez(kn, kn + new Vector3(S * 0.05f, -0.10f, -0.10f), kn + new Vector3(S * 0.08f, -0.22f, -0.12f), kn + new Vector3(S * 0.10f, -0.34f, -0.18f), u), u => 0.013f, 6f, "shu"); }
            if (!three) { Tube(k.mb["ink"], u => Bez(new Vector3(0f, 0.22f, -0.86f), new Vector3(0f, 0.86f, -1.10f), new Vector3(0f, 1.24f, -0.94f), new Vector3(0f, 1.12f, -0.66f), u), u => Mathf.Lerp(0.030f, 0.012f, u), 30, 10, 1f); Lamp(k, new Vector3(0f, 1.12f, -0.66f), 0.06f, 1.1f); return; }
            foreach (float s in new[] { -1f, 1f })
            {   // two war banners at the stern, a painted length of silk on each
                float S = s; Vector3 b0 = new Vector3(S * 0.40f, 0.20f, -0.80f), b1 = new Vector3(S * 0.56f, 1.98f, -0.94f); Tube(k.mb["ink"], u => Vector3.Lerp(b0, b1, u), u => 0.022f, 4, 10, 1f); Sphere(k.mb["au"], b1 + Vector3.up * 0.03f, 0.042f, 12, 9, 1.3f); Vector3 arm = b1 + new Vector3(S * 0.44f, -0.03f, 0f); Tube(k.mb["ink"], u => Vector3.Lerp(b1 + Vector3.down * 0.05f, arm, u), u => 0.014f, 2, 8, 1f); Sphere(k.mb["au"], arm, 0.024f, 10, 8);
                k.cloth.Add(("silk:robe", (a, b) => Vector3.Lerp(b1, b0, b * 0.64f + 0.04f) + new Vector3(S * (0.02f + 0.40f * (S > 0 ? a : 1f - a)), 0f, -0.05f * Mathf.Sin(a * 3.1f) * b), 14, 26, (a, b) => new Vector2(0.36f + 0.24f * a, 0.03f + 0.95f * b))); Lamp(k, arm, 0.06f, 0.85f);
            }
        }
    }
}
