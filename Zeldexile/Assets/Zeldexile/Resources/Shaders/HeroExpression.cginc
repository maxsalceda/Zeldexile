#ifndef ZELDEXILE_HERO_EXPRESSION
#define ZELDEXILE_HERO_EXPRESSION

// Mouth, eyelids and irises use the same bind-space millimetres as the hair.
// This avoids a split outer lash at the temple UV cut and a drifting mouth
// as the jaw moves. The original painting remains the distance mip.
float4 _ZxFace;    // blink, horizontal gaze, vertical gaze, effort
float4 _ZxActing;  // jaw, brow asymmetry, squint, exertion

// The two locks alongside the face occupy the same XY as the outer eye.
// Follow the receding cheek plane at the temples, clear of the hair tips.
float ZxFaceDepth(float x, float y)
{
    float brow = 52.6 - 0.0046*x*x;
    // At cheekbone height the sideburns continue down in front of the
    // flatter cheek. Continuing the slope would colour the cheek as hair.
    float temple = 29.82 - 0.92*(x-49.0) + 0.437*max(-4.0, y-1484.0);
    return lerp(brow, min(temple,brow), smoothstep(41.0,47.0,x));
}

float ZxInk(float dist, float radius, float aa)
{
    return 1.0 - smoothstep(radius - aa, radius + aa, dist);
}

float ZxWash(float2 feature, float2 radii)
{
    float2 q = feature / radii;
    return 1.0 - smoothstep(0.0, 1.0, dot(q,q));
}

// The upper iris stays dark under the lid. A honey-coloured lower rim,
// a skylight and a faint reflected spot move with the pupil under both lids.
float3 ZxIris(float2 feature, float side, float aa, float3 sclera)
{
    feature.y *= 0.91;
    float r = length(feature);
    float lower = 1.0 - smoothstep(-7.0, 3.2, feature.y);
    float3 pigment = lerp(float3(0.205,0.096,0.074), float3(0.895,0.531,0.231), lower);
    float ring = ZxInk(abs(r - 5.78), 0.62, aa);
    pigment += float3(0.135,0.132,0.073) * lower * ring * saturate(0.84 + feature.x * side * 0.097);
    pigment = lerp(float3(0.171,0.068,0.069), pigment, ZxInk(r, 7.25, aa));
    pigment = lerp(pigment, float3(0.113,0.048,0.052), ZxInk(r, 3.95, aa));
    float shine = ZxInk(length(feature - float2(side * 2.74, 2.01)), 1.37, aa);
    float glow = ZxInk(length(feature - float2(-side * 3.48, -3.29)), 0.73, aa);
    pigment = lerp(pigment, float3(1.0,0.867,0.587), glow * 0.83);
    pigment = lerp(pigment, float3(1.0,1.0,1.0), shine);
    return lerp(sclera, pigment, ZxInk(r,8.56,aa));
}

