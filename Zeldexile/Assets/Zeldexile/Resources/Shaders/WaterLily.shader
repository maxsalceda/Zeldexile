Shader "Zeldexile/WaterLily"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow tint", Color) = (0.59,0.67,0.82,1)
        _RimColor ("Rim", Color) = (1,0.91,0.62,0.05)
        _BandSoftness ("Band softness", Range(0.001,0.3)) = 0.11
        _Specular ("Specular", Range(0,1)) = 0.075
        _LakeGrid ("Lake grid", Vector) = (0,0,3,0)
        _Waves ("Wave height, scale and speed", Vector) = (0.1,0.22,0.8,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        CGPROGRAM
        #pragma surface ToonSurf Toon noforwardadd addshadow noambient nofog finalcolor:ToonFinal vertex:LilyVert
        #pragma target 3.0
        #include "ToonLighting.cginc"

        float4 _LakeGrid;
        float4 _Waves;

        // Water.shader displaces only the vertices of the lake's grid.
        float LakeWave(float2 xz)
        {
            float t = _Time.y * _Waves.z;
            return (sin(xz.x * _Waves.y + t) * cos(xz.y * _Waves.y * 0.8 + t * 1.3)
                  + 0.5 * sin((xz.x + xz.y) * _Waves.y * 1.7 - t * 0.9)) * _Waves.x;
        }

        // Sample the same A-B-C or A-C-D triangle as RegionWaterBuilder.
        // Evaluating the continuous sine at a pad instead would let it sink
        // through the coarser surface whenever a crest passes between corners.
        float LakeLevel(float2 xz)
        {
            float2 cell = (xz - _LakeGrid.xy) / _LakeGrid.z;
            float2 f = frac(cell);
            float2 a = _LakeGrid.xy + floor(cell) * _LakeGrid.z;
            float2 side = f.x > f.y ? float2(1, 0) : float2(0, 1);
            return LakeWave(a) * (1.0 - max(f.x, f.y))
                 + LakeWave(a + _LakeGrid.z) * min(f.x, f.y)
                 + LakeWave(a + side * _LakeGrid.z) * abs(f.x - f.y);
        }

        void LilyVert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 centre = mul(unity_ObjectToWorld, float4(v.texcoord.x, 0, v.texcoord.y, 1)).xyz;
            float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
            // The entire rosette drifts together. Part gently as the player wades by.
            float drift = sin(_Time.y * 0.84 + dot(centre.xz, float2(0.83, 0.37)));
            float2 delta = centre.xz - _ZxPlayerPos.xz;
            float nearFeet = 1.0 - smoothstep(0.0, 1.20, length(delta));
            nearFeet *= _ZxPlayerPos.w * (1.0 - smoothstep(1.4, 2.0, abs(centre.y - _ZxPlayerPos.y)));
            float3 motion = 0;
            motion.xz = _ZxWind.xy * drift * (0.008 + ZxWindAt(centre.xz) * 0.016) + delta * nearFeet * 0.42;
            motion.y = LakeLevel(world.xz + motion.xz);
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, motion);
            o.color = v.color;
        }
        ENDCG
    }

    Fallback "Diffuse"
}
