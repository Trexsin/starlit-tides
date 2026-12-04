// =============================================================================
//  StarlitTides/Fish  -  small glowing schooling fish (drawn instanced by FishSchools)
// -----------------------------------------------------------------------------
//  VERTEX   the body swims: a wave runs from head to tail (about one wave per
//           body length), small at the head and growing toward the tail, as a
//           mackerel or sardine swims. The normals bend with it.
//  FRAGMENT countershading (dark back, pale belly), a mirror-silver flank that
//           flashes the moon and sky as the fish turns (why a school shimmers),
//           and bioluminescence: a glowing lateral line and a row of
//           photophores, brighter when the fish is startled.
//
//  Per instance (_FishData): x = tail-beat phase (rad), y = body-wave amplitude,
//  z = glow / startle flash (0..1+), w = random seed (picks the glow colour).
//  Mesh: head at +Z, tail at -Z, 1 unit long; uv.x = 0 at the nose, 1 at the
//  tail tip; uv.y = 1 on the fins.
//  Opaque, so it shows under the sea through the ocean's refraction.
//  Lives in Resources: FishSchools loads it with Resources.Load.
// =============================================================================
Shader "StarlitTides/Fish"
{
    Properties
    {
        _BackColor   ("Back Colour", Color) = (0.03, 0.09, 0.17, 1)
        _BellyColor  ("Belly Colour", Color) = (0.42, 0.52, 0.62, 1)
        [HDR] _GlowColor  ("Glow Colour", Color) = (0.25, 2.2, 2.8, 1)
        [HDR] _GlowColor2 ("Glow Colour 2", Color) = (2.6, 1.7, 0.45, 1)
        [HDR] _GlowColor3 ("Glow Colour 3", Color) = (2.0, 0.5, 2.6, 1)
        _Swim        ("Body Wave Amplitude", Float) = 0.1
        _Silver      ("Flank Silver", Range(0, 2)) = 0.9
    }

    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BackColor, _BellyColor, _GlowColor, _GlowColor2, _GlowColor3;
            float  _Swim, _Silver;
        CBUFFER_END

        UNITY_INSTANCING_BUFFER_START(FishProps)
            UNITY_DEFINE_INSTANCED_PROP(float4, _FishData)
        UNITY_INSTANCING_BUFFER_END(FishProps)

        // The swimming wave: sideways shift and its slope along the body.
        void SwimBody(inout float3 posOS, inout float3 normalOS, float s, float4 data)
        {
            float amp = data.y * _Swim;
            float k = TWO_PI * 0.95;                     // ~one wave per body length
            float envelope = 0.12 + s * s;               // small at the head, big at the tail
            float arg = data.x - s * k;
            float lateral = amp * envelope * sin(arg);
            // d(lateral)/ds; the body runs toward -Z as s grows, so d/dz = -d/ds
            float dLds = amp * (2.0 * s * sin(arg) - envelope * k * cos(arg));
            posOS.x += lateral;
            normalOS = normalize(float3(normalOS.x, normalOS.y, normalOS.z + normalOS.x * dLds));
        }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "FishForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 bodyOS     : TEXCOORD2;   // rest position on the body (for the glow patterns)
                float3 normalOS   : TEXCOORD3;
                float2 uv         : TEXCOORD4;
                float4 data       : TEXCOORD5;
                float  fog        : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float4 data = UNITY_ACCESS_INSTANCED_PROP(FishProps, _FishData);

                float3 p = IN.positionOS.xyz;
                float3 n = IN.normalOS;
                OUT.bodyOS = p;
                OUT.normalOS = n;
                SwimBody(p, n, IN.uv.x, data);

                OUT.positionWS = TransformObjectToWorld(p);
                OUT.normalWS = TransformObjectToWorldNormal(n);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                OUT.data = data;
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 N = normalize(IN.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float s = IN.uv.x;
                float fin = IN.uv.y;

                // Countershading: dark from above (against the deep), pale from below (against the sky).
                float upness = saturate(IN.normalOS.y * 0.5 + 0.5);
                float3 albedo = lerp(_BellyColor.rgb, _BackColor.rgb, smoothstep(0.35, 0.7, upness));
                albedo = lerp(albedo, _BackColor.rgb * 1.4, fin * 0.6);

                Light light = GetMainLight();
                float diffuse = saturate(dot(N, light.direction)) * 0.8 + 0.2;
                float3 color = albedo * (light.color * diffuse + SampleSH(N) * 0.8);

                // Silver flank: a mirror, so it shows the sky and catches the moon as the fish turns.
                float flank = saturate(abs(IN.normalOS.x) * 1.3) * (1.0 - fin);
                float3 R = reflect(-V, N);
                float3 env = GlossyEnvironmentReflection(R, 0.25, 1.0);
                float glint = pow(saturate(dot(R, light.direction)), 28.0);
                float fresnel = 0.25 + 0.75 * pow(1.0 - saturate(dot(N, V)), 3.0);
                color += (env * fresnel + light.color * glint * 2.5) * flank * _Silver;

                // Bioluminescence: a lateral line and a row of photophores along the belly.
                float4 data = IN.data;
                float3 glowCol = data.w < 0.62 ? _GlowColor.rgb : (data.w < 0.86 ? _GlowColor2.rgb : _GlowColor3.rgb);
                float body = (1.0 - fin) * smoothstep(0.02, 0.12, s) * (1.0 - smoothstep(0.78, 0.92, s));
                float lineY = IN.bodyOS.y - 0.01;
                float lateral = exp(-(lineY * lineY) / 0.0012) * body * saturate(abs(IN.normalOS.x) * 2.0);
                float2 dotCell = float2(frac(s * 13.0) - 0.5, (IN.bodyOS.y + 0.045) * 9.0);
                float photophore = saturate(1.0 - length(dotCell) / 0.42) * body;
                float tailTip = smoothstep(0.9, 1.0, s) * fin;
                float glow = lateral * 1.1 + photophore * 1.4 + tailTip * 0.6 + body * 0.5 + 0.1;   // a soft sheen over the whole body so a school reads from the boat
                color += glowCol * glow * (1.6 + 2.4 * saturate(data.z));   // bright enough to read through the water's tint

                color = MixFog(color, IN.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                float4 data = UNITY_ACCESS_INSTANCED_PROP(FishProps, _FishData);
                float3 p = IN.positionOS.xyz;
                float3 n = IN.normalOS;
                SwimBody(p, n, IN.uv.x, data);
                OUT.positionCS = TransformObjectToHClip(p);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
