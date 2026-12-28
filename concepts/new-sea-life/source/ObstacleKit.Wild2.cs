// New sea life and traps: dark, slender animals drawn by the light they carry, and traps of glass, ice and mist.
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        // ------------------------------------------------------------------ helpers

        static Shader veil, vapor;
        static Material Veil(string key, Color root, Color edge, float alpha, float rays, float rayGlow, float edgeGlow, float rim = 0.5f)
        {
            Material m; if (materials.TryGetValue(key, out m) && m != null) return m;
            if (veil == null) veil = Resources.Load<Shader>("StarlitVeil");
            m = new Material(veil) { name = key };
            m.SetColor("_ColorA", root); m.SetColor("_ColorB", edge); m.SetFloat("_Alpha", alpha); m.SetFloat("_Rays", rays); m.SetFloat("_RayGlow", rayGlow); m.SetFloat("_EdgeGlow", edgeGlow); m.SetFloat("_Rim", rim);
            materials[key] = m; return m;
        }
        static Material Vapor(string key, Color dark, Color lit, float alpha, float soft, float twist, float spin, float rise, Vector2 scale, float foot, float head, Color heat = default(Color))
        {
            Material m; if (materials.TryGetValue(key, out m) && m != null) return m;
            if (vapor == null) vapor = Resources.Load<Shader>("StarlitVapor");
            m = new Material(vapor) { name = key };
            m.SetColor("_Dark", dark); m.SetColor("_Lit", lit); m.SetColor("_Heat", heat); m.SetFloat("_Alpha", alpha); m.SetFloat("_Soft", soft); m.SetFloat("_Twist", twist); m.SetFloat("_Spin", spin); m.SetFloat("_Rise", rise);
            m.SetVector("_Scale", scale); m.SetFloat("_Foot", foot); m.SetFloat("_Head", head);
            materials[key] = m; return m;
        }

        static MeshRenderer Thin(Transform p, string n, Mesh mesh, Material mat) { MeshRenderer r = Part(p, n, mesh, mat); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r; }

        /// <summary>A membrane: f(across, along) with along = 0 at its root.</summary>
        static Mesh Membrane(string name, int across, int along, System.Func<float, float, Vector3> f)
        {
            var m = new WildMesh(); m.Grid(across, along, (u, v) => (f(u, v), M(0, 0, 1f), new Vector2(u, v)), Vector3.one * 1000f); return m.ToMesh(name);
        }

        /// <summary>An upright tube for vapour: rings stay level.</summary>
        static Mesh Tube(string name, int rings, int sides, System.Func<float, Vector3> mid, System.Func<float, float, float> radius)
        {
            var m = new WildMesh();
            m.Grid(sides, rings, (u, v) => { float a = u * 6.283185f, r = radius(v, a); return (mid(v) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), M(0, 0, 0), new Vector2(u, v)); }, mid(0.5f));
            return m.ToMesh(name);
        }

        // A body swept along a curve that lies in one plane; 'side' is that plane's normal, so it never twists.
        static void Sweep(WildMesh m, int seg, int sides, Vector3 side, System.Func<float, Vector3> spine, System.Func<float, Vector2> radius, System.Func<float, float, Color> mask, bool inside = false)
        {
            int start = m.verts.Count; var mids = new Vector3[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg; Vector3 c = spine(t), d = (spine(Mathf.Min(1f, t + 0.004f)) - spine(Mathf.Max(0f, t - 0.004f))).normalized, up = Vector3.Cross(d, side).normalized; Vector2 r = radius(t); mids[i] = c;
                for (int k = 0; k <= sides; k++) { float a = k / (float)sides * 6.283185f; m.Add(c + side * (Mathf.Cos(a) * r.x) + up * (Mathf.Sin(a) * r.y), mask(t, a), new Vector2(k / (float)sides, t)); }
            }
            for (int i = 0; i < seg; i++) for (int k = 0; k < sides; k++)
            {
                int a = start + i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1; int[] f = { a, c, b, b, c, d }; Vector3 cc = (mids[i] + mids[i + 1]) * 0.5f;
                for (int q = 0; q < 6; q += 3) { Vector3 p0 = m.verts[f[q]], p1 = m.verts[f[q + 1]], p2 = m.verts[f[q + 2]]; bool ok = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2) / 3f - cc) >= 0f; if (inside) ok = !ok; m.tris.Add(f[q]); m.tris.Add(ok ? f[q + 1] : f[q + 2]); m.tris.Add(ok ? f[q + 2] : f[q + 1]); }
            }
        }

        static Material Hide(string key, Color back, Color belly, Color light, Color rim, float line, float width, float spots, Vector2 spotScale, float density)
        {
            Material m = Skin(key, back, belly, light, rim, spots, line, 0f);
            m.SetFloat("_StripeWidth", width); m.SetVector("_SpotScale", spotScale); m.SetFloat("_SpotDensity", density); m.SetFloat("_SwimAmount", 0f); m.SetFloat("_FinLift", 0f); m.SetFloat("_FinSweep", 0f); m.SetFloat("_Gloss", 240f); m.SetFloat("_SpecStrength", 2.4f); m.SetFloat("_Iridescence", 0.55f);
            return m;
        }
        static float Taper(float t, float peak, float front, float back) { return t < peak ? Mathf.Pow(Mathf.Clamp01(t / peak), back) : Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow((t - peak) / (1f - peak), front)), 0.6f); }

        // ------------------------------------------------------------------ Lantern Bay

        /// <summary>A moon tern, 3.4 m across: scythe wings edged with light and two long tail streamers.</summary>
        public static GameObject Tern(float lift, bool carries)
        {
            GameObject go = Prop("Moon Tern"); if (go == null) return null;
            Material skin = Hide("TernSkin", new Color(0.05f, 0.07f, 0.17f), new Color(0.5f, 0.5f, 0.68f), new Color(1.3f, 0.72f, 0.22f), new Color(0.9f, 0.5f, 0.3f), 1.3f, 0.03f, 0f, Vector2.one, 0f);
            var m = new WildMesh();
            Sweep(m, 40, 16, Vector3.right, t => new Vector3(0f, 0.05f * Mathf.Sin(t * 3f), -0.75f + 1.55f * t), t => { float r = 0.12f * Taper(t, 0.6f, 2.2f, 1.2f); if (t > 0.8f) r = Mathf.Max(r, 0.08f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((t - 0.88f) / 0.09f, 2f)))); return new Vector2(Mathf.Max(r, 0.004f + 0.02f * (1f - t)), Mathf.Max(r * 0.95f, 0.004f + 0.016f * (1f - t))); }, (t, a) => M(0, 0, t < 0.8f ? 1f : 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                // Tail streamers.
                Sweep(m, 16, 6, Vector3.right, t => new Vector3(s * (0.05f + 0.26f * (1f - t) * (1f - t)), 0.02f + 0.1f * (1f - t), -0.7f - 1.35f * (1f - t)), t => Vector2.one * Mathf.Lerp(0.004f, 0.03f, t), (t, a) => M(0, 0, 1f));
            }
            Part(go.transform, "Body", m.ToMesh("Tern"), skin);
            Material wing = Skin("TernWing", new Color(0.07f, 0.09f, 0.22f), new Color(0.4f, 0.4f, 0.6f), new Color(1.25f, 0.62f, 0.16f), new Color(0.8f, 0.42f, 0.28f), 0f, 0f, 1.2f); wing.SetFloat("_FinLift", 0f); wing.SetFloat("_SwimAmount", 0f);
            var w = new WildMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                float sd = s;
                Sheet(w, 5, 28, (u, v) =>
                {
                    float chord = 0.15f * Mathf.Pow(1f - v, 0.55f) * (0.75f + 0.25f * Mathf.Sin(v * 3.14f)) + 0.004f, z = 0.34f + 0.3f * Mathf.Sin(v * 2.0f) - 1.15f * v * v;
                    float y = 0.05f + lift * (0.75f * Mathf.Sin(v * 1.75f) - 0.25f * v * v) + 0.05f * Mathf.Sin(u * 3.14f);
                    return new Vector3(sd * (0.07f + 1.68f * v), y, z - chord * u);
                }, (u, v) => M(0, 0, 1f), 0.02f);
            }
            Part(go.transform, "Wings", w.ToMesh("Tern Wings"), wing);
            Material feather = Veil("TernFeather", new Color(0.16f, 0.12f, 0.34f), new Color(1.1f, 0.6f, 0.26f), 0.8f, 17f, 0.7f, 0.9f, 0.3f);
            foreach (float s in new[] { -1f, 1f }) { float sd = s; Thin(go.transform, "Feathers", Membrane("Feathers", 68, 6, (x, y) => { float v = x, chord = 0.78f * Mathf.Pow(1f - v, 0.5f) * (0.72f + 0.28f * Mathf.Sin(v * 3.14f)) * (0.9f + 0.1f * Mathf.Abs(Mathf.Cos(3.14159f * 17f * v))), z = 0.34f + 0.3f * Mathf.Sin(v * 2.0f) - 1.15f * v * v; return new Vector3(sd * (0.05f + 1.7f * v + 0.12f * y * v), 0.045f + lift * (0.75f * Mathf.Sin(v * 1.75f) - 0.25f * v * v) - 0.05f * y * y, z - 0.03f - chord * y); }), feather); }
            Thin(go.transform, "Fan", Membrane("Fan", 24, 4, (x, y) => { float a = Mathf.Lerp(-26f, 26f, x) * Mathf.Deg2Rad, r = 0.75f * y * (0.6f + 0.4f * Mathf.Abs(x * 2f - 1f)); return new Vector3(Mathf.Sin(a) * r, 0.03f + 0.04f * y, -0.6f - Mathf.Cos(a) * r); }), feather);
            var mb = new MeshBuilder(1) { SmoothGroup = 1 }; Cone(mb, 0, new Vector3(0f, 0.0f, 0.74f), new Vector3(0f, -0.1f, 1f), 0.035f, 0.32f, 8);
            Part(go.transform, "Bill", mb.ToMesh("Bill"), Lamp("TernBill", new Color(0.9f, 0.35f, 0.12f), new Color(0.5f, 0.14f, 0.03f)));
            if (carries) { Transform l = PropLook.Child(go.transform, "Light", BallMesh, PropLook.Shared(new Color(1f, 0.5f, 0.12f), 0.9f, 1f)).transform; l.localPosition = new Vector3(0f, -0.2f, 1.0f); l.localScale = Vector3.one * 0.26f; }
            return go;
        }

        /// <summary>The harbour chain hung with lamps, between two iron light towers. raise: 0 under water, 1 taut.</summary>
        public static GameObject HarbourChain(float half, float raise)
        {
            GameObject go = Prop("Harbour Chain"); if (go == null) return null;
            Material iron = Stone("ChainIron", new Color(0.13f, 0.13f, 0.2f), NoAccent), warm = Lamp("ChainWarm", new Color(1f, 0.62f, 0.25f), new Color(0.85f, 0.36f, 0.08f));
            Mesh tower = Cached("HarbourTower", () =>
            {
                var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 35f };
                Lathe(mb, 0, new[] { new Vector2(0.3f, -1.2f), new Vector2(1.25f, -0.8f), new Vector2(1.3f, 0.05f), new Vector2(1.05f, 0.28f), new Vector2(0.62f, 0.4f), new Vector2(0.42f, 1.0f), new Vector2(0.3f, 3.2f), new Vector2(0.34f, 3.5f), new Vector2(0.62f, 3.62f), new Vector2(0.62f, 3.72f), new Vector2(0.2f, 3.76f) }, 24);
                mb.SmoothGroup = 2; Lathe(mb, 0, new[] { new Vector2(0.6f, 4.75f), new Vector2(0.5f, 4.95f), new Vector2(0.2f, 5.25f), new Vector2(0.05f, 5.45f), new Vector2(0.03f, 6.1f), new Vector2(0.001f, 6.15f) }, 24);
                mb.SmoothGroup = 0; for (int i = 0; i < 8; i++) { float a = i * 0.7854f; Limb(mb, 0, new Vector3(Mathf.Cos(a) * 0.5f, 3.7f, Mathf.Sin(a) * 0.5f), new Vector3(Mathf.Cos(a) * 0.5f, 4.8f, Mathf.Sin(a) * 0.5f), 0.022f, 0.022f, 5); }
                mb.SmoothGroup = 3; Lathe(mb, 1, new[] { new Vector2(0.001f, 3.8f), new Vector2(0.24f, 3.9f), new Vector2(0.32f, 4.2f), new Vector2(0.2f, 4.55f), new Vector2(0.001f, 4.72f) }, 18);
                mb.SmoothGroup = 4; Lathe(mb, 1, new[] { new Vector2(1.31f, -0.02f), new Vector2(1.335f, 0f), new Vector2(1.31f, 0.02f) }, 24);
                return mb.ToMesh("Harbour Tower");
            });
            foreach (float s in new[] { -1f, 1f }) { Transform t = Part(go.transform, "Tower", tower, iron, warm).transform; t.localPosition = new Vector3(s * half, 0f, 0f); t.localRotation = Quaternion.Euler(0f, 0f, s * 4f * raise); Glare(t, new Vector3(0f, 4.25f, 0f), 2.6f, new Color(0.75f, 0.32f, 0.08f)); }
            System.Func<float, Vector3> at = u => { float x = u * 2f - 1f; return new Vector3(x * (half - 0.4f), Mathf.Lerp(-1.6f, 0.95f, raise) + 1.75f * x * x, 0f); };
            Mesh ring = Cached("ChainLink", () => PropMeshes.MakeRing(0.15f, 0.035f, 16, 7)); int n = Mathf.RoundToInt(half * 2f / 0.36f);
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n; Vector3 d = at(u + 0.01f) - at(u - 0.01f); Transform l = Part(go.transform, "Link", ring, iron).transform;
                l.localPosition = at(u); l.localRotation = Quaternion.LookRotation(d.normalized) * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(i % 2 * 90f, 0f, 0f); l.localScale = new Vector3(1.7f, 1f, 1f);
                if (i % 5 == 2) { Vector3 p = at(u) + Vector3.down * 0.42f; Transform lamp = Part(go.transform, "Lamp", Cached("ChainLamp", () => { var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 40f }; Lathe(mb, 0, new[] { new Vector2(0.02f, 0.4f), new Vector2(0.03f, 0.2f), new Vector2(0.12f, 0.14f), new Vector2(0.1f, 0.1f) }, 12); Lathe(mb, 1, new[] { new Vector2(0.09f, 0.1f), new Vector2(0.13f, 0f), new Vector2(0.1f, -0.12f), new Vector2(0.001f, -0.16f) }, 12); return mb.ToMesh("Chain Lamp"); }), iron, warm).transform; lamp.localPosition = p; Glare(go.transform, p, 1.1f, new Color(0.6f, 0.24f, 0.05f)); }
            }
            return go;
        }

        /// <summary>A soft halo that faces the camera.</summary>
        static void Glare(Transform p, Vector3 at, float size, Color c) { MeshRenderer h = AbilityFx.Halo(p, size, c); if (h != null) h.transform.localPosition = at; }

        // ------------------------------------------------------------------ Glow Reef

        /// <summary>A crimson dancer (the reef's Spanish dancer), 5 m across: one ruffled mantle that swims like a gown. open: 0 gathered like a rose, 1 spread.</summary>
        public static GameObject Dancer(float open)
        {
            GameObject go = Prop("Crimson Dancer"); if (go == null) return null;
            Material gown = Veil("DancerGown", new Color(0.2f, 0.004f, 0.04f), new Color(0.72f, 0.05f, 0.07f), 0.97f, 90f, 1.1f, 1.5f, 0.6f), inner = Veil("DancerInner", new Color(0.26f, 0.004f, 0.07f), new Color(0.8f, 0.07f, 0.12f), 0.92f, 60f, 1.1f, 1.4f, 0.6f);
            System.Func<float, float> bend = z => 0.42f * Mathf.Sin(z * 1.15f + 0.5f);
            for (int layer = 0; layer < 3; layer++)
            {
                float size = layer == 0 ? 1.12f : layer == 1 ? 0.76f : 0.44f, ph = layer * 1.7f, rise = Mathf.Lerp(74f, layer == 0 ? 4f : layer == 1 ? 24f : 48f, open) * Mathf.Deg2Rad, ruff = layer == 0 ? 0.4f : 0.26f;
                Thin(go.transform, "Mantle", Membrane("Mantle", 200, 14, (x, y) =>
                {
                    float an = x * 6.283185f, v = Mathf.Lerp(0.06f, 1f, y), wave = Mathf.Sin(an * 9f + ph) * 0.7f + Mathf.Sin(an * 14f + 1.3f + ph) * 0.4f, r = v * size * (1f + 0.05f * Mathf.Sin(an * 9f + 1.2f + ph) * v);
                    float ex = 2.0f * r * Mathf.Cos(rise), ez = 2.6f * r * Mathf.Lerp(Mathf.Cos(rise), 1f, 0.35f), px = Mathf.Cos(an) * ex, pz = Mathf.Sin(an) * ez, py = 1.9f * r * Mathf.Sin(rise) + ruff * wave * Mathf.Pow(v, 2.4f) * Mathf.Lerp(0.6f, 1f, open);
                    return new Vector3(px, 0.1f + 0.06f * layer + py + bend(pz) * open, pz);
                }), layer == 0 ? gown : inner);
            }
            Material thread = Lamp("DancerHeart", new Color(1f, 0.62f, 0.3f), new Color(0.8f, 0.32f, 0.08f)); var heart = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f };
            for (int i = 0; i < 34; i++) { float a = i * 2.39996f, r = 0.3f * Mathf.Sqrt(i / 34f), z = Mathf.Sin(a) * r * 2.2f; Vector3 b0 = new Vector3(Mathf.Cos(a) * r, 0.15f + bend(z) * open, z), top = b0 + new Vector3(Mathf.Cos(a) * 0.12f, 0.5f - r * 0.6f, Mathf.Sin(a) * 0.12f); Limb(heart, 0, b0, top, 0.014f, 0.006f, 5); }
            Part(go.transform, "Heart", heart.ToMesh("Dancer Heart"), thread).transform.localScale = Vector3.one * Mathf.Lerp(0.12f, 1f, open * 2f); Glare(go.transform, new Vector3(0f, 0.4f, 0f), 2.2f, new Color(0.4f, 0.1f, 0.03f));
            return go;
        }

        /// <summary>A moon lotus, 4.4 m across: petals of glass on the water. press: 0 at rest, 1 pushed down as it throws the boat.</summary>
        public static GameObject MoonLotus(int look, float press)
        {
            GameObject go = Prop("Moon Lotus"); if (go == null) return null;
            Color[] roots = { new Color(0.12f, 0.1f, 0.42f), new Color(0.02f, 0.24f, 0.36f), new Color(0.22f, 0.06f, 0.36f) }, tips = { new Color(1f, 0.55f, 0.8f), new Color(0.45f, 1f, 0.95f), new Color(0.75f, 0.6f, 1.1f) }; int c = look % 3;
            Material petal = Veil("Lotus" + c, roots[c], tips[c], 0.6f, 9f, 0.55f, 1.1f, 0.6f);
            int[] count = { 11, 9, 7 }; float[] len = { 2.25f, 1.7f, 1.15f }, tilt = { 7f, 30f, 56f }, wide = { 0.66f, 0.56f, 0.42f };
            for (int ring = 0; ring < 3; ring++)
            {
                int k = ring; Mesh mesh = Cached("LotusPetal" + ring, () => Membrane("Lotus Petal", 14, 16, (x, y) => { float w = wide[k] * Mathf.Pow(Mathf.Sin(Mathf.Pow(Mathf.Clamp01(y * 0.985f + 0.005f), 0.72f) * 3.14159f), 0.75f), u = x * 2f - 1f; return new Vector3(u * w, 0.16f * u * u * w * 2f + 0.22f * y * y * len[k] * 0.5f, 0.12f + y * len[k]); }));
                for (int i = 0; i < count[ring]; i++) { Transform t = Thin(go.transform, "Petal", mesh, petal).transform; t.localPosition = new Vector3(0f, 0.05f + 0.07f * ring, 0f); t.localRotation = Quaternion.Euler(0f, (i + ring * 0.5f) * 360f / count[ring], 0f) * Quaternion.Euler(-Mathf.Lerp(tilt[ring], tilt[ring] * 0.25f, press), 0f, 0f); }
            }
            Part(go.transform, "Heart", Cached("LotusHeart", () => { var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f }; for (int i = 0; i < 26; i++) { float a = i * 2.4f, r = 0.24f * Mathf.Sqrt(i / 26f); Vector3 b = new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r); Limb(mb, 0, b, b * 1.5f + Vector3.up * 0.42f, 0.012f, 0.02f, 5); } return mb.ToMesh("Lotus Heart"); }), Lamp("LotusGold", new Color(1f, 0.8f, 0.42f), new Color(0.8f, 0.48f, 0.14f)));
            Glare(go.transform, new Vector3(0f, 0.5f, 0f), 2.4f, tips[c] * 0.32f);
            return go;
        }

        // ------------------------------------------------------------------ Sunset Channel

        public static GameObject SkyFish()
        {
            GameObject go = Prop("Flying Fish"); if (go == null) return null;
            Mesh body = Cached("SkyFishBody", () => { var m = new WildMesh(); Sweep(m, 22, 12, Vector3.right, t => new Vector3(0f, 0f, -0.75f + 1.5f * t), t => { float r = 0.105f * Taper(t, 0.66f, 2.2f, 1f); return new Vector2(Mathf.Max(r * 0.72f, 0.012f), Mathf.Max(r, 0.02f)); }, (t, a) => M(0, 0, 1f)); return m.ToMesh("Sky Fish"); });
            Part(go.transform, "Body", body, Hide("SkyFishSkin", new Color(0.05f, 0.05f, 0.2f), new Color(0.55f, 0.4f, 0.6f), new Color(1.3f, 0.62f, 0.2f), new Color(1f, 0.4f, 0.4f), 1.5f, 0.035f, 0f, Vector2.one, 0f));
            Material wing = Veil("SkyFishWing", new Color(0.4f, 0.1f, 0.42f), new Color(1.1f, 0.5f, 0.2f), 0.6f, 10f, 0.9f, 1f);
            foreach (float s in new[] { -1f, 1f })
            {
                float sd = s; string k = s < 0 ? "L" : "R";
                Thin(go.transform, "Wing", Cached("SkyFishWing" + k, () => Membrane("Wing", 20, 8, (x, y) => { float a = Mathf.Lerp(-6f, 72f, x) * Mathf.Deg2Rad, r = 1.75f * y * (1f - 0.5f * x); return new Vector3(sd * (0.07f + Mathf.Cos(a) * r), 0.04f + 0.2f * y * y + 0.05f * Mathf.Sin(x * 3.1f), 0.36f - Mathf.Sin(a) * r); })), wing);
                Thin(go.transform, "Hind", Cached("SkyFishHind" + k, () => Membrane("Hind", 10, 4, (x, y) => { float a = Mathf.Lerp(24f, 78f, x) * Mathf.Deg2Rad, r = 0.7f * y; return new Vector3(sd * (0.04f + Mathf.Cos(a) * r), 0.05f * y, -0.36f - Mathf.Sin(a) * r); })), wing);
            }
            Thin(go.transform, "Tail", Cached("SkyFishTail", () => Membrane("Sky Tail", 14, 5, (x, y) => { float u = x * 2f - 1f; return new Vector3(0f, u * (0.03f + 0.36f * y) - 0.05f * y, -0.72f - y * (0.12f + 0.42f * Mathf.Abs(u))); })), wing);
            return go;
        }

        /// <summary>Ribbons of current along a path of world points; the caller lays the vertices on the water.</summary>
        public static GameObject Current(Vector3[] path, float width, int seed, bool bright)
        {
            GameObject go = Prop("Current"); if (go == null) return null; int n = path.Length - 1;
            Mesh mesh = Membrane("Current", 8, n * 2, (x, y) => { float f = y * n; int i = Mathf.Min(n - 1, (int)f); Vector3 p = Vector3.Lerp(path[i], path[i + 1], f - i), d = (path[i + 1] - path[i]).normalized; if (i + 2 <= n) d = Vector3.Slerp(d, (path[i + 2] - path[i + 1]).normalized, (f - i) * 0.5f); return p + new Vector3(d.z, 0f, -d.x) * ((x - 0.5f) * width); });
            Material m = Veil("Current" + (bright ? 1 : 0), bright ? new Color(1.15f, 0.55f, 0.18f) : new Color(0.75f, 0.2f, 0.3f), bright ? new Color(1.15f, 0.7f, 0.32f) : new Color(0.9f, 0.35f, 0.25f), bright ? 0.75f : 0.5f, 0f, 0f, 0f, 0f);
            m.SetFloat("_Flow", 1f); m.SetFloat("_Ends", 1f); m.SetVector("_FlowScale", bright ? new Vector4(5f, 9f, 2.2f, 0) : new Vector4(8f, 6f, 1.4f, 0)); Thin(go.transform, "Ribbon", mesh, m); return go;
        }

        // ------------------------------------------------------------------ Orca Strait

        /// <summary>Plates of ice thrown up around a hole, r metres across.</summary>
        public static GameObject BrokenIce(float r, int seed)
        {
            GameObject go = Prop("Broken Ice"); if (go == null) return null; var rng = new System.Random(seed); var mb = new MeshBuilder(1) { SmoothGroup = 0 };
            for (int i = 0; i < 13; i++)
            {
                float a = i / 13f * 6.283f + R(rng, -0.15f, 0.15f), d = r * R(rng, 0.92f, 1.25f), w = r * R(rng, 0.24f, 0.42f), l = r * R(rng, 0.45f, 0.85f), th = 0.16f; mb.Accent = R(rng, 0.3f, 1f);
                mb.Transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * d, 0.05f, Mathf.Sin(a) * d), Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))) * Quaternion.Euler(-R(rng, 14f, 62f), R(rng, -18f, 18f), 0f), Vector3.one);
                Vector3[] top = { new Vector3(-w, 0, 0), new Vector3(-w * 0.75f, 0, l * 0.8f), new Vector3(w * R(rng, -0.3f, 0.3f), 0, l), new Vector3(w * 0.9f, 0, l * 0.62f), new Vector3(w, 0, 0) };
                for (int k = 1; k < 4; k++) { mb.Triangle(0, top[0], top[k], top[k + 1], Vector3.up); mb.Triangle(0, top[0] - Vector3.up * th, top[k] - Vector3.up * th, top[k + 1] - Vector3.up * th, Vector3.down); }
                for (int k = 0; k < 5; k++) { Vector3 p = top[k], q = top[(k + 1) % 5]; mb.Quad(0, p, q, q - Vector3.up * th, p - Vector3.up * th, (p + q) * 0.5f - new Vector3(0, 0, l * 0.4f)); }
            }
            Part(go.transform, "Plates", mb.ToMesh("Ice Plates"), Ice); return go;
        }

        /// <summary>An ice cathedral, 13 m tall. lean: how far the breaking spire has tipped (degrees).</summary>
        public static GameObject IceCathedral(float lean)
        {
            GameObject go = Prop("Ice Cathedral"); if (go == null) return null; var rng = new System.Random(12);
            System.Action<MeshBuilder, Vector3, float, float, float> spire = (mb, at, h, r, yaw) =>
            {
                const int S = 7; float[] ys = { -1.4f, h * 0.16f, h * 0.52f, h * 0.8f, h }, rs = { 1.25f, 1f, 0.66f, 0.36f, 0.02f }; var ringPts = new Vector3[5, S];
                Vector2 bend = new Vector2(R(rng, -0.08f, 0.08f), R(rng, -0.05f, 0.05f)) * h; var j = new float[S]; for (int s = 0; s < S; s++) j[s] = R(rng, 0.78f, 1.2f);
                for (int i = 0; i < 5; i++) for (int s = 0; s < S; s++) { float a = yaw + s / (float)S * 6.283f; float q = r * rs[i] * j[s]; ringPts[i, s] = at + new Vector3(Mathf.Cos(a) * q + bend.x * ys[i] * ys[i] / (h * h), ys[i] + (i == 0 || i == 4 ? 0f : (j[s] - 1f) * h * 0.22f), Mathf.Sin(a) * q * 0.86f + bend.y * ys[i] / h); }
                for (int i = 0; i < 4; i++) for (int s = 0; s < S; s++) { mb.Accent = Mathf.Clamp01(0.15f + 0.25f * i + R(rng, -0.1f, 0.2f)); Vector3 a = ringPts[i, s], b = ringPts[i + 1, s], c = ringPts[i + 1, (s + 1) % S], d = ringPts[i, (s + 1) % S], o = (a + c) * 0.5f - at - new Vector3(bend.x * ys[i] * ys[i] / (h * h) * 0.5f + bend.x * ys[i + 1] * ys[i + 1] / (h * h) * 0.5f, 0f, bend.y * (ys[i] + ys[i + 1]) * 0.5f / h); o.y = 0.02f; mb.Triangle(0, a, b, c, o); mb.Triangle(0, a, c, d, o); }
            };
            var main = new MeshBuilder(1) { SmoothGroup = 0 };
            spire(main, new Vector3(-0.6f, 0f, 0f), 13f, 2.1f, 0.2f); spire(main, new Vector3(-2.7f, 0f, 0.5f), 8.6f, 1.6f, 1.1f); spire(main, new Vector3(0.7f, 0f, 1.4f), 9.8f, 1.5f, 2f); spire(main, new Vector3(-4.3f, 0f, -0.2f), 4.8f, 1.2f, 0.6f); spire(main, new Vector3(-1.6f, 0f, -1.5f), 5.4f, 1.2f, 2.6f); spire(main, new Vector3(-3.3f, 0f, -1.4f), 2.7f, 0.95f, 0.1f); spire(main, new Vector3(0.3f, 0f, -1.7f), 3.1f, 0.9f, 1.7f);
            Material ice = Stone("CathedralIce", new Color(0.42f, 0.62f, 0.85f), new Color(0.9f, 0.97f, 1f), new Color(0.03f, 0.1f, 0.19f)), shell = PropLook.Shared(new Color(0.14f, 0.42f, 0.7f), 0.03f, 1.5f), split = PropLook.Shared(new Color(0.3f, 0.95f, 1.2f), 1f, 0.6f);
            Mesh mm = main.ToMesh("Cathedral"); Part(go.transform, "Ice", mm, ice); PropLook.Child(go.transform, "Shell", mm, shell).transform.localScale = new Vector3(1.03f, 1.015f, 1.03f);
            Transform hinge = Child(go.transform, "Falling Spire").transform; hinge.localPosition = new Vector3(2.5f, -0.3f, 0f); hinge.localRotation = Quaternion.Euler(0f, 0f, -lean);
            var fall = new MeshBuilder(1) { SmoothGroup = 0 }; spire(fall, Vector3.zero, 10.6f, 1.45f, 0.9f); spire(fall, new Vector3(1.1f, 0f, -0.6f), 5.2f, 0.85f, 0.3f); Mesh fm = fall.ToMesh("Falling Spire"); Part(hinge, "Ice", fm, ice); PropLook.Child(hinge, "Shell", fm, shell).transform.localScale = new Vector3(1.04f, 1.015f, 1.04f);
            // The break: threads of light up its near face, and light pouring from the gap.
            var cr = new MeshBuilder(1);
            for (int k = 0; k < 3; k++) { Vector3 p = new Vector3(-0.35f + k * 0.4f, 0.1f, 0f); for (int i = 0; i < 13; i++) { Vector3 q = p + new Vector3(R(rng, -0.2f, 0.2f), R(rng, 0.25f, 0.62f), 0f); System.Func<Vector3, Vector3> face = v => { float f = Mathf.Clamp01(v.y / 10.6f); return new Vector3(v.x * (1f - f * 0.8f), v.y, -1.5f * Mathf.Lerp(1f, 0.1f, Mathf.Pow(f, 1.15f)) * 0.95f); }; Limb(cr, 0, face(p), face(q), 0.03f, 0.022f, 4, false); p = q; } }
            PropLook.Child(hinge, "Cracks", cr.ToMesh("Cracks"), split);
            for (int i = 0; i < 6; i++) Glare(go.transform, new Vector3(1.6f + i * 0.12f, 0.6f + i * 1.0f, -0.9f), 3.4f - i * 0.4f, new Color(0.1f, 0.42f, 0.6f));
            for (int i = 0; i < 12; i++) { Transform c = Part(go.transform, "Shard", Cached("IceShardLong", () => { var b = new MeshBuilder(1) { SmoothGroup = 0 }; b.Accent = 0.6f; b.Cylinder(0, Vector3.zero, 0.02f, 0.16f, 0.5f, 5, false); b.Cylinder(0, Vector3.up * 0.5f, 0.16f, 0f, 0.7f, 5, false); return b.ToMesh("Ice Splinter"); }), ice).transform; c.localPosition = new Vector3(R(rng, 1.6f, 5.4f), R(rng, 0.8f, 7f), R(rng, -1.6f, 0.4f)); c.localRotation = Quaternion.Euler(R(rng, 0, 360), R(rng, 0, 360), 0); c.localScale = Vector3.one * R(rng, 0.35f, 1f); }
            return go;
        }

        // ------------------------------------------------------------------ Storm Reach

        /// <summary>A storm oarfish, 14 m: a ribbon of silver that arches out of the sea under a burning crest. Returns where its crown is.</summary>
        public static GameObject Oarfish(float phase, out Vector3 crown)
        {
            crown = Vector3.zero; GameObject go = Prop("Storm Oarfish"); if (go == null) return null;
            float sway = Mathf.Sin(phase) * 0.35f; Vector2[] q = { new Vector2(-13.2f, -1.9f), new Vector2(-11.6f, -0.8f), new Vector2(-10f, 1.0f + sway), new Vector2(-8.3f, -0.9f), new Vector2(-6.8f, -0.8f), new Vector2(-5.1f, 1.9f - sway), new Vector2(-3.4f, -0.9f), new Vector2(-2.1f, -1.0f), new Vector2(-1.35f, 0.9f), new Vector2(-1.45f, 2.9f), new Vector2(-0.6f, 4.55f), new Vector2(0.75f, 4.75f), new Vector2(1.75f, 4.1f) };
            System.Func<float, Vector3> spine = t =>
            {
                float f = Mathf.Clamp01(t) * (q.Length - 1); int i = Mathf.Min(q.Length - 2, (int)f); f -= i; Vector2 a = q[Mathf.Max(0, i - 1)], b = q[i], c = q[i + 1], d = q[Mathf.Min(q.Length - 1, i + 2)];
                Vector2 v = 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f); return new Vector3(0f, v.y, v.x);
            };
            System.Func<float, Vector2> rad = t => { float r = 0.5f * Mathf.Pow(Mathf.Clamp01(t * 2.4f + 0.01f), 0.7f); r *= Mathf.Lerp(1f, 0.72f, Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.24f)); if (t > 0.86f) { float e = (t - 0.86f) / 0.14f; r *= (1f + 0.42f * Mathf.Sin(Mathf.Clamp01(e * 1.7f) * 3.14f)) * Mathf.Lerp(1f, 0.3f, Mathf.SmoothStep(0f, 1f, e * 1.05f)); if (e > 0.94f) r *= Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((e - 0.94f) / 0.0605f, 2f))) + 0.02f; } return new Vector2(r * Mathf.Lerp(0.5f, 0.75f, Mathf.Clamp01((t - 0.86f) / 0.1f)), r); };
            var m = new WildMesh(); Sweep(m, 150, 18, Vector3.right, spine, rad, (t, a) => M(0, 0, 1f));
            Part(go.transform, "Body", m.ToMesh("Oarfish"), Hide("OarfishSkin", new Color(0.1f, 0.14f, 0.26f), new Color(0.6f, 0.68f, 0.85f), new Color(0.35f, 0.9f, 1.4f), new Color(0.35f, 0.6f, 1.3f), 1.8f, 0.03f, 0.7f, new Vector2(16f, 120f), 0.3f));
            System.Func<float, Vector3> up = t => Vector3.Cross((spine(Mathf.Min(1f, t + 0.004f)) - spine(t - 0.004f)).normalized, Vector3.right).normalized;
            Material crest = Veil("OarfishCrest", new Color(0.3f, 0.06f, 0.4f), new Color(0.65f, 0.75f, 1.3f), 0.7f, 110f, 0.9f, 1.2f);
            Thin(go.transform, "Crest", Membrane("Crest", 440, 5, (x, y) => { float t = Mathf.Lerp(0.03f, 0.92f, x); return spine(t) + up(t) * (rad(t).y * 0.92f + y * (0.5f + 0.45f * Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.25f)) * (0.85f + 0.15f * Mathf.Sin(x * 700f)) * Mathf.Sin(Mathf.Clamp01(x * 6f) * 1.57f)); }), crest);
            Vector3 head = spine(0.915f), hu = up(0.915f); Material plume = Veil("OarfishPlume", new Color(0.4f, 0.1f, 0.6f), new Color(0.45f, 0.8f, 1.3f), 0.9f, 0f, 0f, 0.3f);
            for (int i = 0; i < 6; i++)
            {
                float k = i / 5f, len = 4.4f - 1.5f * k, sx = (i % 2 == 0 ? 1f : -1f) * (0.15f + 0.2f * k); Vector3 b = head + hu * 0.3f + new Vector3(0f, 0f, 0.1f - k * 0.45f);
                Thin(go.transform, "Plume", Membrane("Plume", 2, 40, (x, y) => b + new Vector3(sx * y * 2f, len * (0.62f * y - 0.62f * y * y) * (1f - 0.4f * k) + 0.12f * Mathf.Sin(y * 9f + i) * y, -len * (0.12f * y + 0.75f * y * y)) + new Vector3(0f, (x - 0.5f), (x - 0.5f) * 0.6f) * (0.13f * Mathf.Sqrt(1f - y) + 0.004f)), plume);
            }
            foreach (float s in new[] { -1f, 1f }) Ball(go.transform, "Eye", spine(0.935f) + up(0.935f) * 0.07f + new Vector3(s * rad(0.935f).x * 0.93f, 0f, 0f), 0.055f, Lamp("OarEye", new Color(0.8f, 0.95f, 1f), new Color(0.6f, 1f, 1.3f)));
            crown = head + hu * 0.85f; return go;
        }

        /// <summary>Lightning drawn as one bright thread with finer ones branching off it.</summary>
        public static GameObject Lightning(Vector3 a, Vector3 b, int seed)
        {
            GameObject go = Prop("Lightning"); if (go == null) return null; var rng = new System.Random(seed); var core = new MeshBuilder(1); var fine = new MeshBuilder(1);
            System.Action<MeshBuilder, Vector3, Vector3, float, float, int> bolt = null;
            bolt = (mb, p, q, w, amp, depth) =>
            {
                var pts = new List<Vector3> { p, q }; float j = amp;
                for (int it = 0; it < 5; it++) { for (int i = pts.Count - 1; i > 0; i--) pts.Insert(i, (pts[i] + pts[i - 1]) * 0.5f + new Vector3(R(rng, -j, j) * 0.3f, R(rng, -j, j), R(rng, -j, j))); j *= 0.52f; }
                for (int i = 1; i < pts.Count; i++) { Limb(mb, 0, pts[i - 1], pts[i], w, w, 4, false); if (depth > 0 && i % 7 == 3) bolt(fine, pts[i], pts[i] + new Vector3(R(rng, -1.4f, 1.4f), R(rng, -1.6f, 1.2f), R(rng, -0.8f, 0.8f)), w * 0.4f, 0.22f, depth - 1); }
            };
            bolt(core, a, b, 0.035f, 0.85f, 1);
            PropLook.Child(go.transform, "Core", core.ToMesh("Lightning"), PropLook.Shared(new Color(0.75f, 0.95f, 1.3f), 1.5f, 0.3f)); PropLook.Child(go.transform, "Threads", fine.ToMesh("Threads"), PropLook.Shared(new Color(0.35f, 0.45f, 1.2f), 1f, 0.3f));
            for (int i = 0; i <= 6; i++) Glare(go.transform, Vector3.Lerp(a, b, i / 6f), i == 0 || i == 6 ? 3.2f : 2.4f, new Color(0.13f, 0.25f, 0.6f));
            return go;
        }

        /// <summary>A waterspout of spray and mist, with torn rock circling in it.</summary>
        public static GameObject Spout(float height)
        {
            GameObject go = Prop("Spout"); if (go == null) return null;
            System.Func<float, Vector3> mid = t => new Vector3(1.6f * Mathf.Sin(t * 3f) * t, t * height, 0.6f * Mathf.Sin(t * 2.4f + 1f) * t); System.Func<float, float> rad = t => 0.55f + 0.7f * Mathf.Pow(1f - t, 9f) + 1.1f * t + 5.2f * Mathf.Pow(t, 4.5f);
            Color dark = new Color(0.03f, 0.05f, 0.13f), lit = new Color(0.42f, 0.6f, 0.95f);
            Thin(go.transform, "Cloak", Tube("Cloak", 60, 40, mid, (t, a) => rad(t) * (1.55f + 0.1f * Mathf.Sin(a * 3f + t * 9f))), Vapor("SpoutCloak", dark, lit * 0.6f, 0.75f, 1.6f, 1.5f, 1.4f, 0.8f, new Vector2(1.3f, 7f), 0.03f, 0.3f));
            Thin(go.transform, "Core", Tube("Core", 60, 36, mid, (t, a) => rad(t)), Vapor("SpoutCore", dark * 1.6f, lit * 1.25f, 1.5f, 0.8f, 3.2f, 2.6f, 1.2f, new Vector2(1.5f, 10f), 0.01f, 0.28f));
            for (int i = 0; i < 3; i++) { float k = 1f + i * 0.75f, off = i * 2f; Thin(go.transform, "Spray", Tube("Spray", 12, 36, t => new Vector3(0f, -0.3f + t * (2.6f - i * 0.5f), 0f), (t, a) => (1.5f + 0.4f * Mathf.Sin(a * 5f + off)) * k * (0.75f + 0.55f * t)), Vapor("SpoutSpray" + i, new Color(0.1f, 0.2f, 0.42f), new Color(0.7f, 0.9f, 1.15f), 0.85f - i * 0.15f, 1.1f, 0.4f, 2f, 0.5f, new Vector2(2.4f, 2.2f), 0.02f, 0.95f)); }
            for (int i = 0; i < 4; i++) { float x = i * 1.571f; Thin(go.transform, "Cloud", Tube("Cloud", 14, 30, t => mid(1f) + new Vector3(Mathf.Cos(x) * 4.2f, -2.6f + t * 4.6f, Mathf.Sin(x) * 2.4f), (t, a) => 5.6f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(t * 2f - 1f, 2f))) + 0.02f), Vapor("SpoutCloud", dark * 0.9f, lit * 0.42f, 1f, 1.5f, 0.2f, 0.2f, 0.1f, new Vector2(1.8f, 2.4f), 0.3f, 0.3f)); }
            var rng = new System.Random(3); Material rock = Stone("SpoutRock", new Color(0.16f, 0.18f, 0.27f), NoAccent, new Color(0.01f, 0.018f, 0.035f));
            for (int i = 0; i < 16; i++) { float t = 0.06f + i * 0.042f, a = i * 2.4f, r = rad(t) * 1.5f + 0.5f; Transform c = Part(go.transform, "Rock", ChunkMesh(i % 3), rock).transform; c.localPosition = mid(t) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); c.localRotation = Quaternion.Euler(R(rng, 0, 360), R(rng, 0, 360), 0f); c.localScale = Vector3.one * R(rng, 0.25f, i % 5 == 0 ? 1.3f : 0.7f); }
            return go;
        }

        // ------------------------------------------------------------------ Aurora Deep

        public static GameObject GlassSquid()
        {
            GameObject go = Prop("Glass Squid"); if (go == null) return null;
            Mesh mesh = Cached("GlassSquid", () =>
            {
                var m = new WildMesh(); Sweep(m, 20, 12, Vector3.right, t => new Vector3(0f, 0f, -0.15f + 1.05f * t), t => Vector2.one * Mathf.Max(0.004f, 0.135f * Mathf.Pow(1f - t, 0.5f) * (0.82f + 0.3f * Mathf.Sin(t * 2.6f + 0.4f))), (t, a) => M(0, 0, 1f)); m.Ellipsoid(new Vector3(0f, 0f, -0.2f), new Vector3(0.09f, 0.08f, 0.13f), Quaternion.identity, 8, 10, p => M(0, 0, 0.3f));
                for (int i = 0; i < 8; i++) { float a = i / 8f * 6.283f + 0.3f, cx = Mathf.Cos(a), cy = Mathf.Sin(a), len = i % 4 == 1 ? 1.5f : 0.95f, w = i; Sweep(m, 9, 4, Vector3.right, t => { float q = 1f - t; return new Vector3(cx * (0.05f + 0.06f * Mathf.Sin(q * 3f)) + 0.05f * Mathf.Sin(q * 5f + w), cy * (0.045f + 0.05f * Mathf.Sin(q * 3f)) + 0.04f * Mathf.Cos(q * 4f + w) * q, -0.28f - q * len); }, t => Vector2.one * Mathf.Lerp(0.004f, 0.022f, t), (t, q) => M(0, 0, 1f)); }
                return m.ToMesh("Glass Squid");
            });
            Part(go.transform, "Body", mesh, Hide("GlassSquidSkin", new Color(0.06f, 0.05f, 0.24f), new Color(0.3f, 0.28f, 0.6f), new Color(0.3f, 1f, 1.3f), new Color(0.4f, 0.7f, 1.5f), 2.6f, 0.09f, 2.4f, new Vector2(16f, 20f), 0.65f));
            Material fin = Veil("SquidFin", new Color(0.12f, 0.12f, 0.5f), new Color(0.4f, 1f, 1.2f), 0.55f, 8f, 0.5f, 1.2f);
            foreach (float s in new[] { -1f, 1f }) { float sd = s; Thin(go.transform, "Fin", Cached("SquidFin" + s, () => Membrane("Squid Fin", 12, 5, (x, y) => new Vector3(sd * (0.04f + 0.36f * y * Mathf.Sin(3.14f * Mathf.Clamp(x, 0.02f, 0.98f))), 0.02f + 0.06f * y, 0.42f + 0.46f * x - 0.12f * y))), fin); }
            return go;
        }

        /// <summary>A star of the constellation: a point of light in two fine turning rings, over the water.</summary>
        public static GameObject Star(bool hot)
        {
            GameObject go = Prop("Star"); if (go == null) return null; Color c = hot ? new Color(1.1f, 0.28f, 0.12f) : new Color(0.45f, 0.85f, 1.2f);
            Material line = PropLook.Shared(c * 0.75f, 0.9f, 0.4f); Mesh ring = Cached("StarRing", () => PropMeshes.MakeRing(0.62f, 0.011f, 56, 5)), inner = Cached("StarRing2", () => PropMeshes.MakeRing(0.42f, 0.008f, 48, 5));
            Transform a = PropLook.Child(go.transform, "Ring", ring, line).transform; a.localRotation = Quaternion.Euler(24f, 0f, 18f); Transform b = PropLook.Child(go.transform, "Ring", inner, line).transform; b.localRotation = Quaternion.Euler(78f, 40f, 0f);
            PropLook.Child(go.transform, "Point", BallMesh, PropLook.Shared(c, 1.4f, 0.5f)).transform.localScale = Vector3.one * 0.24f; Glare(go.transform, Vector3.zero, 2.6f, c * 0.55f);
            for (int i = 0; i < 2; i++) { var mb = new MeshBuilder(1); Vector3 d = i == 0 ? Vector3.up * 1.35f : Vector3.right * 0.8f; Limb(mb, 0, Vector3.zero, d, 0.03f, 0f, 5, false); Limb(mb, 0, Vector3.zero, -d, 0.03f, 0f, 5, false); PropLook.Child(go.transform, "Ray", mb.ToMesh("Ray"), PropLook.Shared(c, 1.2f, 0.3f)); }
            return go;
        }
        public static GameObject StarThread(Vector3 a, Vector3 b, bool hot)
        {
            GameObject go = Prop("Star Thread"); if (go == null) return null; var mb = new MeshBuilder(1); Limb(mb, 0, a, b, hot ? 0.05f : 0.024f, hot ? 0.05f : 0.024f, 6, false);
            PropLook.Child(go.transform, "Line", mb.ToMesh("Thread"), PropLook.Shared(hot ? new Color(1.2f, 0.4f, 0.2f) : new Color(0.3f, 0.65f, 0.95f), hot ? 1.4f : 0.9f, 0.3f));
            if (hot) { int n = Mathf.CeilToInt((b - a).magnitude / 0.7f); for (int i = 0; i <= n; i++) Glare(go.transform, Vector3.Lerp(a, b, i / (float)n), 1.7f, new Color(0.42f, 0.06f, 0.02f)); }
            return go;
        }

        // ------------------------------------------------------------------ Kraken Hollow

        /// <summary>An elder nautilus, its shell 5 m across, banded with ember light. reach: 0 arms gathered, 1 spread wide as it draws the sea in.</summary>
        public static GameObject Nautilus(float reach)
        {
            GameObject go = Prop("Elder Nautilus"); if (go == null) return null; const float G = 3.05f, Turns = 2.9f, End = -1.15f, Size = 2.75f;
            System.Func<float, float> ang = t => End - (1f - t) * Turns * 6.283185f, outer = t => Size * Mathf.Pow(G, -(1f - t) * Turns);
            System.Func<float, Vector3> spine = t => { float a = ang(t), c = outer(t) * (1f + 1f / G) * 0.5f; return new Vector3(0f, Mathf.Sin(a) * c, Mathf.Cos(a) * c); };
            System.Func<float, Vector2> rad = t => { float r = outer(t) * (1f - 1f / G) * 0.5f; return new Vector2(r * 1.12f, r * 1.03f); };
            var m = new WildMesh(); Sweep(m, 200, 32, Vector3.right, spine, rad, (t, a) => M(0, 0, 0.6f)); Part(go.transform, "Shell", m.ToMesh("Nautilus Shell"), Hide("NautilusShell", new Color(0.1f, 0.045f, 0.2f), new Color(0.3f, 0.14f, 0.42f), new Color(1.2f, 0.35f, 0.12f), new Color(0.55f, 0.25f, 1.2f), 0f, 0.02f, 0.5f, new Vector2(30f, 160f), 0.25f));
            System.Func<float, float, float, Vector3> skin = (t, a, k) => { Vector3 d = (spine(Mathf.Min(1f, t + 0.002f)) - spine(t - 0.002f)).normalized, u = Vector3.Cross(d, Vector3.right).normalized; Vector2 r = rad(t) * k; return spine(t) + Vector3.right * (Mathf.Cos(a) * r.x) + u * (Mathf.Sin(a) * r.y); };
            Material band = Veil("NautilusBand", new Color(1.25f, 0.42f, 0.12f), new Color(0.8f, 0.1f, 0.2f), 0.95f, 0f, 0f, 0f, 0.2f);
            for (int i = 0; i < 44; i++)
            {
                float t0 = 0.985f - i * 0.0155f, len = i % 2 == 0 ? 2.2f : 1.5f;
                foreach (float s in new[] { -1f, 1f }) { float sd = s; Thin(go.transform, "Band", Membrane("Band", 4, 16, (x, y) => skin(Mathf.Clamp(t0 - 0.016f * y * y + (x - 0.5f) * 0.0048f * Mathf.Sqrt(Mathf.Clamp01(1f - y)) * (1f + 0.35f * Mathf.Sin(y * 11f)), 0.01f, 0.998f), -1.5708f + sd * y * len, 1.03f)), band); }
            }
            // The lip of the shell, and the dark behind the arms.
            var lip = new WildMesh(); Sweep(lip, 2, 40, Vector3.right, t => spine(0.996f + 0.004f * t), t => rad(1f) * 1.018f, (t, a) => M(0, 0, 0)); Part(go.transform, "Lip", lip.ToMesh("Lip"), Lamp("NautilusLip", new Color(0.8f, 0.4f, 0.7f), new Color(0.45f, 0.14f, 0.5f)));
            Vector3 mouth = spine(1f), fwd = (spine(1f) - spine(0.997f)).normalized, up = Vector3.Cross(fwd, Vector3.right).normalized; Vector2 mr = rad(1f); Quaternion face = Quaternion.LookRotation(fwd, up);
            Transform body = Child(go.transform, "Animal").transform; body.localPosition = mouth; body.localRotation = face;
            var am = new WildMesh(); am.Ellipsoid(new Vector3(0f, -0.05f, -0.15f), new Vector3(mr.x * 0.93f, mr.y * 0.9f, 0.55f), Quaternion.identity, 16, 28, p => M(0, 0, 0.4f)); am.Ellipsoid(new Vector3(0f, mr.y * 0.42f, 0.05f), new Vector3(mr.x * 0.8f, mr.y * 0.55f, 0.95f), Quaternion.Euler(-14f, 0f, 0f), 16, 28, p => M(0, 0, 0.4f));
            Part(body, "Hood", am.ToMesh("Nautilus Hood"), Hide("NautilusHood", new Color(0.17f, 0.04f, 0.13f), new Color(0.36f, 0.1f, 0.22f), new Color(1.1f, 0.35f, 0.15f), new Color(0.9f, 0.25f, 0.45f), 0f, 0.02f, 0.9f, new Vector2(12f, 14f), 0.35f));
            var arms = new WildMesh(); var tips = new WildMesh(); var rng = new System.Random(6);
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.39996f, q = Mathf.Sqrt((i + 0.5f) / 26f), len = R(rng, 2.3f, 3.7f), ph = R(rng, 0f, 6.28f), open = Mathf.Lerp(0.22f, 1f, reach) * (0.35f + q); Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.85f, 0f), sideways = new Vector3(-dir.y, dir.x, 0f).normalized;
                System.Func<float, Vector3> arm = t => new Vector3(dir.x * mr.x * 0.68f * q, dir.y * mr.y * 0.5f * q - 0.32f, 0.2f) + dir * (open * len * 0.62f * Mathf.Pow(t, 1.35f)) + Vector3.forward * (len * (t - 0.32f * t * t)) + sideways * (0.24f * Mathf.Sin(t * 5.2f + ph) * t) + Vector3.up * (0.3f * t * t);
                System.Func<float, float> thick = t => 0.085f * Mathf.Pow(1f - t, 0.85f) + 0.006f; Sweep(arms, 22, 7, sideways, arm, t => Vector2.one * thick(t), (t, k) => M(0, 0, 1f)); Sweep(tips, 8, 6, sideways, t => arm(0.84f + 0.16f * t), t => Vector2.one * (thick(0.84f + 0.16f * t) + 0.003f), (t, k) => M(0, 0, 0));
            }
            Part(body, "Arms", arms.ToMesh("Nautilus Arms"), Hide("NautilusArm", new Color(0.2f, 0.05f, 0.16f), new Color(0.45f, 0.14f, 0.28f), new Color(1.2f, 0.4f, 0.16f), new Color(1f, 0.3f, 0.5f), 0.7f, 0.05f, 0f, Vector2.one, 0f)); Part(body, "Tips", tips.ToMesh("Nautilus Tips"), Lamp("NautilusTip", new Color(1f, 0.5f, 0.2f), new Color(0.95f, 0.3f, 0.07f)));
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 e = new Vector3(s * mr.x * 0.88f, 0.02f, 0.32f); var eye = new WildMesh(); eye.Ellipsoid(e, new Vector3(0.05f, 0.035f, 0.17f), Quaternion.Euler(-14f, 0f, 0f), 10, 16, p => M(0, 0, 0)); Part(body, "Eye", eye.ToMesh("Nautilus Eye"), Lamp("NautilusEye", new Color(1f, 0.5f, 0.2f), new Color(1f, 0.35f, 0.08f)));
            }
            Glare(body, new Vector3(0f, -0.2f, 1.4f), 4.5f, new Color(0.35f, 0.08f, 0.14f)); return go;
        }

        /// <summary>A black smoker: a cluster of old chimneys, embers in their seams, smoke or a bright jet above.</summary>
        public static GameObject Vent(int seed, float blow)
        {
            GameObject go = Prop("Vent"); if (go == null) return null; var rng = new System.Random(seed); var mb = new MeshBuilder(1) { SmoothGroup = 0 }; var fire = new MeshBuilder(1); Vector4[] ch = { new Vector4(0, 0, 3.6f, 0.62f), new Vector4(0.95f, 0.3f, 2.5f, 0.46f), new Vector4(-0.85f, 0.35f, 1.9f, 0.42f), new Vector4(0.3f, -0.85f, 1.35f, 0.38f), new Vector4(-0.55f, -0.7f, 0.8f, 0.36f), new Vector4(1.35f, -0.55f, 0.6f, 0.4f) };
            foreach (Vector4 c in ch)
            {
                const int L = 11, S = 10; System.Func<int, int, Vector3> P; var off = new float[L + 1, S]; for (int i = 0; i <= L; i++) for (int s = 0; s < S; s++) off[i, s] = R(rng, 0.8f, 1.22f);
                float lx = R(rng, -0.12f, 0.12f) * c.z, lz = R(rng, -0.1f, 0.1f) * c.z; P = (i, s) => { float t = i / (float)L, a = (s % S) / (float)S * 6.283f, r = c.w * (0.62f + 1.25f * Mathf.Pow(1f - t, 2.2f)) * off[i, s % S] * (1f + 0.13f * Mathf.Sin(t * 17f)); return new Vector3(c.x + lx * t * t + Mathf.Cos(a) * r, -1f + (c.z + 1f) * t, c.y + lz * t * t + Mathf.Sin(a) * r); };
                for (int i = 0; i < L; i++) for (int s = 0; s < S; s++) { Vector3 o = P(i, s) - new Vector3(c.x, P(i, s).y, c.y); mb.Triangle(0, P(i, s), P(i + 1, s), P(i + 1, s + 1), o); mb.Triangle(0, P(i, s), P(i + 1, s + 1), P(i, s + 1), o); }
                for (int s = 0; s < S; s++) { Limb(fire, 0, P(L, s), P(L, s + 1), 0.022f, 0.022f, 4, false); }
                for (int k = 0; k < 3; k++) { int s = rng.Next(S), i = 1 + rng.Next(3); for (int q = 0; q < 6 && i < L - 1; q++) { int s2 = s + rng.Next(-1, 2); if (s2 < 0) s2 += S; Limb(fire, 0, P(i, s), P(i + 1, s2), 0.018f, 0.014f, 4, false); s = s2; i++; } }
                if (c.z > 1.8f && blow <= 0f) { Vector3 top = new Vector3(c.x + lx, c.z - 0.15f, c.y + lz); float h = c.z * 1.7f; Thin(go.transform, "Smoke", Tube("Smoke", 26, 20, t => top + new Vector3(1.3f * t * t + 0.25f * Mathf.Sin(t * 7f) * t, t * h, 0.7f * t * t), (t, a) => c.w * 0.6f + 1.5f * Mathf.Pow(t, 1.2f) * c.w * 1.6f), Vapor("VentSmoke", new Color(0.02f, 0.012f, 0.04f), new Color(0.22f, 0.14f, 0.4f), 1.15f, 1.3f, 0.5f, 0.3f, 0.9f, new Vector2(1.5f, 5f), 0.02f, 0.6f, new Color(0.7f, 0.18f, 0.03f))); }
            }
            Part(go.transform, "Chimneys", mb.ToMesh("Vent"), Stone("VentRock", new Color(0.1f, 0.075f, 0.14f), NoAccent, new Color(0.012f, 0.005f, 0.014f))); PropLook.Child(go.transform, "Embers", fire.ToMesh("Embers"), PropLook.Shared(new Color(1.15f, 0.3f, 0.05f), 1f, 0.4f)); Glare(go.transform, new Vector3(0f, 3.6f, 0f), 2.6f, new Color(0.5f, 0.12f, 0.02f));
            if (blow > 0f)
            {
                float h = 7.5f * blow; Thin(go.transform, "Jet", Tube("Jet", 26, 24, t => new Vector3(0f, 3.3f + t * h, 0f), (t, a) => 0.36f + 1.0f * Mathf.Pow(t, 1.3f)), Vapor("VentJet", new Color(0.2f, 0.12f, 0.5f), new Color(0.85f, 0.75f, 1.25f), 1.6f, 0.8f, 0.8f, 1f, 3f, new Vector2(1.6f, 6f), 0.01f, 0.5f, new Color(1f, 0.38f, 0.1f)));
                Thin(go.transform, "Steam", Tube("Steam", 26, 24, t => new Vector3(0f, 3.2f + t * h * 1.05f, 0f), (t, a) => 0.6f + 2.1f * Mathf.Pow(t, 1.4f)), Vapor("VentSteam", new Color(0.06f, 0.04f, 0.18f), new Color(0.4f, 0.34f, 0.8f), 0.7f, 1.8f, 0.5f, 0.6f, 1.6f, new Vector2(1.5f, 4f), 0.02f, 0.6f, new Color(0.35f, 0.1f, 0.04f)));
            }
            return go;
        }
    }
}
