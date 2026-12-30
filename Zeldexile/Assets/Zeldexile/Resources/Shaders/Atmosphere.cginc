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
sampler2D _ZxGustMap;   // where the gusts are (WindField.cs): fronts that come in quickly, leave slowly and are followed by a calm
float4 _ZxGust;         // xy how far the map has travelled, z 1 / its size in metres, w 1 while it blows

// The gust at a place, 0 calm to 1; 0.4 on average.
float ZxGust(float2 xz)
{
    float2 p = float2(dot(xz, float2(0.8, 0.6)), dot(xz, float2(-0.6, 0.8))) * _ZxGust.z - _ZxGust.xy;
    return _ZxGust.w > 0.5 ? tex2Dlod(_ZxGustMap, float4(p, 0, 0)).r : 0.4;
}
// Strength of the wind at a place: _ZxWind.z where the gust is of the average.
float ZxWindOf(float gust) { return _ZxWind.z * (0.5 + 1.25 * gust); }
float ZxWindAt(float2 xz) { return ZxWindOf(ZxGust(xz)); }
// Grass that a gust lays over shows its paler back: the wave one sees cross a meadow.
float ZxGustSheen(float gust) { return 1.0 + (gust - 0.4) * 0.30 * saturate(_ZxWind.z * 2.0); }
float4 _ZxCanopy;      // world ridge centre, roof pitch (zero when absent)
float4 _ZxAwning;      // across axis xz, half width and half depth
float4 _ZxRainSlant;   // horizontal displacement per metre of descent

float3 ZxAmbientOut() { return _ZxAmbient.a > 0.0 ? _ZxAmbient.rgb : float3(1, 1, 1); }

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

// Rooms (Indoors.cs): the four nearest to the camera, closest first. Inside one of them the sky no longer fills the
// shade; a cave reads the light baked at each spot by Tools/Caverna instead.
#define ZX_ROOMS 4
float4 _ZxRoomAt[ZX_ROOMS];    // xyz middle of the floor, w = 1 when in use
float4 _ZxRoomAxis[ZX_ROOMS];  // x cos, y sin of the yaw, z daylight left inside, w warmth of the fire
float4 _ZxRoomHalf[ZX_ROOMS];  // x half width, y height of the walls, z half depth, w rise of the ridge
float4 _ZxRoomKind[ZX_ROOMS];  // x ridge along the width, y cave
sampler3D _ZxCaveLight;
float4 _ZxCaveMin, _ZxCaveSize; // corner and size of the baked grid, in world metres; w = 1 when loaded

// The baked light of the cave: r sky, g torches, b crystals, stored as square roots.
float3 ZxCaveGlow(float3 baked, float3 p)
{
    float3 l = baked * baked;
    float day = _ZxSunDir.w;
    float3 sky = (_ZxAmbient.a > 0.0 ? _ZxAmbient.rgb : 1.0) * lerp(0.42, 1.0, day) * float3(0.72, 0.79, 0.94);
    // At the mouth it meets the shade of the cliff; deeper in, eyes get used to less.
    l.r *= lerp(1.62, 1.0, l.r);
    float t = _Time.y;
    float flame = 0.93 + 0.045 * sin(t * 7.3 + p.x * 0.31 + p.z * 0.17) + 0.035 * sin(t * 12.7 + p.x * 0.23 - p.z * 0.41);
    return l.r * sky + l.g * 2.0 * flame * float3(1.30, 0.86, 0.50) + l.b * float3(0.24, 0.80, 1.02) * (0.96 + 0.04 * sin(t * 0.8))
         + float3(0.034, 0.041, 0.055);
}

static float zxRoom = 0;        // how far inside a room this pixel is
static float3 zxRoomLight = 0;  // what fills its shade there

float ZxRoomDepth(float3 p, int k, out float3 q)
{
    float3 d = p - _ZxRoomAt[k].xyz;
    float4 axis = _ZxRoomAxis[k], size = _ZxRoomHalf[k];
    q = float3(axis.x * d.x - axis.y * d.z, d.y, axis.y * d.x + axis.x * d.z);
    float slope = _ZxRoomKind[k].x > 0.5 ? abs(q.z) / size.z : abs(q.x) / size.x;
    float top = size.y + size.w * (1.0 - slope);
    return min(min(size.x - abs(q.x), size.z - abs(q.z)), min(q.y + 0.32, top - q.y));
}

