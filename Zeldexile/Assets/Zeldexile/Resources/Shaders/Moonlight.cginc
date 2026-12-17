#ifndef ZELDEXILE_MOONLIGHT
#define ZELDEXILE_MOONLIGHT

// A stereographic chart of the upper hemisphere. Its scale changes with elevation,
// but it has neither a meridian seam nor a pole where the stars converge.
float3 ZxStarCell(float2 cell)
{
    float3 p = frac(cell.xyx * float3(0.1031, 0.11369, 0.13787));
    p += dot(p, p.yzx + 19.19);
    return frac((p.xxy + p.yzz) * p.zyx);
}

float3 ZxStars(float2 chart, float stretch, float pixel, float density, float fine)
{
    float grid = lerp(38.0, 96.0, fine);
    float2 uv = chart * grid + float2(3.6, 11.8) * fine;
    float2 cell = floor(uv);
    float3 rnd = ZxStarCell(cell + 51.83);
    // Correct the number of stars per solid angle at the centre of each cell.
    float2 center = (cell + 0.5 - float2(3.6, 11.8) * fine) / grid;
    float jacobian = rcp(1.0 + dot(center, center));
    float budget = density * jacobian * jacobian;
    float rank = saturate(1.0 - rnd.z / max(0.001, budget));
    float2 offset = (frac(uv) - 0.5 - (rnd.xy - 0.5) * 0.62) * (stretch / grid);

    // Integrate a small point over the pixel footprint. Subpixel stars get softer
    // as the lens widens, instead of blinking on alternate frames.
    float size = lerp(0.00064 + 0.00093 * rank * rank, 0.00034 + 0.00040 * rank, fine);
    size = min(size, 2.35 * pixel);
    float spread = size * size + 0.55 * pixel * pixel;
    float2 q = offset * rsqrt(spread);
    float r2 = dot(q, q);
    float shape = exp2(-1.69 * r2);
    if (fine < 0.5)
    {
        float2 crossSection = q * q;
        float2 rays = exp2(-3.8 * crossSection - 0.19 * crossSection.yx);
        shape += 0.10 * exp2(-0.26 * r2) + smoothstep(0.79, 1.0, rank) * dot(rays, float2(0.26, 0.20));
    }

    float mag = rank * (0.63 + 0.36 * rank) * lerp(1.0, 0.62, fine);
    float flicker = 1.0 + 0.088 * sin(rnd.y * 39.7 + _Time.y * (0.76 + rnd.x * 1.30));
    float3 tone = lerp(float3(0.51, 0.73, 1.0), float3(0.96, 0.98, 1.0), smoothstep(0.09, 0.48, rnd.x));
    tone = lerp(tone, float3(1.0, 0.74, 0.51), smoothstep(0.71, 0.97, rnd.x));
    return tone * (shape * mag * flicker * size * rsqrt(spread));
}

// A broken lane of dust cuts across the denser band. All patterns are fixed to
// the star chart, independent of the moving weather below.
float3 ZxMilkyWay(float2 chart, float latitude, out float cluster)
{
    cluster = 0;
    if (abs(latitude) > 0.48) return 0;
    float mass = ZxNoise(chart * 7.1 + 5.4);
    float fold = ZxNoise(chart * 17.3 + float2(mass, -mass) * 1.48 + 18.3);
    float2 brush = float2(chart.x + 0.78 * chart.y, chart.y - 0.78 * chart.x);
    float mist = ZxNoise(brush * 38.0 + fold * 1.4);
    float fleck = ZxNoise(brush * 116.0 + 27.81);
    float offset = latitude + (mass - 0.5) * 0.17 + (fold - 0.5) * 0.084 + (mist - 0.5) * 0.024;
    float density = saturate(0.14 + 0.51 * mass + 0.46 * fold + 0.43 * (mist - 0.5) + 0.38 * (fleck - 0.5));
    float lane = offset + 0.029 + (fold - 0.5) * 0.098 + (mist - 0.5) * 0.054 + (fleck - 0.5) * 0.022;
    float dust = 1.0 - (0.28 + 0.56 * mist) * exp2(-760.0 * lane * lane);
    float veil = exp2(-27.0 * offset * offset) * (1.0 - smoothstep(0.33, 0.48, abs(latitude)));
    float silk = exp2(-113.0 * offset * offset);
    cluster = veil * density * dust;
    float3 color = lerp(float3(0.19, 0.57, 0.69), float3(0.73, 0.47, 0.91), smoothstep(0.27, 0.78, mass));
    return color * (cluster * 0.150) + float3(0.15, 0.14, 0.13) * (cluster * silk * density);
}

// The raised lip and shadows of each basin are filtered at the apparent size
// of a pixel on the lunar disc. Only fragments inside the limb pay this cost.
float ZxBasin(float2 p, float radius, float pixel)
{
    float r = length(p);
    float bevel = max(pixel, 0.018);
    float rim = 1.0 - smoothstep(0.0, bevel * 1.6, abs(r - radius));
    float inside = 1.0 - smoothstep(radius - bevel, radius + bevel, r);
    float side = saturate(0.5 + (p.y - p.x) * 0.53 / radius);
    return rim * (0.035 + 0.19 * side) - inside * (0.06 + 0.13 * side);
}

