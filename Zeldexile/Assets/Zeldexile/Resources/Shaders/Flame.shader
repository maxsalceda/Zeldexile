// The flames of hearths, torches, stoves and candles. Each one is a card that stands on the coals and turns to the eye;
// all its corners come at its foot (CampHearth.Lick) and open here. A candle (mark.w = 1, NightOffering) is a strip of
// rows instead: a drop of light held by its wick that the wind lays over, along its whole height.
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
                float4 mark : TEXCOORD1; // own beat, height, half its width, 1 for a candle
            };
            struct Lick
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 mark : TEXCOORD1; // own beat, how wild (a candle: the air on it), how visible, 1 for a candle
            };

            // Where a candle flame passes at v.uv.y of its height, and which way it goes there. The wind is the one the
            // grass beside it answers to, gust and ripple (Grass.shader); it always lays the flame downwind.
            float3 CandleSpine(float3 foot, float along, float high, float beat, float3 rise, out float3 way, out float air)
            {
                float ripple = ZxNoise(foot.xz * 0.12 - _ZxAirTravel.xy * 1.5);
                air = (1.0 - exp(-1.7 * ZxWindAt(foot.xz) * (0.45 + 1.1 * ripple))) * (1.0 - 0.9 * zxRoom);
                // The hot gas is never quite still: it breathes in calm air and shivers in a gust.
                float shiver = sin(_Time.y * 3.1 + beat * 5.0) * 0.045 + sin(_Time.y * 7.3 + beat * 2.3) * (0.02 + 0.07 * air);
                float cross = (sin(_Time.y * 2.3 + beat * 3.7) * 0.6 + sin(_Time.y * 5.9 + beat) * 0.4) * (0.05 + 0.08 * air);
                float3 down = float3(_ZxWind.x, 0, _ZxWind.y);
                float3 out_ = float3(-_ZxWind.y, 0, _ZxWind.x);
                // An arc: held upright by its heat at the wick, laid over more and more towards the point.
                float start = 0.42 * air, turn = max(0.92 * air + shiver, 0.02);
                float a = start + turn * along;
                float2 arc = float2(cos(start) - cos(a), sin(a) - sin(start)) / turn;
                way = normalize(down * sin(a) + rise * cos(a) + out_ * (2.0 * along * cross));
                return foot + high * (down * arc.x + rise * arc.y + out_ * (along * along * cross));
            }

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
                if (v.mark.w > 0.5)
                {
                    float3 way;
                    float air;
                    float tall = v.mark.y * size * (1.0 + 0.05 * sin(_Time.y * 2.1 + v.mark.x * 4.0) + 0.03 * sin(_Time.y * 5.3 + v.mark.x * 9.0));
                    float3 at = CandleSpine(foot, v.uv.y, tall, v.mark.x, rise, way, air);
                    // Across the flame as it lies, so that leaning never makes it thin.
                    float3 wide = normalize(cross(way, look) + side * 0.05);
                    o.pos = UnityWorldToClipPos(at + wide * (v.uv.x * v.mark.z * size));
                    o.uv = v.uv;
                    o.mark = float4(v.mark.x, air, (1.0 - ZxFogAmount(foot)) * smoothstep(0.12, 0.5, away), 1.0);
                    return o;
                }
                float beat = v.mark.x, wild = saturate(v.mark.y * 2.6);
                float high = v.mark.y * size * (1.0 + wild * (0.10 * sin(_Time.y * 6.7 + beat * 3.0) + 0.06 * sin(_Time.y * 11.9 + beat * 7.0)));
                float2 breeze = _ZxWind.xy * (0.10 + 0.30 * ZxWindAt(foot.xz)) * (1.0 - 0.9 * zxRoom);
                float3 p = foot + side * (v.uv.x * v.mark.z * size) + rise * (v.uv.y * high);
                p.xz += breeze * (v.uv.y * v.uv.y * high * wild);
                o.pos = UnityWorldToClipPos(p);
                o.uv = v.uv;
                o.mark = float4(beat, wild, (1.0 - ZxFogAmount(foot)) * smoothstep(0.12, 0.5, away), 0.0);
                return o;
            }

            half4 FlameFrag(Lick i) : SV_Target
            {
                float4 fire = i.mark.w > 0.5 ? ZxCandle(i.uv, i.mark.y) : ZxFire(i.uv, i.mark.x, i.mark.y, _Time.y);
                return fire * (i.mark.z * ZxSoftMeeting(i.pos, 0.09));
            }
            ENDCG
        }
    }
}
