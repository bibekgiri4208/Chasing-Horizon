Shader "Chasing Horizon/Sakura Pass/Snowline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/LandscapeWeather.hlsl"
            #include "../Shaders/RainWeather.hlsl"
            #include "../Shaders/NightLighting.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings Vert(float3 p : POSITION, half3 normal : NORMAL)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Keep the Alpine sky and aerial perspective. Only these distant
                // faces use the spring tree line and snow distribution.
                half key = dot(i.normal, GetMainLight().direction);
                half face = smoothstep(.23h,.69h,key);
                float2 p = i.ws.xz + i.ws.y * float2(.31,.65);
                float groves = LandscapeWeatherNoise(p * .0065);
                float folds = LandscapeWeatherNoise(p * .021 + 37);
                float detail = LandscapeWeatherNoise(p * .065);
                float height = i.ws.y + 96 * (groves - .5) + 42 * (folds - .5);
                half woodland = smoothstep(.39h,.54h,groves * .58 + folds * .25 + detail * .17);
                half3 foothill = lerp(half3(.21,.33,.107), half3(.033,.113,.085), woodland);
                foothill *= (.83h + .17h * face) * (.78h + .44h * detail);
                half3 slate = lerp(half3(.059,.112,.204), half3(.138,.227,.36), face);
                half3 snow = lerp(half3(.41,.57,.80),half3(1,1,1),face);
                half3 result = lerp(foothill, slate, smoothstep(125,305,height));
                float ice = height + (i.normal.y - .73) * 258 + 72 * (detail - .5) + 63 * (folds - .5);
                result = lerp(result, snow, smoothstep(519,532,ice));
                half air = smoothstep(350,3100,distance(i.ws,_WorldSpaceCameraPos));
                result = lerp(result,half3(.20,.33,.52),air * .24h);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    result = LinearToSRGB(result);
                #endif
                return half4(MoonPalette(result * (1 - .43h * _CHWeather.x)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
