// STARLIT TIDES - how the newcomers' bodies move (StarlitHide and StarlitVeil share it, so skin and fins stay together).
//
// The mesh says which part a vertex belongs to in its colour (SculptMesh.Mask):
//   r  wing: 0 on the body, 1 on a wing (bends along its length, out from the shoulder)
//   g  body wave, or how far along an arm (0 at its root, 1 at its tip)
//   b  where its light may show
//   a  phase, 0..1, so a shoal doesn't beat as one; for an arm, the way it points round the body
// The materials hold the constant part; creatures drive the rest through a property block (BodyMotion).
#ifndef STARLIT_SWIM_INCLUDED
#define STARLIT_SWIM_INCLUDED

#define SWIM_UNIFORMS \
    float4 _Flap;   /* wings: angle at the shoulder (rad), bend per metre, tremble (rad), its speed */ \
    float4 _Wave;   /* body: up and down (m), waves per metre (rad), speed (rad/s), sideways (m) */ \
    float4 _Arms;   /* arms: spread (m), curl (m), stroke phase (rad), length */ \
    float4 _Pose;   /* wings folded back (rad), neck leaning sideways (m), neck reaching forward (m), - */ \
    float4 _Swim;   /* shoulder x, height of the body's axis, where the arms begin (z) or how tightly a fin ripples (rad), its ripple (m) */

void Swim(inout float3 p, inout float3 n, float4 mask, float2 uv, float4 flap, float4 wave, float4 arms, float4 pose, float4 rest)
{
    float t = _Time.y, own = mask.a * 6.2831853;

    if (mask.r > 0.001)
    {
        float side = p.x < 0.0 ? -1.0 : 1.0, x = max(0.0, abs(p.x) - rest.x), z = p.z;
        // Folded back about the shoulder, more toward the tip.
        float f = pose.x * smoothstep(0.0, 0.6, x), cf = cos(f), sf = sin(f);
        float x1 = x * cf + min(0.0, z) * sf * 0.3; z = z * cf - x * sf;
        // The span is an arc: its angle grows evenly from the shoulder out.
        float a0 = flap.x + flap.z * sin(t * flap.w + own), k = flap.y, a = a0 + k * x1;
        float2 c = abs(k) < 0.001 ? float2(cos(a0), sin(a0)) * x1 : float2(sin(a) - sin(a0), cos(a0) - cos(a)) / k;
        float sa = sin(a), ca = cos(a);
        float3 q = float3(side * (rest.x + c.x - sa * p.y), c.y + ca * p.y, z);
        float nx = n.x * side;
        float3 m = float3(side * (nx * ca - n.y * sa), nx * sa + n.y * ca, n.z);
        p = lerp(p, q, mask.r); n = normalize(lerp(n, m, mask.r));
    }

    float g = mask.g;
    if (g > 0.001 && arms.w > 0.0)
    {
        // Arms: spread from the axis, trail in a wave, draw in or stretch.
        p.xy += arms.x * g * float2(cos(own), sin(own));
        float ph = arms.z - g * 4.5;
        p.xy += g * g * arms.y * float2(sin(ph + own), cos(ph * 0.8 + own));
        p.z = rest.z + (p.z - rest.z) * arms.w;
    }
    else if (g > 0.001)
    {
        // The body: a wave that runs from head to tail, each cross-section turning with it.
        float ph = p.z * wave.y + t * wave.z + own;
        float bend = atan(wave.x * g * wave.y * cos(ph)), off = p.y - rest.y, cb = cos(bend), sb = sin(bend);
        p.z -= sb * off;
        p.y = rest.y + cb * off + wave.x * g * sin(ph);
        p.x += wave.w * g * sin(ph * 0.83 + 1.0);
        n = float3(n.x, cb * n.y + sb * n.z, cb * n.z - sb * n.y);
    }

    // A raised neck leans as a whole, most at the head.
    float up = saturate((p.y - 0.5) / 4.2) * (1.0 - g);
    p.xz += pose.yz * (up * up);

    // Loose edges of a fin ripple.
    p += n * (rest.w * uv.y * sin(uv.x * (rest.z > 0.0 ? rest.z : 38.0) - t * 5.0 + own));
}
#endif
