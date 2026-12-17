// Procedural sky driven by AtmosphereController: gradient, sun disk and glow, moon, stars,
// and painterly cloud shapes thresholded from noise (no textures).
Shader "Zeldexile/Sky"
{
    Properties
    {
        _CloudHeight ("Cloud Plane Scale", Float) = 0.6
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            float _CloudHeight;
            float _ZxFlash;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                float3 col = y > 0
                    ? lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, pow(saturate(y), 0.40))
                    : lerp(_ZxSkyHorizon.rgb, _ZxSkyGround.rgb, saturate(-y * 4.0));

                float day = _ZxSunDir.w;
                float sd = dot(d, _ZxSunDir.xyz);
                col += _ZxSunColor.rgb * (smoothstep(0.9988, 0.9992, sd) * 2.0 + pow(saturate(sd), 48.0) * 0.4) * day;

                float night = 1.0 - day;
                float md = dot(d, -_ZxSunDir.xyz);
                col += float3(0.92, 0.95, 1.0) * smoothstep(0.9991, 0.9994, md) * night;
                col += float3(0.4, 0.5, 0.8) * pow(saturate(md), 32.0) * 0.15 * night;

                float clear = 1.0 - _ZxCloudParams.x;
                float2 starUv = d.xz / (abs(d.y) + 0.25) * 70.0;
                float seed = ZxHash(floor(starUv));
                float star = step(0.985, seed) * saturate(y * 5.0) * night * clear;
                star *= (1.0 - smoothstep(0.02, 0.16, length(frac(starUv) - 0.5)))
                      * (0.8 + 0.2 * sin(seed * 4551.0 + _Time.y * 2.0));
                col += star * 0.9;

                // Towering cumulus banks along the horizon: a lumpy top contour around the sky circle, puffs
                // breaking its edge, lit tops and bluish undersides. They rise behind the far mountains.
                if (y > -0.02 && y < 0.4)
                {
                    float2 ring = normalize(d.xz + 1e-5);
                    float2 drift = -_ZxWind.xy * _Time.y * 0.0015;
                    float bank = ZxNoise(ring * 2.3 + drift) * 0.6 + ZxNoise(ring * 5.1 + 11.0 + drift) * 0.4;
                    float tall = smoothstep(0.22, 0.72, bank) * (0.21 + 0.18 * ZxNoise(ring * 1.3 + 4.0));
                    tall *= saturate(0.45 + _ZxCloudParams.x * 1.5);
                    float puff = ZxNoise(ring * 14.0 + float2(0, y * 26.0) + drift * 3.0) * 0.6
                               + ZxNoise(ring * 31.0 + float2(y * 55.0, 0) + drift * 5.0) * 0.4;
                    float edge = tall + (puff - 0.5) * 0.084 - y;
                    float bankMask = smoothstep(0.0, 0.012, edge) * step(0.015, tall);
                    float inside = saturate((tall - y) / max(tall, 1e-3));
                    float3 top = lerp(float3(1, 1, 1), _ZxSunColor.rgb, 0.25) * lerp(0.14, 1.0, day);
                    float3 under = lerp(_ZxSkyZenith.rgb, _ZxFogColor.rgb, 0.55) * 0.95;
                    float sunSide = saturate(dot(normalize(float3(ring.x, 0, ring.y)), _ZxSunDir.xyz) * 0.5 + 0.5);
                    float3 bankCol = lerp(top, under, smoothstep(0.25, 0.95, inside) * (1.0 - sunSide * 0.35));
                    bankCol = lerp(bankCol, _ZxSkyHorizon.rgb, saturate(1.0 - y * 12.0) * 0.6);
                    col = lerp(col, bankCol, bankMask);
                }

                if (y > 0.0)
                {
                    float2 uv = d.xz / max(y, 0.06) * _CloudHeight - _ZxWind.xy * _Time.y * _ZxCloudParams.z;
                    float detail = ZxNoise(uv * 9.5 + _Time.y * 0.016);
                    float n = ZxClouds(uv) + (detail - 0.5) * 0.072;
                    float coverage = _ZxCloudParams.x;
                    float cloud = smoothstep(1.0 - coverage, 1.0 - coverage + 0.042, n);
                    // Thicker toward the sun = this side is in the cloud's own shadow.
                    float toward = ZxClouds(uv + normalize(_ZxSunDir.xz + 1e-4) * 0.08);
                    float self = saturate((toward - n) * 6.0 + 0.35);
                    float core = smoothstep(1.0 - coverage + 0.12, 1.0 - coverage + 0.3, n);
                    float3 lit = lerp(float3(1, 1, 1), _ZxSunColor.rgb, 0.25 * day) * lerp(0.13, 1.0, day);
                    float3 shade = lerp(_ZxSkyZenith.rgb, _ZxFogColor.rgb, 0.5) * 0.92;
                    float3 cloudCol = lerp(lit, shade, saturate(core * 0.6 + self * 0.55) * saturate(coverage * 1.5));
                    float lining = (1.0 - smoothstep(0.0, 0.08, n + coverage - 1.0)) * saturate(0.8 - self);
                    cloudCol += _ZxSunColor.rgb * lining * day * 0.27;
                    col = lerp(col, cloudCol, cloud * smoothstep(0.095, 0.26, y));
                }

                col += _ZxFlash * float3(0.8, 0.85, 1.0);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
