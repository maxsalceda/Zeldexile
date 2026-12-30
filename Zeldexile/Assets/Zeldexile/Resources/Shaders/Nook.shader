// Shade where surfaces meet: the foot of a table, a beam under a roof, a stone in its bed. Read from the depth of the
// screen before anything is lit; the walls, furniture and rock take it into their own shade (Matter.cginc), so leaves,
// people and the sky never darken.
Shader "Zeldexile/Nook"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #pragma target 4.0
        sampler2D_float _CameraDepthTexture;
        float4 _CameraDepthTexture_TexelSize;
        sampler2D _ZxNookRaw;
        float4 _ZxNookLens; // xy size of the view one metre away, z pixels per metre one metre away, w reach in metres
        float4 _ZxNookStep; // xy one pixel along the blur
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
        float Far(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
        float3 Place(float2 uv) { float z = Far(uv); return float3((uv - 0.5) * _ZxNookLens.xy * z, z); }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float2 frag(v2f i) : SV_Target
            {
                float3 p = Place(i.uv);
                if (p.z > 60.0) return float2(1.0, p.z);
                float2 px = _CameraDepthTexture_TexelSize.xy;
                float3 l = p - Place(i.uv - float2(px.x, 0)), r = Place(i.uv + float2(px.x, 0)) - p;
                float3 d = p - Place(i.uv - float2(0, px.y)), u = Place(i.uv + float2(0, px.y)) - p;
                float3 n = normalize(cross(abs(l.z) < abs(r.z) ? l : r, abs(d.z) < abs(u.z) ? d : u));
                if (dot(n, p) > 0.0) n = -n;
                float2 cell = floor(i.pos.xy) % 4.0;
                float turn = (cell.x * 4.0 + cell.y + 0.5) / 16.0 * 6.2832 * 3.0 + cell.x;
                float reach = _ZxNookLens.w, pixels = min(reach * _ZxNookLens.z / p.z, 170.0 * max(1.0, _ZxNookLens.y * _ZxNookLens.z / 1080.0));
                if (pixels < 3.0) return float2(1.0, p.z);
                float sum = 0.0;
                const int taps = 12;
                for (int k = 0; k < taps; k++)
                {
                    float t = (k + 0.5) / taps;
                    float a = turn + t * 6.2832 * 3.0;
                    float2 at = i.uv + float2(cos(a), sin(a)) * (pixels * t * t + 1.5) * px;
                    float3 v = Place(at) - p;
                    float vv = dot(v, v);
                    float near = saturate(1.0 - vv / (reach * reach));
                    sum += near * near * saturate((dot(v, n) - 0.006 - 0.0016 * p.z) / sqrt(vv + 0.0004));
                }
                float open = 1.0 - saturate(sum / taps * 2.1);
                return float2(lerp(open, 1.0, smoothstep(34.0, 58.0, p.z)), p.z);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float2 frag(v2f i) : SV_Target
            {
                float2 c = tex2Dlod(_ZxNookRaw, float4(i.uv, 0, 0)).xy;
                float2 sum = float2(c.x, 1.0);
                for (int k = -3; k <= 3; k++)
                {
                    if (k == 0) continue;
                    float2 s = tex2Dlod(_ZxNookRaw, float4(i.uv + _ZxNookStep.xy * k, 0, 0)).xy;
                    float w = saturate(1.0 - abs(s.y - c.y) / (0.035 * c.y)) * (1.0 - abs(k) * 0.2);
                    sum += float2(s.x, 1.0) * w;
                }
                return float2(sum.x / sum.y, c.y);
            }
            ENDCG
        }
    }
}
