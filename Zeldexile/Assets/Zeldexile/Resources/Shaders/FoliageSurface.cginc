#ifndef ZELDEXILE_FOLIAGE_SURFACE
#define ZELDEXILE_FOLIAGE_SURFACE

#include "Foliage.cginc"
#define ZX_FOLIAGE_SURFACE
#if defined(ZX_STONES) || defined(ZX_HEWN)
// Loose blocks near the eye wear the broken rock of the cliffs they fell from.
#define ZX_MATTER
#endif
#include "ToonLighting.cginc"

// Leaf edges are handed to the multisampling as coverage (AlphaToMask), so they slide between pixels instead of
// switching them. _ZxCoverage is 1 while the main camera multisamples; everywhere else the cut stays hard.
static float zxCover = 1.0;
float _ZxCoverage;
#if defined(UNITY_PASS_SHADOWCASTER) && !defined(SHADOWS_CUBE)
// With AlphaToMask the alpha of the shadow pass counts too, and the stock macro returns zero.
#undef SHADOW_CASTER_FRAGMENT
#define SHADOW_CASTER_FRAGMENT(i) return float4(1, 1, 1, 1);
#endif

void FoliageFinal(Input IN, SurfaceOutput o, inout fixed4 color)
{
    ToonFinal(IN, o, color);
    color.a = zxCover;
}

#ifdef ZX_TREE_TEXTURES
// Painted by Tools/Arvores/pintar_texturas.py. R = tone (0.5 neutral), G = veins and lit edges,
// B = a roll per leaf or plate, A = cutout (leaves only).
sampler2D _LeafTex;
sampler2D _HeartTex;
sampler2D _BarkTex;
// The modelled trees (Tools/Arvores/modelos). Their sprays carry colour, half = the mean of the crown. Timber: the bark of each
// model, colour the same way and A = how open it is; relief = where its surface looks, in the axes of the tree.
sampler2D _TimberTone;
sampler2D _TimberRelief;
half _Modelled;
#endif

#ifdef ZX_HEWN
// Painted by Tools/Pedras. Tone: R = light and dark of the stone (0.5 neutral), G = moss, B = how open it is (0 in a cleft).
// Relief: where the modelled surface looks, in the axes of the stone.
sampler2D _HewnTone;
sampler2D _HewnRelief;
#endif

