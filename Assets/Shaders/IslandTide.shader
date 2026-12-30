Shader "Chasing Horizon/Island tide"
{
    Properties { _Detail ("Water quality", Range(0,3)) = 2 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Detail;
            CBUFFER_END
            struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; half3 channel:COLOR; };
            V Vert(float3 position:POSITION, half4 color:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(position);
                o.position=TransformWorldToHClip(o.world);
                o.channel=color.rgb;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.world.xz;
                float level=8*i.channel.r;
                float2 flow=float2(-.03,.04)*t;
                float2 swell=p/float2(23,9)+flow;
                half wash=LandscapeWeatherNoise(swell);
                half3 deep=half3(.012,.207,.395);
                half3 shallow=half3(.062,.653,.615);
                half3 water=lerp(shallow,deep,smoothstep(.2,7,level+wash));
                float horizon=pow(1-saturate(GetWorldSpaceNormalizeViewDir(i.world).y),8);
                water=lerp(water,half3(.28,.62,.87),horizon*.46);
                float marks=wash;
                [branch] if (_Detail>0)
                {
                    float2 crests=p/float2(5.4,1.4)+flow*4+wash;
                    float fade=1-smoothstep(.45,1.6,length(fwidth(crests)));
                    marks+=fade*(LandscapeWeatherNoise(crests)-.5)*.69;
                    water+=half3(.065,.14,.16)*smoothstep(.74,.87,marks);
                    [branch] if (_Detail>1)
                    {
                        float3 ray=GetWorldSpaceNormalizeViewDir(i.world);
                        float path=pow(saturate(dot(reflect(-ray,float3(0,1,0)),GetMainLight().direction)),14);
                        water+=smoothstep(.93-.13*path,1.02-.11*path,marks)*(.18+path*.76)*fade;
                        water*=LandscapeCloudLight(i.world,t);
                    }
                }
                float foam=1-smoothstep(.15,1.05,level+.64*marks-.21*sin(t+4*wash));
                foam=max(foam,.64*(1-smoothstep(.04,.24,abs(level-1.7+.48*marks+.36*sin(t+wash*6)))));
                return half4(lerp(water,half3(.76,.94,.97),foam),1);
            }
            ENDHLSL
        }
    }
}
