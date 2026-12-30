#ifndef ZELDEXILE_FIRE
#define ZELDEXILE_FIRE

// One flame, for whoever draws it (hearths and torches in Flame.shader, burning grass in Thermal.shader).
// Include after Atmosphere.cginc and Matter.cginc.

// Gas, not cloth: the body is a mass that narrows upwards, eaten from the sides by pockets of air that climb through it
// faster than it does, until its crest breaks into licks that let go. p: x -1..1 across, y 0 at the coals to 1 over the
// crest. calm: 0 a candle, 1 a bonfire. Returns premultiplied colour; what glows around the flame adds without covering.
float4 ZxFire(float2 p, float phase, float calm, float time)
{
    float y = saturate(p.y);
    float t = time * (1.0 + 0.24 * frac(phase * 0.73)) + phase * 5.7;
    float seed = phase * 3.1;
    float big = ZxNoise(float2(p.x * 1.10 + seed, y * 1.45 - t * 1.30));
    float mid = ZxNoise(float2(p.x * 2.5 - seed, y * 2.9 - t * 2.35));
    float fine = ZxNoise(float2(p.x * 5.3 + seed * 1.7, y * 5.6 - t * 3.9));
    float loose = smoothstep(0.0, 0.72, y) * calm;
    float x = p.x + ((big - 0.5) * 1.25 + (mid - 0.5) * 0.55) * loose;
    float girth = (0.46 + 0.54 * smoothstep(0.0, 0.20, y)) * pow(1.0 - y, 0.74) * lerp(0.62, 0.90, calm);
    float body = girth - abs(x);
    body -= (mid * 0.52 + fine * 0.34 - 0.24) * (0.10 + 0.95 * y) * calm * 0.80;
    float foot = smoothstep(0.0, 0.10, p.y);
    float cover = smoothstep(0.0, 0.075, body) * foot;
    float heat = body * 1.50 + (1.0 - y) * 0.40 - 0.13 + (mid - 0.5) * 0.24 * calm;
    float3 color = lerp(float3(0.80, 0.09, 0.012), float3(1.0, 0.36, 0.025), smoothstep(0.00, 0.20, heat));
    color = lerp(color, float3(1.0, 0.70, 0.13), smoothstep(0.26, 0.46, heat));
    color = lerp(color, float3(1.0, 0.95, 0.60), smoothstep(0.56, 0.84, heat));
    // The red rim is thin gas: one sees through it.
    float thick = cover * lerp(0.42, 0.95, smoothstep(0.02, 0.28, heat));
    float veil = smoothstep(-0.42, 0.05, body) * (1.0 - y) * foot * (1.0 - smoothstep(0.70, 1.0, abs(p.x))) * 0.13;
    return float4(color * thick + float3(1.0, 0.33, 0.05) * veil * (1.0 - cover), thick);
}

// The flame of a candle: one still drop of light around its wick, not a mass that breaks into licks. p: x -1..1 across,
// y 0 a little under the tip of the wick to 1 at the point. air: 0 calm to 1, a gust on it. Returns premultiplied colour.
float4 ZxCandle(float2 p, float air)
{
    float y = saturate(p.y);
    // Widest low down, then drawn into a long point; the wind thins it.
    float girth = 2.0 * sqrt(y) * pow(1.0 - y, 1.35) * lerp(0.92, 0.78, air);
    float across = abs(p.x) / max(girth, 0.001);
    float body = girth - abs(p.x);
    float cover = smoothstep(0.0, 0.16, body) * smoothstep(0.0, 0.06, y);
    float deep = 1.0 - smoothstep(0.18, 0.96, across);
    float heat = deep * (1.0 - 0.55 * smoothstep(0.55, 1.0, y));
    float3 color = lerp(float3(1.0, 0.42, 0.06), float3(1.0, 0.72, 0.24), smoothstep(0.05, 0.38, heat));
    color = lerp(color, float3(1.0, 0.94, 0.66), smoothstep(0.42, 0.78, heat));
    // Around the wick the wax has not caught yet: darker, one sees through it, and a cold rim holds the foot.
    float raw = (1.0 - smoothstep(0.10, 0.34, y));
    color = lerp(color, float3(0.86, 0.36, 0.07), raw * deep * 0.72);
    color = lerp(color, float3(0.16, 0.30, 0.86), (1.0 - smoothstep(0.04, 0.20, y)) * smoothstep(0.35, 0.95, across) * 0.75);
    float thick = cover * lerp(0.94, 0.46, raw);
    float veil = smoothstep(-0.34, 0.05, body) * (1.0 - y) * smoothstep(0.0, 0.16, y) * (1.0 - smoothstep(0.70, 1.0, abs(p.x))) * 0.10;
    return float4(color * thick + float3(1.0, 0.45, 0.10) * veil * (1.0 - cover), thick);
}

// How much of a thin thing shows beside what stands behind it, so that it never ends in a straight cut against it.
// place: the clip position; reach: metres over which it dissolves.
float ZxSoftMeeting(float4 place, float reach)
{
#ifndef SHADER_TARGET_SURFACE_ANALYSIS
    if (_ZxNookSize.w < 0.5) return 1.0;
    int2 at = int2(place.xy * _ZxNookSize.xy / _ScreenParams.xy), last = int2(_ZxNookSize.xy) - 1;
    float behind = max(_ZxNook.Load(int3(min(at, last), 0)).y, max(_ZxNook.Load(int3(min(at + int2(1, 0), last), 0)).y, _ZxNook.Load(int3(min(at + int2(0, 1), last), 0)).y));
    return behind < 0.05 ? 1.0 : saturate((behind - place.w) / reach);
#else
    return 1.0;
#endif
}

#endif