// The pattern follows the tree, even when wind bends its crown. The part code is
// constant on each triangle. UV0.x stores leaf exposure, fruit rank or moss cover.
void FoliageVert(inout appdata_full v, out Input o)
{
    UNITY_INITIALIZE_OUTPUT(Input, o);
    float3 root = ZxFoliageRoot();
#ifdef ZX_HEWN
    float2 mark = float2(0.0, -4.0);
    o.paint = v.texcoord;
#else
    float2 mark = v.texcoord.xy;
    v.vertex.xyz = ZxFruitVertex(v.vertex.xyz, mark, v.texcoord1.xyz, root);
#endif
#ifdef ZX_TREE_TEXTURES
#if defined(UNITY_PASS_SHADOWCASTER)
    if (!any(unity_LightShadowBias))
#endif
    if (v.texcoord2.w > 0.5)
        v.vertex.xyz = lerp(v.texcoord1.xyz, v.vertex.xyz, ZxLodSpray(root, frac(v.texcoord2.w * 17.31 + dot(v.texcoord1.xyz, 3.7))));
#endif
    o.foliage = float4(v.vertex.xyz, mark.y);
    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
    float3 wind = ZxFoliageWind(root, world, v.color.a);
    float breeze = ZxWindAt(root.xz);
    if (_WindStrength > 0.0)
    {
#ifdef ZX_TREE_TEXTURES
        bool tuft = v.texcoord2.w > 0.5;
        wind += ZxFoliageYield(root, world, v.color.a, tuft ? v.texcoord2.z : 0.0, tuft ? v.texcoord2.w * 57.0 : dot(world, 2.1));
#else
        wind += ZxFoliageYield(root, world, v.color.a, 0.5, dot(world, 2.1));
#endif
    }
    if (mark.y == -2.0)
    {
        // The base of a spray moves with its branch. Its tips yield to gusts.
        float phase = dot(world.xz, float2(2.7, 3.5)) + world.y * 2.0;
        float wag = sin(_Time.y * 4.6 + phase) * breeze * mark.x * _WindStrength;
        wind += float3(_ZxWind.x, 0.68, _ZxWind.y) * wag * 0.045;
    }
#ifdef ZX_TREE_TEXTURES
    o.paint = v.texcoord2;
    if (v.texcoord2.w > 0.5)
    {
        // Each tuft has its own beat; its free end travels further than its stem.
        float beat = _Time.y * 3.1 + v.texcoord2.w * 40.0 + dot(root.xz, float2(0.7, 1.3));
        float stir = (sin(beat) + 0.4 * sin(beat * 2.3 + 1.0)) * (0.35 + breeze) * v.texcoord2.z * _WindStrength;
        // Far away the flutter is smaller than a pixel: there it would only make the crown sparkle.
        stir *= 1.0 - 0.85 * smoothstep(18.0, 70.0, distance(world, _WorldSpaceCameraPos));
        wind += float3(_ZxWind.x, 0.55, _ZxWind.y) * stir * 0.032;
    }
    else if (mark.y > 0.5)
    {
        // Fruit hangs from its stem: whole, it swings slower than the leaves around it.
        float swing = sin(_Time.y * 2.2 + mark.x * 60.0 + root.x) * (0.3 + breeze) * _WindStrength;
        wind += float3(_ZxWind.x, 0.1, _ZxWind.y) * swing * 0.016;
    }
#if defined(UNITY_PASS_SHADOWCASTER)
    // The shadow comes from the simpler version of the tree. Set back from the sun, it falls from one mass on
    // another and on the ground, never as straight-edged patches on the leaves that cast it. The depth pass of the
    // camera shares this code, without a bias, and stays exact.
    if (any(unity_LightShadowBias) && _WorldSpaceLightPos0.w == 0.0)
        wind -= _WorldSpaceLightPos0.xyz * clamp((world.y - root.y) * 0.22, 0.0, 0.6);
#endif
#endif
    v.vertex.xyz += mul((float3x3)unity_WorldToObject, wind);
    float3 tint = ZxFoliageTint(root);
    // Keep orange fruit and warm bark distinct from the temperature of the grove.
    // So do the trees in flower (TEXCOORD1.w = 2): pink stays pink in a cold grove and in a warm one.
    v.color.rgb *= lerp(tint, 1.0, mark.y < -2.5 || mark.y > 0.5 ? 0.75 : v.texcoord1.w > 1.5 ? 0.82 : 0.0);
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

    // Every block came off the cliffs of the valley: their pale limestone, in a tone of its own.
    float tone = dot(o.Albedo, float3(0.32, 0.55, 0.13)) * 2.1;
    float own = ZxHash(floor(ZxFoliageRoot().xz * 0.7) + 3.1);
    o.Albedo = lerp(o.Albedo, lerp(float3(0.56, 0.57, 0.59), float3(0.75, 0.71, 0.64), own) * tone, 0.78);
    float3 bite = 1.0;
#ifdef ZX_MATTER
    float away = distance(w, _WorldSpaceCameraPos);
    float handy = 1.0 - smoothstep(34.0, 70.0, away);
    zxCornered = 1.0 - smoothstep(30.0, 44.0, away);
    UNITY_BRANCH
    if (handy > 0.0)
    {
        ZxSkin skin = ZxFaint(ZxSkinAround(w + own * 5.0, n, ZX_ROCK, 2.7), handy);
        bite = skin.tint * lerp(1.0, skin.cleft, 0.5);
        rock = lerp(rock, lerp(1.0, rock, 0.35) * bite, handy);
        zxLean = skin.lean * 1.2;
        zxCleft = skin.cleft;
        grain = lerp(grain, skin.high, 0.6 * handy);
        mottling += (0.5 - skin.high) * 0.34 * handy;
    }
#endif

    float cover = IN.color.a;
    float damp = 1.0 - smoothstep(0.05, 1.3, w.y - ZxFoliageRoot().y);
    // Moss settles on the shelves and the damp foot, in crumbling patches rather than painted blots.
    float moss = smoothstep(0.66, 0.88, mottling * 0.72 + grain * 0.28 + cover * 0.42 + damp * 0.12 - (1.0 - up) * 0.18);
    float3 green = lerp(float3(0.30, 0.41, 0.22), float3(0.57, 0.63, 0.31), grain);
    float wet = lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
    float3 stone = o.Albedo * rock;
    float3 near = lerp(stone, green * wet * lerp(1.0, bite, 0.6), moss * 0.62);
    float3 distant = o.Albedo * lerp(float3(1.0, 0.99, 0.96), float3(0.93, 1.22, 0.74), cover * 0.55);
    o.Albedo = lerp(distant, near, fade);
    // A little warm light bounced from the ground keeps shaded faces grey instead of violet.
    o.Emission = o.Albedo * float3(0.06, 0.05, 0.035) * ZxAmbientFor(n);
    o.Specular *= 0.2;
    o.Alpha = 0.22;
}

