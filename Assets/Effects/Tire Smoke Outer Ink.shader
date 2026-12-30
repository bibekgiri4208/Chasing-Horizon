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

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 pixel = (int2)input.positionCS.xy;
                int2 limit = (int2)_ScaledScreenParams.xy - 1;
                float center = LOAD_TEXTURE2D_X(_BlitTexture, pixel).r;
                // No stroke where any puff covers the center, even if another
                // puff has an edge here. This is an outline of the union.
                if (center > .18) return 0;
                float depth = LinearEyeDepth(LoadSceneDepth(pixel), _ZBufferParams);
                // Keep the rim on the smoke side of geometry intersections.
                float minimumDepth = rcp(1.0 + max(0, depth - .065));
                float rim = 0;
                // The two rings were tuned at 1080p with PC supersampling.
                // Keep integer loads so smoke depth never blends into a wall.
                float scale = CHReferenceTexelScale() * _InkScale;
                int innerRadius = max(1, (int)round(scale));
                int2 outerRadius = max(1, (int2)round(float2(3,2)*scale));
                [unroll] for (int i = 0; i < 8; ++i)
                {
                    int2 offset = Neighbors[i];
                    float2 inner = LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel + offset*innerRadius, 0, limit)).rg;
                    rim = max(rim, inner.r * step(minimumDepth, inner.g));
                    int2 stroke = offset * (i < 4 ? outerRadius.x : outerRadius.y);
                    float2 outer = LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel + stroke, 0, limit)).rg;
                    rim = max(rim, outer.r * step(minimumDepth, outer.g) * .90);
                }
                float alpha = smoothstep(.21, .56, rim) * (1.0 - smoothstep(.035, .18, center));
                return half4(.0015, .0012, .0018, alpha * .98);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
