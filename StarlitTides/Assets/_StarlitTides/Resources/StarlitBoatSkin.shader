// =============================================================================
//  StarlitTides/BoatSkin  -  the paper of the player's boat, in every skin
// -----------------------------------------------------------------------------
//  The boat is folded paper. This shader paints that paper in the same banded
//  "Moonlit Storybook" light as StarlitTides/Stylized (soft three-tone ramp,
//  indigo shadows, moonlit rim, ink outline), and adds what a skin needs:
//
//   WASHI       long fibres and flecks in the paper, a colour gradient from the
//               waterline up (_PaperLow -> _PaperColor between _GradY.x and .y)
//   PATTERN     printed on the paper in object space (hull units), so it runs
//               on across every fold and quad:
//                 1 starprint   gold-leaf stars and two inked waves at the waterline
//                 3 sakura      five-petal blossoms with notched petals and loose petals
//                 4 seigaiha    overlapping wave arcs (only below _BandBelow)
//                 5 feathers    overlapping feather scales pointing aft, gold rims,
//                               embers flickering on the rims, ember veins flowing
//                 6 frost       ice crackle and six-armed snow crystals in silver
//                 7 nebula      deep space through the paper: drifting clouds of
//                               colour, twinkling stars, gold stars
//   SIGIL       a crescent moon (second ink) in a ring of gold dots (_SigilAt = centre z, y, radius)
//   FOIL        gold / silver leaf: dark body, a sharp coloured highlight from the
//               moon and the boat's own lantern light, brighter at grazing angles
//   GLOW        lantern light through the paper (_EmissionColor, driven by the
//               light meter), solid glow for lanterns and eyes (_GlowSolid),
//               glowing edges from vertex colour red (_EdgeGlow, fire flicker),
//               twinkling glints (_Sparkle) and a pearl sheen (_Iridescence)
//
//  No texture reads, every pattern picked by a uniform branch (the materials
//  are made in code, so shader_feature variants would be stripped from builds).
//  Lives in Resources: BoatModel creates its materials with Resources.Load.
// =============================================================================
Shader "StarlitTides/BoatSkin"
{
    Properties
    {
        [Header(Paper)]
        _PaperColor ("Paper (top)", Color) = (0.96, 0.92, 0.84, 1)
        _PaperLow ("Paper (waterline)", Color) = (0.9, 0.85, 0.76, 1)
        _GradY ("Gradient Y (low, high)", Vector) = (0.05, 0.7, 0, 0)
        _Fibre ("Washi Fibres", Range(0, 1)) = 1
        _Translucency ("Lantern Light Through Paper", Range(0, 2)) = 1

        [Header(Print)]
        _Pattern ("Pattern (0 none, 1 stars, 3 sakura, 4 seigaiha, 5 feathers, 6 frost, 7 nebula)", Float) = 0
        _PatternScale ("Pattern Scale", Float) = 1
        _BandBelow ("Pattern Only Below (y)", Float) = 99
        _InkColor ("Ink", Color) = (0.14, 0.18, 0.4, 1)
        _Ink2Color ("Second Ink", Color) = (0.8, 0.3, 0.4, 1)
        _Sigil ("Moon Sigil", Range(0, 1)) = 0
        _SigilAt ("Sigil Centre z, y, Radius", Vector) = (0, 0.72, 0.16, 0)

        [Header(Foil)]
        _Foil ("Whole Surface Foil", Range(0, 1)) = 0
        _FoilColor ("Foil Colour", Color) = (1, 0.78, 0.4, 1)

        [Header(Glow)]
        [HDR] _GlowColor ("Glow", Color) = (0, 0, 0, 1)
        _GlowSolid ("Solid Glow (lanterns, eyes)", Range(0, 1)) = 0
        _InkGlow ("Pattern Glow", Range(0, 4)) = 0
        _Sparkle ("Sparkle", Range(0, 4)) = 0
        [HDR] _SparkleColor ("Sparkle Colour", Color) = (2, 1.8, 1.4, 1)
        _Iridescence ("Pearl Sheen", Range(0, 2)) = 0
        _Nebula ("Nebula Glow", Range(0, 2)) = 0
        [HDR] _NebulaA ("Nebula A", Color) = (0.9, 0.25, 0.75, 1)
        [HDR] _NebulaB ("Nebula B", Color) = (0.15, 0.75, 0.95, 1)
        [HDR] _NebulaC ("Nebula C (bright cores)", Color) = (0.55, 0.35, 1.2, 1)
        _EdgeGlow ("Edge Glow (vertex red)", Range(0, 4)) = 0
        [HDR] _EdgeColor ("Edge Glow Colour", Color) = (2.5, 1.0, 0.3, 1)
        _Flicker ("Edge Flicker (fire)", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission (light meter)", Color) = (0, 0, 0, 1)

        [Header(Light)]
        _ShadowTint ("Shadow Tint", Color) = (0.15, 0.12, 0.32, 1)
        _AmbientStrength ("Ambient Strength", Range(0, 3)) = 1.6
        _RimColor ("Rim Colour", Color) = (0.85, 0.92, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 3)) = 1

        [Header(Outline)]
        _OutlineColor ("Outline Colour", Color) = (0.035, 0.03, 0.09, 1)
        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 6)) = 1.6
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _PaperColor, _PaperLow, _GradY;
        float  _Fibre, _Translucency;
        float  _Pattern, _PatternScale, _BandBelow;
        float4 _InkColor, _Ink2Color;
        float  _Sigil;
        float4 _SigilAt;
        float  _Foil;
        float4 _FoilColor;
        float4 _GlowColor;
        float  _GlowSolid, _InkGlow, _Sparkle;
        float4 _SparkleColor;
        float  _Iridescence, _Nebula;
        float4 _NebulaA, _NebulaB, _NebulaC;
        float  _EdgeGlow;
        float4 _EdgeColor;
        float  _Flicker;
        float4 _EmissionColor;
        float4 _ShadowTint;
        float  _AmbientStrength;
        float4 _RimColor;
        float  _RimStrength;
        float4 _OutlineColor;
        float  _OutlineWidth;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "BoatSkinForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile _ STARLIT_QUALITY_LOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/StarlitNoise.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS   : TEXCOORD3;
                float  accent     : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS = IN.normalOS;
                OUT.accent = IN.color.r;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // 1 inside the edge, 0 outside, soft over w (about a pixel, in d's units). The pixel size
            // is worked out once per pixel (fwidth outside any branch), so it is safe in loops on DX.
            float AA(float d, float edge, float w)
            {
                w = max(w, 1e-5);
                return 1.0 - smoothstep(edge - w, edge + w, d);
            }

            float2 Rot2(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // A four-point star (astroid) of radius r around q.
            float Star4(float2 q, float r, float w)
            {
                float2 a = abs(q) / max(r, 1e-4);
                return AA(sqrt(a.x) + sqrt(a.y), 1.0, w * 2.0 / max(r, 1e-4));
            }

            // Overlapping scales (seigaiha arcs, feathers): circles of radius 1, rows 0.5 apart,
            // every other row shifted by 1; lower rows lie on top. Returns (distance from the
            // shown scale's centre, scale id); 'local' is the offset from that centre.
            float3 Scales(float2 q, out float2 local)
            {
                float jTop = ceil((q.y + 1.0) / 0.5);
                float best = 2.0;
                float2 id = 0;
                local = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float j = jTop - k;
                    float off = fmod(abs(j), 2.0) > 0.5 ? 1.0 : 0.0;
                    float cx = 2.0 * round((q.x - off) * 0.5) + off;
                    float2 v = q - float2(cx, j * 0.5);
                    float d = length(v);
                    if (d < 1.0) { best = d; id = float2(cx, j); local = v; }
                }
                return float3(best, id);
            }

            float2 Voronoi2(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                float d1 = 8.0, d2 = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 c = o + 0.5 + 0.4 * (SN_Hash32(cell + o).xy - 0.5) * 2.0;
                    float d = length(c - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) { d2 = d; }
                }
                return float2(d1, d2);
            }

            // A six-armed snow crystal of radius R around c.
            float Snowflake(float2 c, float R, float w)
            {
                float r = length(c);
                float a = atan2(c.y, c.x);
                const float sec = 1.0471976;
                float a2 = abs((frac(a / sec + 0.5) - 0.5) * sec);
                float2 s = float2(cos(a2), sin(a2)) * r;
                float d0 = s.x < R ? s.y : length(s - float2(R, 0));
                const float2 dir = float2(0.5, 0.8660254);
                float2 v1 = s - float2(R * 0.55, 0);
                float d1 = length(v1 - dir * clamp(dot(v1, dir), 0.0, R * 0.32));
                float2 v2 = s - float2(R * 0.3, 0);
                float d2 = length(v2 - dir * clamp(dot(v2, dir), 0.0, R * 0.2));
                return AA(min(d0, min(d1, d2)), R * 0.075, w);
            }

            half4 Frag(Varyings IN, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (frontFace ? 1.0 : -1.0);
                float3 posWS = IN.positionWS;
                float3 V = normalize(GetWorldSpaceViewDir(posWS));
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float t = _Time.y;

                float3 po = IN.positionOS;
                float3 no = normalize(IN.normalOS);
                bool flat = abs(no.y) > 0.75;
                float2 p = flat ? po.zx : po.zy;                  // the print's plane
                float2 ps = p / max(_PatternScale, 0.01);
                int pattern = (int)round(_Pattern);
                float fw = max(length(fwidth(p)), 1e-5);            // one pixel, in hull units
                float fs = fw / max(_PatternScale, 0.01);           // one pixel, in pattern units

                // ---- paper: gradient from the waterline up, washi fibres and flecks ----
                float g = saturate((po.y - _GradY.x) / max(_GradY.y - _GradY.x, 1e-3));
                float3 albedo = lerp(_PaperLow.rgb, _PaperColor.rgb, g);
                #if !defined(STARLIT_QUALITY_LOW)
                {
                    float2 fp = p * 1.0 + po.x * 3.1;
                    float fib = SN_Noise2(fp * float2(11.0, 70.0)) * 0.55 + SN_Noise2(Rot2(fp, 0.9) * float2(80.0, 9.0) + 7.0) * 0.45;
                    float fleck = step(0.988, SN_Hash12(floor(fp * 150.0)));
                    albedo *= 1.0 + (fib - 0.5) * 0.18 * _Fibre;
                    albedo *= 1.0 - fleck * 0.16 * _Fibre;
                }
                #endif

                float foil = 0.0;
                float3 glow = 0;
                float sparkleMask = 0.0;

                // ---- the print ----
                if (pattern == 1)
                {
                    // Gold-leaf stars and inked dots, two inked waves along the waterline.
                    float2 q = ps / 0.13;
                    float2 cell = floor(q);
                    float3 h = SN_Hash32(cell + 17.0);
                    float2 c = frac(q) - 0.5 - (h.xy - 0.5) * 0.5;
                    float wq = fs / 0.13;
                    float star = h.z < 0.3 ? Star4(Rot2(c, h.x * 1.57), 0.2 + 0.16 * h.y, wq) : 0.0;
                    float dotInk = (h.z >= 0.3 && h.z < 0.52) ? AA(length(c), 0.06, wq) : 0.0;
                    foil = max(foil, star);
                    sparkleMask = max(sparkleMask, star);
                    float side = flat ? 0.0 : 1.0;
                    float w1 = abs(po.y - (0.19 + 0.018 * sin(po.z * 15.0)));
                    float w2 = abs(po.y - (0.235 + 0.014 * sin(po.z * 15.0 + 1.7)));
                    float waves = side * max(AA(w1, 0.008, fw), AA(w2, 0.0045, fw) * 0.85);
                    albedo = lerp(albedo, _InkColor.rgb, max(dotInk * 0.55, waves));
                }
                else if (pattern == 3)
                {
                    // Sakura: two layers of blossoms with notched petals and pale centres, loose petals.
                    [unroll] for (int layer = 0; layer < 2; layer++)
                    {
                        float2 q = Rot2(ps, 0.35 + layer * 0.9) / (layer == 0 ? 0.17 : 0.11) + layer * float2(0.37, 0.71);
                        float2 cell = floor(q);
                        float3 h = SN_Hash32(cell + layer * 41.0);
                        float2 c = frac(q) - 0.5 - (h.yz - 0.5) * 0.3;
                        float fade = layer == 0 ? 1.0 : 0.8;
                        float wq = fs / (layer == 0 ? 0.17 : 0.11);
                        if (h.x < 0.5)
                        {
                            float R = 0.22 + 0.12 * h.y;
                            float2 cr = Rot2(c, h.z * 6.2831853);
                            float r = length(cr);
                            float a = atan2(cr.y, cr.x);
                            float lobe = abs(cos(a * 2.5));
                            float rr = R * (0.5 + 0.5 * pow(lobe, 0.7)) - R * 0.16 * pow(lobe, 40.0);
                            float petal = AA(r, rr, wq) * fade;
                            float3 pc = lerp(_Ink2Color.rgb, _InkColor.rgb, smoothstep(0.1 * R, 0.8 * R, r));
                            albedo = lerp(albedo, pc, petal);
                            // Stamens: a gold dot on each petal near the heart.
                            const float seg = 1.2566371;
                            float a2 = (frac(a / seg + 0.5) - 0.5) * seg;
                            float stamen = AA(length(float2(cos(a2), sin(a2)) * r - float2(0.3 * R, 0)), 0.05 * R, wq) * fade;
                            float heart = AA(r, 0.12 * R, wq) * fade;
                            albedo = lerp(albedo, _Ink2Color.rgb * 0.8, heart);
                            foil = max(foil, stamen);
                        }
                        else if (h.x < 0.68)
                        {
                            float2 e = Rot2(c, h.y * 6.2831853) / float2(0.14, 0.08);
                            float petal = AA(length(e), 1.0, wq / 0.08) * (1.0 - AA(length(e - float2(1.05, 0)), 0.32, wq / 0.08)) * fade;
                            albedo = lerp(albedo, lerp(_InkColor.rgb, _Ink2Color.rgb, 0.35), petal);
                        }
                    }
                }
                else if (pattern == 4)
                {
                    // Seigaiha: pale arcs on the dye, only below _BandBelow (a band on a sail, all of a hull).
                    float2 local;
                    float3 sc = Scales(ps / 0.11, local);
                    float v = frac(sc.x * 3.0);
                    float wq = fs / 0.11;
                    float lines = AA(min(v, 1.0 - v), 0.12, wq * 3.0);
                    float rim = AA(abs(sc.x - 0.965), 0.035, wq);
                    float band = 1.0 - smoothstep(_BandBelow - 0.006, _BandBelow + 0.006, po.y);
                    float3 sea = lerp(_Ink2Color.rgb, _InkColor.rgb, max(lines, rim)) * (0.92 + 0.08 * sc.x);
                    albedo = lerp(albedo, sea * (albedo / max(lerp(_PaperLow.rgb, _PaperColor.rgb, g), 0.05)), band);
                    sparkleMask = max(sparkleMask, lines * band * 0.4);
                    float edgeLine = AA(abs(po.y - _BandBelow), 0.007, fw) * step(_BandBelow, 50.0);
                    foil = max(foil, edgeLine);
                }
                else if (pattern == 5)
                {
                    // Feathers: scales pointing aft, darker at the quill, a gold rim, embers on the rims.
                    float2 q = float2(ps.y, -ps.x) / 0.1;
                    float2 local;
                    float3 sc = Scales(q, local);
                    float3 h = SN_Hash32(sc.yz + 3.0);
                    float d = sc.x;
                    albedo *= lerp(0.62, 1.12, smoothstep(0.0, 0.9, d)) * (0.9 + 0.2 * h.x);
                    float wq = fs / 0.1;
                    float quill = AA(abs(local.x), 0.035, wq) * step(0.0, local.y) * (1.0 - smoothstep(0.55, 0.85, d));
                    float barbs = AA(abs(frac(local.y * 7.0 - abs(local.x) * 4.0) - 0.5), 0.12, wq * 7.0) * 0.25 * step(0.08, abs(local.x));
                    albedo = lerp(albedo, _InkColor.rgb, max(quill, barbs * (1.0 - d)));
                    float rimF = AA(abs(d - 0.93), 0.045, wq);
                    foil = max(foil, rimF);
                    float flick = 0.25 + 0.75 * pow(saturate(sin(t * (1.6 + 2.4 * h.y) + h.z * 6.2831853) * 0.5 + 0.5), 3.0);
                    glow += _GlowColor.rgb * rimF * flick * step(0.45, h.x) * _InkGlow;
                    float n = SN_Noise2(p * 5.5 + float2(-t * 0.9, -t * 0.35));
                    float vein = AA(abs(n - 0.5), 0.03, fw * 2.0);
                    glow += _GlowColor.rgb * vein * 0.55 * _InkGlow * (1.0 - 0.5 * d);
                    sparkleMask = max(sparkleMask, rimF * 0.5);
                }
                else if (pattern == 6)
                {
                    // Frost: ice crackle and six-armed crystals in silver.
                    float2 vr = Voronoi2(ps / 0.09);
                    float crack = AA(vr.y - vr.x, 0.07, fs / 0.09);
                    albedo = lerp(albedo, _InkColor.rgb, crack * 0.55);
                    float2 q = ps / 0.26;
                    float2 cell = floor(q);
                    float3 h = SN_Hash32(cell + 5.0);
                    float flake = 0.0;
                    if (h.x < 0.5)
                    {
                        float2 c = Rot2(frac(q) - 0.5 - (h.yz - 0.5) * 0.3, h.z * 1.047);
                        flake = Snowflake(c, 0.24 + 0.12 * h.y, fs / 0.26);
                    }
                    float2 q2 = ps / 0.11 + 3.3;
                    float3 h2 = SN_Hash32(floor(q2));
                    float small = h2.x < 0.25 ? Snowflake(Rot2(frac(q2) - 0.5, h2.y * 1.047), 0.22, fs / 0.11) * 0.8 : 0.0;
                    albedo = lerp(albedo, _Ink2Color.rgb, max(flake, small));
                    foil = max(foil, flake * 0.6);
                    sparkleMask = max(sparkleMask, max(flake, crack * 0.4));
                }
                else if (pattern == 7)
                {
                    // Nebula: deep space through the paper, drifting.
                    float3 np = po * 1.7 + float3(0.0, t * 0.025, t * 0.05);
                    #if defined(STARLIT_QUALITY_LOW)
                        float n1 = SN_Fbm3(np, 3);
                        float n2 = SN_Noise3(np * 0.8 + 11.0);
                    #else
                        float n1 = SN_Fbm3(np + (SN_Fbm3(np * 1.3 + 5.0, 3) - 0.5) * 1.4, 4);
                        float n2 = SN_Fbm3(np * 0.8 + 11.0 - t * 0.02, 3);
                    #endif
                    float clouds = smoothstep(0.36, 0.8, n1);
                    float3 neb = lerp(_NebulaA.rgb, _NebulaB.rgb, smoothstep(0.3, 0.7, n2));
                    neb = lerp(neb, _NebulaC.rgb, smoothstep(0.6, 0.85, n1));
                    albedo = lerp(albedo, albedo + neb * 0.06, clouds);
                    glow += neb * clouds * clouds * _Nebula;
                    // Star dust, twinkling.
                    float2 q = ps / 0.035;
                    float3 h = SN_Hash32(floor(q) + 9.0);
                    float star = AA(length(frac(q) - 0.5 - (h.xy - 0.5) * 0.6), 0.05 + 0.08 * h.z, fs / 0.035) * step(0.8, h.z);
                    float tw = 0.35 + 0.65 * pow(saturate(sin(t * (1.0 + 3.0 * h.x) + h.y * 20.0) * 0.5 + 0.5), 3.0);
                    glow += star * tw * float3(1.0, 0.95, 1.15) * 1.4 * _Nebula;
                    // Bright gold stars.
                    float2 q3 = ps / 0.2;
                    float3 h3 = SN_Hash32(floor(q3) + 23.0);
                    float big = h3.z > 0.72 ? Star4(Rot2(frac(q3) - 0.5 - (h3.xy - 0.5) * 0.5, h3.x), 0.13 + 0.08 * h3.y, fs / 0.2) : 0.0;
                    foil = max(foil, big);
                    glow += _FoilColor.rgb * big * 0.6 * _Nebula;
                    sparkleMask = max(sparkleMask, big);
                }

                // ---- the moon sigil ----
                if (_Sigil > 0.5 && !flat)
                {
                    float2 sp = p - _SigilAt.xy;
                    float r = _SigilAt.z;
                    float len = length(sp);
                    float moon = AA(len, r, fw) * (1.0 - AA(length(sp - float2(-0.4, 0.22) * r), r * 0.82, fw));
                    float ring = AA(abs(len - r * 1.34), r * 0.03, fw);
                    const float seg = 0.7853982;
                    float a = atan2(sp.y, sp.x);
                    float a2 = (frac(a / seg + 0.5) - 0.5) * seg;
                    float dots = AA(length(float2(cos(a2), sin(a2)) * len - float2(r * 1.62, 0)), r * 0.07, fw);
                    float star = Star4(sp - float2(-0.34, 0.3) * r, r * 0.34, fw);
                    albedo = lerp(albedo, _Ink2Color.rgb, moon);
                    foil = max(foil, max(ring, max(dots, star)));
                    sparkleMask = max(sparkleMask, star);
                }

                // ---- light: banded moonlight, coloured shadow, extra lights ----
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light moon = GetMainLight(shadowCoord);
                float shadow = moon.shadowAttenuation;
                float wrapped = saturate((dot(N, moon.direction) + 0.45) / 1.45) * shadow;
                float band = smoothstep(0.08, 0.2, wrapped) * 0.6 + smoothstep(0.48, 0.62, wrapped) * 0.4;
                float3 ambient = SampleSH(N) * _AmbientStrength;
                float3 lightTone = lerp(_ShadowTint.rgb, moon.color, band);
                float3 diffuse = ambient + lightTone;
                float3 H = normalize(moon.direction + V);
                float nh = saturate(dot(N, H));
                float3 metalSpec = moon.color * (pow(nh, 28.0) * 1.4 + smoothstep(0.985, 0.992, nh) * 2.0) * shadow;
                float3 paperSpec = moon.color * smoothstep(0.975, 0.985, nh) * 0.08;

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = posWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
                        float3 lc = light.color * light.distanceAttenuation * light.shadowAttenuation;
                        float w2 = saturate((dot(N, light.direction) + 0.45) / 1.45);
                        diffuse += lc * (smoothstep(0.08, 0.2, w2) * 0.6 + smoothstep(0.48, 0.62, w2) * 0.4);
                        float nh2 = saturate(dot(N, normalize(light.direction + V)));
                        metalSpec += lc * (pow(nh2, 28.0) * 1.2 + smoothstep(0.985, 0.992, nh2) * 1.5);
                    LIGHT_LOOP_END
                }
                #endif

                float fresnel = 1.0 - saturate(dot(N, V));
                float3 color = albedo * diffuse + paperSpec;

                // Gold / silver leaf.
                float foilAll = saturate(max(foil, _Foil));
                float3 foilCol = _FoilColor.rgb;
                float3 metal = foilCol * (diffuse * 0.45 + 0.1 + fresnel * fresnel * 0.5 * (ambient + 0.15)) + foilCol * metalSpec;
                color = lerp(color, metal, foilAll);

                // Moonlit rim.
                float rim = smoothstep(0.58, 0.74, fresnel);
                float towardMoon = saturate(dot(-V, moon.direction));
                float moonSide = saturate(dot(N, moon.direction) * 0.6 + 0.6);
                rim *= (0.35 + 0.65 * towardMoon) * moonSide * lerp(0.35, 1.0, shadow);
                color += rim * _RimStrength * _RimColor.rgb * moon.color * 0.8;

                // Pearl sheen: a thin-film rainbow at grazing angles.
                float3 irid = 0.5 + 0.5 * cos(6.2831853 * (fresnel * 1.2 + po.y * 0.8 + po.z * 0.3 + float3(0.0, 0.33, 0.67)));
                color += irid * irid * pow(fresnel, 1.5) * _Iridescence * 0.35 * (diffuse * 0.5 + 0.2);

                // Lantern light through the paper, tinted by the paper it shines through.
                float3 tintN = albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 0.05);
                color += _EmissionColor.rgb * _Translucency * lerp(float3(1, 1, 1), tintN, 0.55);

                // Glow: solid (lanterns, eyes), from the print, from glowing edges.
                float breathe = 0.88 + 0.12 * sin(t * 2.1 + po.y * 3.0);
                color += _GlowColor.rgb * _GlowSolid * breathe * (0.85 + 0.15 * albedo.g);
                float fire = 0.55 + 0.45 * SN_Noise2(po.zy * 9.0 + float2(0.0, -t * 3.2));
                color += _EdgeColor.rgb * saturate(IN.accent) * _EdgeGlow * lerp(1.0, fire, _Flicker) * (0.85 + 0.15 * sin(t * 1.3));
                color += glow;

                // Glints that catch the light and twinkle.
                #if !defined(STARLIT_QUALITY_LOW)
                if (_Sparkle > 0.0)
                {
                    float3 sq = po * 22.0;
                    float3 h = SN_Hash33(floor(sq));
                    float3 fp = frac(sq) - 0.5 - (h - 0.5) * 0.5;
                    float glint = (1.0 - smoothstep(0.0, 0.22, length(fp))) * step(0.86, h.x);
                    float tw = pow(saturate(sin(t * (1.1 + 2.6 * h.y) + h.z * 30.0)), 10.0);
                    float catchLight = 0.4 + 0.6 * pow(nh, 4.0);
                    color += _SparkleColor.rgb * glint * tw * catchLight * _Sparkle * (0.35 + 0.65 * sparkleMask + 0.4 * foilAll);
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // Ink outline (inverted hull), as on every Stylized prop. Off per material with
        // material.SetShaderPassEnabled("SRPDefaultUnlit", false).
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile _ STARLIT_QUALITY_LOW

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 smoothN : TEXCOORD3; };
            struct V { float4 positionCS : SV_POSITION; float fogFactor : TEXCOORD0; };

            V OutlineVert(A IN)
            {
                V OUT;
                float3 n = dot(IN.smoothN, IN.smoothN) > 0.01 ? IN.smoothN : IN.normalOS;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(n);
                float4 cs = TransformWorldToHClip(posWS);
                float2 dirCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                dirCS /= max(length(dirCS), 1e-5);
                float fade = 1.0 - smoothstep(35.0, 110.0, cs.w);
                float px = _OutlineWidth * fade * (_ScreenParams.y / 1080.0);
                #if defined(STARLIT_QUALITY_LOW)
                    px = 0.0;
                #endif
                cs.xy += dirCS * px * 2.0 / _ScreenParams.xy * cs.w;
                // A hair further away: two-sided paper has a back face on top of every front face,
                // and its outline must never win the depth test against the paper itself.
                #if UNITY_REVERSED_Z
                    cs.z -= 2e-4 * cs.w;
                #else
                    cs.z += 2e-4 * cs.w;
                #endif
                OUT.positionCS = cs;
                OUT.fogFactor = ComputeFogFactor(cs.z);
                return OUT;
            }

            half4 OutlineFrag(V IN) : SV_Target { return half4(MixFog(_OutlineColor.rgb, IN.fogFactor), 1.0); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };

            V ShadowVert(A IN)
            {
                V OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = cs;
                return OUT;
            }

            half4 ShadowFrag(V IN) : SV_Target { return 0; }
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
            #pragma target 3.5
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
            #pragma target 3.5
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
