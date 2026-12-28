// STARLIT TIDES - Silk: dyed cloth that streams from a boat. Light comes through it, its folds shine,
// and it flows by itself. uv.x runs across the cloth, uv.y from where it is sewn (0) to its free end (1).
Shader "StarlitTides/Silk"
{
    Properties
    {
        _BaseMap ("Dye", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Alpha ("Body", Range(0, 1)) = 0.93
        _Sheen ("Sheen", Range(0, 2)) = 0.5
        _Glow ("Own light", Range(0, 1)) = 0.16
        _Fade ("Thins toward the hem", Range(0, 1)) = 0.42
        _Flow ("Flow: size, speed, waves along, waves across", Vector) = (0.05, 1.6, 7, 5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Tint, _Flow; float _Alpha, _Sheen, _Glow, _Fade;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 t : TEXCOORD2; float2 uv : TEXCOORD3; float fog : TEXCOORD4; };
            V Vert(A i)
            {
                V o; float y = saturate(i.uv.y), free = y * y, T = _Time.y * _Flow.y;
                float a = y * _Flow.z - T + i.uv.x * _Flow.w, b = y * _Flow.z * 1.7 - T * 1.35 - i.uv.x * _Flow.w * 1.6 + 1.3;
                float3 p = i.p.xyz + i.n * (free * _Flow.x * (sin(a) + 0.45 * sin(b)));
                // the slope of the moving wave tilts the light on the cloth
                float slope = free * _Flow.x * (cos(a) * _Flow.z + 0.45 * cos(b) * _Flow.z * 1.7);
                float3 n = normalize(i.n - i.t.xyz * slope * 0.8);
                o.ws = TransformObjectToWorld(p); o.n = TransformObjectToWorldNormal(n); o.t = TransformObjectToWorldDir(i.t.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 N = normalize(i.n), E = normalize(GetWorldSpaceViewDir(i.ws)), T = normalize(i.t); if (dot(N, E) < 0.0) N = -N;
                float3 dye = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb;
                Light sun = GetMainLight();
                float nl = dot(N, sun.direction), lit = saturate(nl * 0.6 + 0.4), through = saturate(-nl) * 0.55;
                float3 light = SampleSH(N) + sun.color * (lit * 0.75 + through * 0.5);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++) { Light l = GetAdditionalLight(k, i.ws); float3 g = l.color * (l.distanceAttenuation * (0.35 + 0.65 * abs(dot(N, l.direction)))) * 0.5; light += g / (1.0 + 1.6 * max(g.r, max(g.g, g.b))); }
                #endif
                // silk shines in long lines along its threads
                float3 H = normalize(sun.direction + E); float th = dot(T, H), line_ = pow(saturate(1.0 - th * th), 26.0) * saturate(nl + 0.35), rim = pow(1.0 - saturate(dot(N, E)), 3.0);
                float3 c = dye * (light + _Glow) + (dye * 0.6 + 0.4) * sun.color * (line_ * 0.32 * _Sheen) + dye * rim * _Sheen * 0.7;
                float side = saturate(min(i.uv.x, 1.0 - i.uv.x) * 40.0);
                float a = _Alpha * (1.0 - _Fade * smoothstep(0.55, 1.0, i.uv.y)) * lerp(0.75, 1.0, side) + rim * 0.12;
                return half4(MixFog(c, i.fog), saturate(a));
            }
            ENDHLSL
        }
    }
}
