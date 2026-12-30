// What a heavy blow raises from the floor (GroundBlow.cs): puffs of dust with round lobes, like the clouds of a drawing,
// that open, thin out and come apart as they age, and the pebbles that jump with them.
// The color is already lit for the place. uv: where on the puff, from -1 to 1. uv2: x seed, y age from 0 to 1 (a pebble: -1).
Shader "Zeldexile/BlowDust"
{
    Properties
    {
        // The great clouds of sand (SandBlast.cs) ask for both; the dust of a blow is drawn without them.
        _Whole ("Lobes only at the rim", Range(0,1)) = 0
        _Soft ("Fades before what is behind it (m)", Range(0,2)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            float _Whole, _Soft;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 at : TEXCOORD0;
                float3 world : TEXCOORD1;
                float4 screen : TEXCOORD2;
                fixed4 color : COLOR;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                if (v.texcoord1.y >= 0.0)
                {
                    // Seen a little nearer than it is: the floor under a puff does not cut it in a straight line.
                    float4 nearer = UnityWorldToClipPos(o.world + normalize(_WorldSpaceCameraPos - o.world) * 0.35);
                    o.pos.z = nearer.z / nearer.w * o.pos.w;
                }
                o.at = float4(v.texcoord.xy, v.texcoord1.xy);
                o.screen = ComputeScreenPos(o.pos);
                o.screen.z = -mul(UNITY_MATRIX_V, float4(o.world, 1)).z;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 color = i.color.rgb;
                float alpha = i.color.a;
                if (i.at.w >= 0.0)
                {
                    float2 p = i.at.xy;
                    float seed = i.at.z, turn = atan2(p.y, p.x), worn = ZxNoise(p * 2.3 + seed);
                    float lobes = abs(sin(turn * 2.5 + seed)) * 0.15 + abs(sin(turn * 4.0 - seed * 1.7)) * 0.07;
                    lobes = lerp(lobes, lerp(0.13, lobes, smoothstep(0.20, 0.55, length(p))), _Whole);
                    float left = 0.60 + lobes - length(p) - max(0.0, smoothstep(0.25, 1.0, i.at.w) * 1.15 - worn * 0.55);
                    alpha *= smoothstep(0.0, lerp(0.20, 0.34, _Whole), left);
                    alpha *= 1.0 - _Whole * smoothstep(0.35, 1.0, i.at.w) * 0.75;
                    if (_Soft > 0.0) alpha *= saturate((LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(float4(i.screen.xy, 0, i.screen.w)))) - i.screen.z + 0.08) / _Soft);
                    // Clear above, darker below, with a soft step between the two.
                    color *= lerp(0.78, 1.06, smoothstep(-0.22, 0.30, p.y * 0.8 + (worn - 0.5) * 0.7));
                }
                clip(alpha - 0.004);
                return fixed4(ZxApplyAtmosphere(color, i.world), alpha);
            }
            ENDCG
        }
    }
}
