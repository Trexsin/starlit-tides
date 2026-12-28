// IndigoForge (scratch): what the Indigo Tide grows into. Three paths, each with a Form II and a Form III,
// all built on the game's own porcelain hull, in blue, white and gold.
//   indigo_wave2/3   a breaking wave: a small one at the stern and curls along the rim, then a great one over the deck
//   indigo_koi2/3    a koi: tail and side fins, then head, scales, back fin and a veil tail
//   indigo_fan2/3    folding fans: a wide fan set across the boat and one at the stern, then a peacock's tail of them
// Run: IG=wave2,wave3,... -executeMethod StarlitTides.EditorTools.WayfarerForge.BakeIndigo
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static MeshCollider igHull;
        static Vector3 igLantern; static float igLanternSize;
        static readonly List<Vector4> igMore = new List<Vector4>();

        public static void BakeIndigo()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) IndigoOne(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        static Material IgLit(string name, float smooth, float glow)
        {
            string tp = Gen + "Textures/indigo2_" + name + ".png"; var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (ti.anisoLevel != 4) { ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp); var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", tex); m.SetFloat("_Smoothness", smooth); m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * glow); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            return IgSave(m, name);
        }

        static Material IgSave(Material m, string name)
        {
            string p = Gen + "Materials/indigo2_" + name + ".mat"; var old = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (old == null) { AssetDatabase.CreateAsset(m, p); return m; }
            old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; old.globalIlluminationFlags = m.globalIlluminationFlags; EditorUtility.SetDirty(old); return old;
        }

        static void IndigoOne(string name)
        {
            string id = "indigo_" + name; bool wave = name.StartsWith("wave"), koi = name.StartsWith("koi"), fan = name.StartsWith("fan"), three = name.EndsWith("3");
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform;
            var parts = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Part").ToList(); var meshes = new List<Mesh>();
            Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            var goldBright = new Material(Old(2)); goldBright.SetColor("_BaseColor", new Color(0.86f, 0.64f, 0.34f)); goldBright.SetColor("_EmissionColor", three ? new Color(0.34f, 0.21f, 0.08f) : new Color(0.2f, 0.13f, 0.06f));
            var white = new Material(Old(3)); white.SetFloat("_Smoothness", 0.8f); white.EnableKeyword("_EMISSION"); white.SetColor("_EmissionColor", new Color(0.16f, 0.18f, 0.24f)); white.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            var blue = new Material(Old(4)); blue.SetFloat("_Smoothness", 0.75f); blue.EnableKeyword("_EMISSION"); blue.SetColor("_EmissionColor", new Color(0.015f, 0.04f, 0.17f)); blue.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            var mats = new Dictionary<string, Material>
            {
                ["gold"] = IgSave(goldBright, three ? "gold_iii" : "gold_ii"), ["white"] = IgSave(white, "white"), ["blue"] = IgSave(blue, "blue"), ["lacquer"] = Old(5),
                ["wave"] = IgLit("wave", 0.72f, 0.24f), ["wavein"] = IgLit("wavein", 0.72f, 0.2f), ["scale"] = IgLit("scale", 0.7f, 0.2f), ["head"] = IgLit("head", 0.75f, 0.2f),
                ["fin"] = IgLit("fin", 0.6f, 0.26f), ["fan"] = IgLit("fan", 0.35f, 0.26f), ["fanpale"] = IgLit("fanpale", 0.35f, 0.2f),
            };
            var mb = mats.Keys.ToDictionary(k => k, k => new MB());

            // what stays of the boat: the hull always; the bow curl and the fan by path
            bool keepCurl = false, keepFan = name == "wave2" || name == "koi2", crook = false;
            MeshFilter MF(int i) => parts.First(r => r != null && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var hullGo = MF(1); igHull = hullGo.gameObject.AddComponent<MeshCollider>(); igHull.sharedMesh = hullGo.sharedMesh; Physics.SyncTransforms();
            void Cut(int i, Func<Vector3, bool> keep)
            {
                MeshFilter f = MF(i); Mesh s = f.sharedMesh; Vector3[] v = s.vertices; int[] t = s.triangles; var nt = new List<int>();
                for (int k = 0; k < t.Length; k += 3) if (keep((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f)) { nt.Add(t[k]); nt.Add(t[k + 1]); nt.Add(t[k + 2]); }
                if (nt.Count == 0) { UnityEngine.Object.DestroyImmediate(f.gameObject); return; }
                var m = UnityEngine.Object.Instantiate(s); m.name = id + " old " + i; m.SetTriangles(nt, 0); m.Optimize(); f.sharedMesh = m; meshes.Add(m);
            }
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || (Mathf.Abs(p.z) < 0.12f));
            Cut(2, p => (keepCurl || !Curl(p)) && (keepFan || !Fan(p)));
            if (!keepCurl) { Cut(3, p => false); Cut(4, p => false); }
            Cut(5, p => p.z < -0.79f && !(Mathf.Abs(p.z + 0.85f) < 0.03f && p.y > 1.4f) ? crook : keepFan);
            if (!keepFan) { Cut(6, p => false); }
            Cut(7, p => false); Cut(8, p => false);

            igMore.Clear(); igLanternSize = 1f; igLantern = new Vector3(0f, 0.92f, -1.35f);
            switch (name)
            {
                case "wave2": IgWave2(mb); break; case "wave3": IgWave3(mb); break;
                case "koi2": IgKoi2(mb); break; case "koi3": IgKoi3(mb); break;
                case "fan2": IgFan2(mb); break; case "fan3": IgFan3(mb); break;
            }

            // the lantern, moved to its new hook, and smaller copies of it
            var lan = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Part" && r.sharedMaterial != null && new[] { "indigo_9", "indigo_10", "indigo_11", "indigo_12" }.Contains(r.sharedMaterial.name)).ToList();
            Vector3 lc = new Vector3(0f, 0.92f, -1.35f);
            foreach (Vector4 q in igMore) foreach (var r in lan) { var c = UnityEngine.Object.Instantiate(r.gameObject, tr); c.name = "Part"; c.transform.localScale = Vector3.one * q.w; c.transform.localPosition = new Vector3(q.x, q.y, q.z) - lc * q.w; }
            foreach (var r in lan) { r.transform.localScale = Vector3.one * igLanternSize; r.transform.localPosition = igLantern - lc * igLanternSize; }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.parent == tr && (t.name == "FX Light" || (t.name.StartsWith("FX ") && (t.localPosition - lc).magnitude < 0.45f))) t.localPosition += igLantern - lc;

            foreach (var kv in mb)
            {
                if (kv.Value.v.Count == 0) continue;
                var go = new GameObject("Part"); go.transform.SetParent(tr, false); Mesh m = kv.Value.Mesh(id + " " + kv.Key); meshes.Add(m);
                go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key]; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off;
            }
            UnityEngine.Object.DestroyImmediate(igHull);
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " new tris " + mb.Values.Sum(q => q.t.Count / 3) + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))));
        }

        // ---------------------------------------------------------------- shapes
        /// <summary>A smooth two-sided sheet with a little body; uv = (a, b).</summary>
        static void Surf(MB front, MB back, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, float thick = 0.012f)
        {
            int s0 = front.v.Count; const float e = 0.004f; var P = new Vector3[na + 1, nb + 1]; var Q = new Vector3[na + 1, nb + 1];
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++)
            {
                float a = i / (float)na, b = j / (float)nb; P[i, j] = f(a, b);
                Vector3 da = f(Mathf.Min(1f, a + e), b) - f(Mathf.Max(0f, a - e), b), db = f(a, Mathf.Min(1f, b + e)) - f(a, Mathf.Max(0f, b - e)); Vector3 n = Vector3.Cross(da, db);
                if (n.sqrMagnitude < 1e-14f) { float a2 = Mathf.Clamp(a, 0.03f, 0.97f), b2 = Mathf.Clamp(b, 0.03f, 0.97f); n = Vector3.Cross(f(a2 + e, b2) - f(a2 - e, b2), f(a2, b2 + e) - f(a2, b2 - e)); }
                Q[i, j] = n.normalized;
            }
            foreach (var side in new[] { (front, 1f), (back, -1f) })
            {
                int s = side.Item1.v.Count;
                for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++) side.Item1.V(P[i, j] + Q[i, j] * (side.Item2 * thick * 0.5f), Q[i, j] * side.Item2, uv(i / (float)na, j / (float)nb));
                for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++) { int k = s + i * (nb + 1) + j, l = k + nb + 1; side.Item1.t.AddRange(new[] { k, l, k + 1, k + 1, l, l + 1 }); }
            }
        }

        static Vector3 Spline(Vector3[] p, float u)
        {
            float x = Mathf.Clamp01(u) * (p.Length - 1); int i = Mathf.Min((int)x, p.Length - 2); float t = x - i;
            Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
            if (i == 0) a = 2f * b - c; if (i == p.Length - 2) d = 2f * c - b;
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        }

        /// <summary>The hull's outside at (y, z) on side s, pushed out by 'off'; its rim's height and half breadth.</summary>
        static Vector3 HullOut(float s, float y, float z, float off)
        {
            if (igHull.Raycast(new Ray(new Vector3(s * 2f, y, z), new Vector3(-s, 0f, 0f)), out RaycastHit h, 1.995f)) return h.point + h.normal * (Vector3.Dot(h.normal, new Vector3(s, 0f, 0f)) >= 0f ? off : -off);
            return new Vector3(s * off, y, z);
        }
        static float RimY(float z) { float lo = 0.2f, hi = 0.75f; for (int i = 0; i < 16; i++) { float m = (lo + hi) * 0.5f; if (igHull.Raycast(new Ray(new Vector3(2f, m, z), Vector3.left), out _, 1.999f)) lo = m; else hi = m; } return lo; }

        /// <summary>A porcelain wave curl: a tapering stem that rises from 'at', leans along 'fwd' and rolls into a spiral, with blue lines and a gold bead.</summary>
        static Vector3 WaveCurl(Dictionary<string, MB> mb, Vector3 at, Vector3 fwd, float size, float fat = 0.105f, int foam = 5)
        {
            fwd.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, fwd);
            Vector3 C(float u)
            {
                if (u < 0.5f) { float t = u / 0.5f; Vector2 a = new Vector2(0f, 0f), b = new Vector2(-0.10f, 0.34f), c = new Vector2(-0.02f, 0.80f), d = new Vector2(0.31f, 0.86f); float w = 1f - t; Vector2 q = w * w * w * a + 3f * w * w * t * b + 3f * w * t * t * c + t * t * t * d; return at + (fwd * q.x + Vector3.up * q.y) * size; }
                float s = (u - 0.5f) / 0.5f, an = Mathf.PI * 0.5f - 0.12f - s * 4.9f, r = Mathf.Lerp(0.23f, 0.05f, Mathf.Pow(s, 0.8f)); Vector2 o = new Vector2(0.29f, 0.63f);
                return at + (fwd * (o.x + Mathf.Cos(an) * r) + Vector3.up * (o.y + Mathf.Sin(an) * r)) * size;
            }
            float R(float u) => size * fat * Mathf.Lerp(1.15f, 0.30f, Mathf.Pow(u, 0.8f));
            Tube(mb["white"], C, R, 56, 14, 1f); Sphere(mb["white"], C(1f), R(1f) * 1.02f, 10, 8);
            Vector3 Out(float u) { Vector3 t = (C(Mathf.Min(1f, u + 0.01f)) - C(Mathf.Max(0f, u - 0.01f))).normalized; return Vector3.Cross(side, t); }
            foreach (float a in new[] { -52f, 0f, 52f }) Tube(mb["blue"], v => { float u = Mathf.Lerp(0.05f, 0.82f - 0.004f * Mathf.Abs(a), v); Vector3 n = Out(u) * -1f; n = Quaternion.AngleAxis(a, (C(u + 0.01f) - C(u - 0.01f)).normalized) * n; return C(u) + n * (R(u) * 0.93f); }, v => size * 0.0165f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.95f, v)) + 0.001f, 40, 6, 1f);
            for (int k = 0; k < foam; k++) { float u = Mathf.Lerp(0.30f, 0.72f, k / (float)Mathf.Max(1, foam - 1)); Vector3 n = -Out(u); Claw(mb, C(u) + n * R(u) * 0.7f, n, (C(u + 0.01f) - C(u - 0.01f)).normalized, size * (0.15f + 0.04f * Mathf.Sin(k * 2.1f)), size * 0.03f); }
            Sphere(mb["gold"], at + (fwd * 0.29f + Vector3.up * 0.63f) * size, size * 0.052f, 14, 10);
            return C(0.62f);
        }

        /// <summary>A finger of foam: a small tapering hook from b out along n, bending to 'over'.</summary>
        static void Claw(Dictionary<string, MB> mb, Vector3 b, Vector3 n, Vector3 over, float len, float r)
        {
            Vector3 c1 = b + n * len * 0.55f, c2 = b + n * len * 0.95f + over * len * 0.35f, d = b + n * len * 0.55f + over * len * 0.85f;
            Tube(mb["white"], u => Bez(b, c1, c2, d, u), u => r * Mathf.Lerp(1f, 0.38f, u), 10, 8, 1f); Sphere(mb["white"], d, r * 0.42f, 8, 6);
        }

        /// <summary>A wave that rises at the stern and rolls forward: k its size, tall 0 to 1 how far it reaches over the deck.</summary>
        static Func<float, float, Vector3> SternWave(Dictionary<string, MB> mb, Vector3[] line, float w0, float w1, float w2, float wrap, float lean, int claws, float clawLen)
        {
            Vector3 F(float a, float b)
            {
                float x = a * 2f - 1f, half = b < 0.55f ? Mathf.Lerp(w0, w1, Smooth(0f, 0.55f, b)) : Mathf.Lerp(w1, w2, Smooth(0.55f, 1f, b)); Vector3 p = Spline(line, b), p0 = line[0];
                float low = 1f - 0.27f * x * x + lean * x + 0.028f * Mathf.Sin(x * 9f + 1f) * b;
                Vector3 q = p0 + (p - p0) * low; q.x = x * half; q.z += wrap * x * x * (1f - 0.35f * b); return q;
            }
            Surf(mb["wave"], mb["wavein"], F, 56, 60, (a, b) => new Vector2(a, b * 0.98f + 0.01f), 0.045f);
            foreach (float a in new[] { 0f, 1f }) Tube(mb["white"], v => F(a, v), v => 0.03f, 48, 10, 1f);
            Tube(mb["white"], v => F(v, 1f), v => 0.036f, 56, 10, 1f);
            for (int k = 0; k < claws; k++)
            {
                float a = (k + 0.5f) / claws, s = 1f + 0.28f * Mathf.Sin(k * 2.4f); Vector3 p = F(a, 1f), t = (F(a, 1f) - F(a, 0.96f)).normalized, dn = (t * 0.6f + Vector3.down * 0.5f + new Vector3((a - 0.5f) * 0.5f, 0f, 0f)).normalized;
                Claw(mb, p - t * 0.02f, t, dn, clawLen * s, 0.036f);
                foreach (float o in new[] { -0.3f, 0.3f }) { Vector3 q = F(Mathf.Clamp01(a + o / claws), 0.93f), n = Vector3.Cross(F(a + 0.005f, 0.93f) - F(a - 0.005f, 0.93f), F(a, 0.94f) - F(a, 0.92f)).normalized; if (n.y < 0f) n = -n; Claw(mb, q, (n + t * 0.4f).normalized, t, clawLen * 0.75f * s, 0.028f); }
            }
            // thin gold along the shoulder of the wave
            Tube(mb["gold"], v => { Vector3 n = Vector3.Cross(F(v + 0.004f, 0.70f) - F(v - 0.004f, 0.70f), F(v, 0.71f) - F(v, 0.69f)).normalized; if (n.y < 0f) n = -n; return F(v, 0.70f + 0.012f * Mathf.Sin(v * 40f)) + n * 0.024f; }, v => 0.012f, 90, 7, 1f);
            return F;
        }

        static void RimCurls(Dictionary<string, MB> mb, float[] zs, float[] sizes)
        {
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < zs.Length; i++) { float y = RimY(zs[i]); Vector3 p = HullOut(s, y - 0.02f, zs[i], 0.0f); p.y = y - 0.05f; WaveCurl(mb, p, new Vector3(s * 0.55f, 0f, 1f), sizes[i], 0.12f, 3); }
        }

        /// <summary>Hangs the main lantern under a point.</summary>
        static void IgHang(Dictionary<string, MB> mb, Vector3 from, float drop, float size, bool main)
        {
            Vector3 c = from + Vector3.down * (drop + 0.155f * size); Tube(mb["lacquer"], u => Vector3.Lerp(from, c + Vector3.up * 0.15f * size, u), u => 0.007f, 3, 6, 1f);
            if (main) { igLantern = c; igLanternSize = size; } else igMore.Add(new Vector4(c.x, c.y, c.z, size));
        }

        // ================================================================ the breaking wave
