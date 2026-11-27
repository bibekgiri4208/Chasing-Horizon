Shader "Chasing Horizon/Filtered Road Paint"
{
    Properties
    {
        _BaseColor ("Paint Color", Color) = (0.9, 0.91, 0.87, 1)
        [NoScaleOffset] _GlyphAtlas ("Lettering Coverage", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Name "Filtered Paint"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            TEXTURE2D(_GlyphAtlas); SAMPLER(sampler_GlyphAtlas);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 coordinate : TEXCOORD0;
                // Box=0, ring=1, triangle=2, glyph UV=3, arc=4 (w is half-angle).
                float4 shape : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 coordinate : TEXCOORD2;
                float4 shape : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.coordinate = input.coordinate;
                output.shape = input.shape;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            // Integrate the painted interval across the screen-pixel footprint.
            // Subpixel stripes fade by coverage instead of blinking on and off.
            float IntervalCoverage(float coordinate, float halfWidth, float footprint)
            {
                footprint = max(footprint, 0.00001);
                float lo = max(coordinate - footprint * 0.5, -halfWidth);
                float hi = min(coordinate + footprint * 0.5, halfWidth);
                return saturate((hi - lo) / footprint);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 dx = ddx(input.coordinate), dy = ddy(input.coordinate);
                float coverage;
                if (input.shape.z < 0.5)
                {
                    float2 footprint = fwidth(input.coordinate);
                    coverage = IntervalCoverage(input.coordinate.x, input.shape.x, footprint.x) *
                               IntervalCoverage(input.coordinate.y, input.shape.y, footprint.y);
                }
                else if (input.shape.z < 1.5)
                {
                    float radial = length(input.coordinate) - input.shape.x;
                    coverage = IntervalCoverage(radial, input.shape.y, fwidth(radial));
                    if (input.shape.w > 0.5)
                    {
                        const float cycles = 16.0 / TWO_PI;
                        float phase = atan2(input.coordinate.y, input.coordinate.x) * cycles;
                        float dashDistance = abs(frac(phase + 0.25) - 0.5) - 0.25;
                        // Avoid the atan2 wrap discontinuity in the footprint.
                        float2 tangent = float2(-input.coordinate.y, input.coordinate.x);
                        float angleFootprint = (abs(dot(tangent, ddx(input.coordinate))) +
                            abs(dot(tangent, ddy(input.coordinate)))) * cycles / max(dot(input.coordinate, input.coordinate), 0.0001);
                        coverage *= saturate(0.5 - dashDistance / max(angleFootprint, 0.00001));
                    }
                }
                else if (input.shape.z < 2.5)
                {
                    float3 barycentric = float3(input.coordinate, 1.0 - input.coordinate.x - input.coordinate.y);
                    float3 edge = barycentric / max(fwidth(barycentric), 0.00001);
                    coverage = saturate(0.5 + min(edge.x, min(edge.y, edge.z)));
                }
                else if (input.shape.z < 3.5)
                    coverage = SAMPLE_TEXTURE2D_GRAD(_GlyphAtlas, sampler_GlyphAtlas, input.coordinate, dx, dy).r;
                else
                {
                    float radial = length(input.coordinate) - input.shape.x;
                    float angle = atan2(input.coordinate.y, input.coordinate.x);
                    float2 tangent = float2(-input.coordinate.y, input.coordinate.x);
                    float footprint = (abs(dot(tangent, ddx(input.coordinate))) +
                        abs(dot(tangent, ddy(input.coordinate)))) / max(dot(input.coordinate, input.coordinate), 0.0001);
                    coverage = IntervalCoverage(radial, input.shape.y, fwidth(radial)) *
                        IntervalCoverage(angle, input.shape.w, footprint);
                }

                half alpha = coverage * _BaseColor.a;
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 normal = normalize(input.normalWS);
                half3 illumination = SampleSH(normal) + sun.color *
                    (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation);
                half3 color = MixFog(_BaseColor.rgb * illumination, input.fog);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
