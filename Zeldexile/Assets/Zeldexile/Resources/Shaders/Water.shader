// Wind-rippled lake with depth tint, a planar reflection near the shore and wake foam.
Shader "Zeldexile/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.38,0.80,0.86,0.55)
        _Deep ("Deep", Color) = (0.10,0.34,0.60,0.88)
        _Foam ("Foam", Color) = (0.96,0.98,1,0.95)
        _DepthRange ("Depth Range (m)", Float) = 3
        // The colour of the open deep, reached at Abyss Range metres (0 = the water stops at Deep).
        _Abyss ("Abyss", Color) = (0.02,0.12,0.30,0.98)
        _AbyssRange ("Abyss Range (m)", Float) = 0
        _FoamWidth ("Foam Width (m)", Float) = 0.45
        _WaveHeight ("Wave Height (m)", Float) = 0.14
        _WaveScale ("Wave Scale", Float) = 0.32
        _WaveSpeed ("Wave Speed", Float) = 1.1
        _ShadowTint ("Shadow Tint", Color) = (0.70,0.76,0.92,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Atmosphere.cginc"
            #include "SurfaceRipples.cginc"

            sampler2D _ZxLakeMirror;
            float _ZxLakeMirrorWeight;
            float4x4 _ZxLakeMirrorVP;
            fixed4 _Shallow, _Deep, _Abyss, _Foam, _ShadowTint;
            float _AbyssRange, _DepthRange, _FoamWidth, _WaveHeight, _WaveScale, _WaveSpeed;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float3 bed : TEXCOORD3;
            };

            float Wave (float2 xz)
            {
                float t = _Time.y * _WaveSpeed;
                return (sin(xz.x * _WaveScale + t) * cos(xz.y * _WaveScale * 0.8 + t * 1.3)
                      + 0.5 * sin((xz.x + xz.y) * _WaveScale * 1.7 - t * 0.9)) * _WaveHeight;
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 bed : TEXCOORD0; // lake only: water over the bed (m), its steepness, how much of the lake is here
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world.y += Wave(world.xz);
                o.world = world;
                o.bed = v.bed;
                o.pos = UnityWorldToClipPos(world);
                o.screen = ComputeScreenPos(o.pos);
                o.eyeDepth = -UnityWorldToViewPos(world).z;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Flat (faceted) normal per triangle.
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                if (n.y < 0) n = -n;
                float rings = ZxRipples(i.world, n);

                float ndl = dot(n, normalize(_WorldSpaceLightPos0.xyz));
                float lit = smoothstep(0.0, 0.04, ndl);

                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float vertical = max(0.14, abs(view.y));
                float depth = max(0, scene - i.eyeDepth);
                float bottom = depth * vertical;
                float t = _Time.y;
                float2 p = i.world.xz;
                // Far away the small grain is finer than a pixel: it would only sparkle.
                float grain = 1 - smoothstep(30.0, 85.0, i.eyeDepth);
                float small = 0.5;
                UNITY_BRANCH
                if (grain > 0.0) small = lerp(0.5, ZxNoise(p * 2.65 - _ZxAirTravel.xy * 0.4), grain);
                float large = ZxNoise(p * 0.60 + _ZxAirTravel.yx * 0.21);
                float detail = 1 - smoothstep(10.0, 56.0, i.eyeDepth);
                float day = ZxCloudShadow(i.world);
                lit *= day;
                float3 fill = _ShadowTint.rgb * ZxAmbient();
                float3 light = lerp(fill, _LightColor0.rgb, lit);
                float3 facing = reflect(-view, n);
                float fresnel = pow(1.0 - saturate(dot(n, view)), 3.0);

                // Allow the shallows to follow the sand colour, with flecks of
                // dancing light before the deeper cobalt takes over.
                // The colour follows the water under this very point, not the length of the look through it: a hill of
                // the bed no longer cuts its outline in the surface. What swims near the surface still shows through.
                float through = bottom, flatBed = 0.0, beyond = 0.0;
                bool lake = _AbyssRange > 0.0;
                if (lake)
                {
                    through = min(bottom, max(0.0, i.bed.x));
                    beyond = smoothstep(0.1, 0.9, bottom - i.bed.x) * smoothstep(0.1, 0.5, i.bed.x);
                    bottom = lerp(bottom, max(0.0, i.bed.x), smoothstep(0.5, 2.2, i.bed.x));
                    flatBed = 1.0 - smoothstep(0.03, 0.14, i.bed.y);
                }
                float fade = saturate(bottom / _DepthRange);
                float4 c = lerp(_Shallow, _Deep, smoothstep(0.0, 1.0, fade));
                if (_AbyssRange > 0.0) c = lerp(c, _Abyss, smoothstep(_DepthRange * 0.8, _AbyssRange, bottom + (large - 0.5) * 2.2));
                float depthLine = 1.0 - smoothstep(0.38, 1.55, bottom);
                // Below 3.4 m the bed is not dressed when seen from above (LakeBed): the water closes before that.
                if (lake) c.a = lerp(_Shallow.a, 0.97, smoothstep(0.8, 3.4, through));
                c.a = lerp(c.a, 0.30 + 0.23 * saturate(through), lake ? 1.0 - smoothstep(0.38, 1.55, through) : depthLine);
                c.rgb *= (1.0 + (large - 0.5) * 0.078) * light;
                // The look slips past the edge of the shelf into the dark: show the sand that lies under this point instead,
                // as the bent ray would, or the shelf ends in a ruled line.
                if (lake)
                {
                    float3 sand = float3(0.72, 0.70, 0.55) * light;
                    c.rgb = lerp(c.rgb, lerp(sand, c.rgb, c.a), beyond);
                    c.a = lerp(c.a, 0.97, beyond);
                }
                float caustic = abs(small*0.66 + large*0.34 - 0.49);
                c.rgb += float3(0.085,0.157,0.138) * (1.0-smoothstep(0.006,0.056,caustic))
                       * lit * depthLine * (0.4+0.6*detail);

                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(facing.y*1.4));
                float reflectance = 0.105 + fresnel * 0.44;
                float3 mirrored = sky;
                UNITY_BRANCH
                if (_ZxLakeMirrorWeight > 0.0)
                {
                    float4 proj = mul(_ZxLakeMirrorVP, float4(i.world, 1.0));
                    float2 uv = 0.5 + 0.5 * proj.xy / max(0.0001, proj.w);
                    float border = min(min(uv.x,uv.y), min(1.0-uv.x,1.0-uv.y));
                    float mask = _ZxLakeMirrorWeight * smoothstep(0.003,0.055,border) * step(0.0001,proj.w);
                    // Only the ripple bends the image: calm water must land on its own mirror point, or the far
                    // shore reads the sky above it.
                    float3 ripple = n - float3(0,1,0);
                    float2 slope = float2(dot(ripple,UNITY_MATRIX_V[0].xyz),dot(ripple,UNITY_MATRIX_V[2].xyz));
                    float2 bend = slope * float2(0.061,0.163) * (0.55 + detail * 0.45);
                    float3 reflection = tex2Dlod(_ZxLakeMirror, float4(saturate(uv+bend),0,0)).rgb;
                    mirrored = lerp(sky, reflection * float3(0.86,0.96,0.99), mask);
                    reflectance += mask * 0.17;
                }
                c.rgb = lerp(c.rgb,mirrored,reflectance * step(0.001, _ZxSkyHorizon.a));
                c.a = lerp(c.a,0.92,reflectance * 0.74);
                // Cat's paws: where a gust touches the lake the skin of the water breaks up and darkens, with a torn edge, and
                // the patch crosses it with the wind.
                float paw = smoothstep(0.40, 0.78, ZxGust(p) + (large - 0.5) * 0.30 + (small - 0.5) * 0.10);
                c.rgb *= 1.0 - paw * float3(0.36, 0.25, 0.17) * saturate(_ZxWind.z * 2.2);
                float3 h = normalize(view + normalize(_WorldSpaceLightPos0.xyz));
                float alignment = dot(n,h);
                float glitter = smoothstep(0.9895,0.9991,alignment);
                float glimmer = smoothstep(0.973,1.0,alignment) * (0.24 + 0.76*small);
                c.rgb += _LightColor0.rgb * lit * (glitter * 0.41 + glimmer * 0.15);

                // A broken lace of foam runs parallel to the beach. A much finer
                // meniscus stays on the hands and shoulders instead of covering them.
                float2 toPlayer = i.world.xz - _ZxPlayerPos.xz;
                float bank = smoothstep(1.0,2.45,length(toPlayer));
                float edge = (0.10 + 0.84 * large + 0.49 * small) * _FoamWidth;
                float surfaceDepth = depth * lerp(1.0, max(0.52, vertical), bank);
                float dist = surfaceDepth - edge;
                float crest = 1.0 - smoothstep(0.015,0.082,abs(dist));
                // On a flat the same centimetres of depth span many metres: there the lace opens instead of whitening it all.
                float pockets = smoothstep(0.54,0.72,small + 0.18 * (large-0.5)) * (1.0 - 0.8 * flatBed);
                float bay = (1.0 - smoothstep(0.0,0.13,dist)) * (0.045 + 0.58 * pockets)
                          + crest * (0.14 + 0.60 * small) * (1.0 - 0.65 * flatBed);
                float rim = 1.0 - smoothstep(0.017,0.085,surfaceDepth);
                float foam = saturate(bay * bank + rim * (0.37 + 0.32 * small) + rings * 0.8);
                float3 foamLight = lerp(fill, _LightColor0.rgb, max(lit, 0.32));
                c = lerp(c, float4(_Foam.rgb * foamLight, _Foam.a), foam);
                c.rgb = ZxApplyAtmosphere(c.rgb, i.world);
                if (lake) c.a *= saturate(i.bed.z);
                return c;
            }
            ENDCG
        }
    }
}
