// Instanced nature props with the same dark contour as characters and props (near trees, rocks, logs).
// Each part's center travels in TEXCOORD1, so the inverted hull grows evenly around every part of a merged model.
Shader "Zeldexile/FoliageOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.55,0.6,0.82,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0.25)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.06
        _Specular ("Specular", Range(0,1)) = 0.1
        _WindStrength ("Wind Strength", Range(0,2)) = 1
        _OutlineColor ("Outline Color", Color) = (0.1,0.11,0.09,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.1)) = 0.03
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Foliage.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _OutlineReach;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 mark : TEXCOORD0;
                float4 center : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 root : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                // A two-sided leaf has no closed volume for an inverted hull.
                if (abs(v.mark.y) == 2.0)
                {
                    o.pos = float4(2,2,2,1);
                    o.world = o.root = 0;
                    return o;
                }
                float3 root = ZxFoliageRoot();
                v.vertex.xyz = ZxFruitVertex(v.vertex.xyz, v.mark, v.center.xyz, root);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 center = mul(unity_ObjectToWorld, float4(v.center.xyz, 1)).xyz;
                float3 wind = ZxFoliageWind(root, world, v.color.a);
                float3 dir = world - center;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float3(0, 1, 0);
                // Thinner contour on small parts (fruit, twigs) so it never swallows them.
                // It thins away before the distance at which a whole cell drops its contour.
                float reach = _OutlineReach > 0.0 ? saturate((_OutlineReach - distance(root, _ZxLodEye.xyz)) / (_OutlineReach * 0.3)) : 1.0;
                float width = _OutlineWidth * saturate(v.center.w) * reach;
                world += wind + dir * width;
                o.world = world;
                o.root = root;
                o.pos = UnityWorldToClipPos(world);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                ZxLodGrain(i.root, i.world);
                return fixed4(ZxApplyAtmosphere(_OutlineColor.rgb, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface FoliageSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:FoliageVert
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "FoliageSurface.cginc"
        ENDCG
    }

    Fallback "Diffuse"
}
