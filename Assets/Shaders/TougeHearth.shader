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
                float2 puffUV : TEXCOORD0;
                half opacity : TEXCOORD1;
                half fire : TEXCOORD2;
            };

            // Each hearth has a different phase, but all lean with the same wind.
            Varyings Vert(float3 position : POSITION, half4 color : COLOR)
            {
                float3 mouth = TransformObjectToWorld(float3(0,0,0));
                float t = _Time.y;
                float age = frac(t*.19 + mouth.x*.047 + color.r);
                float curl = sin(age*8 - t*1.8 + mouth.z);
                float3 centre = mouth + float3(2.8*age*age + curl*age*.43, 4.7*age, -.8*age);
                float3 view = TransformWorldToView(centre);
                view.xy += position.xy * (.23 + age*1.26);
                if (color.g > .5)
                {
                    view = TransformWorldToView(mouth);
                    view.xy += position.xy * float2(.62,.65) + float2(0,.18);
                }
                Varyings o;
                o.fire = color.g;
                o.positionCS = mul(UNITY_MATRIX_P, float4(view,1));
                o.puffUV = position.xy;
                o.opacity = smoothstep(0,.075,age)*(1-smoothstep(.32,1,age))*
                    (1-smoothstep(68,140,-view.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.puffUV;
                if (i.fire > .5)
                {
                    float t = _Time.y*8;
                    float y = p.y+.52;
                    float x = p.x + .09*sin(t-y*4)*y;
                    float rim = abs(x) + .53*y + .15*sin(12*x+t-y*3) + .08*sin(7*x-t*.66);
                    half3 flame = lerp(half3(1,.26,.035),half3(1,.77,.18),1-smoothstep(.33,.4,rim));
                    return half4(flame, smoothstep(-.16,.05,y)*(1-smoothstep(.61,.68,rim)));
                }
                float d = min(length(p-float2(-.32,-.04))-.51, length(p-float2(.35,-.11))-.45);
                d = min(d, length(p-float2(.04,.24))-.58);
                half band = smoothstep(-.14,-.06,p.y+.28*p.x);
                return half4(lerp(half3(.49,.53,.6),half3(.95,.88,.76),band),
                             .52*i.opacity*(1-smoothstep(-.12,.11,d)));
            }
            ENDHLSL
        }
    }
}
