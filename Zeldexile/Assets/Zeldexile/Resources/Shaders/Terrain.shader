// Ground of the open world. Meadows are smooth-shaded with a wide, soft terminator and painterly patches
// (ZxGroundPatch, shared with the grass); faces the builder marks as rock (vertex alpha) arrive flat-shaded
// and turn into cool gray stone with darker strata, like the cliff walls of anime open worlds.
Shader "Zeldexile/Terrain"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.58,0.64,0.86,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.6)) = 0.32
        _Specular ("Specular", Range(0,1)) = 0
        _RockLight ("Rock Light", Color) = (0.80,0.79,0.76,1)
        _RockDark ("Rock Dark", Color) = (0.55,0.57,0.60,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma surface TerrainSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        fixed4 _RockLight;
        fixed4 _RockDark;

        void TerrainSurf (Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            float warm;
            float patch = ZxGroundPatch(w.xz, warm);
            float3 soil = IN.color.rgb * patch;
            soil = lerp(soil, soil * float3(1.07, 1.03, 0.82), warm * 0.45);

            // Stone: broad light/dark masses, then horizontal strata that wander a little.
            float mass = ZxNoise(w.xz * 0.06 + w.y * 0.04);
            float grain = ZxNoise(float2(w.x + w.z, w.y * 3.0) * 0.35);
            float3 stone = lerp(_RockDark.rgb, _RockLight.rgb, saturate(0.25 + mass * 0.6 + grain * 0.25));
            float strata = frac(w.y * 0.42 + ZxNoise(w.xz * 0.05) * 0.8);
            stone *= lerp(0.8, 1.0, smoothstep(0.0, 0.12, strata));

            float rock = IN.color.a;
            float up = saturate(IN.worldNormal.y);
            float3 albedo = lerp(soil, stone, rock) * _Color.rgb * ZxContactShade(w, IN.worldNormal);
            albedo *= lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + _ZxWetness * 0.35 * up;
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
