// Smoke and steam. A puff is not a disc: it is a bit of a cloud, torn by noise that goes on turning while it rises, lit by
// the sun on one side, and it frays into nothing instead of fading as a whole. Needs the age and the roll of each particle
// (FireLook.Smoke sets the vertex streams).
Shader "Zeldexile/Smoke"
{
    Properties
    {
        // 1: out in the open, lit by the hour of now rather than by the one it was born in. 0: lit by the fire under it.
        _Sky ("Follows The Sun", Range(0,1)) = 0
        // Metres: gone at x from the lens, whole at y; z is how softly it meets a surface. A breath from a pipe needs centimetres.
        // w: 1 for a breath seen from as near as a face: a haze without borders.
        _Close ("Near, Whole, Meeting", Vector) = (0.38, 2.0, 0.30, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex SmokeVert
            #pragma fragment SmokeFrag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Matter.cginc"
            #include "Fire.cginc"

            float _Sky;
            float4 _Close;

            struct Puff
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0; // corner, age 0..1, own roll
            };
            struct Seen
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            Seen SmokeVert(Puff v)
            {
                Seen o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 SmokeFrag(Seen i) : SV_Target
            {
                float2 p = i.uv.xy * 2.0 - 1.0;
                float rim = 1.0 - smoothstep(0.66, 1.0, length(p));
                clip(rim * i.color.a - 0.002);
                float age = i.uv.z, own = i.uv.w * 53.0;
                float2 q = p * lerp(0.95, 1.45, age) + float2(own, own * 1.71);
                float climb = _Time.y * 0.16 + age * 1.3;
                // Rolls: each layer is carried by the one before.
                float2 curl = float2(ZxNoise(q * 0.9 + float2(3.1, -climb)), ZxNoise(q * 0.9 + float2(9.7, -climb * 0.8))) - 0.5;
                float2 at = q + curl * 1.1;
                float n = ZxNoise(at * 1.25 - float2(0, climb)) * 0.50 + ZxNoise(at * 2.7 - float2(0.3, climb * 1.6)) * 0.31
                        + ZxNoise(at * 5.9 - float2(0, climb * 2.3)) * 0.19;
                float r = length(p + curl * 0.55);
                float mass = (1.0 - r) * 1.25 + (n - 0.5) * lerp(1.35, 2.30, age) * (1.0 - 0.45 * _Close.w) - 0.42 * age;
                float cover = smoothstep(lerp(0.05, -0.12, _Close.w), lerp(0.55, 0.85, age) + 0.55 * _Close.w, mass) * rim;

                // The lit side of each roll.
                float3 sun = mul((float3x3)UNITY_MATRIX_V, _ZxSunDir.xyz);
                float2 step_ = normalize(sun.xy + float2(0.001, 0.35)) * 0.34;
                float toSun = ZxNoise((at + step_) * 1.25 - float2(0, climb)) * 0.62 + ZxNoise((at + step_) * 2.7 - float2(0.3, climb * 1.6)) * 0.38;
                float lit = saturate(0.55 + (n - toSun) * 1.7 + dot(p, normalize(sun.xy + float2(0.001, 0.35))) * 0.32);
                float3 color = i.color.rgb * lerp(float3(0.84, 0.86, 0.93), float3(1.12, 1.09, 1.04), lit);
                float day = lerp(0.20, 1.0, saturate((_ZxSunDir.y + 0.20) / 0.40));
                color *= lerp(1.0, float3(day * lerp(0.86, 1.0, day), day * lerp(1.08, 1.0, day), day * lerp(1.62, 1.0, day)), _Sky);
                color = ZxApplyAtmosphere(color, i.world);
                float near = smoothstep(_Close.x, _Close.y, distance(i.world, _WorldSpaceCameraPos));
                return fixed4(color, saturate(cover * i.color.a * near * ZxSoftMeeting(i.pos, _Close.z)));
            }
            ENDCG
        }
    }
}
