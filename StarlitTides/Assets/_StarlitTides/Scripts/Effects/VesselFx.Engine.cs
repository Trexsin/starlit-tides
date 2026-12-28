// VesselFx.Engine: the Night Blade's engine, and its dash, "Afterburner".
//
//   always    three thin ion plumes hum behind the engines and lengthen a little with speed;
//             the five shutters over the big one turn; the neon breathes; two thin lines of light trail from the wing tips
//   on dash   0.00 s  the shutters spin up, the fins fold back, the hull planes flat, the neon flares
//             0.00 s  the afterburner lights: a tight, straight plume stabs out of the engine,
//             -0.4 s  longer than the boat, electric blue at the nozzle and hot pink at the tip,
//                     with a chain of white shock diamonds standing in it; the side jets burn blue
//             0.00 s  thin streaks of ions shoot out along it; then the plume snaps back
//             -1.0 s
//
// How the racer itself moves (wings, fins, prow, rolls, power-up): VesselFx.Racer.
//
// The flames are one small tube mesh drawn with StarlitTides/JetFlame, two shells to the big
// engine and one to each side jet (Form III has four of those); an anchor's scale sizes its flame. The clock is VesselFx's own, so the plume also burns on the
// Shipyard's stage while the game stands still.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        class Flame { public Transform t; public Material mat; public float width, idle, full, seed; public bool core, side; }
        class LightLine { public Transform tip; public LineRenderer line; public readonly List<Vector3> pts = new List<Vector3>(); public readonly List<float> born = new List<float>(); }

        const float BoostRise = 0.05f, BoostHold = 0.42f, BoostEnd = 1.05f, LineEvery = 0.02f;
        static readonly int HotId = Shader.PropertyToID("_Hot"), MidId = Shader.PropertyToID("_Mid"), TipId = Shader.PropertyToID("_Tip");
        static readonly int WhipId = Shader.PropertyToID("_Whip"), SpeedId = Shader.PropertyToID("_Speed"), StretchId = Shader.PropertyToID("_Stretch");
        static readonly int DiamondsId = Shader.PropertyToID("_Diamonds"), SeedId = Shader.PropertyToID("_Seed"), ClockId = Shader.PropertyToID("_Clock");
        static Mesh flameMesh;

        readonly List<Flame> flames = new List<Flame>();
        readonly List<LightLine> lightLines = new List<LightLine>();
        readonly List<Transform> nozzles = new List<Transform>();
        Transform shutters, finL, finR, heatRing;
        Material neonMat, heatMat;
        Color neonBase;
        ParticleSystem ionStreaks, ionSparks;
        float shutterAngle, lineDue, ionDue;
        Vector3 lastJetAt;

        /// <summary>0 at rest; shoots to 1 as the boat dashes, holds, then dies down.</summary>
        float Boost
        {
            get
            {
                float a = Now - dashAt;
                if (a < 0f || a >= BoostEnd) return 0f;
                return a < BoostRise ? a / BoostRise : a < BoostHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (a - BoostHold) / (BoostEnd - BoostHold));
            }
        }

        /// <summary>The Night Blade lights an engine of its own: the golden burst every other boat's dash gives off stays out of it.</summary>
        public bool OwnDashBurst { get { return flames.Count > 0; } }

        void SetupEngine()
        {
            Shader shader = Resources.Load<Shader>("StarlitJetFlame");
            Transform big = transform.Find("FX Anchor Engine");
            if (shader == null || big == null) return;
            shutters = transform.Find("Shutters");
            finL = transform.Find("Fin L");
            finR = transform.Find("Fin R");

            foreach (string n in new[] { "FX Anchor Engine", "FX Anchor Jet R", "FX Anchor Jet L", "FX Anchor Jet2 R", "FX Anchor Jet2 L" })
            {
                Transform a = transform.Find(n);
                if (a == null) continue;
                bool main = a == big;
                nozzles.Add(a);
                AddFlame(shader, a, main ? 0.6f : 0.2f, main ? 1.9f : 1.1f, main ? 12f : 5.5f, false);
                bool strong = main || a.localScale.x > 1.5f;             // Form III's inner pair burns like the big one
                flames[flames.Count - 1].side = !strong;
                if (strong) AddFlame(shader, a, main ? 0.36f : 0.13f, main ? 1.4f : 0.8f, main ? 10f : 4.6f, true);
            }

            // the neon is the hull's emission: one material of its own, so it can breathe
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("FX ") || r.name.StartsWith("Jet Flame") || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(EmissionId)) continue;
                if (neonMat == null) { neonMat = new Material(r.sharedMaterial) { name = "Night Blade (neon)" }; neonBase = neonMat.GetColor(EmissionId); }
                r.sharedMaterial = neonMat;
            }

            Gradient ions = Grad(new Color(0.35f, 0.95f, 1f), new Color(0.55f, 0.5f, 1f), new Color(1f, 0.25f, 0.8f));
            ionStreaks = Burst("FX Ion Streaks", 0f, new Color(1.5f, 1.5f, 1.8f), ions, new Vector2(0.25f, 0.5f), new Vector2(0.04f, 0.075f), true);
            var streaks = ionStreaks.main;
            streaks.maxParticles = 260;
            ionSparks = Burst("FX Ion Sparks", 2f, new Color(1.4f, 1.2f, 1.8f), ions, new Vector2(0.5f, 1.1f), new Vector2(0.1f, 0.2f), false);
            wakes.Add(ionStreaks);

            heatMat = new Material(BoatSkinFx.FxMaterial(1f, new Color(0.7f, 1.3f, 2.4f))) { name = "Heat Ring" };
            heatMat.SetFloat(ThicknessId, 0.07f);
            var ring = new GameObject("FX Heat Ring") { layer = gameObject.layer };
            heatRing = ring.transform;
            heatRing.SetParent(big, false);
            ring.AddComponent<MeshFilter>().sharedMesh = BoatSkinFx.QuadMesh;
            Plain(ring.AddComponent<MeshRenderer>(), heatMat);
            ring.SetActive(false);

            SetupRacer();                                                  // (first: it hands the wing tips to the wings)
            AddLine("FX Anchor Tip L", new Color(2.6f, 0.35f, 1.5f));
            AddLine("FX Anchor Tip R", new Color(0.35f, 1.9f, 2.6f));
        }

        static void Plain(Renderer r, Material m)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        void AddFlame(Shader shader, Transform at, float width, float idle, float full, bool core)
        {
            var go = new GameObject("FX Jet Flame") { layer = gameObject.layer };
            go.transform.SetParent(at, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.3f);             // it starts inside the nozzle
            go.AddComponent<MeshFilter>().sharedMesh = FlameMesh();
            var f = new Flame { t = go.transform, mat = new Material(shader) { name = "Jet Flame" }, width = width, idle = idle, full = full, core = core, seed = flames.Count * 3.7f };
            f.mat.SetFloat(SeedId, f.seed);
            f.mat.SetFloat(StretchId, 2.2f);
            Plain(go.AddComponent<MeshRenderer>(), f.mat);
            flames.Add(f);
        }

        void AddLine(string anchor, Color c)
        {
            Transform tip = null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == anchor) { tip = t; break; }
            if (tip == null) return;
            var go = new GameObject("FX Light Line") { layer = gameObject.layer };
            go.transform.SetParent(fxRoot, false);
            LineRenderer l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.alignment = LineAlignment.View;
            l.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            l.colorGradient = g;
            l.numCornerVertices = 3;
            l.positionCount = 0;
            Plain(l, BoatSkinFx.FxMaterial(4f, c));
            lightLines.Add(new LightLine { tip = tip, line = l });
        }

        /// <summary>A unit tube along -Z; JetFlame gives it its shape.</summary>
        static Mesh FlameMesh()
        {
            if (flameMesh != null) return flameMesh;
            const int Sides = 20, Rows = 90;
            var v = new Vector3[(Sides + 1) * (Rows + 1)];
            var tris = new int[Sides * Rows * 6];
            for (int r = 0, i = 0; r <= Rows; r++)
                for (int s = 0; s <= Sides; s++, i++) { float a = s * Mathf.PI * 2f / Sides; v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), -r / (float)Rows); }
            for (int r = 0, q = 0; r < Rows; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * (Sides + 1) + s, b = a + Sides + 1;
                    tris[q++] = a; tris[q++] = b; tris[q++] = a + 1; tris[q++] = a + 1; tris[q++] = b; tris[q++] = b + 1;
                }
            flameMesh = new Mesh { name = "Jet Flame", vertices = v, triangles = tris, bounds = new Bounds(new Vector3(0f, 0f, -0.5f), new Vector3(4f, 4f, 1.4f)), hideFlags = HideFlags.HideAndDontSave };
            return flameMesh;
        }

        void UpdateEngine(float dt)
        {
            if (flames.Count == 0) return;
            float now = Now, clock = Mathf.Repeat(now, 100f), boost = Boost, age = now - dashAt;
            BoatController boat = previewCamera == null ? BoatController.Instance : null;
            float side = boat != null ? Mathf.Clamp(boat.Velocity.x / 9f, -1f, 1f) : Mathf.Sin(now * 0.8f) * 0.35f;
            float rush = boat != null ? Mathf.Clamp01(Mathf.Abs(boat.Velocity.x) * 0.06f + Mathf.Max(0f, boat.Velocity.z) * 0.1f) : 0.3f;

            // The plume always runs straight out of the nozzle, in line with the hull. A dash makes the boat
            // rear up, which would aim it down into the sea, so a boosted racer flattens out and planes.
            Vector3 nose = transform.parent != null ? transform.parent.forward : Vector3.forward;
            float climb = Mathf.Asin(Mathf.Clamp(nose.y, -1f, 1f)) * Mathf.Rad2Deg;
            float flatten = (climb - Mathf.Min(climb, 1.5f)) * boost;
            float lit = EngineLit;
            foreach (Flame f in flames)
            {
                float flick = 0.97f + 0.035f * Mathf.Sin(now * 61f + f.seed) + 0.025f * Mathf.Sin(now * 97f + f.seed * 2f);      // a hum, not a bonfire
                float len = Mathf.Lerp(f.idle * (1f + rush * 0.5f), f.full, boost) * flick * Mathf.Max(0.02f, lit), wide = f.width * Mathf.Lerp(0.8f, 1.12f, boost);
                f.t.localScale = new Vector3(wide, wide, len);
                f.mat.SetFloat(ClockId, clock);
                f.mat.SetFloat(FxFadeId, Mathf.Lerp(0.75f, 1f, boost) * lit);
                f.mat.SetFloat(WhipId, 0.03f);
                f.mat.SetFloat(SpeedId, boost > 0.5f ? 9f : 4f);     // a stepped speed: a sliding one would make the noise race
                f.mat.SetFloat(DiamondsId, f.core ? (boost > 0.3f ? 5f : 2f) : 0f);
                float i = AbilityFx.Intensity;
                bool jet = f.side;
                f.mat.SetColor(HotId, (f.core ? new Color(1.1f, 1.7f, 2.1f) : new Color(0.35f, 1.25f, 1.9f)) * i);
                f.mat.SetColor(MidId, (f.core ? new Color(0.25f, 0.9f, 1.5f) : jet ? new Color(0.1f, 0.75f, 1.6f) : new Color(0.55f, 0.3f, 1.7f)) * i);
                f.mat.SetColor(TipId, (jet ? new Color(0.25f, 0.3f, 1.5f) : new Color(1.7f, 0.12f, 1.05f)) * i);
            }

            // moving parts
            shutterAngle = Mathf.Repeat(shutterAngle + dt * Mathf.Lerp(70f, 1500f, boost), 360f);
            if (shutters != null) shutters.localRotation = Quaternion.Euler(0f, 0f, shutterAngle);
            float buzz = boost * Mathf.Sin(now * 95f) * 1.2f;
            PoseRacer(dt, boost, side, boat != null && boat.IsBraking && !boat.IsDashing, flatten, buzz);
            if (neonMat != null) neonMat.SetColor(EmissionId, neonBase * (0.92f + 0.12f * Mathf.Sin(now * 2.6f) + boost * 1.1f + Overclock * 0.9f) * NeonLit);

            // a shock ring leaves the nozzle
            float h = age / 0.28f;
            bool ringOn = h >= 0f && h < 1f;
            if (heatRing.gameObject.activeSelf != ringOn) heatRing.gameObject.SetActive(ringOn);
            if (ringOn)
            {
                heatRing.localPosition = new Vector3(0f, 0f, -0.1f - h * 0.7f);
                heatRing.localScale = Vector3.one * Mathf.Lerp(1.4f, 3.6f, 1f - (1f - h) * (1f - h));
                heatMat.SetFloat(ProgressId, 0.85f);
                heatMat.SetFloat(FxFadeId, (1f - h) * (1f - h));
            }

            BurnTrail(dt, boost, age);
            DrawLines(dt, boost, now);
            LeaveGhosts();
        }

        // Ions left behind: streaks and sparks along the way the engine has come since the last frame, so a fast dash leaves no gaps.
        void BurnTrail(float dt, float boost, float age)
        {
            Vector3 at = nozzles[0].position;
            if (boost > 0.35f && age < 0.7f)
            {
                ionDue += dt * 170f * boost;
                int n = Mathf.Min(24, (int)ionDue);
                ionDue -= (int)ionDue;
                var ep = new ParticleSystem.EmitParams();
                Vector3 back = -transform.forward;
                for (int i = 0; i < n; i++)
                {
                    Transform from = nozzles[Random.value < 0.6f ? 0 : 1 + i % Mathf.Max(1, nozzles.Count - 1)];
                    Vector3 p = from.position + (lastJetAt - at) * Random.value;
                    bool spark = i % 6 == 0;
                    ep.position = p + back * Random.Range(0.2f, 1.6f) + Random.insideUnitSphere * 0.16f;
                    ep.velocity = back * Random.Range(spark ? 2f : 9f, spark ? 5f : 17f) + Random.insideUnitSphere * (spark ? 0.9f : 0.5f);
                    (spark ? ionSparks : ionStreaks).Emit(ep, 1);
                }
            }
            lastJetAt = at;
        }

        // The wing tips' lines of light: points dropped as it goes, carried aft by the sea.
        void DrawLines(float dt, float boost, float now)
        {
            Vector3 drift = WakeDrift() * dt;
            float life = Mathf.Lerp(0.55f, 0.95f, boost);
            lineDue += dt;
            bool drop = lineDue >= LineEvery;
            if (drop) lineDue = 0f;
            foreach (LightLine l in lightLines)
            {
                for (int i = 0; i < l.pts.Count; i++) l.pts[i] += drift;
                while (l.pts.Count > 0 && (now - l.born[l.pts.Count - 1] > life || l.pts.Count > 60)) { l.pts.RemoveAt(l.pts.Count - 1); l.born.RemoveAt(l.born.Count - 1); }
                Vector3 tip = l.tip.position;
                if (l.pts.Count > 0 && (l.pts[0] - tip).sqrMagnitude > 25f) { l.pts.Clear(); l.born.Clear(); }     // the boat was put somewhere else
                if (drop) { l.pts.Insert(0, tip); l.born.Insert(0, now); }
                // curved through the points, three steps each: a barrel roll would draw a polygon otherwise
                int n = l.pts.Count;
                l.line.positionCount = n * 3 + 1;
                l.line.SetPosition(0, tip);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p1 = i == 0 ? tip : l.pts[i - 1], p2 = l.pts[i];
                    Vector3 p0 = i == 0 ? tip : i == 1 ? tip : l.pts[i - 2], p3 = i + 1 < n ? l.pts[i + 1] : p2;
                    for (int j = 1; j <= 3; j++)
                    {
                        float t = j / 3f;
                        Vector3 q = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t));
                        l.line.SetPosition(i * 3 + j, q);
                    }
                }
                l.line.widthMultiplier = Mathf.Lerp(0.05f, 0.13f, boost);
            }
        }

        void DestroyEngine()
        {
            DestroyRacer();
            foreach (Flame f in flames) if (f.mat != null) Destroy(f.mat);
            if (neonMat != null) Destroy(neonMat);
            if (heatMat != null) Destroy(heatMat);
        }
    }
}
