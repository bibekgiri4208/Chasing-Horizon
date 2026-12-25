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
                half core=0, edge=0, support=0;
                nearest=0;
                [unroll] for(int direction=0;direction<12;direction++)
                {
                    [unroll] for(int ring=1;ring<=2;ring++)
                    {
                        float2 uv=center+Directions[direction]*radius*(ring==1 ? .6 : 1.1);
                        float2 neighbor=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rg;
                        // Depth is coverage-weighted at MSAA/bilinear fringes.
                        float inverseDepth=neighbor.g/max(neighbor.r,.0001);
                        half hit=neighbor.r*step(minimumDepth,inverseDepth);
                        if(ring==1) core=max(core,hit);
                        else
                        {
                            edge=max(edge,hit);
                            support+=hit;
                        }
                        nearest=max(nearest,inverseDepth);
                    }
                }
                // Keep a solid centre, average the outer arc. One stray hit
                // along a shallow diagonal shouldn't produce a hard black step.
                return max(core,lerp(edge,saturate(support*.32h),.75h));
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
            Name "Creases and recesses"
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BodyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_CarBodyForms);
            float _BodyDetailPixels, _BodyDetailStrength, _BodyCreaseThreshold, _BodyDetailShadeStrength;

            float4 Form(float2 uv) { return SAMPLE_TEXTURE2D_X(_CarBodyForms,sampler_PointClamp,uv); }
            float3 FormNormal(float4 value) { return UnpackNormalOctQuadEncode(value.xy*2-1); }

            // Cockpit: ink the near side of a silhouette, with a finer line
            // where surfaces meet. Opposing depth taps cancel a sloped plane.
            half CabinPair(float4 c, float3 n, float4 a, float4 b)
            {
                float jump = (2*c.w-a.w-b.w)/max(c.w,.001);
                half silhouette = smoothstep(.016,.048,jump);
                float crease = 1-min(dot(n,FormNormal(a)),dot(n,FormNormal(b)));
                half seam = smoothstep(.30,.69,crease)*smoothstep(.002,.014,abs(jump));
                return max(silhouette,.85h*seam);
            }

            half CabinInk(float2 uv, float4 c)
            {
                float2 pixel = -c.z/_ScreenParams.xy;
                float2 x = float2(pixel.x,0), y = float2(0,pixel.y);
                float2 d = pixel*.7071;
                float3 n = FormNormal(c);
                half sum = CabinPair(c,n,Form(uv-x),Form(uv+x)) + CabinPair(c,n,Form(uv-y),Form(uv+y));
                sum += CabinPair(c,n,Form(uv-d),Form(uv+d));
                d.y = -d.y;
                sum += CabinPair(c,n,Form(uv-d),Form(uv+d));
                return (1+254*smoothstep(.32h,1.96h,sum))/255;
            }
            // Evaluate opposite taps together: a ramp in inverse depth is a
            // tilted panel, while a jump is a panel gap or an overlapping part.
            half Stroke(float4 c,float3 n,float4 a,float4 b)
            {
                if(min(a.z,b.z)<.5) return 0;
                half border=smoothstep(.25,.85,abs(a.z-b.z));
                // Riveted arches have a scalloped mounting collar. Follow the
                // panel boundary, not every normal change around each socket.
                if(c.z==3) return border;
                // Give priority to the planes on either side. Keep deep
                // bevels (plate surrounds, vents) between parallel planes.
                float3 na=FormNormal(a), nb=FormNormal(b);
                float change=max(1-dot(na,nb),.72*(1-min(dot(n,na),dot(n,nb))));
                half fold=smoothstep(_BodyCreaseThreshold*.55,_BodyCreaseThreshold*1.65,change);
                float depth=abs(a.a+b.a-2*c.a)/max(c.a,.001);
                half gap=smoothstep(.004,.012,depth);
                return max(border,max(fold,gap));
            }

            half Recess(float4 c,float4 a,float4 b)
            {
                if(min(a.z,b.z)<.5) return 0;
                // Inverse depth increases towards the camera. Put more
                // shadow on the inset side of a return than on its lip.
                float inset=(a.a+b.a-2*c.a)/max(c.a,.001);
                half contact=smoothstep(.002,.018,inset);
                float bend=1-dot(FormNormal(a),FormNormal(b));
                half turn=smoothstep(_BodyCreaseThreshold*.45,_BodyCreaseThreshold*2,bend);
                return max(contact,turn*lerp(.25h,.7h,smoothstep(-.01,.005,inset)));
            }

            half BodyFrag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float4 c=Form(uv);
                [branch] if(c.z<0) return CabinInk(uv,c);
                if(c.z<.5 || SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv).r<.995h) return 0;
                float2 pixel=_BodyDetailPixels/_ScreenParams.xy;
                float2 x=float2(pixel.x,0), y=float2(0,pixel.y);
                float3 n=FormNormal(c);
                float2 diagonal=pixel*.7071;
                half axes=Stroke(c,n,Form(uv-x),Form(uv+x))+Stroke(c,n,Form(uv-y),Form(uv+y));
                half diagonals=Stroke(c,n,Form(uv-diagonal),Form(uv+diagonal));
                diagonal.y=-diagonal.y;
                diagonals+=Stroke(c,n,Form(uv-diagonal),Form(uv+diagonal));
                // A long stroke crosses several axes. A stray sample on
                // just one axis contributes no ink.
                half ink=smoothstep(1,2.55,axes+diagonals)*_BodyDetailStrength;
                half shade=0;
                if(c.z<2.5 && _BodyDetailShadeStrength>0)
                {
                    half across=Recess(c,Form(uv-3*x),Form(uv+3*x));
                    half along=Recess(c,Form(uv-3*y),Form(uv+3*y));
                    shade=max(across,along)*_BodyDetailShadeStrength;
                }
                // Body forms store 1/z; the exterior mask uses 1/(1+z).
                half fade=(1-smoothstep(22,55,rcp(max(c.a,.001))))*InkScale(c.a/(1+c.a));
                // Reserve code zero for non-body pixels, including occluders,
                // so filtering cannot move a stroke across a silhouette.
                return (1+254*max(ink,shade)*fade)/255;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Filtered interior contours"
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FilterFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            half4 _OuterOutlineColor;

            half Detail(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).r;
            }

            half4 FilterFrag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                half center=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv).r;
                if(center<.5h/255) return 0;
                // Integrate a 5x5 filter on the ink mask only. Paired
                // bilinear taps give the line a solid core and soft shoulders.
                float2 d=1.4/_ScaledScreenParams.xy;
                half axes=Detail(uv+float2(d.x,0))+Detail(uv-float2(d.x,0))
                         +Detail(uv+float2(0,d.y))+Detail(uv-float2(0,d.y));
                half diagonals=Detail(uv+d)+Detail(uv-d);
                d.y=-d.y;
                diagonals+=Detail(uv+d)+Detail(uv-d);
                half field=saturate(((center+axes+diagonals)*(255.h/9)-1)/254);
                half strength=lerp(field,smoothstep(.08h,.76h,field),.40h);
                return half4(_OuterOutlineColor.rgb,strength*_OuterOutlineColor.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
