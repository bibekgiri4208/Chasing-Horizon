Shader "Chasing Horizon/Underglow"
{
    Properties
    {
        [HDR] _GlowColor ("Neon color", Color) = (0, .88, 1, 1)
        _Footprint ("Coachwork half width / length", Vector) = (.9, 2, 0, 0)
    }
    SubShader
    {
        // This is ground illumination, not a foreground transparent overlay.
        // Draw after opaque/alpha-tested scenery but BEFORE the screen-space
        // car ink (BeforeRenderingTransparents). Otherwise additive light
        // paints over those depthless black strokes and makes a neon outline.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+49" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float4 _Footprint;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half alpha : TEXCOORD1; half fog : TEXCOORD2; float3 positionWS : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.alpha = v.color.a;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv * 2 - 1;
                float2 metres = uv * float2(2.15, 1.65) * _Footprint.xy;
                float2 p = metres / max(_Footprint.xy, float2(.55, 1.25));
                // Continuous light diffusion, not a bright outline of the light
                // bars. Broad Gaussians avoid subpixel cores that shimmer and
                // overload bloom/tonemapping on the brighter palette colors.
                float radiusSquared = dot(p, p);
                // Broaden the illuminated shoulder instead of pushing the
                // hidden center into HDR: more visible spill beside the car
                // in daylight, without bringing back a harsh bright core.
                float inner = exp2(-radiusSquared * 1.15);
                float halo = exp2(-radiusSquared * .60);
                // Feather each axis independently, starting well inside the
                // mesh. Both value and slope reach zero at every outer edge;
                // no max-axis seam, hard rectangle, clipping or noisy dithering.
                float2 feather = 1 - smoothstep(.30, 1.0, abs(uv));
                float edge = feather.x * feather.y;
                float energy = (inner * .42 + halo * .52) * edge * i.alpha;
                // Additive emission otherwise fills the already-shaded road
                // back in, erasing the car's cast shadow and grounding cues.
                // Retain a little neon in shade, not the full sunlit spill.
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                half shadow = MainLightRealtimeShadow(shadowCoord);
                shadow = lerp(shadow, 1, GetMainLightShadowFade(i.positionWS));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                energy *= lerp(.12h, 1.h, shadow) * ao.indirectAmbientOcclusion;
                float luminance = dot(_GlowColor.rgb, float3(.2126, .7152, .0722));
                float balance = lerp(1.05, .68, smoothstep(.25, .85, luminance));
                // Keep the selected hue, including white/cyan/gold/green, below
                // the old HDR spikes. Do not bleach the center toward white.
                half3 emission = _GlowColor.rgb * (energy * balance);
                emission = MixFogColor(emission, half3(0, 0, 0), i.fog);
                return half4(emission, 0);
            }
            ENDHLSL
        }
    }
}
