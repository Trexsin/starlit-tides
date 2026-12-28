// SakuraForge (scratch): new designs for the Sakura Drift. Each has a shape of its own; what they share is the
// painted cherry blossom (small cupped flowers lit as one soft cloud), not a hull.
//   tree     an old cherry tree growing from a broad cherry-wood boat
//   sail     one great petal for a sail, on a bough for a mast
//   petal    the boat is a single fallen petal, glowing stamens at its bow
//   house    a flower-viewing boat: bark-shingled roof, short dyed curtains, lanterns under the eaves
//   parasol  a round woven boat under a tilted paper parasol
// Run: SK=tree,sail,... -executeMethod StarlitTides.EditorTools.WayfarerForge.BakeSakura
using System; using System.Collections.Generic; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        public static void BakeSakura() { AssetDatabase.Refresh(); foreach (string n in (Environment.GetEnvironmentVariable("SK") ?? "tree").Split(',')) SakuraOne(n); AssetDatabase.SaveAssets(); }

        static Material SkMat(string name, string tex, Color tint, float smooth, float glow, float bump = 0f, bool cut = false, bool two = false, float metal = 0f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            Texture2D x = tex == null ? null : Tex3(tex, false, false); if (x != null) { m.SetTexture("_BaseMap", x); m.SetTexture("_MainTex", x); }
            if (bump > 0f) { m.SetTexture("_BumpMap", Tex3(tex + "_n", true, true)); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", (tex == null ? tint : Color.white) * glow); if (x != null) m.SetTexture("_EmissionMap", x); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
            if (cut)
            {
                string p = Gen + "Textures/" + tex + ".png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p); if (!ti.mipMapsPreserveCoverage) { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.45f; ti.SaveAndReimport(); }
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.SetFloat("_AlphaToMask", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450;
            }
            if (cut || two) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
            return Save3(m, "sk_" + name);
        }

        sealed class Sk
        {
            public Dictionary<string, MB> mb; public int air; public Func<Sk, Vector3> airAt; public System.Random rnd = new System.Random(7); public List<(string, Func<float, float, Vector3>, int, int, Func<float, float, Vector2>)> cloth = new List<(string, Func<float, float, Vector3>, int, int, Func<float, float, Vector2>)>();
            public List<Vector4> lamps = new List<Vector4>(), clouds = new List<Vector4>(); public List<(Vector3 at, Color c, float power, float range)> lights = new List<(Vector3, Color, float, float)>();
            public float R(float a, float b) => Mathf.Lerp(a, b, (float)rnd.NextDouble());
        }

        /// <summary>One flower (or bud spray, petal, leaf: tile 0-7 of the blossom sheet), cupped a little; soft is the normal its light is worked out with.</summary>
        static void Bloom(MB mb, Vector3 at, Vector3 n, float roll, float size, int tile, Vector3 soft, float cup = 0.22f)
        {
            n.Normalize(); Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a); Vector3 x = a * Mathf.Cos(roll) + b * Mathf.Sin(roll), y = Vector3.Cross(n, x);
            Vector2 uv0 = new Vector2(tile % 4 * 0.25f, tile / 4 * 0.5f); int c = mb.V(at, soft, uv0 + new Vector2(0.125f, 0.25f)); int first = mb.v.Count;
            for (int i = 0; i < 8; i++) { float qx = i == 0 || i == 1 || i == 7 ? 1f : i == 2 || i == 6 ? 0f : -1f, qy = i >= 1 && i <= 3 ? 1f : i == 0 || i == 4 ? 0f : -1f; mb.V(at + (x * qx + y * qy) * size + n * (size * cup * (Mathf.Abs(qx) + Mathf.Abs(qy)) * 0.7f), soft, uv0 + new Vector2(0.125f + 0.123f * qx, 0.25f + 0.246f * qy)); }
            for (int i = 0; i < 8; i++) mb.t.AddRange(new[] { c, first + i, first + (i + 1) % 8 });
        }

        /// <summary>A cloud of blossom round a dark-pink heart: pale flowers on top, deeper ones beneath.</summary>
        static void Cloud(Sk k, Vector3 c, Vector3 r, float density = 1f, float size = 0.062f)
        {
            if (r.x > 0.24f) for (int q = 0; q < 6; q++) { float an = q * 1.047f + k.R(-0.3f, 0.3f), f = k.R(0.34f, 0.50f); Cloud(k, c + new Vector3(Mathf.Cos(an) * r.x * 0.80f, r.y * k.R(-0.35f, 0.40f), Mathf.Sin(an) * r.z * 0.80f), new Vector3(Mathf.Min(0.23f, r.x * f), r.y * f * 1.05f, r.z * f), 0.9f, size); }
            k.clouds.Add(new Vector4(c.x, c.y, c.z, r.x)); float s0 = k.R(0f, 9f);
            float Lump(Vector3 d) => 1f + 0.16f * Mathf.Sin(d.x * 5.1f + s0) * Mathf.Cos(d.z * 4.7f + s0 * 1.7f) + 0.10f * Mathf.Sin(d.y * 6f + d.x * 7f + s0 * 0.6f);
            MB core = k.mb["core"]; int s = core.v.Count; const int A = 20, B = 12;
            for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float th = Mathf.PI * j / B, ph = 2f * Mathf.PI * i / A; Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)); core.V(c + Vector3.Scale(d, r) * (0.88f * Lump(d)), d, new Vector2(i / (float)A, 1f - j / (float)B)); }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int q = s + j * (A + 1) + i, w = q + A + 1; core.t.AddRange(new[] { q, q + 1, w, q + 1, w + 1, w }); }
            int count = Mathf.RoundToInt(density * 330f * (r.x * r.z + r.x * r.y + r.y * r.z) / 0.30f * Mathf.Pow(0.062f / size, 2f) * 0.95f);
            for (int i = 0; i < count; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / count, ph = i * 2.39996f; Vector3 d = new Vector3(Mathf.Sqrt(1f - y * y) * Mathf.Cos(ph), y, Mathf.Sqrt(1f - y * y) * Mathf.Sin(ph));
                Vector3 outw = new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, rn = new Vector3(k.R(-1, 1), k.R(-1, 1), k.R(-1, 1)); float hi = d.y + k.R(-0.45f, 0.45f); int tile = hi > 0.25f ? (k.R(0, 1) < 0.12f ? 6 : 0) : hi > -0.35f ? 1 : 2; if (k.R(0, 1) < 0.010f) tile = 7;
                Bloom(k.mb["bloom"], c + Vector3.Scale(d, r) * (Lump(d) * k.R(0.90f, 1.10f)), outw + rn * 0.42f, k.R(0, 6.28f), size * k.R(0.78f, 1.22f), tile, (outw + Vector3.up * 0.35f + rn * 0.16f).normalized);
            }
        }
        /// <summary>A short spray hanging from a branch.</summary>
        static void Spray(Sk k, Vector3 a, float len, float size = 0.05f)
        {
            Vector3 lean = new Vector3(k.R(-0.12f, 0.12f), 0f, k.R(-0.12f, 0.12f)); Vector3 P(float u) => a + Vector3.down * (len * u) + lean * (u * u * len * 2f); Tube(k.mb["bark"], P, u => 0.005f, 5, 5, 1f); int n = Mathf.Max(3, Mathf.RoundToInt(len / 0.042f));
            for (int i = 0; i < n; i++) { float u = (i + 0.6f) / n; Vector3 d = new Vector3(k.R(-1, 1), k.R(-0.5f, 0.3f), k.R(-1, 1)).normalized; Bloom(k.mb["bloom"], P(u) + d * size * 0.5f, d, k.R(0, 6), size * Mathf.Lerp(1.05f, 0.62f, u), u > 0.86f ? 3 : u > 0.5f ? 2 : 1, (d + Vector3.up * 0.5f).normalized); }
        }
        static void Bough(Sk k, float r0, float r1, params Vector3[] p) { float s = k.R(0, 9); Tube(k.mb["bark"], u => Spline(p, u), u => Mathf.Lerp(r0, r1, Mathf.Pow(u, 0.8f)) * (1f + 0.10f * Mathf.Sin(u * 21f + s) + 0.06f * Mathf.Sin(u * 47f + s)), 44, 11, 2.2f); }
        /// <summary>Petals lying where they fell, on a surface.</summary>
        static void Fallen(Sk k, Func<float, float, Vector3> f, int count, float size = 0.034f)
        {
            for (int i = 0; i < count; i++) { float a = k.R(0.05f, 0.95f), b = k.R(0.05f, 0.95f); Vector3 p = f(a, b), n = Vector3.Cross(f(a, b + 0.01f) - p, f(a + 0.01f, b) - p).normalized; if (n.y < 0) n = -n; Bloom(k.mb["bloom"], p + n * 0.022f, n + new Vector3(k.R(-.2f, .2f), 0, k.R(-.2f, .2f)), k.R(0, 6), size * k.R(0.8f, 1.3f), k.R(0, 1) < 0.2f ? 0 : k.R(0, 1) < 0.5f ? 4 : 5, n, 0.12f); }
        }

        /// <summary>A smooth hull. Its section goes from the keel (t 0) to the rim (|t| 1); ex, ey shape its belly.</summary>
        static Func<float, float, Vector3> SkHull(Sk k, string outside, string inside, string rim, float rimR, float z0, float z1, Func<float, Sec> prof, float ex, float ey, Func<float, float> rake = null)
        {
            Vector3 H(float u, float t) { Sec q = prof(u); float a = Mathf.Abs(t); float h = Mathf.Pow(a, ey), z = Mathf.Lerp(z0, z1, u); return new Vector3(q.w * Mathf.Sign(t) * Mathf.Pow(a, ex), q.k + (q.g - q.k) * h, z + (rake == null ? 0f : rake(u) * h)); }
            foreach (float s in new[] { -1f, 1f }) { Vector3 F(float a, float b) => H(Even(a), s * b); if (s < 0) Surf(k.mb[outside], k.mb[inside], F, 60, 14, (a, b) => new Vector2(a, b), 0.03f); else Surf(k.mb[inside], k.mb[outside], F, 60, 14, (a, b) => new Vector2(a, b), 0.03f); }
            foreach (float s in new[] { -1f, 1f }) Tube(k.mb[rim], u => H(Even(u), s) + Vector3.up * 0.004f, u => rimR, 90, 9, 14f);
            var mv = new List<Vector3>(); var mt = new List<int>(); for (int i = 0; i <= 26; i++) { float u = Mathf.Lerp(0.05f, 0.95f, i / 26f); Vector3 L = H(u, -0.86f), R = H(u, 0.86f); L.x *= 0.97f; R.x *= 0.97f; int b = mv.Count; mv.Add(L); mv.Add(R); if (i > 0) mt.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 }); }
            s_mask = new Mesh { name = "sea mask" }; s_mask.SetVertices(mv); s_mask.SetTriangles(mt, 0); s_mask.RecalculateNormals(); s_mask.RecalculateBounds(); return H;
        }
        /// <summary>A flat deck inside a hull at height y, from u0 to u1.</summary>
        static Func<float, float, Vector3> SkDeck(Sk k, string mat, Func<float, Sec> prof, float z0, float z1, float ex, float ey, float y, float u0, float u1)
        {
            Vector3 D(float a, float b) { float u = Mathf.Lerp(u0, u1, a); Sec q = prof(u); float t = Mathf.Pow(Mathf.Clamp01((y - q.k) / (q.g - q.k)), 1f / ey); return new Vector3(q.w * Mathf.Pow(t, ex) * 0.985f * (2f * b - 1f), y, Mathf.Lerp(z0, z1, u)); }
            Surf(k.mb[mat], k.mb[mat], D, 30, 8, (a, b) => new Vector2(a, b), 0.02f); return D;
        }
        static void Lamp(Sk k, Vector3 from, float drop, float size) { Vector3 c = from + Vector3.down * (drop + 0.142f * size); Tube(k.mb["cord"], u => Vector3.Lerp(from, c + Vector3.up * 0.12f * size, u), u => 0.007f, 3, 6, 1f); k.lamps.Add(new Vector4(c.x, c.y, c.z, size)); }

        // ================================================================ the designs
        static void SkTree(Sk k)
        {
            Func<float, Sec> prof = u => { float e = Mathf.Abs(2f * u - 1f), s = u < 0.5f ? 0.72f : 1f; return new Sec(0.68f * Mathf.Pow(Mathf.Max(0f, 1f - e * e), u < 0.5f ? 0.40f : 0.55f), 0.47f + 0.30f * s * Mathf.Pow(e, 2.6f), 0.02f + 0.26f * Mathf.Pow(e, 3.4f)); };
            SkHull(k, "cedar", "pale", "rim", 0.030f, -1.14f, 1.10f, prof, 0.62f, 1.9f, u => u > 0.5f ? 0.26f * Mathf.Pow(2f * u - 1f, 2f) : -0.12f * Mathf.Pow(1f - 2f * u, 2f)); var deck = SkDeck(k, "pale", prof, -1.14f, 1.10f, 0.62f, 1.9f, 0.30f, 0.10f, 0.92f); Fallen(k, deck, 150);
            // an old trunk, broad at the foot, leaning over the deck
            Bough(k, 0.150f, 0.062f, new Vector3(0.05f, 0.22f, -0.80f), new Vector3(-0.10f, 0.55f, -0.92f), new Vector3(0.02f, 0.86f, -0.72f), new Vector3(0.12f, 1.10f, -0.42f), new Vector3(0.02f, 1.34f, -0.14f));
            foreach (float a in new[] { 0.4f, 1.7f, 2.9f, 4.1f, 5.3f }) { Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Bough(k, 0.055f, 0.016f, new Vector3(0.05f, 0.42f, -0.82f) + o * 0.05f, new Vector3(0.05f, 0.33f, -0.80f) + o * 0.13f, new Vector3(0.05f, 0.302f, -0.80f) + o * 0.27f); }
            Bough(k, 0.066f, 0.024f, new Vector3(-0.04f, 0.72f, -0.86f), new Vector3(-0.30f, 0.96f, -0.92f), new Vector3(-0.62f, 1.06f, -0.70f)); Bough(k, 0.060f, 0.022f, new Vector3(0.10f, 1.02f, -0.50f), new Vector3(0.38f, 1.14f, -0.56f), new Vector3(0.66f, 1.22f, -0.40f)); Bough(k, 0.056f, 0.016f, new Vector3(0.04f, 1.28f, -0.22f), new Vector3(-0.08f, 1.34f, 0.22f), new Vector3(0.02f, 1.24f, 0.62f), new Vector3(0.04f, 1.12f, 0.86f));
            Cloud(k, new Vector3(0.02f, 1.50f, -0.34f), new Vector3(0.50f, 0.27f, 0.46f)); Cloud(k, new Vector3(-0.60f, 1.17f, -0.66f), new Vector3(0.36f, 0.19f, 0.36f)); Cloud(k, new Vector3(0.62f, 1.31f, -0.36f), new Vector3(0.36f, 0.18f, 0.36f)); Cloud(k, new Vector3(-0.10f, 1.38f, 0.30f), new Vector3(0.36f, 0.17f, 0.32f)); Cloud(k, new Vector3(0.05f, 1.18f, 0.76f), new Vector3(0.20f, 0.10f, 0.18f));
            for (int i = 0; i < 16; i++) { float a = i * 0.393f; Spray(k, new Vector3(0.02f + 0.66f * Mathf.Cos(a), 1.16f + 0.08f * Mathf.Sin(a * 3f), -0.34f + 0.60f * Mathf.Sin(a)), k.R(0.10f, 0.24f)); }
            Lamp(k, new Vector3(0.04f, 1.12f, 0.86f), 0.16f, 1f);
        }

        static Vector3 PetalAt(float th, float b, float len, float wide) { float t = Mathf.Abs(th) / wide, r = len * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(Mathf.Min(1f, t) * Mathf.PI * 0.5f)), 0.36f) * (1f - 0.15f * Mathf.Exp(-Mathf.Pow(th / 6.5f, 2f))); return new Vector3(Mathf.Sin(th * Mathf.Deg2Rad), Mathf.Cos(th * Mathf.Deg2Rad), 0f) * (r * b); }

        static void SkSail(Sk k)
        {
            Func<float, Sec> prof = u => { float e = Mathf.Abs(2f * u - 1f); return new Sec(0.68f * Mathf.Pow(Mathf.Max(0f, 1f - e * e), 0.54f), 0.44f + 0.40f * Mathf.Pow(e, 2.3f), 0.02f + 0.34f * Mathf.Pow(e, 3f)); };
            SkHull(k, "shell", "rose", "plum", 0.022f, -1.25f, 1.25f, prof, 0.72f, 1.8f, u => 0.20f * (u - 0.5f) * 2f * Mathf.Pow(Mathf.Abs(2f * u - 1f), 2f)); var deck = SkDeck(k, "pale", prof, -1.25f, 1.25f, 0.72f, 1.8f, 0.24f, 0.13f, 0.87f); Fallen(k, deck, 60);
            // the bough that carries the petal: up behind it, then over and back to hold the lantern
            Bough(k, 0.060f, 0.040f, new Vector3(0f, 0.20f, 0.20f), new Vector3(0.03f, 0.70f, 0.12f), new Vector3(-0.02f, 1.20f, 0.02f), new Vector3(0f, 1.62f, -0.10f)); Bough(k, 0.040f, 0.012f, new Vector3(0f, 1.58f, -0.09f), new Vector3(0.02f, 1.80f, -0.30f), new Vector3(0.02f, 1.74f, -0.62f), new Vector3(0f, 1.52f, -0.84f));
            Bough(k, 0.026f, 0.010f, new Vector3(0f, 1.40f, -0.04f), new Vector3(0.22f, 1.60f, -0.14f), new Vector3(0.44f, 1.66f, -0.22f)); Bough(k, 0.024f, 0.010f, new Vector3(0f, 1.50f, -0.06f), new Vector3(-0.20f, 1.70f, -0.20f), new Vector3(-0.38f, 1.70f, -0.32f));
            Vector3 S(float a, float b) { Vector3 p = PetalAt(Mathf.Lerp(-58f, 58f, a), b, 1.62f, 58f); float r = p.magnitude / 1.62f; return new Vector3(p.x * 1.02f, 0.42f + p.y * 0.98f, 0.24f + 0.62f * Mathf.Sin(r * Mathf.PI * 0.72f) * 0.62f - 0.42f * p.x * p.x - 0.10f * r * r); }
            Surf(k.mb["petal"], k.mb["petal"], S, 64, 26, (a, b) => new Vector2(a, b), 0.016f); Tube(k.mb["petaledge"], u => S(u, 1f), u => 0.011f, 120, 7, 1f);
            Cloud(k, new Vector3(0.40f, 1.70f, -0.26f), new Vector3(0.17f, 0.09f, 0.13f), 1f, 0.05f); Cloud(k, new Vector3(-0.38f, 1.72f, -0.34f), new Vector3(0.13f, 0.09f, 0.13f), 1f, 0.05f); Cloud(k, new Vector3(0.02f, 1.83f, -0.38f), new Vector3(0.23f, 0.11f, 0.25f), 1f, 0.05f);
            for (int i = 0; i < 6; i++) Spray(k, new Vector3(k.R(-0.4f, 0.4f), 1.66f, k.R(-0.5f, -0.2f)), k.R(0.10f, 0.2f), 0.045f); Lamp(k, new Vector3(0f, 1.52f, -0.84f), 0.14f, 1.05f);
        }

        static void SkPetal(Sk k)
        {
            const float L = 2.62f, W = 41f;
            Vector3 P(float a, float b) { Vector3 p = PetalAt(Mathf.Lerp(-W, W, a), b, L, W); float s = p.y / L, x = Mathf.Abs(p.x), lip = Mathf.Pow(b, 2.7f) * Mathf.SmoothStep(0.25f, 1f, s * 2.2f); float y = 0.03f + (0.58f + 0.42f * Mathf.Pow(Mathf.Max(0f, s), 5f)) * lip + 0.56f * Mathf.Pow(Mathf.Max(0f, 1f - s * 1.55f), 2.2f) + 0.10f * x * x; float curl = Mathf.Clamp01((b - 0.88f) / 0.12f); return new Vector3(p.x * 0.98f * (1f - 0.10f * lip + 0.06f * curl), y + 0.02f * Mathf.Sin(a * 23f) * lip, 1.30f - p.y - 0.05f * curl * s); }
            Surf(k.mb["petalhull"], k.mb["petalhull"], P, 72, 40, (a, b) => new Vector2(a, b), 0.034f); Tube(k.mb["petaledge"], u => P(u, 1f), u => 0.021f, 150, 9, 1f);
            var mv = new List<Vector3>(); var mt = new List<int>(); for (int i = 0; i <= 30; i++) { float a = Mathf.Lerp(0.02f, 0.98f, i / 30f); mv.Add(P(a, 0.93f) * 1f); } mv.Add(new Vector3(0f, 0.36f, 0.1f)); for (int i = 0; i < 30; i++) mt.AddRange(new[] { 31, i, i + 1 }); mt.AddRange(new[] { 31, 30, 0 }); s_mask = new Mesh { name = "sea mask" }; s_mask.SetVertices(mv); s_mask.SetTriangles(mt, 0); s_mask.RecalculateNormals(); s_mask.RecalculateBounds();
            // the stalk it fell with rises from the bow and curls back, a lantern hung from it
            Vector3 b0 = P(0.5f, 0.02f); Tube(k.mb["sepal"], u => Vector3.Lerp(b0 + new Vector3(0, -0.13f, -0.06f), b0 + new Vector3(0, 0.05f, 0.05f), u), u => 0.105f * Mathf.Sin(Mathf.Lerp(0.5f, 2.5f, u)), 14, 14, 1f);
            for (int i = 0; i < 5; i++) { float a = (i * 72f - 90f) * Mathf.Deg2Rad; Vector3 o = new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)); Tube(k.mb["sepal"], u => b0 + new Vector3(0, 0.01f, 0.02f) + o * (0.09f + 0.20f * u) + Vector3.up * (0.05f * Mathf.Sin(u * 3f) - 0.05f * u), u => 0.040f * (1f - u * 0.92f), 10, 8, 1f); }
            Vector3 tip = b0 + new Vector3(0f, 0.62f, -0.20f); Tube(k.mb["sepal"], u => Bez(b0 + Vector3.up * 0.03f, b0 + new Vector3(0f, 0.40f, 0.34f), b0 + new Vector3(0f, 0.80f, 0.20f), tip, u), u => Mathf.Lerp(0.040f, 0.017f, u), 30, 9, 1f); Lamp(k, tip, 0.05f, 1.1f);
            // stamens fan up over the deck, a warm light on each
            for (int i = 0; i < 9; i++)
            {
                float a = (i - 4f) / 4f, len = 0.92f + 0.20f * Mathf.Cos(i * 2.6f); Vector3 o = new Vector3(0.05f * a, 0.34f, 0.70f), e = new Vector3(0.52f * a, 0.62f + 0.42f * len * (1f - 0.35f * a * a), 0.66f - 0.88f * len); Vector3 m = (o + e) * 0.5f + new Vector3(0f, -0.10f, -0.08f);
                Tube(k.mb["stamen"], u => Bez(o, Vector3.Lerp(o, m, 0.8f), Vector3.Lerp(m, e, 0.5f), e, u), u => Mathf.Lerp(0.016f, 0.009f, u), 22, 7, 1f); Sphere(k.mb["anther"], e, 0.040f, 12, 9, 0.8f);
            }
            k.lights.Add((new Vector3(0f, 1.15f, -0.25f), new Color(1f, 0.66f, 0.36f), 2.2f, 4f)); Fallen(k, (a, b) => P(Mathf.Lerp(0.2f, 0.8f, a), Mathf.Lerp(0.35f, 0.8f, b)), 26, 0.04f);
        }

        static void SkHouse(Sk k)
        {
            Func<float, Sec> prof = u => { float e = Mathf.Abs(2f * u - 1f); return new Sec(0.60f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(e, 3f)), 0.62f) + 0.10f * (1f - e * e) * 0.3f, 0.42f + 0.24f * Mathf.Pow(e, 3f), 0.02f + 0.34f * Mathf.Pow(e, 3.6f)); };
            SkHull(k, "cedar", "pale", "rim", 0.026f, -1.24f, 1.20f, prof, 0.55f, 2.1f, u => (u > 0.5f ? 0.34f : -0.18f) * Mathf.Pow(2f * u - 1f, 2f)); var deck = SkDeck(k, "pale", prof, -1.24f, 1.20f, 0.55f, 2.1f, 0.32f, 0.07f, 0.93f); Fallen(k, deck, 90);
            const float z0 = -0.72f, z1 = 0.62f; float Y(float x) => 1.22f + 0.15f * (1f - Mathf.Pow(Mathf.Abs(x), 1.5f));
            Vector3 Roof(float a, float b) { float x = 2f * a - 1f, e = Mathf.Abs(2f * b - 1f); return new Vector3(x * 0.80f, 1.10f + 0.34f * Mathf.Pow(1f - Mathf.Abs(x), 1.25f) + 0.05f * Mathf.Pow(Mathf.Abs(x), 5f) + 0.10f * Mathf.Pow(e, 3f) * (0.35f + 0.65f * Mathf.Abs(x)), Mathf.Lerp(z0 - 0.16f, z1 + 0.16f, b) * (1f + 0.05f * Mathf.Pow(Mathf.Abs(x), 3f))); }
            foreach (int s in new[] { 0, 1 }) { Vector3 F(float a, float b) => Roof(0.5f + (s == 0 ? -0.5f : 0.5f) * a, b); if (s == 0) Surf(k.mb["shingle"], k.mb["cedar"], F, 20, 34, (a, b) => new Vector2(b, 1f - a), 0.05f); else Surf(k.mb["cedar"], k.mb["shingle"], F, 20, 34, (a, b) => new Vector2(b, 1f - a), 0.05f); }
            for (int e = 0; e < 2; e++) { int E = e; Tube(k.mb["rim"], u => Roof(E, u), u => 0.030f, 40, 8, 6f); foreach (int s in new[] { 0, 1 }) Tube(k.mb["rim"], u => Roof(0.5f + (s - 0.5f) * u, E), u => 0.030f, 24, 8, 4f); }
            Tube(k.mb["rim"], u => { float q = 2f * u - 1f; return new Vector3(0f, 1.475f + 0.11f * Mathf.Pow(Mathf.Abs(q), 3f) + 0.14f * Mathf.Pow(Mathf.Abs(q), 12f), Mathf.Lerp(z0 - 0.24f, z1 + 0.24f, u)); }, u => 0.044f, 50, 11, 6f);
            foreach (float x in new[] { -0.47f, 0.47f }) foreach (float z in new[] { z0, (z0 + z1) * 0.5f, z1 }) Tube(k.mb["rim"], u => new Vector3(x, Mathf.Lerp(0.34f, 1.24f, u), z), u => 0.026f, 3, 9, 3f);
            foreach (float x in new[] { -0.47f, 0.47f }) { Tube(k.mb["rim"], u => new Vector3(x, 1.13f, Mathf.Lerp(z0, z1, u)), u => 0.018f, 3, 8, 3f); float X = x; for (int q = 0; q < 2; q++) { float a0 = z0 + (z1 - z0) * (0.5f * q + 0.025f), a1 = a0 + (z1 - z0) * 0.45f; int Q = q; k.cloth.Add(("silk", (a, b) => new Vector3(X + Mathf.Sign(X) * (0.012f + 0.035f * b + 0.012f * Mathf.Sin(a * 19f) * (0.3f + b)), 1.12f - 0.30f * b, Mathf.Lerp(a0, a1, a)), 34, 14, (a, b) => new Vector2(a * 0.24f + 0.3f * Q + (X > 0 ? 0.1f : 0.5f), b))); } }
            foreach (float z in new[] { z0, z1 }) Tube(k.mb["rim"], u => new Vector3(Mathf.Lerp(-0.47f, 0.47f, u), 1.13f, z), u => 0.018f, 3, 8, 3f);
            // a bough laid over the roof
            Bough(k, 0.05f, 0.016f, new Vector3(0.10f, 0.34f, -1.02f), new Vector3(0.52f, 0.78f, -1.14f), new Vector3(0.50f, 1.36f, -0.92f), new Vector3(0.16f, 1.60f, -0.40f), new Vector3(-0.14f, 1.60f, 0.10f)); Cloud(k, new Vector3(0.44f, 1.50f, -0.72f), new Vector3(0.32f, 0.17f, 0.32f)); Cloud(k, new Vector3(0.06f, 1.64f, -0.26f), new Vector3(0.27f, 0.13f, 0.30f)); Cloud(k, new Vector3(-0.20f, 1.60f, 0.16f), new Vector3(0.17f, 0.09f, 0.19f)); Cloud(k, new Vector3(0.70f, 1.20f, -1.0f), new Vector3(0.18f, 0.12f, 0.18f));
            for (int i = 0; i < 7; i++) Spray(k, new Vector3(0.80f, 1.14f, -0.98f + 0.13f * i), k.R(0.10f, 0.22f));
            foreach (float x in new[] { -0.44f, 0.44f }) Lamp(k, new Vector3(x, 1.18f, z1 + 0.13f), 0.04f, 0.85f); foreach (float x in new[] { -0.44f, 0.44f }) Lamp(k, new Vector3(x, 1.18f, z0 - 0.13f), 0.04f, 0.85f);
        }

        static void SkParasol(Sk k)
        {
            Func<float, Sec> prof = u => { float e = Mathf.Abs(2f * u - 1f); return new Sec(0.88f * Mathf.Pow(Mathf.Max(0f, 1f - e * e), 0.5f), 0.50f + 0.10f * e * e, 0.02f + 0.30f * Mathf.Pow(e, 2.6f)); };
            var H = SkHull(k, "basket", "basket", "rope", 0.030f, -1.02f, 1.02f, prof, 0.55f, 2.2f); var deck = SkDeck(k, "pale", prof, -1.02f, 1.02f, 0.55f, 2.2f, 0.24f, 0.06f, 0.94f); Fallen(k, deck, 90);
            foreach (float s in new[] { -1f, 1f }) for (int w = 0; w < 2; w++) { float ph = w * Mathf.PI; Tube(k.mb["rope"], u => { Vector3 c = H(Even(u), s); Vector3 o = new Vector3(c.x, 0f, c.z).normalized; float an = u * 150f + ph; return c + (o * Mathf.Cos(an) + Vector3.up * Mathf.Sin(an)) * 0.030f; }, u => 0.026f, 330, 6, 20f); }
            Vector3 ax = new Vector3(0.20f, 1f, -0.24f).normalized, C = new Vector3(-0.02f, 1.56f, 0.12f), X = Vector3.Cross(ax, Vector3.forward).normalized, Z = Vector3.Cross(X, ax); const float Rr = 0.90f; const int N = 32;
            Vector3 Um(float a, float b) { float an = a * 2f * Mathf.PI, pl = Mathf.Abs(Mathf.Sin(a * N * Mathf.PI)); float r = Rr * b * (1f - 0.030f * pl * b * b); return C + (X * Mathf.Cos(an) + Z * Mathf.Sin(an)) * r - ax * (0.40f * Mathf.Pow(b, 1.45f) + 0.020f * pl * b); }
            Surf(k.mb["paper"], k.mb["paperin"], Um, N * 6, 16, (a, b) => new Vector2(a, b), 0.010f); Tube(k.mb["plum"], u => Um(u, 1f), u => 0.010f, N * 6, 6, 1f);
            Vector3 foot = C - ax * 1.36f; Tube(k.mb["bamboo"], u => Vector3.Lerp(foot, C + ax * 0.02f, u), u => 0.028f + (Mathf.Repeat(u * 7f, 1f) < 0.08f ? 0.006f : 0f), 70, 10, 4f); Sphere(k.mb["plum"], C + ax * 0.035f, 0.055f, 14, 10, 1.1f); Tube(k.mb["plum"], u => C - ax * (0.42f + 0.06f * u), u => 0.050f, 3, 12, 1f);
            for (int i = 0; i < N; i += 2) { float a = i / (float)N, an = a * 2f * Mathf.PI; Vector3 hub = C - ax * 0.44f + (X * Mathf.Cos(an) + Z * Mathf.Sin(an)) * 0.05f; Tube(k.mb["bamboo"], u => Vector3.Lerp(hub, Um(a, 0.56f) - ax * 0.015f, u), u => 0.007f, 3, 5, 1f); }
            foreach (Vector3 c in new[] { foot + new Vector3(0, 0.10f, 0f) }) Tube(k.mb["rope"], u => c + ax * (u * 0.10f), u => 0.052f, 6, 12, 3f);
            // cut boughs lying in the bow
            Bough(k, 0.030f, 0.010f, new Vector3(0.36f, 0.30f, 0.30f), new Vector3(0.18f, 0.48f, 0.72f), new Vector3(-0.02f, 0.72f, 1.06f)); Bough(k, 0.026f, 0.010f, new Vector3(0.30f, 0.30f, 0.34f), new Vector3(0.36f, 0.56f, 0.76f), new Vector3(0.34f, 0.76f, 1.02f)); Cloud(k, new Vector3(-0.02f, 0.72f, 0.98f), new Vector3(0.19f, 0.13f, 0.18f)); Cloud(k, new Vector3(0.33f, 0.74f, 0.92f), new Vector3(0.20f, 0.13f, 0.18f)); Cloud(k, new Vector3(0.18f, 0.58f, 0.74f), new Vector3(0.18f, 0.11f, 0.16f));
            Lamp(k, C - ax * 0.44f + new Vector3(0f, 0f, 0.13f), 0.05f, 1.05f); k.lights.Add((C - ax * 0.50f, new Color(1f, 0.72f, 0.5f), 2f, 3f));
        }

        static void SakuraOne(string name)
        {
            bool final = name == "final"; if (final) name = "bower_w"; string id = final ? "sakura" : "sakura_" + name; s_mask = null;   // final: the one in the game
            Color W = Color.white, wood = new Color(0.34f, 0.18f, 0.18f);
            var mats = new Dictionary<string, Material>
            {
                ["bloom"] = SkMat("bloom", "sk_blossom", new Color(0.93f, 0.91f, 0.92f), 0.10f, 0.15f, 0f, true), ["core"] = SkMat("core", "sk_rose", new Color(0.94f, 0.60f, 0.71f), 0.05f, 0.12f), ["bark"] = SkMat("bark", "sk_bark", new Color(1f, 0.92f, 0.90f), 0.22f, 0.16f, 0.9f),
                ["cedar"] = SkMat("cedar", "sk_cedar", W, 0.42f, 0.16f, 0.8f), ["pale"] = SkMat("pale", "sk_pale", new Color(0.86f, 0.80f, 0.78f), 0.30f, 0.05f, 0.6f), ["rim"] = SkMat("rim", "sk_cedar", new Color(0.62f, 0.52f, 0.52f), 0.45f, 0.04f), ["plum"] = SkMat("plum", null, new Color(0.40f, 0.07f, 0.17f), 0.66f, 0.10f),
                ["petal"] = SkMat("petal", "sk_petal", W, 0.34f, 0.12f, 0.5f), ["petalhull"] = SkMat("petalhull", "sk_petal2", new Color(0.92f, 0.90f, 0.92f), 0.46f, 0.05f, 0.6f), ["petaledge"] = SkMat("petaledge", null, new Color(1f, 0.90f, 0.93f), 0.3f, 0.20f), ["sepal"] = SkMat("sepal", null, new Color(0.42f, 0.13f, 0.17f), 0.34f, 0.08f), ["stamen"] = SkMat("stamen", null, new Color(1f, 0.84f, 0.80f), 0.3f, 0.12f), ["anther"] = SkMat("anther", null, new Color(1f, 0.66f, 0.22f), 0.3f, 1.0f),
                ["shell"] = SkMat("shell", "sk_shell", W, 0.62f, 0.14f), ["rose"] = SkMat("rose", "sk_rose", W, 0.4f, 0.12f), ["shingle"] = SkMat("shingle", "sk_shingle", W, 0.22f, 0.20f, 1f), ["basket"] = SkMat("basket", "sk_basket", new Color(0.86f, 0.90f, 1f), 0.28f, 0.10f, 1f), ["rope"] = SkMat("rope", null, new Color(0.72f, 0.50f, 0.34f), 0.2f, 0.08f), ["bamboo"] = SkMat("bamboo", null, new Color(0.80f, 0.66f, 0.42f), 0.5f, 0.10f),
                ["paper"] = SkMat("paper", "sk_parasol", new Color(0.94f, 0.92f, 0.94f), 0.38f, 0.09f, 0.6f), ["paperin"] = SkMat("paperin", "sk_parasol", new Color(1f, 0.90f, 0.88f), 0.2f, 0.42f, 0.4f), ["cord"] = SkMat("cord", null, new Color(0.40f, 0.10f, 0.16f), 0.2f, 0.05f),
            };
            string pal = name.Contains('_') ? name.Split('_')[1] : null; if (pal != null) Sk2Mats(mats, pal);
            var k = new Sk { mb = mats.Keys.ToDictionary(q => q, q => new MB()) };
            switch (name.Split('_')[0]) { case "drift": Sk2Drift(k); break; case "inlay": Sk2Inlay(k); break; case "silk": Sk2Silk(k); break; case "bower": Sk2Bower(k); break; case "tree": SkTree(k); break; case "sail": SkSail(k); break; case "petal": SkPetal(k); break; case "house": SkHouse(k); break; case "parasol": SkParasol(k); break; default: Sk3(k, name.Split('_')[0]); break; }
            var root = new GameObject(id).transform; var meshes = new List<Mesh>(); GameObject src = Resources.Load<GameObject>("BoatSkins/wayfarer"), old = Resources.Load<GameObject>("BoatSkins/sakura");
            GameObject Part(Transform p, string n, Mesh m, Material mat, bool shade) { meshes.Add(m); var go = new GameObject(n); go.transform.SetParent(p, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; return go; }
            foreach (var kv in k.mb) if (kv.Value.v.Count > 0) Part(root, "Part", kv.Value.Mesh(id + " " + kv.Key), mats[kv.Key], true);
            foreach (var c in k.cloth) { var silk = new Material(Shader.Find("StarlitTides/Silk")); silk.SetTexture("_BaseMap", Tex3(c.Item1.Contains(':') ? "sk_" + c.Item1.Split(':')[1] : pal == null ? "sk_silk" : "sk_silk_" + pal, false, false)); if (c.Item1.Count(q => q == ':') == 2) { ColorUtility.TryParseHtmlString("#" + c.Item1.Split(':')[2], out Color dye); silk.SetColor("_Tint", dye); } silk.SetFloat("_Alpha", 0.96f); silk.SetFloat("_Fade", 0.15f); silk.SetFloat("_Glow", 0.26f); silk.SetVector("_Flow", new Vector4(0.03f, 1.6f, 5f, 4f)); if (pal != null) { silk.SetFloat("_Fade", 0.05f); silk.SetFloat("_Alpha", 0.97f); silk.SetFloat("_Glow", pal == "n" ? 0.40f : 0.18f); silk.SetVector("_Flow", new Vector4(0.035f, 1.3f, 4f, 3f)); } Part(root, "FX Silk", Cloth(id + " silk", c.Item2, c.Item3, c.Item4, c.Item5), Save3(silk, c.Item1.Contains(':') ? "sk_" + c.Item1.Replace(':', '_') : pal == null ? "sk_silk" : "sk_silk_" + pal), false); }
            // the lanterns are the Wayfarer's kind: they burn with the light meter
            var lantern = new GameObject("FX Lantern").transform; lantern.SetParent(root, false); var lmb = new Dictionary<string, MB> { ["lantern"] = new MB(), ["lacquer"] = new MB(), ["gold"] = new MB(), ["tassel"] = new MB() };
            foreach (Vector4 e in k.lamps) { LanternC = e; LR = 0.105f * e.w; LH = 0.118f * e.w; BuildLantern(lmb["lantern"], lmb["lacquer"], lmb["gold"], lmb["tassel"]); }
            Material glass = SkMat("lantern", null, W, 0.2f, 0f); { var m = new Material(AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/wayfarer3_lantern_ivory.mat")); m.SetColor("_BaseColor", new Color(1f, 0.90f, 0.88f)); m.SetColor("_EmissionColor", new Color(2.5f, 1.45f, 1.0f)); glass = Save3(m, "sk_lantern"); }
            foreach (var kv in lmb) Part(lantern, kv.Key == "lantern" ? "Lantern Paper" : "Lantern " + kv.Key, kv.Value.Mesh(id + " " + kv.Key), kv.Key == "lantern" ? glass : kv.Key == "gold" ? mats[pal == null ? "bamboo" : "gold"] : mats[pal == null ? "plum" : "trim"], false);
            void Glim(Transform p, Vector3 at, Color c, float power, float range) { var g = new GameObject("FX Light"); g.transform.SetParent(p, false); g.transform.localPosition = at; var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = power; l.range = range; l.shadows = LightShadows.None; }
            Glim(lantern, (Vector3)k.lamps[0], pal != null ? new Color(1f, 0.82f, 0.68f) : new Color(1f, 0.70f, 0.48f), pal != null ? 3f : 4f, 6f); foreach (var l in k.lights.Take(1)) Glim(root, l.at, l.c, l.power, l.range);
            Material glow = src.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "FX Glow").sharedMaterial; Mesh quad = UnityEngine.Object.Instantiate(src.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "FX Glow").GetComponent<MeshFilter>().sharedMesh); quad.name = id + " quad"; meshes.Add(quad);
            foreach (Vector4 e in k.lamps) Billboard(lantern, "FX Glow", e, 0.40f * e.w, glow, quad);
            // loose petals in the air
            for (int i = 0; i < 26; i++) { var p = new MB(); break; }
            { var p = new MB(); Bloom(p, Vector3.zero, Vector3.up, 0f, 1f, 4, Vector3.up, 0.25f); Mesh pm = p.Mesh(id + " loose petal"); meshes.Add(pm); for (int i = 0; i < (k.air > 0 ? k.air : 26); i++) { var go = new GameObject("FX Petal"); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(k.R(-0.9f, 0.9f), k.R(0.5f, 1.6f), k.R(-1.5f, 0.9f)); if (k.air > 0) go.transform.localPosition = k.airAt(k); go.transform.localRotation = Quaternion.Euler(k.R(0, 360), k.R(0, 360), k.R(0, 360)); go.transform.localScale = Vector3.one * k.R(0.022f, 0.036f) * (k.air > 100 ? 2.1f : k.air > 0 ? 1.5f : 1f); go.AddComponent<MeshFilter>().sharedMesh = pm; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats["bloom"]; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; } }
            s_mask.name = id + " sea mask"; meshes.Add(s_mask); var mg = new GameObject("Sea Mask Shape"); mg.transform.SetParent(root, false); mg.AddComponent<MeshFilter>().sharedMesh = s_mask;
            string mp = Gen + "Meshes/" + (final ? "sakura_bower" : id) + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))) + " tris " + meshes.Sum(m => m.triangles.Length / 3));
        }
    }
}
