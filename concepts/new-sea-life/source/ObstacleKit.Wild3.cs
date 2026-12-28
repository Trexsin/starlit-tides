// Two new looks each for the reef hunter, the reef trap, the falling ice and the Hollow's hunter.
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        static Shader glacier;
        static Material Glacier(string key, Color deep, Color mid, Color snow, Color rim, Color inner, float snowAt, float facet, float height)
        {
            Material m; if (materials.TryGetValue(key, out m) && m != null) return m;
            if (glacier == null) glacier = Resources.Load<Shader>("StarlitGlacier");
            m = new Material(glacier) { name = key };
            m.SetColor("_Deep", deep); m.SetColor("_Mid", mid); m.SetColor("_Snow", snow); m.SetColor("_Rim", rim); m.SetColor("_Inner", inner); m.SetFloat("_SnowAt", snowAt); m.SetFloat("_Facet", facet); m.SetFloat("_Height", height);
            materials[key] = m; return m;
        }
        static Material OldIce { get { return Glacier("OldIce", new Color(0.012f, 0.05f, 0.16f), new Color(0.1f, 0.3f, 0.55f), new Color(0.75f, 0.86f, 1f), new Color(0.45f, 0.85f, 1.2f), new Color(0.03f, 0.42f, 0.6f), 0.55f, 0.75f, 9f); } }

        /// <summary>A smooth profile through (t, value) pairs.</summary>
        static AnimationCurve Curve(params float[] tv)
        {
            var k = new Keyframe[tv.Length / 2]; for (int i = 0; i < k.Length; i++) k[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
            var c = new AnimationCurve(k); for (int i = 0; i < k.Length; i++) c.SmoothTangents(i, 0f); return c;
        }

        // Pushes every vertex by smooth 3D noise, so sweeps and cones become weathered rock or ice without opening seams.
        static void Rough(WildMesh m, float amp, float freq, float seed)
        {
            System.Func<Vector3, float, float> n = (p, o) => Mathf.PerlinNoise(p.x * freq + o + p.y * 0.37f * freq, p.z * freq + o * 1.7f + p.y * 0.71f * freq) + Mathf.PerlinNoise(p.y * freq + o * 2.3f, p.x * freq * 0.6f - p.z * freq * 0.8f + o) - 1f;
            for (int i = 0; i < m.verts.Count; i++) { Vector3 p = m.verts[i]; Vector3 d = new Vector3(n(p, seed + 11f), n(p, seed + 47f) * 0.6f, n(p, seed + 83f)); Vector3 q = p * 2.7f; d += 0.35f * new Vector3(n(q, seed + 5f), n(q, seed + 29f) * 0.6f, n(q, seed + 61f)); m.verts[i] = p + d * amp; }
        }

        static void Crag(WildMesh m, Vector3 at, float h, float r, float power, float lean, int seed)
        {
            m.Grid(30, 22, (u, v) => { float a = u * 6.283185f, k = Mathf.Pow(1f - v, power), w = r * k * (1f + 0.26f * Mathf.Sin(a * 3f + seed + v * 1.2f) + 0.2f * Mathf.Abs(Mathf.Sin(a * 4f + seed * 2.1f - v * 2f)) - 0.1f); return (at + new Vector3(Mathf.Cos(a) * w + lean * v * v, -1.6f + (h + 1.6f) * v, Mathf.Sin(a) * w * 0.8f), M(0, 0, 0), new Vector2(u, v)); }, at + Vector3.up * h * 0.3f);
        }

        // ------------------------------------------------------------------ Glow Reef, the hunter that closes the gap

        /// <summary>A sailfish, 5.4 m from tail to bill. sail: 0 folded, 1 raised.</summary>
        public static GameObject Sailfish(float sail)
        {
            GameObject go = Prop("Sailfish"); if (go == null) return null;
            AnimationCurve h = Curve(0f, 0.05f, 0.06f, 0.06f, 0.3f, 0.26f, 0.56f, 0.36f, 0.7f, 0.27f, 0.775f, 0.115f, 0.83f, 0.05f, 1f, 0.004f);
            System.Func<float, Vector3> spine = t => new Vector3(0f, 0.32f * Mathf.Sin(t * 3f), -2.5f + 5.4f * t); System.Func<float, Vector2> rad = t => { float r = Mathf.Max(0.004f, h.Evaluate(t)); return new Vector2(r * 0.52f, r); };
            var m = new WildMesh(); Sweep(m, 90, 20, Vector3.right, spine, rad, (t, a) => M(0, 0, 1f));
            foreach (float s in new[] { -1f, 1f }) { float sd = s; Sheet(m, 16, 4, (u, v) => { float c = 0.3f * Mathf.Pow(1f - u, 0.7f) + 0.01f; return spine(0.02f) + new Vector3(0f, sd * 1.15f * u, -0.95f * Mathf.Pow(u, 1.5f) + 0.12f - c * v); }, (u, v) => M(0, 0, 0.5f), 0.025f); }
            Part(go.transform, "Body", m.ToMesh("Sailfish"), Hide("SailfishSkin", new Color(0.025f, 0.035f, 0.14f), new Color(0.35f, 0.42f, 0.68f), new Color(0.25f, 0.9f, 1.3f), new Color(0.35f, 0.5f, 1.3f), 1.7f, 0.03f, 0.5f, new Vector2(30f, 60f), 0.25f));
            Material fin = Veil("SailfishSail", new Color(0.015f, 0.025f, 0.24f), new Color(0.03f, 0.26f, 0.62f), 0.96f, 17f, 0.9f, 1.3f, 0.3f), small = Veil("SailfishFin", new Color(0.02f, 0.04f, 0.28f), new Color(0.04f, 0.28f, 0.62f), 0.9f, 7f, 0.7f, 0.9f, 0.4f);
            AnimationCurve top = Curve(0f, 0.06f, 0.2f, 0.34f, 0.5f, 0.78f, 0.74f, 1f, 0.9f, 0.82f, 1f, 0.2f);
            Thin(go.transform, "Sail", Membrane("Sail", 144, 14, (x, y) => { float t = Mathf.Lerp(0.27f, 0.69f, x), hi = 1.9f * top.Evaluate(x) * Mathf.Lerp(0.12f, 1f, sail) * (0.97f + 0.03f * Mathf.Abs(Mathf.Cos(3.14159f * 17f * x))) * y; return spine(t) + new Vector3(0.1f * Mathf.Sin(x * 5f + y * 2f) * y, rad(t).y * 0.9f + hi, -hi * Mathf.Lerp(0.5f, 0.38f, x) - (1f - sail) * y * 0.4f); }), fin);
            foreach (float s in new[] { -1f, 1f })
            {
                float sd = s; Thin(go.transform, "Pectoral", Membrane("Sail Pectoral", 14, 6, (x, y) => { float a = Mathf.Lerp(30f, 62f, x) * Mathf.Deg2Rad, r = 1.0f * y * (1f - 0.4f * x); return spine(0.62f) + new Vector3(sd * (0.15f + Mathf.Cos(a) * r), -0.12f - 0.35f * r, -Mathf.Sin(a) * r); }), small);
                Thin(go.transform, "Pelvic", Membrane("Sail Pelvic", 3, 14, (x, y) => spine(0.6f) + new Vector3(sd * (0.06f + 0.12f * y), -0.33f - 0.42f * y + 0.2f * y * y, -1.15f * y + (x - 0.5f) * 0.09f * (1f - y))), small);
            }
            Thin(go.transform, "Anal", Membrane("Sail Anal", 14, 5, (x, y) => { float t = Mathf.Lerp(0.2f, 0.33f, x); return spine(t) + new Vector3(0f, -rad(t).y * 0.9f - 0.4f * y * Mathf.Sin(0.4f + 2.4f * x), -0.3f * y); }), small);
            return go;
        }

        /// <summary>One barracuda of the ring, 1.9 m: a blade of silver with one line of light.</summary>
        public static GameObject Barracuda()
        {
            GameObject go = Prop("Barracuda"); if (go == null) return null;
            Part(go.transform, "Body", Cached("Barracuda", () =>
            {
                AnimationCurve h = Curve(0f, 0.035f, 0.08f, 0.045f, 0.35f, 0.115f, 0.68f, 0.125f, 0.85f, 0.08f, 0.95f, 0.04f, 1f, 0.006f); var m = new WildMesh();
                Sweep(m, 20, 9, Vector3.right, t => new Vector3(0.05f * Mathf.Sin(t * 5f), 0f, -0.9f + 1.9f * t), t => { float r = Mathf.Max(0.006f, h.Evaluate(t)); return new Vector2(r * 0.6f, r); }, (t, q) => M(0, 0, 1f));
                foreach (float s in new[] { -1f, 1f }) { float sd = s; Sheet(m, 6, 2, (u, v) => new Vector3(0f, sd * 0.26f * u, -0.86f - 0.28f * u - 0.16f * (1f - 0.9f * u) * v), (u, v) => M(0, 0, 0.5f), 0.012f); Sheet(m, 4, 2, (u, v) => new Vector3(0f, sd * (0.07f + 0.09f * u), -0.35f - 0.12f * u - 0.16f * (1f - 0.9f * u) * v), (u, v) => M(0, 0, 0.5f), 0.012f); }
                Sheet(m, 4, 2, (u, v) => new Vector3(0f, 0.1f + 0.13f * u, 0.12f - 0.1f * u - 0.15f * (1f - 0.9f * u) * v), (u, v) => M(0, 0, 0.5f), 0.012f); return m.ToMesh("Barracuda");
            }), Hide("BarracudaSkin", new Color(0.05f, 0.09f, 0.2f), new Color(0.5f, 0.62f, 0.8f), new Color(0.3f, 0.95f, 1.25f), new Color(0.35f, 0.7f, 1.2f), 1.5f, 0.05f, 0f, Vector2.one, 0f));
            return go;
        }

        // ------------------------------------------------------------------ Glow Reef, the trap that throws you

        /// <summary>A sea harp, 6 m wide and 5 m tall: two dark horns of coral strung with light. draw: how far its strings are pulled back (m).</summary>
        public static GameObject SeaHarp(int look, float draw)
        {
            GameObject go = Prop("Sea Harp"); if (go == null) return null; Color[] cs = { new Color(0.2f, 0.95f, 1.1f), new Color(0.75f, 0.45f, 1.15f), new Color(1.1f, 0.5f, 0.35f) }; Color c = cs[look % 3];
            System.Func<float, float, Vector3> horn = (s, t) => new Vector3(s * (1.5f + 1.7f * Mathf.Sin(t * 2.5f) - 1.2f * t * t + 1.1f * t * t * t * t), -1.1f + 6.1f * t * (1f - 0.08f * t) * (s < 0f ? 1f : 0.88f), 0f);
            var m = new WildMesh(); foreach (float s in new[] { -1f, 1f }) { float sd = s; Sweep(m, 110, 14, Vector3.forward, t => horn(sd, t), t => Vector2.one * (0.3f * Mathf.Pow(1f - t, 0.8f) * (1f + 0.07f * Mathf.Sin(t * 150f)) + 0.012f), (t, q) => M(0, 0, 0.6f)); Sweep(m, 40, 9, Vector3.forward, t => horn(sd, 0.2f) + new Vector3(sd * (0.95f * t + 0.1f * Mathf.Sin(t * 4f)), -0.9f + 2.5f * t * t + 0.7f * t, 0.12f), t => Vector2.one * (0.15f * Mathf.Pow(1f - t, 0.8f) + 0.008f), (t, q) => M(0, 0, 0.6f)); }
            Part(go.transform, "Horns", m.ToMesh("Harp Horns"), Hide("HarpHorn" + look % 3, new Color(0.03f, 0.025f, 0.09f), new Color(0.14f, 0.1f, 0.26f), c, c * 0.8f, 1.1f, 0.03f, 0.5f, new Vector2(14f, 60f), 0.25f));
            var str = new WildMesh(); var knot = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 90f };
            for (int i = 0; i < 11; i++)
            {
                float t = 0.27f + i * 0.062f; Vector3 p = horn(-1f, t), q = horn(1f, Mathf.Min(0.97f, t * 1.03f)); float pull = draw * Mathf.Exp(-Mathf.Pow((p.y - 0.9f) / 1.5f, 2f)); 
                Sweep(str, 20, 5, Vector3.forward, u => Vector3.Lerp(p, q, u) + new Vector3(0f, -0.1f * Mathf.Sin(u * 3.14159f), pull * Mathf.Sin(u * 3.14159f)), u => Vector2.one * 0.024f, (u, w) => M(0, 0, 0));
                ProcMesh.Icosphere(knot, 0, p, 0.055f, 1, 1, 0f, Vector3.one); ProcMesh.Icosphere(knot, 0, q, 0.055f, 1, 1, 0f, Vector3.one);
            }
            PropLook.Child(go.transform, "Strings", str.ToMesh("Strings"), PropLook.Shared(c, 1.1f, 0.4f)); PropLook.Child(go.transform, "Knots", knot.ToMesh("Knots"), PropLook.Shared(c, 1.2f, 0.5f));
            foreach (float s in new[] { -1f, 1f }) Glare(go.transform, horn(s, 0.98f), 1.3f, c * 0.45f); return go;
        }

        /// <summary>A moon well: the sea domes up in a smooth lens of light. push: 0 at rest, 1 as it throws the boat off.</summary>
        public static GameObject MoonWell(float push)
        {
            GameObject go = Prop("Moon Well"); if (go == null) return null; float h = 0.45f + 0.8f * push, r = 2.5f;
            Thin(go.transform, "Lens", Membrane("Lens", 56, 14, (x, y) => { float a = x * 6.283185f, k = 1f - y * y; return new Vector3(Mathf.Cos(a) * r * y, h * k * k - 0.05f, Mathf.Sin(a) * r * y); }), Veil("WellLens", new Color(0.55f, 0.95f, 1.1f), new Color(0.12f, 0.45f, 0.7f), 0.5f, 0f, 0f, 0.5f, 0.7f));
            Thin(go.transform, "Mist", Tube("Mist", 14, 30, t => new Vector3(0f, 0.1f + t * (2.2f + 2.4f * push), 0f), (t, a) => 1.25f - 0.75f * t), Vapor("WellMist", new Color(0.05f, 0.25f, 0.4f), new Color(0.6f, 1f, 1.15f), 0.5f, 1.8f, 0.7f, 0.8f, 0.7f, new Vector2(1.4f, 2.4f), 0.1f, 0.9f));
            Glare(go.transform, new Vector3(0f, h * 0.8f, 0f), 3f, new Color(0.18f, 0.4f, 0.5f)); return go;
        }
        /// <summary>One ring of light on the water; the caller lays it on the waves.</summary>
        public static GameObject WellRing(Vector3 at, float r, float width, float bright)
        {
            GameObject go = Prop("Well Ring"); if (go == null) return null;
            Thin(go.transform, "Ring", Membrane("Well Ring", 72, 3, (x, y) => { float a = x * 6.283185f, q = r + (y - 0.5f) * width; return at + new Vector3(Mathf.Cos(a) * q, 0f, Mathf.Sin(a) * q); }), RingLook(bright)); return go;
        }
        static Material RingLook(float b) { Material m = Veil("WellRing" + b.ToString("0.0"), new Color(0.4f, 0.95f, 1.1f) * b, new Color(0.7f, 1f, 1.1f) * b, 0.8f, 0f, 0f, 0f, 0f); m.SetFloat("_Ends", 1f); return m; }

        // ------------------------------------------------------------------ Orca Strait, the ice that falls

        /// <summary>A glacier arch over the lane, 17 m wide. drop: how far its keystone has slipped (m).</summary>
        public static GameObject GlacierArch(float drop)
        {
            GameObject go = Prop("Glacier Arch"); if (go == null) return null;
            System.Func<float, Vector3> path = t => { float a = Mathf.PI * t; return new Vector3(-6.4f * Mathf.Cos(a), -1.8f + 9.6f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.72f), 0f); };
            System.Func<float, Vector2> rad = t => { float k = Mathf.Abs(t - 0.5f) * 2f; return new Vector2(1.25f + 1.5f * k * k, 0.95f + 2f * k * k * k); };
            System.Action<string, float, float, Transform> piece = (n, a, b, parent) => { var m = new WildMesh(); int seg = Mathf.RoundToInt(70f * (b - a)); Sweep(m, seg, 22, Vector3.forward, t => path(Mathf.Lerp(a, b, t)), t => rad(Mathf.Lerp(a, b, t)) * Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(t, 1f - t) * seg * 0.75f + (a <= 0f && t < 0.5f || b >= 1f && t > 0.5f ? 1f : 0f))), (t, q) => M(0, 0, 0)); Rough(m, 0.5f, 0.8f, 3f); Part(parent, n, m.ToMesh(n), OldIce); };
            piece("West", 0f, 0.43f, go.transform); piece("East", 0.6f, 1f, go.transform);
            Transform key = Child(go.transform, "Keystone").transform; Vector3 c = path(0.515f); key.localPosition = c + new Vector3(0.1f, -drop, 0f); key.localRotation = Quaternion.Euler(0f, 0f, -11f * drop); Transform inside = Child(key, "Hold").transform; inside.localPosition = -c; piece("Key", 0.425f, 0.605f, inside);
            var cr = new WildMesh(); Crag(cr, new Vector3(-8.2f, 0f, 1.4f), 11.5f, 4.2f, 1.12f, -0.3f, 1); Crag(cr, new Vector3(-11.2f, 0f, -0.4f), 6.4f, 3.6f, 1.1f, 0.3f, 4); Crag(cr, new Vector3(8.6f, 0f, 1f), 7.6f, 3.9f, 1.05f, 0.3f, 7); Crag(cr, new Vector3(11.4f, 0f, -0.6f), 3.6f, 3.2f, 0.8f, 0f, 9); Rough(cr, 0.55f, 0.75f, 8f); Part(go.transform, "Peaks", cr.ToMesh("Peaks"), OldIce);
            // Light in the two breaks, and shards coming down from them.
            var rng = new System.Random(9); foreach (float t in new[] { 0.428f, 0.602f }) { Vector3 p = path(t); for (int i = 0; i < 4; i++) Glare(go.transform, p + new Vector3(0f, -0.9f + i * 0.6f, -0.9f), 2.3f, new Color(0.08f, 0.42f, 0.55f)); }
            Mesh shard = Cached("GlacierShard", () => { var b = new WildMesh(); Crag(b, Vector3.zero, 1.6f, 0.42f, 0.8f, 0f, 2); Rough(b, 0.12f, 1.6f, 1f); return b.ToMesh("Shard"); });
            for (int i = 0; i < 16; i++) { Transform s = Part(go.transform, "Shard", shard, OldIce).transform; s.localPosition = path(rng.Next(2) == 0 ? 0.43f : 0.6f) + new Vector3(R(rng, -0.7f, 0.7f), -R(rng, 1f, 6.2f), R(rng, -0.7f, 0.5f)); s.localRotation = Quaternion.Euler(R(rng, 0, 360), R(rng, 0, 360), 0f); s.localScale = Vector3.one * R(rng, 0.08f, 0.3f); }
            Icicles(go.transform, rng, 46, k => { float t = Mathf.Lerp(0.2f, 0.8f, k); return t > 0.41f && t < 0.62f ? new Vector3(0f, -99f, 0f) : path(t) + Vector3.down * (rad(t).y * 0.8f); }, 1.5f);
            return go;
        }
        static void Icicles(Transform p, System.Random rng, int n, System.Func<float, Vector3> at, float len)
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f }; for (int i = 0; i < n; i++) { Vector3 a = at(R(rng, 0f, 1f)); if (a.y < -50f) continue; a += new Vector3(R(rng, -0.1f, 0.1f), 0.2f, R(rng, -0.5f, 0.3f)); float l = len * R(rng, 0.25f, 1f); Limb(mb, 0, a, a + Vector3.down * l, 0.05f + 0.035f * l, 0.003f, 6, false); }
            Part(p, "Icicles", mb.ToMesh("Icicles"), OldIce);
        }

        /// <summary>A tall ship caught in the ice, 15 m long. lean: how far its cracked main mast has tipped (degrees).</summary>
        public static GameObject FrozenShip(float lean)
        {
            GameObject go = Prop("Frozen Ship"); if (go == null) return null; var rng = new System.Random(21);
            Material timber = Glacier("FrozenTimber", new Color(0.008f, 0.012f, 0.035f), new Color(0.035f, 0.055f, 0.12f), new Color(0.6f, 0.74f, 0.95f), new Color(0.3f, 0.6f, 1f), new Color(0f, 0.02f, 0.04f), 0.78f, 0.15f, 12f);
            Transform ship = Child(go.transform, "Ship").transform; ship.localRotation = Quaternion.Euler(-5f, 0f, 9f); ship.localPosition = new Vector3(0f, 0.7f, 0f);
            System.Func<float, float> beam = t => 1.75f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), t > 0.5f ? 2.2f : 5f)), 0.75f) + 0.03f, rail = t => 1.45f + 1.0f * Mathf.Pow(Mathf.Max(0f, t - 0.5f) * 2f, 2f) + (t < 0.24f ? 1.5f * Mathf.SmoothStep(0f, 1f, (0.24f - t) / 0.05f) : 0f);
            System.Func<float, float, Vector3> hull = (t, u) => { float s = Mathf.Abs(u), b = beam(t) * Mathf.Pow(Mathf.Sin(s * 1.75f), 0.6f), y = Mathf.Lerp(-1.6f, rail(t), Mathf.Pow(s, 1.25f)); return new Vector3(Mathf.Sign(u) * b, y, -6.6f + 13.2f * t + (t > 0.9f ? s * 0.9f * (t - 0.9f) * 10f : 0f)); };
            var hm = new WildMesh(); Sheet(hm, 60, 28, (u, v) => hull(u, v * 2f - 1f), (u, v) => M(0, 0, 0), 0.1f); Sheet(hm, 40, 8, (u, v) => { float t = 0.02f + u * 0.95f; return new Vector3((v * 2f - 1f) * beam(t) * 0.97f, rail(t) - 0.42f, -6.6f + 13.2f * t); }, (u, v) => M(0, 0, 0), 0.06f); Part(ship, "Hull", hm.ToMesh("Hull"), timber);
            var line = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f };
            foreach (float s in new[] { -1f, 1f }) foreach (float k in new[] { 0.99f, 0.84f, 0.7f }) for (int i = 0; i < 40; i++) { Vector3 a = hull(i / 40f, s * k), b = hull((i + 1) / 40f, s * k); Limb(line, 0, a * 1.005f, b * 1.005f, 0.055f, 0.055f, 5, false); }
            Vector3 stem = hull(1f, 0.99f); stem.x = 0f; Limb(line, 0, stem + new Vector3(0f, -0.2f, -0.8f), stem + new Vector3(0f, 1.5f, 3.4f), 0.13f, 0.04f, 8);
            Transform fall = Child(ship, "Main Mast").transform; fall.localPosition = new Vector3(0f, 2.4f, 0.3f); fall.localRotation = Quaternion.Euler(0f, 0f, -lean); var fallen = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f };
            Material cloth = Veil("FrozenSail", new Color(0.16f, 0.32f, 0.55f), new Color(0.5f, 0.8f, 1.05f), 0.55f, 7f, 0.25f, 0.8f, 0.4f);
            System.Action<MeshBuilder, Transform, Vector3, float, float[], float[], bool> mast = (mb, parent, foot, h, ys, ws, stay) =>
            {
                Limb(mb, 0, foot, foot + Vector3.up * h, 0.17f, 0.04f, 8);
                for (int i = 0; i < ys.Length; i++)
                {
                    float y = ys[i], w = ws[i]; Vector3 c = foot + new Vector3(0f, y, 0.15f); Limb(mb, 0, c, c + Vector3.right * w, 0.07f, 0.025f, 6); Limb(mb, 0, c, c - Vector3.right * w, 0.07f, 0.025f, 6);
                    float drop = i + 1 < ys.Length ? 0f : 0f, below = i == 0 ? 1.9f : (y - ys[i - 1]) * 0.86f; int sd = rng.Next(1000);
                    Thin(parent, "Sail", Membrane("Frozen Sail", 28, 12, (x, v) => { float u = x * 2f - 1f, tear = 0.55f + 0.45f * Mathf.PerlinNoise(x * 6f + sd, 0.3f) + 0.12f * Mathf.PerlinNoise(x * 23f, sd); return c + new Vector3(u * w * (0.93f + 0.04f * v), -below * v * tear, 0.1f + 0.55f * Mathf.Sin(v * 2.4f) * (1f - u * u)); }), cloth);
                    int q = i; Icicles(parent, rng, 11, k => c + new Vector3((k * 2f - 1f) * w * 0.96f, -0.05f, 0f), 0.75f);
                }
                if (stay) foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 4; i++) Limb(mb, 0, foot + Vector3.up * h * 0.72f, new Vector3(s * 1.65f, 1.55f - 0f, foot.z - 0.9f + i * 0.5f), 0.014f, 0.014f, 4, false);
            };
            mast(line, ship, new Vector3(0f, 0.9f, 3.9f), 8.2f, new[] { 3.4f, 5.4f, 7f }, new[] { 2.3f, 1.8f, 1.25f }, true); mast(line, ship, new Vector3(0f, 1.2f, -4f), 6.6f, new[] { 3.1f, 5f }, new[] { 1.8f, 1.3f }, true); mast(fallen, fall, Vector3.zero, 8.6f, new[] { 2.8f, 5.1f, 7.1f }, new[] { 2.7f, 2.1f, 1.45f }, false);
            Limb(line, 0, new Vector3(0f, 0.9f, 0.3f), new Vector3(0f, 2.45f, 0.3f), 0.2f, 0.18f, 8); Part(ship, "Rigging", line.ToMesh("Rigging"), timber); Part(fall, "Mast", fallen.ToMesh("Main Mast"), timber);
            for (int i = 0; i < 3; i++) Glare(ship, new Vector3(0f, 2.3f + i * 0.25f, 0.1f), 1.9f, new Color(0.12f, 0.5f, 0.65f)); var split = new MeshBuilder(1); for (int i = 0; i < 9; i++) { float a = i * 0.7f; Limb(split, 0, new Vector3(Mathf.Cos(a) * 0.18f, 2.25f + (i % 2) * 0.35f, 0.3f + Mathf.Sin(a) * 0.18f), new Vector3(Mathf.Cos(a + 0.7f) * 0.18f, 2.25f + ((i + 1) % 2) * 0.35f, 0.3f + Mathf.Sin(a + 0.7f) * 0.18f), 0.025f, 0.025f, 4, false); } PropLook.Child(ship, "Split", split.ToMesh("Split"), PropLook.Shared(new Color(0.4f, 1f, 1.2f), 1.2f, 0.4f));
            var win = new MeshBuilder(1); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 4; i++) { Vector3 p = hull(0.05f + i * 0.045f, s * 0.9f); win.Box(0, p * 1.0f + Vector3.right * s * 0.05f, new Vector3(0.06f, 0.42f, 0.26f)); } Part(ship, "Windows", win.ToMesh("Windows"), Lamp("FrozenWindow", new Color(0.5f, 0.95f, 1f), new Color(0.2f, 0.75f, 0.95f)));
            Icicles(ship, rng, 46, k => { float t = 0.04f + k * 0.92f; Vector3 p = hull(t, rng.Next(2) == 0 ? 0.985f : -0.985f); return p; }, 0.9f);
            var ice = new WildMesh(); Crag(ice, new Vector3(-2.6f, 0f, -3f), 3f, 3.4f, 0.8f, 0f, 3); Crag(ice, new Vector3(2.4f, 0f, -4.6f), 2.2f, 3f, 0.8f, 0f, 5); Crag(ice, new Vector3(-2.4f, 0f, 1.6f), 1.7f, 3f, 0.7f, 0f, 8); Crag(ice, new Vector3(2.5f, 0f, 1.4f), 1.4f, 2.6f, 0.7f, 0f, 2); Crag(ice, new Vector3(-1.6f, 0f, 5f), 2.3f, 2.4f, 0.8f, 0f, 6); Crag(ice, new Vector3(1.8f, 0f, 5.2f), 1.5f, 2.3f, 0.7f, 0f, 1); Rough(ice, 0.5f, 0.7f, 5f); Part(go.transform, "Ice", ice.ToMesh("Pack Ice"), OldIce);
            return go;
        }

        // ------------------------------------------------------------------ Kraken Hollow, the hunter that draws you in

        /// <summary>A great siphonophore: one thread of living light, wound into a spiral 15 m across on the surface. The caller lays it on the waves.</summary>
        public static GameObject Siphonophore()
        {
            GameObject go = Prop("Spiral of Light"); if (go == null) return null; const float Turns = 3.3f;
            System.Func<float, Vector3> pos = t => { float a = t * Turns * 6.283185f, r = Mathf.Lerp(7.6f, 0.4f, Mathf.Pow(t, 0.85f)); return new Vector3(Mathf.Cos(a) * r, 0.3f + 0.1f * Mathf.Sin(a * 3f) + 0.7f * t * t, Mathf.Sin(a) * r); };
            var stem = new WildMesh(); Sweep(stem, 300, 8, Vector3.up, pos, t => Vector2.one * Mathf.Lerp(0.075f, 0.045f, t), (t, a) => M(0, 0, 1f)); Part(go.transform, "Stem", stem.ToMesh("Stem"), Lamp("SiphonStem", new Color(0.5f, 0.28f, 0.9f), new Color(0.32f, 0.13f, 0.75f)));
            var bead = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 90f }; for (int i = 0; i < 120; i++) { float t = i / 119f; ProcMesh.Icosphere(bead, 0, pos(t), i % 4 == 0 ? 0.12f : 0.06f, 1, 1, 0f, Vector3.one); } PropLook.Child(go.transform, "Lights", bead.ToMesh("Beads"), PropLook.Shared(new Color(1.1f, 0.35f, 0.25f), 1.1f, 0.4f));
            Material silk = Veil("SiphonSilk", new Color(0.75f, 0.2f, 0.95f), new Color(0.05f, 0.01f, 0.16f), 0.26f, 420f, 1.6f, 0f, 0f);
            Thin(go.transform, "Silk", Membrane("Silk", 640, 10, (x, y) => { Vector3 p = pos(x), o = new Vector3(p.x, 0f, p.z).normalized, side = new Vector3(o.z, 0f, -o.x); float len = 1.95f * (0.6f + 0.4f * Mathf.PerlinNoise(x * 40f, 0.5f)) * Mathf.Lerp(1f, 0.45f, x); return new Vector3(p.x, Mathf.Lerp(p.y, 0.1f, Mathf.Sqrt(y)), p.z) + o * (len * y) + side * (0.75f * len * y * y + 0.05f * Mathf.Sin(y * 7f + x * 90f)); }), silk);
            Glare(go.transform, new Vector3(0f, 0.9f, 0f), 4.5f, new Color(0.4f, 0.14f, 0.5f)); return go;
        }

        /// <summary>A thresher shark, 9 m with its scythe of a tail. bend: how hard it is turning.</summary>
        public static GameObject Thresher(float bend)
        {
            GameObject go = Prop("Thresher"); if (go == null) return null;
            AnimationCurve h = Curve(0f, 0.09f, 0.1f, 0.12f, 0.32f, 0.42f, 0.56f, 0.62f, 0.75f, 0.54f, 0.9f, 0.33f, 0.97f, 0.17f, 1f, 0.02f);
            System.Func<float, Vector3> spine = t => new Vector3(0f, 0.35f * bend * Mathf.Sin(t * 3.0f), -2.4f + 5f * t); System.Func<float, Vector2> rad = t => { float r = Mathf.Max(0.02f, h.Evaluate(t)); return new Vector2(r * 0.8f, r); };
            var m = new WildMesh(); Sweep(m, 80, 26, Vector3.right, spine, rad, (t, a) => M(0, 0, 1f)); System.Func<float, float, Color> f = (u, v) => M(0, 0, 0.5f);
            Sheet(m, 40, 5, (u, v) => { float c = 0.62f * Mathf.Pow(1f - u, 0.75f) * (0.55f + 0.45f * Mathf.Exp(-u * 6f)) + 0.012f; return new Vector3(0f, 0.05f + 3.1f * Mathf.Pow(u, 0.9f) - 0.7f * u * u * u, -2.2f - 3.6f * Mathf.Pow(u, 1.35f) - c * v); }, f, 0.06f);
            Sheet(m, 10, 4, (u, v) => { float c = 0.4f * Mathf.Pow(1f - u, 0.8f) + 0.01f; return new Vector3(0f, -0.62f * u, -2.2f - 0.35f * u * u - c * v); }, f, 0.05f);
            Sheet(m, 18, 5, (u, v) => { float c = 0.75f * Mathf.Pow(1f - u, 0.65f) + 0.02f; return spine(0.55f) + new Vector3(0f, 0.5f + 1.05f * u, 0.35f - 0.75f * Mathf.Pow(u, 1.4f) - c * v); }, f, 0.07f);
            Sheet(m, 8, 3, (u, v) => { float c = 0.26f * (1f - u) + 0.01f; return spine(0.2f) + new Vector3(0f, 0.2f + 0.22f * u, -0.16f * u - c * v); }, f, 0.03f);
            foreach (float s in new[] { -1f, 1f }) { float sd = s; Sheet(m, 22, 5, (u, v) => { float c = 0.66f * Mathf.Pow(1f - u, 0.65f) + 0.015f; return spine(0.68f) + new Vector3(sd * (0.3f + 1.95f * u), -0.26f - 0.5f * u + 0.1f * u * u, 0.15f - 1.1f * Mathf.Pow(u, 1.5f) - c * v); }, f, 0.06f); Sheet(m, 8, 3, (u, v) => spine(0.3f) + new Vector3(sd * (0.18f + 0.5f * u), -0.28f - 0.15f * u, -0.3f * u - 0.3f * (1f - 0.9f * u) * v), f, 0.04f); }
            Part(go.transform, "Body", m.ToMesh("Thresher"), Hide("ThresherSkin", new Color(0.03f, 0.025f, 0.1f), new Color(0.3f, 0.26f, 0.5f), new Color(1.2f, 0.32f, 0.2f), new Color(0.5f, 0.3f, 1.3f), 1.5f, 0.022f, 0.5f, new Vector2(30f, 50f), 0.2f));
            var g = new MeshBuilder(1); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 5; i++) { float t = 0.735f + i * 0.018f; Vector2 r = rad(t); System.Func<float, Vector3> p = a => spine(t) + new Vector3(s * Mathf.Cos(a) * r.x * 1.015f, Mathf.Sin(a) * r.y * 1.015f, -0.06f * Mathf.Cos(a * 2f)); for (int k = 0; k < 5; k++) Limb(g, 0, p(-0.5f + k * 0.2f), p(-0.3f + k * 0.2f), 0.012f, 0.012f, 4, false); } PropLook.Child(go.transform, "Gills", g.ToMesh("Gills"), PropLook.Shared(new Color(1f, 0.28f, 0.16f), 1f, 0.3f));
            return go;
        }
    }
}
