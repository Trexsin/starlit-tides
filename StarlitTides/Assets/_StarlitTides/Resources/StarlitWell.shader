// STARLIT TIDES - Well: a dome of lit water, and the light it casts round itself (moon wells).
// uv.x runs round it, uv.y from the crown (0) to the rim (1). It melts into the sea at the rim, so no edge shows where waves cross it.
Shader "StarlitTides/Well"
{
    Properties
    {
        [HDR] _Deep ("Water", Color) = (0.03, 0.22, 0.34, 1)
        [HDR] _Lit ("Light", Color) = (0.5, 1.15, 1.3, 1)
        _Alpha ("Body", Range(0, 1)) = 0.75
        _Swell ("Swollen", Range(0, 1)) = 0
        _Pull ("Drawn in front by (m)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                float4 _Deep, _Lit;
                float _Alpha, _Swell, _Pull;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 os : TEXCOORD2; float2 uv : TEXCOORD3; float fog : TEXCOORD4; };
            V Vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.cs = TransformWorldToHClip(o.ws);
                // Depth of a point a little nearer to us: small waves in front don't bite pieces out of it.
                float4 nearer = TransformWorldToHClip(o.ws + normalize(_WorldSpaceCameraPos - o.ws) * _Pull);
                o.cs.z = nearer.z / nearer.w * o.cs.w;
                o.os = i.p.xyz; o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            // Bright threads where the light gathers, like the floor of a pool.
            float Caustic(float2 p, float t)
            {
                p += 0.55 * float2(SN_Noise2(p * 0.9 + t * 0.35), SN_Noise2(p * 0.9 + 7.0 - t * 0.3));
                float a = abs(SN_Noise2(p * 1.7 + float2(t * 0.4, 0.0)) - 0.5), b = abs(SN_Noise2(p * 2.3 - float2(0.0, t * 0.5) + 13.0) - 0.5);
                return pow(saturate(1.0 - 5.0 * min(a, b)), 2.0);
            }
            half4 Frag(V i) : SV_Target
            {
                float3 E = normalize(GetWorldSpaceViewDir(i.ws)), N = normalize(i.n);
                float t = _Time.y, y = saturate(i.uv.y), r = length(i.os.xz);
                // Water climbs the dome in a slow turn.
                float ang = atan2(i.os.z, i.os.x), turn = t * 0.5 + y * 2.6;
                float2 swirl = float2(cos(ang + turn), sin(ang + turn)) * (r + 0.3 - t * 0.0);
                float net = Caustic(swirl * 1.15, t);
                float2 g = float2(SN_Noise2(swirl * 2.2 + t) - 0.5, SN_Noise2(swirl * 2.2 + 19.0 - t) - 0.5);
                N = normalize(N + float3(g.x, 0.0, g.y) * 0.5);

                Light moon = GetMainLight();
                float facing = saturate(dot(N, E)), away = pow(1.0 - facing, 3.0);
                float crown = pow(1.0 - y, 2.0), rim = smoothstep(1.0, 0.55, y);
                float spec = pow(saturate(dot(N, normalize(moon.direction + E))), 120.0);
                float3 c = _Deep.rgb * (0.7 + 0.5 * N.y);
                c += _Lit.rgb * (0.1 + 0.5 * crown + net * (0.22 + 0.5 * crown + 0.35 * _Swell) + away * 0.55 + 0.25 * _Swell);
                c += moon.color * spec * 1.6;
                float a = saturate(_Alpha * (0.45 + 0.35 * net + 0.5 * away + 0.35 * _Swell) + spec) * rim * rim;
                float fog = ComputeFogIntensity(i.fog);
                return half4(c * a * fog, a * fog);
            }
            ENDHLSL
        }
    }
}
