// SakuraForge, the forms, fifth round (scratch): boats with a shape no other skin has; no sail, fan, pole, hanging lantern or gold edge.
//   wheel   the flower wheels of old Japanese painting, half in the water, drive a smooth closed boat (III: four wheels, the back pair huge)
//   petal   the whole boat is one fallen petal, its base curling up over the stern (III: three petals, nested)
using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace StarlitTides.EditorTools
{
    public static partial class WayfarerForge
    {
        static void Glimmer(Sk k, Vector3 p) { k.lamps.Add(new Vector4(p.x, p.y, p.z, 0.004f)); }   // the boat's light without a lantern
        static void Wheel(Sk k, Vector3 c, float side, float R, float tilt, float roll, bool rich)
        {
            Vector3 n = new Vector3(side * Mathf.Cos(tilt), Mathf.Sin(tilt), -0.42f).normalized, a = Vector3.Cross(Vector3.Cross(n, Vector3.forward), n).normalized, b = Vector3.Cross(n, a).normalized; if (b.y < 0) b = -b;
            Vector3 At(float ang, float r, float h) => c + (b * Mathf.Cos(ang) + a * Mathf.Sin(ang)) * r + n * h;
            void Ring(string m, float r, float w, float h) { Tube(k.mb[m], u => At(u * 6.2832f, r, h), u => w, 72, 9, 1f); }
            // the great flower of the wheel: five petals, and on the last form five more behind them
            for (int layer = 0; layer < (rich ? 2 : 1); layer++) for (int i = 0; i < 5; i++)
            {
                float q = roll + (i + 0.5f * layer) * 1.25664f, L = R * (layer == 0 ? 0.86f : 0.94f), h0 = layer == 0 ? 0.05f : -0.02f; Vector3 P(float s, float t) { float th = Mathf.Lerp(-37f, 37f, s); Vector3 p = PetalAt(th, t, L, 37f); float ang = q + Mathf.Atan2(p.x, p.y), r = new Vector2(p.x, p.y).magnitude; return At(ang, r, h0 * R + R * (0.20f * t * t - 0.09f * Mathf.Abs(2f * s - 1f) * t)); }
                Skin(k, k.mb["mon"], k.mb["mon"], P, 24, 12, (s, t) => new Vector2(s, 0.10f + 0.90f * t), 0.022f, null, n); Tube(k.mb["rosy"], u => P(u, 1f), u => 0.011f, 46, 6, 1f);
            }
            // the wheel itself: felloe, inner ring, spokes, a domed hub ringed with stamens
            Ring("trim", R * 0.97f, 0.040f, 0f); Ring("rosy", R * 0.97f, 0.020f, 0.044f); Ring("trim", R * 0.42f, 0.022f, 0.02f); for (int i = 0; i < 15; i++) { float q = roll + i * 0.418879f; Tube(k.mb["trim"], u => At(q, Mathf.Lerp(0.10f * R, 0.97f * R, u), 0f), u => 0.016f, 2, 7, 1f); }
            Sphere(k.mb["rosy"], c + n * 0.10f * R, 0.13f * R, 18, 12, 1f); for (int i = 0; i < 20; i++) { float q = i * 0.31416f, r = R * (i % 2 == 0 ? 0.30f : 0.23f); Tube(k.mb["stamen"], u => At(q, Mathf.Lerp(0.08f * R, r, u), R * (0.12f + 0.16f * Mathf.Sin(u * 1.9f))), u => 0.007f, 6, 5, 1f); Sphere(k.mb["anther"], At(q, r, R * 0.275f), 0.020f * R + 0.004f, 8, 6); }
            // paddles are small petals standing round the rim
            int pc = rich ? 20 : 15; for (int i = 0; i < pc; i++) { float q = roll + i * 6.2832f / pc; Vector3 o = (At(q, 1f, 0f) - c).normalized, t = Vector3.Cross(n, o); Vector3 P(float s, float v) { Vector3 p = PetalAt(Mathf.Lerp(-40f, 40f, s), v, R * 0.27f, 40f); return c + o * (R * 0.95f + p.y * 0.92f) + n * (p.x * 1.05f) + t * (0.10f * R * v * v); } Skin(k, k.mb["petal"], k.mb["petal"], P, 10, 6, (s, v) => new Vector2(s, 0.35f + 0.65f * v), 0.014f, null, t); }
            if (rich) for (int i = 0; i < 30; i++) { float q = i * 0.20944f; Bloom(k.mb["bloom"], At(q, R * 0.97f, 0.075f), n, q * 3f, 0.095f, i % 3 == 0 ? 1 : 0, n, 0.2f); }
        }
        static void WheelBoat(Sk k, bool three)
        {
            float z0 = three ? -1.40f : -1.22f, z1 = three ? 1.52f : 1.34f, wide = three ? 0.50f : 0.47f; const float ex = 0.55f, ey = 2.0f; Func<float, Sec> prof = u => { float e = 2f * u - 1f, a = Mathf.Abs(e); return new Sec(wide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, e > 0 ? 2.1f : 2.6f)), 0.60f), 0.50f + (e > 0 ? 0.12f : 0.22f) * Mathf.Pow(a, 2.6f), -0.16f + 0.46f * Mathf.Pow(a, 2.8f)); };
            var H = SkHull(k, "inlay", "deck", "trim", 0.016f, z0, z1, prof, ex, ey, u => (u > 0.5f ? 0.16f : -0.12f) * Mathf.Pow(2f * u - 1f, 2f)); SkDeck(k, "deck", prof, z0, z1, ex, ey, 0.26f, 0.12f, 0.88f);
            // closed like a smooth shell: two domed covers with an oval cockpit between
            Vector3 Top(float u, float x) { Vector3 L = H(u, -1f), R = H(u, 1f), c = Vector3.Lerp(L, R, 0.5f + 0.5f * x); c.y += 0.30f * Mathf.Pow(Mathf.Clamp01(R.x / wide), 0.9f) * (1f - Mathf.Pow(Mathf.Abs(x), 2.4f)); return c; }
            foreach (int e in new[] { 0, 1 }) { float Edge(float x) => e == 0 ? 0.30f + 0.10f * x * x : 0.58f - 0.10f * x * x; float U(float a, float x) => e == 0 ? Mathf.Lerp(0.004f, Edge(x), Even(a)) : Mathf.Lerp(Edge(x), 0.996f, Even(a)); Skin(k, k.mb["top"], k.mb["trim"], (a, b) => Top(U(a, 2f * b - 1f), 2f * b - 1f), 40, 28, (a, b) => new Vector2(U(a, 2f * b - 1f), b), 0.030f, null, Vector3.up); Tube(k.mb["rosy"], v => Top(Edge(2f * v - 1f), 2f * v - 1f) + Vector3.up * 0.004f, v => 0.024f, 50, 9, 1f); }
            float y = three ? 0.50f : 0.46f; foreach (float s in new[] { -1f, 1f })
            {
                float S = s; float R = three ? 1.02f : 0.78f, zc = three ? -0.62f : -0.22f, x = wide + (three ? 0.62f : 0.50f), tilt = 0.62f; Wheel(k, new Vector3(s * x, y + 0.02f, zc), s, R, tilt, 0.2f * s, three); Tube(k.mb["trim"], u => Bez(new Vector3(S * wide * 0.8f, 0.46f, zc), new Vector3(S * (wide + 0.1f), 0.44f, zc), new Vector3(S * (x - 0.16f), y - 0.12f, zc), new Vector3(S * x, y + 0.02f, zc), u), u => 0.052f, 14, 12, 1f);
                if (three) { float zf = 0.82f, xf = 0.80f; Wheel(k, new Vector3(s * xf, 0.36f, zf), s, 0.52f, tilt, 0.5f * s, false); Tube(k.mb["trim"], u => Vector3.Lerp(new Vector3(S * 0.30f, 0.40f, zf), new Vector3(S * xf, 0.36f, zf), u), u => 0.038f, 4, 10, 1f); }
            }
            Glimmer(k, new Vector3(0f, 0.75f, 0.0f)); k.lights.Add((new Vector3(0f, 0.9f, -0.2f), new Color(1f, 0.78f, 0.80f), 1.8f, 3f)); k.air = 14; k.airAt = q => new Vector3(q.R(-0.9f, 0.9f), q.R(0.6f, 1.2f), q.R(-1.2f, 0.7f));
        }

        static Func<float, float, Vector3> GreatPetal(Sk k, Vector3[] line, Func<float, float> wide, Func<float, float> cup, Vector3 lean, float notch, float thick)
        {   // v 0 at the base of the petal (the bow), 1 at the notched tip, which stands up over the stern
            Vector3 F(float a, float v)
            {
                float x = 2f * a - 1f, vv = v * (1f - notch * Mathf.Exp(-x * x / 0.045f) * Mathf.Pow(v, 6f) - 0.13f * Mathf.Pow(Mathf.Abs(x), 5f) * Mathf.Pow(v, 5f)); Vector3 c = Spline(line, vv), d = (Spline(line, Mathf.Min(1f, vv + 0.01f)) - Spline(line, Mathf.Max(0f, vv - 0.01f))).normalized, s = Vector3.Cross(Vector3.up, d); s = s.sqrMagnitude < 0.02f ? Vector3.right : s.normalized; if (s.x < 0) s = -s; s = (Vector3.right + lean * 0.0f).normalized; Vector3 n = Vector3.Cross(s, d).normalized; float w = wide(vv), th = x * cup(vv), r = w / Mathf.Max(0.05f, cup(vv)); float roll = 0.05f * Mathf.Pow(Mathf.Abs(x), 8f) * w; return c + s * (Mathf.Sin(th) * r + Mathf.Sign(x) * roll) + n * ((1f - Mathf.Cos(th)) * r + 0.012f * Mathf.Sin(vv * 17f + x * 2f) * Mathf.Abs(x)) + lean * (v < 0.5f ? Mathf.Pow(1f - 2f * v, 1.6f) : 0f);
            }
            Skin(k, k.mb["great"], k.mb["great"], F, 40, 90, (a, v) => new Vector2(a, v), thick, null, Vector3.up); foreach (float e in new[] { 0f, 1f }) { float E = e; Tube(k.mb["edge"], u => F(E, u), u => thick * 0.62f, 100, 8, 1f); Tube(k.mb["edge"], u => F(u, E), u => thick * 0.62f, 60, 8, 1f); } return F;
        }
        static void PetalBoat(Sk k, bool three)
        {
            float L = three ? 1.12f : 1f; Vector3[] line = { new Vector3(0f, 0.96f, 1.70f * L), new Vector3(0f, 0.46f, 1.40f * L), new Vector3(0f, 0.04f, 0.80f), new Vector3(0f, -0.14f, 0.05f), new Vector3(0f, -0.04f, -0.70f), new Vector3(0f, 0.42f, -1.22f), new Vector3(0f, 1.02f * L, -1.42f), new Vector3(0f, 1.60f * L, -1.44f), new Vector3(0f, 1.98f * L, -1.62f) };
            float W(float v) => (three ? 0.92f : 0.84f) * Mathf.Pow(Mathf.Max(0.0004f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.012f + 0.70f * Mathf.Pow(v, 0.86f)))), 0.72f); float C(float v) => Mathf.Lerp(1.22f, 0.42f, Mathf.SmoothStep(0f, 1f, (v - 0.42f) / 0.5f)); var F = GreatPetal(k, line, W, C, Vector3.zero, 0.10f, 0.036f);
            var mv = new List<Vector3>(); var mt = new List<int>(); for (int i = 0; i <= 26; i++) { float v = Mathf.Lerp(0.05f, 0.58f, i / 26f); Vector3 l = F(0.05f, v), r = F(0.95f, v); int b = mv.Count; mv.Add(l); mv.Add(r); if (i > 0) mt.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 }); } s_mask = new Mesh { name = "sea mask" }; s_mask.SetVertices(mv); s_mask.SetTriangles(mt, 0); s_mask.RecalculateNormals(); s_mask.RecalculateBounds();
            if (three) foreach (float s in new[] { -1f, 1f })
            {   // two more petals nest under the first and open to the sides
                float S = s; Vector3[] q = { new Vector3(S * 0.62f, 0.62f, 1.10f), new Vector3(S * 0.62f, 0.24f, 0.74f), new Vector3(S * 0.60f, 0.0f, 0.20f), new Vector3(S * 0.66f, 0.0f, -0.40f), new Vector3(S * 0.80f, 0.34f, -0.90f), new Vector3(S * 1.00f, 0.86f, -1.14f), new Vector3(S * 1.20f, 1.34f, -1.26f), new Vector3(S * 1.42f, 1.70f, -1.46f) }; GreatPetal(k, q, v => 0.66f * W(v), v => C(v) * 0.86f, Vector3.zero, 0.10f, 0.032f);
            }
            // the heart of the flower rises inside the curl and is the boat's light
            int n = three ? 17 : 11; Vector3 o = new Vector3(0f, 0.16f, -1.02f); for (int i = 0; i < n; i++) { float g = (i / (n - 1f) - 0.5f) * 2f, h = (0.62f + 0.24f * Mathf.Cos(i * 2.4f)) * (three ? 1.15f : 1f); Vector3 e = o + new Vector3(g * 0.50f, h * (1f - 0.25f * g * g), 0.44f + 0.12f * Mathf.Sin(i * 1.7f)); Tube(k.mb["stamen"], u => Bez(o, o + new Vector3(g * 0.10f, h * 0.55f, 0.02f), Vector3.Lerp(o, e, 0.8f) + Vector3.up * 0.14f, e, u), u => 0.013f - 0.005f * u, 18, 7, 1f); Sphere(k.mb["anther"], e, 0.034f, 12, 9, 0.8f); }
            Fallen(k, (a, b) => F(Mathf.Lerp(0.30f, 0.70f, b), Mathf.Lerp(0.16f, 0.52f, a)), 34, 0.05f); Glimmer(k, o + new Vector3(0f, 0.75f, 0.5f)); k.lights.Add((o + new Vector3(0f, 0.8f, 0.45f), new Color(1f, 0.76f, 0.60f), 1.6f, 2.6f)); k.air = 14; k.airAt = q => new Vector3(q.R(-0.9f, 0.9f), q.R(0.6f, 1.3f), q.R(-1.2f, 0.7f));
        }
    }
}
