#ifndef ZX_ISLAND_RIM_INCLUDED
#define ZX_ISLAND_RIM_INCLUDED

// Bounds of the island only, in the same space as the traversable terrain.
float4 _IslandBounds;

// Paint distant cliffs as tilted, split buttresses. Work in metres, across
// and up the wall. Coordinates remain continuous around the corners.
float3 IslandRim(float3 p, float3 normal, float cover, float3 soil, float pixel, float outer, out float mist)
{
    float s = p.x + 0.89 * p.z;
    float h = p.y;
    float up = saturate(normal.y);
    float distanceToEye = distance(p, _WorldSpaceCameraPos);
    float blur = saturate(pixel * 1.8);
    float mass = BrokenPlane(float2(0.058 * s - 0.008 * h, 0.047 * h + 0.011 * s) + 5.3);
    float spine = BrokenPlane(float2(0.161 * s - 0.031 * h, 0.086 * h + 0.013 * s) + mass * 0.79);
    float bed = BrokenPlane(float2(0.098 * s + 0.019 * h, 0.287 * h - 0.051 * s)
                           + float2(spine * 0.34, mass * 0.77));
    float chip = BrokenPlane(float2(0.46 * s + 0.17 * h, 0.59 * h - 0.12 * s) + bed * 0.76);
    float flint = BrokenPlane(float2(1.26 * s - 0.32 * h, 1.87 * h + 0.84 * s) + chip);
    float flecks = (flint - 0.5) * (1.0 - smoothstep(0.11, 0.39, pixel));

    // Cool narrow ravines and warm projections. One fault cuts through
    // several strata, a bevel catches light along only the exposed lip.
    float fracture = spine - 0.45 + (mass - 0.5) * 0.23 + (chip - 0.5) * 0.098
                   + (bed - 0.5) * 0.071 + flecks * 0.022;
    float front = lerp(smoothstep(-0.19, 0.20, fracture),
                        smoothstep(-0.038, 0.026 + blur * 0.046, fracture), 0.62);
    float foot = smoothstep(0.0, 23.0, h + (bed - 0.5) * 7.0);
    float sun = saturate(mass * 0.66 + foot * 0.34);
    float3 shade = lerp(float3(0.29, 0.36, 0.44), float3(0.56, 0.54, 0.58), sun);
    float3 crest = lerp(float3(0.44, 0.52, 0.54), float3(0.88, 0.76, 0.61), sun);
    float3 mineral = lerp(shade, crest, front * 0.90 + 0.077);
    mineral *= lerp(float3(1.17, 1.08, 0.97), float3(1.0, 1.0, 1.0), outer);
    float rift = 1.0 - smoothstep(0.008, 0.034 + blur * 0.044, abs(fracture));
    float edge = 1.0 - smoothstep(0.003, 0.021 + blur * 0.036, abs(fracture - 0.042));
    mineral *= 0.89 + spine * 0.19 + (edge * 0.14 - rift * 0.26) * (0.58 + 0.42 * bed);

    // A broken change of plane instead of continuous parallel contour lines.
    float ledge = bed - 0.51 + 0.17 * (chip - 0.5) + flecks * 0.046;
    float ledgeLight = smoothstep(-0.022, 0.027 + blur * 0.08, ledge);
    float shelf = 1.0 - smoothstep(0.02, 0.11 + blur * 0.06, abs(ledge - 0.022));
    float under = 1.0 - smoothstep(0.007, 0.054 + blur * 0.09, abs(ledge + 0.046));
    float reach = smoothstep(0.25, 0.66, chip + (spine - 0.5) * 0.28);
    mineral *= 0.93 + ledgeLight * 0.12 + reach * (shelf * 0.13 - under * 0.24);
    float chips = smoothstep(0.53, 0.60 + 0.17 * blur, chip + flecks * 0.25);
    mineral *= 0.96 + 0.081 * chips + flecks * 0.086;

    // Broken hummocks at the foot and moss catching in the damp folds higher up.
    float clump = 0.52 * chip + 0.34 * bed + 0.14 * spine + flecks * 0.19;
    float mossLine = (1.3 + 6.1 * mass + 4.7 * clump - 3.2 * front) * lerp(0.46, 1.0, outer);
    float apron = 1.0 - smoothstep(mossLine - 1.4, mossLine + 0.64, h + 1.2 * flecks);
    float garden = smoothstep(0.56, 0.71 + 0.07 * blur, clump + 0.19 * shelf + 0.13 * up);
    float moss = saturate(0.79 * apron + garden * (0.68 - 0.55 * foot + 0.24 * up));
    float3 green = lerp(float3(0.13, 0.31, 0.29), float3(0.38, 0.56, 0.32), clump + front * 0.19);
    float3 rock = lerp(mineral, green, moss);

    // Keep the established hand-scale rock detail when climbing the perimeter.
    float nearWall = (1.0 - smoothstep(12.0, 28.0, distanceToEye)) * (1.0 - smoothstep(0.019, 0.065, pixel));
    UNITY_BRANCH
    if (nearWall > 0.0)
    {
        float across = smoothstep(-0.37, 0.37, abs(normal.x) - abs(normal.z));
        float3 detail = 0;
        UNITY_BRANCH
        if (across < 1.0) detail += CliffFace(p.xy, pixel) * (1.0 - across);
        UNITY_BRANCH
        if (across > 0.0) detail += CliffFace(p.zy, pixel) * across;
        rock *= lerp(1.0, detail, nearWall * 0.72);
    }

    float weight = smoothstep(0.035, 0.84, cover + 1.26 * (clump - 0.5) * cover * (1.0 - cover));
    mist = outer * weight * smoothstep(18.0, 94.0, distanceToEye) * (0.29 - 0.12 * foot);
    return lerp(soil, rock, weight) * (1.0 - mist);
}

#endif
