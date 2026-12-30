Shader "Chasing Horizon/Island horizon"
{
    Properties
    {
        _Canopy ("Crown relief and tint", 2D) = "gray" {}
        _RockRelief ("Limestone relief", 2D) = "gray" {}
    }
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
            TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
            TEXTURE2D(_RockRelief); SAMPLER(sampler_RockRelief);
            struct V { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half3 layer:TEXCOORD2; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                V o;
                o.ws=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);
                o.layer=c.rgb;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half3 n=SafeNormalize(i.n);
                Light sun=GetMainLight();
                float3 p=i.ws;
                float2 uv=p.xz+float2(.43,.8)*p.y;
                float grove=LandscapeWeatherNoise(uv*.031);
                [branch] if(i.layer.x>.25)
                {
                    half3 ridge=lerp(half3(.026,.105,.19),half3(.132,.323,.541),i.layer.x);
                    half slope=smoothstep(.09,.68,dot(n,sun.direction)+.46*(grove-.5));
                    return half4(ridge*(.73+.38*slope+.15*grove),1);
                }

                // Sample each face in its own plane. The upper canopy and
                // exposed stone stay readable even at grazing road angles.
                half3 w=n*n;
                w*=w;
                w/=dot(w,half3(1,1,1));
                half4 canopy=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,p.xz/133)*w.y+
                    SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,p.zy/116)*w.x+
                    SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,p.xy/116)*w.z;
                half4 brush=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,
                    float2(.8*uv.x+.6*uv.y,.8*uv.y-.6*uv.x)/48);
                half3 crown=normalize(n+half3(canopy.r-.5,.07,canopy.g-.5)*.87);
                half warmth=.47*grove+.34*canopy.a+.19*brush.a;
                half direct=saturate(dot(crown,sun.direction));
                half tier=smoothstep(.22,.66,direct+.53*(warmth-.5));
                half3 dark=lerp(half3(.008,.032,.048),half3(.019,.095,.066),warmth);
                half3 green=lerp(dark,half3(.106,.249,.081),tier*(.41+.58*warmth));
                green*=.46+.78*canopy.b+.47*brush.b;
                green+=half3(.062,.082,.023)*smoothstep(.56,.79,canopy.b+.23*brush.b)*direct;
                float3 stoneUV=p*float3(.031,.042,.031);
                stoneUV.y+=dot(stoneUV.xz,float2(.17,-.21));
                half3 side=SAMPLE_TEXTURE2D(_RockRelief,sampler_RockRelief,stoneUV.zy).rgb;
                half3 front=SAMPLE_TEXTURE2D(_RockRelief,sampler_RockRelief,stoneUV.xy).rgb;
                half blend=n.x*n.x/max(.001,n.x*n.x+n.z*n.z);
                half3 relief=lerp(front,side,blend);
                half3 face=normalize(n+half3((1-blend)*(front.r-.5),relief.g-.5,blend*(side.r-.5))*1.4);
                half key=saturate(dot(sun.direction,face));
                half3 rock=lerp(half3(.094,.12,.179),half3(.71,.571,.407),
                    .52*key+.29*smoothstep(.15,.41,key)+.19*grove);
                rock*=clamp(.11+1.89*relief.b,.41,1.44);
                half ledge=smoothstep(.36,.61,i.layer.y+(.76-n.y)*.94+
                    .37*(grove-.5)+.42*(relief.b-canopy.b));
                half3 result=lerp(green,rock,ledge);
                if(i.layer.z>0) result=green*(.42+.81*i.layer.z);
                // Damp tide mark with a broken glint at the foot of the cliff.
                result*=lerp(.48,1,smoothstep(.4,2.6,p.y+.6*grove));
                result+=half3(.22,.31,.34)*(1-smoothstep(.1,.9,p.y))*brush.a;
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
