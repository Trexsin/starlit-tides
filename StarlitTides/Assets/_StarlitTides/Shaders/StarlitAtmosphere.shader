// STARLIT TIDES - Atmosphere (full-screen pass, before post-processing)
//
// The "air" of the scene: what makes distance feel like distance.
//   1. HEIGHT FOG: thick in a layer of sea mist, thinning with altitude. It is
//      integrated analytically along each view ray (exponential height fog), so
//      far water and the coast melt into haze while the sky stays clear.
//   2. MOON SCATTERING: the haze is brighter looking toward the moon (forward
//      "Mie" scattering), so the whole bay glows silver around it.
//   3. GOD RAYS: a screen-space radial blur of the bright sky toward the moon.
//      Clouds and the coastline cut the light into shafts.
// Driven by globals from SkyController (_Atmo*), so storms thicken the air and
// the intro sunset tints it.
//
// Pass 1 is what the game draws: the fog blended straight onto the picture (no
// copy): it outputs (fog colour * fog + god rays, 1 - fog) and Blend One SrcAlpha
// turns that into lerp(picture, fog colour, fog) + god rays.
// The god rays are soft by nature, so they are worked out at half resolution
// (a quarter of the pixels) in two small passes and added by pass 1:
//   pass 2 BRIGHT: how much brighter than the threshold the sky is, half size
//   pass 3 RAYS:   the march toward the moon over that small texture
// That is 1 texture read per step on a quarter of the pixels, where the old
// full-resolution march read the picture and the depth at every step.
// Pass 0 (the old full-resolution version) is kept for the diagnostics'
// comparison with URP's stock full-screen pass.

