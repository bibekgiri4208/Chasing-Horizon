Shader "Chasing Horizon/Drag Tarmac"
{
    Properties
    {
        _Aggregate ("Aggregate", 2D) = "gray" {}
        [Normal] _Relief ("Aggregate normal", 2D) = "bump" {}
        _Wear ("Surface wear", 2D) = "gray" {}
        _Rubber ("Rubber buildup", Range(0,1)) = .85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
            CBUFFER_START(UnityPerMaterial)
                half _Rubber;
            CBUFFER_END

            struct V
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 metres : TEXCOORD1;
                half fog : TEXCOORD2;
                half4 color : COLOR;
            };

            V Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                V o;
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.metres = uv;
                o.fog = ComputeFogFactor(o.position.z);
                o.color = half4(SRGBToLinear(color.rgb), color.a);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float2 p = i.metres;
                // Mip-filtered chips, patches and hairline cracks at different
                // scales. Skew the broad layer to break up repeats down-track.
                float2 uv = p * .34;
                half stone = SAMPLE_TEXTURE2D(_Aggregate, sampler_Aggregate, uv).r - .5h;
                half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D(_Relief, sampler_Relief, uv), 2.1h);
                half wear = SAMPLE_TEXTURE2D(_Wear, sampler_Wear, p * float2(.13,.085)).r - .48h;
                half patch = SAMPLE_TEXTURE2D(_Wear, sampler_Wear, p * .031 + p.yx * .012).r - .48h;

                // Four worn paths. Long streaks break up the tyre edges; the
                // dense burnout rubber at the beams feathers into the run.
                half streak = SAMPLE_TEXTURE2D(_Aggregate, sampler_Aggregate, p * float2(.085,.0018)).r - .5h;
                float lane = abs(p.x) - 3.75;
                float tyre = abs(abs(lane + patch * .8) - .8);
                float feather = min(.3, fwidth(p.x));
                half groove = 1 - smoothstep(.06, .32 + feather, tyre + streak * .5);
                half haze = 1 - smoothstep(.17, .76 + feather, tyre);
                half launch = smoothstep(-14, -5, p.y + streak * 32) * (1 - smoothstep(4, 53, p.y + streak * 92));
                half rubber = (.22h + .78h * launch) * (.59h * groove + .41h * haze);
                rubber *= _Rubber * saturate(.94h + streak * 2 + wear);
                half paint = i.color.a;
                half3 pigment = i.color.rgb * max(.48h, 1 + (stone * 3.5h + wear * 1.6h + patch * 1.8h) * (1 - .54h * paint));
                pigment *= 1 - rubber * (1 - .48h * paint);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half shadow = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(i.world));
                half3 n = grain.xzy;
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half direct = saturate(dot(n, sun.direction)) * shadow;
                half3 lit = pigment * (half3(.46,.51,.55) + sun.color * direct * .9h);
                half glint = saturate(dot(n, SafeNormalize(sun.direction + view)));
                lit += sun.color * direct * Pow4(Pow4(glint)) * (.026h + .032h * rubber);
                lit += half3(.012,.017,.024) * Pow4(1 - saturate(dot(n, view))) * shadow;
                return half4(MixFog(lit, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
