// Pólen, poeira e uma ou outra semente de penugem no ar do dia seco: uma caixa de pontos que se repete em volta da
// câmera e vai com o vento do vale (AirMotes.cs). Aparecem contra o sol, como poeira num raio de luz, e quase somem com
// ele às costas. Nada pisca: cada ponto só clareia e escurece quando muda de lugar em relação ao sol.
Shader "Zeldexile/AirMotes"
{
    Properties { _Show ("Quanto aparece", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Atmosphere.cginc"

            float _Show;

            // seed: xyz numbers of its own, w 1 for a downy seed
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varying { float4 pos : SV_POSITION; half4 tint : COLOR; float3 uv : TEXCOORD0; };

            Varying vert(Vertex v)
            {
                Varying o;
                const float box = 14.0;
                float t = _Time.y;
                float down = v.seed.w;
                float3 lens = _WorldSpaceCameraPos;
                float2 flow = _ZxAirTravel.xy * lerp(0.45, 0.95, v.seed.y);
                float3 drift = float3(flow.x, -t * lerp(0.015, 0.05, v.seed.x), flow.y)
                             + float3(sin(t * 0.31 + v.seed.x * 6.28), 0.7 * sin(t * 0.23 + v.seed.y * 6.28), cos(t * 0.27 + v.seed.z * 6.28)) * 0.35;
                float3 p = (frac(v.vertex.xyz + (drift - lens) / box) - 0.5) * box;
                float3 world = lens + p;
                // A gust lifts them and sweeps them on.
                float front = ZxGust(world.xz) - 0.4;
                world += float3(_ZxWind.x, 0.28, _ZxWind.y) * front * 1.1;
                float d = distance(world, lens);
                float show = smoothstep(0.6, 1.8, d) * (1.0 - smoothstep(box * 0.30, box * 0.48, d));
                float3 eye = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                float size = down > 0.5 ? lerp(0.020, 0.030, v.seed.x) : lerp(0.006, 0.012, v.seed.x * v.seed.x);
                float pixel = -eye.z * 2.0 / (unity_CameraProjection._m11 * _ScreenParams.y);
                float wide = max(size, pixel * 1.8);
                show *= saturate(size * size / (wide * wide) * 2.2);

                float3 look = (world - lens) / max(d, 0.01);
                float3 sun = normalize(_WorldSpaceLightPos0.xyz);
                float against = saturate(dot(look, sun) * 0.5 + 0.5);
                float glow = 0.22 + 0.78 * pow(against, 3.0);
                show *= _Show * lerp(0.25, 1.0, ZxCloudShadow(world)) * (down > 0.5 ? 0.45 + 0.55 * glow : glow);
                eye.xy += v.uv * wide * step(0.004, show);
                o.pos = mul(UNITY_MATRIX_P, float4(eye, 1));
                o.uv = float3(v.uv, down);
                float3 light = _LightColor0.rgb * lerp(float3(1.0, 0.90, 0.62), float3(1.0, 0.98, 0.92), max(down, v.seed.z * 0.5));
                o.tint = half4(light * 0.95, 0.60) * show;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float r = dot(i.uv.xy, i.uv.xy);
                // Dust is a soft dot; the seed, a pale tuft with a denser heart.
                float dot0 = exp2(-3.6 * r);
                float tuft = 0.42 * exp2(-1.4 * r) + 0.75 * exp2(-22.0 * r);
                return i.tint * lerp(dot0, tuft, i.uv.z) * saturate(2.5 - 2.5 * r);
            }
            ENDCG
        }
    }
}
