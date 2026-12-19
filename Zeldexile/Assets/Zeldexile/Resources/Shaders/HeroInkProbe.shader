// Measurement material for the "-zxink" capture and the contour tests. It paints the hero's surface with data
// instead of light: RG = view depth (16 bits over 16 m), B = rest height (1280..1480 mm), A = the line-width
// weight baked in the tangent. With _ProbeMode 1 it shows where the head's line is kept instead: R = the share of
// the head's line (HeroInk.cginc, read from _MainTex), B = rest depth z (-160..+90 mm), so the face (z > -5 mm) can be
// told from the collar and the nape. It has no hull, and casts the same shadow as the hero, so a frame drawn with it
// differs from the normal one only where the body itself shows.
Shader "Hidden/Zeldexile/HeroInkProbe"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HeroInk.cginc"

            sampler2D _MainTex;
            float _ProbeMode;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 data : TEXCOORD0;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float keep = _ProbeMode > 0.5 ? ZxKeepsHeadLine(_MainTex, v.texcoord.xy, v.texcoord2.xyz) : 0.0;
                o.data = float4(-UnityObjectToViewPos(v.vertex).z, v.texcoord2.y, v.tangent.w, keep);
                o.data.z = _ProbeMode > 0.5 ? v.texcoord2.z : o.data.z;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                if (_ProbeMode > 0.5)
                    return fixed4(saturate(i.data.w), 0, saturate((i.data.z + 160.0) / 250.0), 1);
                float depth = saturate(i.data.x / 16.0) * 65535.0;
                float high = floor(depth / 256.0);
                float low = floor(depth - high * 256.0);
                return fixed4(high / 255.0, low / 255.0, saturate((i.data.y - 1280.0) / 200.0), saturate(i.data.z));
            }
            ENDCG
        }
    }

    Fallback "Diffuse"
}
