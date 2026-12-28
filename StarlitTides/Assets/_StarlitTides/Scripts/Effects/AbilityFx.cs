// AbilityFx: layered light effects for the abilities, stuns and hits.
//
// A good impact reads in layers, each on its own timing: a flash first (a
// star flare, gone in a few frames), a pool of light spreading over the
// water, sparks thrown out that die just after it, and a few motes of light
// drifting up afterwards. Nothing is laid flat on the water: discs of light
// there read as round underglow circles.
//
// No outlined rings on the water: a ring there means an attack is coming
// (the sea's lashes, boss strikes), so the player's own light stays soft.
//
//   AbilityFx.Flare(pos, size, colour)          hot star flare, faces the camera
//   AbilityFx.Shockwave / Reticle               no longer draw anything (see below)
//   AbilityFx.Pillar(pos, height, colour)       a shaft of light standing up
//   AbilityFx.Sparks(pos, n, colour, speed)     streaks thrown out, falling
//   AbilityFx.Motes(pos, n, colour, radius)     soft lights drifting up
//   AbilityFx.Glow(pos, size, colour, t)        a soft glow that fades
//   AbilityFx.Halo(parent, size, colour)        a lasting glow on something
//
// Colours are HDR (above 1 blooms). Everything is drawn with the procedural
// StarlitTides/AbilityFx shader (Resources), quads are pooled, and sparks and
// motes are two shared particle systems. Effects run on game time, so they
// freeze with the pause menu and the level-up screen.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public class AbilityFx : MonoBehaviour
    {
        static AbilityFx instance;

        /// <summary>Overall brightness of every effect (the colours passed in are multiplied by it).</summary>
        public static float Intensity = 0.6f;

        enum Kind { Ring, Flare, Pillar, Glow, Reticle }

        class Fx
        {
            public Kind kind;
            public GameObject go;
            public MeshRenderer renderer;
            public Vector3 pos;
            public Color color;
            public float age, life, size, height;
            public bool active;
        }

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FadeId = Shader.PropertyToID("_Fade"), PullId = Shader.PropertyToID("_Pull");

        Shader shader;
        Mesh quad;
        Material dotMat, flareMat, beamMat, ribbonMat;
        readonly List<Fx> effects = new List<Fx>();
        MaterialPropertyBlock block;
        ParticleSystem sparks, motes;

        // ------------------------------------------------------------------ public API

        /// <summary>Makes sure the effects (and the boat-hit burst) are set up.</summary>
        public static void Ensure() { Get(); }

        static AbilityFx Get()
        {
            if (instance != null) return instance;
            GameObject go = new GameObject("Ability Fx");
            instance = go.AddComponent<AbilityFx>();
            return instance;
        }

        // Shockwave and Reticle draw nothing now: each laid a flat disc of light on the water, which
        // read as a round underglow circle under every hit, stun and ability. Kept so callers still compile.
        public static void Shockwave(Vector3 pos, float radius, Color color, float life = 0.55f) { }

        public static void Reticle(Vector3 pos, float radius, Color color, float life) { }

        public static void Flare(Vector3 pos, float size, Color color, float life = 0.3f)
        {
            Fx fx = Get().Spawn(Kind.Flare, pos, color, life);
            if (fx != null) fx.size = size;
        }

        public static void Glow(Vector3 pos, float size, Color color, float life = 0.5f)
        {
            Fx fx = Get().Spawn(Kind.Glow, pos, color, life);
            if (fx != null) fx.size = size;
        }

        public static void Pillar(Vector3 pos, float height, float width, Color color, float life = 0.45f)
        {
            Fx fx = Get().Spawn(Kind.Pillar, OnWater(pos), color, life);
            if (fx == null) return;
            fx.size = width; fx.height = height;
        }

        /// <summary>Streaks of light thrown out from a point; 'up' tilts them skyward (0 flat, 1 straight up).</summary>
        public static void Sparks(Vector3 pos, int count, Color color, float speed = 8f, float up = 0.45f, float size = 0.24f)
        {
            AbilityFx fx = Get();
            if (fx.sparks == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 flat = Random.insideUnitCircle.normalized;
                Vector3 dir = new Vector3(flat.x, Mathf.Lerp(0.05f, 1f, up * Random.Range(0.4f, 1.3f)), flat.y).normalized;
                e.position = pos + dir * 0.15f;
                e.velocity = dir * speed * Random.Range(0.45f, 1.1f);
                e.startColor = color * Intensity * Random.Range(0.7f, 1.2f);
                e.startSize = size * Random.Range(0.6f, 1.4f);
                e.startLifetime = Random.Range(0.25f, 0.6f);
                fx.sparks.Emit(e, 1);
            }
        }

        /// <summary>Soft lights that drift up and fade, spread over a disc.</summary>
        public static void Motes(Vector3 pos, int count, Color color, float radius = 1f, float rise = 1.2f, float size = 0.4f)
        {
            AbilityFx fx = Get();
            if (fx.motes == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 c = Random.insideUnitCircle * radius;
                e.position = pos + new Vector3(c.x, Random.Range(0.1f, 0.8f), c.y);
                e.velocity = new Vector3(Random.Range(-0.3f, 0.3f), rise * Random.Range(0.5f, 1.3f), Random.Range(-0.3f, 0.3f));
                e.startColor = color * Intensity * Random.Range(0.6f, 1.1f);
                e.startSize = size * Random.Range(0.5f, 1.3f);
                e.startLifetime = Random.Range(0.8f, 1.8f);
                fx.motes.Emit(e, 1);
            }
        }

        /// <summary>Air coming up from something sinking: small pale bubbles that pop just over the water.</summary>
        public static void Bubbles(Vector3 pos, float radius, int count)
        {
            AbilityFx fx = Get();
            if (fx.motes == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 c = Random.insideUnitCircle * radius;
                Vector3 p = pos + new Vector3(c.x, 0f, c.y);
                p.y = AbilitySystem.WaterHeight(p) + 0.05f;
                e.position = p;
                e.velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.3f, 0.9f), Random.Range(-0.2f, 0.2f));
                e.startColor = new Color(0.75f, 1.05f, 1.25f) * Intensity * Random.Range(0.6f, 1.1f);
                e.startSize = Random.Range(0.1f, 0.26f);
                e.startLifetime = Random.Range(0.35f, 0.8f);
                fx.motes.Emit(e, 1);
            }
        }

        /// <summary>A lasting soft glow that follows 'parent' and faces the camera. Tint it with SetHalo.</summary>
        public static MeshRenderer Halo(Transform parent, float size, Color color)
        {
            AbilityFx fx = Get();
            GameObject go = fx.MakeQuad("Halo", fx.dotMat);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<FaceCamera>();
            go.SetActive(true);
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            SetHalo(r, color);
            return r;
        }

        /// <summary>'pull': metres nearer to the camera it is depth-tested, so the sea doesn't cut a halo at the waterline in half.</summary>
        public static void SetHalo(MeshRenderer halo, Color color, float pull = 0f)
        {
            if (halo == null) return;
            AbilityFx fx = Get();
            fx.block.Clear();
            fx.block.SetColor(ColorId, color * Intensity);
            fx.block.SetFloat(FadeId, 1f);
            if (pull > 0f) fx.block.SetFloat(PullId, pull);
            halo.SetPropertyBlock(fx.block);
        }

        /// <summary>For trails and lines: soft across their width; fade them with vertex colour.</summary>
        public static Material RibbonMaterial { get { return Get().ribbonMat; } }

        /// <summary>The usual burst on a creature that gets stunned.</summary>
        public static void StunBurst(Vector3 pos)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStun(pos);
            Color c = new Color(1.2f, 1.7f, 2.4f);
            Vector3 p = pos + Vector3.up * 0.9f;
            Flare(p, 2.2f, c, 0.22f);
            Sparks(p, 12, c, 5f, 0.7f, 0.18f);
            Shockwave(pos, 1.8f, c * 0.7f, 0.4f);
        }

        static Vector3 OnWater(Vector3 p)
        {
            p.y = AbilitySystem.WaterHeight(p) + 0.12f;
            return p;
        }

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            block = new MaterialPropertyBlock();
            shader = Resources.Load<Shader>("StarlitAbilityFx");
            if (shader == null) Debug.LogWarning("[AbilityFx] StarlitAbilityFx shader not found in Resources.");
            quad = MakeQuadMesh();
            dotMat = MakeMaterial(0f);
            flareMat = MakeMaterial(2f);
            beamMat = MakeMaterial(3f);
            ribbonMat = MakeMaterial(4f);
            sparks = MakeParticles("Sparks", true);
            motes = MakeParticles("Motes", false);
            BoatController.OnHit += HandleBoatHit;
        }

        void OnDestroy()
        {
            BoatController.OnHit -= HandleBoatHit;
            if (instance == this) instance = null;
            foreach (Material m in new[] { dotMat, flareMat, beamMat, ribbonMat }) if (m != null) Destroy(m);
            if (quad != null) Destroy(quad);
        }

        // The boat takes a hit: a hot flash and sparks.
        void HandleBoatHit(Obstacle obstacle)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 p = boat.transform.position;
            Vector3 toward = obstacle != null ? Vector3.Lerp(p, obstacle.transform.position, 0.35f) : p;
            Color hot = new Color(2.6f, 0.9f, 0.5f);
            Flare(toward + Vector3.up * 0.8f, 4f, hot, 0.22f);
            Shockwave(p, 3.2f, new Color(2f, 0.5f, 0.4f), 0.45f);
            Sparks(toward + Vector3.up * 0.6f, 26, hot, 9f, 0.55f, 0.22f);
        }

        Material MakeMaterial(float mode)
        {
            Material m = new Material(shader != null ? shader : Shader.Find("Hidden/InternalErrorShader"));
            m.SetFloat("_Mode", mode);
            m.hideFlags = HideFlags.DontSave;
            return m;
        }

        static Mesh MakeQuadMesh()
        {
            Mesh m = new Mesh { name = "Fx Quad" };
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            m.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }

        GameObject MakeQuad(string name, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            return go;
        }

        ParticleSystem MakeParticles(string name, bool streaks)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;   // emission is off; Emit() adds every particle
            main.duration = 1f;
            main.maxParticles = streaks ? 600 : 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = streaks ? 1.1f : -0.05f;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = streaks ? 0.08f : 0.03f;
            limit.limit = streaks ? 30f : 3f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, streaks ? AnimationCurve.EaseInOut(0f, 1f, 1f, 0f) : new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));

            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(streaks ? 0.9f : 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;

            if (!streaks)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.35f;
                noise.frequency = 0.6f;
            }

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dotMat;
            r.renderMode = streaks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (streaks) { r.velocityScale = 0.06f; r.lengthScale = 1.2f; }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -10f;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ running

        Fx Spawn(Kind kind, Vector3 pos, Color color, float life)
        {
            Fx fx = null;
            foreach (Fx f in effects) if (!f.active && f.kind == kind) { fx = f; break; }
            if (fx == null)
            {
                if (effects.Count >= 96) return null;
                fx = new Fx { kind = kind };
                Material mat = kind == Kind.Flare ? flareMat : kind == Kind.Pillar ? beamMat : dotMat;
                fx.go = MakeQuad(kind.ToString(), mat);
                fx.renderer = fx.go.GetComponent<MeshRenderer>();
                effects.Add(fx);
            }
            fx.active = true;
            fx.pos = pos;
            fx.color = color;
            fx.age = 0f;
            fx.life = Mathf.Max(0.05f, life);
            fx.go.SetActive(true);
            Draw(fx, Camera.main);
            return fx;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Camera cam = Camera.main;
            for (int i = 0; i < effects.Count; i++)
            {
                Fx fx = effects[i];
                if (!fx.active) continue;
                fx.age += dt;
                if (fx.age >= fx.life) { fx.active = false; fx.go.SetActive(false); continue; }
                Draw(fx, cam);
            }
        }

        void Draw(Fx fx, Camera cam)
        {
            float t = Mathf.Clamp01(fx.age / fx.life);
            Transform tr = fx.go.transform;
            block.Clear();
            block.SetColor(ColorId, fx.color * Intensity);
            Quaternion facing = cam != null ? cam.transform.rotation : Quaternion.identity;
            switch (fx.kind)
            {
                case Kind.Ring:
                {
                    // A pool of light that spreads out fast, slows and fades: no edge.
                    float grow = 1f - Mathf.Pow(1f - t, 3f);
                    tr.position = fx.pos;
                    tr.rotation = Quaternion.Euler(90f, 0f, 0f);
                    tr.localScale = Vector3.one * fx.size * Mathf.Lerp(0.9f, 2.6f, grow);
                    block.SetFloat(FadeId, 0.3f * Mathf.Pow(1f - t, 1.6f) * Mathf.Clamp01(t * 12f));
                    break;
                }
                case Kind.Reticle:
                {
                    // Light gathers in from wide and brightens until the hit.
                    tr.position = fx.pos;
                    tr.rotation = Quaternion.Euler(90f, 0f, 0f);
                    tr.localScale = Vector3.one * fx.size * Mathf.Lerp(2.4f, 1.2f, t * t);
                    block.SetFloat(FadeId, Mathf.Clamp01(t * 5f) * Mathf.Lerp(0.2f, 0.5f, t));
                    break;
                }
                case Kind.Flare:
                {
                    // Pops to full size at once and shrinks away.
                    float s = fx.size * Mathf.Lerp(1.1f, 0.4f, t) * Mathf.Clamp01(t * 20f + 0.4f);
                    tr.position = fx.pos;
                    tr.rotation = facing * Quaternion.Euler(0f, 0f, t * 25f);
                    tr.localScale = Vector3.one * s;
                    block.SetFloat(FadeId, Mathf.Pow(1f - t, 2f));
                    break;
                }
                case Kind.Glow:
                {
                    tr.position = fx.pos;
                    tr.rotation = facing;
                    tr.localScale = Vector3.one * fx.size * Mathf.Lerp(0.8f, 1.2f, t);
                    block.SetFloat(FadeId, Mathf.Pow(1f - t, 1.5f));
                    break;
                }
                case Kind.Pillar:
                {
                    // Stands up from the water facing the camera around its own vertical axis.
                    Vector3 toCam = cam != null ? cam.transform.position - fx.pos : Vector3.back;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.back;
                    tr.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                    float h = fx.height * Mathf.Lerp(0.6f, 1.1f, Mathf.Sqrt(t));
                    tr.position = fx.pos + Vector3.up * h * 0.5f;
                    tr.localScale = new Vector3(fx.size * Mathf.Lerp(1.4f, 0.4f, t), h, 1f);
                    block.SetFloat(FadeId, Mathf.Pow(1f - t, 1.6f));
                    break;
                }
            }
            fx.renderer.SetPropertyBlock(block);
        }
    }
}
