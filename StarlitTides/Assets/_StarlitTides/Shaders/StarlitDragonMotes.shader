// Specks of light that drift back and rise. The shader moves them, so they cost no script time.
Shader "StarlitTides/DragonMotes" { Properties { _Color ("Colour", Color) = (1,2,4,1) } SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" } Pass { Blend One One ZWrite Off Cull Off
        HLSLPROGRAM
        #pragma vertex V
        #pragma fragment P
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float2 w:TEXCOORD1; };
        CBUFFER_START(UnityPerMaterial) float4 _Color; CBUFFER_END
        struct I { float4 c:SV_POSITION; float2 u:TEXCOORD0; float b:TEXCOORD1; };
        I V(A a) { I i; float s=a.w.x; float l=frac(_Time.y*(.22+.25*s)+s*17.); float3 o=a.p.xyz+float3(sin(_Time.y*1.3+s*40.)*.25,l*1.3,-l*2.4); float3 q=TransformWorldToView(TransformObjectToWorld(o)); float k=length(float3(UNITY_MATRIX_M._m00,UNITY_MATRIX_M._m10,UNITY_MATRIX_M._m20)); i.b=sin(l*3.14159); q.xy+=(a.uv-.5)*a.w.y*k*(.5+i.b)*1.6; i.c=TransformWViewToHClip(q); i.u=a.uv; return i; }
        half4 P(I i):SV_Target { float d=length(i.u-.5)*2.; float g=pow(saturate(1-d),3.); return half4(_Color.rgb*g*i.b,1); }
        ENDHLSL } } }
