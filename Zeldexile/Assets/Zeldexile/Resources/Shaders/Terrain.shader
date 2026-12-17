// Ground of the open world. Meadows are smooth-shaded with a wide, soft terminator and painterly patches
// (ZxGroundPatch, shared with the grass). Vertex alpha blends the meadow into weathered limestone.
Shader "Zeldexile/Terrain"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.58,0.64,0.86,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.6)) = 0.32
        _Specular ("Specular", Range(0,1)) = 0
        _RockLight ("Rock Light", Color) = (0.80,0.79,0.76,1)
        _RockDark ("Rock Dark", Color) = (0.55,0.57,0.60,1)
        [HideInInspector] _IslandBounds ("Island bounds", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma surface TerrainSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #pragma multi_compile_local __ ZX_ISLAND_RIM
        #include "ToonLighting.cginc"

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

        #if defined(ZX_ISLAND_RIM)
        #include "IslandRim.cginc"
        #endif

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
            float close = (1.0 - smoothstep(0.015, 0.054, pixel)) * (1.0 - smoothstep(0.57, 0.87, up));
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

            float shelf = smoothstep(0.29, 0.90, up);
            float damp = vein * 0.38 + (1.0 - column) * 0.46 + 0.16 * mass;
            float moss = smoothstep(0.58, 0.83, damp + 0.24 * shelf + 0.11 * seam * fade);
            float3 green = lerp(float3(0.17, 0.39, 0.26), float3(0.51, 0.68, 0.26), exposure);
            // Broken turf hangs over the rim in patches. The displacement is
            // confined to the painted transition, never the wall silhouette.
            float fringe = 4.0 * cover * (1.0 - cover);
            cover = saturate(cover + (column * 0.59 + vein * 0.41 - 0.52) * fringe * 0.86);
            moss = saturate(moss + fringe * (0.27 + 0.48 * damp));
            stone = lerp(stone, green * patch, moss * (0.25 + 0.61 * shelf));
            return lerp(soil, stone, cover);
        }

        void TerrainSurf (Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            float warm;
            float patch = ZxGroundPatch(w.xz, warm);
            float3 soil = IN.color.rgb * patch;
            float turf = smoothstep(0.015, 0.14, IN.color.g - IN.color.r);
            soil *= lerp(float3(0.96, 0.94, 1.06), lerp(float3(0.70, 0.92, 1.36),
                         float3(1.05, 1.01, 0.98), warm), turf);

            // Cross-grain brush strokes break up bare turf. Use pixel footprint to suppress
            // tiny shapes before they start shimmering on distant, edge-on slopes.
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float footprint = max(length(ddx(uv)), length(ddy(uv)));
            float dust = ZxNoise(uv * float2(2.4, 6.2));
            float paint = smoothstep(0.35, 0.68, dust) - 0.5;
            soil *= 1.0 + paint * 0.085 * (1.0 - smoothstep(0.04, 0.16, footprint));

            // Turf: tussocks and the shaded gaps between them at two scales, so a meadow or a hillside
            // reads as grass between the blades and far beyond their reach, not as a painted sheet.
            float upward = saturate(IN.worldNormal.y);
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
            float dirt = smoothstep(0.012, 0.13, IN.color.r - IN.color.g);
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

            float rock = IN.color.a;
            float up = saturate(IN.worldNormal.y);
            float pixel = max(footprint, fwidth(w.y));
            UNITY_BRANCH
            if (rock > 0.0)
            {
                #if defined(ZX_ISLAND_RIM)
                float2 border = min(w.xz - _IslandBounds.xy, _IslandBounds.zw - w.xz);
                float outer = 1.0 - smoothstep(15.0, 16.0, min(border.x, border.y));
                // Transition back to the original climbing finish as a trial
                // wall approaches. Only the outer range receives the extra haze.
                float ridge = max(outer, smoothstep(15.0, 33.0, distance(w, _WorldSpaceCameraPos)));
                float3 distant = soil;
                UNITY_BRANCH
                if (ridge > 0.0)
                {
                    float mist;
                    distant = IslandRim(w, IN.worldNormal, rock, soil, pixel, outer, mist);
                    o.Emission = mist * ridge * lerp(_ZxFogColor.rgb, _ZxAerialTint.rgb, 0.29);
                }
                UNITY_BRANCH
                if (ridge < 1.0)
                #endif
                {
                    soil = Limestone(uv, w, IN.worldNormal, pixel, patch, rock, soil);
                }
                #if defined(ZX_ISLAND_RIM)
                soil = lerp(soil, distant, ridge);
                #endif
            }
            float3 albedo = soil * _Color.rgb * ZxContactShade(w, IN.worldNormal);
            float wet = _ZxWetness * (1.0 - 0.91 * ZxUnderCanvas(w,0));
            albedo *= lerp(1.0, 0.68, wet * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + wet * 0.35 * up;
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
