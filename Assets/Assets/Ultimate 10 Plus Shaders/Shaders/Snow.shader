// URP WebGL-friendly port of Ultimate 10+ Shaders/Snow.
Shader "Ultimate 10+ Shaders/Snow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Normal ("Normal", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 8)) = 1
        _SnowColor ("Snow Color", Color) = (1, 1, 1, 1)
        _SnowNormal ("Snow Normal", 2D) = "bump" {}
        _SnowNormalStrength ("Snow Normal Strength", Range(0, 8)) = 1
        _SnowAmount ("Snow Amount", Range(0, 1)) = 0.35
        _SnowDirection ("Snow Direction", Vector) = (0, 1, 0, 0)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "Snow"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _MainTex_ST;
                half4 _SnowColor;
                half _SnowAmount;
                float4 _SnowDirection;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 baseColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;
                float3 snowDirection = normalize(_SnowDirection.xyz + 0.0001);
                half snowFacing = saturate(dot(normalize(input.normalWS), snowDirection));
                half snowMask = smoothstep(1.0h - _SnowAmount, 1.0h, snowFacing);

                baseColor.rgb = lerp(baseColor.rgb, _SnowColor.rgb, snowMask * _SnowColor.a);
                return baseColor;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
