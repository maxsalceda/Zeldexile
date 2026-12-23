// Ciscos suspensos na água: uma caixa de pontos que se repete em volta da câmera (ver WaterMotes).
Shader "Zeldexile/WaterMotes"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Lake.cginc"

            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varying { float4 pos : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; };

            Varying vert(Vertex v)
            {
                Varying o;
                const float box = 15.0;
                float t = _Time.y;
                float3 lens = _WorldSpaceCameraPos;
                float3 drift = float3(0.12 * t + 0.4 * sin(t * 0.21 + v.seed.x * 6.28), -0.05 * t * (0.4 + v.seed.y), 0.07 * t + 0.4 * cos(t * 0.17 + v.seed.z * 6.28));
                float3 p = (frac(v.vertex.xyz + (drift - lens) / box) - 0.5) * box;
                float d = length(p);
                float3 world = lens + p;
                float show = smoothstep(0.35, 1.3, d) * (1.0 - smoothstep(box * 0.32, box * 0.5, d)) * smoothstep(0.02, 0.4, _ZxWater.x - world.y);
                float3 eye = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                float size = lerp(0.006, 0.017, v.seed.w * v.seed.w) * (v.seed.x > 0.965 ? 2.2 : 1.0);
                float wide = max(size, -eye.z * 0.0012);
                show *= size / wide;
                eye.xy += v.uv * wide * (show > 0.003 ? 1.0 : 0.0);
                o.pos = mul(UNITY_MATRIX_P, float4(eye, 1));
                o.uv = v.uv;
                float light = lerp(0.10, 0.62, _ZxWater.z) * exp(-max(0.0, _ZxWater.x - world.y) * 0.030);
                float twinkle = 0.65 + 0.35 * sin(t * (0.6 + v.seed.y) + v.seed.z * 40.0);
                o.tint = half4(lerp(float3(0.62, 0.86, 0.80), float3(0.90, 0.92, 0.72), v.seed.y) * light * twinkle, 0.32) * show;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                return i.tint * exp2(-4.2 * dot(i.uv, i.uv)) * saturate(2.0 - 2.0 * dot(i.uv, i.uv));
            }
            ENDCG
        }
    }
}
