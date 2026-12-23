// Bolha de ar: aro claro, miolo quase invisível e um brilho do lado da luz. Some na distância como o resto do lago.
Shader "Zeldexile/Bubble"
{
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Lake.cginc"

            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varying { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            Varying vert(Vertex v)
            {
                Varying o;
                o.world = v.vertex.xyz;
                o.pos = UnityWorldToClipPos(v.vertex.xyz);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float r = length(i.uv);
                float edge = saturate((1.0 - r) / max(fwidth(r) * 1.5, 0.02));
                float ring = smoothstep(0.52, 0.93, r);
                float glint = 1.0 - smoothstep(0.10, 0.26, length(i.uv - float2(-0.34, 0.40)));
                float below = 1.0 - smoothstep(0.16, 0.40, length(i.uv - float2(0.30, -0.44)));
                float deep = max(0.0, _ZxWater.x - i.world.y);
                float light = lerp(0.14, 1.0, _ZxWater.z) * exp(-deep * 0.022);
                float a = (0.07 + 0.62 * ring) * edge;
                float3 c = float3(0.62, 0.92, 0.95) * a * light + (glint * 0.85 + below * 0.25) * edge * light;
                float d = distance(i.world, _WorldSpaceCameraPos);
                // Seen from the dry side, the surface already covers them.
                float3 clear = _ZxWater.y > 0.0 ? ZxWaterClear(d) : 0.0;
                float near = smoothstep(0.25, 0.7, d);
                return half4(c * clear, a * dot(clear, 0.333)) * i.color.a * near;
            }
            ENDCG
        }
    }
}
