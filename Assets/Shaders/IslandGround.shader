Shader "Chasing Horizon/Island ground"
{
    Properties
    {
        _MeadowMap ("Turf", 2D) = "gray" {}
        [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {}
        _DirtMap ("Gravel", 2D) = "gray" {}
        _TerrainTiling ("Terrain texture repeats per metre", Float) = .2
        _ShadowTint ("Cool shadow pigment", Color) = (.78,.86,.95,1)
        _RockRelief ("Rock slope XY, mineral tone B", 2D) = "gray" {}
        _Outcrop ("Solid rock", Float) = 0
        _Verge ("Road shoulder", Float) = 0
        [HideInInspector] _GroundLight ("Indirect light", 2D) = "black" {}
        [HideInInspector] _LightScale ("Light scale", Float) = 0
        _Soil ("Ground normals, occlusion and road clearance", 2D) = "white" {}
        [HideInInspector] _TideShelf ("Depth, bank, exposure and lake", 2D) = "black" {}
        _SoilUV ("Ground scale and offset", Vector) = (1,.5,0,0)
        _Detail ("Quality", Range(0,3)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            TEXTURE2D(_MeadowMap); SAMPLER(sampler_MeadowMap);
            TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
            TEXTURE2D(_RockRelief); SAMPLER(sampler_RockRelief);
            TEXTURE2D(_Soil); SAMPLER(sampler_Soil);
            TEXTURE2D(_TideShelf);
            CBUFFER_START(UnityPerMaterial)
                float _Detail, _TerrainTiling, _Outcrop, _Verge, _LightScale;
                float4 _SoilUV;
                half4 _ShadowTint;
            CBUFFER_END
            #include "IslandMeadow.hlsl"
            #include "IslandLight.hlsl"
            #include "IslandWaves.hlsl"
            #include "VehicleWater.hlsl"
            struct V { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 mask:COLOR; };
            V Vert(float3 p:POSITION, float3 n:NORMAL, half4 c:COLOR)
            {
                V o;
                o.ws=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);
                o.mask=c;
                return o;
            }
            // The relief map holds a surface gradient and the value of the
            // exposed rock. Project along the actual face rather than down
            // from the sky, including the upper planes of loose boulders.
            half3 Rock(float3 ws, float3 dx, float3 dy, inout half3 normal, inout half exposed)
            {
                float scale=lerp(.038,.195,_Outcrop);
                float3 p=ws*scale;
                dx*=scale; dy*=scale;
                // Tilt the beds together, including where a face turns a corner.
                const float3 dip=float3(.16,1.24,-.12);
                p.y=dot(p,dip);
                dx.y=dot(dx,dip);
                dy.y=dot(dy,dip);
                half3 w=normal*normal;
                w*=w;
                w/=max(.001,w.x+w.y+w.z);
                half3 a=PaintedSample(TEXTURE2D_ARGS(_RockRelief,sampler_RockRelief),p.zy,dx.zy,dy.zy).rgb;
                half3 b=PaintedSample(TEXTURE2D_ARGS(_RockRelief,sampler_RockRelief),p.xz+.36,dx.xz,dy.xz).rgb;
                half3 c=PaintedSample(TEXTURE2D_ARGS(_RockRelief,sampler_RockRelief),p.xy+.71,dx.xy,dy.xy).rgb;
                half tone=dot(w,half3(a.b,b.b,c.b));
                half3 g=half3(0,a.g-.5,a.r-.5)*w.x+half3(b.r-.5,0,b.g-.5)*w.y+
                    half3(c.r-.5,c.g-.5,0)*w.z;
                if(_Detail>0)
                {
                    const float2x3 grain=float2x3(2.76,.31,1.64,-.49,3.82,.65);
                    half fine=SAMPLE_TEXTURE2D_GRAD(_RockRelief,sampler_RockRelief,
                        mul(grain,p),mul(grain,dx),mul(grain,dy)).b;
                    tone+=.46*(fine-.48);
                }
                // Let small shelves of grass reach into the cracks. Fully
                // exposed rock and unbroken meadow stay unchanged.
                exposed=smoothstep(.26,.74,exposed+1.54*(tone-.47)*4*exposed*(1-exposed));
                g+=g.y*float3(.16,.24,-.12);
                normal=normalize(normal+(g-normal*dot(g,normal))*1.13*exposed);
                half weathering=IslandNoise(float2(p.x+.72*p.z,p.y*2.3)+13);
                half warm=smoothstep(.26,.88,normal.y+tone*.48-.2+.47*(weathering-.5));
                half3 mineral=lerp(half3(.075,.093,.129),half3(.31,.27,.205),warm);
                return mineral*clamp(.13+1.84*tone,.32,1.81);
            }
            // Focused sunlight on the seabed. Move neighbouring cell centres
            // independently; the gap between the two nearest defines a filament.
            float Caustics(float3 ws, float3 sun, float footprint)
            {
                float t=_Time.y;
                float2 p=(ws.xz-ws.y*sun.xz*.68)*1.07;
                p+=.24*sin(p.yx*2.37+t*float2(.73,-.61))+
                    .11*sin(float2(p.x+p.y,p.y-p.x)*3.4-t*.82);
                float2 cell=floor(p), local=frac(p);
                float first=10, second=10;
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 offset=float2(x,y);
                    float2 id=cell+offset;
                    float3 h=frac(id.xyx*float3(.1031,.1030,.0973));
                    h+=dot(h,h.yzx+33.33);
                    float2 phase=frac((h.xx+h.yz)*h.zy)*6.283;
                    float2 delta=offset+.5+.33*sin(phase+t*float2(.87,.63))-local;
                    float d=dot(delta,delta);
                    second=min(second,max(first,d));
                    first=min(first,d);
                }
                float gap=sqrt(second)-sqrt(first);
                float width=.073+footprint;
                float focus=1-smoothstep(0,width,gap);
                return focus*(.073/width)+.24*(1-smoothstep(0,.24,gap));
            }
            half4 Frag(V i):SV_Target
            {
                half3 n=normalize(i.n);
                float3 dx=ddx(i.ws),dy=ddy(i.ws);
                half3 pigment=0;
                half stone=_Outcrop,beach=0;
                half shade=i.mask.b*(1-_Outcrop);
                if(_Outcrop<.5)
                {
                    float brush;
                    float coverage=i.mask.a;
                    float outside=i.mask.a*1.58;
                    half variation=i.mask.r;
                    // Perspective interpolation can round a solid 255 mask
                    // just below one. Keep those pixels out of the verge path.
                    if(_Verge>.5 || coverage<254.5/255.0)
                    {
                        float4 soil=SAMPLE_TEXTURE2D_LOD(_Soil,sampler_Soil,i.ws.xz*_SoilUV.x+_SoilUV.y,0);
                        float gap=soil.a*10-4;
                        float patch=MeadowNoise(i.ws.xz*.47)+.46*MeadowNoise(i.ws.xz*2.72)-.73;
                        float weight=_Verge>.5 ? smoothstep(.02,.78,outside) : 1-smoothstep(2.1,3.15,gap);
                        coverage=smoothstep(.1,2.94,gap+.78*patch);
                        if(_Verge>.5) coverage*=weight;
                        shade=lerp(shade,soil.b,weight);
                        float2 slope=soil.rg*2-1;
                        n=normalize(lerp(n,float3(slope.x,sqrt(saturate(1-dot(slope,slope))),slope.y),weight));
                        variation=lerp(variation,.5,weight);
                    }
                    brush=MeadowNoise((i.ws.xz+float2(.27,.63)*i.ws.y)*.12+17);
                    float cut=1-n.y+.13*(brush-.5)+.10*(variation-.5);
                    stone=smoothstep(.113,.265,cut);
                    beach=smoothstep(.12,.84,i.mask.g+(brush-.5)*.21);
                    [branch] if(stone<1 && beach<1)
                    {
                        pigment=PaintedMeadow(i.ws,coverage,shade*.46,brush,dx.xz,dy.xz);
                        if(_Verge>.5) pigment=RoadFringe(i.ws,outside,pigment,i.mask.r);
                        pigment*=lerp(1,half3(.64,.71,.67),smoothstep(.11,.20,cut));
                    }
                }
                [branch] if(stone>0)
                {
                    float3 face=SafeNormalize(cross(dy,dx));
                    half3 baseNormal=n;
                    n=normalize(lerp(n,face*sign(dot(face,n)),.24*stone));
                    half3 slate=Rock(i.ws,dx,dy,n,stone);
                    n=normalize(lerp(baseNormal,n,stone));
                    pigment=lerp(pigment,slate*(1-.42*shade),stone);
                }
                [branch] if(beach>0)
                {
                    half grit=SAMPLE_TEXTURE2D_GRAD(_DirtMap,sampler_DirtMap,i.ws.xz*.213,dx.xz*.213,dy.xz*.213).g;
                    half3 sand=lerp(half3(.36,.265,.156),half3(.96,.743,.394),smoothstep(.12,.9,i.ws.y));
                    pigment=lerp(pigment,sand*(.64+grit*1.04),beach);
                }
                Light sun=GetMainLight();
                half shadow=1;
                half fade=GetMainLightShadowFade(i.ws);
                [branch] if(fade<1) shadow=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)),1,fade);
                half key=saturate(dot(sun.direction,n));
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos));
                half4 bounce=GroundLight(i.ws,n,sun);
                half3 fill=IslandFill(n,bounce)*ao.indirectAmbientOcclusion;
                half3 light=fill+sun.color*MeadowKey(key)*shadow*ao.directAmbientOcclusion;
                light*=lerp(_ShadowTint.rgb,half3(1,1,1),saturate(key*shadow+.24));
                light*=MeadowSunlight(i.ws);
                half3 cliffLight=fill+sun.color*.36*shadow*ao.directAmbientOcclusion*(.54*key+.46*smoothstep(.22,.52,key));
                light=lerp(light,cliffLight*LandscapeCloudLight(i.ws,_Time.y),max(stone,beach));
                float footprint=max(length(dx),length(dy));
                [branch] if(_Detail>0 && i.ws.y<1 && i.ws.y>-2.8 && footprint<.24 && shadow>0)
                {
                    float4 shelf=SAMPLE_TEXTURE2D_LOD(_TideShelf,sampler_LinearClamp,i.ws.xz*_SoilUV.x+_SoilUV.y,0);
                    float4 wave;
                    float elevation;
                    float surface=IslandWaveHeight(i.ws.xz,float4(shelf.r*4-2,shelf.g*64-16,0,0),
                        shelf.b,shelf.a,_Time.y,wave,elevation)+WaterDisplacement(i.ws.xz);
                    float depth=surface-i.ws.y;
                    // Leave a dark contact strip to cover the difference between
                    // a continuous wave and the rendered triangles at its foot.
                    [branch] if(depth>.12 && depth<2)
                    {
                        float focus=smoothstep(.12,.44,depth)*(1-smoothstep(1.2,2,depth))*
                            (1-smoothstep(.07,.24,footprint));
                        light+=half3(.72,1.45,1.57)*sun.color*key*shadow*focus*
                            Caustics(i.ws,sun.direction,footprint);
                    }
                }
                return half4(pigment*light,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
