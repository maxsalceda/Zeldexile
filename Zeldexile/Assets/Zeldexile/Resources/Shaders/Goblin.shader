// The painted creature look: the hero's two-tone band, rim and screen-space line, plus what only creatures need.
// The albedo's alpha is a mask, not transparency: 1 glows by itself (eyes, silver veins of the moon rust), 0.5 is skin
// (it takes the tier color), 0 is everything else. _Hurt flashes, _Frost and _Burn show the elements, and _Dissolve
// turns the body into rust and silver dust when the creature is gone.
Shader "Zeldexile/Goblin"
{
    Properties
    {
        _MainTex ("Albedo (A: mask)", 2D) = "white" {}
        _SkinTint ("Skin Tint (A: amount)", Color) = (1,1,1,0)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.60,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.06
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.075
        _RimStrength ("Rim Strength", Range(0,1)) = 0.20
        _OutlineColor ("Outline Color", Color) = (0.075,0.045,0.05,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.0078
        _OutlineMinPx ("Outline Min (px)", Range(0,4)) = 1.0
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 4.2
        _Glow ("Eye Glow", Range(0,4)) = 0.55
        _Hurt ("Hurt", Range(0,1)) = 0
        _Frost ("Frost", Range(0,1)) = 0
        _Burn ("Burn", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
    }

    CGINCLUDE
    #include "Atmosphere.cginc"
    float _Dissolve;

    // Negative where the body is already dust.
    float ZxDust(float2 uv)
    {
        return ZxNoise(uv * 46.0) * 0.6 + ZxNoise(uv * 131.0 + 3.7) * 0.4 - _Dissolve * 1.06 + 0.03;
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _OutlineColor;
            float _OutlineWidth, _OutlineMinPx, _OutlineMaxPx;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.texcoord.xy;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + 0.0035 / max(length(view), 1e-3)), 1));
                float3 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 side = n.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(side);
                side = reach > 1e-6 ? side / reach : float2(0, 0);
                // Every leaf, tooth and lock has its own line. Far away a fixed minimum would paint the whole body
                // black, so the minimum fades with the size on screen.
                float px = _OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w;
                px = clamp(px, _OutlineMinPx * ZxFiner() * saturate(px * 2.4 - 0.12), _OutlineMaxPx * _ScreenParams.y / 1080.0);
                // A pen, not a wire: the red vertex color is the line each part asks for (full on the back, fine on
                // teeth and fingertips), and the line swells below, where the weight and the shadow are.
                px *= v.color.r * lerp(1.22, 0.70, saturate(UnityObjectToWorldNormal(v.normal).y * 0.5 + 0.5));
                pos.xy += side * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                if (_Dissolve > 0) clip(ZxDust(i.uv));
                float3 albedo = tex2Dlod(_MainTex, float4(i.uv, 0, 3)).rgb;
                float3 tone = lerp(_OutlineColor.rgb, albedo * albedo * 0.30 * ZxAmbient(), 0.45);
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface Surf Creature fullforwardshadows addshadow noambient nofog nometa finalcolor:Final
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _SkinTint, _ShadowTint;
        half _BandSoftness, _BandOffset, _RimStrength, _Glow, _Hurt, _Frost, _Burn;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        void Surf (Input IN, inout SurfaceOutput o)
        {
            float4 paint = tex2D(_MainTex, IN.uv_MainTex);
            float3 albedo = paint.rgb;
            float skin = 1.0 - smoothstep(0.12, 0.24, abs(paint.a - 0.5));
            float glow = smoothstep(0.72, 0.90, paint.a);
            float up = saturate(IN.worldNormal.y);

            float luma = dot(albedo, float3(0.30, 0.59, 0.11));
            // Dyed skin keeps its drawing: blush, belly, spots and ink stay apart from the new base color.
            float tone = luma * 1.84;
            tone = tone < 1.0 ? tone : 1.0 + (tone - 1.0) * 0.45;
            float3 hue = albedo / max(luma, 0.02) / float3(1.04, 1.087, 0.433);
            hue = lerp(1.0, clamp(hue, float3(0.80, 0.72, 0.72), float3(1.28, 1.10, 1.00)), 0.70 * smoothstep(0.12, 0.32, luma));
            albedo = lerp(albedo, _SkinTint.rgb * tone * hue, skin * _SkinTint.a);
            albedo = lerp(albedo, float3(0.62, 0.82, 0.95) * (0.45 + luma), _Frost * (0.62 + 0.30 * up));
            ZxEnter(IN.worldPos);
            albedo *= lerp(1.0, 0.70, _ZxWetness * (1.0 - zxRoom) * (0.4 + 0.6 * up));

            // Eyes and veins carry their own light: a hint by day, a lantern at night.
            float night = 1.0 - _ZxSunDir.w;
            o.Emission = paint.rgb * glow * _Glow * (0.35 + 1.25 * night) * (1.0 - _Frost);
            o.Emission += float3(1.0, 0.34, 0.06) * _Burn * (0.20 + 0.55 * ZxNoise(IN.uv_MainTex * 38.0 + float2(0, -_Time.y * 5.0)));
            if (_Dissolve > 0)
            {
                float dust = ZxDust(IN.uv_MainTex);
                clip(dust);
                float edge = 1.0 - smoothstep(0.0, 0.085, dust);
                albedo = lerp(albedo, float3(0.44, 0.13, 0.09), saturate(_Dissolve * 2.2) * 0.8);
                o.Emission += lerp(float3(0.95, 0.28, 0.10), float3(0.86, 0.92, 1.0), smoothstep(0.45, 1.0, edge)) * edge;
            }
            o.Emission += _Hurt * float3(1.0, 0.86, 0.70) * 0.65;
            o.Albedo = albedo;
            o.Specular = skin;
            o.Gloss = ZxCloudShadow(IN.worldPos);
            o.Alpha = 1;
        }

        void Final (Input IN, SurfaceOutput o, inout fixed4 color)
        {
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
        #else
            color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
        #endif
        }

        half4 LightingCreature (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half band = smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl);
        #ifdef UNITY_PASS_FORWARDADD
            return half4(s.Albedo * _LightColor0.rgb * band * atten, s.Alpha);
        #else
            half lit = band * smoothstep(0.4, 0.6, atten) * s.Gloss;
            half3 shade = s.Albedo * _ShadowTint.rgb * ZxAmbientFor(s.Normal);
            half3 sun = s.Albedo * _LightColor0.rgb * (0.90 + 0.15 * saturate(ndl));
            half3 c = lerp(shade, sun, lit);
            // Blood under thin skin: the line between light and shade turns warm.
            half seam = (1.0 - smoothstep(0.0, 0.20, abs(ndl - _BandOffset))) * smoothstep(0.4, 0.6, atten) * s.Gloss;
            c += s.Albedo * _LightColor0.rgb * half3(0.15, 0.035, 0.0) * seam * s.Specular * (1.0 - 0.8 * _SkinTint.a);
            half facing = saturate(dot(normalize(viewDir), s.Normal));
            half3 h = normalize(lightDir + normalize(viewDir));
            half glint = smoothstep(0.955, 0.985, dot(h, s.Normal));
            c += _LightColor0.rgb * lit * glint * (0.05 * s.Specular + 0.09 * _ZxWetness);
            half rim = smoothstep(0.66, 0.82, 1.0 - facing);
            c += lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit) * rim * _RimStrength * (0.45 + 0.55 * lit);
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w;
            half upper = smoothstep(-0.38, 0.56, s.Normal.y);
            half3 sky = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            c += night * sky * ((0.088 + upper * 0.114) * s.Albedo + _RimStrength * smoothstep(0.46, 0.91, 1.0 - facing) * (0.146 + 0.59 * upper));
            return half4(c, s.Alpha);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
