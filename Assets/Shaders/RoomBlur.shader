// Blurs the room camera's picture for the glass (2026-12-06). One Kawase
// pass: four bilinear taps on the corners of a square, which together read
// sixteen pixels. Run a few times with a growing offset it looks like a big
// soft blur for very little GPU time; run with offset 0 it halves a picture.
// RoomBlur.Run drives it with Graphics.Blit.
Shader "Hidden/PianoGlass/RoomBlur"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Offset ("Offset (pixels)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Kawase"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Offset;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 o = _MainTex_TexelSize.xy * (_Offset + 0.5);
                half4 c = tex2D(_MainTex, i.uv + float2( o.x,  o.y))
                        + tex2D(_MainTex, i.uv + float2(-o.x,  o.y))
                        + tex2D(_MainTex, i.uv + float2( o.x, -o.y))
                        + tex2D(_MainTex, i.uv + float2(-o.x, -o.y));
                return c * 0.25;
            }
            ENDHLSL
        }
    }
}
