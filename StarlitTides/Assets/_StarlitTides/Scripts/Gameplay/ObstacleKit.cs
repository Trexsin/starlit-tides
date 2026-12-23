// ObstacleKit: builds the themed obstacle pieces the obstacle course uses.
//
// Every zone has its own set, made in code when first needed (no scene
// rebuild) and pooled like the scene's prefabs:
//
//   Lantern Bay     harbour pilings with a lantern, broken pier sections, channel buoys
//   Glow Reef       brain-coral mounds, coral fans and long coral ridges with glowing polyps
//   Sunset Channel  broken masts with tattered sails, half-sunk hulls, floating barrels
//   Orca Strait     drifting ice floes, faceted icebergs with glowing shards
//   Storm Reach     basalt sea stacks (and the wrecks)
//   Aurora Deep     glowing crystal clusters
//   Sunken temple   fluted columns with rune bands, broken columns, carved lintels,
//                   rune gates with a beam between two obelisks, and an archway
//
// Solid parts copy the scene rock's stylized material (so they get the same
// banded light, moonlit rim and ink outline), retinted; glowing parts copy its
// lichen material or use the shared additive glow. Warm gold = decoration,
// coral = danger (beams, warnings), like the rest of the game.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public enum Piece
    {
        Rock, Log,
        Piling, PierWreck, Buoy,
        CoralMound, CoralFan, CoralRidge,
        Mast, Hull, Barrels,
        Floe, Iceberg,
        SeaStack, Crystal,
        Column, BrokenColumn, Lintel, RuneGate, Arch,
        Islet, ReefIslet, IceIslet, BasaltIslet, CrystalIslet,
        DenIslet, DenRock, Argonaut, ArmTip, WrappedHull, Arm, SweepArm, GraspArms, ArmArch,
    }

    public static partial class ObstacleKit
    {
        static readonly Dictionary<Piece, GameObject> templates = new Dictionary<Piece, GameObject>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Transform root;
        static ObstacleSpawner source;
        static Material stoneSrc, lampSrc, barkSrc, cutSrc;

        static readonly Color Gold = new Color(2.4f, 1.45f, 0.55f);
        static readonly Color Rune = new Color(2.1f, 1.35f, 0.6f);
        static readonly Color Polyp = new Color(1.7f, 0.65f, 2.1f);
        static readonly Color CrystalGlow = new Color(1.25f, 0.6f, 2.5f);
        static readonly Color IceGlow = new Color(0.85f, 1.5f, 2.3f);

        /// <summary>Half the width a piece blocks across the lane when laid with no turn (its collider).</summary>
        public static float Span(Piece p)
        {
            switch (p)
            {
                case Piece.Rock: return 1.2f;
                case Piece.Log: return 2.2f;
                case Piece.Piling: return 1.0f;
                case Piece.PierWreck: return 3.7f;
                case Piece.Buoy: return 0.85f;
                case Piece.CoralMound: return 1.35f;
                case Piece.CoralFan: return 1.15f;
                case Piece.CoralRidge: return 2.9f;
                case Piece.Mast: return 0.75f;
                case Piece.Hull: return 4.1f;
                case Piece.Barrels: return 1.05f;
                case Piece.Floe: return 2.7f;
                case Piece.Iceberg: return 1.75f;
                case Piece.SeaStack: return 1.45f;
                case Piece.Crystal: return 1.2f;
                case Piece.Column: return 0.8f;
                case Piece.BrokenColumn: return 1.0f;
                case Piece.Lintel: return 3.2f;
                case Piece.RuneGate: return 3.4f;
                case Piece.Arch: return 4.4f;
                case Piece.Islet: case Piece.ReefIslet: case Piece.IceIslet: case Piece.BasaltIslet: case Piece.CrystalIslet: case Piece.DenIslet: return 3.0f;
                case Piece.DenRock: return 1.25f;
                case Piece.Argonaut: return 0.9f;
                case Piece.ArmTip: return 0.8f;
                case Piece.WrappedHull: return 4.1f;
                case Piece.Arm: return 0.8f;
                case Piece.SweepArm: return 3.2f;
                case Piece.GraspArms: return 3.4f;
                case Piece.ArmArch: return 4.4f;
            }
            return 1.2f;
        }

        /// <summary>How far a toppling piece reaches across the lane when it falls.</summary>
        public static float FallLength(Piece p) { return p == Piece.Mast ? 6.2f : p == Piece.Column ? 5.8f : p == Piece.Arm ? 6f : 5.5f; }

        /// <summary>The big islands that make up most of a band.</summary>
        public static bool IsIslet(Piece p) { return (p >= Piece.Islet && p <= Piece.CrystalIslet) || p == Piece.DenIslet; }

        /// <summary>A gate or doorway whose opening is the way through (rune gate, arch, and their Kraken kin).</summary>
        public static bool IsGateway(Piece p) { return p == Piece.RuneGate || p == Piece.Arch || p == Piece.GraspArms || p == Piece.ArmArch; }
        public static bool IsArchway(Piece p) { return p == Piece.Arch || p == Piece.ArmArch; }

        /// <summary>True for pieces longer than they are wide (they turn to lie along a divider).</summary>
        public static bool IsLong(Piece p) { return p == Piece.PierWreck || p == Piece.CoralRidge || p == Piece.Hull || p == Piece.Floe || p == Piece.Lintel || p == Piece.Log
                                                    || p == Piece.WrappedHull || p == Piece.SweepArm; }

        /// <summary>The prefab to pool for a piece (the scene's own rock and log for those two).</summary>
        public static GameObject Template(Piece p)
        {
            if (source == null) source = Object.FindAnyObjectByType<ObstacleSpawner>();
            if (p == Piece.Rock) return source != null && source.rockPrefabs.Length > 0 ? source.rockPrefabs[GameRandom.Spawn.Range(0, source.rockPrefabs.Length)] : null;
            if (p == Piece.Log) return source != null && source.logPrefabs.Length > 0 ? source.logPrefabs[0] : null;

            GameObject t;
            if (templates.TryGetValue(p, out t) && t != null) return t;
            if (!FindSources()) return null;
            t = Build(p);
            if (t != null) { t.SetActive(false); templates[p] = t; }
            return t;
        }

        static Transform Root
        {
            get
            {
                if (root == null)
                {
                    root = new GameObject("Course Pieces").transform;
                    root.gameObject.SetActive(false);
                }
                return root;
            }
        }

        static bool FindSources()
        {
            if (stoneSrc != null && lampSrc != null) return true;
            if (source == null) source = Object.FindAnyObjectByType<ObstacleSpawner>();
            if (source == null || source.rockPrefabs == null || source.rockPrefabs.Length == 0) return false;
            foreach (Renderer r in source.rockPrefabs[0].GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                if (r.name == "Lichen") lampSrc = r.sharedMaterial; else if (stoneSrc == null) stoneSrc = r.sharedMaterial;
            }
            if (source.logPrefabs != null && source.logPrefabs.Length > 0)
                foreach (Renderer r in source.logPrefabs[0].GetComponentsInChildren<Renderer>(true))
                {
                    Material[] m = r.sharedMaterials;
                    if (m.Length > 0 && m[0] != null) barkSrc = m[0];
                    if (m.Length > 1 && m[1] != null) cutSrc = m[1];
                    break;
                }
            if (lampSrc == null) lampSrc = stoneSrc;
            if (barkSrc == null) barkSrc = stoneSrc;
            if (cutSrc == null) cutSrc = barkSrc;
            return stoneSrc != null;
        }

        // ------------------------------------------------------------------ materials

        static Material Solid(string key, Material src, Color baseColor, Color accent, Color emission = default(Color))
        {
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            m = new Material(src) { name = "Course " + key };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            // (Without an accent the mask reads white: keep the accent equal to the base then.)
            if (m.HasProperty("_AccentColor")) m.SetColor("_AccentColor", accent.a <= 0f ? baseColor : accent);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.a <= 0f ? Color.black : new Color(emission.r, emission.g, emission.b, 1f));
            materials[key] = m;
            return m;
        }

        static Material Stone(string key, Color baseColor, Color accent, Color emission = default(Color)) { return Solid(key, stoneSrc, baseColor, accent, emission); }

        /// <summary>A lit, glowing solid (no outline): lamps, crystals, sails with light behind them.</summary>
        static Material Lamp(string key, Color baseColor, Color emission)
        {
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            m = new Material(lampSrc) { name = "Course " + key };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_AccentColor")) m.SetColor("_AccentColor", baseColor);
            materials[key] = m;
            return m;
        }

        static readonly Color NoAccent = new Color(0f, 0f, 0f, 0f);
        static Material TempleStone { get { return Stone("Temple", new Color(0.5f, 0.51f, 0.58f), new Color(0.17f, 0.34f, 0.3f)); } }
        static Material Driftwood { get { return Solid("Driftwood", barkSrc, new Color(0.3f, 0.24f, 0.19f), NoAccent); } }
        static Material WreckWood { get { return Solid("WreckWood", barkSrc, new Color(0.25f, 0.17f, 0.13f), NoAccent); } }
        static Material Algae { get { return Stone("Algae", new Color(0.13f, 0.27f, 0.22f), NoAccent); } }
        static Material Iron { get { return Stone("Iron", new Color(0.12f, 0.12f, 0.15f), NoAccent); } }
        static Material Ice { get { return Stone("Ice", new Color(0.64f, 0.77f, 0.88f), new Color(0.93f, 0.97f, 1f), new Color(0.03f, 0.09f, 0.16f)); } }
        static Material GoldLamp { get { return Lamp("GoldLamp", new Color(1f, 0.72f, 0.36f), Gold); } }

        // ------------------------------------------------------------------ build helpers

        static CourseObstacle Begin(string name, float radius, float halfLength, float floatOffset, float follow, float bob, bool floats, float damage)
        {
            GameObject go = new GameObject("Course " + name);
            go.transform.SetParent(Root, false);
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            CourseObstacle ob = go.AddComponent<CourseObstacle>();
            ob.type = ObstacleType.Rock;
            ob.radius = radius;
            ob.halfLength = halfLength;
            ob.visual = visual;
            ob.floatOffset = floatOffset;
            ob.followWaves = follow;
            ob.bobAmplitude = bob;
            ob.bobSpeed = 1.2f;
            ob.floats = floats;
            ob.lightDamage = damage;
            return ob;
        }

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        static MeshRenderer GlowPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, float scale = 1f)
        {
            MeshRenderer r = Part(parent, name, mesh, mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.transform.localPosition = at;
            r.transform.localScale = Vector3.one * scale;
            return r;
        }

        static SphereCollider Sphere(GameObject go, float r, Vector3 centre)
        {
            SphereCollider c = go.AddComponent<SphereCollider>();
            c.radius = r; c.center = centre; c.isTrigger = true;
            return c;
        }

        static BoxCollider Box(GameObject go, Vector3 centre, Vector3 size)
        {
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.center = centre; c.size = size; c.isTrigger = true;
            return c;
        }

        static GameObject Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>A rough faceted lump about 1 m across (three shapes): what a burst rock flies apart into.</summary>
        public static Mesh ChunkMesh(int shape)
        {
            return Cached("Chunk" + shape, () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.5f, 1, 71 + shape * 13, 0.45f, new Vector3(1.2f, 0.7f + 0.15f * shape, 0.95f));
                return mb.ToMesh("Rock Chunk " + shape);
            });
        }

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            Mesh m;
            if (meshes.TryGetValue(key, out m) && m != null) return m;
            m = make();
            meshes[key] = m;
            return m;
        }

        static void Lathe(MeshBuilder mb, int sub, Vector2[] profile, int sides, int from = 0, int to = -1)
        {
            if (to < 0) to = profile.Length - 1;
            for (int i = from; i < to; i++)
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 p00 = Around(profile[i], a0), p01 = Around(profile[i], a1);
                    Vector3 p10 = Around(profile[i + 1], a0), p11 = Around(profile[i + 1], a1);
                    Vector3 c = (p00 + p11) * 0.5f; c.y = 0f;
                    Vector3 outward = c.sqrMagnitude > 1e-6f ? c : Vector3.up;
                    mb.Triangle(sub, p00, p10, p11, outward);
                    mb.Triangle(sub, p00, p11, p01, outward);
                }
        }

        static Vector3 Around(Vector2 p, float a) { return new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x); }

        /// <summary>A cylinder from 'from' to 'to' (branches, posts at an angle).</summary>
        static void Limb(MeshBuilder mb, int sub, Vector3 from, Vector3 to, float r0, float r1, int sides, bool cap = true)
        {
            Vector3 d = to - from;
            Matrix4x4 keep = mb.Transform;
            mb.Transform = keep * Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one);
            mb.Cylinder(sub, Vector3.zero, r0, r1, d.magnitude, sides, cap);
            mb.Transform = keep;
        }

        static float R(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        // ------------------------------------------------------------------ pieces

        static GameObject Build(Piece p)
        {
            switch (p)
            {
                case Piece.Piling: return BuildPiling();
                case Piece.PierWreck: return BuildPier();
                case Piece.Buoy: return BuildBuoy();
                case Piece.CoralMound: return BuildCoralMound();
                case Piece.CoralFan: return BuildCoralFan();
                case Piece.CoralRidge: return BuildCoralRidge();
                case Piece.Mast: return BuildMast();
                case Piece.Hull: return BuildHull();
                case Piece.Barrels: return BuildBarrels();
                case Piece.Floe: return BuildFloe();
                case Piece.Iceberg: return BuildIceberg();
                case Piece.SeaStack: return BuildSeaStack();
                case Piece.Crystal: return BuildCrystal();
                case Piece.Column: return BuildColumn();
                case Piece.BrokenColumn: return BuildBrokenColumn();
                case Piece.Lintel: return BuildLintel();
                case Piece.RuneGate: return BuildRuneGate();
                case Piece.Arch: return BuildArch();
                case Piece.Islet: case Piece.ReefIslet: case Piece.IceIslet: case Piece.BasaltIslet: case Piece.CrystalIslet: case Piece.DenIslet: return BuildIslet(p);
                case Piece.DenRock: return BuildDenRock();
                case Piece.Argonaut: return BuildArgonaut();
                case Piece.ArmTip: return BuildArmTip();
                case Piece.WrappedHull: return BuildWrappedHull();
                case Piece.Arm: return BuildArm();
                case Piece.SweepArm: return BuildSweepArm();
                case Piece.GraspArms: return BuildGraspArms();
                case Piece.ArmArch: return BuildArmArch();
            }
            return null;
        }

        // Three weathered posts lashed together, green with weed at the waterline, a lantern on the tallest.
        static GameObject BuildPiling()
        {
            CourseObstacle ob = Begin("Piling", 1.0f, 0f, -0.5f, 0.2f, 0.02f, false, 0.2f);
            Mesh mesh = Cached("Piling", () =>
            {
                var mb = new MeshBuilder(3) { SmoothGroup = 1, SmoothAngle = 50f };
                Vector3[] at = { new Vector3(0f, 0f, 0.28f), new Vector3(-0.3f, 0f, -0.2f), new Vector3(0.33f, 0f, -0.16f) };
                float[] h = { 3.1f, 2.3f, 2.7f };
                Vector3[] lean = { new Vector3(0.05f, 1f, 0.03f), new Vector3(-0.12f, 1f, -0.06f), new Vector3(0.1f, 1f, -0.08f) };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 top = at[i] + lean[i].normalized * h[i];
                    mb.SmoothGroup = 1 + i;
                    Limb(mb, 0, at[i], top, 0.21f, 0.17f, 9);
                    mb.SmoothGroup = 10 + i;
                    Limb(mb, 1, at[i] + Vector3.down * 0.1f, at[i] + lean[i].normalized * 0.95f, 0.235f, 0.2f, 9, false);
                }
                mb.SmoothGroup = 0;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = at[i] + Vector3.up * 1.35f, b = at[(i + 1) % 3] + Vector3.up * 1.4f;
                    mb.Beam(2, a, b, 0.07f, 0.07f);
                    mb.Beam(2, a + Vector3.up * 0.14f, b + Vector3.up * 0.12f, 0.06f, 0.06f);
                }
                mb.Beam(0, at[0] + new Vector3(0.05f, 2.85f, 0.03f), at[0] + new Vector3(0.75f, 2.95f, 0.05f), 0.08f, 0.08f);
                return mb.ToMesh("Course Piling");
            });
            Part(ob.visual, "Mesh", mesh, Driftwood, Algae, Stone("Rope", new Color(0.32f, 0.27f, 0.2f), NoAccent));
            MeshRenderer lamp = GlowPart(ob.visual, "Lantern", PropMeshes.Get(PropShape.Lantern), GoldLamp, new Vector3(0.78f, 2.62f, 0.33f), 0.42f);
            ob.warnGlows = new Renderer[] { lamp };
            Sphere(ob.gameObject, 0.95f, new Vector3(0f, 0.6f, 0f));
            return ob.gameObject;
        }

        // A broken length of pier: posts, sagging stringers and a deck with planks missing.
        static GameObject BuildPier()
        {
            CourseObstacle ob = Begin("Pier", 3.7f, 3.7f, -0.35f, 0.25f, 0.03f, false, 0.2f);
            Mesh mesh = Cached("Pier", () =>
            {
                var rng = new System.Random(77);
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 50f };
                float[] postX = { -3.2f, -0.9f, 1.4f, 3.3f };
                float[] postH = { 2.3f, 1.6f, 1.9f, 1.1f };
                for (int i = 0; i < postX.Length; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        mb.SmoothGroup = 1 + i * 2 + (s > 0 ? 1 : 0);
                        Limb(mb, 0, new Vector3(postX[i], -0.6f, s * 0.72f), new Vector3(postX[i] + R(rng, -0.08f, 0.08f), postH[i] - (s > 0 ? 0.25f : 0f), s * 0.74f), 0.16f, 0.13f, 8);
                    }
                mb.SmoothGroup = 0;
                float Deck(float x) { return Mathf.Lerp(0.95f, 0.15f, Mathf.InverseLerp(-3.6f, 3.6f, x)) + 0.12f * Mathf.Sin(x * 0.8f); }
                for (int s = -1; s <= 1; s += 2)
                    mb.Beam(0, new Vector3(-3.6f, Deck(-3.6f) - 0.12f, s * 0.68f), new Vector3(3.6f, Deck(3.6f) - 0.12f, s * 0.68f), 0.13f, 0.18f);
                for (float x = -3.45f; x < 3.45f; x += 0.43f)
                {
                    if (rng.NextDouble() < 0.18) continue;   // missing planks
                    float y = Deck(x);
                    Quaternion q = Quaternion.Euler(R(rng, -4f, 4f), R(rng, -7f, 7f), R(rng, -3f, 3f) - 6f);
                    float len = rng.NextDouble() < 0.15 ? R(rng, 0.8f, 1.2f) : 1.75f;
                    mb.ChamferBox(1, new Vector3(x, y, (1.75f - len) * 0.5f * (rng.NextDouble() < 0.5 ? 1f : -1f)), new Vector3(0.36f, 0.07f, len), 0.02f, q);
                }
                return mb.ToMesh("Course Pier");
            });
            Part(ob.visual, "Mesh", mesh, WreckWood, Solid("Planks", cutSrc, new Color(0.42f, 0.33f, 0.24f), NoAccent));
            MeshRenderer lamp = GlowPart(ob.visual, "Lantern", PropMeshes.Get(PropShape.Lantern), GoldLamp, new Vector3(-3.2f, 2.55f, -0.72f), 0.4f);
            ob.warnGlows = new Renderer[] { lamp };
            Box(ob.gameObject, new Vector3(0f, 0.45f, 0f), new Vector3(7.4f, 1.4f, 1.9f));
            return ob.gameObject;
        }

        // A red-and-white channel buoy with a little cage and a warning light on top.
        static GameObject BuildBuoy()
        {
            CourseObstacle ob = Begin("Buoy", 0.85f, 0f, -0.15f, 1f, 0.08f, true, 0.15f);
            Mesh mesh = Cached("Buoy", () =>
            {
                var mb = new MeshBuilder(3) { SmoothGroup = 1, SmoothAngle = 60f };
                Vector2[] body = { new Vector2(0.001f, -0.7f), new Vector2(0.5f, -0.55f), new Vector2(0.66f, -0.2f), new Vector2(0.68f, 0.05f), new Vector2(0.62f, 0.3f), new Vector2(0.44f, 0.5f), new Vector2(0.18f, 0.62f), new Vector2(0.001f, 0.64f) };
                Lathe(mb, 0, body, 16, 0, 3);
                mb.SmoothGroup = 2;
                Lathe(mb, 1, body, 16, 3, 5);
                mb.SmoothGroup = 3;
                Lathe(mb, 0, body, 16, 5, 7);
                mb.SmoothGroup = 0;
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    mb.Beam(2, new Vector3(Mathf.Cos(a) * 0.3f, 0.55f, Mathf.Sin(a) * 0.3f), new Vector3(Mathf.Cos(a) * 0.12f, 1.55f, Mathf.Sin(a) * 0.12f), 0.05f, 0.05f);
                }
                mb.Cylinder(2, new Vector3(0f, 1.5f, 0f), 0.2f, 0.2f, 0.06f, 10, true, true);
                return mb.ToMesh("Course Buoy");
            });
            Part(ob.visual, "Mesh", mesh, Stone("BuoyRed", new Color(0.72f, 0.17f, 0.19f), NoAccent), Stone("BuoyWhite", new Color(0.86f, 0.84f, 0.8f), NoAccent), Iron);
            MeshRenderer light = GlowPart(ob.visual, "Light", PropMeshes.Get(PropShape.Crystal), PropLook.Shared(new Color(2.6f, 0.7f, 0.5f), 1.6f, 0.6f), new Vector3(0f, 1.82f, 0f), 0.42f);
            ob.warnGlows = new Renderer[] { light };
            Sphere(ob.gameObject, 0.8f, new Vector3(0f, 0.3f, 0f));
            return ob.gameObject;
        }

        static Mesh PolypMesh(int seed, int count, System.Func<System.Random, Vector3> where)
        {
            var rng = new System.Random(seed);
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
            for (int i = 0; i < count; i++)
            {
                mb.SmoothGroup = 1 + i;
                ProcMesh.Icosphere(mb, 0, where(rng), R(rng, 0.08f, 0.15f), 1, seed + i, 0.1f);
            }
            return mb.ToMesh("Course Polyps " + seed);
        }

        // A low brain-coral dome with tube sponges and glowing polyps.
        static GameObject BuildCoralMound()
        {
            CourseObstacle ob = Begin("Coral Mound", 1.35f, 0f, -0.45f, 0.3f, 0.03f, false, 0.2f);
            Mesh mesh = Cached("CoralMound", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 70f };
                ProcMesh.Icosphere(mb, 0, new Vector3(0f, 0.2f, 0f), 1.15f, 2, 41, 0.32f, new Vector3(1.25f, 0.72f, 1.15f));
                var rng = new System.Random(5);
                for (int i = 0; i < 5; i++)
                {
                    float a = R(rng, 0f, 6.28f), d = R(rng, 0.2f, 0.75f);
                    Vector3 b = new Vector3(Mathf.Cos(a) * d, 0.75f - d * 0.35f, Mathf.Sin(a) * d);
                    mb.SmoothGroup = 2 + i;
                    Limb(mb, 1, b, b + new Vector3(R(rng, -0.15f, 0.15f), R(rng, 0.35f, 0.7f), R(rng, -0.15f, 0.15f)), 0.13f, 0.1f, 8, false);
                }
                return mb.ToMesh("Course CoralMound");
            });
            Part(ob.visual, "Mesh", mesh, Stone("Coral", new Color(0.62f, 0.3f, 0.4f), NoAccent, new Color(0.07f, 0.02f, 0.05f)),
                 Stone("Sponge", new Color(0.45f, 0.24f, 0.56f), NoAccent, new Color(0.05f, 0.02f, 0.08f)));
            Mesh polyps = Cached("MoundPolyps", () => PolypMesh(300, 14, rng =>
            {
                float a = R(rng, 0f, 6.28f), d = R(rng, 0.2f, 1.25f);
                return new Vector3(Mathf.Cos(a) * d, 0.95f - d * d * 0.42f, Mathf.Sin(a) * d * 0.95f);
            }));
            GlowPart(ob.visual, "Polyps", polyps, Lamp("Polyp", new Color(0.9f, 0.45f, 1f), Polyp), Vector3.zero);
            Sphere(ob.gameObject, 1.3f, new Vector3(0f, 0.35f, 0f));
            return ob.gameObject;
        }

        static void Branch(MeshBuilder mb, int sub, System.Random rng, List<Vector3> tips, Vector3 at, Vector3 dir, float len, float r, int depth, ref int group)
        {
            Vector3 end = at + dir * len;
            mb.SmoothGroup = ++group;
            Limb(mb, sub, at, end, r, r * 0.72f, 6, depth == 0);
            if (depth == 0) { tips.Add(end); return; }
            int n = depth >= 2 ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 360f / n + R(rng, -30f, 30f), Vector3.up) * Vector3.right;
                Vector3 d = (dir + side * R(rng, 0.45f, 0.8f)).normalized;
                Branch(mb, sub, rng, tips, end, d, len * R(rng, 0.62f, 0.8f), r * 0.7f, depth - 1, ref group);
            }
        }

        // A branching coral tree on a rocky foot, each tip lit.
        static GameObject BuildCoralFan()
        {
            CourseObstacle ob = Begin("Coral Fan", 1.15f, 0f, -0.4f, 0.3f, 0.03f, false, 0.2f);
            List<Vector3> tips = new List<Vector3>();
            Mesh mesh = Cached("CoralFan", () =>
            {
                var rng = new System.Random(12);
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 70f };
                int group = 0;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 at = new Vector3(R(rng, -0.4f, 0.4f), -0.2f, R(rng, -0.4f, 0.4f));
                    Branch(mb, 0, rng, tips, at, (Vector3.up + new Vector3(R(rng, -0.3f, 0.3f), 0f, R(rng, -0.3f, 0.3f))).normalized, R(rng, 0.9f, 1.2f), 0.16f, 2, ref group);
                }
                mb.SmoothGroup = ++group;
                ProcMesh.Icosphere(mb, 1, new Vector3(0f, -0.1f, 0f), 0.75f, 1, 9, 0.35f, new Vector3(1.3f, 0.55f, 1.2f));
                return mb.ToMesh("Course CoralFan");
            });
            Part(ob.visual, "Mesh", mesh, Stone("Fan", new Color(0.55f, 0.2f, 0.48f), NoAccent, new Color(0.08f, 0.02f, 0.07f)), Stone("ReefRock", new Color(0.2f, 0.24f, 0.3f), NoAccent));
            List<Vector3> found = tips;
            Mesh glow = Cached("FanTips", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1 };
                int i = 0;
                foreach (Vector3 t in found) { mb.SmoothGroup = 1 + i; ProcMesh.Icosphere(mb, 0, t, 0.13f, 1, 700 + i++, 0.05f); }
                return mb.ToMesh("Course FanTips");
            });
            GlowPart(ob.visual, "Tips", glow, Lamp("FanTip", new Color(1f, 0.55f, 0.85f), new Color(2.2f, 0.9f, 1.7f)), Vector3.zero);
            Sphere(ob.gameObject, 1.1f, new Vector3(0f, 0.6f, 0f));
            return ob.gameObject;
        }

        // A long coral ridge with a few coral trees growing on its back.
        static GameObject BuildCoralRidge()
        {
            CourseObstacle ob = Begin("Coral Ridge", 2.9f, 2.9f, -0.45f, 0.3f, 0.03f, false, 0.2f);
            List<Vector3> tips = new List<Vector3>();
            Mesh mesh = Cached("CoralRidge", () =>
            {
                var rng = new System.Random(31);
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 70f };
                ProcMesh.Icosphere(mb, 0, new Vector3(0f, 0.1f, 0f), 1f, 2, 57, 0.35f, new Vector3(2.85f, 0.62f, 0.95f));
                int group = 1;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 at = new Vector3(-2f + k * 1.3f + R(rng, -0.3f, 0.3f), 0.5f, R(rng, -0.25f, 0.25f));
                    Branch(mb, 1, rng, tips, at, (Vector3.up + new Vector3(R(rng, -0.3f, 0.3f), 0f, R(rng, -0.2f, 0.2f))).normalized, R(rng, 0.55f, 0.85f), 0.11f, 1, ref group);
                }
                return mb.ToMesh("Course CoralRidge");
            });
            Part(ob.visual, "Mesh", mesh, Stone("Coral", new Color(0.62f, 0.3f, 0.4f), NoAccent, new Color(0.07f, 0.02f, 0.05f)), Stone("Fan", new Color(0.55f, 0.2f, 0.48f), NoAccent, new Color(0.08f, 0.02f, 0.07f)));
            List<Vector3> found = tips;
            Mesh glow = Cached("RidgeGlow", () =>
            {
                var rng = new System.Random(91);
                var mb = new MeshBuilder(1);
                int i = 0;
                foreach (Vector3 t in found) { mb.SmoothGroup = 1 + i; ProcMesh.Icosphere(mb, 0, t, 0.12f, 1, 800 + i++, 0.05f); }
                for (int k = 0; k < 12; k++)
                {
                    float x = R(rng, -2.5f, 2.5f);
                    mb.SmoothGroup = 50 + k;
                    ProcMesh.Icosphere(mb, 0, new Vector3(x, 0.62f - Mathf.Abs(x) * 0.12f, R(rng, -0.55f, 0.55f)), R(rng, 0.08f, 0.13f), 1, 900 + k, 0.1f);
                }
                return mb.ToMesh("Course RidgeGlow");
            });
            GlowPart(ob.visual, "Polyps", glow, Lamp("Polyp", new Color(0.9f, 0.45f, 1f), Polyp), Vector3.zero);
            CapsuleCollider c = ob.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 0; c.radius = 0.9f; c.height = 5.8f; c.center = new Vector3(0f, 0.3f, 0f); c.isTrigger = true;
            return ob.gameObject;
        }

        // A broken mast on a lump of wreck, a yard with a torn sail and a lantern swinging from it.
        // Topples toward +X (the course turns it to fall where it wants).
        static GameObject BuildMast()
        {
            CourseObstacle ob = Begin("Mast", 0.75f, 0f, -0.45f, 0.2f, 0.02f, false, 0.25f);
            ob.fallLength = 6.2f;
            Mesh mesh = Cached("Mast", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 55f };
                mb.ChamferBox(0, new Vector3(0f, -0.1f, 0f), new Vector3(1.5f, 0.9f, 1.1f), 0.12f, Quaternion.Euler(8f, 20f, -6f));
                mb.SmoothGroup = 2;
                mb.Cylinder(0, new Vector3(0f, 0.2f, 0f), 0.22f, 0.15f, 6.1f, 10, true);
                mb.SmoothGroup = 0;
                mb.Beam(0, new Vector3(0.05f, 4.5f, -1.55f), new Vector3(0.05f, 4.62f, 1.6f), 0.13f, 0.13f);
                mb.Beam(0, new Vector3(0f, 6.15f, 0f), new Vector3(0f, 0.9f, -0.95f), 0.035f, 0.035f);   // a stay
                // Torn sail hanging from the yard.
                float[] bottom = { 2.4f, 2.0f, 2.7f, 1.9f, 2.5f, 2.2f, 2.9f };
                for (int i = 0; i < bottom.Length - 1; i++)
                {
                    float z0 = Mathf.Lerp(-1.45f, 1.5f, i / (float)(bottom.Length - 1)), z1 = Mathf.Lerp(-1.45f, 1.5f, (i + 1) / (float)(bottom.Length - 1));
                    float belly0 = 0.18f * Mathf.Sin(i / (float)(bottom.Length - 1) * Mathf.PI), belly1 = 0.18f * Mathf.Sin((i + 1) / (float)(bottom.Length - 1) * Mathf.PI);
                    mb.QuadTwoSided(1, new Vector3(0.12f, 4.45f, z0), new Vector3(0.12f + belly0 * 1.6f, bottom[i], z0), new Vector3(0.12f + belly1 * 1.6f, bottom[i + 1], z1), new Vector3(0.12f, 4.45f, z1));
                }
                return mb.ToMesh("Course Mast");
            });
            Part(ob.visual, "Mesh", mesh, WreckWood, Lamp("Sail", new Color(0.78f, 0.68f, 0.52f), new Color(0.16f, 0.09f, 0.04f)));
            MeshRenderer lamp = GlowPart(ob.visual, "Lantern", PropMeshes.Get(PropShape.Lantern), GoldLamp, new Vector3(0.05f, 4.1f, 1.55f), 0.38f);
            ob.warnGlows = new Renderer[] { lamp };
            CapsuleCollider stand = Child(ob.transform, "Stand").AddComponent<CapsuleCollider>();
            stand.direction = 1; stand.radius = 0.72f; stand.height = 6f; stand.center = new Vector3(0f, 2.4f, 0f); stand.isTrigger = true;
            BoxCollider fallen = Child(ob.transform, "Fallen").AddComponent<BoxCollider>();
            fallen.center = new Vector3(ob.fallLength * 0.5f, 0.3f, 0f); fallen.size = new Vector3(ob.fallLength, 1.1f, 1.4f); fallen.isTrigger = true; fallen.enabled = false;
            ob.standCollider = stand; ob.fallenCollider = fallen;
            return ob.gameObject;
        }

        // Half a ship, rolled on its side and settling: planked shell, ribs at the broken end, glowing barnacles.
        static GameObject BuildHull()
        {
            CourseObstacle ob = Begin("Hull", 4.1f, 4.1f, -0.55f, 0.25f, 0.03f, false, 0.2f);
            Mesh mesh = Cached("Hull", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 50f };
                mb.Transform = Matrix4x4.TRS(new Vector3(0f, 0.1f, 0f), Quaternion.Euler(26f, 0f, 3f), Vector3.one);
                const int rings = 12, around = 10;
                Vector3 P(int i, int k)
                {
                    float x = Mathf.Lerp(-4f, 4f, i / (float)rings);
                    float bow = Mathf.Clamp01((x - 1.6f) / 2.4f);
                    float w = 1.35f * (1f - bow * bow * 0.92f);
                    float th = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, k / (float)around);
                    return new Vector3(x, -0.95f * Mathf.Cos(th) * (1f - bow * 0.3f) + 0.35f + bow * bow * 0.6f, Mathf.Sin(th) * w);
                }
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < around; k++)
                    {
                        Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, k + 1), d = P(i, k + 1);
                        Vector3 mid = (a + c) * 0.5f;
                        Vector3 outward = new Vector3(0f, mid.y - 0.35f, mid.z);
                        mb.SmoothGroup = 1;
                        mb.Quad(0, a, b, c, d, outward);
                        mb.SmoothGroup = 2;
                        mb.Quad(1, a, d, c, b, -outward);
                    }
                mb.SmoothGroup = 0;
                // Gunwale rails and ribs sticking out of the broken end.
                for (int s = 0; s <= around; s += around)
                    for (int i = 0; i < rings; i++) mb.Beam(0, P(i, s), P(i + 1, s), 0.16f, 0.16f);
                for (int r = 0; r < 3; r++)
                {
                    int i = r;
                    for (int k = 0; k < around; k++) mb.Beam(1, P(i, k) + Vector3.left * 0.05f, P(i, k + 1) + Vector3.left * 0.05f, 0.12f, 0.12f);
                    mb.Beam(1, P(i, around), P(i, around) + new Vector3(-0.1f, 0.55f, 0.15f), 0.11f, 0.11f);
                }
                return mb.ToMesh("Course Hull");
            });
            Part(ob.visual, "Mesh", mesh, WreckWood, Solid("HullInside", barkSrc, new Color(0.17f, 0.12f, 0.1f), NoAccent));
            Mesh barnacles = Cached("Barnacles", () => PolypMesh(410, 16, rng =>
            {
                float x = R(rng, -3.6f, 3f), th = R(rng, -1.2f, -0.3f);
                Vector3 local = new Vector3(x, -0.95f * Mathf.Cos(th) + 0.4f, Mathf.Sin(th) * 1.4f);
                return Quaternion.Euler(26f, 0f, 3f) * local + new Vector3(0f, 0.1f, 0f);
            }));
            GlowPart(ob.visual, "Barnacles", barnacles, Lamp("Barnacle", new Color(0.9f, 0.45f, 0.4f), new Color(1.6f, 0.5f, 0.4f)), Vector3.zero);
            Box(ob.gameObject, new Vector3(-0.1f, 0.35f, 0f), new Vector3(8.2f, 1.6f, 2.6f));
            return ob.gameObject;
        }

        // Three barrels bobbing together, one upright with a candle lantern on its lid.
        static GameObject BuildBarrels()
        {
            CourseObstacle ob = Begin("Barrels", 1.05f, 0f, -0.15f, 1f, 0.07f, true, 0.15f);
            Mesh mesh = Cached("Barrels", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 60f };
                Vector2[] barrel = { new Vector2(0.001f, -0.5f), new Vector2(0.34f, -0.5f), new Vector2(0.41f, -0.25f), new Vector2(0.43f, 0f), new Vector2(0.41f, 0.25f), new Vector2(0.34f, 0.5f), new Vector2(0.001f, 0.5f) };
                Matrix4x4[] where =
                {
                    Matrix4x4.TRS(new Vector3(-0.45f, 0f, 0.35f), Quaternion.Euler(0f, 25f, 90f), Vector3.one),
                    Matrix4x4.TRS(new Vector3(0.5f, -0.05f, -0.25f), Quaternion.Euler(0f, -40f, 88f), Vector3.one),
                    Matrix4x4.TRS(new Vector3(0.2f, 0.15f, 0.5f), Quaternion.Euler(6f, 0f, -4f), Vector3.one),
                };
                for (int i = 0; i < where.Length; i++)
                {
                    mb.Transform = where[i];
                    mb.SmoothGroup = 1 + i * 3;
                    Lathe(mb, 0, barrel, 14);
                    for (int b = -1; b <= 1; b += 2)
                    {
                        mb.SmoothGroup = 2 + i * 3 + (b > 0 ? 1 : 0);
                        mb.Cylinder(1, new Vector3(0f, b * 0.3f - 0.03f, 0f), 0.425f, 0.425f, 0.07f, 14, false);
                    }
                }
                return mb.ToMesh("Course Barrels");
            });
            Part(ob.visual, "Mesh", mesh, Solid("Staves", barkSrc, new Color(0.4f, 0.27f, 0.17f), NoAccent), Iron);
            MeshRenderer lamp = GlowPart(ob.visual, "Lantern", PropMeshes.Get(PropShape.Lantern), GoldLamp, new Vector3(0.2f, 0.85f, 0.5f), 0.36f);
            ob.warnGlows = new Renderer[] { lamp };
            Sphere(ob.gameObject, 1.0f, new Vector3(0f, 0.15f, 0f));
            return ob.gameObject;
        }

        // A drifting slab of sea ice: snowy top, bevelled blue edges, a few chunks on top.
        static GameObject BuildFloe()
        {
            CourseObstacle ob = Begin("Floe", 2.7f, 2.7f, -0.05f, 1f, 0.04f, true, 0.2f);
            Mesh mesh = Cached("Floe", () =>
            {
                var rng = new System.Random(18);
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                const int n = 12;
                var outer = new Vector3[n]; var rim = new Vector3[n]; var bottom = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    float k = R(rng, 0.82f, 1.04f);
                    Vector3 d = new Vector3(Mathf.Cos(a) * 2.65f * k, 0f, Mathf.Sin(a) * 1.75f * k);
                    outer[i] = d + Vector3.up * 0.18f;
                    rim[i] = d * 0.93f + Vector3.up * 0.3f;
                    bottom[i] = d * 0.9f + Vector3.down * 0.45f;
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Vector3 o = (outer[i] + outer[j]) * 0.5f; o.y = 0f;
                    mb.Accent = 1f;
                    mb.Triangle(0, new Vector3(0f, 0.32f, 0f), rim[i], rim[j], Vector3.up);
                    mb.Accent = 0.35f;
                    mb.Quad(0, rim[i], outer[i], outer[j], rim[j], o + Vector3.up);
                    mb.Accent = 0f;
                    mb.Quad(0, outer[i], bottom[i], bottom[j], outer[j], o);
                }
                for (int c = 0; c < 3; c++)
                {
                    mb.Accent = 0.8f;
                    mb.SmoothGroup = 0;
                    ProcMesh.Icosphere(mb, 0, new Vector3(R(rng, -1.4f, 1.4f), 0.4f, R(rng, -0.8f, 0.8f)), R(rng, 0.25f, 0.45f), 0, 60 + c, 0.3f, new Vector3(1.2f, 0.7f, 1f));
                }
                return mb.ToMesh("Course Floe");
            });
            Part(ob.visual, "Mesh", mesh, Ice);
            CapsuleCollider c2 = ob.gameObject.AddComponent<CapsuleCollider>();
            c2.direction = 0; c2.radius = 1.5f; c2.height = 5.4f; c2.center = new Vector3(0f, 0.1f, 0f); c2.isTrigger = true;
            return ob.gameObject;
        }

        // A faceted iceberg with pale glowing shards breaking out of its sides.
        static GameObject BuildIceberg()
        {
            CourseObstacle ob = Begin("Iceberg", 1.75f, 0f, -0.5f, 0.3f, 0.03f, false, 0.25f);
            Mesh mesh = Cached("Iceberg", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                mb.Accent = 0.25f;
                ProcMesh.Icosphere(mb, 0, new Vector3(0f, 0.6f, 0f), 1.45f, 1, 23, 0.4f, new Vector3(1.22f, 1.75f, 1.12f));
                mb.Accent = 0.9f;
                ProcMesh.Icosphere(mb, 0, new Vector3(0.55f, 2.25f, -0.2f), 0.6f, 1, 29, 0.35f, new Vector3(0.9f, 1.5f, 0.9f));
                mb.Accent = 0.1f;
                ProcMesh.Icosphere(mb, 0, new Vector3(-1.05f, 0.1f, 0.35f), 0.8f, 1, 37, 0.35f, new Vector3(1.2f, 0.7f, 1.1f));
                return mb.ToMesh("Course Iceberg");
            });
            Part(ob.visual, "Mesh", mesh, Ice);
            Mesh shards = Cached("IceShards", () =>
            {
                var rng = new System.Random(4);
                var mb = new MeshBuilder(1);
                for (int i = 0; i < 6; i++)
                {
                    float a = R(rng, 0f, 6.28f);
                    Vector3 b = new Vector3(Mathf.Cos(a) * 1.15f, R(rng, 0.2f, 1.7f), Mathf.Sin(a) * 1.05f);
                    Vector3 dir = (new Vector3(Mathf.Cos(a), R(rng, 0.4f, 1.1f), Mathf.Sin(a))).normalized;
                    mb.Transform = Matrix4x4.TRS(b, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one * R(rng, 0.5f, 0.9f));
                    mb.Cylinder(0, Vector3.zero, 0.16f, 0.13f, 0.5f, 6, false);
                    mb.Cylinder(0, Vector3.up * 0.5f, 0.13f, 0f, 0.28f, 6, false);
                }
                return mb.ToMesh("Course IceShards");
            });
            GlowPart(ob.visual, "Shards", shards, Lamp("IceShard", new Color(0.7f, 0.9f, 1f), IceGlow), Vector3.zero);
            Sphere(ob.gameObject, 1.7f, new Vector3(0f, 0.55f, 0f));
            return ob.gameObject;
        }

        // A cluster of hexagonal basalt columns, weed on the tops, coral barnacles at the waterline.
        static GameObject BuildSeaStack()
        {
            CourseObstacle ob = Begin("Sea Stack", 1.45f, 0f, -0.55f, 0.2f, 0.02f, false, 0.25f);
            Mesh mesh = Cached("SeaStack", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                Vector4[] cols = { new Vector4(0f, 0f, 4.3f, 0.6f), new Vector4(0.95f, 0.3f, 3.1f, 0.55f), new Vector4(-0.85f, 0.45f, 2.4f, 0.52f),
                                   new Vector4(0.25f, -0.95f, 3.7f, 0.55f), new Vector4(-0.65f, -0.65f, 1.7f, 0.5f), new Vector4(1.0f, -0.65f, 1.25f, 0.45f), new Vector4(-0.2f, 1.0f, 1.5f, 0.45f) };
                foreach (Vector4 c in cols)
                {
                    mb.Accent = 0f;
                    mb.Cylinder(0, new Vector3(c.x, -0.8f, c.y), c.w, c.w * 0.94f, c.z, 6, false, false, 0f);
                    mb.Accent = 1f;
                    mb.Cylinder(0, new Vector3(c.x, -0.8f + c.z, c.y), c.w * 0.94f, c.w * 0.8f, 0.12f, 6, true, false, 0f);
                }
                return mb.ToMesh("Course SeaStack");
            });
            Part(ob.visual, "Mesh", mesh, Stone("Basalt", new Color(0.17f, 0.17f, 0.22f), new Color(0.2f, 0.38f, 0.37f)));
            Mesh barnacles = Cached("StackBarnacles", () => PolypMesh(520, 12, rng =>
            {
                float a = R(rng, 0f, 6.28f);
                return new Vector3(Mathf.Cos(a) * 1.25f, R(rng, -0.1f, 0.6f), Mathf.Sin(a) * 1.15f);
            }));
            GlowPart(ob.visual, "Barnacles", barnacles, Lamp("Barnacle", new Color(0.9f, 0.45f, 0.4f), new Color(1.6f, 0.5f, 0.4f)), Vector3.zero);
            Sphere(ob.gameObject, 1.4f, new Vector3(0f, 0.6f, 0f));
            return ob.gameObject;
        }

        // Glowing violet crystals bursting out of a dark rock, with a soft aura.
        static GameObject BuildCrystal()
        {
            CourseObstacle ob = Begin("Crystal", 1.2f, 0f, -0.45f, 0.3f, 0.03f, false, 0.25f);
            Mesh rock = Cached("CrystalRock", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 70f };
                ProcMesh.Icosphere(mb, 0, new Vector3(0f, -0.05f, 0f), 0.85f, 2, 71, 0.35f, new Vector3(1.3f, 0.55f, 1.2f));
                return mb.ToMesh("Course CrystalRock");
            });
            Part(ob.visual, "Mesh", rock, Stone("DeepRock", new Color(0.14f, 0.13f, 0.2f), NoAccent));
            Mesh crystals = Cached("Crystals", () =>
            {
                var rng = new System.Random(8);
                var mb = new MeshBuilder(1);
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * 6.28f + R(rng, -0.3f, 0.3f);
                    float tilt = i == 0 ? 4f : R(rng, 14f, 38f);
                    float h = i == 0 ? 2.5f : R(rng, 0.9f, 1.9f), r = i == 0 ? 0.36f : R(rng, 0.17f, 0.3f);
                    Vector3 b = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.4f);
                    Quaternion q = Quaternion.AngleAxis(tilt, new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                    mb.Transform = Matrix4x4.TRS(b, q, Vector3.one);
                    mb.Cylinder(0, Vector3.zero, r, r * 0.95f, h, 6, false);
                    mb.Cylinder(0, Vector3.up * h, r * 0.95f, 0f, r * 1.6f, 6, false);
                }
                return mb.ToMesh("Course Crystals");
            });
            GlowPart(ob.visual, "Crystals", crystals, Lamp("Crystal", new Color(0.75f, 0.5f, 1f), CrystalGlow), Vector3.zero);
            MeshRenderer aura = GlowPart(ob.visual, "Aura", crystals, PropLook.Shared(new Color(0.55f, 0.28f, 1.1f), 0.25f, 1.4f), new Vector3(0f, -0.05f, 0f), 1.12f);
            ob.warnGlows = new Renderer[] { aura };
            Sphere(ob.gameObject, 1.15f, new Vector3(0f, 0.5f, 0f));
            return ob.gameObject;
        }

        // ---- islands ----

        /// <summary>The height of a mesh's top surface at (x, z): the highest vertex nearby.</summary>
        static float TopY(Mesh mesh, float x, float z, float near = 0.45f)
        {
            float best = -1f;
            foreach (Vector3 v in mesh.vertices)
                if (Mathf.Abs(v.x - x) < near && Mathf.Abs(v.z - z) < near && v.y > best) best = v.y;
            return best;
        }

        static Mesh SurfaceDots(string key, Mesh rock, int count, float sizeMin, float sizeMax, int seed)
        {
            return Cached(key, () =>
            {
                var rng = new System.Random(seed);
                var mb = new MeshBuilder(1);
                Bounds b = rock.bounds;
                for (int i = 0, placed = 0; i < count * 6 && placed < count; i++)
                {
                    float a = R(rng, 0f, 6.28f), t = Mathf.Sqrt(R(rng, 0.05f, 0.85f));
                    float x = Mathf.Cos(a) * b.extents.x * t, z = Mathf.Sin(a) * b.extents.z * t;
                    float y = TopY(rock, x, z, 0.3f);
                    if (y < 0.15f) continue;
                    mb.SmoothGroup = 1 + placed;
                    ProcMesh.Icosphere(mb, 0, new Vector3(x, y + 0.02f, z), R(rng, sizeMin, sizeMax), 1, seed + i, 0.15f);
                    placed++;
                }
                return mb.ToMesh("Course Dots " + key);
            });
        }

        // A little stone lantern of the kind left on rocks to guide boats home: a lit firebox under a roof.
        static Mesh StoneLanternMesh
        {
            get
            {
                return Cached("StoneLantern", () =>
                {
                    var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                    mb.Accent = 0.6f;
                    mb.Cylinder(0, Vector3.zero, 0.3f, 0.24f, 0.14f, 6, true);
                    mb.Accent = 0.3f;
                    mb.Cylinder(0, new Vector3(0f, 0.14f, 0f), 0.09f, 0.08f, 0.42f, 6, true);
                    mb.ChamferBox(0, new Vector3(0f, 0.6f, 0f), new Vector3(0.42f, 0.06f, 0.42f), 0.02f);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        mb.Box(0, new Vector3(Mathf.Cos(a) * 0.17f, 0.78f, Mathf.Sin(a) * 0.17f), new Vector3(0.05f, 0.32f, 0.05f));
                    }
                    mb.Accent = 0.8f;
                    mb.Cylinder(0, new Vector3(0f, 0.94f, 0f), 0.4f, 0.0f, 0.3f, 4, false, true, 45f);
                    return mb.ToMesh("Course StoneLantern");
                });
            }
        }

        // A rocky islet with two smaller rocks at its foot, dressed for its zone: moss, lichen and a stone
        // lantern; a coral crust; snow and ice shards; basalt columns; or a crown of crystals.
        static GameObject BuildIslet(Piece p)
        {
            CourseObstacle ob = Begin(p.ToString(), 3.0f, 0f, -0.55f, 0.15f, 0.015f, false, 0.25f);
            ob.stands = true;
            int seed = 5000 + (int)p * 17;
            Mesh main = Cached("IsletMain" + p, () => ProcMesh.Rock(seed, 2.2f, 0.42f, new Vector3(1.35f, 0.75f, 1.12f), 3));
            Mesh side = Cached("IsletSide" + p, () => ProcMesh.Rock(seed + 3, 0.95f, 0.4f, new Vector3(1.2f, 0.85f, 1.1f), 2));
            Material m;
            switch (p)
            {
                case Piece.ReefIslet: m = Stone("ReefIslet", new Color(0.46f, 0.25f, 0.34f), new Color(0.74f, 0.4f, 0.5f), new Color(0.05f, 0.015f, 0.04f)); break;
                case Piece.IceIslet: m = Ice; break;
                case Piece.BasaltIslet: m = Stone("BasaltIslet", new Color(0.17f, 0.17f, 0.22f), new Color(0.2f, 0.38f, 0.37f)); break;
                case Piece.CrystalIslet: m = Stone("CrystalIslet", new Color(0.16f, 0.15f, 0.23f), new Color(0.3f, 0.24f, 0.45f)); break;
                case Piece.DenIslet: m = DenStone; break;
                default: m = Stone("Islet", new Color(0.31f, 0.3f, 0.34f), new Color(0.2f, 0.34f, 0.26f)); break;
            }
            Part(ob.visual, "Mesh", main, m);
            MeshRenderer a = Part(ob.visual, "Rock A", side, m);
            a.transform.localPosition = new Vector3(2.35f, -0.2f, 0.95f);
            MeshRenderer b = Part(ob.visual, "Rock B", side, m);
            b.transform.localPosition = new Vector3(-2.1f, -0.3f, -1.05f);
            b.transform.localRotation = Quaternion.Euler(0f, 125f, 0f);
            b.transform.localScale = Vector3.one * 0.72f;
            float top = Mathf.Max(0.5f, TopY(main, 0.35f, -0.2f, 0.4f));

            switch (p)
            {
                case Piece.ReefIslet:
                    GlowPart(ob.visual, "Polyps", SurfaceDots("ReefDots", main, 30, 0.07f, 0.14f, 61), Lamp("Polyp", new Color(0.9f, 0.45f, 1f), Polyp), Vector3.zero);
                    Mesh fan = Template(Piece.CoralFan) != null ? Cached("CoralFan", () => null) : null;
                    if (fan != null)
                    {
                        MeshRenderer f = Part(ob.visual, "Fan", fan, Stone("Fan", new Color(0.55f, 0.2f, 0.48f), NoAccent, new Color(0.08f, 0.02f, 0.07f)), Stone("ReefRock", new Color(0.2f, 0.24f, 0.3f), NoAccent));
                        f.transform.localPosition = new Vector3(-0.6f, top - 0.15f, 0.4f);
                        f.transform.localScale = Vector3.one * 0.75f;
                        Mesh tips = Cached("FanTips", () => null);
                        if (tips != null) GlowPart(f.transform, "Tips", tips, Lamp("FanTip", new Color(1f, 0.55f, 0.85f), new Color(2.2f, 0.9f, 1.7f)), Vector3.zero);
                    }
                    break;
                case Piece.IceIslet:
                    Template(Piece.Iceberg);
                    Mesh berg = Cached("Iceberg", () => null), shards = Cached("IceShards", () => null);
                    if (berg != null)
                    {
                        MeshRenderer peak = Part(ob.visual, "Peak", berg, Ice);
                        peak.transform.localPosition = new Vector3(-0.4f, top - 0.75f, 0.2f);
                        peak.transform.localScale = Vector3.one * 0.6f;
                        if (shards != null) GlowPart(peak.transform, "Shards", shards, Lamp("IceShard", new Color(0.7f, 0.9f, 1f), IceGlow), Vector3.zero);
                    }
                    break;
                case Piece.BasaltIslet:
                    Template(Piece.SeaStack);
                    Mesh stack = Cached("SeaStack", () => null);
                    if (stack != null)
                    {
                        MeshRenderer st = Part(ob.visual, "Columns", stack, m);
                        st.transform.localPosition = new Vector3(0.5f, top - 0.2f, -0.3f);
                        st.transform.localScale = new Vector3(0.6f, 0.45f, 0.6f);
                    }
                    GlowPart(ob.visual, "Barnacles", SurfaceDots("BasaltDots", main, 14, 0.06f, 0.11f, 83), Lamp("Barnacle", new Color(0.9f, 0.45f, 0.4f), new Color(1.6f, 0.5f, 0.4f)), Vector3.zero);
                    break;
                case Piece.CrystalIslet:
                    Template(Piece.Crystal);
                    Mesh crystals = Cached("Crystals", () => null);
                    if (crystals != null)
                    {
                        GlowPart(ob.visual, "Crystals", crystals, Lamp("Crystal", new Color(0.75f, 0.5f, 1f), CrystalGlow), new Vector3(0.3f, top - 0.25f, -0.2f), 0.85f);
                        MeshRenderer aura = GlowPart(ob.visual, "Aura", crystals, PropLook.Shared(new Color(0.55f, 0.28f, 1.1f), 0.25f, 1.4f), new Vector3(0.3f, top - 0.3f, -0.2f), 0.95f);
                        ob.warnGlows = new Renderer[] { aura };
                    }
                    break;
                case Piece.DenIslet:
                    DressRock(ob, main, 47, 30, 1.6f);
                    DressDen(ob, main, 47, 0.5f, 1.05f, 0.95f);
                    break;
                default:
                    GlowPart(ob.visual, "Lichen", SurfaceDots("IsletDots", main, 12, 0.06f, 0.11f, 47), Lamp("Barnacle", new Color(0.9f, 0.45f, 0.4f), new Color(1.6f, 0.5f, 0.4f)), Vector3.zero);
                    MeshRenderer lantern = Part(ob.visual, "Stone Lantern", StoneLanternMesh, TempleStone);
                    lantern.transform.localPosition = new Vector3(0.35f, top - 0.08f, -0.2f);
                    lantern.transform.localRotation = Quaternion.Euler(R(new System.Random(seed), -5f, 5f), 20f, 3f);
                    GlowPart(lantern.transform, "Flame", PropMeshes.Get(PropShape.Lotus), GoldLamp, new Vector3(0f, 0.72f, 0f), 0.26f);
                    ob.extras = new[] { lantern.gameObject };
                    ob.extraChance = 0.2f;
                    break;
            }
            ob.sizeJitter = 0.12f;
            CapsuleCollider c = ob.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 0; c.radius = 2.25f; c.height = 6f; c.center = new Vector3(0f, 0.4f, 0f); c.isTrigger = true;
            return ob.gameObject;
        }

        // ---- the sunken temple ----

        static Mesh ColumnMesh(float height)
        {
            return Cached("Column" + height, () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 35f };
                mb.Accent = 0.9f;
                mb.ChamferBox(0, new Vector3(0f, -0.35f, 0f), new Vector3(1.5f, 0.5f, 1.5f), 0.08f);
                mb.SmoothGroup = 2;
                mb.Accent = 0.7f;
                mb.Cylinder(0, new Vector3(0f, -0.1f, 0f), 0.68f, 0.62f, 0.2f, 16, true);
                // Fluted shaft: alternating radii make the grooves; moss creeps up from the water.
                const int seg = 24, rings = 6;
                float y0 = 0.1f, y1 = y0 + height;
                for (int r = 0; r < rings; r++)
                {
                    float t0 = r / (float)rings, t1 = (r + 1) / (float)rings;
                    float ya = Mathf.Lerp(y0, y1, t0), yb = Mathf.Lerp(y0, y1, t1);
                    float ra = 0.55f - 0.06f * t0, rb = 0.55f - 0.06f * t1;
                    mb.Accent = Mathf.Clamp01(1f - (ya + yb) * 0.5f / 2.4f) * 0.9f;
                    mb.SmoothGroup = 3;
                    for (int s = 0; s < seg; s++)
                    {
                        float a0 = s / (float)seg * Mathf.PI * 2f, a1 = (s + 1) / (float)seg * Mathf.PI * 2f;
                        float k0 = s % 2 == 0 ? 1f : 0.9f, k1 = (s + 1) % 2 == 0 ? 1f : 0.9f;
                        Vector3 p00 = new Vector3(Mathf.Cos(a0) * ra * k0, ya, Mathf.Sin(a0) * ra * k0);
                        Vector3 p01 = new Vector3(Mathf.Cos(a1) * ra * k1, ya, Mathf.Sin(a1) * ra * k1);
                        Vector3 p10 = new Vector3(Mathf.Cos(a0) * rb * k0, yb, Mathf.Sin(a0) * rb * k0);
                        Vector3 p11 = new Vector3(Mathf.Cos(a1) * rb * k1, yb, Mathf.Sin(a1) * rb * k1);
                        Vector3 o = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f));
                        mb.Quad(0, p00, p10, p11, p01, o);
                    }
                }
                mb.Accent = 0.15f;
                mb.SmoothGroup = 4;
                mb.Cylinder(0, new Vector3(0f, y1, 0f), 0.5f, 0.7f, 0.32f, 16, true);
                mb.SmoothGroup = 0;
                mb.Accent = 0.35f;
                mb.ChamferBox(0, new Vector3(0f, y1 + 0.46f, 0f), new Vector3(1.45f, 0.28f, 1.45f), 0.06f);
                return mb.ToMesh("Course Column");
            });
        }

        static Mesh RuneRing { get { return Cached("RuneRing", () => PropMeshes.MakeRing(0.55f, 0.045f, 28, 5)); } }

        // A fluted temple column on its plinth with a glowing rune band.
        // Can sleep under the water and rise (CourseMotion.Rise) or fall across the lane (Topple, toward +X).
        static GameObject BuildColumn()
        {
            CourseObstacle ob = Begin("Column", 0.8f, 0f, -0.45f, 0.2f, 0.02f, false, 0.25f);
            ob.fallLength = 5.8f;
            Part(ob.visual, "Mesh", ColumnMesh(5f), TempleStone);
            MeshRenderer band = GlowPart(ob.visual, "Runes", RuneRing, PropLook.Shared(Rune, 1.5f, 0.7f), new Vector3(0f, 1.7f, 0f));
            MeshRenderer band2 = GlowPart(ob.visual, "Runes Top", RuneRing, PropLook.Shared(Rune, 1.5f, 0.7f), new Vector3(0f, 4.3f, 0f), 0.92f);
            ob.warnGlows = new Renderer[] { band, band2 };
            CapsuleCollider stand = Child(ob.transform, "Stand").AddComponent<CapsuleCollider>();
            stand.direction = 1; stand.radius = 0.78f; stand.height = 5.6f; stand.center = new Vector3(0f, 2.4f, 0f); stand.isTrigger = true;
            BoxCollider fallen = Child(ob.transform, "Fallen").AddComponent<BoxCollider>();
            fallen.center = new Vector3(ob.fallLength * 0.5f, 0.35f, 0f); fallen.size = new Vector3(ob.fallLength, 1.2f, 1.3f); fallen.isTrigger = true; fallen.enabled = false;
            ob.standCollider = stand; ob.fallenCollider = fallen;
            return ob.gameObject;
        }

        // The stump of a column with a fallen drum beside it and a little rubble.
        static GameObject BuildBrokenColumn()
        {
            CourseObstacle ob = Begin("Broken Column", 1.0f, 0f, -0.45f, 0.25f, 0.02f, false, 0.2f);
            Mesh mesh = Cached("BrokenColumn", () =>
            {
                var rng = new System.Random(64);
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 35f };
                mb.Accent = 0.9f;
                mb.ChamferBox(0, new Vector3(0f, -0.35f, 0f), new Vector3(1.5f, 0.5f, 1.5f), 0.08f, Quaternion.Euler(0f, 0f, 4f));
                const int seg = 16;
                float[] top = new float[seg];
                for (int s = 0; s < seg; s++) top[s] = 1.7f + R(rng, -0.35f, 0.35f) + 0.3f * Mathf.Sin(s * 0.8f);
                mb.SmoothGroup = 2;
                mb.Accent = 0.6f;
                for (int s = 0; s < seg; s++)
                {
                    int t = (s + 1) % seg;
                    float a0 = s / (float)seg * Mathf.PI * 2f, a1 = (s + 1) / (float)seg * Mathf.PI * 2f;
                    float k0 = s % 2 == 0 ? 0.55f : 0.5f, k1 = t % 2 == 0 ? 0.55f : 0.5f;
                    Vector3 b0 = new Vector3(Mathf.Cos(a0) * k0, -0.1f, Mathf.Sin(a0) * k0), b1 = new Vector3(Mathf.Cos(a1) * k1, -0.1f, Mathf.Sin(a1) * k1);
                    Vector3 t0 = new Vector3(b0.x, top[s], b0.z), t1 = new Vector3(b1.x, top[t], b1.z);
                    Vector3 o = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f));
                    mb.Quad(0, b0, t0, t1, b1, o);
                    mb.SmoothGroup = 0;
                    mb.Triangle(0, new Vector3(0f, 1.75f, 0f), t0, t1, Vector3.up);
                    mb.SmoothGroup = 2;
                }
                mb.SmoothGroup = 3;
                mb.Accent = 0.5f;
                mb.Transform = Matrix4x4.TRS(new Vector3(1.05f, 0.05f, 0.55f), Quaternion.Euler(0f, 35f, 90f), Vector3.one);
                mb.Cylinder(0, new Vector3(0f, -0.55f, 0f), 0.5f, 0.5f, 1.1f, 16, true, true);
                mb.Transform = Matrix4x4.identity;
                for (int i = 0; i < 3; i++)
                {
                    mb.SmoothGroup = 4 + i;
                    mb.Accent = 0.4f;
                    ProcMesh.Icosphere(mb, 0, new Vector3(R(rng, -1f, 0.2f), -0.05f, R(rng, -1f, -0.3f)), R(rng, 0.2f, 0.32f), 1, 140 + i, 0.3f);
                }
                return mb.ToMesh("Course BrokenColumn");
            });
            Part(ob.visual, "Mesh", mesh, TempleStone);
            MeshRenderer chip = GlowPart(ob.visual, "Rune", PropMeshes.Get(PropShape.Crystal), PropLook.Shared(Rune, 1.4f, 0.7f), new Vector3(0f, 2.15f, 0f), 0.45f);
            ob.warnGlows = new Renderer[] { chip };
            Sphere(ob.gameObject, 1.0f, new Vector3(0.2f, 0.5f, 0.1f));
            return ob.gameObject;
        }

        static Mesh LintelMesh
        {
            get
            {
                return Cached("Lintel", () =>
                {
                    var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                    mb.Accent = 0.2f;
                    mb.ChamferBox(0, new Vector3(0f, 0.2f, 0f), new Vector3(6.4f, 0.78f, 0.95f), 0.1f);
                    mb.Accent = 0.95f;
                    mb.ChamferBox(0, new Vector3(0.3f, 0.6f, 0f), new Vector3(5.2f, 0.07f, 0.8f), 0.03f);
                    mb.Accent = 0.1f;
                    for (int i = -2; i <= 2; i++) mb.ChamferBox(0, new Vector3(i * 1.25f, 0.2f, 0f), new Vector3(0.18f, 0.84f, 1.0f), 0.04f);
                    return mb.ToMesh("Course Lintel");
                });
            }
        }

        static Mesh RuneGlyphs
        {
            get
            {
                return Cached("Glyphs", () =>
                {
                    var mb = new MeshBuilder(1);
                    for (int s = -1; s <= 1; s += 2)
                        for (int i = 0; i < 4; i++)
                        {
                            float x = -1.9f + i * 1.25f;
                            Vector3 c = new Vector3(x, 0.2f, s * 0.49f);
                            Vector3 bar = new Vector3(0.05f, 0.4f, 0.03f), tick = new Vector3(0.05f, 0.2f, 0.03f);
                            switch ((i + (s > 0 ? 1 : 0)) % 4)
                            {
                                case 0:   // a stem with two arms reaching up
                                    mb.Box(0, c, bar);
                                    mb.Box(0, c + new Vector3(-0.07f, 0.1f, 0f), tick, Quaternion.Euler(0f, 0f, 40f));
                                    mb.Box(0, c + new Vector3(0.07f, 0.1f, 0f), tick, Quaternion.Euler(0f, 0f, -40f));
                                    break;
                                case 1:   // a diamond on a stem
                                    for (int k = 0; k < 4; k++)
                                        mb.Box(0, c + new Vector3((k % 2 == 0 ? -0.06f : 0.06f), (k < 2 ? 0.1f : -0.02f), 0f), new Vector3(0.05f, 0.17f, 0.03f), Quaternion.Euler(0f, 0f, (k == 0 || k == 3) ? -40f : 40f));
                                    mb.Box(0, c + new Vector3(0f, -0.15f, 0f), new Vector3(0.05f, 0.12f, 0.03f));
                                    break;
                                case 2:   // a stem with a flag
                                    mb.Box(0, c, bar);
                                    mb.Box(0, c + new Vector3(0.06f, 0.12f, 0f), tick, Quaternion.Euler(0f, 0f, 55f));
                                    mb.Box(0, c + new Vector3(0.06f, 0.02f, 0f), tick, Quaternion.Euler(0f, 0f, -55f));
                                    break;
                                default:  // a crescent of three strokes
                                    mb.Box(0, c + new Vector3(-0.07f, 0f, 0f), new Vector3(0.05f, 0.22f, 0.03f));
                                    mb.Box(0, c + new Vector3(0f, 0.13f, 0f), tick, Quaternion.Euler(0f, 0f, 60f));
                                    mb.Box(0, c + new Vector3(0f, -0.13f, 0f), tick, Quaternion.Euler(0f, 0f, -60f));
                                    break;
                            }
                        }
                    return mb.ToMesh("Course Glyphs");
                });
            }
        }

        // A long carved stone beam lying in the water, runes glowing on its sides.
        // Spun on the spot it becomes a turnstile.
        static GameObject BuildLintel()
        {
            CourseObstacle ob = Begin("Lintel", 3.2f, 3.2f, -0.25f, 0.25f, 0.02f, false, 0.2f);
            Part(ob.visual, "Mesh", LintelMesh, TempleStone);
            MeshRenderer glyphs = GlowPart(ob.visual, "Glyphs", RuneGlyphs, Lamp("Glyph", new Color(1f, 0.75f, 0.4f), Rune), Vector3.zero);
            ob.warnGlows = new Renderer[] { glyphs };
            Box(ob.gameObject, new Vector3(0f, 0.2f, 0f), new Vector3(6.4f, 1.0f, 1.0f));
            return ob.gameObject;
        }

        // Two obelisks with eyes of light and a coral beam strung between them.
        // Static it blocks the gap; with CourseMotion.Pulse the beam switches on and off.
        static GameObject BuildRuneGate()
        {
            CourseObstacle ob = Begin("Rune Gate", 3.4f, 3.4f, -0.35f, 0.2f, 0.02f, false, 0.2f);
            ob.stands = true;
            Mesh obelisk = Cached("Obelisks", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 0 };
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 b = new Vector3(s * 3.1f, 0f, 0f);
                    mb.Accent = 0.9f;
                    mb.ChamferBox(0, b + new Vector3(0f, -0.25f, 0f), new Vector3(1.25f, 0.55f, 1.25f), 0.08f);
                    mb.Accent = 0.3f;
                    mb.Cylinder(0, b, 0.6f, 0.4f, 2.7f, 4, false, false, 0f);
                    mb.Accent = 0f;
                    mb.Cylinder(0, b + Vector3.up * 2.7f, 0.4f, 0f, 0.55f, 4, false, false, 0f);
                }
                return mb.ToMesh("Course Obelisks");
            });
            Part(ob.visual, "Mesh", obelisk, TempleStone);
            Material eye = PropLook.Shared(CourseObstacle.Danger, 1.6f, 0.6f);
            MeshRenderer e0 = GlowPart(ob.visual, "Eye L", PropMeshes.Get(PropShape.Crystal), eye, new Vector3(-3.1f, 2.0f, 0f), 0.5f);
            MeshRenderer e1 = GlowPart(ob.visual, "Eye R", PropMeshes.Get(PropShape.Crystal), eye, new Vector3(3.1f, 2.0f, 0f), 0.5f);
            ob.warnGlows = new Renderer[] { e0, e1 };

            Mesh core = Cached("BeamCore", () =>
            {
                var mb = new MeshBuilder(1);
                mb.Transform = Matrix4x4.TRS(new Vector3(-2.65f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), Vector3.one);
                mb.Cylinder(0, Vector3.zero, 1f, 1f, 5.3f, 10, true, true);
                return mb.ToMesh("Course BeamCore");
            });
            GameObject beam = Child(ob.visual, "Beam");
            beam.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            GlowPart(beam.transform, "Core", core, PropLook.Shared(new Color(3f, 1.1f, 0.8f), 2f, 0.4f), Vector3.zero).transform.localScale = new Vector3(1f, 0.09f, 0.09f);
            GlowPart(beam.transform, "Sheath", core, PropLook.Shared(new Color(1.6f, 0.4f, 0.3f), 0.35f, 1.4f), Vector3.zero).transform.localScale = new Vector3(1f, 0.3f, 0.3f);
            BoxCollider bc = beam.AddComponent<BoxCollider>();
            bc.size = new Vector3(5.3f, 1.6f, 1.0f); bc.isTrigger = true;
            ob.beam = beam.transform;
            ob.beamCollider = bc;
            Sphere(ob.gameObject, 0.65f, new Vector3(-3.1f, 0.6f, 0f));
            Sphere(ob.gameObject, 0.65f, new Vector3(3.1f, 0.6f, 0f));
            return ob.gameObject;
        }

        // The temple's doorway: two columns and a lintel across their tops, a crescent hanging beneath.
        // Only the columns are solid; the opening between them is 5.6 m.
        static GameObject BuildArch()
        {
            CourseObstacle ob = Begin("Arch", 4.4f, 4.4f, -0.45f, 0.15f, 0.015f, false, 0.25f);
            ob.stands = true;
            for (int s = -1; s <= 1; s += 2)
            {
                MeshRenderer col = Part(ob.visual, "Column", ColumnMesh(5f), TempleStone);
                col.transform.localPosition = new Vector3(s * 3.6f, 0f, 0f);
                col.transform.localScale = new Vector3(1.05f, 1.08f, 1.05f);
                GlowPart(col.transform, "Runes", RuneRing, PropLook.Shared(Rune, 1.5f, 0.7f), new Vector3(0f, 1.7f, 0f));
            }
            MeshRenderer top = Part(ob.visual, "Lintel", LintelMesh, TempleStone);
            top.transform.localPosition = new Vector3(0f, 6.15f, 0f);
            top.transform.localScale = new Vector3(1.32f, 1.25f, 1.6f);
            GameObject glyphs = GlowPart(top.transform, "Glyphs", RuneGlyphs, Lamp("Glyph", new Color(1f, 0.75f, 0.4f), Rune), Vector3.zero).gameObject;
            glyphs.transform.localScale = Vector3.one;
            MeshRenderer moon = GlowPart(ob.visual, "Crescent", PropMeshes.Crescent, PropLook.Shared(new Color(2.2f, 1.7f, 0.9f), 1.4f, 0.8f), new Vector3(0f, 5.0f, 0f), 1.2f);
            ob.warnGlows = new Renderer[] { moon };
            Sphere(ob.gameObject, 0.85f, new Vector3(-3.6f, 0.6f, 0f));
            Sphere(ob.gameObject, 0.85f, new Vector3(3.6f, 0.6f, 0f));
            return ob.gameObject;
        }
    }
}
