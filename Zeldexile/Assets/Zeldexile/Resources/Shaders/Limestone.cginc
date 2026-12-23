#ifndef ZELDEXILE_LIMESTONE
#define ZELDEXILE_LIMESTONE

// The stone of the valley: cliffs of the terrain and walls of the cave.
fixed4 _RockLight;
fixed4 _RockDark;

// Linear interpolation on three corners produces angular changes of
// direction along the clefts, with no search over neighbouring cells.
float BrokenPlane(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 side = f.x > f.y ? float2(1, 0) : float2(0, 1);
    return ZxHash(cell) * (1.0 - max(f.x, f.y))
         + ZxHash(cell + side) * abs(f.x - f.y)
         + ZxHash(cell + 1.0) * min(f.x, f.y);
}

// A vertical cut through the rock, in metres. A broad plate, a second
// family of smaller fractures and a finer brush stroke share their
// contours with the shadow, worn lip and lichen on the stone.
float3 CliffFace(float2 p, float pixel)
{
    float plate = BrokenPlane(float2(1.26 * p.x + 0.24 * p.y, 0.72 * p.y - 0.29 * p.x));
    float flake = BrokenPlane(float2(3.1 * p.x - 2.2 * p.y, 4.8 * p.y + 0.68 * p.x) + plate);
    float fine = 1.0 - smoothstep(0.009, 0.029, pixel);
    float grain = (ZxNoise(float2(8.7 * p.x + 3.7 * p.y, 19.6 * p.y - 4.1 * p.x)
                          + 1.5 * flake) - 0.5) * fine;
    float cut = plate - 0.47 + (flake - 0.5) * 0.14 + grain * 0.028;
    float wear = smoothstep(0.20, 0.64, flake + grain * 0.26);
    float blur = min(0.031, pixel * 0.93);
    float joint = 1.0 - smoothstep(0.004, 0.017 + blur, abs(cut));
    float bevel = 1.0 - smoothstep(0.002, 0.013 + blur, abs(cut - 0.029));
    float3 stone = lerp(float3(0.89, 0.93, 0.99), float3(1.08, 1.05, 1.00),
                        smoothstep(-0.08, 0.016 + blur, cut));
    stone *= 1.0 + (0.13 * bevel - 0.29 * joint) * wear;

    // Short, sloping ledges with soft shade underneath and a sharp
    // upper rim. Let the stone show through as each ledge tapers off.
    float shelf = frac(p.y * 0.89 - p.x * 0.17 + plate * 0.61 + flake * 0.089 + grain * 0.018) - 0.5;
    float reach = smoothstep(0.32, 0.71, plate + (0.5 - flake) * 0.49);
    float shade = smoothstep(-0.14, -0.012, shelf) * (1.0 - smoothstep(-0.01, 0.012 + blur, shelf));
    float lip = 1.0 - smoothstep(0.004, 0.016 + blur, abs(shelf - 0.018));
    stone *= 1.0 + reach * (0.16 * lip - 0.24 * shade);

    float chips = flake + grain * 0.23;
    float fleck = smoothstep(0.54, 0.63 + blur, chips);
    stone *= 0.96 + 0.09 * fleck + grain * 0.13;
    float patina = chips * 0.72 + (1.0 - plate) * 0.28;
    float lichen = smoothstep(0.72, 0.79 + blur, patina);
    float3 sage = lerp(float3(1.04, 1.08, 0.74), float3(0.60, 0.79, 0.58),
                       smoothstep(0.75, 0.87, patina + grain * 0.16));
    return lerp(stone, sage, lichen * 0.83);
}

