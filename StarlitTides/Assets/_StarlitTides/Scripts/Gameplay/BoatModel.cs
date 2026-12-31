// BoatModel: the paper boat's model, rebuilt in code at start, in the skin it wears.
//
// The prefab's boat was a handful of flat panels. This builds a finer one on
// the same objects (no prefab or scene rebuild), keeping the light meter's glow
// through the paper and the blink after a hit:
//
//   Hull     lofted from 28 cross-sections: the sides flare out and bulge a
//            little, the sheer rises toward a crisp folded stem at bow and
//            stern, the bottom has a soft rocker. Two-sided, with the folded-over
//            cuff along the rim (printed in gold or silver leaf).
//   Skin     everything above the hull comes from the skin (BoatSkins): the sail
//            (a tented fold, a folding fan, a battened junk sail, a crescent moon,
//            or wings), the prow (a gold scroll, a blossom, a wave, a phoenix,
//            a crane, a dragon), the stern pole and its lantern, and the parts that
//            move (wings, tail plumes, rings round the dragon's pearl). The paper is
//            StarlitTides/BoatSkin with the skin's print; BoatSkinFx animates the
//            moving parts and the extra light of Legendary and Mythic skins.
//   Lid      an invisible depth mask across the hull (StarlitTides/DepthMask):
//            the sea isn't drawn inside the boat, even when a wave rises above
//            the floor of the hull.
//
// Static parts of a skin are baked into the hull mesh as submeshes (Paper, Trim,
// Sail, Body, Accent, Glow, Wood), so the light meter's glow (a property block
// on the hull renderer) lights all of them; moving parts are child objects that
// BoatSkinFx copies the glow onto.
// All sizes below are in hull units (the hull object is scaled 1.45).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public static partial class BoatModel
    {
        public const int Paper = 0, Trim = 1, Sail = 2, Body = 3, Accent = 4, Glow = 5, Wood = 6, SubCount = 7;
        const float L = 1.1f;                      // half length
        const float HullScale = 1.45f;
        static readonly Color BaseLight = new Color(1f, 0.82f, 0.56f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int TintId = Shader.PropertyToID("_TintColor");

        static Mesh lidMesh;
        static Shader skinShader;
        static Material haloSource;
        static readonly Dictionary<SkinStyle, Mesh> hullMeshes = new Dictionary<SkinStyle, Mesh>();
        static readonly Dictionary<SkinStyle, Material[]> materialSets = new Dictionary<SkinStyle, Material[]>();
        static readonly Dictionary<SkinStyle, Material> lanternMats = new Dictionary<SkinStyle, Material>();
        static readonly Dictionary<SkinStyle, Material> haloMats = new Dictionary<SkinStyle, Material>();

        // ------------------------------------------------------------------ the boat

        public static void Upgrade(BoatController boat)
        {
            if (boat == null || boat.visual == null) return;
            Transform hull = boat.visual.Find("Paper Hull");
            if (hull == null || hull.GetComponent<MeshFilter>() == null || hull.Find("Sea Mask") != null) return;

            // The candle becomes the lantern (or orb, or crystal) of the skin.
            Transform candle = boat.visual.Find("Candle");
            if (candle != null)
            {
                candle.SetParent(hull, false);
                candle.localRotation = Quaternion.identity;
                candle.localScale = Vector3.one;
            }

            Shader maskShader = Resources.Load<Shader>("StarlitDepthMask");
            if (maskShader != null)
            {
                if (lidMesh == null) BuildLid(28);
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

            // The hull sits down in the water (BoatController.SitDepth): lift the stern sparkles to the waterline.
            Transform wake = boat.transform.Find("Wake");
            if (wake != null) wake.localPosition = new Vector3(wake.localPosition.x, 0.25f, -1.45f);

            ApplySkin(boat, BoatSkins.Equipped, SkinForms.Look(BoatSkins.Equipped));
        }

        /// <summary>Dresses the boat in a skin (again): its hull mesh, materials, lantern and moving parts.</summary>
        public static void ApplySkin(BoatController boat, BoatSkin skin, int form = 1)
        {
            if (boat == null || boat.visual == null || skin == null) return;
            Transform hull = boat.visual.Find("Paper Hull");
            if (hull == null) return;
            Transform candle = hull.Find("Candle");
            if (candle == null) candle = boat.visual.Find("Candle");
            Transform halo = boat.visual.Find("Halo");

            foreach (string part in new[] { "Skin", "Vessel" })
            {
                Transform old = hull.Find(part);
                if (old == null) continue;
                old.name = part + " (old)";
                if (Application.isPlaying) Object.Destroy(old.gameObject); else Object.DestroyImmediate(old.gameObject);
            }

            ForgetSight();   // (the paper boats are low)
            if (WearVessel(boat, hull, candle, halo, skin, form)) return;
            ShowPaper(hull, candle, halo, true);
            boat.SetHullShape(null, 0f, 0f);

            List<Renderer> parts = Dress(hull, candle, halo, skin, null);

            var blink = new List<Renderer> { hull.GetComponent<MeshRenderer>() };
            if (candle != null) blink.Add(candle.GetComponent<MeshRenderer>());
            blink.AddRange(parts);
            Transform seaMask = hull.Find("Sea Mask");
            if (seaMask != null && seaMask.GetComponent<MeshRenderer>() != null) blink.Add(seaMask.GetComponent<MeshRenderer>());
            boat.blinkRenderers = blink.ToArray();

            if (boat.lightMeter != null && boat.lightMeter.boatLight != null)
                boat.lightMeter.boatLight.color = Color.Lerp(BaseLight, skin.light, 0.35f);
        }

        /// <summary>
        /// A boat for the Shipyard's preview, on its own layer: hull, lantern, halo and the
        /// skin's parts, glowing as if the light meter were full. The halo turns to 'cam'.
        /// </summary>
        public static GameObject BuildPreview(BoatSkin skin, int form, int layer, Camera cam)
        {
            GameObject vessel = LoadVessel(skin, form);
            if (vessel != null)
            {
                var vroot = new GameObject("Boat Preview (" + skin.id + ")");
                var holder = new GameObject("Paper Hull").transform;
                holder.SetParent(vroot.transform, false);
                holder.localScale = Vector3.one * HullScale;
                Transform v = PlaceVessel(vessel, holder, 1f);
                VesselFx vfx = v.gameObject.AddComponent<VesselFx>();
                vfx.skinId = skin.id;
                vfx.form = form;
                vfx.previewCamera = cam;
                SetLayer(vroot.transform, layer);
                return vroot;
            }
            var root = new GameObject("Boat Preview (" + skin.id + ")");
            var hullGo = new GameObject("Paper Hull");
            hullGo.transform.SetParent(root.transform, false);
            hullGo.transform.localScale = Vector3.one * HullScale;
            hullGo.AddComponent<MeshFilter>();
            hullGo.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var candle = new GameObject("Candle");
            candle.transform.SetParent(hullGo.transform, false);
            candle.AddComponent<MeshFilter>();
            candle.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var halo = new GameObject("Halo");
            halo.transform.SetParent(root.transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = BoatSkinFx.QuadMesh;
            halo.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            Dress(hullGo.transform, candle.transform, halo.transform, skin, cam);

            var block = new MaterialPropertyBlock();
            block.SetColor(EmissionId, new Color(3.2f, 2.3f, 1.2f) * 0.1f);
            hullGo.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            SetLayer(root.transform, layer);
            return root;
        }

        // ------------------------------------------------------------------ baked vessels

        // The concept vessels float with their waterline at 0.17 of their own units; the hull
        // sits BoatController.SitDepth (0.26 m) down, which is 0.18 hull units.
        const float HullWaterline = 0.18f, VesselWaterline = 0.17f;

        // BoatController keeps waves below the paper rim less MinFreeboard: about 0.32 hull units
        // above the keel. A vessel's sea mask (its gunwale, or its deck) must sit above that with a
        // little to spare, or a storm wave shows through the inside of the boat; a vessel whose
        // mask is lower rides that much higher in the water, but never so high that its keel is
        // less than KeelFloor (0.17 m) under: shrunk to boat size, the big ships draw little water.
        const float MaskFloor = 0.36f, KeelFloor = 0.12f;

        static Transform PlaceVessel(GameObject prefab, Transform hull, float size)
        {
            GameObject go = Object.Instantiate(prefab, hull, false);
            go.name = "Vessel";
            float scale = FitScale(prefab) * size;
            HideWaterSheets(go.transform);
            float y = HullWaterline - VesselWaterline * scale;
            Transform shape = go.transform.Find("Sea Mask Shape");
            MeshFilter sf = shape != null ? shape.GetComponent<MeshFilter>() : null;
            if (sf != null && sf.sharedMesh != null && sf.sharedMesh.vertexCount > 0)
            {
                float maskLow = y + (shape.localPosition.y + sf.sharedMesh.bounds.min.y * shape.localScale.y) * scale;
                float keel = float.MaxValue;
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.transform.parent != go.transform || r.name.StartsWith("FX ") || r.name.StartsWith("Sea Mask")) continue;
                    MeshFilter f = r.GetComponent<MeshFilter>();
                    if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) continue;
                    keel = Mathf.Min(keel, r.transform.localPosition.y + f.sharedMesh.bounds.min.y * r.transform.localScale.y);
                }
                float room = keel < float.MaxValue ? HullWaterline - (y + keel * scale) - KeelFloor : 0f;
                y += Mathf.Clamp(MaskFloor - maskLow, 0f, Mathf.Max(0f, room));
            }
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            return go.transform;
        }

        static GameObject LoadVessel(BoatSkin skin, int form)
        {
            string path = SkinForms.Vessel(skin, form);
            return path != null ? Resources.Load<GameObject>(path) : null;
        }

        /// <summary>Puts a baked vessel on the boat in place of the paper hull. False if the skin has none.</summary>
        static bool WearVessel(BoatController boat, Transform hull, Transform candle, Transform halo, BoatSkin skin, int form)
        {
            GameObject prefab = LoadVessel(skin, form);
            if (prefab == null) return false;
            Transform v = PlaceVessel(prefab, hull, SeaSize);
            MeasureSight(prefab, v, -CameraAspectFit.TallOffset.z);
            ShowPaper(hull, candle, halo, false);

            // the sea mask takes the vessel's shape
            Transform mask = hull.Find("Sea Mask"), shape = v.Find("Sea Mask Shape");
            if (mask != null)
            {
                MeshFilter mf = mask.GetComponent<MeshFilter>();
                MeshRenderer mr = mask.GetComponent<MeshRenderer>();
                MeshFilter sf = shape != null ? shape.GetComponent<MeshFilter>() : null;
                if (sf != null && mf != null)
                {
                    mf.sharedMesh = sf.sharedMesh;
                    mask.localPosition = v.localPosition; mask.localRotation = Quaternion.identity; mask.localScale = v.localScale;
                    if (mr != null) mr.enabled = true;
                }
                else if (mr != null) mr.enabled = false;
            }

            // it floats by its own gunwale and overhangs, not the paper hull's rim
            Vector4[] dry = DryLine(hull, v, out float halfLength, out float halfBeam);
            boat.SetHullShape(dry, halfLength, halfBeam);

            VesselFx fx = v.gameObject.AddComponent<VesselFx>();
            fx.skinId = skin.id;
            fx.form = form;
            // The boat blinks after a crash: the sea mask must blink with it, or it leaves a
            // boat-shaped hole in the sea while the boat is hidden.
            var blink = new List<Renderer>();
            foreach (MeshRenderer r in v.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) { r.enabled = false; continue; }
                if (r.enabled) blink.Add(r);
            }
            if (mask != null) { MeshRenderer mr = mask.GetComponent<MeshRenderer>(); if (mr != null && mr.enabled) blink.Add(mr); }
            boat.blinkRenderers = blink.ToArray();
            if (boat.lightMeter != null && boat.lightMeter.boatLight != null)
                boat.lightMeter.boatLight.color = Color.Lerp(BaseLight, skin.light, 0.35f);
            return true;
        }

        /// <summary>Shows or hides the paper hull, its lantern and halo (hidden while a vessel is worn).</summary>
        static void ShowPaper(Transform hull, Transform candle, Transform halo, bool on)
        {
            MeshRenderer hr = hull.GetComponent<MeshRenderer>();
            if (hr != null) hr.enabled = on;
            if (candle != null) { MeshRenderer cr = candle.GetComponent<MeshRenderer>(); if (cr != null) cr.enabled = on; }
            if (halo != null) { MeshRenderer r = halo.GetComponent<MeshRenderer>(); if (r != null) r.enabled = on; }
            Transform mask = hull.Find("Sea Mask");
            if (on && mask != null)
            {
                MeshFilter mf = mask.GetComponent<MeshFilter>();
                if (mf != null && lidMesh != null) mf.sharedMesh = lidMesh;
                mask.localPosition = Vector3.zero; mask.localRotation = Quaternion.identity; mask.localScale = Vector3.one;
            }
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        static List<Renderer> Dress(Transform hull, Transform candle, Transform halo, BoatSkin skin, Camera previewCam)
        {
            SkinStyle style = skin.style;
            var parts = new List<Renderer>();
            Material[] mats = Materials(style);
            hull.GetComponent<MeshFilter>().sharedMesh = HullMesh(style);
            hull.GetComponent<MeshRenderer>().sharedMaterials = mats;

            var root = new GameObject("Skin");
            root.transform.SetParent(hull, false);
            BoatSkinFx fx = root.AddComponent<BoatSkinFx>();
            fx.style = style;
            fx.hullRenderer = hull.GetComponent<MeshRenderer>();
            fx.previewCamera = previewCam;

            Vector3 lanternAt = LanternAt(style);
            BuildParts(style, root.transform, mats, fx, parts);
            // What a dash echo copies: the hull, the lantern and every moving part.
            fx.ghostSources.Add(hull.GetComponent<MeshRenderer>());
            if (candle != null) fx.ghostSources.Add(candle.GetComponent<MeshRenderer>());
            foreach (Renderer r in parts) if (r is MeshRenderer) fx.ghostSources.Add((MeshRenderer)r);

            if (candle != null)
            {
                candle.localPosition = lanternAt;
                candle.localRotation = Quaternion.identity;
                MeshFilter cf = candle.GetComponent<MeshFilter>();
                if (cf != null) cf.sharedMesh = LanternMesh(style);
                MeshRenderer cr = candle.GetComponent<MeshRenderer>();
                if (cr != null) { cr.sharedMaterial = LanternMaterial(style); cr.shadowCastingMode = ShadowCastingMode.Off; }
                fx.lantern = candle;
                fx.lanternHome = lanternAt;
            }
            if (halo != null)
            {
                halo.position = hull.TransformPoint(lanternAt);
                MeshRenderer hr = halo.GetComponent<MeshRenderer>();
                Color haloColor = HaloColor(style);
                if (previewCam != null)
                {
                    halo.localScale = Vector3.one * 1.6f;
                    if (hr != null) hr.sharedMaterial = BoatSkinFx.HaloMaterial(haloColor * 0.5f);
                }
                else
                {
                    halo.localScale = Vector3.one * 1.35f;
                    if (hr != null) hr.sharedMaterial = HaloMaterial(style, hr.sharedMaterial, haloColor);
                }
                fx.halo = halo;
                fx.haloRenderer = hr;
                fx.haloColor = haloColor;
            }
            fx.Begin();
            return parts;
        }

        static Material HaloMaterial(SkinStyle style, Material current, Color color)
        {
            if (haloSource == null) haloSource = current;
            if (haloSource == null || !haloSource.HasProperty(TintId)) return current;
            Material m;
            if (!haloMats.TryGetValue(style, out m) || m == null)
            {
                m = new Material(haloSource) { name = "Boat Halo (" + style + ")" };
                m.SetColor(TintId, color);
                haloMats[style] = m;
            }
            return m;
        }

        /// <summary>A child part with the skin's material set (submeshes index it).</summary>
        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 localPos, List<Renderer> parts)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            parts.Add(r);
            return r;
        }

        static Transform Anchor(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        // ------------------------------------------------------------------ meshes

        static Mesh HullMesh(SkinStyle style)
        {
            Mesh m;
            if (hullMeshes.TryGetValue(style, out m) && m != null) return m;
            var mb = new MeshBuilder(SubCount) { SmoothAngle = 50f };
            AddHull(mb);
            AddStatic(style, mb);
            m = mb.ToMesh("Paper Boat (" + style + ")");
            hullMeshes[style] = m;
            return m;
        }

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

        /// <summary>The top of the rim at s (-1 stern .. 1 bow), on the side sx.</summary>
        static Vector3 RimPoint(float s, float sx)
        {
            Vector3 p = Side(s, 1f);
            return new Vector3(p.x * sx, p.y, p.z);
        }

        static void AddHull(MeshBuilder mb)
        {
            const int nz = 28, nu = 7, nb = 3;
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
                        mb.SmoothGroup = outerGroup; mb.Quad(Paper, a, b, c, d, outward);
                        mb.SmoothGroup = innerGroup; mb.Quad(Paper, a, b, c, d, -outward);
                    }
                // The cuff: the paper folded over the rim, a narrow band leaning out and down (gilded).
                mb.SmoothGroup = sx > 0f ? 7 : 8;
                for (int i = 0; i < nz; i++)
                {
                    float a0 = Mathf.Abs(Mathf.Lerp(-1f, 1f, i / (float)nz)), a1 = Mathf.Abs(Mathf.Lerp(-1f, 1f, (i + 1) / (float)nz));
                    float k0 = 1f - Mathf.Pow(a0, 3f), k1 = 1f - Mathf.Pow(a1, 3f);
                    Vector3 r0 = M(side[i, nu]), r1 = M(side[i + 1, nu]);
                    Vector3 l0 = r0 + new Vector3(0.035f * sx * k0, -0.075f * k0, 0f), l1 = r1 + new Vector3(0.035f * sx * k1, -0.075f * k1, 0f);
                    Vector3 o = new Vector3(sx, 0.4f, 0f);
                    mb.Quad(Trim, r0, r1, l1, l0, o);
                    mb.Quad(Trim, r0, l0, l1, r1, -o);
                }
            }

            // Bottom: a shallow V between the keel corners.
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nb * 2; j++)
                {
                    Vector3 a = Bottom(i, j, nz, nb), b = Bottom(i + 1, j, nz, nb), c = Bottom(i + 1, j + 1, nz, nb), d = Bottom(i, j + 1, nz, nb);
                    mb.SmoothGroup = 2; mb.Quad(Paper, a, b, c, d, Vector3.down);
                    mb.SmoothGroup = 4; mb.Quad(Paper, a, b, c, d, Vector3.up);
                }
            mb.SmoothGroup = 0;
        }

        static Vector3 Bottom(int i, int j, int nz, int nb)
        {
            float s = Mathf.Lerp(-1f, 1f, i / (float)nz), a = Mathf.Abs(s);
            float t = j / (float)(nb * 2) * 2f - 1f;    // -1..1 across
            float w = KeelW(a);
            return new Vector3(t * w, KeelY(a) - 0.025f * (1f - Mathf.Abs(t)) * (1f - a), s * L);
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

        // ------------------------------------------------------------------ shape helpers

        /// <summary>A tube along a path, its radius going from r0 to r1 (4 sides = a crisp origami fold).</summary>
        static void Tube(MeshBuilder mb, int sub, List<Vector3> path, float r0, float r1, int sides, float roll = 0f)
        {
            Vector3[] prev = null;
            for (int k = 0; k < path.Count; k++)
            {
                Vector3 fwd = (path[Mathf.Min(k + 1, path.Count - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
                Vector3 u = Vector3.Cross(fwd, Mathf.Abs(fwd.x) > 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 v = Vector3.Cross(fwd, u);
                float r = Mathf.Lerp(r0, r1, k / (float)Mathf.Max(1, path.Count - 1));
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f + roll;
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

        static void Tri2(MeshBuilder mb, int sub, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            mb.Triangle(sub, a, b, c, n);
            mb.Triangle(sub, a, c, b, -n);
        }

        /// <summary>A folded kite: root, a side point, the tip, the other side point; the crease root-tip is lifted.</summary>
        static void Kite(MeshBuilder mb, int sub, Vector3 root, Vector3 tip, Vector3 side, float width, float at, Vector3 lift)
        {
            Vector3 m = Vector3.Lerp(root, tip, at);
            Vector3 l = m + side * width, r = m - side * width;
            Vector3 crest = Vector3.Lerp(root, tip, at) + lift;
            Tri2(mb, sub, root, l, crest);
            Tri2(mb, sub, l, tip, crest);
            Tri2(mb, sub, root, crest, r);
            Tri2(mb, sub, crest, tip, r);
        }

        /// <summary>A strip along a path, 'width(t)' wide, across 'side(t, tangent)'. Two-sided.</summary>
        static void Ribbon(MeshBuilder mb, int sub, List<Vector3> path, System.Func<float, float> width, System.Func<Vector3, Vector3> side, float accentFrom = 2f)
        {
            float keep = mb.Accent;
            for (int k = 0; k < path.Count - 1; k++)
            {
                float t0 = k / (float)(path.Count - 1), t1 = (k + 1) / (float)(path.Count - 1);
                Vector3 tan0 = (path[Mathf.Min(k + 1, path.Count - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
                Vector3 tan1 = (path[Mathf.Min(k + 2, path.Count - 1)] - path[k]).normalized;
                Vector3 s0 = side(tan0) * width(t0) * 0.5f, s1 = side(tan1) * width(t1) * 0.5f;
                mb.Accent = t0 >= accentFrom ? Mathf.Clamp01((t0 - accentFrom) / Mathf.Max(0.01f, 1f - accentFrom) * 1.5f) : keep;
                Vector3 a = path[k] - s0, b = path[k + 1] - s1, c = path[k + 1] + s1, d = path[k] + s0;
                Vector3 n = Vector3.Cross(b - a, d - a);
                if (n.sqrMagnitude < 1e-12f) continue;
                mb.Quad(sub, a, b, c, d, n);
                mb.Quad(sub, a, d, c, b, -n);
            }
            mb.Accent = keep;
        }

        static Vector3 AcrossX(Vector3 tangent) { return Vector3.right; }
        static Vector3 InYZ(Vector3 tangent) { return Vector3.Cross(Vector3.right, tangent).normalized; }
        static Vector3 Flat(Vector3 tangent)
        {
            Vector3 s = Vector3.Cross(Vector3.up, tangent);
            return s.sqrMagnitude > 1e-4f ? s.normalized : Vector3.right;
        }

        static List<Vector3> Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int n)
        {
            var list = new List<Vector3>(n + 1);
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n, u = 1f - t;
                list.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
            }
            return list;
        }

        /// <summary>
        /// A scroll in the yz plane: starts at 'start' leaning toward 'lean' (+1 = bow), and turns
        /// ever tighter the other way, about one full turn (a fiddlehead curl).
        /// </summary>
        static List<Vector3> Curl(Vector3 start, float lean, float size, int steps = 24, float turn = 6.3f)
        {
            var list = new List<Vector3> { start };
            float alpha = 0.32f;           // from straight up, toward 'lean'
            Vector3 p = start;
            float k0 = turn / steps * 0.45f, k1 = turn / steps * 1.55f;
            for (int k = 0; k < steps; k++)
            {
                float t = k / (float)(steps - 1);
                float step = 0.036f * size * (1f - 0.55f * t);
                p += new Vector3(0f, Mathf.Cos(alpha), Mathf.Sin(alpha) * lean) * step;
                list.Add(p);
                alpha -= Mathf.Lerp(k0, k1, t);
            }
            return list;
        }

        static void Sphere(MeshBuilder mb, int sub, Vector3 c, float r, int detail = 1)
        {
            ProcMesh.Icosphere(mb, sub, c, r, detail, 3, 0f);
        }

        /// <summary>A ring (torus) of radius R in the plane with normal 'axis'.</summary>
        static Mesh Ring(float R, float thickness, Vector3 axis, int sub, string name)
        {
            var mb = new MeshBuilder(SubCount) { SmoothGroup = 1, SmoothAngle = 80f };
            Vector3 a = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 b = Vector3.Cross(axis, a);
            var path = new List<Vector3>();
            for (int k = 0; k <= 48; k++)
            {
                float t = k / 48f * Mathf.PI * 2f;
                path.Add((a * Mathf.Cos(t) + b * Mathf.Sin(t)) * R);
            }
            Tube(mb, sub, path, thickness, thickness, 6);
            return mb.ToMesh(name);
        }
    }
}
