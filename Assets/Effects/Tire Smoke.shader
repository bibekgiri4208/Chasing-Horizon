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

        HLSLINCLUDE
        // Opaque, bright cores with wisps that disappear rather than hanging
        // around as transparent bubbles. Shared by the fill and its mask.
        half SmokeDensity(half opacity)
        {
            return smoothstep(.05h, .79h, opacity);
        }
        ENDHLSL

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/NightLighting.hlsl"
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
                half alpha = SmokeDensity(input.color.a) * softFade * cameraFade * lerp(.88h, 1.h, edge);

                // Hard-edged gray shapes on white, with a darker underside
                // and a second band cutting across the lobe, not black rings.
                half shade = dot(n, GetMainLight().direction) * .65h + n.y * .35h;
                half aa = max(.013h, fwidth(shade) * .67h);
                half3 pigment = lerp(half3(.58h,.61h,.66h), half3(.75h,.78h,.82h),
                    smoothstep(-.38h - aa, -.38h + aa, shade));
                pigment = lerp(pigment, half3(1.06h,1.06h,1.06h), smoothstep(.02h - aa, .02h + aa, shade));
                return half4(MixFog(MoonPalette(input.color.rgb * pigment), input.fog) * alpha, alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Smoke silhouette coverage"
            Tags { "LightMode"="TireSmokeSilhouette" }
            Blend One One
            BlendOp Max
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _SoftDistance, _CameraFadeNear, _CameraFadeFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float eyeDepth : TEXCOORD0;
                half opacity : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.eyeDepth = -p.positionVS.z;
                output.opacity = input.color.a * _BaseColor.a;
                return output;
            }
            float2 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                float soft = saturate((sceneDepth - input.eyeDepth) / max(.01, _SoftDistance));
                float nearFade = saturate((input.eyeDepth - _CameraFadeNear) / max(.01, _CameraFadeFar - _CameraFadeNear));
                float coverage = SmokeDensity(input.opacity) * soft * nearFade;
                // Store the nearest visible puff's depth in green; the outer
                // stroke must not spill across foreground cars or scenery.
                return float2(coverage, coverage > .38 ? rcp(1.0 + input.eyeDepth) : 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
