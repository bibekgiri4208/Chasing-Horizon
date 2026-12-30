Shader "Chasing Horizon/Island tide"
{
    Properties
    {
        _Detail ("Water quality", Range(0,3)) = 2
        [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {}
    }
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
            #include "IslandNoise.hlsl"
            #include "VehicleWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Detail;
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
                float amplitude=strength*(1-.94*shore);
                o.world.y+=surge*(1-.91*lake)+amplitude*dot(height,float3(.37,.21,.155));
                o.wave.xy=amplitude*(k0*.37*tilt.x+k1*.21*tilt.y+k2*.155*tilt.z);
                o.wave.zw=0;
                o.outward=shelf.zw;
                [branch] if(shore>0 && strength>0)
                {
                    // Shoaling shortens the wavelength. Incoming sets slow
                    // down, steepen, and run up the beach at different times.
                    float depth=saturate(shelf.x*.86);
                    float bend=1.6*sin(dot(p,float2(.047,-.031))+.162*t);
                    float set=.68+.32*sin(.314*t+dot(p,float2(.063,.041))+bend*.58);
                    float a=bank*.372+1.31*t+bend+dot(p,float2(-.038,.059))+.67*depth;
                    float b=bank*.627+1.823*t+dot(p,float2(.107,.023))-.58*bend;
                    float sa=sin(a),sb=sin(b);
                    float runup=smoothstep(-5,5,bank);
                    float breaker=strength*shore*(.24+.76*runup);
                    float primary=sa+.36*(sa*sa-.5);
                    o.world.y+=breaker*(.435*set*primary+.144*sb);
                    o.wave.xy+=breaker*((.372*shelf.zw+float2(-.038,.059))*.435*set*cos(a)*(1+.72*sa)
                        +(.627*shelf.zw+float2(.107,.023))*.144*cos(b));
                    o.wave.z=sa*set+.38*sb;
                    o.wave.w=shore*strength;
                }
                o.world.y+=WaterDisplacement(p);
                o.position=TransformWorldToHClip(o.world);
                o.channel=float3(shelf.xy,lake);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.world.xz;
                float level=i.channel.r+i.world.y;
                float bank=i.channel.g;
                float lake=i.channel.b;
                float range=distance(i.world,_WorldSpaceCameraPos);
                const half3 ocean=half3(.023,.155,.32);
                [branch] if(range>=610 && lake==0 && bank>=32) return half4(ocean,1);
                float2 flow=float2(-.062,.039)*t;
                float2 swell=p/float2(21,8)+flow;
                half wash=IslandNoise(swell);
                half3 deep=lerp(half3(.005,.089,.206),half3(.012,.12,.18),lake);
                half3 shallow=lerp(half3(.029,.634,.543),half3(.065,.41,.315),lake);
                float3 ray=GetWorldSpaceNormalizeViewDir(i.world);
                float2 crests=float2(.21*p.x-.14*p.y,.18*p.x+.64*p.y)+flow*4+wash;
                float fade=1-smoothstep(.36,1.42,length(fwidth(crests)));
                half ripple=IslandNoise(crests);
                half3 water=lerp(shallow,deep,smoothstep(0,8,level+.9*wash+.38*ripple));
                float2 slope=i.wave.xy+float2(wash-.5,ripple-.5)*float2(.15,.22)*fade;
                float4 interaction=VehicleWaves(p,ripple);
                slope+=interaction.xy;
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                float horizon=pow(1-saturate(dot(ray,normal)),6);
                float facing=dot(normal,GetMainLight().direction);
                water*=(.62+.52*facing)*(.83+.32*wash+.15*fade*(ripple-.5));
                water=lerp(water,half3(.105,.365,.64),horizon*.62);
                water+=half3(.07,.20,.19)*smoothstep(.27,.77,i.world.y)*fade;
                float marks=wash+fade*(ripple-.5)*.72;
                [branch] if (_Detail>0)
                {
                    half glints=IslandNoise(p*float2(.7,2.8)-flow*5+ripple*1.4);
                    marks+=fade*(glints-.5)*.34;
                    water+=half3(.077,.16,.19)*smoothstep(.80,.95,marks);
                    [branch] if (_Detail>1)
                    {
                        float path=pow(saturate(dot(reflect(-ray,normal),GetMainLight().direction)),32);
                        water+=smoothstep(.95-.21*path,1.06-.16*path,marks)*(.23+path*.86)*fade;
                        water*=LandscapeCloudLight(i.world,t);
                    }
                }
                float foam=0;
                [branch] if(bank<32)
                {
                    // Residual foam stretches back out with the undertow.
                    // Advect only the texture, keeping the crest on the mesh.
                    float2 drift=p+i.outward*(.74*sin(.93*t+bank*.43)+.53*i.wave.z);
                    float lace=IslandNoise(drift*1.38+flow*2.6+wash*1.9);
                    float holes=IslandNoise(drift*.58-flow*3+lace*.56);
                    float bubbles=lerp(.48,.61*lace+.39*holes,fade);
                    float front=level+.094*(holes-.5)+.065*(ripple-.5);
                    float lip=1-smoothstep(.01,.108+.15*holes,front);
                    float edge=lip*(.24+.73*smoothstep(.28,.66,bubbles));
                    float curl=smoothstep(.32,.93,i.wave.z+.87*(marks-.5)+.53*(bubbles-.5));
                    float froth=smoothstep(.31,.7,bubbles+.25*i.wave.z);
                    float trail=(1-smoothstep(.035,.62,front))*froth*.49;
                    foam=max(edge+trail,curl*(.23+.76*froth)*smoothstep(-.1,1.7,bank));
                    foam=saturate(foam)*i.wave.w*(1-smoothstep(14,32,bank));
                    float film=1-smoothstep(0,.245,level);
                    water=lerp(water,half3(.325,.308,.233)*(.81+.36*holes),film*(1-.6*lake));
                }
                // Remove subpixel glints offshore; air scattering is applied
                // once, at the same depth as the feet of the distant cliffs.
                float farWater=smoothstep(110,610,range);
                water=lerp(water,ocean,farWater*(1-lake));
                water=lerp(water,half3(.38,.84,.91),interaction.w*.72);
                return half4(lerp(water,half3(.76,.94,.97),max(foam,interaction.z)),1);
            }
            ENDHLSL
        }
    }
}
