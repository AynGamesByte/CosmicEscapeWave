Shader "Wave/WaveColorPatternUnlit"
{
    Properties
    {
        _BaseMap ("Pattern (R)", 2D) = "white" {}
        _BaseColor ("Wave Color", Color) = (1,1,1,1)
        _FillDarkness ("Fill Darkness", Range(0,1)) = 0.18
        _LineStrength ("Line Strength", Range(0,2)) = 1.0
        _PatternContrast ("Pattern Contrast", Range(0.2, 4.0)) = 1.0
        _Tiling ("Tiling XY", Vector) = (0.05, 0.05, 0, 0)
        _ScrollSpeed ("Scroll Speed XY", Vector) = (2, 2, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back
            Blend One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Tiling;
                float4 _ScrollSpeed;
                float _FillDarkness;
                float _LineStrength;
                float _PatternContrast;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv * _Tiling.xy;
                uv += _Time.y * _ScrollSpeed.xy;

                half pattern = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).r;
                pattern = saturate(pow(saturate(pattern), _PatternContrast));

                half3 waveColor = saturate(_BaseColor.rgb);
                half3 fillColor = waveColor * _FillDarkness;
                half3 lineColor = waveColor * _LineStrength;
                half3 finalColor = lerp(fillColor, lineColor, pattern);

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
}
