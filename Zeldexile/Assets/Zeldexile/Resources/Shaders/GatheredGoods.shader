// One opaque pass for gathered items. RGB is painted into the mesh, alpha is polish.
Shader "Zeldexile/GatheredGoods"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow tint", Color) = (0.64,0.65,0.80,1)
        _RimColor ("Rim", Color) = (1,0.87,0.65,0.065)
        _BandSoftness ("Softness", Range(0.001,0.3)) = 0.17
        _Specular ("Specular", Range(0,1)) = 0.025
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface GoodsSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        void GoodsSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float polish = saturate(IN.color.a);
            float3 view = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float3 n = normalize(IN.worldNormal);
            float3 ray = reflect(-view, n);
            float band = ray.y + 0.17 * ray.x;
            float cloud = 1.0 - smoothstep(0.07, 0.29, abs(band - 0.53));
            float land = 1.0 - smoothstep(0.05, 0.27, abs(band + 0.19));
            float edge = 1.0 - smoothstep(0.0, 0.36, saturate(dot(view, n)));
            float3 sky = float3(0.22, 0.24, 0.29) * cloud;
            o.Albedo *= 1.0 - 0.25 * polish * land;
            o.Albedo += sky * polish * polish;
            o.Albedo *= 1.0 - 0.26 * edge;
            o.Specular = _Specular + polish * 0.21 + 0.08 * _ZxWetness;
        }
        ENDCG
    }

    Fallback "Zeldexile/Toon"
}
