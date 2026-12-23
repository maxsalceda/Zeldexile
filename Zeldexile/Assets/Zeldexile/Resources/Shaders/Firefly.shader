// Vaga-lumes: cada quadra é um inseto parado na malha; o voo, o pisca e o tamanho são do sombreador.
Shader "Zeldexile/Firefly"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            float _Life;

            // seed: x phase, y pace, z reach (m), w hue
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varying { float4 pos : SV_POSITION; half3 tint : COLOR; float2 uv : TEXCOORD0; };

            Varying vert(Vertex v)
            {
                Varying o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float t = _Time.y * v.seed.y;
                float p = v.seed.x;
                world.x += v.seed.z * (sin(t * 0.31 + p) + 0.42 * sin(t * 0.83 + p * 2.7));
                world.z += v.seed.z * (cos(t * 0.27 + p * 1.7) + 0.42 * sin(t * 0.71 + p * 4.1));
                world.y += 0.34 * sin(t * 0.47 + p * 3.3) + 0.12 * sin(t * 1.7 + p);
                // A flash that swells, lingers and fades, then a longer dark; each one keeps its own time.
                float beat = frac(t * 0.23 + p);
                float glow = smoothstep(0.0, 0.10, beat) * (1.0 - smoothstep(0.22, 0.52, beat));
                glow = max(glow, 0.55 * smoothstep(0.52, 0.56, beat) * (1.0 - smoothstep(0.58, 0.68, beat)));
                float3 eye = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                float range = -eye.z;
                // Never thinner than a couple of pixels: far ones stay calm instead of twinkling.
                float size = max(0.34, range * 0.0105);
                glow *= _Life * (1.0 - smoothstep(58.0, 92.0, range)) * smoothstep(0.35, 1.2, range) * (1.0 - ZxFogAmount(world));
                eye.xy += v.uv * size * (glow > 0.002 ? 1 : 0);
                o.pos = mul(UNITY_MATRIX_P, float4(eye, 1));
                o.uv = v.uv;
                o.tint = lerp(half3(0.62, 1.0, 0.20), half3(1.0, 0.80, 0.24), v.seed.w) * glow;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float fade = saturate(1.0 - r2);
                float core = exp2(-95.0 * r2), halo = exp2(-9.0 * r2) * 0.46 * fade;
                return half4(i.tint * (core * 1.5 + halo) + core * 0.7 * dot(i.tint, 0.5), 0);
            }
            ENDCG
        }
    }
}
