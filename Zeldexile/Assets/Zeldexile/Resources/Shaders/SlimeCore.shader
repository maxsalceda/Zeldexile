// What floats inside a Geleca do Aguapé (the eyes, the seed at its heart): flat color under the day's light, drawn
// before the gel so the gel tints it.
Shader "Zeldexile/SlimeCore"
{
    Properties
    {
        _Color ("Color", Color) = (0.10,0.08,0.16,1)
    }

    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Atmosphere.cginc"

            fixed4 _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float band = smoothstep(-0.1, 0.1, dot(n, normalize(_WorldSpaceLightPos0.xyz)));
                float3 c = _Color.rgb * (ZxAmbientFor(n) * 0.7 + _LightColor0.rgb * (0.25 + 0.35 * band));
                return fixed4(ZxApplyAtmosphere(c, i.world), 1);
            }
            ENDCG
        }
    }
}
