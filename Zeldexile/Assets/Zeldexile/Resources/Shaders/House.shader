// Walls, roofs and joinery of the taverns and manors. Vertex alpha picks the finish:
// 0 bare wood, 0.1 field stone, 0.2 clay tile, 0.3 limewash, 0.4 window pane, 0.5 iron, 0.6 painted boards.
Shader "Zeldexile/House"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.62,0.66,0.79,1)
        _RimColor ("Rim", Color) = (1,0.88,0.60,0.05)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.13
        _Specular ("Specular", Range(0,1)) = 0.01
        _Lit ("Lamps behind the panes", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface HouseSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:HouseVert
        #pragma target 4.0
        #define ZX_FOLIAGE_SURFACE
        #define ZX_MATTER
        #include "ToonLighting.cginc"
        half _Lit;

        void HouseVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.xy, v.vertex.y, v.texcoord1.x);
        }

        void HouseSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float id = IN.color.a;
            float2 uv = IN.foliage.xy;
            float height = IN.foliage.z;
            float3 w = IN.worldPos, n = normalize(IN.worldNormal);
            float range = distance(w, _WorldSpaceCameraPos);
            float outside = 1.0 - zxRoom;
            // The face of the wall in metres, whichever side of the house it is on.
            float3 op = mul(unity_WorldToObject, float4(w, 1.0)).xyz, on = abs(mul((float3x3)unity_WorldToObject, n));
            float2 face = on.y > 0.72 ? op.xz : float2(on.x > on.z ? op.z : op.x, op.y);
            if (id > 0.35 && id < 0.45)
            {
                // Old glass: wavy, a strip of sky by day, the fire of the house at night.
                float night = 1.0 - smoothstep(-0.10, 0.22, _ZxSunDir.y);
                float3 view = normalize(_WorldSpaceCameraPos - w);
                float3 r = reflect(-view, normalize(n + 0.04 * (ZxNoise(uv * 5.0) - 0.5)));
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(r.y)) * lerp(0.25, 0.62, _ZxSunDir.w);
                float wave = ZxNoise(uv * float2(3.0, 9.0) + 2.0);
                float fresnel = 0.22 + 0.5 * pow(1.0 - saturate(dot(n, view)), 3.0);
                float flick = 0.94 + 0.06 * sin(_Time.y * 2.3 + w.x * 1.7 + w.z);
                float3 warm = float3(1.10, 0.62, 0.22) * (0.70 + 0.45 * wave) * flick;
                float3 inside = lerp(sky * 1.15, warm * 0.16, night);
                o.Albedo = 0.02;
                o.Emission = outside > 0.5 ? lerp(float3(0.07, 0.085, 0.10), sky, fresnel + wave * 0.12) * (1.0 - night * _Lit) + warm * night * _Lit : inside;
                o.Specular = 0.35 * outside;
                return;
            }
            float reach = 1.0 - smoothstep(58.0, 80.0, range);
            // Weather comes from the wall, not from the piece: broad stains, wet feet, sun-bleached heights.
            float cloud = ZxNoise(face * float2(0.55, 0.42) + 3.7) * 0.62 + ZxNoise(face * 1.9 + 9.0) * 0.38;
            float damp = exp(-max(height, 0.0) * 1.9);
            UNITY_BRANCH
            if (reach > 0.0)
            {
                ZxSkin skin;
                float rough = 0.0;
                if (id < 0.05)
                {
                    skin = ZxSkinAlong(uv, ZX_WOOD, 1.35, w, n);
                    skin.tint = lerp(1.0, skin.tint, 0.92);
                    float silver = saturate((cloud - 0.42) * 1.6) * outside;
                    o.Albedo = lerp(o.Albedo, dot(o.Albedo, 0.333) * float3(1.12, 1.04, 0.95), silver * 0.42);
                    rough = 0.62;
                }
                else if (id > 0.55)
                {
                    skin = ZxSkinAlong(uv, ZX_PAINT, 1.8, w, n);
                    // Paint lifts first where rain runs and boots splash.
                    float bare = skin.mark * saturate(0.35 + outside * (0.35 + damp + (cloud - 0.5) * 1.8));
                    o.Albedo *= lerp(1.0, 0.90 + 0.20 * cloud, outside);
                    o.Albedo = lerp(o.Albedo, float3(0.50, 0.38, 0.27) * o.Albedo.g / max(0.30, o.Albedo.g), bare);
                    rough = 0.72;
                }
                else if (id < 0.15)
                {
                    skin = ZxSkinAlong(uv, ZX_STONE, 1.5, w, n);
                    float lichen = skin.mark * smoothstep(0.44, 0.70, cloud) * outside;
                    o.Albedo = lerp(o.Albedo, float3(0.70, 0.70, 0.55), lichen * 0.55);
                    rough = 0.28;
                }
                else if (id < 0.25)
                {
                    skin = ZxSkinAlong(uv, ZX_TILE, 1.6, w, n);
                    o.Albedo = lerp(o.Albedo, float3(0.52, 0.53, 0.40), skin.mark * 0.42 * outside);
                    rough = 0.50;
                }
                else if (id < 0.35)
                {
                    skin = ZxSkinAround(op, on, ZX_LIME, 2.4);
                    skin.lean = mul((float3x3)unity_ObjectToWorld, skin.lean);
                    o.Albedo *= lerp(1.0, float3(0.90, 0.83, 0.72), smoothstep(0.45, 0.85, cloud) * 0.55);
                    rough = 0.45;
                }
                else
                {
                    skin = ZxSkinAround(op, on, ZX_IRON, 0.7);
                    rough = 0.6;
                }
                skin = ZxFaint(skin, reach);
                o.Alpha = lerp(1.0, rough, reach);
                ZxDress(skin, id > 0.05 && id < 0.15 ? 1.15 : 0.95, o.Albedo);
                if (id > 0.05 && id < 0.25)
                {
                    // Moss sits in what the relief leaves low, near the ground and on what looks up.
                    float wet = (id < 0.15 ? damp * 0.85 + saturate(n.y) * 0.03 : saturate(n.y) * 0.16) + cloud * 0.72 - skin.high * 0.42;
                    // Nothing grows on soot.
                    float moss = smoothstep(0.52, 0.74, wet) * outside * reach * smoothstep(0.17, 0.28, dot(IN.color.rgb, 0.333)) * (id < 0.15 ? 1.0 - 0.55 * saturate(n.y * 1.4 - 0.3) : 1.0);
                    UNITY_BRANCH
                    if (moss > 0.0)
                    {
                        ZxSkin green = ZxSkinAround(w, n, ZX_MOSS, 0.8);
                        o.Albedo = lerp(o.Albedo, float3(0.33, 0.43, 0.17) * green.tint * lerp(1.0, green.cleft, 0.6), moss * 0.86);
                        zxLean = lerp(zxLean, green.lean, moss);
                    }
                }
                if (id > 0.45 && id < 0.55)
                {
                    float3 look = normalize(_WorldSpaceCameraPos - w);
                    o.Albedo *= 0.80 + 0.45 * smoothstep(-0.32, 0.29, reflect(-look, normalize(n + zxLean)).y);
                    o.Specular += 0.2;
                }
                else if (id > 0.25 && id < 0.35 || id > 0.55) o.Albedo = lerp(o.Albedo, o.Albedo * float3(0.70, 0.58, 0.45), damp * (0.45 + 0.75 * cloud) * outside * 0.8);
                return;
            }
            // Far away only the broad stains are left.
            if (id < 0.45 || id > 0.55) o.Albedo *= 0.90 + 0.20 * cloud;
            if (id < 0.35) o.Alpha = 0.5;
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
