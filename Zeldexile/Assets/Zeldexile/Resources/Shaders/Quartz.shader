// Cristal de quartzo do fundo do lago: facetas claras com luz própria. Desenhado depois da água (Underwater.shader), por
// isso mistura a própria distância; quem ilumina as pedras em volta é a lista de lâmpadas de UnderwaterView.
Shader "Zeldexile/Quartz"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.3,0.85,1,1)
        // 1 for the crystals of the cave, seen through air.
        _Dry ("Out of the lake", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Lake.cginc"

            half4 _Tint;
            float _Dry;
            struct Varying { float4 pos : SV_POSITION; half4 color : COLOR; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };

            Varying vert(appdata_full v)
            {
                Varying o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                // The surface of the lake writes no depth: seen from the air, nothing of the bed may show over it.
                o.pos = _ZxWater.y > 0.0 || _Dry > 0.5 ? UnityWorldToClipPos(o.world) : float4(2, 2, 2, 1);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float3 to = _WorldSpaceCameraPos - i.world;
                float d = length(to);
                float3 v = to / d;
                float3 n = normalize(i.normal);
                float edge = pow(1.0 - saturate(dot(n, v)), 2.0);
                // Veins and flaws inside the stone slide against its faces.
                float3 inside = i.world * 2.6 + refract(-v, n, 0.65) * 0.9;
                float flaw = ZxNoise(inside.xy + inside.z) * 0.6 + ZxNoise(inside.zy * 2.3 - inside.x) * 0.4;
                float beat = 0.90 + 0.10 * sin(_Time.y * 0.8 + i.color.g * 6.0);
                float burn = (0.30 + 0.72 * i.color.a) * beat;
                float3 body = _Tint.rgb * (0.52 + 0.70 * i.color.b + 0.60 * smoothstep(0.45, 0.80, flaw)) * burn;
                float3 pale = lerp(_Tint.rgb, 1.0, 0.72);
                body += pale * (edge * 0.62 + 0.10 + smoothstep(0.70, 1.0, i.color.r) * 0.42 + pow(saturate(dot(reflect(-v, n), float3(0.2, 0.93, 0.3))), 18.0) * 0.5) * burn;
                if (_Dry > 0.5) return half4(ZxApplyAtmosphere(body * 0.92, i.world), 1);
                float3 clear = ZxWaterClear(d);
                float mid = max(0.0, _ZxWater.x - (_WorldSpaceCameraPos.y - v.y * min(d, 30.0) * 0.55));
                return half4(body * clear + ZxWaterScatter(mid, -v) * (1.0 - clear), 1);
            }
            ENDCG
        }
    }
}
