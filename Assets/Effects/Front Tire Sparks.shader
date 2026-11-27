Shader "Chasing Horizon/Front Tire Sparks"
{
    Properties
    {
        [PerRendererData] _TireCenterRadius ("Tire center / radius", Vector) = (0, 0, 0, 0)
        [PerRendererData] _TireAxle ("Tire axle", Vector) = (1, 0, 0, 0)
        [PerRendererData] _SparkMotion ("Reveal / strength", Vector) = (0, 1, 0, 0)
        _InnerShading ("Inner Cel Shading", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TireCenterRadius;
                float4 _TireAxle;
                float4 _SparkMotion;
                half _InnerShading;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 uv : TEXCOORD0;
                float4 facet : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                float3 fromAxle : TEXCOORD1;
                float2 facet : TEXCOORD2;
                half footVisible : TEXCOORD3;
            };
            float3 FromAxle(float3 positionWS)
            {
                float3 delta = positionWS - _TireCenterRadius.xyz;
                return delta - _TireAxle.xyz * dot(delta, _TireAxle.xyz);
            }
            half TireReveal(float3 fromAxle)
            {
                return smoothstep(.003, .019, length(fromAxle) - _TireCenterRadius.w);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.facet = input.facet.xy;
                output.fromAxle = FromAxle(positionWS);
                // A tip cannot appear before its foot has cleared the tire mask.
                float3 footWS = TransformObjectToWorld(float3(input.facet.z, 0, -input.facet.w));
                output.footVisible = TireReveal(FromAxle(footWS)) * smoothstep(0, .047, input.facet.w);
                return output;
            }
            half CelBand(float value, float cut)
            {
                float aa = clamp(fwidth(value) * .55, .012, .09);
                return smoothstep(cut - aa, cut + aa, value);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float t = input.uv.x;
                float across = abs(input.uv.y);
                half baseMask = 1 - smoothstep(.58, 1, across);
                half toothMask = smoothstep(0, .38, input.facet.x) * lerp(.76h, 1.0h, saturate(input.uv.y));
                half reveal = TireReveal(input.fromAxle);
                reveal = lerp(reveal, min(reveal, input.footVisible), input.uv.z);
                float remaining = _SparkMotion.x - t;
                half tail = smoothstep(0, min(.075, _SparkMotion.x * .41), remaining);
                half alpha = lerp(baseMask, toothMask, input.uv.z) * reveal
                    * smoothstep(0, .047, t) * tail * _SparkMotion.y;

                // Cel-like interior planes: cool gray rim, silver middle and a
                // bright core, with a distinct shaded flank on each raised sliver.
                float ribbonTone = 1 - abs(input.uv.y - .16 * sin(t * 24));
                float toothTone = .25 + input.uv.y * .93 + .25 * input.facet.y;
                float tone = lerp(ribbonTone, toothTone, input.uv.z);
                half3 pigment = lerp(half3(.49h, .54h, .61h), half3(.73h, .78h, .84h), CelBand(tone, .38));
                pigment = lerp(pigment, half3(1.16h, 1.16h, 1.15h), CelBand(tone, .71));
                pigment = lerp(half3(1.06h, 1.06h, 1.06h), pigment, _InnerShading);
                return half4(pigment * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
