Shader "Chasing Horizon/Mountain Billboard"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Mountain cutout", 2D) = "white" {}
        _ReliefStrength ("Painted face lighting", Range(0,1)) = .7
        _CloudShadowStrength ("Drifting cloud light", Range(0,1)) = .65
        _AtmosphereStrength ("Distant air strength", Range(0,1)) = .5
        _HazeDensity ("Haze density", Range(0,.003)) = .00022
        _HazeHeight ("Haze scale height", Float) = 210
        _MistDensity ("Valley mist density", Range(0,.015)) = .00075
        _MistHeight ("Valley mist scale height", Float) = 62
        _MistBaseHeight ("Valley mist base height", Float) = 14
        [Toggle(_MOUNTAIN_MIST_LOW)] _LowCostMist ("Low cost backdrop mist", Float) = 0
        _ClearDistance ("Keep foreground air clear", Float) = 90
        _FogColor ("Cool mountain air", Color) = (.69,.79,.87,1)
        [HideInInspector] _WeatherTime ("Weather preview time (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" "IgnoreProjector"="True" }
        Pass
        {
            Name "Distant painted mountains"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _MOUNTAIN_MIST_LOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _ReliefStrength, _CloudShadowStrength, _AtmosphereStrength;
                float _HazeDensity, _HazeHeight, _MistDensity, _MistHeight;
                float _MistBaseHeight, _ClearDistance, _WeatherTime;
                half4 _FogColor;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 artwork = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                if (artwork.a < .001h) return 0;
                Light sun = GetMainLight();
                float weatherTime = _WeatherTime >= 0 ? _WeatherTime : _Time.y;
                half luminance = dot(artwork.rgb, half3(.2126h,.7152h,.0722h));
                half litFace = smoothstep(.14h,.58h,luminance);
                // This is painted art, not a normal-mapped mountain mesh.
                // Preserve its authored facets: cool the shadow faces and warm
                // the existing snow lights rather than light the flat quad.
                half3 faceTint = lerp(half3(.72h,.84h,1.04h),
                    half3(1.15h,1.055h,.94h),litFace);
                half3 color = artwork.rgb * lerp(half3(1,1,1),faceTint,_ReliefStrength);
                half cloudLight = LandscapeCloudLight(input.positionWS, weatherTime);
                color *= lerp(1, cloudLight, _CloudShadowStrength * lerp(.7h,1,litFace));

                // Opaque volumetrics run before transparent scenery. Integrate
                // this card's air separately to its actual world-space depth;
                // otherwise it always sits on top of the valley's atmosphere.
                float3 toMountain = input.positionWS - _WorldSpaceCameraPos;
                float distanceToMountain = length(toMountain);
                float3 ray = toMountain / max(1, distanceToMountain);
                float start = min(max(0,_ClearDistance),distanceToMountain);
                float hazeTau = _HazeDensity * LandscapeHeightIntegral(
                    _WorldSpaceCameraPos.y + ray.y * start, ray.y,
                    distanceToMountain - start, _HazeHeight);
                float mistTau = 0;
                float marchEnd = min(distanceToMountain,1600);
                float3 drift = float3(-.65,0,-.18) * weatherTime;
                // Visible cloud particles provide the moving wisps. The menu
                // can use four underlying strata instead of eight without
                // changing the height integral, haze or painted mountain UVs.
                #if defined(_MOUNTAIN_MIST_LOW)
                    const int mistSteps = 4;
                #else
                    const int mistSteps = 8;
                #endif
                [unroll] for (int i = 0; i < mistSteps; i++)
                {
                    float a = i / (float)mistSteps, b = (i + 1) / (float)mistSteps;
                    float ta = lerp(start,marchEnd,a*a);
                    float tb = lerp(start,marchEnd,b*b);
                    float3 p = _WorldSpaceCameraPos + ray * ((ta + tb) * .5);
                    float patch = LandscapeWeatherNoise((p.xz + drift.xz) * .006 +
                        p.y * .0017 + 109);
                    patch = lerp(.42,1.5,smoothstep(.24,.76,patch));
                    float fade = smoothstep(start,start+120,(ta+tb)*.5) *
                        (1-smoothstep(1100,1600,(ta+tb)*.5));
                    mistTau += _MistDensity * patch * fade * LandscapeHeightIntegral(
                        _WorldSpaceCameraPos.y + ray.y * ta - _MistBaseHeight,
                        ray.y,max(0,tb-ta),_MistHeight);
                }
                half transmittance = exp(-max(0,hazeTau+mistTau)*_AtmosphereStrength);
                half forwardLight = pow(saturate(dot(ray,sun.direction)),6);
                half3 airLight = _FogColor.rgb + min(sun.color,1.5h) *
                    half3(.09h,.065h,.035h) * forwardLight;
                color = color * transmittance + airLight * (1-transmittance);
                return half4(color,artwork.a);
            }
            ENDHLSL
        }
    }
}
