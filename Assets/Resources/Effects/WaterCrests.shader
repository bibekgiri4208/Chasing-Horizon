Shader "Hidden/Chasing Horizon/Water crests"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 position:SV_POSITION; float4 shape:TEXCOORD0; };
            V Vert(float3 pos:POSITION, float4 shape:TEXCOORD0)
            {
                V o;
                o.position=float4(pos.xy,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y=-o.position.y;
                #endif
                o.shape=shape;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.shape.xy;
                float shape=i.shape.z, power=i.shape.w;
                if (shape>0)
                {
                    // Only the fine surface layer carries ripples. Sampling
                    // a narrow ring on the metre-spaced mesh creates spikes.
                    float d=(length(p)-1)*shape+1;
                    float crest=1-smoothstep(0,.94,abs(d));
                    float echo=1-smoothstep(0,.62,abs(d+1.38));
                    return half4(0,0,0,(crest+.34*echo)*power);
                }
                // Rounded pressure lobes. All channels reach zero before
                // the stamp boundary, including the back of the trough.
                float d=p.y+(shape<0 ? .50*p.x*p.x-.12 : 0);
                float taper=1-smoothstep(.16,1,dot(p,p));
                float crest=1-smoothstep(.02,.92,abs(d));
                float trough=.27*(1-smoothstep(0,.39,abs(d+.57)));
                float foam=1-smoothstep(.04,.78,abs(d));
                return saturate(float4(crest*(shape<0 ? .85 : .46),trough,foam*1.12,0)*power*taper);
            }
            ENDHLSL
        }
    }
}
