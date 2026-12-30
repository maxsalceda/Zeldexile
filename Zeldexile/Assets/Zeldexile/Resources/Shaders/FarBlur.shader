Shader "Zeldexile/FarBlur"
{
    // Without the property, Blit hands over the multisampled camera picture unresolved.
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _ZxFarRange; // start (m), 1 / stretch, radius (px)
        float4 _ZxFarLens;  // tangents of half the field of view

        float4 copy(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
            #endif
            float4 c = tex2D(_MainTex, uv);
            // A pixel that is not a number would spread into a black disc: marked here, left out of every average below.
            uint3 power = asuint(c.rgb) & 0x7f800000;
            return any(power == 0x7f800000) ? float4(0, 0, 0, -64) : c;
        }

        // x: how far out of focus, 0 to 1; y: 1 on the open sky. Measured along the ray, so turning the camera changes nothing.
        half2 focus(float2 uv)
        {
            float z = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0));
            float away = LinearEyeDepth(z) * length(float3((uv * 2.0 - 1.0) * _ZxFarLens.xy, 1.0));
            half t = saturate((away - _ZxFarRange.x) * _ZxFarRange.y);
            return half2(t * (2.0 - t), step(0.9998, Linear01Depth(z)));
        }

        static const float2 Disc[12] =
        {
            float2(0.45, 0.0), float2(-0.45, 0.0), float2(0.0, 0.45), float2(0.0, -0.45),
            float2(0.924, 0.383), float2(0.383, 0.924), float2(-0.383, 0.924), float2(-0.924, 0.383),
            float2(-0.924, -0.383), float2(-0.383, -0.924), float2(0.383, -0.924), float2(0.924, -0.383)
        };

        half4 soften(v2f_img i) : SV_Target
        {
            float2 px = abs(_MainTex_TexelSize.xy);
            float4 own = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
            // Grass is not in the depth texture and marks itself with an alpha of 64: one sample in eight still gives 8, and lights that add up stay far below.
            if (own.a > 6.0) return 0;
            half2 here = focus(i.uv);
            // A pixel on the outline of something near keeps its antialiased edge.
            half blur = min(here.x, min(
                min(focus(i.uv + px).x, focus(i.uv - px).x),
                min(focus(i.uv + px * float2(1, -1)).x, focus(i.uv + px * float2(-1, 1)).x)));
            UNITY_BRANCH
            if (blur <= 0.01) return 0;

            float2 reach = px * _ZxFarRange.z * blur;
            half3 sum = own.rgb;
            half total = own.a < -0.5 ? 0.001 : 1, land = 0;
            [unroll] for (int j = 0; j < 12; j++)
            {
                float2 uv = i.uv + Disc[j] * reach;
                half2 there = focus(uv);
                // What is nearer, and sharper, does not bleed into the distance.
                half w = saturate(there.x / blur);
                float4 dab = tex2Dlod(_MainTex, float4(uv, 0, 0));
                w *= w * step(abs(dab.a), 6.0);
                sum += dab.rgb * w;
                total += w;
                land += there.x * (1.0 - there.y);
            }
            // The sky only softens where it meets the land: stars stay points.
            half share = lerp(saturate(blur * 8.0), saturate(land * 0.33), here.y);
            return half4(sum / total, share);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment copy
            ENDCG
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment soften
            ENDCG
        }
    }
}
