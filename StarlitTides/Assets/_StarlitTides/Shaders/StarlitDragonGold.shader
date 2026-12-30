// StarlitTides/DragonGold: the gold a dragon wears (Celestial Wyrm, forms II and III).
// uv.y says what a part is: over 1 an engraved plate (uv2 is the place on the plate, the scrollwork is worked out here),
// up to 1/8 plain gold (uv.x how light), 7/8 to 1 a gem. The sky it mirrors is painted, as in StarlitDragon.
Shader "StarlitTides/DragonGold"
{ Properties { [HDR] _GoldA ("Gold, dark", Color) = (.40,.17,.03,1) [HDR] _GoldB ("Gold, light", Color) = (1,.62,.17,1) [HDR] _MetT ("Metal tint", Color) = (1.15,.95,.70,1) [HDR] _MetR ("Metal rim", Color) = (1,.75,.4,1) [HDR] _GemA ("Gem, dark", Color) = (.30,.004,.01,1) [HDR] _GemB ("Gem, light", Color) = (1.5,.16,.05,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _GoldA, _GoldB, _MetT, _MetR, _GemA, _GemB; CBUFFER_END
        struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float2 w:TEXCOORD1; };
        struct I { float4 c:SV_POSITION; float3 n:TEXCOORD0; float3 p:TEXCOORD1; float2 uv:TEXCOORD2; float2 w:TEXCOORD3; };
        I V(A a) { I i; i.p=TransformObjectToWorld(a.p.xyz); i.c=TransformWorldToHClip(i.p); i.n=TransformObjectToWorldNormal(a.n); i.uv=a.uv; i.w=a.w; return i; }
        float3 Mist(float3 c, float3 p)
        {
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
            return MixFog(c,ComputeFogFactor(TransformWorldToHClip(p).z));
            #else
            return c;
            #endif
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #pragma target 3.0
            #pragma multi_compile_fog
            float3 env(float3 r) { float3 c=lerp(float3(.015,.03,.09),float3(.10,.19,.42),smoothstep(-.4,.9,r.y)); c+=float3(1.9,1.75,1.5)*smoothstep(.70,.93,dot(r,normalize(float3(-.42,.78,-.46)))); c+=float3(.95,.30,.42)*smoothstep(.72,.98,dot(r,normalize(float3(.85,.22,.45))))*.8; c+=float3(.9,.8,.65)*smoothstep(.86,.97,dot(r,normalize(float3(.55,.45,-.70)))); c+=float3(.30,.45,.80)*exp(-abs(r.y-.05)*8.)*.7; return c; }
            float spiral(float2 p,float2 c,float dir) { p-=c; p.x*=dir; float rr=length(p)+1e-3; float a=atan2(p.y,p.x); float s=frac((log(rr)*1.9+a)/6.28318); return smoothstep(.34,.12,abs(s-.5)*2.-.05)*smoothstep(.36,.28,rr)*smoothstep(.02,.05,rr); }
            float orn(float2 q) { float2 m=float2(abs(q.x),q.y); float h=spiral(m,float2(.42,.36),1.); h=max(h,spiral(float2(m.x*1.25,m.y*1.25),float2(.30,.86),-1.)*.9); float d=abs(m.x)+abs(q.y-.36)*1.3; h=max(h,smoothstep(.20,.15,d)); h=max(h,smoothstep(.05,.025,abs(m.x-.80))*step(q.y,.62)); h=max(h,smoothstep(.035,.015,abs(q.y-.07))); return h; }
            half4 P(I i, bool f:SV_IsFrontFace):SV_Target
            {
                float3 n=normalize(i.n)*(f?1:-1), v=normalize(GetWorldSpaceViewDir(i.p)); int k=(int)floor(i.uv.y*8.); float t=i.uv.x;
                float3 key=normalize(float3(-.35,.85,-.45)); float nv=saturate(dot(n,v));
                if (k==8||k==0)
                {
                    float h=0, ao=1; if (k==8) { h=orn(i.w); float3 dx=ddx(i.p),dy=ddy(i.p),r1=cross(dy,n),r2=cross(n,dx); float det=dot(dx,r1); float fd=1-smoothstep(.04,.16,max(fwidth(i.w.x),fwidth(i.w.y))); n=normalize(abs(det)*n-sign(det)*(ddx(h)*r1+ddy(h)*r2)*.022*fd); ao=lerp(.42,1.12,h*fd+.45*(1-fd)); nv=saturate(dot(n,v)); }
                    float3 F=lerp(_GoldA.rgb,_GoldB.rgb,k==8?.55+.45*h:t); float kk=saturate(dot(n,key)*.6+.4); return half4(Mist(F*(dot(env(reflect(-v,n)),float3(.4,.4,.2))*_MetT.rgb*1.8+kk*.45+.12)*ao+_MetR.rgb*pow(1-nv,4.)*.25,i.p),1);
                }
                float g=pow(nv,3.); float pu=.8+.2*sin(_Time.y*2.); return half4(Mist(lerp(_GemA.rgb,_GemB.rgb,g)*pu+float3(1.,.8,.6)*pow(saturate(dot(n,normalize(key+v))),60.)*.9,i.p),1);
            }
            ENDHLSL
        }
        Pass { Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex S
            #pragma fragment Z
            #pragma target 3.0
            float3 _LightDirection;
            I S(A a) { I i=V(a); float4 c=TransformWorldToHClip(ApplyShadowBias(i.p,normalize(i.n),_LightDirection));
                #if UNITY_REVERSED_Z
                c.z=min(c.z,UNITY_NEAR_CLIP_VALUE);
                #else
                c.z=max(c.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                i.c=c; return i; }
            half4 Z(I i):SV_Target {  return 0; }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment Z
            #pragma target 3.0
            half4 Z(I i):SV_Target {  return 0; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment Z
            #pragma target 3.5
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Z(I i, bool front:SV_IsFrontFace):SV_Target {  float3 n=normalize(i.n)*(front?1:-1);
                #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                return half4(n,0);
                #endif
            }
            ENDHLSL }
    }
    FallBack Off
}
