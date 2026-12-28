// =============================================================================
//  StarlitTides/DepthMask  -  keeps the sea out of the boat
// -----------------------------------------------------------------------------
//  An invisible lid across the top of the hull. It draws nothing, only depth,
//  right after the opaque and cut-out objects (so the inside of the boat is already drawn)
//  and before the sea (Transparent-50). Where a wave rises higher than the
//  floor inside the hull, the sea is behind the lid and isn't drawn, so the
//  water stays outside the boat instead of cutting through it.
//  Lives in Resources so it ships in builds (BoatModel loads it in code).
// =============================================================================
Shader "StarlitTides/DepthMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DepthMask"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
