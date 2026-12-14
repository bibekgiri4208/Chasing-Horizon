Shader "Chasing Horizon/Alpine Surface"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Asphalt ("Asphalt grain", Range(0,1)) = 0
        [Enum(Pigment,0,Meadow,1,Limestone,2,Foliage,3,Ink,4,Props,5,Grass,6)] _SurfaceType ("Surface treatment", Float) = 0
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
        _OutlinePixels ("Toon outline (display pixels)", Range(0,3)) = 1.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
                half _SurfaceType, _DetailStrength, _ToonStrength;
                half4 _ShadowTint;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight, _OutlineColor;
                float _OutlinePixels;
                float _TerrainTextureStrength, _TerrainTiling;
            CBUFFER_END
            TEXTURE2D(_MeadowMap); SAMPLER(sampler_MeadowMap);
            TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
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
                return lerp(noise(p),.5,saturate(max(length(ddx(p)),length(ddy(p)))-.35));
            }
            float rockNoise(float3 p, half3 n)
            {
                half3 w=pow(abs(n),4); w/=max(dot(w,half3(1,1,1)),.001);
                return filteredNoise(p.yz)*w.x+filteredNoise(p.xz)*w.y+filteredNoise(p.xy)*w.z;
            }
            float crackDistance(float2 q)
            {
                float2 cell=floor(q);
                float nearest=10, next=10;
                for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
                {
                    float2 k=cell+float2(x,y);
                    float2 p=k+float2(hash(k),hash(k+19.7));
                    float d=length(p-q);
                    if(d<nearest) { next=nearest; nearest=d; } else next=min(next,d);
                }
                return next-nearest;
            }
            half4 terrainSample(TEXTURE2D_PARAM(map,samplerMap), float2 uv)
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
                float2 dx=ddx(uv), dy=ddy(uv);
                return SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetA,dx,dy)*weights.x
                    +SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetB,dx,dy)*weights.y
                    +SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetC,dx,dy)*weights.z;
            }
            half3 paintedTerrain(float2 uv, half coverage, float viewDistance)
            {
                half4 turf=terrainSample(TEXTURE2D_ARGS(_MeadowMap,sampler_MeadowMap),uv*_TerrainTiling);
                // Reduce small-scale albedo contrast in the distance, keeping
                // the texture's own average color rather than a new flat tint.
                half3 meanTurf=SAMPLE_TEXTURE2D_LOD(_MeadowMap,sampler_MeadowMap,float2(.5,.5),10).rgb;
                half3 grass=lerp(turf.rgb,meanTurf,smoothstep(40,180,viewDistance)*.65);
                float2 warp=float2(filteredNoise(uv*.009+13),filteredNoise(uv*.009+71))-.5;
                float broad=filteredNoise(uv*.014+warp*1.7);
                float patches=filteredNoise(uv*.043+warp*2.3+29);
                grass*=1+(broad-.5)*.28+(patches-.5)*.14;
                half3 dirt=terrainSample(TEXTURE2D_ARGS(_DirtMap,sampler_DirtMap),uv*(_TerrainTiling*1.37)+17.3).rgb;
                // Coverage is carried through the SAME conformed road/verge
                // vertices. Noise feathers only the interior: 0 stays pure dirt
                // and 1 stays the exact same grass as the neighboring meadow.
                half feather=4*coverage*(1-coverage);
                half blend=saturate(coverage+(turf.a-.5)*.75*feather);
                blend=smoothstep(.02,.98,blend);
                return lerp(dirt,grass,blend)*_BaseColor.rgb;
            }
            half4 Frag(V i):SV_Target
            {
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(sc);
                half3 normal=normalize(i.n);
                half ndl=saturate(dot(normal,sun.direction));
                half band=.24+.36*smoothstep(.23,.28,ndl)+.40*smoothstep(.62,.68,ndl);
                half diffuse=lerp(ndl,band,_ToonStrength);
                // Match URP's distance fade instead of exposing the end of the
                // shadow cascades as a dark band across distant mountain faces.
                half shadow=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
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
                    // Warped, unequal patches of weathered asphalt, not paving
                    // tiles. The pale worn lips frame a fine darker fissure.
                    float2 warp=float2(noise(i.uv*1.6),noise(i.uv*1.6+37.2));
                    float2 q=i.uv*2.45+(warp-.5)*.74;
                    float edge=crackDistance(q);
                    float aa=max(length(fwidth(q))*.55,.002);
                    float fissure=1-smoothstep(.002,.010+aa,edge);
                    float wornLip=1-smoothstep(.014,.063+aa,edge);
                    // Sparse secondary fractures break up otherwise closed
                    // cellular patches, instead of looking like stone paving.
                    float split=crackDistance(i.uv*5.8+warp*.55);
                    float splitMask=smoothstep(.48,.66,filteredNoise(i.uv*.61+13));
                    float hairline=(1-smoothstep(.005,.025+aa*1.8,split))*splitMask;
                    float grain=(filteredNoise(i.uv*87)-.5)*.13;
                    float weather=(filteredNoise(i.uv*.43)-.5)*.20+(filteredNoise(i.uv*4.7)-.5)*.075;
                    pigment*=1+weather+grain+wornLip*.23-fissure*.27+hairline*.075;
                }
                else if (_SurfaceType > .5 && _SurfaceType < 2.5)
                {
                    if (_SurfaceType < 1.5 && _TerrainTextureStrength > .001)
                    {
                        pigment=lerp(pigment,paintedTerrain(i.uv,saturate(i.color.a),distance(i.ws,_WorldSpaceCameraPos)),_TerrainTextureStrength);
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
                        rockMask=saturate(smoothstep(24,150,p.y+(broad-.5)*65)+exposed*.45);
                        half3 meadow=half3(.48,.60,.34);
                        half3 limestone=lerp(half3(.65,.66,.60),half3(.87,.84,.73),mineral);
                        #if !defined(UNITY_COLORSPACE_GAMMA)
                            meadow=SRGBToLinear(meadow); limestone=SRGBToLinear(limestone);
                        #endif
                        pigment=lerp(meadow,limestone,rockMask)*_BaseColor.rgb;
                        // Pale summit scree, not a uniform white mountain wall.
                        pigment=lerp(pigment,pigment*1.12,smoothstep(360,540,p.y)*saturate(normal.y));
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
                    pigment*=1+lerp(grassDetail,rockDetail,rockMask)*_DetailStrength;
                    }
                }
                else if (_SurfaceType > 2.5 && _SurfaceType < 3.5)
                {
                    float brush=filteredNoise(i.uv*2.2+float2(i.height*.6,i.height*1.1));
                    bool needles=i.color.g>i.color.r*.96 && i.color.g>i.color.b*1.16;
                    if (needles)
                    {
                        half key=dot(normal,sun.direction);
                        half mid=smoothstep(-.08,.02,key);
                        half lit=smoothstep(.42,.50,key)*shadow;
                        half3 palette=lerp(_FoliageShadow.rgb,_FoliageMid.rgb,mid);
                        pigment=lerp(palette,_FoliageLight.rgb,lit)*_BaseColor.rgb;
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
                else if (_SurfaceType > 3.5 && _SurfaceType < 4.5) light=half3(.78,.84,.82);
                else pigment*=.98+filteredNoise(i.uv*2.4)*.04;
                return half4(MixFog(pigment*light,i.fog),1);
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
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
                half _SurfaceType, _DetailStrength, _ToonStrength;
                half4 _ShadowTint;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight, _OutlineColor;
                float _OutlinePixels;
                float _TerrainTextureStrength, _TerrainTiling;
            CBUFFER_END
            struct OutlineV { float4 p:SV_POSITION; half fog:TEXCOORD0; };
            OutlineV PineOutlineVert(float3 p:POSITION, float3 n:NORMAL, float3 shell:TEXCOORD1)
            {
                OutlineV o;
                if ((abs(_SurfaceType-3)>.49 && abs(_SurfaceType-5)>.49) || _OutlinePixels<.001)
                {
                    // Other Alpine surfaces share the shader, but should not
                    // rasterize or pay for a silhouette shell.
                    o.p=float4(0,0,2,1); o.fog=0; return o;
                }
                float3 ws=TransformObjectToWorld(p);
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
                o.p.xy+=dir*_OutlinePixels*2*fade/_ScreenParams.xy*o.p.w;
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 PineOutlineFrag(OutlineV i):SV_Target
            {
                clip(max(.49-abs(_SurfaceType-3),.49-abs(_SurfaceType-5)));
                clip(_OutlinePixels-.001);
                return half4(MixFog(_OutlineColor.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
