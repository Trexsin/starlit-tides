// =============================================================================
//  StarlitTides/JetFlame  -  fire out of an engine (VesselFx.Engine)
// -----------------------------------------------------------------------------
//  Drawn on a unit tube along -Z (z 0 at the nozzle, -1 at the tip; radius 1), in
//  one of two shapes:
//
//   _Diamonds 0   the PLUME: a straight, tight cone of glowing gas. Fine streaks race
//                 aft along it, its rim is brighter than its middle, and it cools from
//                 _Hot at the nozzle through _Mid to _Tip.
//   _Diamonds n   the CORE: a chain of n shock diamonds standing in the plume, each
//                 smaller than the last, white-hot where the gas is squeezed.
//
//  Everything about its size is the object's scale.
//  Lives in Resources: VesselFx.Engine loads it with Resources.Load.
// =============================================================================
Shader "StarlitTides/JetFlame"
{
    Properties
    {
        [HDR] _Hot ("At the nozzle", Color) = (3, 3, 3, 1)
        [HDR] _Mid ("Middle", Color) = (3, 1, 0.2, 1)
        [HDR] _Tip ("Tip", Color) = (2, 0.2, 1, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Whip ("Tail shiver", Range(0, 1)) = 0.04
        _Speed ("Stream speed", Float) = 4
        _Stretch ("Noise along the flame", Float) = 3
        _Diamonds ("Shock diamonds (0: the plume)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Clock ("Clock (set by VesselFx: runs while the game is paused)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+21" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha      // it hides a little of what is behind it, so its colours hold over a bright sea
        ZWrite Off
        Cull Off
        Pass
        {
            Name "JetFlame"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Mid, _Tip;
                float  _Fade, _Whip, _Speed, _Stretch, _Diamonds, _Seed, _Clock;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ring       : TEXCOORD0;   // direction round the tube, and how far along it
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 depthFog   : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float t = saturate(-IN.positionOS.z);
                float2 dir = IN.positionOS.xy;
                float width;
                if (_Diamonds > 0.5)
                {
                    float c = frac(t * _Diamonds);
                    width = (0.3 + 0.7 * min(c * 3.6, (1.0 - c) * 1.38)) * pow(saturate(1.0 - t), 0.9);     // short cone out, long cone in, never pinched shut
                }
                else width = (1.0 - 0.45 * t) * pow(saturate(1.0 - t), 0.42) * (1.0 + 0.05 * cos(t * 37.7));     // it breathes in at each shock
                float w = _Clock * 17.0 + _Seed;
                float2 whip = float2(sin(w - t * 7.0) + 0.5 * sin(w * 1.7 - t * 13.0), cos(w * 1.23 - t * 8.0)) * (_Whip * t * t);
                float3 p = float3(dir * width + whip, IN.positionOS.z);
                float3 ws = TransformObjectToWorld(p);
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.ring = float3(dir, t);
                OUT.positionWS = ws;
                OUT.normalWS = TransformObjectToWorldNormal(float3(dir, 0.0));
                OUT.depthFog = float2(-TransformWorldToView(ws).z, ComputeFogFactor(OUT.positionCS.z));
                return OUT;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = IN.ring.z;
                float stream = _Clock * _Speed;
                float3 view = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float edge = abs(dot(normalize(IN.normalWS), view));
                float body;
                float3 col;
                if (_Diamonds > 0.5)
                {
                    float c = frac(t * _Diamonds);
                    float hot = exp(-pow((c - 0.28) / 0.17, 2.0));                 // brightest where the diamond is widest
                    body = (0.3 + 1.15 * hot) * smoothstep(0.1, 0.9, edge) * pow(saturate(1.0 - t), 0.6);
                    col = lerp(_Mid.rgb, _Hot.rgb, saturate(hot * (1.0 - t * 0.6)));
                }
                else
                {
                    // long thin streaks: fine round the plume, stretched along it
                    float n = Noise(float3(IN.ring.xy * 5.5 + 20.0 + _Seed, t * _Stretch - stream + 900.0)) * 0.6
                            + Noise(float3(IN.ring.xy * 11.0 + 40.0, t * _Stretch * 1.7 - stream * 1.4 + 1500.0)) * 0.4;
                    float sides = smoothstep(0.0, 0.22, edge) * lerp(1.0, 0.68, smoothstep(0.25, 0.95, edge));
                    float cell = pow(0.5 + 0.5 * cos(t * 37.7), 3.0) * (1.0 - t);
                    float streaks = lerp(0.72, smoothstep(0.25, 0.75, n) * 1.35, saturate(0.25 + t));
                    body = sides * streaks * pow(saturate(1.0 - t), 0.75) * (1.0 + cell * 0.45);
                    col = lerp(_Hot.rgb, _Mid.rgb, smoothstep(0.0, 0.22, t));
                    col = lerp(col, _Tip.rgb, smoothstep(0.3, 0.85, t));
                }

                float2 uv = GetNormalizedScreenSpaceUV(IN.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float soft = saturate((scene - IN.depthFog.x) / 0.15) * saturate((IN.depthFog.x - 0.3) / 1.0);
                float k = body * soft * _Fade * ComputeFogIntensity(IN.depthFog.y);
                return half4(col * k, saturate(k * 0.45));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
