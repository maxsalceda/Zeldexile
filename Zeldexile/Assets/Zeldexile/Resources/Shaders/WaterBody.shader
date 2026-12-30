// A body made of water (WaterBody.cs): the same three flat blues and foam as the wave she turns into, over any of the hero's meshes.
// The figure sinks into the floor and spreads where it meets it. Lit by the globals of the sky, since a command buffer draws it too.
Shader "Zeldexile/WaterBody"
{
    Properties
    {
        _WaterTex ("Strands, lace, patches", 2D) = "gray" {}
        _Deep ("Deep", Color) = (0.03,0.22,0.42,1)
        _Mid ("Middle", Color) = (0.08,0.48,0.68,1)
        _Clear ("Clear", Color) = (0.45,0.85,0.92,1)
        _Foam ("Foam", Color) = (0.96,0.99,1,1)
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Atmosphere.cginc"

    sampler2D _WaterTex;
    fixed4 _Deep, _Mid, _Clear, _Foam;
    float _ZxBodySink, _ZxBodyFloor, _ZxBodyCover;
    float4 _ZxBodyMiddle;

    float3 ZxBody(float4 vertex, float3 normal)
    {
        float3 p = mul(unity_ObjectToWorld, vertex).xyz;
        float wet = saturate(_ZxBodySink * 0.8);
        p += normal * (0.010 + wet * (0.012 + 0.012 * sin(p.y * 17.0 + _Time.y * 13.0)));
        p.y -= _ZxBodySink;
        // It pours: wide at the floor, drawn in above it.
        float up = max(0.0, p.y - _ZxBodyFloor);
        p.xz = _ZxBodyMiddle.xz + (p.xz - _ZxBodyMiddle.xz) * (1.0 + wet * (0.9 * exp(-up * 7.0) - 0.12));
        return p;
    }

    // How far up the figure a point was before it sank, torn by the water itself.
    void ZxCut(float3 world, out float edge)
    {
        float noise = tex2D(_WaterTex, float2(world.x + world.z, world.y) * 0.55).r;
        edge = _ZxBodyCover - ((world.y - _ZxBodyFloor) / 1.95 + (noise - 0.5) * 0.34);
        clip(edge);
        clip(world.y - _ZxBodyFloor + 0.02);
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = ZxBody(v.vertex, o.normal);
                o.pos = UnityWorldToClipPos(o.world);
                // The hair is drawn a few centimetres nearer than it is (ToonOutlineTextured, _Lift): the shell goes in front of it.
                float3 eye = normalize(_WorldSpaceCameraPos - o.world);
                float4 near = UnityWorldToClipPos(o.world + eye * 0.065);
                o.pos.z = near.z / near.w * o.pos.w;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float edge;
                ZxCut(i.world, edge);
                float3 n = normalize(i.normal);
                float3 eye = normalize(_WorldSpaceCameraPos - i.world);
                float2 flow = float2(0.0, _Time.y * 0.55);
                float3 side = abs(n);
                float2 p = (side.x > side.z ? i.world.zy : i.world.xy) * float2(0.9, 0.42) + flow;
                float mass = tex2D(_WaterTex, p).r;
                float fine = tex2D(_WaterTex, p * float2(2.1, 1.6) + 0.37).g;
                float strands = 0.55 * mass + 0.45 * fine;
                float rim = 1.0 - saturate(dot(n, eye));
                float lit = dot(n, normalize(_ZxSunDir.xyz + float3(0, 1e-4, 0)));
                float tone = 0.36 + 0.24 * lit + (strands - 0.5) * 0.65;
                float3 c = lerp(_Deep.rgb, _Mid.rgb, smoothstep(0.24, 0.29, tone));
                c = lerp(c, _Clear.rgb, smoothstep(0.52, 0.57, tone));
                float white = max(smoothstep(0.66, 0.72, rim + (strands - 0.5) * 0.35), smoothstep(0.80, 0.84, strands) * 0.6);
                // It mirrors the sky and glints like the wave it becomes.
                float3 r = reflect(-eye, normalize(n + float3(mass - 0.5, 0.0, fine - 0.5) * 0.7));
                float3 sky = lerp(_ZxSkyHorizon.rgb, _ZxSkyZenith.rgb, saturate(r.y * 1.4));
                c = lerp(c, sky, (0.12 + 0.60 * rim * rim) * smoothstep(-0.3, 0.1, r.y));
                white = max(white, smoothstep(0.93, 0.95, dot(r, normalize(_ZxSunDir.xyz + float3(0, 1e-4, 0)))) * _ZxSunDir.w);
                // Foam where it ends and where it meets the floor.
                white = max(white, smoothstep(0.075, 0.045, edge));
                white = max(white, smoothstep(0.16, 0.10, i.world.y - _ZxBodyFloor + (mass - 0.5) * 0.12) * saturate(_ZxBodySink * 3.0));
                c = lerp(c, _Foam.rgb, white);
                float3 sun = lerp(ZxAmbientOut() * float3(0.86, 0.92, 1.0), max(_ZxSunColor.rgb, 0.001) / max(1.0, max(_ZxSunColor.r, max(_ZxSunColor.g, _ZxSunColor.b))), 0.55 * saturate(_ZxSunDir.w));
                c *= sun;
                return float4(ZxApplyAtmosphere(c, i.world), 1.0);
            }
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
            #pragma target 3.0
            #pragma multi_compile_shadowcaster

            struct shadow
            {
                V2F_SHADOW_CASTER;
                float3 world : TEXCOORD1;
            };

            shadow vert (appdata_base v)
            {
                shadow o;
                float3 normal = UnityObjectToWorldNormal(v.normal);
                o.world = ZxBody(v.vertex, normal);
                v.vertex = mul(unity_WorldToObject, float4(o.world, 1.0));
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            fixed4 frag (shadow i) : SV_Target
            {
                clip(i.world.y - _ZxBodyFloor + 0.02);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
