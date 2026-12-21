Shader "Chasing Horizon/Sakura Parking"
{
    Properties
    {
        [MainTexture] _BaseMap ("Parking lot painting", 2D) = "white" {}
        _Shade ("Shadow multiplier", Color) = (.48,.50,.67,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 painting : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 painting : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.painting = painting;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Divide after interpolation so stripes stay straight on the road
                // and the artwork remains anchored when the camera sways.
                float2 uv = input.painting.xy / input.painting.z;
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                half light = MainLightRealtimeShadow(shadowCoord);
                return half4(paint * lerp(_Shade.rgb, 1.0h, light), 1);
            }
            ENDHLSL
        }
    }
}
