#ifndef ZELDEXILE_FOLIAGE
#define ZELDEXILE_FOLIAGE

#include "Atmosphere.cginc"

// Instanced nature props (trees, rocks, plants). Colors come in the vertex color; its alpha is how much the
// vertex moves in the wind (leaves 1, trunks 0). One shared wind direction (_ZxWind) moves everything.

half _WindStrength;

// Bushes the hero has touched, as springs solved in FoliageRustle.cs. Root: xz its foot, w = 1 when in use.
// Bend: how far its crown leans now (m), xy for the slow thick branches, zw for the light quick ones.
float4 _ZxBushRoot[4];
float4 _ZxBushBend[4];
float4 _ZxRustle;       // xyz where the body brushes the leaves, w how hard they tremble (0..1)
float4 _ZxBrush;        // xz the pull of the passing body on the leaves around it (m)

// Foliage touched by the hero keeps its mass: branches lean from the foot up, in the direction they are pushed,
// each a little out of step with the next, and swing back. tip is the free end of a tuft (0 at its stem) and beat
// its own phase. weight is how freely the vertex moves (leaves 1, wood 0).
float3 ZxFoliageYield(float3 root, float3 world, float weight, float tip, float beat)
{
    float3 shift = 0;
    for (int i = 0; i < 4; i++)
    {
        float2 gap = root.xz - _ZxBushRoot[i].xz;
        if (_ZxBushRoot[i].w < 0.5 || dot(gap, gap) > 0.01) continue;
        float h = saturate((world.y - root.y) / 1.35);
        // Neighbouring leaves share a branch, so they share its pace.
        float light = saturate(ZxNoise((world.xz - root.xz) * 1.7 + world.y * 0.8 + root.xz) * 1.5 - 0.25);
        float2 lean = lerp(_ZxBushBend[i].xy, _ZxBushBend[i].zw, light) * h * (0.45 + 0.55 * h) * (0.75 + 0.5 * light);
        shift.xz += lean;
        // A branch swings on an arc: leaning also lowers it.
        shift.y -= dot(lean, lean) * 0.9;
    }
    float3 from = world - _ZxRustle.xyz;
    from.y *= 0.65;
    float d = length(from);
    if (_ZxPlayerPos.w > 0.5 && d < 1.5)
    {
        // Close to the body the twigs are combed along with it and give way by a hand's breadth. No more than that:
        // the leaves go on covering the legs.
        float touch = 1.0 - smoothstep(0.15, 1.2, d);
        shift.xz += _ZxBrush.xz * touch + from.xz / max(length(from.xz), 0.12) * touch * 0.10;
        shift.y -= touch * 0.05;
    }
    // The tremble runs through the tufts, each shaking from its stem, and dies with the distance.
    float shake = _ZxRustle.w * (1.0 - smoothstep(0.4, 2.0, d)) * (0.25 + 0.75 * tip);
    if (shake > 0.002)
    {
        float t = _Time.y * 17.0 + beat;
        shift += float3(sin(t), 0.7 * sin(t * 1.37 + 2.0), cos(t * 0.83 + 1.0)) * shake * 0.04;
    }
    float3 lens = world - _WorldSpaceCameraPos;
    float gapToLens = length(lens);
    shift += lens / max(gapToLens, 0.06) * saturate(1.0 - gapToLens / 1.3) * 0.5;
    return shift * smoothstep(0.0, 0.35, weight);
}

float3 ZxFoliageRoot()
{
    return mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
}

// Two versions of a model trade places over a short time instead of in one frame (InstancedNature.cs). Now: x how much
// of this version has arrived, y how much has left, z 1 during a change. The change always finishes, because a share
// that stays halfway is a crown in checkers for as long as the camera stands still.
float4 _ZxLodNow;
// Band: z..w where small plants thin out at the end of their reach. Eye: where it was measured from.
float4 _ZxLodBand;
float4 _ZxLodEye;

// x how much of this version has arrived, y how much has left.
float2 ZxLodShare(float3 root)
{
    float2 s = _ZxLodNow.z > 0.5 ? _ZxLodNow.xy : float2(1, 0);
    if (_ZxLodBand.w > 0.0) s.y = max(s.y, saturate((distance(root, _ZxLodEye.xyz) - _ZxLodBand.z) / (_ZxLodBand.w - _ZxLodBand.z)));
    return s;
}

