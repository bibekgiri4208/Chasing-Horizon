Shader "Chasing Horizon/Tire Smoke"
{
    Properties
    {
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
            Name "Toon Mesh Smoke"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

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

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _SoftDistance, _CameraFadeNear, _CameraFadeFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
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
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color * _BaseColor;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                half softFade = saturate((sceneDepth - input.eyeDepth) / max(0.01, _SoftDistance));
                half cameraFade = saturate((input.eyeDepth - _CameraFadeNear) / max(0.01, _CameraFadeFar - _CameraFadeNear));
                half3 n = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half edge = smoothstep(0.02h, .39h, saturate(dot(n, view)));
                half alpha = input.color.a * softFade * cameraFade * lerp(.45h, 1.h, edge);

                // Cool undersides, a broad mid-tone, and a stepped warm cap.
                // The bands follow the actual rotated lobes, not the camera.
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shade = dot(n, sun.direction) * .58h + n.y * .42h;
                half3 pigment = lerp(half3(.44h,.53h,.65h), half3(.70h,.77h,.83h), smoothstep(-.23h,-.06h,shade));
                pigment = lerp(pigment, half3(.98h,.96h,.90h), smoothstep(.37h,.49h,shade));
                pigment *= lerp(.77h, 1.h, sun.shadowAttenuation);
                return half4(MixFog(input.color.rgb * pigment, input.fog) * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
