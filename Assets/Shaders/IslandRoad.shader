Shader "Chasing Horizon/Island road"
{
    Properties
    {
        _AsphaltMap ("Aggregate", 2D) = "gray" {}
        [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {}
        _RoadNormalMap ("Relief", 2D) = "bump" {}
        _DirtMap ("Verge", 2D) = "gray" {}
        _TerrainTiling ("Ground tiling", Float) = .2
        [HideInInspector] _GroundLight ("Indirect light", 2D) = "black" {}
        [HideInInspector] _LightScale ("Light scale", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"
            TEXTURE2D(_AsphaltMap); SAMPLER(sampler_AsphaltMap);
            TEXTURE2D(_RoadNormalMap); SAMPLER(sampler_RoadNormalMap);
            TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
            TEXTURE2D(_MeadowMap); SAMPLER(sampler_MeadowMap);
            CBUFFER_START(UnityPerMaterial)
                float _TerrainTiling, _LightScale;
            CBUFFER_END
            #include "IslandMeadow.hlsl"
            #include "IslandLight.hlsl"
            struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2; float4 color:COLOR; };
            V Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0, float4 c:COLOR)
            {
                V o;
                o.ws=TransformObjectToWorld(p);
                o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv; o.color=c;
                return o;
            }
            // Use the shared aggregate, chassis contact and weather path.
            // This road has varying widths and handles markings below.
            static const float _RoadHalfWidth=0, _FinishPaint=0, _Asphalt=1;
            half LaneCoverage(float x) { return 0; }
            float filteredNoise(float2 p) { return MeadowNoise(p); }
            half TougeSunlight(float3 ws) { return saturate((MeadowSunlight(ws).r-.48)*2); }
            #include "TougePavement.hlsl"

            // Fractional pixel coverage survives when both edges fall in one pixel.
            float Stripe(float x,float radius,float footprint)
            {
                float d=.5*footprint;
                return saturate((min(x+d,radius)-max(x-d,-radius))/footprint);
            }
            half4 Frag(V i):SV_Target
            {
                Light sun=GetMainLight();
                float fade=GetMainLightShadowFade(i.ws);
                half shadow=1;
                [branch] if(fade<1) shadow=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)),1,fade);
                half3 n=normalize(i.n);
                half3 asphalt=TougePavement(i,n,sun,shadow);
                bool cap=i.color.a<.01;
                float width=cap ? 2.65 : 5*i.color.a;
                float x=cap ? width*i.color.r : i.uv.x;
                float margin=width-abs(x);
                float footprint=max(.014,1.22*fwidth(x));
                float edgeGap=cap ? 1 : (x<0 ? i.color.r : i.color.g);
                float side=Stripe(margin-.265,.062,footprint)*smoothstep(.288,.328,edgeGap);
                float centre=Stripe(x,.068,footprint)*smoothstep(.32,.39,i.color.b);
                bool town=width<2.9 || (i.ws.x<-300 && i.ws.z<93.75 && i.ws.z>-412.5);
                float span=width<2.9 ? 5.5 : 8;
                float dash=Stripe((frac(i.uv.y/span)-.5)*span,.255*span,max(.03,fwidth(i.uv.y)));
                centre*=town ? dash : 1;
                float grain=MeadowNoise(i.ws.xz*3.4);
                float rub=1-smoothstep(.09,.37+footprint,abs(abs(x)-.78));
                asphalt*=1-.105*rub*i.color.b*(.52+grain);
                half3 white=half3(.88,.844,.736);
                half3 paint=lerp(white,town ? white : half3(.995,.396,.025),saturate(centre*10));
                half3 sky=IslandFill(n,GroundLight(i.ws,n,sun));
                // Replace the constant ambient component in the shared dry pavement.
                asphalt*=1+(sky-half3(.32,.41,.61))/(half3(.32,.41,.61)+sun.color*shadow*
                    saturate(dot(n,sun.direction))*lerp(.3,1,TougeSunlight(i.ws))*half3(1.04,.90,.76));
                half3 light=sky+sun.color*saturate(dot(n,sun.direction))*shadow*lerp(.3,1,TougeSunlight(i.ws))*half3(1.04,.90,.76);
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                float coverage=max(side,centre)*(.76+.19*grain);
                float2 uv=i.ws.xz*(_TerrainTiling*1.37)+17.3;
                float2 dx=ddx(uv),dy=ddy(uv);
                float wear=(1-smoothstep(.015,.245,margin))*smoothstep(.025,.19,edgeGap);
                [branch] if(wear>0)
                {
                    half3 gravel=PaintedSample(TEXTURE2D_ARGS(_DirtMap,sampler_DirtMap),uv,dx,dy).rgb;
                    half key=saturate(dot(n,sun.direction));
                    half band=.24+.36*smoothstep(.23,.28,key)+.4*smoothstep(.62,.68,key);
                    half3 fill=sky*ao.indirectAmbientOcclusion;
                    half3 lit=fill+sun.color*lerp(key,band,.58)*shadow*.90*ao.directAmbientOcclusion;
                    half3 pigment=RoadFringe(i.ws,-margin,gravel*half3(.63,.62,.65),edgeGap);
                    asphalt=lerp(asphalt,pigment*lit*MeadowSunlight(i.ws),wear);
                }
                [branch] if(coverage>0)
                    asphalt=lerp(asphalt,paint*light*ao.indirectAmbientOcclusion*(1-ChassisShade(i.ws)),coverage);
                return half4(asphalt,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
