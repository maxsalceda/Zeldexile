#ifndef ZELDEXILE_HERO_HEAD
#define ZELDEXILE_HERO_HEAD

// Where the head of a modelled face is, written each frame for its renderers alone (ModelledFace.cs). Zero elsewhere.
float4 _ZxHeadAt;     // between the eyes, world metres; w = 1 when set
float4 _ZxHeadRight;  // axes in the world. w: half the width of the face at the eyes
float4 _ZxHeadUp;     // w: from the eyes down to the chin
float4 _ZxHeadAhead;  // w: from the eyes out to the tip of the nose

// Metres to her right, up and ahead of the middle of the eyes.
float3 ZxInHead(float3 world)
{
    float3 d = world - _ZxHeadAt.xyz;
    return float3(dot(d, _ZxHeadRight.xyz), dot(d, _ZxHeadUp.xyz), dot(d, _ZxHeadAhead.xyz));
}

// 1 on the front of the face, 0 at the ears and from the jaw down.
float ZxFaceFront(float3 p)
{
    float half_ = _ZxHeadRight.w, chin = _ZxHeadUp.w;
    return smoothstep(-0.84 * half_, -0.44 * half_, p.z) * smoothstep(-1.32 * chin, -1.0 * chin, p.y);
}

// The light of a drawn face runs over a plain oval: nose, lips and cheeks turn no light away of their own, so they leave no
// stains. Under the jaw, at the ears and on the neck the skin keeps its normal, the same as the body's across the seam.
float3 ZxFaceNormal(float3 p, float3 n, float calm)
{
    float half_ = _ZxHeadRight.w, chin = _ZxHeadUp.w;
    float3 radius = float3(1.12 * half_, 2.0 * chin, half_);
    float3 oval = float3(p.x, p.y + 0.25 * chin, max(p.z, -0.8 * half_ + 0.004) + 0.8 * half_) / (radius * radius);
    oval = normalize(_ZxHeadRight.xyz * oval.x + _ZxHeadUp.xyz * oval.y + _ZxHeadAhead.xyz * oval.z);
    float under = lerp(1.0, smoothstep(-0.80, -0.30, dot(n, _ZxHeadUp.xyz)), 1.0 - smoothstep(-0.92 * chin, -0.72 * chin, p.y));
    return normalize(lerp(n, oval, ZxFaceFront(p) * under * calm));
}

// How far the front of the face draws back when it casts its shadow: the nose and the lips end behind the cheeks they would
// stain, and the chin still shades the neck. The chin stays whole, from the fold under the lower lip down (0.78 of the way from
// the eyes to its tip; the lips end at 0.70): when it drew back with the lips, all but its very tip, the shadow of the jaw on the
// neck was cut down to a thin wedge, and what the map kept of it was a loose blot in the middle of the neck.
float3 ZxFaceShadowPull(float3 world)
{
    if (_ZxHeadAt.w < 0.5) return 0.0;
    float3 p = ZxInHead(world);
    float chin = _ZxHeadUp.w;
    float front = smoothstep(-0.84 * _ZxHeadRight.w, -0.30 * _ZxHeadRight.w, p.z) * smoothstep(-0.78 * chin, -0.56 * chin, p.y);
    return _ZxHeadAhead.xyz * (-0.8 * _ZxHeadAhead.w * front);
}

#endif
