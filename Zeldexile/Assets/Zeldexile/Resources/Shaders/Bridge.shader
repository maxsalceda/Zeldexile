Shader "Zeldexile/Bridge"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.62,0.67,0.8,1)
        _RimColor ("Rim", Color) = (1,0.87,0.63,0.07)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.14
        _Specular ("Specular", Range(0,1)) = 0.018
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface BridgeSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:BridgeVert
        #pragma target 3.0
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"

        // Vertex alpha selects timber, plank, hemp, metal or woven sash.
        // UV0 follows each piece's grain in metres. UV1 holds the half
        // length (or height of the waterline) and a stable seed.
        void BridgeVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.xy, v.texcoord1.xy);
            if (v.color.a > 0.9)
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wind = mul((float3x3)unity_WorldToObject, float3(_ZxWind.x, 0, _ZxWind.y));
                float phase = world.x * 0.71 + world.z * 0.28 + _Time.y * 3.8 - v.texcoord.y * 4.7;
                float reach = v.texcoord.y * v.texcoord.y * (0.46 + 0.6 * saturate(ZxWindAt(world.xz)));
                v.vertex.xyz += reach * (wind * 0.14 + float3(sin(phase) * 0.052, 0.046, cos(phase) * 0.027));
            }
        }

        void BridgeSurf(Input IN, inout SurfaceOutput o)
        {
            ToonSurf(IN, o);
            float id = IN.color.a;
            float2 uv = IN.foliage.xy;
            float seed = IN.foliage.w;
            float range = distance(IN.worldPos, _WorldSpaceCameraPos);
            float detail = 1.0 - smoothstep(12.0, 44.0, range);
            if (id > 0.9)
            {
                // A woven, gold-edged split pennant echoes the surveyor's mark.
                float mid = abs(uv.x - 0.5);
                float diamond = abs(mid + abs(uv.y - 0.34) * 1.85 - 0.24);
                float trim = smoothstep(0.392, 0.43, mid) + 1.0 - smoothstep(0.024, 0.055, diamond);
                trim += 1.0 - smoothstep(0.017, 0.041, abs(uv.y - 0.74 - mid * 0.32));
                o.Albedo = lerp(o.Albedo, float3(1.0, 0.78, 0.35), saturate(trim));
                o.Albedo *= 0.94 + 0.08 * sin(uv.x * 11.0 + uv.y * 3.0);
            }
            else if (id > 0.63)
            {
                float3 eye = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float sky = reflect(-eye, normalize(IN.worldNormal)).y;
                o.Albedo *= 0.75 + 0.44 * smoothstep(-0.25, 0.48, sky);
                float gleam = 1.0 - smoothstep(0.035, 0.20, abs(sky - 0.38));
                o.Emission = o.Albedo * gleam * 0.41 * ZxAmbientFor(IN.worldNormal);
                o.Specular += 0.15;
            }
            else if (id > 0.37)
            {
                // The winding follows arc length. Fade the twist before it aliases.
                float twist = uv.x * 13.5 - uv.y * 3.0;
                float fade = 1.0 - smoothstep(0.09, 0.45, fwidth(twist));
                o.Albedo *= 0.92 + sin(twist * 6.28318) * 0.27 * fade;
            }
            else if (id > 0.29)
            {
                // Annual rings curve across the exposed ends of sawn planks.
                float2 cut = uv + float2((frac(seed) - 0.5) * 0.26, 0.065);
                float ring = length(cut) * 44.0 + seed;
                float clear = 1.0 - smoothstep(0.12, 0.46, fwidth(ring));
                o.Albedo *= 0.92 + 0.19 * clear * sin(ring * 6.28318);
            }
            else
            {
                bool board = id > 0.12;
                float width = IN.foliage.z;
                float fibre = 0.5;
                if (detail > 0.0)
                {
                    // The grain folds around occasional knots in the sawn face.
                    float2 p = uv;
                    float knot = 0;
                    if (board)
                    {
                        float2 k = float2(frac(seed * 4.27) * 2.46 - 1.23, frac(seed * 0.71) * 0.44 - 0.22);
                        float2 delta = (p - k) * float2(6.0, 17.0);
                        float r = length(delta);
                        float curl = saturate(1.0 - r * 0.59);
                        p.y -= delta.y * curl * 0.053;
                        knot = (1.0 - smoothstep(0.16, 0.32, r)) * 0.33 +
                               (1.0 - smoothstep(0.02, 0.085, abs(r - 0.54))) * 0.22;
                    }
                    p.y += (ZxNoise(p * float2(1.7, 4.2) + seed) - 0.5) * 0.054;
                    fibre = ZxNoise(p * float2(1.7, 38.0) + seed);
                    float streak = ZxNoise(p * float2(5.8, 106.0) - seed);
                    float fine = 1.0 - smoothstep(3.5, 10.0, range);
                    o.Albedo *= 1.0 + detail * ((fibre - 0.5) * 0.36 + (streak - 0.5) * 0.19 * fine - knot);
                }
                if (board)
                {
                    // Sun-bleached centre, dark ends and checks in the long grain.
                    float edge = width - abs(uv.x);
                    float wear = smoothstep(0.21, 1.34, edge + (fibre - 0.5) * 0.24);
                    o.Albedo = lerp(o.Albedo, float3(0.82, 0.65, 0.49), wear * 0.28 * saturate(IN.worldNormal.y));
                    o.Albedo *= 0.77 + 0.23 * smoothstep(0.0, 0.28, edge);
                    // Deepen the joints without opening cracks through the deck.
                    float clear = 1.0 - smoothstep(0.025, 0.1, fwidth(uv.y));
                    float seam = smoothstep(0.11, 0.141, abs(uv.y) + (fibre - 0.5) * 0.009);
                    float bevel = 1.0 - smoothstep(0.001, 0.009, abs(uv.y + 0.111));
                    o.Albedo *= 1.0 + (0.12 * bevel - 0.54 * seam) * clear;
                    o.Albedo = lerp(o.Albedo, o.Albedo * float3(0.79,0.86,0.98), 0.46 + 0.4 * frac(seed));
                    float crack = abs(uv.y - (frac(seed * 1.71) - 0.5) * 0.20 + (fibre - 0.5) * 0.018);
                    o.Albedo *= 1.0 - detail * (1.0 - smoothstep(0.002, 0.007, crack)) *
                                (1.0 - smoothstep(0.03, 0.38, edge)) * 0.62;
                }
                else
                {
                    float level = IN.worldPos.y - width + (fibre - 0.5) * 0.095;
                    float wet = 1.0 - smoothstep(0.10, 0.39, level);
                    o.Albedo *= lerp(float3(1,1,1), float3(0.50,0.66,0.70), wet);
                    o.Albedo = lerp(o.Albedo, float3(0.24,0.34,0.14), wet * smoothstep(0.52,0.82,fibre) * 0.65);
                    o.Specular += wet * 0.05;
                }
            }
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
