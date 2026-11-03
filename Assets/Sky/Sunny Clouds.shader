Shader "Chasing Horizon/Skybox/Sunny Clouds"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Painted Sky Panorama", 2D) = "white" {}
        _Tint ("Sky Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0.2, 3)) = 1
        _Rotation ("Panorama Rotation", Range(0, 360)) = 0
        _HorizonOffset ("Horizon Alignment", Range(-0.15, 0.15)) = -0.04
        _SunColor ("Sun Color", Color) = (1, 0.95, 0.82, 1)
        _SunSize ("Sun Radius (Degrees)", Range(0.1, 2)) = 0.8
        _SunIntensity ("Sun Brightness", Range(1, 20)) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Painted Sunny Sky"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _SunColor;
                float _Exposure;
                float _Rotation;
                float _HorizonOffset;
                float _SunSize;
                float _SunIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionWS = TransformObjectToWorldDir(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.directionWS);
                float2 uv = float2(atan2(direction.x, direction.z) / TWO_PI + 0.5 + _Rotation / 360.0,
                    0.5 + asin(clamp(direction.y, -0.999999, 0.999999)) / PI + _HorizonOffset);

                // Keep mip selection continuous across the longitude wrap.
                float2 dx = ddx(uv);
                float2 dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                uv.x = frac(uv.x);
                half3 sky = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy).rgb;

                // Feather only the join, retaining the unique painted composition.
                float join = 0.5 * (1.0 - smoothstep(0.0, 0.018, min(uv.x, 1.0 - uv.x)));
                half3 oppositeEdge = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex,
                    float2(1.0 - uv.x, uv.y), float2(-dx.x, dx.y), float2(-dy.x, dy.y)).rgb;
                sky = lerp(sky, oppositeEdge, join);

                // A uniform cap prevents a pinched brushwork pattern at the poles.
                half3 pole = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex,
                    float2(0.5, direction.y > 0.0 ? 0.995 : 0.005), 0).rgb;
                sky = lerp(sky, pole, smoothstep(0.96, 1.0, abs(direction.y)));

                Light sun = GetMainLight();
                float3 sunDirection = sun.direction;
                if (dot(sunDirection, sunDirection) < 0.5)
                    sunDirection = normalize(float3(0.32, 0.77, -0.55));
                float distanceToSun = length(direction - sunDirection);
                float radius = radians(_SunSize);
                float edge = max(fwidth(distanceToSun), 0.0001);
                float disk = 1.0 - smoothstep(radius - edge, radius + edge, distanceToSun);
                float glow = exp(-distanceToSun * distanceToSun * 50.0) * 0.09;

                // Preserve the painting's cloud highlights rather than stamping a
                // sun disk over them. Blue sky is saturated; cloud paint is not.
                float brightest = max(sky.r, max(sky.g, sky.b));
                float darkest = min(sky.r, min(sky.g, sky.b));
                float saturation = (brightest - darkest) / max(brightest, 0.001);
                float clearSky = smoothstep(0.18, 0.65, saturation);
                sky += _SunColor.rgb * (disk * _SunIntensity + glow) * clearSky *
                    smoothstep(-0.02, 0.03, direction.y);
                return half4(sky * _Tint.rgb * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
