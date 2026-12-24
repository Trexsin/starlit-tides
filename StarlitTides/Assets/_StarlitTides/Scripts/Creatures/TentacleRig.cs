// TentacleRig: one octopus arm that bends, curls and whips, built and bent in code.
//
// The arm is a spine of joints running out along the rig's local +Z, its
// suckers on the local -Y side. Its shape comes from a few readable numbers
// (Pose) rather than physics, so every attack moves the same way every time
// and the warnings can match it exactly:
//
//   curl      how far the whole arm bends toward its suckers (radians end to end)
//   tipCurl   extra curl gathered toward the tip: the spiral an octopus arm
//             rolls into (tipPower says how close to the tip it gathers)
//   side      a sideways bend; twist turns the bend plane along the arm
//   wave      a travelling wave of bending, base to tip (the slow writhe, or a
//             whip when fast and strong); sway is the same sideways
//   root      the part of the arm (0..1 from the base) kept dead straight, with
//             none of the above: an arm coming up out of the sea keeps that part
//             hidden under the water
//   bend      a fold right after the root (radians, toward the suckers), over
//             bendSpan of the length: how an arm out of the sea slams down flat
//
// The skin is a tapered tube swept along the spine, flattened a little on the
// sucker side, with two staggered rows of sucker cups and, near the base, a
// flap of the web that joins the arms. It is modelled straight once and bent
// every frame: each vertex keeps the joint it hangs from and its offset in
// that joint's frame. No bones and no physics; the hit test (Hits) reads the
// same spine, so what you see is exactly what hits.
// Painted by StarlitCephalopod.shader (see its header for the vertex data).

using UnityEngine;

namespace StarlitTides
{
    public class TentacleRig : MonoBehaviour
    {
        [System.Serializable]
        public struct Pose
        {
            public float curl, tipCurl, tipPower, side, twist;
            public float wave, sway, waveLength, waveSpeed, phase;
            public float root, bend, bendSpan;

            public static Pose Rest
            {
                get { return new Pose { curl = 0.6f, tipCurl = 7f, tipPower = 3f, wave = 0.5f, sway = 0.25f, waveLength = 1.1f, waveSpeed = 1.6f }; }
            }

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                return new Pose
                {
                    curl = Mathf.LerpUnclamped(a.curl, b.curl, t), tipCurl = Mathf.LerpUnclamped(a.tipCurl, b.tipCurl, t),
                    tipPower = Mathf.LerpUnclamped(a.tipPower, b.tipPower, t), side = Mathf.LerpUnclamped(a.side, b.side, t),
                    twist = Mathf.LerpUnclamped(a.twist, b.twist, t), wave = Mathf.LerpUnclamped(a.wave, b.wave, t),
                    sway = Mathf.LerpUnclamped(a.sway, b.sway, t), waveLength = Mathf.LerpUnclamped(a.waveLength, b.waveLength, t),
                    waveSpeed = Mathf.LerpUnclamped(a.waveSpeed, b.waveSpeed, t), phase = Mathf.LerpUnclamped(a.phase, b.phase, t),
                    root = Mathf.LerpUnclamped(a.root, b.root, t), bend = Mathf.LerpUnclamped(a.bend, b.bend, t),
                    bendSpan = Mathf.LerpUnclamped(a.bendSpan, b.bendSpan, t),
                };
            }
        }

