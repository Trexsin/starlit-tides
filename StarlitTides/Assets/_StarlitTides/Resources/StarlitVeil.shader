// STARLIT TIDES - Veil: thin glowing membranes (fins, petals, crests, ribbons of current).
// uv.x runs across the sheet (the fin rays), uv.y from its root (0) to its edge (1).
Shader "StarlitTides/Veil"
{
    Properties
    {
        [HDR] _ColorA ("Root", Color) = (0.1, 0.2, 0.5, 1)
        [HDR] _ColorB ("Edge", Color) = (0.5, 0.9, 1.2, 1)
        _Alpha ("Body", Range(0, 1)) = 0.45
        _Rays ("Rays across", Float) = 12
        _RayGlow ("Ray light", Range(0, 3)) = 0.8
        _EdgeGlow ("Edge light", Range(0, 3)) = 0.8
        _Rim ("Rim", Range(0, 3)) = 0.5
        _Flow ("Streaks", Range(0, 1)) = 0
        _FlowScale ("Streak scale", Vector) = (7, 5, 0.7, 0)
        _Ends ("Fade at both ends", Range(0, 1)) = 0
        _Pull ("Drawn in front by (m)", Float) = 0
        _Flap ("Wings", Vector) = (0, 0, 0, 0)
        _Wave ("Body wave", Vector) = (0, 0, 0, 0)
        _Arms ("Arms", Vector) = (0, 0, 0, 0)
        _Pose ("Pose", Vector) = (0, 0, 0, 0)
        _Swim ("Body", Vector) = (0.07, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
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
            #include "Assets/_StarlitTides/Shaders/StarlitSwim.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ColorA, _ColorB, _FlowScale;
                float _Alpha, _Rays, _RayGlow, _EdgeGlow, _Rim, _Flow, _Ends, _Pull;
                SWIM_UNIFORMS
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i)
            {
                V o; float3 p = i.p.xyz, n = i.n;
                Swim(p, n, i.c, i.uv, _Flap, _Wave, _Arms, _Pose, _Swim);
                o.ws = TransformObjectToWorld(p); o.n = TransformObjectToWorldNormal(n); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z);
                if (_Pull > 0.0) { float4 nearer = TransformWorldToHClip(o.ws + normalize(_WorldSpaceCameraPos - o.ws) * _Pull); o.cs.z = nearer.z / nearer.w * o.cs.w; }
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 N = normalize(i.n), E = normalize(GetWorldSpaceViewDir(i.ws));
                float facing = 1.0 - abs(dot(N, E));
                float y = saturate(i.uv.y);
                Light moon = GetMainLight();
                float through = 0.45 + 0.55 * abs(dot(N, moon.direction));
                float d = abs(frac(i.uv.x * _Rays) - 0.5) * 2.0;             // 1 on a ray, 0 between two
                float w = fwidth(i.uv.x * _Rays) * 1.6;
                float ray = _Rays > 0.5 ? smoothstep(0.86 - w, 1.0, d) : 0.0;
                float edge = pow(y, 7.0);
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, y * y * 0.8 + 0.2 * y);
                float a = _Alpha * lerp(1.0, 0.55, y);
                float light = through + ray * _RayGlow + edge * _EdgeGlow + pow(facing, 3.0) * _Rim;
                if (_Flow > 0.0)
                {
                    float s = SN_Noise2(float2(i.uv.x * _FlowScale.x, i.uv.y * _FlowScale.y - _Time.y * _FlowScale.z));
                    float fine = SN_Noise2(float2(i.uv.x * _FlowScale.x * 3.1 + 7.0, i.uv.y * _FlowScale.y * 1.7 - _Time.y * _FlowScale.z * 2.0));
                    float side = saturate(4.0 * i.uv.x * (1.0 - i.uv.x));
                    float k = saturate(s * 1.5 - 0.35) * (0.35 + 0.9 * fine * fine) * side * side;
                    a = lerp(a, a * k * 2.0, _Flow); light = lerp(light, 0.35 + 1.5 * k, _Flow);
                }
                float ends = lerp(1.0, pow(saturate(4.0 * y * (1.0 - y)), 1.6), _Ends);
                a = saturate(a + ray * 0.25 * _Alpha + edge * 0.2) * ends;
                float3 c = col * light * a;
                c *= ComputeFogIntensity(i.fog);
                return half4(c, a * ComputeFogIntensity(i.fog));
            }
            ENDHLSL
        }
    }
}
