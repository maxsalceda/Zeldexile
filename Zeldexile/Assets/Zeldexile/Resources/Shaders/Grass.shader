// Instanced grass clumps: low-poly blades (one triangle each) that sway with wind noise,
// bend away from the player, fade out with distance, and take the shared light, clouds and fog.
Shader "Zeldexile/Grass"
{
    Properties
    {
        _BaseColor ("Base", Color) = (0.22,0.42,0.16,1)
        _TipColor ("Tip", Color) = (0.55,0.76,0.32,1)
        _ShadowTint ("Shadow Tint", Color) = (0.55,0.6,0.82,1)
        _DrawDistance ("Draw Distance", Float) = 70
        _BendRadius ("Bend Radius", Float) = 1.4
        _DetailDistance ("Where the near clump ends", Float) = 0
        _Widen ("Extra blade width there", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local __ ZX_BLOOM
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Atmosphere.cginc"

            fixed4 _BaseColor, _TipColor, _ShadowTint;
            float _DrawDistance, _BendRadius, _DetailDistance, _Widen;
            float4 _GrassWake;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 thin : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(6)
                float3 world : TEXCOORD0;
                float height : TEXCOORD1;
                float tint : TEXCOORD2;
                float3 patch : TEXCOORD3;
                float blade : TEXCOORD4;
                #if defined(ZX_BLOOM)
                float4 petal : TEXCOORD5;
                #endif
            };

            v2f vert (appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                float3 root = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                #if !defined(ZX_BLOOM)
                if (_DetailDistance > 0.0)
                {
                    // Toward the distant clump: half of the blades sink one by one and the others widen to cover for them.
                    float far = saturate((distance(root, _WorldSpaceCameraPos) / _DetailDistance - 0.55) / 0.42);
                    v.vertex.xz += v.thin.xy * _Widen * far;
                    v.vertex.y *= 1.0 - v.thin.z * smoothstep(v.uv.x * 0.6, v.uv.x * 0.6 + 0.4, far);
                }
                #endif
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float h = v.uv.y;

                // Shrink into the ground near the draw distance instead of popping.
                float d = distance(root, _WorldSpaceCameraPos);
                float fade = saturate((_DrawDistance - d) / (_DrawDistance * 0.3));
                world.y = root.y + (world.y - root.y) * fade;

                // Wind: rolling gusts from world-space noise along the wind direction.
                float gust = ZxNoise(root.xz * 0.12 - _ZxAirTravel.xy * 1.5);
                float2 sway = _ZxWind.xy * (gust - 0.25) * (0.35 + _ZxWind.z * 0.5)
                            + float2(sin(_Time.y * 2.3 + root.x * 0.7), cos(_Time.y * 1.9 + root.z * 0.7)) * 0.04;

                // A short tapered wake trails the feet. It contracts as the hero slows to a stop.
                #if defined(ZX_BLOOM)
                // Keep each head rigid even where the player touches one side of it.
                float2 away = root.xz - _ZxPlayerPos.xz;
                sway *= 0.58;
                world.xz = lerp(root.xz, world.xz, fade);
                float bend = h;

                #else
                float2 away = world.xz - _ZxPlayerPos.xz;
                float bend = h * h;
                #endif
                float2 wake = _GrassWake.xz;
                float t = saturate(dot(away, wake) / max(dot(wake, wake), 0.001));
                float2 delta = away - t * wake;
                float pd = length(away);
                float push = saturate(1.0 - pd / _BendRadius);
                float trail = saturate(1.0 - length(delta) / (_BendRadius * 0.8)) * (1.0 - t * 0.65);
                push = max(push, trail) * _ZxPlayerPos.w * (1.0 - smoothstep(0.6, 1.45, abs(root.y - _ZxPlayerPos.y)));
                world.xz += (sway + away / max(pd, 0.16) * push * 0.55) * bend * fade;
                world.y -= push * h * 0.22 * fade;

                o.tint = ZxHash(root.xz);
                #if defined(ZX_BLOOM)
                // A stalk directly under a boot has almost no lateral push direction.
                world.y -= (0.44 * saturate(1.0 - pd * 2.3)) * push * h * fade;
                float violet = smoothstep(0.38, 0.59, ZxNoise(root.xz * 0.078) + (o.tint - 0.5) * 0.14);
                float3 throat = lerp(float3(1.0, 0.49, 0.08), float3(0.41, 0.26, 0.83), violet);
                float3 rim = lerp(float3(1.0, 0.92, 0.42), float3(0.89, 0.78, 1.0), violet);
                float3 pigment = lerp(throat, rim, saturate(v.uv.x - 2.0));
                pigment = lerp(pigment, float3(1, 0.8, 0.18), step(3.5, v.uv.x));
                // The same near-field material shades the amber husks and pale tips of grass ears.
                float3 straw = lerp(float3(0.42, 0.34, 0.09), float3(1.0, 0.89, 0.51),
                                    saturate(v.uv.x - 5.0 + (o.tint - 0.5) * 0.25));
                o.petal = float4(lerp(pigment, straw, step(4.5, v.uv.x)), step(1.5, v.uv.x));
                #endif
                o.world = world;
                o.pos = UnityWorldToClipPos(world);
                TRANSFER_SHADOW_WPOS(o, world)
                o.height = h;
                o.blade = saturate(v.uv.x);
                float warm;
                float patch = ZxGroundPatch(root.xz, warm);
                o.patch = patch * lerp(float3(0.76, 0.95, 1.15), float3(1.26, 1.08, 0.76), warm);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Blades thinner than a pixel would sparkle: what tells them apart fades before that.
                float calm = smoothstep(7.0, 40.0, distance(i.world, _WorldSpaceCameraPos));
                #if !defined(ZX_BLOOM)
                i.height = lerp(i.height, 0.5, calm * 0.45);
                i.blade = lerp(i.blade, 0.5, calm * 0.8);
                #endif
                float3 col = lerp(_BaseColor.rgb, _TipColor.rgb, i.height);
                col *= lerp(0.9, 1.08, i.tint) * i.patch * lerp(ZxContactShade(i.world, float3(0, 1, 0)), 1.0, i.height * 0.6);
                // Blade by blade: some darker and deeper, some lighter, a few dry yellow tips, so a clump has depth.
                col *= lerp(0.78, 1.14, i.blade);
                col = lerp(col, col * float3(1.12, 1.06, 0.72), step(0.88, i.blade) * i.height);
                // Deep in the clump the blades shade each other.
                col *= lerp(0.72, 1.0, smoothstep(0.0, 0.45, i.height));
                #if defined(ZX_BLOOM)
                col = lerp(col, i.petal.rgb * lerp(0.94, 1.06, i.tint), i.petal.a);
                #endif
                col *= lerp(1.0, 0.72, _ZxWetness);

                float day = max(_ZxSunDir.w, 0.0);
                float lit = ZxCloudShadow(i.world) * lerp(0.49, 1.0, day);
                // Receive the directional map without submitting every thin blade
                // as a shadow caster. A little transmission stays at the tips.
                float transmission = lerp(0.03, 0.19, i.height);
                lit *= lerp(transmission, 1.0, SHADOW_ATTENUATION(i));
                float3 sun = _ZxSunColor.rgb * _ZxKeyLight.y;
                col *= lerp(_ShadowTint.rgb * ZxAmbientFor(float3(0, 1, 0)), sun, lit * lerp(0.6, 1.0, i.height));

                return fixed4(ZxApplyAtmosphere(col, i.world), 1);
            }
            ENDCG
        }
    }
}
