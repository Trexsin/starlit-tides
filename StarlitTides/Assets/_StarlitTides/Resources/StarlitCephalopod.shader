// STARLIT TIDES - Cephalopod skin (the octopuses of Kraken Hollow and the Kraken)
//
// Octopus skin is a living display: pigment cells (chromatophores) open and
// close, dark "passing clouds" roll along the arms, and in the deep the suckers
// themselves are lights. This shader paints all of that on meshes that the
// CPU bends every frame (TentacleRig, OctopusKit), so there is no vertex
// animation here.
//
// Vertex data
//   COLOR  R = sucker (1 at the rim of the cup, lower toward its centre)
//          G = oral side (the pale underside where the suckers sit)
//          B = pattern mask (veins of light and photophore speckles)
//          A = eye (the eye is shaded from uv0 as -1..1 across its face)
//   UV0    metres along the arm / around it (so pigment cells keep their size)
//   UV1    x = 0 at the base of an arm (or the back of the mantle) to 1 at the tip
//          y = a seed per arm
//
// FRAGMENT: wrapped, banded moonlight and nearby lights with a wet highlight
// (the same look as StarlitSeaCreature), breathing pigment cells, passing
// clouds, veins of light, sucker photophores that light in sequence, a
// telegraph wave (_Wave) that runs down an arm before it strikes, a Fresnel
// rim, and the eye (gold iris, horizontal bar pupil). _Mood blends every glow
// from anger (crimson-magenta) to calm (blue).
// No texture reads, so it compiles the same on Metal and DX (target 3.5).

