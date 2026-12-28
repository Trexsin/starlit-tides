// WayfarerForge.Wide (scratch): wider, richer versions of the default ivory paper boat. All are smooth
// curved paper with matte gold trim, about 40% broader in the beam than Soft Fold, and each has something
// that reads from the sailing camera (behind and above), where Soft Fold's fore-and-aft sail is a thin line.
//   broad    the classic fold, broad-bellied, with a turned-down cuff and a full rounded peak
//   billow   a wide hull under one billowing sail set across it, the lantern at the stern
//   petal    a hull whose rim opens into two rows of paper petals, the lantern in its heart
//   fan      a pleated paper fan raised at the stern
//   canopy2  a rounded paper canopy on bamboo hoops
// Run: WF_CLASSIC=1 WF_DESIGNS=broad,billow,petal,fan,canopy2 -executeMethod ...WayfarerForge.Designs

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static bool WideDesign(string name, Dictionary<string, MB> mb)
        {
            switch (name)
            {
                case "broad": Broad(mb); return true;
                case "billow": Billow(mb); return true;
                case "petal": PetalBoat(mb); return true;
                case "fan": FanBoat(mb); return true;
                case "canopy2": RoundCanopy(mb); return true;
            }
            return false;
        }

        /// <summary>A broad hull: half width w, side height g, ends raised by rise.</summary>
        static Func<float, Sec> Wide(float w, float g, float rise, float full = 0.52f) => u =>
        {
            float e = Mathf.Abs(2f * u - 1f);
            return new Sec(w * Mathf.Pow(Mathf.Max(0f, 1f - e * e), full), g + rise * Mathf.Pow(e, 2.6f), 0.02f + 0.3f * Mathf.Pow(e, 3.2f));
        };

        /// <summary>A point on the hull (SoftHull's section): u along it, t across it (-1 left rim, 0 keel, 1 right rim).</summary>
        static Vector3 HullPt(Func<float, Sec> prof, float z0, float z1, float u, float t)
        {
            Sec q = prof(u); float a = Mathf.Abs(t);
            return new Vector3(q.w * Mathf.Sign(t) * Mathf.Pow(a, 0.85f), q.k + (q.g - q.k) * Mathf.Pow(a, 1.7f), Mathf.Lerp(z0, z1, u));
        }

        /// <summary>A sheet of paper seen from both sides.</summary>
        static void Sheet(MB front, MB back, Vector3[,] P, Func<Vector3, Vector3> face)
        {
            SmoothGrid(front, P, face, 0.002f);
            SmoothGrid(back, P, p => -face(p), 0.002f);
        }

        /// <summary>What the sailing camera sees inside: fine gold ribs and the seats.</summary>
        static void Inside(Dictionary<string, MB> mb, Func<float, Sec> prof, float z0, float z1, float[] seats)
        {
            for (int k = 0; k < 6; k++)
            {
                float u = Mathf.Lerp(0.2f, 0.8f, k / 5f);
                Tube(mb["gold"], v =>
                {
                    Vector3 p = HullPt(prof, z0, z1, u, Mathf.Lerp(-0.93f, 0.93f, v));
                    return new Vector3(p.x * 0.975f, p.y + 0.016f, p.z);
                }, v => 0.012f, 28, 8, 3f);
            }
            foreach (float u in seats)
            {
                Sec q = prof(u); float y = q.g - 0.1f, t = Mathf.Pow((y - q.k) / (q.g - q.k), 1f / 1.7f), x = q.w * Mathf.Pow(t, 0.85f) * 0.985f, z = Mathf.Lerp(z0, z1, u);
                const float d = 0.075f, h = 0.022f;
                Vector3 V(float sx, float dy, float dz) => new Vector3(sx * x, y + dy, z + dz);
                mb["sail"].Quad(V(-1, 0, -d), V(1, 0, -d), V(1, 0, d), V(-1, 0, d), Vector3.up);
                mb["sail"].Quad(V(-1, -h, -d), V(1, -h, -d), V(1, -h, d), V(-1, -h, d), Vector3.down);
                foreach (float s in new[] { -1f, 1f }) Tube(mb["gold"], v => V(Mathf.Lerp(-1f, 1f, v), -h * 0.5f, s * d), v => 0.013f, 2, 8, 1f);
            }
        }

        /// <summary>The top of the paper turned down over the outside: a band standing a little proud, gold along its foot.</summary>
        static void SoftCuff(Dictionary<string, MB> mb, Func<float, Sec> prof, float z0, float z1, float from)
        {
            const int nu = 60, nv = 6;
            foreach (float s in new[] { -1f, 1f })
            {
                var P = new Vector3[nu + 1, nv + 1];
                for (int a = 0; a <= nu; a++)
                    for (int b = 0; b <= nv; b++)
                    {
                        float fb = b / (float)nv, u = Even(a / (float)nu);
                        // proud of the hull's sides, and of its points at the ends, where the two sides meet
                        float off = Mathf.Lerp(0.03f, 0.008f, fb), end = Smooth(0.8f, 1f, Mathf.Abs(2f * u - 1f));
                        Vector3 p = HullPt(prof, z0, z1, u, s * Mathf.Lerp(from, 1f, fb));
                        P[a, b] = p + new Vector3(s * off * (1f - end), 0f, (u > 0.5f ? 1f : -1f) * off * end);
                    }
                SmoothGrid(mb["sail"], P, p => new Vector3(s, 0f, p.z * 0.1f), 0f);
                Tube(mb["gold"], v => { float f = v * nu; int a = Mathf.Min(nu - 1, (int)f); return Vector3.Lerp(P[a, 0], P[a + 1, 0], f - a); }, v => 0.011f, nu * 2, 8, 1f);
            }
        }

        static void SetCrook(Dictionary<string, MB> mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float drop = 0.13f)
        {
            L0 = a; L1 = b; L2 = c; L3 = d;
            LanternC = d + new Vector3(0f, -drop - LH, 0.02f);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
        }

        static void BowCrook(Dictionary<string, MB> mb)
        {
            SetCrook(mb, new Vector3(0f, 0.36f, 0.82f), new Vector3(0f, 0.9f, 0.84f), new Vector3(0f, 1.2f, 1.02f), new Vector3(0f, 1.16f, 1.28f));
        }

        // ---------------------------------------------------------------- A: the classic fold, broad
        static void Broad(Dictionary<string, MB> mb)
        {
            var prof = Wide(0.68f, 0.5f, 0.36f);
            SoftHull(mb, -1.25f, 1.25f, prof);
            SoftCuff(mb, prof, -1.25f, 1.25f, 0.72f);
            // the peak: a full, rounded tent of paper instead of a flat sail, so it has a shape from behind too
            const int na = 40, nb = 22;
            mb["sail"].map = (p, nn) => new Vector2(p.z / 1.4f + 0.5f, p.y / 1.5f);
            Vector3 apex = new Vector3(0f, 1.38f, -0.02f);
            foreach (float s in new[] { -1f, 1f })
            {
                var P = new Vector3[na + 1, nb + 1];
                for (int a = 0; a <= na; a++)
                    for (int b = 0; b <= nb; b++)
                    {
                        float th = Mathf.PI * a / na, fb = b / (float)nb;
                        float shrink = Mathf.Pow(1f - fb, 0.92f) + 0.1f * Mathf.Sin(Mathf.PI * fb);
                        float side = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.8f);
                        P[a, b] = new Vector3(s * (0.008f + 0.36f * side * shrink * (1f - 0.35f * fb)), Mathf.Lerp(0.2f, apex.y, fb), apex.z - Mathf.Cos(th) * 0.64f * shrink);
                    }
                SmoothGrid(mb["sail"], P, p => new Vector3(s, 0.3f, 0f), 0f);
                if (s > 0f) continue;
                foreach (int a in new[] { 0, na })
                {
                    int c = a;
                    Tube(mb["gold"], v => { float f = v * nb; int b = Mathf.Min(nb - 1, (int)f); return Vector3.Lerp(P[c, b], P[c, b + 1], f - b) - new Vector3(P[c, b].x, 0f, 0f); }, v => 0.013f, nb * 2, 8, 1f);
                }
            }
            Sphere(mb["gold"], apex + new Vector3(0f, 0.015f, 0f), 0.03f, 12, 8);
            BowCrook(mb);
        }

        // ---------------------------------------------------------------- B: a billowing sail across the boat
        static void Billow(Dictionary<string, MB> mb)
        {
            var prof = Wide(0.66f, 0.46f, 0.4f);
            SoftHull(mb, -1.25f, 1.25f, prof);
            Inside(mb, prof, -1.25f, 1.25f, new[] { 0.3f });
            const float mz = 0.22f; const int nx = 30, ny = 22;
            Tube(mb["bamboo"], v => new Vector3(0f, Mathf.Lerp(0.06f, 1.62f, v), mz), v => Mathf.Lerp(0.028f, 0.019f, v), 8, 12, 6f);
            Sphere(mb["gold"], new Vector3(0f, 1.65f, mz), 0.034f, 12, 8);
            Vector3 S(float a, float b)   // a -1..1 across, b 0..1 up
            {
                float half = Mathf.Lerp(0.72f, 0.5f, b);
                float y = Mathf.Lerp(0.7f, 1.52f, b) + 0.05f * a * a * (1f - b) - 0.03f * a * a * b;
                float belly = 0.27f * (1f - a * a * 0.85f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.94f, b))), 0.8f);
                return new Vector3(a * half, y, mz + 0.03f + belly);
            }
            var P = new Vector3[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++) P[i, j] = S(Mathf.Lerp(-1f, 1f, i / (float)nx), j / (float)ny);
            mb["sail"].map = (p, nn) => new Vector2(p.x / 1.4f + 0.5f, p.y / 1.5f);
            Sheet(mb["sail"], mb["sail"], P, p => Vector3.forward);
            foreach (float s in new[] { -1f, 1f }) Tube(mb["gold"], v => S(s, v), v => 0.013f, 24, 8, 1f);
            Tube(mb["bamboo"], v => S(Mathf.Lerp(-1.06f, 1.06f, v), 1f), v => 0.02f, 24, 10, 6f);
            Tube(mb["bamboo"], v => S(Mathf.Lerp(-1.06f, 1.06f, v), 0f), v => 0.02f, 24, 10, 6f);
            foreach (float b in new[] { 0.34f, 0.67f }) Tube(mb["gold"], v => S(Mathf.Lerp(-1f, 1f, v), b), v => 0.011f, 28, 8, 1f);
            foreach (float b in new[] { 0f, 1f }) foreach (float s in new[] { -1.06f, 1.06f }) Sphere(mb["gold"], S(s, b), 0.028f, 10, 7);
            foreach (float s in new[] { -1f, 1f })
                Tube(mb["cord"], v => Vector3.Lerp(S(s, 0f), new Vector3(s * 0.5f, 0.5f, -0.5f), v) - Vector3.up * 0.05f * Mathf.Sin(Mathf.PI * v), v => 0.008f, 10, 6, 1f);
            SetCrook(mb, new Vector3(0f, 0.36f, -0.82f), new Vector3(0f, 0.86f, -0.84f), new Vector3(0f, 1.12f, -0.98f), new Vector3(0f, 1.1f, -1.2f));
        }

        // ---------------------------------------------------------------- C: petals round the rim
        static void PetalBoat(Dictionary<string, MB> mb)
        {
            const float z0 = -1.12f, z1 = 1.12f;
            var prof = Wide(0.56f, 0.44f, 0.24f, 0.5f);
            SoftHull(mb, z0, z1, prof);
            Inside(mb, prof, z0, z1, new[] { 0.27f, 0.73f });
            void Row(float[] at, float half, float high, float wide, float lift)
            {
                foreach (float s in new[] { -1f, 1f })
                    foreach (float uc in at)
                    {
                        const int na = 14, nb = 16;
                        Vector3 rc0 = HullPt(prof, z0, z1, uc - 0.03f, s), rc1 = HullPt(prof, z0, z1, uc + 0.03f, s);
                        Vector3 along = rc1 - rc0; along.y = 0f; along.Normalize();
                        Vector3 outw = new Vector3(s * Mathf.Abs(along.z), 0f, 0f) + new Vector3(0f, 0f, (uc > 0.5f ? 1f : -1f) * Mathf.Abs(along.x));
                        Vector3 At(float a, float bb)
                        {
                            float b = Mathf.Clamp01(bb); float w = half * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(b, 2.1f)), 0.62f);
                            Vector3 r = HullPt(prof, z0, z1, Mathf.Clamp(uc + a * w, 0.02f, 0.98f), s);
                            float cup = a * a * 0.05f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, b * 0.8f));
                            return r + outw * (0.014f + lift * 0.3f + wide * Mathf.Pow(b, 1.25f) - cup) + Vector3.up * (-0.05f + lift + high * b + cup - 0.08f * b * b * b);
                        }
                        var P = new Vector3[na + 1, nb + 1];
                        for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++) P[i, j] = At(Mathf.Lerp(-1f, 1f, i / (float)na), j / (float)nb);
                        Vector3 face = Vector3.up * 0.8f - outw;
                        Sheet(mb["sail"], mb["out"], P, p => face);
                        Tube(mb["gold"], v => v < 0.5f ? At(-1f, Mathf.Sin(v * Mathf.PI)) : At(1f, Mathf.Sin(v * Mathf.PI)), v => 0.0115f, 44, 8, 1f);
                    }
            }
            Row(new[] { 0.16f, 0.33f, 0.5f, 0.67f, 0.84f }, 0.115f, 0.2f, 0.3f, 0f);
            Row(new[] { 0.245f, 0.415f, 0.585f, 0.755f }, 0.095f, 0.27f, 0.13f, 0.03f);
            LR = 0.125f; LH = 0.14f;
            SetCrook(mb, new Vector3(0f, 0.3f, -0.78f), new Vector3(0f, 1.05f, -0.85f), new Vector3(0f, 1.36f, -0.42f), new Vector3(0f, 1.2f, -0.02f), 0.12f);
        }

        // ---------------------------------------------------------------- D: a fan at the stern
        static void FanBoat(Dictionary<string, MB> mb)
        {
            var prof = Wide(0.66f, 0.46f, 0.34f);
            SoftHull(mb, -1.25f, 1.25f, prof);
            Inside(mb, prof, -1.25f, 1.25f, new[] { 0.42f, 0.66f });
            Vector3 o = new Vector3(0f, 0.42f, -0.74f), U = Vector3.right, V = new Vector3(0f, 1f, 0.02f).normalized, N = Vector3.Cross(U, V);
            const int pleats = 18; const float th0 = 14f, th1 = 166f, r0 = 0.1f;
            float R1(float t) => 0.76f + 0.16f * Mathf.Sin(Mathf.PI * t);
            Vector3 Ray(float t, float r) { float th = Mathf.Lerp(th0, th1, t) * Mathf.Deg2Rad; return o + (Mathf.Cos(th) * U + Mathf.Sin(th) * V) * r - N * 0.1f * r * r; }
            const int sub = 6, nr = 12; int nt = pleats * 2 * sub;
            var P = new Vector3[nt + 1, nr + 1];
            float Pleat(float t) => 0.034f * Mathf.Cos(2f * Mathf.PI * pleats * t);     // soft, rounded pleats
            float Edge(float t) => R1(t) * (1f + 0.035f * Mathf.Abs(Mathf.Sin(Mathf.PI * pleats * 0.5f * t)));
            Vector3 At(float t, float f) => Ray(t, Mathf.Lerp(r0, Edge(t), f)) + N * Pleat(t) * f;
            for (int i = 0; i <= nt; i++) for (int j = 0; j <= nr; j++) P[i, j] = At(i / (float)nt, j / (float)nr);
            mb["sail"].map = (p, nn) => new Vector2(p.x / 1.4f + 0.5f, p.y / 1.5f);
            Sheet(mb["sail"], mb["sail"], P, p => N);
            Tube(mb["gold"], v => At(v, 1f), v => 0.0135f, nt, 8, 1f);
            Tube(mb["gold"], v => At(v, 0.8f), v => 0.0105f, nt, 8, 1f);
            for (int k = 0; k <= 6; k++) { float t = k / 6f; Tube(mb["bamboo"], v => At(t, v * 0.98f), v => Mathf.Lerp(0.017f, 0.012f, v), 10, 8, 5f); }
            Sphere(mb["gold"], o, 0.075f, 16, 10);
            BowCrook(mb);
        }

        // ---------------------------------------------------------------- E: a rounded paper canopy
        static void RoundCanopy(Dictionary<string, MB> mb)
        {
            var prof = Wide(0.66f, 0.46f, 0.38f);
            SoftHull(mb, -1.25f, 1.25f, prof);
            SoftCuff(mb, prof, -1.25f, 1.25f, 0.76f);
            Inside(mb, prof, -1.25f, 1.25f, new[] { 0.24f, 0.72f });
            const float za = -0.56f, zb = 0.24f;
            Vector3 Roof(float a, float f)   // a 0..1 over the arch, f 0..1 back to front
            {
                float th = Mathf.PI * a, m = 2f * f - 1f;
                float z = Mathf.Lerp(za, zb, f), flare = 1f + 0.09f * m * m, u = Mathf.InverseLerp(-1.25f, 1.25f, z);
                float half = prof(u).w * 0.9f;
                float c = Mathf.Cos(th), si = Mathf.Sin(th);
                return new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.8f) * half, 0.46f + 0.64f * flare * Mathf.Pow(Mathf.Max(0f, si), 0.8f), z + m * 0.1f * si);
            }
            const int na = 40, nf = 20;
            var P = new Vector3[na + 1, nf + 1];
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nf; j++) P[i, j] = Roof(i / (float)na, j / (float)nf);
            mb["sail"].map = (p, nn) => new Vector2(p.z / 1.4f + 0.5f, Mathf.Atan2(p.y - 0.4f, p.x) / Mathf.PI);
            Sheet(mb["sail"], mb["in"], P, p => new Vector3(p.x, p.y - 0.4f, 0f));
            foreach (float f in new[] { 0f, 1f }) Tube(mb["gold"], v => Roof(v, f), v => 0.016f, 48, 8, 1f);
            foreach (float f in new[] { 0.33f, 0.67f }) Tube(mb["gold"], v => { Vector3 p = Roof(v, f); return p + (p - new Vector3(0f, 0.4f, p.z)).normalized * 0.006f; }, v => 0.012f, 48, 8, 8f);
            Tube(mb["gold"], v => Roof(0.5f, v) + Vector3.up * 0.012f, v => 0.014f, 12, 8, 1f);
            foreach (float f in new[] { 0f, 1f }) Sphere(mb["gold"], Roof(0.5f, f) + Vector3.up * 0.014f, 0.032f, 12, 8);
            BowCrook(mb);
        }
    }
}
