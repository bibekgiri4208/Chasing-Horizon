Shader "Chasing Horizon/Touge Hearth"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 flameUV : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION)
            {
                float3 mouth = TransformObjectToWorld(float3(0,0,0));
                float3 view = TransformWorldToView(mouth);
                view.xy += position.xy * float2(.62,.65) + float2(0,.18);
                Varyings o;
                o.positionCS = mul(UNITY_MATRIX_P, float4(view,1));
                o.flameUV = position.xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.flameUV;
                float t = _Time.y*8;
                float y = p.y+.52;
                float x = p.x + .09*sin(t-y*4)*y;
                float rim = abs(x) + .53*y + .15*sin(12*x+t-y*3) + .08*sin(7*x-t*.66);
                half3 flame = lerp(half3(1,.26,.035),half3(1,.77,.18),1-smoothstep(.33,.4,rim));
                return half4(flame, smoothstep(-.16,.05,y)*(1-smoothstep(.61,.68,rim)));
            }
            ENDHLSL
        }
    }
}
