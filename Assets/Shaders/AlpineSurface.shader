Shader "Chasing Horizon/Alpine Surface"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Asphalt ("Asphalt grain", Range(0,1)) = 0
        _AsphaltMap ("Weathered asphalt aggregate and cracks", 2D) = "gray" {}
        [Normal] _RoadNormalMap ("Scene-local asphalt aggregate relief", 2D) = "bump" {}
        [HideInInspector] _RoadHalfWidth ("Drift lane half width", Float) = 0
        [Enum(AlpineSurfaceTreatment)] _SurfaceType ("Surface treatment", Float) = 0
        _MeadowMap ("Painted meadow albedo", 2D) = "white" {}
        _DirtMap ("Verge dirt and gravel albedo", 2D) = "white" {}
        _TerrainTextureStrength ("Terrain albedo coverage", Range(0,1)) = 0
        _TerrainTiling ("Terrain texture repeats per metre", Float) = .2
        _DetailStrength ("Painted texture detail", Range(0,2)) = 1
        _ToonStrength ("Stepped sunlight", Range(0,1)) = 0
        _ShadowTint ("Cool shadow pigment", Color) = (.68,.78,.87,1)
        _FoliageShadow ("Pine forest shadow", Color) = (.23,.34,.25,1)
        _FoliageMid ("Pine olive midtone", Color) = (.43,.52,.29,1)
        _FoliageLight ("Pine golden sunlight", Color) = (.68,.68,.33,1)
        _OutlineColor ("Toon silhouette ink", Color) = (.045,.065,.045,1)
        _OutlinePixels ("Toon outline (1080p pixels)", Range(0,3)) = 1.4
        _TimberDeck ("Timber deck plank detail", Range(0,1)) = 1
        [HideInInspector] _Backdrop ("Landscape backdrop", Float) = 0
        [HideInInspector] _DetailedGround ("Detailed landscape window", Float) = 0
        [HideInInspector] _ForestFloorData ("Baked forest-floor shading", Float) = 0
        [HideInInspector] _ElevationDatum ("Scene mountain altitude datum", Float) = 0
        [HideInInspector] _TougeVista ("Illustrated touge mountain palette", Float) = 0
        [HideInInspector] _SceneUnlit ("Scene-local unlit scenery", Float) = 0
        [HideInInspector] _VergeLamp ("Touge verge lamp", Float) = 0
        [HideInInspector] _RoadRelief ("Scene-local asphalt relief", Range(0,1)) = 0
        [HideInInspector] _FinishPaint ("Paddock enamel and tyre wear", Float) = 0
        [HideInInspector] _WoodlandBackdrop ("Scene-local wooded ridges", Range(0,1)) = 0
        [HideInInspector] _TougeHillside ("Mountain pass turf and cuts", Float) = 0
        [HideInInspector] _TougeToon ("Scene-local unified toon lighting", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        float4 _AlpineWaterBounds;
        void AlpineClipLOD(float3 ws,float backdrop,float detailed)
        {
            float inside=min(min(ws.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-ws.x),
                min(ws.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-ws.z));
            if(backdrop>.5) clip(-inside);
            if(detailed>.5) clip(inside);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"
            #include "AlpineFoliage.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
                half _SurfaceType, _DetailStrength, _ToonStrength;
                half4 _ShadowTint;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight, _OutlineColor;
                float _OutlinePixels;
                float _TimberDeck;
                float _Backdrop, _DetailedGround;
                float _ForestFloorData;
                float _ElevationDatum;
                float _TougeVista, _SceneUnlit, _VergeLamp;
                float _RoadRelief, _RoadHalfWidth, _WoodlandBackdrop, _TougeHillside, _FinishPaint;
                float _TougeToon;
                float _TerrainTextureStrength, _TerrainTiling;
            CBUFFER_END
            TEXTURE2D(_MeadowMap); SAMPLER(sampler_MeadowMap);
            TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
            TEXTURE2D(_AsphaltMap); SAMPLER(sampler_AsphaltMap);
            TEXTURE2D(_RoadNormalMap); SAMPLER(sampler_RoadNormalMap);
            struct A { float3 p:POSITION; float3 n:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float2 uv:TEXCOORD3; float height:TEXCOORD4; };
            V Vert(A i)
            {
                V o;
                o.ws=TransformObjectToWorld(i.p); o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(i.n, false); o.color=i.color; o.uv=i.uv;
                o.height=o.ws.y;
                o.fog=ComputeFogFactor(o.p.z); return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p)
            {
                float2 c=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            // Fade sub-pixel frequencies to their mean rather than sparkling.
            float filteredNoise(float2 p)
            {
                float filter=saturate(max(length(ddx(p)),length(ddy(p)))-.35);
                // Once fully filtered, the previous result was exactly .5.
                // Avoid four sine hashes for detail that cannot contribute.
                [branch] if(filter>=1)return .5;
                return lerp(noise(p),.5,filter);
            }
            float rockNoise(float3 p, half3 n)
            {
                half3 w=pow(abs(n),4); w/=max(dot(w,half3(1,1,1)),.001);
                return filteredNoise(p.yz)*w.x+filteredNoise(p.xz)*w.y+filteredNoise(p.xy)*w.z;
            }
            half4 terrainSample(TEXTURE2D_PARAM(map,samplerMap), float2 uv,float2 dx,float2 dy)
            {
                // Blend randomly offset copies over a triangular lattice, not
                // repeated square tiles. Logical-world UVs keep this continuous
                // across meadow/verge seams and floating-origin shifts.
                float2 skew=float2(uv.x-uv.y*.57735027,uv.y*1.15470054);
                float2 cell=floor(skew), f=frac(skew);
                float2 a=cell, b=cell+float2(1,0), c=cell+float2(0,1);
                float3 weights=float3(1-f.x-f.y,f.x,f.y);
                if (f.x+f.y>1)
                {
                    a=cell+1;
                    weights=float3(f.x+f.y-1,1-f.y,1-f.x);
                }
                // Sharpen the blend to retain the painted fibres up close.
                weights*=weights;
                weights/=dot(weights,float3(1,1,1));
                float2 offsetA=float2(hash(a),hash(a+47.3));
                float2 offsetB=float2(hash(b),hash(b+47.3));
                float2 offsetC=float2(hash(c),hash(c+47.3));
                // Offsets jump at cell boundaries. Use the unmodified gradients
                // so mip selection never turns those boundaries into a grid.
                return SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetA,dx,dy)*weights.x
                    +SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetB,dx,dy)*weights.y
                    +SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetC,dx,dy)*weights.z;
            }
            half3 paintedTerrain(float2 uv, half coverage, float viewDistance)
            {
                // Derivatives stay outside the optional dirt branch, so quads
                // straddling a pure-grass/verge edge retain correct mip levels.
                float2 dx=ddx(uv),dy=ddy(uv);
                half4 turf=terrainSample(TEXTURE2D_ARGS(_MeadowMap,sampler_MeadowMap),uv*_TerrainTiling,
                    dx*_TerrainTiling,dy*_TerrainTiling);
                // Reduce small-scale albedo contrast in the distance, keeping
                // the texture's own average color rather than a new flat tint.
                half3 meanTurf=SAMPLE_TEXTURE2D_LOD(_MeadowMap,sampler_MeadowMap,float2(.5,.5),10).rgb;
                half3 grass=lerp(turf.rgb,meanTurf,smoothstep(40,180,viewDistance)*.65);
                float2 warp=float2(filteredNoise(uv*.009+13),filteredNoise(uv*.009+71))-.5;
                float broad=filteredNoise(uv*.014+warp*1.7);
                float patches=filteredNoise(uv*.043+warp*2.3+29);
                grass*=1+(broad-.5)*.28+(patches-.5)*.14;
                half3 dirt=grass;
                // Pure grass is overwhelmingly common on hills. Its dirt
                // blend is exactly zero, so do not fetch three unused texels.
                [branch] if(coverage<1)
                    dirt=terrainSample(TEXTURE2D_ARGS(_DirtMap,sampler_DirtMap),uv*(_TerrainTiling*1.37)+17.3,
                        dx*(_TerrainTiling*1.37),dy*(_TerrainTiling*1.37)).rgb;
                // Coverage is carried through the SAME conformed road/verge
                // vertices. Noise feathers only the interior: 0 stays pure dirt
                // and 1 stays the exact same grass as the neighboring meadow.
                half feather=4*coverage*(1-coverage);
                half blend=saturate(coverage+(turf.a-.5)*.75*feather);
                blend=smoothstep(.02,.98,blend);
                return lerp(dirt,grass,blend)*_BaseColor.rgb;
            }
            half3 TougeMeadowPigment(float2 world)
            {
                // Irregular meadow masses, not a uniform fill or tiled photo.
                float2 warp=float2(filteredNoise(world*.012+19),filteredNoise(world*.012+71))-.5;
                float2 p=world+warp*18;
                float growth=filteredNoise(p*.012+31)*.65+filteredNoise(p*.038+71)*.35;
                float dry=filteredNoise(p*.004+14);
                half3 grass=lerp(half3(.13,.27,.055),half3(.27,.39,.085),smoothstep(.27,.69,growth));
                grass=lerp(grass,half3(.37,.43,.14),smoothstep(.55,.77,dry)*.62);
                float brush=filteredNoise(p*.48+37);
                float fibres=filteredNoise(p*float2(1.8,4.3)+53);
                return grass*(.92+brush*.12+(fibres-.5)*.07);
            }
            // Smaller openings in the same moving cloud deck illuminate the
            // road, its shoulders and the bank continuously across materials.
            half TougeSunlight(float3 ws)
            {
                float2 p = ws.xz + float2(-1.6,.48)*_Time.y;
                half cloud = LandscapeCloudLight(ws,_Time.y);
                half gap = LandscapeWeatherNoise(p*.056+47)*.72h + LandscapeWeatherNoise(p*.14)*.28h;
                return lerp(smoothstep(.32h,.62h,gap + (cloud-.86h)*.72h), .36h, _CHWeather.x);
            }
            half3 TougeHillside(half3 meadow, float3 ws, half3 normal, half shade)
            {
                // Retain the painted grass fibres. Larger patches should still
                // read as separate sunlit clearings from across a switchback.
                float2 p = ws.xz + float2(.27, .63) * ws.y;
                float brush = filteredNoise(p * .12 + 17);
                float grove = filteredNoise(p * .025 + brush * .31);
                float warmth = smoothstep(.31, .65, grove * .78 + brush * .22);
                half3 turf = meadow * lerp(half3(.38,.61,.73), half3(.85,.94,.86), warmth);
                turf *= lerp(half3(1,1,1), half3(.4,.64,.86), smoothstep(.02,.35,shade));
                // Broken seams of exposed slate follow the cut, with a thin
                // strip of moss between the stone and the intact meadow.
                float2 strata = float2(ws.x + ws.z * .67 - ws.y * .48, ws.y + ws.x * .17 - ws.z * .13);
                float2 grainUV = strata * float2(.46,.88);
                float2 dx = ddx(grainUV), dy = ddy(grainUV);
                float cut = 1 - normal.y + (brush - .5) * .18 + (grove - .5) * .12;
                [branch] if (cut > .07)
                {
                    // Stagger the bedding and break its edges into chips. Use
                    // explicit gradients since gentle ground skips this work.
                    float3 grain = SAMPLE_TEXTURE2D_GRAD(_DirtMap,sampler_DirtMap,grainUV,dx,dy).rgb;
                    float chip = noise(grainUV * 3.7);
                    float split = noise(grainUV * float2(2.2,.87) + chip * .18);
                    float joint = noise(grainUV * float2(.56,2.6) + brush * 1.7 + split * .37);
                    float face = joint * .60 + split * .31 + chip * .09;
                    half3 stone = lerp(half3(.05,.068,.067), half3(.125,.142,.126), smoothstep(.32,.40,face));
                    stone = lerp(stone,half3(.205,.206,.165),smoothstep(.55,.59,face));
                    stone *= .73 + grain.g * .68 + (chip - .5) * .22;
                    float seam = abs(joint - .4);
                    stone *= .67 + .33 * smoothstep(.009,.045,seam);
                    float fracture = cut + (face - .5) * .20 + (chip - .5) * .09;
                    half3 moss = turf * half3(.50,.59,.66);
                    half3 bank = lerp(moss, stone, smoothstep(.185,.23,fracture));
                    turf = lerp(turf,bank,smoothstep(.07,.19,cut) * smoothstep(.095,.17,fracture));
                }
                return turf;
            }
            // Integrate the 9 cm ivory stripe over the projected pixel. Unlike a
            // raised mesh, this stays on the banked surface and retains fractional
            // coverage when both edges fall inside the same distant pixel.
            half LaneCoverage(float across)
            {
                float margin = _RoadHalfWidth - abs(across);
                float footprint = max(fwidth(across), .0001);
                float2 span = margin + float2(-.5,.5)*footprint;
                return saturate((min(span.y,.215)-max(span.x,.125))/footprint);
            }
            #include "TougePavement.hlsl"
            half4 Frag(V i):SV_Target
            {
                AlpineClipLOD(i.ws,_Backdrop,_DetailedGround);
                if (_VergeLamp > .5)
                    ClipVergeLamp(i.p.xy, distance(i.ws,_WorldSpaceCameraPos));
                Light sun=GetMainLight();
                float shadowFade=GetMainLightShadowFade(i.ws);
                half shadow=1;
                // Distant hills are outside the 100 m shadow range. Sampling
                // cascades there was wasted: the following fade was already 1.
                [branch] if(shadowFade<1)
                {
                    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                        float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                    #else
                        float4 sc=TransformWorldToShadowCoord(i.ws);
                    #endif
                    sun=GetMainLight(sc);
                    shadow=lerp(sun.shadowAttenuation,1,shadowFade);
                }
                half3 normal=normalize(i.n);
                [branch] if (_RoadRelief>.5)
                    return half4(MixFog(TougePavement(i,normal,sun,shadow),i.fog),1);
                half ndl=saturate(dot(normal,sun.direction));
                half band=.24+.36*smoothstep(.23,.28,ndl)+.40*smoothstep(.62,.68,ndl);
                half diffuse=lerp(ndl,band,_ToonStrength);
                // Match URP's distance fade instead of exposing the end of the
                // shadow cascades as a dark band across distant mountain faces.
                half3 fill=lerp(half3(.30,.35,.41),half3(.46,.51,.55),saturate(normal.y));
                half3 light=fill+sun.color*diffuse*shadow*.90;
                light*=lerp(_ShadowTint.rgb,half3(1,1,1),saturate(ndl*shadow+.24));
                half3 pigment=i.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    pigment=SRGBToLinear(pigment);
                #endif
                pigment*=_BaseColor.rgb;
                // Filtered aggregate and sparse, fine weathering, not a shiny road.
                if (_Asphalt > .5)
                {
                    // Restore asphalt detail independently of mesh smoothness.
                    // The old warped cracks/grit are baked once, not searched
                    // procedurally with two Voronoi loops per rendered pixel.
                    half detail=SAMPLE_TEXTURE2D(_AsphaltMap,sampler_AsphaltMap,i.uv*.125).r*2;
                    pigment*=lerp(1,detail,_DetailStrength);
                    if (_RoadHalfWidth > 0)
                    {
                        half3 ivory=half3(.94,.925,.81);
                        #if !defined(UNITY_COLORSPACE_GAMMA)
                            ivory=SRGBToLinear(ivory);
                        #endif
                        pigment=lerp(pigment,ivory,LaneCoverage((2*i.color.a-1)*_RoadHalfWidth));
                    }
                }
                else if (_SurfaceType > .5 && _SurfaceType < 2.5)
                {
                    if (_SurfaceType < 1.5 && _TerrainTextureStrength > .001)
                    {
                        pigment=lerp(pigment,paintedTerrain(i.uv,saturate(i.color.a),distance(i.ws,_WorldSpaceCameraPos)),_TerrainTextureStrength);
                        // Steep river cuts and lake coves expose pale stone,
                        // rather than stretching meadow fibres up a grass wall.
                        half3 bankStone=half3(.61,.64,.56);
                        #if !defined(UNITY_COLORSPACE_GAMMA)
                            bankStone=SRGBToLinear(bankStone);
                        #endif
                        float bankExposure=smoothstep(.24,.64,1-normal.y);
                        pigment=lerp(pigment,bankStone*(.94+filteredNoise(i.uv*.27)*.12)*_BaseColor.rgb,bankExposure);
                        if (_TougeHillside > .5)
                        {
                            float mainland = (1 - smoothstep(690,1030,i.ws.z)) *
                                (1 - smoothstep(640,1200,abs(i.ws.x)));
                            pigment = lerp(pigment,TougeHillside(pigment,i.ws,normal,i.color.b),
                                mainland * smoothstep(.12,.92,i.color.a));
                            half3 gravel = lerp(half3(.63,.62,.65),half3(1,1,1),smoothstep(.02,.88,i.color.a));
                            half3 weather = lerp(half3(.48,.62,.82),half3(.98,.99,1),TougeSunlight(i.ws));
                            pigment *= lerp(half3(1,1,1),gravel*weather,mainland);
                            pigment *= 1-ChassisShade(i.ws);
                        }
                    }
                    else
                    {
                    // UVs contain logical-world X/Z, so detail crosses tile seams
                    // and remains attached to geometry during floating-origin shifts.
                    float3 p=float3(i.uv.x,i.height,i.uv.y);
                    float broad=filteredNoise(i.uv*.045);
                    float patch=filteredNoise(i.uv*.31+float2(broad,-broad)*2);
                    float turf=filteredNoise(i.uv*2.8);
                    float fibres=filteredNoise(float2(i.uv.x*24+i.uv.y*8,i.uv.y*5));
                    float grassDetail=(broad-.5)*.28+(patch-.5)*.24+(turf-.5)*.19+(fibres-.5)*.11;
                    float mineral=rockNoise(p*.14,normal);
                    float chips=rockNoise(p*1.8,normal);
                    // Broad mineral patches and chips, without the directional
                    // height-stripe term that drew contour-like mountain lines.
                    float rockDetail=(mineral-.5)*.32+(chips-.5)*.19;
                    float slope=1-saturate(normal.y);
                    float exposed=smoothstep(.16,.48,slope+patch*.12);
                    float rockMask=exposed*.65;
                    if (_SurfaceType > 1.5)
                    {
                        float altitude=p.y-_ElevationDatum;
                        rockMask=saturate(smoothstep(160,380,altitude)*.55+
                            smoothstep(.32,.65,slope)*smoothstep(70,240,altitude)*.6);
                        half3 meadow=lerp(half3(.32,.46,.32),half3(.49,.60,.38),mineral);
                        half3 limestone=lerp(half3(.53,.58,.51),half3(.68,.70,.62),mineral);
                        half3 snow=half3(.87,.93,.95);
                        #if !defined(UNITY_COLORSPACE_GAMMA)
                            meadow=SRGBToLinear(meadow); limestone=SRGBToLinear(limestone); snow=SRGBToLinear(snow);
                        #endif
                        pigment=lerp(meadow,limestone,rockMask)*_BaseColor.rgb;
                        float snowMask=smoothstep(370,480,altitude+(mineral-.5)*40)*smoothstep(.55,.85,normal.y);
                        pigment=lerp(pigment,snow,snowMask);
                        // Scattered stones keep their authored grey pigment;
                        // only the white-vertex massif mesh uses altitude biomes.
                        if (i.color.r < .99)
                        {
                            half3 stone=i.color.rgb;
                            #if !defined(UNITY_COLORSPACE_GAMMA)
                                stone=SRGBToLinear(stone);
                            #endif
                            pigment=stone*_BaseColor.rgb;
                            rockMask=1;
                        }
                    }
                    else
                    {
                        half3 scree=half3(.62,.63,.53);
                        #if !defined(UNITY_COLORSPACE_GAMMA)
                            scree=SRGBToLinear(scree);
                        #endif
                        pigment=lerp(pigment,scree*_BaseColor.rgb,rockMask);
                    }
                    pigment*=1+lerp(grassDetail,rockDetail,rockMask)*_DetailStrength*(_SurfaceType>1.5?.25:1);
                    }
                }
                else if (_SurfaceType > 2.5 && _SurfaceType < 3.5)
                {
                    float brush=filteredNoise(i.uv*2.2+float2(i.height*.6,i.height*1.1));
                    bool needles=i.color.g>i.color.r*.96 && i.color.g>i.color.b*1.16;
                    if (needles)
                    {
                        half key=dot(normal,sun.direction);
                        pigment=AlpineFoliageBands(key,shadow,_FoliageShadow.rgb,
                            _FoliageMid.rgb,_FoliageLight.rgb)*_BaseColor.rgb;
                        pigment*=.89+brush*.23*_DetailStrength;
                        light=half3(1,1,1);
                    }
                    else
                    {
                        // Warm brown trunks retain dark side planes.
                        pigment*=.94+brush*.12;
                        light=lerp(half3(.46,.52,.49),half3(1.04,1,.87),ndl*shadow);
                    }
                }
                else if (_SurfaceType > 4.5 && _SurfaceType < 5.5)
                {
                    half cel=.22+.44*smoothstep(.22,.29,ndl)+.34*smoothstep(.61,.68,ndl);
                    light=lerp(half3(.38,.46,.47),half3(1.11,1.08,.97),cel*shadow);
                    pigment*=.97+filteredNoise(i.uv*2.4+i.height*.3)*.06;
                }
                else if (_SurfaceType > 5.5 && _SurfaceType < 6.5)
                {
                    half wrap=saturate(dot(normal,sun.direction)*.5+.5);
                    light=lerp(half3(.72,.78,.65),half3(1.10,1.09,.92),wrap*shadow);
                }
                else if (_SurfaceType > 6.5)
                {
                    if (_TimberDeck > .5)
                    {
                        // Deck UV.x is across the road; UV.y is continuous route
                        // distance. Broad transverse boards, not a flat brown fill.
                        const float boardWidth=.62;
                        float boardUV=i.uv.y/boardWidth;
                        float board=floor(boardUV), plank=frac(boardUV);
                        float footprint=fwidth(boardUV);
                        float detailFade=1-smoothstep(.18,.65,footprint);
                        float aa=max(footprint,.006);
                        float edge=min(plank,1-plank);
                        float seam=1-smoothstep(.012,.028+aa,edge);
                        float bevel=(1-smoothstep(.025,.085+aa,edge))*(1-seam);
                        seam=lerp(.04,seam,detailFade);
                        bevel*=detailFade;
                        float variation=lerp(.5,hash(float2(board,17)),detailFade);
                        float grainWarp=filteredNoise(float2(i.uv.x*.7,board*2.7))*.55;
                        float grain=filteredNoise(float2(i.uv.x*1.4,plank*14+grainWarp));
                        float knotX=lerp(-1.9,1.9,hash(float2(board,51)));
                        float2 knot=float2((i.uv.x-knotX)*.7,(plank-.5)*3);
                        float knotRadius=length(knot);
                        float rings=sin(knotRadius*26+grainWarp*2)*exp(-knotRadius*5);
                        pigment*=.88+variation*.22+((grain-.5)*.12+rings*.04)*detailFade*_DetailStrength;
                        pigment=lerp(pigment,pigment*half3(1.16,1.13,1.06),bevel*.55);
                        pigment=lerp(pigment,pigment*.45,seam*.65);
                        // Two restrained dark fasteners near board ends.
                        float nail=length(float2((abs(i.uv.x)-2.16)*1.2,(plank-.5)*boardWidth));
                        pigment*=1-(1-smoothstep(.017,.027+fwidth(nail),nail))*.58*detailFade;
                    }
                    else
                    {
                        // Beams/piles have broad wood pigment, not deck seams
                        // or fasteners repeated across every small spline span.
                        float grain=filteredNoise(float2(i.uv.x*1.4+i.uv.y*.9,i.height*.18));
                        pigment*=.96+(grain-.5)*.10*_DetailStrength;
                    }
                    half key=ndl*shadow;
                    half3 timberLight=lerp(half3(.38,.43,.48),half3(.77,.73,.64),smoothstep(.22,.29,key));
                    timberLight=lerp(timberLight,half3(1.12,1.04,.88),smoothstep(.61,.68,key));
                    light=lerp(light,timberLight,_ToonStrength);
                }
                else if (_SurfaceType > 3.5 && _SurfaceType < 4.5) light=half3(.78,.84,.82);
                else pigment*=.98+filteredNoise(i.uv*2.4)*.04;
                if(_ForestFloorData>.5&&_SurfaceType>.5&&_SurfaceType<1.5)
                    pigment*=1-saturate(i.color.b);
                else if(_ForestFloorData>.5&&_SurfaceType>1.5&&_SurfaceType<2.5)
                    pigment*=saturate(i.color.b);
                half3 result=pigment*light;
                if (_WoodlandBackdrop>.5 && _TougeToon<.5 && _SurfaceType>.5 && _SurfaceType<1.5)
                {
                    float forest=max(smoothstep(1240,1640,i.ws.z),smoothstep(1250,1950,abs(i.ws.x)));
                    if (forest > 0) result=lerp(result,TougeBankCanopy(i.ws, _Time.y),forest);
                }
                if (_SurfaceType>1.5 && _SurfaceType<2.5 && i.color.r>.99)
                {
                    float aerial=saturate(1-exp(-max(0,distance(i.ws,_WorldSpaceCameraPos)-250)*.00032));
                    half luma=dot(result,half3(.2126,.7152,.0722));
                    result=lerp(result,luma.xxx,aerial*.55);
                    result=lerp(result,half3(.40,.53,.67),aerial*.60);
                }
                if (_TougeVista>.5 && _SurfaceType>1.5 && _SurfaceType<2.5)
                {
                    // Reference's blue angular ranges with broad white snow
                    // tongues. Slope-only snow rejected every steep peak face.
                    float relief=filteredNoise(i.uv*.006);
                    float gullies=sin(i.uv.x*.014+i.height*.018+relief*4)*36;
                    float snowline=470+gullies+(relief-.5)*100;
                    float snowCover=smoothstep(snowline-24,snowline+24,i.height);
                    float facet=smoothstep(.30,.65,ndl);
                    half3 slate=lerp(half3(.11,.19,.31),half3(.26,.36,.49),facet);
                    half3 snow=lerp(half3(.43,.60,.82),half3(.91,.96,1),facet);
                    half3 lower=lerp(half3(.15,.25,.075),half3(.30,.43,.13),facet);
                    result=lerp(lerp(lower,slate,smoothstep(170,330,i.height)),snow,snowCover);
                    float air=1-exp(-distance(i.ws,_WorldSpaceCameraPos)*.00010);
                    result=lerp(result,half3(.24,.40,.64),air*.52);
                }
                if (_SceneUnlit>.5)
                {
                    result=i.color.rgb*_BaseColor.rgb;
                    #if !defined(UNITY_COLORSPACE_GAMMA)
                        result=SRGBToLinear(i.color.rgb)*_BaseColor.rgb;
                    #endif
                }
                if (_TougeToon>.5 && _Asphalt<.5)
                {
                    float key=dot(normal,sun.direction);
                    float facing=smoothstep(.02,.08,key);
                    float bright=smoothstep(.48,.55,key);
                    half3 warmth=lerp(half3(1,1,1),sun.color/max(.001,max(sun.color.r,max(sun.color.g,sun.color.b))),.32);
                    if (_SurfaceType>.5 && _SurfaceType<1.5)
                    {
                        float broad=filteredNoise(i.uv*.009+37);
                        float shade=_ForestFloorData>.5?saturate(i.color.b):0;
                        float meadowLight=smoothstep(.32,.70,key);
                        half3 meadow=TougeMeadowPigment(i.ws.xz);
                        half3 sunny=meadow*lerp(.78,1.12,meadowLight)*warmth;
                        half3 turf=lerp(half3(.060,.135,.105),sunny,facing*shadow);
                        // Tree roots, forest floor and open turf share one hue
                        // ramp; the directional baked shadows tint, not blacken.
                        turf=lerp(turf,half3(.075,.145,.105),saturate(shade*1.45));
                        half3 earth=lerp(half3(.10,.14,.12),half3(.30,.265,.16)*warmth,facing*shadow);
                        result=lerp(earth,turf,smoothstep(.02,.98,i.color.a));
                        if (_WoodlandBackdrop>.5)
                        {
                            float forest=smoothstep(1250,2150,i.ws.z);
                            half3 woods=lerp(half3(.035,.090,.080),half3(.10,.19,.105)*warmth,
                                (.35+.65*bright)*facing);
                            woods*=.88+broad*.24;
                            woods=lerp(woods,half3(.075,.145,.105),saturate(shade));
                            result=lerp(result,woods,forest);
                        }
                    }
                    else if (_SurfaceType>2.5 && _SurfaceType<3.5)
                    {
                        bool needles=i.color.g>i.color.r*.96 && i.color.g>i.color.b*1.16;
                        half3 crown=lerp(_FoliageShadow.rgb,_FoliageMid.rgb,facing*shadow);
                        crown=lerp(crown,_FoliageLight.rgb*warmth,bright*shadow);
                        float grove=filteredNoise(i.uv*.012+71);
                        result=needles?crown*(.92+grove*.16):
                            pigment*lerp(half3(.36,.46,.47),half3(1,.85,.62),facing*shadow);
                    }
                    else if (_SurfaceType>4.5 && _SurfaceType<5.5)
                    {
                        // Cool inked side face, muted midtone, warm cream top.
                        half3 railLight=lerp(half3(.32,.45,.50),half3(.68,.73,.69),facing*shadow);
                        railLight=lerp(railLight,half3(1.15,1.05,.81)*warmth,bright*shadow);
                        result=pigment*railLight;
                    }
                    else if (_SurfaceType>5.5 && _SurfaceType<6.5)
                    {
                        half3 grass=TougeMeadowPigment(i.ws.xz);
                        float wrap=.4+.6*saturate(key*.5+.5);
                        result=lerp(grass*.55,grass*warmth,wrap*shadow);
                    }
                }
                if (_Asphalt > .5)
                    result = WetPavement(result, i.ws, normal, GetNormalizedScreenSpaceUV(i.p));
                else if (abs(_SurfaceType-1)<.5 || abs(_SurfaceType-3)<.5 || abs(_SurfaceType-6)<.5)
                    result = WetVegetation(result, normal, i.ws);
                [branch] if (_CHNight.x > 0)
                {
                    half3 base = result;
                    result = MoonPalette(base);
                    if (_VergeLamp > .5)
                        // Glass and reflective bands retain the authored lamp
                        // pigment independently of the metal's light bands.
                        result += pigment * (1-i.color.a) * _CHNight.x * _CHEmission.y;
                    else if (_SceneUnlit > .5)
                    {
                        half intensity = i.color.a < .01 ? _CHEmission.y : _CHEmission.z;
                        result += base * smoothstep(.55,.86,base.r) * _CHNight.x * intensity;
                    }
                    result += NightSpots(i.ws, normal, GetNormalizedScreenSpaceUV(i.p), max(_VergeLamp > .5 ? pigment : base,.024h), 0);
                }
                return half4(MixFog(result,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Jagged pine silhouette"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PineOutlineVert
            #pragma fragment PineOutlineFrag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ScreenStyle.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
                half _SurfaceType, _DetailStrength, _ToonStrength;
                half4 _ShadowTint;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight, _OutlineColor;
                float _OutlinePixels;
                float _TimberDeck;
                float _Backdrop, _DetailedGround;
                float _ForestFloorData;
                float _ElevationDatum;
                float _TougeVista, _SceneUnlit, _VergeLamp;
                float _RoadRelief, _RoadHalfWidth, _WoodlandBackdrop, _TougeHillside, _FinishPaint;
                float _TougeToon;
                float _TerrainTextureStrength, _TerrainTiling;
            CBUFFER_END
            struct OutlineV { float4 p:SV_POSITION; half fog:TEXCOORD0; float3 ws:TEXCOORD1; };
            OutlineV PineOutlineVert(float3 p:POSITION, float3 n:NORMAL, float3 shell:TEXCOORD1)
            {
                OutlineV o;
                if ((abs(_SurfaceType-3)>.49 && abs(_SurfaceType-5)>.49 && abs(_SurfaceType-7)>.49) || _OutlinePixels<.001)
                {
                    // Other Alpine surfaces share the shader, but should not
                    // rasterize or pay for a silhouette shell.
                    o.p=float4(0,0,2,1); o.fog=0; o.ws=0; return o;
                }
                float3 ws=TransformObjectToWorld(p);
                o.ws=ws;
                // Lighting keeps the actual face normals; the independent UV1
                // normals only weld the expanded silhouette across hard splits.
                float3 normal=TransformObjectToWorldNormal(dot(shell,shell)>.001 ? shell : n);
                float4 clipPos=TransformWorldToHClip(ws);
                float4 expanded=TransformWorldToHClip(ws+normal*.05);
                float2 dir=(expanded.xy/expanded.w-clipPos.xy/clipPos.w)*_ScreenParams.xy;
                dir=normalize(dir+float2(.00001,0));
                float fade=lerp(1,.35,smoothstep(45,220,distance(ws,_WorldSpaceCameraPos)));
                if (_SurfaceType > 4.5) fade*=1-smoothstep(35,110,distance(ws,_WorldSpaceCameraPos));
                // Keep the back-face shell behind paint; do not trace every
                // triangle within the canopy.
                o.p=TransformWorldToHClip(ws-GetWorldSpaceNormalizeViewDir(ws)*.004);
                o.p.xy+=dir*_OutlinePixels*2*fade*CHReferencePixelUV()*o.p.w;
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 PineOutlineFrag(OutlineV i):SV_Target
            {
                AlpineClipLOD(i.ws,_Backdrop,_DetailedGround);
                clip(max(max(.49-abs(_SurfaceType-3),.49-abs(_SurfaceType-5)),.49-abs(_SurfaceType-7)));
                clip(_OutlinePixels-.001);
                return half4(MixFog(_OutlineColor.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
                half _SurfaceType, _DetailStrength, _ToonStrength;
                half4 _ShadowTint;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight, _OutlineColor;
                float _OutlinePixels;
                float _TimberDeck;
                float _Backdrop, _DetailedGround;
                float _ForestFloorData;
                float _ElevationDatum;
                float _TougeVista, _SceneUnlit, _VergeLamp;
                float _RoadRelief, _RoadHalfWidth, _WoodlandBackdrop, _TougeHillside, _FinishPaint;
                float _TougeToon;
                float _TerrainTextureStrength, _TerrainTiling;
            CBUFFER_END
            #include "NightLighting.hlsl"
            struct D { float4 p:SV_POSITION; float3 ws:TEXCOORD0; };
            D DepthVert(float3 p:POSITION)
            {
                D o;o.ws=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.ws);return o;
            }
            half4 DepthFrag(D i):SV_Target
            {
                AlpineClipLOD(i.ws,_Backdrop,_DetailedGround);
                if (_VergeLamp > .5)
                    ClipVergeLamp(i.p.xy, distance(i.ws,_WorldSpaceCameraPos));
                return 0;
            }
            ENDHLSL
        }
    }
}
