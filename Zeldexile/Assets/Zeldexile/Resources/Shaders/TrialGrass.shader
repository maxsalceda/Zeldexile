Shader "Zeldexile/TrialGrass"
{
    Properties
    {
        _Burn ("Scorch and heat", 2D) = "black" {}
        _Grid ("World to plot UV", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+12" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off
        ZWrite On
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Atmosphere.cginc"

            sampler2D _Burn;
            float4 _Grid;
            float4 _GrassWake;

            struct MeadowVertex
            {
                float4 vertex : POSITION;
                float2 blade : TEXCOORD0;
                float3 root : TEXCOORD1;
            };
            struct MeadowSample
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(6)
                float3 world : TEXCOORD0;
                float4 tint : TEXCOORD1;
                float3 light : TEXCOORD2;
            };

            // The state of one burning cell can spill a little beyond its
            // trigger. Irregular fronts merge without a line at the boundary.
            float2 Scorch(float2 p)
            {
                float2 turbulence = float2(ZxNoise(p * 1.31), ZxNoise(p * 1.49 + 31.7)) - 0.5;
                float2 uv = (p + turbulence * 0.76 - _Grid.xy) * _Grid.zw;
                float2 fire = tex2Dlod(_Burn, float4(uv,0,0)).rg;
                float noise = ZxNoise(p * 4.7) - 0.5;
                float cinder = smoothstep(0.15,0.58,fire.x + noise * 0.23);
                return float2(cinder, saturate(fire.y / max(fire.x,0.12)));
            }

            MeadowSample vert(MeadowVertex v)
            {
                MeadowSample o;
                float3 p = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 root = v.root;
                float h = v.blade.y;
                float day = _ZxSunDir.w;
                float lit = ZxCloudShadow(root) * lerp(0.49, 1.0, day);
                float3 sun = _ZxSunColor.rgb * _ZxKeyLight.y;
                float3 shade = float3(0.55,0.60,0.82) * ZxAmbientFor(float3(0,1,0));
                o.light = lerp(shade, sun, lit * lerp(0.66, 1.0, saturate(h)));
                o.tint = float4(0,0,0,h);

                if (h >= 0.0)
                {
                    float2 burn = Scorch(root.xz);
                    float seed = v.blade.x;
                    float2 away = root.xz - _ZxPlayerPos.xz;
                    float2 wake = _GrassWake.xz;
                    float t = saturate(dot(away,wake) / max(0.001,dot(wake,wake)));
                    float trail = saturate(1.0 - length(away - t*wake) * 1.2) * (1.0 - t * 0.64);
                    float push = max(trail, saturate(1.0 - length(away)));
                    push *= _ZxPlayerPos.w * (1.0 - smoothstep(0.56,1.28,abs(root.y - _ZxPlayerPos.y)));

                    float gust = ZxNoise(root.xz * 0.12 - _ZxAirTravel.xy * 1.5);
                    float front = ZxGust(root.xz);
                    float2 sway = _ZxWind.xy * ((gust - 0.25) * (0.29 + _ZxWind.z * 0.38) * lerp(0.42, 1.15, front) + (front - 0.4) * (0.12 + 0.52 * _ZxWind.z));
                    sway += float2(sin(_Time.y * 2.3 + root.x * 0.7), cos(_Time.y * 1.9 + root.z * 0.7)) * 0.043;
                    float stubble = lerp(1.0, 0.13 + 0.21 * seed + 0.16 * burn.y, burn.x);
                    float distanceFade = 1.0 - smoothstep(51.0,76.0,distance(root,_WorldSpaceCameraPos));
                    p.xz += (sway * stubble + away * (0.42 * push / max(0.15,length(away)))) * h * h;
                    p.xz = lerp(root.xz, p.xz, (0.33 + 0.67 * stubble) * distanceFade);
                    p.y = lerp(root.y, p.y, distanceFade * stubble * (1.0 - 0.78 * push));

                    float warmth;
                    float variation = ZxGroundPatch(root.xz, warmth);
                    float3 blade = lerp(float3(0.19,0.38,0.14), float3(0.65,0.82,0.32), h);
                    blade *= variation * lerp(float3(0.77,0.95,1.10),float3(1.21,1.08,0.79),warmth);
                    blade *= lerp(0.74,1.13,seed) * lerp(0.75,1.0,smoothstep(0.0,0.5,h));
                    float3 dry = lerp(float3(0.11,0.082,0.068),float3(0.45,0.42,0.39),h * seed);
                    dry = lerp(dry, float3(0.20,0.10,0.036) + h * float3(0.26,0.12,0.012),burn.y);
                    o.tint.rgb = lerp(blade, dry, burn.x);
                    o.light *= lerp(ZxContactShade(root, float3(0,1,0)),1.0,h * 0.62);
                }
                o.pos = UnityWorldToClipPos(p);
                TRANSFER_SHADOW_WPOS(o, p)
                o.world = p;
                return o;
            }

            half4 frag(MeadowSample i) : SV_Target
            {
                float3 col = i.tint.rgb;
                float alpha = 1.0;
                float3 ember = 0.0;
                if (i.tint.w < 0.0)
                {
                    float2 p = i.world.xz;
                    float2 burn = Scorch(p);
                    clip(burn.x - 0.016);
                    float coarse = ZxNoise(p * 1.45);
                    float flakes = ZxNoise(p * 11.2 + coarse * 1.8);
                    float soot = smoothstep(0.27,0.73,coarse * 0.45 + flakes * 0.55);
                    float3 charcoal = lerp(float3(0.115,0.094,0.081), float3(0.37,0.34,0.315),soot);
                    float3 ash = lerp(charcoal,float3(0.58,0.56,0.53),smoothstep(0.67,0.83,flakes) * 0.73);
                    col = lerp(ash, charcoal * float3(0.92,0.73,0.60),burn.y);
                    float heat = 0.67 + 0.21 * sin(_Time.y * 7.0 + coarse * 14.1);
                    float fleck = smoothstep(0.73,0.81,flakes) * step(0.42,coarse);
                    ember = burn.y * heat * (float3(0.95,0.27,0.013) * fleck + float3(0.18,0.048,0.008));
                    alpha = burn.x;
                }
                float3 canopy = float3(0.55,0.60,0.82) * ZxAmbientFor(float3(0,1,0));
                float3 lit = lerp(canopy, i.light, lerp(0.12, 1.0, SHADOW_ATTENUATION(i)));
                col *= lit * lerp(1.0,0.72,_ZxWetness);
                return half4(ZxApplyAtmosphere(col + ember, i.world), alpha);
            }
            ENDCG
        }
    }
}
