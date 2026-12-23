// The panes of the windows: old hand-laid glass that lets the eye through and carries a little of the sky.
// From far away, where the furniture behind it sleeps, it closes into the dark of a room or the glow of its lamps.
Shader "Zeldexile/Glass"
{
    Properties
    {
        _Lit ("Lamps behind the panes", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            half _Lit;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float own : TEXCOORD3;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                o.own = v.color.b;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 away = _WorldSpaceCameraPos - i.world;
                float range = length(away);
                float3 view = away / range;
                float3 n = normalize(i.normal);
                float outside = dot(n, view) > 0.0;
                n = outside > 0.5 ? n : -n;
                // Slow waves in the thickness of the glass, seen only up close.
                float close = 1.0 - smoothstep(5.0, 14.0, range);
                float2 flow = i.uv * float2(2.1, 3.4) + i.own * 17.0;
                float2 wave = float2(ZxNoise(flow), ZxNoise(flow + 9.3)) - 0.5;
                float3 side = normalize(cross(n, float3(0, 1, 0)));
                n = normalize(n + (side * wave.x + float3(0, 1, 0) * wave.y) * 0.10 * close);

                float ndv = saturate(dot(n, view));
                float mirror = 0.055 + 0.80 * pow(1.0 - ndv, 4.0);
                float3 r = reflect(-view, n);
                float day = _ZxSunDir.w;
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(r.y * 1.3)) * lerp(0.30, 0.95, day);
                // Below the horizon the glass carries the land, darker than the air.
                sky = lerp(sky * float3(0.42, 0.46, 0.36), sky, smoothstep(-0.10, 0.06, r.y));
                sky *= lerp(0.25, 1.0, outside);
                float glint = pow(saturate(dot(r, normalize(_ZxSunDir.xyz))), 420.0) * day * outside * ZxCloudShadow(i.world);

                // Dust gathers in the corners of every pane.
                float2 edge = min(i.uv, 1.0 - i.uv);
                float corner = 1.0 - smoothstep(0.0, 0.22, min(edge.x, edge.y) + 0.30 * max(edge.x, edge.y));
                float dust = (0.030 + 0.13 * corner * corner + 0.05 * smoothstep(0.55, 0.8, ZxNoise(i.uv * 3.0 + i.own * 31.0))) * (0.6 + 0.8 * i.own);
                float3 grime = float3(0.62, 0.60, 0.53) * lerp(0.10, 0.62, day);

                float3 colour = sky * mirror * 1.15 + grime * dust + float3(1.0, 0.93, 0.78) * glint * 1.6;
                float alpha = saturate(mirror * 0.9 + dust);

                float far = smoothstep(17.0, 30.0, range) * outside;
                if (far > 0.0)
                {
                    float night = 1.0 - smoothstep(-0.10, 0.22, _ZxSunDir.y);
                    float flick = 0.94 + 0.06 * sin(_Time.y * 2.3 + i.world.x * 1.7 + i.world.z);
                    float3 warm = float3(1.02, 0.58, 0.22) * (0.62 + 0.30 * ZxNoise(i.world.xy * 1.7 + i.world.z)) * flick;
                    float3 room = lerp(float3(0.070, 0.080, 0.092), warm, night * _Lit);
                    colour += room * (far * 0.94 * (1.0 - alpha));
                    alpha = lerp(alpha, 1.0, far * 0.94);
                }
                colour = lerp(colour, ZxApplyAtmosphere(colour / max(alpha, 1e-3), i.world) * alpha, 1.0 - zxRoom);
                return half4(colour, alpha);
            }
            ENDCG
        }
    }
}
