Shader "Zeldexile/TrialShrine"
{
    Properties
    {
        [HideInInspector] _Prayer ("Time of prayer", Float) = -10
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shade", Color) = (0.65,0.69,0.78,1)
        _RimColor ("Rim", Color) = (1,0.91,0.68,0.08)
        _BandSoftness ("Band softness", Range(0.001,0.4)) = 0.18
        _Specular ("Specular", Range(0,1)) = 0.012
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface ShrineSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        float _Prayer;
        void ShrineSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float3 p = mul(unity_WorldToObject, float4(IN.worldPos,1)).xyz;
            float3 n = normalize(IN.worldNormal);
            float3 eye = _WorldSpaceCameraPos - IN.worldPos;
            float detail = 1.0 - smoothstep(6.0, 16.0, length(eye));
            float finish = IN.color.a;
            float breath = 0.5 + 0.5 * sin(_Time.y * 1.85);
            // The glow is confined to the carving. No extra shadow maps, point
            // lights or translucent sorting around the hands and their offering.
            float3 toSun = float3(0,1.40,-0.33) - p;
            float3 lightDir = mul((float3x3)unity_ObjectToWorld, toSun);
            float warmth = saturate(1.0 - length(toSun) * 2.4);
            warmth *= warmth * (0.26 + saturate(dot(n,normalize(lightDir))));
            o.Emission = float3(1.0,0.47,0.12) * warmth * (0.53 + 0.13 * breath);

            // Let the chime travel from the sun in her hands to the halo.
            float elapsed = _Time.y - _Prayer;
            float arrival = elapsed - length(toSun) * 0.54;
            float pulse = smoothstep(0.0, 0.15, arrival) * (1.0 - smoothstep(0.18, 1.1, arrival));
            o.Emission += float3(1.0,0.62,0.18) * pulse * (warmth + smoothstep(0.20,0.88,finish) * 0.92);

            if (finish < 0.18)
            {
                // A softer limestone vein crosses the harder, darker courses.
                // Restrict lichen to worn lower edges and leave the face legible.
                float2 cut = float2(p.x - p.z * 0.61, p.y + p.z * 0.32 + p.x * 0.1);
                float slab = ZxNoise(cut * float2(4.3,6.1));
                float grain = ZxNoise(cut * 35.0 + slab * 1.4);
                float speck = ZxNoise(float2(p.x + p.z * 0.82,p.y - p.z * 0.48) * 112.0);
                float stone = 0.54 * slab + 0.34 * grain + 0.12 * speck;
                float damp = 1.0 - smoothstep(0.24,0.89,p.y);
                float clean = smoothstep(1.52,1.72,p.y) * (1.0 - smoothstep(0.10,0.23,abs(p.x)));
                float wear = detail * (1.0 - clean * 0.63);
                float seam = abs(slab - 0.45 + (grain - 0.5) * 0.22);
                float vein = (1.0 - smoothstep(0.006,0.043,seam)) * smoothstep(0.43,0.74,grain);
                float fleck = smoothstep(0.71,0.91,speck);
                float patina = smoothstep(0.59,0.77,stone + 0.08 * n.y + 0.17 * damp) * damp;
                o.Albedo *= 1.0 + ((stone - 0.5) * 0.38 + fleck * 0.10 - vein * 0.19) * wear;
                o.Albedo = lerp(o.Albedo, float3(0.28,0.39,0.23) * (0.62 + grain), patina * 0.75);
                o.Albedo *= lerp(0.66,1.0,smoothstep(-0.03,0.27,p.y));
                o.Specular *= 0.55;
            }
            else if (finish < 0.58)
            {
                float3 r = reflect(-normalize(eye),n);
                float sky = r.y - r.x * 0.28;
                float shine = 1.0 - smoothstep(0.04,0.26,abs(sky - 0.39));
                o.Albedo *= 0.87 + sky * 0.21;
                o.Specular += 0.25;
                o.Emission += ZxAmbientFor(n) * (o.Albedo * 0.14 + float3(0.46,0.37,0.21) * shine);
            }
            else if (finish > 0.8)
            {
                float rim = saturate(dot(n,normalize(eye)));
                o.Emission += IN.color.rgb * (0.36 + 0.17 * breath + 0.39 * rim * rim);
                o.Specular = 0.24;
            }
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
