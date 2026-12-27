Shader "Chasing Horizon/Menu Leaves"
{
    Properties
    {
        _OutlineColor ("Toon outline", Color) = (.055, .10, .035, 1)
        _OutlinePixels ("Outline width (reference texels)", Range(.4, 2)) = 1.05
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/ScreenStyle.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlinePixels;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fog : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // An ordinary pointed leaf, not a split blossom petal.
                // Two curved sides meet at both ends of a narrow almond shape.
                float2 uv = input.uv;
                float along = (uv.y - .5) / .46;
                float belly = saturate(1 - along * along);
                float center = .5 + .045 * belly;
                float width = .44 * belly;
                float edge = max(abs(uv.x - center) - width, (abs(along) - 1) * .46);
                float aa = max(fwidth(edge), .001);
                half alpha = (1 - smoothstep(-aa, aa, edge)) * input.color.a;
                // Green cel shading with a cool underside and sunlit upper face.
                float crease = uv.x - center;
                float creaseAA = max(fwidth(crease), .001);
                half face = smoothstep(-creaseAA, creaseAA, crease);
                half3 shadow = input.color.rgb * half3(.78h, .90h, .70h);
                half3 lit = saturate(input.color.rgb * half3(1.04h, 1.04h, .98h));
                half3 rgb = lerp(shadow, lit, face);
                half highlight = smoothstep(-aa, aa, uv.y - .72 - crease * .65) * face;
                rgb = lerp(rgb, saturate(lit * half3(1.01h, 1.10h, 1.05h)), highlight * .65h);
                // Fine midrib and dark green contour; both stay anti-aliased.
                half vein = (1 - smoothstep(.006, .006 + creaseAA, abs(crease))) *
                    smoothstep(.09, .23, uv.y) * (1 - smoothstep(.78, .94, uv.y));
                rgb = lerp(rgb, lit, vein * .6h);
                // Screen-space ink, not a multiply that darkens the whole leaf.
                // Subpixel distant flecks get a lighter contour, not black dots.
                float rimWidth = _OutlinePixels * CHReferenceTexelScale();
                half rim = 1 - smoothstep(rimWidth - .4, rimWidth + .4, -edge / aa);
                half inkVisibility = saturate(.14 / (aa * CHReferenceTexelScale()));
                rgb = lerp(rgb, _OutlineColor.rgb, rim * inkVisibility);
                rgb = MixFog(rgb, input.fog);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
