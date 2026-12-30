// VesselFx.Legend: the effects made at runtime, and every skin's own dash.
//
//   always    Phoenix   embers rise off the wings and brazier, cinders trail in the wake
//   (Legendary Crane     snow drifts down round the boat, frost glitters in the wake
//   and        Wanderer  green ghost-fire climbs the rigging, spectres trail in the wake
//   Mythic)   Wyrm      star-fire rises off the dragon, a wake of stars, star-breath
//                       from its jaws (the most of all: it is the Mythic)
//
//   on dash   Wayfarer  the spirit lantern flares and lets go a swirl of fireflies
//             Sakura    a gust of petals: the blossom whirls and petals scatter (its trail of petals: VesselFx.Petals)
//             Indigo    a spray of blue-white water off the bow
//             Phoenix   the wings beat twice and catch fire (VesselFx.Motion), flame
//                       feathers stream back, cinders, an orange flash
//             Crane     one deep wingbeat trailing frost, ice shards, a puff of snow
//             Wanderer  see-through ghosts of the ship are left along the dash and fade,
//                       ghost streaks and soul wisps (the "Flying Dutchman" dash)
//             Night     "Afterburner": the engine's shutters spin up, the fins fold back and
//             Blade     a straight blue-to-pink plume with standing shock diamonds stabs out
//                       behind, longer than the boat, shooting ions (VesselFx.Engine)
//             Wyrm      "Starfall Surge", in the colours of its form (pearl, gold, fire):
//                       the dragon turns comet. A pillar of starlight
//                       stands up through it, its jaws blaze into a comet's head, its
//                       wings give one great downbeat shedding stardust, ribbons of light
//                       stream from wing tips, tail and head along the dash, and
//                       stars fall from the sky round its path, bursting into sparks on
//                       the sea (VesselFx.Surge); star streaks, starbursts, a flash
//
// The Shipyard preview shows a dash every few seconds, so it can be seen before buying.
// Every particle is a soft round dot or a star flare (StarlitAbilityFx), never a square,
// and nothing is a flat disc on the water.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        const float EchoLife = 0.6f, PulseTime = 0.75f, DemoEvery = 4.5f;
        static readonly int FxColorId = Shader.PropertyToID("_Color");
        static readonly int FxFadeId = Shader.PropertyToID("_Fade");

        class Echo
        {
            public Transform root;
            public MeshRenderer[] rends;
            public float born = -10f;
            public Color color;
            public Vector3 offset;
        }

        bool fancy, mythic, listening, hasDash;
        int echoCount, burstACount = 30, burstBCount = 22;
        float burstSpeed = 1f;
        Transform burstFrom;
        Transform fxRoot;
        float k = 1f;                                  // world metres per vessel unit
        Bounds body;                                   // the vessel in metres, in its own frame
        readonly List<ParticleSystem> wakes = new List<ParticleSystem>();
        readonly List<Echo> echoes = new List<Echo>();
        ParticleSystem burstA, burstB, breath;
        Transform mouth;
        Light flash;
        Color flashColor = Color.white;
        float dashAt = -10f, nextDemoAt, spinAngle;
        Vector3 dashDir = Vector3.forward;
        int echoesLeft, echoNext, demoCount;
        float nextEchoAt;
        MaterialPropertyBlock echoBlock;

        float Now { get { return previewCamera != null ? Time.unscaledTime : Time.time; } }

        /// <summary>1 the moment the boat dashes, easing to 0 over PulseTime.</summary>
        float DashPulse
        {
            get
            {
                float a = (Now - dashAt) / PulseTime;
                return a < 0f || a >= 1f ? 0f : (1f - a) * (1f - a);
            }
        }

        // ------------------------------------------------------------------ set up

        void BeginLegend()
        {
            BoatSkin skin = BoatSkins.Find(skinId);
            if (skin == null) return;
            fancy = skin.rarity >= Rarity.Legendary;
            mythic = skin.rarity >= Rarity.Mythic;
            k = Mathf.Max(0.01f, transform.lossyScale.x);
            if (!MeasureBody()) { fancy = false; return; }

            var go = new GameObject("FX Particles") { layer = gameObject.layer };
            fxRoot = go.transform;
            fxRoot.SetParent(transform, false);
            fxRoot.localScale = Vector3.one / k;        // children work in metres

            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == "FX Anchor Breath") { mouth = t; break; }

            Vector3 c = body.center, s = body.size;
            Vector3 stern = new Vector3(c.x, WaterY + 0.08f, body.min.z + s.z * 0.12f);
            Vector3 sternBox = new Vector3(s.x * 0.6f, 0.08f, s.z * 0.18f);
            switch (skinId)
            {
                case "phoenix":
                    flashColor = new Color(1f, 0.3f, 0.2f);
                    Ambient("FX Embers", c + Vector3.up * s.y * 0.1f, Vector3.Scale(s, new Vector3(0.8f, 0.5f, 0.7f)), 0f, new Color(2.8f, 0.5f, 0.25f),
                        Grad(new Color(1f, 0.7f, 0.5f), new Color(1f, 0.2f, 0.12f), new Color(0.8f, 0.06f, 0.06f)), 34f, new Vector2(1f, 2f), new Vector2(0.07f, 0.17f), new Vector2(0.5f, 1.2f), 0.3f, true);
                    Ambient("FX Cinder Wake", stern, sternBox, 0f, new Color(2.6f, 0.4f, 0.22f),
                        Grad(new Color(1f, 0.45f, 0.3f), new Color(0.9f, 0.1f, 0.08f)), 24f, new Vector2(0.8f, 1.4f), new Vector2(0.08f, 0.18f), new Vector2(0.05f, 0.25f), 0.2f, true);
                    burstA = Burst("FX Flame Feathers", 0f, new Color(3f, 0.55f, 0.28f), Grad(new Color(1f, 0.7f, 0.5f), new Color(0.9f, 0.1f, 0.08f)), new Vector2(0.35f, 0.6f), new Vector2(0.12f, 0.22f), true);
                    burstB = Burst("FX Cinders", 0f, new Color(2.8f, 0.45f, 0.25f), Grad(new Color(1f, 0.45f, 0.3f), new Color(0.9f, 0.12f, 0.08f)), new Vector2(0.8f, 1.3f), new Vector2(0.06f, 0.12f), false);
                    if (SetupWings(2f, 0.72f, 30f))
                    {
                        bodyFx = Burst("FX Wing Fire", 0f, new Color(3f, 0.55f, 0.28f), Grad(new Color(1f, 0.72f, 0.55f), new Color(1f, 0.2f, 0.12f), new Color(0.8f, 0.06f, 0.06f)), new Vector2(0.35f, 0.65f), new Vector2(0.2f, 0.42f), false);
                        bodyRate = 420;
                    }
                    break;
                case "crane":
                    flashColor = new Color(0.6f, 0.85f, 1f);
                    Ambient("FX Snow", new Vector3(c.x, body.max.y + 0.3f, c.z), new Vector3(s.x * 1.1f, 0.3f, s.z * 1.1f), 0f, new Color(1.4f, 1.7f, 2.2f),
                        Grad(Color.white, new Color(0.75f, 0.88f, 1f)), 22f, new Vector2(2.6f, 3.6f), new Vector2(0.05f, 0.1f), new Vector2(-0.35f, -0.2f), 0.25f, false);
                    Ambient("FX Frost Wake", stern, sternBox, 2f, new Color(1.6f, 2.2f, 3f),
                        Grad(Color.white, new Color(0.6f, 0.85f, 1f)), 18f, new Vector2(0.7f, 1.3f), new Vector2(0.15f, 0.3f), new Vector2(0f, 0.05f), 0f, true);
                    burstA = Burst("FX Ice Shards", 0f, new Color(1.2f, 1.9f, 2.8f), Grad(Color.white, new Color(0.6f, 0.85f, 1f)), new Vector2(0.3f, 0.5f), new Vector2(0.1f, 0.18f), true);
                    burstB = Burst("FX Snow Puff", 0f, new Color(1.2f, 1.5f, 2f), Grad(Color.white, new Color(0.8f, 0.9f, 1f)), new Vector2(0.7f, 1.2f), new Vector2(0.1f, 0.22f), false);
                    if (SetupWings(1f, 1f, 36f))
                    {
                        bodyFx = Burst("FX Wing Frost", 2f, new Color(1.3f, 1.9f, 2.8f), Grad(Color.white, new Color(0.7f, 0.9f, 1f)), new Vector2(0.5f, 0.9f), new Vector2(0.12f, 0.24f), false);
                        bodyRate = 220;
                    }
                    break;
                case "wanderer":
                    flashColor = new Color(0.4f, 1f, 0.7f);
                    Ambient("FX Ghost Fire", c, Vector3.Scale(s, new Vector3(0.7f, 0.6f, 0.8f)), 0f, new Color(0.5f, 2.4f, 1.3f),
                        Grad(new Color(0.6f, 1f, 0.8f), new Color(0.3f, 1f, 0.55f)), 16f, new Vector2(1.6f, 2.6f), new Vector2(0.1f, 0.24f), new Vector2(0.2f, 0.5f), 0.35f, true);
                    Ambient("FX Spectre Wake", stern, sternBox, 0f, new Color(0.35f, 1.6f, 1f),
                        Grad(new Color(0.5f, 1f, 0.8f), new Color(0.3f, 0.8f, 0.6f)), 14f, new Vector2(1.2f, 2f), new Vector2(0.12f, 0.28f), new Vector2(0.1f, 0.3f), 0.3f, true);
                    burstA = Burst("FX Ghost Streaks", 0f, new Color(0.5f, 2.6f, 1.4f), Grad(new Color(0.7f, 1f, 0.85f), new Color(0.3f, 1f, 0.6f)), new Vector2(0.35f, 0.6f), new Vector2(0.1f, 0.2f), true);
                    burstB = Burst("FX Soul Wisps", 0f, new Color(0.45f, 2.2f, 1.2f), Grad(new Color(0.6f, 1f, 0.8f), new Color(0.3f, 0.9f, 0.6f)), new Vector2(1f, 1.6f), new Vector2(0.1f, 0.2f), false);
                    echoCount = 2;
                    break;
                case "wyrm":
                    DragonColours();
                    flashColor = Color.Lerp(Color.white, dragonB / dragonB.maxColorComponent, 0.6f);
                    Ambient("FX Starfire", new Vector3(c.x, c.y - s.y * 0.1f, c.z), Vector3.Scale(s, new Vector3(0.8f, 0.6f, 0.85f)), 0f, dragonA * 0.85f,
                        Stars(), 42f, new Vector2(1.6f, 3f), new Vector2(0.05f, 0.13f), new Vector2(0.15f, 0.4f), 0.2f, true);
                    Ambient("FX Star Wake", stern, new Vector3(s.x * 0.8f, 0.1f, s.z * 0.22f), 2f, dragonA * 0.8f,
                        Stars(), 30f, new Vector2(0.9f, 1.6f), new Vector2(0.15f, 0.32f), new Vector2(0f, 0.08f), 0f, true);
                    burstA = Burst("FX Star Streaks", 0f, dragonB, Stars(), new Vector2(0.35f, 0.65f), new Vector2(0.1f, 0.2f), true);
                    burstB = Burst("FX Starbursts", 2f, dragonB * 0.65f, Stars(), new Vector2(0.45f, 0.8f), new Vector2(0.22f, 0.4f), false);
                    if (mouth != null) breath = Breath();
                    burstACount = 44;
                    burstBCount = 18;
                    burstSpeed = 1.7f;
                    if (SetupWings(1f, 0.95f, 32f) || SetupSerpent())
                    {
                        bodyFx = Burst("FX Stardust", 0f, dragonB * 0.9f, Stars(), new Vector2(0.5f, 1f), new Vector2(0.08f, 0.18f), false);
                        bodyRate = 320;
                    }
                    SetupSurge();
                    break;
                case "nightblade":
                    flashColor = new Color(0.65f, 0.4f, 1f);
                    Ambient("FX Neon Wake", stern, sternBox, 0f, new Color(1.5f, 0.6f, 1.8f),
                        Grad(new Color(1f, 0.3f, 0.75f), new Color(0.35f, 0.9f, 1f)), 20f, new Vector2(0.6f, 1.2f), new Vector2(0.05f, 0.12f), new Vector2(0.02f, 0.2f), 0.15f, true);
                    SetupEngine();
                    echoCount = GhostCount;                      // (left behind in Bullet Time only)
                    break;
                case "sakura":
                    burstB = Burst("FX Petal Gust", 0f, new Color(2.2f, 1.1f, 1.5f), Grad(new Color(1f, 0.85f, 0.92f), new Color(1f, 0.55f, 0.72f), new Color(0.95f, 0.4f, 0.6f)), new Vector2(0.9f, 1.5f), new Vector2(0.06f, 0.12f), false);
                    burstACount = 0;
                    burstBCount = 46;
                    burstSpeed = 1.6f;
                    SetupPetalTrail();
                    break;
                case "indigo":
                    burstB = Burst("FX Spray", 0f, new Color(1.2f, 1.6f, 2.4f), Grad(Color.white, new Color(0.6f, 0.75f, 1f), new Color(0.35f, 0.5f, 1f)), new Vector2(0.4f, 0.8f), new Vector2(0.05f, 0.11f), false);
                    burstACount = 0;
                    burstBCount = 40;
                    burstSpeed = 2.2f;
                    break;
                case "wayfarer":
                    burstB = Burst("FX Fireflies", 0f, new Color(2.4f, 1.6f, 0.6f), Grad(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.75f, 0.35f)), new Vector2(0.9f, 1.6f), new Vector2(0.04f, 0.08f), false);
                    foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == "FX Lantern") { burstFrom = t; break; }
                    burstACount = 0;
                    burstBCount = 16;
                    break;
                default:
                    fancy = false;
                    return;
            }
            hasDash = true;
            if (!fancy) { Listen(); return; }

            var lg = new GameObject("FX Dash Flash") { layer = gameObject.layer };
            lg.transform.SetParent(fxRoot, false);
            lg.transform.localPosition = skinId == "nightblade" ? new Vector3(c.x, c.y + s.y * 0.35f, body.min.z - 0.7f) : c + Vector3.up * s.y * 0.2f;
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = flashColor;
            flash.range = Mathf.Max(5f, s.z * 1.4f);
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;

            for (int i = 0; i < echoCount; i++)
            {
                Echo e = MakeEcho(i);
                if (e != null) echoes.Add(e);
            }
            Listen();
        }

        void Listen()
        {
            if (previewCamera == null && GetComponentInParent<BoatController>() != null)
            {
                BoatController.OnDash += HandleDash;
                listening = true;
            }
            else nextDemoAt = Now + 1.5f;
        }

        /// <summary>The waterline in metres in the vessel's frame (the hull's waterline is 0.18 of its units; BoatModel may lift the vessel).</summary>
        float WaterY { get { return (0.18f - transform.localPosition.y) / Mathf.Max(0.01f, transform.localScale.y) * k; } }

        bool MeasureBody()
        {
            bool any = false;
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("FX ") || r.name.StartsWith("Sea Mask") || r.transform.parent != transform) continue;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) continue;
                Bounds mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    p = transform.InverseTransformPoint(r.transform.TransformPoint(p)) * k;
                    if (!any) { body = new Bounds(p, Vector3.zero); any = true; } else body.Encapsulate(p);
                }
            }
            return any;
        }

        void OnDestroyLegend()
        {
            if (listening) BoatController.OnDash -= HandleDash;
            listening = false;
            foreach (Echo e in echoes) if (e.root != null) Destroy(e.root.gameObject);
            echoes.Clear();
            OnDestroyMotion();
            DestroyPetalTrail();
            DestroyEngine();
        }

        // ------------------------------------------------------------------ particle systems

        static Gradient Grad(params Color[] cs)
        {
            var g = new Gradient();
            var keys = new GradientColorKey[cs.Length];
            for (int i = 0; i < cs.Length; i++) keys[i] = new GradientColorKey(cs[i], cs.Length == 1 ? 0f : i / (float)(cs.Length - 1));
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        // The dragon's light, brightest first: pearl and moon-gold, then gold, then gold and fire. Each
        // form keeps the last one's colour and adds its own, as its body does.
        Color dragonA = Color.white, dragonB = Color.white;

        void DragonColours()
        {
            Color pearl = new Color(1.5f, 1.45f, 1.6f), moon = new Color(1.8f, 1.5f, 1.1f), gold = new Color(2.6f, 1.75f, 0.65f), fire = new Color(2.8f, 0.85f, 0.18f);
            dragonA = form >= 3 ? gold : form == 2 ? moon : pearl;
            dragonB = form >= 3 ? fire : form == 2 ? gold : moon;
        }

        Gradient Stars()
        {
            Color white = new Color(1f, 0.98f, 0.95f), gold = new Color(1f, 0.8f, 0.4f);
            if (form >= 3) return Grad(gold, new Color(1f, 0.5f, 0.15f), white, gold);
            if (form == 2) return Grad(white, gold, new Color(1f, 0.9f, 0.65f), white);
            return Grad(white, new Color(1f, 0.88f, 0.92f), new Color(1f, 0.93f, 0.75f), white);
        }

        ParticleSystem NewSystem(string name, Transform parent, Vector3 at, float mode, Color hdr, Gradient colors, bool world, int max)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = previewCamera != null;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = BoatSkinFx.FxMaterial(mode, hdr);
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            rend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return ps;
        }

        /// <summary>An always-on system: a box of motes that drift up (or down), left behind in the wake when 'world'.</summary>
        void Ambient(string name, Vector3 at, Vector3 box, float mode, Color hdr, Gradient colors, float rate, Vector2 life, Vector2 size, Vector2 rise, float noise, bool world)
        {
            ParticleSystem ps = NewSystem(name, fxRoot, at, mode, hdr, colors, world, Mathf.CeilToInt(rate * life.y * 1.3f) + 8);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            var em = ps.emission; em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.8f;
                n.scrollSpeed = 0.4f;
            }
            ps.Play();
            if (world) wakes.Add(ps);
        }

        /// <summary>A system that only emits when told to (the dash burst).</summary>
        ParticleSystem Burst(string name, float mode, Color hdr, Gradient colors, Vector2 life, Vector2 size, bool stretch)
        {
            ParticleSystem ps = NewSystem(name, fxRoot, Vector3.zero, mode, hdr, colors, true, 120);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100f;
            limit.drag = stretch ? 2.4f : 1.6f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            if (stretch)
            {
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.08f;
                r.lengthScale = 1.6f;
            }
            ps.Play();
            return ps;
        }

        ParticleSystem Breath()
        {
            var holder = new GameObject("FX Breath Holder") { layer = gameObject.layer };
            holder.transform.SetParent(mouth, false);
            holder.transform.localScale = Vector3.one / Mathf.Max(0.01f, mouth.lossyScale.x);
            ParticleSystem ps = NewSystem("FX Star Breath", holder.transform, Vector3.zero, 0f, new Color(1.4f, 2f, 2.6f),
                Grad(new Color(0.6f, 0.95f, 1f), new Color(0.85f, 0.95f, 1f), new Color(0.6f, 0.7f, 1f)), true, 160);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            var em = ps.emission; em.rateOverTime = 26f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.03f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            ps.Play();
            wakes.Add(ps);
            return ps;
        }

        // ------------------------------------------------------------------ dash

        void HandleDash()
        {
            BoatController boat = BoatController.Instance;
            Vector3 d = boat != null ? boat.DashDirection : Vector3.forward;
            StartDash(d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward);
        }

        void StartDash(Vector3 dir)
        {
            if (!hasDash) return;
            dashAt = Now;
            dashDir = dir;
            echoesLeft = skinId == "nightblade" ? 0 : echoes.Count;
            echoNext = 0;
            nextEchoAt = dashAt;
            EmitBurst();
            DropLeaves(26, -dir * 1.5f + Vector3.up * 0.8f, 2.4f);
            StartSurge();
        }

        void EmitBurst()
        {
            Vector3 c = burstFrom != null ? burstFrom.position : transform.TransformPoint(body.center / k);
            Vector3 back = -(transform.rotation * Vector3.forward);
            Vector3 away = dashDir.z > 0.4f ? back : -dashDir;       // streaks fly back from a forward dash, opposite a sideways one
            float len = body.size.z, beam = body.size.x, height = body.size.y;
            if (burstFrom != null) { len = beam = height = 0.35f; }
            var ep = new ParticleSystem.EmitParams();
            if (burstA != null)
            {
                int n = burstACount;
                for (int i = 0; i < n; i++)
                {
                    ep.position = c + transform.rotation * new Vector3(Random.Range(-0.5f, 0.5f) * beam, Random.Range(-0.3f, 0.4f) * height, Random.Range(-0.5f, 0.5f) * len);
                    ep.velocity = (away + Random.insideUnitSphere * 0.5f + Vector3.up * 0.25f).normalized * Random.Range(3f, 6.5f);
                    burstA.Emit(ep, 1);
                }
            }
            if (burstB != null)
            {
                int n = burstBCount;
                for (int i = 0; i < n; i++)
                {
                    ep.position = c + transform.rotation * new Vector3(Random.Range(-0.6f, 0.6f) * beam, Random.Range(-0.2f, 0.5f) * height, Random.Range(-0.5f, 0.5f) * len);
                    Vector3 v = Random.insideUnitSphere;
                    v.y = Mathf.Abs(v.y) * 1.4f;
                    ep.velocity = v * Random.Range(0.6f, 1.5f * burstSpeed) + away * 0.6f;
                    burstB.Emit(ep, 1);
                }
            }
            if (breath != null)
            {
                for (int i = 0; i < 70; i++)
                {
                    ep.position = mouth.position;
                    ep.velocity = (mouth.forward + Random.insideUnitSphere * 0.25f).normalized * Random.Range(1.5f, 3.5f);
                    breath.Emit(ep, 1);
                }
            }
        }

        Echo MakeEcho(int index)
        {
            Material mat = BoatSkinFx.GhostMaterial(false);
            if (mat == null) return null;
            var go = new GameObject("FX Dash Echo " + index) { layer = gameObject.layer };
            // Echoes are left where the boat was: in the world at sea, on the stage in the preview.
            if (previewCamera != null) go.transform.SetParent(transform.parent != null && transform.parent.parent != null ? transform.parent.parent : transform, false);
            var rends = new List<MeshRenderer>();
            foreach (MeshRenderer src in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (src.name.StartsWith("FX ") || src.name.StartsWith("Sea Mask") || src.transform.parent != transform) continue;
                MeshFilter f = src.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) continue;
                var part = new GameObject(src.name) { layer = gameObject.layer };
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = src.transform.localPosition;
                part.transform.localRotation = src.transform.localRotation;
                part.transform.localScale = src.transform.localScale;
                part.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                MeshRenderer r = part.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, f.sharedMesh.subMeshCount)];
                for (int s = 0; s < mats.Length; s++) mats[s] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                rends.Add(r);
            }
            if (rends.Count == 0) { Destroy(go); return null; }
            go.SetActive(false);
            return new Echo { root = go.transform, rends = rends.ToArray() };
        }

        Color EchoColor(int i)
        {
            switch (skinId)
            {
                case "phoenix": return i == 0 ? new Color(2.8f, 0.5f, 0.25f) : new Color(2f, 0.2f, 0.18f);
                case "crane": return i == 0 ? new Color(1.1f, 1.7f, 2.8f) : new Color(1.6f, 1.9f, 2.4f);
                case "nightblade": return i % 2 == 0 ? new Color(0.1f, 0.75f, 1.1f) : new Color(1.05f, 0.12f, 0.7f);
                case "wanderer": return i == 0 ? new Color(0.4f, 2.4f, 1.3f) : new Color(0.3f, 1.8f, 1.6f);
                default:
                {
                    Color[] aurora = { new Color(0.4f, 1.9f, 2.4f), new Color(1.5f, 0.8f, 2.6f), new Color(2.4f, 1.8f, 0.8f), new Color(0.8f, 1.2f, 2.8f) };
                    return aurora[i % aurora.Length];
                }
            }
        }

        void SpawnEcho(Echo e, int i)
        {
            e.born = Now;
            e.color = EchoColor(i);
            // The preview boat stands still, so space its echoes out behind it along the dash.
            e.offset = previewCamera != null ? -dashDir * (0.45f * (i + 1)) : Vector3.zero;
            Transform root = e.root;
            if (previewCamera != null)
            {
                root.localPosition = root.parent.InverseTransformPoint(transform.position + transform.rotation * e.offset);
                root.rotation = transform.rotation;
                root.localScale = Vector3.one * (transform.lossyScale.x / Mathf.Max(0.0001f, root.parent.lossyScale.x));
            }
            else
            {
                root.SetPositionAndRotation(transform.position, transform.rotation);
                root.localScale = transform.lossyScale;
            }
            root.gameObject.SetActive(true);
        }

        Vector3 WakeDrift()
        {
            if (previewCamera != null) return -(transform.rotation * Vector3.forward) * 1.6f;
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 4f;
            return new Vector3(0f, 0f, -tide * 0.9f);
        }

        // ------------------------------------------------------------------ every frame

        void UpdateLegend(float dt)
        {
            if (!hasDash) return;
            float now = Now;
            if (!listening && now >= nextDemoAt)
            {
                nextDemoAt = now + DemoEvery;
                StartDash(demoCount++ % 2 == 0 ? Vector3.right : Vector3.forward);
            }

            UpdateMotion(dt);
            UpdateSurge(dt);
            UpdateEngine(dt);
            UpdatePetalTrail(dt);

            // trails drift back with the sea
            Vector3 drift = WakeDrift();
            for (int i = 0; i < wakes.Count; i++)
            {
                ParticleSystem ps = wakes[i];
                if (ps == null) continue;
                var vel = ps.velocityOverLifetime;
                if (!vel.enabled) { vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); }
                bool rising = vel.y.mode == ParticleSystemCurveMode.TwoConstants;
                vel.x = rising ? new ParticleSystem.MinMaxCurve(drift.x - 0.08f, drift.x + 0.08f) : new ParticleSystem.MinMaxCurve(drift.x);
                vel.z = rising ? new ParticleSystem.MinMaxCurve(drift.z - 0.08f, drift.z + 0.08f) : new ParticleSystem.MinMaxCurve(drift.z);
            }

            // echoes appear one after another along the dash, then fade and drift aft
            while (echoesLeft > 0 && now >= nextEchoAt && echoNext < echoes.Count)
            {
                SpawnEcho(echoes[echoNext], echoNext);
                echoNext++;
                echoesLeft--;
                nextEchoAt = now + (mythic ? 0.045f : 0.07f);
            }
            if (echoBlock == null) echoBlock = new MaterialPropertyBlock();
            float life = mythic ? EchoLife * 1.2f : EchoLife;
            for (int i = 0; i < echoes.Count; i++)
            {
                Echo e = echoes[i];
                if (e.root == null || !e.root.gameObject.activeSelf) continue;
                float a = (now - e.born) / life;
                if (a >= 1f) { e.root.gameObject.SetActive(false); continue; }
                float fade = (1f - a) * (1f - a) * (mythic ? 0.6f : 0.5f);
                e.root.position += (drift * 0.6f + Vector3.up * 0.15f) * dt;
                Color col = mythic ? Color.Lerp(e.color, EchoColor(i + 1), a) : e.color;
                echoBlock.SetColor(FxColorId, col * AbilityFx.Intensity);
                echoBlock.SetFloat(FxFadeId, fade);
                foreach (MeshRenderer r in e.rends) if (r != null) r.SetPropertyBlock(echoBlock);
            }

            float pulse = DashPulse;
            if (flash != null)
            {
                flash.enabled = pulse > 0.01f;
                flash.intensity = pulse * (mythic ? 4.5f : 3f);
                if (mythic) flash.color = Color.Lerp(flashColor, EchoColor(Mathf.FloorToInt(now * 6f)), 0.5f);
            }
        }
    }
}
