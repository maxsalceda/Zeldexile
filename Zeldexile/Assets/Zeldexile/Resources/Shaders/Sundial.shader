Shader "Zeldexile/Sundial"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.60,0.65,0.79,1)
        _RimColor ("Rim", Color) = (1,0.89,0.65,0.05)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.12
        _Specular ("Specular", Range(0,1)) = 0.012
        // How loud stains, cracks and moss are; carved faces keep them low so that their features read.
        _Weather ("Weathering", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface DialSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:DialVert
        #pragma target 4.0
        #define ZX_MATTER
        // Reuse the extra interpolator in the world's toon lighting input
        // for the two coordinates woven into each pennant.
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"

        half _Weather;

        void DialVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage.xyz = v.vertex.xyz;
            if (v.color.a < 0.85) return;
            o.foliage.xy = v.texcoord.xy;
            float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
            float3 wind = mul((float3x3)unity_WorldToObject, float3(_ZxWind.x, 0, _ZxWind.y));
            float2 uv = v.texcoord.xy;
            float phase = dot(world.xz, float2(0.47, 0.31)) + _Time.y * 2.4 - uv.y * 6.1;
            float wave = 0.12 * sin(phase) + 0.046 * sin(phase * 2.4 + uv.x * 4.5);
            float reach = uv.y * uv.y * (0.37 + 0.59 * saturate(ZxWindAt(world.xz)));
            v.vertex.x += reach * (wind.x * 0.37 + wave);
            v.vertex.z += reach * (wind.z * 0.094 + wave * 0.54);
            v.vertex.y += reach * (0.056 + 0.028 * sin(phase));
            v.normal.x += 0.4 * cos(12.0 * uv.x + uv.y * 3.0);
            v.normal = normalize(v.normal);
        }

        void DialSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float id = IN.color.a;
            float3 w = IN.worldPos;
            float range = distance(w, _WorldSpaceCameraPos);
            float detail = 1.0 - smoothstep(22.0, 68.0, range);
            float3 n = normalize(IN.worldNormal);
            if (id > 0.85)
            {
                float2 uv = IN.foliage.xy;
                float u = abs(uv.x - 0.5);
                float chevron = abs(uv.y - 0.79 + 0.19 * u);
                float trim = smoothstep(0.405, 0.435, u) + 1.0 - smoothstep(0.016, 0.025, chevron);
                float rose = abs(u + 2.91 * abs(uv.y - 0.33) - 0.27);
                trim += (1.0 - smoothstep(0.026, 0.055, rose)) * detail;
                o.Albedo = lerp(o.Albedo, float3(1.0, 0.78, 0.29), saturate(trim));
                o.Albedo *= 0.94 + 0.09 * sin(uv.x * 12.0 + uv.y * 3.0);
                o.Specular *= 0.08;
                return;
            }
            if (id > 0.58) return;
            float3 p = IN.foliage.xyz;
            float2 rock = float2(p.x + p.z * 0.78, p.y + p.z * 0.33);
            float speckle = 0.5;
            float grain = 0.5;
            if (detail > 0.0)
            {
                speckle = ZxNoise(rock * float2(3.2, 5.2));
                grain = ZxNoise(float2(p.x - p.z * 0.71, p.y * 1.53 + p.x * 0.31) * 12.7);
            }
            float reach = 1.0 - smoothstep(52.0, 74.0, range);
            UNITY_BRANCH
            if (reach > 0.0)
            {
                float3 on = normalize(mul((float3x3)unity_WorldToObject, n));
                ZxSkin skin = ZxSkinAround(p, on, id > 0.20 ? ZX_IRON : ZX_STONE, id > 0.20 ? 0.8 : 1.9);
                float3x3 turn = (float3x3)unity_ObjectToWorld;
                skin.lean = mul(turn, skin.lean) / max(length(turn[0]), 1e-4);
                skin = ZxFaint(skin, reach * (id > 0.20 ? 0.35 : 0.30 + 0.62 * _Weather));
                o.Albedo = lerp(o.Albedo, float3(0.72, 0.72, 0.58), skin.mark * 0.34 * _Weather);
                o.Alpha = 0.42;
                ZxDress(skin, 1.0, o.Albedo);
            }
            if (id > 0.20)
            {
                // The crowned lips catch a warm strip of sky. A darker band
                // of reflected land moves around the dial with the observer.
                float3 view = normalize(_WorldSpaceCameraPos - w);
                float3 r = reflect(-view, n);
                float horizon = r.y + r.x * 0.24 + (speckle - 0.5) * 0.095;
                float glint = 1.0 - smoothstep(0.035, 0.23, abs(horizon - 0.46));
                float dark = 1.0 - smoothstep(0.02, 0.19, abs(horizon + 0.18));
                float oxide = smoothstep(0.68, 0.88, speckle * 0.68 + grain * 0.32);
                o.Albedo = lerp(o.Albedo, float3(0.11, 0.42, 0.39), oxide * detail * 0.57);
                float3 ground = float3(0.72, 0.60, 0.51);
                o.Albedo *= lerp(ground, float3(1.09, 1.10, 1.19), smoothstep(-0.56, 0.47, horizon));
                o.Albedo *= 1.0 - 0.26 * dark + (grain - 0.5) * 0.12 * detail;
                o.Specular += 0.11;
                o.Emission = (float3(0.28, 0.22, 0.14) * glint + o.Albedo * 0.095) * ZxAmbientFor(n);
            }
            else if (detail > 0.0)
            {
                // Mineral stains follow the stone. Moss gathers in broken
                // patches along the ledges and on the lower courses.
                float bedding = ZxNoise(float2(rock.x * 1.35 + rock.y * 0.29, rock.y * 1.84 - rock.x * 0.45));
                float mottling = speckle * 0.56 + grain * 0.28 + bedding * 0.16;
                float cut = bedding - 0.42 + (mottling - 0.5) * 0.16;
                float crack = 1.0 - smoothstep(0.004, 0.024, abs(cut));
                float lip = 1.0 - smoothstep(0.002, 0.019, abs(cut - 0.036));
                float worn = smoothstep(0.36, 0.64, speckle) * detail;
                o.Albedo *= 1.0 + (0.19 * lip - 0.37 * crack) * worn * _Weather;
                float stain = smoothstep(0.29, 0.62, bedding + (grain - 0.5) * 0.26);
                o.Albedo *= lerp(1.0, lerp(float3(0.82, 0.88, 0.96), float3(1.12, 1.04, 0.96), stain), detail * _Weather);
                float shelf = smoothstep(0.21, 0.85, n.y);
                float damp = 1.0 - smoothstep(0.14, 1.65, p.y);
                float moss = smoothstep(0.69, 0.83, mottling + shelf * 0.13 + damp * 0.16);
                float3 green = lerp(float3(0.20, 0.34, 0.21), float3(0.62, 0.69, 0.26), grain);
                o.Albedo *= 1.0 + (mottling - 0.5) * 0.48 * detail * _Weather;
                o.Albedo = lerp(o.Albedo, green, moss * detail * 0.77 * _Weather);
            }
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
