// =============================================================================
//  STARLIT TIDES - Jellyfish (moon jelly and lion's mane)
// -----------------------------------------------------------------------------
//  Draws the bodies JellyModel.cs builds: a two-layer translucent bell (outer
//  exumbrella, inner subumbrella), tentacles and frilly oral arms.
//
//  SWIMMING, as real jellies do it (they "row"): the bell contracts quickly
//  (the first 30% of each cycle, the jet), then relaxes slowly and elastically.
//  The contraction runs from the top of the bell out to the margin, and the
//  tentacles and arms follow it late, more toward their tips, so they bunch on
//  the jet and stream back out as the bell relaxes. Over that, a slow current
//  sways each strand on its own clock, and when the jelly swims they trail
//  behind it (_Trail).
//
//  The cycle comes from Jellyfish.cs (_Driven = 1, _Cycle) so the body's push
//  and lift match the bell exactly; without it (a prefab preview) it runs on
//  _Time. (Old version: the phase came from a hash of the world position, which
//  changed every frame as the jelly moved: the bell twitched at random.)
//
//  Tentacles are widened to face the camera here, never thinner than a pixel
//  (thinner ones fade instead), so they don't flicker.
//
//  Mesh: uv0 = (part, along) with part 0 outer bell, 1 tentacle, 2 oral arm,
//  3 inner bell; uv1 = (side, half width, seed, root radius / arm edge).
//  Output is premultiplied alpha.
// =============================================================================
Shader "StarlitTides/JellyBell"
{
    Properties
    {
        _BodyColor ("Body (rgb) and Opacity (a)", Color) = (0.78, 0.74, 1.0, 0.3)
        [HDR] _GonadColor ("Gonads / Oral Arms Glow", Color) = (2.4, 0.55, 1.8, 1)
        [HDR] _RimColor ("Rim Lights", Color) = (1.8, 0.8, 2.6, 1)
        [HDR] _TentacleColor ("Tentacles", Color) = (1.2, 0.6, 1.6, 1)
        _PulseSpeed ("Pulse Speed (rad/s)", Float) = 1.6
        _PulseAmount ("Pulse Amount", Range(0, 0.4)) = 0.16
        _SwayAmount ("Tentacle Sway", Range(0, 0.6)) = 0.22
        _GonadRadius ("Clover Distance From Centre", Range(0, 0.8)) = 0.36
        _GonadSize ("Clover Ring Size", Range(0.05, 0.4)) = 0.17
        _Lobes ("Rim Spots", Float) = 32
        _Lobed ("Lion's Mane Markings", Range(0, 1)) = 0
        _Lift ("Bell Lift Per Pulse (object units)", Float) = 0.04
        [HideInInspector] _Driven ("Cycle From Script", Float) = 0
        [HideInInspector] _Cycle ("Cycle", Float) = 0
        [HideInInspector] _Phase ("Phase", Float) = 0
        [HideInInspector] _Trail ("Trail (object space)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Warm ("Warning Glow", Range(0, 1)) = 0
        [HideInInspector] _Dim ("Dimmed", Range(0, 1)) = 0
        [HideInInspector] _Flash ("Flash", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "JellyBell"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BodyColor, _GonadColor, _RimColor, _TentacleColor, _Trail;
                float _PulseSpeed, _PulseAmount, _SwayAmount, _GonadRadius, _GonadSize, _Lobes, _Lobed, _Lift;
                float _Driven, _Cycle, _Phase, _Warm, _Dim, _Flash;
            CBUFFER_END

            #define CONTRACT 0.3

            // Same as JellyModel.Pulse: 0 relaxed .. 1 contracted.
            float Pulse(float c)
            {
                c = frac(c);
                if (c < CONTRACT) { float x = c / CONTRACT; return x * x * (3.0 - 2.0 * x); }
                float r = (c - CONTRACT) / (1.0 - CONTRACT);
                return (exp(-4.0 * r) - 0.0183156) / (1.0 - 0.0183156);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float4 uv1        : TEXCOORD4;
                float  pulse      : TEXCOORD5;   // the local contraction, 0..1
                float  cover      : TEXCOORD6;   // strands thinner than a pixel: their coverage
                float  fogFactor  : TEXCOORD7;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float cycle = _Driven > 0.5 ? _Cycle : _Time.y * _PulseSpeed / 6.2831853 + _Phase;
                float3 p = IN.positionOS.xyz;
                float part = IN.uv.x;
                float along = saturate(IN.uv.y);
                float cover = 1.0;
                float localPulse;

                if (part < 0.5 || part > 2.5)
                {
                    // ---- bell: the contraction runs from the top out to the margin ----
                    localPulse = Pulse(cycle - along * 0.08);
                    float squeeze = localPulse * _PulseAmount;
                    float reach = pow(along, 1.5);
                    p.xz *= 1.0 - squeeze * (0.15 + 1.1 * reach);
                    // Taller as it narrows; the margin pulls down and in (the stroke).
                    p.y += squeeze * (0.35 * p.y + 0.05) - squeeze * reach * 0.12;
                }
                else
                {
                    // ---- tentacles and oral arms: they follow the bell late ----
                    bool arm = part > 1.5;
                    float lag = arm ? 0.22 : 0.32;
                    float rootRadius = arm ? 0.1 : IN.uv1.w;
                    float bellNow = Pulse(cycle - 0.08);
                    localPulse = Pulse(cycle - 0.08 - along * lag);
                    float squeeze = localPulse * _PulseAmount;
                    // Pulled in with the margin they hang from, a little less toward the tips.
                    p.xz *= 1.0 - squeeze * (0.15 + 1.1 * pow(rootRadius, 1.5)) * (1.0 - 0.45 * along);
                    // The bell lifts on each stroke: the tips lag behind it.
                    float depth = max(0.0, -p.y + 0.05);
                    p.y -= (bellNow - localPulse) * _Lift * along * 1.6;
                    // Slow current: each strand sways on its own clock, more toward its tip.
                    float seed = IN.uv1.z * 6.2831853;
                    float t = _Time.y;
                    float wave = t * (arm ? 0.55 : 0.8) + seed - along * 3.0;
                    float sway = _SwayAmount * depth * (arm ? 0.35 : 0.55) * along;
                    p.x += (sin(wave) + 0.4 * sin(wave * 2.3 + seed)) * sway;
                    p.z += (cos(wave * 0.83 + 1.3) + 0.4 * cos(wave * 1.9 - seed)) * sway;
                    // Swimming: everything that hangs trails out behind.
                    p.xz += _Trail.xz * depth * along * (arm ? 0.6 : 1.0);
                    p.y += _Trail.y * depth * along * 0.5;
                }

                float3 posWS = TransformObjectToWorld(p);
                if (part > 0.5 && part < 1.5)
                {
                    // Tentacle: widen the centre line across the view, at least ~a pixel wide.
                    float3 down = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, -1, 0)));
                    float3 V = normalize(GetWorldSpaceViewDir(posWS));
                    float3 side = cross(down, V);
                    side = dot(side, side) > 1e-6 ? normalize(side) : normalize(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0)));
                    float scale = length(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0)));
                    float halfW = IN.uv1.y * scale;
                    float viewDepth = max(-mul(UNITY_MATRIX_V, float4(posWS, 1.0)).z, 0.01);
                    float pixel = viewDepth * 2.0 / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1]));
                    float minHalf = pixel * 0.75;
                    float w = max(halfW, minHalf);
                    cover = saturate(halfW / w);
                    posWS += side * (IN.uv1.x * w);
                }

                OUT.positionOS = IN.positionOS.xyz;
                OUT.uv = IN.uv;
                OUT.uv1 = IN.uv1;
                OUT.positionWS = posWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.pulse = localPulse;
                OUT.cover = cover;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float fresnel = pow(saturate(1.0 - abs(dot(N, V))), 2.2);
                float part = IN.uv.x;
                float along = saturate(IN.uv.y);
                float angle = atan2(IN.positionOS.z, IN.positionOS.x);
                float2 q = float2(cos(angle), sin(angle)) * along;   // flat map of the bell, margin = 1
                float pulse = IN.pulse;

                float alpha;
                float3 glow;
                if (part < 0.5)
                {
                    // ---- outer bell (exumbrella): clear in the middle, milky toward the edge ----
                    // Moon jelly: four horseshoe gonads (the clover), each open toward the centre.
                    float clover = 0.0;
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        float ca = 0.7854 + k * 1.5708;
                        float2 c = float2(cos(ca), sin(ca)) * _GonadRadius;
                        float2 d = q - c;
                        float ring = 1.0 - saturate(abs(length(d) - _GonadSize) / (_GonadSize * 0.38));
                        float open = saturate(0.6 + dot(normalize(d + 1e-5), normalize(c)) * 0.8);
                        clover += ring * ring * open;
                    }
                    clover *= 1.0 - _Lobed;
                    // Radial canals (moon jelly: 16 fine ones; lion's mane: dark-edged streaks, 8 strong + 24 faint).
                    float canals = pow(0.5 + 0.5 * cos(angle * 16.0), 24.0) * smoothstep(0.15, 0.9, along);
                    float streaks = pow(0.5 + 0.5 * cos(angle * 8.0), 10.0) * 0.8 + pow(0.5 + 0.5 * cos(angle * 32.0), 6.0) * 0.35;
                    streaks *= smoothstep(0.1, 0.6, along) * _Lobed;
                    // Margin: a band of spots, brighter on the stroke, with a slow wave of light running round.
                    float band = smoothstep(0.82, 0.96, along);
                    float spots = pow(0.5 + 0.5 * cos(angle * _Lobes), 6.0);
                    float runner = 0.4 + 0.6 * pow(0.5 + 0.5 * sin(angle - _Time.y * 1.6 + _Phase * 6.28), 4.0);
                    // Lion's mane: a glowing crown in the middle where the gonads show through.
                    float crown = _Lobed * (1.0 - smoothstep(0.0, 0.45, along)) * 0.55;

                    alpha = _BodyColor.a * (0.3 + 0.6 * smoothstep(0.2, 1.0, along) + 0.9 * fresnel);
                    glow = _GonadColor.rgb * (clover * (0.75 + 0.45 * pulse) + crown + streaks * 0.35)
                         + _RimColor.rgb * (band * (0.25 + 0.65 * spots * runner) * (0.7 + 0.8 * pulse) + fresnel * 0.2 + canals * 0.08 * (1.0 - _Lobed));
                    alpha = saturate(alpha + clover * 0.22 + streaks * 0.1);
                }
                else if (part > 2.5)
                {
                    // ---- inner bell (subumbrella), seen through the outer one: rings of swimming muscle ----
                    float muscle = pow(0.5 + 0.5 * cos(along * 46.0), 6.0) * smoothstep(0.45, 0.9, along) * (1.0 - smoothstep(0.96, 1.0, along));
                    alpha = _BodyColor.a * (0.22 + 0.5 * fresnel);
                    glow = _RimColor.rgb * muscle * (0.06 + 0.22 * pulse) + _GonadColor.rgb * (1.0 - smoothstep(0.1, 0.5, along)) * 0.12;
                }
                else if (part < 1.5)
                {
                    // ---- tentacles: fine threads, beaded with stinging cells, fading out ----
                    float side = IN.uv1.x;
                    float soft = 1.0 - side * side;
                    float fade = 1.0 - pow(along, 1.6);
                    float beads = pow(0.5 + 0.5 * sin(along * 70.0 + IN.uv1.z * 40.0), 10.0);
                    alpha = (0.55 * fade) * soft * IN.cover;
                    glow = _TentacleColor.rgb * (0.35 + 0.5 * (1.0 - along) + beads * 0.7) * fade * soft * IN.cover;
                }
                else
                {
                    // ---- oral arms: folded curtains, their frilled edges lit ----
                    float edge = IN.uv1.w;
                    float fade = 1.0 - along * 0.7;
                    alpha = (0.2 + 0.3 * edge * edge + 0.3 * fresnel) * fade;
                    glow = (_GonadColor.rgb * (0.1 + 0.45 * pow(edge, 3.0)) + _TentacleColor.rgb * 0.05) * fade;
                }

                // Before a sting the jelly glows hot; stunned, it dims; the boss flashes when she calls.
                float3 warm = float3(4.5, 1.4, 0.35) * (0.3 + dot(glow, float3(0.2126, 0.7152, 0.0722)));
                glow = lerp(glow, warm, _Warm * 0.8) * (1.0 + _Warm * 0.8 + _Flash);
                glow *= 1.0 - 0.75 * _Dim;
                alpha *= 1.0 - 0.4 * _Dim;

                float3 col = _BodyColor.rgb * alpha * 0.5 + glow;
                // Fog toward the fog colour (premultiplied). MixFogColor leaves it alone when fog is off.
                col = MixFogColor(col, unity_FogColor.rgb * alpha, IN.fogFactor);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
