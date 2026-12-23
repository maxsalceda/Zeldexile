// Rock of the cave under the northeastern mesa. The light of the day, the torches and the crystals comes baked in the
// vertices (Tools/Caverna); the sun itself still falls through the mouth and the well.
Shader "Zeldexile/Cave"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _RockLight ("Rock Light", Color) = (0.80,0.79,0.76,1)
        _RockDark ("Rock Dark", Color) = (0.55,0.57,0.60,1)
        _ShadowTint ("Shadow Tint", Color) = (0.58,0.64,0.86,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.6)) = 0.32
        _Specular ("Specular", Range(0,1)) = 0
        _Water ("Water level (world)", Float) = 0
        // 1 for what stands in the cave without baked light of its own: props lit by the grid.
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface CaveSurf Cave vertex:CaveVert fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 4.0
        #define ZX_MATTER
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"
        #include "Limestone.cginc"
        #include "Meadow.cginc"
        static float zxOutside = 0; // the lips stand in the open air, dressed and lit like the cliffs around them

        float _Water;

        void CaveVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.foliage = v.texcoord.x;
            o.paint = v.texcoord.x > 0.0 ? v.texcoord1 : 0;
        }

        half4 LightingCave(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half4 open = zxOutside > 0.0 ? LightingToon(s, lightDir, viewDir, atten) : 0;
            half3 face = s.Normal;
            s.Normal = normalize(face + zxLean);
            half ndl = dot(s.Normal, lightDir);
            half cut = 1.0 + 0.9 * clamp(dot(s.Normal - face, lightDir), -0.5, 0.5);
        #ifdef UNITY_PASS_FORWARDADD
            half3 c = s.Albedo * _LightColor0.rgb * smoothstep(-0.05, 0.6, ndl) * atten * cut * lerp(1.0, zxCleft, 0.5);
        #else
            half lit = smoothstep(-0.05, 0.42, ndl) * smoothstep(0.35, 0.65, atten) * s.Gloss;
            half glint = smoothstep(0.90, 0.99, dot(s.Normal, normalize(lightDir + viewDir))) * s.Specular;
            half3 c = (s.Albedo * cut * lerp(1.0, zxCleft, 0.4) + glint) * _LightColor0.rgb * lit;
        #endif
            return half4(lerp(c, open.rgb, zxOutside), 1);
        }

        void CaveSurf(Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos, n = normalize(IN.worldNormal);
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float footprint = max(length(ddx(uv)), length(ddy(uv)));
            float pixel = max(footprint, fwidth(w.y));
            float up = n.y;
            zxAt = w;
            zxOutside = smoothstep(0.02, 0.98, IN.foliage.x);
            float3 baked = IN.color.rgb;
            float day = baked.r * baked.r;
            // Walls: beds and broken blocks of the limestone outside, warmer and streaked by the water that carved it.
            ZxSkin rock = ZxSkinAround(w, n, ZX_ROCK, 3.7);
            float mass = ZxNoise(uv * 0.13 + w.y * float2(0.07, -0.05));
            float3 stone = lerp(_RockDark.rgb, _RockLight.rgb, 0.18 + 0.72 * mass) * lerp(float3(0.90, 0.95, 1.02), float3(1.06, 1.01, 0.94), mass);
            float3 dress = rock.tint;
            float run = ZxNoise(float2(dot(w.xz, float2(0.9, 0.45)) * 1.7, w.y * 0.16)) * 0.6 + ZxNoise(float2(dot(w.xz, float2(-0.45, 0.9)) * 3.1, w.y * 0.22 + 7.0)) * 0.4;
            float ochre = ZxNoise(uv * 0.21 + w.y * 0.13);
            stone *= lerp(float3(0.98, 0.93, 0.86), float3(1.10, 0.90, 0.68), smoothstep(0.42, 0.78, ochre) * 0.75 * (1.0 - smoothstep(0.35, 0.8, day)));
            stone *= 1.0 - 0.24 * smoothstep(0.52, 0.82, run) * saturate(1.0 - abs(up));
            // Flowstone: pale mineral skin on the ceilings and hanging stones.
            float skin = smoothstep(-0.15, -0.65, up) * smoothstep(0.30, 0.70, run);
            stone = lerp(stone, float3(0.90, 0.84, 0.72), skin * 0.45);
            // The green of the daylit stone outside dies in the dark.
            float grey = dot(stone, float3(0.32, 0.55, 0.13));
            stone = lerp(grey * float3(1.07, 0.99, 0.88), stone, saturate(0.45 + day * 1.4));

            // Floor: trodden silt with half-buried stones; the ledges of the rock come through it.
            float floorMask = smoothstep(0.60, 0.86, up + (ZxNoise(uv * 1.3) - 0.5) * 0.24 - (rock.high - 0.5) * 0.20);
            float grit = ZxNoise(uv * 5.3) * 0.6 + ZxNoise(uv * 13.0) * 0.4;
            float3 silt = lerp(float3(0.42, 0.34, 0.25), float3(0.57, 0.47, 0.35), ZxNoise(uv * 0.55 + 2.0) * 0.7 + mass * 0.3);
            UNITY_BRANCH
            if (floorMask > 0.0)
            {
                ZxSkin bed = ZxSkinAround(w, n, ZX_SILT, 3.1);
                bed.tint = lerp(bed.tint, bed.tint * float3(0.98, 1.05, 1.14), bed.mark);
                rock = ZxBlend(rock, bed, floorMask);
                dress = rock.tint;
            }
            float3 albedo = lerp(stone, silt, floorMask * 0.92) * dress * lerp(1.0, rock.cleft, 0.45);
            zxLean = rock.lean * 1.1;
            zxCleft = rock.cleft;
            float moss = smoothstep(0.10, 0.32, day) * smoothstep(0.05, 0.75, up) * smoothstep(0.40, 0.66, ZxNoise(uv * 0.9 + 4.0) * 0.65 + grit * 0.35 - (rock.high - 0.5) * 0.4);
            UNITY_BRANCH
            if (moss > 0.0)
            {
                ZxSkin green = ZxSkinAround(w, n, ZX_MOSS, 0.9);
                albedo = lerp(albedo, float3(0.30, 0.42, 0.17) * green.tint * lerp(1.0, green.cleft, 0.6), moss * 0.85);
                zxLean = lerp(zxLean, green.lean, moss);
            }

            float low = 1.0 - smoothstep(0.02, 1.1, w.y - _Water);
            float damp = saturate(max(low, smoothstep(0.62, 0.80, run) * 0.7));
            albedo *= 1.0 - 0.36 * damp;
            if (w.y < _Water)
            {
                // The pool eats red first and hides its bottom slowly.
                float under = _Water - w.y;
                albedo *= exp(-under * float3(0.55, 0.16, 0.12));
                float2 c = w.xz * 0.9 + w.y * 0.3;
                float t = _Time.y * 0.55;
                float web = abs(ZxNoise(c + t) - ZxNoise(c * 1.13 - t * 0.8 + 5.0));
                baked.b = saturate(baked.b + 0.42 * (1.0 - smoothstep(0.0, 0.11, web)) * exp(-under * 0.35) * saturate(up));
            }

            float ao = IN.color.a;
            float3 light = ZxCaveGlow(baked, w) * lerp(0.42, 1.08, smoothstep(0.05, 0.85, ao));
            // The baked light has no direction of its own: it falls from where the grid of the cave grows brighter.
            float3 cell = (w - _ZxCaveMin.xyz + n * 0.35) / _ZxCaveSize.xyz, step = 0.7 / _ZxCaveSize.xyz;
            float3 from = 0;
            #define ZX_TOWARDS(axis, e) { \
                float4 a = tex3Dlod(_ZxCaveLight, float4(cell + e, 0)), b = tex3Dlod(_ZxCaveLight, float4(cell - e, 0)); \
                from.axis = dot(a.rgb / max(a.a, 0.2) - b.rgb / max(b.a, 0.2), 0.34); }
            ZX_TOWARDS(x, float3(step.x, 0, 0))
            ZX_TOWARDS(y, float3(0, step.y, 0))
            ZX_TOWARDS(z, float3(0, 0, step.z))
            from = normalize(from * 6.0 + float3(0.05, 0.34, 0.03));
            float3 bent = normalize(n + zxLean);
            light *= (0.86 + 0.22 * bent.y) * (1.0 + 1.0 * clamp(dot(bent - n, from), -0.55, 0.55)) * lerp(1.0, zxCleft, 0.45) * ZxNookAt(w);
            float3 view = normalize(_WorldSpaceCameraPos - w);
            float sheen = pow(1.0 - saturate(dot(n, view)), 3.0) * damp;
            float spark = smoothstep(0.86, 0.97, ZxHash(floor(w.xz * 24.0) + floor(w.y * 24.0))) * (1.0 - smoothstep(3.0, 11.0, distance(w, _WorldSpaceCameraPos)));
            o.Albedo = albedo * _Color.rgb * ZxContactShade(w, n);
            o.Emission = (o.Albedo * light + light * (sheen * 0.16 + spark * damp * 0.30)) * (1.0 - zxOutside);
            UNITY_BRANCH
            if (zxOutside > 0.0)
            {
                float3 lean = zxLean;
                float cleft = zxCleft, warm;
                float patch = ZxGroundPatch(w.xz, warm);
                // The turf of the hill creeps over the edge, in the same colours.
                float turf = IN.paint.a;
                float3 soil = turf > 0.0 ? ZxMeadow(w, n, IN.paint.rgb, uv, footprint, patch, warm) : 0.0;
                float3 cliff = Limestone(uv, w, n, pixel, patch, 1.0 - turf, soil) * ZxContactShade(w, n) * lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * saturate(up)));
                o.Albedo = lerp(o.Albedo, cliff, zxOutside);
                zxLean = lerp(lean, zxLean, zxOutside);
                zxCleft = lerp(cleft, zxCleft, zxOutside);
            }
            o.Gloss = ZxCloudShadow(w);
            o.Specular = damp * 0.30;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
