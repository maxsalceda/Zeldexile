#ifndef ZX_HERO_SKIN_INCLUDED
#define ZX_HERO_SKIN_INCLUDED

// The hero's body skin: neck below the head's threshold, the open chest, the bare forearms and the fingers. The
// head (rest y 1388 mm and up) is excluded: its skin was reviewed as it is drawn. Skin is told from cloth by the
// albedo: around the texel (mip 3, so the painted tendon and collarbone strokes count as skin too) it must be warm,
// redder than the gold trim and light; the texel itself must still be warm and not gold, which keeps the cloth at
// a seam untouched. Rest position (mm) leaves out the boots' cuffs and the belt, whose tan leather reads as skin.
float ZxBodySkin(sampler2D albedoMap, float2 uv, float3 rest, float3 albedo)
{
    if (uv.x < -4.0 || rest.y >= 1388.0) return 0.0;
    float region = smoothstep(640.0, 700.0, rest.y)
        * max(smoothstep(160.0, 180.0, abs(rest.x)), smoothstep(1230.0, 1250.0, rest.y));
    float3 c = tex2Dlod(albedoMap, float4(uv, 0, 3)).rgb;
    float warm = c.r - c.b;
    float around = smoothstep(0.06, 0.16, warm)
        * (1.0 - smoothstep(0.45, 0.53, (c.g - c.b) / max(warm, 1e-3)))
        * smoothstep(0.70, 0.80, c.r);
    float own = albedo.r - albedo.b;
    float texel = smoothstep(0.02, 0.06, own) * (1.0 - smoothstep(0.50, 0.60, (albedo.g - albedo.b) / max(own, 1e-3)));
    return region * around * texel;
}

#endif
