Shader "Zeldexile/Thermal"
{
    Properties
    {
        [PerRendererData] _Birth ("Ignition", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            UNITY_INSTANCING_BUFFER_START(Thermal)
                UNITY_DEFINE_INSTANCED_PROP(float, _Birth)
            UNITY_INSTANCING_BUFFER_END(Thermal)

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 shape : TEXCOORD1; // effect, offset, half-width, length
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0; // edge coordinate, height, effect, traveling wave
                half4 tint : COLOR;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 origin = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz;
                float3 p = mul(unity_ObjectToWorld, v.vertex).xyz;
                float sx = length(unity_ObjectToWorld._m00_m10_m20);
                float sy = length(unity_ObjectToWorld._m01_m11_m21);
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float seed = v.shape.y;
                float kind = v.shape.x;
                float width = v.shape.z;
                float span = v.shape.w;
                float side = v.uv.x;
                float h = v.uv.y;
                float time = max(0.0, _Time.y - UNITY_ACCESS_INSTANCED_PROP(Thermal, _Birth));
                float tile = ZxHash(origin.xz * 0.357);
                float phase = frac(seed + tile);
                float noise = frac(seed * 7.81 + tile * 3.37);
                float wave = 6.28318 * phase + time * (6.8 + 3.5 * noise);
                float2 breeze = _ZxWind.xy * (0.09 + 0.28 * _ZxWind.z);
                float visibility = smoothstep(0.0, 0.13, time);
                float3 tint = 1.0;
                o.uv = float4(side, h, kind, 0.0);

                if (kind < 0.5)
                {
                    // In the meadow, neighbouring cells interleave. Give each
                    // root its own lean and let one gust cross the entire front.
                    // The smaller hearth keeps the fire within its stone rim.
                    float meadow = smoothstep(0.62, 0.95, sx);
                    float2 spread = float2(phase, noise) - 0.5;
                    p.xz += meadow * (0.46 * (p.xz - origin.xz) + 0.56 * spread);
                    float gust = ZxNoise(p.xz * 0.72 - _ZxWind.xy * _Time.y * 0.91);
                    float fuel = ZxHash(p.xz * 2.184);
                    float strength = 0.26 + 0.63 * gust + 0.64 * fuel;
                    span *= lerp(1.0, strength, meadow);
                    width *= lerp(1.0, 0.87 + 0.37 * gust, meadow);
                    p.y -= 0.106 * meadow;
                    // Flexible roots feed a traveling fold. The upper edge lags
                    // behind the crest and the whole plume bends with the wind.
                    float pulse = sin(wave) * 0.19 + cos(1.92 * wave + 1.7) * 0.085;
                    float rise = smoothstep(0.0, 0.19 + 0.17 * noise, time);
                    float neck = sin(wave - h * 7.0);
                    float2 curl = float2(neck, cos(wave * 0.78 - h * 6.2));
                    float taper = (0.74 + 0.30 * sin(5.1 * h) - 0.56 * h * h) * (1.0 + 0.23 * neck);
                    p.y += span * sy * h * rise * (1.0 + h * pulse);
                    p.xz += (curl * 0.115 + breeze * h * (0.8 + gust) + spread * 0.29) * (h * rise * span * sx);
                    p += right * side * (width * sx * max(0.018, taper));
                    // Keep a sliver of the hot base visible to an overhead glider.
                    p += up * h * rise * (0.22 * sy * abs(UNITY_MATRIX_V[2].y));
                    o.uv.w = neck + (fuel - 0.5) * 1.3;
                }
                else if (kind < 1.5)
                {
                    // A soft, additive veil behind the flames.
                    p += (right * side * width * sx + up * (2.0*h-1.0) * span * sy) * (1.0 + 0.05 * sin(wave));
                    visibility *= 0.16 + 0.11 * (1.0 - _ZxSunDir.w);
                    tint = float3(1.0, 0.39, 0.04);
                }
                else if (kind < 3.5)
                {
                    bool smoke = kind < 2.5;
                    float age = frac(time * (smoke ? 0.54 : 0.84 + noise * 0.68) + phase);
                    float lift = span * age;
                    float2 drift = float2(sin(wave * 0.57), cos(wave * 0.43));
                    p.y += sy * ((smoke ? 0.6 : 0.32) + lift);
                    p.xz += sx * (breeze * lift + drift * (0.18 * age));
                    float r = width * sx;
                    float size = smoke ? r * (0.52 + age) : r * (1.0 - age * 0.54);
                    p += right * (size * side) + up * (size * (h*2.0-1.0) * (smoke ? 0.85 : 2.15));
                    visibility *= smoothstep(0.0, 0.17, age) * (1.0 - smoothstep(0.57, 1.0, age));
                    visibility *= smoothstep(0.0, 0.24, time - age * (smoke ? 1.21 : 0.57));
                    if (smoke)
                    {
                        visibility *= 0.115;
                        tint = lerp(float3(0.36,0.28,0.25), float3(0.68,0.69,0.72), age);
                    }
                    else
                    {
                        tint = lerp(float3(1.0,0.98,0.57), float3(1.0,0.28,0.03), age);
                        visibility *= 0.86 + 0.14 * sin(2.0 * wave);
                    }
                }
                else
                {
                    // Moving segments climb an open helix. Wrap the whole
                    // segment outside the volume so the ribbon never stretches
                    // from the last point at the top back down to the ground.
                    bool mote = kind > 4.5;
                    float speed = 6.4 + 3.3 * noise;
                    float height = max(0.01, sy);
                    float trail = min(span, height * 0.32);
                    float cycle = height + trail;
                    float head = frac(time * speed / cycle + phase) * cycle;
                    float y = head - trail * (1.0 - h);
                    float progress = saturate(y / height);
                    float turn = seed * 15.3 + tile * 6.28 + y * 0.54 - time * 1.42;
                    float2 radial = float2(sin(turn), cos(turn));
                    float radius = sx * (0.47 + 0.33 * noise + 0.085 * sin(y * 1.21 + wave * 0.36));
                    p.xz += radial * radius + breeze * (0.27 * sx * sin(y * 0.38));
                    p.y += y;
                    float taper = mote ? 1.0 : 0.018 + sin(h * 3.14159) * (0.44 + 1.13 * h);
                    p += right * (side * width * taper);
                    visibility *= smoothstep(0.0, min(2.05, 0.18 * height), y);
                    visibility *= 1.0 - smoothstep(0.78, 1.0, progress);
                    visibility *= 1.0 - smoothstep(time * 9.0, time * 9.0 + 1.2, y);
                    visibility *= (mote ? 0.72 : 0.32) * (1.0 - progress * 0.42);
                    tint = lerp(float3(1.0,0.78,0.41), float3(0.87,0.99,1.0), smoothstep(0.0, 5.0, y));
                }

                float dist = distance(_WorldSpaceCameraPos, p);
                visibility *= smoothstep(0.22, 1.1, dist) * (1.0 - ZxFogAmount(p));
                visibility *= 1.0 - smoothstep(52.0, 94.0, dist);
                o.tint = half4(tint, visibility);
                o.pos = UnityWorldToClipPos(p);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half x = i.uv.x;
                half h = i.uv.y;
                half kind = i.uv.z;
                half alpha = i.tint.a;
                half3 col = i.tint.rgb;
                half opacity = 1.0;
                if (kind < 0.5)
                {
                    // Painted bands of heat. A cut-in off the centerline splits
                    // the lemon core and travels with the curling silhouette.
                    half edge = abs(x);
                    half notch = 1.0 - smoothstep(0.0, 0.32, abs(x + 0.27 + 0.20 * i.uv.w));
                    half root = h - 0.135 * edge * edge + 0.047 * x * i.uv.w;
                    half heat = 0.96 - h * 0.79 - edge * edge * 0.58 + 0.083 * i.uv.w;
                    heat -= 0.20 * notch * smoothstep(0.16, 0.54, h);
                    heat -= 0.56 * (1.0 - smoothstep(0.0,0.29,root));
                    col = lerp(half3(0.96,0.135,0.009), half3(1.0,0.49,0.019), smoothstep(0.10,0.34,heat));
                    col = lerp(col, half3(1.0,0.81,0.115), smoothstep(0.46,0.55,heat));
                    col = lerp(col, half3(1.0,0.965,0.53), smoothstep(0.70,0.79,heat));
                    alpha *= (1.0 - smoothstep(0.71,1.0,edge)) * (1.0 - smoothstep(0.74,1.0,h));
                    alpha *= smoothstep(-0.018,0.19,root) * (0.65 + 0.31 * saturate(heat));
                    opacity = 0.905;
                }
                else if (kind > 3.5 && kind < 4.5)
                {
                    half edge = abs(x);
                    half core = 1.0 - smoothstep(0.12, 0.34, abs(x-0.29));
                    alpha *= (1.0 - smoothstep(0.25,1.0,edge)) * (0.49 + 0.51 * core);
                    alpha *= smoothstep(0.0,0.45,h) * (1.0 - smoothstep(0.72,1.0,h));
                    opacity = 0.67;
                }
                else
                {
                    half y = 2.0 * h - 1.0;
                    half r2 = x*x + y*y;
                    if (kind < 1.5)
                    {
                        alpha *= saturate(1.0 - r2) * exp2(-3.4 * r2);
                        opacity = 0.0;
                    }
                    else if (kind < 2.5)
                        alpha *= 1.0 - smoothstep(0.0,1.0,r2);
                    else
                    {
                        alpha *= 1.0 - smoothstep(0.47,1.0, abs(x) + abs(y));
                        opacity = 0.76;
                    }
                }
                return half4(col * alpha, alpha * opacity);
            }
            ENDCG
        }
    }
}
