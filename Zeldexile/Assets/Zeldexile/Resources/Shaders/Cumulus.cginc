#ifndef ZELDEXILE_CUMULUS
#define ZELDEXILE_CUMULUS

// A bank is a union of overlapping domes in the tangent plane of the
// horizon. The third coordinate of the normal is toward the observer.
// Keep a narrow penumbra where one illuminated lobe crosses another.
float2 ZxCloudDome(float2 p, float2 center, float2 radii, float3 light)
{
    float2 q = (p - center) / radii;
    float field = 1.0 - dot(q,q);
    float facing = dot(q,light.xy) + light.z * sqrt(saturate(field));
    float lit = 0.62 * smoothstep(-0.21,0.64,facing) + 0.38 * smoothstep(0.24,0.38,facing);
    return float2(field,lit);
}

float2 ZxCloudUnion(float2 back, float2 front)
{
    float overlap = smoothstep(-0.34, 0.08, front.x - back.x);
    float shadow = 0.11 * smoothstep(-0.34,0.02,front.x) * (1.0 - overlap);
    return float2(max(back.x,front.x),lerp(back.y - shadow,front.y,overlap));
}

float2 ZxBankProfile(float2 p, float id, float cover, float3 light)
{
    // Fourteen cells meet at the back of the panorama. The ID wraps before
    // hashing, including when a small amount of turbulence crosses the seam.
    id -= 14.0 * floor(id / 14.0);
    float r = ZxHash(float2(id,2.8));
    float w = ZxHash(float2(4.7,id));
    float a = ZxHash(float2(id,19.7));
    float flip = a > 0.5 ? -1.0 : 1.0;
    float tower = 0.13 + 0.57 * r + 0.12 * (w - 0.35) + 0.28 * (cover - 0.40);
    tower = max(0.105,tower * (0.60 + 0.56 * smoothstep(0.04,0.51,a)));
    // Lower saddle in the west between two taller banks.
    tower *= 1.0 - 0.41 * saturate(1.0 - abs(id - 4.0));
    p.x = (p.x * flip + (w - 0.5) * 0.29) / (0.68 + a * 0.49 + 0.25 * (cover - 0.40));
    light.x *= flip;
    p.y -= 0.075 + 0.049 * w + 0.023 * sin(id * 1.8);

    float2 mass = ZxCloudDome(p,float2(-0.07,0.61*tower),float2(0.222+0.127*w,0.365*tower),light);
    float2 left = ZxCloudDome(p,float2(-0.286,0.423*tower),float2(0.202+0.083*a,0.31*tower),light);
    float2 right = ZxCloudDome(p,float2(0.19,0.453*tower),float2(0.22+0.087*r,0.30*tower+0.065*w),light);
    mass = ZxCloudUnion(mass,left);
    mass = ZxCloudUnion(mass,right);

    // Ruffled leading edge and a shallow apron of vapour at the base.
    float2 apron = ZxCloudDome(p,float2(0.01,0.13*tower),float2(0.59,0.064+0.12*tower),light);
    float2 fold = ZxCloudDome(p,float2(0.055,0.41*tower),float2(0.162+0.045*w,0.235*tower),light);
    mass = ZxCloudUnion(mass,apron);
    mass = ZxCloudUnion(mass,fold);
    mass.y *= 0.42 + 0.58 * smoothstep(0.04,0.71,p.y/tower);
    return mass;
}

// A short rounded lobe, compact enough to vanish at the edge of
// the four surrounding lattice cells. No discontinuity as the wind blows.
float ZxBillow(float2 p, float2 anchor)
{
    float seed = ZxHash(anchor);
    float2 q = p - anchor - 0.48 * (float2(seed,frac(17.51*seed))-0.5);
    return saturate(1.0-dot(q,q)*(1.89 + seed*0.62));
}

