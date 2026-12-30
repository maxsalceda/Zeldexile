#ifndef ZELDEXILE_SEA
#define ZELDEXILE_SEA

// The waves of the sea. Domain/Regions/SeaWaves.cs has the same formulas for whoever swims, wades or floats: change both.
#define SEA_PERIOD 7.5
#define SEA_RUNUP 0.52
#define SEA_BREAKER 0.46
#define SEA_COAST 120.0

float SeaBeat(float off) { off = max(0.0, off); return off / 26.0 + 0.4 * (1.0 - exp(-off / 9.0)); }

float SeaDrift(float2 p)
{
    return 0.22 * sin(p.x * 0.021 + p.y * 0.013 + 0.7) + 0.17 * sin(p.y * 0.027 - p.x * 0.017) + 0.07 * sin(p.x * 0.063 - p.y * 0.047);
}

float SeaStrength(float2 p, float n)
{
    return (0.66 + 0.34 * sin(p.x * 0.046 + p.y * 0.031 + n * 2.4) * sin(p.y * 0.052 - p.x * 0.027 + n * 1.7 + 1.1)) * (0.84 + 0.16 * sin(n * 0.9));
}

// Which wave is over this point (x) and how much of it has gone by (y, 0 at its foot, 0.24 at the crest).
float2 SeaCycle(float2 p, float off)
{
    float c = _Time.y / SEA_PERIOD + SeaBeat(off) + SeaDrift(p);
    float n = floor(c);
    return float2(n, c - n);
}

float SeaRoller(float2 p, float off, float rock)
{
    float2 c = SeaCycle(p, off);
    float fall = 1.0 - smoothstep(0.24, 1.0, c.y);
    float shape = smoothstep(0.0, 0.24, c.y) * fall * fall;
    float tall = SEA_BREAKER * (1.0 - smoothstep(50.0, 92.0, off)) * lerp(0.6, 1.0, smoothstep(30.0, 47.0, off))
               * smoothstep(0.0, 9.0, off) * (1.0 - 0.6 * rock);
    return (shape * SeaStrength(p, c.x) - 0.16) * tall;
}

float SeaOpen(float2 p)
{
    float t = _Time.y;
    return 0.105 * sin(p.x * 0.17 + p.y * 0.09 + t * 1.05) + 0.07 * sin(p.y * 0.25 - p.x * 0.11 - t * 1.25 + 1.7) + 0.04 * sin(p.x * 0.26 - p.y * 0.17 + t * 1.5);
}

// How high wave n climbs the sand here.
float SeaReach(float2 p, float n)
{
    return SEA_RUNUP * SeaStrength(p, n) * (0.76 + 0.24 * sin(p.x * 0.31 + p.y * 0.22 + n * 2.1) * sin(p.y * 0.35 - p.x * 0.19 + n * 1.3));
}

// The wave that is on the sand (x) and how much of it has gone by (y).
float2 SeaSwashCycle(float2 p)
{
    float c = _Time.y / SEA_PERIOD + SeaDrift(p) - 0.10;
    float n = floor(c);
    return float2(n, c - n);
}

float SeaClimb(float f) { return smoothstep(0.10, 0.42, f); }
float SeaDrain(float f) { return 1.0 - smoothstep(0.44, 1.0, f); }

float SeaSwash(float2 p)
{
    float2 c = SeaSwashCycle(p);
    return SeaReach(p, c.x) * SeaClimb(c.y) * SeaDrain(c.y);
}

// off: metres out from the waterline; swell: 1, less where the sea dies out; rock: 1 on a rocky shore.
float SeaHeight(float2 p, float off, float swell, float rock)
{
    return swell * (SeaRoller(p, off, rock) + SeaOpen(p) * smoothstep(14.0, 80.0, off)
                    + SeaSwash(p) * (1.0 - 0.45 * rock) * (1.0 - smoothstep(1.0, 11.0, off)));
}

