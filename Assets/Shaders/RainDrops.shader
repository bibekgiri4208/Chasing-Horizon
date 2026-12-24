Shader "Chasing Horizon/Rain Drops"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; half4 tint:COLOR; };
            V Vert(float3 position:POSITION, half2 uv:TEXCOORD0, half4 color:COLOR)
            {
                V o;
                float3 ws = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(ws);
                o.uv = uv * 2 - 1;
                o.tint = color;
                float d = distance(ws, _WorldSpaceCameraPos);
                o.tint.a *= smoothstep(.7, 2.4, d) * (1 - smoothstep(13, 24, d));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                i.tint.a *= saturate(1 - dot(i.uv, i.uv));
                return i.tint;
            }
            ENDHLSL
        }
    }
}
