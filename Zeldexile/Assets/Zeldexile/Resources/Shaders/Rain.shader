Shader "Zeldexile/Rain"
{
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half4 color:COLOR; };
            v2f Vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.color = v.color;
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 Frag(v2f i) : SV_Target
            {
                float2 d = 2*i.uv-1;
                float r = dot(d,d);
                float dist = distance(_WorldSpaceCameraPos,i.world);
                float fade = smoothstep(0.67,2.43,dist) * (1-smoothstep(14,25,dist));
                fade *= 1 - ZxUnderCanvas(i.world,_ZxRainSlant.xy);
                if (fade > 0.0) fade *= 1 - ZxInRoom(i.world);
                float shape = 1 - smoothstep(0.0,1.0,r);
                // Silvery core and a soft, short tail. Fade the drops nearest
                // the lens to keep the hero readable in close-ups.
                float3 sky = lerp(float3(0.39,0.53,0.79),float3(0.73,0.88,1.0),_ZxSunDir.w);
                return half4(sky*i.color.rgb, i.color.a * fade * shape);
            }
            ENDCG
        }
    }
}
