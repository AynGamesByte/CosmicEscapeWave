// URP WebGL-friendly port of Ultimate 10+ Shaders/Ocean.
Shader "Ultimate 10+ Shaders/Ocean"
{
    Properties
    {
        _Color ("Color", Color) = (0.1, 0.45, 0.8, 0.65)
        _Normal1 ("Normal 1", 2D) = "bump" {}
        _NormalStrength1 ("Normal Strength 1", Range(0, 8)) = 1
        _FlowDirection1 ("Flow Direction 1 (XY)", Vector) = (0.05, 0, 0, 0)
        _Normal2 ("Normal 2", 2D) = "bump" {}
        _NormalStrength2 ("Normal Strength 2", Range(0, 8)) = 1
        _FlowDirection2 ("Flow Direction 2 (XY)", Vector) = (-0.02, 0.03, 0, 0)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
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
            Name "Ocean"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Normal1);
            SAMPLER(sampler_Normal1);
            TEXTURE2D(_Normal2);
            SAMPLER(sampler_Normal2);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Normal1_ST;
                half _NormalStrength1;
                float4 _FlowDirection1;
                float4 _Normal2_ST;
                half _NormalStrength2;
                float4 _FlowDirection2;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv1 : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv1 = TRANSFORM_TEX(input.uv, _Normal1) + (_FlowDirection1.xy * _Time.y);
                output.uv2 = TRANSFORM_TEX(input.uv, _Normal2) + (_FlowDirection2.xy * _Time.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 n1 = SAMPLE_TEXTURE2D(_Normal1, sampler_Normal1, input.uv1).xyz * 2.0h - 1.0h;
                half3 n2 = SAMPLE_TEXTURE2D(_Normal2, sampler_Normal2, input.uv2).xyz * 2.0h - 1.0h;
                half wave = saturate(0.5h + ((n1.x * _NormalStrength1) + (n2.y * _NormalStrength2)) * 0.25h);

                half3 color = _Color.rgb * (0.85h + wave * 0.3h);
                return half4(color, _Color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
