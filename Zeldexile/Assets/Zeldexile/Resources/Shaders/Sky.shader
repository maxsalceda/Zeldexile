// Procedural sky driven by AtmosphereController: gradient, sun disk and glow, moon, stars,
// and painterly cloud shapes thresholded from noise (no textures).
Shader "Zeldexile/Sky"
{
    Properties
    {
        _CloudHeight ("Cloud Plane Scale", Float) = 0.6
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            float _CloudHeight;
            float _ZxFlash;
            float4 _ZxBolt;
            #include "Moonlight.cginc"
            #include "Cumulus.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float sun = dot(d, _ZxSunDir.xyz);
                float dusk = _ZxSkyTime.w;
                float wet = _ZxSkyTime.z;
                float3 horizon = _ZxSkyHorizon.rgb;
                // The anti-solar arch is cooler than the layers of amber near
                // sunset. Colour the lower sky by azimuth as well as height.
                float warm = smoothstep(-0.74, 0.97, sun);
                float3 belt = lerp(float3(0.508,0.482,0.717),float3(1.022,0.527,0.300),warm);
                float3 arch = lerp(float3(0.423,0.435,0.705),float3(0.838,0.322,0.356),warm);
                horizon = lerp(horizon, belt, dusk * 0.78);
                float3 col = lerp(horizon, _ZxSkyZenith.rgb, 1.0 - exp2(-3.06 * up));
                float ribbon = smoothstep(0.006,0.105,up) * (1.0 - smoothstep(0.105,0.43,up));
                col = lerp(col, arch, ribbon * dusk * 0.49);
                col = lerp(col, _ZxSkyGround.rgb, saturate(-d.y * 3.0));

                // Direct sunlight and forward scatter share a centre and
                // gradually disappear into overcast or below the horizon.
                float radius = lerp(0.035,0.046,dusk);
                float chord = length(d - _ZxSunDir.xyz);
                float edge = clamp(fwidth(chord),0.00015,0.009);
                float circle = 1.0 - smoothstep(radius - edge,radius + edge,chord);
                float3 source = lerp(float3(1.00,0.958,0.793),float3(1.0,0.593,0.213),dusk);
                float glow = exp2(-chord*5.5);
                float inner = exp2(-chord*19.0);
                float rim = exp2(-abs(chord-radius)*94);
                float transmission = smoothstep(-0.055,0.072,_ZxSunDir.y) *
                    (1.0 - smoothstep(0.475,0.858,_ZxCloudParams.x));
                float haze = smoothstep(-0.2,0.124,_ZxSunDir.y);
                col += source * glow * (0.42 + 0.27*dusk) * haze * (1.0-wet);
                col += source * transmission * (0.17*rim + 0.46*inner);
                col = lerp(col, lerp(float3(2.64,2.57,2.28),float3(2.81,2.12,1.07),dusk),
                    transmission * circle);
                col = ZxNightSky(col,d);
                col = ZxCloudLayers(col,d);
                if (_ZxFlash > 0.0)
                {
                    float3 sourceDir = normalize(_ZxBolt.xyz + float3(0,23,0) - _WorldSpaceCameraPos);
                    float flash = saturate(dot(sourceDir,d));
                    float glow = 0.041 + 0.265 * pow(flash, 10.0) + 0.178 * pow(flash, 49.0);
                    col += _ZxFlash * glow * float3(0.61,0.76,1.0) * (0.74 + 0.26*up);
                }
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
