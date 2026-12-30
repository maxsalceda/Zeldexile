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
        [HideInInspector] _SeaLevel ("Height of the sea; -1000 = inland", Float) = -1000
        [HideInInspector] _WetRock ("Closed range: from Z, to Z, wetness (0 = none)", Vector) = (0,0,0,0)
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
        #include "WetRock.cginc"
        #include "Sea.cginc"

        float _SeaLevel;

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
            float sandy = saturate(-IN.color.a), sandCover = 0.0;
            // Between a rock (alpha above 0) and the beach (below 0) the amount passes through 0; the pale colour tells it is sand.
            if (_SeaLevel > -999.0 && w.y - _SeaLevel < 7.0) sandy = max(sandy, smoothstep(0.35, 0.7, (IN.color.b - 0.29) * 2.5));
            float3 own = sandy > 0.0 ? ZxDuneTurf(IN.color.rgb, sandy) : IN.color.rgb;
            float3 soil = ZxMeadow(w, IN.worldNormal, own, uv, footprint, patch, warm);
            UNITY_BRANCH
            if (sandy > 0.0) soil = ZxSand(w, IN.color.rgb, sandy, footprint, w.y - _SeaLevel, soil, sandCover);

            float up = saturate(IN.worldNormal.y);
            // No turf hangs on a wall: where stone and soil share a steep face the stone wins.
            float rock = lerp(max(IN.color.a, 0.0), 1.0, smoothstep(0.03, 0.22, IN.color.a) * smoothstep(0.66, 0.40, up));
            float pixel = max(footprint, fwidth(w.y));
            // A ledge narrower than the grid keeps the normals of the walls beside it: only the face itself tells that it lies flat.
            float lies = abs(normalize(cross(ddy(w), ddx(w)) + float3(0.0, 1e-9, 0.0)).y);
            float shine = 0.0;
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
                    float3 turf = soil;
                    soil = Limestone(uv, w, IN.worldNormal, pixel, patch, rock, soil);
                    UNITY_BRANCH
                    if (_WetRock.z > 0.0)
                    {
                        soil = ZxWetRock(w, IN.worldNormal, rock, pixel, soil, shine);
                        float shelf = ZxWetShelf(w, lies, up, rock);
                        soil = lerp(soil, turf * float3(0.80, 0.84, 0.78), shelf);
                        shine *= 1.0 - shelf;
                        #ifdef ZX_MATTER
                        zxLean *= 1.0 - shelf;
                        zxCleft = lerp(zxCleft, 1.0, shelf);
                        #endif
                    }
                }
                #if defined(ZX_ISLAND_RIM)
                soil = lerp(soil, distant, ridge);
                #endif
            }
            float3 albedo = soil * _Color.rgb * ZxContactShade(w, IN.worldNormal);
            float wet = _ZxWetness * (1.0 - 0.91 * ZxUnderCanvas(w,0));
            // Where the sea has just been: dark, and the sky lies on it until it dries.
            float tide = 0.0;
            UNITY_BRANCH
            if (_SeaLevel > -900.0 && w.y - _SeaLevel < 0.75)
            {
                tide = SeaWetSand(w.xz, w.y - _SeaLevel);
                float3 look = normalize(_WorldSpaceCameraPos - w);
                float glance = pow(1.0 - saturate(dot(look, normalize(IN.worldNormal))), 3.0);
                o.Emission += lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, 0.35) * (tide * tide * (0.05 + 0.42 * glance) * step(0.001, _ZxSkyHorizon.a)
                            * smoothstep(-0.10, 0.01, w.y - _SeaLevel));
                wet = max(wet, tide * 0.92);
            }
            albedo *= lerp(1.0, 0.68, wet * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + wet * 0.35 * up + shine;
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
