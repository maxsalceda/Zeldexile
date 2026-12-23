// Ochre figures on the wall of the cave, in the light baked for the rock behind them.
Shader "Zeldexile/CavePaint"
{
    Properties { _MainTex ("Paintings", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="AlphaTest+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half4 light : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.uv = v.texcoord.xy;
                o.light = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half4 paint = tex2D(_MainTex, i.uv);
                clip(paint.a - 0.01);
                float3 light = ZxCaveGlow(i.light.rgb, i.world) * lerp(0.42, 1.08, smoothstep(0.05, 0.85, i.light.a));
                return half4(ZxApplyAtmosphere(paint.rgb * light, i.world), paint.a * 0.90);
            }
            ENDCG
        }
    }
}
