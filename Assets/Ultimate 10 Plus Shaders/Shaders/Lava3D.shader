// URP WebGL-friendly port of Ultimate 10+ Shaders/Lava3D.
Shader "Ultimate 10+ Shaders/Lava3D"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.35, 0.05, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _HeightMap ("Height Map", 2D) = "gray" {}
        _FlowDirection ("Flow Direction (XY)", Vector) = (0.1, 0.1, 0, 0)
        _Speed ("Speed", Float) = 1
        _Amplitude ("Amplitude", Range(0, 2)) = 0.25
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
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_HeightMap);
            SAMPLER(sampler_HeightMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _MainTex_ST;
                float4 _HeightMap_ST;
                float4 _FlowDirection;
                float _Speed;
                float _Amplitude;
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float2 flow = _FlowDirection.xy * _Speed * _Time.y;
                float2 heightUv = TRANSFORM_TEX(input.uv, _HeightMap) + flow;
                float height = SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_HeightMap, heightUv, 0).r;

                float3 positionOS = input.positionOS.xyz;
                positionOS.y += (height - 0.5) * _Amplitude;

                output.positionHCS = TransformObjectToHClip(positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex) + flow;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;
                return color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
