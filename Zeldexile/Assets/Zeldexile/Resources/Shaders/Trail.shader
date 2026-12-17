Shader "Zeldexile/Trail"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.58,0.64,0.86,1)
        _RimColor ("Rim", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.6)) = 0.32
        _Specular ("Specular", Range(0,1)) = 0
        [HideInInspector] _Hearth ("Hearth XZ", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface TrailSurf Toon fullforwardshadows noambient nofog finalcolor:ToonFinal vertex:TrailVert
        #pragma target 3.0
        #define ZX_FOLIAGE_SURFACE
        #include "ToonLighting.cginc"
        float4 _Hearth;

        // RGB is the meadow below, A the baked shade on the soil. Reuse the extra
        // interpolator for distance across, lane drift, camp edge and traffic.
        void TrailVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.color = v.color;
            o.foliage = v.texcoord;
            // The broad drift needs only one sample per vertex. Preserve the radial
            // coordinate for the fire apron and leave the stones alone.
            if (v.texcoord.w >= 0)
                o.foliage.y = ZxNoise(v.vertex.xz * 0.18 + 52.1);
        }

        // Fine strokes on a triangular lattice. Small hash multipliers preserve the
        // fractional part even at the opposite end of a kilometre-long region.
        float ClayHash(float2 p)
        {
            float3 h = frac(p.xyx * float3(0.1031, 0.11369, 0.13787));
            h += dot(h, h.yzx + 19.19);
            return frac((h.x + h.y) * h.z);
        }

        float ClayNoise(float2 p)
        {
            float2 grid = float2(p.x + 0.57735027 * p.y, 1.15470054 * p.y);
            float2 cell = floor(grid);
            float2 q = frac(grid);
            float2 corner = q.x > q.y ? float2(1, 0) : float2(0, 1);
            float3 x = q.x - float3(0, corner.x, 1);
            float3 y = q.y - float3(0, corner.y, 1);
            float3 blend = saturate(1.0 - (x * x + y * y - x * y) * 1.333333);
            blend = blend * blend * blend;
            float3 ink = float3(ClayHash(cell), ClayHash(cell + corner), ClayHash(cell + 1.0));
            return dot(ink, blend) / (blend.x + blend.y + blend.z);
        }

        // Flint and broken limestone pressed flush into the clay. Offset the face,
        // pick a different chamfer at either end and leave larger patches bare.
        float3 Flint(float2 uv, float3 soil, float clump, float pixel)
        {
            float2 tile = uv * float2(2.1, 2.85);
            float seed = ClayHash(floor(tile));
            float2 random = frac(seed * float2(31.75, 93.28)) - 0.5;
            float2 q = frac(tile) - 0.5 - random * 0.39;
            q.x += q.y * random.x * 1.5;
            q.y += q.x * random.y;
            float radius = 0.054 + 0.140 * frac(seed * 18.13);
            float facet = max(abs(q.x) * 0.86 + abs(q.y) * 0.43, abs(q.y) * 1.18 - q.x * 0.26);
            facet = max(facet, abs(q.x + q.y * 0.29) * 0.92 + q.y * random.y);
            float edge = min(0.084, 0.004 + pixel * 1.7);
            float stone = 1.0 - smoothstep(radius - edge, radius + edge, facet);
            float shade = 1.0 - smoothstep(radius, radius + 0.048 + edge, facet + 0.022 * sign(q.y));
            float lit = smoothstep(-0.58, -0.24 + edge, (q.y + q.x * 0.28) / radius);
            float3 colour = lerp(float3(0.59, 0.52, 0.44), float3(0.91, 0.76, 0.56),
                                 smoothstep(-0.32, 0.35, random.x)) * (0.73 + 0.31 * lit);
            float density = smoothstep(0.83, 1.13, seed + clump * 0.69);
            density *= 1.0 - smoothstep(0.013, 0.043, pixel);
            return lerp(soil, lerp(soil * (1.0 - 0.28 * shade), colour, stone), density);
        }

        void TrailSurf(Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            float4 road = IN.foliage;
            float3 albedo = IN.color.rgb;
            float pond = 0.0;
            float wet = _ZxWetness * (1.0 - 0.91 * ZxUnderCanvas(w,0));
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float pixel = max(length(ddx(w)), length(ddy(w)));
            // Gravel already has geometry and per-face colour.
            UNITY_BRANCH
            if (road.w > -1.5)
            {
                float warm;
                float patch = ZxGroundPatch(w.xz, warm);
                float turf = smoothstep(0.015, 0.14, IN.color.g - IN.color.r);
                float3 meadow = IN.color.rgb * patch;
                meadow *= lerp(float3(0.96, 0.94, 1.06),
                    lerp(float3(0.70, 0.92, 1.36), float3(1.05, 1.01, 0.98), warm), turf);
                // Same tussocks as the terrain underneath (Terrain.shader), so the apron leaves no seam.
                float fineTurf = 1.0 - smoothstep(0.05, 0.15, pixel);
                float tussock = ZxNoise(uv * 0.83 + 3.7) * 0.6
                              + lerp(0.5, ZxNoise(uv * float2(2.9, 2.3) - 1.9), fineTurf) * 0.4;
                meadow *= lerp(1.0, lerp(0.82, 1.08, smoothstep(0.27, 0.73, tussock)),
                               turf * (1.0 - smoothstep(0.2, 0.55, pixel)));

                // The same ochre vein continues across the apron, bends and junctions.
                float clay = ZxNoise(uv * float2(0.53, 0.76));
                float brush = ClayNoise(uv * float2(2.82, 5.81) + clay * float2(0.78, -0.93));
                float close = 1.0 - smoothstep(0.035, 0.15, pixel);
                float fine = 1.0 - smoothstep(0.007, 0.037, pixel);
                float stroke = (smoothstep(0.35, 0.68, brush) - 0.5) * close;
                meadow *= 1.0 + stroke * 0.085;
                float grit = 0.0;
                UNITY_BRANCH
                if (fine > 0.0)
                    grit = (ClayNoise(float2(uv.x + 0.67 * uv.y, uv.y - 0.74 * uv.x) *
                                    float2(14.6, 19.8) + brush * float2(1.18, -1.26)) - 0.5) * fine;
                float mottling = (clay - 0.5) * 0.79 + stroke * 0.21 + grit * 0.24;
                float camp = 1.0 - step(-0.5, road.w);
                float traffic = saturate(road.w);
                float crossroad = lerp(road.x, 2.0, camp);
                float width = min(abs(crossroad), 1.0 + road.z * 0.55);
                float cut = width + mottling * 0.40 + (brush - 0.5) * close * 0.22;
                float foot = 1.0 - smoothstep(0.77, 1.26, cut);
                float border = smoothstep(0.53, 1.08, cut);
                float sod = smoothstep(0.58, 0.92, cut + grit * 0.34) * (1.0 - smoothstep(0.89, 1.30, cut));

                // Broad wheel beds on the old cart road. Uneven use exposes pale clay,
                // leaving intermittent grass down the crown and darker, damp troughs.
                float widthNoise = saturate(road.y);
                float track = abs(crossroad + (widthNoise - 0.5) * 0.19 + mottling * 0.085);
                float lane = track - (0.38 + (clay - 0.5) * 0.12);
                float carts = smoothstep(0.36, 1.0, traffic) * smoothstep(-0.5, 0.8, road.z);
                carts *= 0.38 + 0.62 * smoothstep(0.18, 0.61, widthNoise + 0.43 * mottling);
                float polish = 1.0 - smoothstep(0.074, 0.29, abs(lane));
                float trail = 1.0 - smoothstep(0.09, 0.82, abs(crossroad) + mottling * 0.17);
                float worn = lerp(trail, polish, carts);
                float rim = 1.0 - smoothstep(0.013, 0.064 + pixel, abs(lane + 0.156));
                float groove = 1.0 - smoothstep(0.012, 0.070 + pixel, abs(lane - 0.106));
                float rut = smoothstep(0.22, 0.66, clay + stroke * 0.48) * carts * close;
                float crown = (1.0 - smoothstep(0.028, 0.203, track)) * carts;
                float sprout = crown * smoothstep(0.025, 0.26, mottling + (widthNoise - 0.47) * 0.41);
                float3 soil = lerp(float3(0.530, 0.369, 0.264), float3(0.787, 0.603, 0.414),
                                   saturate(0.45 + mottling * 0.72 + worn * 0.43 - border * 0.37));
                soil *= 1.0 + (0.092 * rim - 0.154 * groove) * rut - 0.05 * crown;
                soil *= 1.0 + 0.069 * stroke + 0.125 * grit;
                soil = lerp(soil, float3(0.48, 0.51, 0.23), sprout * 0.69);

                // Small dry fissures and chips collect off the polished beds. All narrow
                // edges disappear as their width approaches one screen pixel.
                UNITY_BRANCH
                if (close > 0.0)
                {
                    float split = ClayNoise(uv * float2(3.61, 2.53) + clay) - 0.49 + 0.12 * stroke + grit * 0.13;
                    float fissure = 1.0 - smoothstep(0.009, 0.030 + pixel, abs(split));
                    float lip = 1.0 - smoothstep(0.009, 0.026 + pixel, abs(split - 0.045));
                    float dry = smoothstep(0.046, 0.24, mottling) * (1.0 - 0.77 * worn);
                    soil *= 1.0 + (0.073 * lip - 0.20 * fissure) * dry * fine;
                    float clump = saturate(border + 0.16 + mottling * 0.64 - worn * 0.44);
                    soil = Flint(uv, soil, clump, pixel);
                }

                // Singed soil under the hearth, going back to the shared road colour
                // where the short footpath rejoins the worn cart track.
                if (road.z < -0.5)
                {
                    // Measure in world space so the ash stays continuous where the
                    // curved roadway meets the edge of the apron.
                    float charred = 1.0 - smoothstep(0.96, 1.59, distance(w.xz, _Hearth.xy) + mottling * 0.48);
                    float3 ash = lerp(float3(0.19, 0.14, 0.13), float3(0.41, 0.36, 0.31),
                                      saturate(0.36 + grit * 0.76 + brush * 0.49));
                    soil = lerp(soil, ash, charred);
                }
                pond = smoothstep(0.52, 0.86, clay - 0.18 * stroke + 0.16 * groove * carts) * foot;
                soil *= lerp(1.0, patch, 0.72) * IN.color.a;
                soil *= lerp(1.0, 0.75, pond * wet);
                float3 straw = lerp(float3(0.51, 0.48, 0.24), float3(0.66, 0.66, 0.31),
                                    saturate(0.52 + stroke + grit * 0.51));
                meadow = lerp(meadow, straw * patch, sod * 0.54);
                albedo = lerp(meadow, soil, foot);
            }

            float up = saturate(IN.worldNormal.y);
            albedo *= _Color.rgb * ZxContactShade(w, IN.worldNormal);
            o.Albedo = albedo * lerp(1.0, 0.68, wet * (0.4 + 0.6 * up));
            // Water collects in the worn troughs. Its low-angle reflection
            // follows the sky, breaking at the irregular edge of the clay.
            UNITY_BRANCH
            if (wet > 0.12 && pond > 0.05 && pixel < 0.18)
            {
                float2 plane = w.xz + 0.057 * ZxNoise(w.xz * 6.1);
                float pool = smoothstep(0.09,0.64,pond * wet + (ZxNoise(plane*1.6)-0.5)*0.24);
                pool *= smoothstep(0.88,0.994,up) * (1.0-smoothstep(0.05,0.18,pixel));
                float3 sight = normalize(_WorldSpaceCameraPos - w);
                float low = saturate(1-dot(sight,IN.worldNormal));
                float2 cell = plane * 3.1;
                float key = ZxHash(floor(cell));
                float clock = _Time.y * (1.68 + key) + key;
                float phase = frac(clock);
                float2 center = frac(key*float2(31.14,23.82)+floor(clock)*float2(0.28,0.63));
                float r = length(frac(cell)-0.34-center*0.32);
                float ring = 1-smoothstep(0.005,0.039+pixel,abs(r-phase*0.38));
                ring *= _ZxSkyTime.z * (1-phase) * (1-smoothstep(0.009,0.041,pixel));
                float3 reflection = lerp(_ZxSkyZenith.rgb,_ZxSkyHorizon.rgb,low);
                float shine = 0.76 + 0.24*ZxNoise(w.xz * float2(7.1,15.2) - _ZxAirTravel.xy);
                o.Emission = pool * wet * (reflection * shine * (0.041 + 0.36*low*low) +
                    float3(0.32,0.53,0.83) * 0.28 * ring);
            }
            o.Gloss = ZxCloudShadow(w);
            o.Specular = _Specular + wet * up * (0.21 + 0.29 * pond);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Zeldexile/Terrain"
}