float3 ZxCloudLayers(float3 col, float3 d)
{
    if (d.y <= 0.0) return col;
    float day = saturate(_ZxSunDir.w);
    float cover = _ZxCloudParams.x;
    float dusk = _ZxSkyTime.w;
    float storm = _ZxSkyTime.z;
    float blood = _ZxSkyTime.y;
    float3 light = _ZxSunDir.xyz * (2.0 * day - 1.0);
    float alignment = dot(d,light);
    float halo = pow(saturate(alignment), 7.0);
    float towardSun = saturate(0.5 + 0.5 * dot(d,_ZxSunDir.xyz));

    // Use reflected sky colour on the shadow side. Golden light on high
    // crests outlasts the light on the ground as the sun crosses the horizon.
    float3 silver = lerp(float3(0.22,0.30,0.49),float3(0.995,0.995,0.985),day);
    silver = lerp(silver,float3(0.74,0.23,0.19),blood);
    silver = lerp(silver,float3(1.0,0.66,0.48) + float3(0,0.14,0.12)*towardSun,dusk * 0.84);
    float3 shadow = lerp(_ZxSkyZenith.rgb,_ZxFogColor.rgb,0.62);
    shadow = lerp(shadow,float3(0.59,0.69,0.85),day * (1.0-dusk) * 0.74);
    shadow = lerp(shadow,float3(0.41,0.34,0.52),dusk*0.67);
    shadow *= lerp(0.57,0.96,saturate(day+dusk));
    silver = lerp(silver, _ZxFogColor.rgb * 1.10, storm * 0.89);
    shadow *= 1.0 - 0.49 * storm;
    float3 rim = lerp(_ZxSunColor.rgb,float3(1.0,0.78,0.52),dusk);
    rim *= (0.32 + day * 0.68) * (1.0 - 0.82 * storm);
    float2 flow = _ZxWind.xy * _Time.y * _ZxCloudParams.z;

    if (d.y < 0.51)
    {
        float2 ring = normalize(d.xz);
        float2 tangent = float2(ring.y, -ring.x);
        // Distort the silhouettes on the continuous ring, never on the seam.
        float2 wind = flow * 0.56;
        float2 coord = ring * (19.0 + d.y * 29.0) - wind;
        float rough = ZxNoise(coord) - 0.5;
        float fine = ZxNoise(coord * 2.96 - wind * 0.52 + 13.6) - 0.5;
        float scallop = abs(ZxNoise(coord * 0.49 - 8.2) - 0.5);
        float u = atan2(ring.x,ring.y) * 2.228169 + 7.0;
        u -= 0.64 * smoothstep(0.15,0.94,dot(ring,float2(-0.866025,0.5)));
        u += 0.20 * sin(u * 1.346397 + 0.77);
        u += rough * 0.045 + fine * 0.020 + (ZxNoise(ring * 3.8 - wind*0.25)-0.5)*0.41;
        float v = d.y * 2.228169 + (scallop-0.17)*0.14 + rough*0.052 + fine*0.024;
        float3 normalLight = float3(dot(tangent,light.xz), light.y, -dot(ring,light.xz));
        float2 bank = ZxBankProfile(float2(frac(u),v),floor(u),cover,normalLight);
        float2 other = ZxBankProfile(float2(frac(u)-1.0,v),floor(u)+1.0,cover,normalLight);
        bank = ZxCloudUnion(bank,other);

        float visibility = smoothstep(0.012,0.112,d.y) * (1.0 - smoothstep(0.42,0.51,d.y));
        float alpha = smoothstep(-0.067,0.082,bank.x) * visibility;
        float crest = 1.0 - smoothstep(0.0,0.32,bank.x);
        float scatter = 0.12 + 0.65 * halo;
        float tone = saturate(0.11 + 0.84*bank.y + rough*0.15 + fine*0.10 + crest*0.13);
        float3 body = lerp(shadow,silver,tone);
        float bounce = 1.0 - smoothstep(0.08,0.30,d.y);
        body += rim * bounce * (0.048 + dusk * (0.05 + towardSun*0.16));
        body += rim * (crest*scatter + 0.08*halo);
        body = lerp(body,_ZxSkyHorizon.rgb,0.08 + 0.37*(1.0-smoothstep(0.05,0.26,d.y)));
        col = lerp(col,body,alpha * (0.97 - 0.50*storm) * (1.0 - 0.18*halo));
    }

    if (d.y > 0.068)
    {
        // Same world scale, threshold and advection as ZxCloudShadow. Curve
        // the projection near the horizon to keep individual banks readable.
        float projection = (1.75 * _CloudHeight) * rsqrt(0.026 + d.y*d.y);
        float2 uv = _WorldSpaceCameraPos.xz * _ZxCloudParams.y + projection*d.xz - flow;
        float core = ZxClouds(uv);
        float detail = ZxNoise(uv*21.7 - flow*0.22) - 0.5;
        float tufts = ZxNoise(uv*10.3 + 4.7) - 0.5;
        float2 p = uv*4.21 + tufts*0.137 + float2(detail*0.074,0.0);
        float2 cell = floor(p);
        float dome = max(max(ZxBillow(p,cell),ZxBillow(p,cell+float2(1,0))),
                         max(ZxBillow(p,cell+float2(0,1)),ZxBillow(p,cell+1.0)));
        float depth = core + cover - 1.0 + (dome-0.46)*0.050 + detail*0.051 + tufts*0.092;
        float alpha = smoothstep(-0.017,0.033,depth);
        float heightFade = smoothstep(0.11,0.34,d.y);
        float through = 1.0 - smoothstep(-0.01,0.055,depth);
        float density = smoothstep(0.0,0.25,depth);
        // A second sample along the projected light vector estimates the
        // thickness in the light path without marching through a volume.
        float2 toLight = light.xz - d.xz * max(0.08,light.y);
        float facing = core - ZxClouds(uv + toLight * 0.115);
        float tone = 0.57 + 3.65*facing - 0.32*density + tufts*0.28 + detail*0.12 + 0.20*dome;
        tone = lerp(tone,smoothstep(0.39,0.64,tone),0.27);
        // A thick ceiling is lit through gaps between broad rain bands.
        float ceiling = smoothstep(0.18,0.60,cover-0.37);
        float slate = 0.16 + 0.55 * smoothstep(0.21,0.68,1.0-core) + 1.48 * facing;
        tone = lerp(tone,slate + tufts*0.097 + detail*0.045,ceiling);
        float3 body = lerp(shadow,silver,saturate(tone));
        body += rim * density * (0.041 + 0.17 * dusk * towardSun);
        body += rim * through * (0.07 + 0.24*halo) * saturate(tone + 0.32);
        body += rim * 0.074 * halo * (1.0-density);
        float veil = 0.18 * smoothstep(-0.12,0.02,depth) * (1.0-alpha);
        col = lerp(col,body,(alpha*(0.90+0.09*density - 0.14*halo*(1.0-storm))+veil)*heightFade);
    }
    return col;
}
#endif
