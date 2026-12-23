// BoatSkinFx: the living part of a boat skin (BoatModel adds it under the hull).
//
//   every skin   copies the light meter's glow from the hull onto the moving parts,
//                bobs orbs and turns the Shipyard preview's halo to its camera
//   Phoenix      wings breathe, tail plumes sway, embers rise off the boat and a
//                ribbon of fire streams from the longest plume
//   Crane        wings glide up and down, snow glitter falls round the boat, icy
//                contrails stream from both wing tips, the crystal lantern turns
//   Wyrm         rings turn round the pearl, three motes orbit it, the whiskers
//                ripple, stardust drifts off the boat with twinkles among it, two
//                aurora ribbons (violet, teal) stream from the tail, the halo shifts
//                through the aurora colours
//
// Legendary and Mythic skins also answer the dash (BoatSkinFx.Dash), and the Wyrm
// has a head, a tail and a star spirit that move (BoatSkinFx.Wyrm).
//
// The boat stays put and the sea flows past it (OceanController.tideSpeed), so
// anything left behind (embers, ribbons) is carried aft at the tide's speed.
// All light uses StarlitTides/AbilityFx (additive, scaled by AbilityFx.Intensity)
// and is kept soft and mostly above / behind the boat so it never hides a hazard.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class BoatSkinFx : MonoBehaviour
    {
        public SkinStyle style;
        public MeshRenderer hullRenderer;
        public Camera previewCamera;
        public Transform lantern, halo;
        public Vector3 lanternHome;
        public MeshRenderer haloRenderer;
        public Color haloColor;
        public readonly List<Renderer> glowCopies = new List<Renderer>();

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int TintId = Shader.PropertyToID("_TintColor");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static Shader fxShader;
        static Mesh quad;
        static readonly Dictionary<string, Material> fxMats = new Dictionary<string, Material>();

        struct Wing { public Transform t; public Quaternion rest; public float side, amp, speed; }
        struct Sway { public Transform t; public Quaternion rest; public float phase; }
        struct Spin { public Transform t; public Vector3 axis; public float speed; }
        struct Orbit { public Transform t; public Vector3 centre; public float radius, phase, speed; public Quaternion tilt; }
        class Ribbon
        {
            public Transform anchor;
            public LineRenderer line;
            public float life, width;
            public readonly List<Vector3> points = new List<Vector3>();
            public readonly List<float> born = new List<float>();
        }
        class Whisker { public LineRenderer line; public Vector3 root; public float side; }

        readonly List<Wing> wings = new List<Wing>();
        readonly List<Sway> sways = new List<Sway>();
        readonly List<Spin> spins = new List<Spin>();
        readonly List<Orbit> orbits = new List<Orbit>();
        readonly List<Ribbon> ribbons = new List<Ribbon>();
        readonly List<Whisker> whiskers = new List<Whisker>();
        readonly List<ParticleSystem> systems = new List<ParticleSystem>();
        readonly List<Vector2> riseRange = new List<Vector2>();
        MaterialPropertyBlock block;
        Vector3[] scratch = new Vector3[64];
        bool begun;

        // ------------------------------------------------------------------ set up (BoatModel)

        public void AddWing(Transform t, float side, float amp, float speed) { wings.Add(new Wing { t = t, rest = t.localRotation, side = side, amp = amp, speed = speed }); }
        public void AddSway(Transform t, float phase) { sways.Add(new Sway { t = t, rest = t.localRotation, phase = phase }); }
        public void AddSpin(Transform t, Vector3 axis, float speed) { spins.Add(new Spin { t = t, axis = axis.normalized, speed = speed }); }

        public void AddOrbit(Transform t, Vector3 centre, float radius, float phase, Vector3 tiltEuler, float speed)
        {
            orbits.Add(new Orbit { t = t, centre = centre, radius = radius, phase = phase, speed = speed, tilt = Quaternion.Euler(tiltEuler) });
        }

        public void AddRibbon(Transform anchor, Color color, float width, float life)
        {
            var r = new Ribbon { anchor = anchor, width = width, life = life };
            var go = new GameObject("Ribbon " + anchor.name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            r.line = go.AddComponent<LineRenderer>();
            r.line.useWorldSpace = true;
            r.line.sharedMaterial = FxMaterial(4f, color);
            r.line.alignment = LineAlignment.View;
            r.line.numCapVertices = 2;
            r.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.line.receiveShadows = false;
            r.line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.8f), new Keyframe(1f, 0f));
            r.line.widthMultiplier = width;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            r.line.colorGradient = g;
            r.line.positionCount = 0;
            ribbons.Add(r);
        }

        public void AddWhisker(Vector3 root, float side) { AddWhisker(transform, root, side); }

        /// <summary>A whisker on 'parent' (a moving part); 'root' is in the parent's space.</summary>
        public void AddWhisker(Transform parent, Vector3 root, float side)
        {
            var go = new GameObject("Whisker");
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = FxMaterial(4f, new Color(2.2f, 1.7f, 0.8f));
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
            line.widthMultiplier = 0.045f;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            line.colorGradient = g;
            line.positionCount = 12;
            var wk = new Whisker { line = line, root = root, side = side };
            whiskers.Add(wk);
            PoseWhisker(wk, Time.time);
        }

        void PoseWhisker(Whisker w, float t)
        {
            int n = w.line.positionCount;
            if (scratch.Length < n) scratch = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float f = k / (float)(n - 1);
                Vector3 p = w.root + new Vector3(w.side * (0.05f * f + 0.02f * f * f), -0.06f * f, -0.42f * f);
                p.y += Mathf.Sin(t * 2.4f - f * 5f) * 0.05f * f;
                p.x += w.side * Mathf.Sin(t * 1.7f - f * 4f + 1f) * 0.03f * f;
                scratch[k] = p;
            }
            w.line.SetPositions(scratch);
        }

        /// <summary>Called once the parts are in: makes the particles of the skin.</summary>
        public void Begin()
        {
            if (begun) return;
            begun = true;
            block = new MaterialPropertyBlock();
            switch (style)
            {
                case SkinStyle.Phoenix:
                    // Embers rising off the wings and the plumes.
                    Particles("Embers", 0f, new Color(2.4f, 1.1f, 0.35f), new Vector3(0f, 0.85f, -0.2f), new Vector3(1.0f, 0.5f, 1.6f), 16f,
                              new Vector2(1.0f, 1.9f), new Vector2(0.05f, 0.11f), new Vector2(0.6f, 1.2f),
                              Grad(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.15f)), 0.5f);
                    Particles("Sparks", 2f, new Color(2.6f, 1.6f, 0.6f), new Vector3(0f, 1.1f, -0.3f), new Vector3(0.6f, 0.4f, 0.8f), 3f,
                              new Vector2(0.4f, 0.7f), new Vector2(0.18f, 0.28f), new Vector2(0.3f, 0.6f),
                              Grad(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.7f, 0.3f)), 0.2f);
                    break;
                case SkinStyle.Crane:
                    // Snow glitter falling round the boat, and glints flashing on the wings.
                    Particles("Snow", 2f, new Color(1.1f, 1.5f, 2.1f), new Vector3(0f, 1.9f, -0.2f), new Vector3(2.2f, 0.3f, 2.6f), 14f,
                              new Vector2(2.0f, 3.0f), new Vector2(0.07f, 0.14f), new Vector2(-0.6f, -0.35f),
                              Grad(new Color(1f, 1f, 1f), new Color(0.75f, 0.88f, 1f)), 0.35f);
                    Particles("Frost Glints", 2f, new Color(1.4f, 1.9f, 2.6f), new Vector3(0f, 0.85f, 0f), new Vector3(1.6f, 0.5f, 1.2f), 6f,
                              new Vector2(0.35f, 0.6f), new Vector2(0.14f, 0.24f), new Vector2(0f, 0.1f),
                              Grad(new Color(1f, 1f, 1f), new Color(0.8f, 0.92f, 1f)), 0f);
                    break;
                case SkinStyle.Wyrm:
                    // Stardust in every colour of the nebula, and twinkles among it.
                    Particles("Stardust", 0f, new Color(1.5f, 1.4f, 1.9f), new Vector3(0f, 0.95f, -0.1f), new Vector3(1.1f, 0.7f, 2.0f), 22f,
                              new Vector2(1.5f, 2.6f), new Vector2(0.04f, 0.09f), new Vector2(0.05f, 0.3f),
                              Rainbow(), 0.4f);
                    Particles("Twinkles", 2f, new Color(1.8f, 1.6f, 2.4f), new Vector3(0f, 1.0f, -0.2f), new Vector3(1.4f, 0.9f, 2.2f), 6f,
                              new Vector2(0.45f, 0.8f), new Vector2(0.2f, 0.34f), new Vector2(0f, 0.1f),
                              Rainbow(), 0.1f);
                    break;
            }
            BeginDash();
            BeginWyrm();
        }

        static Gradient Grad(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        static Gradient Rainbow()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.45f, 0.85f), 0f), new GradientColorKey(new Color(0.65f, 0.5f, 1f), 0.3f),
                              new GradientColorKey(new Color(0.4f, 0.9f, 1f), 0.6f), new GradientColorKey(new Color(1f, 0.85f, 0.5f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        void Particles(string name, float mode, Color hdr, Vector3 centre, Vector3 box, float rate, Vector2 life, Vector2 size, Vector2 rise, Gradient colours, float noise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = centre;
            go.layer = gameObject.layer;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
            main.maxParticles = 120;
            var emission = ps.emission;
            emission.rateOverTime = rate * (previewCamera != null ? 1.2f : 1f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, mode > 1.5f
                ? new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f))
                : new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.8f;
                n.scrollSpeed = 0.4f;
            }
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxMaterial(mode, hdr);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            systems.Add(ps);
            riseRange.Add(rise);
        }

        // ------------------------------------------------------------------ shared light materials

        public static Mesh QuadMesh
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "Skin Fx Quad" };
                quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
                quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                quad.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
                quad.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
                quad.RecalculateBounds();
                return quad;
            }
        }

        public static Material HaloMaterial(Color color) { return FxMaterial(0f, color); }

        internal static Material FxMaterial(float mode, Color color)
        {
            string key = mode + "|" + color;
            Material m;
            if (fxMats.TryGetValue(key, out m) && m != null) return m;
            if (fxShader == null) fxShader = Resources.Load<Shader>("StarlitAbilityFx");
            m = new Material(fxShader != null ? fxShader : Shader.Find("Hidden/InternalErrorShader")) { name = "Skin Fx " + mode };
            m.SetFloat(ModeId, mode);
            m.SetColor(ColorId, color * AbilityFx.Intensity);
            fxMats[key] = m;
            return m;
        }

        // ------------------------------------------------------------------ every frame

        Vector3 Drift()
        {
            if (previewCamera != null) return new Vector3(0f, 0f, -1.6f);
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 4f;
            return new Vector3(0f, 0f, -tide * 0.9f);
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            float pulse = DashPulse;

            // A dash: the phoenix throws its wings up and beats them hard, the crane sweeps them back.
            foreach (Wing w in wings)
            {
                Quaternion dash = Quaternion.identity;
                float amp = w.amp, speed = w.speed;
                if (style == SkinStyle.Phoenix)
                {
                    dash = Quaternion.AngleAxis(w.side * 24f * pulse, Vector3.forward);
                    amp *= 1f + 1.4f * pulse; speed *= 1f + 2.2f * pulse;
                }
                else if (style == SkinStyle.Crane)
                {
                    dash = Quaternion.AngleAxis(w.side * 30f * pulse, Vector3.up) * Quaternion.AngleAxis(-w.side * 8f * pulse, Vector3.forward);
                    amp *= 1f - 0.7f * pulse;
                }
                w.t.localRotation = w.rest * dash * Quaternion.AngleAxis(w.side * amp * Mathf.Sin(t * speed * 2f), Vector3.forward);
            }
            foreach (Sway s in sways)
                s.t.localRotation = s.rest * Quaternion.Euler(Mathf.Sin(t * 1.3f + s.phase) * 4f, Mathf.Sin(t * 0.9f + s.phase) * 7f, 0f);
            foreach (Spin s in spins) s.t.Rotate(s.axis, s.speed * (1f + 5f * pulse) * dt, Space.Self);
            foreach (Orbit o in orbits)
            {
                float a = o.phase + t * o.speed;
                o.t.localPosition = o.centre + o.tilt * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * o.radius;
            }

            if (lantern != null)
            {
                if (style == SkinStyle.Wyrm)
                    lantern.localScale = lanternScale * (1f + 0.06f * Mathf.Sin(t * 2.2f) + 0.35f * pulse);
                if (style == SkinStyle.Phoenix || style == SkinStyle.Wyrm)
                    lantern.localPosition = lanternHome + Vector3.up * (0.03f * Mathf.Sin(t * 1.6f));
                else if (style == SkinStyle.Crane)
                    lantern.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 5f, t * 30f, 0f);
            }

            foreach (Whisker w in whiskers) PoseWhisker(w, t);

            Vector3 drift = Drift();
            for (int i = 0; i < systems.Count; i++)
            {
                var vel = systems[i].velocityOverLifetime;
                vel.z = new ParticleSystem.MinMaxCurve(drift.z - 0.15f, drift.z + 0.15f);
            }
            foreach (Ribbon r in ribbons)
            {
                r.line.widthMultiplier = r.width * (1f + 1.3f * pulse);
                UpdateRibbon(r, t, dt, drift);
            }
            UpdateDash(t, dt, drift);
            UpdateWyrm(t, dt, pulse);
        }

        void UpdateRibbon(Ribbon r, float t, float dt, Vector3 drift)
        {
            for (int i = 0; i < r.points.Count; i++) r.points[i] += (drift + Vector3.up * 0.05f) * dt;
            while (r.born.Count > 0 && t - r.born[0] > r.life) { r.born.RemoveAt(0); r.points.RemoveAt(0); }
            Vector3 head = r.anchor.position;
            if (r.points.Count == 0 || (head - r.points[r.points.Count - 1]).sqrMagnitude > 0.0016f)
            {
                r.points.Add(head);
                r.born.Add(t);
                if (r.points.Count > 60) { r.points.RemoveAt(0); r.born.RemoveAt(0); }
            }
            int n = r.points.Count + 1;
            if (scratch.Length < n) scratch = new Vector3[n];
            // Newest first: the line is wide at the anchor and fades away aft.
            scratch[0] = head;
            for (int i = 0; i < r.points.Count; i++) scratch[i + 1] = r.points[r.points.Count - 1 - i];
            r.line.positionCount = n;
            r.line.SetPositions(scratch);
        }

        void LateUpdate()
        {
            if (block == null) block = new MaterialPropertyBlock();

            // The light meter's glow through the paper, onto the moving parts too.
            if (hullRenderer != null && glowCopies.Count > 0)
            {
                hullRenderer.GetPropertyBlock(block);
                Color e = block.GetColor(EmissionId);
                block.Clear();
                block.SetColor(EmissionId, e);
                foreach (Renderer r in glowCopies) if (r != null) r.SetPropertyBlock(block);
            }

            if (halo != null && lantern != null)
            {
                halo.position = lantern.position;
                if (previewCamera != null) halo.rotation = previewCamera.transform.rotation;
                if (haloRenderer != null)
                {
                    float t = Time.time;
                    Color c = haloColor;
                    if (style == SkinStyle.Wyrm)
                    {
                        Color aurora = Rarities.Aurora(t * 0.8f);
                        c = new Color(aurora.r, aurora.g, aurora.b) * 2.8f;
                    }
                    else if (style == SkinStyle.Phoenix) c *= 0.85f + 0.15f * Mathf.PerlinNoise(t * 3f, 0.3f) * 2f;
                    else c *= 0.92f + 0.08f * Mathf.Sin(t * 1.5f);
                    c *= 1f + 1.6f * DashPulse;
                    block.Clear();
                    if (previewCamera != null) block.SetColor(ColorId, c * 0.5f * AbilityFx.Intensity);
                    else block.SetColor(TintId, c);
                    haloRenderer.SetPropertyBlock(block);
                }
            }
        }
    }
}