// How wet the sand is at a height over the still water: the sheet of the last wave darkens it, and it dries while the next
// ones come. Under the water it is no darker than the rest of the bed.
float SeaWetSand(float2 p, float h)
{
    float2 c = SeaSwashCycle(p);
    float now = SeaReach(p, c.x) * SeaClimb(c.y), last = SeaReach(p, c.x - 1.0), before = SeaReach(p, c.x - 2.0);
    float a = 1.0 - smoothstep(now - 0.012, now + 0.02, h);
    float b = (1.0 - smoothstep(last - 0.02, last + 0.03, h)) * (1.0 - 0.35 * c.y);
    float d = (1.0 - smoothstep(before - 0.03, before + 0.05, h)) * 0.65 * (1.0 - 0.55 * c.y);
    float damp = 0.30 * (1.0 - smoothstep(0.30, 0.66, h));
    return max(max(a, b), max(d, damp)) * smoothstep(-0.10, 0.02, h);
}

// ---------------------------------------------------------------- foam

float2 SeaDraw(int2 i)
{
    uint2 q = uint2(i) * uint2(1597334673u, 3812015801u);
    uint n = (q.x ^ q.y) * 1597334673u;
    n ^= n >> 15;
    uint m = n * 2246822519u;
    return float2(n & 0xffffu, (m >> 8) & 0xffffu) * (1.0 / 65535.0);
}

// Bubbles that touch: 1 on the walls between them, 0 in the middle of each.
float SeaCells(float2 p)
{
    int2 at = int2(floor(p));
    float2 f = p - floor(p);
    float a = 8.0, b = 8.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 o = float2(x, y) + 0.12 + 0.76 * SeaDraw(at + int2(x, y)) - f;
        float d = dot(o, o);
        if (d < a) { b = a; a = d; }
        else b = min(b, d);
    }
    return 1.0 - saturate(sqrt(b) - sqrt(a));
}

// Foam pulled into a net. much: 0 nothing, 0.5 threads, 1 solid. Where a bubble is finer than a pixel only the share of
// white is left, so nothing sparkles far away.
float SeaLace(float2 p, float much)
{
    float t = _Time.y;
    // Never the same mesh all over: thicker here, torn open there.
    float thin = 1.0 - much;
    much = saturate(much * lerp(1.0, 0.30 + 1.25 * smoothstep(0.18, 0.80, ZxNoise(p * 0.31 + 3.7) * 0.62 + ZxNoise(p * 0.93 + 8.1) * 0.38), saturate(thin * 2.2)));
    p += 0.80 * (float2(ZxNoise(p * 0.45 + 21.0), ZxNoise(p.yx * 0.45 + 33.0)) - 0.5);
    p += 0.34 * float2(sin(p.y * 0.9 + t * 0.31), sin(p.x * 0.8 - t * 0.27)) + 0.5 * (float2(ZxNoise(p * 0.7), ZxNoise(p.yx * 0.7 + 9.0)) - 0.5);
    float pixel = max(length(fwidth(p)), 1e-4);
    float blur = smoothstep(0.16, 0.62, pixel);
    float share = much * much * 0.9;
    float net = share;
    UNITY_BRANCH
    if (blur < 1.0 && much > 0.01)
    {
        float cells = SeaCells(p) * 0.66 + SeaCells(p * 2.3 + 5.0) * 0.34;
        // Seen from close the walls are made of bubbles themselves.
        float fine = 1.0 - smoothstep(0.02, 0.09, pixel);
        UNITY_BRANCH
        if (fine > 0.0) cells += (SeaCells(p * 7.1 + 2.0) - 0.62) * 0.20 * fine;
        // Thin foam fades before it falls to pieces: only its knots would be left, like little stars.
        float from = min(0.80, 1.0 - 0.9 * pow(much, 2.2)), soft = 0.12 + 0.6 * pixel;
        net = lerp(smoothstep(from, from + soft, cells) * smoothstep(0.02, 0.42, much), share, blur);
    }
    return net;
}

// Relief of thick foam seen from close: heaps of bubbles, 0 in the hollows to 1 on top.
float SeaFroth(float2 p, float away)
{
    float heap = ZxNoise(p * 1.1 + 5.0) * 0.55 + ZxNoise(p * 2.9 + 1.0) * 0.45;
    float near = 1.0 - smoothstep(9.0, 26.0, away);
    UNITY_BRANCH
    if (near > 0.0) heap = lerp(heap, heap * 0.45 + 0.55 * (1.0 - (SeaCells(p * 4.6) * 0.55 + SeaCells(p * 9.8 + 4.0) * 0.45)) * 1.7, near * 0.55);
    return lerp(saturate(heap), 0.55, smoothstep(50.0, 140.0, away));
}

#endif
