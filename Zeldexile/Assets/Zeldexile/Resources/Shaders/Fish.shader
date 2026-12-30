// Bichos do lago, desenhados aos montes de uma vez (LakeLife.cs). O nado inteiro acontece aqui, no vértice:
// _Motion 0 = peixe (a onda corre do pescoço à cauda), 1 = arraia (a beira do disco ondula), 2 = tartaruga (remadas).
Shader "Zeldexile/Fish"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Skin", 2D) = "white" {}
        _Motion ("Motion (0 fish, 1 ray, 2 turtle)", Float) = 0
        _Gloss ("Gloss", Range(0,2)) = 1
        // rgb over the grey of the skin, alpha how much of it: the silver of the fish of the sea. 0 = the skin as painted.
        _Dress ("Dress", Color) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "Atmosphere.cginc"

        sampler2D _MainTex;
        float _Motion, _Gloss;
        half4 _Dress;
        // x phase of the stroke, y how hard it swims, z how much it bends into a turn, w its own shade
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Swim)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };

        // Space of the body: nose at z +0.5, tip of the tail at z -0.5.
        void Swim(inout float3 p, inout float3 n, float4 color, float4 swim)
        {
            float phase = swim.x, hard = swim.y, tip = color.g, side = p.x < 0.0 ? -1.0 : 1.0;
            if (_Motion < 0.5)
            {
                float s = 0.5 - p.z;
                float wide = (0.008 + 0.105 * s * s) * hard, turn = phase - s * 5.2;
                float shift = wide * sin(turn), slope = 0.21 * s * hard * sin(turn) - wide * 5.2 * cos(turn);
                float past = s - 0.32;
                shift += swim.z * 0.42 * past * past;
                slope += swim.z * 0.84 * past;
                if (color.r > 0.75) p.x += tip * 0.010 * sin(phase * 1.4 - s * 21.0 + p.y * 16.0);
                else if (color.r > 0.25)
                {
                    float beat = sin(phase * 0.55 + side * 0.6 + s * 4.0);
                    p.y += tip * 0.020 * beat;
                    p.x += side * tip * 0.012 * beat;
                }
                // Each slice of the body turns with the curve: ds = -dz.
                p.z += p.x * slope;
                p.x += shift;
                n = normalize(float3(n.x - n.z * slope, n.y, n.z + n.x * slope));
            }
            else if (_Motion < 1.5)
            {
                if (color.r > 0.25) p.x += tip * tip * 0.12 * sin(phase * 0.5 + p.z * 3.0) + swim.z * tip * tip * 0.18;
                else
                {
                    float w = tip * tip, a = phase + p.z * 7.5;
                    p.y += w * (0.105 * hard * sin(a) + 0.035 * hard);
                    p.x *= 1.0 - w * 0.06 * hard;
                    n = normalize(n + float3(0, 0, -w * 0.62 * hard * cos(a)));
                }
            }
            else if (color.r > 0.5)
            {
                float front = p.z > 0.0 ? 1.0 : 0.0;
                float a = phase + (1.0 - front) * 2.4;
                float beat = sin(a) * hard;
                p.y += tip * lerp(0.12, 0.30, front) * beat;
                p.z += tip * lerp(0.07, 0.13, front) * cos(a) * hard;
                p.x -= side * tip * tip * 0.09 * abs(beat);
                n = normalize(n - float3(side * tip * 0.7 * beat, 0, 0));
            }
            else if (color.r > 0.1) p.x += tip * tip * (0.05 * sin(phase * 0.23) + swim.z * 0.10);
        }
        ENDCG

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Varying
            {
                float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float shade : TEXCOORD3;
            };

            Varying vert(Vertex v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 swim = UNITY_ACCESS_INSTANCED_PROP(Props, _Swim);
                Swim(v.vertex.xyz, v.normal, v.color, swim);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.shade = swim.w;
                return o;
            }

            half4 frag(Varying i, fixed face : VFACE) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 n = normalize(i.normal) * (face > 0 ? 1.0 : -1.0);
                float3 l = normalize(_WorldSpaceLightPos0.xyz + float3(0, 0.6, 0));
                half3 skin = tex2D(_MainTex, i.uv).rgb * i.shade;
                skin = lerp(skin, (dot(skin, half3(0.3, 0.5, 0.2)) * 0.8 + 0.16) * _Dress.rgb, _Dress.a);
                float lit = smoothstep(-0.20, 0.42, dot(n, l));
                half3 c = skin * (ZxAmbientFor(n) * 0.78 + _LightColor0.rgb * (0.16 + 0.52 * lit));
                // Wet flanks flash when they turn to the light; the outline catches the glow of the water.
                float flash = pow(saturate(dot(n, normalize(l + v))), 22.0);
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                c += (skin * 0.7 + 0.3) * _LightColor0.rgb * (flash * 0.42 * _Gloss * lit);
                c += ZxAmbient() * (skin * 0.4 + 0.12) * (rim * (0.5 + 0.5 * n.y) * 0.75);
                return half4(ZxApplyAtmosphere(c, i.world), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing

            struct Varying { V2F_SHADOW_CASTER; };

            Varying vert(Vertex v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                Swim(v.vertex.xyz, v.normal, v.color, UNITY_ACCESS_INSTANCED_PROP(Props, _Swim));
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            half4 frag(Varying i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
