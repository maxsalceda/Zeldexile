Shader "Zeldexile/SunShafts"
{
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _ZxShaftSource;
        half4 _ZxShaftTint;

        half sky(float2 uv)
        {
            float d = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
            #endif
            half3 rgb = tex2D(_MainTex,uv).rgb;
            return step(0.9998,d) * smoothstep(0.46,1.064,dot(rgb,half3(0.46,0.46,0.08)));
        }

        half4 holes(v2f_img i) : SV_Target
        {
            float2 r = (i.uv - _ZxShaftSource.xy) * _ZxShaftSource.zw;
            half glow = exp2(-dot(r,r)*27.0);
            float2 t = _MainTex_TexelSize.xy;
            half s = sky(i.uv+t) + sky(i.uv-t) + sky(i.uv+t*float2(1,-1)) + sky(i.uv+t*float2(-1,1));
            return (0.25 * glow * s).xxxx;
        }

        half4 scatter(v2f_img i) : SV_Target
        {
            float2 span = _ZxShaftSource.xy-i.uv;
            half sum = 0;
            [unroll] for (int j=0;j<16;j++)
                sum += tex2D(_MainTex,i.uv + span*((j+0.5)*0.048)).r;
            return (sum/16).xxxx;
        }

        half4 addLight(v2f_img i) : SV_Target
        {
            float2 span = _ZxShaftSource.xy-i.uv;
            float2 r = span * _ZxShaftSource.zw;
            // Most of the screen is far from the sun: nothing to add there.
            half near = 1.0 - smoothstep(0.021,0.42,dot(r,r));
            UNITY_BRANCH
            if (near <= 0.0) return 0;
            float dist = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(i.uv,0,0)));
            half sum = 0;
            [unroll] for (int j=0;j<6;j++)
                sum += tex2Dlod(_MainTex,float4(i.uv + span*((j+0.5)*0.086),0,0)).r;
            half gain = smoothstep(0.9,6.5,dist) * near;
            return half4(_ZxShaftTint.rgb * (sum * gain/6),0);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment holes
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment scatter
            ENDCG
        }
        Pass
        {
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment addLight
            ENDCG
        }
    }
}
