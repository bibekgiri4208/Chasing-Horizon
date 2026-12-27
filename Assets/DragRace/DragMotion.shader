Shader "Hidden/Chasing Horizon/Drag Shutter"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X_FLOAT(_AlpineWaterSceneDepth);
            float4 _CarExposure;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 centre = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float depth = SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth, sampler_PointClamp, uv, 0).r;
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 car = abs(world - _CarExposure.xyz);
                // The camera travels with the car. Its body, wheels and wing
                // have no forward motion relative to the lens.
                if (car.x < 1.17 && car.z < 2.55 && car.y < 1.65) return centre;

                // Project the actual distance travelled during the exposure.
                // Near barriers streak past; distant hills and the finish stay legible.
                float4 previous = TransformWorldToHClip(world + float3(0, 0, _CarExposure.w));
                float2 delta = previous.xy / previous.w * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                    delta.y = 1 - delta.y;
                #endif
                delta -= uv;
                // Feather the high-contrast outline against the moving asphalt.
                float side = smoothstep(.145, .31, abs(uv.x - .5));
                float bottom = smoothstep(.33, .47, abs(uv.y - .5));
                float lengthUV = length(delta);
                if (lengthUV < .0006) return centre;
                float2 stepUV = delta * min(1, .05 / lengthUV) * lerp(.15, 1, max(side, bottom)) / 16;
                half4 sum = centre * 9;
                UNITY_UNROLL
                for (int i = 1; i <= 8; ++i)
                {
                    half4 a = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + i * stepUV);
                    half4 b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - i * stepUV);
                    sum += (a + b) * (9 - i);
                }
                return sum / 81;
            }
            ENDHLSL
        }
    }
}