#ifdef ZX_HEWN
// A modelled stone: its cracks and worn edges come from the painting, its colour from the limestone of the valley,
// so it belongs with the cliffs and the other boulders. The grain of the cliffs shows only near the eye.
void ZxHewnStone(Input IN, inout SurfaceOutput o)
{
    float3 w = IN.worldPos;
    float3 n = normalize(IN.worldNormal);
    float3 paint = tex2D(_HewnTone, IN.paint.xy).rgb;
    float3 bent = normalize(mul((float3x3)unity_ObjectToWorld, tex2D(_HewnRelief, IN.paint.xy).xyz * 2.0 - 1.0));
    float away = distance(w, _WorldSpaceCameraPos);
    // Far off it settles into the quieter tone of the other boulders.
    float far = smoothstep(35.0, 120.0, away);
    bent = normalize(lerp(bent, n, far * 0.45));
    paint.r = lerp(paint.r, 0.5, far * 0.45);
    zxLean = bent - n;
    zxCleft = paint.b;
    float up = saturate(bent.y);
    float3 root = ZxFoliageRoot();
    float own = ZxHash(floor(root.xz * 0.7) + 3.1);
    float broad = ZxNoise(float2(w.x + w.z * 0.6, w.y * 1.6 - w.z * 0.3) * 0.42 + own * 9.0);
    float fine = ZxNoise(float2(w.x - w.z * 0.7, w.y + w.z * 0.5) * 2.3);

    float light = dot(o.Albedo, float3(0.32, 0.55, 0.13)) * 2.1;
    float3 stone = lerp(float3(0.56, 0.57, 0.59), float3(0.75, 0.71, 0.64), own) * light;
    stone *= lerp(float3(0.88, 0.91, 0.97), float3(1.10, 1.04, 0.95), smoothstep(0.28, 0.66, broad));
    stone *= lerp(0.94, 0.78, far);
    stone *= (0.42 + 1.16 * paint.r) * lerp(0.66, 1.0, paint.b);
    float3 bite = 1.0;
    float high = fine;
    float handy = 1.0 - smoothstep(34.0, 70.0, away);
    zxCornered = 1.0 - smoothstep(30.0, 44.0, away);
    UNITY_BRANCH
    if (handy > 0.0)
    {
        ZxSkin skin = ZxFaint(ZxSkinAround(w + own * 5.0, n, ZX_ROCK, 2.7), handy * 0.6);
        bite = skin.tint * lerp(1.0, skin.cleft, 0.4);
        zxLean += skin.lean * 0.7;
        zxCleft *= skin.cleft;
        high = lerp(high, skin.high, 0.5 * handy);
    }

    // The moss of the painting, and a little that settles by itself on shelves and at the damp foot.
    float damp = 1.0 - smoothstep(0.05, 1.1, w.y - root.y);
    float settled = smoothstep(0.80, 0.98, up * 0.52 + broad * 0.34 + fine * 0.18 + damp * 0.10 + own * 0.10 - paint.b * 0.06);
    // Near the eye it is made of little cushions, thinning out where the patch ends; far away only the patch is left.
    float tuft = 0.5, spread = paint.g;
    float pixel = max(length(ddx(w)), length(ddy(w)));
    float close = 1.0 - smoothstep(0.008, 0.035, pixel);
    UNITY_BRANCH
    if (close > 0.0)
    {
        float3 q = w + own * 3.0;
        float3 side = abs(n);
        float2 flat = side.y > max(side.x, side.z) ? q.xz : side.x > side.z ? q.zy : q.xy;
        float cushion = ZxNoise(mul(float2x2(0.80, 0.60, -0.60, 0.80), flat) * 9.0) * 0.36 + ZxNoise(mul(float2x2(0.28, 0.96, -0.96, 0.28), flat) * 21.0 + 4.7) * 0.36
            + ZxNoise(mul(float2x2(0.92, -0.39, 0.39, 0.92), flat) * 53.0 + 1.3) * 0.28;
        tuft = lerp(0.5, saturate((cushion - 0.5) * 1.7 + 0.5), close);
        spread = lerp(paint.g, tex2Dbias(_HewnTone, float4(IN.paint.xy, 0.0, 4.5)).g * 0.75 + paint.g * 0.25, close);
    }
    // Bites a hand wide or more break the outline of a patch, so none keeps the clean shape it was painted with.
    float gnaw = ZxNoise(float2(w.x * 0.82 + w.z * 0.71 + own * 5.0, w.y * 0.93 - w.x * 0.42 + w.z * 0.35) * 4.6);
    spread *= lerp(0.30, 1.12, smoothstep(0.22, 0.60, gnaw));
    float moss = max(smoothstep(0.40, lerp(0.62, 0.50, close), spread * 0.92 + ((fine - 0.5) * 0.40 + (tuft - 0.5) * 0.85) * saturate(spread * 3.0)), settled * 0.8 * saturate(0.4 + tuft * 1.2));
    float3 green = lerp(float3(0.27, 0.36, 0.19), float3(0.57, 0.62, 0.31), saturate(fine * 0.45 + paint.r * 0.4 + (high - 0.5) * 0.3 + (tuft - 0.5) * 1.3 + 0.08));
    float wet = lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
    o.Albedo = lerp(stone * bite, green * light * wet * lerp(0.7, 1.0, paint.b) * lerp(1.0, bite, 0.35), moss * 0.80);
    // It lies over the cracks instead of letting them show through.
    zxLean = lerp(zxLean, bent - n + float3(0.0, (tuft - 0.5) * 0.7, 0.0), moss * 0.7);
    o.Emission = o.Albedo * float3(0.06, 0.05, 0.035) * ZxAmbientFor(bent);
    o.Specular *= 0.2;
    o.Alpha = 0.22;
}
#endif