Shader "Hidden/StarlitTides/Atmosphere"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _AtmoColor;        // haze colour (lit by the sky)
        float4 _AtmoMoonColor;    // scattered moonlight colour
        float4 _AtmoParams;       // x density, y height falloff, z start distance, w max fog
        float4 _AtmoRayParams;    // x ray strength, y brightness threshold, z decay, w enabled (0/1)
        float  _AtmoBaseHeight;
        float3 _MoonDirection;    // set by SkyController
        TEXTURE2D_X(_StarlitGodRays);   // half-res god-ray light (pass 3), read by pass 1

        // Rays this frame? (StarlitFullScreenFeature makes the same test.)
        bool RaysOn() { return _AtmoRayParams.w > 0.5 && _AtmoRayParams.x > 0.0; }

        bool IsSky(float rawDepth)
        {
        #if UNITY_REVERSED_Z
            return rawDepth < 0.000001;
        #else
            return rawDepth > 0.999999;
        #endif
        }

        // The view ray through this pixel and how much haze lies along it.
        struct AtmoSample { float3 camPos; float3 rd; float fog; float3 fogCol; float3 moonDir; };

        AtmoSample SampleAtmosphere(float2 uv)
        {
            AtmoSample a;
            float rawDepth = SampleSceneDepth(uv);
            bool sky = IsSky(rawDepth);
        #if !UNITY_REVERSED_Z
            rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
        #endif
            float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
            float3 camPos = _WorldSpaceCameraPos;
            float3 ray = posWS - camPos;
            float dist = length(ray);
            float3 rd = ray / max(dist, 1e-4);
            if (sky) dist = 1600.0;
            // The sea draws after the depth texture is made, so here the depth is whatever lies under
            // the water. The haze is measured to the sea surface instead: otherwise the submerged part
            // of every rock, buoy and log got a different amount of haze from the water around it and
            // showed through the sea as a hard-edged patch, like an outline around each obstacle.
            if (rd.y < -1e-4) dist = min(dist, (_AtmoBaseHeight - camPos.y) / rd.y);

            // ---- exponential height fog, integrated along the ray ----
            float density = _AtmoParams.x, falloff = _AtmoParams.y;
            float h0 = camPos.y - _AtmoBaseHeight;
            float dy = rd.y * dist;
            float kdy = falloff * dy;
            float heightTerm = abs(kdy) > 1e-4 ? (1.0 - exp(-kdy)) / kdy : 1.0;
            float fogInt = density * exp(-falloff * h0) * dist * heightTerm;
            float fog = 1.0 - exp(-fogInt);
            fog *= smoothstep(_AtmoParams.z, _AtmoParams.z + 35.0, dist);   // keep the play area crisp
            fog = min(fog, _AtmoParams.w);

            // ---- forward scattering toward the moon ----
            float3 moonDir = normalize(_MoonDirection);
            float mu = saturate(dot(rd, moonDir));
            float mie = pow(mu, 8.0) * 0.55 + pow(mu, 60.0) * 1.4;

            a.camPos = camPos;
            a.rd = rd;
            a.fog = fog;
            a.fogCol = _AtmoColor.rgb + _AtmoMoonColor.rgb * mie;
            a.moonDir = moonDir;
            return a;
        }
        ENDHLSL

        // Pass 0: fog and god rays, reading a copy of the picture.
        Pass
        {
            Name "StarlitAtmosphere"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                if (_AtmoParams.x <= 0.0) return half4(col, 1);

                AtmoSample a = SampleAtmosphere(uv);
                float3 camPos = a.camPos;
                float3 moonDir = a.moonDir;
                col = lerp(col, a.fogCol, a.fog);

                // ---- god rays: march toward the moon on screen, gathering bright sky ----
                if (_AtmoRayParams.w > 0.5)
                {
                    float3 moonPos = camPos + moonDir * 1000.0;
                    float4 moonCS = TransformWorldToHClip(moonPos);
                    if (moonCS.w > 0.0)
                    {
                        float2 moonUV = ComputeNormalizedDeviceCoordinates(moonPos, UNITY_MATRIX_VP);
                        const int STEPS = 16;   // the gathered light decays fast, so 16 steps is enough
                        float2 delta = (moonUV - uv) / STEPS;
                        float2 suv = uv;
                        float decay = 1.0, light = 0.0;
                        [loop] for (int i = 0; i < STEPS; i++)
                        {
                            suv += delta;
                            if (any(suv < 0.0) || any(suv > 1.0)) break;
                            float d = SampleSceneDepth(suv);
                            if (IsSky(d))
                            {
                                float l = Luminance(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv, 0).rgb);   // explicit mip: no screen-space derivatives inside the loop (undefined on DirectX)
                                light += max(l - _AtmoRayParams.y, 0.0) * decay;
                            }
                            decay *= _AtmoRayParams.z;
                        }
                        light /= STEPS;
                        float onScreen = saturate(1.2 - length(moonUV - 0.5) * 1.1);
                        col += _AtmoMoonColor.rgb * light * _AtmoRayParams.x * onScreen;
                    }
                }
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Pass 1: fog only, blended onto the picture (no copy).
        Pass
        {
            Name "StarlitAtmosphereFog"
            Blend One SrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragFog

            float4 FragFog(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                AtmoSample a = SampleAtmosphere(input.texcoord);
                float3 add = a.fogCol * a.fog;
                if (RaysOn())
                {
                    float rays = SAMPLE_TEXTURE2D_X_LOD(_StarlitGodRays, sampler_LinearClamp, input.texcoord, 0).r;
                    add += _AtmoMoonColor.rgb * rays * _AtmoRayParams.x;
                }
                return float4(add, 1.0 - a.fog);
            }
            ENDHLSL
        }

        // Pass 2: the bright sky at half size (what the god rays gather).
        Pass
        {
            Name "StarlitGodRaysBright"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBright

            half4 FragBright(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (!IsSky(SampleSceneDepth(uv))) return 0;
                // Bilinear at a half-size pixel's centre = the average of the 2 x 2 full-size pixels.
                half3 col = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                return max(Luminance(col) - _AtmoRayParams.y, 0.0);
            }
            ENDHLSL
        }

        // Pass 3: the god rays at half size, marching toward the moon over pass 2.
        Pass
        {
            Name "StarlitGodRays"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragRays

            half4 FragRays(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 moonPos = _WorldSpaceCameraPos + normalize(_MoonDirection) * 1000.0;
                if (TransformWorldToHClip(moonPos).w <= 0.0) return 0;
                float2 moonUV = ComputeNormalizedDeviceCoordinates(moonPos, UNITY_MATRIX_VP);
                const int STEPS = 16;   // the gathered light decays fast, so 16 steps is enough
                float2 delta = (moonUV - uv) / STEPS;
                float2 suv = uv;
                float decay = 1.0, light = 0.0;
                [loop] for (int i = 0; i < STEPS; i++)
                {
                    suv += delta;
                    if (any(suv < 0.0) || any(suv > 1.0)) break;
                    light += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv, 0).r * decay;
                    decay *= _AtmoRayParams.z;
                }
                light /= STEPS;
                float onScreen = saturate(1.2 - length(moonUV - 0.5) * 1.1);
                return light * onScreen;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
