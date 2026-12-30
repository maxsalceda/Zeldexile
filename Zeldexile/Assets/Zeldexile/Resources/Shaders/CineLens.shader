Shader "Zeldexile/CineLens"
{
    // The lens of the film camera (TeaserCapture only): one plane is sharp, what is nearer or farther opens into discs.
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _ZxCine; // focus (m), radius at infinity (px), share of one exposure

        float4 copy(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
            #endif
            float4 c = tex2D(_MainTex, uv);
            uint3 power = asuint(c.rgb) & 0x7f800000;
            return any(power == 0x7f800000) ? 0 : float4(min(c.rgb, 24.0), c.a);
        }

        float2 disc(float2 uv) // radius in pixels, depth
        {
            float z = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
            return float2(clamp(abs(1.0 - _ZxCine.x / z) - 0.04, 0.0, 1.6) * _ZxCine.y, z);
        }

        float4 lens(v2f_img i) : SV_Target
        {
            float2 px = abs(_MainTex_TexelSize.xy);
            float4 mine = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
            // Grass is not in the depth texture and marks itself with a high alpha (FarBlur.shader): it stays sharp and spills nothing.
            if (mine.a > 6.0) return float4(mine.rgb, 1);
            float2 own = disc(i.uv);
            float3 sum = mine.rgb;
            float total = 1.0, reach = _ZxCine.y * 1.6, angle = 0.0;
            // A spiral outwards: whoever is wide enough to spill this far gives its light here.
            [loop] for (float r = 1.0; r < reach; r += max(0.35, reach * 0.055) / sqrt(r * 0.35 + 1.0))
            {
                angle += 2.39996323;
                float2 uv = i.uv + float2(cos(angle), sin(angle)) * px * r;
                float2 there = disc(uv);
                float4 dab = tex2Dlod(_MainTex, float4(uv, 0, 0));
                float wide = there.y > own.y ? min(there.x, own.x * 2.0) : there.x;
                float m = dab.a > 6.0 ? 0.0 : smoothstep(r - 0.8, r + 0.8, wide);
                sum += lerp(sum / total, dab.rgb, m);
                total += 1.0;
            }
            return float4(sum / total, 1);
        }

        float4 expose(v2f_img i) : SV_Target { return float4(tex2D(_MainTex, i.uv).rgb * _ZxCine.z, 1); }

        // Wardrobe for the camera. Separate the leather and petals from the pale linen,
        // brass fittings and painted seams. The material keeps its modelled folds and ink.
        float4 costume(v2f_img i) : SV_Target
        {
            float4 c = tex2D(_MainTex, i.uv);
            float3 p = c.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                p = LinearToGammaSpace(p);
            #endif
            float v = max(p.r, max(p.g, p.b));
            float warm = smoothstep(.04, .18, p.r - p.b);
            float brass = smoothstep(.64, .83, p.r) * smoothstep(.42, .64, p.g) * warm;
            float ivory = smoothstep(.48, .76, min(p.r, min(p.g, p.b)));
            float3 shade = float3(.055, .066, .15);
            float3 peak = float3(.15, .88, .89);
            if (_ZxCine.x > .5)
            {
                // Guará: midnight blue coat, golden feathers and vermilion cuffs.
                shade = float3(.073, .041, .125);
                peak = _ZxCine.y > .5 ? float3(.16, .58, .85) : float3(1.0, .37, .085);
            }
            else if (_ZxCine.y > .5) peak = float3(.29, .44, .70);
            float3 cloth = lerp(shade, peak, pow(max(0, v), 1.37)) * smoothstep(0, .15, v);
            cloth = lerp(cloth, float3(1.0, .765, .31) * (v + .15), brass);
            cloth = lerp(cloth, p * float3(1, .98, .92), ivory);
            #ifndef UNITY_COLORSPACE_GAMMA
                cloth = GammaToLinearSpace(cloth);
            #endif
            return float4(cloth, c.a);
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
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment lens
            ENDCG
        }
        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment expose
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment costume
            ENDCG
        }
    }
}
