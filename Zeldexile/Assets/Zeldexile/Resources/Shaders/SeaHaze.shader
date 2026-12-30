// The far edge of the sea. Water that is a long way off takes the colour of the sky right behind it, so that there is no
// line where the sea ends at any hour or weather. With _Silhouette at 1 it paints instead what barely shows over the
// horizon (the island and its lighthouse): the sky there, a little darker. Nothing here writes depth.
Shader "Zeldexile/SeaHaze"
{
    Properties
    {
        _Silhouette ("Silhouette", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            float _Silhouette;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.color = v.color;
                return o;
            }

            // The sky of Sky.shader without its clouds, stars and sun disc: near the horizon that is all there is.
            float3 SkyAt (float3 d)
            {
                float up = saturate(d.y);
                float dusk = _ZxSkyTime.w;
                float sun = dot(d, _ZxSunDir.xyz);
                float warm = smoothstep(-0.74, 0.97, sun);
                float3 horizon = lerp(_ZxSkyHorizon.rgb, lerp(float3(0.508,0.482,0.717), float3(1.022,0.527,0.300), warm), dusk * 0.78);
                float3 col = lerp(horizon, _ZxSkyZenith.rgb, 1.0 - exp2(-3.06 * up));
                col = lerp(col, _ZxSkyGround.rgb, saturate(-d.y * 3.0));
                float chord = length(d - _ZxSunDir.xyz);
                float3 source = lerp(float3(1.00,0.958,0.793), float3(1.0,0.593,0.213), dusk);
                float haze = smoothstep(-0.2, 0.124, _ZxSunDir.y);
                col += source * exp2(-chord * 5.5) * (0.42 + 0.27 * dusk) * haze * (1.0 - _ZxSkyTime.z);
                return col;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 to = i.world - _WorldSpaceCameraPos;
                float d = length(to);
                // Fair weather lets one see 2.7 times as far as the fog of the land; rain closes in with it.
                float clear = max(1.0, _ZxFogParams.y);
                float3 sky = SkyAt(to / max(d, 1e-3));
                float a = smoothstep(clear * 0.75, clear * 2.75, d);
                // Quick at first, so that the last strip of water has already become sky.
                a = 1.0 - (1.0 - a) * (1.0 - a);
                // From the beach the last kilometres are only a few pixels high: there the look that skims the water counts too.
                float skim = saturate(-to.y / max(d, 1e-3));
                a = max(a, (1.0 - smoothstep(0.0012, 0.026, skim)) * smoothstep(clear * 0.16, clear * 0.55, d));
                if (_Silhouette > 0.5)
                {
                    float gone = 1.0 - smoothstep(clear * 2.2, clear * 3.0, d);
                    return half4(sky * lerp(float3(0.60,0.72,0.86), float3(0.86,0.92,0.98), i.color.r), i.color.a * gone);
                }
                return half4(sky, a);
            }
            ENDCG
        }
    }
}
