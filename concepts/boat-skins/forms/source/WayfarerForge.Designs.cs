// WayfarerForge.Designs (scratch): six fantasy paper-boat concepts in the Wayfarer colours
// (ivory washi outside, vermilion inside, gold foil). Baked as Resources/BoatSkins/wf_<name>.prefab
// for photographs only. Run: -executeMethod StarlitTides.EditorTools.WayfarerForge.Designs
// (env WF_DESIGNS=swan,lotus,junk,koi,moth,galleon)

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static Vector2 Auto(Vector3 p, Vector3 n)
        {
            n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (n.x >= n.y && n.x >= n.z) return new Vector2(p.z, p.y) * 0.5f;
            if (n.z >= n.y) return new Vector2(p.x, p.y) * 0.5f;
            return new Vector2(p.x, p.z) * 0.5f;
        }

        struct Sec { public float w, g, k; public Sec(float w, float g, float k) { this.w = w; this.g = g; this.k = k; } }
        static Mesh s_mask;

        static float Smooth(float a, float b, float u) { float t = Mathf.Clamp01((u - a) / (b - a)); return t * t * (3f - 2f * t); }

        // ---------------------------------------------------------------- a folded paper hull from a profile
        static void PaperHull(Dictionary<string, MB> mb, float z0, float z1, int n, Func<float, Sec> prof, bool transom)
        {
            MB o = mb["out"], i = mb["in"], gold = mb["gold"];
            o.map = (p, nn) => new Vector2(p.z / 2.6f + 0.5f, p.y / 0.8f);
            var secs = new List<Vector3[]>(); var cen = new List<Vector3>();
            for (int s = 0; s <= n; s++)
            {
                float u = s / (float)n, z = Mathf.Lerp(z0, z1, u);
                Sec q = prof(u); float w = Mathf.Max(0f, q.w);
                Vector3 G(float sg) => new Vector3(sg * w, q.g, z);
                Vector3 C(float sg) => new Vector3(sg * w * 0.38f, q.k + (q.g - q.k) * 0.42f, z);
                secs.Add(new[] { G(-1), C(-1), new Vector3(0f, q.k, z), C(1), G(1) });
                cen.Add(new Vector3(0f, q.g + 0.3f, z));
            }
            for (int s = 0; s < n; s++)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 a = secs[s][j], b = secs[s + 1][j], c = secs[s + 1][j + 1], d = secs[s][j + 1];
                    Vector3 h = (a + b + c + d) / 4f - (cen[s] + cen[s + 1]) / 2f;
                    o.Quad(a, b, c, d, h); i.Quad(a, b, c, d, -h, Thick);
                }
            if (transom)
            {
                Vector3[] S = secs[0];
                Vector3 m = S.Aggregate(Vector3.zero, (acc, p) => acc + p) / S.Length;
                for (int j = 0; j < 5; j++)
                {
                    Vector3 a = S[j], b = S[(j + 1) % 5];
                    o.Tri(m, a, b, Vector3.back); i.Tri(m, a, b, Vector3.forward, Thick);
                }
                gold.Quad(S[0], S[4], S[4] + Vector3.forward * 0.014f, S[0] + Vector3.forward * 0.014f, Vector3.up);
            }
            foreach (float sg in new[] { -1f, 1f })
            {
                int gi = sg < 0 ? 0 : 4, ci = sg < 0 ? 1 : 3;
                for (int s = 0; s < n; s++)
                {
                    Vector3 a = secs[s][gi], b = secs[s + 1][gi], inw = new Vector3(-sg * 0.012f, 0f, 0f);
                    gold.Quad(a, b, b + inw, a + inw, Vector3.up);
                    Vector3 da = (secs[s][ci] - a).normalized, db = (secs[s + 1][ci] - b).normalized, ou = new Vector3(sg * 0.004f, -0.001f, 0f);
                    gold.Quad(a + da * 0.03f + ou, b + db * 0.03f + ou, b + db * 0.045f + ou, a + da * 0.045f + ou, new Vector3(sg, -0.3f, 0f));
                }
            }
            // sea mask: a sheet across the inside at 80% of the side's height
            var mv = new List<Vector3>(); var mt = new List<int>();
            for (int s = transom ? 0 : 1; s <= (n - 1); s++)
            {
                Vector3 L = Vector3.Lerp(secs[s][1], secs[s][0], 0.65f), R = Vector3.Lerp(secs[s][3], secs[s][4], 0.65f);
                L.x *= 0.95f; R.x *= 0.95f;
                int b = mv.Count; mv.Add(L); mv.Add(R);
                if (b > 0) mt.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 });
            }
            s_mask = new Mesh { name = "sea mask" };
            s_mask.SetVertices(mv); s_mask.SetTriangles(mt, 0); s_mask.RecalculateNormals(); s_mask.RecalculateBounds();
        }

        // ---------------------------------------------------------------- folded pieces
        /// <summary>A pleated paper fan: rays from o between angles th0..th1 (degrees) in the U-V plane, ridges and valleys alternating.</summary>
        static void Fan(MB a, MB b, MB gold, Vector3 o, Vector3 U, Vector3 V, float th0, float th1, int pleats, Func<float, float> r1, float r0, float depth, bool serrate)
        {
            U.Normalize(); V = (V - Vector3.Dot(V, U) * U).normalized; Vector3 N = Vector3.Cross(U, V);
            var P = new Vector3[pleats + 1]; var Q = new Vector3[pleats + 1];
            for (int k = 0; k <= pleats; k++)
            {
                float t = k / (float)pleats, th = Mathf.Lerp(th0, th1, t) * Mathf.Deg2Rad;
                Vector3 d = Mathf.Cos(th) * U + Mathf.Sin(th) * V;
                float sg = k % 2 == 0 ? 1f : -1f;
                P[k] = o + d * r0;
                Q[k] = o + d * r1(t) * (serrate && k % 2 == 1 ? 0.86f : 1f) + N * sg * depth;
            }
            for (int k = 0; k < pleats; k++)
            {
                MB m = k % 2 == 0 ? a : b;
                m.Quad(P[k], Q[k], Q[k + 1], P[k + 1], N, 0.001f);
                m.Quad(P[k], Q[k], Q[k + 1], P[k + 1], -N, 0.001f);
                Vector3 ia = (P[k] - Q[k]).normalized * 0.018f, ib = (P[k + 1] - Q[k + 1]).normalized * 0.018f;
                gold.Quad(Q[k], Q[k + 1], Q[k + 1] + ib, Q[k] + ia, N, 0.0025f);
                gold.Quad(Q[k], Q[k + 1], Q[k + 1] + ib, Q[k] + ia, -N, 0.0025f);
            }
        }

        static void GoldLine(MB gold, Vector3 a, Vector3 b, Vector3 n, float w, float push = 0.003f)
        {
            Vector3 s = Vector3.Cross(b - a, n).normalized * w * 0.5f;
            gold.Quad(a - s, b - s, b + s, a + s, n, push);
            gold.Quad(a - s, b - s, b + s, a + s, -n, push);
        }

        /// <summary>A kite-shaped folded petal from b to tip, its centre crease a ridge on the 'up' side.</summary>
        static void Petal(MB front, MB back, MB gold, Vector3 b, Vector3 tip, Vector3 up, float width, float fold)
        {
            Vector3 ax = tip - b, side = Vector3.Cross(up, ax).normalized, upn = Vector3.Cross(ax, side).normalized;
            if (Vector3.Dot(upn, up) < 0f) upn = -upn;
            Vector3 mid = b + ax * 0.42f;
            Vector3 L = mid + side * width * 0.5f - upn * fold, R = mid - side * width * 0.5f - upn * fold;
            front.Tri(b, L, tip, upn, 0.0012f); front.Tri(b, tip, R, upn, 0.0012f);
            back.Tri(b, L, tip, -upn, 0.0012f); back.Tri(b, tip, R, -upn, 0.0012f);
            GoldLine(gold, L, tip, upn, 0.012f); GoldLine(gold, tip, R, upn, 0.012f);
        }

        /// <summary>A many-sided tube with flat facets: folded paper rather than a smooth rod.</summary>
        static void FlatTube(MB mb, Func<float, Vector3> curve, Func<float, float> rad, int segs, int sides)
        {
            var rings = new List<Vector3[]>(); var cs = new List<Vector3>();
            Vector3 prevN = Vector3.right;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs; Vector3 p = curve(u);
                Vector3 tan = (curve(Mathf.Min(1f, u + 0.01f)) - curve(Mathf.Max(0f, u - 0.01f))).normalized;
                Vector3 nx = Vector3.Cross(tan, Vector3.Cross(prevN, tan)).normalized; prevN = nx;
                Vector3 ny = Vector3.Cross(tan, nx);
                var r = new Vector3[sides];
                for (int k = 0; k < sides; k++) { float a = 2f * Mathf.PI * k / sides; r[k] = p + (nx * Mathf.Cos(a) + ny * Mathf.Sin(a)) * rad(u); }
                rings.Add(r); cs.Add(p);
            }
            for (int i = 0; i < segs; i++)
                for (int k = 0; k < sides; k++)
                {
                    Vector3 a = rings[i][k], b = rings[i + 1][k], c = rings[i + 1][(k + 1) % sides], d = rings[i][(k + 1) % sides];
                    mb.Quad(a, b, c, d, (a + b + c + d) / 4f - (cs[i] + cs[i + 1]) / 2f);
                }
            // close the ends
            foreach (int e in new[] { 0, segs })
            {
                Vector3 tip = cs[e], dir = e == 0 ? cs[0] - cs[1] : cs[segs] - cs[segs - 1];
                for (int k = 0; k < sides; k++) mb.Tri(tip, rings[e][k], rings[e][(k + 1) % sides], dir);
            }
        }

        static void Disc2(MB mb, Vector3 c, Vector3 n, float r, int sides, float push)
        {
            n.Normalize(); Vector3 a0 = Vector3.Cross(n, Vector3.up); if (a0.sqrMagnitude < 0.01f) a0 = Vector3.Cross(n, Vector3.right); a0.Normalize(); Vector3 b0 = Vector3.Cross(n, a0);
            for (int i = 0; i < sides; i++)
            {
                float t0 = 2f * Mathf.PI * i / sides, t1 = 2f * Mathf.PI * (i + 1) / sides;
                Vector3 p = c + (a0 * Mathf.Cos(t0) + b0 * Mathf.Sin(t0)) * r, q = c + (a0 * Mathf.Cos(t1) + b0 * Mathf.Sin(t1)) * r;
                mb.Tri(c, p, q, n, push); mb.Tri(c, p, q, -n, push);
            }
        }

        /// <summary>A folded wing: outline (a along A, b along B) fanned from the hinge, alternate points lifted to make creases.</summary>
        static void Wing(MB front, MB back, MB gold, Vector3 hinge, Vector3 A, Vector3 B, Vector2[] outline, float fold)
        {
            A.Normalize(); B = (B - Vector3.Dot(B, A) * A).normalized; Vector3 N = Vector3.Cross(A, B);
            Vector3 W(int i) => hinge + A * outline[i].x + B * outline[i].y + N * (i % 2 == 0 ? fold : -fold);
            for (int i = 0; i < outline.Length - 1; i++)
            {
                Vector3 p = W(i), q = W(i + 1);
                front.Tri(hinge, p, q, N, 0.0012f); back.Tri(hinge, p, q, -N, 0.0012f);
                GoldLine(gold, p, q, N, 0.012f);
                if (i % 2 == 1) GoldLine(gold, hinge, p, N, 0.007f);
            }
        }

        static void Pennant(MB silk, Vector3 at, float len, float sideBias)
        {
            for (int tail = 0; tail < 2; tail++)
            {
                float side = (tail == 0 ? -1f : 1f) * 0.6f + sideBias, L = len * (tail == 0 ? 1f : 0.8f);
                const int segs = 14;
                var pts = new List<Vector3>();
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    pts.Add(at + new Vector3(side * 0.08f * u + 0.04f * Mathf.Sin(u * 6.5f + tail * 1.7f) * u, -0.25f * u * u - 0.03f * Mathf.Sin(u * 9f + tail), -L * u));
                }
                for (int i = 0; i < segs; i++)
                {
                    float u0 = i / (float)segs, u1 = (i + 1) / (float)segs;
                    Vector3 t0 = Quaternion.AngleAxis(25f * Mathf.Sin(u0 * 7f + tail), Vector3.forward) * Vector3.up * Mathf.Lerp(0.022f, 0.016f, u0);
                    Vector3 t1 = Quaternion.AngleAxis(25f * Mathf.Sin(u1 * 7f + tail), Vector3.forward) * Vector3.up * Mathf.Lerp(0.022f, 0.016f, u1);
                    Vector3 a = pts[i] + t0, b = pts[i + 1] + t1, c = pts[i + 1] - t1, d = pts[i] - t0;
                    Vector3 h = Vector3.Cross(b - a, d - a);
                    silk.Quad(a, b, c, d, h, 0.0015f); silk.Quad(a, b, c, d, -h, 0.0015f);
                }
            }
        }

        static void BillowSail(MB mb, MB gold, MB spar, float z, float y0, float y1, float hw0, float hw1, float bulge)
        {
            const int nx = 4, ny = 3;
            var P = new Vector3[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    float u = i / (float)nx, v = j / (float)ny, hw = Mathf.Lerp(hw0, hw1, v);
                    P[i, j] = new Vector3(Mathf.Lerp(-hw, hw, u), Mathf.Lerp(y0, y1, v), z + bulge * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * (0.2f + 0.8f * v)));
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    mb.Quad(P[i, j], P[i + 1, j], P[i + 1, j + 1], P[i, j + 1], Vector3.forward, 0.001f);
                    mb.Quad(P[i, j], P[i + 1, j], P[i + 1, j + 1], P[i, j + 1], Vector3.back, 0.001f);
                }
            for (int i = 0; i < nx; i++) GoldLine(gold, P[i, 0], P[i + 1, 0], Vector3.forward, 0.014f);
            Vector3 l = new Vector3(-hw1 - 0.05f, y1, z), r = new Vector3(hw1 + 0.05f, y1, z);
            Tube(spar, u => Vector3.Lerp(l, r, u), u => 0.012f, 1, 8, 1f);
        }

        static void Cord(MB cord, Vector3 from)
        {
            Vector3 top = LanternC + Vector3.up * (LH + 0.022f);
            Tube(cord, u => Vector3.Lerp(from, top, u), u => 0.0045f, 4, 6, 1f);
        }

        static void Mast(MB mb, float z, float y0, float y1, float r)
        {
            Tube(mb, u => new Vector3(0f, Mathf.Lerp(y0, y1, u), z), u => Mathf.Lerp(r, r * 0.65f, u), 4, 10, 4f);
        }

        // ================================================================ the six designs

        /// 1. Swan Fold: a paper swan, neck arched, folded wings raised, a lantern hung from its beak.
        static void Swan(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.05f, 1.0f, 12, u => new Sec(0.42f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.7f),
                0.46f + 0.32f * Mathf.Pow(1f - u, 3f) + 0.1f * Mathf.Pow(u, 4f), 0.02f + 0.25f * Mathf.Pow(Mathf.Abs(2f * u - 1f), 3f)), false);
            Vector3 P0 = new Vector3(0f, 0.40f, 0.76f), P1 = new Vector3(0f, 1.0f, 1.22f), P2 = new Vector3(0f, 1.5f, 0.62f), P3 = new Vector3(0f, 1.56f, 0.98f);
            FlatTube(mb["sail"], u => Bez(P0, P1, P2, P3, u), u => Mathf.Lerp(0.11f, 0.045f, Mathf.Sqrt(u)), 16, 6);
            Vector3 hd = new Vector3(0f, -0.28f, 1f).normalized;
            FlatTube(mb["sail"], u => P3 + hd * (u * 0.14f), u => Mathf.Lerp(0.052f, 0.03f, u), 3, 5);
            FlatTube(mb["red"], u => P3 + hd * (0.14f + u * 0.12f), u => Mathf.Lerp(0.03f, 0.004f, u), 3, 4);
            foreach (float s in new[] { -1f, 1f }) Sphere(mb["lacquer"], P3 + hd * 0.07f + new Vector3(s * 0.044f, 0.014f, 0f), 0.011f, 8, 6);
            Petal(mb["red"], mb["red"], mb["gold"], P3 + new Vector3(0f, 0.03f, -0.03f), P3 + new Vector3(0f, 0.1f, -0.12f), Vector3.back, 0.05f, 0.01f);   // crest
            foreach (float s in new[] { -1f, 1f })
                Fan(mb["sail"], mb["sail"], mb["gold"], new Vector3(s * 0.3f, 0.5f, 0.22f), new Vector3(s * 0.25f, 0.25f, -1f), new Vector3(s * 0.5f, 1f, 0.1f),
                    4f, 88f, 11, t => Mathf.Lerp(1.05f, 0.62f, t), 0.05f, 0.035f, true);
            Fan(mb["sail"], mb["red"], mb["gold"], new Vector3(0f, 0.62f, -0.9f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, -0.35f), 25f, 155f, 8, t => 0.36f, 0.03f, 0.025f, true);
            Vector3 beak = P3 + hd * 0.22f;
            LanternC = beak + new Vector3(0f, -0.33f, 0.03f);
            Cord(mb["cord"], beak + new Vector3(0f, -0.01f, 0f));
        }

        /// 2. Lotus Lantern: a round boat crowned with two rings of folded petals round a standing lantern.
        static void Lotus(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -0.82f, 0.82f, 10, u => new Sec(0.6f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.55f),
                0.36f + 0.05f * Mathf.Pow(2f * u - 1f, 2f), 0.02f + 0.12f * Mathf.Pow(Mathf.Abs(2f * u - 1f), 3f)), false);
            for (int i = 0; i < 10; i++)
            {
                float a = 2f * Mathf.PI * i / 10f;
                Vector3 b = new Vector3(Mathf.Sin(a) * 0.56f, 0.3f, Mathf.Cos(a) * 0.76f);
                Vector3 od = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a) * 0.85f).normalized;
                Petal(mb["sail"], mb["sail"], mb["gold"], b, b + od * 0.4f + Vector3.up * 0.34f, Vector3.up, 0.36f, 0.05f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = 2f * Mathf.PI * (i + 0.5f) / 8f;
                Vector3 b = new Vector3(Mathf.Sin(a) * 0.36f, 0.3f, Mathf.Cos(a) * 0.5f);
                Vector3 od = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)).normalized;
                Petal(mb["red"], mb["sail"], mb["gold"], b, b + od * 0.17f + Vector3.up * 0.56f, Vector3.up, 0.3f, 0.05f);
            }
            LR = 0.125f; LH = 0.135f;
            LanternC = new Vector3(0f, 0.64f, 0f);
            Tube(mb["lacquer"], u => new Vector3(0f, Mathf.Lerp(0.15f, 0.48f, u), 0f), u => 0.045f, 1, 12, 1f);
            Disc(mb["gold"], new Vector3(0f, 0.482f, 0f), 0.07f, 16, 1f);
        }

        /// 3. Fan-sail Junk: a high-sterned paper junk under three pleated fan sails, a lantern astern.
        static void Junk(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.15f, 1.2f, 12, u =>
            {
                float w = 0.40f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((u - 0.42f) / 0.58f, 2f)));
                return new Sec(w, 0.44f + 0.42f * Mathf.Pow(1f - u, 3f) + 0.2f * Mathf.Pow(u, 3f), 0.03f + 0.16f * Mathf.Pow(u, 4f) + 0.06f * Mathf.Pow(1f - u, 3f));
            }, true);
            Quaternion yaw = Quaternion.Euler(0f, 28f, 0f);
            float[,] masts = { { 0.55f, 1.2f }, { -0.02f, 1.62f }, { -0.6f, 1.12f } };
            for (int m = 0; m < 3; m++)
            {
                float z = masts[m, 0], h = masts[m, 1];
                Mast(mb["bamboo"], z, 0.1f, h, 0.02f);
                Fan(mb["sail"], mb["red"], mb["gold"], new Vector3(0f, 0.6f, z + 0.03f), yaw * new Vector3(0f, 0.12f, -1f), yaw * new Vector3(0f, 1f, 0.15f),
                    8f, 84f, 7, t => Mathf.Lerp(0.8f, 1f, t) * (h - 0.6f), 0.04f, 0.03f, false);
                if (m == 1) Pennant(mb["silk"], new Vector3(0f, h, z), 0.5f, 0.3f);
            }
            foreach (float s in new[] { -1f, 1f })   // the junk's eyes
            {
                Vector3 c = new Vector3(s * 0.2f, 0.48f, 0.95f);
                Vector3 nrm = new Vector3(s, -0.2f, 0.35f);
                Disc2(mb["gold"], c, nrm, 0.055f, 16, 0.012f); Disc2(mb["red"], c, nrm, 0.038f, 16, 0.015f); Disc2(mb["lacquer"], c, nrm, 0.018f, 12, 0.018f);
            }
            L0 = new Vector3(0f, 0.7f, -0.95f); L1 = new Vector3(0f, 1.12f, -1.0f); L2 = new Vector3(0f, 1.3f, -1.2f); L3 = new Vector3(0f, 1.27f, -1.4f);
            LanternC = new Vector3(0f, 1.02f, -1.43f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }

        /// 4. Koi Fold: a paper koi, butterfly tail spread on the water, pleated fins, a spirit lantern floating at its mouth.
        static void Koi(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -0.9f, 1.05f, 12, u => new Sec(0.46f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), u > 0.5f ? 0.4f : 0.8f),
                0.42f + 0.1f * u * u + 0.06f * Mathf.Pow(1f - u, 2f), 0.02f + 0.2f * Mathf.Pow(1f - u, 3f) + 0.14f * Mathf.Pow(u, 5f)), false);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 eye = new Vector3(s * 0.26f, 0.44f, 0.83f);
                Sphere(mb["gold"], eye, 0.036f, 10, 7); Sphere(mb["lacquer"], eye + new Vector3(s * 0.022f, 0.004f, 0.012f), 0.02f, 8, 6);
                Vector3 b0 = new Vector3(s * 0.1f, 0.34f, 1.0f), b1 = new Vector3(s * 0.2f, 0.3f, 1.15f), b2 = new Vector3(s * 0.34f, 0.36f, 1.18f), b3 = new Vector3(s * 0.38f, 0.28f, 1.3f);
                Tube(mb["gold"], u => Bez(b0, b1, b2, b3, u), u => Mathf.Lerp(0.008f, 0.004f, u), 10, 6, 1f);
                // butterfly tail lobes, spread low over the water
                Fan(mb["red"], mb["sail"], mb["gold"], new Vector3(s * 0.04f, 0.5f, -0.8f), new Vector3(0f, 0.15f, -1f), new Vector3(s, 0.3f, -0.1f),
                    0f, 80f, 10, t => Mathf.Lerp(0.95f, 0.7f, t), 0.04f, 0.03f, true);
                // pectoral fins
                Fan(mb["red"], mb["red"], mb["gold"], new Vector3(s * 0.36f, 0.38f, 0.5f), new Vector3(s, -0.1f, -0.4f), new Vector3(0f, 0.2f, -1f),
                    0f, 70f, 6, t => 0.38f, 0.03f, 0.02f, true);
            }
            // dorsal fin over the deck
            Fan(mb["sail"], mb["red"], mb["gold"], new Vector3(0f, 0.5f, 0.42f), new Vector3(0f, 0.2f, -1f), new Vector3(0f, 1f, 0.2f),
                8f, 82f, 9, t => Mathf.Lerp(1.0f, 0.62f, t), 0.04f, 0.03f, true);
            // crown patch (koi markings)
            Petal(mb["red"], mb["red"], mb["gold"], new Vector3(0f, 0.53f, 0.72f), new Vector3(0f, 0.5f, 1.0f), Vector3.up, 0.24f, 0.02f);
            LanternC = new Vector3(0f, 0.66f, 1.34f);
        }

        /// 5. Paper Moth: a slender skiff carried under four folded moth wings with eye-spots, antennae curled forward.
        static void Moth(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.1f, 1.15f, 12, u => new Sec(0.34f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.6f),
                0.40f + 0.32f * Mathf.Pow(u, 3f) + 0.22f * Mathf.Pow(1f - u, 3f), 0.02f + 0.2f * Mathf.Pow(Mathf.Abs(2f * u - 1f), 3f)), false);
            Vector3 b0 = new Vector3(0f, 0.25f, 0.02f), top = new Vector3(0f, 1.0f, 0.12f);
            FlatTube(mb["red"], u => Vector3.Lerp(b0, top, u), u => Mathf.Lerp(0.055f, 0.03f, u), 6, 6);
            var fore = new[] { new Vector2(0.04f, 0.1f), new Vector2(0.22f, 0.36f), new Vector2(0.5f, 0.56f), new Vector2(0.78f, 0.6f), new Vector2(0.92f, 0.45f), new Vector2(0.9f, 0.22f), new Vector2(0.7f, 0.06f), new Vector2(0.4f, -0.02f), new Vector2(0.12f, -0.02f) };
            var hind = new[] { new Vector2(0.06f, -0.04f), new Vector2(0.36f, -0.06f), new Vector2(0.62f, -0.16f), new Vector2(0.72f, -0.36f), new Vector2(0.62f, -0.56f), new Vector2(0.48f, -0.8f), new Vector2(0.36f, -0.58f), new Vector2(0.18f, -0.36f), new Vector2(0.05f, -0.16f) };
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 hf = new Vector3(s * 0.04f, 0.86f, 0.06f), Af = new Vector3(s * 0.8f, 0.6f, 0f), B = new Vector3(0f, 0.1f, 1f);
                Wing(mb["sail"], mb["sail"], mb["gold"], hf, Af, B, fore, 0.025f);
                Vector3 hh = new Vector3(s * 0.04f, 0.8f, 0.0f), Ah = new Vector3(s * 0.88f, 0.48f, 0f);
                Wing(mb["sail"], mb["red"], mb["gold"], hh, Ah, B, hind, 0.022f);
                // eye-spot on the forewing
                Vector3 An = Af.normalized, Bn = (B - Vector3.Dot(B, An) * An).normalized, N = Vector3.Cross(An, Bn);
                Vector3 c = hf + An * 0.62f + Bn * 0.3f;
                Disc2(mb["gold"], c, N, 0.11f, 20, 0.006f); Disc2(mb["red"], c, N, 0.083f, 20, 0.009f); Disc2(mb["sail"], c, N, 0.035f, 12, 0.012f);
                Vector3 a1 = top + new Vector3(s * 0.05f, 0.15f, 0.1f), a2 = top + new Vector3(s * 0.2f, 0.4f, 0.3f), a3 = top + new Vector3(s * 0.28f, 0.33f, 0.5f);
                Tube(mb["gold"], u => Bez(top, a1, a2, a3, u), u => Mathf.Lerp(0.009f, 0.005f, u), 12, 6, 1f);
                Sphere(mb["gold"], a3, 0.018f, 8, 6);
            }
            L0 = new Vector3(0f, 0.36f, 0.86f); L1 = new Vector3(0f, 0.9f, 0.92f); L2 = new Vector3(0f, 1.16f, 1.12f); L3 = new Vector3(0f, 1.12f, 1.38f);
            LanternC = new Vector3(0f, 0.88f, 1.41f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }

        /// 6. Scroll Galleon: a folded galleon with stepped castles, a rolled-scroll figurehead and billowing paper sails.
        static void Galleon(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.15f, 1.2f, 14, u =>
            {
                float w = 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((u - 0.45f) / 0.55f, 2f)));
                float g = 0.42f + 0.24f * (1f - Smooth(0.12f, 0.2f, u)) + 0.12f * Smooth(0.8f, 0.88f, u) + 0.1f * Mathf.Pow(u, 4f);
                return new Sec(w, g, 0.03f + 0.16f * Mathf.Pow(u, 4f) + 0.04f * Mathf.Pow(1f - u, 2f));
            }, true);
            // rolled scroll at the bow
            Vector3 c = new Vector3(0f, 0.84f, 1.32f);
            const int sn = 40;
            var sp = new List<Vector3>();
            for (int i = 0; i <= sn; i++)
            {
                float t = i / (float)sn, a = Mathf.Lerp(-121f, 300f, t) * Mathf.Deg2Rad, r = 0.233f * (1f - 0.72f * t);
                sp.Add(c + new Vector3(0f, r * Mathf.Sin(a), r * Mathf.Cos(a)));
            }
            for (int i = 0; i < sn; i++)
            {
                Vector3 hw = new Vector3(0.065f, 0f, 0f), a = sp[i], b = sp[i + 1];
                Vector3 n = Vector3.Cross(b - a, hw);
                mb["sail"].Quad(a - hw, b - hw, b + hw, a + hw, n, 0.001f); mb["sail"].Quad(a - hw, b - hw, b + hw, a + hw, -n, 0.001f);
                GoldLine(mb["gold"], a - hw, b - hw, Vector3.right, 0.01f); GoldLine(mb["gold"], a + hw, b + hw, Vector3.right, 0.01f);
            }
            float[,] masts = { { 0.6f, 1.3f }, { 0f, 1.72f }, { -0.62f, 1.26f } };
            for (int m = 0; m < 3; m++)
            {
                float z = masts[m, 0], h = masts[m, 1], mid = Mathf.Lerp(0.62f, h, 0.52f);
                Mast(mb["lacquer"], z, 0.1f, h + 0.06f, 0.022f);
                BillowSail(m == 1 ? mb["red"] : mb["sail"], mb["gold"], mb["gold"], z + 0.03f, 0.64f, mid - 0.02f, 0.34f, 0.3f, 0.1f);
                BillowSail(mb["sail"], mb["gold"], mb["gold"], z + 0.03f, mid + 0.02f, h - 0.04f, 0.27f, 0.21f, 0.08f);
                Sphere(mb["gold"], new Vector3(0f, h + 0.08f, z), 0.022f, 8, 6);
                if (m == 1) Pennant(mb["silk"], new Vector3(0f, h + 0.05f, z), 0.5f, 0.2f);
            }
            L0 = new Vector3(0f, 0.62f, -0.98f); L1 = new Vector3(0f, 1.08f, -1.0f); L2 = new Vector3(0f, 1.26f, -1.2f); L3 = new Vector3(0f, 1.23f, -1.38f);
            LanternC = new Vector3(0f, 0.98f, -1.41f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }

        // ================================================================ bake
        public static void Designs()
        {
            try
            {
                ImportTextures();
                string list = Environment.GetEnvironmentVariable("WF_DESIGNS");
                if (string.IsNullOrEmpty(list)) list = "swan,lotus,junk,koi,moth,galleon";
                foreach (string d in list.Split(','))
                {
                    try { BakeDesign(d); } catch (Exception e) { Debug.LogError("[WF] " + d + " failed: " + e); }
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[WF] done");
            }
            catch (Exception e) { Debug.LogError("[WF] failed: " + e); }
        }

        /// <summary>Matte gold leaf with a little light of its own: polished metal this thin glitters pixel by pixel.</summary>
        static Material SoftGold()
        {
            Material m = Plain("gold", new Color(0.8f, 0.65f, 0.42f), 0.15f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.09f, 0.07f, 0.04f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            return m;
        }

        static void BakeDesign(string name)
        {
            string id = Environment.GetEnvironmentVariable("WF_GAME_ID") ?? "wf_" + name;
            L0 = new Vector3(0f, 0.36f, 0.80f); L1 = new Vector3(0f, 0.86f, 0.86f); L2 = new Vector3(0f, 1.14f, 1.08f); L3 = new Vector3(0f, 1.10f, 1.34f);
            LanternC = new Vector3(0f, 0.86f, 1.37f); LR = 0.105f; LH = 0.118f; s_mask = null;

            Material moteA = null, moteB = null, glowMat = null; Mesh quad = null;
            foreach (MeshRenderer r in AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "wayfarer.prefab").GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "FX Mote" && r.transform.localScale.x < 0.05f) { if (moteA == null) moteA = r.sharedMaterial; else if (r.sharedMaterial != moteA && moteB == null) moteB = r.sharedMaterial; quad = r.GetComponent<MeshFilter>().sharedMesh; }
                if (r.name == "FX Glow" && r.transform.localScale.x < 0.7f) glowMat = r.sharedMaterial;
            }
            if (moteB == null) moteB = moteA;
            moteA = SaveMat(new Material(moteA) { name = "mote_a" }); moteB = SaveMat(new Material(moteB) { name = "mote_b" }); glowMat = SaveMat(new Material(glowMat) { name = "glow" });
            Mesh quadCopy = UnityEngine.Object.Instantiate(quad); quadCopy.name = id + " quad";

            var mats = new Dictionary<string, Material>
            {
                ["out"] = Lit("out", Color.white, "out", 0.3f, 1f, new Color(0.13f, 0.125f, 0.1f), null),
                ["in"] = Classic ? Lit("in_ivory", Color.white, "in_ivory", 0.3f, 1f, new Color(0.1f, 0.095f, 0.08f), null) : Lit("in_vermilion", Color.white, "in_vermilion", 0.3f, 1f, new Color(0.05f, 0.045f, 0.04f), null),
                ["red"] = Lit("red", Color.white, "in_vermilion", 0.3f, 1f, new Color(0.06f, 0.05f, 0.045f), null),
                ["sail"] = Lit("sail", Color.white, "sail", 0.3f, 1f, new Color(0.14f, 0.13f, 0.105f), null),
                ["gold"] = SoftGold(),
                ["silk"] = Plain("silk", new Color(0.72f, 0.12f, 0.08f), 0f, 0.55f),
                ["bamboo"] = BambooMat(),
                ["lacquer"] = Plain("lacquer", new Color(0.06f, 0.05f, 0.05f), 0f, 0.78f),
                ["cord"] = Plain("cord", new Color(0.42f, 0.1f, 0.06f), 0f, 0.3f),
                ["tassel"] = Classic ? Plain("tassel_ivory", new Color(0.86f, 0.68f, 0.38f), 0.6f, 0.5f) : Plain("tassel", new Color(0.75f, 0.13f, 0.08f), 0f, 0.4f),
                ["lantern"] = Classic ? Lit("lantern_ivory", new Color(1f, 0.96f, 0.88f), "lantern_ivory", 0.4f, 1f, new Color(2.6f, 1.7f, 0.8f), "lantern_ivory")
                                      : Lit("lantern", new Color(1f, 0.95f, 0.85f), "lantern", 0.4f, 1f, new Color(2.6f, 1.6f, 0.65f), "lantern"),
            };
            mats["out"].SetTexture("_EmissionMap", Tex("out_albedo"));
            mats["sail"].SetTexture("_EmissionMap", Tex("sail_albedo"));
            mats["in"].SetTexture("_EmissionMap", Tex(Classic ? "in_ivory_albedo" : "in_vermilion_albedo"));
            mats["red"].SetTexture("_EmissionMap", Tex("in_vermilion_albedo"));
            FormMats(name, mats);
            foreach (string k in mats.Keys.ToList()) mats[k] = SaveMat(mats[k]);

            Extra.Clear();
            var mb = mats.Keys.ToDictionary(k => k, k => new MB());
            foreach (var m in mb.Values) m.map = Auto;
            switch (name)
            {
                case "swan": Swan(mb); break;
                case "lotus": Lotus(mb); break;
                case "junk": Junk(mb); break;
                case "koi": Koi(mb); break;
                case "moth": Moth(mb); break;
                case "galleon": Galleon(mb); break;
                default: if (!SimpleDesign(name, mb)) throw new ArgumentException("no design " + name); break;
            }
            var lmb = new Dictionary<string, MB> { ["lantern"] = new MB(), ["lacquer"] = new MB(), ["gold"] = new MB(), ["tassel"] = new MB() };
            BuildLantern(lmb["lantern"], lmb["lacquer"], lmb["gold"], lmb["tassel"]);
            Vector3 keepC = LanternC; float keepR = LR, keepH = LH;
            foreach (Vector4 e in Extra) { LanternC = e; LR = 0.105f * e.w; LH = 0.118f * e.w; BuildLantern(lmb["lantern"], lmb["lacquer"], lmb["gold"], lmb["tassel"]); }
            LanternC = keepC; LR = keepR; LH = keepH;

            var root = new GameObject(id).transform;
            var meshes = new List<Mesh>();
            foreach (var kv in mb)
            {
                if (kv.Value.v.Count == 0) continue;
                var go = new GameObject("Part"); go.transform.SetParent(root, false);
                Mesh m = kv.Value.Mesh(id + " " + kv.Key); meshes.Add(m);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key];
                r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
            var lantern = new GameObject("FX Lantern").transform; lantern.SetParent(root, false);
            foreach (var kv in lmb)
            {
                var go = new GameObject(kv.Key == "lantern" ? "Lantern Paper" : "Lantern " + kv.Key); go.transform.SetParent(lantern, false);
                Mesh m = kv.Value.Mesh(id + " lantern " + kv.Key); meshes.Add(m);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key];
                r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off;
            }
            var lg = new GameObject("FX Light"); lg.transform.SetParent(lantern, false); lg.transform.localPosition = LanternC;
            var light = lg.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.72f, 0.4f); light.intensity = 5f; light.range = 6f; light.shadows = LightShadows.None;
            Billboard(lantern, "FX Glow", LanternC, 0.42f * LR / 0.105f, glowMat, quadCopy);
            foreach (Vector4 e in Extra) Billboard(lantern, "FX Glow", e, 0.42f * e.w, glowMat, quadCopy);
            var rnd = new System.Random(5);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rr = 0.14f + (float)rnd.NextDouble() * 0.24f;
                Vector3 p = LanternC + new Vector3(Mathf.Cos(a) * rr, -0.1f + (float)rnd.NextDouble() * 0.38f, Mathf.Sin(a) * rr * 0.8f - 0.05f);
                Billboard(lantern, "FX Mote", p, 0.018f + (float)rnd.NextDouble() * 0.014f, i % 3 == 0 ? moteB : moteA, quadCopy);
            }
            if (s_mask != null)
            {
                s_mask.name = id + " sea mask"; meshes.Add(s_mask);
                var mg = new GameObject("Sea Mask Shape"); mg.transform.SetParent(root, false); mg.AddComponent<MeshFilter>().sharedMesh = s_mask;
            }
            meshes.Add(quadCopy);
            string meshPath = Gen + "Meshes/" + id + ".asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(meshes[0], meshPath);
            foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, meshPath);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabDir + id + ".prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            Debug.Log("[WF] baked " + id + ", verts " + meshes.Sum(m => m.vertexCount));
        }
    }
}
