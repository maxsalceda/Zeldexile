// Measurement material for the hero's skin captures ("-zxink"). It draws the hero's surface with the same sun and
// shadow as ZX_HERO but writes data instead of color. _ProbeMode 0: R = the toon band (N.L), G = cast and cloud
// shadow, so lit = R x G as the surface computes it; B = the sky share of the shade fill (N.y x 0.5 + 0.5, as in
// ZxAmbientFor); A = the body skin weight of HeroSkin.cginc. _ProbeMode 1: the albedo UV, 16 bits each (RG = u over
// -8..2, BA = v, fractional), so every pixel can be traced to its texel. _ProbeMode 2: rest x (RG, -512..512 mm) and
// rest y (BA, 0..1700 mm).
Shader "Hidden/Zeldexile/HeroLightProbe"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Atmosphere.cginc"
            #include "HeroSkin.cginc"

            sampler2D _MainTex;
            float _ProbeMode;
            float _BandOffset, _BandSoftness;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 rest : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 normal : TEXCOORD3;
                UNITY_SHADOW_COORDS(4)
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.rest = v.texcoord2.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_SHADOW(o, v.texcoord1.xy);
                return o;
            }

            float2 Split(float x)
            {
                x = floor(saturate(x) * 65535.0 + 0.5);
                float high = floor(x / 256.0);
                return float2(high, x - high * 256.0) / 255.0;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                if (_ProbeMode > 1.5)
                    return fixed4(Split((i.rest.x + 512.0) / 1024.0), Split(i.rest.y / 1700.0));
                if (_ProbeMode > 0.5)
                    return fixed4(Split((i.uv.x + 8.0) / 10.0), Split(frac(i.uv.y)));
                float3 n = normalize(i.normal);
                float ndl = dot(n, normalize(_WorldSpaceLightPos0.xyz));
                UNITY_LIGHT_ATTENUATION(atten, i, i.world);
                float band = smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl);
                float shade = smoothstep(0.4, 0.6, atten) * ZxCloudShadow(i.world);
                float skin = ZxBodySkin(_MainTex, i.uv, i.rest, tex2D(_MainTex, i.uv).rgb);
                return fixed4(band, shade, saturate(n.y * 0.5 + 0.5), skin);
            }
            ENDCG
        }
    }

    Fallback "Diffuse"
}
