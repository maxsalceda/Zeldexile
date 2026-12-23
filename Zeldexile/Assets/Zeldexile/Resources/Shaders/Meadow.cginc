#ifndef ZELDEXILE_MEADOW
#define ZELDEXILE_MEADOW

// The soil of the open world, painted over the colour of its corners (own): shared by the ground and by the
// turf that creeps over the lips of the cave, so nobody sees where one mesh ends and the other begins.
float3 ZxMeadow(float3 w, float3 n, float3 own, float2 uv, float footprint, float patch, float warm)
{
    float3 soil = own.rgb * patch;
    float turf = smoothstep(0.015, 0.14, own.g - own.r);
    soil *= lerp(float3(0.96, 0.94, 1.06), lerp(float3(0.70, 0.92, 1.36),
                 float3(1.05, 1.01, 0.98), warm), turf);

    // Cross-grain brush strokes break up bare turf. Use pixel footprint to suppress
    // tiny shapes before they start shimmering on distant, edge-on slopes.
    float dust = ZxNoise(uv * float2(2.4, 6.2));
    float paint = smoothstep(0.35, 0.68, dust) - 0.5;
    soil *= 1.0 + paint * 0.085 * (1.0 - smoothstep(0.04, 0.16, footprint));

    // Turf: tussocks and the shaded gaps between them at two scales, so a meadow or a hillside
    // reads as grass between the blades and far beyond their reach, not as a painted sheet.
    float upward = saturate(n.y);
    float fine = 1.0 - smoothstep(0.05, 0.15, footprint);
    float tussock = ZxNoise(uv * 0.83 + 3.7) * 0.6
                  + lerp(0.5, ZxNoise(uv * float2(2.9, 2.3) - 1.9), fine) * 0.4;
    float clumps = smoothstep(0.27, 0.73, tussock);
    float sward = turf * (1.0 - smoothstep(0.2, 0.55, footprint));
    soil *= lerp(1.0, lerp(0.82, 1.08, clumps), sward);
    // Close up, short leaf strokes and the shade between them, combed one way by the wind.
    UNITY_BRANCH
    if (fine > 0.0)
    {
        float2 comb = float2(uv.x * 7.3 + uv.y * 1.9, uv.y * 2.1 - uv.x * 0.6);
        float leaf = ZxNoise(comb + tussock * 1.3);
        soil *= 1.0 + (smoothstep(0.38, 0.7, leaf) - 0.5) * 0.12 * fine * turf;
    }
#ifdef ZX_MATTER
    // At one's feet, every blade of the trodden turf: two mats lying across each other, brighter at the tips.
    float2 matA = uv * 0.74, matB = float2(uv.x * 0.41 - uv.y * 0.93, uv.x * 0.93 + uv.y * 0.41) * 0.47;
    float2 ax = ddx(matA), ay = ddy(matA), bx = ddx(matB), by = ddy(matB);
    float feet = (1.0 - smoothstep(7.0, 19.0, distance(w, _WorldSpaceCameraPos))) * turf * smoothstep(0.45, 0.75, upward);
    UNITY_BRANCH
    if (feet > 0.0)
    {
        float blades = lerp(ZxShadeOf(matA, ZX_STRAW, ax, ay), ZxShadeOf(matB, ZX_STRAW, bx, by), clumps);
        soil *= lerp(1.0, clamp(0.10 + 0.90 * blades, 0.45, 1.5), 0.62 * feet);
        soil = lerp(soil, soil * float3(1.12, 1.03, 0.72), feet * 0.55 * smoothstep(1.05, 1.45, blades));
    }
#endif

    // Hillsides: grazing steps follow the contour lines (a darker riser under each pale tread),
    // broken into short runs. Sunny steep turf dries to straw at the tops of the tussocks.
    float hill = turf * smoothstep(0.97, 0.8, upward);
    float contour = w.y * 1.3 + ZxNoise(uv * 0.19) * 1.7 + tussock * 0.42;
    float lineBlur = fwidth(contour);
    float tread = frac(contour);
    float riser = smoothstep(0.6, 0.84 + lineBlur, tread) * (1.0 - smoothstep(0.9, 0.99, tread));
    float lipLine = 1.0 - smoothstep(0.0, 0.09 + lineBlur, tread);
    float runs = smoothstep(0.36, 0.62, ZxNoise(uv * 0.31 + 5.1)) * (1.0 - smoothstep(0.25, 0.6, lineBlur));
    soil *= 1.0 + (0.055 * lipLine - 0.1 * riser) * hill * runs;
    float straw = smoothstep(0.55, 0.85, tussock + warm * 0.2) * hill;
    soil = lerp(soil, soil * float3(1.1, 1.03, 0.76), straw * 0.45);

    // Small limestone chips set into packed earth. Vary the shape, scatter and
    // brightness by cell, keeping the dark lower lip registered to each chip.
    float dirt = smoothstep(0.012, 0.13, own.r - own.g);
    float detail = dirt * (1.0 - smoothstep(0.012, 0.058, footprint));
    if (detail > 0.0)
    {
        float2 tile = uv * 3.25;
        float seed = ZxHash(floor(tile));
        float2 offset = frac(seed * float2(63.17, 12.91)) - 0.5;
        float2 p = frac(tile) - 0.5 - offset * 0.48;
        p.x += p.y * offset.y;
        p.y *= 1.2 + offset.x;
        float radius = 0.055 + 0.145 * frac(seed * 48.5);
        float edge = max(0.012, footprint * 1.7);
        float chip = 1.0 - smoothstep(radius - edge, radius + edge, length(p));
        float value = lerp(-0.27, 0.21, smoothstep(-radius, -radius * 0.3, p.y));
        soil *= 1.0 + value * chip * detail * smoothstep(0.42, 0.64, seed + paint * 0.45);
    }
    return soil;
}

#endif
