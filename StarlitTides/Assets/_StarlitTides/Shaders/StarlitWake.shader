// StarlitWake: the boat's wake (the sheet BoatSplash lays on the water).
//
// A small boat's wake (think a paddle boat on a calm lake): short, narrow and
// soft, one shape rather than separate lines.
//   - right behind the boat it is one patch of stirred water, as wide as the
//     V; as it ages the middle settles and what is left opens into the two
//     sides of a narrow V, which then fade into the sea
//   - nothing has a hard edge: every profile is a soft falloff, the sides are
//     broken into patches by noise (like real wave crests), and a faint
//     stirred wash fills the V, so it blends into the water
//   - it is made of glitter: glints fixed to the water in ice blue, white,
//     pale gold and rose, each flashing at its own moment, the bigger ones
//     flaring into four-point stars, thickest where the water is stirred
//   - white lace only in the freshest water; a soft blue glow at night
//
// Inputs per vertex: uv.x = metres along the wake (the pattern stays put on
// the water), uv.y = -1..1 across it, uv2.x = age 0..1, uv2.y = the sheet's
// half width in metres, colour alpha = strength (speed; 0 fades a broken end).
// Premultiplied alpha: foam covers the water, glow and sparkles add light.

Shader "StarlitTides/Wake"
{
    Properties
    {
        _FoamColor  ("Foam Colour", Color) = (0.88, 0.96, 1.0, 1)
        [HDR] _GlowColor ("Bioluminescent Glow (HDR)", Color) = (0.15, 0.8, 1.3, 1)
        [HDR] _SparkleColor ("Glitter (HDR)", Color) = (1.6, 1.8, 2.0, 1)
        _NoiseScale ("Foam Noise Scale (per metre)", Float) = 0.9
        _Glow       ("Glow Amount", Range(0, 2)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Wake"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StarlitNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FoamColor, _GlowColor, _SparkleColor;
                float _NoiseScale, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.uv2 = IN.uv2;
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p) { return float2(Hash21(p), Hash21(p + 17.31)); }

            // Foam veins: 1 on the borders between cells of a jittered grid, 0 in the middle of a cell.
            float Veins(float2 p)
            {
                float2 g = floor(p), f = frac(p);
                float d1 = 8.0, d2 = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 r = o + Hash22(g + o) - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return 1.0 - saturate((sqrt(d2) - sqrt(d1)) * 1.7);
            }

            // Glitter: a layer of tiny glints fixed to the water, each its own colour (ice blue, white,
            // pale gold, soft rose), flashing at its own moment. 'cell' sets how dense; the brightest few
            // become four-point stars with long thin rays.
            float3 Glitter(float2 m, float age, float cell, float keep, float seed)
            {
                float2 g = floor(m / cell);
                float3 sum = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 c = g + float2(x, y) + seed;
                    float h = Hash21(c);
                    if (h > keep) continue;
                    float2 r = m - (c - seed + Hash22(c + 7.1)) * cell;
                    float speed = 2.5 + Hash21(c + 4.4) * 7.0;
                    float flash = pow(saturate(sin(_Time.y * speed + h * 91.0) * 0.5 + 0.5), 14.0);
                    float born = Hash21(c + 9.2) * 0.45;
                    float life = saturate((age - born) * 10.0) * saturate(1.0 - (age - born) * 1.5);   // lights up, then fades
                    float size = cell * (0.22 + 0.14 * Hash21(c + 1.7));
                    float d = length(r) / size;
                    float dotGlint = saturate(1.0 - d);
                    float halo = exp(-d * d * 0.7);                               // soft bloom round each glint
                    float rays = saturate(1.0 - abs(r.x) / (size * 0.12)) * saturate(1.0 - abs(r.y) / (size * 3.5))
                               + saturate(1.0 - abs(r.y) / (size * 0.12)) * saturate(1.0 - abs(r.x) / (size * 3.5));
                    float star = h < keep * 0.35 ? rays * (0.25 + flash) : 0.0;           // only the brightest flash into stars
                    float hue = Hash21(c + 2.9);
                    float3 tint = hue < 0.4 ? float3(0.75, 1.15, 1.35)             // ice blue
                                : hue < 0.65 ? float3(1.15, 1.15, 1.15)             // white
                                : hue < 0.85 ? float3(1.5, 1.05, 0.45)              // pale gold
                                :              float3(1.5, 0.65, 1.1);              // soft rose
                    sum += tint * (dotGlint * sqrt(dotGlint) * (1.0 + flash * 4.0) + halo * (0.12 + flash * 0.5) + star * 3.0) * life;
                }
                return sum;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float u = IN.uv.y;
                float along = IN.uv.x;                   // metres along the wake
                float age = saturate(IN.uv2.x);
                float halfW = max(IN.uv2.y, 0.05);
                float t = _Time.y;
                float x = u * halfW;                     // metres from the centre line
                float ax = abs(x);
                float fromEdge = (1.0 - abs(u)) * halfW;
                float power = IN.color.a * smoothstep(0.0, halfW * 0.3, fromEdge);   // soft all the way to the sheet's edge
                float2 m = float2(along, x);             // metres on the water

                // Shared noise, drawn out along the flow (foam streaks run with the wake).
                float2 q = float2(along * 0.45, x * 1.6);
                float2 warp = float2(SN_Fbm2(q * 0.9 + 3.1, 2), SN_Fbm2(q * 0.9 + 8.7, 2)) - 0.5;
                float n = SN_Fbm2(q * 1.7 + warp * 1.4 + float2(t * 0.04, 0.0), 3);
                float edgeNoise = (n - 0.5) * 2.0;     // -1..1, makes every edge ragged

                float shimmer = 0.75 + 0.25 * sin(along * 2.1 - t * 6.0 + x * 3.0);
                float fade = 1.0 - smoothstep(0.35, 1.0, age);
                float young = 1.0 - smoothstep(0.0, 0.28, age);

                // SIDES: soft falloff around a line just inside the sheet's edge (opens with speed),
                // broken into patches along the way like real crests.
                float armAt = halfW * 0.6;
                float armS = 0.09 + age * 0.16;                               // soft width, spreading as it ages
                float dArm = (ax - armAt + edgeNoise * armS * 0.6) / armS;
                float patches = smoothstep(0.25, 0.75, SN_Fbm2(float2(along * 0.7, ax * 0.8) + warp * 1.6 + 11.3, 2));
                float side = exp(-dArm * dArm) * (0.45 + 0.55 * patches) * fade;
                // STIRRED WATER: one patch filling the V behind the boat that settles as it ages,
                // and a faint wash left inside the V after it.
                float inside = 1.0 - smoothstep(armAt * (0.2 + young * 0.5), armAt * (0.6 + young * 0.45), ax + edgeNoise * 0.12);
                float stir = inside * (young * 0.85 + 0.12 * fade) * (0.45 + 0.55 * n);
                float body = saturate(max(side, stir));

                // White lace only in the freshest water, thin and broken.
                float2 vp = float2(along * 1.5, x * 3.2) + warp * 2.4;
                float veins = max(Veins(vp + float2(t * 0.12, 0.0)), Veins(vp * 2.7 + 5.3) * 0.8);
                float lace = body * (1.0 - smoothstep(0.0, 0.3, age));
                float foam = smoothstep(0.0, 0.25, lace - (1.0 - veins) * 0.9 - (1.0 - n) * 0.35);
                float a = saturate(foam * power * 0.45);

                // Soft blue glow where the water is stirred.
                float3 glow = _GlowColor.rgb * body * pow(1.0 - age, 1.4) * (0.55 + 0.45 * veins)
                            * power * (0.35 + _Glow) * shimmer;

                // The glitter it's made of, thickest where the water is stirred, a few strays around.
                float bed = saturate(side * 1.2 + stir * 0.55 + 0.1 * fade * (1.0 - smoothstep(armAt, armAt + 0.4, ax)));
                float3 glitter = Glitter(m, age, 0.16, 0.8, 0.0)
                               + Glitter(m, age, 0.42, 0.5, 31.7) * 1.2;
                float3 sparkle = glitter * bed * power * shimmer * _SparkleColor.rgb;

                float3 rgb = _FoamColor.rgb * a * 0.85 + glow * (1.0 - a * 0.6) + sparkle;
                rgb = MixFogColor(rgb, unity_FogColor.rgb * a, IN.fog);   // (premultiplied: fog scales with coverage)
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
