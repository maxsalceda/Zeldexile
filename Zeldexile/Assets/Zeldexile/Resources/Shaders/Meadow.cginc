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
    float paint = 0.0;
    UNITY_BRANCH
    if (footprint < 0.16) paint = smoothstep(0.35, 0.68, ZxNoise(uv * float2(2.4, 6.2))) - 0.5;
    soil *= 1.0 + paint * 0.085 * (1.0 - smoothstep(0.04, 0.16, footprint));

    // Turf: tussocks and the shaded gaps between them at two scales, so a meadow or a hillside
    // reads as grass between the blades and far beyond their reach, not as a painted sheet.
    float upward = saturate(n.y);
    float fine = 1.0 - smoothstep(0.05, 0.15, footprint);
    float tuft = 0.5;
    UNITY_BRANCH
    if (fine > 0.0) tuft = lerp(0.5, ZxNoise(uv * float2(2.9, 2.3) - 1.9), fine);
    float tussock = ZxNoise(uv * 0.83 + 3.7) * 0.6 + tuft * 0.4;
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
    float runs = 0.0;
    UNITY_BRANCH
    if (hill > 0.0 && lineBlur < 0.6) runs = smoothstep(0.36, 0.62, ZxNoise(uv * 0.31 + 5.1)) * (1.0 - smoothstep(0.25, 0.6, lineBlur));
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

#ifdef ZX_MATTER
// The sand of the sea. sandy: how much of the ground is sand (minus the alpha of the corners). The colours of the corners
// are too far apart for the ragged line between sand and turf, so it is drawn here, from the two pure colours.
static const float3 ZX_SAND = float3(0.94, 0.87, 0.69);
static const float3 ZX_DUNE_TURF = float3(0.52, 0.62, 0.29);

// The turf there would be without the sand, for ZxMeadow.
float3 ZxDuneTurf(float3 own, float sandy)
{
    return own * ZX_DUNE_TURF / lerp(ZX_DUNE_TURF, ZX_SAND, sandy);
}

