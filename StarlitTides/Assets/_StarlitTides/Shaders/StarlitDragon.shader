// StarlitTides/Dragon: the Celestial Wyrm in all three of its forms.
//
// The paint picture's row (uv.y, twelve bands) says what each part of the skin is, uv.x how light:
//   0 scales   1 belly plates   2 horn   3 wing leather   4 gold trim   5 hair   6 eye   7 mouth   8 smooth skin   10 claws
//   Scales      pearl: a pale sheen that turns with the view, dark in the gaps, a gold rim
//   Wings       pale leather with a mail of scales at the root; the edge glows, and burns more as _Full goes to 1
//   Hair        sheets cut into strands here (every pass), lit along the strand, waving in the vertex shader
//   Gold, horn  a small painted sky is mirrored in them, since the night sky itself is too dark for metal
// _Plain is the first form, whose hair and fins are solid shapes and keep their paint.
// The lights it is seen by are fixed (moonlight), so it reads white in every zone.
// Made by concepts/boat-skins/forms/source (sculpt/white.py, evo12.py and DragonForge.cs).
Shader "StarlitTides/Dragon"
{
    Properties { _BaseMap ("Paint", 2D) = "white" {} _MetallicGlossMap ("Metal, smooth", 2D) = "black" {} _EmissionMap ("Glow", 2D) = "black" {} [HDR] _FireB ("Wing fire, low", Color) = (1.1,.34,.03,1) [HDR] _FireC ("Wing fire, high", Color) = (2.6,1.75,.70,1) [HDR] _Hem ("Wing hem", Color) = (2.8,2.1,1.1,1) [HDR] _Char ("Edge of the burn", Color) = (.60,.17,.015,1) [HDR] _NightA ("Leather, root", Color) = (.008,.010,.040,1) [HDR] _NightB ("Leather, edge", Color) = (.05,.04,.13,1) [HDR] _MailA ("Mail, dark", Color) = (.012,.02,.08,1) [HDR] _MailB ("Mail, light", Color) = (.07,.10,.34,1) [HDR] _MailRim ("Mail rim", Color) = (.95,.52,.14,1) [HDR] _Star ("Sparks in the leather", Color) = (2.2,1.7,1,1) [HDR] _ScaleRim ("Scale rim", Color) = (1.15,.66,.20,1) [HDR] _SheenA ("Pearl sheen, edge-on", Color) = (.10,.45,1,1) [HDR] _SheenB ("Pearl sheen, face-on", Color) = (.30,.30,1,1) [HDR] _MetT ("Metal tint", Color) = (1.15,.95,.70,1) [HDR] _MetR ("Metal rim", Color) = (1,.8,.5,1) [HDR] _Tip ("Horn tip light", Color) = (2.4,1.25,.35,1) _Glow ("Glow", Float) = 3.2 _Vein ("Veins", Float) = 1 _Moon ("Moonlight", Float) = 1 _Full ("Form III", Float) = 0 _Tips ("Horn tips aglow", Float) = 0 [HDR] _PlumeA ("Feather root", Color) = (.8,.8,.8,1) [HDR] _PlumeB ("Feather gold", Color) = (1,.7,.2,1) [HDR] _PlumeC ("Feather fire", Color) = (2.4,1,.2,1) _Plain ("The first form: its paint as it is", Float) = 0 _Seam ("Light under the scales", Color) = (.2,.8,2,1) _ManeA ("Mane root", Color) = (.1,.2,.8,1) _ManeB ("Mane tip", Color) = (1,2,3,1) _Edge ("Scale edge", Color) = (.5,.6,.8,1) _Rim ("Rim light", Color) = (.25,.4,.8,1) _Thru ("Light through the wings", Color) = (.6,.2,.05,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST, _Edge, _Rim, _Thru, _Seam, _ManeA, _ManeB, _PlumeA, _PlumeB, _PlumeC, _FireB, _FireC, _Hem, _Char, _NightA, _NightB, _MailA, _MailB, _MailRim, _Star, _ScaleRim, _SheenA, _SheenB, _MetT, _MetR, _Tip; float _Glow, _Vein, _Moon, _Full, _Tips, _Plain; CBUFFER_END
        float h1(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5); }
        float vn(float2 x) { float2 p=floor(x),f=frac(x); f=f*f*(3-2*f); return lerp(lerp(h1(p),h1(p+float2(1,0)),f.x),lerp(h1(p+float2(0,1)),h1(p+1),f.x),f.y); }
        // a lock of hair is one sheet; this cuts it into strands, thinning to the tip
        void Strands(float2 uv, out float u, out float x, out float sd, out float body, out float fine)
        {
            u=frac(uv.x); x=saturate((frac((1-uv.y)*12.)-.15)/.7); sd=floor(uv.x)*.137; float X=x*11.+sd*91.; float st=vn(float2(X,u*1.6+sd*7.)); fine=vn(float2(X*3.3,u*3.+sd*3.)); body=st*.7+fine*.3; float edge0=1-pow(abs(x*2.-1),3.);
            if (floor(uv.x)>=500.) clip(body*.8+.75*edge0-lerp(.05,1.50,pow(saturate(u),4.5))-.02); else clip(body+.55*edge0-lerp(.22,1.55,pow(saturate(u),2.1))-.02);
        }
        void Cut(float2 uv) { if (_Plain<.5 && (int)floor((1-uv.y)*12.)==5) { float u,x,sd,b,f; Strands(uv,u,x,sd,b,f); } }
        struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float2 w:TEXCOORD1; };
        struct I { float4 c:SV_POSITION; float3 n:TEXCOORD0; float3 p:TEXCOORD1; float2 uv:TEXCOORD2; float2 w:TEXCOORD3; float3 o:TEXCOORD4; };
        I V(A a) { I i; int b=(int)floor((1-a.uv.y)*12.); i.o=a.p.xyz; if (_Plain<.5&&b==5) { float k=frac(a.uv.x)*frac(a.uv.x)*.20; float t=_Time.y; a.p.xyz+=float3(sin(a.p.z*1.7+a.p.y*1.3-t*3.1),.7*sin(a.p.z*2.3+a.p.x*2.-t*3.7),.3*sin(a.p.y*2.-t*2.3))*k; } i.p=TransformObjectToWorld(a.p.xyz); i.c=TransformWorldToHClip(i.p); i.n=TransformObjectToWorldNormal(a.n); i.uv=a.uv; i.w=a.w; return i; }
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_MetallicGlossMap); TEXTURE2D(_EmissionMap);
            // Overlapping pointed scales; the tip points along +y (to the tail). Returns height, edge, a number per scale.
            float3 scales(float2 g)
            {
                float best=-1; float3 o=0;
                for (int j=0;j<=2;j++)
                {
                    float row=floor(g.y)-j; float ox=fmod(abs(row),2.)*.5; float cx=floor(g.x-ox)+ox+.5; float2 d=float2(g.x-cx,(g.y-row)/1.9);
                    float half_=.56*sqrt(saturate(1-pow(saturate(d.y),2.6))); float in_=half_-abs(d.x);
                    if (in_>0 && d.y<1 && row>best-1e4) { float e=saturate(min(in_*5.,(1-d.y)*4.)); float hgt=d.y*.75+.25*(1-abs(d.x)*2.)*(1-d.y*.4); o=float3(hgt*lerp(.75,1,e),e,h1(float2(cx,row))); break; }
                }
                return o;
            }
            float3 Pale(float3 c) { return lerp(dot(c,float3(.3,.55,.15)).xxx,c,.35); }   // a sunset would turn a white dragon pink
            float fb(float2 p) { return vn(p)*.5+vn(p*2.1+3.)*.27+vn(p*4.3+7.)*.15+vn(p*9.+1.)*.08; }
            float3 env(float3 r) { float3 c=lerp(float3(.015,.03,.09),float3(.10,.19,.42),smoothstep(-.4,.9,r.y)); c+=float3(1.9,1.75,1.5)*smoothstep(.70,.93,dot(r,normalize(float3(-.42,.78,-.46)))); c+=float3(.95,.30,.42)*smoothstep(.72,.98,dot(r,normalize(float3(.85,.22,.45))))*.8; c+=float3(.9,.8,.65)*smoothstep(.86,.97,dot(r,normalize(float3(.55,.45,-.70)))); c+=float3(.30,.45,.80)*exp(-abs(r.y-.05)*8.)*.7; return c; }
            float3 bump(float3 n,float3 p,float h,float k) { float3 dx=ddx(p),dy=ddy(p); float3 r1=cross(dy,n),r2=cross(n,dx); float det=dot(dx,r1); float3 g=sign(det)*(ddx(h)*r1+ddy(h)*r2); return normalize(abs(det)*n-g*k); }
            half4 P(I i, bool front:SV_IsFrontFace):SV_Target
            {
                float3 n=normalize(i.n)*(front?1:-1), v=normalize(GetWorldSpaceViewDir(i.p)); int band=(int)floor((1-i.uv.y)*12.);
                float3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb, em=SAMPLE_TEXTURE2D(_EmissionMap,sampler_BaseMap,i.uv).rgb*_Glow; float4 ms=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_BaseMap,i.uv);
                float smooth_=ms.a, metal=ms.r, edge=0;
                if (_Plain>.5) { float up=smoothstep(.05,.8,i.uv.x); if (band==3) c*=.46+.34*up; else if (band==5||band==9) c*=.56+.44*up; }   // (kept under pure white, so its folds show)
                else if (band==0 && dot(i.w,i.w)>0)
                {
                    float2 fw=fwidth(i.w); float fade=1-smoothstep(.35,1.1,max(fw.x,fw.y)); float3 s=scales(i.w); n=bump(n,i.p,s.x,.028*fade);
                    float t=lerp(.62,s.x*.75+.18+(s.z-.5)*.22,fade); c*=.35+1.15*t; edge=saturate(s.x*1.6-1.05)*s.y*fade; c+=_Edge.rgb*edge*.30; smooth_*=lerp(1,.75+.4*s.y,fade);
                }
                else if (band==1) { float y=i.w.y*.42; float f=frac(y); float fade=1-smoothstep(.2,.7,fwidth(y)); float h=f*(1-smoothstep(.88,1.,f)); n=bump(n,i.p,h,.05*fade); c*=lerp(1,.45+.75*h,fade); }
                else if (band==3)
                {
                    float a=vn(i.w*float2(1.2,1.)*2.); float ve=1-saturate(abs(vn(i.w*float2(2.6,1.1)+a*1.6)-.5)*9.); float fine=vn(i.w*22.); ve*=_Vein; n=bump(n,i.p,ve*.5+fine*.12,.02*_Vein+.003); c*=lerp(1,.80+.35*fine-.25*ve,_Vein*.8+.2); smooth_*=.8; 
                    float t=_Time.y; float u=(i.w.x-1.)/9., e=saturate((i.w.y-1.)/4.); float3 sc9=scales(float2(u*46.,e*20.)); float mail=1-smoothstep(.24,.40,e+(vn(float2(u*46.,2.))-.5)*.10); float2 q=float2(u*5.,e*2.4);
                    {   // pale leather, burning away into light at the edge
                        float n0=fb(q*float2(1.6,1.)+float2(0,-t*.35)); float n1=fb(q*float2(3.4,1.6)+float2(n0*2.,-t*.6)); float h=e+(n0-.5)*.55+(n1-.5)*.28-(1-_Full)*.14; c=lerp(_NightA.rgb,_NightB.rgb,e); c*=1-.55*_Full*smoothstep(.60,1.,h);
                        float bn=smoothstep(lerp(.76,.60,_Full),1.14,h); em+=lerp(_FireB.rgb,_FireC.rgb,bn)*bn*1.25; float cr=smoothstep(.60,.78,h)*(1-smoothstep(.78,.92,h)); em+=_Char.rgb*cr*.55; float mk=mail*step(.001,sc9.y); c=lerp(c,lerp(_MailA.rgb,_MailB.rgb,sc9.x),mk); n=bump(n,i.p,sc9.x*mk,.03); em=lerp(em,_MailRim.rgb*(1-smoothstep(.0,.45,sc9.y))*.5,mk); em+=_Hem.rgb*smoothstep(.95,1.,e)*.8;
                        float2 sp=q*float2(3.,3.4); float2 g=floor(sp); float r=h1(g); float2 d=frac(sp)-.5-(float2(h1(g+5.),h1(g+9.))-.5)*.6; em+=step(.72,r)*smoothstep(.10,.0,length(d))*_Star.rgb*(1-bn);
                    }
                
                }
                else if (band==5)
                {
                    float u,x,sd,body,fine; Strands(i.uv,u,x,sd,body,fine);
                    float2 oc=i.w-4.; float3 tg=float3(oc,1-abs(oc.x)-abs(oc.y)); if (tg.z<0) tg.xy=(1-abs(tg.yx))*(tg.xy>=0?1:-1); tg=normalize(TransformObjectToWorldDir(tg)); float3 hl=normalize(normalize(float3(-.35,.85,-.45))+v), hl2=normalize(GetMainLight().direction+v); float th=dot(tg,hl)+(body-.5)*.35, th2=dot(tg,hl2)+(body-.5)*.35;
                    float s1=pow(sqrt(saturate(1-th*th)),42.), s2=pow(sqrt(saturate(1-th2*th2)),16.); float sh=saturate(n.y*.5+.55); float3 base=lerp(_ManeA.rgb,_ManeB.rgb,smoothstep(.02,.85,u))*(.48+1.15*body*body);
                    float3 lit=_ManeB.rgb, glow=0; float kn=floor(i.uv.x);
                    if (kn>=500.)
                    {   // a feather: pearl, then gold, and the long ones end in fire that breathes
                        float lg=step(700.,kn), g0=smoothstep(lg>.5?.36:.62,lg>.5?.72:.96,u+(body-.5)*.12), f0=smoothstep(.55,.95,u+(body-.5)*.16)*lg; float shaft=smoothstep(.10,.02,abs(x-.5)); base=lerp(_PlumeA.rgb,_PlumeB.rgb,g0)*(.50+.75*body)*(1+.35*shaft)*lerp(.45,1.,smoothstep(.05,.55,u))*(1-.85*f0); lit=lerp(_PlumeA.rgb,_PlumeB.rgb,g0)*.38*(1-.7*f0); glow=_PlumeC.rgb*f0*(.62+.22*sin(_Time.y*2.6-u*5.+sd*40.)+.35*fine);
                    }
                    float3 hc=base*(.22+.62*sh)+lit*(s1*.85+s2*.18)*(.35+fine)*(.35+.65*sh)+glow; return half4(Mist(hc,i.p),1);
                }
                else if (band==8||band==2) { float f=vn(i.uv.x*float2(60,7)); c*=.92+.14*f; }
                float4 sc=TransformWorldToShadowCoord(i.p); Light l=GetMainLight(sc); l.color=Pale(l.color); float nl=dot(n,l.direction); float wrap=saturate((nl+.35)/1.35); float sh=lerp(.45,1,l.shadowAttenuation);
                float3 spec0=lerp(.05,c,metal); float3 hd=normalize(l.direction+v); float sp=pow(saturate(dot(n,hd)),exp2(3+7*smooth_))*(.4+3*smooth_*smooth_);
                float3 key=normalize(float3(-.35,.85,-.45)); float3 h2=normalize(key+v); float kl=saturate(dot(n,key)*.6+.4); float sp2=pow(saturate(dot(n,h2)),exp2(3+6*smooth_))*(.3+2*smooth_*smooth_);   // moonlight, so its shape reads from every side
                float3 amb=Pale(SampleSH(n))*.8+float3(.14,.15,.18); float3 dif=c*(1-metal*.6);
                float3 col=dif*(amb+l.color*wrap*sh*.8+float3(.66,.72,.86)*kl*.75*_Moon)+spec0*(l.color*sp*sh*wrap+float3(.85,.9,1.)*sp2*_Moon);
                float f=pow(1-saturate(dot(n,v)),3.); col+=_Rim.rgb*f*(.35+.65*saturate(n.y*.6+.5))*(.4+.6*smooth_);
                if (band==3) col+=_Thru.rgb*saturate(-nl)*l.color*c*1.1;
                float3 rf=reflect(-v,n); float3 E=env(rf); float fr=pow(1-saturate(dot(n,v)),4.);
                if (band==0||band==8) { float tn=i.uv.x; float ao=lerp(.25,1.1,smoothstep(.18,.75,tn)); float3 ir=lerp(_SheenA.rgb,_SheenB.rgb,saturate(dot(n,v)*1.4-.2)); col=c*(amb*.7+float3(.66,.72,.86)*kl*.75+l.color*wrap*sh*.5)*ao+E*(.06+.50*fr)*ao*lerp(float3(1,1,1),ir*1.4,.5); if (band==0) col+=_ScaleRim.rgb*smoothstep(.80,.93,tn)*(.18+.55*kl)*(.4+.6*saturate(E.g*2.)); }
                else if (band==1||band==4||band==10||(band==2&&_Full>.5)) { float ao=lerp(.35,1.05,smoothstep(.12,.7,i.uv.x)); float Eg=dot(E,float3(.4,.4,.2)); col=c*(lerp(Eg.xxx*_MetT.rgb,E,.18)*1.8+kl*.60+.16)*ao+_MetR.rgb*fr*.25; }
                else if (band==2) { float gr=vn(float2(i.uv.x*70.,3.)); col=c*(amb+kl*.95+l.color*wrap*sh*.4)*(.80+.30*gr)+E*(.05+.4*fr); }
                if (band==6) { col=em*(.55+.45*saturate(dot(n,v))); }
                else if (band==3) col+=em;
                if (band==2) col+=_Tip.rgb*_Tips*.55*pow(smoothstep(.55,.98,i.uv.x),2.)*(.75+.35*sin(_Time.y*1.7+i.o.x*2.));
                if ((band==0||band==8) && dot(i.w,i.w)==0) { float sm=1-smoothstep(.16,.44,i.uv.x); float pu=pow(.5+.5*sin(i.o.z*1.15+i.o.y*.9+_Time.y*2.4),3.); col+=_Seam.rgb*sm*(.05+.95*pu)*(_Full>.5?1.:.35)*(band==0?1.:.35)*(i.o.z>2.2&&i.o.y>2.9?.30:1.); }
                return half4(Mist(col,i.p),1);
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
            half4 Z(I i):SV_Target { Cut(i.uv); return 0; }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment Z
            #pragma target 3.0
            half4 Z(I i):SV_Target { Cut(i.uv); return 0; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment Z
            #pragma target 3.5
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Z(I i, bool front:SV_IsFrontFace):SV_Target { Cut(i.uv); float3 n=normalize(i.n)*(front?1:-1);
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
