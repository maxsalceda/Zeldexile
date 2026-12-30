// Instanced nature props without a contour: distant trees, plants, flowers and small stones.
// Toon light bands, cloud shadows and fog from ToonLighting; wind from Foliage.cginc.
Shader "Zeldexile/Foliage"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.55,0.6,0.82,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.08
        _Specular ("Specular", Range(0,1)) = 0
        _WindStrength ("Wind Strength (negative = current)", Range(-1,2)) = 1
        [NoScaleOffset] _LeafTex ("Leaf tufts (trees)", 2D) = "white" {}
        [NoScaleOffset] _HeartTex ("Leafy heart (trees)", 2D) = "gray" {}
        [NoScaleOffset] _HewnTone ("Stones: tone, moss, clefts", 2D) = "gray" {}
        [NoScaleOffset] _HewnRelief ("Stones: relief in their own axes", 2D) = "gray" {}
        [NoScaleOffset] _BarkTex ("Bark (trees)", 2D) = "gray" {}
        [NoScaleOffset] _TimberTone ("Modelled trees: bark", 2D) = "gray" {}
        [NoScaleOffset] _TimberRelief ("Modelled trees: relief in their own axes", 2D) = "gray" {}
        [HideInInspector] _Modelled ("Modelled tree", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Cull [_Cull]
        AlphaToMask On
        ColorMask RGB

        CGPROGRAM
        #pragma surface FoliageSurf Toon fullforwardshadows addshadow noambient nofog keepalpha finalcolor:FoliageFinal vertex:FoliageVert
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ ZX_TREE_TEXTURES ZX_STONES ZX_HEWN
        #include "FoliageSurface.cginc"
        ENDCG
    }

    Fallback "Diffuse"
}
