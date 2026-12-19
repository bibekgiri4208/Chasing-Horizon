Shader "Chasing Horizon/Alpine Toon Water"
{
    Properties
    {
        _ShallowColor ("Turquoise shallows", Color) = (.19,.72,.67,1)
        _DeepColor ("Blue depths", Color) = (.045,.43,.51,1)
        _FoamColor ("Shoreline foam", Color) = (.96,1,.98,1)
        _DepthRange ("Depth colour range (metres)", Float) = 4.5
        _FoamWidth ("Foam intersection depth", Float) = .65
        _FoamBankWidth ("Shore foam reach (metres)", Range(.1,4)) = 1.6
        _FoamSpeed ("Shore foam movement", Range(0,3)) = 1
        _FoamBreakup ("Shore foam gaps", Range(0,1)) = .55
        _RippleSpeed ("Animation multiplier", Float) = 1
        _FlowSpeed ("Downstream metres per second", Float) = 1.8
        _WaveHeight ("River wave height", Range(0,.15)) = .07
        [HideInInspector] _WaterTimeOverride ("Diagnostic time (-1 uses game time)", Float) = -1
        [HideInInspector] _DistantWater ("Distant river continuation", Float) = 0
        [HideInInspector] _LakeSurface ("Scene-local open lake", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Painted Alpine Water"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D_X_FLOAT(_AlpineWaterSceneDepth);
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor;
                float _DepthRange, _FoamWidth, _RippleSpeed, _FlowSpeed, _WaveHeight, _DistantWater;
                float _FoamBankWidth, _FoamSpeed, _FoamBreakup;
                float _WaterTimeOverride;
                float _LakeSurface;
            CBUFFER_END
            float4 _AlpineWaterBounds;
            float4 _AlpineOpenWaterHaze, _AlpineOpenWaterMist;
            half4 _AlpineOpenWaterAirColor;
            struct A { float3 position:POSITION; float2 uv:TEXCOORD0; float2 stream:TEXCOORD1; half4 color:COLOR; };
            struct V { float4 position:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half depth:TEXCOORD2; float3 flow:TEXCOORD3; float2 stream:TEXCOORD4; };
            float WaterTime() { return _WaterTimeOverride>=0 ? _WaterTimeOverride : _Time.y; }
            V Vert(A i)
            {
                V o;
                o.ws=TransformObjectToWorld(i.position);
                float river=i.color.a;
                float2 flow=normalize(i.color.gb*2-1+float2(.0001,0));
                float animationTime=WaterTime()*_RippleSpeed;
                float travel=animationTime*_FlowSpeed*lerp(.08,1,river);
                float along=i.stream.x-travel;
                float wave=sin(along*1.1+sin(i.stream.y*.65)*.7)*.58+
                    sin(along*.63+i.stream.y*.91)*.27+
                    sin(i.stream.y*.48-animationTime*.8)*.15;
                // Shared logical UVs and baked depth make displacement identical
                // at tile joins and zero at the true terrain/water intersection.
                o.ws.y+=wave*_WaveHeight*lerp(.35,1,river)*saturate(i.color.r*8/.8);
                o.ws.y+=sin(animationTime*.23+i.stream.x*.06)*_WaveHeight*.35*saturate(i.color.r*8/.5);
                o.position=TransformWorldToHClip(o.ws);
                o.uv=i.uv; o.depth=i.color.r*8;
                o.flow=float3(flow,river);
                o.stream=i.stream;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p)
            {
                float2 c=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),
                    lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            float LakeAirIntegral(float y,float dy,float distance,float height)
            {
                height=max(1,height);
                if(abs(dy)<.0001)return distance*exp(-max(y,0)/height);
                float endY=y+dy*distance;
                if(y<0&&endY<0)return distance;
                float below=0;
                if(y<0||endY<0)below=(y<0?-y:-endY)/abs(dy);
                return below+height*(exp(-max(y,0)/height)-exp(-max(endY,0)/height))/dy;
            }
            half4 Frag(V i):SV_Target
            {
                float inside=min(min(i.ws.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-i.ws.x),
                    min(i.ws.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-i.ws.z));
                // Exactly one water layer per pixel. Coarse continuation never
                // stacks transparent colour over a detailed streamed water tile.
                clip(_DistantWater>.5 ? -inside : inside);
                float2 screenUV=GetNormalizedScreenSpaceUV(i.position);
                float raw=SAMPLE_TEXTURE2D_X(_AlpineWaterSceneDepth,sampler_PointClamp,screenUV).r;
                float device=raw;
                #if !UNITY_REVERSED_Z
                    device=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 bed=ComputeWorldSpacePosition(screenUV,device,UNITY_MATRIX_I_VP);
                // Opaque-depth intersections create foam around actual rocks as
                // well as banks. Vertex depth is a cheap no-depth fallback.
                float depth=max(0,i.ws.y-bed.y);
                float eyeDepth=LinearEyeDepth(raw,_ZBufferParams);
                if(eyeDepth>_ProjectionParams.z*.99) depth=max(i.depth,.1);
                // Orthographic editor previews do not enqueue valley air.
                if(unity_OrthoParams.w>.5) depth=i.depth;
                depth=min(depth,20);
                float river=i.flow.z;
                float time=WaterTime()*_RippleSpeed*lerp(.08,1,river);
                float2 flow=normalize(i.flow.xy);
                float2 across=float2(-flow.y,flow.x);
                // Every surface pattern uses the same downstream world-space
                // advection. Rivers travel 1.8 m/s; lakes move at eight percent.
                // UV1 is longitudinal river distance / centreline-relative
                // cross-stream distance. Projecting absolute world UVs onto a
                // changing flow vector sheared/stalled patterns on long rivers.
                float2 stream=i.stream-float2(time*_FlowSpeed,0);
                float drift=noise(stream*.36+float2(sin(time*.6),cos(time*.43))*.17);
                float ripple=sin(stream.x*1.65+stream.y*2.1+drift*3);
                float depthBlend=smoothstep(0,max(.1,_DepthRange),depth);
                half3 color=lerp(_ShallowColor.rgb,_DeepColor.rgb,depthBlend);
                // Broad turquoise shapes rather than a fine, high-contrast
                // caustic web that aliases when viewed from the moving car.
                color*=.95+drift*.08+ripple*.016;
                float washField=noise(stream*float2(.22,.48)+drift*.6);
                float washAA=max(fwidth(washField),.035);
                float lightWash=smoothstep(.57-washAA,.70+washAA,washField);
                color+=half3(.13,.24,.18)*lightWash*.22*exp(-depth*.24);
                // Two coherent travelling ripple slopes add restrained glints
                // and Fresnel colour, without a reflection/render-texture pass.
                float surfaceScale=lerp(1,.22,_LakeSurface);
                float2 swell=stream*surfaceScale;
                float u=swell.x*1.4+sin(swell.y*.8)*.9;
                float v=swell.y*1.6+swell.x*.2;
                float du=cos(u)*1.4+cos(v)*.12;
                float dv=cos(u)*cos(swell.y*.8)*.72+cos(v)*.96;
                if (_LakeSurface>.5)
                {
                    float filter=1-smoothstep(.25,1.4,max(length(ddx(swell)),length(ddy(swell))));
                    du*=filter; dv*=filter;
                }
                float3 n=normalize(float3(-(flow.x*du+across.x*dv)*.055,1,
                    -(flow.y*du+across.y*dv)*.055));
                float3 view=normalize(_WorldSpaceCameraPos-i.ws);
                float fresnel=pow(1-saturate(dot(n,view)),4);
                color=lerp(color,half3(.24,.63,.71),fresnel*.16);
                Light sun=GetMainLight();
                float highlight=dot(reflect(-view,n),sun.direction);
                float highlightAA=max(fwidth(highlight),.001);
                float glint=smoothstep(.987-highlightAA,.998+highlightAA,highlight);
                color+=half3(.65,.85,.79)*glint*.10;
                if (_LakeSurface>.5)
                {
                    // An open lake needs readable reflection and wind at
                    // hundreds of metres, not the river's matte shallow wash.
                    depth=max(depth,i.depth);
                    depthBlend=smoothstep(0,8,depth);
                    half3 waterBody=lerp(half3(.03,.31,.31),half3(.012,.11,.23),depthBlend);
                    float painted=noise(stream*.011+17);
                    waterBody*=lerp(.91,1.07,smoothstep(.43,.53,painted));
                    float3 reflected=reflect(-view,n);
                    half3 sky=lerp(half3(.06,.16,.29),half3(.035,.12,.28),
                        saturate(reflected.y*1.7));
                    float reflection=.16+fresnel*.32;
                    color=lerp(waterBody,sky,reflection);
                    // Metre-scale wind bands remain legible from the road.
                    float2 windUV=stream*float2(.025,.18)+float2(-WaterTime()*.008,WaterTime()*.02);
                    float wind=noise(windUV+noise(stream*.011)*1.7);
                    float footprint=max(length(ddx(windUV)),length(ddy(windUV)));
                    float windFade=1-smoothstep(.4,1.5,footprint);
                    float streak=smoothstep(.56,.77,wind);
                    color+=half3(.025,.065,.085)*streak*windFade;
                    // Sparse, tapered brush-like crests, never a repeated grid.
                    float2 q=stream/float2(23,7);
                    float2 cell=floor(q),local=frac(q)-.5;
                    local-=float2(hash(cell+17),hash(cell+39))*.24-.12;
                    float width=lerp(.10,.26,hash(cell+51));
                    float aa=max(fwidth(q.y),.002);
                    float stroke=1-smoothstep(.012-aa,.012+aa,abs(local.y+sin(local.x*10)*.02));
                    stroke*=1-smoothstep(width*.7,width,abs(local.x));
                    stroke*=step(.78,hash(cell))*(1-smoothstep(.13,.4,aa));
                    color=lerp(color,half3(.20,.46,.52),stroke*.55);
                    color+=half3(.85,.74,.46)*glint*.23;
                }
                // Advect ALONG the bank, but evolve the domain separately too.
                // Translation alone gives a moving texture with frozen shapes.
                // Lake foam has its own visible, slower drift, not river speed.
                float foamTime=WaterTime()*_RippleSpeed*_FoamSpeed;
                float2 foamUV=i.stream-float2(foamTime*_FlowSpeed*lerp(.28,1,river),0);
                float2 curl=float2(
                    noise(foamUV*.31+float2(foamTime*.17,13)),
                    noise(foamUV*.37+float2(29,-foamTime*.13)))-.5;
                float2 foamDomain=foamUV*float2(.75,1.1)+curl*.85;
                float lobes=noise(foamDomain+float2(17,3));
                float breakup=noise(foamDomain*1.85+float2(-foamTime*.24,foamTime*.19)+41);
                float surge=.5+.5*sin(foamTime*1.7+foamUV.x*.85+lobes*4);
                // Convert the requested metre reach to local depth. This keeps
                // a shallow beach from becoming a huge, stationary white apron.
                float bankSlope=length(float2(ddx(depth),ddy(depth)))/
                    max(length(float2(length(ddx(i.ws)),length(ddy(i.ws)))),.0001);
                float reach=min(max(.01,_FoamWidth),max(.025,bankSlope*_FoamBankWidth));
                reach*=.48+lobes*.85+surge*.32;
                // A grazing/distant depth derivative can span the whole
                // stream. It must not turn deep centre water into shore foam.
                float depthAA=min(max(fwidth(depth),.008),max(.008,reach*.4));
                float shoreMask=1-smoothstep(reach-depthAA,reach+depthAA,depth);
                float offshore=saturate(depth/max(reach,.01));
                // Moving holes open toward the water, leaving an irregular
                // bright bank contact rather than a rigid white contour line.
                float holesField=breakup+offshore*.34;
                float holesAA=max(fwidth(holesField),.025);
                float holes=smoothstep(.80-_FoamBreakup*.35-holesAA,
                    .80-_FoamBreakup*.35+holesAA,holesField);
                float foam=shoreMask*(1-holes*smoothstep(.12,.65,offshore));
                float waterFootprint=max(length(ddx(i.ws)),length(ddy(i.ws)));
                float shoreResolution=1-smoothstep(max(.1,_FoamBankWidth),max(.2,_FoamBankWidth*4),waterFootprint);
                foam*=lerp(.2,1,shoreResolution);
                // Loose foam rafts drift, stretch, shrink and disappear. Their
                // silhouettes change continuously, not just their brightness.
                float2 q=foamUV/float2(3.1,2.7)+curl*.12;
                float2 cell=floor(q), f=frac(q)-.5;
                float2 jitter=float2(hash(cell),hash(cell+17))-.5;
                float2 shape=f-jitter*.50;
                float life=.5+.5*sin(foamTime*.9+hash(cell+7)*6.28);
                shape.x+=sin(shape.y*12+foamTime*1.1+hash(cell+7)*6.28)*.025;
                float size=lerp(.065,.16,hash(cell+41))*smoothstep(.08,.65,life);
                float stretch=lerp(1.5,2.8,.5+.5*sin(foamTime*.7+hash(cell+31)*6.28));
                float d=length(shape*float2(1,stretch));
                float aa=max(length(fwidth(q)),.005);
                float fleck=1-smoothstep(size-aa,size+aa,d);
                fleck*=step(.79,hash(cell+39))*smoothstep(.04,.25,life);
                // Fade subpixel flecks instead of making a distant sparkle field.
                fleck*=1-smoothstep(.10,.30,length(fwidth(q)));
                float floatingFoam=fleck*lerp(.65,.95,river);
                float totalFoam=saturate(foam+floatingFoam);
                if (_LakeSurface>.5) totalFoam=foam*.42;
                color=lerp(color,_FoamColor.rgb,totalFoam);
                // Transparent, matte water: visible submerged geometry, no
                // reflection probe, SSR, refraction copy or realistic highlights.
                half alpha=lerp(.60,.96,depthBlend);
                alpha=lerp(alpha,1,totalFoam);
                alpha=lerp(alpha,.98,_LakeSurface);
                // The opaque atmosphere renders before transparents. Apply the
                // same gentle blue aerial perspective here, without fogging the
                // shoreline at the depth of the riverbed behind it.
                float distanceToCamera=distance(i.ws,_WorldSpaceCameraPos);
                float air=1-exp(-max(0,distanceToCamera-35)*lerp(.00032,.000065,_LakeSurface));
                half3 airColor=half3(.44,.59,.69);
                if (_LakeSurface>.5)
                {
                    float dy=(i.ws.y-_WorldSpaceCameraPos.y)/max(1,distanceToCamera);
                    float hazeTau=_AlpineOpenWaterHaze.x*LakeAirIntegral(
                        _WorldSpaceCameraPos.y,dy,distanceToCamera,_AlpineOpenWaterHaze.y);
                    float mistTau=_AlpineOpenWaterMist.x*.7*LakeAirIntegral(
                        _WorldSpaceCameraPos.y-_AlpineOpenWaterMist.y,dy,
                        min(distanceToCamera,_AlpineOpenWaterMist.w),_AlpineOpenWaterMist.z);
                    air=1-exp(-hazeTau-mistTau);
                    airColor=_AlpineOpenWaterAirColor.rgb;
                }
                color=lerp(color,airColor,air);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
