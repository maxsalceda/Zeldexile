// The local coordinates keep tool marks attached to moving gear. Vertex alpha
// separates painted leather from polished edges and metal fittings.
Shader "Zeldexile/TravelGear"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.60,0.78,1)
        _RimColor ("Rim", Color) = (0.96,0.88,0.72,0.12)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.10
        _Specular ("Specular", Range(0,1)) = 0.03
        _Revealed ("Length outside the scabbard", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface GearSurf Toon noambient nofog fullforwardshadows addshadow finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"
        float _Revealed;

        void GearSurf(Input IN, inout SurfaceOutput o)
        {
            float3 p = mul(unity_WorldToObject, float4(IN.worldPos,1)).xyz;
            clip(_Revealed - p.z);
            ToonSurf(IN, o);
            float metal = smoothstep(0.3,0.86,IN.color.a);
            float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float3 n = normalize(IN.worldNormal);
            float3 r = reflect(-v,n);
            float polish = smoothstep(0.64,0.75,abs(dot(r, float3(0.25,0.89,0.38))));
            float skyLine = 1.0 - smoothstep(0.035,0.18,abs(r.y-0.43));
            float fade = 1.0 - smoothstep(1.5,4.5,distance(_WorldSpaceCameraPos,IN.worldPos));
            float grain = ZxNoise(float2(p.x+p.y*0.67,p.z*0.25)*180.0);
            float stipple = ZxNoise(float2(p.x-p.z,p.y+p.z)*390.0);
            o.Albedo *= 1.0 + fade * (lerp(grain,stipple,0.26)-0.5) * lerp(0.34,0.09,metal);
            o.Albedo *= lerp(1.0,0.68 + 0.36 * saturate(r.y+0.36) + polish * 0.19,metal);
            o.Specular += metal * 0.31;
            o.Emission = metal * (0.05 * polish + skyLine * 0.19) * ZxAmbientFor(n) * float3(0.82,0.92,1.0);
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
