#ifndef ZELDEXILE_KAYA_FACE
#define ZELDEXILE_KAYA_FACE

// Kaya's face, drawn on the frontal UV island of kaya_rosto_cor (168 mm across): eyes, brows, nose and mouth are formulas,
// so their lines stay clean at any distance and they can act. The texture under them is bare skin.
// The same formulas live in Tools/Kaya/kaya_rosto.py, which draws them outside Unity: change one, change the other.
// Working frame: millimetres from the middle of the face, x mirrored outward, y up, sRGB colours.
float4 _ZxFace;    // blink, horizontal gaze, vertical gaze, effort (HeroExpression)
float4 _ZxActing;  // mouth opening, brow asymmetry, squint, flush

float KfInk(float dist, float radius, float aa)
{
    return (1.0 - smoothstep(radius - aa, radius + aa, dist)) * saturate(0.35 + 0.65 * radius / aa);
}

float KfWash(float x, float y, float rx, float ry)
{
    float2 q = float2(x / rx, y / ry);
    return 1.0 - smoothstep(0.0, 1.0, dot(q, q));
}

float3 KfEye(float x, float y, float side, float aa, float3 skin, float2 gaze, out float shine)
{
    float blink = saturate(_ZxFace.x), effort = max(0.0, _ZxFace.w), ease = max(0.0, -_ZxFace.w), squeeze = _ZxActing.z;
    // The canthi stay in place; the two lids are bulges over and under the line between them.
    float t = (x - 17.2) / 35.8, ts = clamp(t, 0.001, 0.999);
    float seam = 30.5 + 5.8 * t;
    float high = 14.0 * pow(ts, 0.62) * pow(1.0 - ts, 0.70);
    float low = 17.0 * pow(ts, 0.95) * sqrt(1.0 - ts);
    float b = lerp(0.10 * effort + 0.22 * squeeze - 0.05 * ease, 1.0, blink);
    float shut = seam - 0.70 * low;
    float upper = lerp(seam + high + 0.35 * gaze.y, shut, b);
    float lower = lerp(seam - low, shut, max(b, 0.0) * (0.35 + 0.65 * blink));
    float within = saturate((t + 0.004) * 60.0) * saturate((1.004 - t) * 60.0);
    float open = smoothstep(-aa, aa, y - lower) * (1.0 - smoothstep(-aa, aa, y - upper)) * within * (1.0 - smoothstep(0.90, 1.0, b));

    // Warmth in the socket and the fold above the lashes.
    float lash = (0.9 + 2.9 * smoothstep(0.0, 0.62, t)) * lerp(1.0, 0.62, saturate(b));
    float top = upper + lash;
    float3 c = skin * (1.0 - float3(0.05, 0.13, 0.15) * KfWash(x - 36.0, y - 36.0, 27.0, 13.0));
    float fold = top + lerp(2.1, 1.1, saturate(b));
    c = lerp(c, float3(0.47, 0.27, 0.19), KfInk(abs(y - fold), 0.30, aa) * smoothstep(0.10, 0.34, t) * (1.0 - smoothstep(0.86, 1.02, t)) * 0.75);

    // The white, under the shade of the lid.
    float3 white = lerp(float3(0.985, 0.972, 0.955), float3(0.70, 0.66, 0.74), (1.0 - smoothstep(0.4, 3.6, upper - y)) * 0.75);
    white = lerp(white, float3(0.86, 0.76, 0.74), saturate(smoothstep(0.80, 1.0, t) + 1.0 - smoothstep(0.0, 0.14, t)) * 0.55);

    // Amber iris: dark above, bright below, with fibres, a dark ring and two reflections on the same side in both eyes.
    float ix = x - (34.9 + side * 3.2 * gaze.x), iy = (y - (32.7 + 1.7 * gaze.y)) * 0.93;
    float r = length(float2(ix, iy)), turn = atan2(iy, ix + 0.0001);
    float3 iris = lerp(float3(0.44, 0.235, 0.085), float3(0.985, 0.735, 0.345), 1.0 - smoothstep(-6.5, 4.5, iy));
    float fibre = sin(turn * 23.0) * 0.5 + sin(turn * 37.0 + 1.3) * 0.5;
    iris *= 1.0 + 0.09 * fibre * smoothstep(2.6, 5.0, r) * (1.0 - smoothstep(0.25, 0.8, aa));
    iris = lerp(iris, float3(0.55, 0.30, 0.10), KfInk(abs(r - 4.35), 0.55, max(aa, 0.5)) * 0.35);
    iris = lerp(iris, float3(0.215, 0.105, 0.055), smoothstep(6.6 - aa, 7.5 + aa, r));
    iris = lerp(iris, float3(0.10, 0.045, 0.035), KfInk(length(float2(ix, iy * 0.86)), 2.95, max(aa, 0.16)));
    iris = lerp(iris, float3(0.20, 0.10, 0.07), (1.0 - smoothstep(0.6, 4.4, upper - y)) * 0.70);
    float hx = ix * side;
    float spot = KfInk(length(float2((hx + 2.7) * 0.95, (iy - 2.75) * 1.05)), 1.62, aa);
    float echo = KfInk(length(float2(hx - 2.9, iy + 3.2)), 0.78, aa);
    iris = lerp(iris, float3(1.0, 1.0, 1.0), spot);
    iris = lerp(iris, float3(1.0, 0.95, 0.80), echo * 0.85);
    float disc = KfInk(r, 7.9, aa);
    c = lerp(c, lerp(white, iris, disc), open);
    shine = (spot + 0.6 * echo) * open * disc;

    // Lower line, the band of upper lashes and its flick past the outer corner, and a second short lash.
    float3 ink = float3(0.115, 0.062, 0.052);
    c = lerp(c, float3(0.36, 0.17, 0.12), KfInk(abs(y - lower + 0.10), 0.16 + 0.42 * smoothstep(0.45, 1.0, t), aa) * within
        * (0.35 + 0.55 * smoothstep(0.35, 0.85, t)) * (1.0 - 0.6 * blink));
    float past = x - 52.2;
    float rise = lerp(37.12 + 0.35 * gaze.y, 34.45, b) + past * lerp(0.62, 0.34, saturate(b));
    float fade = pow(saturate(1.0 - past / 5.4), 1.3);
    float band = past > 0.0 ? max(abs(y - (rise + lash * 0.5)) - lash * 0.5 * fade, past - 5.4) : max(upper - y, y - top);
    band = max(band, (16.6 - x) * 0.8);
    c = lerp(c, ink, 1.0 - smoothstep(-aa, aa, band));
    float hair = KfInk(abs(y - (33.6 + (x - 50.6) * 0.62 - 1.2 * blink)), max(0.02, 0.50 * saturate((56.0 - x) / 4.0)), aa)
        * smoothstep(50.4, 51.4, x) * step(x, 56.0);
    return lerp(c, ink, hair);
}

