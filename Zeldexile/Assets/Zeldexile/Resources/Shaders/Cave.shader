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
        // The grid of the cave as it was baked, empty inside the rock. _ZxCaveLight is the same grid carried into the
        // rock for whoever stands by a wall; here the difference between air and rock is what gives the light its side.
        sampler3D _ZxCaveBare;

        // No sun reaches the cave: whoever stands there would look pasted on its floor. Each body (CaveBody.cs) is a few
        // rounded limbs. The rock close to them loses the light of the air; the rock behind them, seen from the fire of
        // the den, loses the light of that fire, with an edge as soft as the flames are wide.
        #define ZX_BODIES 6
        #define ZX_LIMBS 14
        float4 _ZxDenFire;                        // the middle of its flames, w 1 when it burns
        float4 _ZxBody[ZX_BODIES];                // middle of a body, w how far its limbs go; 0 = no more bodies
        float4 _ZxBodyTakes[ZX_BODIES];           // how much it takes: x of the air, y of the fire
        float4 _ZxLimbFrom[ZX_BODIES * ZX_LIMBS]; // one end of a limb, w how thick it is there; 0 = no more limbs
        float4 _ZxLimbTo[ZX_BODIES * ZX_LIMBS];

        // What the bodies take from a point of the rock: x of the light of the air, y of the light of the fire.
        float2 CaveBodies(float3 p, float3 n)
        {
            float open = 1.0, lit = 1.0;
            float3 ray = _ZxDenFire.xyz - p;
            float far2 = max(dot(ray, ray), 0.01), far = sqrt(far2);
            // Its light only fills the den, and only the rock that faces it.
            float share = _ZxDenFire.w * (1.0 - smoothstep(4.5, 10.0, far)) * saturate(dot(n, ray) / far * 3.0 + 0.4);
            [loop] for (int b = 0; b < ZX_BODIES; b++)
            {
                float4 body = _ZxBody[b];
                if (body.w <= 0.0) break;
                float3 to = body.xyz - p;
                float s = saturate(dot(to, ray) / far2);
                float3 past = ray * s - to;
                bool beside = _ZxBodyTakes[b].x > 0.0 && dot(to, to) < (body.w + 1.4) * (body.w + 1.4);
                bool behind = share * _ZxBodyTakes[b].y > 0.0 && dot(past, past) < (body.w + 0.35) * (body.w + 0.35);
                if (!beside && !behind) continue;
                float near = 1.0, cast = 0.0;
                [loop] for (int k = b * ZX_LIMBS; k < (b + 1) * ZX_LIMBS; k++)
                {
                    float4 from = _ZxLimbFrom[k], end = _ZxLimbTo[k];
                    if (from.w <= 0.0) break;
                    float3 v = end.xyz - from.xyz, w = p - from.xyz;
                    float vv = max(dot(v, v), 0.0001), wv = dot(w, v);
                    if (beside)
                    {
                        float q = saturate(wv / vv), r = lerp(from.w, end.w, q);
                        float3 d = v * q - w;
                        float l2 = max(dot(d, d), 0.0001);
                        near *= 1.0 - 0.86 * saturate(dot(n, d) / sqrt(l2)) * min(r * r * 3.0 / l2, 1.0) * saturate(1.0 - l2 / (r * r * 34.0));
                    }
                    if (behind)
                    {
                        // Where the way from the rock to the flames passes nearest the limb.
                        float rv = dot(ray, v), rw = dot(ray, w), span = max(far2 * vv - rv * rv, 0.0001);
                        float t = saturate((rv * wv - vv * rw) / span);
                        float q = saturate((rv * t + wv) / vv);
                        t = saturate((rv * q - rw) / far2);
                        float r = lerp(from.w, end.w, q), blur = 0.05 + 0.34 * t;
                        cast = max(cast, 1.0 - smoothstep(r - blur, r + blur, length(w + ray * t - v * q)));
                    }
                }
                open *= lerp(1.0, max(near, 0.32), _ZxBodyTakes[b].x);
                lit *= (1.0 - cast * _ZxBodyTakes[b].y * 0.66) * lerp(1.0, 0.45 + 0.55 * saturate(near), _ZxBodyTakes[b].x);
            }
            return float2(open, lerp(1.0, lit, share));
        }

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
            float2 bodies = CaveBodies(w, n);
            baked.g *= sqrt(bodies.y);
            float3 light = ZxCaveGlow(baked, w) * lerp(0.42, 1.08, smoothstep(0.05, 0.85, ao));
            // The baked light has no direction of its own: it falls from where the grid of the cave grows brighter.
            float3 cell = (w - _ZxCaveMin.xyz + n * 0.35) / _ZxCaveSize.xyz, step = 0.7 / _ZxCaveSize.xyz;
            float3 from = 0;
            #define ZX_TOWARDS(axis, e) { \
                float4 a = tex3Dlod(_ZxCaveBare, float4(cell + e, 0)), b = tex3Dlod(_ZxCaveBare, float4(cell - e, 0)); \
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
            o.Albedo = albedo * _Color.rgb * ZxContactShade(w, n) * bodies.x;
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
