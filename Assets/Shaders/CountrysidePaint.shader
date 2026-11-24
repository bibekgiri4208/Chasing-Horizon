Shader "Chasing Horizon/Countryside Paint"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct In { float4 p:POSITION; half4 c:COLOR; };
            struct Out { float4 p:SV_POSITION; half3 c:COLOR; half fog:TEXCOORD0; };
            Out vert(In i) {
                Out o; o.p=TransformObjectToHClip(i.p.xyz);
                o.c=i.c.rgb; o.fog=ComputeFogFactor(o.p.z); return o;
            }
            half4 frag(Out i):SV_Target { return half4(MixFog(i.c,i.fog),1); }
            ENDHLSL
        }
    }
}
