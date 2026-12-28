// SakuraForge, second round (scratch): four ideas, each in four colours. Names are idea_colour.
//   drift  a long sleek hull with a swept stern, petals streaming from it     inlay  a low closed boat, a cherry bough inlaid over deck and hull
//   silk   layered silk petals that open like a flower                        bower  the present boat's idea done properly: real branches arched over a wide hull
//   w white and soft pink, d dark wood and pink, r deep rose and gold, n night blossom
using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static void Sk2Mats(Dictionary<string, Material> m, string p)
        {
            Color W = Color.white; float g = p == "n" ? 0.42f : p == "w" ? 0.10f : 0.20f, sm = p == "d" ? 0.58f : 0.76f;
            m["hull"] = SkMat("hull_" + p, "sk_hull_" + p, p == "w" ? new Color(0.88f, 0.93f, 1.00f) : W, sm, g, 0.7f); m["inlay"] = SkMat("inlay_" + p, "sk_inlay_" + p, p == "w" ? new Color(0.88f, 0.93f, 1.00f) : W, sm, g, 0.8f); m["top"] = SkMat("top_" + p, "sk_top_" + p, p == "w" ? new Color(0.90f, 0.88f, 0.89f) : W, sm, g, 0.8f);
            m["deck"] = SkMat("deck_" + p, "sk_deck_" + p, p == "w" ? new Color(0.72f, 0.74f, 0.80f) : new Color(0.92f, 0.90f, 0.90f), 0.34f, p == "n" ? 0.24f : 0.08f, 0.7f);
            m["gold"] = SkMat("gold_" + p, null, p == "w" ? new Color(0.90f, 0.62f, 0.54f) : p == "d" ? new Color(0.80f, 0.50f, 0.34f) : p == "r" ? new Color(0.94f, 0.70f, 0.34f) : new Color(0.80f, 0.66f, 0.86f), 0.62f, 0.12f, 0f, false, false, 0.55f);
            m["trim"] = SkMat("trim_" + p, null, p == "w" ? new Color(0.62f, 0.30f, 0.38f) : p == "d" ? new Color(0.13f, 0.065f, 0.055f) : p == "r" ? new Color(0.24f, 0.02f, 0.07f) : new Color(0.16f, 0.08f, 0.26f), 0.70f, 0.05f);
            m["stamen"] = SkMat("stamen_" + p, null, p == "r" ? new Color(0.94f, 0.72f, 0.40f) : new Color(1f, 0.84f, 0.80f), 0.4f, 0.12f);
            m["moss"] = SkMat("moss", "sk_moss", new Color(0.92f, 0.94f, 0.90f), 0.12f, 0.10f, 0.9f); m["stone"] = SkMat("stone", "sk_stone", W, 0.22f, 0.06f, 0.8f); m["red"] = SkMat("red", null, new Color(0.62f, 0.07f, 0.09f), 0.62f, 0.08f);
            m["au"] = SkMat("au", null, new Color(0.96f, 0.70f, 0.32f), 0.66f, 0.16f, 0f, false, false, 0.55f); m["shu"] = SkMat("shu", null, new Color(0.80f, 0.13f, 0.07f), 0.66f, 0.10f); m["ink"] = SkMat("ink", null, new Color(0.055f, 0.035f, 0.05f), 0.78f, 0.03f); m["pearl"] = SkMat("pearl", null, new Color(0.90f, 0.84f, 0.88f), 0.74f, 0.08f);
            m["mon"] = SkMat("mon", "sk_petal", new Color(0.96f, 0.90f, 0.94f), 0.70f, 0.14f, 0.4f); m["straw"] = SkMat("straw", null, new Color(0.84f, 0.68f, 0.42f), 0.18f, 0.10f); m["washi"] = SkMat("washi", null, new Color(0.96f, 0.95f, 0.97f), 0.2f, 0.18f); for (int i = 0; i < 3; i++) m["lame" + i] = SkMat("lame" + i, "sk_lame" + i, new Color(0.95f, 0.95f, 0.97f), 0.44f, 0.10f, 0.9f);
            m["bfan"] = SkMat("bfan", "sk_bfan", new Color(0.93f, 0.93f, 0.95f), 0.30f, 0.14f); m["steel"] = SkMat("steel", "sk_steel", new Color(0.92f, 0.96f, 1.0f), 0.90f, 0.26f, 0f, false, false, 0.15f); m["wrap"] = SkMat("wrap", "sk_wrap", Color.white, 0.35f, 0.08f, 0.8f);
            m["great"] = SkMat("great", "sk_great", new Color(0.92f, 0.92f, 0.95f), 0.62f, 0.14f, 0.6f); m["edge"] = SkMat("edge", null, new Color(0.96f, 0.80f, 0.87f), 0.6f, 0.16f); m["rosy"] = SkMat("rosy", null, new Color(0.86f, 0.24f, 0.44f), 0.68f, 0.12f);
            Color bl = p == "w" ? new Color(0.84f, 0.82f, 0.89f) : p == "d" ? new Color(0.95f, 0.88f, 0.89f) : p == "r" ? new Color(0.95f, 0.60f, 0.68f) : new Color(0.86f, 0.72f, 0.98f);
            m["bloom"] = SkMat("bloom_" + p, "sk_blossom", bl, 0.10f, p == "n" ? 0.30f : 0.13f, 0f, true); m["core"] = SkMat("core_" + p, "sk_rose", bl * new Color(0.94f, 0.60f, 0.71f), 0.05f, 0.10f);
        }

        static void Fit2(Sk k, Func<float, float, Vector3> H, float[] ribs, float line)
        {   // the joinery: a gold line under the rim, ribs inside
            foreach (float s in new[] { -1f, 1f }) { float S = s; Tube(k.mb["gold"], u => { Vector3 p = H(Mathf.Lerp(0.015f, 0.985f, u), S * line); p.x += S * 0.017f; return p; }, u => 0.0085f, 90, 7, 1f); }
            foreach (float r in ribs) { float R = r; Tube(k.mb["trim"], u => { float t = Mathf.Lerp(-0.97f, 0.97f, u); Vector3 p = H(R, t); p.x *= 0.962f; p.y += 0.018f * (1f - Mathf.Abs(t)); return p; }, u => 0.015f, 40, 7, 1f); }
        }
        static void Bench(Sk k, Func<float, Sec> prof, float z0, float z1, float ex, float ey, float y, float u, float wide)
        {
            Vector3 F(float a, float b) { float q = u + (b - 0.5f) * wide / (z1 - z0); Sec c = prof(q); float t = Mathf.Pow(Mathf.Clamp01((y - c.k) / (c.g - c.k)), 1f / ey); return new Vector3(c.w * Mathf.Pow(t, ex) * 0.965f * (2f * a - 1f), y, Mathf.Lerp(z0, z1, q)); }
            Surf(k.mb["deck"], k.mb["deck"], F, 12, 4, (a, b) => new Vector2(a * 0.45f, 0.13f + b * 0.12f), 0.035f); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["trim"], v => F(v, E), v => 0.019f, 10, 8, 1f); }
        }

        static void Sk2Drift(Sk k)
        {
            const float z0 = -1.42f, z1 = 1.50f, ex = 0.70f, ey = 1.75f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(0.60f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 1.9f : 2.5f)), e > 0 ? 0.80f : 0.62f), 0.40f + (e > 0 ? 0.40f : 0.50f) * Mathf.Pow(a, 2.7f), 0.02f + (e > 0 ? 0.36f : 0.44f) * Mathf.Pow(a, 3.2f)); };
            var H = SkHull(k, "hull", "deck", "trim", 0.022f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.42f : -0.34f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.21f, 0.14f, 0.84f);
            Fit2(k, H, new[] { 0.20f, 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.79f }, 0.86f); Bench(k, prof, z0, z1, ex, ey, 0.34f, 0.34f, 0.20f); Bench(k, prof, z0, z1, ex, ey, 0.34f, 0.60f, 0.17f); Fallen(k, deck, 46, 0.036f);
            // the stern sweeps up and curls forward like a petal turning over, a lantern in its curl
            Vector3 s = H(0.004f, 1f); s.x = 0f; Vector3 q0 = s + new Vector3(0, -0.10f, 0.03f), q3 = s + new Vector3(0f, 0.62f, 0.26f); Vector3 St(float u) => Bez(q0, s + new Vector3(0f, 0.26f, -0.16f), s + new Vector3(0f, 0.72f, -0.18f), q3, u);
            Tube(k.mb["trim"], St, u => Mathf.Lerp(0.040f, 0.014f, Mathf.Pow(u, 0.7f)), 40, 12, 1f); foreach (float x in new[] { -1f, 1f }) { float X = x; Vector3 Lf(float a, float b) { float w = 0.21f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(a), 0.62f))), 0.8f); Vector3 c = St(Mathf.Lerp(0.10f, 0.97f, a)); float up = Mathf.Lerp(0.10f, 0.97f, a) + 0.01f; Vector3 dir = (St(up) - St(up - 0.02f)).normalized, inw = new Vector3(0f, -dir.z, dir.y); return c + inw * (0.030f + 0.13f * b * b * Mathf.Sin(a * 3.1f)) + new Vector3(X * w * b, 0f, 0f); } Surf(k.mb["petal"], k.mb["petal"], Lf, 34, 8, (a, b) => new Vector2(0.5f + X * b * 0.45f, 0.10f + 0.9f * a), 0.012f); Tube(k.mb["gold"], u => Lf(u, 1f), u => 0.007f, 50, 6, 1f); }
            Lamp(k, q3, 0.05f, 1.0f); Sphere(k.mb["gold"], q3, 0.022f, 10, 8);
            // the bow ends in a slim upturned tip
            Vector3 n = H(0.996f, 1f); n.x = 0f; Tube(k.mb["trim"], u => Bez(n + new Vector3(0, -0.12f, -0.05f), n + new Vector3(0, 0.02f, 0.02f), n + new Vector3(0, 0.12f, 0.08f), n + new Vector3(0, 0.25f, 0.04f), u), u => Mathf.Lerp(0.034f, 0.010f, u), 24, 10, 1f); Sphere(k.mb["gold"], n + new Vector3(0, 0.26f, 0.04f), 0.024f, 10, 8);
            k.air = 130; k.airAt = q => { float a = Mathf.Pow(q.R(0f, 1f), 0.8f), sd = q.R(0f, 1f) < 0.5f ? -1f : 1f; return new Vector3(sd * (0.25f + 0.45f * a) + 0.22f * Mathf.Sin(a * 7f) + q.R(-0.2f, 0.2f), q.R(0.5f, 1.15f) + 0.25f * Mathf.Sin(a * 5f), 0.5f - 3.2f * a); };
        }

        static void Sk2Inlay(Sk k)
        {
            const float z0 = -1.18f, z1 = 1.30f, ex = 0.58f, ey = 2.0f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(0.74f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.0f : 2.8f)), e > 0 ? 0.66f : 0.55f), 0.46f + 0.17f * Mathf.Pow(a, 2.6f), 0.02f + 0.34f * Mathf.Pow(a, 3.0f)); };
            var H = SkHull(k, "inlay", "deck", "gold", 0.017f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.22f : -0.10f) * Mathf.Pow(2f * u - 1f, 2f)); SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.24f, 0.10f, 0.90f);
            // two covers, domed like a lacquer box lid, with an open well between them
            Vector3 Top(float u, float x) { Vector3 L = H(u, -1f), R = H(u, 1f); Vector3 c = Vector3.Lerp(L, R, 0.5f + 0.5f * x); float w = Mathf.Clamp01(R.x / 0.74f); c.y += 0.245f * Mathf.Pow(w, 0.9f) * (1f - Mathf.Pow(Mathf.Abs(x), 2.4f)); return c; }
            foreach (int e in new[] { 0, 1 })
            {
                float Edge(float x) => e == 0 ? 0.315f + 0.075f * x * x : 0.565f - 0.055f * x * x; Vector3 F(float a, float b) { float x = 2f * b - 1f; return Top(e == 0 ? Mathf.Lerp(0.004f, Edge(x), Even(a)) : Mathf.Lerp(Edge(x), 0.996f, Even(a)), x); }
                Surf(k.mb["top"], k.mb["top"], F, 40, 30, (a, b) => { float x = 2f * b - 1f; float u = e == 0 ? Mathf.Lerp(0.004f, Edge(x), Even(a)) : Mathf.Lerp(Edge(x), 0.996f, Even(a)); return new Vector2(u, 0.5f - 0.5f * x * Mathf.Lerp(0.55f, 0.90f, Mathf.Clamp01(prof(u).w / 0.74f))); }, 0.030f);
                Tube(k.mb["gold"], v => Top(Edge(2f * v - 1f), 2f * v - 1f) + Vector3.up * 0.004f, v => 0.023f, 50, 9, 1f);
            }
            Bench(k, prof, z0, z1, ex, ey, 0.33f, 0.44f, 0.20f); Lamp(k, new Vector3(0f, 0.72f, 0.13f), 0.03f, 1.05f);
            // the lantern hangs over the well from a plain bent rod
            Tube(k.mb["trim"], u => Bez(new Vector3(0f, 0.60f, -0.66f), new Vector3(0f, 1.18f, -0.80f), new Vector3(0f, 1.42f, -0.20f), new Vector3(0f, 1.06f, 0.13f), u), u => Mathf.Lerp(0.026f, 0.012f, u), 40, 10, 1f); Tube(k.mb["cord"], u => new Vector3(0f, Mathf.Lerp(1.06f, 0.70f, u), 0.13f), u => 0.006f, 2, 6, 1f); Sphere(k.mb["gold"], new Vector3(0f, 1.06f, 0.13f), 0.022f, 10, 8);
            k.air = 14; k.airAt = q => new Vector3(q.R(-0.8f, 0.8f), q.R(0.6f, 1.3f), q.R(-1.6f, 0.6f));
        }

        static void Sk2Silk(Sk k)
        {
            const float z0 = -1.20f, z1 = 1.34f, ex = 0.66f, ey = 1.8f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(0.62f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.0f : 2.6f)), 0.62f), 0.42f + 0.28f * Mathf.Pow(a, 2.5f), 0.02f + 0.32f * Mathf.Pow(a, 3f)); };
            var H = SkHull(k, "hull", "deck", "trim", 0.024f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.32f : -0.18f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.23f, 0.12f, 0.87f); Fit2(k, H, new[] { 0.22f, 0.34f, 0.66f, 0.78f }, 0.86f); Bench(k, prof, z0, z1, ex, ey, 0.34f, 0.24f, 0.20f); Fallen(k, deck, 26, 0.036f);
            // a cup of silk petals, open toward the helm: three tall ones behind, two low ones in front of them
            Vector3 O = new Vector3(0f, 0.50f, 0.14f); Tube(k.mb["trim"], u => new Vector3(0f, Mathf.Lerp(0.20f, 0.56f, u), 0.14f), u => Mathf.Lerp(0.050f, 0.034f, u), 6, 12, 1f); Sphere(k.mb["gold"], O + Vector3.up * 0.03f, 0.075f, 16, 12, 0.7f);
            void Sail(float az, float len, float wide, float lift, float open, float back)
            {
                float A = az * Mathf.Deg2Rad; Vector3 f = new Vector3(Mathf.Sin(A), 0f, Mathf.Cos(A)), r = new Vector3(f.z, 0f, -f.x);
                Vector3 P(float a, float b)
                {   // up the petal its lean grows, then its lip rolls outward; across it is cupped round the flower's middle
                    float th = Mathf.Lerp(-wide, wide, a); Vector3 q = PetalAt(th, b, len, wide); float y = q.y, x = q.x, t = y / len; float outw = open * (0.10f * t + 0.55f * t * t) + 0.20f * Mathf.Pow(Mathf.Max(0f, t - 0.70f) / 0.30f, 2f) * open; return O + f * (0.05f + back + outw * len * 0.62f - 0.50f * x * x * (1f - 0.3f * t) / Mathf.Max(0.5f, len * 0.7f)) + r * x + Vector3.up * (y * lift);
                }
                k.cloth.Add(("silk", P, 40, 26, (a, b) => new Vector2(a, b))); Tube(k.mb["gold"], u => P(u, 0.995f), u => 0.0055f, 90, 5, 1f); foreach (float a0 in new[] { 0.5f }) { float a1 = a0; Tube(k.mb["trim"], u => P(a1, Mathf.Lerp(0f, 0.30f, u)) + f * 0.014f, u => Mathf.Lerp(0.018f, 0.004f, u), 34, 7, 1f); }
            }
            Sail(0f, 1.52f, 45f, 0.98f, 0.62f, 0.09f); Sail(66f, 1.40f, 43f, 0.94f, 1.00f, 0.06f); Sail(-66f, 1.40f, 43f, 0.94f, 1.00f, 0.06f); Sail(33f, 1.06f, 38f, 0.94f, 0.80f, 0.0f); Sail(-33f, 1.06f, 38f, 0.94f, 0.80f, 0.0f); Sail(122f, 0.86f, 40f, 0.74f, 1.50f, 0.03f); Sail(-122f, 0.86f, 40f, 0.74f, 1.50f, 0.03f);
            for (int i = 0; i < 9; i++) { float a = i * 40f * Mathf.Deg2Rad; Vector3 e = O + new Vector3(0.17f * Mathf.Sin(a), 0.40f + 0.05f * Mathf.Cos(i * 2.4f), 0.13f * Mathf.Cos(a) - 0.05f); Tube(k.mb["stamen"], u => Bez(O, O + Vector3.up * 0.16f, Vector3.Lerp(O, e, 0.7f) + Vector3.up * 0.05f, e, u), u => 0.008f, 14, 6, 1f); Sphere(k.mb["anther"], e, 0.021f, 10, 7, 0.8f); }
            Vector3 n = H(0.98f, 1f); n.x = 0f; Vector3 tip = n + new Vector3(0f, 0.36f, 0.26f); Tube(k.mb["trim"], u => Bez(n + new Vector3(0, -0.12f, -0.04f), n + new Vector3(0, 0.20f, -0.04f), n + new Vector3(0, 0.46f, 0.08f), tip, u), u => Mathf.Lerp(0.032f, 0.012f, u), 26, 10, 1f); Lamp(k, tip, 0.04f, 0.95f); k.lights.Add((O + new Vector3(0f, 0.55f, -0.12f), new Color(1f, 0.74f, 0.62f), 1.6f, 2.4f)); k.air = 22; k.airAt = q => new Vector3(q.R(-0.8f, 0.8f), q.R(0.7f, 1.7f), q.R(-1.9f, 0.5f));
        }

        static void Sk2Bower(Sk k)
        {
            const float z0 = -1.20f, z1 = 1.24f, ex = 0.62f, ey = 1.9f;
            Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(0.74f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.1f : 2.7f)), 0.60f), 0.44f + 0.24f * Mathf.Pow(a, 2.6f), -0.12f + 0.44f * Mathf.Pow(a, 3.0f)); };
            var H = SkHull(k, "hull", "deck", "trim", 0.026f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.28f : -0.12f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.24f, 0.11f, 0.89f); Fit2(k, H, new[] { 0.2f, 0.32f, 0.44f, 0.56f, 0.68f, 0.8f }, 0.86f); Bench(k, prof, z0, z1, ex, ey, 0.35f, 0.70f, 0.18f); Fallen(k, deck, 90, 0.046f); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["trim"], v => deck(E, v), v => 0.014f, 12, 8, 1f); }
            // two living branches rise from the quarters, cross overhead and reach for the bow
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 V(float x, float y, float z) => new Vector3(s * x, y, z); float d = s > 0 ? 0f : 0.10f;
                foreach (float g in new[] { 0.6f, 2.2f, 3.9f, 5.2f }) { Vector3 o = new Vector3(Mathf.Cos(g), 0f, Mathf.Sin(g)); Bough(k, 0.046f, 0.012f, V(0.43f, 0.36f, -0.62f) + o * 0.02f, V(0.40f, 0.275f, -0.61f) + o * 0.09f, V(0.38f, 0.250f, -0.60f) + o * 0.17f); }   // roots
                Bough(k, 0.080f, 0.018f, V(0.35f, 0.17f, -0.60f), V(0.57f, 0.60f, -0.66f), V(0.60f, 1.06f, -0.52f), V(0.32f, 1.36f, -0.20f + d), V(-0.06f, 1.46f, 0.16f + d), V(-0.34f, 1.34f, 0.52f + d));
                Bough(k, 0.036f, 0.010f, V(0.61f, 0.98f, -0.56f), V(0.72f, 1.18f, -0.26f), V(0.66f, 1.22f, 0.12f), V(0.60f, 1.10f, 0.42f)); Bough(k, 0.030f, 0.009f, V(0.52f, 1.18f, -0.42f), V(0.34f, 1.40f, -0.62f), V(0.10f, 1.44f, -0.80f));
                // blossom grows all along the wood, thick on top, so the two boughs read as one bower
                void Dress(int n, float r0, float r1, params Vector3[] p) { for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n, r = Mathf.Lerp(r0, r1, t) * k.R(0.80f, 1.22f); Vector3 q = Spline(p, t) + new Vector3(k.R(-0.07f, 0.07f), r * 0.28f + k.R(-0.03f, 0.05f), k.R(-0.07f, 0.07f)); Cloud(k, q, new Vector3(r * k.R(0.9f, 1.25f), r * k.R(0.50f, 0.72f), r * k.R(0.9f, 1.25f)), 0.82f, 0.058f); } }
                Dress(9, 0.17f, 0.12f, V(0.60f, 1.06f, -0.52f), V(0.32f, 1.36f, -0.20f + d), V(-0.06f, 1.46f, 0.16f + d), V(-0.34f, 1.34f, 0.56f + d)); Dress(6, 0.16f, 0.09f, V(0.68f, 1.10f, -0.40f), V(0.70f, 1.20f, -0.10f), V(0.66f, 1.20f, 0.20f), V(0.58f, 1.08f, 0.46f)); Dress(4, 0.14f, 0.11f, V(0.50f, 1.26f, -0.50f), V(0.32f, 1.40f, -0.64f), V(0.06f, 1.44f, -0.80f));
                for (int i = 0; i < 12; i++) Spray(k, V(0.68f + 0.04f * Mathf.Sin(i * 2f), 1.12f, -0.56f + 0.09f * i), k.R(0.12f, 0.36f), 0.046f); Lamp(k, V(0.60f, 1.10f, 0.42f), 0.08f, 0.85f);
            }
            Lamp(k, new Vector3(0f, 1.42f, -0.80f), 0.10f, 0.9f); k.air = 16; k.airAt = q => new Vector3(q.R(-0.9f, 0.9f), q.R(0.6f, 1.2f), q.R(-0.9f, 0.7f));
        }
    }
}
