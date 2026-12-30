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
            struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; half3 channel:COLOR; float2 slope:TEXCOORD1; };
            V Vert(float3 position:POSITION, half4 color:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(position);
                // Two crossing swells on the 2 m shelf grid. Displacement
                // reaches zero at the seam with the large open-ocean quads.
                float t=_Time.y;
                float2 p=o.world.xz;
                float bank=color.g*52-4;
                float strength=(1-.77*color.b)*(1-smoothstep(31,48,bank));
                float a=dot(p,float2(.32,.19))-1.48*t;
                float b=dot(p,float2(-.17,.54))-1.89*t;
                float surge=sin(.64*t+.018*p.x+.009*p.y);
                float shore=1-smoothstep(3,17,bank);
                float breakWave=sin(bank*.79+1.95*t+.48*sin(a*.4));
                o.world.y+=strength*(.135*sin(a)+.076*sin(b)+shore*(.12*surge+.104*breakWave));
                o.slope=strength*(float2(.043,.026)*cos(a)+float2(-.013,.041)*cos(b));
                o.position=TransformWorldToHClip(o.world);
                o.channel=color.rgb;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.world.xz;
                float level=8.5*i.channel.r-.5;
                float bank=i.channel.g*52-4;
                float lake=i.channel.b;
                float2 flow=float2(-.062,.039)*t;
                float2 swell=p/float2(21,8)+flow;
                half wash=LandscapeWeatherNoise(swell);
                half3 deep=lerp(half3(.005,.089,.206),half3(.012,.12,.18),lake);
                half3 shallow=lerp(half3(.029,.634,.543),half3(.065,.41,.315),lake);
                float3 ray=GetWorldSpaceNormalizeViewDir(i.world);
                float2 crests=p/float2(5.7,1.45)+flow*4+wash;
                float fade=1-smoothstep(.36,1.42,length(fwidth(crests)));
                half ripple=LandscapeWeatherNoise(crests);
                half3 water=lerp(shallow,deep,smoothstep(0,8,level+.9*wash+.38*ripple));
                float2 slope=i.slope+float2(wash-.5,ripple-.5)*float2(.15,.22)*fade;
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                float horizon=pow(1-saturate(dot(ray,normal)),6);
                water*=.83+.32*wash+.15*fade*(ripple-.5);
                water=lerp(water,half3(.25,.55,.79),horizon*.52);
                float marks=wash+fade*(ripple-.5)*.72;
                [branch] if (_Detail>0)
                {
                    half glints=LandscapeWeatherNoise(p*float2(.7,2.8)-flow*5+ripple*1.4);
                    marks+=fade*(glints-.5)*.34;
                    water+=half3(.077,.16,.19)*smoothstep(.80,.95,marks);
                    [branch] if (_Detail>1)
                    {
                        float path=pow(saturate(dot(reflect(-ray,normal),GetMainLight().direction)),32);
                        water+=smoothstep(.95-.21*path,1.06-.16*path,marks)*(.23+path*.86)*fade;
                        water*=LandscapeCloudLight(i.world,t);
                    }
                }
                // Positive distance points offshore: advancing phase carries
                // the crest towards every bank, even around a concave bay.
                float front=bank+.8*wash+.48*ripple+.27*marks;
                float phase=front*.79+1.95*t;
                float curl=smoothstep(.76,.99,sin(phase)+.21*(marks-.55));
                float foam=(1-smoothstep(.22,1.4,front-.73*sin(.64*t+wash)));
                foam=max(foam,curl*(1-smoothstep(1,13,front))*(.62+.38*ripple));
                foam*=1-.73*lake;
                return half4(lerp(water,half3(.76,.94,.97),foam),1);
            }
            ENDHLSL
        }
    }
}
