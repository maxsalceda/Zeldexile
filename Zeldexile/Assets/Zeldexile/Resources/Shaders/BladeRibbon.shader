// The two coordinates run from the moving blade into its wake, then from
// the inside of the arc to its outer edge. Depth keeps the cut behind limbs.
Shader "Zeldexile/BladeRibbon"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f
            {
                float4 clipPos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.clipPos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            // Thin painted strokes retain their coverage when seen edge-on.
            float stroke(float d, float halfWidth, float pixel)
            {
                return (1.0 - smoothstep(halfWidth - pixel, halfWidth + pixel, abs(d)))
                    * saturate(halfWidth / pixel);
            }

            half4 frag(v2f i) : SV_Target
            {
                float age = saturate(i.uv.x);
                float v = saturate(i.uv.y);
                float aa = clamp(fwidth(v) * 0.52, 0.004, 0.25);
                float body = smoothstep(0.0, 0.82, v) * (1.0 - smoothstep(0.86, 1.0, v));
                float edge = stroke(v - 0.917 - 0.04 * age, 0.032 - 0.013 * age, aa);
                float accent = stroke(v - 0.64 - age * 0.23, 0.012, aa) * (1.0 - smoothstep(0.27, 0.66, age));
                float fine = stroke(v - 0.34 - age * 0.46, 0.009, aa)
                    * smoothstep(0.08, 0.25, age) * (1.0 - smoothstep(0.36, 0.68, age));
                float fade = (1.0 - age * 0.48) * (1.0 - smoothstep(0.42, 1.0, age));
                half3 color = lerp(i.color.rgb, half3(1.0, 0.995, 0.93), edge * 0.85 + accent * 0.42);
                half alpha = (body * 0.30 + edge * 0.72 + accent * 0.50 + fine * 0.35) * fade * i.color.a;
                return half4(color, alpha);
            }
            ENDCG
        }
    }
}
