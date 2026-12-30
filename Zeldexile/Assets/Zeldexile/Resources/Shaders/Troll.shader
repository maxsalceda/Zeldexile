// The creature look of Goblin.shader for a body that lives under the rock. Under the sky it is that look, line by line.
// In the cave nothing of the sky gets in, neither its tints nor the light of the moon, just as none reaches the rock. And
// the baked light, which has no direction of its own, falls on the body from two sides: the fires from _CaveWarm, the
// crystals and the mouths from _CaveCold (CaveWorld.Lean), each ending in the cut edge the sun has outside.
Shader "Zeldexile/Troll"
{
    Properties
    {
        _MainTex ("Albedo (A: mask)", 2D) = "white" {}
        _SkinTint ("Skin Tint (A: amount)", Color) = (1,1,1,0)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.60,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.06
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.075
        _RimStrength ("Rim Strength", Range(0,1)) = 0.20
        _Straw ("What is not hide is straw", Range(0,1)) = 0
        _Hips ("Middle of the body, w the floor it stands on", Vector) = (0,0,0,0)
        _Seat ("Sitting: towards its back, the length is how much", Vector) = (0,0,0,0)
        _KeepGrey ("Grey hide stays grey in a cold light", Range(0,1)) = 0
        _OutlineColor ("Outline Color", Color) = (0.075,0.045,0.05,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.0078
        _OutlineMinPx ("Outline Min (px)", Range(0,4)) = 1.0
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 4.2
        _Glow ("Eye Glow", Range(0,4)) = 0.55
        _Hurt ("Hurt", Range(0,1)) = 0
        _Frost ("Frost", Range(0,1)) = 0
        _Burn ("Burn", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
        // Where each light of the cave falls from (world); the length is how much of it comes from that side.
        _CaveWarm ("Fires fall from", Vector) = (0,0,0,0)
        _CaveCold ("Crystals and mouths fall from", Vector) = (0,0,0,0)
    }

    CGINCLUDE
    #include "Atmosphere.cginc"
    float _Dissolve;
    float4 _Hips, _Seat;

    // Sitting, the weight spreads the seat and the straw over the floor behind it instead of ending in a stump.
    float3 ZxSit(float3 at)
    {
        float much = length(_Seat.xz);
        if (much < 0.01) return at;
        float2 out2 = at.xz - _Hips.xz;
        float far = length(out2);
        float low = 1.0 - smoothstep(0.04, 0.25, at.y - _Hips.w);
        float behind = smoothstep(-0.26, 0.12, dot(out2, _Seat.xz / much));
        float mine = 1.0 - smoothstep(0.44, 0.60, far);
        at.xz += out2 / max(far, 0.24) * (0.045 * low * behind * mine * much);
        // And the hem comes down to the floor at the sides too.
        float high = saturate((at.y - _Hips.w) / 0.24);
        at.y -= (high - pow(high, 1.9)) * 0.24 * behind * mine * much;
        return at;
    }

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
                o.world = ZxSit(mul(unity_ObjectToWorld, v.vertex).xyz);
                v.vertex.xyz = mul(unity_WorldToObject, float4(o.world, 1)).xyz;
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
                ZxEnter(i.world);
                float3 tone = lerp(_OutlineColor.rgb, albedo * albedo * 0.30 * lerp(ZxAmbient(), min(zxRoomLight, 1.0), zxRoom), 0.45);
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface Surf Troll fullforwardshadows addshadow vertex:Sit noambient nofog nometa finalcolor:Final
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _SkinTint, _ShadowTint;
        half _BandSoftness, _BandOffset, _RimStrength, _Straw, _KeepGrey, _Glow, _Hurt, _Frost, _Burn;
        float4 _CaveWarm, _CaveCold;
        static float3 zxWarm = 0; // the part of zxRoomLight that the fires give
        static float3 zxFrom = 0; // from the hips to this point

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        void Sit (inout appdata_full v)
        {
            v.vertex.xyz = mul(unity_WorldToObject, float4(ZxSit(mul(unity_ObjectToWorld, v.vertex).xyz), 1)).xyz;
        }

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
            zxFrom = IN.worldPos - _Hips.xyz;
            UNITY_BRANCH
            if (zxRoom > 0.0)
            {
                // The same term, with the same flicker, that ZxCaveGlow adds for the torches.
                float4 baked = tex3Dlod(_ZxCaveLight, float4((IN.worldPos - _ZxCaveMin.xyz) / _ZxCaveSize.xyz, 0));
                float torch = baked.g / max(baked.a, 0.05), t = _Time.y;
                float flame = 0.93 + 0.045 * sin(t * 7.3 + IN.worldPos.x * 0.31 + IN.worldPos.z * 0.17) + 0.035 * sin(t * 12.7 + IN.worldPos.x * 0.23 - IN.worldPos.z * 0.41);
                zxWarm = min(zxRoomLight, torch * torch * 2.0 * flame * float3(1.30, 0.86, 0.50) * 1.12);
            }
            albedo *= lerp(1.0, 0.70, _ZxWetness * (1.0 - zxRoom) * (0.4 + 0.6 * up));

            // Eyes and veins carry their own light: a hint by day, a lantern at night.
            float night = 1.0 - _ZxSunDir.w;
            o.Emission = paint.rgb * glow * _Glow * (0.35 + 1.25 * night) * (1.0 - 0.45 * saturate(dot(zxWarm, float3(0.30, 0.59, 0.11)))) * (1.0 - _Frost);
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

        // One of the two lights of the cave on a surface: what is turned to it takes all of it, in the true color of the
        // hide; what is turned away takes part of it, in the tint of the shade. With no side to fall from, it is all shade.
        half3 Turned(half towards, half offset, half from)
        {
            half band = smoothstep(offset - _BandSoftness, offset + _BandSoftness, towards);
            return lerp(_ShadowTint.rgb, lerp(_ShadowTint.rgb * 0.70, 1.02, band), from);
        }

        // Grey hide on the side of the crystals would pass for blue hide, whatever the rest of the place looks like: past a
        // hint of the cold, the blue is held back.
        half3 HeldGrey(half3 c)
        {
            half l = dot(c, half3(0.30, 0.59, 0.11)), over = max(0.0, c.b - c.r * 1.05);
            return lerp(c, l * half3(1.04, 1.0, 0.98), 0.8 * over / (over + 0.112 * l + 1e-4));
        }

        half3 UnderRock (SurfaceOutput s, half3 view, half facing)
        {
            half warmFrom = length(_CaveWarm.xyz), coldFrom = length(_CaveCold.xyz);
            half3 toWarm = _CaveWarm.xyz / max(warmFrom, 1e-3), toCold = _CaveCold.xyz / max(coldFrom, 1e-3);
            half warm = dot(s.Normal, toWarm), cold = dot(s.Normal, toCold);
            half3 fires = zxWarm, rest = max(0.0, zxRoomLight - zxWarm);
            // The skirt, thin and flat, would shine behind the body, where the body stands between it and the fire.
            half straw = _Straw * (1.0 - s.Specular);
            fires *= 1.0 - 0.62 * straw * warmFrom * smoothstep(0.05, 0.22, -dot(zxFrom, toWarm)) * smoothstep(0.30, 0.10, zxFrom.y);
            // On its feet, the whole body is between them and the light that falls from above.
            half under = 0.85 * smoothstep(0.46, 0.20, zxFrom.y + _Hips.y - _Hips.w) * smoothstep(0.5, 0.9, _Hips.y - _Hips.w);
            half3 light = fires * lerp(1.0, half3(1.16, 1.02, 0.80), s.Specular) * Turned(warm, _BandOffset, warmFrom) + rest * lerp(Turned(cold, -0.06, coldFrom), _ShadowTint.rgb * 0.70, under);
            // With a fire behind it the side one sees still takes what the rock around gives back.
            half given = dot(light, half3(0.30, 0.59, 0.11));
            light *= 1.0 + 0.85 * max(0.0, 0.72 - given) / max(given, 0.16);
            // Under a strong color of light the hide keeps some of its own, and beside a torch it keeps its drawing: past
            // full light it grows brighter slowly.
            light = lerp(light, dot(light, half3(0.30, 0.59, 0.11)), lerp(0.24, 0.08, saturate(2.0 * dot(fires, 1.0) / max(dot(fires + rest, 1.0), 0.01) - 0.8)));
            half most = max(light.r, max(light.g, light.b));
            light *= most > 0.95 ? (0.95 + (most - 0.95) * 0.40) / most : 1.0;
            half3 c = s.Albedo * light * lerp(0.88, 1.06, s.Normal.y * 0.5 + 0.5);
            c = lerp(c, HeldGrey(c), _KeepGrey * s.Specular);
            // The edge takes the color of whatever burns or shines on that side, most of all with it behind the body. The
            // hide keeps its own color by a fire, so it is this edge that says how near the fire is.
            // Straw lies in thin flat strips: seen edge on, a whole strip would light up like a sheet of paper.
            half rim = smoothstep(0.66, 0.82, 1.0 - facing) * _RimStrength * (1.0 - 0.75 * straw);
            c += min(fires, 1.1) * rim * warmFrom * smoothstep(-0.35, 0.15, warm) * lerp(1.15, 2.3, saturate(-dot(view, toWarm)));
            c += min(rest, 1.1) * rim * coldFrom * smoothstep(-0.35, 0.15, cold) * lerp(0.55, 1.6, saturate(-dot(view, toCold)));
            return c;
        }

        half4 LightingTroll (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half band = smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl);
        #ifdef UNITY_PASS_FORWARDADD
            // What a torch gives under the rock is already in the baked light: its lamp only livens it.
            return half4(s.Albedo * _LightColor0.rgb * band * atten * lerp(1.0, 0.40, zxRoom), s.Alpha);
        #else
            half3 view = normalize(viewDir);
            half open = 1.0 - zxRoom, facing = saturate(dot(view, s.Normal));
            half lit = band * smoothstep(0.46, 0.54, atten) * s.Gloss;
            half3 shade = s.Albedo * _ShadowTint.rgb * ZxAmbientFor(s.Normal);
            UNITY_BRANCH
            if (zxRoom > 0.0) shade = lerp(shade, UnderRock(s, view, facing), zxRoom);
            half3 sun = s.Albedo * _LightColor0.rgb * (0.90 + 0.15 * saturate(ndl));
            half3 c = lerp(shade, sun, lit);
            // Blood under thin skin: the line between light and shade turns warm.
            half seam = (1.0 - smoothstep(0.085, 0.115, abs(ndl - _BandOffset))) * smoothstep(0.46, 0.54, atten) * s.Gloss;
            c += s.Albedo * _LightColor0.rgb * half3(0.15, 0.035, 0.0) * seam * s.Specular * (1.0 - 0.8 * _SkinTint.a);
            half3 h = normalize(lightDir + view);
            half glint = smoothstep(0.955, 0.985, dot(h, s.Normal));
            c += _LightColor0.rgb * lit * glint * (0.05 * s.Specular + 0.09 * _ZxWetness);
            half rim = smoothstep(0.66, 0.82, 1.0 - facing);
            c += lerp(_ZxSkyHorizon.rgb * ZxAmbient() * open, _LightColor0.rgb, lit) * rim * _RimStrength * (0.45 + 0.55 * lit);
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w * open;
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
