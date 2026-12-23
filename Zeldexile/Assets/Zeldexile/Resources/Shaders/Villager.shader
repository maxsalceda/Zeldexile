// People of the valley: the painted two-tone look of the hero and the creatures. The alpha of the albedo is a mask,
// not transparency: 1 is the painting as it is, 0.5 the eyelid and 0 the lashes of the closed eye, shown while
// _Blink is on; only the meshes for far away use it. Up close the eyes are drawn here, over the second UV (the place on
// the face seen from the front, in decimetres from between the eyes), so that they look around and the lids travel; the
// third UV marks the inside of the mouth, which the shapes of the mesh open. Tools/Moradores/mor_rosto_vivo.py paints
// the same eyes and writes the numbers. _Dye recolours the teal cloth, so neighbours that share a body dress differently.
Shader "Zeldexile/Villager"
{
    Properties
    {
        _MainTex ("Albedo (A: eyelids)", 2D) = "white" {}
        _Dye ("Cloth Dye (A: amount)", Color) = (1,1,1,0)
        _Lid ("Eyelid", Color) = (0.6,0.4,0.3,1)
        _Blink ("Blink", Range(0,1)) = 0
        _EyeL ("Eye L (centre, half size)", Vector) = (-0.35,0,0.14,0.08)
        _EyeR ("Eye R (centre, half size)", Vector) = (0.35,0,0.14,0.08)
        _Iris ("Iris (A: radius, dm)", Vector) = (0.3,0.17,0.08,0.08)
        _Lash ("Lash (thickness), Tooth Gap (centre, half width)", Vector) = (0.25,0,0,0)
        _Look ("Gaze (dm)", Vector) = (0,0,0,0)
        _Lids ("Lids (upper L R, lower L R)", Vector) = (0,0,0,0)
        _Mouth ("Mouth (centre, half width, opening, dm)", Vector) = (0,0.35,0,0)
        _ShadowTint ("Shadow Tint", Color) = (0.68,0.61,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.10
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.085
        _RimStrength ("Rim Strength", Range(0,1)) = 0.17
        _OutlineColor ("Outline Color", Color) = (0.075,0.050,0.055,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.0052
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 2.6
    }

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
            #include "Atmosphere.cginc"

            sampler2D _MainTex;
            fixed4 _OutlineColor;
            float _OutlineWidth, _OutlineMaxPx;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float inside : TEXCOORD2;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.texcoord.xy;
                o.inside = v.texcoord2.x;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + 0.004 / max(length(view), 1e-3)), 1));
                float3 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 side = n.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(side);
                side = reach > 1e-6 ? side / reach : float2(0, 0);
                float px = _OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w;
                // Far away the line thins out with the body instead of turning it black.
                px = min(px, _OutlineMaxPx * _ScreenParams.y / 1080.0) * saturate(px * 1.7 - 0.25);
                px *= lerp(1.16, 0.74, saturate(UnityObjectToWorldNormal(v.normal).y * 0.5 + 0.5));
                pos.xy += side * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // No ink inside the mouth.
                clip(0.02 - i.inside);
                float3 albedo = tex2Dlod(_MainTex, float4(i.uv, 0, 3)).rgb;
                float3 tone = lerp(_OutlineColor.rgb, albedo * albedo * 0.34, 0.55) * ZxAmbient();
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface Surf Person fullforwardshadows noambient nofog nometa finalcolor:Final
        #pragma target 3.0
        #include "Atmosphere.cginc"

        sampler2D _MainTex;
        fixed4 _Dye, _Lid, _ShadowTint;
        half _BandSoftness, _BandOffset, _RimStrength, _Blink;
        float4 _EyeL, _EyeR, _Iris, _Lash, _Look, _Lids, _Mouth;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_MainTex;
            float2 uv3_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        // One eye: white, iris that turns, pupil, light, both lids and the lashes that travel with the upper one.
        float3 EyeInk (float3 skin, float2 p, float2 grain)
        {
            bool right = p.x > (_EyeL.x + _EyeR.x) * 0.5;
            float4 eye = right ? _EyeR : _EyeL;
            float2 d = p - eye.xy;
            float t = d.x / eye.z * (right ? -1.0 : 1.0), y = d.y / eye.w;
            float upper = right ? _Lids.y : _Lids.x, lower = right ? _Lids.w : _Lids.z;
            float aa = max(grain.y / eye.w, 0.02), side = max(grain.x / eye.z, 0.02);
            float arc = saturate(1.0 - t * t);
            float top = 0.98 * pow(arc, 0.60) - 0.10 * t, rest = -0.92 * pow(arc, 0.80) - 0.10 * t;
            float low = lerp(rest, top, lower), edge = lerp(top, low, upper);
            float within = smoothstep(1.0 + side, 1.0 - side, abs(t));

            // Lids are skin; the painted lashes above give way as soon as the real ones leave them.
            float thick = _Lash.x * lerp(0.55, 1.0, smoothstep(0.7, -0.6, t));
            // A little wider than the eye and fading out, or the painted rim would frame the closed lid.
            float lid = smoothstep(1.20 + side, 1.02, abs(t)) * smoothstep(rest - 0.55 - aa, rest - 0.10, y) * smoothstep(top + thick + 0.42 + aa, top + thick + 0.12, y);
            lid *= y > edge ? saturate(upper * 5.0) : y < low ? saturate(lower * 8.0) : 1.0;
            float3 cover = _Lid.rgb * (1.0 - 0.16 * smoothstep(0.55, 0.0, y - edge) * step(edge, y));
            // The lower one is cheek, lighter than the lid.
            cover = y < low ? _Lid.rgb * float3(1.02, 1.07, 1.08) : cover;
            float3 c = lerp(skin, cover, lid);

            float open = within * smoothstep(-aa, aa, edge - y) * smoothstep(-aa, aa, y - low);
            float3 ball = float3(0.90, 0.87, 0.83) * (1.0 - 0.34 * smoothstep(0.55, -0.05, edge - y)) * (1.0 - 0.12 * abs(t));
            float2 i = float2(d.x - _Look.x, d.y - 0.04 * eye.w - _Look.y) / _Iris.a;
            float r = length(i), soft = max(grain.y / _Iris.a, 0.06);
            float disc = smoothstep(1.0 + soft * 0.5, 0.92 - soft * 0.5, r);
            float3 iris = _Iris.rgb * lerp(0.62, 1.47, smoothstep(0.45, -0.80, i.y)) * (1.0 - 0.55 * smoothstep(0.70, 0.98, r));
            ball = lerp(ball, iris, disc);
            ball = lerp(ball, float3(0.04, 0.025, 0.025), smoothstep(0.44 + soft, 0.44 - soft, r));
            ball *= 1.0 - 0.30 * smoothstep(0.45, -0.05, edge - y) * disc;
            // The light stays with the lamp while the eye turns.
            float2 h = i + _Look.xy / _Iris.a * 0.45 - float2(-0.32, 0.40);
            ball = lerp(ball, float3(0.98, 0.97, 0.95), smoothstep(0.215 + soft, 0.215 - soft, length(h)));
            c = lerp(c, ball, open);

            float lash = smoothstep(thick * 0.5 + aa, thick * 0.5 - aa, abs(y - edge - thick * 0.5)) * smoothstep(1.05, 0.92, t) * smoothstep(-1.06, -0.98, t);
            c = lerp(c, float3(0.085, 0.05, 0.045), 0.92 * lash * saturate(upper * 5.0));
            c *= 1.0 - 0.38 * smoothstep(0.13, 0.02, abs(y - low + 0.03)) * smoothstep(1.02, 0.8, abs(t)) * saturate(lower * 8.0);
            return c;
        }

        // Teeth under the upper lip, the tongue over the lower one, dark in between; closed, it is the line of the lips.
        float3 MouthInk (float x, float depth)
        {
            float across = (x - _Mouth.x) / _Mouth.y, height = _Mouth.z * pow(saturate(1.0 - across * across), 1.1);
            float3 c = lerp(float3(0.27, 0.075, 0.07), float3(0.12, 0.03, 0.035), smoothstep(0.5, 0.15, abs(depth - 0.5)));
            float tooth = min(0.60, 0.050 / max(height, 0.001));
            float teeth = smoothstep(0.022, 0.050, height) * smoothstep(tooth + 0.05, tooth - 0.05, depth);
            teeth *= 1.0 - smoothstep(_Lash.w + 0.02, _Lash.w - 0.02, abs(across - _Lash.z)) * step(0.001, _Lash.w);
            c = lerp(c, float3(0.93, 0.90, 0.85) * (1.0 - 0.45 * across * across), teeth);
            float tongue = smoothstep(0.050, 0.095, height) * smoothstep(0.62, 0.76, depth + 0.10 * (1.0 - 4.0 * across * across));
            return lerp(c, float3(0.68, 0.29, 0.28), tongue);
        }

        void Surf (Input IN, inout SurfaceOutput o)
        {
            float4 paint = tex2D(_MainTex, IN.uv_MainTex);
            float3 albedo = paint.rgb;
            // Only the teal cloth has more green and blue than red.
            float luma = dot(albedo, float3(0.30, 0.59, 0.11));
            float teal = smoothstep(0.035, 0.10, min(albedo.g, albedo.b) - albedo.r) * _Dye.a;
            albedo = lerp(albedo, _Dye.rgb * saturate(luma * 2.9), teal);
            // From far away the open eye is one texture and the closed one another, so nothing has to move.
            float2 place = IN.uv2_MainTex, grain = fwidth(place);
            float near = step(abs(place.y), 5.0);
            float lid = saturate((1.0 - paint.a) * 2.0) * _Blink * (1.0 - near), lash = saturate((0.5 - paint.a) * 2.0) * _Blink * (1.0 - near);
            albedo = lerp(albedo, _Lid.rgb, lid);
            albedo = lerp(albedo, float3(0.10, 0.055, 0.05), lash);
            float brim = max(fwidth(IN.uv3_MainTex.x), 0.02);
            UNITY_BRANCH
            if (near > 0.5)
            {
                if (abs(place.y - _EyeL.y) < _EyeL.w * 2.2) albedo = EyeInk(albedo, place, grain);
                albedo = lerp(albedo, MouthInk(place.x, IN.uv3_MainTex.y), smoothstep(0.5 - brim, 0.5 + brim, IN.uv3_MainTex.x));
            }
            ZxEnter(IN.worldPos);
            albedo *= lerp(1.0, 0.74, _ZxWetness * (1.0 - zxRoom) * (0.4 + 0.6 * saturate(IN.worldNormal.y)));
            // Warm, reddish paint: skin, which lets some light through where the shade begins.
            o.Specular = smoothstep(0.08, 0.20, albedo.r - albedo.b) * smoothstep(0.02, 0.10, albedo.r - albedo.g);
            o.Albedo = albedo;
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

        half4 LightingPerson (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            // Faces and hands turn into the shade slowly and warmly: a hard line across a cheek reads as a stain.
            half skin = s.Specular;
            half soft = _BandSoftness + 0.20 * skin, middle = _BandOffset + 0.02 * skin;
            half band = smoothstep(middle - soft, middle + soft, ndl);
        #ifdef UNITY_PASS_FORWARDADD
            return half4(s.Albedo * _LightColor0.rgb * band * atten, s.Alpha);
        #else
            // What a hat, a lock of hair or the chin casts on skin is a veil, not a cut-out.
            half cast = lerp(smoothstep(0.4, 0.6, atten), 0.50 + 0.50 * smoothstep(0.08, 0.92, atten), skin * 0.9);
            half lit = band * cast * s.Gloss;
            half3 shade = s.Albedo * lerp(_ShadowTint.rgb, half3(0.84, 0.68, 0.68), skin * 0.75) * ZxAmbientFor(s.Normal);
            half3 sun = s.Albedo * _LightColor0.rgb * (0.90 + 0.13 * saturate(ndl));
            half3 c = lerp(shade, sun, lit);
            half seam = (1.0 - smoothstep(0.0, 0.18, abs(ndl - _BandOffset))) * cast * s.Gloss;
            c += s.Albedo * _LightColor0.rgb * half3(0.13, 0.030, 0.0) * seam * s.Specular;
            half facing = saturate(dot(normalize(viewDir), s.Normal));
            half rim = smoothstep(0.66, 0.84, 1.0 - facing);
            c += lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit) * rim * _RimStrength * (0.30 + 0.55 * lit) * (0.35 + s.Albedo);
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w;
            half upper = smoothstep(-0.38, 0.56, s.Normal.y);
            half3 sky = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            c += night * sky * ((0.085 + upper * 0.11) * s.Albedo + _RimStrength * smoothstep(0.50, 0.92, 1.0 - facing) * (0.12 + 0.45 * upper));
            return half4(c, s.Alpha);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
