Shader "Zeldexile/Horizon"
{
    Properties
    {
        _LakeLevel ("Lake level", Float) = 20
        // Beside a region with a sea: how much the land south of the border looks like the range there, pale rock and open green.
        _Coast ("Coast", Range(0,1)) = 0
        [NoScaleOffset] _Groves ("Grove shade", 2D) = "black" {}
        _ShadowTint ("Shadow tint", Color) = (0.51,0.59,0.83,1)
        _RimColor ("Rim", Color) = (0,0,0,0)
        _BandSoftness ("Terminator softness", Range(0.01,0.4)) = 0.16
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface MountainSurf Toon noambient nofog noforwardadd finalcolor:ToonFinal
        #pragma target 3.0
        #include "ToonLighting.cginc"

        float _LakeLevel, _Coast;
        sampler2D _Groves;
        float4 _GroveUV;

        void MountainSurf(Input IN, inout SurfaceOutput o)
        {
            float3 p = IN.worldPos;
            float h = p.y - _LakeLevel;
            half3 n = normalize(IN.worldNormal);
            half up = saturate(n.y);
            half rib = IN.color.a;
            // Oblique strata sweep around the rock. The finer pattern follows
            // the fall line so the snow breaks into tongues in sheltered couloirs.
            float bedding = ZxNoise(float2(p.x + 0.55*p.z, h + 0.17*p.x - 0.08*p.z) * float2(0.012,0.055));
            float cracks = ZxNoise((p.xz + float2(0.23,-0.14)*h) * 0.076);
            float wash = ZxNoise(p.xz * 0.011);
            half stone = smoothstep(90,200,h);
            half3 color = IN.color.rgb * (0.86 + 0.24*wash + 0.07*cracks);
            color *= 1.0 + stone * (0.17 * smoothstep(0.49,0.62,bedding) - 0.08);

            // Wind-swept grasses on high banks, blue-green undergrowth along
            // draining gullies. Keep the distant alpine faces clear of meadow detail.
            half shade = tex2D(_Groves, (p.xz + _GroveUV.xy) * _GroveUV.z).r;
            half bank = ZxNoise(p.xz * 0.034 + float2(h,-h) * 0.016);
            half patchiness = wash * 0.46 + bank * 0.28 + cracks * 0.14 + rib * 0.12;
            half meadow = smoothstep(0.46,0.63,patchiness);
            half3 hill = color * lerp(half3(0.49,0.69,0.86),half3(1.34,1.14,0.85),meadow);
            half ledge = smoothstep(0.12,0.23,1.0-up + 0.14*(bedding-0.5) + 0.13*(bank-0.5));
            hill = lerp(hill, half3(0.30,0.34,0.41) * (0.72 + 0.55*bedding), ledge * 0.74);
            color = lerp(hill, color, smoothstep(104,215,h));
            UNITY_BRANCH
            if (_Coast > 0.0)
            {
                half south = _Coast * smoothstep(90.0, -60.0, p.z + 50.0 * (wash - 0.5));
                // Rain has run down the walls: pale limestone in long stains, with turf wherever it can hold.
                float stain = ZxNoise(float2((p.x + p.z) * 0.085 + 0.02 * h, h * 0.012));
                half3 wall = lerp(half3(0.50,0.51,0.49), half3(0.74,0.72,0.64), smoothstep(0.30,0.72,stain)) * (0.86 + 0.22*bedding);
                half3 turf = lerp(half3(0.25,0.47,0.20), half3(0.45,0.64,0.25), smoothstep(0.32,0.68,patchiness));
                half bare = smoothstep(0.21,0.42, 1.0-up + 0.24*(stain-0.5) + 0.14*(cracks-0.5) + 0.10*(rib-0.5));
                half3 range = lerp(turf, wall, bare);
                // Bare foot in the reach of the waves, painted in the corners.
                range = lerp(range, IN.color.rgb, smoothstep(0.16,0.02, IN.color.g - IN.color.r));
                color = lerp(color, range, south * smoothstep(250,150,h));
            }
            color *= 1.0 - 0.66 * shade;

            float snowline = 284 + 53*(wash-0.5) + 35*(cracks-0.5) + 49*(rib-0.5) + 24*n.z;
            float altitude = smoothstep(snowline-10, snowline+10, h);
            float hold = up + 0.14*(cracks-0.5) + 0.09*(bedding-0.5) + 0.13*smoothstep(300,420,h);
            half snow = altitude * smoothstep(0.50,0.62,hold);
            half3 ice = lerp(half3(0.68,0.81,0.96),half3(1.0,0.99,0.96),smoothstep(0.54,0.92,hold));
            color = lerp(color, ice, snow);
            o.Albedo = color * (1.0 - 0.27*_ZxWetness*(1.0-snow));
            o.Gloss = ZxCloudShadow(p);
            o.Specular = 0;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Zeldexile/Toon"
}
