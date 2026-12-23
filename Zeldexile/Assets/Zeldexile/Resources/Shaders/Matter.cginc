#ifndef ZELDEXILE_MATTER
#define ZELDEXILE_MATTER

// The library of matters painted by Tools/Materiais, one per slice. A skin gives a multiplier for the colour of the
// piece, how high the point stands, the lean of the surface, the shade in its clefts and a mark of its own: bare wood
// under lifted paint, adobe under fallen plaster, rust, lichen, straw.
#define ZX_WOOD 0
#define ZX_PAINT 1
#define ZX_STONE 2
#define ZX_TILE 3
#define ZX_LIME 4
#define ZX_IRON 5
#define ZX_WICKER 6
#define ZX_CLOTH 7
#define ZX_ROCK 8
#define ZX_SILT 9
#define ZX_STRAW 10
#define ZX_MOSS 11

// The pass that only reads what a surface shader uses knows no texture arrays.
#ifndef SHADER_TARGET_SURFACE_ANALYSIS
Texture2DArray _ZxMatter;
Texture2DArray _ZxRelief;
SamplerState sampler_ZxMatter;
#endif

struct ZxSkin
{
    float3 tint;
    float high;
    float3 lean;
    float cleft;
    float mark;
};

ZxSkin ZxBareSkin()
{
    ZxSkin s;
    s.tint = 1.0;
    s.high = 0.5;
    s.lean = 0.0;
    s.cleft = 1.0;
    s.mark = 0.0;
    return s;
}

ZxSkin ZxSkinAt(float2 at, float slice, float2 dx, float2 dy, float3 right, float3 up)
{
#ifdef SHADER_TARGET_SURFACE_ANALYSIS
    float4 paint = float4(at, slice, dx.x), relief = float4(dy, dx);
#else
    float4 paint = _ZxMatter.SampleGrad(sampler_ZxMatter, float3(at, slice), dx, dy);
    float4 relief = _ZxRelief.SampleGrad(sampler_ZxMatter, float3(at, slice), dx, dy);
#endif
    ZxSkin s;
    s.tint = paint.rgb * 2.0;
    s.high = paint.a;
    s.lean = right * (relief.x * 2.0 - 1.0) + up * (relief.y * 2.0 - 1.0);
    s.cleft = relief.z;
    s.mark = relief.w;
    return s;
}

// Only how light one square of a matter is, for ground seen from near.
float ZxShadeOf(float2 at, float slice, float2 dx, float2 dy)
{
#ifdef SHADER_TARGET_SURFACE_ANALYSIS
    return at.x + slice + dx.x + dy.x;
#else
    return dot(_ZxMatter.SampleGrad(sampler_ZxMatter, float3(at, slice), dx, dy).rgb, 0.6667);
#endif
}

// Laid along a piece: uv in metres, y with the grain. side: metres covered by one square.
ZxSkin ZxSkinAlong(float2 uv, float slice, float side, float3 p, float3 n)
{
    float2 at = uv / side;
    float2 dx = ddx(at), dy = ddy(at);
    float3 px = ddx(p), py = ddy(p);
    float3 a = cross(py, n), b = cross(n, px);
    float3 right = a * dx.x + b * dy.x, up = a * dx.y + b * dy.y;
    float scale = (dot(px, a) < 0.0 ? -1.0 : 1.0) / sqrt(max(max(dot(right, right), dot(up, up)), 1e-20));
    return ZxSkinAt(at, slice, dx, dy, right * scale, up * scale);
}

// Projected on whatever stands there, from the sides it faces.
ZxSkin ZxSkinAround(float3 p, float3 n, float slice, float side)
{
    float3 q = p / side, dx = ddx(q), dy = ddy(q);
    float3 w = pow(abs(n), 5.0);
    w = max(0.0, w / (w.x + w.y + w.z) - 0.04);
    w /= w.x + w.y + w.z;
    ZxSkin s, t;
    s.tint = 0.0;
    s.high = 0.0;
    s.lean = 0.0;
    s.cleft = 0.0;
    s.mark = 0.0;
    #define ZX_SIDE(k, at, gx, gy, r, u) \
    UNITY_BRANCH if (w.k > 0.0) \
    { \
        t = ZxSkinAt(at, slice, gx, gy, r, u); \
        s.tint += t.tint * w.k; s.high += t.high * w.k; s.lean += t.lean * w.k; s.cleft += t.cleft * w.k; s.mark += t.mark * w.k; \
    }
    ZX_SIDE(x, q.zy + 0.37, dx.zy, dy.zy, float3(0, 0, 1), float3(0, 1, 0))
    ZX_SIDE(y, q.xz, dx.xz, dy.xz, float3(1, 0, 0), float3(0, 0, 1))
    ZX_SIDE(z, q.xy + 0.71, dx.xy, dy.xy, float3(1, 0, 0), float3(0, 1, 0))
    #undef ZX_SIDE
    return s;
}

ZxSkin ZxFaint(ZxSkin s, float amount)
{
    s.tint = lerp(1.0, s.tint, amount);
    s.high = lerp(0.5, s.high, amount);
    s.lean *= amount;
    s.cleft = lerp(1.0, s.cleft, amount);
    s.mark *= amount;
    return s;
}

ZxSkin ZxBlend(ZxSkin a, ZxSkin b, float t)
{
    a.tint = lerp(a.tint, b.tint, t);
    a.high = lerp(a.high, b.high, t);
    a.lean = lerp(a.lean, b.lean, t);
    a.cleft = lerp(a.cleft, b.cleft, t);
    a.mark = lerp(a.mark, b.mark, t);
    return a;
}

// The shade gathered where things meet (NookShade): half the size of the screen, x how open, y how far.
#ifndef SHADER_TARGET_SURFACE_ANALYSIS
Texture2D _ZxNook;
#endif
float4 _ZxNookSize; // xy pixels, w 1 while the camera of the game draws

float ZxNookAt(float3 p)
{
#ifdef SHADER_TARGET_SURFACE_ANALYSIS
    return p.x;
#else
    if (_ZxNookSize.w < 0.5) return 1.0;
    float4 clip = mul(UNITY_MATRIX_VP, float4(p, 1.0));
    float4 screen = ComputeScreenPos(clip);
    float2 at = screen.xy / screen.w * _ZxNookSize.xy - 0.5;
    float2 f = frac(at);
    int2 i = int2(floor(at));
    int2 last = int2(_ZxNookSize.xy) - 1;
    float2 a = _ZxNook.Load(int3(clamp(i, 0, last), 0)).xy, b = _ZxNook.Load(int3(clamp(i + int2(1, 0), 0, last), 0)).xy;
    float2 c = _ZxNook.Load(int3(clamp(i + int2(0, 1), 0, last), 0)).xy, d = _ZxNook.Load(int3(clamp(i + int2(1, 1), 0, last), 0)).xy;
    // Texels of another surface, nearer or farther, do not speak for this one.
    float4 like = 1.0 / (0.012 + abs(float4(a.y, b.y, c.y, d.y) - clip.w) / clip.w);
    float4 w = float4((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y) * like * like + 1e-4;
    return dot(float4(a.x, b.x, c.x, d.x), w) / dot(w, 1.0);
#endif
}

#endif
