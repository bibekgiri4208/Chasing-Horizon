Shader "Hidden/Chasing Horizon/Island spray"
{
    Properties { [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/IslandNoise.hlsl"
            TEXTURE2D_X_FLOAT(_AlpineWaterSceneDepth);
            struct V { float4 position:SV_POSITION; float4 uv:TEXCOORD0; float3 style:TEXCOORD1; };
            V Vert(float3 p:POSITION, float4 uv:TEXCOORD0, float4 motion:TEXCOORD1, half4 tint:COLOR)
            {
                V o;
                float3 world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(world);
                float2 v=mul((float3x3)UNITY_MATRIX_V,motion.xyz).xy;
                // The base of the splash stays low even as the spray falls.
                if (tint.a<.5) v=float2(v.x*.91,1.3+max(v.y,0));
                float2 axis=dot(v,v)>.01 ? normalize(v) : float2(0,1);
                float2 q=uv.xy*2-1;
                o.uv=float4(dot(q,float2(axis.y,-axis.x)),dot(q,axis),uv.zw);
                o.style=float3(tint.a,motion.w,smoothstep(.42,1.45,distance(world,_WorldSpaceCameraPos)));
                return o;
            }
            float Lobe(float2 p,float2 centre,float2 radius)
            {
                return (length((p-centre)/radius)-1)*min(radius.x,radius.y);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv.xy, seed=i.uv.zw;
                float age=i.style.y;
                float fade=i.style.z*(1-smoothstep(.55,1,age));
                float aa=max(.012,length(fwidth(p))*.55);
                float d;
                if(i.style.x>.5)
                {
                    // Rounded head and a narrow trailing tail. Shorten into
                    // beads at the top of the flight.
                    float stretch=abs(2*age-1);
                    float width=lerp(.46,.26,stretch)*(.85+.25*seed.x);
                    float2 q=float2(p.x*(1-.43*p.y),p.y);
                    d=Lobe(q,float2(0,.04),float2(width,.5+.32*stretch));
                    float alpha=1-smoothstep(-aa,aa,d);
                    half3 tint=lerp(half3(.47,.84,.93),half3(.94,1,1),smoothstep(-.48,.18,p.y-p.x));
                    return half4(tint,alpha*fade*.93*saturate(1-dot(p,p)));
                }
                // Advect the ragged lip along a curved jet, stretching
                // the foam streaks in the direction of the escaping water.
                float2 q=p;
                q.x+=(seed.x-.5)*.83*q.y*q.y;
                float2 domain=q*float2(5.4,2.2)+seed*100-float2(0,age*1.8);
                float strands=IslandNoise(domain);
                float beads=IslandNoise(domain*2.5+strands*.69);
                float spray=.66*strands+.34*beads;
                d=Lobe(q,float2(.04,-.1),float2(.54+.12*seed.y,.62));
                d+=(.52-spray)*.82+age*.15;
                float lip=smoothstep(-.16,-.02,d);
                float alpha=(1-smoothstep(-aa-.028,aa+.028,d))*smoothstep(-.54,.24,p.y);
                alpha*=1-smoothstep(.54,.96,dot(p,p));
                alpha*=smoothstep(.14,.48,spray-age*.14);
                // Feather the bottom at the displaced water's actual depth.
                float raw=SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth,sampler_PointClamp,
                    GetNormalizedScreenSpaceUV(i.position),0).r;
                float gap=LinearEyeDepth(raw,_ZBufferParams)-i.position.w;
                alpha*=smoothstep(0,.33,gap);
                float froth=max(lip*.78,smoothstep(-.24,.38,p.y+beads*.44-.18));
                half3 colour=lerp(half3(.28,.76,.87),half3(.9,1,1),froth);
                return half4(colour,alpha*(.32+.5*froth)*fade);
            }
            ENDHLSL
        }
    }
}
