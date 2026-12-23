// OctopusKit: builds the octopuses of Kraken Hollow in code (no imported models).
//
// One builder makes every octopus, from a 1.2 m blue-ringed ringlet to the
// Kraken, whose mantle stands 11 m tall over arms 30 m long:
//
//   Body    a lofted sack: the crown where the arms meet, the head with its two
//           eye mounds, a fold of a neck, and the great mantle sweeping up and
//           back. Warty papillae, wrinkles at the neck, ridges on the mantle, a
//           siphon on the left side, and over each eye a pair of horn-like
//           papillae ("eyebrows" real octopuses raise when alarmed) with
//           glowing tips.
//   Eyes    separate caps so they can turn: a gold iris with a horizontal bar
//           pupil (StarlitCephalopod.shader paints it from the cap's uv).
//   Arms    eight TentacleRigs on the crown, in mirrored pairs, each carrying
//           half of the web that joins them, so the spread arms form an umbrella.
//
// Materials share StarlitCephalopod.shader (in Resources, so builds include it)
// with a palette per kind. The result is an OctopusModel (breathing, eyes that
// follow, arms that writhe until a behaviour takes one).

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class OctopusKit
    {
        public class Palette
        {
            public string name;
            public Color skinDark, pigment, oral, cups;
            public Color angry, calm, sucker, iris, irisDeep, rings;
            public float cellSize = 0.35f, cellAmount = 0.6f, veins = 1.1f, veinScale = 1.1f, specks = 1.2f, ringStrength;
            public float cloudFreq = 0.18f, cloudSpeed = 0.45f, cloudStrength = 0.55f, suckerLight = 0.8f, rim = 0.7f, iridescence = 0.45f;
            public float seamLight = 1f, seamBeads = 1.4f, rimPower = 3.5f;
            public Color subsurface = new Color(0.5f, 0.05f, 0.22f);
            public Color suckerAngry;                   // sucker light while angry (alpha 0 = same as 'sucker')
            public float scowl, scars, bump = 0.06f;    // bump: skin relief as a share of the pigment cell size
            public Color scarColor = new Color(0.62f, 0.36f, 0.34f);
        }

        public class Spec
        {
            public string name = "Octopus";
            public float size = 1f;             // mantle height, metres
            public float armLength = 2.2f;      // in mantle heights
            public float armRadius = 0.12f;     // at the base, in mantle heights
            public int armJoints = 32, armSides = 10;
            public float suckerSize = 0.42f, suckerSpacing = 2.5f, suckerTo = 0.85f;
            public float web = 0.14f, webReach = 0.22f;   // web flap width (mantle heights) and reach
            public float armDroop = 35f;        // degrees below the horizontal the arms leave the crown
            public float eyeSize = 0.085f;      // eye radius, mantle heights
            public bool horns = true, siphon = true, hooks;   // hooks: a claw in each sucker
            public int detail = 1;              // 0 = small and simple, 1 = full
            public Palette palette;
            public int seed = 1;
        }

        // ------------------------------------------------------------------ palettes

        public static readonly Palette Kraken = new Palette
        {
            name = "Kraken",
            skinDark = new Color(0.1f, 0.012f, 0.016f), pigment = new Color(0.62f, 0.05f, 0.045f),
            oral = new Color(0.72f, 0.4f, 0.36f), cups = new Color(0.95f, 0.84f, 0.74f),
            angry = new Color(3.6f, 0.22f, 0.16f), calm = new Color(0.35f, 1.5f, 4.4f), sucker = new Color(0.55f, 2.2f, 4.8f),
            suckerAngry = new Color(4.2f, 1.5f, 0.35f, 1f),
            iris = new Color(4.2f, 1.6f, 0.2f), irisDeep = new Color(1.6f, 0.12f, 0.02f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.42f, cellAmount = 0.8f, veins = 0.35f, veinScale = 1.5f, specks = 0.7f, cloudFreq = 0.09f, cloudSpeed = 0.5f,
            seamLight = 1.1f, seamBeads = 0.9f, subsurface = new Color(0.7f, 0.04f, 0.03f),
            rim = 0.45f, rimPower = 4.5f, iridescence = 0.18f, scowl = 0.8f, scars = 1f, bump = 0.09f,
        };

        /// <summary>The Kraken's arms where they rise through the course: its colours, scaled to a thinner arm.</summary>
        public static readonly Palette CourseArm = new Palette
        {
            name = "CourseArm",
            skinDark = new Color(0.1f, 0.012f, 0.016f), pigment = new Color(0.62f, 0.05f, 0.045f),
            oral = new Color(0.72f, 0.4f, 0.36f), cups = new Color(0.95f, 0.84f, 0.74f),
            angry = new Color(3.6f, 0.22f, 0.16f), calm = new Color(0.35f, 1.5f, 4.4f), sucker = new Color(0.55f, 2.2f, 4.8f),
            suckerAngry = new Color(4.2f, 1.5f, 0.35f, 1f),
            iris = new Color(4.2f, 1.6f, 0.2f), irisDeep = new Color(1.6f, 0.12f, 0.02f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.15f, cellAmount = 0.8f, veins = 0.35f, veinScale = 0.55f, specks = 0.7f, cloudFreq = 0.3f, cloudSpeed = 0.5f,
            seamLight = 1.1f, seamBeads = 2.6f, subsurface = new Color(0.7f, 0.04f, 0.03f),
            rim = 0.45f, rimPower = 4.5f, iridescence = 0.18f, scowl = 0.7f, bump = 0.09f, suckerLight = 1f,
        };

        /// <summary>The argonaut: a pale, silvery little octopus, calm-eyed (it rides its shell, it doesn't hunt).</summary>
        public static readonly Palette Argonaut = new Palette
        {
            name = "Argonaut",
            skinDark = new Color(0.46f, 0.3f, 0.38f), pigment = new Color(0.8f, 0.3f, 0.36f),
            oral = new Color(0.86f, 0.74f, 0.78f), cups = new Color(0.96f, 0.9f, 0.92f),
            angry = new Color(0.45f, 1.5f, 2.4f), calm = new Color(0.45f, 1.5f, 2.4f), sucker = new Color(0.6f, 1.7f, 2.6f),
            iris = new Color(2.4f, 2.1f, 1.1f), irisDeep = new Color(0.9f, 0.5f, 0.25f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.035f, cellAmount = 0.7f, veins = 0f, specks = 0.9f, cloudStrength = 0.25f, iridescence = 1.1f,
            rim = 0.5f, scowl = 0f, bump = 0.05f,
        };

        public static readonly Palette Ringlet = new Palette
        {
            name = "Ringlet",
            skinDark = new Color(0.12f, 0.075f, 0.02f), pigment = new Color(0.55f, 0.36f, 0.06f),
            oral = new Color(0.62f, 0.5f, 0.3f), cups = new Color(0.85f, 0.75f, 0.55f),
            angry = new Color(0.4f, 1.6f, 4.6f), calm = new Color(0.3f, 1.2f, 3.2f), sucker = new Color(0.5f, 1.8f, 4.2f),
            iris = new Color(2.6f, 2.0f, 0.6f), irisDeep = new Color(0.9f, 0.4f, 0.1f), rings = new Color(0.35f, 1.9f, 6f),
            cellSize = 0.07f, cellAmount = 0.5f, veins = 0f, specks = 0.2f, ringStrength = 1.4f, cloudStrength = 0.2f,
        };

        public static readonly Palette Reacher = new Palette
        {
            name = "Reacher",
            skinDark = new Color(0.14f, 0.025f, 0.02f), pigment = new Color(0.62f, 0.12f, 0.06f),
            oral = new Color(0.72f, 0.45f, 0.42f), cups = new Color(0.95f, 0.78f, 0.72f),
            angry = new Color(3.6f, 0.8f, 0.5f), calm = new Color(1.2f, 1.4f, 3.6f), sucker = new Color(0.7f, 2.4f, 4.6f),
            iris = new Color(3.4f, 2.2f, 0.5f), irisDeep = new Color(1.2f, 0.35f, 0.08f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.22f, cellAmount = 0.65f, veins = 0.8f, veinScale = 0.8f, specks = 1f, scowl = 0.4f,
        };

        public static readonly Palette Inkjet = new Palette
        {
            name = "Inkjet",
            skinDark = new Color(0.04f, 0.02f, 0.06f), pigment = new Color(0.3f, 0.08f, 0.28f),
            oral = new Color(0.55f, 0.42f, 0.6f), cups = new Color(0.82f, 0.72f, 0.88f),
            angry = new Color(2.6f, 0.4f, 3.2f), calm = new Color(0.5f, 1.4f, 3.8f), sucker = new Color(1.4f, 1.6f, 4.2f),
            iris = new Color(3f, 2.2f, 0.7f), irisDeep = new Color(1f, 0.3f, 0.1f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.12f, cellAmount = 0.6f, veins = 0.9f, veinScale = 0.45f, specks = 1.2f, scowl = 0.3f,
        };

        /// <summary>The mimic: brown and cream bands like the real one; a magenta flash when it unfurls.</summary>
        public static readonly Palette Mimic = new Palette
        {
            name = "Mimic",
            skinDark = new Color(0.1f, 0.06f, 0.035f), pigment = new Color(0.46f, 0.27f, 0.13f),
            oral = new Color(0.86f, 0.78f, 0.66f), cups = new Color(0.92f, 0.86f, 0.76f),
            angry = new Color(2.8f, 0.35f, 2.4f), calm = new Color(0.5f, 1.4f, 3.6f), sucker = new Color(1.8f, 0.7f, 2.6f),
            iris = new Color(2.8f, 2.1f, 0.6f), irisDeep = new Color(1f, 0.4f, 0.1f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.06f, cellAmount = 0.75f, veins = 0f, specks = 0.5f, cloudFreq = 0.9f, cloudSpeed = 0.2f, cloudStrength = 0.7f,
            scowl = 0.2f, bump = 0.05f,
        };

        /// <summary>The dumbo: pale, soft pink, calm and friendly.</summary>
        public static readonly Palette Dumbo = new Palette
        {
            name = "Dumbo",
            skinDark = new Color(0.5f, 0.32f, 0.38f), pigment = new Color(0.88f, 0.5f, 0.56f),
            oral = new Color(0.95f, 0.8f, 0.82f), cups = new Color(1f, 0.92f, 0.94f),
            angry = new Color(0.9f, 1.4f, 2.6f), calm = new Color(0.9f, 1.4f, 2.6f), sucker = new Color(0.8f, 1.6f, 2.8f),
            iris = new Color(2.2f, 2f, 1.4f), irisDeep = new Color(0.8f, 0.6f, 0.4f), rings = new Color(0.4f, 1.8f, 5.5f),
            cellSize = 0.06f, cellAmount = 0.35f, veins = 0f, specks = 0.6f, cloudStrength = 0.15f, iridescence = 0.8f,
            rim = 0.9f, scowl = 0f, bump = 0.03f, subsurface = new Color(0.9f, 0.3f, 0.4f),
        };

        // ------------------------------------------------------------------ kinds

        /// <summary>The Kraken: 11 m of mantle over eight 30 m arms.</summary>
        public static Spec KrakenSpec()
        {
            return new Spec
            {
                name = "Kraken", size = 11f, armLength = 2.75f, armRadius = 0.14f, armJoints = 52, armSides = 14,
                suckerSize = 0.44f, suckerSpacing = 2.6f, suckerTo = 0.86f, web = 0.17f, webReach = 0.24f, armDroop = 20f,
                eyeSize = 0.105f, horns = true, siphon = true, hooks = true, detail = 1, palette = Kraken, seed = 7,
            };
        }

        /// <summary>A small octopus (no sucker cups: at that size only their glow shows).</summary>
        public static Spec SmallSpec(string name, float size, Palette palette, int seed)
        {
            return new Spec
            {
                name = name, size = size, armLength = 2.1f, armRadius = 0.11f, armJoints = 22, armSides = 8,
                suckerSize = 0f, web = 0.12f, webReach = 0.2f, armDroop = 45f, eyeSize = 0.1f, horns = false, siphon = false,
                detail = 0, palette = palette, seed = seed,
            };
        }

        // ------------------------------------------------------------------ building

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Shader shader;

        public static Material MaterialFor(Palette p)
        {
            Material m;
            if (materials.TryGetValue(p.name, out m) && m != null) return m;
            if (shader == null) shader = Resources.Load<Shader>("StarlitCephalopod");
            if (shader == null) shader = Shader.Find("StarlitTides/Cephalopod");
            if (shader == null) { Debug.LogWarning("[Starlit Tides] Cephalopod shader missing."); return null; }
            m = new Material(shader) { name = "M_Cephalopod_" + p.name };
            m.SetColor("_SkinDark", p.skinDark); m.SetColor("_SkinPigment", p.pigment);
            m.SetColor("_OralColor", p.oral); m.SetColor("_SuckerColor", p.cups);
            m.SetColor("_AngryGlow", p.angry); m.SetColor("_CalmGlow", p.calm); m.SetColor("_SuckerGlow", p.sucker);
            m.SetColor("_IrisColor", p.iris); m.SetColor("_IrisDeep", p.irisDeep); m.SetColor("_RingColor", p.rings);
            m.SetFloat("_CellSize", p.cellSize); m.SetFloat("_CellAmount", p.cellAmount);
            m.SetFloat("_VeinStrength", p.veins); m.SetFloat("_VeinScale", p.veinScale); m.SetFloat("_SpeckStrength", p.specks);
            m.SetFloat("_Rings", p.ringStrength);
            m.SetFloat("_CloudFreq", p.cloudFreq); m.SetFloat("_CloudSpeed", p.cloudSpeed); m.SetFloat("_CloudStrength", p.cloudStrength);
            m.SetFloat("_SuckerLight", p.suckerLight); m.SetFloat("_RimStrength", p.rim); m.SetFloat("_Iridescence", p.iridescence);
            m.SetFloat("_SeamLight", p.seamLight); m.SetFloat("_SeamBeads", p.seamBeads); m.SetColor("_Subsurface", p.subsurface);
            m.SetFloat("_RimPower", p.rimPower); m.SetFloat("_EyeScowl", p.scowl);
            m.SetFloat("_Scars", p.scars); m.SetColor("_ScarColor", p.scarColor); m.SetFloat("_Bump", p.bump * p.cellSize);
            m.SetColor("_SuckerAngry", p.suckerAngry.a > 0f ? p.suckerAngry : p.sucker);
            materials[p.name] = m;
            return m;
        }

        /// <summary>Builds an octopus facing +Z, arms spreading from the crown at its origin, mantle rising up and back.</summary>
        public static OctopusModel Build(Spec spec, Transform parent = null)
        {
            Material mat = MaterialFor(spec.palette);
            if (mat != null) mat.SetVector("_ScarAt", new Vector4(0.58f * spec.size, 0.49f * spec.size, Mathf.PI * spec.size, 0f));
            var root = new GameObject(spec.name);
            if (parent != null) root.transform.SetParent(parent, false);
            float S = spec.size;

            var eyes = new List<Transform>();
            Transform body = BodyAndEyes(spec, mat, root.transform, eyes);

            // ---- arms, in mirrored pairs round the crown ----
            var arms = new TentacleRig[8];
            float crown = CrownRadius * 0.82f * S;
            float webW = spec.web * S;
            for (int i = 0; i < 8; i++)
            {
                int pair = i / 2;
                float side = i % 2 == 0 ? -1f : 1f;
                float yaw = side * (22.5f + 45f * pair);
                Vector3 outward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var mount = new GameObject("Arm Mount " + (side < 0 ? "L" : "R") + (pair + 1));
                mount.transform.SetParent(root.transform, false);
                mount.transform.localPosition = outward * crown + Vector3.up * 0.03f * S;
                mount.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(spec.armDroop, 0f, 0f);
                var shape = new TentacleRig.Shape
                {
                    length = spec.armLength * S * (pair == 0 ? 0.92f : pair == 3 ? 0.95f : 1f),
                    baseRadius = spec.armRadius * S, tipRadius = Mathf.Max(0.012f, spec.armRadius * S * 0.045f),
                    joints = spec.armJoints, sides = spec.armSides,
                    suckerSize = spec.suckerSize, suckerSpacing = spec.suckerSpacing, suckerTo = spec.suckerTo,
                    webWidth = webW, webReach = spec.webReach, patternOffset = 1.7f * S, seed = spec.seed * 8 + i, hooks = spec.hooks,
                };
                arms[i] = TentacleRig.Create(mount.transform, shape, mat, "Arm");
            }

            var model = root.AddComponent<OctopusModel>();
            model.Init(body, eyes.ToArray(), arms);
            return model;
        }

        static Transform BodyAndEyes(Spec spec, Material mat, Transform root, List<Transform> eyes)
        {
            float S = spec.size;
            // ---- body ----
            List<EyeSpot> spots;
            Mesh bodyMesh = BodyMesh(spec, out spots);
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root, false);
            bodyGo.transform.localScale = Vector3.one * S;
            bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            var br = bodyGo.AddComponent<MeshRenderer>();
            br.sharedMaterial = mat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- eyes ----
            Mesh eyeMesh = EyeMesh();
            foreach (EyeSpot e in spots)
            {
                var eye = new GameObject("Eye");
                eye.transform.SetParent(bodyGo.transform, false);
                eye.transform.localPosition = e.position;
                eye.transform.localRotation = Quaternion.LookRotation(e.normal, Vector3.up);
                var cap = new GameObject("Cap");
                cap.transform.SetParent(eye.transform, false);
                // the left eye is mirrored so its face is painted the same way round (the scowl slants to the front)
                cap.transform.localScale = new Vector3(eyes.Count == 0 ? -spec.eyeSize : spec.eyeSize, spec.eyeSize, spec.eyeSize);
                cap.AddComponent<MeshFilter>().sharedMesh = eyeMesh;
                var er = cap.AddComponent<MeshRenderer>();
                er.sharedMaterial = mat;
                er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                eyes.Add(eye.transform);
            }
            return bodyGo.transform;
        }

        /// <summary>Just the head of an octopus (mantle and eyes, no arms), facing +Z: one peeking from a den or a shell.
        /// Its body and eyes are static; the caller adds any arms it wants.</summary>
        public static Transform BuildHead(Spec spec, Transform parent, out Renderer[] eyeRenderers)
        {
            Material mat = MaterialFor(spec.palette);
            var root = new GameObject(spec.name + " Head");
            if (parent != null) root.transform.SetParent(parent, false);
            var eyes = new List<Transform>();
            BodyAndEyes(spec, mat, root.transform, eyes);
            eyeRenderers = new Renderer[eyes.Count];
            for (int i = 0; i < eyes.Count; i++) eyeRenderers[i] = eyes[i].GetComponentInChildren<Renderer>();
            return root.transform;
        }

        // ------------------------------------------------------------------ the body

        const float CrownRadius = 0.4f;

        struct EyeSpot { public Vector3 position, normal; }

        // Radius of the body at height h (0 = crown, 1 = top of the mantle), in mantle heights.
        static float Profile(float h)
        {
            float[] H = { 0f, 0.08f, 0.2f, 0.32f, 0.44f, 0.52f, 0.64f, 0.76f, 0.86f, 0.93f, 0.975f, 1f };
            float[] R = { 0.34f, 0.4f, 0.44f, 0.43f, 0.36f, 0.39f, 0.52f, 0.56f, 0.53f, 0.44f, 0.28f, 0f };
            int i = 0;
            while (i < H.Length - 2 && H[i + 1] < h) i++;
            float t = Mathf.InverseLerp(H[i], H[i + 1], h);
            // Catmull-Rom through the keys
            float p0 = R[Mathf.Max(0, i - 1)], p1 = R[i], p2 = R[i + 1], p3 = R[Mathf.Min(R.Length - 1, i + 2)];
            float r = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
            // the mantle ends in a round dome, not a blunt cut
            if (h > 0.76f) { float d = (h - 0.76f) / 0.24f; r = 0.56f * Mathf.Sqrt(Mathf.Max(0f, 1f - d * d)); }
            return Mathf.Max(0f, r);
        }

        // The body's centre line: up, with the mantle sweeping back and drooping a little at the top.
        static Vector3 Spine(float h)
        {
            float back = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, h)), 1.2f);
            float dome = Mathf.Pow(Mathf.Max(0f, h - 0.76f) / 0.24f, 1.5f) * 0.22f;
            return new Vector3(0f, h * 1.35f + dome, -0.62f * back);
        }

        static Mesh BodyMesh(Spec spec, out List<EyeSpot> eyes)
        {
            int rings = spec.detail > 0 ? 44 : 20, sides = spec.detail > 0 ? 40 : 16;
            eyes = new List<EyeSpot>();
            const float EyeH = 0.27f, EyeA = 62f * Mathf.Deg2Rad;

            var V = new List<Vector3>(); var C = new List<Color>(); var UV = new List<Vector2>(); var UV1 = new List<Vector2>(); var T = new List<int>();
            float seed = (spec.seed * 0.137f) % 1f;
            float noiseOff = spec.seed * 13.7f;

            for (int i = 0; i < rings; i++)
            {
                float h = i / (rings - 1f);
                h = 1f - Mathf.Pow(1f - h, 1.15f);
                Vector3 c = Spine(h);
                // the cross-section leans with the mantle so it stays round across the sweep
                Vector3 c2 = Spine(Mathf.Min(1f, h + 0.01f)), c1 = Spine(Mathf.Max(0f, h - 0.01f));
                Vector3 axis = (c2 - c1).normalized;
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, axis);
                float r = Profile(h);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;           // 0 = front (+Z), toward +X
                    float sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                    Vector3 dir = new Vector3(sa * 1.06f, 0f, ca * 0.96f);
                    float disp = 0f;
                    // eye mounds and the brow ridge above each
                    for (int e = -1; e <= 1; e += 2)
                    {
                        float da = Mathf.DeltaAngle(a * Mathf.Rad2Deg, e * EyeA * Mathf.Rad2Deg) * Mathf.Deg2Rad * r;
                        float dh = h - EyeH;
                        disp += 0.09f * Mathf.Exp(-(da * da + dh * dh * 1.1f) / 0.008f);
                        float front = Mathf.Clamp(-da * e / 0.16f, -1f, 1f);
                        float dbh = h - (EyeH + 0.085f - 0.045f * front);
                        disp += 0.055f * Mathf.Exp(-(da * da * 0.45f + dbh * dbh * 4f) / 0.0035f) * spec.detail;
                    }
                    // papillae (warts), wrinkles at the neck, ridges along the mantle
                    float warts = Mathf.PerlinNoise(noiseOff + a * 3.2f, h * 11f);
                    disp += 0.022f * Mathf.Pow(Mathf.Clamp01(warts * 1.25f - 0.25f), 3f) * spec.detail;
                    disp += 0.006f * Mathf.Sin(a * 17f + h * 4f) * Mathf.Exp(-Mathf.Pow((h - 0.47f) / 0.05f, 2f)) * spec.detail;
                    disp += 0.01f * Mathf.Sin(a * 7f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.9f, h)) * (1f - Mathf.InverseLerp(0.9f, 1f, h));
                    Vector3 p = c + lean * (dir * (r + disp * Mathf.Min(1f, r * 4f)));
                    V.Add(p);
                    float oral = Mathf.Clamp01(1f - h / 0.1f) * 0.55f;
                    C.Add(new Color(0f, oral, 1f, 0f));
                    UV.Add(new Vector2((1f - h) * 1.7f * spec.size, a * 0.5f * spec.size));
                    UV1.Add(new Vector2(-1f, seed));
                }
                if (i > 0)
                {
                    int b0 = (i - 1) * (sides + 1), b1 = i * (sides + 1);
                    for (int k = 0; k < sides; k++)
                    {
                        T.Add(b0 + k); T.Add(b0 + k + 1); T.Add(b1 + k);
                        T.Add(b0 + k + 1); T.Add(b1 + k + 1); T.Add(b1 + k);
                    }
                }
            }
            // underside of the crown (closed, behind the arms)
            {
                int centre = V.Count;
                V.Add(Spine(0f) + Vector3.down * 0.05f); C.Add(new Color(0f, 0.6f, 0.3f, 0f)); UV.Add(new Vector2(1.7f * spec.size, 0f)); UV1.Add(new Vector2(-1f, seed));
                for (int k = 0; k < sides; k++) { T.Add(k + 1); T.Add(k); T.Add(centre); }
            }

            // eye positions on the mounds
            for (int e = -1; e <= 1; e += 2)
            {
                float a = e * EyeA;
                Vector3 c = Spine(EyeH);
                float r = Profile(EyeH) + 0.09f * 0.7f;
                Vector3 dir = new Vector3(Mathf.Sin(a) * 1.06f, 0.08f, Mathf.Cos(a) * 0.96f);
                Vector3 n = new Vector3(Mathf.Sin(a), 0.12f, Mathf.Cos(a) + 0.35f).normalized;   // they look a little forward
                eyes.Add(new EyeSpot { position = c + dir * r * 0.97f, normal = n });
            }

            // a heavy lid round each eye, thickest along the brow (the Kraken's brooding look)
            foreach (EyeSpot e in eyes) Lid(V, C, UV, UV1, T, e.position, e.normal, spec.eyeSize, seed, spec.size);

            // horn papillae over each eye, and the siphon
            if (spec.horns)
                for (int e = -1; e <= 1; e += 2)
                {
                    float a = e * EyeA * 0.92f;
                    Vector3 basePt = Spine(EyeH + 0.1f) + new Vector3(Mathf.Sin(a) * 1.06f, 0f, Mathf.Cos(a) * 0.96f) * (Profile(EyeH + 0.1f) + 0.02f);
                    Vector3 outN = new Vector3(Mathf.Sin(a), 1.4f, Mathf.Cos(a) * 0.4f).normalized;
                    Horn(V, C, UV, UV1, T, basePt, outN, new Vector3(Mathf.Sin(a) * 0.3f, 0.1f, -1f), 0.06f, 0.34f, seed, spec.size);
                    Vector3 b2 = basePt + new Vector3(0f, -0.015f, -0.09f) + new Vector3(Mathf.Sin(a), 0f, 0f) * 0.02f;
                    Horn(V, C, UV, UV1, T, b2, (outN + Vector3.back * 0.4f).normalized, new Vector3(Mathf.Sin(a) * 0.3f, 0.05f, -1f), 0.04f, 0.2f, seed, spec.size);
                    Vector3 b3 = b2 + new Vector3(0f, -0.01f, -0.08f);
                    Horn(V, C, UV, UV1, T, b3, (outN + Vector3.back * 0.6f).normalized, new Vector3(0f, 0f, -1f), 0.026f, 0.11f, seed, spec.size);
                }
            if (spec.siphon)
            {
                float a = -100f * Mathf.Deg2Rad;
                Vector3 basePt = Spine(0.14f) + new Vector3(Mathf.Sin(a) * 1.06f, 0f, Mathf.Cos(a) * 0.96f) * (Profile(0.14f) - 0.02f);
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.8f, -0.35f, -0.5f).normalized;
                Tube(V, C, UV, UV1, T, basePt, dir, 0.075f, 0.05f, 0.16f, seed, spec.size);
            }

            var mesh = new Mesh { name = spec.name + " Body" };
            mesh.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(V); mesh.SetColors(C); mesh.SetUVs(0, UV); mesh.SetUVs(1, UV1); mesh.SetTriangles(T, 0);
            mesh.RecalculateNormals();
            // close the normal seam where the rings wrap round
            Vector3[] nrm = mesh.normals;
            for (int i = 0; i < rings; i++)
            {
                int a0 = i * (sides + 1), a1 = a0 + sides;
                Vector3 avg = (nrm[a0] + nrm[a1]).normalized;
                nrm[a0] = avg; nrm[a1] = avg;
            }
            mesh.normals = nrm;
            mesh.RecalculateBounds();
            return mesh;
        }

        // A curved cone: a papilla horn rising from 'basePt' along 'up', bending toward 'bend'. Its tip glows.
        static void Horn(List<Vector3> V, List<Color> C, List<Vector2> UV, List<Vector2> UV1, List<int> T,
                         Vector3 basePt, Vector3 up, Vector3 bend, float radius, float height, float seed, float size)
        {
            const int sides = 8, rings = 9;
            int start = V.Count;
            Vector3 dir = up;
            Vector3 p = basePt - up * radius * 0.6f;
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                Vector3 side = Vector3.Cross(dir, Vector3.right).normalized;
                if (side.sqrMagnitude < 0.01f) side = Vector3.forward;
                Vector3 side2 = Vector3.Cross(dir, side).normalized;
                float r = radius * Mathf.Pow(1f - t, 1.25f) + 0.001f;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    V.Add(p + (side * Mathf.Cos(a) + side2 * Mathf.Sin(a)) * r);
                    C.Add(new Color(Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f), 0f, 1f, 0f));
                    UV.Add(new Vector2(t * height * size, a * radius * size));
                    UV1.Add(new Vector2(-1f, seed));
                }
                p += dir * (height / rings);
                dir = (dir + bend.normalized * 0.16f).normalized;
                if (i > 0)
                {
                    int b0 = start + (i - 1) * (sides + 1), b1 = start + i * (sides + 1);
                    for (int k = 0; k < sides; k++)
                    {
                        T.Add(b0 + k); T.Add(b0 + k + 1); T.Add(b1 + k);
                        T.Add(b0 + k + 1); T.Add(b1 + k + 1); T.Add(b1 + k);
                    }
                }
            }
        }

        // A ring of skin round an eye: a torus round the eye's axis, thick above (the brow) and thin below.
        static void Lid(List<Vector3> V, List<Color> C, List<Vector2> UV, List<Vector2> UV1, List<int> T,
                        Vector3 centre, Vector3 axis, float eyeR, float seed, float size)
        {
            const int around = 26, tube = 8;
            Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 up = Vector3.Cross(axis, right).normalized;
            int start = V.Count;
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                Vector3 radial = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                float top = Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.5f);
                float tr = eyeR * Mathf.Lerp(0.16f, 0.42f, top * top);
                Vector3 c = centre + axis * eyeR * (0.12f - 0.1f * top) + radial * eyeR * (1.02f + 0.08f * top);
                for (int k = 0; k <= tube; k++)
                {
                    float b = k / (float)tube * Mathf.PI * 2f;
                    Vector3 dir = radial * Mathf.Cos(b) + axis * Mathf.Sin(b);
                    V.Add(c + dir * tr);
                    C.Add(new Color(0f, 0f, 1f, 0f));
                    UV.Add(new Vector2(a * eyeR * size, b * tr * size));
                    UV1.Add(new Vector2(-1f, seed));
                }
                if (i > 0)
                {
                    int b0 = start + (i - 1) * (tube + 1), b1 = start + i * (tube + 1);
                    for (int k = 0; k < tube; k++)
                    {
                        T.Add(b0 + k); T.Add(b1 + k); T.Add(b0 + k + 1);
                        T.Add(b0 + k + 1); T.Add(b1 + k); T.Add(b1 + k + 1);
                    }
                }
            }
        }

        // The siphon: a short open tube.
        static void Tube(List<Vector3> V, List<Color> C, List<Vector2> UV, List<Vector2> UV1, List<int> T,
                         Vector3 basePt, Vector3 dir, float r0, float r1, float length, float seed, float size)
        {
            const int sides = 10, rings = 4;
            int start = V.Count;
            Vector3 side = Vector3.Cross(dir, Vector3.up).normalized, side2 = Vector3.Cross(dir, side).normalized;
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                float r = Mathf.Lerp(r0, r1, t) * (1f + 0.15f * t * t);
                Vector3 c = basePt + dir * length * t;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    V.Add(c + (side * Mathf.Cos(a) + side2 * Mathf.Sin(a)) * r);
                    C.Add(new Color(t > 0.9f ? 0.5f : 0f, 0.4f, 0.6f, 0f));
                    UV.Add(new Vector2(t * length * size, a * r * size));
                    UV1.Add(new Vector2(-1f, seed));
                }
                if (i > 0)
                {
                    int b0 = start + (i - 1) * (sides + 1), b1 = start + i * (sides + 1);
                    for (int k = 0; k < sides; k++)
                    {
                        T.Add(b0 + k); T.Add(b0 + k + 1); T.Add(b1 + k);
                        T.Add(b0 + k + 1); T.Add(b1 + k + 1); T.Add(b1 + k);
                    }
                }
            }
        }

        // An eye cap: part of a unit sphere facing +Z, its uv -1..1 across the face (StarlitCephalopod paints the iris).
        public static Mesh EyeMesh()
        {
            Mesh m;
            if (meshes.TryGetValue("eye", out m) && m != null) return m;
            const int rings = 12, sides = 28;
            const float cap = 78f * Mathf.Deg2Rad;
            float edge = Mathf.Sin(cap);
            var V = new List<Vector3>(); var N = new List<Vector3>(); var C = new List<Color>(); var UV = new List<Vector2>(); var UV1 = new List<Vector2>(); var T = new List<int>();
            V.Add(Vector3.forward); N.Add(Vector3.forward); C.Add(new Color(0, 0, 0, 1)); UV.Add(Vector2.zero); UV1.Add(new Vector2(-1f, 0f));
            for (int i = 1; i <= rings; i++)
            {
                float th = cap * i / rings;
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    Vector3 p = new Vector3(Mathf.Sin(th) * Mathf.Cos(a), Mathf.Sin(th) * Mathf.Sin(a), Mathf.Cos(th));
                    V.Add(p); N.Add(p); C.Add(new Color(0, 0, 0, 1));
                    UV.Add(new Vector2(p.x, p.y) / edge); UV1.Add(new Vector2(-1f, 0f));
                }
            }
            for (int k = 0; k < sides; k++) { T.Add(0); T.Add(1 + k); T.Add(1 + (k + 1) % sides); }
            for (int i = 1; i < rings; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = 1 + (i - 1) * sides + k, a1 = 1 + (i - 1) * sides + (k + 1) % sides;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    T.Add(a0); T.Add(b0); T.Add(a1);
                    T.Add(a1); T.Add(b0); T.Add(b1);
                }
            m = new Mesh { name = "Octopus Eye" };
            m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, UV); m.SetUVs(1, UV1); m.SetTriangles(T, 0);
            m.RecalculateBounds();
            meshes["eye"] = m;
            return m;
        }
    }
}
