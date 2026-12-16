Shader "Chasing Horizon/Alpine Toon Water"
{
    Properties
    {
        _ShallowColor ("Turquoise shallows", Color) = (.19,.72,.67,1)
        _DeepColor ("Blue depths", Color) = (.035,.29,.46,1)
        _FoamColor ("Shoreline foam", Color) = (.90,.98,.95,1)
        _DepthRange ("Depth colour range (metres)", Float) = 4.5
        _FoamWidth ("Foam intersection depth", Float) = .65
        _RippleSpeed ("Animation multiplier", Float) = 1
        _FlowSpeed ("Downstream metres per second", Float) = 1.8
        _WaveHeight ("River wave height", Range(0,.15)) = .07
        [HideInInspector] _DistantWater ("Distant river continuation", Float) = 0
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
            CBUFFER_END
            float4 _AlpineWaterBounds;
            struct A { float3 position:POSITION; float2 uv:TEXCOORD0; float2 stream:TEXCOORD1; half4 color:COLOR; };
            struct V { float4 position:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half depth:TEXCOORD2; float3 flow:TEXCOORD3; float2 stream:TEXCOORD4; };
            V Vert(A i)
            {
                V o;
                o.ws=TransformObjectToWorld(i.position);
                float river=i.color.a;
                float2 flow=normalize(i.color.gb*2-1+float2(.0001,0));
                float travel=_Time.y*_RippleSpeed*_FlowSpeed*lerp(.08,1,river);
                float along=i.stream.x-travel;
                float wave=sin(along*1.1+sin(i.stream.y*.65)*.7)*.58+
                    sin(along*.63+i.stream.y*.91)*.27+
                    sin(i.stream.y*.48-_Time.y*.8)*.15;
                // Shared logical UVs and baked depth make displacement identical
                // at tile joins and zero at the true terrain/water intersection.
                o.ws.y+=wave*_WaveHeight*lerp(.35,1,river)*saturate(i.color.r*8/.8);
                o.ws.y+=sin(_Time.y*.23+i.stream.x*.06)*.025*saturate(i.color.r*8/.5);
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
            float caustic(float2 p)
            {
                float2 cell=floor(p);
                float first=10,second=10;
                [unroll] for(int y=-1;y<=1;y++) [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 k=cell+float2(x,y);
                    float2 site=k+float2(hash(k),hash(k+17.3));
                    float d=length(site-p);
                    if(d<first){second=first;first=d;}else second=min(second,d);
                }
                return 1-smoothstep(.025,.075+length(fwidth(p))*.6,second-first);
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
                float time=_Time.y*_RippleSpeed*lerp(.08,1,river);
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
                // Keep the user's approved first palette, transparency and
                // submerged light web. Advect/deform it rather than restyling it.
                color*=.95+drift*.08+ripple*.016;
                float2 causticUV=stream*.57+ripple*.035;
                causticUV+=float2(noise(stream*.23+time*.12),noise(stream*.23-time*.1))*.20;
                float web=caustic(causticUV);
                color+=half3(.26,.53,.39)*web*.23*exp(-depth*.38)*smoothstep(.05,.8,depth);
                // Two coherent travelling ripple slopes add restrained glints
                // and Fresnel colour, without a reflection/render-texture pass.
                float u=stream.x*1.4+sin(stream.y*.8)*.9;
                float v=stream.y*1.6+stream.x*.2;
                float du=cos(u)*1.4+cos(v)*.12;
                float dv=cos(u)*cos(stream.y*.8)*.72+cos(v)*.96;
                float3 n=normalize(float3(-(flow.x*du+across.x*dv)*.055,1,
                    -(flow.y*du+across.y*dv)*.055));
                float3 view=normalize(_WorldSpaceCameraPos-i.ws);
                float fresnel=pow(1-saturate(dot(n,view)),4);
                color=lerp(color,half3(.24,.63,.71),fresnel*.16);
                Light sun=GetMainLight();
                float glint=smoothstep(.987,.998,dot(reflect(-view,n),sun.direction));
                color+=half3(.65,.85,.79)*glint*.18;
                // Reference treatment: a narrow contact lip opening into broad,
                // rounded scallops around actual banks, rocks and bridge piles.
                float patch=noise(stream*1.1+float2(17,3))*.72+
                    noise(stream*2.3+float2(4,29))*.28;
                float wash=.5+.5*sin(time*2.1+stream.x*.8+drift*6);
                float reach=_FoamWidth*(.50+patch*.45+wash*.35);
                // Depth alone makes enormous foam aprons on gently sloping
                // banks. Bound its world-space reach using the local bed slope.
                float bankSlope=length(float2(ddx(depth),ddy(depth)))/
                    max(length(float2(length(ddx(i.ws)),length(ddy(i.ws)))),.0001);
                reach*=min(1,max(.10,bankSlope)*3.0);
                float contact=1-smoothstep(.002,max(.004,min(.04,bankSlope*.07)),depth);
                float depthAA=max(fwidth(depth)*1.25,.018);
                float shallow=1-smoothstep(reach*.4-depthAA,reach+depthAA,depth);
                float patternAA=max(fwidth(patch),.012);
                float scallops=smoothstep(.49-patternAA,.49+patternAA,patch);
                float froth=.5+.5*sin(depth*19-time*4+patch*7);
                float foam=max(contact,shallow*(.66+.24*scallops+.10*froth));
                // Sparse, uneven organic surface patches. These translate
                // downstream, rather than just pulsing in place like old ripples.
                float2 q=stream/float2(3.1,2.7);
                float2 cell=floor(q), f=frac(q)-.5;
                float2 jitter=float2(hash(cell),hash(cell+17))-.5;
                float2 shape=f-jitter*.50;
                shape.x+=sin(shape.y*12+hash(cell+7)*6.28)*.018;
                float size=lerp(.065,.15,hash(cell+41));
                float d=length(shape*float2(1,lerp(1.6,3.2,hash(cell+31))));
                float aa=max(length(fwidth(q)),.005);
                float fleck=1-smoothstep(size-aa,size+aa,d);
                fleck*=step(.82,hash(cell+39))*lerp(.55,.85,river);
                float warpedAcross=stream.y+noise(stream*float2(.35,.70)+53)*1.8;
                float ribbonField=abs(sin(warpedAcross*2.2+sin(stream.x*.65)*1.4));
                float ribbon=1-smoothstep(.025,.065+fwidth(ribbonField),ribbonField);
                float breaks=smoothstep(.61,.72,noise(stream*float2(.8,.5)+float2(31,71)));
                float floatingFoam=max(fleck,ribbon*breaks*lerp(.42,.72,river));
                color=lerp(color,_FoamColor.rgb,saturate(foam+floatingFoam));
                // Transparent, matte water: visible submerged geometry, no
                // reflection probe, SSR, refraction copy or realistic highlights.
                half alpha=lerp(.60,.96,depthBlend);
                alpha=lerp(alpha,1,foam);
                // The opaque atmosphere renders before transparents. Apply the
                // same gentle blue aerial perspective here, without fogging the
                // shoreline at the depth of the riverbed behind it.
                float distanceToCamera=distance(i.ws,_WorldSpaceCameraPos);
                float air=1-exp(-max(0,distanceToCamera-35)*.00032);
                color=lerp(color,half3(.44,.59,.69),air);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
