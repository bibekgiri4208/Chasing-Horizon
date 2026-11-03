Shader "Chasing Horizon/Tire Smoke"
{
    Properties
    {
        _BaseMap ("Cloud Density", 2D) = "white" {}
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
            Name "Soft Lit Smoke"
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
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
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color * _BaseColor;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 cloud = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                // Far-plane depth naturally leaves smoke opaque; intersections
                // with the road/car fade softly instead of exposing flat cards.
                half softFade = saturate((sceneDepth - input.eyeDepth) / max(0.01, _SoftDistance));
                half cameraFade = saturate((input.eyeDepth - _CameraFadeNear) / max(0.01, _CameraFadeFar - _CameraFadeNear));
                half alpha = cloud.a * input.color.a * softFade * cameraFade;

                // A rounded volume impostor: wrap sunlight around a soft sphere,
                // with ambient fill and a little forward scattering. No emission
                // or additive blending (white smoke must not glow in shadow).
                float2 sphere = input.uv * 2.0 - 1.0;
                float3 normalVS = normalize(float3(sphere * 0.65, sqrt(saturate(1.0 - dot(sphere, sphere))) + 0.25));
                float3 normalWS = normalize(mul((float3x3)UNITY_MATRIX_I_V, normalVS));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half wrap = saturate(dot(normalWS, sun.direction) * 0.35 + 0.65);
                half scatter = pow(saturate(dot(normalize(input.positionWS - _WorldSpaceCameraPos), sun.direction)), 4.0) * 0.18;
                half3 ambient = max(SampleSH(normalWS), half3(0.12, 0.12, 0.12));
                half3 lighting = ambient * 0.8 + sun.color * (wrap * 0.6 + scatter) * lerp(0.4, 1.0, sun.shadowAttenuation);
                half3 color = input.color.rgb * lerp(0.65, 1.0, cloud.r) * lighting;
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
