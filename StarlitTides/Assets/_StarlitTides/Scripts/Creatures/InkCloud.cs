// InkCloud: a cloud of octopus ink lying on the water (Kraken Hollow, from the Inkjets).
//
// Soft, noise-broken puffs of dark violet just above the sea, with no hard edge
// and no ring. It costs light, never a hit: while the boat is inside one, the
// lantern drains x1.5 (DifficultyManager reads DrainMul) and the screen edges
// close in a little (LightVision reads Darkness). Ink never hides an obstacle:
// the puffs sit low and thin, and everything dangerous glows.
//
// Built once at run time into a pooled template (no assets); at most three
// clouds are out at once.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class InkCloud : DriftingObject
    {
        public const int MaxClouds = 3;
        public float radius = 4.2f;
        public float lifeTime = 7.5f;
        public Renderer[] puffs = new Renderer[0];

        static readonly List<InkCloud> live = new List<InkCloud>();
        static float insideUntil = -10f;
        static GameObject template;
        static Material material;
        static readonly int TintId = Shader.PropertyToID("_TintColor");
        static readonly Color Ink = new Color(0.05f, 0.018f, 0.085f, 0.82f);

        Vector3[] offsets;
        float[] spins, sizes;
        MaterialPropertyBlock block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { live.Clear(); insideUntil = -10f; template = null; }

        /// <summary>Light drain multiplier right now (1.5 while the boat is inside a cloud).</summary>
        public static float DrainMul { get { return Time.time < insideUntil ? 1.5f : 1f; } }
        /// <summary>Extra screen-edge darkness right now (0..1).</summary>
        public static float Darkness { get { return Time.time < insideUntil ? 0.32f : 0f; } }

        /// <summary>Puts a cloud at 'p' (none if three are already out).</summary>
        public static InkCloud Spawn(Vector3 p)
        {
            live.RemoveAll(c => c == null || !c.isActiveAndEnabled);
            if (live.Count >= MaxClouds) return null;
            GameObject t = Template();
            if (t == null) return null;
            p.y = 0f;
            GameObject go = PoolManager.Spawn(t, p, Quaternion.identity);
            if (go != null && AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Ink, p);
            return go != null ? go.GetComponent<InkCloud>() : null;
        }

        public static GameObject Template()
        {
            if (template != null) return template;
            Shader shader = Shader.Find("StarlitTides/Vfx");
            if (shader == null) return null;
            if (material == null)
            {
                material = new Material(shader) { name = "M_InkCloud" };
                material.SetTexture("_MainTex", PuffTexture());
                material.SetColor(TintId, Ink);
                material.SetFloat("_CoreBoost", 0f);
                material.SetFloat("_SoftFade", 1.2f);
                material.SetFloat("_NearFade", 2.5f);
                material.SetFloat("_AlphaMode", 1f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_VFX_ALPHA");
                material.renderQueue = 3000;
                material.enableInstancing = true;
            }
            var go = new GameObject("Ink Cloud");
            go.SetActive(false);
            InkCloud cloud = go.AddComponent<InkCloud>();
            cloud.followWaves = 0.6f;
            cloud.bobAmplitude = 0.05f;
            cloud.floatOffset = 0.5f;
            Mesh quad = Quad();
            const int n = 7;
            cloud.puffs = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                var puff = new GameObject("Puff " + i);
                puff.transform.SetParent(go.transform, false);
                puff.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = puff.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                cloud.puffs[i] = r;
            }
            template = go;
            return go;
        }

        protected override void OnSpawned()
        {
            live.Add(this);
            if (block == null) block = new MaterialPropertyBlock();
            int n = puffs.Length;
            offsets = new Vector3[n]; spins = new float[n]; sizes = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
                float d = i == 0 ? 0f : radius * Random.Range(0.35f, 0.7f);
                offsets[i] = new Vector3(Mathf.Cos(a) * d, Random.Range(0.1f, 0.9f), Mathf.Sin(a) * d * 0.8f);
                spins[i] = Random.Range(-12f, 12f);
                sizes[i] = radius * Random.Range(0.9f, 1.35f) * (i == 0 ? 1.25f : 1f);
            }
            Place(0f);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            live.Remove(this);
        }

        protected override void Tick(float dt)
        {
            float age = Time.time - SpawnTime;
            if (age > lifeTime) { Despawn(); return; }
            Place(age);

            // The boat inside: the lantern struggles in the dark.
            BoatController boat = BoatController.Instance;
            float grown = Mathf.Clamp01(age / 0.8f) * (1f - Mathf.Clamp01((age - lifeTime + 2f) / 2f));
            if (boat != null && grown > 0.4f)
            {
                Vector3 d = boat.transform.position - transform.position; d.y = 0f;
                if (d.magnitude < radius * 0.85f * grown) insideUntil = Time.time + 0.12f;
            }
        }

        // Puffs billow out, turn slowly to face the camera, and thin away at the end.
        void Place(float age)
        {
            Camera cam = Camera.main;
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.8f));
            float fade = 1f - Mathf.Clamp01((age - lifeTime + 2f) / 2f);
            for (int i = 0; i < puffs.Length; i++)
            {
                Renderer r = puffs[i];
                if (r == null) continue;
                Transform t = r.transform;
                float swell = 1f + 0.08f * Mathf.Sin(age * 0.9f + i * 1.7f);
                t.localPosition = offsets[i] * (0.6f + 0.4f * grow) + Vector3.up * 0.15f * age / lifeTime;
                float s = sizes[i] * (0.35f + 0.65f * grow) * swell * (0.9f + 0.25f * (1f - fade));
                t.localScale = new Vector3(s, s * 0.62f, 1f);
                if (cam != null)
                {
                    Vector3 to = t.position - cam.transform.position;
                    t.rotation = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0f, 0f, spins[i] * age + i * 40f);
                }
                Color c = Ink;
                c.a *= fade * (0.75f + 0.25f * grow) * (i == 0 ? 1f : 0.85f);
                r.GetPropertyBlock(block);
                block.SetColor(TintId, c);
                r.SetPropertyBlock(block);
            }
        }

        static Mesh Quad()
        {
            var m = new Mesh { name = "Ink Puff" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }

        // A soft blob broken up by value noise: dense in the middle, wisps at the edge, no rim.
        static Texture2D PuffTexture()
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "InkPuff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = 0.55f * Mathf.PerlinNoise(x * 0.06f + 3.1f, y * 0.06f + 7.3f) + 0.3f * Mathf.PerlinNoise(x * 0.14f + 11f, y * 0.14f + 2f)
                              + 0.15f * Mathf.PerlinNoise(x * 0.3f + 5f, y * 0.3f + 9f);
                    float edge = 1f - Mathf.SmoothStep(0.25f, 1f, r + (n - 0.5f) * 0.55f);
                    float a = Mathf.Clamp01(edge * (0.55f + 0.7f * n));
                    a *= a;
                    px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
