// WayfarerForge (scratch): builds the Wayfarer's Fold v3 and bakes it as Resources/BoatSkins/<id>.prefab.
// A crisp origami paper boat: flat-faceted hull with folded cuffs and gold-foil edges, a folded
// centre sail with a silk ribbon, and a small paper lantern hung from a bamboo crook at the bow.
// Run: -executeMethod StarlitTides.EditorTools.WayfarerForge.Bake   (env WF_VARIANTS=ivory,vermilion,indigo)

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        const string TexSrc = "/private/tmp/claude-501/s/750667844097/scratchpad/tex/out";
        const string Gen = "Assets/_StarlitTides/Generated/BoatSkins/";
        const string PrefabDir = "Assets/_StarlitTides/Resources/BoatSkins/";

        // ---------------------------------------------------------------- mesh builder (flat-shaded facets)
        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public Func<Vector3, Vector3, Vector2> map = (p, nn) => new Vector2(p.z, p.y);

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 hint, float push = 0f)
            {
                Vector3 nn = Vector3.Cross(b - a, c - a);
                if (nn.sqrMagnitude < 1e-12f) return;
                nn.Normalize();
                if (Vector3.Dot(nn, hint) < 0f) { (b, c) = (c, b); nn = -nn; }
                Vector3 o = nn * push;
                int i = v.Count;
                foreach (Vector3 p in new[] { a, b, c }) { v.Add(p + o); n.Add(nn); uv.Add(map(p, nn)); }
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 hint, float push = 0f) { Tri(a, b, c, hint, push); Tri(a, c, d, hint, push); }

            /// <summary>Smooth-shaded vertex (tubes, lantern).</summary>
            public int V(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); return v.Count - 1; }

            public Mesh Mesh(string name)
            {
                // smooth parts: make each triangle face the way its vertex normals say
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    if (Vector3.Dot(fn, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
                }
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        // ---------------------------------------------------------------- the shape (forward +z, keel y 0, waterline 0.17)
        const float ZK = 0.78f, ZG = 0.62f, W = 0.46f, HG = 0.50f, ZT = 1.25f, HT = 0.80f;
        const float Crease = 0.42f, CreaseIn = 0.028f, Thick = 0.007f;
        static readonly Vector3 Axis = new Vector3(0f, 0.45f, 0f);

        static Vector3 K(float e) => new Vector3(0f, 0f, e * ZK);
        static Vector3 G(float s, float e) => new Vector3(s * W, HG, e * ZG);
        static Vector3 T(float e) => new Vector3(0f, HT, e * ZT);
        static Vector3 C(float s, float e) { Vector3 p = Vector3.Lerp(K(e), G(s, e), Crease); p.x -= s * CreaseIn; return p; }
        static Vector3 Hint(params Vector3[] p) { Vector3 c = Vector3.zero; foreach (var q in p) c += q; c /= p.Length; return c - Axis; }

        /// <summary>The hull's facets for one side s (outside facing), as triangles.</summary>
        static IEnumerable<Vector3[]> HullFacets(float s)
        {
            // side panel, two facets either side of the crease
            yield return new[] { K(-1), K(1), C(s, 1) }; yield return new[] { K(-1), C(s, 1), C(s, -1) };
            yield return new[] { C(s, -1), C(s, 1), G(s, 1) }; yield return new[] { C(s, -1), G(s, 1), G(s, -1) };
            // the ends, folded up to the raised points
            foreach (float e in new[] { -1f, 1f })
            {
                yield return new[] { K(e), C(s, e), T(e) };
                yield return new[] { C(s, e), G(s, e), T(e) };
            }
        }

        static void BuildHull(MB outer, MB inner, MB gold)
        {
            outer.map = inner.map = (p, nn) => new Vector2(p.z / 2.6f + 0.5f, p.y / 0.8f);
            foreach (float s in new[] { -1f, 1f })
                foreach (Vector3[] f in HullFacets(s))
                {
                    Vector3 h = Hint(f);
                    outer.Tri(f[0], f[1], f[2], h);
                    inner.Tri(f[0], f[1], f[2], -h, Thick);   // push along -hint side normal = inwards
                }
            // the rim: paper thickness, gold-edged, along the gunwale
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3[] line = { T(-1), G(s, -1), G(s, 1), T(1) };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = line[i], b = line[i + 1];
                    Vector3 inw = new Vector3(-s, 0f, 0f) * (Thick * 1.6f);
                    gold.Quad(a, b, b + inw, a + inw, Vector3.up);
                }
            }
        }

        /// <summary>The folded cuff round the top of the hull (the brim of the paper boat), with gold foil on both edges.</summary>
        static void BuildCuff(MB paper, MB gold)
        {
            const float Out = 0.011f, Frac = 0.70f;
            foreach (float s in new[] { -1f, 1f })
            {
                // lower edge of the cuff: on the upper side facet, and down the stems toward the points
                Vector3 Ub(float e) => Vector3.Lerp(C(s, e), G(s, e), Frac);
                Vector3 Vt(float e) => Vector3.Lerp(K(e), T(e), 0.84f);
                Vector3[] top = { T(-1), G(s, -1), G(s, 1), T(1) };
                Vector3[] low = { Vt(-1), Ub(-1), Ub(1), Vt(1) };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = top[i], b = top[i + 1], c = low[i + 1], d = low[i];
                    Vector3 h = Hint(a, b, c, d);
                    Vector3 nrm = Vector3.Cross(b - a, d - a).normalized; if (Vector3.Dot(nrm, h) < 0) nrm = -nrm;
                    Vector3 o = nrm * Out;
                    // the flap itself, standing a little proud of the hull
                    paper.Quad(a + o, b + o, c + o, d + o, h);
                    gold.Quad(a, b, b + o * 1.1f, a + o * 1.1f, Vector3.up);          // its folded top edge
                    // its lower edge, folded back onto the hull (shows as a fine shadowed lip), gold-foiled
                    gold.Quad(d + o, c + o, c + nrm * 0.002f, d + nrm * 0.002f, new Vector3(0f, -1f, 0f) + nrm * 0.3f);
                    // a fine gold line along the top of the cuff
                    Vector3 ad = (d - a).normalized * 0.012f, bc = (c - b).normalized * 0.012f;
                    gold.Quad(a + o * 1.08f, b + o * 1.08f, b + bc + o * 1.08f, a + ad + o * 1.08f, h);
                    // and a gold foil line just under the cuff, on the hull
                    Vector3 dd = (d - a).normalized * 0.010f, cc = (c - b).normalized * 0.010f;
                    gold.Quad(d + dd * 0.6f + nrm * 0.003f, c + cc * 0.6f + nrm * 0.003f, c + cc * 1.6f + nrm * 0.003f, d + dd * 1.6f + nrm * 0.003f, h);
                }
            }
        }

        static readonly Vector3 Apex = new Vector3(0f, 1.42f, -0.03f);

        static void BuildSail(MB sail, MB gold)
        {
            sail.map = (p, nn) => new Vector2(p.z / 1.4f + 0.5f, p.y / 1.5f);
            const float yb = 0.26f, zb = 0.58f;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 bs = new Vector3(s * 0.014f, yb, -zb), bb = new Vector3(s * 0.014f, yb, zb), m = new Vector3(s * 0.095f, yb, 0f);
                Vector3 h = new Vector3(s, 0f, 0f);
                sail.Tri(Apex, bs, m, h);
                sail.Tri(Apex, m, bb, h);
                // gold foil along the two slanted edges, on the face
                foreach (Vector3 b in new[] { bs, bb })
                {
                    Vector3 toM = (m - b).normalized;
                    Vector3 nrm = Vector3.Cross(b - Apex, m - Apex).normalized; if (Vector3.Dot(nrm, h) < 0) nrm = -nrm;
                    Vector3 o = nrm * 0.0025f;
                    float w = 0.016f;
                    // strip: from apex to b, inset toward the fold line
                    Vector3 a2 = Apex + (m - Apex).normalized * 0.03f;
                    gold.Quad(Apex + o, b + o, b + toM * w + o, a2 + o, nrm);
                }
            }
        }

        static void BuildRibbon(MB silk, MB gold)
        {
            silk.map = (p, nn) => new Vector2(p.x, p.y);
            for (int tail = 0; tail < 2; tail++)
            {
                float side = tail == 0 ? -1f : 1f, len = tail == 0 ? 0.62f : 0.5f;
                const int segs = 18;
                var pts = new List<Vector3>();
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    pts.Add(Apex + new Vector3(side * (0.02f + 0.09f * u) + 0.05f * Mathf.Sin(u * 6.5f + tail * 1.7f) * u,
                                               -0.02f - 0.30f * u * u - 0.03f * Mathf.Sin(u * 9f + tail),
                                               -len * u));
                }
                for (int i = 0; i < segs; i++)
                {
                    float u0 = i / (float)segs, u1 = (i + 1) / (float)segs;
                    float w0 = Mathf.Lerp(0.045f, 0.034f, u0), w1 = Mathf.Lerp(0.045f, 0.034f, u1);
                    Vector3 tw0 = Quaternion.AngleAxis(25f * Mathf.Sin(u0 * 7f + tail), Vector3.forward) * Vector3.up;
                    Vector3 tw1 = Quaternion.AngleAxis(25f * Mathf.Sin(u1 * 7f + tail), Vector3.forward) * Vector3.up;
                    Vector3 a = pts[i] + tw0 * w0 * 0.5f, b = pts[i + 1] + tw1 * w1 * 0.5f, c = pts[i + 1] - tw1 * w1 * 0.5f, d = pts[i] - tw0 * w0 * 0.5f;
                    if (i == segs - 1) { Vector3 mid = (b + c) * 0.5f + (pts[i + 1] - pts[i]).normalized * -0.035f; b = Vector3.Lerp(b, mid, 0f); c = Vector3.Lerp(c, mid, 0f); }
                    Vector3 h = Vector3.Cross(b - a, d - a);
                    silk.Quad(a, b, c, d, h, 0.0015f);
                    silk.Quad(a, b, c, d, -h, 0.0015f);
                }
            }
            // knot and a small gold bead at the peak
            Sphere(gold, Apex + new Vector3(0f, 0.012f, 0f), 0.026f, 10, 7);
            Sphere(silk, Apex + new Vector3(0f, -0.02f, -0.015f), 0.022f, 8, 6);
        }

        static void Sphere(MB mb, Vector3 c, float r, int seg, int rings, float squashY = 1f)
        {
            int start = mb.v.Count;
            for (int j = 0; j <= rings; j++)
            {
                float th = Mathf.PI * j / rings;
                for (int i = 0; i <= seg; i++)
                {
                    float ph = 2f * Mathf.PI * i / seg;
                    Vector3 nn = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    mb.V(c + Vector3.Scale(nn, new Vector3(r, r * squashY, r)), nn, new Vector2(i / (float)seg, 1f - j / (float)rings));
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = start + j * (seg + 1) + i, b = a + seg + 1;
                    mb.t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
        }

        /// <summary>A tube along a curve, radius r(u), smooth-shaded; optional caps.</summary>
        static void Tube(MB mb, Func<float, Vector3> curve, Func<float, float> radius, int segs, int sides, float vScale)
        {
            int start = mb.v.Count;
            Vector3 prevN = Vector3.right;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 p = curve(u);
                Vector3 tan = (curve(Mathf.Min(1f, u + 0.01f)) - curve(Mathf.Max(0f, u - 0.01f))).normalized;
                Vector3 nx = Vector3.Cross(tan, Vector3.Cross(prevN, tan)).normalized; prevN = nx;
                Vector3 ny = Vector3.Cross(tan, nx);
                for (int k = 0; k <= sides; k++)
                {
                    float a = 2f * Mathf.PI * k / sides;
                    Vector3 nn = nx * Mathf.Cos(a) + ny * Mathf.Sin(a);
                    mb.V(p + nn * radius(u), nn, new Vector2(k / (float)sides, u * vScale));
                }
            }
            for (int i = 0; i < segs; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * (sides + 1) + k, b = a + sides + 1;
                    mb.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
        {
            float w = 1f - u;
            return a * w * w * w + b * 3f * w * w * u + c * 3f * w * u * u + d * u * u * u;
        }

        static Vector3 L0 = new Vector3(0f, 0.36f, 0.80f), L1 = new Vector3(0f, 0.86f, 0.86f), L2 = new Vector3(0f, 1.14f, 1.08f), L3 = new Vector3(0f, 1.10f, 1.34f);
        static Vector3 LanternC = new Vector3(0f, 0.86f, 1.37f);
        static float LR = 0.105f, LH = 0.118f;

        static void BuildCrook(MB bamboo, MB lacquer, MB cord)
        {
            Func<float, Vector3> crook = u => Bez(L0, L1, L2, L3, u);
            Tube(bamboo, crook, u => Mathf.Lerp(0.019f, 0.012f, u), 36, 10, 6f);
            // nodes
            foreach (float u in new[] { 0.22f, 0.45f, 0.66f, 0.85f })
            {
                Vector3 p = crook(u);
                Tube(lacquer, w => p + (crook(Mathf.Min(1f, u + 0.01f)) - crook(u - 0.01f)).normalized * (w - 0.5f) * 0.012f, w => Mathf.Lerp(0.019f, 0.012f, u) * 1.22f, 1, 10, 1f);
            }
            // the cord from the hook down to the lantern
            Vector3 top = LanternC + Vector3.up * (LH + 0.022f);
            Tube(cord, u => Vector3.Lerp(L3 + new Vector3(0f, -0.005f, 0.004f), top, u), u => 0.0045f, 4, 6, 1f);
            Tube(cord, u => L3 + new Vector3(0f, 0.012f * Mathf.Sin(u * Mathf.PI * 2f), 0.012f * Mathf.Cos(u * Mathf.PI * 2f)) - new Vector3(0f, 0f, 0.012f), u => 0.006f, 12, 6, 1f);
        }

        static void BuildLantern(MB paperL, MB lacquer, MB gold, MB tassel)
        {
            // a round paper lantern (chōchin), open at top and bottom under lacquer caps
            const int rings = 22, sides = 28;
            int start = paperL.v.Count;
            for (int j = 0; j <= rings; j++)
            {
                float y = Mathf.Lerp(-1f, 1f, j / (float)rings);
                float r = Mathf.Lerp(0.52f, 1f, Mathf.Pow(Mathf.Max(0f, 1f - y * y), 0.55f));
                float dr = -1.1f * y;     // approximate slope for the normal
                for (int i = 0; i <= sides; i++)
                {
                    float a = 2f * Mathf.PI * i / sides;
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 nn = (radial + Vector3.up * (-dr * 0.35f)).normalized;
                    paperL.V(LanternC + radial * (LR * r) + Vector3.up * (LH * y), nn, new Vector2(i / (float)sides, j / (float)rings));
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + j * (sides + 1) + i, b = a + sides + 1;
                    paperL.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            foreach (float e in new[] { -1f, 1f })
            {
                Vector3 c = LanternC + Vector3.up * (LH * e + 0.011f * e);
                Tube(lacquer, u => c + Vector3.up * (u - 0.5f) * 0.024f, u => LR * 0.57f, 1, 20, 1f);
                Disc(lacquer, c + Vector3.up * 0.012f * e, LR * 0.57f, 20, e);
                Tube(gold, u => c - Vector3.up * e * 0.0125f + Vector3.up * (u - 0.5f) * 0.006f, u => LR * 0.595f, 1, 20, 1f);
            }
            // tassel below
            Vector3 tb = LanternC + Vector3.down * (LH + 0.024f);
            Sphere(gold, tb + Vector3.down * 0.012f, 0.014f, 8, 6);
            Tube(tassel, u => tb + Vector3.down * (0.02f + u * 0.1f), u => Mathf.Lerp(0.012f, 0.026f, u * u), 6, 10, 1f);
            Disc(tassel, tb + Vector3.down * 0.12f, 0.026f, 10, -1f);
        }

        static void Disc(MB mb, Vector3 c, float r, int sides, float up)
        {
            int ci = mb.V(c, Vector3.up * up, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                mb.V(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, Vector3.up * up, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                if (up > 0) mb.t.AddRange(new[] { ci, ci + 2 + i, ci + 1 + i }); else mb.t.AddRange(new[] { ci, ci + 1 + i, ci + 2 + i });
            }
        }

        static Mesh SeaMask(string id)
        {
            // the hull's section at y 0.42, a little inside
            const float y = 0.42f, k = 0.96f;
            float tSide = y / HG;
            float zs = Mathf.Lerp(ZK, ZG, tSide), xs = W * tSide - CreaseIn * 0.3f;
            float zt = ZK + (ZT - ZK) * (y / HT);
            var ring = new List<Vector3>
            {
                new Vector3(0, y, zt), new Vector3(xs, y, zs), new Vector3(xs, y, -zs),
                new Vector3(0, y, -zt), new Vector3(-xs, y, -zs), new Vector3(-xs, y, zs),
            };
            var v = new List<Vector3> { new Vector3(0, y, 0) };
            foreach (var p in ring) v.Add(new Vector3(p.x * k, y, p.z * k));
            var t = new List<int>();
            for (int i = 0; i < ring.Count; i++) { t.Add(0); t.Add(1 + i); t.Add(1 + (i + 1) % ring.Count); }
            var m = new Mesh { name = id + " sea mask" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- textures and materials
        static Texture2D Tex(string name)
        {
            string p = Gen + "Textures/wayfarer3_" + name + ".png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static void ImportTextures()
        {
            string dst = Path.Combine(Application.dataPath, "_StarlitTides/Generated/BoatSkins/Textures");
            foreach (string f in Directory.GetFiles(TexSrc, "wayfarer3_*.png")) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            AssetDatabase.Refresh();
            foreach (string f in Directory.GetFiles(TexSrc, "wayfarer3_*.png"))
            {
                string p = Gen + "Textures/" + Path.GetFileName(f);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                bool normal = p.Contains("_normal"), data = p.Contains("_metal");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal && !data;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
        }

        static Material Lit(string name, Color col, string tex, float bump = 0.6f, float smooth = 1f, Color? emit = null, string emitTex = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", col);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", Tex(tex + "_albedo"));
                Texture2D nm = Tex(tex + "_normal");
                if (nm != null) { m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
                Texture2D mt = Tex(tex + "_metal");
                if (mt != null) { m.SetTexture("_MetallicGlossMap", mt); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f); }
                else m.SetFloat("_Smoothness", smooth);
            }
            else m.SetFloat("_Smoothness", smooth);
            if (emit != null)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
                if (emitTex != null) m.SetTexture("_EmissionMap", Tex(emitTex + "_emit"));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            return m;
        }

        static Material Plain(string name, Color col, float metal, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", col); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // ---------------------------------------------------------------- bake
        public static void Bake()
        {
            try
            {
                ImportTextures();
                string vars = Environment.GetEnvironmentVariable("WF_VARIANTS");
                if (string.IsNullOrEmpty(vars)) vars = "ivory";
                foreach (string variant in vars.Split(','))
                    BakeOne(variant, variant == vars.Split(',')[0] && Environment.GetEnvironmentVariable("WF_AS_GAME") == "1" ? "wayfarer" : (Classic ? "wf_classic" : "wf_" + variant));
                AssetDatabase.SaveAssets();
                Debug.Log("[WF] done");
            }
            catch (Exception e) { Debug.LogError("[WF] failed: " + e); }
        }

        static void BakeOne(string variant, string id)
        {
            // effect materials and the billboard quad come from the current baked lantern
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "wayfarer.prefab");
            Material moteA = null, moteB = null, glowMat = null; Mesh quad = null;
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "wf_src.prefab") ?? old;
            foreach (MeshRenderer r in src.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "FX Mote" && r.transform.localScale.x < 0.05f) { if (moteA == null) moteA = r.sharedMaterial; else if (r.sharedMaterial != moteA && moteB == null) moteB = r.sharedMaterial; quad = r.GetComponent<MeshFilter>().sharedMesh; }
                if (r.name == "FX Glow" && r.transform.localScale.x < 0.7f) glowMat = r.sharedMaterial;
            }
            if (moteB == null) moteB = moteA;
            moteA = SaveMat(new Material(moteA) { name = "mote_a" }); moteB = SaveMat(new Material(moteB) { name = "mote_b" }); glowMat = SaveMat(new Material(glowMat) { name = "glow" });
            Mesh quadCopy = UnityEngine.Object.Instantiate(quad); quadCopy.name = "wayfarer quad";

            Color inTint = Color.white;
            var mats = new Dictionary<string, Material>
            {
                ["out"] = Lit("out", Color.white, "out", 0.3f, 1f, new Color(0.13f, 0.125f, 0.1f), null),
                ["in"] = Lit("in_" + variant, inTint, "in_" + variant, 0.3f, 1f, new Color(0.05f, 0.045f, 0.04f), null),
                ["sail"] = Lit("sail", Color.white, "sail", 0.3f, 1f, new Color(0.14f, 0.13f, 0.105f), null),
                ["gold"] = Plain("gold", new Color(1f, 0.76f, 0.38f), 1f, 0.72f),
                ["silk"] = Plain("silk", variant == "indigo" ? new Color(0.78f, 0.62f, 0.3f) : new Color(0.72f, 0.12f, 0.08f), 0f, 0.55f),
                ["bamboo"] = BambooMat(),
                ["lacquer"] = Plain("lacquer", new Color(0.06f, 0.05f, 0.05f), 0f, 0.78f),
                ["cord"] = Plain("cord", new Color(0.42f, 0.1f, 0.06f), 0f, 0.3f),
                ["tassel"] = Classic ? Plain("tassel_ivory", new Color(0.86f, 0.68f, 0.38f), 0.6f, 0.5f) : Plain("tassel", new Color(0.75f, 0.13f, 0.08f), 0f, 0.4f),
                ["lantern"] = Classic ? Lit("lantern_ivory", new Color(1f, 0.96f, 0.88f), "lantern_ivory", 0.4f, 1f, new Color(2.6f, 1.7f, 0.8f), "lantern_ivory")
                                      : Lit("lantern", new Color(1f, 0.95f, 0.85f), "lantern", 0.4f, 1f, new Color(2.6f, 1.6f, 0.65f), "lantern"),
            };
            // the emissive outside: a faint warm self-light keeps the paper reading as ivory under a coloured sky
            mats["out"].SetTexture("_EmissionMap", Tex("out_albedo"));
            mats["sail"].SetTexture("_EmissionMap", Tex("sail_albedo"));
            mats["in"].SetTexture("_EmissionMap", Tex("in_" + variant + "_albedo"));
            foreach (string k in mats.Keys.ToList()) mats[k] = SaveMat(mats[k]);

            var mb = mats.Keys.ToDictionary(k => k, k => new MB());
            BuildHull(mb["out"], mb["in"], mb["gold"]);
            mb["out"].map = (p, nn) => new Vector2(p.z / 2.6f + 0.5f, p.y / 0.8f);
            BuildCuff(mb["out"], mb["gold"]);
            BuildSail(mb["sail"], mb["gold"]);
            if (Classic) Sphere(mb["gold"], Apex + new Vector3(0f, 0.012f, 0f), 0.024f, 10, 7); else BuildRibbon(mb["silk"], mb["gold"]);
            BuildCrook(mb["bamboo"], mb["lacquer"], mb["cord"]);
            var lmb = new Dictionary<string, MB> { ["lantern"] = new MB(), ["lacquer"] = new MB(), ["gold"] = new MB(), ["tassel"] = new MB() };
            BuildLantern(lmb["lantern"], lmb["lacquer"], lmb["gold"], lmb["tassel"]);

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
            // the spirit lantern: everything in "FX Lantern" burns with the light meter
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
            Billboard(lantern, "FX Glow", LanternC, 0.42f, glowMat, quadCopy);
            var rnd = new System.Random(5);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rr = 0.14f + (float)rnd.NextDouble() * 0.24f;
                Vector3 p = LanternC + new Vector3(Mathf.Cos(a) * rr, -0.1f + (float)rnd.NextDouble() * 0.38f, Mathf.Sin(a) * rr * 0.8f - 0.05f);
                Billboard(lantern, "FX Mote", p, 0.018f + (float)rnd.NextDouble() * 0.014f, i % 3 == 0 ? moteB : moteA, quadCopy);
            }
            var mask = SeaMask(id); meshes.Add(mask);
            var mg = new GameObject("Sea Mask Shape"); mg.transform.SetParent(root, false); mg.AddComponent<MeshFilter>().sharedMesh = mask;
            meshes.Add(quadCopy);

            string meshPath = Gen + "Meshes/" + id + ".asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(meshes[0], meshPath);
            foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, meshPath);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabDir + id + ".prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            int verts = meshes.Sum(m => m.vertexCount);
            Debug.Log("[WF] baked " + id + " (" + variant + "), verts " + verts);
        }

        /// <summary>Saves a material as Generated/BoatSkins/Materials/wayfarer3_<name>.mat, updating it in place if it is there.</summary>
        static Material SaveMat(Material m)
        {
            string p = Gen + "Materials/wayfarer3_" + m.name.Replace("wayfarer3_", "") + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (existing == m) return m;
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.globalIlluminationFlags = m.globalIlluminationFlags;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            m.name = "wayfarer3_" + m.name.Replace("wayfarer3_", "");
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static bool Classic => Environment.GetEnvironmentVariable("WF_CLASSIC") == "1";

        static Material BambooMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "bamboo" };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "Textures/bamboo_albedo.png"));
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "Textures/bamboo_normal.png");
            if (nm != null) { m.SetTexture("_BumpMap", nm); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", new Color(0.85f, 0.7f, 0.5f));
            m.SetFloat("_Smoothness", 0.45f);
            return m;
        }

        static void Billboard(Transform parent, string name, Vector3 at, float size, Material mat, Mesh quad)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off;
        }
    }
}
