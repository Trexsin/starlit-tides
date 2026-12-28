// =============================================================================
//  StarlitTides/AbilityFx  -  the layered light effects of abilities and hits
// -----------------------------------------------------------------------------
//  Additive, drawn on a quad (or a particle, trail or line). The shape is
//  worked out from the UVs, so no textures are needed:
//
//   _Mode 0  DOT     a soft round glow with a hot centre (particles, halos)
//   _Mode 1  RING    a ring at radius _Progress (0..1 of the quad), _Thickness
//                    wide, broken up a little; _Dash > 0 cuts it into dashes
//                    that turn (a target reticle). A faint fill trails inside.
//   _Mode 2  FLARE   a star flare: hot core, four long rays, four short ones
//   _Mode 3  BEAM    a vertical shaft, bright at the bottom (pillars of light)
//   _Mode 4  RIBBON  soft across the V coordinate (trails and lines); the
//                    vertex colour's alpha fades it along its length
//
//  Colour = _Color x vertex colour (particles and trails tint per vertex).
//  Fades where it meets the water (depth), in fog, and near the camera.
//  Lives in Resources: AbilityFx loads it with Resources.Load.
// =============================================================================
Shader "StarlitTides/AbilityFx"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (1, 1, 1, 1)
        _Mode ("Mode", Float) = 0
        _Progress ("Ring Radius", Range(0, 1)) = 0.5
        _Thickness ("Ring Thickness", Range(0.005, 0.5)) = 0.06
        _Dash ("Dashes", Float) = 0
        _Fade ("Fade", Range(0, 1)) = 1
        _Soft ("Water Soft Edge (m)", Range(0.01, 2)) = 0.25
        _Pull ("Drawn in front by (m)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AbilityFx"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Mode, _Progress, _Thickness, _Dash, _Fade, _Soft, _Pull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float  eyeDepth   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                // A halo at the waterline would be cut in a straight line by the sea: test it as if it were nearer.
                if (_Pull > 0.0)
                {
                    float4 nearer = TransformWorldToHClip(posWS + normalize(_WorldSpaceCameraPos - posWS) * _Pull);
                    OUT.positionCS.z = nearer.z / nearer.w * OUT.positionCS.w;
                }
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float Shape(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                int mode = (int)round(_Mode);
                // One result, returned once: early returns trip a false "uninitialized" warning on DirectX.
                float result = (exp(-r * r * 5.0) + exp(-r * r * 40.0) * 0.8) * smoothstep(1.0, 0.75, r);   // DOT (reaches zero at the quad's edge)

                if (mode == 1)
                {
                    float w = max(_Thickness, 0.002);
                    float ring = exp(-pow((r - _Progress) / w, 2.0));
                    float ang = atan2(p.y, p.x);
                    float breakup = 0.78 + 0.22 * sin(ang * 7.0 + _Progress * 9.0) * sin(ang * 3.0 - _Progress * 5.0);
                    if (_Dash > 0.5)
                    {
                        float d = frac((ang / 6.2831853) * _Dash + _Time.y * 0.6);
                        breakup *= smoothstep(0.0, 0.08, d) * smoothstep(0.62, 0.5, d);
                    }
                    float fill = smoothstep(_Progress, 0.0, r) * 0.05 * (1.0 - _Progress);
                    result = (ring * breakup + fill) * smoothstep(1.0, 0.94, r);
                }
                else if (mode == 2)
                {
                    float core = exp(-r * r * 40.0) * 1.4 + exp(-r * 6.0) * 0.12;
                    float2 a = abs(p);
                    float rays = exp(-a.x * 60.0) * pow(saturate(1.0 - a.y), 3.0) + exp(-a.y * 60.0) * pow(saturate(1.0 - a.x), 3.0);
                    float2 q = float2(p.x + p.y, p.x - p.y) * 0.70710678;
                    float2 b = abs(q);
                    float rays2 = exp(-b.x * 80.0) * pow(saturate(1.0 - b.y * 1.8), 3.0) + exp(-b.y * 80.0) * pow(saturate(1.0 - b.x * 1.8), 3.0);
                    result = core + rays * 0.9 + rays2 * 0.45;
                }
                else if (mode == 3)
                {
                    float across = exp(-p.x * p.x * 9.0);
                    float up = saturate(uv.y);
                    result = across * pow(1.0 - up, 1.6) * smoothstep(0.0, 0.08, up + 0.02);
                }
                else if (mode == 4)
                {
                    result = exp(-p.y * p.y * 4.0) + exp(-p.y * p.y * 30.0) * 0.8;
                }
                return result;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float shape = Shape(IN.uv);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float soft = saturate((sceneEye - IN.eyeDepth) / _Soft);
                float nearFade = saturate((IN.eyeDepth - 0.3) / 1.0);

                float k = shape * soft * nearFade * _Fade * IN.color.a;
                float3 col = _Color.rgb * IN.color.rgb * k * ComputeFogIntensity(IN.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
