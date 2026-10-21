// Footprints pressed into soft ground (dirt paths, sand): a sole and a heel drawn from two soft ellipses in the
// print's own UV (no texture), darkening the ground beneath. Vertex alpha is how fresh the print is (it fades out).
Shader "Zeldexile/Footprint"
{
    Properties
    {
        _Color ("Imprint Color", Color) = (0.30,0.22,0.14,1)
        _Strength ("Strength", Range(0,1)) = 0.38
    }

    SubShader
    {
        Tags { "Queue"="Geometry+20" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            fixed4 _Color;
            float _Strength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float fresh : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.uv = v.uv;
                o.fresh = v.color.a;
                return o;
            }

            // 1 inside an ellipse, falling off softly over its rim.
            float Blob(float2 p, float2 c, float2 r)
            {
                float d = length((p - c) / r);
                return 1.0 - smoothstep(0.55, 1.0, d);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float sole = Blob(i.uv, float2(0.5, 0.66), float2(0.4, 0.33));
                float heel = Blob(i.uv, float2(0.5, 0.2), float2(0.32, 0.2));
                float press = max(sole, heel * 0.9);
                // The toes press a little deeper than the arch.
                press *= lerp(0.8, 1.0, smoothstep(0.35, 0.8, i.uv.y) + heel * 0.5);
                float alpha = press * _Strength * i.fresh * (1.0 - ZxFogAmount(i.world));
                return fixed4(_Color.rgb * ZxAmbient(), alpha);
            }
            ENDCG
        }
    }
}
