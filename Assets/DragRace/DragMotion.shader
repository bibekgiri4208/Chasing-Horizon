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
            float3 _CarBounds;
            float2 _SpeedLines; // distance travelled, opacity

            float3 RandomStroke(float seed)
            {
                float3 p = frac(seed * float3(.1031, .11369, .13787));
                p += dot(p, p.yzx + 19.19);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            // Each angular band contains a tapered stroke travelling out of
            // frame. Its direction only changes once it has cleared the edge.
            float SpeedLines(float2 ray)
            {
                float radius = abs(ray.x) * 2;
                if (radius < .42 || _SpeedLines.y <= 0) return 0;
                float band = ray.y / abs(ray.x) * 10;
                float id = floor(band) + (ray.x > 0 ? 97 : 41);
                float3 timing = RandomStroke(id);
                float cycle = _SpeedLines.x * lerp(.024, .041, timing.x) + timing.y;
                float3 style = RandomStroke(id * 7 + floor(cycle) * 13);
                float age = frac(cycle);
                float head = .42 + 1.42 * age * age;
                float span = lerp(.25, .58, style.y) * (.48 + age);
                float along = (head - radius) / span;
                float taper = smoothstep(0, .18, along) * (1 - smoothstep(.23, 1, along));
                float offset = frac(band) - lerp(.12, .73, style.x);
                float pixelScale = abs(ray.x) * _ScreenSize.y * .1;
                float width = lerp(.8, 1.65, style.z) * taper * radius * _ScreenSize.y / 900;
                float stroke = saturate(width + .5 - abs(offset) * pixelScale);
                if (timing.z > .7)
                    stroke += .48 * saturate(width * .65 + .5 - abs(offset - .15) * pixelScale);
                return stroke * taper * smoothstep(.42, .76, radius) * lerp(.52, 1, style.z) * _SpeedLines.y;
            }

            bool OnVehicle(float2 uv, float depth)
            {
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 car = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP) - _CarExposure.xyz;
                // The mask starts just above the painted strip. Rejecting the
                // ground here keeps the finish checks moving under the car.
                return car.y > 0 && all(abs(car) < _CarBounds);
            }

            half4 Expose(float2 uv, float2 ray, float travel, float eyeDepth, half4 centre)
            {
                // Physical parallax for the strip, plus a softer radial pull
                // on distant silhouettes at the edges of the lens.
                float edge = smoothstep(.2, .54, length(ray * float2(1, .8)));
                float parallax = travel / (eyeDepth + travel);
                float extent = parallax * lerp(.12, 1, edge) + .062 * travel * edge * edge;
                float2 delta = ray * min(extent, .22);
                float pixels = length(delta * _ScreenSize.xy);
                if (pixels < 1) return centre;

                // Stratify the long exposures to avoid a comb of duplicate
                // fence posts. Stable screen-space jitter keeps edges smooth.
                int taps = clamp((int)ceil(pixels * .65), 6, 32);
                float jitter = InterleavedGradientNoise(uv * _ScreenSize.xy, 0);
                half4 sum = centre;
                float total = 1;
                UNITY_LOOP
                for (int i = 0; i < taps; ++i)
                {
                    float t = (i + jitter) / taps - .5;
                    float2 tap = uv + delta * t;
                    // Stop the moving asphalt from picking up the blue
                    // bumper. Only rays near the car need a depth check.
                    UNITY_BRANCH
                    if (abs(ray.x) < .27)
                    {
                        float z = SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth, sampler_PointClamp, tap, 0).r;
                        if (OnVehicle(tap, z)) continue;
                    }
                    float weight = 1 - 4 * t * t;
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, tap, 0) * weight;
                    total += weight;
                }
                return sum / total;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 centre = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float depth = SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth, sampler_PointClamp, uv, 0).r;
                float eyeDepth = LinearEyeDepth(depth, _ZBufferParams);
                if (OnVehicle(uv, depth)) return centre;

                // Project the strip direction, so strokes and scenery share
                // the same vanishing point through pitch, shake and shifts.
                float4 axis = mul(UNITY_MATRIX_VP, float4(0, 0, 1, 0));
                float2 focus = axis.xy / axis.w * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                    focus.y = 1 - focus.y;
                #endif
                float2 ray = uv - focus;
                half4 scene = Expose(uv, ray, _CarExposure.w * axis.w, eyeDepth, centre);
                scene.rgb = lerp(scene.rgb, half3(1, 1, 1), SpeedLines(ray));
                return scene;
            }
            ENDHLSL
        }
    }
}
