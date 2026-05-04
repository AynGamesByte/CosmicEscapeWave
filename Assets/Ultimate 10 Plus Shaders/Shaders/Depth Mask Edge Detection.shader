// URP WebGL-friendly port of Ultimate 10+ Shaders/Depth Mask Edge Detection.
// Requires URP Depth Texture enabled.
Shader "Ultimate 10+ Shaders/Depth Mask Edge Detection"
{
    Properties
    {
        _Color ("Edge Color", Color) = (1, 1, 1, 1)
        _SampleDistance ("Sample Distance", Range(0.0001, 0.02)) = 0.002
        _EdgeStrength ("Edge Strength", Range(1, 150)) = 45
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
            Name "DepthEdges"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _SampleDistance;
                float _EdgeStrength;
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

            float LinearDepthAt(float2 uv)
            {
                return Linear01Depth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.screenPosition.xy / input.screenPosition.w;
                float2 offset = float2(_SampleDistance, _SampleDistance);

                float leftDepth = LinearDepthAt(uv + float2(-offset.x, 0));
                float rightDepth = LinearDepthAt(uv + float2(offset.x, 0));
                float downDepth = LinearDepthAt(uv + float2(0, -offset.y));
                float upDepth = LinearDepthAt(uv + float2(0, offset.y));

                half edge = saturate((abs(leftDepth - rightDepth) + abs(downDepth - upDepth)) * _EdgeStrength);
                return half4(_Color.rgb * edge, _Color.a * edge);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
