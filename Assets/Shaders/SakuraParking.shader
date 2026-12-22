Shader "Chasing Horizon/Sakura Parking"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 pigment : COLOR;
                float3 positionOS : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionOS = positionOS;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.pigment = half4(SRGBToLinear(color.rgb), color.a);
                return output;
            }

            float Hash(float2 cell)
            {
                float3 q = frac(cell.xyx * float3(.1031,.11369,.13787));
                q += dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }

            float Noise(float2 p)
            {
                float2 c = floor(p);
                float2 t = smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(c),Hash(c+float2(1,0)),t.x),
                            lerp(Hash(c+float2(0,1)),Hash(c+1),t.x),t.y) - .5;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // Alpha is a per-face finish ID in the vertex-colour mesh.
                half3 paint = input.pigment.rgb;
                if (input.pigment.a < .01h) return half4(paint, 1);
                bool leaf = input.pigment.a < .35h;
                if (!leaf && input.pigment.a < .65h)
                {
                    float2 p = input.positionWS.xz;
                    half grit = Hash(floor(p*367))-.5;
                    paint *= 1 + .19h*grit + .092h*Noise(p*48) + .14h*Noise(p*3.6) + .14h*Noise(p*1.3);
                }
                else if (!leaf && input.pigment.a < .86h)
                {
                    float2 p = input.positionOS.xy;
                    half grime = Noise(p*float2(12,1.7)) + Noise(p*3.9);
                    paint *= .99h + .09h*grime + .078h*Noise(p*124);
                    paint *= .59h + .41h*smoothstep(.0,.23,p.y+.075*grime);
                    paint *= 1 - .36h*smoothstep(1.24,1.34,p.y+.021*grime);
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 n = normalize(input.normalWS) * IS_FRONT_VFACE(side,1,-1);
                if (leaf)
                {
                    // Backlit leaves transmit light through the lower canopy.
                    half wrap = .79h + .21h*abs(dot(n,sun.direction)) + .1h*n.y;
                    half3 tint = lerp(half3(.79,.84,1),half3(1.14,1.08,.93),sun.shadowAttenuation);
                    return half4(paint * wrap * tint,1);
                }
                half diffuse = dot(n, sun.direction);
                half band = .62h * smoothstep(-.1h,.12h,diffuse) + .38h * saturate(diffuse);
                half3 ambient = half3(.24,.275,.49) * (.93h + .12h * n.y);
                half3 light = lerp(ambient, half3(1.19,1.08,1), band * sun.shadowAttenuation);
                if (input.pigment.a > .65h && input.pigment.a < .86h)
                    light = max(light,half3(.53,.518,.68));
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS);
                        light += lamp.color * lamp.distanceAttenuation * saturate(dot(n,lamp.direction));
                    LIGHT_LOOP_END
                #endif
                return half4(paint * light, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
