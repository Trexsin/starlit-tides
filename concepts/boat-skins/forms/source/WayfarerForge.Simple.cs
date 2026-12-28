// WayfarerForge.Simple (scratch): three simple, classy paper boats in the Wayfarer colours.
//   crescent  a slender crescent hull, ends swept high, a lantern on a gold hook at the bow, one silk ribbon
//   sloop     a clean folded hull under one curved paper sail on a fine gold mast
//   canopy    a low paper boat under a small folded roof, the lantern hung beneath its front gable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static bool SimpleDesign(string name, Dictionary<string, MB> mb)
        {
            switch (name)
            {
                case "crescent": Crescent(mb); return true;
                case "sloop": Sloop(mb); return true;
                case "canopy": Canopy(mb); return true;
                case "soft": Soft(mb, SoftBeam); return true;
                case "softwide": Soft(mb, SoftWideBeam); return true;
                case "softslim": SoftSlim(mb); return true; default: return WideDesign(name, mb) || FormDesign(name, mb);
            }
            return false;
        }

        static float Sn(float u) => Mathf.Max(0f, Mathf.Sin(Mathf.PI * u));

        static void GoldHook(MB gold, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tube(gold, u => Bez(a, b, c, d, u), u => Mathf.Lerp(0.011f, 0.007f, u), 18, 8, 1f);
            Sphere(gold, a, 0.016f, 8, 6);
        }

        /// A slender crescent: both ends sweep up, the bow carries a lantern on a gold hook.
        static void Crescent(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.25f, 1.25f, 18, u =>
            {
                float e = Mathf.Abs(2f * u - 1f);
                return new Sec(0.34f * Mathf.Pow(Sn(u), 0.75f), 0.38f + 0.62f * Mathf.Pow(e, 3.4f) + (u > 0.5f ? 0.08f * Mathf.Pow(e, 6f) : 0f), 0.02f + 0.34f * Mathf.Pow(e, 3f));
            }, false);
            Vector3 bow = new Vector3(0f, 1.08f, 1.25f), stern = new Vector3(0f, 1.0f, -1.25f);
            GoldHook(mb["gold"], bow, bow + new Vector3(0f, 0.16f, 0.02f), bow + new Vector3(0f, 0.2f, 0.22f), bow + new Vector3(0f, 0.1f, 0.3f));
            Sphere(mb["gold"], stern, 0.018f, 8, 6);
            Pennant(mb["silk"], stern + new Vector3(0f, -0.01f, -0.01f), 0.55f, 0f);
            LanternC = bow + new Vector3(0f, -0.15f, 0.3f);
            Cord(mb["cord"], bow + new Vector3(0f, 0.095f, 0.3f));
        }

        /// A clean folded hull under one curved paper sail on a fine gold mast.
        static void Sloop(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.1f, 1.15f, 14, u =>
            {
                float w = 0.38f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow((u - 0.42f) / 0.58f, 2f)), 0.5f);
                return new Sec(w, 0.42f + 0.38f * Mathf.Pow(u, 3.5f) + 0.12f * Mathf.Pow(1f - u, 3f), 0.02f + 0.22f * Mathf.Pow(u, 4f) + 0.06f * Mathf.Pow(1f - u, 2f));
            }, true);
            const float mz = 0.3f;
            Quaternion yaw = Quaternion.Euler(0f, 18f, 0f);
            Vector3 R(Vector3 p) => new Vector3(0f, p.y, mz) + yaw * new Vector3(p.x, 0f, p.z - mz);
            Tube(mb["gold"], u => new Vector3(0f, Mathf.Lerp(0.08f, 1.86f, u), mz), u => Mathf.Lerp(0.016f, 0.01f, u), 4, 10, 1f);
            Sphere(mb["gold"], new Vector3(0f, 1.88f, mz), 0.022f, 8, 6);
            Vector3 tack = new Vector3(0f, 0.55f, mz - 0.02f), head = new Vector3(0f, 1.8f, mz - 0.02f), clew = new Vector3(0f, 0.56f, -0.82f);
            // the sail: one sheet, gently curved, folded in three soft facets
            const int nx = 5, ny = 6;
            var P = new Vector3[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    float a = i / (float)nx, b = j / (float)ny;
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(tack, clew, a), head, b);
                    p.x += 0.11f * Mathf.Sin(Mathf.PI * a) * (1f - b) * Mathf.Sin(Mathf.PI * (0.25f + 0.75f * b));
                    P[i, j] = R(p);
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    mb["sail"].Quad(P[i, j], P[i + 1, j], P[i + 1, j + 1], P[i, j + 1], Vector3.right, 0.001f);
                    mb["sail"].Quad(P[i, j], P[i + 1, j], P[i + 1, j + 1], P[i, j + 1], Vector3.left, 0.001f);
                }
            for (int i = 0; i < nx; i++) GoldLine(mb["gold"], P[i, 0], P[i + 1, 0], Vector3.right, 0.014f);
            for (int j = 0; j < ny; j++) GoldLine(mb["gold"], P[nx, j], P[nx, j + 1], Vector3.right, 0.012f);
            Tube(mb["gold"], u => Vector3.Lerp(R(tack), R(clew + new Vector3(0f, 0f, -0.04f)), u), u => 0.009f, 1, 8, 1f);   // boom
            Pennant(mb["silk"], new Vector3(0f, 1.86f, mz), 0.42f, 0.1f);
            Vector3 bow = new Vector3(0f, 0.8f, 1.15f);
            GoldHook(mb["gold"], bow, bow + new Vector3(0f, 0.18f, 0f), bow + new Vector3(0f, 0.24f, 0.2f), bow + new Vector3(0f, 0.14f, 0.28f));
            LanternC = bow + new Vector3(0f, -0.1f, 0.28f);
            Cord(mb["cord"], bow + new Vector3(0f, 0.135f, 0.28f));
        }

        /// A low paper boat under a small folded roof; the lantern hangs beneath the front gable.
        static void Canopy(Dictionary<string, MB> mb)
        {
            PaperHull(mb, -1.1f, 1.1f, 14, u =>
            {
                float e = Mathf.Abs(2f * u - 1f);
                return new Sec(0.44f * Mathf.Pow(Sn(u), 0.5f), 0.40f + 0.26f * Mathf.Pow(e, 3f), 0.02f + 0.2f * Mathf.Pow(e, 3f));
            }, false);
            const float z0 = -0.36f, z1 = 0.36f, yr = 1.02f, ye = 0.74f, xe = 0.46f, over = 0.08f;
            foreach (float s in new[] { -1f, 1f })
            {
                // each roof side folded once along its length
                Vector3 r0 = new Vector3(0f, yr, z0 - over), r1 = new Vector3(0f, yr, z1 + over);
                Vector3 m0 = new Vector3(s * xe * 0.5f, Mathf.Lerp(ye, yr, 0.5f) + 0.025f, z0 - over), m1 = new Vector3(s * xe * 0.5f, Mathf.Lerp(ye, yr, 0.5f) + 0.025f, z1 + over);
                Vector3 e0 = new Vector3(s * xe, ye, z0 - over), e1 = new Vector3(s * xe, ye, z1 + over);
                Vector3 up = new Vector3(s * 0.5f, 1f, 0f);
                mb["sail"].Quad(r0, r1, m1, m0, up, 0.0015f); mb["sail"].Quad(m0, m1, e1, e0, up, 0.0015f);
                mb["red"].Quad(r0, r1, m1, m0, -up, 0.0015f); mb["red"].Quad(m0, m1, e1, e0, -up, 0.0015f);
                GoldLine(mb["gold"], e0, e1, up, 0.016f, 0.004f);
                GoldLine(mb["gold"], e0, m0, Vector3.forward, 0.012f, 0.004f); GoldLine(mb["gold"], m0, r0, Vector3.forward, 0.012f, 0.004f);
                GoldLine(mb["gold"], e1, m1, Vector3.forward, 0.012f, 0.004f); GoldLine(mb["gold"], m1, r1, Vector3.forward, 0.012f, 0.004f);
                foreach (float z in new[] { z0, z1 })
                    Tube(mb["lacquer"], u => new Vector3(s * 0.28f, Mathf.Lerp(0.3f, ye + 0.02f, u), z), u => 0.014f, 2, 8, 1f);
            }
            Tube(mb["gold"], u => new Vector3(0f, yr + 0.008f, Mathf.Lerp(z0 - over - 0.03f, z1 + over + 0.03f, u)), u => 0.012f, 1, 8, 1f);   // ridge
            foreach (float z in new[] { z0 - over - 0.03f, z1 + over + 0.03f }) Sphere(mb["gold"], new Vector3(0f, yr + 0.008f, z), 0.02f, 8, 6);
            LanternC = new Vector3(0f, 0.78f, z1 + 0.02f);
            Cord(mb["cord"], new Vector3(0f, yr - 0.01f, z1 + 0.02f));
            Pennant(mb["silk"], new Vector3(0f, yr + 0.01f, z0 - over - 0.03f), 0.42f, 0f);
        }
    }
}
