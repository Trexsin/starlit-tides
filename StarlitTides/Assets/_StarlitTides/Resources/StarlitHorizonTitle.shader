// =============================================================================
//  StarlitTides/HorizonTitle  -  the zone's wordmark standing on the far horizon
// -----------------------------------------------------------------------------
//  A transparent quad far out behind the horizon hills (ZoneTitleCard
//  places and animates it). Depth-tested, so the hills, sea stacks
//  and the lighthouse cliff stay in front of it. Nothing below the sea line is
//  drawn (_ClipY), so it can rise out of the horizon and sink back into it.
//
//   _Shine     a band of light sweeping across the letters (-0.5 .. 1.5)
//   _Dissolve  0 = whole, 1 = gone: breaks up into motes from the top down,
//              with glowing edges
//   _Wobble    mirage shimmer, strongest near the horizon
//   _FogAmount how much of the scene fog it takes (it is very far away; full fog
//              would hide it in a storm)
//  Lives in Resources so it is always in the build (loaded with Resources.Load).
// =============================================================================
Shader "StarlitTides/HorizonTitle"
{
    Properties
    {
        _MainTex ("Wordmark", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _ClipY ("Sea Level (world Y)", Float) = 0
        _ClipSoft ("Sea Level Softness (m)", Float) = 4
        _Shine ("Shine Position", Float) = -1
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Wobble ("Mirage Wobble", Range(0, 1)) = 1
        _FogAmount ("Fog Amount", Range(0, 1)) = 0.45
        _T ("Time (unscaled)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "HorizonTitle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float  _ClipY, _ClipSoft, _Shine, _Dissolve, _Wobble, _FogAmount, _T;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fog : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Mirage: rows near the horizon waver sideways.
                float low = saturate(1 - i.uv.y * 1.6);
                float2 uv = i.uv;
                uv.x += (sin(uv.y * 90 + _T * 2.6) * 0.0016 + sin(uv.y * 37 - _T * 1.7) * 0.0012) * low * low * _Wobble;

                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                c.rgb *= _Tint.rgb;

                // Rising out of / sinking into the sea line.
                float above = saturate((i.positionWS.y - _ClipY) / max(0.01, _ClipSoft));
                clip(above - 0.001);

                // A sweep of light across the letters.
                float band = uv.x + (uv.y - 0.5) * 0.35 - _Shine;
                float shine = exp(-band * band * 90);
                c.rgb += shine * c.a * half3(1.0, 0.95, 0.85) * 0.9;

                // Dissolve into motes, top first, with bright edges.
                float n = Noise(uv * float2(120, 39)) * 0.7 + Noise(uv * float2(22, 7)) * 0.3;
                float level = n * 0.75 + (1 - uv.y) * 0.25;            // top goes first
                float keep = smoothstep(_Dissolve - 0.02, _Dissolve + 0.02, level);
                float rim = smoothstep(_Dissolve + 0.09, _Dissolve, level) * keep * step(0.001, _Dissolve);
                c.rgb += rim * c.a * half3(1.0, 0.92, 0.8) * 2.0;

                c.a *= above * keep * _Tint.a;
                c.rgb = lerp(c.rgb, MixFog(c.rgb, i.fog), _FogAmount);
                return c;
            }
            ENDHLSL
        }
    }
}
