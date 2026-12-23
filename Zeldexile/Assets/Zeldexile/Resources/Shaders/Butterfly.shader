// Borboletas: duas asas por inseto, dobradas no corpo; voo e batida no vértice, recorte e desenho no pixel.
Shader "Zeldexile/Butterfly"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest+10" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Atmosphere.cginc"

            float _Life;

            // seed: x phase, y pace, z size (m), w reach (m)
            struct Vertex { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varying { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float lift : TEXCOORD2; };

            float3 Path(float t, float4 seed)
            {
                float p = seed.x * 6.283;
                return float3(seed.w * (sin(t * 0.37 + p) + 0.35 * sin(t * 1.13 + p * 2.1)),
                              0.30 * sin(t * 0.61 + p * 1.7) + 0.11 * sin(t * 3.9 + p),
                              seed.w * (cos(t * 0.31 + p * 1.3) + 0.35 * cos(t * 0.97 + p * 3.1)));
            }

            Varying vert(Vertex v)
            {
                Varying o;
                float t = _Time.y * v.seed.y;
                float3 base = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 here = Path(t, v.seed);
                float3 ahead = Path(t + 0.06, v.seed) - here;
                float3 f = normalize(float3(ahead.x, ahead.y * 0.35, ahead.z) + 1e-4);
                float3 r = normalize(cross(float3(0, 1, 0), f));
                float3 up = cross(f, r);
                // Bursts of wingbeats with short glides between them.
                float burst = smoothstep(-0.55, 0.1, sin(t * 1.9 + v.seed.x * 40.0));
                float angle = lerp(0.42, 0.28 + 1.08 * sin(t * 21.0 + v.seed.x * 90.0), burst);
                float range = distance(base + here, _WorldSpaceCameraPos);
                float size = v.seed.z * _Life * (1.0 - smoothstep(44.0, 66.0, range));
                float side = sign(v.uv.x);
                float3 wing = r * (side * cos(angle)) + up * sin(angle);
                float3 world = base + here + (wing * abs(v.uv.x) + f * v.uv.y * 0.78) * size;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.uv = v.uv;
                o.color = v.color;
                o.world = world;
                o.lift = sin(angle);
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float2 p = float2(abs(i.uv.x), i.uv.y);
                // Forewing, hindwing and body.
                float2 a = p - float2(0.50, 0.36);
                a = float2(a.x * 0.87 + a.y * 0.5, a.y * 0.87 - a.x * 0.5);
                float fore = length(a * float2(1.75, 3.0));
                float2 b = p - float2(0.36, -0.38);
                float hind = length(b * float2(2.5, 2.2));
                float wing = min(fore, hind);
                float body = length(p * float2(13.0, 1.55));
                clip(1.0 - min(wing, body));
                float3 c = i.color.rgb;
                c *= 0.82 + 0.35 * (1.0 - wing);
                float edge = smoothstep(0.66, 0.80, wing);
                c = lerp(c, float3(0.09, 0.06, 0.06), edge * i.color.a);
                float dots = 1.0 - smoothstep(0.05, 0.075, length(p - float2(0.78, 0.60)));
                c = lerp(c, float3(0.97, 0.95, 0.86), dots);
                c = lerp(c, float3(0.10, 0.07, 0.06), body < 1.0 ? 1 : 0);
                float3 light = ZxAmbient() * 0.62 + _LightColor0.rgb * (0.42 + 0.14 * i.lift) * ZxCloudShadow(i.world);
                return half4(ZxApplyAtmosphere(c * light, i.world), 1);
            }
            ENDCG
        }
    }
}