#ifdef ZX_TREE_TEXTURES
// The skin of a fruit, painted around it. d: direction from its middle (y toward the stem).
void ZxFruitSkin(Input IN, inout SurfaceOutput o)
{
    float3 d = normalize(IN.paint.xyz);
    float kind = IN.paint.w;
    float roll = frac(IN.color.a * 37.7);
    float close = 1.0 - smoothstep(0.03, 0.16, length(fwidth(d)));
    // A flat chart of each half, so the pattern has no poles at the sides that are seen most.
    float2 q = d.xz / (1.0 + abs(d.y)) * (d.y < 0.0 ? 1.0 : -1.0) + roll * 7.0;
    float3 base = o.Albedo;
    float gleam;
    if (kind < 0.25)
    {
        // Orange: pores that break the gleam, a deeper underside and some green left by the stem.
        float pore = smoothstep(0.50, 0.80, ZxNoise(q * 46.0)) * close;
        float mottle = ZxNoise(q * 5.0);
        base *= lerp(float3(0.93,0.66,0.60), float3(1.08,1.08,1.0), saturate(d.y * 0.5 + 0.62)) * (0.94 + 0.12 * mottle);
        base = lerp(base, float3(0.50,0.56,0.12), smoothstep(0.70, 1.0, d.y + (mottle - 0.5) * 0.16) * (0.35 + 0.5 * roll));
        base *= 1.0 - 0.13 * pore;
        gleam = 0.26 * (1.0 - 0.6 * pore);
    }
    else if (kind < 0.35)
    {
        // Pear: greener at the neck, blushed where the sun found it, with fine brown freckles.
        float freckle = smoothstep(0.66, 0.92, ZxNoise(q * 64.0)) * close;
        float blush = saturate(dot(d.xz, float2(cos(roll * 6.28), sin(roll * 6.28))) * 1.2 - 0.15 + (ZxNoise(q * 4.0) - 0.5) * 0.5);
        base = lerp(base, base * float3(0.80,0.98,0.72), smoothstep(0.1, 0.9, d.y));
        base = lerp(base, float3(0.88,0.36,0.15), blush * 0.55 * step(0.35, roll));
        base *= lerp(1.0, float3(0.62,0.50,0.38), freckle * 0.5);
        gleam = 0.20;
    }
    else
    {
        // Cone of the araucaria: rows of pointed scales.
        float2 s = float2(atan2(d.z, d.x) * 2.2282, d.y * 5.5);
        s.x += floor(s.y) * 0.5;
        float2 f = frac(s) - 0.5;
        float tip = 1.0 - saturate(abs(f.x) * 1.5 + abs(f.y) * 0.9);
        base *= lerp(0.45, 1.35, smoothstep(0.1, 0.75, tip));
        gleam = 0.05;
    }
    o.Albedo = base;
    o.Specular = gleam + 0.15 * _ZxWetness;
    // Round and waxy: it turns from light to shade gradually, and light scatters inside it.
    o.Alpha = 0.15;
    float back = saturate(dot(normalize(IN.worldPos - _WorldSpaceCameraPos), _ZxSunDir.xyz));
    o.Emission = base * saturate(_ZxSunDir.y * 4.0) * o.Gloss * (0.09 + 0.14 * back * back);
}

