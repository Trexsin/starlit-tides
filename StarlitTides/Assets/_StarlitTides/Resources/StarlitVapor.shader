// STARLIT TIDES - Vapor: columns of mist, spray and smoke. The mesh is an open tube: uv.x round it, uv.y along it.
Shader "StarlitTides/Vapor"
{
    Properties
    {
        [HDR] _Dark ("Shade", Color) = (0.05, 0.08, 0.16, 1)
        [HDR] _Lit ("Lit", Color) = (0.4, 0.6, 0.9, 1)
        [HDR] _Heat ("Light at the foot", Color) = (0, 0, 0, 1)
        _Alpha ("Density", Range(0, 2)) = 1
        _Soft ("Soft edges", Range(0.3, 6)) = 1.5
        _Twist ("Twist", Float) = 2
        _Spin ("Spin", Float) = 1
        _Rise ("Rise", Float) = 0.6
        _Scale ("Noise (round, along)", Vector) = (1.6, 5, 0, 0)
        _Foot ("Fade at the foot", Range(0.001, 1)) = 0.05
        _Head ("Fade at the head", Range(0.001, 1)) = 0.4
        _Contrast ("Contrast", Range(0, 3)) = 1.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+6" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_StarlitTides/Shaders/StarlitNoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Dark, _Lit, _Heat, _Scale;
                float _Alpha, _Soft, _Twist, _Spin, _Rise, _Foot, _Head, _Contrast;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 N = normalize(i.n), E = normalize(GetWorldSpaceViewDir(i.ws));
                float y = saturate(i.uv.y), t = _Time.y;
                float ang = i.uv.x * 6.2831853 + y * _Twist * 6.2831853 - t * _Spin;
                float3 q = float3(cos(ang) * _Scale.x, sin(ang) * _Scale.x, y * _Scale.y - t * _Rise);
                #if defined(SHADER_API_MOBILE)
                float n = SN_Fbm3(q, 2), n2 = SN_Fbm3(q * 2.3 + 9.0, 2);   // columns of smoke fill a lot of a phone's screen
                #else
                float n = SN_Fbm3(q, 4), n2 = SN_Fbm3(q * 2.3 + 9.0, 3);
                #endif
                float body = saturate((n * 0.65 + n2 * 0.35 - 0.5) * _Contrast * 2.0 + 0.5);
                float face = pow(saturate(dot(N, E)), _Soft);
                float a = saturate(face * (0.35 + 1.1 * body) * _Alpha) * smoothstep(0.0, _Foot, y) * (1.0 - smoothstep(1.0 - _Head, 1.0, y));
                Light moon = GetMainLight();
                float lit = saturate(dot(N, moon.direction) * 0.5 + 0.5);
                float back = pow(saturate(dot(-E, moon.direction)), 4.0);
                float3 c = lerp(_Dark.rgb, _Lit.rgb, saturate(body * body * (0.45 + 0.75 * lit) + back * 0.4 * (1.0 - face)));
                c += _Heat.rgb * pow(1.0 - y, 3.0) * (0.5 + body);
                float f = ComputeFogIntensity(i.fog);
                return half4(c * a * f, a * f);
            }
            ENDHLSL
        }
    }
}
