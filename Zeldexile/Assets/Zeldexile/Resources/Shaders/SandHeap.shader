// Sand that something under it has moved (SandBlast.cs): the ridge that runs ahead of the Ipupiara, the furrow it leaves and the
// ring round the hole it comes out of. It is the sand of the beach (ZxSand), so it has no border: at the edge it breaks up into
// grains. It settles back into the ground by itself.
// Vertex color: r how damp (dug out of the deep), g how dark (the bottom of the hole), a how much of it is there.
// uv: x height over the ground, y how long after _Now it starts to sink; uv2: x seconds it takes to sink.
// The print of a paw comes on a plain sheet: uv2 y is 2 + the way it points (radians), zw the place on it (m, for a paw of size one).
Shader "Zeldexile/SandHeap"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.58,0.64,0.86,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.6)) = 0.32
        _Specular ("Specular", Range(0,1)) = 0
        _SeaLevel ("Height of the sea", Float) = -1000
        _Now ("Clock", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" }
        Offset -1, -1

        CGPROGRAM
        #pragma surface HeapSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:Settle
        #pragma target 4.0
        #define ZX_MATTER
        #include "ToonLighting.cginc"
        #include "Meadow.cginc"
        #include "Sea.cginc"

        float _SeaLevel, _Now;

        void Settle (inout appdata_full v)
        {
            float left = 1.0 - smoothstep(0.0, 1.0, saturate((_Now - v.texcoord.y) / max(v.texcoord1.x, 0.01)));
            v.vertex.y -= v.texcoord.x * (1.0 - left);
            v.normal = normalize(lerp(float3(0, 1, 0), v.normal, 0.15 + 0.85 * left));
            v.color.a *= saturate(left * 1.6);
            v.color.b = 0.0;
            if (v.texcoord1.y > 1.5) v.color = float4(v.texcoord1.zw, v.texcoord1.y, left);
        }

        // ZxNoise loses its grain this far from the middle of the world, and draws lines instead: this one holds.
        float Grain(float2 p)
        {
            float3 q = frac(p.xyx * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float Loose(float2 p)
        {
            float2 i = floor(p), f = p - i;
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Grain(i), Grain(i + float2(1, 0)), f.x), lerp(Grain(i + float2(0, 1)), Grain(i + 1.0), f.x), f.y);
        }

        // How far from the middle of a hollow, in its own size: 1 at its edge.
        float Oval(float2 p, float2 at, float2 size)
        {
            float2 way = normalize(at + float2(0, 0.30));
            p -= at;
            return length(float2(p.x * way.y - p.y * way.x, dot(p, way)) / size);
        }

        // Height of the trodden sand (m) under a paw: a broad sole, four toes spread ahead of it and the cut of a claw before
        // each, the smaller the shallower; round them the lip of what was pushed out. edge: 1 at the border of the hollow.
        float Trodden(float2 p, float left, out float edge)
        {
            float sole = Oval(p, float2(0.0, -0.17), float2(0.29, 0.23));
            p.x = abs(p.x);
            float toes = min(Oval(p, float2(0.108, 0.235), float2(0.092, 0.165)), Oval(p, float2(0.300, 0.115), float2(0.088, 0.155)));
            float claws = min(Oval(p, float2(0.146, 0.50), float2(0.040, 0.17)), Oval(p, float2(0.438, 0.32), float2(0.040, 0.17)));
            edge = min(sole, min(toes, claws));
            float hollow = max(0.095 * (1.0 - smoothstep(0.35, 1.0, sole)), max(0.060 * (1.0 - smoothstep(0.15, 1.0, toes)), 0.030 * (1.0 - smoothstep(0.0, 1.0, claws))));
            return (0.032 * smoothstep(0.75, 1.15, edge) * (1.0 - smoothstep(1.15, 1.80, edge)) - hollow) * left;
        }

        void HeapSurf (Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            zxAt = w;
            zxCornered = 0;
            float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
            float footprint = max(length(ddx(uv)), length(ddy(uv)));
            float crumbs = Loose(w.xz * 9.0) * 0.45 + Loose(w.xz * 31.0 + 4.0) * 0.35 + Loose(w.xz * 83.0) * 0.20;
            float4 mark = float4(IN.color.rg, 0.0, IN.color.a);
            float2 tread = 0;
            if (IN.color.b > 1.5)
            {
                float sine, cosine;
                sincos(IN.color.b - 2.0, sine, cosine);
                float left = IN.color.a;
                float2 p = IN.color.rg + (float2(Loose(w.xz * 4.3), Loose(w.zx * 4.3 + 7.0)) - 0.5) * 0.09 + (float2(Loose(w.xz * 17.0), Loose(w.zx * 17.0 + 7.0)) - 0.5) * 0.022;
                // One sees into the hollow, not a drawing of it.
                float3 look = normalize(_WorldSpaceCameraPos - w);
                float2 along = float2(look.x * cosine - look.z * sine, look.x * sine + look.z * cosine) / max(look.y, 0.22);
                float edge, other, deep = Trodden(p, left, edge);
                deep = Trodden(p + along * min(deep, 0.0) * 0.8, left, edge);
                p += along * min(deep, 0.0) * 0.8;
                float here = Trodden(p, left, edge);
                float2 slope = float2(Trodden(p + float2(0.016, 0), left, other) - here, Trodden(p + float2(0, 0.016), left, other) - here) / 0.016;
                tread = -float2(slope.x * cosine + slope.y * sine, slope.y * cosine - slope.x * sine);
                float hollow = saturate(-here / 0.095);
                mark = float4(0.25 * left + 0.6 * hollow, 0.24 * hollow, 0, saturate(left * 1.5) * (1.0 - smoothstep(1.10, 1.95, edge)));
            }

            clip(mark.a - 0.10 - crumbs * 0.80);
            float cover;
            float3 sand = ZxSand(w, ZX_SAND, 1.0, footprint, w.y - _SeaLevel, ZX_SAND, cover);
            zxLean *= 0.12;
            // Turned sand is loose: clods and grains instead of the ripples of the wind.
            float clods = Loose(w.xz * 5.3 + 2.0) * 0.6 + Loose(w.xz * 14.0) * 0.4, close = 1.0 - smoothstep(0.01, 0.06, footprint);
            sand *= 0.95 + 0.12 * clods + (Loose(w.xz * 58.0) - 0.5) * 0.14 * close;
            zxLean += float3(Loose(w.xz * 7.0) - 0.5, 0, Loose(w.zx * 7.0 + 9.0) - 0.5) * 0.55 + float3(tread.x, 0, tread.y) * 0.85;
            sand *= lerp(float3(1, 1, 1), float3(0.70, 0.66, 0.62), saturate(mark.r));
            sand *= lerp(1.0, 0.36, saturate(mark.g));
            float wet = max(_ZxWetness, w.y - _SeaLevel < 0.75 ? SeaWetSand(w.xz, w.y - _SeaLevel) * 0.8 : 0.0);
            o.Albedo = sand * lerp(1.0, 0.72, wet) * ZxContactShade(w, IN.worldNormal);
            o.Gloss = ZxCloudShadow(w);
            o.Specular = wet * 0.2 * saturate(IN.worldNormal.y);
            o.Alpha = 1;
        }
        ENDCG
    }

    Fallback Off
}
