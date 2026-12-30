Shader "Zeldexile/Camp"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.63,0.68,0.81,1)
        _RimColor ("Rim", Color) = (1,0.86,0.51,0.07)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.115
        _Specular ("Specular", Range(0,1)) = 0.015
        // 1 around a fire at the origin of the mesh; 0 for what stands elsewhere.
        _Hearth ("Hearth Warmth", Range(0,1)) = 1
        // 1 on cloth that moves by itself: its weave is laid along its UVs (metres of cloth) and goes with it.
        [Toggle] _Sewn ("Weave Follows UVs", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface CampSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:CampVert
        #pragma target 4.0
        #define ZX_FOLIAGE_SURFACE
        #define ZX_MATTER
        #include "ToonLighting.cginc"

        half _Hearth, _Sewn;
        sampler2D _ZxFruitPaint;   // the sheet of the ten fruits (FruitModels.cs)

        void CampVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.xy, v.vertex.xz);
            o.paint = float4(v.vertex.xyz, 0.0);
            float id = v.color.a;
            float time = _Time.y;
            if (id > 0.47 && id < 0.65)
            {
                float weight = v.texcoord1.x * (0.38 + 0.64 * ZxWindAt(mul(unity_ObjectToWorld, v.vertex).xz));
                float wave = time * 2.35 + v.vertex.x * 2.5 + v.vertex.z * 3.4 - v.texcoord.y * 4.4;
                v.vertex.xz += weight * (_ZxWind.xy * 0.054 + float2(sin(wave), cos(wave * 1.32)) * 0.043);
                v.vertex.y += weight * (sin(wave * 0.87) + 0.37 * sin(wave * 2.51)) * 0.052;
            }
        }

        // Finishes of Furniture and Wayside: wood, cloth and rope, metal, wicker, hay, clay and leather, stone.
        void Clothe(Input IN, inout SurfaceOutput o, float id, float range)
        {
            float reach = 1.0 - smoothstep(44.0, 62.0, range);
            UNITY_BRANCH
            if (reach <= 0.0) return;
            float3 w = IN.worldPos, n = normalize(IN.worldNormal), p = IN.paint.xyz;
            float3 on = normalize(mul((float3x3)unity_WorldToObject, n));
            ZxSkin skin;
            float soft = 0.75, deep = 0.9;
            if (id < 0.05)
            {
                skin = ZxSkinAlong(IN.foliage.xy, ZX_WOOD, 0.95, w, n);
                float cloud = ZxNoise(p.xz * 1.7 + p.y * 1.3);
                o.Albedo *= 0.90 + 0.20 * cloud;
                soft = 0.62;
            }
            else
            {
                bool cloth = id < 0.15 || id > 0.47;
                float slice = cloth ? ZX_CLOTH : id < 0.25 ? ZX_IRON : id < 0.2725 ? ZX_WICKER : id < 0.29 ? ZX_STRAW : id < 0.32 ? ZX_TILE : ZX_STONE;
                float side = cloth ? 0.42 : id < 0.25 ? 0.55 : id < 0.2725 ? 0.62 : id < 0.29 ? 0.75 : id < 0.32 ? 0.70 : 1.15;
                if (cloth && _Sewn > 0.5) skin = ZxSkinAlong(IN.foliage.xy, slice, side, w, n);
                else
                {
                skin = ZxSkinAround(p, on, slice, side);
                skin.lean = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0))) * skin.lean.x + normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0))) * skin.lean.y
                          + normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, 1))) * skin.lean.z;
                }
                if (id > 0.15 && id < 0.25) skin = ZxFaint(skin, max(o.Albedo.r, o.Albedo.b) > 0.38 ? 0.30 : 0.62);
                else if (id > 0.29 && id < 0.32) skin = ZxFaint(skin, 0.42);
                else if (id > 0.32 && id < 0.47) o.Albedo = lerp(o.Albedo, float3(0.62, 0.62, 0.48), skin.mark * 0.30);
                if (id > 0.32 && id < 0.35) { soft = 0.30; deep = 1.1; }
            }
            skin = ZxFaint(skin, reach);
            o.Alpha = lerp(1.0, soft, reach);
            ZxDress(skin, deep, o.Albedo);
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

        // A spark with four thin points, and with four short ones between them. Inside it the value is above 0 (metres).
        float spark(float2 p, float r)
        {
            float2 a = sqrt(abs(p) + 1e-6), b = sqrt(abs(float2(p.x + p.y, p.x - p.y)) * 0.7071 + 1e-6);
            float s = a.x + a.y, t = b.x + b.y;
            return max(r - s * s, r * 0.52 - t * t) * 0.5;
        }

        // What Matinta embroidered on her curtain: a moon that looks to the middle of the doorway, and stars around it.
        // uv: metres of cloth from the jamb and from the rail; it hangs in folds, 1.55 m of cloth to the metre.
        float3 needlework(float3 cloth, float2 uv, float range)
        {
            float2 p = float2(uv.x / 1.55, 1.94 - uv.y);
            float2 m = p - float2(0.385, 1.16);
            float moon = min(0.205 - length(m), length(m - float2(0.098, 0.0)) - 0.163);
            float gold = max(moon, max(spark(p - float2(0.60, 0.70), 0.085), spark(p - float2(0.66, 1.58), 0.060)));
            float pale = max(max(spark(p - float2(0.535, 1.16), 0.105), spark(p - float2(0.20, 1.52), 0.080)), spark(p - float2(0.20, 0.62), 0.070));
            float fold = Luminance(cloth) / 0.215;
            float d = max(gold, pale);
            float aa = clamp(fwidth(d) * 0.75, 0.0006, 0.02);
            float near = 1.0 - smoothstep(1.6, 5.0, range);
            // Satin stitch: threads side by side, and a darker cord around the figure.
            float thread = sin((p.x * 0.42 + p.y) * 1450.0);
            float3 silk = (gold > pale ? float3(0.93,0.66,0.21) : float3(0.88,0.86,0.80)) * fold * (1.0 + 0.13 * near * thread);
            silk *= 1.0 - 0.38 * near * (1.0 - smoothstep(0.0, 0.0035, d));
            return lerp(cloth, silk, smoothstep(-aa, aa, d));
        }

        void CampSurf(Input IN, inout SurfaceOutput o)
        {
            float id = IN.color.a;
            float2 uv = IN.foliage.xy, across = ddx(uv), down = ddy(uv);
            // 0.12 is a fruit: its paint comes from its own sheet, the colour of the vertex only shades it.
            bool fruit = abs(id - 0.12) < 0.008;
            UNITY_BRANCH
            if (fruit) IN.color = float4(IN.color.rgb * tex2Dgrad(_ZxFruitPaint, uv, across, down).rgb, 1.0);
            ToonSurf(IN, o);
            float2 xz = IN.foliage.zw;
            float time = _Time.y;
            float range = distance(IN.worldPos, _WorldSpaceCameraPos);
            float detail = 1.0 - smoothstep(6.0, 27.0, range);
            float night = 1.0 - smoothstep(-0.08, 0.26, _ZxSunDir.y);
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
                else
                {
                    // Coals: a grey crust that cracks over the heat, and a glow that wanders among them.
                    float3 p = IN.paint.xyz;
                    float2 q = float2(p.x + p.z * 0.7, p.y * 1.3 + p.z - p.x * 0.4);
                    float crust = ZxNoise(q * 31.0) * 0.62 + ZxNoise(q * 73.0 + 5.0) * 0.38;
                    float breath = ZxNoise(q * 4.2 + float2(time * 0.22, time * 0.35));
                    float hot = smoothstep(0.38, 0.84, breath * 0.75 + (1.0 - abs(crust - 0.5) * 2.0) * 0.42 - 0.10);
                    o.Emission = lerp(float3(0.115,0.022,0.010), lerp(IN.color.rgb, float3(1.0,0.46,0.10), hot * hot * 0.55), hot) * (0.68 + 0.05 * pulse);
                    o.Albedo = lerp(float3(0.15,0.135,0.13), 0.03, hot) * (0.6 + 0.8 * crust);
                    return;
                }
                o.Albedo *= 0.36;
                return;
            }
            float3 n = normalize(IN.worldNormal);
            if (id > 0.47)
            {
                // Above 0.615 the cloth is plain dyed: awnings, tents, flags.
                if (id < 0.615) IN.color.rgb = weave(IN.color.rgb, id, uv);
                else if (_Sewn > 0.5 && uv.y < 5.0) IN.color.rgb = needlework(IN.color.rgb, uv, range);
                ToonSurf(IN, o);
                Clothe(IN, o, id, range);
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
            {
                o.Albedo *= 0.94 + 0.12 * ZxNoise(IN.paint.xz * 18.3 + IN.paint.y * 9.1);
                Clothe(IN, o, id, range);
            }
            else if (id > 0.15)
            {
                Clothe(IN, o, id, range);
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
            // 0.14 is flesh: a tongue has no weave. Nor has a fruit.
            else if (!fruit && abs(id - 0.14) > 0.004) Clothe(IN, o, id, range);

            // Radiant warmth on the shaded side of the stones and iron,
            // including the underside of the pot even at noon.
            float hearth = _Hearth * (1.0 - smoothstep(0.34, 1.21, length(xz)));
            float glow = hearth * (0.73 - 0.31 * n.y) * (0.90 + 0.10 * sin(time * 8.1 + xz.y * 6.0));
            o.Emission += float3(0.31,0.089,0.018) * glow * (0.63 + night * 0.43);
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