float3 KfBrow(float x, float y, float side, float aa, float3 c)
{
    float blink = saturate(_ZxFace.x), effort = max(0.0, _ZxFace.w), ease = max(0.0, -_ZxFace.w);
    float s = (x - 8.6 + 1.1 * effort) / 48.4, ss = saturate(s);
    float inner = 1.0 - smoothstep(0.0, 0.62, ss);
    float mid = 45.4 + 20.0 * ss - 7.8 * ss * ss + (1.5 * ease - 2.7 * effort) * inner + 0.6 * ease
        - 1.5 * _ZxActing.y * side - 1.3 * _ZxActing.z - 0.5 * blink;
    float half_ = 4.05 * pow(1.0 - pow(ss, 2.4), 0.85) * (0.80 + 0.20 * smoothstep(0.0, 0.16, ss)) + 0.05;
    float q = y - mid;
    // Hairs lean outward; each tip has its own length.
    float strand = x * 0.80 - q * 0.62 + 0.9 * sin(x * 0.31);
    float tip = abs(frac(strand * 0.43) - 0.5) * 2.0;
    tip *= tip * (0.55 + 0.45 * sin(floor(strand * 0.43) * 2.4));
    float edge = abs(q) - half_ + tip * lerp(0.85, 0.22, ss) * (1.0 - smoothstep(0.3, 1.0, aa));
    float d = max(edge, max(1.4 - s * 48.4 + 0.10 * (q - 0.8) * (q - 0.8) + 0.30 * q + tip * 1.6, (s - 1.0) * 48.4));
    float3 tone = lerp(float3(0.135, 0.078, 0.060), float3(0.225, 0.130, 0.095), smoothstep(-0.5, 0.9, q / max(half_, 0.3)));
    tone *= 1.0 + 0.10 * sin(strand * 5.4) * (1.0 - smoothstep(0.2, 0.6, aa));
    return lerp(c, tone, 1.0 - smoothstep(-aa, aa, d));
}

