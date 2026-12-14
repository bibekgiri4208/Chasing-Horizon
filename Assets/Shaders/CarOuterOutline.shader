Shader "Hidden/Chasing Horizon/Car Outer Outline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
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
                half coverage=0;
                [unroll] for(int direction=0;direction<12;direction++)
                {
                    [unroll] for(int ring=1;ring<=2;ring++)
                    {
                        float2 uv=i.texcoord+Directions[direction]*radius*(ring*.5);
                        float2 neighbor=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rg;
                        // Depth is coverage-weighted at MSAA/bilinear fringes.
                        float inverseDepth=neighbor.g/max(neighbor.r,.0001);
                        coverage=max(coverage,neighbor.r*step(minimumDepth,inverseDepth));
                    }
                }
                return half4(_OuterOutlineColor.rgb,coverage*(1-center)*_OuterOutlineColor.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
