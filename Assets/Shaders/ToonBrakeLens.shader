Shader "Chasing Horizon/Toon Brake Lens"
{
    Properties
    {
        _BaseColor ("Idle red lens pigment", Color) = (.72,.025,.018,1)
        [HDR] _EmissionColor ("Brake radiance", Color) = (0,0,0,1)
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Matte readable rear lenses"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "NightLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half _Cull;
            CBUFFER_END
            struct Attributes { float3 position : POSITION; };
            struct Varyings { float4 position : SV_POSITION; half fog : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 tail = half3(1,.012,.003) * _CHEmission.w * _CHNight.x;
                // Keep the red lens filter at night. Boosting the full daylight
                // amber core clips it to yellow-white under the bloom grade.
                half3 brake = _EmissionColor.rgb * lerp(half3(1,1,1),
                    half3(1,.017,.025) * _CHBrakeBoost, _CHNight.x);
                return half4(MixFog(_BaseColor.rgb + tail + brake, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
