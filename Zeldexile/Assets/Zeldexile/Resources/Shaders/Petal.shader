// Pétalas que as árvores em flor soltam: cada uma é uma folha dobrada na nervura, recortada em forma de pétala no
// pixel. A queda, o balanço e o giro são feitos no vértice; o caminho de cada uma (da copa até onde pousa) e a copa
// de onde ela sai vêm prontos na malha (BlossomPetals.cs).
Shader "Zeldexile/Petal"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest+12" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        // De longe a pétala não encolhe abaixo de um pixel e meio: desbota, e a cobertura do MSAA faz o desbotado.
        AlphaToMask On
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Atmosphere.cginc"

            // color: rgb its tint, a the height of the crown over its width, halved
            // seed:  x phase (2 more for a leaf), y cycles a second, z half length (m), w a number of its own
            // fall:  xyz the way from the crown to where it lands (m), w the share of the cycle it spends in the air
            // crown: xyz the middle of the crown it comes from, w half its width (m)
            struct Vertex { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; float4 fall : TEXCOORD2; float4 crown : TEXCOORD3; };
            struct Varying { float4 pos : SV_POSITION; float4 color : COLOR; float3 world : TEXCOORD0; float4 uv : TEXCOORD1; };

            Varying vert(Vertex v)
            {
                Varying o;
                float own = v.seed.w, p = own * 6.283;
                float leaf = step(1.5, v.seed.x);
                float cycle = frac(_Time.y * v.seed.y + v.seed.x);
                float k = saturate(cycle / v.fall.w);
                float seconds = v.fall.w / v.seed.y;
                float e = k * seconds, left = seconds - e;
                // It lets go of the crown and lands on the exact spots found for it: all the swaying is in between.
                float between = saturate(e / 0.9) * saturate(left / 0.9);
                float3 start = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 along = normalize(float3(v.fall.x, 0, v.fall.z) + float3(1e-4, 0, 0));
                float3 across = float3(-along.z, 0, along.x);
                float rock = sin(e * (2.1 + own * 1.3) + p);
                // A leaf is a sail: it slides from side to side in wide swings, and sinks at the end of each.
                rock = lerp(rock, sin(e * (1.5 + own * 0.7) + p) * 1.7, leaf);
                float3 sway = across * (rock * (0.20 + 0.22 * own))
                            + along * (0.12 * sin(e * 1.3 + p * 2.0))
                            + float3(0, 0.06 * cos(e * (4.2 + own * 2.6) + p * 2.0), 0);
                // The way was found for the wind that prevails; the ones in the air follow it as it veers, and a gust
                // carries them a little further.
                float3 wind = float3(_ZxWind.x, 0, _ZxWind.y);
                float3 blown = (wind - float3(0.80, 0, 0.60)) * 1.5 + wind * ((ZxGust(start.xz) - 0.4) * 1.5);
                float3 centre = start + v.fall.xyz * k + (sway + blown) * between;

                float range = distance(centre, _WorldSpaceCameraPos);
                // Only for the part of the cycle it is in the air; it grows as it lets go and shrinks as it lands.
                float size = v.seed.z * step(cycle, v.fall.w) * smoothstep(0.0, 0.35, e) * smoothstep(0.0, 0.3, left);
                // Thinner than a pixel it would sparkle: it keeps a pixel and a half and fades instead.
                float pixel = range * 2.0 / (unity_CameraProjection._m11 * _ScreenParams.y);
                float drawn = max(size, pixel * 0.75 * step(1e-5, size));
                float fade = size / max(drawn, 1e-5);
                fade *= fade * (1.0 - smoothstep(22.0, 35.0, range));
                // Past that nothing is left of it, and against the lens it would be a blot crossing the picture.
                drawn *= (1.0 - smoothstep(34.0, 39.0, range)) * smoothstep(0.5, 1.9, range);

                // Tumbling: the long axis wanders about and the petal rocks around it, harder in a strong wind.
                float turn = e * (0.9 + own) + p * 3.0;
                float3 a = normalize(float3(cos(turn), 0.45 * sin(e * 1.7 + p), sin(turn)));
                float3 s0 = normalize(cross(float3(0, 1, 0), a));
                float3 u0 = cross(a, s0);
                float roll = (1.05 + 0.5 * ZxWindAt(start.xz)) * sin(e * (3.2 + own * 2.0) + p * 5.0) + e * (own - 0.5) * 2.4;
                roll = lerp(roll, 0.95 * cos(e * (1.5 + own * 0.7) + p) + 0.3 * sin(e * 4.1 + p * 3.0), leaf);
                float3 b = s0 * cos(roll) + u0 * sin(roll);
                float3 n = cross(a, b);
                // Two thirds as wide as it is long, and folded a little along the midrib.
                float3 corner = a * v.uv.y + b * (v.uv.x * 0.61) + n * (abs(v.uv.x) * 0.26);
                // A petal of a few pixels that showed its edge would wink out and back: far away it only turns in
                // the plane of the picture, always the same size.
                float small = saturate((pixel * 6.0 - size) / (pixel * 3.5));
                float3 across0 = UNITY_MATRIX_V[0].xyz, up0 = UNITY_MATRIX_V[1].xyz;
                float3 fa = across0 * cos(turn) + up0 * sin(turn);
                float3 fb = up0 * cos(turn) - across0 * sin(turn);
                corner = lerp(corner, fa * v.uv.y + fb * (v.uv.x * 0.61), small);

                // The shade of the crown it comes from, at any hour: is the middle of that crown between it and the light?
                float3 halves = float3(v.crown.w, v.crown.w * v.color.a * 2.0, v.crown.w) + 1e-3;
                float3 from = (centre - mul(unity_ObjectToWorld, float4(v.crown.xyz, 1)).xyz) / halves;
                float3 ray = normalize(normalize(_WorldSpaceLightPos0.xyz) / halves);
                float open = smoothstep(0.74, 1.10, length(from + ray * max(dot(-from, ray), 0.0)));

                float3 world = centre + corner * drawn;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = float4(v.color.rgb, fade);
                o.world = world;
                o.uv = float4(v.uv, open, leaf);
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                // The outline of a petal: a narrow claw, widest past the middle, and a nick in the lip.
                float t = saturate(i.uv.y * 0.5 + 0.5);
                float wide = 1.45 * pow(t, 0.55) * sqrt(saturate(1.0 - pow(t, 2.6)));
                float inside = min(wide - abs(i.uv.x), length(float2(i.uv.x, (i.uv.y - 1.0) * 1.4)) - 0.22);
                // A leaf: pointed at both ends, widest before the middle.
                float blade = 0.86 * pow(saturate(sin(3.1416 * pow(t, 0.86))), 0.8) - abs(i.uv.x);
                inside = lerp(inside, blade, i.uv.w);
                float soft = max(fwidth(i.uv.x) + fwidth(i.uv.y) * 0.5, 1e-4);
                float alpha = saturate(inside / soft + 0.5) * i.color.a;
                clip(alpha - 0.1);

                // Each half is flat: its own face, whichever side shows.
                float3 n = normalize(cross(ddx(i.world), ddy(i.world)) + float3(0, 1e-5, 0));
                float facing = abs(dot(n, normalize(_WorldSpaceLightPos0.xyz)));
                // Pale at the claw, deeper at the lip, a shade darker along the midrib.
                float3 c = lerp(lerp(i.color.rgb, float3(1, 1, 1), 0.34), i.color.rgb, smoothstep(0.0, 0.6, t));
                c *= 1.0 - 0.10 * (1.0 - smoothstep(0.0, 0.2, abs(i.uv.x))) * smoothstep(0.1, 0.5, t);
                float3 dry = i.color.rgb * (1.0 - 0.16 * (1.0 - smoothstep(0.03, 0.13, abs(i.uv.x)))) * lerp(0.90, 1.06, step(0.0, i.uv.x));
                c = lerp(c, dry, i.uv.w);

                // The same two sides the leaves have: the light where it reaches, the tinted air of the hour in the shade.
                float3 air = ZxAmbient();
                if (_ZxHemiSky.a > 0.0) air *= lerp(_ZxHemiGround.rgb, _ZxHemiSky.rgb, 0.72);
                float lit = i.uv.z * ZxCloudShadow(i.world);
                // A dry leaf is thin and pale: under the trees it still catches the light of the sky.
                float3 light = lerp(lerp(float3(0.68, 0.66, 0.86), float3(1.02, 0.94, 0.90), i.uv.w) * air, _LightColor0.rgb * (0.72 + 0.28 * facing), lit);
                return half4(ZxApplyAtmosphere(c * light, i.world), alpha);
            }
            ENDCG
        }
    }
}