// Trunk and limbs of a modelled tree: its own bark, with the grain of the painted one laid over it at arm's length.
void ZxModelledTimber(Input IN, inout SurfaceOutput o, float2 dx, float2 dy, float3 fx, float3 fy)
{
    ToonSurf(IN, o);
    float3 p = IN.foliage.xyz;
    float3 n = normalize(IN.worldNormal);
    half4 paint = tex2Dgrad(_TimberTone, IN.paint.xy, dx, dy);
    float3 bent = tex2Dgrad(_TimberRelief, IN.paint.xy, dx, dy).xyz * 2.0 - 1.0;
    bent.x *= IN.paint.z;
    bent = normalize(mul((float3x3)unity_ObjectToWorld, bent));
    float away = distance(IN.worldPos, _WorldSpaceCameraPos);
    float handy = 1.0 - smoothstep(5.0, 16.0, away);
    float3 bark = o.Albedo * lerp(1.0, paint.rgb * 2.0, 0.85);
    // Object axes choose the side, so the grain does not jump as the tree turns on its spot.
    float3 side = abs(cross(fx, fy));
    bool across = side.x > side.z;
    float2 lay = float2(0.95, 0.50);
    half4 grain = tex2Dgrad(_BarkTex, (across ? p.zy : p.xy) * lay, (across ? fx.zy : fx.xy) * lay, (across ? fy.zy : fy.xy) * lay);
    bark *= lerp(1.0, lerp(float3(0.92,0.97,1.04), float3(1.08,1.01,0.95), grain.b) * (0.56 + grain.r * 0.88) + grain.g * 0.22, handy * 0.8);
    bark *= lerp(0.62, 1.0, paint.a);
    float3 lean = bent - n;
    bark *= 1.0 + 0.55 * clamp(dot(lean, float3(0.36,0.80,0.48)), -0.6, 0.6);
#if !defined(UNITY_PASS_FORWARDADD)
    zxTurn = clamp(dot(lean, _WorldSpaceLightPos0.xyz), -0.6, 0.6) * 0.8;
#endif
    float damp = 1.0 - smoothstep(0.1, 2.2, p.y);
    float north = saturate(dot(n, float3(0.35,0.35,0.87)));
    float moss = smoothstep(0.66, 0.84, ZxNoise(p.xz * 2.1 + p.y * float2(1.3,0.7)) * 0.55 + damp * 0.30 + north * 0.20 + dot(paint.rgb, 0.05));
    float light = dot(paint.rgb, 0.6667);
    bark = lerp(bark, float3(0.20,0.33,0.11) * (0.35 + 0.65 * light) * (0.8 + grain.b * 0.4), moss * 0.62);
    o.Albedo = bark * lerp(float3(0.56,0.62,0.58), 1.0, smoothstep(-0.1, 0.75, p.y));
    o.Specular *= 0.12;
    o.Alpha = 0.6;
}

