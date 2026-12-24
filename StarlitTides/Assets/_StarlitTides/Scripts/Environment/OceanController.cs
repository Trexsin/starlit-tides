// OceanController: drives the ocean shader and answers "how high is the water here?".
//
// What it does every frame:
// - Advances the ocean clock and the tide (how far the sea has flowed toward the camera).
// - Collects the glowing spots from every WaterDisturber and every ripple and
//   sends them to the shader as one list.
// - Builds the sea state and sends it to the shader: the four long swells set on
//   the ocean material plus a "wind sea" of shorter waves spread around the
//   wind direction (a small directional wave spectrum). Every wave moves at its
//   real deep-water speed (sqrt(g / k)) and starts at its own phase, so crests
//   meet and part in groups instead of repeating one pattern.
// - GetWaterHeight() runs exactly the same Gerstner sum as the shader, which is
//   why the boat, orbs and rocks ride the waves you see.
// Other systems change: tideSpeed (difficulty), waveScale (storms) and
// seaGlowBoost (Starburst power-up).

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    [ExecuteAlways]          // also runs in the editor, so the sea animates while you work
    [DisallowMultipleComponent]
    public class OceanController : MonoBehaviour
    {
        public static OceanController Instance { get; private set; }

        // Must match the array size in StarlitOcean.shader.
        public const int MaxDisturbPoints = 32;

        [Tooltip("The ocean material. The wave settings are read from it.")]
        public Material oceanMaterial;

        [Header("Tide")]
        [Tooltip("How fast the sea flows toward the camera, in m/s.")]
        public float tideSpeed = 4f;

        [Header("Weather and power-ups")]
        [Tooltip("1 = calm night, about 1.8 = storm.")]
        [Range(0f, 3f)] public float waveScale = 1f;
        [Tooltip("Extra swell on top of waveScale (the whale's splash). 1 = waves twice as big.")]
        [Range(0f, 3f)] public float swell = 0f;
        [Tooltip("Starburst: 0 = off, 1 = the whole sea glows.")]
        [Range(0f, 1f)] public float seaGlowBoost = 0f;
        [ColorUsage(false, true)] public Color seaGlowColor = new Color(1.1f, 0.6f, 0.12f);
        [Tooltip("Overall plankton glow. The intro animates it 0 -> 1 as night falls.")]
        [Range(0f, 1f)] public float nightGlow = 1f;

        [Header("Boat wake trail")]
        [Tooltip("Seconds between recorded points of the boat's glowing wake.")]
        public float trailInterval = 0.1f;
        [Tooltip("How long the wake keeps glowing, in seconds.")]
        public float trailLife = 2.8f;
        public const int MaxTrailPoints = 28;

        [Header("Ripples")]
        [Tooltip("How long a ripple glows, in seconds.")]
        public float defaultRippleLife = 1.6f;

        // A short-lived glowing ring on the water (wakes, splashes, pickups).
        struct Ripple
        {
            public Vector2 position;   // world X and Z
            public float radius;
            public float strength;
            public float age;
            public float life;
        }

        List<WaterDisturber> disturbers = new List<WaterDisturber>();
        List<Ripple> ripples = new List<Ripple>();
        Vector4[] glowPoints = new Vector4[MaxDisturbPoints];
        // Wake: (flowX, flowZ, time recorded, strength), oldest first. Points are in
        // FLOW coordinates (world XZ + tide offset), the same space the shader's
        // patterns use, so the wake drifts away with the water like real plankton.
        readonly List<Vector4> trail = new List<Vector4>();
        readonly Vector4[] trailPoints = new Vector4[MaxTrailPoints];
        float trailTimer;

        float oceanTime;
        float tideOffset;
        double lastEditorTime;

        // The sea state sent to the shader (must match OCEAN_MAX_WAVES in StarlitOcean.shader).
        public const int MaxWaves = 12;
        // Each: direction x, direction z (normalised), steepness (weather included), wavelength.
        readonly Vector4[] waves = new Vector4[MaxWaves];
        readonly float[] phases = new float[MaxWaves];
        readonly Vector4[] waveConst = new Vector4[MaxWaves];   // k, phase now, 1/k (see the shader)
        int waveCount;
        // Gerstner waves loop over themselves if their summed steepness passes 1 (the sea
        // turns inside out at the crests). The sideways motion is scaled down to keep it under.
        float chop = 1f;
        Vector2 wind = new Vector2(0.29f, -0.96f);

        // The wind sea: shorter waves spread around the wind. (wavelength m, steepness,
        // angle from the wind in degrees, phase). Shorter waves spread wider, as at sea.
        static readonly Vector4[] WindSea =
        {
            new Vector4(11.3f, 0.060f,  -14f, 0.7f),
            new Vector4( 9.1f, 0.058f,   23f, 2.9f),
            new Vector4( 7.4f, 0.055f,  -31f, 5.1f),
            new Vector4( 6.0f, 0.052f,   38f, 1.6f),
            new Vector4( 5.1f, 0.048f,  -47f, 4.2f),
            new Vector4( 4.3f, 0.044f,   55f, 3.4f),
            new Vector4( 3.7f, 0.040f,   -8f, 0.2f),
            new Vector4( 3.2f, 0.036f,   66f, 5.8f),
        };
        // The long swells: from the ocean material (_WaveA.._WaveD), these if there is none.
        readonly Vector4[] swells = new Vector4[4];
        static readonly Vector4[] DefaultSwells =
        {
            new Vector4(0.3f, -1f, 0.16f, 24f), new Vector4(-0.71f, -0.69f, 0.12f, 13.7f),
            new Vector4(0.83f, -0.37f, 0.10f, 7.3f), new Vector4(-0.41f, -1f, 0.07f, 3.9f),
        };
        // Phases for the four material swells.
        static readonly float[] SwellPhase = { 0f, 2.1f, 4.4f, 1.3f };
        float waveFadeStart = 180f;
        float waveFadeEnd = 650f;
        Vector4 calmZone = new Vector4(-85f, 95f, 34f, 28f);   // the lagoon: centre x, z and size x, z

        public float OceanTime { get { return oceanTime; } }
        public float TideOffset { get { return tideOffset; } }

        void OnEnable()
        {
            Instance = this;
#if UNITY_EDITOR
            lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup;
#endif
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float dt = GetDeltaTime();
            oceanTime += dt;
            tideOffset += tideSpeed * dt;
            // Keep the number small, otherwise float precision breaks the waves after a long time.
            if (tideOffset > 100000f) tideOffset -= 100000f;

            ReadWaveSettings();
            UpdateRipples(dt);
            RecordTrail(dt);
            SendToShader();
        }

        // In Play mode use Time.deltaTime. In the editor use the editor clock instead.
        float GetDeltaTime()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                double now = UnityEditor.EditorApplication.timeSinceStartup;
                float dt = Mathf.Min((float)(now - lastEditorTime), 0.1f);
                lastEditorTime = now;
                return dt;
            }
