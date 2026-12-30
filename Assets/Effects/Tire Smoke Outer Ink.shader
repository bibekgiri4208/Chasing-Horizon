Shader "Hidden/Chasing Horizon/Tire Smoke Outer Ink"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/ScreenStyle.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _InkScale;

            static const int2 Neighbors[8] = {
                int2(1,0), int2(-1,0), int2(0,1), int2(0,-1),
                int2(1,1), int2(-1,1), int2(1,-1), int2(-1,-1)
            };

            // Keep depth point-sampled. Interpolate the two *visible*
            // coverages, so rounding cannot make the rim jump a whole pixel.
            float Visible(int2 p, int2 limit, float minimumDepth)
            {
                float2 puff = LOAD_TEXTURE2D_X(_BlitTexture, clamp(p,0,limit)).rg;
                return smoothstep(.21,.56,puff.r) * step(minimumDepth,puff.g);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 pixel = (int2)input.positionCS.xy;
                int2 limit = (int2)_ScaledScreenParams.xy - 1;
                float center = LOAD_TEXTURE2D_X(_BlitTexture, pixel).r;
                // No stroke where any puff covers the center, even if another
                // puff has an edge here. This is an outline of the union.
                if (center > .18) return 0;
                // Probe the union for a contributing puff. The depth of the
                // road or sky at the empty centre only determines occlusion.
                float width = 2 * _InkScale * CHRenderPixelsPerReferencePixel();
                int2 reach = max(1,(int2)ceil(width*float2(1,.707107)));
                float nearest = 0;
                [unroll] for (int i = 0; i < 8; ++i)
                {
                    int2 offset = Neighbors[i];
                    int2 stroke = offset * (i < 4 ? reach.x : reach.y);
                    if(i<4) nearest = max(nearest,LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel + offset,0,limit)).g);
                    nearest = max(nearest,LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel + stroke,0,limit)).g);
                }
                [branch] if(nearest==0) return 0;
                // Only pixels near a plume need scene depth or the second ring.
                float depth = LinearEyeDepth(LoadSceneDepth(pixel), _ZBufferParams);
                float minimumDepth = rcp(1.0 + max(0, depth - .065));
                [branch] if(nearest < minimumDepth) return 0;
                width *= CHProjectedInkScale(nearest/max(.001,1-nearest));
                float rim = 0;
                [unroll] for(int j=0;j<8;j++)
                {
                    float radius=width*(j<4 ? 1 : .707107);
                    int lo=(int)floor(radius);
                    int2 offset=Neighbors[j];
                    float a=lo>0 ? Visible(pixel+offset*lo,limit,minimumDepth) : 0;
                    float b=Visible(pixel+offset*(lo+1),limit,minimumDepth);
                    rim=max(rim,lerp(a,b,frac(radius)));
                }
                float alpha = rim * (1.0 - smoothstep(.035, .18, center));
                return half4(.0015, .0012, .0018, alpha * .98);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
