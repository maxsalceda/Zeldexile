// The centreline is fixed in the scene. The vertex stage expands its two
// edges in view space, so a camera orbit never flattens the discharge.
Shader "Zeldexile/StormBolt"
{
    Properties
    {
        _Age ("Fraction of discharge", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+7" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZTest LEqual
        ZWrite Off
        Blend One OneMinusSrcAlpha
        ColorMask RGB

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _Age;
            struct Vertex
            {
                float4 vertex : POSITION;
                float3 axis : NORMAL;
                float4 row : TEXCOORD0;
            };
            struct Screen
            {
                float4 pos : SV_POSITION;
                float4 data : TEXCOORD0;
            };

            Screen vert(Vertex v)
            {
                Screen o;
                float3 p = UnityObjectToViewPos(v.vertex);
                float depth = max(0.01, -p.z);
                float heat = v.row.z * smoothstep(0.40, 2.4, depth);
                if (v.row.w < 0.0)
                {
                    // Scattering in the rain just above the strike point.
                    p.xy += v.row.xy * float2(2.28, 1.54) * min(1.0, depth * 0.11);
                    o.data = float4(v.row.xy, heat, -1.0);
                }
                else
                {
                    float3 tangent = mul((float3x3)UNITY_MATRIX_MV, v.axis);
                    float2 dir = tangent.xy * depth + p.xy * tangent.z;
                    float2 side = float2(-dir.y, dir.x) * rsqrt(max(dot(dir, dir), 0.0000001));
                    // Keep distant tributaries visible but limit the angular
                    // size of a direct hit on the player.
                    float radius = clamp(v.row.y, depth * 0.0031, depth * 0.074);
                    p.xy += side * v.row.x * radius;
                    o.data = float4(v.row.x, 0.0, heat, v.row.w);
                }
                o.pos = mul(UNITY_MATRIX_P, float4(p, 1.0));
                return o;
            }

            half4 frag(Screen i) : SV_Target
            {
                float t = _Age / max(0.001, abs(i.data.w));
                float rise = lerp(0.74, 1.0, smoothstep(0.0, 0.085, _Age));
                float tail = 1.0 - smoothstep(0.085, 1.0, t);
                float hot = 1.0 - smoothstep(0.13, 0.73, t);
                float strength = rise * tail * i.data.z;
                float d = abs(i.data.x);
                float aa = clamp(fwidth(i.data.x) * 0.50, 0.016, 0.39);
                float core = 1.0 - smoothstep(0.080 - aa, 0.095 + aa, d);
                float inner = exp2(-39.0 * d * d);
                float outer = exp2(-5.9 * d * d);
                // First the narrow white channel cools to azure, then the
                // broad, much softer corona vanishes. No repeated pulses.
                float3 plasma = lerp(float3(0.38, 0.76, 1.0), float3(1.02, 1.05, 1.13), hot);
                float3 light = core * plasma * (0.66 + 0.34 * hot);
                light += float3(0.16, 0.31, 0.72) * inner * (1.0 - core * 0.61);
                light += float3(0.062, 0.102, 0.32) * outer;
                float opacity = saturate(core * 0.78 + inner * 0.25 + outer * 0.13);
                if (i.data.w < 0.0)
                {
                    float r2 = dot(i.data.xy, i.data.xy);
                    float haze = exp2(-5.7 * r2);
                    float flare = exp2(-36.0 * r2);
                    light = float3(0.20, 0.39, 0.85) * haze + float3(0.72, 0.65, 0.58) * flare;
                    opacity = 0.34 * haze + 0.54 * flare;
                    strength *= hot;
                }
                return half4(light * strength, opacity * strength);
            }
            ENDCG
        }
    }
}
