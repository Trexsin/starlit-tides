// STARLIT TIDES - Hide: the skin of the newcomers (tern, flying fish, oarfish, glass squid).
// Overlapping scales or feathers that each catch the moon a little differently, one line of light along the flank,
// points of light, and for glassy animals a glow from inside. uv.x runs round the body (0 and 0.5 are its flanks), uv.y along it.
Shader "StarlitTides/Hide"
{
    Properties
    {
        [HDR] _Back ("Back", Color) = (0.06, 0.08, 0.18, 1)
        [HDR] _Belly ("Belly", Color) = (0.5, 0.55, 0.7, 1)
        [HDR] _Light ("Its light", Color) = (0.3, 0.9, 1.3, 1)
        [HDR] _Rim ("Rim", Color) = (0.3, 0.5, 1.0, 1)
        [HDR] _Inner ("Light inside", Color) = (0, 0, 0, 1)
        _InnerAt ("Inside: where, how wide", Vector) = (0.35, 0.2, 0, 0)
        _Self ("Seen in the dark", Range(0, 1)) = 0.3
        _Cells ("Scales (round, along)", Vector) = (14, 60, 0, 0)
        _Scales ("Scales", Range(0, 1)) = 0.7
        _Silver ("Silver", Range(0, 3)) = 1
        _Mottle ("Mottling", Range(0, 1)) = 0.3
        _Line ("Flank line", Range(0, 4)) = 1.2
        _LineWidth ("Line width", Range(0.005, 0.2)) = 0.035
        _Spots ("Points of light", Range(0, 4)) = 0
        _SpotCells ("Spots (round, along)", Vector) = (12, 20, 0, 0)
        _Edge ("Lit edge", Range(0, 4)) = 0
        _Flap ("Wings", Vector) = (0, 0, 0, 0)
        _Wave ("Body wave", Vector) = (0, 0, 0, 0)
        _Arms ("Arms", Vector) = (0, 0, 0, 0)
        _Pose ("Pose", Vector) = (0, 0, 0, 0)
        _Swim ("Body", Vector) = (0.07, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/_StarlitTides/Shaders/StarlitSwim.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Back, _Belly, _Light, _Rim, _Inner, _InnerAt, _Cells, _SpotCells;
            float _Self, _Scales, _Silver, _Mottle, _Line, _LineWidth, _Spots, _Edge;
            SWIM_UNIFORMS
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; };
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Assets/_StarlitTides/Shaders/StarlitNoise.hlsl"
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 mask : TEXCOORD3; float2 belly : TEXCOORD4; };
            V Vert(A i)
            {
                V o; float3 p = i.p.xyz, n = i.n;
                Swim(p, n, i.c, i.uv, _Flap, _Wave, _Arms, _Pose, _Swim);
                o.ws = TransformObjectToWorld(p); o.n = TransformObjectToWorldNormal(n); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.mask = i.c;
                o.belly = float2(-i.n.y, ComputeFogFactor(o.cs.z));
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 N = normalize(i.n), E = normalize(GetWorldSpaceViewDir(i.ws));
                float t = _Time.y;
                Light moon = GetMainLight();

                // Rows of scales, every other one shifted by half, each tilted its own way.
                float2 q = i.uv * _Cells.xy; q.x += 0.5 * step(1.0, fmod(floor(q.y), 2.0));
                float2 cell = floor(q), f = frac(q) - 0.5;
                float near = saturate(1.4 - 1.6 * max(fwidth(i.uv.y * _Cells.y), fwidth(i.uv.x * _Cells.x)));   // too small to see: leave them out
                float3 h = SN_Hash32(cell + 3.0);
                float rim_ = smoothstep(0.3, 0.52, length(float2(f.x, f.y * 0.55 + f.x * f.x * 0.9 + 0.12)));
                float amount = _Scales * near;
                float3 Ns = normalize(N + (h - 0.5) * 0.55 * amount);

                float belly = smoothstep(-0.15, 0.75, i.belly.x);
                float nz = SN_Noise2(i.uv * float2(6.0, 22.0)) * 0.6 + SN_Noise2(i.uv * float2(17.0, 61.0)) * 0.4;
                float3 skin = lerp(_Back.rgb, _Belly.rgb, belly);
                skin *= lerp(1.0, 0.45 + 1.1 * nz, _Mottle) * lerp(1.0, (0.75 + 0.5 * h.z) * (1.0 - 0.55 * rim_), amount);

                float ndl = dot(Ns, moon.direction), wrapped = saturate(ndl * 0.65 + 0.35);
                float3 light = moon.color * wrapped + max(0.0, SampleSH(N));
                float3 c = skin * lerp(light, 1.0.xxx, _Self);

                // Silver: a broad sheen and, on each scale, its own glint.
                float3 H = normalize(moon.direction + E);
                float gloss = saturate(dot(Ns, H)), sheen = 0.5 + 0.5 * dot(reflect(-E, Ns), float3(0.0, 1.0, 0.0));
                c += moon.color * (pow(gloss, 28.0) * 0.35 + pow(gloss, 160.0) * 1.2) * _Silver;
                c += _Belly.rgb * pow(sheen, 3.0) * 0.35 * _Silver * (0.6 + 0.8 * h.x * amount);

                float facing = saturate(dot(N, E)), away = 1.0 - facing;
                float side = frac(i.uv.x * 2.0), flank = min(side, 1.0 - side);
                float run = 0.6 + 0.4 * sin(i.uv.y * 22.0 - t * 4.0);
                float glow = _Line * run * (exp(-flank * flank / (_LineWidth * _LineWidth)) + 0.22 * exp(-flank * flank / (_LineWidth * _LineWidth * 9.0)));
                if (_Spots > 0.0)
                {
                    float2 s = i.uv * _SpotCells.xy; float3 r = SN_Hash32(floor(s) + 17.0);
                    float d = length(frac(s) - (0.3 + 0.4 * r.xy));
                    glow += _Spots * step(r.z, 0.5) * pow(saturate(1.0 - d / (0.14 + 0.1 * r.x)), 2.0) * (0.55 + 0.45 * sin(t * (1.0 + 2.0 * r.x) + r.y * 40.0));
                }
                glow += _Edge * smoothstep(0.62, 1.0, abs(i.uv.x * 2.0 - 1.0)) * i.mask.r;
                c += _Light.rgb * glow * i.mask.b;

                // Glassy: what it has inside shines through where we look straight in; at its outline the wall shows.
                float organ = (i.uv.y - _InnerAt.x) / _InnerAt.y;
                c += _Inner.rgb * (exp(-organ * organ) * pow(facing, 1.6) * (0.75 + 0.25 * sin(t * 2.2 + i.mask.a * 6.28)) * (1.0 - saturate(i.mask.g * 4.0)));
                c += _Rim.rgb * pow(away, 3.0);
                return half4(MixFog(c, i.belly.y), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(A i) : SV_POSITION { float3 p = i.p.xyz, n = i.n; Swim(p, n, i.c, i.uv, _Flap, _Wave, _Arms, _Pose, _Swim); return TransformObjectToHClip(p); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
