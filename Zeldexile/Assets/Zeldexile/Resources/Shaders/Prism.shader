// The split ray of the Mapinguari. _Shape 0: a ray (v across it); 1: the pool of light where it lands and
// the glow of the eye; 3: the scorched line it leaves. It darkens a little of what is behind, so the red reads on sunlit ground.
Shader "Zeldexile/Prism"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,0.08,0.08,1)
        _Power ("Power", Range(0,2)) = 1
        _Shape ("Shape", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Tint;
            half _Power, _Shape;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; half4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half3 red = _Tint.rgb * i.color.rgb;
                half3 hot = lerp(red, half3(1.0, 0.86, 0.78), 0.8);
                half core, halo;
                if (_Shape < 0.5)
                {
                    half d = abs(i.uv.y - 0.5) * 2.0;
                    // A slow drift along the ray, never a flicker.
                    d += 0.05 * sin(i.uv.x * 38.0 - _Time.y * 9.0);
                    core = smoothstep(0.36, 0.10, d);
                    halo = saturate(1.0 - d);
                    halo *= halo;
                }
                else if (_Shape < 1.5)
                {
                    half r = length(i.uv - 0.5) * 2.0;
                    core = smoothstep(0.34, 0.08, r);
                    halo = saturate(1.0 - r);
                    halo *= halo;
                }
                else
                {
                    half d = abs(i.uv.y - 0.5) * 2.0;
                    core = 0.0;
                    halo = saturate(1.0 - d) * 0.85;
                }
                half k = _Power * i.color.a;
                half3 c = red * halo * 0.95 + hot * core * 1.15;
                half a = saturate(core * 0.9 + halo * 0.55);
                return half4(c * k, saturate(a * k));
            }
            ENDCG
        }
    }
}
