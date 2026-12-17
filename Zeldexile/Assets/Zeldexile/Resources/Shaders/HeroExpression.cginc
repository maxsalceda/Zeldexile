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

// The lower crescent stays bright against the pupil. Both reflections move
// with the eye and are clipped by the same aperture as the sclera.
float3 ZxIris(float2 f, float side, float aa, float3 white, out float glint)
{
    f *= float2(side,0.91);
    float r = length(f);
    float light = 1.0 - smoothstep(-6.3,2.6,f.y);
    float3 pigment = lerp(float3(0.206,0.082,0.107), float3(0.965,0.53,0.138), light);
    float angle = atan2(f.y, f.x + 0.0001);
    float fiber = sin(17.0*angle) * sin(6.0*angle+0.66);
    float arc = ZxInk(abs(r - 5.95 + 0.32*fiber),0.67,aa);
    pigment += float3(0.12,0.20,0.112) * light * (arc + 0.47*fiber * (1.0-smoothstep(0.34,0.88,aa)));
    pigment = lerp(float3(0.149,0.054,0.069),pigment,ZxInk(r,7.18,aa));
    pigment = lerp(pigment,float3(0.095,0.037,0.065),ZxInk(r,3.64,aa));
    float sky = ZxWash(f-float2(-0.35,3.66),float2(7.8,2.58));
    pigment += float3(0.086,0.091,0.142)*sky;
    float spot = ZxInk(length(f-float2(2.89,2.05)),1.58,aa);
    float echo = ZxInk(length(f-float2(-3.86,-3.55)),0.78,aa);
    float spark = ZxInk(length(f-float2(4.75,0)),0.51,aa);
    glint = saturate(spot + echo*0.77 + spark*0.76);
    pigment = lerp(pigment,float3(1.0,0.92,0.69),echo);
    pigment = lerp(pigment,float3(1.0,1.0,1.0),saturate(spot+spark*0.85));
    return lerp(white,pigment,ZxInk(r,8.57,aa));
}

float3 ZxEye(float2 p, float side, float aa, float3 skin, out float glint)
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
    float3 ink = float3(0.159,0.058,0.065);
    float socket = ZxWash(q - float2(-2.0,5.9),float2(24.7,16.8));
    float lidFold = ZxInk(abs(edge - 4.71 + 1.25*close),0.41,aa);
    float lidEdge = ZxInk(abs(edge - 3.46 + 1.15*close),0.54,aa);
    skin *= 1.0 - float3(0.082,0.214,0.198) * socket;
    skin *= 1.0 - float3(0.028,0.120,0.141) * ZxInk(abs(edge),2.0,3.5) * reach;
    skin = lerp(skin,float3(0.568,0.234,0.182),lidFold*reach*0.66);
    skin += float3(0.04,0.066,0.055)*lidEdge*reach;
    float water = ZxInk(abs(q.y-lower+0.91),0.67,aa) * (1.0-close) * reach;
    skin = lerp(skin,float3(1.0,0.828,0.711),water*0.85);
    float3 sclera = lerp(float3(0.737,0.649,0.732), float3(1.0,0.976,0.958),
                        smoothstep(0.81,4.45,-edge));
    sclera *= 1.0 - float3(0.066,0.124,0.129) * smoothstep(0.59,1.0,abs(s));
    float3 iris = ZxIris(q-float2(-0.86,0.65)-gaze,side,aa,sclera,glint);
    float3 result = lerp(skin,iris,aperture);
    float lowerInk = ZxInk(abs(q.y-lower),0.29+0.24*s,aa)*reach;
    result = lerp(result,ink,lowerInk*(0.67-0.25*middle)*(1.0-close));
    float lashHeight = upper + 0.66 + max(0.0,q.x-18.0)*0.16;
    float width = lerp(1.64,1.02,close)*reach*(1.0+0.25*s);
    float lashes = ZxInk(abs(q.y-lashHeight),width,aa)*saturate(reach*4.8);
    float flick = ZxInk(abs(q.y-3.98-0.52*(q.x-17.0)),0.6,aa)
                * ZxInk(abs(q.x-18.15),2.24,1.46);
    lashes = max(lashes,flick*0.85);
    glint *= aperture*(1.0-lashes);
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
    float tail = ZxInk(abs(q.y-bend+1.85-0.035*q.x),0.29,aa)*ZxInk(abs(q.x-10.3),7.9,3.5);
    auburn += 0.024*sin(2.6*(q.y-bend)-0.38*q.x);
    return lerp(result,auburn,max(hairline,tail*0.75));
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
    float thickness = (0.53 + 0.13*effort) * (1.0 - 0.53*smoothstep(0.86,1.0,x));
    float seam = ZxInk(abs(p.y - (top + bottom)*0.5), 0.5*(top-bottom) + thickness, aa);
    float bow = ZxWash(float2(p.x-4.1,0),float2(4.2,1.0));
    float fullness = saturate(1.0-curve);
    float upperHeight = (2.20 + 0.78*bow) * fullness;
    float upperLip = ZxInk(abs(p.y-top-upperHeight*0.5),upperHeight*0.5,aa+0.61);
    float lowerLip = ZxInk(abs(p.y-bottom+1.89*fullness),2.14*fullness,aa+0.87);
    skin = lerp(skin,float3(0.937,0.433,0.353),lowerLip*taper*0.42);
    skin = lerp(skin,float3(0.700,0.274,0.204),upperLip*taper*0.53);
    float corner = ZxWash(float2(p.x-width, p.y-top),float2(2.49,1.96));
    skin = lerp(skin, float3(0.474,0.162,0.116), corner*0.62);
    float3 inside = lerp(float3(0.364,0.126,0.104),float3(0.554,0.185,0.159),
                         jaw * ZxInk(abs(p.y-bottom),0.52,1.81));
    float teeth = ZxInk(abs(p.y - top + 0.92),0.61,aa) * smoothstep(0.53,0.84,jaw);
    inside = lerp(inside,float3(1.0,0.929,0.862),teeth * ZxInk(x,0.53,0.19));
    skin = lerp(skin, inside, taper * seam);
    float lip = ZxWash(float2(p.x-2.1*side,p.y-bottom+2.36-1.2*curve),float2(5.48,0.86));
    skin += float3(0.090,0.154,0.114)*lip;
    float shadow = ZxWash(float2(p.x,p.y-bottom+7.48),float2(10.4,2.87));
    return skin * (1.0-shadow*float3(0.108,0.204,0.187));
}

