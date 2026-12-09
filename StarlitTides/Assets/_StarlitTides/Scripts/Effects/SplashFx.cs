// SplashFx: small physical splashes, made at runtime (no prefab).
//
// When something hits the water it throws up a crown: a ring of droplets
// leaving at a steep angle, fast in the middle of the ring and slower at its
// edges. A moment later the hole it punched closes and squirts a thin jet
// straight up (the Worthington jet). Every droplet then flies on a real
// ballistic arc (gravity, a little air drag) and is gone the moment it falls
// back to the surface, and a few plankton sparks drift up from the churned
// water. A ripple ring spreads on the sea itself.
//
// Uses the droplet and spark materials of VfxLibrary's splash, so it matches
// the other splashes. Anything moving with the tide is carried with it.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class SplashFx : MonoBehaviour
    {
        static SplashFx instance;
        static bool unavailable;

        ParticleSystem drops, sparks;

        struct Pending { public Vector3 at; public float size; public float time; }
        readonly List<Pending> jets = new List<Pending>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; unavailable = false; }

        /// <summary>A splash where something enters or leaves the water. size: ~0.3 a small fish,
        /// 1 a dolphin. speed: how fast it hit the water (m/s); a harder hit throws higher.</summary>
        public static void Play(Vector3 at, float size, float speed = 4f, bool jet = true)
        {
            SplashFx fx = Get();
            if (fx == null) return;
            fx.Crown(at, size, speed);
            if (jet) fx.jets.Add(new Pending { at = at, size = size, time = Time.time + 0.14f + size * 0.08f });
            if (OceanController.Instance != null)
                OceanController.Instance.AddRipple(at, 0.5f + size * 1.3f, 0.16f + size * 0.3f, 1.0f + size * 0.4f);
        }

        /// <summary>Water thrown off something moving through the sea (a bow, a back, a tail): 'count' droplets leaving 'at'
        /// along 'velocity' (m/s, relative to the water) with some spread, each 'size' metres across (big enough to read from
        /// the game camera, unlike the fine droplets of a splash). They fly on a ballistic arc and vanish where they fall back.</summary>
        public static void Spray(Vector3 at, Vector3 velocity, float spread, float size, int count)
        {
            SplashFx fx = Get();
            if (fx == null || fx.drops == null) return;
            Vector3 carry = Vector3.back * Tide;
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 0.6f), Random.Range(-1f, 1f)) * spread;
                Vector3 vel = velocity + jitter;
                vel.y = Mathf.Max(1.2f, vel.y);
                Emit(fx.drops, at + Random.insideUnitSphere * size, vel + carry, size * Random.Range(0.5f, 1f), new Color(0.86f, 0.96f, 1f, 0.9f), vel.y);
            }
            if (fx.sparks != null && count > 2)
                EmitTimed(fx.sparks, at, vel0(velocity) + carry, size * 1.2f, new Color(0.6f, 1f, 1f, 1f), Random.Range(0.5f, 0.9f));
        }

        static Vector3 vel0(Vector3 v) { return new Vector3(v.x * 0.3f, Mathf.Max(0.6f, v.y * 0.4f), v.z * 0.3f); }

        static SplashFx Get()
        {
            if (instance != null) return instance;
            if (unavailable || !Application.isPlaying) return null;

            Material dropMat = null, sparkMat = null;
            VfxLibrary lib = VfxLibrary.Instance;
            if (lib != null && lib.splash != null)
            {
                ParticleSystemRenderer r = lib.splash.GetComponent<ParticleSystemRenderer>();
                if (r != null) dropMat = r.sharedMaterial;
                Transform s = lib.splash.transform.Find("Plankton Sparks");
                if (s != null && s.GetComponent<ParticleSystemRenderer>() != null) sparkMat = s.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            }
            if (dropMat == null) { unavailable = lib != null; return null; }

            GameObject go = new GameObject("Splash Fx");
            instance = go.AddComponent<SplashFx>();
            instance.drops = MakeSystem(go.transform, "Droplets", dropMat, true, 1f, 0.35f);
            if (sparkMat != null) instance.sparks = MakeSystem(go.transform, "Plankton Sparks", sparkMat, false, 0.25f, 1.6f);
            return instance;
        }

        static ParticleSystem MakeSystem(Transform parent, string name, Material material, bool stretch, float gravity, float drag)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 2500;   // several swimmers spraying at once, plus splashes
            main.startLifetime = 1f;
            main.startSpeed = 0f;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var drag2 = ps.limitVelocityOverLifetime;
            drag2.enabled = true;
            drag2.limit = 100f;
            drag2.drag = drag;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.55f)));

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1.1f;
            }
            ps.Play();
            return ps;
        }

        static float Tide { get { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 0f; } }

        // The crown: droplets leaving in a ring at 50-75 degrees.
        void Crown(Vector3 at, float size, float speed)
        {
            Vector3 carry = Vector3.back * Tide;
            int count = Mathf.RoundToInt(10 + 34 * size);
            float launch = Mathf.Lerp(2.2f, 4.2f, Mathf.Clamp01(speed / 7f)) * Mathf.Lerp(0.8f, 1.4f, Mathf.Clamp01(size));
            float ring = 0.12f + size * 0.35f;
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float elevation = Random.Range(50f, 76f) * Mathf.Deg2Rad;
                float v = launch * Random.Range(0.55f, 1.15f);
                Vector3 vel = outward * (Mathf.Cos(elevation) * v) + Vector3.up * (Mathf.Sin(elevation) * v);
                Emit(drops, at + outward * ring, vel + carry, Random.Range(0.04f, 0.09f) * (0.7f + size * 0.5f), new Color(0.82f, 0.94f, 1f, 0.95f), vel.y);
            }
            if (sparks != null)
            {
                int n = Mathf.RoundToInt(4 + 10 * size);
                for (int i = 0; i < n; i++)
                {
                    Vector3 vel = new Vector3(Random.Range(-1f, 1f), Random.Range(1.2f, 2.6f), Random.Range(-1f, 1f)) * (0.6f + size * 0.6f);
                    EmitTimed(sparks, at + Random.insideUnitSphere * ring * 0.6f, vel + carry, Random.Range(0.12f, 0.24f), new Color(0.6f, 1f, 1f, 1f), Random.Range(0.5f, 0.9f));
                }
            }
        }

        // The jet: a short column of droplets straight up from where it went in.
        void Jet(Vector3 at, float size)
        {
            Vector3 carry = Vector3.back * Tide;
            int count = Mathf.RoundToInt(5 + 14 * size);
            for (int i = 0; i < count; i++)
            {
                float v = Random.Range(2.4f, 4.6f) * (0.8f + size * 0.5f);
                Vector3 vel = new Vector3(Random.Range(-0.25f, 0.25f), v, Random.Range(-0.25f, 0.25f));
                Emit(drops, at, vel + carry, Random.Range(0.05f, 0.1f) * (0.7f + size * 0.5f), new Color(0.9f, 0.97f, 1f, 0.95f), vel.y);
            }
        }

        // A droplet lives until its arc brings it back down to where it started: t = 2 vy / g
        // (a touch less with drag), so it vanishes into the water instead of falling through it.
        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, Color color, float upSpeed)
        {
            float g = 9.81f * ps.main.gravityModifierMultiplier;
            float life = Mathf.Max(0.12f, 2f * Mathf.Max(upSpeed, 0.3f) / Mathf.Max(g, 0.1f) * 0.92f);
            EmitTimed(ps, at, velocity, size, color, life);
        }

        static void EmitTimed(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, Color color, float life)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = color,
                applyShapeToPosition = false,
            };
            ps.Emit(p, 1);
        }

        void Update()
        {
            for (int i = jets.Count - 1; i >= 0; i--)
            {
                if (Time.time < jets[i].time) continue;
                Pending j = jets[i];
                // The hole drifted with the water while it closed.
                j.at += Vector3.back * Tide * (0.14f + j.size * 0.08f);
                Jet(j.at, j.size);
                jets.RemoveAt(i);
            }
        }
    }
}