float3 ZxEye(float2 p, float side, float aa, float3 skin)
{
    // The atlas placed the two iris centres at 27.5 and 34.5 mm from the
    // bridge. Build a single outward frame on either side of the nose.
    float2 q = p - float2(31.0,1484.0);
    float s = clamp(q.x / 18.0, -1.25, 1.25);
    float arch = _ZxActing.y * side;
    float tension = _ZxActing.z;
    float effort = max(0.0,_ZxFace.w);
    float ease = max(0.0,-_ZxFace.w);
    float close = lerp(0.11 * effort + 0.25 * tension, 1.0, saturate(_ZxFace.x));
    float2 gaze = float2(side * 3.52, 1.97) * _ZxFace.yz;

    // A lower lid rises toward the descending lashes. Keep the canthi in
    // place while the upper lid follows vertical gaze and carries the crease.
    float middle = saturate(1.0 - s*s);
    float seam = -3.85 + s * (3.32 + 4.06*s);
    float upper = seam + middle * (10.15 + 0.43 * gaze.y + 0.65 * ease) * (1.0 - close);
    float lower = seam - middle * (3.85 - 0.36 * gaze.y) * (1.0 - close);
    float edge = q.y - upper;
    float aperture = smoothstep(-aa, aa, q.y - lower) * (1.0 - smoothstep(-aa,aa,edge))
                   * (1.0 - smoothstep(0.86,1.0,close)) * ZxInk(abs(s),0.992,aa / 18.0);
    float reach = smoothstep(-19.6,-13.7,q.x) * (1.0 - smoothstep(14.2,21.7,q.x));
    float3 ink = float3(0.205,0.080,0.073);
    float3 lid = skin * (1.0 - float3(0.026,0.126,0.141) *
                ZxInk(abs(edge), 2.7, 3.3) * reach);
    float crease = ZxInk(abs(edge - 4.42 + 1.0*close), 0.32, aa);
    lid = lerp(lid, float3(0.641,0.305,0.224), crease * reach * 0.56);
    float3 sclera = lerp(float3(0.875,0.783,0.805), float3(1.0,0.973,0.928),
                         smoothstep(0.0,4.6,-edge));
    float3 iris = ZxIris(q - float2(-0.86,0.65) - gaze, side, aa, sclera);
    float3 result = lerp(lid,iris,aperture);
    float lowerInk = ZxInk(abs(q.y - lower), 0.34 + 0.16*s, aa) * reach;
    result = lerp(result, ink, lowerInk * 0.46 * (1.0 - close));

    float lashHeight = upper + 0.60 + max(0.0, q.x - 18.0) * 0.12;
    float width = lerp(1.69,0.94,close) * reach * (1.0 + 0.20*s);
    float lashes = ZxInk(abs(q.y - lashHeight), width, aa) * saturate(reach * 4.8);
    result = lerp(result,ink,lashes);

    // Taper each end independently. A relaxed brow has a gentler inner
    // slope, while the tail carries the slight asymmetry of a glance.
    float inner = 1.0 - smoothstep(-19.0,6.0,q.x);
    float bend = 15.37 + s * (3.61 - s * (3.27 + 1.45 * s));
    bend += (3.16*ease - 2.46*effort)*inner + 1.98*arch - 1.79*tension;
    float taper = smoothstep(-21.8, -14.5, q.x) * (1.0 - smoothstep(4.2,21.5,q.x));
    float hairline = ZxInk(abs(q.y - bend), taper * (1.87 - 0.32*s), aa) * saturate(taper*4.0);
    float3 auburn = lerp(float3(0.290,0.113,0.093), float3(0.449,0.195,0.135),
                        smoothstep(-1.4,2.1,q.y-bend));
    return lerp(result, auburn, hairline);
}

float3 ZxMouth(float2 p, float side, float aa, float3 skin)
{
    float jaw = _ZxActing.x;
    float ease = max(0.0,-_ZxFace.w);
    float effort = max(0.0,_ZxFace.w);
    float width = 18.9 + ease*1.56 - 2.1*jaw;
    float x = p.x / width;
    float curve = x*x;
    float lift = 0.61 + 3.61 * ease - 2.56 * effort + 0.82 * side * ease;
    float top = 1430.49 + lift * curve * (0.72 + 0.28 * curve) + 0.32*jaw;
    top += 0.24 * ZxInk(abs(p.x - 4.31),1.71,2.62);
    float bottom = top - jaw * 4.78 * saturate(1.0 - curve);
    float taper = ZxInk(x, 0.99, max(aa / width,0.085));
    float thickness = (0.51 + 0.10*effort) * (1.0 - 0.52*smoothstep(0.86,1.0,x));
    float seam = ZxInk(abs(p.y - (top + bottom)*0.5), 0.5*(top-bottom) + thickness, aa);
    float tint = ZxInk(abs(p.y - bottom + 0.71), 1.46, 1.59);
    skin = lerp(skin, float3(0.908,0.393,0.327), tint*taper*0.27);
    float corner = ZxWash(float2(p.x-width, p.y-top),float2(1.98,1.51));
    skin = lerp(skin, float3(0.528,0.198,0.113), corner*0.57);
    float3 inside = lerp(float3(0.364,0.126,0.104),float3(0.554,0.185,0.159),
                         jaw * ZxInk(abs(p.y-bottom),0.52,1.81));
    float teeth = ZxInk(abs(p.y - top + 0.92),0.61,aa) * smoothstep(0.53,0.84,jaw);
    inside = lerp(inside,float3(1.0,0.929,0.862),teeth * ZxInk(x,0.53,0.19));
    skin = lerp(skin, inside, taper * seam);
    float lip = ZxWash(float2(p.x,p.y - bottom + 2.41),float2(7.3,1.15));
    skin += float3(0.010,0.067,0.071)*lip;
    float shadow = ZxWash(float2(p.x,p.y - bottom + 6.25),float2(10.7,2.43));
    return skin * (1.0 - shadow*float3(0.061,0.107,0.095));
}

