Shader "Hidden/Chasing Horizon/Car Outer Outline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ScreenStyle.hlsl"
        ENDHLSL
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float _OuterOutlinePixels;
            half4 _OuterOutlineColor;
            static const float2 Directions[12] = {
                float2(1,0), float2(.866,.5), float2(.5,.866), float2(0,1),
                float2(-.5,.866), float2(-.866,.5), float2(-1,0), float2(-.866,-.5),
                float2(-.5,-.866), float2(0,-1), float2(.5,-.866), float2(.866,-.5)
            };
            half OutlineCoverage(float2 center, float2 radius, out float nearest)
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
                        // The raised hood blocks ink but has zero inverse depth.
                        half hit=neighbor.g>0 ? neighbor.r : 0;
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
                return max(core,lerp(edge,smoothstep(0,3.1h,support),.78h));
            }
            half4 Frag(Varyings i, out float depth:SV_Depth):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half center=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,i.texcoord).r;
                // This is the essential distinction from panel/hull outlines:
                // NEVER paint ink over any part of the car's combined fill.
                if(center>=.999h) discard;
                float2 radius=_OuterOutlinePixels*CHReferencePixelUV();
                // The pixel outside the silhouette belongs to the background.
                // Size the stroke from the car in the mask, never that background.
                float nearest;
                half coverage=OutlineCoverage(i.texcoord,radius,nearest);
                if(coverage<=0) discard;
                // The silhouette stores 1/(1+z). Below a texel keep a
                // resolvable footprint and represent the width with alpha.
                float scale=CHProjectedInkScale(nearest/max(1-nearest,.001));
                float width=_OuterOutlinePixels*CHRenderPixelsPerReferencePixel();
                float footprint=min(1,max(scale,rcp(max(width,.001))));
                [branch] if(footprint<1)
                {
                    coverage=OutlineCoverage(i.texcoord,radius*footprint,nearest);
                }
                coverage*=saturate(width*scale);
                half alpha=coverage*(1-center)*_OuterOutlineColor.a;
                clip(alpha-1.h/255);
                // The mask stores 1/(1+eyeDepth). Place only surviving ink
                // just behind its parent surface. Foreground geometry still
                // rejects it, including partially covered MSAA samples.
                float eye=rcp(nearest)-1+.02;
                if(unity_OrthoParams.w>0)
                {
                    depth=(eye-_ProjectionParams.y)/(_ProjectionParams.z-_ProjectionParams.y);
                    #if UNITY_REVERSED_Z
                    depth=1-depth;
                    #endif
                }
                else depth=(rcp(eye)-_ZBufferParams.w)/_ZBufferParams.z;
                return half4(_OuterOutlineColor.rgb,alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Creases and recesses"
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BodyFrag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_CarBodyForms);
            TEXTURE2D_X(_PreviousCreases);
            TEXTURE2D_X(_CreaseMotion);
            float _BodyDetailPixels, _BodyDetailStrength, _BodyCreaseThreshold, _BodyDetailShadeStrength;
            float _CreaseWeight, _ReprojectCreases;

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

            half CabinAxes(float2 uv, float4 c, float3 n, float2 pixel)
            {
                float2 x = float2(pixel.x,0), y = float2(0,pixel.y);
                return CabinPair(c,n,Form(uv-x),Form(uv+x)) + CabinPair(c,n,Form(uv-y),Form(uv+y));
            }

            half CabinDiagonals(float2 uv, float4 c, float3 n, float2 d)
            {
                half sum = CabinPair(c,n,Form(uv-d),Form(uv+d));
                d.y = -d.y;
                return sum+CabinPair(c,n,Form(uv-d),Form(uv+d));
            }

            half CabinInk(float2 uv, float4 c)
            {
                float3 n = FormNormal(c);
                float2 texel = 1/_ScaledScreenParams.xy;
                float width = -c.z*CHRenderPixelsPerReferencePixel();
                float radius = max(1,width), diagonal = max(1,width*.7071);
                half sum = lerp(CabinAxes(uv,c,n,floor(radius)*texel),
                    CabinAxes(uv,c,n,ceil(radius)*texel),frac(radius));
                sum += lerp(CabinDiagonals(uv,c,n,floor(diagonal)*texel),
                    CabinDiagonals(uv,c,n,ceil(diagonal)*texel),frac(diagonal));
                return (1+254*smoothstep(.32h,1.96h,sum)*saturate(width))/255;
            }
            // Evaluate opposite taps together: a ramp in inverse depth is a
            // tilted panel, while a jump is a panel gap or an overlapping part.
            half Stroke(float4 c,float3 n,float4 a,float4 b)
            {
                if(min(a.z,b.z)<.5) return 0;
                half border=smoothstep(.25,.85,abs(a.z-b.z));
                // Riveted arches have a scalloped mounting collar. Follow the
                // panel boundary, not every normal change around each socket.
                // Boundary-only regions (rubber/metal/graphite) keep circular
                // rims and arch lips defined without tracing spokes or facets.
                if(abs(c.z-3)<.25 || c.z>4.5) return border;
                // Give priority to the planes on either side. Keep deep
                // bevels (plate surrounds, vents) between parallel planes.
                float3 na=FormNormal(a), nb=FormNormal(b);
                float change=max(1-dot(na,nb),.88*(1-min(dot(n,na),dot(n,nb))));
                half fold=smoothstep(_BodyCreaseThreshold*.8,_BodyCreaseThreshold*1.65,change);
                float depth=abs(a.a+b.a-2*c.a)/max(c.a,.001);
                half gap=smoothstep(.004,.013,depth);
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

            half Axes(float2 uv, float4 c, float3 n, float2 stepUV)
            {
                float2 x=float2(stepUV.x,0), y=float2(0,stepUV.y);
                return Stroke(c,n,Form(uv-x),Form(uv+x))+Stroke(c,n,Form(uv-y),Form(uv+y));
            }

            half Diagonals(float2 uv, float4 c, float3 n, float2 d)
            {
                half sum=Stroke(c,n,Form(uv-d),Form(uv+d));
                d.y=-d.y;
                return sum+Stroke(c,n,Form(uv-d),Form(uv+d));
            }

            half2 History(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_PreviousCreases,sampler_LinearClamp,uv).rg;
            }

            // Five-tap Catmull-Rom. Repeated bilinear resampling otherwise
            // diffuses a thin crease when it moves a fraction of a pixel.
            half2 PreviousCoverage(float2 uv)
            {
                float2 size=_ScaledScreenParams.xy;
                float2 p=floor(uv*size-.5)+.5;
                float2 f=uv*size-p;
                float2 wing=.5*f*(1-f);
                float2 mid=(f+wing*(3*f-1))/(1+wing);
                float2 center=(p+mid)/size;
                float2 lo=(p-1)/size, hi=(p+2)/size;
                half2 value=History(center);
                half2 sides=lerp(half2(History(float2(lo.x,center.y)).r,History(float2(center.x,lo.y)).r),
                                 half2(History(float2(hi.x,center.y)).r,History(float2(center.x,hi.y)).r),f);
                float2 w=wing/(1+wing);
                value.r=clamp((value.r-dot(w,sides))/(1-w.x-w.y),1.0/255,1);
                return value;
            }

            half StableCoverage(float2 uv, half coverage, float depthKey)
            {
                // URP motion excludes projection jitter. This lets successive
                // subpixel samples of the same seam fill in its coverage.
                float2 motion=SAMPLE_TEXTURE2D_X(_CreaseMotion,sampler_PointClamp,uv).xy;
                float2 prev=uv-motion;
                half2 old=PreviousCoverage(prev);
                float speed=length(motion*_ScaledScreenParams.xy);
                float keep=lerp(.89,.68,smoothstep(.01,.36,speed))*(1-smoothstep(2,9,speed));
                // Reject newly exposed panels, occluders and the screen edge.
                keep*=1-smoothstep(.006,.026,abs(old.g-depthKey));
                if(any(abs(prev-.5)>.5) || old.g==0) return coverage;
                return lerp(coverage,old.r,keep);
            }

            half4 StoreCoverage(float2 uv, half coverage, float inverseDepth, float weight)
            {
                // Concentrate the 8-bit depth key around the typical viewing distance.
                float depthKey=inverseDepth/(1+inverseDepth);
                [branch] if(_ReprojectCreases>0) coverage=StableCoverage(uv,coverage,depthKey);
                return half4(coverage,depthKey,0,weight);
            }

            half4 BodyFrag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float4 c=Form(uv);
                [branch] if(c.z<0) return StoreCoverage(uv,CabinInk(uv,c),.65*c.a,1);
                // Background and occluders must erase any old line immediately.
                if(c.z<.5 || SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv).r<.995h) return half4(0,0,0,1);
                float2 texel=1/_ScaledScreenParams.xy;
                // Body forms already store 1/z. Keep cockpit lines on their
                // separate authored scale, including the steering wheel.
                float scale=CHProjectedInkScale(c.a);
                float width=_BodyDetailPixels*CHRenderPixelsPerReferencePixel()*scale;
                float radius=max(1,width);
                float2 pixel=radius*texel;
                float2 x=float2(pixel.x,0), y=float2(0,pixel.y);
                float3 n=FormNormal(c);
                // Sample the inner shoulder too: at high render scales the
                // full-radius taps can straddle a narrow bevel completely.
                float inner=max(1,radius*.58);
                // Interpolate line coverage between whole texel radii at any
                // render scale. Never interpolate packed region IDs or depth.
                half axes=Axes(uv,c,n,floor(radius)*texel);
                if (frac(radius)>0)
                    axes=lerp(axes,Axes(uv,c,n,ceil(radius)*texel),frac(radius));
                half diagonals=Diagonals(uv,c,n,floor(inner)*texel);
                if (frac(inner)>0)
                    diagonals=lerp(diagonals,Diagonals(uv,c,n,ceil(inner)*texel),frac(inner));
                // A long stroke crosses several axes. A stray sample on
                // just one axis contributes no ink.
                half ink=smoothstep(1,2.5,axes+diagonals)*_BodyDetailStrength*saturate(width);
                if(c.z>4.5) ink*=.74h;
                half shade=0;
                if((c.z<2.5 || c.z>4.5) && _BodyDetailShadeStrength>0)
                {
                    half across=Recess(c,Form(uv-3*x),Form(uv+3*x));
                    half along=Recess(c,Form(uv-3*y),Form(uv+3*y));
                    shade=max(across,along)*_BodyDetailShadeStrength*scale;
                }
                half fade=1-smoothstep(22,55,rcp(max(c.a,.001)));
                // Reserve code zero for non-body pixels, including occluders,
                // so filtering cannot move a stroke across a silhouette.
                half coverage=(1+254*max(ink,shade)*fade)/255;
                return StoreCoverage(uv,coverage,4*c.a,_CreaseWeight);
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
                // Filter only the ink mask at the authored scale. Paired
                // bilinear taps give the line a solid core and soft shoulders.
                float2 d=max(1.08*CHReferencePixelUV(),.85/_ScaledScreenParams.xy);
                half a=Detail(uv+float2(d.x,0)), b=Detail(uv-float2(d.x,0));
                half c=Detail(uv+float2(0,d.y)), e=Detail(uv-float2(0,d.y));
                // A narrow bevel can resolve to its parent plane on alternate
                // rows. Bridge a weak texel only with ink on opposing sides.
                half support=max(min(a,b),min(c,e));
                half filtered=(center*2+a+b+c+e)/6;
                half field=saturate((max(filtered,support*.92h)*255-1)/254);
                half strength=lerp(field,smoothstep(.07h,.80h,field),.55h);
                return half4(_OuterOutlineColor.rgb,strength*_OuterOutlineColor.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
