// An eyeball of a modelled face (Anahi_Olhos). The first UV is the ball seen from the front: the pupil in the middle of the
// square, one unit a diameter; the second UV's x tells the left eye (0) from the right (1). The iris lies under the cornea
// and slides as it is seen from the side, the pupil opens in the dark, the reflection goes with the iris, a little behind it
// (the side it lies on comes from the light), and the upper lid shades the top (its edge comes from ModelledFace.cs).
Shader "Zeldexile/HeroEye"
{
    Properties
    {
        _MainTex ("White and Iris, from the front", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.70,0.62,0.72,1)
        // In the units of the UV: the ring round the iris.
        _IrisRadius ("Iris Radius", Range(0.05,0.45)) = 0.27
        _IrisDepth ("Iris Depth", Range(0,1.5)) = 0.85
        _PupilBright ("Pupil in Full Light", Range(0.5,1)) = 0.88
        _PupilDark ("Pupil in the Dark", Range(1,1.6)) = 1.30
        _Glint ("Reflection", Range(0,1)) = 1
        _ShadowPull ("Shadow Pull (m): below zero it casts none", Range(-1,0.03)) = -1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // The depth of the scene (water, corners, shadows received) comes from this pass.
        UsePass "Zeldexile/ToonOutlineTextured/SHADOWCASTER"

        CGPROGRAM
        #pragma surface EyeSurf HeroEye fullforwardshadows noambient nofog nometa finalcolor:EyeFinal vertex:EyeVertex
        #pragma target 3.0
        #include "Atmosphere.cginc"
        #include "HeroHead.cginc"

        sampler2D _MainTex;
        fixed4 _Color, _ShadowTint;
        half _IrisRadius, _IrisDepth, _PupilBright, _PupilDark, _Glint;
        float4 _ZxEyeL, _ZxEyeR; // middle of each ball in the world, metres; w: its radius
        float4 _ZxLids;          // upper and lower edge of the lids, left eye and right, in radii from the middle
        float _ZxPupil;          // 1, or more in fright; 0 when nobody drives the face

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float which;
        };

        static float3 zxAhead; // the light of the face, not of the ball

        void EyeVertex(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.which = v.texcoord1.x;
        }

        float EyeSpot(float3 n, float3 toward, float size)
        {
            float3 off = n - normalize(toward);
            float d = length(float2(dot(off, UNITY_MATRIX_V[0].xyz), 0.84 * dot(off, UNITY_MATRIX_V[1].xyz)));
            float aa = max(0.012, 0.8 * fwidth(d));
            return (1.0 - smoothstep(size - aa, size + aa, d)) * saturate(0.3 + 0.7 * size / aa);
        }

        void EyeSurf (Input IN, inout SurfaceOutput o)
        {
            ZxEnter(IN.worldPos);
            float3 n = normalize(IN.worldNormal);
            float3 view = normalize(UnityWorldSpaceViewDir(IN.worldPos));
            float2 q = (IN.uv_MainTex - 0.5) * 2.0;
            float2 inside = q * min(1.0, 0.985 / max(length(q), 1e-4));

            // The ball's own axes, from how its frontal picture runs over it.
            float3 dx = ddx(IN.worldPos), dy = ddy(IN.worldPos);
            float2 ux = ddx(q), uy = ddy(q);
            float3 a = cross(dy, n), b = cross(n, dx);
            float turned = dot(dx, a) < 0.0 ? -1.0 : 1.0;
            float3 across = (a * ux.x + b * uy.x) * turned, along = (a * ux.y + b * uy.y) * turned;
            across = across / max(length(across), 1e-12) * sqrt(1.0 - inside.x * inside.x) + n * inside.x;
            along = along / max(length(along), 1e-12) * sqrt(1.0 - inside.y * inside.y) + n * inside.y;
            float3 out_ = cross(across, along);
            out_ = normalize(dot(out_, n) < 0.0 ? -out_ : out_);

            // The iris is flat behind the bulge: seen from the side it slides toward the far edge. At its ring it meets the ball.
            float iris = 2.0 * _IrisRadius;
            float r = length(q);
            float pixel = length(fwidth(q));
            float behind = max(0.0, sqrt(saturate(1.0 - r * r)) - sqrt(1.0 - iris * iris));
            float2 slide = float2(dot(view, across), dot(view, along)) / max(0.40, dot(view, out_));
            float2 p = q - slide * (behind * _IrisDepth * saturate(1.4 - 3.0 * pixel));

            float3 around = ZxAmbientFor(float3(0, 0.2, 0));
            float light = dot(around, float3(0.30, 0.59, 0.11));
            float wide = lerp(_PupilDark, _PupilBright, smoothstep(0.25, 0.95, light)) * (_ZxPupil > 0.0 ? _ZxPupil : 1.0);
            float s = length(p);
            p *= lerp(1.0 / wide, 1.0, smoothstep(0.0, iris * 0.96, s));
            float3 c = tex2D(_MainTex, p * 0.5 + 0.5).rgb * _Color.rgb;

            // Where the pixel is on the face: the lids shade the ball, whichever way it has turned.
            float4 ball = IN.which < 0.5 ? _ZxEyeL : _ZxEyeR;
            float2 lids = IN.which < 0.5 ? _ZxLids.xy : _ZxLids.zw;
            float2 at = q;
            zxAhead = out_;
            if (ball.w > 0.0)
            {
                float3 d = IN.worldPos - ball.xyz;
                at = float2(dot(d, _ZxHeadRight.xyz), dot(d, _ZxHeadUp.xyz)) / ball.w;
                zxAhead = ZxFaceNormal(ZxInHead(IN.worldPos), _ZxHeadAhead.xyz, 1.0);
            }
            else lids = float2(0.50, -0.58);
            float shade = 1.0 - smoothstep(0.02, 0.42, lids.x - 0.30 * at.x * at.x - at.y);
            float corner = smoothstep(0.58, 1.05, abs(at.x));
            c *= lerp(1.0, float3(0.56, 0.50, 0.62), shade * 0.85);
            c *= 1.0 - float3(0.12, 0.20, 0.18) * corner;

            // One window of light on the side the sun or the moon comes from, the same in both eyes, and its echo across.
            float side = dot(_ZxSunDir.xyz, UNITY_MATRIX_V[0].xyz) * (2.0 * _ZxSunDir.w - 1.0);
            side = abs(side) < 1e-4 ? -1.0 : clamp(5.0 * side, -1.0, 1.0);
            // It is drawn on the iris and goes where she looks. Fixed before the camera, it stayed in the middle of the eye while
            // the iris went to a corner: a pale blot on the white, and an iris without its light.
            float3 gaze = normalize(lerp(view, out_, 0.8));
            float over = lerp(0.15, 1.0, 1.0 - smoothstep(iris * 0.86, iris * 1.04, r));
            float spot = EyeSpot(n, gaze + UNITY_MATRIX_V[1].xyz * 0.19 + UNITY_MATRIX_V[0].xyz * (0.17 * side), 0.115);
            float echo = EyeSpot(n, gaze - UNITY_MATRIX_V[1].xyz * 0.21 - UNITY_MATRIX_V[0].xyz * (0.15 * side), 0.055) * 0.55;
            float glint = saturate(spot + echo) * over * _Glint * (1.0 - 0.30 * shade);
            c = lerp(c, 1.0, glint);

            o.Albedo = c;
            // It mirrors what light there is and none of its own.
            o.Emission = glint * 0.26 * saturate(light) * around;
            o.Gloss = ZxCloudShadow(IN.worldPos);
            o.Alpha = 1;
        }

        void EyeFinal (Input IN, SurfaceOutput o, inout fixed4 color)
        {
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
        #else
            color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
        #endif
        }

        // The same light as the lashes and the brows (ToonOutlineTextured, ZX_FACE_DETAIL), so the eye never leaves its face.
        half4 LightingHeroEye (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half facing = smoothstep(-0.12, 0.32, dot(zxAhead, lightDir));
        #ifdef UNITY_PASS_FORWARDADD
            return half4(s.Albedo * _LightColor0.rgb * (facing * atten), s.Alpha);
        #else
            half lit = facing * smoothstep(0.12, 0.88, atten) * s.Gloss;
            half3 c = lerp(s.Albedo * _ShadowTint.rgb * ZxAmbientFor(float3(zxAhead.x, -0.3, zxAhead.z)), s.Albedo * _LightColor0.rgb, lit);
            half3 skyFill = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            return half4(c + (1.0 - _ZxSunDir.w) * _ZxKeyLight.w * 0.09 * skyFill * s.Albedo, s.Alpha);
        #endif
        }
        ENDCG
    }

    Fallback "Diffuse"
}
