// Foam thrown up by falling water: puffs with torn edges that thin out as they age, lit from above,
// soft where they meet the ground. The same shader draws dense splashes and faint mist (_Density, _Edge).
Shader "Zeldexile/WaterMist"
{
    Properties
    {
        _WaterTex ("Strands, lace, patches", 2D) = "gray" {}
        _Density ("Density", Range(0,1)) = 0.9
        _Edge ("Edge Softness", Range(0.02,1)) = 0.2
        _Contact ("Soft Contact (m)", Float) = 0.35
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Atmosphere.cginc"

            sampler2D _WaterTex;
            float _Density, _Edge, _Contact;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0; // corner, stable random
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 world : TEXCOORD1; // w eye depth
                float4 screen : TEXCOORD2;
                float3 light : TEXCOORD3;
                float3 shade : TEXCOORD4;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(world);
                o.world = float4(world, -UnityWorldToViewPos(world).z);
                o.screen = ComputeScreenPos(o.pos);
                o.color = v.color;
                o.uv = v.uv;
                float sun = ZxCloudShadow(world);
                float3 ambient = ZxAmbientFor(float3(0, 1, 0));
                o.light = lerp(ambient, _LightColor0.rgb, 0.25 + 0.75 * sun);
                o.shade = lerp(ambient, o.light, 0.45) * float3(0.80, 0.90, 0.93);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 q = i.uv.xy * 2.0 - 1.0;
                float4 tex = tex2D(_WaterTex, i.uv.xy * 0.30 + i.uv.zw + float2(0, _Time.y * 0.05));
                float body = 1.0 - length(q) + (tex.a - 0.5) * 0.85 + (tex.b - 0.5) * 0.16;
                // Ageing eats the puff from the rim instead of only fading it.
                float a = smoothstep(0.0, _Edge, body - (1.0 - i.color.a) * 0.62 - 0.12);
                a *= _Density * saturate(i.color.a * 2.2) * (1.0 - smoothstep(0.82, 1.0, length(q)));
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                a *= smoothstep(0.0, _Contact, scene - i.world.w) * smoothstep(0.45, 2.2, i.world.w);
                // Lumps: the upper side of each one is lit, the lower side keeps a cool shade.
                float above = tex2D(_WaterTex, i.uv.xy * 0.30 + i.uv.zw + float2(0, _Time.y * 0.05 + 0.04)).a;
                float lump = 0.46 + q.y * 0.42 + (tex.a - above) * 2.6 + (tex.b - 0.5) * 0.2;
                float3 c = lerp(i.shade, i.light, smoothstep(0.12, 0.72, lump)) * i.color.rgb;
                return float4(ZxApplyAtmosphere(c, i.world.xyz), a);
            }
            ENDCG
        }
    }
}