// level: metres above the water. Leaves the relief of the sand in zxLean. Every layer fades before it could shimmer.
float3 ZxSand(float3 w, float3 own, float sandy, float footprint, float level, float3 soil, out float cover)
{
    float2 p = w.xz;
    float broad = ZxNoise(p * 0.13 + 4.1), patches = ZxNoise(p * 0.41 + 11.7);
    float close = 1.0 - smoothstep(0.02, 0.09, footprint);
    // Tongues of sand between the tufts, crumbling into grains and islands at one's feet.
    float torn = broad * 0.30 + patches * 0.34 + ZxNoise(p * 1.7 + 2.3) * 0.24 + lerp(0.5, ZxNoise(p * 7.3), close) * 0.12;
    float edge = lerp(0.24, 0.07, close);
    cover = smoothstep(0.5 - edge, 0.5 + edge, sandy + (torn - 0.5) * 1.05 * smoothstep(0.0, 0.12, sandy) * smoothstep(1.0, 0.86, sandy));

    float3 sand = ZX_SAND * clamp(own / lerp(ZX_DUNE_TURF, ZX_SAND, sandy), 0.45, 1.12);
    sand *= lerp(float3(0.93, 0.935, 0.95), float3(1.05, 1.035, 1.0), smoothstep(0.25, 0.75, broad * 0.6 + patches * 0.4));
    float dry = smoothstep(0.55, 1.05, level + (patches - 0.5) * 0.3);
    float2 lean = 0.0;

    // Soft swells and hollows left by feet and wind.
    float far = 1.0 - smoothstep(0.08, 0.32, footprint);
    UNITY_BRANCH
    if (far > 0.0)
    {
        float2 q = p * 0.95;
        float at = ZxNoise(q);
        lean += float2(at - ZxNoise(q + float2(0.22, 0)), at - ZxNoise(q + float2(0, 0.22))) * 0.85 * far * lerp(0.35, 1.0, dry) * lerp(0.22, 1.0, smoothstep(0.08, 0.5, _WorldSpaceLightPos0.y));
        sand *= 1.0 + (at - 0.5) * 0.05 * far;
    }

    // Ripples of the wind: long crests that wander, fork and die out, only on dry sand.
    float ripple = 1.0 - smoothstep(0.016, 0.050, footprint);
    UNITY_BRANCH
    if (ripple > 0.0)
    {
        float2 side = float2(0.83, 0.56);
        // The wind turns round every hump: the crests wind over metres and each one waves on its own.
        float bend = ZxNoise(p * 0.17 + 7.0) * 4.6 + ZxNoise(p * 0.52 + 1.9) * 1.15 + ZxNoise(p * float2(1.5, 2.1)) * 0.20;
        float phase = (dot(p, side) + bend) * 23.0;
        float broken = smoothstep(0.30, 0.62, ZxNoise(p * float2(1.05, 0.8) + 33.0));
        float wave = sin(phase) + 0.32 * sin(phase * 2.0 + 0.9);
        float slope = cos(phase) + 0.64 * cos(phase * 2.0 + 0.9);
        float field = smoothstep(0.36, 0.62, ZxNoise(p * 0.19 + 21.0) * 0.75 + patches * 0.25) * broken * ripple * smoothstep(0.95, 1.6, level + (patches - 0.5) * 0.5);
        lean -= side * slope * 0.15 * field;
        sand *= 1.0 + wave * 0.02 * field;
    }

    // Lines of the last tides, thin arcs that follow the level.
    float shore = smoothstep(0.10, 0.24, level) * (1.0 - smoothstep(0.80, 1.0, level));
    UNITY_BRANCH
    if (shore > 0.0)
    {
        float reach = level + (ZxNoise(p * 0.33 + 3.0) - 0.5) * 0.24 + (ZxNoise(p * 1.4) - 0.5) * 0.05;
        float run = reach * 7.0, blur = footprint * 0.6;
        float arc = frac(run);
        float mark = (1.0 - smoothstep(0.02, 0.07 + blur, arc)) * smoothstep(0.0, 0.02, arc) + smoothstep(0.55, 1.0, arc) * 0.35;
        sand *= 1.0 - 0.085 * mark * shore * smoothstep(0.35, 0.6, ZxNoise(p * 0.21 + run * 0.13)) * (1.0 - smoothstep(0.25, 0.7, blur));
    }

    // Grains and crumbs of shell at one's feet.
    float grain = 1.0 - smoothstep(0.006, 0.022, footprint);
    UNITY_BRANCH
    if (grain > 0.0)
    {
        sand *= 1.0 + (ZxNoise(p * 41.0) * 0.6 + ZxNoise(p * 17.0) * 0.4 - 0.5) * 0.13 * grain;
        float2 tile = p * 7.0;
        float seed = ZxHash(floor(tile) + 0.7);
        float2 d = frac(tile) - 0.5 - (frac(seed * float2(71.3, 19.7)) - 0.5) * 0.6;
        d.x += d.y * (frac(seed * 7.7) - 0.5);
        float wrack = smoothstep(0.35, 0.6, level) * (1.0 - smoothstep(0.85, 1.3, level));
        float size = 0.05 + 0.09 * frac(seed * 33.1);
        float crumb = (1.0 - smoothstep(size * 0.6, size, length(d * float2(1.0, 1.5)))) * step(0.955 - 0.13 * wrack, seed);
        float3 shell = lerp(float3(1.0, 0.96, 0.88), frac(seed * 91.0) > 0.6 ? float3(0.93, 0.66, 0.56) : float3(0.72, 0.60, 0.44), step(0.5, frac(seed * 53.0)));
        sand = lerp(sand, shell, crumb * grain * 0.75);
    }

    zxLean = lerp(zxLean, float3(lean.x, 0.0, lean.y), cover);
    return lerp(soil, sand, cover);
}
#endif

#endif
