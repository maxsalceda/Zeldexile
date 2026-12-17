#ifndef ZELDEXILE_HERO_EXPRESSION
#define ZELDEXILE_HERO_EXPRESSION

// x closes the lids, yz look toward the hero's right and up, w goes from smile to effort.
float4 _ZxFace;

// The fitted coordinates below refer to the original 4096-square Meshy painting.
// Use normalized UVs for sampling so a different import resolution keeps the same fit.
float2 ZxPortraitUV(float2 pixel)
{
    return float2(pixel.x, 4096.0 - pixel.y) / 4096.0;
}

float3 HeroExpression(float2 uv, float3 baseColor)
{
    // Take gradients before branching. Neighbouring fragments need not belong to
    // the same feature, particularly at distance and across the cheek UV seams.
    float2 dx = ddx(uv);
    float2 dy = ddy(uv);
    float2 pixel = float2(uv.x, 1.0 - uv.y) * 4096.0;
    // The painted tip of the right lash continues onto the temple UV island.
    bool temple = all(abs(pixel - float2(3081.0, 921.0)) < float2(15.0, 21.0));
    if (!temple && any(abs(pixel - float2(1927.0, 777.0)) > float2(125.0, 138.0))) return baseColor;

    // Both islands average 2.33 source texels per millimetre. Fade subpixel
    // expressions back to the filtered painting before the eye becomes a dot.
    float footprint = 1758.0 * sqrt(max(dot(dx, dx), dot(dy, dy)));
    float detail = 1.0 - smoothstep(2.4, 6.5, footprint);
    if (detail <= 0.0) return baseColor;
    float expression = clamp(_ZxFace.w, -1.0, 1.0);
    float2 mouth = pixel - float2(1996.335, 703.052);
    if (dot(mouth, mouth) < 3600.0)
    {
        // Tilt the corners along the original brush stroke. Its centre and the
        // surrounding chin stay put, even on the asymmetric side of the smile.
        float x = dot(mouth, float2(-0.32718, -0.28048)) + 1.0;
        float y = dot(mouth, float2(-0.27564, 0.32090));
        float arc = 0.5 + 2.1 * (x * x / 361.0);
        float corner = smoothstep(2.0, 18.0, abs(x)) * (1.0 - smoothstep(19.7, 23.5, abs(x)));
        corner *= 1.0 - smoothstep(2.5, 7.0, abs(y - arc));
        float lift = max(-expression, 0.0) * (1.13 + 0.023 * x) - max(expression, 0.0) * 2.35;
        if (abs(lift) * corner < 0.001) return baseColor;
        float2 sampleUV = uv + float2(1.53855, 1.79474) * (corner * lift / 4096.0);
        return lerp(baseColor, tex2Dgrad(_MainTex, sampleUV, dx, dy).rgb, detail);
    }

    // In each eye's frame x runs from nose to temple, y runs up. The two
    // independently fitted transforms account for the slight skew of the atlas.
    bool rightEye = pixel.x > 1921.0;
    float2 centre = rightEye ? float2(1975.556, 849.883) : float2(1866.303, 756.303);
    float2 d = pixel - centre;
    if (!temple && dot(d, d) > 3721.0) return baseColor;
    float2 q = rightEye
        ? float2(dot(d, float2(0.32778, 0.28126)), dot(d, float2(-0.26962, 0.32876)))
        : float2(dot(d, float2(-0.32632, -0.28027)), dot(d, float2(-0.28423, 0.31881)));
    if (temple)
    {
        // Match both edges meeting at vertex 22453 to their face coordinates
        // so the lash crosses the UV cut without a gap as the lids move.
        float2 offset = pixel - float2(3084.341, 924.979);
        float2 vertical = offset.y > 0.0 ? float2(-0.12375, -0.42457) : float2(-0.19186, -0.39716);
        q = float2(15.691, 3.107) + float2(-0.40, 0.19) * offset.x + vertical * offset.y;
    }
    if (q.y < -11.0 || q.y > 16.0) return baseColor;
    float2 outward = rightEye ? float2(1.79067, 1.46856) : float2(-1.73558, -1.54728);
    float2 upward = rightEye ? float2(-1.53195, 1.78536) : float2(-1.52574, 1.77642);
    float side = rightEye ? 1.0 : -1.0;
    float s = q.x / 18.0;
    float brow = 10.43 + s * (5.30 - s * (5.87 + 2.80 * s));
    float2 cheek = centre + outward * clamp(q.x, -13.0, 13.0) - upward * 10.8;
    // Ease the lower, inward slope of the painted brow when relaxed. Keep
    // its upper outline, the bridge of the nose and the hairline untouched.
    if (expression < 0.0 && q.x < -1.0 && q.y > brow)
    {
        float h = q.y - brow;
        float inner = smoothstep(-24.0, -21.0, q.x) * (1.0 - smoothstep(-11.0, -1.0, q.x));
        float arch = lerp(2.0, 4.9, smoothstep(7.0, 21.0, -q.x));
        float ease = smoothstep(0.0, 0.62, -expression) * inner * smoothstep(0.0, 0.85, h);
        ease *= 1.0 - smoothstep(arch - 0.85, arch + 0.85, h);
        float3 cheekTone = tex2Dgrad(_MainTex, ZxPortraitUV(cheek), dx, dy).rgb;
        baseColor = lerp(baseColor, cheekTone, ease * detail * 0.96);
    }

    float end = rightEye ? 23.5 : 19.9;
    float span = smoothstep(-18.8, -14.7, q.x) * (1.0 - smoothstep(end - 1.9, end, q.x));
    float outer = smoothstep(3.0, 14.0, q.x);
    float rim = -7.77 + s * (2.39 + s * (6.82 - 0.37 * s));
    float cover = brow + 0.86 * outer;
    if (rightEye && q.x > 15.0) cover = max(cover, 9.05);
    float aa = clamp(0.58 * footprint, 0.34, 1.15);
    float eyeMask = span * smoothstep(rim - 2.0, rim - 0.4, q.y + outer * 0.58)
                         * (1.0 - smoothstep(cover - 0.15, cover + 1.15, q.y));
    if (eyeMask <= 0.0) return baseColor;

    // Refract the painted iris within the fixed opening. The opposite signs in
    // the two frames give the eyes a common point of focus.
    float2 gaze = clamp(_ZxFace.yz, -1.0, 1.0) * float2(side * 2.35, 1.40);
    float2 iris = q - float2(-0.75, 0.8);
    float mobile = 1.0 - smoothstep(7.2, 12.7, length(iris));
    mobile *= smoothstep(rim, rim + 2.6, q.y) * (1.0 - smoothstep(brow - 6.2, brow - 2.8, q.y));
    float2 eyeUV = uv - (outward * gaze.x + upward * gaze.y) * (mobile * float2(1.0, -1.0) / 4096.0);
    float3 colour = tex2Dgrad(_MainTex, eyeUV, dx, dy).rgb;
    iris -= gaze;

    // The sky catchlight and its weaker bounce share the same light direction.
    // Only the pigments below need conversion; texture sampling already does it.
#if defined(UNITY_COLORSPACE_GAMMA)
    const float3 lashInk = float3(0.205, 0.088, 0.075);
    const float3 warm = float3(1.0, 0.804, 0.475);
    const float3 lidShade = float3(0.985, 0.895, 0.872);
#else
    const float3 lashInk = float3(0.035, 0.0083, 0.0066);
    const float3 warm = float3(1.0, 0.611, 0.192);
    const float3 lidShade = float3(0.966, 0.778, 0.734);
#endif
    float glint = 1.0 - smoothstep(1.12 - aa, 1.12 + aa, length(iris - float2(-side * 2.45, 1.36)));
    float bounce = 1.0 - smoothstep(0.56 - aa, 0.56 + aa, length(iris - float2(side * 2.63, -2.80)));
    float sparkle = 1.0 - smoothstep(0.75, 2.65, footprint);
    colour = lerp(colour, warm, bounce * sparkle * 0.61);
    colour = lerp(colour, float3(1.0, 1.0, 1.0), glint * sparkle * 0.92);

    // Upper and lower lids meet on a relaxed curve below the pupil. Paint the
    // exposed lid from clean cheek texels, preserving the existing skin tone.
    float shut = lerp(0.13 * max(expression, 0.0), 1.0, saturate(_ZxFace.x));
    if (shut > 0.0)
    {
        float seam = -3.65 + s * (2.35 + 4.5 * s);
        float top = lerp(max(brow - 4.65, seam), seam, shut);
        float bottom = lerp(rim, seam, shut);
        float3 skin = tex2Dgrad(_MainTex, ZxPortraitUV(cheek), dx, dy).rgb;
        float edge = q.y - top;
        float aperture = smoothstep(-aa, aa, q.y - bottom) * (1.0 - smoothstep(-aa, aa, edge));
        aperture *= 1.0 - smoothstep(14.8, 17.5, q.x);
        aperture *= 1.0 - smoothstep(0.88, 1.0, shut);
        float3 lid = skin * lerp(lidShade, 1.0, smoothstep(0.0, 5.0, abs(edge)));
        float width = lerp(1.95, 0.95, shut) * (1.0 - 0.35 * s * s);
        float lash = 1.0 - smoothstep(width - aa, width + aa, abs(edge - width * 0.62));
        float3 closing = lerp(lerp(lid, colour, aperture), lashInk, lash);
        colour = lerp(colour, closing, smoothstep(0.0, 0.18, shut));
    }
    return lerp(baseColor, colour, eyeMask * detail);
}

#endif
