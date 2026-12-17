Shader "Zeldexile/PickupGlint"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varying { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            Varying vert(Vertex v)
            {
                Varying o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2 - 1;
                o.color = v.color;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float2 p = abs(i.uv);
                float2 f = sqrt(p * float2(1.24, 1));
                float rays = 1 - smoothstep(.81, 1.08, f.x + f.y);
                float bloom = saturate(1 - length(p));
                float light = rays + bloom * bloom * .48;
                return half4(lerp(i.color.rgb, 1, rays * .41), light * i.color.a);
            }
            ENDCG
        }
    }
}
