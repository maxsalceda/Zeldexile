#ifndef ZELDEXILE_TOON_LIGHTING
#define ZELDEXILE_TOON_LIGHTING

#include "Atmosphere.cginc"
#ifdef ZX_MATTER
#include "Matter.cginc"
static float3 zxLean = 0;  // how the skin of the piece leans away from its face
static float3 zxAt = 0;
static float zxCornered = 1; // how much of the shade of the corners it takes
static float zxCleft = 1;  // how open it is: 0 at the bottom of a joint

// Dress the pixel in a skin: colour, relief and the shade of its clefts and of the corner it sits in.
void ZxDress(ZxSkin s, float deep, inout float3 albedo)
{
    albedo *= s.tint * lerp(1.0, s.cleft, 0.45);
    zxLean = s.lean * deep;
    zxCleft = s.cleft;
}
#endif

fixed4 _Color;
fixed4 _ShadowTint;
fixed4 _RimColor;
half _BandSoftness;
half _Specular;

struct Input
{
    float4 color : COLOR;
    float3 worldPos;
    float3 worldNormal;
#ifdef ZX_FOLIAGE_SURFACE
    float4 foliage;
    float4 paint;
#endif
};

// Albedo from color x vertex color, darkened when wet; cloud shadow travels in Gloss, specular strength in Specular.
void ToonSurf (Input IN, inout SurfaceOutput o)
{
    float up = saturate(IN.worldNormal.y);
    ZxEnter(IN.worldPos);
#ifdef ZX_MATTER
    zxAt = IN.worldPos;
#endif
    float wet = _ZxWetness * (1.0 - zxRoom);
    float3 albedo = _Color.rgb * IN.color.rgb * ZxContactShade(IN.worldPos, IN.worldNormal);
    albedo *= lerp(1.0, 0.68, wet * (0.4 + 0.6 * up));
    o.Albedo = albedo;
    o.Gloss = ZxCloudShadow(IN.worldPos);
    o.Specular = _Specular + wet * 0.35 * up;
    o.Alpha = 1;
}

// Light bands: soft terminator, tinted shadow side (scaled by ambient for night), a faint second band,
// a hard specular glint (wet surfaces shine) and a rim on the lit side only.
// Every toon surface is opaque, so Alpha below 1 widens the terminator instead: weathered stone turns
// away from the sun gradually, the way the ground does, while leaves and cloth keep their crisp band.
// How much each leaf of a crown turns towards the light or away from it, so that the edge of the shade runs along leaves.
static half zxTurn = 0.0;

half4 LightingToon (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
{
#ifdef ZX_MATTER
    half3 face = s.Normal;
    s.Normal = normalize(face + zxLean);
    half3 carve = s.Normal - face;
    half cut = clamp(dot(carve, lightDir), -0.5, 0.5);
#endif
    half ndl = dot(s.Normal, lightDir) + zxTurn;
    half band = lerp(0.42, _BandSoftness, s.Alpha);
#ifdef UNITY_PASS_FORWARDADD
    // Extra lights (camp fires, lamps) only add their lit band, faded by distance. Adding the shadow side here
    // would brighten the whole screen rectangle the light covers.
    half3 added = s.Albedo * _LightColor0.rgb * smoothstep(-0.02, band, ndl) * atten;
#ifdef ZX_MATTER
    added *= (1.0 + 0.9 * cut) * lerp(1.0, zxCleft, 0.4);
#endif
    return half4(added, 1);
#else
    half shadow = smoothstep(0.35, 0.65, atten) * s.Gloss;
    half lit = smoothstep(lerp(-0.14, -0.02, s.Alpha), band, ndl) * shadow;

    // Stone keeps a near-neutral grey in shade instead of the violet of the painted foliage.
    half3 tint = lerp(_ShadowTint.rgb, half3(0.64, 0.65, 0.70), (1.0 - s.Alpha) * 0.85);
    half3 shadowSide = s.Albedo * tint * ZxAmbientFor(s.Normal);
    half3 litSide = s.Albedo * _LightColor0.rgb;
#ifdef ZX_MATTER
    // Relief reads in the flat of the light and in the shade, not only along the edge between them.
    half nook = 1.0;
    UNITY_BRANCH
    if (zxCornered > 0.0) nook = lerp(1.0, ZxNookAt(zxAt), zxCornered);
    litSide *= (1.0 + 0.95 * cut) * lerp(1.0, nook, 0.42);
    shadowSide *= (1.0 + 0.85 * clamp(dot(carve, half3(0.36, 0.80, 0.48)), -0.5, 0.5)) * nook * lerp(1.0, zxCleft, 0.5);
#endif
    half3 c = lerp(shadowSide, litSide, lit);
    c += litSide * smoothstep(0.6, 0.6 + band, ndl) * 0.08 * shadow;

    half3 h = normalize(lightDir + viewDir);
    c += _LightColor0.rgb * smoothstep(0.93, 0.93 + band * 0.5, dot(s.Normal, h)) * s.Specular * lit;

    half rim = 1.0 - saturate(dot(normalize(viewDir), s.Normal));
    c += _RimColor.rgb * _LightColor0.rgb * smoothstep(0.62, 0.62 + band, rim) * lit * _RimColor.a;

    return half4(c, 1);
#endif
}

void ToonFinal (Input IN, SurfaceOutput o, inout fixed4 color)
{
#ifdef UNITY_PASS_FORWARDADD
    color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
#else
    color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
#endif
}

#endif
