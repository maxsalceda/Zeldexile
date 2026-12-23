// Zeldexile/TravelGear with the contour of the hero's body: what he carries is drawn by the same hand. The hull is
// pushed along the tangent, where TravelGear.Hull bakes one welded normal per place, so it never opens at an edge;
// tangent.w weighs the line (0 on stitches, cords and cut stones). Same width, limits and colour as the body's line
// in ToonOutlineTextured.
Shader "Zeldexile/TravelGearInk"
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
        _OutlineColor ("Outline Color", Color) = (0.07,0.05,0.06,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.008
        _OutlineMinPx ("Outline Min (px)", Range(0,4)) = 1.2
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 3
        _OutlineDepth ("Outline Depth Push (m)", Range(0,0.1)) = 0.008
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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth, _OutlineMinPx, _OutlineMaxPx, _OutlineDepth, _Revealed;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float along : TEXCOORD1;
            };

            v2f vert (appdata_tan v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.along = v.vertex.z;
                float weight = saturate(v.tangent.w);
                if (weight <= 0.001)
                {
                    o.pos = float4(0, 0, -2, 1);
                    return o;
                }

                // Back along the eye ray, then out on screen through the projection itself, sign included.
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + _OutlineDepth / max(length(view), 1e-3)), 1));
                float3 side = mul((float3x3)UNITY_MATRIX_IT_MV, v.tangent.xyz);
                float2 onScreen = side.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(onScreen);
                float2 across = reach > 1e-6 ? onScreen / reach : float2(0, 0);
                float px = clamp(_OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w, _OutlineMinPx, _OutlineMaxPx);
                pos.xy += across * px * weight * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_Revealed - i.along);
                return fixed4(ZxApplyAtmosphere(_OutlineColor.rgb, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface GearSurf Toon noambient nofog fullforwardshadows addshadow finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"
        #include "GearSurface.cginc"
        ENDCG
    }
    Fallback "Zeldexile/TravelGear"
}
