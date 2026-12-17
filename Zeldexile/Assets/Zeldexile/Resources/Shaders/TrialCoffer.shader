Shader "Zeldexile/TrialCoffer"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow", Color) = (0.64,0.69,0.80,1)
        _RimColor ("Rim", Color) = (1,0.87,0.48,0.12)
        _Specular ("Specular", Range(0,1)) = 0.04
        _BandSoftness ("Softness", Range(0.001,0.4)) = 0.19
        _Lit ("Inlay", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface CofferSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"
        half _Lit;

        void CofferSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float3 p = mul(unity_WorldToObject, float4(IN.worldPos,1)).xyz;
            if (IN.color.a < 0.1)
            {
                float grain = sin(dot(p,float3(6,156,131)) + 1.12*sin(p.x*21 + p.z*44));
                o.Albedo *= 0.95 + 0.08 * grain;
            }
            else if (IN.color.a > 0.86)
            {
                float pulse = 0.68 + 0.13 * sin(3.4 * _Time.y + p.x * 6);
                o.Emission = o.Albedo * _Lit * pulse;
                o.Specular = 0.39;
            }
            else
            {
                float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float3 r = reflect(-v,normalize(IN.worldNormal));
                float light = 1 - smoothstep(0.012, 0.32, abs(r.y - 0.53 + r.x * 0.26));
                o.Specular = 0.36 * IN.color.a;
                o.Albedo *= 0.86 + 0.25 * r.y;
                o.Albedo += (0.39 * light + 0.05) * IN.color.a * float3(1.0,0.93,0.78);
            }
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
