// BoatSkinFx.Dash: what the Legendary and Mythic skins do when the boat dashes.
//
//   every dash   echoes of the boat (see-through shells of light, StarlitTides/
//                SkinGhost) are left along the dash and drift aft as they fade;
//                ribbons flare wide; the halo flashes; the lantern throws a flare
//   Phoenix      two fire echoes; the wings fling up and beat hard; a spray of
//                flame feathers streaks back from the dash, cinders float up
//   Crane        two frost echoes; the wings sweep back into a glide; a gust of ice
//                shards streaks back, a puff of snow hangs in the air behind
//   Wyrm         five echoes in turning aurora colours, close together; a storm of
//                star streaks, starbursts flung out from the pearl; the rings spin
//                up, the head lunges and the star spirit surges (BoatSkinFx.Wyrm)
//
// In the Shipyard preview (no dash input) the boat shows a dash every few seconds,
// so the skin's dash can be seen before it is bought. Nothing here is drawn as a flat
// disc on the water: those read as an underglow circle (see AbilityFx.Shockwave).

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class BoatSkinFx
    {
        /// <summary>The renderers an echo copies (hull, lantern, moving parts); BoatModel fills it.</summary>
        public readonly List<MeshRenderer> ghostSources = new List<MeshRenderer>();

        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int UseVertexColorId = Shader.PropertyToID("_UseVertexColor");
        static readonly int CoreId = Shader.PropertyToID("_Core");
        static Shader ghostShader;
        static Material echoShell, spiritShell;

        const float PulseTime = 0.7f;

        class Echo
        {
            public Transform root;
            public Transform[] parts;
            public Transform[] sources;
            public MeshRenderer[] rends;
            public float born = -10f;
            public Color color;
            public Vector3 vel;
            public int index;
        }

        readonly List<Echo> echoes = new List<Echo>();
        ParticleSystem burstA, burstB;
        float dashAt = -10f, nextEchoAt, nextDemoAt;
        Vector3 dashDir = Vector3.forward;
        int echoesPending, echoNext;
        bool listening;

        bool HasDash { get { return style == SkinStyle.Phoenix || style == SkinStyle.Crane || style == SkinStyle.Wyrm; } }

        /// <summary>1 the moment the boat dashes, easing to 0 over PulseTime.</summary>
        float DashPulse
        {
            get
            {
                float a = (Time.time - dashAt) / PulseTime;
                return a < 0f || a >= 1f ? 0f : (1f - a) * (1f - a);
            }
        }

        /// <summary>World metres per hull unit, against the in-game boat (1 in game).</summary>
        float Scale { get { return Mathf.Max(0.05f, transform.lossyScale.x / 1.45f); } }

        // ------------------------------------------------------------------ set up

        void BeginDash()
        {
            if (!HasDash) return;
            int count = style == SkinStyle.Wyrm ? 5 : 2;
            for (int k = 0; k < count; k++)
            {
                Echo e = MakeEcho(k);
                if (e != null) echoes.Add(e);
            }

            switch (style)
            {
                case SkinStyle.Phoenix:
                    burstA = BurstSystem("Flame Feathers", 0f, new Color(2.8f, 1.2f, 0.35f), new Vector2(0.35f, 0.6f), new Vector2(0.14f, 0.24f),
                                         Grad(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.35f, 0.1f)), true, -0.1f, 2.2f, 0f);
                    burstB = BurstSystem("Cinders", 0f, new Color(2.6f, 1.0f, 0.3f), new Vector2(0.7f, 1.2f), new Vector2(0.08f, 0.16f),
                                         Grad(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.4f, 0.12f)), false, -0.25f, 1.6f, 0.6f);
                    break;
                case SkinStyle.Crane:
                    burstA = BurstSystem("Ice Shards", 0f, new Color(1.2f, 1.9f, 2.8f), new Vector2(0.3f, 0.5f), new Vector2(0.1f, 0.18f),
                                         Grad(new Color(1f, 1f, 1f), new Color(0.6f, 0.85f, 1f)), true, 0.15f, 2.6f, 0f);
                    burstB = BurstSystem("Snow Puff", 0f, new Color(1.2f, 1.5f, 2.0f), new Vector2(0.6f, 1.1f), new Vector2(0.12f, 0.26f),
                                         Grad(new Color(1f, 1f, 1f), new Color(0.8f, 0.9f, 1f)), false, 0.05f, 3.0f, 0.4f);
                    break;
                case SkinStyle.Wyrm:
                    burstA = BurstSystem("Star Streaks", 0f, new Color(1.8f, 1.6f, 2.6f), new Vector2(0.35f, 0.65f), new Vector2(0.1f, 0.2f),
                                         Rainbow(), true, 0f, 2.0f, 0f);
                    burstB = BurstSystem("Starbursts", 2f, new Color(2.0f, 1.8f, 2.8f), new Vector2(0.45f, 0.8f), new Vector2(0.22f, 0.4f),
                                         Rainbow(), false, 0f, 3.4f, 0.3f);
                    break;
            }

            if (previewCamera == null)
            {
                BoatController.OnDash += HandleDash;
                listening = true;
            }
            else nextDemoAt = Time.time + 1.5f;
        }

        internal static Material GhostMaterial(bool spirit)
        {
            Material m = spirit ? spiritShell : echoShell;
            if (m != null) return m;
            if (ghostShader == null) ghostShader = Resources.Load<Shader>("StarlitSkinGhost");
            if (ghostShader == null) return null;
            m = new Material(ghostShader) { name = spirit ? "Skin Spirit" : "Skin Echo" };
            m.SetFloat(UseVertexColorId, spirit ? 1f : 0f);
            m.SetFloat(CoreId, spirit ? 0.22f : 0.1f);
            if (spirit) spiritShell = m; else echoShell = m;
            return m;
        }

        Echo MakeEcho(int k)
        {
            Material mat = GhostMaterial(false);
            if (mat == null) return null;
            var srcs = new List<Transform>();
            var meshes = new List<Mesh>();
            foreach (MeshRenderer r in ghostSources)
            {
                if (r == null) continue;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                srcs.Add(r.transform);
                meshes.Add(f.sharedMesh);
            }
            if (srcs.Count == 0) return null;

            // Echoes live in the world (not under the boat), so they stay where they were left.
            var go = new GameObject("Dash Echo " + k) { layer = gameObject.layer };
            var e = new Echo { root = go.transform, index = k, sources = srcs.ToArray(), parts = new Transform[srcs.Count], rends = new MeshRenderer[srcs.Count] };
            for (int i = 0; i < srcs.Count; i++)
            {
                var part = new GameObject(srcs[i].name) { layer = gameObject.layer };
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                MeshRenderer r = part.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, meshes[i].subMeshCount)];
                for (int s = 0; s < mats.Length; s++) mats[s] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                e.parts[i] = part.transform;
                e.rends[i] = r;
            }
            go.SetActive(false);
            return e;
        }

        ParticleSystem BurstSystem(string name, float mode, Color hdr, Vector2 life, Vector2 size, Gradient colours, bool stretch, float gravity, float drag, float noise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;              // always playing, never emitting by itself: Emit() does it
            main.duration = 5f;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
            main.gravityModifier = gravity;
            main.maxParticles = 100;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100f;
            limit.drag = drag;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.9f;
                n.scrollSpeed = 0.5f;
            }
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxMaterial(mode, hdr);
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1.4f;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ a dash

        void HandleDash()
        {
            BoatController boat = BoatController.Instance;
            TriggerDash(boat != null ? boat.DashDirection : Vector3.forward);
        }

        void TriggerDash(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dashDir = dir.normalized;
            dashAt = Time.time;
            echoesPending = echoes.Count;
            echoNext = 0;
            nextEchoAt = Time.time;

            float S = Scale;
            Vector3 origin = transform.TransformPoint(new Vector3(0f, 0.75f, -0.1f));
            Vector3 back = -dashDir, drift = Drift() * 0.6f;
            switch (style)
            {
                case SkinStyle.Phoenix:
                    Burst(burstA, 26, origin, back * 7f * S + drift, 3.2f * S, 1.6f * S);
                    Burst(burstB, 14, origin + Vector3.up * 0.3f * S, back * 2.5f * S + drift, 1.6f * S, 1.8f * S);
                    break;
                case SkinStyle.Crane:
                    Burst(burstA, 24, origin, back * 8f * S + drift, 2.4f * S, 0.5f * S);
                    Burst(burstB, 18, origin, back * 2f * S + drift, 1.8f * S, 0.6f * S);
                    break;
                case SkinStyle.Wyrm:
                    Burst(burstA, 34, origin, back * 9f * S + drift, 3.6f * S, 1.0f * S);
                    Burst(burstB, 16, lantern != null ? lantern.position : origin, drift * 0.4f, 2.8f * S, 0.6f * S);
                    break;
            }
            // The lantern's flare (AbilityFx draws on the game's layer, so not in the preview).
            if (previewCamera == null && lantern != null)
                AbilityFx.Flare(lantern.position, style == SkinStyle.Wyrm ? 2.4f : 1.7f, haloColor * 0.5f, 0.28f);
        }

        void Burst(ParticleSystem ps, int count, Vector3 origin, Vector3 velocity, float spread, float up)
        {
            if (ps == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 r = Random.insideUnitSphere;
                ep.position = origin + r * 0.3f * Scale;
                ep.velocity = velocity + r * spread + Vector3.up * (up * Random.value);
                ps.Emit(ep, 1);
            }
        }

        void SpawnEcho(Echo e)
        {
            // The Shipyard preview moves its boat onto its own layer after it is built.
            if (e.root.gameObject.layer != gameObject.layer)
            {
                e.root.gameObject.layer = gameObject.layer;
                foreach (Transform p in e.parts) p.gameObject.layer = gameObject.layer;
            }
            e.root.SetPositionAndRotation(transform.position, Quaternion.identity);
            e.root.localScale = Vector3.one;
            for (int i = 0; i < e.parts.Length; i++)
            {
                Transform src = e.sources[i];
                if (src == null) continue;
                e.parts[i].SetPositionAndRotation(src.position, src.rotation);
                e.parts[i].localScale = src.lossyScale;
            }
            e.born = Time.time;
            e.vel = Vector3.zero;
            if (previewCamera != null)
            {
                // The preview boat stays still: lay the echoes out behind it instead.
                e.root.position += -dashDir * 0.5f * (e.index + 1) * Scale;
                e.vel = -dashDir * 1.2f * Scale;
            }
            e.color = EchoColor(e.index, 0f);
            e.root.gameObject.SetActive(true);
        }

        Color EchoColor(int k, float age)
        {
            switch (style)
            {
                case SkinStyle.Phoenix: return k == 0 ? new Color(2.8f, 1.15f, 0.3f) : new Color(2.6f, 0.55f, 0.15f);
                case SkinStyle.Crane: return k == 0 ? new Color(1.1f, 1.9f, 2.9f) : new Color(0.8f, 1.4f, 2.7f);
                default: return SpiritColor(k * 1.1f + age * 6f) * 2.6f;
            }
        }

        /// <summary>The Wyrm's nebula: teal through blue and violet to rose.</summary>
        static Color SpiritColor(float x)
        {
            float h = 0.5f + 0.36f * (0.5f + 0.5f * Mathf.Sin(x));
            return Color.HSVToRGB(h, 0.55f, 1f);
        }

        // ------------------------------------------------------------------ every frame

        void UpdateDash(float t, float dt, Vector3 drift)
        {
            if (!HasDash) return;
            if (previewCamera != null && t >= nextDemoAt)
            {
                nextDemoAt = t + 4.5f;
                Vector3 fwd = transform.forward;
                fwd.y = 0f;
                TriggerDash(fwd);
            }

            float gap = style == SkinStyle.Wyrm ? 0.04f : 0.08f;
            while (echoesPending > 0 && t >= nextEchoAt && echoNext < echoes.Count)
            {
                SpawnEcho(echoes[echoNext]);
                echoNext++;
                echoesPending--;
                nextEchoAt += gap;
            }

            if (echoes.Count == 0) return;
            if (block == null) block = new MaterialPropertyBlock();
            float life = style == SkinStyle.Wyrm ? 0.6f : 0.45f;
            foreach (Echo e in echoes)
            {
                if (!e.root.gameObject.activeSelf) continue;
                float age = t - e.born, f = age / life;
                if (f >= 1f) { e.root.gameObject.SetActive(false); continue; }
                e.root.position += (drift + e.vel) * dt;
                e.root.localScale = Vector3.one * (1f + 0.1f * f);
                float fade = Mathf.Pow(1f - f, 1.6f) * (style == SkinStyle.Wyrm ? 0.85f : 0.75f) * Mathf.Clamp01(age * 30f + 0.3f);
                Color c = style == SkinStyle.Wyrm ? EchoColor(e.index, age) : e.color;
                block.Clear();
                block.SetColor(ColorId, c * AbilityFx.Intensity);
                block.SetFloat(FadeId, fade);
                foreach (MeshRenderer r in e.rends) if (r != null) r.SetPropertyBlock(block);
            }
        }

        void OnDestroy()
        {
            if (listening) BoatController.OnDash -= HandleDash;
            listening = false;
            foreach (Echo e in echoes)
                if (e.root != null)
                {
                    if (Application.isPlaying) Destroy(e.root.gameObject); else DestroyImmediate(e.root.gameObject);
                }
            echoes.Clear();
            if (style == SkinStyle.Wyrm && lantern != null) lantern.localScale = lanternScale;
            if (spiritMesh != null)
            {
                if (Application.isPlaying) Destroy(spiritMesh); else DestroyImmediate(spiritMesh);
            }
        }
    }
}
