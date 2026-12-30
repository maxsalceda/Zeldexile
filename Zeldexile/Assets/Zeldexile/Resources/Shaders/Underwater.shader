// O que a câmera vê debaixo d'água, desenhado sobre a cena opaca (ver UnderwaterView.cs): a cor some com a distância
// e com a profundidade, a luz do sol dança no fundo e desce em feixes, e a superfície vista por baixo mostra o céu
// numa janela redonda, com o resto espelhando o lago.
Shader "Zeldexile/Underwater"
{
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Atmosphere.cginc"
        #include "Lake.cginc"
        // Not _MainTex: the post-processing stack leaves the frame before in a global of that name.
        sampler2D _ZxBeamsRaw;
        float4 _ZxBeamsRaw_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        sampler2D _ZxBeams;
        float4 _ZxLensAt, _ZxLensX, _ZxLensY, _ZxLensZ; // the camera: place, half width, half height, forward

        // Lights on the bed (UnderwaterView.Kindle): xyz place, w 1 / reach squared; rgb tint, w reach.
        float4 _ZxLampAt[10], _ZxLampTint[10];
        int _ZxLampCount;

        // What the lamps throw on a surface at p that faces n.
        float3 LampsOn(float3 p, float3 n)
        {
            float3 sum = 0;
            [loop] for (int i = 0; i < _ZxLampCount; i++)
            {
                float3 to = _ZxLampAt[i].xyz - p;
                float d2 = dot(to, to), near = d2 * _ZxLampAt[i].w;
                if (near >= 1.0) continue;
                float window = 1.0 - near;
                float facing = saturate(dot(n, to) * rsqrt(max(d2, 0.01)) * 0.75 + 0.25);
                sum += _ZxLampTint[i].rgb * (facing * window * window / (0.30 + d2 * 0.17));
            }
            return sum;
        }

        // Their glow in the water between the eye and dist: the inverse square of the distance to each, summed along the ray.
        float3 LampsThrough(float3 eye, float3 v, float dist)
        {
            float3 sum = 0;
            [loop] for (int i = 0; i < _ZxLampCount; i++)
            {
                float3 q = eye - _ZxLampAt[i].xyz;
                float b = dot(v, q);
                float s = rsqrt(max(dot(q, q) - b * b, 0.0) + 0.55);
                float air = s * (atan((dist + b) * s) - atan(b * s));
                sum += _ZxLampTint[i].rgb * (air * _ZxLampTint[i].w * exp(-max(0.0, -b) * 0.030));
            }
            return sum;
        }

        float3 Ray(float2 uv)
        {
            return _ZxLensZ.xyz + (uv.x * 2.0 - 1.0) * _ZxLensX.xyz + (uv.y * 2.0 - 1.0) * _ZxLensY.xyz;
        }

        float Scene(float2 uv)
        {
            return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
        }

        // Light through the ripples, seen from the side: broad soft columns that drift with the waves.
        half4 beams(v2f_img i) : SV_Target
        {
            float3 ray = Ray(i.uv);
            float reach = length(ray);
            float3 v = ray / reach;
            float far = min(Scene(i.uv) * reach, 46.0);
            float below = _ZxWater.x - _ZxLensAt.y;
            if (v.y > 0.001) far = min(far, below / v.y);
            float3 sun = ZxWaterSun();
            float grain = frac(52.9829189 * frac(dot(floor(i.pos.xy), float2(0.06711056, 0.00583715))));
            const int steps = 18;
            float sum = 0, stride = far / steps;
            [loop] for (int k = 0; k < steps; k++)
            {
                float s = (k + grain) * stride;
                float3 p = _ZxLensAt.xyz + v * s;
                float deep = max(0.0, _ZxWater.x - p.y);
                float2 q = p.xz + sun.xz / sun.y * deep;
                float a = ZxNoise(q * 0.41 + _Time.y * float2(0.10, 0.07));
                float b = ZxNoise(q * 0.93 - _Time.y * float2(0.12, 0.16) + 7.0);
                float c = ZxNoise(q * 0.075 + 3.0);
                float shaft = smoothstep(0.50, 0.80, a * 0.62 + b * 0.38 + (c - 0.5) * 0.30);
                sum += shaft * exp(-deep * 0.055 - s * 0.045) * smoothstep(0.4, 3.0, s);
            }
            float toward = pow(saturate(dot(v, sun) * 0.5 + 0.5), 2.5);
            return saturate(sum * stride * 0.17 * (0.22 + 0.78 * toward)).xxxx;
        }

        half4 soften(v2f_img i) : SV_Target
        {
            half sum = 0;
            [unroll] for (int y = 0; y < 4; y++)
            [unroll] for (int x = 0; x < 4; x++)
                sum += tex2D(_ZxBeamsRaw, i.uv + _ZxBeamsRaw_TexelSize.xy * (float2(x, y) - 1.5)).r;
            return (sum / 16.0).xxxx;
        }

        // Every pixel, split in what the water takes from the scene (multiplied) and what it gives (added): the scene
        // itself is never read, so nothing lags a frame behind.
        void Column(float2 uv, out float3 keeps, out float3 gives)
        {
            float3 ray = Ray(uv);
            float reach = length(ray);
            float3 v = ray / reach;
            float dist = Scene(uv) * reach;
            float3 eye = _ZxLensAt.xyz;
            float3 at = eye + v * dist;
            float3 face = cross(ddy(at), ddx(at));
            face *= rsqrt(max(dot(face, face), 1e-12));
            float below = _ZxWater.x - eye.y;
            float3 sun = ZxWaterSun();
            float day = _ZxWater.z;
            float3 surface = 0;
            keeps = 1;

            UNITY_BRANCH
            if (v.y > 0.001 && at.y > _ZxWater.x + 0.12)
            {
                // The surface from below.
                dist = below / v.y;
                at = eye + v * dist;
                float2 slope = ZxWaterSlope(at.xz) * (1.0 / (1.0 + dist * 0.030));
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                float cosine = saturate(dot(v, n));
                float k = 1.0 - 1.77 * (1.0 - cosine * cosine);
                float open = smoothstep(0.0, 0.16, k);
                float3 r = normalize(1.33 * (v - n * cosine) + n * (sqrt(max(k, 0.0004)) ));
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(r.y * 1.35));
                // Clouds drift by and the woods of the shore close the window all around.
                float cloud = ZxClouds(r.xz / (r.y + 0.35) * 1.7 - _ZxAirTravel.xy * 0.002 + 5.0);
                sky = lerp(sky, lerp(_ZxSkyHorizon.rgb, 1.0, 0.55) * (0.35 + 0.65 * _ZxSunDir.w), smoothstep(0.50, 0.72, cloud) * 0.55 * smoothstep(0.05, 0.3, r.y));
                float2 round = r.xz / max(length(r.xz), 0.001);
                float woods = (0.10 + 0.09 * ZxNoise(round * 9.0 + 3.0) + 0.05 * ZxNoise(round * 31.0)) * (1.0 - _ZxOpenSea) - 0.1 * _ZxOpenSea;
                sky = lerp(float3(0.13, 0.25, 0.17) * lerp(0.12, 1.0, _ZxSunDir.w), sky, smoothstep(woods - 0.02, woods + 0.03, r.y));
                float glow = saturate(dot(r, _ZxSunDir.xyz));
                sky += _ZxSunColor.rgb * day * (1.6 * smoothstep(0.9965, 0.9995, glow) + 0.42 * pow(glow, 42.0) + 0.16 * pow(glow, 7.0));
                // Past the window's edge the surface mirrors the lake, brighter where a wave catches light from under it.
                float3 mirror = ZxWaterScatter(below + 1.0, float3(v.x, -0.2, v.z)) * (0.80 + 1.1 * saturate(0.35 + dot(slope, normalize(sun.xz + v.xz + 0.001)) * 2.4));
                float lace = 1.0 - smoothstep(0.02, 0.11, abs(k - 0.02));
                surface = lerp(mirror, sky, open) + day * lace * 0.05;
                keeps = 0;
            }
            else
            {
                float deep = max(0.0, _ZxWater.x - at.y);
                float2 q = at.xz + sun.xz / sun.y * deep;
                float net = ZxCaustics(q * (1.0 + 0.45 * _ZxOpenSea), 1.0 / (1.0 + deep * 0.05)) * (1.0 - 0.42 * _ZxOpenSea);
                float falls = saturate(abs(face.y) * 1.25 - 0.1) * smoothstep(0.0, 0.5, deep) * exp(-deep * 0.075) * exp(-dist * 0.045);
                keeps += net * falls * day * float3(1.05, 1.30, 1.18);
                // Colours leave with depth: red first, blue last.
                keeps *= exp(-deep * float3(0.026, 0.012, 0.008)) * lerp(3.0, 1.0, day);
                if (dot(face, v) > 0.0) face = -face;
                keeps += LampsOn(at, face) * lerp(3.6, 1.25, day);
            }

            float3 clear = ZxWaterClear(dist);
            float mid = max(0.0, _ZxWater.x - (eye.y + v.y * min(dist, 30.0) * 0.55));
            keeps *= clear;
            gives = surface * clear + ZxWaterScatter(mid, v) * (1.0 - clear);
            gives += LampsThrough(eye, v, dist) * lerp(0.0095, 0.0062, day);
            gives += tex2D(_ZxBeams, uv).r * day * lerp(float3(0.55, 0.92, 0.86), _ZxSunColor.rgb, 0.35);
        }

        // One triangle over the whole screen, on the target the camera is already using.
        v2f_img sheet(uint id : SV_VertexID)
        {
            v2f_img o;
            UNITY_INITIALIZE_OUTPUT(v2f_img, o);
            o.uv = float2(id == 1 ? 2.0 : 0.0, id == 2 ? 2.0 : 0.0);
            o.pos = float4(o.uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
            o.pos.y *= _ProjectionParams.x;
            return o;
        }

        half4 sift(v2f_img i) : SV_Target
        {
            float3 keeps, gives;
            Column(i.uv, keeps, gives);
            return half4(keeps, 1);
        }

        half4 shine(v2f_img i) : SV_Target
        {
            float3 keeps, gives;
            Column(i.uv, keeps, gives);
            return half4(gives, 0);
        }

        float4 lid(float4 vertex : POSITION) : SV_POSITION { return mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, vertex)); }
        half4 none() : SV_Target { return 0; }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment beams
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment soften
            ENDCG
        }
        Pass
        {
            Blend DstColor Zero
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex sheet
            #pragma fragment sift
            ENDCG
        }
        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex sheet
            #pragma fragment shine
            ENDCG
        }
        // Closes the depth at the surface, so smoke, spray and insects above it are not drawn over the water.
        Pass
        {
            ZTest LEqual ZWrite On ColorMask 0
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex lid
            #pragma fragment none
            ENDCG
        }
    }
}
