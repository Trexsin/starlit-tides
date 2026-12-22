// PropMeshes: the shapes of the glowing things on the sea.
//
// Before, nearly everything that glowed was a sphere, so lanterns, fish,
// warning lights, gate tops and orbs all read as the same ball. Each kind of
// thing now has its own silhouette, following one rule of shape language:
// round means friendly or collectible, sharp and angular means danger.
//
//   Orb       the plankton light you collect (round: the one thing to grab)
//   Lantern   a sky lantern, wide at the top, rising from the bay
//   Lotus     a floating lotus lantern resting on the water
//   Fish      a small fish with a forked tail (it faces where it swims)
//   Star      a faceted five-point star
//   Crystal   a long six-sided gem: gate tops, gap lights, safe markers
//   Chevron   a gem pointing down: "this one" over a creature
//   Shard     a sharp spike: warning rings, lines where something will strike
//   Spark     a six-spiked twinkle: coral spawn, tiny motes
//   Puff      a flat lumpy foam clump
//
// Plus flat shapes for the abilities and pickups: Crescent, Rosette, Twinkle
// (a four-ray star flare) and Ring (a thin torus), and LotusPetals (an open
// crown of petals with nothing in the middle, for Lotus Bloom).
// Every mesh fits in about a unit sphere, so the old sizes still work.
// Meshes are built once and shared.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public enum PropShape { Orb, Lantern, Lotus, Fish, Star, Crystal, Chevron, Shard, Spark, Puff }

    public static class PropMeshes
    {
        static readonly Dictionary<PropShape, Mesh> shapes = new Dictionary<PropShape, Mesh>();
        static Mesh crescent, rosette, twinkle, ring, lotusPetals;

        /// <summary>The mesh for a shape (null for Orb: keep the sphere).</summary>
        public static Mesh Get(PropShape shape)
        {
            if (shape == PropShape.Orb) return null;
            Mesh m;
            if (shapes.TryGetValue(shape, out m) && m != null) return m;
            switch (shape)
            {
                case PropShape.Lantern: m = Lantern(); break;
                case PropShape.Lotus: m = Lotus(); break;
                case PropShape.Fish: m = Fish(); break;
                case PropShape.Star: m = Star(0.5f, 0.21f, 0.16f); break;
                case PropShape.Crystal: m = Bipyramid(6, 0.5f, 0.14f, 0.25f, -0.5f, "Prop Crystal"); break;
                case PropShape.Chevron: m = Bipyramid(6, 0.38f, 0.24f, 0.34f, -0.5f, "Prop Chevron"); break;
                case PropShape.Shard: m = Bipyramid(4, 0.6f, -0.32f, 0.17f, -0.48f, "Prop Shard"); break;
                case PropShape.Spark: m = Spark(); break;
                case PropShape.Puff: m = Puff(); break;
            }
            shapes[shape] = m;
            return m;
        }

        public static Mesh Crescent { get { if (crescent == null) crescent = MakeCrescent(); return crescent; } }
        public static Mesh Rosette { get { if (rosette == null) rosette = MakeRosette(); return rosette; } }
        public static Mesh LotusPetals { get { if (lotusPetals == null) lotusPetals = MakeLotusPetals(); return lotusPetals; } }
        public static Mesh Twinkle { get { if (twinkle == null) twinkle = MakeTwinkle(); return twinkle; } }
        public static Mesh Ring { get { if (ring == null) ring = MakeRing(0.5f, 0.022f, 40, 6); return ring; } }

        // ------------------------------------------------------------------ shapes

        // Sky lantern: open at the bottom, widening up to a rounded paper dome.
        // Ten panels with crisp creases between them; smooth from bottom to top.
        static Mesh Lantern()
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 30f };
            Vector2[] profile =
            {
                new Vector2(0.22f, -0.5f), new Vector2(0.26f, -0.32f), new Vector2(0.31f, -0.08f), new Vector2(0.35f, 0.16f),
                new Vector2(0.355f, 0.28f), new Vector2(0.31f, 0.4f), new Vector2(0.2f, 0.47f), new Vector2(0.001f, 0.5f),
            };
            Lathe(mb, profile, 10, 0f);
            // A glowing wick ring inside the open bottom.
            mb.SmoothGroup = 2;
            Lathe(mb, new[] { new Vector2(0.18f, -0.46f), new Vector2(0.001f, -0.4f) }, 10, 0f);
            return mb.ToMesh("Prop Lantern");
        }

        // Lotus lantern: two layers of pointed petals with a raised ridge, and a flame bud.
        static Mesh Lotus()
        {
            var mb = new MeshBuilder(1);
            for (int layer = 0; layer < 2; layer++)
            {
                int n = 8;
                float reach = layer == 0 ? 0.5f : 0.33f, lift = layer == 0 ? 0.2f : 0.36f, width = layer == 0 ? 0.17f : 0.13f;
                float offset = layer == 0 ? 0f : Mathf.PI / n;
                for (int i = 0; i < n; i++)
                {
                    float a = offset + i / (float)n * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-dir.z, 0f, dir.x);
                    Vector3 b = dir * 0.05f + Vector3.down * 0.12f;
                    Vector3 mid = dir * reach * 0.55f + Vector3.up * (lift * 0.35f - 0.12f);
                    Vector3 tip = dir * reach + Vector3.up * (lift - 0.12f);
                    Vector3 l = mid - side * width, r = mid + side * width;
                    Vector3 ridge = mid + Vector3.up * 0.05f - dir * 0.02f;
                    Vector3 up = Vector3.up + dir * 0.3f;
                    mb.Triangle(0, b, l, ridge, up); mb.Triangle(0, l, tip, ridge, up);
                    mb.Triangle(0, b, ridge, r, up); mb.Triangle(0, ridge, tip, r, up);
                }
            }
            // The flame bud in the middle.
            mb.SmoothGroup = 3;
            Lathe(mb, new[] { new Vector2(0.001f, -0.05f), new Vector2(0.07f, 0.04f), new Vector2(0.05f, 0.16f), new Vector2(0.001f, 0.3f) }, 8, 0f);
            return mb.ToMesh("Prop Lotus");
        }

        // A small fish along +Z: a smooth spindle body, a forked tail and a dorsal fin.
        static Mesh Fish()
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
            const int rings = 9, sides = 8;
            var pts = new Vector3[rings + 1, sides];
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;              // 0 = tail root, 1 = nose
                float z = Mathf.Lerp(-0.4f, 0.45f, t);
                float k = Mathf.Pow(Mathf.Sin(Mathf.Lerp(0.12f, 1f, t) * Mathf.PI), 0.65f);
                if (i == rings) k = 0.02f;
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    pts[i, s] = new Vector3(Mathf.Cos(a) * 0.1f * k, Mathf.Sin(a) * 0.17f * k, z);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    Vector3 c = (pts[i, s] + pts[i + 1, s2]) * 0.5f;
                    mb.Quad(0, pts[i, s], pts[i + 1, s], pts[i + 1, s2], pts[i, s2], new Vector3(c.x, c.y, 0f));
                }
            mb.SmoothGroup = 0;
            Vector3 root = new Vector3(0f, 0f, -0.38f);
            Vector3 notch = new Vector3(0f, 0f, -0.48f);
            Vector3 top = new Vector3(0f, 0.22f, -0.62f), bottom = new Vector3(0f, -0.2f, -0.6f);
            mb.Triangle(0, root, top, notch, Vector3.right); mb.Triangle(0, root, notch, top, Vector3.left);
            mb.Triangle(0, root, notch, bottom, Vector3.right); mb.Triangle(0, root, bottom, notch, Vector3.left);
            Vector3 f0 = new Vector3(0f, 0.15f, 0.12f), f1 = new Vector3(0f, 0.27f, -0.04f), f2 = new Vector3(0f, 0.13f, -0.14f);
            mb.Triangle(0, f0, f1, f2, Vector3.right); mb.Triangle(0, f0, f2, f1, Vector3.left);
            return mb.ToMesh("Prop Fish");
        }

        /// <summary>A five-point star in the XY plane, bulging to a point front and back (faceted).</summary>
        public static Mesh Star(float outer, float inner, float depth)
        {
            var mb = new MeshBuilder(1);
            Vector3 front = new Vector3(0f, 0f, depth), back = new Vector3(0f, 0f, -depth);
            for (int k = 0; k < 10; k++)
            {
                Vector3 a = StarPoint(k, outer, inner), b = StarPoint(k + 1, outer, inner);
                mb.Triangle(0, front, a, b, Vector3.forward + (a + b) * 0.3f);
                mb.Triangle(0, back, b, a, Vector3.back + (a + b) * 0.3f);
            }
            return mb.ToMesh("Prop Star");
        }

        static Vector3 StarPoint(int k, float outer, float inner)
        {
            float a = Mathf.PI * 0.5f + k / 10f * Mathf.PI * 2f;
            float r = k % 2 == 0 ? outer : inner;
            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
        }

        // Two pyramids sharing a girdle: gems, spikes and chevrons depending on the numbers.
        static Mesh Bipyramid(int sides, float topY, float girdleY, float radius, float bottomY, string name)
        {
            var mb = new MeshBuilder(1);
            Vector3 top = new Vector3(0f, topY, 0f), bottom = new Vector3(0f, bottomY, 0f);
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, girdleY, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, girdleY, Mathf.Sin(a1) * radius);
                Vector3 out0 = (p0 + p1) * 0.5f; out0.y = 0f;
                mb.Triangle(0, top, p0, p1, out0 + Vector3.up * 0.2f);
                mb.Triangle(0, bottom, p1, p0, out0 + Vector3.down * 0.2f);
            }
            return mb.ToMesh(name);
        }

        // Six thin spikes from a tiny core.
        static Mesh Spark()
        {
            var mb = new MeshBuilder(1);
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (Vector3 d in dirs)
            {
                Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(d, u);
                Vector3 tip = d * 0.5f;
                Vector3[] b = { (u) * 0.07f, (v) * 0.07f, (-u) * 0.07f, (-v) * 0.07f };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p0 = b[i] + d * 0.04f, p1 = b[(i + 1) % 4] + d * 0.04f;
                    mb.Triangle(0, tip, p0, p1, (p0 + p1) * 0.5f + d * 0.1f);
                }
            }
            return mb.ToMesh("Prop Spark");
        }

        static Mesh Puff()
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 70f };
            ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.5f, 1, 23, 0.28f, new Vector3(1f, 0.38f, 1f));
            return mb.ToMesh("Prop Puff");
        }

        // A crescent moon in the XY plane (lit edge on the left), tips up and down.
        static Mesh MakeCrescent()
        {
            var mb = new MeshBuilder(1);
            const int n = 28;
            Vector3 prevO = Vector3.zero, prevI = Vector3.zero;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, t);
                Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.5f;
                float squeeze = 1f - 0.62f * Mathf.Sin(t * Mathf.PI);
                Vector3 inner = new Vector3(o.x * squeeze, o.y * 0.97f, 0f);
                if (i > 0)
                {
                    mb.Triangle(0, prevO, o, inner, Vector3.back);
                    mb.Triangle(0, prevO, inner, prevI, Vector3.back);
                }
                prevO = o; prevI = inner;
            }
            return mb.ToMesh("Prop Crescent");
        }

        // An eight-petal flower lying flat (XZ): a moon sigil on the water.
        static Mesh MakeRosette()
        {
            var mb = new MeshBuilder(1);
            const int n = 96;
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * Mathf.PI * 2f, a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                mb.Triangle(0, Vector3.zero, Petal(a0), Petal(a1), Vector3.up);
            }
            return mb.ToMesh("Prop Rosette");
        }

        static Vector3 Petal(float a)
        {
            float r = 0.24f + 0.26f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 1.6f);
            return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        // Eight cupped, pointed petals lying open round an empty middle, tips at radius 1 and lifted a little.
        // V runs from 1 at the root to 0 at the tip (the glow shader's beam fade then lights the tips). The rims
        // are drawn twice: the light is additive, so each petal gets a brighter outline.
        static Mesh MakeLotusPetals()
        {
            const int petals = 8, along = 10;
            float[] across = { -1f, -0.86f, -0.4f, 0f, 0.4f, 0.86f, 1f };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int p = 0; p < petals; p++)
            {
                float a = p / (float)petals * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-dir.z, 0f, dir.x);
                int first = verts.Count;
                for (int i = 0; i <= along; i++)
                {
                    float t = i / (float)along;
                    float belly = Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f)));
                    foreach (float s in across)
                    {
                        verts.Add(dir * (0.2f + 0.8f * t) + side * (0.21f * belly * s) + Vector3.up * (0.16f * t * t + 0.05f * belly * s * s));
                        uvs.Add(new Vector2(s * 0.5f + 0.5f, 1f - t));
                    }
                }
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < across.Length - 1; k++)
                    {
                        int v = first + i * across.Length + k, up = v + across.Length;
                        int times = k == 0 || k == across.Length - 2 ? 2 : 1;
                        for (int n = 0; n < times; n++) tris.AddRange(new[] { v, up, v + 1, v + 1, up, up + 1 });
                    }
            }
            Mesh m = new Mesh { name = "Prop Lotus Petals" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // A four-ray star flare in the XY plane (long thin rays, faces the camera).
        static Mesh MakeTwinkle()
        {
            var mb = new MeshBuilder(1);
            for (int k = 0; k < 8; k++)
            {
                float a0 = k / 8f * Mathf.PI * 2f, a1 = (k + 1) / 8f * Mathf.PI * 2f;
                float r0 = k % 2 == 0 ? 0.5f : 0.05f, r1 = k % 2 == 0 ? 0.05f : 0.5f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r0, Mathf.Sin(a0) * r0, 0f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r1, Mathf.Sin(a1) * r1, 0f);
                mb.Triangle(0, Vector3.zero, p0, p1, Vector3.back);
            }
            return mb.ToMesh("Prop Twinkle");
        }

        /// <summary>A torus lying flat (XZ plane).</summary>
        public static Mesh MakeRing(float major, float minor, int segments, int sides)
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    Vector3 a = TorusPoint(i, j, segments, sides, major, minor), b = TorusPoint(i + 1, j, segments, sides, major, minor);
                    Vector3 c = TorusPoint(i + 1, j + 1, segments, sides, major, minor), d = TorusPoint(i, j + 1, segments, sides, major, minor);
                    float u = (i + 0.5f) / segments * Mathf.PI * 2f;
                    Vector3 centre = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u)) * major;
                    mb.Quad(0, a, b, c, d, (a + c) * 0.5f - centre);
                }
            return mb.ToMesh("Prop Ring");
        }

        static Vector3 TorusPoint(int i, int j, int segments, int sides, float major, float minor)
        {
            float u = i / (float)segments * Mathf.PI * 2f, v = j / (float)sides * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
            return dir * (major + Mathf.Cos(v) * minor) + Vector3.up * Mathf.Sin(v) * minor;
        }

        /// <summary>Spins a profile (x = radius, y = height) around the Y axis.</summary>
        public static void Lathe(MeshBuilder mb, Vector2[] profile, int sides, float twist)
        {
            for (int i = 0; i < profile.Length - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * Mathf.PI * 2f + twist * i, a1 = (s + 1) / (float)sides * Mathf.PI * 2f + twist * i;
                    Vector3 p00 = Around(profile[i], a0), p01 = Around(profile[i], a1);
                    Vector3 p10 = Around(profile[i + 1], a0), p11 = Around(profile[i + 1], a1);
                    Vector3 c = (p00 + p11) * 0.5f; c.y = 0f;
                    Vector3 outward = c.sqrMagnitude > 1e-6f ? c : Vector3.up;
                    mb.Triangle(0, p00, p10, p11, outward);
                    mb.Triangle(0, p00, p11, p01, outward);
                }
        }

        static Vector3 Around(Vector2 p, float a) { return new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x); }
    }

    /// <summary>Shared additive glow materials (StarlitTides/AbilityGlow, kept in Resources).</summary>
    public static class PropLook
    {
        static Shader glow;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Glow(Color color, float core, float rim, float edge = 0f, float beam = 0f, float shimmer = 0.3f)
        {
            if (glow == null) glow = Resources.Load<Shader>("StarlitAbilityGlow");
            if (glow == null) return null;
            Material m = new Material(glow);
            m.SetColor("_Color", color);
            m.SetFloat("_Core", core);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_Beam", beam);
            m.SetFloat("_Shimmer", shimmer);
            return m;
        }

        /// <summary>A glow material shared by everything asking for the same colour and core.</summary>
        public static Material Shared(Color color, float core, float rim)
        {
            string key = color.r.ToString("F3") + "," + color.g.ToString("F3") + "," + color.b.ToString("F3") + "|" + core.ToString("F2") + "|" + rim.ToString("F2");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = Glow(color, core, rim);
            cache[key] = m;
            return m;
        }

        /// <summary>A child object drawing a mesh with an additive glow (no shadows, no probes).</summary>
        public static MeshRenderer Child(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }
    }
}
