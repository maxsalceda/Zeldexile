// Hot strokes use premultiplied light with a small additive component. Only the
// short-lived contact bloom spans a full quad. Edges still depth-test against the world.
Shader "Zeldexile/ImpactInk"
{
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ColorMask RGB
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Screen { float4 position : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; };

            Screen vert(Vertex v)
            {
                Screen o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.tint = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Screen i) : SV_Target
            {
                // A stroke has zero UV, while a glow falls off smoothly to each corner.
                half falloff = saturate(1 - dot(i.uv, i.uv));
                half a = i.tint.a * falloff * falloff * falloff;
                return half4(i.tint.rgb * a, a * 0.84h);
            }
            ENDCG
        }
    }
}
