Shader "Chasing Horizon/Shrine Lantern Halo"
{
    Properties
    {
        [HDR] _Glow ("Halo color", Color) = (0.5, 0.15, 0.025, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Glow;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                half2 radial : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings output;
                float3 center = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                float size = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1, 0, 0)));
                output.position = mul(UNITY_MATRIX_P, float4(center.xy + size * position.xy, center.z, 1));
                output.radial = position.xy * 2;
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half falloff = saturate(1 - dot(input.radial, input.radial));
                half3 glow = _Glow.rgb * falloff * falloff * falloff;
                return half4(MixFogColor(glow, half3(0, 0, 0), input.fog), 1);
            }
            ENDHLSL
        }
    }
}
