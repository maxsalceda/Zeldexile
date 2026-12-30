// The ancient tree of the valley: a modelled araucaria (Art/ArvoreAncia, Tools/Ancia). The wood wears its own painting,
// with the bark of the other trees laid over it near the eye; the crown (ZX_CROWN) is painted by vertex, in the same few
// flat masses as the crowns around it. The soil its roots break open (ZX_SOIL, Tools/Ancia/an_solo.py) is painted like
// the ground of the valley, whose turf it still carries. Wind from Foliage.cginc, light from ToonLighting.
Shader "Zeldexile/AncientTree"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.55,0.6,0.82,1)
        _RimColor ("Rim (alpha = strength)", Color) = (1,1,1,0)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.08
        _Specular ("Specular", Range(0,1)) = 0
        _WindStrength ("Wind Strength", Range(0,2)) = 1
        [NoScaleOffset] _MainTex ("Bark (A: shade of the folds)", 2D) = "white" {}
        [NoScaleOffset] _Relief ("Where the bark looks, in the axes of the tree", 2D) = "gray" {}
        [NoScaleOffset] _BarkTex ("Plates of bark, near the eye", 2D) = "gray" {}
        [NoScaleOffset] _LawnTex ("Soil: colour of the meadow around the tree", 2D) = "green" {}
        [HideInInspector] _LawnSide ("Soil: metres it covers", Float) = 52
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma surface ElderSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:ElderVert
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ ZX_CROWN ZX_SOIL
        #define ZX_FOLIAGE_SURFACE
        #ifndef ZX_CROWN
        #define ZX_MATTER
        #endif
        #include "Foliage.cginc"
        #include "ToonLighting.cginc"
        #ifdef ZX_SOIL
        #include "Meadow.cginc"
        sampler2D _LawnTex;
        float _LawnSide;
        #endif

        sampler2D _MainTex, _Relief, _BarkTex;

        // TEXCOORD0. Wood: xy its place in the painting, z height above the soil (m). Crown: x how much sky reaches it,
        // y how far out on its leaf it is and how light that leaf was painted. Soil: x 0 ground, 1 a thing with its own
        // colour (stone, blade, rootlet), y how much sky reaches it, z how much of it is turf.
        void ElderVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 root = ZxFoliageRoot();
            float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.foliage = float4(v.vertex.xyz, 0);
            o.paint = v.texcoord;
            float3 wind = ZxFoliageWind(root, world, v.color.a);
        #ifdef ZX_CROWN
            // Each head of leaves trembles at its own pace, its tips more than its heart; far away that would only sparkle.
            float breeze = ZxWindAt(world.xz);
            float beat = _Time.y * 2.6 + dot(world, float3(0.83, 0.61, 1.07));
            float stir = (sin(beat) + 0.4 * sin(beat * 2.3 + 1.0)) * (0.35 + breeze) * v.texcoord.y * _WindStrength;
            stir *= 1.0 - smoothstep(40.0, 130.0, distance(world, _WorldSpaceCameraPos));
            wind += float3(_ZxWind.x, 0.55, _ZxWind.y) * stir * 0.075;
        #endif
        #if defined(UNITY_PASS_SHADOWCASTER)
            // The shadow comes from a simpler version of the tree: set back from the sun, it never lies in patches on the
            // very leaves that cast it.
            if (any(unity_LightShadowBias) && _WorldSpaceLightPos0.w == 0.0)
            #ifdef ZX_SOIL
                wind -= _WorldSpaceLightPos0.xyz * 0.02;
            #else
                wind -= _WorldSpaceLightPos0.xyz * lerp(0.12, 1.1, smoothstep(18.0, 34.0, v.vertex.y));
            #endif
        #endif
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, wind);
            o.color = v.color;
        }

        #ifdef ZX_CROWN
        void ElderCrown(Input IN, inout SurfaceOutput o)
        {
            // Same masses, hues and calm as the leaf tufts of the other trees (FoliageSurface.cginc).
            float away = distance(IN.worldPos, _WorldSpaceCameraPos);
            float calm = smoothstep(20.0, 90.0, away);
            float turn = (IN.paint.y - 0.42) * 0.44 * (1.0 - 0.5 * calm);
            float light = IN.paint.x * 0.86 + 0.07 + turn;
            float sunlit = smoothstep(0.55, 0.65, light), deep = 1.0 - smoothstep(0.25, 0.37, light);
            float3 hue = lerp(float3(0.95, 0.99, 0.95), float3(1.10, 1.03, 0.80), sunlit);
            hue = lerp(hue, float3(0.62, 0.79, 0.88), deep);
            o.Albedo *= hue;
            o.Albedo = lerp(dot(o.Albedo, float3(0.30, 0.59, 0.11)), o.Albedo, 0.88) * 0.94;
            zxTurn = turn * 0.7;
            float back = saturate(dot(normalize(IN.worldPos - _WorldSpaceCameraPos), _ZxSunDir.xyz));
            float sun = saturate(_ZxSunDir.y * 4.0) * o.Gloss;
            o.Emission = sun * o.Albedo * (float3(0.05, 0.085, 0.055) + float3(0.30, 0.24, 0.05) * back * back * (0.25 + 0.75 * saturate(light)));
            o.Specular = o.Specular * 0.14 + _ZxWetness * 0.08;
        }
        #elif defined(ZX_SOIL)
        // A direction for each cell, from whole numbers: ZxHash repeats every fifty cells and steps evenly along a row,
        // which up close lines the crumbs up like woven cloth.
        float2 ElderDraw(float2 cell)
        {
            uint2 v = (uint2)(int2)cell * 1664525u + 1013904223u;
            v.x += v.y * 1664525u;
            v.y += v.x * 1664525u;
            v ^= v >> 16u;
            v.x += v.y * 1664525u;
            float2 way;
            sincos((v.x >> 8u) * (6.2831853 / 16777216.0), way.x, way.y);
            return way;
        }

        // Noise of slopes, with its own slope in yz.
        float3 ElderGrain(float2 p)
        {
            float2 i = floor(p), f = p - i;
            float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
            float2 ga = ElderDraw(i), gb = ElderDraw(i + float2(1, 0)), gc = ElderDraw(i + float2(0, 1)), gd = ElderDraw(i + 1.0);
            float a = dot(ga, f), b = dot(gb, f - float2(1, 0)), c = dot(gc, f - float2(0, 1)), d = dot(gd, f - 1.0), k = a - b - c + d;
            return float3(a + u.x * (b - a) + u.y * (c - a) + u.x * u.y * k,
                          ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd) + du * (u.yx * k + float2(b, c) - a));
        }

        // Loose earth: clods, crumbs and grit piled on each other, each size turned against the last. No outlines
        // (a ring around each reads as cobbles) and none bent by another (it combs the grain into fur).
        float3 ElderCrumbs(float2 p, float fine)
        {
            const float2x2 one = float2x2(0.8, -0.6, 0.6, 0.8), two = float2x2(0.28, 0.96, -0.96, 0.28);
            float3 clods = ElderGrain(p * 3.1), crumbs = ElderGrain(mul(one, p) * 8.3 + 7.7), grit = ElderGrain(mul(two, p) * 21.0 + 2.3) * fine;
            float2 slope = clods.yz * (3.1 * 0.80) + mul(crumbs.yz, one) * (8.3 * 0.36) + mul(grit.yz, two) * (21.0 * 0.12);
            return float3(0.5 + clods.x * 0.80 + crumbs.x * 0.36 + grit.x * 0.12, slope);
        }

        void ElderSoil(Input IN, inout SurfaceOutput o)
        {
            float3 w = IN.worldPos;
            zxCornered = 0;
            zxCleft = IN.paint.y;
            UNITY_BRANCH
            if (IN.paint.x < 0.5)
            {
                // The same brush as Terrain.shader, so the turf that climbs the bank is the turf of the meadow.
                float warm;
                float patch = ZxGroundPatch(w.xz, warm);
                float2 uv = float2(dot(w.xz, float2(0.85, 0.53)), dot(w.xz, float2(-0.53, 0.85)));
                float footprint = max(length(ddx(uv)), length(ddy(uv)));
                float3 up = normalize(IN.worldNormal + float3(0, 1.5, 0));
                // The turf does not end in a line: it frays into threads over the loose earth.
                float2 thread = float2(uv.x * 1.7 + uv.y * 0.6, uv.y * 1.7 - uv.x * 0.6);
                float fray = (ZxNoise(thread * 4.1) - 0.5) * 0.75 + (ZxNoise(thread * 13.0 + 3.1) - 0.5) * 0.55 * (1.0 - smoothstep(0.02, 0.08, footprint));
                float sod = IN.paint.z + fray * smoothstep(0.0, 0.25, IN.paint.z) * (1.0 - smoothstep(0.80, 1.0, IN.paint.z));
                float soft = clamp(footprint * 3.0, 0.05, 0.4);
                float turf = smoothstep(0.5 - soft, 0.5 + soft, sod);
                float3 lawn = tex2D(_LawnTex, IN.foliage.xz / _LawnSide + 0.5).rgb;
                float3 soil = ZxMeadow(w, up, lerp(IN.color.rgb, lawn, turf), uv, footprint, patch, warm);
                // The mat of grass has a thickness: the earth right under its edge is in its shade.
                soil *= 1.0 - 0.34 * smoothstep(0.12, 0.46, sod) * (1.0 - turf);
                // Bare earth: crumbs with their own light and shade, and a warmth the blue of the shadow does not drown.
                float bare = 1.0 - turf;
                UNITY_BRANCH
                if (bare > 0.0)
                {
                    float fine = 1.0 - smoothstep(0.006, 0.02, footprint), near = 1.0 - smoothstep(0.02, 0.07, footprint);
                    float3 heap = ElderCrumbs(uv, fine);
                    float high = heap.x;
                    float2 slope = clamp(heap.yz * 0.10, -0.75, 0.75);
                    float grain = (smoothstep(0.24, 0.72, high) - 0.55) * lerp(0.30, 0.62, near);
                    soil *= lerp(1.0, float3(1.17, 1.02, 0.82) * (1.0 + grain), bare);
                    zxLean = -(slope.x * float3(0.85, 0, 0.53) + slope.y * float3(-0.53, 0, 0.85)) * bare * near;
                }
                o.Albedo = soil * _Color.rgb * ZxContactShade(w, up) * lerp(1.0, 0.68, _ZxWetness);
            }
            o.Albedo *= lerp(0.30, 1.0, IN.paint.y);
            o.Specular *= 0.5 * IN.paint.y;
        }
        #else
        void ElderWood(Input IN, inout SurfaceOutput o)
        {
            float3 n = normalize(IN.worldNormal);
            float3 bent = normalize(mul((float3x3)unity_ObjectToWorld, tex2D(_Relief, IN.paint.xy).xyz * 2.0 - 1.0) + n * 0.01);
            float open = tex2D(_MainTex, IN.paint.xy).a;
            float away = distance(IN.worldPos, _WorldSpaceCameraPos);
            zxLean = (bent - n) * lerp(1.2, 0.0, smoothstep(40.0, 230.0, away));
            zxCleft = open;
            zxCornered = 1.0 - smoothstep(30.0, 44.0, away);

            // Plates of bark, laid around the trunk and out along the roots, only where the eye is close enough to miss them.
            float close = 1.0 - smoothstep(9.0, 30.0, away);
            UNITY_BRANCH
            if (close > 0.0)
            {
                float3 p = IN.foliage.xyz;
                float r2 = max(dot(p.xz, p.xz), 1.0), r = sqrt(r2);
                float2 at = float2(atan2(p.z, p.x) * 3.5014, (p.y * 0.9 - r) * 0.20);
                float3 px = ddx(p), py = ddy(p);
                float2 dx = float2((p.x * px.z - p.z * px.x) / r2 * 3.5014, (px.y * 0.9 - dot(p.xz, px.xz) / r) * 0.20);
                float2 dy = float2((p.x * py.z - p.z * py.x) / r2 * 3.5014, (py.y * 0.9 - dot(p.xz, py.xz) / r) * 0.20);
                half4 b = tex2Dgrad(_BarkTex, at, dx, dy);
                float moss = saturate((o.Albedo.g - o.Albedo.r) * 14.0);
                float3 plate = lerp(float3(0.90, 0.96, 1.05), float3(1.07, 1.01, 0.95), b.b) * (0.52 + b.r * 0.96) + b.g * 0.22;
                o.Albedo *= lerp(1.0, plate, close * lerp(0.75, 0.35, moss));
            }
            // The foot keeps the damp and the shade of the grass around it.
            o.Albedo *= lerp(0.72, 1.0, open) * lerp(float3(0.60, 0.65, 0.58), 1.0, smoothstep(-0.1, 1.1, IN.paint.z));
            // The heads of leaves keep the sky off the limbs that carry them.
            o.Albedo *= lerp(1.0, float3(0.62, 0.66, 0.72), smoothstep(25.0, 40.0, IN.foliage.y));
            o.Specular *= 0.12;
            o.Alpha = 0.45;
        }
        #endif

        void ElderSurf(Input IN, inout SurfaceOutput o)
        {
        #if defined(UNITY_PASS_SHADOWCASTER)
            if (!any(unity_LightShadowBias))
        #endif
            ZxLodGrain(ZxFoliageRoot(), IN.worldPos);
        #ifdef ZX_CROWN
            ToonSurf(IN, o);
            ElderCrown(IN, o);
        #elif defined(ZX_SOIL)
            ToonSurf(IN, o);
            ElderSoil(IN, o);
        #else
            IN.color.rgb = tex2D(_MainTex, IN.paint.xy).rgb;
            ToonSurf(IN, o);
            ElderWood(IN, o);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