// Leaves change spray by spray: the new ones open first, then the old ones close, so the crown never thins.
float ZxLodSpray(float3 root, float roll)
{
    float2 s = ZxLodShare(root);
    return smoothstep(roll * 0.5, roll * 0.5 + 0.25, s.x) * (1.0 - smoothstep(0.25 + roll * 0.5, 0.5 + roll * 0.5, s.y));
}

// Solid parts change grain by grain. Both versions ask the same grain, so together they always cover the place.
void ZxLodGrain(float3 root, float3 world)
{
    if (_ZxLodNow.z < 0.5 && _ZxLodBand.w <= 0.0) return;
    float2 s = ZxLodShare(root);
    float4 c = mul(UNITY_MATRIX_VP, float4(world, 1));
    float2 pixel = floor((c.xy / c.w * 0.5 + 0.5) * _ScreenParams.xy);
    float n = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) * 0.998 + 0.001;
    clip(min(s.x - n, n - s.y));
}

// Under water nothing flutters: a slow swell travels up each stem and across the meadow, and what a swimmer passes
// through leans out of the way.
float3 ZxCurrent(float3 root, float3 world, float weight)
{
    float t = _Time.y;
    float h = max(0.0, world.y - root.y);
    float reach = weight * h / (1.0 + 0.16 * h);
    float roll = dot(root.xz, float2(0.19, 0.13));
    float own = ZxHash(floor(root.xz * 1.3) + 2.0) * 3.0;
    float drift = (ZxNoise(root.xz * 0.05 + t * 0.05) - 0.35) * 0.30;
    float a = sin(t * 0.62 + roll - h * 0.62 + own * 0.35), b = sin(t * 0.91 + roll * 1.6 - h * 1.05 + own);
    float3 shift = float3(0.83, 0, 0.55) * (a * 0.115 + drift) + float3(-0.55, 0, 0.83) * (b * 0.075);
    shift *= reach;
    float3 from = world - (_ZxPlayerPos.xyz + float3(0, 0.8, 0));
    from.y *= 0.8;
    float d = length(from);
    if (_ZxPlayerPos.w > 0.5 && d < 1.5)
        shift.xz += from.xz / max(length(from.xz), 0.15) * pow(1.0 - d / 1.5, 1.4) * 0.62 * weight * saturate(h * 2.0);
    shift.y -= dot(shift.xz, shift.xz) / max(0.6, 2.0 * h);
    return shift;
}

// World-space offset for a vertex: slow gusts rolling across the valley plus a light flutter of the leaves.
float3 ZxFoliageWind(float3 root, float3 world, float weight)
{
    if (_WindStrength < 0.0) return ZxCurrent(root, world, weight);
    float t = _Time.y;
    float gust = ZxNoise(root.xz * 0.045 - _ZxAirTravel.xy * 0.55);
    float h = max(0.0, world.y - root.y);
    // The same gust that lays the grass over (ZxGust) crosses the crown from side to side. The taller the plant, the later
    // it gives way: read against the wind, the map is what it was a moment ago.
    float front = ZxGust(lerp(root.xz, world.xz, 0.7) + _ZxWind.xy * min(h * 0.5, 5.0));
    float sway = ((gust - 0.3) * 0.5 + (front - 0.35) * 1.7) * (0.55 + _ZxWind.z * 0.8);
    float bend = weight * (0.03 + 0.016 * h) * _WindStrength;
    float flutter = sin(t * 2.9 + dot(world.xz, float2(0.83, 1.27)) + root.x) * (0.10 + 0.30 * front);
    return float3(_ZxWind.x, 0, _ZxWind.y) * sway * bend + float3(flutter, 0, flutter * 0.6) * bend * 0.35;
}

// How laden a tree is (0..1): its own roll plus a slow drift across the orchards. Fruit whose rank (TEXCOORD0.x)
// is above it collapses into its own center and disappears, so trees sharing a mesh carry different amounts.
float ZxFruitDensity(float3 root)
{
    float own = ZxHash(floor(root.xz * 0.37) + 1.7);
    float drift = ZxNoise(root.xz * 0.02 + 3.3);
    return saturate(lerp(0.30, 1.0, own) * lerp(0.7, 1.2, drift));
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
    return lerp(float3(0.72, 0.93, 1.06), float3(1.17, 1.02, 0.72), warmth) * (0.90 + h * 0.15);
}

#endif
