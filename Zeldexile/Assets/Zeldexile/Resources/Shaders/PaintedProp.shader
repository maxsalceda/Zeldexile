// A thing modelled and painted outside the game: colour from its texture, metal in the alpha of it.
Shader "Zeldexile/PaintedProp"
{
    Properties
    {
        _MainTex ("Paint (A: metal)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.63,0.68,0.81,1)
        _RimColor ("Rim", Color) = (1,0.86,0.51,0.07)
        _BandSoftness ("Band Softness", Range(0.001,0.3)) = 0.115
        _Specular ("Specular", Range(0,1)) = 0.015
        // 1 on an open box: it darkens towards its bottom.
        _Hollow ("Hollow", Range(0,1)) = 0
        // ZX_VEIL, for what comes out of nowhere: how much of it is there (0 to 1), from its feet up, and how tall it is (m).
        _Veil ("Veil", Range(0,1)) = 1
        _VeilTall ("Veil Height", Float) = 0.4
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface PropSurf Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal vertex:PropVert
        #pragma target 4.0
        #pragma multi_compile_local _ ZX_VEIL
        #define ZX_FOLIAGE_SURFACE
        #define ZX_MATTER
        #include "ToonLighting.cginc"

        sampler2D _MainTex;
        half _Hollow;
        float _Veil, _VeilTall;

        void PropVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            v.color = 1;
            o.color = 1;
            o.foliage = float4(v.texcoord.xy, 0, 0);
            o.paint = float4(v.vertex.xyz, 0);
        }

        void PropSurf(Input IN, inout SurfaceOutput o)
        {
            #if defined(ZX_VEIL)
            float3 there = IN.paint.xyz;
            float ragged = ZxNoise(there.xz * 21.0 + there.y * 9.0) * 0.6 + ZxNoise(there.zx * 57.0 - there.y * 31.0) * 0.4;
            float edge = _Veil * 1.45 - (saturate(there.y / _VeilTall) + ragged * 0.45);
            clip(edge);
            #endif
            fixed4 paint = tex2D(_MainTex, IN.foliage.xy);
            IN.color = float4(paint.rgb, 1);
            ToonSurf(IN, o);
            // Inside the box (metres of the model).
            float3 p = IN.paint.xyz;
            float inside = _Hollow * step(abs(p.x), 0.462) * step(abs(p.z), 0.212) * step(0.05, p.y);
            o.Albedo *= lerp(1.0, lerp(0.50, 1.0, smoothstep(0.06, 0.48, p.y)), inside);
            float3 n = normalize(IN.worldNormal);
            float sky = reflect(-normalize(_WorldSpaceCameraPos - IN.worldPos), n).y;
            half metal = paint.a;
            o.Albedo *= lerp(1.0, 0.80 + 0.40 * smoothstep(-0.32, 0.29, sky), metal);
            o.Specular += 0.20 * metal;
            o.Emission = o.Albedo * ZxAmbientFor(n) * metal * 0.30 * (1.0 - smoothstep(0.037, 0.15, abs(sky - 0.46)));
            #if defined(ZX_VEIL)
            // Its edge glows like paper about to catch.
            o.Emission += float3(0.95, 0.34, 0.06) * (1.0 - smoothstep(0.0, 0.085, edge)) * 0.75;
            #endif
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
