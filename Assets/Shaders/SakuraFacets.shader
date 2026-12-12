Shader "Chasing Horizon/Sakura Facets"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Painted facets"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float3 position : POSITION; half4 pigment : COLOR; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half fog : TEXCOORD1;
                half3 pigment : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.position);
                output.position = TransformWorldToHClip(output.world);
                output.fog = ComputeFogFactor(output.position.z);
                output.pigment = input.pigment.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.world));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.world);
                #endif
                Light sun = GetMainLight(shadowCoord);
                float3 normal = SafeNormalize(cross(ddy(input.world), ddx(input.world)));
                if (dot(normal, GetWorldSpaceViewDir(input.world)) < 0) normal = -normal;
                half light = .86h + .26h * saturate(dot(normal, sun.direction));
                half shadow = lerp(.79h, 1.0h, sun.shadowAttenuation);
                return half4(MixFog(input.pigment * light * shadow, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
