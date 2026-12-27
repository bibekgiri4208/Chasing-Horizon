Shader "Hidden/Chasing Horizon/Wing Vapour"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half opacity : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.opacity = color.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float edge = abs(i.uv.y * 2 - 1);
                float core = 1 - smoothstep(.12, 1, edge);
                float fade = smoothstep(.04, .27, i.uv.x) * (1 - smoothstep(.29, 1, i.uv.x));
                return half4(1, 1, 1, i.opacity * core * fade);
            }
            ENDHLSL
        }
    }
}
