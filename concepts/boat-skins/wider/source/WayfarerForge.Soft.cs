// WayfarerForge.Soft (scratch): the classic paper boat in smooth, gently curved paper (no flat facets).
//   soft      classic proportions: round-bellied hull, raised points, a tall soft centre sail
//   softwide  soft with a hull 43% broader, all else the same (the game's Wayfarer since 2026-12-24)
//   softslim  longer and lower, the points swept higher, a slimmer sail

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        /// <summary>A smooth-shaded surface from a grid of points; normals from the grid, facing away from 'inside'.</summary>
        static void SmoothGrid(MB mb, Vector3[,] P, Func<Vector3, Vector3> outward, float push)
        {
            int nu = P.GetLength(0), nv = P.GetLength(1), start = mb.v.Count;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    Vector3 du = P[Mathf.Min(nu - 1, i + 1), j] - P[Mathf.Max(0, i - 1), j];
                    Vector3 dv = P[i, Mathf.Min(nv - 1, j + 1)] - P[i, Mathf.Max(0, j - 1)];
                    Vector3 n = Vector3.Cross(du, dv);
                    Vector3 o = outward(P[i, j]);
                    if (n.sqrMagnitude < 1e-10f) n = o;
                    n.Normalize();
                    if (Vector3.Dot(n, o) < 0f) n = -n;
                    mb.V(P[i, j] + n * push, n, mb.map(P[i, j], n));
                }
            for (int i = 0; i < nu - 1; i++)
                for (int j = 0; j < nv - 1; j++)
                {
                    int a = start + i * nv + j, b = a + nv;
                    if ((P[i, j] - P[i + 1, j]).sqrMagnitude < 1e-10f && (P[i, j + 1] - P[i + 1, j + 1]).sqrMagnitude < 1e-10f) continue;
                    mb.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// <summary>Closer sections toward the ends, where the rim turns: evenly spaced ones make its curve a polygon.</summary>
        static float Even(float f) => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * f);

        const float RimR = 0.016f;

        static void SoftHull(Dictionary<string, MB> mb, float z0, float z1, Func<float, Sec> prof)
        {
            const int nu = 56, nv = 24;
            MB o = mb["out"], i = mb["in"], gold = mb["gold"];
            o.map = (p, nn) => new Vector2(p.z / 2.6f + 0.5f, p.y / 0.8f);
            var P = new Vector3[nu + 1, nv + 1];
            var gl = new Vector3[nu + 1, 2];
            for (int a = 0; a <= nu; a++)
            {
                float u = Even(a / (float)nu), z = Mathf.Lerp(z0, z1, u);
                Sec q = prof(u);
                for (int b = 0; b <= nv; b++)
                {
                    float t = Mathf.Lerp(-1f, 1f, b / (float)nv);
                    // a soft round-bellied section that flares a little toward the rim
                    float x = q.w * Mathf.Sign(t) * Mathf.Pow(Mathf.Abs(t), 0.85f);
                    float y = q.k + (q.g - q.k) * Mathf.Pow(Mathf.Abs(t), 1.7f);
                    P[a, b] = new Vector3(x, y, z);
                }
                gl[a, 0] = P[a, 0]; gl[a, 1] = P[a, nv];
            }
            Func<Vector3, Vector3> outw = p => p - new Vector3(0f, Mathf.Max(p.y, 0.35f) + 0.35f, p.z * 0.85f);
            SmoothGrid(o, P, outw, 0f);
            SmoothGrid(i, P, p => -outw(p), Thick);
            // a soft gold rim roll along both gunwales, and a gold band a little below it. Both are wide
            // enough to stay over a pixel from the sailing camera: finer ones break up into beads and dashes
            foreach (int side in new[] { 0, 1 })
            {
                Tube(gold, u => SampleRim(gl, side, u, 0f), u => RimR, nu * 2, 10, 1f);
                float sg = side == 0 ? -1f : 1f;
                for (int a = 0; a < nu; a++)
                {
                    Vector3 p0 = gl[a, side], p1 = gl[a + 1, side];
                    Vector3 d0 = P[a, side == 0 ? 2 : nv - 2] - p0, d1 = P[a + 1, side == 0 ? 2 : nv - 2] - p1;
                    if (d0.sqrMagnitude < 1e-8f || d1.sqrMagnitude < 1e-8f) continue;
                    d0.Normalize(); d1.Normalize();
                    Vector3 ou = new Vector3(sg * 0.003f, 0f, 0f);
                    gold.Quad(p0 + d0 * 0.055f + ou, p1 + d1 * 0.055f + ou, p1 + d1 * 0.085f + ou, p0 + d0 * 0.085f + ou, new Vector3(sg, -0.4f, 0f));
                }
            }
            // sea mask at 80% of the side's height
            var mv = new List<Vector3>(); var mt = new List<int>();
            int bL = Mathf.RoundToInt(nv * 0.5f * (1f - Mathf.Pow(0.8f, 1f / 1.7f))), bR = nv - bL;
            for (int a = 8; a <= nu - 8; a += 2)
            {
                Vector3 L = P[a, bL], R = P[a, bR]; L.x *= 0.95f; R.x *= 0.95f;
                int b = mv.Count; mv.Add(L); mv.Add(R);
                if (b > 0) mt.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 });
            }
            s_mask = new Mesh { name = "sea mask" };
            s_mask.SetVertices(mv); s_mask.SetTriangles(mt, 0); s_mask.RecalculateNormals(); s_mask.RecalculateBounds();
        }

        static Vector3 SampleRim(Vector3[,] gl, int side, float u, float lift)
        {
            int n = gl.GetLength(0) - 1;
            float f = u * n; int a = Mathf.Min(n - 1, Mathf.FloorToInt(f));
            return Vector3.Lerp(gl[a, side], gl[a + 1, side], f - a) + Vector3.up * lift;
        }

        /// <summary>The classic centre sail, two softly rounded faces meeting at a gently curved ridge.</summary>
        static void SoftSail(Dictionary<string, MB> mb, Vector3 apex, float yb, float zb, float belly)
        {
            const int na = 20, nb = 16;
            mb["sail"].map = (p, nn) => new Vector2(p.z / 1.4f + 0.5f, p.y / 1.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                var P = new Vector3[na + 1, nb + 1];
                for (int a = 0; a <= na; a++)
                    for (int b = 0; b <= nb; b++)
                    {
                        float fa = a / (float)na, fb = b / (float)nb;
                        Vector3 bl = new Vector3(0f, yb, Mathf.Lerp(-zb, zb, fa));
                        Vector3 p = Vector3.Lerp(bl, apex, fb);
                        // the faces belly out softly, and the slanted edges curve a touch outward
                        p.x = s * (0.012f + belly * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * fa)), 0.7f) * Mathf.Pow(1f - fb, 0.9f));
                        p.z += (fa - 0.5f) * 0.12f * Mathf.Sin(Mathf.PI * fb) ;
                        P[a, b] = p;
                    }
                SmoothGrid(mb["sail"], P, p => new Vector3(s, 0f, 0f), 0f);
                for (int a = 0; a < nb; a++)
                {
                    GoldLine(mb["gold"], P[0, a], P[0, a + 1], new Vector3(s, 0f, 0f), 0.03f, 0.0025f);
                    GoldLine(mb["gold"], P[na, a], P[na, a + 1], new Vector3(s, 0f, 0f), 0.03f, 0.0025f);
                }
            }
            Sphere(mb["gold"], apex + new Vector3(0f, 0.012f, 0f), 0.024f, 10, 7);
        }

        // Half the hull's beam. Soft Fold was 0.46; the game's boat is the wide one.
        const float SoftBeam = 0.46f, SoftWideBeam = 0.66f;

        static void Soft(Dictionary<string, MB> mb, float beam)
        {
            SoftHull(mb, -1.25f, 1.25f, u =>
            {
                float e = Mathf.Abs(2f * u - 1f);
                return new Sec(beam * Mathf.Pow(Mathf.Max(0f, 1f - e * e), 0.6f), 0.55f + 0.32f * Mathf.Pow(e, 2.6f), 0.02f + 0.3f * Mathf.Pow(e, 3.2f));
            });
            SoftSail(mb, new Vector3(0f, 1.46f, -0.02f), 0.3f, 0.62f, 0.12f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }

        static void SoftSlim(Dictionary<string, MB> mb)
        {
            SoftHull(mb, -1.35f, 1.35f, u =>
            {
                float e = Mathf.Abs(2f * u - 1f);
                return new Sec(0.38f * Mathf.Pow(Mathf.Max(0f, 1f - e * e), 0.55f), 0.42f + 0.56f * Mathf.Pow(e, 3.2f), 0.02f + 0.34f * Mathf.Pow(e, 3.4f));
            });
            SoftSail(mb, new Vector3(0f, 1.36f, -0.04f), 0.24f, 0.5f, 0.09f);
            L0 = new Vector3(0f, 0.34f, 0.9f); L1 = new Vector3(0f, 0.9f, 0.96f); L2 = new Vector3(0f, 1.2f, 1.2f); L3 = new Vector3(0f, 1.16f, 1.46f);
            LanternC = new Vector3(0f, 0.92f, 1.49f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }
    }
}
