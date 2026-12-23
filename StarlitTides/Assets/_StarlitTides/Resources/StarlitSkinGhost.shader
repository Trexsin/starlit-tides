// =============================================================================
//  StarlitTides/SkinGhost  -  see-through light shells for the boat skins
// -----------------------------------------------------------------------------
//  Additive and lit only at the rim (fresnel), so a mesh drawn with it reads as
//  a glowing 3D outline with a faint core: the dash echoes of the Legendary and
//  Mythic skins and the Celestial Wyrm's star spirit.
//
//  Colour = _Color x (rim^_Rim + _Core) x _Fade, times the vertex colour when
//  _UseVertexColor is 1 (the hull meshes keep an accent mask in their vertex
//  colour, so their echoes leave it at 0). Fades in fog and near the camera.
//  Lives in Resources: BoatSkinFx loads it with Resources.Load.
// =============================================================================
Shader "StarlitTides/SkinGhost"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (1, 1, 1, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Rim ("Rim Power", Range(0.5, 8)) = 2.2
        _Core ("Core", Range(0, 1)) = 0.12
        _UseVertexColor ("Use Vertex Colour", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+19" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SkinGhost"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Fade, _Rim, _Core, _UseVertexColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float3 normalWS   : TEXCOORD0;
                float3 viewWS     : TEXCOORD1;
                float  eyeDepth   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.color = lerp(float4(1, 1, 1, 1), IN.color, _UseVertexColor);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewWS = GetWorldSpaceViewDir(posWS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float ndv = abs(dot(normalize(IN.normalWS), normalize(IN.viewWS)));
                float rim = pow(saturate(1.0 - ndv), _Rim);
                float nearFade = saturate((IN.eyeDepth - 0.3) / 1.0);
                float k = (rim + _Core) * _Fade * nearFade * IN.color.a;
                float3 col = _Color.rgb * IN.color.rgb * k * ComputeFogIntensity(IN.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
