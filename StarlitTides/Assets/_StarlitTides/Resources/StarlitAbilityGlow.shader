// =============================================================================
//  StarlitTides/AbilityGlow  -  light made by the boat's abilities
// -----------------------------------------------------------------------------
//  Additive light for the shield bubble, the wisps, the flare's burst, the
//  moonbeam and the glowing plankton of the dash trail. One shader, mixed per
//  material from four terms:
//
//   CORE   flat fill: solid glowing balls (wisps, plankton motes)
//   RIM    fresnel: brighter where the surface turns away from the camera, so a
//          sphere reads as a soap-bubble shell (shield, flare burst)
//   EDGE   a bright line where the shape cuts into the water or a rock, found
//          from the depth difference against the scene depth texture
//   BEAM   fades along the mesh's V coordinate (bottom bright, top gone): a
//          column of moonlight from an open cylinder
//
//  IRIDESCENCE tints the rim with a thin-film rainbow that drifts over the
//  surface (the soap-bubble shield).
//  A slow shimmer runs over everything, light fades with the fog like the
//  other effects, and it fades out right in front of the camera.
//  Lives in Resources so it's always in the build: AbilitySystem creates its
//  materials in code with Resources.Load.
// =============================================================================
Shader "StarlitTides/AbilityGlow"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (0.6, 1.4, 2.0, 1)
        _Core ("Core Fill", Range(0, 3)) = 0.2
        _Rim ("Rim Strength", Range(0, 4)) = 1.5
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _Edge ("Water Edge Glow", Range(0, 6)) = 1.2
        _EdgeWidth ("Edge Width (m)", Range(0.05, 2)) = 0.35
        _Beam ("Beam Fade", Range(0, 1)) = 0
        _Shimmer ("Shimmer", Range(0, 1)) = 0.3
        _Fade ("Fade", Range(0, 1)) = 1
        _Iridescence ("Iridescence", Range(0, 1)) = 0
        _Soft ("Soft (brightest at its middle)", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AbilityGlow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Core, _Rim, _RimPower, _Edge, _EdgeWidth, _Beam, _Shimmer, _Fade, _Iridescence, _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float3 N = normalize(IN.normalWS);
                float facing = abs(dot(N, V));                       // both sides: Cull Off
                float rim = pow(saturate(1.0 - facing), _RimPower) * _Rim;

                // Where the shape meets the water (or anything else): a bright seam.
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float gap = sceneEye - IN.eyeDepth;
                float edge = (1.0 - saturate(gap / _EdgeWidth)) * _Edge;
                float seam = saturate(gap / 0.03);                   // no hard cut line at the surface

                // Moonbeam: bright at the water, fading up the column, soft at the sides of the sweep.
                float up = saturate(1.0 - IN.uv.y);
                float beam = lerp(1.0, up * up, _Beam);

                float shimmer = 1.0 + _Shimmer * 0.5 * sin(_Time.y * 3.1 + IN.positionWS.y * 5.0 + IN.positionWS.x * 1.7 + IN.positionWS.z * 1.3);
                float nearFade = saturate((IN.eyeDepth - 0.4) / 1.2);

                float intensity = (_Core + rim + edge + _Soft * facing * facing * facing) * shimmer * beam * seam * nearFade * _Fade;
                float3 col = _Color.rgb * intensity;
                // Thin film: hue follows the viewing angle and drifts slowly over the surface.
                float film = (1.0 - facing) * 2.2 + _Time.y * 0.15 + IN.positionWS.y * 0.35 + IN.positionWS.x * 0.12;
                float3 rainbow = 0.55 + 0.45 * cos(6.2831853 * (film + float3(0.0, 0.33, 0.67)));
                float lum = max(max(_Color.r, _Color.g), _Color.b);
                col = lerp(col, rainbow * lum * intensity * 1.1, _Iridescence * saturate(rim + 0.2));
                col *= ComputeFogIntensity(IN.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
