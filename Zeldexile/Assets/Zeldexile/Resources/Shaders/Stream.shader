// Running water for streams, rivers and waterfalls: the lake's faceted look, plus foam streaks that flow
// along the channel (uv.y = meters downstream), white water where the bed is steep (vertex color r) and a
// foam band where the water meets the banks.
Shader "Zeldexile/Stream"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.42,0.84,0.86,0.5)
        _Deep ("Deep", Color) = (0.14,0.50,0.70,0.85)
        _Foam ("Foam", Color) = (0.97,0.99,1,0.95)
        _DepthRange ("Depth Range (m)", Float) = 1.2
        _FoamWidth ("Bank Foam Width (m)", Float) = 0.06
        _WaterTex ("Strands, foam lace, patches", 2D) = "gray" {}
        _FlowSpeed ("Flow Speed (m/s)", Float) = 1.4
        _WaveHeight ("Wave Height (m)", Float) = 0.04
        _ShadowTint ("Shadow Tint", Color) = (0.70,0.76,0.92,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Atmosphere.cginc"
            #include "SurfaceRipples.cginc"

            fixed4 _Shallow, _Deep, _Foam, _ShadowTint;
            float _DepthRange, _FoamWidth, _FlowSpeed, _WaveHeight;
            float4 _Piers[8]; // xz position and downstream direction
            float _PierCount;
            sampler2D _WaterTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 uv : TEXCOORD0; // across, metres downstream, given way to other water (0..1)
                float4 flow : TEXCOORD1;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float3 uv : TEXCOORD3;
                float4 flow : TEXCOORD4;
                float4 features : TEXCOORD5;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float t = _Time.y;
                float phase = v.flow.x - t * _FlowSpeed;
                float crossChannel = (v.uv.x - 0.5) * v.flow.y;
                float crest = sin(phase * 2.7 + crossChannel * 1.6) + 0.45 * sin(phase * 4.3 - crossChannel * 2.3);
                world.y += crest * _WaveHeight * (0.68 + v.color.g * 1.6 + v.color.b);
                world.xz += v.flow.zw * v.color.r * (0.14 + 0.043 * sin(crossChannel * 7.0 + phase * 3.2));
                o.world = world;
                o.pos = UnityWorldToClipPos(world);
                o.screen = ComputeScreenPos(o.pos);
                o.eyeDepth = -UnityWorldToViewPos(world).z;
                o.uv = v.uv;
                o.flow = v.flow;
                o.features = v.color;
                return o;
            }

            // Water divides at each pile, fans out and breaks into short ripples in its lee.
            float PierWake(float2 world, float flecks)
            {
                float wake = 0;
                [loop] for (int j = 0; j < (int)_PierCount; j++)
                {
                    float2 d = world - _Piers[j].xy;
                    float2 axis = _Piers[j].zw;
                    float along = dot(d, axis);
                    float across = abs(dot(d, float2(axis.y, -axis.x)));
                    float radius = length(d);
                    float collar = 1.0 - smoothstep(0.035, 0.096, abs(radius - 0.19 - flecks * 0.055));
                    float v = 0.13 + 0.29 * along + 0.06 * sin(11.0 * along - _Time.y * 5.7);
                    float edge = abs(across - v - (flecks - 0.5) * 0.21);
                    float trail = (1.0 - smoothstep(0.015, 0.09, edge)) * smoothstep(-0.09, 0.11, along);
                    trail *= (1.0 - smoothstep(0.12, 2.1, along)) * (0.35 + flecks);
                    wake = max(wake, max(collar, trail));
                }
                return saturate(wake);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                if (n.y < 0) n = -n;
                float rings = ZxRipples(i.world, n);
                float fall = i.features.r;
                float boil = i.features.g;
                float lip = i.features.b;
                float t = _Time.y;
                float2 current = normalize(i.flow.zw + 1e-5);
                float2 side = float2(current.y, -current.x);
                float across = (i.uv.x - 0.5) * i.flow.y;
                float run = i.flow.x - t * _FlowSpeed;
                float bank = smoothstep(0.2, 0.47, abs(i.uv.x - 0.5));
                float meander = ZxNoise(float2(across * 1.5, run * 0.79)) - 0.5;
                float2 water = float2(across + meander * 0.24, run);
                float jet = ZxNoise(water * float2(5.2, 0.95));
                float strand = ZxNoise(water * float2(11.5, 1.5) + 2.4);
                float bubbles = ZxNoise(water * float2(6.8, 4.2) - 9.1);
                float filaments = 0.65 * jet + 0.35 * strand;
                float detail = 1.0 - smoothstep(25.0, 95.0, i.eyeDepth);
                float2 tilt = current * (bubbles - 0.5) * 0.14 + side * (filaments - 0.5) * (0.16 + fall * 0.36);
                n = normalize(n + float3(tilt.x, 0, tilt.y) * detail);
                float3 light = normalize(_WorldSpaceLightPos0.xyz);
                float lit = smoothstep(-0.23, 0.2, dot(n, light)) * ZxCloudShadow(i.world);
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float depth = max(0, scene - i.eyeDepth);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float grazing = 1.0 - saturate(dot(view, n));
                float optical = saturate(depth * max(0.36, 1.0 - grazing) / _DepthRange);
                float4 c = lerp(_Shallow, _Deep, saturate(optical + 0.16 + 0.13 * meander));
                float3 ambient = ZxAmbientFor(n);
                float3 diffuse = lerp(_ShadowTint.rgb * ambient, _LightColor0.rgb, lit);
                float3 foamLight = lerp(ambient, _LightColor0.rgb, 0.32 + lit * 0.68);
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(reflect(-view, n).y));
                c.rgb *= diffuse;
                c.rgb = lerp(c.rgb, sky, (0.055 + 0.38 * grazing * grazing) * (1.0 - fall));
                // Translucent blue-green columns remain between ribbons of white water.
                float3 curtain = lerp(float3(0.09, 0.53, 0.63), float3(0.52, 0.90, 0.87),
                    smoothstep(0.17, 0.78, filaments + 0.14 * meander));
                c.rgb = lerp(c.rgb, curtain * foamLight, fall * 0.87);
                c.a = max(c.a, 0.92 * fall);

                // Long tapering threads in the race, scalloped froth in the plunge pool.
                float threads = smoothstep(0.72, 0.81, filaments + meander * 0.12);
                float foam = threads * (0.34 + bank * 0.22) * detail;
                foam = max(foam, fall * smoothstep(0.53, 0.70, filaments + bubbles * 0.09));
                float churn = saturate(boil + lip * 0.5);
                // Packed white where the water lands; carried away it opens into lace and then loose threads.
                float2 carried = float2(across + meander * 0.5, run * 1.1);
                float lace = tex2D(_WaterTex, carried * 0.34).b * 0.68
                    + tex2D(_WaterTex, carried * float2(0.71, 0.55) + float2(0.37, t * 0.03)).b * 0.32;
                float cover = churn * churn * (0.86 + meander * 0.9);
                float froth = smoothstep(1.0 - cover - 0.05, 1.0 - cover + 0.07, lace * 0.9 + 0.05) * smoothstep(0.0, 0.05, churn);
                // Aerated water under the foam is paler.
                c.rgb = lerp(c.rgb, float3(0.50, 0.88, 0.88) * foamLight, churn * 0.42);
                foam = max(foam, froth * lerp(0.72, 0.96, churn));
                // The froth heaps up: cells stand out against a cool shade.
                float heap = smoothstep(0.38, 0.92, lace + meander * 0.4);
                foamLight *= lerp(1.0, lerp(float3(0.70, 0.84, 0.91), float3(1.04, 1.04, 1.04), heap), saturate(churn * 1.6));
                float edgeWidth = _FoamWidth * (0.52 + 1.7 * jet + churn);
                float border = 1.0 - smoothstep(edgeWidth * 0.35, edgeWidth, depth);
                foam = max(foam, border * (0.36 + bubbles * 0.64));
                if (i.features.a > 0.01) foam = max(foam, PierWake(i.world.xz, bubbles));
                float glint = smoothstep(0.989, 0.997, dot(n, normalize(view + light)));
                c.rgb += _LightColor0.rgb * lit * glint * (0.13 + strand * 0.27) * detail;
                foam = max(foam, rings * 0.91);
                c = lerp(c, float4(_Foam.rgb * foamLight, _Foam.a), saturate(foam));
                c.rgb = ZxApplyAtmosphere(c.rgb, i.world);
                c.a *= 1.0 - saturate(i.uv.z);
                return c;
            }
            ENDCG
        }
    }
}