float3 HeroExpression(float3 p, float3 original)
{
    float2 dx = ddx(p.xy), dy = ddy(p.xy);
    float footprint = sqrt(max(dot(dx,dx),dot(dy,dy)));
    float2 q = float2(abs(p.x),p.y);
    if (q.y < 1416.0 || q.y > 1509.0 || p.z < 18.0 || q.x > 60.0 || footprint > 9.6)
        return original;
    float side = p.x > 0.0 ? 1.0 : -1.0;
    float aa = clamp(footprint*0.62,0.25,2.1);
    float detail = 1.0 - smoothstep(3.9,9.6,footprint);
    float3 skin = float3(0.992,0.753,0.596);
    float mask = smoothstep(18.0,21.0,p.z);
    float cheek = ZxWash(q - float2(32.0,1465.9),float2(23.8,11.2));
    skin *= 1.0 - float3(0.009,0.102,0.077) * cheek * (0.55 + 0.64*_ZxActing.w);

    float cheekMask = ZxInk(q.x,38.5,9.8);
    if (q.y > 1464.0)
    {
        // The sculpted fringe overlaps both the brow and outer lash in XY.
        // Clip to the face surface before placing any ink, even on the temple.
        float depth = ZxFaceDepth(q.x,q.y);
        float face = 1.0 - smoothstep(depth-1.0, depth+1.6, p.z);
        face *= ZxInk(q.x,56.2,2.4) * ZxInk(q.y,1507.0,2.0);
        mask *= lerp(cheekMask,face,smoothstep(1464.0,1477.0,q.y));
        skin = ZxEye(q,side,aa,skin);
    }
    else if (q.y < 1440.0)
    {
        mask *= lerp(ZxInk(q.x,24.7,3.2),cheekMask,smoothstep(1434.0,1440.0,q.y));
        mask *= smoothstep(1416.0,1422.0,q.y);
        skin = ZxMouth(q,side,aa,skin);
    }
    else
    {
        mask *= cheekMask;
        float sideShade = ZxWash(q - float2(4.25,1455.0),float2(4.19,9.0));
        float under = ZxWash(q - float2(0.0,1446.82 + 0.22*q.x),float2(7.13,3.35));
        float nostril = ZxWash(q - float2(3.21,1446.0 + 0.34*q.x),float2(1.76,0.76));
        skin *= 1.0 - float3(0.044,0.062,0.059)*sideShade*(1.0+0.55*side);
        skin = lerp(skin, float3(0.654,0.316,0.242), under*0.29 + nostril*0.31);
        float glow = ZxWash(q - float2(0.0,1452.76), float2(1.91,2.44));
        skin += float3(0.007,0.101,0.095)*glow;
    }
#if !defined(UNITY_COLORSPACE_GAMMA)
    skin = GammaToLinearSpace(skin);
#endif
    return lerp(original,skin,mask*detail);
}

#endif
