// URP WebGL-friendly port of Ultimate 10+ Shaders/Blur.
// Requires URP Opaque Texture enabled.
Shader "Ultimate 10+ Shaders/Blur"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _BlurAmount ("Blur Amount", Range(0, 0.02)) = 0.004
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
            Name "ScreenBlur"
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
                float _BlurAmount;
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

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.screenPosition.xy / input.screenPosition.w;
                float2 stepUv = float2(_BlurAmount, _BlurAmount);

                half3 color = 0;
                color += SampleSceneColor(uv).rgb * 0.20h;
                color += SampleSceneColor(uv + float2( stepUv.x,  0)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2(-stepUv.x,  0)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2(0,  stepUv.y)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2(0, -stepUv.y)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2( stepUv.x,  stepUv.y)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2(-stepUv.x,  stepUv.y)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2( stepUv.x, -stepUv.y)).rgb * 0.10h;
                color += SampleSceneColor(uv + float2(-stepUv.x, -stepUv.y)).rgb * 0.10h;

                return half4(color * _Color.rgb, _Color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
