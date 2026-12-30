// Falling water. The mesh follows a free-fall arc and uv0.y is the time each point has been falling, so
// every strand is drawn at (fall time - clock): it leaves the lip slowly, speeds up and stretches by itself.
// Two sheets share the mesh: a dense blue one near the rock and a broken white one in front.
// _WaterTex: R broad strands, G fine strands, B foam lace, A soft patches; equalised, so 1 - x is coverage.
Shader "Zeldexile/Waterfall"
{
    Properties
    {
        _WaterTex ("Strands, lace, patches", 2D) = "gray" {}
        _Deep ("Deep", Color) = (0.14,0.45,0.56,1)
        _Clear ("Clear", Color) = (0.48,0.83,0.87,1)
        _Foam ("Foam", Color) = (0.97,0.99,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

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
            fixed4 _Deep, _Clear, _Foam;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;    // metres across, seconds falling
                float4 shape : TEXCOORD1; // progress 0..1 (below 0 before the lip), metres to the side, back sheet, height
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 flow : TEXCOORD3;  // across, seconds, eye depth
                float4 shape : TEXCOORD4;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float run = v.uv.y - _Time.y;
                float fall = saturate(v.shape.x);
                // Surges swell as they come down, so the outline of the curtain is alive too.
                float surge = tex2Dlod(_WaterTex, float4(v.uv.x * 0.11, run * 0.42, 0, 2)).a - 0.5;
                world += n * surge * fall * (0.10 + 0.07 * v.shape.w) * (1.0 - 0.6 * v.shape.z);
                o.world = world;
                o.pos = UnityWorldToClipPos(world);
                o.screen = ComputeScreenPos(o.pos);
                o.normal = n;
                // The sideways drift of the strands, slow enough to live in the vertices.
                float wander = tex2Dlod(_WaterTex, float4(v.uv.x * 0.07 + v.shape.z * 0.41, run * 0.24, 0, 3)).a - 0.5;
                o.flow = float3(v.uv.x + wander * (0.06 + 0.30 * fall), run, -UnityWorldToViewPos(world).z);
                o.shape = v.shape;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float fall = saturate(i.shape.x);
                float back = i.shape.z;
                float run = i.flow.y;
                // Thick masses, ropes and threads, each falling as a clump short enough to be followed with the eye.
                float x = i.flow.x + back * 3.7;
                float mass = tex2D(_WaterTex, float2(x * 0.15 + 0.17, run * 0.74)).r;
                float2 broadAt = float2(x * 0.33, run * 1.12);
                float broad = tex2D(_WaterTex, broadAt).r;
                float beside = tex2D(_WaterTex, broadAt + float2(0.014, 0)).r;
                float fine = tex2D(_WaterTex, float2(x * 0.55 + 0.31, run * 1.60)).g;
                float strands = 0.46 * mass + 0.36 * broad + 0.18 * fine;
                // Air breaks the long threads into clumps on the way down.
                float lace = tex2D(_WaterTex, float2(x * 0.30, run * 0.95)).b;
                strands += (lace - 0.5) * 0.42 * smoothstep(0.15, 0.9, fall);

                // Glassy at the lip; farther down the air gets in and the curtain tears along its strands.
                float tear = lerp(lerp(-0.25, 0.27, smoothstep(0.10, 0.90, fall)), lerp(-0.30, 0.10, fall), back);
                float rim = i.shape.y + (mass - 0.5) * 0.46 + (fine - 0.5) * 0.16;
                tear += 0.95 * (1.0 - smoothstep(-0.04, 0.42 + 0.30 * fall, rim));
                // It closes again into one white skirt where it meets the pool.
                tear -= 0.52 * smoothstep(0.62, 0.90, fall) * smoothstep(0.05, 0.5, i.shape.y);
                float a = smoothstep(tear, tear + 0.20, strands);
                a *= lerp(0.82, 0.96, smoothstep(0.05, 0.42, fall));

                // Strands bulge like ropes: light and shade across each of them.
                float3 n = normalize(i.normal);
                float3 side = normalize(cross(n, float3(0, 1, 0)) + 1e-4);
                n = normalize(n + side * (broad - beside) * 1.3);
                float3 light = normalize(_WorldSpaceLightPos0.xyz);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float sun = ZxCloudShadow(i.world);
                float lit = smoothstep(-0.35, 0.55, dot(n, light)) * sun;
                float through = pow(saturate(dot(view, -light)), 3.0) * sun * (1.0 - back);
                float3 ambient = ZxAmbientFor(n);
                float3 bright = lerp(ambient * float3(0.80, 0.88, 0.97), _LightColor0.rgb, 0.22 + 0.78 * lit);

                // Deep water, clear water and white, in soft steps; the white keeps a cool shaded side.
                float tone = strands + (fall - 0.40) * 0.36 - back * 0.20;
                float3 c = lerp(_Deep.rgb, _Clear.rgb, smoothstep(0.08, 0.50, tone));
                float white = smoothstep(0.36, 0.76, tone + (lace - 0.5) * 0.16 * fall);
                // The curve of the lip catches the sky, then a first thread of foam.
                float lip = exp(-abs(i.shape.x - 0.10) * 17.0);
                white = max(white, lip * smoothstep(0.35, 0.85, fine) * 0.6);
                white = max(white, smoothstep(0.74, 0.98, fall + (lace - 0.5) * 0.20) * (1.0 - 0.4 * back));
                float3 foam = lerp(_Foam.rgb * float3(0.70, 0.85, 0.93), _Foam.rgb,
                    saturate(smoothstep(0.42, 0.86, tone) + (broad - beside) * 0.9));
                c = lerp(c, foam, white);
                c *= bright;
                c += _Clear.rgb * _LightColor0.rgb * through * 0.30 * (1.0 - white * 0.6);
                float gloss = pow(saturate(dot(n, normalize(view + light))), 42.0) * sun;
                c += _LightColor0.rgb * gloss * 0.34 * (1.0 - fall) * (1.0 - back);

                // Melts into the river above, the mist below and whatever it touches.
                a *= smoothstep(-1.0, -0.15, i.shape.x * 4.5);
                a *= 1.0 - smoothstep(0.972, 1.0, fall + (lace - 0.5) * 0.04);
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                a *= smoothstep(0.0, 0.16, scene - i.flow.z);
                c = ZxApplyAtmosphere(c, i.world);
                return float4(c, saturate(a));
            }
            ENDCG
        }
    }
}
