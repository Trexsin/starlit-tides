// A soft round light that always faces the camera.
Shader "StarlitTides/DragonHalo"
{
    Properties { _Color ("Colour", Color) = (1,.75,.4,1) }
    SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass { Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Color; CBUFFER_END
            struct I { float4 c:SV_POSITION; float2 u:TEXCOORD0; };
            I V(float4 p:POSITION,float2 u:TEXCOORD0) { I i; float3 w=TransformObjectToWorld(float3(0,0,0)); float s=length(float3(UNITY_MATRIX_M._m00,UNITY_MATRIX_M._m10,UNITY_MATRIX_M._m20)); float3 q=TransformWorldToView(w); q.xy+=(u-.5)*s; i.c=TransformWViewToHClip(q); i.u=u; return i; }
            half4 P(I i):SV_Target { float d=length(i.u-.5)*2.; float g=pow(saturate(1-d),2.2); return half4(_Color.rgb*g,1); }
            ENDHLSL } }
}
