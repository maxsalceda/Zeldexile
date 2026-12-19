#ifndef ZX_HERO_INK_INCLUDED
#define ZX_HERO_INK_INCLUDED

// How much of the head's reviewed contour a hero vertex keeps (1) instead of the body's line (0). Skin keeps it whole
// from rest y 1388 mm up, so the chin, the jaw, the throat and the nape draw exactly as before, and on the neck
// (|x| under about 70 mm) it fades into the body's line down to 1360 mm. Everything else blends over 1388..1420 mm as
// the head starts: the collar's cloth and trim, which rise to 1420 mm, keep the body's line below that. Skin is read
// from the albedo under the vertex (mip 1, sharp enough for the thin trim): warm, redder than the trim's gold (hue
// below about 29 degrees) and light, which leaves out the dull beige and brown at the collar's corners.
float ZxKeepsHeadLine(sampler2D albedoMap, float2 uv, float3 rest)
{
    if (uv.x < -4.0) return 1.0; // hair locks
    float3 c = tex2Dlod(albedoMap, float4(uv, 0, 1)).rgb;
    float warmth = c.r - c.b;
    float skin = smoothstep(0.06, 0.16, warmth)
        * (1.0 - smoothstep(0.45, 0.53, (c.g - c.b) / max(warmth, 1e-3)))
        * smoothstep(0.70, 0.80, c.r);
    float neck = rest.y >= 1388.0 ? 1.0
        : smoothstep(1360.0, 1388.0, rest.y) * (1.0 - smoothstep(62.0, 78.0, abs(rest.x)));
    return max(smoothstep(1388.0, 1420.0, rest.y), skin * neck);
}

#endif
