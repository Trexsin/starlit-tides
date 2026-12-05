// =============================================================================
//  StarlitTides/GalaxyBake  -  the Milky Way's noise, worked out once
// -----------------------------------------------------------------------------
//  The night sky's Milky Way uses three noise fields that depend only on the
//  view direction (never on time), nine octaves of 3D noise per pixel in all.
//  StarlitNoiseTextures.cs draws this shader once into each face of a cube map
//  at start-up; the sky then reads all three with one lookup:
//    r = band clouds   SN_Fbm3(dir * 4, 4)
//    g = dust lanes    SN_Fbm3(dir * 9 + 3.1, 3)
//    b = colour mix    SN_Fbm3(dir * 2 + 7, 2)
//  Lives in Resources so it ships in builds.
// =============================================================================
Shader "Hidden/StarlitTides/GalaxyBake"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/StarlitNoise.hlsl"

            int _BakeFace;      // 0..5 = +X, -X, +Y, -Y, +Z, -Z
            float _BakeSize;    // face width in texels

            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                // one triangle that covers the whole target
                float2 uv = float2((id << 1) & 2, id & 2);
                return float4(uv * 2.0 - 1.0, 0.0, 1.0);
            }

            // The direction a cube map lookup sends to this texel. Texel row 0 is
            // t = 0 for both rendering (pixel y from the top on Metal) and
            // sampling, so this follows the hardware cube map rules directly.
            float3 FaceDirection(int face, float2 st)
            {
                float2 c = st * 2.0 - 1.0;
                if (face == 0) return float3(1.0, -c.y, -c.x);
                if (face == 1) return float3(-1.0, -c.y, c.x);
                if (face == 2) return float3(c.x, 1.0, c.y);
                if (face == 3) return float3(c.x, -1.0, -c.y);
                if (face == 4) return float3(c.x, -c.y, 1.0);
                return float3(-c.x, -c.y, -1.0);
            }

            float4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float3 dir = normalize(FaceDirection(_BakeFace, positionCS.xy / _BakeSize));
                return float4(SN_Fbm3(dir * 4.0, 4), SN_Fbm3(dir * 9.0 + 3.1, 3), SN_Fbm3(dir * 2.0 + 7.0, 2), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
