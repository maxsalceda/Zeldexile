#ifndef ZELDEXILE_FOLIAGE_SURFACE
#define ZELDEXILE_FOLIAGE_SURFACE

#include "Foliage.cginc"
#define ZX_FOLIAGE_SURFACE
#include "ToonLighting.cginc"

// The pattern follows the tree, even when wind bends its crown. The part code is
// constant on each triangle. The first UV stores leaf exposure or fruit rank.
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

void FoliageSurf(Input IN, inout SurfaceOutput o)
{
    ToonSurf(IN, o);
    float id = IN.foliage.w;
    if (abs(id) < 0.5) return;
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
