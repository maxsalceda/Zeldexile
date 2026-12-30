// The open sea: swell, waves that break over the bar and run up the sand, foam, and salt colours from clear turquoise to deep blue.
Shader "Zeldexile/Sea"
{
    Properties
    {
        // Colours of the water over sand, by depth: 0, 1.7, 4.6, 11 and 20 m.
        _Edge ("Edge", Color) = (0.70,0.96,0.90,1)
        _Shallow ("Shallow", Color) = (0.24,0.82,0.82,1)
        _Middle ("Middle", Color) = (0.050,0.52,0.70,1)
        _Deep ("Deep", Color) = (0.022,0.27,0.52,1)
        _Abyss ("Abyss", Color) = (0.018,0.16,0.38,1)
        _Foam ("Foam", Color) = (0.97,0.99,1,0.96)
        _ShadowTint ("Shadow Tint", Color) = (0.70,0.76,0.92,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Atmosphere.cginc"
            #include "SurfaceRipples.cginc"
            #include "Lake.cginc"
            #include "Sea.cginc"

            fixed4 _Edge, _Shallow, _Middle, _Deep, _Abyss, _Foam, _ShadowTint;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            // A mesh without the second and third channels is open sea: flat, blue, without foam. The ring to the horizon is one.
            struct appdata
            {
                float4 vertex : POSITION;
                float3 bed : TEXCOORD0;    // still water over the bed (m), steepness of the bed, presence
                float4 coast : TEXCOORD1;  // metres in from the line 120 m out of the sand (0 = open sea), waves 0..1 (0 at the border), rocky shore, seagrass
                float2 seaward : TEXCOORD2; // rate of the distance to the sand along x and z
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float4 bed : TEXCOORD2;     // w: height of the wave
                float4 coast : TEXCOORD3;   // x: metres out from the sand
                float3 normal : TEXCOORD4;
                float eyeDepth : TEXCOORD5;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float off = SEA_COAST - v.coast.x;
                float wave = SeaHeight(world.xz, off, v.coast.y, v.coast.z);
                const float e = 0.6;
                float2 slope = 0;
                if (v.coast.y > 0.0)
                    slope = float2(SeaHeight(world.xz + float2(e, 0), off + v.seaward.x * e, v.coast.y, v.coast.z),
                                   SeaHeight(world.xz + float2(0, e), off + v.seaward.y * e, v.coast.y, v.coast.z)) - wave;
                o.normal = float3(-slope.x / e, 1, -slope.y / e);
                float level = world.y;
                world.y += wave;
                // A lens that floats on the water is never swallowed by a crest: the sheet bows under it.
                float over = _WorldSpaceCameraPos.y - level;
                if (over > 0.0) world.y = min(world.y, lerp(_WorldSpaceCameraPos.y - 0.13, level + 2.0, smoothstep(1.5, 7.0, distance(world.xz, _WorldSpaceCameraPos.xz))));
                o.bed = float4(v.bed, world.y - level);
                o.coast = float4(off, v.coast.yzw);
                o.world = world;
                o.pos = UnityWorldToClipPos(world);
                // From below, Underwater.shader draws the surface: the back of a far wave must not come through it.
                if (_ZxWater.y > 0.0) o.pos = float4(0, 0, -2, 1);
                o.screen = ComputeScreenPos(o.pos);
                o.eyeDepth = -UnityWorldToViewPos(world).z;
                return o;
            }

            float3 Body(float d)
            {
                float3 c = lerp(_Edge.rgb, _Shallow.rgb, smoothstep(0.0, 1.7, d));
                c = lerp(c, _Middle.rgb, smoothstep(1.2, 4.6, d));
                c = lerp(c, _Deep.rgb, smoothstep(3.8, 11.0, d));
                return lerp(c, _Abyss.rgb, smoothstep(9.0, 20.0, d));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float off = i.coast.x, swell = i.coast.y, rock = i.coast.z;
                float3 eye = _WorldSpaceCameraPos - i.world;
                float away = length(eye);
                float3 view = eye / away;

                float3 broad = normalize(i.normal);
                float3 n = broad;
                float rings = ZxRipples(i.world, n);
                // The small ripples melt away with distance: seen from far they would only sparkle.
                float calm = smoothstep(26.0, 210.0, away);
                n = normalize(lerp(n, broad, calm * 0.93));

                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float vertical = max(0.14, abs(view.y));
                float depth = max(0, scene - i.eyeDepth);
                float bottom = depth * vertical;
                float column = max(0.0, i.bed.x + i.bed.w);
                // Looking along the surface one sees less of what lies under it.
                float through = min(depth * max(0.36, abs(view.y)), column + 0.4);
                // Close to the sand what counts is the sheet itself; further out the water under this very point.
                float water = lerp(bottom, column, smoothstep(0.3, 1.6, column));

                float day = ZxCloudShadow(i.world);
                float3 sunward = normalize(_WorldSpaceLightPos0.xyz);
                float lit = smoothstep(0.0, 0.10, dot(n, sunward)) * day;
                float3 fill = _ShadowTint.rgb * ZxAmbient();
                float3 light = lerp(fill, _LightColor0.rgb, lit);

                float wide = ZxNoise(p * 0.021 + _ZxAirTravel.yx * 0.006);
                float mid = ZxNoise(p * 0.11 - _ZxAirTravel.xy * 0.02);
                float large = lerp(ZxNoise(p * 0.60 + _ZxAirTravel.yx * 0.21), 0.5, smoothstep(60.0, 190.0, away));

                float3 c = Body(water + (mid - 0.5) * 0.7 * smoothstep(1.0, 4.0, water) + (wide - 0.5) * 3.0 * smoothstep(4.0, 9.0, water));
                // Meadows of seagrass show as darker, greener stains.
                c *= lerp(1.0, float3(0.50, 0.74, 0.70), i.coast.w * smoothstep(1.3, 2.8, water) * (1.0 - smoothstep(8.0, 13.0, water)));
                // The slopes of the waves: the face turned to the light is paler, and light comes through a thin crest.
                float slant = dot(broad.xz, sunward.xz) * day * _ZxSunDir.w;
                c *= (1.0 + clamp(slant * 1.5, -0.22, 0.30) + (large - 0.5) * 0.09 + (wide - 0.5) * 0.12 * smoothstep(6.0, 14.0, water)) * light;
                float crest = smoothstep(0.08, 0.40, i.bed.w) * smoothstep(3.0, 14.0, off) * (1.0 - smoothstep(60.0, 95.0, off));
                c = lerp(c, float3(0.24, 0.86, 0.80) * light, crest * 0.42);

                // The skin of the water nearby: every ripple has a lighter and a darker side.
                float2 ruffle = n.xz - broad.xz;
                c *= 1.0 + clamp(dot(ruffle, float2(0.62, 0.78)) * 1.9, -0.16, 0.22) * smoothstep(0.1, 0.8, water);

                float a = lerp(0.10, 0.52, smoothstep(0.02, 0.60, through));
                a = lerp(a, 0.97, smoothstep(0.7, 3.4, through));
                a = lerp(a, 0.97, smoothstep(16.0, 85.0, away) * smoothstep(0.5, 1.5, column));
                // Where the bed falls away behind a bank, the ray runs on through far more water than there is under this point.
                float beyond = depth - column / max(abs(view.y), 0.02);
                a = lerp(a, 0.97, smoothstep(3.0, 15.0, beyond) * smoothstep(0.1, 0.6, column));

                // Light dancing on the sand.
                float3 dance = 0;
                UNITY_BRANCH
                if (away < 75.0 && through < 3.0)
                {
                    float3 bed = _WorldSpaceCameraPos - view * away * (scene / max(i.eyeDepth, 0.01));
                    float net = ZxCaustics(bed.xz * 1.25 + ruffle * 1.2, 1.0 / (1.0 + through * 0.5));
                    dance = max(0.0, net) * float3(0.20, 0.23, 0.18) * _LightColor0.rgb * lit
                          * smoothstep(0.08, 0.5, through) * (1.0 - smoothstep(1.4, 3.0, through)) * (1.0 - smoothstep(30.0, 75.0, away));
                }

                // Sky on the water. A sea is never a mirror: from afar its waves turn part of their faces up, to a bluer sky.
                float3 facing = reflect(-view, n);
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(0.16 + facing.y * 1.3 + 0.20 * calm));
                float fresnel = pow(1.0 - saturate(dot(n, view)), 4.0);
                float reflectance = (0.06 + fresnel * lerp(0.46, 0.34, calm)) * step(0.001, _ZxSkyHorizon.a);
                c = lerp(c, sky, reflectance);
                a = lerp(a, 0.95, reflectance * 0.8 * smoothstep(0.02, 0.4, through));

                // Cat's paws: a gust ruffles and darkens the skin of the water.
                float paw = smoothstep(0.42, 0.80, ZxGust(p) + (large - 0.5) * 0.30);
                c *= 1.0 - paw * float3(0.24, 0.17, 0.11) * saturate(_ZxWind.z * 2.0) * smoothstep(0.6, 3.0, water);

                // The sun: glints near, a soft road of light far away.
                float3 h = normalize(view + sunward);
                float alignment = dot(n, h);
                float glint = smoothstep(0.9890, 0.9990, alignment) * 0.40 * (1.0 - calm);
                float road = smoothstep(lerp(0.970, 0.930, calm), 1.0, alignment) * (0.16 + 0.26 * smoothstep(0.42, 0.74, mid) + 0.16 * calm);
                float3 sparkle = _LightColor0.rgb * lit * (glint + road * 0.55);

                // ------------------------------------------------ foam
                float2 toPlayer = p - _ZxPlayerPos.xz;
                float bank = smoothstep(0.7, 2.2, length(toPlayer));
                float sheet = depth * lerp(1.0, max(0.52, vertical), bank);
                float foam = 0.0, shade = 0.0;
                UNITY_BRANCH
                if (off < 66.0 && swell > 0.0)
                {
                    float2 wave = SeaCycle(p, off);
                    float strength = SeaStrength(p, wave.x);
                    // The strong ones break over the bar, the others only near the sand.
                    float broken = smoothstep(0.50, 0.70, strength + 0.42 * smoothstep(38.0, 9.0, off) + (large - 0.5) * 0.24)
                                 * smoothstep(60.0, 47.0, off) * smoothstep(1.0, 6.0, off) * (1.0 - smoothstep(2.8, 5.0, i.bed.x));
                    float roll = smoothstep(0.085, 0.17, wave.y + (large - 0.5) * 0.05) * (1.0 - smoothstep(0.23, 0.36, wave.y));
                    float trail = smoothstep(0.17, 0.27, wave.y) * pow(1.0 - smoothstep(0.24, 1.0, wave.y), 1.35);
                    float much = broken * max(roll * (0.80 + 0.20 * smoothstep(0.35, 0.60, large)), trail * 0.68);
                    // The foot of the roller is in its own shade.
                    shade = broken * smoothstep(0.05, 0.12, wave.y) * (1.0 - smoothstep(0.12, 0.20, wave.y));

                    // The sheet on the sand: a full edge as it climbs, a torn net as it drains.
                    float2 tide = SeaSwashCycle(p);
                    float climbing = smoothstep(0.06, 0.20, tide.y) * (1.0 - smoothstep(0.42, 0.66, tide.y));
                    float near = 1.0 - smoothstep(4.0, 15.0, off);
                    float ebb = 1.0 - smoothstep(0.35, 1.0, tide.y);
                    much = max(much, near * (0.22 + 0.44 * climbing + 0.16 * ebb) * smoothstep(0.62, 0.10, sheet + (large - 0.5) * 0.2));
                    // Against rock it boils.
                    float boil = rock * smoothstep(7.0, 0.5, off + (large - 0.5) * 4.0) * (0.62 + 0.24 * climbing);
                    foam = SeaLace(p * 1.15, saturate(max(much, boil)));
                    float edge = lerp(0.022, 0.060, climbing) * (0.55 + 0.9 * large);
                    foam = max(foam, (1.0 - smoothstep(edge * 0.55, edge, sheet)) * lerp(0.55, 0.95, climbing) * bank);
                }
                // A collar around whatever stands in the water.
                float stone = smoothstep(0.25, 0.9, column - bottom) * (1.0 - smoothstep(0.10, 0.62, depth * max(0.35, vertical) + (large - 0.5) * 0.3)) * bank;
                UNITY_BRANCH
                if (stone > 0.01) foam = max(foam, SeaLace(p * 0.92 + 3.0, stone * (0.66 + 0.16 * sin(t * 0.84 + p.x * 0.4))));
                // White horses when it blows.
                float gale = smoothstep(0.42, 0.95, _ZxWind.z);
                UNITY_BRANCH
                if (gale > 0.0 && off > 40.0)
                {
                    // Short crests across the wind, each with a torn tail.
                    float2 blow = normalize(_ZxWind.xy + float2(0.001, 0.0));
                    float2 q = float2(dot(p, blow) - t * 1.6, dot(p, float2(-blow.y, blow.x)));
                    float2 bent = q + 5.0 * (float2(ZxNoise(p * 0.06), ZxNoise(p.yx * 0.06 + 9.0)) - 0.5);
                    float ridge = ZxNoise(bent * float2(0.30, 0.085) + 40.0) * 0.72 + ZxNoise(bent * float2(0.9, 0.30) + 7.0) * 0.28;
                    float horse = smoothstep(0.70, 0.84, ridge + 0.05 * gale) * smoothstep(0.35, 0.6, ZxNoise(p * 0.023 + 13.0));
                    foam = max(foam, SeaLace(p * float2(0.8, 0.8), horse * gale * 0.85 * smoothstep(40.0, 62.0, off)) * (1.0 - 0.75 * smoothstep(120.0, 420.0, away)));
                }
                foam = saturate(foam + rings * 0.8);

                float froth = 1.0;
                UNITY_BRANCH
                if (foam > 0.02) froth = SeaFroth(p, away);
                float3 foamLight = lerp(fill, _LightColor0.rgb, max(lit, 0.32));
                // Under a storm the light of the ground is mauve: foam keeps the grey of the clouds.
                foamLight = lerp(foamLight, dot(foamLight, float3(0.30, 0.59, 0.11)) * float3(1.06, 1.14, 1.17), gale * 0.8);
                float3 white = _Foam.rgb * foamLight * (1.0 + clamp(slant * 0.8, -0.16, 0.08)) * lerp(1.0, float3(0.74, 0.86, 0.92), shade)
                             * lerp(float3(0.70, 0.84, 0.90), 1.04, froth);
                c = lerp(c, white, foam);
                a = lerp(a, _Foam.a, foam);
                c = ZxApplyAtmosphere(c + sparkle * (1.0 - foam), i.world);
                float keep = (1.0 - ZxFogAmount(i.world)) * (1.0 - foam);
                return fixed4((c * a + dance * (1.0 - a) * keep) * saturate(i.bed.z), a * saturate(i.bed.z));
            }
            ENDCG
        }
    }
}
