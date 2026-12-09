// Liquid Glass v2: the one material every menu, row and pill is drawn on.
//
// Reference: Ryan's images of 2026-11-03 -- Apple's WWDC25 glass (thick lens
// edge, bright rims both sides, rainbow fringe), iOS 26 grouped settings
// (nested frosted rows), ElementsKit's card (bright hairline border).
//
// The Quest 2 cannot do the one thing those images rely on most: blurring
// and bending what is behind. Passthrough is composited by the system under
// the app and cannot be read. So the glass is made of everything else, all
// arithmetic, no textures:
//
//   body      frosted tint, lighter towards the top
//   bevel     a thick-glass edge: a lens profile from the SDF, lit from
//             _LightDir, with a fainter inner reflection on the far side
//   hairline  a crisp bright line just inside the edge
//   sheen     a soft diagonal highlight, plus Fresnel at grazing angles;
//             both slide with the view direction, so the glass reads as a
//             physical object when the head moves
//   chroma    a faint rainbow fringe along the bottom edge
//   snap glow a soft light along the edges a held panel snapped straight
//             (_EdgeGlow: left, right, bottom, top), set by SnapGuide
//
// v3 (2026-12-02, the visual overhaul): Ryan's favourite reference is
// Apple's Liquid Glass "9:41" -- a clear body, a bright rim along every
// edge, light catching the curves. Added, each off at 0 so v2 tokens still
// draw v2 glass:
//
//   milk      the thick edge is milkier than the clear middle: light goes
//             through more glass there (_EdgeMilk)
//   rim light the hairline brightens all the way round, most where it
//             faces the light (_RimLight)
//   glint     a sharp highlight where the curved edge faces the light,
//             strongest at the corners (_Glint, _GlintPower)
//   inner     a thin dark line just inside the rim, away from the light:
//             the refraction band that makes glass look thick (_InnerShadow)
//   shadow    a soft shadow outside the shape, a little below it, that
//             lifts the panel off a bright wall (_ShadowStrength, _ShadowSize,
//             _ShadowOffset). The quad grows by _ShadowSize to hold it.
//
// v4 (2026-12-06): the room camera. Ryan agreed the study may use the
// Quest 3 room camera, so the glass can finally do what 9:41 does: show the
// room behind it blurred and bent. RoomGlass.hlsl finds the room behind each
// pixel; each part below is off at 0, and nothing changes while _RoomOn is 0:
//
//   room      how much of the blurred room replaces the passthrough (_Room)
//   lift      a milky white lift over that room, 9:41's 12-20% (_Lift)
//   bend      near the edge the room is taken from further in, so the rim
//             magnifies like a lens (_Refract, metres at the room)
//   rim floor how bright the rim is on edges facing away from the light,
//             and how much the edge facing down catches (_RimFloor, _RimBack):
//             9:41 is lit from above, 91% on top, 65% below, 35% on the sides
//   rim tint  the rim takes some of the room's colour (_RimTint)
//
// Output is PREMULTIPLIED (Blend One OneMinusSrcAlpha): the Quest
// compositor shows   rgb + passthrough * (1 - alpha).   The body darkens the
// room by its alpha; highlights are added on top as light, the way a
// reflection on real glass brightens what is behind it. (v1 blended alpha
// with SrcAlpha too, so a 0.62 body wrote 0.38 alpha and the room showed
// through far more than intended.)
//
// uv0 is the fragment's position from the shape's centre in metres;
// _HalfSize and _Radius describe the rounded rectangle (a pill when the
// radius is half the height). Set per surface by GlassPanel through a
// MaterialPropertyBlock, from GlassTokens.
Shader "PianoGlass/LiquidGlass"
{
    Properties
    {
        _Tint ("Tint (alpha = coverage)", Color) = (0.10, 0.12, 0.15, 0.56)
        _TopGlow ("Top glow", Float) = 0.07
        _BevelWidth ("Bevel width (m)", Float) = 0.009
        _BevelLight ("Bevel light", Float) = 1.0
        _BackLight ("Back light", Float) = 0.35
        _LightDir ("Light direction (xy)", Vector) = (-0.41, 0.91, 0, 0)
        _Parallax ("Parallax", Float) = 0.8
        _HairlineColor ("Hairline", Color) = (1, 1, 1, 0.55)
        _HairlineWidth ("Hairline width (m)", Float) = 0.0006
        _SheenStrength ("Sheen", Float) = 0.10
        _FresnelStrength ("Fresnel", Float) = 0.14
        _ChromaStrength ("Chroma fringe", Float) = 0.35
        _HalfSize ("Half size (m)", Vector) = (0.3, 0.3, 0, 0)
        _Radius ("Corner radius (m)", Float) = 0.028
        _Fade ("Fade", Float) = 1.0
        _EdgeGlow ("Snap glow (left, right, bottom, top)", Vector) = (0, 0, 0, 0)
        _EdgeMilk ("Edge milk", Float) = 0
        _RimLight ("Rim light", Float) = 0
        _Glint ("Glint", Float) = 0
        _GlintPower ("Glint sharpness", Float) = 6
        _InnerShadow ("Inner shadow", Float) = 0
        _ShadowStrength ("Shadow", Float) = 0
        _ShadowSize ("Shadow size (m)", Float) = 0.012
        _ShadowOffset ("Shadow drop (m)", Float) = 0.004
        _Room ("Room (camera)", Float) = 0
        _Lift ("Milky lift over the room", Float) = 0
        _Refract ("Edge bend (m)", Float) = 0
        _RimFloor ("Rim on unlit edges", Float) = 0.55
        _RimBack ("Rim on the edge facing down", Float) = 0
        _RimTint ("Rim takes the room colour", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Unlit"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RoomGlass.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _TopGlow;
                float _BevelWidth;
                half _BevelLight;
                half _BackLight;
                float4 _LightDir;
                half _Parallax;
                half4 _HairlineColor;
                float _HairlineWidth;
                half _SheenStrength;
                half _FresnelStrength;
                half _ChromaStrength;
                float4 _HalfSize;
                float _Radius;
                half _Fade;
                half4 _EdgeGlow;
                half _EdgeMilk;
                half _RimLight;
                half _Glint;
                half _GlintPower;
                half _InnerShadow;
                half _ShadowStrength;
                float _ShadowSize;
                float _ShadowOffset;
                half _Room;
                half _Lift;
                float _Refract;
                half _RimFloor;
                half _RimBack;
                half _RimTint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 local      : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local      : TEXCOORD0;
                // xy: view direction in the panel's plane (right, up);
                // z: |N.V|, how face-on the panel is seen.
                float3 view       : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.local = v.local;

                // From the surface towards the eye, in object space. A Canvas
                // reads with +z away from the viewer, so the visible face's
                // normal is -z, and object x/y are the panel's right/up.
                float3 toEye = normalize(TransformWorldToObjectDir(GetWorldSpaceViewDir(positionWS)));
                o.view = float3(toEye.xy, abs(toEye.z));
                return o;
            }

            // Cheap rainbow: three phase-shifted cosines.
            half3 Spectrum(half x)
            {
                return saturate(half3(0.5, 0.5, 0.5) + half3(0.5, 0.5, 0.5) *
                                cos(6.28318 * (x + half3(0.0, 0.33, 0.67))));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 p = i.local;
                float2 halfSize = _HalfSize.xy;
                float2 px = max(fwidth(p), 1e-6);
                float aa = max(px.x, px.y);

                // Rounded-rectangle SDF (< 0 inside) and its outward normal.
                float r = min(_Radius, min(halfSize.x, halfSize.y));
                float2 q = abs(p) - halfSize + r;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
                float2 s = float2(p.x < 0 ? -1.0 : 1.0, p.y < 0 ? -1.0 : 1.0);
                float2 n = (q.x > 0.0 && q.y > 0.0) ? normalize(q) * s
                         : (q.x > q.y ? float2(s.x, 0.0) : float2(0.0, s.y));

                half coverage = saturate(0.5 - d / aa);

                // Soft shadow outside the shape, dropped a little: the same
                // SDF seen from a point _ShadowOffset higher. Premultiplied
                // black, so it only darkens the room. Inside, the body
                // covers it; the two meet in the one-pixel edge.
                half shadow = 0.0;
                if (_ShadowStrength > 0.0)
                {
                    float2 qs = abs(p + float2(0.0, _ShadowOffset)) - halfSize + r;
                    float ds = length(max(qs, 0.0)) + min(max(qs.x, qs.y), 0.0) - r;
                    half fall = saturate(1.0 - ds / max(_ShadowSize, 1e-5));
                    shadow = _ShadowStrength * fall * fall * (1.0 - coverage);
                }
                if (coverage <= 0.0)
                {
                    if (shadow <= 0.002) discard;
                    return half4(0, 0, 0, shadow * _Fade);
                }

                float inward = -d;                                    // metres in from the edge
                half y01 = saturate(p.y / max(halfSize.y, 1e-5) * 0.5 + 0.5);

                // The light slides against the head's movement: parallax.
                float2 light = normalize(_LightDir.xy - i.view.xy * _Parallax);

                // Thick-glass edge: 1 at the rim falling to 0 one bevel in,
                // curved like a lens. Lit where the edge faces the light,
                // with a fainter inner reflection on the opposite side.
                half e = saturate(1.0 - inward / max(_BevelWidth, aa));
                half lens = e * e * e;
                half facing = dot(n, light);
                half bevel = lens * (saturate(facing) + _BackLight * saturate(-facing)) * _BevelLight;

                // Hairline just inside the edge, never thinner than a pixel.
                float hw = max(_HairlineWidth, aa);
                half hair = saturate(inward / aa + 0.5) * saturate((hw - inward) / aa + 0.5);

                // Soft diagonal highlight across the body, sliding with the view.
                float2 diag = normalize(float2(1.0, 0.6));
                float along = dot(p / max(halfSize, 1e-4), diag) - dot(i.view.xy, diag) * _Parallax * 1.5;
                half sheen = exp(-along * along * 6.0) * _SheenStrength * (1.0 - e);
                half fresnel = pow(saturate(1.0 - i.view.z), 3.0) * _FresnelStrength;

                // Rainbow fringe on the lower lens edge, hue running along x.
                half lower = saturate(-n.y);
                half chroma = lens * lower * lower * _ChromaStrength;
                half3 fringe = Spectrum(p.x / max(halfSize.x, 1e-4) * 0.5 + 0.5) * chroma;

                // Snap glow: a cyan light in the edge on the sides that snapped,
                // about three bevels wide, brightest in the hairline. Round 9
                // (2026-11-21): a pale 14 mm band was "barely visible" over
                // passthrough, so it is wider, stronger, coloured, and dims the
                // room behind it a little so it stands out.
                // Corners take a share of both sides they join.
                half4 sides = half4(saturate(-n.x), saturate(n.x), saturate(-n.y), saturate(n.y));
                half glowAmount = dot(_EdgeGlow, sides);
                half band = saturate(1.0 - inward / max(_BevelWidth * 3.0, aa));
                half glow = glowAmount * (band * band * 1.1 + hair * 1.5);
                // v3 -- thick glass. Milk: the edge band is cloudier than
                // the clear middle (e*e: wider and softer than the lens).
                half milk = e * e * _EdgeMilk;
                // Glint: a sharp highlight on the curve facing the light; at
                // a corner the normal turns through the light, so it peaks
                // there. A weaker one on the far side, as the back of a lens.
                half glint = lens * (pow(saturate(facing), _GlintPower)
                                     + _BackLight * 0.6 * pow(saturate(-facing), _GlintPower)) * _Glint;
                // Rim light: the hairline all the way round, brighter facing the light.
                half rim = hair * _RimLight * (_RimFloor + (1.0 - _RimFloor)
                           * saturate(saturate(facing) + _RimBack * saturate(-facing)));
                // Inner shadow: a thin dark line one rim-width inside, on the
                // side away from the light (darkens the room: alpha only).
                float innerBand = (inward - hw * 3.0) / max(_BevelWidth * 0.22, aa);
                half inner = exp(-innerBand * innerBand) * (0.35 + 0.65 * saturate(-facing)) * _InnerShadow;

                // Body: premultiplied tint, lighter towards the top.
                half a = _Tint.a;
                half3 body = (_Tint.rgb + _TopGlow * y01) * a + half3(0.86, 0.89, 0.93) * milk;
                half alpha = saturate(a + hair * _HairlineColor.a * 0.5 + bevel * 0.25 + glow * 0.45
                                      + milk * 0.45 + inner + rim * 0.4 + glint * 0.2);

                // v4 -- the room behind, blurred, bent at the edge, with a
                // milky lift. k is how much of it is used here: none without
                // the camera, or at the edge of the camera's picture.
                half3 rimColour = half3(1, 1, 1);
                if (_Room > 0.0 && _RoomOn > 0.0)
                {
                    float3 rightWS = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                    float3 upWS = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                    float3 bend = -(rightWS * n.x + upWS * n.y) * (lens * _Refract);
                    float roomFade;
                    float2 roomUv = RoomUV(i.positionWS, bend, roomFade);
                    half k = (half)roomFade * _Room;
                    half3 room = (half3)RoomColour(roomUv);
                    // Over the real room the edge needs far less glow and milk
                    // than over plain passthrough (9:41's ramp is only ~0.05
                    // in linear light), so one set of tokens serves both.
                    bevel *= 1.0 - 0.78 * k;
                    half3 camBody = room * (1.0 - _Lift) + half3(0.92, 0.94, 0.97) * (_Lift + _TopGlow * y01 * 0.5)
                                  + half3(0.86, 0.89, 0.93) * milk * 0.3;
                    camBody *= 1.0 - saturate(inner);
                    body = lerp(body, camBody, k);
                    alpha = lerp(alpha, 1.0, k);
                    rimColour = lerp(rimColour, saturate(room * 1.8 + 0.25), _RimTint * k);
                }

                // Light added on top (premultiplied: brightens what is behind).
                half3 light3 = (bevel + sheen + fresnel + glint + rim) * rimColour
                             + _HairlineColor.rgb * rimColour * (hair * _HairlineColor.a)
                             + fringe
                             + glow * half3(0.45, 0.85, 1.0);

                return half4((body + light3) * coverage, alpha * coverage + shadow) * _Fade;
            }
            ENDHLSL
        }
    }
}
