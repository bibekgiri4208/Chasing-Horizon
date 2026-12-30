Shader "Chasing Horizon/Island horizon"
{
    SubShader
    {
        // Opaque depth clips both the ocean and the volumetric march.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            struct V { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half2 layer:TEXCOORD2; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                V o;
                o.ws=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);
                o.layer=c.rg;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half3 n=SafeNormalize(i.n);
                half3 face=SafeNormalize(cross(ddy(i.ws),ddx(i.ws)));
                float2 uv=i.ws.xz+float2(.43,.8)*i.ws.y;
                float grove=LandscapeWeatherNoise(uv*.031);
                float leaf=LandscapeWeatherNoise(uv*.119);
                float brush=.66*grove+.34*leaf;
                Light sun=GetMainLight();
                half lit=dot(n,sun.direction);
                half slope=smoothstep(.09,.68,lit+.69*(brush-.5));
                half3 green=lerp(half3(.007,.048,.055),half3(.042,.188,.057),slope);
                green+=half3(.088,.111,.019)*smoothstep(.5,.63,brush)*(.32+.68*slope);
                half ledge=smoothstep(.44,.61,i.layer.y+(.74-n.y)*.53+.56*(brush-.5));
                half key=saturate(dot(sun.direction,face));
                half3 rock=lerp(half3(.118,.127,.175),half3(.73,.58,.431),
                    .28*key+.48*smoothstep(.15,.35,key)+.24*smoothstep(.35,.59,brush));
                half3 island=lerp(green,rock,ledge);
                half3 ridge=lerp(half3(.026,.105,.19),half3(.132,.323,.541),i.layer.x);
                ridge*=.73+.38*slope+.15*grove;
                half3 result=lerp(island,ridge,saturate(i.layer.x*2));
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