Shader "StarlitTides/Cephalopod"
{
    Properties
    {
        [Header(Skin)]
        _SkinDark ("Skin (Deep)", Color) = (0.05, 0.015, 0.07, 1)
        _SkinPigment ("Pigment Cells", Color) = (0.42, 0.04, 0.12, 1)
        _OralColor ("Underside", Color) = (0.62, 0.42, 0.55, 1)
        _SuckerColor ("Sucker Cups", Color) = (0.85, 0.7, 0.78, 1)
        _Gloss ("Wet Highlight Sharpness", Range(8, 512)) = 140
        _SpecStrength ("Wet Highlight Strength", Range(0, 4)) = 1.6
        _Wrap ("Light Wrap", Range(0, 1)) = 0.45
        _Toon ("Toon Banding", Range(0, 1)) = 0.55
        _ToonSteps ("Toon Steps", Range(2, 6)) = 3
        _Iridescence ("Iridescent Sheen", Range(0, 2)) = 0.45
        _Bump ("Skin Relief (m)", Float) = 0.02
        _Scars ("Claw Scars", Range(0, 1)) = 0
        _ScarAt ("Scar Centre (m) and Wrap", Vector) = (6.4, 5.4, 34.56, 0)
        _ScarColor ("Scar Tissue", Color) = (0.62, 0.36, 0.34, 1)

        [Header(Chromatophores)]
        _CellSize ("Pigment Cell Size (m)", Float) = 0.35
        _CellAmount ("Pigment Amount", Range(0, 1)) = 0.6
        _CellBreath ("Pigment Breathing Speed", Float) = 1.3
        _CloudFreq ("Passing Clouds per Metre", Float) = 0.18
        _CloudSpeed ("Passing Cloud Speed", Float) = 0.45
        _CloudStrength ("Passing Cloud Darkness", Range(0, 1)) = 0.55

        [Header(Glow)]
        _Mood ("Mood (0 angry, 1 calm)", Range(0, 1)) = 0
        [HDR] _AngryGlow ("Angry Glow", Color) = (3.2, 0.35, 1.5, 1)
        [HDR] _CalmGlow ("Calm Glow", Color) = (0.35, 1.5, 4.2, 1)
        [HDR] _SuckerGlow ("Sucker Lights", Color) = (0.6, 2.2, 4.6, 1)
        [HDR] _SuckerAngry ("Sucker Lights (angry)", Color) = (0.6, 2.2, 4.6, 1)
        _SuckerLight ("Sucker Light Strength", Range(0, 4)) = 0.8
        _SuckerChase ("Sucker Light Chase Speed", Float) = 1.6
        _VeinStrength ("Veins of Light", Range(0, 4)) = 0.45
        _VeinScale ("Vein Cells (m)", Float) = 1.1
        _SpeckStrength ("Photophore Speckles", Range(0, 4)) = 1.2
        _Rings ("Blue Rings (ringlets)", Range(0, 4)) = 0
        [HDR] _RingColor ("Ring Colour", Color) = (0.4, 1.8, 5.5, 1)
        _RingFlash ("Ring Flash", Range(0, 1)) = 0
        _SeamLight ("Side Photophores", Range(0, 4)) = 1
        _SeamBeads ("Side Photophores per Metre", Float) = 1.4
        _RimPower ("Rim Power", Range(1, 8)) = 3.5
        _RimStrength ("Rim Strength", Range(0, 4)) = 0.7
        [HDR] _Subsurface ("Light Through the Skin", Color) = (0.5, 0.05, 0.22, 1)
        _GlowFade ("Glow (fades when stunned or leaving)", Range(0, 1)) = 1

        [Header(Telegraph)]
        _Wave ("Wave Position (-1 = off)", Float) = -1
        _WaveWidth ("Wave Width", Range(0.01, 0.5)) = 0.08
        [HDR] _WaveColor ("Wave Colour", Color) = (4.2, 0.9, 0.6, 1)

        [Header(Eye)]
        [HDR] _IrisColor ("Iris", Color) = (3.4, 2.0, 0.45, 1)
        [HDR] _IrisDeep ("Iris Rim", Color) = (1.2, 0.35, 0.08, 1)
        _Pupil ("Pupil Opening", Range(0.05, 1)) = 0.35
        _EyeLid ("Eyelid (0 open, 1 shut)", Range(0, 1)) = 0
        _EyeScowl ("Scowl (lid slants down to the front)", Range(0, 1)) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _SkinDark, _SkinPigment, _OralColor, _SuckerColor;
        float _Gloss, _SpecStrength, _Wrap, _Toon, _ToonSteps, _Iridescence, _Bump, _Scars;
        float4 _ScarColor, _SuckerAngry, _ScarAt;
        float _CellSize, _CellAmount, _CellBreath, _CloudFreq, _CloudSpeed, _CloudStrength;
        float _Mood;
        float4 _AngryGlow, _CalmGlow, _SuckerGlow;
        float _SuckerLight, _SuckerChase, _VeinStrength, _VeinScale, _SpeckStrength, _RimPower, _RimStrength, _GlowFade;
        float _Rings, _RingFlash, _SeamLight, _SeamBeads;
        float4 _RingColor, _Subsurface;
        float _Wave, _WaveWidth;
        float4 _WaveColor, _IrisColor, _IrisDeep;
        float _Pupil, _EyeLid, _EyeScowl;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "CephalopodForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/StarlitNoise.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                float4 mask : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = float4(IN.uv, IN.uv1);
                OUT.mask = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // Nearest and second-nearest feature distances of a jittered grid (pigment cells, veins).
            float2 Voronoi(float2 p, float t, out float3 nearestHash)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float d1 = 8.0, d2 = 8.0;
                nearestHash = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float3 h = SN_Hash32(cell + o);
                    float2 c = o + 0.5 + 0.38 * sin(t * (0.3 + h.z * 0.4) + h.xy * 6.2831853);
                    float d = length(c - f);
                    if (d < d1) { d2 = d1; d1 = d; nearestHash = h; } else if (d < d2) { d2 = d; }
                }
                return float2(d1, d2);
            }

            half4 Frag(Varyings IN, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (frontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float t = _Time.y;
                float2 m = IN.uv.xy;          // metres along / around
                float along = IN.uv.z;        // 0 base .. 1 tip
                float seed = IN.uv.w;
                float sucker = IN.mask.r, oral = IN.mask.g, pattern = IN.mask.b, eye = IN.mask.a;

                float3 glow = lerp(_AngryGlow.rgb, _CalmGlow.rgb, _Mood);
                float3 rimColor = glow;

                // ---- skin: breathing pigment cells and passing clouds ----
                float3 cellHash;
                float2 vc = Voronoi(m / _CellSize + seed * 31.0, t * 0.6, cellHash);
                float open = 0.28 + 0.2 * sin(t * _CellBreath * (0.6 + cellHash.y) + cellHash.x * 6.2831853);
                float pigment = (1.0 - smoothstep(open * 0.55, open, vc.x)) * _CellAmount * (0.55 + 0.45 * cellHash.z);
                float3 albedo = lerp(_SkinDark.rgb, _SkinPigment.rgb, pigment);

                float cloudPhase = frac(m.x * _CloudFreq - t * _CloudSpeed + seed);
                float cloud = smoothstep(0.0, 0.25, cloudPhase) * (1.0 - smoothstep(0.35, 0.6, cloudPhase));
                albedo *= 1.0 - cloud * _CloudStrength;

                albedo = lerp(albedo, _OralColor.rgb * (0.75 + 0.25 * pigment), oral * (1.0 - sucker * 0.999));
                albedo = lerp(albedo, _SuckerColor.rgb * lerp(0.45, 1.0, saturate((sucker - 0.35) / 0.65)), step(0.01, sucker));

                // Old claw scars across the mantle: three raised, pale slashes with a smoulder down the middle.
                float scar = 0, scarCore = 0;
                if (_Scars > 0 && along < -0.5 && eye < 0.5)
                {
                    float2 d = normalize(float2(1.0, 0.75));
                    float2 nrm2 = float2(-d.y, d.x);
                    float2 mm = float2(m.x, m.y > _ScarAt.z * 0.5 ? _ScarAt.z - m.y : m.y);   // both flanks
                    [unroll] for (int si = -1; si <= 1; si++)
                    {
                        float2 q = mm - (_ScarAt.xy + nrm2 * (si * 0.95) + d * (si * 0.6));
                        float lenAlong = dot(q, d), across = dot(q, nrm2);
                        float halfLen = 2.7 - abs(si) * 0.6;
                        float taper = saturate(1.0 - pow(abs(lenAlong) / halfLen, 2.0));
                        across += 0.12 * sin(lenAlong * 2.3 + si * 2.0);
                        float w = 0.16 * taper + 0.001;
                        scar = max(scar, (1.0 - smoothstep(w * 0.6, w, abs(across))) * step(0.001, taper));
                        scarCore = max(scarCore, exp(-pow(across / (w * 0.25), 2.0)) * taper);
                    }
                    scar *= _Scars; scarCore *= _Scars;
                    albedo = lerp(albedo, _ScarColor.rgb, scar);
                }

                // Relief: the pigment cells and warts stand proud of the skin, the scars are raised welts.
                // (Bump from screen-space derivatives, so no tangents are needed.)
                {
                    float hgt = (1.0 - smoothstep(0.0, open * 1.6, vc.x)) * _Bump + scar * _Bump * 1.6 - scarCore * _Bump * 0.8;
                    hgt *= (1.0 - eye) * (1.0 - step(0.01, sucker));
                    float3 dpx = ddx(IN.positionWS), dpy = ddy(IN.positionWS);
                    float3 r1 = cross(dpy, N), r2 = cross(N, dpx);
                    float det = dot(dpx, r1);
                    float3 grad = sign(det) * (ddx(hgt) * r1 + ddy(hgt) * r2);
                    N = normalize(abs(det) * N - grad);
                }

                // ---- lighting: moon + sky ambient + nearby lights, wet highlight ----
                Light moon = GetMainLight();
                float ndl = dot(N, moon.direction);
                float wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                float stepped = wrapped * _ToonSteps;
                float banded = (floor(stepped) + smoothstep(0.35, 0.65, frac(stepped))) / _ToonSteps;
                float3 diffuse = moon.color * lerp(wrapped, banded, _Toon) + SampleSH(N);
                float3 H = normalize(moon.direction + V);
                float gloss = lerp(_Gloss, _Gloss * 2.5, eye);
                float3 spec = moon.color * pow(saturate(dot(N, H)), gloss) * _SpecStrength * (1.0 + eye * 2.0);

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, IN.positionWS);
                        float3 lc = light.color * light.distanceAttenuation;
                        diffuse += lc * saturate((dot(N, light.direction) + _Wrap) / (1.0 + _Wrap));
                        float3 h2 = normalize(light.direction + V);
                        spec += lc * pow(saturate(dot(N, h2)), gloss) * _SpecStrength;
                    LIGHT_LOOP_END
                }
                #endif

                float3 color = albedo * diffuse + spec;

                // ---- living light ----
                float facing = 1.0 - saturate(dot(N, V));
                float breath = 0.7 + 0.3 * sin(t * 1.1 + seed * 9.0);

                // Veins of light: thin, wandering threads (a warped cell border), broken up so they never
                // close into a net, brightest in the passing clouds' wake.
                float2 vp = m / _VeinScale + seed * 13.0;
                vp += 0.45 * float2(sin(vp.y * 1.7 + t * 0.07), sin(vp.x * 1.3 - t * 0.05));
                float3 veinHash;
                float2 vv = Voronoi(vp, t * 0.15, veinHash);
                float vein = 1.0 - smoothstep(0.0, 0.04, vv.y - vv.x);
                vein *= smoothstep(0.35, 0.75, veinHash.x);
                vein *= 0.35 + 0.65 * smoothstep(0.2, 0.7, cloudPhase);
                // Photophore speckles in the pigment cells' centres, twinkling.
                float speck = (1.0 - smoothstep(0.0, 0.11, vc.x)) * step(0.68, cellHash.y);
                speck *= 0.35 + 0.65 * pow(0.5 + 0.5 * sin(t * (1.1 + cellHash.x * 2.5) + cellHash.z * 30.0), 2.0);
                float3 skinGlow = glow * (vein * _VeinStrength + speck * _SpeckStrength) * pattern * breath * (1.0 - oral * 0.8);
                // A string of photophores along each side of an arm, where the dark back meets the pale underside.
                float seam = saturate(4.0 * oral * (1.0 - oral)) * (1.0 - step(0.01, sucker));
                seam *= seam;
                float beads = pow(0.5 + 0.5 * cos(m.x * 6.2831853 * _SeamBeads + seed * 7.0), 8.0);
                skinGlow += glow * seam * (0.12 + beads * 1.6) * _SeamLight * breath;
                // Blue-ringed octopus: iridescent rings round the pigment cells, flashing when it is about to strike.
                if (_Rings > 0)
                {
                    float ring = exp(-pow((vc.x - open * 1.2 - 0.06) / (0.045 + 0.03 * _RingFlash), 2.0)) * step(0.3, cellHash.z);
                    skinGlow += _RingColor.rgb * ring * _Rings * (0.35 + 2.6 * _RingFlash) * pattern;
                }

                // Sucker photophores: the rim of each cup glows, a soft light chasing out along the arm.
                float chase = 0.35 + 0.65 * pow(saturate(0.5 + 0.5 * sin(m.x * 1.3 - t * _SuckerChase * 3.0 + seed * 5.0)), 3.0);
                float3 suckerGlow = lerp(_SuckerAngry.rgb, _SuckerGlow.rgb, _Mood) * _SuckerLight * smoothstep(0.7, 1.0, sucker) * chase;

                // Telegraph: a bright band rolls down the arm toward the tip before it strikes.
                float wave = 0;
                if (_Wave > -0.5)
                {
                    float dw = (along - _Wave) / _WaveWidth;
                    wave = exp(-dw * dw) * (eye < 0.5 ? 1.0 : 0.0);
                }
                float3 waveGlow = _WaveColor.rgb * wave * (1.0 + sucker * 2.0 + seam * 2.0);

                // Light through the skin from behind (octopus skin is thin and wet), a thin-film sheen, the rim.
                float back = pow(saturate(dot(V, -moon.direction) * 0.5 + 0.5), 4.0) * pow(facing, 1.5);
                color += _Subsurface.rgb * back * (1.0 - eye);
                float3 irid = 0.5 + 0.5 * cos(6.2831853 * (facing * 1.3 + m.x * 0.05 + float3(0.0, 0.33, 0.67)));
                color += irid * irid * pow(facing, 1.6) * _Iridescence * (0.35 + 0.65 * saturate(ndl + 0.6)) * (1.0 - eye);
                float3 rim = rimColor * pow(facing, _RimPower) * _RimStrength * (0.7 + 0.3 * breath);

                skinGlow += glow * scarCore * 0.9 * breath;
                color += (skinGlow + suckerGlow + rim) * _GlowFade + waveGlow;

                // ---- the eye: a wet dome; a gold iris flecked with amber, a dark limbal ring, a slot pupil ----
                if (eye > 0.5)
                {
                    float2 e = IN.uv.xy;                       // -1..1 across the eye's face
                    float r = length(e);
                    float3 eh;
                    float2 fl = Voronoi(e * 7.0, 0.0, eh);
                    float fleck = 0.75 + 0.25 * eh.x + 0.25 * (1.0 - smoothstep(0.0, 0.25, fl.x)) * eh.y;
                    float radial = 0.85 + 0.15 * sin(atan2(e.y, e.x) * 23.0 + eh.z * 3.0);
                    float iris = 1.0 - smoothstep(0.8, 0.88, r);
                    float3 irisCol = lerp(_IrisColor.rgb, _IrisDeep.rgb, smoothstep(0.2, 0.82, r)) * fleck * radial;
                    // Octopus pupils are horizontal slots with rounded ends, a little pinched in the middle.
                    float2 pq = abs(e) / float2(0.52, (0.045 + 0.42 * _Pupil) * (0.82 + 0.18 * abs(e.x) / 0.52));
                    float slot = pow(max(pow(max(pq.x, 1e-5), 2.6) + pow(max(pq.y, 1e-5), 2.6), 1e-5), 1.0 / 2.6);
                    float pupil = 1.0 - smoothstep(0.9, 1.0, slot);
                    float rimD = (slot - 1.0) / 0.08;
                    float pupilRim = exp(-rimD * rimD);
                    float limD = (r - 0.84) / 0.06;
                    float limbus = exp(-limD * limD);
                    float3 eyeCol = float3(0.015, 0.006, 0.02);
                    eyeCol = lerp(eyeCol, irisCol * _GlowFade, iris * (1.0 - pupil));
                    eyeCol *= 1.0 - limbus * 0.75;
                    eyeCol += _IrisColor.rgb * pupilRim * 0.5 * _GlowFade * (1.0 - pupil);
                    // the wet dome: a sharp moon glint and a soft sky reflection on top
                    float glint = 1.0 - smoothstep(0.05, 0.09, length(e - float2(-0.32, 0.36)));
                    eyeCol += glint * 2.2 + spec + SampleSH(N) * 0.15 * pow(facing, 2.0);
                    // the lid closes top-down
                    // the lid closes top-down; a scowl slants it down toward the front of the head
                    float lidLine = 1.0 - 2.05 * _EyeLid + _EyeScowl * (1.0 - 0.75 * _Mood) * (e.x - 0.55);
                    float lid = smoothstep(lidLine, lidLine + 0.05, e.y);
                    float3 lidCol = albedo * diffuse * 0.8;
                    color = lerp(eyeCol, lidCol, lid);
                    color += glow * exp(-pow((e.y - lidLine - 0.02) / 0.035, 2.0)) * 0.5 * _GlowFade * step(r, 0.95);
                }

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V DepthVert(A IN) { V OUT; OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return OUT; }
            half DepthFrag(V IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V DNVert(A IN)
            {
                V OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 DNFrag(V IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
