#ifndef ZELDEXILE_ATMOSPHERE
#define ZELDEXILE_ATMOSPHERE

// Globals written every frame by AtmosphereController (time of day + weather).
float4 _ZxSkyZenith;
float4 _ZxSkyHorizon;
float4 _ZxSkyGround;
float4 _ZxFogColor;
float4 _ZxFogParams;    // x start (m), y end (m), z height falloff (1/m), w max density
float4 _ZxAerialTint;   // rgb distant haze color, a strength
float4 _ZxSunColor;
float4 _ZxSunDir;       // xyz direction toward the sun, w fades from night to day
float4 _ZxSkyTime;      // local hour, blood moon, rain, twilight
float4 _ZxKeyLight;     // x direct light, y intensity, z overcast, w controller active
float4 _ZxAmbient;      // rgb multiplier for the shadow side, a = 1 when set
float4 _ZxHemiSky;      // rgb fill from the sky on shadowed faces looking up, a = 1 when set
float4 _ZxHemiGround;   // rgb light bounced off the ground onto shadowed faces looking down
float4 _ZxCloudParams;  // x coverage, y scale, z speed, w shadow strength
float4 _ZxWind;         // xy direction, z strength, w gust time
float _ZxWetness;
float4 _ZxAirTravel;    // integrated horizontal flow, independent of session age
float4 _ZxCanopy;      // world ridge centre, roof pitch (zero when absent)
float4 _ZxAwning;      // across axis xz, half width and half depth
float4 _ZxRainSlant;   // horizontal displacement per metre of descent

float ZxUnderCanvas(float3 p, float2 slant)
{
    if (_ZxCanopy.w < 0.001) return 0;
    float2 across = _ZxAwning.xy;
    float2 delta = p.xz - _ZxCanopy.xz;
    float h = _ZxCanopy.y - p.y;
    float depth = h - _ZxCanopy.w * abs(dot(delta - h * slant,across));
    delta -= depth * slant;
    float2 edges = _ZxAwning.zw - abs(float2(dot(delta,across),dot(delta,float2(-across.y,across.x))));
    return smoothstep(-0.09,0.10,min(min(edges.x,edges.y),depth));
}
float4 _ZxPlayerPos;    // xyz the hero's feet, w = 1 when set

#include "BootShade.cginc"

// Contact shade under the hero: a soft dark pool on ground-facing surfaces right below the feet (a capsule
// stand-in for ambient occlusion), fading as the hero leaves the ground. 1 = no shade.
float ZxContactShade(float3 worldPos, float3 normal)
{
    if (_ZxPlayerPos.w <= 0.0) return 1.0;
    float d = distance(worldPos.xz, _ZxPlayerPos.xz);
    float below = _ZxPlayerPos.y - worldPos.y;
    float pool = 1.0 - smoothstep(0.10, 0.65, d);
    float near = (1.0 - smoothstep(0.0, 0.92, below)) * smoothstep(-0.35, -0.12, below);
    float body = 1.0 - 0.174 * pool * near * saturate(normal.y * 1.5 - 0.2);
    return ZxBootShade(worldPos, normal, body);
}

float ZxHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ZxNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = ZxHash(i);
    float b = ZxHash(i + float2(1, 0));
    float c = ZxHash(i + float2(0, 1));
    float d = ZxHash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float ZxClouds(float2 uv)
{
    return ZxNoise(uv) * 0.6 + ZxNoise(uv * 2.17 + 17.0) * 0.28 + ZxNoise(uv * 4.9 + 3.0) * 0.12;
}

// Painterly brightness patches of the meadows (about 0.9..1.1), shared by the terrain and the grass blades
// so both drift lighter and darker together; warm is where the patch also turns a little yellow.
float ZxGroundPatch(float2 xz, out float warm)
{
    float a = ZxNoise(xz * 0.031);
    float b = ZxNoise(xz * 0.093 + 7.3);
    float c = ZxNoise(xz * 0.37 + 3.1);
    warm = smoothstep(0.36, 0.79, a * 0.7 + b * 0.3);
    return 0.81 + a * 0.22 + b * 0.11 + c * 0.03;
}

// 1 = full sun, lower under a cloud shadow sweeping over the ground.
float ZxCloudShadow(float3 worldPos)
{
    float direct = _ZxKeyLight.w > 0 ? _ZxKeyLight.x : 1.0;
    if (_ZxCloudParams.w <= 0.0) return direct;
    float2 uv = worldPos.xz * _ZxCloudParams.y - _ZxAirTravel.xy * _ZxCloudParams.z;
    float n = ZxClouds(uv);
    float cover = smoothstep(1.0 - _ZxCloudParams.x, 1.0 - _ZxCloudParams.x + 0.12, n);
    return direct * (1.0 - cover * _ZxCloudParams.w);
}

float ZxFogAmount(float3 worldPos)
{
    if (_ZxFogParams.y <= _ZxFogParams.x) return 0.0;
    float d = distance(worldPos, _WorldSpaceCameraPos);
    float dist = saturate((d - _ZxFogParams.x) / (_ZxFogParams.y - _ZxFogParams.x));
    float heightFade = exp(-max(0.0, worldPos.y) * _ZxFogParams.z);
    return saturate(dist * lerp(1.0, heightFade, 0.66)) * _ZxFogParams.w;
}

float3 ZxFogColorFor(float3 viewDir)
{
    float dotSun = dot(viewDir, _ZxSunDir.xyz);
    float sun = pow(saturate(dotSun), 6.0);
    float moon = pow(saturate(-dotSun), 8.0);
    float day = _ZxSunDir.w;
    float3 tint = lerp(_ZxFogColor.rgb, _ZxSunColor.rgb, sun * (0.42 + _ZxSkyTime.w * 0.26) * day);
    tint = lerp(tint, _ZxSkyHorizon.rgb, (1.0-day)*moon*0.64);
    return tint;
}

// Aerial perspective (distant shapes drift toward a blue haze) followed by fog colored by the sky.
float3 ZxApplyAtmosphere(float3 color, float3 worldPos)
{
    if (_ZxFogParams.y <= _ZxFogParams.x) return color;
    float d = distance(worldPos, _WorldSpaceCameraPos);
    float aerial = saturate((d - _ZxFogParams.x * 0.4) / _ZxFogParams.y);
    color = lerp(color, color * 0.55 + _ZxAerialTint.rgb * 0.45, aerial * _ZxAerialTint.a);
    float3 viewDir = normalize(worldPos - _WorldSpaceCameraPos);
    return lerp(color, ZxFogColorFor(viewDir), ZxFogAmount(worldPos));
}

float3 ZxAmbient()
{
    return _ZxAmbient.a > 0.0 ? _ZxAmbient.rgb : float3(1, 1, 1);
}

// Shadow-side light that varies with the face direction: bluish sky above, warm green bounce below,
// so shade reads as filled by the world around it instead of one flat tint.
float3 ZxAmbientFor(float3 normal)
{
    float3 a = ZxAmbient();
    if (_ZxHemiSky.a <= 0.0) return a;
    return a * lerp(_ZxHemiGround.rgb, _ZxHemiSky.rgb, saturate(normal.y * 0.5 + 0.5));
}

#endif
