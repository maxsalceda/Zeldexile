#ifndef ZELDEXILE_FOLIAGE_SURFACE
#define ZELDEXILE_FOLIAGE_SURFACE

#include "Foliage.cginc"
#define ZX_FOLIAGE_SURFACE
#include "ToonLighting.cginc"

// The pattern follows the tree, even when wind bends its crown. The part code is
// constant on each triangle. UV0.x stores leaf exposure, fruit rank or moss cover.
void FoliageVert(inout appdata_full v, out Input o)
{
    UNITY_INITIALIZE_OUTPUT(Input, o);
    float3 root = ZxFoliageRoot();
    float2 mark = v.texcoord.xy;
    v.vertex.xyz = ZxFruitVertex(v.vertex.xyz, mark, v.texcoord1.xyz, root);
    o.foliage = float4(v.vertex.xyz, mark.y);
    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
    float3 wind = ZxFoliageWind(root, world, v.color.a);
    if (mark.y == -2.0)
    {
        // The base of a spray moves with its branch. Its tips yield to gusts.
        float phase = dot(world.xz, float2(2.7, 3.5)) + world.y * 2.0;
        float wag = sin(_Time.y * 4.6 + phase) * _ZxWind.z * mark.x * _WindStrength;
        wind += float3(_ZxWind.x, 0.68, _ZxWind.y) * wag * 0.045;
    }
    v.vertex.xyz += mul((float3x3)unity_WorldToObject, wind);
    float3 tint = ZxFoliageTint(root);
    // Keep orange fruit and warm bark distinct from the temperature of the grove.
    v.color.rgb *= lerp(tint, 1.0, mark.y < -2.5 || mark.y > 0.5 ? 0.75 : 0.0);
    v.color.a = mark.x;
    o.color = v.color;
}

// A small group of tapered brush marks, turned in different directions on
// neighbouring branches. Edges soften with distance before the fine layer fades.
float ZxLeafMarks(float2 p, float blur)
{
    float h = ZxHash(floor(p));
    float2 d = frac(p) - 0.5;
    d.x += (h - 0.5) * 0.15;
    d.y += frac(h * 5.2) * 0.27 - 0.135;
    float slant = (h - 0.5) * 1.6;
    float2 q = float2(d.x + d.y * slant, d.y - d.x * slant);
    float leaf = abs(q.y) * 4.9 + q.x * q.x * 6.8;
    return (1.0 - smoothstep(0.85 - blur, 1.05 + blur, leaf)) * (h * 1.5 - 0.47);
}

// One projection of the stone pattern, in metres (x across the face, y up it): mottling, mineral stain,
// the fissure multiplier and the fine grain. The fissure carries a shadow and a thin worn lip, like the
// dressed blocks of the ruins. Fine layers fade before they could shimmer.
float4 ZxStonePattern(float2 p, float pixel, float close)
{
    float speckle = ZxNoise(p * float2(1.45, 2.3));
    float bedding = ZxNoise(float2(p.x * 0.47 + p.y * 0.1, p.y * 0.83 - p.x * 0.16));
    float grain = 0.5;
    float fissure = 1.0;
    UNITY_BRANCH
    if (close > 0.0)
    {
        grain = lerp(0.5, ZxNoise(float2(p.x * 6.1 - p.y * 1.3, p.y * 7.4 + p.x * 0.8)), close);
        float cut = bedding - 0.43 + (speckle * 0.6 + grain * 0.4 - 0.5) * 0.17;
        float blur = 0.004 + pixel * 0.6;
        float crack = 1.0 - smoothstep(0.004, 0.02 + blur, abs(cut));
        float lip = 1.0 - smoothstep(0.002, 0.016 + blur, abs(cut - 0.032));
        fissure = 1.0 + (0.16 * lip - 0.34 * crack) * smoothstep(0.34, 0.62, speckle) * close;
    }
    return float4(speckle * 0.56 + grain * 0.28 + bedding * 0.16, bedding, fissure, grain);
}

