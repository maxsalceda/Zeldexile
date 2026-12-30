// Dormideira-brava, the plant that bites (DormideiraMesh.cs). Its colours are drawn here, in flat shapes with clean edges,
// from the place of each pixel on its part: ribs and saw-toothed leaves, a flushed throat with fanned veins, wine mottles.
// Vertex: uv = place on the part; uv2.x = part, uv2.y = its own number; color.r = ink line, color.g = how open to the sky.
Shader "Zeldexile/Dormideira"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.60,0.66,0.80,1)
        _RimColor ("Rim", Color) = (1,0.94,0.62,0.12)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.06
        _Specular ("Specular", Range(0,1)) = 0.05
        _OutlineColor ("Outline Color", Color) = (0.075,0.055,0.075,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.03)) = 0.0058
        // The throat of this one, from magenta (0) to wine (1).
        _Throat ("Throat", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            fixed4 _OutlineColor;
            float _OutlineWidth;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + 0.004 / max(length(view), 1e-3)), 1));
                float3 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 side = n.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(side);
                side = reach > 1e-6 ? side / reach : float2(0, 0);
                float px = _OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w;
                px = clamp(px, 0.9 * ZxFiner() * saturate(px * 2.4 - 0.12), 3.4 * _ScreenParams.y / 1080.0) * v.color.r;
                pos.xy += side * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = px > 0.01 ? pos : float4(0, 0, -2, 1);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return fixed4(ZxApplyAtmosphere(_OutlineColor.rgb * (0.5 + 0.5 * ZxAmbient()), i.world), 1); }
            ENDCG
        }

        CGPROGRAM
        #pragma surface PlantSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:PlantVert
        #pragma target 3.0
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"

        half _Throat;

        void PlantVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = float4(v.texcoord.xy, v.texcoord1.xy);
            o.paint = float4(v.vertex.xyz, 0);
        }

        // 1 where d is below 0, with an edge one pixel wide.
        float Cut(float d) { float w = max(fwidth(d), 1e-4) * 0.75; return 1.0 - smoothstep(-w, w, d); }

        void PlantSurf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.foliage.xy;
            float part = floor(IN.foliage.z + 0.5), own = IN.foliage.w, open = IN.color.g;
            float t = uv.x, s = uv.y, across = abs(t);
            float3 c = float3(1, 0, 1);
            float shine = 0.0, through = 0.0;

            if (part > 7.5)
            {
                // Leaves: a pale rib, side veins that run to the teeth, a wine edge. Darker above, chalky below.
                float under = step(8.5, part);
                float3 dark = float3(0.150, 0.330, 0.150), mid = float3(0.245, 0.465, 0.175), pale = float3(0.560, 0.690, 0.300);
                float tone = frac(own * 0.37);
                c = lerp(mid, float3(0.330, 0.520, 0.165), tone);
                // The half of the blade next to each side vein is the darker one: a painter's two tones, not a gradient.
                float vein = s * 9.0 - across * 2.1;
                float row = frac(vein);
                c = lerp(c, dark, Cut(0.55 - row) * Cut(across - 0.90) * 0.55);
                c = lerp(c, pale, Cut(min(row, 1.0 - row) - 0.045 * (1.15 - across)) * Cut(across - 0.80) * 0.75);
                c = lerp(c, pale, Cut(across - 0.085 * (1.05 - s)));
                float hem = across + 0.10 * ZxNoise(float2(s * 9.0 + own * 3.1, t * 2.0));
                c = lerp(c, float3(0.470, 0.130, 0.165), Cut(0.94 - hem) * 0.85);
                c = lerp(c, lerp(c, float3(0.520, 0.600, 0.430), 0.55), under);
                shine = 0.10 * (1.0 - under);
                through = 0.38;
            }
            else if (part > 6.5)
            {
                // Calyx: dark behind, the bottom of the throat in front.
                float back = Cut(uv.y - 0.02);
                c = lerp(lerp(float3(0.345, 0.040, 0.130), float3(0.240, 0.025, 0.075), _Throat), float3(0.215, 0.375, 0.130), back);
                c = lerp(c, float3(0.330, 0.510, 0.180), back * Cut(abs(frac(t * 3.2) - 0.5) - 0.17));
            }
            else if (part > 5.5)
            {
                // Dew.
                c = float3(0.960, 0.560, 0.230);
                shine = 1.0;
                through = 0.8;
            }
            else if (part > 4.5)
            {
                // Teeth: wine at the root, ivory to the point.
                c = lerp(float3(0.620, 0.130, 0.190), float3(0.940, 0.880, 0.640), Cut(0.17 - s));
                c = lerp(c, float3(0.800, 0.640, 0.330), Cut(0.17 - s) * Cut(s - 0.30));
                shine = 0.25;
            }
            else if (part > 3.5)
            {
                // Inside: a magenta cup, veins fanned from the hinge, a dark throat and a pale collar under the lip.
                float3 flesh = lerp(float3(0.860, 0.200, 0.360), float3(0.650, 0.110, 0.210), _Throat);
                float3 blood = lerp(float3(0.560, 0.060, 0.205), float3(0.390, 0.040, 0.120), _Throat);
                c = flesh;
                float fan = t * (4.2 + 1.0 * s) + 0.10 * sin(s * 11.0 + t * 5.0);
                float line1 = abs(frac(fan) - 0.5);
                float tip = 0.88 - 0.10 * frac(sin(floor(fan) * 12.9) * 43.7);
                c = lerp(c, blood, Cut(line1 - 0.13 * saturate(1.12 - s)) * Cut(max(s, across) - tip));
                float deep = s + 0.16 * across * across + 0.05 * sin(t * 13.0 + own * 4.0);
                c = lerp(c, blood * 0.62, Cut(deep - 0.24));
                float freckle = ZxNoise(float2(t * 9.0 + own, s * 13.0));
                c = lerp(c, float3(0.980, 0.560, 0.520), Cut(0.80 - freckle) * Cut(0.46 - s));
                float collar = max(across, s) + 0.018 * sin(s * 40.0) * step(s, across);
                c = lerp(c, float3(0.945, 0.690, 0.420), Cut(0.915 - collar));
                shine = 0.55;
                through = 0.55;
            }
            else if (part > 2.5)
            {
                // Lip: lime outside, wine where the teeth sit.
                c = lerp(float3(0.670, 0.770, 0.270), float3(0.700, 0.170, 0.235), Cut(0.52 - t));
                shine = 0.35;
                through = 0.35;
            }
            else if (part > 1.5)
            {
                // Outside: green ribs from the hinge, mottled with wine toward the rim.
                c = float3(0.330, 0.545, 0.175);
                float rib = abs(frac(t * (3.1 - 0.5 * s) + 0.5) - 0.5);
                c = lerp(c, float3(0.545, 0.700, 0.250), Cut(rib - 0.15 * (1.08 - s)));
                float rim = max(across, s * 0.96);
                float spots = ZxNoise(float2(t * 7.0 + own * 5.0, s * 9.0)) * 0.75 + ZxNoise(float2(t * 17.0, s * 21.0 + own)) * 0.25;
                c = lerp(c, float3(0.540, 0.125, 0.190), Cut(1.12 - spots - rim * 0.66));
                shine = 0.05;
                through = 0.30;
            }
            else if (part > 0.5)
            {
                // Thorns, feelers and sepals.
                bool sepal = own > 19.5;
                c = sepal ? float3(0.275, 0.455, 0.160) : float3(0.560, 0.140, 0.180);
                c = lerp(c, sepal ? float3(0.520, 0.140, 0.175) : float3(0.900, 0.780, 0.480), Cut((sepal ? 0.80 : 0.62) - s));
            }
            else
            {
                // Stem: green, flushed above, with long wine dashes.
                c = lerp(float3(0.270, 0.440, 0.165), float3(0.390, 0.520, 0.190), Cut(0.5 - frac(t * 4.0 + 0.10 * sin(s * 9.0))));
                float dash = ZxNoise(float2(t * 11.0 + own * 3.0, s * 13.0));
                c = lerp(c, float3(0.480, 0.110, 0.165), Cut(0.98 - dash - s * 0.42));
                shine = 0.10;
            }

            float3 n = normalize(IN.worldNormal);
            Input dressed = IN;
            dressed.color = float4(c, 1);
            ToonSurf(dressed, o);
            // Down among the leaves less sky gets in; two steps, no smear.
            o.Albedo *= lerp(0.70, 1.0, smoothstep(0.52, 0.66, open));
            o.Specular += shine;

            #ifndef UNITY_PASS_FORWARDADD
            // The sun behind it lights the thin parts through.
            float3 sun = normalize(_WorldSpaceLightPos0.xyz), eye = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float glow = smoothstep(0.10, 0.55, -dot(n, sun)) * (0.45 + 0.55 * saturate(-dot(eye, sun)));
            o.Emission = o.Albedo * _LightColor0.rgb * (glow * through * 0.55 * o.Gloss * (1.0 - zxRoom));
            // Wet flesh and dew catch the sky.
            float edge = smoothstep(0.58, 0.72, 1.0 - saturate(dot(n, eye)));
            o.Emission += ZxAmbientFor(n) * edge * shine * 0.12;
            #endif
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
