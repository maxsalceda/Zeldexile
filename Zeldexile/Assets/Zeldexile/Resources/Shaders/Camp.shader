Shader "Zeldexile/Camp"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.63,0.68,0.81,1)
        _RimColor ("Rim", Color) = (1,0.86,0.51,0.07)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.115
        _Specular ("Specular", Range(0,1)) = 0.015
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface CampSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:CampVert
        #pragma target 3.0
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"

        void CampVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.xy, v.vertex.xz);
            float id = v.color.a;
            float time = _Time.y;
            if (id > 0.85)
            {
                // Hot gases accelerate upwards. The base stays attached to
                // the coals and the wind displaces the crest more than the root.
                float t = v.texcoord.y;
                float phase = v.texcoord1.x;
                float lick = time * (7.1 + 0.49 * phase) + phase * 3.4;
                float bend = t * t;
                float2 drift = _ZxWind.xy * (0.042 + _ZxWind.z * 0.079);
                float2 curl = float2(sin(lick - t * 6.1), cos(lick * 0.83 - t * 5.6));
                v.vertex.xz += drift * bend + curl * (t * 0.086);
                v.vertex.y += v.texcoord1.y * bend * (0.29 * sin(lick) + 0.10 * cos(lick * 2.8));
                o.foliage.z = phase;
            }
            else if (id > 0.47 && id < 0.65)
            {
                float weight = v.texcoord1.x * (0.38 + 0.64 * _ZxWind.z);
                float wave = time * 2.35 + v.vertex.x * 2.5 + v.vertex.z * 3.4 - v.texcoord.y * 4.4;
                v.vertex.xz += weight * (_ZxWind.xy * 0.054 + float2(sin(wave), cos(wave * 1.32)) * 0.043);
                v.vertex.y += weight * (sin(wave * 0.87) + 0.37 * sin(wave * 2.51)) * 0.052;
            }
        }

        float stitch(float d, float w)
        {
            float aa = clamp(0.6 * fwidth(d), 0.0007, 0.023);
            return 1.0 - smoothstep(w - aa, w + aa, abs(d));
        }

        float3 weave(float3 cloth, float id, float2 uv)
        {
            float3 ochre = float3(0.97,0.58,0.14);
            float3 cream = float3(1.0,0.85,0.56);
            float3 teal = float3(0.02,0.36,0.38);
            float3 night = float3(0.045,0.12,0.20);
            float u = abs(uv.x - 0.5) * 2.0;
            float edge = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
            if (id < 0.53)
            {
                // Moss-blue canvas, faded gores and two converging bands.
                float rib = abs(frac(8.0 * uv.x) - 0.5);
                cloth *= 1.10 - 0.19 * rib;
                cloth = lerp(cloth, night, smoothstep(0.67, 0.686, u));
                cloth = lerp(cloth, ochre, stitch(u - 0.67, 0.020) + stitch(u - 0.95, 0.015));
                cloth = lerp(cloth, cream, stitch(u - 0.74, 0.009));
                float diamond = abs(u - 0.84) + abs(frac(uv.y * 8.0) - 0.5) * 0.215;
                cloth = lerp(cloth, teal, stitch(diamond, 0.074));
                cloth *= 1.0 - stitch(rib - 0.5, 0.038) * 0.15;
            }
            else if (id < 0.58)
            {
                // A dawn star inside two embroidered rings on the gable.
                float2 q = float2((uv.x - 0.5) * 3.44, lerp(0.53 - 0.86*u, -0.50 + 0.079*u, uv.y));
                float2 p = abs(q);
                float r = length(p);
                float spike = max(p.x, p.y) + min(p.x, p.y) * 3.7;
                float diag = (p.x + p.y + abs(p.x - p.y) * 3.7) * 0.707;
                float sun = min(spike, diag * 1.35);
                cloth = lerp(cloth, teal, stitch(r, 0.327));
                cloth = lerp(cloth, ochre, stitch(r - 0.327, 0.014) + stitch(r - 0.269, 0.008));
                cloth = lerp(cloth, ochre, stitch(sun, 0.377));
                cloth = lerp(cloth, cream, stitch(sun, 0.244));
                cloth = lerp(cloth, night, stitch(r, 0.096));
                cloth = lerp(cloth, ochre, stitch(r, 0.064));
                float wing = abs(q.y + 0.106 + p.x * 0.15);
                float ray = abs(frac(p.x * 5.0 - wing * 2.5) - 0.5);
                float feather = smoothstep(0.39, 0.46, p.x) * (1.0 - smoothstep(1.3, 1.48, p.x));
                cloth = lerp(cloth, teal, stitch(wing, 0.23 - p.x * 0.09) * feather);
                cloth = lerp(cloth, cream, stitch(ray, 0.134) * stitch(wing, 0.18 - p.x * 0.09) * feather);
                cloth = lerp(cloth, ochre, stitch(wing, 0.012) * feather);
                float trim = 0.917 + 0.041 * sin(uv.x * 25.133 + 1.571);
                cloth = lerp(cloth, ochre, stitch(uv.y - trim, 0.009));
                cloth = lerp(cloth, cream, stitch(uv.y - 0.964, 0.011) * stitch(frac(uv.x * 76.0) - 0.5, 0.31));
            }
            else
            {
                float stripe = abs(uv.y - 0.5);
                cloth = lerp(cloth, night, smoothstep(0.31, 0.32, stripe));
                float row = abs(frac(uv.x * 7.0) - 0.5) * 0.136 + abs(stripe - 0.39);
                cloth = lerp(cloth, ochre, stitch(row, 0.045) + stitch(stripe - 0.306, 0.008));
                cloth = lerp(cloth, cream, stitch(row, 0.02) + stitch(stripe - 0.285, 0.006));
                float chevrons = abs(frac(uv.x * 4.0) - 0.5) * 0.087;
                cloth *= 1.0 - 0.098 * stitch(stripe - chevrons - 0.16, 0.019);
                cloth *= 0.93 + 0.082 * cos(uv.x * 21.0 - uv.y * 1.54);
            }
            return lerp(cloth, ochre, stitch(edge, 0.014));
        }

        void CampSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float id = IN.color.a;
            float2 uv = IN.foliage.xy;
            float2 xz = IN.foliage.zw;
            float time = _Time.y;
            float range = distance(IN.worldPos, _WorldSpaceCameraPos);
            // Clear the traveller through the hanging cloth, poles and tripod.
            // Keep most of the prop opaque and exactly the same shadow.
            #ifndef UNITY_PASS_SHADOWCASTER
            if (_ZxPlayerPos.w > 0.0 && range < 13.0)
            {
                float3 ray = _ZxPlayerPos.xyz + float3(0,1.03,0) - _WorldSpaceCameraPos;
                float3 v = IN.worldPos - _WorldSpaceCameraPos;
                float t = dot(ray,v) / max(dot(ray,ray),0.001);
                if (t > 0.0 && t < 1.0)
                {
                    float3 gap = v - ray * t;
                    gap.y = max(0.0, abs(gap.y) - (gap.y > 0.0 ? 0.30 : 0.56) * t);
                    float r = length(gap) / (0.10 + 0.90*t);
                    float reveal = 1.0 - smoothstep(0.39, 0.61, r);
                    reveal = max(reveal, 1.0 - smoothstep(0.30, 0.84, range));
                    reveal *= 1.0 - smoothstep(0.87, 1.0, t);
                    if (reveal > 0.0)
                    {
                        float4 screen = UnityWorldToClipPos(IN.worldPos);
                        float2 pixel = floor((screen.xy / screen.w * 0.5 + 0.5) * _ScreenParams.xy);
                        clip(frac(52.982 * frac(dot(pixel,float2(0.06711056,0.00583715)))) - reveal);
                    }
                }
            }
            #endif
            float detail = 1.0 - smoothstep(6.0, 27.0, range);
            float night = 1.0 - smoothstep(-0.08, 0.26, _ZxSunDir.y);
            if (id > 0.85)
            {
                float t = uv.y;
                float3 view = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float edge = 1.0 - abs(dot(normalize(IN.worldNormal), view));
                float blaze = t + 0.088 * sin(uv.x * 18.85 - t * 4.5 + xz.x + time * 6.0)
                              + edge * 0.28 + 0.06 * sin(time * 8.45 - t * 12.1 + xz.x);
                float3 c = lerp(float3(1.12,0.96,0.53), float3(1.06,0.49,0.037), smoothstep(0.15,0.60,blaze));
                o.Emission = lerp(c, float3(0.93,0.09,0.006), smoothstep(0.61,1.07,blaze));
                o.Albedo = 0;
                o.Specular = 0;
                return;
            }
            if (id > 0.65)
            {
                float pulse = 0.92 + 0.09 * sin(time * 8.5 + xz.x * 14.0);
                if (id > 0.75)
                {
                    float face = abs(dot(normalize(IN.worldNormal), normalize(_WorldSpaceCameraPos - IN.worldPos)));
                    float wick = (1.0 - smoothstep(0.014,0.137,abs(uv.y - 0.178))) * face;
                    float3 warmth = lerp(float3(0.8,0.22,0.014),float3(1.32,1.06,0.62),wick);
                    o.Emission = warmth * pulse * (0.58 + 0.53 * night);
                }
                else o.Emission = IN.color.rgb * pulse * 0.86;
                o.Albedo *= 0.36;
                return;
            }
            float3 n = normalize(IN.worldNormal);
            if (id > 0.47)
            {
                IN.color.rgb = weave(IN.color.rgb, id, uv);
                ToonSurf(IN, o);
                float thread = 1.0 - smoothstep(0.001,0.008,fwidth(uv.y));
                o.Albedo *= 0.96 + 0.054 * thread * sin(uv.x * 523.0) * sin(uv.y * 434.0);
                o.Emission = o.Albedo * 0.105 * ZxAmbientFor(n);
            }
            else if (id > 0.43)
            {
                // The blue lake, meanders and waypoints on the unrolled map.
                float2 q = uv - float2(0.62,0.39);
                float r = length(q * float2(1.4,1.0)) + sin(uv.x * 32.0) * 0.035;
                float river = uv.x - 0.59 + 0.12 * sin(uv.y * 7.0);
                o.Albedo = lerp(o.Albedo, float3(0.19,0.48,0.49), max(stitch(r,0.158),stitch(river,0.014)));
                float road = uv.y - 0.54 - 0.27 * sin(uv.x * 6.4);
                o.Albedo *= 1.0 - 0.53 * stitch(road, 0.014);
                o.Albedo = lerp(o.Albedo, float3(0.68,0.15,0.04), stitch(length(uv - float2(0.36,0.74)),0.052));
                o.Emission = o.Albedo * ZxAmbientFor(n) * 0.13;
            }
            else if (id > 0.35)
            {
                float2 p = xz + float2(0.047 * time, 0.036 * sin(time));
                float bubble = abs(ZxNoise(p * 21.0) - 0.77);
                o.Albedo += float3(0.31,0.39,0.21) * stitch(bubble,0.043);
                o.Specular += 0.19;
            }
            else if (id > 0.25)
                o.Albedo *= 0.92 + 0.16 * ZxNoise(IN.worldPos.xz * 18.3 + IN.worldPos.y * 9.1);
            else if (id > 0.15)
            {
                float3 eye = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float sky = reflect(-eye,n).y;
                float glint = 1.0 - smoothstep(0.037,0.15,abs(sky - 0.46));
                o.Albedo *= 0.74 + 0.47 * smoothstep(-0.32,0.29,sky);
                o.Emission = o.Albedo * glint * 0.38 * ZxAmbientFor(n);
                o.Specular += 0.21;
                if (id > 0.208)
                {
                    // The kettle reflects the hot fuel at its foot and a strip
                    // of sky above a worn, slightly hammered charcoal surface.
                    float grain = ZxNoise(IN.worldPos.xz * 66.0 + IN.worldPos.y * 32.0);
                    float pit = smoothstep(0.76,0.95,grain);
                    o.Albedo *= 1.0 + detail * ((grain - 0.5) * 0.18 - pit * 0.23);
                    if (id < 0.23)
                    {
                        float heat = 1.0 - smoothstep(-0.95,-0.16,sky);
                        float soot = 1.0 - smoothstep(0.56,0.71,uv.y + grain * 0.032);
                        o.Albedo *= 1.0 - soot * 0.39;
                        float3 reflectSky = float3(0.18,0.26,0.34) * smoothstep(0.01,0.39,sky);
                        o.Emission += reflectSky * ZxAmbientFor(n) * 0.44;
                        o.Emission += float3(0.44,0.112,0.014) * heat * (0.75 + 0.09 * sin(time * 5.0 + uv.x * 15.0));
                    }
                    else
                    {
                        float mark = abs(frac(uv.x * 12.45) - 0.5) + abs(uv.y - 0.862) * 13.0;
                        o.Albedo = lerp(o.Albedo, float3(1.0,0.65,0.21),stitch(mark - 0.18,0.039));
                    }
                }
            }
            else if (detail > 0.0)
            {
                float fibre = ZxNoise(uv * float2(44.0,3.2) + 0.32 * ZxNoise(uv * float2(8.0,4.4)));
                o.Albedo *= 1.0 + detail * (fibre - 0.5) * (id < 0.05 ? 0.34 : 0.15);
            }

            // Radiant warmth on the shaded side of the stones and iron,
            // including the underside of the pot even at noon.
            float hearth = 1.0 - smoothstep(0.34, 1.21, length(xz));
            float glow = hearth * (0.73 - 0.31 * n.y) * (0.90 + 0.10 * sin(time * 8.1 + xz.y * 6.0));
            o.Emission += float3(0.31,0.089,0.018) * glow * (0.63 + night * 0.43);
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
