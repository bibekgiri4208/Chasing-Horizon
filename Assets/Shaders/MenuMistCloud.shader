Shader "Chasing Horizon/Menu Mist Cloud"
{
    Properties
    {
        _MistColor ("Sunlit mist", Color) = (.87,.91,.94,1)
        _ShadeColor ("Cool cloud underside", Color) = (.58,.70,.81,1)
        _Opacity ("Mist opacity", Range(0,1)) = .82
        _SoftDistance ("Terrain intersection softness", Float) = 22
        [HideInInspector] _MistTime ("Mist simulation time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Soft drifting valley cloud"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LandscapeWeather.hlsl"
            // The atmosphere feature publishes complete resolved opaque depth.
            // Unlike the SSAO prepass, it includes the stylized terrain/props.
            TEXTURE2D_X_FLOAT(_AlpineWaterSceneDepth);
            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor, _ShadeColor;
                float _Opacity, _SoftDistance, _MistTime;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 variation : TEXCOORD1;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 variation : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                half alpha : COLOR;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.eyeDepth = -TransformWorldToView(world).z;
                output.uv = input.uv;
                output.variation = input.variation;
                output.alpha = input.color.a;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv*2-1;
                float2 drift = float2(-.014,.004)*_MistTime;
                float2 domain = p*float2(2.7,2.2) + input.variation.y + drift;
                float broad = LandscapeWeatherNoise(domain);
                float detail = LandscapeWeatherNoise(domain*2.03+17+drift*.4);
                // Overlapping rounded lobes make cloud banks, with a long
                // thinning lower skirt. Noise erodes them into soft wisps.
                float lift = .10*sin(p.x*3.1+input.variation.x);
                float a = exp(-dot((p-float2(-.34,lift))*float2(1.8,2.2),
                                  (p-float2(-.34,lift))*float2(1.8,2.2)));
                float b = exp(-dot((p-float2(.18,.12+lift))*float2(2.0,2.0),
                                  (p-float2(.18,.12+lift))*float2(2.0,2.0)));
                float c = exp(-dot((p-float2(.49,-.08))*float2(2.5,2.6),
                                  (p-float2(.49,-.08))*float2(2.5,2.6)));
                float body = saturate(a*.72+b*.78+c*.48);
                float erosion = smoothstep(.14,.8,broad*.7+detail*.3);
                float density = body*lerp(.24,1,erosion);
                float border = (1-smoothstep(.66,1,abs(p.x))) *
                               (1-smoothstep(.58,1,abs(p.y)));
                half alpha = saturate(density*border*input.alpha*_Opacity);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float raw = SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth,sampler_PointClamp,screenUV,0).r;
                float surface = LinearEyeDepth(raw,_ZBufferParams);
                alpha *= saturate((surface-input.eyeDepth)/max(1,_SoftDistance));
                // Gentle lighting within the puff, not a flat white oval.
                half light = saturate(.52h+p.y*.27h+(half)broad*.28h);
                half3 color = lerp(_ShadeColor.rgb,_MistColor.rgb,light);
                return half4(color*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
