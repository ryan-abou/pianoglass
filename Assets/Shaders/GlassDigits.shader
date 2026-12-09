// Glass digits (2026-12-06): big numbers drawn as glass, like Apple's
// "9:41" (Ryan's favourite reference). Built on TextMeshPro's mobile
// distance-field shader: the font atlas stores, for every texel, how far it
// is from the edge of the letter, so the shader can draw what 9:41 has:
//
//   rim    a crisp bright line right at the edge, brightest on edges that
//          face up (9:41: 0.80 in linear light), then down (0.38), sides
//          0.06-0.20. Screen values sit on a curve: 232 of 255 is 0.80.
//   ramp   a soft glow falling inward from the rim: the rounded thick edge
//   body   the blurred room through the digit, bent at the edge, with a
//          milky lift; without the room camera, a soft frosted fill. 9:41's
//          own lift is only 0.015, but a digit on a glass card shows the same
//          room as the card and vanished there, and at 0.10 still read darker
//          than the small white text: the card's digits take 0.55, frosted.
//   shade  a faint soft dark halo outside, so the digit reads on a white wall
//
// Which way an edge faces comes from the slope of the distance field in the
// atlas, where glyphs are stored upright. The text colour tints the light
// (a gold grade stays gold). Output is premultiplied, like the glass.
Shader "PianoGlass/GlassDigits"
{
    Properties
    {
        _FaceColor ("Face Color", Color) = (1,1,1,1)
        _FaceDilate ("Face Dilate", Range(-1,1)) = 0

        _Lift ("Milky lift over the room", Range(0,1)) = 0.55
        _FakeBody ("Body without the room camera", Range(0,1)) = 0.75
        _FakeAlpha ("Body cover without the room camera", Range(0,1)) = 0.70
        _RimLight ("Rim", Range(0,2)) = 0.85
        _RimTexels ("Rim width (atlas texels)", Float) = 0.9
        _RimFloor ("Rim on the sides", Range(0,1)) = 0.15
        _RimBack ("Rim on edges facing down", Range(0,1)) = 0.45
        _RampLight ("Ramp under the rim", Range(0,1)) = 0.12
        _RampTexels ("Ramp width (atlas texels)", Float) = 6.0
        _Refract ("Edge bend (m)", Float) = 0.03
        _Ink ("Dark glass (for a light panel)", Range(0,1)) = 0
        _Shade ("Soft dark halo", Range(0,1)) = 0.35
        _ShadeTexels ("Halo width (atlas texels)", Float) = 6.0

        _WeightNormal ("Weight Normal", float) = 0
        _WeightBold ("Weight Bold", float) = .5
        _ShaderFlags ("Flags", float) = 0
        _ScaleRatioA ("Scale RatioA", float) = 1
        _ScaleRatioB ("Scale RatioB", float) = 1
        _ScaleRatioC ("Scale RatioC", float) = 1
        _MainTex ("Font Atlas", 2D) = "white" {}
        _TextureWidth ("Texture Width", float) = 512
        _TextureHeight ("Texture Height", float) = 512
        _GradientScale ("Gradient Scale", float) = 5
        _ScaleX ("Scale X", float) = 1
        _ScaleY ("Scale Y", float) = 1
        _PerspectiveFilter ("Perspective Correction", Range(0, 1)) = 0.875
        _Sharpness ("Sharpness", Range(-1,1)) = 0
        _VertexOffsetX ("Vertex OffsetX", float) = 0
        _VertexOffsetY ("Vertex OffsetY", float) = 0
        _ClipRect ("Clip Rect", vector) = (-32767, -32767, 32767, 32767)
        _MaskSoftnessX ("Mask SoftnessX", float) = 0
        _MaskSoftnessY ("Mask SoftnessY", float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _CullMode ("Cull Mode", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        ZWrite Off
        Lighting Off
        Fog { Mode Off }
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex VertShader
            #pragma fragment PixShader
            #pragma multi_compile __ UNITY_UI_CLIP_RECT
            #pragma multi_compile __ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "RoomGlass.hlsl"

            sampler2D _MainTex;
            float _FaceDilate, _WeightNormal, _WeightBold, _ScaleRatioA;
            float _TextureWidth, _TextureHeight, _GradientScale, _ScaleX, _ScaleY;
            float _PerspectiveFilter, _Sharpness, _VertexOffsetX, _VertexOffsetY;
            float4 _ClipRect;
            float _MaskSoftnessX, _MaskSoftnessY;
            fixed4 _FaceColor;
            half _Lift, _FakeBody, _FakeAlpha, _RimLight, _RimFloor, _RimBack, _RampLight, _Ink, _Shade;
            float _RimTexels, _RampTexels, _Refract, _ShadeTexels;
            float _UIMaskSoftnessX, _UIMaskSoftnessY;
            float _GlassLight;   // global: 1 while the menus are light glass (dark digits, no halo)
            int _UIVertexColorAlwaysGammaSpace;

            struct vertex_t
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                float4 vertex    : POSITION;
                float3 normal    : NORMAL;
                fixed4 color     : COLOR;
                float4 texcoord0 : TEXCOORD0;
                float2 texcoord1 : TEXCOORD1;
            };

            struct pixel_t
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
                float4 vertex    : SV_POSITION;
                fixed4 faceColor : COLOR;
                float4 texcoord0 : TEXCOORD0;   // atlas uv, mask uv
                half4 param      : TEXCOORD1;   // scale, -, -, bias
                half4 mask       : TEXCOORD2;
                float3 worldPos  : TEXCOORD3;
            };

            pixel_t VertShader(vertex_t input)
            {
                pixel_t output;
                UNITY_INITIALIZE_OUTPUT(pixel_t, output);
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float bold = step(input.texcoord0.w, 0);
                float4 vert = input.vertex;
                vert.x += _VertexOffsetX;
                vert.y += _VertexOffsetY;
                float4 vPosition = UnityObjectToClipPos(vert);

                float2 pixelSize = vPosition.w;
                pixelSize /= float2(_ScaleX, _ScaleY) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float scale = rsqrt(dot(pixelSize, pixelSize));
                scale *= abs(input.texcoord0.w) * _GradientScale * (_Sharpness + 1);
                if (UNITY_MATRIX_P[3][3] == 0)
                    scale = lerp(abs(scale) * (1 - _PerspectiveFilter), scale,
                                 abs(dot(UnityObjectToWorldNormal(input.normal.xyz), normalize(WorldSpaceViewDir(vert)))));

                float weight = lerp(_WeightNormal, _WeightBold, bold) / 4.0;
                weight = (weight + _FaceDilate) * _ScaleRatioA * 0.5;
                float bias = (0.5 - weight) * scale - 0.5;

                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    input.color.rgb = UIGammaToLinear(input.color.rgb);
                output.faceColor = input.color * _FaceColor;   // straight, not premultiplied

                float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
                float2 maskUV = (vert.xy - clampedRect.xy) / (clampedRect.zw - clampedRect.xy);
                output.vertex = vPosition;
                output.texcoord0 = float4(input.texcoord0.x, input.texcoord0.y, maskUV.x, maskUV.y);
                output.param = half4(scale, weight, 0, bias);
                const half2 maskSoftness = half2(max(_UIMaskSoftnessX, _MaskSoftnessX), max(_UIMaskSoftnessY, _MaskSoftnessY));
                output.mask = half4(vert.xy * 2 - clampedRect.xy - clampedRect.zw, 0.25 / (0.25 * maskSoftness + pixelSize.xy));
                output.worldPos = mul(unity_ObjectToWorld, vert).xyz;
                return output;
            }

            fixed4 PixShader(pixel_t input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 uv = input.texcoord0.xy;
                float a = tex2D(_MainTex, uv).a;
                float scale = input.param.x;
                half cover = saturate(a * scale - input.param.w);

                // Texels inside the edge (negative outside). The edge is
                // where TextMeshPro puts it: alpha 0.5 less the weight.
                float edgeA = 0.5 - input.param.y;
                float inT = (a - edgeA) * 2.0 * _GradientScale;
                float pxPerTexel = scale / (2.0 * _GradientScale);

                // Which way the edge faces, from the slope of the field.
                float2 tx = float2(1.0 / _TextureWidth, 1.0 / _TextureHeight);
                float gx = tex2D(_MainTex, uv + float2(tx.x, 0)).a - tex2D(_MainTex, uv - float2(tx.x, 0)).a;
                float gy = tex2D(_MainTex, uv + float2(0, tx.y)).a - tex2D(_MainTex, uv - float2(0, tx.y)).a;
                float2 nOut = -normalize(float2(gx, gy) + float2(1e-6, 1e-6));
                half lit = _RimFloor + (1.0 - _RimFloor) * saturate(saturate(nOut.y) + _RimBack * saturate(-nOut.y));

                // Rim: never thinner than about a pixel, so it doesn't shimmer.
                float rimPx = max(_RimTexels * pxPerTexel, 1.1);
                half rim = cover * saturate(1.0 - (inT * pxPerTexel) / rimPx);
                half ramp = saturate(1.0 - inT / max(_RampTexels, 0.5));
                ramp = cover * ramp * ramp;

                half3 tint = input.faceColor.rgb;
                half3 body = tint * _FakeBody * _FakeAlpha;
                half bodyA = _FakeAlpha;
                if (_RoomOn > 0.0)
                {
                    float3 rightWS = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float3 upWS = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0)));
                    float3 bend = -(rightWS * nOut.x + upWS * nOut.y) * (ramp * _Refract);
                    float fade;
                    float2 roomUv = RoomUV(input.worldPos, bend, fade);
                    half3 room = (half3)RoomColour(roomUv);
                    half3 camBody = room * (1.0 - _Lift) + tint * _Lift;
                    body = lerp(body, camBody, fade);
                    bodyA = lerp(bodyA, 1.0, fade);
                }
                half ink = saturate(_Ink + _GlassLight);
                half shade = _Shade * (1.0 - _GlassLight);
                // Dark ink on light glass: nearly solid, a little of the room
                // left in it, the same darkness with or without the camera.
                body = lerp(body, half3(0.09, 0.10, 0.12) * 0.95 + body * 0.08, ink);
                bodyA = lerp(bodyA, 0.95, ink);

                half3 light3 = tint * lit * (rim * _RimLight + ramp * _RampLight);
                half4 c = half4((body + light3 * (1.0 - ink * 0.6)) * cover,
                                saturate(bodyA + rim * 0.5) * cover);

                // A faint soft halo outside, darkening what is behind.
                half halo = shade * (1.0 - cover) * saturate(1.0 + inT / max(_ShadeTexels, 0.5));
                c.a += halo * halo * (1.0 - c.a);

                #if UNITY_UI_CLIP_RECT
                half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                c *= m.x * m.y;
                #endif

                c *= input.faceColor.a;

                #if UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
