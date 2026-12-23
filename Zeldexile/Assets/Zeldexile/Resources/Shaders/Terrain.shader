// Ground of the open world. Meadows are smooth-shaded with a wide, soft terminator and painterly patches
// (ZxGroundPatch, shared with the grass). Vertex alpha blends the meadow into weathered limestone.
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
        [HideInInspector] _IslandBounds ("Island bounds", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma surface TerrainSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal
        #pragma target 4.0
        #pragma multi_compile_local __ ZX_ISLAND_RIM
        #define ZX_MATTER
        #include "ToonLighting.cginc"

        #include "Limestone.cginc"
        #include "Meadow.cginc"

        #if defined(ZX_ISLAND_RIM)
        #include "IslandRim.cginc"
        #endif

        void TerrainSurf (Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            zxAt = w;
            zxCornered = 0;
            float warm;
            float patch = ZxGroundPatch(w.xz, warm);
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float footprint = max(length(ddx(uv)), length(ddy(uv)));
            float3 soil = ZxMeadow(w, IN.worldNormal, IN.color.rgb, uv, footprint, patch, warm);

            float up = saturate(IN.worldNormal.y);
            // No turf hangs on a wall: where stone and soil share a steep face the stone wins.
            float rock = lerp(IN.color.a, 1.0, smoothstep(0.03, 0.22, IN.color.a) * smoothstep(0.66, 0.40, up));
            float pixel = max(footprint, fwidth(w.y));
            UNITY_BRANCH
            if (rock > 0.0)
            {
                #if defined(ZX_ISLAND_RIM)
                float2 border = min(w.xz - _IslandBounds.xy, _IslandBounds.zw - w.xz);
                float outer = 1.0 - smoothstep(15.0, 16.0, min(border.x, border.y));
                // Transition back to the original climbing finish as a trial
                // wall approaches. Only the outer range receives the extra haze.
                float ridge = max(outer, smoothstep(15.0, 33.0, distance(w, _WorldSpaceCameraPos)));
                float3 distant = soil;
                UNITY_BRANCH
                if (ridge > 0.0)
                {
                    float mist;
                    distant = IslandRim(w, IN.worldNormal, rock, soil, pixel, outer, mist);
                    o.Emission = mist * ridge * lerp(_ZxFogColor.rgb, _ZxAerialTint.rgb, 0.29);
                }
                UNITY_BRANCH
                if (ridge < 1.0)
                #endif
                {
                    soil = Limestone(uv, w, IN.worldNormal, pixel, patch, rock, soil);
                }
                #if defined(ZX_ISLAND_RIM)
                soil = lerp(soil, distant, ridge);
                #endif
            }
            float3 albedo = soil * _Color.rgb * ZxContactShade(w, IN.worldNormal);
            float wet = _ZxWetness * (1.0 - 0.91 * ZxUnderCanvas(w,0));
            albedo *= lerp(1.0, 0.68, wet * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + wet * 0.35 * up;
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
