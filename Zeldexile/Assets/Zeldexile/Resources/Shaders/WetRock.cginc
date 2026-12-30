#ifndef ZELDEXILE_WETROCK
#define ZELDEXILE_WETROCK

// The rock of a closed range (MountainRange): water runs down it, moss drinks from the runs and every bed overhangs the
// one below. It has to say from afar that no hand holds there. x, y = world Z where it starts and ends, z = how wet
// (0 = no such rock in this ground).
float4 _WetRock;

float3 ZxWetRock(float3 w, float3 normal, float rock, float pixel, float3 dry, out float shine)
{
    float3 stone = dry;
    float held = _WetRock.z * smoothstep(0.35, 0.9, rock) * smoothstep(_WetRock.x, _WetRock.x + 24.0, w.z) * (1.0 - smoothstep(_WetRock.y - 14.0, _WetRock.y, w.z));
    float steep = 1.0 - smoothstep(0.34, 0.80, normal.y);
    float along = w.x + 0.37 * w.z;
    float near = 1.0 - smoothstep(0.05, 0.42, pixel);

    // Beds: the brink of each one takes the light, the hollow under it stays in shade.
    float sag = ZxNoise(float2(along * 0.024, 4.7)) * 17.0 + ZxNoise(float2(along * 0.009, w.y * 0.012 + 8.0)) * 8.0 + ZxNoise(float2(along * 0.12, w.y * 0.05)) * 2.6 + (ZxNoise(float2(along * 0.7, w.y * 0.31)) - 0.5) * 0.9 * near;
    float bed = (w.y + sag) / 11.5;
    float deep = frac(-bed);
    float jut = smoothstep(0.40, 0.68, ZxNoise(float2(along * 0.044 + floor(-bed) * 7.3, floor(-bed) * 3.1)));
    float soft = saturate(pixel * 0.12);
    float under = smoothstep(0.0, 0.02 + soft, deep) * (1.0 - smoothstep(0.03, 0.46, deep)) * jut * steep;
    float brink = smoothstep(0.90 - soft, 0.985, deep) * jut * steep;

    // Runs of water, born under a bed and spreading downwards.
    float broad = ZxNoise(float2(along * 0.045 + 11.0, w.y * 0.018));
    float run = ZxNoise(float2(along * 0.34, w.y * 0.016)) * 0.62 + ZxNoise(float2(along * 1.15 + 3.0, w.y * 0.045)) * 0.38;
    float streak = smoothstep(0.47, 0.70, run + (broad - 0.5) * 0.55) * steep;
    float thread = smoothstep(0.62, 0.80, ZxNoise(float2(along * 2.6, w.y * 0.10)) * near + 0.30 * streak) * steep;

    stone *= lerp(float3(0.80, 0.86, 0.87), float3(0.40, 0.49, 0.54), saturate(streak * 0.92 + thread * 0.35)) * (1.0 - 0.50 * under) * (1.0 + 0.16 * brink);

    // Moss at the edges of the runs and on whatever leans back.
    float edge = streak * (1.0 - streak) * 4.0;
    float grow = ZxNoise(float2(along * 0.21, w.y * 0.13) + 19.0) * 0.55 + ZxNoise(float2(along * 1.4, w.y * 0.9)) * 0.45 * near + 0.225 * (1.0 - near);
    float moss = smoothstep(0.50, 0.72, grow + 0.24 * edge + 0.30 * (1.0 - steep) + 0.12 * brink - 0.10 * under);
    float3 green = lerp(float3(0.13, 0.25, 0.15), float3(0.34, 0.47, 0.19), saturate(grow * 1.3 - 0.25 + 0.3 * brink)) * (1.0 - 0.35 * under);
    stone = lerp(stone, green, moss * 0.80);
    shine = 0.16 * streak * (1.0 - moss) * held * near;
    return lerp(dry, stone, held);
}

// A ledge that lies flat while its shared normals still lean like the walls beside it: the drawing of the wall would run
// across it in long smears. Soaked turf covers it. Where both agree the drawing is right and no triangle may show.
float ZxWetShelf(float3 w, float lies, float up, float rock)
{
    float ragged = (ZxNoise(w.xz * 0.9) - 0.5) * 0.10;
    return 0.92 * smoothstep(0.35, 0.9, rock) * smoothstep(0.80, 0.94, lies + ragged) * (1.0 - smoothstep(0.55, 0.76, up)) *
           smoothstep(_WetRock.x, _WetRock.x + 24.0, w.z) * (1.0 - smoothstep(_WetRock.y - 14.0, _WetRock.y, w.z));
}

#endif
