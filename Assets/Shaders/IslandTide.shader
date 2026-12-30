Shader "Chasing Horizon/Island tide"
{
    Properties
    {
        _Detail ("Water quality", Range(0,3)) = 2
        [HideInInspector] _ShoreReflection ("Planar reflection", 2D) = "black" {}
        [HideInInspector] _ReflectionWeight ("Reflection visibility", Float) = 0
        [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {}
    }
    SubShader
    {
        // Blend over the finished seabed, then give the island atmosphere
        // and motion pass the surface depth, even in translucent shallows.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+499" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite On
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "IslandNoise.hlsl"
            #include "VehicleWater.hlsl"
            TEXTURE2D(_ShoreReflection);
            CBUFFER_START(UnityPerMaterial)
                float _Detail, _ReflectionWeight;
                float4x4 _ReflectionVP;
            CBUFFER_END
            struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 channel:TEXCOORD1;
                float4 wave:TEXCOORD2; float2 outward:TEXCOORD3; };
            V Vert(float3 position:POSITION, half4 color:COLOR,float4 shelf:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(position);
                float t=_Time.y;
                float2 p=o.world.xz;
                if(color.r<.5) shelf=float4(12,200,0,0);
                float bank=shelf.y;
                float lake=color.b;
                float strength=color.g*(1-.78*lake)*(1-smoothstep(105,174,bank))*
                    (1-smoothstep(719,768,max(abs(p.x),abs(p.y))));
                // Long, oblique swell and shorter wind waves interfere in
                // groups. The second crest arrives at a different angle.
                const float2 k0=float2(.142,-.087),k1=float2(.199,-.044),k2=float2(-.113,-.292);
                float3 phase=float3(dot(p,k0),dot(p,k1),dot(p,k2))-t*float3(1.28,1.417,1.751);
                float3 height=sin(phase), tilt=cos(phase);
                float shore=1-smoothstep(4,34,bank);
                float surge=.202*sin(.213*t)+.092*sin(.349*t+1.3);
                float amplitude=strength*(1-.79*shore);
                o.world.y+=surge*(1-.91*lake)+amplitude*dot(height,float3(.37,.21,.155));
                o.wave.xy=amplitude*(k0*.37*tilt.x+k1*.21*tilt.y+k2*.155*tilt.z);
                o.wave.zw=0;
                o.outward=shelf.zw;
                [branch] if(shore>0 && strength>0)
                {
                    // Shoaling shortens the wavelength. Incoming sets slow
                    // down, steepen, and run up the beach at different times.
                    float depth=smoothstep(0,1.2,shelf.x);
                    float bendPhase=dot(p,float2(.047,-.031))+.162*t;
                    float bend=1.6*sin(bendPhase);
                    float2 bendSlope=1.6*cos(bendPhase)*float2(.047,-.031);
                    float set=.68+.32*sin(.314*t+dot(p,float2(.063,.041))+bend*.58);
                    float a=bank*.342+1.13*t+bend+dot(p,float2(-.038,.059))+.67*depth;
                    float b=bank*.566+1.58*t+dot(p,float2(.107,.023))-.58*bend;
                    float sa=sin(a),sb=sin(b);
                    float runup=smoothstep(-5,5,bank);
                    float breaker=strength*shore*(.24+.76*runup);
                    float primary=sa+.21*(sa*sa-.5);
                    o.world.y+=breaker*(.435*set*primary+.144*sb);
                    o.wave.xy+=breaker*((.342*shelf.zw+float2(-.038,.059)+bendSlope)*.435*set*cos(a)*(1+.42*sa)
                        +(.566*shelf.zw+float2(.107,.023)-.58*bendSlope)*.144*cos(b));
                    o.wave.z=sa*set+.38*sb;
                    o.wave.w=shore*strength;
                }
                o.world.y+=WaterDisplacement(p);
                o.position=TransformWorldToHClip(o.world);
                o.channel=float3(shelf.xy,lake);
                return o;
            }
            // A jittered air pocket with a bright meniscus. Limit radius and
            // jitter together so the ring always ends inside its own cell.
            float2 AirPocket(float2 uv,float pixel)
            {
                float2 id=floor(uv);
                float3 h=frac(id.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yzx+33.33);
                h=frac((h.xxy+h.yzz)*h.zyx);
                float radius=.055+.265*h.z*h.z;
                float d=length(frac(uv)-.5+(h.xy-.5)*.24)-radius;
                float aa=.014+min(.13,pixel*.55);
                float cavity=1-smoothstep(-aa,aa,d);
                float ring=1-smoothstep(.012,.046+aa,abs(d));
                return float2(cavity,ring)*(1-smoothstep(.13,.48,pixel));
            }
            // Retain a narrow line of bubbles in the swash. Offshore, the
            // foam breaks into pockets that travel with the incoming crests.
            float ShoreFoam(V i,float level,float wash,float ripple,float footprint,float depthAA)
            {
                float t=_Time.y;
                float bank=i.channel.g;
                float2 drift=i.world.xz+i.outward*(.62*sin(.93*t+bank*.43)+.44*i.wave.z);
                float2 q=float2(.8*drift.x+.6*drift.y,.8*drift.y-.6*drift.x);
                float2 curl=float2(IslandNoise(q*.84+t*.12),IslandNoise(drift*1.16-t*.16))-.5;
                float2 patch=q+curl*.48;
                float lobe=IslandNoise(patch*1.73+wash+t*float2(.14,-.19));
                float lace=lerp(IslandNoise(patch*4.15+lobe*.83-t*.28),.5,smoothstep(.08,.28,footprint));
                float fine=1-smoothstep(.025,.12,footprint);
                float grain=.5;
                float2 pockets=0;
                [branch] if(_Detail>0 && fine>0)
                {
                    float2 warped=drift+curl*.23+.043*float2(lace,lobe);
                    grain=lerp(.5,IslandNoise(warped*16.7+t*.35),fine);
                    pockets=AirPocket(warped*5.8+float2(-.35,.21)*t,footprint*5.8);
                    pockets+=AirPocket(patch*14.3+grain*.17-t*.41,footprint*14.3)*.67;
                }
                float froth=.35*lobe+.34*lace+.31*grain;
                float aa=.038+min(.14,footprint*1.85);
                float holes=smoothstep(.46-aa,.46+aa,froth);
                float bubbles=smoothstep(.65-aa,.65+aa,grain+.24*(lace-.5));
                float front=level+.13*(lobe-.5)+.064*(lace-.5)+.046*(ripple-.5);
                float lip=1-smoothstep(.018,.135+depthAA,front);
                float trail=1-smoothstep(.08,.58+depthAA,front);
                float edge=lip*(.39+.61*holes)+trail*(.17*holes+.48*bubbles);
                float ridge=i.wave.z+.48*(froth-.5)+.22*(ripple-.5);
                float crest=smoothstep(.53,.81,ridge)*smoothstep(.15,2,bank);
                float white=crest*(.08+.86*holes+.35*bubbles);
                float exposure=smoothstep(.03,.70,i.wave.w);
                float foam=max(edge*lerp(.51,1,exposure),white*exposure);
                foam*=1-.87*saturate(pockets.x);
                foam+=pockets.y*.68*max(trail,crest*exposure);
                return saturate(foam)*(1-smoothstep(14,32,bank))*(1-smoothstep(.12,.72,footprint));
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.world.xz;
                float level=i.channel.r+i.world.y;
                float bank=i.channel.g;
                float lake=i.channel.b;
                float range=distance(i.world,_WorldSpaceCameraPos);
                float footprint=max(length(ddx(p)),length(ddy(p)));
                float depthAA=min(.1,fwidth(level));
                const half3 ocean=half3(.012,.12,.255);
                [branch] if(range>=610 && lake==0 && bank>=32) return half4(ocean,1);
                float2 flow=float2(-.062,.039)*t;
                float2 swell=p/float2(21,8)+flow;
                half wash=IslandNoise(swell);
                half3 deep=lerp(half3(.003,.061,.154),half3(.007,.091,.116),lake);
                half3 shallow=lerp(half3(.009,.51,.47),half3(.032,.33,.235),lake);
                float3 ray=GetWorldSpaceNormalizeViewDir(i.world);
                float2 crests=float2(.21*p.x-.14*p.y,.18*p.x+.64*p.y)+flow*4+wash;
                float fade=1-smoothstep(.42,1.42,footprint);
                half ripple=lerp(.5,IslandNoise(crests),fade);
                float2 slope=i.wave.xy+float2(wash-.5,ripple-.5)*float2(.105,.17)*fade;
                float2 ripples=0;
                [branch] if(_Detail>0 && footprint<.38)
                {
                    float2 wind=float2(.84*p.x-.54*p.y,.54*p.x+.84*p.y);
                    wind+=float2(wash,ripple)*.81;
                    ripples=float2(IslandNoise(wind*float2(1.4,3.74)+flow*6+ripple),
                        IslandNoise(p*float2(3.16,1.18)-flow*4+wash+ripple))-.5;
                    ripples*=1-smoothstep(.075,.38,footprint);
                    slope+=ripples*.132;
                    [branch] if(_Detail>1 && footprint<.13)
                    {
                        float2 capillary=float2(IslandNoise(wind*float2(3.7,12.4)+flow*12+2*ripples),
                            IslandNoise(p*float2(10.2,4.8)-flow*10+ripples.yx))-.5;
                        slope+=capillary*.067*(1-smoothstep(.026,.13,footprint));
                    }
                }
                float4 interaction=VehicleWaves(p,ripple,footprint);
                slope+=interaction.xy;
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                Light sun=GetMainLight();
                float3 reflected=reflect(-ray,normal);
                float facing=saturate(dot(normal,sun.direction));
                float fresnel=.033+.77*pow(1-saturate(dot(ray,normal)),5);
                half3 reflection=lerp(half3(.12,.35,.56),half3(.06,.19,.42),saturate(reflected.y));
                [branch] if(_ReflectionWeight>0 && range<120)
                {
                    float4 clipPos=mul(_ReflectionVP,float4(i.world,1));
                    float2 uv=clipPos.xy/max(.001,clipPos.w)*.5+.5;
                    float2 tilt=mul((float3x3)UNITY_MATRIX_V,float3(slope.x,0,slope.y)).xy;
                    uv+=float2(tilt.x,dot(slope,ray.xz))*float2(.057,.094);
                    float2 edge=min(uv,1-uv);
                    float weight=_ReflectionWeight*smoothstep(0,.04,min(edge.x,edge.y))*(1-smoothstep(72,120,range));
                    half3 planar=SAMPLE_TEXTURE2D_LOD(_ShoreReflection,sampler_LinearClamp,uv,0).rgb;
                    reflection=lerp(reflection,min(planar,2.5)*half3(.77,.91,.97),weight);
                }
                float depth=max(0,level);
                float tint=smoothstep(.15,6.7,depth+.64*(wash-.5)+.36*(ripple-.5));
                half3 water=lerp(shallow,deep,tint);
                water*=(.58+.62*facing)*(.8+.4*wash+.23*(ripple-.5)+.19*ripples.x);
                water+=half3(.04,.17,.15)*smoothstep(.21,.78,i.world.y)*fade;
                float cloud=_Detail>1 ? LandscapeCloudLight(i.world,t) : 1;
                water*=cloud;
                float spec=saturate(dot(reflected,sun.direction));
                half3 glint=sun.color*cloud*(.065*pow(spec,52)+1.36*pow(spec,720))*fade;
                float foam=0;
                [branch] if(bank<32)
                    foam=ShoreFoam(i,level,wash,ripple,footprint,depthAA);
                foam=max(foam,interaction.z);
                water=lerp(water,half3(.38,.84,.91),interaction.w*.72);
                // Premultiply scattering only. Reflection and foam stay bright
                // even when most of the seabed is visible through the surface.
                float path=depth/max(.32,abs(ray.y));
                float opacity=1-exp2(-1.18*path);
                opacity=lerp(opacity,1,smoothstep(1.2,1.65,depth));
                // The sandy shelf drops away 12 m offshore. Fade transmission
                // before an oblique sightline can miss the seabed entirely.
                float bedBank=bank-path*dot(i.outward,ray.xz);
                opacity=lerp(opacity,1,smoothstep(7,13,bedBank+wash-.5));
                float contact=smoothstep(0,.055+depthAA,depth);
                float alpha=lerp(opacity,1,fresnel);
                half3 color=lerp(water*opacity,reflection,fresnel)+glint;
                color=lerp(color,half3(.88,.98,1)*cloud,foam)*contact;
                alpha=lerp(alpha,1,foam)*contact;
                float farWater=smoothstep(110,610,range)*(1-lake);
                return half4(lerp(color,ocean,farWater),lerp(alpha,1,farWater));
            }
            ENDHLSL
        }
    }
}
