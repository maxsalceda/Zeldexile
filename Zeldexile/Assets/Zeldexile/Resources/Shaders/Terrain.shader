// Ground of the open world. Meadows are smooth-shaded with a wide, soft terminator and painterly patches
// (ZxGroundPatch, shared with the grass); faces the builder marks as rock (vertex alpha) arrive flat-shaded
// and turn into cool gray stone with darker strata, like the cliff walls of anime open worlds.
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
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma surface TerrainSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        fixed4 _RockLight;
        fixed4 _RockDark;

        void TerrainSurf (Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            float warm;
            float patch = ZxGroundPatch(w.xz, warm);
            float3 soil = IN.color.rgb * patch;
            float turf = smoothstep(0.015, 0.14, IN.color.g - IN.color.r);
            soil *= lerp(float3(0.96, 0.94, 1.06), lerp(float3(0.54, 0.87, 1.78),
                         float3(1.04, 1.01, 1.04), warm), turf);

            // Cross-grain brush strokes break up bare turf. Use pixel footprint to suppress
            // tiny shapes before they start shimmering on distant, edge-on slopes.
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float footprint = max(length(ddx(uv)), length(ddy(uv)));
            float dust = ZxNoise(uv * float2(2.4, 6.2));
            float paint = smoothstep(0.35, 0.68, dust) - 0.5;
            soil *= 1.0 + paint * 0.085 * (1.0 - smoothstep(0.04, 0.16, footprint));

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

            // Stone: broad light/dark masses, then horizontal strata that wander a little.
            float mass = ZxNoise(w.xz * 0.06 + w.y * 0.04);
            float grain = ZxNoise(float2(w.x + w.z, w.y * 3.0) * 0.35);
            float3 stone = lerp(_RockDark.rgb, _RockLight.rgb, saturate(0.25 + mass * 0.6 + grain * 0.25));
            float strata = frac(w.y * 0.42 + ZxNoise(w.xz * 0.05) * 0.8);
            stone *= lerp(0.8, 1.0, smoothstep(0.0, 0.12, strata));

            float rock = IN.color.a;
            float up = saturate(IN.worldNormal.y);
            // Moss colonizes damp seams and upward-facing shelves on limestone.
            float shelf = smoothstep(0.35, 0.91, up);
            float moss = smoothstep(0.52, 0.78, mass * 0.6 + grain * 0.4 + paint * 0.08) * shelf;
            stone = lerp(stone, float3(0.45, 0.58, 0.28) * patch, moss * 0.67);
            float3 albedo = lerp(soil, stone, rock) * _Color.rgb * ZxContactShade(w, IN.worldNormal);
            albedo *= lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + _ZxWetness * 0.35 * up;
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
