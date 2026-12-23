// The flames of hearths, torches, stoves and candles. Each one is a card that stands on the coals and turns to the eye;
// all its corners come at its foot (CampHearth.Lick) and open here.
Shader "Zeldexile/Flame"
{
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex FlameVert
            #pragma fragment FlameFrag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "Matter.cginc"
            #include "Fire.cginc"

            struct Card
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 mark : TEXCOORD1; // own beat, height, half its width
            };
            struct Lick
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 mark : TEXCOORD1; // own beat, how wild, how visible
            };

            Lick FlameVert(Card v)
            {
                Lick o;
                float3 foot = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float size = length(unity_ObjectToWorld._m01_m11_m21);
                float3 look = _WorldSpaceCameraPos - foot;
                float away = max(length(look), 0.01);
                look /= away;
                float3 side = normalize(float3(look.z, 0.0001, -look.x));
                // Seen from above a card would close: it leans back towards the eye.
                float3 rise = normalize(lerp(float3(0, 1, 0), UNITY_MATRIX_V[1].xyz, 0.55 * abs(look.y)));
                float beat = v.mark.x, wild = saturate(v.mark.y * 2.6);
                float high = v.mark.y * size * (1.0 + wild * (0.10 * sin(_Time.y * 6.7 + beat * 3.0) + 0.06 * sin(_Time.y * 11.9 + beat * 7.0)));
                float2 breeze = _ZxWind.xy * (0.10 + 0.30 * _ZxWind.z) * (1.0 - 0.9 * zxRoom);
                float3 p = foot + side * (v.uv.x * v.mark.z * size) + rise * (v.uv.y * high);
                p.xz += breeze * (v.uv.y * v.uv.y * high * wild);
                o.pos = UnityWorldToClipPos(p);
                o.uv = v.uv;
                o.mark = float3(beat, wild, (1.0 - ZxFogAmount(foot)) * smoothstep(0.12, 0.5, away));
                return o;
            }

            half4 FlameFrag(Lick i) : SV_Target
            {
                float4 fire = ZxFire(i.uv, i.mark.x, i.mark.y, _Time.y);
                return fire * (i.mark.z * ZxSoftMeeting(i.pos, 0.09));
            }
            ENDCG
        }
    }
}
