Shader "Zeldexile/CampAir"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Offset -1, -1
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex CampAirVert
            #pragma fragment CampAirFrag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            struct app
            {
                float4 vertex : POSITION;
                fixed4 tint : COLOR;
                float2 uv : TEXCOORD0;
                float4 halo : TEXCOORD1;
            };
            struct AirData
            {
                float4 pos : SV_POSITION;
                fixed4 tint : COLOR;
                float2 uv : TEXCOORD0;
                float halo : TEXCOORD1;
            };

            AirData CampAirVert(app v)
            {
                AirData o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 eye = UnityObjectToViewPos(v.vertex);
                float visibility = 1.0 - ZxFogAmount(world);
                if (v.halo.w > 0.0)
                {
                    // Billboards face the active camera, including reflections.
                    float night = 1.0 - smoothstep(-0.06,0.32,_ZxSunDir.y);
                    float flicker = 0.96 + 0.06 * sin(_Time.y * (v.halo.z > 0.3 ? 7.1 : 2.6));
                    eye.xy += v.uv * v.halo.xy * flicker;
                    eye.z += v.halo.z;
                    visibility *= smoothstep(0.12,0.78,-eye.z) * lerp(0.23,1.0,night) * flicker;
                }
                o.pos = mul(UNITY_MATRIX_P, float4(eye,1.0));
                o.uv = v.uv;
                o.tint = fixed4(v.tint.rgb, v.tint.a * visibility);
                o.halo = v.halo.w;
                return o;
            }

            fixed4 CampAirFrag(AirData i) : SV_Target
            {
                float r2 = dot(i.uv,i.uv);
                if (i.halo > 0.0)
                {
                    float glow = exp2(-7.5*r2) + 0.42 * exp2(-26.0*r2);
                    return fixed4(i.tint.rgb * i.halo * i.tint.a * glow, 0.0);
                }
                float alpha = i.tint.a * (1.0 - smoothstep(0.04,1.0,r2));
                return fixed4(i.tint.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
