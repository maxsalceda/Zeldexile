// Daylight falling through the well of the cave, with dust in it. Vertex alpha: strength; uv.y: height.
Shader "Zeldexile/CaveBeam"
{
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half4 mark : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.mark = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float3 to = _WorldSpaceCameraPos - i.world;
                float3 view = normalize(float3(to.x, to.y * 0.35, to.z));
                float face = saturate(abs(dot(normalize(i.normal), view)));
                float dust = 0.72 + 0.28 * ZxNoise(i.world.xz * 0.5 + float2(i.world.y * 0.16 + _Time.y * 0.03, 0.0));
                float strength = pow(face, 2.6) * dust * i.mark.a * smoothstep(1.5, 7.0, length(to));
                float day = _ZxSunDir.w * (1.0 - 0.55 * _ZxKeyLight.z);
                float3 c = lerp(float3(0.10, 0.17, 0.32), float3(0.66, 0.74, 0.70) * lerp(1.0, _ZxSunColor.rgb, 0.5), day);
                return half4(c * strength * 0.30, 0);
            }
            ENDCG
        }
    }
}
