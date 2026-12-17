#ifndef ZELDEXILE_FOLIAGE
#define ZELDEXILE_FOLIAGE

#include "Atmosphere.cginc"

// Instanced nature props (trees, rocks, plants). Colors come in the vertex color; its alpha is how much the
// vertex moves in the wind (leaves 1, trunks 0). One shared wind direction (_ZxWind) moves everything.

half _WindStrength;

float3 ZxFoliageRoot()
{
    return mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
}

// World-space offset for a vertex: slow gusts rolling across the valley plus a light flutter of the leaves.
float3 ZxFoliageWind(float3 root, float3 world, float weight)
{
    float t = _Time.y;
    float gust = ZxNoise(root.xz * 0.045 - _ZxWind.xy * t * 0.55);
    float sway = (gust - 0.3) * (0.55 + _ZxWind.z * 0.8);
    float h = max(0.0, world.y - root.y);
    float bend = weight * (0.03 + 0.016 * h) * _WindStrength;
    float flutter = sin(t * 2.9 + dot(world.xz, float2(0.83, 1.27)) + root.x) * 0.22;
    return float3(_ZxWind.x, 0, _ZxWind.y) * sway * bend + float3(flutter, 0, flutter * 0.6) * bend * 0.35;
}

// How laden a tree is (0..1): its own roll plus a slow drift across the orchards. Fruit whose rank (TEXCOORD0.x)
// is above it collapses into its own center and disappears, so trees sharing a mesh carry different amounts.
float ZxFruitDensity(float3 root)
{
    float own = ZxHash(floor(root.xz * 0.37) + 1.7);
    float drift = ZxNoise(root.xz * 0.02 + 3.3);
    return saturate(lerp(0.15, 1.0, own) * lerp(0.7, 1.2, drift));
}

// Object-space position of a vertex after hiding the fruit this tree does not carry.
float3 ZxFruitVertex(float3 vertex, float2 mark, float3 center, float3 root)
{
    return mark.y > 0.5 && mark.x > ZxFruitDensity(root) ? center : vertex;
}

// Small per-instance tint so a field of the same model never looks stamped.
float3 ZxFoliageTint(float3 root)
{
    float h = ZxHash(floor(root.xz * 0.73) + 0.5);
    float grove = ZxNoise(root.xz * 0.019);
    float warmth = smoothstep(0.25, 0.77, grove * 0.7 + h * 0.3);
    return lerp(float3(0.51, 0.83, 1.46), float3(1.16, 1.0, 0.84), warmth) * (0.88 + h * 0.17);
}

#endif
