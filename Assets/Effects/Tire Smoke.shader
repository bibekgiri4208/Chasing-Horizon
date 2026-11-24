Shader "Chasing Horizon/Tire Smoke"
{
    Properties
    {
        _BaseMap ("Painted Smoke Cells", 2D) = "white" {}
        _BaseColor ("Smoke Tint", Color) = (1, 1, 1, 1)
        _SoftDistance ("Depth Intersection Fade", Float) = 0.12
        _CameraFadeNear ("Camera Fade Start", Float) = 0.35
        _CameraFadeFar ("Camera Fade End", Float) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Painted Smoke"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _SoftDistance, _CameraFadeNear, _CameraFadeFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float blend : TEXCOORD1;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half blend : TEXCOORD4;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.eyeDepth = -position.positionVS.z;
                output.uv.xy = TRANSFORM_TEX(input.uv.xy, _BaseMap);
                output.uv.zw = TRANSFORM_TEX(input.uv.zw, _BaseMap);
                output.blend = input.blend;
                output.color = input.color * _BaseColor;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy);
                half4 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.zw);
                // Coverage-weighted crossfade: transparent margins in either cell
                // must not darken or flash the other cell's painted silhouette.
                half2 weights = half2((1-input.blend)*a.a, input.blend*b.a);
                half coverage = weights.x + weights.y;
                half3 pigment = (a.rgb*weights.x+b.rgb*weights.y)/max(coverage,0.0001h);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                // Far-plane depth naturally leaves smoke opaque; intersections
                // with the road/car fade softly instead of exposing flat cards.
                half softFade = saturate((sceneDepth - input.eyeDepth) / max(0.01, _SoftDistance));
                half cameraFade = saturate((input.eyeDepth - _CameraFadeNear) / max(0.01, _CameraFadeFar - _CameraFadeNear));
                half alpha = coverage * input.color.a * softFade * cameraFade;

                // Keep the painted shade bands legible, even under a cast shadow.
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lighting = lerp(half3(.62,.69,.78),half3(1,.99,.96),sun.shadowAttenuation);
                half3 color = input.color.rgb * pigment * lighting;
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
