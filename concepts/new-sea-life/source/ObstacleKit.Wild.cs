// New sea life and traps, one creature and one trap per zone (design models).
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        static Color M(float fin, float wave, float glow, float phase = 0f) { return new Color(fin, wave, glow, phase); }

        // A body swept along a curve. t: 0 tail .. 1 snout. radius = (half width, half height).
        static void Loft(WildMesh m, int seg, int sides, System.Func<float, Vector3> spine, System.Func<float, Vector2> radius, System.Func<float, float, Color> mask)
        {
            int start = m.verts.Count, tri = m.tris.Count;
            var centres = new Vector3[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                Vector3 c = spine(t), d = (spine(Mathf.Min(1f, t + 0.01f)) - spine(Mathf.Max(0f, t - 0.01f))).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, d); right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
                Vector3 up = Vector3.Cross(d, right);
                Vector2 r = radius(t); centres[i] = c;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    m.Add(c + right * (Mathf.Cos(a) * r.x) + up * (Mathf.Sin(a) * r.y), mask(t, a), new Vector2(k / (float)sides, t));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                    int[] f = { a, c, b, b, c, d };
                    for (int q = 0; q < 6; q += 3)
                    {
                        Vector3 p0 = m.verts[f[q]], p1 = m.verts[f[q + 1]], p2 = m.verts[f[q + 2]];
                        Vector3 mid = (p0 + p1 + p2) / 3f, cc = (centres[i] + centres[i + 1]) * 0.5f;
                        bool ok = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), mid - cc) >= 0f;
                        m.tris.Add(f[q]); m.tris.Add(ok ? f[q + 1] : f[q + 2]); m.tris.Add(ok ? f[q + 2] : f[q + 1]);
                    }
                }
        }

        // A thin two-sided sheet from f(u along, v across); the outer edge (u = 1) can glow.
        static void Sheet(WildMesh m, int nu, int nv, System.Func<float, float, Vector3> f, System.Func<float, float, Color> mask, float thick)
        {
            Vector3 c = f(0.5f, 0.5f), n = Vector3.Cross(f(0.6f, 0.5f) - c, f(0.5f, 0.6f) - c).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                m.Grid(nu, nv, (u, v) => (f(u, v) + n * (side * thick * (1f - u * 0.8f)), mask(u, v), new Vector2(0.5f + 0.5f * u, v)), c - n * (side * 50f));
            }
        }

        static Material Skin(string key, Color back, Color belly, Color glow, Color rim, float spots, float stripes, float edge, float seams = 0f)
        {
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Shader.Find("StarlitTides/SeaCreature")) { name = key };
            m.SetColor("_BackColor", back); m.SetColor("_BellyColor", belly); m.SetColor("_GlowColor", glow); m.SetColor("_RimColor", rim);
            m.SetFloat("_SpotStrength", spots); m.SetFloat("_StripeStrength", stripes); m.SetFloat("_EdgeGlow", edge); m.SetFloat("_SeamStrength", seams);
            m.SetFloat("_SpecStrength", 1.8f); m.SetFloat("_Gloss", 150f); m.SetFloat("_Iridescence", 0.35f);
            m.SetFloat("_FinLift", 0.12f); m.SetFloat("_FinSweep", 0.03f); m.SetFloat("_SwimAmount", 0.05f); m.SetVector("_SwimAxis", new Vector4(1, 0, 0, 0));
            materials[key] = m;
            return m;
        }

        static void Ball(Transform p, string n, Vector3 at, float r, Material m) { Part(p, n, Cached("WildBall", () => { var b = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 90f }; ProcMesh.Icosphere(b, 0, Vector3.zero, 1f, 2, 1, 0f, Vector3.one); return b.ToMesh("Ball"); }), m).transform.localScale = Vector3.one * r; p.GetChild(p.childCount - 1).localPosition = at; }
        public static Mesh BallMesh { get { return Cached("WildOrb", () => { var b = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 90f }; ProcMesh.Icosphere(b, 0, Vector3.zero, 0.5f, 2, 1, 0f, Vector3.one); return b.ToMesh("Orb Ball"); }); } }
        static Material Black { get { return Stone("WildBlack", new Color(0.01f, 0.01f, 0.02f), NoAccent); } }
        static void Eye(Transform p, Vector3 at, Vector3 look, float r, Color iris)
        {
            Ball(p, "Eye", at, r, Lamp("WildEye" + iris, iris * 0.6f, iris));
            Ball(p, "Pupil", at + look.normalized * r * 0.45f, r * 0.72f, Black);
        }
        static void Cone(MeshBuilder mb, int sub, Vector3 at, Vector3 dir, float r, float h, int sides = 5)
        {
            mb.Transform = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, dir.normalized), Vector3.one);
            mb.Cylinder(sub, Vector3.zero, r, 0f, h, sides, false); mb.Transform = Matrix4x4.identity;
        }
        static readonly Color Coral = new Color(1.15f, 0.12f, 0.06f);

        // ================================================================== creatures (head toward +Z)

        // Lantern Bay: a gull that races you for the lights. 'flap' lifts the wings.
        public static GameObject Gull(float flap, bool carries)
        {
            GameObject go = Prop("Gull"); if (go == null) return null;
            var m = new WildMesh();
            Loft(m, 26, 14, t => new Vector3(0f, 0.1f * Mathf.Sin(t * 2.6f), -0.75f + 1.5f * t),
                 t => { float r = 0.26f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f))), 0.7f); if (t > 0.76f) r = Mathf.Max(r, 0.155f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.87f) / 0.13f, 2f)))); return new Vector2(Mathf.Max(r, 0.004f), Mathf.Max(r, 0.004f)); }, (t, a) => M(0, 0, 0.2f));
            Sheet(m, 4, 4, (u, v) => new Vector3((v - 0.5f) * (0.2f + 0.55f * u), 0.05f, -0.6f - 0.5f * u), (u, v) => M(0, 0, 0.2f), 0.015f);
            foreach (float s in new[] { -1f, 1f })
                Sheet(m, 14, 4, (u, v) =>
                {
                    float x = 0.15f + 1.75f * u, bend = u < 0.42f ? u / 0.42f : 1f - (u - 0.42f) / 0.58f * 0.85f;
                    float chord = Mathf.Lerp(0.66f, 0.07f, Mathf.Pow(u, 2.2f));
                    return new Vector3(s * x, 0.14f + flap * 0.5f * bend + (flap < 0f ? -0.2f * u : 0f), 0.24f + 0.2f * bend - u * u * 0.75f - v * chord);
                }, (u, v) => M(0, 0, 0f), 0.045f);
            Part(go.transform, "Body", m.ToMesh("Gull"), Skin("WildGull", new Color(0.62f, 0.66f, 0.76f), new Color(1f, 0.97f, 0.92f), new Color(1.2f, 0.8f, 0.4f), new Color(0.8f, 0.55f, 0.35f), 0f, 0f, 0.5f));
            var mb = new MeshBuilder(1) { SmoothGroup = 1 };
            Cone(mb, 0, new Vector3(0f, 0.08f, 0.68f), new Vector3(0f, -0.18f, 1f), 0.06f, 0.3f, 6);
            Limb(mb, 0, new Vector3(-0.07f, -0.12f, -0.1f), new Vector3(-0.07f, -0.42f, 0.02f), 0.02f, 0.02f, 5);
            Limb(mb, 0, new Vector3(0.07f, -0.12f, -0.1f), new Vector3(0.07f, -0.42f, 0.02f), 0.02f, 0.02f, 5);
            Part(go.transform, "Beak", mb.ToMesh("Beak"), Lamp("WildBeak", new Color(1f, 0.6f, 0.15f), new Color(0.6f, 0.28f, 0.04f)));
            foreach (float s in new[] { -1f, 1f }) Ball(go.transform, "Eye", new Vector3(s * 0.115f, 0.14f, 0.62f), 0.032f, Black);
            if (carries) PropLook.Child(go.transform, "Light", BallMesh, PropLook.Shared(new Color(1f, 0.45f, 0.08f), 0.8f, 0.8f)).transform.SetLocalPositionAndRotation(new Vector3(0f, -0.62f, 0.04f), Quaternion.identity); if (carries) go.transform.Find("Light").localScale = Vector3.one * 0.4f;
            return go;
        }

        // Glow Reef: a puffer. 'puff' 0 = a little fish, 1 = a spiked ball.
        public static GameObject Puffer(float puff)
        {
            GameObject go = Prop("Puffer"); if (go == null) return null;
            float w = Mathf.Lerp(0.42f, 1.3f, puff), h = Mathf.Lerp(0.4f, 1.22f, puff), len = Mathf.Lerp(0.85f, 1.3f, puff);
            var m = new WildMesh();
            m.Ellipsoid(Vector3.zero, new Vector3(w, len, h), Quaternion.Euler(90f, 0f, 0f), 26, 30, p => M(0, 0, p.y > -0.1f ? 1f : 0f), -90f, 90f, p => new Vector2(0.5f + 0.6f * Mathf.Atan2(p.y, p.x) / 6.283f, p.z / len * 0.5f + 0.5f));
            Loft(m, 6, 10, t => new Vector3(0f, 0.05f, -len * 0.9f - 0.5f + 0.55f * t), t => new Vector2(Mathf.Lerp(0.08f, 0.3f, t), Mathf.Lerp(0.12f, 0.32f, t)), (t, a) => M(0, 0, 0.4f));
            Sheet(m, 6, 5, (u, v) => new Vector3(0f, 0.05f + (v - 0.5f) * (0.25f + 0.85f * u), -len * 0.9f - 0.42f - 0.55f * u), (u, v) => M(0, 0, 1f), 0.02f);
            foreach (float s in new[] { -1f, 1f }) Sheet(m, 6, 5, (u, v) => new Vector3(s * (w * 0.9f + 0.6f * u), 0f + (v - 0.5f) * (0.25f + 0.5f * u), 0.15f - 0.3f * u), (u, v) => M(u * 0.4f, 0, 1f), 0.02f);
            Sheet(m, 5, 4, (u, v) => new Vector3(0f, h * 0.93f + 0.4f * u, -0.35f - 0.45f * v - 0.2f * u), (u, v) => M(0, 0, 1f), 0.02f);
            Material skin = Skin("WildPuffer", new Color(1.9f, 1.05f, 0.24f), new Color(1.2f, 1.05f, 0.85f), new Color(0.1f, 0.95f, 0.85f), new Color(0.7f, 0.32f, 0.1f), 1.1f, 0f, 0.8f);
            skin.SetVector("_SpotScale", new Vector4(14f, 9f, 0, 0)); skin.SetFloat("_SpotDensity", 0.6f); skin.SetFloat("_Wrap", 0.95f);
            Part(go.transform, "Body", m.ToMesh("Puffer"), skin);
            var mb = new MeshBuilder(2) { SmoothGroup = 1, SmoothAngle = 80f };
            int n = 90;
            for (int i = 0; i < n; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / n, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                Vector3 d = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, y);
                if (d.z > 0.8f || d.z < -0.9f) continue;
                Vector3 at = Vector3.Scale(d, new Vector3(w, h, len)) * 0.97f, nrm = new Vector3(d.x / w, d.y / h, d.z / len).normalized;
                float sl = Mathf.Lerp(0.05f, 0.5f, puff);
                if (puff < 0.5f) nrm = (nrm * 0.4f + Vector3.back).normalized;
                Cone(mb, 0, at, nrm, 0.075f * Mathf.Lerp(0.5f, 1f, puff), sl); Cone(mb, 1, at + nrm * sl * 0.62f, nrm, 0.03f, sl * 0.42f);
            }
            Part(go.transform, "Spines", mb.ToMesh("Spines"), Stone("WildSpine", new Color(0.98f, 0.86f, 0.62f), NoAccent, new Color(0.15f, 0.08f, 0.03f)), Lamp("WildSpineTip", new Color(1f, 0.3f, 0.2f), Coral));
            foreach (float s in new[] { -1f, 1f }) { Vector3 e = Vector3.Scale(new Vector3(s * 0.52f, 0.42f, 0.75f), new Vector3(w, h, len)); Eye(go.transform, e, new Vector3(s * 0.35f, 0.1f, 1f), 0.22f, new Color(1f, 0.95f, 0.8f)); }
            var lip = PropMeshes.MakeRing(0.13f, 0.055f, 16, 8);
            Transform l = Part(go.transform, "Lips", lip, Stone("WildLip", new Color(0.95f, 0.45f, 0.4f), NoAccent)).transform; l.localPosition = new Vector3(0f, -0.02f, len * 0.985f); l.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return go;
        }

        // Sunset Channel: a flying fish on spread wings.
        public static GameObject FlyingFish()
        {
            GameObject go = Prop("Flying Fish"); if (go == null) return null;
            Mesh mesh = Cached("WildFlyingFish", () =>
            {
                var m = new WildMesh();
                Loft(m, 22, 12, t => new Vector3(0f, 0f, -0.7f + 1.4f * t), t => { float r = 0.17f * Mathf.Pow(Mathf.Max(0.0004f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f))), 0.75f); return new Vector2(r * 0.8f, r); }, (t, a) => M(0, 0, 1f));
                foreach (float s in new[] { -1f, 1f })
                {
                    Sheet(m, 10, 8, (u, v) => { float fan = Mathf.Lerp(18f, 78f, v) * Mathf.Deg2Rad, r = 1.05f * u * (1f - 0.25f * v); return new Vector3(s * (0.1f + Mathf.Cos(fan) * r), 0.06f + 0.2f * u, 0.32f - Mathf.Sin(fan) * r); }, (u, v) => M(u * 0.3f, 0, 1f), 0.012f);
                    Sheet(m, 6, 5, (u, v) => { float fan = Mathf.Lerp(30f, 80f, v) * Mathf.Deg2Rad, r = 0.42f * u; return new Vector3(s * (0.06f + Mathf.Cos(fan) * r), 0.03f, -0.3f - Mathf.Sin(fan) * r); }, (u, v) => M(0, 0, 1f), 0.01f);
                }
                Sheet(m, 6, 4, (u, v) => new Vector3(0f, (0.05f + 0.34f * u) * (v * 2f - 1f) - 0.06f * u, -0.64f - 0.4f * u * Mathf.Abs(v * 2f - 1f)), (u, v) => M(0, 0, 1f), 0.012f);
                return m.ToMesh("Flying Fish");
            });
            Material skin = Skin("WildFlyer", new Color(0.12f, 0.2f, 0.55f), new Color(0.95f, 0.85f, 0.85f), new Color(1.3f, 0.5f, 0.12f), new Color(0.7f, 0.3f, 0.3f), 0.3f, 0.7f, 0.9f);
            Part(go.transform, "Body", mesh, skin);
            foreach (float s in new[] { -1f, 1f }) Eye(go.transform, new Vector3(s * 0.1f, 0.04f, 0.52f), new Vector3(s, 0f, 0.2f), 0.045f, new Color(1.2f, 0.9f, 0.5f));
            return go;
        }

        // Orca Strait: a leopard seal, long jaws open. 'arch' bends it into a lunge.
        public static GameObject LeopardSeal(float jaw)
        {
            GameObject go = Prop("Leopard Seal"); if (go == null) return null;
            System.Func<float, Vector3> spine = t => new Vector3(0f, -0.9f * Mathf.Pow(1f - t, 1.6f) + 0.25f * Mathf.Sin(t * Mathf.PI), -2.3f + 3.7f * t);
            var m = new WildMesh();
            Loft(m, 40, 22, spine, t =>
            {
                float b = 0.56f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(t * 0.97f + 0.02f), 0.95f))), 0.8f);
                float neck = 0.3f; if (t > 0.7f) b = Mathf.Lerp(b, neck, Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.18f)); if (t > 0.97f) b *= Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.97f) / 0.031f, 2f)));
                return new Vector2(Mathf.Max(b, 0.02f), Mathf.Max(b * 0.92f, 0.02f));
            }, (t, a) => M(0, 0, 0.8f));
            foreach (float s in new[] { -1f, 1f })
            {
                Sheet(m, 8, 5, (u, v) => new Vector3(s * (0.42f + 0.95f * u), -0.2f - 0.45f * u, 0.15f - 0.5f * u - v * Mathf.Lerp(0.5f, 0.16f, u)), (u, v) => M(0, 0, 0.3f), 0.05f);
                Sheet(m, 6, 4, (u, v) => new Vector3(s * (0.04f + 0.42f * u), -0.9f, -2.2f - 0.55f * u - v * 0.18f), (u, v) => M(0, 0, 0.3f), 0.03f);
            }
            Material skin = Skin("WildSeal", new Color(0.42f, 0.47f, 0.58f), new Color(1f, 1f, 1.02f), new Color(0.35f, 1.3f, 2.2f), new Color(0.35f, 0.75f, 1.3f), 1f, 0f, 0.2f);
            skin.SetVector("_SpotScale", new Vector4(22f, 26f, 0, 0)); skin.SetFloat("_SpotDensity", 0.42f); skin.SetFloat("_Wrap", 0.95f); skin.SetFloat("_SwimAmount", 0f);
            Part(go.transform, "Body", m.ToMesh("Seal"), skin);
            Transform head = Child(go.transform, "Head").transform; head.localPosition = spine(0.97f) + new Vector3(0f, 0.03f, -0.05f);
            var up = new WildMesh();
            Loft(up, 20, 18, t => new Vector3(0f, 0.12f * (1f - t), -0.28f + 1.25f * t), t => { float r = t < 0.3f ? Mathf.Lerp(0.2f, 0.36f, Mathf.Sin(t / 0.3f * 1.57f)) : Mathf.Lerp(0.36f, 0.2f, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.45f)); if (t > 0.88f) r *= Mathf.Sqrt(Mathf.Max(0.002f, 1f - Mathf.Pow((t - 0.88f) / 0.121f, 2f))); return new Vector2(r, r * 0.72f); }, (t, a) => M(0, 0, 0.5f));
            Transform upper = Child(head, "Upper").transform; upper.localRotation = Quaternion.Euler(-jaw * 0.45f, 0f, 0f); Part(upper, "Skull", up.ToMesh("Seal Skull"), skin);
            var lo = new WildMesh();
            Loft(lo, 14, 16, t => new Vector3(0f, -0.14f, -0.15f + 1.05f * t), t => { float r = Mathf.Lerp(0.29f, 0.15f, t); if (t > 0.86f) r *= Mathf.Sqrt(Mathf.Max(0.002f, 1f - Mathf.Pow((t - 0.86f) / 0.141f, 2f))); return new Vector2(r, r * 0.45f); }, (t, a) => M(0, 0, 0f));
            Transform lower = Child(head, "Lower").transform; lower.localRotation = Quaternion.Euler(jaw * 0.6f, 0f, 0f); Part(lower, "Jaw", lo.ToMesh("Seal Jaw"), skin);
            var g = new WildMesh(); g.Ellipsoid(new Vector3(0f, -0.06f, 0.25f), new Vector3(0.2f, 0.09f, 0.55f), Quaternion.identity, 8, 12, p => M(0, 0, 0));
            Part(lower, "Tongue", g.ToMesh("Tongue"), Lamp("WildTongue", new Color(0.75f, 0.2f, 0.25f), new Color(0.35f, 0.05f, 0.06f)));
            var teethU = new MeshBuilder(1); var teethL = new MeshBuilder(1);
            for (int i = 0; i < 6; i++) foreach (float s in new[] { -1f, 1f })
            {
                float z = 0.86f - i * 0.12f, x = s * (0.085f + 0.022f * i), k = i == 1 ? 0.2f : 0.11f;
                Cone(teethU, 0, new Vector3(x, -0.1f, z), Vector3.down, 0.035f, k); Cone(teethL, 0, new Vector3(x * 0.85f, -0.08f, z - 0.1f), Vector3.up, 0.032f, k * 0.9f);
            }
            Material ivory = Lamp("WildTeeth", new Color(1f, 0.97f, 0.88f), new Color(0.35f, 0.33f, 0.28f));
            Part(upper, "Teeth", teethU.ToMesh("Teeth U"), ivory); Part(lower, "Teeth", teethL.ToMesh("Teeth L"), ivory);
            foreach (float s in new[] { -1f, 1f }) Eye(upper, new Vector3(s * 0.24f, 0.2f, 0.16f), new Vector3(s * 0.6f, 0.2f, 1f), 0.075f, new Color(0.7f, 1.9f, 2.3f));
            Ball(upper, "Nose", new Vector3(0f, 0.06f, 0.94f), 0.075f, Black);
            return go;
        }

        // Storm Reach: an electric eel swimming in humps, its head up.
        public static GameObject StormEel(float phase)
        {
            GameObject go = Prop("Storm Eel"); if (go == null) return null;
            System.Func<float, Vector3> spine = t => { float neck = Mathf.SmoothStep(0f, 1f, (t - 0.76f) / 0.2f); return new Vector3(0.55f * Mathf.Sin(t * 9f + phase) * (1f - t * 0.6f), Mathf.Lerp(-0.25f + 1.15f * Mathf.Sin(t * 15f + phase * 0.3f), 1.55f, neck), -5f + 6.6f * t); };
            var m = new WildMesh();
            Loft(m, 90, 16, spine, t => { float r = 0.42f * Mathf.Pow(Mathf.Clamp01(t * 1.6f + 0.02f), 0.6f); if (t > 0.93f) r *= Mathf.Sqrt(Mathf.Max(0.001f, 1f - Mathf.Pow((t - 0.93f) / 0.071f, 2f))); return new Vector2(r, r * 1.02f); }, (t, a) => M(0, 0, 1f));
            Sheet(m, 3, 70, (u, v) => { Vector3 p = spine(0.05f + v * 0.82f); float r = 0.4f * Mathf.Pow(Mathf.Clamp01((0.05f + v * 0.82f) * 1.6f), 0.6f); return p + Vector3.up * (r * 0.9f + (0.22f + 0.1f * Mathf.Sin(v * 90f)) * u * Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 1.05f))); }, (u, v) => M(0, 0, 1f), 0.02f);
            Material skin = Skin("WildEel", new Color(0.05f, 0.09f, 0.2f), new Color(0.75f, 0.6f, 0.25f), new Color(1.9f, 1.6f, 0.35f), new Color(0.3f, 0.7f, 1.6f), 0.4f, 1.8f, 1f);
            skin.SetFloat("_StripeWidth", 0.045f); skin.SetFloat("_SwimAmount", 0f);
            Part(go.transform, "Body", m.ToMesh("Eel"), skin);
            Vector3 h = spine(0.955f);
            foreach (float s in new[] { -1f, 1f }) Eye(go.transform, h + new Vector3(s * 0.3f, 0.18f, 0.02f), new Vector3(s, 0.1f, 0.8f), 0.1f, new Color(2.1f, 1.7f, 0.4f));
            var jaw = new WildMesh(); jaw.Ellipsoid(h + new Vector3(0f, -0.24f, 0.14f), new Vector3(0.3f, 0.12f, 0.36f), Quaternion.Euler(16f, 0f, 0f), 10, 14, p => M(0, 0, 0f)); Part(go.transform, "Jaw", jaw.ToMesh("Eel Jaw"), skin);
            return go;
        }

        /// <summary>A crackling bolt between two points.</summary>
        public static GameObject Bolt(Vector3 a, Vector3 b, Color c, float width, int seed, float jag = 0.6f)
        {
            GameObject go = Prop("Bolt"); if (go == null) return null;
            var rng = new System.Random(seed); var core = new MeshBuilder(1); var aura = new MeshBuilder(1);
            int n = 20; Vector3 last = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n; Vector3 p = Vector3.Lerp(a, b, t) + (i < n ? new Vector3(0f, R(rng, -jag, jag), R(rng, -jag, jag)) : Vector3.zero);
                Limb(core, 0, last, p, width, width, 5, false); Limb(aura, 0, last, p, width * 2.6f, width * 2.6f, 7, false);
                if (i % 4 == 2) { Vector3 q = p + new Vector3(R(rng, -0.8f, 0.8f), R(rng, 0.3f, 1.2f), R(rng, -0.6f, 0.6f)); Limb(core, 0, p, q, width * 0.7f, width * 0.15f, 4, false); }
                last = p;
            }
            PropLook.Child(go.transform, "Core", core.ToMesh("Bolt"), PropLook.Shared(c, 1.4f, 0.4f));
            PropLook.Child(go.transform, "Aura", aura.ToMesh("Bolt Aura"), PropLook.Shared(c * 0.35f, 0.12f, 0.5f));
            return go;
        }

        // Aurora Deep: a firefly squid, 0.9 m, swimming mantle first.
        public static GameObject FireflySquid()
        {
            GameObject go = Prop("Firefly Squid"); if (go == null) return null;
            Mesh mesh = Cached("WildSquid", () =>
            {
                var m = new WildMesh();
                Loft(m, 20, 14, t => new Vector3(0f, 0f, -0.1f + 0.75f * t), t => { float r = 0.19f * Mathf.Pow(1f - t, 0.55f) + 0.004f; return new Vector2(r, r * 0.92f); }, (t, a) => M(0, 0, 1f));
                m.Ellipsoid(new Vector3(0f, 0f, -0.18f), new Vector3(0.15f, 0.13f, 0.15f), Quaternion.identity, 10, 14, p => M(0, 0, 0.6f));
                foreach (float s in new[] { -1f, 1f }) Sheet(m, 5, 6, (u, v) => new Vector3(s * (0.05f + 0.3f * u * Mathf.Sin(Mathf.PI * Mathf.Clamp(v, 0.02f, 0.98f))), 0.02f, 0.28f + 0.34f * v), (u, v) => M(u, 0, 1f), 0.012f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * 6.283f + 0.2f; float cx = Mathf.Cos(a), cy = Mathf.Sin(a), len = i % 4 == 1 ? 0.95f : 0.6f;
                    Loft(m, 10, 6, t => new Vector3(cx * (0.09f + 0.1f * Mathf.Sin((1f - t) * 2.4f)), cy * (0.08f + 0.08f * Mathf.Sin((1f - t) * 2.4f)), -0.25f - (1f - t) * len), t => Vector2.one * Mathf.Lerp(0.008f, 0.036f, t), (t, q) => M(0, 1f - t, 1f));
                }
                return m.ToMesh("Firefly Squid");
            });
            Material skin = Skin("WildSquid", new Color(0.75f, 0.18f, 0.5f), new Color(1f, 0.6f, 0.8f), new Color(0.15f, 0.9f, 1.6f), new Color(0.25f, 0.6f, 1.4f), 2.4f, 0.5f, 1.4f);
            skin.SetVector("_SpotScale", new Vector4(12f, 14f, 0, 0)); skin.SetFloat("_SpotDensity", 0.75f);
            Part(go.transform, "Body", mesh, skin);
            foreach (float s in new[] { -1f, 1f }) Eye(go.transform, new Vector3(s * 0.13f, 0.03f, -0.17f), new Vector3(s, 0.1f, 0f), 0.06f, new Color(0.6f, 1.9f, 2.4f));
            for (int i = 0; i < 3; i++) PropLook.Child(go.transform, "Tip", BallMesh, PropLook.Shared(new Color(0.1f, 0.7f, 1.3f), 1f, 0.8f)).transform.SetLocalPositionAndRotation(new Vector3((i - 1) * 0.16f, 0.04f, -1.0f - 0.18f * (i % 2)), Quaternion.identity);
            foreach (Transform c in go.transform) if (c.name == "Tip") c.localScale = Vector3.one * 0.13f;
            return go;
        }

        // Kraken Hollow: a gulper eel: a mouth 5 m wide on a whip of a body with a lure at its end.
        public static GameObject Gulper(float open)
        {
            GameObject go = Prop("Gulper"); if (go == null) return null;
            Material skin = Skin("WildGulper", new Color(0.09f, 0.05f, 0.15f), new Color(0.2f, 0.09f, 0.26f), new Color(1.2f, 0.2f, 0.9f), new Color(0.5f, 0.2f, 1.2f), 1.6f, 0f, 0f);
            skin.SetVector("_SpotScale", new Vector4(20f, 10f, 0, 0)); skin.SetFloat("_SwimAmount", 0f);
            Material gullet = Skin("WildGullet", new Color(0.24f, 0.03f, 0.13f), new Color(0.3f, 0.05f, 0.18f), new Color(1.5f, 0.2f, 0.8f), new Color(0.3f, 0.04f, 0.2f), 0f, 0f, 0f, 0.9f); gullet.SetFloat("_SeamScale", 9f);
            // The mouth: two half bowls hinged at the back, opening toward +Z.
            System.Func<bool, float, float, float, Vector3> bowl = (lower, u, v, k) =>
            {
                float a = Mathf.PI * u, deep = lower ? 1.7f : 1.15f, len = 3.6f * v;       // u: side to side, v: throat to lip
                float r = Mathf.Sin(Mathf.Clamp01(v * 0.62f + 0.1f) * Mathf.PI * 0.5f + 0.25f * v) * k;
                return new Vector3(-Mathf.Cos(a) * 2.3f * r, (lower ? -1f : 1f) * Mathf.Sin(a) * deep * r, len);
            };
            for (int half = 0; half < 2; half++)
            {
                bool lower = half == 0; Transform hinge = Child(go.transform, lower ? "Pouch" : "Lid").transform; hinge.localRotation = Quaternion.Euler((lower ? 14f : -30f) * open, 0f, 0f);
                var outer = new WildMesh(); outer.Grid(34, 16, (u, v) => (bowl(lower, u, v, 1.04f), M(0, 0, 1f), new Vector2(u, v)), new Vector3(0f, 0f, 2f)); Part(hinge, "Outer", outer.ToMesh("Gulper Outer"), skin);
                var inner = new WildMesh(); inner.Grid(34, 16, (u, v) => (bowl(lower, u, v, 1f), M(0, 0, Mathf.Clamp01(1.15f - v)), new Vector2(u, v)), new Vector3(0f, lower ? -60f : 60f, 2f)); 
                Part(hinge, "Inner", inner.ToMesh("Gulper Inner"), gullet);
                var lip = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f }; var teeth = new MeshBuilder(1);
                for (int i = 0; i < 34; i++) { Limb(lip, 0, bowl(lower, i / 34f, 1f, 1.02f), bowl(lower, (i + 1) / 34f, 1f, 1.02f), 0.11f, 0.11f, 8, false); if (i > 0 && i % 2 == 0) { Vector3 p = bowl(lower, i / 34f, 1f, 1f); Cone(teeth, 0, p, new Vector3(-p.x * 0.35f, lower ? 1f : -1f, 0.5f), 0.07f, 0.42f); } }
                Part(hinge, "Lip", lip.ToMesh("Lip"), Lamp("WildLipGlow", new Color(0.8f, 0.2f, 0.7f), new Color(0.75f, 0.06f, 0.5f)));
                Part(hinge, "Teeth", teeth.ToMesh("Teeth"), Lamp("WildTeeth2", new Color(0.95f, 0.9f, 1f), new Color(0.4f, 0.32f, 0.5f)));
                if (!lower) foreach (float s in new[] { -1f, 1f }) Eye(hinge, new Vector3(s * 0.75f, 1.12f, 3.15f), new Vector3(s * 0.3f, 0.35f, 1f), 0.24f, new Color(1.1f, 0.85f, 0.15f));
            }
            System.Func<float, Vector3> spine = t => { float s = 1f - t; return new Vector3(2.6f * Mathf.Sin(s * 5.2f), 0.2f + 1.7f * Mathf.Sin(s * 7f) + 3.4f * s * s, 0.45f - 9.5f * s); };
            var m = new WildMesh(); Loft(m, 90, 16, spine, t => Vector2.one * (0.09f + 0.95f * Mathf.Pow(t, 2f)), (t, a) => M(0, 0, 1f)); Part(go.transform, "Tail", m.ToMesh("Gulper Tail"), skin);
            Transform lure = PropLook.Child(go.transform, "Lure", BallMesh, PropLook.Shared(new Color(1.25f, 0.15f, 0.85f), 1f, 0.8f)).transform; lure.localPosition = spine(0f); lure.localScale = Vector3.one * 0.9f;
            return go;
        }

        // ================================================================== traps

        // Lantern Bay: a harbour chain between two mooring towers. 'raise' 0 = slack under water, 1 = taut.
        public static GameObject MooringChain(float half, float raise)
        {
            GameObject go = Prop("Mooring Chain"); if (go == null) return null;
            Mesh tower = Cached("WildMooring", () =>
            {
                var mb = new MeshBuilder(3) { SmoothGroup = 1, SmoothAngle = 40f };
                Lathe(mb, 0, new[] { new Vector2(0.2f, -1f), new Vector2(1.5f, -0.7f), new Vector2(1.6f, 0.1f), new Vector2(1.45f, 0.35f), new Vector2(0.6f, 0.5f) }, 20);
                mb.SmoothGroup = 2; Lathe(mb, 1, new[] { new Vector2(1.62f, -0.12f), new Vector2(1.72f, 0f), new Vector2(1.62f, 0.12f) }, 20);
                mb.SmoothGroup = 0; for (int i = 0; i < 4; i++) { float a = i * 1.5708f + 0.785f; Limb(mb, 2, new Vector3(Mathf.Cos(a) * 0.95f, 0.35f, Mathf.Sin(a) * 0.95f), new Vector3(Mathf.Cos(a) * 0.28f, 3.3f, Mathf.Sin(a) * 0.28f), 0.09f, 0.07f, 6); }
                for (int k = 0; k < 3; k++) { float y = 1.1f + k * 0.85f, r = Mathf.Lerp(0.8f, 0.35f, k / 2f); for (int i = 0; i < 4; i++) { float a = i * 1.5708f + 0.785f, b = a + 1.5708f; Limb(mb, 2, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(b) * r, y, Mathf.Sin(b) * r), 0.045f, 0.045f, 5); } }
                mb.SmoothGroup = 3; Lathe(mb, 0, new[] { new Vector2(0.45f, 3.3f), new Vector2(0.5f, 3.42f), new Vector2(0.1f, 3.45f) }, 12); Lathe(mb, 0, new[] { new Vector2(0.5f, 4.05f), new Vector2(0.05f, 4.5f) }, 12);
                return mb.ToMesh("Mooring");
            });
            Material red = Stone("WildBuoyRed", new Color(0.62f, 0.16f, 0.13f), NoAccent), white = Stone("WildBuoyWhite", new Color(0.88f, 0.84f, 0.76f), NoAccent);
            foreach (float s in new[] { -1f, 1f })
            {
                Transform t = Child(go.transform, "Tower").transform; t.localPosition = new Vector3(s * half, 0f, 0f); t.localRotation = Quaternion.Euler(0f, 0f, s * 6f * raise);
                Part(t, "Mesh", tower, red, white, Iron); GlowPart(t, "Lamp", BallMesh, PropLook.Shared(new Color(1.25f, 0.6f, 0.15f), 0.9f, 0.8f), new Vector3(0f, 3.75f, 0f), 0.75f);
            }
            var ring = PropMeshes.MakeRing(0.2f, 0.06f, 14, 7); int n = Mathf.RoundToInt(half * 2f / 0.42f);
            System.Func<float, Vector3> at = u => { float x = u * 2f - 1f; return new Vector3(x * (half - 1f), Mathf.Lerp(-1.6f, 0.95f, raise) + (1.9f - 0.5f * raise) * x * x * 0.8f, 0f); };
            Material links = Stone("WildChain", new Color(0.3f, 0.27f, 0.27f), NoAccent, new Color(0.03f, 0.015f, 0.01f));
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n; Vector3 d = at(u + 0.01f) - at(u - 0.01f);
                Transform l = Part(go.transform, "Link", ring, links).transform; l.localPosition = at(u); l.localRotation = Quaternion.LookRotation(d.normalized) * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(i % 2 * 90f, 0f, 0f); l.localScale = new Vector3(1.55f, 1f, 1f);
                if (i % 6 == 3) { GlowPart(go.transform, "Lantern", PropMeshes.Get(PropShape.Lantern), PropLook.Shared(new Color(1.2f, 0.26f, 0.08f), 0.75f, 0.7f), at(u) + Vector3.down * 0.45f, 0.55f); }
            }
            return go;
        }

        // Glow Reef: a drum sponge: a springy pad on a fat stalk. 'squash' 0..1 as the boat bounces off it.
        public static GameObject DrumSponge(int look, float squash)
        {
            GameObject go = Prop("Drum Sponge"); if (go == null) return null;
            Mesh mesh = Cached("WildSponge", () =>
            {
                var mb = new MeshBuilder(3) { SmoothGroup = 1, SmoothAngle = 60f };
                Lathe(mb, 0, new[] { new Vector2(0.75f, -1f), new Vector2(0.72f, -0.2f), new Vector2(1.0f, 0.3f), new Vector2(1.5f, 0.55f), new Vector2(1.72f, 0.75f) }, 30);
                mb.SmoothGroup = 2; Lathe(mb, 1, new[] { new Vector2(1.72f, 0.75f), new Vector2(1.85f, 0.88f), new Vector2(1.84f, 1.06f), new Vector2(1.68f, 1.14f), new Vector2(1.55f, 1.08f) }, 30);
                mb.SmoothGroup = 3; Lathe(mb, 2, new[] { new Vector2(1.55f, 1.08f), new Vector2(1.0f, 1.22f), new Vector2(0.5f, 1.3f), new Vector2(0.001f, 1.33f) }, 30);
                return mb.ToMesh("Drum Sponge");
            });
            Color[] c = { new Color(1f, 0.42f, 0.68f), new Color(0.35f, 0.85f, 0.85f), new Color(0.72f, 0.5f, 1f) }; Color q = c[look % 3];
            Material stalk = Stone("WildSpongeStalk" + look % 3, q * 0.55f, q * 0.3f, q * 0.05f), pad = Stone("WildSpongePad" + look % 3, Color.Lerp(q, Color.white, 0.2f), q, q * 0.08f), rim = Lamp("WildSpongeRim" + look % 3, q * 0.8f, q * q * 0.42f);
            Transform t = Part(go.transform, "Mesh", mesh, stalk, rim, pad).transform; t.localScale = new Vector3(1f + 0.16f * squash, 1f - 0.3f * squash, 1f + 0.16f * squash);
            Mesh dots = Cached("WildSpongeDots", () => PolypMesh(77, 22, rng => { float a = R(rng, 0f, 6.28f), r = R(rng, 0.25f, 1.35f); return new Vector3(Mathf.Cos(a) * r, 1.33f - r * r * 0.12f, Mathf.Sin(a) * r); }));
            GlowPart(t, "Dots", dots, Lamp("WildSpongeDot", new Color(0.9f, 0.8f, 0.45f), new Color(0.4f, 0.32f, 0.1f)), Vector3.zero);
            return go;
        }

        // Orca Strait: an iceberg about to calve. The slab with the light in its cracks is the one that falls.
        public static GameObject CalvingBerg(float fall)
        {
            GameObject go = Prop("Calving Berg"); if (go == null) return null;
            var mb = new MeshBuilder(1) { SmoothGroup = 0 }; mb.Accent = 0.35f;
            ProcMesh.Icosphere(mb, 0, new Vector3(0f, 1.6f, 0f), 3.2f, 2, 41, 0.38f, new Vector3(1.05f, 1.7f, 1f)); mb.Accent = 0.95f;
            ProcMesh.Icosphere(mb, 0, new Vector3(-0.8f, 5.8f, 0.2f), 1.5f, 1, 12, 0.4f, new Vector3(0.9f, 1.9f, 0.9f)); mb.Accent = 0.15f;
            ProcMesh.Icosphere(mb, 0, new Vector3(-2.6f, 0.2f, -0.4f), 1.7f, 1, 19, 0.4f, new Vector3(1.1f, 1f, 1.1f));
            Part(go.transform, "Berg", mb.ToMesh("Berg"), Ice);
            Transform hinge = Child(go.transform, "Slab").transform; hinge.localPosition = new Vector3(2.9f, -0.2f, -0.3f); hinge.localRotation = Quaternion.Euler(0f, 0f, -fall);
            var sb = new MeshBuilder(1) { SmoothGroup = 0 }; sb.Accent = 0.6f; ProcMesh.Icosphere(sb, 0, new Vector3(0.2f, 3.1f, 0f), 1.9f, 2, 88, 0.3f, new Vector3(0.55f, 1.95f, 1.15f));
            Part(hinge, "Ice", sb.ToMesh("Slab"), Ice);
            // Light in the cracks: jagged lines over the faces turned to the boat.
            var rng = new System.Random(6); var cr = new MeshBuilder(1);
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = new Vector3(R(rng, -0.6f, 0.6f), 0.6f + k * 0.9f, -2.3f); Vector3 last = p;
                for (int i = 0; i < 6; i++) { Vector3 nx = last + new Vector3(R(rng, -0.45f, 0.45f), R(rng, 0.1f, 0.42f), 0f); Limb(cr, 0, last, nx, 0.05f, 0.04f, 4, false); last = nx; }
            }
            Mesh crack = cr.ToMesh("Cracks"); Vector3[] v = crack.vertices; Mesh slab = hinge.GetChild(0).GetComponent<MeshFilter>().sharedMesh; Vector3[] sv = slab.vertices; int[] st = slab.triangles;
            for (int i = 0; i < v.Length; i++) { float z = 0f; for (int j = 0; j < st.Length; j += 3) { Vector3 a = sv[st[j]], b = sv[st[j + 1]], c = sv[st[j + 2]]; float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-5f) continue; float w0 = ((b.y - c.y) * (v[i].x - c.x) + (c.x - b.x) * (v[i].y - c.y)) / d, w1 = ((c.y - a.y) * (v[i].x - c.x) + (a.x - c.x) * (v[i].y - c.y)) / d, w2 = 1f - w0 - w1; if (w0 < 0 || w1 < 0 || w2 < 0) continue; z = Mathf.Min(z, w0 * a.z + w1 * b.z + w2 * c.z); } v[i].z = z == 0f ? 0f : z + (v[i].z + 2.3f); }
            crack.vertices = v; crack.RecalculateBounds();
            PropLook.Child(hinge, "Cracks", crack, PropLook.Shared(new Color(0.12f, 0.9f, 1.2f), 1f, 0.5f));
            var gap = new MeshBuilder(1) { SmoothGroup = 0 }; ProcMesh.Icosphere(gap, 0, new Vector3(2.3f, 2.4f, 0f), 1.7f, 1, 88, 0.3f, new Vector3(0.4f, 1.7f, 0.95f)); 
            PropLook.Child(go.transform, "Wound", gap.ToMesh("Wound"), PropLook.Shared(new Color(0.25f, 0.95f, 1.6f), 0.55f, 0.5f));
            for (int i = 0; i < 9; i++) { Transform c = Part(go.transform, "Chunk", ChunkMesh(i % 3), Ice).transform; c.localPosition = new Vector3(3f + R(rng, -0.4f, 3.4f), R(rng, 0.6f, 6.4f), R(rng, -1.8f, 0.8f)); c.localRotation = Quaternion.Euler(R(rng, 0, 360), R(rng, 0, 360), 0); c.localScale = Vector3.one * R(rng, 0.25f, 0.7f); }
            return go;
        }

        // Storm Reach: a waterspout that carries off rocks and wreckage.
        public static GameObject Waterspout(float height)
        {
            GameObject go = Prop("Waterspout"); if (go == null) return null;
            System.Func<float, Vector3> mid = t => new Vector3(1.3f * Mathf.Sin(t * 3.4f) * t, t * height, 0.8f * Mathf.Sin(t * 2.2f + 1f) * t);
            System.Func<float, float> rad = t => 0.85f + 0.55f * Mathf.Pow(1f - t, 6f) + 4.6f * Mathf.Pow(t, 2.3f);
            Color[] col = { new Color(0.2f, 0.36f, 0.62f), new Color(0.32f, 0.55f, 0.85f) };
            for (int layer = 0; layer < 1; layer++)
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f }; float k = layer == 0 ? 1f : 0.62f; int S = 60, H = 70;
                System.Func<int, int, Vector3> P = (i, s) => { float t = i / (float)H, a = s / (float)S * 6.2832f; float r = rad(t) * k * (1f + 0.09f * Mathf.Sin(a * 5f + t * 30f) + 0.04f * Mathf.Sin(a * 9f + t * 47f)); return mid(t) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); };
                for (int i = 0; i < H; i++) for (int s = 0; s < S; s++) mb.Quad(0, P(i, s), P(i + 1, s), P(i + 1, s + 1), P(i, s + 1), P(i, s) - mid(i / (float)H));
                Part(go.transform, "Wall", mb.ToMesh("Spout"), Stone("WildSpout", new Color(0.55f, 0.66f, 0.82f), NoAccent, new Color(0.05f, 0.1f, 0.19f)));
            }
            // Bands of spray winding up it.
            for (int b = 0; b < 3; b++)
            {
                var mb = new MeshBuilder(1); Vector3 l0 = Vector3.zero, l1 = Vector3.zero;
                for (int i = 0; i <= 90; i++)
                {
                    float t = i / 90f, a = b * 2.3f + t * (9f + b * 2.5f), r = rad(t) * 1.13f, w = (0.1f + 0.4f * t) * Mathf.Max(0f, Mathf.Sin(t * 19f + b * 2f) + 0.35f); Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p0 = mid(t) + d * r, p1 = p0 + Vector3.up * w * Mathf.Sin(Mathf.PI * t); if (i > 0) mb.Quad(0, l0, l1, p1, p0, d); l0 = p0; l1 = p1;
                }
                PropLook.Child(go.transform, "Band", mb.ToMesh("Band"), PropLook.Shared(new Color(0.35f, 0.7f, 1f), 0.6f, 0.2f));
            }
            var rng = new System.Random(3);
            Material cloud = Stone("WildCloud", new Color(0.34f, 0.36f, 0.52f), NoAccent, new Color(0.035f, 0.04f, 0.085f)), foam = Stone("WildFoam", new Color(0.8f, 0.9f, 1f), NoAccent, new Color(0.08f, 0.13f, 0.2f));
            Mesh puff = PropMeshes.Get(PropShape.Puff);
            for (int i = 0; i < 26; i++) { float a = i * 2.4f, r = 7.5f * Mathf.Sqrt(i / 26f); Transform c = Part(go.transform, "Cloud", BallMesh, cloud).transform; c.localPosition = mid(1f) + new Vector3(Mathf.Cos(a) * r, R(rng, -0.4f, 1.1f), Mathf.Sin(a) * r * 0.7f); float k = R(rng, 3.4f, 5.6f); c.localScale = new Vector3(k * 1.3f, k * 0.62f, k); }
            for (int i = 0; i < 30; i++) { float a = i * 0.698f, r = R(rng, 1.1f, 2.7f); Transform c = Part(go.transform, "Foam", BallMesh, foam).transform; c.localPosition = new Vector3(Mathf.Cos(a) * r, R(rng, 0f, 0.7f) * (2.9f - r), Mathf.Sin(a) * r); c.localScale = Vector3.one * R(rng, 0.35f, 0.95f); }
            for (int i = 0; i < 11; i++)
            {
                float t = 0.08f + i * 0.055f, a = i * 2.1f, r = rad(t) + 0.8f; Transform c;
                if (i % 4 == 1) { GameObject log = Template(Piece.Barrels); c = Object.Instantiate(log.transform.Find("Visual").gameObject, go.transform).transform; }
                else { c = Part(go.transform, "Rock", ChunkMesh(i % 3), Stone("Basalt", new Color(0.17f, 0.17f, 0.22f), new Color(0.2f, 0.38f, 0.37f))).transform; c.localScale = Vector3.one * R(rng, 0.7f, 1.5f); }
                c.localPosition = mid(t) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); c.localRotation = Quaternion.Euler(R(rng, 0, 360), R(rng, 0, 360), R(rng, 0, 90));
            }
            return go;
        }

        // Aurora Deep: a star that floats over its own dark stone.
        public static GameObject StarPost(bool lit)
        {
            GameObject go = Prop("Star Post"); if (go == null) return null;
            Mesh rock = Cached("WildStarRock", () => { var mb = new MeshBuilder(1) { SmoothGroup = 0 }; ProcMesh.Icosphere(mb, 0, new Vector3(0f, -0.05f, 0f), 0.7f, 1, 9, 0.35f, new Vector3(1.2f, 0.7f, 1.1f)); for (int i = 0; i < 4; i++) { float a = i * 1.57f + 0.4f; Cone(mb, 0, new Vector3(Mathf.Cos(a) * 0.45f, 0.2f, Mathf.Sin(a) * 0.45f), new Vector3(Mathf.Cos(a) * 0.35f, 1f, Mathf.Sin(a) * 0.35f), 0.17f, 0.75f, 5); } return mb.ToMesh("Star Rock"); });
            Part(go.transform, "Rock", rock, Stone("DeepRock", new Color(0.14f, 0.13f, 0.2f), NoAccent));
            GlowPart(go.transform, "Star", PropMeshes.Get(PropShape.Star), PropLook.Shared(lit ? new Color(1f, 0.07f, 0.03f) : new Color(0.25f, 0.8f, 1.1f), 0.8f, 0.7f), new Vector3(0f, 1.75f, 0f), 1.5f);
            return go;
        }
        public static GameObject StarLine(Vector3 a, Vector3 b, bool lit)
        {
            GameObject go = Prop("Star Line"); if (go == null) return null; var mb = new MeshBuilder(1); var au = new MeshBuilder(1);
            if (lit) { Limb(mb, 0, a, b, 0.09f, 0.09f, 7, false); Limb(au, 0, a, b, 0.32f, 0.32f, 9, false); PropLook.Child(go.transform, "Aura", au.ToMesh("Aura"), PropLook.Shared(new Color(0.55f, 0.02f, 0.01f), 0.3f, 0.4f)); }
            else { int n = Mathf.CeilToInt((b - a).magnitude / 0.9f); for (int i = 0; i < n; i++) { Vector3 p = Vector3.Lerp(a, b, (i + 0.25f) / n), q = Vector3.Lerp(a, b, (i + 0.75f) / n); Limb(mb, 0, p, q, 0.05f, 0.05f, 6, false); } }
            PropLook.Child(go.transform, "Line", mb.ToMesh("Line"), PropLook.Shared(lit ? new Color(1f, 0.05f, 0.02f) : new Color(0.15f, 0.7f, 1f), 0.9f, 0.3f));
            return go;
        }

        // Kraken Hollow: a black smoker: chimneys with fire in their cracks. 'blow' 0..1 = the jet.
        public static GameObject Smoker(int seed, float blow)
        {
            GameObject go = Prop("Smoker"); if (go == null) return null;
            var rng = new System.Random(seed); var mb = new MeshBuilder(2) { SmoothGroup = 0 }; var fire = new MeshBuilder(1);
            Vector4[] ch = { new Vector4(0, 0, 2.3f, 0.95f), new Vector4(1.35f, 0.4f, 1.5f, 0.62f), new Vector4(-1.2f, 0.5f, 1.1f, 0.6f), new Vector4(0.4f, -1.1f, 0.8f, 0.5f) };
            foreach (Vector4 c in ch)
            {
                Vector2[] pr = new Vector2[7]; for (int i = 0; i < 7; i++) pr[i] = new Vector2(c.w * Mathf.Lerp(1.5f, 0.75f, i / 6f) * R(rng, 0.85f, 1.15f), -0.9f + (c.z + 0.9f) * i / 6f);
                mb.Transform = Matrix4x4.Translate(new Vector3(c.x, 0f, c.y)); Lathe(mb, 0, pr, 11); float rt = pr[6].x; Lathe(mb, 1, new[] { new Vector2(rt, c.z), new Vector2(rt * 0.8f, c.z + 0.08f), new Vector2(rt * 0.6f, c.z - 0.1f), new Vector2(0.001f, c.z - 0.25f) }, 11); mb.Transform = Matrix4x4.identity;
                for (int k = 0; k < 5; k++) { float a = R(rng, 0, 6.28f), y = R(rng, 0f, c.z * 0.5f); Vector3 last = Vector3.zero; for (int i = 0; i < 5; i++) { float f = (y + 0.9f) / (c.z + 0.9f) * 6f; int j = Mathf.Clamp((int)f, 0, 5); float r = Mathf.Lerp(pr[j].x, pr[j + 1].x, f - j) * 0.985f; Vector3 p = new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r); if (i > 0) Limb(fire, 0, last, p, 0.05f, 0.04f, 4, false); last = p; a += R(rng, -0.25f, 0.25f); y = Mathf.Min(c.z - 0.05f, y + R(rng, 0.12f, 0.3f)); } }
            }
            Part(go.transform, "Chimneys", mb.ToMesh("Smoker"), Stone("WildSmoker", new Color(0.13f, 0.09f, 0.15f), NoAccent, new Color(0.02f, 0.008f, 0.02f)), Lamp("WildVent", new Color(1f, 0.4f, 0.15f), new Color(1f, 0.2f, 0.03f)));
            PropLook.Child(go.transform, "Fire", fire.ToMesh("Fire"), PropLook.Shared(new Color(1.25f, 0.25f, 0.03f), 1f, 0.4f));
            if (blow > 0f)
            {
                for (int k = 0; k < 3; k++)
                {
                    float w = 1f - k * 0.3f, h = (4f + k * 0.8f) * blow; var j = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 80f }; int S = 18, H = 14;
                    System.Func<int, int, Vector3> P = (i, s) => { float t = i / (float)H, a = s / (float)S * 6.2832f, r = w * (0.62f + 1.1f * t * t) * (1f + 0.12f * Mathf.Sin(a * 3f + t * 9f + k)); return new Vector3(Mathf.Cos(a) * r, 2f + t * h, Mathf.Sin(a) * r); };
                    for (int i = 0; i < H; i++) for (int s = 0; s < S; s++) j.Quad(0, P(i, s), P(i + 1, s), P(i + 1, s + 1), P(i, s + 1), P(i, s) - new Vector3(0, P(i, s).y, 0));
                    PropLook.Child(go.transform, "Jet", j.ToMesh("Jet"), PropLook.Shared(k == 2 ? new Color(1.3f, 0.75f, 0.55f) : new Color(0.5f, 0.3f, 0.85f), 0.3f, 1f));
                }
            }
            for (int i = 0; i < 9; i++) { float t = i / 8f; Transform p = Part(go.transform, "Puff", ChunkMesh(i % 3), Stone("WildSmoke", new Color(0.1f, 0.06f, 0.15f), NoAccent, new Color(0.03f, 0.012f, 0.05f))).transform; p.localPosition = (blow > 0f ? new Vector3(R(rng, -1.8f, 1.8f), 5.6f + 1.6f * t, R(rng, -1f, 1.4f)) : new Vector3(0.5f * Mathf.Sin(t * 4f) + t, 2.6f + 3.4f * t, 0.6f * t)); p.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.9f, t); p.localRotation = Quaternion.Euler(i * 50, i * 80, 0); }
            return go;
        }
    }
}
