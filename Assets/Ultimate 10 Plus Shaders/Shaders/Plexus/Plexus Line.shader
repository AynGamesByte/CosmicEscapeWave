// URP WebGL-friendly port of Ultimate 10+ Shaders/Plexus Line.
Shader "Ultimate 10+ Shaders/Plexus Line"
{
    Properties
    {
        _Color ("Color", Color) = (0, 1, 0, 1)
        [HDR] _Emission1 ("Emission1", Color) = (2.56, 0, 0, 1)
        [HDR] _Emission2 ("Emission2", Color) = (0, 1.95, 2.52, 1)
        _BoxDims ("Box Dimensions", Vector) = (5, 5, 5, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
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
            Name "PlexusLine"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Emission1;
                half4 _Emission2;
                float4 _BoxDims;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half3 colorMask : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                float3 safeBoxDims = max(abs(_BoxDims.xyz), 0.0001);
                output.colorMask = (clamp(input.positionOS.xyz / safeBoxDims, -1.0, 1.0) + 1.0) * 0.5;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half gradient = saturate((input.colorMask.x + input.colorMask.y + input.colorMask.z) * 0.333h);
                return _Color + lerp(_Emission1, _Emission2, gradient);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
