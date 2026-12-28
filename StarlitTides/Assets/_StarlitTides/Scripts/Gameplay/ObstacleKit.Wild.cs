// ObstacleKit, the wild part: the creature or trap that each zone brings to change how you sail (WildLife).
//
// Dark, slender bodies drawn by the light they carry (one glowing line, lit fin edges), and traps of light, ice
// and mist. The behaviour is in MoonTern, FlyingFish, StormOarfish, GlassSquid (Creatures) and MoonWell,
// FrozenShip, BlackSmoker (Gameplay); here are only the models. Parts that move are children with their own pivot.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class ObstacleKit
    {
        // ------------------------------------------------------------------ materials

        static Shader veilShader, vaporShader, glacierShader;

        static Material Made(string key, ref Shader shader, string resource, System.Action<Material> setup)
        {
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            if (shader == null) shader = Resources.Load<Shader>(resource);
            m = new Material(shader) { name = "Wild " + key };
            setup(m);
            materials[key] = m;
            return m;
        }

        // A lit membrane (fin, sail, crest): 'rays' fin rays across it, brighter toward its edge.
        static Material Veil(string key, Color root, Color edge, float alpha, float rays, float rayGlow, float edgeGlow, float rim = 0.5f)
        {
            return Made(key, ref veilShader, "StarlitVeil", m =>
            {
                m.SetColor("_ColorA", root); m.SetColor("_ColorB", edge); m.SetFloat("_Alpha", alpha);
                m.SetFloat("_Rays", rays); m.SetFloat("_RayGlow", rayGlow); m.SetFloat("_EdgeGlow", edgeGlow); m.SetFloat("_Rim", rim);
            });
        }

        // Mist, smoke or steam on a SculptMesh.Column.
        static Material Vapor(string key, Color dark, Color lit, Color heat, float alpha, float soft, float twist, float spin, float rise, Vector2 scale, float foot, float head)
        {
            return Made(key, ref vaporShader, "StarlitVapor", m =>
            {
                m.SetColor("_Dark", dark); m.SetColor("_Lit", lit); m.SetColor("_Heat", heat); m.SetFloat("_Alpha", alpha); m.SetFloat("_Soft", soft);
                m.SetFloat("_Twist", twist); m.SetFloat("_Spin", spin); m.SetFloat("_Rise", rise); m.SetVector("_Scale", scale);
                m.SetFloat("_Foot", foot); m.SetFloat("_Head", head);
            });
        }

        static Material Glacier(string key, Color deep, Color mid, Color snow, Color rim, Color inner, float snowAt, float facet, float height)
        {
            return Made(key, ref glacierShader, "StarlitGlacier", m =>
            {
                m.SetColor("_Deep", deep); m.SetColor("_Mid", mid); m.SetColor("_Snow", snow); m.SetColor("_Rim", rim); m.SetColor("_Inner", inner);
                m.SetFloat("_SnowAt", snowAt); m.SetFloat("_Facet", facet); m.SetFloat("_Height", height);
            });
        }

        static Material OldIce { get { return Glacier("OldIce", new Color(0.012f, 0.05f, 0.16f), new Color(0.1f, 0.3f, 0.55f), new Color(0.75f, 0.86f, 1f), new Color(0.45f, 0.85f, 1.2f), new Color(0.03f, 0.42f, 0.6f), 0.55f, 0.75f, 9f); } }
        static Material FrozenSpar { get { return Glacier("FrozenSpar", new Color(0.02f, 0.03f, 0.075f), new Color(0.1f, 0.14f, 0.25f), new Color(0.6f, 0.74f, 0.95f), new Color(0.3f, 0.6f, 1f), new Color(0f, 0.02f, 0.04f), 0.7f, 0.1f, 12f); } }
        static Material FrozenTimber
        {
            get
            {
                Material m = Glacier("FrozenTimber", new Color(0.03f, 0.04f, 0.09f), new Color(0.14f, 0.18f, 0.3f), new Color(0.6f, 0.74f, 0.95f), new Color(0.3f, 0.6f, 1f), new Color(0f, 0.02f, 0.04f), 0.72f, 0.1f, 7f);
                m.SetFloat("_Planks", 1f);
                return m;
            }
        }
        static Material VentRock
        {
            get
            {
                Material m = Glacier("VentRock", new Color(0.035f, 0.022f, 0.05f), new Color(0.2f, 0.14f, 0.27f), new Color(0.5f, 0.36f, 0.42f), new Color(0.4f, 0.24f, 0.75f), new Color(0.5f, 0.1f, 0.02f), 0.72f, 0.45f, 3.8f);
                m.SetFloat("_Strata", 0.9f); m.SetFloat("_Foot", 0.2f);
                return m;
            }
        }

        static Shader hideShader, wellShader;

        // The skin of a living one: scales or feathers ('round' by 'along' of them), one line of light along the flank.
        static Material Hide(string key, Color back, Color belly, Color light, Color rim, float self, float round, float along, float scales, float silver, float line, float width)
        {
            return Made(key, ref hideShader, "StarlitHide", m =>
            {
                m.SetColor("_Back", back); m.SetColor("_Belly", belly); m.SetColor("_Light", light); m.SetColor("_Rim", rim); m.SetFloat("_Self", self);
                m.SetVector("_Cells", new Vector4(round, along)); m.SetFloat("_Scales", scales); m.SetFloat("_Silver", silver);
                m.SetFloat("_Line", line); m.SetFloat("_LineWidth", width);
            });
        }

        // ------------------------------------------------------------------ helpers

        // A see-through part: no shadows.
        static MeshRenderer Thin(Transform parent, string name, Mesh mesh, Material mat)
        {
            MeshRenderer r = Part(parent, name, mesh, mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // Thickness of a body along its length: from nothing at the tail (0) to full at 'peak', rounding off at the snout (1).
        static float Taper(float t, float peak, float front, float back)
        {
            return t < peak ? Mathf.Pow(Mathf.Clamp01(t / peak), back)
                            : Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow((t - peak) / (1f - peak), front)), 0.6f);
        }

        static Mesh SmoothBall
        {
            get
            {
                return Cached("SmoothBall", () =>
                {
                    var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 90f };
                    ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.5f, 2, 1, 0f, Vector3.one);
                    return mb.ToMesh("Smooth Ball");
                });
            }
        }

        static readonly float[] BothSides = { -1f, 1f };

        /// <summary>The model of a wild creature or trap under 'visual' (null result = the scene's materials aren't there yet).</summary>
        public static bool BuildWild(Wild kind, Transform visual)
        {
            if (!FindSources()) return false;
            switch (kind)
            {
                case Wild.Tern: BuildTern(visual); break;
                case Wild.MoonWell: BuildMoonWell(visual); break;
                case Wild.FlyingFish: BuildFlyingFish(visual); break;
                case Wild.FrozenShip: BuildFrozenShip(visual); break;
                case Wild.Oarfish: BuildOarfish(visual); break;
                case Wild.GlassSquid: BuildGlassSquid(visual); break;
                case Wild.Smoker: BuildSmoker(visual); break;
            }
            return true;
        }

        // ------------------------------------------------------------------ Lantern Bay: moon tern

        // 3.4 m across: scythe wings edged with light and two long tail streamers. Wings and tail bend in the shader (BodyMotion).
        static void BuildTern(Transform visual)
        {
            Part(visual, "Body", Cached("TernBody", () =>
            {
                var m = new SculptMesh();
                m.Sweep(34, 14, Vector3.right, t => new Vector3(0f, 0.05f * Mathf.Sin(t * 3f), -0.75f + 1.55f * t), t =>
                {
                    float r = 0.13f * Taper(t, 0.6f, 2.2f, 1.2f);
                    if (t > 0.8f) r = Mathf.Max(r, 0.085f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((t - 0.88f) / 0.09f, 2f))));   // the head
                    return new Vector2(Mathf.Max(r, 0.004f + 0.02f * (1f - t)), Mathf.Max(r * 0.95f, 0.004f + 0.016f * (1f - t)));
                }, t => t < 0.8f ? 1f : 0f);
                int tail = m.Count;
                foreach (float s in BothSides)
                    m.Sweep(18, 6, Vector3.right, t => new Vector3(s * (0.05f + 0.26f * (1f - t) * (1f - t)), 0.02f + 0.1f * (1f - t), -0.7f - 1.35f * (1f - t)),
                            t => Vector2.one * Mathf.Lerp(0.006f, 0.032f, t));
                m.Mask(tail, (p, uv) => new Vector2(0f, Mathf.Clamp01((-0.7f - p.z) / 1.35f)));
                return m.ToMesh("Tern Body");
            }), Moving(Hide("TernSkin", new Color(0.13f, 0.15f, 0.34f), new Color(0.72f, 0.66f, 0.78f), new Color(1.3f, 0.72f, 0.22f), new Color(0.7f, 0.42f, 0.4f), 0.4f, 14f, 30f, 0.75f, 0.45f, 0.7f, 0.03f), "_Wave", new Vector4(0.1f, 2.6f, 5.5f, 0.13f)));

            Material wing = Hide("TernWing", new Color(0.13f, 0.15f, 0.36f), new Color(0.66f, 0.6f, 0.76f), new Color(1.25f, 0.62f, 0.16f), new Color(0.6f, 0.36f, 0.36f), 0.4f, 5f, 34f, 0.9f, 0.4f, 0f, 0.035f);
            wing.SetFloat("_Edge", 0.9f);
            Material feather = Veil("TernFeather", new Color(0.3f, 0.22f, 0.5f), new Color(1.1f, 0.6f, 0.26f), 0.85f, 17f, 0.6f, 0.8f, 0.3f);
            // Along the wing v = 0 shoulder .. 1 tip: how far back its leading edge lies, and how high it arches.
            System.Func<float, float> lead = v => 0.34f + 0.3f * Mathf.Sin(v * 2f) - 1.15f * v * v;
            System.Func<float, float> arch = v => 0.16f * (0.75f * Mathf.Sin(v * 1.75f) - 0.25f * v * v);
            System.Func<Vector3, Vector2, Vector2> isWing = (p, uv) => new Vector2(1f, 0f);
            foreach (float s in BothSides)
            {
                float side = s;
                string name = s < 0f ? "Wing Left" : "Wing Right";
                Transform pivot = Child(visual, name).transform;
                Part(pivot, "Arm", Cached(name, () =>
                {
                    var m = new SculptMesh();
                    m.Sheet(5, 26, (u, v) =>
                    {
                        float chord = 0.2f * Mathf.Pow(1f - v, 0.55f) * (0.75f + 0.25f * Mathf.Sin(v * 3.14f)) + 0.004f;
                        return new Vector3(side * (0.07f + 1.68f * v), 0.05f + arch(v) + 0.05f * Mathf.Sin(u * 3.14f), lead(v) - chord * u);
                    }, 0.02f, 1f);
                    m.Mask(0, isWing);
                    return m.ToMesh(name);
                }), wing);
                Thin(pivot, "Feathers", Cached(name + " Feathers", () => SculptMesh.Membrane("Feathers", 51, 4, (v, y) =>
                {
                    float chord = 0.78f * Mathf.Pow(1f - v, 0.5f) * (0.72f + 0.28f * Mathf.Sin(v * 3.14f)) * (0.9f + 0.1f * Mathf.Abs(Mathf.Cos(Mathf.PI * 17f * v)));
                    return new Vector3(side * (0.07f + 1.68f * v + 0.03f * y * v), 0.045f + arch(v) - 0.05f * y * y, lead(v) - 0.03f - chord * y);
                }, isWing)), feather);
            }
            Thin(visual, "Fan", Cached("TernFan", () => SculptMesh.Membrane("Tern Fan", 20, 3, (x, y) =>
            {
                float a = Mathf.Lerp(-26f, 26f, x) * Mathf.Deg2Rad, r = 0.75f * y * (0.6f + 0.4f * Mathf.Abs(x * 2f - 1f));
                return new Vector3(Mathf.Sin(a) * r, 0.03f + 0.04f * y, -0.6f - Mathf.Cos(a) * r);
            })), feather);
            Part(visual, "Bill", Cached("TernBill", () =>
            {
                var mb = new MeshBuilder(1) { SmoothGroup = 1 };
                Limb(mb, 0, new Vector3(0f, 0f, 0.74f), new Vector3(0f, -0.032f, 1.06f), 0.035f, 0.002f, 8, false);
                return mb.ToMesh("Tern Bill");
            }), Lamp("TernBill", new Color(0.9f, 0.35f, 0.12f), new Color(0.5f, 0.14f, 0.03f)));
            Material eye = Lamp("TernEye", new Color(0.02f, 0.02f, 0.04f), new Color(0.02f, 0.02f, 0.03f));
            foreach (float s in BothSides) GlowPart(visual, "Eye", SmoothBall, eye, new Vector3(s * 0.07f, 0.045f, 0.66f), 0.035f);
            // The stolen light, in its bill.
            Transform light = PropLook.Child(visual, "Stolen Light", SmoothBall, PropLook.Shared(new Color(1f, 0.5f, 0.12f), 0.9f, 1f)).transform;
            light.localPosition = new Vector3(0f, -0.2f, 1f);
            light.localScale = Vector3.one * 0.3f;
        }

        // Sets how a shared material always moves (StarlitSwim); returns it.
        static Material Moving(Material m, string what, Vector4 how) { m.SetVector(what, how); return m; }

        // ------------------------------------------------------------------ Glow Reef: moon well

        // The sea domed up in a smooth lens of light, with a little mist standing over it. (Its rings lie on the waves: MoonWell.)
        static void BuildMoonWell(Transform visual)
        {
            const float r = MoonWell.Reach;
            Thin(visual, "Lens", Cached("WellLens", () =>
            {
                var m = new SculptMesh();
                m.Grid(48, 14, (x, y) =>
                {
                    float a = x * Mathf.PI * 2f, k = 1f - y * y;
                    return new Vector3(Mathf.Cos(a) * r * y, k * k, Mathf.Sin(a) * r * y);
                }, Vector3.down * 5f);
                return m.ToMesh("Well Lens");
            }), WellWater);
            Thin(visual, "Mist", Cached("WellMist", () => SculptMesh.Column("Well Mist", 8, 20, v => 1.25f - 0.75f * v)),
                 Vapor("WellMist", new Color(0.05f, 0.25f, 0.4f), new Color(0.6f, 1f, 1.15f), Color.black, 0.5f, 1.8f, 0.7f, 0.8f, 0.7f, new Vector2(1.4f, 2.4f), 0.1f, 0.9f));
        }

        static Material WellWater
        {
            get
            {
                return Made("WellWater", ref wellShader, "StarlitWell", m =>
                {
                    m.SetColor("_Deep", new Color(0.02f, 0.2f, 0.32f)); m.SetColor("_Lit", new Color(0.42f, 1f, 1.15f)); m.SetFloat("_Alpha", 0.85f); m.SetFloat("_Pull", 0.7f);
                });
            }
        }

        /// <summary>The light of a ring lying on the water (uv.y across its width).</summary>
        public static Material WellRing
        {
            get
            {
                Material m = Veil("WellRing", new Color(0.3f, 0.85f, 1f), new Color(0.4f, 0.9f, 1.05f), 0.5f, 0f, 0f, 0f, 0f);
                m.SetFloat("_Ends", 1f); m.SetFloat("_Pull", 0.8f);
                return m;
            }
        }

        // ------------------------------------------------------------------ Sunset Channel: flying fish

        // Fish of one curtain beat their tails and tremble their wings at this many different moments.
        const int FishBeats = 6;

        static void BuildFlyingFish(Transform visual)
        {
            // Skin and fins sway together: the tail sculls, the wings are held stiff and tremble in the wind.
            Vector4 scull = new Vector4(0f, 2.2f, 15f, 0.13f), glide = new Vector4(0.1f, 0.1f, 0.07f, 24f);
            Material skin = Hide("SkyFishSkin", new Color(0.13f, 0.14f, 0.42f), new Color(0.8f, 0.6f, 0.74f), new Color(1.3f, 0.62f, 0.2f), new Color(0.9f, 0.4f, 0.5f), 0.42f, 12f, 26f, 0.9f, 1.1f, 1f, 0.035f);
            Material fin = Veil("SkyFishWing", new Color(0.4f, 0.1f, 0.42f), new Color(1.1f, 0.5f, 0.2f), 0.55f, 6f, 0.4f, 1.1f);
            foreach (Material m in new[] { skin, fin }) { m.SetVector("_Wave", scull); m.SetVector("_Flap", glide); }
            var bodies = new Mesh[FishBeats]; var wings = new Mesh[FishBeats];
            for (int i = 0; i < FishBeats; i++)
            {
                float beat = i / (float)FishBeats;
                bodies[i] = Cached("SkyFishBody" + i, () => SkyFishBody(beat));
                wings[i] = Cached("SkyFishWings" + i, () => SkyFishWings(beat));
            }
            for (int i = 0; i < FlyingFish.Count; i++)
            {
                Transform fish = Child(visual, "Fish").transform;
                Thin(fish, "Body", bodies[i * 5 % FishBeats], skin);
                Thin(fish, "Wings", wings[i * 5 % FishBeats], fin);
            }
        }

        // How much of the tail's beat reaches this far along.
        static float Scull(float z) { float k = Mathf.Clamp01((0.35f - z) / 1.3f); return k * k; }

        static Mesh SkyFishBody(float beat)
        {
            var m = new SculptMesh();
            m.Sweep(20, 10, Vector3.right, t => new Vector3(0f, 0f, -0.75f + 1.5f * t), t =>
            {
                float r = 0.115f * Taper(t, 0.66f, 2.2f, 1f);
                return new Vector2(Mathf.Max(r * 0.72f, 0.012f), Mathf.Max(r, 0.02f));
            });
            m.Mask(0, (p, uv) => new Vector2(0f, Scull(p.z)));
            m.Phase(beat);
            return m.ToMesh("Flying Fish");
        }

        // Both pairs of wings and the tail in one mesh: a whole curtain of them is out at once.
        static Mesh SkyFishWings(float beat)
        {
            var m = new SculptMesh();
            Vector3 far = Vector3.one * 1000f;
            foreach (float s in BothSides)
            {
                float side = s;
                int from = m.Count;
                m.Grid(14, 6, (x, y) =>
                {
                    float a = Mathf.Lerp(-3f, 40f, x) * Mathf.Deg2Rad, r = 1.95f * y * (1f - 0.62f * Mathf.Pow(x, 0.7f));
                    return new Vector3(side * (0.07f + Mathf.Cos(a) * r), 0.04f + 0.08f * y * y + 0.05f * Mathf.Sin(x * 3.1f), 0.36f - Mathf.Sin(a) * r);
                }, far);
                m.Mask(from, (p, uv) => new Vector2(1f, 0f));
                from = m.Count;
                m.Grid(6, 2, (x, y) =>
                {
                    float a = Mathf.Lerp(30f, 62f, x) * Mathf.Deg2Rad, r = 0.66f * y * (1f - 0.35f * x);
                    return new Vector3(side * (0.04f + Mathf.Cos(a) * r), 0.05f * y, -0.36f - Mathf.Sin(a) * r);
                }, far);
                m.Mask(from, (p, uv) => new Vector2(0f, Scull(-0.36f)));
            }
            int tail = m.Count;
            m.Grid(10, 4, (x, y) =>
            {
                float u = x * 2f - 1f;
                return new Vector3(0f, u * (0.03f + 0.36f * y) - 0.05f * y, -0.72f - y * (0.12f + 0.42f * Mathf.Abs(u)));
            }, far);
            m.Mask(tail, (p, uv) => new Vector2(0f, Scull(p.z)));
            m.Phase(beat);
            return m.ToMesh("Flying Fish Wings");
        }

        // ------------------------------------------------------------------ Orca Strait: frozen ship

        static readonly float[] ForeYards = { 3.4f, 5.4f, 7f }, ForeWidths = { 2.3f, 1.8f, 1.25f };
        static readonly float[] AftYards = { 3.1f, 5f }, AftWidths = { 1.8f, 1.3f };
        static readonly float[] MainYards = { 2.8f, 5.1f, 7.1f }, MainWidths = { 2.7f, 2.1f, 1.45f };

        // A tall ship caught in the ice, 15 m long, listing. Its cracked main mast is the child "Ship/Main Mast".
        static void BuildFrozenShip(Transform visual)
        {
            var rng = new System.Random(21);
            Material timber = FrozenTimber;
            Transform ship = Child(visual, "Ship").transform;
            ship.localRotation = Quaternion.Euler(-5f, 0f, FrozenShip.List);
            ship.localPosition = new Vector3(0f, 0.7f, 0f);

            // Hull: t = 0 stern .. 1 bow, u = -1 port rail .. 0 keel .. 1 starboard rail.
            System.Func<float, float> beam = t => 1.75f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), t > 0.5f ? 2.2f : 5f)), 0.75f) + 0.03f;
            System.Func<float, float> rail = t => 1.45f + Mathf.Pow(Mathf.Max(0f, t - 0.5f) * 2f, 2f) + (t < 0.24f ? 1.5f * Mathf.SmoothStep(0f, 1f, (0.24f - t) / 0.05f) : 0f);
            System.Func<float, float, Vector3> hull = (t, u) =>
            {
                float s = Mathf.Abs(u), b = beam(t) * Mathf.Pow(Mathf.Sin(s * 1.75f), 0.6f), y = Mathf.Lerp(-1.6f, rail(t), Mathf.Pow(s, 1.25f));
                return new Vector3(Mathf.Sign(u) * b, y, -6.6f + 13.2f * t + (t > 0.9f ? s * 0.9f * (t - 0.9f) * 10f : 0f));
            };
            var shell = new SculptMesh();
            shell.Sheet(46, 20, (u, v) => hull(u, v * 2f - 1f), 0.1f);
            shell.Sheet(30, 6, (u, v) => { float t = 0.02f + u * 0.95f; return new Vector3((v * 2f - 1f) * beam(t) * 0.97f, rail(t) - 0.42f, -6.6f + 13.2f * t); }, 0.06f);
            Part(ship, "Hull", shell.ToMesh("Frozen Hull"), timber);

            // Wales along the hull, the bowsprit, and the masts.
            var rigging = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f };
            foreach (float s in BothSides)
                foreach (float k in new[] { 0.99f, 0.84f })
                    for (int i = 0; i < 24; i++) Limb(rigging, 0, hull(i / 24f, s * k) * 1.005f, hull((i + 1) / 24f, s * k) * 1.005f, 0.055f, 0.055f, 4, false);
            Vector3 stem = hull(1f, 0.99f); stem.x = 0f;
            Limb(rigging, 0, stem + new Vector3(0f, -0.2f, -0.8f), stem + new Vector3(0f, 1.5f, 3.4f), 0.13f, 0.04f, 7);
            FrozenMast(rigging, ship, new Vector3(0f, 0.9f, 3.9f), 8.2f, ForeYards, ForeWidths, rng, true);
            FrozenMast(rigging, ship, new Vector3(0f, 1.2f, -4f), 6.6f, AftYards, AftWidths, rng, true);
            Limb(rigging, 0, new Vector3(0f, 0.9f, 0.3f), new Vector3(0f, 2.45f, 0.3f), 0.2f, 0.18f, 8);   // the stump the main mast breaks from
            Part(ship, "Rigging", rigging.ToMesh("Frozen Rigging"), FrozenSpar);

            Transform fall = Child(ship, "Main Mast").transform;
            fall.localPosition = new Vector3(0f, 2.4f, 0.3f);
            var mast = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f };
            FrozenMast(mast, fall, Vector3.zero, FrozenShip.MastLength, MainYards, MainWidths, rng, false);
            Part(fall, "Mast", mast.ToMesh("Main Mast"), FrozenSpar);

            // Light in the crack, and in the stern windows.
            var split = new MeshBuilder(1);
            System.Func<int, Vector3> crack = i => new Vector3(Mathf.Cos(i * 0.7f) * 0.18f, 2.25f + (i % 2) * 0.35f, 0.3f + Mathf.Sin(i * 0.7f) * 0.18f);
            for (int i = 0; i < 9; i++) Limb(split, 0, crack(i), crack(i + 1), 0.025f, 0.025f, 4, false);
            PropLook.Child(ship, "Split", split.ToMesh("Mast Crack"), PropLook.Shared(new Color(0.4f, 1f, 1.2f), 1.2f, 0.4f));
            var windows = new MeshBuilder(1);
            foreach (float s in BothSides)
                for (int i = 0; i < 4; i++) windows.Box(0, hull(0.05f + i * 0.045f, s * 0.9f) + Vector3.right * (s * 0.05f), new Vector3(0.05f, 0.32f, 0.2f));
            Part(ship, "Windows", windows.ToMesh("Stern Windows"), Lamp("FrozenWindow", new Color(0.15f, 0.45f, 0.6f), new Color(0.06f, 0.42f, 0.6f)));
            Icicles(ship, rng, 40, k => hull(0.04f + k * 0.92f, rng.Next(2) == 0 ? 0.985f : -0.985f), 0.9f, 0f);

            // The pack ice that holds it.
            var ice = new SculptMesh();
            foreach (Vector4 c in FrozenShip.Ice) Crag(ice, new Vector3(c.x, 0f, c.y), c.z, c.w, Mathf.RoundToInt(c.x * 7f + c.y));
            ice.Roughen(0.5f, 0.7f, 5f);
            Part(visual, "Ice", ice.ToMesh("Pack Ice"), OldIce);
        }

        // A mast with its yards and torn, frozen sails hanging from them.
        static void FrozenMast(MeshBuilder mb, Transform parent, Vector3 foot, float height, float[] yards, float[] widths, System.Random rng, bool stays)
        {
            Material cloth = Moving(Veil("FrozenSail", new Color(0.12f, 0.24f, 0.44f), new Color(0.4f, 0.66f, 0.92f), 0.6f, 7f, 0.25f, 0.6f, 0.3f), "_Swim", new Vector4(0f, 0f, 9f, 0.05f));
            Limb(mb, 0, foot, foot + Vector3.up * height, 0.17f, 0.04f, 7);
            for (int i = 0; i < yards.Length; i++)
            {
                float w = widths[i], drop = i == 0 ? 1.9f : (yards[i] - yards[i - 1]) * 0.86f, seed = rng.Next(1000);
                Vector3 c = foot + new Vector3(0f, yards[i], 0.15f);
                Limb(mb, 0, c, c + Vector3.right * w, 0.07f, 0.025f, 5);
                Limb(mb, 0, c, c - Vector3.right * w, 0.07f, 0.025f, 5);
                Thin(parent, "Sail", SculptMesh.Membrane("Frozen Sail", 20, 8, (x, v) =>
                {
                    float u = x * 2f - 1f, tear = 0.55f + 0.45f * Mathf.PerlinNoise(x * 6f + seed, 0.3f) + 0.12f * Mathf.PerlinNoise(x * 23f, seed);
                    return c + new Vector3(u * w * (0.93f + 0.04f * v), -drop * v * tear, 0.1f + 0.55f * Mathf.Sin(v * 2.4f) * (1f - u * u));
                }), cloth);
                Icicles(parent, rng, 8, k => c + new Vector3((k * 2f - 1f) * w * 0.96f, -0.05f, 0f), 0.75f);
            }
            if (!stays) return;
            foreach (float s in BothSides)
                for (int i = 0; i < 4; i++) Limb(mb, 0, foot + Vector3.up * height * 0.72f, new Vector3(s * 1.65f, 1.55f, foot.z - 0.9f + i * 0.5f), 0.014f, 0.014f, 3, false);
        }

        static void Icicles(Transform parent, System.Random rng, int count, System.Func<float, Vector3> at, float length, float loose = 1f)
        {
            var mb = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 60f };
            for (int i = 0; i < count; i++)
            {
                Vector3 p = at(R(rng, 0f, 1f)) + new Vector3(R(rng, -0.1f, 0.1f) * loose, 0.2f * loose, 0f);
                float l = length * R(rng, 0.25f, 1f);
                Limb(mb, 0, p, p + Vector3.down * l, 0.05f + 0.035f * l, 0.003f, 5, false);
            }
            Part(parent, "Icicles", mb.ToMesh("Icicles"), OldIce);
        }

        // A lump of pressure ice h high and about r across, standing 1.6 m deep.
        static void Crag(SculptMesh m, Vector3 at, float h, float r, int seed)
        {
            m.Grid(24, 14, (u, v) =>
            {
                float a = u * Mathf.PI * 2f;
                float w = r * Mathf.Pow(1f - v, 0.78f) * (0.9f + 0.26f * Mathf.Sin(a * 3f + seed + v * 1.2f) + 0.2f * Mathf.Abs(Mathf.Sin(a * 4f + seed * 2.1f - v * 2f)));
                return at + new Vector3(Mathf.Cos(a) * w, -1.6f + (h + 1.6f) * v, Mathf.Sin(a) * w * 0.8f);
            }, at + Vector3.up * h * 0.3f);
        }

        // ------------------------------------------------------------------ Storm Reach: oarfish

        // The curve of its back in the (z, y) plane, tail to head: straight just under the water, where the shader sends its
        // coils running back along it, then up the neck to the head.
        const float OarfishAxis = -0.35f;
        static readonly Vector2[] OarfishBack =
        {
            new Vector2(-13.2f, OarfishAxis), new Vector2(-11.7f, OarfishAxis), new Vector2(-10.2f, OarfishAxis), new Vector2(-8.7f, OarfishAxis), new Vector2(-7.2f, OarfishAxis), new Vector2(-5.7f, OarfishAxis),
            new Vector2(-4.2f, OarfishAxis), new Vector2(-2.5f, -0.6f), new Vector2(-1.35f, 0.8f), new Vector2(-1.45f, 2.8f), new Vector2(-0.75f, 4.4f), new Vector2(0.3f, 4.85f), new Vector2(1.25f, 4.5f),
        };
        static readonly Vector4 OarfishCoils = new Vector4(1.45f, 1.25f, 2.5f, 0.35f);

        // How much of the coils' motion a vertex takes: all of it behind, none from the neck up.
        static Vector2 OarfishMotion(Vector3 p, Vector2 uv) { return new Vector2(0f, p.y > 0.9f ? 0f : Mathf.SmoothStep(0f, 1f, (-2.4f - p.z) / 2.6f)); }

        static Vector3 OarfishSpine(float t)
        {
            Vector2[] q = OarfishBack;
            float f = Mathf.Clamp01(t) * (q.Length - 1);
            int i = Mathf.Min(q.Length - 2, (int)f);
            f -= i;
            Vector2 a = q[Mathf.Max(0, i - 1)], b = q[i], c = q[i + 1], d = q[Mathf.Min(q.Length - 1, i + 2)];
            Vector2 v = 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
            return new Vector3(0f, v.y, v.x);
        }

        static Vector2 OarfishGirth(float t)
        {
            float r = 0.5f * Mathf.Pow(Mathf.Clamp01(t * 2.4f + 0.01f), 0.7f);
            r *= Mathf.Lerp(1f, 0.72f, Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.24f));
            if (t > 0.86f)   // the head
            {
                float e = (t - 0.86f) / 0.14f;
                r *= (1f + 0.34f * Mathf.Sin(Mathf.Clamp01(e * 1.5f) * 3.14f)) * Mathf.Lerp(1f, 0.52f, Mathf.SmoothStep(0f, 1f, e * 1.05f));
                if (e > 0.8f) r *= Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((e - 0.8f) / 0.2005f, 2f))) + 0.02f;   // a blunt, deep face
            }
            return new Vector2(r * Mathf.Lerp(0.5f, 0.75f, Mathf.Clamp01((t - 0.86f) / 0.1f)), r);
        }

        static Vector3 OarfishUp(float t)
        {
            return Vector3.Cross((OarfishSpine(Mathf.Min(1f, t + 0.004f)) - OarfishSpine(t - 0.004f)).normalized, Vector3.right).normalized;
        }

        // A ribbon of silver, 14 m, that arches out of the sea under a burning crest. "Crown" marks where its lightning leaves.
        static void BuildOarfish(Transform visual)
        {
            Part(visual, "Body", Cached("OarfishBody", () =>
            {
                var m = new SculptMesh();
                m.Sweep(110, 14, Vector3.right, OarfishSpine, OarfishGirth);
                m.Mask(0, OarfishMotion);
                return m.ToMesh("Oarfish");
            }), OarfishSkin);
            Thin(visual, "Crest", Cached("OarfishCrest", () => SculptMesh.Membrane("Oarfish Crest", 200, 3, (x, y) =>
            {
                float t = Mathf.Lerp(0.03f, 0.92f, x);
                float height = (0.5f + 0.45f * Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.25f)) * Mathf.Sin(Mathf.Clamp01(x * 6f) * 1.57f);
                return OarfishSpine(t) + OarfishUp(t) * (OarfishGirth(t).y * 0.92f + y * height);
            }, OarfishMotion)), OarfishFin("OarfishCrest", new Color(0.42f, 0.07f, 0.4f), new Color(0.75f, 0.5f, 1.25f), 0.75f, 110f, 0.7f, 1.1f, 0.09f));

            Vector3 head = OarfishSpine(0.915f), up = OarfishUp(0.915f);
            Material plume = OarfishFin("OarfishPlume", new Color(0.7f, 0.12f, 0.5f), new Color(0.7f, 0.6f, 1.4f), 0.95f, 0f, 0f, 0.3f, 0f);
            Thin(visual, "Plumes", Cached("OarfishPlumes", () =>
            {
                var m = new SculptMesh();
                for (int i = 0; i < 6; i++)
                {
                    float k = i / 5f, len = 4.4f - 1.5f * k, sx = (i % 2 == 0 ? 1f : -1f) * (0.15f + 0.2f * k), phase = i;
                    Vector3 root = head + up * 0.3f + new Vector3(0f, 0f, 0.1f - k * 0.45f);
                    m.Grid(1, 24, (x, y) => root + new Vector3(sx * y * 2f, len * (0.62f * y - 0.62f * y * y) * (1f - 0.4f * k) + 0.12f * Mathf.Sin(y * 9f + phase) * y, -len * (0.12f * y + 0.75f * y * y))
                                            + new Vector3(0f, x - 0.5f, (x - 0.5f) * 0.6f) * (0.17f * Mathf.Sqrt(1f - y) + 0.012f), Vector3.one * 1000f);
                }
                return m.ToMesh("Oarfish Plumes");
            }), plume);
            // A great dark eye with a cold light in it.
            Material socket = Lamp("OarfishSocket", new Color(0.01f, 0.015f, 0.05f), new Color(0.005f, 0.01f, 0.03f)), eye = Lamp("OarfishEye", new Color(0.5f, 0.9f, 1f), new Color(0.5f, 1.1f, 1.5f));
            foreach (float s in BothSides)
            {
                Vector3 at = OarfishSpine(0.95f) + OarfishUp(0.95f) * 0.07f;
                float wide = s * OarfishGirth(0.95f).x;
                // (Both lie flat in the side of its head.)
                GlowPart(visual, "Eye", SmoothBall, socket, at + Vector3.right * (wide * 0.97f), 1f).transform.localScale = new Vector3(0.05f, 0.15f, 0.2f);
                GlowPart(visual, "Eye", SmoothBall, eye, at + Vector3.right * (wide * 0.97f + s * 0.012f), 1f).transform.localScale = new Vector3(0.045f, 0.09f, 0.1f);
            }
            Child(visual, "Crown").transform.localPosition = head + up * 0.85f;
        }

        static Material OarfishSkin
        {
            get
            {
                Material m = Hide("OarfishSkin", new Color(0.18f, 0.25f, 0.44f), new Color(0.5f, 0.58f, 0.8f), new Color(0.35f, 0.9f, 1.4f), new Color(0.25f, 0.42f, 0.95f), 0.36f, 18f, 150f, 0.9f, 1.2f, 1f, 0.028f);
                m.SetFloat("_Mottle", 0.65f); m.SetVector("_Wave", OarfishCoils); m.SetVector("_Swim", new Vector4(0f, OarfishAxis, 0f, 0f));
                return m;
            }
        }

        // Its crest and plumes: they ride the same coils as the body and ripple by themselves.
        static Material OarfishFin(string key, Color root, Color edge, float alpha, float rays, float rayGlow, float edgeGlow, float ripple)
        {
            Material m = Veil(key, root, edge, alpha, rays, rayGlow, edgeGlow);
            m.SetVector("_Wave", OarfishCoils); m.SetVector("_Swim", new Vector4(0f, OarfishAxis, 0f, ripple));
            return m;
        }

        /// <summary>Lightning from x = -0.5 to 0.5 (scale x to its length; drawn for about 17 m): a white-hot thread in a wide glow,
        /// a second one winding round it, and forks that reach down to the water 5 m below.</summary>
        public static GameObject Lightning(Transform parent, int seed)
        {
            const float length = 17f;
            GameObject go = Child(parent, "Bolt");
            Mesh Threads(int part)   // 0 core, 1 glow round it, 2 forks and the winding thread
            {
                var rng = new System.Random(seed);
                var core = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 180f }; var aura = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 180f }; var fine = new MeshBuilder(1) { SmoothGroup = 1, SmoothAngle = 180f };
                Vector3 a = new Vector3(-length * 0.5f, 0f, 0f), b = new Vector3(length * 0.5f, 0f, 0f);
                List<Vector3> main = Jagged(a, b, 1.1f, 5, rng);
                Thread(core, main, 0.05f, 0.05f, 4); Thread(aura, main, 0.17f, 0.17f, 6);
                Thread(fine, Jagged(a, b, 1.7f, 5, rng), 0.022f, 0.022f, 3);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 from = main[Mathf.RoundToInt(main.Count * (0.14f + 0.24f * i + R(rng, -0.05f, 0.05f)))];
                    List<Vector3> fork = Jagged(from, new Vector3(from.x + R(rng, -1.5f, 1.5f), -5.1f, R(rng, -0.5f, 0.5f)), 0.7f, 4, rng);
                    Thread(core, fork, 0.034f, 0.014f, 3); Thread(aura, fork, 0.1f, 0.05f, 5);
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 q = fork[3 + rng.Next(fork.Count - 6)];
                        Thread(fine, Jagged(q, q + new Vector3(R(rng, -1.3f, 1.3f), R(rng, -1.6f, -0.3f), R(rng, -0.6f, 0.6f)), 0.25f, 3, rng), 0.018f, 0.006f, 3);
                    }
                }
                return (part == 0 ? core : part == 1 ? aura : fine).ToMesh("Lightning " + part);
            }
            PropLook.Child(go.transform, "Core", Cached("Bolt" + seed, () => Threads(0)), PropLook.Shared(new Color(0.9f, 1f, 1.25f), 1.7f, 0f));
            PropLook.Child(go.transform, "Glow", Cached("BoltGlow" + seed, () => Threads(1)), LightningGlow);
            PropLook.Child(go.transform, "Threads", Cached("BoltFine" + seed, () => Threads(2)), PropLook.Shared(new Color(0.35f, 0.55f, 1.3f), 1.1f, 0f));
            foreach (Transform t in go.transform) t.localScale = new Vector3(1f / length, 1f, 1f);
            return go;
        }

        // Brightest where we look into its middle, gone at its outline.
        static Material LightningGlow
        {
            get
            {
                Material m;
                if (materials.TryGetValue("LightningGlow", out m) && m != null) return m;
                m = PropLook.Glow(new Color(0.22f, 0.38f, 1.1f), 0f, 0f);
                m.SetFloat("_Soft", 1f);
                materials["LightningGlow"] = m;
                return m;
            }
        }

        static List<Vector3> Jagged(Vector3 a, Vector3 b, float jag, int passes, System.Random rng)
        {
            var pts = new List<Vector3> { a, b };
            for (int pass = 0; pass < passes; pass++, jag *= 0.52f)
                for (int i = pts.Count - 1; i > 0; i--)
                    pts.Insert(i, (pts[i] + pts[i - 1]) * 0.5f + new Vector3(R(rng, -jag, jag) * 0.3f, R(rng, -jag, jag) * 0.6f, R(rng, -jag, jag) * 0.6f));
            return pts;
        }

        static void Thread(MeshBuilder mb, List<Vector3> pts, float r0, float r1, int sides)
        {
            for (int i = 1; i < pts.Count; i++)
                Limb(mb, 0, pts[i - 1], pts[i], Mathf.Lerp(r0, r1, (i - 1f) / (pts.Count - 1)), Mathf.Lerp(r0, r1, i / (pts.Count - 1f)), sides, false);
        }

        // ------------------------------------------------------------------ Aurora Deep: glass squid

        const float SquidArmRoot = -0.28f;

        static void BuildGlassSquid(Transform visual)
        {
            Material skin = Hide("GlassSquidSkin", new Color(0.1f, 0.12f, 0.36f), new Color(0.24f, 0.4f, 0.66f), new Color(0.3f, 1f, 1.3f), new Color(0.35f, 0.85f, 1.5f), 0.45f, 10f, 22f, 0.35f, 0.9f, 0.5f, 0.04f);
            skin.SetFloat("_Spots", 1.6f); skin.SetVector("_SpotCells", new Vector4(14f, 18f));
            skin.SetColor("_Inner", new Color(0.55f, 0.3f, 1.05f)); skin.SetVector("_InnerAt", new Vector4(0.3f, 0.26f));   // the organs, through the glass
            skin.SetVector("_Arms", new Vector4(0f, 0.12f, 0f, 1f)); skin.SetVector("_Swim", new Vector4(0f, 0f, SquidArmRoot, 0f));
            Part(visual, "Body", Cached("GlassSquid", () =>
            {
                var m = new SculptMesh();
                m.Sweep(20, 14, Vector3.right, t => new Vector3(0f, 0f, -0.15f + 1.05f * t),
                        t => Vector2.one * Mathf.Max(0.004f, 0.145f * Mathf.Pow(1f - t, 0.5f) * (0.82f + 0.3f * Mathf.Sin(t * 2.6f + 0.4f)) * Mathf.SmoothStep(0.72f, 1f, t * 9f)));
                m.Sweep(10, 10, Vector3.right, t => new Vector3(0f, 0f, -0.35f + 0.28f * t), t => new Vector2(0.1f, 0.085f) * Mathf.Sqrt(Mathf.Clamp01(1f - (t * 2f - 1f) * (t * 2f - 1f)) + 0.002f), t => 0.3f);   // the head
                for (int i = 0; i < 10; i++)
                {
                    int from = m.Count;
                    bool club = i % 5 == 1;   // two long ones, with a lit pad at the end
                    float a = i / 10f * Mathf.PI * 2f + 0.3f, cx = Mathf.Cos(a), cy = Mathf.Sin(a), len = club ? 1.5f : 0.85f, w = i;
                    m.Sweep(14, 5, Vector3.right, t =>
                    {
                        float q = 1f - t;
                        return new Vector3(cx * (0.045f + 0.075f * Mathf.Sin(q * 2.6f)) + 0.03f * Mathf.Sin(q * 5f + w), cy * (0.04f + 0.065f * Mathf.Sin(q * 2.6f)) + 0.03f * Mathf.Cos(q * 4f + w) * q, SquidArmRoot - q * len);
                    }, t => Vector2.one * (Mathf.Lerp(0.007f, 0.028f, t) + (club ? 0.022f * Mathf.Exp(-Mathf.Pow((t - 0.1f) / 0.07f, 2f)) : 0f)), t => club && t < 0.25f ? 1f : 0.45f);
                    m.Mask(from, (p, uv) => new Vector2(0f, Mathf.Clamp01(1f - uv.y)));
                    m.Phase(i / 10f + 0.3f / (Mathf.PI * 2f), from);
                }
                return m.ToMesh("Glass Squid");
            }), skin);
            Material eye = Lamp("SquidEye", new Color(0.75f, 0.95f, 1f), new Color(0.35f, 0.9f, 1.1f));
            foreach (float s in BothSides) GlowPart(visual, "Eye", SmoothBall, eye, new Vector3(s * 0.088f, 0.012f, -0.2f), 0.07f);
            Thin(visual, "Fins", Cached("GlassSquidFins", () =>
            {
                var m = new SculptMesh();
                foreach (float s in BothSides)
                {
                    float side = s;
                    m.Grid(12, 4, (x, y) => new Vector3(side * (0.04f + 0.38f * y * Mathf.Sin(Mathf.PI * Mathf.Clamp(x, 0.02f, 0.98f))), 0.02f + 0.06f * y, 0.4f + 0.48f * x - 0.12f * y), Vector3.one * 1000f);
                }
                return m.ToMesh("Glass Squid Fins");
            }), Moving(Veil("SquidFin", new Color(0.12f, 0.12f, 0.5f), new Color(0.4f, 1f, 1.2f), 0.55f, 8f, 0.5f, 1.2f), "_Swim", new Vector4(0f, 0f, 9f, 0.05f)));
        }

        // ------------------------------------------------------------------ Kraken Hollow: black smoker

        // Each chimney: x, z, height, radius.
        static readonly Vector4[] Chimneys =
        {
            new Vector4(0f, 0f, 3.6f, 0.62f), new Vector4(0.95f, 0.3f, 2.5f, 0.46f), new Vector4(-0.85f, 0.35f, 1.9f, 0.42f),
            new Vector4(0.3f, -0.85f, 1.35f, 0.38f), new Vector4(-0.55f, -0.7f, 0.8f, 0.36f), new Vector4(1.35f, -0.55f, 0.6f, 0.4f),
        };

        // A cluster of old chimneys with embers in their seams, and the mouth in front of it ("Mouth") that blows:
        // "Jet" and "Steam" stand 1 m high (scaled by BlackSmoker).
        static void BuildSmoker(Transform visual)
        {
            Mesh rock = null, embers = null;
            rock = Cached("SmokerRock", () => SmokerMesh(false));
            embers = Cached("SmokerEmbers", () => SmokerMesh(true));
            Part(visual, "Chimneys", rock, VentRock);
            PropLook.Child(visual, "Embers", embers, PropLook.Shared(new Color(1.15f, 0.3f, 0.05f), 1f, 0.4f));
            Color ember = new Color(0.7f, 0.18f, 0.03f);
            Transform smoke = Thin(visual, "Smoke", Cached("SmokerSmoke", () => SculptMesh.Column("Vent Smoke", 14, 14, v => 0.35f + 1.5f * Mathf.Pow(v, 1.2f), v => new Vector2(1.3f * v * v + 0.25f * Mathf.Sin(v * 7f) * v, 0.7f * v * v))),
                 Vapor("VentSmoke", new Color(0.02f, 0.012f, 0.04f), new Color(0.22f, 0.14f, 0.4f), ember, 1.15f, 1.3f, 0.5f, 0.3f, 0.9f, new Vector2(1.5f, 5f), 0.02f, 0.6f)).transform;
            smoke.localPosition = new Vector3(0f, 3.4f, 0f);
            smoke.localScale = new Vector3(1f, 6f, 1f);

            Transform mouth = Child(visual, "Mouth").transform;
            mouth.localPosition = new Vector3(0f, 0f, -BlackSmoker.MouthAhead);
            Thin(mouth, "Jet", Cached("SmokerJet", () => SculptMesh.Column("Vent Jet", 18, 18, v => 0.55f + 0.95f * Mathf.Pow(v, 1.3f) + 0.55f * Mathf.Exp(-v * 16f))),
                 Vapor("VentJet", new Color(0.2f, 0.12f, 0.5f), new Color(0.85f, 0.75f, 1.25f), new Color(1f, 0.38f, 0.1f), 1.5f, 1.1f, 0.6f, 1f, 3.4f, new Vector2(1.8f, 5f), 0.07f, 0.6f));
            Thin(mouth, "Steam", Cached("SmokerSteam", () => SculptMesh.Column("Vent Steam", 18, 18, v => 0.95f + 1.9f * Mathf.Pow(v, 1.4f) + 1.3f * Mathf.Exp(-v * 14f))),
                 Vapor("VentSteam", new Color(0.06f, 0.04f, 0.18f), new Color(0.4f, 0.34f, 0.8f), new Color(0.35f, 0.1f, 0.04f), 0.75f, 1.8f, 0.5f, 0.6f, 1.6f, new Vector2(1.5f, 4f), 0.05f, 0.7f));
        }

        static Mesh SmokerMesh(bool embers)
        {
            const int rings = 14, around = 12;
            var rng = new System.Random(4);
            var rock = new MeshBuilder(1); var fire = new MeshBuilder(1);
            foreach (Vector4 c in Chimneys)
            {
                var rough = new float[rings + 1, around];
                for (int i = 0; i <= rings; i++) for (int s = 0; s < around; s++) rough[i, s] = R(rng, 0.84f, 1.18f);
                float leanX = R(rng, -0.12f, 0.12f) * c.z, leanZ = R(rng, -0.1f, 0.1f) * c.z;
                Vector3 P(int i, int s)
                {
                    s = (s + around) % around;
                    float t = i / (float)rings, a = s / (float)around * Mathf.PI * 2f;
                    float r = c.w * (0.62f + 1.25f * Mathf.Pow(1f - t, 2.2f)) * rough[i, s] * (1f + 0.13f * Mathf.Sin(t * 17f));
                    return new Vector3(c.x + leanX * t * t + Mathf.Cos(a) * r, -1f + (c.z + 1f) * t, c.y + leanZ * t * t + Mathf.Sin(a) * r);
                }
                for (int i = 0; i < rings; i++)
                    for (int s = 0; s < around; s++)
                    {
                        Vector3 p = P(i, s), outward = p - new Vector3(c.x, p.y, c.y);
                        rock.Triangle(0, p, P(i + 1, s), P(i + 1, s + 1), outward);
                        rock.Triangle(0, p, P(i + 1, s + 1), P(i, s + 1), outward);
                    }
                for (int s = 0; s < around; s++) Limb(fire, 0, P(rings, s), P(rings, s + 1), 0.034f, 0.034f, 4, false);   // the glowing lip
                for (int k = 0; k < 2; k++)   // cracks climbing it
                {
                    int s = rng.Next(around), i = 1 + rng.Next(3);
                    for (int q = 0; q < 6 && i < rings - 1; q++, i++)
                    {
                        int next = s + rng.Next(-1, 2);
                        Limb(fire, 0, P(i, s), P(i + 1, next), 0.036f, 0.024f, 4, false);
                        s = next;
                    }
                }
            }
            return (embers ? fire : rock).ToMesh(embers ? "Vent Embers" : "Vent Chimneys");
        }
    }
}