// A continuous field spans sector boundaries and the differently oriented
// facets of a buttress. Column joints divide pale slabs. Sedimentary
// seams shift by a different amount in each bed and die out in patches.
float3 Limestone(float2 uv, float3 world, float3 normal, float pixel, float patch, float cover, float3 soil)
{
    float up = saturate(normal.y);
    float height = world.y;
    float mass = ZxNoise(uv * 0.055 + height * float2(-0.031, 0.022));
    float column = ZxNoise(uv * 0.22 + height * float2(0.013, -0.021) + mass * 0.53);
    float vein = ZxNoise(float2(uv.x * 0.4 - uv.y * 0.32, height * 0.43 + uv.y * 0.13));
    float exposure = smoothstep(0.25, 0.65, mass * 0.52 + column * 0.48);
    float facet = smoothstep(0.39, 0.46 + 0.15 * saturate(pixel), column + vein * 0.085);
    float3 stone = lerp(_RockDark.rgb, _RockLight.rgb, 0.12 + exposure * 0.65 + facet * 0.23);
    stone *= lerp(float3(0.87, 0.94, 1.03), float3(1.07, 1.02, 0.93), exposure);

    float bed = height * 0.218 + dot(uv, float2(0.032, -0.023)) + mass * 0.81
              + column * 0.36 + (vein - 0.5) * 0.13;
    float seed = ZxHash(float2(floor(bed), 19.3));
    float offset = frac(bed) - (0.23 + 0.54 * seed);
    float width = 0.019 + seed * 0.036;
    float blur = min(0.067, pixel * 0.13);
    float seam = 1.0 - smoothstep(width * 0.23, width + blur, abs(offset));
    float rim = 1.0 - smoothstep(0.008, 0.032 + blur, abs(offset + width));
    float worn = smoothstep(0.35, 0.73, vein * 0.78 + column * 0.22);
    float fade = 1.0 - smoothstep(0.10, 0.44, pixel);
    stone *= 1.0 + (0.13 * rim - 0.22 * seam) * worn * fade;

    // Narrower fractures cut across several beds. Facet-sized patches
    // remain legible after the thin highlights have faded into the haze.
    float split = column - 0.431 + (vein - 0.5) * 0.11;
    float crack = 1.0 - smoothstep(0.004, 0.021 + blur, abs(split));
    float edge = 1.0 - smoothstep(0.006, 0.023 + blur, abs(split - 0.033));
    float fault = (1.0 - smoothstep(0.41, 0.72, vein)) * fade;
    stone *= 1.0 + (0.10 * edge - 0.24 * crack) * fault;

    // Project in XY or ZY to keep a flake the same size all around
    // a buttress. Only corners need both samples. Fade to the broad
    // stone pattern at grazing angles, on flat ground and at distance.
    float grit = 0.0, nearby = 0.0;
    float close = (1.0 - smoothstep(0.015, 0.054, pixel)) * (1.0 - smoothstep(0.57, 0.87, up));
#ifdef ZX_MATTER
    // The broken rock of the library, with the relief that takes the light.
    close = 1.0 - smoothstep(34.0, 70.0, distance(world, _WorldSpaceCameraPos));
    zxCornered = cover * (1.0 - smoothstep(30.0, 44.0, distance(world, _WorldSpaceCameraPos)));
    UNITY_BRANCH
    if (close > 0.0)
    {
        // Near, the broken face of the block; from a few steps back, its larger beds, so the wall never repeats itself.
        float back = smoothstep(9.0, 22.0, distance(world, _WorldSpaceCameraPos)), broad = 0.30 + 0.70 * back;
        ZxSkin rock = ZxSkinAround(world.zyx * float3(1, 1, -1) + 5.3, normal.zyx * float3(1, 1, -1), ZX_ROCK, 10.4);
        rock.lean = rock.lean.zyx * float3(-1, 1, 1);
        UNITY_BRANCH
        if (back < 1.0) rock = ZxBlend(ZxSkinAround(world, normal, ZX_ROCK, 3.7), rock, broad);
        rock = ZxFaint(rock, close);
        stone *= lerp(1.0, rock.tint, 0.92) * lerp(1.0, rock.cleft, 0.42);
        zxLean = rock.lean * (1.15 * cover);
        zxCleft = lerp(1.0, rock.cleft, cover);
        vein += (rock.high - 0.5) * 0.34 * close;
        grit = (rock.high - 0.5) * close;
        nearby = close;
    }
#else
    close *= 1.0 - smoothstep(12.0, 28.0, distance(world, _WorldSpaceCameraPos));
    UNITY_BRANCH
    if (close > 0.0)
    {
        float across = smoothstep(-0.37, 0.37, abs(normal.x) - abs(normal.z));
        float3 detail = 0;
        UNITY_BRANCH
        if (across < 1.0) detail += CliffFace(world.xy, pixel) * (1.0 - across);
        UNITY_BRANCH
        if (across > 0.0) detail += CliffFace(world.zy, pixel) * across;
        stone *= lerp(1.0, detail, close);
    }
#endif

    float shelf = smoothstep(0.29, 0.90, up);
    float damp = vein * 0.38 + (1.0 - column) * 0.46 + 0.16 * mass;
    float moss = smoothstep(0.58, 0.83, damp + 0.24 * shelf + 0.11 * seam * fade);
    float3 green = lerp(float3(0.17, 0.39, 0.26), float3(0.51, 0.68, 0.26), exposure);
    // Broken turf hangs over the rim in patches. The displacement is
    // confined to the painted transition, never the wall silhouette.
    float fringe = 4.0 * cover * (1.0 - cover);
    cover = saturate(cover + (column * 0.59 + vein * 0.41 - 0.52) * fringe * 0.86);
    // Near, moss keeps to the ledges instead of washing over the whole seam.
    moss = saturate(moss + (fringe * (0.27 + 0.48 * damp) + grit * 0.5) * (1.0 - 0.8 * nearby));
    stone = lerp(stone, green * patch, moss * (0.25 + 0.61 * shelf));
    // Seen from near, turf ends at the clefts and ledges of the stone, with its own shade under the edge.
    UNITY_BRANCH
    if (nearby > 0.0 && fringe > 0.0)
    {
        float tuft = ZxNoise(uv * 2.9 + height * 0.8) * 0.56 + ZxNoise(uv * 10.3 - height * 2.6) * 0.44 - 0.5;
        float ragged = saturate(cover + (grit * 1.15 + tuft * 0.62) * fringe);
        float crisp = clamp(pixel * 2.2, 0.045, 0.24);
        stone *= 1.0 - 0.36 * nearby * smoothstep(0.86, 0.5, ragged);
        cover = lerp(cover, smoothstep(0.5 - crisp, 0.5 + crisp, ragged), nearby);
    }
    return lerp(soil, stone, cover);
}

#endif
