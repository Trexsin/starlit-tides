// Jellyfish bodies, built in code (drawn by StarlitJellyBell.shader).
//
// Modelled on the two species in the game:
//   Moon jelly (Aurelia)  - a wide, shallow saucer with 8 small notches in the
//                           margin (where its 8 sense organs sit), a short fine
//                           fringe all round the edge, and 4 slender frilly oral
//                           arms. The four-leaf clover is painted by the shader.
//   Lion's mane (Cyanea)  - a thick, higher dome whose margin splits into 8
//                           pairs of rounded lobes. Its tentacles hang in 8
//                           clusters from under the bell (between the lobe
//                           pairs, in rows), very long; 4 heavy, folded,
//                           curtain-like oral arms hang from the middle.
//
// The bell has two surfaces, so it reads as a solid, see-through body and not a
// sheet: the outer exumbrella and the inner subumbrella, which meet at the
// margin and sit far apart in the middle, where the jelly (mesoglea) is thick.
// Tentacles are camera-facing strands the shader widens to at least a pixel,
// so they never shimmer; oral arms are pairs of crossed, ruffled ribbons.
//
// Object units: bell radius 0.6, the margin near y = 0, the dome above.
// uv0 = (part, along): part 0 outer bell, 1 tentacle, 2 oral arm, 3 inner bell;
//       along = radial distance / rim (bell) or 0..1 down the length (strands, arms).
// uv1 = (side -1..1, half width, seed 0..1, root radius 0..1 / arm edge 0..1).

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class JellyModel
    {
        public enum Species { MoonJelly, LionsMane }

        public const float R = 0.6f;

        static readonly Dictionary<Species, Mesh> cache = new Dictionary<Species, Mesh>();

        /// <summary>The shared runtime mesh for a species (built once).</summary>
        public static Mesh Get(Species species)
        {
            Mesh m;
            if (cache.TryGetValue(species, out m) && m != null) return m;
            m = Build(species, true);
            cache[species] = m;
            return m;
        }

        /// <summary>Which species a jelly body material belongs to (by its name).</summary>
        public static Species SpeciesOf(Material mat)
        {
            return mat != null && mat.name.Contains("Lion") ? Species.LionsMane : Species.MoonJelly;
        }

        struct Spec
        {
            public float dome, inner;            // bell heights (x R): outer apex, inner apex
            public int segs;
            public bool lobed;                   // lion's mane: 8 pairs of lobes
            public int clusters, perCluster;     // tentacles in clusters (0 clusters = a fringe all round)
            public int fringe;
            public float tentacleLength;         // x R
            public float tentacleWidth;          // half width, object units
            public int tentacleSegs;
            public float armLength, armWidth;    // x R
            public float armRuffle;              // ruffle depth, x arm width
            public int armSegs;
        }

        static Spec SpecOf(Species s)
        {
            if (s == Species.LionsMane)
                return new Spec
                {
                    dome = 0.55f, inner = 0.3f, segs = 128, lobed = true,
                    clusters = 8, perCluster = 18, tentacleLength = 3.2f, tentacleWidth = 0.007f, tentacleSegs = 14,
                    armLength = 1.7f, armWidth = 0.34f, armRuffle = 0.45f, armSegs = 22,
                };
            return new Spec
            {
                dome = 0.36f, inner = 0.19f, segs = 72, lobed = false,
                fringe = 72, tentacleLength = 0.5f, tentacleWidth = 0.0045f, tentacleSegs = 6,
                armLength = 0.95f, armWidth = 0.13f, armRuffle = 0.55f, armSegs = 14,
            };
        }

        // Margin radius factor at angle a (1 = full radius): notches between lobes.
        static float Margin(float a, bool lobed)
        {
            float u = a / (Mathf.PI * 2f);
            if (!lobed)
            {
                // 8 small notches (the moon jelly's sense organs) + fine scallops.
                float f8 = Mathf.Repeat(u * 8f + 0.5f, 1f) - 0.5f;
                return 1f - 0.05f * Mathf.Exp(-(f8 * f8) / 0.0012f) + 0.012f * Mathf.Cos(a * 32f);
            }
            // 16 lobes in 8 pairs: a shallow notch inside each pair, a deep one between pairs.
            float l = u * 16f;
            int k = Mathf.FloorToInt(l);
            float f = l - k;
            float d0 = (k & 1) == 0 ? 0.15f : 0.06f;
            float d1 = ((k + 1) & 1) == 0 ? 0.15f : 0.06f;
            float n0 = d0 * Mathf.Exp(-(f * f) / 0.012f);
            float n1 = d1 * Mathf.Exp(-((1f - f) * (1f - f)) / 0.012f);
            return 1f - Mathf.Max(n0, n1);
        }

        public static Mesh Build(Species species, bool noLongerReadable)
        {
            Spec sp = SpecOf(species);
            var verts = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector4>();
            var tris = new List<int>();
            var rng = new System.Random(species == Species.LionsMane ? 911 : 417);
            float Rand() { return (float)rng.NextDouble(); }

            float H = R * sp.dome, Hi = R * sp.inner;
            float curl = 0.09f * R;                     // the margin curls down and in
            int rings = 14, segs = sp.segs;

            // Outer and inner bell surfaces. Both are rings from the centre (v = 0) to the margin (v = 1).
            Vector3 Outer(float v, float a)
            {
                float m = Mathf.Lerp(1f, Margin(a, sp.lobed), Mathf.SmoothStep(0f, 1f, (v - 0.45f) / 0.55f));
                float edge = Mathf.Clamp01((v - 0.82f) / 0.18f);
                float r = v * R * m * (1f - 0.05f * edge * edge);
                float y = H * Mathf.Pow(Mathf.Max(0f, 1f - v * v), 0.62f) - curl * edge * edge;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            Vector3 Inner(float v, float a)
            {
                float m = Mathf.Lerp(1f, Margin(a, sp.lobed), Mathf.SmoothStep(0f, 1f, (v - 0.45f) / 0.55f));
                float r = v * R * m * 0.95f;
                float y = Hi * Mathf.Pow(Mathf.Max(0f, 1f - v * v), 0.8f) - curl * Mathf.Pow(v, 6f);
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            // (The two meet at the margin: Outer(1) = Inner(1).)

            void Surface(System.Func<float, float, Vector3> f, float part, List<int> into)
            {
                int start = verts.Count;
                for (int i = 0; i <= rings; i++)
                {
                    // Rings bunch toward the margin, where the shape changes most.
                    float v = 1f - (1f - i / (float)rings) * (1f - i / (float)rings) * 0.5f - (1f - i / (float)rings) * 0.5f;
                    for (int k = 0; k <= segs; k++)
                    {
                        float a = k / (float)segs * Mathf.PI * 2f;
                        verts.Add(f(v, a));
                        uv0.Add(new Vector2(part, v));
                        uv1.Add(Vector4.zero);
                    }
                }
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < segs; k++)
                    {
                        int a0 = start + i * (segs + 1) + k, b0 = a0 + segs + 1;
                        into.Add(a0); into.Add(b0); into.Add(a0 + 1);
                        into.Add(a0 + 1); into.Add(b0); into.Add(b0 + 1);
                    }
            }

            // Draw order (one transparent mesh): what hangs underneath first, the outer bell last.
            var strandTris = new List<int>();
            var armTris = new List<int>();
            var innerTris = new List<int>();
            var outerTris = new List<int>();

            // ---- tentacles: centre lines, widened to camera-facing strands in the shader ----
            void Strand(Vector3 root, Vector3 outward, float length, float rootRadius)
            {
                int start = verts.Count;
                float seed = Rand();
                int n = sp.tentacleSegs;
                for (int p = 0; p <= n; p++)
                {
                    float s = p / (float)n;
                    // Hang down, flaring out a little at first (the water the bell pushes out).
                    Vector3 c = root + Vector3.down * (s * length) + outward * (length * 0.1f * Mathf.Sin(s * Mathf.PI * 0.5f));
                    float w = sp.tentacleWidth * (1f - 0.65f * s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        verts.Add(c);
                        uv0.Add(new Vector2(1f, s));
                        uv1.Add(new Vector4(side, w, seed, rootRadius));
                    }
                }
                for (int p = 0; p < n; p++)
                {
                    int a0 = start + p * 2;
                    strandTris.Add(a0); strandTris.Add(a0 + 2); strandTris.Add(a0 + 1);
                    strandTris.Add(a0 + 1); strandTris.Add(a0 + 2); strandTris.Add(a0 + 3);
                }
            }

            if (sp.clusters > 0)
            {
                // Lion's mane: 8 clusters under the bell, one under each pair of lobes, in 3 rows.
                for (int c = 0; c < sp.clusters; c++)
                {
                    float ca = (c + 0.5f) / sp.clusters * Mathf.PI * 2f;   // under the middle of each lobe pair
                    for (int t = 0; t < sp.perCluster; t++)
                    {
                        int row = t % 3;
                        float rootV = 0.9f - row * 0.07f;
                        float a = ca + (Rand() - 0.5f) * 0.32f;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 root = Inner(rootV, a) + Vector3.down * 0.01f;
                        float len = sp.tentacleLength * R * (0.55f + 0.45f * Rand()) * (1f - row * 0.08f);
                        Strand(root, dir, len, rootV);
                    }
                }
            }
            else
            {
                // Moon jelly: a short, fine fringe hanging all round the margin.
                for (int t = 0; t < sp.fringe; t++)
                {
                    float a = (t + 0.5f) / sp.fringe * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 root = Inner(0.99f, a);
                    float len = sp.tentacleLength * R * (0.75f + 0.5f * Rand());
                    Strand(root, dir, len, 1f);
                }
            }

            // ---- oral arms: two crossed ribbons each, their edges ruffled like a curtain ----
            for (int arm = 0; arm < 4; arm++)
            {
                float a = 0.7854f + arm * 1.5708f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float seed = Rand();
                Vector3 top = dir * R * 0.07f + Vector3.up * (Hi * 0.85f);
                float len = sp.armLength * R * (0.9f + 0.2f * Rand());
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    Vector3 across = sheet == 0 ? dir : perp;          // the width of this ribbon
                    Vector3 normal = sheet == 0 ? perp : -dir;         // its ruffles fold this way
                    const int cols = 6;
                    int start = verts.Count;
                    for (int p = 0; p <= sp.armSegs; p++)
                    {
                        float s = p / (float)sp.armSegs;
                        // The arm hangs down, drifting out a little, with a slow twist.
                        Vector3 c = top + Vector3.down * (s * len) + dir * (len * 0.22f * s * s);
                        float twist = s * 0.9f + seed * 6.28f;
                        Vector3 ac = across * Mathf.Cos(twist * 0.3f) + normal * Mathf.Sin(twist * 0.3f);
                        Vector3 nc = Vector3.Cross(ac, Vector3.up).normalized;
                        // Widest in the middle, narrow where it hangs from the bell and at the tip.
                        float w = sp.armWidth * R * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.7f))) * (sheet == 0 ? 1f : 0.8f);
                        for (int q = 0; q <= cols; q++)
                        {
                            float e = q / (float)cols * 2f - 1f;          // -1..1 across
                            float ruffle = Mathf.Sin(s * 26f + e * 2.1f + seed * 10f + sheet * 1.7f) * Mathf.Abs(e) * Mathf.Abs(e);
                            Vector3 pnt = c + ac * (e * w) + nc * (ruffle * w * sp.armRuffle);
                            verts.Add(pnt);
                            uv0.Add(new Vector2(2f, s));
                            uv1.Add(new Vector4(0f, 0f, seed, Mathf.Abs(e)));
                        }
                    }
                    for (int p = 0; p < sp.armSegs; p++)
                        for (int q = 0; q < cols; q++)
                        {
                            int a0 = start + p * (cols + 1) + q, b0 = a0 + cols + 1;
                            armTris.Add(a0); armTris.Add(b0); armTris.Add(a0 + 1);
                            armTris.Add(a0 + 1); armTris.Add(b0); armTris.Add(b0 + 1);
                        }
                }
            }

            Surface(Inner, 3f, innerTris);
            Surface(Outer, 0f, outerTris);

            tris.AddRange(strandTris);
            tris.AddRange(armTris);
            tris.AddRange(innerTris);
            tris.AddRange(outerTris);

            var mesh = new Mesh { name = species == Species.LionsMane ? "LionsManeBody" : "MoonJellyBody" };
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            float reach = R * (0.6f + Mathf.Max(sp.tentacleLength, sp.armLength) * 1.05f);
            // Room for the pulse, the sway and the tentacles trailing out sideways.
            mesh.bounds = new Bounds(new Vector3(0f, (H - reach) * 0.5f, 0f), new Vector3(R * 2.4f + reach * 1.2f, H + reach + 0.2f, R * 2.4f + reach * 1.2f));
            if (noLongerReadable) mesh.UploadMeshData(true);
            return mesh;
        }

        // ---- the swim cycle (the shader has the same function) ----
        // A fast contraction (the first 30% of the cycle), then a slower, elastic relaxation.
        public const float Contract = 0.3f;

        /// <summary>How contracted the bell is (0 relaxed .. 1 fully contracted) at cycle position c.</summary>
        public static float Pulse(float c)
        {
            c -= Mathf.Floor(c);
            if (c < Contract) { float x = c / Contract; return x * x * (3f - 2f * x); }
            float r = (c - Contract) / (1f - Contract);
            return (Mathf.Exp(-4f * r) - 0.0183156f) / (1f - 0.0183156f);
        }

        /// <summary>Thrust at cycle position c: it pushes only while contracting; averages 1 over a cycle.</summary>
        public static float Thrust(float c)
        {
            c -= Mathf.Floor(c);
            if (c >= Contract) return 0f;
            float x = c / Contract;
            return 6f * x * (1f - x) / Contract;
        }
    }
}
