Shader "Chasing Horizon/Shrine Lantern Toon"
{
    Properties
    {
        _OutlineColor ("Outer ink", Color) = (.25, .10, .16, 1)
        _FrameColor ("Inner ribs and hoops", Color) = (.48, .20, .24, 1)
        _OutlinePixels ("Contour width (reference texels)", Range(.5, 2.5)) = 1.35
        _FramePixels ("Inner line width (reference texels)", Range(.3, 1.5)) = .7
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Paper with contour and frame ink"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ScreenStyle.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                half4 _FrameColor;
                float _OutlinePixels;
                float _FramePixels;
            CBUFFER_END

            struct Attributes { float3 position : POSITION; half4 color : COLOR; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 viewOS : TEXCOORD1;
                half fog : TEXCOORD2;
                float heightPixels : TEXCOORD3;
                half3 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position);
                output.position = TransformWorldToHClip(world);
                output.local = input.position;
                output.viewOS = TransformWorldToObjectDir(GetWorldSpaceViewDir(world), false);
                output.fog = ComputeFogFactor(output.position.z);
                float scale = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float eyeDepth = max(.01, -TransformWorldToView(world).z);
                output.heightPixels = scale * abs(UNITY_MATRIX_P._m11) * CHReferenceRenderHeight /
                    (2 * (unity_OrthoParams.w > .5 ? 1 : eyeDepth));
                output.color = input.color.rgb;
                return output;
            }

            float Stroke(float distancePixels, float halfWidth)
            {
                halfWidth *= CHReferenceTexelScale();
                return 1 - smoothstep(max(0, halfWidth - .5), halfWidth + .5, distancePixels);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Match the existing seven-sided paper mesh. Draw the actual
                // polygon contours and its frame in the paper's own pass:
                // no hull objects, extra renderers, textures or physics.
                const float stepAngle = 6.283185307 / 7;
                const float faceCos = .900968868;
                float angle = atan2(input.local.z, input.local.x);
                float side = angle / stepAngle - .5;
                float edgeAngle = (floor(side + .5) + .5) * stepAngle;
                float3 view = normalize(input.viewOS);
                float y = input.local.y;
                float slope = y < .1 ? .826667 : y < .31 ? .195238 :
                    y < .66 ? .105714 : y < .83 ? -.064706 : y < .965 ? -.548148 : -2.4;
                float a = dot(float3(cos(edgeAngle - stepAngle * .5), -slope * faceCos,
                    sin(edgeAngle - stepAngle * .5)), view);
                float b = dot(float3(cos(edgeAngle + stepAngle * .5), -slope * faceCos,
                    sin(edgeAngle + stepAngle * .5)), view);
                float contour = step(a * b, 0);
                float detail = smoothstep(10, 30, input.heightPixels);
                float outerWidth = _OutlinePixels * lerp(.35, 1, smoothstep(3, 22, input.heightPixels));
                float ribDistance = abs(frac(side + .5) - .5) / max(fwidth(side), .0001);
                float outerInk = Stroke(ribDistance, outerWidth) * contour;
                float innerInk = Stroke(ribDistance, _FramePixels) * (1 - contour) * detail;

                static const float rows[7] = { .025, .10, .31, .66, .83, .965, 1 };
                static const float slopes[6] = { .826667, .195238, .105714, -.064706, -.548148, -2.4 };
                float radialView = dot(float2(cos(angle), sin(angle)), view.xz);
                float yAA = max(fwidth(y), .0001);
                [unroll] for (int row = 0; row < 7; row++)
                {
                    float below = slopes[max(0, row - 1)];
                    float above = slopes[min(5, row)];
                    float lowerFacing = radialView - below * faceCos * view.y;
                    float upperFacing = radialView - above * faceCos * view.y;
                    float isContour = (row == 0 || row == 6) ? 1 : step(lowerFacing * upperFacing, 0);
                    float distancePixels = abs(y - rows[row]) / yAA;
                    outerInk = max(outerInk, Stroke(distancePixels, outerWidth) * isContour);
                    // Two broad frame hoops plus thin top/bottom rim detail.
                    float hoop = (row == 1 || row == 4 || row == 5) ? 1 : 0;
                    innerInk = max(innerInk, Stroke(distancePixels, _FramePixels) * hoop * detail);
                }
                half3 paper = lerp(input.color, _FrameColor.rgb, saturate(innerInk));
                paper = lerp(paper, _OutlineColor.rgb, saturate(outerInk));
                return half4(MixFog(paper, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
