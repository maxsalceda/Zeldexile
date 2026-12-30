// The hide of the Ipupiara, out of the sea and out of the sand. The two-tone light of the other creatures (Goblin.shader),
// with what a body of nine metres needs seen from close: the relief baked from the sculpture, the water that runs off it
// (_Wet), the sand it brings up with it (_Sand) and eyes that burn (alpha of the albedo = iris).
Shader "Zeldexile/Ipupiara"
{
    Properties
    {
        _MainTex ("Albedo (A: iris)", 2D) = "white" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _ShadowTint ("Shadow Tint", Color) = (0.62,0.62,0.76,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.04
        _BandSoftness ("Band Softness", Range(0.001,0.4)) = 0.11
        _Relief ("Relief in the light", Range(0,1)) = 0.85
        _RimStrength ("Rim Strength", Range(0,1)) = 0.24
        _OutlineColor ("Outline Color", Color) = (0.035,0.04,0.075,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.014
        _OutlineMinPx ("Outline Min (px)", Range(0,4)) = 1.0
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 4.6
        _Glow ("Eye Glow", Range(0,6)) = 0.8
        _Wet ("Wet", Range(0,1)) = 0
        _Sand ("Sand on it", Range(0,1)) = 0
        _Hurt ("Hurt", Range(0,1)) = 0
        _Frost ("Frost", Range(0,1)) = 0
        _Burn ("Burn", Range(0,1)) = 0
        _Dissolve ("Turned to sand", Range(0,1)) = 0
        _Floor ("Ground it lies on", Vector) = (0,0,0,0)
    }

    CGINCLUDE
    #include "Atmosphere.cginc"
    float _Dissolve;
    float4 _Floor;  // the ground it lies on: height = x * X + y * Z + z

    float ZxOver(float3 world) { return world.y - dot(float3(world.xz, 1.0), _Floor.xyz); }

    // Dead, it is a castle of sand: the hide turns first, in patches (0 to 1).
    float ZxTurned(float2 uv) { return smoothstep(0.0, 0.10, _Dissolve - ZxNoise(uv * 23.0) * 0.13 - ZxNoise(uv * 90.0) * 0.05); }

    // Then it gives way, here before there, slides outwards and sinks into the beach.
    float ZxFall(float2 at)
    {
        float start = 0.16 + 0.20 * ZxNoise(at * 0.70);
        return smoothstep(start, start + 0.66, _Dissolve);
    }

    void ZxSlump(inout float3 world, inout float3 normal)
    {
        float fall = ZxFall(world.xz), high = max(ZxOver(world), 0.0);
        world.xz += normal.xz * (0.42 * fall * saturate(high));
        world.y = dot(float3(world.xz, 1.0), _Floor.xyz) + high * (1.0 - fall) * (1.0 - 0.35 * fall) - 0.55 * fall * fall * fall;
        normal = normalize(float3(normal.x * (1.0 - 0.8 * fall), normal.y + 0.25 * fall, normal.z * (1.0 - 0.8 * fall)) + float3(0, 1e-3, 0));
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
                if (_Dissolve > 0)
                {
                    float3 out_ = UnityObjectToWorldNormal(v.normal);
                    ZxSlump(o.world, out_);
                    v.vertex.xyz = mul(unity_WorldToObject, float4(o.world, 1)).xyz;
                }

                o.uv = v.texcoord.xy;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + 0.0035 / max(length(view), 1e-3)), 1));
                float3 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 side = n.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(side);
                side = reach > 1e-6 ? side / reach : float2(0, 0);
                float px = _OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w;
                px = clamp(px, _OutlineMinPx * ZxFiner() * saturate(px * 2.4 - 0.12), _OutlineMaxPx * _ScreenParams.y / 1080.0);
                // The red of the vertex is the line each part asks for: fine on the teeth and round the eyes.
                px *= v.color.r * lerp(1.22, 0.70, saturate(UnityObjectToWorldNormal(v.normal).y * 0.5 + 0.5));
                px *= 1.0 - smoothstep(0.02, 0.20, _Dissolve);
                pos.xy += side * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(0.24 - _Dissolve);
                float3 albedo = tex2Dlod(_MainTex, float4(i.uv, 0, 5)).rgb;
                float3 tone = lerp(_OutlineColor.rgb, albedo * albedo * 0.30 * ZxAmbient(), 0.45);
                if (_Dissolve > 0) tone = lerp(tone, float3(0.50, 0.42, 0.30) * ZxAmbient(), ZxTurned(i.uv));
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface Surf Beast fullforwardshadows addshadow noambient nofog nometa vertex:Slump finalcolor:Final
        #pragma target 3.5

        sampler2D _MainTex, _BumpMap;
        fixed4 _ShadowTint;
        half _BandSoftness, _BandOffset, _Relief, _RimStrength, _Glow, _Wet, _Sand, _Hurt, _Frost, _Burn;
        static half zxWet = 0;       // water on this pixel
        static half3 zxSmooth = 0;   // the hide without its relief

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void Slump (inout appdata_full v)
        {
            if (_Dissolve <= 0) return;
            float3 world = mul(unity_ObjectToWorld, v.vertex).xyz, normal = UnityObjectToWorldNormal(v.normal);
            ZxSlump(world, normal);
            v.vertex.xyz = mul(unity_WorldToObject, float4(world, 1)).xyz;
            v.normal = normalize(mul((float3x3)unity_WorldToObject, normal));
        }

        void Surf (Input IN, inout SurfaceOutput o)
        {
            float4 paint = tex2D(_MainTex, IN.uv_MainTex);
            float3 albedo = paint.rgb;
            float iris = smoothstep(0.35, 0.75, paint.a);
            float3 relief = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            float3 plain = WorldNormalVector(IN, float3(0, 0, 1));
            float turned = _Dissolve > 0 ? ZxTurned(IN.uv_MainTex) : 0.0;
            iris *= 1.0 - turned;
            relief = normalize(lerp(float3(0, 0, 1), relief, _Relief * (1.0 - 0.75 * turned)));
            float3 normal = WorldNormalVector(IN, relief);
            zxSmooth = plain;
            float up = saturate(normal.y), cleft = saturate((1.0 - relief.z) * 3.2);
            float luma = dot(albedo, float3(0.30, 0.59, 0.11));

            // Sand clings where it can lie, in the folds first, and lets go in patches.
            float grain = ZxNoise(IN.uv_MainTex * 420.0);
            float cling = 0.26 + 0.40 * smoothstep(-0.10, 0.90, normal.y) + 0.42 * cleft + (ZxNoise(IN.uv_MainTex * 21.0) - 0.5) * 0.95 + (ZxNoise(IN.uv_MainTex * 104.0) - 0.5) * 0.45 + (grain - 0.5) * 0.40;
            float bare = lerp(1.32, 0.53, _Sand);
            float sand = smoothstep(bare - 0.05, bare + 0.16, cling) * (1.0 - iris) * step(0.001, _Sand);

            ZxEnter(IN.worldPos);
            // Water runs down it: it leaves the backs first and stays longest in the folds and below.
            float left = _Wet * 1.5 - 0.5 * ZxNoise(IN.uv_MainTex * 19.0) + 0.25 * cleft - 0.2 * up;
            float wet = max(saturate(left), _ZxWetness * (1.0 - zxRoom) * (0.4 + 0.6 * up)) * (1.0 - sand);
            albedo *= lerp(1.0, 0.72, wet);
            // The hide drinks the light when dry: a little more colour in the dark parts.
            albedo = lerp(luma, albedo, 1.08);

            float3 dune = float3(0.86, 0.76, 0.57) * (0.80 + 0.30 * grain) * lerp(0.80, 1.0, saturate(1.0 - _Wet));
            albedo = lerp(albedo, dune, sand * 0.86);
            albedo = lerp(albedo, float3(0.62, 0.82, 0.95) * (0.45 + luma), _Frost * (0.62 + 0.30 * up));

            float night = 1.0 - _ZxSunDir.w;
            o.Emission = paint.rgb * float3(1.15, 0.90, 0.55) * iris * _Glow * (0.55 + 1.05 * night) * (1.0 - _Frost);
            o.Emission += float3(1.0, 0.34, 0.06) * _Burn * (0.20 + 0.55 * ZxNoise(IN.uv_MainTex * 38.0 + float2(0, -_Time.y * 5.0)));
            if (_Dissolve > 0)
            {
                // At the ground it is frayed: grains among grains.
                clip(ZxOver(IN.worldPos) - 0.14 * grain * saturate(_Dissolve * 3.0 - 0.9) + 0.02);
                // What stands thin runs away grain by grain.
                clip(0.30 * ZxNoise(IN.uv_MainTex * 55.0) + 0.70 * ZxNoise(IN.uv_MainTex * 260.0) + 0.02 - 1.05 * smoothstep(0.50, 1.0, ZxFall(IN.worldPos.xz)) * saturate(0.45 + 0.55 * (1.0 - abs(plain.y))));
                albedo = lerp(albedo, float3(0.95, 0.85, 0.65) * (0.88 + 0.16 * grain) * (0.93 + 0.14 * ZxNoise(IN.uv_MainTex * 60.0)), turned);
                sand = max(sand, turned);
                wet *= 1.0 - turned;
            }

            o.Emission += _Hurt * float3(1.0, 0.86, 0.70) * 0.45;
            zxWet = wet;
            o.Normal = relief;
            o.Albedo = albedo;
            o.Specular = 1.0 - sand;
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

        half4 LightingBeast (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            // The big shapes decide where the shade falls; the relief cuts its edge and works inside both tones.
            half body = dot(zxSmooth, lightDir), fine = dot(s.Normal, lightDir), ndl = lerp(body, fine, 0.62);
            half band = smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl);
            half cut = clamp(fine - body, -0.55, 0.55);
        #ifdef UNITY_PASS_FORWARDADD
            return half4(s.Albedo * _LightColor0.rgb * band * atten * (1.0 + 0.6 * cut), s.Alpha);
        #else
            half lit = band * smoothstep(0.4, 0.6, atten) * s.Gloss;
            half3 shade = s.Albedo * _ShadowTint.rgb * ZxAmbientFor(s.Normal) * (1.0 + 0.35 * cut);
            half3 sun = s.Albedo * _LightColor0.rgb * (0.88 + 0.17 * saturate(ndl) + 0.42 * cut);
            half3 c = lerp(shade, sun, lit);
            half3 view = normalize(viewDir), h = normalize(lightDir + view);
            half facing = saturate(dot(view, s.Normal)), away = 1.0 - facing;
            // Dry hide has a dull sheen, wet hide a hard one that breaks on every scale; and wet it mirrors the sky.
            half shine = dot(h, s.Normal);
            c += _LightColor0.rgb * lit * s.Specular * (smoothstep(0.88, 0.99, shine) * 0.035 + zxWet * (smoothstep(0.978, 0.994, shine) * 0.26 + smoothstep(0.86, 0.99, shine) * 0.04));
            c += lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(s.Normal.y)) * ZxAmbient() * zxWet * (0.02 + 0.26 * away * away * away) * smoothstep(-0.2, 0.5, s.Normal.y);
            half rim = smoothstep(0.62, 0.84, away);
            c += lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit) * rim * _RimStrength * (0.45 + 0.55 * lit);
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w, upper = smoothstep(-0.38, 0.56, s.Normal.y);
            half3 sky = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            c += night * sky * ((0.088 + upper * 0.114) * s.Albedo + _RimStrength * smoothstep(0.46, 0.91, away) * (0.146 + 0.59 * upper + 0.35 * zxWet));
            return half4(c, s.Alpha);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
