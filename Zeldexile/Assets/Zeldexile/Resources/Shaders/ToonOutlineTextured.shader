// Zeldexile/ToonOutlineSmooth for textured models (the skinned Meshy hero): the same hard two-tone band and screen-
// space contour, with the albedo read from _MainTex x _Color instead of a flat slot color. The Meshy PBR maps
// (metallic, roughness, normal) are left out on purpose: the toon band would flatten them anyway. It does not include
// ToonLighting.cginc: surface passes refer to a struct named Input, and that file declares its own.
Shader "Zeldexile/ToonOutlineTextured"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.58,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.12
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.075
        _RimStrength ("Rim Strength", Range(0,1)) = 0.16
        _OutlineColor ("Outline Color", Color) = (0.07,0.05,0.06,1)
        _OutlineWidth ("Outline Width at Play Distance (m, HeroLine.cginc)", Range(0,0.05)) = 0.0052
        // Share of that width: a face is drawn with a lighter hand than the figure (HeroMaterials, KayaBody).
        _LineShare ("Line Share", Range(0,1)) = 1
        // 1: the line is pressed like a pen, heavier under a shape and lighter on what looks at the sky.
        _LinePress ("Line Press", Range(0,1)) = 0
        // Pixels, only for the head of the old hero (ZX_HERO).
        _OutlineMinPx ("Old Head Line Min (px)", Range(0,4)) = 1.2
        _OutlineMaxPx ("Old Head Line Max (px)", Range(0,8)) = 3
        _OutlineDepth ("Outline Depth Push (m)", Range(0,0.1)) = 0.012
        // 1: the vertex color's alpha thins the line, down to none (Kaya's collar, whose edge lies on the skin and is drawn),
        // and its blue takes the push away next to the ground.
        _OutlineMask ("Outline Mask", Range(0,1)) = 0
        // The vertex color's red (0 along a lock of hair, 1 at its thin end) thins the line toward the tip. At full width the
        // hull opened round every point and each lock ended in a black barb.
        _OutlineTaper ("Outline thins toward lock tips", Range(0,1)) = 0
        // How much nearer to the eye a surface is drawn, in metres, by the share its mesh gives each vertex in the fourth UV
        // (HeroMaterials.Weigh: long hair, down the back). It goes along the eye ray, so nothing moves on the screen: it only
        // wins the depth test against what lies that close in front of it. A shirt that bunches up over the belt in a crouch
        // came through the hair in patches. Shadows and the camera's depth texture keep the surface where it is.
        _Lift ("Drawn Nearer (m), by the fourth UV", Range(0,0.05)) = 0
        _OutlineFold ("Folded limbs, left and right (KayaRig)", Vector) = (0,0,0,0)
        // How far the surface draws in when it casts a shadow. Two layers a finger apart (a calf in a trouser leg) shade each
        // other by a hair in grazing light, and the texels of the shadow map show there as teeth. Below zero it casts none.
        _ShadowPull ("Shadow Pull (m)", Range(-1,0.03)) = 0
        // 1: skin. Its shade takes the light that leans up from the ground, the same all over: under the sky's blue the neck,
        // the shoulders and the arms turned mauve beside the face.
        _SkinFill ("Skin Shade Fill", Range(0,1)) = 0
        // The drawn shade of the heroes (HeroMaterials.DrawShade). At 0 each of these changes nothing.
        // Skin in shade by day: how much of the sky's blue gives way to warm light of the same strength.
        _ShadeWarm ("Warm Shade by Day", Range(0,1)) = 0
        // 1: a cast shadow ends in a cut edge where the light falls full on; where it grazes the edge stays wide.
        _ShadeCut ("Cut Shadow Edge", Range(0,1)) = 0
        // A thread of warm sun on the edge of the figure, only with the sun behind it.
        _SunThread ("Sun Thread", Range(0,2)) = 0
        // Hair (ZX_HAIR). The defaults are Kaya's; HeroMaterials.cs dyes the others.
        _HairTone ("Hair", Color) = (0.158,0.116,0.103,1)
        _HairTip ("Hair, Thin Tips", Color) = (0.205,0.154,0.132,1)
        _HairLock ("Hair, Lighter Lock (a: share)", Color) = (0.455,0.355,0.250,0.55)
        _HairDeep ("Hair, Deep Between Locks", Color) = (0.098,0.070,0.066,1)
        _HairRing ("Hair, Ring of Light", Color) = (0.058,0.048,0.042,1)
        // Mean luma of the painted strokes (0: read from the smallest mip) and how far they may darken and lighten the dye.
        _HairStrokes ("Hair Strokes (mean, darkest, lightest)", Vector) = (0.134,0.88,1.12,0)
        // A band of sheen that goes round the head with the camera, on any smooth lock, broken by the painted strands.
        _HairSheen ("Hair Sheen", Color) = (0,0,0,1)
        // Height of its middle on the lock's bend toward the top of the picture, half its width, and how ragged the strands leave it.
        _HairSheenAt ("Hair Sheen (height, width, ragged, by strand)", Vector) = (0.36,0.10,0.22,0)
        _HairSheenCut ("Hair Sheen Cut in Shapes", Range(0,1)) = 0
        // Strands drawn as on a cel, from the relief the mesh carries (ink.b): 0 leaves the painted strokes alone.
        _HairDrawn ("Hair Drawn (share, groove, crest, softness)", Vector) = (0,0.30,0.70,0.05)
        _HairLine ("Hair, Line Between Strands", Color) = (0.1,0.07,0.13,1)
        _HairCrest ("Hair, Lighter Strand", Color) = (0.3,0.24,0.4,1)
        // A modelled face (ZX_MODELLED_FACE): how much of its shade follows a plain oval instead of the nose and the cheeks.
        _FaceCalm ("Face Shade Calm", Range(0,1)) = 0.94
        // Lashes, brows and the inside of the mouth (ZX_FACE_DETAIL): 1 darkens it toward the throat.
        _Cavity ("Mouth Depth", Range(0,1)) = 0
        // On the hero (ZX_HERO) the body's line is set by the _Ink values below; _OutlineWidth then sizes only the
        // head's line and switches the hull on and off. Everyone else follows HeroLine.cginc.
        _InkPx ("Body Line at Play Distance (px at 1080p)", Range(0,6)) = 2
        _InkScaleRef ("Play Distance (screen heights per m)", Float) = 0.158
        _InkGrowth ("Body Line Growth with Zoom", Range(0,1)) = 0.5
        _InkMinPx ("Body Line Min (px at 1080p)", Range(0,4)) = 1
        _InkMaxPx ("Body Line Max (px at 1080p)", Range(0,8)) = 4
        _InkTone ("Body Line Color from Albedo", Range(0,1)) = 0.65
        // 0 draws the wrong side of cloth too (open collars, sleeves, hems), always in shade; 2 only the right side.
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local __ ZX_HERO
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"
            #include "HeroInk.cginc"
            #include "HeroLine.cginc"

            sampler2D _MainTex;
            fixed4 _OutlineColor;
            float _OutlineWidth, _LineShare, _LinePress;
            float _OutlineMinPx;
            float _OutlineMaxPx;
            float _OutlineDepth, _OutlineMask, _OutlineTaper, _Lift;
            float4 _OutlineFold;
            float _InkPx, _InkScaleRef, _InkGrowth, _InkMinPx, _InkMaxPx, _InkTone;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                #if defined(ZX_HERO)
                half4 ink : TEXCOORD1; // rgb: line color of the body, a: 1 where the head keeps its own line
                #endif
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                #if defined(ZX_HERO)
                o.ink = 0;
                #endif
                if (_OutlineWidth <= 0)
                {
                    o.pos = float4(0, 0, -2, 1);
                    return o;
                }

                float3 view = UnityObjectToViewPos(v.vertex);
                // What is drawn nearer (_Lift) takes its line along, down the same eye ray.
                float nearer = _Lift * v.texcoord3.x;
                if (nearer > 0.0)
                {
                    if (unity_OrthoParams.w > 0.5) view.z += nearer;
                    else view *= 1.0 - nearer / max(length(view), nearer * 4.0);
                }

                float3 n = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                float head = smoothstep(1388.0,1420.0,v.texcoord2.y);
                // The body's hull goes back along the eye ray, so it stays under its own pixel. Pushed along view Z,
                // it slid up to 4 px toward the middle of the screen at close range and hid the line on that side.
                // Where cloth folds onto itself a hull 12 mm back still peeks out in dots. A mesh that masks its line marks those
                // places in the vertex colour (red below 1 on the left side, green on the right), and while that limb is
                // folded the hull stands up to 18 mm further back there. Its silhouette keeps the full line.
                float2 folded = (1.0 - v.color.rg) * _OutlineFold.xy;
                // Next to what lies under it, a sole on the ground or a foot on its sandal, a hull 12 mm back is buried and the
                // line came out in splinters. Blue grows from 0 at that lower edge to 1 above it. At 0 the hull comes forward
                // instead, by some widths of the line and never through a sole (10 mm), and it does not grow downwards: the line
                // stays on the wall in front and stands on the ground at the sides.
                float hug = 1.0 - (1.0 - v.color.b) * _OutlineMask;
                float metresPerPx = length(view) * 2.0 / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1]));
                float ahead = min(0.010, 4.0 * metresPerPx * ZxHeroLine(_OutlineWidth, length(view)));
                float behind = lerp(-ahead, _OutlineDepth, hug) + 0.018 * max(folded.x, folded.y) * _OutlineMask;
                float4 bodyPos = mul(UNITY_MATRIX_P, float4(view * (1.0 + behind / max(length(view), 1e-3)), 1));
                view.z -= _OutlineDepth * (1.0 - 0.89*head);
                float4 pos = mul(UNITY_MATRIX_P, float4(view, 1));

                // The head's reviewed line, kept as it was drawn: it reads P[1][1] with its sign and pushes in view
                // space, so it stays near 1 px and only on the sides of the face.
                float pxPerMeter = _ScreenParams.y * UNITY_MATRIX_P[1][1] * 0.5 / pos.w;
                float px = clamp(_OutlineWidth * pxPerMeter, _OutlineMinPx * ZxFiner(), _OutlineMaxPx * ZxFiner());
                float len = length(n.xy);
                float2 dir = len > 1e-4 ? n.xy / len : float2(0, 0);
                float innerFace = head * smoothstep(21,37,v.texcoord2.z);
                float2 faceLine = dir * px * (1.0 - head*0.26 - innerFace*0.22) * 2.0 / _ScreenParams.xy * pos.w;

                // The body's line. Unity flips the projection when it draws into a texture (post processing does),
                // so the push goes through P itself, sign included, and the width uses |P[1][1]|. The width is set
                // in pixels at 1080p and grows with the square root of the zoom: steady at play distance, a little
                // bolder up close, never a hairline far away.
                float weight = 1.0;
                float3 side = v.normal;
                #if defined(ZX_HERO)
                // HeroInk bakes one welded normal per position in the tangent, so split normals cannot open the hull.
                if (dot(v.tangent.xyz, v.tangent.xyz) > 0.25)
                {
                    side = v.tangent.xyz;
                    weight = saturate(v.tangent.w);
                }
                #endif
                float3 sideView = mul((float3x3)UNITY_MATRIX_IT_MV, side);
                float2 lens = float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]);
                float2 onScreen = sideView.xy * lens * _ScreenParams.xy;
                float reach = length(onScreen);
                if (sideView.y < 0.0) onScreen.y *= hug;
                float2 across = reach > 1e-6 ? onScreen / reach : float2(0, 0);
                #if defined(ZX_HERO)
                float zoom = abs(UNITY_MATRIX_P[1][1]) * 0.5 / bodyPos.w / _InkScaleRef;
                float bodyPx = clamp(_InkPx * pow(zoom, _InkGrowth), _InkMinPx, _InkMaxPx);
                bodyPx = max(bodyPx * weight, _InkMinPx) * (_ScreenParams.y / 1080.0);
                #else
                // Kaya and Anahi: the one law of their line.
                float bodyPx = ZxHeroLine(_OutlineWidth * _LineShare, bodyPos.w) * lerp(1.0, v.color.a, _OutlineMask);
                bodyPx *= 1.0 - _OutlineTaper * smoothstep(0.3, 1.0, v.color.r);
                bodyPx *= lerp(1.0, lerp(1.22, 0.70, saturate(UnityObjectToWorldNormal(v.normal).y * 0.5 + 0.5)), _LinePress);
                #endif
                bodyPos.xy += across * bodyPx * 2.0 / _ScreenParams.xy * bodyPos.w;

                #if defined(ZX_HERO)
                pos.xy += faceLine;
                // Chin, jaw and neck skin keep the head's line untouched; only the body and the collar take the new one.
                float keep = ZxKeepsHeadLine(_MainTex, v.texcoord.xy, v.texcoord2.xyz);
                pos = keep >= 1.0 ? pos : lerp(bodyPos, pos, keep);
                // Line color from the cloth it outlines: the albedo averaged over a few texels, darker and a bit
                // more saturated, so skin gets a warm brown line and the navy cloth a near black one. The world's
                // shade light dims it like the shadow side of the surface; unlit, it glowed orange at night.
                float3 albedo = tex2Dlod(_MainTex, float4(v.texcoord.xy, 0, 3)).rgb;
                float luma = dot(albedo, float3(0.30, 0.59, 0.11));
                float3 deep = saturate(lerp(luma.xxx, albedo, 1.35));
                float3 tone = lerp(_OutlineColor.rgb, deep * deep * 0.5 * ZxAmbient(), _InkTone);
                o.ink = half4(v.texcoord.x < -4.0 ? _OutlineColor.rgb : tone, keep);
                #else
                pos = bodyPos;
                #endif
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                #if defined(ZX_HERO)
                float3 tone = i.ink.a >= 0.999 ? _OutlineColor.rgb : lerp(i.ink.rgb, _OutlineColor.rgb, i.ink.a);
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
                #else
                return fixed4(ZxApplyAtmosphere(_OutlineColor.rgb, i.world), 1);
                #endif
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            #include "HeroHead.cginc"

            float _ShadowPull;

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert (appdata_base v)
            {
                v2f o;
                #if !defined(SHADOWS_CUBE)
                // The camera's depth texture comes from this pass too, with no bias: there the surface stays where it is.
                if (unity_LightShadowBias.z != 0.0)
                {
                    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                    float3 n = UnityObjectToWorldNormal(v.normal);
                    float facing = dot(n, normalize(UnityWorldSpaceLightDir(world)));
                    world -= n * _ShadowPull * sqrt(saturate(1.0 - facing * facing));
                    if (_ZxHeadAt.w > 0.5) world += ZxFaceShadowPull(world);
                    v.vertex = mul(unity_WorldToObject, float4(world, 1));
                }
                #endif
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                #if defined(SHADOWS_CUBE)
                if (_ShadowPull < 0.0) o.pos = float4(0, 0, -2, 1);
                #else
                if (_ShadowPull < 0.0 && unity_LightShadowBias.z != 0.0) o.pos = float4(0, 0, -2, 1);
                #endif
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }

        Cull [_Cull]
        CGPROGRAM
        #pragma surface TexturedSurf ToonTextured fullforwardshadows noambient nofog nometa finalcolor:TexturedFinal vertex:TexturedVertex
        #pragma target 3.0
        // ZX_FACE is Kaya's, a face drawn by formulas; ZX_HAIR is hair coloured by its vertices. ZX_MODELLED_FACE is the skin of
        // a face with real features, ZX_FACE_DETAIL what sits in it: lashes, brows, teeth and tongue.
        #pragma multi_compile_local __ ZX_ENAMEL ZX_HERO ZX_FACE ZX_HAIR ZX_MODELLED_FACE ZX_FACE_DETAIL
        #include "Atmosphere.cginc"

        sampler2D _MainTex;
        #if defined(ZX_HERO)
        #include "HeroExpression.cginc"
        #include "HeroSkin.cginc"
        #endif
        #if defined(ZX_FACE)
        #include "KayaFace.cginc"
        #endif
        #if defined(ZX_MODELLED_FACE) || defined(ZX_FACE_DETAIL)
        #include "HeroHead.cginc"
        float4 _ZxActing; // w: flush of effort
        float4 _ZxMouthDepth; // ahead of the eyes, metres: where the inside of the mouth begins and where it ends
        half _FaceCalm, _Cavity;
        static float3 zxFace; // the normal the light of the face runs on
        #endif
        fixed4 _Color;
        fixed4 _ShadowTint;
        half _BandSoftness;
        half _BandOffset;
        half _RimStrength;
        half _SkinFill, _ShadeWarm, _ShadeCut, _SunThread;
        float3 _DiscCenter, _DiscU, _DiscV;
        float _ShieldTier;
        float _Lift;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float3 rest;
            #if defined(ZX_HAIR)
            float4 ink;
            #endif
            fixed side : VFACE;
        };

        // SurfaceOutput plus the share of the hero's body skin, which the lighting needs for the skin's shade fill.
        struct ToonSurface
        {
            fixed3 Albedo;
            fixed3 Normal;
            fixed3 Emission;
            half Specular;
            fixed Gloss;
            fixed Alpha;
            half Skin;
            half Inside;
        };

        // The world's light in the shade, for a hero: by day and under the open sky part of its blue turns warm. Rooms, caves
        // and the night keep their own colour.
        half3 ShadeLight(float3 n)
        {
            half3 light = ZxAmbientFor(n);
            half3 warm = dot(light, half3(0.30,0.59,0.11)) * half3(1.08,0.98,0.90);
            return lerp(light, warm, _ShadeWarm * _ZxSunDir.w * (1.0 - zxRoom) * (1.0 - 0.6 * _ZxWetness));
        }

        void TexturedVertex(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rest = v.texcoord2.xyz;
            #if defined(ZX_HAIR)
            o.ink = v.color;
            #endif
            // Drawn nearer (_Lift): along the eye ray, so it stays under its own pixels.
            float nearer = _Lift * v.texcoord3.x;
            if (nearer > 0.0)
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                float3 come = unity_OrthoParams.w > 0.5 ? UNITY_MATRIX_V[2].xyz * nearer : toEye * (nearer / max(length(toEye), nearer * 4.0));
                v.vertex = mul(unity_WorldToObject, float4(world + come, 1));
            }
        }

        #if defined(ZX_HAIR)
        fixed4 _HairTone, _HairTip, _HairLock, _HairDeep, _HairRing, _HairSheen, _HairLine, _HairCrest;
        float4 _HairStrokes, _HairSheenAt, _HairDrawn;
        half _HairSheenCut;

        // ink (Tools/Kaya/kaya_cabelo.py): r thin tip, g light that reaches the spot, b back of the lock,
        // a the lighter lock at the front. The painted atlas only lends its brush strokes.
        float3 HeroHair(float4 ink, float3 painted, float3 n, float3 view)
        {
            float mean = _HairStrokes.x;
            UNITY_BRANCH
            if (mean <= 0.0) mean = max(0.02, dot(tex2Dlod(_MainTex, float4(0.5,0.5,0,12)).rgb, float3(0.30,0.59,0.11)));
            float stroke = dot(painted, float3(0.30,0.59,0.11)) / mean;
            // Strokes drawn harder than they were painted (w; 0 as painted).
            stroke += (stroke - 1.0) * _HairStrokes.w;
            float3 dye = lerp(_HairTone.rgb, _HairTip.rgb, saturate(ink.r*0.7 + (ink.b-0.5)*0.6*(1.0-_HairDrawn.x)));
            // Flat strands with a cut edge: the crest of each a lighter tone, the groove between two a dark line. Far away the
            // edge is wider than a strand and they melt into one tone.
            float soft = _HairDrawn.w + 0.7*fwidth(ink.b);
            dye = lerp(dye, _HairCrest.rgb, _HairDrawn.x * smoothstep(_HairDrawn.z - soft, _HairDrawn.z + soft, ink.b));
            dye *= clamp(stroke, _HairStrokes.y, _HairStrokes.z);
            dye = lerp(_HairLine.rgb, dye, lerp(1.0, smoothstep(_HairDrawn.y - soft, _HairDrawn.y + soft, ink.b), _HairDrawn.x));
            dye = lerp(dye, _HairLock.rgb, ink.a * _HairLock.a);
            // The ring of light around a head of hair, broken by the locks: where the lock faces between the eye and the sky.
            float s = dot(n, normalize(view + float3(0,0.95,0)));
            float ring = smoothstep(0.895,0.915,s) * (1.0 - smoothstep(0.945,0.965,s)) * smoothstep(0.55,0.68,ink.b) * smoothstep(0.62,0.80,ink.g);
            dye += _HairRing.rgb * ring;
            // The sheen lies where the lock bends toward the top of the picture: it climbs and falls with the camera and curves
            // round the head, and each strand catches it a little higher or lower.
            float3 rise = UNITY_MATRIX_V[1].xyz;
            float bend = dot(n, rise) + (clamp(stroke, 0.5, 1.5) - 1.0) * _HairSheenAt.z;
            float off = abs(bend - _HairSheenAt.x);
            float band = 1.0 - smoothstep(lerp(0.55, 0.84, _HairSheenCut) * _HairSheenAt.y, _HairSheenAt.y, off);
            band += 0.35 * (1.0 - smoothstep(0.15 * _HairSheenAt.y, 0.40 * _HairSheenAt.y, abs(bend - _HairSheenAt.x - 1.7 * _HairSheenAt.y)));
            // Only the strands painted lighter carry it: a flat lock shows threads of light, never a sheet.
            band *= lerp(1.0, smoothstep(lerp(0.94, 1.02, _HairSheenCut), lerp(1.22, 1.12, _HairSheenCut), stroke), _HairSheenAt.w);
            dye += _HairSheen.rgb * (band * smoothstep(0.15, 0.55, dot(n, view)));
            return lerp(_HairDeep.rgb, dye, smoothstep(0.14,0.60,ink.g));
        }
        #endif

        #if defined(ZX_HERO)
        // Restore the silhouette of the sculpted locks where pale forehead pigment
        // crossed onto the fringe. Work in bind space so the ink stays on each tip.
        float3 Forelock(float3 p, float3 color)
        {
            if (p.y < 1462.0 || p.y > 1550.0 || p.z < 20.0 || abs(p.x) > 62.0) return color;
            float x = abs(p.x);
            float edge = ZxFaceDepth(x,p.y);
            float window = (1.0-smoothstep(49.0,62.0,x)) * (1.0-smoothstep(1536.0,1550.0,p.y));
            float root = lerp(1489.0,1462.0,smoothstep(39.0,48.0,x));
            float strand = smoothstep(edge-1.0,edge+1.6,p.z) * smoothstep(root,root+4.0,p.y);
            float browTop = 1487.25 + min(17.6,0.44*x);
            float bare = smoothstep(browTop-0.5,browTop+1.2,p.y);
            bare = max(bare, (1.0-smoothstep(7.4,11.2,x)) * smoothstep(1470.0,1478.0,p.y));
            float3 skin = float3(0.991,0.754,0.598);
            float fiber = p.x + sin(p.y * 0.046) * 6.0;
            float ribbon = 0.5 + 0.5 * sin(fiber * 0.44 + 0.7*sin(1.9*fiber));
            float3 dye = lerp(float3(0.386,0.148,0.132),float3(0.556,0.276,0.236),
                              smoothstep(1492.0,1540.0,p.y) * 0.75 + ribbon * 0.22);
            color = lerp(color, skin, bare * (1.0-strand) * window);
            float gap = smoothstep(0.51,0.71,color.r);
            dye += float3(0.037,0.020,0.014) * sin(fiber * 0.74 + ribbon * 0.57);
            return lerp(color, dye, strand * window * (0.24 + 0.76*gap));
        }

        // One palette for the old undercoat and the tapered outer locks. The
        // broken band follows the curve of the fringe, even in diffuse light.
        float3 HairColor(float3 p, float facing, float up, float stroke, float seed, float aa)
        {
            float lift = smoothstep(1448.0,1600.0,p.y);
            float3 dye = lerp(float3(0.375,0.138,0.133),float3(0.572,0.241,0.175),lift);
            float stripe = 0.5 + 0.5*sin(stroke*9.0+seed*3.0);
            float sat = smoothstep(0.0,0.75,up);
            float bandY = 1554.0 - 0.0028*p.x*p.x - 0.18*(p.z-45.0);
            float notch = (sin(12.0*stroke+seed*5.2)+sin(stroke*7.0))*1.48;
            float edge = p.y-bandY + notch + seed*5.0;
            float gloss = ZxInk(abs(edge),5.4,1.48+7.0*aa);
            float delta = ZxInk(abs(edge-9.4),1.45,1.22+5.0*aa);
            float cut = smoothstep(0.0,0.22,0.69-abs(stroke));
            float strength = (0.37+0.63*sat)*(0.44+0.42*cut+0.22*stripe);
            dye += float3(0.227,0.154,0.086)*strength*(gloss+delta*0.45*stripe);
            dye *= (0.955+0.074*seed+0.048*sat);
            return lerp(dye,float3(0.189,0.053,0.070),0.61*(1.0-smoothstep(0.03,0.21,facing)));
        }

        // Each sweep has its own curvilinear coordinates. Stroke widths vary
        // from root to tip, and thin lines fade when the strand gets too small.
        float3 DrawLock(float2 uv, float3 p, float facing, float up)
        {
            float id = floor(uv.y*0.5);
            float t = uv.y-2.0*id;
            float u = uv.x+6.0;
            float seed = frac(0.618034*id);
            float aa = clamp(fwidth(u)*0.59,0.013,0.61);
            float clear = 1.0-smoothstep(0.078,0.32,aa);
            float stroke = u+0.18*sin(3.2*t+seed*5.5);
            float inner = ZxInk(abs(stroke+0.53),0.020,aa)*ZxInk(abs(t-0.71),0.21,0.22);
            float fine = ZxInk(abs(u-0.43+0.29*t),0.015,aa)*ZxInk(abs(t-0.43),0.28,0.19);
            float3 dye = HairColor(p,facing,up,stroke,seed,aa);
            float facet = smoothstep(-0.48,-0.36,stroke) - 0.69*smoothstep(0.35,0.46,stroke);
            dye *= 0.894+0.15*facet;
            float streak = ZxInk(abs(u+0.24+t*0.33),0.042,aa)*ZxInk(abs(t-0.51),0.24,0.14);
            dye += float3(0.142,0.090,0.059)*streak*clear;
            float scoreInk = 0.68*smoothstep(0.84,0.993,abs(u))*smoothstep(0.20,0.62,t);
            scoreInk = max(scoreInk,clear*(0.51*inner+0.33*fine));
            return lerp(dye,float3(0.181,0.047,0.062),scoreInk);
        }
        #endif

        // Eight rays set in a double ring, with enamel between the raised brass lines.
        #if defined(ZX_ENAMEL)
        float3 Compass(float3 world, out float brass)
        {
            float3 localP = mul(unity_WorldToObject, float4(world, 1)).xyz - _DiscCenter;
            float2 p = float2(dot(localP, _DiscU), dot(localP, _DiscV));
            float radius = length(p);
            float2 a = abs(p);
            float2 b = abs(float2(p.x+p.y, p.x-p.y)) * 0.7071;
            float rays = min(max(a.x,a.y) + 3.6 * min(a.x,a.y) - 0.88,
                             max(b.x,b.y) + 3.2 * min(b.x,b.y) - 0.68);
            float rings = min(abs(radius - 0.885) - 0.021, abs(radius - 0.395) - 0.019);
            float d = min(rings, rays * 0.27);
            float aa = max(0.003, fwidth(radius) * 0.60);
            brass = 1.0 - smoothstep(-aa, aa, d);
            float fade = 1.0 - smoothstep(0.04,0.11,aa);
            float metal = step(1.5, _ShieldTier);
            float ancient = step(4.5, _ShieldTier);
            float3 base = lerp(float3(0.045,0.11,0.22), float3(0.08,0.55,0.55), saturate(radius + p.y * 0.26));
            base *= 1.0 - 0.42 * smoothstep(0.86,0.96,radius);
            // On a starter lid, warm wood shows through the turquoise paint.
            // The joints follow the travelling disc, even when it changes hands.
            float2 woodUV = p * float2(14.0,1.8);
            woodUV.x += ZxNoise(woodUV * 0.45) * 0.95;
            float knot = ZxNoise(woodUV) * 0.7 + ZxNoise(woodUV * 2.8) * 0.3;
            float seam = 1.0 - smoothstep(0.003,0.012+aa,abs(frac(2.5 * p.x+0.5)-0.5) * 0.4);
            float wood = (1.0 - metal) * fade;
            base *= 1.0 + (knot - 0.52) * wood * 0.48;
            base = lerp(base, float3(0.63,0.35,0.17), wood * smoothstep(0.71,0.88,knot) * 0.75);
            base *= 1.0 - seam * wood * 0.46;
            // Bevel the sun's rays along the diagonals. Fine engraving fades
            // before its width drops below a pixel.
            float angle = atan2(p.y,p.x + 0.00001);
            float flute = smoothstep(-0.10,0.10,sin(angle * 8.0));
            float3 gold = lerp(float3(0.87,0.48,0.17),float3(1.0,0.82,0.40),flute);
            gold = lerp(gold, float3(0.24,0.98,0.95), ancient);
            float score = (1.0 - smoothstep(0.0,0.012+aa,abs(d+0.023))) * fade;
            gold *= 1.0 - 0.31 * score;
            float3 pigment = lerp(base, gold, brass);
            float patina = ZxNoise(p*31.0) * 0.66 + ZxNoise(p*92.0) * 0.34;
            pigment *= 1.0 + fade * (patina - 0.50) * 0.20;
            brass *= lerp(0.47,0.96,metal);
            return pigment;
        }
        #endif

        void TexturedSurf (Input IN, inout ToonSurface o)
        {
            o.Skin = _SkinFill;
            float up = saturate(IN.worldNormal.y);
        #if defined(ZX_ENAMEL)
            float brass;
            float3 albedo = Compass(IN.worldPos, brass);
            o.Specular = brass;
        #else
            float3 albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            #if defined(ZX_FACE)
            float glow;
            albedo = KayaFace(IN.uv_MainTex, albedo, glow);
            o.Emission += glow * (0.11 + 0.20*saturate(ZxAmbient().g));
            #elif defined(ZX_HAIR)
            albedo = HeroHair(IN.ink, albedo, normalize(IN.worldNormal), normalize(UnityWorldSpaceViewDir(IN.worldPos)));
            #elif defined(ZX_MODELLED_FACE)
            zxFace = normalize(IN.worldNormal);
            if (_ZxHeadAt.w > 0.5)
            {
                float3 p = ZxInHead(IN.worldPos);
                zxFace = ZxFaceNormal(p, zxFace, _FaceCalm);
                // The blood of a run, across the cheeks and lightly over the nose: the drawn face's own wash.
                float unit = _ZxHeadUp.w / 0.100;
                float2 cheek = float2(abs(p.x) - 0.036 * unit, p.y + 0.030 * unit) / float2(0.031 * unit, 0.019 * unit);
                float2 nose = float2(p.x, p.y + 0.032 * unit) / float2(0.022 * unit, 0.012 * unit);
                float2 wash = saturate(1.0 - float2(dot(cheek, cheek), dot(nose, nose)));
                float blood = saturate(wash.x * wash.x + 0.4 * wash.y * wash.y);
                albedo *= 1.0 - float3(0.0, 0.11, 0.095) * (blood * saturate(_ZxActing.w) * ZxFaceFront(p));
            }
            #elif defined(ZX_FACE_DETAIL)
            zxFace = normalize(IN.worldNormal);
            float deep = 0.55;
            if (_ZxHeadAt.w > 0.5)
            {
                float3 p = ZxInHead(IN.worldPos);
                zxFace = ZxFaceNormal(p, _ZxHeadAhead.xyz, 1.0);
                float run = max(0.004, _ZxMouthDepth.x - _ZxMouthDepth.y);
                deep = 1.0 - 0.86 * smoothstep(0.06, 0.72, (_ZxMouthDepth.x - p.z) / run);
            }
            albedo *= lerp(1.0, deep, _Cavity);
            #endif
            #if defined(ZX_HERO)
            // Warm reflected light in the face shadows. A broken amber band grazes
            // only the darker, red-painted locks, never the white wraps or teeth.
            albedo = Forelock(IN.rest, albedo);
            float portrait, shine;
            albedo = HeroExpression(IN.rest, albedo, portrait, shine);
            o.Emission += shine * (0.11 + 0.20*saturate(ZxAmbient().g));
            float head = smoothstep(1360.0,1410.0,IN.rest.y);
            float fleck = smoothstep(1508.0,1532.0,IN.rest.y) * smoothstep(0.09,0.23,albedo.g-albedo.b);
            // Small pieces of jacket teal in the baked tuft above the ear.
            float cool = max(albedo.b, albedo.g) - albedo.r;
            fleck = max(fleck, smoothstep(1490.0,1508.0,IN.rest.y) * smoothstep(-0.012,0.034,cool));
            float temple = smoothstep(54.0,66.0,abs(IN.rest.x)) * smoothstep(1495.0,1509.0,IN.rest.y);
            float ash = temple * smoothstep(-0.18,-0.045,cool);
            albedo = lerp(albedo,float3(0.59,0.275,0.209),fleck*(1.0-portrait));
            albedo = lerp(albedo,float3(0.378,0.147,0.126),ash*(1.0-portrait));
            float warmth = smoothstep(0.06,0.17,albedo.r - albedo.g);
            // The body's skin takes part of the head's warm tone: lit, it then matches the upper neck's skin,
            // and the whole tone turned the lit chest cream. Just under the 1388 mm seam it mirrors the head's
            // rising ramp instead, so both sides of the seam average the same tone; the face-like fill (o.Skin)
            // fades in below the seam for the same reason.
            float bodySkin = ZxBodySkin(_MainTex, IN.uv_MainTex, IN.rest, albedo);
            o.Skin = bodySkin * (1.0 - smoothstep(1360.0,1388.0,IN.rest.y));
            float mirror = smoothstep(1360.0,1410.0,2776.0 - IN.rest.y);
            float tone = max(head, bodySkin * lerp(0.4, mirror, smoothstep(1340.0,1376.0,IN.rest.y)));
            float skin = tone * warmth * smoothstep(0.60,0.90,albedo.r);
            float hair = (1.0-portrait) * head * warmth * (1.0 - smoothstep(0.33,0.48,albedo.g));
            albedo *= 1.0 + skin * float3(0.055,0.092,0.047);
            float facing = saturate(dot(normalize(IN.worldNormal),normalize(UnityWorldSpaceViewDir(IN.worldPos))));
            if (IN.uv_MainTex.x < -4.0)
            {
                albedo = DrawLock(IN.uv_MainTex,IN.rest,facing,up);
                hair = 1.0;
                o.Emission = 0;
            }
            else if (IN.rest.y > 1425.0)
            {
                float solid = max(smoothstep(1519.0,1534.0,IN.rest.y),smoothstep(68.0,81.0,abs(IN.rest.x)));
                solid = max(solid,smoothstep(57.0,77.0,-IN.rest.z));
                solid *= smoothstep(1425.0,1448.0,IN.rest.y);
                hair = max(hair,solid*(1.0-portrait));
                float drift = sin(IN.rest.y*0.035)*6.9;
                float fiber = lerp(IN.rest.x,IN.rest.z,smoothstep(48.0,94.0,abs(IN.rest.x))) + drift;
                float across = sin(fiber*0.093);
                float3 baseDye = HairColor(IN.rest,facing,up,across,0.42,0.21);
                baseDye *= 0.89 + 0.17*smoothstep(0.29,0.6,albedo.r);
                albedo = lerp(albedo,baseDye,0.95*hair);
            }
            #endif
            // Pigment masks from the painted jacket, excluding the neutral wraps and skin.
            #if !defined(ZX_FACE) && !defined(ZX_HAIR) && !defined(ZX_FACE_DETAIL)
            float teal = smoothstep(0.035,0.18,min(albedo.b,albedo.g) - albedo.r);
            float trim = smoothstep(0.16,0.31,albedo.g - albedo.b) * smoothstep(0.54,0.78,albedo.g);
            #if defined(ZX_HERO)
            trim *= 1.0 - head;
            teal *= 1.0 - portrait;
            #endif
            albedo *= lerp(1.0, float3(0.86,1.21,1.12), teal);
            albedo = lerp(albedo, float3(1.0,0.75,0.32), trim * 0.43);
            o.Specular = trim * 0.52;
            #endif
            #if defined(ZX_HERO)
            o.Specular += hair * 0.13;
            float2 thread = IN.uv_MainTex * 760.0;
            float clarity = 1.0 - smoothstep(0.12,0.48,length(fwidth(thread)));
            float weave = sin(thread.x * 6.283) * sin(thread.y * 6.283);
            albedo *= 1.0 + 0.075 * weave * clarity * teal;
            // Water on the jacket and the tops of locks catches a broken
            // line of skylight even when clouds hide the directional light.
            float2 cloth = IN.uv_MainTex * float2(278,343);
            float visible = 1.0 - smoothstep(0.21,0.84,length(fwidth(cloth)));
            if (_ZxWetness > 0.01 && visible > 0)
            {
                float grain = ZxHash(floor(cloth));
                float drop = 1 - smoothstep(0.065,0.28,length(frac(cloth)-0.5));
                float glint = drop * smoothstep(0.76,0.99,grain) * visible;
                float coat = saturate(teal + hair * 0.93 + trim * 0.64);
                o.Emission += float3(0.47,0.73,0.91) * glint * coat * _ZxWetness * (0.17 + 0.64*up);
            }
            #endif
        #endif
            ZxEnter(IN.worldPos);
            albedo *= lerp(1.0, 0.68, _ZxWetness * (0.4 + 0.6 * up));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(IN.worldPos);
            o.Inside = IN.side < 0 ? 1 : 0;
            o.Alpha = 1;
        }

        void TexturedFinal (Input IN, ToonSurface o, inout fixed4 color)
        {
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
        #else
            #if defined(ZX_HERO)
            // Place the warm contour over the rim light, where the bridge,
            // lips and jaw turn away from the camera. Fade at play distance.
            float closeUp = 1.0 - smoothstep(1.8,4.1,distance(_WorldSpaceCameraPos,IN.worldPos));
            if (IN.rest.y>1396.0 && closeUp>0.0)
            {
                float facing = dot(normalize(IN.worldNormal),normalize(UnityWorldSpaceViewDir(IN.worldPos)));
                float face = smoothstep(-18.0,18.0,IN.rest.z)*(1.0-smoothstep(1494.0,1512.0,IN.rest.y));
                float edgeAA = min(0.16,0.36*fwidth(facing));
                float ink = 1.0 - smoothstep(0.046-edgeAA,lerp(0.174,0.235,face)+edgeAA,facing);
                float3 tint = lerp(float3(0.28,0.117,0.151),float3(0.58,0.302,0.255),face);
                color.rgb *= lerp(1.0,tint,ink*closeUp*0.84);
            }
            #endif
            color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
        #endif
        }

        #if defined(ZX_FACE_DETAIL)
        // Lashes, brows, teeth and tongue have no shade, rim or gleam of their own: they take the light of the face round them.
        half4 LightingToonTextured (ToonSurface s, half3 lightDir, half3 viewDir, half atten)
        {
            half facing = smoothstep(_BandOffset - 0.22, _BandOffset + 0.22, dot(zxFace, lightDir));
        #ifdef UNITY_PASS_FORWARDADD
            return half4(s.Albedo * _LightColor0.rgb * (facing * atten), s.Alpha);
        #else
            half lit = facing * smoothstep(0.12, 0.88, atten) * s.Gloss;
            half3 c = lerp(s.Albedo * _ShadowTint.rgb * ShadeLight(float3(zxFace.x, -0.3, zxFace.z)), s.Albedo * _LightColor0.rgb, lit);
            half3 skyFill = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            return half4(c + (1.0 - _ZxSunDir.w) * _ZxKeyLight.w * 0.09 * skyFill * s.Albedo, s.Alpha);
        #endif
        }
        #else
        half4 LightingToonTextured (ToonSurface s, half3 lightDir, half3 viewDir, half atten)
        {
        #if defined(ZX_MODELLED_FACE)
            s.Normal = zxFace;
        #endif
            half ndl = dot(s.Normal, lightDir);
        #ifdef UNITY_PASS_FORWARDADD
            if (s.Inside > 0.5) return half4(0, 0, 0, s.Alpha);
            half3 added = s.Albedo * _LightColor0.rgb * smoothstep(_BandOffset - _BandSoftness, _BandOffset + _BandSoftness, ndl) * atten;
            return half4(added, s.Alpha);
        #else
            if (s.Inside > 0.5) return half4(s.Albedo * _ShadowTint.rgb * ZxAmbientFor(-s.Normal) * 0.78, s.Alpha);
            // Where the light grazes, the shadow map is only sure to a texel or two: a wider step there blurs its teeth.
            half unsure = lerp(0.38, lerp(0.1, 0.045, _ShadeCut), smoothstep(0.12, lerp(0.50, 0.34, _ShadeCut), ndl));
            half shadow = smoothstep(0.5 - unsure, 0.5 + unsure, atten) * s.Gloss;
            // Never narrower than the pixel, or the edge of the band crawls when the figure moves.
            half band = max(_BandSoftness, 0.75 * fwidth(ndl) * _ShadeCut);
            half lit = smoothstep(_BandOffset - band, _BandOffset + band, ndl) * shadow;
            // The world's own fill (sky above, ground bounce below) reaches the shadow side, so the hero belongs
            // to the place and the hour; a thin rim, sky-colored in shade and sun-colored in light, keeps the
            // silhouette apart from the background.
            // Body skin takes its fill from the face's side of the dome (the face's normals lean down, N.y about
            // -0.3): under the cool tint, the sky's blue on the up-facing neck and chest turned them mauve.
            float3 fill = s.Normal;
            fill.y = lerp(fill.y, -0.3, s.Skin);
            half3 shadowSide = s.Albedo * _ShadowTint.rgb * ShadeLight(fill);
            half3 litSide = s.Albedo * _LightColor0.rgb * (0.92 + 0.13 * saturate(ndl));
            half3 c = lerp(shadowSide, litSide, lit);
            half3 h = normalize(lightDir + normalize(viewDir));
            half glint = smoothstep(0.935, 0.98, dot(h, s.Normal));
            c += _LightColor0.rgb * lit * glint * (s.Specular * half3(0.38,0.30,0.18) + _ZxWetness * 0.075);
            half rim = smoothstep(0.68, 0.82, 1.0 - saturate(dot(normalize(viewDir), s.Normal)));
            half3 rimColor = lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit);
            c += rimColor * rim * _RimStrength * (0.45 + 0.55 * lit);
            // Against the sun: the edge that looks at it, cut thin and warm, as on a cel. Not the wrong side of a lock,
            // which would light up whole.
            half behind = smoothstep(0.10, 0.70, -dot(lightDir, normalize(viewDir)));
            half toEye = dot(normalize(viewDir), s.Normal);
            half eyeSoft = 0.02 + 0.5 * fwidth(toEye);
            half struck = shadow * smoothstep(0.02, 0.20, ndl);
            #if defined(ZX_HAIR)
            // Thin locks let the sun through at the edge, where they shade themselves: half a shadow is light enough there.
            struck = max(struck, smoothstep(0.02, 0.35, atten) * s.Gloss * smoothstep(-0.12, 0.08, ndl));
            #endif
            c += _LightColor0.rgb * half3(1.0,0.70,0.38) * (_SunThread * behind * struck
                * (1.0 - smoothstep(0.24 - eyeSoft, 0.24 + eyeSoft, toEye)) * smoothstep(-0.02, 0.03, toEye));
            // At dusk the horizon alone is too dark for the back of the jacket.
            // Catch cool skylight across the shoulders and the upper hair fringe.
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w;
            half upper = smoothstep(-0.38,0.56,s.Normal.y);
            half edge = 1.0 - saturate(dot(normalize(viewDir),s.Normal));
            half3 skyFill = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            // Body skin catches it as the face does, or the up-facing chest glows grey above the face at night.
            half upperFill = smoothstep(-0.38,0.56,fill.y);
            c += night * skyFill * ((0.088 + upperFill * 0.114) * s.Albedo +
                _RimStrength * smoothstep(0.46,0.91,edge) * (0.146 + 0.59 * upper));
            half damp = _ZxWetness * (0.28 + 0.72*upper);
            c += damp * half3(0.52,0.73,0.99) * (0.084 * smoothstep(0.28,0.77,edge)
                    + 0.085 * upper * s.Albedo + 0.024 * s.Specular);
            return half4(c, s.Alpha);
        #endif
        }
        #endif
        ENDCG
    }

    Fallback "Diffuse"
}
