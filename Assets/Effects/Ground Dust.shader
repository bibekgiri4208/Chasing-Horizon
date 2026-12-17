Shader "Chasing Horizon/Ground Dust"
{
    Properties
    {
        _BaseColor ("Dust Tint", Color) = (1,1,1,1)
        _SoftDistance ("Ground Intersection Fade", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _SoftDistance;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1,0)), f.x),
                    lerp(Hash(cell + float2(0,1)), Hash(cell + 1), f.x), f.y);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.eyeDepth = -p.positionVS.z;
                output.color = input.color * _BaseColor;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(p.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                // Overlapping, feathered lobes, with broad internal billows.
                // Unlike road smoke there is no opacity cutoff or ink silhouette.
                float body = min(length((p - float2(-.22,-.04)) / float2(.75,.78)),
                    length((p - float2(.28,.08)) / float2(.66,.73)));
                body = min(body, length((p - float2(-.02,.27)) / float2(.66,.64)));
                float2 flow = input.uv * 4.0 + input.positionWS.xz * .43 + _Time.y * float2(.13,-.09);
                float billow = Noise(flow) * .7 + Noise(flow * 2.1) * .3;
                half shape = 1.0 - smoothstep(.40, 1.0, body + (billow - .5) * .25);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                half soft = saturate((scene - input.eyeDepth) / max(.01, _SoftDistance));
                half nearFade = saturate((input.eyeDepth - .25) / .5);
                half alpha = shape * lerp(.66h, 1.h, billow) * input.color.a * soft * nearFade;
                half3 puffNormal = normalize(half3(p * .65, sqrt(saturate(1.0 - dot(p,p)))));
                half light = .86h + .24h * dot(puffNormal, normalize(half3(-.4,.7,.5)));
                half3 pigment = input.color.rgb * light * lerp(.90h, 1.10h, billow);
                return half4(MixFog(pigment, input.fog) * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
