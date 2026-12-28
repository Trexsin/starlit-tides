// WayfarerForge.Forms (scratch): what the Wayfarer grows into. Three paths, each with a Form II (Awakened)
// and a Form III (Ascended), all grown out of the game's Broad Fold hull, ivory and gold.
//   swan2, swan3       a paper swan: first small wings, then the arched neck, raised wings and a tail fan
//   lotus2, lotus3     a lotus: first a ring of petals, then three rings open round a great lantern
//   fest2, fest3       a lantern ship: first a billowing sail and two more lanterns, then two sails, a fan stern and a garland
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        /// <summary>More lanterns: position, and size (1 = the bow lantern's).</summary>
        static readonly List<Vector4> Extra = new List<Vector4>();

        static void FormMats(string name, Dictionary<string, Material> mats)
        {
            var glow = Lit("glowpaper", Color.white, "sail", 0.3f, 1f, new Color(0.34f, 0.23f, 0.12f), null);
            glow.SetTexture("_EmissionMap", Tex("sail_albedo")); mats["glow"] = glow;
            var blush = Lit("blush", new Color(1f, 0.66f, 0.64f), "sail", 0.3f, 1f, new Color(0.17f, 0.09f, 0.085f), null);
            blush.SetTexture("_EmissionMap", Tex("sail_albedo")); mats["blush"] = blush;
            bool two = name.EndsWith("2"), three = name.EndsWith("3");
            if (!two && !three || name == "canopy2") return;
            var g = Plain(three ? "gold_iii" : "gold_ii", new Color(0.86f, 0.64f, 0.34f), 0.15f, 0.35f);
            g.EnableKeyword("_EMISSION"); g.SetColor("_EmissionColor", three ? new Color(0.36f, 0.22f, 0.08f) : new Color(0.22f, 0.14f, 0.06f));
            g.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; mats["gold"] = g;
            if (three) mats["out"] = Lit("out_iii", Color.white, "out3", 0.3f, 1f, Color.white * 1.5f, "out3");
        }

        static bool FormDesign(string name, Dictionary<string, MB> mb)
        {
            switch (name)
            {
                case "swan2": Swan2(mb); return true;
                case "swan3": Swan3(mb); return true;
                case "lotus2": Lotus2(mb); return true;
                case "lotus3": Lotus3(mb); return true;
                case "fest2": Fest2(mb); return true;
                case "fest3": Fest3(mb); return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- soft paper feathers and petals
        /// <summary>One curved paper feather from b along d, its face toward n, gold round the edge and down the quill.</summary>
        static void Feather(Dictionary<string, MB> mb, Vector3 b, Vector3 d, Vector3 n, float len, float wide, float bend, string front = "sail", string back = "sail", float edge = 0.0095f)
        {
            d.Normalize(); n = (n - Vector3.Dot(n, d) * d).normalized; Vector3 side = Vector3.Cross(n, d);
            float Shape(float f) => Mathf.Pow(f * 0.92f + 0.08f, 0.55f) * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(f, 3.2f)), 0.55f);
            Vector3 At(float a, float f) => b + d * (len * f) + side * (a * wide * 0.5f * Shape(f)) - n * (bend * f * f * len + 0.22f * wide * a * a * Shape(f));
            const int na = 8, nf = 18; var P = new Vector3[na + 1, nf + 1];
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nf; j++) P[i, j] = At(Mathf.Lerp(-1f, 1f, i / (float)na), Even2(j / (float)nf));
            Sheet(mb[front], mb[back], P, p => n);
            Tube(mb["gold"], v => v < 0.5f ? At(-1f, Even2(v * 2f)) : At(1f, Even2(2f - v * 2f)), v => edge, 40, 7, 1f);
            Tube(mb["gold"], v => At(0f, v * 0.9f) + n * 0.004f, v => Mathf.Lerp(edge * 0.95f, edge * 0.5f, v), 14, 6, 1f);
        }

        static float Even2(float f) => Mathf.Sin(f * Mathf.PI * 0.5f);

        /// <summary>A fan of feathers from a shoulder: from direction d0 (first) round to d1 (last), lengths l0 to l1.</summary>
        static void FeatherWing(Dictionary<string, MB> mb, Vector3 at, Vector3 along, Vector3 d0, Vector3 d1, Vector3 n, int count, float l0, float l1, float wide, float bend, string front, string back)
        {
            for (int k = 0; k < count; k++)
            {
                float t = k / (float)(count - 1);
                float len = Mathf.Lerp(l0, l1, t) + 0.12f * Mathf.Sin(Mathf.PI * t) * l0;
                Feather(mb, at + along * t + n * (0.008f * k), Vector3.Slerp(d0.normalized, d1.normalized, t), n, len, wide, bend, front, back);
            }
        }

        /// <summary>A ring of petals standing on a hull's rim (as PetalBoat's), or on an oval ring inside it.</summary>
        static void PetalRing(Dictionary<string, MB> mb, int count, float phase, float rx, float rz, float y, float len, float wide, float open, string front, string back)
        {
            for (int i = 0; i < count; i++)
            {
                float a = 2f * Mathf.PI * (i + phase) / count;
                Vector3 o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), b = new Vector3(o.x * rx, y, o.z * rz);
                Vector3 d = (o * Mathf.Sin(open * Mathf.Deg2Rad) + Vector3.up * Mathf.Cos(open * Mathf.Deg2Rad)).normalized;
                Vector3 inner = (Vector3.up * Mathf.Sin(open * Mathf.Deg2Rad) - o * Mathf.Cos(open * Mathf.Deg2Rad)).normalized;
                PetalLeaf(mb, b, d, inner, len, wide, front, back);
            }
        }

        /// <summary>A ring of petals growing from the outside of the hull, t up its side (1 = the rim).</summary>
        static void PetalRim(Dictionary<string, MB> mb, Func<float, Sec> prof, int perSide, float phase, float t, float len, float wide, float open, string front, string back)
        {
            var at = new List<Vector2>();   // u, side
            if (phase == 0f) { at.Add(new Vector2(0f, 1f)); at.Add(new Vector2(1f, 1f)); }
            for (int i = 0; i < perSide; i++) foreach (float s in new[] { -1f, 1f }) at.Add(new Vector2(0.5f - 0.5f * Mathf.Cos(Mathf.PI * (i + (phase == 0f ? 1f : 0.5f)) / (perSide + (phase == 0f ? 1f : 0f))), s));
            foreach (Vector2 q in at)
            {
                Vector3 b = HullPt(prof, -1.25f, 1.25f, q.x, q.y * t), o = new Vector3(b.x / (0.68f * 0.68f), 0f, b.z / (1.25f * 1.25f)).normalized;
                b += o * 0.045f;
                Vector3 d = (o * Mathf.Sin(open * Mathf.Deg2Rad) + Vector3.up * Mathf.Cos(open * Mathf.Deg2Rad)).normalized;
                PetalLeaf(mb, b, d, (Vector3.up * Mathf.Sin(open * Mathf.Deg2Rad) - o * Mathf.Cos(open * Mathf.Deg2Rad)).normalized, len, wide, front, back);
            }
        }

        /// <summary>One cupped petal: broad, rounded, drawn to a soft point, curling out at the tip.</summary>
        static void PetalLeaf(Dictionary<string, MB> mb, Vector3 b, Vector3 d, Vector3 n, float len, float wide, string front, string back)
        {
            Vector3 side = Vector3.Cross(n, d);
            float Shape(float f) => 0.34f * (1f - f) + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(f, 0.8f))), 0.7f) * 0.95f;
            Vector3 At(float a, float f)
            {
                float s = f >= 1f ? 0f : Shape(f);
                return b + d * (len * f) + side * (a * wide * 0.5f * s) + n * (0.30f * wide * a * a * s + 0.16f * len * Mathf.Sin(Mathf.PI * f * 0.9f) * -1f - 0.10f * len * f * f * f);
            }
            const int na = 10, nf = 16; var P = new Vector3[na + 1, nf + 1];
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nf; j++) P[i, j] = At(Mathf.Lerp(-1f, 1f, i / (float)na), j / (float)nf);
            Sheet(mb[front], mb[back], P, p => n);
            Tube(mb["gold"], v => v < 0.5f ? At(-1f, v * 2f) : At(1f, 2f - v * 2f), v => 0.0115f, 44, 7, 1f);
        }

        /// <summary>Broad Fold's hull; its peak too when asked.</summary>
        static Func<float, Sec> BaseHull(Dictionary<string, MB> mb)
        {
            var prof = Wide(0.68f, 0.5f, 0.36f);
            SoftHull(mb, -1.25f, 1.25f, prof); SoftCuff(mb, prof, -1.25f, 1.25f, 0.72f);
            return prof;
        }

        static void Hang(Dictionary<string, MB> mb, Vector3 from, float drop, float size)
        {
            Vector3 c = from + Vector3.down * (drop + 0.118f * size + 0.02f);
            Tube(mb["cord"], u => Vector3.Lerp(from, c + Vector3.up * 0.13f * size, u), u => 0.006f, 3, 6, 1f);
            Extra.Add(new Vector4(c.x, c.y, c.z, size));
        }

        // ================================================================ the swan
        static void Swan2(Dictionary<string, MB> mb)
        {
            Broad(mb);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 n = new Vector3(s * 0.75f, 0.55f, 0.1f);
                FeatherWing(mb, new Vector3(s * 0.62f, 0.52f, 0.30f), new Vector3(s * 0.02f, 0f, -0.22f), new Vector3(s * 0.62f, 0.62f, -0.5f), new Vector3(s * 0.42f, 0.10f, -1f), n, 5, 0.62f, 0.60f, 0.24f, 0.10f, "sail", "sail");
            }
            FeatherWing(mb, new Vector3(-0.10f, 0.74f, -1.08f), new Vector3(0.20f, 0f, 0f), new Vector3(-1f, 0.7f, -0.15f), new Vector3(1f, 0.7f, -0.15f), new Vector3(0f, 0.15f, -1f), 5, 0.40f, 0.40f, 0.22f, 0.05f, "sail", "sail");
        }

        static void Swan3(Dictionary<string, MB> mb)
        {
            BaseHull(mb);
            // the neck, rising from the bow in one long S
            Vector3 P0 = new Vector3(0f, 0.42f, 0.86f), P1 = new Vector3(0f, 1.05f, 1.50f), P2 = new Vector3(0f, 1.62f, 0.66f), P3 = new Vector3(0f, 1.72f, 1.10f);
            Tube(mb["sail"], u => Bez(P0, P1, P2, P3, u), u => Mathf.Lerp(0.155f, 0.062f, Mathf.Pow(u, 0.6f)), 40, 18, 2f);
            foreach (float u in new[] { 0.2f, 0.27f })
            {
                Vector3 p = Bez(P0, P1, P2, P3, u), q = (Bez(P0, P1, P2, P3, u + 0.01f) - p).normalized;
                Vector3 ex = Vector3.right, ey = Vector3.Cross(q, ex); float r = Mathf.Lerp(0.155f, 0.062f, Mathf.Pow(u, 0.6f)) + 0.004f;
                Tube(mb["gold"], v => p + (ex * Mathf.Cos(v * 2f * Mathf.PI) + ey * Mathf.Sin(v * 2f * Mathf.PI)) * r, v => 0.014f, 28, 8, 1f);
            }
            Vector3 hd = new Vector3(0f, -0.30f, 1f).normalized, hc = P3 + hd * 0.05f;
            Tube(mb["sail"], u => P3 + hd * (u * 0.26f - 0.07f), u => 0.088f * Mathf.Pow(Mathf.Max(0.0001f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.86f, u))), 0.6f), 14, 16, 1f);
            Tube(mb["gold"], u => P3 + hd * (0.15f + u * 0.20f) + Vector3.down * 0.02f * u * u, u => Mathf.Lerp(0.05f, 0.006f, Mathf.Pow(u, 1.3f)), 10, 12, 1f);
            foreach (float s in new[] { -1f, 1f }) Sphere(mb["lacquer"], hc + new Vector3(s * 0.074f, 0.022f, 0.02f), 0.017f, 10, 8);
            for (int k = 0; k < 3; k++) Feather(mb, P3 + new Vector3(0f, 0.05f, -0.02f - 0.03f * k), new Vector3(0f, 0.75f - 0.22f * k, -1f), new Vector3(0f, 1f, 0.7f), 0.30f - 0.03f * k, 0.10f, -0.12f, "sail", "sail", 0.008f);
            // the raised wings: long feathers, then two rows of shorter ones over their roots
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 n = new Vector3(s * 0.9f, 0.28f, 0.25f), root = new Vector3(s * 0.56f, 0.50f, 0.42f), al = new Vector3(s * 0.04f, 0.0f, -0.42f);
                Vector3 up = new Vector3(s * 0.50f, 1f, 0.02f), dn = new Vector3(s * 0.36f, 0.20f, -1f);
                FeatherWing(mb, root, al, up, dn, n, 9, 1.12f, 0.78f, 0.30f, 0.10f, "sail", "glow");
                FeatherWing(mb, root + n.normalized * 0.05f, al * 0.9f, up, dn, n, 8, 0.74f, 0.52f, 0.26f, 0.08f, "sail", "sail");
                FeatherWing(mb, root + n.normalized * 0.09f, al * 0.8f, up, dn, n, 7, 0.42f, 0.30f, 0.22f, 0.05f, "sail", "sail");
            }
            FeatherWing(mb, new Vector3(-0.16f, 0.70f, -1.02f), new Vector3(0.32f, 0f, 0f), new Vector3(-1f, 0.38f, -0.25f), new Vector3(1f, 0.38f, -0.25f), new Vector3(0f, 0.25f, -1f), 9, 0.56f, 0.56f, 0.27f, 0.05f, "sail", "sail");
            FeatherWing(mb, new Vector3(-0.12f, 0.70f, -1.07f), new Vector3(0.24f, 0f, 0f), new Vector3(-1f, 0.45f, -0.25f), new Vector3(1f, 0.45f, -0.25f), new Vector3(0f, 0.25f, -1f), 7, 0.32f, 0.32f, 0.2f, 0.05f, "sail", "sail");
            // a ruff where the neck leaves the hull, and folded feathers down the swan's back
            for (int k = 0; k < 9; k++) { float a = Mathf.Lerp(-115f, 115f, k / 8f) * Mathf.Deg2Rad; Vector3 o = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)); Feather(mb, P0 + new Vector3(0f, 0.22f, 0.12f) + o * 0.10f, o + Vector3.down * 0.75f, o * 0.75f + Vector3.up, 0.42f, 0.2f, 0.1f); }
            for (int row = 0; row < 5; row++) for (int k = 0; k < 5 - row % 2; k++)
            {
                float x = (k - (4 - row % 2) * 0.5f) * 0.21f, z = 0.42f - row * 0.27f;
                Feather(mb, new Vector3(x, 0.60f - 0.55f * x * x + 0.02f * row, z), new Vector3(x * 0.25f, -0.10f, -1f), new Vector3(x * 0.8f, 1f, 0f), 0.52f, 0.27f, 0.06f);
            }
            Vector3 beak = P3 + hd * 0.33f + Vector3.down * 0.02f;
            LR = 0.125f; LH = 0.14f; LanternC = beak + new Vector3(0f, -0.36f, 0.01f); Cord(mb["cord"], beak);
        }

        // ================================================================ the lotus
        static void Lotus2(Dictionary<string, MB> mb)
        {
            Broad(mb);
            PetalRim(mb, Wide(0.68f, 0.5f, 0.36f), 6, 0.5f, 0.80f, 0.50f, 0.44f, 58f, "blush", "sail");
        }

        static void Lotus3(Dictionary<string, MB> mb)
        {
            var prof = BaseHull(mb);
            PetalRim(mb, prof, 7, 0.5f, 0.74f, 0.60f, 0.48f, 70f, "blush", "blush");
            PetalRim(mb, prof, 6, 0f, 0.95f, 0.60f, 0.46f, 42f, "sail", "blush");
            PetalRing(mb, 12, 0.0f, 0.44f, 0.78f, 0.40f, 0.66f, 0.42f, 38f, "sail", "sail");
            PetalRing(mb, 9, 0.5f, 0.30f, 0.46f, 0.42f, 0.66f, 0.38f, 20f, "glow", "sail");
            // the heart: a great lantern on a gold cup
            LR = 0.21f; LH = 0.23f; LanternC = new Vector3(0f, 0.92f, 0f);
            Tube(mb["gold"], u => new Vector3(0f, Mathf.Lerp(0.2f, 0.66f, u), 0f), u => Mathf.Lerp(0.05f, 0.13f, u * u), 10, 18, 1f);
            for (int i = 0; i < 12; i++)
            {
                float a = 2f * Mathf.PI * i / 12f; Vector3 o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), b = new Vector3(0f, 0.60f, 0f) + o * 0.10f, t = b + o * 0.20f + Vector3.up * 0.14f;
                Tube(mb["gold"], u => Vector3.Lerp(b, t, u) + Vector3.up * 0.05f * Mathf.Sin(Mathf.PI * u), u => 0.009f, 8, 6, 1f); Sphere(mb["gold"], t, 0.022f, 8, 6);
            }
        }

        // ================================================================ the lantern ship
        static void SquareSail(Dictionary<string, MB> mb, float mz, float y0, float y1, float w0, float w1, float belly, string back = "sail")
        {
            const int nx = 30, ny = 22;
            Vector3 S(float a, float b)
            {
                float half = Mathf.Lerp(w0, w1, b), y = Mathf.Lerp(y0, y1, b) + 0.05f * a * a * (1f - b) - 0.03f * a * a * b;
                float bl = belly * (1f - a * a * 0.85f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.94f, b))), 0.8f);
                return new Vector3(a * half, y, mz + 0.03f + bl);
            }
            var P = new Vector3[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++) P[i, j] = S(Mathf.Lerp(-1f, 1f, i / (float)nx), j / (float)ny);
            mb["sail"].map = (p, nn) => new Vector2(p.x / 1.4f + 0.5f, p.y / 1.5f);
            Sheet(mb["sail"], mb[back], P, p => Vector3.forward);
            foreach (float s in new[] { -1f, 1f }) Tube(mb["gold"], v => S(s, v), v => 0.014f, 24, 8, 1f);
            foreach (float b in new[] { 0f, 1f })
            {
                Tube(mb["gold"], v => S(Mathf.Lerp(-1.08f, 1.08f, v), b), v => 0.02f, 24, 10, 6f);
                foreach (float s in new[] { -1.08f, 1.08f }) Sphere(mb["gold"], S(s, b), 0.03f, 10, 7);
            }
            foreach (float b in new[] { 0.34f, 0.67f }) Tube(mb["gold"], v => S(Mathf.Lerp(-1f, 1f, v), b), v => 0.0115f, 28, 8, 1f);
        }

        static void GoldMast(Dictionary<string, MB> mb, float z, float top)
        {
            Tube(mb["gold"], v => new Vector3(0f, Mathf.Lerp(0.06f, top, v), z), v => Mathf.Lerp(0.03f, 0.02f, v), 8, 12, 6f);
            Sphere(mb["gold"], new Vector3(0f, top + 0.03f, z), 0.038f, 12, 8);
        }

        static void Fest2(Dictionary<string, MB> mb)
        {
            Inside(mb, BaseHull(mb), -1.25f, 1.25f, new[] { 0.28f, 0.42f });
            GoldMast(mb, 0.10f, 1.60f); SquareSail(mb, 0.10f, 0.66f, 1.48f, 0.74f, 0.50f, 0.27f);
            BowCrook(mb);
            foreach (float s in new[] { -1f, 1f }) Hang(mb, new Vector3(s * 0.80f, 0.70f, 0.14f), 0.02f, 0.72f);
            Hang(mb, SternHook(mb), 0.03f, 0.85f);
        }

        /// <summary>A gold hook curling over the stern; returns where a lantern hangs.</summary>
        static Vector3 SternHook(Dictionary<string, MB> mb)
        {
            Vector3 a = new Vector3(0f, 0.40f, -0.86f), b = new Vector3(0f, 0.95f, -0.86f), c = new Vector3(0f, 1.22f, -1.02f), d = new Vector3(0f, 1.12f, -1.26f);
            Tube(mb["gold"], u => Bez(a, b, c, d, u), u => Mathf.Lerp(0.024f, 0.015f, u), 24, 10, 1f); Sphere(mb["gold"], d, 0.024f, 10, 7); return d;
        }

        static void Fest3(Dictionary<string, MB> mb)
        {
            var prof = BaseHull(mb); Inside(mb, prof, -1.25f, 1.25f, new[] { 0.24f, 0.36f });
            GoldMast(mb, 0.42f, 1.52f); SquareSail(mb, 0.42f, 0.70f, 1.40f, 0.64f, 0.44f, 0.24f, "glow");
            GoldMast(mb, -0.28f, 1.95f); SquareSail(mb, -0.28f, 0.74f, 1.30f, 0.84f, 0.70f, 0.25f, "glow"); SquareSail(mb, -0.28f, 1.36f, 1.84f, 0.66f, 0.46f, 0.18f, "glow");
            // a fan of paper at the stern
            FeatherWing(mb, new Vector3(-0.22f, 0.62f, -0.98f), new Vector3(0.44f, 0f, 0f), new Vector3(-1f, 0.32f, -0.2f), new Vector3(1f, 0.32f, -0.2f), new Vector3(0f, 0.2f, -1f), 9, 0.46f, 0.46f, 0.24f, 0.04f, "sail", "sail");
            // the garland: bow to foremast, mast to mast, mainmast to stern
            void Garland(Vector3 a, Vector3 b, float sag, int n, float size)
            {
                Vector3 G(float u) => Vector3.Lerp(a, b, u) - Vector3.up * sag * 4f * u * (1f - u);
                Tube(mb["gold"], G, u => 0.008f, 24, 6, 1f);
                for (int i = 1; i <= n; i++) Hang(mb, G(i / (n + 1f)), 0.0f, size);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Garland(new Vector3(s * 0.70f, 1.80f * 0.72f, -0.24f), new Vector3(s * 0.34f, 0.86f, -1.06f), 0.05f, 2, 0.52f);
                Hang(mb, new Vector3(s * 0.90f, 0.76f, -0.24f), 0.0f, 0.62f);
                Hang(mb, new Vector3(s * 0.69f, 0.72f, 0.46f), 0.0f, 0.56f);
            }
            Garland(new Vector3(0f, 1.52f, 0.44f), new Vector3(0f, 1.16f, 1.26f), 0.04f, 1, 0.5f);
            LR = 0.13f; LH = 0.146f; BowCrook(mb);
        }
    }
}
