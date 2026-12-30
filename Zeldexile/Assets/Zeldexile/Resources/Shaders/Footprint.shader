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
                float2 fresh : TEXCOORD2;   // how fresh, how much of it is earth (0 = sand of the sea)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.uv = v.uv;
                o.fresh = float2(v.color.a, v.color.r);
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
                float seen = i.fresh.x * (1.0 - ZxFogAmount(i.world));
                UNITY_BRANCH
                if (i.fresh.y < 0.5)
                {
                    // Sand: the hollow keeps the colour of the beach in shade, and what was pushed out stands around it in the light.
                    float around = max(1.0 - smoothstep(0.92, 1.22, length((i.uv - float2(0.5, 0.66)) / float2(0.4, 0.33))),
                                       1.0 - smoothstep(0.92, 1.22, length((i.uv - float2(0.5, 0.2)) / float2(0.32, 0.2))));
                    float lip = around * (1.0 - smoothstep(0.0, 0.5, press));
                    fixed3 tone = lerp(fixed3(1.0, 0.95, 0.80), fixed3(0.52, 0.42, 0.34), smoothstep(0.05, 0.6, press));
                    return fixed4(tone * ZxAmbient(), max(press * 0.46, lip * 0.24) * seen);
                }
                float alpha = press * _Strength * seen;
                return fixed4(_Color.rgb * ZxAmbient(), alpha);
            }
            ENDCG
        }
    }
}
