// The inside of a well seen through its mouth: each pixel of the lid follows the eye down a shaft of stone.
Shader "Zeldexile/WellShaft"
{
    Properties
    {
        _Radius ("Radius", Float) = 0.515
        _Depth ("Down to the Water", Float) = 7
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex ShaftVert
            #pragma fragment ShaftFrag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Matter.cginc"

            float _Radius, _Depth;

            struct Ray
            {
                float4 pos : SV_POSITION;
                float3 from : TEXCOORD0;
                float3 along : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            Ray ShaftVert(float4 vertex : POSITION)
            {
                Ray o;
                o.pos = UnityObjectToClipPos(vertex);
                o.from = vertex.xyz;
                o.along = vertex.xyz - mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                o.world = mul(unity_ObjectToWorld, vertex).xyz;
                return o;
            }

            fixed4 ShaftFrag(Ray i) : SV_Target
            {
                float3 d = normalize(i.along);
                d.y = min(d.y, -0.02);
                float2 p = i.from.xz * min(1.0, 0.995 * _Radius / max(length(i.from.xz), 0.001));
                float a = max(dot(d.xz, d.xz), 1e-5), b = dot(p, d.xz), c = dot(p, p) - _Radius * _Radius;
                float wall = (sqrt(max(b * b - a * c, 0.0)) - b) / a;
                float water = _Depth / -d.y;
                float3 light = ZxAmbientFor(float3(0, 1, 0));
                float3 color;

                // The wall: courses of cut stone, darker the further down.
                float3 q = float3(p.x, 0, p.y) + d * wall;
                float down = -q.y;
                float turn = atan2(q.z, q.x) * 0.1591549;
                float2 at = float2(turn * 3.0, q.y / 1.1);
                float2 dx = ddx(at), dy = ddy(at);
                // The chart closes on itself behind: there its slope would jump.
                float other = frac(turn + 0.25) * 3.0;
                if (abs(ddx(other)) < abs(dx.x)) dx.x = ddx(other);
                if (abs(ddy(other)) < abs(dy.x)) dy.x = ddy(other);
                ZxSkin skin = ZxSkinAt(at, ZX_STONE, dx, dy, float3(1, 0, 0), float3(0, 1, 0));
                float row = floor(q.y / 0.235);
                float2 block = float2(turn * 11.0 + row * 0.5, q.y / 0.235);
                float2 edge = 0.5 - abs(frac(block) - 0.5);
                float blur = clamp(length(float2(dx.y, dy.y)) * 6.0, 0.02, 0.4);
                float joint = min(smoothstep(0.02, 0.06 + blur, edge.x * 1.25), smoothstep(0.03, 0.09 + blur, edge.y));
                float own = ZxHash(float2(floor(block.x) + (floor(block.x) < -5.0 ? 11.0 : 0.0), row));
                color = float3(0.46, 0.45, 0.40) * skin.tint * (0.80 + 0.34 * own) * lerp(0.40, 1.0, joint);
                // Moss while there is light enough, then only damp stone.
                color = lerp(color, float3(0.20, 0.29, 0.13) * (0.6 + 0.8 * skin.high), smoothstep(0.52, 0.80, own * 0.5 + skin.high * 0.5) * 0.6);
                color *= 0.62 * exp(-1.15 * down) + 0.012 * exp(-0.25 * down);

                if (water < wall)
                {
                    // Black water, with the faint disc of the mouth in it.
                    float2 w = p + d.xz * water;
                    float2 wave = float2(sin(w.x * 21.0 + _Time.y * 0.9), cos(w.y * 19.0 - _Time.y * 0.7)) * 0.05;
                    float2 back = w + d.xz / -d.y * _Depth + wave;
                    color = float3(0.004, 0.007, 0.008) + float3(0.030, 0.040, 0.046) * (1.0 - smoothstep(_Radius * 0.8, _Radius, length(back)));
                }

                return fixed4(ZxApplyAtmosphere(color * light, i.world), 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
