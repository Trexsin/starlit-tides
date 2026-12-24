// BoatModel.Skins: what each skin adds to the hull (see BoatSkins for the list).
//
//   Wayfarer  the classic tented fold with a moon on it, a gold scroll curling over
//             the bow (a smaller one at the stern), the bamboo pole and paper lantern
//   Sakura    a pleated folding-fan sail between black lacquer guards, paper blossoms
//             on the bow and on the fan's rivet, a plum lantern
//   Indigo    a battened junk sail (cream, a band of seigaiha, an indigo moon), a mast,
//             a breaking-wave curl at the bow, a round teal lantern
//   Phoenix   a folded neck and head with a gold beak and a crest of flame; feather
//             wings for sails and five tail plumes (moving parts); an ember orb
//   Crane     the long origami neck with a red crown, the tail point holding a crystal
//             lantern on a cord; great flat wings with icy trailing edges (moving)
//   Wyrm      a dragon's neck and head (gold horns, glowing eyes), lilac fins along both
//             cuffs, a curled tail with a fin; a gold crescent moon for a sail cradling
//             the pearl, rings turning round the pearl, three motes orbiting (moving);
//             the neck and head and the tail are moving parts too (BoatSkinFx.Wyrm)

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class BoatModel
    {
        static readonly Vector3 PoleLantern = new Vector3(0f, 1.2f, -0.42f);
        static readonly Vector3 WyrmPearl = new Vector3(0f, 1.15f, -0.05f);

        static Vector3 LanternAt(SkinStyle style)
        {
            switch (style)
            {
                case SkinStyle.Phoenix: return new Vector3(0f, 1.0f, -0.3f);
                case SkinStyle.Crane: return new Vector3(0f, 0.88f, -1.2f);
                case SkinStyle.Wyrm: return WyrmPearl;
                default: return PoleLantern;
            }
        }

        static Color HaloColor(SkinStyle style)
        {
            switch (style)
            {
                case SkinStyle.Sakura: return new Color(3.2f, 1.4f, 1.9f);
                case SkinStyle.Indigo: return new Color(1.2f, 2.6f, 3.2f);
                case SkinStyle.Phoenix: return new Color(3.6f, 1.5f, 0.4f);
                case SkinStyle.Crane: return new Color(1.4f, 2.4f, 3.4f);
                case SkinStyle.Wyrm: return new Color(2.0f, 1.4f, 3.2f);
                default: return new Color(3.5f, 2.2f, 0.8f);
            }
        }

        // ------------------------------------------------------------------ static parts (in the hull mesh)

        static void AddStatic(SkinStyle style, MeshBuilder mb)
        {
            switch (style)
            {
                case SkinStyle.Wayfarer:
                    TentSail(mb);
                    mb.SmoothGroup = 30; Ribbon(mb, Trim, Curl(new Vector3(0f, 0.6f, 1.08f), 1f, 1f), t => Mathf.Lerp(0.075f, 0.03f, t), AcrossX);
                    mb.SmoothGroup = 31; Ribbon(mb, Trim, Curl(new Vector3(0f, 0.6f, -1.08f), -1f, 0.7f), t => Mathf.Lerp(0.06f, 0.025f, t), AcrossX);
                    mb.SmoothGroup = 0;
                    PoleRig(mb, PoleLantern, 0.13f);
                    Pennant(mb, new Vector3(0f, 1.22f, 0f));
                    break;

                case SkinStyle.Sakura:
                    FanSail(mb);
                    Blossom(mb, new Vector3(0f, 0.68f, 1.06f), new Vector3(0f, 0.35f, 1f), 0.1f);
                    Blossom(mb, new Vector3(0.05f, 0.47f, 0f), Vector3.right, 0.075f);
                    Blossom(mb, new Vector3(-0.05f, 0.47f, 0f), Vector3.left, 0.075f);
                    PoleRig(mb, PoleLantern, 0.13f);
                    break;

                case SkinStyle.Indigo:
                    JunkSail(mb);
                    mb.SmoothGroup = 32; Ribbon(mb, Body, Curl(new Vector3(0f, 0.57f, 1.05f), -1f, 1.25f), t => Mathf.Lerp(0.1f, 0.03f, t), AcrossX);
                    mb.SmoothGroup = 33; Ribbon(mb, Body, Curl(new Vector3(0f, 0.55f, 0.96f), -1f, 0.75f), t => Mathf.Lerp(0.07f, 0.02f, t), AcrossX);
                    mb.SmoothGroup = 0;
                    PoleRig(mb, PoleLantern, 0.11f);
                    break;

                case SkinStyle.Phoenix: PhoenixHead(mb); break;
                case SkinStyle.Crane: CraneBody(mb); break;
                case SkinStyle.Wyrm: WyrmBody(mb); break;
            }
        }

        /// <summary>The classic central fold: two sheets tented along a crease, meeting at the top.</summary>
        static void TentSail(MeshBuilder mb)
        {
            const int su = 8, sv = 8;
            Vector3 apex = new Vector3(0f, 1.22f, 0f);
            foreach (float sx in new[] { 1f, -1f })
                for (int i = 0; i < su; i++)
                    for (int j = 0; j < sv; j++)
                    {
                        Vector3 a = TentPoint(i, j, su, sv, sx, apex), b = TentPoint(i + 1, j, su, sv, sx, apex);
                        Vector3 c = TentPoint(i + 1, j + 1, su, sv, sx, apex), d = TentPoint(i, j + 1, su, sv, sx, apex);
                        bool front = i >= su / 2;
                        mb.SmoothGroup = 10 + (sx > 0f ? 0 : 2) + (front ? 1 : 0);
                        mb.Quad(Sail, a, b, c, d, new Vector3(sx, 0.2f, 0f));
                        mb.SmoothGroup = 20 + (sx > 0f ? 0 : 2) + (front ? 1 : 0);
                        mb.Quad(Sail, a, b, c, d, new Vector3(-sx, 0.2f, 0f));
                    }
            mb.SmoothGroup = 0;
        }

        static Vector3 TentPoint(int i, int j, int su, int sv, float sx, Vector3 apex)
        {
            float u = i / (float)su, v = j / (float)sv;
            Vector3 b = new Vector3(0.035f * sx, RimH(0f) - 0.02f, Mathf.Lerp(-0.62f, 0.62f, u));
            Vector3 p = Vector3.Lerp(b, apex, v);
            float tent = 0.085f * (1f - Mathf.Abs(2f * u - 1f)) * (1f - v) * Mathf.Sqrt(v + 0.05f);
            p.x += sx * tent;
            return p;
        }

        /// <summary>A swallow-tailed pennant on a short stick at the sail's tip.</summary>
        static void Pennant(MeshBuilder mb, Vector3 apex)
        {
            Vector3 stickTop = apex + Vector3.up * 0.22f;
            mb.SmoothGroup = 7; Tube(mb, Wood, new List<Vector3> { apex - Vector3.up * 0.02f, stickTop }, 0.008f, 0.006f, 5);
            mb.SmoothGroup = 0;
            Vector3 f0 = stickTop, f1 = stickTop + Vector3.down * 0.1f;
            Vector3 tail1 = stickTop + new Vector3(0.02f, -0.02f, -0.26f), tail2 = stickTop + new Vector3(0.025f, -0.09f, -0.24f);
            Vector3 notch = stickTop + new Vector3(0.015f, -0.055f, -0.17f), mid = stickTop + new Vector3(0.03f, -0.05f, -0.1f);
            Tri2(mb, Accent, f0, mid, tail1); Tri2(mb, Accent, f0, f1, mid); Tri2(mb, Accent, mid, f1, tail2);
            Tri2(mb, Accent, mid, notch, tail1); Tri2(mb, Accent, mid, tail2, notch);
        }

        /// <summary>The bamboo pole at the stern curving forward, the cord and the lantern's caps and tassel.</summary>
        static void PoleRig(MeshBuilder mb, Vector3 lanternAt, float lanternHalf)
        {
            Vector3 poleBase = new Vector3(0f, 0.36f, -0.74f), tip = new Vector3(0f, 1.46f, -0.4f);
            var pole = new List<Vector3>();
            for (int k = 0; k <= 12; k++)
            {
                float t = k / 12f;
                Vector3 p1 = new Vector3(0f, 1.4f, -0.86f);
                pole.Add((1f - t) * (1f - t) * poleBase + 2f * (1f - t) * t * p1 + t * t * tip);
            }
            mb.SmoothGroup = 41; Tube(mb, Wood, pole, 0.022f, 0.016f, 7);
            mb.SmoothGroup = 42;
            for (int k = 3; k < 12; k += 3)
            {
                Vector3 dirAt = (pole[k + 1] - pole[k - 1]).normalized;
                Tube(mb, Wood, new List<Vector3> { pole[k] - dirAt * 0.012f, pole[k] + dirAt * 0.012f }, 0.028f, 0.028f, 7);
            }
            Vector3 top = lanternAt + Vector3.up * lanternHalf, bottom = lanternAt + Vector3.down * lanternHalf;
            mb.SmoothGroup = 43; Tube(mb, Wood, new List<Vector3> { tip, top }, 0.005f, 0.005f, 4);
            mb.SmoothGroup = 44; Tube(mb, Wood, new List<Vector3> { top - Vector3.up * 0.025f, top }, 0.05f, 0.03f, 10);
            mb.SmoothGroup = 45; Tube(mb, Wood, new List<Vector3> { bottom, bottom + Vector3.up * 0.025f }, 0.03f, 0.05f, 10);
            mb.SmoothGroup = 46; Tube(mb, Accent, new List<Vector3> { bottom, bottom + Vector3.down * 0.09f }, 0.012f, 0.003f, 5);
            mb.SmoothGroup = 0;
        }

        /// <summary>A folding fan standing over the boat: pleats zigzag out from a rivet, lacquer guards.</summary>
        static void FanSail(MeshBuilder mb)
        {
            Vector3 pivot = new Vector3(0f, 0.47f, 0f);
            const int n = 16;
            const float R = 0.72f, r = 0.12f;
            float a0 = 22f * Mathf.Deg2Rad, a1 = 158f * Mathf.Deg2Rad;
            Vector3 Dir(int k) { float a = Mathf.Lerp(a0, a1, k / (float)n); return new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)); }
            Vector3 X(int k, float f) { return new Vector3((k % 2 == 0 ? 1f : -1f) * 0.04f * f, 0f, 0f); }
            for (int k = 0; k < n; k++)
            {
                Vector3 i0 = pivot + Dir(k) * r, i1 = pivot + Dir(k + 1) * r;
                Vector3 m0 = pivot + Dir(k) * (R * 0.55f) + X(k, 0.5f), m1 = pivot + Dir(k + 1) * (R * 0.55f) + X(k + 1, 0.5f);
                Vector3 o0 = pivot + Dir(k) * R + X(k, 1f), o1 = pivot + Dir(k + 1) * R + X(k + 1, 1f);
                Tri2(mb, Sail, i0, m0, m1); Tri2(mb, Sail, i0, m1, i1);
                Tri2(mb, Sail, m0, o0, o1); Tri2(mb, Sail, m0, o1, m1);
            }
            mb.SmoothGroup = 47;
            Tube(mb, Wood, new List<Vector3> { pivot, pivot + Dir(0) * R * 1.04f }, 0.014f, 0.01f, 5);
            Tube(mb, Wood, new List<Vector3> { pivot, pivot + Dir(n) * R * 1.04f }, 0.014f, 0.01f, 5);
            Tube(mb, Wood, new List<Vector3> { new Vector3(0f, 0.36f, 0f), pivot }, 0.02f, 0.016f, 6);
            mb.SmoothGroup = 0;
        }

        /// <summary>A five-petal paper blossom facing 'normal': notched, cupped petals round a gold heart.</summary>
        static void Blossom(MeshBuilder mb, Vector3 c, Vector3 normal, float R)
        {
            Vector3 nrm = normal.normalized;
            Vector3 u0 = Vector3.Cross(nrm, Vector3.up);
            if (u0.sqrMagnitude < 1e-4f) u0 = Vector3.Cross(nrm, Vector3.right);
            u0.Normalize();
            Vector3 v0 = Vector3.Cross(nrm, u0);
            for (int i = 0; i < 5; i++)
            {
                float a = (i * 72f + 18f) * Mathf.Deg2Rad;
                Vector3 u = u0 * Mathf.Cos(a) + v0 * Mathf.Sin(a);
                Vector3 v = Vector3.Cross(nrm, u);
                Vector3 p1 = c + u * 0.45f * R + v * 0.34f * R + nrm * 0.04f * R;
                Vector3 p2 = c + u * 0.95f * R + v * 0.17f * R + nrm * 0.2f * R;
                Vector3 p3 = c + u * 0.8f * R + nrm * 0.16f * R;
                Vector3 p4 = c + u * 0.95f * R - v * 0.17f * R + nrm * 0.2f * R;
                Vector3 p5 = c + u * 0.45f * R - v * 0.34f * R + nrm * 0.04f * R;
                Tri2(mb, Body, c, p1, p2); Tri2(mb, Body, c, p2, p3); Tri2(mb, Body, c, p3, p4); Tri2(mb, Body, c, p4, p5);
            }
            Sphere(mb, Trim, c + nrm * 0.06f * R, 0.2f * R);
        }

        /// <summary>A battened junk sail beside a mast: cream panels bellying between battens.</summary>
        static void JunkSail(MeshBuilder mb)
        {
            const int nu = 8, nv = 10;
            Vector3 S(float u, float v)
            {
                float zf = 0.4f - 0.05f * v;
                float zb = Mathf.Lerp(-0.36f, -0.18f, v) - 0.06f * Mathf.Sin(Mathf.PI * v);
                float y = 0.52f + v * (0.93f - 0.15f * u);
                float panel = 0.55f + 0.45f * Mathf.Sin(Mathf.PI * Mathf.Repeat(v * 5f, 1f));
                return new Vector3(0.035f + 0.035f * Mathf.Sin(Mathf.PI * u) * panel, y, Mathf.Lerp(zf, zb, u));
            }
            mb.SmoothGroup = 50;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    Vector3 a = S(i / (float)nu, j / (float)nv), b = S((i + 1) / (float)nu, j / (float)nv);
                    Vector3 c = S((i + 1) / (float)nu, (j + 1) / (float)nv), d = S(i / (float)nu, (j + 1) / (float)nv);
                    mb.Quad(Sail, a, b, c, d, Vector3.right);
                    mb.Quad(Sail, a, d, c, b, Vector3.left);
                }
            mb.SmoothGroup = 51;
            for (int k = 0; k <= 5; k++)
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= nu; i++) path.Add(S(i / (float)nu, k / 5f) + new Vector3(0.012f, 0f, 0f));
                Tube(mb, Wood, path, k == 5 || k == 0 ? 0.013f : 0.009f, k == 5 || k == 0 ? 0.011f : 0.008f, 5);
            }
            Tube(mb, Wood, new List<Vector3> { new Vector3(0f, 0.25f, 0.24f), new Vector3(0f, 1.52f, 0.24f) }, 0.02f, 0.014f, 6);
            mb.SmoothGroup = 0;
        }

        static void PhoenixHead(MeshBuilder mb)
        {
            mb.SmoothGroup = 0;
            Tube(mb, Body, Bezier(new Vector3(0f, 0.5f, 0.8f), new Vector3(0f, 0.85f, 0.95f), new Vector3(0f, 1.0f, 1.04f), new Vector3(0f, 1.08f, 1.12f), 10), 0.075f, 0.05f, 4);
            Tube(mb, Body, new List<Vector3> { new Vector3(0f, 1.08f, 1.12f), new Vector3(0f, 1.13f, 1.2f), new Vector3(0f, 1.12f, 1.27f) }, 0.055f, 0.045f, 4);
            Tube(mb, Trim, new List<Vector3> { new Vector3(0f, 1.115f, 1.27f), new Vector3(0f, 1.06f, 1.4f) }, 0.035f, 0.002f, 4);
            Sphere(mb, Glow, new Vector3(0.042f, 1.14f, 1.22f), 0.015f);
            Sphere(mb, Glow, new Vector3(-0.042f, 1.14f, 1.22f), 0.015f);
            // A crest of flame streaming back from the head.
            System.Func<float, float> flame = t => 0.075f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f)) + 0.004f;
            mb.SmoothGroup = 60; Ribbon(mb, Accent, Bezier(new Vector3(0.012f, 1.16f, 1.18f), new Vector3(0.012f, 1.3f, 1.15f), new Vector3(0.012f, 1.42f, 1.02f), new Vector3(0.012f, 1.46f, 0.84f), 12), flame, InYZ, 0.45f);
            mb.SmoothGroup = 61; Ribbon(mb, Accent, Bezier(new Vector3(0f, 1.15f, 1.16f), new Vector3(0f, 1.25f, 1.08f), new Vector3(0f, 1.31f, 0.95f), new Vector3(0f, 1.31f, 0.8f), 12), t => flame(t) * 0.85f, InYZ, 0.45f);
            mb.SmoothGroup = 62; Ribbon(mb, Accent, Bezier(new Vector3(-0.012f, 1.14f, 1.15f), new Vector3(-0.012f, 1.2f, 1.02f), new Vector3(-0.012f, 1.2f, 0.92f), new Vector3(-0.012f, 1.15f, 0.8f), 12), t => flame(t) * 0.7f, InYZ, 0.45f);
            // A gold bib down the front of the neck.
            mb.SmoothGroup = 0;
            Kite(mb, Trim, new Vector3(0f, 1.02f, 1.13f), new Vector3(0f, 0.72f, 0.98f), Vector3.right, 0.06f, 0.35f, new Vector3(0f, 0.01f, 0.03f));
        }

        static void CraneBody(MeshBuilder mb)
        {
            mb.SmoothGroup = 0;
            Tube(mb, Body, Bezier(new Vector3(0f, 0.5f, 0.86f), new Vector3(0f, 0.76f, 0.95f), new Vector3(0f, 1.01f, 1.03f), new Vector3(0f, 1.27f, 1.12f), 6), 0.055f, 0.02f, 4);
            Tube(mb, Body, new List<Vector3> { new Vector3(0f, 1.27f, 1.12f), new Vector3(0f, 1.25f, 1.23f), new Vector3(0f, 1.22f, 1.35f) }, 0.024f, 0.003f, 4);
            Sphere(mb, Accent, new Vector3(0f, 1.288f, 1.14f), 0.022f);
            Tube(mb, Body, Bezier(new Vector3(0f, 0.5f, -0.86f), new Vector3(0f, 0.72f, -1.0f), new Vector3(0f, 0.94f, -1.13f), new Vector3(0f, 1.16f, -1.26f), 6), 0.055f, 0.006f, 4);
            Tube(mb, Wood, new List<Vector3> { new Vector3(0f, 1.14f, -1.245f), new Vector3(0f, 1.02f, -1.2f) }, 0.004f, 0.004f, 4);
        }

        static void WyrmBody(MeshBuilder mb)
        {
            // The neck and head, and the tail, are moving parts (WyrmHeadMesh, WyrmTailMesh).
            mb.SmoothGroup = 0;
            // Fins along both cuffs, smaller toward the stern.
            mb.Accent = 0.7f;
            for (int k = 0; k < 7; k++)
            {
                float s = 0.62f - k * 0.2f;
                float size = Mathf.Lerp(1f, 0.6f, k / 6f);
                foreach (float sx in new[] { 1f, -1f })
                {
                    Vector3 front = RimPoint(s + 0.06f, sx), back = RimPoint(s - 0.06f, sx), mid = RimPoint(s, sx);
                    Vector3 tip = mid + new Vector3(sx * 0.06f, 0.075f, -0.13f) * size;
                    Tri2(mb, Accent, front, tip, back);
                }
            }
            mb.Accent = 0f;
            // The crescent moon sail on a gold stalk; its inner edge glows.
            Crescent(mb, WyrmPearl, 0.55f);
            mb.SmoothGroup = 63; Tube(mb, Trim, new List<Vector3> { new Vector3(0f, 0.42f, -0.05f), new Vector3(0f, 0.62f, -0.05f) }, 0.028f, 0.02f, 6);
        }

        static readonly Vector3 WyrmNeckRoot = new Vector3(0f, 0.48f, 0.78f);
        static Mesh wyrmHeadMesh, wyrmTailMesh;

        // The head and tail meshes keep the hull's coordinates (the print is laid out in object
        // space and shades from the waterline up), so each hangs under a pivot at its root.

        /// <summary>The neck and head: gold horns, glowing eyes, a lilac mane.</summary>
        static Mesh WyrmHeadMesh()
        {
            if (wyrmHeadMesh != null) return wyrmHeadMesh;
            var mb = new MeshBuilder(SubCount) { SmoothAngle = 50f };
            mb.SmoothGroup = 0;
            List<Vector3> neck = Bezier(new Vector3(0f, 0.48f, 0.78f), new Vector3(0f, 0.95f, 0.84f), new Vector3(0f, 1.06f, 1.12f), new Vector3(0f, 0.99f, 1.28f), 12);
            Tube(mb, Body, neck, 0.085f, 0.06f, 5);
            Tube(mb, Body, new List<Vector3> { new Vector3(0f, 0.99f, 1.28f), new Vector3(0f, 0.97f, 1.42f), new Vector3(0f, 0.93f, 1.56f) }, 0.075f, 0.038f, 4);
            Tube(mb, Body, new List<Vector3> { new Vector3(0f, 0.92f, 1.3f), new Vector3(0f, 0.88f, 1.44f), new Vector3(0f, 0.86f, 1.52f) }, 0.045f, 0.018f, 4);
            foreach (float sx in new[] { 1f, -1f })
            {
                Tube(mb, Trim, new List<Vector3> { new Vector3(0.045f * sx, 1.04f, 1.33f), new Vector3(0.05f * sx, 1.035f, 1.46f) }, 0.014f, 0.006f, 4);
                Tube(mb, Trim, Bezier(new Vector3(0.045f * sx, 1.04f, 1.3f), new Vector3(0.07f * sx, 1.12f, 1.22f), new Vector3(0.1f * sx, 1.22f, 1.12f), new Vector3(0.13f * sx, 1.27f, 0.98f), 8), 0.022f, 0.002f, 5);
                Sphere(mb, Glow, new Vector3(0.06f * sx, 1.01f, 1.4f), 0.017f);
            }
            // A lilac mane down the back of the neck.
            mb.Accent = 0.6f;
            for (int k = 2; k <= 10; k += 2)
            {
                Vector3 p = neck[k];
                Vector3 dir = (neck[Mathf.Max(0, k - 1)] - neck[Mathf.Min(neck.Count - 1, k + 1)]).normalized;   // toward the stern
                Vector3 up = Vector3.Cross(Vector3.right, -dir).normalized;
                if (up.y < 0f) up = -up;
                float size = 0.9f + 0.3f * Mathf.Sin(k / 10f * Mathf.PI);
                Vector3 root = p + up * 0.06f;
                Vector3 tip = root + (up * 0.11f + dir * 0.09f) * size;
                Kite(mb, Accent, root, tip, InYZ(tip - root), 0.03f * size, 0.4f, Vector3.right * 0.01f);
            }
            mb.Accent = 0f;
            wyrmHeadMesh = mb.ToMesh("Wyrm Head");
            return wyrmHeadMesh;
        }

        /// <summary>The tail curling up over the stern to a fin.</summary>
        static Mesh WyrmTailMesh()
        {
            if (wyrmTailMesh != null) return wyrmTailMesh;
            List<Vector3> tail = WyrmTail();
            var mb = new MeshBuilder(SubCount) { SmoothAngle = 50f };
            mb.SmoothGroup = 0;
            Tube(mb, Body, tail, 0.055f, 0.012f, 4);
            Vector3 end = tail[tail.Count - 1], dirEnd = (end - tail[tail.Count - 3]).normalized;
            mb.Accent = 1f;
            Kite(mb, Accent, end - dirEnd * 0.03f, end + dirEnd * 0.18f, InYZ(dirEnd), 0.07f, 0.45f, Vector3.right * 0.01f);
            mb.Accent = 0f;
            wyrmTailMesh = mb.ToMesh("Wyrm Tail");
            return wyrmTailMesh;
        }

        static List<Vector3> WyrmTail() { return Curl(new Vector3(0f, 0.56f, -1.02f), -1f, 1.15f, 20, 4.2f); }

        static void Crescent(MeshBuilder mb, Vector3 c, float ro)
        {
            const int n = 36;
            float t0 = 195f * Mathf.Deg2Rad, t1 = 345f * Mathf.Deg2Rad;
            const float half = 0.025f;
            Vector3 P(float a, float r, float x) { return c + new Vector3(x, r * Mathf.Sin(a), r * Mathf.Cos(a)); }
            float W(int k) { float u = k / (float)n; return 0.17f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.8f) + 0.008f; }
            mb.SmoothGroup = 0;
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.Lerp(t0, t1, k / (float)n), a1 = Mathf.Lerp(t0, t1, (k + 1) / (float)n);
                float ri0 = ro - W(k), ri1 = ro - W(k + 1);
                foreach (float x in new[] { half, -half })
                    mb.Quad(Trim, P(a0, ro, x), P(a1, ro, x), P(a1, ri1, x), P(a0, ri0, x), new Vector3(x, 0f, 0f));
                Vector3 rad = new Vector3(0f, Mathf.Sin((a0 + a1) * 0.5f), Mathf.Cos((a0 + a1) * 0.5f));
                mb.Quad(Trim, P(a0, ro, half), P(a1, ro, half), P(a1, ro, -half), P(a0, ro, -half), rad);
                mb.Accent = 1f;
                mb.Quad(Trim, P(a0, ri0, half), P(a1, ri1, half), P(a1, ri1, -half), P(a0, ri0, -half), -rad);
                mb.Accent = 0f;
            }
        }

        // ------------------------------------------------------------------ moving parts

        static void BuildParts(SkinStyle style, Transform root, Material[] mats, BoatSkinFx fx, List<Renderer> parts)
        {
            switch (style)
            {
                case SkinStyle.Phoenix:
                {
                    for (int s = 0; s < 2; s++)
                    {
                        float sx = s == 0 ? 1f : -1f;
                        MeshRenderer w = Part(root, sx > 0 ? "Wing R" : "Wing L", PhoenixWing(sx), mats, new Vector3(0.04f * sx, 0.5f, 0f), parts);
                        fx.AddWing(w.transform, sx, 7f, 1.1f);
                        fx.glowCopies.Add(w);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        MeshRenderer p = Part(root, "Plume " + i, PhoenixPlume(i), mats, new Vector3(0f, 0.56f, -1.0f), parts);
                        p.transform.localRotation = Quaternion.Euler(-6f + Mathf.Abs(i - 2) * 4f, (i - 2) * 16f, 0f);
                        fx.AddSway(p.transform, i * 0.7f);
                        fx.glowCopies.Add(p);
                        if (i == 2) fx.AddRibbon(Anchor(p.transform, "Plume Tip", PlumeTip(i)), new Color(2.6f, 0.9f, 0.25f), 0.16f, 0.9f);
                    }
                    break;
                }
                case SkinStyle.Crane:
                {
                    for (int s = 0; s < 2; s++)
                    {
                        float sx = s == 0 ? 1f : -1f;
                        Vector3 tip;
                        MeshRenderer w = Part(root, sx > 0 ? "Wing R" : "Wing L", CraneWing(sx, out tip), mats, new Vector3(0.03f * sx, 0.56f, 0.02f), parts);
                        fx.AddWing(w.transform, sx, 9f, 0.7f);
                        fx.glowCopies.Add(w);
                        fx.AddRibbon(Anchor(w.transform, "Wing Tip", tip), new Color(1.0f, 1.8f, 2.6f), 0.07f, 0.8f);
                    }
                    break;
                }
                case SkinStyle.Wyrm:
                {
                    float[] radii = { 0.2f, 0.245f, 0.29f };
                    Vector3[] tilt = { new Vector3(70f, 0f, 20f), new Vector3(-30f, 40f, 60f), new Vector3(10f, -50f, -35f) };
                    Vector3[] axis = { Vector3.up, Vector3.right, new Vector3(0.3f, 1f, 0.4f) };
                    float[] speed = { 38f, -26f, 18f };
                    for (int i = 0; i < 3; i++)
                    {
                        MeshRenderer ring = Part(root, "Ring " + i, Ring(radii[i], 0.007f, Vector3.up, Trim, "Wyrm Ring " + i), mats, WyrmPearl, parts);
                        ring.transform.localRotation = Quaternion.Euler(tilt[i]);
                        fx.AddSpin(ring.transform, axis[i], speed[i]);
                    }
                    var mb = new MeshBuilder(SubCount);
                    Sphere(mb, Glow, Vector3.zero, 0.022f);
                    Mesh mote = mb.ToMesh("Wyrm Mote");
                    for (int i = 0; i < 3; i++)
                    {
                        MeshRenderer m = Part(root, "Mote " + i, mote, mats, WyrmPearl, parts);
                        fx.AddOrbit(m.transform, WyrmPearl, 0.36f + 0.03f * i, i * 2.1f, new Vector3(25f * i - 20f, 0f, 30f - 20f * i), 1.1f - 0.2f * i);
                    }
                    List<Vector3> tail = WyrmTail();
                    Vector3 end = tail[tail.Count - 1] - tail[0];
                    Transform headPivot = Anchor(root, "Head Pivot", WyrmNeckRoot);
                    Transform tailPivot = Anchor(root, "Tail Pivot", tail[0]);
                    MeshRenderer head = Part(headPivot, "Head", WyrmHeadMesh(), mats, -WyrmNeckRoot, parts);
                    MeshRenderer tailPart = Part(tailPivot, "Tail", WyrmTailMesh(), mats, -tail[0], parts);
                    fx.glowCopies.Add(head);
                    fx.glowCopies.Add(tailPart);
                    fx.SetWyrmParts(headPivot, tailPivot);
                    fx.AddRibbon(Anchor(tailPivot, "Tail Fin A", end + new Vector3(0.03f, 0.05f, 0f)), new Color(1.4f, 0.5f, 2.6f), 0.14f, 1.3f);
                    fx.AddRibbon(Anchor(tailPivot, "Tail Fin B", end + new Vector3(-0.03f, -0.02f, 0.02f)), new Color(0.3f, 1.8f, 2.2f), 0.1f, 1.1f);
                    fx.AddWhisker(headPivot, new Vector3(0.05f, 0.93f, 1.52f) - WyrmNeckRoot, 1f);
                    fx.AddWhisker(headPivot, new Vector3(-0.05f, 0.93f, 1.52f) - WyrmNeckRoot, -1f);
                    break;
                }
            }
        }

        /// <summary>
        /// A bird's wing raised up and out: a covert panel from the shoulder to the wrist,
        /// secondaries hanging aft from its trailing edge, primaries fanning from the wrist
        /// with flame-gold tips.
        /// </summary>
        static Mesh PhoenixWing(float sx)
        {
            var mb = new MeshBuilder(SubCount) { SmoothGroup = 0 };
            if (sx < 0f) mb.Transform = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            Vector3 outDir = new Vector3(0.55f, 0.83f, 0f).normalized, back = Vector3.back;
            Vector3 n = Vector3.Cross(outDir, back).normalized;
            Vector3 s0 = new Vector3(0f, 0.02f, 0.24f), s1 = new Vector3(0f, 0.02f, -0.26f);
            Vector3 w = outDir * 0.5f + new Vector3(0f, 0f, 0.16f);
            Vector3 wb = w + new Vector3(0f, 0f, -0.24f) + outDir * 0.03f;

            // Primaries: from the wrist, fanning from up-and-out round to aft.
            for (int i = 0; i < 6; i++)
            {
                float u = i / 5f;
                float beta = Mathf.Lerp(-8f, 78f, u) * Mathf.Deg2Rad;
                Vector3 dir = (outDir * Mathf.Cos(beta) + back * Mathf.Sin(beta)).normalized;
                Vector3 root = Vector3.Lerp(w, wb, u) - dir * 0.06f - n * (0.004f * i);
                float len = Mathf.Lerp(0.58f, 0.4f, u);
                Vector3 side = Vector3.Cross(dir, n).normalized;
                mb.Accent = 0f;
                Kite(mb, Body, root, root + dir * len * 0.82f, side, 0.06f, 0.42f, n * 0.016f);
                mb.Accent = 1f;
                Kite(mb, Accent, root + dir * len * 0.6f + n * 0.005f, root + dir * len, side, 0.042f, 0.3f, n * 0.02f);
            }
            mb.Accent = 0f;
            // Secondaries: hanging aft from the trailing edge, shorter toward the body.
            for (int i = 0; i < 5; i++)
            {
                float u = i / 4f;
                Vector3 root = Vector3.Lerp(s1, wb, u) - n * 0.008f;
                Vector3 dir = (back + outDir * (0.15f + 0.3f * u)).normalized;
                float len = Mathf.Lerp(0.3f, 0.4f, u);
                Kite(mb, Body, root, root + dir * len, Vector3.Cross(dir, n).normalized, 0.065f, 0.4f, n * 0.014f);
            }
            // The covert panel over the roots, folded along its middle.
            Vector3 c = Vector3.Lerp((s0 + s1) * 0.5f, (w + wb) * 0.5f, 0.5f) + n * 0.035f;
            Tri2(mb, Sail, s0, w, c); Tri2(mb, Sail, w, wb, c); Tri2(mb, Sail, wb, s1, c); Tri2(mb, Sail, s1, s0, c);
            return mb.ToMesh(sx > 0f ? "Phoenix Wing R" : "Phoenix Wing L");
        }

        static float PlumeLength(int i) { return 0.85f + 0.12f * (2 - Mathf.Abs(i - 2)); }

        static List<Vector3> PlumePath(int i)
        {
            float k = PlumeLength(i);
            return Bezier(Vector3.zero, new Vector3(0f, 0.25f, -0.15f) * k, new Vector3(0f, 0.45f, -0.45f) * k, new Vector3(0f, 0.42f, -0.82f) * k, 16);
        }

        static Vector3 PlumeTip(int i) { List<Vector3> p = PlumePath(i); return p[p.Count - 1]; }

        static Mesh PhoenixPlume(int i)
        {
            var mb = new MeshBuilder(SubCount) { SmoothGroup = 0 };
            List<Vector3> path = PlumePath(i);
            System.Func<float, float> w = t =>
            {
                float eye = 0.085f * Mathf.Exp(-Mathf.Pow((t - 0.78f) / 0.15f, 2f));
                float end = t > 0.93f ? (1f - t) / 0.07f : 1f;
                return (0.022f + eye) * end;
            };
            int split = 9;
            Ribbon(mb, Body, path.GetRange(0, split + 1), t => w(t * split / 16f), Flat);
            mb.Accent = 0.2f;
            Ribbon(mb, Accent, path.GetRange(split, path.Count - split), t => w((split + t * (16 - split)) / 16f), Flat, 0f);
            mb.Accent = 0f;
            return mb.ToMesh("Phoenix Plume " + i);
        }

        /// <summary>
        /// A raised origami wing: a folded covert panel from the shoulder to the wrist, and
        /// six long primaries stepping aft from its edge in ice-blue paper, each edged with
        /// a hair of frost light. The tip is the outermost primary's point.
        /// </summary>
        static Mesh CraneWing(float sx, out Vector3 tip)
        {
            var mb = new MeshBuilder(SubCount) { SmoothGroup = 0 };
            if (sx < 0f) mb.Transform = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            Vector3 outDir = new Vector3(0.8f, 0.6f, 0f).normalized, back = Vector3.back;
            Vector3 n = Vector3.Cross(outDir, back).normalized;
            Vector3 s0 = new Vector3(0f, 0f, 0.42f), s1 = new Vector3(0f, 0f, -0.36f);
            Vector3 w = outDir * 0.62f + new Vector3(0f, 0f, 0.12f);
            Vector3 wb = Vector3.Lerp(s1, w, 0.62f) + new Vector3(0f, 0f, -0.12f);

            // Covert panel, folded along its middle like a paper crane's wing.
            Vector3 c = Vector3.Lerp((s0 + s1) * 0.5f, w, 0.45f) + n * 0.05f;
            Tri2(mb, Body, s0, w, c); Tri2(mb, Body, w, wb, c); Tri2(mb, Body, wb, s1, c); Tri2(mb, Body, s1, s0, c);

            // Primaries: from the wrist (longest, sweeping up and out) round to the body (short, aft).
            Vector3 outer = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                float u = i / 5f;
                float beta = Mathf.Lerp(4f, 70f, u) * Mathf.Deg2Rad;
                Vector3 dir = (outDir * Mathf.Cos(beta) + back * Mathf.Sin(beta)).normalized;
                Vector3 root = Vector3.Lerp(w, wb, Mathf.Pow(u, 0.8f)) - dir * 0.1f - n * (0.006f * i);
                float len = Mathf.Lerp(0.78f, 0.42f, u);
                Vector3 side = Vector3.Cross(dir, n).normalized;
                Vector3 end = root + dir * len;
                Kite(mb, Sail, root, end, side, Mathf.Lerp(0.085f, 0.07f, u), 0.38f, n * 0.022f);
                // Frost along the trailing edge of each feather.
                Vector3 m = Vector3.Lerp(root, end, 0.38f) - side * Mathf.Lerp(0.085f, 0.07f, u);
                Vector3 o = n * 0.003f, inset = side * 0.012f;
                Tri2(mb, Glow, m + o, end + o, end + inset + o);
                Tri2(mb, Glow, m + o, end + inset + o, m + inset * 1.6f + o);
                if (i == 0) outer = end;
            }
            tip = new Vector3(outer.x * sx, outer.y, outer.z);
            return mb.ToMesh(sx > 0f ? "Crane Wing R" : "Crane Wing L");
        }

        // ------------------------------------------------------------------ lanterns

        static readonly Dictionary<SkinStyle, Mesh> lanternMeshes = new Dictionary<SkinStyle, Mesh>();

        static Mesh LanternMesh(SkinStyle style)
        {
            Mesh m;
            if (lanternMeshes.TryGetValue(style, out m) && m != null) return m;
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 25f };
            switch (style)
            {
                case SkinStyle.Indigo:
                    PropMeshes.Lathe(mb, new[] { new Vector2(0.04f, -0.105f), new Vector2(0.075f, -0.085f), new Vector2(0.1f, -0.04f), new Vector2(0.106f, 0f),
                                                 new Vector2(0.1f, 0.04f), new Vector2(0.075f, 0.085f), new Vector2(0.04f, 0.105f) }, 10, 0f);
                    break;
                case SkinStyle.Phoenix:
                    mb.SmoothAngle = 70f; Sphere(mb, 0, Vector3.zero, 0.085f, 2);
                    break;
                case SkinStyle.Wyrm:
                    mb.SmoothAngle = 70f; Sphere(mb, 0, Vector3.zero, 0.095f, 2);
                    break;
                case SkinStyle.Crane:
                    mb.SmoothGroup = 0;
                    PropMeshes.Lathe(mb, new[] { new Vector2(0.001f, -0.14f), new Vector2(0.055f, -0.05f), new Vector2(0.055f, 0.05f), new Vector2(0.001f, 0.12f) }, 6, 0f);
                    break;
                default:
                    PropMeshes.Lathe(mb, new[] { new Vector2(0.045f, -0.11f), new Vector2(0.075f, -0.085f), new Vector2(0.093f, -0.04f), new Vector2(0.097f, 0f),
                                                 new Vector2(0.093f, 0.04f), new Vector2(0.075f, 0.085f), new Vector2(0.045f, 0.11f) }, 12, 0f);
                    break;
            }
            m = mb.ToMesh("Boat Lantern (" + style + ")");
            lanternMeshes[style] = m;
            return m;
        }

        static Material LanternMaterial(SkinStyle style)
        {
            Material m;
            if (lanternMats.TryGetValue(style, out m) && m != null) return m;
            Color paper, glow;
            switch (style)
            {
                case SkinStyle.Sakura: paper = new Color(1f, 0.62f, 0.72f); glow = new Color(2.6f, 0.9f, 1.2f); break;
                case SkinStyle.Indigo: paper = new Color(0.7f, 1f, 1f); glow = new Color(0.8f, 2.2f, 2.6f); break;
                case SkinStyle.Phoenix: paper = new Color(1f, 0.7f, 0.3f); glow = new Color(3.4f, 1.5f, 0.35f); break;
                case SkinStyle.Crane: paper = new Color(0.82f, 0.95f, 1f); glow = new Color(1.0f, 2.0f, 3.0f); break;
                case SkinStyle.Wyrm: paper = new Color(1f, 0.95f, 1f); glow = new Color(2.4f, 2.0f, 3.2f); break;
                default: paper = new Color(1f, 0.9f, 0.7f); glow = new Color(2.6f, 1.6f, 0.6f); break;
            }
            m = Mat("Lantern " + style, paper, paper, 0);
            S(m, "_GlowColor", glow); S(m, "_GlowSolid", 1f); S(m, "_Fibre", 0.6f);
            if (style == SkinStyle.Crane || style == SkinStyle.Wyrm) S(m, "_Iridescence", 1.2f);
            m.SetShaderPassEnabled(StarlitOutlineFeature.PassTag, false);
            lanternMats[style] = m;
            return m;
        }

        // ------------------------------------------------------------------ materials

        static Material Mat(string name, Color top, Color low, float pattern, float scale = 1f)
        {
            if (skinShader == null) skinShader = Resources.Load<Shader>("StarlitBoatSkin");
            var m = new Material(skinShader != null ? skinShader : Shader.Find("Hidden/InternalErrorShader")) { name = "Boat " + name };
            S(m, "_PaperColor", top); S(m, "_PaperLow", low); S(m, "_Pattern", pattern); S(m, "_PatternScale", scale);
            return m;
        }

        static Material S(Material m, string prop, float v) { m.SetFloat(prop, v); return m; }
        static Material S(Material m, string prop, Color c) { m.SetColor(prop, c); return m; }
        static Material S(Material m, string prop, Vector4 v) { m.SetVector(prop, v); return m; }

        static Material Foil(string name, Color c, float sparkle)
        {
            Material m = Mat(name, c, c, 0);
            S(m, "_Foil", 1f); S(m, "_FoilColor", c); S(m, "_Sparkle", sparkle); S(m, "_SparkleColor", c * 2f); S(m, "_Fibre", 0.3f);
            return m;
        }

        static Material Solid(string name, Color c, float fibre = 0.5f)
        {
            Material m = Mat(name, c, c * 0.85f, 0);
            S(m, "_Fibre", fibre);
            return m;
        }

        static Material Lamp(string name, Color glow)
        {
            Material m = Mat(name, Color.white, Color.white, 0);
            S(m, "_GlowColor", glow); S(m, "_GlowSolid", 1f); S(m, "_Fibre", 0f);
            m.SetShaderPassEnabled(StarlitOutlineFeature.PassTag, false);
            return m;
        }

        static Material[] Materials(SkinStyle style)
        {
            Material[] set;
            if (materialSets.TryGetValue(style, out set) && set != null && set[0] != null) return set;
            set = new Material[SubCount];
            Color gold = new Color(1f, 0.78f, 0.4f), silver = new Color(0.85f, 0.9f, 1f);
            switch (style)
            {
                case SkinStyle.Wayfarer:
                {
                    Color ink = new Color(0.16f, 0.22f, 0.48f);
                    set[Paper] = Mat("Wayfarer Paper", new Color(0.97f, 0.93f, 0.85f), new Color(0.86f, 0.8f, 0.7f), 1);
                    S(set[Paper], "_InkColor", ink); S(set[Paper], "_FoilColor", gold); S(set[Paper], "_Sparkle", 0.6f);
                    set[Trim] = Foil("Wayfarer Gold", gold, 1f);
                    set[Sail] = Mat("Wayfarer Sail", new Color(0.98f, 0.95f, 0.88f), new Color(0.92f, 0.88f, 0.8f), 1, 1.2f);
                    S(set[Sail], "_InkColor", ink); S(set[Sail], "_Ink2Color", ink); S(set[Sail], "_FoilColor", gold); S(set[Sail], "_Sparkle", 0.6f);
                    S(set[Sail], "_Sigil", 1f); S(set[Sail], "_SigilAt", new Vector4(0f, 0.68f, 0.12f, 0f));
                    set[Body] = set[Paper];
                    set[Accent] = Solid("Wayfarer Pennant", new Color(0.95f, 0.42f, 0.34f));
                    set[Glow] = Lamp("Wayfarer Glow", new Color(2.6f, 1.6f, 0.6f));
                    set[Wood] = Solid("Wayfarer Bamboo", new Color(0.5f, 0.36f, 0.2f), 0.4f);
                    break;
                }
                case SkinStyle.Sakura:
                {
                    Color white = new Color(1f, 0.97f, 0.98f), pink = new Color(0.93f, 0.45f, 0.6f), rose = new Color(1f, 0.72f, 0.6f);
                    set[Paper] = Mat("Sakura Paper", new Color(0.99f, 0.84f, 0.88f), new Color(0.9f, 0.55f, 0.66f), 3);
                    S(set[Paper], "_InkColor", white); S(set[Paper], "_Ink2Color", pink); S(set[Paper], "_FoilColor", rose); S(set[Paper], "_Sparkle", 0.3f);
                    set[Trim] = Foil("Sakura Rose Gold", rose, 0.8f);
                    set[Sail] = Mat("Sakura Fan", new Color(0.97f, 0.66f, 0.76f), new Color(1f, 0.97f, 0.97f), 3, 1.3f);
                    S(set[Sail], "_GradY", new Vector4(0.6f, 1.2f, 0f, 0f)); S(set[Sail], "_InkColor", white); S(set[Sail], "_Ink2Color", pink); S(set[Sail], "_FoilColor", rose);
                    set[Body] = Mat("Sakura Petal", new Color(1f, 0.97f, 0.98f), new Color(1f, 0.82f, 0.88f), 0);
                    S(set[Body], "_GradY", new Vector4(0.4f, 0.75f, 0f, 0f)); S(set[Body], "_Fibre", 0.5f);
                    set[Accent] = Solid("Sakura Crimson", new Color(0.85f, 0.16f, 0.28f));
                    set[Glow] = Lamp("Sakura Glow", new Color(2.4f, 1.0f, 1.3f));
                    set[Wood] = Solid("Sakura Lacquer", new Color(0.08f, 0.05f, 0.07f), 0.2f);
                    S(set[Wood], "_Foil", 0.35f); S(set[Wood], "_FoilColor", new Color(0.35f, 0.1f, 0.14f));
                    break;
                }
                case SkinStyle.Indigo:
                {
                    Color pale = new Color(0.85f, 0.9f, 0.98f), deep = new Color(0.1f, 0.16f, 0.4f), cream = new Color(0.96f, 0.93f, 0.85f);
                    set[Paper] = Mat("Indigo Paper", new Color(0.16f, 0.26f, 0.56f), new Color(0.08f, 0.12f, 0.32f), 4);
                    S(set[Paper], "_InkColor", pale); S(set[Paper], "_Ink2Color", deep); S(set[Paper], "_FoilColor", silver);
                    S(set[Paper], "_Sparkle", 0.4f); S(set[Paper], "_SparkleColor", silver * 2f); S(set[Paper], "_Translucency", 0.6f);
                    set[Trim] = Foil("Indigo Silver", silver, 1f);
                    set[Sail] = Mat("Indigo Sail", new Color(0.97f, 0.94f, 0.86f), new Color(0.95f, 0.92f, 0.84f), 4);
                    S(set[Sail], "_BandBelow", 0.8f); S(set[Sail], "_InkColor", cream); S(set[Sail], "_Ink2Color", new Color(0.12f, 0.18f, 0.45f));
                    S(set[Sail], "_FoilColor", silver); S(set[Sail], "_Sigil", 1f); S(set[Sail], "_SigilAt", new Vector4(0.1f, 1.12f, 0.12f, 0f));
                    set[Body] = Mat("Indigo Foam", new Color(0.95f, 0.97f, 1f), new Color(0.75f, 0.85f, 0.95f), 0);
                    S(set[Body], "_GradY", new Vector4(0.55f, 0.9f, 0f, 0f)); S(set[Body], "_Iridescence", 0.4f);
                    set[Accent] = Solid("Indigo Streamer", new Color(0.15f, 0.6f, 0.7f));
                    set[Glow] = Lamp("Indigo Glow", new Color(0.6f, 2.0f, 2.4f));
                    set[Wood] = Solid("Indigo Driftwood", new Color(0.36f, 0.33f, 0.32f), 0.4f);
                    break;
                }
                case SkinStyle.Phoenix:
                {
                    Color quill = new Color(0.35f, 0.03f, 0.03f), ember = new Color(2.6f, 0.9f, 0.2f), bright = new Color(1f, 0.82f, 0.35f);
                    set[Paper] = Mat("Phoenix Paper", new Color(1f, 0.5f, 0.14f), new Color(0.62f, 0.07f, 0.06f), 5, 0.8f);
                    S(set[Paper], "_GradY", new Vector4(0.05f, 0.6f, 0f, 0f)); S(set[Paper], "_InkColor", quill); S(set[Paper], "_FoilColor", bright);
                    S(set[Paper], "_GlowColor", ember); S(set[Paper], "_InkGlow", 0.8f); S(set[Paper], "_Sparkle", 0.6f); S(set[Paper], "_SparkleColor", new Color(2.4f, 1.6f, 0.6f));
                    set[Trim] = Foil("Phoenix Gold", bright, 1f);
                    set[Sail] = Mat("Phoenix Coverts", new Color(1f, 0.78f, 0.3f), new Color(1f, 0.45f, 0.12f), 5, 0.6f);
                    S(set[Sail], "_GradY", new Vector4(0f, 0.8f, 0f, 0f)); S(set[Sail], "_InkColor", quill); S(set[Sail], "_FoilColor", bright);
                    S(set[Sail], "_GlowColor", ember); S(set[Sail], "_InkGlow", 0.6f);
                    set[Body] = Mat("Phoenix Feathers", new Color(1f, 0.42f, 0.1f), new Color(0.7f, 0.08f, 0.06f), 5, 0.7f);
                    S(set[Body], "_GradY", new Vector4(0.3f, 1.1f, 0f, 0f)); S(set[Body], "_InkColor", quill); S(set[Body], "_FoilColor", bright);
                    S(set[Body], "_GlowColor", ember); S(set[Body], "_InkGlow", 1f); S(set[Body], "_Sparkle", 0.5f); S(set[Body], "_SparkleColor", new Color(2.4f, 1.6f, 0.6f));
                    set[Accent] = Mat("Phoenix Flame", new Color(1f, 0.85f, 0.35f), new Color(1f, 0.5f, 0.1f), 0);
                    S(set[Accent], "_EdgeGlow", 1.6f); S(set[Accent], "_EdgeColor", new Color(3f, 1.2f, 0.25f)); S(set[Accent], "_Flicker", 1f); S(set[Accent], "_Fibre", 0.4f);
                    set[Glow] = Lamp("Phoenix Eyes", new Color(3f, 2.4f, 1.2f));
                    set[Wood] = Solid("Phoenix Dark", new Color(0.3f, 0.05f, 0.04f));
                    break;
                }
                case SkinStyle.Crane:
                {
                    Color ice = new Color(0.55f, 0.72f, 0.92f), snow = new Color(0.98f, 0.99f, 1f), frost = new Color(0.85f, 0.93f, 1f), glint = new Color(1.6f, 2f, 2.6f);
                    set[Paper] = Mat("Crane Paper", new Color(0.95f, 0.97f, 1f), new Color(0.6f, 0.76f, 0.95f), 6);
                    S(set[Paper], "_GradY", new Vector4(0.05f, 0.55f, 0f, 0f)); S(set[Paper], "_InkColor", ice); S(set[Paper], "_Ink2Color", snow); S(set[Paper], "_FoilColor", frost);
                    S(set[Paper], "_Iridescence", 0.9f); S(set[Paper], "_Sparkle", 1.4f); S(set[Paper], "_SparkleColor", glint);
                    set[Trim] = Foil("Crane Ice Silver", frost, 1.2f);
                    set[Body] = Mat("Crane Wing", new Color(0.97f, 0.98f, 1f), new Color(0.78f, 0.86f, 0.98f), 6, 1.2f);
                    S(set[Body], "_GradY", new Vector4(0f, 0.9f, 0f, 0f)); S(set[Body], "_InkColor", ice); S(set[Body], "_Ink2Color", snow); S(set[Body], "_FoilColor", frost);
                    S(set[Body], "_Iridescence", 1f); S(set[Body], "_Sparkle", 1.2f); S(set[Body], "_SparkleColor", glint);
                    set[Sail] = Mat("Crane Feathers", new Color(0.86f, 0.94f, 1f), new Color(0.42f, 0.62f, 0.95f), 6, 1.6f);
                    S(set[Sail], "_GradY", new Vector4(0.3f, 1.6f, 0f, 0f)); S(set[Sail], "_InkColor", ice); S(set[Sail], "_Ink2Color", snow); S(set[Sail], "_FoilColor", frost);
                    S(set[Sail], "_Iridescence", 1.6f); S(set[Sail], "_Sparkle", 1.8f); S(set[Sail], "_SparkleColor", glint);
                    S(set[Sail], "_GlowColor", new Color(0.08f, 0.16f, 0.3f)); S(set[Sail], "_GlowSolid", 1f);
                    set[Accent] = Solid("Crane Crown", new Color(0.9f, 0.12f, 0.16f));
                    S(set[Accent], "_GlowColor", new Color(0.5f, 0.04f, 0.05f)); S(set[Accent], "_GlowSolid", 1f);
                    set[Glow] = Lamp("Crane Ice", new Color(0.8f, 1.5f, 2.2f));
                    set[Wood] = Solid("Crane Cord", new Color(0.7f, 0.75f, 0.8f), 0.2f);
                    break;
                }
                case SkinStyle.Wyrm:
                {
                    Color nebA = new Color(0.9f, 0.25f, 0.75f), nebB = new Color(0.15f, 0.7f, 0.95f), nebC = new Color(0.6f, 0.4f, 1.3f), star = new Color(1.8f, 1.6f, 2.4f);
                    set[Paper] = Mat("Wyrm Night", new Color(0.1f, 0.07f, 0.25f), new Color(0.03f, 0.03f, 0.1f), 7);
                    S(set[Paper], "_GradY", new Vector4(0.05f, 0.6f, 0f, 0f)); S(set[Paper], "_Nebula", 1f);
                    S(set[Paper], "_NebulaA", nebA); S(set[Paper], "_NebulaB", nebB); S(set[Paper], "_NebulaC", nebC);
                    S(set[Paper], "_FoilColor", gold); S(set[Paper], "_Sparkle", 1f); S(set[Paper], "_SparkleColor", star); S(set[Paper], "_Fibre", 0.4f); S(set[Paper], "_Translucency", 0.4f);
                    S(set[Paper], "_OutlineColor", new Color(0.12f, 0.06f, 0.2f));
                    set[Trim] = Foil("Wyrm Gold", gold, 1.2f);
                    S(set[Trim], "_EdgeGlow", 1.2f); S(set[Trim], "_EdgeColor", new Color(2.2f, 1.6f, 0.7f));
                    set[Sail] = set[Trim];
                    set[Body] = Mat("Wyrm Body", new Color(0.12f, 0.08f, 0.28f), new Color(0.04f, 0.03f, 0.12f), 7, 0.8f);
                    S(set[Body], "_GradY", new Vector4(0.4f, 1.3f, 0f, 0f)); S(set[Body], "_Nebula", 1.1f);
                    S(set[Body], "_NebulaA", nebA); S(set[Body], "_NebulaB", nebB); S(set[Body], "_NebulaC", nebC);
                    S(set[Body], "_FoilColor", gold); S(set[Body], "_Sparkle", 1f); S(set[Body], "_SparkleColor", star); S(set[Body], "_Fibre", 0.4f); S(set[Body], "_Translucency", 0.4f);
                    S(set[Body], "_OutlineColor", new Color(0.12f, 0.06f, 0.2f));
                    set[Accent] = Mat("Wyrm Fin", new Color(0.42f, 0.9f, 1f), new Color(0.38f, 0.2f, 0.85f), 0);
                    S(set[Accent], "_GradY", new Vector4(0.6f, 1.15f, 0f, 0f)); S(set[Accent], "_GlowColor", new Color(0.12f, 0.1f, 0.35f)); S(set[Accent], "_GlowSolid", 1f); S(set[Accent], "_EdgeGlow", 1.4f); S(set[Accent], "_EdgeColor", new Color(1.4f, 0.8f, 2.6f)); S(set[Accent], "_Iridescence", 0.8f);
                    set[Glow] = Lamp("Wyrm Eyes", new Color(0.8f, 2.6f, 3.0f));
                    set[Wood] = Foil("Wyrm Gold Wood", gold, 0.6f);
                    break;
                }
            }
            for (int i = 0; i < SubCount; i++) if (set[i] == null) set[i] = set[Paper];
            materialSets[style] = set;
            return set;
        }
    }
}
