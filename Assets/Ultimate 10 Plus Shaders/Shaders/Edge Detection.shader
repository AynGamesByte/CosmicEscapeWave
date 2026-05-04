// URP WebGL-friendly port of Ultimate 10+ Shaders/Edge Detection.
// Requires URP Opaque Texture enabled.
Shader "Ultimate 10+ Shaders/Edge Detection"
{
    Properties
    {
        _Color ("Edge Color", Color) = (1, 1, 1, 1)
        _SampleDistance ("Sample Distance", Range(0.0001, 0.02)) = 0.002
        _EdgeStrength ("Edge Strength", Range(0.5, 20)) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ScreenEdges"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _SampleDistance;
                half _EdgeStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float4 screenPosition : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPosition = ComputeScreenPos(output.positionHCS);
                return output;
            }

            half Luminance(half3 color)
            {
                return dot(color, half3(0.2126h, 0.7152h, 0.0722h));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.screenPosition.xy / input.screenPosition.w;
                float2 offset = float2(_SampleDistance, _SampleDistance);

                half leftLum = Luminance(SampleSceneColor(uv + float2(-offset.x, 0)));
                half rightLum = Luminance(SampleSceneColor(uv + float2(offset.x, 0)));
                half downLum = Luminance(SampleSceneColor(uv + float2(0, -offset.y)));
                half upLum = Luminance(SampleSceneColor(uv + float2(0, offset.y)));

                half edge = saturate((abs(leftLum - rightLum) + abs(downLum - upLum)) * _EdgeStrength);
                return half4(_Color.rgb * edge, _Color.a * edge);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
