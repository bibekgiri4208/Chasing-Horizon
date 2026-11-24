Shader "Chasing Horizon/Menu Sky"
{
    Properties
    {
        _Zenith ("Upper sky", Color) = (0.23, 0.36, 0.57, 1)
        _Horizon ("Horizon", Color) = (0.64, 0.75, 0.79, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float height = saturate(normalize(input.direction).y * 2.7);
                return half4(lerp(_Horizon.rgb, _Zenith.rgb, pow(height, 0.7)), 1);
            }
            ENDHLSL
        }
    }
}
