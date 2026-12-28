// STARLIT TIDES - Glacier: old ice (and anything frozen in it). Dark and deep below, moonlit snow on top, light held inside.
Shader "StarlitTides/Glacier"
{
    Properties
    {
        [HDR] _Deep ("Deep", Color) = (0.01, 0.05, 0.16, 1)
        [HDR] _Mid ("Face", Color) = (0.08, 0.26, 0.5, 1)
        [HDR] _Snow ("Snow", Color) = (0.72, 0.84, 1.0, 1)
        [HDR] _Rim ("Rim", Color) = (0.45, 0.85, 1.2, 1)
        [HDR] _Inner ("Light inside", Color) = (0.05, 0.45, 0.65, 1)
        _SnowAt ("Snow from slope", Range(0, 1)) = 0.55
        _Facet ("Facets", Range(0, 1)) = 0.6
        _Height ("Height (m)", Float) = 9
        _Strata ("Strata", Range(0, 1)) = 0.35
        _Planks ("Planks", Range(0, 1)) = 0
        _Foot ("Light at the foot", Range(0, 4)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Deep, _Mid, _Snow, _Rim, _Inner;
            float _SnowAt, _Facet, _Height, _Strata, _Planks, _Foot;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; };
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Assets/_StarlitTides/Shaders/StarlitNoise.hlsl"
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 os : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.cs = TransformWorldToHClip(o.ws); o.os = i.p.xyz; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 E = normalize(GetWorldSpaceViewDir(i.ws)), N = normalize(i.n);
                float3 F = normalize(cross(ddy(i.ws), ddx(i.ws))); F *= dot(F, E) < 0 ? -1 : 1; N *= dot(N, F) < 0 ? -1 : 1;
                N = normalize(lerp(N, F, _Facet));
                Light moon = GetMainLight();
                float h = saturate(i.os.y / _Height), nz = SN_Fbm3(i.os * 0.9, 3), fine = SN_Noise3(i.os * float3(3.0, 9.0, 3.0));
                float lit = saturate(dot(N, moon.direction)), sky = N.y * 0.5 + 0.5;
                float strata = SN_Noise2(float2(i.os.y * 2.6 + nz * 1.6, i.os.x * 0.12)) - 0.5;
                float3 c = lerp(_Deep.rgb, _Mid.rgb, saturate(0.15 + 0.55 * h + 0.45 * (sky - 0.5) + strata * _Strata + (nz - 0.5) * 0.5));
                float seam = 0.0, grain = 0.5;
                if (_Planks > 0.0)
                {
                    // Boards run fore and aft: side by side on a deck, one over the other on a hull. Each has its own shade and ends.
                    float deck = step(0.75, abs(N.y)), across = lerp(i.os.y, i.os.x, deck) * 3.4, board = floor(across);
                    float along = i.os.z * 0.42 + SN_Hash12(float2(board, 5.0)) * 7.0;
                    float2 e = float2(abs(frac(across) - 0.5), abs(frac(along) - 0.5)), w = fwidth(float2(across, along));
                    seam = max(smoothstep(0.42 - w.x, 0.49, e.x) * saturate(1.3 - w.x * 1.5), smoothstep(0.485 - w.y, 0.499, e.y)) * _Planks;
                    grain = SN_Noise2(float2(across * 5.0, i.os.z * 1.3 + board * 9.0));
                    c *= 1.0 + _Planks * ((SN_Hash12(float2(board, floor(along))) - 0.5) * 0.8 + (grain - 0.5) * 0.7);
                    c *= 1.0 - 0.75 * seam;
                }
                c *= 0.55 + 0.75 * lit + 0.2 * sky;
                float snow = smoothstep(_SnowAt - 0.14, _SnowAt + 0.14, N.y + (nz - 0.5) * 0.4 + (fine - 0.5) * 0.08);
                // On boards it lies in drifts and clings along the seams.
                snow = lerp(snow, saturate(snow * smoothstep(0.42, 0.6, nz + 0.12 * grain) + 0.35 * seam * smoothstep(0.45, 0.6, nz)), _Planks);
                c = lerp(c, _Snow.rgb * (0.32 + 0.5 * lit + 0.18 * sky), snow);
                float fres = pow(1.0 - saturate(dot(N, E)), 3.0);
                float back = pow(saturate(dot(-E, moon.direction) * 0.5 + 0.5), 5.0);
                c += _Rim.rgb * fres * (0.25 + 0.9 * back);
                c += _Inner.rgb * (1.0 - snow) * (pow(1.0 - h, 6.0) * _Foot + saturate(nz * 1.8 - 1.0) * 0.5);
                float3 H = normalize(moon.direction + E); c += moon.color * pow(saturate(dot(N, H)), 90.0) * 0.5;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(A i) : SV_POSITION { return TransformObjectToHClip(i.p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
