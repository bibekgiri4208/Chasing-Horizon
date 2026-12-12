Shader "Chasing Horizon/Menu Leaves"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fog : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // Rounded, split tip and tapered base of a cherry petal.
                float2 uv = input.uv;
                float width = lerp(.24, .45, smoothstep(.15, .72, uv.y));
                float center = .5 + .03 * sin(uv.y * 5);
                float outline = length(float2((uv.x - center) / width, (uv.y - .50) / .46)) - 1;
                float notch = (length((uv - float2(.54, .963)) * float2(1.22, 1)) - .12) * 2;
                float edge = max(outline, -notch);
                float aa = max(fwidth(edge), .002);
                half alpha = (1 - smoothstep(-aa, aa, edge)) * input.color.a;
                half fold = lerp(.82h, 1.07h, smoothstep(.40h, .68h, uv.x));
                half3 rgb = MixFog(input.color.rgb * (fold + uv.y * .11h), input.fog);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