float3 KfMouth(float x, float y, float side, float aa, float3 c)
{
    float open = saturate(_ZxActing.x), effort = max(0.0, _ZxFace.w), ease = max(0.0, -_ZxFace.w);
    float width = 22.6 + 1.6 * ease - 1.6 * effort - 2.4 * open;
    float u = x / width, k = u * u, body = saturate(1.0 - k);
    float smile = 1.0 + 1.6 * ease - 1.5 * effort - 0.35 * side * ease;
    float top = -28.9 + smile * k * (0.7 + 0.3 * k) + 0.4 * open + 0.16 * KfWash(x - 4.2, 0.0, 4.2, 1.0);
    float bottom = top - open * 7.2 * pow(max(body, 0.0001), 0.75);
    float soft = max(aa / width, 0.02);
    float span = 1.0 - smoothstep(1.0 - soft, 1.0 + soft, u);
    c = lerp(c, c * float3(0.86, 0.70, 0.66), body * KfInk(abs(y - top - 1.3 * body), 1.0, max(aa, 1.1)) * 0.55);
    c = lerp(c, c * float3(0.96, 0.80, 0.76), KfWash(x, y - bottom + 3.1, 13.5, 3.0) * 0.52);
    // Shade under the lower lip.
    c = lerp(c, c * float3(0.84, 0.72, 0.68), (1.0 - smoothstep(-0.5 - aa, 0.5 + aa, max(y - bottom + 9.4 + 0.004 * x * x,
        -(y - bottom + 12.6 - 0.030 * x * x)))) * (1.0 - smoothstep(7.0, 10.0, x)) * 0.62);
    float line_ = lerp(0.60, 0.34, saturate(k * u));
    float cave = (1.0 - smoothstep(-aa, aa, max(y - top, bottom - y) - line_)) * span;
    float3 inside = lerp(float3(0.27, 0.085, 0.075), float3(0.70, 0.30, 0.27),
        saturate(open * 1.4) * (1.0 - smoothstep(-1.6, 1.0, y - bottom - 2.2 * open)) * step(0.05, open));
    inside = lerp(inside, float3(0.97, 0.94, 0.90), smoothstep(0.30, 0.55, open) * (1.0 - smoothstep(-aa, aa, top - y - 1.9 * open))
        * (1.0 - smoothstep(0.62, 0.86, u)) * step(y, top - line_ * 0.4));
    c = lerp(c, inside, cave);
    c = lerp(c, float3(0.265, 0.115, 0.085), max(KfInk(abs(y - top), line_, aa), KfInk(abs(y - bottom), line_ * 0.85, aa)) * span);
    return lerp(c, c * float3(0.80, 0.66, 0.60), KfWash(x - width + 0.3, y - top + 0.2, 1.9, 1.7) * 0.8);
}

float3 KfNose(float x, float y, float side, float aa, float3 c)
{
    c = lerp(c, c * float3(0.83, 0.70, 0.66), (1.0 - smoothstep(-0.45 - aa, 0.45 + aa, max(y + 6.4 + 0.035 * x * x,
        -(y + 10.2 - 0.045 * x * x)))) * (1.0 - smoothstep(5.4, 8.2, x)) * 0.80);
    float w = x - 5.0;
    c = lerp(c, float3(0.44, 0.235, 0.165), KfInk(abs(y + 7.0 + 0.11 * w * w - 0.10 * w), 0.40, max(aa, 0.2))
        * (1.0 - smoothstep(1.2, 3.2, abs(w))) * 0.75);
    return c * (1.0 + float3(0.030, 0.045, 0.050) * KfWash(x + 0.8 * side, y + 1.2, 2.4, 3.4));
}

float3 KayaFace(float2 uv, float3 albedo, out float shine)
{
    shine = 0.0;
    float2 p = (uv - 0.5) * 168.0;
    float2 dx = ddx(p), dy = ddy(p);
    float aa = clamp(0.6 * sqrt(max(dot(dx, dx), dot(dy, dy))), 0.04, 4.0);
    float side = p.x > 0.0 ? 1.0 : -1.0;
    float x = abs(p.x), y = p.y;
    if (x > 66.0 || y < -52.0 || y > 70.0) return albedo;
#if !defined(UNITY_COLORSPACE_GAMMA)
    float3 c = LinearToGammaSpace(albedo);
#else
    float3 c = albedo;
#endif
    c *= 1.0 - float3(0.0, 0.10, 0.09) * KfWash(x - 36.0, y - 14.0, 21.0, 10.0) * (0.22 + 0.8 * _ZxActing.w);
    // The island's u grows toward his left hand, the gaze toward his right.
    float2 gaze = float2(-_ZxFace.y, _ZxFace.z);
    if (y > 18.0)
    {
        c = KfEye(x, y, side, aa, c, gaze, shine);
        c = KfBrow(x, y, side, aa, c);
    }
    else if (y < -18.0) c = KfMouth(x, y, side, aa, c);
    else c = KfNose(x, y, side, aa, c);
#if !defined(UNITY_COLORSPACE_GAMMA)
    c = GammaToLinearSpace(c);
#endif
    return c;
}

#endif