#endif
            return Time.deltaTime;
        }

        void ReadWaveSettings()
        {
            for (int i = 0; i < swells.Length; i++) swells[i] = DefaultSwells[i];
            if (oceanMaterial != null)
            {
                swells[0] = oceanMaterial.GetVector("_WaveA");
                swells[1] = oceanMaterial.GetVector("_WaveB");
                swells[2] = oceanMaterial.GetVector("_WaveC");
                swells[3] = oceanMaterial.GetVector("_WaveD");
                waveFadeStart = oceanMaterial.GetFloat("_WaveFadeStart");
                waveFadeEnd = oceanMaterial.GetFloat("_WaveFadeEnd");
                calmZone = oceanMaterial.GetVector("_CalmZone");
            }

            // Weather: everything grows with waveScale (and the whale's swell); the short
            // wind waves grow faster than the long swell when a storm blows up.
            float sea = waveScale * (1f + swell);
            float windSea = sea * (1f + 0.45f * Mathf.Clamp01(waveScale - 1f));

            waveCount = 0;
            float steepSum = 0f;
            for (int i = 0; i < swells.Length; i++)
            {
                Vector4 w = swells[i];
                if (w.w <= 0.001f) continue;
                Vector2 d = new Vector2(w.x, w.y).normalized;
                AddWave(d, w.z * sea, w.w, SwellPhase[i], ref steepSum);
            }
            // The wind blows along the longest swell.
            if (swells[0].w > 0.001f) wind = new Vector2(swells[0].x, swells[0].y).normalized;
            float windAngle = Mathf.Atan2(wind.y, wind.x);
            for (int i = 0; i < WindSea.Length && waveCount < MaxWaves; i++)
            {
                Vector4 w = WindSea[i];
                float a = windAngle + w.z * Mathf.Deg2Rad;
                AddWave(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), w.y * windSea, w.x, w.w, ref steepSum);
            }
            for (int i = waveCount; i < MaxWaves; i++) { waves[i] = Vector4.zero; phases[i] = 0f; }
            chop = steepSum > 0.9f ? 0.9f / steepSum : 1f;

            for (int i = 0; i < waveCount; i++)
            {
                double k = 2.0 * System.Math.PI / waves[i].w;
                double phaseNow = phases[i] - k * System.Math.Sqrt(9.8 / k) * oceanTime;
                phaseNow -= System.Math.Round(phaseNow / (2.0 * System.Math.PI)) * 2.0 * System.Math.PI;
                waveConst[i] = new Vector4((float)k, (float)phaseNow, (float)(1.0 / k), 0f);
            }
        }

        void AddWave(Vector2 direction, float steepness, float wavelength, float phase, ref float steepSum)
        {
            if (waveCount >= MaxWaves) return;
            waves[waveCount] = new Vector4(direction.x, direction.y, steepness, wavelength);
            phases[waveCount] = phase;
            steepSum += steepness;
            waveCount++;
        }

        // Drops a point of glowing wake behind the boat every trailInterval seconds.
        void RecordTrail(float dt)
        {
            while (trail.Count > 0 && oceanTime - trail[0].z > trailLife) trail.RemoveAt(0);

            BoatController boat = Application.isPlaying ? BoatController.Instance : null;
            if (boat == null) { if (!Application.isPlaying) trail.Clear(); return; }

            trailTimer -= dt;
            if (trailTimer > 0f) return;
            trailTimer = trailInterval;

            Vector3 p = boat.transform.position;
            if (Mathf.Abs(p.y - GetWaterHeight(p)) > 0.6f) return;   // sinking / airborne: no wake
            // stronger when steering fast and during a dash (kept soft: the wake sheet, BoatSplash, carries the look)
            float speed = new Vector2(boat.Velocity.x, boat.Velocity.z).magnitude;
            float strength = 0.12f + Mathf.Clamp01(speed / 15f) * 0.18f + (boat.IsDashing ? 0.45f : 0f);
            trail.Add(new Vector4(p.x, p.z + tideOffset, oceanTime, strength));
            if (trail.Count > MaxTrailPoints) trail.RemoveAt(0);
        }

        void UpdateRipples(float dt)
        {
            // Go backwards so we can remove items while looping.
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                Ripple r = ripples[i];
                r.age += dt;
                r.position.y -= tideSpeed * dt;   // ripples float away on the tide
                if (r.age >= r.life) ripples.RemoveAt(i);
                else ripples[i] = r;
            }
        }

        void SendToShader()
        {
            int count = 0;

            // First the objects touching the water (boat, rocks, orbs...).
            foreach (WaterDisturber d in disturbers)
            {
                if (count >= MaxDisturbPoints) break;
                if (d == null || !d.isActiveAndEnabled) continue;

                Vector3 p = d.transform.position;
                bool touchingWater = Mathf.Abs(p.y - GetWaterHeight(p)) <= d.maxHeightAboveWater;
                if (!touchingWater) continue;

                glowPoints[count] = new Vector4(p.x, p.z, d.radius, d.CurrentStrength);
                count++;
            }

            // Then the ripples, newest first (they're the brightest).
            for (int i = ripples.Count - 1; i >= 0 && count < MaxDisturbPoints; i--)
            {
                Ripple r = ripples[i];
                float t = r.age / r.life;           // 0 = new, 1 = gone
                float fade = (1f - t) * (1f - t);
                float radius = r.radius * (0.6f + t * 1.2f);   // the ring grows as it fades
                glowPoints[count] = new Vector4(r.position.x, r.position.y, radius, r.strength * fade);
                count++;
            }

            // Clear the unused slots.
            for (int i = count; i < MaxDisturbPoints; i++) glowPoints[i] = Vector4.zero;

            Shader.SetGlobalFloat("_OceanTime", oceanTime);
            Shader.SetGlobalFloat("_TideOffset", tideOffset);
            Shader.SetGlobalFloat("_WaveScale", waveScale * (1f + swell));
            Shader.SetGlobalVectorArray("_OceanWaves", waves);
            Shader.SetGlobalFloatArray("_OceanPhases", phases);
            Shader.SetGlobalVectorArray("_OceanWaveConst", waveConst);
            Shader.SetGlobalInt("_OceanWaveCount", waveCount);
            Shader.SetGlobalFloat("_OceanChop", chop);
            Shader.SetGlobalVector("_OceanWind", new Vector4(wind.x, wind.y, 0f, 0f));
            Shader.SetGlobalFloat("_SeaGlowBoost", seaGlowBoost);
            Shader.SetGlobalColor("_SeaGlowColor", seaGlowColor);
            Shader.SetGlobalFloat("_SeaNightGlow", nightGlow);
            Shader.SetGlobalVectorArray("_DisturbPoints", glowPoints);
            Shader.SetGlobalInt("_DisturbCount", count);
            // Box around every point's reach (2 x radius, as in the shader), so the
            // rest of the sea skips the per-point loop.
            Vector4 reach = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
            for (int i = 0; i < count; i++)
            {
                Vector4 g = glowPoints[i];
                float r = Mathf.Max(g.z, 0.05f) * 2f + 0.01f;
                reach = new Vector4(Mathf.Min(reach.x, g.x - r), Mathf.Min(reach.y, g.y - r), Mathf.Max(reach.z, g.x + r), Mathf.Max(reach.w, g.y + r));
            }
            Shader.SetGlobalVector("_DisturbBounds", reach);

            // Bounding box of the wake (flow XZ), padded by its widest glow (~8 m):
            // pixels outside it skip the shader's 28-segment loop.
            Vector4 bounds = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
            for (int i = 0; i < MaxTrailPoints; i++)
            {
                trailPoints[i] = i < trail.Count ? trail[i] : Vector4.zero;
                if (i >= trail.Count) continue;
                bounds.x = Mathf.Min(bounds.x, trail[i].x); bounds.y = Mathf.Min(bounds.y, trail[i].y);
                bounds.z = Mathf.Max(bounds.z, trail[i].x); bounds.w = Mathf.Max(bounds.w, trail[i].y);
            }
            const float pad = 8f;
            Shader.SetGlobalVector("_TrailBounds", new Vector4(bounds.x - pad, bounds.y - pad, bounds.z + pad, bounds.w + pad));
            Shader.SetGlobalVectorArray("_TrailPoints", trailPoints);
            Shader.SetGlobalInt("_TrailCount", trail.Count);
            Shader.SetGlobalFloat("_TrailLife", trailLife);
        }

        public void Register(WaterDisturber d)
        {
            if (!disturbers.Contains(d)) disturbers.Add(d);
        }

        public void Unregister(WaterDisturber d)
        {
            disturbers.Remove(d);
        }

        // Adds a short glowing ripple (splashes, the boat's wake, orb pickups).
        public void AddRipple(Vector3 worldPosition, float radius, float strength, float life = -1f)
        {
            if (ripples.Count > 96) ripples.RemoveAt(0);   // forget the oldest

            Ripple r = new Ripple();
            r.position = new Vector2(worldPosition.x, worldPosition.z);
            r.radius = radius;
            r.strength = strength;
            r.age = 0f;
            r.life = life > 0f ? life : defaultRippleLife;
            ripples.Add(r);
        }

        // Height of the sea surface at this point (same result as the shader).
        public float GetWaterHeight(Vector3 worldPosition)
        {
            // Gerstner waves also push the water sideways, so the water that ends
            // up here started a little to the side. One correction step is enough.
            // (WaveOffset's sum without the normal: every floating thing asks several times a frame.)
            float x = worldPosition.x, z = worldPosition.z;
            float amplitude = WaveAmplitude(x, z);
            float sideX = 0f, sideZ = 0f, sampleZ = z + tideOffset;
            for (int i = 0; i < waveCount; i++)
            {
                Vector4 wave = waves[i], c = waveConst[i];
                float a = wave.z * amplitude * c.z * chop * Mathf.Cos(c.x * (wave.x * x + wave.y * sampleZ) + c.y);
                sideX += wave.x * a;
                sideZ += wave.y * a;
            }
            x -= sideX; z -= sideZ;
            amplitude = WaveAmplitude(x, z);
            sampleZ = z + tideOffset;
            float height = 0f;
            for (int i = 0; i < waveCount; i++)
            {
                Vector4 wave = waves[i], c = waveConst[i];
                height += wave.z * amplitude * c.z * Mathf.Sin(c.x * (wave.x * x + wave.y * sampleZ) + c.y);
            }
            return transform.position.y + height;
        }

        // Which way the water surface faces at this point (for tilting floating things).
        public Vector3 GetWaterNormal(Vector3 worldPosition)
        {
            Vector3 normal;
            WaveOffset(worldPosition.x, worldPosition.z, out normal);
            return normal;
        }

        // How far the water at this point is carried sideways by the waves right now.
        // Water moves in circles under a wave (forward on the crest, back in the trough),
        // so anything floating loosely drifts in the same little orbits.
        public Vector3 GetOrbitalOffset(Vector3 worldPosition)
        {
            Vector3 normal;
            Vector3 o = WaveOffset(worldPosition.x, worldPosition.z, out normal);
            return new Vector3(o.x, 0f, o.z);
        }

        /// <summary>The direction the wind (and the wind waves) travel, on the XZ plane.</summary>
        public Vector2 WindDirection { get { return wind; } }

        // The same Gerstner sum as the vertex shader (see OceanWaves in StarlitOcean.shader).
        Vector3 WaveOffset(float x, float z, out Vector3 normal)
        {
            float amplitude = WaveAmplitude(x, z);
            float sampleZ = z + tideOffset;   // the pattern flows with the tide

            Vector3 tangent = new Vector3(1f, 0f, 0f);
            Vector3 binormal = new Vector3(0f, 0f, 1f);
            Vector3 offset = Vector3.zero;

            for (int i = 0; i < waveCount; i++)
            {
                Vector4 wave = waves[i];
                float steepness = wave.z * amplitude;
                float k = 2f * Mathf.PI / wave.w;          // wave number
                float speed = Mathf.Sqrt(9.8f / k);       // real deep-water wave speed
                float f = k * (wave.x * x + wave.y * sampleZ - speed * oceanTime) + phases[i];
                float a = steepness / k;                   // wave height
                float sin = Mathf.Sin(f);
                float cos = Mathf.Cos(f);
                float side = steepness * chop;

                offset += new Vector3(wave.x * a * cos * chop, a * sin, wave.y * a * cos * chop);
                tangent += new Vector3(-wave.x * wave.x * side * sin, wave.x * steepness * cos, -wave.x * wave.y * side * sin);
                binormal += new Vector3(-wave.x * wave.y * side * sin, wave.y * steepness * cos, -wave.y * wave.y * side * sin);
            }

            normal = Vector3.Cross(binormal, tangent).normalized;
            return offset;
        }

        // Waves fade out far away and inside the calm lagoon (same as the shader).
        // The weather is already in each wave's steepness.
        float WaveAmplitude(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            float farFade = 1f - SmoothStep(waveFadeStart, waveFadeEnd, distance);

            float lagoonX = (x - calmZone.x) / Mathf.Max(calmZone.z, 0.001f);
            float lagoonZ = (z - calmZone.y) / Mathf.Max(calmZone.w, 0.001f);
            float lagoonDistance = Mathf.Sqrt(lagoonX * lagoonX + lagoonZ * lagoonZ);   // < 1 means inside
            float lagoonFade = SmoothStep(0.7f, 1.3f, lagoonDistance);

            return farFade * lagoonFade;
        }

        // Same as HLSL's smoothstep().
        static float SmoothStep(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