        [System.Serializable]
        public class Shape
        {
            public float length = 8f;
            public float baseRadius = 0.4f;
            public float tipRadius = 0.025f;
            [Tooltip("How the arm thins: 1 = evenly, below 1 = stays thick and muscular, then whips to the tip.")]
            public float taper = 1.15f;
            [Tooltip("Spine joints (more = smoother curls). Packed tighter toward the tip.")]
            public int joints = 40;
            public int sides = 12;
            [Tooltip("Sucker cup radius as a share of the arm's radius there (0 = no cups, the glow mask only).")]
            public float suckerSize = 0.42f;
            public bool hooks;      // a bone claw in each sucker along the middle of the arm
            [Tooltip("Distance between cups in a row, in cup radii.")]
            public float suckerSpacing = 2.5f;
            [Tooltip("Cups stop this far out (0..1): the last few are too small to see.")]
            public float suckerTo = 0.88f;
            [Tooltip("Web flap width at the base (m) on each side; 0 = none.")]
            public float webWidth;
            [Tooltip("How far out the web reaches (0..1 of the length).")]
            public float webReach = 0.2f;
            [Tooltip("Metres added to the pattern coordinate, so a body's patterns run on into its arms.")]
            public float patternOffset;
            public int seed;
        }

        public Pose pose = Pose.Rest;
        [Tooltip("Bend the arm every frame from 'pose' (off when something else calls Refresh).")]
        public bool animate = true;
        public float timeOffset;

        public Shape shape;
        public int JointCount { get { return n; } }
        public float Length { get { return shape.length; } }
        public Renderer Renderer { get { return meshRenderer; } }

        // spine
        int n;
        float[] us, radii;
        Vector3[] jp, jr, ju, jf;           // joint position, right, up, forward (rig local)
        // skin
        Mesh mesh;
        MeshRenderer meshRenderer;
        Vector3[] verts, norms;
        int[] vj;                           // joint each vertex hangs from
        float[] vf;                         // and how far toward the next one
        Vector3[] vo, vn;                   // offset and normal in that joint's frame (x right, y up, z along)
        MaterialPropertyBlock block;
        float wave = -1f, mood, glow = 1f;
        bool blockDirty = true;

        static readonly int WaveId = Shader.PropertyToID("_Wave"), MoodId = Shader.PropertyToID("_Mood"), FadeId = Shader.PropertyToID("_GlowFade");

