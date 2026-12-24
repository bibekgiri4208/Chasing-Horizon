Shader "Hidden/Chasing Horizon/Car Outer Outline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        // MenuParkingLighting publishes the chassis only for the Touge chase
        // camera. Keep full line weight within 7 m, then follow perspective.
        float4 _TougeChassis;
        float InkScale(float inverseDepth)
        {
            return _TougeChassis.w > 0 ? saturate(8 * inverseDepth) : 1;
        }
        ENDHLSL
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X_FLOAT(_CarOutlineSceneDepth);
            float _OuterOutlinePixels;
            half4 _OuterOutlineColor;
            static const float2 Directions[12] = {
                float2(1,0), float2(.866,.5), float2(.5,.866), float2(0,1),
                float2(-.5,.866), float2(-.866,.5), float2(-1,0), float2(-.866,-.5),
                float2(-.5,-.866), float2(0,-1), float2(.5,-.866), float2(.866,-.5)
            };
            half OutlineCoverage(float2 center, float2 radius, float minimumDepth, out float nearest)
            {
                half coverage=0;
                nearest=0;
                [unroll] for(int direction=0;direction<12;direction++)
                {
                    [unroll] for(int ring=1;ring<=2;ring++)
                    {
                        float2 uv=center+Directions[direction]*radius*(ring*.5);
                        float2 neighbor=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rg;
                        // Depth is coverage-weighted at MSAA/bilinear fringes.
                        float inverseDepth=neighbor.g/max(neighbor.r,.0001);
                        coverage=max(coverage,neighbor.r*step(minimumDepth,inverseDepth));
                        nearest=max(nearest,inverseDepth);
                    }
                }
                return coverage;
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half center=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,i.texcoord).r;
                // This is the essential distinction from panel/hull outlines:
                // NEVER paint ink over any part of the car's combined fill.
                if(center>=.999h) return 0;
                float rawDepth=LOAD_TEXTURE2D_X(_CarOutlineSceneDepth,(int2)i.positionCS.xy).r;
                float eyeDepth=LinearEyeDepth(rawDepth,_ZBufferParams);
                float minimumDepth=rcp(1+max(0,eyeDepth-.02));
                float2 radius=_OuterOutlinePixels/_ScreenParams.xy;
                // The pixel outside the silhouette belongs to the background.
                // Size the stroke from the car in the mask, never that background.
                float nearest;
                half coverage=OutlineCoverage(i.texcoord,radius,minimumDepth,nearest);
                float scale=InkScale(nearest);
                [branch] if(coverage>0 && scale<1)
                {
                    float unused;
                    coverage=OutlineCoverage(i.texcoord,radius*scale,minimumDepth,unused);
                    coverage*=saturate(_OuterOutlinePixels*scale);
                }
                return half4(_OuterOutlineColor.rgb,coverage*(1-center)*_OuterOutlineColor.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Interior body form accents"
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BodyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_CarBodyForms);
            float _BodyDetailPixels, _BodyDetailStrength, _BodyCreaseThreshold, _BodyDetailShadeStrength;
            half4 _OuterOutlineColor;

            float4 Form(float2 uv) { return SAMPLE_TEXTURE2D_X(_CarBodyForms,sampler_PointClamp,uv); }
            float3 FormNormal(float4 value) { return UnpackNormalOctQuadEncode(value.xy*2-1); }
            half Coverage(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).r; }
            half4 BodyFrag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float2 pixel=_BodyDetailPixels/_ScreenParams.xy;
                float4 c=Form(uv);
                if(c.z<.5 || Coverage(uv)<.995h) return 0;
                float2 x=float2(pixel.x,0), y=float2(0,pixel.y);
                float4 l=Form(uv-x), r=Form(uv+x), d=Form(uv-y), u=Form(uv+y);
                half inside=min(min(Coverage(uv-x),Coverage(uv+x)),min(Coverage(uv-y),Coverage(uv+y)));
                // Stay inside the visible car, including holes/occluders. The
                // exterior silhouette remains entirely the original first pass.
                if(inside<.995h || min(min(l.z,r.z),min(d.z,u.z))<.5) return 0;
                float normalChange=max(1-dot(FormNormal(l),FormNormal(r)),1-dot(FormNormal(d),FormNormal(u)));
                half crease=smoothstep(_BodyCreaseThreshold*.75,_BodyCreaseThreshold*1.25,normalChange);
                half region=step(.4,max(max(abs(c.z-l.z),abs(c.z-r.z)),max(abs(c.z-d.z),abs(c.z-u.z))));
                // Inverse depth is affine over a projected plane: second
                // differences reject slopes instead of blackening whole doors.
                float depthChange=max(abs(l.a+r.a-2*c.a),abs(d.a+u.a-2*c.a))/max(c.a,.001);
                half separation=smoothstep(.004,.012,depthChange);
                half ink=max(region,max(crease,separation))*_BodyDetailStrength;

                float4 wl=Form(uv-x*2.5), wr=Form(uv+x*2.5), wd=Form(uv-y*2.5), wu=Form(uv+y*2.5);
                half shade=0;
                if(min(min(wl.z,wr.z),min(wd.z,wu.z))>.5 &&
                    min(min(Coverage(uv-x*2.5),Coverage(uv+x*2.5)),min(Coverage(uv-y*2.5),Coverage(uv+y*2.5)))>.995h)
                {
                    float wideChange=max(1-dot(FormNormal(wl),FormNormal(wr)),1-dot(FormNormal(wd),FormNormal(wu)));
                    shade=smoothstep(_BodyCreaseThreshold*.35,_BodyCreaseThreshold,wideChange)*_BodyDetailShadeStrength;
                }
                // Body forms store 1/z; the exterior mask uses 1/(1+z).
                half fade=(1-smoothstep(22,55,rcp(max(c.a,.001))))*InkScale(c.a/(1+c.a));
                return half4(_OuterOutlineColor.rgb,max(ink,shade)*fade);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
