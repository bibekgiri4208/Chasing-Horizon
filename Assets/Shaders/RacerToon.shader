Shader "Chasing Horizon/Racer Toon"
{
    Properties
    {
        _BaseMap ("Racer palette", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _SuitColor ("Jersey red", Color) = (.78,.235,.205,1)
        _ShadowTint ("Cool shadow", Color) = (.62,.66,.79,1)
        _OutlineColor ("Outline ink", Color) = (.105,.079,.106,1)
        _OutlineWidth ("Outline width (world metres)", Range(0,.015)) = .0035
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _SuitColor, _ShadowTint, _OutlineColor;
            float _OutlineWidth;
            half _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Racer cel shading"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half Band(half value, half threshold, half feather)
            {
                return smoothstep(threshold - feather, threshold + feather, value);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 smoothNormal = normalize(input.normalWS);
                float3 face = SafeNormalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                if (dot(face, smoothNormal) < 0) face = -face;
                // Broad, clean cartoon bands with only a little of the mesh's faceting.
                half3 n = normalize(lerp(smoothNormal, face, .18h));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half key = dot(n, sun.direction);
                half feather = clamp(fwidth(key) * .7h, .036h, .11h);
                half mid = Band(key, -.12h, feather);
                half lit = Band(key, .46h, feather);

                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                // Flatten baked fabric folds; distinguish red cloth from the
                // neutral visor, zipper, pale trim and boot details in the UV map.
                half red = Band((paint.r - max(paint.g, paint.b)) / max(.02h, paint.r), .60h, .12h)
                         * Band(paint.r, .095h, .036h);
                half fabricTone = lerp(.84h, 1.08h, Band(paint.r, .27h, .045h));
                paint = lerp(paint, _SuitColor.rgb * fabricTone, red * .84h) * _BaseColor.rgb;

                half3 light = lerp(_ShadowTint.rgb * .96h, half3(.77h,.78h,.86h), mid);
                light = lerp(light, lerp(half3(.93h,.95h,1.04h), sun.color, .26h), lit);
                light *= lerp(.76h, 1.h, sun.shadowAttenuation);
                // A narrow colored edge light, without a glossy specular lobe.
                half rim = Band(1.h - saturate(dot(n, view)), .72h, .10h) * saturate(n.y * .5h + key * .5h);
                half3 color = paint * light + half3(.75h,.61h,.51h) * (rim * .14h);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Racer ink outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
            };

            OutlineVaryings OutlineVert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                OutlineVaryings output;
                // The expanded back faces follow the skinned mesh and are
                // occluded by the regular toon pass except at the silhouette.
                float3 positionWS = TransformObjectToWorld(positionOS);
                positionWS += TransformObjectToWorldNormal(normalOS) * _OutlineWidth;
                // Keep the ink shell behind shallow folds and UV/normal seams
                // so it doesn't peek through the front of the helmet.
                positionWS -= GetWorldSpaceNormalizeViewDir(positionWS) * _OutlineWidth * 1.2;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 OutlineFrag(OutlineVaryings input) : SV_Target
            {
                clip(_OutlineWidth - .00001);
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
