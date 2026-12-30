float4 _ZxWaterContact;
float4 _ZxWakeTrail[6]; // fixed-size history, newest point is also _ZxWaterContact
float4 _ZxSwimmer;      // xyz lies on surface, w = activity, zero when ashore
float4 _ZxSwimDir;

float ZxRipples(float3 p, inout float3 normal)
{
    float t = _Time.y;
    float2 drift = p.xz * float2(1.3, 3.1) - _ZxAirTravel.xy;
    float2 slope = float2(ZxNoise(drift), ZxNoise(drift.yx * 1.7 + t * 0.47)) - 0.5;
    float pixel = clamp(length(fwidth(p.xz)), 0.001, 1.0);
    float close = 1.0 - smoothstep(0.09, 0.65, pixel);
    // A gust ruffles the water where it touches it, and leaves it smooth behind (cat's paws).
    float2 perturb = slope * (0.135 + 0.07 * ZxGust(p.xz) + 0.15 * _ZxWind.z) * (0.31 + 0.69 * close);
    float contact = 0;
    // A hand entering the water should not erase the previous crescent. Reject
    // the rest of the valley before evaluating the six most recent contacts.
    float2 last = p.xz - _ZxWaterContact.xz;
    UNITY_BRANCH
    if (t - _ZxWaterContact.w < 1.6 && dot(last,last) < 121.0 && _ZxWaterContact.w > 0.0)
    {
        float broken = ZxNoise(p.xz * 7.4 - _ZxAirTravel.xy);
        [unroll] for (int k=0; k<6; ++k)
        {
            float4 center = _ZxWakeTrail[k];
            float age = t - center.w;
            float2 delta = p.xz - center.xz;
            float radius = length(delta);
            float crest = radius - 1.45 * age + 0.057 * slope.x + 0.022 * (broken-0.5);
            float wave = min(abs(crest), abs(crest + 0.18) * 1.6);
            float fade = saturate(1.0 - age * 0.74) * step(0.001,center.w) * step(0.0,age)
                       * (1.0 - smoothstep(0.22,0.65,abs(center.y - p.y)));
            float width = 0.027 + 0.016 * broken + 0.36 * pixel;
            float foam = (1.0 - smoothstep(0.005, width, wave)) * fade;
            contact += foam * (0.2 + 0.73 * smoothstep(0.18,0.76,broken + slope.y * 0.51));
            perturb += delta * (0.40 * foam * clamp(crest * 19, -1, 1) / max(0.05,radius));
        }
    }
    float2 travel = _ZxSwimmer.xz - p.xz;
    UNITY_BRANCH
    if (_ZxSwimmer.w > 0 && dot(travel,travel) < 24.0 && abs(_ZxSwimmer.y-p.y) < 0.4)
    {
        float d = dot(travel, _ZxSwimDir.xy);
        float2 side = float2(_ZxSwimDir.y, -_ZxSwimDir.x);
        float across = dot(travel, side);
        float turbulence = ZxNoise(drift * 2.6 + float2(0, t * 2.2));
        float aeration = ZxNoise(p.xz * 16.0 - _ZxSwimDir.xy * t * 6.5);
        float front = abs(across) - (0.235 + 0.32 * d + 0.12 * slope.x + 0.06 * turbulence);
        float V = (1 - smoothstep(0.02, 0.105 + 0.084 * turbulence, abs(front)))
                 * smoothstep(-0.61, -0.06, d) * (1 - smoothstep(0.0, 3.25, d));
        float churn = (1-smoothstep(0.18,0.53,abs(across))) * smoothstep(-0.53,0.24,d)
                    * (1.0 - smoothstep(0.54, 2.12, d));
        float froth = smoothstep(0.32, 0.78, aeration * 0.42 + turbulence * 0.58);
        contact += _ZxSwimmer.w * (V * (0.24 + froth) + churn * froth * froth * 0.89);
        perturb += _ZxSwimmer.w * (V * side * sign(across) * 0.13 + churn * slope * 0.48);
    }
    normal = normalize(normal + float3(perturb.x,0,perturb.y));
    if (_ZxSkyTime.z > 0.01 && close > 0.0)
    {
        // Each drop gets a new position and impact time, even in still water.
        float2 cell = p.xz * 2.07;
        float seed = ZxHash(floor(cell));
        float cycle = t * (1.51 + seed * 0.84) + seed;
        float2 center = frac(float2(73.2,41.3) * seed + floor(cycle) * float2(0.31,0.69));
        float phase = frac(cycle);
        float r = length(frac(cell) - 0.34 - center * 0.32);
        float width = 0.026 + min(0.074, pixel * 1.47);
        float ring = abs(r - phase * 0.357);
        float echo = abs(r - (phase - 0.23) * 0.31);
        float foam = 1 - smoothstep(0.005,width,min(ring,echo*1.61));
        contact += foam * (1 - phase) * _ZxSkyTime.z * 0.54 * close * saturate(0.03/width);
    }
    return saturate(contact);
}
