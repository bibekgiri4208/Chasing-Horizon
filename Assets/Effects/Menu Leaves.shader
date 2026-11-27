Shader "Chasing Horizon/Menu Leaves"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Leaf Silhouette", 2D) = "white" {}
    }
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * input.color.a;
                // A slight fold follows the diagonal of the supplied silhouette.
                half fold = input.uv.x - lerp(.68h, .37h, input.uv.y);
                half shade = lerp(.73h, 1.14h, smoothstep(-.10h, .10h, fold));
                half vein = (1 - smoothstep(.018h, .067h, abs(fold))) * .12h;
                half3 rgb = MixFog(input.color.rgb * (shade + vein), input.fog);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
