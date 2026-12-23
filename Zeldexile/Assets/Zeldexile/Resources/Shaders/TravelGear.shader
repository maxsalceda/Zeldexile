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
        _Grain ("Tool marks (0 on cloth, whose points move)", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface GearSurf Toon noambient nofog fullforwardshadows addshadow finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"
        #include "GearSurface.cginc"
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