float3 ZxNose(float2 q, float side, float aa, float3 skin)
{
    float y = q.y-1453.0;
    float bridge = ZxWash(float2(q.x-5.9+0.14*y,y-4.2),float2(4.2,16.3));
    float wing = ZxWash(float2(q.x-7.28,y+4.0),float2(2.76,4.05));
    float under = ZxWash(float2(q.x,y+6.56-0.31*q.x),float2(8.93,4.34));
    float nostril = ZxInk(abs(y+6.16-0.27*q.x+0.13*(q.x-4.7)*(q.x-4.7)),0.46,aa+0.18)
                  * ZxInk(abs(q.x-4.26),1.83,0.76);
    float ridge = ZxWash(float2(q.x+0.98*side,y-1.1),float2(2.56,3.03));
    float groove = ZxWash(float2(q.x,y+12.28),float2(2.99,5.38));
    skin *= 1.0 - float3(0.061,0.102,0.108)*(bridge*(1.0+0.59*side)+wing+groove*0.54);
    skin = lerp(skin,float3(0.628,0.261,0.198),under*0.48);
    skin = lerp(skin,float3(0.447,0.163,0.131),nostril*0.74);
    return skin + float3(0.065,0.141,0.146)*ridge;
}

float3 HeroExpression(float3 p, float3 original, out float portrait, out float shine)
{
    portrait = shine = 0.0;
    float2 dx = ddx(p.xy), dy = ddy(p.xy);
    float footprint = sqrt(max(dot(dx,dx),dot(dy,dy)));
    float2 q = float2(abs(p.x),p.y);
    if (q.y < 1410.0 || q.y > 1509.0 || p.z < 18.0 || q.x > 60.0 || footprint > 9.6)
        return original;
    float side = p.x > 0.0 ? 1.0 : -1.0;
    float aa = clamp(footprint*0.59,0.23,2.1);
    float detail = 1.0 - smoothstep(3.9,9.6,footprint);
    float3 skin = float3(0.992,0.753,0.596);
    float mask = smoothstep(18.0,21.0,p.z);
    float cheek = ZxWash(q - float2(32.0,1465.9),float2(23.8,11.2));
    skin *= 1.0 - float3(0.009,0.119,0.095)*cheek*(0.65+0.64*_ZxActing.w);
    float plane = ZxWash(q - float2(42.0,1450.9),float2(19.0,19.0));
    skin *= 1.0 - float3(0.043,0.076,0.056)*plane;

    // Avoid discontinuities at the bridge and philtrum as the face turns.
    float cheekMask = lerp(ZxInk(q.x,25.9,3.8),ZxInk(q.x,38.5,9.8),smoothstep(1434.0,1445.0,q.y));
    float depth = ZxFaceDepth(q.x,q.y);
    float face = (1.0-smoothstep(depth-1.0,depth+1.6,p.z))*ZxInk(q.x,56.2,2.4);
    mask *= lerp(cheekMask,face,smoothstep(1464.0,1477.0,q.y));
    portrait = mask*detail*ZxInk(q.y,1507.0,2.0)*smoothstep(1410.0,1418.0,q.y);
    if (q.y > 1464.0) skin = ZxEye(q,side,aa,skin,shine);
    if (q.y < 1442.0) skin = ZxMouth(q,side,aa,skin);
    if (q.y > 1435.0 && q.y < 1475.0) skin = ZxNose(q,side,aa,skin);
    shine *= portrait;
#if !defined(UNITY_COLORSPACE_GAMMA)
    skin = GammaToLinearSpace(skin);
#endif
    return lerp(original,skin,portrait);
}

#endif