// Weathered stone in the manner of the ruins: mottled grey with warm and cool mineral beds, fine grain,
// thin fissures, moss in broken patches on the shelves and around the damp foot. Projected along the
// axes each face looks down, so the grain keeps its size on walls and tops. Nothing moves with the
// camera or depends on which mesh LOD happens to be visible. The light wraps softly around the mass.
void ZxWeatheredBlock(Input IN, float pixel, inout SurfaceOutput o)
{
    float3 w = IN.worldPos;
    float3 n = normalize(IN.worldNormal);
    float up = saturate(n.y);
    float fade = 1.0 - smoothstep(0.055, 0.28, pixel);
    float close = 1.0 - smoothstep(0.025, 0.088, pixel);
    float across = smoothstep(-0.3, 0.3, abs(n.x) - abs(n.z));
    float top = smoothstep(0.55, 0.85, abs(n.y));
    float4 pat = 0;
    UNITY_BRANCH
    if (top < 1.0)
    {
        float4 side = 0;
        UNITY_BRANCH
        if (across < 1.0) side += ZxStonePattern(float2(w.x, w.y), pixel, close) * (1.0 - across);
        UNITY_BRANCH
        if (across > 0.0) side += ZxStonePattern(float2(w.z + 17.3, w.y), pixel, close) * across;
        pat += side * (1.0 - top);
    }
    UNITY_BRANCH
    if (top > 0.0) pat += ZxStonePattern(float2(w.x * 0.83 - w.z * 0.55, w.z * 0.83 + w.x * 0.55), pixel, close) * top;
    float mottling = pat.x, bedding = pat.y, grain = pat.w;

    float stain = smoothstep(0.29, 0.62, bedding + (grain - 0.5) * 0.26);
    float3 rock = lerp(float3(0.85, 0.89, 0.96), float3(1.13, 1.05, 0.95), stain);
    rock *= (1.0 + (mottling - 0.5) * 0.46) * pat.z;

    float cover = IN.color.a;
    float damp = 1.0 - smoothstep(0.05, 1.3, w.y - ZxFoliageRoot().y);
    // Moss settles on the shelves and the damp foot, in crumbling patches rather than painted blots.
    float moss = smoothstep(0.66, 0.88, mottling * 0.72 + grain * 0.28 + cover * 0.42 + damp * 0.12 - (1.0 - up) * 0.18);
    float3 green = lerp(float3(0.30, 0.41, 0.22), float3(0.57, 0.63, 0.31), grain);
    float wet = lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
    float3 stone = o.Albedo * rock;
    float3 near = lerp(stone, green * wet, moss * 0.62);
    float3 distant = o.Albedo * lerp(float3(1.0, 0.99, 0.96), float3(0.93, 1.22, 0.74), cover * 0.55);
    o.Albedo = lerp(distant, near, fade);
    // A little warm light bounced from the ground keeps shaded faces grey instead of violet.
    o.Emission = o.Albedo * float3(0.06, 0.05, 0.035) * ZxAmbientFor(n);
    o.Specular *= 0.2;
    o.Alpha = 0.22;
}

void FoliageSurf(Input IN, inout SurfaceOutput o)
{
#ifdef ZX_NEAR_FOLIAGE
    ZxRevealTraveller(IN.worldPos, IN.foliage.w);
#endif
    ToonSurf(IN, o);
    float id = IN.foliage.w;
    if (abs(id) < 0.5) return;
    if (id < -3.5)
    {
        float pixel = max(length(ddx(IN.worldPos)), length(ddy(IN.worldPos)));
        ZxWeatheredBlock(IN, pixel, o);
        return;
    }
    float3 p = IN.foliage.xyz;
    float dist = distance(IN.worldPos, _WorldSpaceCameraPos);
    float detail = 1.0 - smoothstep(12.0, 44.0, dist);
    if (id < -2.5)
    {
        // Long warm facets and dark grooves follow the grain, breaking up the
        // vertical trunk. A cooler, darker foot anchors the roots to the earth.
        float2 uv = float2(p.x * 6.4 + p.z * 4.7, p.y * 0.77);
        uv.x += 0.9 * ZxNoise(uv * float2(0.68, 1.4));
        float grain = ZxNoise(uv);
        float3 stain = lerp(float3(0.68,0.75,0.93), float3(1.18,1.02,0.94), smoothstep(0.34,0.44,grain));
        stain *= 1.0 + 0.19 * smoothstep(0.62,0.68,ZxNoise(uv * 2.15));
        o.Albedo *= lerp(1.0, stain, detail) * lerp(float3(0.46,0.57,0.53), 1.0, smoothstep(0.0,0.84,p.y));
        o.Specular *= 0.12;
        return;
    }
    if (id > 0.5 && id < 1.5)
    {
        o.Albedo *= lerp(float3(1.0,0.65,0.74), float3(1.09,1.08,0.97), saturate(IN.worldNormal.y + 0.62));
        o.Specular = 0.13 + 0.12 * _ZxWetness;
        return;
    }
    float exposure = id > 1.5 ? 0.64 : IN.color.a;
    float2 uv = float2(p.x - p.z * 0.71, p.y + p.z * 0.52 + p.x * 0.25);
    float cluster = ZxNoise(uv * 2.3);
    float leafy = smoothstep(0.32, 0.46, cluster * 0.68 + exposure * 0.32);
    float brush = 0.0;
    if (detail > 0.0 && id > -1.5)
    {
        float soft = dist * 0.016;
        brush = ZxLeafMarks(uv * float2(3.7,4.1), soft)
              + ZxLeafMarks(float2(p.z + p.x * 0.3, p.y - p.x * 0.46) * 5.8, soft) * 0.65;
    }
    float light = saturate(0.74 * exposure + 0.26 * leafy);
    float3 hue = lerp(float3(0.55,0.83,1.29), float3(1.11,1.05,0.94), light);
    float3 pigment = hue + float3(0.50,0.31,0.11) * brush * detail;
    o.Albedo *= pigment * lerp(0.9, 1.05, leafy);
    // Filtered skylight keeps the shaded underside legible at midday. Use the
    // actual solar elevation and the cloud mask so it disappears at night.
    float back = saturate(dot(normalize(IN.worldPos - _WorldSpaceCameraPos), _ZxSunDir.xyz));
    float sun = saturate(_ZxSunDir.y * 4.0) * o.Gloss;
    o.Emission = sun * o.Albedo * (float3(0.034,0.064,0.062) + float3(0.4,0.22,0.04) * back * back * light);
    o.Specular *= 0.14 + _ZxWetness * 0.17;
}

#endif
