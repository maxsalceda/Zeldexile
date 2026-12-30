// The wave Anahi runs in (WaveRunner.cs): clear water that bends what is behind it, mirrors the sky, glints in the sun and breaks white.
// uv0: metres along the path, height of the sheet 0..1 (or across the lace), presence, kind (0 sheet, 1 trail, 3 disc, 4 crest, 5 spear,
// 6 wet ground, 7 wake on the lake).
Shader "Zeldexile/WaveRun"
{
    Properties
    {
        _WaterTex ("Strands, lace, patches", 2D) = "gray" {}
        _Deep ("Deep", Color) = (0.02,0.17,0.33,1)
        _Mid ("Middle", Color) = (0.05,0.42,0.60,1)
        _Clear ("Clear", Color) = (0.42,0.84,0.88,1)
        _Foam ("Foam", Color) = (0.96,0.99,1,1)
        [HideInInspector] _ZWrite ("Writes depth", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }

        // What is behind the water, the lake included: taken once a frame, and only while there is a wave on the screen.
        GrabPass { "_ZxWaveBack" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Atmosphere.cginc"

            sampler2D _WaterTex;
            fixed4 _Deep, _Mid, _Clear, _Foam;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 world : TEXCOORD0; // w eye depth
                float4 screen : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 uv : TEXCOORD3;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.world = float4(world, -UnityWorldToViewPos(world).z);
                o.pos = UnityWorldToClipPos(world);
                o.screen = ComputeScreenPos(o.pos);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                return o;
            }

            sampler2D _ZxWaveBack;

            float Swell(float2 q) { return ZxNoise(q) * 0.68 + ZxNoise(q * 2.3 + 5.0) * 0.32; }

            // The normal of a surface that swells by "height" metres over the plane of q. The slope is read from smooth noise a
            // little apart, never from the texture: its steps would glitter like sand.
            float3 Bumped(float3 world, float3 n, float2 q, float height)
            {
                const float e = 0.09;
                float2 qx = ddx(q), qy = ddy(q);
                float here = Swell(q);
                float2 g = float2(Swell(q + float2(e, 0)) - here, Swell(q + float2(0, e)) - here) * height / e;
                g *= saturate(1.4 - 1.6 * (length(qx) + length(qy)));
                float3 dx = ddx(world), dy = ddy(world);
                float3 a = cross(dy, n), b = cross(n, dx);
                float det = dot(dx, a);
                float3 slope = ((a * qx.x + b * qy.x) * g.x + (a * qx.y + b * qy.y) * g.y) * sign(det) / max(abs(det), 1e-9);
                slope *= min(1.0, 0.9 / max(length(slope), 1e-4));
                return normalize(n - slope);
            }

            float3 Mirrored(float3 r)
            {
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(r.y * 1.4));
                float cloud = ZxClouds(r.xz / (abs(r.y) + 0.35) * 1.7 - _ZxAirTravel.xy * 0.002 + 5.0);
                sky = lerp(sky, lerp(_ZxSkyHorizon.rgb, 1.0, 0.6) * (0.3 + 0.7 * _ZxSunDir.w), smoothstep(0.50, 0.62, cloud) * 0.7 * smoothstep(0.0, 0.25, r.y));
                // Below the horizon it mirrors the land and its own foot.
                return lerp(sky, _Deep.rgb * 1.6 * (0.15 + 0.85 * _ZxSunDir.w), smoothstep(0.02, -0.30, r.y));
            }

            // thick: 0 a film, 1 a body of water one cannot see through.
            float3 Water(v2f i, float3 n, float thick, float sun, out float glint)
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world.xyz);
                if (dot(n, view) < 0.0) n = -n;
                float3 light = normalize(_WorldSpaceLightPos0.xyz);
                float2 bend = mul((float3x3)UNITY_MATRIX_V, n).xy * float2(0.6, 1.0) * (0.05 + 0.10 * thick);
                float2 uv = i.screen.xy / i.screen.w;
                #if UNITY_UV_STARTS_AT_TOP
                bend.y *= _ProjectionParams.x;
                #endif
                float3 back = tex2D(_ZxWaveBack, saturate(uv + bend)).rgb;
                float3 fill = ZxAmbientFor(n);
                float lit = smoothstep(-0.25, 0.75, dot(n, light)) * sun;
                float3 lamp = lerp(fill, _LightColor0.rgb, 0.25 + 0.75 * lit);
                float3 body = lerp(_Mid.rgb, _Deep.rgb, smoothstep(0.35, 0.95, thick)) * lamp;
                // Thin water lets the sun through and glows.
                float through = pow(saturate(dot(-view, light) * 0.5 + 0.5), 2.0) * (1.0 - thick) * sun;
                body += _Clear.rgb * _LightColor0.rgb * through * 0.45;
                float3 c = lerp(back * lerp(1.0, float3(0.55, 0.88, 0.94), saturate(thick * 1.5)), body, saturate(0.08 + thick * 0.62));
                float fresnel = 0.07 + 0.80 * pow(1.0 - saturate(dot(n, view)), 3.0);
                c = lerp(c, Mirrored(reflect(-view, n)), fresnel);
                float align = dot(n, normalize(view + light));
                glint = (smoothstep(0.984, 0.990, align) + smoothstep(0.93, 1.0, align) * 0.22) * sun;
                return c + _LightColor0.rgb * glint;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float along = i.uv.x, v = i.uv.y, here = i.uv.z;
                // Interpolated, a 2 may come as 1.9999: rounded, or the kind flickers from pixel to pixel.
                float kind = round(i.uv.w);
                float3 n = normalize(i.normal);
                float sun = ZxCloudShadow(i.world.xyz);
                float t = _Time.y;
                float3 foam = _Foam.rgb * lerp(ZxAmbientFor(n) * float3(0.88, 0.94, 1.0), _LightColor0.rgb, 0.30 + 0.70 * smoothstep(-0.2, 0.25, dot(n, normalize(_WorldSpaceLightPos0.xyz))) * sun);
                float3 c;
                float a, glint;
                if (kind > 5.5)
                {
                    float2 g = i.world.xz;
                    float age = 1.0 - here;
                    float lace = tex2D(_WaterTex, float2(along * 0.21, v * 0.36 + 0.3)).b;
                    float patches = tex2D(_WaterTex, g * 0.23).a;
                    float arms = abs(v);
                    float edge = 1.0 - smoothstep(0.62, 0.98, arms + (patches - 0.5) * 0.5);
                    if (kind > 6.5)
                    {
                        // The wake: two arms of foam that open, lace that dissolves between them, and smooth water that mirrors.
                        float2 w = g * 0.9;
                        n = Bumped(i.world.xyz, n, w * 2.2 + t * 0.35, 0.10 * here);
                        c = Water(i, n, 0.25, sun, glint);
                        float need = 0.64 + age * 0.75 - 0.22 * smoothstep(0.45, 0.80, arms) * (1.0 - smoothstep(0.86, 1.0, arms));
                        float white = smoothstep(need - 0.03, need + 0.03, lace * 0.75 + patches * 0.25);
                        c = lerp(c, foam, white);
                        // Torn, never a ribbon with ruled sides.
                        float torn = 1.0 - smoothstep(0.66, 0.74, arms + (lace - 0.5) * 0.55 + (patches - 0.5) * 0.45);
                        a = max(white * 0.92 * torn, 0.55 * edge) * smoothstep(0.0, 0.45, here);
                    }
                    else
                    {
                        // Wet ground: dark film, puddles that shrink, foam only while it is fresh.
                        n = Bumped(i.world.xyz, n, g * 2.4 + t * 0.12, 0.045 * here);
                        float puddle = smoothstep(0.42 + age * 0.45, 0.47 + age * 0.45, patches * 0.7 + lace * 0.3 + edge * 0.12);
                        float3 view = normalize(_WorldSpaceCameraPos - i.world.xyz);
                        float3 water = Water(i, n, 0.12, sun, glint) * 0.80;
                        water = lerp(water, Mirrored(reflect(-view, n)), 0.28);
                        c = lerp(float3(0.015, 0.035, 0.045), water, puddle);
                        float need = 0.66 + age * 1.5;
                        float white = smoothstep(need - 0.03, need + 0.03, lace);
                        c = lerp(c, foam, white);
                        a = max(max(puddle * 0.88, 0.34), white * 0.9) * edge * smoothstep(0.0, 0.40, here);
                    }
                }
                else if (kind > 3.5)
                {
                    // The body of the wave, drawn over its back and thrown off the lip; and the spears, that run to the point.
                    bool spear = kind > 4.5;
                    float2 p = spear ? float2(along * 0.5, v * 0.5 - t * 2.2) : float2(along * 0.55, v * 1.15 + t * 1.15);
                    float mass = tex2D(_WaterTex, p * 0.8).r;
                    float fine = tex2D(_WaterTex, p * float2(1.9, 1.2) + 0.37).g;
                    float lace = tex2D(_WaterTex, p * float2(1.1, 1.3) + 0.11).b;
                    float strands = 0.6 * mass + 0.4 * fine;
                    float gone = 1.0 - here;
                    a = smoothstep(gone - 0.04, gone + 0.02, strands * 0.85 + 0.14);
                    clip(a - 0.5);
                    n = Bumped(i.world.xyz, n, spear ? float2(along * 5.0, v * 3.0 - t * 9.0) : float2(along * 3.1, v * 4.2 + t * 4.4), spear ? 0.05 : 0.17);
                    float rise = abs(v - 0.45);
                    float thick = spear ? 0.30 + 0.25 * strands : saturate(0.16 + rise * 1.9 + (strands - 0.5) * 0.35) * smoothstep(1.0, 0.72, v);
                    c = Water(i, n, thick, sun, glint);
                    float white = spear ? smoothstep(0.86, 0.92, v + (mass - 0.5) * 0.3)
                        : max(smoothstep(0.080, 0.050, rise + (lace - 0.5) * 0.20 + (mass - 0.5) * 0.10), smoothstep(0.10, 0.05, v + (lace - 0.5) * 0.12));
                    // Foam torn off the lip slides down the back and opens into lace.
                    if (!spear) white = max(white, smoothstep(0.0, 0.05, lace * 0.62 + mass * 0.30 - 0.60 - max(0.0, v - 0.48) * 0.30) * step(0.45, v));
                    c = lerp(c, foam, white * 0.94);
                    a = 1.0;
                }
                else if (kind > 0.5)
                {
                    bool disc = kind > 2.5;
                    float across = disc ? v * 2.0 : v;
                    float lace = tex2D(_WaterTex, float2(along * 0.24, across * 0.42 + 0.3)).b;
                    float patches = tex2D(_WaterTex, float2(along * 0.11, across * 0.2 + t * 0.05)).a;
                    // The disc is lace, thinner toward the middle: the water has already gone out.
                    float edge = disc ? 0.10 + 0.34 * (1.0 - v) : smoothstep(0.55, 1.0, abs(v)) * 0.35;
                    float need = 1.02 - here * 0.62 + edge;
                    float body = lace * 0.7 + patches * 0.3;
                    a = smoothstep(need - 0.05, need + 0.05, body + 0.12) * 0.86;
                    c = lerp(Water(i, n, 0.2, sun, glint), foam, smoothstep(need, need + 0.10, body));
                }
                else
                {
                    // The sheets: water climbs the face in strands drawn up and swept back, thinner and clearer toward the torn top.
                    float2 p = float2(along * 0.42 + v * 0.22, v * 0.42 - t * 0.95);
                    float mass = tex2D(_WaterTex, p * float2(0.6, 0.8)).r;
                    float fine = tex2D(_WaterTex, p * float2(1.5, 1.3) + 0.37).g;
                    float lace = tex2D(_WaterTex, p * float2(0.9, 1.1) + 0.11).b;
                    float strands = 0.6 * mass + 0.4 * fine;
                    float lip = v + (mass - 0.5) * 0.36 + (lace - 0.5) * 0.20;
                    a = 1.0 - smoothstep(0.92, 0.97, lip);
                    float gone = 1.0 - here;
                    a *= smoothstep(gone - 0.10, gone + 0.02, strands * 0.9 + 0.08);
                    n = Bumped(i.world.xyz, n, float2(along * 2.6 + v * 1.2, v * 2.4 - t * 4.8), 0.10);
                    c = Water(i, n, saturate(0.45 - v * 0.35 + (strands - 0.5) * 0.4), sun, glint);
                    float white = max(smoothstep(0.76, 0.81, lip), smoothstep(0.16, 0.09, v + (lace - 0.5) * 0.22) * 0.9);
                    c = lerp(c, foam, max(white, smoothstep(0.84, 0.88, strands) * 0.7));
                    float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                    a *= smoothstep(0.0, 0.05, scene - i.world.w);
                }

                c = ZxApplyAtmosphere(c, i.world.xyz);
                bool fades = kind < 3.5;
                return float4(c, saturate(a) * (fades ? saturate(here * 4.0) : 1.0));
            }
            ENDCG
        }
    }
}
