// People of the valley: the painted two-tone look of the hero and the creatures. The alpha of the albedo is a mask,
// not transparency: 1 is the painting as it is, 0.5 the eyelid and 0 the lashes of the closed eye, shown while
// _Blink is on; only the meshes for far away use it. Up close the eyes are drawn here, over the second UV (the place on
// the face seen from the front, in decimetres from between the eyes), so that they look around and the lids travel; the
// third UV marks the inside of the mouth, which the shapes of the mesh open. Tools/Moradores/mor_rosto_vivo.py paints
// the same eyes and writes the numbers. _Dye recolours the teal cloth, so neighbours that share a body dress differently.
Shader "Zeldexile/Villager"
{
    Properties
    {
        _MainTex ("Albedo (A: eyelids)", 2D) = "white" {}
        [HideInInspector] _PortraitRight ("Head right, portrait enabled", Vector) = (0,0,0,0)
        [HideInInspector] _PortraitUp ("Head up", Vector) = (0,1,0,0)
        [HideInInspector] _PortraitCenter ("Head center", Vector) = (0,0,0,0)
        _Dye ("Cloth Dye (A: amount)", Color) = (1,1,1,0)
        _Lid ("Eyelid", Color) = (0.6,0.4,0.3,1)
        _Blink ("Blink", Range(0,1)) = 0
        _EyeL ("Eye L (centre, half size)", Vector) = (-0.35,0,0.14,0.08)
        _EyeR ("Eye R (centre, half size)", Vector) = (0.35,0,0.14,0.08)
        _Iris ("Iris (A: radius, dm)", Vector) = (0.3,0.17,0.08,0.08)
        _Lash ("Lash (thickness), Tooth Gap (centre, half width)", Vector) = (0.25,0,0,0)
        _Look ("Gaze of each eye (L xy, R zw, dm)", Vector) = (0,0,0,0)
        _Lids ("Lids (upper L R, lower L R)", Vector) = (0,0,0,0)
        _Mouth ("Mouth (centre, half width, opening, how round; dm)", Vector) = (0,0.35,0,0)
        _Ball ("White of the eyes", Color) = (0.96,0.945,0.93,1)
        _Shape ("Eye (tilt, upper, lower, depth)", Vector) = (0.10,0.60,0.80,0.92)
        _Shape2 ("Eye (peak outwards, lower rim, wing of the lashes, slant of the lids)", Vector) = (0,1,0,0)
        _Painted ("Eyes of the sculpture: only lids and lashes are drawn", Range(0,1)) = 0
        _ShadowTint ("Shadow Tint", Color) = (0.68,0.61,0.72,1)
        _BandOffset ("Band Offset (N.L)", Range(-0.5,0.5)) = -0.10
        _BandSoftness ("Band Softness", Range(0.001,0.2)) = 0.085
        _RimStrength ("Rim Strength", Range(0,1)) = 0.17
        _OutlineColor ("Outline Color", Color) = (0.075,0.050,0.055,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.05)) = 0.0052
        _OutlineMaxPx ("Outline Max (px)", Range(0,8)) = 2.6
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Atmosphere.cginc"

            sampler2D _MainTex;
            fixed4 _OutlineColor;
            float _OutlineWidth, _OutlineMaxPx;
            float4 _PortraitRight;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float inside : TEXCOORD2;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.texcoord.xy;
                o.inside = v.texcoord2.x;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view * (1.0 + 0.004 / max(length(view), 1e-3)), 1));
                float3 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 side = n.xy * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * _ScreenParams.xy;
                float reach = length(side);
                side = reach > 1e-6 ? side / reach : float2(0, 0);
                float px = _OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / pos.w;
                // Far away the line thins out with the body instead of turning it black.
                px = min(px, _OutlineMaxPx * _ScreenParams.y / 1080.0) * saturate(px * 1.7 - 0.25);
                px *= lerp(1.16, 0.74, saturate(UnityObjectToWorldNormal(v.normal).y * 0.5 + 0.5));
                if (_PortraitRight.w > 0)
                {
                    if (o.uv.x > .5 && o.uv.x < .572 && o.uv.y < .144) px *= .85;
                    else if (abs(v.texcoord1.y) < 5) px *= lerp(.75,1.,smoothstep(-.8,-.4,v.texcoord1.y));
                }
                pos.xy += side * px * 2.0 / _ScreenParams.xy * pos.w;
                o.pos = pos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // No ink inside the mouth.
                clip(0.02 - i.inside);
                float3 albedo = tex2Dlod(_MainTex, float4(i.uv, 0, 3)).rgb;
                float3 tone = lerp(_OutlineColor.rgb, albedo * albedo * 0.34, 0.55) * ZxAmbient();
                return fixed4(ZxApplyAtmosphere(tone, i.world), 1);
            }
            ENDCG
        }

        CGPROGRAM
        #pragma surface Surf Person fullforwardshadows noambient nofog nometa finalcolor:Final
        #pragma target 3.0
        #include "Atmosphere.cginc"

        sampler2D _MainTex;
        fixed4 _Dye, _Lid, _ShadowTint;
        half _BandSoftness, _BandOffset, _RimStrength, _Blink, _Painted;
        float4 _EyeL, _EyeR, _Iris, _Lash, _Look, _Lids, _Mouth, _Shape, _Shape2, _Ball;
        float4 _PortraitRight, _PortraitUp, _PortraitCenter;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_MainTex;
            float2 uv3_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        // One eye: white, iris that turns, pupil, light, both lids and the lashes that travel with the upper one.
        float3 EyeInk (float3 skin, float2 p, float2 grain, out float open)
        {
            bool right = p.x > (_EyeL.x + _EyeR.x) * 0.5;
            float4 eye = right ? _EyeR : _EyeL;
            float2 look = right ? _Look.zw : _Look.xy;
            float2 d = p - eye.xy;
            float t = d.x / eye.z * (right ? -1.0 : 1.0), y = d.y / eye.w;
            // At rest (0.05) the eye is the painted one, lashes and all: the lid that moves only shows once it moves.
            // Below zero it opens wider than at rest. A frown lowers the inner half of the lids, grief the outer one.
            float asked = right ? _Lids.y : _Lids.x, upper = saturate((asked - 0.05) / 0.95), raise = saturate(-asked), lower = right ? _Lids.w : _Lids.z, wing = _Shape2.z;
            float gape = (1.0 - upper) * (1.0 - lower) * (0.98 + _Shape.w) + raise, moves = max(upper, raise);
            // Laughter shuts the eye from below, all the way: a slit left open would glitter white and iris under the lashes.
            float shut = smoothstep(0.80, 0.92, lower);
            lower = lerp(lower, 1.0, shut);
            upper = saturate(upper + _Shape2.w * clamp(t, -1.0, 1.0) * 2.0 * upper * (1.0 - upper));
            float aa = max(grain.y / eye.w, 0.02), side = max(grain.x / eye.z, 0.02);
            // Everybody's eyes have their own cut: round or almond, level or tilted, the arch in the middle or outwards.
            float over = t + _Shape2.x * (1.0 - t * t), under = t - _Shape2.x * (1.0 - t * t);
            float top = 0.98 * pow(saturate(1.0 - over * over), _Shape.y) - _Shape.x * t, rest = -_Shape.w * pow(saturate(1.0 - under * under), _Shape.z) - _Shape.x * t;
            // Narrow the tear duct without changing the outer lash or the blink travel.
            float duct = _PortraitRight.w * .39 * smoothstep(.58,1.,t);
            top = lerp(top, -_Shape.x*t, duct);
            rest = lerp(rest, -_Shape.x*t, duct);
            float belly = pow(saturate(1.0 - t * t), 0.6), low = lerp(rest, top, lower) - raise * 0.14 * belly, edge = lerp(top, low, upper) + raise * 0.42 * belly;
            // Past the outer corner the lashes run on and turn up.
            edge += saturate(-t - 0.9) * 0.55 * step(0.001, wing);
            float within = smoothstep(1.0 + side, 1.0 - side, abs(t));

            // Lids are skin; the painted lashes above give way as soon as the real ones leave them.
            float thick = _Lash.x * lerp(0.55, 1.0, smoothstep(0.7, -0.6, t)) * smoothstep(-1.08 - wing, -0.86 - wing * 0.3, t);
            // A little wider than the eye and fading out, or the painted rim would frame the closed lid.
            float past = wing * smoothstep(0.0, -0.9, t), lid = smoothstep(1.20 + past + side, 1.02 + past * 0.8, abs(t)) * smoothstep(rest - 0.55 - aa, rest - 0.10, y) * smoothstep(top + thick + 0.42 + (raise + past) * 0.45 + aa, top + thick + 0.12 + (raise + past) * 0.45, y);
            lid *= y > edge ? saturate(moves * 25.0) : y < low ? saturate(lower * 8.0) : abs(t) < 1.0 ? 1.0 : saturate(max(moves, lower) * 8.0);
            float3 cover = _Lid.rgb * (1.0 - 0.16 * smoothstep(0.55, 0.0, y - edge) * step(edge, y));
            // Eye shadow goes down with the lid: darkest along the lashes, as over the open eye.
            cover *= lerp(1.0, lerp(float3(0.42, 0.38, 0.40), float3(0.80, 0.74, 0.74), smoothstep(0.0, 1.5, y - edge)), _Lash.y);
            // The lower one is cheek, lighter than the lid.
            cover = y < low ? _Lid.rgb * float3(1.02, 1.07, 1.08) : cover;
            float3 c = lerp(skin, cover, lid);

            open = within * smoothstep(-aa, aa, edge - y) * smoothstep(-aa, aa, y - low) * smoothstep(0.02, lerp(0.30, 0.10, smoothstep(0.15, 0.45, gape)), edge - low);
            float3 ball = _Ball.rgb * (1.0 - float3(0.30, 0.27, 0.20) * smoothstep(0.62, -0.05, edge - y)) * (1.0 - 0.08 * abs(t));
            float2 i = float2(d.x - look.x, d.y - 0.02 * eye.w - look.y) / _Iris.a;
            float r = length(i), soft = max(grain.y / _Iris.a, 0.05);
            float disc = smoothstep(1.0 + soft * 0.5, 0.94 - soft * 0.5, r);
            // Dark above and at the rim, lit from below: a deep eye that reads from afar.
            float3 iris = _Iris.rgb * lerp(0.60, 1.47, smoothstep(0.55, -0.75, i.y)) * (1.0 - 0.72 * smoothstep(0.76, 0.95, r));
            iris *= 1.0 + 0.10 * sin(atan2(i.y, i.x) * 22.0) * smoothstep(0.35, 0.6, r) * saturate(1.0 - soft * 6.0);
            iris += _Iris.rgb * 0.55 * smoothstep(0.52, 0.0, length(float2(i.x * 0.9, i.y + 0.52)));
            if (_PortraitRight.w > 0)
            {
                float fire = smoothstep(.30, .78, -i.y);
                float3 amber = lerp(float3(.255,.106,.047), _Iris.rgb, smoothstep(.22,-.38,i.y));
                amber = lerp(amber, float3(1.,.725,.265), fire);
                amber *= 1. + .105*cos(atan2(i.y,i.x)*27.)*smoothstep(.38,.65,r)*saturate(1.-soft*5.);
                iris = lerp(amber, float3(.18,.083,.046),smoothstep(.76-soft*.2,.958,r));
                iris *= lerp(.72,1.,smoothstep(.0,.55,edge-y));
            }
            // From across the camp an eye is a few points of colour: a light iris would melt into the white, so it goes darker.
            float afar = smoothstep(0.10, 0.34, grain.y / _Iris.a);
            iris *= lerp(1.0, 0.50, afar);
            ball = lerp(ball * (1.0 - 0.14 * afar), iris, disc);
            ball = lerp(ball, float3(0.035, 0.02, 0.025), smoothstep(0.37 + soft, 0.37 - soft, length(i * float2(1.10, 0.94))));
            ball *= 1.0 - 0.22 * smoothstep(0.55, -0.05, edge - y) * disc;
            ball *= 1. - _PortraitRight.w * .27 * smoothstep(.89,.16,edge-y);
            // The lights stay with the lamp while the eye turns.
            float2 h = i + look / _Iris.a * 0.45;
            // Through a slit there is no lamp to be seen, only half of it: worse than none.
            float lamp = smoothstep(0.45, 0.95, gape) * _Ball.a;
            float gleam = lerp(.255,.16,_PortraitRight.w);
            ball = lerp(ball, float3(1.,1.,1.-.075*_PortraitRight.w), lamp * smoothstep(gleam + soft, gleam - soft, length((h - float2(-0.34, 0.40-.05*_PortraitRight.w)) * float2(1.0, 0.85))));
            ball = lerp(ball, 1.0, lamp * 0.75 * smoothstep(0.10 + soft, 0.10 - soft, length(h - float2(0.36, -0.44))));
            // The painted eye of the sculpture stays; the lids come down over it.
            c = lerp(c, lerp(ball, skin, _Painted), open);

            float lash = smoothstep(thick * 0.5 + aa, thick * 0.5 - aa, abs(y - edge - thick * 0.5)) * smoothstep(1.05, 0.92, t) * smoothstep(-1.06 - wing, -0.98 - wing * 0.55, t);
            c = lerp(c, float3(0.085, 0.05, 0.045), 0.92 * lash * saturate(max(moves, shut) * 25.0));
            c *= 1.0 - 0.38 * _Shape2.y * smoothstep(0.13, 0.02, abs(y - low + 0.03)) * smoothstep(1.02, 0.8, abs(t)) * saturate(max(lower, raise) * 8.0);
            return c;
        }

        // Teeth under the upper lip, the tongue over the lower one, dark in between; closed, it is the line of the lips.
        float3 MouthInk (float x, float depth)
        {
            float across = (x - _Mouth.x) / _Mouth.y, height = _Mouth.z * pow(saturate(1.0 - across * across), 1.1);
            float3 c = lerp(float3(0.34, 0.10, 0.09), float3(0.21, 0.055, 0.06), smoothstep(0.5, 0.15, abs(depth - 0.5)));
            // Lips drawn round hide the teeth: they go up behind the lip and into its shade. Faded into the dark instead, they were a grey plate.
            float drawn = smoothstep(0.25, 0.60, _Mouth.w);
            // The same share of the opening from corner to corner: their edge is an arc like the lip's. Of one length all along, they hung lower at the sides, like fangs.
            float tooth = min(0.60, 0.068 / max(_Mouth.z, 0.001)) * (1.0 - 1.15 * drawn);
            float teeth = smoothstep(0.012, 0.028, height) * smoothstep(tooth + 0.05, tooth - 0.05, depth);
            teeth *= 1.0 - smoothstep(_Lash.w + 0.02, _Lash.w - 0.02, abs(across - _Lash.z)) * step(0.001, _Lash.w);
            // In a mouth wide open the corners go dark, or the last teeth would look like fangs.
            teeth *= 1.0 - smoothstep(0.50, 0.74, abs(across)) * smoothstep(0.13, 0.20, _Mouth.z);
            teeth *= smoothstep(0.0, 0.12, tooth);
            c = lerp(c, float3(0.97, 0.90, 0.80) * (1.0 - 0.45 * across * across) * lerp(float3(1, 1, 1), float3(0.66, 0.50, 0.44), drawn), teeth);
            float tongue = smoothstep(0.035, 0.075, height) * smoothstep(0.58, 0.72, depth + 0.10 * (1.0 - 4.0 * across * across));
            return lerp(c, float3(0.68, 0.29, 0.28), tongue);
        }

        void Surf (Input IN, inout SurfaceOutput o)
        {
            float4 paint = tex2D(_MainTex, IN.uv_MainTex);
            float3 albedo = paint.rgb;
            // Only the teal cloth has more green and blue than red.
            float luma = dot(albedo, float3(0.30, 0.59, 0.11));
            float teal = smoothstep(0.035, 0.10, min(albedo.g, albedo.b) - albedo.r) * _Dye.a;
            albedo = lerp(albedo, _Dye.rgb * saturate(luma * 2.9), teal);
            // From far away the open eye is one texture and the closed one another, so nothing has to move.
            float2 place = IN.uv2_MainTex, grain = fwidth(place);
            float near = step(abs(place.y), 5.0);
            float lid = saturate((1.0 - paint.a) * 2.0) * _Blink * (1.0 - near), lash = saturate((0.5 - paint.a) * 2.0) * _Blink * (1.0 - near);
            albedo = lerp(albedo, _Lid.rgb, lid);
            albedo = lerp(albedo, float3(0.10, 0.055, 0.05), lash);
            float eye = 0.0, inside = 0.0;
            float brim = max(fwidth(IN.uv3_MainTex.x), 0.02);
            if (_PortraitRight.w > 0)
            {
                // The beard catches some sky even under the jaw. Follow the head, including
                // the sideburns outside the face chart, and fade out before reaching the collar.
                float3 localHead = IN.worldPos - _PortraitCenter.xyz;
                float height = dot(localHead,_PortraitUp.xyz) + .12;
                float headMask = smoothstep(.22,.17,length(localHead));
                float beard = smoothstep(-.055,-.008,height)*smoothstep(.128,.078,height)
                              *smoothstep(.315,.165,albedo.r)*smoothstep(.0,.028,albedo.r-albedo.b);
                albedo += headMask * beard * float3(.062,.062,.061);
                float skinMask = smoothstep(.27,.5,albedo.r)*smoothstep(.13,.25,albedo.r-albedo.b);
                albedo *= 1. + headMask*skinMask*float3(.043,-.012,.082)*smoothstep(-.04,.07,height);
            }
            if (_PortraitRight.w > 0 && near > .5)
            {
                // Signed distances in the same face coordinates as the lids. Feather the nose
                // shadow toward the cheek opposite the key light as the head turns.
                float3 keyDir = normalize(UnityWorldSpaceLightDir(IN.worldPos));
                float side = dot(_PortraitRight.xyz, keyDir);
                float2 p = place * 100.;
                float cheek = abs(p.x) - (59. - 15.*smoothstep(8.,53.,-p.y));
                float nose = abs(p.x - 8.*side) - (5.+6.*smoothstep(0.,39.,-p.y));
                float turn = smoothstep(-.16,.28,(2.*smoothstep(-3.,3.,p.x)-1.)*side);
                float shadow = smoothstep(-3.,4.,cheek)*(.22+.78*turn);
                shadow += .56*(1.-smoothstep(-1.,3.,nose))*smoothstep(6.,-6.,p.y)*smoothstep(-49.,-39.,p.y)*abs(side)*turn;
                albedo *= lerp(1.,float3(.80,.68,.62),saturate(shadow)*smoothstep(62.,48.,abs(p.x)));
            }
            if (_PortraitRight.w > 0 && IN.uv_MainTex.x > .5 && IN.uv_MainTex.x < .572 && IN.uv_MainTex.y < .144)
            {
                // Curl ramp runs from the underside to the crest. The highlight follows it.
                // The 270 px palette is packed into 56 px with padded borders by cabelo_calmo.
                float2 uv = ((IN.uv_MainTex - float2(.5,0))*float2(4096.,2048.) - 119.)/56.;
                float3 view = normalize(UnityWorldSpaceViewDir(IN.worldPos));
                float3 keyDir = normalize(UnityWorldSpaceLightDir(IN.worldPos));
                float3 halfWay = normalize(view + keyDir + 1.e-5);
                float band = dot(normalize(IN.worldNormal), halfWay) + .24*uv.x;
                albedo *= float3(.93,1.04,1.18);
                float crest = smoothstep(.55,.91,uv.x)*smoothstep(.36,.60,uv.y);
                float shine = smoothstep(.73,1.15,band)*smoothstep(.60,.73,uv.y + .12*uv.x);
                albedo += float3(.074,.046,.030)*shine*crest;
                float rim = smoothstep(.32,.04,dot(view,normalize(IN.worldNormal)));
                albedo += float3(.22,.137,.066)*rim*saturate(dot(keyDir,IN.worldNormal)) * _ZxSunDir.w;
            }
            UNITY_BRANCH
            if (near > 0.5)
            {
                if (abs(place.y - _EyeL.y) < _EyeL.w * 2.2) albedo = EyeInk(albedo, place, grain, eye);
                inside = smoothstep(0.5 - brim, 0.5 + brim, IN.uv3_MainTex.x);
                albedo = lerp(albedo, MouthInk(place.x, IN.uv3_MainTex.y), inside);
            }
            ZxEnter(IN.worldPos);
            albedo *= lerp(1.0, 0.74, _ZxWetness * (1.0 - zxRoom) * (0.4 + 0.6 * saturate(IN.worldNormal.y)));
            // Warm, reddish paint: skin, which lets some light through where the shade begins.
            // Cream cotton is warm too, but far lighter than any skin: it has to be much redder to count, or a white shirt
            // is skin in one block of the texture and cloth in the next, and its shade comes out in little squares.
            float pale = smoothstep(0.74, 0.86, albedo.g);
            o.Specular = smoothstep(0.08 + 0.12 * pale, 0.20 + 0.10 * pale, albedo.r - albedo.b)
                * smoothstep(0.02 + 0.05 * pale, 0.10 + 0.05 * pale, albedo.r - albedo.g);
            // The eyeball sits in the face and takes the light of the face; its mark is an alpha below a half.
            // So do the teeth, wet like it: in the violet shade of cloth, or turned down as the lips part, they would be a grey plate.
            o.Specular = lerp(o.Specular, 1.0, max(eye, inside));
            o.Albedo = albedo;
            o.Gloss = ZxCloudShadow(IN.worldPos);
            // The face proper: shadows from hat and hair fall on it even more lightly. The skin around it (8 to 50, by the
            // distance) takes to that little by little, or the edge of the face would show as a line on the forehead.
            o.Alpha = near > 0.5 ? 0.5 - 0.4 * max(eye, 0.8 * inside) : lerp(0.5, 1.0, saturate((abs(place.y) - 10.0) / 34.0));
        }

        void Final (Input IN, SurfaceOutput o, inout fixed4 color)
        {
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1.0 - ZxFogAmount(IN.worldPos);
        #else
            color.rgb = ZxApplyAtmosphere(color.rgb, IN.worldPos);
        #endif
        }

        half4 LightingPerson (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            // Faces and hands turn into the shade slowly and warmly: a hard line across a cheek reads as a stain.
            half skin = s.Specular;
            // Cloth turns into the shade before the sun only grazes it: there its own shadow comes in blocks and spots.
            half soft = _BandSoftness + 0.11 * skin, middle = _BandOffset + lerp(0.22, 0.02, skin);
            half band = smoothstep(middle - soft, middle + soft, ndl);
            if (_PortraitRight.w > 0)
                band = lerp(band, .48*smoothstep(-.36,-.12,ndl)+.52*smoothstep(.12,.37,ndl), .68*(1.-smoothstep(.50,.83,s.Alpha)));
        #ifdef UNITY_PASS_FORWARDADD
            // A lantern close by warms a face; it does not wash out the eyes nor cut the cheek in two.
            // Red cloth and red hair are warm paint too, but only skin keeps some blue in it; the eye goes with the face.
            // The darker the skin, the less blue: with one limit for all, a dark neck would be skin in spots and glow like rust.
            half blueish = lerp(0.23, 0.32, smoothstep(0.34, 0.56, s.Albedo.r));
            half flesh = skin * max(smoothstep(blueish, blueish + 0.07, s.Albedo.b / max(s.Albedo.r, 0.02)), saturate((0.5 - s.Alpha) * 2.5));
            half near = max(_LightColor0.r, max(_LightColor0.g, _LightColor0.b)) * atten;
            half3 lamp = lerp(_LightColor0.rgb, dot(_LightColor0.rgb, half3(0.34, 0.50, 0.16)), 0.30 * flesh) * lerp(1.0, 0.92 / (1.0 + 0.70 * near), flesh);
            band = lerp(band, smoothstep(-0.45, 0.95, ndl), flesh);
            return half4(s.Albedo * lamp * band * atten, 1);
        #else
            // What a hat, a lock of hair or the chin casts on skin is a veil, not a cut-out.
            half cast = lerp(smoothstep(0.25, 0.75, atten), lerp(0.72, 0.50, saturate(s.Alpha * 2.0 - 1.0)) + lerp(0.28, 0.50, saturate(s.Alpha * 2.0 - 1.0)) * smoothstep(0.08, 0.92, atten), skin * 0.9);
            half lit = band * cast * s.Gloss;
            // Under a brow the white of an eye is in the shade before the cheek is, and by night it does not glow.
            half eye = saturate((0.5 - s.Alpha) * 2.5), dim = 1.0 - eye * (0.16 * (1.0 - lit) + 0.05);
            // An eye is wet and round and gathers light from everywhere: in the shade its colour stays the same, and both are alike.
            lit = lerp(lit, 0.45 + 0.55 * lit, eye);
            s.Albedo *= dim;
            half night = (1.0 - _ZxSunDir.w) * _ZxKeyLight.w;
            // By night the blue of the sky would turn brown skin into grey clay: it takes the light of the hour, but keeps its own warmth.
            half3 around = ZxAmbientFor(s.Normal);
            around = lerp(around, dot(around, half3(0.30, 0.59, 0.11)) * half3(1.30, 1.02, 0.84), 0.75 * night * skin);
            half3 shade = s.Albedo * lerp(_ShadowTint.rgb, half3(0.84, 0.68, 0.68), skin * 0.75) * around;
            // Blue cloth under a low orange sun stays blue: multiplied as it is, it would turn into a grey-green patch beside its own shade.
            half blue = saturate((s.Albedo.b - s.Albedo.r) * 2.5) * 0.62;
            half3 key = lerp(_LightColor0.rgb, dot(_LightColor0.rgb, half3(0.30, 0.59, 0.11)), blue);
            half3 sun = s.Albedo * key * (0.90 + 0.13 * saturate(ndl));
            half3 c = lerp(shade, sun, lit);
            half seam = (1.0 - smoothstep(0.0, 0.18, abs(ndl - _BandOffset))) * cast * s.Gloss;
            c += s.Albedo * _LightColor0.rgb * half3(0.13, 0.030, 0.0) * seam * s.Specular;
            half facing = saturate(dot(normalize(viewDir), s.Normal));
            half rim = smoothstep(0.66, 0.84, 1.0 - facing);
            c += lerp(_ZxSkyHorizon.rgb * ZxAmbient(), _LightColor0.rgb, lit) * rim * _RimStrength * (0.30 + 0.55 * lit) * (0.35 + s.Albedo);
            half upper = smoothstep(-0.38, 0.56, s.Normal.y);
            half3 sky = lerp(_ZxSunColor.rgb, _ZxSkyHorizon.rgb, 0.37);
            sky = lerp(sky, dot(sky, half3(0.30, 0.59, 0.11)) * half3(1.75, 1.32, 1.02), 0.85 * skin);
            c += night * sky * ((0.085 + upper * 0.11) * (1.0 + 0.45 * skin) * s.Albedo + _RimStrength * smoothstep(0.50, 0.92, 1.0 - facing) * (0.12 + 0.45 * upper));
            return half4(c, 1);
        #endif
        }
        ENDCG

        Pass
        {
            Name "SHADOWCASTER"
            Tags { "LightMode"="ShadowCaster" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert (appdata_base v)
            {
                v2f o;
                // Seen from the light a body is one centimetre slimmer, or a white shirt casts a mottled shadow on itself where
                // the sun only grazes it. Only then: the depth of the picture itself (no bias) has to be exact.
                if (unity_LightShadowBias.z != 0.0) v.vertex.xyz -= v.normal * 0.012;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    Fallback "Diffuse"
}