float3 ZxLunarSurface(float2 p, float radial, float pixel, float red)
{
    float z = sqrt(saturate(1.0 - radial * radial));
    float light = dot(float3(p, z), float3(-0.37, 0.38, 0.84));
    float2 globe = p * (1.0 + (1.0 - z) * 0.23);
    float2 grain = float2(ZxNoise(globe * 3.7 + 13.1), ZxNoise(globe * 5.3 - 7.1));
    float detail = ZxNoise(globe * 15.3 + grain);
    float2 uv = globe + (grain - 0.5) * 0.32 + (detail - 0.5) * 0.045;
    float2 west = (uv + float2(0.36, -0.21)) * float2(1.21, 2.0);
    float2 east = (uv - float2(0.29, 0.31)) * float2(1.45, 1.89);
    float2 bay = (uv - float2(-0.44, -0.22)) * float2(1.77, 1.22);
    float basin = min(dot(west, west), min(dot(east, east), dot(bay, bay)));
    float sea = 1.0 - smoothstep(0.13 - pixel, 0.20 + pixel, basin);
    float relief = 0.11 * (detail - 0.5) + 0.105 * (grain.x - 0.5) - 0.21 * sea;
    relief += ZxBasin(p - float2(-0.21, -0.49), 0.124, pixel);
    relief += ZxBasin(p - float2( 0.41, -0.05), 0.116, pixel);
    relief += ZxBasin(p - float2( 0.54,  0.07), 0.053, pixel);
    relief += ZxBasin(p - float2(-0.49,  0.51), 0.092, pixel);
    float close = 1.0 - smoothstep(0.012, 0.05, pixel);
    relief += close * ((ZxNoise(globe * 43.1 + detail) - 0.5) * 0.105
        + ZxBasin(p - float2(0.18, -0.66), 0.043, pixel)
        + ZxBasin(p - float2(-0.76, 0.09), 0.055, pixel));
    float limb = smoothstep(0.90, 1.0, radial);
    float sunlit = smoothstep(-0.19, 0.72, light);
    float3 cold = lerp(float3(0.47, 0.62, 0.84), float3(1.0, 0.982, 0.86), sunlit);
    cold += relief * float3(1.11, 0.91, 0.55) + float3(0.18, 0.21, 0.25) * limb;

    float3 eclipse = lerp(float3(0.42, 0.045, 0.09), float3(1.0, 0.39, 0.11), sunlit);
    eclipse += relief * float3(1.11, 0.72, 0.24) + float3(0.76, 0.35, 0.10) * limb;
    return saturate(lerp(cold, eclipse, red));
}

float3 ZxNightSky(float3 col, float3 d)
{
    float night = saturate(1.0 - _ZxSunDir.w);
    if (night < 0.001) return col;
    float3 dx = ddx(d);
    float3 dy = ddy(d);
    float pixel = max(0.00001, sqrt(max(dot(dx, dx), dot(dy, dy))));
    if (d.y <= -0.015) return col;

    float red = saturate(_ZxSkyTime.y);
    float rain = saturate(_ZxSkyTime.z);
    float haze = smoothstep(0.43, 0.94, _ZxCloudParams.x);
    float clear = (1.0 - 0.64 * haze) * (1.0 - 0.88 * rain);
    float3 moon = -_ZxSunDir.xyz;
    float radius = 0.052 - 0.005 * saturate(moon.y);
    float chord = length(d - moon);
    float radial = chord / radius;
    float altitude = smoothstep(-0.015, 0.074, d.y);
    float light = night * altitude * (1.0 - 0.67 * rain) * (1.0 - 0.35 * haze);

    float visible = night * night * (1.0 - 0.78 * _ZxSkyTime.w) * clear;
    visible *= smoothstep(0.025, 0.22, d.y) * smoothstep(0.98, 2.8, radial);
    UNITY_BRANCH
    if (visible > 0.001)
    {
        float angle = (21.5 - _ZxSkyTime.x) * 0.2617993878;
        float s, c;
        sincos(angle, s, c);
        float2 dome = float2(c * d.x - s * d.z, s * d.x + c * d.z);
        float stretch = 1.0 + d.y;
        float2 uv = dome / stretch;
        float cluster;
        float3 dust = ZxMilkyWay(uv, 0.59 * d.y + 0.8074 * dome.y, cluster);
        float3 stars = ZxStars(uv, stretch, pixel, 0.31, 0.0);
        stars += ZxStars(uv, stretch, pixel, 0.19 + 0.49 * cluster, 1.0);
        col += (stars + dust) * visible * lerp(float3(1,1,1), float3(0.95,0.48,0.53), red);
    }

    // A two-scale aureole, fading into the horizon haze. A fixed axis across
    // the solar orbit keeps the craters upright when the moon crosses zenith.
    float3 tint = lerp(float3(0.45, 0.70, 1.0), float3(1.0, 0.21, 0.065), red);
    float rr = radial * radial;
    col += tint * (0.23 * exp2(-0.65 * rr) + 0.088 * exp2(-0.067 * rr)) * light;
    UNITY_BRANCH
    if (radial < 1.0 + pixel / radius)
    {
        float3 pole = float3(0.5, 0, 0.8660254);
        float3 east = normalize(pole - moon * dot(pole, moon));
        float3 north = cross(moon, east);
        float2 p = float2(dot(d, east), dot(d, north)) / radius;
        float footprint = pixel / radius;
        float disc = 1.0 - smoothstep(1.0 - footprint * 0.70, 1.0 + footprint * 0.70, radial);
        float3 surface = ZxLunarSurface(p, radial, footprint, red);
        col = lerp(col, surface, disc * light);
    }
    return col;
}
#endif
