// Andirá-lume: the small bats of the dark, drawn a whole swarm at a time (AndiraSwarm.cs). The wings beat here.
// Vertex: color.a = light of its own; uv = place on the membrane; uv2.x = 0 body, 1 wing, 2 ear; uv2.y = ink line.
Shader "Zeldexile/Andira"
{
    Properties { _Glow ("Glow", Range(0,3)) = 1 }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "Atmosphere.cginc"
        half _Glow;
        // _Flight: x phase of the beat, y how wide it beats, z how folded the wings are, w its own shade
        // _Fate: x turned to dust, y light of the eyes (rises before a dive), z seed
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Flight)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Fate)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 part : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        #define SHOULDER 0.045
        #define WRIST 0.19

        // Two hinges: the arm swings at the shoulder, the hand follows late at the wrist. The tips lag, as in a real bat.
        void Beat(inout float3 p, inout float3 n, float2 part, float4 flight)
        {
            if (part.x > 0.5 && part.x < 1.5)
            {
                float side = p.x < 0.0 ? -1.0 : 1.0, s = abs(p.x), fold = flight.z;
                float inner = clamp(s - SHOULDER, 0.0, WRIST - SHOULDER), outer = max(0.0, s - WRIST);
                float down = sin(flight.x), late = sin(flight.x - 1.05), up = saturate(-cos(flight.x));
                float a = lerp(flight.y * (0.85 * down + 0.12), -1.42, fold), b = a + lerp(flight.y * 0.80 * late - 0.10, -0.62, fold);
                // On the way up the hand closes and is drawn back.
                float close = lerp(1.0 - 0.30 * up * flight.y, 0.42, fold);
                float2 arm = float2(cos(a), sin(a)), hand = float2(cos(b), sin(b));
                float2 q = arm * inner * lerp(1.0, 0.62, fold) + hand * outer * close;
                float bend = saturate(outer * 40.0);
                float2 turn = normalize(lerp(arm, hand, bend));
                float away = p.y - 0.018;
                p.z -= outer * (0.45 * up * flight.y + 0.12 * fold);
                p.x = side * (min(s, SHOULDER) + q.x - turn.y * away);
                p.y = 0.018 + q.y + turn.x * away;
                // Air fills the skin against the stroke.
                float skin = part.y < 0.01 ? 1.0 : 0.0;
                p.y -= skin * 0.10 * s * cos(flight.x) * flight.y * saturate(0.10 - p.z);
                n = normalize(float3(side * (n.x * side * turn.x - n.y * turn.y), n.x * side * turn.y + n.y * turn.x, n.z));
            }
            else if (part.x > 1.5)
            {
                float lift = saturate((p.y - 0.06) * 7.0);
                p.z -= lift * lift * (0.012 + 0.014 * sin(flight.x * 0.5 + 0.7)) * flight.y;
            }
            else p.y += 0.0;
            // The body rises against the stroke.
            p.y -= 0.022 * sin(flight.x - 0.35) * flight.y * (1.0 - flight.z);
        }
        float Dust(float3 local, float4 fate) { return ZxNoise(local.xy * 34.0 + local.z * 21.0 + fate.z * 7.0) - fate.x * 1.06; }
        ENDCG

        Pass
        {
            Name "OUTLINE"
            Cull Front
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Varying { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 local : TEXCOORD1; nointerpolation float4 fate : TEXCOORD2; };
            Varying vert(Vertex v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 flight = UNITY_ACCESS_INSTANCED_PROP(Props, _Flight);
                o.fate = UNITY_ACCESS_INSTANCED_PROP(Props, _Fate);
                o.local = v.vertex.xyz;
                Beat(v.vertex.xyz, v.normal, v.part, flight);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                float3 n = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                float2 side = n.xy / max(1e-4, length(n.xy));
                float px = clamp(0.0035 * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / o.pos.w, 0.0, 2.4 * _ScreenParams.y / 1080.0) * v.part.y;
                o.pos.xy += float2(side.x, side.y * (UNITY_MATRIX_P[1][1] < 0 ? -1 : 1)) * px * 2.0 / _ScreenParams.xy * o.pos.w;
                if (v.part.y < 0.01) o.pos = float4(0, 0, -2, 1);
                return o;
            }
            half4 frag(Varying i) : SV_Target
            {
                if (i.fate.x > 0) clip(Dust(i.local, i.fate));
                return half4(ZxApplyAtmosphere(float3(0.035, 0.025, 0.07), i.world), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Varying
            {
                float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 color : COLOR; float4 uv : TEXCOORD2;
                float3 local : TEXCOORD3; nointerpolation float4 fate : TEXCOORD4; nointerpolation float shade : TEXCOORD5;
            };
            Varying vert(Vertex v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 flight = UNITY_ACCESS_INSTANCED_PROP(Props, _Flight);
                o.fate = UNITY_ACCESS_INSTANCED_PROP(Props, _Fate);
                o.shade = flight.w;
                o.local = v.vertex.xyz;
                Beat(v.vertex.xyz, v.normal, v.part, flight);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.uv = float4(v.uv, v.part);
                return o;
            }
            half4 frag(Varying i, fixed face : VFACE) : SV_Target
            {
                float dust = 1;
                if (i.fate.x > 0) { dust = Dust(i.local, i.fate); clip(dust); }
                float3 v = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.normal);
                bool skin = i.uv.z > 0.5 && i.uv.z < 1.5 && i.uv.x < 8.0 && i.uv.w < 0.01;
                if (dot(n, v) < 0.0 && skin) n = -n;
                ZxEnter(i.world);
                half3 c = i.color.rgb * i.shade;
                half glow = i.color.a;
                if (skin)
                {
                    // Veins branch from the wrist to the edge: the light of the andirá-lume runs in them.
                    float across = frac(i.uv.x), along = i.uv.y;
                    float vein = abs(across - 0.5 + 0.10 * sin(along * 6.0 + floor(i.uv.x) * 2.1));
                    vein = min(vein, abs(across - 0.5 - (along - 0.42) * 0.55) + step(along, 0.42));
                    vein = min(vein, abs(across - 0.5 + (along - 0.55) * 0.60) + step(along, 0.55));
                    float vines = 1.0 - smoothstep(0.010, 0.036, vein * max(along, 0.2));
                    vines *= smoothstep(0.06, 0.22, along) * (1.0 - smoothstep(0.80, 0.97, along));
                    c = lerp(c, half3(0.40, 0.76, 0.96), vines * 0.72);
                    glow = vines * 0.42;
                    // The hem is inked, and thin skin lets light through.
                    c *= lerp(0.30, 1.0, 1.0 - smoothstep(0.955, 0.975, along));
                    c *= 0.86 + 0.18 * ZxNoise(i.uv.xy * float2(9, 14));
                }
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float open = 1.0 - zxRoom, ndl = dot(n, l);
                float lit = smoothstep(-0.10, 0.04, ndl) * open * ZxCloudShadow(i.world);
                half3 col = c * half3(0.80, 0.78, 0.98) * ZxAmbientFor(n) + c * _LightColor0.rgb * lit * 0.62;
                if (skin) col += c * _LightColor0.rgb * open * saturate(-dot(v, l)) * 0.35;
                float rim = smoothstep(0.62, 0.86, 1.0 - saturate(dot(n, v))) * (skin ? 0.0 : 1.0);
                float dark = saturate(1.0 - _ZxSunDir.w * open);
                // The rim keeps the swarm readable against a black wood.
                col += rim * (_ZxSkyHorizon.rgb * 0.20 + half3(0.07, 0.11, 0.17) * dark);
                col += i.color.rgb * (skin ? half3(1.2, 2.4, 1.7) : 1.0) * glow * _Glow * (0.30 + 0.55 * dark) * (0.75 + 0.85 * i.fate.y);
                if (i.fate.x > 0) col += half3(0.46, 0.80, 1.0) * (1.0 - smoothstep(0.0, 0.12, dust)) * 0.9;
                return half4(ZxApplyAtmosphere(col, i.world), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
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
                Beat(v.vertex.xyz, v.normal, v.part, UNITY_ACCESS_INSTANCED_PROP(Props, _Flight));
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            half4 frag(Varying i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
