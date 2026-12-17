Shader "Zeldexile/Sail"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.70,0.66,0.80,1)
        _RimColor ("Rim", Color) = (0.97,0.84,0.6,0.06)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.12
        _Specular ("Specular", Range(0,1)) = 0.045
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma surface SilkSurf Toon noambient nofog fullforwardshadows addshadow finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        float bordered(float d, float w)
        {
            float feather = min(0.028, fwidth(d) * 0.56 + 0.001);
            return 1 - smoothstep(w - feather, w + feather, abs(d));
        }

        // Silk panels are parameterised from the centre spar to the tip
        // and from leading to trailing edge. Motifs stretch with the fabric.
        float3 jacquard(float2 p)
        {
            float3 gold = float3(0.96,0.53,0.085);
            float3 linen = float3(0.92,0.79,0.51);
            float3 midnight = float3(0.022,0.083,0.16);
            float3 peacock = float3(0.018,0.40,0.42);
            float u = p.x, v = p.y;
            float cell = frac(u * 6.0);
            float flute = abs(cell - 0.5);
            float curve = 0.13 + 0.58 * pow(1.0 - u, 2.2);
            float scallop = 0.79 + 0.09 * (1.0 - 4.0 * flute * flute);
            float wing = smoothstep(0.12,0.45,u) * smoothstep(0.41,0.82,v);
            float3 cloth = lerp(peacock, float3(0.14,0.74,0.66), wing);
            cloth *= 1.06 - 0.22 * flute - 0.16 * v;
            cloth = lerp(cloth, midnight, smoothstep(curve-0.01,curve+0.01,1.0-v));
            float stripe = 1.0-v-curve;
            cloth = lerp(cloth, gold, bordered(stripe,0.019));
            cloth = lerp(cloth, linen, bordered(stripe-0.049,0.009));
            // Tapered flight feathers held between concentric arcs.
            float f = v - 0.10;
            float width = max(0, min(f * 2.4, 0.88 - curve - f)) * 1.2;
            float plume = abs(cell-0.67 + f * 0.45) - min(0.36,width);
            float ink = (1-smoothstep(-0.014,0.014,plume)) * smoothstep(0.018,0.055,width);
            cloth = lerp(cloth, lerp(peacock,linen,0.82), ink);
            cloth = lerp(cloth,midnight,max(1.0 - bordered(v - 0.5,0.424),smoothstep(scallop - 0.005,scallop + 0.005,v)));
            cloth = lerp(cloth,gold,max(bordered(v - scallop,0.017), bordered(v-0.061,0.015)));
            float gem = (abs(v-0.936) + flute * 0.123);
            cloth = lerp(cloth,linen, bordered(gem,0.038));
            // The compass rose echoes the instruments on the two mesas.
            float2 z = float2(u*1.24,(v-0.47)*(1-0.17*u));
            float r = length(z);
            float2 az = abs(z);
            float diagonal = max(az.x,az.y) + 0.58 * abs(az.x-az.y);
            float cross = max(az.x,az.y) + 3.5 * min(az.x,az.y);
            cloth = lerp(cloth, midnight, bordered(r,0.225));
            cloth = lerp(cloth, gold, max(bordered(r-0.222,0.013),bordered(r-0.189,0.005)));
            cloth = lerp(cloth, peacock, bordered(diagonal,0.146));
            cloth = lerp(cloth, gold, bordered(cross,0.31));
            cloth = lerp(cloth, linen, bordered(cross,0.21));
            cloth = lerp(cloth, midnight, bordered(r,0.086));
            cloth = lerp(cloth, gold, bordered(r,0.065));
            float sheen = 1.0 - 0.16 * smoothstep(0.26,0.52,flute);
            float silk = 1.0 - smoothstep(0.002,0.008,fwidth(u));
            return cloth * sheen * (1 + silk * 0.04 * sin(u*520.0) * sin(v*475.0));
        }

        void SilkSurf(Input IN, inout SurfaceOutput o)
        {
            float fabric = 1 - step(0.5,IN.color.a);
            IN.color.rgb = lerp(IN.color.rgb,jacquard(saturate(IN.color.rg)),fabric);
            ToonSurf(IN, o);
            o.Specular = lerp(0.16,0.024,fabric);
            o.Emission = o.Albedo * (0.125 * fabric) * ZxAmbientFor(float3(0,1,0));
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
