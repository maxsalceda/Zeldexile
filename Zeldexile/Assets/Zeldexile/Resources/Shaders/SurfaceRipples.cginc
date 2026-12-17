float4 _ZxWaterContact;

float ZxRipples(float3 p, inout float3 normal)
{
    float t = _Time.y;
    float2 drift = p.xz * float2(1.3, 3.1) - _ZxWind.xy * t;
    float2 slope = float2(ZxNoise(drift), ZxNoise(drift.yx * 1.7 + t * 0.47)) - 0.5;
    normal = normalize(normal + float3(slope.x, 0, slope.y) * (0.21 + 0.18 * _ZxWind.z));
    float age = t - _ZxWaterContact.w;
    float radius = distance(p.xz, _ZxWaterContact.xz);
    float front = radius - age * 1.52;
    float wave = min(abs(front), abs(front + 0.23));
    float contact = (1 - smoothstep(0.01, 0.046, wave)) * saturate(1 - age)
                  * step(0.001, _ZxWaterContact.w) * saturate(1.5 - abs(p.y - _ZxWaterContact.y));
    if (_ZxWetness > 0.01)
    {
        float2 cell = p.xz * 1.8;
        float phase = frac(t * 1.9 + ZxHash(floor(cell)));
        float ring = abs(length(frac(cell) - 0.5) - phase * 0.46);
        contact += (1 - smoothstep(0.008, 0.044, ring)) * (1 - phase) * _ZxWetness * 0.46;
    }
    return saturate(contact);
}
