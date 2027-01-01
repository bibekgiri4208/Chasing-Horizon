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
        [HideInInspector] _CentrePaint ("Centre filtered markings", Float) = 1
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
                float _TerrainTiling, _LightScale, _CentrePaint;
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

            // Integral of a quadratic B-spline at the two paint edges. Its
            // translated weights sum to one, so even a hairline keeps its
            // brightness as it moves from one row of pixels to the next.
            float Stripe(float x,float radius,float pixel)
            {
                float2 edge=(x+float2(radius,-radius))/pixel;
                float2 outer=max(0,1.5-abs(edge));
                float2 inner=max(0,outer-1);
                float2 tail=(outer*outer*outer-3*inner*inner*inner)/6;
                float2 area=lerp(tail,1-tail,step(0,edge));
                return area.x-area.y;
            }
            float RepeatedStripe(float x,float pitch,float radius,float pixel)
            {
                float offset=(frac(x/pitch)-.5)*pitch;
                float mark=Stripe(offset,radius,pixel);
                // At grazing angles several repeats can occupy one pixel.
                // Converge to the painted fraction before the pattern aliases.
                return lerp(mark,2*radius/pitch,smoothstep(.18,.5,pixel/pitch));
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
                bool parking=cap && i.color.g>.5;
                float width=cap ? 2.65 : 5*i.color.a;
                float2 p=i.uv;
                if(cap && !parking) p.x=width*i.color.r;
                // Take derivatives before folding at the centre or repeating
                // the dashes. Use the projected width normal to each edge.
                float2 dxPaint=ddx(p),dyPaint=ddy(p);
                float2 pixel=max(.0001,sqrt(dxPaint*dxPaint+dyPaint*dyPaint));
                // High TAA takes a single jittered centre sample. Resolve the
                // analytic paint at pixel centres. Very High already recentres
                // the scene with its own weighted 3x3 reconstruction.
                float2 shift=-.5*UNITY_MATRIX_P._m02_m12*_ScaledScreenParams.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    shift.y=-shift.y;
                #endif
                shift*=all(abs(shift)<.501) ? _CentrePaint : 0;
                p+=dxPaint*shift.x+dyPaint*shift.y;
                float margin=parking ? 2.65 : width-abs(p.x);
                float edgeGap=1;
                bool town=width<2.9 || (i.ws.x<-300 && i.ws.z<93.75 && i.ws.z>-412.5);
                float side,centre=0;
                [branch] if(parking)
                {
                    // Two rows of six 104 mm dividers, each five metres long.
                    side=Stripe(abs(p.x)-5.99,2.5,pixel.x)*RepeatedStripe(p.y,3.14,.052,pixel.y);
                }
                else
                {
                    // The opening masks are interpolated along the road.
                    // Keep their endpoints in phase with the filtered paint.
                    float3 dxMask=ddx(i.color.rgb),dyMask=ddy(i.color.rgb);
                    float3 mask=saturate(i.color.rgb+dxMask*shift.x+dyMask*shift.y);
                    float3 feathering=.85*(abs(dxMask)+abs(dyMask));
                    if(!cap) edgeGap=p.x<0 ? mask.r : mask.g;
                    // At two to four pixels across, sharpening can accentuate
                    // the stair steps along a receding line. Spread only its
                    // edges, retaining full contrast on the wide foreground.
                    float across=pixel.x*(1+.42*smoothstep(.019,.049,pixel.x));
                    float feather=clamp(p.x<0 ? feathering.r : feathering.g,.02,.308);
                    side=Stripe(margin-.265,.062,across)*smoothstep(.308-feather,.308+feather,edgeGap);
                    float end=clamp(feathering.b,.035,.355);
                    centre=Stripe(p.x,.068,across)*smoothstep(.355-end,.355+end,mask.b);
                    float span=width<2.9 ? 5.5 : 8;
                    if(town) centre*=RepeatedStripe(p.y,span,.255*span,pixel.y);
                }
                float grain=MeadowNoise(i.ws.xz*3.4);
                float rub=1-smoothstep(.09,.37+pixel.x,abs(abs(p.x)-.78));
                asphalt*=1-.105*rub*i.color.b*(.52+grain);
                half3 white=half3(.88,.844,.736);
                half3 paint=lerp(white,town ? white : half3(.995,.396,.025),saturate(centre*10));
                half3 sky=IslandFill(n,GroundLight(i.ws,n,sun));
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                half3 light=sky*ao.indirectAmbientOcclusion+sun.color*saturate(dot(n,sun.direction))*
                    shadow*ao.directAmbientOcclusion*lerp(.3,1,TougeSunlight(i.ws))*half3(1.04,.90,.76);
                float coverage=max(side,centre)*(.76+.19*grain);
                float2 uv=i.ws.xz*(_TerrainTiling*1.37)+17.3;
                float2 dx=ddx(uv),dy=ddy(uv);
                float wear=(1-smoothstep(.015,.245,margin))*smoothstep(.025,.19,edgeGap);
                [branch] if(wear>0)
                {
                    half3 gravel=PaintedSample(TEXTURE2D_ARGS(_DirtMap,sampler_DirtMap),uv,dx,dy).rgb;
                    half key=saturate(dot(n,sun.direction));
                    half3 fill=sky*ao.indirectAmbientOcclusion;
                    half3 lit=fill+sun.color*MeadowKey(key)*shadow*ao.directAmbientOcclusion;
                    half3 pigment=RoadFringe(i.ws,-margin,gravel*half3(.63,.62,.65),edgeGap);
                    asphalt=lerp(asphalt,pigment*lit*MeadowSunlight(i.ws),wear);
                }
                [branch] if(coverage>0)
                    asphalt=lerp(asphalt,paint*light*(1-ChassisShade(i.ws)),coverage);
                return half4(asphalt,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
