#ifndef ZELDEXILE_LAKE
#define ZELDEXILE_LAKE

// The body of the water around a submerged camera, shared by the full-screen pass, the bubbles and the drifting motes.
float4 _ZxWater;        // x surface height, y depth of the camera (0 = dry), z sunlight that enters (0..1), w night glow
float _ZxOpenSea;       // 1 in the sea, 0 in a lake: bluer, clearer, and no woods around the window of the surface

// Toward the sun after it bends into the water: steep even at dusk.
float3 ZxWaterSun()
{
    float3 s = _ZxSunDir.y > 0.02 ? _ZxSunDir.xyz : float3(0.2, 0.9, 0.1);
    s.xz *= 0.752;
    s.y = sqrt(max(0.05, 1.0 - dot(s.xz, s.xz)));
    return s;
}

// The colour the water itself gives off at a depth, looking along v.
float3 ZxWaterScatter(float deep, float3 v)
{
    float3 near = float3(0.150, 0.520, 0.540), far = float3(0.016, 0.100, 0.235);
    far = lerp(far, float3(0.010, 0.125, 0.330), _ZxOpenSea);
    near = lerp(near, float3(0.095, 0.500, 0.640), _ZxOpenSea);
    float3 c = lerp(far, near, exp(-deep * 0.062));
    c *= 0.80 + 0.34 * saturate(v.y + 0.25);
    float toward = saturate(dot(v, ZxWaterSun()));
    float day = _ZxWater.z;
    // By night the lake keeps a deep blue of its own.
    c *= lerp(_ZxWater.w * float3(0.75, 0.80, 1.25), 1.0, day);
    c += _ZxSunColor.rgb * float3(0.20, 0.34, 0.27) * (day * pow(toward, 6.0) * exp(-deep * 0.05));
    return c;
}

// How much of an object survives a stretch of water.
float3 ZxWaterClear(float dist)
{
    return exp(-dist * lerp(float3(0.062, 0.025, 0.022), float3(0.056, 0.020, 0.015), _ZxOpenSea));
}

// Slope of the ripples over the camera.
float2 ZxWaterSlope(float2 p)
{
    float t = _Time.y;
    float2 g = 0;
    g += float2(0.80, 0.60) * cos(dot(p, float2(0.80, 0.60)) * 1.10 + t * 1.10) * 0.085;
    g += float2(-0.50, 0.87) * cos(dot(p, float2(-0.50, 0.87)) * 1.75 + t * 1.45 + 1.0) * 0.080;
    g += float2(0.17, -0.98) * cos(dot(p, float2(0.17, -0.98)) * 2.9 + t * 1.9 + 2.3) * 0.070;
    g += float2(-0.94, -0.34) * cos(dot(p, float2(-0.94, -0.34)) * 4.6 + t * 2.5 + 4.1) * 0.055;
    float2 q = p * 2.3 + float2(t * 0.35, -t * 0.28);
    g += (float2(ZxNoise(q), ZxNoise(q + 31.7)) - 0.5) * 0.26;
    return g;
}

// One net of light: warped cells whose walls are the bright lines.
float ZxCausticNet(float2 p, float t, float width)
{
    p += 0.62 * float2(sin(p.y * 1.27 + t * 0.91), sin(p.x * 1.13 - t * 1.07));
    p += 0.34 * float2(sin(p.y * 2.31 - t * 1.31 + 1.7), sin(p.x * 2.63 + t * 0.87 + 0.6));
    float wall = abs(sin(p.x) + sin(p.y * 1.09 + 0.5 * sin(p.x * 0.7 + t * 0.4)));
    float lit = width / (width + wall);
    return lit * lit;
}

// Dancing light on the bed. fine: 1 near the surface, less in the deep, where the lines spread and blur.
float ZxCaustics(float2 p, float fine)
{
    float t = _Time.y;
    float width = lerp(0.42, 0.13, fine);
    float a = ZxCausticNet(p * 1.35, t * 0.95, width);
    float b = ZxCausticNet(float2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 1.02 + 9.0, t * 0.8, width * 1.15);
    return min(1.0, a * 0.62 + b * 0.62 + a * b * 1.3) - 0.16;
}

#endif