/// <summary>A wave that runs along the port side and rolls over the deck: from behind it is seen in profile, curling. k its height, z0 its stern end.</summary>
        static Func<float, float, Vector3> SideWave(Dictionary<string, MB> mb, float k, float z0, float z1, float roll, int claws, float clawLen)
        {
            var line = new[] { new Vector2(0.10f, 0.02f), new Vector2(-0.22f, 0.24f), new Vector2(-0.46f, 0.72f), new Vector2(-0.40f, 1.22f), new Vector2(-0.02f, 1.58f), new Vector2(0.50f, 1.54f), new Vector2(0.78f, 1.22f), new Vector2(0.66f, 0.96f), new Vector2(0.50f, 1.00f) };
            var pts = line.Select(q => new Vector3(q.x, q.y, 0f)).ToArray(); var bx = new float[41]; for (int i = 0; i <= 40; i++) bx[i] = HullOut(-1f, 0.24f, Mathf.Lerp(z0, z1, i / 40f), 0f).x;
            Vector3 F(float a, float b)
            {
                float env = Mathf.Lerp(0.74f, 1f, Smooth(0f, 0.30f, a)) * Mathf.Lerp(1f, 0.30f, Smooth(0.34f, 1f, a)) * (1f + 0.035f * Mathf.Sin(a * 17f)); float bb = b * Mathf.Lerp(roll, roll * 0.86f, a);
                Vector3 p = Spline(pts, bb) * (k * env); float ai = Mathf.Clamp01(a) * 40f; int i0 = Mathf.Min(39, (int)ai); return new Vector3(Mathf.Lerp(bx[i0], bx[i0 + 1], ai - i0) + p.x, 0.10f + p.y, Mathf.Lerp(z0, z1, a) + 0.20f * k * Mathf.Sin(b * 2.6f) * (1f - a) - 0.10f * k * b * a);
            }
            Vector3 Out(float a, float b) { Vector3 n = Vector3.Cross(F(Mathf.Min(1f, a + 0.006f), b) - F(Mathf.Max(0f, a - 0.006f), b), F(a, Mathf.Min(1f, b + 0.006f)) - F(a, Mathf.Max(0f, b - 0.006f))); return n.normalized; }
            Surf(mb["wave"], mb["wavein"], F, 64, 64, (a, b) => new Vector2(a * 0.95f, b * 0.98f + 0.01f), 0.05f);
            foreach (float a in new[] { 0f, 1f }) Tube(mb["white"], v => F(a, v), v => 0.032f, 60, 10, 1f);
            Tube(mb["white"], v => F(v, 1f), v => 0.038f, 60, 10, 1f);
            // foam: fingers off the lip, a second row on the shoulder behind it, and round the open end that faces the camera
            for (int i = 0; i < claws; i++)
            {
                float a = (i + 0.5f) / claws, s = (1f + 0.30f * Mathf.Sin(i * 2.4f)) * Mathf.Lerp(1f, 0.45f, a); Vector3 t = (F(a, 1f) - F(a, 0.97f)).normalized;
                Claw(mb, F(a, 0.995f), t, (Vector3.down + t * 0.3f).normalized, clawLen * s, 0.036f * Mathf.Lerp(1f, 0.6f, a));
                foreach (float b in new[] { 0.80f, 0.66f }) { float q = Mathf.Clamp01(a + (b > 0.7f ? 0.3f : 0f) / claws); Vector3 n = Out(q, b), f2 = (F(q, b + 0.01f) - F(q, b - 0.01f)).normalized; Claw(mb, F(q, b) + n * 0.01f, (n + f2 * 0.5f).normalized, f2, clawLen * s * 0.9f, 0.032f * Mathf.Lerp(1f, 0.6f, a)); }
            }
            for (int i = 0; i < 8; i++) { float b = Mathf.Lerp(0.42f, 0.90f, i / 7f); Vector3 n = Out(0.01f, b), f2 = (F(0f, b + 0.01f) - F(0f, b - 0.01f)).normalized; Claw(mb, F(0f, b), (n + Vector3.back * 0.5f).normalized, f2, clawLen * (0.75f + 0.25f * Mathf.Sin(i * 1.9f)), 0.032f); }
            Tube(mb["gold"], v => F(v, 0.30f + 0.012f * Mathf.Sin(v * 30f)) + Out(v, 0.30f) * 0.026f, v => 0.0125f, 90, 7, 1f);
            foreach (var d in new[] { new Vector4(0.95f, 0.75f, -0.9f, 0.034f), new Vector4(1.05f, 0.95f, -0.6f, 0.024f), new Vector4(0.80f, 1.55f, -0.75f, 0.028f) }) Sphere(mb["white"], new Vector3(d.x * 0.45f, d.y * k, d.z * 0.8f), d.w * k, 10, 8);
            return F;
        }

        // ================================================================ the breaking wave
        static void IgWave2(Dictionary<string, MB> mb)
        {
            BowCurl(mb, 0.86f, 0.72f);
            foreach (float s in new[] { -1f, 1f }) WaveCurl(mb, new Vector3(s * 0.20f, 0.47f, 0.80f), new Vector3(s * 0.5f, 0f, 1f), 0.52f, 0.115f, 4);
            SideWave(mb, 0.60f, -1.02f, 0.60f, 0.92f, 9, 0.12f);
            foreach (float z in new[] { 0.36f, -0.02f, -0.36f }) { float y = RimY(z); Vector3 p = HullOut(1f, y - 0.02f, z, 0f); p.y = y - 0.05f; WaveCurl(mb, p, new Vector3(0.55f, 0f, 1f), 0.30f + 0.06f * z, 0.12f, 3); }
        }

        static void IgWave3(Dictionary<string, MB> mb)
        {
            WaveCurl(mb, new Vector3(0f, 0.50f, 0.96f), Vector3.forward, 0.92f, 0.12f, 6);
            foreach (float s in new[] { -1f, 1f }) WaveCurl(mb, new Vector3(s * 0.20f, 0.47f, 0.80f), new Vector3(s * 0.5f, 0f, 1f), 0.60f, 0.115f, 5);
            WaveCurl(mb, new Vector3(0.35f, 0.42f, 0.56f), new Vector3(0.8f, 0f, 1f), 0.44f, 0.115f, 4);
            var F = SideWave(mb, 0.98f, -1.10f, 0.70f, 1f, 13, 0.18f);
            foreach (float z in new[] { 0.20f, -0.12f, -0.44f, -0.74f }) { float y = RimY(z); Vector3 p = HullOut(1f, y - 0.02f, z, 0f); p.y = y - 0.05f; WaveCurl(mb, p, new Vector3(0.6f, 0f, 1f), 0.36f + 0.05f * z, 0.12f, 3); }
            Vector3 k0 = new Vector3(0.10f, 0.12f, -0.86f), k3 = new Vector3(0.12f, 0.98f, -1.30f); Tube(mb["gold"], u => Bez(k0, new Vector3(0.10f, 0.80f, -0.80f), new Vector3(0.10f, 1.16f, -1.05f), k3, u), u => Mathf.Lerp(0.024f, 0.014f, u), 30, 10, 1f); IgHang(mb, k3, 0.03f, 0.95f, true);
        }

        // ================================================================ the koi
        /// <summary>A soft fin from the line a-b, its rays turning from d0 to d1; ripple and droop give it life.</summary>
        static Func<float, float, Vector3> Fin(Dictionary<string, MB> mb, Vector3 a, Vector3 b, Vector3 d0, Vector3 d1, Vector3 n, float l0, float lm, float l1, float ripple, float droop, int rays, float edge = 0.0105f)
        {
            n.Normalize(); d0.Normalize(); d1.Normalize();
            Vector3 F(float t, float s)
            {
                float len = t < 0.5f ? Mathf.Lerp(l0, lm, Smooth(0f, 0.5f, t)) : Mathf.Lerp(lm, l1, Smooth(0.5f, 1f, t)); len *= 1f + 0.018f * Mathf.Cos(t * rays * 2f * Mathf.PI) * s;
                return Vector3.Lerp(a, b, t) + Vector3.Slerp(d0, d1, t) * (len * s) + n * (ripple * Mathf.Sin(t * 11f + s * 2.2f) * s * s - droop * s * s);
            }
            Surf(mb["fin"], mb["fin"], F, 60, 20, (t, s) => new Vector2(t * rays / 14f, s * 0.97f), 0.014f);
            Tube(mb["gold"], v => v < 0.2f ? F(0f, v / 0.2f) : v > 0.8f ? F(1f, (1f - v) / 0.2f) : F((v - 0.2f) / 0.6f, 1f), v => edge, 130, 7, 1f);
            for (int i = 1; i < rays; i += 2) { float t = i / (float)rays; foreach (float o in new[] { 0.008f, -0.008f }) Tube(mb["white"], v => F(t, v * 0.93f) + n * o, v => Mathf.Lerp(0.010f, 0.004f, v), 14, 6, 1f); }
            return F;
        }

        static void SideFin(Dictionary<string, MB> mb, float z, float y, float size, float lift)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = HullOut(s, y, z, -0.02f), q = HullOut(s, y - 0.02f, z - 0.20f, -0.02f);
                Fin(mb, p, q, new Vector3(s, lift + 0.12f, 0.12f), new Vector3(s * 0.35f, lift * 0.4f, -1f), new Vector3(s * -0.25f, 1f, 0f), size, size * 1.02f, size * 0.62f, 0.03f, 0.10f * size, 7);
            }
        }

        static void VeilTail(Dictionary<string, MB> mb, Vector3 root, float size, float up, bool second)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Fin(mb, root + new Vector3(s * 0.02f, 0.03f, 0f), root + new Vector3(0f, -0.02f, -0.05f), new Vector3(s, up + 0.18f, -0.25f), new Vector3(s * 0.05f, up * 0.75f, -1f), new Vector3(0f, 1f, up), size, size * 0.94f, size * 0.50f, 0.045f, 0.10f * size, 11);
                if (second) Fin(mb, root + new Vector3(s * 0.02f, 0.10f, 0.05f), root + new Vector3(0f, 0.08f, 0.02f), new Vector3(s * 0.75f, up + 0.75f, -0.35f), new Vector3(s * 0.04f, up + 0.55f, -1f), new Vector3(0f, 1f, up + 0.5f), size * 0.66f, size * 0.70f, size * 0.42f, 0.035f, 0.05f, 9);
            }
        }

        static void HullScales(Dictionary<string, MB> mb, float z0, float z1)
        {
            foreach (float s in new[] { -1f, 1f })
                Surf(mb["scale"], mb["scale"], (a, b) => { float z = Mathf.Lerp(z0, z1, a), r = RimY(z) - 0.03f; return HullOut(s, Mathf.Lerp(0.13f, r, b), z, 0.012f); }, 70, 10, (a, b) => new Vector2(b * 0.42f + (s > 0 ? 0.5f : 0f), a * -1.35f), 0.006f);
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { z0, z1 }) Tube(mb["gold"], v => HullOut(s, Mathf.Lerp(0.12f, RimY(z) - 0.02f, v), z, 0.012f), v => 0.013f, 14, 7, 1f);
        }

        static void IgKoi2(Dictionary<string, MB> mb)
        {
            VeilTail(mb, new Vector3(0f, 0.50f, -1.08f), 0.84f, 0.42f, false);
            SideFin(mb, 0.42f, 0.40f, 0.58f, 0.32f);
            HullScales(mb, 0.98f, -1.02f);
            BowCurl(mb, 0.82f, 0.66f);
        }

        /// <summary>The bow's curl with the lantern under its roll.</summary>
        static void BowCurl(Dictionary<string, MB> mb, float size, float lantern) { IgHang(mb, WaveCurl(mb, new Vector3(0f, 0.50f, 0.96f), Vector3.forward, size, 0.115f, 6) + Vector3.down * 0.02f, 0.05f, lantern, true); }

        static void IgKoi3(Dictionary<string, MB> mb)
        {
            HullScales(mb, 0.86f, -1.04f);
            // the head: one smooth egg over the bow, drawn out to a soft snout
            Vector3 hc = new Vector3(0f, 0.47f, 0.80f);
            Vector3 H(float a, float b)
            {
                float th = b * Mathf.PI, ph = a * 2f * Mathf.PI, z = Mathf.Cos(th), r = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.82f), x = Mathf.Cos(ph) * r, y = Mathf.Sin(ph) * r;
                float sn = Smooth(0.1f, 1f, z); x *= 0.44f * (1f - 0.30f * sn); y *= 0.37f * (1f - 0.32f * sn); y -= 0.05f * sn; return hc + new Vector3(x, y, z * (z > 0f ? 0.74f : 0.62f));
            }
            Surf(mb["head"], mb["head"], H, 48, 40, (a, b) => new Vector2(Mathf.Abs(a * 2f - 0.5f) % 1f * 0.9f, b * 0.9f), 0.004f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 e = H(s > 0 ? 0.075f : 0.425f, 0.30f), n = new Vector3(s * 0.86f, 0.42f, 0.30f).normalized; Sphere(mb["white"], e + n * 0.002f, 0.066f, 16, 12); Sphere(mb["lacquer"], e + n * 0.028f, 0.046f, 16, 12); Sphere(mb["white"], e + n * 0.068f + Vector3.up * 0.016f, 0.010f, 8, 6);
                Vector3 ex = Vector3.Cross(n, Vector3.up).normalized, ey = Vector3.Cross(ex, n); Tube(mb["gold"], v => e + n * 0.026f + (ex * Mathf.Cos(v * 6.2832f) + ey * Mathf.Sin(v * 6.2832f)) * 0.062f, v => 0.012f, 28, 8, 1f);
                // the gill plate's gold line, and two whiskers
                Tube(mb["gold"], v => { float an = Mathf.Lerp(-0.13f, 0.17f, v); float a = s > 0 ? an : 0.5f - an; a = (a + 1f) % 1f; Vector3 p = H(a, 0.49f + 0.05f * Mathf.Sin(v * Mathf.PI)); return p + (p - hc).normalized * 0.006f; }, v => 0.0135f, 28, 7, 1f);
                Vector3 w = H(s > 0 ? 0.96f : 0.54f, 0.17f); Tube(mb["gold"], v => Bez(w, w + new Vector3(s * 0.16f, 0.02f, 0.14f), w + new Vector3(s * 0.34f, 0.10f, -0.02f), w + new Vector3(s * 0.38f, 0.02f, -0.20f), v), v => Mathf.Lerp(0.016f, 0.006f, v), 24, 8, 1f);
                Vector3 w2 = H(s > 0 ? 0.03f : 0.47f, 0.14f); Tube(mb["gold"], v => Bez(w2, w2 + new Vector3(s * 0.10f, 0.05f, 0.14f), w2 + new Vector3(s * 0.22f, 0.16f, 0.08f), w2 + new Vector3(s * 0.26f, 0.14f, -0.06f), v), v => Mathf.Lerp(0.013f, 0.005f, v), 20, 8, 1f);
            }
            Vector3 mo = H(0f, 0.0f) + new Vector3(0f, -0.005f, -0.012f); Tube(mb["blue"], v => mo + new Vector3(Mathf.Cos(v * 6.2832f) * 0.066f, Mathf.Sin(v * 6.2832f) * 0.030f, -0.004f), v => 0.015f, 30, 10, 1f); Sphere(mb["lacquer"], mo + Vector3.back * 0.022f, 0.052f, 14, 10, 0.5f);
            // the back: scales arch over the bow half and close again toward the tail, with a well for the deck between
            Func<float, float, Vector3> Shell(float z0, float z1, float h0, float h1) => (a, b) => { float z = Mathf.Lerp(z0, z1, b), r = RimY(z) - 0.015f, x = a * 2f - 1f, w = Mathf.Abs(HullOut(1f, r - 0.02f, z, 0.012f).x); return new Vector3(x * w, r + Mathf.Lerp(h0, h1, b) * Mathf.Pow(Mathf.Max(0f, 1f - x * x), 0.7f), z); };
            var fore = Shell(0.86f, 0.10f, 0.30f, 0.20f); var aft = Shell(-0.62f, -1.12f, 0.16f, 0.10f);
            Surf(mb["scale"], mb["scale"], fore, 32, 28, (a, b) => new Vector2(a * 0.8f, b * 0.52f), 0.012f); Surf(mb["scale"], mb["scale"], aft, 32, 20, (a, b) => new Vector2(a * 0.7f, b * 0.36f + 0.5f), 0.012f);
            Tube(mb["gold"], v => fore(v, 1f), v => 0.02f, 40, 9, 1f); Tube(mb["gold"], v => aft(v, 0f), v => 0.02f, 40, 9, 1f);
            // the back fin, tall like a sail, sweeping over the deck
            Fin(mb, new Vector3(0f, 0.80f, 0.62f), new Vector3(0f, 0.62f, 0.12f), new Vector3(0f, 1f, -0.35f), new Vector3(0f, 0.42f, -1f), new Vector3(1f, 0f, 0f), 0.62f, 0.98f, 0.62f, 0.05f, 0f, 9, 0.014f);
            SideFin(mb, 0.46f, 0.36f, 0.66f, 0.34f); SideFin(mb, -0.48f, 0.36f, 0.40f, 0.26f);
            VeilTail(mb, new Vector3(0f, 0.55f, -1.06f), 0.98f, 0.40f, true);
            // the lantern on a gold stalk in the well
            Vector3 k0 = new Vector3(0f, 0.12f, -0.62f), k3 = new Vector3(0f, 1.16f, -0.36f); Tube(mb["gold"], u => Bez(k0, new Vector3(0f, 0.9f, -0.80f), new Vector3(0f, 1.32f, -0.62f), k3, u), u => Mathf.Lerp(0.024f, 0.014f, u), 30, 10, 1f);
            IgHang(mb, k3, 0.03f, 0.95f, true);
        }

        // ================================================================ the fans
        /// <summary>An open folding fan at c: 'up' its middle, n its face, from angle a0 to a1, pleated.</summary>
        static void FoldFan(Dictionary<string, MB> mb, string face, Vector3 c, Vector3 up, Vector3 n, float a0, float a1, float r0, float r1, int pleats, float cup)
        {
            up.Normalize(); n = (n - Vector3.Dot(n, up) * up).normalized; Vector3 side = Vector3.Cross(up, n);
            Vector3 P(float a, float r) { float an = Mathf.Lerp(a0, a1, a) * Mathf.Deg2Rad; return c + (up * Mathf.Cos(an) + side * Mathf.Sin(an)) * r + n * (cup * r * r); }
            float half = 0.5f * Mathf.Abs(a1 - a0) * Mathf.Deg2Rad / pleats; MB m = mb[face];
            Vector3 Q(int i, float r) => P(i / (float)(pleats * 2), r) + n * ((i % 2 == 0 ? -1f : 1f) * r * half * 0.42f);
            for (int i = 0; i < pleats * 2; i++) for (int j = 0; j < 4; j++)
            {
                float ra = Mathf.Lerp(r0, r1, j / 4f), rb = Mathf.Lerp(r0, r1, (j + 1) / 4f); Vector3 A = Q(i, ra), B = Q(i + 1, ra), C2 = Q(i + 1, rb), D = Q(i, rb), nn = Vector3.Cross(B - A, D - A).normalized; if (Vector3.Dot(nn, n) < 0f) nn = -nn;
                nn = (nn + n * 0.6f).normalized; float ua = i / (pleats * 2f) * Mathf.Abs(a1 - a0) / 150f, ub = (i + 1) / (pleats * 2f) * Mathf.Abs(a1 - a0) / 150f, va = Mathf.Lerp(0.02f, 0.99f, j / 4f), vb = Mathf.Lerp(0.02f, 0.99f, (j + 1) / 4f);
                foreach (float s in new[] { 1f, -1f }) { int k = m.V(A + nn * s * 0.004f, nn * s, new Vector2(ua, va)); m.V(B + nn * s * 0.004f, nn * s, new Vector2(ub, va)); m.V(C2 + nn * s * 0.004f, nn * s, new Vector2(ub, vb)); m.V(D + nn * s * 0.004f, nn * s, new Vector2(ua, vb)); m.t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            }
            Tube(mb["gold"], v => { float x = v * pleats * 2f; int i = Mathf.Min((int)x, pleats * 2 - 1); return Vector3.Lerp(Q(i, r1), Q(i + 1, r1), x - i); }, v => 0.0135f, pleats * 8, 7, 1f);
            for (int i = 0; i <= pleats; i++) { bool end = i == 0 || i == pleats; float a = i / (float)pleats; Tube(mb[end ? "gold" : "lacquer"], v => P(a, Mathf.Lerp(0.02f, end ? r1 * 1.03f : Mathf.Lerp(r0, r1, 0.14f), v)), v => Mathf.Lerp(end ? 0.019f : 0.010f, end ? 0.014f : 0.007f, v), 6, 7, 1f); if (end) Sphere(mb["gold"], P(a, r1 * 1.04f), 0.028f, 10, 8); }
            Sphere(mb["gold"], c, 0.052f, 14, 10); Sphere(mb["blue"], c + n * 0.034f, 0.034f, 12, 8); Sphere(mb["blue"], c - n * 0.034f, 0.034f, 12, 8);
        }

        static void Post(Dictionary<string, MB> mb, Vector3 top, float r) { Tube(mb["lacquer"], v => new Vector3(top.x, Mathf.Lerp(0.08f, top.y, v), top.z), v => r, 6, 12, 1f); foreach (float q in new[] { 0.3f, 0.8f }) { float y = Mathf.Lerp(0.08f, top.y, q); Tube(mb["gold"], v => new Vector3(top.x, y + v * 0.03f, top.z), v => r * 1.25f, 2, 12, 1f); } }

        static void IgFan2(Dictionary<string, MB> mb)
        {
            Vector3 c = new Vector3(0f, 0.60f, 0.06f); Post(mb, c, 0.026f);
            FoldFan(mb, "fan", c, new Vector3(0f, 1f, 0.12f), Vector3.back, -74f, 74f, 0.20f, 0.88f, 15, 0.10f);
            FoldFan(mb, "fanpale", new Vector3(0f, 0.54f, -1.06f), new Vector3(0f, 1f, 0.10f), Vector3.back, -80f, 80f, 0.12f, 0.46f, 13, 0.10f);
            BowCurl(mb, 0.78f, 0.64f);
        }

        static void IgFan3(Dictionary<string, MB> mb)
        {
            foreach (float s in new[] { -1f, 1f }) WaveCurl(mb, new Vector3(s * 0.19f, 0.47f, 0.80f), new Vector3(s * 0.5f, 0f, 1f), 0.50f, 0.115f, 4);
            Vector3 tip = WaveCurl(mb, new Vector3(0f, 0.50f, 0.96f), Vector3.forward, 0.84f, 0.115f, 6);
            Vector3 c = new Vector3(0f, 0.66f, 0.02f); Post(mb, c, 0.03f);
            FoldFan(mb, "fan", c, new Vector3(0f, 1f, 0.10f), Vector3.back, -88f, 88f, 0.50f, 1.12f, 21, 0.09f);
            FoldFan(mb, "fanpale", c + new Vector3(0f, 0f, -0.07f), new Vector3(0f, 1f, 0.02f), Vector3.back, -76f, 76f, 0.16f, 0.64f, 15, 0.10f);
            foreach (float s in new[] { -1f, 1f })
            {
                float y = RimY(-0.42f); Vector3 p = HullOut(s, y - 0.03f, -0.42f, -0.02f); p.y = y;
                FoldFan(mb, "fan", p, new Vector3(s * 0.95f, 0.62f, -0.50f), new Vector3(s * -0.35f, 1f, -0.35f), -58f, 58f, 0.15f, 0.66f, 12, 0.05f);
                IgHang(mb, c + new Vector3(s * 1.14f, 0.03f, 0.10f), 0.03f, 0.55f, false);
            }
            FoldFan(mb, "fanpale", new Vector3(0f, 0.54f, -1.08f), new Vector3(0f, 1f, 0.12f), Vector3.back, -84f, 84f, 0.13f, 0.50f, 15, 0.08f);
            IgHang(mb, tip + Vector3.down * 0.02f, 0.05f, 0.70f, true);
        }
        // ================================================================ round two: silk, and gold-mended porcelain
        // Same boat, same outline: only its cloth and its glaze grow.
        //   indigo_silk2/3   the fan sail's silk comes loose at the back edge and streams behind the boat
        //   indigo_gold2/3   the hull is dipped in indigo glaze and mended with gold; then all of it, with a porcelain fan
        public static void BakeIndigo2()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) IndigoTwo(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        static Texture2D Tex3(string name, bool linear, bool normal)
        {
            string p = Gen + "Textures/" + name + ".png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p); var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.sRGBTexture == linear || ti.maxTextureSize != 4096 || ti.anisoLevel != 8) { ti.textureType = type; ti.sRGBTexture = !linear; ti.maxTextureSize = 4096; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static Material Glaze(string name, Material like)
        {
            var m = new Material(like); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", Tex3(name + "_albedo", false, false)); m.SetTexture("_MainTex", m.GetTexture("_BaseMap"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_MetallicGlossMap", Tex3(name + "_metal", true, false)); m.SetFloat("_Smoothness", 1f); m.SetFloat("_GlossMapScale", 1f);
            m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Tex3(name + "_normal", true, true)); m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", Tex3(name + "_glow", false, false)); m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            return Save3(m, name);
        }

        static Material Save3(Material m, string name)
        {
            string p = Gen + "Materials/" + name + ".mat"; var old = AssetDatabase.LoadAssetAtPath<Material>(p); if (old == null) { AssetDatabase.CreateAsset(m, p); return m; }
            old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; old.globalIlluminationFlags = m.globalIlluminationFlags; EditorUtility.SetDirty(old); return old;
        }

        static Material Coloured(string name, Material like, Color c, Color glow, float smooth, float metal)
        {
            var m = new Material(like); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; return Save3(m, name);
        }

        /// <summary>A length of silk: f(across, along). One layer; the shader draws both sides and makes it flow.</summary>
        static Mesh Cloth(string name, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tan = new List<Vector4>(); var u = new List<Vector2>(); var t = new List<int>(); const float e = 0.004f;
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nb; j++)
            {
                float a = i / (float)na, b = j / (float)nb; Vector3 da = f(Mathf.Min(1, a + e), b) - f(Mathf.Max(0, a - e), b), db = f(a, Mathf.Min(1, b + e)) - f(a, Mathf.Max(0, b - e));
                v.Add(f(a, b)); n.Add(Vector3.Cross(da, db).normalized); Vector3 d = db.normalized; tan.Add(new Vector4(d.x, d.y, d.z, 1f)); u.Add(uv(a, b));
            }
            for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++) { int k = i * (nb + 1) + j, l = k + nb + 1; t.AddRange(new[] { k, l, k + 1, k + 1, l, l + 1 }); }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetTangents(tan); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); m.bounds = new Bounds(m.bounds.center, m.bounds.size + Vector3.one * 0.3f); return m;
        }

        static void IndigoTwo(string name)
        {
            string id = "indigo_" + name; bool silk = name.StartsWith("silk"), three = name.EndsWith("3");
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform; var meshes = new List<Mesh>();
            MeshFilter MF(int i) => root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Part" && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var part = Enumerable.Range(0, 13).ToDictionary(i => i, i => i == 0 ? null : MF(i));
            Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f && new Vector2(p.z, p.y - 0.48f).magnitude > 0.95f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || Mathf.Abs(p.z) < 0.12f);
            bool FanEnd(Vector3 p) => Mathf.Abs(p.x) < 0.06f && p.y > 0.5f && new Vector2(p.z, p.y - 0.48f).magnitude <= 0.95f;
            bool Crook(Vector3 p) => p.z < -0.79f && !(Mathf.Abs(p.z + 0.85f) < 0.03f && p.y > 1.4f);
            void Morph(int i, Func<Vector3, bool> which, Func<Vector3, Vector3> to) { Mesh m = UnityEngine.Object.Instantiate(part[i].sharedMesh); m.name = id + " " + i; m.vertices = m.vertices.Select(p => which(p) ? to(p) : p).ToArray(); m.RecalculateBounds(); part[i].sharedMesh = m; meshes.Add(m); }
            void Drop(int i, Func<Vector3, bool> cut) { Mesh s = part[i].sharedMesh; var v = s.vertices; var t = s.triangles; var nt = new List<int>(); for (int k = 0; k < t.Length; k += 3) if (!cut((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f)) { nt.Add(t[k]); nt.Add(t[k + 1]); nt.Add(t[k + 2]); } Mesh m = UnityEngine.Object.Instantiate(s); m.name = id + " " + i; m.SetTriangles(nt, 0); m.Optimize(); part[i].sharedMesh = m; meshes.Add(m); }
            MeshRenderer Add(string n, Mesh m, Material mat, bool shadow) { var go = new GameObject(n); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; if (!meshes.Contains(m)) meshes.Add(m); return r; }

            // Form III: fan and bow curl a little grander, around their own feet
            float fk = three ? 1.2f : 1.08f, ck = three ? 1.28f : 1.12f; Vector3 fp = new Vector3(0f, 0.48f, 0f), cp = new Vector3(0f, 0.56f, 1.05f);
            Vector3 Grow(Vector3 p, Vector3 o, float k) => o + new Vector3(p.x - o.x, (p.y - o.y) * k, (p.z - o.z) * k);
            Morph(2, p => Curl(p) || Fan(p) || FanEnd(p), p => Curl(p) ? Grow(p, cp, ck) : Grow(p, fp, fk)); Morph(3, p => p.y > 0.56f, p => { Vector3 q = Grow(p, cp, ck); q.x *= Mathf.Lerp(1f, ck, Mathf.Clamp01((p.y - 0.56f) * 5f)); return q; }); Morph(4, p => true, p => { Vector3 q = Grow(p, cp, ck); q.x *= ck; return q; });
            Morph(5, p => !Crook(p) && p.y > 0.5f, p => Grow(p, fp, fk)); Morph(6, p => true, p => Grow(p, fp, fk)); part[7].GetComponent<MeshRenderer>().enabled = false; part[8].GetComponent<MeshRenderer>().enabled = false;

            if (silk)
            {
                Material S(string n, float alpha, float flow) { var m = new Material(Shader.Find("StarlitTides/Silk")); m.SetTexture("_BaseMap", Tex3(n, false, false)); m.SetFloat("_Alpha", alpha); m.SetFloat("_Glow", 0.42f); m.SetVector("_Flow", new Vector4(flow, 1.6f, 7f, 5f)); return Save3(m, n); }
                Material light = S("indigo3_silk", 0.84f, 0.045f), deep = S("indigo3_silkdeep", 0.88f, 0.05f);
                // sewn to the fan's back edge, from its top to its low corner, it opens behind the boat like a cape in two halves
                float R0 = 0.875f * fk;
                Func<float, float, Vector3> Cape(float s, float from, float to, float len, float wide, float high, float low, float ph) => (a, b) =>
                {
                    float th = Mathf.Lerp(from, to, a) * Mathf.Deg2Rad; Vector3 r = new Vector3(s * 0.006f, 0.48f + Mathf.Cos(th) * R0, -Mathf.Sin(th) * R0), rad = new Vector3(0f, Mathf.Cos(th), -Mathf.Sin(th));
                    float l = len * (0.80f + 0.20f * Mathf.Sin(a * Mathf.PI * 0.9f + 0.5f) + 0.10f * a * a); Vector3 end = new Vector3(s * Mathf.Lerp(0.30f, wide, Mathf.Pow(a, 0.85f)), Mathf.Lerp(high, low, Mathf.Pow(a, 0.7f)), -l);
                    Vector3 c1 = r + rad * 0.10f + new Vector3(s * 0.05f, 0.02f, -0.34f), c2 = Vector3.Lerp(r, end, 0.62f) + new Vector3(s * 0.08f, 0.13f, 0f); Vector3 p = Bez(r, c1, c2, end, b);
                    float fold = b * (0.35f + 0.65f * b); p += new Vector3(s * 0.35f, 1f, 0.1f) * (0.052f * fold * Mathf.Sin(a * 17f + b * 3.2f + ph)) + new Vector3(0f, 0.03f * fold * Mathf.Sin(a * 37f - b * 2f + ph), 0f); p.x += s * 0.045f * fold * Mathf.Sin(b * 6.5f + a * 2f + ph); return p;
                };
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 uv(float a, float b) => new Vector2(a * 0.95f + 0.02f + (s > 0 ? 0.31f : 0f), b);
                    if (!three) Add("FX Silk", Cloth(id + " silk " + s, Cape(s, 26f, 78f, 2.0f, 0.84f, 0.96f, 0.54f, s), 48, 44, uv), light, false);
                    else
                    {
                        Add("FX Silk", Cloth(id + " deep " + s, Cape(s, 6f, 79f, 2.35f, 1.38f, 0.98f, 0.50f, s * 1.3f), 72, 52, uv), deep, false);
                        Add("FX Silk", Cloth(id + " light " + s, Cape(s, -8f, 58f, 2.85f, 0.95f, 1.24f, 0.74f, s * 2.1f + 0.7f), 64, 56, uv), light, false);
                    }
                }
            }
            else
            {
                part[1].GetComponent<MeshRenderer>().sharedMaterial = Glaze(three ? "indigo3_night" : "indigo3_dip", Old(1)); part[6].GetComponent<MeshRenderer>().sharedMaterial = Glaze(three ? "indigo3_blade3" : "indigo3_blade2", Old(6));
                Material goldLine = Coloured("indigo3_goldline", Old(4), new Color(0.90f, 0.70f, 0.38f), new Color(0.42f, 0.29f, 0.12f), 0.6f, 0.4f), night = Glaze(three ? "indigo3_curl3" : "indigo3_curl2", Old(3)); night.SetTextureScale("_BaseMap", new Vector2(1f, 1f / 2.53f)); night.SetTextureScale("_MainTex", new Vector2(1f, 1f / 2.53f)); EditorUtility.SetDirty(night);
                part[4].GetComponent<MeshRenderer>().sharedMaterial = goldLine; part[3].GetComponent<MeshRenderer>().sharedMaterial = night;
                if (three)
                {   // the stern answers the bow with a curl of its own, and the lantern hangs inside it instead of on a pole
                    const float k = 0.70f; Vector3 Back(Vector3 p) { Vector3 q = p - new Vector3(0f, 0.56f, 1.05f); return new Vector3(p.x * k, 0.54f + q.y * k, -1.04f - q.z * k); }
                    foreach (int i in new[] { 3, 4 }) { Mesh m = UnityEngine.Object.Instantiate(part[i].sharedMesh); m.name = id + " stern " + i; m.vertices = m.vertices.Select(Back).ToArray(); m.normals = m.normals.Select(n => new Vector3(n.x, n.y, -n.z)).ToArray(); m.triangles = m.triangles.Reverse().ToArray(); m.RecalculateTangents(); m.RecalculateBounds(); Add("Part", m, i == 3 ? night : goldLine, true); }
                    Drop(5, Crook);
                    Vector3 lc = new Vector3(0f, 0.92f, -1.35f), at = new Vector3(0f, 0.76f, -0.74f); const float ls = 0.72f;
                    for (int i = 9; i < 13; i++) { part[i].transform.localScale = Vector3.one * ls; part[i].transform.localPosition = at - lc * ls; }
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.parent == tr && (t.name == "FX Light" || (t.name.StartsWith("FX ") && (t.localPosition - lc).magnitude < 0.45f))) t.localPosition += at - lc;
                }
            }
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))));
        }
        // ================================================================ round three: a finer hull, and short hanging silk
        //   indigo_prow2/3     the hull itself sweeps up at both ends; short silk hangs from the fan and the tips
        //   indigo_canopy2/3   a silk canopy on four thin posts, with short curtains
        //   indigo_noren2/3    split curtains on a bowed yard for a sail, one wave painted across them
        public static void BakeIndigo3()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) IndigoThree(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        static Vector3 Sweep(Vector3 p, float k)
        {
            float t = Mathf.Clamp01((Mathf.Abs(p.z) - 0.30f) / 0.86f), h = Mathf.Clamp01(p.y / 0.58f), s = Mathf.Sign(p.z), bow = p.z > 0f ? 1f : 0.8f;
            return new Vector3(p.x * (1f - 0.18f * k * t * t), p.y + k * bow * Mathf.Pow(t, 2.5f) * (0.22f + 0.78f * h), p.z + s * 0.42f * k * bow * t * t * (0.3f + 0.7f * h));
        }

        static void IndigoThree(string name)
        {
            string id = "indigo_" + name; bool three = name.EndsWith("3"), prow = name.StartsWith("prow"), canopy = name.StartsWith("canopy"), noren = name.StartsWith("noren");
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform; var meshes = new List<Mesh>();
            MeshFilter MF(int i) => root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Part" && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var part = Enumerable.Range(1, 12).ToDictionary(i => i, MF); Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            float K = prow ? (three ? 0.78f : 0.5f) : (three ? 0.52f : 0.36f);
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f && new Vector2(p.z, p.y - 0.48f).magnitude > 0.95f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || Mathf.Abs(p.z) < 0.12f || (Mathf.Abs(p.x) < 0.06f && p.y > 0.5f && new Vector2(p.z, p.y - 0.48f).magnitude <= 0.95f));
            bool Crook(Vector3 p) => p.z < -0.79f && !(Mathf.Abs(p.z + 0.85f) < 0.03f && p.y > 1.4f);
            void Shape(MeshFilter f, Func<Vector3, bool> cut, Func<Vector3, Vector3> to)
            {
                Mesh s = f.sharedMesh; var v = s.vertices; var n = s.normals; var t = s.triangles; var nt = new List<int>(); for (int k = 0; k < t.Length; k += 3) if (!cut((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f)) { nt.Add(t[k]); nt.Add(t[k + 1]); nt.Add(t[k + 2]); }
                if (nt.Count == 0) { UnityEngine.Object.DestroyImmediate(f.gameObject); return; }
                Mesh m = UnityEngine.Object.Instantiate(s); m.name = id + " " + s.name; m.SetTriangles(nt, 0); const float e = 0.002f;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 p = v[k], a = Vector3.Cross(n.Length > 0 ? n[k] : Vector3.up, Mathf.Abs(n.Length > 0 ? n[k].y : 0f) < 0.9f ? Vector3.up : Vector3.right).normalized; if (n.Length > 0) { Vector3 b = Vector3.Cross(n[k], a), da = to(p + a * e) - to(p - a * e), db = to(p + b * e) - to(p - b * e); Vector3 q = Vector3.Cross(da, db).normalized; n[k] = Vector3.Dot(q, n[k]) < 0f ? -q : q; }
                    v[k] = to(p);
                }
                m.vertices = v; if (n.Length > 0) m.normals = n; m.RecalculateBounds(); if (s.tangents.Length > 0) m.RecalculateTangents(); m.Optimize(); f.sharedMesh = m; meshes.Add(m);
            }
            float fk = three ? 1.12f : 1f; Vector3 G(Vector3 p) => new Vector3(p.x, 0.48f + (p.y - 0.48f) * fk, p.z * fk); Vector3 Sw(Vector3 p) => Sweep(p, K);
            Shape(part[1], p => false, Sw); Shape(part[2], p => Curl(p) || (!prow && Fan(p)), p => Fan(p) ? G(p) : Sw(p));
            Shape(part[3], p => true, p => p); Shape(part[4], p => true, p => p); Shape(part[7], p => true, p => p); Shape(part[8], p => true, p => p);
            Shape(part[5], p => Crook(p) || !prow, p => p.y > 0.5f ? G(p) : p); Shape(part[6], p => !prow, G);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "Sea Mask Shape") Shape(t.GetComponent<MeshFilter>(), p => false, Sw);

            var mats = new Dictionary<string, Material> { ["gold"] = Old(2), ["lacquer"] = Old(5), ["white"] = Old(3), ["blue"] = Old(4) }; var mb = mats.Keys.ToDictionary(k => k, k => new MB());
            Material Silk(string n, float alpha, float flow) { var m = new Material(Shader.Find("StarlitTides/Silk")); m.SetTexture("_BaseMap", Tex3(n, false, false)); m.SetFloat("_Alpha", alpha); m.SetFloat("_Glow", 0.38f); m.SetVector("_Flow", new Vector4(flow, 1.7f, 4f, 6f)); return Save3(m, n + "_short"); }
            Material sLight = Silk("indigo3_silk", 0.9f, 0.03f), sDeep = Silk("indigo3_silkdeep", 0.94f, 0.03f), sNoren = Silk("indigo4_noren", 0.96f, 0.022f), sPale = Silk("indigo4_norenpale", 0.94f, 0.022f);
            void Put(string n, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, Material mat) { Mesh m = Cloth(id + " " + n, f, na, nb, uv); meshes.Add(m); var go = new GameObject("FX Silk"); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
            // a short length of silk hung between two points: folds grow toward the hem, the wind leans it back
            Func<float, float, Vector3> Hung(Vector3 a0, Vector3 a1, float len, int folds, float depth, float lean, float sag, float point) => (a, b) =>
            {
                Vector3 al = (a1 - a0).normalized, nn = Vector3.Cross(al, Vector3.up).normalized; if (nn.sqrMagnitude < 0.5f) nn = Vector3.right; float l = len * (1f + point * (1f - Mathf.Abs(a * 2f - 1f)));
                return Vector3.Lerp(a0, a1, a) + Vector3.down * (sag * 4f * a * (1f - a) + l * b) + nn * (depth * (0.25f + 0.75f * b) * Mathf.Sin(a * folds * 2f * Mathf.PI + b * 0.8f)) + Vector3.back * (lean * b * b);
            };
            Vector2 Span(float a, float b, float u0, float u1) => new Vector2(Mathf.Lerp(u0, u1, a), b);

            // both tips run out into a thin gold-shod spur that rolls in on itself
            Vector3 bowTip = Sw(new Vector3(0f, 0.57f, 1.13f)), sternTip = Sw(new Vector3(0f, 0.55f, -1.13f));
            void Spur(Vector3 at, float s, float size)
            {
                Vector3 C(float u) { float an = Mathf.Lerp(-0.55f, 3.9f, u), r = size * Mathf.Lerp(0.62f, 0.13f, Mathf.Pow(u, 0.75f)); Vector3 c0 = new Vector3(0f, Mathf.Sin(-0.55f), Mathf.Cos(-0.55f)) * size * 0.62f; Vector3 q = new Vector3(0f, Mathf.Sin(an), Mathf.Cos(an)) * r - c0; return at + new Vector3(0f, q.y, q.z * s); }
                Tube(mb["white"], u => C(u * 0.72f), u => size * Mathf.Lerp(0.150f, 0.085f, u), 34, 12, 1f); Tube(mb["gold"], u => C(0.70f + u * 0.30f), u => size * Mathf.Lerp(0.092f, 0.045f, u), 18, 12, 1f); Sphere(mb["gold"], C(1f), size * 0.085f, 12, 10);
                foreach (float q in new[] { 0.05f, 0.40f }) Tube(mb["gold"], u => C(q + u * 0.03f), u => size * 0.17f * (q < 0.1f ? 1f : 0.86f), 3, 14, 1f);
            }
            Spur(bowTip, 1f, three ? 0.34f : 0.27f); Spur(sternTip, -1f, three ? 0.28f : 0.22f);

            // the lantern hangs from the stern spur, under a gold hook
            Vector3 lc = new Vector3(0f, 0.92f, -1.35f); float ls = 0.86f; Vector3 hook = sternTip + new Vector3(0f, (three ? 0.30f : 0.24f), -0.02f), hang = hook + new Vector3(0f, 0.16f, 0.34f);
            Tube(mb["lacquer"], u => Bez(sternTip + new Vector3(0f, -0.02f, 0.03f), sternTip + new Vector3(0f, 0.34f, 0.02f), hang + new Vector3(0f, 0.12f, -0.16f), hang, u), u => Mathf.Lerp(0.022f, 0.012f, u), 26, 9, 1f); Tube(mb["lacquer"], u => hang + Vector3.down * u * 0.05f, u => 0.006f, 2, 6, 1f);
            Vector3 at0 = hang + Vector3.down * (0.05f + 0.155f * ls);
            for (int i = 9; i < 13; i++) { part[i].transform.localScale = Vector3.one * ls; part[i].transform.localPosition = at0 - lc * ls; }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.parent == tr && (t.name == "FX Light" || (t.name.StartsWith("FX ") && t.name != "FX Silk" && (t.localPosition - lc).magnitude < 0.45f))) t.localPosition += at0 - lc;

            // a short pennant of silk under the bow spur, on every one of them
            void Pennant(Vector3 at, float len, float w, Material m) { foreach (float s in new[] { -1f, 1f }) Put("pennant " + s, (a, b) => at + new Vector3(s * (0.03f + 0.05f * b + (a - 0.5f) * w * 0.35f), -len * b * (1f - 0.22f * a), -(0.02f + (a * w) + 0.16f * b * b)) + new Vector3(s * 0.022f * b * Mathf.Sin(a * 13f), 0f, 0f), 18, 16, (a, b) => Span(a, b, 0.1f, 0.5f), m); }

            if (prow)
            {
                float R0 = 0.875f * fk;
                // the fan's back edge wears a short fall of silk, like a shawl
                Func<float, float, Vector3> Fall(float s, float t0, float t1, float len, float outw, float ph) => (a, b) =>
                {
                    float th = Mathf.Lerp(t0, t1, a) * Mathf.Deg2Rad; Vector3 r = new Vector3(s * 0.008f, 0.48f + Mathf.Cos(th) * R0, -Mathf.Sin(th) * R0); float l = len * (0.85f + 0.15f * Mathf.Sin(a * 3f + ph));
                    Vector3 p = Bez(r, r + new Vector3(s * outw * 0.45f, 0.05f, -0.10f), r + new Vector3(s * outw * 0.85f, -l * 0.35f, -0.17f), r + new Vector3(s * outw, -l, -0.22f), b); return p + new Vector3(s, 0f, 0f) * (0.032f * b * Mathf.Sin(a * 30f + ph + b));
                };
                foreach (float s in new[] { -1f, 1f })
                {
                    Put("fall " + s, Fall(s, three ? -30f : 6f, three ? 66f : 68f, three ? 0.46f : 0.38f, three ? 0.36f : 0.24f, s), 64, 22, (a, b) => Span(a, b, 0.02f, 0.98f), three ? sDeep : sLight);
                    if (three) Put("fall2 " + s, Fall(s, -42f, 60f, 0.32f, 0.27f, s + 2f), 60, 18, (a, b) => Span(a, b, 0.02f, 0.98f), sLight);
                }
            }
            if (canopy)
            {
                void Canopy(float zf, float zb, float w, float y, float rise, float val, Material top, Material skirt, bool curtains, float legs)
                {
                    float zc = (zf + zb) * 0.5f, hz = (zf - zb) * 0.5f; // the cloth dips between its corners and climbs to a ridge
                    Vector3 Roof(float a, float b) { float x = a * 2f - 1f, z = b * 2f - 1f, ed = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)), ridge = Mathf.Pow(1f - Mathf.Abs(x), 1.55f) * (1f - 0.22f * z * z), lift = 0.15f * x * x * z * z * z * z; return new Vector3(x * w * (1f - 0.05f * (1f - z * z)), y + rise * ridge + lift - 0.035f * (1f - x * x) * z * z * 0.6f, zc + z * hz * (1f - 0.05f * (1f - x * x))); }
                    Put("roof" + y, Roof, 48, 44, (a, b) => new Vector2(b * 0.9f, Mathf.Abs(a * 2f - 1f) * 0.42f), top);
                    for (int e = 0; e < 4; e++)
                    {
                        int q = e; Vector3 Edge(float a) => q == 0 ? Roof(a, 1f) : q == 1 ? Roof(1f - a, 0f) : q == 2 ? Roof(0f, a) : Roof(1f, 1f - a); Vector3 o = q == 0 ? Vector3.forward : q == 1 ? Vector3.back : q == 2 ? Vector3.left : Vector3.right;
                        Tube(mb["gold"], Edge, u => 0.0115f, 34, 7, 1f); int folds = q < 2 ? 7 : 10;
                        Put("skirt" + y + e, (a, b) => Edge(a) + Vector3.down * (val * b * (0.82f + 0.18f * Mathf.Abs(Mathf.Sin(a * folds * Mathf.PI)))) + o * (0.018f * b * Mathf.Sin(a * folds * 2f * Mathf.PI) + 0.02f * b), 56, 8, (a, b) => Span(a, 0.35f + b * 0.6f, 0f, 1f), skirt);
                    }
                    Tube(mb["gold"], u => Roof(0.5f, u) + Vector3.up * 0.006f, u => 0.016f, 30, 8, 1f); foreach (float b in new[] { 0f, 1f }) Sphere(mb["gold"], Roof(0.5f, b) + Vector3.up * 0.01f, 0.026f, 12, 10);
                    if (legs <= 0f) return;
                    foreach (float sx in new[] { 0f, 1f }) foreach (float sz in new[] { 0f, 1f })
                    {
                        Vector3 c = Roof(sx, sz), foot = new Vector3((sx * 2f - 1f) * legs, 0.14f, c.z * 0.72f); Tube(mb["lacquer"], u => Bez(foot, foot + new Vector3((sx * 2f - 1f) * 0.06f, 0.4f, 0f), c + new Vector3(0f, -0.25f, 0f), c, u), u => 0.0155f, 18, 9, 1f); Sphere(mb["gold"], c + Vector3.up * 0.008f, 0.024f, 12, 10);
                        if (curtains) { float dz = sz > 0.5f ? -1f : 1f; Put("curtain" + sx + sz, (a, b) => { float g = 1f - 0.62f * Mathf.Exp(-Mathf.Pow((b - 0.62f) / 0.2f, 2f)); return c + new Vector3((sx * 2f - 1f) * (0.012f + 0.02f * Mathf.Sin(a * 22f) * g), -0.02f - 0.50f * b, dz * (0.01f + a * 0.25f * g)); }, 26, 24, (a, b) => Span(a, b, 0f, 0.5f), sLight); Sphere(mb["gold"], c + new Vector3((sx * 2f - 1f) * 0.012f, -0.33f, dz * 0.05f), 0.034f, 12, 10, 0.6f); }
                    }
                }
                if (!three) Canopy(0.28f, -0.66f, 0.45f, 1.00f, 0.30f, 0.15f, sDeep, sLight, false, 0.27f);
                else { Canopy(0.46f, -0.76f, 0.54f, 1.00f, 0.24f, 0.17f, sDeep, sLight, true, 0.26f); Canopy(0.22f, -0.50f, 0.29f, 1.31f, 0.24f, 0.12f, sLight, sDeep, false, 0f); foreach (float z in new[] { 0.10f, -0.38f }) foreach (float x in new[] { -0.13f, 0.13f }) Tube(mb["lacquer"], u => new Vector3(x, Mathf.Lerp(1.08f, 1.42f, u), z), u => 0.012f, 3, 8, 1f); }
            }
            if (noren)
            {
                void Yard(float z, float y, float half, float bow, float len, int n, Material m, float lean)
                {
                    Vector3 Y(float u) { float x = u * 2f - 1f; return new Vector3(x * half, y + bow * x * x, z - 0.10f * x * x); }
                    Tube(mb["lacquer"], Y, u => 0.021f, 40, 10, 1f); foreach (float u in new[] { 0f, 1f }) { Sphere(mb["gold"], Y(u), 0.028f, 12, 10); Vector3 o = Y(u); Tube(mb["gold"], v => Y(Mathf.Lerp(u, 0.5f, 0.02f + v * 0.05f)), v => 0.0245f, 3, 10, 1f); }
                    for (int i = 0; i < n; i++)
                    {
                        float a0 = (i + 0.035f) / n, a1 = (i + 0.965f) / n; int q = i; float mid = (i + 0.5f) / n * 2f - 1f;
                        Put("panel" + y + i, (a, b) => { float u = Mathf.Lerp(a0, a1, a); Vector3 p = Y(u); float l = len * (1f + 0.16f * mid * mid); return p + Vector3.down * (0.02f + l * b) + new Vector3(mid * 0.05f * b, 0f, -(lean + 0.03f * Mathf.Sin(q * 2.1f)) * b * b * l - 0.055f * Mathf.Sin(a * Mathf.PI) * Mathf.Sin(b * 2.4f) - 0.012f * b * Mathf.Sin(a * 14f + q)); }, 18, 24, (a, b) => Span(a, b, a0, a1), m);
                        foreach (float e in new[] { 0.2f, 0.5f, 0.8f }) { Vector3 c = Y(Mathf.Lerp(a0, a1, e)); Tube(mb["gold"], v => c + new Vector3((v - 0.5f) * 0.03f, 0f, 0f), v => 0.0285f, 2, 10, 1f); }
                    }
                }
                void Mast(float z, float top) { Tube(mb["lacquer"], u => new Vector3(0f, Mathf.Lerp(0.05f, top, u), z), u => Mathf.Lerp(0.030f, 0.020f, u), 10, 12, 1f); Sphere(mb["gold"], new Vector3(0f, top + 0.015f, z), 0.032f, 14, 10); foreach (float y in new[] { 0.5f }) Tube(mb["gold"], u => new Vector3(0f, y + u * 0.03f, z), u => 0.036f, 2, 12, 1f); }
                if (!three) { Mast(0.16f, 1.42f); Yard(0.135f, 1.28f, 0.70f, 0.07f, 0.46f, 5, sNoren, 0.35f); }
                else { Mast(0.24f, 1.76f); Yard(0.215f, 1.20f, 0.84f, 0.09f, 0.44f, 7, sNoren, 0.35f); Yard(0.200f, 1.62f, 0.54f, 0.07f, 0.34f, 4, sPale, 0.35f); }
            }
            foreach (var kv in mb) { if (kv.Value.v.Count == 0) continue; var go = new GameObject("Part"); go.transform.SetParent(tr, false); Mesh m = kv.Value.Mesh(id + " " + kv.Key); meshes.Add(m); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key]; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; }
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))));
        }
        // ================================================================ round four: the same boat, every part kept; short silk painted like its own hull and fan
        //   indigo_rim2/3      short silk along the fan sail's gold edge
        //   indigo_dress2/3    short silk over the hull's gold rail at the stern
        //   indigo_set2/3      the stern silk first, then the fan silk with it
        public static void BakeIndigo4()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) IndigoFour(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        static void IndigoFour(string name)
        {
            string id = "indigo_" + name; bool three = name.EndsWith("3"), set = name.StartsWith("set"), rim = name.StartsWith("rim") || name == "set3", dress = name.StartsWith("dress") || set;
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform; var meshes = new List<Mesh>();
            MeshFilter MF(int i) => root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Part" && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var part = Enumerable.Range(1, 12).ToDictionary(i => i, MF); Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            foreach (int i in new[] { 3, 4, 5, 6, 7, 8 }) if (name == "rim2") { Bounds b = part[i].sharedMesh.bounds; Debug.Log("[WF] part " + i + " " + b.min.ToString("F2") + " " + b.max.ToString("F2")); }
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f && new Vector2(p.z, p.y - 0.48f).magnitude > 0.95f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || Mathf.Abs(p.z) < 0.12f || (Mathf.Abs(p.x) < 0.06f && p.y > 0.5f && new Vector2(p.z, p.y - 0.48f).magnitude <= 0.95f));
            bool Crook(Vector3 p) => p.z < -0.79f && !(Mathf.Abs(p.z + 0.85f) < 0.03f && p.y > 1.4f);
            // Form III: the part that carries the silk is the part that has grown most
            float fk = !three ? 1f : rim ? 1.18f : 1.06f, ck = !three ? 1f : 1.16f; Vector3 fp = new Vector3(0f, 0.48f, 0f), cp = new Vector3(0f, 0.56f, 1.05f);
            Vector3 GF(Vector3 p) => fp + new Vector3(p.x, (p.y - fp.y) * fk, p.z * fk); Vector3 GC(Vector3 p) { float x = Mathf.Lerp(1f, ck, Mathf.Clamp01((p.y - 0.56f) * 5f)); return cp + new Vector3(p.x * x, (p.y - cp.y) * ck, (p.z - cp.z) * ck); }
            void Morph(int i, Func<Vector3, Vector3> to) { Mesh m = UnityEngine.Object.Instantiate(part[i].sharedMesh); m.name = id + " " + i; m.vertices = m.vertices.Select(to).ToArray(); m.RecalculateBounds(); part[i].sharedMesh = m; meshes.Add(m); }
            if (three)
            {
                Morph(2, p => Curl(p) ? GC(p) : Fan(p) ? GF(p) : p); Morph(3, p => p.y > 0.56f ? GC(p) : p); Morph(4, GC); Morph(5, p => !Crook(p) && p.y > 0.5f ? GF(p) : p); Morph(6, GF);
                foreach (int i in new[] { 7, 8 }) Morph(i, p => p.z > 0.72f ? GC(p) : p.z < -0.6f ? p : GF(p));
            }

            Material Silk(string n) { var m = new Material(Shader.Find("StarlitTides/Silk")); m.SetTexture("_BaseMap", Tex3(n, false, false)); m.SetFloat("_Alpha", 0.98f); m.SetFloat("_Fade", 0.14f); m.SetFloat("_Glow", n.EndsWith("fan") ? 0.30f : 0.16f); m.SetFloat("_Sheen", 0.4f); m.SetVector("_Flow", new Vector4(0.022f, 1.7f, 4f, 8f)); return Save3(m, n); }
            Material white = Silk("indigo5_hull"), blue = Silk("indigo5_fan"); var gold = new MB();
            void Put(string n, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, Material mat) { Mesh m = Cloth(id + " " + n, f, na, nb, uv); meshes.Add(m); var go = new GameObject("FX Silk"); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
            // one length of silk, sewn along 'sew' and blown softly back: a few broad folds, never a frill
            void Drape(string n, float s, Func<float, Vector3> sew, Func<float, Vector3> lift, Func<float, Vector3> end, float fold, float ph, float len, float u0, Material m)
            {
                Put(n + s, (a, b) =>
                {
                    Vector3 r = sew(a), e = end(a), l = lift(a); Vector3 p = Bez(r, r + l, Vector3.Lerp(r, e, 0.60f) + l * 0.55f, e, b); float g = fold * b * (0.3f + 0.7f * b);
                    return p + new Vector3(s * 0.8f, 0.45f, 0f) * (g * Mathf.Sin(a * 15f + b * 2.2f + ph)) + new Vector3(s * 0.4f, 0.8f, 0f) * (g * 0.35f * Mathf.Sin(a * 31f - b * 1.5f + ph * 2f));
                }, 72, 34, (a, b) => new Vector2(u0 + (s > 0 ? 0.37f : 0f) + a * len / 2.6f, b), m);
            }
            if (rim)
            {
                float R0 = 0.880f * fk; Vector3 E(float th) => new Vector3(0f, 0.48f + Mathf.Cos(th * Mathf.Deg2Rad) * R0, -Mathf.Sin(th * Mathf.Deg2Rad) * R0);
                foreach (float s in new[] { -1f, 1f })
                {
                    float S = s; void Lay(string n, float t0, float t1, float back, float drop, float w0, float w1, Material m, float ph, float off) => Drape(n, S, a => E(Mathf.Lerp(t0, t1, a)) + new Vector3(S * (0.006f + off), 0f, 0f), a => E(Mathf.Lerp(t0, t1, a) ).normalized * 0.05f + new Vector3(S * (0.05f + off), 0.01f, -back * 0.30f), a => { Vector3 r = E(Mathf.Lerp(t0, t1, a)); return new Vector3(S * Mathf.Lerp(w0, w1, a), Mathf.Max(0.60f, r.y - drop * (1f - 0.35f * a)), r.z - back * (0.86f + 0.14f * Mathf.Sin(a * 3f))); }, 0.045f, ph, (t1 - t0) * Mathf.Deg2Rad * R0, 0f, m);
                    if (!three) Lay("silk", 8f, 76f, 0.50f, 0.24f, 0.17f, 0.36f, blue, s, 0f); else { Lay("silk", -12f, 77f, 0.60f, 0.30f, 0.24f, 0.50f, blue, s * 1.3f, 0f); if (!set) Lay("over", -30f, 50f, 0.42f, 0.16f, 0.22f, 0.34f, white, s * 2.1f, 0.012f); }
                }
            }
            if (dress)
            {
                igHull = part[1].gameObject.AddComponent<MeshCollider>(); igHull.sharedMesh = part[1].sharedMesh; Physics.SyncTransforms();
                var P = new List<Vector3>(); var N = new List<Vector3>(); // the starboard rail, from amidships round to the stern
                void At(Vector3 c, Vector3 d)
                {
                    float lo = 0.2f, hi = 0.75f; RaycastHit h = default; for (int k = 0; k < 18; k++) { float m = (lo + hi) * 0.5f; if (igHull.Raycast(new Ray(new Vector3(c.x, m, c.z) + d * 2f, -d), out RaycastHit q, 1.99f)) { lo = m; h = q; } else hi = m; }
                    Vector3 n = new Vector3(h.normal.x, 0f, h.normal.z).normalized; if (Vector3.Dot(n, d) < 0f) n = -n; P.Add(new Vector3(h.point.x, lo, h.point.z)); N.Add(n);
                }
                for (float z = three ? 0.10f : -0.38f; z > -0.56f; z -= 0.04f) At(new Vector3(0f, 0f, z), Vector3.right); for (int k = 0; k <= 17; k++) { float f = k * 5.2f * Mathf.Deg2Rad; At(new Vector3(0f, 0f, -0.58f), new Vector3(Mathf.Cos(f), 0f, -Mathf.Sin(f))); }
                var L = new List<float> { 0f }; for (int k = 1; k < P.Count; k++) L.Add(L[k - 1] + (P[k] - P[k - 1]).magnitude); float all = L.Last();
                (Vector3 p, Vector3 n) Rail(float a) { float x = a * all; int k = 1; while (k < P.Count - 1 && L[k] < x) k++; float q = Mathf.InverseLerp(L[k - 1], L[k], x); return (Vector3.Lerp(P[k - 1], P[k], q), Vector3.Lerp(N[k - 1], N[k], q).normalized); }
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 M(Vector3 v) => new Vector3(v.x * s, v.y, v.z);
                    void Lay(string n, float back, float low, float flare, float off, Material m, float ph, float a0) => Drape(n, s, a => { var q = Rail(Mathf.Lerp(a0, 0.985f, a)); return M(q.p + q.n * 0.012f + Vector3.up * (0.012f + off)); }, a => { var q = Rail(Mathf.Lerp(a0, 0.985f, a)); return M(q.n * (0.07f + off) + new Vector3(0.02f, 0.045f + off, -back * 0.18f)); }, a => { var q = Rail(Mathf.Lerp(a0, 0.985f, a)); return M(new Vector3(q.p.x * 0.92f + 0.05f + q.n.x * flare, Mathf.Lerp(low + 0.02f, low, a), q.p.z - back * (0.45f + 0.55f * a))); }, 0.035f, ph, all * (1f - a0), 0f, m);
                    Lay("silk", three ? 0.72f : 0.52f, 0.27f, three ? 0.20f : 0.14f, 0f, white, s * 0.8f, 0f); if (three && !set) Lay("over", 0.40f, 0.40f, 0.16f, 0.012f, blue, s * 1.9f, 0.30f);
                }
                UnityEngine.Object.DestroyImmediate(igHull);
            }
            if (gold.v.Count > 0) { var go = new GameObject("Part"); go.transform.SetParent(tr, false); Mesh m = gold.Mesh(id + " gold"); meshes.Add(m); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Old(2); r.lightProbeUsage = LightProbeUsage.Off; }
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))) + " tris " + meshes.Sum(m => m.triangles.Length / 3));
        }
        // ================================================================ round five: new silhouettes that only borrow from the base boat (blue and white porcelain, painted waves, gold, a curl, short silk)
        //   indigo_parasol3   the fan opened all the way into a parasol, short silk round its edge
        //   indigo_shell3     the bow curl grown into a nautilus, the lantern hanging in its mouth
        //   indigo_twin3      two slim hulls side by side, a wide fan across them
        //   indigo_claw3      one tall curved sail that ends in the base boat's curl
        public static void BakeIndigo5()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) IndigoFive(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        static void IndigoFive(string name)
        {
            string id = "indigo_" + name; bool parasol = name.StartsWith("parasol"), shell = name.StartsWith("shell"), twin = name.StartsWith("twin"), claw = name.StartsWith("claw");
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform; var meshes = new List<Mesh>();
            MeshFilter MF(int i) => root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Part" && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var part = Enumerable.Range(1, 12).ToDictionary(i => i, MF); Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f && new Vector2(p.z, p.y - 0.48f).magnitude > 0.95f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || Mathf.Abs(p.z) < 0.12f || (Mathf.Abs(p.x) < 0.06f && p.y > 0.5f && new Vector2(p.z, p.y - 0.48f).magnitude <= 0.95f));
            void Shape(MeshFilter f, Func<Vector3, bool> cut, Func<Vector3, Vector3> to)
            {
                Mesh s = f.sharedMesh; var v = s.vertices; var n = s.normals; var t = s.triangles; var nt = new List<int>(); for (int k = 0; k < t.Length; k += 3) if (!cut((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f)) { nt.Add(t[k]); nt.Add(t[k + 1]); nt.Add(t[k + 2]); }
                if (nt.Count == 0) { UnityEngine.Object.DestroyImmediate(f.gameObject); return; }
                Mesh m = UnityEngine.Object.Instantiate(s); m.name = id + " " + s.name; m.SetTriangles(nt, 0); const float e = 0.002f;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 p = v[k], a = Vector3.Cross(n.Length > 0 ? n[k] : Vector3.up, Mathf.Abs(n.Length > 0 ? n[k].y : 0f) < 0.9f ? Vector3.up : Vector3.right).normalized; if (n.Length > 0) { Vector3 b = Vector3.Cross(n[k], a), da = to(p + a * e) - to(p - a * e), db = to(p + b * e) - to(p - b * e); Vector3 q = Vector3.Cross(da, db).normalized; n[k] = Vector3.Dot(q, n[k]) < 0f ? -q : q; }
                    v[k] = to(p);
                }
                m.vertices = v; if (n.Length > 0) m.normals = n; m.RecalculateBounds(); if (s.tangents.Length > 0) m.RecalculateTangents(); m.Optimize(); f.sharedMesh = m; meshes.Add(m);
            }
            float K = parasol ? 0.50f : shell ? 0.45f : twin ? 0.70f : 0.62f, wide = twin ? 0.44f : claw ? 0.86f : 1f; const float apart = 0.60f;
            Vector3 Hull(Vector3 p, float x) { Vector3 q = shell && p.z > 0f ? p : Sweep(p, K); q.x = q.x * wide + x; return q; }
            var masks = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sea Mask Shape").Select(t => t.GetComponent<MeshFilter>()).ToList();
            foreach (float x in twin ? new[] { apart, -apart } : new[] { 0f })
            {
                float X = x; bool copy = twin && x > 0f; MeshFilter Of(MeshFilter f) { if (!copy) return f; var g = UnityEngine.Object.Instantiate(f.gameObject, f.transform.parent); g.name = f.name; return g.GetComponent<MeshFilter>(); }
                Shape(Of(part[1]), p => false, p => Hull(p, X)); Shape(Of(part[2]), p => Curl(p) || Fan(p), p => Hull(p, X)); foreach (var m in masks) Shape(Of(m), p => false, p => Hull(p, X));
            }
            for (int i = 3; i < 9; i++) Shape(part[i], p => true, p => p);

            Material Lit6(string n, float smooth, float glow) { var m = new Material(Old(1)); foreach (string k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP" }) m.DisableKeyword(k); m.SetTexture("_BumpMap", null); m.SetTexture("_MetallicGlossMap", null); var x = Tex3(n, false, false); m.SetTexture("_BaseMap", x); m.SetTexture("_MainTex", x); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", x); m.SetColor("_EmissionColor", Color.white * glow); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; return Save3(m, n); }
            var mats = new Dictionary<string, Material> { ["gold"] = Old(2), ["lacquer"] = Old(5), ["white"] = Old(3), ["blue"] = Old(4), ["parasol"] = Lit6("indigo6_parasol", 0.35f, 0.16f), ["shell"] = Lit6("indigo6_shell", 0.86f, 0.12f), ["sail"] = Lit6("indigo6_sail", 0.35f, 0.18f), ["fan"] = Old(6) }; var mb = mats.Keys.ToDictionary(k => k, k => new MB());
            Material white = AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo5_hull.mat"), blue = AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo5_fan.mat");
            void Put(string n, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, Material mat) { Mesh m = Cloth(id + " " + n, f, na, nb, uv); meshes.Add(m); var go = new GameObject("FX Silk"); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
            void Spur(Vector3 at, float s, float size)
            {
                Vector3 C(float u) { float an = Mathf.Lerp(-0.55f, 3.9f, u), r = size * Mathf.Lerp(0.62f, 0.13f, Mathf.Pow(u, 0.75f)); Vector3 c0 = new Vector3(0f, Mathf.Sin(-0.55f), Mathf.Cos(-0.55f)) * size * 0.62f; Vector3 q = new Vector3(0f, Mathf.Sin(an), Mathf.Cos(an)) * r - c0; return at + new Vector3(0f, q.y, q.z * s); }
                Tube(mb["white"], u => C(u * 0.72f), u => size * Mathf.Lerp(0.150f, 0.085f, u), 34, 12, 1f); Tube(mb["gold"], u => C(0.70f + u * 0.30f), u => size * Mathf.Lerp(0.092f, 0.045f, u), 18, 12, 1f); Sphere(mb["gold"], C(1f), size * 0.085f, 12, 10);
                foreach (float q in new[] { 0.05f, 0.40f }) Tube(mb["gold"], u => C(q + u * 0.03f), u => size * 0.17f * (q < 0.1f ? 1f : 0.86f), 3, 14, 1f);
            }
            Vector3 lc = new Vector3(0f, 0.92f, -1.35f), top = Vector3.zero; const float ls = 0.86f;   // 'top' is where the lantern's cord is tied
            Vector3 bowTip = Hull(new Vector3(0f, 0.57f, 1.13f), 0f), sternTip = Hull(new Vector3(0f, 0.55f, -1.13f), 0f);
            void SternHook() { top = sternTip + new Vector3(0f, 0.46f, 0.32f); Vector3 h = top; Tube(mb["lacquer"], u => Bez(sternTip + new Vector3(0f, -0.02f, 0.03f), sternTip + new Vector3(0f, 0.36f, 0.02f), h + new Vector3(0f, 0.13f, -0.16f), h, u), u => Mathf.Lerp(0.024f, 0.012f, u), 26, 9, 1f); }

            if (parasol)
            {
                Spur(bowTip, 1f, 0.40f); Spur(sternTip, -1f, 0.26f); SternHook();
                Vector3 ax = new Vector3(0f, 1f, -0.30f).normalized, fw = Vector3.Cross(Vector3.right, ax).normalized, apex = new Vector3(0f, 1.66f, 0.12f); const float R = 0.72f; const int ribs = 24;
                Vector3 P(float an, float r) => apex + (Vector3.right * Mathf.Sin(an) + fw * Mathf.Cos(an)) * (r * R) - ax * (0.30f * Mathf.Pow(r, 1.35f) + 0.020f * r * Mathf.Abs(Mathf.Sin(an * ribs * 0.5f)));
                Surf(mb["parasol"], mb["parasol"], (a, b) => P(a * 2f * Mathf.PI, 0.02f + 0.98f * b), ribs * 8, 14, (a, b) => new Vector2(a, b), 0.010f);
                Tube(mb["gold"], u => P(u * 2f * Mathf.PI, 1f), u => 0.0105f, ribs * 8, 7, 1f); for (int i = 0; i < ribs; i++) { float an = i * 2f * Mathf.PI / ribs; Tube(mb["lacquer"], u => P(an, 0.04f + 0.96f * u) - ax * 0.012f, u => 0.0065f, 12, 6, 1f); Vector3 hub = apex - ax * 0.36f, mid = P(an, 0.55f) - ax * 0.014f; if (i % 2 == 0) Tube(mb["lacquer"], u => Vector3.Lerp(hub, mid, u), u => 0.005f, 3, 5, 1f); }
                Tube(mb["lacquer"], u => Vector3.Lerp(new Vector3(0f, 0.06f, 0.56f), apex, u), u => 0.021f, 10, 12, 1f); Sphere(mb["gold"], apex + ax * 0.02f, 0.036f, 14, 10); Tube(mb["gold"], u => apex - ax * (0.33f + 0.06f * u), u => 0.034f, 2, 12, 1f);
                Put("edge", (a, b) => { float an = a * 2f * Mathf.PI; Vector3 r = P(an, 1f), o = (Vector3.right * Mathf.Sin(an) + fw * Mathf.Cos(an)); float l = 0.20f + 0.03f * Mathf.Sin(an * 4f); return r + o * (0.03f * b + 0.018f * b * Mathf.Sin(an * 9f + b)) + Vector3.down * (l * b) + Vector3.back * (0.09f * b * b); }, 220, 14, (a, b) => new Vector2(a * 2f, b), blue);
            }
            if (shell)
            {
                Spur(sternTip, -1f, 0.30f); Vector3 C = new Vector3(0f, 0.74f, 0.74f); float pe = 104f * Mathf.Deg2Rad; const float turns = 2.4f;
                Vector3 S(float ph, float ps, float grow = 1f) { float g = Mathf.Pow(3f, -(pe - ph) / (2f * Mathf.PI)); return C + new Vector3(0f, Mathf.Sin(ph), Mathf.Cos(ph)) * (g * (0.43f + 0.37f * grow * Mathf.Cos(ps))) + Vector3.right * (g * 0.45f * grow * Mathf.Sin(ps)); }
                Surf(mb["blue"], mb["shell"], (a, b) => S(pe - (1f - a) * turns * 2f * Mathf.PI, b * 2f * Mathf.PI), 220, 40, (a, b) => new Vector2(a, b), 0.016f);
                Tube(mb["gold"], u => S(pe, u * 2f * Mathf.PI), u => 0.021f, 60, 9, 1f);
                Put("lip", (a, b) => { float ps = Mathf.Lerp(-1.75f, 1.75f, a); Vector3 r = S(pe, ps); float l = 0.30f - 0.05f * Mathf.Cos(ps * 2f); return r + new Vector3(0.05f * Mathf.Sin(ps) * b + 0.016f * b * Mathf.Sin(a * 26f), -l * b, -(0.10f + 0.12f * b) * Mathf.Sqrt(b) - 0.022f * b * Mathf.Sin(a * 21f)); }, 90, 18, (a, b) => new Vector2(a * 0.65f, b), blue);
                Vector3 l0 = S(pe, 0f); top = l0 + new Vector3(0f, -0.04f, -0.36f); Vector3 l1 = top; Tube(mb["gold"], u => Bez(l0, l0 + new Vector3(0f, 0.10f, -0.12f), l1 + new Vector3(0f, 0.12f, 0.06f), l1, u), u => Mathf.Lerp(0.018f, 0.011f, u), 20, 9, 1f);
            }
            if (twin)
            {
                foreach (float x in new[] { apart, -apart }) { Spur(bowTip + Vector3.right * x, 1f, 0.32f); Spur(sternTip + Vector3.right * x, -1f, 0.22f); }
                foreach (float z in new[] { 0.42f, -0.02f, -0.50f }) { Tube(mb["lacquer"], u => new Vector3(Mathf.Lerp(-apart, apart, u), 0.40f + 0.06f * Mathf.Sin(u * Mathf.PI), z), u => 0.024f, 24, 9, 1f); foreach (float x in new[] { -apart, apart }) Sphere(mb["gold"], new Vector3(x, 0.41f, z), 0.034f, 12, 9); }
                Surf(mb["white"], mb["white"], (a, b) => new Vector3(Mathf.Lerp(-0.43f, 0.43f, a), 0.475f + 0.075f * Mathf.Sin(a * Mathf.PI), Mathf.Lerp(-0.54f, 0.46f, b)), 24, 24, (a, b) => new Vector2(a, b), 0.02f);
                Tube(mb["lacquer"], u => new Vector3(0f, Mathf.Lerp(0.50f, 0.64f, u), 0.18f), u => 0.03f, 3, 12, 1f);
                FoldFan(mb, "fan", new Vector3(0f, 0.64f, 0.18f), new Vector3(0f, 1f, 0.10f), new Vector3(0f, 0.1f, -1f), -80f, 80f, 0.16f, 0.92f, 22, 0.10f);
                Tube(mb["lacquer"], u => Bez(new Vector3(-apart, 0.42f, -0.72f), new Vector3(-apart * 0.95f, 1.36f, -0.80f), new Vector3(apart * 0.95f, 1.36f, -0.80f), new Vector3(apart, 0.42f, -0.72f), u), u => 0.022f, 44, 10, 1f); top = new Vector3(0f, 1.115f, -0.78f);
                Put("hem", (a, b) => new Vector3(Mathf.Lerp(-0.44f, 0.44f, a) + 0.012f * b * Mathf.Sin(a * 17f), 0.475f + 0.075f * Mathf.Sin(a * Mathf.PI) - 0.22f * b, -0.55f - 0.10f * Mathf.Sqrt(b) - 0.12f * b * b - 0.022f * b * Mathf.Sin(a * 22f)), 60, 14, (a, b) => new Vector2(a * 0.45f, b), white);
            }
            if (claw)
            {
                Spur(bowTip, 1f, 0.26f); Spur(sternTip, -1f, 0.26f); SternHook(); Quaternion yaw = Quaternion.Euler(0f, 30f, 0f); Vector3 piv = new Vector3(0f, 0f, 0.42f); Vector3 Y(Vector3 p) => piv + yaw * (p - piv);
                Vector3 tack = new Vector3(0f, 0.62f, 0.86f); Vector3 Up(float u) => Y(Bez(tack, new Vector3(0f, 1.30f, 1.02f), new Vector3(0f, 1.92f, 0.62f), new Vector3(0f, 2.02f, -0.12f), u)); Vector3 Low(float u) => Y(Bez(tack, new Vector3(0f, 0.60f, 0.45f), new Vector3(0f, 0.72f, -0.05f), new Vector3(0f, 1.06f, -0.52f), u));
                Vector3 side = yaw * Vector3.right; Vector3 F(float a, float b) { float u = b * (1f - 0.24f * Mathf.Sin(a * Mathf.PI)); return Vector3.Lerp(Up(u), Low(u), a) + side * (0.24f * Mathf.Sin(a * Mathf.PI) * Mathf.Sin(b * 2.2f)); }
                Surf(mb["sail"], mb["sail"], F, 44, 44, (a, b) => new Vector2(a, b), 0.010f);
                Tube(mb["white"], u => Up(u), u => 0.036f - 0.008f * u, 40, 12, 1f); Tube(mb["lacquer"], u => Low(u), u => 0.020f - 0.006f * u, 30, 9, 1f); Tube(mb["gold"], u => F(u, 1f), u => 0.0095f, 40, 7, 1f); Sphere(mb["gold"], Low(1f), 0.026f, 12, 9); Sphere(mb["gold"], Y(tack), 0.05f, 14, 10);
                // the upper spar rolls in on itself at the tip, as the base boat's bow does
                Vector3 e0 = Up(1f), dir = (Up(1f) - Up(0.98f)).normalized, nor = Vector3.Cross(dir, side).normalized; if (nor.y > 0f) nor = -nor; const float cs = 0.17f; Vector3 Coil(float u) { float an = u * 5.4f, r = cs * Mathf.Lerp(1f, 0.20f, u); return e0 + nor * cs + (-nor * Mathf.Cos(an) + dir * Mathf.Sin(an)) * r; }
                Tube(mb["white"], u => Coil(u), u => Mathf.Lerp(0.028f, 0.014f, u), 44, 12, 1f); Sphere(mb["gold"], Coil(1f), 0.026f, 12, 9);
                Tube(mb["lacquer"], u => Vector3.Lerp(new Vector3(0f, 0.06f, 0.30f), Up(0.66f), u), u => 0.022f, 10, 11, 1f);
                Put("leech", (a, b) => { float q = 0.05f + 0.90f * a; Vector3 r = F(q, 1f); return r + yaw * new Vector3(0.03f * b * Mathf.Sin(a * 14f + b * 2f), -0.10f * b - 0.04f * b * b, -0.30f * b * (0.85f + 0.15f * Mathf.Sin(a * 5f))); }, 70, 18, (a, b) => new Vector2(a * 0.5f, b), white);
            }
            Tube(mb["lacquer"], u => top + Vector3.down * u * 0.05f, u => 0.006f, 2, 6, 1f); Vector3 at0 = top + Vector3.down * (0.05f + 0.155f * ls);
            for (int i = 9; i < 13; i++) { part[i].transform.localScale = Vector3.one * ls; part[i].transform.localPosition = at0 - lc * ls; }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.parent == tr && (t.name == "FX Light" || (t.name.StartsWith("FX ") && t.name != "FX Silk" && (t.localPosition - lc).magnitude < 0.45f))) t.localPosition += at0 - lc;
            foreach (var kv in mb) { if (kv.Value.v.Count == 0) continue; var go = new GameObject("Part"); go.transform.SetParent(tr, false); Mesh m = kv.Value.Mesh(id + " " + kv.Key); meshes.Add(m); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key]; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; }
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))) + " tris " + meshes.Sum(m => m.triangles.Length / 3));
        }
        // ================================================================ the picked shape: two slim hulls and one wide fan
        //   indigo_3             Form III
        //   indigo_2             Form II: one hull with a small one beside it, silk slung between them
        //   indigo_duosmall2     Form II, the idea not picked: two short hulls with silk slung between them
        //   indigo_ridden_wave   the wave of Wave Ride
        public static void BakeIndigo6()
        {
            try { foreach (string n in Environment.GetEnvironmentVariable("IG").Split(',')) if (n == "ridden_wave") RiddenWave(); else IndigoDuo(n); AssetDatabase.SaveAssets(); Debug.Log("[WF] indigo done"); }
            catch (Exception e) { Debug.LogError("[WF] indigo failed: " + e); }
        }

        /// <summary>The porcelain hull with half the columns and rows: it is four sheets of 221 by 32 points.</summary>
        static Mesh ThinHull(Mesh s)
        {
            const int C = 221, R = 32; int[] t = s.triangles; int blocks = s.vertexCount / (C * R); var has = new HashSet<int>(); var flip = new bool[blocks]; var seen = new bool[blocks]; Vector3[] v = s.vertices, n = s.normals; Vector2[] uv = s.uv;
            for (int k = 0; k < t.Length; k += 3) { int m = Mathf.Min(t[k], Mathf.Min(t[k + 1], t[k + 2])), b = m / (C * R); has.Add(m / C); if (!seen[b]) { seen[b] = true; int i0 = t[k], i1 = t[k + 1]; flip[b] = !(i0 == m && i1 == m + C); } }
            var rows = Enumerable.Range(0, R).Where(r => r % 2 == 0 || r == R - 1).ToArray(); int nc = (C - 1) / 2 + 1; var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
            for (int b = 0; b < blocks; b++)
            {
                int s0 = V.Count; foreach (int r in rows) for (int c = 0; c < C; c += 2) { int q = b * C * R + r * C + c; V.Add(v[q]); N.Add(n[q]); U.Add(uv[q]); }
                for (int r = 0; r < rows.Length - 1; r++) { if (!has.Contains(b * R + rows[r]) && !has.Contains(b * R + rows[r + 1] - 1)) continue; for (int c = 0; c < nc - 1; c++) { int a = s0 + r * nc + c, d = a + nc; T.AddRange(flip[b] ? new[] { a, a + 1, d, a + 1, d + 1, d } : new[] { a, d, a + 1, a + 1, d, d + 1 }); } }
            }
            var o = new Mesh { name = s.name, indexFormat = IndexFormat.UInt32 }; o.SetVertices(V); o.SetNormals(N); o.SetUVs(0, U); o.SetTriangles(T, 0); o.RecalculateTangents(); return o;
        }

        static void IndigoDuo(string name)
        {
            string id = "indigo_" + name; bool three = name == "3", outr = name == "2";
            var root = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BoatSkins/indigo")); root.name = id; var tr = root.transform; var meshes = new List<Mesh>();
            MeshFilter MF(int i) => root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Part" && r.sharedMaterial != null && r.sharedMaterial.name == "indigo_" + i).GetComponent<MeshFilter>();
            var part = Enumerable.Range(1, 12).ToDictionary(i => i, MF); Material Old(int i) => AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_" + i + ".mat");
            bool Curl(Vector3 p) => p.z > 0.72f && p.y > 0.625f && Mathf.Abs(p.x) < 0.2f && new Vector2(p.z, p.y - 0.48f).magnitude > 0.95f;
            bool Fan(Vector3 p) => Mathf.Abs(p.x) < 0.1f && !Curl(p) && (p.y > 0.63f || Mathf.Abs(p.z) < 0.12f || (Mathf.Abs(p.x) < 0.06f && p.y > 0.5f && new Vector2(p.z, p.y - 0.48f).magnitude <= 0.95f));
            void Shape(MeshFilter f, Func<Vector3, bool> cut, Func<Vector3, Vector3> to)
            {
                Mesh s = f.sharedMesh; var v = s.vertices; var n = s.normals; var t = s.triangles; var nt = new List<int>(); for (int k = 0; k < t.Length; k += 3) if (!cut((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f)) { nt.Add(t[k]); nt.Add(t[k + 1]); nt.Add(t[k + 2]); }
                if (nt.Count == 0) { UnityEngine.Object.DestroyImmediate(f.gameObject); return; }
                Mesh m = UnityEngine.Object.Instantiate(s); m.name = id + " " + s.name; m.SetTriangles(nt, 0); const float e = 0.002f;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 p = v[k], a = Vector3.Cross(n.Length > 0 ? n[k] : Vector3.up, Mathf.Abs(n.Length > 0 ? n[k].y : 0f) < 0.9f ? Vector3.up : Vector3.right).normalized; if (n.Length > 0) { Vector3 b = Vector3.Cross(n[k], a), da = to(p + a * e) - to(p - a * e), db = to(p + b * e) - to(p - b * e); Vector3 q = Vector3.Cross(da * 400f, db * 400f).normalized; n[k] = Vector3.Dot(q, n[k]) < 0f ? -q : q; }
                    v[k] = to(p);
                }
                m.vertices = v; if (n.Length > 0) m.normals = n; m.RecalculateBounds(); if (s.tangents.Length > 0) m.RecalculateTangents(); m.Optimize(); f.sharedMesh = m; meshes.Add(m);
            }
            // each hull: where it stands, how wide, how long, how far its tips rise
            var hulls = three ? new[] { (x: 0.60f, w: 0.44f, l: 1f, k: 0.70f), (x: -0.60f, w: 0.44f, l: 1f, k: 0.70f) } : outr ? new[] { (x: -0.20f, w: 0.84f, l: 1f, k: 0.50f), (x: 0.68f, w: 0.30f, l: 0.60f, k: 0.62f) } : new[] { (x: 0.45f, w: 0.42f, l: 0.88f, k: 0.48f), (x: -0.45f, w: 0.42f, l: 0.88f, k: 0.48f) };
            Vector3 At(Vector3 p, int h) { var q = hulls[h]; Vector3 r = Sweep(p, q.k); if (r.y < 0.17f) r.y = 0.17f + (r.y - 0.17f) * 1.6f;   /* deeper under water, so a wide boat still sits in a storm sea */ return new Vector3(r.x * q.w + q.x, q.l < 0.8f ? 0.21f + (r.y - 0.17f) * 0.66f : r.y, r.z * q.l); }
            var masks = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sea Mask Shape").Select(t => t.GetComponent<MeshFilter>()).ToList(); part[1].sharedMesh = ThinHull(part[1].sharedMesh);
            for (int h = hulls.Length - 1; h >= 0; h--)
            {
                int H = h; MeshFilter Of(MeshFilter f) { if (H == 0) return f; var g = UnityEngine.Object.Instantiate(f.gameObject, f.transform.parent); g.name = f.name; return g.GetComponent<MeshFilter>(); }
                Shape(Of(part[1]), p => false, p => At(p, H)); Shape(Of(part[2]), p => Curl(p) || Fan(p), p => At(p, H)); foreach (var m in masks) Shape(Of(m), p => false, p => At(p, H) + Vector3.up * (hulls[H].l < 0.8f ? 0.03f : 0.045f));   // (the lid just under the rim: the lower it is, the higher the boat must ride)
            }
            for (int i = 3; i < 9; i++) Shape(part[i], p => true, p => p);
            {   // the game reads one sea mask: both hulls' lids in one mesh
                var lids = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sea Mask Shape").Select(t => t.GetComponent<MeshFilter>()).ToList(); var one = new Mesh { name = id + " Sea Mask" };
                one.CombineMeshes(lids.Select(l => new CombineInstance { mesh = l.sharedMesh, transform = tr.worldToLocalMatrix * l.transform.localToWorldMatrix }).ToArray(), true, true); one.RecalculateBounds();
                foreach (var l in lids) meshes.Remove(l.sharedMesh); lids[0].transform.localPosition = Vector3.zero; lids[0].transform.localRotation = Quaternion.identity; lids[0].transform.localScale = Vector3.one; lids[0].sharedMesh = one; meshes.Add(one); foreach (var l in lids.Skip(1)) UnityEngine.Object.DestroyImmediate(l.gameObject);
            }
            Material Lit6(string n, float smooth, float glow) { var m = new Material(Old(1)); foreach (string k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP" }) m.DisableKeyword(k); m.SetTexture("_BumpMap", null); m.SetTexture("_MetallicGlossMap", null); var x = Tex3(n, false, false); m.SetTexture("_BaseMap", x); m.SetTexture("_MainTex", x); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", x); m.SetColor("_EmissionColor", Color.white * glow); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; return Save3(m, n); }
            var mats = new Dictionary<string, Material> { ["gold"] = Old(2), ["lacquer"] = Old(5), ["white"] = Old(3), ["blue"] = Old(4), ["fan"] = Lit6("indigo6_fan", 0.35f, 0.16f), ["deck"] = Lit6("indigo6_deck", 0.72f, 0.12f) }; var mb = mats.Keys.ToDictionary(k => k, k => new MB());
            Material white = AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo5_hull.mat"), blue = AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo5_fan.mat");
            void Put(string n, Func<float, float, Vector3> f, int na, int nb, Func<float, float, Vector2> uv, Material mat) { Mesh m = Cloth(id + " " + n, f, na, nb, uv); meshes.Add(m); var go = new GameObject("FX Silk"); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; }
            void Spur(Vector3 at, float s, float size)
            {
                Vector3 C(float u) { float an = Mathf.Lerp(-0.55f, 3.9f, u), r = size * Mathf.Lerp(0.62f, 0.13f, Mathf.Pow(u, 0.75f)); Vector3 c0 = new Vector3(0f, Mathf.Sin(-0.55f), Mathf.Cos(-0.55f)) * size * 0.62f; Vector3 q = new Vector3(0f, Mathf.Sin(an), Mathf.Cos(an)) * r - c0; return at + new Vector3(0f, q.y, q.z * s); }
                Tube(mb["white"], u => C(u * 0.72f), u => size * Mathf.Lerp(0.150f, 0.085f, u), 34, 12, 1f); Tube(mb["gold"], u => C(0.70f + u * 0.30f), u => size * Mathf.Lerp(0.092f, 0.045f, u), 18, 12, 1f); Sphere(mb["gold"], C(1f), size * 0.085f, 12, 10);
                foreach (float q in new[] { 0.05f, 0.40f }) Tube(mb["gold"], u => C(q + u * 0.03f), u => size * 0.17f * (q < 0.1f ? 1f : 0.86f), 3, 14, 1f);
            }
            Vector3 lc = new Vector3(0f, 0.92f, -1.35f), top; const float ls = 0.86f; Vector3 bow(int h) => At(new Vector3(0f, 0.57f, 1.13f), h); Vector3 stern(int h) => At(new Vector3(0f, 0.55f, -1.13f), h);
            for (int h = 0; h < 2; h++) { float z = three ? 1f : outr ? (h == 0 ? 0.92f : 0.56f) : 0.82f; Spur(bow(h), 1f, 0.32f * z); Spur(stern(h), -1f, 0.22f * z); }
            void Beam(Vector3 a, Vector3 b, float rise) { Tube(mb["lacquer"], u => Vector3.Lerp(a, b, u) + Vector3.up * (rise * Mathf.Sin(u * Mathf.PI)), u => 0.023f, 24, 9, 1f); foreach (Vector3 e in new[] { a, b }) Sphere(mb["gold"], e, 0.034f, 12, 9); }
            void Arch(float x, float y, float z, float hi) { Tube(mb["lacquer"], u => Bez(new Vector3(-x, y, z), new Vector3(-x * 0.95f, hi, z - 0.08f), new Vector3(x * 0.95f, hi, z - 0.08f), new Vector3(x, y, z), u), u => 0.022f, 44, 10, 1f); foreach (float s in new[] { -x, x }) Tube(mb["gold"], u => new Vector3(s, y + 0.05f + 0.03f * u, z), u => 0.029f, 2, 12, 1f); }
            void FanSail(Vector3 c, float r, float half, int pleats, float foot) { Tube(mb["lacquer"], u => new Vector3(c.x, Mathf.Lerp(foot, c.y, u), c.z), u => 0.028f, 4, 12, 1f); FoldFan(mb, "fan", c, new Vector3(0f, 1f, 0.10f), new Vector3(0f, 0.1f, -1f), -half, half, r * 0.17f, r, pleats, 0.10f); }
            // silk slung between two beams, sagging, its end hanging short behind the last one
            void Sling(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, float rise, float sag, float hem)
            {
                float L = (b0 - a0).magnitude, cut = L / (L + hem); Vector3 Edge(Vector3 p, Vector3 q, float a) => Vector3.Lerp(p, q, a) + Vector3.up * (rise * Mathf.Sin(a * Mathf.PI) + 0.026f);
                Put("sling", (a, b) => { float g = Mathf.Lerp(0.10f, 0.90f, a); if (b < cut) { float q = b / cut; return Vector3.Lerp(Edge(a0, a1, g), Edge(b0, b1, g), q) + Vector3.down * (sag * Mathf.Sin(q * Mathf.PI) * (0.5f + 0.5f * Mathf.Sin(a * Mathf.PI))); } float d = (b - cut) / (1f - cut); return Edge(b0, b1, g) + new Vector3(0.010f * d * Mathf.Sin(a * 17f), -hem * d, -0.06f * Mathf.Sqrt(d) - 0.08f * d * d - 0.018f * d * Mathf.Sin(a * 20f)); }, 48, 44, (a, b) => new Vector2(a * 0.42f, b), white);
            }
            if (three)
            {
                const float ap = 0.60f; foreach (float z in new[] { 0.42f, -0.04f, -0.50f }) Beam(new Vector3(-ap, 0.41f, z), new Vector3(ap, 0.41f, z), 0.06f);
                Vector3 D(float a, float b) => new Vector3(Mathf.Lerp(-0.44f, 0.44f, a), 0.478f + 0.075f * Mathf.Sin(a * Mathf.PI), Mathf.Lerp(-0.56f, 0.48f, b)); Surf(mb["deck"], mb["deck"], D, 24, 24, (a, b) => new Vector2(a, b), 0.022f);
                Tube(mb["gold"], u => D(u, 0f), u => 0.013f, 24, 8, 1f); Tube(mb["gold"], u => D(u, 1f), u => 0.013f, 24, 8, 1f); Tube(mb["gold"], u => D(0f, u), u => 0.013f, 12, 8, 1f); Tube(mb["gold"], u => D(1f, u), u => 0.013f, 12, 8, 1f);
                FanSail(new Vector3(0f, 0.66f, 0.18f), 0.92f, 80f, 22, 0.50f); Arch(ap, 0.42f, -0.72f, 1.36f); top = new Vector3(0f, 1.115f, -0.78f);
                Put("hem", (a, b) => D(a * 0.98f + 0.01f, 0f) + new Vector3(0.012f * b * Mathf.Sin(a * 17f), -0.004f - 0.23f * b, -0.012f - 0.09f * Mathf.Sqrt(b) - 0.12f * b * b - 0.022f * b * Mathf.Sin(a * 22f)), 60, 14, (a, b) => new Vector2(a * 0.45f, b), white);
            }
            else if (outr)
            {
                Vector3 a0 = new Vector3(0.20f, 0.43f, 0.26f), a1 = new Vector3(0.68f, 0.375f, 0.26f), b0 = new Vector3(0.20f, 0.43f, -0.34f), b1 = new Vector3(0.68f, 0.375f, -0.34f); Beam(new Vector3(-0.62f, 0.43f, 0.26f), a0, 0f); Beam(new Vector3(-0.62f, 0.43f, -0.34f), b0, 0f); Beam(a0, a1, 0.07f); Beam(b0, b1, 0.07f); Sling(a0, a1, b0, b1, 0.07f, 0.10f, 0.20f);
                FanSail(new Vector3(-0.20f, 0.66f, 0.12f), 0.78f, 74f, 18, 0.05f); Vector3 st = stern(0); top = st + new Vector3(0f, 0.46f, 0.32f); Vector3 h = top; Tube(mb["lacquer"], u => Bez(st + new Vector3(0f, -0.02f, 0.03f), st + new Vector3(0f, 0.36f, 0.02f), h + new Vector3(0f, 0.13f, -0.16f), h, u), u => Mathf.Lerp(0.024f, 0.012f, u), 26, 9, 1f);
            }
            else
            {
                const float ap = 0.45f; Vector3 a0 = new Vector3(-ap, 0.41f, 0.30f), a1 = new Vector3(ap, 0.41f, 0.30f), b0 = new Vector3(-ap, 0.41f, -0.40f), b1 = new Vector3(ap, 0.41f, -0.40f); Beam(a0, a1, 0.05f); Beam(b0, b1, 0.05f); Sling(a0, a1, b0, b1, 0.05f, 0.13f, 0.20f);
                FanSail(new Vector3(0f, 0.62f, 0.30f), 0.74f, 72f, 18, 0.45f); Arch(ap, 0.42f, -0.60f, 1.24f); top = new Vector3(0f, 1.025f, -0.66f);
            }
            Tube(mb["lacquer"], u => top + Vector3.down * u * 0.05f, u => 0.006f, 2, 6, 1f); Vector3 at0 = top + Vector3.down * (0.05f + 0.155f * ls);
            for (int i = 9; i < 13; i++) { part[i].transform.localScale = Vector3.one * ls; part[i].transform.localPosition = at0 - lc * ls; }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.parent == tr && (t.name == "FX Light" || (t.name.StartsWith("FX ") && t.name != "FX Silk" && (t.localPosition - lc).magnitude < 0.45f))) t.localPosition += at0 - lc;
            foreach (var kv in mb) { if (kv.Value.v.Count == 0) continue; var go = new GameObject("Part"); go.transform.SetParent(tr, false); Mesh m = kv.Value.Mesh(id + " " + kv.Key); meshes.Add(m); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[kv.Key]; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; }
            string mp = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(meshes[0], mp); foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, mp);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] " + id + " nan " + meshes.Sum(m => m.vertices.Count(p => float.IsNaN(p.x + p.y + p.z))) + " tris " + meshes.Sum(m => m.triangles.Length / 3));
        }

        /// <summary>The wave of Wave Ride, in metres round the boat: a painted wave cupped round the stern, a white porcelain lip along its crest.</summary>
        static void RiddenWave()
        {
            var root = new GameObject("indigo_ridden_wave"); var tr = root.transform; string p0 = Gen + "Meshes/indigo_ridden_wave.asset";
            Vector3 W(float a, float b)
            {   // a shallow crescent across the stern, its ends running out along the water
                float th = Mathf.Lerp(-66f, 66f, a) * Mathf.Deg2Rad, e = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a * Mathf.PI)), 0.8f); Vector3 o = new Vector3(Mathf.Sin(th), 0f, -Mathf.Cos(th));
                float high = 0.80f * e * (1f + 0.09f * Mathf.Sin(a * 19f + 1f)), c = Mathf.Clamp01((b - 0.8f) / 0.2f), y = -0.35f + (high + 0.35f) * Mathf.Sin(Mathf.Min(1f, b / 0.8f) * Mathf.PI * 0.5f) - 0.20f * e * c * c, off = e * (1.7f * (1f - b) * (1f - b) - 0.42f * b * b * b);
                return new Vector3(0f, 0f, 1.35f) + new Vector3(o.x * (3.7f + off), y, o.z * (3.5f + off));
            }
            Mesh m = Cloth("Ridden Wave", (a, b) => W(Mathf.Lerp(0.01f, 0.99f, a), b), 84, 18, (a, b) => new Vector2(a * 2f, 1f - b));   // (the shader thins the cloth toward y = 1: here the foot, which melts into the sea)
            var mat = new Material(Shader.Find("StarlitTides/Silk")); mat.SetTexture("_BaseMap", Tex3("indigo6_wave", false, false)); mat.SetFloat("_Alpha", 0.9f); mat.SetFloat("_Fade", 1f); mat.SetFloat("_Glow", 0.55f); mat.SetFloat("_Sheen", 0.6f); mat.SetVector("_Flow", new Vector4(0.03f, 5f, 4f, 9f)); mat = Save3(mat, "indigo6_wave");
            var lip = new MB(); Tube(lip, u => W(Mathf.Lerp(0.02f, 0.98f, u), 1f), u => 0.09f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u * 0.98f + 0.01f) * Mathf.PI), 0.5f) * (1f + 0.28f * Mathf.Sin(u * 61f)), 110, 10, 1f);
            Mesh lm = lip.Mesh("Ridden Wave Lip"); AssetDatabase.DeleteAsset(p0); AssetDatabase.CreateAsset(m, p0); AssetDatabase.AddObjectToAsset(lm, p0);
            void Add(string n, Mesh x, Material y) { var go = new GameObject(n); go.transform.SetParent(tr, false); go.AddComponent<MeshFilter>().sharedMesh = x; var q = go.AddComponent<MeshRenderer>(); q.sharedMaterial = y; q.shadowCastingMode = ShadowCastingMode.Off; q.receiveShadows = false; q.lightProbeUsage = LightProbeUsage.Off; }
            Add("Wave", m, mat); Add("Lip", lm, AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/indigo_3.mat")); PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "indigo_ridden_wave.prefab"); UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[WF] wave tris " + (m.triangles.Length + lm.triangles.Length) / 3 + " nan " + m.vertices.Concat(lm.vertices).Count(p => float.IsNaN(p.x + p.y + p.z)));
        }
    }
}