// Call with the world position before shading; ZxAmbientFor then answers for the room.
void ZxEnter(float3 p)
{
    zxRoom = 0;
    [loop] for (int k = 0; k < ZX_ROOMS; k++)
    {
        if (_ZxRoomAt[k].w < 0.5) break;
        float3 q;
        float depth = ZxRoomDepth(p, k, q);
        if (depth <= 0.0) continue;
        if (_ZxRoomKind[k].y > 0.5)
        {
            float4 baked = tex3Dlod(_ZxCaveLight, float4((p - _ZxCaveMin.xyz) / _ZxCaveSize.xyz, 0));
            // Cells inside the rock are empty: only what the open ones say counts.
            zxRoom = smoothstep(0.08, 0.55, baked.a);
            zxRoomLight = ZxCaveGlow(baked.rgb / max(baked.a, 0.05), p) * 1.12;
        }
        else
        {
            zxRoom = smoothstep(0.0, 0.05, depth);
            // Corners gather shade: every surface lies on one face of the room, so skip the closest one.
            float3 e = max(0.0, float3(_ZxRoomHalf[k].x - abs(q.x), q.y - 0.14, _ZxRoomHalf[k].z - abs(q.z)));
            float3 s = exp(-e * 1.9);
            float corner = 1.0 - 0.40 * saturate(s.x + s.y + s.z - max(s.x, max(s.y, s.z)));
            zxRoomLight = (ZxAmbientOut() * _ZxRoomAxis[k].z + float3(0.30, 0.185, 0.095) * _ZxRoomAxis[k].w) * corner;
        }
        return;
    }
}

float ZxInRoom(float3 p)
{
    [loop] for (int k = 0; k < ZX_ROOMS; k++)
    {
        if (_ZxRoomAt[k].w < 0.5) break;
        float3 q;
        if (ZxRoomDepth(p, k, q) <= 0.0) continue;
        return _ZxRoomKind[k].y > 0.5 ? smoothstep(0.1, 0.5, tex3Dlod(_ZxCaveLight, float4((p - _ZxCaveMin.xyz) / _ZxCaveSize.xyz, 0)).a) : 1.0;
    }
    return 0.0;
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

// The same thing as one multiplication and one sum (rgb what is added, a what is left of the colour), for blades and
// leaves so small that their corners are enough.
float4 ZxAtmosphereAt(float3 worldPos)
{
    if (_ZxFogParams.y <= _ZxFogParams.x) return float4(0, 0, 0, 1);
    float d = distance(worldPos, _WorldSpaceCameraPos);
    float aerial = saturate((d - _ZxFogParams.x * 0.4) / _ZxFogParams.y) * _ZxAerialTint.a, fog = ZxFogAmount(worldPos);
    return float4(_ZxAerialTint.rgb * (0.45 * aerial * (1.0 - fog)) + ZxFogColorFor((worldPos - _WorldSpaceCameraPos) / max(d, 1e-4)) * fog,
                  (1.0 - 0.45 * aerial) * (1.0 - fog));
}

// Lines drawn between two widths in pixels were tuned at 1080 lines: on a finer screen the same line takes more of them.
float ZxFiner() { return max(1.0, _ScreenParams.y / 1080.0); }

float3 ZxAmbient()
{
    return _ZxAmbient.a > 0.0 ? _ZxAmbient.rgb : float3(1, 1, 1);
}

// Shadow-side light that varies with the face direction: bluish sky above, warm green bounce below,
// so shade reads as filled by the world around it instead of one flat tint.
float3 ZxAmbientFor(float3 normal)
{
    float3 a = lerp(ZxAmbient(), zxRoomLight, zxRoom);
    if (_ZxHemiSky.a <= 0.0) return a;
    return a * lerp(_ZxHemiGround.rgb, _ZxHemiSky.rgb, saturate(normal.y * 0.5 + 0.5));
}

#endif
