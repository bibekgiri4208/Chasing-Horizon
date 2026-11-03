Shader "Chasing Horizon/Tyre Marks"
{
    Properties
    {
        _Color ("Rubber Tint / Opacity", Color) = (0.1, 0.095, 0.09, 0.72)
        _Lifetime ("Lifetime", Float) = 35
        _FadeDuration ("Fade Duration", Float) = 8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Name "Rubber on Ground"
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Darken the existing lit road/paint instead of placing a glowing
            // unlit black ribbon over it. This also follows the road's shadows.
            Blend DstColor OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Lifetime;
                float _FadeDuration;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 born : TEXCOORD1;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float born : TEXCOORD1;
                half opacity : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.born = input.born.x;
                output.opacity = input.color.a;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float age = max(0.0, _Time.y - input.born);
                float fade = saturate((_Lifetime - age) / max(0.1, _FadeDuration));
                float edgeWidth = max(0.09, fwidth(input.uv.x));
                float edge = smoothstep(0.0, edgeWidth, input.uv.x)
                    * smoothstep(0.0, edgeWidth, 1.0 - input.uv.x);
                float grooveDistance = min(abs(input.uv.x - 0.28), abs(input.uv.x - 0.72));
                float groove = 1.0 - smoothstep(0.012, max(0.04, fwidth(input.uv.x)), grooveDistance);
                float phase = input.uv.y * 35.0;
                float tread = 0.94 + 0.06 * sin(phase) * (1.0 - saturate(fwidth(phase)));
                half alpha = _Color.a * input.opacity * fade * edge * (1.0 - groove * 0.18) * tread;
                clip(alpha - 0.002);
                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
