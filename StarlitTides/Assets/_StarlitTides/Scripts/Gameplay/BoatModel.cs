// BoatModel: the paper boat's model, rebuilt in code at start.
//
// The prefab's boat was a handful of flat panels, sitting so low that waves
// cut straight through the hull. This builds a finer one on the same objects
// (no prefab or scene rebuild), keeping the paper material, the glow from the
// light meter and the blink after a hit:
//
//   Hull     lofted from 28 cross-sections: the sides flare out and bulge a
//            little, the sheer rises toward a crisp folded stem at bow and
//            stern, the bottom has a soft rocker. Folds stay sharp (the keel
//            crease, the stems), the paper between them is smooth with a faint
//            crumple. Two-sided, with the folded-over cuff along the rim.
//   Sail     the classic central fold: two sheets tented along a centre crease.
//   Rigging  a bamboo pole at the stern curving forward over the boat, with a
//            ribbed paper lantern hanging from it (the old candle, now inside
//            the lantern), and a small coral pennant on the sail's tip.
//   Lid      an invisible depth mask across the hull (StarlitTides/DepthMask):
//            the sea isn't drawn inside the boat, even when a wave rises above
//            the floor of the hull.
//
// BoatController also floats the boat on five water samples, sitting the hull
// a third of the way down into the sea, so the bow and stern ride the waves.
// All sizes below are in hull units (the hull object is scaled 1.45).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public static class BoatModel
    {
        const float L = 1.1f;                      // half length
        static readonly Vector3 PoleBase = new Vector3(0f, 0.36f, -0.74f);
        static readonly Vector3 LanternAt = new Vector3(0f, 1.2f, -0.42f);
        static Mesh hullMesh, rigMesh, lanternMesh, lidMesh;

        public static void Upgrade(BoatController boat)
        {
            if (boat == null || boat.visual == null) return;
            Transform hull = boat.visual.Find("Paper Hull");
            MeshFilter hullFilter = hull != null ? hull.GetComponent<MeshFilter>() : null;
            MeshRenderer hullRenderer = hull != null ? hull.GetComponent<MeshRenderer>() : null;
            if (hullFilter == null || hullRenderer == null || hull.Find("Rigging") != null) return;

            if (hullMesh == null) Build();
            hullFilter.sharedMesh = hullMesh;
            Material paper = hullRenderer.sharedMaterial;

            // Rigging: bamboo + lantern caps (submesh 0), the pennant (submesh 1).
            var rig = new GameObject("Rigging");
            rig.transform.SetParent(hull, false);
            rig.AddComponent<MeshFilter>().sharedMesh = rigMesh;
            MeshRenderer rigRenderer = rig.AddComponent<MeshRenderer>();
            rigRenderer.sharedMaterials = new[] { Tinted(paper, new Color(0.42f, 0.29f, 0.16f), false, Color.black),
                                                  Tinted(paper, new Color(0.95f, 0.4f, 0.32f), true, new Color(0.35f, 0.09f, 0.05f)) };
            rigRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // The candle becomes the lantern's glowing paper globe.
            Transform candle = boat.visual.Find("Candle");
            if (candle != null)
            {
                candle.SetParent(hull, false);
                candle.localPosition = LanternAt;
                candle.localRotation = Quaternion.identity;
                candle.localScale = Vector3.one;
                MeshFilter cf = candle.GetComponent<MeshFilter>();
                if (cf != null) cf.sharedMesh = lanternMesh;
            }
            Transform halo = boat.visual.Find("Halo");
            if (halo != null)
            {
                halo.position = hull.TransformPoint(LanternAt);
                halo.localScale = Vector3.one * 1.35f;
            }

            Shader maskShader = Resources.Load<Shader>("StarlitDepthMask");
            if (maskShader != null)
            {
                var lid = new GameObject("Sea Mask");
                lid.transform.SetParent(hull, false);
                lid.AddComponent<MeshFilter>().sharedMesh = lidMesh;
                MeshRenderer lr = lid.AddComponent<MeshRenderer>();
                lr.sharedMaterial = new Material(maskShader) { name = "Boat Sea Mask" };
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.lightProbeUsage = LightProbeUsage.Off;
                lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            // The hull now sits down in the water (BoatController.SitDepth): lift the stern sparkles to the waterline.
            Transform wake = boat.transform.Find("Wake");
            if (wake != null) wake.localPosition = new Vector3(wake.localPosition.x, 0.25f, -1.45f);

            var blink = new List<Renderer>();
            if (boat.blinkRenderers != null) blink.AddRange(boat.blinkRenderers);
            blink.Add(rigRenderer);
            boat.blinkRenderers = blink.ToArray();
        }

        static Material Tinted(Material source, Color color, bool keepTexture, Color emission)
        {
            var m = new Material(source) { name = source.name + " (" + (keepTexture ? "Pennant" : "Bamboo") + ")" };
            m.SetColor("_BaseColor", color);
            if (!keepTexture) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_EmissionColor", emission);
            return m;
        }

        // ------------------------------------------------------------------ hull shape

        static float RimH(float a) { return 0.44f + 0.17f * Mathf.Pow(a, 2.2f); }
        static float RimW(float a) { return 0.41f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(a, 2.4f))); }
        static float KeelW(float a) { return 0.25f * Mathf.Max(0f, 1f - Mathf.Pow(a, 1.5f)); }
        static float KeelY(float a) { return 0.03f + 0.3f * a * a * a; }

        static float Crumple(Vector3 p)
        {
            return (Mathf.PerlinNoise(p.x * 9.1f + p.z * 3.3f + 11f, p.y * 8.7f + p.z * 5.1f + 3f) - 0.5f) * 0.018f;
        }

        // A point on the right side: s along the boat (-1..1), u from the keel corner (0) to the rim (1).
        static Vector3 Side(float s, float u)
        {
            float a = Mathf.Abs(s);
            float belly = 0.05f * Mathf.Sin(Mathf.PI * u) * (1f - a * a);
            float x = Mathf.Lerp(KeelW(a), RimW(a), u) + belly;
            Vector3 p = new Vector3(x, Mathf.Lerp(KeelY(a), RimH(a), u), s * L);
            float inside = Mathf.Sin(Mathf.PI * u) * (1f - a);   // the edges stay put so the folds meet
            p.x += Crumple(p) * inside;
            return p;
        }

        static void Build()
        {
            const int nz = 28, nu = 7, nb = 3;
            var mb = new MeshBuilder(1) { SmoothAngle = 50f };

            var side = new Vector3[nz + 1, nu + 1];
            for (int i = 0; i <= nz; i++)
                for (int j = 0; j <= nu; j++)
                    side[i, j] = Side(Mathf.Lerp(-1f, 1f, i / (float)nz), j / (float)nu);

            foreach (float sx in new[] { 1f, -1f })
            {
                Vector3 M(Vector3 p) { return new Vector3(p.x * sx, p.y, p.z); }
                int outerGroup = sx > 0f ? 1 : 5, innerGroup = sx > 0f ? 3 : 6;
                for (int i = 0; i < nz; i++)
                    for (int j = 0; j < nu; j++)
                    {
                        Vector3 a = M(side[i, j]), b = M(side[i + 1, j]), c = M(side[i + 1, j + 1]), d = M(side[i, j + 1]);
                        Vector3 outward = new Vector3(sx, -0.25f, 0f);
                        mb.SmoothGroup = outerGroup; mb.Quad(0, a, b, c, d, outward);
                        mb.SmoothGroup = innerGroup; mb.Quad(0, a, b, c, d, -outward);
                    }
                // The cuff: the paper folded over the rim, a narrow band leaning out and down.
                mb.SmoothGroup = sx > 0f ? 7 : 8;
                for (int i = 0; i < nz; i++)
                {
                    float a0 = Mathf.Abs(Mathf.Lerp(-1f, 1f, i / (float)nz)), a1 = Mathf.Abs(Mathf.Lerp(-1f, 1f, (i + 1) / (float)nz));
                    float k0 = 1f - Mathf.Pow(a0, 3f), k1 = 1f - Mathf.Pow(a1, 3f);
                    Vector3 r0 = M(side[i, nu]), r1 = M(side[i + 1, nu]);
                    Vector3 l0 = r0 + new Vector3(0.035f * sx * k0, -0.075f * k0, 0f), l1 = r1 + new Vector3(0.035f * sx * k1, -0.075f * k1, 0f);
                    Vector3 o = new Vector3(sx, 0.4f, 0f);
                    mb.Quad(0, r0, r1, l1, l0, o);
                    mb.Quad(0, r0, l0, l1, r1, -o);
                }
            }

            // Bottom: a shallow V between the keel corners.
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nb * 2; j++)
                {
                    Vector3 a = Bottom(i, j, nz, nb), b = Bottom(i + 1, j, nz, nb), c = Bottom(i + 1, j + 1, nz, nb), d = Bottom(i, j + 1, nz, nb);
                    mb.SmoothGroup = 2; mb.Quad(0, a, b, c, d, Vector3.down);
                    mb.SmoothGroup = 4; mb.Quad(0, a, b, c, d, Vector3.up);
                }

            // The sail: two sheets tented along a centre crease, meeting at the top.
            const int su = 8, sv = 8;
            Vector3 apex = new Vector3(0f, 1.22f, 0f);
            foreach (float sx in new[] { 1f, -1f })
                for (int i = 0; i < su; i++)
                    for (int j = 0; j < sv; j++)
                    {
                        Vector3 a = Sail(i, j, su, sv, sx, apex), b = Sail(i + 1, j, su, sv, sx, apex);
                        Vector3 c = Sail(i + 1, j + 1, su, sv, sx, apex), d = Sail(i, j + 1, su, sv, sx, apex);
                        bool front = i >= su / 2;
                        mb.SmoothGroup = 10 + (sx > 0f ? 0 : 2) + (front ? 1 : 0);
                        mb.Quad(0, a, b, c, d, new Vector3(sx, 0.2f, 0f));
                        mb.SmoothGroup = 20 + (sx > 0f ? 0 : 2) + (front ? 1 : 0);
                        mb.Quad(0, a, b, c, d, new Vector3(-sx, 0.2f, 0f));
                    }
            hullMesh = mb.ToMesh("Paper Boat Hull");

            BuildLid(nz);
            BuildRig(apex);
            BuildLantern();
        }

        static Vector3 Bottom(int i, int j, int nz, int nb)
        {
            float s = Mathf.Lerp(-1f, 1f, i / (float)nz), a = Mathf.Abs(s);
            float t = j / (float)(nb * 2) * 2f - 1f;    // -1..1 across
            float w = KeelW(a);
            return new Vector3(t * w, KeelY(a) - 0.025f * (1f - Mathf.Abs(t)) * (1f - a), s * L);
        }

        static Vector3 Sail(int i, int j, int su, int sv, float sx, Vector3 apex)
        {
            float u = i / (float)su, v = j / (float)sv;
            Vector3 b = new Vector3(0.035f * sx, RimH(0f) - 0.02f, Mathf.Lerp(-0.62f, 0.62f, u));
            Vector3 p = Vector3.Lerp(b, apex, v);
            float tent = 0.085f * (1f - Mathf.Abs(2f * u - 1f)) * (1f - v) * Mathf.Sqrt(v + 0.05f);
            p.x += sx * tent;
            return p;
        }

        // The invisible lid, just under the rim.
        static void BuildLid(int nz)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= nz; i++)
            {
                float s = Mathf.Lerp(-1f, 1f, i / (float)nz), a = Mathf.Abs(s);
                float w = Mathf.Max(0f, RimW(a) - 0.01f), y = RimH(a) - 0.05f;
                verts.Add(new Vector3(-w, y, s * L * 0.99f));
                verts.Add(new Vector3(w, y, s * L * 0.99f));
                if (i > 0)
                {
                    int k = i * 2;
                    tris.Add(k - 2); tris.Add(k); tris.Add(k + 1);
                    tris.Add(k - 2); tris.Add(k + 1); tris.Add(k - 1);
                }
            }
            lidMesh = new Mesh { name = "Boat Sea Mask" };
            lidMesh.SetVertices(verts);
            lidMesh.SetTriangles(tris, 0);
            lidMesh.RecalculateNormals();
            lidMesh.RecalculateBounds();
        }

        static void BuildRig(Vector3 apex)
        {
            var mb = new MeshBuilder(2) { SmoothAngle = 70f };
            // Bamboo pole: up from the stern, curving forward over the boat.
            var pole = new List<Vector3>();
            Vector3 tip = new Vector3(0f, 1.46f, -0.4f);
            for (int k = 0; k <= 12; k++)
            {
                float t = k / 12f;
                Vector3 p0 = PoleBase, p1 = new Vector3(0f, 1.4f, -0.86f), p2 = tip;
                Vector3 p = (1f - t) * (1f - t) * p0 + 2f * (1f - t) * t * p1 + t * t * p2;   // quadratic curve
                pole.Add(p);
            }
            mb.SmoothGroup = 1; Tube(mb, 0, pole, 0.022f, 0.016f, 7);
            // Bamboo nodes.
            mb.SmoothGroup = 2;
            for (int k = 3; k < 12; k += 3)
            {
                Vector3 dirAt = (pole[k + 1] - pole[k - 1]).normalized;
                Tube(mb, 0, new List<Vector3> { pole[k] - dirAt * 0.012f, pole[k] + dirAt * 0.012f }, 0.028f, 0.028f, 7);
            }
            // The cord and the lantern's caps and tassel.
            Vector3 top = LanternAt + Vector3.up * 0.13f, bottom = LanternAt + Vector3.down * 0.13f;
            mb.SmoothGroup = 3; Tube(mb, 0, new List<Vector3> { tip, top }, 0.005f, 0.005f, 4);
            mb.SmoothGroup = 4; Tube(mb, 0, new List<Vector3> { top - Vector3.up * 0.025f, top }, 0.05f, 0.03f, 10);
            mb.SmoothGroup = 5; Tube(mb, 0, new List<Vector3> { bottom, bottom + Vector3.up * 0.025f }, 0.03f, 0.05f, 10);
            mb.SmoothGroup = 6; Tube(mb, 0, new List<Vector3> { bottom, bottom + Vector3.down * 0.09f }, 0.012f, 0.003f, 5);
            // Pennant on the sail's tip: a short stick and a swallow-tailed flag streaming back.
            Vector3 stickTop = apex + Vector3.up * 0.22f;
            mb.SmoothGroup = 7; Tube(mb, 0, new List<Vector3> { apex - Vector3.up * 0.02f, stickTop }, 0.008f, 0.006f, 5);
            mb.SmoothGroup = 0;
            Vector3 f0 = stickTop, f1 = stickTop + Vector3.down * 0.1f;
            Vector3 tail1 = stickTop + new Vector3(0.02f, -0.02f, -0.26f), tail2 = stickTop + new Vector3(0.025f, -0.09f, -0.24f);
            Vector3 notch = stickTop + new Vector3(0.015f, -0.055f, -0.17f), mid = stickTop + new Vector3(0.03f, -0.05f, -0.1f);
            Flag(mb, f0, mid, tail1); Flag(mb, f0, f1, mid); Flag(mb, mid, f1, tail2); Flag(mb, mid, notch, tail1); Flag(mb, mid, tail2, notch);
            rigMesh = mb.ToMesh("Paper Boat Rigging");
        }

        static void Flag(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            mb.Triangle(1, a, b, c, n);
            mb.Triangle(1, a, c, b, -n);
        }

        static void BuildLantern()
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 25f };   // crisp creases between the 12 panels
            Vector2[] profile =
            {
                new Vector2(0.045f, -0.11f), new Vector2(0.075f, -0.085f), new Vector2(0.093f, -0.04f), new Vector2(0.097f, 0f),
                new Vector2(0.093f, 0.04f), new Vector2(0.075f, 0.085f), new Vector2(0.045f, 0.11f),
            };
            PropMeshes.Lathe(mb, profile, 12, 0f);
            lanternMesh = mb.ToMesh("Paper Boat Lantern");
        }

        // A tube along a path, its radius going from r0 to r1.
        static void Tube(MeshBuilder mb, int sub, List<Vector3> path, float r0, float r1, int sides)
        {
            Vector3[] prev = null;
            for (int k = 0; k < path.Count; k++)
            {
                Vector3 fwd = (path[Mathf.Min(k + 1, path.Count - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
                Vector3 u = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(fwd, u);
                float r = Mathf.Lerp(r0, r1, k / (float)Mathf.Max(1, path.Count - 1));
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    ring[s] = path[k] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
                }
                if (prev != null)
                    for (int s = 0; s < sides; s++)
                    {
                        int s2 = (s + 1) % sides;
                        Vector3 mid = (path[k] + path[k - 1]) * 0.5f;
                        mb.Quad(sub, prev[s], ring[s], ring[s2], prev[s2], (prev[s] + ring[s2]) * 0.5f - mid);
                    }
                prev = ring;
            }
        }
    }
}
