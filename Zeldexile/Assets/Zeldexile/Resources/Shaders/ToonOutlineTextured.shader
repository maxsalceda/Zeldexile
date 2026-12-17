// Zeldexile/ToonOutlineSmooth for textured models (the skinned Meshy hero): the same hard two-tone band and screen-
// space contour, with the albedo read from _MainTex x _Color instead of a flat slot color. The Meshy PBR maps
// (metallic, roughness, normal) are left out on purpose: the toon band would flatten them anyway. It does not include
// ToonLighting.cginc: surface passes refer to a struct named Input, and that file declares its own.
Shader "Zeldexile/ToonOutlineTextured"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.58,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.12
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.075
        _RimStrength ("Rim Strength", Range(0,1)) = 0.16
        _OutlineColor ("Outline Color", Color) = (0.07,0.05,0.06,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.008
        _OutlineMinPx ("Outline Min (px)", Range(0,4)) = 1.2
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 3
        _OutlineDepth ("Outline Depth Push (m)", Range(0,0.1)) = 0.012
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
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _OutlineMinPx;
            float _OutlineMaxPx;
            float _OutlineDepth;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                if (_OutlineWidth <= 0)
                {
                    o.pos = float4(0, 0, -2, 1);
                    return o;
                }

                float3 view = UnityObjectToViewPos(v.vertex);
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                view.z -= _OutlineDepth;
                float4 pos = mul(UNITY_MATRIX_P, float4(view, 1));

                float pxPerMeter = _ScreenParams.y * UNITY_MATRIX_P[1][1] * 0.5 / pos.w;
                float px = clamp(_OutlineWidth * pxPerMeter, _OutlineMinPx, _OutlineMaxPx);
                float len = length(n.xy);
                float2 dir = len > 1e-4 ? n.xy / len : float2(0, 0);
                pos.xy += dir * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return fixed4(ZxApplyAtmosphere(_OutlineColor.rgb, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface TexturedSurf ToonTextured fullforwardshadows noambient nofog nometa finalcolor:TexturedFinal
        #pragma target 3.0
        #pragma multi_compile_local __ ZX_ENAMEL
        #include "Atmosphere.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _ShadowTint;
        half _BandSoftness;
        half _BandOffset;
        half _RimStrength;
        float3 _DiscCenter, _DiscU, _DiscV;
        float _ShieldTier;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        // Eight rays set in a double ring, with enamel between the raised brass lines.
        #if defined(ZX_ENAMEL)
        float3 Compass(float3 world, out float brass)
        {
            float3 localP = mul(unity_WorldToObject, float4(world, 1)).xyz - _DiscCenter;
            float2 p = float2(dot(localP, _DiscU), dot(localP, _DiscV));
            float radius = length(p);
            float2 a = abs(p);
            float2 b = abs(float2(p.x+p.y, p.x-p.y)) * 0.7071;
            float rays = min(max(a.x,a.y) + 3.6 * min(a.x,a.y) - 0.88,
                             max(b.x,b.y) + 3.2 * min(b.x,b.y) - 0.68);
            float rings = min(abs(radius - 0.885) - 0.021, abs(radius - 0.395) - 0.019);
            float d = min(rings, rays * 0.27);
            float aa = max(0.003, fwidth(radius) * 0.60);
            brass = 1.0 - smoothstep(-aa, aa, d);
            float fade = 1.0 - smoothstep(0.04,0.11,aa);
            float metal = step(1.5, _ShieldTier);
            float ancient = step(4.5, _ShieldTier);
            float3 base = lerp(float3(0.045,0.11,0.22), float3(0.08,0.55,0.55), saturate(radius + p.y * 0.26));
            base *= 1.0 - 0.42 * smoothstep(0.86,0.96,radius);
            // On a starter lid, warm wood shows through the turquoise paint.
            // The joints follow the travelling disc, even when it changes hands.
            float2 woodUV = p * float2(14.0,1.8);
            woodUV.x += ZxNoise(woodUV * 0.45) * 0.95;
            float knot = ZxNoise(woodUV) * 0.7 + ZxNoise(woodUV * 2.8) * 0.3;
            float seam = 1.0 - smoothstep(0.003,0.012+aa,abs(frac(2.5 * p.x+0.5)-0.5) * 0.4);
            float wood = (1.0 - metal) * fade;
            base *= 1.0 + (knot - 0.52) * wood * 0.48;
            base = lerp(base, float3(0.63,0.35,0.17), wood * smoothstep(0.71,0.88,knot) * 0.75);
            base *= 1.0 - seam * wood * 0.46;
            // Bevel the sun's rays along the diagonals. Fine engraving fades
            // before its width drops below a pixel.
            float angle = atan2(p.y,p.x + 0.00001);
            float flute = smoothstep(-0.10,0.10,sin(angle * 8.0));
            float3 gold = lerp(float3(0.87,0.48,0.17),float3(1.0,0.82,0.40),flute);
            gold = lerp(gold, float3(0.24,0.98,0.95), ancient);
            float score = (1.0 - smoothstep(0.0,0.012+aa,abs(d+0.023))) * fade;
            gold *= 1.0 - 0.31 * score;
            float3 pigment = lerp(base, gold, brass);
            float patina = ZxNoise(p*31.0) * 0.66 + ZxNoise(p*92.0) * 0.34;
            pigment *= 1.0 + fade * (patina - 0.50) * 0.20;
            brass *= lerp(0.47,0.96,metal);
            return pigment;
        }
        #endif

        void TexturedSurf (Input IN, inout SurfaceOutput o)
        {
            float up = saturate(IN.worldNormal.y);
        #if defined(ZX_ENAMEL)
            float brass;
            float3 albedo = Compass(IN.worldPos, brass);
            o.Specular = brass;
        #else
            float3 albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            // Pigment masks from the painted jacket, excluding the neutral wraps and skin.
            float teal = smoothstep(0.035,0.18,min(albedo.b,albedo.g) - albedo.r);
            float trim = smoothstep(0.16,0.31,albedo.g - albedo.b) * smoothstep(0.54,0.78,albedo.g);
            albedo *= lerp(1.0, float3(0.86,1.21,1.12), teal);
            albedo = lerp(albedo, float3(1.0,0.75,0.32), trim * 0.43);
            o.Specular = trim * 0.52;
        #endif
            albedo *= lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(IN.worldPos);
            o.Alpha = 1;
        }

        void TexturedFinal (Input IN, SurfaceOutput o, inout fixed4 color)
        {
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
        #else
            color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
        #endif
        }

        half4 LightingToonTextured (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
        #ifdef UNITY_PASS_FORWARDADD
            half3 added = s.Albedo * _LightColor0.rgb * smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl) * atten;
            return half4(added, s.Alpha);
        #else
            half shadow = smoothstep(0.4, 0.6, atten) * s.Gloss;
            half lit = smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl) * shadow;
            // The world's own fill (sky above, ground bounce below) reaches the shadow side, so the hero belongs
            // to the place and the hour; a thin rim, sky-colored in shade and sun-colored in light, keeps the
            // silhouette apart from the background.
            half3 shadowSide = s.Albedo * _ShadowTint.rgb * ZxAmbientFor(s.Normal);
            half3 litSide = s.Albedo * _LightColor0.rgb * (0.92 + 0.13 * saturate(ndl));
            half3 c = lerp(shadowSide, litSide, lit);
            half3 h = normalize(lightDir + normalize(viewDir));
            half glint = smoothstep(0.935, 0.98, dot(h, s.Normal));
            c += _LightColor0.rgb * lit * glint * (s.Specular * half3(0.38,0.30,0.18) + _ZxWetness * 0.075);
            half rim = smoothstep(0.68, 0.82, 1.0 - saturate(dot(normalize(viewDir), s.Normal)));
            half3 rimColor = lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit);
            c += rimColor * rim * _RimStrength * (0.45 + 0.55 * lit);
            return half4(c, s.Alpha);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
