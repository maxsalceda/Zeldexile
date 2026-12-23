// The pool of the cave. Vertex colour: r depth / 6 m, g sky, b torches and crystals over it (baked).
Shader "Zeldexile/CavePool"
{
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half4 mark : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.mark = v.color;
                return o;
            }
            float Ripple(float2 p)
            {
                float t = _Time.y;
                return ZxNoise(p * 0.9 + t * 0.16) * 0.55 + ZxNoise(p * 2.3 - t * 0.21) * 0.30 + ZxNoise(p * 5.1 + t * 0.33) * 0.15;
            }
            half4 frag(v2f i) : SV_Target
            {
                float depth = i.mark.r * 6.0;
                clip(depth - 0.004);
                float2 p = i.world.xz;
                float e = 0.12, h = Ripple(p);
                float3 n = normalize(float3((h - Ripple(p + float2(e, 0))) * 0.9, 1.0, (h - Ripple(p + float2(0, e))) * 0.9));
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                bool under = view.y < 0.0;
                float fresnel = 0.03 + 0.97 * pow(1.0 - saturate(abs(dot(n, view))), 5.0);
                float3 baked = i.mark.gbb;
                float day = lerp(0.18, 1.0, _ZxSunDir.w);
                // Turquoise from the lit bottom, deep blue where it falls away.
                float3 body = lerp(float3(0.13, 0.62, 0.66), float3(0.015, 0.20, 0.37), smoothstep(0.3, 4.6, depth));
                float glow = 0.34 + i.mark.g * 1.05 * day + i.mark.b * 0.55;
                float3 r = reflect(-view, n);
                // The well of light and the warm walls slide over the surface.
                float well = smoothstep(0.90, 0.985, r.y) * (0.20 + 0.95 * day);
                float3 room = float3(0.055, 0.10, 0.14) + float3(0.34, 0.20, 0.09) * smoothstep(0.42, 0.05, abs(r.y - 0.16)) * ZxNoise(r.xz * 5.0 + 3.0);
                float3 c = lerp(body * glow, room + well * float3(0.80, 0.95, 1.0), under ? 0.15 : saturate(fresnel + well * 0.55));
                float rim = 1.0 - smoothstep(0.02, 0.16 + 0.10 * h, depth);
                c += rim * float3(0.30, 0.42, 0.42) * glow * 0.5;
                float a = saturate(0.20 + (1.0 - exp(-depth * 0.75)) * 0.70 + fresnel * 0.5);
                return half4(ZxApplyAtmosphere(c, i.world), under ? 0.55 : a);
            }
            ENDCG
        }
    }
}
