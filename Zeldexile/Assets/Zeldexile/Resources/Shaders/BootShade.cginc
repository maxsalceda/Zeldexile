#ifndef ZELDEXILE_BOOT_SHADE
#define ZELDEXILE_BOOT_SHADE

// World metres after the last pose pass. Heel.w fades non-walking modes.
// Ball.w and toe.w hold 1 / squared projected length from the previous point.
float4 _ZxBootHeelL, _ZxBootBallL, _ZxBootToeL;
float4 _ZxBootHeelR, _ZxBootBallR, _ZxBootToeR;

float ZxBootSpan(float3 p, float3 n, float3 start, float4 endPoint, float2 taper)
{
    float3 axis = endPoint.xyz - start;
    float t = saturate(dot(p.xz - start.xz, axis.xz) * endPoint.w);
    float3 delta = start + axis * t - p;

    // Measure the normal gap at this point on the actual receiving surface.
    // A heel can lift while the toe still presses into an uphill path.
    float gap = dot(delta, n);
    float lift = max(0.0, gap - 0.014);
    // The arch is narrower than the heel and ball. Only the rear span
    // widens toward its end, so the forefoot is left rounded.
    float arch = 4.0 * t * (1.0 - t) * max(0.0, taper.x - taper.y);
    float planar = dot(delta.xz, delta.xz) * (lerp(taper.x, taper.y, t) + arch);
    float pressure = 1.0 - smoothstep(0.0, 0.106, lift);
    float contact = (1.0 - smoothstep(0.0012, 0.011, planar)) * pressure;
    // As the foot rises, the narrow core lifts first. A weaker penumbra
    // spreads out for a few more centimetres before disappearing.
    float air = smoothstep(0.0, 0.26, lift);
    float soft = (1.0 - smoothstep(0.0006, 0.036, planar * (1.0 - 0.41 * air))) * (1.0 - air);

    // Keep the contact on path ribbons a few centimetres above the terrain
    // collider. Reject blades of grass and ledges higher than the ankle.
    float receiver = smoothstep(-0.145, -0.060, gap);
    return (0.285 * contact + 0.145 * soft) * receiver;
}

float ZxBootOcclusion(float3 p, float3 n, float4 heel, float4 ball, float4 toe)
{
    float back = ZxBootSpan(p, n, heel.xyz, ball, float2(1.24, 0.92));
    float front = ZxBootSpan(p, n, ball.xyz, toe, float2(0.92, 1.19));
    return max(back, front) * heel.w;
}

// body is the existing broad occlusion multiplier. The two soles contribute
// only their local contact, even when crossing during a turn or landing.
float ZxBootShade(float3 worldPos, float3 normal, float body)
{
    float2 d = worldPos.xz - _ZxPlayerPos.xz;
    float contact = 0.0;
    UNITY_BRANCH
    if (dot(d, d) <= 1.96 && normal.y > 0.25 && _ZxBootHeelL.w > 0.0)
    {
        float left = ZxBootOcclusion(worldPos, normal, _ZxBootHeelL, _ZxBootBallL, _ZxBootToeL);
        float right = ZxBootOcclusion(worldPos, normal, _ZxBootHeelR, _ZxBootBallR, _ZxBootToeR);
        contact = smoothstep(0.25, 0.72, normal.y) * max(left, right);
    }
    return body * (1.0 - contact);
}

#endif
