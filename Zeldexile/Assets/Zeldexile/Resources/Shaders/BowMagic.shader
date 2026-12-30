// The hero's bow while it comes out of the light in his hand, or goes back into it (HeroBow, BowMagic.cs). The same
// surface and contour as Zeldexile/TravelGearInk; texcoord.x is the place of each point along the making, 0 at the grip,
// then the limbs, then the cord and the arrow. A line of light draws the shape first, the wood fills it behind that
// line and cools down, and the ink sets last. Whole and cold, the bow goes back to TravelGearInk.
Shader "Zeldexile/BowMagic"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.60,0.78,1)
        _RimColor ("Rim", Color) = (0.96,0.88,0.72,0.12)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.10
        _Specular ("Specular", Range(0,1)) = 0.03
        _Revealed ("Length outside the scabbard", Float) = 2
        _Grain ("Tool marks", Range(0,1)) = 1
        _OutlineColor ("Outline Color", Color) = (0.07,0.05,0.06,1)
        _OutlineWidth ("Outline Width at Play Distance (m, HeroLine.cginc)", Range(0,0.05)) = 0.0052
        _OutlineDepth ("Outline Depth Push (m)", Range(0,0.1)) = 0.008
        _Form ("How far it is made", Float) = 2
        _Heat ("Light still in the wood", Range(0,1)) = 0
        _Light ("Light", Color) = (0.42,0.93,0.82,1)
        _Core ("Heart of the light", Color) = (1,0.97,0.84,1)
    }
    CGINCLUDE
    #define ZX_AHEAD 0.17
    float _Form, _Heat;
    fixed4 _Light, _Core;

    // Behind the edge the light cools over a hand's breadth, from its pale heart to its colour.
    float ZxWarmth(float behind) { float k = saturate(1.0 - behind / 0.30); return k * k; }
    float3 ZxGleam(float k) { return lerp(_Light.rgb, _Core.rgb, smoothstep(0.45, 0.95, k)); }
    ENDCG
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
            #include "HeroLine.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth, _OutlineDepth;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float place : TEXCOORD1;
            };

            v2f vert (appdata_tan v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.place = v.texcoord.x;
                float weight = saturate(v.tangent.w);
                if (weight <= 0.001)
                {
                    o.pos = float4(0, 0, -2, 1);
                    return o;
                }

                // As in TravelGearInk; ahead of the wood the line closes to a point.
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + _OutlineDepth / max(length(view), 1e-3)), 1));
                float3 side = mul((float3x3)UNITY_MATRIX_IT_MV, v.tangent.xyz);
                float2 onScreen = side.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(onScreen);
                float2 across = reach > 1e-6 ? onScreen / reach : float2(0, 0);
                float px = ZxHeroLine(_OutlineWidth, pos.w);
                px *= saturate(1.0 - (o.place - _Form) / ZX_AHEAD);
                pos.xy += across * px * weight * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float behind = _Form - i.place;
                clip(behind + ZX_AHEAD);
                float k = behind < 0.0 ? 1.0 : ZxWarmth(behind * 0.8);
                float3 ink = ZxApplyAtmosphere(_OutlineColor.rgb, i.world);
                return fixed4(lerp(ink, ZxGleam(k * 0.8) * 0.92, k), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface MagicSurf Toon noambient nofog fullforwardshadows addshadow finalcolor:ToonFinal vertex:MagicVert
        #pragma target 3.0
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"
        #include "GearSurface.cginc"

        void MagicVert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.x, 0, 0, 0);
        }

        void MagicSurf (Input IN, inout SurfaceOutput o)
        {
            float3 p = mul(unity_WorldToObject, float4(IN.worldPos,1)).xyz;
            // The edge is a brushed one, not a ruler's.
            float torn = (ZxNoise(float2(p.x + p.z * 0.6, p.y * 0.35) * 150.0) - 0.5) * 0.07;
            float behind = _Form - IN.foliage.x + torn;
            clip(behind);
            GearSurf(IN, o);
            float k = ZxWarmth(behind);
            float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float edge = 1.0 - saturate(dot(v, normalize(IN.worldNormal)));
            float after = _Heat * (0.10 + 0.42 * edge * edge);
            float glow = saturate(k + after * (1.0 - k));
            o.Albedo *= 1.0 - 0.8 * glow;
            o.Emission = o.Emission * (1.0 - glow) + ZxGleam(k) * glow * 0.94;
        }
        ENDCG
    }
    Fallback "Zeldexile/TravelGear"
}
