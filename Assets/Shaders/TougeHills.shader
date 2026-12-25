Shader "Chasing Horizon/Touge Hill Billboards"
{
    Properties
    {
        [NoScaleOffset] _HillNear ("Woodland spurs", 2D) = "white" {}
        [NoScaleOffset] _HillMiddle ("Terraced forest", 2D) = "white" {}
        [NoScaleOffset] _HillFar ("Cedar heights", 2D) = "white" {}
        [PerRendererData] _BaseMap ("Layer artwork", 2D) = "white" {}
        [PerRendererData] _LayerDepth ("Distance tint", Float) = 0
    }
    SubShader
    {
        // Write the actual hillside depth before the volumetric pass. No
        // transparent sorting, extra fog pass or shadow maps for distant art.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _LayerDepth;
            CBUFFER_END
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float clearance : TEXCOORD2; };
            V Vert(float3 position : POSITION, float2 uv : TEXCOORD0, float4 data : COLOR)
            {
                V o;
                o.ws = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.ws);
                o.uv = uv;
                o.clearance = data.r;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(paint.a - .48h);
                half light = LandscapeCloudLight(i.ws, _Time.y);
                half sunlit = smoothstep(.07h, .24h, paint.g) * light;
                half3 tint = lerp(half3(.61, .91, .76), half3(1.9, 1.67, .85), sunlit);
                half3 forest = paint.rgb * tint * light;
                // Use a cooler, compressed palette for each receding ridge.
                // Light pools between the folds, leaving the crests distinct.
                half low = 1 - smoothstep(.17, .68, i.uv.y);
                half air = _LayerDepth * (.22 + .19 * low);
                forest = lerp(forest, half3(.13, .27, .43), air);
                float blend = smoothstep(24, 142, i.clearance);
                if (blend < 1) forest = lerp(TougeBankCanopy(i.ws, _Time.y), forest, blend);
                forest *= lerp(half3(1,1,1), half3(.55,.68,.82), _CHWeather.x);
                return half4(MoonPalette(forest), 1);
            }
            ENDHLSL
        }
    }
}
