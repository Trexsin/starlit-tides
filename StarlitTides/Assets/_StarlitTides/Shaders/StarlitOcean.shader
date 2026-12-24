// =============================================================================
//  STARLIT TIDES - Bioluminescent Ocean (URP, hand-written HLSL)
// -----------------------------------------------------------------------------
//  The hero shader of the game. One pass does all of this:
//    VERTEX   - up to 12 summed Gerstner waves (OceanController builds them:
//               4 long swells + a wind sea spread around the wind), each at its
//               real deep-water speed sqrt(g/k) and its own phase
//             - distance fade, calm zone for the lagoon, steepness kept under
//               the point where crests loop over (_OceanChop)
//             - the whole wave pattern scrolls toward -Z  (the "tide")
//    FRAGMENT - the same wave sum again per pixel (exact normals at the crests,
//               and the surface Jacobian: where it drops the crest is folding
//               over, so whitecaps break there and glow)
//             - short "capillary" detail waves that each move at their own
//               dispersion speed, warped and brushed rougher in drifting
//               patches by wind gusts (cat's paws)
//             - light scattered through the thin tops of waves (subsurface)
//             - SEA GLITTER (_Glitter): tiny multicolour glints fixed to the
//               water (ice blue, white, pale gold, rose, lilac), each twinkling
//               slowly on its own clock; the brightest flare into 4-point stars,
//               and wave faces that catch the moon or sky sparkle the most
//             - FANTASY layer (_Fantasy, off): slow drifting fields of teal, violet
//               and rose under the surface, a pearly thin-film sheen on the
//               reflections, pastel colour along crests, foam and sparkles,
//               and soft bands of light rolling across the sea
//             - depth-based colour  (shallow teal -> deep navy) using the
//               camera Depth Texture
//             - refraction of what is under the water (camera Opaque Texture)
//             - Fresnel reflection of the sky / reflection probe
//             - moonlight glint + a glittering "moon path"
//             - reflections of village lanterns (URP additional lights)
//             - a soft wet foam patch where the water touches things + white wave-crest foam
//             - BIOLUMINESCENCE: neon cyan glow on crests, breaking surf,
//               twinkling plankton sparkles, and glowing rings wherever an
//               object touches the water (boat, rocks, jellyfish, orbs)
//             - global "Starburst" boost that lights up the whole sea
//             - URP fog
//
//  Driven at runtime by OceanController.cs, which sets these GLOBAL values:
//    _OceanTime, _TideOffset, _WaveScale, _SeaGlowBoost, _SeaGlowColor,
//    _DisturbPoints[32], _DisturbCount
//
//  REQUIREMENTS: URP Asset > Depth Texture ON and Opaque Texture ON.
// =============================================================================
Shader "StarlitTides/Ocean"
{
    Properties
    {
        [Header(Water Colour)]
        _ShallowColor   ("Shallow Colour", Color) = (0.06, 0.42, 0.48, 1)
        _DeepColor      ("Deep Colour", Color) = (0.008, 0.02, 0.07, 1)
        _HorizonColor   ("Horizon Colour (grazing angles)", Color) = (0.07, 0.08, 0.2, 1)
        _DepthDistance  ("Depth Fade Distance (m)", Range(0.5, 30)) = 6
        _Absorption     ("Underwater Absorption (RGB)", Vector) = (0.45, 0.12, 0.08, 0)
        _RefractionStrength ("Refraction Strength", Range(0, 0.1)) = 0.025
        _SeeThrough     ("See-Through (swimmers just under the surface)", Range(0, 1)) = 0.85

        [Header(Reflection and Lighting)]
        _ReflectionStrength ("Reflection Strength", Range(0, 2)) = 0.9
        _ReflectionRoughness ("Reflection Roughness", Range(0, 1)) = 0.04
        _FresnelPower   ("Fresnel Power", Range(1, 10)) = 5
        _SpecularPower  ("Moon Glint Sharpness", Range(16, 2048)) = 900
        _SpecularIntensity ("Moon Glint Intensity", Range(0, 20)) = 8
        _MoonPathGlitter ("Moon Path Glitter", Range(0, 10)) = 4.5
        _LanternReflection ("Lantern Reflection Strength", Range(0, 10)) = 2.5

        [Header(Waves  xy dir  z steepness  w wavelength)]
        _WaveA ("Wave A", Vector) = (0.3, -1, 0.16, 24)
        _WaveB ("Wave B", Vector) = (-0.71, -0.69, 0.12, 13.7)
        _WaveC ("Wave C", Vector) = (0.83, -0.37, 0.10, 7.3)
        _WaveD ("Wave D", Vector) = (-0.41, -1, 0.07, 3.9)
        _WaveFadeStart ("Wave Fade Start (m from centre)", Float) = 180
        _WaveFadeEnd   ("Wave Fade End (m from centre)", Float) = 650
        _CalmZone ("Calm Zone (centre XZ, radius XZ)", Vector) = (-85, 95, 34, 28)
        _TideInfluence ("Tide Scroll Influence", Range(0, 1)) = 1

        [Header(Breaking waves and light through the crests)]
        _WhitecapStart  ("Whitecap Fold (Jacobian below this breaks)", Range(0, 1.2)) = 0.62
        _WhitecapAmount ("Whitecap Foam", Range(0, 1)) = 0
        _WhitecapGlow   ("Whitecap Plankton Glow", Range(0, 4)) = 0
        [HDR] _SSSColor ("Light Through Crests Colour", Color) = (0.05, 0.6, 0.5, 1)
        _SSSStrength    ("Light Through Crests Strength", Range(0, 4)) = 0

        [Header(Ripples)]
        _RippleScale    ("Ripple Scale", Float) = 0.5
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.35
        _RippleSpeed    ("Ripple Speed", Float) = 0.6

        [Header(Foam)]
        [HDR] _FoamColor ("Foam Colour", Color) = (0.45, 0.85, 1.0, 1)
        _FoamDistance   ("Shore Foam Distance (m)", Range(0.1, 6)) = 1.1
        _FoamSpeed      ("Shore Foam Speed", Float) = 0.35
        _FoamScale      ("Foam Noise Scale", Float) = 0.6
        _CrestFoamThreshold ("Crest Foam Height", Float) = 0.62
        _CrestFoamAmount ("Crest Foam Amount", Range(0, 1)) = 0.18

        [Header(Bioluminescence)]
        [HDR] _BioColor ("Bioluminescence Colour", Color) = (0.15, 2.6, 3.2, 1)
        [HDR] _BioColor2 ("Bioluminescence Colour 2 (blooms)", Color) = (2.2, 0.35, 3.0, 1)
        [HDR] _SparkleColor3 ("Sparkle Accent Colour", Color) = (3.4, 2.2, 0.5, 1)
        _BioHueScale ("Colour Bloom Size", Float) = 0.02
        _BioAmbient     ("Ambient Plankton Glow", Range(0, 2)) = 0.02
        _BioCrest       ("Wave Crest Glow", Range(0, 4)) = 0.1
        _BioShore       ("Breaking Surf Glow", Range(0, 6)) = 1.6
        _BioDisturb     ("Disturbance Glow", Range(0, 10)) = 3.0
        _SparkleScale   ("Plankton Sparkle Cell Size (m)", Float) = 1.1
        _SparkleDensity ("Plankton Sparkle Density", Range(0, 1)) = 0.35
        _SparkleIntensity ("Plankton Sparkle Intensity", Range(0, 20)) = 5

        [Header(Sea Glitter)]
        _Glitter        ("Sea Glitter", Range(0, 3)) = 1
        _GlitterDensity ("Glitter Density", Range(0, 1)) = 0.7

        [Header(Fantasy)]
        _Fantasy        ("Fantasy Colour Amount (0 = natural colours)", Range(0, 1)) = 0
        _DreamColorA    ("Dream Colour A (teal)", Color) = (0.01, 0.48, 0.55, 1)
        _DreamColorB    ("Dream Colour B (violet)", Color) = (0.2, 0.07, 0.5, 1)
        _DreamColorC    ("Dream Colour C (rose)", Color) = (0.52, 0.07, 0.38, 1)
        _DreamColorD    ("Dream Colour D (gold)", Color) = (0.48, 0.32, 0.06, 1)
        _DreamScale     ("Dream Field Size", Float) = 0.034
        _DreamGlow      ("Dream Inner Glow", Range(0, 2)) = 0.72
        _Iridescence    ("Pearl Sheen", Range(0, 2)) = 1.1
        _LightBands     ("Rolling Light Bands", Range(0, 1)) = 0.26
        _Silkiness      ("Silkiness (calmer ripples)", Range(0, 1)) = 0

        [Header(Stylized look)]
        _StylizeAmount  ("Stylize Amount (0 = realistic)", Range(0, 1)) = 1
        _NearColor      ("Near Water Colour (looking down)", Color) = (0.035, 0.34, 0.42, 1)
        _ReflectionTint ("Reflection Tint (no grey wash)", Color) = (0.46, 0.56, 0.72, 1)
        _ColorBands     ("Colour Bands", Range(1, 8)) = 4
        _BandSoftness   ("Band Softness", Range(0.01, 0.5)) = 0.45
        _StarGlint      ("Star Glint Strength", Range(0, 20)) = 5
        _StarGlintCell  ("Star Glint Cell Size (m)", Float) = 1.1
        _MicroRipple    ("Micro Ripple Strength", Range(0, 1)) = 0.12
        _FoamLines      ("Crest Foam Lines", Range(0, 1)) = 0.2
        [HDR] _TrailColor ("Wake Glow Colour", Color) = (0.25, 2.3, 2.6, 1)
        _TrailWidth     ("Wake Width (m)", Float) = 0.75
        _TrailStrength  ("Wake Strength", Range(0, 6)) = 1.8
    }

    SubShader
    {
        // Rendered after opaque objects (so it can read their depth and colour)
        // but before normal transparent effects (particles render on top).
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForward" }

            // The water is drawn fully opaque: "transparency" comes from
            // sampling the scene colour behind it (refraction). This avoids
            // sorting problems and lets particles depth-test against the sea.
            Blend Off
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OceanVert
            #pragma fragment OceanFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // Low quality setting: cheaper ripples, no lantern reflections (set by SettingsManager).
            #pragma multi_compile _ STARLIT_QUALITY_LOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #define STARLIT_NOISE_TEXTURE   // value noise from a texture of random numbers (StarlitNoiseTextures.cs)
            #include "StarlitNoise.hlsl"

            // ---------- per-material values (SRP Batcher compatible) ----------
            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor, _DeepColor, _HorizonColor;
                float  _DepthDistance;
                float4 _Absorption;
                float  _RefractionStrength;
                float  _SeeThrough;
                float  _ReflectionStrength, _ReflectionRoughness, _FresnelPower;
                float  _SpecularPower, _SpecularIntensity, _MoonPathGlitter, _LanternReflection;
                float4 _WaveA, _WaveB, _WaveC, _WaveD;
                float  _WaveFadeStart, _WaveFadeEnd;
                float4 _CalmZone;
                float  _TideInfluence;
                float  _WhitecapStart, _WhitecapAmount, _WhitecapGlow;
                float4 _SSSColor;
                float  _SSSStrength;
                float  _RippleScale, _RippleStrength, _RippleSpeed;
                float4 _FoamColor;
                float  _FoamDistance, _FoamSpeed, _FoamScale, _CrestFoamThreshold, _CrestFoamAmount;
                float4 _BioColor, _BioColor2, _SparkleColor3;
                float  _BioHueScale;
                float  _BioAmbient, _BioCrest, _BioShore, _BioDisturb;
                float  _SparkleScale, _SparkleDensity, _SparkleIntensity;
                float  _StylizeAmount;
                float4 _NearColor, _ReflectionTint;
                float  _ColorBands, _BandSoftness, _StarGlint, _StarGlintCell, _MicroRipple, _FoamLines;
                float4 _TrailColor;
                float  _TrailWidth, _TrailStrength;
                float  _Glitter, _GlitterDensity;
                float  _Fantasy;
                float4 _DreamColorA, _DreamColorB, _DreamColorC, _DreamColorD;
                float  _DreamScale, _DreamGlow, _Iridescence, _LightBands, _Silkiness;
            CBUFFER_END

            // ---------- global values written by OceanController.cs ----------
            float  _OceanTime;        // our own clock (matches the CPU copy)
            float  _TideOffset;       // metres the sea pattern has flowed toward -Z
            float  _WaveScale;        // weather: 1 = calm night, ~1.8 = storm
            float  _SeaGlowBoost;     // Starburst power-up: 0..1
            float4 _SeaGlowColor;     // Starburst tint (HDR)
            float  _SeaNightGlow;     // 0 = no plankton glow (daytime in the intro), 1 = full
            float4 _DisturbPoints[32];// xy = world XZ, z = radius, w = strength
            int    _DisturbCount;
            float4 _DisturbBounds;    // box around every glow point (min x, min z, max x, max z)
            float  _StarlitLaneHalfWidth; // PlayArea.cs: half width of the play lane (0 = no channel tint)
            float4 _TrailPoints[28];      // boat wake: flow XZ, time recorded, strength (oldest first)
            int    _TrailCount;
            float  _TrailLife;
            float4 _TrailBounds;          // wake bounding box in flow XZ (min x, min z, max x, max z)
            #define OCEAN_MAX_WAVES 12
            float4 _OceanWaves[OCEAN_MAX_WAVES];  // dir x, dir z (normalised), steepness (weather in), wavelength
            float  _OceanPhases[OCEAN_MAX_WAVES];
            // Per-wave values that are the same for every vertex and pixel, worked out
            // once a frame by OceanController.cs: x = wave number k = 2 pi / wavelength,
            // y = the wave's phase now (its phase minus k * speed * time, wrapped),
            // z = 1 / k.  Same sum as before, without a divide and a square root per
            // wave per pixel (and more precise late in a long run).
            float4 _OceanWaveConst[OCEAN_MAX_WAVES];
            int    _OceanWaveCount;
            float  _OceanChop;                    // sideways motion scale that stops crests looping over
            float4 _OceanWind;                    // xy = wind direction

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  waveHeight : TEXCOORD2;   // vertical displacement, for crest foam/glow
                float  eyeDepth   : TEXCOORD3;   // view-space depth of the water surface
                float  fogFactor  : TEXCOORD4;
                float2 flowXZ     : TEXCOORD5;   // world XZ shifted by the tide
                float2 gridXZ     : TEXCOORD6;   // world XZ before the waves moved it (for the per-pixel wave sum)
                float  jacobian   : TEXCOORD7;   // < 1 where the surface is squeezed (crests), < ~0.6 breaking
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // -----------------------------------------------------------------
            // The sea surface: a sum of Gerstner waves.
            // Each wave moves the water in circles: it bunches up at crests
            // (sharp peaks) and spreads out in troughs, which is what makes it
            // look like water instead of a sine-wave carpet. Each wave travels
            // at the deep-water speed for its length, c = sqrt(g / k), so long
            // swells overtake short chop and the crests meet and part in groups.
            //
            // Also returns the exact normal (from the summed tangent/binormal)
            // and the Jacobian of the sideways motion: 1 on flat water, smaller
            // where the surface is squeezed together at a crest, and near 0
            // where the crest is about to fold over (that's where it breaks).
            // OceanController.WaveOffset runs the same sum on the CPU.
            // -----------------------------------------------------------------
            float3 OceanWaves(float2 p, float amp, out float3 normal, out float jacobian)
            {
                float3 offset = 0;
                float3 tangent = float3(1, 0, 0);
                float3 binormal = float3(0, 0, 1);
                float jxx = 1, jzz = 1, jxz = 0;
                // Faded out (far away, or in the calm lagoon): flat water, nothing to add.
                if (amp <= 0.0) { normal = float3(0, 1, 0); jacobian = 1; return 0; }
                [unroll] for (int i = 0; i < OCEAN_MAX_WAVES; i++)
                {
                    if (i >= _OceanWaveCount) break;
                    float4 w = _OceanWaves[i];
                    float4 wc = _OceanWaveConst[i];
                    float q = w.z * amp;                       // steepness here
                    float2 d = w.xy;
                    // k * (d.p - c t) + phase, with c = sqrt(g / k) the deep-water speed
                    float f = wc.x * dot(d, p) + wc.y;
                    float a = q * wc.z;                        // amplitude
                    float s, co;
                    sincos(f, s, co);
                    float qs = q * _OceanChop * s;

                    offset   += float3(d.x * a * co * _OceanChop, a * s, d.y * a * co * _OceanChop);
                    tangent  += float3(-d.x * d.x * qs, d.x * q * co, -d.x * d.y * qs);
                    binormal += float3(-d.x * d.y * qs, d.y * q * co, -d.y * d.y * qs);
                    jxx -= d.x * d.x * qs;
                    jzz -= d.y * d.y * qs;
                    jxz -= d.x * d.y * qs;
                }
                normal = normalize(cross(binormal, tangent));
                jacobian = jxx * jzz - jxz * jxz;
                return offset;
            }

            // How strong the waves are at this world position (0..1):
            // fades out far away (no aliasing at the horizon) and inside the
            // calm lagoon ellipse.  Mirrored exactly in OceanController.cs.
            // (The weather is already in each wave's steepness.)
            float WaveAmplitude(float2 worldXZ)
            {
                float dist = length(worldXZ);
                float far = 1.0 - smoothstep(_WaveFadeStart, _WaveFadeEnd, dist);
                float2 e = (worldXZ - _CalmZone.xy) / max(_CalmZone.zw, 0.001);
                float calm = smoothstep(0.7, 1.3, length(e));
                return far * calm;
            }

            Varyings OceanVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.gridXZ = posWS.xz;

                // The tide: sample the wave field further "upstream" so the
                // whole pattern flows toward the camera (-Z).
                float2 p = posWS.xz + float2(0, _TideOffset * _TideInfluence);
                float amp = WaveAmplitude(posWS.xz);

                float3 normal;
                float jacobian;
                float3 offset = OceanWaves(p, amp, normal, jacobian);
                posWS += offset;

                OUT.positionWS = posWS;
                OUT.normalWS   = normal;
                OUT.jacobian   = jacobian;
                OUT.waveHeight = offset.y;
                OUT.flowXZ     = posWS.xz + float2(0, _TideOffset * _TideInfluence);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.eyeDepth   = -TransformWorldToView(posWS).z;
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // Short waves too small for the mesh (3.3 m down to a hand's width),
            // added to the normal only. Each one is a real travelling wave:
            // spread around the wind (shorter ones spread wider) and moving at
            // its own deep-water speed, so the fine texture slides and shears
            // across the swell the way it does at sea. A slow warp bends their
            // crests, and drifting gust patches ("cat's paws") make some of the
            // sea rougher and some glassy. A little fine noise on top keeps it
            // from ever looking regular.
            #define DETAIL_WAVES 12
            static const float3 kDetail[DETAIL_WAVES] =        // wavelength (m), angle from wind (rad), slope
            {
                float3(3.30,  0.35, 0.16), float3(2.61, -0.62, 0.16), float3(2.07,  0.93, 0.15),
                float3(1.63, -0.21, 0.15), float3(1.29,  1.31, 0.14), float3(1.02, -1.12, 0.14),
                float3(0.81,  0.08, 0.13), float3(0.64,  0.71, 0.13), float3(0.51, -0.87, 0.12),
                float3(0.40,  1.62, 0.12), float3(0.32, -1.47, 0.11), float3(0.25,  0.49, 0.11),
            };

            // footprint = metres of water one pixel covers (fwidth): ripples shorter than a few
            // pixels are faded out instead of aliasing into busy stripes and moire.
            float3 RippleNormal(float2 flowXZ, float distanceFade, float footprint)
            {
                // Far water has the ripples faded to nothing anyway: skip the work there.
                if (distanceFade <= 0.001) return float3(0, 1, 0);
                float2 wind = _OceanWind.xy;
                if (dot(wind, wind) < 0.01) wind = float2(0.29, -0.96);
                float2 side = float2(-wind.y, wind.x);

                // Gusts: big soft patches that drift downwind, rough where they pass.
                float gust = SN_Fbm2(flowXZ * 0.035 - wind * (_OceanTime * 0.12), 2);
                float rough = lerp(0.45, 1.55, smoothstep(0.3, 0.75, gust));

            #if defined(STARLIT_QUALITY_LOW)
                const int count = 6;
                float2 p = flowXZ;
            #else
                const int count = DETAIL_WAVES;
                float2 warp = float2(SN_Noise2(flowXZ * 0.21), SN_Noise2(flowXZ * 0.21 + 17.3)) - 0.5;
                float2 p = flowXZ + warp * 1.6;
            #endif
                float t = _OceanTime * max(_RippleSpeed, 0.05) / 0.6;   // _RippleSpeed 0.6 = real speed
                float2 slope = 0;
                [unroll] for (int i = 0; i < count; i++)
                {
                    float3 w = kDetail[i];
                    // Longest first: once one is too fine for these pixels (aa below is 0) so are the rest.
                    if (w.x <= 3.0 * footprint) break;
                    float2 d = wind * cos(w.y) + side * sin(w.y);
                    float k = TWO_PI / w.x;
                    float f = k * dot(d, p) - sqrt(9.8 * k) * t + i * 2.39996;
                    float aa = smoothstep(3.0, 8.0, w.x / footprint);   // wavelength in pixels
                    slope += d * (w.z * cos(f) * aa);
                }
                slope *= rough * 2.0;
            #if !defined(STARLIT_QUALITY_LOW)
                // Fine noise: the crisp sparkle of close water, faded out with distance.
                float fine = smoothstep(4.0, 10.0, 0.23 / footprint);
                if (fine > 0.0)   // (most of the sea on screen is too far away for it)
                {
                    float2 pf = flowXZ * (_RippleScale * 4.3) + float2(t * 0.66, -t * 0.48);
                    float ef = 0.2;
                    float f0 = SN_Fbm2(pf, 2);
                    float fx = SN_Fbm2(pf + float2(ef, 0), 2);
                    float fz = SN_Fbm2(pf + float2(0, ef), 2);
                    slope += float2(fx - f0, fz - f0) / ef * _MicroRipple * rough * 0.6 * distanceFade * fine;
                }
            #endif
                slope *= _RippleStrength * distanceFade;
                return normalize(float3(-slope.x, 1, -slope.y));
            }

            // Twinkling plankton: one random point per grid cell that blinks.
            float PlanktonSparkle(float2 flowXZ, float cellSize, float density)
            {
                float2 p = flowXZ / cellSize;
                float2 cell = floor(p);
                float2 f = frac(p);
                float3 h = SN_Hash32(cell);
                if (h.z > density) return 0;
                float2 starPos = 0.2 + 0.6 * h.xy;
                float d = length(f - starPos);
                float blink = saturate(sin(_OceanTime * (1.5 + h.x * 3.0) + h.y * 40.0) * 1.4 - 0.4);
                float dotShape = saturate(1.0 - d / 0.16);
                return dotShape * dotShape * blink;
            }

            // Glow from every object touching the water: a bright core plus
            // an expanding ring, like light spilling out of disturbed plankton.
            float DisturbanceGlow(float3 posWS)
            {
                float glow = 0;
                // Outside the box around all the points (each reaches 2 x its radius): no glow.
                if (any(posWS.xz < _DisturbBounds.xy) || any(posWS.xz > _DisturbBounds.zw)) return 0;
                [loop] for (int i = 0; i < _DisturbCount; i++)
                {
                    float4 dp = _DisturbPoints[i];
                    float r = max(dp.z, 0.05);
                    float d = distance(posWS.xz, dp.xy);
                    if (d > r * 2.0) continue;
                    // A bright core fading into a soft halo: light spilling out of the plankton.
                    // (No ring: a crisp ring read as a circle outline around everything that glows.)
                    float core = exp(-(d * d) / (r * r * 0.07));
                    float halo = exp(-(d * d) / (r * r * 0.5)) * 0.22;
                    glow += (core + halo) * dp.w;
                }
                return glow;
            }

            // Many overlapping ripples (e.g. a fast dash) would add up to a solid
            // blown-out blob. This curve grows linearly at first, then levels off.
            float SoftLimit(float x) { return x / (1.0 + x * 0.6); }

            // ---------------- Stylized helpers ----------------
            // Soft posterize: n flat bands with a smooth step between them.
            float SoftBands(float x, float n, float softness)
            {
                float k = x * n;
                float band = floor(k) + smoothstep(0.5 - softness, 0.5 + softness, frac(k));
                return saturate(band / n);
            }

            // One twinkling 4-point star per cell (where the moon glints on the
            // waves): fewer, larger sparkles instead of single noisy pixels.
            // Fades out once a cell is only a few pixels wide (no aliasing).
            float StarGlint(float2 flowXZ, float cell)
            {
                float2 p = flowXZ / cell;
                float2 c = floor(p);
                float3 h = SN_Hash32(c + 17.0);
                if (h.z > 0.45) return 0;
                float2 o = frac(p) - 0.5 - (h.xy - 0.5) * 0.5;
                float core = saturate(1.0 - length(o) / 0.08);
                float arms = saturate(1.0 - abs(o.x) / 0.014) * saturate(1.0 - abs(o.y) / 0.24)
                           + saturate(1.0 - abs(o.y) / 0.014) * saturate(1.0 - abs(o.x) / 0.24);
                float twinkle = 0.45 + 0.55 * sin(_OceanTime * (2.0 + h.x * 4.0) + h.y * 30.0);
                float pixels = 1.0 / max(fwidth(p.x), 1e-4);          // cell size in pixels
                return (core * core * 1.6 + arms * 0.7) * twinkle * saturate((pixels - 6.0) / 10.0);
            }

            // The boat's glowing wake: a soft ribbon through the recorded points (in
            // flow space, so it drifts away with the water), widening a little and
            // fading with age.
            float WakeGlow(float2 flowXZ)
            {
                if (_TrailCount < 2) return 0;
                if (any(flowXZ < _TrailBounds.xy) || any(flowXZ > _TrailBounds.zw)) return 0;   // outside the wake's box
                float glow = 0;
                [loop] for (int i = 0; i < _TrailCount - 1; i++)
                {
                    float4 a = _TrailPoints[i], b = _TrailPoints[i + 1];
                    float2 ab = b.xy - a.xy;
                    float len2 = dot(ab, ab);
                    // A segment the boat barely moved along (stopped, starting, turning on the spot)
                    // is skipped: piled-up points spread into a round glowing pool around the boat.
                    if (len2 < 0.04) continue;
                    float t = saturate(dot(flowXZ - a.xy, ab) / len2);
                    float d = distance(flowXZ, a.xy + ab * t);
                    float age = _OceanTime - lerp(a.z, b.z, t);
                    float life = saturate(1.0 - age / max(_TrailLife, 0.01));
                    float w = _TrailWidth * (1.0 + age * 0.35);
                    if (d > w * 2.0) continue;
                    // A soft ribbon only: the bright edge band drew a ring wherever the wake curled.
                    float g = exp(-(d * d) / (w * w)) * 0.7;
                    glow = max(glow, g * life * life * lerp(a.w, b.w, t));
                }
                return glow;
            }

            // ---------------- Sea glitter ----------------
            // One glint per cell (kept inside its cell, so one lookup is enough), fixed
            // to the water. Each has its own colour and slow twinkle; a few of the
            // brightest flare into soft 4-point stars when they flash. Fades out once
            // a cell is only a few pixels wide, so far water never shimmers into noise.
            float3 SeaGlitter(float2 p, float cell, float keep, float seed)
            {
                float2 q = p / cell;
                float pixels = 1.0 / max(fwidth(q.x), 1e-4);          // cell size on screen
                float fade = saturate((pixels - 5.0) / 9.0);
                float2 c = floor(q) + seed;
                float h = SN_Hash12(c);
                if (h > keep || fade <= 0.0) return 0;
                float3 hh = SN_Hash32(c + 7.1);
                float2 o = frac(q) - 0.5 - (hh.xy - 0.5) * 0.36;
                float speed = 0.9 + hh.z * 2.6;                        // slow, soothing twinkle
                float tw = sin(_OceanTime * speed + h * 91.0) * 0.5 + 0.5;
                float flash = pow(tw, 9.0);
                float size = 0.1 + 0.07 * hh.x;
                float d = length(o) / size;
                float dotGlint = saturate(1.0 - d);
                float halo = exp(-d * d * 0.45);
                float rays = saturate(1.0 - abs(o.x) / (size * 0.14)) * saturate(1.0 - abs(o.y) / 0.42)
                           + saturate(1.0 - abs(o.y) / (size * 0.14)) * saturate(1.0 - abs(o.x) / 0.42);
                float star = h < keep * 0.4 ? rays * rays * flash : 0.0;
                float hue = frac(hh.x * 7.31 + hh.y * 3.17);
                float3 tint = hue < 0.34 ? float3(0.75, 1.15, 1.4)      // ice blue
                            : hue < 0.58 ? float3(1.2, 1.2, 1.2)        // white
                            : hue < 0.76 ? float3(1.5, 1.08, 0.45)      // pale gold
                            : hue < 0.9  ? float3(1.5, 0.65, 1.1)       // soft rose
                            :              float3(1.05, 0.75, 1.55);    // lilac
                return tint * (dotGlint * sqrt(dotGlint) * (0.7 + flash * 4.0) + halo * (0.06 + flash * 0.4) + star * 2.2)
                       * (0.25 + 0.75 * tw) * fade;
            }

            // ---------------- Fantasy helpers ----------------
            // A soft pastel rainbow: cyan -> violet -> rose -> gold -> back (t wraps).
            float3 PastelHue(float t)
            {
                float3 c = 0.5 + 0.5 * cos(TWO_PI * (t + float3(0.0, 0.33, 0.67)));
                return lerp(c, float3(0.72, 0.68, 1.0), 0.14);
            }

            // Big, slow drifting colour fields under the surface: teal, violet, rose.
            // Returns the colour; 'field' is the noise it came from (reused for sheen and foam).
            float3 DreamColor(float2 flowXZ, out float field)
            {
                float2 p = flowXZ * _DreamScale;
                float n1 = SN_Fbm2(p + float2(_OceanTime * 0.006, -_OceanTime * 0.004), 3);
                float n2 = SN_Noise2(p * 1.7 + float2(11.0, 3.0) - _OceanTime * 0.009);
                field = n1;
                float3 c = lerp(_DreamColorA.rgb, _DreamColorB.rgb, smoothstep(0.38, 0.62, n1));
                c = lerp(c, _DreamColorC.rgb, smoothstep(0.55, 0.82, n2) * 0.9);
                // small golden pools where both fields run low
                float n3 = SN_Noise2(p * 2.6 + float2(-7.0, 19.0) + _OceanTime * 0.007);
                return lerp(c, _DreamColorD.rgb, smoothstep(0.66, 0.86, n3) * 0.8);
            }

            half4 OceanFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 posWS = IN.positionWS;
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                float camDist = length(GetCameraPositionWS() - posWS);
                float nearFade = 1.0 - smoothstep(60.0, 260.0, camDist);  // fade detail with distance

                // ---- normal: big waves (per pixel near the camera) + small ripples ----
                float3 waveN = normalize(IN.normalWS);
                float jacobian = IN.jacobian;
                #if !defined(STARLIT_QUALITY_LOW)
                if (nearFade > 0.001)
                {
                    // The grid position interpolates exactly, so the wave sum here gives
                    // the true crest shape and fold, not one smoothed between vertices.
                    float3 pixelN;
                    float pixelJ;
                    OceanWaves(IN.gridXZ + float2(0, _TideOffset * _TideInfluence), WaveAmplitude(IN.gridXZ), pixelN, pixelJ);
                    waveN = normalize(lerp(waveN, pixelN, nearFade));
                    jacobian = lerp(jacobian, pixelJ, nearFade);
                }
                #endif
                float footprint = max(length(fwidth(IN.flowXZ)), 1e-4);
                float3 rippleN = RippleNormal(IN.flowXZ, nearFade * (1.0 - _Silkiness * 0.6), footprint);
                float3 N = normalize(float3(waveN.xz + rippleN.xz, waveN.y * rippleN.y).xzy);
                // The colour ramp reads the big waves, not every ripple: banding the full
                // rippled normal drew contour lines and marbled blotches all over the sea.
                float3 Nbody = normalize(float3(waveN.xz + rippleN.xz * 0.25, waveN.y).xzy);

                // ---- water depth from the camera depth texture ----
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterDepth = max(sceneEye - IN.eyeDepth, 0);

                // ---- refraction: bend the view of what is underwater ----
                float2 refrUV = screenUV + N.xz * _RefractionStrength * saturate(waterDepth * 0.5);
                float refrEye = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                float refrDepth = refrEye - IN.eyeDepth;
                if (refrDepth < 0) { refrUV = screenUV; refrDepth = waterDepth; } // don't refract things in front
                float3 sceneBelow = SampleSceneColor(refrUV);

                // ---- water body colour (Beer-Lambert style absorption) ----
                float3 transmittance = exp(-refrDepth * _Absorption.rgb);
                float depthFactor = 1.0 - exp(-refrDepth / _DepthDistance);
                float3 waterTint = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFactor);
                // Nothing under the surface shows through: the submerged part of every rock, buoy and log
                // (lit, with its ink outline) showed as a hard-edged band hugging each one at the waterline.
                float clear = 0.0;
                float3 body = waterTint;

                // ---- Stylized colour ramp ----
                // Looking down at near water = teal, grazing / far water = deep indigo,
                // softly posterized into a few bands (painted, not photographic).
                // (Only a faint hint of what sits just under the surface shows through.)
                {
                    float facing = saturate(saturate(dot(Nbody, viewDirWS)) * 1.25);
                    float nearAmt = 1.0 - smoothstep(25.0, 220.0, camDist);
                    float ramp = SoftBands(facing * lerp(0.35, 1.0, nearAmt), _ColorBands, _BandSoftness);
                    float3 styl = lerp(_DeepColor.rgb, _NearColor.rgb, ramp);
                    styl = lerp(body, styl, 1.0 - clear);   // the painted ramp everywhere: no shallow-tint patches
                    body = lerp(body, styl, _StylizeAmount);
                }

                // ---- see-through: whatever swims a few metres under the surface shows through ----
                // Not at the waterline (that was the hard band round rocks), and it fades out with
                // depth so the sea still reads as deep water.
                {
                    // Measured straight down, not along the view ray, so the fades sit at the same depth
                    // whether the camera looks down at the water or along it.
                    float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                    float below = refrDepth / max(dot(-viewDirWS, camFwd), 0.2) * saturate(viewDirWS.y);
                    float seen = smoothstep(0.2, 0.7, below) * (1.0 - smoothstep(2.2, 4.5, below));
                    float3 glimpse = lerp(sceneBelow, waterTint, 0.25 + 0.35 * smoothstep(0.4, 3.5, below));
                    body = lerp(body, glimpse, seen * _SeeThrough);
                }

                // ---- fantasy: drifting dream colours in the water ----
                float dreamField = 0.5;
                float3 dream = 0;
                if (_Fantasy > 0.001) dream = DreamColor(IN.flowXZ, dreamField);   // off by default: skip its noise
                {
                    float lum = Luminance(body);
                    float3 tinted = dream * saturate(0.45 + lum * 3.2);
                    body = lerp(body, tinted, _Fantasy * 0.72 * saturate(depthFactor * 1.7 + 0.2));
                }

                // ---- Fresnel reflection of sky + reflection probe ----
                float NdotV = saturate(dot(N, viewDirWS));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, _FresnelPower);
                float3 R = reflect(-viewDirWS, N);
                R.y = abs(R.y);   // never reflect "below" the horizon
                float3 reflection = GlossyEnvironmentReflection(R, posWS, _ReflectionRoughness, 1.0, screenUV) * _ReflectionStrength;
                reflection = lerp(reflection, _HorizonColor.rgb, saturate(1.0 - nearFade) * 0.35);

                // Tint the reflection toward indigo-lilac instead of a grey wash,
                // (The fresnel is not banded: on rippled water that drew contour rings.)
                reflection = lerp(reflection, Luminance(reflection) * _ReflectionTint.rgb * 1.3, _StylizeAmount * 0.5);
                // ---- fantasy: pearly sheen ----
                // Like a thin film of oil or mother-of-pearl: the reflection shifts
                // through soft pastel hues with the viewing angle and the slow drift.
                // (The fantasy colours below are all mixed in by _Fantasy: when it is 0
                // they would be mixed in at zero, so they are skipped instead.)
                if (_Fantasy > 0.0)
                {
                    float3 pearl = PastelHue(NdotV * 1.8 + dreamField * 2.5 + dot(IN.flowXZ, float2(0.006, 0.004)) + _OceanTime * 0.025);
                    reflection = lerp(reflection, reflection * pearl * 1.7 + pearl * 0.035, saturate(_Iridescence * _Fantasy));
                }
                fresnel *= lerp(1.0, 0.82, _Fantasy);   // let the colour under the surface show past the sky's mirror
                float3 color = lerp(body, reflection, fresnel);
                // The water glows softly from within in the dream colours, so pools of
                // aqua, violet and rose show through even where it mirrors the sky.
                color += dream * _DreamGlow * _Fantasy * (0.55 + 0.45 * fresnel) * (0.6 + 0.4 * _SeaNightGlow);

                // ---- moonlight: sharp glint + glittering moon path ----
                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + viewDirWS);
                float NdotH = saturate(dot(N, H));
                float glint = pow(NdotH, _SpecularPower) * _SpecularIntensity * lerp(1.0, 0.2, _StylizeAmount);   // Fewer pixel speckles
                float glitterCells = PlanktonSparkle(IN.flowXZ * 3.0 + _OceanTime * 0.5, 0.35, 0.6);
                float moonPath = pow(NdotH, _SpecularPower * 0.08) * glitterCells * _MoonPathGlitter;
                color += (glint + moonPath) * mainLight.color;
                // Star-shaped glints where the moon catches the waves
                #if !defined(STARLIT_QUALITY_LOW)
                    float starMask = pow(NdotH, _SpecularPower * 0.1);
                    color += StarGlint(IN.flowXZ, _StarGlintCell) * starMask * _StarGlint * _StylizeAmount * mainLight.color;
                #endif

                // ---- light through the crests ----
                // The thin top of a wave lets light through. Looking toward the
                // moon (or the low sunset sun) the crests between you and it
                // glow teal-green from inside; a little of it shows from any side.
                if (_SSSStrength > 0.0)
                {
                    float crestHeight = saturate(IN.waveHeight / (0.75 * max(_WaveScale, 0.2)) * 0.5 + 0.5);
                    float backLit = pow(saturate(dot(viewDirWS, -mainLight.direction) * 0.5 + 0.5), 5.0);
                    float thin = saturate(1.0 - waveN.y * 0.85) + 0.15;
                    float3 sssCol = _SSSColor.rgb;
                    if (_Fantasy > 0.0) sssCol = lerp(sssCol, PastelHue(dreamField * 1.2 + IN.flowXZ.x * 0.01 + _OceanTime * 0.02) * 0.65, _Fantasy * 0.55);
                    float3 sss = sssCol * mainLight.color * (backLit * 1.2 + 0.1) * crestHeight * crestHeight * thin;
                    color += sss * _SSSStrength * (1.0 - fresnel * 0.6);
                }

                // ---- lantern / window lights reflected on the water ----
                #if defined(_ADDITIONAL_LIGHTS) && !defined(STARLIT_QUALITY_LOW)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = posWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, posWS);
                        float3 h2 = normalize(light.direction + viewDirWS);
                        float spec = pow(saturate(dot(N, h2)), 180.0);
                        color += light.color * light.distanceAttenuation * spec * _LanternReflection;
                    LIGHT_LOOP_END
                }
                #endif

                // ---- foam ----
                float edge = saturate(1.0 - waterDepth / _FoamDistance);                // 1 where water meets land
                // No foam or glow where the water touches things: any contact foam, however soft, drew a
                // bright outline around every rock, buoy, log and post.
                float shoreFoam = 0.0;
                float crest = saturate((IN.waveHeight - _CrestFoamThreshold * _WaveScale) / (0.3 * _WaveScale + 0.01));
                crest *= crest;                                                          // thin, sharp crest lines
                float foamNoise = 0.5;
                if (crest > 0.0 || _Fantasy > 0.0)   // (only crest foam and the fantasy tint read it)
                    foamNoise = SN_Fbm2(IN.flowXZ * _FoamScale + float2(_OceanTime * 0.1, 0), 3);
                float crestFoam = crest * smoothstep(0.45, 0.85, foamNoise + crest * 0.3) * _CrestFoamAmount;
                // Crest foam as soft flowing lines (noise contours) instead of speckle
                float foamContour = 1.0 - abs(frac(foamNoise * 3.0 + _OceanTime * 0.04) * 2.0 - 1.0);
                float crestLines = saturate(crest * 2.5) * smoothstep(0.8, 0.92, foamContour) * _FoamLines;
                crestFoam = lerp(crestFoam, max(crestFoam * 0.4, crestLines), _StylizeAmount);
                // Whitecaps: where the waves fold over (the Jacobian drops) the crest
                // breaks into broken, bubbly foam, and the foam left behind streaks
                // out downwind and slowly thins. Plankton in the churned water glows.
                float whitecap = 0;
                if (_WhitecapAmount > 0.0)   // (with no whitecaps none of this shows)
                {
                    float fold = saturate((_WhitecapStart - jacobian) / 0.35);
                    float capNoise = SN_Fbm2(IN.flowXZ * 1.6 + float2(0, _OceanTime * 0.2), 2);
                    float capPatch = SN_Noise2(IN.flowXZ * 0.18 + 3.3);          // breaking comes in patches, not whole crests
                    whitecap = smoothstep(0.35, 0.85, fold * (0.25 + capNoise * 0.9) * (0.5 + capPatch)) * _WhitecapAmount;
                    {
                        float2 w = _OceanWind.xy;
                        if (dot(w, w) < 0.01) w = float2(0.29, -0.96);
                        float2 sd = float2(dot(IN.flowXZ, w), dot(IN.flowXZ, float2(-w.y, w.x)));
                        float streak = SN_Noise2(float2(sd.x * 0.22, sd.y * 2.4)) * SN_Noise2(float2(sd.x * 0.5, sd.y * 5.0) + 9.1);
                        float wake = saturate((_WhitecapStart + 0.3 - jacobian) / 0.6);
                        whitecap = max(whitecap, wake * smoothstep(0.25, 0.55, streak) * 0.35 * _WhitecapAmount * nearFade);
                    }
                    crest = max(crest, fold * 0.35 * saturate(_WhitecapAmount * 4.0));   // off with the whitecaps
                }
                float foam = saturate(shoreFoam + crestFoam + whitecap);
                float3 foamCol = _FoamColor.rgb;
                if (_Fantasy > 0.0) foamCol = lerp(foamCol, PastelHue(dreamField * 2.0 + foamNoise * 0.6 + 0.15) * 1.1 + 0.1, _Fantasy * 0.55);
                color = lerp(color, foamCol, foam * lerp(0.55, 0.42, _Fantasy));

                // ---- BIOLUMINESCENCE ----
                float sparkle = PlanktonSparkle(IN.flowXZ, _SparkleScale, _SparkleDensity) * nearFade;
                float plankton = 0.6 + 0.4 * SN_Fbm2(IN.flowXZ * 0.08 + _OceanTime * 0.03, 2);   // patchy blooms
                // large drifting "bloom" patches break up the regular wave pattern
                float bloomPatch = 0;
                if (crest > 0.0 || _SeaGlowBoost > 0.0)   // (only the crests' glow and the starburst read it)
                    bloomPatch = smoothstep(0.35, 0.75, SN_Fbm2(IN.flowXZ * 0.025 + 5.0, 3));
                float glow = _BioAmbient * plankton
                           + crest * _BioCrest * (0.25 + plankton) * (0.15 + bloomPatch * 1.6)   // glow gathers in drifting blooms, the open sea stays dark
                           + shoreFoam * _BioShore * plankton * 0.25
                           + whitecap * _WhitecapGlow * (0.35 + plankton);
                // (No glow pools from the boat, orbs or ripples: each one lit a round patch of sea under
                // it, a circle of underglow around everything. DisturbanceGlow is no longer drawn.)

                // Colourful plankton: big drifting blooms shift between cyan and
                // magenta, and each sparkle picks cyan, magenta or gold.
                float hueMix = smoothstep(0.64, 0.9, SN_Fbm2(IN.flowXZ * _BioHueScale + float2(31.0, 7.0) + _OceanTime * 0.01, 3));
                float3 bioCol = lerp(_BioColor.rgb, _BioColor2.rgb, hueMix);
                // Fantasy: the glow drifts through pastel hues along the crests.
                if (_Fantasy > 0.0)
                {
                    float3 crestHue = PastelHue(dreamField * 1.6 + IN.flowXZ.y * 0.004 + _OceanTime * 0.015) * 1.5;
                    bioCol = lerp(bioCol, crestHue, _Fantasy * 0.55);
                }
                float sparkleHash = SN_Hash12(floor(IN.flowXZ / _SparkleScale) + 3.7);
                float3 sparkleCol = sparkleHash < 0.55 ? bioCol : (sparkleHash < 0.82 ? _BioColor2.rgb : _SparkleColor3.rgb);
                if (_Fantasy > 0.0) sparkleCol = lerp(sparkleCol, PastelHue(sparkleHash * 3.7) * 2.6, _Fantasy * 0.65);
                float3 bioLight = (glow * bioCol + sparkle * _SparkleIntensity * sparkleCol) * _SeaNightGlow;

                // Fantasy: soft, wide bands of light roll slowly across the sea with the
                // wind, each a slightly different pastel, like an aurora seen in the water.
                if (_LightBands * _Fantasy > 0.0)
                {
                    float2 w = _OceanWind.xy;
                    if (dot(w, w) < 0.01) w = float2(0.29, -0.96);
                    float along = dot(IN.flowXZ, w);
                    float across = dot(IN.flowXZ, float2(-w.y, w.x));
                    float band = 0.5 + 0.5 * sin(along * 0.07 + across * 0.012 - _OceanTime * 0.32 + dreamField * 5.0);
                    band = band * band * band * band;
                    float3 bandCol = PastelHue(along * 0.003 + across * 0.002 + _OceanTime * 0.01) * 1.3;
                    bioLight += bandCol * band * _LightBands * _Fantasy * (0.4 + 0.6 * nearFade) * (0.5 + 0.5 * _SeaNightGlow);
                }
                // The boat's glowing wake, with a slow swirl in it
                #if !defined(STARLIT_QUALITY_LOW)   // the wake loops over 28 segments per pixel near the boat
                    float wake = WakeGlow(IN.flowXZ);
                    if (wake > 0.0) wake *= 0.6 + 0.8 * SN_Noise2(IN.flowXZ * 1.3 + _OceanTime * 0.35);
                    bioLight += wake * _TrailStrength * _TrailColor.rgb * _SeaNightGlow;
                #endif

                // Starburst power-up: the plankton glows brighter and golden light
                // shimmers across the whole sea (sparkles and wave crests the most).
                bioLight *= 1.0 + _SeaGlowBoost * 0.4;
                float boost = _SeaGlowBoost * (0.07 + 0.3 * bloomPatch + sparkle * 2.5 + crest * 0.7);
                bioLight += boost * _SeaGlowColor.rgb;

                // ---- channel edge ----
                // Past the play lane the sea is a little darker and the plankton
                // dimmer, so the lane reads as a glowing channel. The effect fades
                // out far to the sides and behind the boat (the bay stays as it was).
                if (_StarlitLaneHalfWidth > 0.0)
                {
                    float ax = abs(posWS.x);
                    float outside = smoothstep(_StarlitLaneHalfWidth + 3.0, _StarlitLaneHalfWidth + 14.0, ax)
                                  * (1.0 - smoothstep(_StarlitLaneHalfWidth + 90.0, _StarlitLaneHalfWidth + 200.0, ax))
                                  * smoothstep(-60.0, -30.0, posWS.z);
                    color *= 1.0 - 0.14 * outside;
                    bioLight *= 1.0 - 0.4 * outside;
                }

                color += bioLight;

                // ---- sea glitter ----
                // Glints sit on the water and ride the tide. Wave faces turned toward the
                // moon or sky catch more of them (and brighter); crests sparkle a little more.
                {
                    float catchLight = 0.35 + 0.65 * pow(NdotH, 24.0) + 0.4 * fresnel + 0.3 * crest;
                    float keep = _GlitterDensity;
                    float3 glitter = SeaGlitter(IN.flowXZ, 0.5, keep * 0.4, 0.0)
                                   + SeaGlitter(IN.flowXZ, 1.3, keep * 0.3, 41.7) * 1.3;
                    #if !defined(STARLIT_QUALITY_LOW)
                    glitter += SeaGlitter(IN.flowXZ + 0.37, 0.2, keep * 0.25, 13.3) * 0.7 * nearFade;
                    #endif
                    color += glitter * catchLight * _Glitter * (0.55 + 0.45 * _SeaNightGlow);
                }

                // Fantasy: soften the brightest spots (storm crests, piled-up glow) so
                // they bloom into colour instead of burning to flat white.
                if (_Fantasy > 0.0)
                {
                    float l = Luminance(color);
                    color *= 1.0 / (1.0 + max(l - 0.95, 0.0) * 0.6 * _Fantasy);
                }

                // ---- fog ----
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
