// The Geleca do Aguapé: a body of gel you can see through. The far wall is drawn first (deep color, with the crescent
// of light the gel gathers on the side away from the sun), then the near wall (thin in the middle, dense at the edge,
// with the painted highlight), then an ink line around the silhouette only. The body trembles by itself.
// _Hurt flashes, _Frost and _Burn show the elements, _Fade lets it run back into the ground.
Shader "Zeldexile/Slime"
{
    Properties
    {
        _Color ("Light Color", Color) = (0.42,0.93,0.80,1)
        _Deep ("Deep Color", Color) = (0.05,0.44,0.56,1)
        _Opacity ("Opacity (middle)", Range(0,1)) = 0.46
        _RimOpacity ("Opacity (edge)", Range(0,1)) = 0.94
        _OutlineColor ("Outline Color (A: strength)", Color) = (0.03,0.21,0.28,0.85)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.011
        _Wobble ("Wobble", Range(0,3)) = 1
        _Phase ("Phase", Float) = 0
        _Hurt ("Hurt", Range(0,1)) = 0
        _Frost ("Frost", Range(0,1)) = 0
        _Burn ("Burn", Range(0,1)) = 0
        _Fade ("Fade", Range(0,1)) = 1
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "Atmosphere.cginc"

    fixed4 _Color, _Deep, _OutlineColor;
    half _Opacity, _RimOpacity, _OutlineWidth, _Wobble, _Phase, _Hurt, _Frost, _Burn, _Fade;

    // The tremble of the gel: nothing at the base, which sits on the ground, more toward the top.
    float3 ZxJelly(float3 p, float3 n, float height)
    {
        float t = _Time.y * 2.6 + _Phase;
        float w = sin(t + p.y * 7.0) * 0.55 + sin(t * 1.7 + p.x * 9.0 + p.z * 6.0) * 0.45;
        return p + n * (w * 0.020 * _Wobble * smoothstep(0.04, 0.5, height));
    }

    struct v2f
    {
        float4 pos : SV_POSITION;
        float3 world : TEXCOORD0;
        float3 normal : TEXCOORD1;
        float height : TEXCOORD2;
    };

    v2f ZxBody(appdata_base v, float grow)
    {
        v2f o;
        float3 p = ZxJelly(v.vertex.xyz, v.normal, v.texcoord.y);
        o.normal = UnityObjectToWorldNormal(v.normal);
        o.world = mul(unity_ObjectToWorld, float4(p, 1)).xyz + o.normal * grow;
        o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1));
        o.height = v.texcoord.y;
        return o;
    }

    float3 ZxGelLight(float3 n, float band)
    {
        return ZxAmbientFor(n) * 0.62 + _LightColor0.rgb * (0.28 + 0.52 * band);
    }

    float3 ZxGelStates(float3 c, float3 light)
    {
        c = lerp(c, float3(0.72, 0.88, 0.98) * light, _Frost * 0.8);
        c += float3(1.0, 0.36, 0.08) * _Burn * 0.45;
        c += float3(1.0, 0.92, 0.82) * _Hurt * 0.7;
        return c;
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        // The far wall, seen through the body.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            v2f vert (appdata_base v) { return ZxBody(v, 0); }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 light = ZxGelLight(-n, 0.35);
                float3 c = lerp(_Deep.rgb, _Color.rgb, 0.18 + 0.20 * i.height) * light;
                // Light crosses the gel and gathers on the wall away from the sun.
                float gather = smoothstep(0.30, 0.72, dot(n, -l) + 0.25 * (1.0 - i.height));
                c += _Color.rgb * _LightColor0.rgb * gather * 0.55;
                c = ZxGelStates(c, light);
                float a = lerp(_Opacity * 0.9, 0.95, _Frost) * _Fade;
                return fixed4(ZxApplyAtmosphere(c, i.world), a);
            }
            ENDCG
        }

        // The near wall. It marks the stencil so the ink line stays outside the body.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 5 Comp Always Pass Replace }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            v2f vert (appdata_base v) { return ZxBody(v, 0); }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float facing = saturate(dot(n, v));
                float edge = pow(1.0 - facing, 2.0);
                float ndl = dot(n, l);
                float band = smoothstep(-0.10, 0.10, ndl);
                float3 light = ZxGelLight(n, band);

                float3 c = lerp(_Deep.rgb, _Color.rgb, smoothstep(0.0, 0.9, i.height) * 0.72 + 0.28 * saturate(ndl * 0.5 + 0.5)) * light;
                // Against the sun the whole body lights up from inside.
                c += _Color.rgb * _LightColor0.rgb * pow(saturate(dot(v, -l)), 3.0) * 0.35;
                c += lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, band) * edge * 0.30;
                float a = lerp(_Opacity, _RimOpacity, saturate(edge * 1.25));

                // The painted highlight: a soft window up and to the left, and its small companion.
                float3 nv = mul((float3x3)UNITY_MATRIX_V, n);
                float2 q = nv.xy - float2(-0.36, 0.52);
                q = float2(q.x * 0.94 + q.y * 0.34, q.y * 0.94 - q.x * 0.34) / float2(0.21, 0.105);
                float shine = 1.0 - smoothstep(0.78, 1.0, length(q));
                shine = max(shine, 1.0 - smoothstep(0.65, 1.0, length((nv.xy - float2(-0.62, 0.20)) / 0.055)));
                float bright = saturate(dot(_LightColor0.rgb, float3(0.4, 0.4, 0.4)) + 0.25);
                c = lerp(c, bright.xxx, shine * 0.88);
                a = max(a, shine * 0.90);

                c = ZxGelStates(c, light);
                a = max(lerp(a, 0.95, _Frost), _Hurt * 0.8) * _Fade;
                return fixed4(ZxApplyAtmosphere(c, i.world), a);
            }
            ENDCG
        }

        // The ink line: a larger shell, only where the body itself was not drawn.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 5 Comp NotEqual }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            v2f vert (appdata_base v)
            {
                // Never thinner than about a pixel and a half, never a thick ring far away.
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float depth = max(0.1, -mul(UNITY_MATRIX_V, float4(world, 1)).z);
                float px = depth / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5);
                return ZxBody(v, clamp(_OutlineWidth, px * 1.4 * ZxFiner(), px * 4.5 * ZxFiner()));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 c = lerp(_OutlineColor.rgb, _Deep.rgb * 0.5, 0.35) * (ZxAmbient() * 0.7 + _LightColor0.rgb * 0.3);
                c = ZxGelStates(c, 1.0);
                return fixed4(ZxApplyAtmosphere(c, i.world), _OutlineColor.a * _Fade);
            }
            ENDCG
        }

        // Leaves the stencil as it was, for the next Geleca on screen.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            ZWrite Off
            ColorMask 0
            Stencil { Ref 0 Comp Always Pass Replace }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            v2f vert (appdata_base v) { return ZxBody(v, 0); }
            fixed4 frag (v2f i) : SV_Target { return 0; }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster

            struct shadow { V2F_SHADOW_CASTER; };

            shadow vert (appdata_base v)
            {
                shadow o;
                v.vertex.xyz = ZxJelly(v.vertex.xyz, v.normal, v.texcoord.y);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            fixed4 frag (shadow i) : SV_Target
            {
                clip(_Fade - 0.5);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