// Leaf tufts and bark of the near trees. Returns false for the parts without a texture (the dark core, fruit).
bool ZxTreePaint(Input IN, inout SurfaceOutput o)
{
    float kind = IN.paint.w;
    if (abs(kind) < 0.5) return false;
    float2 uv = IN.paint.xy;
    // The heart of a crown has no layout of its own: leaves are laid on it from the nearest side.
    float3 place = IN.foliage.xyz * IN.paint.x;
    float3 px = ddx(place), py = ddy(place);
    float2 dx = ddx(uv), dy = ddy(uv);
    float3 fx = ddx(IN.foliage.xyz), fy = ddy(IN.foliage.xyz);
    UNITY_BRANCH
    if (kind < -2.5)
    {
#if !defined(UNITY_PASS_SHADOWCASTER)
        ZxModelledTimber(IN, o, dx, dy, fx, fy);
#endif
        return true;
    }
    UNITY_BRANCH
    if (kind < -1.5)
    {
#if !defined(UNITY_PASS_SHADOWCASTER)
        ToonSurf(IN, o);
        float3 side = abs(IN.worldNormal);
        half4 h = side.y > side.x && side.y > side.z ? tex2Dgrad(_HeartTex, place.xz, px.xz, py.xz)
            : side.x > side.z ? tex2Dgrad(_HeartTex, place.zy, px.zy, py.zy) : tex2Dgrad(_HeartTex, place.xy, px.xy, py.xy);
        o.Albedo *= lerp(float3(0.88,0.97,1.02), float3(1.06,1.02,0.90), h.b) * (0.22 + h.r * 1.75 + h.g * 0.2);
        o.Specular *= 0.1;
#endif
        return true;
    }
    UNITY_BRANCH
    if (kind > 0.5)
    {
        // A touch softer than the screen could show: painted veins at the very limit sparkle with every step.
        half4 t = tex2Dgrad(_LeafTex, uv, dx * 1.3, dy * 1.3);
        float cover = saturate((t.a - 0.42) / max(fwidth(t.a), 0.001) + 0.5);
#if defined(UNITY_PASS_SHADOWCASTER)
        if (!any(unity_LightShadowBias))
#endif
        {
            // A spray seen from its edge would smear its leaves into a streak: it thins out leaf by leaf instead,
            // and the sprays behind it, which face the eye, take its place.
            float3 plane_ = normalize(cross(ddy(IN.worldPos), ddx(IN.worldPos)));
            float3 toEye = _WorldSpaceCameraPos - IN.worldPos;
            float away = length(toEye);
            // Half-covered leaves look dotted up close, so there the change is quick.
            // Kind 3 and up lies on the ground: dead leaves are meant to be seen from the side.
            cover *= kind > 3.0 ? 1.0 : saturate((abs(dot(plane_, toEye / max(away, 0.001))) - 0.09 - t.b * 0.20) / lerp(0.02, 0.17, smoothstep(2.0, 9.0, away)));
        }
#if !defined(UNITY_PASS_SHADOWCASTER)
        if (_ZxCoverage > 0.5)
        {
            clip(cover - 0.05);
            zxCover = cover;
        }
        else
#endif
        clip(cover - 0.5);
#if !defined(UNITY_PASS_SHADOWCASTER)
        ToonSurf(IN, o);
        float3 dye = 1.0;
        if (_Modelled > 0.5)
        {
            // Light and dark of the photographed spray go through the same masses as the painted ones; its colour stays.
            float tone = dot(t.rgb, 0.3333);
            dye = lerp(1.0, clamp(t.rgb / max(tone, 0.05), 0.4, 1.8), 0.85);
            t.rgb = half3(tone, saturate((tone - 0.58) * 1.6), saturate(0.5 + (tone - 0.5) * 0.9));
        }
        float exposure = IN.color.a;
        float roll = frac(kind);
        // A crown is painted like the rest of the valley: a few flat masses, sunlit, plain and deep, whose edges run along
        // the leaves. The modelling of each leaf only shows at arm's length; further off it would read as fur.
        float calm = smoothstep(3.0, 20.0, distance(IN.worldPos, _WorldSpaceCameraPos));
        float turn = (t.b - 0.5) * 0.20 + (t.r - 0.45) * 0.62;
        float light = exposure * 0.86 + 0.07 + turn * (1.0 - 0.45 * calm);
        float sunlit = smoothstep(0.55, 0.65, light), deep = 1.0 - smoothstep(0.25, 0.37, light);
        float3 hue = lerp(float3(0.95,0.99,0.95), float3(1.10,1.03,0.80), sunlit);
        hue = lerp(hue, float3(0.62,0.79,0.88), deep);
        // Flowers (kind 2 and up) are not leaves: the sun does not yellow them and their shade keeps the hue.
        float petals = step(1.995, kind);
        o.Albedo *= dye;
        float3 bloom = lerp(float3(0.96,0.95,0.97), float3(1.07,1.02,0.96), sunlit);
        hue = lerp(hue, lerp(bloom, _Modelled > 0.5 ? float3(0.82,0.66,0.78) : float3(0.70,0.66,0.84), deep), petals);
        hue *= lerp(float3(0.97,1.0,1.02), float3(1.04,1.0,0.94), t.b * 0.6 + roll * 0.4);
        float tone = lerp(0.24 + t.r * 1.62, 0.97, 0.18 + 0.52 * calm);
        o.Albedo = o.Albedo * hue * tone + o.Albedo * lerp(float3(0.60,0.52,0.26), float3(0.46,0.42,0.44), petals) * t.g * (0.25 + 0.75 * sunlit) * (1.0 - 0.6 * calm);
        o.Albedo = lerp(dot(o.Albedo, float3(0.30,0.59,0.11)), o.Albedo, lerp(0.84, 0.97, petals)) * 0.94;
        zxTurn = turn * 0.85;
        float back = saturate(dot(normalize(IN.worldPos - _WorldSpaceCameraPos), _ZxSunDir.xyz));
        float sun = saturate(_ZxSunDir.y * 4.0) * o.Gloss;
        o.Emission = sun * o.Albedo * (float3(0.05,0.085,0.055) + float3(0.30,0.24,0.05) * back * back * (0.25 + 0.75 * saturate(light)));
        o.Specular = o.Specular * 0.14 + _ZxWetness * 0.08;
#endif
        return true;
    }
#if !defined(UNITY_PASS_SHADOWCASTER)
    ToonSurf(IN, o);
    half4 b = tex2Dgrad(_BarkTex, uv, dx, dy);
    float y = IN.foliage.y;
    // Plates differ in warmth; moss climbs the damp foot and the side away from the sun.
    float3 tint = lerp(float3(0.82,0.92,1.10), float3(1.14,1.02,0.90), b.b);
    float3 wood = o.Albedo * tint * (0.34 + b.r * 1.36) + o.Albedo * float3(0.62,0.54,0.44) * b.g;
    bool great = kind < -1.1;
    if (great) o.Alpha = 0.45;
    float damp = 1.0 - smoothstep(0.1, great ? 4.0 : 1.5, y);
    float north = saturate(dot(IN.worldNormal, float3(0.35,0.35,0.87)));
    float moss = smoothstep(0.62, 0.80, ZxNoise(IN.foliage.xz * 2.1 + y * float2(1.3,0.7)) * 0.55 + damp * 0.34 + north * 0.22 + b.r * 0.16);
    wood = lerp(wood, float3(0.20,0.33,0.11) * (0.5 + b.r) * (0.8 + b.b * 0.4), moss * 0.78);
    o.Albedo = wood * lerp(float3(0.56,0.62,0.58), 1.0, smoothstep(-0.1, 0.75, y));
    o.Specular *= 0.12;
#endif
    return true;
}
#endif

void FoliageSurf(Input IN, inout SurfaceOutput o)
{
#if defined(UNITY_PASS_SHADOWCASTER)
    if (!any(unity_LightShadowBias))
#endif
#ifdef ZX_TREE_TEXTURES
    if (IN.paint.w < 0.5)
#endif
    ZxLodGrain(ZxFoliageRoot(), IN.worldPos);
#ifdef ZX_TREE_TEXTURES
    if (ZxTreePaint(IN, o)) return;
#endif
    ToonSurf(IN, o);
#ifdef ZX_HEWN
    ZxHewnStone(IN, o);
    return;
#endif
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
#ifdef ZX_TREE_TEXTURES
        if (IN.paint.w > 0.1) ZxFruitSkin(IN, o);
        // Petals, stems and the star of the fruit keep their own color.
        else o.Specular *= 0.2;
        return;
#endif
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
    float3 hue = lerp(float3(0.60,0.82,0.98), float3(1.14,1.06,0.86), light);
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
