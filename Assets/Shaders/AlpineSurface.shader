Shader "Chasing Horizon/Alpine Surface"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Asphalt ("Asphalt grain", Range(0,1)) = 0
        [Enum(Pigment,0,Meadow,1,Limestone,2,Foliage,3,Ink,4)] _SurfaceType ("Surface treatment", Float) = 0
        _DetailStrength ("Painted texture detail", Range(0,2)) = 1
        _ToonStrength ("Stepped sunlight", Range(0,1)) = 0
        _ShadowTint ("Cool shadow pigment", Color) = (.68,.78,.87,1)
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
            CBUFFER_END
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
                half shadow=sun.shadowAttenuation;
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
                    float2 q=i.uv*1.65, cell=floor(q);
                    float nearest=10, next=10;
                    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
                    {
                        float2 k=cell+float2(x,y);
                        float2 p=k+float2(hash(k),hash(k+19.7));
                        float d=length(p-q);
                        if(d<nearest) { next=nearest; nearest=d; } else next=min(next,d);
                    }
                    float crack=1-smoothstep(.012,.012+max(length(fwidth(q))*.6,.015),next-nearest);
                    float grain=(hash(floor(i.uv*95))-.5)*.09/(1+length(fwidth(i.uv*95)));
                    float weather=(noise(i.uv*.55)-.5)*.16+(noise(i.uv*5)-.5)*.045;
                    pigment*=1+weather+grain-crack*.16;
                }
                else if (_SurfaceType > .5 && _SurfaceType < 2.5)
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
                    float strata=filteredNoise(float2(p.y*.21+mineral*2,(p.x+p.z)*.026));
                    float rockDetail=(mineral-.5)*.32+(chips-.5)*.19+(strata-.5)*.16;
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
                else if (_SurfaceType > 2.5 && _SurfaceType < 3.5)
                {
                    float brush=filteredNoise(i.uv*3.5+float2(i.height*.8,i.height*1.7));
                    pigment*=1+(brush-.5)*.16*_DetailStrength;
                    // Open, sage-green shadow planes and a restrained sunlit rim.
                    light=lerp(light,max(light,half3(.56,.64,.60)),.55);
                    half rim=pow(1-saturate(dot(normal,GetWorldSpaceNormalizeViewDir(i.ws))),3);
                    light+=half3(.15,.13,.065)*rim*ndl*shadow;
                }
                else if (_SurfaceType > 3.5) light=half3(.78,.84,.82);
                else pigment*=.98+filteredNoise(i.uv*2.4)*.04;
                return half4(MixFog(pigment*light,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