        /// <summary>Makes an arm under 'parent' (its base at the parent's origin, reaching along its +Z).</summary>
        public static TentacleRig Create(Transform parent, Shape shape, Material material, string name = "Arm")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<TentacleRig>();
            rig.shape = shape;
            rig.Build(material);
            return rig;
        }

        void Awake()
        {
            // A pooled copy shares its template's mesh and has none of the build data: give it its own.
            Transform old = transform.Find("Skin");
            if (old == null || verts != null || shape == null) return;
            MeshRenderer r = old.GetComponent<MeshRenderer>();
            Material mat = r != null ? r.sharedMaterial : null;
            old.name = "Skin (template)";
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
            Build(mat);
        }

        /// <summary>The telegraph: a bright band at 0 (base) .. 1 (tip); below 0 = off.</summary>
        public float Wave { get { return wave; } set { if (value != wave) { wave = value; blockDirty = true; } } }
        /// <summary>0 angry .. 1 calm (the glow colours).</summary>
        public float Mood { get { return mood; } set { if (value != mood) { mood = value; blockDirty = true; } } }
        /// <summary>1 = full glow, 0 = dark (stunned, leaving).</summary>
        public float Glow { get { return glow; } set { if (value != glow) { glow = value; blockDirty = true; } } }

        // ------------------------------------------------------------------ build

        float RadiusAt(float u)
        {
            Shape s = shape;
            float swell = 1f + 0.08f * Mathf.Exp(-u * u / 0.004f);          // a touch thicker where it leaves the body
            return (s.tipRadius + (s.baseRadius - s.tipRadius) * Mathf.Pow(1f - u, Mathf.Max(0.3f, s.taper))) * swell;
        }

        void Build(Material material)
        {
            Shape s = shape;
            n = Mathf.Max(6, s.joints);
            us = new float[n]; radii = new float[n];
            jp = new Vector3[n]; jr = new Vector3[n]; ju = new Vector3[n]; jf = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)(n - 1);
                us[i] = 1f - Mathf.Pow(1f - k, 1.45f);
                radii[i] = RadiusAt(us[i]);
            }

            V.Clear(); Nn.Clear(); J.Clear(); F.Clear(); C.Clear(); UV.Clear(); UV1.Clear(); T.Clear(); vo_.Clear(); vn_.Clear();
            float seed = (s.seed * 0.137f) % 1f;

            // Pattern coordinate along the arm: cells shrink with the arm (up to 4x near the tip).
            float[] pat = new float[n];
            for (int i = 1; i < n; i++)
            {
                float ds = (us[i] - us[i - 1]) * s.length;
                float rm = 0.5f * (radii[i] + radii[i - 1]);
                pat[i] = pat[i - 1] + ds * Mathf.Clamp(s.baseRadius / Mathf.Max(0.001f, rm), 1f, 4f) * 0.6f;
            }

            void Add(int j, float f, Vector3 o, Vector3 nrm, Color c, Vector2 uv, float along)
            {
                V.Add(Vector3.zero); Nn.Add(Vector3.zero);
                J.Add(j); F.Add(f); vo_.Add(o); vn_.Add(nrm.normalized);
                C.Add(c); UV.Add(uv); UV1.Add(new Vector2(along, seed));
            }

            // ---- the tube ----
            int sides = Mathf.Max(5, s.sides);
            int ring = sides + 1;
            for (int i = 0; i < n; i++)
            {
                float r = radii[i];
                float dr = i < n - 1 ? (radii[i + 1] - radii[i]) / Mathf.Max(0.001f, (us[i + 1] - us[i]) * s.length)
                                     : (radii[i] - radii[i - 1]) / Mathf.Max(0.001f, (us[i] - us[i - 1]) * s.length);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f - Mathf.PI * 0.5f;   // seam on the top
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float wy = sa < 0f ? 0.8f : 1f;                                  // flatter on the sucker side
                    Vector3 o = new Vector3(ca * r, sa * r * wy, 0f);
                    Vector3 nrm = new Vector3(ca / 1f, sa / wy, -dr);
                    float oral = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, -0.75f, sa));
                    Add(i, 0f, o, nrm, new Color(0f, oral, 1f - oral * 0.6f, 0f),
                        new Vector2(pat[i] + s.patternOffset, k / (float)sides * Mathf.PI * 2f * s.baseRadius), us[i]);
                }
                if (i > 0)
                {
                    int b0 = (i - 1) * ring, b1 = i * ring;
                    for (int k = 0; k < sides; k++)
                    {
                        T.Add(b0 + k); T.Add(b0 + k + 1); T.Add(b1 + k);
                        T.Add(b0 + k + 1); T.Add(b1 + k + 1); T.Add(b1 + k);
                    }
                }
            }
            // tip and base caps
            {
                int tip = V.Count;
                Add(n - 1, 0f, new Vector3(0f, 0f, radii[n - 1] * 0.6f), Vector3.forward, new Color(0f, 0f, 1f, 0f), new Vector2(pat[n - 1] + s.patternOffset, 0f), 1f);
                int last = (n - 1) * ring;
                for (int k = 0; k < sides; k++) { T.Add(last + k); T.Add(last + k + 1); T.Add(tip); }
                int baseC = V.Count;
                Add(0, 0f, new Vector3(0f, 0f, -radii[0] * 0.3f), Vector3.back, new Color(0f, 0f, 1f, 0f), new Vector2(s.patternOffset, 0f), 0f);
                for (int k = 0; k < sides; k++) { T.Add(k); T.Add(baseC); T.Add(k + 1); }
            }

            // ---- sucker cups: two staggered rows on the underside ----
            if (s.suckerSize > 0f)
            {
                const int cupSides = 9;
                for (int row = 0; row < 2; row++)
                {
                    float a = -Mathf.PI * 0.5f + (row == 0 ? -0.43f : 0.43f);
                    float u = 0.025f + (row == 0 ? 0f : 0.5f) * s.suckerSpacing * s.suckerSize * RadiusAt(0.03f) / s.length;
                    while (u < s.suckerTo)
                    {
                        float r = RadiusAt(u);
                        float sr = s.suckerSize * r;
                        if (sr < 0.012f) break;
                        AddCup(u, a, r, sr, cupSides, V, T, Add, pat, s);
                        u += s.suckerSpacing * sr / s.length;
                    }
                }
            }

            // ---- the web: a flap on each side near the base, sagging a little ----
            if (s.webWidth > 0f && s.webReach > 0f)
            {
                const int rows = 9, cols = 3;
                for (int side = -1; side <= 1; side += 2)
                    for (int face = 0; face < 2; face++)
                    {
                        int start = V.Count;
                        for (int i = 0; i < rows; i++)
                        {
                            float u = s.webReach * i / (rows - 1f);
                            float w = s.webWidth * Mathf.Pow(Mathf.Max(0f, 1f - u / s.webReach), 0.75f);
                            float r = RadiusAt(u) * 0.85f;
                            int j; float f; Locate(u, out j, out f);
                            for (int c = 0; c <= cols; c++)
                            {
                                float x = r + w * c / cols;
                                float sag = -w * 0.18f * Mathf.Sin(Mathf.PI * c / cols) - w * 0.1f * c / cols;
                                Vector3 o = new Vector3(side * x, sag + (face == 0 ? 0.01f : -0.01f) * r, 0f);
                                Vector3 nrm = face == 0 ? Vector3.up : Vector3.down;
                                Add(j, f, o, nrm, new Color(0f, face == 0 ? 0.15f : 0.8f, 0.8f, 0f),
                                    new Vector2(u * s.length + s.patternOffset, side * x), u);
                            }
                        }
                        for (int i = 1; i < rows; i++)
                            for (int c = 0; c < cols; c++)
                            {
                                int a0 = start + (i - 1) * (cols + 1) + c, a1 = a0 + 1, b0 = a0 + cols + 1, b1 = b0 + 1;
                                bool flip = (side > 0) == (face == 0);
                                if (flip) { T.Add(a0); T.Add(b0); T.Add(a1); T.Add(a1); T.Add(b0); T.Add(b1); }
                                else { T.Add(a0); T.Add(a1); T.Add(b0); T.Add(a1); T.Add(b1); T.Add(b0); }
                            }
                    }
            }

            verts = V.ToArray(); norms = Nn.ToArray();
            vj = J.ToArray(); vf = F.ToArray(); vo = vo_.ToArray(); vn = vn_.ToArray();

            mesh = new Mesh { name = name };
            mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.MarkDynamic();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(C);
            mesh.SetUVs(0, UV);
            mesh.SetUVs(1, UV1);
            mesh.SetTriangles(T, 0);

            var skin = new GameObject("Skin");
            skin.transform.SetParent(transform, false);
            skin.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = skin.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            block = new MaterialPropertyBlock();

            Refresh(Time.time + timeOffset);
        }

        // Scratch lists for Build, shared by every arm: vertices, normals, joints and how far toward the next,
        // colours, pattern and arm coordinates, triangles, and the offsets and normals in joint frames.
        static readonly System.Collections.Generic.List<Vector3> V = new System.Collections.Generic.List<Vector3>(), Nn = new System.Collections.Generic.List<Vector3>(),
            vo_ = new System.Collections.Generic.List<Vector3>(), vn_ = new System.Collections.Generic.List<Vector3>();
        static readonly System.Collections.Generic.List<int> J = new System.Collections.Generic.List<int>(), T = new System.Collections.Generic.List<int>();
        static readonly System.Collections.Generic.List<float> F = new System.Collections.Generic.List<float>();
        static readonly System.Collections.Generic.List<Color> C = new System.Collections.Generic.List<Color>();
        static readonly System.Collections.Generic.List<Vector2> UV = new System.Collections.Generic.List<Vector2>(), UV1 = new System.Collections.Generic.List<Vector2>();

        delegate void Adder(int j, float f, Vector3 o, Vector3 nrm, Color c, Vector2 uv, float along);

        void AddCup(float u, float a, float r, float sr, int sides, System.Collections.Generic.List<Vector3> V, System.Collections.Generic.List<int> T,
                    Adder add, float[] pat, Shape s)
        {
            int j; float f; Locate(u, out j, out f);
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector3 nOut = new Vector3(ca, sa * 0.8f, 0f).normalized;          // the surface normal there
            Vector3 surf = new Vector3(ca * r, sa * r * 0.8f, 0f);
            Vector3 t1 = Vector3.forward;
            Vector3 t2 = Vector3.Cross(nOut, t1).normalized;
            float h = sr * 0.5f;
            float patU = Mathf.Lerp(pat[Mathf.Clamp(j, 0, n - 1)], pat[Mathf.Min(j + 1, n - 1)], f) + s.patternOffset;
            int start = V.Count;
            // base ring (sunk into the arm), rim, lip, and the cup's centre
            float[] rad = { sr, sr * 0.9f, sr * 0.55f };
            float[] hgt = { -sr * 0.25f, h, h * 0.9f };
            float[] glow = { 0.32f, 1f, 0.8f };
            for (int ringI = 0; ringI < 3; ringI++)
                for (int k = 0; k < sides; k++)
                {
                    float b = k / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = t1 * Mathf.Cos(b) + t2 * Mathf.Sin(b);
                    Vector3 o = surf + nOut * hgt[ringI] + dir * rad[ringI];
                    Vector3 nrm = ringI == 0 ? (dir + nOut * 0.3f) : ringI == 1 ? (nOut + dir * 0.6f) : (nOut - dir * 0.4f);
                    add(j, f, o, nrm, new Color(glow[ringI], 1f, 0f, 0f), new Vector2(patU, b * sr), u);
                }
            int centre = V.Count;
            add(j, f, surf + nOut * sr * 0.05f, nOut, new Color(0.35f, 1f, 0f, 0f), new Vector2(patU, 0f), u);
            for (int ringI = 0; ringI < 2; ringI++)
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    int a0 = start + ringI * sides + k, a1 = start + ringI * sides + k1;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    T.Add(a0); T.Add(a1); T.Add(b0);
                    T.Add(a1); T.Add(b1); T.Add(b0);
                }
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                T.Add(start + 2 * sides + k); T.Add(start + 2 * sides + k1); T.Add(centre);
            }

            // A hook: a curved claw rising from the cup and raking back toward the body, its tip lit.
            if (s.hooks && u > 0.1f && u < 0.72f)
            {
                const int hs = 5, hr = 5;
                int hStart = V.Count;
                Vector3 p = surf + nOut * sr * 0.02f;
                Vector3 dir = nOut;
                float len = sr * 1.15f, hookR = sr * 0.2f;
                for (int i = 0; i <= hr; i++)
                {
                    float t = i / (float)hr;
                    Vector3 s1 = Vector3.Cross(dir, t2).normalized, s2 = t2;
                    float rr = hookR * Mathf.Pow(1f - t, 1.1f) + sr * 0.01f;
                    for (int k = 0; k <= hs; k++)
                    {
                        float b = k / (float)hs * Mathf.PI * 2f;
                        Vector3 d2 = s1 * Mathf.Cos(b) + s2 * Mathf.Sin(b);
                        add(j, f, p + d2 * rr, d2, new Color(Mathf.Lerp(0.55f, 0.95f, t * t), 1f, 0f, 0f), new Vector2(patU, b * rr), u);
                    }
                    p += dir * (len / hr);
                    dir = (dir - t1 * 0.38f).normalized;
                    if (i > 0)
                    {
                        int b0 = hStart + (i - 1) * (hs + 1), b1 = hStart + i * (hs + 1);
                        for (int k = 0; k < hs; k++)
                        {
                            T.Add(b0 + k); T.Add(b1 + k); T.Add(b0 + k + 1);
                            T.Add(b0 + k + 1); T.Add(b1 + k); T.Add(b1 + k + 1);
                        }
                    }
                }
            }
        }

        // The joint just before 'u' and how far toward the next one.
        void Locate(float u, out int j, out float f)
        {
            j = 0;
            while (j < n - 2 && us[j + 1] < u) j++;
            f = Mathf.Clamp01((u - us[j]) / Mathf.Max(1e-5f, us[j + 1] - us[j]));
        }

        // ------------------------------------------------------------------ bend

        void LateUpdate()
        {
            if (animate) Refresh(Time.time + timeOffset);
            else if (blockDirty) ApplyBlock();
        }

        /// <summary>Solves the spine from 'pose' at time 't' and bends the skin onto it.</summary>
        public void Refresh(float t)
        {
            if (mesh == null) return;
            Solve(t);
            SetBounds();
            if (!skinDue) { skinDue = true; due.Add(this); }
            if (blockDirty) ApplyBlock();
        }

        // Bending the skin is the costly part (every vertex, on the CPU), so it waits until the cameras are
        // in their final place for the frame and is done only for the arms one of them can see.
        static readonly System.Collections.Generic.List<TentacleRig> due = new System.Collections.Generic.List<TentacleRig>();
        static readonly Plane[] planes = new Plane[6];
        bool skinDue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            due.Clear();
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= SkinVisible;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += SkinVisible;
        }

        static void SkinVisible(UnityEngine.Rendering.ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            if (due.Count == 0) return;
            foreach (Camera cam in cameras)
            {
                if (cam == null) continue;
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                for (int i = due.Count - 1; i >= 0; i--)
                {
                    TentacleRig rig = due[i];
                    bool gone = rig == null || rig.mesh == null || rig.meshRenderer == null;
                    if (!gone)
                    {
                        if (!rig.meshRenderer.enabled || !rig.meshRenderer.gameObject.activeInHierarchy) continue;
                        if (!GeometryUtility.TestPlanesAABB(planes, rig.meshRenderer.bounds)) continue;
                        rig.Skin();
                        rig.skinDue = false;
                    }
                    due[i] = due[due.Count - 1];
                    due.RemoveAt(due.Count - 1);
                }
            }
        }

        void Solve(float t)
        {
            Pose p = pose;
            float L = shape.length;
            Quaternion q = Quaternion.identity;
            Vector3 pos = Vector3.zero;
            jp[0] = pos; jr[0] = Vector3.right; ju[0] = Vector3.up; jf[0] = Vector3.forward;
            float tp = Mathf.Max(0.5f, p.tipPower);
            float span = p.bendSpan > 0.001f ? p.bendSpan : 0.12f;
            for (int i = 1; i < n; i++)
            {
                float u0 = us[i - 1], u1 = us[i], du = u1 - u0, um = 0.5f * (u0 + u1);
                float ph = um * p.waveLength * Mathf.PI * 2f - t * p.waveSpeed + p.phase;
                float grow = 0.25f + 0.75f * um;
                // The share of this segment past the straight root, and the share inside the fold
                // (worked out exactly, so the fold turns by 'bend' however the joints fall).
                float on = p.root > 0f ? Mathf.Clamp01((u1 - p.root) / Mathf.Max(1e-5f, du)) : 1f;
                float fold = p.bend != 0f ? Mathf.Max(0f, Mathf.Min(u1, p.root + span) - Mathf.Max(u0, p.root)) / span * p.bend / Mathf.Max(1e-5f, du) : 0f;
                float k = on * (p.curl + p.tipCurl * Mathf.Pow(um, tp) + p.wave * Mathf.Sin(ph) * grow) + fold;
                float ks = on * (p.side + p.sway * Mathf.Cos(ph * 0.8f + 1.3f) * grow);
                float tw = on * p.twist;
                const float Deg = Mathf.Rad2Deg;
                Quaternion half = q * Quaternion.Euler(k * du * 0.5f * Deg, ks * du * 0.5f * Deg, tw * du * 0.5f * Deg);
                pos += half * Vector3.forward * (du * L);
                q = q * Quaternion.Euler(k * du * Deg, ks * du * Deg, tw * du * Deg);
                jp[i] = pos; jr[i] = q * Vector3.right; ju[i] = q * Vector3.up; jf[i] = q * Vector3.forward;
            }
        }

        void Skin()
        {
            int count = verts.Length;
            for (int v = 0; v < count; v++)
            {
                int j = vj[v];
                float f = vf[v];
                Vector3 o = vo[v], nn = vn[v];
                Vector3 p, r, u, w;
                if (f <= 0f) { p = jp[j]; r = jr[j]; u = ju[j]; w = jf[j]; }
                else
                {
                    int k = j + 1;
                    p = jp[j] + (jp[k] - jp[j]) * f;
                    r = jr[j] + (jr[k] - jr[j]) * f;
                    u = ju[j] + (ju[k] - ju[j]) * f;
                    w = jf[j] + (jf[k] - jf[j]) * f;
                }
                verts[v] = new Vector3(p.x + r.x * o.x + u.x * o.y + w.x * o.z,
                                       p.y + r.y * o.x + u.y * o.y + w.y * o.z,
                                       p.z + r.z * o.x + u.z * o.y + w.z * o.z);
                norms[v] = new Vector3(r.x * nn.x + u.x * nn.y + w.x * nn.z,
                                       r.y * nn.x + u.y * nn.y + w.y * nn.z,
                                       r.z * nn.x + u.z * nn.y + w.z * nn.z);
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
        }

        void SetBounds()
        {
            Vector3 min = jp[0], max = jp[0];
            for (int i = 1; i < n; i++) { min = Vector3.Min(min, jp[i]); max = Vector3.Max(max, jp[i]); }
            float pad = shape.baseRadius * 1.6f + shape.webWidth;
            mesh.bounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one * pad * 2f);
        }

        void ApplyBlock()
        {
            blockDirty = false;
            if (meshRenderer == null) return;
            meshRenderer.GetPropertyBlock(block);
            block.SetFloat(WaveId, wave);
            block.SetFloat(MoodId, mood);
            block.SetFloat(FadeId, glow);
            meshRenderer.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------------ reading the spine

        /// <summary>A joint's position in the world (0 = base).</summary>
        public Vector3 JointWorld(int i) { return transform.TransformPoint(jp[Mathf.Clamp(i, 0, n - 1)]); }
        /// <summary>The arm's radius at a joint (scaled with the rig).</summary>
        public float JointRadius(int i) { return radii[Mathf.Clamp(i, 0, n - 1)] * transform.lossyScale.x; }
        public Vector3 TipWorld { get { return JointWorld(n - 1); } }

        /// <summary>True if the arm touches a sphere at 'point' of radius 'pad'. Parts of the arm higher than
        /// 'safeHeight' above the water (an arch over the boat) don't count.</summary>
        public bool Hits(Vector3 point, float pad, float safeHeight = 1.1f)
        {
            float scale = transform.lossyScale.x;
            OceanController ocean = OceanController.Instance;
            float water = ocean != null ? ocean.GetWaterHeight(point) : 0f;
            Vector3 a = JointWorld(0);
            for (int i = 1; i < n; i++)
            {
                Vector3 b = JointWorld(i);
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                Vector3 c = a + ab * t;
                float r = Mathf.Lerp(radii[i - 1], radii[i], t) * scale;
                if (c.y - r - water < safeHeight && (c - point).magnitude - r < pad) return true;
                a = b;
            }
            return false;
        }
    }
}
