Shader "Hidden/Chasing Horizon/Atmosphere Foreground Depth"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always
            ZWrite [_ZWrite]
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment ForegroundDepth
            #pragma multi_compile _ _DEPTH_MSAA_2 _DEPTH_MSAA_4 _DEPTH_MSAA_8
            #pragma multi_compile _ _OUTPUT_DEPTH

            // Reuse URP's source sizing, Y-flip and stereo handling. Its normal
            // resolve keeps the FARTHEST sample, appropriate for conservative
            // occlusion but not for fog on a partially covered pole/wire.
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/CopyDepthPass.hlsl"

            float ForegroundDepth(Varyings input)
            #if defined(_OUTPUT_DEPTH)
                : SV_Depth
            #else
                : SV_Target
            #endif
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 pixel = int2(input.srcCoord);
                #if MSAA_SAMPLES == 1
                    return LOAD(pixel).r;
                #else
                    float depth = LOAD_MSAA(pixel,0);
                    UNITY_UNROLL
                    for (int i=1; i<MSAA_SAMPLES; i++)
                    {
                        #if UNITY_REVERSED_Z
                            depth = max(depth,LOAD_MSAA(pixel,i));
                        #else
                            depth = min(depth,LOAD_MSAA(pixel,i));
                        #endif
                    }
                    return depth;
                #endif
            }
            ENDHLSL
        }
    }
}
