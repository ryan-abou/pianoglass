// Text shade (2026-12-06, readability idea A): a soft dark patch behind a
// block of text, so the glass around it can stay clear like 9:41. With the
// room camera it is only as dark as the room behind needs: none over a dark
// room, most over a white wall. Without the camera, a fixed strength.
//
// TextShade builds the patches: uv0 is the offset from the patch centre and
// uv1 its half size, both in the panel's units (mm); uv2 is (feather, radius).
// Premultiplied black, so it only darkens what is behind it.
Shader "PianoGlass/GlassScrim"
{
    Properties
    {
        _Shade ("Darkest", Range(0,1)) = 0.50
        _ShadeNoRoom ("Without the room camera", Range(0,1)) = 0.35
        _RoomDark ("Room brightness with no shade", Range(0,1)) = 0.12
        _RoomBright ("Room brightness with full shade", Range(0,1)) = 0.70
        _Fade ("Fade", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-4" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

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
                half _Shade;
                half _ShadeNoRoom;
                half _RoomDark;
                half _RoomBright;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 offset     : TEXCOORD0;
                float2 halfIn     : TEXCOORD1;
                float2 shape      : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 offset     : TEXCOORD0;
                float2 halfSize   : TEXCOORD1;
                float2 shape      : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.offset = v.offset;
                o.halfSize = v.halfIn;
                o.shape = v.shape;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float feather = max(i.shape.x, 1e-3);
                float r = min(i.shape.y, min(i.halfSize.x, i.halfSize.y));
                float2 q = abs(i.offset) - i.halfSize + r;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;   // < 0 inside
                half s = saturate(1.0 - d / feather);
                s = s * s * (3.0 - 2.0 * s);
                if (s <= 0.0) discard;

                half strength = _ShadeNoRoom;
                if (_RoomOn > 0.0)
                {
                    float fade;
                    float2 uv = RoomUV(i.positionWS, float3(0, 0, 0), fade);
                    half luma = (half)RoomLuma(RoomColour(uv));
                    half need = smoothstep(_RoomDark, _RoomBright, luma);
                    strength = lerp(strength, _Shade * need, (half)fade);
                }
                return half4(0, 0, 0, strength * s * _Fade);
            }
            ENDHLSL
        }
    }
}
